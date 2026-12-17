// Lee los objetos del dibujo como candidatos: tipo, capa, bloque, espacio, posición, visibilidad y medidas (longitud, área, volumen, valor).
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;

namespace VinculosMetrado
{
    internal static class Lector
    {
        /// <summary>Todos los objetos del espacio modelo y de los layouts (sin ventanas gráficas).</summary>
        public static List<Candidato> Candidatos(Database db, Func<Candidato, bool> filtro = null)
        {
            var res = new List<Candidato>();
            using (var tr = db.TransactionManager.StartOpenCloseTransaction())
            {
                var capas = new Dictionary<ObjectId, (string nombre, bool visible)>();
                var lt = (LayerTable)tr.GetObject(db.LayerTableId, OpenMode.ForRead);
                foreach (ObjectId id in lt)
                {
                    var l = (LayerTableRecord)tr.GetObject(id, OpenMode.ForRead);
                    capas[id] = (l.Name, !l.IsOff && !l.IsFrozen);
                }
                var bt = (BlockTable)tr.GetObject(db.BlockTableId, OpenMode.ForRead);
                foreach (ObjectId bid in bt)
                {
                    var btr = (BlockTableRecord)tr.GetObject(bid, OpenMode.ForRead);
                    if (!btr.IsLayout) continue;
                    var espacio = "Model";
                    if (!btr.LayoutId.IsNull) try { espacio = ((Layout)tr.GetObject(btr.LayoutId, OpenMode.ForRead)).LayoutName; } catch { }
                    foreach (ObjectId id in btr)
                    {
                        Entity e;
                        try { e = tr.GetObject(id, OpenMode.ForRead, false) as Entity; } catch { continue; }
                        if (e == null || e is Viewport) continue;
                        var c = Leer(e, tr);
                        if (c == null) continue;
                        c.Espacio = espacio;
                        if (capas.TryGetValue(e.LayerId, out var ci)) { c.Capa = ci.nombre; c.Visible = ci.visible && e.Visible; }
                        if (filtro == null || filtro(c)) res.Add(c);
                    }
                }
                tr.Commit();
            }
            return res;
        }

        static readonly System.Globalization.CultureInfo Inv = System.Globalization.CultureInfo.InvariantCulture;

        static void P(Candidato c, string k, object v)
        {
            if (v == null) return;
            string s = v is double d ? Math.Round(d, 6).ToString("0.######", Inv) : v is IFormattable f ? f.ToString(null, Inv) : v.ToString();
            if (s == null) return;
            (c.Propiedades ??= new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase))[k] = s;
        }

