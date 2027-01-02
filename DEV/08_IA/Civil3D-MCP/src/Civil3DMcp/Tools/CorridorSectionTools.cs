// Herramientas de ensamblajes, corredores, líneas de muestreo, secciones y volúmenes.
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
using Autodesk.Civil.Runtime;
using Section = Autodesk.Civil.DatabaseServices.Section;
using D = System.Collections.Generic.Dictionary<string, object>;

namespace Civil3DMcp
{
    internal static partial class ToolCatalog
    {
        // ------------------------------------------------------------------ ensamblajes
        private static ToolDef CreateAssembly() => WriteTool("create_assembly", "Crear ensamblaje",
            "Crea un ensamblaje con subensamblajes, o lo importa de otro DWG ('source_file' + 'source_assembly').\n" +
            "Subensamblaje: {class, side: Left|Right, parameters: {Nombre: valor}, name, attach_to: índice de la lista, attach_point: índice de punto}. " +
            "'class' es la clase .NET del catálogo, p. ej. \"Subassembly.LaneSuperelevationAOR\", \"Subassembly.BasicLane\", \"Subassembly.BasicShoulder\", " +
            "\"Subassembly.BasicSideSlopeCutDitch\"; o 'pkt' con la ruta de un .pkt de Subassembly Composer. Sin attach_to va al eje. " +
            "La respuesta da los puntos y parámetros de cada subensamblaje.", new D
            {
                ["name"] = Schema.Str("Nombre"), ["position"] = Schema.Point("Punto de inserción"),
                ["type"] = Schema.Str("Tipo", "UndividedCrownedRoad", "UndividedPlanarRoad", "DividedCrownedRoad", "DividedPlanarRoad", "Other", "Railway"),
                ["subassemblies"] = Schema.Arr(Schema.AnyObj("{class, side, parameters, name, attach_to, attach_point}"), "Subensamblajes en orden"),
                ["source_file"] = Schema.Str("DWG de origen"), ["source_assembly"] = Schema.Str("Nombre en el DWG de origen")
            }, R("name", "position"), (c, a) =>
            {
                string name = Civ.Req(a, "name");
                var pos = AcadUtil.ReqPoint(a, "position");
                ObjectId id;
                if (Args.Has(a, "source_file"))
                {
                    string f = Args.Str(a, "source_file");
                    if (!File.Exists(f)) throw new ArgumentException("No existe el archivo " + f);
                    using (var src = new Database(false, true))
                    {
                        src.ReadDwgFile(f, FileOpenMode.OpenForReadAndAllShare, true, null);
                        id = c.Civil.AssemblyCollection.ImportAssembly(name, src, Civ.Req(a, "source_assembly"), pos);
                    }
                }
                else
                {
                    if (!Enum.TryParse(Args.Str(a, "type", "UndividedCrownedRoad"), true, out AssemblyType type)) throw new ArgumentException("Tipo de ensamblaje desconocido.");
                    id = c.Civil.AssemblyCollection.Add(name, type, pos);
                }
                var asm = c.Get<Assembly>(id, true);
                var subs = new List<ObjectId>();
                foreach (var o in Args.List(a, "subassemblies") ?? new List<object>())
                {
                    var d = o as D ?? throw new ArgumentException("Cada subensamblaje es un objeto.");
                    int i = subs.Count;
                    string sname = Args.Str(d, "name", name + "-" + (i + 1));
                    try
                    {
                        var sid = Args.Has(d, "pkt")
                            ? c.Civil.SubassemblyCollection.ImportSACSubassembly(sname, Args.Str(d, "pkt"), pos)
                            : c.Civil.SubassemblyCollection.ImportStockSubassembly(sname, Civ.Req(d, "class"), pos);
                        var s = c.Get<Subassembly>(sid, true);
                        if (Args.Has(d, "side") && s.HasSide) s.Side = Args.Str(d, "side").StartsWith("L", StringComparison.OrdinalIgnoreCase) ? SubassemblySideType.Left : SubassemblySideType.Right;
                        foreach (var kv in Args.Dict(d, "parameters") ?? new D()) SetParam(s, kv.Key, kv.Value);
                        if (Args.Has(d, "attach_to"))
                        {
                            int k = Args.Int(d, "attach_to");
                            if (k < 0 || k >= i) throw new ArgumentException("attach_to debe apuntar a un subensamblaje anterior de la lista.");
                            var host = c.Get<Subassembly>(subs[k]);
                            asm.AddSubassembly(sid, host.Points[Args.Int(d, "attach_point", host.Points.Count - 1)]);
                        }
                        else asm.AddSubassembly(sid);
                        subs.Add(sid);
                    }
                    catch (Exception ex) { throw new InvalidOperationException("subassemblies[" + i + "]: " + ex.Message + ". No se creó nada.", ex); }
                }
                return AssemblySummary(c, asm);
            });

