// Herramientas de puntos COGO, grupos de puntos y superficies.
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
using CivSurface = Autodesk.Civil.DatabaseServices.Surface;
using D = System.Collections.Generic.Dictionary<string, object>;

namespace Civil3DMcp
{
    internal static partial class ToolCatalog
    {
        // ------------------------------------------------------------------ puntos
        private static ToolDef CreatePoints() => WriteTool("create_points", "Crear puntos COGO",
            "Crea puntos COGO en lote. Cada punto: {x, y, z, description, name, number}.", new D
            {
                ["points"] = Schema.Arr(Schema.AnyObj("{x, y, z, description, name, number}"), "Puntos"),
                ["use_description_keys"] = Schema.Bool("Aplicar claves de descripción (true por defecto)")
            }, R("points"), (c, a) =>
            {
                bool keys = Args.Bool(a, "use_description_keys", true);
                var created = new List<object>();
                foreach (var item in Args.List(a, "points"))
                {
                    var p = Args.Point(item) ?? throw new ArgumentException("Punto no válido: usa {x, y, z}.");
                    var d = item as D ?? new D();
                    var id = c.Civil.CogoPoints.Add(AcadUtil.ToP3(p), Args.Str(d, "description", ""), keys, true, true);
                    var pt = c.Get<CogoPoint>(id, true);
                    if (Args.Has(d, "name")) pt.PointName = Args.Str(d, "name");
                    if (Args.Has(d, "number")) pt.PointNumber = (uint)Args.Int(d, "number");
                    created.Add(new D { ["number"] = pt.PointNumber, ["handle"] = AcadUtil.H(id) });
                }
                return new D { ["count"] = created.Count, ["points"] = created };
            });

        private static ToolDef QueryPoints() => ReadTool("query_points", "Consultar puntos COGO",
            "Busca puntos COGO por grupo, números, descripción (comodines), ventana o cota.", new D
            {
                ["group"] = Schema.Str("Grupo de puntos"),
                ["numbers"] = Schema.Str("Rangos, p. ej. \"1-20,35\""),
                ["description"] = Schema.StrArr("Comodines de la descripción original"),
                ["window"] = Schema.Arr(Schema.Num(""), "[xmin, ymin, xmax, ymax]"),
                ["min_elevation"] = Schema.Num("Cota mínima"), ["max_elevation"] = Schema.Num("Cota máxima"),
                ["limit"] = Schema.Int("Máximo (200 por defecto)")
            }, R(), (c, a) =>
            {
                var rx = AcadUtil.Wildcards(Args.StrList(a, "description"));
                var win = Args.List(a, "window")?.Select(v => Args.ToDouble(v, 0)).ToArray();
                if (win != null && win.Length != 4) throw new ArgumentException("'window' necesita 4 valores.");
                var nums = Args.Has(a, "numbers") ? NumberRanges(Args.Str(a, "numbers")) : null;
                double lo = Args.Dbl(a, "min_elevation", double.MinValue), hi = Args.Dbl(a, "max_elevation", double.MaxValue);
                IEnumerable<ObjectId> ids = Civ.Ids(c, "point");
                if (Args.Has(a, "group"))
                    ids = Civ.Find<PointGroup>(c, Args.Str(a, "group"), "point_group").GetPointNumbers().Select(n => c.Civil.CogoPoints.GetPointByPointNumber(n));
                int limit = Args.Int(a, "limit", 200), total = 0;
                var list = new List<object>();
                foreach (var id in ids)
                {
                    var p = c.Get<CogoPoint>(id);
                    if (nums != null && !nums.Any(r => p.PointNumber >= r[0] && p.PointNumber <= r[1])) continue;
                    if (rx != null && !rx.IsMatch(p.RawDescription ?? "")) continue;
                    if (win != null && (p.Easting < win[0] || p.Northing < win[1] || p.Easting > win[2] || p.Northing > win[3])) continue;
                    if ((lo > double.MinValue || hi < double.MaxValue) && !(p.Elevation >= lo && p.Elevation <= hi)) continue;
                    if (total++ >= limit) continue;
                    list.Add(new D
                    {
                        ["number"] = p.PointNumber, ["name"] = p.PointName, ["x"] = p.Easting, ["y"] = p.Northing, ["z"] = p.Elevation,
                        ["raw_description"] = p.RawDescription, ["full_description"] = p.FullDescription, ["handle"] = AcadUtil.H(id)
                    });
                }
                return new D { ["total"] = total, ["points"] = list };
            });

