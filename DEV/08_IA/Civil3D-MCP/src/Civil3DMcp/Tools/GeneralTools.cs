// Herramientas generales: resumen, listado, propiedades, borrado, estilos y reconstrucción.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using AcadMcp;
using AcadMcp.Core;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.Civil.DatabaseServices;
using Autodesk.Civil.DatabaseServices.Styles;
using CivEntity = Autodesk.Civil.DatabaseServices.Entity;
using CivSurface = Autodesk.Civil.DatabaseServices.Surface;
using Section = Autodesk.Civil.DatabaseServices.Section;
using D = System.Collections.Generic.Dictionary<string, object>;

namespace Civil3DMcp
{
    internal static partial class ToolCatalog
    {
        private static ToolDef CivilInfo() => ReadTool("civil_info", "Resumen de Civil 3D",
            "Resumen de los objetos de Civil 3D del dibujo activo: cantidades por tipo, unidades, sistema de coordenadas y nombres " +
            "principales. Úsala primero.", null, R(), (c, a) =>
            {
                var counts = new D();
                foreach (var k in Civ.Kinds)
                {
                    int n = Civ.Ids(c, k).Count();
                    if (n > 0) counts[k] = n;
                }
                var names = new D();
                foreach (var k in new[] { "alignment", "surface", "corridor", "assembly", "pipe_network", "pressure_network", "site" })
                    if (counts.ContainsKey(k)) names[k] = Civ.Ids(c, k).Take(30).Select(i => Civ.NameOf(c, i)).ToList();
                var uz = c.Civil.Settings.DrawingSettings.UnitZoneSettings;
                return new D
                {
                    ["drawing"] = c.Doc.Name,
                    ["modified"] = Convert.ToInt32(Autodesk.AutoCAD.ApplicationServices.Application.GetSystemVariable("DBMOD")) != 0,
                    ["drawing_units"] = Civ.Try(() => uz.DrawingUnits.ToString()),
                    ["drawing_scale"] = Civ.Try(() => uz.DrawingScale),
                    ["coordinate_system"] = Civ.Try(() => uz.CoordinateSystemCode),
                    ["counts"] = counts, ["names"] = names
                };
            });

        private static ToolDef ListObjects() => ReadTool("list_objects", "Listar objetos",
            "Lista los objetos de Civil 3D de un tipo con nombre, handle, estilo y capa.", new D
            {
                ["kind"] = Schema.Str("Tipo de objeto", Civ.Kinds),
                ["filter"] = Schema.StrArr("Comodines del nombre, p. ej. \"EJE*\""),
                ["parent"] = Schema.Str("Solo los de este padre (alineamiento, red, grupo de líneas de muestreo o sitio)"),
                ["limit"] = Schema.Int("Máximo de objetos (100 por defecto)"),
                ["offset"] = Schema.Int("Saltar los primeros N")
            }, R("kind"), (c, a) =>
            {
                string kind = Civ.Req(a, "kind");
                var rx = AcadUtil.Wildcards(Args.StrList(a, "filter"));
                int limit = Args.Int(a, "limit", 100), offset = Args.Int(a, "offset"), total = 0;
                IEnumerable<ObjectId> ids = Civ.Ids(c, kind);
                if (Args.Has(a, "parent"))
                {
                    var parent = Civ.Find(c, Args.Str(a, "parent"));
                    ids = ids.Where(i => ParentOf(c, i) == parent);
                }
                var list = new List<object>();
                foreach (var id in ids)
                {
                    var o = c.Tr.GetObject(id, OpenMode.ForRead);
                    string name = Civ.NameOf(o);
                    if (rx != null && !rx.IsMatch(name ?? "")) continue;
                    if (total++ < offset || list.Count >= limit) continue;
                    var d = new D { ["name"] = name, ["handle"] = AcadUtil.H(id), ["type"] = o.GetType().Name };
                    if (o is CivEntity e)
                    {
                        d["layer"] = e.Layer;
                        if (Civ.Try(() => e.StyleName) is string st && st.Length > 0) d["style"] = st;
                        if (e.IsReferenceObject) d["data_shortcut"] = true;
                    }
                    if (o is CogoPoint p) { d["number"] = p.PointNumber; d["location"] = AcadUtil.P(p.Location); d["description"] = p.RawDescription; }
                    list.Add(d);
                }
                return new D { ["kind"] = kind, ["total"] = total, ["objects"] = list };
            });

