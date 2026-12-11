using System;
using System.Collections.Generic;
using System.Linq;
using AcadMcp.Core;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using static AcadMcp.AcadUtil;

namespace AcadMcp
{
    /// <summary>Herramientas que crean o modifican el dibujo.</summary>
    internal static partial class ToolCatalog
    {
        // ------------------------------------------------------------------ create_entities
        private static ToolDef CreateEntities() => new ToolDef
        {
            Name = "create_entities",
            Title = "Crear entidades",
            Description =
                "Crea varias entidades en una sola operación (se deshace con un solo U). Cada elemento de 'entities' tiene 'type' y sus datos:\n" +
                "- line: start, end\n" +
                "- polyline: points [[x,y] o [x,y,bulge], ...], closed, elevation, width\n" +
                "- circle: center, radius | arc: center, radius, start_angle, end_angle (grados)\n" +
                "- text: position, text, height, rotation, style, justify (left|center|right|middle|tl|tc|tr|ml|mc|mr|bl|bc|br), width_factor\n" +
                "- mtext: position, text, height, width, rotation, attachment (tl|tc|tr|ml|mc|mr|bl|bc|br), style\n" +
                "- point: position\n" +
                "- block: name, position, scale (número o [x,y,z]), rotation, attributes {ETIQUETA: valor}, dynamic_properties {nombre: valor}\n" +
                "- hatch: boundary_handles [handles de contornos cerrados; usa \"$0\", \"$1\"... para entidades creadas antes en esta misma llamada], " +
                "pattern (p. ej. SOLID, ANSI31, AR-SAND), scale, angle, associative (true por defecto)\n" +
                "Propiedades comunes opcionales: layer (se crea si no existe), color, linetype, linetype_scale. " +
                "Devuelve los handles creados en el mismo orden.",
            InputSchema = Schema.Obj(new Dictionary<string, object>
            {
                ["space"] = Schema.Str("'model' (por defecto), 'current' o nombre de presentación"),
                ["entities"] = Schema.Arr(Schema.AnyObj("Entidad a crear"), "Lista de entidades")
            }, "entities"),
            Handler = a => ToolResult.Data(AcadThread.Run(() =>
            {
                var doc = Doc();
                var db = doc.Database;
                var specs = Args.List(a, "entities") ?? new List<object>();
                var created = new List<object>();
                var handles = new List<string>();
                using (doc.LockDocument())
                using (var tr = db.TransactionManager.StartTransaction())
                {
                    var space = ResolveSpaces(db, tr, Args.Str(a, "space", "model"))[0];
                    var btr = (BlockTableRecord)tr.GetObject(space.BlockId, OpenMode.ForWrite);
                    for (int i = 0; i < specs.Count; i++)
                    {
                        var s = specs[i] as Dictionary<string, object>;
                        if (s == null) throw new ArgumentException("entities[" + i + "] no es un objeto");
                        try
                        {
                            var ent = CreateOne(db, tr, btr, s, handles);
                            handles.Add(H(ent.ObjectId));
                            created.Add(new Dictionary<string, object> { ["index"] = i, ["handle"] = H(ent.ObjectId), ["type"] = ent.GetRXClass().DxfName });
                        }
                        catch (System.Exception ex)
                        {
                            throw new InvalidOperationException("entities[" + i + "] (" + Args.Str(s, "type") + "): " + ex.Message +
                                                                ". No se creó nada.", ex);
                        }
                    }
                    tr.Commit();
                }
                return new Dictionary<string, object> { ["created"] = created };
            }))
        };

