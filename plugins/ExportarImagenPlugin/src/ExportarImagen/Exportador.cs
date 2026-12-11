using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using Autodesk.AutoCAD.Colors;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using AcCore = Autodesk.AutoCAD.ApplicationServices.Core.Application;

namespace ExportarImagen
{
    /// Propiedades efectivas de una entidad (o del bloque que la contiene)
    sealed class Props
    {
        public int R, G, B;
        public string Lt = "CONTINUOUS";
        public double LwMm;
        public double Op = 1.0;
        public double LtScale = 1.0;
        public Capa Capa;
    }

    sealed class Capa
    {
        public string Nombre;
        public int R, G, B;
        public string Lt;
        public double LwMm;
        public double Op = 1.0;
        public bool Visible = true;
    }

    /// Convierte entidades de AutoCAD en elementos SVG (px de pantalla con el zoom actual).
    /// Todo se hace en memoria: los bloques se recorren con su transformacion y lo demas
    /// (cotas, MTEXT, tablas, objetos de Civil 3D...) se descompone sin tocar el dibujo.
    sealed class Exportador
    {
        // --- parametros (los mismos que la version LISP)
        const double PPP = 96.0, LW_MIN = 0.10, LW_UNIF = 0.18;
        const double LUM_LIM = 0.60, LUM_OBJ = 0.40, LUMR_LIM = 0.85, LUMR_OBJ = 0.70;
        const string FUENTE = "Arial";
        const double FUENTE_K = 1.40, PASO = 1.0;
        const int PROF_MAX = 15;
        static readonly CultureInfo IC = CultureInfo.InvariantCulture;

        readonly Transaction tr;
        readonly Database db;
        readonly Config cfg;
        readonly Matrix3d w2e;          // WCS -> DCS (pantalla)
        readonly Vector3d vista;        // direccion de vista (WCS)
        public double K, X0, Y1;
        readonly double ltscaleG, lwDef;

        public readonly List<string> Salida = new List<string>();
        public readonly SortedDictionary<string, int> Omitidos = new SortedDictionary<string, int>();
        public readonly List<string> Errores = new List<string>();
        readonly Dictionary<ObjectId, Capa> capas = new Dictionary<ObjectId, Capa>();
        readonly Dictionary<string, double[]> lts = new Dictionary<string, double[]>(StringComparer.OrdinalIgnoreCase);
        readonly Dictionary<ObjectId, string[]> fuentes = new Dictionary<ObjectId, string[]>();

        public Exportador(Transaction tr, Database db, Config cfg, Matrix3d w2e, Vector3d vista)
        {
            this.tr = tr; this.db = db; this.cfg = cfg; this.w2e = w2e; this.vista = vista.GetNormal();
            ltscaleG = Convert.ToDouble(AcCore.GetSystemVariable("LTSCALE"), IC);
            lwDef = Convert.ToDouble(AcCore.GetSystemVariable("LWDEFAULT"), IC) / 100.0;
        }

        // ================= coordenadas y formato =================
        public static string N(double v)
        {
            v = Math.Round(v, 2);
            if (Math.Abs(v) < 0.005) return "0";
            return v.ToString("0.##", IC);
        }
        public Point2d Pt(Point3d w)
        {
            var d = w.TransformBy(w2e);
            return new Point2d((d.X - X0) * K, (Y1 - d.Y) * K);
        }
        string P(Point3d w) { var p = Pt(w); return N(p.X) + "," + N(p.Y); }
        static string P2(Point2d p) => N(p.X) + "," + N(p.Y);
        static double Mm(double mm) => mm * PPP / 25.4;
        bool Paralelo(Vector3d normal) => Math.Abs(normal.GetNormal().DotProduct(vista)) > 0.9999;

        // ================= colores =================
        static readonly int[][] Basicos = {
            new[]{0,0,0}, new[]{255,0,0}, new[]{255,255,0}, new[]{0,255,0}, new[]{0,255,255},
            new[]{0,0,255}, new[]{255,0,255}, new[]{0,0,0}, new[]{128,128,128}, new[]{192,192,192} };

        static int[] Hsv(double h, double s, double v)
        {
            h /= 60.0; int i = (int)Math.Floor(h); double f = h - i; i %= 6;
            double p = v * (1 - s), q = v * (1 - s * f), t = v * (1 - s * (1 - f));
            double[] r;
            switch (i) { case 0: r = new[] { v, t, p }; break; case 1: r = new[] { q, v, p }; break;
                         case 2: r = new[] { p, v, t }; break; case 3: r = new[] { p, q, v }; break;
                         case 4: r = new[] { t, p, v }; break; default: r = new[] { v, p, q }; break; }
            return new[] { (int)r[0], (int)r[1], (int)r[2] };
        }

