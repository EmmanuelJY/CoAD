// Herramientas de redes de tuberías, líneas características, etiquetas y referencias a datos.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using AcadMcp;
using AcadMcp.Core;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using Autodesk.Civil;
using Autodesk.Civil.DatabaseServices;
using Autodesk.Civil.DatabaseServices.Styles;
using Autodesk.Civil.DataShortcuts;
using D = System.Collections.Generic.Dictionary<string, object>;

namespace Civil3DMcp
{
    internal static partial class ToolCatalog
    {
        // ------------------------------------------------------------------ redes
        private static ToolDef CreatePipeNetwork() => WriteTool("create_pipe_network", "Crear red de tuberías",
            "Crea una red por gravedad o añade piezas a una existente. Primero usa query_pipe_network con parts_list para ver familias y tamaños.\n" +
            "Estructura: {id, x, y, rim, sump, family, size, rotation}. Tubería: {from, to, family, size, start_invert, end_invert}; from/to son " +
            "los 'id' de estructuras de esta llamada o nombres de estructuras de la red. Los invert son cotas de fondo interior.", new D
            {
                ["name"] = Schema.Str("Red (se crea si no existe)"), ["parts_list"] = Schema.Str("Lista de piezas"),
                ["surface"] = Schema.Str("Superficie de referencia"), ["alignment"] = Schema.Str("Alineamiento de referencia"),
                ["structures"] = Schema.Arr(Schema.AnyObj("{id, x, y, rim, sump, family, size, rotation}"), "Estructuras"),
                ["pipes"] = Schema.Arr(Schema.AnyObj("{from, to, family, size, start_invert, end_invert}"), "Tuberías"),
                ["apply_rules"] = Schema.Bool("Aplicar reglas de la lista de piezas (false por defecto)")
            }, R("name"), (c, a) =>
            {
                string name = Civ.Req(a, "name");
                var nid = Civ.Ids(c, "pipe_network").FirstOrDefault(i => Civ.NameOf(c, i) == name);
                bool isNew = nid.IsNull;
                if (isNew) nid = Network.Create(c.Civil, ref name);
                var n = c.Get<Network>(nid, true);
                if (Args.Has(a, "parts_list") || isNew) n.PartsListId = Civ.Style(c, c.Civil.Styles.PartsListSet, Args.Str(a, "parts_list"));
                if (Args.Has(a, "surface")) n.ReferenceSurfaceId = Civ.Find(c, Args.Str(a, "surface"), "surface");
                if (Args.Has(a, "alignment")) n.ReferenceAlignmentId = Civ.Find(c, Args.Str(a, "alignment"), "alignment");
                var pl = c.Get<PartsList>(n.PartsListId);
                bool rules = Args.Bool(a, "apply_rules");
                var byId = new Dictionary<string, ObjectId>(StringComparer.OrdinalIgnoreCase);
                foreach (ObjectId s in n.GetStructureIds()) byId[Civ.NameOf(c, s)] = s;
                var created = new List<object>();
                foreach (D d in Args.List(a, "structures") ?? new List<object>())
                {
                    PartIds(c, pl, DomainType.Structure, d, out var fam, out var size);
                    var p = Args.Point(d) ?? throw new ArgumentException("La estructura necesita x, y.");
                    double rim = Args.Dbl(d, "rim", p[2]);
                    ObjectId id = ObjectId.Null;
                    n.AddStructure(fam, size, new Point3d(p[0], p[1], rim), Args.Dbl(d, "rotation") / AcadUtil.Deg, ref id, rules);
                    var s = c.Get<Structure>(id, true);
                    if (Args.Has(d, "rim")) { s.AutomaticRimSurfaceAdjustment = false; s.RimElevation = rim; }
                    if (Args.Has(d, "sump")) { s.ControlSumpBy = StructureControlSumpType.ByElevation; s.SumpElevation = Args.Dbl(d, "sump"); }
                    if (Args.Has(d, "id")) byId[Args.Str(d, "id")] = id;
                    created.Add(Civ.Ref(c, id));
                }
                foreach (D d in Args.List(a, "pipes") ?? new List<object>())
                {
                    PartIds(c, pl, DomainType.Pipe, d, out var fam, out var size);
                    if (!byId.TryGetValue(Civ.Req(d, "from"), out var s1)) throw new ArgumentException("No existe la estructura '" + d["from"] + "'.");
                    if (!byId.TryGetValue(Civ.Req(d, "to"), out var s2)) throw new ArgumentException("No existe la estructura '" + d["to"] + "'.");
                    var p1 = c.Get<Structure>(s1).Location; var p2 = c.Get<Structure>(s2).Location;
                    double z1 = Args.Dbl(d, "start_invert", c.Get<Structure>(s1).SumpElevation), z2 = Args.Dbl(d, "end_invert", c.Get<Structure>(s2).SumpElevation);
                    ObjectId id = ObjectId.Null;
                    n.AddLinePipe(fam, size, new LineSegment3d(new Point3d(p1.X, p1.Y, z1), new Point3d(p2.X, p2.Y, z2)), ref id, rules);
                    var pipe = c.Get<Pipe>(id, true);
                    pipe.ConnectToStructure(ConnectorPositionType.Start, s1, true);
                    pipe.ConnectToStructure(ConnectorPositionType.End, s2, true);
                    if (!rules)
                    {
                        // La API trabaja con la cota del eje; los datos vienen como cota de fondo interior.
                        double h = pipe.InnerHeight > 0 ? pipe.InnerHeight / 2 : pipe.InnerDiameterOrWidth / 2;
                        pipe.StartPoint = new Point3d(pipe.StartPoint.X, pipe.StartPoint.Y, z1 + h);
                        pipe.EndPoint = new Point3d(pipe.EndPoint.X, pipe.EndPoint.Y, z2 + h);
                    }
                    created.Add(Civ.Ref(c, id));
                }
                return new D { ["network"] = Civ.Ref(c, nid), ["new_network"] = isNew, ["parts_list"] = pl.Name, ["created"] = created };
            });

