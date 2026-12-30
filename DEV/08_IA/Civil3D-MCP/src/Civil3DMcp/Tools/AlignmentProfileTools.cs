// Herramientas de alineamientos, perfiles y vistas de perfil.
using System;
using System.Collections.Generic;
using System.Linq;
using AcadMcp;
using AcadMcp.Core;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using Autodesk.Civil;
using Autodesk.Civil.DatabaseServices;
using Autodesk.Civil.Settings;
using D = System.Collections.Generic.Dictionary<string, object>;

namespace Civil3DMcp
{
    internal static partial class ToolCatalog
    {
        // ------------------------------------------------------------------ alineamientos
        private static ToolDef CreateAlignment() => WriteTool("create_alignment", "Crear alineamiento",
            "Crea un alineamiento a partir de una polilínea ('polyline'), de una lista de PI ('pis') o paralelo a otro ('parent' + 'offset', " +
            "positivo = derecha).\nPI: {x, y, radius, spiral_in, spiral_out}; el primero y el último no llevan curva. " +
            "Espirales: longitud de clotoide.", new D
            {
                ["name"] = Schema.Str("Nombre"),
                ["polyline"] = Schema.Str("Handle de la polilínea"),
                ["erase_polyline"] = Schema.Bool("Borrar la polilínea original (false por defecto)"),
                ["curves_between_tangents"] = Schema.Bool("Añadir curvas entre tangentes de la polilínea (false por defecto)"),
                ["pis"] = Schema.Arr(Schema.AnyObj("{x, y, radius, spiral_in, spiral_out}"), "Puntos de intersección"),
                ["parent"] = Schema.Str("Alineamiento padre"), ["offset"] = Schema.Num("Distancia al padre"),
                ["start_station"] = StationArg("Progresiva inicial del alineamiento (o del tramo paralelo)."),
                ["end_station"] = StationArg("Fin del tramo paralelo."),
                ["type"] = Schema.Str("Tipo (Centerline por defecto)", "Centerline", "Offset", "CurbReturn", "Utility", "Rail"),
                ["site"] = Schema.Str("Sitio (sin sitio por defecto)"), ["layer"] = Schema.Str("Capa"), ["style"] = Schema.Str("Estilo"),
                ["label_set"] = Schema.Str("Conjunto de etiquetas"), ["description"] = Schema.Str("Descripción")
            }, R("name"), (c, a) =>
            {
                string name = Civ.Req(a, "name");
                var st = c.Civil.Styles;
                var style = Civ.Style(c, st.AlignmentStyles, Args.Str(a, "style"));
                var layer = Civ.Layer(c, Args.Str(a, "layer"), SettingsObjectLayerType.Alignment);
                var labels = Civ.Style(c, st.LabelSetStyles.AlignmentLabelSetStyles, Args.Str(a, "label_set"));
                var site = Civ.SiteId(c, Args.Str(a, "site"));
                ObjectId id;
                if (Args.Has(a, "parent"))
                {
                    var parent = Civ.Find<Alignment>(c, Args.Str(a, "parent"), "alignment");
                    Civ.Req(a, "offset");
                    id = Alignment.CreateOffsetAlignment(name, parent.ObjectId, Args.Dbl(a, "offset"), style,
                        Civ.Station(a, "start_station", parent.StartingStation), Civ.Station(a, "end_station", parent.EndingStation));
                }
                else if (Args.Has(a, "polyline"))
                {
                    var po = new PolylineOptions
                    {
                        PlineId = AcadUtil.IdFromHandle(c.Db, Args.Str(a, "polyline")),
                        EraseExistingEntities = Args.Bool(a, "erase_polyline"), AddCurvesBetweenTangents = Args.Bool(a, "curves_between_tangents")
                    };
                    id = Alignment.Create(c.Civil, po, name, site, layer, style, labels);
                }
                else if (Args.Has(a, "pis"))
                {
                    if (!Enum.TryParse(Args.Str(a, "type", "Centerline"), true, out AlignmentType type)) throw new ArgumentException("Tipo de alineamiento desconocido.");
                    id = Alignment.Create(c.Civil, name, site, layer, style, labels, type);
                    AddPis(c.Get<Alignment>(id, true), Args.List(a, "pis"));
                }
                else throw new ArgumentException("Indica 'polyline', 'pis' o 'parent' con 'offset'.");

                var al = c.Get<Alignment>(id, true);
                if (Args.Has(a, "layer")) al.LayerId = layer;
                if (Args.Has(a, "description")) al.Description = Args.Str(a, "description");
                if (Args.Has(a, "start_station") && !Args.Has(a, "parent"))
                {
                    al.ReferencePoint = StartPoint(al);
                    al.ReferencePointStation = Civ.Station(a, "start_station", 0);
                }
                return AlignmentSummary(c, al, true);
            });

