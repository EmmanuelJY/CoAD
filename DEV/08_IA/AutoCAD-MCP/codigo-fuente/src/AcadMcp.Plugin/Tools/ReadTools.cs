using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using AcadMcp.Core;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;
using static AcadMcp.AcadUtil;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Application;

namespace AcadMcp
{
    /// <summary>Herramientas de solo lectura.</summary>
    internal static partial class ToolCatalog
    {
        // ------------------------------------------------------------------ drawing_info
        private static ToolDef DrawingInfo() => new ToolDef
        {
            Name = "drawing_info",
            Title = "Información del dibujo",
            ReadOnly = true,
            Description = "Resumen del dibujo activo: archivo, unidades, capa y presentación actuales, extensión, número de entidades, " +
                          "presentaciones y dibujos abiertos. Úsala primero para orientarte.",
            InputSchema = Schema.Obj(null),
            Handler = a => ToolResult.Data(AcadThread.Run(() =>
            {
                var doc = Doc();
                var db = doc.Database;
                using (doc.LockDocument())
                using (var tr = db.TransactionManager.StartTransaction())
                {
                    var bt = (BlockTable)tr.GetObject(db.BlockTableId, OpenMode.ForRead);
                    var ms = (BlockTableRecord)tr.GetObject(bt[BlockTableRecord.ModelSpace], OpenMode.ForRead);
                    int msCount = 0;
                    var byType = new Dictionary<string, int>();
                    foreach (ObjectId id in ms)
                    {
                        msCount++;
                        string t = id.ObjectClass.DxfName;
                        byType[t] = byType.TryGetValue(t, out int n) ? n + 1 : 1;
                    }
                    var layers = (LayerTable)tr.GetObject(db.LayerTableId, OpenMode.ForRead);
                    int layerCount = 0;
                    foreach (ObjectId _ in layers) layerCount++;

                    var layoutList = new List<object>();
                    foreach (var l in Layouts(db, tr))
                    {
                        if (l.ModelType) continue;
                        var btr = (BlockTableRecord)tr.GetObject(l.BlockTableRecordId, OpenMode.ForRead);
                        int c = 0; foreach (ObjectId _ in btr) c++;
                        layoutList.Add(new Dictionary<string, object> { ["name"] = l.LayoutName, ["tab"] = l.TabOrder, ["entities"] = c });
                    }

                    object extents = null;
                    try
                    {
                        if (db.Extmax.X > db.Extmin.X)
                            extents = new[] { R(db.Extmin.X), R(db.Extmin.Y), R(db.Extmax.X), R(db.Extmax.Y) };
                    }
                    catch { }

                    var docs = new List<object>();
                    foreach (Document d in AcApp.DocumentManager) docs.Add(d.Name);

                    // Importante: leer todo ANTES de Commit(). Usar la transacción después de cerrarla
                    // provoca una AccessViolation que cierra AutoCAD (error de la versión 1.0.0).
                    string currentLayer = ((LayerTableRecord)tr.GetObject(db.Clayer, OpenMode.ForRead)).Name;
                    tr.Commit();
                    return new Dictionary<string, object>
                    {
                        ["name"] = doc.Name,
                        ["file"] = db.Filename,
                        ["modified"] = Convert.ToInt32(AcApp.GetSystemVariable("DBMOD")) != 0,
                        ["autocad_version"] = AcApp.Version.ToString(),
                        ["product"] = Convert.ToString(AcApp.GetSystemVariable("PRODUCT")),
                        ["insunits"] = db.Insunits.ToString(),
                        ["lunits"] = db.Lunits,
                        ["luprec"] = db.Luprec,
                        ["current_layer"] = currentLayer,
                        ["current_layout"] = LayoutManager.Current.CurrentLayout,
                        ["in_model_space"] = db.TileMode,
                        ["model_extents"] = extents,
                        ["model_entities"] = msCount,
                        ["model_entities_by_type"] = byType.OrderByDescending(kv => kv.Value).ToDictionary(kv => kv.Key, kv => (object)kv.Value),
                        ["layers"] = layerCount,
                        ["layouts"] = layoutList,
                        ["open_documents"] = docs
                    };
                }
            }))
        };

