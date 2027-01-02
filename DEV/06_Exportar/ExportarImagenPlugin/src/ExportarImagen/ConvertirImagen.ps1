# ConvertirImagen.ps1 - Convierte el SVG intermedio de ExportarImagen.lsp al formato final
# y (opcional) lo envia a Excel. ExportarImagen.lsp lo lleva incluido y lo escribe en
# %LOCALAPPDATA%\ExportarImagen.
# Parametros (con nombre):
#   -svg -out -w -h      SVG de entrada, archivo final, tamano en px a 96 ppp
#   -fmt png|jpg|emf|svg|ninguno  formato final (svg/ninguno: sin conversion);  -dpi / -q: resolucion y calidad JPEG
#   -emfTipo plus|clasico   -emfTexto texto|curvas
#   -motor gdi|navegador    PNG/JPEG con GDI+ (rapido) o con Edge/Chrome
#   -excel No|Insertar|Macro  -macro <nombre> -dwg <nombre>   envio a Excel
#   -tmp 1               borrar el SVG al terminar
#   -aviso 1             (segundo plano) mostrar un aviso si algo falla
# Codigos de salida: 0 ok, 2 sin navegador, 3 sin imagen, 4 error, 5 imagen ok pero Excel fallo
# Resultado (lineas de texto) en %TEMP%\ExportarImagen_estado.txt
param([string]$svg, [string]$out, [int]$w, [int]$h, [int]$dpi = 300,
      [string]$fmt = 'png', [int]$q = 92, [string]$emfTipo = 'plus', [string]$emfTexto = 'texto',
      [string]$motor = 'gdi', [string]$excel = 'No', [string]$macro = 'RecibirImagen',
      [string]$dwg = '', [int]$tmp = 0, [int]$aviso = 0)
$ErrorActionPreference = 'Stop'
$estado = Join-Path $env:TEMP 'ExportarImagen_estado.txt'
$reloj = [Diagnostics.Stopwatch]::StartNew()
$msgs = New-Object Collections.Generic.List[string]

$cs = @'
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Globalization;
using System.Text.RegularExpressions;
using System.Xml;

public static class SvgAEmf
{
    static readonly CultureInfo IC = CultureInfo.InvariantCulture;
    static bool curvas;
    static Dictionary<string, GraphicsPath> clips;

    class Estilo
    {
        public string Fill = "#000000", Stroke = "none", FillRule = "nonzero", Dash = "none";
        public float StrokeWidth = 1f, FillOp = 1f, StrokeOp = 1f, FontSize = 16f;
        public string Font = "Arial", Weight = "normal", Style = "normal", Anchor = "start";
        public string Cap = "butt", Join = "miter";

        public Estilo Con(XmlElement e)
        {
            Estilo s = (Estilo)MemberwiseClone();
            string v;
            if ((v = A(e, "fill")) != null) s.Fill = v;
            if ((v = A(e, "stroke")) != null) s.Stroke = v;
            if ((v = A(e, "fill-rule")) != null) s.FillRule = v;
            if ((v = A(e, "stroke-dasharray")) != null) s.Dash = v;
            if ((v = A(e, "stroke-width")) != null) s.StrokeWidth = Num(v);
            if ((v = A(e, "fill-opacity")) != null) s.FillOp = Num(v);
            if ((v = A(e, "stroke-opacity")) != null) s.StrokeOp = Num(v);
            if ((v = A(e, "opacity")) != null) { s.FillOp *= Num(v); s.StrokeOp *= Num(v); }
            if ((v = A(e, "font-size")) != null) s.FontSize = Num(v);
            if ((v = A(e, "font-family")) != null) s.Font = v.Split(',')[0].Trim().Trim('\'', '"');
            if ((v = A(e, "font-weight")) != null) s.Weight = v;
            if ((v = A(e, "font-style")) != null) s.Style = v;
            if ((v = A(e, "text-anchor")) != null) s.Anchor = v;
            if ((v = A(e, "stroke-linecap")) != null) s.Cap = v;
            if ((v = A(e, "stroke-linejoin")) != null) s.Join = v;
            return s;
        }
    }

    static string A(XmlElement e, string n)
    {
        return e.HasAttribute(n) ? e.GetAttribute(n).Trim() : null;
    }

