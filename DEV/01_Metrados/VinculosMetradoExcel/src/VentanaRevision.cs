// Ventana de seguimiento de revisión celda por celda en Excel (VMX 0.6.0), homóloga a la paleta VMTSEC / VMTREV de AutoCAD.
// Funciona de forma 100% independiente de AutoCAD (sin errores ni bloqueos si AutoCAD está cerrado) y guarda los Grupos de
// Revisión dentro del libro (DatosInternos.GruposRevision -> urn:coad:vinculosmetrado:1 + .vmx.json).
// Al marcar un estado, aplica el color oficial de la paleta de metrados a la celda en Excel y permite restaurar con "Quitar marca".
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
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using VinculosMetrado;
using Excel = Microsoft.Office.Interop.Excel;

namespace VinculosMetradoExcel
{
    public sealed class VentanaRevision : Window
    {
        // Corre en su propio hilo STA con Dispatcher.Run() (igual que VentanaProcesar)
        // para que la cola de mensajes nativa de Excel JAMÁS intercepte las teclas al escribir comentarios o buscar.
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
                    if (w0.IsLoaded)
                    {
                        _ = w0.CargarLibroAsync();
                        if (w0.WindowState == WindowState.Minimized) w0.WindowState = WindowState.Normal;
                        w0.Activate();
                    }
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

        readonly ComboBox cbGrupo = new ComboBox { MinWidth = 200 };
        readonly TextBlock tLibro = new TextBlock { FontSize = 11.5, TextTrimming = TextTrimming.CharacterEllipsis };
        readonly TextBlock tResumen = new TextBlock { TextWrapping = TextWrapping.Wrap, FontSize = 11.5, Margin = new Thickness(0, 4, 0, 2) };
        readonly ProgressBar barra = new ProgressBar { Height = 6, Maximum = 1, Margin = new Thickness(0, 2, 0, 6) };
        readonly ComboBox cbVista = new ComboBox { Width = 122 };
        readonly ComboBox cbCampo = new ComboBox { Width = 104, Margin = new Thickness(6, 0, 0, 0), ToolTip = "Dónde buscar el texto" };
        readonly ComboBox cbComentario = new ComboBox { Width = 158, Margin = new Thickness(6, 0, 0, 0), ToolTip = "Mostrar según tengan o no comentario" };
        readonly ComboBox cbOrden = new ComboBox { Width = 158, ToolTip = "Orden de la lista: lo siguen Anterior, Siguiente y el paso automático" };
        readonly Button bSentido = new Button { Width = 30, Margin = new Thickness(4, 0, 0, 0), Padding = new Thickness(0, 3, 0, 3), ToolTip = "Invertir el orden" };
        readonly TextBox edBuscar = new TextBox();
        readonly CheckBox ckAvanzar = new CheckBox { Content = "Pasar a la siguiente al marcar", Margin = new Thickness(0, 4, 12, 0), ToolTip = "Al poner un estado, elige la celda siguiente de la lista (según el filtro y el orden)" };
        readonly ListBox lista = new ListBox { SelectionMode = SelectionMode.Extended, Margin = new Thickness(0, 4, 0, 4) };
        readonly Border bAvisoOcultos = new Border { Margin = new Thickness(0, 2, 0, 4), Padding = new Thickness(8, 6, 8, 6), CornerRadius = new CornerRadius(5), BorderThickness = new Thickness(1), BorderBrush = new SolidColorBrush(Color.FromRgb(0xD9, 0x7A, 0x06)), Visibility = Visibility.Collapsed };
        readonly TextBlock tAvisoOcultos = new TextBlock { TextWrapping = TextWrapping.Wrap, FontSize = 11.5 };
        readonly Button btnMostrarOcultos = new Button { Content = "Mostrar ocultos / Encender capa en AutoCAD", Margin = new Thickness(0, 4, 0, 0), Padding = new Thickness(8, 3, 8, 3), HorizontalAlignment = HorizontalAlignment.Left };
        List<string> ultimosHandlesOcultos = new List<string>();
        string ultimoDwgOcultos = "";
        readonly TextBlock tDetalle = new TextBlock { TextWrapping = TextWrapping.Wrap, FontSize = 11.5, Margin = new Thickness(0, 2, 0, 4) };
        readonly TextBox edComentario = new TextBox { AcceptsReturn = true, TextWrapping = TextWrapping.Wrap, Height = 56, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, IsReadOnly = true, Cursor = Cursors.Hand, ToolTip = "Doble clic (o botón ✎ Editar) para editar el comentario · Ctrl+Enter guarda · Esc cancela" };
        readonly Button bEditarNota = new Button { Content = "✎ Editar comentario", Padding = new Thickness(8, 2, 8, 2), Margin = new Thickness(0, 0, 4, 2), ToolTip = "Activa o guarda la edición del comentario (también con doble clic sobre el texto)" };
        readonly Border bNotas = new Border { BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(5), Padding = new Thickness(8, 5, 8, 6), Margin = new Thickness(0, 2, 0, 4) };
        readonly TextBlock tNotas = new TextBlock { FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center };
        readonly StackPanel pNotas = new StackPanel();
        readonly ScrollViewer sNotas = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, MaxHeight = 150 };
        readonly CheckBox ckResolver = new CheckBox { Content = "Resolver la nota al aprobar", VerticalAlignment = VerticalAlignment.Center, ToolTip = "Al marcar la celda como Aprobada o No aplica, sus notas abiertas quedan también resueltas. Desactívala para aprobar la celda y dejar la nota abierta." };
        readonly CheckBox ckFijar = new CheckBox { Content = "📌 Siempre visible", IsChecked = false, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(6, 0, 0, 0), ToolTip = "Mantiene esta ventana por encima de Excel mientras recorres las celdas" };
        readonly CheckBox ckPintar = new CheckBox { Content = "Cambiar color de celda en Excel", IsChecked = true, Margin = new Thickness(0, 4, 12, 0) };
        readonly CheckBox ckNotaVmt = new CheckBox { Content = "Guardar comentario en Notas VMT", IsChecked = false, Margin = new Thickness(0, 4, 12, 0), ToolTip = "Agrega una entrada en el historial de Notas VMT de la celda al comentar" };
        readonly CheckBox ckCad = new CheckBox { Content = "Encuadrar en AutoCAD (si está conectado)", IsChecked = LibroVmt.Cad.Conectado, Margin = new Thickness(0, 4, 0, 0), ToolTip = "Opcional y no bloqueante: si AutoCAD no está conectado, no muestra error" };
        readonly TextBlock tPie = new TextBlock { FontSize = 11.5, TextWrapping = TextWrapping.Wrap };