        // ------------------------------------------------------------------ list_layers
        private static ToolDef ListLayers() => new ToolDef
        {
            Name = "list_layers",
            Title = "Listar capas",
            ReadOnly = true,
            Description = "Lista las capas con color, tipo de línea, grosor y estado (encendida, inutilizada, bloqueada, imprimible). " +
                          "Con count_entities=true añade cuántas entidades tiene cada capa (modelo y presentaciones).",
            InputSchema = Schema.Obj(new Dictionary<string, object>
            {
                ["filter"] = Schema.Str("Comodín para filtrar nombres, p. ej. \"PGR*\" o \"*EJE*,*TN*\""),
                ["count_entities"] = Schema.Bool("Contar entidades por capa (más lento en dibujos grandes)")
            }),
            Handler = a => ToolResult.Data(AcadThread.Run(() =>
            {
                var doc = Doc();
                var db = doc.Database;
                var rx = Wildcards(Args.StrList(a, "filter"));
                bool count = Args.Bool(a, "count_entities");
                using (doc.LockDocument())
                using (var tr = db.TransactionManager.StartTransaction())
                {
                    var counts = new Dictionary<ObjectId, int>();
                    if (count)
                    {
                        foreach (var l in Layouts(db, tr))
                        {
                            var btr = (BlockTableRecord)tr.GetObject(l.BlockTableRecordId, OpenMode.ForRead);
                            foreach (ObjectId id in btr)
                            {
                                var e = tr.GetObject(id, OpenMode.ForRead) as Entity;
                                if (e == null) continue;
                                counts[e.LayerId] = counts.TryGetValue(e.LayerId, out int n) ? n + 1 : 1;
                            }
                        }
                    }
                    var list = new List<object>();
                    var lt = (LayerTable)tr.GetObject(db.LayerTableId, OpenMode.ForRead);
                    foreach (ObjectId id in lt)
                    {
                        var rec = (LayerTableRecord)tr.GetObject(id, OpenMode.ForRead);
                        if (rx != null && !rx.IsMatch(rec.Name)) continue;
                        var d = new Dictionary<string, object>
                        {
                            ["name"] = rec.Name,
                            ["color"] = ColorToJson(rec.Color),
                            ["linetype"] = LinetypeName(tr, rec.LinetypeObjectId),
                            ["lineweight"] = (int)rec.LineWeight,
                            ["on"] = !rec.IsOff,
                            ["frozen"] = rec.IsFrozen,
                            ["locked"] = rec.IsLocked,
                            ["plot"] = rec.IsPlottable
                        };
                        if (!string.IsNullOrEmpty(rec.Description)) d["description"] = rec.Description;
                        if (rec.IsDependent) d["xref"] = true;
                        if (id == db.Clayer) d["current"] = true;
                        if (count) d["entities"] = counts.TryGetValue(id, out int n) ? n : 0;
                        list.Add(d);
                    }
                    tr.Commit();
                    return new Dictionary<string, object> { ["count"] = list.Count, ["layers"] = list };
                }
            }))
        };

        // ------------------------------------------------------------------ query_entities
        private static readonly Dictionary<string, string[]> TypeAliases = new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase)
        {
            ["polyline"] = new[] { "LWPOLYLINE", "POLYLINE" },
            ["polilinea"] = new[] { "LWPOLYLINE", "POLYLINE" },
            ["text"] = new[] { "TEXT", "MTEXT" },
            ["texto"] = new[] { "TEXT", "MTEXT" },
            ["block"] = new[] { "INSERT" },
            ["bloque"] = new[] { "INSERT" },
            ["dimension"] = new[] { "DIMENSION", "ARC_DIMENSION", "LARGE_RADIAL_DIMENSION" },
            ["cota"] = new[] { "DIMENSION", "ARC_DIMENSION", "LARGE_RADIAL_DIMENSION" },
            ["hatch"] = new[] { "HATCH" },
            ["sombreado"] = new[] { "HATCH" }
        };

        private static Regex TypeFilter(List<string> types)
        {
            if (types == null || types.Count == 0) return null;
            var expanded = new List<string>();
            foreach (var t in types)
                if (TypeAliases.TryGetValue(t, out var al)) expanded.AddRange(al); else expanded.Add(t);
            return Wildcards(expanded);
        }