    static float Num(string s)
    {
        if (string.IsNullOrEmpty(s)) return 0f;
        Match m = Regex.Match(s, @"^[-+]?(\d+\.?\d*|\.\d+)([eE][-+]?\d+)?");
        return m.Success ? float.Parse(m.Value, IC) : 0f;
    }

    public static string Convertir(string svg, string emf, bool plus, bool textoCurvas)
    {
        curvas = textoCurvas;
        clips = new Dictionary<string, GraphicsPath>();
        XmlDocument doc = new XmlDocument();
        doc.XmlResolver = null;
        doc.Load(svg);
        XmlElement root = doc.DocumentElement;
        float w = Num(root.GetAttribute("width")), h = Num(root.GetAttribute("height"));
        if (w <= 0 || h <= 0) return "SVG sin tamano";

        Metafile mf;
        float kx = 1f, ky = 1f;
        // marco en mm: Office lo inserta al mismo tamano que el SVG (96 px = 1 pulgada)
        RectangleF marco = new RectangleF(0f, 0f, w * 25.4f / 96f, h * 25.4f / 96f);
        EmfType tipo = plus ? EmfType.EmfPlusDual : EmfType.EmfOnly;
        using (Bitmap bmp = new Bitmap(16, 16))
        using (Graphics rg = Graphics.FromImage(bmp))
        {
            IntPtr hdc = rg.GetHdc();
            try
            {
                // GDI+ convierte mm con los ppp logicos (96/120...) pero el EMF guarda los
                // limites con los ppp fisicos del monitor (con escalado de Windows difieren):
                // se mide la relacion con un metaarchivo de prueba y se corrige la escala.
                float gx, gy;
                using (System.IO.MemoryStream ms = new System.IO.MemoryStream())
                {
                    using (Metafile p = new Metafile(ms, hdc, marco, MetafileFrameUnit.Millimeter, tipo))
                    using (Graphics pg = Graphics.FromImage(p)) { gx = pg.DpiX; gy = pg.DpiY; }
                    ms.Position = 0;
                    using (Metafile p2 = new Metafile(ms))
                    {
                        MetafileHeader hd = p2.GetMetafileHeader();
                        if (gx > 0 && gy > 0 && hd.DpiX > 0 && hd.DpiY > 0) { kx = hd.DpiX / gx; ky = hd.DpiY / gy; }
                    }
                }
                mf = new Metafile(emf, hdc, marco, MetafileFrameUnit.Millimeter, tipo, "ExportarImagen");
            }
            finally { rg.ReleaseHdc(hdc); }
        }
        using (mf)
        using (Graphics g = Graphics.FromImage(mf))
        {
            g.PageUnit = GraphicsUnit.Millimeter;
            g.ScaleTransform(25.4f / 96f * kx, 25.4f / 96f * ky);  // unidades de dibujo = px del SVG
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.TextRenderingHint = TextRenderingHint.AntiAlias;
            Dibujar(root, g, new Estilo());
        }
        return "";
    }

    // PNG / JPEG directo con GDI+ (sin navegador): mismo dibujo que el EMF
    public static string Rasterizar(string svg, string sal, int dpi, bool jpg, int calidad)
    {
        curvas = false;
        clips = new Dictionary<string, GraphicsPath>();
        XmlDocument doc = new XmlDocument();
        doc.XmlResolver = null;
        doc.Load(svg);
        XmlElement root = doc.DocumentElement;
        float w = Num(root.GetAttribute("width")), h = Num(root.GetAttribute("height"));
        if (w <= 0 || h <= 0) return "SVG sin tamano";
        if (dpi < 96) dpi = 96;
        float k = dpi / 96f;
        int pw = (int)Math.Ceiling(w * k), ph = (int)Math.Ceiling(h * k);
        if ((long)pw * ph > 250000000L) return "imagen demasiado grande (baje la resolucion)";
        using (Bitmap bmp = new Bitmap(pw, ph, PixelFormat.Format32bppArgb))
        {
            bmp.SetResolution(dpi, dpi);
            using (Graphics g = Graphics.FromImage(bmp))
            {
                g.Clear(jpg ? Color.White : Color.Transparent);
                g.PageUnit = GraphicsUnit.Pixel;
                g.ScaleTransform(k, k);
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                g.CompositingQuality = CompositingQuality.HighQuality;
                g.TextRenderingHint = TextRenderingHint.AntiAlias;
                Dibujar(root, g, new Estilo());
            }
            if (jpg)
            {
                ImageCodecInfo enc = null;
                foreach (ImageCodecInfo c in ImageCodecInfo.GetImageEncoders())
                    if (c.MimeType == "image/jpeg") enc = c;
                using (EncoderParameters ep = new EncoderParameters(1))
                {
                    ep.Param[0] = new EncoderParameter(System.Drawing.Imaging.Encoder.Quality, (long)Math.Max(30, Math.Min(100, calidad)));
                    using (Bitmap b24 = new Bitmap(pw, ph, PixelFormat.Format24bppRgb))
                    {
                        b24.SetResolution(dpi, dpi);
                        using (Graphics g2 = Graphics.FromImage(b24)) { g2.Clear(Color.White); g2.DrawImageUnscaled(bmp, 0, 0); }
                        b24.Save(sal, enc, ep);
                    }
                }
            }
            else
                bmp.Save(sal, ImageFormat.Png);
        }
        return "";
    }