        private static Point2d StartPoint(Alignment al)
        {
            double x = 0, y = 0;
            al.PointLocation(al.StartingStation, 0, ref x, ref y);
            return new Point2d(x, y);
        }

        private static void AddPis(Alignment al, List<object> pis)
        {
            if (pis == null || pis.Count < 2) throw new ArgumentException("Se necesitan al menos 2 PI.");
            var pts = pis.Select((p, i) => AcadUtil.ToP3(Args.Point(p) ?? throw new ArgumentException("pis[" + i + "] no es un punto."))).Select(p => new Point3d(p.X, p.Y, 0)).ToList();
            var lines = new List<int>();
            for (int i = 0; i + 1 < pts.Count; i++) lines.Add(al.Entities.AddFixedLine(pts[i], pts[i + 1]).EntityId);
            for (int i = 1; i + 1 < pts.Count; i++)
            {
                var d = pis[i] as D;
                double r = Args.Dbl(d, "radius"), s1 = Args.Dbl(d, "spiral_in"), s2 = Args.Dbl(d, "spiral_out");
                if (r <= 0) continue;
                try
                {
                    if (s1 > 0 || s2 > 0) al.Entities.AddFreeSCS(lines[i - 1], lines[i], s1, s2, SpiralParamType.Length, r, false, SpiralType.Clothoid);
                    else al.Entities.AddFreeCurve(lines[i - 1], lines[i], r, CurveParamType.Radius, false, CurveType.Compound);
                }
                catch (Exception ex) { throw new InvalidOperationException("No cabe la curva del PI " + i + " (radio " + r + "): " + ex.Message + ". No se creó nada.", ex); }
            }
        }

        private static D AlignmentSummary(Ctx c, Alignment al, bool geometry)
        {
            var d = Civ.Ref(c, al.ObjectId);
            d["length"] = al.Length; d["start_station"] = al.StartingStation; d["end_station"] = al.EndingStation;
            d["alignment_type"] = al.AlignmentType.ToString();
            d["station_equations"] = al.StationEquations.Select(e => (object)new D { ["raw_back"] = e.RawStationBack, ["back"] = e.StationBack, ["ahead"] = e.StationAhead, ["type"] = e.EquationType.ToString() }).ToList();
            d["design_speeds"] = al.DesignSpeeds.Select(e => (object)new D { ["station"] = e.Station, ["speed"] = e.Value }).ToList();
            if (!geometry) return d;
            var list = new List<object>();
            for (int i = 0; i < al.Entities.Count; i++)
            {
                var e = al.Entities.GetEntityByOrder(i);
                var subs = new List<object>();
                for (int j = 0; j < e.SubEntityCount; j++)
                {
                    var s = e[j];
                    var x = new D
                    {
                        ["type"] = s.SubEntityType.ToString(), ["start_station"] = s.StartStation, ["end_station"] = s.EndStation, ["length"] = s.Length,
                        ["start"] = AcadUtil.P2(s.StartPoint), ["end"] = AcadUtil.P2(s.EndPoint)
                    };
                    if (s is AlignmentSubEntityArc arc)
                    {
                        x["radius"] = arc.Radius; x["clockwise"] = arc.Clockwise; x["center"] = AcadUtil.P2(arc.CenterPoint);
                        x["delta_deg"] = Civ.Try(() => arc.Delta * AcadUtil.Deg); x["pi"] = Civ.Try(() => AcadUtil.P2(arc.PIPoint)); x["tangent"] = Civ.Try(() => arc.ExternalTangent);
                    }
                    if (s is AlignmentSubEntitySpiral sp) { x["A"] = Civ.Try(() => sp.A); x["definition"] = sp.SpiralDefinition.ToString(); }
                    subs.Add(x);
                }
                list.Add(new D { ["id"] = e.EntityId, ["type"] = e.EntityType.ToString(), ["elements"] = subs });
            }
            d["geometry"] = list;
            return d;
        }

