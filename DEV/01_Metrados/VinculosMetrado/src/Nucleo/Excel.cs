// Lectura directa de .xlsx / .xlsm sin Excel instalado: hojas, valores en caché y fórmulas de cada celda.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Xml;

namespace VinculosMetrado
{
    /// <summary>Una celda leída del libro: valor en caché (número o texto) y fórmula si la tiene.</summary>
    public sealed class CeldaXl
    {
        public int Fila, Col;
        public string Texto;          // valor mostrado como texto (también para números)
        public double? Numero;        // valor numérico en caché
        public string Formula;        // texto de la fórmula sin "=" (null si es constante)
        public bool Compartida;       // fórmula compartida copiada (sin texto propio): siempre tiene referencias
        public int Estilo;            // índice en cellXfs (formato original de la celda)
        public bool EsFormula => Formula != null || Compartida;
        public string Ref => RefXl.Ref(Fila, Col);
    }

    public sealed class HojaXl
    {
        public string Nombre;
        public int MaxFila, MaxCol;
        /// <summary>Fórmulas sin valor guardado: el archivo lo escribió otro programa y Excel aún no lo ha guardado calculado.</summary>
        public int SinValor;
        public readonly Dictionary<long, CeldaXl> Celdas = new Dictionary<long, CeldaXl>();
        // formato de la hoja: anchos de columna (caracteres), alto de fila (pt), ocultas y celdas combinadas
        public readonly Dictionary<int, double> AnchoCol = new Dictionary<int, double>();
        public readonly Dictionary<int, double> AltoFila = new Dictionary<int, double>();
        public readonly HashSet<int> ColOculta = new HashSet<int>();
        public readonly HashSet<int> FilaOculta = new HashSet<int>();
        public readonly Dictionary<int, int> EstiloCol = new Dictionary<int, int>();
        public readonly Dictionary<int, int> EstiloFila = new Dictionary<int, int>();
        public readonly List<(int f1, int c1, int f2, int c2)> Combinadas = new List<(int, int, int, int)>();
        public double AnchoDefecto = 8.43, AltoDefecto = 15;
        public bool SinCuadricula;
        public double Ancho(int c) => ColOculta.Contains(c) ? 0 : AnchoCol.TryGetValue(c, out var w) ? w : AnchoDefecto;
        public double Alto(int f) => FilaOculta.Contains(f) ? 0 : AltoFila.TryGetValue(f, out var h) ? h : AltoDefecto;
        /// <summary>Estilo efectivo: el de la celda, o el de su fila o columna si la celda no existe.</summary>
        public int EstiloDe(int f, int c) => Get(f, c)?.Estilo ?? (EstiloFila.TryGetValue(f, out var s) ? s : EstiloCol.TryGetValue(c, out s) ? s : 0);

        static long K(int f, int c) => ((long)f << 16) | (uint)c;
        public CeldaXl Get(int f, int c) => Celdas.TryGetValue(K(f, c), out var x) ? x : null;
        public string Texto(int f, int c) => Get(f, c)?.Texto?.Trim() ?? "";
        internal void Poner(CeldaXl c)
        {
            Celdas[K(c.Fila, c.Col)] = c;
            if (c.Fila > MaxFila) MaxFila = c.Fila;
            if (c.Col > MaxCol) MaxCol = c.Col;
        }
    }

    /// <summary>Libro de Excel leído del disco. Las hojas se leen al pedirlas y quedan en memoria.</summary>
    public sealed class LibroXl
    {
        public string Ruta;
        public DateTime Fecha;
        public readonly List<string> NombresHojas = new List<string>();
        readonly Dictionary<string, string> rutaHoja = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        readonly Dictionary<string, HojaXl> cache = new Dictionary<string, HojaXl>(StringComparer.OrdinalIgnoreCase);
        List<string> compartidas = new List<string>();
        public Estilos Estilos = new Estilos();
        byte[] datos;