        private static void PartIds(Ctx c, PartsList pl, DomainType domain, D d, out ObjectId fam, out ObjectId size)
        {
            var fams = pl.GetPartFamilyIdsByDomain(domain).Cast<ObjectId>().ToList();
            if (fams.Count == 0) throw new ArgumentException("La lista de piezas '" + pl.Name + "' no tiene familias de " + domain + ".");
            fam = Pick(c, fams, Args.Str(d, "family"), "familia");
            var f = c.Get<PartFamily>(fam);
            size = Pick(c, Enumerable.Range(0, f.PartSizeCount).Select(i => f[i]).ToList(), Args.Str(d, "size"), "tamaño");
        }

        private static ObjectId Pick(Ctx c, List<ObjectId> ids, string name, string what)
        {
            if (string.IsNullOrEmpty(name))
            {
                // Las listas suelen empezar por la estructura nula: no se elige sola si hay otra.
                var real = ids.Where(i => (Civ.NameOf(c, i) ?? "").IndexOf("Null", StringComparison.OrdinalIgnoreCase) < 0).ToList();
                return real.Count > 0 ? real[0] : ids[0];
            }
            foreach (var i in ids) if (string.Equals(Civ.NameOf(c, i), name, StringComparison.OrdinalIgnoreCase)) return i;
            throw new ArgumentException("No existe la " + what + " '" + name + "'. Hay: " + string.Join(" | ", ids.Take(40).Select(i => Civ.NameOf(c, i))));
        }

