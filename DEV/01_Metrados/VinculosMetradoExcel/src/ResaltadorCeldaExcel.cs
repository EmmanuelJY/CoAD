// Herramienta global de MLINK Excel: Guía visual de fila/columna para la celda activa.
// - No modifica el archivo Excel (superposición WPF transparente click-through).
// - Fluidez extrema (< 1 ms al moverse entre celdas visibles usando mapa en caché de filas/columnas del viewport,
//   sondeo adaptativo a 40 ms durante scroll y traslación directa al mover la ventana de Excel).
// - Soporte completo de celdas combinadas (MergeArea): abarca todo el bloque combinado, ilumina todos los
//   encabezados de fila/columna del bloque y sigue su porción visible al hacer scroll parcial.
// - Cuando Excel tiene el foco, respeta intacto el borde verde nativo y el cuadradito de autorrelleno.
// - Cuando Excel pierde el foco (p. ej. Revisión celdas o AutoCAD), enciende un Focus Ring luminoso.
// - Permanece anclada estrictamente al plano Z de Excel (nunca aparece sobre otras aplicaciones que tapen a Excel).
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Shapes;
using System.Windows.Threading;
using Excel = Microsoft.Office.Interop.Excel;
using Uia = System.Windows.Automation;

namespace VinculosMetradoExcel
{
    /// <summary>Identidad inmutable de la celda activa (normal o combinada) que debe seguir la guía visual.</summary>
    public sealed class ObjetivoCelda
    {
        public long HwndExcel { get; init; }
        public int FilaIni { get; init; }
        public int FilaFin { get; init; }
        public int ColIni { get; init; }
        public int ColFin { get; init; }
        public string DirA1 { get; init; }
        public string ColIniLet { get; init; }
        public string ColFinLet { get; init; }
        public string FilaIniTxt { get; init; }
        public string FilaFinTxt { get; init; }

        public bool EsCombinada => FilaFin > FilaIni || ColFin > ColIni;
        public bool Valido => HwndExcel != 0 && FilaIni > 0 && ColIni > 0 && !string.IsNullOrEmpty(DirA1);

        public static string ColALetra(int col)
        {
            string s = "";
            int n = col;
            while (n > 0)
            {
                int rem = (n - 1) % 26;
                s = (char)('A' + rem) + s;
                n = (n - 1) / 26;
            }
            return s;
        }

        public static bool LetraACol(string s, out int col)
        {
            col = 0;
            if (string.IsNullOrEmpty(s) || s.Length > 3) return false;
            int n = 0;
            for (int i = 0; i < s.Length; i++)
            {
                char ch = s[i];
                if (ch < 'A' || ch > 'Z') return false;
                n = n * 26 + (ch - 'A' + 1);
            }
            if (n <= 0 || n > 16384) return false;
            col = n;
            return true;
        }

        public static ObjetivoCelda Crear(long hwndExcel, int filaIni, int colIni, int filaFin = 0, int colFin = 0)
        {
            if (hwndExcel == 0 || filaIni <= 0 || colIni <= 0) return null;
            int f2 = Math.Max(filaIni, filaFin);
            int c2 = Math.Max(colIni, colFin);
            string cl1 = ColALetra(colIni);
            string cl2 = c2 == colIni ? cl1 : ColALetra(c2);
            return new ObjetivoCelda
            {
                HwndExcel = hwndExcel,
                FilaIni = filaIni,
                FilaFin = f2,
                ColIni = colIni,
                ColFin = c2,
                ColIniLet = cl1,
                ColFinLet = cl2,
                FilaIniTxt = filaIni.ToString(),
                FilaFinTxt = f2.ToString(),
                DirA1 = cl1 + filaIni,
            };
        }

        /// <summary>Lee ActiveCell y su MergeArea (si es celda combinada) en el hilo de Excel (&lt; 0.1 ms).</summary>
        public static ObjetivoCelda DesdeCeldaCom(long hwndExcel, Excel.Range cel)
        {
            if (hwndExcel == 0 || cel == null) return null;
            int f1 = cel.Row, f2 = f1, c1 = cel.Column, c2 = c1;
            try
            {
                if (cel.MergeCells is bool mc && mc)
                {
                    var ma = cel.MergeArea;
                    if (ma != null)
                    {
                        f1 = ma.Row;
                        f2 = f1 + ma.Rows.Count - 1;
                        c1 = ma.Column;
                        c2 = c1 + ma.Columns.Count - 1;
                    }
                }
            }
            catch { }
            return Crear(hwndExcel, f1, c1, f2, c2);
        }
    }

    /// <summary>Paletas modernas de alto contraste para la guía visual sobre Excel.</summary>
    public sealed class PaletaResaltador
    {
        public string Id { get; init; }
        public string Nombre { get; init; }
        public Color Acento { get; init; }
        public Color Banda { get; init; }

        public static readonly PaletaResaltador[] Todas =
        {
            new() { Id = "violeta",   Nombre = "Violeta eléctrico (alto contraste)", Acento = Color.FromRgb(0x7C, 0x3A, 0xED), Banda = Color.FromRgb(0x8B, 0x5C, 0xF6) },
            new() { Id = "cian",      Nombre = "Cian técnico",                       Acento = Color.FromRgb(0x08, 0x91, 0xB2), Banda = Color.FromRgb(0x06, 0xB6, 0xD4) },
            new() { Id = "magenta",   Nombre = "Magenta vivo",                       Acento = Color.FromRgb(0xDB, 0x27, 0x77), Banda = Color.FromRgb(0xEC, 0x48, 0x99) },
            new() { Id = "esmeralda", Nombre = "Esmeralda moderno",                  Acento = Color.FromRgb(0x05, 0x96, 0x69), Banda = Color.FromRgb(0x10, 0xB9, 0x81) },
        };

        public static PaletaResaltador PorId(string id)
        {
            foreach (var p in Todas) if (string.Equals(p.Id, id, StringComparison.OrdinalIgnoreCase)) return p;
            return Todas[0];
        }
    }

    /// <summary>
    /// Servicio global de la herramienta MLINK «Guía visual de fila/columna».
    /// Vive en un hilo STA propio para no interferir con Excel y responde a todos los eventos de selección, hoja y ventana.
    /// </summary>
    public static class ServicioResaltador
    {
        static readonly object candado = new object();
        static ResaltadorCeldaExcel ventana;
        static Dispatcher hilo;
        static bool activo;

        public static bool Activo => activo;
        public static string ColorActual => PaletaResaltador.PorId(Vmx.Pref.ColorGuiaVisual).Id;

        /// <summary>Activa o desactiva globalmente la herramienta, guarda preferencia y refresca la cinta.</summary>
        public static void EstablecerActivo(bool encender, bool guardar = true)
        {
            activo = encender;
            if (guardar)
            {
                Vmx.Pref.GuiaVisualCelda = encender;
                Vmx.Pref.Guardar();
            }
            if (encender)
            {
                AsegurarVentana();
                NotificarCeldaActiva(true);
            }
            else
            {
                EnHilo(w => w.Ocultar());
            }
            Vmx.Cinta?.Invalidar();
        }

        public static void Alternar() => EstablecerActivo(!activo, true);