        private static void SetParam(Subassembly s, string key, object v)
        {
            foreach (ParamDouble p in s.ParamsDouble) if (Same(p.Key, p.DisplayName, key)) { p.Value = Args.ToDouble(v, 0); return; }
            foreach (ParamLong p in s.ParamsLong) if (Same(p.Key, p.DisplayName, key)) { p.Value = (int)Args.ToDouble(v, 0); return; }
            foreach (ParamBool p in s.ParamsBool) if (Same(p.Key, p.DisplayName, key)) { p.Value = v is bool b ? b : Args.ToDouble(v, 0) != 0; return; }
            foreach (ParamString p in s.ParamsString) if (Same(p.Key, p.DisplayName, key)) { p.Value = Convert.ToString(v); return; }
            throw new ArgumentException("El subensamblaje no tiene el parámetro '" + key + "'. Tiene: " + string.Join(", ", Params(s).Keys));
        }

        private static bool Same(string key, string display, string wanted) =>
            string.Equals(key, wanted, StringComparison.OrdinalIgnoreCase) || string.Equals(display, wanted, StringComparison.OrdinalIgnoreCase);

        private static D Params(Subassembly s)
        {
            var d = new D();
            foreach (ParamDouble p in s.ParamsDouble) d[p.Key] = p.Value;
            foreach (ParamLong p in s.ParamsLong) d[p.Key] = p.Value;
            foreach (ParamBool p in s.ParamsBool) d[p.Key] = p.Value;
            foreach (ParamString p in s.ParamsString) d[p.Key] = p.Value;
            return d;
        }

        private static D AssemblySummary(Ctx c, Assembly asm)
        {
            var d = Civ.Ref(c, asm.ObjectId);
            d["groups"] = asm.Groups.Select(g => (object)new D
            {
                ["name"] = g.Name,
                ["subassemblies"] = g.GetSubassemblyIds().Cast<ObjectId>().Select(i =>
                {
                    var s = c.Get<Subassembly>(i);
                    var r = Civ.Ref(c, i);
                    if (s.HasSide) r["side"] = Civ.Try(() => s.Side.ToString());
                    r["parameters"] = Civ.Try(() => Params(s));
                    r["points"] = Civ.Try(() => s.Points.Select(p => (object)new D { ["index"] = p.Index, ["offset"] = p.Offset, ["elevation"] = p.Elevation, ["codes"] = string.Join(",", p.Codes.Cast<string>()) }).ToList());
                    return (object)r;
                }).ToList()
            }).ToList();
            return d;
        }

        // ------------------------------------------------------------------ corredores
        private static ToolDef CreateCorridor() => ThenRebuild(CreateCorridorStep(), "name");

        private static ToolDef CreateCorridorStep() => WriteTool("create_corridor", "Crear corredor",
            "Crea un corredor con una línea base (alineamiento + rasante) y una región con su ensamblaje, asigna objetivos y lo construye.", new D
            {
                ["name"] = Schema.Str("Nombre"), ["alignment"] = Schema.Str("Alineamiento"), ["profile"] = Schema.Str("Rasante"),
                ["assembly"] = Schema.Str("Ensamblaje"), ["start_station"] = StationArg("Inicio de la región."), ["end_station"] = StationArg("Fin de la región."),
                ["frequency"] = Schema.Num("Intervalo de aplicación en rectas, curvas y espirales"),
                ["target_surface"] = Schema.Str("Superficie objetivo para todos los subensamblajes que pidan superficie"),
                ["surfaces"] = Schema.Arr(Schema.AnyObj("{name, link_codes, feature_codes, boundary}"), "Superficies de corredor, como en edit_corridor")
            }, R("name", "alignment", "profile", "assembly"), (c, a) =>
            {
                string name = Civ.Req(a, "name");
                var al = Civ.Find(c, Civ.Req(a, "alignment"), "alignment");
                var id = c.Civil.CorridorCollection.Add(name, "BL-1", al, ProfileOf(c, al, Civ.Req(a, "profile")), "RG-1", Civ.Find(c, Civ.Req(a, "assembly"), "assembly"));
                var k = c.Get<Corridor>(id, true);
                SetupRegion(k.Baselines[0].BaselineRegions[0], a);
                if (Args.Has(a, "target_surface")) SetTargets(c, k, new List<object> { new D { ["type"] = "Surface", ["objects"] = new List<object> { Args.Str(a, "target_surface") } } });
                k.Rebuild();
                AddCorridorSurfaces(c, k, Args.List(a, "surfaces"));
                return CorridorSummary(c, k);
            }, timeoutMs: 600000);

        /// <summary>
        /// Las superficies de un corredor creadas en una transacción quedan vacías hasta reconstruir en otra posterior:
        /// tras el paso principal se reconstruyen el corredor y sus superficies.
        /// </summary>
        private static ToolDef ThenRebuild(ToolDef t, string nameArg)
        {
            var step = t.Handler;
            t.Handler = a =>
            {
                var first = step(a);
                if (!Args.Bool(a, "rebuild", true)) return first;
                try
                {
                    return Civ.Run(c =>
                    {
                        var k = Civ.Find<Corridor>(c, Args.Str(a, nameArg), "corridor", true);
                        k.Rebuild();
                        foreach (var cs in k.CorridorSurfaces)
                            if (!cs.SurfaceId.IsNull) c.Get<TinSurface>(cs.SurfaceId, true).Rebuild();
                        return CorridorSummary(c, k);
                    }, 600000, write: true);
                }
                catch (Exception ex) { throw new InvalidOperationException("Los cambios del corredor se guardaron, pero falló su reconstrucción: " + ex.Message, ex); }
            };
            return t;
        }