        private static ToolDef QueryPipeNetwork() => ReadTool("query_pipe_network", "Consultar red de tuberías",
            "Tuberías y estructuras de una red por gravedad, o piezas de una red a presión. Con 'parts_list' lista familias y tamaños.", new D
            {
                ["network"] = Schema.Str("Red"), ["parts_list"] = Schema.Str("Lista de piezas (\"*\" = nombres de todas)"), ["limit"] = Schema.Int("Máximo de piezas por tipo (300)")
            }, R(), (c, a) =>
            {
                if (Args.Has(a, "parts_list"))
                {
                    var set = c.Civil.Styles.PartsListSet;
                    if (Args.Str(a, "parts_list") == "*") return new D { ["parts_lists"] = set.ToObjectIds().Cast<ObjectId>().Select(i => Civ.NameOf(c, i)).ToList() };
                    var pl = c.Get<PartsList>(Civ.Style(c, set, Args.Str(a, "parts_list")));
                    Func<DomainType, object> fams = dom => pl.GetPartFamilyIdsByDomain(dom).Cast<ObjectId>().Select(i =>
                    {
                        var f = c.Get<PartFamily>(i);
                        return (object)new D { ["family"] = f.Name, ["sizes"] = Enumerable.Range(0, f.PartSizeCount).Select(j => Civ.NameOf(c, f[j])).ToList() };
                    }).ToList();
                    return new D { ["parts_list"] = pl.Name, ["pipes"] = fams(DomainType.Pipe), ["structures"] = fams(DomainType.Structure) };
                }
                int limit = Args.Int(a, "limit", 300);
                var id = Civ.Find(c, Civ.Req(a, "network"), "pipe_network", "pressure_network");
                var d = Civ.Ref(c, id);
                if (c.Tr.GetObject(id, OpenMode.ForRead) is PressurePipeNetwork pn)
                {
                    d["pressure"] = true;
                    d["pipes"] = Parts(c, pn.GetPipeIds(), limit); d["fittings"] = Parts(c, pn.GetFittingIds(), limit); d["appurtenances"] = Parts(c, pn.GetAppurtenanceIds(), limit);
                    return d;
                }
                var n = c.Get<Network>(id);
                d["parts_list"] = Civ.Try(() => n.PartsListName); d["surface"] = Civ.Try(() => n.ReferenceSurfaceName); d["alignment"] = Civ.Try(() => n.ReferenceAlignmentName);
                var ps = n.GetPipeIds(); var ss = n.GetStructureIds();
                d["pipe_count"] = ps.Count; d["structure_count"] = ss.Count;
                d["total_length_2d"] = ps.Cast<ObjectId>().Sum(i => c.Get<Pipe>(i).Length2DCenterToCenter);
                d["pipes"] = ps.Cast<ObjectId>().Take(limit).Select(i =>
                {
                    var p = c.Get<Pipe>(i);
                    double h = p.InnerHeight > 0 ? p.InnerHeight / 2 : p.InnerDiameterOrWidth / 2;
                    return (object)new D
                    {
                        ["name"] = p.Name, ["handle"] = AcadUtil.H(i), ["size"] = p.PartSizeName, ["inner_diameter"] = p.InnerDiameterOrWidth,
                        ["from"] = p.StartStructureId.IsNull ? null : Civ.NameOf(c, p.StartStructureId), ["to"] = p.EndStructureId.IsNull ? null : Civ.NameOf(c, p.EndStructureId),
                        ["length_2d"] = p.Length2DCenterToCenter, ["slope"] = p.Slope, ["start"] = AcadUtil.P(p.StartPoint), ["end"] = AcadUtil.P(p.EndPoint),
                        ["start_invert"] = p.StartPoint.Z - h, ["end_invert"] = p.EndPoint.Z - h,
                        ["min_cover"] = Civ.Try(() => p.MinimumCover), ["max_cover"] = Civ.Try(() => p.MaximumCover)
                    };
                }).ToList();
                d["structures"] = ss.Cast<ObjectId>().Take(limit).Select(i =>
                {
                    var s = c.Get<Structure>(i);
                    return (object)new D
                    {
                        ["name"] = s.Name, ["handle"] = AcadUtil.H(i), ["size"] = s.PartSizeName, ["x"] = s.Location.X, ["y"] = s.Location.Y,
                        ["rim"] = s.RimElevation, ["sump"] = s.SumpElevation, ["depth"] = s.RimToSumpHeight, ["pipes"] = Civ.Try(() => s.GetConnectedPipeNames())
                    };
                }).ToList();
                return d;
            });

        private static List<object> Parts(Ctx c, ObjectIdCollection ids, int limit) =>
            ids.Cast<ObjectId>().Take(limit).Select(i =>
            {
                var d = Civ.Ref(c, i);
                d["properties"] = Civ.Properties(c, c.Tr.GetObject(i, OpenMode.ForRead), 1,
                    new HashSet<string> { "PartDescription", "PartSizeName", "NominalDiameter", "InnerDiameter", "OuterDiameter", "Length2D", "Length3D", "Slope", "StartPoint", "EndPoint", "Location", "Position", "MinimumCover", "MaximumCover" });
                return (object)d;
            }).ToList();

