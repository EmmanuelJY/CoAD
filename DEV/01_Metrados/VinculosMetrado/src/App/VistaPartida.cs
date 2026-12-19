// Vista restringida de una partida con el formato original del Excel: solo sus filas, con anchos, altos, rellenos,
// bordes, fuentes, alineación, celdas combinadas y formato de número. Encima se marca el estado de cada dato vinculado.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;

namespace VinculosMetrado
{
    public sealed class VistaPartida : DockPanel
    {
        readonly Sesion s;
        readonly Func<EstadoDato, Brush> pincel;
        readonly ScrollViewer scroll = new ScrollViewer { HorizontalScrollBarVisibility = ScrollBarVisibility.Auto, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        readonly Slider zoom = new Slider { Minimum = 0.5, Maximum = 2.5, Value = 1, Width = 120, VerticalAlignment = VerticalAlignment.Center };
        readonly CheckBox verMedido = new CheckBox { Content = "Ver valores medidos", VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(12, 0, 0, 0) };
        readonly CheckBox verTodas = new CheckBox { Content = "Encabezado de la hoja", VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(12, 0, 0, 0), ToolTip = "Muestra también las filas de título de la hoja, antes de la primera partida" };
        readonly TextBlock leyenda = new TextBlock { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(12, 0, 0, 0), Opacity = 0.7 };
        readonly Grid hoja = new Grid { SnapsToDevicePixels = true, UseLayoutRounding = true };
        PartidaXl partida;
        string seleccion;                                // clave del dato o "Hoja!REF" de la celda elegida
        HashSet<string> marcadas = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        readonly Dictionary<long, Border> marcos = new Dictionary<long, Border>();
        int f0, f1, c1;

        /// <summary>Se elige un dato (o una celda cualquiera) en la vista.</summary>
        public event Action<DatoXl> Elegido;
        /// <summary>Doble clic: ir a los objetos.</summary>
        public event Action<DatoXl> Abrir;

        public VistaPartida(Sesion s, Func<EstadoDato, Brush> pincel)
        {
            this.s = s;
            this.pincel = pincel;
            var barra = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 4) };
            barra.Children.Add(new TextBlock { Text = "Zoom", VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 4, 0), Opacity = 0.8 });
            barra.Children.Add(zoom);
            barra.Children.Add(verMedido);
            barra.Children.Add(verTodas);
            barra.Children.Add(leyenda);
            DockPanel.SetDock(barra, Dock.Top);
            Children.Add(barra);
            scroll.Content = hoja;
            scroll.SetResourceReference(Control.BackgroundProperty, "Papel");
            Tema.Cambio += Dibujar;
            Children.Add(scroll);
            var escala = new ScaleTransform(1, 1);
            hoja.LayoutTransform = escala;
            zoom.ValueChanged += (a, b) => { escala.ScaleX = escala.ScaleY = zoom.Value; };
            scroll.PreviewMouseWheel += (a, b) =>
            {
                if ((Keyboard.Modifiers & ModifierKeys.Control) == 0) return;
                zoom.Value = Math.Max(zoom.Minimum, Math.Min(zoom.Maximum, zoom.Value + (b.Delta > 0 ? 0.1 : -0.1)));
                b.Handled = true;
            };
            verMedido.Click += (a, b) => Dibujar();
            verTodas.Click += (a, b) => Dibujar();
            leyenda.Text = "Clic: elegir celda · doble clic: ir a los objetos · Ctrl+rueda: zoom · esquina de color = estado del vínculo";
        }

        public double Zoom { get => zoom.Value; set => zoom.Value = value; }

        public void Mostrar(PartidaXl p, string sel, HashSet<string> marcadas)
        {
            partida = p;
            seleccion = sel;
            this.marcadas = marcadas ?? new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            Dibujar();
        }

        /// <summary>Solo mueve el marco de selección, sin redibujar.</summary>
        public void Seleccionar(DatoXl d)
        {
            seleccion = d?.Clave;
            foreach (var kv in marcos) kv.Value.Visibility = Visibility.Collapsed;
            if (d != null && marcos.TryGetValue(K(d.Fila, d.Col), out var m))
            {
                m.Visibility = Visibility.Visible;
                m.BringIntoView();
            }
        }

        static long K(int f, int c) => ((long)f << 16) | (uint)c;

        // ---------------------------------------------------------------- dibujo

        public void Dibujar()
        {
            hoja.Children.Clear();
            hoja.RowDefinitions.Clear();
            hoja.ColumnDefinitions.Clear();
            marcos.Clear();
            if (partida == null || s.Libro == null) return;
            var h = s.Libro.Hoja(s.Hoja);
            var est = s.Libro.Estilos;
            f0 = partida.FilaIni; f1 = partida.FilaFin;
            var filas = new List<int>();
            if (verTodas.IsChecked == true)
            {
                int primera = s.Partidas.Count > 0 ? s.Partidas.Min(x => x.FilaIni) : 1;
                for (int f = 1; f < Math.Min(primera, 15); f++) filas.Add(f);
            }
            for (int f = f0; f <= f1; f++) filas.Add(f);

            // columnas: hasta la última con contenido o formato visible en esas filas
            c1 = 1;
            foreach (var f in filas)
                for (int c = 1; c <= Math.Min(h.MaxCol, 40); c++)
                {
                    var x = h.Get(f, c);
                    if (x == null) continue;
                    var e = est.De(x.Estilo);
                    if (!string.IsNullOrEmpty(x.Texto) || e.Fondo != null || e.Borde.Inf != null || e.Borde.Sup != null) c1 = Math.Max(c1, c);
                }
            c1 = Math.Min(c1 + 1, 40);

            // cabecera de columnas y números de fila, como en Excel
            var gris = Tema.B("Cabecera");
            var lineaCab = Tema.B("Borde");
            bool osc = Tema.Oscuro;      // en modo nocturno el papel es oscuro: la tinta automática (negra) pasa a clara en celdas sin relleno
            hoja.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(38) });
            for (int c = 1; c <= c1; c++) hoja.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(AnchoPx(h.Ancho(c))) });
            hoja.RowDefinitions.Add(new RowDefinition { Height = new GridLength(20) });
            foreach (var f in filas) hoja.RowDefinitions.Add(new RowDefinition { Height = new GridLength(h.Alto(f) * 96 / 72) });

            Poner(new Border { Background = gris, BorderBrush = lineaCab, BorderThickness = new Thickness(0, 0, 1, 1) }, 0, 0);
            for (int c = 1; c <= c1; c++)
                Poner(new Border { Background = gris, BorderBrush = lineaCab, BorderThickness = new Thickness(0, 0, 1, 1),
                                   Child = Rotulo(RefXl.Letras(c)) }, 0, c);
            for (int i = 0; i < filas.Count; i++)
                Poner(new Border { Background = gris, BorderBrush = lineaCab, BorderThickness = new Thickness(0, 0, 1, 1),
                                   Child = Rotulo(filas[i].ToString()) }, i + 1, 0);

            // celdas combinadas que tocan las filas visibles
            var filaIdx = new Dictionary<int, int>();
            for (int i = 0; i < filas.Count; i++) filaIdx[filas[i]] = i + 1;
            var cubiertas = new HashSet<long>();
            var combinadaDe = new Dictionary<long, (int fs, int cs)>();
            foreach (var (mf1, mc1, mf2, mc2) in h.Combinadas)
            {
                if (mc1 > c1 || !filaIdx.ContainsKey(mf1)) continue;
                int fs = 0; for (int f = mf1; f <= mf2; f++) if (filaIdx.ContainsKey(f)) fs++;
                combinadaDe[K(mf1, mc1)] = (Math.Max(1, fs), Math.Min(mc2, c1) - mc1 + 1);
                for (int f = mf1; f <= mf2; f++) for (int c = mc1; c <= mc2; c++) if (f != mf1 || c != mc1) cubiertas.Add(K(f, c));
            }

            var datos = s.DatosDe(partida).GroupBy(d => K(d.Fila, d.Col)).ToDictionary(g => g.Key, g => g.ToList());
            var cuadricula = h.SinCuadricula ? null : Tema.B("Cuadricula");
            var cul = CultureInfo.CurrentCulture;

            foreach (var f in filas)
            {
                int ri = filaIdx[f];
                for (int c = 1; c <= c1; c++)
                {
                    if (cubiertas.Contains(K(f, c))) continue;
                    var (fs, cs) = combinadaDe.TryGetValue(K(f, c), out var sp) ? sp : (1, 1);
                    var x = h.Get(f, c);
                    var e = est.De(h.EstiloDe(f, c));

                    // fondo, bordes y zona de clic
                    var fondo = new Border
                    {
                        Background = e.Fondo != null ? new SolidColorBrush(Argb(e.Fondo.Value)) : Brushes.Transparent,
                        BorderBrush = cuadricula, BorderThickness = cuadricula == null ? new Thickness(0) : new Thickness(0, 0, 1, 1),
                        Cursor = Cursors.Hand, Tag = (f, c),
                    };
                    fondo.MouseLeftButtonDown += Clic;
                    Poner(fondo, ri, c, fs, cs);
                    var b = e.Borde;
                    if (b.Izq != null || b.Der != null || b.Sup != null || b.Inf != null)
                        Poner(new Border
                        {
                            IsHitTestVisible = false,
                            BorderBrush = Tinta(b.CInf ?? b.CSup ?? b.CIzq ?? b.CDer, osc && e.Fondo == null),
                            BorderThickness = new Thickness(Grosor(b.Izq), Grosor(b.Sup), Grosor(b.Der), Grosor(b.Inf)),
                            Margin = new Thickness(-Grosor(b.Izq) / 2, -Grosor(b.Sup) / 2, -Grosor(b.Der) / 2, -Grosor(b.Inf) / 2),
                        }, ri, c, fs, cs);

                    // texto (si no está combinada ni ajustada y está alineada a la izquierda, se desborda sobre las vacías de la derecha)
                    datos.TryGetValue(K(f, c), out var ds);
                    string texto = Estilos.Mostrar(x, e, cul);
                    bool medido = false;
                    if (verMedido.IsChecked == true && ds != null && ds.Count == 1 && s.Resultados.TryGetValue(ds[0].Clave, out var res) && res.Valor != null)
                    {
                        texto = res.Valor.Value.ToString("0.###", cul);
                        medido = true;
                    }
                    if (texto.Length > 0)
                    {
                        bool numero = x?.Numero != null;
                        string ah = e.AlinH;
                        if (ah == "" || ah == "general") ah = numero ? "right" : "left";
                        int span = cs;
                        if (cs == 1 && fs == 1 && !e.Ajustar && ah == "left")
                            while (c + span <= c1 && string.IsNullOrEmpty(h.Get(f, c + span)?.Texto) && !cubiertas.Contains(K(f, c + span)) && !combinadaDe.ContainsKey(K(f, c + span))) span++;
                        var tb = new TextBlock
                        {
                            Text = texto,
                            FontFamily = new FontFamily(e.Fuente.Nombre + ", Calibri, Arial"),
                            FontSize = Math.Max(6, e.Fuente.Tamano * 96 / 72),
                            FontWeight = e.Fuente.Negrita ? FontWeights.Bold : FontWeights.Normal,
                            FontStyle = e.Fuente.Cursiva || medido ? FontStyles.Italic : FontStyles.Normal,
                            Foreground = medido ? Tema.B("Medido") : Tinta(e.Fuente.Color, osc && e.Fondo == null),
                            TextWrapping = e.Ajustar ? TextWrapping.Wrap : TextWrapping.NoWrap,
                            TextTrimming = TextTrimming.None,
                            HorizontalAlignment = ah == "center" || ah == "centerContinuous" ? HorizontalAlignment.Center : ah == "right" ? HorizontalAlignment.Right : ah == "fill" || ah == "justify" ? HorizontalAlignment.Stretch : HorizontalAlignment.Left,
                            VerticalAlignment = e.AlinV == "top" ? VerticalAlignment.Top : e.AlinV == "center" ? VerticalAlignment.Center : VerticalAlignment.Bottom,
                            TextAlignment = ah == "center" || ah == "centerContinuous" ? TextAlignment.Center : ah == "right" ? TextAlignment.Right : TextAlignment.Left,
                            Margin = new Thickness(2 + e.Sangria * 9, 0, 2, 1),
                            IsHitTestVisible = false,
                        };
                        if (e.Fuente.Subrayado) tb.TextDecorations = TextDecorations.Underline;
                        if (Math.Abs(e.Rotacion - 90) < 1 || e.Rotacion == 255) tb.LayoutTransform = new RotateTransform(-90);
                        var clip = new Border { Child = tb, ClipToBounds = true, IsHitTestVisible = false };
                        Poner(clip, ri, c, fs, span);
                    }

                    // marca de estado y marco de selección de los datos vinculables
                    if (ds != null)
                    {
                        var estado = ds.Select(s.Estado).OrderByDescending(Gravedad).First();
                        var esquina = new Polygon
                        {
                            Points = new PointCollection { new Point(0, 0), new Point(9, 0), new Point(0, 9) },
                            Fill = estado == EstadoDato.SinRegla ? new SolidColorBrush(Color.FromArgb(0x70, 0x90, 0x90, 0x90)) : pincel(estado),
                            Stroke = estado == EstadoDato.SinRegla ? null : Brushes.DimGray, StrokeThickness = 0.5,
                            HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top, IsHitTestVisible = false,
                        };
                        Poner(esquina, ri, c, fs, cs);
                        fondo.ToolTip = Ayuda(ds);
                        if (ds.Any(d => marcadas.Contains(d.Clave)))
                            Poner(new Border { BorderBrush = Brushes.DodgerBlue, BorderThickness = new Thickness(2), Background = new SolidColorBrush(Color.FromArgb(0x30, 0x1E, 0x90, 0xFF)), IsHitTestVisible = false }, ri, c, fs, cs);
                    }
                    else if (x?.Formula != null) fondo.ToolTip = RefXl.Ref(f, c) + "  =" + x.Formula;

                    var marco = new Border { BorderBrush = new SolidColorBrush(Color.FromRgb(0x21, 0x73, 0x46)), BorderThickness = new Thickness(2), Margin = new Thickness(-1), IsHitTestVisible = false, Visibility = Visibility.Collapsed };
                    Panel.SetZIndex(marco, 100);
                    marcos[K(f, c)] = marco;
                    Poner(marco, ri, c, fs, cs);
                }
            }
            var sel = seleccion == null ? null : s.DatoPorClave(seleccion, false);
            if (sel != null) Seleccionar(sel);
        }

        static int Gravedad(EstadoDato e) => e switch { EstadoDato.Difiere => 5, EstadoDato.SinObjetos => 4, EstadoDato.Propuesta => 3, EstadoDato.Ok => 2, _ => 1 };

        string Ayuda(List<DatoXl> ds)
        {
            var sb = new System.Text.StringBuilder();
            foreach (var d in ds)
            {
                if (sb.Length > 0) sb.Append("\n\n");
                sb.Append(d.Etiqueta).Append(" · ").Append(d.Descripcion).Append(" · ").Append(d.Encabezado).Append(" (").Append(d.Unidad).Append(")");
                sb.Append("\nExcel: ").Append(d.Valor.ToString("0.###"));
                if (s.Resultados.TryGetValue(d.Clave, out var r)) sb.Append("   Medido: ").Append(r.Valor?.ToString("0.###") ?? "—").Append("   (").Append(r.Objetos).Append(" objetos)");
                var c = s.Celda(d);
                sb.Append("\n").Append(Comparar.Texto(s.Estado(d)));
                if (c != null) sb.Append("\nRegla: ").Append(c.Regla.Resumen());
            }
            return sb.ToString();
        }

        void Clic(object sender, MouseButtonEventArgs e)
        {
            if (!(sender is FrameworkElement fe) || !(fe.Tag is ValueTuple<int, int> t)) return;
            var (f, c) = t;
            var ds = partida == null ? new List<DatoXl>() : s.DatosDe(partida).Where(d => d.Fila == f && d.Col == c).OrderBy(d => d.Sub).ToList();
            if (ds.Count > 1 && e.ClickCount == 1)
            {
                // un número dentro de la fórmula: elegir cuál
                var menu = new ContextMenu();
                foreach (var d in ds)
                {
                    var it = new MenuItem { Header = d.Etiqueta + "  = " + d.Valor.ToString("0.###") + (s.Celda(d) != null ? "   · " + s.Celda(d).Regla.Resumen() : "") };
                    var dd = d;
                    it.Click += (a, b) => Elegir(dd);
                    menu.Items.Add(it);
                }
                menu.PlacementTarget = fe;
                menu.IsOpen = true;
                e.Handled = true;
                return;
            }
            var dato = ds.FirstOrDefault() ?? s.DatoPorClave(s.Hoja + "!" + RefXl.Ref(f, c));
            if (dato == null) return;
            if (e.ClickCount >= 2) { Abrir?.Invoke(dato); e.Handled = true; return; }
            Elegir(dato);
        }

        void Elegir(DatoXl d)
        {
            Seleccionar(d);
            Elegido?.Invoke(d);
        }

        // ---------------------------------------------------------------- ayudas

        void Poner(UIElement u, int fila, int col, int fs = 1, int cs = 1)
        {
            Grid.SetRow(u, fila); Grid.SetColumn(u, col);
            if (fs > 1) Grid.SetRowSpan(u, fs);
            if (cs > 1) Grid.SetColumnSpan(u, cs);
            hoja.Children.Add(u);
        }

        static TextBlock Rotulo(string t) => new TextBlock { Text = t, FontSize = 11, Foreground = Tema.B("Texto2"), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };

        /// <summary>Color de tinta de la hoja: en papel oscuro, el negro y los grises muy oscuros pasan al color de texto del tema.</summary>
        static Brush Tinta(uint? color, bool papelOscuro)
        {
            uint v = color ?? 0xFF000000;
            if (papelOscuro)
            {
                var c = Argb(v);
                if (0.299 * c.R + 0.587 * c.G + 0.114 * c.B < 90) return Tema.B("TintaHoja");
            }
            return new SolidColorBrush(Argb(v));
        }

        /// <summary>Ancho de columna de Excel (caracteres de la fuente normal) a píxeles a 96 ppp.</summary>
        static double AnchoPx(double w) => w <= 0 ? 0 : Math.Truncate(((256 * w + Math.Truncate(128.0 / 7)) / 256) * 7);

        static double Grosor(string estilo) => estilo switch
        {
            null => 0, "thin" => 1, "hair" => 1, "dotted" => 1, "dashed" => 1, "dashDot" => 1, "dashDotDot" => 1,
            "medium" => 2, "mediumDashed" => 2, "mediumDashDot" => 2, "mediumDashDotDot" => 2, "slantDashDot" => 2,
            "thick" => 3, "double" => 3, _ => 1,
        };

        static Color Argb(uint v) => Color.FromArgb(0xFF, (byte)(v >> 16), (byte)(v >> 8), (byte)v);
    }
}