        private static ObjectId ProfileOf(Ctx c, ObjectId alignment, string name)
        {
            foreach (ObjectId p in c.Get<Alignment>(alignment).GetProfileIds())
                if (string.Equals(Civ.NameOf(c, p), name, StringComparison.OrdinalIgnoreCase)) return p;
            return Civ.Find(c, name, "profile");
        }

        private static void SetupRegion(BaselineRegion r, D a)
        {
            if (Args.Has(a, "start_station")) r.StartStation = Civ.Station(a, "start_station", 0);
            if (Args.Has(a, "end_station")) r.EndStation = Civ.Station(a, "end_station", 0);
            if (Args.Has(a, "frequency"))
            {
                double f = Args.Dbl(a, "frequency");
                if (f <= 0) throw new ArgumentException("El intervalo debe ser mayor que 0.");
                var s = r.AppliedAssemblySetting;
                s.FrequencyAlongTangents = f; s.CorridorAlongCurvesOption = CorridorAlongCurveOption.CurveAtIncrement;
                s.FrequencyAlongCurves = f; s.FrequencyAlongSpirals = f; s.FrequencyAlongProfileCurves = f;
            }
        }

        private static int SetTargets(Ctx c, Corridor k, List<object> specs)
        {
            var targets = k.GetTargets();
            int n = 0;
            foreach (var o in specs)
            {
                var d = (D)o;
                var ids = new ObjectIdCollection();
                foreach (var t in Args.List(d, "objects") ?? throw new ArgumentException("Falta 'objects' en el objetivo.")) ids.Add(Civ.Find(c, Convert.ToString(t)));
                int before = n;
                foreach (SubassemblyTargetInfo t in targets)
                {
                    if (Args.Has(d, "type") && !string.Equals(t.TargetType.ToString(), Args.Str(d, "type"), StringComparison.OrdinalIgnoreCase)) continue;
                    if (Args.Has(d, "subassembly") && !string.Equals(t.SubassemblyName, Args.Str(d, "subassembly"), StringComparison.OrdinalIgnoreCase)) continue;
                    if (Args.Has(d, "target") && !Same(t.LogicalName, t.DisplayName, Args.Str(d, "target"))) continue;
                    t.TargetIds = ids;
                    n++;
                }
                if (n == before && !Args.Has(d, "optional"))
                    throw new ArgumentException("Ningún objetivo coincide. Hay: " + string.Join("; ", targets.Select(t => t.SubassemblyName + " / " + t.LogicalName + " (" + t.TargetType + ")").Distinct()));
            }
            k.SetTargets(targets);
            return n;
        }

        private static void AddCorridorSurfaces(Ctx c, Corridor k, List<object> specs)
        {
            if (specs == null) return;
            foreach (var o in specs)
            {
                var d = (D)o;
                string name = Civ.Req(d, "name");
                var s = k.CorridorSurfaces.Add(name, Civ.Style(c, c.Civil.Styles.SurfaceStyles, Args.Str(d, "style")));
                var links = Args.StrList(d, "link_codes");
                var feats = Args.StrList(d, "feature_codes");
                if (links == null && feats == null) throw new ArgumentException("La superficie '" + name + "' necesita link_codes o feature_codes.");
                foreach (var l in links ?? new List<string>()) s.AddLinkCode(l, true);
                foreach (var f in feats ?? new List<string>()) s.AddFeatureLineCode(f);
                if (Args.Str(d, "boundary", "extents") == "extents") s.Boundaries.AddCorridorExtentsBoundary(name + "-LIM");
            }
            k.Rebuild();
        }

        private static ToolDef EditCorridor() => ThenRebuild(EditCorridorStep(), "corridor");

