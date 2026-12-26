// Acciones sobre el dibujo que pide la aplicación: ir a objetos (cambiando de layout), selección, designar, elegir zona y resaltar.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Geometry;
using Autodesk.AutoCAD.GraphicsInterface;
using Autodesk.AutoCAD.Runtime;
using AcCore = Autodesk.AutoCAD.ApplicationServices.Core.Application;
using Polyline = Autodesk.AutoCAD.DatabaseServices.Polyline;

namespace VinculosMetrado
{
    internal static class Acciones
    {
        static Document Doc => AcCore.DocumentManager.MdiActiveDocument ?? throw new InvalidOperationException("No hay un dibujo abierto en AutoCAD.");

        public static ObjectId Id(Database db, string handle)
        {
            try
            {
                var h = new Handle(Convert.ToInt64(handle, 16));
                return db.TryGetObjectId(h, out var id) && !id.IsErased ? id : ObjectId.Null;
            }
            catch { return ObjectId.Null; }
        }

        /// <summary>Selecciona los objetos y encuadra la vista. Si están en otro layout (o en el modelo), cambia a ese espacio.</summary>
        public static object Ir(List<string> handles, bool seleccionar = true)
        {
            var doc = Doc; var db = doc.Database; var ed = doc.Editor;
            var ids = handles.Select(h => Id(db, h)).Where(i => !i.IsNull).Distinct().ToList();
            if (ids.Count == 0) return new { ok = false, mensaje = "Ningún objeto existe en el dibujo activo." };
            string espacio = null;
            Extents3d? ext = null;
            var enEspacio = new List<ObjectId>();
            using (var tr = db.TransactionManager.StartOpenCloseTransaction())
            {
                // el espacio de la mayoría de los objetos
                var porEspacio = ids.GroupBy(i => ((Entity)tr.GetObject(i, OpenMode.ForRead)).OwnerId).OrderByDescending(g => g.Count()).First();
                var btr = (BlockTableRecord)tr.GetObject(porEspacio.Key, OpenMode.ForRead);
                espacio = btr.LayoutId.IsNull ? "Model" : ((Layout)tr.GetObject(btr.LayoutId, OpenMode.ForRead)).LayoutName;
                foreach (var i in porEspacio)
                {
                    enEspacio.Add(i);
                    try { var e = ((Entity)tr.GetObject(i, OpenMode.ForRead)).GeometricExtents; if (ext == null) ext = e; else { var x = ext.Value; x.AddExtents(e); ext = x; } } catch { }
                }
                tr.Commit();
            }
            var lm = LayoutManager.Current;
            if (!string.Equals(lm.CurrentLayout, espacio, StringComparison.OrdinalIgnoreCase))
                lm.CurrentLayout = espacio;
            else if (espacio != "Model" && db.TileMode == false)
                try { ed.SwitchToPaperSpace(); } catch { }
            if (ext != null) Encuadrar(ed, ext.Value);
            if (seleccionar)
            {
                ed.SetImpliedSelection(enEspacio.ToArray());
                // La selección hecha desde un pedido externo no siempre queda con pinzamientos al volver a AutoCAD:
                // se repite con sssetfirst en la línea de comando, que se ejecuta cuando AutoCAD queda libre.
                // Solo con hasta 400 objetos, para no escribir una línea enorme en la línea de comando.
                if (enEspacio.Count <= 400)
                {
                    var hs = string.Join(" ", enEspacio.Select(i => "\"" + i.Handle.ToString() + "\""));
                    try { doc.SendStringToExecute("(progn (setq vmt:ss (ssadd)) (foreach h '(" + hs + ") (if (handent h) (ssadd (handent h) vmt:ss))) (sssetfirst nil vmt:ss) (setq vmt:ss nil) (princ)) ", true, false, false); } catch { }
                }
            }
            else ed.SetImpliedSelection(new ObjectId[0]);
            try { Autodesk.AutoCAD.Internal.Utils.SetFocusToDwgView(); } catch { }
            return new { ok = true, espacio, objetos = enEspacio.Count, faltan = handles.Count - ids.Count, otrosEspacios = ids.Count - enEspacio.Count, hwnd = Ventana() };
        }

        public static object Seleccion()
        {
            var doc = AcCore.DocumentManager.MdiActiveDocument;
            if (doc == null) return new { handles = new string[0] };
            var r = doc.Editor.SelectImplied();
            var hs = r.Status == PromptStatus.OK && r.Value != null ? r.Value.GetObjectIds().Select(i => i.Handle.ToString()).ToArray() : new string[0];
            return new { handles = hs };
        }

