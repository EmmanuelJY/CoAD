// Panel acoplable (PaletteSet): creación, visibilidad, tema y órdenes al reproductor.
using System;
using System.Drawing;
using Autodesk.AutoCAD.Windows;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Application;
using Exception = System.Exception;

namespace PanelSpotify
{
    internal static class Panel
    {
        private static readonly Guid Id = new Guid("5b0e2c0a-7f3e-4e0c-9a55-3c1d5e8f2a71");
        private static PaletteSet? _set;
        private static PlayerControl? _player;

        public static void Show() => Run(Open);

        public static void ToggleVisible() => Run(() =>
        {
            if (_set is { Visible: true }) _set.Visible = false; // la música sigue sonando
            else Open();
        });

        public static void Send(string cmd, double value = 0) => Run(() =>
        {
            if (_player == null)
            {
                Open();
            }
            _player!.Command(cmd, value);
        });

        public static void UpdateTheme() => Run(() =>
        {
            bool dark = IsDark();
            NowPlayingHub.Dark = dark;
            NowPlayingHub.Notify();
            _player?.SetTheme(dark);
        });

        public static void Close()
        {
            try { _player?.Dispose(); } catch (Exception) { /* AutoCAD ya se está cerrando */ }
            _player = null;
            _set = null;
        }

        private static void Run(Action a)
        {
            try { a(); }
            catch (Exception ex) { Plugin.Log(ex); }
        }

        private static void Open()
        {
            bool first = _set == null;
            Create();
            _set!.Visible = true;
            if (first && _player!.FirstRun)
            {
                // Solo la primera vez, y con el panel ya visible: antes AutoCAD ignora el tamaño
                // y puede abrirlo en otro monitor. Después AutoCAD recuerda dónde lo dejó el usuario.
                _set.Size = new Size(340, 620);
                _set.Dock = DockSides.Right;
            }
        }

        private static void Create()
        {
            if (_set != null) return;
            var player = new PlayerControl(ProductName(), IsDark());
            var set = new PaletteSet("Spotify", "SPOTIFY", Id)
            {
                Style = PaletteSetStyles.ShowCloseButton | PaletteSetStyles.ShowAutoHideButton |
                        PaletteSetStyles.ShowPropertiesMenu | PaletteSetStyles.Snappable,
                DockEnabled = DockSides.Left | DockSides.Right | DockSides.Bottom,
                MinimumSize = new Size(260, 170)
            };
            set.Add("Spotify", player);
            player.TypingChanged += typing => { if (_set != null) _set.KeepFocus = typing; };
            player.ReleaseFocus += () => Autodesk.AutoCAD.Internal.Utils.SetFocusToDwgView();
            _player = player;
            _set = set;
        }

        private static bool IsDark()
        {
            try { return Convert.ToInt32(AcApp.GetSystemVariable("COLORTHEME")) == 0; }
            catch (Exception) { return true; }
        }

        private static string ProductName()
        {
            try
            {
                string p = Convert.ToString(AcApp.GetSystemVariable("PRODUCT")) ?? "";
                string prog = Convert.ToString(AcApp.GetSystemVariable("PROGRAM")) ?? "";
                bool civil = (p + prog).Contains("Civil", StringComparison.OrdinalIgnoreCase) ||
                             AcApp.MainWindow.Text.Contains("Civil 3D", StringComparison.OrdinalIgnoreCase);
                return civil ? "Civil 3D" : "AutoCAD";
            }
            catch (Exception) { return "AutoCAD"; }
        }
    }
}