        private static ToolDef QueryEntities() => new ToolDef
        {
            Name = "query_entities",
            Title = "Buscar entidades",
            ReadOnly = true,
            Description = "Busca entidades con filtros combinables y devuelve handle, tipo, capa y datos clave (texto, coordenadas, longitud, área...). " +
                          "También devuelve totales: cantidad por tipo y por capa, suma de longitudes y de áreas. " +
                          "detail: 'handles' (solo handles), 'summary' (por defecto) o 'full' (vértices, atributos, bucles, extensión).",
            InputSchema = Schema.Obj(new Dictionary<string, object>
            {
                ["space"] = Schema.Str("'model' (por defecto), 'current', 'paper', 'all' o nombre(s) de presentación con comodines"),
                ["types"] = Schema.StrArr("Tipos DXF: LWPOLYLINE, POLYLINE, LINE, ARC, CIRCLE, TEXT, MTEXT, INSERT, HATCH, REGION, DIMENSION, POINT, SPLINE, VIEWPORT... Alias: polyline, text, block, dimension, hatch"),
                ["layers"] = Schema.StrArr("Capas, admite comodines (* ?)"),
                ["window"] = Schema.Arr(new Dictionary<string, object> { ["type"] = "number" }, "Ventana [minX, minY, maxX, maxY]"),
                ["window_mode"] = Schema.Str("'crossing' (toca la ventana, por defecto) o 'inside' (completamente dentro)", "crossing", "inside"),
                ["text"] = Schema.Str("Texto contenido (sin distinguir mayúsculas) en TEXT, MTEXT, atributos o cotas"),
                ["text_regex"] = Schema.Str("Expresión regular para el texto"),
                ["blocks"] = Schema.StrArr("Nombres de bloque (efectivos, también dinámicos), con comodines"),
                ["closed"] = Schema.Bool("Solo curvas cerradas (true) o abiertas (false)"),
                ["color"] = Schema.Any("Color exacto: índice ACI, 'bylayer' o '#RRGGBB'"),
                ["min_length"] = Schema.Num("Longitud mínima (curvas)"),
                ["max_length"] = Schema.Num("Longitud máxima (curvas)"),
                ["detail"] = Schema.Str("Nivel de detalle", "handles", "summary", "full"),
                ["limit"] = Schema.Int("Máximo de resultados (por defecto 200, máximo 5000)"),
                ["offset"] = Schema.Int("Saltar los primeros N resultados (paginación)")
            }),
            Handler = a => ToolResult.Data(AcadThread.Run(() => RunQuery(a), 120000))
        };

        private static object RunQuery(Dictionary<string, object> a)
        {
            var doc = Doc();
            var db = doc.Database;
            var typeRx = TypeFilter(Args.StrList(a, "types"));
            var layerRx = Wildcards(Args.StrList(a, "layers"));
            var blockRx = Wildcards(Args.StrList(a, "blocks"));
            string text = Args.Str(a, "text");
            Regex textRx = Args.Has(a, "text_regex") ? new Regex(Args.Str(a, "text_regex"), RegexOptions.IgnoreCase) : null;
            bool? closed = Args.Has(a, "closed") ? Args.Bool(a, "closed") : (bool?)null;
            double minLen = Args.Dbl(a, "min_length", double.NaN), maxLen = Args.Dbl(a, "max_length", double.NaN);
            string detail = (Args.Str(a, "detail", "summary") ?? "summary").ToLowerInvariant();
            int limit = Math.Max(1, Math.Min(5000, Args.Int(a, "limit", 200)));
            int offset = Math.Max(0, Args.Int(a, "offset", 0));
            object colorFilter = Args.Has(a, "color") ? ColorToJson(ParseColor(Args.Get(a, "color"))) : null;

            double[] win = null;
            var w = Args.List(a, "window");
            if (w != null && w.Count == 4)
            {
                win = w.Select(o => Args.ToDouble(o, 0)).ToArray();
                if (win[0] > win[2]) { var t = win[0]; win[0] = win[2]; win[2] = t; }
                if (win[1] > win[3]) { var t = win[1]; win[1] = win[3]; win[3] = t; }
            }
            bool inside = Args.Str(a, "window_mode", "crossing") == "inside";
            bool needText = text != null || textRx != null;

