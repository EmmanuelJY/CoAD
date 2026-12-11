using System;
using System.Collections.Generic;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using static AcadMcp.AcadUtil;

namespace AcadMcp
{
    /// <summary>Convierte entidades de AutoCAD en diccionarios JSON legibles por el modelo.</summary>
    internal static class EntityInfo
    {
        public static string TypeName(ObjectId id) => id.ObjectClass.DxfName;

        public static string EffectiveBlockName(BlockReference br, Transaction tr)
        {
            var id = br.IsDynamicBlock ? br.DynamicBlockTableRecord : br.BlockTableRecord;
            return ((BlockTableRecord)tr.GetObject(id, OpenMode.ForRead)).Name;
        }

        public static string PlainText(Entity e, Transaction tr)
        {
            switch (e)
            {
                case DBText t: return t.TextString;
                case MText m: return m.Text;
                case Dimension d: return d.DimensionText;
                default: return null;
            }
        }

        public static double? Length(Entity e)
        {
            if (e is Curve c)
            {
                try { return R(c.GetDistanceAtParameter(c.EndParam) - c.GetDistanceAtParameter(c.StartParam)); }
                catch { return null; }
            }
            return null;
        }

        public static double? Area(Entity e)
        {
            try
            {
                switch (e)
                {
                    case Region rg: return R(rg.Area);
                    case Hatch h: return R(h.Area);
                    case Curve c when c.Closed: return R(c.Area);
                    case Polyline pl when pl.NumberOfVertices > 2 && pl.StartPoint.IsEqualTo(pl.EndPoint): return R(pl.Area);
                }
            }
            catch { }
            return null;
        }