        /// <summary>Cambia la paleta de color en vivo, guarda preferencia y notifica a la UI.</summary>
        public static void CambiarColor(string paletaId, bool guardar = true)
        {
            var id = PaletaResaltador.PorId(paletaId).Id;
            if (guardar)
            {
                Vmx.Pref.ColorGuiaVisual = id;
                Vmx.Pref.Guardar();
            }
            EnHilo(w => w.CambiarPaleta(id));
        }

        /// <summary>Llamar desde el hilo de Excel (p. ej. SheetSelectionChange) para seguir la celda activa.</summary>
        public static void NotificarDesdeRango(Excel.Range rango)
        {
            if (!activo) return;
            try
            {
                var app = Vmx.App;
                var win = app?.ActiveWindow;
                if (win == null) { OcultarTemporal(); return; }
                long hwnd = win.Hwnd;
                Excel.Range cel = null;
                try { cel = app.ActiveCell; } catch { }
                if (cel == null && rango != null)
                {
                    try { cel = (Excel.Range)rango.Cells[1, 1]; } catch { }
                }
                if (cel == null) { OcultarTemporal(); return; }
                var obj = ObjetivoCelda.DesdeCeldaCom(hwnd, cel);
                if (obj != null) Seguir(obj, false);
            }
            catch { }
        }

        /// <summary>Llamar desde el hilo de Excel (o vía Vmx.EnMacro) para leer ActiveCell y actualizar la guía.</summary>
        public static void NotificarCeldaActiva(bool cambioContexto = false)
        {
            if (!activo) return;
            try
            {
                var app = Vmx.App;
                var win = app?.ActiveWindow;
                var cel = app?.ActiveCell;
                if (win == null || cel == null) { OcultarTemporal(); return; }
                var obj = ObjetivoCelda.DesdeCeldaCom(win.Hwnd, cel);
                if (obj != null) Seguir(obj, cambioContexto);
            }
            catch
            {
                _ = Vmx.EnMacro(() =>
                {
                    if (!activo) return;
                    try
                    {
                        var app = Vmx.App;
                        var win = app?.ActiveWindow;
                        var cel = app?.ActiveCell;
                        if (win == null || cel == null) { OcultarTemporal(); return; }
                        var obj = ObjetivoCelda.DesdeCeldaCom(win.Hwnd, cel);
                        if (obj != null) Seguir(obj, cambioContexto);
                    }
                    catch { }
                });
            }
        }

        /// <summary>Oculta temporalmente (p. ej. sin libros abiertos) sin apagar la herramienta.</summary>
        public static void OcultarTemporal() => EnHilo(w => w.Ocultar());

        /// <summary>Cierra completamente el hilo STA al cerrar Excel (AutoClose).</summary>
        public static void Detener()
        {
            activo = false;
            Dispatcher d;
            ResaltadorCeldaExcel w;
            lock (candado) { d = hilo; w = ventana; hilo = null; ventana = null; }
            if (d != null && !d.HasShutdownStarted)
            {
                try
                {
                    d.BeginInvoke(new Action(() =>
                    {
                        try { w?.CerrarSeguro(); } catch { }
                        try { Dispatcher.CurrentDispatcher.BeginInvokeShutdown(DispatcherPriority.Background); } catch { }
                    }));
                }
                catch { }
            }
        }

        static void Seguir(ObjetivoCelda obj, bool cambioContexto)
        {
            if (obj == null || !obj.Valido) return;
            AsegurarVentana();
            EnHilo(w => w.SeguirCelda(obj, cambioContexto));
        }

        static void AsegurarVentana()
        {
            lock (candado)
            {
                if (ventana != null && hilo != null && !hilo.HasShutdownStarted) return;
            }
            var listo = new ManualResetEventSlim(false);
            string colorInit = ColorActual;
            var t = new Thread(() =>
            {
                try
                {
                    var d = Dispatcher.CurrentDispatcher;
                    var w = new ResaltadorCeldaExcel(colorInit);
                    lock (candado) { hilo = d; ventana = w; }
                    listo.Set();
                    Dispatcher.Run();
                }
                catch (Exception ex) { Registro.Log("ServicioResaltador STA: " + ex.Message); }
                finally
                {
                    listo.Set();
                    lock (candado) { hilo = null; ventana = null; }
                }
            });
            t.SetApartmentState(ApartmentState.STA);
            t.IsBackground = true;
            t.Start();
            listo.Wait(2000);
        }

        static void EnHilo(Action<ResaltadorCeldaExcel> accion)
        {
            Dispatcher d;
            ResaltadorCeldaExcel w;
            lock (candado) { d = hilo; w = ventana; }
            if (w != null && d != null && !d.HasShutdownStarted)
            {
                try { d.BeginInvoke(new Action(() => { try { accion(w); } catch { } })); } catch { }
            }
        }
    }

    /// <summary>Mapa en caché de los encabezados visibles del viewport actual de Excel: permite resolver celdas en &lt; 0.05 ms.</summary>
    sealed class MapaViewport
    {
        public long HwndExcel;
        public Rect GridRect;
        public Dictionary<int, Rect> Filas = new Dictionary<int, Rect>();
        public Dictionary<int, Rect> Cols = new Dictionary<int, Rect>();
        public Uia.AutomationElement Centinela;
        public Rect RectCentinela;
        public bool Valido => Filas.Count > 0 && Cols.Count > 0 && !GridRect.IsEmpty && GridRect.Width > 20;

        /// <summary>Traslada todas las coordenadas en memoria al arrastrar la ventana de Excel (60 FPS sin consultar UIA).</summary>
        public void Desplazar(double dx, double dy)
        {
            GridRect = new Rect(GridRect.X + dx, GridRect.Y + dy, GridRect.Width, GridRect.Height);
            if (!RectCentinela.IsEmpty)
                RectCentinela = new Rect(RectCentinela.X + dx, RectCentinela.Y + dy, RectCentinela.Width, RectCentinela.Height);
            foreach (var k in new List<int>(Filas.Keys))
            {
                var r = Filas[k];
                Filas[k] = new Rect(r.X + dx, r.Y + dy, r.Width, r.Height);
            }
            foreach (var k in new List<int>(Cols.Keys))
            {
                var r = Cols[k];
                Cols[k] = new Rect(r.X + dx, r.Y + dy, r.Width, r.Height);
            }
        }