        private static Entity CreateOne(Database db, Transaction tr, BlockTableRecord btr, Dictionary<string, object> s, List<string> createdHandles)
        {
            string type = (Args.Str(s, "type") ?? "").Trim().ToLowerInvariant();
            Entity ent;
            switch (type)
            {
                case "line":
                case "linea":
                    ent = new Line(ReqPoint(s, "start"), ReqPoint(s, "end"));
                    break;

                case "polyline":
                case "lwpolyline":
                case "polilinea":
                    {
                        var pts = Args.List(s, "points") ?? Args.List(s, "vertices");
                        if (pts == null || pts.Count < 2) throw new ArgumentException("polyline necesita al menos 2 puntos en 'points'");
                        var pl = new Polyline(pts.Count);
                        for (int i = 0; i < pts.Count; i++)
                        {
                            var l = pts[i] as List<object>;
                            var p = Args.Point(pts[i]) ?? throw new ArgumentException("Punto inválido en points[" + i + "]");
                            double bulge = l != null && l.Count >= 3 ? Args.ToDouble(l[2], 0) : 0;
                            pl.AddVertexAt(i, new Point2d(p[0], p[1]), bulge, 0, 0);
                        }
                        pl.Closed = Args.Bool(s, "closed");
                        if (Args.Has(s, "elevation")) pl.Elevation = Args.Dbl(s, "elevation");
                        if (Args.Has(s, "width")) pl.ConstantWidth = Args.Dbl(s, "width");
                        ent = pl;
                        break;
                    }

                case "circle":
                case "circulo":
                    ent = new Circle(ReqPoint(s, "center"), Vector3d.ZAxis, Args.Dbl(s, "radius", 1));
                    break;

                case "arc":
                case "arco":
                    ent = new Arc(ReqPoint(s, "center"), Args.Dbl(s, "radius", 1),
                                  Args.Dbl(s, "start_angle") / Deg, Args.Dbl(s, "end_angle", 90) / Deg);
                    break;

                case "point":
                case "punto":
                    ent = new DBPoint(ReqPoint(s, "position"));
                    break;

                case "text":
                case "texto":
                    {
                        var t = new DBText();
                        t.SetDatabaseDefaults(db);
                        t.TextString = Args.Str(s, "text", "");
                        t.Height = Args.Dbl(s, "height", db.Textsize);
                        t.Rotation = Args.Dbl(s, "rotation") / Deg;
                        if (Args.Has(s, "style")) t.TextStyleId = TextStyle(db, tr, Args.Str(s, "style"));
                        if (Args.Has(s, "width_factor")) t.WidthFactor = Args.Dbl(s, "width_factor", 1);
                        var pos = ReqPoint(s, "position");
                        t.Position = pos;
                        ApplyJustify(t, Args.Str(s, "justify", "left"), pos);
                        ent = t;
                        break;
                    }

                case "mtext":
                    {
                        var m = new MText();
                        m.SetDatabaseDefaults(db);
                        m.Contents = Args.Str(s, "text", "");
                        m.Location = ReqPoint(s, "position");
                        m.TextHeight = Args.Dbl(s, "height", db.Textsize);
                        if (Args.Has(s, "width")) m.Width = Args.Dbl(s, "width");
                        m.Rotation = Args.Dbl(s, "rotation") / Deg;
                        if (Args.Has(s, "style")) m.TextStyleId = TextStyle(db, tr, Args.Str(s, "style"));
                        m.Attachment = ParseAttachment(Args.Str(s, "attachment", "tl"));
                        ent = m;
                        break;
                    }

                case "block":
                case "insert":
                case "bloque":
                    return CreateBlockRef(db, tr, btr, s);

                case "hatch":
                case "sombreado":
                    return CreateHatch(db, tr, btr, s, createdHandles);

                default:
                    throw new ArgumentException("Tipo no soportado: '" + type + "'. Use line, polyline, circle, arc, text, mtext, point, block o hatch.");
            }

            // Los textos ya recibieron SetDatabaseDefaults antes de fijar estilo y altura (repetirlo los reiniciaría).
            if (!(ent is DBText) && !(ent is MText)) ent.SetDatabaseDefaults(db);
            ApplyCommon(db, tr, ent, s);
            btr.AppendEntity(ent);
            tr.AddNewlyCreatedDBObject(ent, true);
            if (ent is DBText dt && (dt.HorizontalMode != TextHorizontalMode.TextLeft || dt.VerticalMode != TextVerticalMode.TextBase))
                dt.AdjustAlignment(db);
            return ent;
        }

        private static void ApplyCommon(Database db, Transaction tr, Entity ent, Dictionary<string, object> s)
        {
            if (Args.Has(s, "layer")) ent.LayerId = EnsureLayer(db, tr, Args.Str(s, "layer"));
            if (Args.Has(s, "color")) ent.Color = ParseColor(Args.Get(s, "color"));
            if (Args.Has(s, "linetype"))
            {
                string lt = Args.Str(s, "linetype");
                if (lt.Equals("bylayer", StringComparison.OrdinalIgnoreCase) || lt.Equals("byblock", StringComparison.OrdinalIgnoreCase)) ent.Linetype = lt.ToUpperInvariant();
                else ent.LinetypeId = EnsureLinetype(db, tr, lt);
            }
            if (Args.Has(s, "linetype_scale")) ent.LinetypeScale = Args.Dbl(s, "linetype_scale", 1);
            if (Args.Has(s, "lineweight")) ent.LineWeight = (LineWeight)Args.Int(s, "lineweight", -1);
        }

