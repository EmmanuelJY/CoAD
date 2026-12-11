using System;
using System.Collections.Generic;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.GraphicsInterface;
using Autodesk.AutoCAD.Runtime;
using Autodesk.AutoCAD.Windows;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Application;
using AcCore = Autodesk.AutoCAD.ApplicationServices.Core.Application;

[assembly: ExtensionApplication(typeof(EstadosCAD.Plugin))]
[assembly: CommandClass(typeof(EstadosCAD.Comandos))]

namespace EstadosCAD
{
    public sealed class Plugin : IExtensionApplication
    {
        public const string Version = "1.0.0";
        static readonly Guid GuidPaleta = new Guid("6B1E7C2A-4F0D-4E8B-9C35-2D7A1F5E9B40");

        static PaletteSet ps;
        static Paleta panel;
        static bool sucio, idleEnganchado;

        public void Initialize()
        {
            try
            {
                var dm = AcCore.DocumentManager;
                dm.DocumentActivated += (s, e) => MarcarSucio();
                dm.DocumentCreated += (s, e) => Enganchar(e.Document);
                dm.DocumentToBeDestroyed += (s, e) => { try { Colores.Olvidar(e.Document.Database); } catch { } MarcarSucio(); };
                foreach (Document d in dm) Enganchar(d);
                AcCore.SystemVariableChanged += (s, e) =>
                {
                    if (string.Equals(e.Name, "COLORTHEME", StringComparison.OrdinalIgnoreCase)) panel?.AplicarTema();
                };
                dm.MdiActiveDocument?.Editor.WriteMessage(
                    "\nEstadosCAD " + Version + " cargado. ESTADOS abre la paleta · ESTAYUDA lista los comandos\n");
            }
            catch { }
        }

        public void Terminate()
        {
            try { Colores.Activar(false); } catch { }
        }

        static void Enganchar(Document d)
        {
            if (d == null) return;
            d.CommandEnded += (s, e) => MarcarSucio();
            d.CommandCancelled += (s, e) => MarcarSucio();
            d.CommandFailed += (s, e) => MarcarSucio();
            d.ImpliedSelectionChanged += (s, e) => { if (panel != null && ps != null && ps.Visible) panel.SeleccionCambio(); };
        }

        // ----------------------------------------------------------- paleta

        public static void MostrarPaleta()
        {
            if (ps == null)
            {
                ps = new PaletteSet("Estados", "ESTADOS", GuidPaleta)
                {
                    Style = PaletteSetStyles.ShowAutoHideButton | PaletteSetStyles.ShowCloseButton | PaletteSetStyles.ShowPropertiesMenu,
                    MinimumSize = new System.Drawing.Size(270, 520),
                    DockEnabled = DockSides.Left | DockSides.Right,
                    KeepFocus = false,
                };
                panel = new Paleta();
ps.AddVisual("Estados", panel);
                ps.StateChanged += (s, e) => { if (e.NewState == StateEventIndex.Show) MarcarSucio(); };
            }
            ps.Visible = true;
            MarcarSucio();
        }

        public static void OcultarPaleta() { if (ps != null) ps.Visible = false; }
        public static bool PaletaVisible => ps != null && ps.Visible;

        /// <summary>Pide refrescar la paleta y el mapa de colores en el próximo momento de reposo.</summary>
        public static void MarcarSucio()
        {
            sucio = true;
            if (idleEnganchado) return;
            idleEnganchado = true;
            AcApp.Idle += AlReposo;
        }

        static void AlReposo(object s, EventArgs e)
        {
            AcApp.Idle -= AlReposo;
            idleEnganchado = false;
            if (!sucio) return;
            sucio = false;
            try { RefrescarAhora(); } catch (System.Exception ex) { Log("refrescar: " + ex.Message); }
        }