        private static ToolDef EditAlignment() => WriteTool("edit_alignment", "Editar alineamiento",
            "Cambia un alineamiento: progresiva de referencia, ecuaciones de empalme, velocidades de diseño, invertir sentido, conjunto de " +
            "etiquetas, reemplazo de la geometría por PI nuevos o radio de una curva (id de query_alignment).", new D
            {
                ["alignment"] = Schema.Str("Alineamiento"),
                ["start_station"] = StationArg("Nueva progresiva inicial."),
                ["add_equations"] = Schema.Arr(Schema.AnyObj("{raw_back, ahead, type: Increasing|Decreasing}"), "Ecuaciones de empalme"),
                ["design_speeds"] = Schema.Arr(Schema.AnyObj("{station, speed}"), "Velocidades"),
                ["reverse"] = Schema.Bool("Invertir el sentido"),
                ["label_set"] = Schema.Str("Conjunto de etiquetas a importar"),
                ["pis"] = Schema.Arr(Schema.AnyObj("{x, y, radius, spiral_in, spiral_out}"), "Reemplaza toda la geometría"),
                ["set_radius"] = Schema.Arr(Schema.AnyObj("{id, radius}"), "Cambio de radio de curvas")
            }, R("alignment"), (c, a) =>
            {
                var al = Civ.Find<Alignment>(c, Civ.Req(a, "alignment"), "alignment", true);
                if (Args.Has(a, "pis")) { al.Entities.Clear(); AddPis(al, Args.List(a, "pis")); }
                foreach (var o in Args.List(a, "set_radius") ?? new List<object>())
                {
                    var d = (D)o;
                    var e = al.Entities.EntityAtId(Args.Int(d, "id"));
                    double r = Args.Dbl(d, "radius");
                    if (r <= 0) throw new ArgumentException("Radio no válido.");
                    if (e is AlignmentArc arc) arc.Radius = r;
                    else if (e is AlignmentSCS scs) scs.Arc.Radius = r;
                    else throw new ArgumentException("El elemento " + d["id"] + " no es una curva.");
                }
                if (Args.Bool(a, "reverse")) al.Reverse();
                if (Args.Has(a, "start_station")) { al.ReferencePoint = StartPoint(al); al.ReferencePointStation = Civ.Station(a, "start_station", 0); }
                foreach (var o in Args.List(a, "add_equations") ?? new List<object>())
                {
                    var d = (D)o;
                    al.StationEquations.Add(Civ.Station(d, "raw_back", 0), Civ.Station(d, "ahead", 0),
                        Args.Str(d, "type", "Increasing").StartsWith("D", StringComparison.OrdinalIgnoreCase) ? StationEquationType.Decreasing : StationEquationType.Increasing);
                }
                foreach (var o in Args.List(a, "design_speeds") ?? new List<object>())
                    al.DesignSpeeds.Add(Civ.Station((D)o, "station", 0), Args.Dbl((D)o, "speed"));
                if (Args.Has(a, "label_set")) al.ImportLabelSet(Civ.Style(c, c.Civil.Styles.LabelSetStyles.AlignmentLabelSetStyles, Args.Str(a, "label_set")));
                return AlignmentSummary(c, al, true);
            });

        private static ToolDef QueryAlignment() => ReadTool("query_alignment", "Consultar alineamiento",
            "Geometría y datos de un alineamiento. Opcional: 'stations' (con 'offset') da coordenadas; 'points' da progresiva y distancia " +
            "(positiva = derecha); 'interval' da coordenadas a intervalo regular.", new D
            {
                ["alignment"] = Schema.Str("Alineamiento"),
                ["geometry"] = Schema.Bool("Incluir rectas, curvas y espirales (true por defecto)"),
                ["stations"] = Schema.Arr(Schema.Any("Progresiva"), "Progresivas"), ["offset"] = Schema.Num("Distancia al eje para 'stations' e 'interval'"),
                ["interval"] = Schema.Num("Intervalo"),
                ["points"] = PointList("Puntos [[x, y], ...]")
            }, R("alignment"), (c, a) =>
            {
                var al = Civ.Find<Alignment>(c, Civ.Req(a, "alignment"), "alignment");
                var d = AlignmentSummary(c, al, Args.Bool(a, "geometry", true));
                double off = Args.Dbl(a, "offset");
                var sts = (Args.List(a, "stations") ?? new List<object>()).Select(Stations.Parse).ToList();
                if (Args.Has(a, "interval")) sts.AddRange(Stations.Range(al.StartingStation, al.EndingStation, Args.Dbl(a, "interval")));
                if (sts.Count > 0)
                    d["stations"] = sts.Select(s =>
                    {
                        double x = 0, y = 0, b = 0;
                        try { al.PointLocation(s, off, 0.001, ref x, ref y, ref b); }
                        catch (Exception ex) { return (object)new D { ["station"] = s, ["error"] = "fuera del alineamiento: " + ex.Message }; }
                        return new D { ["station"] = s, ["label"] = al.GetStationStringWithEquations(s), ["x"] = x, ["y"] = y, ["azimuth_deg"] = b * AcadUtil.Deg };
                    }).ToList();
                if (Args.Has(a, "points"))
                    d["points"] = Civ.Points(a, "points").Select(p =>
                    {
                        double s = 0, o = 0;
                        try { al.StationOffset(p[0], p[1], ref s, ref o); }
                        catch (Exception ex) { return (object)new D { ["x"] = p[0], ["y"] = p[1], ["error"] = ex.Message }; }
                        return new D { ["x"] = p[0], ["y"] = p[1], ["station"] = s, ["offset"] = o };
                    }).ToList();
                return d;
            });

