// Ventana independiente (FSELW) y filtrado activo: descarta de cada seleccion lo que no cumple el filtro.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Windows.Forms;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Application;
using AcCore = Autodesk.AutoCAD.ApplicationServices.Core.Application;

namespace FiltroSel
{
    static class Activo
    {
        /// Por encima de este tiempo de lectura la lista no se relee sola tras cada comando: solo se avisa.
        const double SEG_AUTO = 0.4;

        /// Comandos que no cambian los valores de los objetos: no hace falta releer la lista.
        static readonly HashSet<string> SinCambios = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        { "ZOOM", "PAN", "REGEN", "REGENALL", "REDRAW", "3DORBIT", "SELECT", "AI_SELALL", "QSAVE", "SAVEAS", "COPYCLIP", "PROPERTIES", "LIST", "DIST", "NETLOAD" };

        static Dialogo win;
        static EstadoFiltro estado = new EstadoFiltro();
        static readonly HashSet<Document> docs = new HashSet<Document>();
        static bool encendido, pendImplicita, pendLista, ocupado, avisoVieja;
        static double segLectura;

        /// true mientras un comando propio selecciona: su seleccion no se filtra.
        public static bool Suspendido;
        public static bool Abierta => win != null;
        public static bool Encendido => encendido;
        public static EstadoFiltro Estado => estado;

        // ------------------------------------------------------------ ventana
        public static void Abrir()
        {
            if (win != null)
            {
                if (win.WindowState == FormWindowState.Minimized) win.WindowState = FormWindowState.Normal;
                Actualizar();
                win.Activate();
                return;
            }
            var m = Leer();
            m.AplicarEstado(estado);
            m.Recalcular();
            var w = new Dialogo(m, null, segLectura, true);
            w.EstadoCambiado += e => estado = e;
            w.ActivoCambiado += Encender;
            w.PideActualizar += () => { if (Quieto()) Actualizar(); };
            w.PideComando += Enviar;
            w.FormClosed += (s, e) => Cerrada();
            win = w;
            Enganchar();
            try { AcApp.ShowModelessDialog(w); }
            catch { Cerrada(); throw; }
        }

        public static void Encender(bool v)
        {
            encendido = v;
            if (!v) pendImplicita = false;
            win?.MostrarActivo(v);
        }

        /// Filtra una propiedad por patron (comando -FSEL). Devuelve false si la propiedad no existe.
        public static bool FijarPatron(string clave, string patron) => win != null && win.FijarPatron(clave, patron);

        static void Cerrada()
        {
            win = null;
            Encender(false);   // sin ventana a la vista no queda ningun filtro oculto actuando
            Desenganchar();
        }

        static Modelo Leer()
        {
            var sw = Stopwatch.StartNew();
            var doc = AcCore.DocumentManager.MdiActiveDocument;
            var ids = doc == null ? new ObjectId[0] : Comandos.EspacioActual(doc);
            var m = Modelo.Construir(doc?.Database, ids, estado);
            segLectura = sw.Elapsed.TotalSeconds;
            return m;
        }

        static void Actualizar()
        {
            if (win == null || ocupado) return;
            ocupado = true;
            try { var m = Leer(); m.AplicarEstado(estado); win.Cargar(m, segLectura); if (avisoVieja) win.MostrarActivo(encendido); avisoVieja = false; }
            catch (System.Exception ex) { win.Aviso("No se pudo leer el dibujo: " + ex.Message); }
            finally { ocupado = false; pendLista = false; }
        }

        static bool Quieto()
        {
            var doc = AcCore.DocumentManager.MdiActiveDocument;
            if (doc == null) { win?.Aviso("No hay ningún dibujo abierto."); return false; }
            if (doc.Editor.IsQuiescent) return true;
            win?.Aviso("Termine primero el comando en curso.");
            return false;
        }

        static void Enviar(string comando)
        {
            if (!Quieto()) return;
            Autodesk.AutoCAD.Internal.Utils.SetFocusToDwgView();
            AcCore.DocumentManager.MdiActiveDocument.SendStringToExecute(comando + " ", true, false, false);
        }

        // ------------------------------------------------------------ eventos
        static void Enganchar()
        {
            var dm = AcCore.DocumentManager;
            dm.DocumentCreated += DocCreado;
            dm.DocumentActivated += DocActivado;
            dm.DocumentToBeDestroyed += DocCierra;
            AcCore.Idle += Idle;
            foreach (Document d in dm) Enganchar(d);
        }

