// Panel lateral de Excel: la celda activa, su partida y avance, los objetos vinculados (doble clic = ir en AutoCAD),
// la regla por criterio, la fórmula con asistencia y la nota propia de VMT. Las secciones se pliegan para ocultar lo que no se usa.
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using VinculosMetrado;
using Excel = Microsoft.Office.Interop.Excel;
using UserControl = System.Windows.Controls.UserControl;
using TextBox = System.Windows.Controls.TextBox;
using Button = System.Windows.Controls.Button;
using ComboBox = System.Windows.Controls.ComboBox;
using ListBox = System.Windows.Controls.ListBox;
using Label = System.Windows.Controls.Label;
using Orientation = System.Windows.Controls.Orientation;
using HorizontalAlignment = System.Windows.HorizontalAlignment;
using Binding = System.Windows.Data.Binding;
using Cursors = System.Windows.Input.Cursors;
using KeyEventArgs = System.Windows.Input.KeyEventArgs;

namespace VinculosMetradoExcel
{
    /// <summary>Contenedor WinForms que Excel necesita para el panel de tareas; dentro va el panel WPF.</summary>
    [ComVisible(true)]
    [Guid("2E6C9D17-4B3A-4C8E-A1F5-7D0B9E3C6A28")]
    [InterfaceType(ComInterfaceType.InterfaceIsIDispatch)]
    public interface IPanelHost { }

    // ComDefaultInterface es necesario en .NET 8: sin él Excel responde "No se puede crear el control ActiveX".
    [ComVisible(true)]
    [Guid("6B1E3C52-8E0A-4F7D-9C2B-3A7D5E1F0C41")]
    [ProgId("VinculosMetradoExcel.Panel")]
    [ComDefaultInterface(typeof(IPanelHost))]
    [ClassInterface(ClassInterfaceType.None)]
    public class PanelHost : System.Windows.Forms.UserControl, IPanelHost
    {
        public readonly PanelVmt Panel;
        public PanelHost()
        {
            Panel = new PanelVmt();
            var eh = new System.Windows.Forms.Integration.ElementHost { Dock = System.Windows.Forms.DockStyle.Fill, Child = Panel };
            Controls.Add(eh);
        }
    }

    public sealed class FilaObjeto
    {
        public string Handle { get; set; } = "";
        public string Clase { get; set; } = "";
        public string Capa { get; set; } = "";
        public string Medida { get; set; } = "";
        public string Origen { get; set; } = "";   // "a mano", "criterio", ".2" o "celda"
        public bool AMano;
        public string Clave = "";                  // celda (o sub-celda) a la que pertenece la ficha
        public double? MedidaNum;
        public string TextoLeido = "";
        public bool Guardado;                      // datos de la ficha guardada en el libro (no leídos ahora del dibujo)
        public bool EsTextual;                     // MULTILEADER, MTEXT, TEXT, INSERT o cota con texto compuesto/sobreescrito
        public string Info { get; set; } = "";     // tooltip: texto del objeto y de dónde salen los datos
        public Action<FilaObjeto> AlCambiar;

        string valor = "", comentario = "", mostrado = "";
        /// <summary>
        /// Columna única Valor (VMX-09 / 0.6.0): en objetos textuales/compuestos muestra el valor recortado que va a la celda
        /// (numérico o texto, p. ej. 0.15 o 1/2") y en objetos geométricos simples muestra la medida (en vivo o guardada).
        /// </summary>
        public string Valor
        {
            get => Editable && valor.Length > 0 ? valor : mostrado;
            set
            {
                if (!Editable) return;                                // la medida sale de una propiedad geométrica pura
                var v = (value ?? "").Trim();
                if (v == mostrado && valor.Length == 0) return;      // salió de la caja sin cambiar la medida mostrada
                if (v == valor) return;
                valor = v;
                AlCambiar?.Invoke(this);
            }
        }
        /// <summary>Valor extraído escrito por el usuario o IA ("" = no hay).</summary>
        public string ValorExtraido => valor;
        public bool TieneExtraido => Editable && valor.Length > 0;
        /// <summary>Editable en objetos sin medida numérica O en objetos textuales/compuestos (MULTILEADER, MTEXT, cota sobreescrita).</summary>
        public bool Editable => MedidaNum == null || EsTextual;
        public bool SoloLectura => !Editable;
        /// <summary>Lo escrito era la misma medida: no se fija valor y la columna sigue al dibujo.</summary>
        public void SinExtraido() => valor = "";
        /// <summary>Comentario breve o texto completo original cuando Valor se recortó (editable).</summary>
        public string Comentario { get => comentario; set { var v = (value ?? "").Trim(); if (v == comentario) return; comentario = v; AlCambiar?.Invoke(this); } }
        public void PonerComentarioSilencioso(string c) => comentario = (c ?? "").Trim();
        public void Cargar(double? v, string vTxt, string c)
        {
            valor = v != null ? v.Value.ToString("0.###", CultureInfo.CurrentCulture) : (vTxt ?? "");
            comentario = c ?? "";
            mostrado = Medida ?? "";
        }
        /// <summary>Texto atenuado: el valor viene de lo guardado en el libro, no de una medida en vivo.</summary>
        public bool Atenuado => Guardado && valor.Length == 0;
        public string Estado { get; set; } = "";   // estado de revisión (VMX-08): ✔ aprobado, ↻ actualizado, ⚑ pendiente
    }

    public sealed class PanelVmt : UserControl
    {
        // ---------------- estado
        LibroVmt lv;
        string hojaSel = "";
        int fila, col;
        DatoXl dato;                         // dato elegido (de la celda activa)
        List<DatoXl> datosCelda = new List<DatoXl>();
        bool consolidado;                    // "Toda la celda": objetos de todas las sub-celdas juntos (y la regla de la celda entera)
        IEnumerable<DatoXl> SubCeldas => datosCelda.Where(d => d.Sub > 0);
        /// <summary>Datos que se miden y cuyos objetos se muestran: en vista consolidada, la celda entera y todas sus sub-celdas.</summary>
        List<DatoXl> DatosVista => dato == null ? new List<DatoXl>() : consolidado ? new[] { dato }.Concat(SubCeldas).Where(d => lv.Celda(d) != null || d == dato).Distinct().ToList() : new List<DatoXl> { dato };
        readonly List<string> manuales = new List<string>();
        readonly CheckBox ckReferencia = new CheckBox { Content = new TextBlock { Text = "Solo referencia: listado de objetos de la celda (no compara ni escribe)", TextWrapping = TextWrapping.Wrap }, Margin = new Thickness(0, 4, 0, 2) };
        bool cargando;
        string formulaOriginal = "";
        readonly DispatcherTimer espera = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(220) };
        int version;                          // para descartar mediciones de una celda anterior