        private static ToolDef EditCorridorStep() => WriteTool("edit_corridor", "Editar corredor",
            "Añade líneas base, regiones, objetivos o superficies a un corredor, cambia regiones y lo reconstruye.\n" +
            "surface: link_codes (p. ej. Top, Datum), feature_codes, boundary extents|none.", new D
            {
                ["corridor"] = Schema.Str("Corredor"),
                ["add_baselines"] = Schema.Arr(Schema.AnyObj("{name, alignment, profile} o {name, feature_line}"), "Líneas base"),
                ["add_regions"] = Schema.Arr(Schema.AnyObj("{baseline, name, assembly, start_station, end_station, frequency}"), "Regiones"),
                ["set_regions"] = Schema.Arr(Schema.AnyObj("{baseline, region, assembly, start_station, end_station, frequency}"), "Cambios en regiones"),
                ["targets"] = Schema.Arr(Schema.AnyObj("{type: Surface|Offset|Elevation..., subassembly, target, objects: [nombres]}"), "Objetivos"),
                ["add_surfaces"] = Schema.Arr(Schema.AnyObj("{name, style, link_codes, feature_codes, boundary}"), "Superficies de corredor"),
                ["rebuild"] = Schema.Bool("Reconstruir (true por defecto)")
            }, R("corridor"), (c, a) =>
            {
                var k = Civ.Find<Corridor>(c, Civ.Req(a, "corridor"), "corridor", true);
                foreach (D d in Args.List(a, "add_baselines") ?? new List<object>())
                {
                    if (Args.Has(d, "feature_line")) k.Baselines.Add(Civ.Req(d, "name"), Civ.Find(c, Args.Str(d, "feature_line"), "feature_line"));
                    else
                    {
                        var al = Civ.Find(c, Civ.Req(d, "alignment"), "alignment");
                        k.Baselines.Add(Civ.Req(d, "name"), al, ProfileOf(c, al, Civ.Req(d, "profile")));
                    }
                }
                foreach (D d in Args.List(a, "add_regions") ?? new List<object>())
                {
                    var b = BaselineOf(k, Args.Str(d, "baseline"));
                    var asm = Civ.Find(c, Civ.Req(d, "assembly"), "assembly");
                    var r = Args.Has(d, "start_station") && Args.Has(d, "end_station")
                        ? b.BaselineRegions.Add(Civ.Req(d, "name"), asm, Civ.Station(d, "start_station", 0), Civ.Station(d, "end_station", 0))
                        : b.BaselineRegions.Add(Civ.Req(d, "name"), asm);
                    if (Args.Has(d, "frequency")) SetupRegion(r, new D { ["frequency"] = d["frequency"] });
                }
                foreach (D d in Args.List(a, "set_regions") ?? new List<object>())
                {
                    var b = BaselineOf(k, Args.Str(d, "baseline"));
                    string rn = Civ.Req(d, "region");
                    var r = b.BaselineRegions.FirstOrDefault(x => string.Equals(x.Name, rn, StringComparison.OrdinalIgnoreCase)) ?? throw new ArgumentException("No existe la región '" + rn + "'.");
                    if (Args.Has(d, "assembly")) r.AssemblyId = Civ.Find(c, Args.Str(d, "assembly"), "assembly");
                    SetupRegion(r, d);
                }
                if (Args.Has(a, "targets")) SetTargets(c, k, Args.List(a, "targets"));
                if (Args.Bool(a, "rebuild", true)) k.Rebuild();
                AddCorridorSurfaces(c, k, Args.List(a, "add_surfaces"));
                return CorridorSummary(c, k);
            }, timeoutMs: 600000);

        private static Baseline BaselineOf(Corridor k, string name)
        {
            if (string.IsNullOrEmpty(name)) return k.Baselines.Count > 0 ? k.Baselines[0] : throw new ArgumentException("El corredor no tiene líneas base.");
            return k.Baselines.FirstOrDefault(b => string.Equals(b.Name, name, StringComparison.OrdinalIgnoreCase))
                ?? throw new ArgumentException("No existe la línea base '" + name + "'. Hay: " + string.Join(", ", k.Baselines.Select(b => b.Name)));
        }

        private static D CorridorSummary(Ctx c, Corridor k)
        {
            var d = Civ.Ref(c, k.ObjectId);
            d["out_of_date"] = k.IsOutOfDate;
            d["baselines"] = k.Baselines.Select(b => (object)new D
            {
                ["name"] = b.Name, ["alignment"] = Civ.Try(() => Civ.NameOf(c, b.AlignmentId)), ["profile"] = Civ.Try(() => Civ.NameOf(c, b.ProfileId)),
                ["regions"] = b.BaselineRegions.Select(r => (object)new D
                {
                    ["name"] = r.Name, ["assembly"] = Civ.NameOf(c, r.AssemblyId), ["start_station"] = r.StartStation, ["end_station"] = r.EndStation,
                    ["sections"] = Civ.Try(() => r.SortedStations().Length), ["frequency_tangents"] = Civ.Try(() => r.AppliedAssemblySetting.FrequencyAlongTangents)
                }).ToList()
            }).ToList();
            d["surfaces"] = k.CorridorSurfaces.Select(s => (object)new D { ["name"] = s.Name, ["link_codes"] = s.LinkCodes(), ["feature_codes"] = s.FeatureLineCodes(), ["handle"] = Civ.Try(() => AcadUtil.H(s.SurfaceId)), ["triangles"] = Civ.Try(() => c.Get<TinSurface>(s.SurfaceId).GetTinProperties().NumberOfTriangles) }).ToList();
            d["targets"] = Civ.Try(() => k.GetTargets().Select(t => (object)new D
            {
                ["subassembly"] = t.SubassemblyName, ["target"] = t.LogicalName, ["type"] = t.TargetType.ToString(),
                ["objects"] = t.TargetIds.Cast<ObjectId>().Select(i => Civ.NameOf(c, i)).ToList()
            }).ToList());
            d["point_codes"] = Civ.Try(() => k.GetPointCodes()); d["link_codes"] = Civ.Try(() => k.GetLinkCodes()); d["shape_codes"] = Civ.Try(() => k.GetShapeCodes());
            return d;
        }