        /// <summary>Pide al usuario designar objetos en AutoCAD (o usa la selección actual).</summary>
        public static object Designar(string mensaje)
        {
            var doc = Doc; var ed = doc.Editor;
            try { Autodesk.AutoCAD.Internal.Utils.SetFocusToDwgView(); } catch { }
            var imp = ed.SelectImplied();
            if (imp.Status == PromptStatus.OK && imp.Value != null && imp.Value.Count > 0)
                return new { handles = imp.Value.GetObjectIds().Select(i => i.Handle.ToString()).ToArray(), deSeleccionPrevia = true };
            var r = ed.GetSelection(new PromptSelectionOptions { MessageForAdding = "\n" + (string.IsNullOrEmpty(mensaje) ? "Designa los objetos fuente de la celda" : mensaje) + ": " });
            if (r.Status != PromptStatus.OK) return new { handles = new string[0], cancelado = true };
            return new { handles = r.Value.GetObjectIds().Select(i => i.Handle.ToString()).ToArray() };
        }

        /// <summary>Zona: designar una polilínea cerrada o marcar los vértices. Devuelve el contorno en unidades del dibujo.</summary>
        public static object Zona()
        {
            var doc = Doc; var ed = doc.Editor; var db = doc.Database;
            try { Autodesk.AutoCAD.Internal.Utils.SetFocusToDwgView(); } catch { }
            var po = new PromptEntityOptions("\nDesigna una polilínea cerrada como zona [Puntos]: ") { AllowNone = true };
            po.Keywords.Add("Puntos");
            po.SetRejectMessage("\nDebe ser una polilínea.");
            po.AddAllowedClass(typeof(Polyline), true);
            var r = ed.GetEntity(po);
            var pts = new List<double[]>();
            if (r.Status == PromptStatus.OK)
            {
                using (var tr = db.TransactionManager.StartOpenCloseTransaction())
                {
                    var pl = (Polyline)tr.GetObject(r.ObjectId, OpenMode.ForRead);
                    for (int i = 0; i < pl.NumberOfVertices; i++) { var p = pl.GetPoint2dAt(i); pts.Add(new[] { p.X, p.Y }); }
                    tr.Commit();
                }
                return new { puntos = pts, handle = r.ObjectId.Handle.ToString() };
            }
            if (r.Status != PromptStatus.Keyword) return new { puntos = pts, cancelado = true };
            var pr = ed.GetPoint("\nPrimer punto de la zona: ");
            while (pr.Status == PromptStatus.OK)
            {
                pts.Add(new[] { pr.Value.X, pr.Value.Y });
                var opt = new PromptPointOptions("\nSiguiente punto (Intro para cerrar): ") { UseBasePoint = true, BasePoint = pr.Value, AllowNone = true };
                pr = ed.GetPoint(opt);
            }
            return new { puntos = pts, cancelado = pts.Count < 3 };
        }

        internal static void Encuadrar(Editor ed, Extents3d ext)
        {
            using (var view = ed.GetCurrentView())
            {
                var m = Matrix3d.PlaneToWorld(view.ViewDirection);
                m = Matrix3d.Displacement(view.Target - Point3d.Origin) * m;
                m = Matrix3d.Rotation(-view.ViewTwist, view.ViewDirection, view.Target) * m;
                ext.TransformBy(m.Inverse());
                double w = Math.Max(ext.MaxPoint.X - ext.MinPoint.X, 1e-6), h = Math.Max(ext.MaxPoint.Y - ext.MinPoint.Y, 1e-6);
                double asp = view.Width / Math.Max(view.Height, 1e-9);
                if (w / h > asp) h = w / asp; else w = h * asp;
                view.CenterPoint = new Point2d((ext.MinPoint.X + ext.MaxPoint.X) / 2, (ext.MinPoint.Y + ext.MaxPoint.Y) / 2);
                view.Width = w * 1.6;
                view.Height = h * 1.6;
                ed.SetCurrentView(view);
            }
        }

        /// <summary>Centro (en coordenadas universales) y ancho de la vista actual.</summary>
        internal static (Point3d centro, double ancho) Vista(Editor ed)
        {
            using (var view = ed.GetCurrentView())
            {
                var m = Matrix3d.PlaneToWorld(view.ViewDirection);
                m = Matrix3d.Displacement(view.Target - Point3d.Origin) * m;
                m = Matrix3d.Rotation(-view.ViewTwist, view.ViewDirection, view.Target) * m;
                return (new Point3d(view.CenterPoint.X, view.CenterPoint.Y, 0).TransformBy(m), view.Width);
            }
        }