        public static void RefrescarAhora()
        {
            var doc = AcCore.DocumentManager.MdiActiveDocument;
            Grupo activo = null;
            List<Grupo> grupos = new List<Grupo>();
            List<ObjectId> aislados = new List<ObjectId>();
            if (doc != null)
            {
                var db = doc.Database;
                using (var tr = db.TransactionManager.StartOpenCloseTransaction())
                {
                    grupos = Almacen.Grupos(db, tr);
                    var clave = Almacen.Activo(db, tr);
                    activo = grupos.Find(g => g.Clave == clave);
                    aislados = Almacen.Aislados(db, tr);
                    tr.Commit();
                }
                Colores.ActualizarMapa(db, activo);
            }
            if (panel != null && ps != null && ps.Visible) panel.Mostrar(doc, grupos, activo, aislados.Count > 0);
        }

        /// <summary>Ejecuta un comando en el dibujo activo desde la paleta (conserva la selección previa).</summary>
        public static void Enviar(string comando)
        {
            var doc = AcCore.DocumentManager.MdiActiveDocument;
            if (doc == null) return;
            if (!string.IsNullOrEmpty(doc.CommandInProgress))
            {
                doc.Editor.WriteMessage("\nTermina o cancela el comando en curso (" + doc.CommandInProgress + ") antes de usar la paleta.");
                return;
            }
            try { Autodesk.AutoCAD.Internal.Utils.SetFocusToDwgView(); } catch { }
            doc.SendStringToExecute(comando + " ", true, false, false);
        }

        public static void Log(string s)
        {
            try { System.IO.File.AppendAllText(System.IO.Path.Combine(System.IO.Path.GetTempPath(), "EstadosCAD.log"), DateTime.Now.ToString("s") + " " + s + Environment.NewLine); }
            catch { }
        }
    }

    /// <summary>
    /// Colorear por estado sin tocar los objetos: un DrawableOverrule cambia el color con que se
    /// dibujan los elementos del grupo activo. Al desactivarlo todo vuelve a su color real.
    /// </summary>
    public sealed class Colores : DrawableOverrule
    {
        static Colores inst;
        static bool activo;
        // mapa por base de datos (clave: puntero nativo, estable aunque cambie el envoltorio .NET)
        static volatile Dictionary<IntPtr, Dictionary<ObjectId, short>> mapas = new Dictionary<IntPtr, Dictionary<ObjectId, short>>();

        public static bool Activo => activo;

        public static void Activar(bool on)
        {
            if (on == activo) return;
            if (on)
            {
                if (inst == null) { inst = new Colores(); inst.SetCustomFilter(); }
                AddOverrule(RXObject.GetClass(typeof(Entity)), inst, false);
                Overruling = true;
            }
            else if (inst != null) RemoveOverrule(RXObject.GetClass(typeof(Entity)), inst);
            activo = on;
        }

        public static void ActualizarMapa(Database db, Grupo g)
        {
            var m = new Dictionary<ObjectId, short>();
            if (g != null)
                foreach (var e in Estados.Todos)
                {
                    short c = Estados.Aci(e);
                    foreach (var id in g.Miembros[(int)e]) m[id] = c;
                }
            var nuevo = new Dictionary<IntPtr, Dictionary<ObjectId, short>>(mapas) { [db.UnmanagedObject] = m };
            mapas = nuevo;
        }

        public static void Olvidar(Database db)
        {
            var nuevo = new Dictionary<IntPtr, Dictionary<ObjectId, short>>(mapas);
            nuevo.Remove(db.UnmanagedObject);
            mapas = nuevo;
        }

        static bool Buscar(Entity e, out short color)
        {
            color = 0;
            if (e == null) return false;
            var db = e.Database;
            if (db == null) return false;
            var id = e.ObjectId;
            if (id.IsNull) return false;
            return mapas.TryGetValue(db.UnmanagedObject, out var m) && m.TryGetValue(id, out color);
        }

        public override bool IsApplicable(RXObject o)
        {
            try { return Buscar(o as Entity, out _); } catch { return false; }
        }

        public override int SetAttributes(Drawable d, DrawableTraits t)
        {
            int r = base.SetAttributes(d, t);
            try { if (Buscar(d as Entity, out short c)) t.Color = c; } catch { }
            return r;
        }
    }
}