        LibroVmt lv;
        string libroNombre = "", libroRuta = "", libroHoja = "";
        GrupoRevision grupo;
        bool cargando, comentarioEditado, editandoNota;
        string comentarioAntes = "";
        bool marcando;
        DateTime avanzo;            // un doble clic en un estado marcaría también la siguiente, sin haberla visto
        int hueco;

        VentanaRevision()
        {
            Title = "Revisión de metrados por grupos — MLINK";
            Width = 540; Height = Math.Min(900, SystemParameters.WorkArea.Height);  MinWidth = 420; MinHeight = 520;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            ShowInTaskbar = true;
            Tema.Llenar(Resources);
            SetResourceReference(BackgroundProperty, "Fondo");
            SetResourceReference(ForegroundProperty, "Texto");
            FontFamily = new FontFamily("Segoe UI Variable Text, Segoe UI");
            FontSize = 12.5;
            SourceInitialized += (a, b) => Tema.BarraDe(this);

            var raiz = new DockPanel { Margin = new Thickness(10) };

            // pie de estado
            var pie = new Border { Padding = new Thickness(8, 5, 8, 5), BorderThickness = new Thickness(0, 1, 0, 0), Margin = new Thickness(-10, 6, -10, -10), Child = tPie };
            pie.SetResourceReference(Border.BackgroundProperty, "Superficie");
            pie.SetResourceReference(Border.BorderBrushProperty, "Borde");
            tPie.SetResourceReference(TextBlock.ForegroundProperty, "Texto2");
            DockPanel.SetDock(pie, Dock.Bottom);
            raiz.Children.Add(pie);

            // cabecera y grupo
            var top = new StackPanel();
            var filaLib = new DockPanel();
            ckFijar.Click += (s, e) => { Topmost = ckFijar.IsChecked == true; };
            DockPanel.SetDock(ckFijar, Dock.Right);
            filaLib.Children.Add(ckFijar);
            tLibro.SetResourceReference(TextBlock.ForegroundProperty, "Texto2");
            tLibro.VerticalAlignment = VerticalAlignment.Center;
            filaLib.Children.Add(tLibro);
            top.Children.Add(filaLib);

            var filaGrupo = new DockPanel { Margin = new Thickness(0, 4, 0, 4) };
            var bAct = Btn("↻", "Recargar grupos del libro activo", () => _ = CargarLibroAsync());
            DockPanel.SetDock(bAct, Dock.Right);
            filaGrupo.Children.Add(bAct);
            cbGrupo.SelectionChanged += (s, e) =>
            {
                if (cargando || !(cbGrupo.SelectedItem is ComboBoxItem it)) return;
                grupo = lv?.Internos.GruposRevision.FirstOrDefault(x => x.Id == (string)it.Tag);
                hueco = 0;
                ActualizarResumenYLista();
            };
            filaGrupo.Children.Add(cbGrupo);
            top.Children.Add(filaGrupo);

            var bGrupos = new WrapPanel { Margin = new Thickness(0, 0, 0, 4) };
            bGrupos.Children.Add(Btn("+ Desde partida", "Crea un grupo de revisión con todas las celdas de la partida activa (detectando sus colores actuales)", () => _ = CrearDesdePartida(), true));
            bGrupos.Children.Add(Btn("+ Desde selección", "Agrega las celdas seleccionadas en Excel al grupo activo (o crea uno nuevo)", () => _ = AgregarDesdeSeleccion()));
            bGrupos.Children.Add(Btn("+ Grupo vacío", "Crea un grupo de revisión nuevo", () => _ = CrearGrupoVacio()));
            bGrupos.Children.Add(Btn("Borrar grupo", "Elimina el grupo de revisión actual", () => _ = BorrarGrupo()));
            bGrupos.Children.Add(Btn("Exportar CSV", "Guarda el avance del grupo en un CSV junto al libro", ExportarCsv));
            top.Children.Add(bGrupos);

            tResumen.SetResourceReference(TextBlock.ForegroundProperty, "Texto2");
            top.Children.Add(tResumen);
            top.Children.Add(barra);

            // filtros
            foreach (var v in MotorRevision.Vistas) cbVista.Items.Add(v);
            cbVista.SelectedIndex = 0;
            cbVista.SelectionChanged += (s, e) => { Listar(); hueco = 0; };
            edBuscar.TextChanged += (s, e) => { Listar(); hueco = 0; };
            foreach (var v in MotorRevision.Campos) cbCampo.Items.Add(v);
            foreach (var v in MotorRevision.FiltrosComentario) cbComentario.Items.Add(v);
            foreach (var v in MotorRevision.Ordenes) cbOrden.Items.Add(v);
            cbComentario.SelectedIndex = 0;
            cbOrden.SelectedItem = MotorRevision.Ordenes.Contains(Vmx.Pref.OrdenRevision) ? Vmx.Pref.OrdenRevision : MotorRevision.OrdenGrupo;
            bSentido.Content = Vmx.Pref.OrdenRevisionAlReves ? "↓" : "↑";
            var hBuscar = VistaNotas.ConHint(edBuscar, "");
            var pista = (TextBlock)((Grid)hBuscar).Children[1];
            cbCampo.SelectionChanged += (s, e) =>
            {
                var c = cbCampo.SelectedItem as string;
                pista.Text = c == MotorRevision.EnCelda ? "F350, F350:L360, F, 350…" : c == MotorRevision.EnElemento ? "Buscar en el elemento…"
                           : c == MotorRevision.EnComentario ? "Buscar en el comentario…" : "Buscar en todo…";
                edBuscar.ToolTip = c == MotorRevision.EnCelda ? "Celda (F350), columna (F), fila (350) o rango (F350:L360, F:H, 350:360). Varias: sepáralas con coma o espacio."
                           : c == MotorRevision.EnTodo ? "Busca en celda, elemento, columna, valor, estado y comentario" : pista.Text;
                if (edBuscar.Text.Length > 0) Listar();
                hueco = 0;
            };
            cbCampo.SelectedIndex = 0;
            cbComentario.SelectionChanged += (s, e) => { Listar(); hueco = 0; };
            cbOrden.SelectionChanged += (s, e) => { Vmx.Pref.OrdenRevision = cbOrden.SelectedItem as string ?? MotorRevision.OrdenGrupo; Vmx.Pref.Guardar(); Listar(); hueco = 0; };
            bSentido.Click += (s, e) =>
            {
                Vmx.Pref.OrdenRevisionAlReves = !Vmx.Pref.OrdenRevisionAlReves;
                bSentido.Content = Vmx.Pref.OrdenRevisionAlReves ? "↓" : "↑";
                Vmx.Pref.Guardar(); Listar(); hueco = 0;
            };
            var filt = new DockPanel();
            hBuscar.Margin = new Thickness(6, 0, 0, 0);
            DockPanel.SetDock(cbVista, Dock.Left); DockPanel.SetDock(cbCampo, Dock.Left);
            filt.Children.Add(cbVista); filt.Children.Add(cbCampo); filt.Children.Add(hBuscar);
            top.Children.Add(filt);
            var filt2 = new WrapPanel { Margin = new Thickness(0, 4, 0, 0) };
            filt2.Children.Add(cbOrden); filt2.Children.Add(bSentido); filt2.Children.Add(cbComentario);
            top.Children.Add(filt2);

            DockPanel.SetDock(top, Dock.Top);
            raiz.Children.Add(top);

            // parte inferior: aviso ocultos, navegación, detalle, comentario y botones de estado
            var bot = new StackPanel();
            var spAv = new StackPanel();
            spAv.Children.Add(tAvisoOcultos);
            btnMostrarOcultos.Click += (s, e) => _ = MostrarOcultosCad();
            spAv.Children.Add(btnMostrarOcultos);
            bAvisoOcultos.Child = spAv;
            bAvisoOcultos.SetResourceReference(Border.BackgroundProperty, "AcentoSuave");
            bot.Children.Add(bAvisoOcultos);

            // notas guardadas de la celda: encima de los botones, para que «Siguiente» no se mueva al cambiar su alto
            var notas = new StackPanel();
            var cabNotas = new DockPanel();
            ckResolver.IsChecked = Vmx.Pref.ResolverNotasAlAprobar;
            ckResolver.Checked += GuardarResolver; ckResolver.Unchecked += GuardarResolver;
            void GuardarResolver(object s, RoutedEventArgs e) { Vmx.Pref.ResolverNotasAlAprobar = ckResolver.IsChecked == true; Vmx.Pref.Guardar(); }
            DockPanel.SetDock(ckResolver, Dock.Right);
            cabNotas.Children.Add(ckResolver); cabNotas.Children.Add(tNotas);
            notas.Children.Add(cabNotas);
            sNotas.Content = pNotas;
            notas.Children.Add(sNotas);
            bNotas.Child = notas;
            bNotas.SetResourceReference(Border.BackgroundProperty, "Superficie");
            bNotas.SetResourceReference(Border.BorderBrushProperty, "Borde");
            bot.Children.Add(bNotas);
            SizeChanged += (s, e) => sNotas.MaxHeight = Math.Max(70, Math.Min(260, ActualHeight * 0.18));
            Activated += (s, e) => MostrarNotas();      // pudieron cambiar en el panel

            var nav = new System.Windows.Controls.Primitives.UniformGrid { Rows = 1, Margin = new Thickness(0, 2, 0, 4) };
            nav.Children.Add(Btn("◀ Anterior", "Celda anterior de la lista", () => Mover(-1)));
            nav.Children.Add(Btn("◎ Ir (Excel/CAD)", "Lleva a la celda en Excel y encuadra sus objetos en AutoCAD (funciona también sobre la misma fila)", () => _ = IrACeldaElegida(true), true));
            nav.Children.Add(Btn("Siguiente ▶", "Celda siguiente de la lista", () => Mover(1)));
            nav.Children.Add(Btn("Quitar celda", "Quita las celdas seleccionadas de este grupo", () => _ = QuitarItems()));
            bot.Children.Add(nav);

            var filaDet = new DockPanel { Margin = new Thickness(0, 2, 0, 2) };
            bEditarNota.Click += (s, e) => AlternarEdicionNota();
            DockPanel.SetDock(bEditarNota, Dock.Right);
            filaDet.Children.Add(bEditarNota);
            tDetalle.SetResourceReference(TextBlock.ForegroundProperty, "Texto2");
            filaDet.Children.Add(tDetalle);
            bot.Children.Add(filaDet);

            edComentario.TextChanged += (s, e) => { if (!cargando) comentarioEditado = true; };
            edComentario.MouseDoubleClick += (s, e) => { if (!editandoNota) ActivarEdicionNota(true); };
            edComentario.PreviewKeyDown += (s, e) =>
            {
                if (!editandoNota) return;
                if (e.Key == Key.Enter && (Keyboard.Modifiers & ModifierKeys.Control) == ModifierKeys.Control)
                {
                    e.Handled = true;
                    _ = GuardarNotaEditada();
                }
                else if (e.Key == Key.Escape)
                {
                    e.Handled = true;
                    cargando = true; edComentario.Text = comentarioAntes; comentarioEditado = false; cargando = false;
                    ActivarEdicionNota(false);
                    Pie("Edición del comentario cancelada.");
                }
            };
            bot.Children.Add(VistaNotas.ConHint(edComentario, "Doble clic o «✎ Editar comentario» para agregar comentario…"));

            var opts = new WrapPanel { Margin = new Thickness(0, 2, 0, 4) };
            ckAvanzar.IsChecked = Vmx.Pref.AvanzarAlMarcar;
            ckAvanzar.Checked += GuardarAvanzar; ckAvanzar.Unchecked += GuardarAvanzar;
            void GuardarAvanzar(object s, RoutedEventArgs e) { Vmx.Pref.AvanzarAlMarcar = ckAvanzar.IsChecked == true; Vmx.Pref.Guardar(); }
            opts.Children.Add(ckAvanzar); opts.Children.Add(ckPintar); opts.Children.Add(ckNotaVmt); opts.Children.Add(ckCad);
            bot.Children.Add(opts);

            var estGrid = new System.Windows.Controls.Primitives.UniformGrid { Rows = 2, Columns = 3, Margin = new Thickness(0, 2, 0, 4) };
            var estados = new[]
            {
                (EstadoRevisionMetrado.Aprobada, "✔ Aprobada", "Aprobada — pinta la celda en Verde (#E2EFDA)"),
                (EstadoRevisionMetrado.Directo, "● Directo", "Dato directo del plano — pinta la celda en Azul (#DDEBF7)"),
                (EstadoRevisionMetrado.Supuesto, "◆ Supuesto", "Supuesto / criterio — pinta la celda en Naranja (#FCE4D6)"),
                (EstadoRevisionMetrado.Revisar, "⚑ Revisar", "Pendiente / sin verificar — pinta la celda en Amarillo (#FFEB9C)"),
                (EstadoRevisionMetrado.Alerta, "⚠ Alerta", "Alerta / error / sobrante — pinta la celda en Rojo (#FFC7CE)"),
                (EstadoRevisionMetrado.NoAplica, "— No aplica", "No aplica — pinta la celda en Gris (#D9D9D9)"),
            };
            foreach (var (est, lbl, tip) in estados)
            {
                var eLocal = est;
                var b = new Button
                {
                    Content = lbl, ToolTip = tip, Margin = new Thickness(2), Padding = new Thickness(6, 6, 6, 6),
                    Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString(EstadoRevisionMetrado.HexBoton(eLocal))),
                    Foreground = Brushes.White, FontWeight = FontWeights.SemiBold,
                };
                b.Click += (s, ev) => _ = Marcar(eLocal);
                estGrid.Children.Add(b);
            }
            bot.Children.Add(estGrid);