        /// Indice ACI -> RGB (el 7 es negro, como en papel)
        static int[] Aci(int c)
        {
            c = Math.Abs(c);
            if (c >= 1 && c <= 9) return Basicos[c];
            if (c >= 10 && c <= 249)
            {
                int k = c - 10;
                double[] vs = { 255, 204, 153, 127, 76 };
                return Hsv((k / 10) * 15.0, (k % 10) % 2 == 0 ? 1.0 : 0.5, vs[(k % 10) / 2]);
            }
            if (c >= 250 && c <= 255) { int g = new[] { 51, 91, 132, 173, 214, 255 }[c - 250]; return new[] { g, g, g }; }
            return new[] { 0, 0, 0 };
        }

        static int[] Rgb(Color col)
        {
            if (col.ColorMethod == ColorMethod.ByColor) return new[] { (int)col.Red, (int)col.Green, (int)col.Blue };
            if (col.ColorMethod == ColorMethod.ByAci) return Aci(col.ColorIndex);
            return new[] { 0, 0, 0 };
        }

        int[] Ajusta(int r, int g, int b, bool relleno)
        {
            double l = (0.2126 * r + 0.7152 * g + 0.0722 * b) / 255.0;
            if (cfg.Modo == "Original") return new[] { r, g, b };
            if (cfg.Modo == "Negro")
            {
                if (!relleno) return new[] { 0, 0, 0 };
                int k = (int)(0.5 + l * 255); return new[] { k, k, k };
            }
            double lim = relleno ? LUMR_LIM : LUM_LIM, obj = relleno ? LUMR_OBJ : LUM_OBJ;
            if (l <= lim) return new[] { r, g, b };
            if (!relleno && l > 0.95 && Math.Max(r, Math.Max(g, b)) - Math.Min(r, Math.Min(g, b)) < 20) return new[] { 0, 0, 0 };
            double f = obj / l;
            return new[] { (int)(0.5 + r * f), (int)(0.5 + g * f), (int)(0.5 + b * f) };
        }

        string Hex(Props p, bool relleno) => Hex(p.R, p.G, p.B, relleno);
        string Hex(int r, int g, int b, bool relleno)
        {
            var c = Ajusta(r, g, b, relleno);
            return "#" + Math.Max(0, Math.Min(255, c[0])).ToString("x2") + Math.Max(0, Math.Min(255, c[1])).ToString("x2") +
                   Math.Max(0, Math.Min(255, c[2])).ToString("x2");
        }

        // ================= propiedades =================
        Capa LeerCapa(ObjectId id)
        {
            Capa c;
            if (capas.TryGetValue(id, out c)) return c;
            c = new Capa { Nombre = "0", R = 0, G = 0, B = 0, Lt = "CONTINUOUS", LwMm = lwDef };
            try
            {
                var l = (LayerTableRecord)tr.GetObject(id, OpenMode.ForRead);
                var rgb = Rgb(l.Color);
                c.Nombre = l.Name; c.R = rgb[0]; c.G = rgb[1]; c.B = rgb[2];
                try { c.Lt = ((LinetypeTableRecord)tr.GetObject(l.LinetypeObjectId, OpenMode.ForRead)).Name; } catch { }
                c.LwMm = (int)l.LineWeight < 0 ? lwDef : (int)l.LineWeight / 100.0;
                if (l.Transparency.IsByAlpha) c.Op = Math.Max(0.05, l.Transparency.Alpha / 255.0);
                c.Visible = !l.IsOff && !l.IsFrozen;
            }
            catch { }
            capas[id] = c;
            return c;
        }

        Props Propiedades(Entity e, Capa capa, Props padre)
        {
            var p = new Props { Capa = capa, LtScale = e.LinetypeScale };
            int[] rgb;
            var col = e.Color;
            if (col.ColorMethod == ColorMethod.ByLayer || col.ColorMethod == ColorMethod.None) rgb = new[] { capa.R, capa.G, capa.B };
            else if (col.ColorMethod == ColorMethod.ByBlock) rgb = padre != null ? new[] { padre.R, padre.G, padre.B } : new[] { 0, 0, 0 };
            else rgb = Rgb(col);
            p.R = rgb[0]; p.G = rgb[1]; p.B = rgb[2];

            string lt = e.Linetype ?? "BYLAYER";
            if (lt.Equals("BYLAYER", StringComparison.OrdinalIgnoreCase) || lt == "") p.Lt = capa.Lt;
            else if (lt.Equals("BYBLOCK", StringComparison.OrdinalIgnoreCase)) p.Lt = padre != null ? padre.Lt : "CONTINUOUS";
            else p.Lt = lt;

            var lw = e.LineWeight;
            if (lw == LineWeight.ByLayer) p.LwMm = capa.LwMm;
            else if (lw == LineWeight.ByBlock) p.LwMm = padre != null ? padre.LwMm : lwDef;
            else if (lw == LineWeight.ByLineWeightDefault) p.LwMm = lwDef;
            else p.LwMm = (int)lw / 100.0;

            var t = e.Transparency;
            if (t.IsByAlpha) p.Op = Math.Max(0.05, t.Alpha / 255.0);
            else if (t.IsByBlock) p.Op = padre != null ? padre.Op : 1.0;
            else p.Op = capa.Op;
            return p;
        }

