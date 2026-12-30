// Utilidades comunes de Civil 3D: contexto con transacción, búsqueda de objetos por nombre, estilos, capas y descripción de objetos.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using AcadMcp;
using AcadMcp.Core;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using Autodesk.Civil.ApplicationServices;
using Autodesk.Civil.DatabaseServices;
using Autodesk.Civil.DatabaseServices.Styles;
using Autodesk.Civil.Settings;
using CivEntity = Autodesk.Civil.DatabaseServices.Entity;
using DBObject = Autodesk.AutoCAD.DatabaseServices.DBObject;
using D = System.Collections.Generic.Dictionary<string, object>;

namespace Civil3DMcp
{
    /// <summary>Documento, base de datos, CivilDocument y transacción de una llamada.</summary>
    internal sealed class Ctx
    {
        public Document Doc;
        public Database Db;
        public CivilDocument Civil;
        public Transaction Tr;

        public T Get<T>(ObjectId id, bool write = false) where T : class
        {
            var o = Tr.GetObject(id, write ? OpenMode.ForWrite : OpenMode.ForRead) as T;
            if (o == null) throw new ArgumentException("El objeto " + id.Handle + " no es de tipo " + typeof(T).Name + ".");
            return o;
        }
    }

    internal static class Civ
    {
        // ------------------------------------------------------------ ejecución
        public static ToolResult Run(Func<Ctx, object> work, int timeoutMs = 120000, bool write = false) => ToolResult.Data(MainThread.Run(() =>
        {
            var doc = AcadUtil.Doc();
            using (doc.LockDocument(DocumentLockMode.ProtectedAutoWrite, "C3M", "C3M", false))
            {
                // Fuera de un comando, AutoCAD junta todos los cambios en un solo grupo: sin esta marca, una U desharía todo lo hecho por el agente.
                dynamic com = write ? Autodesk.AutoCAD.ApplicationServices.DocumentExtension.GetAcadDocument(doc) : null;
                if (write) com.StartUndoMark();
                try
                {
                    using (var tr = doc.Database.TransactionManager.StartTransaction())
                    {
                        var c = new Ctx { Doc = doc, Db = doc.Database, Civil = CivilApplication.ActiveDocument, Tr = tr };
                        // Todo se convierte a texto antes del Commit: usar la transacción después de cerrarla puede cerrar Civil 3D.
                        string json = AcadMcp.Core.Json.Serialize(work(c));
                        tr.Commit();
                        return json;
                    }
                }
                finally { if (write) com.EndUndoMark(); }
            }
        }, timeoutMs));

        // ------------------------------------------------------------ tipos de objeto
        public static readonly string[] Kinds =
        {
            "alignment", "profile", "profile_view", "surface", "corridor", "assembly", "subassembly", "point", "point_group",
            "site", "parcel", "feature_line", "sample_line_group", "sample_line", "section", "section_view",
            "pipe_network", "pipe", "structure", "pressure_network", "pressure_pipe", "pressure_fitting", "pressure_appurtenance",
            "catchment_group", "catchment", "view_frame_group", "view_frame", "match_line", "intersection", "bridge"
        };