        private static ToolDef QueryCorridor() => ReadTool("query_corridor", "Consultar corredor",
            "Estructura del corredor: líneas base, regiones, superficies, objetivos y códigos. Con 'stations' da los puntos (distancia y " +
            "cota) y las áreas por código de cada sección; con 'shape_volumes' cubica las formas por áreas medias; con 'feature_code' las coordenadas de ese borde.", new D
            {
                ["corridor"] = Schema.Str("Corredor"), ["baseline"] = Schema.Str("Línea base (la primera por defecto)"),
                ["stations"] = Schema.Arr(Schema.Any("Progresiva"), "Progresivas (se usa la sección aplicada más cercana)"),
                ["point_codes"] = Schema.StrArr("Solo puntos con estos códigos"),
                ["shape_volumes"] = Schema.Bool("Volumen de cada código de forma entre secciones aplicadas"),
                ["feature_code"] = Schema.Str("Código de punto, p. ej. ETW o Daylight"), ["limit"] = Schema.Int("Máximo de puntos por línea (500)")
            }, R("corridor"), (c, a) =>
            {
                var k = Civ.Find<Corridor>(c, Civ.Req(a, "corridor"), "corridor");
                var d = CorridorSummary(c, k);
                if (!Args.Has(a, "stations") && !Args.Bool(a, "shape_volumes") && !Args.Has(a, "feature_code")) return d;
                var b = BaselineOf(k, Args.Str(a, "baseline"));
                var sorted = b.SortedStations();
                if (Args.Has(a, "stations"))
                {
                    if (sorted.Length == 0) throw new ArgumentException("El corredor no tiene secciones; reconstrúyelo.");
                    var codes = Args.StrList(a, "point_codes");
                    d["sections"] = Args.List(a, "stations").Select(Stations.Parse).Select(s =>
                    {
                        double near = sorted.OrderBy(x => Math.Abs(x - s)).First();
                        var ap = b.GetAppliedAssemblyAtStation(near);
                        return (object)new D
                        {
                            ["requested"] = s, ["station"] = near,
                            ["points"] = ap.Points.Select(p => new { p, cs = p.CorridorCodes.Cast<string>().ToList() })
                                .Where(x => codes == null || x.cs.Intersect(codes, StringComparer.OrdinalIgnoreCase).Any())
                                .Select(x => (object)new D { ["codes"] = string.Join(",", x.cs), ["offset"] = x.p.StationOffsetElevationToBaseline.Y, ["elevation"] = x.p.XYZ.Z, ["xyz"] = AcadUtil.P(x.p.XYZ) }).ToList(),
                            ["shape_areas"] = ShapeAreas(ap).ToDictionary(x => x.Key, x => (object)x.Value)
                        };
                    }).ToList();
                }
                if (Args.Bool(a, "shape_volumes"))
                {
                    var vol = new Dictionary<string, double>();
                    foreach (var r in b.BaselineRegions)
                    {
                        // Cada región se cubica por separado: en el cambio de región las dos secciones comparten progresiva.
                        Dictionary<string, double> prev = null;
                        double ps = 0;
                        var sts = r.SortedStations();
                        for (int i = 0; i < r.AppliedAssemblies.Count && i < sts.Length; i++)
                        {
                            var cur = ShapeAreas(r.AppliedAssemblies[i]);
                            if (prev != null)
                                foreach (var code in prev.Keys.Union(cur.Keys))
                                {
                                    prev.TryGetValue(code, out double a1); cur.TryGetValue(code, out double a2);
                                    vol.TryGetValue(code, out double v0);
                                    vol[code] = v0 + (a1 + a2) / 2 * (sts[i] - ps);
                                }
                            prev = cur; ps = sts[i];
                        }
                    }
                    d["shape_volumes"] = vol.ToDictionary(x => x.Key, x => (object)x.Value);
                    d["shape_volumes_note"] = "Áreas medias entre secciones aplicadas, medidas sobre la línea base y sin corrección por curva.";
                }
                if (Args.Has(a, "feature_code"))
                {
                    string code = Args.Str(a, "feature_code");
                    int limit = Args.Int(a, "limit", 500);
                    var map = b.MainBaselineFeatureLines.FeatureLineCollectionMap;
                    if (!map.CodeNames().Contains(code)) throw new ArgumentException("No hay líneas con el código '" + code + "'. Hay: " + string.Join(", ", map.CodeNames()));
                    d["feature_lines"] = map[code].Select(f => (object)f.FeatureLinePoints.Take(limit)
                        .Select(p => (object)new D { ["station"] = p.Station, ["offset"] = p.Offset, ["xyz"] = AcadUtil.P(p.XYZ) }).ToList()).ToList();
                }
                return d;
            });

        private static Dictionary<string, double> ShapeAreas(AppliedAssembly ap)
        {
            var r = new Dictionary<string, double>();
            foreach (var s in ap.Shapes)
                foreach (string code in s.CorridorCodes) { r.TryGetValue(code, out double v); r[code] = v + s.Area; }
            return r;
        }

