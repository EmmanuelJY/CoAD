// Ventana principal: partidas a la izquierda, celdas de la partida al centro y editor de la regla (con vista previa) a la derecha.
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Microsoft.Win32;

namespace VinculosMetrado
{
    /// <summary>Fila de la tabla de celdas.</summary>
    public sealed class FilaVista
    {
        public DatoXl Dato { get; set; }
        public string Celda => Dato.Etiqueta;
        public string Grupo => Dato.Grupo;
        public string Elemento => Dato.Elemento;
        public string Columna => Dato.Encabezado;
        public string Und => Dato.Unidad;
        public string Excel => Dato.Valor.ToString("0.###", CultureInfo.CurrentCulture);
        public string Medido { get; set; } = "";
        public string Dif { get; set; } = "";
        public string Estado { get; set; } = "";
        public Brush Fondo { get; set; } = Brushes.Transparent;
        public string Regla { get; set; } = "";
        public string Objetos { get; set; } = "";
        public string Autor { get; set; } = "";
        public bool Marcada { get; set; }   // celda de un objeto seleccionado en AutoCAD
    }

    public sealed class PartidaVista
    {
        public PartidaXl P { get; set; }
        public string Codigo => P.Codigo;
        public string Nombre => P.Nombre;
        public string Und => P.Unidad;
        public string Avance { get; set; } = "";
        public Brush Marca { get; set; } = Brushes.Transparent;
    }

    public sealed class Ventana : Window
    {
        readonly Preferencias pref;
        readonly Sesion s = new Sesion();
        ServidorMcp mcp;

        // controles
        readonly ComboBox cbHoja = new ComboBox { MinWidth = 140, Margin = new Thickness(4, 0, 8, 0) };
        readonly ComboBox cbCad = new ComboBox { MinWidth = 200, MaxWidth = 230, Margin = new Thickness(4, 0, 4, 0) };
        readonly TextBlock tbExcel = new TextBlock { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(8, 0, 8, 0), Opacity = 0.75 };
        readonly TextBox txFiltro = new TextBox { Margin = new Thickness(0, 0, 0, 4), ToolTip = "Filtrar partidas: código o nombre (* ? , !)" };
        readonly ListView lvPartidas = new ListView();
        readonly DataGrid dg = new DataGrid();
        readonly TextBox txCeldaLibre = new TextBox { Width = 90, ToolTip = "Cualquier celda de la hoja: F45, F31.2" };
        readonly TextBlock tbEstado = new TextBlock { Margin = new Thickness(6, 2, 6, 2) };
        readonly TextBlock tbMcp = new TextBlock { Margin = new Thickness(6, 2, 6, 2), Opacity = 0.7 };
        readonly ObservableCollection<FilaVista> filas = new ObservableCollection<FilaVista>();
        readonly ObservableCollection<PartidaVista> partidas = new ObservableCollection<PartidaVista>();

        // editor
        readonly TextBlock edTitulo = new TextBlock { FontWeight = FontWeights.SemiBold, TextWrapping = TextWrapping.Wrap };
        readonly TextBlock edSub = new TextBlock { TextWrapping = TextWrapping.Wrap, Opacity = 0.75, Margin = new Thickness(0, 0, 0, 6) };
        readonly TextBox edCapas = new TextBox();
        readonly WrapPanel edTipos = new WrapPanel();
        readonly TextBox edBloques = new TextBox();
        readonly TextBox edEspacio = new TextBox();
        readonly TextBlock edZona = new TextBlock { Opacity = 0.8, VerticalAlignment = VerticalAlignment.Center };
        readonly TextBox edTexto = new TextBox();
        readonly TextBox edRadio = new TextBox { Width = 60 };
        readonly CheckBox edVisibles = new CheckBox { Content = "Solo visibles (capa encendida)", IsChecked = true };
        readonly TextBlock edHandles = new TextBlock { Opacity = 0.8, VerticalAlignment = VerticalAlignment.Center };
        readonly ComboBox edMedida = new ComboBox();
        readonly ComboBox edAgreg = new ComboBox();
        readonly TextBox edProp = new TextBox();
        readonly TextBox edFactor = new TextBox { Width = 60 };
        readonly TextBox edDec = new TextBox { Width = 40 };
        readonly TextBox edMotivo = new TextBox { TextWrapping = TextWrapping.Wrap, MinHeight = 36, AcceptsReturn = true };
        readonly TextBlock edPrevia = new TextBlock { TextWrapping = TextWrapping.Wrap, FontSize = 13, Margin = new Thickness(0, 6, 0, 6) };
        readonly StackPanel panelEditor = new StackPanel { Margin = new Thickness(8) };
        List<double[]> zona;
        string zonaNombre = "";
        List<string> handles = new List<string>();
        DatoXl actual;
        bool cargandoEditor;
        readonly DispatcherTimer previa = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(700) };
        HashSet<string> marcadas = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        VistaPartida vista;
        readonly TabControl tabs = new TabControl();
        // objetos a considerar y propiedades
        readonly ListBox edObjetos = new ListBox { MaxHeight = 170, MinHeight = 60 };
        readonly ListView edPropiedades = new ListView { MaxHeight = 190, MinHeight = 60 };
        readonly TextBox edFiltro = new TextBox();
        readonly TextBlock edObjInfo = new TextBlock { Opacity = 0.7, TextWrapping = TextWrapping.Wrap, FontSize = 11 };
        bool sincronizando;
        Button btnTema;
        readonly System.Windows.Shapes.Ellipse puntoCad = new System.Windows.Shapes.Ellipse { Width = 8, Height = 8, Margin = new Thickness(0, 0, 8, 0), VerticalAlignment = VerticalAlignment.Center, ToolTip = "Sin conexión con AutoCAD" };

        public Ventana(Preferencias pref, int puertoCad, string excel)
        {
            this.pref = pref;
            Title = "MLINK (VinculosMetrado) " + App.Version;
            Width = 1400; Height = 820;
            if (pref.Ventana?.Length == 4) { Left = pref.Ventana[0]; Top = pref.Ventana[1]; Width = pref.Ventana[2]; Height = pref.Ventana[3]; WindowStartupLocation = WindowStartupLocation.Manual; }
            else WindowStartupLocation = WindowStartupLocation.CenterScreen;
            FontSize = pref.Fuente;
            Tema.Preparar(this);
            Content = Construir();
            AplicarTema();
            s.Cambio += () => Dispatcher.BeginInvoke(new Action(Refrescar));
            previa.Tick += async (a, b) => { previa.Stop(); await Previa(); };
            Loaded += async (a, b) =>
            {
                IniciarMcp();
                var ruta = excel ?? (File.Exists(pref.UltimoExcel) ? pref.UltimoExcel : null);
                if (ruta != null) Abrir(ruta);          // primero el Excel: buscar AutoCAD puede tardar unos segundos
                await BuscarCad(puertoCad);
            };
            Closing += (a, b) =>
            {
                pref.Ventana = new[] { Left, Top, Width, Height };
                if (vista != null) pref.Zoom = vista.Zoom;
                pref.Guardar();
                try { if (s.Cad.Conectado) s.Cad.Resaltar(new Dictionary<string, short>()).Wait(2000); } catch { }
                mcp?.Detener();
            };
        }

        // ============================================================ construcción

