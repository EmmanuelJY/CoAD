using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using AcadMcp.Core;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.Colors;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Application;

namespace AcadMcp
{
    /// <summary>Utilidades comunes: documento activo, conversiones, capas, colores, espacios, comodines.</summary>
    internal static class AcadUtil
    {
        public const double Deg = 180.0 / Math.PI;

        public static Document Doc()
        {
            var doc = AcApp.DocumentManager.MdiActiveDocument;
            if (doc == null) throw new InvalidOperationException("No hay ningún dibujo abierto en AutoCAD.");
            return doc;
        }

        // ------------------------------------------------------------ geometría
        public static double R(double v) => Math.Round(v, 6);
        public static double[] P(Point3d p) => new[] { R(p.X), R(p.Y), R(p.Z) };
        public static double[] P2(Point3d p) => new[] { R(p.X), R(p.Y) };
        public static double[] P2(Point2d p) => new[] { R(p.X), R(p.Y) };
        public static double Ang(double radians) => R(radians * Deg);

        public static Point3d ToP3(double[] a) => new Point3d(a[0], a[1], a.Length > 2 ? a[2] : 0);
        public static Point2d ToP2(double[] a) => new Point2d(a[0], a[1]);

        public static Point3d ReqPoint(IDictionary<string, object> a, string key)
        {
            var p = Args.Point(a, key);
            if (p == null) throw new ArgumentException("Falta el punto '" + key + "' ([x, y] o [x, y, z]).");
            return ToP3(p);
        }

        public static double[] Ext(Extents3d e) => new[] { R(e.MinPoint.X), R(e.MinPoint.Y), R(e.MaxPoint.X), R(e.MaxPoint.Y) };

        public static bool TryExtents(Entity e, out Extents3d ext)
        {
            try { ext = e.GeometricExtents; return true; }
            catch { ext = new Extents3d(); return false; }
        }

        // ------------------------------------------------------------ handles
        public static ObjectId IdFromHandle(Database db, string handle)
        {
            if (string.IsNullOrWhiteSpace(handle)) throw new ArgumentException("Handle vacío");
            long value;
            if (!long.TryParse(handle.Trim(), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out value))
                throw new ArgumentException("Handle inválido: " + handle);
            try
            {
                var id = db.GetObjectId(false, new Handle(value), 0);
                if (id.IsNull || id.IsErased) throw new ArgumentException("La entidad " + handle + " no existe o fue borrada.");
                return id;
            }
            catch (Autodesk.AutoCAD.Runtime.Exception)
            {
                throw new ArgumentException("No existe ninguna entidad con handle " + handle);
            }
        }

        public static string H(ObjectId id) => id.Handle.ToString();