        private static List<long[]> NumberRanges(string s) => s.Split(',', ';').Where(x => x.Trim().Length > 0).Select(x =>
        {
            var p = x.Split('-');
            if (!long.TryParse(p[0].Trim(), out long lo) || !long.TryParse(p[p.Length - 1].Trim(), out long hi)) throw new ArgumentException("Rango no válido: " + x);
            return new[] { lo, hi };
        }).ToList();

        private static ToolDef CreatePointGroup() => WriteTool("create_point_group", "Crear grupo de puntos",
            "Crea un grupo de puntos (o cambia su consulta si ya existe) por números, descripción, cota o nombre.", new D
            {
                ["name"] = Schema.Str("Nombre del grupo"),
                ["include_numbers"] = Schema.Str("P. ej. \"1-100,250\""), ["exclude_numbers"] = Schema.Str("Números excluidos"),
                ["include_descriptions"] = Schema.Str("Descripciones originales, p. ej. \"TN*,EJE\""),
                ["exclude_descriptions"] = Schema.Str("Descripciones excluidas"),
                ["include_elevations"] = Schema.Str("P. ej. \">100,<250\" o \"100-250\""),
                ["include_all"] = Schema.Bool("Todos los puntos")
            }, R("name"), (c, a) =>
            {
                string name = Civ.Req(a, "name");
                var groups = c.Civil.PointGroups;
                bool exists = groups.Contains(name);
                var g = c.Get<PointGroup>(exists ? groups[name] : groups.Add(name), true);
                var q = new StandardPointGroupQuery();
                if (Args.Has(a, "include_numbers")) q.IncludeNumbers = Args.Str(a, "include_numbers");
                if (Args.Has(a, "exclude_numbers")) q.ExcludeNumbers = Args.Str(a, "exclude_numbers");
                if (Args.Has(a, "include_descriptions")) q.IncludeRawDescriptions = Args.Str(a, "include_descriptions");
                if (Args.Has(a, "exclude_descriptions")) q.ExcludeRawDescriptions = Args.Str(a, "exclude_descriptions");
                if (Args.Has(a, "include_elevations")) q.IncludeElevations = Args.Str(a, "include_elevations");
                if (Args.Bool(a, "include_all")) q.IncludeAllPoints = true;
                g.SetQuery(q);
                g.Update();
                return new D { ["group"] = Civ.Ref(c, g.ObjectId), ["existed"] = exists, ["points"] = g.PointsCount };
            });

        private static ToolDef ImportExportPoints() => WriteTool("import_export_points", "Importar o exportar puntos",
            "Importa o exporta puntos COGO en un archivo de texto con un formato de Civil 3D (p. ej. \"PNEZD (comma delimited)\"). " +
            "Con action=formats lista los formatos.", new D
            {
                ["action"] = Schema.Str("Acción", "formats", "import", "export"),
                ["file"] = Schema.Str("Ruta completa del archivo"),
                ["format"] = Schema.Str("Nombre del formato"),
                ["group"] = Schema.Str("Grupo de puntos: destino al importar, origen al exportar"),
                ["overwrite"] = Schema.Bool("Permitir reemplazar el archivo al exportar")
            }, R("action"), (c, a) =>
            {
                var formats = PointFileFormatCollection.GetPointFileFormats(c.Db);
                string action = Civ.Req(a, "action");
                if (action == "formats") return new D { ["formats"] = formats.Cast<PointFileFormat>().Select(f => f.Name).ToList() };
                string file = Civ.Req(a, "file");
                var fmt = Format(formats, Civ.Req(a, "format"));
                ObjectId group = ObjectId.Null;
                if (Args.Has(a, "group"))
                {
                    string g = Args.Str(a, "group");
                    group = action == "import" && !c.Civil.PointGroups.Contains(g) ? c.Civil.PointGroups.Add(g) : Civ.Find(c, g, "point_group");
                }
                if (action == "import")
                {
                    if (!File.Exists(file)) throw new ArgumentException("No existe el archivo " + file);
                    uint n = group.IsNull ? CogoPointCollection.ImportPoints(file, fmt) : CogoPointCollection.ImportPoints(file, fmt, group);
                    return new D { ["imported"] = n };
                }
                if (action != "export") throw new ArgumentException("Acción desconocida: " + action);
                if (File.Exists(file) && !Args.Bool(a, "overwrite")) throw new ArgumentException("El archivo ya existe. Usa overwrite=true para reemplazarlo.");
                uint m = group.IsNull ? CogoPointCollection.ExportPoints(file, fmt) : CogoPointCollection.ExportPoints(file, fmt, group);
                return new D { ["exported"] = m, ["file"] = file };
            });