        double[] Patron(string lt)
        {
            double[] pat;
            if (lts.TryGetValue(lt, out pat)) return pat;
            pat = null;
            try
            {
                var tabla = (LinetypeTable)tr.GetObject(db.LinetypeTableId, OpenMode.ForRead);
                if (tabla.Has(lt))
                {
                    var r = (LinetypeTableRecord)tr.GetObject(tabla[lt], OpenMode.ForRead);
                    pat = new double[r.NumDashes];
                    for (int i = 0; i < r.NumDashes; i++) pat[i] = r.DashLengthAt(i);
                }
            }
            catch { }
            lts[lt] = pat;
            return pat;
        }

        string Dash(Props p, double lw)
        {
            string lt = p.Lt;
            if (string.IsNullOrEmpty(lt)) return null;
            string u = lt.ToUpperInvariant();
            if (u == "CONTINUOUS" || u == "BYLAYER" || u == "BYBLOCK") return null;
            var pat = Patron(lt);
            if (pat == null || pat.Length == 0) return null;
            var l = new List<double>(pat);
            bool hayTrazo = false; foreach (var v in l) if (v >= 0) hayTrazo = true;
            if (l[0] < 0 && hayTrazo) { var a = l[0]; l.RemoveAt(0); l.Add(a); }
            double f = ltscaleG * p.LtScale * K, tot = 0;
            var sb = new StringBuilder();
            foreach (var v0 in l)
            {
                double v = v0 * f; tot += Math.Abs(v);
                double s = v > 0 ? Math.Max(0.01, v - lw) : (v < 0 ? -v + lw : 0.01);
                if (sb.Length > 0) sb.Append(' ');
                sb.Append(N(s));
            }
            return tot > 4 * lw ? sb.ToString() : null;
        }

        string Opac(Props p)
        {
            if (p.Op >= 0.995) return "";
            string o = p.Op.ToString("0.###", IC);
            return " fill-opacity=\"" + o + "\" stroke-opacity=\"" + o + "\"";
        }

        string Trazo(Props p, double anchoPx)
        {
            double lw = Mm(cfg.Grosor == "Uniforme" ? LW_UNIF : Math.Max(LW_MIN, p.LwMm));
            if (anchoPx > lw) lw = anchoPx;
            var s = " stroke=\"" + Hex(p, false) + "\" stroke-width=\"" + N(lw) + "\"";
            var d = Dash(p, lw);
            if (d != null) s += " stroke-dasharray=\"" + d + "\"";
            return s + Opac(p);
        }

        void AddTrazo(string d, Props p, double anchoPx = 0)
        {
            if (!string.IsNullOrEmpty(d)) Salida.Add("<path d=\"" + d + "\"" + Trazo(p, anchoPx) + "/>");
        }

        void Omite(string tipo)
        {
            int n; Omitidos.TryGetValue(tipo, out n); Omitidos[tipo] = n + 1;
        }

        // ================= trayectorias =================
        /// Arco por tres puntos en pantalla (el plano es paralelo a la pantalla)
        static string Arco3(Point2d a, Point2d m, Point2d b)
        {
            double ax = a.X, ay = a.Y, bx = m.X, by = m.Y, cx = b.X, cy = b.Y;
            double d = 2 * (ax * (by - cy) + bx * (cy - ay) + cx * (ay - by));
            if (Math.Abs(d) < 1e-9) return "L" + P2(b);
            double ux = ((ax * ax + ay * ay) * (by - cy) + (bx * bx + by * by) * (cy - ay) + (cx * cx + cy * cy) * (ay - by)) / d;
            double uy = ((ax * ax + ay * ay) * (cx - bx) + (bx * bx + by * by) * (ax - cx) + (cx * cx + cy * cy) * (bx - ax)) / d;
            double r = Math.Sqrt((ax - ux) * (ax - ux) + (ay - uy) * (ay - uy));
            double mx = (ax + cx) / 2, my = (ay + cy) / 2;
            double flecha = Math.Sqrt((bx - mx) * (bx - mx) + (by - my) * (by - my));
            bool grande = flecha > r;
            double cruz = (bx - ax) * (cy - by) - (by - ay) * (cx - bx);
            string rr = N(r);
            return "A" + rr + "," + rr + " 0 " + (grande ? "1" : "0") + "," + (cruz > 0 ? "1" : "0") + " " + P2(b);
        }