        private static void ApplyJustify(DBText t, string justify, Point3d pos)
        {
            justify = (justify ?? "left").ToLowerInvariant();
            TextHorizontalMode h; TextVerticalMode v;
            switch (justify)
            {
                case "left": case "l": return;
                case "center": case "c": h = TextHorizontalMode.TextCenter; v = TextVerticalMode.TextBase; break;
                case "right": case "r": h = TextHorizontalMode.TextRight; v = TextVerticalMode.TextBase; break;
                case "middle": case "m": h = TextHorizontalMode.TextMid; v = TextVerticalMode.TextBase; break;
                case "tl": h = TextHorizontalMode.TextLeft; v = TextVerticalMode.TextTop; break;
                case "tc": h = TextHorizontalMode.TextCenter; v = TextVerticalMode.TextTop; break;
                case "tr": h = TextHorizontalMode.TextRight; v = TextVerticalMode.TextTop; break;
                case "ml": h = TextHorizontalMode.TextLeft; v = TextVerticalMode.TextVerticalMid; break;
                case "mc": h = TextHorizontalMode.TextCenter; v = TextVerticalMode.TextVerticalMid; break;
                case "mr": h = TextHorizontalMode.TextRight; v = TextVerticalMode.TextVerticalMid; break;
                case "bl": h = TextHorizontalMode.TextLeft; v = TextVerticalMode.TextBottom; break;
                case "bc": h = TextHorizontalMode.TextCenter; v = TextVerticalMode.TextBottom; break;
                case "br": h = TextHorizontalMode.TextRight; v = TextVerticalMode.TextBottom; break;
                default: throw new ArgumentException("justify no reconocido: " + justify);
            }
            t.HorizontalMode = h;
            t.VerticalMode = v;
            t.AlignmentPoint = pos;
        }

        private static AttachmentPoint ParseAttachment(string s)
        {
            switch ((s ?? "tl").ToLowerInvariant())
            {
                case "tl": return AttachmentPoint.TopLeft;
                case "tc": return AttachmentPoint.TopCenter;
                case "tr": return AttachmentPoint.TopRight;
                case "ml": return AttachmentPoint.MiddleLeft;
                case "mc": return AttachmentPoint.MiddleCenter;
                case "mr": return AttachmentPoint.MiddleRight;
                case "bl": return AttachmentPoint.BottomLeft;
                case "bc": return AttachmentPoint.BottomCenter;
                case "br": return AttachmentPoint.BottomRight;
                default: throw new ArgumentException("attachment no reconocido: " + s);
            }
        }

        private static Entity CreateBlockRef(Database db, Transaction tr, BlockTableRecord owner, Dictionary<string, object> s)
        {
            string name = Args.Str(s, "name") ?? Args.Str(s, "block");
            var bt = (BlockTable)tr.GetObject(db.BlockTableId, OpenMode.ForRead);
            if (name == null || !bt.Has(name)) throw new ArgumentException("No existe el bloque '" + name + "' en el dibujo.");
            var defId = bt[name];
            var br = new BlockReference(ReqPoint(s, "position"), defId);
            br.SetDatabaseDefaults(db);
            var scaleObj = Args.Get(s, "scale");
            if (scaleObj is List<object> sl && sl.Count >= 2)
                br.ScaleFactors = new Scale3d(Args.ToDouble(sl[0], 1), Args.ToDouble(sl[1], 1), sl.Count > 2 ? Args.ToDouble(sl[2], 1) : 1);
            else if (scaleObj != null)
            {
                double f = Args.ToDouble(scaleObj, 1);
                br.ScaleFactors = new Scale3d(f, f, f);
            }
            br.Rotation = Args.Dbl(s, "rotation") / Deg;
            ApplyCommon(db, tr, br, s);
            owner.AppendEntity(br);
            tr.AddNewlyCreatedDBObject(br, true);

            var values = Args.Dict(s, "attributes") ?? new Dictionary<string, object>();
            var def = (BlockTableRecord)tr.GetObject(defId, OpenMode.ForRead);
            if (def.HasAttributeDefinitions)
            {
                foreach (ObjectId id in def)
                {
                    if (!(tr.GetObject(id, OpenMode.ForRead) is AttributeDefinition ad) || ad.Constant) continue;
                    var ar = new AttributeReference();
                    ar.SetAttributeFromBlock(ad, br.BlockTransform);
                    var match = values.Keys.FirstOrDefault(k => k.Equals(ad.Tag, StringComparison.OrdinalIgnoreCase));
                    ar.TextString = match != null ? Convert.ToString(values[match], System.Globalization.CultureInfo.InvariantCulture) : ad.TextString;
                    br.AttributeCollection.AppendAttribute(ar);
                    tr.AddNewlyCreatedDBObject(ar, true);
                    if (!ad.IsMTextAttributeDefinition && (ad.HorizontalMode != TextHorizontalMode.TextLeft || ad.VerticalMode != TextVerticalMode.TextBase))
                        ar.AdjustAlignment(db);
                }
            }
            SetDynamicProps(br, Args.Dict(s, "dynamic_properties"));
            return br;
        }