        // ------------------------------------------------------------ comodines
        public static Regex Wildcards(IEnumerable<string> patterns)
        {
            if (patterns == null) return null;
            var parts = patterns.Where(p => !string.IsNullOrWhiteSpace(p))
                .Select(p => "^" + Regex.Escape(p.Trim()).Replace("\\*", ".*").Replace("\\?", ".") + "$").ToList();
            if (parts.Count == 0) return null;
            return new Regex(string.Join("|", parts), RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        }

        // ------------------------------------------------------------ espacios / presentaciones
        public sealed class SpaceRef
        {
            public string Name;
            public ObjectId BlockId;
        }

        /// <summary>
        /// "model" (por defecto), "current", "paper" (presentación actual o la primera), "all" (modelo + todas las presentaciones)
        /// o el nombre de una presentación.
        /// </summary>
        public static List<SpaceRef> ResolveSpaces(Database db, Transaction tr, string space)
        {
            space = string.IsNullOrWhiteSpace(space) ? "model" : space.Trim();
            var result = new List<SpaceRef>();
            var bt = (BlockTable)tr.GetObject(db.BlockTableId, OpenMode.ForRead);
            var layouts = Layouts(db, tr);

            switch (space.ToLowerInvariant())
            {
                case "model":
                case "modelo":
                    result.Add(new SpaceRef { Name = "Model", BlockId = bt[BlockTableRecord.ModelSpace] });
                    return result;
                case "current":
                case "actual":
                    {
                        var id = db.CurrentSpaceId;
                        var btr = (BlockTableRecord)tr.GetObject(id, OpenMode.ForRead);
                        string name = btr.IsLayout ? ((Layout)tr.GetObject(btr.LayoutId, OpenMode.ForRead)).LayoutName : btr.Name;
                        result.Add(new SpaceRef { Name = name, BlockId = id });
                        return result;
                    }
                case "all":
                case "todo":
                    foreach (var l in layouts) result.Add(new SpaceRef { Name = l.LayoutName, BlockId = l.BlockTableRecordId });
                    return result;
                case "paper":
                case "papel":
                    {
                        string current = LayoutManager.Current.CurrentLayout;
                        var lay = layouts.FirstOrDefault(l => !l.ModelType && l.LayoutName == current)
                                  ?? layouts.FirstOrDefault(l => !l.ModelType);
                        if (lay == null) throw new ArgumentException("El dibujo no tiene presentaciones.");
                        result.Add(new SpaceRef { Name = lay.LayoutName, BlockId = lay.BlockTableRecordId });
                        return result;
                    }
                default:
                    {
                        var rx = Wildcards(space.Split(','));
                        foreach (var l in layouts)
                            if (rx.IsMatch(l.LayoutName))
                                result.Add(new SpaceRef { Name = l.LayoutName, BlockId = l.BlockTableRecordId });
                        if (result.Count == 0) throw new ArgumentException("No hay ninguna presentación llamada '" + space + "'.");
                        return result;
                    }
            }
        }

        /// <summary>Presentaciones ordenadas por pestaña (Model primero).</summary>
        public static List<Layout> Layouts(Database db, Transaction tr)
        {
            var dict = (DBDictionary)tr.GetObject(db.LayoutDictionaryId, OpenMode.ForRead);
            var list = new List<Layout>();
            foreach (DBDictionaryEntry de in dict)
                list.Add((Layout)tr.GetObject(de.Value, OpenMode.ForRead));
            return list.OrderBy(l => l.TabOrder).ToList();
        }

        // ------------------------------------------------------------ capas, tipos de línea, estilos
        public static ObjectId EnsureLayer(Database db, Transaction tr, string name, bool create = true)
        {
            var lt = (LayerTable)tr.GetObject(db.LayerTableId, OpenMode.ForRead);
            if (lt.Has(name)) return lt[name];
            if (!create) throw new ArgumentException("La capa '" + name + "' no existe.");
            SymbolUtilityServices.ValidateSymbolName(name, false);
            lt.UpgradeOpen();
            var rec = new LayerTableRecord { Name = name };
            var id = lt.Add(rec);
            tr.AddNewlyCreatedDBObject(rec, true);
            return id;
        }

        public static ObjectId EnsureLinetype(Database db, Transaction tr, string name)
        {
            var lt = (LinetypeTable)tr.GetObject(db.LinetypeTableId, OpenMode.ForRead);
            if (lt.Has(name)) return lt[name];
            string file = Convert.ToInt32(AcApp.GetSystemVariable("MEASUREMENT")) == 1 ? "acadiso.lin" : "acad.lin";
            try { db.LoadLineTypeFile(name, file); }
            catch (System.Exception ex) { throw new ArgumentException("No se pudo cargar el tipo de línea '" + name + "' desde " + file + ": " + ex.Message); }
            lt = (LinetypeTable)tr.GetObject(db.LinetypeTableId, OpenMode.ForRead);
            if (!lt.Has(name)) throw new ArgumentException("Tipo de línea desconocido: " + name);
            return lt[name];
        }

        public static ObjectId TextStyle(Database db, Transaction tr, string name)
        {
            var st = (TextStyleTable)tr.GetObject(db.TextStyleTableId, OpenMode.ForRead);
            if (!st.Has(name)) throw new ArgumentException("No existe el estilo de texto '" + name + "'.");
            return st[name];
        }

        public static string LinetypeName(Transaction tr, ObjectId id)
        {
            if (id.IsNull) return null;
            return ((LinetypeTableRecord)tr.GetObject(id, OpenMode.ForRead)).Name;
        }

        // ------------------------------------------------------------ colores
        public static object ColorToJson(Color c)
        {
            if (c == null) return null;
            if (c.IsByLayer) return "bylayer";
            if (c.IsByBlock) return "byblock";
            if (c.ColorMethod == ColorMethod.ByAci) return (int)c.ColorIndex;
            if (c.ColorMethod == ColorMethod.ByColor || c.ColorMethod == ColorMethod.ByPen)
                return "#" + c.Red.ToString("X2") + c.Green.ToString("X2") + c.Blue.ToString("X2");
            return c.ColorIndex;
        }

        /// <summary>Acepta índice ACI (1-255), "bylayer", "byblock", "#RRGGBB", "r,g,b" o [r,g,b].</summary>
        public static Color ParseColor(object v)
        {
            if (v == null) throw new ArgumentException("Color vacío");
            if (v is List<object> l && l.Count == 3)
                return Color.FromRgb((byte)Args.ToDouble(l[0], 0), (byte)Args.ToDouble(l[1], 0), (byte)Args.ToDouble(l[2], 0));
            if (v is string s)
            {
                s = s.Trim().ToLowerInvariant();
                if (s == "bylayer" || s == "porcapa") return Color.FromColorIndex(ColorMethod.ByLayer, 256);
                if (s == "byblock" || s == "porbloque") return Color.FromColorIndex(ColorMethod.ByBlock, 0);
                if (s.StartsWith("#") && s.Length == 7)
                    return Color.FromRgb(Convert.ToByte(s.Substring(1, 2), 16), Convert.ToByte(s.Substring(3, 2), 16), Convert.ToByte(s.Substring(5, 2), 16));
                var parts = s.Split(',');
                if (parts.Length == 3)
                    return Color.FromRgb(byte.Parse(parts[0].Trim()), byte.Parse(parts[1].Trim()), byte.Parse(parts[2].Trim()));
                var named = new Dictionary<string, short>
                {
                    ["red"] = 1, ["rojo"] = 1, ["yellow"] = 2, ["amarillo"] = 2, ["green"] = 3, ["verde"] = 3,
                    ["cyan"] = 4, ["cian"] = 4, ["blue"] = 5, ["azul"] = 5, ["magenta"] = 6, ["white"] = 7, ["blanco"] = 7,
                    ["gray"] = 8, ["gris"] = 8
                };
                if (named.TryGetValue(s, out short idx)) return Color.FromColorIndex(ColorMethod.ByAci, idx);
                if (short.TryParse(s, out short n)) return Color.FromColorIndex(ColorMethod.ByAci, n);
                throw new ArgumentException("Color no reconocido: " + v);
            }
            short aci = (short)Args.ToDouble(v, 7);
            if (aci == 256) return Color.FromColorIndex(ColorMethod.ByLayer, 256);
            if (aci == 0) return Color.FromColorIndex(ColorMethod.ByBlock, 0);
            return Color.FromColorIndex(ColorMethod.ByAci, aci);
        }

        // ------------------------------------------------------------ valores sueltos (variables, propiedades dinámicas)
        public static object ToJsonValue(object v)
        {
            switch (v)
            {
                case null: return null;
                case Point3d p: return P(p);
                case Point2d p2: return P2(p2);
                case Vector3d vec: return new[] { R(vec.X), R(vec.Y), R(vec.Z) };
                case ObjectId id: return id.IsNull ? null : H(id);
                case double d: return R(d);
                case string s: return s;
                case bool b: return b;
                case short or int or long or float or byte or decimal: return v;
                default: return v.ToString();
            }
        }

        /// <summary>Convierte un valor JSON al tipo del valor actual (útil para variables y propiedades dinámicas).</summary>
        public static object CoerceLike(object current, object value)
        {
            if (current == null) return value;
            switch (current)
            {
                case short _: return Convert.ToInt16(Args.ToDouble(value, 0));
                case int _: return Convert.ToInt32(Args.ToDouble(value, 0));
                case long _: return Convert.ToInt64(Args.ToDouble(value, 0));
                case double _: return Args.ToDouble(value, 0);
                case string _: return Convert.ToString(value, CultureInfo.InvariantCulture);
                case Point3d _: return ToP3(Args.Point(value));
                case Point2d _: return ToP2(Args.Point(value));
                case bool _: return value is bool b ? b : Args.ToDouble(value, 0) != 0;
                default: return value;
            }
        }
    }
}
