// Lectura de propiedades de objetos de AutoCAD y Civil 3D (Civil 3D por reflexión, sin referenciarlo).
// Cada propiedad tiene una clave de texto que usan tanto las reglas de filtro como los datos a exportar.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;

namespace ExportarDatos
{
    public static class Propiedades
    {
        /// <summary>Claves fijas, agrupadas para los menús. Las variables son Atributo:TAG, PropDin:Nombre, NET:Ruta, COM:Nombre y XData:APP.</summary>
        public static readonly (string grupo, string[] claves)[] Grupos =
        {
            ("General", new[] { "Tipo", "Clase", "Capa", "Color", "TipoLinea", "Grosor", "Transparencia", "Handle", "Espacio" }),
            ("Geometría", new[] { "Longitud", "Area", "Perimetro", "Cerrado", "Vertices", "Radio", "Rotacion", "Elevacion",
                                   "CentroX", "CentroY", "CentroZ", "InsercionX", "InsercionY", "InsercionZ",
                                   "InicioX", "InicioY", "FinX", "FinY", "MinX", "MinY", "MaxX", "MaxY", "Ancho", "Alto" }),
            ("Texto y cotas", new[] { "Texto", "AlturaTexto", "Estilo", "Medida" }),
            ("Bloques", new[] { "Bloque", "EscalaX", "EscalaY", "Atributo:", "PropDin:" }),
            ("Sombreado", new[] { "Patron" }),
            ("Civil 3D y otros", new[] { "Nombre", "Descripcion", "EstacionInicial", "EstacionFinal", "NET:", "COM:", "XData:" })
        };

        public static IEnumerable<string> Todas() => Grupos.SelectMany(g => g.claves);

        public static string Ayuda(string clave)
        {
            switch (clave)
            {
                case "Tipo": return "Nombre DXF: LINE, LWPOLYLINE, TEXT, MTEXT, INSERT, HATCH, AECC_ALIGNMENT…";
                case "Clase": return "Clase .NET: Polyline, DBText, BlockReference, Alignment…";
                case "Color": return "PorCapa, PorBloque, número ACI o R,G,B";
                case "Espacio": return "Model o el nombre de la presentación";
                case "Longitud": return "Longitud de curvas (líneas, polilíneas, arcos, alineaciones…)";
                case "Area": return "Área de curvas cerradas, sombreados y regiones";
                case "Texto": return "Contenido sin formato de TEXT, MTEXT, multileader o texto de cota";
                case "Bloque": return "Nombre efectivo (bloques dinámicos incluidos)";
                case "Atributo:": return "Atributo:ETIQUETA, por ejemplo Atributo:CODIGO";
                case "PropDin:": return "Propiedad de bloque dinámico, por ejemplo PropDin:Distancia1";
                case "NET:": return "Cualquier propiedad .NET por ruta, por ejemplo NET:StartPoint.X o NET:StyleName";
                case "COM:": return "Propiedad ActiveX/COM, por ejemplo COM:Name";
                case "XData:": return "Primer texto o número de la XData de la aplicación, por ejemplo XData:MIAPP";
                case "Rotacion": return "En grados";
                default: return "";
            }
        }

        static readonly System.Globalization.CultureInfo Inv = System.Globalization.CultureInfo.InvariantCulture;

        static bool N(double v, out string t, out double? n) { n = v; t = v.ToString("R", Inv); return true; }
        static bool S(string v, out string t, out double? n) { n = null; t = v ?? ""; return true; }
        static bool No(out string t, out double? n) { t = null; n = null; return false; }

        /// <summary>Lee una propiedad. Devuelve false si no aplica a este objeto.</summary>
        public static bool Leer(Transaction tr, Entity e, string clave, out string texto, out double? num)
        {
            try { return LeerInterno(tr, e, clave ?? "", out texto, out num); }
            catch { return No(out texto, out num); }
        }