        private static void SetDynamicProps(BlockReference br, Dictionary<string, object> props)
        {
            if (props == null || props.Count == 0) return;
            if (!br.IsDynamicBlock) throw new ArgumentException("El bloque no es dinámico");
            foreach (DynamicBlockReferenceProperty p in br.DynamicBlockReferencePropertyCollection)
            {
                var key = props.Keys.FirstOrDefault(k => k.Equals(p.PropertyName, StringComparison.OrdinalIgnoreCase));
                if (key == null || p.ReadOnly) continue;
                object v = props[key];
                // Los ángulos dinámicos se guardan en radianes; aceptamos grados si el nombre sugiere ángulo.
                if (p.UnitsType == DynamicBlockReferencePropertyUnitsType.Angular) v = Args.ToDouble(v, 0) / Deg;
                p.Value = CoerceLike(p.Value, v);
            }
        }

        private static Entity CreateHatch(Database db, Transaction tr, BlockTableRecord owner, Dictionary<string, object> s, List<string> createdHandles)
        {
            var boundary = new ObjectIdCollection();
            foreach (var h in Args.StrList(s, "boundary_handles") ?? new List<string>())
            {
                string handle = h;
                if (h.StartsWith("$"))
                {
                    int idx = int.Parse(h.Substring(1));
                    if (idx < 0 || idx >= createdHandles.Count) throw new ArgumentException("Referencia " + h + " fuera de rango");
                    handle = createdHandles[idx];
                }
                boundary.Add(IdFromHandle(db, handle));
            }
            if (boundary.Count == 0) throw new ArgumentException("hatch necesita 'boundary_handles' con contornos cerrados");

            var hatch = new Hatch();
            hatch.SetDatabaseDefaults(db);
            hatch.PatternScale = Args.Dbl(s, "scale", 1);
            hatch.PatternAngle = Args.Dbl(s, "angle") / Deg;
            hatch.SetHatchPattern(HatchPatternType.PreDefined, (Args.Str(s, "pattern", "SOLID") ?? "SOLID").ToUpperInvariant());
            ApplyCommon(db, tr, hatch, s);
            owner.AppendEntity(hatch);
            tr.AddNewlyCreatedDBObject(hatch, true);
            hatch.Associative = Args.Bool(s, "associative", true);
            foreach (ObjectId id in boundary)
                hatch.AppendLoop(HatchLoopTypes.Outermost, new ObjectIdCollection { id });
            hatch.EvaluateHatch(true);
            if (Args.Bool(s, "send_to_back"))
            {
                var dot = (DrawOrderTable)tr.GetObject(owner.DrawOrderTableId, OpenMode.ForWrite);
                dot.MoveToBottom(new ObjectIdCollection { hatch.ObjectId });
            }
            return hatch;
        }

