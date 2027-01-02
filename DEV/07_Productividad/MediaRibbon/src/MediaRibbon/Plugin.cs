// MediaRibbon · @version 1.0.0 · @comandos MEDIA, MEDIAOPEN, MEDIAPLAY, MEDIANEXT, MEDIAPREV, MEDIASRC, MEDIADIAG, MEDIAHELP · @datos-dwg (nada)
// Arranque del plugin: cinta, puente con Windows, tema y mensaje de carga.
using System;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.Runtime;
using Autodesk.Windows;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Application;
using Exception = System.Exception;

[assembly: ExtensionApplication(typeof(MediaRibbon.Plugin))]
[assembly: CommandClass(typeof(MediaRibbon.Commands))]

namespace MediaRibbon
{
    public sealed class Plugin : IExtensionApplication
    {
        public const string Version = "1.0.0";

        private static bool _announced;

        public void Initialize()
        {
            // En el arranque la cinta todavía no existe: se espera al primer momento libre.
            AcApp.Idle += OnIdle;
            AcApp.SystemVariableChanged += OnVariable;
        }

        public void Terminate()
        {
            AcApp.Idle -= OnIdle;
            AcApp.SystemVariableChanged -= OnVariable;
            Run(Bridge.Stop);
        }

        private static void OnIdle(object sender, EventArgs e)
        {
            if (ComponentManager.Ribbon == null) return;
            AcApp.Idle -= OnIdle;
            Run(() =>
            {
                UpdateTheme();
                MediaTab.Ensure();
                Bridge.Start();
            });
            if (_announced) return;
            _announced = true;
            Write("\nMediaRibbon " + Version + " cargado. MEDIA abre la pestaña Música · MEDIAHELP lista los comandos\n");
        }

        private static void OnVariable(object sender, SystemVariableChangedEventArgs e)
        {
            if (string.Equals(e.Name, "WSCURRENT", StringComparison.OrdinalIgnoreCase))
            {
                // Al cambiar de espacio de trabajo AutoCAD reconstruye la cinta.
                AcApp.Idle -= OnIdle;
                AcApp.Idle += OnIdle;
            }
            else if (string.Equals(e.Name, "COLORTHEME", StringComparison.OrdinalIgnoreCase)) Run(UpdateTheme);
        }

        private static void UpdateTheme()
        {
            NowPlayingHub.Dark = Convert.ToInt32(AcApp.GetSystemVariable("COLORTHEME")) == 0;
            NowPlayingHub.Notify();
        }

        /// <summary>Ninguna excepción debe llegar a AutoCAD.</summary>
        internal static void Run(Action a)
        {
            try { a(); }
            catch (Exception e) { Write("\nMediaRibbon: " + e.Message + "\n"); }
        }

        internal static void Write(string text) =>
            AcApp.DocumentManager.MdiActiveDocument?.Editor.WriteMessage(text);
    }
}