        /// <summary>Lee la lista de hojas y los textos compartidos. Funciona aunque Excel tenga el archivo abierto.</summary>
        public static LibroXl Leer(string ruta)
        {
            byte[] bytes;
            using (var fs = new FileStream(ruta, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            using (var ms = new MemoryStream())
            {
                fs.CopyTo(ms);
                bytes = ms.ToArray();
            }
            var l = Desde(bytes);
            l.Ruta = ruta;
            l.Fecha = File.GetLastWriteTime(ruta);
            return l;
        }

        public static LibroXl Desde(byte[] bytes)
        {
            var l = new LibroXl { datos = bytes };
            using (var zip = new ZipArchive(new MemoryStream(bytes), ZipArchiveMode.Read))
            {
                var rels = new Dictionary<string, string>();
                var er = zip.GetEntry("xl/_rels/workbook.xml.rels");
                if (er != null)
                    using (var r = XmlReader.Create(er.Open()))
                        while (r.Read())
                            if (r.NodeType == XmlNodeType.Element && r.LocalName == "Relationship")
                            {
                                var t = r.GetAttribute("Target") ?? "";
                                t = t.StartsWith("/") ? t.TrimStart('/') : "xl/" + t;
                                rels[r.GetAttribute("Id") ?? ""] = t;
                            }
                var ew = zip.GetEntry("xl/workbook.xml") ?? throw new InvalidDataException("El archivo no es un libro de Excel (.xlsx/.xlsm).");
                using (var r = XmlReader.Create(ew.Open()))
                    while (r.Read())
                        if (r.NodeType == XmlNodeType.Element && r.LocalName == "sheet")
                        {
                            var nombre = r.GetAttribute("name");
                            string id = null;
                            for (int i = 0; i < r.AttributeCount; i++)
                            {
                                r.MoveToAttribute(i);
                                if (r.LocalName == "id") id = r.Value;
                            }
                            r.MoveToElement();
                            if (nombre != null && id != null && rels.TryGetValue(id, out var t))
                            {
                                l.NombresHojas.Add(nombre);
                                l.rutaHoja[nombre] = t;
                            }
                        }
                var es = zip.GetEntry("xl/sharedStrings.xml");
                if (es != null) l.compartidas = LeerCompartidas(es.Open());
                try
                {
                    var tema = zip.Entries.FirstOrDefault(x => x.FullName.StartsWith("xl/theme/", StringComparison.OrdinalIgnoreCase) && x.FullName.EndsWith(".xml"));
                    if (tema != null) l.Estilos.LeerTema(tema.Open());
                    var est = zip.GetEntry("xl/styles.xml");
                    if (est != null) l.Estilos.Leer(est.Open());
                }
                catch { /* sin formato: se muestra plano */ }
            }
            return l;
        }

        static List<string> LeerCompartidas(Stream s)
        {
            var res = new List<string>();
            // Ojo: ReadElementContentAsString deja el lector en el nodo siguiente, por eso no se llama a Read después.
            using (var r = XmlReader.Create(s))
            {
                StringBuilder sb = null;
                bool enFonetica = false;
                r.Read();
                while (!r.EOF)
                {
                    if (r.NodeType == XmlNodeType.Element)
                    {
                        if (r.LocalName == "si") { sb = new StringBuilder(); if (r.IsEmptyElement) { res.Add(""); sb = null; } }
                        else if (r.LocalName == "rPh") enFonetica = !r.IsEmptyElement;
                        else if (r.LocalName == "t" && !r.IsEmptyElement)
                        {
                            var txt = r.ReadElementContentAsString();
                            if (sb != null && !enFonetica) sb.Append(txt);
                            continue;
                        }
                    }
                    else if (r.NodeType == XmlNodeType.EndElement)
                    {
                        if (r.LocalName == "si" && sb != null) { res.Add(sb.ToString()); sb = null; }
                        else if (r.LocalName == "rPh") enFonetica = false;
                    }
                    r.Read();
                }
            }
            return res;
        }

        public HojaXl Hoja(string nombre)
        {
            if (nombre == null) return null;
            if (cache.TryGetValue(nombre, out var h)) return h;
            if (!rutaHoja.TryGetValue(nombre, out var ruta)) return null;
            using (var zip = new ZipArchive(new MemoryStream(datos), ZipArchiveMode.Read))
            {
                var e = zip.GetEntry(ruta);
                if (e == null) return null;
                h = LeerHoja(e.Open(), compartidas);
            }
            h.Nombre = NombresHojas.First(n => n.Equals(nombre, StringComparison.OrdinalIgnoreCase));
            cache[nombre] = h;
            return h;
        }

        static HojaXl LeerHoja(Stream s, List<string> sst)
        {
            var h = new HojaXl();
            using (var r = XmlReader.Create(s, new XmlReaderSettings { IgnoreWhitespace = false }))
            {
                CeldaXl c = null;
                string tipo = null, v = null;
                bool hayV = false;
                StringBuilder inl = null;
                int filaActual = 0, colAuto = 0;
                // Ojo: ReadElementContentAsString deja el lector en el nodo siguiente, por eso se usa "continue".
                r.Read();
                while (!r.EOF)
                {
                    if (r.NodeType == XmlNodeType.Element)
                    {
                        switch (r.LocalName)
                        {
                            case "row":
                                if (int.TryParse(r.GetAttribute("r"), out int fr)) filaActual = fr; else filaActual++;
                                colAuto = 0;
                                if (double.TryParse(r.GetAttribute("ht"), NumberStyles.Float, CultureInfo.InvariantCulture, out double ht)) h.AltoFila[filaActual] = ht;
                                if (r.GetAttribute("hidden") == "1") h.FilaOculta.Add(filaActual);
                                if (r.GetAttribute("customFormat") == "1" && int.TryParse(r.GetAttribute("s"), out int sf)) h.EstiloFila[filaActual] = sf;
                                break;
                            case "col":
                                {
                                    int.TryParse(r.GetAttribute("min"), out int c1); int.TryParse(r.GetAttribute("max"), out int c2);
                                    double.TryParse(r.GetAttribute("width"), NumberStyles.Float, CultureInfo.InvariantCulture, out double w);
                                    bool oculta = r.GetAttribute("hidden") == "1";
                                    int.TryParse(r.GetAttribute("style"), out int sc);
                                    for (int k = c1; k <= Math.Min(c2, c1 + 200); k++)
                                    {
                                        if (w > 0) h.AnchoCol[k] = w;
                                        if (oculta) h.ColOculta.Add(k);
                                        if (sc > 0) h.EstiloCol[k] = sc;
                                    }
                                    break;
                                }
                            case "sheetFormatPr":
                                if (double.TryParse(r.GetAttribute("defaultRowHeight"), NumberStyles.Float, CultureInfo.InvariantCulture, out double dh)) h.AltoDefecto = dh;
                                if (double.TryParse(r.GetAttribute("defaultColWidth"), NumberStyles.Float, CultureInfo.InvariantCulture, out double dw)) h.AnchoDefecto = dw;
                                else if (double.TryParse(r.GetAttribute("baseColWidth"), NumberStyles.Float, CultureInfo.InvariantCulture, out double bw)) h.AnchoDefecto = bw + 0.71;
                                break;
                            case "sheetView":
                                if (r.GetAttribute("showGridLines") == "0") h.SinCuadricula = true;
                                break;
                            case "mergeCell":
                                {
                                    var rg = (r.GetAttribute("ref") ?? "").Split(':');
                                    if (rg.Length == 2 && RefXl.Parse(rg[0], out int f1, out int k1) && RefXl.Parse(rg[1], out int f2, out int k2))
                                        h.Combinadas.Add((Math.Min(f1, f2), Math.Min(k1, k2), Math.Max(f1, f2), Math.Max(k1, k2)));
                                    break;
                                }
                            case "c":
                                {
                                    var nueva = new CeldaXl();
                                    var rf = r.GetAttribute("r");
                                    if (rf != null && RefXl.Parse(rf, out int f, out int col)) { nueva.Fila = f; nueva.Col = col; colAuto = col; }
                                    else { nueva.Fila = filaActual; nueva.Col = ++colAuto; }
                                    tipo = r.GetAttribute("t");
                                    v = null; inl = null; hayV = false;
                                    if (int.TryParse(r.GetAttribute("s"), out int st)) nueva.Estilo = st;
                                    if (r.IsEmptyElement) { if (nueva.Estilo != 0) h.Poner(nueva); c = null; }   // celda vacía con formato
                                    else c = nueva;
                                    break;
                                }
                            case "f":
                                if (c != null)
                                {
                                    bool compartida = r.GetAttribute("t") == "shared";
                                    if (r.IsEmptyElement)
                                    {
                                        if (compartida) c.Compartida = true; else c.Formula = "";
                                        break;
                                    }
                                    string txt = r.ReadElementContentAsString();
                                    if (txt.Length > 0) c.Formula = txt;
                                    else if (compartida) c.Compartida = true;
                                    else c.Formula = "";
                                    continue;
                                }
                                break;
                            case "v":
                                hayV = true;
                                if (c != null && !r.IsEmptyElement) { v = r.ReadElementContentAsString(); continue; }
                                break;
                            case "is":
                                inl = new StringBuilder();
                                break;
                            case "t":
                                if (inl != null && !r.IsEmptyElement) { inl.Append(r.ReadElementContentAsString()); continue; }
                                break;
                        }
                    }
                    else if (r.NodeType == XmlNodeType.EndElement && r.LocalName == "c" && c != null)
                    {
                        Completar(c, tipo, v, inl, sst);
                        if (c.EsFormula && !hayV) h.SinValor++;
                        h.Poner(c);
                        c = null;
                    }
                    r.Read();
                }
            }
            return h;
        }

        static void Completar(CeldaXl c, string tipo, string v, StringBuilder inl, List<string> sst)
        {
            switch (tipo)
            {
                case "s":
                    if (int.TryParse(v, out int i) && i >= 0 && i < sst.Count) c.Texto = sst[i];
                    break;
                case "inlineStr":
                    c.Texto = inl?.ToString();
                    break;
                case "str":
                case "e":
                    c.Texto = v;
                    break;
                case "b":
                    c.Texto = v == "1" ? "VERDADERO" : "FALSO";
                    break;
                default:
                    if (v != null && double.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out double d))
                    {
                        c.Numero = d;
                        c.Texto = d.ToString(CultureInfo.InvariantCulture);
                    }
                    else c.Texto = v;
                    break;
            }
        }
    }