    static void Dibujar(XmlElement padre, Graphics g, Estilo st)
    {
        foreach (XmlNode n in padre.ChildNodes)
        {
            XmlElement e = n as XmlElement;
            if (e == null) continue;
            Estilo s = st.Con(e);
            switch (e.LocalName)
            {
                case "defs":
                    foreach (XmlNode cn in e.ChildNodes)
                    {
                        XmlElement cp = cn as XmlElement;
                        if (cp == null || cp.LocalName != "clipPath") continue;
                        GraphicsPath gp = new GraphicsPath(FillMode.Winding);
                        foreach (XmlNode pn in cp.ChildNodes)
                        {
                            XmlElement pe = pn as XmlElement;
                            if (pe != null && pe.LocalName == "path")
                                gp.AddPath(Trayectoria(pe.GetAttribute("d")), false);
                        }
                        clips[cp.GetAttribute("id")] = gp;
                    }
                    break;
                case "g":
                case "svg":
                    {
                        GraphicsState gs = g.Save();
                        string cl = A(e, "clip-path");
                        if (cl != null)
                        {
                            Match m = Regex.Match(cl, @"url\(\s*#([^)\s]+)\s*\)");
                            if (m.Success && clips.ContainsKey(m.Groups[1].Value))
                                g.SetClip(clips[m.Groups[1].Value], CombineMode.Intersect);
                        }
                        Dibujar(e, g, s);
                        g.Restore(gs);
                    }
                    break;
                case "path":
                    using (GraphicsPath p = Trayectoria(e.GetAttribute("d"))) Pintar(g, p, s);
                    break;
                case "circle":
                    {
                        float cx = Num(e.GetAttribute("cx")), cy = Num(e.GetAttribute("cy")), r = Num(e.GetAttribute("r"));
                        if (r > 0)
                            using (GraphicsPath p = new GraphicsPath())
                            {
                                p.AddEllipse(cx - r, cy - r, 2 * r, 2 * r);
                                Pintar(g, p, s);
                            }
                    }
                    break;
                case "text":
                    Texto(g, e, s);
                    break;
            }
        }
    }

    static Color Col(string c, float op)
    {
        int a = (int)Math.Round(Math.Max(0f, Math.Min(1f, op)) * 255);
        c = c.Trim();
        if (c.StartsWith("#"))
        {
            string hx = c.Substring(1);
            if (hx.Length == 3) hx = "" + hx[0] + hx[0] + hx[1] + hx[1] + hx[2] + hx[2];
            int v = int.Parse(hx.Substring(0, 6), NumberStyles.HexNumber);
            return Color.FromArgb(a, (v >> 16) & 255, (v >> 8) & 255, v & 255);
        }
        Color k = Color.FromName(c);
        return Color.FromArgb(a, k.R, k.G, k.B);
    }

    static bool Hay(string c) { return c != null && c != "none" && c != "transparent"; }

