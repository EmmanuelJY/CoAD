using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Application;

namespace EstadosCAD
{
    /// <summary>Cuadro de entrada de texto sencillo (uno o dos campos).</summary>
    static class Entrada
    {
        public static string Pedir(string titulo, string etiqueta, string valor) => Pedir(titulo, etiqueta, valor, null, null, out _);

        public static string Pedir(string titulo, string etiqueta, string valor, string etiqueta2, string valor2, out string resultado2)
        {
            resultado2 = valor2;
            var panel = new StackPanel { Margin = new Thickness(12) };
            panel.Children.Add(new TextBlock { Text = etiqueta, Margin = new Thickness(0, 0, 0, 4) });
            var tb = new TextBox { Text = valor ?? "", MinWidth = 300, Padding = new Thickness(3) };
            panel.Children.Add(tb);
            TextBox tb2 = null;
            if (etiqueta2 != null)
            {
                panel.Children.Add(new TextBlock { Text = etiqueta2, Margin = new Thickness(0, 10, 0, 4) });
                tb2 = new TextBox { Text = valor2 ?? "", MinWidth = 300, Padding = new Thickness(3) };
                panel.Children.Add(tb2);
            }
            var botones = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 12, 0, 0) };
            var ok = new Button { Content = "Aceptar", IsDefault = true, MinWidth = 80, Margin = new Thickness(0, 0, 6, 0), Padding = new Thickness(6, 3, 6, 3) };
            var cancel = new Button { Content = "Cancelar", IsCancel = true, MinWidth = 80, Padding = new Thickness(6, 3, 6, 3) };
            botones.Children.Add(ok);
            botones.Children.Add(cancel);
            panel.Children.Add(botones);
            var w = new Window
            {
                Title = titulo,
                Content = panel,
                SizeToContent = SizeToContent.WidthAndHeight,
                ResizeMode = ResizeMode.NoResize,
                WindowStartupLocation = WindowStartupLocation.CenterScreen,
                ShowInTaskbar = false,
            };
            ok.Click += (s, e) => { w.DialogResult = true; };
            w.Loaded += (s, e) => { tb.Focus(); tb.SelectAll(); Keyboard.Focus(tb); };
            bool? r = AcApp.ShowModalWindow(w);
            if (r != true) return null;
            if (tb2 != null) resultado2 = tb2.Text;
            return tb.Text.Trim();
        }
    }
}