        private static PointFileFormat Format(PointFileFormatCollection formats, string name) =>
            formats.Cast<PointFileFormat>().FirstOrDefault(f => string.Equals(f.Name, name, StringComparison.OrdinalIgnoreCase))
            ?? throw new ArgumentException("No existe el formato '" + name + "'. Usa action=formats.");

        // ------------------------------------------------------------------ superficies
        private static ToolDef CreateSurface() => WriteTool("create_surface", "Crear superficie",
            "Crea una superficie. type=tin (vacía o con datos en 'points', 'point_groups' o 'operations', como en edit_surface), " +
            "volume (entre base y comparison), landxml, tin_file o corridor (separa una superficie de corredor).", new D
            {
                ["name"] = Schema.Str("Nombre"),
                ["type"] = Schema.Str("Tipo (tin por defecto)", "tin", "volume", "landxml", "tin_file", "corridor"),
                ["style"] = Schema.Str("Estilo de superficie"), ["layer"] = Schema.Str("Capa"), ["description"] = Schema.Str("Descripción"),
                ["points"] = PointList("Vértices [[x, y, z], ...]"),
                ["point_groups"] = Schema.StrArr("Grupos de puntos"),
                ["operations"] = Schema.Arr(Schema.AnyObj("Operación de edit_surface"), "Datos y ediciones, en orden"),
                ["base"] = Schema.Str("Superficie base (volume)"), ["comparison"] = Schema.Str("Superficie de comparación (volume)"),
                ["file"] = Schema.Str("Archivo .xml o .tin"), ["source_surface"] = Schema.Str("Nombre de la superficie dentro del LandXML o del corredor"),
                ["corridor"] = Schema.Str("Corredor (type=corridor)")
            }, R("name"), (c, a) =>
            {
                string name = Civ.Req(a, "name");
                if (Civ.Ids(c, "surface").Any(i => Civ.NameOf(c, i) == name)) throw new ArgumentException("Ya existe la superficie '" + name + "'.");
                var style = Civ.Style(c, c.Civil.Styles.SurfaceStyles, Args.Str(a, "style"));
                ObjectId id;
                switch (Args.Str(a, "type", "tin"))
                {
                    case "tin": id = TinSurface.Create(name, style); break;
                    case "volume":
                        id = TinVolumeSurface.Create(name, Civ.Find(c, Civ.Req(a, "base"), "surface"), Civ.Find(c, Civ.Req(a, "comparison"), "surface"), style);
                        break;
                    case "landxml":
                        id = TinSurface.CreateFromLandXML(c.Db, name, Existing(a), Args.Str(a, "source_surface") ?? FirstXmlSurface(Existing(a)));
                        break;
                    case "tin_file": id = TinSurface.CreateFromTin(c.Db, Existing(a)); break;
                    case "corridor":
                        id = TinSurface.CreateFromCorridorSurface(name, CorridorSurfaceOf(Civ.Find<Corridor>(c, Civ.Req(a, "corridor"), "corridor"), Civ.Req(a, "source_surface")));
                        break;
                    default: throw new ArgumentException("Tipo de superficie desconocido.");
                }
                var s = c.Get<CivSurface>(id, true);
                if (s.Name != name) s.Name = name;
                if (Args.Has(a, "style")) s.StyleId = style;
                if (Args.Has(a, "layer")) s.LayerId = AcadUtil.EnsureLayer(c.Db, c.Tr, Args.Str(a, "layer"));
                if (Args.Has(a, "description")) s.Description = Args.Str(a, "description");
                if (s is TinSurface t)
                {
                    if (Args.Has(a, "points")) t.AddVertices(Civ.P3(Civ.Points(a, "points")));
                    foreach (var g in Args.StrList(a, "point_groups") ?? new List<string>()) t.PointGroupsDefinition.AddPointGroup(Civ.Find(c, g, "point_group"));
                    foreach (var op in Args.List(a, "operations") ?? new List<object>()) SurfaceOp(c, t, op as D);
                    if (Args.Has(a, "points") || Args.Has(a, "point_groups") || Args.Has(a, "operations")) t.Rebuild();
                }
                return SurfaceSummary(c, s);
            });