    static void Pintar(Graphics g, GraphicsPath p, Estilo s)
    {
        if (p.PointCount == 0) return;
        if (Hay(s.Fill) && s.FillOp > 0)
        {
            p.FillMode = s.FillRule == "evenodd" ? FillMode.Alternate : FillMode.Winding;
            using (SolidBrush b = new SolidBrush(Col(s.Fill, s.FillOp))) g.FillPath(b, p);
        }
        if (Hay(s.Stroke) && s.StrokeOp > 0 && s.StrokeWidth > 0)
        {
            using (Pen pen = new Pen(Col(s.Stroke, s.StrokeOp), s.StrokeWidth))
            {
                LineCap lc = s.Cap == "round" ? LineCap.Round : (s.Cap == "square" ? LineCap.Square : LineCap.Flat);
                pen.StartCap = lc; pen.EndCap = lc;
                pen.LineJoin = s.Join == "round" ? LineJoin.Round : (s.Join == "bevel" ? LineJoin.Bevel : LineJoin.MiterClipped);
                if (s.Dash != "none")
                {
                    List<float> d = new List<float>();
                    foreach (string t in s.Dash.Split(new char[] { ' ', ',' }, StringSplitOptions.RemoveEmptyEntries))
                        d.Add(Math.Max(0.01f, Num(t) / s.StrokeWidth));
                    if (d.Count % 2 == 1) d.AddRange(d.ToArray());
                    if (d.Count >= 2)
                    {
                        pen.DashPattern = d.ToArray();
                        pen.DashCap = s.Cap == "round" ? DashCap.Round : DashCap.Flat;
                    }
                }
                g.DrawPath(pen, p);
            }
        }
    }

    // ---- trayectorias: M L H V C A Z (absolutos y relativos)
    static GraphicsPath Trayectoria(string d)
    {
        GraphicsPath p = new GraphicsPath(FillMode.Winding);
        if (string.IsNullOrEmpty(d)) return p;
        MatchCollection tk = Regex.Matches(d, @"[A-Za-z]|[-+]?(\d+\.?\d*|\.\d+)([eE][-+]?\d+)?");
        int i = 0;
        char cmd = ' ';
        PointF cur = new PointF(0, 0), ini = cur;
        bool abierta = false;
        while (i < tk.Count)
        {
            string t = tk[i].Value;
            if (char.IsLetter(t[0])) { cmd = t[0]; i++; if (cmd == 'Z' || cmd == 'z') { if (abierta) p.CloseFigure(); cur = ini; abierta = false; } continue; }
            bool rel = char.IsLower(cmd);
            float ox = rel ? cur.X : 0f, oy = rel ? cur.Y : 0f;
            switch (char.ToUpper(cmd))
            {
                case 'M':
                    {
                        PointF q = new PointF(ox + F(tk, i), oy + F(tk, i + 1)); i += 2;
                        p.StartFigure(); cur = ini = q; abierta = true;
                        cmd = rel ? 'l' : 'L';          // pares siguientes = lineas
                    }
                    break;
                case 'L':
                    {
                        PointF q = new PointF(ox + F(tk, i), oy + F(tk, i + 1)); i += 2;
                        p.AddLine(cur, q); cur = q;
                    }
                    break;
                case 'H':
                    { PointF q = new PointF(ox + F(tk, i), cur.Y); i += 1; p.AddLine(cur, q); cur = q; }
                    break;
                case 'V':
                    { PointF q = new PointF(cur.X, oy + F(tk, i)); i += 1; p.AddLine(cur, q); cur = q; }
                    break;
                case 'C':
                    {
                        PointF c1 = new PointF(ox + F(tk, i), oy + F(tk, i + 1));
                        PointF c2 = new PointF(ox + F(tk, i + 2), oy + F(tk, i + 3));
                        PointF q = new PointF(ox + F(tk, i + 4), oy + F(tk, i + 5)); i += 6;
                        p.AddBezier(cur, c1, c2, q); cur = q;
                    }
                    break;
                case 'A':
                    {
                        float rx = F(tk, i), ry = F(tk, i + 1), fi = F(tk, i + 2);
                        bool grande = F(tk, i + 3) != 0, horario = F(tk, i + 4) != 0;
                        PointF q = new PointF(ox + F(tk, i + 5), oy + F(tk, i + 6)); i += 7;
                        Arco(p, cur, q, rx, ry, fi, grande, horario); cur = q;
                    }
                    break;
                default:
                    i++;
                    break;
            }
        }
        return p;
    }

    static float F(MatchCollection tk, int i)
    {
        return i < tk.Count ? float.Parse(tk[i].Value, IC) : 0f;
    }