        private static ObjectId ParentOf(Ctx c, ObjectId id)
        {
            switch (c.Tr.GetObject(id, OpenMode.ForRead))
            {
                case Profile p: return p.AlignmentId;
                case ProfileView v: return v.AlignmentId;
                case SampleLineGroup g: return g.ParentAlignmentId;
                case SampleLine s: return s.GroupId;
                case Section s: return s.SampleLineId;
                case SectionView s: return s.SampleLineId;
                case Part p: return p.NetworkId;
                case FeatureLine f: return f.SiteId;
                case Alignment al: return al.SiteId;
                case ViewFrame v: return v.GroupId;
                case Catchment k: return k.ContainingGroupId;
                default: return ObjectId.Null;
            }
        }

        private static ToolDef GetObject() => ReadTool("get_object", "Propiedades de un objeto",
            "Devuelve las propiedades de cualquier objeto de Civil 3D (o de un estilo, por handle). Las colecciones y objetos internos salen solo por nombre en '_more': pídelos con 'properties'.", new D
            {
                ["target"] = Schema.Str("Nombre, tipo:nombre o handle:XXXX. Punto COGO: \"point:123\""),
                ["properties"] = Schema.StrArr("Solo estas propiedades (nombres de la API)"),
                ["depth"] = Schema.Int("Niveles: 1 por defecto, máximo 4"),
                ["max_items"] = Schema.Int("Máximo de elementos por colección (50 por defecto)")
            }, R("target"), (c, a) =>
            {
                var id = Civ.Find(c, Civ.Req(a, "target"));
                var o = c.Tr.GetObject(id, OpenMode.ForRead);
                var only = Args.StrList(a, "properties");
                int depth = Math.Max(1, Math.Min(4, Args.Int(a, "depth", 1)));
                var d = Civ.Ref(c, id);
                d["class"] = o.GetType().FullName;
                d["properties"] = Civ.Properties(c, o, depth, only == null || only.Count == 0 ? null : new HashSet<string>(only), Args.Int(a, "max_items", 50));
                // La API .NET no da el área de la parcela; la de COM sí.
                if (o is Parcel) d["statistics"] = Civ.Try(() =>
                {
                    dynamic com = o.AcadObject;
                    return new D { ["area"] = (double)com.Statistics.Area, ["perimeter"] = (double)com.Statistics.Perimeter };
                });
                return d;
            });

        private static ToolDef SetProperties() => WriteTool("set_properties", "Cambiar propiedades",
            "Cambia propiedades de uno o varios objetos de Civil 3D: Name, Description, Layer, StyleName, y cualquier otra con escritura " +
            "que muestre get_object. Los estilos se dan por nombre en 'style'.", new D
            {
                ["targets"] = Schema.StrArr("Objetos (nombre, tipo:nombre o handle:XXXX)"),
                ["properties"] = Schema.AnyObj("{Propiedad: valor}"),
                ["style"] = Schema.Str("Nombre del estilo nuevo")
            }, R("targets"), (c, a) =>
            {
                var props = Args.Dict(a, "properties") ?? new D();
                if (props.Count == 0 && !Args.Has(a, "style")) throw new ArgumentException("Indica 'properties' o 'style'.");
                var done = new List<object>();
                foreach (var t in Args.List(a, "targets"))
                {
                    var o = c.Tr.GetObject(Civ.Find(c, Convert.ToString(t)), OpenMode.ForWrite);
                    foreach (var kv in props) Reflect.SetProperty(c, o, kv.Key, kv.Value, null);
                    if (Args.Has(a, "style")) Reflect.SetProperty(c, o, "StyleName", Args.Str(a, "style"), null);
                    done.Add(Civ.Ref(c, o.ObjectId));
                }
                return new D { ["updated"] = done };
            });

        private static ToolDef DeleteObjects() => WriteTool("delete_objects", "Borrar objetos",
            "Borra objetos de Civil 3D. Sin confirm=true solo muestra qué se borraría y qué depende de ellos. Se deshace con U.", new D
            {
                ["targets"] = Schema.StrArr("Objetos (nombre, tipo:nombre o handle:XXXX)"),
                ["confirm"] = Schema.Bool("true para borrar de verdad")
            }, R("targets"), (c, a) =>
            {
                var ids = Args.List(a, "targets").Select(t => Civ.Find(c, Convert.ToString(t))).Distinct().ToList();
                bool confirm = Args.Bool(a, "confirm");
                var list = new List<object>();
                foreach (var id in ids)
                {
                    var d = Civ.Ref(c, id);
                    if (c.Tr.GetObject(id, OpenMode.ForRead) is Alignment al)
                        d["dependents"] = new D
                        {
                            ["profiles"] = al.GetProfileIds().Count, ["profile_views"] = al.GetProfileViewIds().Count,
                            ["sample_line_groups"] = al.GetSampleLineGroupIds().Count
                        };
                    list.Add(d);
                }
                if (confirm)
                    foreach (var id in ids)
                    {
                        var o = c.Tr.GetObject(id, OpenMode.ForWrite);
                        if (o is CogoPoint) c.Civil.CogoPoints.Remove(id);
                        else if (o is PointGroup) c.Civil.PointGroups.Remove(id);
                        else o.Erase();
                    }
                return new D { [confirm ? "deleted" : "would_delete"] = list };
            }, destructive: true);