        public static IEnumerable<ObjectId> Ids(Ctx c, string kind)
        {
            var civ = c.Civil;
            switch (kind)
            {
                case "alignment": return civ.GetAlignmentIds().Cast<ObjectId>();
                case "profile": return Children<Alignment>(c, "alignment", a => a.GetProfileIds());
                case "profile_view": return Children<Alignment>(c, "alignment", a => a.GetProfileViewIds());
                case "surface": return civ.GetSurfaceIds().Cast<ObjectId>();
                case "corridor": return civ.CorridorCollection.ToList();
                case "assembly": return civ.AssemblyCollection.ToList();
                case "subassembly": return civ.SubassemblyCollection.ToList();
                case "point": return civ.CogoPoints.ToList();
                case "point_group": return civ.PointGroups.ToList();
                case "site": return civ.GetSiteIds().Cast<ObjectId>();
                case "parcel": return Children<Site>(c, "site", s => s.GetParcelIds());
                case "feature_line":
                    return civ.GetSitelessFeatureLineIds().Cast<ObjectId>()
                        .Concat(Children<Site>(c, "site", s => s.GetFeatureLineIds())).Distinct();
                case "sample_line_group": return Children<Alignment>(c, "alignment", a => a.GetSampleLineGroupIds());
                case "sample_line": return Children<SampleLineGroup>(c, "sample_line_group", g => g.GetSampleLineIds());
                case "section": return Children<SampleLine>(c, "sample_line", s => s.GetSectionIds());
                case "section_view": return Children<SampleLine>(c, "sample_line", s => s.GetSectionViewIds());
                case "pipe_network": return civ.GetPipeNetworkIds().Cast<ObjectId>();
                case "pipe": return Children<Network>(c, "pipe_network", n => n.GetPipeIds());
                case "structure": return Children<Network>(c, "pipe_network", n => n.GetStructureIds());
                case "pressure_network": return CivilDocumentPressurePipesExtension.GetPressurePipeNetworkIds(civ).Cast<ObjectId>();
                case "pressure_pipe": return Children<PressurePipeNetwork>(c, "pressure_network", n => n.GetPipeIds());
                case "pressure_fitting": return Children<PressurePipeNetwork>(c, "pressure_network", n => n.GetFittingIds());
                case "pressure_appurtenance": return Children<PressurePipeNetwork>(c, "pressure_network", n => n.GetAppurtenanceIds());
                case "catchment_group": return civ.GetCatchmentGroups().ToList();
                case "catchment": return Children<CatchmentGroup>(c, "catchment_group", g => g.GetAllCatchmentIds());
                case "view_frame_group": return civ.GetViewFrameGroupIds().Cast<ObjectId>();
                case "view_frame": return Children<ViewFrameGroup>(c, "view_frame_group", g => g.GetViewFrameIds());
                case "match_line": return Children<ViewFrameGroup>(c, "view_frame_group", g => g.GetMatchLineIds());
                case "intersection": return civ.GetIntersectionIds().Cast<ObjectId>();
                case "bridge": return civ.GetBridgeIds().Cast<ObjectId>();
                default: throw new ArgumentException("Tipo de objeto desconocido: " + kind + ". Válidos: " + string.Join(", ", Kinds));
            }
        }

        private static IEnumerable<ObjectId> Children<T>(Ctx c, string parentKind, Func<T, ObjectIdCollection> get) where T : class
        {
            foreach (var id in Ids(c, parentKind))
                foreach (ObjectId child in get(c.Get<T>(id)))
                    yield return child;
        }

        // ------------------------------------------------------------ búsqueda
        public static string NameOf(Ctx c, ObjectId id)
        {
            if (id.IsNull || id.IsErased) return null;
            return NameOf(c.Tr.GetObject(id, OpenMode.ForRead));
        }

        public static string NameOf(object o)
        {
            try
            {
                if (o is CivEntity e) return e.Name;
                // 'Name' puede estar redefinido solo con set en la clase derivada: se busca el primero que se pueda leer.
                for (var t = o.GetType(); t != null; t = t.BaseType)
                {
                    var p = t.GetProperty("Name", BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly);
                    if (p != null && p.CanRead) return Convert.ToString(p.GetValue(o));
                }
            }
            catch { }
            return null;
        }

        /// <summary>Acepta "nombre", "tipo:nombre", "handle:2A3F" o un handle suelto. kinds limita dónde se busca el nombre.</summary>
        public static ObjectId Find(Ctx c, string target, params string[] kinds)
        {
            if (string.IsNullOrWhiteSpace(target)) throw new ArgumentException("Falta indicar el objeto (nombre, tipo:nombre o handle:XXXX).");
            target = target.Trim();
            if (target.StartsWith("handle:", StringComparison.OrdinalIgnoreCase)) return AcadUtil.IdFromHandle(c.Db, target.Substring(7));
            int colon = target.IndexOf(':');
            if (colon > 0 && Kinds.Contains(target.Substring(0, colon).ToLowerInvariant()))
            {
                kinds = new[] { target.Substring(0, colon).ToLowerInvariant() };
                target = target.Substring(colon + 1).Trim();
            }
            if (kinds.Length == 0) kinds = Kinds.Where(k => k != "point" && k != "section").ToArray();

            var hits = new List<KeyValuePair<string, ObjectId>>();
            foreach (var k in kinds)
            {
                if (k == "point")
                {
                    if (uint.TryParse(target, out uint n) && c.Civil.CogoPoints.Contains(n)) return c.Civil.CogoPoints.GetPointByPointNumber(n);
                    continue;
                }
                foreach (var id in Ids(c, k))
                    if (string.Equals(NameOf(c, id), target, StringComparison.OrdinalIgnoreCase))
                        hits.Add(new KeyValuePair<string, ObjectId>(k, id));
            }
            if (hits.Count == 1) return hits[0].Value;
            if (hits.Count > 1)
                throw new ArgumentException("Hay " + hits.Count + " objetos llamados '" + target + "': " +
                    string.Join(", ", hits.Take(10).Select(h => h.Key + " handle:" + h.Value.Handle)) + ". Indica el handle.");
            try { return AcadUtil.IdFromHandle(c.Db, target); }
            catch (ArgumentException) { }
            var names = kinds.Length == 1 && kinds[0] != "point"
                ? Ids(c, kinds[0]).Take(30).Select(i => NameOf(c, i)).ToList() : new List<string>();
            throw new ArgumentException("No existe '" + target + "' (" + string.Join("/", kinds.Take(4)) + ")." +
                (names.Count > 0 ? " Disponibles: " + string.Join(", ", names) : ""));
        }