    // Arco SVG (forma de extremos) -> curvas de Bezier (SVG 1.1, apendice F.6.5)
    static void Arco(GraphicsPath p, PointF a, PointF b, double rx, double ry, double fiGrados, bool grande, bool horario)
    {
        rx = Math.Abs(rx); ry = Math.Abs(ry);
        if (rx < 1e-9 || ry < 1e-9 || (Math.Abs(a.X - b.X) < 1e-6 && Math.Abs(a.Y - b.Y) < 1e-6))
        { p.AddLine(a, b); return; }
        double fi = fiGrados * Math.PI / 180, cf = Math.Cos(fi), sf = Math.Sin(fi);
        double dx = (a.X - b.X) / 2.0, dy = (a.Y - b.Y) / 2.0;
        double x1 = cf * dx + sf * dy, y1 = -sf * dx + cf * dy;
        double lam = x1 * x1 / (rx * rx) + y1 * y1 / (ry * ry);
        if (lam > 1) { double k = Math.Sqrt(lam); rx *= k; ry *= k; }
        double num = rx * rx * ry * ry - rx * rx * y1 * y1 - ry * ry * x1 * x1;
        double den = rx * rx * y1 * y1 + ry * ry * x1 * x1;
        double co = den > 0 ? Math.Sqrt(Math.Max(0, num / den)) : 0;
        if (grande == horario) co = -co;
        double cx1 = co * rx * y1 / ry, cy1 = -co * ry * x1 / rx;
        double cx = cf * cx1 - sf * cy1 + (a.X + b.X) / 2.0, cy = sf * cx1 + cf * cy1 + (a.Y + b.Y) / 2.0;
        double t1 = Math.Atan2((y1 - cy1) / ry, (x1 - cx1) / rx);
        double t2 = Math.Atan2((-y1 - cy1) / ry, (-x1 - cx1) / rx);
        double dt = t2 - t1;
        if (horario && dt < 0) dt += 2 * Math.PI;
        else if (!horario && dt > 0) dt -= 2 * Math.PI;
        int n = (int)Math.Ceiling(Math.Abs(dt) / (Math.PI / 2) - 1e-9);
        if (n < 1) n = 1;
        double paso = dt / n, k4 = 4.0 / 3.0 * Math.Tan(paso / 4);
        PointF ant = a;
        for (int j = 0; j < n; j++)
        {
            double ta = t1 + j * paso, tb = ta + paso;
            double ca = Math.Cos(ta), sa = Math.Sin(ta), cb = Math.Cos(tb), sb = Math.Sin(tb);
            PointF c1 = Pt(cx, cy, rx, ry, cf, sf, ca - k4 * sa, sa + k4 * ca);
            PointF c2 = Pt(cx, cy, rx, ry, cf, sf, cb + k4 * sb, sb - k4 * cb);
            PointF fin = (j == n - 1) ? b : Pt(cx, cy, rx, ry, cf, sf, cb, sb);
            p.AddBezier(ant, c1, c2, fin);
            ant = fin;
        }
    }

    static PointF Pt(double cx, double cy, double rx, double ry, double cf, double sf, double u, double v)
    {
        double x = rx * u, y = ry * v;
        return new PointF((float)(cx + cf * x - sf * y), (float)(cy + sf * x + cf * y));
    }

    // ---- textos: transform (translate rotate skewX scale), anclaje, textLength
    static Matrix Transformacion(string t)
    {
        Matrix m = new Matrix();
        if (string.IsNullOrEmpty(t)) return m;
        foreach (Match f in Regex.Matches(t, @"(\w+)\s*\(([^)]*)\)"))
        {
            List<float> a = new List<float>();
            foreach (Match nm in Regex.Matches(f.Groups[2].Value, @"[-+]?(\d+\.?\d*|\.\d+)([eE][-+]?\d+)?"))
                a.Add(float.Parse(nm.Value, IC));
            switch (f.Groups[1].Value)
            {
                case "translate": m.Translate(a.Count > 0 ? a[0] : 0, a.Count > 1 ? a[1] : 0); break;
                case "rotate": if (a.Count > 0) m.Rotate(a[0]); break;
                case "skewX": if (a.Count > 0) m.Shear((float)Math.Tan(a[0] * Math.PI / 180), 0); break;
                case "skewY": if (a.Count > 0) m.Shear(0, (float)Math.Tan(a[0] * Math.PI / 180)); break;
                case "scale": if (a.Count > 0) m.Scale(a[0], a.Count > 1 ? a[1] : a[0]); break;
                case "matrix": if (a.Count == 6) m.Multiply(new Matrix(a[0], a[1], a[2], a[3], a[4], a[5])); break;
            }
        }
        return m;
    }