        // ------------------------------------------------------------------ secciones
        private static ToolDef CreateSampleLines() => WriteTool("create_sample_lines", "Crear líneas de muestreo",
            "Crea un grupo de líneas de muestreo (o amplía uno existente) por intervalo o por lista de progresivas, y activa las fuentes de " +
            "sección (superficies y corredores).", new D
            {
                ["alignment"] = Schema.Str("Alineamiento"), ["group"] = Schema.Str("Nombre del grupo"),
                ["interval"] = Schema.Num("Intervalo"), ["stations"] = Schema.Arr(Schema.Any("Progresiva"), "Progresivas"),
                ["start_station"] = StationArg("Inicio."), ["end_station"] = StationArg("Fin."),
                ["left_width"] = Schema.Num("Ancho a la izquierda (20)"), ["right_width"] = Schema.Num("Ancho a la derecha (20)"),
                ["sources"] = Schema.StrArr("Fuentes a muestrear por nombre; sin indicar, todas")
            }, R("alignment", "group"), (c, a) =>
            {
                var al = Civ.Find<Alignment>(c, Civ.Req(a, "alignment"), "alignment");
                string gname = Civ.Req(a, "group");
                var gid = al.GetSampleLineGroupIds().Cast<ObjectId>().FirstOrDefault(i => Civ.NameOf(c, i) == gname);
                bool isNew = gid.IsNull;
                if (isNew) gid = SampleLineGroup.Create(gname, al.ObjectId);
                var g = c.Get<SampleLineGroup>(gid, true);
                // Las fuentes van antes que las líneas para que cada línea nazca con sus secciones.
                var want = Args.StrList(a, "sources");
                var sampled = new List<string>();
                foreach (var s in g.GetSectionSources())
                {
                    bool on = want == null || want.Any(w => s.SourceName.Equals(w, StringComparison.OrdinalIgnoreCase) || (Civ.NameOf(c, s.SourceId) ?? "").Equals(w, StringComparison.OrdinalIgnoreCase));
                    if (on && !s.IsSampled) s.IsSampled = true;
                    if (s.IsSampled) sampled.Add(s.SourceName);
                }
                double l = Args.Dbl(a, "left_width", 20), r = Args.Dbl(a, "right_width", 20);
                double from = Civ.Station(a, "start_station", al.StartingStation), to = Civ.Station(a, "end_station", al.EndingStation);
                var sts = (Args.List(a, "stations") ?? new List<object>()).Select(Stations.Parse).ToList();
                if (Args.Has(a, "interval")) sts.AddRange(Stations.Range(from, to, Args.Dbl(a, "interval")));
                foreach (var s in sts.Distinct().OrderBy(x => x))
                {
                    double x1 = 0, y1 = 0, x0 = 0, y0 = 0, x2 = 0, y2 = 0;
                    al.PointLocation(s, -l, ref x1, ref y1); al.PointLocation(s, 0, ref x0, ref y0); al.PointLocation(s, r, ref x2, ref y2);
                    SampleLine.Create("SL-" + al.GetStationStringWithEquations(s), gid, new Point2dCollection(new[] { new Point2d(x1, y1), new Point2d(x0, y0), new Point2d(x2, y2) }));
                }
                var d = Civ.Ref(c, gid);
                d["new_group"] = isNew; d["created"] = sts.Distinct().Count(); d["total_lines"] = g.GetSampleLineIds().Count; d["sources"] = sampled;
                return d;
            }, timeoutMs: 600000);

        private static ToolDef QuerySections() => ReadTool("query_sections", "Consultar secciones",
            "Puntos (distancia al eje, cota) de las secciones muestreadas de un grupo de líneas de muestreo.", new D
            {
                ["group"] = Schema.Str("Grupo de líneas de muestreo"),
                ["stations"] = Schema.Arr(Schema.Any("Progresiva"), "Solo estas progresivas (tolerancia 0.05)"),
                ["source"] = Schema.Str("Solo esta fuente"), ["limit"] = Schema.Int("Máximo de líneas (50)")
            }, R("group"), (c, a) =>
            {
                var g = Civ.Find<SampleLineGroup>(c, Civ.Req(a, "group"), "sample_line_group");
                var sts = Args.List(a, "stations")?.Select(Stations.Parse).ToList();
                string src = Args.Str(a, "source");
                int limit = Args.Int(a, "limit", 50), total = 0;
                var list = new List<object>();
                foreach (ObjectId id in g.GetSampleLineIds())
                {
                    var sl = c.Get<SampleLine>(id);
                    if (sts != null && !sts.Any(s => Math.Abs(s - sl.Station) < 0.05)) continue;
                    if (total++ >= limit) continue;
                    var secs = new List<object>();
                    foreach (ObjectId sid in sl.GetSectionIds())
                    {
                        var s = c.Get<Section>(sid);
                        if (src != null && !s.SourceName.Equals(src, StringComparison.OrdinalIgnoreCase) && !(Civ.NameOf(c, s.SourceId) ?? "").Equals(src, StringComparison.OrdinalIgnoreCase)) continue;
                        secs.Add(new D { ["source"] = s.SourceName, ["type"] = s.SourceType.ToString(), ["handle"] = AcadUtil.H(sid), ["points"] = Civ.Try(() => s.SectionPoints.Select(p => AcadUtil.P2(p.Location)).ToList()) });
                    }
                    list.Add(new D { ["station"] = sl.Station, ["name"] = sl.Name, ["sections"] = secs });
                }
                return new D { ["total"] = total, ["sample_lines"] = list };
            });