        UIElement Construir()
        {
            var raiz = new DockPanel();

            // ---- barra superior
            var cab = new Border { Padding = new Thickness(12, 8, 12, 8), BorderThickness = new Thickness(0, 0, 0, 1) };
            cab.SetResourceReference(Border.BackgroundProperty, "Superficie");
            cab.SetResourceReference(Border.BorderBrushProperty, "Borde");
            var cabD = new DockPanel();
            cab.Child = cabD;
            var derecha = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            derecha.Children.Add(tbExcel);
            btnTema = BotonIcono(Tema.Oscuro ? "\uE706" : "\uE708", null, (a, b) => CambiarTema(), "Modo claro / nocturno", "Plano");
            derecha.Children.Add(btnTema);
            derecha.Children.Add(BotonIcono("\uE713", null, (a, b) => MostrarPreferencias(), "Preferencias", "Plano"));
            DockPanel.SetDock(derecha, Dock.Right);
            cabD.Children.Add(derecha);
            var barra = new WrapPanel { VerticalAlignment = VerticalAlignment.Center };
            cabD.Children.Add(barra);
            barra.Children.Add(Logo());
            barra.Children.Add(BotonIcono("\uE8E5", "Abrir", (a, b) => AbrirDialogo(), "Abrir el Excel de metrados"));
            barra.Children.Add(Etiqueta("Hoja"));
            barra.Children.Add(cbHoja);
            cbHoja.SelectionChanged += (a, b) => { if (cbHoja.SelectedItem is string h && h != s.Hoja && s.Libro != null) Probar(() => s.CambiarHoja(h)); };
            barra.Children.Add(Etiqueta("Dibujo"));
            barra.Children.Add(cbCad);
            cbCad.SelectionChanged += async (a, b) => { if (cbCad.SelectedItem is ComboBoxItem it && it.Tag is int p && p != s.Cad.Puerto) await Conectar(p); };
            barra.Children.Add(BotonIcono("\uE72C", null, async (a, b) => await BuscarCad(0), "Buscar AutoCAD / Civil 3D con el conector", "Plano"));
            barra.Children.Add(SeparadorV());
            barra.Children.Add(BotonIcono("\uE945", "Proponer", async (a, b) => await Accion(async () => { var n = await s.Proponer(DatosVisibles()); Estado(n + " regla(s) propuestas por criterio en la partida."); }), "El motor propone reglas por criterio para las celdas sin regla", "Primario"));
            barra.Children.Add(BotonIcono("\uED5E", "Medir", async (a, b) => await Accion(async () => { var n = await s.Evaluar(DatosVisibles()); Estado(n + " celda(s) medidas en el dibujo."); }), "Evalúa las reglas de la partida en el dibujo"));
            barra.Children.Add(BotonIcono("\uE8EF", "Medir todo", async (a, b) => await Accion(async () => { var n = await s.Evaluar(s.Partidas.SelectMany(s.DatosDe)); Estado(n + " celda(s) medidas."); }), "Evalúa todas las reglas del Excel"));
            barra.Children.Add(BotonIcono("\uE8B3", "Objeto → celdas", async (a, b) => await Accion(CeldasDeSeleccion), "Objeto → celda: qué celdas usan los objetos seleccionados en AutoCAD"));
            barra.Children.Add(SeparadorV());
            barra.Children.Add(BotonIcono("\uE74E", "Escribir", async (a, b) => await Accion(EscribirExcel), "Escribe los valores medidos de reglas confirmadas (con respaldo)"));
            barra.Children.Add(BotonIcono("\uE9F9", null, (a, b) => Probar(GuardarInforme), "Informe CSV de vínculos", "Plano"));
            DockPanel.SetDock(cab, Dock.Top);
            raiz.Children.Add(cab);

            // ---- barra de estado
            var pieB = new Border { Padding = new Thickness(12, 4, 12, 4), BorderThickness = new Thickness(0, 1, 0, 0) };
            pieB.SetResourceReference(Border.BackgroundProperty, "Superficie");
            pieB.SetResourceReference(Border.BorderBrushProperty, "Borde");
            var pie = new DockPanel();
            pieB.Child = pie;
            DockPanel.SetDock(tbMcp, Dock.Right);
            pie.Children.Add(tbMcp);
            DockPanel.SetDock(puntoCad, Dock.Left);
            pie.Children.Add(puntoCad);
            pie.Children.Add(tbEstado);
            tbMcp.SetResourceReference(TextBlock.ForegroundProperty, "Texto2");
            tbEstado.SetResourceReference(TextBlock.ForegroundProperty, "Texto2");
            puntoCad.SetResourceReference(System.Windows.Shapes.Shape.FillProperty, "Apagado");
            DockPanel.SetDock(pieB, Dock.Bottom);
            raiz.Children.Add(pieB);

            // ---- cuerpo de tres columnas
            var g = new Grid { Margin = new Thickness(8, 8, 8, 4) };
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(300) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(380) });

            // partidas
            var izq = new DockPanel();
            var cabP = Encabezado("Partidas");
            DockPanel.SetDock(cabP, Dock.Top);
            izq.Children.Add(cabP);
            var filtro = ConMarcaDeAgua(txFiltro, "Buscar partida (código o nombre)");
            DockPanel.SetDock(filtro, Dock.Top);
            izq.Children.Add(filtro);
            txFiltro.TextChanged += (a, b) => LlenarPartidas();
            var gvP = new GridView();
            gvP.Columns.Add(new GridViewColumn { Header = "Partida", DisplayMemberBinding = new Binding("Codigo"), Width = 80 });
            gvP.Columns.Add(new GridViewColumn { Header = "Und", DisplayMemberBinding = new Binding("Und"), Width = 40 });
            gvP.Columns.Add(new GridViewColumn { Header = "Avance", DisplayMemberBinding = new Binding("Avance"), Width = 70 });
            gvP.Columns.Add(new GridViewColumn { Header = "Nombre", DisplayMemberBinding = new Binding("Nombre"), Width = 300 });
            lvPartidas.View = gvP;
            lvPartidas.ItemsSource = partidas;
            lvPartidas.SelectionChanged += (a, b) => { LlenarFilas(); _ = ResaltarPartida(); };
            izq.Children.Add(lvPartidas);
            var tarjetaIzq = Tarjeta(izq);
            Grid.SetColumn(tarjetaIzq, 0);
            g.Children.Add(tarjetaIzq);
            g.Children.Add(Divisor(1));

            // celdas
            var centro = new DockPanel();
            var barraCeldas = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 4) };
            barraCeldas.Children.Add(Etiqueta("Otra celda"));
            barraCeldas.Children.Add(txCeldaLibre);
            barraCeldas.Children.Add(Boton("Vincular", (a, b) => Probar(CeldaLibre), "Cualquier celda de la hoja, aunque no esté en una columna de medida"));
            barraCeldas.Children.Add(new TextBlock { Text = "   Doble clic en una celda: ir a los objetos en AutoCAD", Opacity = 0.6, VerticalAlignment = VerticalAlignment.Center });
            txCeldaLibre.KeyDown += (a, b) => { if (b.Key == Key.Enter) Probar(CeldaLibre); };
            DockPanel.SetDock(barraCeldas, Dock.Top);
            centro.Children.Add(barraCeldas);
            ConfigurarTabla();
            vista = new VistaPartida(s, Pincel) { Zoom = pref.Zoom };
            vista.Elegido += d => { SincronizarLista(d); CargarEditor(d); if (pref.IrAlSeleccionar) _ = Accion(() => IrA(d, traer: false)); };
            vista.Abrir += d => { CargarEditor(d); _ = Accion(() => IrA(d)); };
            tabs.Items.Add(new TabItem { Header = "Partida (formato original)", Content = vista });
            tabs.Items.Add(new TabItem { Header = "Lista de datos", Content = dg });
            centro.Children.Add(tabs);
            var tarjetaCentro = Tarjeta(centro);
            Grid.SetColumn(tarjetaCentro, 2);
            g.Children.Add(tarjetaCentro);
            g.Children.Add(Divisor(3));

            // editor de regla
            var sv = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Content = panelEditor };
            ConstruirEditor();
            var tarjetaDer = Tarjeta(sv, new Thickness(4, 8, 2, 8));
            Grid.SetColumn(tarjetaDer, 4);
            g.Children.Add(tarjetaDer);

            raiz.Children.Add(g);
            return raiz;
        }

        static GridSplitter Divisor(int col)
        {
            var sp = new GridSplitter { Width = 8, HorizontalAlignment = HorizontalAlignment.Stretch, Background = Brushes.Transparent };
            Grid.SetColumn(sp, col);
            return sp;
        }

        void ConfigurarTabla()
        {
            dg.AutoGenerateColumns = false;
            dg.IsReadOnly = true;
            dg.SelectionMode = DataGridSelectionMode.Extended;
            dg.HeadersVisibility = DataGridHeadersVisibility.Column;
            dg.GridLinesVisibility = DataGridGridLinesVisibility.Horizontal;
            dg.ItemsSource = filas;
            void Col(string h, string p, double w = double.NaN)
            {
                var c = new DataGridTextColumn { Header = h, Binding = new Binding(p) };
                if (!double.IsNaN(w)) c.Width = w;
                dg.Columns.Add(c);
            }
            dg.BorderThickness = new Thickness(0);
            Col("Celda", "Celda", 65);
            var est = new DataGridTemplateColumn { Header = "Estado", Width = 100 };
            var fb = new FrameworkElementFactory(typeof(Border));
            fb.SetBinding(Border.BackgroundProperty, new Binding("Fondo"));
            fb.SetValue(Border.CornerRadiusProperty, new CornerRadius(3));
            var ft = new FrameworkElementFactory(typeof(TextBlock));
            ft.SetBinding(TextBlock.TextProperty, new Binding("Estado"));
            ft.SetValue(TextBlock.MarginProperty, new Thickness(4, 0, 4, 0));
            ft.SetValue(TextBlock.ForegroundProperty, Brushes.Black);
            fb.AppendChild(ft);
            est.CellTemplate = new DataTemplate { VisualTree = fb };
            dg.Columns.Add(est);
            Col("Excel", "Excel", 70); Col("Medido", "Medido", 70); Col("Dif", "Dif", 55); Col("Obj.", "Objetos", 40);
            Col("Grupo", "Grupo", 120); Col("Elemento", "Elemento", 140); Col("Columna", "Columna", 85); Col("Und", "Und", 40);
            Col("Regla", "Regla", 300); Col("Autor", "Autor", 60);
            var estilo = new Style(typeof(DataGridRow));
            var marca = new DataTrigger { Binding = new Binding("Marcada"), Value = true };
            marca.Setters.Add(new Setter(DataGridRow.FontWeightProperty, FontWeights.Bold));
            marca.Setters.Add(new Setter(DataGridRow.BackgroundProperty, new SolidColorBrush(Color.FromArgb(0x50, 0x1E, 0x90, 0xFF))));
            estilo.Triggers.Add(marca);
            dg.RowStyle = estilo;
            dg.SelectionChanged += async (a, b) =>
            {
                if (sincronizando) return;
                if (dg.SelectedItem is FilaVista f) { vista?.Seleccionar(f.Dato); CargarEditor(f.Dato); if (pref.IrAlSeleccionar) await IrA(f.Dato, traer: false); }
            };
            dg.MouseDoubleClick += async (a, b) => { if (dg.SelectedItem is FilaVista f) await Accion(() => IrA(f.Dato)); };
            var menu = new ContextMenu();
            menu.Items.Add(Item("Ir a los objetos", async () => { if (dg.SelectedItem is FilaVista f) await IrA(f.Dato); }));
            menu.Items.Add(Item("Proponer regla (reemplaza propuestas)", async () => { await s.Proponer(Seleccionadas(), true); }));
            menu.Items.Add(Item("Medir", async () => { await s.Evaluar(Seleccionadas()); }));
            menu.Items.Add(Item("Confirmar reglas", async () => { Estado(s.Confirmar(Seleccionadas()) + " regla(s) confirmadas."); await Task.CompletedTask; }));
            menu.Items.Add(Item("Copiar regla a las seleccionadas", async () => { CopiarRegla(); await Task.CompletedTask; }));
            menu.Items.Add(Item("Quitar regla", async () => { foreach (var d in Seleccionadas()) s.QuitarRegla(d); await Task.CompletedTask; }));
            dg.ContextMenu = menu;
        }

        MenuItem Item(string t, Func<Task> f) { var m = new MenuItem { Header = t }; m.Click += async (a, b) => await Accion(f); return m; }

        void ConstruirEditor()
        {
            var p = panelEditor;
            p.Children.Add(edTitulo);
            p.Children.Add(edSub);
            p.Children.Add(Titulo("Qué objetos son la fuente"));
            p.Children.Add(Campo("Capas", edCapas, "Patrones: *-EXC*, 3D-0?-ZAP*, !*TXT*  (coma = o, ! = excepto, = exacto)"));
            // objetos a considerar (clase DXF) con su cantidad en el dibujo, y sus propiedades
            var cabObj = new DockPanel { Margin = new Thickness(0, 4, 0, 1) };
            var btnObj = Boton("↻ del dibujo", async (a, b) => await Accion(async () => { await s.CargarClases(edCapas.Text.Trim()); LlenarObjetos(); }), "Lee del dibujo qué objetos hay (con las capas escritas arriba) y sus propiedades");
            DockPanel.SetDock(btnObj, Dock.Right);
            cabObj.Children.Add(btnObj);
            cabObj.Children.Add(new TextBlock { Text = "Objetos a considerar (vacío = todos)", Opacity = 0.8, VerticalAlignment = VerticalAlignment.Center });
            p.Children.Add(cabObj);
            p.Children.Add(edObjetos);
            p.Children.Add(edObjInfo);
            var gvPr = new GridView();
            gvPr.Columns.Add(new GridViewColumn { Header = "Propiedad", DisplayMemberBinding = new Binding("Nombre"), Width = 120 });
            gvPr.Columns.Add(new GridViewColumn { Header = "Obj.", DisplayMemberBinding = new Binding("Objetos"), Width = 40 });
            gvPr.Columns.Add(new GridViewColumn { Header = "Ejemplos", DisplayMemberBinding = new Binding("Texto"), Width = 170 });
            edPropiedades.View = gvPr;
            edPropiedades.ToolTip = "Doble clic: medir esta propiedad · clic derecho: usarla como filtro";
            edPropiedades.MouseDoubleClick += (a, b) =>
            {
                if (!(edPropiedades.SelectedItem is PropVista pv)) return;
                var med = pv.Nombre.Equals("Longitud", StringComparison.OrdinalIgnoreCase) ? Medida.Longitud : pv.Nombre.Equals("Area", StringComparison.OrdinalIgnoreCase) ? Medida.Area
                        : pv.Nombre.Equals("Volumen", StringComparison.OrdinalIgnoreCase) ? Medida.Volumen : Medida.Propiedad;
                edMedida.SelectedItem = edMedida.Items.OfType<ComboBoxItem>().First(i => (Medida)i.Tag == med);
                if (med == Medida.Propiedad) edProp.Text = pv.Nombre;
                Cambio();
            };
            var mp = new ContextMenu();
            var miF = new MenuItem { Header = "Filtrar por esta propiedad (= primer ejemplo)" };
            miF.Click += (a, b) => { if (edPropiedades.SelectedItem is PropVista pv) AgregarFiltro(pv.Nombre + "=" + (pv.Ejemplos.FirstOrDefault() ?? "*")); };
            var miN = new MenuItem { Header = "Filtrar por esta propiedad (> 0)" };
            miN.Click += (a, b) => { if (edPropiedades.SelectedItem is PropVista pv) AgregarFiltro(pv.Nombre + ">0"); };
            mp.Items.Add(miF); mp.Items.Add(miN);
            edPropiedades.ContextMenu = mp;
            p.Children.Add(new TextBlock { Text = "Propiedades de esos objetos", Opacity = 0.8, Margin = new Thickness(0, 4, 0, 1) });
            p.Children.Add(edPropiedades);
            p.Children.Add(Campo("Filtro por propiedad", edFiltro, "Cláusulas separadas por ';': TIPO=ZAP* ; Medicion>0.5 ; EstiloCota!=*ISO*  (= y != usan patrones; > < >= <= números)"));
            edFiltro.TextChanged += (a, b) => Cambio();
            var exp = new Expander { Header = "Tipos genéricos", Content = edTipos, Margin = new Thickness(0, 4, 0, 0), ToolTip = "Agrupaciones del motor (línea, polilínea, cota…). Se combinan con los objetos de arriba." };
            foreach (var t in Tipos_.Todos.Append(Tipos_.Directriz).Append(Tipos_.Otro)) { var c = new CheckBox { Content = Tipos_.Nombre(t), Tag = t, Margin = new Thickness(0, 0, 8, 2) }; c.Click += (a, b) => Cambio(); edTipos.Children.Add(c); }
            p.Children.Add(exp);
            LlenarObjetos();
            p.Children.Add(Campo("Bloques", edBloques, "Nombre de bloque (también dinámicos), con patrones"));
            p.Children.Add(Campo("Espacio", edEspacio, "Model, nombre de layout o patrón. Vacío = todos"));
            var zf = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 2, 0, 2) };
            zf.Children.Add(Boton("Zona en AutoCAD…", async (a, b) => await Accion(ElegirZona), "Designa una polilínea cerrada o marca los vértices"));
            zf.Children.Add(Boton("×", (a, b) => { zona = null; zonaNombre = ""; MostrarZona(); Cambio(); }, "Quitar zona"));
            zf.Children.Add(edZona);
            p.Children.Add(zf);
            var tc = new StackPanel { Orientation = Orientation.Horizontal };
            tc.Children.Add(Campo("Texto cercano", edTexto, "Solo objetos con un texto que cumpla el patrón cerca (p. ej. ESTRIBO*)", 220));
            tc.Children.Add(Campo("Radio", edRadio, "Radio de búsqueda del texto (m). Vacío = el de la configuración", 60));
            p.Children.Add(tc);
            p.Children.Add(edVisibles);
            edVisibles.Click += (a, b) => Cambio();
            var hf = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 4, 0, 2) };
            hf.Children.Add(Boton("Designar…", async (a, b) => await Accion(async () => { handles = (await s.Cad.Designar("Designa los objetos fuente de " + actual?.Etiqueta)).Union(handles).Distinct().ToList(); MostrarHandles(); Cambio(); }), "Objetos elegidos a mano, además del criterio"));
            hf.Children.Add(Boton("+ selección", async (a, b) => await Accion(async () => { handles = handles.Union(await s.Cad.Seleccion()).Distinct().ToList(); MostrarHandles(); Cambio(); })));
            hf.Children.Add(Boton("×", (a, b) => { handles.Clear(); MostrarHandles(); Cambio(); }, "Quitar los objetos a mano"));
            hf.Children.Add(edHandles);
            p.Children.Add(hf);

            p.Children.Add(Titulo("Cómo se mide"));
            foreach (Medida m in Enum.GetValues(typeof(Medida))) edMedida.Items.Add(new ComboBoxItem { Content = Nombres.De(m), Tag = m });
            foreach (Agregacion m in Enum.GetValues(typeof(Agregacion))) edAgreg.Items.Add(new ComboBoxItem { Content = Nombres.De(m), Tag = m });
            var mf = new StackPanel { Orientation = Orientation.Horizontal };
            mf.Children.Add(Campo("Medida", edMedida, null, 120));
            mf.Children.Add(Campo("Combinar", edAgreg, null, 110));
            mf.Children.Add(Campo("× Factor", edFactor, "Multiplicador final (N° de veces, 2 caras…)", 60));
            mf.Children.Add(Campo("Dec.", edDec, "Redondeo (vacío = sin redondeo)", 40));
            p.Children.Add(mf);
            p.Children.Add(Campo("Propiedad / atributo", edProp, "Para la medida Propiedad: etiqueta del atributo o propiedad dinámica"));
            p.Children.Add(Campo("Motivo / nota", edMotivo, "Por qué estos objetos son la fuente"));
            edMedida.SelectionChanged += (a, b) => Cambio();
            edAgreg.SelectionChanged += (a, b) => Cambio();
            foreach (var t in new[] { edCapas, edBloques, edEspacio, edTexto, edRadio, edProp, edFactor, edDec }) t.TextChanged += (a, b) => Cambio();

            p.Children.Add(Titulo("Vista previa"));
            p.Children.Add(edPrevia);
            var bf = new WrapPanel();
            bf.Children.Add(Boton("Probar", async (a, b) => await Accion(Previa)));
            bf.Children.Add(Boton("Ir a objetos", async (a, b) => await Accion(async () => { if (actual != null) await IrA(actual, true); })));
            bf.Children.Add(Boton("Guardar propuesta", (a, b) => Probar(() => GuardarRegla(EstadoRegla.Propuesta))));
            bf.Children.Add(Boton("Confirmar", (a, b) => Probar(() => GuardarRegla(EstadoRegla.Confirmada)), "Guarda la regla como confirmada (solo estas se escriben en el Excel)"));
            bf.Children.Add(Boton("Proponer", async (a, b) => await Accion(async () => { if (actual != null) { await s.Proponer(new[] { actual }, true); CargarEditor(actual); } })));
            bf.Children.Add(Boton("Quitar", (a, b) => Probar(() => { if (actual != null) { s.QuitarRegla(actual); CargarEditor(actual); } })));
            p.Children.Add(bf);
            panelEditor.IsEnabled = false;
        }

        // ============================================================ ayudas de UI

        Button Boton(string t, RoutedEventHandler h, string tip = null)
        {
            var b = new Button { Content = t, Margin = new Thickness(2), Padding = new Thickness(8, 3, 8, 3), ToolTip = tip };
            b.Click += h;
            return b;
        }

        static TextBlock Etiqueta(string t) => new TextBlock { Text = t, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(8, 0, 4, 0), Opacity = 0.75 };

        static TextBlock Titulo(string t)
        {
            var tb = new TextBlock { Text = t.ToUpperInvariant(), FontWeight = FontWeights.SemiBold, FontSize = 11, Margin = new Thickness(0, 14, 0, 4) };
            tb.SetResourceReference(TextBlock.ForegroundProperty, "Acento");
            return tb;
        }

        static TextBlock Encabezado(string t)
        {
            var tb = new TextBlock { Text = t, FontWeight = FontWeights.SemiBold, FontSize = 14, Margin = new Thickness(2, 0, 0, 8) };
            return tb;
        }

        /// <summary>Panel con fondo, borde redondeado y margen: la base del diseño.</summary>
        static Border Tarjeta(UIElement contenido, Thickness? relleno = null)
        {
            var b = new Border { Child = contenido, CornerRadius = new CornerRadius(10), BorderThickness = new Thickness(1), Padding = relleno ?? new Thickness(10) };
            b.SetResourceReference(Border.BackgroundProperty, "Superficie");
            b.SetResourceReference(Border.BorderBrushProperty, "Borde");
            return b;
        }

        static UIElement SeparadorV()
        {
            var r = new Border { Width = 1, Height = 22, Margin = new Thickness(8, 0, 8, 0), VerticalAlignment = VerticalAlignment.Center };
            r.SetResourceReference(Border.BackgroundProperty, "Borde");
            return r;
        }

        static UIElement Logo()
        {
            var b = new Border { Width = 30, Height = 30, CornerRadius = new CornerRadius(8), Margin = new Thickness(0, 0, 10, 0), VerticalAlignment = VerticalAlignment.Center };
            b.SetResourceReference(Border.BackgroundProperty, "Acento");
            var t = new TextBlock { Text = "VM", FontWeight = FontWeights.Bold, FontSize = 12, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            t.SetResourceReference(TextBlock.ForegroundProperty, "AcentoTexto");
            b.Child = t;
            b.ToolTip = "Vínculos de metrado · Excel ↔ AutoCAD / Civil 3D";
            return b;
        }

        /// <summary>Botón con icono de Segoe Fluent Icons y texto opcional.</summary>
        Button BotonIcono(string icono, string texto, RoutedEventHandler h, string tip, string estilo = null)
        {
            var sp = new StackPanel { Orientation = Orientation.Horizontal };
            sp.Children.Add(new TextBlock { Text = icono, FontFamily = new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets"), FontSize = 14, VerticalAlignment = VerticalAlignment.Center });
            if (texto != null) sp.Children.Add(new TextBlock { Text = texto, Margin = new Thickness(7, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center });
            var b = new Button { Content = sp, ToolTip = tip, Padding = texto == null ? new Thickness(7, 4, 7, 4) : new Thickness(10, 4, 12, 4) };
            if (estilo != null) b.SetResourceReference(StyleProperty, estilo);
            b.Click += h;
            return b;
        }

        /// <summary>Texto de ayuda dentro de un campo vacío.</summary>
        static UIElement ConMarcaDeAgua(TextBox tx, string marca)
        {
            var g = new Grid { Margin = new Thickness(0, 0, 0, 6) };
            g.Children.Add(tx);
            var m = new StackPanel { Orientation = Orientation.Horizontal, IsHitTestVisible = false, Margin = new Thickness(9, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
            m.Children.Add(new TextBlock { Text = "\uE721", FontFamily = new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets"), FontSize = 12, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 7, 0) });
            m.Children.Add(new TextBlock { Text = marca, VerticalAlignment = VerticalAlignment.Center });
            m.SetResourceReference(System.Windows.Documents.TextElement.ForegroundProperty, "Texto2");
            g.Children.Add(m);
            tx.Margin = new Thickness(0);
            tx.Padding = new Thickness(28, 5, 6, 5);
            tx.TextChanged += (a, b) => m.Visibility = tx.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
            return g;
        }

        void CambiarTema()
        {
            pref.Tema = Tema.Oscuro ? "Claro" : "Oscuro";
            pref.Guardar();
            AplicarTema();
        }

        static FrameworkElement Campo(string t, Control c, string tip, double ancho = double.NaN)
        {
            var sp = new StackPanel { Margin = new Thickness(0, 0, 6, 2) };
            sp.Children.Add(new TextBlock { Text = t, Opacity = 0.8, Margin = new Thickness(0, 2, 0, 1) });
            if (!double.IsNaN(ancho)) c.Width = ancho;
            c.ToolTip = tip;
            sp.Children.Add(c);
            return sp;
        }

        void Estado(string t) => tbEstado.Text = t;

        void Probar(Action a)
        {
            try { a(); }
            catch (Exception ex) { App.Log(ex.ToString()); Estado("⚠ " + ex.Message); }
        }

        async Task Accion(Func<Task> f)
        {
            Cursor = Cursors.Wait;
            try { await f(); }
            catch (Exception ex) { App.Log(ex.ToString()); Estado("⚠ " + ex.Message); }
            finally { Cursor = null; }
        }

        void AplicarTema()
        {
            Tema.Aplicar(pref.Tema);
            FontSize = pref.Fuente;
            if (btnTema != null) ((TextBlock)((StackPanel)btnTema.Content).Children[0]).Text = Tema.Oscuro ? "\uE706" : "\uE708";
        }

        static Brush Pincel(EstadoDato e)
        {
            var hex = Comparar.Hex(e);
            try { return (Brush)new BrushConverter().ConvertFromString(hex); } catch { return Brushes.Transparent; }
        }

        // ============================================================ conexión

        async Task BuscarCad(int preferido)
        {
            var lista = await ClienteCad.Buscar();
            cbCad.Items.Clear();
            foreach (var (p, prod, dib) in lista)
                cbCad.Items.Add(new ComboBoxItem { Content = prod.Trim() + " · " + Path.GetFileName(dib), Tag = p, ToolTip = dib });
            if (lista.Count == 0) { cbCad.Items.Add(new ComboBoxItem { Content = "Sin AutoCAD (escribe VMT en AutoCAD)", IsEnabled = false }); Estado("No se encontró AutoCAD / Civil 3D con el conector. Ábrelo y escribe VMTCONECTOR."); return; }
            var idx = lista.FindIndex(x => x.puerto == preferido);
            cbCad.SelectedIndex = idx >= 0 ? idx : 0;
        }

        async Task Conectar(int puerto)
        {
            if (await s.Cad.Conectar(puerto))
            {
                s.OlvidarContexto();
                s.Resultados.Clear();
                if (Math.Abs(s.Cfg.Factor - 1) < 1e-12 && Math.Abs(s.Cad.FactorSugerido - 1) > 1e-12 && s.Proyecto.Celdas.Count == 0)
                    s.Cfg.Factor = s.Cad.FactorSugerido;
                Estado("Conectado a " + s.Cad.Producto + " · " + s.Cad.Dibujo);
                puntoCad.SetResourceReference(System.Windows.Shapes.Shape.FillProperty, "Ok");
                puntoCad.ToolTip = "Conectado a " + s.Cad.Producto;
                try { await s.CargarClases(null); LlenarObjetos(); } catch { }
                Refrescar();
            }
            else { Estado("No se pudo conectar con el puerto " + puerto + "."); puntoCad.SetResourceReference(System.Windows.Shapes.Shape.FillProperty, "Apagado"); }
        }

        void IniciarMcp()
        {
            try
            {
                mcp = new ServidorMcp(Herramientas.Crear(s, async d => { await Dispatcher.InvokeAsync(() => Mostrar(d)); }, DesdeCad),
                    async f => await await Dispatcher.InvokeAsync(f), App.Log);
                mcp.Iniciar(pref.PuertoMcp);
                tbMcp.Text = "MCP (Claude, Codex, Gemini, Cursor…): " + mcp.Url;
                tbMcp.ToolTip = "claude mcp add --transport http vinculos-metrado " + mcp.Url;
            }
            catch (Exception ex) { tbMcp.Text = "MCP no disponible (puerto " + pref.PuertoMcp + "): " + ex.Message; }
        }

        // ============================================================ Excel

        void AbrirDialogo()
        {
            var d = new OpenFileDialog { Filter = "Excel de metrados (*.xlsx;*.xlsm)|*.xlsx;*.xlsm", Title = "Abrir Excel de metrados" };
            if (d.ShowDialog(this) == true) Abrir(d.FileName);
        }

        void Abrir(string ruta)
        {
            Probar(() =>
            {
                s.AbrirExcel(ruta);
                pref.UltimoExcel = ruta; pref.Guardar();
                tbExcel.Text = Path.GetFileName(ruta);
                tbExcel.ToolTip = ruta;
                cbHoja.ItemsSource = s.Libro.NombresHojas.ToList();
                cbHoja.SelectedItem = s.Hoja;
                Estado(s.Partidas.Count + " partidas en " + s.Hoja + (s.Avisos.Count > 0 ? " · " + string.Join(" ", s.Avisos) : ""));
            });
        }

        // ============================================================ listas

        void Refrescar()
        {
            if (s.Libro == null) return;
            if (cbHoja.SelectedItem as string != s.Hoja) cbHoja.SelectedItem = s.Hoja;
            LlenarPartidas();
            LlenarFilas();
            if (actual != null && !previa.IsEnabled) CargarEditor(s.DatoPorClave(actual.Clave, false) ?? actual, false);
        }

        void LlenarPartidas()
        {
            var sel = (lvPartidas.SelectedItem as PartidaVista)?.P;
            var filtro = Patron.Compilar(txFiltro.Text.Trim().Length == 0 ? null : (txFiltro.Text.Contains("*") || txFiltro.Text.Contains("?") ? txFiltro.Text : "*" + txFiltro.Text + "*"));
            partidas.Clear();
            foreach (var p in s.Partidas)
            {
                if (filtro != null && !filtro(p.Codigo) && !filtro(p.Nombre)) continue;
                var ds = s.DatosDe(p).ToList();
                int conR = ds.Count(d => s.Celda(d) != null);
                var est = ds.Select(s.Estado).ToList();
                var pv = new PartidaVista { P = p, Avance = conR + "/" + ds.Count };
                if (est.Contains(EstadoDato.Difiere) || est.Contains(EstadoDato.SinObjetos)) pv.Marca = Pincel(EstadoDato.Difiere);
                else if (ds.Count > 0 && est.All(e => e == EstadoDato.Ok)) pv.Marca = Pincel(EstadoDato.Ok);
                partidas.Add(pv);
            }
            var nueva = partidas.FirstOrDefault(x => x.P == sel) ?? partidas.FirstOrDefault(x => sel != null && x.Codigo == sel.Codigo);
            if (nueva != null) lvPartidas.SelectedItem = nueva;
            else if (lvPartidas.SelectedItem == null && partidas.Count > 0) lvPartidas.SelectedIndex = 0;
        }

        PartidaXl PartidaActual => (lvPartidas.SelectedItem as PartidaVista)?.P;

        IEnumerable<DatoXl> DatosVisibles() => PartidaActual == null ? Enumerable.Empty<DatoXl>() : s.DatosDe(PartidaActual).ToList();

        List<DatoXl> Seleccionadas() => dg.SelectedItems.OfType<FilaVista>().Select(f => f.Dato).ToList();

        void LlenarFilas()
        {
            var selClave = (dg.SelectedItem as FilaVista)?.Dato.Clave;
            filas.Clear();
            foreach (var d in DatosVisibles())
            {
                var c = s.Celda(d);
                s.Resultados.TryGetValue(d.Clave, out var r);
                var e = s.Estado(d);
                var f = new FilaVista
                {
                    Dato = d, Estado = Comparar.Texto(e).Substring(2), Fondo = Pincel(e),
                    Regla = c == null ? "" : (c.Regla.Estado == EstadoRegla.Confirmada ? "✔ " : "· ") + c.Regla.Resumen(),
                    Autor = c?.Regla.Autor ?? "", Marcada = marcadas.Contains(d.Clave),
                };
                if (r != null)
                {
                    f.Objetos = r.Objetos.ToString();
                    f.Medido = r.Valor?.ToString("0.###", CultureInfo.CurrentCulture) ?? "—";
                    if (r.Valor != null) f.Dif = (r.Valor.Value - d.Valor).ToString("+0.###;-0.###;0", CultureInfo.CurrentCulture);
                }
                filas.Add(f);
            }
            sincronizando = true;
            try { if (selClave != null) dg.SelectedItem = filas.FirstOrDefault(x => x.Dato.Clave == selClave); }
            finally { sincronizando = false; }
            vista?.Mostrar(PartidaActual, actual?.Clave ?? selClave, marcadas);
        }

        /// <summary>Selecciona en la lista el dato elegido en la vista, sin volver a cargar el editor.</summary>
        void SincronizarLista(DatoXl d)
        {
            sincronizando = true;
            try { var f = filas.FirstOrDefault(x => x.Dato.Clave == d.Clave); dg.SelectedItem = f; if (f != null) dg.ScrollIntoView(f); }
            finally { sincronizando = false; }
        }

        void Mostrar(DatoXl d)
        {
            if (d == null) return;
            if (d.Partida != null && PartidaActual != d.Partida)
            {
                txFiltro.Text = "";
                lvPartidas.SelectedItem = partidas.FirstOrDefault(p => p.P == d.Partida);
            }
            SincronizarLista(d);
            vista?.Seleccionar(d);
            CargarEditor(d);
        }

        void CeldaLibre()
        {
            var d = s.DatoPorClave(txCeldaLibre.Text) ?? throw new ArgumentException("Celda no válida en la hoja " + s.Hoja + ": " + txCeldaLibre.Text);
            Mostrar(d);
            Estado(d.Etiqueta + " · " + (d.Partida?.Codigo ?? "sin partida") + " · valor " + d.Valor.ToString("0.###"));
        }

        // ============================================================ editor

        void CargarEditor(DatoXl d, bool limpiarPrevia = true)
        {
            actual = d;
            panelEditor.IsEnabled = d != null;
            if (d == null) return;
            cargandoEditor = true;
            try
            {
                var c = s.Celda(d);
                var r = c?.Regla ?? new Regla { Medida = d.MedidaSugerida, Sub = d.Sub };
                edTitulo.Text = d.Etiqueta + " · " + (d.Partida?.Codigo ?? "") + " " + d.Descripcion;
                edSub.Text = (d.Encabezado.Length > 0 ? d.Encabezado + " " : "") + "(" + d.Unidad + ") · Excel " + d.Valor.ToString("0.###") +
                             (string.IsNullOrEmpty(d.Formula) ? "" : " · =" + d.Formula) +
                             (c == null ? " · sin regla" : " · regla " + (r.Estado == EstadoRegla.Confirmada ? "confirmada" : "propuesta") + " (" + r.Autor + ")");
                edCapas.Text = r.Capas;
                foreach (CheckBox cb in edTipos.Children) cb.IsChecked = r.Tipos.Contains((string)cb.Tag);
                edBloques.Text = r.Bloques;
                edEspacio.Text = r.Espacio;
                zona = r.Zona; zonaNombre = r.ZonaNombre; MostrarZona();
                edTexto.Text = r.TextoCerca;
                edRadio.Text = r.RadioTexto > 0 ? r.RadioTexto.ToString(CultureInfo.CurrentCulture) : "";
                edVisibles.IsChecked = r.SoloVisibles;
                handles = r.Handles.ToList(); MostrarHandles();
                edMedida.SelectedItem = edMedida.Items.OfType<ComboBoxItem>().First(i => (Medida)i.Tag == r.Medida);
                edAgreg.SelectedItem = edAgreg.Items.OfType<ComboBoxItem>().First(i => (Agregacion)i.Tag == r.Agregacion);
                edProp.Text = r.Propiedad;
                edFactor.Text = r.Factor.ToString(CultureInfo.CurrentCulture);
                edDec.Text = r.Decimales >= 0 ? r.Decimales.ToString() : "";
                edMotivo.Text = r.Motivo;
                MarcarObjetos(r.Objetos ?? new List<string>());
                edFiltro.Text = r.Filtro ?? "";
                if (limpiarPrevia) MostrarPrevia(s.Resultados.TryGetValue(d.Clave, out var res) ? res : null, d);
            }
            finally { cargandoEditor = false; }
        }

        // ------------------------------------------------ objetos a considerar y propiedades

        public sealed class PropVista
        {
            public string Nombre { get; set; }
            public int Objetos { get; set; }
            public List<string> Ejemplos { get; set; } = new List<string>();
            public string Texto => string.Join(" | ", Ejemplos);
        }

        List<string> ObjetosMarcados() => edObjetos.Items.OfType<CheckBox>().Where(c => c.IsChecked == true).Select(c => (string)c.Tag).ToList();

        CheckBox ItemObjeto(string clase, string nombre, int n)
        {
            var cb = new CheckBox { Content = clase + "  ·  " + nombre + (n >= 0 ? "  (" + n + ")" : ""), Tag = clase, Margin = new Thickness(0, 1, 0, 1) };
            cb.Click += (a, b) => { LlenarPropiedades(); Cambio(); };
            return cb;
        }

        void LlenarObjetos()
        {
            var marcados = ObjetosMarcados();
            edObjetos.Items.Clear();
            if (s.Clases.Count > 0) foreach (var c in s.Clases) edObjetos.Items.Add(ItemObjeto(c.Clase, c.Nombre, c.Objetos));
            else foreach (var c in ClasesCad.Todas) edObjetos.Items.Add(ItemObjeto(c.Dxf, c.Nombre, -1));
            MarcarObjetos(marcados);
            edObjInfo.Text = s.Clases.Count > 0
                ? s.Clases.Sum(c => c.Objetos) + " objetos en " + s.Clases.Count + " clases del dibujo" + (string.IsNullOrWhiteSpace(s.ClasesCapas) ? "" : " (capas " + s.ClasesCapas + ")") + ". Marca los que son fuente de la celda."
                : "Lista de referencia. Conecta AutoCAD y pulsa ↻ para ver lo que hay en el dibujo y sus propiedades.";
        }

        void MarcarObjetos(List<string> clases)
        {
            foreach (var c in clases)
                if (!edObjetos.Items.OfType<CheckBox>().Any(x => string.Equals((string)x.Tag, c, StringComparison.OrdinalIgnoreCase)))
                    edObjetos.Items.Insert(0, ItemObjeto(c, ClasesCad.Nombre(c), -1));
            foreach (CheckBox cb in edObjetos.Items) cb.IsChecked = clases.Contains((string)cb.Tag, StringComparer.OrdinalIgnoreCase);
            LlenarPropiedades();
        }

        void LlenarPropiedades()
        {
            var sel = ObjetosMarcados();
            var props = new List<PropVista>();
            if (s.Clases.Count > 0)
                props = s.Clases.Where(c => sel.Count == 0 || sel.Contains(c.Clase, StringComparer.OrdinalIgnoreCase))
                    .SelectMany(c => c.Propiedades).GroupBy(p => p.Nombre, StringComparer.OrdinalIgnoreCase)
                    .Select(g => new PropVista { Nombre = g.Key, Objetos = g.Sum(x => x.Objetos), Ejemplos = g.SelectMany(x => x.Ejemplos).Distinct().Take(4).ToList() })
                    .OrderByDescending(p => p.Objetos).ThenBy(p => p.Nombre).ToList();
            else
                props = ClasesCad.Todas.Where(c => sel.Count == 0 || sel.Contains(c.Dxf, StringComparer.OrdinalIgnoreCase))
                    .SelectMany(c => c.Propiedades).Distinct().Select(n => new PropVista { Nombre = n }).ToList();
            edPropiedades.ItemsSource = props;
        }

        void AgregarFiltro(string f)
        {
            edFiltro.Text = string.IsNullOrWhiteSpace(edFiltro.Text) ? f : edFiltro.Text.TrimEnd().TrimEnd(';') + "; " + f;
        }

        void MostrarZona() => edZona.Text = zona == null ? "sin zona" : (zonaNombre.Length > 0 ? zonaNombre : zona.Count + " vértices");
        void MostrarHandles() => edHandles.Text = handles.Count == 0 ? "sin objetos a mano" : handles.Count + " objeto(s) a mano";

        void Cambio()
        {
            if (cargandoEditor || actual == null) return;
            if (pref.MedirAlCambiar && s.Cad.Conectado) { previa.Stop(); previa.Start(); }
        }

        static double Num(string t, double def)
        {
            t = (t ?? "").Trim();
            if (t.Length == 0) return def;
            if (double.TryParse(t, NumberStyles.Float, CultureInfo.CurrentCulture, out var v)) return v;
            if (double.TryParse(t.Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out v)) return v;
            throw new FormatException("Número no válido: " + t);
        }

        Regla LeerEditor()
        {
            var previo = s.Celda(actual)?.Regla;
            return new Regla
            {
                Capas = edCapas.Text.Trim(),
                Tipos = edTipos.Children.OfType<CheckBox>().Where(c => c.IsChecked == true).Select(c => (string)c.Tag).ToList(),
                Bloques = edBloques.Text.Trim(),
                Espacio = edEspacio.Text.Trim(),
                Zona = zona, ZonaNombre = zonaNombre ?? "",
                TextoCerca = edTexto.Text.Trim(),
                RadioTexto = Num(edRadio.Text, 0),
                SoloVisibles = edVisibles.IsChecked == true,
                Handles = handles.ToList(),
                Medida = (Medida)((ComboBoxItem)edMedida.SelectedItem).Tag,
                Agregacion = (Agregacion)((ComboBoxItem)edAgreg.SelectedItem).Tag,
                Propiedad = edProp.Text.Trim(),
                Factor = Num(edFactor.Text, 1),
                Decimales = (int)Num(edDec.Text, -1),
                Sub = actual.Sub,
                Motivo = edMotivo.Text.Trim(),
                Objetos = ObjetosMarcados(),
                Filtro = edFiltro.Text.Trim(),
                Autor = previo?.Autor ?? "usuario",
                Estado = previo?.Estado ?? EstadoRegla.Propuesta,
            };
        }

        async Task Previa()
        {
            if (actual == null || !s.Cad.Conectado) return;
            Regla r;
            try { r = LeerEditor(); } catch (Exception ex) { edPrevia.Text = ex.Message; return; }
            edPrevia.Text = "Midiendo…";
            try
            {
                var res = (await s.Cad.Evaluar(new[] { (actual.Clave, r, actual.MedidaSugerida) }, s.Cfg, false)).FirstOrDefault();
                MostrarPrevia(res, actual, r);
                if (pref.ResaltarEnCad && res != null)
                    await s.Cad.Resaltar(res.Handles.ToDictionary(h => h, h => (short)4));
            }
            catch (Exception ex) { edPrevia.Text = "⚠ " + ex.Message; }
        }

        void MostrarPrevia(ResultadoEval res, DatoXl d, Regla r = null)
        {
            if (res == null) { edPrevia.Text = s.Cad.Conectado ? "Pulsa Probar para medir en el dibujo." : "Sin conexión con AutoCAD."; edPrevia.Foreground = Foreground; return; }
            r ??= s.Celda(d)?.Regla;
            var e = Comparar.Estado(d.Valor, res.Valor, r, s.Cfg);
            var sb = new StringBuilder();
            sb.Append("Medido: ").Append(res.Valor?.ToString("0.###") ?? "—").Append(" ").Append(d.Unidad)
              .Append("   ·   Excel: ").Append(d.Valor.ToString("0.###"))
              .Append("\n").Append(res.Objetos).Append(" objeto(s)");
            if (res.Posiciones > 0 && res.Posiciones != res.Objetos) sb.Append(", ").Append(res.Posiciones).Append(" posiciones distintas");
            if (res.Capas.Count > 0) sb.Append("\nCapas: ").Append(string.Join(", ", res.Capas));
            foreach (var a in res.Avisos) sb.Append("\n⚠ ").Append(a);
            sb.Append("\n").Append(Comparar.Texto(e));
            edPrevia.Text = sb.ToString();
        }

        void GuardarRegla(EstadoRegla estado)
        {
            if (actual == null) return;
            var r = LeerEditor();
            r.Autor = "usuario";
            r.Estado = estado;
            s.PonerRegla(actual, r);
            Estado("Regla de " + actual.Etiqueta + " guardada (" + (estado == EstadoRegla.Confirmada ? "confirmada" : "propuesta") + ").");
            _ = Accion(async () => { await s.Evaluar(new[] { actual }); });
        }

        void CopiarRegla()
        {
            if (actual == null) return;
            var r = LeerEditor();
            int n = 0;
            foreach (var d in Seleccionadas().Where(x => x.Clave != actual.Clave))
            {
                var c = r.Copia();
                c.Sub = d.Sub; c.Autor = "usuario"; c.Estado = EstadoRegla.Propuesta; c.Handles = new List<string>();
                s.PonerRegla(d, c);
                n++;
            }
            Estado("Regla copiada a " + n + " celda(s) como propuesta (sin los objetos a mano).");
        }

        async Task ElegirZona()
        {
            var pts = await s.Cad.Zona();
            if (pts.Count < 3) { Estado("Zona cancelada."); return; }
            zona = pts; zonaNombre = "";
            var nombre = Pedir("Nombre de la zona (opcional, p. ej. ESTRIBO IZQUIERDO):", "Zona");
            zonaNombre = nombre ?? "";
            MostrarZona();
            Cambio();
        }

        string Pedir(string msg, string titulo)
        {
            var w = new Window { Title = titulo, Width = 380, SizeToContent = SizeToContent.Height, Owner = this, WindowStartupLocation = WindowStartupLocation.CenterOwner, ResizeMode = ResizeMode.NoResize };
            Tema.Preparar(w);
            var p = new StackPanel { Margin = new Thickness(12) };
            var tx = new TextBox();
            p.Children.Add(new TextBlock { Text = msg, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 4) });
            p.Children.Add(tx);
            var ok = Boton("Aceptar", (a, b) => { w.DialogResult = true; });
            ok.IsDefault = true; ok.HorizontalAlignment = HorizontalAlignment.Right; ok.Margin = new Thickness(0, 8, 0, 0);
            p.Children.Add(ok);
            w.Content = p;
            w.Loaded += (a, b) => tx.Focus();
            return w.ShowDialog() == true ? tx.Text.Trim() : "";
        }

        // ============================================================ CAD

        async Task IrA(DatoXl d, bool usarEditor = false, bool traer = true)
        {
            if (!s.Cad.Conectado) { Estado("Sin conexión con AutoCAD."); return; }
            List<string> hs;
            if (usarEditor)
            {
                var res = (await s.Cad.Evaluar(new[] { (d.Clave, LeerEditor(), d.MedidaSugerida) }, s.Cfg)).FirstOrDefault();
                hs = res?.Handles ?? new List<string>();
            }
            else
            {
                if (s.Celda(d) == null) { Estado(d.Etiqueta + " no tiene regla."); return; }
                if (!s.Resultados.ContainsKey(d.Clave)) await s.Evaluar(new[] { d });
                hs = s.Resultados.TryGetValue(d.Clave, out var r) ? r.Handles : new List<string>();
            }
            if (hs.Count == 0) { Estado(d.Etiqueta + ": la regla no encuentra objetos."); return; }
            var j = await s.Cad.Ir(hs, traer);
            Estado(d.Etiqueta + ": " + hs.Count + " objeto(s) seleccionados en AutoCAD" +
                   (j.TryGetProperty("espacio", out var e) ? " · " + e.GetString() : "") +
                   (j.TryGetProperty("otrosEspacios", out var o) && o.GetInt32() > 0 ? " · " + o.GetInt32() + " en otro espacio" : ""));
        }

        async Task ResaltarPartida()
        {
            if (!pref.ResaltarEnCad || !s.Cad.Conectado || PartidaActual == null) return;
            try
            {
                var mapa = new Dictionary<string, short>(StringComparer.OrdinalIgnoreCase);
                foreach (var d in DatosVisibles())
                    if (s.Resultados.TryGetValue(d.Clave, out var r))
                        foreach (var h in r.Handles) mapa[h] = Comparar.Aci(s.Estado(d));
                await s.Cad.Resaltar(mapa);
            }
            catch { }
        }

        /// <summary>Pedido de la cinta de AutoCAD (VMTCELDAS / VMTAGREGAR). Se responde enseguida y el trabajo se hace después, con AutoCAD libre.</summary>
        void DesdeCad(string accion, List<string> hs)
        {
            Dispatcher.BeginInvoke(new Action(async () =>
            {
                if (WindowState == WindowState.Minimized) WindowState = WindowState.Normal;
                Activate(); Topmost = true; Topmost = false;
                if (accion == "agregar")
                {
                    if (actual == null || !panelEditor.IsEnabled) { Estado("Elige primero una celda en la aplicación; luego agrega sus objetos desde AutoCAD."); return; }
                    handles = handles.Union(hs).Distinct().ToList();
                    MostrarHandles(); Cambio();
                    Estado(hs.Count + " objeto(s) agregados como fuente de " + actual.Etiqueta + ". Guarda o confirma la regla.");
                }
                else await Accion(() => CeldasDe(hs));
            }));
        }

        async Task CeldasDeSeleccion()
        {
            var hs = await s.Cad.Seleccion();
            if (hs.Count == 0) { Estado("Selecciona objetos en AutoCAD y vuelve a pulsar."); return; }
            await CeldasDe(hs);
        }

        async Task CeldasDe(List<string> hs)
        {
            if (s.Resultados.Count < s.Proyecto.Celdas.Count) await s.Evaluar(s.Partidas.SelectMany(s.DatosDe));
            var ds = hs.SelectMany(s.CeldasDeObjeto).Distinct().ToList();
            marcadas = new HashSet<string>(ds.Select(d => d.Clave), StringComparer.OrdinalIgnoreCase);
            tabs.SelectedIndex = 0;
            if (ds.Count == 0) { Estado(hs.Count + " objeto(s) seleccionados: ninguna celda los usa."); LlenarFilas(); return; }
            Mostrar(ds[0]);
            LlenarFilas();
            Estado(hs.Count + " objeto(s) → " + string.Join(", ", ds.Select(d => (d.Partida?.Codigo ?? "") + " " + d.Etiqueta)));
        }

        // ============================================================ Excel: escribir e informe

        async Task EscribirExcel()
        {
            var ds = s.Partidas.SelectMany(s.DatosDe).Where(d => s.Celda(d)?.Regla.Estado == EstadoRegla.Confirmada).ToList();
            if (ds.Count == 0) { Estado("No hay reglas confirmadas. Solo se escriben celdas con regla confirmada."); return; }
            await s.Evaluar(ds);
            var plan = s.PlanEscritura(ds, pref.PintarAzul);
            if (plan.Count == 0) { Estado("Los valores confirmados ya coinciden con el Excel: nada que escribir."); return; }
            var sb = new StringBuilder("Se escribirán " + plan.Count + " celda(s) en " + Path.GetFileName(s.RutaExcel) + " (antes se hace un respaldo en _RESPALDO_):\n\n");
            foreach (var p in plan.Take(25)) sb.Append(p.Dato.Etiqueta).Append("  ").Append(p.Dato.Valor.ToString("0.###")).Append(" → ").Append(p.Nuevo.ToString("0.###")).Append("   ").Append(p.Dato.Partida?.Codigo).Append(" ").Append(p.Dato.Descripcion).Append('\n');
            if (plan.Count > 25) sb.Append("… y ").Append(plan.Count - 25).Append(" más\n");
            sb.Append("\n¿Escribir?");
            if (MessageBox.Show(this, sb.ToString(), "Escribir en el Excel", MessageBoxButton.OKCancel, MessageBoxImage.Question) != MessageBoxResult.OK) return;
            var msg = await Task.Run(() => s.Escribir(plan));
            Estado(msg);
        }

        void GuardarInforme()
        {
            if (s.Libro == null) return;
            var d = new SaveFileDialog { Filter = "CSV (*.csv)|*.csv", FileName = Path.GetFileNameWithoutExtension(s.RutaExcel) + "_vinculos.csv", InitialDirectory = Path.GetDirectoryName(s.RutaExcel) };
            if (d.ShowDialog(this) != true) return;
            File.WriteAllText(d.FileName, s.InformeCsv(), new UTF8Encoding(true));
            Estado("Informe guardado: " + d.FileName);
        }

        // ============================================================ preferencias

        void MostrarPreferencias()
        {
            var w = new Window { Title = "Preferencias", Width = 460, SizeToContent = SizeToContent.Height, Owner = this, WindowStartupLocation = WindowStartupLocation.CenterOwner, ResizeMode = ResizeMode.NoResize, FontSize = FontSize };
            Tema.Preparar(w);
            var p = new StackPanel { Margin = new Thickness(16) };
            var tema = new ComboBox { ItemsSource = Tema.Modos, SelectedItem = Array.IndexOf(Tema.Modos, pref.Tema) >= 0 ? pref.Tema : "Claro", ToolTip = "Sistema: sigue el modo claro u oscuro de Windows" };
            var fuente = new TextBox { Text = pref.Fuente.ToString(CultureInfo.CurrentCulture) };
            var resaltar = new CheckBox { Content = "Resaltar en AutoCAD los objetos de la partida (color por estado)", IsChecked = pref.ResaltarEnCad };
            var medir = new CheckBox { Content = "Medir mientras edito la regla (vista previa)", IsChecked = pref.MedirAlCambiar };
            var ir = new CheckBox { Content = "Encuadrar en AutoCAD al elegir una celda", IsChecked = pref.IrAlSeleccionar };
            var azul = new CheckBox { Content = "Pintar azul claro lo que se escribe en el Excel (dato directo del plano)", IsChecked = pref.PintarAzul };
            var factor = new TextBox { Text = s.Cfg.Factor.ToString(CultureInfo.CurrentCulture) };
            var tolA = new TextBox { Text = s.Cfg.TolAbs.ToString(CultureInfo.CurrentCulture) };
            var tolR = new TextBox { Text = (s.Cfg.TolRel * 100).ToString(CultureInfo.CurrentCulture) };
            var radio = new TextBox { Text = s.Cfg.RadioTextos.ToString(CultureInfo.CurrentCulture) };
            var puerto = new TextBox { Text = pref.PuertoMcp.ToString() };
            p.Children.Add(Titulo("Aplicación"));
            p.Children.Add(Campo("Tema", tema, null));
            p.Children.Add(Campo("Tamaño de letra", fuente, null));
            p.Children.Add(resaltar); p.Children.Add(medir); p.Children.Add(ir); p.Children.Add(azul);
            p.Children.Add(Campo("Puerto MCP (se aplica al reiniciar)", puerto, null));
            p.Children.Add(Titulo("Proyecto (se guarda en el .vmt.json del Excel)"));
            p.Children.Add(Campo("Factor de unidades del dibujo a m (1 = m, 0.01 = cm, 0.001 = mm)", factor, null));
            p.Children.Add(Campo("Tolerancia absoluta", tolA, "Diferencia aceptada al comparar con el Excel (directiva: 0.05)"));
            p.Children.Add(Campo("Tolerancia relativa (%)", tolR, null));
            p.Children.Add(Campo("Radio para texto cercano (m)", radio, null));
            var ok = Boton("Aceptar", (a, b) =>
            {
                try
                {
                    pref.Tema = (string)tema.SelectedItem; pref.Fuente = Num(fuente.Text, 12);
                    pref.ResaltarEnCad = resaltar.IsChecked == true; pref.MedirAlCambiar = medir.IsChecked == true;
                    pref.IrAlSeleccionar = ir.IsChecked == true; pref.PintarAzul = azul.IsChecked == true;
                    pref.PuertoMcp = (int)Num(puerto.Text, ServidorMcp.PuertoPorDefecto);
                    pref.Guardar();
                    s.Cfg.Factor = Num(factor.Text, 1); s.Cfg.TolAbs = Num(tolA.Text, 0.05); s.Cfg.TolRel = Num(tolR.Text, 0.1) / 100; s.Cfg.RadioTextos = Num(radio.Text, 10);
                    s.Resultados.Clear(); s.GuardarProyecto();
                    AplicarTema(); Refrescar();
                    w.Close();
                }
                catch (Exception ex) { MessageBox.Show(w, ex.Message); }
            });
            ok.HorizontalAlignment = HorizontalAlignment.Right;
            ok.Margin = new Thickness(0, 12, 0, 0);
            ok.SetResourceReference(StyleProperty, "Primario");
            p.Children.Add(ok);
            w.Content = p;
            w.ShowDialog();
        }
    }
}