        private static ToolDef ListStyles() => ReadTool("list_styles", "Listar estilos",
            "Sin 'category' lista las categorías de estilos, etiquetas, conjuntos, tablas y listas de piezas. Con 'category' lista sus " +
            "estilos con handle. Ejemplos: SurfaceStyles, AlignmentStyles, LabelStyles.SurfaceLabelStyles.SpotElevationLabelStyles.", new D
            {
                ["category"] = Schema.Str("Categoría, tal como la devuelve esta herramienta"),
                ["filter"] = Schema.StrArr("Comodines del nombre")
            }, R(), (c, a) =>
            {
                if (!Args.Has(a, "category"))
                {
                    var cats = new D();
                    WalkStyles(c.Civil.Styles, "", cats, 0);
                    return new D { ["categories"] = cats };
                }
                string cat = Args.Str(a, "category");
                var rx = AcadUtil.Wildcards(Args.StrList(a, "filter"));
                var col = StyleCategory(c, cat);
                return new D
                {
                    ["category"] = cat,
                    ["styles"] = col.ToObjectIds().Cast<ObjectId>().Select(i => new { i, n = Civ.NameOf(c, i) })
                        .Where(x => rx == null || rx.IsMatch(x.n ?? "")).Select(x => (object)new D { ["name"] = x.n, ["handle"] = AcadUtil.H(x.i) }).ToList()
                };
            });

        private static void WalkStyles(object node, string prefix, D cats, int level)
        {
            foreach (var p in node.GetType().GetProperties(BindingFlags.Public | BindingFlags.Instance))
            {
                if (p.GetIndexParameters().Length > 0 || !(p.PropertyType.Namespace ?? "").StartsWith("Autodesk.Civil")) continue;
                var v = Civ.Try(() => p.GetValue(node));
                if (v is TreeNodeCollectionBase col) cats[prefix + p.Name] = col.Count;
                else if (v != null && level < 2 && p.PropertyType.Name.EndsWith("Root")) WalkStyles(v, prefix + p.Name + ".", cats, level + 1);
            }
        }

        internal static TreeNodeCollectionBase StyleCategory(Ctx c, string path)
        {
            object o = c.Civil.Styles;
            foreach (var part in path.Split('.'))
            {
                var p = o.GetType().GetProperty(part.Trim());
                if (p == null) throw new ArgumentException("No existe la categoría '" + path + "'. Llama a list_styles sin 'category'.");
                o = p.GetValue(o);
            }
            return o as TreeNodeCollectionBase ?? throw new ArgumentException("'" + path + "' no es una lista de estilos.");
        }

        private static ToolDef RebuildObjects() => WriteTool("rebuild_objects", "Reconstruir",
            "Reconstruye superficies y corredores, y actualiza grupos de puntos. Sin 'targets', todos los que estén desactualizados.", new D
            {
                ["targets"] = Schema.StrArr("Superficies, corredores o grupos de puntos")
            }, R(), (c, a) =>
            {
                var targets = Args.List(a, "targets");
                var ids = targets != null
                    ? targets.Select(t => Civ.Find(c, Convert.ToString(t), "corridor", "surface", "point_group")).ToList()
                    : Civ.Ids(c, "point_group").Concat(Civ.Ids(c, "surface")).Concat(Civ.Ids(c, "corridor")).ToList();
                var done = new List<object>();
                foreach (var id in ids)
                {
                    var o = c.Tr.GetObject(id, OpenMode.ForRead);
                    bool pending = targets != null || (o is CivSurface s0 && s0.IsOutOfDate) || (o is Corridor c0 && c0.IsOutOfDate) || (o is PointGroup g0 && g0.IsOutOfDate);
                    if (!pending || (o is CivEntity e && e.IsReferenceObject)) continue;
                    o.UpgradeOpen();
                    if (o is CivSurface s) s.Rebuild();
                    else if (o is Corridor k) k.Rebuild();
                    else if (o is PointGroup g) g.Update();
                    else throw new ArgumentException("'" + Civ.NameOf(o) + "' no se puede reconstruir.");
                    done.Add(Civ.Ref(c, id));
                }
                return new D { ["rebuilt"] = done };
            }, timeoutMs: 600000);
    }
}
