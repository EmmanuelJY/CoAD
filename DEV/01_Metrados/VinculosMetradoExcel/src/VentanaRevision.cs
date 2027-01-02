// Ventana de revisión celda por celda en Excel (MLINK 0.8.0).
// A la izquierda, las celdas del grupo con su estado, el título de su última nota y su valor; a la derecha, la celda elegida:
// sus datos, los botones de estado y sus notas (se leen y editan en la misma página).
// Estados de celda: Pendiente y Por verificar los pone MLINK según el valor; Observada (duda o error), Aprobada y No aplica
// los pone el revisor; Corregida la pone MLINK cuando cambia el valor de una celda observada. Una celda tiene un solo estado
// aunque esté en varios grupos. Los grupos se guardan dentro del libro (DatosInternos.GruposRevision).
// Funciona sin AutoCAD: si está conectado, además encuadra los objetos de la celda.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using VinculosMetrado;
using Excel = Microsoft.Office.Interop.Excel;

namespace VinculosMetradoExcel
{
    /// <summary>Una fila de la lista: la celda y lo que se muestra de sus notas.</summary>
    public sealed class FilaRevision
    {
        public ItemRevision It;
        public string Nota = "";       // título de la nota más reciente
        public int Notas;
        public VentanaRevision Dueno;
    }

    public sealed class VentanaRevision : Window
    {
        // Corre en su propio hilo STA con Dispatcher.Run(): la cola de mensajes de Excel no intercepta las teclas al escribir.
        static volatile VentanaRevision instancia;
        static volatile Dispatcher hiloInstancia;
        static int abriendo;

        public static void Abrir()
        {
            var w0 = instancia; var d0 = hiloInstancia;
            if (w0 != null && d0 != null && !d0.HasShutdownStarted)
            {
                d0.BeginInvoke(new Action(() =>
                {
                    if (!w0.IsLoaded) return;
                    _ = w0.CargarLibroAsync();
                    if (w0.WindowState == WindowState.Minimized) w0.WindowState = WindowState.Normal;
                    w0.Activate();
                }));
                return;
            }
            if (Interlocked.CompareExchange(ref abriendo, 1, 0) != 0) return;
            var t = new Thread(() =>
            {
                var d = Dispatcher.CurrentDispatcher;
                SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(d));
                d.UnhandledException += (s, e) => { Registro.Log("VentanaRevision: " + e.Exception); e.Handled = true; };
                VentanaRevision w;
                try { w = new VentanaRevision(); }
                catch (Exception ex)
                {
                    Interlocked.Exchange(ref abriendo, 0);
                    Registro.Log("abrir VentanaRevision: " + ex);
                    MessageBox.Show("No se pudo abrir la ventana Revisión celdas:\n\n" + ex.Message, "MLINK", MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }
                instancia = w; hiloInstancia = d;
                Interlocked.Exchange(ref abriendo, 0);
                w.Closed += (s, e) => { instancia = null; hiloInstancia = null; d.BeginInvokeShutdown(DispatcherPriority.Background); };
                w.Show();
                w.Activate();
                Dispatcher.Run();
            });
            t.SetApartmentState(ApartmentState.STA);
            t.IsBackground = true;
            t.Name = "MLINK revision celdas";
            t.Start();
        }

        public static void RefrescarSiAbierta()
        {
            var w = instancia; var d = hiloInstancia;
            if (w != null && d != null && !d.HasShutdownStarted)
                d.BeginInvoke(new Action(() => { if (w.IsLoaded) _ = w.CargarLibroAsync(); }));
        }

        // ------------------------------------------------------------------ controles

        readonly ComboBox cbGrupo = new ComboBox { MinWidth = 220, FontWeight = FontWeights.SemiBold, HorizontalContentAlignment = HorizontalAlignment.Stretch };
        // 0.8.7: en la vista completa los grupos van en un recuadro a la izquierda, con su avance (cerradas/total) y la barra de estados
        readonly ListBox lbGrupos = new ListBox { BorderThickness = new Thickness(0), HorizontalContentAlignment = HorizontalAlignment.Stretch };
        readonly Border panelGrupos = new Border();
        readonly TextBlock tGrupoEt = new TextBlock { Text = "Grupo", FontSize = 12, VerticalAlignment = VerticalAlignment.Center };
        // 0.8.9: resumen por estado (chips, barra y texto) y botón de grupos: se mueven según la vista
        readonly StackPanel bloqueResumen = new StackPanel();
        readonly DockPanel cabGrupos = new DockPanel { Margin = new Thickness(2, 0, 0, 0) };
        Button bMenu;
        DockPanel fila1Cab;
        StackPanel spCabecera;
        readonly Dictionary<string, List<Action<ResumenCeldas>>> avanceGrupos = new Dictionary<string, List<Action<ResumenCeldas>>>();
        readonly TextBlock tLibro = new TextBlock { FontSize = 11.5, TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center };
        readonly WrapPanel pResumen = new WrapPanel { Margin = new Thickness(0, 8, 0, 0) };
        readonly BarraEstados barra = new BarraEstados(8) { Margin = new Thickness(0, 7, 0, 1) };     // avance por estado, un tramo de color por estado
        readonly TextBlock tAvance = new TextBlock { FontSize = 11.5, Margin = new Thickness(0, 3, 0, 0) };
        readonly ComboBox cbVista = new ComboBox { Width = 150, ToolTip = "Qué celdas se muestran" };
        readonly ComboBox cbCampo = new ComboBox { Width = 96, Margin = new Thickness(6, 0, 0, 0), ToolTip = "Dónde buscar el texto" };
        readonly ComboBox cbNotas = new ComboBox { Width = 134, Margin = new Thickness(6, 0, 0, 0), ToolTip = "Mostrar según tengan o no notas" };
        readonly ComboBox cbOrden = new ComboBox { Width = 150, ToolTip = "Orden de la lista: lo siguen Anterior, Siguiente y el paso automático" };
        readonly Button bSentido = new Button { Width = 30, Margin = new Thickness(4, 0, 0, 0), Padding = new Thickness(0, 3, 0, 3), ToolTip = "Invertir el orden" };
        readonly TextBox edBuscar = new TextBox();
        readonly ListBox lista = new ListBox { SelectionMode = SelectionMode.Extended, HorizontalContentAlignment = HorizontalAlignment.Stretch, BorderThickness = new Thickness(0) };
        readonly TextBlock tLista = new TextBlock { FontSize = 11.5, Margin = new Thickness(2, 6, 0, 0) };
        readonly CheckBox ckAvanzar = new CheckBox { Content = "Pasar a la siguiente al marcar", Margin = new Thickness(0, 0, 14, 0), ToolTip = "Al poner un estado, elige la celda siguiente de la lista (según el filtro y el orden)" };
        readonly CheckBox ckCad = new CheckBox { Content = "Encuadrar en AutoCAD", ToolTip = "Si AutoCAD está conectado, encuadra los objetos de la celda al elegirla. Sin AutoCAD no pasa nada." };
        readonly CheckBox ckFijar = new CheckBox { Content = "Siempre visible", VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(10, 0, 0, 0), ToolTip = "Mantiene esta ventana por encima de Excel mientras recorres las celdas" };
        readonly ContentControl detalle = new ContentControl();
        readonly ScrollViewer sDetalle = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled };
        readonly Border bAvisoOcultos = new Border { Margin = new Thickness(0, 0, 0, 8), Padding = new Thickness(10, 7, 10, 7), CornerRadius = new CornerRadius(6), BorderThickness = new Thickness(1), BorderBrush = new SolidColorBrush(Color.FromRgb(0xD9, 0x7A, 0x06)), Visibility = Visibility.Collapsed };
        readonly TextBlock tAvisoOcultos = new TextBlock { TextWrapping = TextWrapping.Wrap, FontSize = 11.5 };
        readonly Button btnMostrarOcultos = new Button { Content = "Mostrar ocultos en AutoCAD", Margin = new Thickness(0, 6, 0, 0), Padding = new Thickness(8, 3, 8, 3), HorizontalAlignment = HorizontalAlignment.Left };
        readonly TextBlock tPie = new TextBlock { FontSize = 11.5, TextWrapping = TextWrapping.Wrap };
        readonly Grid cuerpo = new Grid();
        readonly Border panelLista = new Border();
        readonly Border panelDetalle = new Border();
        List<string> ultimosHandlesOcultos = new List<string>();
        string ultimoDwgOcultos = "";

        LibroVmt lv;
        string libroNombre = "", libroRuta = "", libroHoja = "";
        GrupoRevision grupo;
        bool cargando, marcando, leyendoValores;
        DateTime avanzo;            // un doble clic en un estado marcaría también la siguiente, sin haberla visto
        DateTime ultimaLectura;
        int hueco;

        // notas en el detalle: como en la pestaña Notas, una fila por nota que se despliega con un clic y se edita con doble clic
        readonly HashSet<string> notasAbiertas = new HashSet<string>(StringComparer.OrdinalIgnoreCase);     // clave|id
        /// <summary>Notas a medio escribir: "clave|id" de una nota en edición o "+|clave base" de una nueva → (id o "", clave, borrador).
        /// Sobreviven al cambiar de celda.</summary>
        readonly Dictionary<string, (string id, string clave, BorradorNota b)> borradores = new Dictionary<string, (string, string, BorradorNota)>(StringComparer.OrdinalIgnoreCase);
        string enfocar;              // llave del editor que toma el foco al dibujarse
        string celdaMostrada;        // para volver arriba solo al cambiar de celda
        TextBox rapida;              // modo compacto: nota rápida
        bool compacta = Vmx.Pref.RevisionCompacta;
        double anchoCompleto, altoCompleto;
        readonly Button bModo = new Button { Padding = new Thickness(10, 3, 10, 3), Margin = new Thickness(6, 0, 0, 0) };
        readonly HashSet<string> celdasVistas = new HashSet<string>(StringComparer.OrdinalIgnoreCase);   // celdas a las que ya se abrió la última nota
        StackPanel filtros2;
        UniformGrid navLista;
        DockPanel spLista, spDet;
        readonly GridSplitter divisor = new GridSplitter { ShowsPreview = false, Background = Brushes.Transparent };