        public static T Find<T>(Ctx c, string target, string kind, bool write = false) where T : class =>
            c.Get<T>(Find(c, target, kind), write);

        public static ObjectIdCollection Entities(Ctx c, List<string> handles)
        {
            var col = new ObjectIdCollection();
            foreach (var h in handles ?? new List<string>())
                col.Add(AcadUtil.IdFromHandle(c.Db, h.StartsWith("handle:", StringComparison.OrdinalIgnoreCase) ? h.Substring(7) : h));
            if (col.Count == 0) throw new ArgumentException("Falta la lista de handles.");
            return col;
        }

        // ------------------------------------------------------------ estilos y capas
        public static ObjectId Style(Ctx c, TreeNodeCollectionBase styles, string name)
        {
            if (!string.IsNullOrWhiteSpace(name))
            {
                if (styles.Contains(name)) return styles[name];
                throw new ArgumentException("No existe el estilo '" + name + "'. Disponibles: " +
                    string.Join(", ", styles.ToObjectIds().Cast<ObjectId>().Take(40).Select(i => NameOf(c, i))));
            }
            if (styles.Contains("Standard")) return styles["Standard"];
            return styles.Count > 0 ? styles[0] : ObjectId.Null;
        }

        public static ObjectId Layer(Ctx c, string name, SettingsObjectLayerType type)
        {
            if (!string.IsNullOrWhiteSpace(name)) return AcadUtil.EnsureLayer(c.Db, c.Tr, name);
            var id = c.Civil.Settings.DrawingSettings.ObjectLayerSettings.GetObjectLayerSetting(type).LayerId;
            return id.IsNull ? c.Db.Clayer : id;
        }

        public static ObjectId SiteId(Ctx c, string name) => string.IsNullOrWhiteSpace(name) ? ObjectId.Null : Find(c, name, "site");

        // ------------------------------------------------------------ argumentos
        public static string Req(IDictionary<string, object> a, string key) =>
            Args.Has(a, key) ? Args.Str(a, key) : throw new ArgumentException("Falta el parámetro '" + key + "'.");

        public static double Station(IDictionary<string, object> a, string key, double def) =>
            Args.Has(a, key) ? Stations.Parse(Args.Get(a, key)) : def;

        public static List<double[]> Points(IDictionary<string, object> a, string key)
        {
            var l = Args.List(a, key);
            if (l == null || l.Count == 0) throw new ArgumentException("Falta la lista '" + key + "'.");
            // Un solo punto [x, y] también vale.
            if (!(l[0] is List<object>) && !(l[0] is D)) return new List<double[]> { Args.Point(l) ?? throw new ArgumentException("Punto no válido en '" + key + "'.") };
            return l.Select((p, i) => Args.Point(p) ?? throw new ArgumentException(key + "[" + i + "] no es un punto.")).ToList();
        }

        public static Point3dCollection P3(IEnumerable<double[]> pts)
        {
            var col = new Point3dCollection();
            foreach (var p in pts) col.Add(AcadUtil.ToP3(p));
            return col;
        }

        public static Point2dCollection P2(IEnumerable<double[]> pts)
        {
            var col = new Point2dCollection();
            foreach (var p in pts) col.Add(AcadUtil.ToP2(p));
            return col;
        }

        // ------------------------------------------------------------ descripción de objetos
        public static D Ref(Ctx c, ObjectId id)
        {
            if (id.IsNull) return null;
            var d = new D { ["handle"] = AcadUtil.H(id), ["type"] = id.ObjectClass.Name.Replace("AeccDb", "") };
            var n = NameOf(c, id);
            if (n != null) d["name"] = n;
            return d;
        }

        public static object Try(Func<object> f)
        {
            try { return f(); } catch { return null; }
        }

        private static readonly HashSet<string> Skip = new HashSet<string>
        {
            "Document", "Application", "AcadObject", "UnmanagedObject", "Drawable", "XData", "Database", "Solid3dBody", "GeometryGenerator",
            "AutoDelete", "IsDisposed", "FingerPrint", "DesignCheckSetName", "DesignCheckSetId"
        };