        // ------------------------------------------------------------------ modify_entities
        private static ToolDef ModifyEntities() => new ToolDef
        {
            Name = "modify_entities",
            Title = "Modificar entidades",
            Destructive = true,
            Description =
                "Modifica, transforma, copia o borra entidades por handle, en una sola operación deshacible. " +
                "Formato simple: {handles, set, move, rotate, scale, mirror, copy, erase, draw_order}. " +
                "Para cambios distintos por entidad usa 'edits': [{handles, set, ...}, ...].\n" +
                "set admite: layer, color, linetype, linetype_scale, lineweight, visible, text, height, rotation (grados, absoluta), " +
                "position, style, width_factor, width (mtext), radius, start, end (line), closed, elevation, " +
                "vertices (reemplaza los de una LWPOLYLINE: [[x,y] o [x,y,bulge],...]), attributes {ETIQUETA: valor}, " +
                "dynamic_properties {nombre: valor}, pattern, pattern_scale, pattern_angle (sombreados).\n" +
                "move: [dx, dy]; rotate: {base:[x,y], angle}; scale: {base:[x,y], factor}; mirror: {p1, p2}; " +
                "copy: true aplica la transformación a copias nuevas; erase: true borra; draw_order: 'front' | 'back'.",
            InputSchema = Schema.Obj(new Dictionary<string, object>
            {
                ["handles"] = Schema.StrArr("Entidades a modificar"),
                ["set"] = Schema.AnyObj("Propiedades a cambiar"),
                ["move"] = Schema.Point("Desplazamiento"),
                ["rotate"] = Schema.AnyObj("{base: [x,y], angle: grados}"),
                ["scale"] = Schema.AnyObj("{base: [x,y], factor: n}"),
                ["mirror"] = Schema.AnyObj("{p1: [x,y], p2: [x,y]}"),
                ["copy"] = Schema.Bool("Aplicar a copias en lugar de a los originales"),
                ["erase"] = Schema.Bool("Borrar las entidades"),
                ["draw_order"] = Schema.Str("Orden de visualización", "front", "back"),
                ["edits"] = Schema.Arr(Schema.AnyObj("Una edición con los mismos campos"), "Lista de ediciones independientes")
            }),
            Handler = a => ToolResult.Data(AcadThread.Run(() =>
            {
                var doc = Doc();
                var db = doc.Database;
                var edits = Args.List(a, "edits")?.OfType<Dictionary<string, object>>().ToList() ?? new List<Dictionary<string, object>> { a };
                int modified = 0, erased = 0;
                var copies = new List<object>();
                var errors = new List<object>();
                using (doc.LockDocument())
                using (var tr = db.TransactionManager.StartTransaction())
                {
                    foreach (var ed in edits)
                    {
                        var handles = Args.StrList(ed, "handles") ?? (Args.Has(ed, "handle") ? new List<string> { Args.Str(ed, "handle") } : new List<string>());
                        Matrix3d? xf = BuildTransform(ed);
                        bool copy = Args.Bool(ed, "copy");
                        bool erase = Args.Bool(ed, "erase");
                        var set = Args.Dict(ed, "set");
                        string order = Args.Str(ed, "draw_order");
                        var orderIds = new Dictionary<ObjectId, ObjectIdCollection>();

                        foreach (var h in handles)
                        {
                            try
                            {
                                var id = IdFromHandle(db, h);
                                var ent = (Entity)tr.GetObject(id, OpenMode.ForWrite);
                                if (erase) { ent.Erase(); erased++; continue; }

                                Entity target = ent;
                                if (copy)
                                {
                                    var owner = (BlockTableRecord)tr.GetObject(ent.OwnerId, OpenMode.ForWrite);
                                    target = (Entity)ent.Clone();
                                    owner.AppendEntity(target);
                                    tr.AddNewlyCreatedDBObject(target, true);
                                    if (ent is BlockReference srcBr && target is BlockReference dstBr)
                                        CloneAttributes(tr, srcBr, dstBr);
                                    copies.Add(new Dictionary<string, object> { ["source"] = h, ["handle"] = H(target.ObjectId) });
                                }
                                if (set != null) ApplySet(db, tr, target, set);
                                if (xf.HasValue) target.TransformBy(xf.Value);
                                if (order != null)
                                {
                                    if (!orderIds.TryGetValue(target.OwnerId, out var col)) orderIds[target.OwnerId] = col = new ObjectIdCollection();
                                    col.Add(target.ObjectId);
                                }
                                modified++;
                            }
                            catch (System.Exception ex)
                            {
                                errors.Add(new Dictionary<string, object> { ["handle"] = h, ["error"] = ex.Message });
                            }
                        }
                        foreach (var kv in orderIds)
                        {
                            var owner = (BlockTableRecord)tr.GetObject(kv.Key, OpenMode.ForRead);
                            var dot = (DrawOrderTable)tr.GetObject(owner.DrawOrderTableId, OpenMode.ForWrite);
                            if (order == "back") dot.MoveToBottom(kv.Value); else dot.MoveToTop(kv.Value);
                        }
                    }
                    tr.Commit();
                }
                var r = new Dictionary<string, object> { ["modified"] = modified, ["erased"] = erased };
                if (copies.Count > 0) r["copies"] = copies;
                if (errors.Count > 0) r["errors"] = errors;
                return r;
            }))
        };

