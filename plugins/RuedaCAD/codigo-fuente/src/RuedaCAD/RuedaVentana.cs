using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Threading;
using WpfPath = System.Windows.Shapes.Path;

namespace RuedaCAD
{
    /// <summary>
    /// La rueda: ventana WPF transparente, sin bordes y siempre encima, que captura el ratón
    /// mientras está abierta. Elige el sector por el ÁNGULO entre el centro y el cursor
    /// (y por la distancia, si hay segundo anillo).
    /// </summary>
    internal sealed class RuedaVentana : Window
    {
        private sealed class Celda
        {
            public Sector S;
            public int Anillo, Indice;     // Indice = posición dentro de su anillo
            public double AngC, Paso, RIn, ROut;
            public Canvas Grupo;
            public WpfPath Cuna;
            public TranslateTransform Tt;
            public TextBlock Etiqueta;
            public WpfPath IconoTrazo;
            public TextBlock IconoLetras;
            public Brush Hover;
        }

        /// <summary>Rueda ya construida (visuales listos). Se guarda en caché: abrirla otra vez no crea nada.</summary>
        private sealed class Vista
        {
            public Rueda Rueda;
            public Tema Tema;
            public Canvas Lienzo, Capa;
            public List<Celda> Celdas;
            public double S, C, R0, R1, R2, Rmax, Muerta, Esc;
            public WpfPath Puntero;
            public RotateTransform PunteroRot;
            public TextBlock HubTitulo, HubSub, HubPie;
        }

        private readonly Dictionary<Rueda, Vista> vistas = new Dictionary<Rueda, Vista>();
        private Config cacheCfg;
        private string cacheTema;
        private Vista vista;
        private Canvas destino;          // lienzo en construcción
        private IntPtr duenio;

        // ---- estado
        private Config cfg;
        private Tema tema;
        private Rueda actual;
        private readonly Stack<Rueda> pila = new Stack<Rueda>();
        private List<Celda> celdas = new List<Celda>();
        private Celda hover;
        private bool abierta, cerrando, modoMantener, cursorMovido;
        private DateTime t0;
        private Disparador disp;
        private Native.POINT cursorOriginal;
        private string contexto = "";
        private string mensaje;
        private Native.POINT centro;   // centro de la rueda en píxeles de pantalla

        // ---- geometría (DIPs)
        private double S, C, R0, R1, R2, Rmax, Muerta;
        private double SV;   // lado de la ventana (el de la rueda más grande)
        private double Esc;

        // ---- visuales
        private readonly Canvas raiz = new Canvas();
        private Canvas capa = new Canvas();
        private readonly ScaleTransform escalaAnim = new ScaleTransform(1, 1);
        private WpfPath puntero;
        private RotateTransform punteroRot;
        private TextBlock hubTitulo, hubSub, hubPie;

        public static Sector Ultimo;
        public Action<Sector> AlEjecutar;
        public bool Abierta => abierta;

        public RuedaVentana()
        {
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            ShowInTaskbar = false;
            Topmost = true;
            ResizeMode = ResizeMode.NoResize;
            ShowActivated = true;
            WindowStartupLocation = WindowStartupLocation.Manual;
            Title = "RuedaCAD";
            Content = raiz;
            raiz.Focusable = true;
            raiz.Background = Brushes.Transparent;
            raiz.RenderTransform = escalaAnim;
            TextOptions.SetTextFormattingMode(raiz, TextFormattingMode.Display);
            TextOptions.SetTextRenderingMode(raiz, TextRenderingMode.Grayscale);
            SourceInitialized += (s, e) =>
            {
                // ventana de herramientas: no aparece en Alt+Tab
                var h = new WindowInteropHelper(this).Handle;
                Native.SetWindowLongPtr(h, Native.GWL_EXSTYLE, new IntPtr(Native.GetWindowLongPtr(h, Native.GWL_EXSTYLE).ToInt64() | Native.WS_EX_TOOLWINDOW));
            };

            PreviewMouseMove += (s, e) => { if (abierta) Actualizar(e.GetPosition(vista.Lienzo)); };
            PreviewMouseDown += OnMouseDown;
            PreviewMouseUp += OnMouseUp;
            PreviewMouseWheel += OnMouseWheel;
            PreviewKeyDown += OnKeyDown;
            PreviewKeyUp += OnKeyUp;
            Deactivated += (s, e) => { if (abierta && !cerrando && (DateTime.Now - t0).TotalMilliseconds > 250) Cerrar(null); };
            LostMouseCapture += (s, e) =>
            {
                if (!abierta || cerrando) return;
                Dispatcher.BeginInvoke(new Action(() => { if (abierta && !cerrando && !raiz.CaptureMouse()) Cerrar(null); }));
            };
        }

        /// <summary>
        /// Deja todo listo antes de la primera pulsación: crea la ventana, la muestra fuera de la pantalla y
        /// totalmente transparente (así WPF ya tiene su superficie de dibujo) y construye todas las ruedas.
        /// Se llama al cargar el plugin y cada vez que cambia la configuración.
        /// </summary>
        public void Precalentar(IntPtr owner, Config c)
        {
            if (abierta) return;
            duenio = owner;
            var h = new WindowInteropHelper(this);
            if (owner != IntPtr.Zero && h.Owner != owner) h.Owner = owner;
            h.EnsureHandle();
            cfg = c;
            Invalidar();
            foreach (var r in c.Ruedas) ObtenerVista(r);
            if (!IsVisible)
            {
                raiz.Opacity = 0;
                Left = -32000; Top = -32000;
                var v = ObtenerVista(c.Buscar(c.RuedaPrincipal) ?? c.Ruedas[0]);
                ActivarVista(v);
                Width = Height = SV;
                ShowActivated = false;
                Show();
                ShowActivated = true;
            }
        }