    static void Texto(Graphics g, XmlElement e, Estilo s)
    {
        string txt = e.InnerText;
        if (string.IsNullOrEmpty(txt) || !Hay(s.Fill) || s.FontSize <= 0) return;
        FontStyle fs = FontStyle.Regular;
        if (s.Weight == "bold" || Num(s.Weight) >= 600) fs |= FontStyle.Bold;
        if (s.Style == "italic" || s.Style == "oblique") fs |= FontStyle.Italic;
        FontFamily ff;
        try { ff = new FontFamily(s.Font); } catch { ff = new FontFamily("Arial"); }
        if (!ff.IsStyleAvailable(fs)) fs = FontStyle.Regular;
        float asc = s.FontSize * ff.GetCellAscent(fs) / ff.GetEmHeight(fs);
        float x = Num(e.GetAttribute("x")), y = Num(e.GetAttribute("y"));

        using (StringFormat sf = (StringFormat)StringFormat.GenericTypographic.Clone())
        using (Font fuente = new Font(ff, s.FontSize, fs, GraphicsUnit.World))
        using (SolidBrush br = new SolidBrush(Col(s.Fill, s.FillOp)))
        using (Matrix m = Transformacion(A(e, "transform")))
        {
            sf.FormatFlags |= StringFormatFlags.MeasureTrailingSpaces | StringFormatFlags.NoWrap;
            GraphicsState gs = g.Save();
            g.MultiplyTransform(m);
            float ancho = g.MeasureString(txt, fuente, PointF.Empty, sf).Width;
            float sx = 1f, dx = 0f;
            float largo = Num(A(e, "textLength"));
            if (largo > 0 && ancho > 0) sx = largo / ancho;
            else if (s.Anchor == "middle") dx = -ancho / 2;
            else if (s.Anchor == "end") dx = -ancho;
            g.TranslateTransform(x, y);
            if (sx != 1f) g.ScaleTransform(sx, 1f);
            PointF o = new PointF(dx, -asc);
            if (curvas)
                using (GraphicsPath gp = new GraphicsPath())
                {
                    gp.AddString(txt, ff, (int)fs, s.FontSize, o, sf);
                    g.FillPath(br, gp);
                }
            else
                g.DrawString(txt, fuente, br, o, sf);
            g.Restore(gs);
        }
        ff.Dispose();
    }
}
'@

function Cargar-Conversor {
    if ('SvgAEmf' -as [type]) { return }
    $dir = Join-Path $env:LOCALAPPDATA 'ExportarImagen'
    if (-not (Test-Path $dir)) { New-Item -ItemType Directory -Path $dir | Out-Null }
    # se compila una vez y se reutiliza (el hash del codigo va en el nombre)
    $sha = [Security.Cryptography.SHA1]::Create()
    $hash = ([BitConverter]::ToString($sha.ComputeHash([Text.Encoding]::UTF8.GetBytes($cs)))).Replace('-', '').Substring(0, 12)
    $dll = Join-Path $dir "SvgAEmf_$hash.dll"
    if (-not (Test-Path $dll)) {
        Get-ChildItem $dir -Filter 'SvgAEmf_*.dll' -ErrorAction SilentlyContinue | Remove-Item -Force -ErrorAction SilentlyContinue
        Add-Type -TypeDefinition $cs -ReferencedAssemblies System.Drawing, System.Xml -OutputAssembly $dll -OutputType Library
    }
    Add-Type -Path $dll
}