    // ======================================================= formato original (styles.xml)

    public sealed class FuenteXl
    {
        public string Nombre = "Calibri";
        public double Tamano = 11;
        public bool Negrita, Cursiva, Subrayado;
        public uint? Color;               // ARGB
    }

    public sealed class BordeXl
    {
        public string Izq, Der, Sup, Inf;  // estilo ("thin", "medium", "thick", "double", "hair", "dotted"...) o null
        public uint? CIzq, CDer, CSup, CInf;
    }

    public sealed class EstiloXl
    {
        public FuenteXl Fuente = new FuenteXl();
        public uint? Fondo;               // ARGB del relleno sólido
        public BordeXl Borde = new BordeXl();
        public string Formato = "General";
        public string AlinH = "", AlinV = "bottom";
        public bool Ajustar;              // ajustar texto
        public int Sangria;
        public double Rotacion;
    }

    /// <summary>Estilos del libro: fuentes, rellenos, bordes, formatos de número y colores del tema.</summary>
    public sealed class Estilos
    {
        public readonly List<EstiloXl> Xf = new List<EstiloXl>();
        readonly List<uint> tema = new List<uint>();
        static readonly EstiloXl Normal = new EstiloXl();

        public EstiloXl De(int i) => i >= 0 && i < Xf.Count ? Xf[i] : (Xf.Count > 0 ? Xf[0] : Normal);