            var items = new List<object>();
            var byType = new Dictionary<string, int>();
            var byLayer = new Dictionary<string, int>();
            double sumLen = 0, sumArea = 0;
            int matched = 0;

            using (doc.LockDocument())
            using (var tr = db.TransactionManager.StartTransaction())
            {
                foreach (var space in ResolveSpaces(db, tr, Args.Str(a, "space")))
                {
                    var btr = (BlockTableRecord)tr.GetObject(space.BlockId, OpenMode.ForRead);
                    foreach (ObjectId id in btr)
                    {
                        string dxf = id.ObjectClass.DxfName;
                        if (typeRx != null && !typeRx.IsMatch(dxf)) continue;
                        var e = tr.GetObject(id, OpenMode.ForRead) as Entity;
                        if (e == null) continue;
                        if (layerRx != null && !layerRx.IsMatch(e.Layer)) continue;
                        if (colorFilter != null && !colorFilter.Equals(ColorToJson(e.Color))) continue;

                        if (blockRx != null)
                        {
                            if (!(e is BlockReference br0) || !blockRx.IsMatch(EntityInfo.EffectiveBlockName(br0, tr))) continue;
                        }
                        if (closed.HasValue)
                        {
                            if (!(e is Curve cv) || cv.Closed != closed.Value) continue;
                        }
                        double? len = null;
                        if (!double.IsNaN(minLen) || !double.IsNaN(maxLen))
                        {
                            len = EntityInfo.Length(e);
                            if (!len.HasValue) continue;
                            if (!double.IsNaN(minLen) && len.Value < minLen) continue;
                            if (!double.IsNaN(maxLen) && len.Value > maxLen) continue;
                        }
                        if (needText && !TextMatches(e, tr, text, textRx)) continue;
                        if (win != null)
                        {
                            if (!TryExtents(e, out var ext)) continue;
                            bool ok = inside
                                ? ext.MinPoint.X >= win[0] && ext.MinPoint.Y >= win[1] && ext.MaxPoint.X <= win[2] && ext.MaxPoint.Y <= win[3]
                                : ext.MaxPoint.X >= win[0] && ext.MaxPoint.Y >= win[1] && ext.MinPoint.X <= win[2] && ext.MinPoint.Y <= win[3];
                            if (!ok) continue;
                        }

                        matched++;
                        byType[dxf] = byType.TryGetValue(dxf, out int nt) ? nt + 1 : 1;
                        byLayer[e.Layer] = byLayer.TryGetValue(e.Layer, out int nl) ? nl + 1 : 1;
                        var l2 = len ?? EntityInfo.Length(e);
                        if (l2.HasValue) sumLen += l2.Value;
                        var ar = EntityInfo.Area(e);
                        if (ar.HasValue) sumArea += ar.Value;

                        if (matched <= offset || items.Count >= limit) continue;
                        if (detail == "handles") items.Add(H(id));
                        else
                        {
                            var info = EntityInfo.Describe(e, tr, detail == "full");
                            if (space.Name != "Model") info["space"] = space.Name;
                            items.Add(info);
                        }
                    }
                }
                tr.Commit();
            }

            var result = new Dictionary<string, object>
            {
                ["total"] = matched,
                ["returned"] = items.Count,
                ["by_type"] = byType.ToDictionary(kv => kv.Key, kv => (object)kv.Value),
                ["by_layer"] = byLayer.OrderByDescending(kv => kv.Value).Take(100).ToDictionary(kv => kv.Key, kv => (object)kv.Value),
                ["sum_length"] = R(sumLen),
                ["sum_area"] = R(sumArea),
                ["entities"] = items
            };
            if (matched > offset + items.Count)
                result["next_offset"] = offset + items.Count;
            return result;
        }