        /// Muestra una curva por distancia (precision PASO px)
        string Muestreo(Curve c, bool cerrar)
        {
            double t0 = c.StartParam, t1 = c.EndParam;
            double largo = c.GetDistanceAtParameter(t1) - c.GetDistanceAtParameter(t0);
            int n = (int)Math.Max(8, Math.Min(4000, largo * K / PASO));
            var sb = new StringBuilder();
            sb.Append('M').Append(P(c.StartPoint));
            for (int i = 1; i <= n; i++)
            {
                Point3d q;
                try { q = c.GetPointAtDist(largo * i / n); }
                catch { q = c.GetPointAtParameter(t0 + (t1 - t0) * i / n); }
                sb.Append('L').Append(P(q));
            }
            if (cerrar || c.Closed) sb.Append('Z');
            return sb.ToString();
        }

        /// Polilinea por parametros: segmentos rectos o arcos (exactos si es paralela a la pantalla)
        string PorSegmentos(Curve c, int nseg, bool cerrada, bool paralela)
        {
            var sb = new StringBuilder();
            Point3d a = c.GetPointAtParameter(0);
            sb.Append('M').Append(P(a));
            for (int i = 0; i < nseg; i++)
            {
                Point3d b = c.GetPointAtParameter(i + 1 > c.EndParam ? c.EndParam : i + 1);
                if (cerrada && i == nseg - 1) b = c.GetPointAtParameter(0);
                Point3d m = c.GetPointAtParameter(Math.Min(c.EndParam, i + 0.5));
                var medio = new Point3d((a.X + b.X) / 2, (a.Y + b.Y) / 2, (a.Z + b.Z) / 2);
                double ch = a.DistanceTo(b);
                if (m.DistanceTo(medio) <= 1e-9 * Math.Max(1.0, ch) || m.DistanceTo(medio) * K < 0.01)
                    sb.Append('L').Append(P(b));
                else if (paralela)
                    sb.Append(Arco3(Pt(a), Pt(m), Pt(b)));
                else
                {
                    for (int j = 1; j <= 32; j++)
                        sb.Append('L').Append(P(c.GetPointAtParameter(i + j / 32.0 > c.EndParam ? c.EndParam : i + j / 32.0)));
                }
                a = b;
            }
            if (cerrada) sb.Append('Z');
            return sb.ToString();
        }

        string DLwPoly(Polyline pl)
        {
            int n = pl.NumberOfVertices;
            if (n < 2) return null;
            bool cerr = pl.Closed;
            return PorSegmentos(pl, cerr ? n : n - 1, cerr, Paralelo(pl.Normal));
        }

        // ================= entidades =================
        public void Procesar(Entity e) => Ent(e, null, 0);

        void Ent(Entity e, Props padre, int prof)
        {
            if (e == null || !e.Visible) return;
            Capa capa = LeerCapa(e.LayerId);
            if (padre != null && capa.Nombre == "0") capa = padre.Capa;   // capa 0 dentro de bloques
            if (!capa.Visible) return;
            Props p = Propiedades(e, capa, padre);
            try { Tipo(e, p, prof); }
            catch (System.Exception ex)
            {
                if (Errores.Count < 50)
                    Errores.Add(e.GetRXClass().DxfName + (e.ObjectId.IsNull ? "" : " " + e.Handle) + ": " + ex.Message);
            }
        }