        private static void CloneAttributes(Transaction tr, BlockReference src, BlockReference dst)
        {
            foreach (ObjectId aId in src.AttributeCollection)
            {
                var ar = (AttributeReference)tr.GetObject(aId, OpenMode.ForRead);
                var copy = (AttributeReference)ar.Clone();
                dst.AttributeCollection.AppendAttribute(copy);
                tr.AddNewlyCreatedDBObject(copy, true);
            }
        }

        private static Matrix3d? BuildTransform(Dictionary<string, object> ed)
        {
            Matrix3d m = Matrix3d.Identity;
            bool any = false;
            var mv = Args.Point(ed, "move");
            if (mv != null) { m = Matrix3d.Displacement(new Vector3d(mv[0], mv[1], mv[2])) * m; any = true; }
            var rot = Args.Dict(ed, "rotate");
            if (rot != null)
            {
                var b = Args.Point(rot, "base") ?? new double[] { 0, 0, 0 };
                m = Matrix3d.Rotation(Args.Dbl(rot, "angle") / Deg, Vector3d.ZAxis, ToP3(b)) * m;
                any = true;
            }
            var sc = Args.Dict(ed, "scale");
            if (sc != null)
            {
                var b = Args.Point(sc, "base") ?? new double[] { 0, 0, 0 };
                m = Matrix3d.Scaling(Args.Dbl(sc, "factor", 1), ToP3(b)) * m;
                any = true;
            }
            var mi = Args.Dict(ed, "mirror");
            if (mi != null)
            {
                var p1 = Args.Point(mi, "p1"); var p2 = Args.Point(mi, "p2");
                if (p1 == null || p2 == null) throw new ArgumentException("mirror necesita p1 y p2");
                m = Matrix3d.Mirroring(new Line3d(ToP3(p1), ToP3(p2))) * m;
                any = true;
            }
            return any ? m : (Matrix3d?)null;
        }