        private static ToolDef SectionVolumes()
        {
            var t = SectionVolumesStep();
            var step = t.Handler;
            // Civil 3D calcula las secciones de material después de cerrar la transacción: se crea la lista y luego se lee hasta que estén.
            t.Handler = a =>
            {
                if (!Args.Has(a, "existing") && !Args.Has(a, "structures")) return step(a);
                step(a);
                var read = new D { ["group"] = a["group"], ["material_list"] = Args.Str(a, "material_list", "Volumenes") };
                ToolResult r = null;
                for (int i = 0; i < 10; i++)
                {
                    System.Threading.Thread.Sleep(300);
                    _pendingMaterials = false;
                    r = step(read);
                    if (!_pendingMaterials) break;
                }
                return r;
            };
            return t;
        }

        private static ToolDef SectionVolumesStep() => WriteTool("section_volumes", "Volúmenes por secciones",
            "Calcula volúmenes por secciones transversales. Con 'existing' y 'design' crea una lista de materiales de corte y relleno; con " +
            "'structures' añade formas de corredor. Sin ellos, lee la lista existente. Devuelve áreas y volúmenes por progresiva.", new D
            {
                ["group"] = Schema.Str("Grupo de líneas de muestreo"), ["material_list"] = Schema.Str("Nombre de la lista"),
                ["existing"] = Schema.Str("Superficie del terreno"), ["design"] = Schema.Str("Superficie de proyecto"),
                ["structures"] = Schema.Arr(Schema.AnyObj("{corridor, shape_codes}"), "Formas de corredor (pavimento, base...)"),
                ["cut_factor"] = Schema.Num("Factor de corte"), ["fill_factor"] = Schema.Num("Factor de relleno")
            }, R("group"), (c, a) =>
            {
                bool create = Args.Has(a, "existing") || Args.Has(a, "structures");
                var g = Civ.Find<SampleLineGroup>(c, Civ.Req(a, "group"), "sample_line_group", create);
                string ln = Args.Str(a, "material_list");
                QTOMaterialList ml;
                if (create)
                {
                    ln = ln ?? "Volumenes";
                    if (g.MaterialLists.Any(x => x.Name == ln)) throw new ArgumentException("Ya existe la lista '" + ln + "'. Usa otro nombre.");
                    ml = g.MaterialLists.Add(ln);
                    if (Args.Has(a, "existing"))
                    {
                        var eg = Civ.Find(c, Args.Str(a, "existing"), "surface");
                        var fg = Civ.Find(c, Civ.Req(a, "design"), "surface");
                        foreach (bool cut in new[] { true, false })
                        {
                            var m = ml.Add(cut ? "Corte" : "Relleno");
                            m.QuantityType = cut ? MaterialQuantityType.Cut : MaterialQuantityType.Fill;
                            m.Add(eg).Condition = cut ? MaterialConditionType.Below : MaterialConditionType.Above;
                            m.Add(fg).Condition = cut ? MaterialConditionType.Above : MaterialConditionType.Below;
                            if (cut && Args.Has(a, "cut_factor")) m.SetFactor(MaterialFactorType.Cut, Args.Dbl(a, "cut_factor"));
                            if (!cut && Args.Has(a, "fill_factor")) m.SetFactor(MaterialFactorType.Fill, Args.Dbl(a, "fill_factor"));
                        }
                    }
                    foreach (D s in Args.List(a, "structures") ?? new List<object>())
                    {
                        var kid = Civ.Find(c, Civ.Req(s, "corridor"), "corridor");
                        foreach (var code in Args.StrList(s, "shape_codes") ?? throw new ArgumentException("Falta 'shape_codes'."))
                        {
                            var m = ml.Add(code);
                            m.QuantityType = MaterialQuantityType.Structure;
                            m.Add(kid, code);
                        }
                    }
                }
                else
                {
                    if (g.MaterialLists.Count == 0) throw new ArgumentException("El grupo no tiene listas de materiales. Indica 'existing' y 'design' para crear una.");
                    ml = ln == null ? g.MaterialLists[0] : g.MaterialLists.FirstOrDefault(x => x.Name == ln)
                        ?? throw new ArgumentException("No existe la lista '" + ln + "'. Hay: " + string.Join(", ", g.MaterialLists.Select(x => x.Name)));
                }
                var d = new D { ["material_list"] = ml.Name, ["materials"] = create ? null : Volumes(g, ml) };
                return d;
            }, timeoutMs: 600000);

        // El servidor atiende una herramienta a la vez, así que basta un indicador.
        private static volatile bool _pendingMaterials;

        /// <summary>Suma de las áreas de los polígonos cerrados que forman la sección de material. La propiedad Area de Civil 3D da 0.</summary>
        private static double MaterialArea(Section s)
        {
            double total = 0;
            var ring = new List<Point3d>();
            foreach (var sp in s.SectionPoints)
            {
                var p = sp.Location;
                ring.Add(p);
                if (ring.Count < 3 || Math.Abs(p.X - ring[0].X) > 1e-6 || Math.Abs(p.Y - ring[0].Y) > 1e-6) continue;
                double a2 = 0;
                for (int i = 0; i + 1 < ring.Count; i++) a2 += ring[i].X * ring[i + 1].Y - ring[i + 1].X * ring[i].Y;
                total += Math.Abs(a2) / 2;
                ring.Clear();
            }
            if (ring.Count > 0) throw new InvalidOperationException("la sección " + s.Name + " no forma polígonos cerrados");
            return total;
        }