        static void Desenganchar()
        {
            var dm = AcCore.DocumentManager;
            dm.DocumentCreated -= DocCreado;
            dm.DocumentActivated -= DocActivado;
            dm.DocumentToBeDestroyed -= DocCierra;
            AcCore.Idle -= Idle;
            foreach (var d in docs.ToArray()) Soltar(d);
        }

        static void Enganchar(Document d)
        {
            if (d == null || !docs.Add(d)) return;
            d.Editor.SelectionAdded += SeleccionAgregada;
            d.ImpliedSelectionChanged += ImplicitaCambio;
            d.CommandEnded += ComandoFin;
            d.LispEnded += LispFin;
        }

        static void Soltar(Document d)
        {
            if (!docs.Remove(d)) return;
            try
            {
                d.Editor.SelectionAdded -= SeleccionAgregada;
                d.ImpliedSelectionChanged -= ImplicitaCambio;
                d.CommandEnded -= ComandoFin;
                d.LispEnded -= LispFin;
            }
            catch { }
        }

        static void DocCreado(object s, DocumentCollectionEventArgs e) => Enganchar(e.Document);
        static void DocCierra(object s, DocumentCollectionEventArgs e) => Soltar(e.Document);
        static void DocActivado(object s, DocumentCollectionEventArgs e) { Enganchar(e.Document); pendLista = true; }
        static void LispFin(object s, EventArgs e) => ListaVieja();

        static void ComandoFin(object s, CommandEventArgs e)
        {
            var c = (e.GlobalCommandName ?? "").TrimStart('-', '\'', '_', '.');
            if (!SinCambios.Contains(c) && !c.StartsWith("FSEL", StringComparison.OrdinalIgnoreCase)) ListaVieja();
        }

        static void ListaVieja()
        {
            if (segLectura <= SEG_AUTO) pendLista = true;
            else { avisoVieja = true; win?.Aviso("El dibujo cambió: pulse Actualizar para releer los valores."); }
        }

        static void ImplicitaCambio(object s, EventArgs e) { if (encendido && !Suspendido) pendImplicita = true; }

        /// Seleccion en pantalla (con o sin comando en curso). Las selecciones no graficas (TODO, Previo, ssget "_X",
        /// SelectAll de otras rutinas) no se tocan aqui, para no quitar objetos a un proceso que los necesita todos.
        static void SeleccionAgregada(object s, SelectionAddedEventArgs e)
        {
            if (!encendido || Suspendido || estado.Vacio) return;
            try
            {
                var idx = new List<int>();
                var ids = new List<ObjectId>();
                for (int i = 0; i < e.AddedObjects.Count; i++)
                {
                    var o = e.AddedObjects[i];
                    if (o == null || o.SelectionMethod == SelectionMethod.NonGraphical) continue;
                    idx.Add(i); ids.Add(o.ObjectId);
                }
                if (ids.Count == 0) return;
                var pasa = Modelo.Evaluar(ids[0].Database, ids, estado);
                int fuera = 0;
                for (int k = 0; k < pasa.Length; k++) if (!pasa[k]) { e.Remove(idx[k]); fuera++; }
                win?.Ultima(ids.Count - fuera, fuera);
            }
            catch (System.Exception ex) { win?.Aviso("No se pudo filtrar la selección: " + ex.Message); }
        }

        static void Idle(object s, EventArgs e)
        {
            if (win == null || ocupado || !(pendImplicita || pendLista)) return;
            try
            {
                var doc = AcCore.DocumentManager.MdiActiveDocument;
                if (doc == null || !doc.Editor.IsQuiescent) return;
                if (pendImplicita) { pendImplicita = false; FiltrarImplicita(doc); }
                if (pendLista) Actualizar();
            }
            catch (System.Exception ex) { pendImplicita = pendLista = false; win?.Aviso(ex.Message); }
        }

        /// Lo ya seleccionado con pinzamientos por otras vias (Ctrl+A, QSELECT, seleccionar similares).
        static void FiltrarImplicita(Document doc)
        {
            if (!encendido || estado.Vacio) return;
            var r = doc.Editor.SelectImplied();
            if (r.Status != PromptStatus.OK || r.Value == null || r.Value.Count == 0) return;
            var ids = r.Value.GetObjectIds();
            var pasa = Modelo.Evaluar(doc.Database, ids, estado);
            var quedan = ids.Where((id, i) => pasa[i]).ToArray();
            if (quedan.Length == ids.Length) return;
            doc.Editor.SetImpliedSelection(quedan);
            doc.Editor.UpdateScreen();
            win?.Ultima(quedan.Length, ids.Length - quedan.Length);
        }
    }
}