        // ------------------------------------------------------------------ perfiles
        private static ToolDef CreateProfile() => WriteTool("create_profile", "Crear perfil",
            "Crea un perfil del terreno desde una superficie ('surface') o una rasante con PIV ('pvis').\n" +
            "PIV: {station, elevation, curve_length}; curve_length crea una parábola simétrica.", new D
            {
                ["name"] = Schema.Str("Nombre"), ["alignment"] = Schema.Str("Alineamiento"),
                ["surface"] = Schema.Str("Superficie"), ["offset"] = Schema.Num("Distancia al eje para el perfil de terreno"),
                ["start_station"] = StationArg("Inicio del muestreo."), ["end_station"] = StationArg("Fin del muestreo."),
                ["pvis"] = Schema.Arr(Schema.AnyObj("{station, elevation, curve_length}"), "PIV en orden"),
                ["layer"] = Schema.Str("Capa"), ["style"] = Schema.Str("Estilo"), ["label_set"] = Schema.Str("Conjunto de etiquetas")
            }, R("name", "alignment"), (c, a) =>
            {
                string name = Civ.Req(a, "name");
                var al = Civ.Find<Alignment>(c, Civ.Req(a, "alignment"), "alignment");
                var style = Civ.Style(c, c.Civil.Styles.ProfileStyles, Args.Str(a, "style"));
                var labels = Civ.Style(c, c.Civil.Styles.LabelSetStyles.ProfileLabelSetStyles, Args.Str(a, "label_set"));
                var layer = Civ.Layer(c, Args.Str(a, "layer"), SettingsObjectLayerType.Profile);
                ObjectId id;
                if (Args.Has(a, "surface"))
                    id = Profile.CreateFromSurface(name, al.ObjectId, Civ.Find(c, Args.Str(a, "surface"), "surface"), layer, style, labels, Args.Dbl(a, "offset"),
                        Civ.Station(a, "start_station", al.StartingStation), Civ.Station(a, "end_station", al.EndingStation));
                else if (Args.Has(a, "pvis"))
                {
                    id = Profile.CreateByLayout(name, al.ObjectId, layer, style, labels);
                    AddPvis(c.Get<Profile>(id, true), Args.List(a, "pvis"));
                }
                else throw new ArgumentException("Indica 'surface' o 'pvis'.");
                return ProfileSummary(c, c.Get<Profile>(id));
            });

        private static void AddPvis(Profile p, List<object> pvis)
        {
            var v = pvis.Select((o, i) =>
            {
                var d = o as D;
                if (d == null || !Args.Has(d, "station") || !Args.Has(d, "elevation")) throw new ArgumentException("pvis[" + i + "] necesita station y elevation.");
                return new[] { Stations.Parse(d["station"]), Args.Dbl(d, "elevation"), Args.Dbl(d, "curve_length") };
            }).ToList();
            if (v.Count < 2) throw new ArgumentException("Se necesitan al menos 2 PIV.");
            for (int i = 1; i < v.Count; i++) if (v[i][0] <= v[i - 1][0]) throw new ArgumentException("Las progresivas de los PIV deben ir en aumento.");
            var tan = new List<uint>();
            for (int i = 0; i + 1 < v.Count; i++) tan.Add(p.Entities.AddFixedTangent(new Point2d(v[i][0], v[i][1]), new Point2d(v[i + 1][0], v[i + 1][1])).EntityId);
            for (int i = 1; i + 1 < v.Count; i++)
            {
                if (v[i][2] <= 0) continue;
                double g1 = (v[i][1] - v[i - 1][1]) / (v[i][0] - v[i - 1][0]), g2 = (v[i + 1][1] - v[i][1]) / (v[i + 1][0] - v[i][0]);
                try { p.Entities.AddFreeSymmetricParabolaByLength(tan[i - 1], tan[i], g2 > g1 ? VerticalCurveType.Sag : VerticalCurveType.Crest, v[i][2], true); }
                catch (Exception ex) { throw new InvalidOperationException("No cabe la curva vertical del PIV " + i + " (longitud " + v[i][2] + "): " + ex.Message + ". No se creó nada.", ex); }
            }
        }