        private static string Existing(D a)
        {
            string f = Civ.Req(a, "file");
            return File.Exists(f) ? f : throw new ArgumentException("No existe el archivo " + f);
        }

        private static string FirstXmlSurface(string file)
        {
            using (var r = System.Xml.XmlReader.Create(file))
                while (r.Read())
                    if (r.NodeType == System.Xml.XmlNodeType.Element && r.LocalName == "Surface") return r.GetAttribute("name");
            throw new ArgumentException("El LandXML no contiene superficies.");
        }

        private static CorridorSurface CorridorSurfaceOf(Corridor k, string name) =>
            k.CorridorSurfaces.FirstOrDefault(x => string.Equals(x.Name, name, StringComparison.OrdinalIgnoreCase))
            ?? throw new ArgumentException("El corredor no tiene la superficie '" + name + "'. Tiene: " + string.Join(", ", k.CorridorSurfaces.SurfaceNames()));

        private static ToolDef EditSurface() => WriteTool("edit_surface", "Editar superficie",
            "Añade datos o edita una superficie TIN con una lista ordenada de operaciones {op, ...}:\n" +
            "- add_points: points [[x,y,z]] | add_point_group: group | add_point_file: file, format | add_dem: file\n" +
            "- add_breaklines: handles o points; mode standard|proximity|non_destructive; mid_ordinate, max_distance, weed_distance, weed_angle\n" +
            "- add_boundary: handles o points; mode outer|hide|show|data_clip; non_destructive, mid_ordinate\n" +
            "- add_contours: handles; mid_ordinate, max_distance, weed_distance, weed_angle\n" +
            "- add_drawing_objects: handles; mode points|blocks|texts|lines|faces\n" +
            "- raise: delta | paste: surface | delete_points: points [[x,y]] | set_elevation: points [[x,y,z]]\n" +
            "- max_triangle_length: value | simplify: percent, max_change | smooth (NNI) requiere api_call", new D
            {
                ["surface"] = Schema.Str("Superficie TIN"),
                ["operations"] = Schema.Arr(Schema.AnyObj("{op, ...}"), "Operaciones en orden"),
                ["rebuild"] = Schema.Bool("Reconstruir al final (true por defecto)")
            }, R("surface", "operations"), (c, a) =>
            {
                var s = Civ.Find<TinSurface>(c, Civ.Req(a, "surface"), "surface", true);
                foreach (var op in Args.List(a, "operations")) SurfaceOp(c, s, op as D);
                if (Args.Bool(a, "rebuild", true)) s.Rebuild();
                return SurfaceSummary(c, s);
            });