            var acc2 = new System.Windows.Controls.Primitives.UniformGrid { Rows = 1 };
            acc2.Children.Add(Btn("Solo comentario", "Guarda el comentario sin cambiar el estado ni el color", () => _ = Marcar("Solocomentario")));
            acc2.Children.Add(Btn("Quitar marca (sin color)", "Quita la marca y restaura el color anterior / sin relleno", () => _ = Marcar("Quitar")));
            bot.Children.Add(acc2);

            DockPanel.SetDock(bot, Dock.Bottom);
            raiz.Children.Add(bot);

            // lista central virtualizada
            VirtualizingPanel.SetIsVirtualizing(lista, true);
            lista.HorizontalContentAlignment = HorizontalAlignment.Stretch;
            lista.SelectionChanged += (s, e) => { if (!cargando) { OcultarAvisoOcultos(); Detalle(); if (lista.SelectedItems.Count == 1) _ = IrACeldaElegida(false); } };
            // Doble clic y Enter siempre saltan a Excel y AutoCAD aunque la fila ya estuviera seleccionada
            lista.MouseDoubleClick += (s, e) => { if (!cargando && lista.SelectedItems.Count >= 1) _ = IrACeldaElegida(true); };
            lista.KeyDown += (s, e) => { if (!cargando && e.Key == Key.Enter && lista.SelectedItems.Count >= 1) { _ = IrACeldaElegida(true); e.Handled = true; } };
            raiz.Children.Add(lista);

