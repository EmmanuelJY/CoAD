// Comandos de AutoCAD de MediaRibbon.
using System.Diagnostics;
using Autodesk.AutoCAD.Runtime;

namespace MediaRibbon
{
    public sealed class Commands
    {
        private const CommandFlags Flags = CommandFlags.Transparent | CommandFlags.NoUndoMarker | CommandFlags.NoHistory;

        [CommandMethod("MEDIA", Flags)] public void Show() => Plugin.Run(MediaTab.Activate);
        [CommandMethod("MEDIAOPEN", Flags)] public void Open() => OpenPlayer();
        [CommandMethod("MEDIAPLAY", Flags)] public void Toggle() => Send("toggle");
        [CommandMethod("MEDIANEXT", Flags)] public void Next() => Send("next");
        [CommandMethod("MEDIAPREV", Flags)] public void Previous() => Send("previous");
        [CommandMethod("MEDIASRC", Flags)] public void Source() => Send("source");

        [CommandMethod("MEDIADIAG", Flags)]
        public void Diagnose() => Plugin.Run(() =>
        {
            Plugin.Write("\nMediaRibbon " + Plugin.Version + ". Puente con Windows: " + (Bridge.Running ? "activo" : "detenido"));
            Plugin.Write("\n  Último error: " + (Bridge.LastError.Length > 0 ? Bridge.LastError : "ninguno"));
            Plugin.Write("\n  Programa elegido: " + (Bridge.Pinned ?? "automático"));
            if (Bridge.Sources.Count == 0) Plugin.Write("\n  Windows no informa de ningún reproductor. Pon una canción y vuelve a probar.");
            foreach (MediaSource s in Bridge.Sources) Plugin.Write("\n  " + (s.Playing ? "sonando  " : "en pausa ") + s.Name + "  [" + s.Id + "]");
            Plugin.Write("\n");
        });

        [CommandMethod("MEDIAHELP", Flags)]
        public void Help() => Plugin.Write(
            "\nMediaRibbon " + Plugin.Version + ": controla desde AutoCAD la música que suena en Windows" +
            "\n  MEDIA      abre la pestaña Música" +
            "\n  MEDIAOPEN  abre YouTube Music en el navegador" +
            "\n  MEDIAPLAY  reproduce o pausa" +
            "\n  MEDIANEXT  canción siguiente" +
            "\n  MEDIAPREV  canción anterior" +
            "\n  MEDIASRC   cambia el programa que se controla" +
            "\n  MEDIADIAG  explica por qué algo no funciona" +
            "\n  Con apóstrofo ('MEDIAPLAY) funcionan dentro de otro comando.\n");

        internal static void Send(string order, double value = 0) => Plugin.Run(() => Bridge.Command(order, value));

        internal static void OpenPlayer() => Plugin.Run(() =>
            Process.Start(new ProcessStartInfo("https://music.youtube.com/") { UseShellExecute = true })?.Dispose());
    }
}