        // ------------------------------------------------------------------ líneas características
        private static ToolDef CreateFeatureLine() => WriteTool("create_feature_line", "Crear línea característica",
            "Crea una línea característica desde una entidad (línea, polilínea, 3D) o desde puntos con cota, con cotas de una superficie si se pide.", new D
            {
                ["name"] = Schema.Str("Nombre"), ["entity"] = Schema.Str("Handle de la entidad de origen (se conserva)"),
                ["points"] = PointList("Puntos [[x, y, z], ...]"), ["closed"] = Schema.Bool("Cerrar (con 'points')"),
                ["site"] = Schema.Str("Sitio (sin sitio por defecto)"), ["surface"] = Schema.Str("Tomar cotas de esta superficie"),
                ["intermediate"] = Schema.Bool("Insertar quiebres intermedios de la superficie"),
                ["style"] = Schema.Str("Estilo"), ["layer"] = Schema.Str("Capa")
            }, R("name"), (c, a) =>
            {
                ObjectId src;
                Polyline3d temp = null;
                if (Args.Has(a, "entity")) src = AcadUtil.IdFromHandle(c.Db, Args.Str(a, "entity"));
                else
                {
                    temp = new Polyline3d(Poly3dType.SimplePoly, Civ.P3(Civ.Points(a, "points")), Args.Bool(a, "closed"));
                    var ms = (BlockTableRecord)c.Tr.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(c.Db), OpenMode.ForWrite);
                    src = ms.AppendEntity(temp);
                    c.Tr.AddNewlyCreatedDBObject(temp, true);
                }
                var site = Civ.SiteId(c, Args.Str(a, "site"));
                var id = site.IsNull ? FeatureLine.Create(Civ.Req(a, "name"), src) : FeatureLine.Create(Civ.Req(a, "name"), src, site);
                if (temp != null && !temp.IsErased) temp.Erase();
                var f = c.Get<FeatureLine>(id, true);
                if (Args.Has(a, "surface")) f.AssignElevationsFromSurface(Civ.Find(c, Args.Str(a, "surface"), "surface"), Args.Bool(a, "intermediate"));
                if (Args.Has(a, "style")) f.StyleId = Civ.Style(c, c.Civil.Styles.FeatureLineStyles, Args.Str(a, "style"));
                if (Args.Has(a, "layer")) f.LayerId = AcadUtil.EnsureLayer(c.Db, c.Tr, Args.Str(a, "layer"));
                return FeatureLineSummary(c, f);
            });

        private static D FeatureLineSummary(Ctx c, FeatureLine f)
        {
            var d = Civ.Ref(c, f.ObjectId);
            d["length_2d"] = f.Length2D; d["length_3d"] = f.Length3D; d["min_elevation"] = f.MinElevation; d["max_elevation"] = f.MaxElevation;
            d["min_grade"] = f.MinGrade; d["max_grade"] = f.MaxGrade;
            d["points"] = f.GetPoints(FeatureLinePointType.AllPoints).Cast<Point3d>().Take(1000).Select(AcadUtil.P).ToList();
            return d;
        }

