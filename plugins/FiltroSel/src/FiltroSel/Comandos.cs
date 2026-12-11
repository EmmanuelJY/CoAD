using System;
using System.Diagnostics;
using System.Windows.Forms;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Runtime;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Application;
using AcCore = Autodesk.AutoCAD.ApplicationServices.Core.Application;

[assembly: ExtensionApplication(typeof(FiltroSel.Plugin))]
[assembly: CommandClass(typeof(FiltroSel.Comandos))]

namespace FiltroSel
{
    public sealed class Plugin : IExtensionApplication
    {
        public const string Version = "1.0.0";
        public void Initialize()
        {
            try
            {
                AcCore.DocumentManager.MdiActiveDocument?.Editor.WriteMessage(
                    "\nFiltroSel " + Version + " cargado. FSEL = filtro dinámico de selección, FSELR = repetir último filtro\n");
            }
            catch { }
        }
        public void Terminate() { }
    }

    public sealed class Comandos
    {
        internal static EstadoFiltro Ultimo;

        static Document Doc => AcCore.DocumentManager.MdiActiveDocument;
        static Editor Ed => Doc.Editor;

        [CommandMethod("FSEL", CommandFlags.Modal | CommandFlags.UsePickSet | CommandFlags.Redraw)]
        public void FSel()
        {
            var ids = ObtenerSeleccion();
            if (ids == null || ids.Length == 0) return;
            var sw = Stopwatch.StartNew();
            Modelo m;
            try { m = Modelo.Construir(Doc.Database, ids); }
            catch (System.Exception ex) { Ed.WriteMessage("\nFSEL: error al leer los objetos: " + ex.Message); return; }
            sw.Stop();

            ObjectId[] res;
            using (var f = new Dialogo(m, Ultimo, sw.Elapsed.TotalSeconds))
            {
                if (AcApp.ShowModalDialog(f) != DialogResult.OK) { Ed.WriteMessage("\nFSEL: cancelado."); return; }
                Ultimo = m.Estado();
                res = m.Seleccion();
            }
            Seleccionar(res, ids.Length);
        }

        [CommandMethod("FSELR", CommandFlags.Modal | CommandFlags.UsePickSet | CommandFlags.Redraw)]
        public void FSelR()
        {
            if (Ultimo == null) { Ed.WriteMessage("\nFSELR: aún no hay un filtro aplicado en esta sesión; use FSEL."); return; }
            var ids = ObtenerSeleccion();
            if (ids == null || ids.Length == 0) return;
            var m = Modelo.Construir(Doc.Database, ids);
            m.AplicarEstado(Ultimo);
            m.Recalcular();
            Seleccionar(m.Seleccion(), ids.Length);
        }

        static void Seleccionar(ObjectId[] res, int total)
        {
            Ed.SetImpliedSelection(res);
            Ed.WriteMessage("\nFSEL: " + res.Length.ToString("N0") + " de " + total.ToString("N0") + " objetos seleccionados.");
        }

        /// Seleccion previa (pickfirst) o, si no hay, se pide. ENTER sin designar = todo el espacio actual.
        static ObjectId[] ObtenerSeleccion()
        {
            var ed = Ed;
            var imp = ed.SelectImplied();
            if (imp.Status == PromptStatus.OK && imp.Value != null && imp.Value.Count > 0)
            {
                ed.SetImpliedSelection(new ObjectId[0]);
                ed.WriteMessage("\nFSEL: se filtrarán " + imp.Value.Count.ToString("N0") + " objetos de la selección actual.");
                return imp.Value.GetObjectIds();
            }

            var o = new PromptSelectionOptions
            {
                MessageForAdding = "\nSeleccione los objetos a filtrar <ENTER = todo el espacio actual>: ",
                AllowDuplicates = false
            };
            var r = ed.GetSelection(o);
            if (r.Status == PromptStatus.OK) return r.Value.GetObjectIds();
            if (r.Status == PromptStatus.Cancel) return null;

            // ENTER sin designar: todo el espacio actual
            var db = Doc.Database;
            string layout;
            if (db.TileMode || Convert.ToInt16(AcApp.GetSystemVariable("CVPORT")) != 1) layout = "Model";
            else layout = LayoutManager.Current.CurrentLayout;
            var todo = ed.SelectAll(new SelectionFilter(new[] { new TypedValue((int)DxfCode.LayoutName, layout) }));
            if (todo.Status != PromptStatus.OK || todo.Value == null) { ed.WriteMessage("\nFSEL: no hay objetos en el espacio actual."); return null; }
            ed.WriteMessage("\nFSEL: se filtrarán los " + todo.Value.Count.ToString("N0") + " objetos del espacio actual.");
            return todo.Value.GetObjectIds();
        }
    }
}