        static bool LeerInterno(Transaction tr, Entity e, string clave, out string t, out double? n)
        {
            int dp = clave.IndexOf(':');
            if (dp > 0)
            {
                string tipo = clave.Substring(0, dp), arg = clave.Substring(dp + 1).Trim();
                switch (tipo.ToUpperInvariant())
                {
                    case "ATRIBUTO": return Atributo(tr, e, arg, out t, out n);
                    case "PROPDIN": return PropDin(e, arg, out t, out n);
                    case "NET": return Reflejar(e, arg, out t, out n);
                    case "COM": return Com(e, arg, out t, out n);
                    case "XDATA": return XData(e, arg, out t, out n);
                }
            }
            switch (clave)
            {
                case "Tipo":
                {
                    var dxf = e.GetRXClass()?.DxfName;
                    return S(string.IsNullOrEmpty(dxf) ? e.GetType().Name.ToUpperInvariant() : dxf, out t, out n);
                }
                case "Clase": return S(e.GetType().Name, out t, out n);
                case "Capa": return S(e.Layer, out t, out n);
                case "Color":
                {
                    var c = e.Color;
                    if (c.IsByLayer) return S("PorCapa", out t, out n);
                    if (c.IsByBlock) return S("PorBloque", out t, out n);
                    if (c.IsByAci) { n = c.ColorIndex; t = c.ColorIndex.ToString(Inv); return true; }
                    if (!string.IsNullOrEmpty(c.ColorName)) return S(c.ColorName, out t, out n);
                    return S(c.Red + "," + c.Green + "," + c.Blue, out t, out n);
                }
                case "TipoLinea": return S(e.Linetype, out t, out n);
                case "Grosor":
                {
                    var lw = e.LineWeight;
                    if ((int)lw >= 0) return N((int)lw / 100.0, out t, out n);
                    return S(lw.ToString(), out t, out n);
                }
                case "Transparencia":
                {
                    var tr0 = e.Transparency;
                    if (tr0.IsByLayer) return S("PorCapa", out t, out n);
                    if (tr0.IsByBlock) return S("PorBloque", out t, out n);
                    return N(Math.Round((255 - tr0.Alpha) * 100.0 / 255), out t, out n);
                }
                case "Handle": return S(e.Handle.ToString(), out t, out n);
                case "Espacio":
                {
                    var btr = tr.GetObject(e.OwnerId, OpenMode.ForRead) as BlockTableRecord;
                    if (btr == null) return No(out t, out n);
                    if (btr.IsLayout && !btr.LayoutId.IsNull)
                        return S(((Layout)tr.GetObject(btr.LayoutId, OpenMode.ForRead)).LayoutName, out t, out n);
                    return S(btr.Name, out t, out n);
                }
                case "Longitud":
                {
                    if (e is Curve cv && !(e is Ray) && !(e is Xline))
                        return N(Math.Abs(cv.GetDistanceAtParameter(cv.EndParam) - cv.GetDistanceAtParameter(cv.StartParam)), out t, out n);
                    return Reflejar(e, "Length", out t, out n);
                }
                case "Area":
                {
                    if (e is Hatch h) return N(h.Area, out t, out n);
                    if (e is Region rg) return N(rg.Area, out t, out n);
                    if (e is Curve cv && (cv.Closed || e is Circle || e is Ellipse)) return N(cv.Area, out t, out n);
                    if (e is Curve) return No(out t, out n);
                    return Reflejar(e, "Area", out t, out n);
                }
                case "Perimetro":
                {
                    if (e is Region rg) return N(rg.Perimeter, out t, out n);
                    if (e is Curve cv && (cv.Closed || e is Circle || e is Ellipse)) return LeerInterno(tr, e, "Longitud", out t, out n);
                    return No(out t, out n);
                }
                case "Cerrado":
                    if (e is Curve c2) return S(c2.Closed || e is Circle ? "Si" : "No", out t, out n);
                    return No(out t, out n);
                case "Vertices":
                    if (e is Polyline pl) return N(pl.NumberOfVertices, out t, out n);
                    if (e is Polyline2d || e is Polyline3d)
                    {
                        int k = 0;
                        foreach (var _ in CastIds(e)) k++;
                        return N(k, out t, out n);
                    }
                    if (e is Line) return N(2, out t, out n);
                    return No(out t, out n);
                case "Radio":
                    if (e is Circle ci) return N(ci.Radius, out t, out n);
                    if (e is Arc ar) return N(ar.Radius, out t, out n);
                    return No(out t, out n);
                case "Rotacion":
                {
                    double? r = e is BlockReference b ? b.Rotation : e is DBText dt ? dt.Rotation : e is MText mt ? mt.Rotation : (double?)null;
                    if (r == null) return No(out t, out n);
                    return N(r.Value * 180 / Math.PI, out t, out n);
                }
                case "Elevacion":
                {
                    if (e is Polyline pl2) return N(pl2.Elevation, out t, out n);
                    var p = Insercion(e);
                    if (p.HasValue) return N(p.Value.Z, out t, out n);
                    if (e is Curve cv) return N(cv.StartPoint.Z, out t, out n);
                    return No(out t, out n);
                }
                case "CentroX": case "CentroY": case "CentroZ":
                case "MinX": case "MinY": case "MaxX": case "MaxY": case "Ancho": case "Alto":
                {
                    if (!Extension(e, out var ex)) return No(out t, out n);
                    var c = ex.MinPoint + (ex.MaxPoint - ex.MinPoint) / 2;
                    switch (clave)
                    {
                        case "CentroX": return N(c.X, out t, out n);
                        case "CentroY": return N(c.Y, out t, out n);
                        case "CentroZ": return N(c.Z, out t, out n);
                        case "MinX": return N(ex.MinPoint.X, out t, out n);
                        case "MinY": return N(ex.MinPoint.Y, out t, out n);
                        case "MaxX": return N(ex.MaxPoint.X, out t, out n);
                        case "MaxY": return N(ex.MaxPoint.Y, out t, out n);
                        case "Ancho": return N(ex.MaxPoint.X - ex.MinPoint.X, out t, out n);
                        default: return N(ex.MaxPoint.Y - ex.MinPoint.Y, out t, out n);
                    }
                }
                case "InsercionX": case "InsercionY": case "InsercionZ":
                {
                    var p = Insercion(e);
                    if (!p.HasValue) return No(out t, out n);
                    return N(clave == "InsercionX" ? p.Value.X : clave == "InsercionY" ? p.Value.Y : p.Value.Z, out t, out n);
                }
                case "InicioX": case "InicioY": case "FinX": case "FinY":
                {
                    if (!(e is Curve cv)) return No(out t, out n);
                    var p = clave.StartsWith("Inicio") ? cv.StartPoint : cv.EndPoint;
                    return N(clave.EndsWith("X") ? p.X : p.Y, out t, out n);
                }
                case "Texto":
                {
                    if (e is DBText dt) return S(dt.TextString, out t, out n);
                    if (e is MText mt) return S(mt.Text, out t, out n);
                    if (e is MLeader ml && ml.ContentType == ContentType.MTextContent && ml.MText != null) return S(ml.MText.Text, out t, out n);
                    if (e is Dimension dm)
                    {
                        if (!string.IsNullOrEmpty(dm.DimensionText) && dm.DimensionText != "<>") return S(dm.DimensionText, out t, out n);
                        return N(dm.Measurement, out t, out n);
                    }
                    if (e is AttributeReference at) return S(at.TextString, out t, out n);
                    return Reflejar(e, "Text", out t, out n);
                }
                case "AlturaTexto":
                    if (e is DBText dt2) return N(dt2.Height, out t, out n);
                    if (e is MText mt2) return N(mt2.TextHeight, out t, out n);
                    return No(out t, out n);
                case "Estilo":
                    if (e is DBText dt3) return S(dt3.TextStyleName, out t, out n);
                    if (e is MText mt3) return S(mt3.TextStyleName, out t, out n);
                    if (e is Dimension dm2) return S(dm2.DimensionStyleName, out t, out n);
                    if (e is MLeader ml2) return S(Nombre(tr, ml2.MLeaderStyle), out t, out n);
                    if (e is Table tb) return S(Nombre(tr, tb.TableStyle), out t, out n);
                    if (Reflejar(e, "StyleName", out t, out n)) return true;
                    return No(out t, out n);
                case "Medida":
                    if (e is Dimension dm3) return N(dm3.Measurement, out t, out n);
                    return No(out t, out n);
                case "Bloque":
                    if (e is BlockReference br) return S(NombreBloque(tr, br), out t, out n);
                    return No(out t, out n);
                case "EscalaX": case "EscalaY":
                    if (e is BlockReference br2) return N(clave == "EscalaX" ? br2.ScaleFactors.X : br2.ScaleFactors.Y, out t, out n);
                    return No(out t, out n);
                case "Patron":
                    if (e is Hatch h2) return S(h2.PatternName, out t, out n);
                    return No(out t, out n);
                case "Nombre":
                    if (e is BlockReference br3) return S(NombreBloque(tr, br3), out t, out n);
                    return Reflejar(e, "Name", out t, out n);
                case "Descripcion": return Reflejar(e, "Description", out t, out n);
                case "EstacionInicial": return Reflejar(e, "StartingStation", out t, out n);
                case "EstacionFinal": return Reflejar(e, "EndingStation", out t, out n);
            }
            return No(out t, out n);
        }