        /// <summary>Construye la geometría exacta de una celda (normal o combinada) directamente desde el mapa en RAM (&lt; 0.05 ms).</summary>
        public EstadoGeometriaUia Construir(ObjetivoCelda obj)
        {
            if (!Valido || obj == null || obj.HwndExcel != HwndExcel) return null;

            bool tieneRow = false;
            Rect rowUnion = Rect.Empty;
            int fLim = Math.Min(obj.FilaFin, obj.FilaIni + 200);
            for (int f = obj.FilaIni; f <= fLim; f++)
            {
                if (Filas.TryGetValue(f, out var rr))
                {
                    rowUnion = tieneRow ? Rect.Union(rowUnion, rr) : rr;
                    tieneRow = true;
                }
            }

            bool tieneCol = false;
            Rect colUnion = Rect.Empty;
            int cLim = Math.Min(obj.ColFin, obj.ColIni + 100);
            for (int c = obj.ColIni; c <= cLim; c++)
            {
                if (Cols.TryGetValue(c, out var kr))
                {
                    colUnion = tieneCol ? Rect.Union(colUnion, kr) : kr;
                    tieneCol = true;
                }
            }

            // Si ni las filas ni las columnas están en el mapa, puede que Excel haya hecho auto-scroll: devolver null para re-consultar UIA
            if (!tieneRow && !tieneCol) return null;

            var g = new EstadoGeometriaUia
            {
                Objetivo = obj,
                GridRect = GridRect,
                TieneRowHdr = tieneRow,
                RowHdrRect = rowUnion,
                TieneColHdr = tieneCol,
                ColHdrRect = colUnion,
                Centinela = Centinela,
                RectCentinela = RectCentinela,
                Valido = true,
            };
            if (tieneRow && tieneCol)
            {
                g.TieneCell = true;
                g.CellRect = new Rect(colUnion.Left, rowUnion.Top, colUnion.Width, rowUnion.Height);
            }
            return g;
        }
    }

    /// <summary>Snapshot geométrico exacto en pantalla resuelto mediante Windows UI Automation o MapaViewport.</summary>
    sealed class EstadoGeometriaUia
    {
        public ObjetivoCelda Objetivo;
        public bool Valido;
        public Rect GridRect;
        public bool TieneCell;
        public Rect CellRect;
        public bool TieneRowHdr;
        public Rect RowHdrRect;
        public bool TieneColHdr;
        public Rect ColHdrRect;
        public Uia.AutomationElement Centinela;
        public Rect RectCentinela;
        public bool DesdeMapa;

        public void Desplazar(double dx, double dy)
        {
            if (!GridRect.IsEmpty) GridRect = new Rect(GridRect.X + dx, GridRect.Y + dy, GridRect.Width, GridRect.Height);
            if (TieneCell) CellRect = new Rect(CellRect.X + dx, CellRect.Y + dy, CellRect.Width, CellRect.Height);
            if (TieneRowHdr) RowHdrRect = new Rect(RowHdrRect.X + dx, RowHdrRect.Y + dy, RowHdrRect.Width, RowHdrRect.Height);
            if (TieneColHdr) ColHdrRect = new Rect(ColHdrRect.X + dx, ColHdrRect.Y + dy, ColHdrRect.Width, ColHdrRect.Height);
            if (!RectCentinela.IsEmpty) RectCentinela = new Rect(RectCentinela.X + dx, RectCentinela.Y + dy, RectCentinela.Width, RectCentinela.Height);
        }
    }

    /// <summary>Ventana transparente click-through que dibuja la guía visual moderna de fila/columna sobre Excel.</summary>
    sealed class ResaltadorCeldaExcel : Window
    {
        const int GWL_EXSTYLE = -20;
        const int WS_EX_TOPMOST = 0x00000008;
        const int WS_EX_TRANSPARENT = 0x00000020;
        const int WS_EX_TOOLWINDOW = 0x00000080;
        const int WS_EX_NOACTIVATE = 0x08000000;
        const uint SWP_NOMOVE = 0x0002, SWP_NOSIZE = 0x0001, SWP_NOACTIVATE = 0x0010;
        const uint GW_HWNDPREV = 3;
        static readonly IntPtr HWND_NOTOPMOST = new IntPtr(-2);

        const int IntervaloRapidoMs = 40;   // ~25 Hz durante scroll / actividad reciente
        const int IntervaloReposoMs = 140;  // ~7 Hz en reposo (~0 % CPU)

        [DllImport("user32.dll")] static extern int GetWindowLong(IntPtr hWnd, int nIndex);
        [DllImport("user32.dll")] static extern int SetWindowLong(IntPtr hWnd, int nIndex, int dwNewLong);
        [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr hWnd);
        [DllImport("user32.dll")] static extern bool IsIconic(IntPtr hWnd);
        [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr hWnd, out RECT lpRect);
        [DllImport("user32.dll")] static extern IntPtr GetWindow(IntPtr hWnd, uint uCmd);
        [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int X, int Y, int cx, int cy, uint uFlags);
        [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll", CharSet = CharSet.Auto)] static extern IntPtr FindWindowEx(IntPtr parent, IntPtr after, string cls, string title);

        [StructLayout(LayoutKind.Sequential)] struct RECT { public int Left, Top, Right, Bottom; }

        readonly Canvas lienzo = new Canvas { IsHitTestVisible = false };

        readonly Rectangle bandaFilaIzq = new Rectangle { IsHitTestVisible = false };
        readonly Rectangle bandaFilaDer = new Rectangle { IsHitTestVisible = false };
        readonly Rectangle bandaColSup = new Rectangle { IsHitTestVisible = false };
        readonly Rectangle bandaColInf = new Rectangle { IsHitTestVisible = false };

        readonly Line guiaFilaSupIzq = new Line { IsHitTestVisible = false, StrokeThickness = 1 };
        readonly Line guiaFilaInfIzq = new Line { IsHitTestVisible = false, StrokeThickness = 1 };
        readonly Line guiaFilaSupDer = new Line { IsHitTestVisible = false, StrokeThickness = 1 };
        readonly Line guiaFilaInfDer = new Line { IsHitTestVisible = false, StrokeThickness = 1 };
        readonly Line guiaColIzqSup = new Line { IsHitTestVisible = false, StrokeThickness = 1 };
        readonly Line guiaColDerSup = new Line { IsHitTestVisible = false, StrokeThickness = 1 };
        readonly Line guiaColIzqInf = new Line { IsHitTestVisible = false, StrokeThickness = 1 };
        readonly Line guiaColDerInf = new Line { IsHitTestVisible = false, StrokeThickness = 1 };

        readonly Border hdrFila = new Border { IsHitTestVisible = false, CornerRadius = new CornerRadius(2) };
        readonly Border barraHdrFila = new Border { IsHitTestVisible = false, CornerRadius = new CornerRadius(2) };
        readonly Border hdrCol = new Border { IsHitTestVisible = false, CornerRadius = new CornerRadius(2) };
        readonly Border barraHdrCol = new Border { IsHitTestVisible = false, CornerRadius = new CornerRadius(2) };

        readonly Border marcoInterior = new Border
        {
            IsHitTestVisible = false,
            CornerRadius = new CornerRadius(2.5),
            BorderThickness = new Thickness(0.8),
            BorderBrush = new SolidColorBrush(Color.FromArgb(0xB8, 0xFF, 0xFF, 0xFF)),
        };
        readonly Border marcoCelda = new Border
        {
            IsHitTestVisible = false,
            CornerRadius = new CornerRadius(4),
            BorderThickness = new Thickness(2.5),
        };
        readonly DropShadowEffect haloCelda = new DropShadowEffect
        {
            BlurRadius = 11,
            ShadowDepth = 0,
            Opacity = 0.55,
            RenderingBias = RenderingBias.Performance,
        };

        readonly DispatcherTimer vigilante = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(IntervaloReposoMs) };

        PaletaResaltador paleta = PaletaResaltador.Todas[0];
        ObjetivoCelda objetivoActual;
        EstadoGeometriaUia ultimaGeom;
        MapaViewport mapaActual;
        RECT ultimoRectExcel;
        bool ultimoExcelConFoco;
        bool activo;
        int secuencia;
        int secuenciaMapa;
        int sondeando;
        long ticksUltimaActividad;

