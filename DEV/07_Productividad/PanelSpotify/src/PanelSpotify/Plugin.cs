// PanelSpotify · @version 1.1.0 · @comandos SPOTIFY, SPOTIFYPLAY, SPOTIFYSIG, SPOTIFYANT, SPOTIFYSALIR, SPOTIFYAYUDA · @datos-dwg (nada)
// Arranque del plugin: cinta, tema y mensaje de carga.
using System;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.Runtime;
using Autodesk.Windows;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Application;
using Exception = System.Exception;

[assembly: ExtensionApplication(typeof(PanelSpotify.Plugin))]
[assembly: CommandClass(typeof(PanelSpotify.Commands))]

namespace PanelSpotify
{
    public sealed class Plugin : IExtensionApplication
    {
        public const string Version = "1.1.0";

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
            Panel.Close();
        }

        private static void OnIdle(object? sender, EventArgs e)
        {
            if (ComponentManager.Ribbon == null) return;
            AcApp.Idle -= OnIdle;
            try { Panel.UpdateTheme(); SpotifyRibbon.Ensure(); }
            catch (Exception ex) { Log(ex); }
            if (!_announced && AcApp.DocumentManager.MdiActiveDocument != null)
            {
                _announced = true;
                Write("\nPanel de Spotify " + Version + " cargado. SPOTIFY abre el panel · SPOTIFYAYUDA lista los comandos\n");
            }
        }

        private static void OnVariable(object sender, SystemVariableChangedEventArgs e)
        {
            if (string.Equals(e.Name, "WSCURRENT", StringComparison.OrdinalIgnoreCase))
            {
                // Al cambiar de espacio de trabajo AutoCAD reconstruye la cinta.
                AcApp.Idle -= OnIdle;
                AcApp.Idle += OnIdle;
            }
            else if (string.Equals(e.Name, "COLORTHEME", StringComparison.OrdinalIgnoreCase)) Panel.UpdateTheme();
        }

        internal static void Log(Exception ex) => Write("\nPanel de Spotify: " + ex.Message + "\n");

        internal static void Write(string text) =>
            AcApp.DocumentManager.MdiActiveDocument?.Editor.WriteMessage(text);
    }
}