            Content = raiz;
            _ = CargarLibroAsync();
        }

        static Button Btn(string txt, string tip, Action acc, bool primario = false)
        {
            var b = new Button { Content = txt, ToolTip = tip, Margin = new Thickness(0, 0, 4, 2), Padding = new Thickness(8, 3, 8, 3) };
            if (primario) b.SetResourceReference(StyleProperty, "Primario");
            b.Click += (s, e) => { try { acc(); } catch (Exception ex) { Registro.Log("VentanaRevision: " + ex); } };
            return b;
        }

        void Pie(string s) => tPie.Text = s;

        public async Task CargarLibroAsync()
        {
            LibroVmt actual = null;
            string nom = "", ruta = "", hoja = "";
            try
            {
                await Vmx.EnMacro(() =>
                {
                    actual = Vmx.Actual;
                    if (actual != null)
                    {
                        try { nom = actual.Wb.Name ?? ""; } catch { }
                        try { ruta = actual.Ruta ?? ""; } catch { }
                        hoja = actual.Hoja ?? "";
                    }
                });
            }
            catch (Exception ex) { Registro.Log("VentanaRevision.CargarLibro: " + ex.Message); }

            lv = actual; libroNombre = nom; libroRuta = ruta; libroHoja = hoja;
            if (lv == null)
            {
                tLibro.Text = "No hay un libro abierto en Excel.";
                cbGrupo.Items.Clear(); lista.Items.Clear(); tResumen.Text = "";
                return;
            }
            tLibro.Text = libroNombre + (string.IsNullOrEmpty(libroHoja) ? "" : " · hoja " + libroHoja);
            var idPrev = grupo?.Id;
            var gs = lv.Internos.GruposRevision;
            grupo = gs.FirstOrDefault(x => x.Id == idPrev) ?? gs.FirstOrDefault();

            cargando = true;
            cbGrupo.Items.Clear();
            foreach (var g in gs)
                cbGrupo.Items.Add(new ComboBoxItem { Content = g.Nombre + " (" + g.Items.Count + ")", Tag = g.Id, IsSelected = g.Id == grupo?.Id });
            cargando = false;

            ActualizarResumenYLista();
        }

        void ActualizarResumenYLista()
        {
            if (grupo == null)
            {
                tResumen.Text = "Sin grupos de revisión en este libro. Pulsa «+ Desde partida» o «+ Desde selección» para crear uno.";
                barra.Value = 0;
                lista.Items.Clear();
                Detalle();
                return;
            }
            var r = MotorRevision.Resumir(grupo);
            barra.Value = r.PctCerrado;
            tResumen.Text = r.Total + " celdas · " + r.PorRevisar + " por revisar · "
                + r.Aprobadas + " ✔ · " + r.Directo + " ● · " + r.Supuesto + " ◆ · " + r.Revisar + " ⚑ · " + r.Alerta + " ⚠ · " + r.NoAplica + " — ("
                + r.PctCerrado.ToString("P0", CultureInfo.CurrentCulture) + " cerrado)";
            Listar();
        }

        void Listar()
        {
            var antes = new HashSet<string>(lista.SelectedItems.OfType<ListBoxItem>().Select(i => ((ItemRevision)i.Tag).Id));
            int pos = lista.SelectedIndex;
            cargando = true;
            try
            {
                lista.Items.Clear();
                if (grupo != null)
                {
                    foreach (var it in EnLista())
                    {
                        var sp = new DockPanel();
                        var col = (Color)ColorConverter.ConvertFromString(EstadoRevisionMetrado.HexBoton(it.Estado));
                        var chip = new TextBlock { Text = EstadoRevisionMetrado.Icono(it.Estado), Foreground = new SolidColorBrush(col), FontWeight = FontWeights.Bold, Width = 18, VerticalAlignment = VerticalAlignment.Center };
                        DockPanel.SetDock(chip, Dock.Left);
                        sp.Children.Add(chip);
                        if (!string.IsNullOrEmpty(it.ValorTexto))
                        {
                            var tv = new TextBlock { Text = it.ValorTexto, FontSize = 11.5, Margin = new Thickness(6, 0, 2, 0), VerticalAlignment = VerticalAlignment.Center, Opacity = 0.85 };
                            tv.SetResourceReference(TextBlock.ForegroundProperty, "Texto2");
                            DockPanel.SetDock(tv, Dock.Right);
                            sp.Children.Add(tv);
                        }
                        var tb = new TextBlock { TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center };
                        tb.Inlines.Add(new System.Windows.Documents.Run(it.Etiqueta) { FontWeight = FontWeights.SemiBold });
                        var brTexto2 = TryFindResource("Texto2") as Brush ?? Brushes.Gray;
                        if (!string.IsNullOrEmpty(it.Columna)) tb.Inlines.Add(new System.Windows.Documents.Run(" · " + it.Columna) { Foreground = brTexto2 });
                        if (!string.IsNullOrEmpty(it.Elemento)) tb.Inlines.Add(new System.Windows.Documents.Run(" — " + it.Elemento));
                        if (!string.IsNullOrEmpty(it.Comentario)) tb.Inlines.Add(new System.Windows.Documents.Run(" «" + it.Comentario + "»") { FontStyle = FontStyles.Italic });
                        sp.Children.Add(tb);

                        var lbi = new ListBoxItem { Content = sp, Tag = it, Padding = new Thickness(4, 3, 4, 3) };
                        lista.Items.Add(lbi);
                        if (antes.Contains(it.Id)) lbi.IsSelected = true;
                    }
                }
                if (lista.SelectedItems.Count == 0 && pos >= 0) hueco = pos;
            }
            finally { cargando = false; }
            Detalle();
        }

        /// <summary>Celdas del grupo que pasan los filtros, en el orden elegido.</summary>
        List<ItemRevision> EnLista() => MotorRevision.Ordenar(
            MotorRevision.Filtrar(grupo.Items, cbVista.SelectedItem as string, cbCampo.SelectedItem as string, edBuscar.Text, cbComentario.SelectedItem as string),
            cbOrden.SelectedItem as string, Vmx.Pref.OrdenRevisionAlReves);

        /// <summary>Tras poner un estado, elige la celda que venía después (y con eso la muestra en Excel y en AutoCAD).</summary>
        string Avanzar(List<string> antes, HashSet<string> marcadas)
        {
            avanzo = DateTime.UtcNow;
            var ahora = lista.Items.OfType<ListBoxItem>().ToList();
            var id = MotorRevision.SiguienteId(antes, marcadas, new HashSet<string>(ahora.Select(x => ((ItemRevision)x.Tag).Id)));
            cargando = true; lista.SelectedItems.Clear(); cargando = false;
            if (id == null)
            {
                hueco = lista.Items.Count;
                Detalle();
                return ahora.Count == 0 ? " No queda ninguna en la lista." : " Era la última de la lista: quedan " + ahora.Count + " antes.";
            }
            int i = ahora.FindIndex(x => ((ItemRevision)x.Tag).Id == id);
            lista.SelectedIndex = i;
            lista.ScrollIntoView(lista.Items[i]);
            return " Sigue " + ((ItemRevision)ahora[i].Tag).Etiqueta + ".";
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
            if (marcando || comentarioEditado || lista.SelectedItems.Count == 0) return;      // con una nota a medio escribir se conserva la fila
            if (Elegidos().Any(x => string.Equals(ClaveBase(x.Id), clave, StringComparison.OrdinalIgnoreCase))) return;
            hueco = lista.SelectedIndex + 1;       // «Siguiente» continúa desde donde estaba
            cargando = true; lista.SelectedItems.Clear(); cargando = false;
            OcultarAvisoOcultos();
            Detalle();
            Pie("");
        }

        List<ItemRevision> Elegidos() => lista.SelectedItems.OfType<ListBoxItem>().Select(i => (ItemRevision)i.Tag).ToList();

        void Detalle()
        {
            var l = Elegidos();
            var it = l.Count == 1 ? l[0] : null;
            var nObj = it == null ? 0 : HandlesDeItem(it).Count;
            tDetalle.Text = grupo == null ? "Crea un grupo para comenzar la revisión celda por celda."
                : l.Count == 0 && lista.Items.Count == 0 ? "Ninguna celda cumple el filtro."
                : l.Count == 0 ? lista.Items.Count + " celda(s) en la lista. Elige una o pulsa Siguiente."
                : it == null ? l.Count + " celdas elegidas. El estado y color se aplican a todas."
                : it.Etiqueta + " (" + (string.IsNullOrEmpty(it.Estado) ? "Sin marca" : it.Estado) + ")"
                  + (it.Columna.Length > 0 ? " · " + it.Columna : "")
                  + (it.ValorTexto.Length > 0 ? " · Valor: " + it.ValorTexto : "")
                  + (nObj > 0 ? " · " + nObj + " obj. CAD" : "")
                  + (it.Elemento.Length > 0 ? "\n" + it.Elemento : "");
            cargando = true;
            edComentario.Text = it?.Comentario ?? "";
            comentarioAntes = edComentario.Text;
            comentarioEditado = false;
            cargando = false;
            ActivarEdicionNota(false);
            MostrarNotas();
        }

        string notasVistas;

        /// <summary>Notas de las celdas elegidas. No toca el comentario, que puede estar a medio escribir.</summary>
        void MostrarNotas()
        {
            var l = Elegidos();
            var n = new List<(string et, string clave, EntradaNota e)>();
            try { if (lv != null) foreach (var it in l) n.AddRange(lv.NotasDeCelda(ClaveBase(it.Id)).Select(x => (it.Etiqueta, x.clave, x.e))); }
            catch (InvalidOperationException) { return; }      // Excel las estaba cambiando: se vuelve a mostrar al terminar
            var firma = string.Join("|", l.Select(x => x.Id)) + "#" + string.Join("|", n.Select(x => x.clave + x.e.Id + x.e.Resuelta + x.e.Tipo + x.e.Titulo + x.e.Texto));
            if (firma == notasVistas) return;
            notasVistas = firma;
            int abiertas = n.Count(x => x.e.PorResolver);
            tNotas.Text = l.Count == 0 ? "Notas" : n.Count == 0 ? (l.Count == 1 ? "Sin notas en esta celda" : "Sin notas en estas celdas")
                : (l.Count == 1 ? "Notas de " + l[0].Etiqueta : "Notas de " + l.Count + " celdas") + " · " + n.Count + (abiertas > 0 ? " · " + abiertas + (abiertas == 1 ? " abierta" : " abiertas") : " · ninguna abierta");
            pNotas.Children.Clear();
            foreach (var (et, clave, e) in n.Take(30)) pNotas.Children.Add(Nota(l.Count > 1 ? et : "", clave, e));
            if (n.Count > 30) pNotas.Children.Add(new TextBlock { Text = "Y " + (n.Count - 30) + " más.", FontSize = 11.5, Margin = new Thickness(0, 6, 0, 0) });
            sNotas.ScrollToTop();
            // el espacio de notas cambia de alto: la fila elegida debe seguir a la vista
            if (lista.SelectedItem != null) Dispatcher.InvokeAsync(() => { if (lista.SelectedItem != null) lista.ScrollIntoView(lista.SelectedItem); }, DispatcherPriority.Background);
        }

        UIElement Nota(string et, string clave, EntradaNota e)
        {
            var sp = new StackPanel { Margin = new Thickness(0, 6, 0, 0) };
            var cab = new DockPanel();
            if (e.PorResolver || e.Resuelta)
            {
                var b = Btn(e.Resuelta ? "↺ Reabrir" : "✓ Resolver", e.Resuelta ? "Vuelve a dejar la nota abierta" : "Da la nota por resuelta sin cambiar el estado de la celda", () => _ = CambiarResuelta(clave, e));
                b.Padding = new Thickness(6, 1, 6, 1); b.FontSize = 11.5;
                DockPanel.SetDock(b, Dock.Right);
                cab.Children.Add(b);
            }
            var (fondo, marca) = TarjetaNota.Estilo(e);
            var chip = new Border
            {
                CornerRadius = new CornerRadius(8), Padding = new Thickness(7, 1, 7, 1), Margin = new Thickness(0, 0, 6, 0), VerticalAlignment = VerticalAlignment.Center,
                Background = (Brush)new BrushConverter().ConvertFromString(fondo),
                Child = new TextBlock { Text = marca + e.Tipo, FontSize = 11, FontWeight = FontWeights.SemiBold, Foreground = Brushes.Black },
            };
            DockPanel.SetDock(chip, Dock.Left);
            cab.Children.Add(chip);
            cab.Children.Add(new TextBlock { Text = (et.Length > 0 ? et + " · " : "") + e.Titulo, ToolTip = e.Titulo, FontWeight = FontWeights.SemiBold, TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center });
            sp.Children.Add(cab);
            var meta = new TextBlock { Text = e.Fecha.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture) + (e.Autor.Length > 0 ? " · " + e.Autor : "") + (e.Resuelta ? " · resuelta" : ""), FontSize = 11, Margin = new Thickness(0, 1, 0, 2) };
            meta.SetResourceReference(TextBlock.ForegroundProperty, "Texto2");
            sp.Children.Add(meta);
            if (e.Texto.Trim() != e.Titulo.Trim()) sp.Children.Add(Markdown.Render(e.Texto, 12));
            return sp;
        }

        async Task CambiarResuelta(string clave, EntradaNota e)
        {
            var libro = lv; bool nueva = !e.Resuelta;
            if (libro == null) return;
            try
            {
                bool ok = false;
                await Vmx.EnMacro(() => ok = libro.CambiarEntrada(clave, e.Id, e.Titulo, e.Tipo, e.Texto, nueva));
                Vmx.EnUi(() => { Vmx.Panel?.Mostrar(); return Task.CompletedTask; });
                MostrarNotas();
                Pie(!ok ? "Esa nota ya no existe." : nueva ? "Nota resuelta. El estado de la celda no cambió." : "Nota reabierta.");
            }
            catch (Exception ex) { Registro.Log("VentanaRevision.CambiarResuelta: " + ex); Pie("⚠ No se pudo cambiar la nota: " + ex.Message); }
        }

        void ActivarEdicionNota(bool editar)
        {
            editandoNota = editar;
            edComentario.IsReadOnly = !editar;
            edComentario.Cursor = editar ? Cursors.IBeam : Cursors.Hand;
            edComentario.BorderThickness = new Thickness(editar ? 2 : 1);
            if (editar)
            {
                edComentario.SetResourceReference(BorderBrushProperty, "Acento");
                bEditarNota.Content = "✔ Guardar comentario";
                bEditarNota.SetResourceReference(StyleProperty, "Primario");
                edComentario.Focus();
                edComentario.CaretIndex = edComentario.Text.Length;
                Pie("Editando comentario · Ctrl+Enter o «✔ Guardar comentario» para guardar · Esc para cancelar.");
            }
            else
            {
                edComentario.SetResourceReference(BorderBrushProperty, "Borde");
                bEditarNota.Content = "✎ Editar comentario";
                bEditarNota.ClearValue(StyleProperty);
            }
        }

        void AlternarEdicionNota()
        {
            if (Elegidos().Count == 0) { Pie("Elige primero una celda de la lista."); return; }
            if (!editandoNota) ActivarEdicionNota(true);
            else _ = GuardarNotaEditada();
        }

        async Task GuardarNotaEditada()
        {
            if (comentarioEditado) await Marcar("Solocomentario");
            ActivarEdicionNota(false);
        }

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
            if (r == null || (r.Ok && !r.HayOcultos && r.Faltan == 0))
            {
                OcultarAvisoOcultos();
                return;
            }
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
                // Mantener la ventana de revisión enfocada al recorrer la lista (sin perder el scroll visible en Excel)
                if (!forzarCad && eraActiva)
                    try { Activate(); } catch { }
            }
            // En doble clic / botón Ir / Enter: llevar también a AutoCAD si hay objetos (auto-conecta si AutoCAD está abierto)
            if (ckCad.IsChecked == true || forzarCad)
            {
                if (!LibroVmt.Cad.Conectado && forzarCad)
                    try { await LibroVmt.Cad.Buscar_YConectar(); } catch { }
                if (!LibroVmt.Cad.Conectado)
                {
                    if (forzarCad) Pie(it.Etiqueta + " seleccionada en Excel (AutoCAD no conectado).");
                    return;
                }
                var hs = l.SelectMany(x => HandlesDeItem(x))
                          .Where(h => !string.IsNullOrWhiteSpace(h)).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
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
                else if (forzarCad)
                {
                    Pie(it.Etiqueta + " seleccionada en Excel (sin objetos CAD vinculados).");
                }
            }
        }

        List<string> HandlesDeCelda(string clave)
        {
            var hs = new List<string>();
            if (lv == null) return hs;
            foreach (var c in lv.Proyecto.Celdas)
            {
                if (string.Equals(ClaveBase(c.Clave), clave, StringComparison.OrdinalIgnoreCase))
                {
                    if (c.Regla?.Handles != null) hs.AddRange(c.Regla.Handles);
                    if (c.Objetos != null) hs.AddRange(c.Objetos.Select(o => o.Handle));
                    if (lv.Resultados.TryGetValue(c.Clave, out var r) && r?.Handles != null) hs.AddRange(r.Handles);
                }
            }
            return hs.Where(h => !string.IsNullOrWhiteSpace(h)).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        }

        void Mover(int paso)
        {
            if (lista.Items.Count == 0) return;
            int i = lista.SelectedIndex < 0 ? Math.Max(0, Math.Min(lista.Items.Count - 1, paso > 0 ? hueco : hueco - 1)) : Math.Max(0, Math.Min(lista.Items.Count - 1, lista.SelectedIndex + paso));
            if (i == lista.SelectedIndex) { _ = IrACeldaElegida(); return; }
            cargando = true; lista.SelectedItems.Clear(); cargando = false;
            lista.SelectedIndex = i;
            lista.ScrollIntoView(lista.Items[i]);
        }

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
            if (accion == "Solocomentario" && !comentarioEditado) { Pie("Escribe primero el comentario."); return; }
            bool pintar = ckPintar.IsChecked == true;
            bool guardarNota = ckNotaVmt.IsChecked == true;
            bool resolver = ckResolver.IsChecked == true;
            int resueltas = 0;
            string com = comentarioEditado ? edComentario.Text.Trim() : null;
            var wb = lv.Wb;
            var libro = lv;
            var grp = grupo;
            var antes = lista.Items.OfType<ListBoxItem>().Select(x => ((ItemRevision)x.Tag).Id).ToList();

            await Vmx.EnMacro(() =>
            {
                foreach (var it in l)
                {
                    if (LibroVmt.ParteDeClave(it.Id, out var hoja, out int f, out int c))
                    {
                        Excel.Range rng = null;
                        try { rng = (Excel.Range)((Excel.Worksheet)wb.Worksheets[hoja]).Cells[f, c]; } catch { }
                        if (rng != null && pintar)
                        {
                            // Guardar color previo la primera vez para poder restaurarlo con Quitar marca
                            if (it.ColorPrevioExcel == null)
                            {
                                try
                                {
                                    int pat = Convert.ToInt32(rng.Interior.Pattern);
                                    it.ColorPrevioExcel = pat == -4142 ? -1 : Convert.ToInt32(rng.Interior.Color);
                                }
                                catch { it.ColorPrevioExcel = -1; }
                            }
                            if (accion == "Quitar")
                            {
                                if (it.ColorPrevioExcel == null || it.ColorPrevioExcel == -1) rng.Interior.Pattern = -4142;
                                else rng.Interior.Color = it.ColorPrevioExcel.Value;
                            }
                            else if (accion != "Solocomentario")
                            {
                                int bgr = EstadoRevisionMetrado.BgrExcel(accion);
                                if (bgr >= 0) rng.Interior.Color = bgr;
                            }
                        }
                    }

                    if (accion == "Quitar") it.QuitarMarca();
                    else if (accion == "Solocomentario") it.Marcar(null, com, Environment.UserName, DateTime.Now, false);
                    else it.Marcar(accion, com, Environment.UserName, DateTime.Now, true);

                    if (guardarNota && !string.IsNullOrWhiteSpace(com))
                    {
                        string tipoNota = accion == EstadoRevisionMetrado.Alerta || accion == EstadoRevisionMetrado.Revisar ? TiposNota.Pendiente
                                        : accion == EstadoRevisionMetrado.Supuesto ? TiposNota.Supuesto : TiposNota.Revision;
                        libro.AgregarNota(it.Id, "Revisión (" + (string.IsNullOrEmpty(it.Estado) ? "Nota" : it.Estado) + ")", tipoNota, com, Environment.UserName);
                    }
                    // la revisión queda cerrada (Aprobada o No aplica): también sus notas
                    if (resolver && accion != "Quitar" && accion != "Solocomentario" && !it.PendienteRevision) resueltas += libro.ResolverNotas(ClaveBase(it.Id));
                }
                grp.Actualizado = DateTime.Now;
                libro.Guardar();
            });

            Vmx.EnUi(() => { Vmx.Panel?.Mostrar(); return Task.CompletedTask; });
            ActualizarResumenYLista();
            bool avanzar = ckAvanzar.IsChecked == true && accion != "Solocomentario" && accion != "Quitar" && grupo == grp;
            var sigue = avanzar ? Avanzar(antes, new HashSet<string>(l.Select(x => x.Id))) : "";
            Pie((l.Count == 1 ? l[0].Etiqueta + " actualizada" : l.Count + " celdas actualizadas") + " en «" + grp.Nombre + "»." + (resueltas == 0 ? "" : resueltas == 1 ? " Su nota quedó resuelta." : " " + resueltas + " notas resueltas.") + sigue);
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
                    if (c != null && string.Equals(((Excel.Worksheet)c.Worksheet).Name, lv.Hoja, StringComparison.OrdinalIgnoreCase))
                        p = lv.PartidaDe(c.Row);
                }
                catch { }
            });
            p = p ?? lv.Partidas.FirstOrDefault();
            if (p == null) { Pie("No se detectaron partidas en la hoja. Pulsa «Analizar hoja»."); return; }

            var nombre = PedirTexto("Crear grupo desde partida", "Nombre del grupo de revisión:", p.Codigo + " - " + p.Nombre);
            if (string.IsNullOrWhiteSpace(nombre)) return;

            var nuevo = new GrupoRevision { Nombre = nombre.Trim(), Partida = p.Codigo, Hoja = lv.Hoja };
            var vistos = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            await Vmx.EnMacro(() =>
            {
                Excel.Worksheet ws = null;
                try { ws = (Excel.Worksheet)lv.Wb.Worksheets[lv.Hoja]; } catch { }
                // Agrupar por celda base (sin .sub) para revisar celda por celda
                foreach (var d in lv.DatosDe(p))
                {
                    var clave = d.Hoja + "!" + d.Ref;
                    if (!vistos.Add(clave)) continue;
                    string estadoIni = "";
                    var hs = HandlesDeCelda(clave);
                    int? colorPrev = null;
                    string valTxt = d.Valor.ToString("0.###", CultureInfo.CurrentCulture);
                    bool esFormulaDerivada = false;
                    if (ws != null)
                    {
                        try
                        {
                            var rng = (Excel.Range)ws.Cells[d.Fila, d.Col];
                            // Excluir celdas cuya fórmula solo referencia otras celdas (p. ej. =ROUNDDOWN(J/K,0)+1 o =+J161) y no tienen vínculo CAD
                            if ((bool)rng.HasFormula)
                            {
                                var form = rng.Formula as string ?? "";
                                if (Analizador.Literales(form, false) == null && hs.Count == 0) esFormulaDerivada = true;
                            }
                            if (!esFormulaDerivada)
                            {
                                int pat = Convert.ToInt32(rng.Interior.Pattern);
                                if (pat != -4142)
                                {
                                    int bgr = Convert.ToInt32(rng.Interior.Color);
                                    colorPrev = bgr;
                                    estadoIni = EstadoRevisionMetrado.DesdeBgrExcel(bgr);
                                }
                                else colorPrev = -1;
                            }
                        }
                        catch { }
                    }
                    if (esFormulaDerivada) continue;
                    var ultNota = lv.Nota(clave)?.Entradas.LastOrDefault();
                    nuevo.Items.Add(new ItemRevision
                    {
                        Id = clave, Etiqueta = d.Ref, Partida = p.Codigo, Elemento = d.Descripcion, Columna = d.Encabezado,
                        ValorTexto = valTxt, Handles = hs, Estado = estadoIni, EstadoInicial = estadoIni,
                        ColorPrevioExcel = colorPrev, Comentario = ultNota?.Titulo ?? "",
                    });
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
                grupo = new GrupoRevision { Nombre = nom.Trim(), Hoja = libroHoja };
                await Vmx.EnMacro(() => { lv.Internos.GruposRevision.Add(grupo); });
            }
            int agregadas = 0;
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
                        if (++lim > 500) break;
                        string r = RefXl.Ref(c.Row, c.Column);
                        string clave = ws.Name + "!" + r;
                        if (grupo.Item(clave) != null) continue;
                        string est = ""; int colorPrev = -1;
                        try
                        {
                            if (Convert.ToInt32(c.Interior.Pattern) != -4142) { colorPrev = Convert.ToInt32(c.Interior.Color); est = EstadoRevisionMetrado.DesdeBgrExcel(colorPrev); }
                        }
                        catch { }
                        string val = "";
                        try { val = Convert.ToString(c.Text) ?? ""; } catch { }
                        string elem = "";
                        try { elem = Convert.ToString(((Excel.Range)ws.Cells[c.Row, 1]).Text) ?? ""; } catch { }
                        grupo.Items.Add(new ItemRevision
                        {
                            Id = clave, Etiqueta = r, Partida = grupo.Partida, Elemento = elem.Trim(),
                            ValorTexto = val.Trim(), Handles = HandlesDeCelda(clave), Estado = est, EstadoInicial = est, ColorPrevioExcel = colorPrev,
                        });
                        agregadas++;
                    }
                }
                if (agregadas > 0) { grupo.Actualizado = DateTime.Now; lv.Guardar(); }
            });
            await CargarLibroAsync();
            Pie(agregadas + " celda(s) agregadas a «" + grupo.Nombre + "».");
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

        async Task BorrarGrupo()
        {
            if (lv == null || grupo == null) return;
            if (MessageBox.Show(this, "¿Eliminar el grupo «" + grupo.Nombre + "»? No cambia los colores que ya tienen las celdas.", "MLINK", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
            var g = grupo;
            await Vmx.EnMacro(() => { lv.Internos.GruposRevision.Remove(g); lv.Guardar(); });
            grupo = null;
            await CargarLibroAsync();
            Pie("Grupo eliminado.");
        }

        async Task QuitarItems()
        {
            var l = Elegidos();
            if (lv == null || grupo == null || l.Count == 0) return;
            var ids = new HashSet<string>(l.Select(x => x.Id), StringComparer.OrdinalIgnoreCase);
            await Vmx.EnMacro(() => { grupo.Items.RemoveAll(x => ids.Contains(x.Id)); grupo.Actualizado = DateTime.Now; lv.Guardar(); });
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
            File.WriteAllText(ruta, MotorRevision.ExportarCsv(grupo, libroNombre), new UTF8Encoding(true));
            Pie("Exportado a " + Path.GetFileName(ruta));
        }

        string PedirTexto(string titulo, string pregunta, string defecto)
        {
            var dlg = new Window
            {
                Title = titulo, Width = 380, SizeToContent = SizeToContent.Height, Owner = this,
                WindowStartupLocation = WindowStartupLocation.CenterOwner, ResizeMode = ResizeMode.NoResize,
            };
            Tema.Llenar(dlg.Resources);
            dlg.SetResourceReference(BackgroundProperty, "Fondo");
            dlg.SetResourceReference(ForegroundProperty, "Texto");
            var sp = new StackPanel { Margin = new Thickness(12) };
            sp.Children.Add(new TextBlock { Text = pregunta, Margin = new Thickness(0, 0, 0, 6) });
            var tb = new TextBox { Text = defecto ?? "", Padding = new Thickness(4) };
            sp.Children.Add(tb);
            var bp = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 12, 0, 0) };
            var ok = new Button { Content = "Aceptar", Width = 84, IsDefault = true, Margin = new Thickness(0, 0, 6, 0) };
            ok.SetResourceReference(StyleProperty, "Primario");
            var can = new Button { Content = "Cancelar", Width = 84, IsCancel = true };
            ok.Click += (s, e) => { dlg.DialogResult = true; dlg.Close(); };
            bp.Children.Add(ok); bp.Children.Add(can);
            sp.Children.Add(bp);
            dlg.Content = sp;
            tb.SelectAll(); tb.Focus();
            return dlg.ShowDialog() == true ? tb.Text : null;
        }
    }
}