        public ResaltadorCeldaExcel(string paletaInicial = null)
        {
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            ShowInTaskbar = false;
            ShowActivated = false;
            Focusable = false;
            IsHitTestVisible = false;
            ResizeMode = ResizeMode.NoResize;
            Topmost = false;

            marcoCelda.Child = marcoInterior;
            marcoCelda.Effect = haloCelda;

            lienzo.Children.Add(bandaColSup);
            lienzo.Children.Add(bandaColInf);
            lienzo.Children.Add(bandaFilaIzq);
            lienzo.Children.Add(bandaFilaDer);

            foreach (var l in new[] { guiaColIzqSup, guiaColDerSup, guiaColIzqInf, guiaColDerInf, guiaFilaSupIzq, guiaFilaInfIzq, guiaFilaSupDer, guiaFilaInfDer })
                lienzo.Children.Add(l);

            lienzo.Children.Add(hdrFila);
            lienzo.Children.Add(barraHdrFila);
            lienzo.Children.Add(hdrCol);
            lienzo.Children.Add(barraHdrCol);
            lienzo.Children.Add(marcoCelda);
            Content = lienzo;

            AplicarPaleta(PaletaResaltador.PorId(paletaInicial));

            SourceInitialized += (s, e) =>
            {
                var h = new WindowInteropHelper(this).Handle;
                int ex = GetWindowLong(h, GWL_EXSTYLE);
                SetWindowLong(h, GWL_EXSTYLE, ex | WS_EX_TRANSPARENT | WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE);
            };

            vigilante.Tick += (s, e) => Vigilar();
        }

        public void CambiarPaleta(string paletaId)
        {
            AplicarPaleta(PaletaResaltador.PorId(paletaId));
            if (activo && ultimaGeom != null && ultimaGeom.Valido)
                Pintar(ultimaGeom, EsExcelEnFoco(ultimaGeom.Objetivo.HwndExcel));
        }

        void AplicarPaleta(PaletaResaltador p)
        {
            paleta = p ?? PaletaResaltador.Todas[0];
            Color a = paleta.Acento, b = paleta.Banda;

            bandaFilaIzq.Fill = new SolidColorBrush(Color.FromArgb(0x2B, b.R, b.G, b.B));
            bandaFilaDer.Fill = new LinearGradientBrush(
                new GradientStopCollection
                {
                    new GradientStop(Color.FromArgb(0x28, b.R, b.G, b.B), 0.0),
                    new GradientStop(Color.FromArgb(0x14, b.R, b.G, b.B), 0.45),
                    new GradientStop(Color.FromArgb(0x04, b.R, b.G, b.B), 1.0),
                }, new Point(0, 0.5), new Point(1, 0.5));

            bandaColSup.Fill = new SolidColorBrush(Color.FromArgb(0x22, b.R, b.G, b.B));
            bandaColInf.Fill = new LinearGradientBrush(
                new GradientStopCollection
                {
                    new GradientStop(Color.FromArgb(0x20, b.R, b.G, b.B), 0.0),
                    new GradientStop(Color.FromArgb(0x0D, b.R, b.G, b.B), 0.55),
                    new GradientStop(Color.FromArgb(0x03, b.R, b.G, b.B), 1.0),
                }, new Point(0.5, 0), new Point(0.5, 1));

            var lineaFila = new SolidColorBrush(Color.FromArgb(0x90, a.R, a.G, a.B));
            var lineaFilaDer = new LinearGradientBrush(
                Color.FromArgb(0x82, a.R, a.G, a.B),
                Color.FromArgb(0x12, a.R, a.G, a.B),
                new Point(0, 0.5), new Point(1, 0.5));
            guiaFilaSupIzq.Stroke = lineaFila;
            guiaFilaInfIzq.Stroke = lineaFila;
            guiaFilaSupDer.Stroke = lineaFilaDer;
            guiaFilaInfDer.Stroke = lineaFilaDer;

            var lineaColSup = new SolidColorBrush(Color.FromArgb(0x74, a.R, a.G, a.B));
            var lineaColInf = new LinearGradientBrush(
                Color.FromArgb(0x6B, a.R, a.G, a.B),
                Color.FromArgb(0x10, a.R, a.G, a.B),
                new Point(0.5, 0), new Point(0.5, 1));
            guiaColIzqSup.Stroke = lineaColSup;
            guiaColDerSup.Stroke = lineaColSup;
            guiaColIzqInf.Stroke = lineaColInf;
            guiaColDerInf.Stroke = lineaColInf;

            var fillHdr = new SolidColorBrush(Color.FromArgb(0x46, b.R, b.G, b.B));
            var solidAcento = new SolidColorBrush(a);
            hdrFila.Background = fillHdr;
            hdrCol.Background = fillHdr;
            barraHdrFila.Background = solidAcento;
            barraHdrCol.Background = solidAcento;

            marcoCelda.BorderBrush = solidAcento;
            marcoCelda.Background = new SolidColorBrush(Color.FromArgb(0x0B, b.R, b.G, b.B));
            haloCelda.Color = a;
        }

        void MarcarActividad()
        {
            ticksUltimaActividad = Environment.TickCount64;
            if (vigilante.Interval.TotalMilliseconds > IntervaloRapidoMs + 5)
                vigilante.Interval = TimeSpan.FromMilliseconds(IntervaloRapidoMs);
        }

        public void SeguirCelda(ObjetivoCelda obj, bool cambioContexto)
        {
            if (obj == null || !obj.Valido) { Ocultar(); return; }
            objetivoActual = obj;
            activo = true;
            MarcarActividad();
            if (!vigilante.IsEnabled) vigilante.Start();

            if (cambioContexto || mapaActual == null || mapaActual.HwndExcel != obj.HwndExcel)
                mapaActual = null;

            // Vía ultrarrápida (< 0.05 ms, 0 llamadas UIA): si la celda completa cae dentro del mapa en RAM del viewport actual
            if (mapaActual != null)
            {
                var gRapida = mapaActual.Construir(obj);
                if (gRapida != null && gRapida.TieneCell)
                {
                    gRapida.DesdeMapa = true;
                    ultimaGeom = gRapida;
                    bool foco = EsExcelEnFoco(obj.HwndExcel);
                    ultimoExcelConFoco = foco;
                    Pintar(gRapida, foco);
                    return;
                }
            }

            // Vía UIA fresca (auto-scroll, cambio de hoja o mapa aún no construido)
            LanzarResolucion(obj, true);
        }