        // ---------------- cabecera
        readonly TextBlock tCelda = new TextBlock { FontSize = 20, FontWeight = FontWeights.SemiBold };
        // 0.8.8: estado de revisión de la celda desde el panel, con los mismos seis botones de la ventana Revisión
        readonly StackPanel pRevision = new StackPanel { Margin = new Thickness(0, 2, 0, 0), Visibility = Visibility.Collapsed };
        // 0.9.0: el estado de revisión se muestra y se cambia en una sola lista desplegable, en la línea de la celda
        readonly Border cajaEstado = new Border { Margin = new Thickness(10, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center, Visibility = Visibility.Collapsed };
        readonly Border badge = new Border { CornerRadius = new CornerRadius(10), Padding = new Thickness(9, 2, 9, 2), Margin = new Thickness(10, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
        readonly TextBlock tBadge = new TextBlock { FontSize = 11.5, FontWeight = FontWeights.SemiBold, Foreground = Brushes.Black };
        readonly TextBlock tQue = new TextBlock { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 2, 0, 0) };
        readonly TextBlock tValores = new TextBlock { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 4, 0, 0) };
        readonly ComboBox cbSub = new ComboBox { Margin = new Thickness(0, 6, 0, 0), Visibility = Visibility.Collapsed, ToolTip = "La fórmula tiene varios números: elige cuál vincular" };
        readonly Border aviso = new Border { CornerRadius = new CornerRadius(6), Padding = new Thickness(8), Margin = new Thickness(0, 8, 0, 0), Visibility = Visibility.Collapsed };
        readonly TextBlock tAviso = new TextBlock { TextWrapping = TextWrapping.Wrap };
        readonly Border avisoDwg = new Border { CornerRadius = new CornerRadius(6), Padding = new Thickness(8), Margin = new Thickness(0, 0, 0, 8), Visibility = Visibility.Collapsed, BorderThickness = new Thickness(1) };
        readonly TextBlock tAvisoDwg = new TextBlock { TextWrapping = TextWrapping.Wrap };
        // aviso de elementos ocultos (HIDEOBJECTS / capa apagada / borrados) al ir a AutoCAD
        readonly Border avisoOcultos = new Border { CornerRadius = new CornerRadius(6), Padding = new Thickness(8), Margin = new Thickness(0, 0, 0, 8), Visibility = Visibility.Collapsed, BorderThickness = new Thickness(1), BorderBrush = new SolidColorBrush(Color.FromRgb(0xD9, 0x7A, 0x06)) };
        readonly TextBlock tAvisoOcultos = new TextBlock { TextWrapping = TextWrapping.Wrap, FontSize = 11.5 };
        readonly Button bMostrarOcultos = new Button { Content = "Mostrar ocultos / Encender capa", Margin = new Thickness(0, 6, 0, 0), HorizontalAlignment = HorizontalAlignment.Left };
        List<string> ultHandlesOcultos = new List<string>();
        string ultDwgOcultos = "";
        // aviso discreto post-pegado para transferir notas/vínculos tras Ctrl+C -> Ctrl+V
        readonly Border avisoCopia = new Border { CornerRadius = new CornerRadius(6), Padding = new Thickness(8), Margin = new Thickness(0, 0, 0, 8), Visibility = Visibility.Collapsed, BorderThickness = new Thickness(1) };
        readonly TextBlock tAvisoCopia = new TextBlock { TextWrapping = TextWrapping.Wrap, FontSize = 11.5 };
        CapturaMetadatos copiaPendiente;
        string copiaHojaDest = "";
        List<string> copiaRefsDest = new List<string>();
        bool comprobandoDwg;
        readonly Button bAviso = new Button { Margin = new Thickness(0, 6, 0, 0), HorizontalAlignment = HorizontalAlignment.Left };
        readonly System.Windows.Shapes.Ellipse punto = new System.Windows.Shapes.Ellipse { Width = 8, Height = 8, Margin = new Thickness(0, 0, 6, 0), VerticalAlignment = VerticalAlignment.Center };
        readonly ComboBox cbCad = new ComboBox { MinWidth = 160 };

        // ---------------- partida y avance
        readonly TextBlock tPartida = new TextBlock { TextWrapping = TextWrapping.Wrap, FontWeight = FontWeights.SemiBold };
        readonly BarraEstados barra = new BarraEstados(8) { Margin = new Thickness(0, 7, 0, 3) };          // avance por estado
        readonly TextBlock tProgreso = new TextBlock { FontSize = 11.5, TextWrapping = TextWrapping.Wrap };
        readonly TextBlock tEstadosPartida = new TextBlock { FontSize = 11.5, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 2) };
        readonly TextBlock tGruposPartida = new TextBlock { FontSize = 11, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 2, 0, 0) };
        readonly ComboBox cbAvance = new ComboBox { Width = 130 };

        // ---------------- objetos
        readonly ListView lvObjetos = new ListView { MaxHeight = 240, MinHeight = 60 };
        readonly ObservableCollection<FilaObjeto> objetos = new ObservableCollection<FilaObjeto>();
        readonly TextBlock tObjetos = new TextBlock { TextWrapping = TextWrapping.Wrap, FontSize = 11.5, Margin = new Thickness(0, 2, 0, 4) };
        Expander expObjetos;

        // ---------------- regla
        readonly ComboBox cbDwgRegla = new ComboBox { MinWidth = 170, ToolTip = "Dibujo DWG fuente para esta celda (vacío = DWG principal del libro, Multi-DWG)" };
        readonly TextBox edCapas = new TextBox(), edObjetos = new TextBox(), edFiltro = new TextBox(), edBloques = new TextBox(),
                         edTexto = new TextBox(), edRadio = new TextBox { Width = 60 }, edProp = new TextBox(), edFactor = new TextBox { Width = 60 },
                         edMotivo = new TextBox { TextWrapping = TextWrapping.Wrap, AcceptsReturn = true, MinHeight = 34 };
        readonly ComboBox edMedida = new ComboBox { Width = 120 };
        readonly TextBlock tRegla = new TextBlock { TextWrapping = TextWrapping.Wrap, FontSize = 11.5 };

        // ---------------- fórmula
        readonly TextBox edFormula = new TextBox { FontFamily = new FontFamily("Cascadia Mono, Consolas"), FontSize = 13, AcceptsReturn = false, TextWrapping = TextWrapping.Wrap, MinHeight = 30 };
        readonly Popup sugerencias = new Popup { Placement = PlacementMode.Bottom, StaysOpen = false, AllowsTransparency = true };
        readonly ListBox lbSugerencias = new ListBox { MaxHeight = 180, MinWidth = 200 };
        readonly TextBlock tSintaxis = new TextBlock { TextWrapping = TextWrapping.Wrap, FontSize = 11.5, Margin = new Thickness(0, 3, 0, 3) };
        readonly ListView lvExplicacion = new ListView { MaxHeight = 220 };
        Expander expFormula;

        // ---------------- pestañas, notas e índice
        readonly TabControl pestanas = new TabControl { Margin = new Thickness(6, 4, 6, 0) };
        // Focusable = false: al volver el foco al panel, WPF lo devolvía a la pestaña anterior y esa pestaña se volvía a elegir
        // (hacían falta dos clics para cambiar de pestaña después de moverse por las celdas).
        readonly TabItem tabCelda = new TabItem { Header = "Celda", Focusable = false }, tabNotas = new TabItem { Header = "Notas", Focusable = false },
                         tabIndice = new TabItem { Header = "Índice", Focusable = false };
        readonly VistaNotas vNotas = new VistaNotas();
        readonly VistaIndice vIndice = new VistaIndice();
        TabItem pestanaClic; DateTime horaClic;
        readonly TextBlock tNotasResumen = new TextBlock { TextWrapping = TextWrapping.Wrap, FontSize = 11.5, Margin = new Thickness(0, 0, 0, 4) };

        readonly TextBlock tEstado = new TextBlock { TextWrapping = TextWrapping.Wrap, FontSize = 11.5 };
        readonly StackPanel cuerpo = new StackPanel { Margin = new Thickness(10, 8, 10, 10) };

        public PanelVmt()
        {
            Resources.MergedDictionaries.Add(Vmx.Recursos);
            SetResourceReference(BackgroundProperty, "Fondo");
            SetResourceReference(ForegroundProperty, "Texto");
            FontFamily = new FontFamily("Segoe UI Variable Text, Segoe UI");
            FontSize = 12.5;
            Construir();
            espera.Tick += (a, b) => { espera.Stop(); Mostrar(); };
            Tema.Cambio += () => { if (dato != null || lv != null) MostrarCabecera(); };
        }

        // ============================================================ construcción

        void Construir()
        {
            var raiz = new DockPanel();
            var pie = new Border { Padding = new Thickness(10, 5, 10, 5), BorderThickness = new Thickness(0, 1, 0, 0), Child = tEstado };
            pie.SetResourceReference(Border.BackgroundProperty, "Superficie");
            pie.SetResourceReference(Border.BorderBrushProperty, "Borde");
            tEstado.SetResourceReference(TextBlock.ForegroundProperty, "Texto2");
            DockPanel.SetDock(pie, Dock.Bottom);
            raiz.Children.Add(pie);
            tabCelda.Content = new ScrollViewer { Content = cuerpo, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled };
            tabNotas.Content = vNotas;
            tabIndice.Content = vIndice;
            pestanas.Items.Add(tabCelda); pestanas.Items.Add(tabNotas); pestanas.Items.Add(tabIndice);
            // En el panel de tareas de Excel una pestaña de WPF solo cambia si recibe el foco del teclado, y tras hacer clic
            // en una celda Windows devuelve el foco a la última pestaña usada: el clic en las otras se perdía.
            // Se cambia con el propio clic, sin depender del foco.
            pestanas.AddHandler(UIElement.PreviewMouseLeftButtonDownEvent, new MouseButtonEventHandler((s, e) =>
            {
                for (var d = e.OriginalSource as DependencyObject; d != null && d != pestanas; d = d is Visual || d is System.Windows.Media.Media3D.Visual3D ? VisualTreeHelper.GetParent(d) : LogicalTreeHelper.GetParent(d))
                    if (d is TabItem ti) { if (ti.Parent == pestanas) { pestanaClic = ti; horaClic = DateTime.Now; if (!ti.IsSelected) pestanas.SelectedItem = ti; } break; }
            }), true);
            // si justo después del clic algo devuelve la pestaña anterior (el foco que Windows restaura), gana el clic
            pestanas.SelectionChanged += (s, e) =>
            {
                if (e.OriginalSource != pestanas || pestanaClic == null || pestanas.SelectedItem == pestanaClic) return;
                if ((DateTime.Now - horaClic).TotalMilliseconds > 600) { pestanaClic = null; return; }
                var t = pestanaClic;
                Dispatcher.BeginInvoke(new Action(() => { if (pestanas.SelectedItem != t) pestanas.SelectedItem = t; }), System.Windows.Threading.DispatcherPriority.Input);
            };
            vNotas.Estado = Estado; vIndice.Estado = Estado;
            vNotas.Cambio = () => { ResumenNotas(lv?.Nota(ClaveNota)); vIndice.MarcarSucio(); };
            raiz.Children.Add(pestanas);
            Content = raiz;

            // ---- conexión
            var con = new DockPanel { Margin = new Thickness(0, 0, 0, 8) };
            var bBuscar = Boton("↻", async () => await BuscarCad(), "Buscar AutoCAD / Civil 3D con el conector");
            DockPanel.SetDock(bBuscar, Dock.Right);
            con.Children.Add(bBuscar);
            punto.SetResourceReference(System.Windows.Shapes.Shape.FillProperty, "Apagado");
            con.Children.Add(punto);
            con.Children.Add(cbCad);
            cbCad.SelectionChanged += async (a, b) => { if (!cargando && cbCad.SelectedItem is ComboBoxItem it && it.Tag is int p && p != LibroVmt.Cad.Puerto) await Conectar(p); };
            cuerpo.Children.Add(con);

            // ---- aviso de dibujo distinto (VMX-07): no bloquea, solo protege lo guardado
            var ad = new StackPanel();
            ad.Children.Add(tAvisoDwg);
            var adb = new WrapPanel { Margin = new Thickness(0, 6, 0, 0) };
            adb.Children.Add(Boton("Usar este dibujo", async () =>
            {
                await Task.CompletedTask;
                Probar(() => { lv?.UsarDibujoActual(); Estado("Los vínculos del libro pasan a \"" + lv?.Proyecto.Dwg + "\"."); Mostrar(); });
            }, "Es el mismo dibujo renombrado o una nueva versión (Guardar como): los handles siguen valiendo y se actualizan las fichas", "Primario"));
            adb.Children.Add(Boton("Mantener el original", async () =>
            {
                await Task.CompletedTask;
                if (lv != null) lv.DwgIgnorado = System.IO.Path.GetFileName(LibroVmt.Cad.Dibujo ?? "");
                avisoDwg.Visibility = Visibility.Collapsed;
                Estado("Se mide en vivo, pero la información guardada de los objetos no se cambia mientras esté abierto este dibujo.");
            }, "Está abierto otro proyecto: solo ver lo guardado, sin sobrescribirlo"));
            ad.Children.Add(adb);
            avisoDwg.Child = ad;
            avisoDwg.SetResourceReference(Border.BackgroundProperty, "AcentoSuave");
            avisoDwg.BorderBrush = new SolidColorBrush(Color.FromRgb(0xD9, 0x7A, 0x06));
            cuerpo.Children.Add(avisoDwg);

            // ---- aviso de elementos ocultos al ir (HIDEOBJECTS / capa apagada / inutilizada / borrados)
            var ao = new StackPanel();
            ao.Children.Add(tAvisoOcultos);
            bMostrarOcultos.Click += async (a, b) =>
            {
                if (lv == null || ultHandlesOcultos.Count == 0) return;
                await Bloqueado.Pedir(async () =>
                {
                    var res = await lv.IrAObjetosMultiDwg(ultHandlesOcultos, ultDwgOcultos, true, true);
                    MostrarAvisoIr(res, ultHandlesOcultos, ultDwgOcultos);
                    if (res.Ok && !res.HayOcultos) Estado("Elementos ocultos mostrados y encuadrados en AutoCAD.");
                }, Estado);
            };
            var aob = new WrapPanel { Margin = new Thickness(0, 4, 0, 0) };
            aob.Children.Add(bMostrarOcultos);
            aob.Children.Add(Boton("Ocultar aviso", async () => { avisoOcultos.Visibility = Visibility.Collapsed; await Task.CompletedTask; }, null));
            ao.Children.Add(aob);
            avisoOcultos.Child = ao;
            avisoOcultos.SetResourceReference(Border.BackgroundProperty, "AcentoSuave");
            cuerpo.Children.Add(avisoOcultos);

            // ---- aviso discreto de copiado de metadatos (Ctrl+C -> Ctrl+V)
            var ac = new StackPanel();
            ac.Children.Add(tAvisoCopia);
            var acb = new WrapPanel { Margin = new Thickness(0, 6, 0, 0) };
            acb.Children.Add(Boton("Copiar todo", async () => { await Task.CompletedTask; AplicarCopiaPendiente(true, true); }, "Clona notas y vínculos CAD de la celda copiada", "Primario"));
            acb.Children.Add(Boton("Solo notas", async () => { await Task.CompletedTask; AplicarCopiaPendiente(true, false); }, "Clona únicamente las notas Markdown"));
            acb.Children.Add(Boton("Solo vínculos", async () => { await Task.CompletedTask; AplicarCopiaPendiente(false, true); }, "Clona únicamente las reglas y objetos CAD"));
            acb.Children.Add(Boton("×", async () => { await Task.CompletedTask; avisoCopia.Visibility = Visibility.Collapsed; copiaPendiente = null; CopiaMetadatos.LimpiarOrigenCopia(); }, "Descartar"));
            ac.Children.Add(acb);
            avisoCopia.Child = ac;
            avisoCopia.SetResourceReference(Border.BackgroundProperty, "AcentoSuave");
            avisoCopia.SetResourceReference(Border.BorderBrushProperty, "Acento");
            cuerpo.Children.Add(avisoCopia);

            // ---- cabecera de la celda
            var cab = Tarjeta();
            var sc = new StackPanel();
            var l1 = new DockPanel { LastChildFill = true };
            DockPanel.SetDock(tCelda, Dock.Left);
            l1.Children.Add(tCelda);
            badge.Child = tBadge;
            badge.HorizontalAlignment = HorizontalAlignment.Left;
            DockPanel.SetDock(badge, Dock.Left);
            l1.Children.Add(badge);
            l1.Children.Add(cajaEstado);
            sc.Children.Add(l1);
            tQue.SetResourceReference(TextBlock.ForegroundProperty, "Texto2");
            sc.Children.Add(tQue);
            sc.Children.Add(tValores);
            sc.Children.Add(cbSub);
            cbSub.SelectionChanged += (a, b) => { if (!cargando && cbSub.SelectedItem is ComboBoxItem it && it.Tag is DatoXl d) { dato = d; consolidado = cbSub.SelectedIndex == 0 && d.Sub == 0; MostrarDato(); } };
            var av = new StackPanel();
            av.Children.Add(tAviso);
            av.Children.Add(bAviso);
            aviso.Child = av;
            aviso.SetResourceReference(Border.BackgroundProperty, "AcentoSuave");
            sc.Children.Add(aviso);
            sc.Children.Add(pRevision);
            var acc = new WrapPanel { Margin = new Thickness(0, 8, 0, 0) };
            acc.Children.Add(Boton("◎ Ir a objetos", async () => await IrA(null), "Selecciona y encuadra en AutoCAD los objetos de la celda", "Primario"));
            acc.Children.Add(Boton("Medir", async () => await MedirCelda(true), "Mide la celda en el dibujo"));
            acc.Children.Add(Boton("✎ Escribir medido", async () => await EscribirCelda(), "Escribe en la celda el valor medido (con respaldo del archivo)"));
            sc.Children.Add(acc);
            cab.Child = sc;
            cuerpo.Children.Add(cab);

            // ---- partida y avance
            var sp = new StackPanel();
            sp.Children.Add(tPartida);
            sp.Children.Add(barra);
            tEstadosPartida.SetResourceReference(TextBlock.ForegroundProperty, "Texto2");
            sp.Children.Add(tEstadosPartida);
            tProgreso.SetResourceReference(TextBlock.ForegroundProperty, "Texto2");
            sp.Children.Add(tProgreso);
            tGruposPartida.SetResourceReference(TextBlock.ForegroundProperty, "Texto2");
            sp.Children.Add(tGruposPartida);
            var fa = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 6, 0, 0) };
            fa.Children.Add(new TextBlock { Text = "Avance", VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 8, 0), Opacity = 0.8 });
            foreach (var e in EstadosAvance.Todos) cbAvance.Items.Add(e);
            cbAvance.SelectionChanged += (a, b) => { if (!cargando && cbAvance.SelectedItem is string e && dato?.Partida != null) Probar(() => { lv.PonerAvance(dato.Partida, e); Estado("Avance de " + lv.EtiquetaPartida(dato.Partida) + ": " + e + " (guardado en el libro)."); vIndice.MarcarSucio(); }); };
            fa.Children.Add(cbAvance);
            sp.Children.Add(fa);
            var ba = new WrapPanel { Margin = new Thickness(0, 6, 0, 0) };
            ba.Children.Add(Boton("Medir partida", async () => await Complemento.MedirPartida(), "Mide en el dibujo las celdas de la partida que tienen objetos"));
            sp.Children.Add(ba);
            Agregar(Seccion("Partida y avance", sp, true));

            // ---- objetos vinculados
            var so = new StackPanel();
            tObjetos.SetResourceReference(TextBlock.ForegroundProperty, "Texto2");
            so.Children.Add(tObjetos);
            var gvO = new GridView();
            gvO.Columns.Add(Col("", "Estado", 22));
            gvO.Columns.Add(Col("Handle", "Handle", 58));
            gvO.Columns.Add(Col("Objeto", "Clase", 84));
            gvO.Columns.Add(ColEditable("Valor", "Valor", 60, "Medida del objeto. Si no sale de una propiedad, puedes escribir otro valor; vacío + Enter lo quita."));
            gvO.Columns.Add(ColEditable("Comentario", "Comentario", 150, "Nota breve que distingue este objeto (gancho izq., mín=1.3 máx=5.0…). Enter guarda."));
            gvO.Columns.Add(Col("Capa", "Capa", 84));
            gvO.Columns.Add(Col("", "Origen", 48));
            lvObjetos.View = gvO;
            lvObjetos.ItemsSource = objetos;
            lvObjetos.SelectionMode = SelectionMode.Extended;
            var estO = new Style(typeof(ListViewItem), (Style)Resources[typeof(ListViewItem)] ?? (Style)Vmx.Recursos[typeof(ListViewItem)]);
            estO.Setters.Add(new Setter(ToolTipProperty, new Binding("Info")));
            lvObjetos.ItemContainerStyle = estO;
            lvObjetos.MouseDoubleClick += async (a, b) => { if (EnCaja(b.OriginalSource)) return; if (lvObjetos.SelectedItem is FilaObjeto o) await IrA(new List<string> { o.Handle }); };
            lvObjetos.KeyDown += async (a, b) =>
            {
                if (EnCaja(b.OriginalSource)) return;     // escribiendo un valor o comentario
                if (b.Key == Key.Enter && lvObjetos.SelectedItems.Count > 0) await IrA(lvObjetos.SelectedItems.OfType<FilaObjeto>().Select(o => o.Handle).ToList());
                if (b.Key == Key.Delete) QuitarManuales();
            };
            var mo = new ContextMenu();
            mo.Items.Add(Item("Ir a los elegidos en AutoCAD", async () => await IrA(lvObjetos.SelectedItems.OfType<FilaObjeto>().Select(o => o.Handle).ToList())));
            mo.Items.Add(Item("Quitar de la celda (solo los elegidos a mano)", async () => { QuitarManuales(); await Task.CompletedTask; }));
            mo.Items.Add(Item("Borrar valor y comentario de los elegidos", async () => { foreach (var o in lvObjetos.SelectedItems.OfType<FilaObjeto>().ToList()) { o.Valor = ""; o.Comentario = ""; } lvObjetos.Items.Refresh(); await Task.CompletedTask; }));
            var mEst = new MenuItem { Header = "Estado de revisión de los elegidos" };
            foreach (var (txt, estRev) in new[] { ("✔ Aprobado", Revision.Aprobado), ("⚑ Pendiente", Revision.Pendiente), ("↻ Actualizado (ya está en el Excel)", Revision.Actualizado), ("Quitar la marca", "") })
                mEst.Items.Add(Item(txt, async () => { MarcarElegidos(estRev); await Task.CompletedTask; }));
            mo.Items.Add(mEst);
            mo.Items.Add(Item("Copiar handles", async () => { System.Windows.Clipboard.SetText(string.Join(" ", lvObjetos.SelectedItems.OfType<FilaObjeto>().Select(o => o.Handle))); await Task.CompletedTask; }));
            lvObjetos.ContextMenu = mo;
            so.Children.Add(lvObjetos);
            var bo = new WrapPanel { Margin = new Thickness(0, 6, 0, 0) };
            bo.Children.Add(Boton("Designar en AutoCAD…", async () => await Designar(), "Elige en AutoCAD los objetos fuente de esta celda (se guardan sus marcas)", "Primario"));
            bo.Children.Add(Boton("+ selección", async () => await AgregarSeleccion(), "Agrega lo que ya está seleccionado en AutoCAD"));
            bo.Children.Add(Boton("Ir a todos", async () => await IrA(null), null));
            bo.Children.Add(Boton("Procesar…", async () => { Complemento.Accion("procesar"); await Task.CompletedTask; }, "Valores de los objetos y fórmula final"));
            so.Children.Add(bo);
            if (!Vmx.Pref.CriteriosRegla) so.Children.Add(BloqueRegla());
            expObjetos = Seccion("Objetos vinculados", so, true);
            expObjetos.Expanded += async (a, b) => await MedirCelda(false);
            Agregar(expObjetos);

            // ---- regla por criterio (desactivada desde la 0.8.0: Configuración › Criterios de regla)
            if (!Vmx.Pref.CriteriosRegla) { ConstruirFormula(); return; }
            var sr = new StackPanel();
            tRegla.SetResourceReference(TextBlock.ForegroundProperty, "Texto2");
            sr.Children.Add(tRegla);
            // selector de dibujo fuente (Multi-DWG)
            var fd = new DockPanel { Margin = new Thickness(0, 0, 0, 4) };
            var bAddDwg = Boton("+ DWG…", async () => { await Task.CompletedTask; AgregarFuenteDwg(); }, "Registrar otro archivo DWG en este libro (Multi-DWG)");
            DockPanel.SetDock(bAddDwg, Dock.Right);
            fd.Children.Add(bAddDwg);
            fd.Children.Add(cbDwgRegla);
            sr.Children.Add(Campo("Dibujo fuente (Multi-DWG)", fd, "Vacío = DWG principal del libro; elige otro DWG para vínculos entre distintos planos"));
            sr.Children.Add(Campo("Capas", edCapas, "Patrones: *-EXC*, 3D-0?-ZAP*, !*TXT*  (coma = o, ! = excepto)"));
            sr.Children.Add(Campo("Objetos (clases DXF)", edObjetos, "DIMENSION, MULTILEADER, INSERT, LWPOLYLINE, HATCH, 3DSOLID, AECC_*  (vacío = todos)"));
            sr.Children.Add(Campo("Filtro por propiedad", edFiltro, "TIPO=ZAP* ; Medicion>0.5 ; EstiloCota!=*ISO*"));
            sr.Children.Add(Campo("Bloques", edBloques, "Nombre de bloque, con patrones"));
            var tc = new Grid();
            tc.ColumnDefinitions.Add(new ColumnDefinition());
            tc.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var c1 = Campo("Texto cercano", edTexto, "Solo objetos con un texto que cumpla el patrón cerca (ESTRIBO*)");
            var c2 = Campo("Radio (m)", edRadio, "Vacío = el del proyecto");
            Grid.SetColumn(c2, 1);
            tc.Children.Add(c1); tc.Children.Add(c2);
            sr.Children.Add(tc);
            foreach (Medida m in Enum.GetValues(typeof(Medida))) edMedida.Items.Add(new ComboBoxItem { Content = Nombres.De(m), Tag = m });
            var mf = new WrapPanel();
            mf.Children.Add(Campo("Medida", edMedida, null));
            mf.Children.Add(Campo("× Factor", edFactor, "N° de veces, 2 caras…"));
            sr.Children.Add(mf);
            sr.Children.Add(Campo("Propiedad / atributo", edProp, "Para la medida Propiedad: Medicion, atributo LARGO, propiedad de Civil 3D…"));
            sr.Children.Add(Campo("Motivo / nota de la regla", edMotivo, null));
            ckReferencia.ToolTip = "Para fórmulas complejas (varios términos, restas, funciones o referencias): la regla solo lista los objetos de sustento de la celda; no se compara su suma con el Excel ni se escribe.";
            sr.Children.Add(ckReferencia);
            var br = new WrapPanel { Margin = new Thickness(0, 6, 0, 0) };
            br.Children.Add(Boton("Guardar propuesta", async () => { await Task.CompletedTask; GuardarRegla(EstadoRegla.Propuesta); }, null));
            br.Children.Add(Boton("✔ Confirmar", async () => { await Task.CompletedTask; GuardarRegla(EstadoRegla.Confirmada); }, "Solo las confirmadas se escriben en el Excel", "Primario"));
            br.Children.Add(Boton("Quitar regla", async () => { await Task.CompletedTask; Probar(() => { if (dato != null && lv.QuitarRegla(dato)) { Estado("Regla quitada."); MostrarDato(); } }); }, null));
            sr.Children.Add(br);
            Agregar(Seccion("Criterio de la regla", sr, false));
            ConstruirFormula();
        }

        /// <summary>Con los criterios desactivados: estado de la regla de la celda, dibujo fuente, «solo referencia», Confirmar y Quitar,
        /// dentro de «Objetos vinculados» (los objetos se eligen a mano).</summary>
        UIElement BloqueRegla()
        {
            var sr = new StackPanel { Margin = new Thickness(0, 10, 0, 0) };
            var sep = new Border { Height = 1, Margin = new Thickness(0, 0, 0, 8) };
            sep.SetResourceReference(Border.BackgroundProperty, "Borde");
            sr.Children.Add(sep);
            tRegla.SetResourceReference(TextBlock.ForegroundProperty, "Texto2");
            sr.Children.Add(tRegla);
            var fd = new DockPanel { Margin = new Thickness(0, 4, 0, 4) };
            var bAddDwg = Boton("+ DWG…", async () => { await Task.CompletedTask; AgregarFuenteDwg(); }, "Registrar otro archivo DWG en este libro (Multi-DWG)");
            DockPanel.SetDock(bAddDwg, Dock.Right);
            fd.Children.Add(bAddDwg);
            fd.Children.Add(cbDwgRegla);
            sr.Children.Add(Campo("Dibujo fuente", fd, "Vacío = DWG principal del libro; elige otro DWG si los objetos están en otro plano"));
            var br = new WrapPanel { Margin = new Thickness(0, 6, 0, 0) };
            br.Children.Add(Boton("Quitar todos los objetos", async () => { await Task.CompletedTask; Probar(() => { if (dato != null && lv.QuitarRegla(dato)) { Estado("Objetos quitados de la celda."); MostrarDato(); } }); }, "Quita de esta celda todos sus objetos vinculados"));
            sr.Children.Add(br);
            return sr;
        }

        void ConstruirFormula()
        {
            // ---- fórmula con asistencia
            var sf = new StackPanel();
            var ayudaF = new TextBlock { Text = "Escribe como en Excel. Tab o Enter insertan la función sugerida.", TextWrapping = TextWrapping.Wrap, FontSize = 11.5, Margin = new Thickness(0, 0, 0, 4) };
            ayudaF.SetResourceReference(TextBlock.ForegroundProperty, "Texto2");
            sf.Children.Add(ayudaF);
            sf.Children.Add(edFormula);
            lbSugerencias.SetResourceReference(BackgroundProperty, "Superficie");
            var bsug = new Border { Child = lbSugerencias, CornerRadius = new CornerRadius(6), BorderThickness = new Thickness(1), Padding = new Thickness(2) };
            bsug.SetResourceReference(Border.BackgroundProperty, "Superficie");
            bsug.SetResourceReference(Border.BorderBrushProperty, "Borde");
            sugerencias.Child = bsug;
            sugerencias.PlacementTarget = edFormula;
            lbSugerencias.MouseDoubleClick += (a, b) => InsertarSugerencia();
            edFormula.TextChanged += (a, b) => { if (!cargando) { ActualizarSugerencias(); ExplicarFormula(); } };
            edFormula.PreviewKeyDown += TeclaFormula;
            tSintaxis.SetResourceReference(TextBlock.ForegroundProperty, "Acento");
            sf.Children.Add(tSintaxis);

            var gvE = new GridView();
            gvE.Columns.Add(Col("Ref.", "Ref", 52));
            gvE.Columns.Add(Col("Valor", "Valor", 62));
            gvE.Columns.Add(Col("Qué es", "Que", 140));
            gvE.Columns.Add(Col("Vínculo", "Vinculo", 90));
            lvExplicacion.View = gvE;
            var est = new Style(typeof(ListViewItem), (Style)Resources[typeof(ListViewItem)] ?? (Style)Vmx.Recursos[typeof(ListViewItem)]);
            var t1 = new DataTrigger { Binding = new Binding("Aviso"), Value = true };
            t1.Setters.Add(new Setter(ForegroundProperty, new SolidColorBrush(Color.FromRgb(0xD9, 0x7A, 0x06))));
            est.Triggers.Add(t1);
            lvExplicacion.ItemContainerStyle = est;
            sf.Children.Add(lvExplicacion);
            var bfa = new WrapPanel { Margin = new Thickness(0, 6, 0, 0) };
            bfa.Children.Add(Boton("Aplicar en la celda", async () => await AplicarFormula(), "Escribe la fórmula en la celda (Excel la valida)", "Primario"));
            bfa.Children.Add(Boton("Editor avanzado…", async () => { Complemento.Accion("procesar"); await Task.CompletedTask; }, "Funciones, objetos y celdas de Excel en la ventana Procesar"));
            bfa.Children.Add(Boton("Deshacer cambios", async () => { cargando = true; edFormula.Text = formulaOriginal; cargando = false; ExplicarFormula(); await Task.CompletedTask; }, null));
            sf.Children.Add(bfa);
            expFormula = Seccion("Fórmula con asistencia", sf, true);
            Agregar(expFormula);
        }

        // ------------------------------------------------------------ piezas de UI

        static Border Tarjeta()
        {
            var b = new Border { CornerRadius = new CornerRadius(10), BorderThickness = new Thickness(1), Padding = new Thickness(12), Margin = new Thickness(0, 0, 0, 8) };
            b.SetResourceReference(Border.BackgroundProperty, "Superficie");
            b.SetResourceReference(Border.BorderBrushProperty, "Borde");
            return b;
        }

        static Expander Seccion(string titulo, UIElement contenido, bool abierta)
        {
            var h = new TextBlock { Text = titulo, FontWeight = FontWeights.SemiBold, FontSize = 13 };
            var b = Tarjeta();
            b.Padding = new Thickness(10, 6, 10, 10);
            var e = new Expander { Header = h, Content = new Border { Child = contenido, Padding = new Thickness(0, 4, 0, 0) }, IsExpanded = abierta };
            b.Child = e;
            e.Tag = b;
            return e;
        }

        void Agregar(Expander e) => cuerpo.Children.Add((Border)e.Tag);

        Button Boton(string t, Func<Task> f, string tip, string estilo = null)
        {
            var b = new Button { Content = t, ToolTip = tip, Padding = new Thickness(10, 3, 10, 3) };
            if (estilo != null) b.SetResourceReference(StyleProperty, estilo);
            b.Click += async (a, e) => await Accion(f);
            return b;
        }

        MenuItem Item(string t, Func<Task> f) { var m = new MenuItem { Header = t }; m.Click += async (a, b) => await Accion(f); return m; }

        static GridViewColumn Col(string h, string p, double w) => new GridViewColumn { Header = h, DisplayMemberBinding = new Binding(p), Width = w };

        /// <summary>Columna con una caja de texto: se guarda al pulsar Enter o al salir de la caja.</summary>
        static GridViewColumn ColEditable(string h, string p, double w, string tip)
        {
            var fe = new FrameworkElementFactory(typeof(TextBox));
            // estilo propio: los colores salen del tema (en modo nocturno el texto por defecto de un TextBox es negro y no se veía)
            var st = new Style(typeof(TextBox));
            st.Setters.Add(new Setter(Control.ForegroundProperty, new DynamicResourceExtension("Texto")));
            st.Setters.Add(new Setter(TextBoxBase.CaretBrushProperty, new DynamicResourceExtension("Texto")));
            st.Setters.Add(new Setter(Control.BorderBrushProperty, new DynamicResourceExtension("Borde")));
            if (p == "Valor")
            {   // lo guardado (sin medida en vivo) se ve en gris y cursiva
                var dt = new DataTrigger { Binding = new Binding("Atenuado"), Value = true };
                dt.Setters.Add(new Setter(Control.FontStyleProperty, FontStyles.Italic));
                dt.Setters.Add(new Setter(Control.ForegroundProperty, new DynamicResourceExtension("Texto2")));
                st.Triggers.Add(dt);
                var dt2 = new DataTrigger { Binding = new Binding("TieneExtraido"), Value = true };
                dt2.Setters.Add(new Setter(Control.FontWeightProperty, FontWeights.SemiBold));
                st.Triggers.Add(dt2);
                var dt3 = new DataTrigger { Binding = new Binding("SoloLectura"), Value = true };   // medida de una propiedad: sin caja de edición
                dt3.Setters.Add(new Setter(TextBoxBase.IsReadOnlyProperty, true));
                dt3.Setters.Add(new Setter(Control.BorderThicknessProperty, new Thickness(0)));
                dt3.Setters.Add(new Setter(Control.BackgroundProperty, Brushes.Transparent));
                dt3.Setters.Add(new Setter(UIElement.FocusableProperty, false));
                st.Triggers.Add(dt3);
            }
            fe.SetValue(FrameworkElement.StyleProperty, st);
            fe.SetBinding(TextBox.TextProperty, new Binding(p) { Mode = BindingMode.TwoWay, UpdateSourceTrigger = UpdateSourceTrigger.LostFocus });
            fe.SetValue(FrameworkElement.MinWidthProperty, Math.Max(20, w - 14));
            fe.SetValue(Control.BorderThicknessProperty, new Thickness(0, 0, 0, 1));
            fe.SetValue(Control.BackgroundProperty, Brushes.Transparent);
            fe.SetValue(Control.PaddingProperty, new Thickness(1, 0, 1, 0));
            fe.SetValue(FrameworkElement.ToolTipProperty, tip);
            fe.AddHandler(UIElement.KeyDownEvent, new KeyEventHandler((s, e) =>
            {
                if (e.Key != Key.Enter || !(s is TextBox tb)) return;
                tb.GetBindingExpression(TextBox.TextProperty)?.UpdateSource();
                e.Handled = true;
            }));
            return new GridViewColumn { Header = h, Width = w, CellTemplate = new DataTemplate { VisualTree = fe } };
        }

        /// <summary>El evento viene de una caja de texto de la lista (escribiendo valor o comentario).</summary>
        static bool EnCaja(object origen)
        {
            for (var d = origen as DependencyObject; d != null; d = d is Visual || d is System.Windows.Media.Media3D.Visual3D ? VisualTreeHelper.GetParent(d) : LogicalTreeHelper.GetParent(d))
            {
                if (d is TextBox) return true;
                if (d is ListViewItem || d is ListView) return false;
            }
            return false;
        }

        static FrameworkElement Campo(string t, FrameworkElement c, string tip)
        {
            var sp = new StackPanel { Margin = new Thickness(0, 0, 6, 4) };
            var l = new TextBlock { Text = t, Margin = new Thickness(0, 2, 0, 2), FontSize = 11.5 };
            l.SetResourceReference(TextBlock.ForegroundProperty, "Texto2");
            sp.Children.Add(l);
            c.ToolTip = tip;
            sp.Children.Add(c);
            return sp;
        }

        void Estado(string t) => tEstado.Text = t;

        void Probar(Action a)
        {
            try { a(); }
            catch (Exception ex) { Registro.Log(ex.ToString()); Estado("⚠ " + ex.Message); }
        }

        async Task Accion(Func<Task> f)
        {
            if (!(System.Threading.SynchronizationContext.Current is DispatcherSynchronizationContext))
            {
                // llamado desde un evento de Excel: seguir en el hilo de la interfaz para que los await vuelvan aquí
                await Dispatcher.InvokeAsync(() => Accion(f)).Task.Unwrap();
                return;
            }
            Cursor = Cursors.Wait;
            try { await f(); }
            catch (Exception ex) { Registro.Log(ex.ToString()); Estado("⚠ " + ex.Message); }
            finally { Cursor = null; }
        }

        static Brush Pincel(EstadoDato e)
        {
            try { return (Brush)new BrushConverter().ConvertFromString(Comparar.Hex(e)); } catch { return Brushes.LightGray; }
        }

        // ============================================================ selección de Excel

        /// <summary>Lo llama el complemento cuando cambia la selección (espera un instante para no medir en cada movimiento).</summary>
        public void AlSeleccionar()
        {
            espera.Stop();
            espera.Start();
        }

        public void AlActivar()
        {
            ActualizarConexion();
            if (cbCad.Items.Count == 0) _ = Accion(BuscarCad);
            Mostrar();
        }

        /// <summary>Si el panel no muestra la celda activa de Excel (p. ej. estaba oculto), la carga. Así lo que llega de AutoCAD va a la celda activa.</summary>
        public void AsegurarCeldaActiva()
        {
            try
            {
                var c = Vmx.App.ActiveCell;
                if (c == null) return;
                var ws = (Excel.Worksheet)c.Worksheet;
                var lvAct = Vmx.Libro((Excel.Workbook)ws.Parent);
                espera.Stop();
                if (lvAct != lv || c.Row != fila || c.Column != col || !string.Equals(ws.Name, hojaSel, StringComparison.OrdinalIgnoreCase)) Mostrar();
            }
            catch { }
        }

        /// <summary>Lee la celda activa y llena todas las secciones.</summary>
        public void Mostrar()
        {
            version++;
            Excel.Range celda;
            Excel.Worksheet ws;
            try
            {
                celda = Vmx.App.ActiveCell;
                if (celda == null) return;
                ws = (Excel.Worksheet)celda.Worksheet;
                lv = Vmx.Libro((Excel.Workbook)ws.Parent);
            }
            catch { return; }
            hojaSel = ws.Name;
            fila = celda.Row; col = celda.Column;
            tCelda.Text = RefXl.Ref(fila, col);
            dato = null;
            consolidado = false;
            datosCelda = new List<DatoXl>();
            aviso.Visibility = Visibility.Collapsed;

            if (!lv.Analizado)
            {
                MostrarAviso("Este libro aún no se ha analizado. VMT necesita detectar las partidas y las columnas de medida.", "Analizar hoja", () => Complemento.Accion("analizar"));
            }
            else if (!string.Equals(hojaSel, lv.Hoja, StringComparison.OrdinalIgnoreCase))
            {
                MostrarAviso("La hoja analizada es \"" + lv.Hoja + "\". En esta hoja puedes usar la fórmula y la nota.", "Analizar esta hoja", () => Complemento.Accion("analizar"));
            }
            else
            {
                var baseClave = lv.Hoja + "!" + RefXl.Ref(fila, col);
                datosCelda = lv.DatosEn(fila, col);
                // un dato de la celda entera sin regla junto a sub-celdas (p. ej. creado por una nota) no debe tapar sus reglas
                if (datosCelda.Any(d => d.Sub > 0)) datosCelda = datosCelda.Where(d => d.Sub > 0 || lv.Celda(d) != null).ToList();
                // fórmula con referencias (=18.89-0.05*2+2*C405): sus números escritos se ofrecen como sub-celdas
                if (datosCelda.Count == 0) datosCelda = SubCeldasConReferencias(celda, baseClave);
                var entera = datosCelda.FirstOrDefault(d => d.Sub == 0) ?? lv.DatoPorClave(baseClave, false);
                if (datosCelda.Any(d => d.Sub > 0))
                {   // varias sub-celdas: de entrada se ve toda la celda, con los objetos de todas juntos
                    dato = entera;
                    consolidado = dato != null;
                }
                else dato = datosCelda.FirstOrDefault() ?? entera;
                var refrescar = datosCelda.ToList();
                if (dato != null && !refrescar.Contains(dato)) refrescar.Add(dato);
                lv.RefrescarValores(refrescar);
            }
            cargando = true;
            cbSub.Items.Clear();
            if (datosCelda.Any(d => d.Sub > 0) && dato != null)
            {
                var cul = CultureInfo.CurrentCulture;
                cbSub.Items.Add(new ComboBoxItem { Content = "Toda la celda: objetos de los " + SubCeldas.Count() + " números juntos", Tag = dato });
                foreach (var d in SubCeldas) cbSub.Items.Add(new ComboBoxItem { Content = "Número " + d.Sub + " de la fórmula: " + d.Valor.ToString("0.###", cul) + (lv.Celda(d) != null ? "  · con regla" : ""), Tag = d });
                cbSub.SelectedIndex = 0;
                cbSub.Visibility = Visibility.Visible;
            }
            else cbSub.Visibility = Visibility.Collapsed;
            cargando = false;

            MostrarDato();
            CargarFormula(celda);
            CargarNotas();
            MostrarAvisoDwg();
        }

        /// <summary>Si AutoCAD tiene abierto otro DWG que el de los vínculos del libro, lo dice y comprueba unos handles.</summary>
        void MostrarAvisoDwg()
        {
            var abierto = System.IO.Path.GetFileName(LibroVmt.Cad.Dibujo ?? "");
            if (lv == null || !LibroVmt.Cad.Conectado || lv.DwgCoincide || string.Equals(lv.DwgIgnorado, abierto, StringComparison.OrdinalIgnoreCase))
            {
                avisoDwg.Visibility = Visibility.Collapsed;
                return;
            }
            bool comprobado = string.Equals(lv.ComprobadoPara, abierto, StringComparison.OrdinalIgnoreCase);
            tAvisoDwg.Text = "AutoCAD tiene abierto \"" + abierto + "\", pero los vínculos de este libro son de \"" + lv.Proyecto.Dwg + "\". " +
                             "Se mide en vivo, pero la información guardada de los objetos no se cambia hasta que elijas." +
                             (comprobado ? (string.IsNullOrEmpty(lv.ComprobacionDwg) ? "" : "\n" + lv.ComprobacionDwg) : "\nComprobando objetos…");
            avisoDwg.Visibility = Visibility.Visible;
            if (!comprobado && !comprobandoDwg) _ = ComprobarDwg();
        }

        async Task ComprobarDwg()
        {
            comprobandoDwg = true;
            try { await lv.ComprobarDibujo(); }
            catch (Exception ex) { lv.ComprobacionDwg = ""; lv.ComprobadoPara = System.IO.Path.GetFileName(LibroVmt.Cad.Dibujo ?? ""); Registro.Log("comprobar dibujo: " + ex.Message); }
            finally { comprobandoDwg = false; }
            MostrarAvisoDwg();
        }

        /// <summary>Sub-celdas de una fórmula que mezcla números escritos con referencias (sin crearlas en el libro hasta que tengan regla).</summary>
        List<DatoXl> SubCeldasConReferencias(Excel.Range celda, string baseClave)
        {
            var res = new List<DatoXl>();
            try
            {
                var f = celda.Formula as string;
                if (string.IsNullOrEmpty(f) || !f.StartsWith("=") || Analizador.Literales(f) != null) return res;   // sin fórmula o sin referencias
                var lits = Analizador.Literales(f, true);
                if (lits == null || lits.Count < 2) return res;
                for (int i = 1; i <= lits.Count; i++)
                {
                    var d = lv.DatoPorClave(baseClave + "." + i.ToString(CultureInfo.InvariantCulture), false);
                    if (d != null) res.Add(d);
                }
            }
            catch { }
            return res;
        }

        void MostrarAviso(string texto, string boton, Action accion)
        {
            tAviso.Text = texto;
            bAviso.Content = boton;
            bAviso.Visibility = boton == null ? Visibility.Collapsed : Visibility.Visible;
            bAviso.Click -= AvisoClick;
            avisoAccion = accion;
            bAviso.Click += AvisoClick;
            aviso.Visibility = Visibility.Visible;
        }

        Action avisoAccion;
        void AvisoClick(object s, RoutedEventArgs e) => avisoAccion?.Invoke();

        void MostrarDato()
        {
            MostrarPartida();
            CargarRegla();            // antes que la cabecera, que cuenta los objetos elegidos de esta celda
            MostrarCabecera();
            MostrarObjetos();
            bool tieneRegla = dato != null && DatosVista.Any(d => lv.Celda(d) != null);
            if (tieneRegla && LibroVmt.Cad.Conectado)
            {
                if (Vmx.Pref.MedirAlSeleccionar) _ = Accion(() => MedirCelda(false));
                else
                {
                    if (objetos.Any(o => o.Valor.Length == 0)) _ = Accion(() => MedirSiFalta());
                    if (Vmx.Pref.ResaltarEnCad) _ = Accion(() => ResaltarActual(HandlesVista()));
                    if (Vmx.Pref.IrAlSeleccionar) _ = Accion(() => IrA(null, false));
                }
            }
            else if (dato != null && Vmx.Pref.ResaltarEnCad && LibroVmt.Cad.Conectado) _ = Accion(() => ResaltarActual(new List<string>()));
        }

        public void MostrarCabecera()
        {
            var cul = CultureInfo.CurrentCulture;
            if (dato == null)
            {
                tQue.Text = lv != null && lv.Analizado && string.Equals(hojaSel, lv.Hoja, StringComparison.OrdinalIgnoreCase)
                    ? (lv.PartidaDe(fila) is PartidaXl p ? p.Codigo + " · " + p.Nombre : "Fuera de las partidas")
                    : hojaSel;
                tValores.Text = "";
                badge.Visibility = Visibility.Collapsed;
                pRevision.Visibility = Visibility.Collapsed;
                cajaEstado.Visibility = Visibility.Collapsed;
                return;
            }
            if (consolidado) { CabeceraConsolidada(); return; }
            tCelda.Text = dato.Etiqueta;
            tQue.Text = (dato.Partida?.Codigo ?? "—") + " · " + (string.IsNullOrWhiteSpace(dato.Descripcion) ? "—" : dato.Descripcion) + " · " +
                        (string.IsNullOrWhiteSpace(dato.Encabezado) ? "—" : dato.Encabezado) + (string.IsNullOrEmpty(dato.Unidad) ? "" : " (" + dato.Unidad + ")");
            var est = lv.Estado(dato);
            PonerEstadoRevision();
            var s = "Excel " + dato.Valor.ToString("0.###", cul);
            if (lv.Resultados.TryGetValue(dato.Clave, out var r))
            {
                s += "   ·   Medido " + (r.Valor?.ToString("0.###", cul) ?? "—");
                if (r.Valor != null) s += "   ·   Dif " + (r.Valor.Value - dato.Valor).ToString("+0.###;-0.###;0", cul);
                if (r.Avisos.Count > 0) s += "\n" + string.Join(" ", r.Avisos);
            }
            tValores.Text = s;
        }

        /// <summary>La etiqueta de la cabecera muestra el estado de revisión de la celda (el de la ventana Revisión), no el de su regla.</summary>
        void PonerEstadoRevision()
        {
            var kb = VentanaRevision.ClaveBase(dato.Clave);
            var it = lv.Internos.GruposRevision.SelectMany(g => g.Items)
                .Where(i => string.Equals(VentanaRevision.ClaveBase(i.Id), kb, StringComparison.OrdinalIgnoreCase))
                .OrderByDescending(i => i.Fecha ?? DateTime.MinValue).FirstOrDefault();
            // 0.9.2: la lista de estados sale para cualquier celda; si no está en ningún grupo, muestra «Sin estado»
            badge.Visibility = Visibility.Collapsed;
            PonerBotonesRevision(it);
        }

        /// <summary>Los seis estados del revisor para la celda activa (solo si está en algún grupo de revisión). El estado es uno solo por celda
        /// y se copia a todos sus grupos; pinta la celda si está activo «Pintar» en Configuración › Revisión.</summary>
        void PonerBotonesRevision(ItemRevision it)
        {
            pRevision.Children.Clear();
            cajaEstado.Child = null;
            pRevision.Visibility = Visibility.Visible;
            cajaEstado.Visibility = Visibility.Visible;
            var grupos = it == null ? new List<string>() : lv.Internos.GruposRevision.Where(g => g.Items.Any(i => string.Equals(i.Id, it.Id, StringComparison.OrdinalIgnoreCase))).Select(g => g.Nombre).ToList();
            var codigo = string.IsNullOrWhiteSpace(dato?.Partida?.Codigo) ? "Sin partida" : dato.Partida.Codigo;
            var t = new TextBlock
            {
                Text = grupos.Count == 0 ? "Sin grupo: al elegir un estado se agrega al grupo «" + codigo + "»" : (grupos.Count == 1 ? "Grupo " : "Grupos ") + string.Join(", ", grupos),
                FontSize = 11, TextTrimming = TextTrimming.CharacterEllipsis, ToolTip = "El estado es uno solo por celda y se copia a todos sus grupos.",
            };
            t.SetResourceReference(TextBlock.ForegroundProperty, "Texto2");
            pRevision.Children.Add(t);
            // los siete estados; el seleccionado se ve con el relleno de su color, como en la ventana Revisión
            var vis = it == null ? EstadoCelda.SinEstado : EstadoCelda.Visible(it);
            var cb = new ComboBox { MinWidth = 150, MaxWidth = 210, HorizontalAlignment = HorizontalAlignment.Right, HorizontalContentAlignment = HorizontalAlignment.Stretch, FontSize = 12, ToolTip = "Estado de revisión de la celda. Elige otro para cambiarlo." };
            ComboBoxItem elegido = null;
            foreach (var (accion, visible) in new[]
            {
                (EstadoCelda.SinEstado, EstadoCelda.SinEstado), (EstadoCelda.Pendiente, EstadoCelda.Pendiente), (EstadoCelda.AccionQuitar, EstadoCelda.PorVerificar),
                (EstadoCelda.Observada, EstadoCelda.Observada), (EstadoCelda.AccionError, EstadoCelda.Error),
                (EstadoCelda.Corregida, EstadoCelda.Corregida), (EstadoCelda.Aprobada, EstadoCelda.Aprobada),
                (EstadoCelda.NoAplica, EstadoCelda.NoAplica),
            })
            {
                var hex = EstadoCelda.HexFuerte(visible);
                var fila = new StackPanel { Orientation = Orientation.Horizontal };
                var ico = IconoEstado.Crear(visible, 12); ico.Width = 16; ico.Margin = new Thickness(0, 0, 6, 0);
                fila.Children.Add(ico);
                fila.Children.Add(new TextBlock { Text = visible == EstadoCelda.Error ? "Error" : visible, VerticalAlignment = VerticalAlignment.Center, FontWeight = FontWeights.SemiBold });
                var ci = new ComboBoxItem { Content = fila, Tag = accion, ToolTip = visible == EstadoCelda.PorVerificar ? "Quita la marca: queda Por verificar (o Pendiente si la celda no tiene dato)." : VentanaRevision.Explicacion(visible) };
                cb.Items.Add(ci);
                if (vis == visible) elegido = ci;
            }
            cb.SelectedItem = elegido;
            // borde y fondo suave del color del estado actual: se lee de un vistazo sin el indicador aparte
            var cAct = (Color)ColorConverter.ConvertFromString(EstadoCelda.HexFuerte(vis));
            cajaEstado.BorderBrush = new SolidColorBrush(cAct);
            cajaEstado.BorderThickness = new Thickness(0, 0, 0, 0);
            cb.BorderBrush = new SolidColorBrush(cAct);
            cb.BorderThickness = new Thickness(1.5);
            cajaEstado.Child = cb;
            var item = it; var libro = lv; var d = dato;
            cb.SelectionChanged += async (s, e) =>
            {
                if (!(cb.SelectedItem is ComboBoxItem ci) || ci == elegido) return;
                var a = (string)ci.Tag;
                bool pintar = Vmx.Pref.PintarRevision;
                string nomGrupo = null;
                await Vmx.EnMacro(() =>
                {
                    if (item == null)
                    {
                        // la celda no estaba en ningún grupo: se agrega al grupo de su partida (se crea si no existe)
                        var g = libro.Internos.GruposRevision.FirstOrDefault(x => string.Equals(x.Nombre, codigo, StringComparison.OrdinalIgnoreCase));
                        if (g == null)
                        {
                            g = new GrupoRevision { Nombre = codigo, Partida = d?.Partida?.Codigo ?? "", Hoja = libro.Hoja };
                            libro.Internos.GruposRevision.Add(g);
                        }
                        var clave = d.Clave.Contains("!") ? d.Clave : libro.Hoja + "!" + d.Clave;
                        item = new ItemRevision
                        {
                            Id = VentanaRevision.ClaveBase(clave), Etiqueta = d.Etiqueta, Partida = d.Partida?.Codigo ?? "", Columna = d.Encabezado ?? "", Elemento = d.Descripcion ?? "",
                            ValorTexto = d.Valor.ToString("0.#########", CultureInfo.InvariantCulture), Esquema = 3, Repintar = true,
                        };
                        g.Items.Add(item);
                        nomGrupo = g.Nombre;
                    }
                    RevisionExcel.Marcar(libro, new[] { item }, a, Environment.UserName, pintar);
                    libro.Guardar();
                });
                Estado(item.Etiqueta + ": " + EstadoCelda.Visible(item) + (nomGrupo != null ? " (agregada al grupo «" + nomGrupo + "»)." : " (en " + grupos.Count + (grupos.Count == 1 ? " grupo)." : " grupos).")));
                VentanaRevision.RefrescarSiAbierta();
                vIndice.MarcarSucio();
                Mostrar();
            };
        }

        /// <summary>Sus objetos están en el dibujo, aunque la regla no les saque una medida.</summary>
        bool TieneObjetos(DatoXl d) => lv.Resultados.TryGetValue(d.Clave, out var r) && r.Objetos > 0;

        /// <summary>Toda la celda: cuántos números tienen objetos, total de objetos y el peor estado de sus sub-celdas.</summary>
        void CabeceraConsolidada()
        {
            var cul = CultureInfo.CurrentCulture;
            tCelda.Text = dato.Ref;
            tQue.Text = (dato.Partida?.Codigo ?? "—") + " · " + (string.IsNullOrWhiteSpace(dato.Descripcion) ? "—" : dato.Descripcion) + " · " +
                        (string.IsNullOrWhiteSpace(dato.Encabezado) ? "—" : dato.Encabezado) + (string.IsNullOrEmpty(dato.Unidad) ? "" : " (" + dato.Unidad + ")");
            var subs = SubCeldas.ToList();
            int conRegla = subs.Count(d => lv.Celda(d) != null);
            var estados = DatosVista.Where(d => lv.Celda(d) != null).Select(d => lv.Estado(d)).ToList();
            var peor = estados.Count == 0 ? EstadoDato.SinRegla
                     : estados.Contains(EstadoDato.Difiere) ? EstadoDato.Difiere : estados.Contains(EstadoDato.SinObjetos) ? EstadoDato.SinObjetos
                     : estados.Contains(EstadoDato.Propuesta) ? EstadoDato.Propuesta : EstadoDato.Ok;
            PonerEstadoRevision();
            int objs = HandlesVista().Count;
            tValores.Text = "Excel " + dato.Valor.ToString("0.###", cul) + "   ·   " + conRegla + " de " + subs.Count + " números con objetos" +
                            (lv.Celda(dato) != null ? " + listado de la celda" : "") + "   ·   " + objs + " objeto(s)";
        }

        /// <summary>Objetos de lo que se está viendo (en vista consolidada, de toda la celda), sin repetir.</summary>
        List<string> HandlesVista()
        {
            var hs = new List<string>();
            foreach (var d in DatosVista)
            {
                if (lv.Resultados.TryGetValue(d.Clave, out var r)) hs.AddRange(r.Handles);
                var c = lv.Celda(d);
                if (c?.Regla.Handles != null) hs.AddRange(c.Regla.Handles);
            }
            hs.AddRange(manuales);
            return hs.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        }

        void MostrarPartida()
        {
            var p = dato?.Partida ?? (lv != null && lv.Analizado && string.Equals(hojaSel, lv.Hoja, StringComparison.OrdinalIgnoreCase) ? lv.PartidaDe(fila) : null);
            cargando = true;
            if (p == null)
            {
                tPartida.Text = lv?.Analizado == true ? "La celda no está dentro de una partida." : "—";
                barra.Resumen = null; tProgreso.Text = ""; tEstadosPartida.Inlines.Clear(); tGruposPartida.Text = "";
                cbAvance.SelectedItem = null; cbAvance.IsEnabled = false;
            }
            else
            {
                var etq = lv.EtiquetaPartida(p);
                tPartida.Text = etq + " · " + p.Nombre + (string.IsNullOrEmpty(p.Unidad) ? "" : " (" + p.Unidad + ")");
                tPartida.ToolTip = etq != p.Codigo ? "El código " + p.Codigo + " se repite en la hoja: esta aparición (filas " + p.FilaIni + "–" + p.FilaFin + ") lleva su propio avance." : "Filas " + p.FilaIni + "–" + p.FilaFin;
                // avance de la revisión: solo las celdas dentro del rango de ESTA partida (un estado por celda aunque esté en varios grupos)
                var items = lv.RevisionDe(p);
                var r = RevisionCeldas.Resumir(items);
                barra.Resumen = r;
                BarraEstados.PonerLeyenda(tEstadosPartida, r);
                tProgreso.Text = r.Total == 0 ? "Sin celdas en revisión: créalas en la ventana Revisión."
                    : r.Total + " celdas en revisión · " + r.Cerradas + " cerradas (" + r.PctCerrado.ToString("P0", CultureInfo.CurrentCulture) + ") · " + r.PorRevisar + " sin cerrar";
                // grupos de revisión que tienen celdas de esta partida (no son exclusivos: una celda puede estar en varios)
                var ids = new HashSet<string>(items.Select(i => i.Id), StringComparer.OrdinalIgnoreCase);
                var grupos = lv.Internos.GruposRevision.Where(g => g.Items.Any(i => ids.Contains(i.Id)))
                    .Select(g => g.Nombre + " (" + g.Items.Count(i => ids.Contains(i.Id)) + ")").ToList();
                tGruposPartida.Text = grupos.Count == 0 ? "" : "En los grupos: " + string.Join(" · ", grupos);
                cbAvance.IsEnabled = true;
                cbAvance.SelectedItem = lv.Avance(p)?.Estado ?? EstadosAvance.Pendiente;
            }
            cargando = false;
        }

        // ============================================================ regla

        void CargarRegla()
        {
            cargando = true;
            manuales.Clear();
            var c = lv?.Celda(dato);
            var r = c?.Regla ?? (dato != null ? new Regla { Medida = Medida.Auto } : null);
            foreach (var t in new[] { edCapas, edObjetos, edFiltro, edBloques, edTexto, edRadio, edProp, edFactor, edMotivo }) t.Text = "";
            PoblarFuentesDwg(r?.Dwg ?? "");
            if (r != null)
            {
                edCapas.Text = r.Capas; edObjetos.Text = string.Join(", ", r.Objetos ?? new List<string>()); edFiltro.Text = r.Filtro;
                edBloques.Text = r.Bloques; edTexto.Text = r.TextoCerca; edRadio.Text = r.RadioTexto > 0 ? r.RadioTexto.ToString(CultureInfo.CurrentCulture) : "";
                edProp.Text = r.Propiedad; edFactor.Text = r.Factor.ToString(CultureInfo.CurrentCulture); edMotivo.Text = r.Motivo;
                edMedida.SelectedItem = edMedida.Items.OfType<ComboBoxItem>().FirstOrDefault(i => (Medida)i.Tag == r.Medida);
                manuales.AddRange(r.Handles ?? new List<string>());
            }
            ckReferencia.IsChecked = c != null ? c.Regla.Referencia : dato != null && EsCompleja(dato);
            tRegla.Text = c == null ? (dato == null ? "Elige una celda del metrado."
                                      : consolidado ? "Toda la celda: lo que designes aquí queda como listado de objetos de la celda entera. Para un número concreto, elígelo arriba." : "")
                                    : "Objetos elegidos por " + (string.IsNullOrEmpty(c.Regla.Autor) ? "—" : c.Regla.Autor);
            tRegla.Visibility = tRegla.Text.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
            cargando = false;
        }

        /// <summary>Celda entera con una fórmula de varios términos o con referencias: comparar la suma de sus objetos con el resultado no tiene sentido.</summary>
        static bool EsCompleja(DatoXl d)
        {
            if (d.Sub != 0 || string.IsNullOrEmpty(d.Formula)) return false;
            var l = Analizador.Literales(d.Formula);
            return l == null || l.Count >= 2;
        }

        void PoblarFuentesDwg(string dwgActual)
        {
            cbDwgRegla.Items.Clear();
            var defNom = lv?.Proyecto?.Dwg ?? "";
            cbDwgRegla.Items.Add(new ComboBoxItem { Content = "(Principal del libro" + (defNom.Length > 0 ? ": " + defNom : "") + ")", Tag = "" });
            var vistos = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (lv?.Proyecto?.FuentesDwg != null)
            {
                foreach (var f in lv.Proyecto.FuentesDwg)
                {
                    var key = lv.Proyecto.ClaveFuente(f);
                    if (string.IsNullOrWhiteSpace(key) || !vistos.Add(key)) continue;
                    var lbl = (!string.IsNullOrWhiteSpace(f.Alias) && !string.Equals(f.Alias, f.Nombre, StringComparison.OrdinalIgnoreCase))
                        ? f.Alias + " · " + f.Nombre : f.Nombre;
                    if (!string.IsNullOrWhiteSpace(f.CodigoPlano)) lbl += " [" + f.CodigoPlano + "]";
                    cbDwgRegla.Items.Add(new ComboBoxItem { Content = lbl, Tag = key, ToolTip = f.Ruta });
                }
            }
            if (!string.IsNullOrWhiteSpace(dwgActual) && !vistos.Contains(dwgActual))
                cbDwgRegla.Items.Add(new ComboBoxItem { Content = dwgActual, Tag = dwgActual });
            cbDwgRegla.SelectedItem = cbDwgRegla.Items.OfType<ComboBoxItem>()
                .FirstOrDefault(i => string.Equals(i.Tag as string ?? "", dwgActual ?? "", StringComparison.OrdinalIgnoreCase))
                ?? cbDwgRegla.Items[0];
        }

        void AgregarFuenteDwg()
        {
            if (lv == null) return;
            var ofd = new Microsoft.Win32.OpenFileDialog
            {
                Title = "Registrar archivo DWG adicional en este libro (Multi-DWG)",
                Filter = "Dibujos AutoCAD (*.dwg)|*.dwg|Todos (*.*)|*.*",
                InitialDirectory = System.IO.Directory.Exists(System.IO.Path.GetDirectoryName(lv.Ruta) ?? "") ? System.IO.Path.GetDirectoryName(lv.Ruta) : "",
            };
            if (ofd.ShowDialog() != true) return;
            var f = lv.Proyecto.RegistrarFuente(ofd.FileName);
            lv.Guardar();
            cargando = true;
            PoblarFuentesDwg(f != null ? lv.Proyecto.ClaveFuente(f) : System.IO.Path.GetFileName(ofd.FileName));
            cargando = false;
            Estado("Fuente DWG registrada: " + f?.Nombre + " (alias: " + f?.Alias + "). Guarda la regla para usarla en esta celda.");
        }

        Regla LeerRegla(EstadoRegla estado)
        {
            double N(string s, double def) => double.TryParse(s.Trim().Replace(",", CultureInfo.CurrentCulture.NumberFormat.NumberDecimalSeparator), NumberStyles.Float, CultureInfo.CurrentCulture, out var v) ? v : def;
            var previa = lv.Celda(dato)?.Regla;
            var dwgSel = (cbDwgRegla.SelectedItem as ComboBoxItem)?.Tag as string ?? "";
            return new Regla
            {
                Dwg = dwgSel,
                Capas = edCapas.Text.Trim(),
                Objetos = edObjetos.Text.Split(new[] { ',', ';', ' ' }, StringSplitOptions.RemoveEmptyEntries).Select(x => x.Trim().ToUpperInvariant()).ToList(),
                Filtro = edFiltro.Text.Trim(),
                Bloques = edBloques.Text.Trim(),
                TextoCerca = edTexto.Text.Trim(),
                RadioTexto = N(edRadio.Text, 0),
                Propiedad = edProp.Text.Trim(),
                Factor = N(edFactor.Text, 1),
                Motivo = edMotivo.Text.Trim(),
                Medida = edMedida.SelectedItem is ComboBoxItem it ? (Medida)it.Tag : Medida.Auto,
                Handles = manuales.Distinct(StringComparer.OrdinalIgnoreCase).ToList(),
                Tipos = previa?.Tipos ?? new List<string>(),
                Espacio = previa?.Espacio ?? "",
                Zona = previa?.Zona, ZonaNombre = previa?.ZonaNombre ?? "",
                SoloVisibles = previa?.SoloVisibles ?? true,
                Agregacion = previa?.Agregacion ?? Agregacion.Suma,
                Decimales = previa?.Decimales ?? -1,
                Referencia = ckReferencia.IsChecked == true,
                Estado = estado,
                Autor = "usuario",
            };
        }

        void GuardarRegla(EstadoRegla estado)
        {
            Probar(() =>
            {
                if (dato == null) { Estado("Elige primero una celda del metrado."); return; }
                if (!lv.Datos.ContainsKey(dato.Clave)) lv.Datos[dato.Clave] = dato;
                lv.PonerRegla(dato, LeerRegla(estado));
                Estado((estado == EstadoRegla.Confirmada ? "Regla confirmada" : "Propuesta guardada") + " en el libro para " + dato.Etiqueta + ".");
                CargarRegla();
                MostrarCabecera();
                MostrarPartida();
                _ = Accion(() => MedirCelda(true));
            });
        }

        // ============================================================ objetos y AutoCAD

        void MostrarObjetos()
        {
            objetos.Clear();
            if (dato == null) { tObjetos.Text = "Elige una celda del metrado."; return; }
            if (consolidado) { ObjetosConsolidados(); return; }
            lv.Resultados.TryGetValue(dato.Clave, out var r);
            var vistos = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var celdaP = lv.Celda(dato);
            if (r?.Detalle != null)
                foreach (var o in r.Detalle)
                {
                    var h = S(o, "Handle");
                    if (!vistos.Add(h)) continue;
                    objetos.Add(Fila(dato, h, o, manuales.Contains(h, StringComparer.OrdinalIgnoreCase)));
                }
            else if (celdaP?.Objetos != null)          // sin medir ahora: lo guardado en el libro
                foreach (var f in celdaP.Objetos)
                    if (vistos.Add(f.Handle)) objetos.Add(Fila(dato, f.Handle, null, manuales.Contains(f.Handle, StringComparer.OrdinalIgnoreCase)));
            foreach (var h in manuales.Where(h => !vistos.Contains(h)).ToList())
            {
                vistos.Add(h);
                objetos.Add(Fila(dato, h, null, true));
            }
            foreach (var o in objetos) o.Origen = o.AMano ? "a mano" : "criterio";
            int nMano = objetos.Count(o => o.AMano), nGuardados = objetos.Count(o => o.Guardado);
            tObjetos.Text = r == null
                ? (celdaP == null ? (manuales.Count > 0 ? manuales.Count + " objeto(s) elegidos a mano, sin guardar." : (Vmx.Pref.CriteriosRegla ? "Sin regla. Designa los objetos en AutoCAD o escribe un criterio." : "Sin objetos. Desígnalos en AutoCAD o agrega los que ya tengas seleccionados."))
                   : objetos.Count > 0 ? objetos.Count + " objeto(s)" + (nGuardados > 0 ? ", con lo guardado en el libro" + (LibroVmt.Cad.Conectado ? " (midiendo…)" : " (sin AutoCAD)") : "") + ". Valor y Comentario se editan aquí."
                   : (LibroVmt.Cad.Conectado ? "Midiendo…" : "Conecta AutoCAD para ver los objetos."))
                : r.Objetos + " objeto(s)" + (nMano > 0 ? " · " + nMano + " a mano" : "") + (r.Objetos > objetos.Count ? " · se muestran " + objetos.Count : "") +
                  (lv.DwgCoincide ? "" : " · otro dibujo: lo guardado no se cambia") + ". Doble clic: ir al objeto en AutoCAD.";
        }

        /// <summary>Toda la celda: un solo listado con los objetos de cada número (columna de origen: .1, .2… o "celda").</summary>
        void ObjetosConsolidados()
        {
            var vistos = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            // un objeto se puede quitar aquí si algún número lo tiene elegido a mano, no solo el listado de la celda
            var quitables = new HashSet<string>(DatosVista.SelectMany(d => d == dato ? manuales : lv.Celda(d)?.Regla.Handles ?? new List<string>()), StringComparer.OrdinalIgnoreCase);
            bool faltan = false;
            foreach (var d in DatosVista)
            {
                var c = lv.Celda(d);
                if (c == null) continue;
                var origen = d.Sub > 0 ? "." + d.Sub : "celda";
                var aMano = d == dato ? manuales : c.Regla.Handles ?? new List<string>();
                if (lv.Resultados.TryGetValue(d.Clave, out var r) && r.Detalle != null)
                {
                    foreach (var o in r.Detalle)
                    {
                        var h = S(o, "Handle");
                        if (!vistos.Add(h)) continue;
                        var fo = Fila(d, h, o, quitables.Contains(h));
                        fo.Origen = origen;
                        objetos.Add(fo);
                    }
                }
                else
                {
                    faltan = true;
                    foreach (var f in c.Objetos ?? new List<ObjetoVinculado>())
                        if (vistos.Add(f.Handle)) { var fo = Fila(d, f.Handle, null, quitables.Contains(f.Handle)); fo.Origen = origen; objetos.Add(fo); }
                }
                foreach (var h in aMano.Where(h => !vistos.Contains(h)).ToList())
                {
                    vistos.Add(h);
                    var fo = Fila(d, h, null, true);
                    fo.Origen = origen;
                    objetos.Add(fo);
                }
            }
            int nums = SubCeldas.Count(d => lv.Celda(d) != null);
            tObjetos.Text = objetos.Count == 0
                ? (nums == 0 && lv.Celda(dato) == null ? "Ningún número de la celda tiene objetos. Designa en AutoCAD los objetos de la celda (quedan como listado) o elige un número arriba."
                                                       : !faltan ? "La celda no tiene objetos vinculados. Designa los que correspondan en AutoCAD."
                                                       : LibroVmt.Cad.Conectado ? "Midiendo…" : "Conecta AutoCAD para ver los objetos.")
                : objetos.Count + " objeto(s) de toda la celda (" + nums + " número(s) con regla" + (lv.Celda(dato) != null ? " + listado de la celda" : "") + ")" +
                  (faltan && LibroVmt.Cad.Conectado ? " · midiendo el resto…" : "") + ". Ir a objetos los encuadra todos juntos.";
        }

        static string S(JsonElement e, string k) => e.TryGetProperty(k, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : "";

        /// <summary>Fila de un objeto: lo leído ahora del dibujo si lo hay; si no, la ficha guardada en el libro. Valor y comentario, siempre de la ficha.</summary>
        FilaObjeto Fila(DatoXl d, string h, JsonElement? vivo, bool aMano)
        {
            var cul = CultureInfo.CurrentCulture;
            var ficha = lv.Celda(d)?.Ficha(h);
            var fo = new FilaObjeto { Handle = h, AMano = aMano, Clave = d.Clave };
            if (vivo is JsonElement o)
            {
                var l = LibroVmt.FichaDe(o);
                fo.Clase = l.Clase; fo.Capa = l.Capa; fo.MedidaNum = l.Medida; fo.TextoLeido = l.Texto;
                // sin medida numérica en vivo (texto, cota reemplazada): se muestra la última guardada
                if (fo.MedidaNum == null && ficha?.Medida != null) { fo.MedidaNum = ficha.Medida; fo.Guardado = true; }
            }
            else if (ficha != null && (ficha.Clase.Length > 0 || ficha.Medida != null))
            {
                fo.Clase = ficha.Clase; fo.Capa = ficha.Capa; fo.MedidaNum = ficha.Medida; fo.TextoLeido = ficha.Texto; fo.Guardado = true;
            }
            else fo.Clase = "(sin medir)";
            double? propia = null;      // la regla no le da medida: se muestra lo que marca el propio objeto; se puede escribir otro valor
            if (fo.MedidaNum == null)
            {
                if (vivo == null || !lv.Resultados.TryGetValue(d.Clave, out var rv) || rv.Lecturas == null) { propia = ficha?.Lectura; if (propia != null) fo.Guardado = true; }
                else if (rv.Lecturas.TryGetValue(h, out var lp)) propia = lp;
            }
            fo.Medida = (fo.MedidaNum ?? propia)?.ToString("0.###", cul) ?? "";
            var probe = new ObjetoVinculado { Clase = fo.Clase, Texto = fo.TextoLeido };
            fo.EsTextual = probe.EsTextualOCompuesto() || (ficha != null && ficha.EsTextualOCompuesto());
            fo.Cargar(ficha?.ValorExtraido, ficha?.ValorTexto, ficha?.Comentario);
            fo.Estado = Revision.Icono(ficha?.EstadoRevision);
            var info = new List<string>();
            if (fo.TextoLeido.Length > 0) info.Add("Texto completo: " + fo.TextoLeido);
            if (!fo.Editable && ficha?.ValorExtraido != null && fo.MedidaNum != null)
                info.Add("Valor a mano anterior (" + ficha.ValorExtraido.Value.ToString("0.###", cul) + ") sin uso: manda la medida del objeto.");
            else if (fo.TieneExtraido)
                info.Add("Valor recortado para la celda: " + fo.ValorExtraido +
                         (fo.MedidaNum != null && !fo.EsTextual ? " · medida: " + fo.Medida : "") +
                         ". Bórralo (vacío + Enter) para volver a la medida.");
            if (propia != null) info.Add("Valor propio del objeto: " + fo.Medida + ". Es solo informativo: la regla de la celda no lo suma.");
            if (!string.IsNullOrEmpty(ficha?.EstadoRevision))
                info.Add(Revision.Texto(ficha));
            if (fo.Guardado) info.Add("Guardado en el libro" + (ficha.Leido != null ? " el " + ficha.Leido.Value.ToString("g", cul) : "") + (ficha.Dwg.Length > 0 ? " desde " + ficha.Dwg : "") + "; se actualiza al medir con el dibujo abierto.");
            else if (vivo != null) info.Add("Leído ahora del dibujo.");
            info.Add("Doble clic: ir al objeto en AutoCAD.");
            fo.Info = string.Join("\n", info);
            fo.AlCambiar = GuardarFicha;
            return fo;
        }

        /// <summary>Marca a mano el estado de revisión de los objetos elegidos (VMX-08).</summary>
        void MarcarElegidos(string estado)
        {
            var elegidos = lvObjetos.SelectedItems.OfType<FilaObjeto>().ToList();
            if (elegidos.Count == 0) { Estado("Elige uno o más objetos de la lista."); return; }
            int n = 0;
            foreach (var fo in elegidos)
            {
                var c = lv?.Proyecto.Celda(fo.Clave);
                if (c == null) continue;
                c.Ficha(fo.Handle, true).Marcar(estado, "excel", false);
                n++;
            }
            if (n == 0) { Estado("Guarda primero la regla de la celda para marcar sus objetos."); return; }
            lv.Guardar();
            Mostrar();
            Estado(n + " objeto(s) " + (Revision.Normalizar(estado) is string e ? "marcados " + e.ToLowerInvariant() : "sin marca") + ".");
        }

        /// <summary>Guarda en el libro el valor recortado (numérico o texto) y el comentario de un objeto.
        /// Si se recorta un valor de un texto/directriz completo y el comentario está vacío, guarda el texto completo en Comentario.</summary>
        void GuardarFicha(FilaObjeto fo)
        {
            Probar(() =>
            {
                var c = lv?.Proyecto.Celda(fo.Clave);
                if (c == null) { Estado("Guarda primero la regla de la celda (Designar o Guardar propuesta) para comentar sus objetos."); return; }
                double? v = null;
                string vTxt = null;
                if (fo.ValorExtraido.Length > 0)
                {
                    var s = fo.ValorExtraido.Replace(',', '.');
                    if (double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out double x))
                    {
                        if (!fo.EsTextual && fo.MedidaNum != null && Math.Abs(fo.MedidaNum.Value - x) < 1e-9 && c.Ficha(fo.Handle)?.ValorExtraido == null) { fo.SinExtraido(); return; }
                        v = x;
                    }
                    else if (fo.EsTextual)
                    {
                        vTxt = fo.ValorExtraido;
                    }
                    else
                    {
                        Estado("\"" + fo.ValorExtraido + "\" no es un número: el valor no se guardó.");
                        return;
                    }
                }
                var f = c.Ficha(fo.Handle, true);
                if (string.IsNullOrEmpty(f.Clase) && fo.Clase != "(sin medir)")
                {
                    f.Clase = fo.Clase; f.Capa = fo.Capa; f.Medida = fo.MedidaNum; f.Texto = fo.TextoLeido;
                    f.Dwg = lv.DwgCoincide ? System.IO.Path.GetFileName(LibroVmt.Cad.Dibujo ?? "") : f.Dwg;
                }
                else if (string.IsNullOrEmpty(f.Texto) && !string.IsNullOrEmpty(fo.TextoLeido))
                {
                    f.Texto = fo.TextoLeido;
                }
                f.AplicarValorRecortado(v, vTxt, string.IsNullOrWhiteSpace(fo.Comentario) ? null : fo.Comentario);
                if (!string.IsNullOrEmpty(f.Comentario) && string.IsNullOrEmpty(fo.Comentario))
                {
                    fo.PonerComentarioSilencioso(f.Comentario);
                    lvObjetos.Items.Refresh();
                }
                lv.Guardar();
                Estado("Ficha de " + fo.Handle + " guardada en el libro" +
                    (v != null ? " (valor " + v.Value.ToString("0.###", CultureInfo.CurrentCulture) + ")"
                     : vTxt != null ? " (valor \"" + vTxt + "\")"
                     : fo.Medida.Length > 0 ? " (el valor sigue la medida)" : "") + ".");
            });
        }

        /// <summary>AutoCAD quedó conectado con la celda ya a la vista (al iniciar Excel): lee sus objetos sin mover la vista del dibujo.</summary>
        public void TrasConectar() { ActualizarConexion(); _ = Accion(() => MedirSiFalta()); }

        async Task MedirSiFalta()
        {
            if (lv == null || dato == null || !LibroVmt.Cad.Conectado) return;
            if (DatosVista.Any(d => lv.Celda(d) != null && !(lv.Resultados.TryGetValue(d.Clave, out var r) && r.Detalle != null))) await MedirCelda(true);
        }

        async Task MedirCelda(bool forzar)
        {
            if (dato == null || lv == null || !LibroVmt.Cad.Conectado) return;
            var ds = DatosVista.Where(x => lv.Celda(x) != null).ToList();
            if (ds.Count == 0) return;
            if (!forzar && ds.All(x => lv.Resultados.TryGetValue(x.Clave, out var r0) && r0.Detalle != null))
            {
                await ResaltarActual(HandlesVista());
                if (Vmx.Pref.IrAlSeleccionar) await IrA(null, false);   // encuadrar/seleccionar también cuando la celda ya estaba medida en caché
                return;
            }
            int v = version;
            var sel = dato;
            await lv.Evaluar(ds, true, guardar: false);
            if (v != version || sel != dato) return;   // el usuario ya está en otra celda
            MostrarCabecera();
            MostrarObjetos();
            MostrarAvisoDwg();                         // Evaluar pudo ver que en AutoCAD hay otro dibujo
            await ResaltarActual(HandlesVista());
            if (Vmx.Pref.IrAlSeleccionar && forzar == false) await IrA(null, false);   // seguir la celda sin quitarle el foco a Excel
        }

        async Task ResaltarActual(List<string> handles)
        {
            if (!Vmx.Pref.ResaltarEnCad || !LibroVmt.Cad.Conectado) return;
            try { await LibroVmt.Cad.Resaltar(handles.ToDictionary(h => h, h => (short)6, StringComparer.OrdinalIgnoreCase)); } catch { }
        }

        public void MostrarAvisoIr(ResultadoIrCad r, List<string> handles, string dwg)
        {
            if (r == null || (r.Ok && !r.HayOcultos && r.Faltan == 0))
            {
                avisoOcultos.Visibility = Visibility.Collapsed;
                ultHandlesOcultos.Clear();
                ultDwgOcultos = "";
                return;
            }
            tAvisoOcultos.Text = "⚠ " + (!string.IsNullOrEmpty(r.Advertencia) ? r.Advertencia : r.Mensaje);
            ultHandlesOcultos = handles?.ToList() ?? new List<string>();
            ultDwgOcultos = dwg ?? "";
            bMostrarOcultos.Visibility = r.HayOcultos ? Visibility.Visible : Visibility.Collapsed;
            avisoOcultos.Visibility = Visibility.Visible;
        }

        public void MostrarAvisoCopia(CapturaMetadatos origen, string hojaDest, List<string> refsDest)
        {
            if (origen == null || refsDest == null || refsDest.Count == 0) return;
            copiaPendiente = origen;
            copiaHojaDest = hojaDest;
            copiaRefsDest = refsDest;
            var destStr = refsDest.Count == 1 ? refsDest[0] : refsDest.Count + " celdas (" + string.Join(", ", refsDest.Take(3)) + (refsDest.Count > 3 ? "…" : "") + ")";
            tAvisoCopia.Text = "Copiaste desde " + origen.RefCelda + " (" + origen.Resumen() + "). ¿Transferirlos también a " + destStr + "?";
            avisoCopia.Visibility = Visibility.Visible;
        }

        void AplicarCopiaPendiente(bool notas, bool vinculos)
        {
            if (lv == null || copiaPendiente == null) { avisoCopia.Visibility = Visibility.Collapsed; return; }
            var (nNotas, nVinc) = CopiaMetadatos.PegarEn(lv, copiaPendiente, copiaHojaDest, copiaRefsDest, notas, vinculos);
            avisoCopia.Visibility = Visibility.Collapsed;
            var origRef = copiaPendiente.RefCelda;
            copiaPendiente = null;
            CopiaMetadatos.LimpiarOrigenCopia();
            Mostrar();
            Estado("Transferidos desde " + origRef + ": " + nNotas + " nota(s) y " + nVinc + " vínculo(s).");
        }

        string DwgDeVista(List<string> handles = null)
        {
            if (lv == null || dato == null) return "";
            var c = lv.Celda(dato);
            if (c != null)
            {
                if (handles != null && handles.Count == 1)
                {
                    var f = c.Ficha(handles[0]);
                    if (!string.IsNullOrWhiteSpace(f?.Dwg)) return f.Dwg;
                }
                return lv.Proyecto.DwgEfectivo(c);
            }
            return lv.Proyecto.Dwg ?? "";
        }

        async Task IrA(List<string> handles, bool traer = true)
        {
            if (!LibroVmt.Cad.Conectado) { Estado("Conecta AutoCAD primero (↻ arriba)."); return; }
            if (handles == null)
            {
                if (dato == null) return;
                if (DatosVista.Any(x => lv.Celda(x) != null && !lv.Resultados.ContainsKey(x.Clave))) await MedirCelda(true);
                handles = HandlesVista();     // en vista consolidada, los de todos los números a la vez
            }
            if (handles.Count == 0) { Estado("La celda no tiene objetos."); return; }
            string dwgObj;
            try { dwgObj = DwgDeVista(handles); }
            catch (InvalidOperationException e) { Estado("⚠ " + e.Message); return; }   // alias repetido en el libro
            if (!traer)
            {
                try
                {
                    var res = await lv.IrAObjetosMultiDwg(handles, dwgObj, false, false);
                    MostrarAvisoIr(res, handles, dwgObj);
                    if (!string.IsNullOrEmpty(res.Advertencia)) Estado("⚠ " + res.Advertencia);
                    else if (!res.Ok) Estado("⚠ " + res.Mensaje);
                    else Estado(res.Objetos + " objeto(s) seleccionados en " + (string.IsNullOrEmpty(res.Dibujo) ? "AutoCAD" : res.Dibujo) + ".");
                }
                catch (CadOcupadoException e) { Estado("⏸ " + e.Message); }
                return;
            }
            var hs = handles;
            await Bloqueado.Pedir(async () =>
            {
                var res = await lv.IrAObjetosMultiDwg(hs, dwgObj, true, false);
                MostrarAvisoIr(res, hs, dwgObj);
                if (!string.IsNullOrEmpty(res.Advertencia)) Estado("⚠ " + res.Advertencia);
                else if (!res.Ok) Estado("⚠ " + res.Mensaje);
                else Estado(res.Objetos + " objeto(s) seleccionados en " + (string.IsNullOrEmpty(res.Dibujo) ? "AutoCAD" : res.Dibujo) + ".");
            }, Estado);
        }

        async Task Designar()
        {
            if (dato == null) { Estado("Elige primero una celda del metrado."); return; }
            if (!LibroVmt.Cad.Conectado) { Estado("Conecta AutoCAD primero."); return; }
            var etiqueta = dato.Etiqueta;
            await Bloqueado.Pedir(async () =>
            {
                Estado("Designa los objetos en AutoCAD y pulsa Enter…");
                AgregarHandles(await LibroVmt.Cad.Designar("Designa los objetos fuente de " + etiqueta));
            }, Estado);
        }

        async Task AgregarSeleccion()
        {
            if (!LibroVmt.Cad.Conectado) { Estado("Conecta AutoCAD primero."); return; }
            AgregarHandles(await LibroVmt.Cad.Seleccion());
        }

        /// <summary>Agrega objetos elegidos a mano a la celda actual y guarda la regla (como propuesta si no estaba confirmada).</summary>
        public void AgregarHandles(List<string> hs)
        {
            if (dato == null) { Estado("Elige primero una celda del metrado en Excel; luego agrega sus objetos."); return; }
            if (hs == null || hs.Count == 0) { Estado("No se eligieron objetos."); return; }
            int antes = manuales.Count;
            foreach (var h in hs) if (!manuales.Contains(h, StringComparer.OrdinalIgnoreCase)) manuales.Add(h);
            var c = lv.Celda(dato);
            GuardarRegla(c?.Regla.Estado ?? EstadoRegla.Propuesta);
            Estado((manuales.Count - antes) + " objeto(s) agregados a " + dato.Etiqueta + " (sus marcas quedan guardadas en el libro).");
        }

        void QuitarManuales()
        {
            var elegidos = lvObjetos.SelectedItems.OfType<FilaObjeto>().ToList();
            if (elegidos.Count == 0) { Estado("Elige uno o más objetos de la lista."); return; }
            var sel = elegidos.Where(o => o.AMano).Select(o => o.Handle).ToList();
            if (sel.Count == 0) { Estado("Solo se pueden quitar los objetos elegidos a mano; los del criterio se cambian en el criterio."); return; }
            Probar(() =>
            {
                // en «Toda la celda» el objeto puede ser de cualquiera de sus números: se quita de la regla que lo tiene
                var de = new List<string>();
                foreach (var d in DatosVista)
                {
                    var c = lv.Celda(d);
                    if (c == null || c.QuitarManuales(sel) == 0) continue;
                    lv.Resultados.Remove(d.Clave);
                    de.Add(d.Sub > 0 ? "." + d.Sub : "la celda");
                }
                manuales.RemoveAll(h => sel.Contains(h, StringComparer.OrdinalIgnoreCase));
                if (de.Count > 0) lv.Guardar();
                CargarRegla(); MostrarCabecera(); MostrarPartida(); MostrarObjetos();     // sin Mostrar(): sigue elegido el mismo número
                Estado(sel.Count + " objeto(s) quitados" + (de.Count > 0 ? " de " + string.Join(", ", de) : "") + ". La fórmula de Excel no cambia." +
                       (elegidos.Count > sel.Count ? " " + (elegidos.Count - sel.Count) + " salen del criterio: se cambian en el criterio." : ""));
                _ = Accion(() => MedirCelda(true));
            });
        }

        async Task EscribirCelda()
        {
            if (dato == null) return;
            if (LibroVmt.Cad.Conectado) await MedirCelda(true);      // el dibujo pudo cambiar desde la última lectura
            if (dato == null) return;
            if (!lv.Resultados.TryGetValue(dato.Clave, out var r) || r.Valor == null) { Estado("No hay valor medido para esta celda."); return; }
            var res = System.Windows.MessageBox.Show("Escribir en " + dato.Etiqueta + ":\n\n" + dato.Valor.ToString("0.###") + "  →  " + r.Valor.Value.ToString("0.###") +
                "\n\nAntes de la primera escritura se hace un respaldo del archivo.", "Vínculos de metrado", MessageBoxButton.OKCancel, MessageBoxImage.Question);
            if (res != MessageBoxResult.OK) return;
            int n = 0;
            var d = dato; var libro = lv;
            await Vmx.EnMacro(() => n = libro.EscribirMedidos(new[] { d }, false, Vmx.Pref.PintarAzul));
            Estado(n > 0 ? "Escrito en " + d.Etiqueta + ". Guarda el libro cuando lo revises." : "El valor ya era el medido.");
            Mostrar();
        }

        // ============================================================ conexión

        public async Task BuscarCad()
        {
            var lista = await ClienteCad.Buscar();
            cargando = true;
            cbCad.Items.Clear();
            foreach (var (p, prod, dib) in lista)
                cbCad.Items.Add(new ComboBoxItem { Content = prod.Trim() + " · " + System.IO.Path.GetFileName(dib), Tag = p, ToolTip = dib });
            if (lista.Count == 0) cbCad.Items.Add(new ComboBoxItem { Content = "Sin AutoCAD con el conector", IsEnabled = false });
            cargando = false;
            if (lista.Count == 0) { ActualizarConexion(); Estado("No se encontró AutoCAD / Civil 3D con el conector (instala VinculosMetrado y abre AutoCAD)."); return; }
            var idx = lista.FindIndex(x => x.puerto == LibroVmt.Cad.Puerto);
            if (idx >= 0) { cargando = true; cbCad.SelectedIndex = idx; cargando = false; ActualizarConexion(); await MedirSiFalta(); }
            else cbCad.SelectedIndex = 0;
        }

        async Task Conectar(int puerto)
        {
            if (await LibroVmt.Cad.Conectar(puerto))
            {
                lv?.OlvidarContexto();
                lv?.Resultados.Clear();
                if (lv != null && Math.Abs(lv.Cfg.Factor - 1) < 1e-12 && Math.Abs(LibroVmt.Cad.FactorSugerido - 1) > 1e-12 && lv.Proyecto.Celdas.Count == 0) lv.Cfg.Factor = LibroVmt.Cad.FactorSugerido;
                Estado("Conectado a " + LibroVmt.Cad.Producto + " · " + System.IO.Path.GetFileName(LibroVmt.Cad.Dibujo));
                Vmx.Cinta?.Invalidar();
            }
            else Estado("No se pudo conectar con el puerto " + puerto + ".");
            ActualizarConexion();
            Mostrar();
        }

        void ActualizarConexion()
        {
            punto.SetResourceReference(System.Windows.Shapes.Shape.FillProperty, LibroVmt.Cad.Conectado ? "Ok" : "Apagado");
            punto.ToolTip = LibroVmt.Cad.Conectado ? "Conectado a " + LibroVmt.Cad.Producto : "Sin conexión con AutoCAD";
        }

        // ============================================================ fórmula

        void CargarFormula(Excel.Range celda)
        {
            cargando = true;
            try { formulaOriginal = celda.FormulaLocal as string ?? ""; } catch { formulaOriginal = ""; }
            edFormula.Text = formulaOriginal;
            cargando = false;
            sugerencias.IsOpen = false;
            tSintaxis.Text = "";
            ExplicarFormula();
        }

        void ExplicarFormula()
        {
            try
            {
                var ws = (Excel.Worksheet)Vmx.App.ActiveSheet;
                var lineas = Formulas.Explicar(edFormula.Text, ws, lv, fila);
                lvExplicacion.ItemsSource = lineas;
                lvExplicacion.Visibility = lineas.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
                int av = lineas.Count(l => l.Aviso);
                if (lineas.Count > 0 && string.IsNullOrEmpty(tSintaxis.Text)) tSintaxis.Text = lineas.Count + " referencia(s)" + (av > 0 ? " · " + av + " aviso(s)" : " · sin avisos");
            }
            catch (Exception ex) { Registro.Log("explicar: " + ex.Message); }
        }

        void ActualizarSugerencias()
        {
            bool es = Formulas.EnEspanol(Vmx.App);
            var pal = Formulas.PalabraAntes(edFormula.Text, edFormula.CaretIndex);
            var lista = edFormula.Text.TrimStart().StartsWith("=") ? Formulas.Sugerencias(pal, es).ToList() : new List<FuncionXl>();
            lbSugerencias.Items.Clear();
            foreach (var f in lista) lbSugerencias.Items.Add(new ListBoxItem { Content = f.Nombre(es) + f.Sintaxis + "   " + f.Ayuda, Tag = f });
            if (lista.Count > 0)
            {
                lbSugerencias.SelectedIndex = 0;
                sugerencias.IsOpen = true;
                tSintaxis.Text = lista[0].Nombre(es) + lista[0].Sintaxis.Replace(";", Formulas.Separador(Vmx.App)) + " — " + lista[0].Ayuda;
            }
            else
            {
                sugerencias.IsOpen = false;
                var f = FuncionEnCurso(es);
                tSintaxis.Text = f == null ? "" : f.Nombre(es) + f.Sintaxis.Replace(";", Formulas.Separador(Vmx.App)) + " — " + f.Ayuda;
            }
        }

        /// <summary>La función cuyos paréntesis contienen el cursor (para mostrar su sintaxis).</summary>
        FuncionXl FuncionEnCurso(bool es)
        {
            var t = edFormula.Text;
            int nivel = 0;
            for (int i = Math.Min(edFormula.CaretIndex, t.Length) - 1; i >= 0; i--)
            {
                if (t[i] == ')') nivel++;
                else if (t[i] == '(')
                {
                    if (nivel > 0) { nivel--; continue; }
                    int j = i;
                    while (j > 0 && (char.IsLetter(t[j - 1]) || t[j - 1] == '.')) j--;
                    var nombre = t.Substring(j, i - j);
                    return Formulas.Catalogo.FirstOrDefault(f => f.Nombre(es).Equals(nombre, StringComparison.OrdinalIgnoreCase) || f.Ingles.Equals(nombre, StringComparison.OrdinalIgnoreCase));
                }
            }
            return null;
        }

        void TeclaFormula(object s, KeyEventArgs e)
        {
            if (sugerencias.IsOpen && lbSugerencias.Items.Count > 0)
            {
                if (e.Key == Key.Down) { lbSugerencias.SelectedIndex = Math.Min(lbSugerencias.Items.Count - 1, lbSugerencias.SelectedIndex + 1); e.Handled = true; return; }
                if (e.Key == Key.Up) { lbSugerencias.SelectedIndex = Math.Max(0, lbSugerencias.SelectedIndex - 1); e.Handled = true; return; }
                if (e.Key == Key.Tab || e.Key == Key.Enter) { InsertarSugerencia(); e.Handled = true; return; }
                if (e.Key == Key.Escape) { sugerencias.IsOpen = false; e.Handled = true; return; }
            }
            if (e.Key == Key.Enter) { e.Handled = true; _ = Accion(AplicarFormula); }
            else if (e.Key == Key.Escape) { cargando = true; edFormula.Text = formulaOriginal; cargando = false; ExplicarFormula(); e.Handled = true; }
        }

        void InsertarSugerencia()
        {
            if (!(lbSugerencias.SelectedItem is ListBoxItem it) || !(it.Tag is FuncionXl f)) return;
            bool es = Formulas.EnEspanol(Vmx.App);
            var pal = Formulas.PalabraAntes(edFormula.Text, edFormula.CaretIndex);
            int ini = edFormula.CaretIndex - pal.Length;
            var nombre = f.Nombre(es) + "(";
            edFormula.Text = edFormula.Text.Substring(0, ini) + nombre + edFormula.Text.Substring(edFormula.CaretIndex);
            edFormula.CaretIndex = ini + nombre.Length;
            sugerencias.IsOpen = false;
            edFormula.Focus();
        }

        /// <summary>Recibe el texto armado en la ventana Procesar objetos: si el editor está vacío o no es fórmula lo reemplaza;
        /// si ya hay una fórmula, lo inserta en el cursor (sin repetir el =). No se escribe en la celda hasta pulsar Aplicar.</summary>
        public void InsertarEnFormula(string texto)
        {
            if (string.IsNullOrEmpty(texto)) return;
            expFormula.IsExpanded = true;
            var actual = edFormula.Text ?? "";
            if (actual.Trim().Length == 0 || !actual.TrimStart().StartsWith("="))
            {
                edFormula.Text = texto;
                edFormula.CaretIndex = edFormula.Text.Length;
            }
            else
            {
                var t = texto.TrimStart('=');
                int i = edFormula.SelectionStart, n = edFormula.SelectionLength;
                if (i <= 0 && n == 0) i = actual.Length;   // sin cursor elegido: al final
                var nuevo = actual.Remove(i, n).Insert(i, t);
                if (!nuevo.TrimStart().StartsWith("=")) { nuevo = "=" + nuevo.TrimStart(); i++; }   // la selección se llevó el "="
                edFormula.Text = nuevo;
                edFormula.CaretIndex = Math.Min(nuevo.Length, i + t.Length);
            }
            edFormula.Focus();
            edFormula.BringIntoView();
            Estado("Texto insertado en el editor de fórmula. Revisa y pulsa Aplicar en la celda.");
        }

        void Insertar(string texto)
        {
            if (!edFormula.Text.TrimStart().StartsWith("=")) edFormula.Text = "=" + edFormula.Text;
            int i = Math.Max(edFormula.CaretIndex, edFormula.Text.Length > 0 && edFormula.CaretIndex == 0 ? edFormula.Text.Length : edFormula.CaretIndex);
            edFormula.Text = edFormula.Text.Insert(i, texto);
            edFormula.CaretIndex = i + texto.Length;
            edFormula.Focus();
        }

        void Envolver(string funcion, string arg)
        {
            var t = edFormula.Text.Trim();
            var sep = Formulas.Separador(Vmx.App);
            var cuerpoF = t.StartsWith("=") ? t.Substring(1) : t;
            if (cuerpoF.Length == 0) return;
            edFormula.Text = "=" + funcion + "(" + cuerpoF + sep + arg + ")";
            edFormula.Focus();
            edFormula.CaretIndex = edFormula.Text.Length;
        }

        void UsarMedido()
        {
            if (dato == null || !lv.Resultados.TryGetValue(dato.Clave, out var r) || r.Valor == null) { Estado("Mide la celda primero."); return; }
            edFormula.Text = r.Valor.Value.ToString("0.####", CultureInfo.CurrentCulture);
        }

        async Task AplicarFormula()
        {
            var texto = Formulas.ConIgual(edFormula.Text);   // si es una operación sin "=", se le pone
            if (texto != edFormula.Text) { cargando = true; edFormula.Text = texto; cargando = false; }
            sugerencias.IsOpen = false;
            int f = fila, c = col;
            string hoja = hojaSel;
            var wb = lv.Wb;
            string error = null;
            await Vmx.EnMacro(() =>
            {
                try
                {
                    var ws = (Excel.Worksheet)wb.Worksheets[hoja];
                    ((Excel.Range)ws.Cells[f, c]).FormulaLocal = texto;
                }
                catch (Exception ex) { error = ex.Message; }
            });
            if (error != null) { Estado("Excel no aceptó la fórmula: revisa paréntesis, separadores (" + Formulas.Separador(Vmx.App) + ") y nombres de función."); return; }
            formulaOriginal = texto;
            Estado("Fórmula aplicada en " + RefXl.Ref(f, c) + ".");
            Mostrar();
        }

        // ============================================================ nota

        string ClaveNota => hojaSel + "!" + RefXl.Ref(fila, col);

        void CargarNotas()
        {
            PartidaXl p = dato?.Partida ?? (lv != null && lv.Analizado && string.Equals(hojaSel, lv.Hoja, StringComparison.OrdinalIgnoreCase) ? lv.PartidaDe(fila) : null);
            ResumenNotas(lv?.Nota(ClaveNota));
            vNotas.Cargar(lv, ClaveNota, RefXl.Ref(fila, col), p, dato?.Valor);
            vIndice.Cargar(lv, p);
        }

        void ResumenNotas(NotaVmt n)
        {
            int c = n?.Entradas.Count ?? 0;
            tabNotas.Header = c == 0 ? "Notas" : "Notas (" + c + ")";
            if (c == 0) { tNotasResumen.Text = "Esta celda aún no tiene notas."; return; }
            var u = n.Entradas[c - 1];
            tNotasResumen.Text = c + (c == 1 ? " nota" : " notas") + (n.Pendientes > 0 ? " · " + n.Pendientes + " pendiente(s)" : "") + " · última: " + u.Titulo + " (" + u.Fecha.ToString("yyyy-MM-dd") + ")";
        }

        /// <summary>Imagen del panel completo (con todas las secciones, sin recorte del desplazamiento), para soporte y documentación.</summary>
        public void Capturar(string ruta)
        {
            var w = Math.Max(380, ActualWidth - 20);
            cuerpo.Measure(new Size(w, double.PositiveInfinity));
            var h = cuerpo.DesiredSize.Height;
            var dpi = 1.5;
            var rtb = new System.Windows.Media.Imaging.RenderTargetBitmap((int)(w * dpi), (int)(h * dpi), 96 * dpi, 96 * dpi, PixelFormats.Pbgra32);
            var dv = new DrawingVisual();
            using (var dc = dv.RenderOpen())
            {
                dc.DrawRectangle(Tema.B("Fondo"), null, new Rect(0, 0, w, h));
                dc.DrawRectangle(new VisualBrush(cuerpo) { Stretch = Stretch.None, AlignmentX = AlignmentX.Left, AlignmentY = AlignmentY.Top }, null, new Rect(0, 0, cuerpo.ActualWidth, cuerpo.ActualHeight));
            }
            rtb.Render(dv);
            var enc = new System.Windows.Media.Imaging.PngBitmapEncoder();
            enc.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(rtb));
            using (var fs = System.IO.File.Create(ruta)) enc.Save(fs);
        }
        /// <summary>Marca en la lista de partidas las celdas que usan los objetos de AutoCAD.</summary>
        public void MostrarCeldasDeObjetos(List<DatoXl> ds, int objetos)
        {
            Estado(objetos + " objeto(s) → " + (ds.Count == 0 ? "ninguna celda los usa (según la última medición)." : string.Join(", ", ds.Select(d => (d.Partida?.Codigo ?? "") + " " + d.Etiqueta))));
        }
    }
}
