// FiltroSel · @version 1.1.0 · @comandos FSEL, FSELR, FSELW, FSELON, FSELA, FSELT, -FSEL, FSELAYUDA · @datos-dwg (nada)
// Arranque del plugin y comandos.
using System;
using System.Diagnostics;
using System.Linq;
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
        public const string Version = "1.1.0";
        public void Initialize()
        {
            try
            {
                AcCore.DocumentManager.MdiActiveDocument?.Editor.WriteMessage(
                    "\nFiltroSel " + Version + " cargado. FSEL = filtro dinámico · FSELW = ventana con filtrado activo · FSELAYUDA lista los comandos\n");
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
            var m = Modelo.Construir(Doc.Database, ids, Ultimo);
            m.AplicarEstado(Ultimo);
            m.Recalcular();
            Seleccionar(m.Seleccion(), ids.Length);
        }

        // ------------------------------------------------------------ ventana independiente
        [CommandMethod("FSELW", CommandFlags.Modal)]
        public void FSelW() => Seguro(Activo.Abrir);

        [CommandMethod("FSELON", CommandFlags.Modal)]
        public void FSelOn() => Seguro(() =>
        {
            if (!Activo.Abierta) Activo.Abrir();
            Activo.Encender(!Activo.Encendido);
            Ed.WriteMessage("\nFSELON: filtrado activo " + (Activo.Encendido ? "ENCENDIDO." : "APAGADO."));
        });

        [CommandMethod("FSELA", CommandFlags.Modal | CommandFlags.UsePickSet | CommandFlags.Redraw)]
        public void FSelA() => Seguro(() =>
        {
            var ids = ObtenerSeleccion();
            if (ids != null && ids.Length > 0) FiltrarYSeleccionar(ids);
        });

        [CommandMethod("FSELT", CommandFlags.Modal | CommandFlags.Redraw)]
        public void FSelT() => Seguro(() => FiltrarYSeleccionar(EspacioActual(Doc)));

        /// Version de linea de comandos: fija el filtro de una propiedad con un patron (macros y scripts).
        [CommandMethod("-FSEL", CommandFlags.Modal)]
        public void FSelLinea() => Seguro(() =>
        {
            var k = new PromptKeywordOptions("\nPropiedad") { AllowNone = false };
            foreach (var c in Modelo.Claves) k.Keywords.Add(c);
            var r = Ed.GetKeywords(k);
            if (r.Status != PromptStatus.OK) return;
            var t = Ed.GetString(new PromptStringOptions("\nValores (comodines * y ?, varios con coma, ! excluye, = exacto) <* = todos>: ") { AllowSpaces = true });
            if (t.Status != PromptStatus.OK) return;
            if (!Activo.Abierta) Activo.Abrir();
            if (!Activo.FijarPatron(r.StringResult, t.StringResult))
                Ed.WriteMessage("\n-FSEL: ningún objeto del espacio actual tiene la propiedad " + r.StringResult + ".");
        });

        [CommandMethod("FSELAYUDA", CommandFlags.Modal)]
        public void FSelAyuda() => Ed.WriteMessage(
            "\nFiltroSel " + Plugin.Version +
            "\n  FSEL    filtra una selección con el cuadro de casillas" +
            "\n  FSELR   repite el último filtro de FSEL" +
            "\n  FSELW   abre la ventana independiente de filtrado" +
            "\n  FSELON  enciende o apaga el filtrado activo al seleccionar" +
            "\n  FSELA   aplica el filtro de la ventana a la selección actual" +
            "\n  FSELT   selecciona todo lo que cumple el filtro de la ventana en el espacio actual" +
            "\n  -FSEL   fija el filtro de una propiedad desde la línea de comandos\n");

        static void FiltrarYSeleccionar(ObjectId[] ids)
        {
            var pasa = Modelo.Evaluar(Doc.Database, ids, Activo.Estado);
            Seleccionar(ids.Where((id, i) => pasa[i]).ToArray(), ids.Length);
        }

        static void Seguro(Action a)
        {
            try { a(); }
            catch (System.Exception ex) { Ed.WriteMessage("\nFiltroSel: " + ex.Message); }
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
            PromptSelectionResult r;
            Activo.Suspendido = true;
            try { r = ed.GetSelection(o); }
            finally { Activo.Suspendido = false; }
            if (r.Status == PromptStatus.OK) return r.Value.GetObjectIds();
            if (r.Status == PromptStatus.Cancel) return null;

            // ENTER sin designar: todo el espacio actual
            var todo = EspacioActual(Doc);
            if (todo.Length == 0) { ed.WriteMessage("\nFSEL: no hay objetos en el espacio actual."); return null; }
            ed.WriteMessage("\nFSEL: se filtrarán los " + todo.Length.ToString("N0") + " objetos del espacio actual.");
            return todo;
        }

        /// Todos los objetos del espacio actual (vacio si no hay).
        internal static ObjectId[] EspacioActual(Document doc)
        {
            var db = doc.Database;
            string layout;
            if (db.TileMode || Convert.ToInt16(AcApp.GetSystemVariable("CVPORT")) != 1) layout = "Model";
            else layout = LayoutManager.Current.CurrentLayout;
            var todo = doc.Editor.SelectAll(new SelectionFilter(new[] { new TypedValue((int)DxfCode.LayoutName, layout) }));
            return todo.Status == PromptStatus.OK && todo.Value != null ? todo.Value.GetObjectIds() : new ObjectId[0];
        }
    }
}