        private static List<object> Volumes(SampleLineGroup g, QTOMaterialList ml)
        {
            var list = new List<object>();
            var totalId = ml.Guid;
            foreach (var m in ml)
            {
                var type = m.QuantityType;
                var d = new D { ["name"] = m.Name, ["type"] = type.ToString() };
                try
                {
                    // Volumen acumulado con las áreas de cada sección de material (áreas medias entre líneas de muestreo).
                    var rows = new List<object>();
                    int found = 0;
                    double cum = 0, prevA = 0, prevS = double.NaN;
                    var tr = g.Database.TransactionManager.TopTransaction;
                    foreach (var sl in g.GetSampleLineIds().Cast<ObjectId>().Select(i => (SampleLine)tr.GetObject(i, OpenMode.ForRead)).OrderBy(s => s.Station))
                    {
                        var sid = sl.GetMaterialSectionId(totalId, m.Guid);
                        double area = sid.IsNull ? 0 : MaterialArea((Section)tr.GetObject(sid, OpenMode.ForRead));
                        if (!sid.IsNull) found++;
                        if (!double.IsNaN(prevS)) cum += (area + prevA) / 2 * (sl.Station - prevS);
                        rows.Add(new D { ["station"] = sl.Station, ["area"] = area, ["cumulative_volume"] = cum });
                        prevA = area; prevS = sl.Station;
                    }
                    // Sin secciones de material, un volumen 0 sería un dato falso.
                    if (found == 0) { _pendingMaterials = true; throw new InvalidOperationException("Civil 3D no calculó las secciones de este material; no hay volumen que informar."); }
                    d["sections_with_material"] = found; d["total_volume"] = cum; d["rows"] = rows;
                }
                catch (Exception ex) { d["error"] = ex.Message; }
                list.Add(d);
            }
            try
            {
                var res = g.GetTotalVolumeResultDataForMaterialList(totalId).GetResultsAlongSampleLines();
                if (res.Length > 0)
                {
                    var v = res[res.Length - 1].VolumeResult;
                    list.Add(new D
                    {
                        ["name"] = "TOTAL Civil 3D (con factores y correcciones)",
                        ["cumulative_cut"] = v.CumulativeCutVolume, ["cumulative_fill"] = v.CumulativeFillVolume, ["cumulative_usable"] = v.CumulativeUsableVolume,
                        ["rows"] = res.Select(x => (object)new D
                        {
                            ["station"] = x.Station, ["cut_area"] = x.AreaResult.CutArea, ["fill_area"] = x.AreaResult.FillArea,
                            ["cumulative_cut"] = x.VolumeResult.CumulativeCutVolume, ["cumulative_fill"] = x.VolumeResult.CumulativeFillVolume
                        }).ToList()
                    });
                }
            }
            catch (Exception ex) { list.Add(new D { ["name"] = "TOTAL Civil 3D", ["error"] = ex.Message }); }
            return list;
        }

        private static ToolDef CreateSectionViews() => WriteTool("create_section_views", "Crear vistas de sección",
            "Dibuja las vistas de sección de un grupo de líneas de muestreo: todas en cuadrícula de borrador o solo las progresivas indicadas.", new D
            {
                ["group"] = Schema.Str("Grupo de líneas de muestreo"), ["position"] = Schema.Point("Punto de inserción"),
                ["stations"] = Schema.Arr(Schema.Any("Progresiva"), "Solo estas progresivas (vistas individuales)"),
                ["spacing"] = Schema.Num("Separación horizontal entre vistas individuales (60)")
            }, R("group", "position"), (c, a) =>
            {
                var g = Civ.Find<SampleLineGroup>(c, Civ.Req(a, "group"), "sample_line_group", true);
                var pos = AcadUtil.ReqPoint(a, "position");
                var views = new List<ObjectId>();
                if (Args.Has(a, "stations"))
                {
                    var sls = g.GetSampleLineIds().Cast<ObjectId>().Select(i => c.Get<SampleLine>(i)).ToList();
                    int i0 = 0;
                    foreach (var s in Args.List(a, "stations").Select(Stations.Parse))
                    {
                        var sl = sls.FirstOrDefault(x => Math.Abs(x.Station - s) < 0.05) ?? throw new ArgumentException("No hay línea de muestreo en " + s + ".");
                        views.Add(SectionView.Create("SV-" + sl.Name, sl.ObjectId, pos + Vector3d.XAxis * (i0++ * Args.Dbl(a, "spacing", 60))));
                    }
                }
                else views.AddRange(g.SectionViewGroups.Add(pos).GetSectionViewIds().Cast<ObjectId>());
                return new D { ["count"] = views.Count, ["views"] = views.Take(200).Select(v => (object)Civ.Ref(c, v)).ToList() };
            }, timeoutMs: 600000);
    }
}