        static readonly Dictionary<int, string> FormatosBase = new Dictionary<int, string>
        {
            [0] = "General", [1] = "0", [2] = "0.00", [3] = "#,##0", [4] = "#,##0.00", [9] = "0%", [10] = "0.00%", [11] = "0.00E+00",
            [12] = "# ?/?", [14] = "dd/mm/yyyy", [37] = "#,##0 ;(#,##0)", [38] = "#,##0 ;[Red](#,##0)", [39] = "#,##0.00;(#,##0.00)",
            [40] = "#,##0.00;[Red](#,##0.00)", [49] = "@",
        };

        // paleta indexada por defecto de Excel (0-63)
        static readonly uint[] Indexados =
        {
            0xFF000000, 0xFFFFFFFF, 0xFFFF0000, 0xFF00FF00, 0xFF0000FF, 0xFFFFFF00, 0xFFFF00FF, 0xFF00FFFF,
            0xFF000000, 0xFFFFFFFF, 0xFFFF0000, 0xFF00FF00, 0xFF0000FF, 0xFFFFFF00, 0xFFFF00FF, 0xFF00FFFF,
            0xFF800000, 0xFF008000, 0xFF000080, 0xFF808000, 0xFF800080, 0xFF008080, 0xFFC0C0C0, 0xFF808080,
            0xFF9999FF, 0xFF993366, 0xFFFFFFCC, 0xFFCCFFFF, 0xFF660066, 0xFFFF8080, 0xFF0066CC, 0xFFCCCCFF,
            0xFF000080, 0xFFFF00FF, 0xFFFFFF00, 0xFF00FFFF, 0xFF800080, 0xFF800000, 0xFF008080, 0xFF0000FF,
            0xFF00CCFF, 0xFFCCFFFF, 0xFFCCFFCC, 0xFFFFFF99, 0xFF99CCFF, 0xFFFF99CC, 0xFFCC99FF, 0xFFFFCC99,
            0xFF3366FF, 0xFF33CCCC, 0xFF99CC00, 0xFFFFCC00, 0xFFFF9900, 0xFFFF6600, 0xFF666699, 0xFF969696,
            0xFF003366, 0xFF339966, 0xFF003300, 0xFF333300, 0xFF993300, 0xFF993366, 0xFF333399, 0xFF333333,
        };