        private static ToolDef EditFeatureLine() => WriteTool("edit_feature_line", "Consultar o editar línea característica",
            "Sin cambios devuelve puntos, cotas y pendientes. Permite asignar cotas por índice, por superficie, insertar o quitar puntos de cota y PI.", new D
            {
                ["feature_line"] = Schema.Str("Línea característica (nombre o handle)"),
                ["elevations"] = Schema.Arr(Schema.AnyObj("{index, elevation}"), "Cotas por índice de punto"),
                ["surface"] = Schema.Str("Tomar cotas de esta superficie"), ["intermediate"] = Schema.Bool("Insertar quiebres de la superficie"),
                ["insert_elevation_points"] = PointList("Puntos de cota nuevos [[x, y, z]]"), ["insert_pis"] = PointList("PI nuevos [[x, y, z]]"),
                ["delete_pis"] = PointList("PI a quitar [[x, y, z]]"), ["raise"] = Schema.Num("Subir o bajar toda la línea")
            }, R("feature_line"), (c, a) =>
            {
                bool write = a.Keys.Any(k => k != "feature_line");
                var f = Civ.Find<FeatureLine>(c, Civ.Req(a, "feature_line"), "feature_line", write);
                if (Args.Has(a, "insert_pis")) foreach (var p in Civ.Points(a, "insert_pis")) f.InsertPIPoint(AcadUtil.ToP3(p));
                if (Args.Has(a, "delete_pis")) foreach (var p in Civ.Points(a, "delete_pis")) f.DeletePIPoint(AcadUtil.ToP3(p));
                if (Args.Has(a, "insert_elevation_points")) foreach (var p in Civ.Points(a, "insert_elevation_points")) f.InsertElevationPoint(AcadUtil.ToP3(p));
                if (Args.Has(a, "surface")) f.AssignElevationsFromSurface(Civ.Find(c, Args.Str(a, "surface"), "surface"), Args.Bool(a, "intermediate"));
                foreach (D d in Args.List(a, "elevations") ?? new List<object>()) f.SetPointElevation(Args.Int(d, "index"), Args.Dbl(d, "elevation"));
                if (Args.Has(a, "raise"))
                {
                    var pts = f.GetPoints(FeatureLinePointType.AllPoints);
                    for (int i = 0; i < pts.Count; i++) f.SetPointElevation(i, pts[i].Z + Args.Dbl(a, "raise"));
                }
                return FeatureLineSummary(c, f);
            });

        // ------------------------------------------------------------------ etiquetas
        private static ToolDef CreateLabels() => WriteTool("create_labels", "Crear etiquetas",
            "Crea etiquetas de Civil 3D. type:\n- surface_elevation: target superficie, points\n- surface_slope: target superficie, points\n" +
            "- surface_contours: target superficie, line [[x,y],[x,y]], interval opcional\n- station_offset: target alineamiento, points\n" +
            "- segment: target entidad o línea, ratio 0-1\n- profile_station_elevation: target vista de perfil, values [[progresiva, cota]]", new D
            {
                ["type"] = Schema.Str("Tipo", "surface_elevation", "surface_slope", "surface_contours", "station_offset", "segment", "profile_station_elevation"),
                ["target"] = Schema.Str("Objeto etiquetado"), ["points"] = PointList("Puntos [[x, y], ...]"), ["line"] = PointList("Línea de curvas de nivel"),
                ["interval"] = Schema.Num("Intervalo entre etiquetas de curvas"), ["ratio"] = Schema.Num("Posición en el segmento (0.5)"),
                ["values"] = PointList("[[progresiva, cota], ...]"), ["label_style"] = Schema.Str("Estilo de etiqueta"), ["marker_style"] = Schema.Str("Estilo de marca")
            }, R("type", "target"), (c, a) =>
            {
                var ls = c.Civil.Styles.LabelStyles;
                var marker = Civ.Style(c, c.Civil.Styles.MarkerStyles, Args.Str(a, "marker_style"));
                string t = Civ.Req(a, "type"), target = Civ.Req(a, "target"), style = Args.Str(a, "label_style");
                var made = new List<ObjectId>();
                switch (t)
                {
                    case "surface_elevation":
                        {
                            var s = Civ.Find(c, target, "surface");
                            var st = Civ.Style(c, ls.SurfaceLabelStyles.SpotElevationLabelStyles, style);
                            foreach (var p in Civ.Points(a, "points")) made.Add(SurfaceElevationLabel.Create(s, AcadUtil.ToP2(p), st, marker));
                            break;
                        }
                    case "surface_slope":
                        {
                            var s = Civ.Find(c, target, "surface");
                            var st = Civ.Style(c, ls.SurfaceLabelStyles.SlopeLabelStyles, style);
                            foreach (var p in Civ.Points(a, "points")) made.Add(SurfaceSlopeLabel.Create(s, AcadUtil.ToP2(p), st));
                            break;
                        }
                    case "surface_contours":
                        {
                            var s = Civ.Find(c, target, "surface");
                            var l = Civ.Points(a, "line");
                            if (Args.Has(a, "interval") && l.Count == 2)
                            {
                                int before = SurfaceContourLabelGroup.GetAvailableLabelGroupIds(s).Count;
                                SurfaceContourLabelGroup.CreateMultipleAtInterval(s, AcadUtil.ToP2(l[0]), AcadUtil.ToP2(l[1]), Args.Dbl(a, "interval"));
                                made.AddRange(SurfaceContourLabelGroup.GetAvailableLabelGroupIds(s).Cast<ObjectId>().Skip(before));
                            }
                            else made.Add(SurfaceContourLabelGroup.Create(s, Civ.P2(l)));
                            break;
                        }
                    case "station_offset":
                        {
                            var al = Civ.Find(c, target, "alignment");
                            var st = Civ.Style(c, ls.AlignmentLabelStyles.StationOffsetLabelStyles, style);
                            foreach (var p in Civ.Points(a, "points")) made.Add(StationOffsetLabel.Create(al, st, marker, AcadUtil.ToP2(p)));
                            break;
                        }
                    case "segment":
                        {
                            double ratio = Args.Dbl(a, "ratio", 0.5);
                            made.Add(GeneralSegmentLabel.Create(Civ.Find(c, target), ratio, Civ.Style(c, ls.GeneralLineLabelStyles, style), Civ.Style(c, ls.GeneralCurveLabelStyles, null)));
                            break;
                        }
                    case "profile_station_elevation":
                        {
                            var v = Civ.Find(c, target, "profile_view");
                            var st = Civ.Style(c, ls.ProfileViewLabelStyles.StationElevationLabelStyles, style);
                            foreach (var p in Civ.Points(a, "values")) made.Add(StationElevationLabel.Create(v, st, marker, p[0], p[1]));
                            break;
                        }
                    default: throw new ArgumentException("Tipo de etiqueta desconocido: " + t);
                }
                return new D { ["count"] = made.Count, ["handles"] = made.Select(AcadUtil.H).ToList() };
            });

