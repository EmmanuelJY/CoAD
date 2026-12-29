// Ventana aparte para procesar los objetos vinculados: los agrupa por tipo, lleva sus medidas a una unidad común
// y arma la fórmula final (con funciones y referencias de celdas elegidas en Excel) para la celda o el panel.
// Teclado: Espacio activa o desactiva los objetos elegidos, Enter inserta, Alt+↑/↓ cambia el orden, Supr quita, Esc cierra.
// Corre en su propio hilo de interfaz para que Excel no se quede con las teclas.
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Globalization;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using VinculosMetrado;

namespace VinculosMetradoExcel
{
    /// <summary>Lo que la ventana necesita saber de Excel, tomado en el hilo de Excel antes de abrirla.</summary>
    public sealed class ContextoProcesar
    {
        public string Celda = "";                 // "F54" o "" si no hay celda del metrado
        public string UnidadCelda = "";           // unidad de la columna (m, m2, m3…)
        /// <summary>Celda fuente de los objetos (toda la celda: todos sus números). Puede cambiarse luego con "Usar celda activa".</summary>
        public FuenteProc Fuente;
        /// <summary>Lee la celda activa de Excel como nueva fuente (en el hilo de Excel).</summary>
        public Func<Task<FuenteProc>> LeerFuente;
        public Config Cfg = new Config();
        /// <summary>El dibujo activo, comprobado frente al del libro (null si no hay libro).</summary>
        public Func<Task<(string dibujo, Config cfg)>> OrigenActivo;
        public string SepDecimal = ".";
        public string SepLista = ",";
        public bool Espanol;
        public IntPtr VentanaExcel;
        public Action<string> Insertar;            // se ejecuta en el hilo de Excel
        /// <summary>Escribe el texto en la celda de la que se abrió la ventana. Devuelve lo que había antes (o un error) para confirmar.</summary>
        public Func<string, Task<string>> InsertarEnCelda;
        public Func<Task<string>> ContenidoCelda;  // fórmula o valor actual de esa celda

        /// <summary>Pone la medida (y la propiedad) en las reglas del libro que usan esos objetos. Devuelve el mensaje para el usuario.</summary>
        public Func<Medida, string, List<string>, Task<string>> UsarMedida;
        /// <summary>Hoja de la celda: las referencias de otra hoja llevan su nombre.</summary>
        public string Hoja = "";
        /// <summary>Vuelve a elegir en Excel la celda de origen (al terminar de tomar referencias).</summary>
        public Func<Task> VolverACelda;
    }

    /// <summary>Objetos de una celda del metrado: los de todos sus números, medidos o guardados.</summary>
    public sealed class FuenteProc
    {
        public string Celda = "", Unidad = "";
        public int Numeros;
        public List<string> Handles = new List<string>();
        /// <summary>Algún número tiene regla sin medir: la mide y devuelve todos los objetos (null si no hace falta).</summary>
        public Func<Task<List<string>>> Medir;
        /// <summary>Dibujo donde están esos objetos y su configuración, ya comprobado frente al del libro.</summary>
        public Func<Task<(string dibujo, Config cfg)>> Origen;
    }

    public sealed class ObjetoProc : INotifyPropertyChanged
    {
        bool activo = true;
        string convertido = "";
        public event PropertyChangedEventHandler PropertyChanged;
        void Avisar([CallerMemberName] string p = null) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(p));