        private static D ProfileSummary(Ctx c, Profile p)
        {
            var d = Civ.Ref(c, p.ObjectId);
            d["profile_type"] = p.ProfileType.ToString(); d["alignment"] = Civ.NameOf(c, p.AlignmentId);
            d["start_station"] = p.StartingStation; d["end_station"] = p.EndingStation;
            d["min_elevation"] = Civ.Try(() => p.ElevationMin); d["max_elevation"] = Civ.Try(() => p.ElevationMax);
            d["pvi_count"] = Civ.Try(() => p.PVIs.Count);
            return d;
        }

        private static ToolDef EditProfile() => WriteTool("edit_profile", "Editar rasante",
            "Cambia los PIV de una rasante: reemplazarlos todos ('pvis'), añadir, mover o quitar.", new D
            {
                ["profile"] = Schema.Str("Perfil (nombre o handle)"),
                ["pvis"] = Schema.Arr(Schema.AnyObj("{station, elevation, curve_length}"), "Reemplaza toda la rasante"),
                ["add"] = Schema.Arr(Schema.AnyObj("{station, elevation, curve_length}"), "PIV nuevos"),
                ["move"] = Schema.Arr(Schema.AnyObj("{station, new_station, elevation}"), "PIV a mover (station = progresiva actual)"),
                ["remove"] = Schema.Arr(Schema.Any("Progresiva"), "Progresivas de los PIV a quitar")
            }, R("profile"), (c, a) =>
            {
                var p = Civ.Find<Profile>(c, Civ.Req(a, "profile"), "profile", true);
                if (p.ProfileType == ProfileType.EG) throw new ArgumentException("El perfil sale de una superficie y no se edita por PIV.");
                if (Args.Has(a, "pvis")) { p.Entities.Clear(); AddPvis(p, Args.List(a, "pvis")); }
                foreach (var o in Args.List(a, "remove") ?? new List<object>()) p.PVIs.Remove(PviAt(p, Stations.Parse(o)));
                foreach (var o in Args.List(a, "move") ?? new List<object>())
                {
                    var v = PviAt(p, Civ.Station((D)o, "station", 0));
                    if (Args.Has((D)o, "elevation")) v.Elevation = Args.Dbl((D)o, "elevation");
                    if (Args.Has((D)o, "new_station")) v.RawStation = Civ.Station((D)o, "new_station", 0);
                }
                foreach (var o in Args.List(a, "add") ?? new List<object>())
                {
                    double s = Civ.Station((D)o, "station", 0), z = Args.Dbl((D)o, "elevation"), l = Args.Dbl((D)o, "curve_length");
                    if (l > 0) p.PVIs.AddPVISymParabola(s, z, l); else p.PVIs.AddPVI(s, z);
                }
                var d = ProfileSummary(c, p);
                d["pvis"] = Pvis(p);
                return d;
            });

        private static ProfilePVI PviAt(Profile p, double st) =>
            p.PVIs.FirstOrDefault(v => Math.Abs(v.RawStation - st) < 0.01) ?? throw new ArgumentException("No hay PIV en la progresiva " + st + ".");

        private static List<object> Pvis(Profile p) => p.PVIs.Select(v =>
        {
            var d = new D { ["station"] = v.RawStation, ["elevation"] = v.Elevation, ["grade_in"] = Civ.Try(() => v.GradeIn), ["grade_out"] = Civ.Try(() => v.GradeOut), ["type"] = v.PVIType.ToString() };
            var vc = Civ.Try(() => v.VerticalCurve) as ProfileEntity;
            if (vc != null)
            {
                d["curve_length"] = vc.Length; d["bvc"] = vc.StartStation; d["evc"] = vc.EndStation;
                if (vc is ProfileParabolaSymmetric s) { d["K"] = s.K; d["curve"] = s.CurveType.ToString(); }
            }
            return (object)d;
        }).ToList();