        private void Invalidar()
        {
            string t = Tema.Clave(cfg);
            if (cacheCfg == cfg && cacheTema == t) return;
            vistas.Clear();
            SV = 0;
            cacheCfg = cfg;
            cacheTema = t;
        }

        // =====================================================================
        // Abrir / cerrar
        // =====================================================================

        public void Abrir(Config c, Rueda r, Disparador d, bool teclaMantenida, string textoContexto, IntPtr owner, Native.POINT centroFisico)
        {
            if (abierta) Cerrar(null);
            cfg = c;
            disp = d;
            modoMantener = teclaMantenida;
            contexto = textoContexto ?? "";
            mensaje = null;
            t0 = DateTime.Now;
            pila.Clear();
            Invalidar();
            foreach (var rr in cfg.Ruedas) ObtenerVista(rr);   // ya están en caché salvo la primera vez
            cursorOriginal = Native.Cursor();
            cursorMovido = false;

            var helper = new WindowInteropHelper(this);
            if (owner != IntPtr.Zero && helper.Owner != owner) helper.Owner = owner;
            duenio = owner;
            helper.EnsureHandle();

            Construir(r, false);

            centro = centroFisico;
            abierta = true;
            // la ventana ya está visible (fuera de la pantalla y transparente): solo se mueve, sin Show
            raiz.BeginAnimation(OpacityProperty, null);
            raiz.Opacity = cfg.Animacion && cfg.AnimacionMs > 0 ? 0 : 1;
            if (!IsVisible) { Left = -32000; Top = -32000; Width = Height = SV; Show(); }
            Ubicar();
            Activate();
            raiz.Focus();
            Keyboard.Focus(raiz);
            UpdateLayout();
            raiz.CaptureMouse();

            if (cfg.CentrarCursor) CentrarCursor();
            Actualizar(Mouse.GetPosition(vista.Lienzo));

            if (cfg.Animacion && cfg.AnimacionMs > 0)
            {
                var dur = new Duration(TimeSpan.FromMilliseconds(cfg.AnimacionMs));
                var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
                escalaAnim.BeginAnimation(ScaleTransform.ScaleXProperty, new DoubleAnimation(0.82, 1, dur) { EasingFunction = ease });
                escalaAnim.BeginAnimation(ScaleTransform.ScaleYProperty, new DoubleAnimation(0.82, 1, dur) { EasingFunction = ease });
                raiz.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, dur));
            }
        }

        /// <summary>
        /// Ajusta tamaño y posición para que el centro de la rueda quede en "centro" (píxeles de pantalla).
        /// Se usa la escala que WPF aplica a esta ventana (ajuste de escala de Windows), no la del sistema.
        /// </summary>
        private void Ubicar()
        {
            Width = Height = SV;
            for (int intento = 0; intento < 2; intento++)
            {
                var src = PresentationSource.FromVisual(this);
                Matrix m = src?.CompositionTarget != null ? src.CompositionTarget.TransformFromDevice : Matrix.Identity;
                Point c = m.Transform(new Point(centro.X, centro.Y));
                double l = c.X - SV / 2, t = c.Y - SV / 2;
                if (Math.Abs(Left - l) < 0.5 && Math.Abs(Top - t) < 0.5) break;
                Left = l;
                Top = t;   // al cambiar de monitor puede cambiar la escala: se repite una vez
            }
        }

        private void CentrarCursor()
        {
            try
            {
                Point p = vista.Lienzo.PointToScreen(new Point(C, C));
                Native.SetCursorPos((int)Math.Round(p.X), (int)Math.Round(p.Y));
                cursorMovido = true;
            }
            catch { }
        }

        public void Cerrar(Sector ejecutar)
        {
            if (!abierta || cerrando) return;
            cerrando = true;
            try
            {
                abierta = false;
                raiz.ReleaseMouseCapture();
                escalaAnim.BeginAnimation(ScaleTransform.ScaleXProperty, null);
                escalaAnim.BeginAnimation(ScaleTransform.ScaleYProperty, null);
                raiz.BeginAnimation(OpacityProperty, null);
                // en lugar de Hide (que obliga a recrear la superficie al volver a mostrar y produce parpadeo):
                // se vuelve transparente y, después de dibujarse así, se aparca fuera de la pantalla
                raiz.Opacity = 0;
                Dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(() =>
                {
                    if (!abierta) { Left = -32000; Top = -32000; }
                }));
                if (duenio != IntPtr.Zero) Native.SetForegroundWindow(duenio);
                if (cfg.RestaurarCursor || cursorMovido) Native.SetCursorPos(cursorOriginal.X, cursorOriginal.Y);
                if (ejecutar != null) Ultimo = ejecutar;
            }
            finally { cerrando = false; }
            AlEjecutar?.Invoke(ejecutar);
        }

        // =====================================================================
        // Construcción de la rueda
        // =====================================================================

        private void Construir(Rueda r, bool animar)
        {
            actual = r;
            ActivarVista(ObtenerVista(r));
            ActualizarHub();

            if (animar && cfg.Animacion)
            {
                var dur = new Duration(TimeSpan.FromMilliseconds(Math.Max(60, cfg.AnimacionMs * 0.8)));
                var st = new ScaleTransform(0.9, 0.9, C, C);
                capa.RenderTransform = st;
                var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
                st.BeginAnimation(ScaleTransform.ScaleXProperty, new DoubleAnimation(0.9, 1, dur) { EasingFunction = ease });
                st.BeginAnimation(ScaleTransform.ScaleYProperty, new DoubleAnimation(0.9, 1, dur) { EasingFunction = ease });
                capa.BeginAnimation(OpacityProperty, new DoubleAnimation(0.2, 1, dur));
            }
            else
            {
                capa.RenderTransform = null;
                capa.BeginAnimation(OpacityProperty, null);
                capa.Opacity = 1;
            }
        }

        private Vista ObtenerVista(Rueda r)
        {
            if (!vistas.TryGetValue(r, out Vista v)) { v = CrearVista(r); vistas[r] = v; SV = Math.Max(SV, v.S); }
            return v;
        }

        /// <summary>Pone en la ventana una rueda ya construida y deja todos sus sectores en estado normal.</summary>
        private void ActivarVista(Vista v)
        {
            if (hover != null) PonerHover(null);
            vista = v;
            actual = v.Rueda;
            tema = v.Tema;
            celdas = v.Celdas;
            capa = v.Capa;
            S = v.S; C = v.C; R0 = v.R0; R1 = v.R1; R2 = v.R2; Rmax = v.Rmax; Muerta = v.Muerta; Esc = v.Esc;
            puntero = v.Puntero; punteroRot = v.PunteroRot;
            hubTitulo = v.HubTitulo; hubSub = v.HubSub; hubPie = v.HubPie;
            puntero.Visibility = Visibility.Hidden;
            if (raiz.Children.Count != 1 || raiz.Children[0] != v.Lienzo)
            {
                raiz.Children.Clear();
                raiz.Children.Add(v.Lienzo);
            }
            // la ventana tiene siempre el tamaño de la rueda más grande: cambiar de subrueda no la redimensiona
            if (SV < S) SV = S;
            Canvas.SetLeft(v.Lienzo, (SV - S) / 2);
            Canvas.SetTop(v.Lienzo, (SV - S) / 2);
            raiz.Width = raiz.Height = SV;
            escalaAnim.CenterX = escalaAnim.CenterY = SV / 2;
        }

        private double Radio(double propio, double general) => (propio > 0 ? propio : general);

        /// <summary>Construye los visuales de una rueda (solo la primera vez; después sale de la caché).</summary>
        private Vista CrearVista(Rueda r)
        {
            actual = r;
            tema = Tema.Crear(cfg, r.ColorAcento);
            celdas = new List<Celda>();
            destino = new Canvas();
            capa = new Canvas();

            var a1 = r.DelAnillo(1);
            var a2 = r.DelAnillo(2);
            if (a1.Count == 0 && a2.Count > 0) { a1 = a2; a2 = new List<Sector>(); }

            Esc = cfg.Escala * (r.Escala > 0 ? r.Escala : 1);
            R0 = Radio(r.RadioInterior, cfg.RadioInterior) * Esc;
            R1 = Math.Max(R0 + 40 * Esc, Radio(r.RadioExterior, cfg.RadioExterior) * Esc);
            // solo si la rueda lo pide: agrandar el anillo cuando hay muchos sectores
            if (r.AutoAgrandar && a1.Count > 8)
            {
                double minArc = 72 * Esc;
                double need = minArc * a1.Count / (2 * Math.PI) + (R1 - R0) / 2;
                if (need > (R0 + R1) / 2) R1 = Math.Min(R1 + (need - (R0 + R1) / 2) * 2, 420 * Esc);
            }
            R2 = a2.Count > 0 ? R1 + Radio(r.AnchoAnillo2, cfg.AnchoAnillo2) * Esc : 0;
            Rmax = R2 > 0 ? R2 : R1;
            Muerta = Math.Min(cfg.ZonaMuerta * Esc, R0);
            S = Math.Ceiling(2 * (Rmax + (cfg.Sombra ? 22 : 6) * Esc));
            C = S / 2;
            destino.Width = destino.Height = S;
            TextOptions.SetTextFormattingMode(destino, TextFormattingMode.Display);

            // sombra y fondo
            if (cfg.Sombra)
            {
                var sombra = new Ellipse
                {
                    Width = 2 * (Rmax + 18 * Esc), Height = 2 * (Rmax + 18 * Esc),
                    Fill = new RadialGradientBrush
                    {
                        GradientStops = {
                            new GradientStop(((SolidColorBrush)tema.Sombra0).Color, (Rmax - 6 * Esc) / (Rmax + 18 * Esc)),
                            new GradientStop(Colors.Transparent, 1.0)
                        }
                    }
                };
                Poner(sombra, C - sombra.Width / 2, C - sombra.Height / 2);
            }
            var fondo = new Ellipse
            {
                Width = 2 * (Rmax + 3 * Esc), Height = 2 * (Rmax + 3 * Esc), Fill = tema.Fondo,
                Stroke = tema.AcentoSuave, StrokeThickness = 1.2 * Esc
            };
            Poner(fondo, C - fondo.Width / 2, C - fondo.Height / 2);

            destino.Children.Add(capa);
            CrearAnillo(a1, 1, R0 + 3 * Esc, R1);
            if (a2.Count > 0) CrearAnillo(a2, 2, R1 + 3 * Esc, R2);
            CrearHub();

            return new Vista
            {
                Rueda = r, Tema = tema, Lienzo = destino, Capa = capa, Celdas = celdas,
                S = S, C = C, R0 = R0, R1 = R1, R2 = R2, Rmax = Rmax, Muerta = Muerta, Esc = Esc,
                Puntero = puntero, PunteroRot = punteroRot, HubTitulo = hubTitulo, HubSub = hubSub, HubPie = hubPie
            };
        }

        private void Poner(UIElement e, double x, double y, Canvas en = null)
        {
            Canvas.SetLeft(e, x);
            Canvas.SetTop(e, y);
            (en ?? destino).Children.Add(e);
        }

        private Point P(double r, double angDeg)
        {
            double a = angDeg * Math.PI / 180;
            return new Point(C + r * Math.Cos(a), C - r * Math.Sin(a));
        }

        private double AnguloSector(int i, double paso) =>
            actual.Horario ? actual.AnguloInicial - i * paso : actual.AnguloInicial + i * paso;

        private Geometry Cuna(double angC, double paso, double rIn, double rOut)
        {
            double gapPx = cfg.Separacion * Esc;
            double gOut = gapPx / rOut * 180 / Math.PI, gIn = gapPx / Math.Max(rIn, 1) * 180 / Math.PI;
            double half = Math.Min(paso / 2, 179.9);
            double aO0 = angC - half + gOut, aO1 = angC + half - gOut;
            double aI0 = angC - half + gIn, aI1 = angC + half - gIn;
            bool grandeO = (aO1 - aO0) > 180, grandeI = (aI1 - aI0) > 180;
            var f = new PathFigure { StartPoint = P(rOut, aO0), IsClosed = true, IsFilled = true };
            f.Segments.Add(new ArcSegment(P(rOut, aO1), new Size(rOut, rOut), 0, grandeO, SweepDirection.Counterclockwise, true));
            f.Segments.Add(new LineSegment(P(rIn, aI1), true));
            f.Segments.Add(new ArcSegment(P(rIn, aI0), new Size(rIn, rIn), 0, grandeI, SweepDirection.Clockwise, true));
            var g = new PathGeometry();
            g.Figures.Add(f);
            g.Freeze();
            return g;
        }

        private void CrearAnillo(List<Sector> lista, int anillo, double rIn, double rOut)
        {
            int n = lista.Count;
            double paso = 360.0 / n;
            double rMid = (rIn + rOut) / 2;
            double ancho = rOut - rIn;
            double arco = Math.Min(rMid * paso * Math.PI / 180, 2 * rMid);
            double cw = Math.Max(40 * Esc, Math.Min(arco - 8 * Esc, ancho * 1.5));
            double ch = ancho - 8 * Esc;
            // sectores estrechos: texto e icono algo más pequeños en lugar de agrandar la rueda
            double ajuste = Math.Max(0.72, Math.Min(1, cw / (80 * Esc)));
            string modo = (cfg.Etiquetas ?? "").Trim().ToLowerInvariant();
            bool verIcono = cfg.MostrarIconos && modo != "solotexto";
            bool verTexto = modo != "soloicono";

            for (int i = 0; i < n; i++)
            {
                var s = lista[i];
                var cel = new Celda { S = s, Anillo = anillo, Indice = i, Paso = paso, AngC = AnguloSector(i, paso), RIn = rIn, ROut = rOut };
                var acento = string.IsNullOrWhiteSpace(s.Color) ? null : Tema.B(Tema.Parse(s.Color, tema.AcentoColor));
                cel.Hover = acento != null ? Tema.B(Color.FromArgb(0xE6, ((SolidColorBrush)acento).Color.R,
                    ((SolidColorBrush)acento).Color.G, ((SolidColorBrush)acento).Color.B)) : tema.SectorHover;

                cel.Grupo = new Canvas { Width = S, Height = S, Opacity = s.EsVacio ? 0.45 : 1 };
                cel.Tt = new TranslateTransform();
                cel.Grupo.RenderTransform = cel.Tt;
                cel.Cuna = new WpfPath
                {
                    Data = Cuna(cel.AngC, paso, rIn, rOut),
                    Fill = tema.Sector,
                    Stroke = tema.SectorBorde,
                    StrokeThickness = 1
                };
                cel.Grupo.Children.Add(cel.Cuna);

                // franja de color propia o marca de subrueda en el borde exterior
                if (acento != null || s.EsSubrueda)
                {
                    double a = Math.Min(paso / 2 - 4, 14);
                    var fr = new PathFigure { StartPoint = P(rOut - 3 * Esc, cel.AngC - a) };
                    fr.Segments.Add(new ArcSegment(P(rOut - 3 * Esc, cel.AngC + a), new Size(rOut - 3 * Esc, rOut - 3 * Esc), 0, false, SweepDirection.Counterclockwise, true));
                    var g = new PathGeometry(); g.Figures.Add(fr); g.Freeze();
                    cel.Grupo.Children.Add(new WpfPath
                    {
                        Data = g, Stroke = acento ?? tema.AcentoSuave, StrokeThickness = 3 * Esc,
                        StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round,
                        StrokeDashArray = s.EsSubrueda ? new DoubleCollection { 0.1, 2.2 } : null
                    });
                }

                // contenido: icono + etiqueta, centrado en el punto medio del sector
                var pila2 = new StackPanel { Orientation = Orientation.Vertical, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
                double icoTam = cfg.TamanoIcono * (anillo == 1 ? 1 : 0.82) * Esc * ajuste * (verTexto ? 1 : 1.25);
                if (verIcono)
                {
                    var ico = CrearIcono(s, icoTam, cel);
                    if (ico != null) { ico.Margin = new Thickness(0, 0, 0, 3 * Esc); pila2.Children.Add(ico); }
                }
                cel.Etiqueta = new TextBlock
                {
                    Text = string.IsNullOrWhiteSpace(s.Etiqueta) ? (s.EsSubrueda ? s.Rueda : s.Comando) : s.Etiqueta,
                    FontFamily = Fuente(), FontSize = cfg.TamanoTexto * Esc * (anillo == 1 ? 1 : 0.9) * ajuste,
                    Visibility = verTexto ? Visibility.Visible : Visibility.Collapsed,
                    Foreground = tema.Texto, TextAlignment = TextAlignment.Center,
                    TextWrapping = anillo == 1 ? TextWrapping.Wrap : TextWrapping.NoWrap,
                    TextTrimming = TextTrimming.CharacterEllipsis,
                    MaxWidth = cw, MaxHeight = cfg.TamanoTexto * Esc * ajuste * 2.7,
                    HorizontalAlignment = HorizontalAlignment.Center
                };
                pila2.Children.Add(cel.Etiqueta);
                var caja = new Grid { Width = cw, Height = ch, IsHitTestVisible = false };
                caja.Children.Add(pila2);
                Point m = P(rMid, cel.AngC);
                Poner(caja, m.X - cw / 2, m.Y - ch / 2, cel.Grupo);

                // insignia: tecla propia o número
                string ins = !string.IsNullOrWhiteSpace(s.Tecla) ? s.Tecla.Trim().ToUpperInvariant()
                           : (cfg.MostrarNumeros && anillo == 1 && i < 9 ? (i + 1).ToString() : null);
                if (ins != null && cfg.MostrarNumeros)
                {
                    var tb = new TextBlock { Text = ins, FontFamily = Fuente(), FontSize = 9 * Esc, FontWeight = FontWeights.SemiBold, Foreground = tema.Insignia };
                    double ra = rIn + 8 * Esc;
                    double da = Math.Min(paso / 2 - 3, 9 * 60 / Math.Max(ra, 1)) ;
                    Point pi = P(ra, cel.AngC + (actual.Horario ? da : -da));
                    tb.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
                    Poner(tb, pi.X - tb.DesiredSize.Width / 2, pi.Y - tb.DesiredSize.Height / 2, cel.Grupo);
                }

                capa.Children.Add(cel.Grupo);
                celdas.Add(cel);
            }
        }

        private FontFamily fuenteCache;
        private string fuenteNombre;
        private FontFamily Fuente()
        {
            if (fuenteCache == null || fuenteNombre != cfg.Fuente)
            {
                fuenteNombre = cfg.Fuente;
                try { fuenteCache = new FontFamily(string.IsNullOrWhiteSpace(cfg.Fuente) ? "Segoe UI" : cfg.Fuente); }
                catch { fuenteCache = new FontFamily("Segoe UI"); }
            }
            return fuenteCache;
        }

        private static readonly Dictionary<string, ImageSource> imagenes = new Dictionary<string, ImageSource>(StringComparer.OrdinalIgnoreCase);

        private FrameworkElement CrearIcono(Sector s, double tam, Celda cel)
        {
            string ico = s.Icono?.Trim() ?? "";
            if (ico.Length == 0 && s.EsSubrueda) ico = "mas";
            if (ico.Length == 0) ico = Adivinar.Icono(s.Comando);

            string trazo = Iconos.Trazo(ico);
            if (trazo != null)
            {
                try
                {
                    var g = Geometry.Parse(trazo);
                    var p = new WpfPath
                    {
                        Data = g, Stroke = tema.Texto, StrokeThickness = 1.6,
                        StrokeLineJoin = PenLineJoin.Round, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round,
                        // el trazo se dibuja en 24x24 y se escala con LayoutTransform
                        Width = 24, Height = 24, Stretch = Stretch.None,
                        LayoutTransform = new ScaleTransform(tam / 24, tam / 24),
                        HorizontalAlignment = HorizontalAlignment.Center
                    };
                    cel.IconoTrazo = p;
                    return p;
                }
                catch { }
            }

            if (ico.Length > 3 && (ico.EndsWith(".png", StringComparison.OrdinalIgnoreCase) || ico.EndsWith(".ico", StringComparison.OrdinalIgnoreCase)
                || ico.EndsWith(".jpg", StringComparison.OrdinalIgnoreCase) || ico.EndsWith(".bmp", StringComparison.OrdinalIgnoreCase)))
            {
                string ruta = System.IO.Path.IsPathRooted(ico) ? ico : System.IO.Path.Combine(Config.Carpeta, ico);
                if (!imagenes.TryGetValue(ruta, out ImageSource img))
                {
                    try
                    {
                        if (File.Exists(ruta))
                        {
                            var bi = new BitmapImage();
                            bi.BeginInit();
                            bi.CacheOption = BitmapCacheOption.OnLoad;
                            bi.UriSource = new Uri(ruta, UriKind.Absolute);
                            bi.EndInit();
                            bi.Freeze();
                            img = bi;
                        }
                    }
                    catch { img = null; }
                    imagenes[ruta] = img;
                }
                if (img != null) return new Image { Source = img, Width = tam, Height = tam, HorizontalAlignment = HorizontalAlignment.Center };
            }

            // letras
            string letras = ico.Length > 0 && ico.Length <= 3 ? ico : Iniciales(s);
            if (string.IsNullOrEmpty(letras)) return null;
            var tb = new TextBlock
            {
                Text = letras, FontFamily = Fuente(), FontWeight = FontWeights.Bold,
                FontSize = tam * (letras.Length > 2 ? 0.5 : 0.62), Foreground = tema.Texto,
                HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center
            };
            cel.IconoLetras = tb;
            var b = new Border
            {
                Width = tam, Height = tam, CornerRadius = new CornerRadius(4 * Esc),
                BorderBrush = tema.TextoSuave, BorderThickness = new Thickness(1.2), Child = tb,
                HorizontalAlignment = HorizontalAlignment.Center
            };
            return b;
        }

        private static string Iniciales(Sector s)
        {
            string t = (s.Etiqueta ?? "").Trim();
            if (t.Length == 0) t = (s.Comando ?? "").Trim().TrimStart('_', '.', '\'', '(', 'c', ':');
            var partes = t.Split(new[] { ' ', '.', '-' }, StringSplitOptions.RemoveEmptyEntries);
            if (partes.Length >= 2) return (partes[0].Substring(0, 1) + partes[1].Substring(0, 1)).ToUpperInvariant();
            return t.Length >= 2 ? t.Substring(0, 2).ToUpperInvariant() : t.ToUpperInvariant();
        }

        private void CrearHub()
        {
            double rh = R0 - 3 * Esc;
            var hub = new Ellipse { Width = 2 * rh, Height = 2 * rh, Fill = tema.Hub, Stroke = tema.HubBorde, StrokeThickness = 1 };
            Poner(hub, C - rh, C - rh);

            // indicador de dirección (arco + punta) que sigue al cursor
            var g = new PathGeometry();
            var arc = new PathFigure { StartPoint = P(rh - 1, -22) };
            arc.Segments.Add(new ArcSegment(P(rh - 1, 22), new Size(rh - 1, rh - 1), 0, false, SweepDirection.Counterclockwise, true));
            g.Figures.Add(arc);
            var punta = new PathFigure { StartPoint = new Point(C + rh + 1, C - 5 * Esc), IsClosed = true, IsFilled = true };
            punta.Segments.Add(new LineSegment(new Point(C + rh + 7 * Esc, C), true));
            punta.Segments.Add(new LineSegment(new Point(C + rh + 1, C + 5 * Esc), true));
            g.Figures.Add(punta);
            punteroRot = new RotateTransform(0, C, C);
            puntero = new WpfPath
            {
                Data = g, Stroke = tema.Acento, Fill = tema.Acento, StrokeThickness = 3 * Esc,
                StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round,
                RenderTransform = punteroRot, Visibility = Visibility.Hidden, IsHitTestVisible = false
            };
            destino.Children.Add(puntero);

            double w = 2 * rh * 0.84;
            var sp = new StackPanel { VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center };
            hubTitulo = new TextBlock
            {
                FontFamily = Fuente(), FontSize = cfg.TamanoTexto * Esc * 1.08, FontWeight = FontWeights.SemiBold,
                Foreground = tema.Texto, TextAlignment = TextAlignment.Center, TextWrapping = TextWrapping.Wrap,
                TextTrimming = TextTrimming.CharacterEllipsis, MaxWidth = w, MaxHeight = cfg.TamanoTexto * Esc * 2.8
            };
            hubSub = new TextBlock
            {
                FontFamily = Fuente(), FontSize = Math.Max(8, cfg.TamanoTexto * Esc * 0.78),
                Foreground = tema.TextoSuave, TextAlignment = TextAlignment.Center, TextWrapping = TextWrapping.Wrap,
                TextTrimming = TextTrimming.CharacterEllipsis, MaxWidth = w, MaxHeight = cfg.TamanoTexto * Esc * 2.2,
                Margin = new Thickness(0, 2 * Esc, 0, 0)
            };
            hubPie = new TextBlock
            {
                FontFamily = Fuente(), FontSize = Math.Max(7.5, cfg.TamanoTexto * Esc * 0.7),
                Foreground = tema.Acento, TextAlignment = TextAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis,
                MaxWidth = w, Margin = new Thickness(0, 3 * Esc, 0, 0)
            };
            sp.Children.Add(hubTitulo);
            sp.Children.Add(hubSub);
            sp.Children.Add(hubPie);
            var caja = new Grid { Width = 2 * rh, Height = 2 * rh, IsHitTestVisible = false };
            caja.Children.Add(sp);
            Poner(caja, C - rh, C - rh);
        }

        private void ActualizarHub()
        {
            if (hubTitulo == null) return;
            if (!cfg.MostrarCentro && mensaje == null) { hubTitulo.Text = hubSub.Text = hubPie.Text = ""; return; }
            if (mensaje != null)
            {
                hubTitulo.Text = "⚠";
                hubSub.Text = mensaje;
                hubPie.Text = "";
                return;
            }
            if (hover != null)
            {
                var s = hover.S;
                hubTitulo.Text = string.IsNullOrWhiteSpace(s.Etiqueta) ? s.Comando : s.Etiqueta;
                if (s.EsSubrueda) hubSub.Text = "Abrir rueda ▸ " + s.Rueda;
                else if (!string.IsNullOrWhiteSpace(s.Descripcion)) hubSub.Text = s.Descripcion;
                else hubSub.Text = cfg.MostrarComando ? s.Comando : "";
                hubPie.Text = s.EsSubrueda ? "" : (cfg.MostrarComando && !string.IsNullOrWhiteSpace(s.Descripcion) ? s.Comando : "");
                return;
            }
            var ruta = pila.Reverse().Select(x => x.Nombre).Concat(new[] { actual.Nombre });
            hubTitulo.Text = actual.Nombre;
            hubSub.Text = pila.Count > 0 ? string.Join(" › ", ruta) : contexto;
            if (cfg.CentroRepiteUltimo && Ultimo != null)
                hubPie.Text = "↻ " + (string.IsNullOrWhiteSpace(Ultimo.Etiqueta) ? Ultimo.Comando : Ultimo.Etiqueta);
            else
                hubPie.Text = modoMantener ? "suelte para elegir" : (pila.Count > 0 ? "clic der. = atrás" : "Esc = cancelar");
        }

        // =====================================================================
        // Selección
        // =====================================================================

        private void Actualizar(Point p)
        {
            double dx = p.X - C, dy = p.Y - C;
            double d = Math.Sqrt(dx * dx + dy * dy);
            double ang = Math.Atan2(-dy, dx) * 180 / Math.PI;

            if (d > Muerta)
            {
                puntero.Visibility = Visibility.Visible;
                // solo se redibuja si el ángulo cambia de forma visible
                if (Math.Abs(punteroRot.Angle + ang) > 0.5) punteroRot.Angle = -ang;
            }
            else puntero.Visibility = Visibility.Hidden;

            var nueva = Hit(d, ang);
            if (nueva != hover) { mensaje = null; PonerHover(nueva); }

            // gestos al salir por el borde exterior
            if (hover != null && d > Rmax + 8 * Esc)
            {
                if (hover.S.EsSubrueda && cfg.SubruedaAlSalir) AbrirSub(hover.S.Rueda);
                else if (cfg.EjecutarAlSalir && !hover.S.EsSubrueda && !hover.S.EsVacio) Cerrar(hover.S);
            }
        }

        private Celda Hit(double d, double ang)
        {
            if (d < Muerta || celdas.Count == 0) return null;
            int anillo = (R2 > 0 && d > R1) ? 2 : 1;
            var lista = celdas.Where(c => c.Anillo == anillo).ToList();
            if (lista.Count == 0) lista = celdas;
            int idx = Geometria.IndiceSector(ang, actual.AnguloInicial, actual.Horario, lista.Count);
            return lista.FirstOrDefault(c => c.Indice == idx);
        }

        private void PonerHover(Celda c)
        {
            if (hover != null)
            {
                hover.Cuna.Fill = tema.Sector;
                hover.Cuna.Stroke = tema.SectorBorde;
                hover.Etiqueta.Foreground = tema.Texto;
                if (hover.IconoTrazo != null) hover.IconoTrazo.Stroke = tema.Texto;
                if (hover.IconoLetras != null) hover.IconoLetras.Foreground = tema.Texto;
                hover.Tt.X = hover.Tt.Y = 0;
                Panel.SetZIndex(hover.Grupo, 0);
            }
            hover = c;
            if (c != null)
            {
                c.Cuna.Fill = c.Hover;
                c.Cuna.Stroke = tema.SectorHoverBorde;
                c.Etiqueta.Foreground = tema.TextoHover;
                if (c.IconoTrazo != null) c.IconoTrazo.Stroke = tema.TextoHover;
                if (c.IconoLetras != null) c.IconoLetras.Foreground = tema.TextoHover;
                double a = c.AngC * Math.PI / 180, emp = cfg.EmpujeHover * Esc;
                c.Tt.X = emp * Math.Cos(a);
                c.Tt.Y = -emp * Math.Sin(a);
                Panel.SetZIndex(c.Grupo, 1);
            }
            ActualizarHub();
        }

        private void Elegir(Celda c)
        {
            if (c == null) return;
            if (c.S.EsSubrueda) { AbrirSub(c.S.Rueda); return; }
            if (c.S.EsVacio) return;
            Cerrar(c.S);
        }

        private void AbrirSub(string nombre)
        {
            var r = cfg.Buscar(nombre);
            if (r == null)
            {
                mensaje = "No existe la rueda \"" + nombre + "\"";
                ActualizarHub();
                return;
            }
            if (r == actual) return;
            if (pila.Contains(r)) { while (pila.Count > 0 && pila.Peek() != r) pila.Pop(); if (pila.Count > 0) pila.Pop(); }
            else pila.Push(actual);
            Construir(r, true);
            Ubicar();
            UpdateLayout();
            CentrarCursor();   // el gesto siguiente empieza otra vez desde el centro
            Actualizar(Mouse.GetPosition(vista.Lienzo));
        }

        private void Atras()
        {
            if (pila.Count == 0) { Cerrar(null); return; }
            Construir(pila.Pop(), true);
            Ubicar();
            UpdateLayout();
            CentrarCursor();
            Actualizar(Mouse.GetPosition(vista.Lienzo));
        }

        private void Mover(int delta)
        {
            if (celdas.Count == 0) return;
            int anillo = hover?.Anillo ?? 1;
            var lista = celdas.Where(c => c.Anillo == anillo).ToList();
            if (lista.Count == 0) lista = celdas;
            int i = hover == null ? (delta > 0 ? -1 : 0) : hover.Indice;
            int n = lista.Count;
            int j = ((i + delta) % n + n) % n;
            PonerHover(lista.First(c => c.Indice == j));
        }

        private void Soltar()
        {
            if (!modoMantener) return;
            modoMantener = false;
            if ((DateTime.Now - t0).TotalMilliseconds >= cfg.MantenerMs)
            {
                if (hover != null) Elegir(hover);
                else Cerrar(null);
            }
            else ActualizarHub();   // toque corto: la rueda queda abierta para elegir con clic
        }

        // =====================================================================
        // Ratón y teclado
        // =====================================================================

        private Point PosCursor() => Mouse.GetPosition(vista.Lienzo);

        private void OnMouseDown(object sender, MouseButtonEventArgs e)
        {
            if (!abierta) return;
            e.Handled = true;
            switch (e.ChangedButton)
            {
                case MouseButton.Left:
                    Actualizar(PosCursor());
                    if (hover != null) Elegir(hover);
                    else if (cfg.CentroRepiteUltimo && Ultimo != null) Cerrar(Ultimo);
                    else Cerrar(null);
                    break;
                case MouseButton.Right:
                    Atras();
                    break;
                case MouseButton.Middle:
                    Cerrar(null);
                    break;
            }
        }

        private void OnMouseUp(object sender, MouseButtonEventArgs e)
        {
            if (!abierta) return;
            e.Handled = true;
            if (disp != null && disp.XBoton != 0 &&
                ((e.ChangedButton == MouseButton.XButton1 && disp.XBoton == 1) || (e.ChangedButton == MouseButton.XButton2 && disp.XBoton == 2)))
                Soltar();
        }

        private void OnMouseWheel(object sender, MouseWheelEventArgs e)
        {
            if (!abierta) return;
            e.Handled = true;
            if (cfg.RuedaDelRatonGira) Mover(e.Delta > 0 ? -1 : 1);
        }

        private const int VK_BACK = 0x08, VK_TAB = 0x09, VK_RETURN = 0x0D, VK_ESCAPE = 0x1B, VK_SPACE = 0x20,
                          VK_LEFT = 0x25, VK_UP = 0x26, VK_RIGHT = 0x27, VK_DOWN = 0x28;

        private void OnKeyDown(object sender, KeyEventArgs e)
        {
            if (!abierta) return;
            Key k = e.Key == Key.System ? e.SystemKey : e.Key;
            e.Handled = true;
            ProcesarTecla(KeyInterop.VirtualKeyFromKey(k), true, e.IsRepeat);
        }

        private void OnKeyUp(object sender, KeyEventArgs e)
        {
            if (!abierta) return;
            Key k = e.Key == Key.System ? e.SystemKey : e.Key;
            e.Handled = true;
            ProcesarTecla(KeyInterop.VirtualKeyFromKey(k), false, false);
        }

        /// <summary>
        /// Teclado con la rueda abierta. Lo llama el filtro de mensajes de AutoCAD (así ninguna tecla se pierde en
        /// los aceleradores de AutoCAD) o, si no, los eventos de teclado de la propia ventana.
        /// </summary>
        public void ProcesarTecla(int vk, bool abajo, bool repeticion)
        {
            if (!abierta) return;
            bool disparo = disp != null && disp.Vk != 0 && vk == disp.Vk;
            if (!abajo)
            {
                if (disparo) Soltar();
                return;
            }
            if (disparo)
            {
                if (repeticion || modoMantener) return;
                // segunda pulsación con la rueda abierta: ejecuta lo señalado o cierra
                if (hover != null) Elegir(hover); else Cerrar(null);
                return;
            }
            switch (vk)
            {
                case VK_ESCAPE: Cerrar(null); return;
                case VK_BACK: Atras(); return;
                case VK_RETURN:
                case VK_SPACE:
                case VK_TAB:
                    if (hover != null) Elegir(hover);
                    return;
                case VK_LEFT: case VK_UP: Mover(-1); return;
                case VK_RIGHT: case VK_DOWN: Mover(1); return;
            }
            if (repeticion) return;

            string ch = null;
            if (vk >= 0x30 && vk <= 0x39) ch = ((char)vk).ToString();
            else if (vk >= 0x60 && vk <= 0x69) ch = ((char)('0' + vk - 0x60)).ToString();
            else if (vk >= 0x41 && vk <= 0x5A) ch = ((char)vk).ToString();
            if (ch == null) return;

            var porTecla = celdas.FirstOrDefault(c => string.Equals(c.S.Tecla?.Trim(), ch, StringComparison.OrdinalIgnoreCase));
            if (porTecla != null) { PonerHover(porTecla); Elegir(porTecla); return; }
            if (char.IsDigit(ch[0]))
            {
                int n = ch == "0" ? 10 : ch[0] - '0';
                var orden = celdas.OrderBy(c => c.Anillo).ThenBy(c => c.Indice).ToList();
                if (n - 1 < orden.Count) { PonerHover(orden[n - 1]); Elegir(orden[n - 1]); }
            }
        }
    }
}