        void Tipo(Entity e, Props p, int prof)
        {
            switch (e)
            {
                case Line l:
                    AddTrazo("M" + P(l.StartPoint) + "L" + P(l.EndPoint), p); break;
                case Arc a:
                    if (Paralelo(a.Normal))
                    {
                        double sw = a.EndAngle - a.StartAngle; while (sw <= 0) sw += 2 * Math.PI;
                        var m = a.GetPointAtParameter(a.StartAngle + sw / 2);
                        AddTrazo("M" + P(a.StartPoint) + Arco3(Pt(a.StartPoint), Pt(m), Pt(a.EndPoint)), p);
                    }
                    else AddTrazo(Muestreo(a, false), p);
                    break;
                case Circle c:
                    if (Paralelo(c.Normal))
                    {
                        var ctr = Pt(c.Center);
                        Salida.Add("<circle cx=\"" + N(ctr.X) + "\" cy=\"" + N(ctr.Y) + "\" r=\"" + N(c.Radius * K) + "\"" + Trazo(p, 0) + "/>");
                    }
                    else AddTrazo(Muestreo(c, true), p);
                    break;
                case Polyline pl:
                    {
                        double w = 0;
                        try { w = pl.ConstantWidth; } catch { }
                        if (w <= 0 && pl.NumberOfVertices > 0)
                        {
                            double w0 = pl.GetStartWidthAt(0); bool igual = true;
                            for (int i = 0; i < pl.NumberOfVertices; i++)
                                if (Math.Abs(pl.GetStartWidthAt(i) - w0) > 1e-9 || Math.Abs(pl.GetEndWidthAt(i) - w0) > 1e-9) { igual = false; break; }
                            if (igual) w = w0;
                        }
                        AddTrazo(DLwPoly(pl), p, w > 0 ? w * K : 0);
                    }
                    break;
                case Polyline2d p2:
                    if (p2.PolyType == Poly2dType.SimplePoly)
                    {
                        int n = (int)Math.Round(p2.EndParam);
                        AddTrazo(PorSegmentos(p2, n, p2.Closed && n > 0 ? true : false, Paralelo(p2.Normal)), p);
                    }
                    else AddTrazo(Muestreo(p2, p2.Closed), p);
                    break;
                case Polyline3d p3:
                    if (p3.PolyType == Poly3dType.SimplePoly)
                        AddTrazo(PorSegmentos(p3, (int)Math.Round(p3.EndParam), p3.Closed, false), p);
                    else AddTrazo(Muestreo(p3, p3.Closed), p);
                    break;
                case Ellipse _:
                case Spline _:
                    AddTrazo(Muestreo((Curve)e, ((Curve)e).Closed), p); break;
                case AttributeReference ar:
                    if (!ar.Invisible)
                    {
                        if (ar.IsMTextAttribute) Hijos(ar.MTextAttribute, p, prof);
                        else Texto(ar, p);
                    }
                    break;
                case AttributeDefinition ad:
                    if (ad.Constant && !ad.Invisible) Texto(ad, p);
                    break;
                case DBText t:
                    Texto(t, p); break;
                case Hatch h:
                    Sombreado(h, p, prof); break;
                case Solid so:
                    {
                        var q = new[] { so.GetPointAt(0), so.GetPointAt(1), so.GetPointAt(3), so.GetPointAt(2) };
                        Salida.Add("<path d=\"M" + P(q[0]) + "L" + P(q[1]) + "L" + P(q[2]) + "L" + P(q[3]) + "Z\" fill=\"" + Hex(p, false) + "\"" + Opac(p) + "/>");
                    }
                    break;
                case Trace trc:
                    {
                        var q = new[] { trc.GetPointAt(0), trc.GetPointAt(1), trc.GetPointAt(3), trc.GetPointAt(2) };
                        Salida.Add("<path d=\"M" + P(q[0]) + "L" + P(q[1]) + "L" + P(q[2]) + "L" + P(q[3]) + "Z\" fill=\"" + Hex(p, false) + "\"" + Opac(p) + "/>");
                    }
                    break;
                case Face f:
                    AddTrazo("M" + P(f.GetVertexAt(0)) + "L" + P(f.GetVertexAt(1)) + "L" + P(f.GetVertexAt(2)) + "L" + P(f.GetVertexAt(3)) + "Z", p);
                    break;
                case BlockReference br:
                    Bloque(br, br, Matrix3d.Identity, p, prof);
                    break;
                case DBPoint _: Omite("POINT"); break;
                case Xline _: Omite("XLINE"); break;
                case Ray _: Omite("RAY"); break;
                case Wipeout _: Omite("WIPEOUT"); break;
                case RasterImage _: Omite("IMAGE"); break;
                case Ole2Frame _: Omite("OLE"); break;
                case Solid3d _: Omite("3DSOLID"); break;
                case Viewport _: break;
                default:
                    // MTEXT, cotas, directrices, MLEADER, tablas, regiones, Civil 3D...
                    if (!Hijos(e, p, prof)) Omite(e.GetRXClass().DxfName);
                    break;
            }
        }

        /// Descompone en memoria y procesa el resultado. false si no se pudo.
        bool Hijos(Entity e, Props p, int prof)
        {
            if (prof >= PROF_MAX) return false;
            var col = new DBObjectCollection();
            try { e.Explode(col); }
            catch { foreach (DBObject o in col) o.Dispose(); return false; }
            if (col.Count == 0) return false;
            try
            {
                foreach (DBObject o in col)
                    if (o is Entity h) Ent(h, p, prof + 1);
            }
            finally { foreach (DBObject o in col) o.Dispose(); }
            return true;
        }