        /// <summary>detail: "summary" (lo esencial) o "full" (vértices, atributos, propiedades dinámicas, bucles de sombreado...).</summary>
        public static Dictionary<string, object> Describe(Entity e, Transaction tr, bool full)
        {
            var d = new Dictionary<string, object>
            {
                ["handle"] = H(e.ObjectId),
                ["type"] = e.GetRXClass().DxfName,
                ["layer"] = e.Layer
            };
            var color = ColorToJson(e.Color);
            if (!"bylayer".Equals(color)) d["color"] = color;
            if (full)
            {
                d["linetype"] = e.Linetype;
                if (Math.Abs(e.LinetypeScale - 1.0) > 1e-9) d["linetype_scale"] = R(e.LinetypeScale);
                d["lineweight"] = (int)e.LineWeight;
                if (!e.Visible) d["visible"] = false;
            }

            switch (e)
            {
                case Line ln:
                    d["start"] = P(ln.StartPoint);
                    d["end"] = P(ln.EndPoint);
                    d["length"] = R(ln.Length);
                    d["angle"] = Ang(ln.Angle);
                    break;

                case Polyline pl:
                    d["closed"] = pl.Closed;
                    d["vertex_count"] = pl.NumberOfVertices;
                    d["length"] = R(pl.Length);
                    if (pl.Closed) d["area"] = R(pl.Area);
                    if (Math.Abs(pl.Elevation) > 1e-9) d["elevation"] = R(pl.Elevation);
                    if (full || pl.NumberOfVertices <= 4)
                    {
                        var verts = new List<object>();
                        bool anyBulge = false;
                        for (int i = 0; i < pl.NumberOfVertices; i++)
                        {
                            var p = pl.GetPoint2dAt(i);
                            double b = pl.GetBulgeAt(i);
                            if (Math.Abs(b) > 1e-12) { anyBulge = true; verts.Add(new[] { R(p.X), R(p.Y), R(b) }); }
                            else verts.Add(new[] { R(p.X), R(p.Y) });
                        }
                        d["vertices"] = verts;
                        if (anyBulge) d["vertices_note"] = "[x, y, bulge]";
                        try { if (full && pl.ConstantWidth > 0) d["width"] = R(pl.ConstantWidth); } catch { }
                    }
                    else
                    {
                        d["start"] = P2(pl.StartPoint);
                        d["end"] = P2(pl.EndPoint);
                    }
                    break;

                case Polyline2d p2d:
                    d["closed"] = p2d.Closed;
                    d["length"] = Length(p2d);
                    if (p2d.Closed) d["area"] = Area(p2d);
                    if (full)
                    {
                        var verts = new List<object>();
                        foreach (ObjectId vId in p2d)
                        {
                            var v = (Vertex2d)tr.GetObject(vId, OpenMode.ForRead);
                            verts.Add(P(v.Position));
                        }
                        d["vertices"] = verts;
                    }
                    break;

                case Polyline3d p3d:
                    d["closed"] = p3d.Closed;
                    d["length"] = Length(p3d);
                    if (full)
                    {
                        var verts = new List<object>();
                        foreach (ObjectId vId in p3d)
                        {
                            var v = (PolylineVertex3d)tr.GetObject(vId, OpenMode.ForRead);
                            verts.Add(P(v.Position));
                        }
                        d["vertices"] = verts;
                    }
                    break;

                case Arc arc:
                    d["center"] = P(arc.Center);
                    d["radius"] = R(arc.Radius);
                    d["start_angle"] = Ang(arc.StartAngle);
                    d["end_angle"] = Ang(arc.EndAngle);
                    d["length"] = R(arc.Length);
                    d["start"] = P(arc.StartPoint);
                    d["end"] = P(arc.EndPoint);
                    break;

                case Circle c:
                    d["center"] = P(c.Center);
                    d["radius"] = R(c.Radius);
                    d["area"] = R(Math.PI * c.Radius * c.Radius);
                    break;

                case Ellipse el:
                    d["center"] = P(el.Center);
                    d["major_axis"] = new[] { R(el.MajorAxis.X), R(el.MajorAxis.Y), R(el.MajorAxis.Z) };
                    d["radius_ratio"] = R(el.RadiusRatio);
                    d["length"] = Length(el);
                    break;

                case Spline sp:
                    d["closed"] = sp.Closed;
                    d["length"] = Length(sp);
                    d["degree"] = sp.Degree;
                    break;

                case AttributeDefinition ad:
                    d["tag"] = ad.Tag;
                    d["prompt"] = ad.Prompt;
                    d["text"] = ad.TextString;
                    d["position"] = P(ad.Position);
                    d["height"] = R(ad.Height);
                    break;

                case DBText t:
                    d["text"] = t.TextString;
                    d["position"] = P(t.Position);
                    if (t.HorizontalMode != TextHorizontalMode.TextLeft || t.VerticalMode != TextVerticalMode.TextBase)
                    {
                        d["alignment_point"] = P(t.AlignmentPoint);
                        d["justify"] = t.HorizontalMode + "/" + t.VerticalMode;
                    }
                    d["height"] = R(t.Height);
                    d["rotation"] = Ang(t.Rotation);
                    if (full)
                    {
                        d["style"] = t.TextStyleName;
                        d["width_factor"] = R(t.WidthFactor);
                        d["oblique"] = Ang(t.Oblique);
                    }
                    break;

                case MText m:
                    d["text"] = m.Text;
                    if (full) d["contents"] = m.Contents; // con códigos de formato
                    d["position"] = P(m.Location);
                    d["height"] = R(m.TextHeight);
                    d["rotation"] = Ang(m.Rotation);
                    d["width"] = R(m.Width);
                    if (full)
                    {
                        d["attachment"] = m.Attachment.ToString();
                        d["style"] = m.TextStyleName;
                    }
                    break;

                case BlockReference br:
                    d["block"] = EffectiveBlockName(br, tr);
                    if (br.IsDynamicBlock) d["dynamic"] = true;
                    d["position"] = P(br.Position);
                    d["rotation"] = Ang(br.Rotation);
                    var sc = br.ScaleFactors;
                    d["scale"] = new[] { R(sc.X), R(sc.Y), R(sc.Z) };
                    if (br.AttributeCollection.Count > 0)
                    {
                        var atts = new Dictionary<string, object>();
                        foreach (ObjectId aId in br.AttributeCollection)
                        {
                            var ar = (AttributeReference)tr.GetObject(aId, OpenMode.ForRead);
                            atts[ar.Tag] = ar.IsMTextAttribute ? ar.MTextAttribute.Text : ar.TextString;
                        }
                        d["attributes"] = atts;
                    }
                    if (full && br.IsDynamicBlock)
                    {
                        var props = new Dictionary<string, object>();
                        foreach (DynamicBlockReferenceProperty p in br.DynamicBlockReferencePropertyCollection)
                        {
                            if (p.PropertyName == "Origin") continue;
                            props[p.PropertyName] = ToJsonValue(p.Value);
                        }
                        d["dynamic_properties"] = props;
                    }
                    if (full && br is Table tbl)
                    {
                        d["rows"] = tbl.Rows.Count;
                        d["columns"] = tbl.Columns.Count;
                        var cells = new List<object>();
                        for (int r = 0; r < Math.Min(tbl.Rows.Count, 200); r++)
                        {
                            var row = new List<object>();
                            for (int c = 0; c < tbl.Columns.Count; c++)
                            {
                                try { row.Add(tbl.Cells[r, c].TextString); } catch { row.Add(null); }
                            }
                            cells.Add(row);
                        }
                        d["cells"] = cells;
                    }
                    break;

                case Hatch h:
                    d["pattern"] = h.PatternName;
                    if (h.PatternType != HatchPatternType.PreDefined) d["pattern_type"] = h.PatternType.ToString();
                    d["pattern_scale"] = R(h.PatternScale);
                    d["pattern_angle"] = Ang(h.PatternAngle);
                    d["associative"] = h.Associative;
                    d["loops"] = h.NumberOfLoops;
                    var area = Area(h);
                    if (area.HasValue) d["area"] = area.Value;
                    if (full)
                    {
                        var loops = new List<object>();
                        for (int i = 0; i < h.NumberOfLoops; i++)
                        {
                            try
                            {
                                var loop = h.GetLoopAt(i);
                                var ld = new Dictionary<string, object> { ["type"] = loop.LoopType.ToString() };
                                if (loop.IsPolyline)
                                {
                                    var verts = new List<object>();
                                    foreach (BulgeVertex bv in loop.Polyline)
                                        verts.Add(Math.Abs(bv.Bulge) > 1e-12
                                            ? new[] { R(bv.Vertex.X), R(bv.Vertex.Y), R(bv.Bulge) }
                                            : new[] { R(bv.Vertex.X), R(bv.Vertex.Y) });
                                    ld["vertices"] = verts;
                                }
                                else ld["edges"] = loop.Curves.Count;
                                loops.Add(ld);
                            }
                            catch { }
                        }
                        d["loop_data"] = loops;
                        if (h.Associative)
                        {
                            var b = new List<object>();
                            foreach (ObjectId id in h.GetAssociatedObjectIds()) b.Add(H(id));
                            d["boundary_handles"] = b;
                        }
                    }
                    break;

                case Region rg:
                    d["area"] = R(rg.Area);
                    d["perimeter"] = R(rg.Perimeter);
                    break;

                case Dimension dim:
                    d["measurement"] = R(dim.Measurement);
                    if (!string.IsNullOrEmpty(dim.DimensionText)) d["text_override"] = dim.DimensionText;
                    d["style"] = dim.DimensionStyleName;
                    d["text_position"] = P(dim.TextPosition);
                    break;

                case DBPoint pt:
                    d["position"] = P(pt.Position);
                    break;

                case Viewport vp:
                    d["center"] = P(vp.CenterPoint);
                    d["width"] = R(vp.Width);
                    d["height"] = R(vp.Height);
                    d["custom_scale"] = vp.CustomScale;
                    if (vp.CustomScale > 0) d["scale_1_to"] = R(1.0 / vp.CustomScale);
                    d["view_center"] = P2(vp.ViewCenter);
                    d["view_height"] = R(vp.ViewHeight);
                    d["twist"] = Ang(vp.TwistAngle);
                    d["locked"] = vp.Locked;
                    d["on"] = vp.On;
                    break;

                case MLeader ml:
                    try { if (ml.ContentType == ContentType.MTextContent && ml.MText != null) d["text"] = ml.MText.Text; } catch { }
                    break;
            }

            if (full && TryExtents(e, out var ext)) d["extents"] = Ext(ext);
            if (full && e.XData != null)
            {
                var xd = new List<object>();
                foreach (TypedValue tv in e.XData.AsArray()) xd.Add(new object[] { (int)tv.TypeCode, ToJsonValue(tv.Value) });
                d["xdata"] = xd;
            }
            return d;
        }
    }
}