        private static void SurfaceOp(Ctx c, TinSurface s, D o)
        {
            if (o == null) throw new ArgumentException("Cada operación es un objeto {op, ...}.");
            double mid = Args.Dbl(o, "mid_ordinate", 0.1), maxD = Args.Dbl(o, "max_distance", 10), weedD = Args.Dbl(o, "weed_distance", 0),
                   weedA = Args.Dbl(o, "weed_angle", 0) / AcadUtil.Deg;
            string op = Civ.Req(o, "op"), mode = Args.Str(o, "mode");
            bool byPoints = Args.Has(o, "points");
            Func<ObjectIdCollection> ents = () => Civ.Entities(c, Args.StrList(o, "handles"));
            switch (op)
            {
                case "add_points": s.AddVertices(Civ.P3(Civ.Points(o, "points"))); break;
                case "add_point_group": s.PointGroupsDefinition.AddPointGroup(Civ.Find(c, Civ.Req(o, "group"), "point_group")); break;
                case "add_point_file": s.PointFilesDefinition.AddPointFile(Existing(o), Format(PointFileFormatCollection.GetPointFileFormats(c.Db), Civ.Req(o, "format"))); break;
                case "add_dem": s.DEMFilesDefinition.AddDEMFile(Existing(o)); break;
                case "add_breaklines":
                    {
                        var b = s.BreaklinesDefinition;
                        if (mode == "proximity") { if (byPoints) b.AddProximityBreaklines(Civ.P3(Civ.Points(o, "points")), mid); else b.AddProximityBreaklines(ents(), mid); }
                        else if (mode == "non_destructive") { if (byPoints) b.AddNonDestructiveBreaklines(Civ.P3(Civ.Points(o, "points")), mid); else b.AddNonDestructiveBreaklines(ents(), mid); }
                        else if (mode == null || mode == "standard") { if (byPoints) b.AddStandardBreaklines(Civ.P3(Civ.Points(o, "points")), mid, maxD, weedD, weedA); else b.AddStandardBreaklines(ents(), mid, maxD, weedD, weedA); }
                        else throw new ArgumentException("Modo de línea de rotura desconocido: " + mode);
                        break;
                    }
                case "add_boundary":
                    {
                        SurfaceBoundaryType t = mode == "hide" ? SurfaceBoundaryType.Hide : mode == "show" ? SurfaceBoundaryType.Show
                            : mode == "data_clip" ? SurfaceBoundaryType.DataClip : mode == null || mode == "outer" ? SurfaceBoundaryType.Outer
                            : throw new ArgumentException("Modo de contorno desconocido: " + mode);
                        bool nd = Args.Bool(o, "non_destructive");
                        if (byPoints) s.BoundariesDefinition.AddBoundaries(Civ.P2(Closed(Civ.Points(o, "points"))), mid, t, nd);
                        else s.BoundariesDefinition.AddBoundaries(ents(), mid, t, nd);
                        break;
                    }
                case "add_contours": s.ContoursDefinition.AddContours(ents(), mid, maxD, weedD, weedA); break;
                case "add_drawing_objects":
                    {
                        string desc = Args.Str(o, "description", "");
                        var def = s.DrawingObjectsDefinition;
                        switch (mode)
                        {
                            case "points": def.AddFromPoints(ents(), desc); break;
                            case "blocks": def.AddFromBlocks(ents(), desc); break;
                            case "texts": def.AddFromTexts(ents(), desc); break;
                            case "lines": def.AddFromLines(ents(), true, desc); break;
                            case "faces": def.AddFrom3DFaces(ents(), true, desc); break;
                            default: throw new ArgumentException("Indica mode: points, blocks, texts, lines o faces.");
                        }
                        break;
                    }
                case "raise": s.RaiseSurface(Args.Dbl(o, "delta")); break;
                case "paste": s.PasteSurface(Civ.Find(c, Civ.Req(o, "surface"), "surface")); break;
                case "delete_points": s.DeleteVertices(Civ.Points(o, "points").Select(p => s.FindVertexAtXY(p[0], p[1])).ToList()); break;
                case "set_elevation": foreach (var p in Civ.Points(o, "points")) s.SetVertexElevation(s.FindVertexAtXY(p[0], p[1]), p[2]); break;
                case "max_triangle_length":
                    s.BuildOptions.MaximumTriangleLength = Args.Dbl(o, "value");
                    s.BuildOptions.UseMaximumTriangleLength = true;
                    break;
                case "simplify":
                    {
                        var opt = new SurfaceSimplifyOptions(SurfaceSimplifyType.PointRemoval);
                        if (Args.Has(o, "percent")) { opt.UsePercentageToRemove = true; opt.PercentageToRemove = Args.Dbl(o, "percent"); }
                        if (Args.Has(o, "max_change")) { opt.UseMaximumChangeInElevation = true; opt.MaximumChangeInElevation = Args.Dbl(o, "max_change"); }
                        s.SimplifySurface(opt);
                        break;
                    }
                default: throw new ArgumentException("Operación desconocida: " + op);
            }
        }