        private static ToolDef QueryProfile() => ReadTool("query_profile", "Consultar perfil",
            "PIV, curvas verticales y límites de un perfil. Con 'stations' o 'interval' da cota y pendiente, y con 'compare' la diferencia " +
            "con otro perfil (perfil - compare).", new D
            {
                ["profile"] = Schema.Str("Perfil"), ["compare"] = Schema.Str("Otro perfil, p. ej. el terreno"),
                ["stations"] = Schema.Arr(Schema.Any("Progresiva"), "Progresivas"), ["interval"] = Schema.Num("Intervalo"),
                ["pvis"] = Schema.Bool("Incluir los PIV (true salvo en perfiles de superficie)")
            }, R("profile"), (c, a) =>
            {
                var p = Civ.Find<Profile>(c, Civ.Req(a, "profile"), "profile");
                var d = ProfileSummary(c, p);
                if (Args.Bool(a, "pvis", p.ProfileType != ProfileType.EG)) d["pvis"] = Pvis(p);
                var other = Args.Has(a, "compare") ? Civ.Find<Profile>(c, Args.Str(a, "compare"), "profile") : null;
                var sts = (Args.List(a, "stations") ?? new List<object>()).Select(Stations.Parse).ToList();
                if (Args.Has(a, "interval")) sts.AddRange(Stations.Range(p.StartingStation, p.EndingStation, Args.Dbl(a, "interval")));
                if (sts.Count > 0)
                    d["stations"] = sts.Select(s =>
                    {
                        var r = new D { ["station"] = s, ["elevation"] = Civ.Try(() => p.ElevationAt(s)), ["grade"] = Civ.Try(() => p.GradeAt(s)) };
                        if (other != null)
                        {
                            r["compare_elevation"] = Civ.Try(() => other.ElevationAt(s));
                            if (r["elevation"] is double z1 && r["compare_elevation"] is double z2) r["difference"] = z1 - z2;
                        }
                        return (object)r;
                    }).ToList();
                return d;
            });

        private static ToolDef CreateProfileView() => WriteTool("create_profile_view", "Crear vista de perfil",
            "Dibuja la vista de perfil de un alineamiento en un punto, con estilo y conjunto de bandas opcionales.", new D
            {
                ["name"] = Schema.Str("Nombre"), ["alignment"] = Schema.Str("Alineamiento"), ["position"] = Schema.Point("Punto de inserción"),
                ["style"] = Schema.Str("Estilo de vista de perfil"), ["band_set"] = Schema.Str("Conjunto de bandas"),
                ["start_station"] = StationArg("Inicio."), ["end_station"] = StationArg("Fin."),
                ["min_elevation"] = Schema.Num("Cota mínima"), ["max_elevation"] = Schema.Num("Cota máxima")
            }, R("name", "alignment", "position"), (c, a) =>
            {
                var al = Civ.Find(c, Civ.Req(a, "alignment"), "alignment");
                var id = ProfileView.Create(al, AcadUtil.ReqPoint(a, "position"), Civ.Req(a, "name"),
                    Civ.Style(c, c.Civil.Styles.ProfileViewBandSetStyles, Args.Str(a, "band_set")), Civ.Style(c, c.Civil.Styles.ProfileViewStyles, Args.Str(a, "style")));
                var v = c.Get<ProfileView>(id, true);
                if (Args.Has(a, "start_station") || Args.Has(a, "end_station"))
                {
                    v.StationRangeMode = StationRangeType.UserSpecified;
                    if (Args.Has(a, "start_station")) v.StationStart = Civ.Station(a, "start_station", 0);
                    if (Args.Has(a, "end_station")) v.StationEnd = Civ.Station(a, "end_station", 0);
                }
                if (Args.Has(a, "min_elevation") || Args.Has(a, "max_elevation"))
                {
                    v.ElevationRangeMode = ElevationRangeType.UserSpecified;
                    if (Args.Has(a, "max_elevation")) v.ElevationMax = Args.Dbl(a, "max_elevation");
                    if (Args.Has(a, "min_elevation")) v.ElevationMin = Args.Dbl(a, "min_elevation");
                }
                var d = Civ.Ref(c, id);
                d["stations"] = new[] { v.StationStart, v.StationEnd }; d["elevations"] = new[] { v.ElevationMin, v.ElevationMax };
                if (AcadUtil.TryExtents(v, out var ext)) d["extents"] = AcadUtil.Ext(ext);
                return d;
            });
    }
}