        /// Bloque: recorre su definicion con la transformacion de la insercion (sin descomponer).
        /// orig = insercion original (para leer sus atributos), xAtt = transformacion de esos atributos.
        void Bloque(BlockReference br, BlockReference orig, Matrix3d xAtt, Props p, int prof)
        {
            if (prof >= PROF_MAX) return;
            var btr = (BlockTableRecord)tr.GetObject(br.BlockTableRecord, OpenMode.ForRead);
            var sc = br.ScaleFactors;
            bool uniforme = Math.Abs(Math.Abs(sc.X) - Math.Abs(sc.Y)) <= 1e-9 * Math.Max(1, Math.Abs(sc.X));
            // escala Z distinta (habitual en bloques 2D): se iguala a la X; no cambia nada en el plano del bloque
            Matrix3d corrZ = Matrix3d.Identity;
            if (uniforme && Math.Abs(sc.Z) > 1e-12 && Math.Abs(Math.Abs(sc.X) - Math.Abs(sc.Z)) > 1e-9 * Math.Max(1, Math.Abs(sc.X)))
                corrZ = new Matrix3d(new double[] { 1, 0, 0, 0, 0, 1, 0, 0, 0, 0, Math.Abs(sc.X / sc.Z), 0, 0, 0, 0, 1 });
            var xs = new List<Matrix3d>();
            if (br is MInsertBlock mi)
            {
                var ecs = Matrix3d.PlaneToWorld(br.Normal);
                for (int f = 0; f < Math.Max(1, (int)mi.Rows); f++)
                    for (int c = 0; c < Math.Max(1, (int)mi.Columns); c++)
                    {
                        var off = new Vector3d(c * mi.ColumnSpacing, f * mi.RowSpacing, 0)
                                      .RotateBy(br.Rotation, Vector3d.ZAxis).TransformBy(ecs);
                        xs.Add(Matrix3d.Displacement(off) * br.BlockTransform * corrZ);
                    }
            }
            else xs.Add(br.BlockTransform * corrZ);

            if (!uniforme && !btr.IsFromExternalReference)
            {
                if (!Hijos(br, p, prof)) Omite("INSERT");
            }
            else
            {
                foreach (var m in xs)
                    foreach (ObjectId id in btr)
                    {
                        Entity c;
                        try { c = tr.GetObject(id, OpenMode.ForRead) as Entity; } catch { continue; }
                        if (c == null || !c.Visible) continue;
                        if (c is AttributeDefinition ad0 && !ad0.Constant) continue;
                        Entity copia = null;
                        try { copia = c.GetTransformedCopy(m); }
                        catch
                        {
                            // no se puede transformar (escala no uniforme en un subnivel): descomponer
                            var col = new DBObjectCollection();
                            try
                            {
                                c.Explode(col);
                                foreach (DBObject o in col)
                                    if (o is Entity h)
                                        using (var hc = h.GetTransformedCopy(m)) Ent(hc, p, prof + 1);
                            }
                            catch (System.Exception ex) { if (Errores.Count < 50) Errores.Add(c.GetRXClass().DxfName + " en bloque " + btr.Name + ": " + ex.Message); }
                            finally { foreach (DBObject o in col) o.Dispose(); }
                            continue;
                        }
                        try
                        {
                            if (copia is BlockReference nb && c is BlockReference cb)
                            {
                                // propiedades del bloque anidado y sus atributos
                                Capa cap = LeerCapa(nb.LayerId);
                                if (cap.Nombre == "0") cap = p.Capa;
                                if (!cap.Visible) continue;
                                var pn = Propiedades(nb, cap, p);
                                Bloque(nb, cb, m, pn, prof + 1);
                            }
                            else Ent(copia, p, prof + 1);
                        }
                        finally { copia.Dispose(); }
                    }
            }

            // atributos (de la insercion real; en anidados se transforman como el bloque)
            if (orig != null && !orig.ObjectId.IsNull)
            {
                foreach (ObjectId aid in orig.AttributeCollection)
                {
                    AttributeReference a;
                    try { a = tr.GetObject(aid, OpenMode.ForRead) as AttributeReference; } catch { continue; }
                    if (a == null || a.Invisible) continue;
                    if (xAtt.IsEqualTo(Matrix3d.Identity)) Ent(a, p, prof + 1);
                    else
                    {
                        Entity ac = null;
                        try { ac = a.GetTransformedCopy(xAtt); Ent(ac, p, prof + 1); }
                        catch { }
                        finally { ac?.Dispose(); }
                    }
                }
            }
        }