        static IEnumerable<ObjectId> CastIds(Entity e)
        {
            if (e is Polyline2d p2) foreach (ObjectId id in p2) yield return id;
            else if (e is Polyline3d p3) foreach (ObjectId id in p3) yield return id;
        }

        static string Nombre(Transaction tr, ObjectId id)
        {
            if (id.IsNull) return "";
            var o = tr.GetObject(id, OpenMode.ForRead);
            if (o is MLeaderStyle ms) return ms.Name;
            if (o is TableStyle ts) return ts.Name;
            if (o is SymbolTableRecord s) return s.Name;
            return "";
        }

        public static string NombreBloque(Transaction tr, BlockReference br)
        {
            var id = br.IsDynamicBlock ? br.DynamicBlockTableRecord : br.BlockTableRecord;
            return ((BlockTableRecord)tr.GetObject(id, OpenMode.ForRead)).Name;
        }

        static Point3d? Insercion(Entity e)
        {
            if (e is BlockReference b) return b.Position;
            if (e is DBText dt) return dt.Position;
            if (e is MText mt) return mt.Location;
            if (e is DBPoint pt) return pt.Position;
            if (e is Circle ci) return ci.Center;
            if (e is Arc ar) return ar.Center;
            if (e is Ellipse el) return el.Center;
            return null;
        }