        private static void ApplySet(Database db, Transaction tr, Entity e, Dictionary<string, object> set)
        {
            ApplyCommon(db, tr, e, set);
            if (Args.Has(set, "visible")) e.Visible = Args.Bool(set, "visible", true);

            foreach (var kv in set)
            {
                string k = kv.Key.ToLowerInvariant();
                object v = kv.Value;
                switch (k)
                {
                    case "layer": case "color": case "linetype": case "linetype_scale": case "lineweight": case "visible":
                        break; // ya aplicadas

                    case "text":
                        {
                            string s = Convert.ToString(v, System.Globalization.CultureInfo.InvariantCulture);
                            if (e is AttributeReference ar0) ar0.TextString = s;
                            else if (e is DBText t) t.TextString = s;
                            else if (e is MText m) m.Contents = s;
                            else if (e is Dimension d) d.DimensionText = s;
                            else throw new ArgumentException("'text' no aplica a " + e.GetRXClass().DxfName);
                            break;
                        }
                    case "height":
                        if (e is DBText t2) t2.Height = Args.ToDouble(v, t2.Height);
                        else if (e is MText m2) m2.TextHeight = Args.ToDouble(v, m2.TextHeight);
                        else throw new ArgumentException("'height' no aplica a " + e.GetRXClass().DxfName);
                        break;
                    case "rotation":
                        {
                            double r = Args.ToDouble(v, 0) / Deg;
                            if (e is DBText t3) t3.Rotation = r;
                            else if (e is MText m3) m3.Rotation = r;
                            else if (e is BlockReference br) br.Rotation = r;
                            else throw new ArgumentException("'rotation' no aplica a " + e.GetRXClass().DxfName + " (use rotate)");
                            break;
                        }
                    case "position":
                        {
                            var p = ToP3(Args.Point(v) ?? throw new ArgumentException("position inválida"));
                            if (e is DBText t4)
                            {
                                if (t4.HorizontalMode == TextHorizontalMode.TextLeft && t4.VerticalMode == TextVerticalMode.TextBase) t4.Position = p;
                                else { t4.AlignmentPoint = p; t4.AdjustAlignment(db); }
                            }
                            else if (e is MText m4) m4.Location = p;
                            else if (e is BlockReference br2) br2.Position = p;
                            else if (e is DBPoint pt) pt.Position = p;
                            else if (e is Circle c) c.Center = p;
                            else if (e is Arc arc) arc.Center = p;
                            else throw new ArgumentException("'position' no aplica a " + e.GetRXClass().DxfName + " (use move)");
                            break;
                        }
                    case "style":
                        if (e is DBText t5) t5.TextStyleId = TextStyle(db, tr, Convert.ToString(v));
                        else if (e is MText m5) m5.TextStyleId = TextStyle(db, tr, Convert.ToString(v));
                        break;
                    case "width_factor":
                        if (e is DBText t6) t6.WidthFactor = Args.ToDouble(v, 1);
                        break;
                    case "width":
                        if (e is MText m6) m6.Width = Args.ToDouble(v, m6.Width);
                        else if (e is Polyline plw) plw.ConstantWidth = Args.ToDouble(v, 0);
                        break;
                    case "radius":
                        if (e is Circle c2) c2.Radius = Args.ToDouble(v, c2.Radius);
                        else if (e is Arc a2) a2.Radius = Args.ToDouble(v, a2.Radius);
                        break;
                    case "start":
                        if (e is Line l1) l1.StartPoint = ToP3(Args.Point(v));
                        break;
                    case "end":
                        if (e is Line l2) l2.EndPoint = ToP3(Args.Point(v));
                        break;
                    case "closed":
                        if (e is Polyline pl) pl.Closed = Args.ToDouble(v is bool b ? (b ? 1 : 0) : v, 0) != 0;
                        else if (e is Polyline2d p2) p2.Closed = v is bool b2 && b2;
                        else if (e is Polyline3d p3) p3.Closed = v is bool b3 && b3;
                        break;
                    case "elevation":
                        if (e is Polyline pl2) pl2.Elevation = Args.ToDouble(v, 0);
                        break;
                    case "vertices":
                        if (e is Polyline pl3) ReplaceVertices(pl3, v as List<object>);
                        else throw new ArgumentException("'vertices' solo aplica a LWPOLYLINE");
                        break;
                    case "attributes":
                        if (e is BlockReference br3 && v is Dictionary<string, object> atts)
                        {
                            foreach (ObjectId aId in br3.AttributeCollection)
                            {
                                var ar = (AttributeReference)tr.GetObject(aId, OpenMode.ForWrite);
                                var key = atts.Keys.FirstOrDefault(x => x.Equals(ar.Tag, StringComparison.OrdinalIgnoreCase));
                                if (key != null) ar.TextString = Convert.ToString(atts[key], System.Globalization.CultureInfo.InvariantCulture);
                            }
                        }
                        break;
                    case "dynamic_properties":
                        if (e is BlockReference br4) SetDynamicProps(br4, v as Dictionary<string, object>);
                        break;
                    case "pattern":
                    case "pattern_scale":
                    case "pattern_angle":
                        break; // se aplican juntas abajo
                    default:
                        throw new ArgumentException("Propiedad desconocida en set: " + kv.Key);
                }
            }

            if (e is Hatch h && (Args.Has(set, "pattern") || Args.Has(set, "pattern_scale") || Args.Has(set, "pattern_angle")))
            {
                if (Args.Has(set, "pattern_scale")) h.PatternScale = Args.Dbl(set, "pattern_scale", h.PatternScale);
                if (Args.Has(set, "pattern_angle")) h.PatternAngle = Args.Dbl(set, "pattern_angle") / Deg;
                string pat = Args.Has(set, "pattern") ? Args.Str(set, "pattern").ToUpperInvariant() : h.PatternName;
                var ptype = Args.Has(set, "pattern") ? HatchPatternType.PreDefined : h.PatternType;
                h.SetHatchPattern(ptype, pat);
                h.EvaluateHatch(true);
            }
        }

        private static void ReplaceVertices(Polyline pl, List<object> pts)
        {
            if (pts == null || pts.Count < 2) throw new ArgumentException("vertices necesita al menos 2 puntos");
            int n = pl.NumberOfVertices;
            for (int i = 0; i < pts.Count; i++)
            {
                var p = Args.Point(pts[i]) ?? throw new ArgumentException("Vértice inválido " + i);
                double bulge = pts[i] is List<object> l && l.Count >= 3 ? Args.ToDouble(l[2], 0) : 0;
                if (i < n)
                {
                    pl.SetPointAt(i, new Point2d(p[0], p[1]));
                    pl.SetBulgeAt(i, bulge);
                }
                else pl.AddVertexAt(i, new Point2d(p[0], p[1]), bulge, 0, 0);
            }
            for (int i = pl.NumberOfVertices - 1; i >= pts.Count; i--) pl.RemoveVertexAt(i);
        }

