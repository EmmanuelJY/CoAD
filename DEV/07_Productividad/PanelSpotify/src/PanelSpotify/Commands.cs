// Comandos de AutoCAD del panel de Spotify.
using Autodesk.AutoCAD.Runtime;

namespace PanelSpotify
{
    public sealed class Commands
    {
        private const CommandFlags Flags = CommandFlags.Transparent | CommandFlags.NoUndoMarker | CommandFlags.NoHistory;

        [CommandMethod("SPOTIFY", Flags)] public void Show() => Panel.Show();
        [CommandMethod("SPOTIFYPLAY", Flags)] public void Toggle() => Panel.Send("toggle");
        [CommandMethod("SPOTIFYSIG", Flags)] public void Next() => Panel.Send("next");
        [CommandMethod("SPOTIFYANT", Flags)] public void Previous() => Panel.Send("prev");
        [CommandMethod("SPOTIFYSALIR", Flags)] public void Logout() => Panel.Send("logout");

        [CommandMethod("SPOTIFYAYUDA", Flags)]
        public void Help() => Plugin.Write(
            "\nPanel de Spotify " + Plugin.Version +
            "\n  SPOTIFY       abre el panel" +
            "\n  SPOTIFYPLAY   reproduce o pausa" +
            "\n  SPOTIFYSIG    canción siguiente" +
            "\n  SPOTIFYANT    canción anterior" +
            "\n  SPOTIFYSALIR  cierra la sesión" +
            "\n  Con apóstrofo ('SPOTIFYPLAY) funcionan dentro de otro comando.\n");
    }
}