        private static bool TextMatches(Entity e, Transaction tr, string text, Regex rx)
        {
            var candidates = new List<string>();
            var t = EntityInfo.PlainText(e, tr);
            if (t != null) candidates.Add(t);
            if (e is BlockReference br)
                foreach (ObjectId aId in br.AttributeCollection)
                    candidates.Add(((AttributeReference)tr.GetObject(aId, OpenMode.ForRead)).TextString);
            if (e is MLeader ml)
                try { if (ml.MText != null) candidates.Add(ml.MText.Text); } catch { }
            foreach (var c in candidates)
            {
                if (c == null) continue;
                if (text != null && c.IndexOf(text, StringComparison.OrdinalIgnoreCase) < 0) continue;
                if (rx != null && !rx.IsMatch(c)) continue;
                return true;
            }
            return false;
        }

        // ------------------------------------------------------------------ get_entities
        private static ToolDef GetEntities() => new ToolDef
        {
            Name = "get_entities",
            Title = "Detalle de entidades",
            ReadOnly = true,
            Description = "Devuelve todos los datos de las entidades indicadas por handle: vértices con bulge, atributos, propiedades dinámicas, " +
                          "bucles de sombreado, celdas de tablas, XData y extensión.",
            InputSchema = Schema.Obj(new Dictionary<string, object>
            {
                ["handles"] = Schema.StrArr("Handles de las entidades")
            }, "handles"),
            Handler = a => ToolResult.Data(AcadThread.Run(() =>
            {
                var doc = Doc();
                var db = doc.Database;
                var list = new List<object>();
                using (doc.LockDocument())
                using (var tr = db.TransactionManager.StartTransaction())
                {
                    foreach (var h in Args.StrList(a, "handles") ?? new List<string>())
                    {
                        try
                        {
                            var e = tr.GetObject(IdFromHandle(db, h), OpenMode.ForRead) as Entity;
                            list.Add(e != null ? (object)EntityInfo.Describe(e, tr, true)
                                               : new Dictionary<string, object> { ["handle"] = h, ["error"] = "No es una entidad gráfica" });
                        }
                        catch (System.Exception ex) { list.Add(new Dictionary<string, object> { ["handle"] = h, ["error"] = ex.Message }); }
                    }
                    tr.Commit();
                }
                return new Dictionary<string, object> { ["entities"] = list };
            }))
        };

        // ------------------------------------------------------------------ list_blocks
        private static ToolDef ListBlocks() => new ToolDef
        {
            Name = "list_blocks",
            Title = "Listar bloques",
            ReadOnly = true,
            Description = "Lista las definiciones de bloque con su número de inserciones, atributos (etiquetas) y si son dinámicos o referencias externas.",
            InputSchema = Schema.Obj(new Dictionary<string, object>
            {
                ["filter"] = Schema.Str("Comodín para el nombre"),
                ["include_anonymous"] = Schema.Bool("Incluir bloques anónimos (*U, *D...)")
            }),
            Handler = a => ToolResult.Data(AcadThread.Run(() =>
            {
                var doc = Doc();
                var db = doc.Database;
                var rx = Wildcards(Args.StrList(a, "filter"));
                bool anon = Args.Bool(a, "include_anonymous");
                var list = new List<object>();
                using (doc.LockDocument())
                using (var tr = db.TransactionManager.StartTransaction())
                {
                    var bt = (BlockTable)tr.GetObject(db.BlockTableId, OpenMode.ForRead);
                    foreach (ObjectId id in bt)
                    {
                        var btr = (BlockTableRecord)tr.GetObject(id, OpenMode.ForRead);
                        if (btr.IsLayout) continue;
                        if (btr.IsAnonymous && !anon) continue;
                        if (rx != null && !rx.IsMatch(btr.Name)) continue;
                        int refs = btr.GetBlockReferenceIds(true, false).Count;
                        if (btr.IsDynamicBlock)
                            foreach (ObjectId anonId in btr.GetAnonymousBlockIds())
                                refs += ((BlockTableRecord)tr.GetObject(anonId, OpenMode.ForRead)).GetBlockReferenceIds(true, false).Count;
                        var tags = new List<object>();
                        if (btr.HasAttributeDefinitions)
                            foreach (ObjectId eid in btr)
                                if (tr.GetObject(eid, OpenMode.ForRead) is AttributeDefinition ad && !ad.Constant) tags.Add(ad.Tag);
                        var d = new Dictionary<string, object> { ["name"] = btr.Name, ["references"] = refs };
                        if (tags.Count > 0) d["attributes"] = tags;
                        if (btr.IsDynamicBlock) d["dynamic"] = true;
                        if (btr.IsFromExternalReference) d["xref"] = btr.PathName;
                        if (!string.IsNullOrEmpty(btr.Comments)) d["description"] = btr.Comments;
                        list.Add(d);
                    }
                    tr.Commit();
                }
                return new Dictionary<string, object> { ["count"] = list.Count, ["blocks"] = list };
            }))
        };