        // ------------------------------------------------------------------ accesos directos a datos
        private static ToolDef DataShortcutsTool() => WriteTool("data_shortcuts", "Accesos directos a datos",
            "Consulta la carpeta de trabajo y el proyecto de accesos directos (action=info), lista los publicados (list) o crea en este dibujo " +
            "la referencia a un objeto de otro DWG (reference).", new D
            {
                ["action"] = Schema.Str("Acción", "info", "list", "reference"),
                ["source_file"] = Schema.Str("DWG de origen"), ["name"] = Schema.Str("Nombre del objeto"),
                ["type"] = Schema.Str("Tipo", "Alignment", "Surface", "Profile", "Corridor", "PipeNetwork", "PressurePipeNetwork", "SampleLineGroup", "ViewFrameGroup")
            }, R("action"), (c, a) =>
            {
                switch (Civ.Req(a, "action"))
                {
                    case "info":
                        return new D
                        {
                            ["working_folder"] = Civ.Try(() => DataShortcuts.GetWorkingFolder()), ["project"] = Civ.Try(() => DataShortcuts.GetCurrentProjectFolder()),
                            ["other_projects"] = Civ.Try(() => DataShortcuts.GetOtherProjectFolders().ToList()),
                            ["drawing_project_id"] = Civ.Try(() => DataShortcuts.GetAssociateShortcutProjectIdFromDrawing(c.Db))
                        };
                    case "list":
                        {
                            bool ok = false;
                            using (var m = DataShortcuts.CreateDataShortcutManager(ref ok))
                            {
                                if (!ok) throw new InvalidOperationException("No hay un proyecto de accesos directos activo.");
                                var l = new List<object>();
                                for (int i = 0; i < m.GetPublishedItemsCount(); i++) l.Add(Civ.Properties(c, m.GetPublishedItemAt(i), 1));
                                return new D { ["published"] = l };
                            }
                        }
                    case "reference":
                        {
                            string f = Civ.Req(a, "source_file");
                            if (!File.Exists(f)) throw new ArgumentException("No existe el archivo " + f);
                            if (!Enum.TryParse(Civ.Req(a, "type"), true, out DataShortcutEntityType t)) throw new ArgumentException("Tipo desconocido.");
                            var ids = DataShortcuts.CreateReference(c.Db, f, Civ.Req(a, "name"), t);
                            return new D { ["created"] = ids.Cast<ObjectId>().Select(i => (object)Civ.Ref(c, i)).ToList() };
                        }
                    default: throw new ArgumentException("Acción desconocida.");
                }
            });
    }
}