        private static List<double[]> Closed(List<double[]> pts)
        {
            if (pts.Count < 3) throw new ArgumentException("El contorno necesita al menos 3 puntos.");
            var last = pts[pts.Count - 1];
            if (pts[0][0] != last[0] || pts[0][1] != last[1]) pts.Add(pts[0]);
            return pts;
        }

        private static D SurfaceSummary(Ctx c, CivSurface s)
        {
            var d = Civ.Ref(c, s.ObjectId);
            d["statistics"] = Civ.Try(() => Civ.Properties(c, s.GetGeneralProperties(), 1));
            if (s is TinSurface t)
            {
                d["terrain"] = Civ.Try(() => Civ.Properties(c, t.GetTerrainProperties(), 1));
                d["tin"] = Civ.Try(() => Civ.Properties(c, t.GetTinProperties(), 1));
            }
            if (s is TinVolumeSurface v) d["volumes"] = Civ.Try(() => Civ.Properties(c, v.GetVolumeProperties(), 1));
            d["out_of_date"] = s.IsOutOfDate;
            return d;
        }

        private static ToolDef QuerySurface() => ReadTool("query_surface", "Consultar superficie",
            "Estadísticas de una superficie (o volúmenes de una superficie de volumen). Opcional: cotas y pendientes en 'points'; " +
            "perfil a lo largo de 'line', de un objeto ('along') o de un alineamiento; volumen dentro de un 'polygon'.", new D
            {
                ["surface"] = Schema.Str("Superficie"),
                ["points"] = PointList("Puntos [[x, y], ...]"),
                ["line"] = PointList("Dos puntos [[x, y], [x, y]]"),
                ["along"] = Schema.Str("Handle de una curva (línea, polilínea) para muestrear"),
                ["alignment"] = Schema.Str("Alineamiento para muestrear"), ["interval"] = Schema.Num("Intervalo del alineamiento (20 por defecto)"),
                ["offset"] = Schema.Num("Distancia al eje (0 por defecto)"),
                ["polygon"] = PointList("Polígono [[x, y], ...]"), ["datum"] = Schema.Num("Cota de referencia para el volumen del polígono")
            }, R("surface"), (c, a) =>
            {
                var s = Civ.Find<CivSurface>(c, Civ.Req(a, "surface"), "surface");
                var d = SurfaceSummary(c, s);
                if (Args.Has(a, "points"))
                    d["points"] = Civ.Points(a, "points").Select(p =>
                    {
                        var r = new D { ["x"] = p[0], ["y"] = p[1], ["elevation"] = Civ.Try(() => s.FindElevationAtXY(p[0], p[1])) };
                        if (r["elevation"] == null) r["note"] = "fuera de la superficie";
                        else { r["slope"] = Civ.Try(() => s.FindSlopeAtXY(p[0], p[1])); r["direction_deg"] = Civ.Try(() => s.FindDirectionAtXY(p[0], p[1]) * AcadUtil.Deg); }
                        return (object)r;
                    }).ToList();
                if (Args.Has(a, "line") || Args.Has(a, "along"))
                {
                    var t = s as TinSurface ?? throw new ArgumentException("El muestreo por línea solo funciona con superficies TIN.");
                    Point3dCollection col;
                    if (Args.Has(a, "along")) col = t.SampleElevations(AcadUtil.IdFromHandle(c.Db, Args.Str(a, "along")));
                    else
                    {
                        var l = Civ.Points(a, "line");
                        if (l.Count != 2) throw new ArgumentException("'line' necesita 2 puntos.");
                        col = t.SampleElevations(AcadUtil.ToP3(l[0]), AcadUtil.ToP3(l[1]));
                    }
                    d["samples"] = col.Cast<Point3d>().Select(AcadUtil.P).ToList();
                }
                if (Args.Has(a, "alignment"))
                {
                    var al = Civ.Find<Alignment>(c, Args.Str(a, "alignment"), "alignment");
                    double off = Args.Dbl(a, "offset");
                    d["alignment_samples"] = Stations.Range(al.StartingStation, al.EndingStation, Args.Dbl(a, "interval", 20)).Select(st =>
                    {
                        double x = 0, y = 0;
                        al.PointLocation(st, off, ref x, ref y);
                        return (object)new D { ["station"] = st, ["elevation"] = Civ.Try(() => s.FindElevationAtXY(x, y)) };
                    }).ToList();
                }
                if (Args.Has(a, "polygon"))
                {
                    var pts = Closed(Civ.Points(a, "polygon"));
                    var v = Args.Has(a, "datum") ? s.GetBoundedVolumes(Civ.P3(pts), Args.Dbl(a, "datum")) : s.GetBoundedVolumes(Civ.P3(pts));
                    d["bounded_volumes"] = new D { ["cut"] = v.Cut, ["fill"] = v.Fill, ["net"] = v.Net };
                }
                return d;
            });