        /// <summary>Convierte cualquier valor de la API en datos simples. depth = niveles de objetos anidados que se abren.</summary>
        public static object Describe(Ctx c, object v, int depth, int maxItems = 50)
        {
            switch (v)
            {
                case null: return null;
                case ObjectId id: return Ref(c, id);
                case string _: case bool _: case Enum _: return v is Enum ? v.ToString() : v;
                case Guid g: return g.ToString();
                case Type t: return t.FullName;
                case double dbl: return AcadUtil.R(dbl);
                case Vector2d v2: return new[] { AcadUtil.R(v2.X), AcadUtil.R(v2.Y) };
                case LineSegment3d ls: return new[] { AcadUtil.P(ls.StartPoint), AcadUtil.P(ls.EndPoint) };
            }
            if (v is Point3d || v is Point2d || v is Vector3d) return AcadUtil.ToJsonValue(v);
            if (v is char) return v.ToString();
            if (v is ushort || v is sbyte) return Convert.ToInt32(v);
            if (v.GetType().IsPrimitive || v is decimal) return v;
            if (v is DBObject dbo && depth <= 0) return Ref(c, dbo.ObjectId);
            if (v is IEnumerable en)
            {
                var items = new List<object>();
                int n = 0;
                foreach (var x in en) { if (n++ < maxItems) items.Add(Describe(c, x, depth - 1, maxItems)); else break; }
                if (n <= maxItems) return items;
                return new D { ["items"] = items, ["truncated_at"] = maxItems };
            }
            if (depth <= 0) return NameOf(v) ?? v.GetType().Name;
            return Properties(c, v, depth, null, maxItems);
        }

        /// <summary>
        /// Propiedades legibles de un objeto. Las que Civil 3D rechaza en ese estado se omiten. Sin una lista pedida, las compuestas
        /// (colecciones, objetos internos) solo se nombran: leer algunas en ciertos objetos cierra Civil 3D sin dar un error capturable.
        /// </summary>
        public static D Properties(Ctx c, object o, int depth, HashSet<string> only = null, int maxItems = 50)
        {
            var d = new D();
            var more = new List<object>();
            foreach (var p in ReadableProps(o.GetType()))
            {
                if (only != null ? !only.Contains(p.Name) : Skip.Contains(p.Name)) continue;
                if (only == null && depth <= 1 && !Simple(p.PropertyType)) { more.Add(p.Name); continue; }
                if (Trace) AcadMcp.Core.FileLog.Write("leyendo " + o.GetType().Name + "." + p.Name);
                object val;
                try { val = p.GetValue(o); }
                catch (Exception ex)
                {
                    if (only != null) d[p.Name] = "(no disponible: " + (ex.InnerException ?? ex).Message + ")";
                    continue;
                }
                d[p.Name] = Describe(c, val, depth - 1, maxItems);
            }
            if (more.Count > 0) d["_more"] = more;
            return d;
        }

        /// <summary>C3D_MCP_TRACE=1 anota cada propiedad antes de leerla: si Civil 3D se cierra, la última línea del registro dice cuál fue.</summary>
        private static readonly bool Trace = Environment.GetEnvironmentVariable("C3D_MCP_TRACE") == "1";

        private static bool Simple(Type t)
        {
            t = Nullable.GetUnderlyingType(t) ?? t;
            return t.IsPrimitive || t.IsEnum || t == typeof(string) || t == typeof(decimal) || t == typeof(DateTime) || t == typeof(Guid) || t == typeof(ObjectId)
                || t == typeof(Handle) || t == typeof(Point3d) || t == typeof(Point2d) || t == typeof(Vector3d) || t == typeof(Vector2d);
        }

        /// <summary>Propiedades que cierran Civil 3D al leerlas (acceso a memoria no válido, sin error capturable). No se leen nunca.</summary>
        public static bool Fatal(Type type, string name) => name == "IsEditable" && typeof(Profile).IsAssignableFrom(type);

        private static IEnumerable<PropertyInfo> ReadableProps(Type type)
        {
            var seen = new HashSet<string>();
            for (var t = type; t != null && t != typeof(object); t = t.BaseType)
            {
                bool civil = (t.Namespace ?? "").StartsWith("Autodesk.Civil");
                foreach (var p in t.GetProperties(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly))
                {
                    if (!p.CanRead || p.GetIndexParameters().Length > 0 || !seen.Add(p.Name) || Fatal(type, p.Name)) continue;
                    // De las clases base de AutoCAD solo interesan estas; el resto lo da AutoCAD-MCP.
                    if (!civil && p.Name != "Layer" && p.Name != "Handle" && !(t.Namespace ?? "").StartsWith("Autodesk.AutoCAD.Geometry")) continue;
                    yield return p;
                }
            }
        }
    }
}