function Con-Navegador {
    $nav = @("${env:ProgramFiles(x86)}\Microsoft\Edge\Application\msedge.exe",
             "$env:ProgramFiles\Microsoft\Edge\Application\msedge.exe",
             "$env:ProgramFiles\Google\Chrome\Application\chrome.exe",
             "${env:ProgramFiles(x86)}\Google\Chrome\Application\chrome.exe",
             "$env:LOCALAPPDATA\Google\Chrome\Application\chrome.exe") |
           Where-Object { $_ -and (Test-Path $_) } | Select-Object -First 1
    if (-not $nav) { throw 'no se encontro Microsoft Edge ni Google Chrome' }
    $inv = [Globalization.CultureInfo]::InvariantCulture
    $f = [string]::Format($inv, "{0:0.####}", $dpi / 96.0)
    $tmpDir = Join-Path $env:TEMP ("eim_" + [guid]::NewGuid().ToString("N"))
    $jpg = ($fmt -eq 'jpg')
    if ($jpg) { $png = "$tmpDir.png" } else { $png = $out }
    $uri = ([uri]$svg).AbsoluteUri
    $a = @("--headless=new", "--disable-gpu", "--hide-scrollbars", "--no-first-run",
           "--no-default-browser-check", "--disable-extensions",
           "--user-data-dir=`"$tmpDir`"", "--default-background-color=00000000",
           "--force-device-scale-factor=$f", "--window-size=$w,$h",
           "--screenshot=`"$png`"", "`"$uri`"")
    $p = Start-Process -FilePath $nav -ArgumentList $a -PassThru -WindowStyle Hidden
    if (-not $p.WaitForExit(60000)) { try { $p.Kill() } catch {} }
    for ($i = 0; $i -lt 40 -and -not (Test-Path $png); $i++) { Start-Sleep -Milliseconds 250 }
    Remove-Item $tmpDir -Recurse -Force -ErrorAction SilentlyContinue
    if (-not (Test-Path $png)) { throw 'el navegador no genero la imagen' }
    Add-Type -AssemblyName System.Drawing
    $bytes = [IO.File]::ReadAllBytes($png)
    $ms = New-Object IO.MemoryStream(, $bytes)
    $img = [Drawing.Image]::FromStream($ms)
    if ($jpg) {
        $bmp = New-Object Drawing.Bitmap($img.Width, $img.Height, [Drawing.Imaging.PixelFormat]::Format24bppRgb)
        $g = [Drawing.Graphics]::FromImage($bmp); $g.Clear([Drawing.Color]::White)
    } else {
        $bmp = New-Object Drawing.Bitmap($img.Width, $img.Height, [Drawing.Imaging.PixelFormat]::Format32bppArgb)
        $g = [Drawing.Graphics]::FromImage($bmp)
    }
    $g.DrawImage($img, 0, 0, $img.Width, $img.Height)
    $g.Dispose(); $img.Dispose(); $ms.Dispose()
    $bmp.SetResolution($dpi, $dpi)
    if ($jpg) {
        $enc = [Drawing.Imaging.ImageCodecInfo]::GetImageEncoders() | Where-Object { $_.MimeType -eq 'image/jpeg' }
        $ep = New-Object Drawing.Imaging.EncoderParameters(1)
        $ep.Param[0] = New-Object Drawing.Imaging.EncoderParameter([Drawing.Imaging.Encoder]::Quality, [long][Math]::Max(30, [Math]::Min(100, $q)))
        $bmp.Save($out, $enc, $ep)
        Remove-Item $png -Force -ErrorAction SilentlyContinue
    } else {
        $bmp.Save($out, [Drawing.Imaging.ImageFormat]::Png)
    }
    $bmp.Dispose()
}

# Lee una propiedad COM dejando pasar el error. Con la sintaxis normal ($xl.ActiveSheet)
# PowerShell oculta el fallo y devuelve $null, y "Excel ocupado" no se podia detectar.
# La coma evita que PowerShell despliegue las colecciones al devolverlas: sin ella, Shapes
# llega como $null en una hoja sin imagenes, o como la lista de imagenes si ya tiene.
function Leer-Prop($obj, [string]$nombre) {
    return , $obj.GetType().InvokeMember($nombre, [Reflection.BindingFlags]::GetProperty, $null, $obj, $null)
}

# Excel ocupado: editando una celda, cuadro abierto u otra macro en curso
function Es-Ocupado($err) {
    $hr = $err.Exception.GetBaseException().HResult
    return ($hr -eq -2147418111 -or $hr -eq -2147417846 -or $hr -eq -2146777998)
}

# Envia la imagen al Excel abierto. Reintenta unos segundos si Excel esta ocupado.
function Enviar-Excel {
    try { $xl = [Runtime.InteropServices.Marshal]::GetActiveObject('Excel.Application') }
    catch { return 'Excel: no esta abierto; la imagen solo se guardo como archivo.' }
    try { return (Insertar-EnExcel $xl) }
    finally { [void][Runtime.InteropServices.Marshal]::ReleaseComObject($xl) }
}