        void LanzarResolucion(ObjetivoCelda obj, bool reconstruirMapa)
        {
            int mySeq = Interlocked.Increment(ref secuencia);
            MarcarActividad();
            Task.Run(() =>
            {
                var g = ResolverEstadoUia(obj, out var grids);
                Dispatcher.BeginInvoke(new Action(() =>
                {
                    if (!activo || mySeq != Volatile.Read(ref secuencia)) return;
                    ultimaGeom = g;
                    bool foco = EsExcelEnFoco(obj.HwndExcel);
                    ultimoExcelConFoco = foco;
                    if (g != null && g.Valido) Pintar(g, foco);
                    else if (IsVisible) Hide();
                }));

                // Construir en segundo plano el mapa de encabezados del viewport para que los siguientes movimientos sean instantáneos (< 1 ms)
                if (reconstruirMapa && g != null && g.Valido && grids != null && grids.Count > 0)
                {
                    int mapSeq = Interlocked.Increment(ref secuenciaMapa);
                    var mapa = ConstruirMapaViewport(obj.HwndExcel, g.GridRect, grids);
                    if (mapa != null && mapa.Valido)
                    {
                        Dispatcher.BeginInvoke(new Action(() =>
                        {
                            if (!activo || mapSeq != Volatile.Read(ref secuenciaMapa)) return;
                            mapaActual = mapa;
                            // Si el usuario ya se movió mientras se construía el mapa, refinar al instante
                            if (objetivoActual != null && objetivoActual.HwndExcel == mapa.HwndExcel)
                            {
                                var gRef = mapa.Construir(objetivoActual);
                                if (gRef != null && gRef.Valido)
                                {
                                    ultimaGeom = gRef;
                                    Pintar(gRef, EsExcelEnFoco(objetivoActual.HwndExcel));
                                }
                            }
                        }));
                    }
                }
            });
        }

        /// <summary>Encuentra todos los DataGrid visibles bajo XLDESK (1 normal o 2-4 con paneles inmovilizados).</summary>
        static List<Uia.AutomationElement> ObtenerGrids(long hwndExcel)
        {
            var lista = new List<Uia.AutomationElement>();
            try
            {
                var hXl = new IntPtr(hwndExcel);
                var hDesk = FindWindowEx(hXl, IntPtr.Zero, "XLDESK", null);
                var raiz = Uia.AutomationElement.FromHandle(hDesk != IntPtr.Zero ? hDesk : hXl);
                if (raiz == null) return lista;

                var condGrid = new Uia.PropertyCondition(Uia.AutomationElement.ControlTypeProperty, Uia.ControlType.DataGrid);
                var todos = raiz.FindAll(Uia.TreeScope.Descendants, condGrid);
                if ((todos == null || todos.Count == 0) && hDesk != IntPtr.Zero)
                {
                    var raizXl = Uia.AutomationElement.FromHandle(hXl);
                    todos = raizXl?.FindAll(Uia.TreeScope.Descendants, condGrid);
                }
                if (todos != null)
                {
                    for (int i = 0; i < todos.Count; i++) lista.Add(todos[i]);
                }
            }
            catch { }
            return lista;
        }

        /// <summary>
        /// Resuelve en UNA sola llamada IPC por panel (OrCondition + CacheRequest) la celda activa (normal o combinada)
        /// y sus encabezados de fila y columna.
        /// </summary>
        static EstadoGeometriaUia ResolverEstadoUia(ObjetivoCelda obj, out List<Uia.AutomationElement> gridsOut)
        {
            gridsOut = null;
            var res = new EstadoGeometriaUia { Objetivo = obj };
            if (obj == null || !obj.Valido) return res;
            try
            {
                var hXl = new IntPtr(obj.HwndExcel);
                if (!IsWindowVisible(hXl) || IsIconic(hXl)) return res;

                var grids = ObtenerGrids(obj.HwndExcel);
                gridsOut = grids;
                if (grids.Count == 0) return res;

                // Construir la condición única OrCondition con la celda + rango de encabezados (normal o celda combinada)
                var nombresFila = new HashSet<string>(StringComparer.Ordinal);
                var nombresCol = new HashSet<string>(StringComparer.Ordinal);
                var conds = new List<Uia.Condition>
                {
                    new Uia.PropertyCondition(Uia.AutomationElement.NameProperty, obj.DirA1)
                };

                int fLim = Math.Min(obj.FilaFin, obj.FilaIni + 24);
                for (int f = obj.FilaIni; f <= fLim; f++)
                {
                    string fs = f.ToString();
                    if (nombresFila.Add(fs)) conds.Add(new Uia.PropertyCondition(Uia.AutomationElement.NameProperty, fs));
                }
                if (obj.FilaFin > fLim && nombresFila.Add(obj.FilaFinTxt))
                    conds.Add(new Uia.PropertyCondition(Uia.AutomationElement.NameProperty, obj.FilaFinTxt));

                int cLim = Math.Min(obj.ColFin, obj.ColIni + 24);
                for (int c = obj.ColIni; c <= cLim; c++)
                {
                    string cs = ObjetivoCelda.ColALetra(c);
                    if (nombresCol.Add(cs)) conds.Add(new Uia.PropertyCondition(Uia.AutomationElement.NameProperty, cs));
                }
                if (obj.ColFin > cLim && nombresCol.Add(obj.ColFinLet))
                    conds.Add(new Uia.PropertyCondition(Uia.AutomationElement.NameProperty, obj.ColFinLet));

                Uia.Condition condBusq = conds.Count == 1 ? conds[0] : new Uia.OrCondition(conds.ToArray());
                var cr = new Uia.CacheRequest { TreeScope = Uia.TreeScope.Element };
                cr.Add(Uia.AutomationElement.NameProperty);
                cr.Add(Uia.AutomationElement.BoundingRectangleProperty);

                Rect gridUnion = Rect.Empty;
                Rect rowUnion = Rect.Empty;
                Rect colUnion = Rect.Empty;

                foreach (var grid in grids)
                {
                    Rect gr;
                    try { gr = grid.Current.BoundingRectangle; } catch { continue; }
                    if (gr.IsEmpty || gr.Width < 10 || gr.Height < 10) continue;
                    gridUnion = gridUnion.IsEmpty ? gr : Rect.Union(gridUnion, gr);

                    Uia.AutomationElementCollection hallados;
                    using (cr.Activate())
                    {
                        hallados = grid.FindAll(Uia.TreeScope.Children, condBusq);
                    }
                    if (hallados != null)
                    {
                        for (int i = 0; i < hallados.Count; i++)
                        {
                            var el = hallados[i];
                            string nm;
                            Rect br;
                            try { nm = el.Cached.Name; br = el.Cached.BoundingRectangle; } catch { continue; }
                            if (string.IsNullOrEmpty(nm) || br.IsEmpty || br.Width < 2 || br.Height < 2) continue;

                            if (string.Equals(nm, obj.DirA1, StringComparison.Ordinal))
                            {
                                res.TieneCell = true;
                                res.CellRect = br;
                                res.Centinela = el;
                                res.RectCentinela = br;
                            }
                            else if (nombresFila.Contains(nm))
                            {
                                rowUnion = rowUnion.IsEmpty ? br : Rect.Union(rowUnion, br);
                                res.TieneRowHdr = true;
                                if (res.Centinela == null) { res.Centinela = el; res.RectCentinela = br; }
                            }
                            else if (nombresCol.Contains(nm))
                            {
                                colUnion = colUnion.IsEmpty ? br : Rect.Union(colUnion, br);
                                res.TieneColHdr = true;
                            }
                        }
                    }
                }

                if (gridUnion.IsEmpty) return res;
                res.GridRect = gridUnion;
                if (res.TieneRowHdr) res.RowHdrRect = rowUnion;
                if (res.TieneColHdr) res.ColHdrRect = colUnion;

                // En celdas combinadas parcialmente desplazadas fuera de pantalla (la esquina superior izquierda A154 salió
                // pero parte de las filas y columnas combinadas siguen visibles), reconstruir la porción visible exacta.
                if (!res.TieneCell && res.TieneRowHdr && res.TieneColHdr && obj.EsCombinada)
                {
                    res.TieneCell = true;
                    res.CellRect = new Rect(colUnion.Left, rowUnion.Top, colUnion.Width, rowUnion.Height);
                }

                // Centinela de scroll cuando la celda está fuera de pantalla: última celda visible del último DataGrid
                if (res.Centinela == null)
                {
                    try
                    {
                        var ult = Uia.TreeWalker.ControlViewWalker.GetLastChild(grids[grids.Count - 1]);
                        if (ult != null)
                        {
                            Rect ur = ult.Current.BoundingRectangle;
                            if (!ur.IsEmpty && ur.Width > 1 && ur.Height > 1)
                            {
                                res.Centinela = ult;
                                res.RectCentinela = ur;
                            }
                        }
                    }
                    catch { }
                }

                res.Valido = res.TieneCell || res.TieneRowHdr || res.TieneColHdr;
            }
            catch { }
            return res;
        }