        public static bool Extension(Entity e, out Extents3d ex)
        {
            ex = default;
            try
            {
                var b = e.Bounds;
                if (!b.HasValue) return false;
                ex = b.Value;
                return true;
            }
            catch { return false; }
        }

        static bool Atributo(Transaction tr, Entity e, string tag, out string t, out double? n)
        {
            if (e is BlockReference br)
                foreach (ObjectId id in br.AttributeCollection)
                {
                    var a = tr.GetObject(id, OpenMode.ForRead) as AttributeReference;
                    if (a != null && string.Equals(a.Tag, tag, StringComparison.OrdinalIgnoreCase))
                    {
                        var s = a.IsMTextAttribute && a.MTextAttribute != null ? a.MTextAttribute.Text : a.TextString;
                        return S(s, out t, out n);
                    }
                }
            return No(out t, out n);
        }

        static bool PropDin(Entity e, string nombre, out string t, out double? n)
        {
            if (e is BlockReference br && br.IsDynamicBlock)
                foreach (DynamicBlockReferenceProperty p in br.DynamicBlockReferencePropertyCollection)
                    if (string.Equals(p.PropertyName, nombre, StringComparison.OrdinalIgnoreCase))
                        return Valor(p.Value, out t, out n);
            return No(out t, out n);
        }

        static bool Valor(object v, out string t, out double? n)
        {
            switch (v)
            {
                case null: return No(out t, out n);
                case double d: return N(d, out t, out n);
                case float f: return N(f, out t, out n);
                case int i: return N(i, out t, out n);
                case short s: return N(s, out t, out n);
                case long l: return N(l, out t, out n);
                case bool b: return S(b ? "Si" : "No", out t, out n);
                case Point3d p: return S(p.X.ToString("R", Inv) + "," + p.Y.ToString("R", Inv) + "," + p.Z.ToString("R", Inv), out t, out n);
                case Point2d p2: return S(p2.X.ToString("R", Inv) + "," + p2.Y.ToString("R", Inv), out t, out n);
                case ObjectId id: return S(id.IsNull ? "" : id.Handle.ToString(), out t, out n);
                default: return S(Convert.ToString(v, Inv), out t, out n);
            }
        }

        /// <summary>Propiedad .NET por ruta ("StartPoint.X", "StyleName"). Sirve para Civil 3D sin referenciarlo.</summary>
        static bool Reflejar(object o, string ruta, out string t, out double? n)
        {
            object v = o;
            foreach (var parte in ruta.Split('.'))
            {
                if (v == null) return No(out t, out n);
                var pi = v.GetType().GetProperty(parte.Trim(), BindingFlags.Public | BindingFlags.Instance | BindingFlags.IgnoreCase);
                if (pi == null || pi.GetIndexParameters().Length > 0) return No(out t, out n);
                v = pi.GetValue(v);
            }
            return Valor(v, out t, out n);
        }

        static bool Com(Entity e, string nombre, out string t, out double? n)
        {
            object com = e.AcadObject;
            if (com == null) return No(out t, out n);
            var v = com.GetType().InvokeMember(nombre, BindingFlags.GetProperty, null, com, null, Inv);
            if (v is double[] arr) return S(string.Join(",", arr.Select(x => x.ToString("R", Inv))), out t, out n);
            return Valor(v, out t, out n);
        }

        static bool XData(Entity e, string app, out string t, out double? n)
        {
            using (var rb = e.GetXDataForApplication(app))
            {
                if (rb == null) return No(out t, out n);
                bool primero = true;
                foreach (TypedValue tv in rb)
                {
                    if (primero) { primero = false; continue; }   // 1001 = nombre de la aplicación
                    if (tv.TypeCode == (int)DxfCode.ExtendedDataAsciiString) return S((string)tv.Value, out t, out n);
                    if (tv.Value is double || tv.Value is short || tv.Value is int) return Valor(tv.Value, out t, out n);
                }
            }
            return No(out t, out n);
        }