        public bool Activo { get => activo; set { if (activo == value) return; activo = value; Avisar(); } }
        public string Handle { get; set; } = "";
        public string Clase { get; set; } = "";
        public string Nombre { get; set; } = "";
        public string Capa { get; set; } = "";
        public double? Valor;                      // medida tal como llega del conector
        public double? Final;                      // en la unidad común
        string original = "";
        public string Original { get => original; set { original = value; Avisar(); } }
        public string Convertido { get => convertido; set { convertido = value; Avisar(); } }
        public GrupoProc Grupo;
    }

    /// <summary>Objetos de una misma clase: comparten la medida, la unidad de origen y la dimensión.</summary>
    public sealed class GrupoProc
    {
        public string Clase = "";
        public string Nombre = "";
        public Medida Medida = Medida.Valor;
        public string Origen = "m";                // m, cm, mm o "-" (sin unidad: no se convierte)
        public int Dim = 1;                        // 0 = sin dimensión, 1 lineal, 2 área, 3 volumen
        public string Propiedad = "";              // con Medida.Propiedad: nombre de la propiedad
        public List<ObjetoProc> Objetos = new List<ObjetoProc>();
        public override string ToString() => Nombre + "  (" + Objetos.Count + ")  · " + (Medida == Medida.Propiedad && Propiedad.Length > 0 ? Propiedad : Nombres.De(Medida)) + (Dim == 0 || Medida == Medida.Conteo ? "" : " · " + Origen + Sup(Dim));
        public static string Sup(int d) => d == 2 ? "²" : d == 3 ? "³" : "";
    }

    public sealed class VentanaProcesar : Window
    {
        static volatile VentanaProcesar abierta;
        static volatile Dispatcher hiloAbierta;
        static int abriendo;            // 1 mientras se crea la ventana: un segundo clic no abre otra
        /// <summary>La fórmula está tomando referencias: Excel manda aquí lo que se elige (y el panel no cambia de celda).</summary>
        public static volatile bool Capturando;
        public static volatile string HojaCaptura = "";
        public static volatile string SepCaptura = ",";

        /// <summary>Desde el hilo de Excel: referencia elegida mientras se toman celdas.</summary>
        public static void Referencia(string r)
        {
            var w = abierta; var d = hiloAbierta;
            if (w == null || d == null || d.HasShutdownStarted) { Capturando = false; return; }
            d.BeginInvoke(new Action(() => w.ef.RecibirReferencia(r)));
        }

        /// <summary>Abre la ventana (o la trae al frente con los objetos nuevos).</summary>
        public static void Abrir(ContextoProcesar ctx)
        {
            var w0 = abierta; var d0 = hiloAbierta;
            if (w0 != null && d0 != null && !d0.HasShutdownStarted)
            {
                d0.BeginInvoke(new Action(() => { if (w0.IsLoaded) { w0.Cargar(ctx); if (w0.WindowState == WindowState.Minimized) w0.WindowState = WindowState.Normal; w0.Activate(); } }));
                return;
            }
            if (Interlocked.CompareExchange(ref abriendo, 1, 0) != 0) { Registro.Log("procesar: la ventana ya se está abriendo"); return; }
            var t = new Thread(() =>
            {
                var d = Dispatcher.CurrentDispatcher;
                SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(d));
                d.UnhandledException += (a, e) => { Registro.Log("ventana procesar: " + e.Exception); e.Handled = true; };
                VentanaProcesar w;
                try { w = new VentanaProcesar(ctx); }
                catch (Exception ex)
                {
                    Interlocked.Exchange(ref abriendo, 0);
                    Registro.Log("abrir ventana procesar: " + ex);
                    MessageBox.Show("No se pudo abrir la ventana Procesar objetos:\n\n" + ex.Message + "\n\nDetalle en %TEMP%\\VinculosMetradoExcel.log",
                                    "Vínculos de metrado", MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }
                abierta = w; hiloAbierta = d;
                Interlocked.Exchange(ref abriendo, 0);
                w.Closed += (a, b) => { Capturando = false; abierta = null; hiloAbierta = null; d.BeginInvokeShutdown(DispatcherPriority.Background); };
                w.Show();
                w.Activate();
                Dispatcher.Run();
            });
            t.SetApartmentState(ApartmentState.STA);
            t.IsBackground = true;
            t.Name = "VMX procesar objetos";
            t.Start();
        }

        ContextoProcesar ctx;
        Button bCelda;
        readonly ObservableCollection<ObjetoProc> objetos = new ObservableCollection<ObjetoProc>();
        readonly List<GrupoProc> grupos = new List<GrupoProc>();
        bool cargando;

        readonly TextBlock tTitulo = new TextBlock { FontSize = 14, FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 10, 0) };
        readonly TextBlock tFuente = new TextBlock { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 8, 0) };
        readonly Expander expTipos = new Expander { IsExpanded = false, Margin = new Thickness(0, 0, 0, 6) };
        readonly TextBox edRapida = new TextBox { FontFamily = new FontFamily("Cascadia Mono, Consolas"), FontSize = 13, TextWrapping = TextWrapping.Wrap, MinHeight = 40, MaxHeight = 90, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        readonly TextBlock tDestinoIns = new TextBlock { VerticalAlignment = VerticalAlignment.Center, FontSize = 11.5, Margin = new Thickness(0, 0, 10, 0) };
        int ultimo;     // apartado que se inserta: 0 = fórmula de los objetos, 1 = armado
        FuenteProc fuente;
        readonly TextBlock tSub = new TextBlock { TextWrapping = TextWrapping.Wrap, FontSize = 11.5 };
        readonly ListBox lbGrupos = new ListBox { MinHeight = 44, MaxHeight = 96 };
        readonly ComboBox cbProp = new ComboBox { Width = 210, IsEnabled = false };
        readonly ComboBox cbMedida = new ComboBox { Width = 110 }, cbOrigen = new ComboBox { Width = 84 }, cbDim = new ComboBox { Width = 96 };
        readonly ListView lv = new ListView { SelectionMode = SelectionMode.Extended };
        readonly ComboBox cbUnidad = new ComboBox { Width = 70 }, cbDec = new ComboBox { Width = 116 },
                          cbFuncion = new ComboBox { Width = 120 }, cbOrden = new ComboBox { Width = 130 };
        readonly TextBox edFactor = new TextBox { Width = 56 };
        readonly TextBox cbSep = new TextBox { Width = 56, Text = "+" };
        readonly CheckBox ckIgual = new CheckBox { Content = "Anteponer =", IsChecked = true, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 12, 0) };
        readonly CheckBox ckCeros = new CheckBox { Content = "Quitar ceros finales", VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 12, 0) };
        readonly CheckBox ckParen = new CheckBox { Content = "Entre paréntesis", VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 12, 0), ToolTip = "Encierra la fórmula entre ( )" };
        readonly CheckBox ckCerrar = new CheckBox { Content = "Cerrar al insertar", VerticalAlignment = VerticalAlignment.Center };
        readonly EditorFormula ef = new EditorFormula();
        readonly TextBlock tTotal = new TextBlock { FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 4, 0, 0) };
        readonly TextBlock tEstado = new TextBlock { TextWrapping = TextWrapping.Wrap, FontSize = 11.5 };

        VentanaProcesar(ContextoProcesar c)
        {
            Title = "Procesar objetos vinculados";
            Width = 820; Height = 900; MinWidth = 640; MinHeight = 640;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            ShowInTaskbar = true;
            Tema.Llenar(Resources);
            SetResourceReference(BackgroundProperty, "Fondo");
            SetResourceReference(ForegroundProperty, "Texto");
            FontFamily = new FontFamily("Segoe UI Variable Text, Segoe UI");
            FontSize = 12.5;
            // Sin ventana dueña: una ventana de otro hilo con Excel como dueño comparte su cola de entrada,
            // y cuando Excel está ocupado (calculando, con un cuadro abierto) esta ventana se congelaba con él.
            SourceInitialized += (a, b) => Tema.BarraDe(this);
            Construir();
            // Las teclas valen en toda la ventana salvo mientras se escribe en un cuadro de texto o una lista desplegable.
            PreviewKeyDown += (a, e) =>
            {
                if (e.Key == Key.Escape) { if (ef.CerrarSugerencias()) { } else if (ef.Capturando) ef.TerminarCaptura(); else Close(); e.Handled = true; return; }
                var f = Keyboard.FocusedElement as DependencyObject;
                if (f is TextBox || f is ComboBox || f is ComboBoxItem || f is ButtonBase) return;
                if (EsDe(f, lbGrupos) && e.Key == Key.Space && Grupo() is GrupoProc g)
                {   // Espacio sobre un tipo: activa o desactiva todos sus objetos
                    bool nuevo = !g.Objetos.All(o => o.Activo);
                    foreach (var o in g.Objetos) o.Activo = nuevo;
                    e.Handled = true; return;
                }
                TeclaLista(lv, e);
            };
            Cargar(c);
        }

        // ============================================================ interfaz

        void Construir()
        {
            var raiz = new Grid { Margin = new Thickness(12, 10, 12, 10) };
            foreach (var h in new[] { GridLength.Auto, new GridLength(1, GridUnitType.Star), GridLength.Auto, GridLength.Auto, GridLength.Auto })
                raiz.RowDefinitions.Add(new RowDefinition { Height = h, MinHeight = h.IsStar ? 150 : 0 });

            // cabecera
            var cab = new StackPanel { Margin = new Thickness(0, 0, 0, 6) };
            var bOrigen = new WrapPanel();
            bOrigen.Children.Add(tTitulo);
            bOrigen.Children.Add(tFuente);
            bOrigen.Children.Add(Boton("Usar celda activa", UsarCeldaActiva, "La celda activa de Excel pasa a ser la fuente de los objetos"));
            bOrigen.Children.Add(Boton("Selección de AutoCAD", TraerSeleccion, "Reemplaza la lista por la selección de AutoCAD"));
            bOrigen.Children.Add(Boton("+ selección", () => TraerSeleccion(true), "Agrega la selección de AutoCAD"));
            cab.Children.Add(bOrigen);
            tSub.SetResourceReference(TextBlock.ForegroundProperty, "Texto2");
            tSub.Margin = new Thickness(0, 2, 0, 0);
            cab.Children.Add(tSub);
            Grid.SetRow(cab, 0);
            raiz.Children.Add(cab);

            // pie: herramientas + resultado + botones
            var pie = new StackPanel();
            var t1 = new WrapPanel();
            foreach (var u in new[] { "m", "cm", "mm" }) cbUnidad.Items.Add(u);
            cbUnidad.SelectedIndex = 0;
            t1.Children.Add(Campo("Unidad común", cbUnidad, "Unidad a la que se llevan las medidas"));
            cbDec.Items.Add("Como viene"); for (int i = 0; i <= 4; i++) cbDec.Items.Add(i == 1 ? "1 decimal" : i + " decimales");
            cbDec.SelectedIndex = 3;
            t1.Children.Add(Campo("Formato", cbDec, "Decimales de cada valor"));
            t1.Children.Add(Campo("Separador", cbSep, "Signo entre los valores"));
            t1.Children.Add(Campo("Función", cbFuncion, "Función que envuelve los valores"));
            t1.Children.Add(Campo("× Factor", edFactor, "Multiplica cada valor (vacío = 1)"));
            foreach (var o in new[] { "Orden original", "Valor ↑", "Valor ↓", "Capa", "Tipo" }) cbOrden.Items.Add(o);
            cbOrden.SelectedIndex = 0;
            t1.Children.Add(Campo("Orden", cbOrden, "Orden de los valores (Alt+↑/↓)"));
            pie.Children.Add(t1);
            var t2 = new WrapPanel { Margin = new Thickness(0, 2, 0, 4) };
            t2.Children.Add(ckIgual); t2.Children.Add(ckParen); t2.Children.Add(ckCeros); t2.Children.Add(ckCerrar);
            pie.Children.Add(t2);
            // fórmula simple con los objetos, y a su lado el paso al armado
            var gR = new Grid();
            gR.ColumnDefinitions.Add(new ColumnDefinition());
            gR.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            gR.Children.Add(edRapida);
            var bAlArmado = Boton("Llevar al armado ↓", () => { LlevarAlArmado(); return Task.CompletedTask; }, "Copia esta fórmula, como texto, en el punto del cursor del armado");
            bAlArmado.Margin = new Thickness(6, 0, 0, 0); bAlArmado.VerticalAlignment = VerticalAlignment.Top;
            Grid.SetColumn(bAlArmado, 1);
            gR.Children.Add(bAlArmado);
            pie.Children.Add(gR);
            pie.Children.Add(tTotal);
            var pA = new StackPanel();
            var cabF = new WrapPanel { Margin = new Thickness(0, 0, 0, 4) };
            cabF.Children.Add(Boton("+ Procesamiento en el cursor", () => { LlevarAlArmado(); return Task.CompletedTask; }, "Copia la fórmula del procesamiento, como texto, en el cursor"));
            cabF.Children.Add(Boton("Fórmula de la celda", TraerFormulaCelda, "Parte de lo que ya tiene la celda destino"));
            cabF.Children.Add(Boton("Limpiar", () => { ef.Texto = ""; return Task.CompletedTask; }, null));
            pA.Children.Add(cabF);
            pA.Children.Add(ef);
            var secProc = Seccion("2 · Procesamiento: fórmula con los objetos", pie);
            secProc.Margin = new Thickness(0, 8, 0, 0);
            Grid.SetRow(secProc, 2); raiz.Children.Add(secProc);
            var secArm = Seccion("3 · Armado: fórmula compleja", pA);
            secArm.Margin = new Thickness(0, 8, 0, 0);
            Grid.SetRow(secArm, 3); raiz.Children.Add(secArm);
            var fin = new StackPanel();
            var bb = new DockPanel { Margin = new Thickness(0, 8, 0, 0), LastChildFill = false };
            var bIns = Boton("Al panel  (Enter)", Insertar, "Al editor de fórmula del panel", "Primario");
            DockPanel.SetDock(bIns, Dock.Right);
            bb.Children.Add(bIns);
            // el texto y si está activo se ponen en Cargar: la ventana se reutiliza y ctx llega después de construirla
            bCelda = Boton("Insertar en la celda  (Ctrl+Enter)", InsertarEnCelda,
                "Escribe la fórmula en la celda (confirma si ya tenía algo)");
            DockPanel.SetDock(bCelda, Dock.Right);
            bb.Children.Add(bCelda);
            var bCop = Boton("Copiar", () => { Clipboard.SetText(TextoFinal()); Estado("Copiado al portapapeles."); return Task.CompletedTask; }, null);
            DockPanel.SetDock(bCop, Dock.Right);
            bb.Children.Add(bCop);
            DockPanel.SetDock(tDestinoIns, Dock.Right);
            tDestinoIns.SetResourceReference(TextBlock.ForegroundProperty, "Texto2");
            bb.Children.Add(tDestinoIns);
            bb.Children.Add(Boton("Ir a AutoCAD", () => IrA(objetos.Where(o => o.Activo).Select(o => o.Handle).ToList()), "Selecciona en AutoCAD los objetos activos"));
            fin.Children.Add(bb);
            tEstado.SetResourceReference(TextBlock.ForegroundProperty, "Texto2");
            tEstado.Margin = new Thickness(0, 6, 0, 0);
            fin.Children.Add(tEstado);
            Grid.SetRow(fin, 4); raiz.Children.Add(fin);
            edRapida.GotKeyboardFocus += (a, e) => { ultimo = 0; MostrarDestinoIns(); };
            ef.Caja.GotKeyboardFocus += (a, e) => { ultimo = 1; MostrarDestinoIns(); };
            ef.CambioTexto += MostrarDestinoIns;

            // centro: tipos y objetos
            var centro = new DockPanel();
            var gT = new StackPanel { Margin = new Thickness(0, 4, 0, 0) };
            gT.Children.Add(lbGrupos);
            var ed = new WrapPanel { Margin = new Thickness(0, 4, 0, 0) };
            foreach (var m in new[] { Medida.Valor, Medida.Longitud, Medida.Area, Medida.Volumen, Medida.Conteo, Medida.Propiedad }) cbMedida.Items.Add(new ComboBoxItem { Content = Nombres.De(m), Tag = m });
            foreach (var u in new[] { "m", "cm", "mm", "-" }) cbOrigen.Items.Add(new ComboBoxItem { Content = u == "-" ? "sin unidad" : u, Tag = u });
            foreach (var (d, n) in new[] { (0, "sin dimensión"), (1, "lineal"), (2, "área"), (3, "volumen") }) cbDim.Items.Add(new ComboBoxItem { Content = n, Tag = d });
            ed.Children.Add(Campo("Medida", cbMedida, "Qué se mide en los objetos de este tipo"));
            ed.Children.Add(Campo("Unidad del valor", cbOrigen, "Unidad en que está escrito el valor"));
            ed.Children.Add(Campo("Dimensión", cbDim, "Dimensión usada al convertir"));
            ed.Children.Add(Campo("Propiedad usada como medida", cbProp, "Propiedad numérica que se toma como medida"));
            var bUsar = Boton("Usar en la regla", UsarEnRegla, "Guarda esta medida en la regla y vuelve a medir");
            bUsar.VerticalAlignment = VerticalAlignment.Bottom; bUsar.Margin = new Thickness(0, 0, 0, 4);
            ed.Children.Add(bUsar);
            gT.Children.Add(ed);
            expTipos.Content = gT;
            expTipos.Header = "Tipos y medida";
            DockPanel.SetDock(expTipos, Dock.Top);
            centro.Children.Add(expTipos);
            lv.ToolTip = "Espacio: activar · Supr: quitar · Alt+↑/↓: ordenar · Doble clic: ir a AutoCAD";

            var gv = new GridView();
            var chk = new FrameworkElementFactory(typeof(CheckBox));
            chk.SetBinding(ToggleButton.IsCheckedProperty, new Binding("Activo") { Mode = BindingMode.TwoWay, UpdateSourceTrigger = UpdateSourceTrigger.PropertyChanged });
            chk.SetValue(FocusableProperty, false);
            chk.SetValue(MarginProperty, new Thickness(2, 0, 0, 0));
            gv.Columns.Add(new GridViewColumn { Header = "✓", Width = 34, CellTemplate = new DataTemplate { VisualTree = chk } });
            gv.Columns.Add(new GridViewColumn { Header = "Tipo", DisplayMemberBinding = new Binding("Nombre"), Width = 120 });
            gv.Columns.Add(new GridViewColumn { Header = "Handle", DisplayMemberBinding = new Binding("Handle"), Width = 70 });
            gv.Columns.Add(new GridViewColumn { Header = "Capa", DisplayMemberBinding = new Binding("Capa"), Width = 190 });
            gv.Columns.Add(new GridViewColumn { Header = "Medida", DisplayMemberBinding = new Binding("Original"), Width = 110 });
            gv.Columns.Add(new GridViewColumn { Header = "En unidad común", DisplayMemberBinding = new Binding("Convertido"), Width = 130 });
            lv.View = gv;
            lv.ItemsSource = objetos;
            var baseEstilo = TryFindResource(typeof(ListViewItem)) as Style;
            var est = new Style(typeof(ListViewItem), baseEstilo);
            var tr = new DataTrigger { Binding = new Binding("Activo"), Value = false };
            tr.Setters.Add(new Setter(OpacityProperty, 0.42));
            est.Triggers.Add(tr);
            lv.ItemContainerStyle = est;
            lv.MouseDoubleClick += async (a, e) => { if (lv.SelectedItem is ObjetoProc o) await Accion(() => IrA(new List<string> { o.Handle })); };
            centro.Children.Add(lv);
            var secObj = Seccion("1 · Objetos CAD de la fuente", centro);
            Grid.SetRow(secObj, 1); raiz.Children.Add(secObj);
            Content = raiz;
            MostrarDestinoIns();

            // eventos de las herramientas
            lbGrupos.SelectionChanged += (a, e) => MostrarGrupo();
            cbMedida.SelectionChanged += async (a, e) => { if (!cargando && Grupo() is GrupoProc g && cbMedida.SelectedItem is ComboBoxItem it) { g.Medida = (Medida)it.Tag; AjustarPorMedida(g); MostrarGrupo(); await Accion(() => Medir(new[] { g })); lbGrupos.Items.Refresh(); } };
            cbProp.SelectionChanged += async (a, e) =>
            {
                if (cargando || !(Grupo() is GrupoProc g) || !(cbProp.SelectedItem is ComboBoxItem it)) return;
                g.Propiedad = (string)it.Tag;
                await Accion(() => Medir(new[] { g }));
                lbGrupos.Items.Refresh();
            };
            cbOrigen.SelectionChanged += (a, e) => { if (!cargando && Grupo() is GrupoProc g && cbOrigen.SelectedItem is ComboBoxItem it) { g.Origen = (string)it.Tag; Recalcular(); } };
            cbDim.SelectionChanged += (a, e) => { if (!cargando && Grupo() is GrupoProc g && cbDim.SelectedItem is ComboBoxItem it) { g.Dim = (int)it.Tag; Recalcular(); } };
            cbUnidad.SelectionChanged += (a, e) => Recalcular();
            cbDec.SelectionChanged += (a, e) => Recalcular();
            cbSep.TextChanged += (a, e) => Recalcular();
            cbFuncion.SelectionChanged += (a, e) => Recalcular();
            cbOrden.SelectionChanged += (a, e) => Ordenar();
            edFactor.TextChanged += (a, e) => Recalcular();
            ckIgual.Click += (a, e) => Recalcular();
            ckCeros.Click += (a, e) => Recalcular();
            ckParen.Click += (a, e) => Recalcular();
            ef.CambioCaptura += on =>
            {
                HojaCaptura = ctx?.Hoja ?? ""; SepCaptura = ctx?.SepLista ?? ",";
                Capturando = on;
                if (on) Estado("Elige celdas o rangos en Excel. Esc para terminar.");
                else { Estado(""); if (ctx?.VolverACelda != null) _ = ctx.VolverACelda(); }
            };
            edRapida.PreviewKeyDown += async (a, e) =>
            {
                if (e.Key == Key.Enter && Keyboard.Modifiers == ModifierKeys.None) { e.Handled = true; await Accion(Insertar); }
                else if (e.Key == Key.Enter && Keyboard.Modifiers == ModifierKeys.Control) { e.Handled = true; await Accion(InsertarEnCelda); }
            };
            ef.Caja.PreviewKeyDown += async (a, e) =>
            {
                if (e.Handled) return;   // Enter o Tab ya usados para una sugerencia
                if (e.Key == Key.Enter && Keyboard.Modifiers == ModifierKeys.None) { e.Handled = true; await Accion(Insertar); }
                else if (e.Key == Key.Enter && Keyboard.Modifiers == ModifierKeys.Control) { e.Handled = true; await Accion(InsertarEnCelda); }
            };
        }

        /// <summary>Apartado con borde y título.</summary>
        static Border Seccion(string titulo, UIElement contenido)
        {
            var d = new DockPanel();
            var t = Titulo(titulo);
            t.SetResourceReference(TextBlock.ForegroundProperty, "Acento");
            DockPanel.SetDock(t, Dock.Top);
            d.Children.Add(t);
            d.Children.Add(contenido);
            var b = new Border { Child = d, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(6), Padding = new Thickness(8, 6, 8, 8) };
            b.SetResourceReference(Border.BorderBrushProperty, "Borde");
            return b;
        }

        /// <summary>Lo que insertan los botones: el armado si se está usando y tiene algo; si no, la fórmula de los objetos.</summary>
        bool UsaArmado() => ultimo == 1 && (ef.Texto ?? "").Trim().Length > 1;

        void MostrarDestinoIns() => tDestinoIns.Text = "Inserta: " + (UsaArmado() ? "3 · Armado" : "2 · Procesamiento");

        static TextBlock Titulo(string t)
        {
            var b = new TextBlock { Text = t, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 4), TextWrapping = TextWrapping.Wrap };
            return b;
        }

        static FrameworkElement Campo(string t, Control c, string tip)
        {
            var sp = new StackPanel { Margin = new Thickness(0, 0, 10, 4) };
            var l = new TextBlock { Text = t, FontSize = 11.5, Margin = new Thickness(0, 0, 0, 2) };
            l.SetResourceReference(TextBlock.ForegroundProperty, "Texto2");
            sp.Children.Add(l);
            c.ToolTip = tip;
            sp.Children.Add(c);
            return sp;
        }

        Button Boton(string t, Func<Task> f, string tip, string estilo = null)
        {
            var b = new Button { Content = t, ToolTip = tip, Padding = new Thickness(10, 3, 10, 3), Margin = new Thickness(0, 0, 6, 0) };
            if (estilo != null) b.SetResourceReference(StyleProperty, estilo);
            b.Click += async (a, e) => await Accion(f);
            return b;
        }

        void Estado(string s) => tEstado.Text = s;

        async Task Accion(Func<Task> f)
        {
            Cursor = Cursors.Wait;
            try { await f(); }
            catch (Exception ex) { Registro.Log("procesar: " + ex); Estado("⚠ " + ex.Message); }
            finally { Cursor = null; }
        }

        // ============================================================ carga y medición

        void Cargar(ContextoProcesar c)
        {
            ctx = c;
            ef.TerminarCaptura();
            ef.Espanol = c.Espanol; ef.SepLista = c.SepLista;
            ef.Texto = "";
            if (bCelda != null)
            {
                bCelda.Content = "Insertar en la celda" + (string.IsNullOrEmpty(c.Celda) ? "" : " " + c.Celda) + "  (Ctrl+Enter)";
                bCelda.IsEnabled = c.InsertarEnCelda != null;
            }
            cargando = true;
            cbFuncion.Items.Clear();
            cbFuncion.Items.Add(new ComboBoxItem { Content = "Ninguna", Tag = "" });
            foreach (var ing in new[] { "SUM", "AVERAGE", "MAX", "MIN", "PRODUCT" })
            {
                var f = Formulas.Catalogo.First(x => x.Ingles == ing);
                cbFuncion.Items.Add(new ComboBoxItem { Content = f.Nombre(ctx.Espanol), Tag = f.Nombre(ctx.Espanol) });
            }
            cbFuncion.SelectedIndex = 0;
            // la unidad común por defecto sale de la columna de la celda (m, cm, mm)
            var u = (ctx.UnidadCelda ?? "").Trim().ToLowerInvariant().Replace("²", "").Replace("³", "").TrimEnd('2', '3');
            cbUnidad.SelectedItem = u == "cm" || u == "mm" ? u : "m";
            cargando = false;
            tTitulo.Text = string.IsNullOrEmpty(ctx.Celda) ? "Objetos de AutoCAD" : "Destino " + ctx.Celda;
            fuente = c.Fuente;
            MostrarFuente();
            tSub.Text = (string.IsNullOrEmpty(ctx.UnidadCelda) ? "" : "Unidad: " + ctx.UnidadCelda + " · ") +
                        "Separadores de Excel: decimal \"" + ctx.SepDecimal + "\", lista \"" + ctx.SepLista + "\"" +
                        (LibroVmt.Cad.Conectado ? " · " + LibroVmt.Cad.Producto : " · sin conexión con AutoCAD");
            var carga = ++cargas;
            _ = Accion(() => CargarInicial(c, carga));
        }

        string dibujo;  // donde se leyeron los objetos: se miden ahí aunque luego se active otro
        Config cfgDibujo;
        int cargas;     // cada Cargar deja sin efecto la anterior si aún estaba esperando a AutoCAD

        async Task CargarInicial(ContextoProcesar c, int carga)
        {
            objetos.Clear(); grupos.Clear(); Refrescar();
            var sw = System.Diagnostics.Stopwatch.StartNew();
            var f = c.Fuente;
            if (f == null) { Estado("La celda activa no es del metrado: usa Selección de AutoCAD."); return; }
            var hs = new List<string>(f.Handles);
            if (f.Medir != null)
            {
                Estado("Midiendo en AutoCAD la regla de " + f.Celda + "…");
                hs.AddRange(await f.Medir());
                Registro.Log("procesar: regla medida en " + sw.ElapsedMilliseconds + " ms");
                if (carga != cargas) return;
            }
            await CargarHandles(hs.Distinct(StringComparer.OrdinalIgnoreCase).ToList(), false, carga, f.Origen);
            Registro.Log("procesar: carga completa en " + sw.ElapsedMilliseconds + " ms (" + objetos.Count + " objetos)");
        }

        /// <summary>Conecta con AutoCAD si hace falta (o si la conexión anterior se perdió).</summary>
        async Task<bool> HayCad()
        {
            await LibroVmt.Cad.Buscar_YConectar();
            tSub.Text = tSub.Text.Replace(" · sin conexión con AutoCAD", "");
            return LibroVmt.Cad.Conectado;
        }

        void MostrarFuente() =>
            tFuente.Text = fuente == null ? "· Fuente: —" : "· Fuente " + fuente.Celda + (fuente.Numeros > 1 ? " (" + fuente.Numeros + " números)" : "");

        /// <summary>La celda activa de Excel pasa a ser la fuente; el destino no cambia.</summary>
        async Task UsarCeldaActiva()
        {
            if (ctx.LeerFuente == null) { Estado("No hay libro analizado."); return; }
            var f = await ctx.LeerFuente();
            if (f == null) { Estado("La celda activa no es del metrado analizado."); return; }
            fuente = f; MostrarFuente();
            var carga = ++cargas;
            objetos.Clear(); grupos.Clear(); Refrescar();
            var hs = new List<string>(f.Handles);
            if (f.Medir != null) { Estado("Midiendo en AutoCAD la regla de " + f.Celda + "…"); hs.AddRange(await f.Medir()); if (carga != cargas) return; }
            await CargarHandles(hs.Distinct(StringComparer.OrdinalIgnoreCase).ToList(), false, carga, f.Origen);
        }

        async Task TraerSeleccion() => await TraerSeleccion(false);

        async Task TraerSeleccion(bool agregar)
        {
            if (!await HayCad()) { Estado("No hay conexión con AutoCAD: abre AutoCAD / Civil 3D con el conector de VinculosMetrado."); return; }
            var hs = await LibroVmt.Cad.Seleccion();
            if (hs.Count == 0) { Estado("No hay nada seleccionado en AutoCAD."); return; }
            await CargarHandles(hs, agregar, ++cargas, ctx.OrigenActivo);
        }

        async Task CargarHandles(List<string> hs, bool agregar, int carga, Func<Task<(string dibujo, Config cfg)>> origen)
        {
            if (!agregar) { objetos.Clear(); grupos.Clear(); }
            var nuevos = hs.Where(h => !objetos.Any(o => string.Equals(o.Handle, h, StringComparison.OrdinalIgnoreCase))).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            if (nuevos.Count == 0) { Refrescar(); Estado(objetos.Count == 0 ? "La celda no tiene objetos vinculados. Trae la selección de AutoCAD." : "Nada nuevo que agregar."); return; }
            Estado("Leyendo " + nuevos.Count + " objeto(s) en AutoCAD…");
            if (!await HayCad()) { Estado("No hay conexión con AutoCAD: no se pueden leer las medidas. Abre AutoCAD / Civil 3D con el conector y pulsa \"Objetos de la celda\"."); return; }
            var o0 = origen == null ? (dibujo: LibroVmt.Cad.Dibujo, cfg: ctx.Cfg) : await origen();
            if (carga != cargas) return;
            if (objetos.Count > 0 && !string.Equals(dibujo, o0.dibujo, StringComparison.OrdinalIgnoreCase)) { Estado("La selección es de otro dibujo (" + o0.dibujo + "). Los objetos de la lista son de " + dibujo + "."); return; }
            (dibujo, cfgDibujo) = o0;
            // un solo pedido a AutoCAD: clase y capa de cada objeto, y de una vez sus medidas posibles (el dibujo se lee una sola vez)
            var pedidos = new List<(string, Regla, Medida)> { ("tipos", new Regla { Handles = nuevos, Medida = Medida.Conteo, SoloVisibles = false }, Medida.Conteo) };
            foreach (var m in new[] { Medida.Valor, Medida.Longitud, Medida.Area, Medida.Volumen })
                pedidos.Add(("m:" + m, new Regla { Handles = nuevos, Medida = m, SoloVisibles = false }, m));
            var todos = await LibroVmt.Cad.Evaluar(pedidos, cfgDibujo, true, 60, dibujo);
            if (carga != cargas) return;    // mientras tanto se pidió otra carga
            var r = todos.FirstOrDefault(x => x.Clave == "tipos");
            var detalle = r?.Detalle ?? new List<JsonElement>();
            foreach (var d in detalle)
            {
                var clase = S(d, "Clase");
                if (string.IsNullOrEmpty(clase)) clase = S(d, "Tipo");
                var g = grupos.FirstOrDefault(x => string.Equals(x.Clase, clase, StringComparison.OrdinalIgnoreCase));
                if (g == null) { g = NuevoGrupo(clase); grupos.Add(g); }
                var o = new ObjetoProc { Handle = S(d, "Handle"), Clase = clase, Nombre = g.Nombre, Capa = S(d, "Capa"), Grupo = g };
                o.PropertyChanged += (a, e) => { if (e.PropertyName == nameof(ObjetoProc.Activo)) Recalcular(); };
                g.Objetos.Add(o);
                objetos.Add(o);
            }
            int faltan = nuevos.Count - detalle.Count;
            // la medida de cada tipo, de lo que ya llegó
            var porMedida = todos.Where(x => x.Clave.StartsWith("m:") && x.Detalle != null)
                                 .ToDictionary(x => x.Clave.Substring(2), x => x.Detalle.GroupBy(d => S(d, "Handle"), StringComparer.OrdinalIgnoreCase).ToDictionary(k => k.Key, k => k.First(), StringComparer.OrdinalIgnoreCase));
            var sinMedir = new List<GrupoProc>();
            foreach (var g in grupos.Where(g => g.Objetos.Any(o => nuevos.Contains(o.Handle, StringComparer.OrdinalIgnoreCase))))
            {
                if (!porMedida.TryGetValue(g.Medida.ToString(), out var ph)) { if (g.Medida != Medida.Conteo) sinMedir.Add(g); continue; }
                foreach (var o in g.Objetos)
                    if (ph.TryGetValue(o.Handle, out var d)) o.Valor = d.TryGetProperty("medida", out var mm) && mm.ValueKind == JsonValueKind.Number ? mm.GetDouble() : (double?)null;
                    else if (nuevos.Count > 200) sinMedir.Add(g);    // el detalle llega hasta 200 objetos por pedido
            }
            if (sinMedir.Count > 0) await Medir(sinMedir.Distinct());
            Refrescar();
            if (lbGrupos.Items.Count > 0 && lbGrupos.SelectedIndex < 0) lbGrupos.SelectedIndex = 0;
            Estado(objetos.Count + " objeto(s) en " + grupos.Count + " tipo(s)" + (faltan > 0 ? " · " + faltan + " no se encontraron en el dibujo" : "") + ".");
            _ = Dispatcher.BeginInvoke(new Action(EnfocarLista), DispatcherPriority.Input);
        }

        /// <summary>Medida por defecto según la clase DXF (conector 0.2.1+) o el tipo general (conectores anteriores).</summary>
        GrupoProc NuevoGrupo(string clase)
        {
            var c = (clase ?? "").ToUpperInvariant();
            var nombre = ClasesCad.Nombre(clase);
            if (string.IsNullOrEmpty(nombre) || nombre == clase) nombre = Tipos_.Nombre(clase);
            var g = new GrupoProc { Clase = clase, Nombre = nombre };
            bool Es(params string[] xs) => xs.Any(x => c == x || (x.EndsWith("*") && c.StartsWith(x.TrimEnd('*'))));
            if (Es("*DIMENSION*", "DIMENSION", "COTA") || c.Contains("DIMENSION")) { g.Medida = Medida.Valor; g.Dim = 1; g.Origen = UnidadDibujo(); }
            else if (Es("MULTILEADER", "MLEADER", "TEXT", "MTEXT", "ATTRIB", "TEXTO", "DIRECTRIZ")) { g.Medida = Medida.Valor; g.Dim = 0; g.Origen = "-"; }
            else if (Es("HATCH", "REGION") || c.Contains("SURFACE")) { g.Medida = Medida.Area; }
            else if (Es("3DSOLID", "SOLIDO3D")) { g.Medida = Medida.Volumen; }
            else if (Es("INSERT", "BLOQUE", "POINT", "PUNTO")) { g.Medida = Medida.Conteo; }
            else if (c.Contains("LINE") || c.Contains("LINEA") || Es("ARC", "ARCO", "CIRCLE", "CIRCULO", "SPLINE", "ELLIPSE", "ELIPSE", "CIVIL") || c.Contains("ALIGNMENT") || c.Contains("FEATURE")) { g.Medida = Medida.Longitud; }
            else { g.Medida = Medida.Valor; g.Dim = 0; g.Origen = "-"; }
            AjustarPorMedida(g, false);
            return g;
        }
        /// <summary>Longitud, área y volumen llegan del conector ya en metros; el valor de cotas y textos llega como está escrito.</summary>
        void AjustarPorMedida(GrupoProc g, bool tocarValor = true)
        {
            switch (g.Medida)
            {
                case Medida.Longitud: g.Dim = 1; g.Origen = "m"; break;
                case Medida.Area: g.Dim = 2; g.Origen = "m"; break;
                case Medida.Volumen: g.Dim = 3; g.Origen = "m"; break;
                case Medida.Conteo: g.Dim = 0; g.Origen = "-"; break;
                default:
                    if (tocarValor && g.Origen == "m" && g.Dim > 0) { g.Origen = UnidadDibujo(); }
                    break;
            }
        }

        string UnidadDibujo()
        {
            var f = (cfgDibujo ?? ctx?.Cfg)?.Factor ?? 1;
            if (Math.Abs(f - 0.01) < 1e-9) return "cm";
            if (Math.Abs(f - 0.001) < 1e-9) return "mm";
            return "m";
        }

        async Task Medir(IEnumerable<GrupoProc> gs)
        {
            var lista = gs.Where(g => g.Objetos.Count > 0).ToList();
            if (lista.Count == 0) return;
            var res = await LibroVmt.Cad.Evaluar(lista.Select(g => (g.Clase, new Regla { Handles = g.Objetos.Select(o => o.Handle).ToList(), Medida = g.Medida, Propiedad = g.Propiedad ?? "", SoloVisibles = false }, g.Medida)), cfgDibujo ?? ctx.Cfg, true, 60, dibujo);
            foreach (var r in res)
            {
                var g = lista.FirstOrDefault(x => x.Clase == r.Clave);
                if (g == null || r.Detalle == null) continue;
                var porH = r.Detalle.GroupBy(d => S(d, "Handle"), StringComparer.OrdinalIgnoreCase).ToDictionary(x => x.Key, x => x.First(), StringComparer.OrdinalIgnoreCase);
                foreach (var o in g.Objetos)
                {
                    o.Valor = porH.TryGetValue(o.Handle, out var d) && d.TryGetProperty("medida", out var m) && m.ValueKind == JsonValueKind.Number ? m.GetDouble() : (double?)null;
                }
            }
            Refrescar();
        }

        static string S(JsonElement e, string k) => e.TryGetProperty(k, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : "";

        // ============================================================ grupos, orden y teclado

        GrupoProc Grupo() => lbGrupos.SelectedItem as GrupoProc;

        void MostrarGrupo()
        {
            var g = Grupo();
            cargando = true;
            cbMedida.SelectedItem = g == null ? null : cbMedida.Items.OfType<ComboBoxItem>().FirstOrDefault(i => (Medida)i.Tag == g.Medida);
            cbOrigen.SelectedItem = g == null ? null : cbOrigen.Items.OfType<ComboBoxItem>().FirstOrDefault(i => (string)i.Tag == g.Origen);
            cbDim.SelectedItem = g == null ? null : cbDim.Items.OfType<ComboBoxItem>().FirstOrDefault(i => (int)i.Tag == g.Dim);
            bool valor = g != null && (g.Medida == Medida.Valor || g.Medida == Medida.Propiedad);
            cbOrigen.IsEnabled = valor; cbDim.IsEnabled = valor;
            cbProp.IsEnabled = g != null && g.Medida == Medida.Propiedad;
            cbProp.SelectedItem = cbProp.Items.OfType<ComboBoxItem>().FirstOrDefault(i => g != null && string.Equals((string)i.Tag, g.Propiedad, StringComparison.OrdinalIgnoreCase));
            cargando = false;
            if (g != null && g.Medida == Medida.Propiedad) _ = Accion(() => CargarPropiedades(g));
        }

        GrupoProc propsDe;   // grupo cuyas propiedades están en la lista

        /// <summary>Lista las propiedades con número de los objetos del tipo (conector 0.2.3+).</summary>
        async Task CargarPropiedades(GrupoProc g)
        {
            if (propsDe == g && cbProp.Items.Count > 0) return;
            if (!await HayCad()) return;
            JsonElement r;
            try { r = await LibroVmt.Cad.Post("/api/propiedades", new { handles = g.Objetos.Select(o => o.Handle).ToList() }, 60); }
            catch (Exception ex) { Estado("No se pudieron leer las propiedades (" + ex.Message + "). Hace falta el conector VinculosMetrado 0.2.3 en AutoCAD."); return; }
            var props = new Dictionary<string, (int n, string ejemplo)>(StringComparer.OrdinalIgnoreCase);
            if (r.TryGetProperty("objetos", out var objs) && objs.ValueKind == JsonValueKind.Array)
                foreach (var o in objs.EnumerateArray())
                    if (o.TryGetProperty("propiedades", out var ps) && ps.ValueKind == JsonValueKind.Object)
                        foreach (var p in ps.EnumerateObject())
                        {
                            var s = p.Value.ValueKind == JsonValueKind.String ? p.Value.GetString() : p.Value.ToString();
                            if (Motor.NumeroEnTexto(s) == null) continue;
                            props.TryGetValue(p.Name, out var x);
                            props[p.Name] = (x.n + 1, x.ejemplo ?? s);
                        }
            cargando = true;
            cbProp.Items.Clear();
            foreach (var kv in props.OrderByDescending(k => k.Value.n).ThenBy(k => k.Key))
            {
                var ej = kv.Value.ejemplo.Length > 24 ? kv.Value.ejemplo.Substring(0, 24) + "…" : kv.Value.ejemplo;
                cbProp.Items.Add(new ComboBoxItem { Content = kv.Key + "   (" + ej + (kv.Value.n < g.Objetos.Count ? " · " + kv.Value.n + "/" + g.Objetos.Count : "") + ")", Tag = kv.Key });
            }
            propsDe = g;
            cbProp.SelectedItem = cbProp.Items.OfType<ComboBoxItem>().FirstOrDefault(i => string.Equals((string)i.Tag, g.Propiedad, StringComparison.OrdinalIgnoreCase));
            cargando = false;
            Estado(props.Count == 0 ? "Ninguna propiedad de estos objetos tiene un número." : props.Count + " propiedad(es) con número. Elige una para usarla como medida.");
        }

        /// <summary>La medida elegida para el tipo seleccionado pasa a la regla de las celdas que usan esos objetos.</summary>
        async Task UsarEnRegla()
        {
            var g = Grupo();
            if (g == null) { Estado("Elige un tipo de objeto."); return; }
            if (g.Medida == Medida.Propiedad && string.IsNullOrEmpty(g.Propiedad)) { Estado("Elige primero la propiedad."); return; }
            if (ctx.UsarMedida == null) { Estado("La ventana no se abrió desde una celda con regla."); return; }
            Estado(await ctx.UsarMedida(g.Medida, g.Propiedad, g.Objetos.Select(o => o.Handle).ToList()));
        }

        void Refrescar()
        {
            var sel = Grupo();
            cargando = true;
            lbGrupos.Items.Clear();
            foreach (var g in grupos) lbGrupos.Items.Add(g);
            lbGrupos.SelectedItem = sel != null && grupos.Contains(sel) ? sel : grupos.FirstOrDefault();
            cargando = false;
            expTipos.Header = grupos.Count == 0 ? "Tipos y medida" : "Tipos y medida: " + string.Join(" · ", grupos.Take(3).Select(g => g.Nombre + " (" + g.Objetos.Count + ")")) + (grupos.Count > 3 ? " …" : "");
            MostrarGrupo();
            Recalcular();
        }

        void Ordenar()
        {
            if (cargando || objetos.Count < 2) return;
            IEnumerable<ObjetoProc> o = objetos.ToList();
            switch (cbOrden.SelectedIndex)
            {
                case 1: o = o.OrderBy(x => x.Final ?? double.MaxValue); break;
                case 2: o = o.OrderByDescending(x => x.Final ?? double.MinValue); break;
                case 3: o = o.OrderBy(x => x.Capa, StringComparer.OrdinalIgnoreCase); break;
                case 4: o = o.OrderBy(x => x.Nombre, StringComparer.OrdinalIgnoreCase); break;
                default: o = grupos.SelectMany(g => g.Objetos).Where(objetos.Contains); break;
            }
            var lista = o.ToList();
            objetos.Clear();
            foreach (var x in lista) objetos.Add(x);
            Recalcular();
        }

        static bool EsDe(DependencyObject d, DependencyObject padre)
        {
            for (; d != null; d = d is Visual || d is System.Windows.Media.Media3D.Visual3D ? VisualTreeHelper.GetParent(d) : LogicalTreeHelper.GetParent(d))
                if (d == padre) return true;
            return false;
        }

        /// <summary>Lleva el foco de teclado a la fila elegida (o a la primera) para que Espacio y las flechas actúen en la lista.</summary>
        void EnfocarLista()
        {
            if (lv.Items.Count == 0) { lv.Focus(); return; }
            if (lv.SelectedIndex < 0) lv.SelectedIndex = 0;
            lv.UpdateLayout();
            if (lv.ItemContainerGenerator.ContainerFromIndex(lv.SelectedIndex) is ListViewItem it) it.Focus(); else lv.Focus();
        }

        void TeclaLista(object s, KeyEventArgs e)
        {
            var sel = lv.SelectedItems.OfType<ObjetoProc>().ToList();
            if (e.Key == Key.Space && sel.Count > 0)
            {
                bool nuevo = !sel.All(o => o.Activo);
                foreach (var o in sel) o.Activo = nuevo;
                e.Handled = true;
            }
            else if (e.Key == Key.Enter && Keyboard.Modifiers == ModifierKeys.Control) { e.Handled = true; _ = Accion(InsertarEnCelda); }
            else if (e.Key == Key.Enter) { e.Handled = true; _ = Accion(Insertar); }
            else if (e.Key == Key.Delete && sel.Count > 0)
            {
                foreach (var o in sel) { objetos.Remove(o); o.Grupo.Objetos.Remove(o); }
                grupos.RemoveAll(g => g.Objetos.Count == 0);
                Refrescar();
                EnfocarLista();
                e.Handled = true;
            }
            else if ((e.Key == Key.Up || e.Key == Key.Down || e.SystemKey == Key.Up || e.SystemKey == Key.Down) && Keyboard.Modifiers == ModifierKeys.Alt && sel.Count == 1)
            {
                var k = e.Key == Key.System ? e.SystemKey : e.Key;
                int i = objetos.IndexOf(sel[0]), j = k == Key.Up ? i - 1 : i + 1;
                if (j >= 0 && j < objetos.Count) { objetos.Move(i, j); lv.SelectedItem = sel[0]; lv.ScrollIntoView(sel[0]); Recalcular(); EnfocarLista(); }
                e.Handled = true;
            }
            else if (e.Key == Key.A && Keyboard.Modifiers == (ModifierKeys.Control | ModifierKeys.Shift))
            {
                bool nuevo = !objetos.All(o => o.Activo);
                foreach (var o in objetos) o.Activo = nuevo;
                e.Handled = true;
            }
        }

        // ============================================================ conversión y texto

        static double FactorUnidad(string u) => u == "cm" ? 0.01 : u == "mm" ? 0.001 : 1;

        string Formato(double v)
        {
            string f;
            if (cbDec.SelectedIndex <= 0) f = "0.##########";
            else
            {
                int d = cbDec.SelectedIndex - 1;
                f = d == 0 ? "0" : "0." + new string(ckCeros.IsChecked == true ? '#' : '0', d);
            }
            var t = v.ToString(f, CultureInfo.InvariantCulture);
            return ctx.SepDecimal == "." ? t : t.Replace(".", ctx.SepDecimal);
        }

        void Recalcular()
        {
            if (cargando || ctx == null) return;
            var destino = cbUnidad.SelectedItem as string ?? "m";
            double fd = FactorUnidad(destino);
            double factor = 1;
            var tf = edFactor.Text.Trim().Replace(",", ".");
            if (tf.Length > 0 && !double.TryParse(tf, NumberStyles.Float, CultureInfo.InvariantCulture, out factor)) factor = 1;
            var dims = new HashSet<int>();
            foreach (var o in objetos)
            {
                var g = o.Grupo;
                if (o.Valor == null) { o.Final = null; o.Original = "—"; o.Convertido = "sin medida"; continue; }
                double v = o.Valor.Value;
                o.Original = v.ToString("0.####", CultureInfo.CurrentCulture) + (g.Medida == Medida.Conteo ? " u" : g.Origen == "-" || g.Dim == 0 ? "" : " " + g.Origen + GrupoProc.Sup(g.Dim));
                double final = v;
                if (g.Medida != Medida.Conteo && g.Origen != "-" && g.Dim > 0)
                    final = v * Math.Pow(FactorUnidad(g.Origen), g.Dim) / Math.Pow(fd, g.Dim);
                final *= factor;
                o.Final = final;
                var unidad = g.Medida == Medida.Conteo ? " u" : g.Origen == "-" || g.Dim == 0 ? "" : " " + destino + GrupoProc.Sup(g.Dim);
                o.Convertido = Formato(final) + unidad;
                if (o.Activo) dims.Add(g.Medida == Medida.Conteo ? -1 : g.Origen == "-" ? 0 : g.Dim);
            }
            var activos = objetos.Where(o => o.Activo && o.Final != null).ToList();
            var nums = activos.Select(o => Formato(o.Final.Value)).ToList();
            string cuerpo;
            var fn = (cbFuncion.SelectedItem as ComboBoxItem)?.Tag as string ?? "";
            if (fn.Length > 0) cuerpo = fn + "(" + string.Join(ctx.SepLista, nums) + ")";
            else cuerpo = string.Join(SeparadorTexto(), nums);
            if (ckParen.IsChecked == true) cuerpo = "(" + cuerpo + ")";
            textoObjetos = nums.Count == 0 ? "" : cuerpo;
            edRapida.Text = textoObjetos.Length == 0 ? "" : (ckIgual.IsChecked == true ? "=" : "") + textoObjetos;

            double suma = activos.Sum(o => o.Final.Value);
            var u = dims.Count == 1 && dims.First() > 0 ? " " + destino + GrupoProc.Sup(dims.First()) : dims.Count == 1 && dims.First() == -1 ? " u" : "";
            int nAct = objetos.Count(o => o.Activo);
            tTotal.Text = nAct + " de " + objetos.Count + " activos · suma " + Formato(suma) + u +
                          (dims.Count > 1 ? "   ⚠ se mezclan tipos de medida distintos (longitud, área, conteo…)" : "") +
                          (objetos.Any(o => o.Activo && o.Final == null) ? "   ⚠ hay objetos sin medida" : "");
            tTotal.Foreground = dims.Count > 1 ? new SolidColorBrush(Color.FromRgb(0xD9, 0x7A, 0x06)) : (Brush)FindResource("Texto");
        }

        /// <summary>Copia la fórmula del procesamiento (tal como está, con lo que se editó a mano) al armado, como texto plano.</summary>
        void LlevarAlArmado()
        {
            var t = (edRapida.Text ?? "").Trim().TrimStart('=');
            if (t.Length == 0) { Estado("El procesamiento no tiene fórmula: activa algún objeto con medida."); return; }
            ef.InsertarTexto(t);
            ultimo = 1; MostrarDestinoIns();
            ef.Caja.Focus();
        }

        string textoObjetos = "";
        string TextoObjetos() { Recalcular(); return textoObjetos; }

        /// <summary>Lo que se inserta: la fórmula final, sin "=" si se desmarcó Anteponer =.</summary>
        string TextoFinal()
        {
            if (!UsaArmado()) return (edRapida.Text ?? "").Trim();
            var t = (ef.Texto ?? "").Trim();
            if (t == "=") t = "";
            return ckIgual.IsChecked == true ? t : t.TrimStart('=');
        }

        async Task TraerFormulaCelda()
        {
            if (ctx.ContenidoCelda == null) { Estado("La ventana no se abrió desde una celda."); return; }
            var s = (await ctx.ContenidoCelda() ?? "").Trim();
            if (s.Length == 0) { Estado("La celda está vacía."); return; }
            ef.Texto = s.StartsWith("=") ? s : "=" + s;
            ultimo = 1; MostrarDestinoIns();
            ef.Caja.Focus(); ef.Caja.CaretIndex = ef.Caja.Text.Length;
            Estado("Fórmula de " + ctx.Celda + " cargada. Usa + Objetos en el cursor para sumar los valores.");
        }

        string SeparadorTexto()
        {
            var s = cbSep.Text;
            return string.IsNullOrEmpty(s) ? "+" : s;
        }

        // ============================================================ acciones

        async Task Insertar()
        {
            ef.TerminarCaptura();
            var t = TextoFinal();
            if (string.IsNullOrWhiteSpace(t)) { Estado("No hay nada que insertar."); return; }
            var accion = ctx.Insertar;
            if (accion == null) { Clipboard.SetText(t); Estado("No hay panel abierto: el texto quedó en el portapapeles."); return; }
            Vmx.Ui?.InvokeAsync(() => accion(t));
            Estado("Insertado en el editor de fórmula del panel. Revísalo y pulsa Aplicar en la celda.");
            if (ckCerrar.IsChecked == true) { await Task.Delay(150); Close(); }
        }

        /// <summary>Escribe el resultado directamente en la celda (con "=" si es una operación). Si la celda ya tenía otra cosa, pide confirmación.</summary>
        async Task InsertarEnCelda()
        {
            ef.TerminarCaptura();
            var t = Formulas.ConIgual(TextoFinal());
            if (string.IsNullOrWhiteSpace(t) || t.Trim() == "=") { Estado("No hay nada que insertar."); return; }
            if (ctx.InsertarEnCelda == null) { Estado("La ventana no se abrió desde una celda del metrado."); return; }
            var antes = ctx.ContenidoCelda == null ? "" : await ctx.ContenidoCelda() ?? "";
            if (antes.Trim().Length > 0 && antes.Trim() != t.Trim() &&
                MessageBox.Show(this, "La celda " + ctx.Celda + " tiene:\n\n" + antes + "\n\nSe reemplazará por:\n\n" + t, "Insertar en la celda",
                                MessageBoxButton.OKCancel, MessageBoxImage.Question) != MessageBoxResult.OK) return;
            var error = await ctx.InsertarEnCelda(t);
            if (error != null) { Estado("Excel no aceptó el texto: " + error); return; }
            Estado("Escrito en la celda " + ctx.Celda + ": " + t);
            if (ckCerrar.IsChecked == true) { await Task.Delay(150); Close(); }
        }

        async Task IrA(List<string> hs)
        {
            if (hs.Count == 0) { Estado("No hay objetos activos."); return; }
            if (!await HayCad()) { Estado("No hay conexión con AutoCAD."); return; }
            await Bloqueado.Pedir(async () =>
            {
                await LibroVmt.Cad.Ir(hs, true, dibujo);
                Estado(hs.Count + " objeto(s) seleccionados en AutoCAD.");
            }, s => Estado(s));
        }
    }
}