        // ================= textos =================
        static string Xml(string s)
        {
            var sb = new StringBuilder(s.Length);
            foreach (char ch in s)
            {
                switch (ch)
                {
                    case '&': sb.Append("&amp;"); break;
                    case '<': sb.Append("&lt;"); break;
                    case '>': sb.Append("&gt;"); break;
                    case '"': sb.Append("&quot;"); break;
                    default: if (ch >= 32 || ch == '\t') sb.Append(ch); break;
                }
            }
            return sb.ToString();
        }

        string[] Fuente(ObjectId estilo)
        {
            string[] f;
            if (fuentes.TryGetValue(estilo, out f)) return f;
            f = new[] { FUENTE, "", "" };
            try
            {
                var ts = (TextStyleTableRecord)tr.GetObject(estilo, OpenMode.ForRead);
                var fd = ts.Font;
                if (!string.IsNullOrEmpty(fd.TypeFace))
                    f = new[] { fd.TypeFace, fd.Bold ? "b" : "", fd.Italic ? "i" : "" };
                else
                {
                    string fn = (ts.FileName ?? "").ToLowerInvariant();
                    if (fn.EndsWith(".ttf") || fn.EndsWith(".otf") || fn.EndsWith(".ttc"))
                        f = new[] { System.IO.Path.GetFileNameWithoutExtension(fn), "", "" };
                }
            }
            catch { }
            fuentes[estilo] = f;
            return f;
        }

        void Texto(DBText t, Props p)
        {
            string s = t.TextString;
            if (string.IsNullOrEmpty(s)) return;
            double h = t.Height;
            var plano = Matrix3d.PlaneToWorld(t.Normal);
            Vector3d dir = Vector3d.XAxis.RotateBy(t.Rotation, Vector3d.ZAxis).TransformBy(plano).GetNormal();
            Point3d p10 = t.Position, pa = p10;
            var hj = t.HorizontalMode;
            Point3d p11 = (hj == TextHorizontalMode.TextLeft && t.VerticalMode == TextVerticalMode.TextBase) ? p10 : t.AlignmentPoint;
            string anc = "start", extra = "";
            if (hj == TextHorizontalMode.TextCenter || hj == TextHorizontalMode.TextRight || hj == TextHorizontalMode.TextMid)
            {
                double pr = (p11 - p10).DotProduct(dir);
                pa = p10 + dir * pr;
                anc = hj == TextHorizontalMode.TextRight ? "end" : "middle";
            }
            else if (hj == TextHorizontalMode.TextAlign || hj == TextHorizontalMode.TextFit)
                extra = " textLength=\"" + N(p10.DistanceTo(p11) * K) + "\" lengthAdjust=\"spacingAndGlyphs\"";

            var fnt = Fuente(t.TextStyleId);
            var tf = new StringBuilder("translate(" + P(pa) + ")");
            var de = dir.TransformBy(w2e);
            double rot = Math.Atan2(de.Y, de.X);
            if (rot < 0) rot += 2 * Math.PI;
            if (rot > 1e-9 && rot < 2 * Math.PI - 1e-9) tf.Append(" rotate(" + N(-rot * 180 / Math.PI) + ")");
            if (Math.Abs(t.Oblique) > 1e-9) tf.Append(" skewX(" + N(-t.Oblique * 180 / Math.PI) + ")");
            bool espejoX = t.IsMirroredInX ^ (t.Normal.GetNormal().DotProduct(vista) < 0);
            double wf = t.WidthFactor;
            if (Math.Abs(wf - 1) > 1e-6 || espejoX || t.IsMirroredInY)
                tf.Append(" scale(" + N(wf * (espejoX ? -1 : 1)) + "," + (t.IsMirroredInY ? "-1" : "1") + ")");
            Salida.Add("<text transform=\"" + tf + "\" font-family=\"" + Xml(fnt[0]) + "\" font-size=\"" + N(h * K * FUENTE_K) +
                       "\" fill=\"" + Hex(p, false) + "\"" + (anc != "start" ? " text-anchor=\"" + anc + "\"" : "") +
                       (fnt[1] != "" ? " font-weight=\"bold\"" : "") + (fnt[2] != "" ? " font-style=\"italic\"" : "") +
                       extra + Opac(p) + ">" + Xml(s) + "</text>");
        }