        /// <summary>Construye el mapa ligero de encabezados de fila y columna (solo borde superior e izquierdo) usando GridPattern.</summary>
        static MapaViewport ConstruirMapaViewport(long hwndExcel, Rect gridRect, List<Uia.AutomationElement> grids)
        {
            var mapa = new MapaViewport { HwndExcel = hwndExcel, GridRect = gridRect };
            try
            {
                foreach (var grid in grids)
                {
                    if (!grid.TryGetCurrentPattern(Uia.GridPattern.Pattern, out var gpObj) || !(gpObj is Uia.GridPattern gp))
                        continue;
                    int rc = gp.Current.RowCount;
                    int cc = gp.Current.ColumnCount;
                    if (rc <= 0 || cc <= 0) continue;

                    // Fila 0 -> encabezados de columna ("A", "B", "E", "F"...)
                    int cMax = Math.Min(cc, 80);
                    for (int c = 1; c < cMax; c++)
                    {
                        try
                        {
                            var it = gp.GetItem(0, c);
                            if (it == null) continue;
                            string nm = it.Current.Name;
                            if (ObjetivoCelda.LetraACol(nm, out int cNum))
                            {
                                Rect br = it.Current.BoundingRectangle;
                                if (!br.IsEmpty && br.Width > 1 && br.Height > 1) mapa.Cols[cNum] = br;
                            }
                        }
                        catch { }
                    }

                    // Columna 0 -> encabezados de fila ("189", "190", "195"...)
                    int rMax = Math.Min(rc, 120);
                    for (int r = 1; r < rMax; r++)
                    {
                        try
                        {
                            var it = gp.GetItem(r, 0);
                            if (it == null) continue;
                            string nm = it.Current.Name;
                            if (int.TryParse(nm, out int rNum) && rNum > 0)
                            {
                                Rect br = it.Current.BoundingRectangle;
                                if (!br.IsEmpty && br.Width > 1 && br.Height > 1) mapa.Filas[rNum] = br;
                            }
                        }
                        catch { }
                    }

                    // Centinela en la esquina inferior derecha del último panel para detectar cualquier scroll en < 0.5 ms
                    try
                    {
                        var ult = gp.GetItem(rc - 1, cc - 1);
                        if (ult != null)
                        {
                            Rect ur = ult.Current.BoundingRectangle;
                            if (!ur.IsEmpty && ur.Width > 1 && ur.Height > 1)
                            {
                                mapa.Centinela = ult;
                                mapa.RectCentinela = ur;
                            }
                        }
                    }
                    catch { }
                }
            }
            catch { }
            return mapa;
        }

        static bool EsExcelEnFoco(long hXlLong)
        {
            if (hXlLong == 0) return false;
            var fg = GetForegroundWindow();
            return fg != IntPtr.Zero && fg == new IntPtr(hXlLong);
        }