        /// <summary>Colores del tema en el orden que usa Excel: lt1, dk1, lt2, dk2, accent1-6, hlink, folHlink.</summary>
        public void LeerTema(Stream s)
        {
            var orden = new[] { "lt1", "dk1", "lt2", "dk2", "accent1", "accent2", "accent3", "accent4", "accent5", "accent6", "hlink", "folHlink" };
            var porNombre = new Dictionary<string, uint>();
            using (var r = XmlReader.Create(s))
            {
                string actual = null;
                bool enEsquema = false;
                while (r.Read())
                {
                    if (r.NodeType == XmlNodeType.Element)
                    {
                        if (r.LocalName == "clrScheme") enEsquema = true;
                        else if (enEsquema && orden.Contains(r.LocalName)) actual = r.LocalName;
                        else if (actual != null && r.LocalName == "srgbClr") { porNombre[actual] = 0xFF000000 | Hex(r.GetAttribute("val")); actual = null; }
                        else if (actual != null && r.LocalName == "sysClr") { porNombre[actual] = 0xFF000000 | Hex(r.GetAttribute("lastClr") ?? (actual == "dk1" ? "000000" : "FFFFFF")); actual = null; }
                    }
                    else if (r.NodeType == XmlNodeType.EndElement && r.LocalName == "clrScheme") break;
                }
            }
            tema.Clear();
            foreach (var n in orden) tema.Add(porNombre.TryGetValue(n, out var c) ? c : 0xFF000000);
        }

        static uint Hex(string h)
        {
            if (string.IsNullOrEmpty(h)) return 0;
            uint.TryParse(h, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out uint v);
            return v;
        }

        /// <summary>Color de un elemento &lt;color&gt;/&lt;fgColor&gt;: rgb, theme (+ tint) o indexed.</summary>
        uint? Color(XmlReader r)
        {
            if (r.GetAttribute("auto") == "1") return null;
            uint? c = null;
            var rgb = r.GetAttribute("rgb");
            if (rgb != null) { var v = Hex(rgb); c = rgb.Length <= 6 ? 0xFF000000 | v : v; }
            else if (int.TryParse(r.GetAttribute("theme"), out int t) && t >= 0 && t < tema.Count) c = tema[t];
            else if (int.TryParse(r.GetAttribute("indexed"), out int ix)) c = ix >= 0 && ix < Indexados.Length ? Indexados[ix] : (uint?)null;
            if (c != null && double.TryParse(r.GetAttribute("tint"), NumberStyles.Float, CultureInfo.InvariantCulture, out double tint) && tint != 0)
                c = Tinte(c.Value, tint);
            return c;
        }