        private static ToolDef ExtractSurface() => WriteTool("extract_surface", "Extraer de la superficie",
            "Crea entidades de AutoCAD a partir de una superficie TIN: curvas de nivel, borde o sólido hasta una cota o profundidad.", new D
            {
                ["surface"] = Schema.Str("Superficie TIN"),
                ["what"] = Schema.Str("Qué extraer", "contours", "contour_at", "border", "solid_to_elevation", "solid_depth"),
                ["interval"] = Schema.Num("Equidistancia (contours)"), ["elevation"] = Schema.Num("Cota (contour_at, solid_to_elevation)"),
                ["depth"] = Schema.Num("Profundidad (solid_depth)"), ["layer"] = Schema.Str("Capa de lo creado")
            }, R("surface", "what"), (c, a) =>
            {
                var s = Civ.Find<TinSurface>(c, Civ.Req(a, "surface"), "surface", true);
                string layer = Args.Str(a, "layer", "0");
                AcadUtil.EnsureLayer(c.Db, c.Tr, layer);
                ObjectIdCollection ids;
                switch (Civ.Req(a, "what"))
                {
                    case "contours":
                        Civ.Req(a, "interval");
                        ids = s.ExtractContours(Args.Dbl(a, "interval")); break;
                    case "contour_at":
                        Civ.Req(a, "elevation");
                        ids = s.ExtractContoursAt(Args.Dbl(a, "elevation")); break;
                    case "border": ids = s.ExtractBorder(SurfaceExtractionSettingsType.Model); break;
                    case "solid_to_elevation":
                        Civ.Req(a, "elevation");
                        ids = s.CreateSolidsAtFixedElevation(Args.Dbl(a, "elevation"), layer, 256); break;
                    case "solid_depth":
                        Civ.Req(a, "depth");
                        ids = s.CreateSolidsAtDepth(Args.Dbl(a, "depth"), layer, 256); break;
                    default: throw new ArgumentException("Valor de 'what' desconocido.");
                }
                if (Args.Has(a, "layer"))
                    foreach (ObjectId id in ids) c.Get<Autodesk.AutoCAD.DatabaseServices.Entity>(id, true).Layer = layer;
                return new D { ["count"] = ids.Count, ["handles"] = ids.Cast<ObjectId>().Take(500).Select(AcadUtil.H).ToList() };
            });
    }
}