        public static object Info()
        {
            var doc = AcCore.DocumentManager.MdiActiveDocument;
            string producto = "";
            try { producto = Convert.ToString(AcCore.GetSystemVariable("PRODUCT")); } catch { }
            long hwnd = Ventana();
            Bloqueo.Recordar(hwnd);
            // ocupado: CMDACTIVE (0 = libre); comando: CMDNAMES; modal: hay un cuadro de diálogo abierto
            var (ocupado, nombres) = Bloqueo.Comando();
            bool modal = Bloqueo.Modal(out _, out _) || Bloqueo.HayDialogo(ocupado);
            string comando = Bloqueo.Nombre(nombres);
            if (doc == null) return new { producto, version = AcCore.Version.ToString(), conector = Plugin.Version, compilacion = Plugin.Compilacion, dibujo = (string)null, hwnd, ocupado, comando, modal };
            var db = doc.Database;
            double factor = db.Insunits switch { UnitsValue.Centimeters => 0.01, UnitsValue.Millimeters => 0.001, _ => 1.0 };
            return new
            {
                producto, version = AcCore.Version.ToString(), conector = Plugin.Version, compilacion = Plugin.Compilacion,
                dibujo = doc.Name, insunits = db.Insunits.ToString(), factorSugerido = factor,
                layout = LayoutManager.Current.CurrentLayout, civil = AppDomain.CurrentDomain.GetAssemblies().Any(a => a.GetName().Name == "AeccDbMgd"),
                hwnd, ocupado, comando, modal,
            };
        }

        /// <summary>Ventana principal de AutoCAD, para que quien pide "ir" la traiga al frente (Windows solo deja hacerlo al proceso en primer plano).</summary>
        public static long Ventana()
        {
            try { return Autodesk.AutoCAD.ApplicationServices.Application.MainWindow.Handle.ToInt64(); }
            catch { try { return System.Diagnostics.Process.GetCurrentProcess().MainWindowHandle.ToInt64(); } catch { return 0; } }
        }

        public static object Capas()
        {
            var db = Doc.Database;
            var capas = new List<object>();
            var bloques = new SortedSet<string>(StringComparer.OrdinalIgnoreCase);
            var layouts = new List<string>();
            using (var tr = db.TransactionManager.StartOpenCloseTransaction())
            {
                foreach (ObjectId id in (LayerTable)tr.GetObject(db.LayerTableId, OpenMode.ForRead))
                {
                    var l = (LayerTableRecord)tr.GetObject(id, OpenMode.ForRead);
                    capas.Add(new { nombre = l.Name, encendida = !l.IsOff, inutilizada = l.IsFrozen, color = l.Color.ColorIndex });
                }
                foreach (ObjectId id in (BlockTable)tr.GetObject(db.BlockTableId, OpenMode.ForRead))
                {
                    var b = (BlockTableRecord)tr.GetObject(id, OpenMode.ForRead);
                    if (b.IsLayout) { if (!b.LayoutId.IsNull) layouts.Add(((Layout)tr.GetObject(b.LayoutId, OpenMode.ForRead)).LayoutName); }
                    else if (!b.IsAnonymous && !b.IsFromExternalReference && !b.IsDependent) bloques.Add(b.Name);
                }
                tr.Commit();
            }
            return new { capas, bloques, layouts };
        }
    }

    /// <summary>Resaltar sin modificar: un DrawableOverrule cambia el color con que se dibujan los objetos indicados.
    /// Soporta dos capas independientes: selección temporal (Poner) y colores de revisión por estado (PonerRevision).</summary>
    public sealed class Resaltado : DrawableOverrule
    {
        static Resaltado inst;
        static volatile Dictionary<ObjectId, short> mapaSel = new Dictionary<ObjectId, short>();
        static volatile Dictionary<ObjectId, short> mapaRev = new Dictionary<ObjectId, short>();

        static Dictionary<ObjectId, short> Convertir(Database db, Dictionary<string, short> porHandle)
        {
            var m = new Dictionary<ObjectId, short>();
            if (db != null && porHandle != null)
                foreach (var kv in porHandle) { var id = Acciones.Id(db, kv.Key); if (!id.IsNull) m[id] = kv.Value; }
            return m;
        }

        static void Sincronizar()
        {
            bool on = mapaSel.Count > 0 || mapaRev.Count > 0;
            if (on && inst == null)
            {
                inst = new Resaltado(); inst.SetCustomFilter();
                AddOverrule(RXObject.GetClass(typeof(Entity)), inst, false);
                Overruling = true;
            }
            else if (!on && inst != null)
            {
                RemoveOverrule(RXObject.GetClass(typeof(Entity)), inst);
                inst = null;
            }
        }

        public static void Poner(Database db, Dictionary<string, short> porHandle)
        {
            mapaSel = Convertir(db, porHandle);
            Sincronizar();
        }

        public static void PonerRevision(Database db, Dictionary<string, short> porHandle)
        {
            mapaRev = Convertir(db, porHandle);
            Sincronizar();
        }

        public override bool IsApplicable(RXObject o)
        {
            try { return o is Entity e && (mapaSel.ContainsKey(e.ObjectId) || mapaRev.ContainsKey(e.ObjectId)); }
            catch { return false; }
        }

        public override int SetAttributes(Drawable d, DrawableTraits t)
        {
            int r = base.SetAttributes(d, t);
            try
            {
                if (d is Entity e)
                {
                    if (mapaSel.TryGetValue(e.ObjectId, out var cs)) t.Color = cs;
                    else if (mapaRev.TryGetValue(e.ObjectId, out var cr)) t.Color = cr;
                }
            }
            catch { }
            return r;
        }
    }
}