        public static Candidato Leer(Entity e, Transaction tr)
        {
            var c = new Candidato { Handle = e.Handle.ToString(), Clase = e.GetRXClass().DxfName ?? e.GetType().Name };
            Point3d? pos = null;
            switch (e)
            {
                case Line ln: c.Tipo = Tipos_.Linea; Probar(() => { P(c, "Angulo", ln.Angle * 180 / Math.PI); P(c, "DeltaZ", ln.Delta.Z); }); break;
                case Polyline p:
                    c.Tipo = Tipos_.Polilinea; c.Cerrada = p.Closed;
                    P(c, "Vertices", p.NumberOfVertices); P(c, "Elevacion", p.Elevation); Probar(() => P(c, "AnchoConstante", p.ConstantWidth)); P(c, "Cerrada", p.Closed ? "Si" : "No");
                    break;
                case Polyline2d p2: c.Tipo = Tipos_.Polilinea; c.Cerrada = p2.Closed; P(c, "Cerrada", p2.Closed ? "Si" : "No"); break;
                case Polyline3d p3: c.Tipo = Tipos_.Polilinea; c.Cerrada = p3.Closed; P(c, "Cerrada", p3.Closed ? "Si" : "No"); break;
                case Arc a: c.Tipo = Tipos_.Arco; P(c, "Radio", a.Radius); P(c, "AnguloTotal", a.TotalAngle * 180 / Math.PI); pos = a.Center; break;
                case Circle ci: c.Tipo = Tipos_.Circulo; c.Cerrada = true; pos = ci.Center; P(c, "Radio", ci.Radius); P(c, "Diametro", ci.Diameter); break;
                case Ellipse el: c.Tipo = Tipos_.Elipse; c.Cerrada = el.Closed; break;
                case Spline sp: c.Tipo = Tipos_.Spline; c.Cerrada = sp.Closed; break;
                case Hatch h:
                    c.Tipo = Tipos_.Hatch; c.Cerrada = true; Probar(() => c.Area = h.Area);
                    P(c, "Patron", h.PatternName); Probar(() => P(c, "Escala", h.PatternScale));
                    break;
                case Region rg: c.Tipo = Tipos_.Region; c.Cerrada = true; Probar(() => c.Area = rg.Area); Probar(() => P(c, "Perimetro", rg.Perimeter)); break;
                case Solid3d s:
                    c.Tipo = Tipos_.Solido3d; Probar(() => c.Volumen = s.MassProperties.Volume); Probar(() => P(c, "AreaSuperficie", s.Area));
                    break;
                case Table tb: c.Tipo = Tipos_.Otro; P(c, "Filas", tb.Rows.Count); P(c, "Columnas", tb.Columns.Count); pos = tb.Position; break;
                case BlockReference br:
                    c.Tipo = Tipos_.Bloque; pos = br.Position;
                    c.Bloque = NombreEfectivo(br, tr);
                    P(c, "EscalaX", br.ScaleFactors.X); P(c, "EscalaY", br.ScaleFactors.Y); P(c, "EscalaZ", br.ScaleFactors.Z); P(c, "Rotacion", br.Rotation * 180 / Math.PI);
                    Atributos(br, tr, c);
                    break;
                case Dimension d:
                    c.Tipo = Tipos_.Cota;
                    Probar(() => { c.Valor = d.Measurement; P(c, "Medicion", d.Measurement); });
                    P(c, "TipoCota", d.GetType().Name.Replace("Dimension", ""));
                    Probar(() => P(c, "EstiloCota", d.DimensionStyleName));
                    // texto reemplazado con un número: manda lo que dice la cota
                    var sobre = d.DimensionText;
                    if (!string.IsNullOrEmpty(sobre)) P(c, "TextoCota", sobre);
                    if (!string.IsNullOrEmpty(sobre) && sobre != "<>" && !sobre.Contains("<>"))
                    {
                        var n = Motor.NumeroEnTexto(sobre);
                        if (n != null) c.Valor = n;
                        c.Texto = sobre;
                    }
                    if (d is RotatedDimension rd) pos = Medio(rd.XLine1Point, rd.XLine2Point);
                    else if (d is AlignedDimension ad) pos = Medio(ad.XLine1Point, ad.XLine2Point);
                    break;
                case DBText t:
                    c.Tipo = Tipos_.Texto; c.Texto = t.TextString; c.Valor = Motor.NumeroEnTexto(t.TextString); pos = t.Position;
                    P(c, "Altura", t.Height); Probar(() => P(c, "Estilo", t.TextStyleName));
                    break;
                case MText mt:
                    c.Tipo = Tipos_.Texto; c.Texto = mt.Text; c.Valor = Motor.NumeroEnTexto(mt.Text); pos = mt.Location;
                    P(c, "Altura", mt.TextHeight); Probar(() => P(c, "Estilo", mt.TextStyleName));
                    break;
                case MLeader ml:
                    c.Tipo = Tipos_.Directriz;
                    Probar(() =>
                    {
                        P(c, "Contenido", ml.ContentType.ToString());
                        if (ml.ContentType == ContentType.MTextContent && ml.MText != null)
                        {
                            c.Texto = ml.MText.Text; c.Valor = Motor.NumeroEnTexto(c.Texto); pos = ml.MText.Location;
                        }
                        else if (ml.ContentType == ContentType.BlockContent && !ml.BlockContentId.IsNull)
                        {
                            c.Bloque = ((BlockTableRecord)tr.GetObject(ml.BlockContentId, OpenMode.ForRead)).Name;
                            // atributos del bloque de la directriz
                            var btr = (BlockTableRecord)tr.GetObject(ml.BlockContentId, OpenMode.ForRead);
                            foreach (ObjectId id in btr)
                                if (tr.GetObject(id, OpenMode.ForRead) is AttributeDefinition ad)
                                    try { var ar = ml.GetBlockAttribute(id); P(c, ad.Tag, ar.TextString); ar.Dispose(); } catch { }
                        }
                    });
                    Probar(() => P(c, "EstiloDirectriz", ((MLeaderStyle)tr.GetObject(ml.MLeaderStyle, OpenMode.ForRead)).Name));
                    if (c.Texto.Length > 0) P(c, "Texto", c.Texto);
                    if (c.Valor != null) P(c, "Valor", c.Valor);
                    break;
                case Leader ld: c.Tipo = Tipos_.Directriz; P(c, "Vertices", ld.NumVertices); break;
                case DBPoint pt: c.Tipo = Tipos_.Punto; pos = pt.Position; P(c, "Z", pt.Position.Z); break;
                default:
                    var ns = e.GetType().Namespace ?? "";
                    if (ns.StartsWith("Autodesk.Civil", StringComparison.Ordinal) || (c.Clase ?? "").StartsWith("AECC", StringComparison.OrdinalIgnoreCase))
                    {
                        c.Tipo = Tipos_.Civil;
                        P(c, "ClaseNet", e.GetType().Name);
                        PropiedadesCivil(e, c);
                    }
                    else c.Tipo = Tipos_.Otro;
                    break;
            }
            if (c.Tipo == Tipos_.Texto && c.Texto.Length > 0) { P(c, "Texto", c.Texto); if (c.Valor != null) P(c, "Valor", c.Valor); }
            if (e is Curve cv && c.Tipo != Tipos_.Civil)
            {
                Probar(() => c.Longitud = cv.GetDistanceAtParameter(cv.EndParam) - cv.GetDistanceAtParameter(cv.StartParam));
                if (c.Cerrada || cv.Closed) Probar(() => c.Area = Math.Abs(cv.Area));
            }
            // propiedades generales, para filtrar
            Probar(() => P(c, "Color", e.Color.IsByLayer ? "PorCapa" : e.Color.IsByBlock ? "PorBloque" : e.Color.ColorIndex.ToString()));
            Probar(() => P(c, "TipoLinea", e.Linetype));
            if (c.Longitud != null) P(c, "Longitud", c.Longitud);
            if (c.Area != null) P(c, "Area", c.Area);
            if (c.Volumen != null) P(c, "Volumen", c.Volumen);
            if (pos == null) Probar(() => { var ex = e.GeometricExtents; pos = Medio(ex.MinPoint, ex.MaxPoint); });
            if (pos != null) { c.X = pos.Value.X; c.Y = pos.Value.Y; }
            return c;
        }