        /// <summary>Aplica el "tint" de Excel en espacio HSL.</summary>
        static uint Tinte(uint argb, double tint)
        {
            double r = ((argb >> 16) & 255) / 255.0, g = ((argb >> 8) & 255) / 255.0, b = (argb & 255) / 255.0;
            double max = Math.Max(r, Math.Max(g, b)), min = Math.Min(r, Math.Min(g, b)), l = (max + min) / 2, h = 0, s = 0;
            if (max != min)
            {
                double d = max - min;
                s = l > 0.5 ? d / (2 - max - min) : d / (max + min);
                h = max == r ? (g - b) / d + (g < b ? 6 : 0) : max == g ? (b - r) / d + 2 : (r - g) / d + 4;
                h /= 6;
            }
            l = tint < 0 ? l * (1 + tint) : l * (1 - tint) + tint;
            double Q(double p, double q, double t) { if (t < 0) t += 1; if (t > 1) t -= 1; return t < 1.0 / 6 ? p + (q - p) * 6 * t : t < 0.5 ? q : t < 2.0 / 3 ? p + (q - p) * (2.0 / 3 - t) * 6 : p; }
            double rr, gg, bb;
            if (s == 0) rr = gg = bb = l;
            else
            {
                double q = l < 0.5 ? l * (1 + s) : l + s - l * s, p = 2 * l - q;
                rr = Q(p, q, h + 1.0 / 3); gg = Q(p, q, h); bb = Q(p, q, h - 1.0 / 3);
            }
            uint B(double x) => (uint)Math.Round(Math.Max(0, Math.Min(1, x)) * 255);
            return 0xFF000000 | (B(rr) << 16) | (B(gg) << 8) | B(bb);
        }