        // ------------------------------------------------------------------ manage_layers
        private static ToolDef ManageLayers() => new ToolDef
        {
            Name = "manage_layers",
            Title = "Crear o editar capas",
            Destructive = true,
            Description = "Crea o modifica capas. Cada elemento de 'layers': name (obligatorio), new_name, color, linetype, lineweight " +
                          "(centésimas de mm: 25 = 0.25 mm, -3 = por defecto), on, frozen, locked, plot, description, current (true = capa actual), " +
                          "delete (true = borrar si no se usa). Las capas inexistentes se crean.",
            InputSchema = Schema.Obj(new Dictionary<string, object>
            {
                ["layers"] = Schema.Arr(Schema.AnyObj("Capa"), "Capas a crear o modificar")
            }, "layers"),
            Handler = a => ToolResult.Data(AcadThread.Run(() =>
            {
                var doc = Doc();
                var db = doc.Database;
                var results = new List<object>();
                using (doc.LockDocument())
                using (var tr = db.TransactionManager.StartTransaction())
                {
                    foreach (var o in Args.List(a, "layers") ?? new List<object>())
                    {
                        var s = o as Dictionary<string, object>;
                        string name = Args.Str(s, "name");
                        try
                        {
                            if (string.IsNullOrWhiteSpace(name)) throw new ArgumentException("Falta 'name'");
                            var lt = (LayerTable)tr.GetObject(db.LayerTableId, OpenMode.ForRead);
                            bool existed = lt.Has(name);

                            if (Args.Bool(s, "delete"))
                            {
                                if (!existed) { results.Add(new Dictionary<string, object> { ["name"] = name, ["status"] = "no existía" }); continue; }
                                var ids = new ObjectIdCollection { lt[name] };
                                db.Purge(ids);
                                if (ids.Count == 0) throw new InvalidOperationException("La capa está en uso o es la actual; no se puede borrar.");
                                tr.GetObject(lt[name], OpenMode.ForWrite).Erase();
                                results.Add(new Dictionary<string, object> { ["name"] = name, ["status"] = "borrada" });
                                continue;
                            }

                            var id = EnsureLayer(db, tr, name);
                            var rec = (LayerTableRecord)tr.GetObject(id, OpenMode.ForWrite);
                            if (Args.Has(s, "new_name"))
                            {
                                string nn = Args.Str(s, "new_name");
                                SymbolUtilityServices.ValidateSymbolName(nn, false);
                                rec.Name = nn;
                            }
                            if (Args.Has(s, "color")) rec.Color = ParseColor(Args.Get(s, "color"));
                            if (Args.Has(s, "linetype")) rec.LinetypeObjectId = EnsureLinetype(db, tr, Args.Str(s, "linetype"));
                            if (Args.Has(s, "lineweight")) rec.LineWeight = (LineWeight)Args.Int(s, "lineweight", -3);
                            if (Args.Has(s, "on")) rec.IsOff = !Args.Bool(s, "on", true);
                            if (Args.Has(s, "locked")) rec.IsLocked = Args.Bool(s, "locked");
                            if (Args.Has(s, "plot")) rec.IsPlottable = Args.Bool(s, "plot", true);
                            if (Args.Has(s, "description")) rec.Description = Args.Str(s, "description");
                            if (Args.Bool(s, "current")) db.Clayer = id;
                            if (Args.Has(s, "frozen"))
                            {
                                bool fr = Args.Bool(s, "frozen");
                                if (fr && id == db.Clayer) throw new InvalidOperationException("No se puede inutilizar la capa actual.");
                                rec.IsFrozen = fr;
                            }
                            results.Add(new Dictionary<string, object> { ["name"] = rec.Name, ["status"] = existed ? "modificada" : "creada" });
                        }
                        catch (System.Exception ex)
                        {
                            results.Add(new Dictionary<string, object> { ["name"] = name, ["error"] = ex.Message });
                        }
                    }
                    tr.Commit();
                }
                return new Dictionary<string, object> { ["layers"] = results };
            }))
        };
    }
}
