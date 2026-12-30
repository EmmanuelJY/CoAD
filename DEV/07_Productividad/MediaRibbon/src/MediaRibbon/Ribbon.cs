// Pestaña "Música" de la cinta: botón YouTube Music y minirreproductor.
using System;
using System.Windows.Input;
using System.Windows.Media;
using Autodesk.Windows;
using Exception = System.Exception;

namespace MediaRibbon
{
    internal static class MediaTab
    {
        private const string TabId = "MEDIARIBBON_TAB";

        private const string Note = "M12 3v10.6A4 4 0 1 0 14 17V7h4V3z";

        public static void Ensure()
        {
            RibbonControl ribbon = ComponentManager.Ribbon;
            if (ribbon.FindTab(TabId) != null) return;

            var source = new RibbonPanelSource { Title = "Reproductor", Id = "MEDIARIBBON_PANEL" };
            source.Items.Add(Button("YouTube\nMusic", "Abre YouTube Music en tu navegador. La música suena allí y se controla desde aquí.", "MEDIAOPEN", Note, Commands.OpenPlayer));
            source.Items.Add(new MiniPlayerItem());

            var tab = new RibbonTab { Title = "Música", Id = TabId };
            tab.Panels.Add(new RibbonPanel { Source = source });
            ribbon.Tabs.Add(tab);
        }

        public static void Activate()
        {
            if (ComponentManager.Ribbon == null) { Plugin.Write("\nLa cinta está cerrada. Escribe RIBBON para abrirla.\n"); return; }
            Ensure();
            RibbonTab tab = ComponentManager.Ribbon.FindTab(TabId);
            tab.IsVisible = true;
            tab.IsActive = true;
        }

        /// <summary>Elemento de cinta que aloja el minirreproductor. Necesita constructor público: AutoCAD lo clona.</summary>
        public sealed class MiniPlayerItem : RibbonForm
        {
            public MiniPlayerItem()
            {
                Id = "MEDIARIBBON_MINI";
                Width = MinWidth = MiniPlayer.LogicalWidth;
                Height = MiniPlayer.LogicalHeight;
                AllowInToolBar = false;
            }

            protected override object CreateControl()
            {
                try { return new MiniPlayer(Commands.Send, Commands.OpenPlayer); }
                catch (Exception ex)
                {
                    Plugin.Write("\nMediaRibbon: " + ex.Message + "\n");
                    return new System.Windows.Forms.Label { Text = "Música" };
                }
            }
        }

        private static RibbonButton Button(string text, string tip, string command, string icon, Action action) => new RibbonButton
        {
            Text = text,
            ShowText = true,
            ShowImage = true,
            Size = RibbonItemSize.Large,
            Orientation = System.Windows.Controls.Orientation.Vertical,
            LargeImage = Icon(icon, 32),
            Image = Icon(icon, 16),
            ToolTip = new RibbonToolTip { Title = text.Replace("\n", " "), Content = tip, Command = command },
            CommandHandler = new Handler(action)
        };

        private static ImageSource Icon(string path, double size)
        {
            var group = new DrawingGroup();
            // Marco transparente de 24x24 para que todos los iconos tengan el mismo tamaño.
            group.Children.Add(new GeometryDrawing(System.Windows.Media.Brushes.Transparent, null, new RectangleGeometry(new System.Windows.Rect(0, 0, 24, 24))));
            group.Children.Add(new GeometryDrawing(new SolidColorBrush(System.Windows.Media.Color.FromRgb(0x3A, 0x9B, 0xD6)), null, Geometry.Parse(path)));
            var visual = new DrawingVisual();
            using (DrawingContext dc = visual.RenderOpen())
            {
                dc.PushTransform(new ScaleTransform(size / 24, size / 24));
                dc.DrawDrawing(group);
            }
            var bmp = new System.Windows.Media.Imaging.RenderTargetBitmap((int)size, (int)size, 96, 96, PixelFormats.Pbgra32);
            bmp.Render(visual);
            bmp.Freeze();
            return bmp;
        }

        private sealed class Handler : ICommand
        {
            private readonly Action _action;
            public Handler(Action action) => _action = action;
            public event EventHandler CanExecuteChanged { add { } remove { } }
            public bool CanExecute(object parameter) => true;
            public void Execute(object parameter) => _action();
        }
    }
}