        void Pintar(EstadoGeometriaUia g, bool excelConFoco)
        {
            if (g == null || !g.Valido || g.Objetivo == null) { if (IsVisible) Hide(); return; }
            var hXl = new IntPtr(g.Objetivo.HwndExcel);
            if (!IsWindowVisible(hXl) || IsIconic(hXl)) { if (IsVisible) Hide(); return; }

            double vx1 = g.GridRect.Left, vy1 = g.GridRect.Top, vx2 = g.GridRect.Right, vy2 = g.GridRect.Bottom;
            if (GetWindowRect(hXl, out var wr))
            {
                ultimoRectExcel = wr;
                vx1 = Math.Max(vx1, wr.Left + 2);
                vy1 = Math.Max(vy1, wr.Top + 2);
                vx2 = Math.Min(vx2, wr.Right - 4);
                vy2 = Math.Min(vy2, wr.Bottom - 4);
            }
            if (vx2 <= vx1 + 10 || vy2 <= vy1 + 10) { if (IsVisible) Hide(); return; }

            if (!IsVisible) { Opacity = 0; Show(); }
            var src = PresentationSource.FromVisual(this);
            var mat = src?.CompositionTarget?.TransformFromDevice ?? Matrix.Identity;

            var pTL = mat.Transform(new Point(vx1, vy1));
            var pBR = mat.Transform(new Point(vx2, vy2));
            double w = Math.Max(1, pBR.X - pTL.X);
            double h = Math.Max(1, pBR.Y - pTL.Y);

            // Evitar re-layout innecesario de ventana DWM cuando el viewport no cambió (da 60+ FPS al moverse entre celdas)
            if (Math.Abs(Left - pTL.X) > 0.5) Left = pTL.X;
            if (Math.Abs(Top - pTL.Y) > 0.5) Top = pTL.Y;
            if (Math.Abs(Width - w) > 0.5) Width = w;
            if (Math.Abs(Height - h) > 0.5) Height = h;

            double bodyX = 0, bodyY = 0;

            double ry = 0, rh = 0;
            if (g.TieneRowHdr)
            {
                var rTL = mat.Transform(new Point(g.RowHdrRect.Left, g.RowHdrRect.Top));
                var rBR = mat.Transform(new Point(g.RowHdrRect.Right, g.RowHdrRect.Bottom));
                double rx = Math.Max(0, rTL.X - pTL.X);
                ry = Math.Max(0, rTL.Y - pTL.Y);
                double rw = Math.Max(2, rBR.X - rTL.X);
                rh = Math.Max(2, rBR.Y - rTL.Y);
                bodyX = Math.Min(w, rx + rw);
                PonerBorder(hdrFila, rx, ry, rw, rh);
                PonerBorder(barraHdrFila, rx, ry + 1, 3.5, Math.Max(2, rh - 2));
            }
            else
            {
                hdrFila.Visibility = Visibility.Collapsed;
                barraHdrFila.Visibility = Visibility.Collapsed;
            }

            double kx = 0, kw = 0;
            if (g.TieneColHdr)
            {
                var kTL = mat.Transform(new Point(g.ColHdrRect.Left, g.ColHdrRect.Top));
                var kBR = mat.Transform(new Point(g.ColHdrRect.Right, g.ColHdrRect.Bottom));
                kx = Math.Max(0, kTL.X - pTL.X);
                double ky = Math.Max(0, kTL.Y - pTL.Y);
                kw = Math.Max(2, kBR.X - kTL.X);
                double kh = Math.Max(2, kBR.Y - kTL.Y);
                bodyY = Math.Min(h, ky + kh);
                PonerBorder(hdrCol, kx, ky, kw, kh);
                PonerBorder(barraHdrCol, kx + 1, ky, Math.Max(2, kw - 2), 3.5);
            }
            else
            {
                hdrCol.Visibility = Visibility.Collapsed;
                barraHdrCol.Visibility = Visibility.Collapsed;
            }

            if (g.TieneCell)
            {
                var cTL = mat.Transform(new Point(g.CellRect.Left, g.CellRect.Top));
                var cBR = mat.Transform(new Point(g.CellRect.Right, g.CellRect.Bottom));
                double cx = cTL.X - pTL.X;
                double cy = cTL.Y - pTL.Y;
                double cw = Math.Max(4, cBR.X - cTL.X);
                double ch = Math.Max(4, cBR.Y - cTL.Y);

                if (cx + cw < bodyX || cy + ch < bodyY || cx > w || cy > h)
                {
                    OcultarElementosCelda();
                }
                else
                {
                    // Cuando Excel TIENE el foco: dejar respiro de 2.5 px alrededor de la celda (normal o combinada)
                    // y ocultar nuestro marco para que el borde verde nativo y el cuadradito de autorrelleno queden intactos.
                    double gap = excelConFoco ? 2.5 : 0.0;
                    double cL = Math.Max(bodyX, cx - gap);
                    double cR = Math.Min(w, cx + cw + gap);
                    double cT = Math.Max(bodyY, cy - gap);
                    double cB = Math.Min(h, cy + ch + gap);

                    double wIzq = Math.Max(0, cL - bodyX);
                    double wDer = Math.Max(0, w - cR);
                    PonerRect(bandaFilaIzq, bodyX, cy, wIzq, ch);
                    PonerRect(bandaFilaDer, cR, cy, wDer, ch);
                    PonerLinea(guiaFilaSupIzq, bodyX, cy, cL, cy, wIzq > 1);
                    PonerLinea(guiaFilaInfIzq, bodyX, cy + ch, cL, cy + ch, wIzq > 1);
                    PonerLinea(guiaFilaSupDer, cR, cy, w, cy, wDer > 1);
                    PonerLinea(guiaFilaInfDer, cR, cy + ch, w, cy + ch, wDer > 1);

                    double hSup = Math.Max(0, cT - bodyY);
                    double hInf = Math.Max(0, h - cB);
                    PonerRect(bandaColSup, cx, bodyY, cw, hSup);
                    PonerRect(bandaColInf, cx, cB, cw, hInf);
                    PonerLinea(guiaColIzqSup, cx, bodyY, cx, cT, hSup > 1);
                    PonerLinea(guiaColDerSup, cx + cw, bodyY, cx + cw, cT, hSup > 1);
                    PonerLinea(guiaColIzqInf, cx, cB, cx, h, hInf > 1);
                    PonerLinea(guiaColDerInf, cx + cw, cB, cx + cw, h, hInf > 1);

                    if (!excelConFoco)
                    {
                        marcoCelda.Visibility = Visibility.Visible;
                        Canvas.SetLeft(marcoCelda, Math.Max(0, cx - 1.5));
                        Canvas.SetTop(marcoCelda, Math.Max(0, cy - 1.5));
                        marcoCelda.Width = cw + 3.0;
                        marcoCelda.Height = ch + 3.0;
                    }
                    else
                    {
                        marcoCelda.Visibility = Visibility.Collapsed;
                    }
                }
            }
            else
            {
                marcoCelda.Visibility = Visibility.Collapsed;

                if (g.TieneRowHdr && rh > 1)
                {
                    double wRow = Math.Max(0, w - bodyX);
                    bandaFilaIzq.Visibility = Visibility.Collapsed;
                    guiaFilaSupIzq.Visibility = Visibility.Collapsed;
                    guiaFilaInfIzq.Visibility = Visibility.Collapsed;
                    PonerRect(bandaFilaDer, bodyX, ry, wRow, rh);
                    PonerLinea(guiaFilaSupDer, bodyX, ry, w, ry, wRow > 1);
                    PonerLinea(guiaFilaInfDer, bodyX, ry + rh, w, ry + rh, wRow > 1);
                }
                else
                {
                    bandaFilaIzq.Visibility = Visibility.Collapsed;
                    bandaFilaDer.Visibility = Visibility.Collapsed;
                    guiaFilaSupIzq.Visibility = Visibility.Collapsed;
                    guiaFilaInfIzq.Visibility = Visibility.Collapsed;
                    guiaFilaSupDer.Visibility = Visibility.Collapsed;
                    guiaFilaInfDer.Visibility = Visibility.Collapsed;
                }

                if (g.TieneColHdr && kw > 1)
                {
                    double hCol = Math.Max(0, h - bodyY);
                    bandaColSup.Visibility = Visibility.Collapsed;
                    guiaColIzqSup.Visibility = Visibility.Collapsed;
                    guiaColDerSup.Visibility = Visibility.Collapsed;
                    PonerRect(bandaColInf, kx, bodyY, kw, hCol);
                    PonerLinea(guiaColIzqInf, kx, bodyY, kx, h, hCol > 1);
                    PonerLinea(guiaColDerInf, kx + kw, bodyY, kx + kw, h, hCol > 1);
                }
                else
                {
                    bandaColSup.Visibility = Visibility.Collapsed;
                    bandaColInf.Visibility = Visibility.Collapsed;
                    guiaColIzqSup.Visibility = Visibility.Collapsed;
                    guiaColDerSup.Visibility = Visibility.Collapsed;
                    guiaColIzqInf.Visibility = Visibility.Collapsed;
                    guiaColDerInf.Visibility = Visibility.Collapsed;
                }
            }

            AlinearZOrder(g.Objetivo.HwndExcel);
            Opacity = 1;
        }

        void OcultarElementosCelda()
        {
            marcoCelda.Visibility = Visibility.Collapsed;
            bandaFilaIzq.Visibility = Visibility.Collapsed;
            bandaFilaDer.Visibility = Visibility.Collapsed;
            bandaColSup.Visibility = Visibility.Collapsed;
            bandaColInf.Visibility = Visibility.Collapsed;
            foreach (var l in new[] { guiaFilaSupIzq, guiaFilaInfIzq, guiaFilaSupDer, guiaFilaInfDer, guiaColIzqSup, guiaColDerSup, guiaColIzqInf, guiaColDerInf })
                l.Visibility = Visibility.Collapsed;
        }

        static void PonerRect(Rectangle r, double x, double y, double w, double h)
        {
            if (w <= 0.5 || h <= 0.5) { r.Visibility = Visibility.Collapsed; return; }
            r.Visibility = Visibility.Visible;
            Canvas.SetLeft(r, x);
            Canvas.SetTop(r, y);
            r.Width = w;
            r.Height = h;
        }