        // ------------------------------------------------------------------ list_layouts
        private static ToolDef ListLayouts() => new ToolDef
        {
            Name = "list_layouts",
            Title = "Listar presentaciones",
            ReadOnly = true,
            Description = "Lista las presentaciones (layouts) en orden de pestaña con su configuración de trazado y sus ventanas gráficas " +
                          "(centro, tamaño, escala 1:X, centro y altura de vista, giro, bloqueo, capas inutilizadas).",
            InputSchema = Schema.Obj(new Dictionary<string, object>
            {
                ["filter"] = Schema.Str("Comodín para el nombre de la presentación"),
                ["include_viewports"] = Schema.Bool("Incluir ventanas gráficas (por defecto true)"),
                ["frozen_layer_names"] = Schema.Bool("Incluir nombres de capas inutilizadas en cada ventana")
            }),
            Handler = a => ToolResult.Data(AcadThread.Run(() =>
            {
                var doc = Doc();
                var db = doc.Database;
                var rx = Wildcards(Args.StrList(a, "filter"));
                bool vps = Args.Bool(a, "include_viewports", true);
                bool frozenNames = Args.Bool(a, "frozen_layer_names");
                var list = new List<object>();
                string current = LayoutManager.Current.CurrentLayout;
                using (doc.LockDocument())
                using (var tr = db.TransactionManager.StartTransaction())
                {
                    foreach (var l in Layouts(db, tr))
                    {
                        if (l.ModelType) continue;
                        if (rx != null && !rx.IsMatch(l.LayoutName)) continue;
                        var d = new Dictionary<string, object>
                        {
                            ["name"] = l.LayoutName,
                            ["tab"] = l.TabOrder,
                            ["plotter"] = l.PlotConfigurationName,
                            ["paper"] = l.CanonicalMediaName,
                            ["plot_style"] = l.CurrentStyleSheet,
                            ["paper_size"] = new[] { R(l.PlotPaperSize.X), R(l.PlotPaperSize.Y) }
                        };
                        if (l.LayoutName == current) d["current"] = true;
                        if (vps)
                        {
                            var vpList = new List<object>();
                            var btr = (BlockTableRecord)tr.GetObject(l.BlockTableRecordId, OpenMode.ForRead);
                            bool first = true;
                            foreach (ObjectId id in btr)
                            {
                                if (id.ObjectClass.DxfName != "VIEWPORT") continue;
                                var vp = (Viewport)tr.GetObject(id, OpenMode.ForRead);
                                if (first) { first = false; continue; } // la primera es la ventana de la propia hoja
                                var vd = EntityInfo.Describe(vp, tr, false);
                                vd.Remove("type");
                                var frozen = vp.GetFrozenLayers();
                                vd["frozen_layers"] = frozen.Count;
                                if (frozenNames && frozen.Count > 0)
                                {
                                    var names = new List<object>();
                                    foreach (ObjectId lid in frozen) names.Add(((LayerTableRecord)tr.GetObject(lid, OpenMode.ForRead)).Name);
                                    vd["frozen_layer_names"] = names;
                                }
                                if (!vp.NonRectClipEntityId.IsNull) vd["clip_handle"] = H(vp.NonRectClipEntityId);
                                vpList.Add(vd);
                            }
                            d["viewports"] = vpList;
                        }
                        list.Add(d);
                    }
                    tr.Commit();
                }
                return new Dictionary<string, object> { ["current"] = current, ["count"] = list.Count, ["layouts"] = list };
            }))
        };
    }
}
