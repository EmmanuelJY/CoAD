// Avance de la revisión por estado (MLINK Excel 0.8.6): una barra partida en tramos con el color de cada estado
// (Pendiente, Por verificar, Observada, Error, Corregida, Aprobada, No aplica) y una línea con el ícono y la cantidad de cada uno.
// Se usa en la ventana Revisión, en «Partida y avance» del panel y en el Índice de partidas.
using System.Collections.Generic;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using VinculosMetrado;

namespace VinculosMetradoExcel
{
    /// <summary>0.9.2: íconos de los estados con la fuente de íconos de Windows (Segoe Fluent Icons en Windows 11, Segoe MDL2 Assets en Windows 10).</summary>
    public static class IconoEstado
    {
        public static readonly FontFamily Fuente = new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets");

        public static string Glifo(string visible)
        {
            switch (visible)
            {
                case EstadoCelda.SinEstado: return "\uEA3A";     // anillo
                case EstadoCelda.Pendiente: return "\uE121";     // reloj
                case EstadoCelda.PorVerificar: return "\uE890";  // ojo
                case EstadoCelda.Observada: return "\uE7C1";     // bandera
                case EstadoCelda.Error: return "\uE7BA";         // advertencia
                case EstadoCelda.Corregida: return "\uE72C";     // actualizar
                case EstadoCelda.Aprobada: return "\uE73E";      // check
                case EstadoCelda.NoAplica: return "\uE733";      // bloqueado
                default: return "\uEA3A";
            }
        }

        public static TextBlock Crear(string visible, double tam = 13, Brush color = null)
            => new TextBlock
            {
                Text = Glifo(visible), FontFamily = Fuente, FontSize = tam, VerticalAlignment = VerticalAlignment.Center,
                Foreground = color ?? NotaUi.Pincel(EstadoCelda.HexFuerte(visible)),
            };

        public static Run Trozo(string visible, double tam = 11) => new Run(Glifo(visible)) { FontFamily = Fuente, FontSize = tam, Foreground = NotaUi.Pincel(EstadoCelda.HexFuerte(visible)), BaselineAlignment = BaselineAlignment.Center };
    }

    public sealed class BarraEstados : Border
    {
        public static readonly DependencyProperty ResumenProperty = DependencyProperty.Register(
            nameof(Resumen), typeof(ResumenCeldas), typeof(BarraEstados), new PropertyMetadata(null, (d, e) => ((BarraEstados)d).Construir()));

        public ResumenCeldas Resumen { get => (ResumenCeldas)GetValue(ResumenProperty); set => SetValue(ResumenProperty, value); }

        readonly Grid g = new Grid();

        public BarraEstados(double alto = 8)
        {
            Height = alto;
            CornerRadius = new CornerRadius(alto / 2);
            ClipToBounds = true;
            SnapsToDevicePixels = true;
            SetResourceReference(BackgroundProperty, "Superficie2");
            Child = g;
            // recorte redondeado
            SizeChanged += (s, e) => Clip = new RectangleGeometry(new Rect(0, 0, ActualWidth, ActualHeight), alto / 2, alto / 2);
        }

        public BarraEstados() : this(8) { }

        public static IEnumerable<(string estado, int n)> Tramos(ResumenCeldas r) => new[]
        {
            (EstadoCelda.Aprobada, r.Aprobada), (EstadoCelda.NoAplica, r.NoAplica), (EstadoCelda.Corregida, r.Corregida),
            (EstadoCelda.Observada, r.Observada), (EstadoCelda.Error, r.Error), (EstadoCelda.PorVerificar, r.PorVerificar), (EstadoCelda.Pendiente, r.Pendiente), (EstadoCelda.SinEstado, r.SinEstado),
        };

        void Construir()
        {
            g.Children.Clear(); g.ColumnDefinitions.Clear();
            var r = Resumen;
            if (r == null || r.Total == 0) { ToolTip = "Sin celdas en revisión"; return; }
            int c = 0;
            // primero lo cerrado (verde, gris), luego lo que falta: la barra se llena de izquierda a derecha
            foreach (var (est, n) in Tramos(r))
            {
                if (n == 0) continue;
                g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(n, GridUnitType.Star) });
                var b = new Border { Background = NotaUi.Pincel(EstadoCelda.HexFuerte(est)), ToolTip = est + ": " + n + " (" + ((double)n / r.Total).ToString("P0", CultureInfo.CurrentCulture) + ")" };
                Grid.SetColumn(b, c++);
                g.Children.Add(b);
            }
            ToolTip = null;
        }

        /// <summary>Línea «▮ 3 Aprobada · ▮ 2 Pendiente…» con el color de cada estado (solo los que tienen celdas).</summary>
        public static TextBlock Leyenda(ResumenCeldas r, double tam = 11.5, bool nombres = true)
        {
            var t = new TextBlock { FontSize = tam, TextWrapping = TextWrapping.Wrap };
            t.SetResourceReference(TextBlock.ForegroundProperty, "Texto2");
            PonerLeyenda(t, r, nombres);
            return t;
        }

        public static void PonerLeyenda(TextBlock t, ResumenCeldas r, bool nombres = true)
        {
            t.Inlines.Clear();
            if (r == null || r.Total == 0) { t.Text = "Sin celdas en revisión."; return; }
            bool primero = true;
            foreach (var (est, n) in Tramos(r))
            {
                if (n == 0) continue;
                if (!primero) t.Inlines.Add(new Run("   "));
                primero = false;
                t.Inlines.Add(IconoEstado.Trozo(est, t.FontSize - 1));
                t.Inlines.Add(new Run(" "));
                t.Inlines.Add(new Run(n.ToString(CultureInfo.CurrentCulture) + (nombres ? " " + est.ToLowerInvariant() : "")) { ToolTip = est });
            }
        }
    }
}