        public void Leer(Stream s)
        {
            var formatos = new Dictionary<int, string>(FormatosBase);
            var fuentes = new List<FuenteXl>();
            var rellenos = new List<uint?>();
            var bordes = new List<BordeXl>();
            using (var r = XmlReader.Create(s))
            {
                string seccion = null;
                FuenteXl f = null; BordeXl b = null; string lado = null; bool enRelleno = false; uint? fondo = null; string patron = null;
                EstiloXl xf = null;
                while (r.Read())
                {
                    if (r.NodeType == XmlNodeType.Element)
                    {
                        switch (r.LocalName)
                        {
                            case "numFmt":
                                if (int.TryParse(r.GetAttribute("numFmtId"), out int nid)) formatos[nid] = r.GetAttribute("formatCode") ?? "General";
                                break;
                            case "fonts": case "fills": case "borders": case "cellXfs": case "cellStyleXfs": case "dxfs":
                                seccion = r.LocalName; break;
                            case "font":
                                if (seccion == "fonts") { f = new FuenteXl(); fuentes.Add(f); }
                                break;
                            case "b": if (f != null && seccion == "fonts") f.Negrita = r.GetAttribute("val") != "0"; break;
                            case "i": if (f != null && seccion == "fonts") f.Cursiva = r.GetAttribute("val") != "0"; break;
                            case "u": if (f != null && seccion == "fonts") f.Subrayado = r.GetAttribute("val") != "none"; break;
                            case "sz":
                                if (f != null && seccion == "fonts" && double.TryParse(r.GetAttribute("val"), NumberStyles.Float, CultureInfo.InvariantCulture, out double sz)) f.Tamano = sz;
                                break;
                            case "name": if (f != null && seccion == "fonts") f.Nombre = r.GetAttribute("val") ?? f.Nombre; break;
                            case "color":
                                if (seccion == "fonts" && f != null) f.Color = Color(r);
                                else if (seccion == "borders" && b != null && lado != null)
                                {
                                    var c = Color(r);
                                    if (lado == "left") b.CIzq = c; else if (lado == "right") b.CDer = c; else if (lado == "top") b.CSup = c; else if (lado == "bottom") b.CInf = c;
                                }
                                break;
                            case "fill":
                                if (seccion == "fills") { enRelleno = true; fondo = null; patron = null; if (r.IsEmptyElement) { rellenos.Add(null); enRelleno = false; } }
                                break;
                            case "patternFill": if (enRelleno) patron = r.GetAttribute("patternType"); break;
                            case "fgColor": if (enRelleno && patron != null && patron != "none") fondo = Color(r); break;
                            case "bgColor": if (enRelleno && patron != null && patron != "none" && patron != "solid" && fondo == null) fondo = Color(r); break;
                            case "stop": break;
                            case "border":
                                if (seccion == "borders") { b = new BordeXl(); bordes.Add(b); }
                                break;
                            case "left": case "right": case "top": case "bottom": case "start": case "end":
                                if (seccion == "borders" && b != null)
                                {
                                    lado = r.LocalName == "start" ? "left" : r.LocalName == "end" ? "right" : r.LocalName;
                                    var st = r.GetAttribute("style");
                                    if (lado == "left") b.Izq = st; else if (lado == "right") b.Der = st; else if (lado == "top") b.Sup = st; else b.Inf = st;
                                    if (r.IsEmptyElement) lado = null;
                                }
                                break;
                            case "xf":
                                if (seccion == "cellXfs")
                                {
                                    xf = new EstiloXl();
                                    if (int.TryParse(r.GetAttribute("fontId"), out int fi) && fi < fuentes.Count) xf.Fuente = fuentes[fi];
                                    if (int.TryParse(r.GetAttribute("fillId"), out int li) && li < rellenos.Count) xf.Fondo = rellenos[li];
                                    if (int.TryParse(r.GetAttribute("borderId"), out int bi) && bi < bordes.Count) xf.Borde = bordes[bi];
                                    if (int.TryParse(r.GetAttribute("numFmtId"), out int ni) && formatos.TryGetValue(ni, out var fc)) xf.Formato = fc;
                                    Xf.Add(xf);
                                    if (r.IsEmptyElement) xf = null;
                                }
                                break;
                            case "alignment":
                                if (xf != null)
                                {
                                    xf.AlinH = r.GetAttribute("horizontal") ?? "";
                                    xf.AlinV = r.GetAttribute("vertical") ?? "bottom";
                                    xf.Ajustar = r.GetAttribute("wrapText") == "1";
                                    int.TryParse(r.GetAttribute("indent"), out xf.Sangria);
                                    double.TryParse(r.GetAttribute("textRotation"), NumberStyles.Float, CultureInfo.InvariantCulture, out xf.Rotacion);
                                }
                                break;
                        }
                    }
                    else if (r.NodeType == XmlNodeType.EndElement)
                    {
                        switch (r.LocalName)
                        {
                            case "fonts": case "fills": case "borders": case "cellXfs": case "cellStyleXfs": case "dxfs": seccion = null; break;
                            case "font": f = null; break;
                            case "fill": if (enRelleno) { rellenos.Add(fondo); enRelleno = false; } break;
                            case "border": b = null; break;
                            case "left": case "right": case "top": case "bottom": case "start": case "end": lado = null; break;
                            case "xf": xf = null; break;
                        }
                    }
                }
            }
        }

        // ------------------------------------------------ formato de número

