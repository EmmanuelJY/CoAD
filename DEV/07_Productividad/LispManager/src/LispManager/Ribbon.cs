// Panel "LISP" en la pestana CoAD de la cinta (Id compartido con los demas plugins CoAD).
using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Autodesk.Windows;
using AcCore = Autodesk.AutoCAD.ApplicationServices.Core.Application;

namespace LispManager
{
    public static class Ribbon
    {
        const string TabId = "COAD_TAB", PanelId = "COAD_LSM_PANEL";
        static RibbonButton news;
        static int count;

        public static void Start()
        {
            if (ComponentManager.Ribbon != null) Create();
            else ComponentManager.ItemInitialized += OnReady;
            AcCore.SystemVariableChanged += (s, e) =>
            {
                if (string.Equals(e.Name, "WSCURRENT", StringComparison.OrdinalIgnoreCase)) try { Create(); } catch { }
            };
        }

        static void OnReady(object s, RibbonItemEventArgs e)
        {
            if (ComponentManager.Ribbon == null) return;
            ComponentManager.ItemInitialized -= OnReady;
            try { Create(); } catch { }
        }

        static void Create()
        {
            var ribbon = ComponentManager.Ribbon;
            if (ribbon == null) return;
            var tab = ribbon.Tabs.FirstOrDefault(t => t.Id == TabId);
            if (tab == null) { tab = new RibbonTab { Title = "CoAD", Id = TabId }; ribbon.Tabs.Add(tab); }
            var old = tab.Panels.FirstOrDefault(p => p.Source?.Id == PanelId);
            if (old != null) tab.Panels.Remove(old);

            var source = new RibbonPanelSource { Title = "Rutinas LISP", Id = PanelId };
            source.Items.Add(Button("Administrador\nLISP", "LSM", "Lista tus rutinas y comandos, con busqueda, favoritos y novedades.", Icon("LSP", Color.FromRgb(0x0F, 0x6C, 0xBD)), true));
            var column = new RibbonRowPanel();
            news = Button("Novedades", "LSMNEWS", "LISP y comandos nuevos o actualizados.", Icon("!", Color.FromRgb(0xC2, 0x7C, 0x0E)), false);
            column.Items.Add(news);
            column.Items.Add(new RibbonRowBreak());
            column.Items.Add(Button("Actualizar lista", "LSMSCAN", "Vuelve a leer las carpetas de rutinas.", Icon("↻", Color.FromRgb(0x1F, 0x8A, 0x4C)), false));
            column.Items.Add(new RibbonRowBreak());
            column.Items.Add(Button("Carpetas", "LSMCFG", "Carpetas donde estan tus rutinas.", Icon("…", Color.FromRgb(0x55, 0x60, 0x6E)), false));
            source.Items.Add(column);
            tab.Panels.Add(new RibbonPanel { Source = source });
            SetNews(count);
        }

        public static void SetNews(int n)
        {
            count = n;
            if (news != null) news.Text = n > 0 ? "Novedades (" + n + ")" : "Novedades";
        }

        static RibbonButton Button(string text, string command, string help, ImageSource image, bool large) => new RibbonButton
        {
            Text = text, ShowText = true, ShowImage = true, Image = image, LargeImage = image,
            Size = large ? RibbonItemSize.Large : RibbonItemSize.Standard,
            Orientation = large ? Orientation.Vertical : Orientation.Horizontal,
            CommandParameter = command, CommandHandler = new Handler(),
            ToolTip = new RibbonToolTip { Title = text.Replace("\n", " "), Content = help, Command = command },
        };

        static ImageSource Icon(string text, Color color)
        {
            const int size = 32;
            var visual = new DrawingVisual();
            using (var dc = visual.RenderOpen())
            {
                dc.DrawRoundedRectangle(new SolidColorBrush(color), null, new Rect(1, 1, size - 2, size - 2), 7, 7);
                var ft = new FormattedText(text, System.Globalization.CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
                    new Typeface(new FontFamily("Segoe UI"), FontStyles.Normal, FontWeights.Bold, FontStretches.Normal),
                    text.Length > 1 ? 12 : 19, Brushes.White, 1.0);
                dc.DrawText(ft, new Point((size - ft.Width) / 2, (size - ft.Height) / 2));
            }
            var bitmap = new RenderTargetBitmap(size, size, 96, 96, PixelFormats.Pbgra32);
            bitmap.Render(visual);
            bitmap.Freeze();
            return bitmap;
        }

        sealed class Handler : System.Windows.Input.ICommand
        {
            public event EventHandler CanExecuteChanged { add { } remove { } }
            public bool CanExecute(object parameter) => true;
            public void Execute(object parameter)
            {
                var command = (parameter as RibbonButton)?.CommandParameter as string;
                var doc = AcCore.DocumentManager.MdiActiveDocument;
                if (doc == null || command == null) return;
                if (command == "LSM") { Plugin.ShowPalette(); return; }
                doc.SendStringToExecute("\x03\x03_" + command + " ", true, false, true);
            }
        }
    }
}