        static Point3d Medio(Point3d a, Point3d b) => new Point3d((a.X + b.X) / 2, (a.Y + b.Y) / 2, (a.Z + b.Z) / 2);

        static void Probar(Action a) { try { a(); } catch { } }

        public static string NombreEfectivo(BlockReference br, Transaction tr)
        {
            try
            {
                var id = br.IsDynamicBlock ? br.DynamicBlockTableRecord : br.BlockTableRecord;
                return ((BlockTableRecord)tr.GetObject(id, OpenMode.ForRead)).Name;
            }
            catch { return br.Name; }
        }

        static void Atributos(BlockReference br, Transaction tr, Candidato c)
        {
            try
            {
                foreach (ObjectId aid in br.AttributeCollection)
                {
                    if (!(tr.GetObject(aid, OpenMode.ForRead, false) is AttributeReference a)) continue;
                    (c.Propiedades ??= new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase))[a.Tag] = a.TextString;
                }
                if (br.IsDynamicBlock)
                    foreach (DynamicBlockReferenceProperty p in br.DynamicBlockReferencePropertyCollection)
                        if (p.Value != null && !p.ReadOnly)
                            (c.Propiedades ??= new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase))[p.PropertyName] = Convert.ToString(p.Value, System.Globalization.CultureInfo.InvariantCulture);
            }
            catch { }
        }

        /// <summary>Civil 3D por reflexión (el conector funciona también en AutoCAD sin Civil 3D): Length, Area y volumen de superficies.</summary>
        static void PropiedadesCivil(Entity e, Candidato c)
        {
            var t = e.GetType();
            double? Num(string nombre)
            {
                try
                {
                    var p = t.GetProperty(nombre, BindingFlags.Public | BindingFlags.Instance);
                    if (p == null || p.GetIndexParameters().Length > 0) return null;
                    var v = p.GetValue(e);
                    return v is double d ? d : v is IConvertible ? Convert.ToDouble(v) : (double?)null;
                }
                catch { return null; }
            }
            c.Longitud = Num("Length") ?? Num("Length2D");
            c.Area = Num("Area") ?? Num("Area2D");
            // superficie de volumen (TinVolumeSurface.GetVolumeProperties().UnadjustedNetVolume)
            try
            {
                var m = t.GetMethod("GetVolumeProperties", Type.EmptyTypes);
                if (m != null)
                {
                    var vp = m.Invoke(e, null);
                    var pv = vp?.GetType().GetProperty("UnadjustedNetVolume");
                    if (pv != null) c.Volumen = Convert.ToDouble(pv.GetValue(vp));
                    foreach (var (k, n) in new[] { ("Corte", "UnadjustedCutVolume"), ("Relleno", "UnadjustedFillVolume"), ("Neto", "UnadjustedNetVolume") })
                        try { var q = vp?.GetType().GetProperty(n); if (q != null) P(c, k, Convert.ToDouble(q.GetValue(vp))); } catch { }
                }
            }
            catch { }
            try { var n = t.GetProperty("Name")?.GetValue(e) as string; if (!string.IsNullOrEmpty(n)) c.Texto = n; } catch { }
            // todas las propiedades simples (número, texto, sí/no, enumeración) para listarlas y filtrar
            int k2 = 0;
            foreach (var p in t.GetProperties(BindingFlags.Public | BindingFlags.Instance))
            {
                if (k2 >= 80) break;
                if (p.GetIndexParameters().Length > 0) continue;
                var pt = p.PropertyType;
                if (!(pt == typeof(double) || pt == typeof(int) || pt == typeof(string) || pt == typeof(bool) || pt.IsEnum)) continue;
                if (p.Name is "Handle" or "ObjectId" or "IsWriteEnabled" or "IsReadEnabled" or "IsNotifyEnabled" or "IsModified" or "AutoDelete") continue;
                try { var v = p.GetValue(e); if (v != null) { P(c, p.Name, v is bool bb ? (bb ? "Si" : "No") : v); k2++; } } catch { }
            }
        }
    }
}