        /// <summary>Texto de una celda como lo mostraría Excel (aproximado: números, %, miles, decimales y literales).</summary>
        public static string Mostrar(CeldaXl c, EstiloXl e, CultureInfo cul)
        {
            if (c == null) return "";
            if (c.Numero == null) return c.Texto ?? "";
            double v = c.Numero.Value;
            var fmt = e?.Formato ?? "General";
            if (fmt == "@" ) return c.Texto ?? "";
            if (fmt.Equals("General", StringComparison.OrdinalIgnoreCase) || fmt.Length == 0)
                return Math.Abs(v) >= 1e11 || (Math.Abs(v) < 1e-9 && v != 0) ? v.ToString("0.#####E+0", cul) : Math.Round(v, 10 - Math.Max(0, (int)Math.Floor(Math.Log10(Math.Abs(v) + 1e-300)) + 1)).ToString("0.##########", cul);
            if (fmt.IndexOf("yy", StringComparison.OrdinalIgnoreCase) >= 0 || fmt.IndexOf("dd", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                try { return DateTime.FromOADate(v).ToString("dd/MM/yyyy", cul); } catch { return v.ToString(cul); }
            }
            var secciones = Partir(fmt);
            string sec = v < 0 && secciones.Count > 1 ? secciones[1] : v == 0 && secciones.Count > 2 ? secciones[2] : secciones[0];
            bool sinSigno = v < 0 && secciones.Count > 1;
            var net = ANet(sec);
            if (net.Trim().Length == 0) return "";
            try { return (sinSigno ? Math.Abs(v) : v).ToString(net, cul); }
            catch { return v.ToString(cul); }
        }

        static List<string> Partir(string f)
        {
            var res = new List<string>(); var sb = new StringBuilder(); bool q = false;
            for (int i = 0; i < f.Length; i++)
            {
                char ch = f[i];
                if (ch == '"') q = !q;
                if (ch == '\\' && i + 1 < f.Length) { sb.Append(ch).Append(f[++i]); continue; }
                if (ch == ';' && !q) { res.Add(sb.ToString()); sb.Clear(); continue; }
                sb.Append(ch);
            }
            res.Add(sb.ToString());
            return res;
        }

        /// <summary>Formato de Excel a formato personalizado de .NET: quita [color], [$-xx], _x, *x y escapa literales.</summary>
        static string ANet(string f)
        {
            var sb = new StringBuilder(); bool q = false;
            for (int i = 0; i < f.Length; i++)
            {
                char ch = f[i];
                if (q) { if (ch == '"') { q = false; sb.Append('"'); } else sb.Append(ch); continue; }
                switch (ch)
                {
                    case '"': q = true; sb.Append('"'); break;
                    case '[': { int j = f.IndexOf(']', i); if (j < 0) j = f.Length - 1; var dentro = f.Substring(i + 1, Math.Max(0, j - i - 1)); if (dentro.StartsWith("$") && dentro.Length > 1) { var sim = dentro.Substring(1).Split('-')[0]; if (sim.Length > 0) sb.Append('"').Append(sim).Append('"'); } i = j; break; }
                    case '_': i++; sb.Append(' '); break;
                    case '*': i++; break;
                    case '\\': if (i + 1 < f.Length) { sb.Append('"').Append(f[++i]).Append('"'); } break;
                    case '?': sb.Append('0'); break;
                    case '0': case '#': case '.': case ',': case '%': case 'E': case 'e': case '+': case '-': sb.Append(ch); break;
                    case ' ': case '(': case ')': case '$': case '/': case ':': sb.Append('"').Append(ch).Append('"'); break;
                    default: sb.Append('"').Append(ch).Append('"'); break;
                }
            }
            return sb.ToString();
        }
    }

    /// <summary>Referencias A1.</summary>
    public static class RefXl
    {
        public static string Letras(int col)
        {
            var sb = new StringBuilder();
            while (col > 0) { int m = (col - 1) % 26; sb.Insert(0, (char)('A' + m)); col = (col - 1) / 26; }
            return sb.ToString();
        }

        public static string Ref(int fila, int col) => Letras(col) + fila;

        public static bool Parse(string s, out int fila, out int col)
        {
            fila = col = 0;
            if (string.IsNullOrEmpty(s)) return false;
            s = s.Replace("$", "").Trim().ToUpperInvariant();
            int i = 0;
            while (i < s.Length && s[i] >= 'A' && s[i] <= 'Z') { col = col * 26 + (s[i] - 'A' + 1); i++; }
            if (i == 0 || i == s.Length) return false;
            return int.TryParse(s.Substring(i), NumberStyles.None, CultureInfo.InvariantCulture, out fila) && fila > 0;
        }
    }
}