        VentanaRevision()
        {
            Title = "Revisión de celdas — MLINK";
            var area = SystemParameters.WorkArea;
            Width = Math.Min(1040, area.Width - 40); Height = Math.Min(860, area.Height - 20); MinWidth = 460; MinHeight = 520;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            ShowInTaskbar = true;
            Tema.Llenar(Resources);
            SetResourceReference(BackgroundProperty, "Fondo");
            SetResourceReference(ForegroundProperty, "Texto");
            FontFamily = new FontFamily("Segoe UI Variable Text, Segoe UI");
            FontSize = 12.5;
            SourceInitialized += (a, b) => Tema.BarraDe(this);

            var raiz = new DockPanel();

            // ---------------------------------------------------------- pie
            var pie = new Border { Padding = new Thickness(12, 6, 12, 6), BorderThickness = new Thickness(0, 1, 0, 0), Child = tPie };
            pie.SetResourceReference(Border.BackgroundProperty, "Superficie");
            pie.SetResourceReference(Border.BorderBrushProperty, "Borde");
            tPie.SetResourceReference(TextBlock.ForegroundProperty, "Texto2");
            DockPanel.SetDock(pie, Dock.Bottom);
            raiz.Children.Add(pie);

            // ---------------------------------------------------------- cabecera: grupo, menú y resumen
            var cab = new Border { Padding = new Thickness(14, 10, 14, 10), BorderThickness = new Thickness(0, 0, 0, 1) };
            cab.SetResourceReference(Border.BackgroundProperty, "Superficie");
            cab.SetResourceReference(Border.BorderBrushProperty, "Borde");
            var spCab = spCabecera = new StackPanel();
            var fila1 = fila1Cab = new DockPanel();
            bMenu = new Button { Content = "⋯  Grupos", ToolTip = "Crear, reunir, renombrar, exportar o borrar grupos", Padding = new Thickness(10, 3, 10, 3), Margin = new Thickness(6, 0, 0, 0) };
            bMenu.Click += (s, e) => { var m = MenuGrupos(); m.PlacementTarget = bMenu; m.Placement = PlacementMode.Bottom; m.IsOpen = true; };
            var bAct = new Button { Content = "↻", ToolTip = "Volver a leer el libro activo y los valores de las celdas", Width = 32, Padding = new Thickness(0, 3, 0, 3), Margin = new Thickness(6, 0, 0, 0) };
            bAct.Click += (s, e) => _ = CargarLibroAsync();
            ckFijar.Click += (s, e) => Topmost = ckFijar.IsChecked == true;
            bModo.Click += (s, e) => { compacta = !compacta; Vmx.Pref.RevisionCompacta = compacta; Vmx.Pref.Guardar(); AplicarModo(); };
            DockPanel.SetDock(ckFijar, Dock.Right); DockPanel.SetDock(bAct, Dock.Right); DockPanel.SetDock(bMenu, Dock.Right); DockPanel.SetDock(bModo, Dock.Right);
            fila1.Children.Add(ckFijar); fila1.Children.Add(bAct); fila1.Children.Add(bMenu); fila1.Children.Add(bModo);
            // el combo del grupo se estira a todo el ancho libre (0.8.7); el libro va a su derecha
            var gGrupo = new DockPanel { LastChildFill = true };
            tGrupoEt.SetResourceReference(TextBlock.ForegroundProperty, "Texto2");
            DockPanel.SetDock(tGrupoEt, Dock.Left);
            gGrupo.Children.Add(tGrupoEt);
            tLibro.SetResourceReference(TextBlock.ForegroundProperty, "Texto2");
            tLibro.MaxWidth = 240;
            DockPanel.SetDock(tLibro, Dock.Right);
            gGrupo.Children.Add(tLibro);
            cbGrupo.Margin = new Thickness(8, 0, 10, 0);

            gGrupo.Children.Add(cbGrupo);
            fila1.Children.Add(gGrupo);
            spCab.Children.Add(fila1);
            cbGrupo.SelectionChanged += (s, e) =>
            {
                if (cargando || !(cbGrupo.SelectedItem is ComboBoxItem it)) return;
                ElegirGrupo((string)it.Tag);
            };
            lbGrupos.SelectionChanged += (s, e) =>
            {
                if (cargando || !(lbGrupos.SelectedItem is ListBoxItem it)) return;
                ElegirGrupo((string)it.Tag);
            };
            bloqueResumen.Children.Add(pResumen);
            bloqueResumen.Children.Add(barra);
            tAvance.SetResourceReference(TextBlock.ForegroundProperty, "Texto2");
            tAvance.TextWrapping = TextWrapping.Wrap;
            bloqueResumen.Children.Add(tAvance);
            spCab.Children.Add(bloqueResumen);
            cab.Child = spCab;
            DockPanel.SetDock(cab, Dock.Top);
            raiz.Children.Add(cab);

            // ---------------------------------------------------------- lista (izquierda)
            foreach (var v in RevisionCeldas.Vistas) cbVista.Items.Add(v);
            cbVista.SelectedItem = RevisionCeldas.Vistas.Contains(Vmx.Pref.VistaRevision) ? Vmx.Pref.VistaRevision : RevisionCeldas.VistaPorRevisar;
            cbVista.SelectionChanged += (s, e) => { Vmx.Pref.VistaRevision = cbVista.SelectedItem as string ?? RevisionCeldas.VistaPorRevisar; Vmx.Pref.Guardar(); Listar(); hueco = 0; ResaltarResumen(); };
            foreach (var v in RevisionCeldas.Campos) cbCampo.Items.Add(v);
            foreach (var v in RevisionCeldas.FiltrosNotas) cbNotas.Items.Add(v);
            cbNotas.SelectedIndex = 0;
            foreach (var v in MotorRevision.Ordenes) cbOrden.Items.Add(v);
            cbOrden.SelectedItem = MotorRevision.Ordenes.Contains(Vmx.Pref.OrdenRevision) ? Vmx.Pref.OrdenRevision : MotorRevision.OrdenGrupo;
            bSentido.Content = Vmx.Pref.OrdenRevisionAlReves ? "↓" : "↑";
            var hBuscar = VistaNotas.ConHint(edBuscar, "Buscar…");
            var pista = (TextBlock)((Grid)hBuscar).Children[1];
            cbCampo.SelectionChanged += (s, e) =>
            {
                var c = cbCampo.SelectedItem as string;
                pista.Text = c == RevisionCeldas.EnCelda ? "F350, F350:L360, F, 350…" : c == RevisionCeldas.EnElemento ? "Buscar en el elemento…"
                           : c == RevisionCeldas.EnNota ? "Buscar en las notas…" : "Buscar…";
                edBuscar.ToolTip = c == RevisionCeldas.EnCelda ? "Celda (F350), columna (F), fila (350) o rango (F350:L360, F:H, 350:360). Varias: sepáralas con coma o espacio."
                                 : c == RevisionCeldas.EnTodo ? "Busca en celda, elemento, columna, valor, estado, sustento y notas" : pista.Text;
                if (edBuscar.Text.Length > 0) Listar();
                hueco = 0;
            };
            cbCampo.SelectedIndex = 0;
            edBuscar.TextChanged += (s, e) => { Listar(); hueco = 0; };
            cbNotas.SelectionChanged += (s, e) => { Listar(); hueco = 0; };
            cbOrden.SelectionChanged += (s, e) => { Vmx.Pref.OrdenRevision = cbOrden.SelectedItem as string ?? MotorRevision.OrdenGrupo; Vmx.Pref.Guardar(); Listar(); hueco = 0; };
            bSentido.Click += (s, e) =>
            {
                Vmx.Pref.OrdenRevisionAlReves = !Vmx.Pref.OrdenRevisionAlReves;
                bSentido.Content = Vmx.Pref.OrdenRevisionAlReves ? "↓" : "↑";
                Vmx.Pref.Guardar(); Listar(); hueco = 0;
            };

            var spL = spLista = new DockPanel { Margin = new Thickness(12, 10, 8, 8) };
            var filtros = new StackPanel();
            var f1 = new DockPanel();
            DockPanel.SetDock(cbVista, Dock.Left); DockPanel.SetDock(cbCampo, Dock.Left);
            hBuscar.Margin = new Thickness(6, 0, 0, 0);
            f1.Children.Add(cbVista); f1.Children.Add(cbCampo); f1.Children.Add(hBuscar);
            filtros.Children.Add(f1);
            var f2 = filtros2 = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 6, 0, 0) };
            f2.Children.Add(cbOrden); f2.Children.Add(bSentido); f2.Children.Add(cbNotas);
            filtros.Children.Add(f2);
            DockPanel.SetDock(filtros, Dock.Top);
            // 0.8.8: en la vista completa los grupos van en un recuadro encima de los filtros y la lista
            DockPanel.SetDock(panelGrupos, Dock.Top);
            spL.Children.Add(panelGrupos);
            spL.Children.Add(filtros);

            var nav = navLista = new UniformGrid { Rows = 1, Margin = new Thickness(0, 6, 0, 0) };
            nav.Children.Add(Btn("◀  Anterior", "Celda anterior de la lista (↑)", () => Mover(-1)));
            nav.Children.Add(Btn("Siguiente  ▶", "Celda siguiente de la lista (↓)", () => Mover(1)));
            DockPanel.SetDock(nav, Dock.Bottom);
            spL.Children.Add(nav);
            tLista.SetResourceReference(TextBlock.ForegroundProperty, "Texto2");
            DockPanel.SetDock(tLista, Dock.Bottom);
            spL.Children.Add(tLista);

            ScrollViewer.SetHorizontalScrollBarVisibility(lista, ScrollBarVisibility.Disabled);
            VirtualizingPanel.SetIsVirtualizing(lista, true);
            VirtualizingPanel.SetVirtualizationMode(lista, VirtualizationMode.Recycling);
            VirtualizingPanel.SetScrollUnit(lista, ScrollUnit.Pixel);
            lista.ItemTemplate = new DataTemplate { VisualTree = new FrameworkElementFactory(typeof(FilaCeldaUi)) };
            lista.SelectionChanged += (s, e) =>
            {
                if (cargando) return;
                OcultarAvisoOcultos();
                Detalle();
                if (lista.SelectedItems.Count == 1) _ = IrACeldaElegida(false);
            };
            lista.MouseDoubleClick += (s, e) => { if (!cargando && lista.SelectedItems.Count >= 1) _ = IrACeldaElegida(true); };
            lista.KeyDown += (s, e) => { if (!cargando && e.Key == Key.Enter && lista.SelectedItems.Count >= 1) { _ = IrACeldaElegida(true); e.Handled = true; } };
            var marcoLista = new Border { CornerRadius = new CornerRadius(8), BorderThickness = new Thickness(1), Margin = new Thickness(0, 8, 0, 0), Padding = new Thickness(2), Child = lista };
            marcoLista.SetResourceReference(Border.BackgroundProperty, "Superficie");
            marcoLista.SetResourceReference(Border.BorderBrushProperty, "Borde");
            lista.SetResourceReference(BackgroundProperty, "Superficie");
            spL.Children.Add(marcoLista);
            panelLista.Child = spL;

            // ---------------------------------------------------------- detalle (derecha)
            var spD = spDet = new DockPanel { Margin = new Thickness(8, 10, 14, 8) };
            var opts = new WrapPanel { Margin = new Thickness(0, 8, 0, 0) };
            ckAvanzar.IsChecked = Vmx.Pref.AvanzarAlMarcar;
            ckAvanzar.Click += (s, e) => { Vmx.Pref.AvanzarAlMarcar = ckAvanzar.IsChecked == true; Vmx.Pref.Guardar(); };
            ckCad.IsChecked = LibroVmt.Cad.Conectado;
            opts.Children.Add(ckAvanzar); opts.Children.Add(ckCad);   // pintar la celda: en Configuración › Revisión
            DockPanel.SetDock(opts, Dock.Bottom);
            spD.Children.Add(opts);
            var spAv = new StackPanel();
            spAv.Children.Add(tAvisoOcultos);
            btnMostrarOcultos.Click += (s, e) => _ = MostrarOcultosCad();
            spAv.Children.Add(btnMostrarOcultos);
            bAvisoOcultos.Child = spAv;
            bAvisoOcultos.SetResourceReference(Border.BackgroundProperty, "AcentoSuave");
            DockPanel.SetDock(bAvisoOcultos, Dock.Top);
            spD.Children.Add(bAvisoOcultos);
            var marcoDet = new Border { CornerRadius = new CornerRadius(8), BorderThickness = new Thickness(1), Padding = new Thickness(16, 14, 16, 14) };
            marcoDet.SetResourceReference(Border.BackgroundProperty, "Superficie");
            marcoDet.SetResourceReference(Border.BorderBrushProperty, "Borde");
            sDetalle.Content = detalle;
            marcoDet.Child = sDetalle;
            spD.Children.Add(marcoDet);
            panelDetalle.Child = spD;

            var spG = new DockPanel { Margin = new Thickness(0, 0, 0, 10) };
            var tG = cabGrupos;
            var tG2 = NotaUi.Texto("cerradas / total", 11, "Texto2");
            tG2.ToolTip = "Cerradas = aprobadas y no aplica";
            tG2.VerticalAlignment = VerticalAlignment.Center;
            tG2.Margin = new Thickness(0, 0, 8, 0);
            DockPanel.SetDock(tG2, Dock.Right);
            tG.Children.Add(tG2);
            var tG1 = NotaUi.Texto("Grupos de revisión", 12.5, "Texto", FontWeights.SemiBold);
            tG1.VerticalAlignment = VerticalAlignment.Center;
            tG.Children.Add(tG1);
            DockPanel.SetDock(tG, Dock.Top);
            spG.Children.Add(tG);
            ScrollViewer.SetHorizontalScrollBarVisibility(lbGrupos, ScrollBarVisibility.Disabled);
            lbGrupos.SetResourceReference(BackgroundProperty, "Superficie");
            lbGrupos.MaxHeight = 170;          // con muchos grupos se desplaza; la lista de celdas sigue teniendo el espacio
            var marcoG = new Border { CornerRadius = new CornerRadius(8), BorderThickness = new Thickness(1), Margin = new Thickness(0, 6, 0, 0), Padding = new Thickness(2), Child = lbGrupos };
            marcoG.SetResourceReference(Border.BackgroundProperty, "Superficie");
            marcoG.SetResourceReference(Border.BorderBrushProperty, "Borde");
            spG.Children.Add(marcoG);
            panelGrupos.Child = spG;
            cuerpo.Children.Add(panelLista);
            cuerpo.Children.Add(divisor);
            cuerpo.Children.Add(panelDetalle);
            raiz.Children.Add(cuerpo);
            Content = raiz;
            SizeChanged += (s, e) => Acomodar();
            anchoCompleto = Width; altoCompleto = Height;
            AplicarModo();

            PreviewKeyDown += Tecla;
            Activated += (s, e) =>
            {
                if ((DateTime.Now - ultimaLectura).TotalSeconds > 2) _ = LeerValoresAsync(true);      // pudo cambiar valores en Excel
                else if (!EditandoNotas()) Detalle();                                                   // o notas en el panel
            };
            _ = CargarLibroAsync();
        }

        /// <summary>Lista y detalle lado a lado; en una ventana angosta, uno debajo del otro.</summary>
        /// <summary>Lista y detalle lado a lado en una ventana ancha; uno sobre otro en la compacta o angosta. El divisor se arrastra.</summary>
        void Acomodar()
        {
            bool lado = !compacta && (ActualWidth <= 0 ? Width >= 780 : ActualWidth >= 780);
            var clave = compacta ? "c" : lado ? "h" : "v";
            if ((string)cuerpo.Tag == clave) return;          // no perder lo que el usuario arrastró
            cuerpo.Tag = clave;
            cuerpo.ColumnDefinitions.Clear(); cuerpo.RowDefinitions.Clear();
            // en la compacta la lista va arriba con menos filtros y márgenes
            // la compacta tiene los mismos filtros, más angostos
            cbVista.Width = compacta ? 112 : 150; cbCampo.Width = compacta ? 82 : 96;
            cbOrden.Width = compacta ? 138 : 150; cbNotas.Width = compacta ? 130 : 134;
            spLista.Margin = compacta ? new Thickness(10, 8, 10, 2) : new Thickness(12, 10, 8, 8);
            spDet.Margin = compacta ? new Thickness(10, 2, 10, 8) : new Thickness(8, 10, 14, 8);
            // grupos en recuadro solo en la completa ancha; en la compacta o angosta se elige en el combo de arriba
            panelGrupos.Visibility = lado ? Visibility.Visible : Visibility.Collapsed;
            // completa ancha: el botón de grupos va junto al recuadro de grupos y el resumen por estado encima del detalle (y de las notas)
            Mover(bMenu, lado ? (Panel)cabGrupos : fila1Cab, lado ? 0 : 2);          // en la cabecera, en su lugar entre ↻ y Compacta
            DockPanel.SetDock(bMenu, Dock.Right);
            bMenu.Margin = lado ? new Thickness(0) : new Thickness(6, 0, 0, 0);
            Mover(bloqueResumen, lado ? (Panel)spDet : spCabecera, lado ? 0 : -1);
            DockPanel.SetDock(bloqueResumen, Dock.Top);
            bloqueResumen.Margin = lado ? new Thickness(2, 0, 2, 10) : new Thickness(0);
            cbGrupo.Visibility = tGrupoEt.Visibility = lado ? Visibility.Collapsed : Visibility.Visible;
            if (lado)
            {
                cuerpo.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.0, GridUnitType.Star), MinWidth = 340 });     // 0.8.6: lista más ancha
                cuerpo.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(6) });
                cuerpo.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.0, GridUnitType.Star), MinWidth = 380 });
                Grid.SetColumn(panelLista, 0); Grid.SetRow(panelLista, 0);
                Grid.SetColumn(divisor, 1); Grid.SetRow(divisor, 0);
                Grid.SetColumn(panelDetalle, 2); Grid.SetRow(panelDetalle, 0);
                divisor.Width = 6; divisor.Height = double.NaN;
                divisor.ResizeDirection = GridResizeDirection.Columns; divisor.HorizontalAlignment = HorizontalAlignment.Stretch; divisor.VerticalAlignment = VerticalAlignment.Stretch;
                divisor.Cursor = Cursors.SizeWE;
            }
            else
            {
                cuerpo.RowDefinitions.Add(new RowDefinition { Height = new GridLength(compacta ? 0.75 : 0.9, GridUnitType.Star), MinHeight = 150 });
                cuerpo.RowDefinitions.Add(new RowDefinition { Height = new GridLength(6) });
                cuerpo.RowDefinitions.Add(new RowDefinition { Height = new GridLength(compacta ? 1.25 : 1.1, GridUnitType.Star), MinHeight = 220 });
                Grid.SetColumn(panelLista, 0); Grid.SetRow(panelLista, 0);
                Grid.SetColumn(divisor, 0); Grid.SetRow(divisor, 1);
                Grid.SetColumn(panelDetalle, 0); Grid.SetRow(panelDetalle, 2);
                divisor.Height = 6; divisor.Width = double.NaN;
                divisor.ResizeDirection = GridResizeDirection.Rows; divisor.HorizontalAlignment = HorizontalAlignment.Stretch; divisor.VerticalAlignment = VerticalAlignment.Stretch;
                divisor.Cursor = Cursors.SizeNS;
            }
        }

        /// <summary>Ícono (fuente de íconos de Windows) y texto del botón de estado, del mismo color. El actual se marca con el recuadro grueso y la negrita, sin un segundo check.</summary>
        static UIElement ContenidoBoton(string texto, string glifo, Brush color, double tam)
        {
            var sp = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center };
            if (!string.IsNullOrEmpty(glifo)) sp.Children.Add(new TextBlock { Text = glifo, FontFamily = IconoEstado.Fuente, FontSize = tam, Foreground = color, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 6, 0) });
            sp.Children.Add(new TextBlock { Text = texto, TextTrimming = TextTrimming.CharacterEllipsis, Foreground = color, VerticalAlignment = VerticalAlignment.Center });
            return sp;
        }

        static IEnumerable<(string v, int n)> Conteos(ResumenCeldas r) => new[]
        {
            (EstadoCelda.SinEstado, r.SinEstado), (EstadoCelda.Pendiente, r.Pendiente), (EstadoCelda.PorVerificar, r.PorVerificar), (EstadoCelda.Observada, r.Observada),
            (EstadoCelda.Error, r.Error), (EstadoCelda.Corregida, r.Corregida), (EstadoCelda.Aprobada, r.Aprobada), (EstadoCelda.NoAplica, r.NoAplica),
        };

        /// <summary>Saca un control de su panel y lo pone en otro (índice -1 = al final; en un DockPanel el orden decide el acomodo).</summary>
        static void Mover(UIElement el, Panel destino, int indice)
        {
            if (el == null || destino == null) return;
            if (VisualTreeHelper.GetParent(el) is Panel actual) { if (actual == destino) return; actual.Children.Remove(el); }
            if (indice < 0 || indice > destino.Children.Count) destino.Children.Add(el); else destino.Children.Insert(indice, el);
        }

        /// <summary>Completa: lista y detalle lado a lado, con todos los filtros y el resumen. Compacta: ventana angosta con la lista arriba y el detalle abajo.</summary>
        void AplicarModo()
        {
            bModo.Content = compacta ? "⤢  Completa" : "⤡  Compacta";
            bModo.ToolTip = compacta ? "Volver a la vista completa: lista, filtros y detalle" : "Vista compacta: ventana angosta con la lista arriba y la celda (estados y notas) abajo";
            pResumen.Visibility = compacta ? Visibility.Collapsed : Visibility.Visible;
            // cabecera angosta: el grupo se achica, el libro se oculta y los botones se acortan
            tLibro.Visibility = compacta ? Visibility.Collapsed : Visibility.Visible;
            cbGrupo.MinWidth = compacta ? 0 : 260; cbGrupo.Width = double.NaN;       // se estira al ancho libre
            ckFijar.Content = compacta ? "Fijar" : "Siempre visible";
            if (compacta) bModo.Content = "⤢";
            // todo un poco más chico en la compacta, para que quepa como la 0.7
            if (Content is FrameworkElement raizV) raizV.LayoutTransform = compacta ? new ScaleTransform(0.9, 0.9) : Transform.Identity;
            var area = SystemParameters.WorkArea;
            if (compacta)
            {
                if (ActualWidth > 600) { anchoCompleto = ActualWidth; altoCompleto = ActualHeight; }
                MinWidth = 380; Width = Math.Min(460, area.Width - 40); Height = Math.Min(Math.Max(Height, 700), area.Height - 20);
            }
            else
            {
                MinWidth = 460; Width = Math.Min(Math.Max(anchoCompleto, 980), area.Width - 40); Height = Math.Min(Math.Max(altoCompleto, 640), area.Height - 20);
            }
            FilaCeldaUi.Compacta = compacta;
            Acomodar();
            ActualizarResumenYLista();
        }

        bool EditandoNotas() => borradores.Count > 0 && EditandoCelda(Elegidos().Count == 1 ? Elegidos()[0] : null);
        bool EditandoCelda(ItemRevision it) => it != null && borradores.Values.Any(v => string.Equals(ClaveBase(v.clave), ClaveBase(it.Id), StringComparison.OrdinalIgnoreCase));

        static Button Btn(string txt, string tip, Action acc, bool primario = false)
        {
            var b = new Button { Content = txt, ToolTip = tip, Margin = new Thickness(0, 0, 6, 0), Padding = new Thickness(10, 4, 10, 4) };
            if (primario) b.SetResourceReference(StyleProperty, "Primario");
            b.Click += (s, e) => { try { acc(); } catch (Exception ex) { Registro.Log("VentanaRevision: " + ex); } };
            return b;
        }

        void Pie(string s) => tPie.Text = s;

        /// <summary>1 Observada · 2 Error · 3 Aprobada · 4 No aplica · 5 Corregida · 0 Por verificar · N nota nueva (fuera de los cuadros de texto).
        /// En la vista compacta ↑ ↓ pasan de celda.</summary>
        void Tecla(object s, KeyEventArgs e)
        {
            var f = Keyboard.FocusedElement as DependencyObject;
            if (f is TextBoxBase || f is ComboBox || f is ComboBoxItem || Keyboard.Modifiers != ModifierKeys.None) return;
            string accion = null;
            switch (e.Key)
            {
                case Key.D1: case Key.NumPad1: accion = EstadoCelda.Observada; break;
                case Key.D2: case Key.NumPad2: accion = EstadoCelda.AccionError; break;
                case Key.D3: case Key.NumPad3: accion = EstadoCelda.Aprobada; break;
                case Key.D4: case Key.NumPad4: accion = EstadoCelda.NoAplica; break;
                case Key.D5: case Key.NumPad5: accion = EstadoCelda.Corregida; break;
                case Key.D0: case Key.NumPad0: accion = EstadoCelda.AccionQuitar; break;
                case Key.D6: case Key.NumPad6: accion = EstadoCelda.Pendiente; break;
                case Key.D7: case Key.NumPad7: accion = EstadoCelda.SinEstado; break;
                case Key.Up: case Key.Down: if (compacta) { e.Handled = true; Mover(e.Key == Key.Up ? -1 : 1); } return;
                case Key.N: if (Elegidos().Count == 1) { e.Handled = true; NuevaNota(); } return;
            }
            if (accion == null || Elegidos().Count == 0) return;
            e.Handled = true;
            _ = Marcar(accion);
        }

        // ------------------------------------------------------------------ carga

        public async Task CargarLibroAsync()
        {
            LibroVmt actual = null;
            string nom = "", ruta = "", hoja = "";
            int migrados = 0;
            try
            {
                await Vmx.EnMacro(() =>
                {
                    actual = Vmx.Actual;
                    if (actual == null) return;
                    try { nom = actual.Wb.Name ?? ""; } catch { }
                    try { ruta = actual.Ruta ?? ""; } catch { }
                    hoja = actual.Hoja ?? "";
                    actual.MigrarRevision();                     // grupos que reúnen a otros: celdas nuevas
                    migrados = actual.CambiosMigracion;
                    if (migrados > 0) { actual.CambiosMigracion = 0; actual.Guardar(); }
                });
            }
            catch (Exception ex) { Registro.Log("VentanaRevision.CargarLibro: " + ex.Message); }

            lv = actual; libroNombre = nom; libroRuta = ruta; libroHoja = hoja;
            if (lv == null)
            {
                tLibro.Text = "No hay un libro abierto en Excel.";
                cbGrupo.Items.Clear(); lista.ItemsSource = null; pResumen.Children.Clear();
                Detalle();
                return;
            }
            tLibro.Text = libroNombre + (string.IsNullOrEmpty(libroHoja) ? "" : " · " + libroHoja);
            LlenarGrupos();
            ActualizarResumenYLista();
            if (migrados > 0) Pie("Revisión pasada a los estados de celda (" + migrados + " cambios): los comentarios ahora son notas de la celda.");
            await LeerValoresAsync(false);
        }

        void LlenarGrupos()
        {
            var idPrev = grupo?.Id;
            var gs = lv.Internos.GruposRevision;
            grupo = gs.FirstOrDefault(x => x.Id == idPrev) ?? gs.FirstOrDefault();
            cargando = true;
            cbGrupo.Items.Clear(); lbGrupos.Items.Clear(); avanceGrupos.Clear();
            foreach (var g in gs)
            {
                var tip = g.Incluye.Count > 0 ? "Reúne: " + string.Join(", ", g.Incluye.Select(i => gs.FirstOrDefault(x => x.Id == i)?.Nombre).Where(x => x != null)) : null;
                var nombre = (g.Incluye.Count > 0 ? "⊕ " : "") + g.Nombre;
                cbGrupo.Items.Add(new ComboBoxItem { Content = DatoCombo(g.Id, nombre), ContentTemplate = PlantillaCombo, HorizontalContentAlignment = HorizontalAlignment.Stretch, Tag = g.Id, IsSelected = g.Id == grupo?.Id, ToolTip = tip });
                lbGrupos.Items.Add(new ListBoxItem { Content = FilaGrupo(g.Id, nombre, true), Tag = g.Id, IsSelected = g.Id == grupo?.Id, ToolTip = tip, Padding = new Thickness(6, 5, 6, 5) });
            }
            cargando = false;
            ActualizarAvanceGrupos();
        }

        /// <summary>
        /// Una línea por grupo: nombre, avance «21/30» (cerradas / total) y, en el recuadro de la vista completa, la barra de estados
        /// entre los dos. En el combo (compacta) solo el nombre y el avance, a la derecha.
        /// </summary>
        FrameworkElement FilaGrupo(string id, string nombre, bool conBarra)
        {
            var dp = new Grid();
            dp.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(conBarra ? 1.1 : 1, GridUnitType.Star) });
            if (conBarra) dp.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star), MinWidth = 60 });
            dp.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto, MinWidth = 48 });       // el avance nunca se recorta: el nombre cede
            if (conBarra) dp.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(42) });
            var tNom = new TextBlock { Text = nombre, TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center };
            dp.Children.Add(tNom);
            var tn = new TextBlock { FontSize = 12, FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(8, 0, 2, 0) };
            tn.SetResourceReference(TextBlock.ForegroundProperty, "Texto2");
            Grid.SetColumn(tn, conBarra ? 2 : 1);
            dp.Children.Add(tn);
            // 0.9.4: el combo estira su contenido (el tema respeta HorizontalContentAlignment): sin ancho fijo, el nombre cede y el avance nunca se recorta
            TextBlock tPct = null;
            if (conBarra)
            {
                tPct = new TextBlock { FontSize = 11, VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Right };
                tPct.SetResourceReference(TextBlock.ForegroundProperty, "Texto2");
                Grid.SetColumn(tPct, 3);
                dp.Children.Add(tPct);
            }
            BarraEstados b = null;
            if (conBarra) { b = new BarraEstados(6) { Margin = new Thickness(10, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center }; Grid.SetColumn(b, 1); dp.Children.Add(b); }
            var sp = dp;
            if (!avanceGrupos.TryGetValue(id, out var l)) avanceGrupos[id] = l = new List<Action<ResumenCeldas>>();
            l.Add(r =>
            {
                tn.Text = r.Cerradas + "/" + r.Total;
                tn.ToolTip = r.Cerradas + " de " + r.Total + " celdas cerradas (aprobadas o no aplica) · " + r.PctCerrado.ToString("P0", CultureInfo.CurrentCulture);
                if (b != null) b.Resumen = r;
                if (tPct != null) tPct.Text = r.PctCerrado.ToString("P0", CultureInfo.CurrentCulture);
                tNom.FontWeight = r.Completa ? FontWeights.SemiBold : FontWeights.Normal;
                tNom.ToolTip = nombre + "\n" + r.Total + " celdas: " + string.Join(" · ", BarraEstados.Tramos(r).Where(x => x.n > 0).Select(x => x.n + " " + x.estado.ToLowerInvariant()));
            });
            return sp;
        }

        /// <summary>0.9.4: fila del combo de grupo como dato (no como control), para que el contenido elegido se estire como la lista y el avance nunca se recorte.</summary>
        sealed class FilaCombo : System.ComponentModel.INotifyPropertyChanged
        {
            string avance = "";
            public string Nombre { get; set; } = "";
            public string Avance { get => avance; set { avance = value; PropertyChanged?.Invoke(this, new System.ComponentModel.PropertyChangedEventArgs(nameof(Avance))); } }
            public event System.ComponentModel.PropertyChangedEventHandler PropertyChanged;
        }

        static DataTemplate plantillaCombo;
        static DataTemplate PlantillaCombo
        {
            get
            {
                if (plantillaCombo != null) return plantillaCombo;
                var g = new FrameworkElementFactory(typeof(Grid));
                var c0 = new FrameworkElementFactory(typeof(ColumnDefinition)); c0.SetValue(ColumnDefinition.WidthProperty, new GridLength(1, GridUnitType.Star));
                var c1 = new FrameworkElementFactory(typeof(ColumnDefinition)); c1.SetValue(ColumnDefinition.WidthProperty, GridLength.Auto);
                g.AppendChild(c0); g.AppendChild(c1);
                var tN = new FrameworkElementFactory(typeof(TextBlock));
                tN.SetBinding(TextBlock.TextProperty, new System.Windows.Data.Binding("Nombre"));
                tN.SetValue(TextBlock.TextTrimmingProperty, TextTrimming.CharacterEllipsis);
                tN.SetValue(TextBlock.VerticalAlignmentProperty, VerticalAlignment.Center);
                g.AppendChild(tN);
                var tA = new FrameworkElementFactory(typeof(TextBlock));
                tA.SetBinding(TextBlock.TextProperty, new System.Windows.Data.Binding("Avance"));
                tA.SetValue(Grid.ColumnProperty, 1);
                tA.SetValue(TextBlock.MarginProperty, new Thickness(10, 0, 0, 0));
                tA.SetValue(TextBlock.FontSizeProperty, 12.0);
                tA.SetValue(TextBlock.VerticalAlignmentProperty, VerticalAlignment.Center);
                tA.SetResourceReference(TextBlock.ForegroundProperty, "Texto2");
                g.AppendChild(tA);
                return plantillaCombo = new DataTemplate { VisualTree = g };
            }
        }

        FilaCombo DatoCombo(string id, string nombre)
        {
            var f = new FilaCombo { Nombre = nombre };
            if (!avanceGrupos.TryGetValue(id, out var l)) avanceGrupos[id] = l = new List<Action<ResumenCeldas>>();
            l.Add(r => f.Avance = r.Cerradas + "/" + r.Total);
            return f;
        }

        /// <summary>Pone al día el «cerradas/total» y la barra de cada grupo (tras marcar o leer valores).</summary>
        void ActualizarAvanceGrupos()
        {
            if (lv == null) return;
            foreach (var g in lv.Internos.GruposRevision)
                if (avanceGrupos.TryGetValue(g.Id, out var l)) { var r = RevisionCeldas.Resumir(g.Items); foreach (var a in l) a(r); }
        }

        void ElegirGrupo(string id)
        {
            grupo = lv?.Internos.GruposRevision.FirstOrDefault(x => x.Id == id);
            hueco = 0;
            cargando = true;
            foreach (ComboBoxItem x in cbGrupo.Items) x.IsSelected = (string)x.Tag == id;
            foreach (ListBoxItem x in lbGrupos.Items) x.IsSelected = (string)x.Tag == id;
            cargando = false;
            ActualizarResumenYLista();
        }

        /// <summary>Lee los valores actuales de las celdas: una observada que cambió pasa a Corregida y una aprobada que cambió vuelve a Por verificar.</summary>
        async Task LeerValoresAsync(bool avisar)
        {
            var libro = lv;
            if (libro == null || leyendoValores || libro.Internos.GruposRevision.Count == 0) return;
            leyendoValores = true;
            ultimaLectura = DateTime.Now;
            List<string> cambios = null;
            bool pintar = Vmx.Pref.PintarRevision;
            try
            {
                await Vmx.EnMacro(() =>
                {
                    cambios = RevisionExcel.ActualizarValores(libro, pintar);
                    if (cambios.Count > 0) libro.Guardar();
                });
            }
            catch (Exception ex) { Registro.Log("VentanaRevision.LeerValores: " + ex.Message); }
            finally { leyendoValores = false; }
            if (libro != lv) return;
            if (cambios != null && cambios.Count > 0)
            {
                ActualizarResumenYLista();
                Pie((cambios.Count == 1 ? "Cambió el valor de una celda: " : cambios.Count + " celdas cambiaron de valor: ") + string.Join(" · ", cambios.Take(4)) + (cambios.Count > 4 ? "…" : ""));
                Vmx.EnUi(() => { Vmx.Panel?.Mostrar(); return Task.CompletedTask; });
            }
            else if (avisar || !EditandoNotas()) { Listar(); }
        }

        void ActualizarResumenYLista()
        {
            pResumen.Children.Clear();
            if (grupo == null)
            {
                barra.Resumen = null;
                tAvance.Text = "";
                lista.ItemsSource = null;
                Detalle();
                return;
            }
            var r = RevisionCeldas.Resumir(grupo.Items);
            barra.Resumen = r;
            ActualizarAvanceGrupos();
            foreach (var (v, n) in Conteos(r))
                if (n > 0 || v != EstadoCelda.SinEstado) pResumen.Children.Add(ChipResumen(v, n));      // «Sin estado» solo si hay alguna
            var partida = TextoPartidas(EstadosPartidas(grupo));
            if (compacta)
            {
                // compacta: ícono y cantidad de cada estado, como la 0.7
                tAvance.Inlines.Clear();
                var c2 = TryFindResource("Texto2") as Brush ?? Brushes.Gray;
                tAvance.Inlines.Add(new System.Windows.Documents.Run(r.Total + " celdas") { Foreground = c2 });
                foreach (var (v, n) in Conteos(r))
                {
                    if (n == 0) continue;
                    tAvance.Inlines.Add(new System.Windows.Documents.Run("   "));
                    tAvance.Inlines.Add(IconoEstado.Trozo(v, 11));
                    tAvance.Inlines.Add(new System.Windows.Documents.Run(" "));
                    tAvance.Inlines.Add(new System.Windows.Documents.Run(n.ToString(CultureInfo.CurrentCulture)) { ToolTip = v });
                }
                tAvance.Inlines.Add(new System.Windows.Documents.Run("   · " + r.PctCerrado.ToString("P0", CultureInfo.CurrentCulture) + " cerrado") { Foreground = c2 });
                tAvance.ToolTip = r.PorRevisar + " sin cerrar" + (partida.Length > 0 ? " · " + partida : "");
                ResaltarResumen();
                Listar();
                return;
            }
            tAvance.ToolTip = null;
            var eps = EstadosPartidas(grupo);
            tAvance.Text = r.Total + " celdas · " + r.PorRevisar + " sin cerrar · " + r.PctCerrado.ToString("P0", CultureInfo.CurrentCulture) + " cerrado"
                         + (partida.Length > 0 ? " · " + partida : "")
                         + (r.Completa && eps.Count > 0 && eps.Any(x => x.est != EstadosAvance.Revisada) ? "  ✓ Todo aprobado: marca la partida como Revisada en el panel cuando la hayas revisado." : "");
            ResaltarResumen();
            Listar();
        }

        /// <summary>Avance de cada partida que tiene celdas en el grupo, según el rango de cada una (un código repetido va aparte).</summary>
        List<(PartidaXl p, string est)> EstadosPartidas(GrupoRevision g)
        {
            if (lv == null || !lv.Analizado || g == null) return new List<(PartidaXl, string)>();
            return lv.PartidasDe(g).Select(p => (p, lv.Avance(p)?.Estado ?? EstadosAvance.Pendiente)).ToList();
        }

        string TextoPartidas(List<(PartidaXl p, string est)> l)
        {
            if (l.Count == 0) return "";
            if (l.Count == 1) return "partida " + lv.EtiquetaPartida(l[0].p) + ": " + l[0].est;
            return l.Count + " partidas: " + string.Join(", ", l.GroupBy(x => x.est).Select(x => x.Count() + " " + x.Key.ToLowerInvariant()));
        }

        /// <summary>Contador por estado; clic = filtrar la lista por ese estado (otro clic vuelve a «Por revisar»).</summary>
        Border ChipResumen(string visible, int n)
        {
            var sp = new StackPanel { Orientation = Orientation.Horizontal };
            var ic = IconoEstado.Crear(visible, 11.5); ic.Margin = new Thickness(0, 0, 6, 0);
            sp.Children.Add(ic);
            sp.Children.Add(NotaUi.Texto(visible == EstadoCelda.Error ? "Error" : visible, 11.5, "Texto"));
            var tn = NotaUi.Texto(" " + n, 11.5, "Texto", FontWeights.SemiBold);
            sp.Children.Add(tn);
            var b = new Border { CornerRadius = new CornerRadius(12), Padding = new Thickness(9, 3, 10, 3), Margin = new Thickness(0, 0, 6, 4), BorderThickness = new Thickness(1), Child = sp, Cursor = Cursors.Hand, Tag = visible, Opacity = n == 0 ? 0.55 : 1 };
            b.ToolTip = Explicacion(visible) + "\nClic: ver solo estas celdas.";
            b.SetResourceReference(Border.BorderBrushProperty, "Borde");
            b.SetResourceReference(Border.BackgroundProperty, "Superficie2");
            b.MouseLeftButtonUp += (s, e) => cbVista.SelectedItem = (cbVista.SelectedItem as string) == RevisionCeldas.VistaDe(visible) ? RevisionCeldas.VistaPorRevisar : RevisionCeldas.VistaDe(visible);
            return b;
        }

        void ResaltarResumen()
        {
            foreach (var b in pResumen.Children.OfType<Border>())
            {
                bool on = RevisionCeldas.VistaDe(b.Tag as string) == (cbVista.SelectedItem as string);
                if (on) { b.SetResourceReference(Border.BackgroundProperty, "Seleccion"); b.SetResourceReference(Border.BorderBrushProperty, "Acento"); }
                else { b.SetResourceReference(Border.BackgroundProperty, "Superficie2"); b.SetResourceReference(Border.BorderBrushProperty, "Borde"); }
            }
        }

        internal static string Explicacion(string visible)
        {
            switch (visible)
            {
                case EstadoCelda.Pendiente: return "Pendiente: la celda aún no tiene dato (naranja claro). Lo pone MLINK.";
                case EstadoCelda.PorVerificar: return "Por verificar: tiene dato y nadie lo ha revisado (lila). Lo pone MLINK.";
                case EstadoCelda.Observada: return "Observada: hay una duda sobre el valor (amarillo).";
                case EstadoCelda.Error: return "Error: el valor está mal (rojo).";
                case EstadoCelda.Corregida: return "Corregida: se corrigió el valor de una celda observada (azul). MLINK la pone sola al cambiar el valor; falta volver a revisarla.";
                case EstadoCelda.Aprobada: return "Aprobada: revisada y conforme (verde). Si cambia su valor vuelve a Por verificar.";
                case EstadoCelda.NoAplica: return "No aplica: la celda no corresponde a este metrado (gris).";
                case EstadoCelda.SinEstado: return "Sin estado: sigue en el grupo, pero sin etapa ni color de MLINK (vuelve su relleno original). No cuenta como cerrada.";
                default: return visible;
            }
        }

        void Listar()
        {
            if (lv == null || grupo == null) { lista.ItemsSource = null; tLista.Text = ""; Detalle(); return; }
            var antes = new HashSet<string>(Elegidos().Select(x => x.Id), StringComparer.OrdinalIgnoreCase);
            int pos = lista.SelectedIndex;
            List<FilaRevision> filas;
            try { filas = EnLista(); }
            catch (InvalidOperationException) { return; }          // Excel cambiaba las notas en ese momento: se lista al terminar
            cargando = true;
            try
            {
                lista.ItemsSource = filas;
                foreach (var f in filas) if (antes.Contains(f.It.Id)) lista.SelectedItems.Add(f);
                if (lista.SelectedItems.Count == 0 && pos >= 0) hueco = pos;
            }
            finally { cargando = false; }
            tLista.Text = filas.Count == grupo.Items.Count ? filas.Count + " celdas" : filas.Count + " de " + grupo.Items.Count + " celdas";
            Detalle();
        }

        /// <summary>Celdas del grupo que pasan los filtros, en el orden elegido, con el título de su última nota.</summary>
        List<FilaRevision> EnLista()
        {
            var notas = new Dictionary<string, List<EntradaNota>>(StringComparer.OrdinalIgnoreCase);
            foreach (var kv in lv.Internos.Notas.ToList())
            {
                var k = ClaveBase(kv.Key);
                if (!notas.TryGetValue(k, out var l)) notas[k] = l = new List<EntradaNota>();
                l.AddRange(kv.Value.Entradas);
            }
            List<EntradaNota> De(ItemRevision it) => notas.TryGetValue(ClaveBase(it.Id), out var l) ? l : null;
            var filtradas = RevisionCeldas.Filtrar(grupo.Items, cbVista.SelectedItem as string, cbCampo.SelectedItem as string, edBuscar.Text, cbNotas.SelectedItem as string,
                it => string.Join(" ", (De(it) ?? new List<EntradaNota>()).Select(e => e.Titulo + " " + e.Texto + " " + e.Tipo + " " + string.Join(" ", (e.Propiedades ?? new Dictionary<string, string>()).Values))),
                it => (De(it)?.Count ?? 0) > 0);
            var orden = MotorRevision.Ordenar(filtradas, cbOrden.SelectedItem as string, Vmx.Pref.OrdenRevisionAlReves);
            return orden.Select(it =>
            {
                var l = De(it);
                var ult = l?.OrderByDescending(e => e.Fecha).FirstOrDefault();
                return new FilaRevision { It = it, Nota = ult?.Titulo ?? "", Notas = l?.Count ?? 0, Dueno = this };
            }).ToList();
        }

        List<ItemRevision> Elegidos() => lista.SelectedItems.OfType<FilaRevision>().Select(f => f.It).ToList();
        List<string> IdsEnLista() => (lista.ItemsSource as List<FilaRevision>)?.Select(f => f.It.Id).ToList() ?? new List<string>();

        /// <summary>Tras poner un estado, elige la celda que venía después (y con eso la muestra en Excel y en AutoCAD).</summary>
        string Avanzar(List<string> antes, HashSet<string> marcadas)
        {
            avanzo = DateTime.UtcNow;
            var ahora = lista.ItemsSource as List<FilaRevision> ?? new List<FilaRevision>();
            var id = MotorRevision.SiguienteId(antes, marcadas, new HashSet<string>(ahora.Select(x => x.It.Id)));
            cargando = true; lista.SelectedItems.Clear(); cargando = false;
            if (id == null)
            {
                hueco = ahora.Count;
                Detalle();
                return ahora.Count == 0 ? " No queda ninguna en la lista." : " Era la última de la lista: quedan " + ahora.Count + " antes.";
            }
            int i = ahora.FindIndex(x => x.It.Id == id);
            lista.SelectedIndex = i;
            lista.ScrollIntoView(ahora[i]);
            return " Sigue " + ahora[i].It.Etiqueta + ".";
        }

        void Mover(int paso)
        {
            var filas = lista.ItemsSource as List<FilaRevision>;
            if (filas == null || filas.Count == 0) return;
            int i = lista.SelectedIndex < 0 ? Math.Max(0, Math.Min(filas.Count - 1, paso > 0 ? hueco : hueco - 1)) : Math.Max(0, Math.Min(filas.Count - 1, lista.SelectedIndex + paso));
            if (i == lista.SelectedIndex) { _ = IrACeldaElegida(); return; }
            cargando = true; lista.SelectedItems.Clear(); cargando = false;
            lista.SelectedIndex = i;
            lista.ScrollIntoView(filas[i]);
        }

        static bool yendo;      // solo en el hilo de Excel: el cambio de celda lo hace esta ventana

        /// <summary>Lo llama Excel al cambiar de celda: si el usuario pasó a una que no es la elegida en la lista, la lista deja de marcarla.</summary>
        public static void CeldaCambiada(Excel.Range rango)
        {
            var w = instancia;
            if (w == null || yendo || rango == null) return;
            try
            {
                var clave = ((Excel.Worksheet)rango.Worksheet).Name + "!" + RefXl.Ref(rango.Row, rango.Column);
                w.Dispatcher.InvokeAsync(() => w.SoltarSiNoEs(clave));
            }
            catch (Exception ex) { Registro.Log("VentanaRevision.CeldaCambiada: " + ex.Message); }
        }

        void SoltarSiNoEs(string clave)
        {
            if (marcando || EditandoNotas() || lista.SelectedItems.Count == 0) return;      // con una nota a medio escribir se conserva la fila
            if (Elegidos().Any(x => string.Equals(ClaveBase(x.Id), clave, StringComparison.OrdinalIgnoreCase))) return;
            hueco = lista.SelectedIndex + 1;       // «Siguiente» continúa desde donde estaba
            cargando = true; lista.SelectedItems.Clear(); cargando = false;
            OcultarAvisoOcultos();
            Detalle();
            Pie("");
        }

        // ------------------------------------------------------------------ detalle

        void Detalle()
        {
            var l = Elegidos();
            var it = l.Count == 1 ? l[0] : null;
            UIElement c;
            try
            {
                c = lv == null ? Vacio("Abre un libro en Excel.")
                  : grupo == null ? SinGrupos()
                  : l.Count == 0 ? SinSeleccion()
                  : it == null ? Varias(l)
                  : VerCelda(it);
            }
            catch (InvalidOperationException) { return; }      // Excel cambiaba las notas: se vuelve a mostrar al terminar
            // 0.8.7: con una celda elegida, la celda y los estados quedan fijos y solo se desplazan las notas
            sDetalle.VerticalScrollBarVisibility = it != null ? ScrollBarVisibility.Disabled : ScrollBarVisibility.Auto;
            detalle.Content = c;
            var id = it?.Id ?? "";
            if (id != celdaMostrada) { celdaMostrada = id; sDetalle.ScrollToTop(); }
        }

        UIElement Vacio(string s)
        {
            var t = NotaUi.Texto(s, 12.5, "Texto2");
            t.Margin = new Thickness(0, 10, 0, 0);
            return t;
        }

        UIElement SinGrupos()
        {
            var sp = new StackPanel();
            sp.Children.Add(NotaUi.Texto("Aún no hay grupos de revisión en este libro", 16, "Texto", FontWeights.SemiBold));
            var t = NotaUi.Texto("Un grupo reúne las celdas que vas a revisar, por ejemplo las de una partida. Ubícate en una celda de la partida y créalo desde ella, o selecciona celdas en Excel y agrégalas.", 12.5, "Texto2");
            t.Margin = new Thickness(0, 6, 0, 12);
            sp.Children.Add(t);
            var bp = new WrapPanel();
            bp.Children.Add(Btn("Crear desde la partida activa", "Toma las celdas de medida de la partida donde está la celda activa", () => _ = CrearDesdePartida(), true));
            bp.Children.Add(Btn("Agregar celdas seleccionadas", "Crea un grupo con las celdas seleccionadas en Excel", () => _ = AgregarDesdeSeleccion()));
            sp.Children.Add(bp);
            sp.Children.Add(NotaUi.Separador(16, 10));
            sp.Children.Add(Leyenda());
            return sp;
        }

        UIElement SinSeleccion()
        {
            var sp = new StackPanel();
            var n = (lista.ItemsSource as List<FilaRevision>)?.Count ?? 0;
            sp.Children.Add(NotaUi.Texto(n == 0 ? "Ninguna celda cumple el filtro" : "Elige una celda de la lista", 16, "Texto", FontWeights.SemiBold));
            var t = NotaUi.Texto(n == 0 ? "Cambia el filtro (arriba de la lista) o elige «Todas»."
                : "Con ↑ ↓ o «Siguiente» recorres la lista; la celda se selecciona en Excel y, si AutoCAD está conectado, se encuadran sus objetos. Teclas: 1 Observada · 2 Error · 3 Aprobada · 4 No aplica · 5 Corregida · 6 Pendiente · 7 Sin estado · 0 Por verificar · N nota nueva.", 12.5, "Texto2");
            t.Margin = new Thickness(0, 6, 0, 0);
            sp.Children.Add(t);
            if (!compacta) { sp.Children.Add(NotaUi.Separador(16, 10)); sp.Children.Add(Leyenda()); }
            return sp;
        }

        UIElement Leyenda()
        {
            var sp = new StackPanel();
            sp.Children.Add(NotaUi.Texto("Estados de la celda", 12.5, "Texto", FontWeights.SemiBold));
            foreach (var v in EstadoCelda.Visibles)
            {
                var dp = new DockPanel { Margin = new Thickness(0, 5, 0, 0) };
                var ic = IconoEstado.Crear(v, 12.5); ic.Width = 22; ic.VerticalAlignment = VerticalAlignment.Top; ic.Margin = new Thickness(0, 2, 0, 0);
                DockPanel.SetDock(ic, Dock.Left);
                dp.Children.Add(ic);
                dp.Children.Add(NotaUi.Texto(Explicacion(v), 12, "Texto2"));
                sp.Children.Add(dp);
            }
            return sp;
        }

        UIElement Varias(List<ItemRevision> l)
        {
            var sp = new StackPanel();
            sp.Children.Add(NotaUi.Texto(l.Count + " celdas elegidas", 16, "Texto", FontWeights.SemiBold));
            var t = NotaUi.Texto(string.Join(", ", l.Take(12).Select(x => x.Etiqueta)) + (l.Count > 12 ? "…" : "") + "\nEl estado que pongas se aplica a todas. Las notas se escriben celda por celda.", 12, "Texto2");
            t.Margin = new Thickness(0, 4, 0, 12);
            sp.Children.Add(t);
            sp.Children.Add(BotonesEstado(null));
            var acc = new WrapPanel { Margin = new Thickness(0, 12, 0, 0) };
            acc.Children.Add(Btn("Quitar del grupo", "Quita estas celdas de este grupo (no cambia su color ni sus notas)", () => _ = QuitarItems()));
            sp.Children.Add(acc);
            return sp;
        }

        UIElement VerCelda(ItemRevision it)
        {
            // arriba, fijo: celda, datos y estados; abajo, con su propia barra de desplazamiento: las notas
            var raiz = new DockPanel { LastChildFill = true };
            var sp = new StackPanel();
            DockPanel.SetDock(sp, Dock.Top);
            raiz.Children.Add(sp);
            var vis = EstadoCelda.Visible(it);

            // cabecera: celda, estado y botón Ir
            var cab = new DockPanel();
            var bIr = Btn(compacta ? "◎ Ir" : "◎ Ir a la celda", "Selecciona la celda en Excel y encuadra sus objetos en AutoCAD (doble clic o Enter en la lista)", () => _ = IrACeldaElegida(true));
            bIr.Margin = new Thickness(0);
            DockPanel.SetDock(bIr, Dock.Right);
            cab.Children.Add(bIr);
            // 0.9.3: una sola fila con celda, estado, valor y elemento; encima, rótulos pequeños (se ocultan en ⋯ Grupos › Mostrar rótulos)
            bool rot = Vmx.Pref.RevisionRotulos;
            var fila = new Grid();
            for (int c = 0; c < 3; c++) fila.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            fila.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            fila.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            fila.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            void Poner(UIElement el, int fil, int col) { Grid.SetRow(el, fil); Grid.SetColumn(el, col); fila.Children.Add(el); }
            var sep = compacta ? 12.0 : 16.0;
            string[] rotulos = { "CELDA", "ESTADO", "VALOR", "ELEMENTO" };
            if (rot)
                for (int c = 0; c < 4; c++)
                {
                    var tr = NotaUi.Texto(rotulos[c], 9.5, "Apagado");
                    tr.Margin = new Thickness(c == 0 ? 0 : sep, 0, 0, 1);
                    tr.TextWrapping = TextWrapping.NoWrap;
                    Poner(tr, 0, c);
                }
            var tCel = NotaUi.Texto(it.Etiqueta, compacta ? 17 : 19, "Texto", FontWeights.SemiBold);
            tCel.VerticalAlignment = VerticalAlignment.Center; tCel.TextWrapping = TextWrapping.NoWrap;
            Poner(tCel, 1, 0);
            var colEst = NotaUi.Pincel(EstadoCelda.HexFuerte(vis));
            var chipSp = new StackPanel { Orientation = Orientation.Horizontal };
            chipSp.Children.Add(IconoEstado.Crear(vis, 11));
            chipSp.Children.Add(new TextBlock { Text = "  " + (vis == EstadoCelda.Error ? "Error" : vis), Foreground = colEst, FontWeight = FontWeights.SemiBold, FontSize = 11.5, VerticalAlignment = VerticalAlignment.Center });
            var marcada = it.Fecha.HasValue && it.Estado.Length > 0 ? "\nMarcada: " + NotaUi.Fecha(it.Fecha.Value) + (it.Autor.Length > 0 ? " · " + it.Autor : "") : "";
            Poner(new Border
            {
                CornerRadius = new CornerRadius(10), Padding = new Thickness(8, 2, 10, 2), Margin = new Thickness(sep, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Left,
                BorderBrush = colEst, BorderThickness = new Thickness(1.2), ToolTip = Explicacion(vis) + marcada, Child = chipSp,
            }, 1, 1);
            var tVal = NotaUi.Texto(it.ValorTexto.Length == 0 ? "vacía" : RevisionCeldas.ParaMostrar(it.ValorTexto), compacta ? 14 : 15, it.ValorTexto.Length == 0 ? "Apagado" : "Texto", FontWeights.SemiBold);
            tVal.VerticalAlignment = VerticalAlignment.Center; tVal.Margin = new Thickness(sep, 0, 0, 0); tVal.ToolTip = "Valor de la celda";
            tVal.TextWrapping = TextWrapping.NoWrap; tVal.MaxWidth = compacta ? 110 : 160; tVal.TextTrimming = TextTrimming.CharacterEllipsis;
            Poner(tVal, 1, 2);
            // elemento: columna · elemento (y, en la completa, objetos y otros grupos); se corta con «…» y se ve entero en el tooltip
            var partes = new List<string> { it.Columna, it.Elemento };
            if (!compacta)
            {
                var nObj = HandlesDeItem(it).Count;
                if (nObj > 0) partes.Add("◎ " + nObj + (nObj == 1 ? " objeto" : " objetos"));
                var otros = lv.Internos.GruposRevision.Where(g => g != grupo && g.Items.Any(x => string.Equals(x.Id, it.Id, StringComparison.OrdinalIgnoreCase))).Select(g => g.Nombre).ToList();
                if (otros.Count > 0) partes.Add("también en " + string.Join(", ", otros));
            }
            var txtEl = string.Join(" · ", partes.Where(x => !string.IsNullOrWhiteSpace(x)));
            var tEl = NotaUi.Texto(txtEl.Length == 0 ? "—" : txtEl, compacta ? 12 : 12.5, "Texto2");
            tEl.VerticalAlignment = VerticalAlignment.Center; tEl.Margin = new Thickness(sep, 0, 8, 0);
            tEl.TextWrapping = TextWrapping.NoWrap; tEl.TextTrimming = TextTrimming.CharacterEllipsis; tEl.ToolTip = txtEl.Length == 0 ? null : txtEl;
            Poner(tEl, 1, 3);
            bIr.VerticalAlignment = VerticalAlignment.Bottom;
            cab.Children.Add(fila);
            sp.Children.Add(cab);

            sp.Children.Add(NotaUi.Separador(8, 6));
            sp.Children.Add(BotonesEstado(it));
            sp.Children.Add(NotaUi.Separador(8, 8));
            // 0.8.9: el título «Notas», sus botones y la nota rápida quedan fijos; solo las tarjetas de notas se desplazan
            var (cabNotas, cuerpoNotas) = SeccionNotas(it);
            sp.Children.Add(cabNotas);
            raiz.Children.Add(new ScrollViewer
            {
                Content = cuerpoNotas, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                Padding = new Thickness(0, 0, 4, 0),
            });
            return raiz;
        }

        /// <summary>Los seis estados que puede poner el revisor (it null = varias celdas): Por verificar, Observada, Error, Corregida, Aprobada y No aplica.
        /// Pendiente y Por verificar los decide el valor de la celda: «Por verificar» quita la marca.</summary>
        UIElement BotonesEstado(ItemRevision it)
        {
            var sp = new StackPanel();
            var ug = new UniformGrid { Columns = 4, Margin = new Thickness(0, 2, 0, 0) };
            var vis = it == null ? null : EstadoCelda.Visible(it);
            var ct = (TryFindResource("Texto") as SolidColorBrush)?.Color ?? Colors.Black;
            bool oscuro = ct.R * 0.3 + ct.G * 0.59 + ct.B * 0.11 > 128;          // texto claro = tema oscuro
            foreach (var (accion, visible, texto, tecla) in new[]
            {
                (EstadoCelda.SinEstado, EstadoCelda.SinEstado, "Sin estado", "7"),
                (EstadoCelda.Pendiente, EstadoCelda.Pendiente, "Pendiente", "6"),
                (EstadoCelda.AccionQuitar, EstadoCelda.PorVerificar, "Por verificar", "0"),
                (EstadoCelda.Observada, EstadoCelda.Observada, "Observada", "1"),
                (EstadoCelda.AccionError, EstadoCelda.Error, "Error", "2"),
                (EstadoCelda.Corregida, EstadoCelda.Corregida, "Corregida", "5"),
                (EstadoCelda.Aprobada, EstadoCelda.Aprobada, "Aprobada", "3"),
                (EstadoCelda.NoAplica, EstadoCelda.NoAplica, "No aplica", "4"),
            })
            {
                bool activo = vis == visible;
                var tip = visible == EstadoCelda.PorVerificar
                    ? "Quita la marca: queda Por verificar (o Pendiente si la celda no tiene dato)."
                    : visible == EstadoCelda.Pendiente ? "Pendiente: falta revisarla o sustentarla, aunque ya tenga dato. Sin dato, MLINK la pone sola."
                    : Explicacion(visible);
                // 0.8.7: todos con el mismo estilo: fondo del tema con texto y recuadro del color del estado; el estado actual, relleno y en blanco
                var b = BotonEstadoUi(texto, EstadoCelda.HexFuerte(visible), activo, oscuro, false, IconoEstado.Glifo(visible));
                b.ToolTip = tip + "\nTecla " + tecla;
                var a = accion;
                b.Click += (s, e) => _ = Marcar(a);
                ug.Children.Add(b);
            }
            sp.Children.Add(ug);
            if (it != null && it.Estado == EstadoCelda.Corregida)
            {
                var t = NotaUi.Texto("Cambió su valor después de la observación: revísala otra vez.", 11.5, "Texto2");
                t.Margin = new Thickness(0, 2, 0, 0);
                sp.Children.Add(t);
            }
            return sp;
        }

        /// <summary>Botón de estado con plantilla propia (el tema no le cambia el color al pasar el ratón ni lo apaga).</summary>
        /// <summary>0.9.1: todos los botones de estado iguales y sin relleno: el recuadro, el símbolo y el texto van del color del estado
        /// (un poco más claro en el tema oscuro). El estado actual lleva ✓, recuadro más grueso y letra negrita.</summary>
        internal static Button BotonEstadoUi(string texto, string hex, bool activo, bool oscuro, bool chico = false, string glifo = null)
        {
            var c = (Color)ColorConverter.ConvertFromString(hex);
            var claro = oscuro ? Color.FromRgb((byte)(c.R + (255 - c.R) * 0.3), (byte)(c.G + (255 - c.G) * 0.3), (byte)(c.B + (255 - c.B) * 0.3)) : c;
            var fondo = Brushes.Transparent;
            var hover = new SolidColorBrush(Color.FromArgb(0x26, c.R, c.G, c.B));          // solo al pasar el ratón
            var borde = new FrameworkElementFactory(typeof(Border), "b");
            borde.SetValue(Border.CornerRadiusProperty, new CornerRadius(5));
            borde.SetValue(Border.BorderThicknessProperty, new Thickness(activo ? 2.2 : 1));
            borde.SetValue(Border.BorderBrushProperty, new SolidColorBrush(claro));
            borde.SetValue(Border.BackgroundProperty, fondo);
            borde.SetValue(Border.PaddingProperty, new Thickness(3, 4, 3, 4));
            var cp = new FrameworkElementFactory(typeof(ContentPresenter));
            cp.SetValue(ContentPresenter.HorizontalAlignmentProperty, HorizontalAlignment.Center);
            cp.SetValue(ContentPresenter.VerticalAlignmentProperty, VerticalAlignment.Center);
            borde.AppendChild(cp);
            var plantilla = new ControlTemplate(typeof(Button)) { VisualTree = borde };
            var tr = new Trigger { Property = UIElement.IsMouseOverProperty, Value = true };
            tr.Setters.Add(new Setter(Border.BackgroundProperty, hover, "b"));
            plantilla.Triggers.Add(tr);
            var tp = new Trigger { Property = System.Windows.Controls.Primitives.ButtonBase.IsPressedProperty, Value = true };
            tp.Setters.Add(new Setter(UIElement.OpacityProperty, 0.8, "b"));
            plantilla.Triggers.Add(tp);
            return new Button
            {
                Template = plantilla, Margin = new Thickness(0, 0, 4, 4), FontWeight = activo ? FontWeights.Bold : FontWeights.Normal, Cursor = Cursors.Hand, FontSize = chico ? 10.5 : 11.5,
                Content = ContenidoBoton(texto, glifo, new SolidColorBrush(claro), chico ? 10.5 : 11.5),
            };
        }

        // ------------------------------------------------------------------ notas (como en la pestaña Notas)

        /// <summary>Notas de la celda: una fila con el título por nota; clic la despliega, doble clic en el texto la edita.
        /// Son opcionales: el estado de la celda no depende de ellas.</summary>
        (UIElement cab, UIElement cuerpo) SeccionNotas(ItemRevision it)
        {
            var fijo = new StackPanel();
            var sp = new StackPanel();
            var kb = ClaveBase(it.Id);
            var notas = lv.NotasDeCelda(kb);
            var llaveNueva = "+|" + kb;
            bool hayNueva = borradores.ContainsKey(llaveNueva);
            var cn = new DockPanel { Margin = new Thickness(0, 0, 0, 6) };
            if (!hayNueva)
            {
                // dos formas de escribir: la nota rápida de abajo (propiedades por defecto) o la ventana con el editor completo
                var bV = NotaUi.Boton("⧉ Nota en ventana", "Abre una ventana para escribir la nota completa: Markdown en vivo, categoría y propiedades (toma lo que hayas escrito abajo)", () => NotaEnVentana(it), false, true);
                bV.Margin = new Thickness(6, 0, 0, 0);
                DockPanel.SetDock(bV, Dock.Right);
                cn.Children.Add(bV);
                if (!compacta)
                {
                    var bN = NotaUi.Boton("＋ Aquí con formato", "Abre el editor completo dentro de esta ventana, con lo que hayas escrito abajo", EditorCompleto, false, true);
                    bN.Margin = new Thickness(0);
                    DockPanel.SetDock(bN, Dock.Right);
                    cn.Children.Add(bN);
                }
            }
            // al entrar por primera vez a una celda se abre su nota más reciente, para leerla sin clics
            if (notas.Count > 0 && celdasVistas.Add(kb)) notasAbiertas.Add(notas[0].clave + "|" + notas[0].e.Id);
            cn.Children.Add(NotaUi.Texto(notas.Count == 0 ? "Notas" : "Notas · " + notas.Count, 14, "Texto", FontWeights.SemiBold));
            fijo.Children.Add(cn);

            if (!hayNueva) fijo.Children.Add(NotaRapida(it));
            else
            {
                var (_, clave, b) = borradores[llaveNueva];
                var marco = Tarjeta();
                var ed = EditorDe(it, llaveNueva, "", clave, b);
                marco.Child = ed;
                sp.Children.Add(marco);
            }
            if (notas.Count == 0 && !hayNueva)
            {
                var t = NotaUi.Texto("Sin notas. Son opcionales: ayudan a entender la celda, pero no deciden su estado.", 12, "Texto2");
                t.Margin = new Thickness(0, compacta ? 6 : 0, 0, 0);
                sp.Children.Add(t);
            }
            var multi = notas.Select(x => x.clave).Distinct(StringComparer.OrdinalIgnoreCase).Count() > 1;
            foreach (var (clave, e) in notas) sp.Children.Add(TarjetaNota(it, clave, e, multi));
            return (fijo, sp);
        }

        /// <summary>Ventana emergente con el editor completo (Markdown en vivo, categoría y propiedades) para una nota nueva (id vacío) o una existente.</summary>
        void NotaEnVentana(ItemRevision it, string id = "", string clave = null, BorradorNota b = null)
        {
            if (lv == null || it == null) return;
            clave = clave ?? it.Id;
            if (b == null)
            {
                var txt = (rapida?.Text ?? "").Trim();
                var lineas = txt.Split('\n');
                b = new BorradorNota { Tipo = TiposNota.Observacion, Titulo = lineas.Length > 1 ? lineas[0].Trim() : "", Texto = lineas.Length > 1 ? string.Join("\n", lineas.Skip(1)).Trim() : txt };
            }
            var w = new Window
            {
                Title = (id.Length == 0 ? "Nueva nota · " : "Editar nota · ") + it.Etiqueta + " — MLINK", Width = 680, Height = 600, MinWidth = 460, MinHeight = 360,
                Owner = this, WindowStartupLocation = WindowStartupLocation.CenterOwner, ShowInTaskbar = false,
            };
            Tema.Llenar(w.Resources);
            Tema.Preparar(w);
            w.FontSize = 12.5;
            w.SetResourceReference(BackgroundProperty, "Fondo");
            var esquema = DefPropiedad.Copiar(lv.EsquemaNotas);
            var info = "Celda " + it.Etiqueta + " · " + EstadoCelda.Visible(it) + (it.ValorTexto.Length > 0 ? " · valor " + RevisionCeldas.ParaMostrar(it.ValorTexto) : "");
            var ed = new EditorNota(b, esquema, NotaUi.EtiquetasDe(lv.TodasLasNotas()), info);
            bool guardado = false;
            ed.AlGuardar = x => { guardado = true; w.Close(); if (rapida != null && id.Length == 0) rapida.Text = ""; _ = GuardarNota(it, "", id, clave, x); };
            ed.AlCancelar = () => w.Close();
            ed.AlNuevaPropiedad = d => _ = GuardarEsquema(esquema);
            ed.AlQuitarPropiedad = d => _ = GuardarEsquema(esquema);
            w.Content = new ScrollViewer { Content = new Border { Padding = new Thickness(18, 14, 18, 14), Child = ed }, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
            w.Loaded += (s, e) => ed.Enfocar();
            w.PreviewKeyDown += (s, e) => { if (e.Key == Key.Escape && !guardado) { e.Handled = true; w.Close(); } };
            w.ShowDialog();
        }

        static Border Tarjeta()
        {
            var b = new Border { Margin = new Thickness(0, 0, 0, 6), CornerRadius = new CornerRadius(8), BorderThickness = new Thickness(1), Padding = new Thickness(10, 7, 10, 8) };
            b.SetResourceReference(Border.BackgroundProperty, "Fondo");
            b.SetResourceReference(Border.BorderBrushProperty, "Borde");
            return b;
        }

        UIElement TarjetaNota(ItemRevision it, string clave, EntradaNota e, bool multi)
        {
            var llave = clave + "|" + e.Id;
            bool editando = borradores.ContainsKey(llave);
            bool abierta = editando || notasAbiertas.Contains(llave);
            var card = Tarjeta();
            var raiz = new StackPanel();
            var tipo = string.IsNullOrEmpty(e.Tipo) ? TiposNota.Observacion : e.Tipo;

            var cab = new DockPanel { Background = Brushes.Transparent, Cursor = editando ? Cursors.Arrow : Cursors.Hand, ToolTip = editando ? null : abierta ? "Clic: plegar" : "Clic: leer la nota" };
            var chev = new TextBlock { Text = abierta ? "▾" : "▸", Width = 14, FontSize = 12, VerticalAlignment = VerticalAlignment.Center };
            chev.SetResourceReference(TextBlock.ForegroundProperty, "Texto2");
            DockPanel.SetDock(chev, Dock.Left);
            cab.Children.Add(chev);
            var fecha = NotaUi.Texto(e.Fecha.ToString("d MMM", CultureInfo.CurrentCulture), 11, "Texto2");
            fecha.TextWrapping = TextWrapping.NoWrap; fecha.Margin = new Thickness(6, 0, 0, 0);
            DockPanel.SetDock(fecha, Dock.Right);
            cab.Children.Add(fecha);
            var chip = NotaUi.Chip((e.Resuelta ? "✓ " : "") + tipo, TiposNota.Color(tipo), 10.5);
            chip.Margin = new Thickness(0, 0, 6, 0);
            DockPanel.SetDock(chip, Dock.Left);
            cab.Children.Add(chip);
            var celda = clave.Substring(clave.LastIndexOf('!') + 1);
            var titulo = NotaUi.Texto((multi ? celda + " · " : "") + e.Titulo, 12.5, "Texto", FontWeights.SemiBold);
            titulo.TextWrapping = TextWrapping.NoWrap; titulo.TextTrimming = TextTrimming.CharacterEllipsis;
            cab.Children.Add(titulo);
            cab.MouseLeftButtonUp += (a, b) =>
            {
                if (borradores.ContainsKey(llave)) return;
                if (!notasAbiertas.Remove(llave)) notasAbiertas.Add(llave);
                Detalle();
            };
            raiz.Children.Add(cab);

            if (!abierta)
            {
                var etiquetas = DefPropiedad.Partir(e.Propiedad("Etiquetas"));
                if (etiquetas.Count > 0)
                {
                    var wp = new WrapPanel { Margin = new Thickness(14, 3, 0, 0) };
                    foreach (var x in etiquetas.Take(5)) wp.Children.Add(NotaUi.Chip(x, NotaUi.ColorEtiqueta(x), 10.5));
                    raiz.Children.Add(wp);
                }
                card.Child = raiz;
                return card;
            }

            var cuerpo = new StackPanel { Margin = new Thickness(0, 8, 0, 0) };
            if (editando)
            {
                var (_, cl, b) = borradores[llave];
                cuerpo.Children.Add(EditorDe(it, llave, e.Id, cl, b));
            }
            else
            {
                void Editar() { borradores[llave] = (e.Id, clave, BorradorNota.De(e)); enfocar = llave; Detalle(); }
                var visor = VisorNota.Crear(e, lv.EsquemaNotas.ToList(), multi ? celda : null, (idx, on) => _ = AlternarCasilla(clave, e, idx, on), 12.5, true);
                var wrap = new Border { Background = Brushes.Transparent, Child = visor, ToolTip = "Doble clic para editar · clic en las casillas para marcarlas" };
                wrap.MouseLeftButtonDown += (s, ev) => { if (ev.ClickCount == 2 && !(ev.OriginalSource is CheckBox)) { ev.Handled = true; Editar(); } };
                cuerpo.Children.Add(wrap);
                var acc = new WrapPanel { Margin = new Thickness(0, 8, 0, 0) };
                acc.Children.Add(Btn("✎ Editar", "Edita la nota aquí mismo (también doble clic sobre el texto)", Editar));
                acc.Children.Add(Btn("⧉ En ventana", "Edita la nota en una ventana aparte, con el editor completo y sus propiedades", () => NotaEnVentana(it, e.Id, clave, BorradorNota.De(e))));
                if (!compacta) acc.Children.Add(Btn("Copiar", "Copia el texto Markdown al portapapeles", () => { try { Clipboard.SetText(e.Texto ?? ""); Pie("Nota copiada."); } catch { } }));
                acc.Children.Add(Btn("Borrar", "Borra la nota", () => _ = BorrarNota(clave, e)));
                cuerpo.Children.Add(acc);
            }
            raiz.Children.Add(cuerpo);
            card.Child = raiz;
            return card;
        }

        /// <summary>Editor de una nota: completo (Markdown en vivo y propiedades) en la vista completa; título y texto en la compacta.</summary>
        UIElement EditorDe(ItemRevision it, string llave, string id, string clave, BorradorNota b)
        {
            Action cancelar = () => { borradores.Remove(llave); Detalle(); };
            Action<BorradorNota> guardar = x => _ = GuardarNota(it, llave, id, clave, x);
            bool foco = enfocar == llave; if (foco) enfocar = null;
            if (compacta) return EditorSimple(b, guardar, cancelar, foco);
            var esquema = DefPropiedad.Copiar(lv.EsquemaNotas);
            var info = id.Length == 0 ? "Nueva nota · celda " + it.Etiqueta + " · " + EstadoCelda.Visible(it) + (it.ValorTexto.Length > 0 ? " · valor " + RevisionCeldas.ParaMostrar(it.ValorTexto) : "") : null;
            var ed = new EditorNota(b, esquema, NotaUi.EtiquetasDe(lv.TodasLasNotas()), info);
            ed.AlGuardar = guardar;
            ed.AlCancelar = cancelar;
            ed.AlNuevaPropiedad = d => _ = GuardarEsquema(esquema);
            ed.AlQuitarPropiedad = d => _ = GuardarEsquema(esquema);
            if (foco) ed.Loaded += (s, e) => ed.Enfocar();
            return ed;
        }

        /// <summary>Vista compacta: título y texto con el formato en vivo, sin barra ni propiedades. Ctrl+Enter guarda, Esc cancela. La categoría y las propiedades no cambian.</summary>
        static UIElement EditorSimple(BorradorNota b, Action<BorradorNota> guardar, Action cancelar, bool foco)
        {
            var sp = new StackPanel();
            var edT = new TextBox { Text = b.Titulo ?? "", FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 6) };
            var edX = new EditorVivo { BarraVisible = false, MinAlto = 70, MaxAlto = 260 };
            edX.Texto = b.Texto ?? "";
            edT.TextChanged += (s, e) => b.Titulo = edT.Text;
            edX.AlCambiar = t => b.Texto = t;
            edX.AlGuardar = () => guardar(b);
            edX.AlCancelar = cancelar;
            sp.Children.Add(VistaNotas.ConHint(edT, "Título (opcional)"));
            sp.Children.Add(edX);
            var bp = new WrapPanel { Margin = new Thickness(0, 8, 0, 0) };
            bp.Children.Add(Btn("Guardar", "Guarda la nota (Ctrl+Enter)", () => guardar(b), true));
            bp.Children.Add(Btn("Cancelar", "Descarta los cambios (Esc)", cancelar));
            sp.Children.Add(bp);
            sp.PreviewKeyDown += (s, e) =>
            {
                if (e.Key == Key.Enter && Keyboard.Modifiers == ModifierKeys.Control) { e.Handled = true; guardar(b); }
                else if (e.Key == Key.Escape) { e.Handled = true; cancelar(); }
            };
            if (foco) edX.Loaded += (s, e) => edX.Enfocar();
            return sp;
        }

        /// <summary>Vista compacta: una línea para escribir una nota. Enter la guarda (la primera línea es el título); Mayús+Enter, nueva línea.</summary>
        UIElement NotaRapida(ItemRevision it)
        {
            rapida = new TextBox { AcceptsReturn = true, TextWrapping = TextWrapping.Wrap, MaxHeight = 160, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, ToolTip = "Enter guarda la nota · Mayús+Enter: nueva línea · la primera línea es el título" };
            var caja = rapida;
            caja.PreviewKeyDown += (s, e) =>
            {
                if (e.Key != Key.Enter || Keyboard.Modifiers == ModifierKeys.Shift) return;
                e.Handled = true;
                var txt = caja.Text.Trim();
                if (txt.Length == 0) return;
                var lineas = txt.Split('\n');
                var b = new BorradorNota { Tipo = TiposNota.Observacion, Titulo = lineas.Length > 1 ? lineas[0].Trim() : "", Texto = lineas.Length > 1 ? string.Join("\n", lineas.Skip(1)).Trim() : txt };
                if (b.Texto.Length == 0) b.Texto = b.Titulo;
                _ = GuardarNota(it, "", "", it.Id, b);
            };
            var h = VistaNotas.ConHint(caja, "Escribe una nota y pulsa Enter (Mayús+Enter: otra línea)…");
            h.Margin = new Thickness(0, 0, 0, 8);
            return h;
        }

        /// <summary>Tecla N: escribir en la nota rápida de la celda.</summary>
        void NuevaNota()
        {
            if (Elegidos().Count != 1) { Pie("Elige una sola celda para escribir una nota."); return; }
            if (rapida != null && rapida.IsVisible) rapida.Focus(); else EditorCompleto();
        }

        /// <summary>Pasa lo escrito en la nota rápida al editor completo (Markdown en vivo, categoría y propiedades).</summary>
        void EditorCompleto()
        {
            var l = Elegidos();
            if (l.Count != 1) return;
            var llave = "+|" + ClaveBase(l[0].Id);
            var txt = (rapida?.Text ?? "").Trim();
            if (!borradores.ContainsKey(llave))
            {
                var lineas = txt.Split('\n');
                borradores[llave] = ("", l[0].Id, new BorradorNota { Tipo = TiposNota.Observacion, Titulo = lineas.Length > 1 ? lineas[0].Trim() : "", Texto = lineas.Length > 1 ? string.Join("\n", lineas.Skip(1)).Trim() : txt });
            }
            enfocar = llave;
            Detalle();
        }

        async Task GuardarNota(ItemRevision it, string llave, string id, string clave, BorradorNota b)
        {
            if (string.IsNullOrWhiteSpace(b.Texto) && string.IsNullOrWhiteSpace(b.Titulo)) { Pie("Escribe el título o el texto de la nota."); return; }
            if (string.IsNullOrWhiteSpace(b.Texto)) b.Texto = b.Titulo;
            var libro = lv;
            double? valor = double.TryParse(it.ValorTexto, NumberStyles.Float, CultureInfo.InvariantCulture, out var v) ? v : (double?)null;
            var estado = EstadoCelda.Visible(it);
            EntradaNota nueva = null; bool ok = true;
            try
            {
                await Vmx.EnMacro(() =>
                {
                    if (id.Length == 0) nueva = libro.AgregarNota(clave, b, valor, estado);
                    else ok = libro.CambiarEntrada(clave, id, b);
                });
            }
            catch (Exception ex) { Registro.Log("VentanaRevision.GuardarNota: " + ex); Pie("⚠ No se pudo guardar la nota: " + ex.Message); return; }
            borradores.Remove(llave);
            if (ok) notasAbiertas.Add(clave + "|" + (nueva?.Id ?? id));
            Vmx.EnUi(() => { Vmx.Panel?.Mostrar(); return Task.CompletedTask; });
            Listar();
            Detalle();
            if (id.Length == 0 && llave.Length == 0) rapida?.Focus();        // seguir escribiendo notas rápidas
            Pie(!ok ? "Esa nota ya no existe." : id.Length == 0 ? "Nota guardada en " + it.Etiqueta + "." : "Nota actualizada.");
        }

        async Task GuardarEsquema(List<DefPropiedad> esquema)
        {
            var libro = lv; var copia = DefPropiedad.Copiar(esquema);
            try { await Vmx.EnMacro(() => { libro.Internos.PropiedadesNotas = copia; libro.Guardar(); }); Pie("Propiedades de las notas guardadas en el libro."); }
            catch (Exception ex) { Pie("⚠ No se pudieron guardar las propiedades: " + ex.Message); }
        }

        async Task BorrarNota(string clave, EntradaNota e)
        {
            if (MessageBox.Show(this, "¿Borrar la nota «" + e.Titulo + "»? No se puede deshacer.", "MLINK", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
            var libro = lv;
            try { await Vmx.EnMacro(() => libro.BorrarEntrada(clave, e.Id)); }
            catch (Exception ex) { Pie("⚠ No se pudo borrar: " + ex.Message); return; }
            notasAbiertas.Remove(clave + "|" + e.Id);
            Vmx.EnUi(() => { Vmx.Panel?.Mostrar(); return Task.CompletedTask; });
            Listar();
            Pie("Nota borrada.");
        }

        async Task AlternarCasilla(string clave, EntradaNota e, int idx, bool on)
        {
            var nuevo = Markdown.AlternarCasilla(e.Texto, idx, on);
            if (nuevo == e.Texto) return;
            var b = BorradorNota.De(e); b.Texto = nuevo;
            var libro = lv;
            try { await Vmx.EnMacro(() => libro.CambiarEntrada(clave, e.Id, b)); Pie(on ? "Casilla marcada." : "Casilla desmarcada."); }
            catch (Exception ex) { Pie("⚠ " + ex.Message); }
            Detalle();
        }

        // ------------------------------------------------------------------ estados

        async Task Marcar(string accion)
        {
            if (marcando || (DateTime.UtcNow - avanzo).TotalMilliseconds < 500) return;
            marcando = true;
            try { await MarcarElegidas(accion); }
            catch (Exception ex) { Registro.Log("VentanaRevision.Marcar: " + ex); Pie("⚠ No se pudo marcar: " + ex.Message); }
            finally { marcando = false; }
        }

        async Task MarcarElegidas(string accion)
        {
            var l = Elegidos();
            if (lv == null || grupo == null || l.Count == 0) { Pie("Elige una o más celdas de la lista."); return; }
            bool pintar = Vmx.Pref.PintarRevision;
            var libro = lv; var grp = grupo;
            var antes = IdsEnLista();
            var partidaAntes = EstadosPartidas(grp).ToDictionary(x => x.p, x => x.est);
            await Vmx.EnMacro(() =>
            {
                RevisionExcel.Marcar(libro, l, accion, Environment.UserName, pintar);
                libro.Guardar();
            });
            Vmx.EnUi(() => { Vmx.Panel?.Mostrar(); return Task.CompletedTask; });
            ActualizarResumenYLista();

            // aviso por cada partida (según su rango) que quedó Completa o volvió a En proceso
            var msgPartida = "";
            foreach (var (pp, est) in EstadosPartidas(grp))
            {
                partidaAntes.TryGetValue(pp, out var ant);
                if (est == ant) continue;
                if (est == EstadosAvance.Completa) msgPartida += " La partida " + lv.EtiquetaPartida(pp) + " quedó Completa: márcala como Revisada en el panel cuando la hayas revisado.";
                else if (ant == EstadosAvance.Completa) msgPartida += " La partida " + lv.EtiquetaPartida(pp) + " volvió a En proceso.";
            }
            var quien = l.Count == 1 ? l[0].Etiqueta : l.Count + " celdas";
            var nombre = accion == EstadoCelda.AccionQuitar ? "por verificar" : accion == EstadoCelda.AccionError ? "observada con error" : accion.ToLowerInvariant();

            bool avanzar = ckAvanzar.IsChecked == true && accion != EstadoCelda.AccionQuitar && grupo == grp;
            var sigue = avanzar ? Avanzar(antes, new HashSet<string>(l.Select(x => x.Id))) : "";
            Pie(quien + ": " + nombre + "." + msgPartida + sigue);
        }

        // ------------------------------------------------------------------ AutoCAD

        /// <summary>Clave sin sufijo de sub-celda (.1, .2): solo quita el punto si está DESPUÉS de '!' (evita cortar hojas como "M. PTE 06!F160").</summary>
        internal static string ClaveBase(string clave)
        {
            if (string.IsNullOrEmpty(clave)) return "";
            int bang = clave.LastIndexOf('!');
            int dot = clave.LastIndexOf('.');
            return dot > bang ? clave.Substring(0, dot) : clave;
        }

        List<string> HandlesDeItem(ItemRevision it)
        {
            if (it == null) return new List<string>();
            if (it.Handles != null && it.Handles.Count > 0) return it.Handles;
            return HandlesDeCelda(it.Id);
        }

        void OcultarAvisoOcultos()
        {
            bAvisoOcultos.Visibility = Visibility.Collapsed;
            ultimosHandlesOcultos.Clear();
            ultimoDwgOcultos = "";
        }

        void MostrarAvisoOcultos(ResultadoIrCad r, List<string> hs, string dwg)
        {
            if (r == null || (r.Ok && !r.HayOcultos && r.Faltan == 0)) { OcultarAvisoOcultos(); return; }
            tAvisoOcultos.Text = "⚠ " + (!string.IsNullOrEmpty(r.Advertencia) ? r.Advertencia : r.Mensaje);
            ultimosHandlesOcultos = hs?.ToList() ?? new List<string>();
            ultimoDwgOcultos = dwg ?? "";
            btnMostrarOcultos.Visibility = r.HayOcultos ? Visibility.Visible : Visibility.Collapsed;
            bAvisoOcultos.Visibility = Visibility.Visible;
            Pie(tAvisoOcultos.Text);
        }

        async Task MostrarOcultosCad()
        {
            if (lv == null || ultimosHandlesOcultos.Count == 0) return;
            try
            {
                var hs = ultimosHandlesOcultos.ToList();
                var dwg = ultimoDwgOcultos;
                var r = await Vmx.EnUiResultado(() => lv.IrAObjetosMultiDwg(hs, dwg, true, true));
                MostrarAvisoOcultos(r, hs, dwg);
                if (r.Ok && !r.HayOcultos) Pie("Elementos ocultos mostrados y encuadrados en AutoCAD.");
            }
            catch (Exception ex) { Pie("No se pudieron mostrar los elementos: " + ex.Message); }
        }

        string DwgDeCelda(string clave)
        {
            if (lv == null) return "";
            var c = lv.Proyecto.Celdas.FirstOrDefault(x => string.Equals(ClaveBase(x.Clave), clave, StringComparison.OrdinalIgnoreCase));
            return c != null ? lv.Proyecto.DwgEfectivo(c) : "";
        }

        async Task IrACeldaElegida(bool forzarCad = false)
        {
            var l = Elegidos();
            if (lv == null || l.Count == 0) return;
            var it = l[0];
            if (LibroVmt.ParteDeClave(it.Id, out var hoja, out int f, out int c))
            {
                bool eraActiva = IsActive;
                await Vmx.EnMacro(() =>
                {
                    try
                    {
                        yendo = true;
                        try { Vmx.IrACelda(lv, f, c, hoja); } finally { yendo = false; }
                        if (ServicioResaltador.Activo) ServicioResaltador.NotificarCeldaActiva(true);
                    }
                    catch { }
                });
                if (!forzarCad && eraActiva) try { Activate(); } catch { }      // la ventana conserva el foco al recorrer la lista
            }
            if (ckCad.IsChecked == true || forzarCad)
            {
                if (!LibroVmt.Cad.Conectado && forzarCad) try { await LibroVmt.Cad.Buscar_YConectar(); } catch { }
                if (!LibroVmt.Cad.Conectado)
                {
                    if (forzarCad) Pie(it.Etiqueta + " seleccionada en Excel (AutoCAD no conectado).");
                    return;
                }
                var hs = l.SelectMany(HandlesDeItem).Where(h => !string.IsNullOrWhiteSpace(h)).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
                if (hs.Count > 0)
                {
                    try
                    {
                        var dwg = DwgDeCelda(it.Id);
                        var r = await Vmx.EnUiResultado(() => lv.IrAObjetosMultiDwg(hs, dwg, forzarCad || Vmx.Pref.ActivarCadAlIr, false));
                        MostrarAvisoOcultos(r, hs, dwg);
                        if (r.Ok && !r.HayOcultos && r.Faltan == 0)
                            Pie(it.Etiqueta + " → " + r.Objetos + " objeto(s) encuadrados en " + (string.IsNullOrEmpty(r.Dibujo) ? "AutoCAD" : r.Dibujo) + ".");
                    }
                    catch (Exception ex) { if (forzarCad) Pie("AutoCAD: " + ex.Message); }
                }
                else if (forzarCad) Pie(it.Etiqueta + " seleccionada en Excel (sin objetos CAD vinculados).");
            }
        }

        List<string> HandlesDeCelda(string clave)
        {
            var hs = new List<string>();
            if (lv == null) return hs;
            foreach (var c in lv.Proyecto.Celdas)
            {
                if (!string.Equals(ClaveBase(c.Clave), clave, StringComparison.OrdinalIgnoreCase)) continue;
                if (c.Regla?.Handles != null) hs.AddRange(c.Regla.Handles);
                if (c.Objetos != null) hs.AddRange(c.Objetos.Select(o => o.Handle));
                if (lv.Resultados.TryGetValue(c.Clave, out var r) && r?.Handles != null) hs.AddRange(r.Handles);
            }
            return hs.Where(h => !string.IsNullOrWhiteSpace(h)).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        }

        // ------------------------------------------------------------------ grupos

        ContextMenu MenuGrupos()
        {
            var m = new ContextMenu();
            void Item(string t, string tip, Action a, bool activo = true)
            {
                var mi = new MenuItem { Header = t, ToolTip = tip, IsEnabled = activo };
                mi.Click += (s, e) => { try { a(); } catch (Exception ex) { Registro.Log("VentanaRevision: " + ex); } };
                m.Items.Add(mi);
            }
            bool hay = grupo != null;
            var miRot = new MenuItem { Header = "Mostrar rótulos de la celda", IsCheckable = true, IsChecked = Vmx.Pref.RevisionRotulos, ToolTip = "Rótulos pequeños CELDA · ESTADO · VALOR · ELEMENTO encima de la fila de la celda elegida" };
            miRot.Click += (s, e) => { Vmx.Pref.RevisionRotulos = miRot.IsChecked; Vmx.Pref.Guardar(); Detalle(); };
            m.Items.Add(miRot);
            m.Items.Add(new Separator());
            Item("Nuevo grupo desde la partida activa", "Toma las celdas de medida de la partida donde está la celda activa de Excel (sin las fórmulas que solo usan otras celdas)", () => _ = CrearDesdePartida());
            Item("Agregar las celdas seleccionadas en Excel", "Agrega al grupo actual las celdas seleccionadas (o crea un grupo si no hay)", () => _ = AgregarDesdeSeleccion());
            Item("Nuevo grupo vacío…", "Crea un grupo sin celdas", () => _ = CrearGrupoVacio());
            Item("Nuevo grupo que reúne otros…", "Un grupo mayor (p. ej. «Todo P04») con las celdas de varios grupos, sin duplicarlas: el estado de cada celda es el mismo en todos", () => _ = CrearGrupoCompuesto());
            m.Items.Add(new Separator());
            Item("Renombrar grupo…", null, () => _ = RenombrarGrupo(), hay);
            if (hay && grupo.Incluye.Count > 0) Item("Elegir los grupos que reúne…", null, () => _ = CrearGrupoCompuesto(grupo));
            Item("Quitar del grupo las celdas elegidas", "No cambia sus notas; si la celda no queda en otro grupo, vuelve a su color de antes", () => _ = QuitarItems(), hay && lista.SelectedItems.Count > 0);
            Item("Exportar el grupo a CSV", "Guarda junto al libro un CSV con cada celda, su estado, sustento y su última nota", ExportarCsv, hay);
            m.Items.Add(new Separator());
            Item("Borrar grupo…", "Elimina el grupo; no cambia los colores ni las notas de las celdas", () => _ = BorrarGrupo(), hay);
            return m;
        }

        async Task CrearDesdePartida()
        {
            if (lv == null) { Pie("Abre un libro primero."); return; }
            PartidaXl p = null;
            await Vmx.EnMacro(() =>
            {
                if (!lv.Analizado) lv.Analizar(null);
                try
                {
                    var c = Vmx.App.ActiveCell;
                    if (c != null && string.Equals(((Excel.Worksheet)c.Worksheet).Name, lv.Hoja, StringComparison.OrdinalIgnoreCase)) p = lv.PartidaDe(c.Row);
                }
                catch { }
            });
            p = p ?? lv.Partidas.FirstOrDefault();
            if (p == null) { Pie("No se detectaron partidas en la hoja. Revisa «Rangos de partida» en la cinta."); return; }

            var nombre = PedirTexto("Crear grupo desde partida", "Nombre del grupo de revisión:", lv.EtiquetaPartida(p) + " - " + p.Nombre);
            if (string.IsNullOrWhiteSpace(nombre)) return;

            var nuevo = new GrupoRevision { Nombre = nombre.Trim(), Partida = p.Codigo, Hoja = lv.Hoja };
            var vistos = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            await Vmx.EnMacro(() =>
            {
                Excel.Worksheet ws = null;
                try { ws = (Excel.Worksheet)lv.Wb.Worksheets[lv.Hoja]; } catch { }
                foreach (var d in lv.DatosDe(p))
                {
                    var clave = d.Hoja + "!" + RefXl.Ref(d.Fila, d.Col);
                    if (!vistos.Add(clave)) continue;
                    var hs = HandlesDeCelda(clave);
                    int? colorPrev = null; string est = ""; bool grave = false; string val = RevisionCeldas.TextoValor(d.Valor);
                    if (ws != null)
                    {
                        try
                        {
                            var rng = (Excel.Range)ws.Cells[d.Fila, d.Col];
                            // fuera las fórmulas que solo usan otras celdas (=J161*2, =REDONDEAR.MENOS(J/K;0)+1) y no tienen vínculo CAD
                            if ((bool)rng.HasFormula && Analizador.Literales(rng.Formula as string ?? "", false) == null && hs.Count == 0) continue;
                            val = RevisionCeldas.TextoValor(rng.Value2);
                            if (Convert.ToInt32(rng.Interior.Pattern) != -4142)
                            {
                                int bgr = Convert.ToInt32(rng.Interior.Color);
                                (est, grave) = EstadoCelda.DesdeBgr(bgr);
                                colorPrev = est.Length > 0 ? -1 : bgr;
                            }
                            else colorPrev = -1;
                        }
                        catch { }
                    }
                    var it = new ItemRevision
                    {
                        Id = clave, Etiqueta = RefXl.Ref(d.Fila, d.Col), Partida = p.Codigo, Elemento = d.Descripcion, Columna = d.Encabezado,
                        ValorTexto = val, ValorMarcado = val, Handles = hs, Estado = est, Grave = grave, EstadoInicial = est, ColorPrevioExcel = colorPrev, Esquema = 3, Repintar = true,
                    };
                    var otra = RevisionCeldas.Apariciones(lv.Internos.GruposRevision, clave).FirstOrDefault();
                    if (otra != null) RevisionCeldas.CopiarEstado(otra, it);       // la celda ya se revisa en otro grupo: mismo estado
                    nuevo.Items.Add(it);
                }
                lv.Internos.GruposRevision.Add(nuevo);
                lv.Guardar();
            });
            grupo = nuevo;
            await CargarLibroAsync();
            Pie("Grupo «" + nuevo.Nombre + "» creado con " + nuevo.Items.Count + " celdas.");
        }

        async Task AgregarDesdeSeleccion()
        {
            if (lv == null) { Pie("Abre un libro primero."); return; }
            if (grupo == null)
            {
                var nom = PedirTexto("Nuevo grupo de revisión", "Nombre del grupo:", "Revisión " + DateTime.Now.ToString("dd-MM"));
                if (string.IsNullOrWhiteSpace(nom)) return;
                var g0 = new GrupoRevision { Nombre = nom.Trim(), Hoja = libroHoja };
                await Vmx.EnMacro(() => lv.Internos.GruposRevision.Add(g0));
                grupo = g0;
            }
            int agregadas = 0;
            var grp = grupo;
            await Vmx.EnMacro(() =>
            {
                var sel = Vmx.App.Selection as Excel.Range;
                if (sel == null) return;
                var ws = (Excel.Worksheet)sel.Worksheet;
                int lim = 0;
                foreach (Excel.Range area in sel.Areas)
                {
                    foreach (Excel.Range c in area.Cells)
                    {
                        if (++lim > 2000) break;
                        string r = RefXl.Ref(c.Row, c.Column);
                        string clave = ws.Name + "!" + r;
                        if (grp.Item(clave) != null) continue;
                        string est = ""; bool grave = false; int colorPrev = -1;
                        try
                        {
                            if (Convert.ToInt32(c.Interior.Pattern) != -4142)
                            {
                                int bgr = Convert.ToInt32(c.Interior.Color);
                                (est, grave) = EstadoCelda.DesdeBgr(bgr);
                                colorPrev = est.Length > 0 ? -1 : bgr;
                            }
                        }
                        catch { }
                        string val = "";
                        try { val = RevisionCeldas.TextoValor(c.Value2); } catch { }
                        string elem = "";
                        try { elem = Convert.ToString(((Excel.Range)ws.Cells[c.Row, 1]).Text) ?? ""; } catch { }
                        var it = new ItemRevision
                        {
                            Id = clave, Etiqueta = r, Partida = grp.Partida, Elemento = elem.Trim(), ValorTexto = val, ValorMarcado = val,
                            Handles = HandlesDeCelda(clave), Estado = est, Grave = grave, EstadoInicial = est, ColorPrevioExcel = colorPrev, Esquema = 3, Repintar = true,
                        };
                        var otra = RevisionCeldas.Apariciones(lv.Internos.GruposRevision, clave).FirstOrDefault();
                        if (otra != null) RevisionCeldas.CopiarEstado(otra, it);
                        grp.Items.Add(it);
                        agregadas++;
                    }
                }
                grp.Actualizado = DateTime.Now;
                lv.Guardar();
            });
            await CargarLibroAsync();
            Pie(agregadas + " celda(s) agregadas a «" + grp.Nombre + "».");
        }

        async Task CrearGrupoVacio()
        {
            if (lv == null) return;
            var nom = PedirTexto("Nuevo grupo de revisión", "Nombre del grupo (ej. 504.A - Subestructura):", "504.A - Revisión");
            if (string.IsNullOrWhiteSpace(nom)) return;
            var nuevo = new GrupoRevision { Nombre = nom.Trim(), Hoja = libroHoja };
            await Vmx.EnMacro(() => { lv.Internos.GruposRevision.Add(nuevo); lv.Guardar(); });
            grupo = nuevo;
            await CargarLibroAsync();
            Pie("Grupo «" + nuevo.Nombre + "» creado.");
        }

        /// <summary>Crea (o cambia) un grupo que reúne a otros: sus celdas son las de esos grupos, con el mismo estado.</summary>
        async Task CrearGrupoCompuesto(GrupoRevision existente = null)
        {
            if (lv == null) return;
            var otros = lv.Internos.GruposRevision.Where(g => g != existente).ToList();
            if (otros.Count == 0) { Pie("Primero crea los grupos que quieres reunir."); return; }
            var dlg = new Window
            {
                Title = existente == null ? "Nuevo grupo que reúne otros" : "Grupos que reúne «" + existente.Nombre + "»",
                Width = 420, SizeToContent = SizeToContent.Height, Owner = this, WindowStartupLocation = WindowStartupLocation.CenterOwner, ResizeMode = ResizeMode.NoResize,
            };
            Tema.Llenar(dlg.Resources);
            Tema.Preparar(dlg);
            dlg.FontSize = 12.5;
            var sp = new StackPanel { Margin = new Thickness(14) };
            sp.Children.Add(NotaUi.Texto("Nombre", 12, "Texto2"));
            var edN = new TextBox { Text = existente?.Nombre ?? "Todo " + (libroHoja.Length > 0 ? libroHoja : "el libro"), Margin = new Thickness(0, 2, 0, 10), IsEnabled = existente == null };
            sp.Children.Add(edN);
            sp.Children.Add(NotaUi.Texto("Reúne las celdas de:", 12, "Texto2"));
            var checks = new List<(CheckBox ck, GrupoRevision g)>();
            var spC = new StackPanel { Margin = new Thickness(0, 4, 0, 0) };
            foreach (var g in otros)
            {
                var ck = new CheckBox { Content = g.Nombre + "  (" + g.Items.Count + ")", IsChecked = existente?.Incluye.Contains(g.Id) ?? true, Margin = new Thickness(0, 3, 0, 3) };
                checks.Add((ck, g)); spC.Children.Add(ck);
            }
            sp.Children.Add(new ScrollViewer { Content = spC, MaxHeight = 320, VerticalScrollBarVisibility = ScrollBarVisibility.Auto });
            var t = NotaUi.Texto("Cada celda aparece una sola vez y tiene el mismo estado en todos los grupos. Las celdas nuevas de esos grupos se suman al abrir esta ventana.", 11.5, "Texto2");
            t.Margin = new Thickness(0, 8, 0, 0);
            sp.Children.Add(t);
            var bp = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 14, 0, 0) };
            var ok = new Button { Content = "Aceptar", MinWidth = 84, IsDefault = true, Margin = new Thickness(0, 0, 6, 0) };
            ok.SetResourceReference(StyleProperty, "Primario");
            ok.Click += (s, e) => { dlg.DialogResult = true; dlg.Close(); };
            bp.Children.Add(ok); bp.Children.Add(new Button { Content = "Cancelar", MinWidth = 84, IsCancel = true });
            sp.Children.Add(bp);
            dlg.Content = sp;
            if (dlg.ShowDialog() != true) return;
            var ids = checks.Where(x => x.ck.IsChecked == true).Select(x => x.g.Id).ToList();
            if (ids.Count == 0) { Pie("Elige al menos un grupo."); return; }
            var g2 = existente ?? new GrupoRevision { Nombre = edN.Text.Trim().Length == 0 ? "Todo" : edN.Text.Trim(), Hoja = libroHoja };
            int antes = g2.Items.Count;
            await Vmx.EnMacro(() =>
            {
                g2.Incluye = ids;
                if (existente == null) lv.Internos.GruposRevision.Add(g2);
                RevisionCeldas.Expandir(lv.Internos.GruposRevision);
                g2.Actualizado = DateTime.Now;
                lv.Guardar();
            });
            grupo = g2;
            await CargarLibroAsync();
            Pie("«" + g2.Nombre + "» reúne " + ids.Count + " grupos: " + g2.Items.Count + " celdas" + (existente != null ? " (" + (g2.Items.Count - antes) + " nuevas)." : "."));
        }

        async Task RenombrarGrupo()
        {
            if (lv == null || grupo == null) return;
            var nom = PedirTexto("Renombrar grupo", "Nombre del grupo:", grupo.Nombre);
            if (string.IsNullOrWhiteSpace(nom)) return;
            var g = grupo;
            await Vmx.EnMacro(() => { g.Nombre = nom.Trim(); lv.Guardar(); });
            LlenarGrupos();
            Pie("Grupo renombrado.");
        }

        async Task BorrarGrupo()
        {
            if (lv == null || grupo == null) return;
            if (MessageBox.Show(this, "¿Eliminar el grupo «" + grupo.Nombre + "»? No cambia los colores ni las notas de las celdas.", "MLINK", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
            var g = grupo;
            await Vmx.EnMacro(() =>
            {
                lv.Internos.GruposRevision.Remove(g);
                foreach (var x in lv.Internos.GruposRevision) x.Incluye.Remove(g.Id);
                lv.Guardar();
            });
            grupo = null;
            await CargarLibroAsync();
            Pie("Grupo eliminado.");
        }

        async Task QuitarItems()
        {
            var l = Elegidos();
            if (lv == null || grupo == null || l.Count == 0) return;
            var ids = new HashSet<string>(l.Select(x => x.Id), StringComparer.OrdinalIgnoreCase);
            var g = grupo;
            bool pintar = Vmx.Pref.PintarRevision;
            await Vmx.EnMacro(() =>
            {
                var quitados = g.Items.Where(x => ids.Contains(x.Id)).ToList();
                g.Items.RemoveAll(x => ids.Contains(x.Id));
                // si la celda ya no está en ningún grupo, vuelve a su color de antes
                if (pintar)
                    foreach (var x in quitados)
                        if (!lv.Internos.GruposRevision.Any(gg => gg.Items.Any(y => string.Equals(y.Id, x.Id, StringComparison.OrdinalIgnoreCase))))
                            RevisionExcel.Restaurar(lv.Wb, x);
                g.Actualizado = DateTime.Now; lv.Guardar();
            });
            await CargarLibroAsync();
            Pie(l.Count + " celda(s) quitadas del grupo.");
        }

        void ExportarCsv()
        {
            if (lv == null || grupo == null) { Pie("No hay grupo activo."); return; }
            var dir = Path.GetDirectoryName(libroRuta);
            if (string.IsNullOrEmpty(dir) || !Directory.Exists(dir)) dir = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
            var sbNom = new StringBuilder();
            foreach (var ch in grupo.Nombre) sbNom.Append(char.IsLetterOrDigit(ch) || ch == '-' || ch == '_' ? ch : '_');
            var baseNom = string.IsNullOrEmpty(libroNombre) ? "metrado" : Path.GetFileNameWithoutExtension(libroNombre);
            var ruta = Path.Combine(dir, baseNom + "_REV_" + (sbNom.Length > 0 ? sbNom.ToString() : "grupo") + ".csv");
            string C(string s) { s = s ?? ""; return s.IndexOfAny(new[] { ';', '"', '\n', '\r' }) >= 0 ? "\"" + s.Replace("\"", "\"\"") + "\"" : s; }
            var sb = new StringBuilder();
            sb.AppendLine("Libro;Grupo;Celda;Partida;Elemento;Columna;Valor;Estado;Autor;Fecha;Notas;Última nota");
            foreach (var it in grupo.Items)
            {
                var notas = lv.NotasDeCelda(ClaveBase(it.Id));
                sb.AppendLine(string.Join(";", new[]
                {
                    C(libroNombre), C(grupo.Nombre), C(it.Etiqueta), C(it.Partida), C(it.Elemento), C(it.Columna), C(RevisionCeldas.ParaMostrar(it.ValorTexto)),
                    C(EstadoCelda.Visible(it)), C(it.Autor), it.Fecha?.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture) ?? "",
                    notas.Count.ToString(CultureInfo.InvariantCulture), C(notas.FirstOrDefault().e?.Titulo),
                }));
            }
            try { File.WriteAllText(ruta, sb.ToString(), new UTF8Encoding(true)); Pie("Exportado a " + Path.GetFileName(ruta)); }
            catch (Exception ex) { Pie("⚠ No se pudo exportar: " + ex.Message); }
        }

        string PedirTexto(string titulo, string pregunta, string defecto)
        {
            var dlg = new Window
            {
                Title = titulo, Width = 400, SizeToContent = SizeToContent.Height, Owner = this,
                WindowStartupLocation = WindowStartupLocation.CenterOwner, ResizeMode = ResizeMode.NoResize,
            };
            Tema.Llenar(dlg.Resources);
            Tema.Preparar(dlg);
            dlg.FontSize = 12.5;
            var sp = new StackPanel { Margin = new Thickness(14) };
            sp.Children.Add(new TextBlock { Text = pregunta, Margin = new Thickness(0, 0, 0, 6) });
            var tb = new TextBox { Text = defecto ?? "" };
            sp.Children.Add(tb);
            var bp = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 14, 0, 0) };
            var ok = new Button { Content = "Aceptar", MinWidth = 84, IsDefault = true, Margin = new Thickness(0, 0, 6, 0) };
            ok.SetResourceReference(StyleProperty, "Primario");
            var can = new Button { Content = "Cancelar", MinWidth = 84, IsCancel = true };
            ok.Click += (s, e) => { dlg.DialogResult = true; dlg.Close(); };
            bp.Children.Add(ok); bp.Children.Add(can);
            sp.Children.Add(bp);
            dlg.Content = sp;
            dlg.Loaded += (s, e) => { tb.SelectAll(); tb.Focus(); };
            return dlg.ShowDialog() == true ? tb.Text : null;
        }
    }

    /// <summary>
    /// Una fila de la lista de revisión: icono del estado, celda, columna, elemento, última nota y valor.
    /// Compacta: una sola línea chata, como la 0.7. Completa (0.8.6): dos líneas más altas, la celda arriba y el elemento y la nota abajo.
    /// </summary>
    sealed class FilaCeldaUi : Border
    {
        public static bool Compacta = true;

        public FilaCeldaUi()
        {
            Padding = Compacta ? new Thickness(4, 2, 6, 2) : new Thickness(6, 6, 8, 6);
            Background = Brushes.Transparent;
            DataContextChanged += (a, b) => Construir(DataContext as FilaRevision);
        }

        void Construir(FilaRevision f)
        {
            Child = null;
            if (f == null) return;
            var it = f.It;
            var vis = EstadoCelda.Visible(it);
            Padding = Compacta ? new Thickness(4, 2, 6, 2) : new Thickness(6, 6, 8, 6);
            if (!Compacta) { Child = DosLineas(f, it, vis); return; }
            var dp = new DockPanel();
            var ic = IconoEstado.Crear(vis, 12); ic.Width = 20; ic.ToolTip = VentanaRevision.Explicacion(vis);
            DockPanel.SetDock(ic, Dock.Left);
            dp.Children.Add(ic);
            if (!string.IsNullOrEmpty(it.ValorTexto))
            {
                var tv = NotaUi.Texto(RevisionCeldas.ParaMostrar(it.ValorTexto), 12, "Texto2");
                tv.TextWrapping = TextWrapping.NoWrap; tv.Margin = new Thickness(8, 0, 0, 0);
                tv.FontFamily = new FontFamily("Segoe UI Variable Text, Segoe UI");
                DockPanel.SetDock(tv, Dock.Right);
                dp.Children.Add(tv);
            }
            // una sola línea, como en la 0.7: celda · columna — elemento «última nota»
            var l1 = new TextBlock { TextTrimming = TextTrimming.CharacterEllipsis, TextWrapping = TextWrapping.NoWrap, VerticalAlignment = VerticalAlignment.Center };
            l1.Inlines.Add(new System.Windows.Documents.Run(it.Etiqueta) { FontWeight = FontWeights.SemiBold });
            var c2 = TryFindResource("Texto2") as Brush ?? Brushes.Gray;
            if (!string.IsNullOrEmpty(it.Columna)) l1.Inlines.Add(new System.Windows.Documents.Run(" · " + it.Columna) { Foreground = c2 });
            if (!string.IsNullOrEmpty(it.Elemento)) l1.Inlines.Add(new System.Windows.Documents.Run(" — " + it.Elemento) { Foreground = c2 });
            if (f.Nota.Length > 0)
                l1.Inlines.Add(new System.Windows.Documents.Run("  «" + f.Nota + "»" + (f.Notas > 1 ? " (+" + (f.Notas - 1) + ")" : "")) { FontStyle = FontStyles.Italic });
            l1.ToolTip = it.Etiqueta + (string.IsNullOrEmpty(it.Columna) ? "" : " · " + it.Columna) + (string.IsNullOrEmpty(it.Elemento) ? "" : "\n" + it.Elemento)
                       + (f.Nota.Length > 0 ? "\nÚltima nota: " + f.Nota : "");
            dp.Children.Add(l1);
            Child = dp;
        }

        UIElement DosLineas(FilaRevision f, ItemRevision it, string vis)
        {
            var c2 = TryFindResource("Texto2") as Brush ?? Brushes.Gray;
            var dp = new DockPanel();
            var ic = IconoEstado.Crear(vis, 14); ic.Width = 24; ic.ToolTip = VentanaRevision.Explicacion(vis);
            DockPanel.SetDock(ic, Dock.Left);
            dp.Children.Add(ic);
            var sp = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            // línea 1: celda · columna ............ valor
            var f1 = new DockPanel();
            if (!string.IsNullOrEmpty(it.ValorTexto))
            {
                var tv = NotaUi.Texto(RevisionCeldas.ParaMostrar(it.ValorTexto), 13, "Texto");
                tv.TextWrapping = TextWrapping.NoWrap; tv.Margin = new Thickness(8, 0, 0, 0); tv.FontWeight = FontWeights.SemiBold;
                tv.FontFamily = new FontFamily("Segoe UI Variable Text, Segoe UI");
                DockPanel.SetDock(tv, Dock.Right);
                f1.Children.Add(tv);
            }
            var l1 = new TextBlock { TextTrimming = TextTrimming.CharacterEllipsis, TextWrapping = TextWrapping.NoWrap, FontSize = 13 };
            l1.Inlines.Add(new System.Windows.Documents.Run(it.Etiqueta) { FontWeight = FontWeights.SemiBold });
            if (!string.IsNullOrEmpty(it.Columna)) l1.Inlines.Add(new System.Windows.Documents.Run(" · " + it.Columna) { Foreground = c2 });
            l1.Inlines.Add(new System.Windows.Documents.Run("   " + vis) { Foreground = NotaUi.Pincel(EstadoCelda.HexFuerte(vis)), FontSize = 11.5 });
            f1.Children.Add(l1);
            sp.Children.Add(f1);
            // línea 2: elemento «última nota»
            var l2 = new TextBlock { TextTrimming = TextTrimming.CharacterEllipsis, TextWrapping = TextWrapping.NoWrap, FontSize = 12, Foreground = c2, Margin = new Thickness(0, 2, 0, 0) };
            l2.Inlines.Add(new System.Windows.Documents.Run(string.IsNullOrEmpty(it.Elemento) ? "—" : it.Elemento));
            if (f.Nota.Length > 0)
                l2.Inlines.Add(new System.Windows.Documents.Run("  «" + f.Nota + "»" + (f.Notas > 1 ? " (+" + (f.Notas - 1) + ")" : "")) { FontStyle = FontStyles.Italic });
            sp.Children.Add(l2);
            dp.Children.Add(sp);
            dp.ToolTip = it.Etiqueta + (string.IsNullOrEmpty(it.Columna) ? "" : " · " + it.Columna) + (string.IsNullOrEmpty(it.Elemento) ? "" : "\n" + it.Elemento)
                       + (f.Nota.Length > 0 ? "\nÚltima nota: " + f.Nota : "");
            return dp;
        }
    }
}