        static void PonerBorder(Border b, double x, double y, double w, double h)
        {
            if (w <= 0.5 || h <= 0.5) { b.Visibility = Visibility.Collapsed; return; }
            b.Visibility = Visibility.Visible;
            Canvas.SetLeft(b, x);
            Canvas.SetTop(b, y);
            b.Width = w;
            b.Height = h;
        }

        static void PonerLinea(Line l, double x1, double y1, double x2, double y2, bool visible)
        {
            if (!visible) { l.Visibility = Visibility.Collapsed; return; }
            l.Visibility = Visibility.Visible;
            l.X1 = x1; l.Y1 = y1; l.X2 = x2; l.Y2 = y2;
        }

        void AlinearZOrder(long hwndXl)
        {
            try
            {
                var hOv = new WindowInteropHelper(this).Handle;
                var hXl = new IntPtr(hwndXl);
                if (hOv == IntPtr.Zero || hXl == IntPtr.Zero) return;

                var prev = GetWindow(hXl, GW_HWNDPREV);
                if (prev == hOv) return;

                if (prev == IntPtr.Zero || (GetWindowLong(prev, GWL_EXSTYLE) & WS_EX_TOPMOST) != 0)
                {
                    SetWindowPos(hOv, HWND_NOTOPMOST, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE);
                    var p2 = GetWindow(hXl, GW_HWNDPREV);
                    if (p2 != hOv && p2 != IntPtr.Zero && (GetWindowLong(p2, GWL_EXSTYLE) & WS_EX_TOPMOST) == 0)
                        SetWindowPos(hOv, p2, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE);
                }
                else
                {
                    SetWindowPos(hOv, prev, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE);
                }
            }
            catch { }
        }

        void Vigilar()
        {
            if (!activo || objetivoActual == null || !objetivoActual.Valido)
            {
                vigilante.Stop();
                if (IsVisible) Hide();
                return;
            }

            // Volver a cadencia de reposo si pasó más de 1.2 s sin scroll/actividad
            if (vigilante.Interval.TotalMilliseconds < IntervaloReposoMs - 5 &&
                Environment.TickCount64 - ticksUltimaActividad > 1200)
            {
                vigilante.Interval = TimeSpan.FromMilliseconds(IntervaloReposoMs);
            }

            var obj = objetivoActual;
            var hXl = new IntPtr(obj.HwndExcel);
            if (!IsWindowVisible(hXl) || IsIconic(hXl))
            {
                if (IsVisible) Hide();
                return;
            }

            if (IsVisible) AlinearZOrder(obj.HwndExcel);

            bool foco = EsExcelEnFoco(obj.HwndExcel);
            if (foco != ultimoExcelConFoco && ultimaGeom != null && ultimaGeom.Valido)
            {
                ultimoExcelConFoco = foco;
                Pintar(ultimaGeom, foco);
            }

            // Detectar movimiento o redimensionado de la ventana de Excel
            if (GetWindowRect(hXl, out var wr))
            {
                int oldW = ultimoRectExcel.Right - ultimoRectExcel.Left;
                int oldH = ultimoRectExcel.Bottom - ultimoRectExcel.Top;
                int newW = wr.Right - wr.Left;
                int newH = wr.Bottom - wr.Top;

                if (oldW > 0 && (wr.Left != ultimoRectExcel.Left || wr.Top != ultimoRectExcel.Top || newW != oldW || newH != oldH))
                {
                    MarcarActividad();
                    if (newW == oldW && newH == oldH && ultimaGeom != null && ultimaGeom.Valido)
                    {
                        // Solo traslación: mover al instante en 0.1 ms sin esperar UIA
                        double dx = wr.Left - ultimoRectExcel.Left;
                        double dy = wr.Top - ultimoRectExcel.Top;
                        ultimoRectExcel = wr;
                        ultimaGeom.Desplazar(dx, dy);
                        mapaActual?.Desplazar(dx, dy);
                        Pintar(ultimaGeom, foco);
                        return;
                    }
                    else
                    {
                        // Redimensionado: invalidar mapa y re-resolver UIA
                        ultimoRectExcel = wr;
                        mapaActual = null;
                        LanzarResolucion(obj, true);
                        return;
                    }
                }
            }

            // Sondeo ligero (< 0.5 ms en segundo plano) para detectar scroll o zoom sin cambiar de celda activa
            if (Interlocked.CompareExchange(ref sondeando, 1, 0) != 0) return;
            var geomSnapshot = ultimaGeom;
            var centinela = mapaActual?.Centinela ?? geomSnapshot?.Centinela;
            var rectCentinela = mapaActual?.Centinela != null ? mapaActual.RectCentinela : (geomSnapshot?.RectCentinela ?? Rect.Empty);

            Task.Run(() =>
            {
                try
                {
                    bool necesitaRefresco = false;
                    if (centinela == null || rectCentinela.IsEmpty)
                    {
                        necesitaRefresco = true;
                    }
                    else
                    {
                        try
                        {
                            Rect rNow = centinela.Current.BoundingRectangle;
                            if (rNow.IsEmpty || rNow.Width < 1 || rNow.Height < 1 ||
                                Math.Abs(rNow.Left - rectCentinela.Left) > 0.5 || Math.Abs(rNow.Top - rectCentinela.Top) > 0.5 ||
                                Math.Abs(rNow.Width - rectCentinela.Width) > 0.5 || Math.Abs(rNow.Height - rectCentinela.Height) > 0.5)
                            {
                                necesitaRefresco = true;
                            }
                        }
                        catch
                        {
                            necesitaRefresco = true;
                        }
                    }

                    if (necesitaRefresco)
                    {
                        var nueva = ResolverEstadoUia(obj, out var grids);
                        Dispatcher.BeginInvoke(new Action(() =>
                        {
                            if (!activo || objetivoActual != obj) return;
                            MarcarActividad();
                            mapaActual = null;
                            ultimaGeom = nueva;
                            bool fNow = EsExcelEnFoco(obj.HwndExcel);
                            ultimoExcelConFoco = fNow;
                            if (nueva != null && nueva.Valido) Pintar(nueva, fNow);
                            else if (IsVisible) Hide();
                        }));

                        // Reconstruir el mapa rápido tras el scroll para que los siguientes movimientos vuelvan a ser < 1 ms
                        if (nueva != null && nueva.Valido && grids != null && grids.Count > 0)
                        {
                            int mapSeq = Interlocked.Increment(ref secuenciaMapa);
                            var mapa = ConstruirMapaViewport(obj.HwndExcel, nueva.GridRect, grids);
                            if (mapa != null && mapa.Valido)
                            {
                                Dispatcher.BeginInvoke(new Action(() =>
                                {
                                    if (!activo || mapSeq != Volatile.Read(ref secuenciaMapa)) return;
                                    mapaActual = mapa;
                                }));
                            }
                        }
                    }
                }
                finally
                {
                    Interlocked.Exchange(ref sondeando, 0);
                }
            });
        }

        public void Ocultar()
        {
            Interlocked.Increment(ref secuencia);
            Interlocked.Increment(ref secuenciaMapa);
            activo = false;
            vigilante.Stop();
            ultimaGeom = null;
            mapaActual = null;
            if (IsVisible) Hide();
        }

        public void CerrarSeguro()
        {
            try
            {
                Ocultar();
                Close();
            }
            catch { }
        }
    }
}