        // ------------------------------------------------------------- catálogo para la interfaz

        /// <summary>Todas las propiedades legibles de un objeto con su valor, para elegir en la interfaz.</summary>
        public static List<(string clave, string valor)> Catalogo(Transaction tr, Entity e)
        {
            var l = new List<(string, string)>();
            foreach (var k in Todas())
            {
                if (k.EndsWith(":")) continue;
                if (Leer(tr, e, k, out var t, out _)) l.Add((k, t));
            }
            if (e is BlockReference br)
            {
                foreach (ObjectId id in br.AttributeCollection)
                    if (tr.GetObject(id, OpenMode.ForRead) is AttributeReference a) l.Add(("Atributo:" + a.Tag, a.TextString));
                if (br.IsDynamicBlock)
                    foreach (DynamicBlockReferenceProperty p in br.DynamicBlockReferencePropertyCollection)
                        if (Valor(p.Value, out var t, out _)) l.Add(("PropDin:" + p.PropertyName, t));
            }
            try
            {
                using (var rb = e.XData)
                    if (rb != null)
                        foreach (TypedValue tv in rb)
                            if (tv.TypeCode == (int)DxfCode.ExtendedDataRegAppName && Leer(tr, e, "XData:" + tv.Value, out var t, out _))
                                l.Add(("XData:" + tv.Value, t));
            }
            catch { }
            var vistos = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var pi in e.GetType().GetProperties(BindingFlags.Public | BindingFlags.Instance).OrderBy(p => p.Name))
            {
                if (pi.GetIndexParameters().Length > 0 || !vistos.Add(pi.Name)) continue;
                var tp = pi.PropertyType;
                bool simple = tp.IsPrimitive || tp.IsEnum || tp == typeof(string) || tp == typeof(double);
                bool punto = tp == typeof(Point3d) || tp == typeof(Point2d);
                if (!simple && !punto) continue;
                if (pi.Name == "UnmanagedObject" || pi.Name == "AutoDelete" || pi.Name.StartsWith("Is", StringComparison.Ordinal) && tp == typeof(bool) && pi.DeclaringType == typeof(DBObject)) continue;
                try
                {
                    var v = pi.GetValue(e);
                    if (punto)
                    {
                        foreach (var eje in tp == typeof(Point3d) ? new[] { "X", "Y", "Z" } : new[] { "X", "Y" })
                            if (Reflejar(e, pi.Name + "." + eje, out var t1, out _)) l.Add(("NET:" + pi.Name + "." + eje, t1));
                    }
                    else if (Valor(v, out var t, out _)) l.Add(("NET:" + pi.Name, t));
                }
                catch { }
            }
            return l;
        }

        // ------------------------------------------------------------- geometría para asociar

        public static void Centro(Entity e, out double x, out double y)
        {
            if (Extension(e, out var ex)) { x = (ex.MinPoint.X + ex.MaxPoint.X) / 2; y = (ex.MinPoint.Y + ex.MaxPoint.Y) / 2; return; }
            var p = Insercion(e);
            if (p.HasValue) { x = p.Value.X; y = p.Value.Y; return; }
            if (e is Curve cv) { x = cv.StartPoint.X; y = cv.StartPoint.Y; return; }
            x = y = 0;
        }

        /// <summary>Contorno de una curva cerrada como polígono (para "Dentro"), o null.</summary>
        public static double[] Contorno(Entity e)
        {
            try
            {
                if (!(e is Curve cv) || !(cv.Closed || e is Circle || e is Ellipse)) return null;
                var l = new List<double>();
                if (e is Polyline pl && !Enumerable.Range(0, pl.NumberOfVertices).Any(i => Math.Abs(pl.GetBulgeAt(i)) > 1e-9))
                {
                    for (int i = 0; i < pl.NumberOfVertices; i++) { var p = pl.GetPoint2dAt(i); l.Add(p.X); l.Add(p.Y); }
                    return l.ToArray();
                }
                double ini = cv.GetDistanceAtParameter(cv.StartParam), fin = cv.GetDistanceAtParameter(cv.EndParam);
                const int m = 96;
                for (int i = 0; i < m; i++)
                {
                    var p = cv.GetPointAtDist(ini + (fin - ini) * i / m);
                    l.Add(p.X); l.Add(p.Y);
                }
                return l.ToArray();
            }
            catch { return null; }
        }
    }
}