        // ================= sombreados =================
        void Sombreado(Hatch h, Props p, int prof)
        {
            bool solido = h.IsSolidFill || h.IsGradient;
            if (solido) { if (!Relleno(h, p)) Omite("HATCH"); return; }
            if (Hijos(h, p, prof)) return;
            if (!Relleno(h, p)) Omite("HATCH");     // patron sin lineas (area pequena): relleno
        }

        bool Relleno(Hatch h, Props p)
        {
            var plano = Matrix3d.PlaneToWorld(h.Normal);
            double z = h.Elevation;
            Func<Point2d, Point3d> W = q => new Point3d(q.X, q.Y, z).TransformBy(plano);
            bool par = Paralelo(h.Normal);
            var sb = new StringBuilder();
            for (int i = 0; i < h.NumberOfLoops; i++)
            {
                HatchLoop lp = h.GetLoopAt(i);
                if (lp.IsPolyline)
                {
                    var vs = lp.Polyline;
                    if (vs.Count < 2) continue;
                    int n = vs.Count;
                    // el ultimo vertice puede repetir el primero
                    if (vs[n - 1].Vertex.GetDistanceTo(vs[0].Vertex) < 1e-12) n--;
                    sb.Append('M').Append(P(W(vs[0].Vertex)));
                    for (int j = 0; j < n; j++)
                    {
                        var a = vs[j].Vertex; var b = vs[(j + 1) % n].Vertex; double bu = vs[j].Bulge;
                        if (Math.Abs(bu) < 1e-9) { sb.Append('L').Append(P(W(b))); continue; }
                        var d = b - a; double ch = d.Length;
                        var der = new Vector2d(d.Y, -d.X) / (ch > 0 ? ch : 1);
                        var m = new Point2d((a.X + b.X) / 2, (a.Y + b.Y) / 2) + der * (bu * ch / 2);
                        if (par) sb.Append(Arco3(Pt(W(a)), Pt(W(m)), Pt(W(b))));
                        else
                        {
                            var arc = new CircularArc2d(a, m, b);
                            foreach (var q in arc.GetSamplePoints(33)) sb.Append('L').Append(P(W(q)));
                        }
                    }
                    sb.Append('Z');
                }
                else
                {
                    bool primero = true;
                    foreach (Curve2d c in lp.Curves)
                    {
                        if (primero) { sb.Append('M').Append(P(W(c.StartPoint))); primero = false; }
                        if (c is LineSegment2d ls) { sb.Append('L').Append(P(W(ls.EndPoint))); continue; }
                        int ns = c is NurbCurve2d ? 200 : 72;
                        foreach (var q in c.GetSamplePoints(ns)) sb.Append('L').Append(P(W(q)));
                    }
                    if (!primero) sb.Append('Z');
                }
            }
            if (sb.Length == 0) return false;
            int r = p.R, g = p.G, b2 = p.B;
            if (h.IsGradient)
            {
                try
                {
                    var gc = h.GetGradientColors();
                    if (gc != null && gc.Length > 0) { var rgb = Rgb(gc[0].get_Color()); r = rgb[0]; g = rgb[1]; b2 = rgb[2]; }
                }
                catch { }
            }
            Salida.Add("<path d=\"" + sb + "\" fill=\"" + Hex(r, g, b2, true) + "\" fill-rule=\"evenodd\"" + Opac(p) + "/>");
            return true;
        }

        // ================= marco y SVG =================
        public string DMarco(Polyline pl) => DLwPoly(pl);

        public string Svg(double w, double h, string clip)
        {
            var sb = new StringBuilder(64 + Salida.Count * 80);
            sb.Append("<?xml version=\"1.0\" encoding=\"UTF-8\"?>\n");
            sb.Append("<svg xmlns=\"http://www.w3.org/2000/svg\" version=\"1.1\" width=\"" + N(w) + "\" height=\"" + N(h) +
                      "\" viewBox=\"0 0 " + N(w) + " " + N(h) + "\">\n");
            sb.Append("<defs><clipPath id=\"marco\"><path d=\"" + clip + "\"/></clipPath></defs>\n");
            if (cfg.Fondo == "Blanco") sb.Append("<path d=\"" + clip + "\" fill=\"#ffffff\"/>\n");
            sb.Append("<g clip-path=\"url(#marco)\">\n<g id=\"rellenos\" stroke=\"none\">\n</g>\n");
            sb.Append("<g id=\"lineas\" fill=\"none\" stroke-linecap=\"round\" stroke-linejoin=\"round\">\n");
            foreach (var s in Salida) sb.Append(s).Append('\n');
            sb.Append("</g>\n<g id=\"textos\" stroke=\"none\">\n</g>\n</g>\n</svg>\n");
            return sb.ToString();
        }
    }
}