function Insertar-EnExcel($xl, [int]$intentos = 40) {
    for ($i = 0; $i -lt $intentos; $i++) {
        try {
            if ($excel -eq 'Macro') {
                $r = $xl.Run($macro, $out, [double]$w, [double]$h, $dwg)
                if ($r) { return "Excel: macro ${macro}: $r" } else { return "Excel: macro $macro ejecutada" }
            }
            # todo lo que puede fallar por "ocupado" se lee antes de insertar: asi un
            # reintento nunca duplica la imagen
            $hoja = Leer-Prop $xl 'ActiveSheet'
            if ($null -eq $hoja) { throw 'no hay un libro editable activo (Excel sin libros o en Vista protegida). Abra el libro, elija la celda y use EXPIMGEXCEL en AutoCAD' }
            $c = Leer-Prop $xl 'ActiveCell'
            if ($null -eq $c) { throw 'la hoja activa no tiene celdas (es un grafico). Elija una hoja normal y use EXPIMGEXCEL en AutoCAD' }
            $formas = Leer-Prop $hoja 'Shapes'
            $izq = Leer-Prop $c 'Left'; $sup = Leer-Prop $c 'Top'
            $destino = "$(Leer-Prop $hoja 'Name') > " + ($c.Address() -replace '\$', '')
            $s = $formas.AddPicture($out, 0, -1, $izq, $sup, -1, -1)
        } catch {
            if (Es-Ocupado $_) { Start-Sleep -Milliseconds 250; continue }
            throw
        }
        try { $s.Name = [IO.Path]::GetFileNameWithoutExtension($out) } catch {}
        return "Excel: imagen insertada en $destino"
    }
    throw 'Excel esta ocupado (celda en edicion o cuadro abierto). Pulse Esc en Excel y use EXPIMGEXCEL en AutoCAD'
}

$codigo = 0
try {
    if ($fmt -eq 'svg' -or $fmt -eq 'ninguno') {
        # sin conversion: el archivo ya existe (SVG o reenvio a Excel)
        if (-not (Test-Path $out)) { $codigo = 3; throw "no existe $out" }
    } else {
        if (Test-Path $out) { Remove-Item $out -Force }
    }
    if ($fmt -eq 'svg' -or $fmt -eq 'ninguno') {
    } elseif ($fmt -eq 'emf') {
        Cargar-Conversor
        $r = [SvgAEmf]::Convertir($svg, $out, ($emfTipo -ne 'clasico'), ($emfTexto -eq 'curvas'))
        if ($r) { throw $r }
    } elseif ($motor -eq 'navegador') {
        Con-Navegador
    } else {
        Cargar-Conversor
        $r = [SvgAEmf]::Rasterizar($svg, $out, $dpi, ($fmt -eq 'jpg'), $q)
        if ($r) { throw $r }
    }
    if (-not (Test-Path $out)) { $codigo = 3; throw 'no se genero la imagen' }
    $msgs.Add("OK $out")
    $msgs.Add(("Conversion: {0:0.0} s" -f $reloj.Elapsed.TotalSeconds))
    if ($tmp -eq 1) { Remove-Item $svg -Force -ErrorAction SilentlyContinue }
} catch {
    if ($codigo -eq 0) { $codigo = 4 }
    if ($tmp -eq 1) { Remove-Item $svg -Force -ErrorAction SilentlyContinue }
    $msgs.Add("ERROR $($_.Exception.Message)")
    try { ("{0}  {1}`r`n{2}" -f (Get-Date), $fmt, ($_ | Out-String)) | Set-Content -Path (Join-Path $env:TEMP 'ExportarImagen_error.txt') -Encoding ASCII } catch {}
}

if ($codigo -eq 0 -and $excel -ne 'No') {
    $t = $reloj.Elapsed.TotalSeconds
    try { $msgs.Add((Enviar-Excel)) }
    catch { $codigo = 5; $msgs.Add("ERROR Excel: $($_.Exception.GetBaseException().Message)") }
    $msgs.Add(("Excel: {0:0.0} s" -f ($reloj.Elapsed.TotalSeconds - $t)))
}
try { $msgs | Set-Content -Path $estado -Encoding UTF8 } catch {}
if ($codigo -ne 0 -and $aviso -eq 1) {
    try {
        $txt = ($msgs | Where-Object { $_ -like 'ERROR*' }) -join "`r`n"
        $tit = if ($codigo -eq 5) { 'La imagen se guardo, pero no se pudo enviar a Excel:' } else { 'No se completo la exportacion:' }
        [void](New-Object -ComObject WScript.Shell).Popup("$tit`r`n`r`n$txt`r`n`r`n$out", 15, 'ExportarImagen', 48)
    } catch {}
}
exit $codigo
