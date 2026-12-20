// Ventana independiente "Exportar datos" (WPF, comando EXD): barra lateral con secciones, columnas y su configuración
// lado a lado, y vista previa en vivo abajo. Los botones de exportación envían comandos para quedar en el historial de U.
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Data;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Markup;
using System.Windows.Media;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using Entity = Autodesk.AutoCAD.DatabaseServices.Entity;
using OpenMode = Autodesk.AutoCAD.DatabaseServices.OpenMode;
using SysDataTable = System.Data.DataTable;
using WpfVis = System.Windows.Visibility;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Application;
using AcCore = Autodesk.AutoCAD.ApplicationServices.Core.Application;
using WinForms = System.Windows.Forms;

namespace ExportarDatos.Interfaz
{
    public static class Ventana
    {
        static VentanaExportar actual;
        static bool suscritoTema;

        public static void Mostrar()
        {
            if (actual == null)
            {
                actual = new VentanaExportar();
                actual.Closed += (s, e) => actual = null;
                if (!suscritoTema)
                {
                    AcCore.SystemVariableChanged += (s, e) =>
                    {
                        if (string.Equals(e.Name, "COLORTHEME", StringComparison.OrdinalIgnoreCase))
                            try { actual?.Dispatcher.Invoke(() => actual.AplicarTema()); } catch { }
                    };
                    suscritoTema = true;
                }
                AcApp.ShowModelessWindow(actual);
            }
            else
            {
                if (actual.WindowState == WindowState.Minimized) actual.WindowState = WindowState.Normal;
                actual.Show();
                actual.Activate();
            }
            actual.Cargar();
        }

        public static void RestablecerTamano()
        {
            try { if (File.Exists(ArchivoGeometria)) File.Delete(ArchivoGeometria); } catch { }
            actual?.TamanoPorDefecto();
        }

        public static void NotificarResultado(Resultado r)
        {
            try { actual?.Dispatcher.BeginInvoke((Action)(() => actual?.MostrarResultadoExterno(r))); } catch { }
        }

        internal static string ArchivoGeometria => Path.Combine(Estado.Carpeta, "ventana.txt");

        // ------------------------------------------------------------- tomar datos de un objeto (comando EXDTOMAR)

        internal static Action<List<(string, string)>, string> Pendiente;
        internal static bool PendienteVarias;
        internal static string PendienteTitulo = "Propiedades del objeto";

        internal static void PedirObjeto(string titulo, bool varias, Action<List<(string, string)>, string> alElegir)
        {
            Pendiente = alElegir; PendienteVarias = varias; PendienteTitulo = titulo;
            var doc = AcCore.DocumentManager.MdiActiveDocument;
            if (doc == null) return;
            doc.SendStringToExecute("_EXDTOMAR ", true, false, false);
            try { Autodesk.AutoCAD.Internal.Utils.SetFocusToDwgView(); } catch { }
        }

        /// <summary>Lo ejecuta el comando EXDTOMAR: designar un objeto y elegir propiedades.</summary>
        internal static void Tomar()
        {
            var accion = Pendiente;
            Pendiente = null;
            var doc = AcCore.DocumentManager.MdiActiveDocument;
            if (doc == null) return;
            var r = doc.Editor.GetEntity("\nDesigne un objeto de muestra: ");
            if (r.Status != PromptStatus.OK) return;
            List<(string, string)> props; string tipo;
            using (var tr = doc.Database.TransactionManager.StartTransaction())
            {
                var e = (Entity)tr.GetObject(r.ObjectId, OpenMode.ForRead);
                props = Propiedades.Catalogo(tr, e);
                Propiedades.Leer(tr, e, "Tipo", out tipo, out _);
                tr.Commit();
            }
            var elegidas = SelectorPropiedad.Elegir(PendienteTitulo + " (" + tipo + ")", props, PendienteVarias);
            if (elegidas == null || accion == null) return;
            accion(elegidas, tipo);
            try { actual?.Activate(); } catch { }
        }
    }

    public sealed class VentanaExportar : Window
    {
        bool cargando;
        bool modificado;
        Plantilla P => Estado.Actual;

        // Vista previa en vivo
        List<LoteDatos> lotesPreview;
        Resultado resultadoPreview;
        bool previewDesdeExterno;

        // Controles principales
        readonly FrameworkElement raiz;
        ComboBox cboPlantilla, cboProp, cboProceso, cboOrden, cboAsoc, cboFormato, cboSepSalida;
        TextBox txtDesc, txtFactor, txtDecimales, txtPrefijo, txtSufijo, txtSep, txtRuta, txtAltura;
        TextBlock lblMod, lblEstado, lblModo, lblColSel, lblAyudaProp, lblAyudaProceso, lblAyudaAcc, lblPreviewInfo, lblPaso;
        RadioButton rbLotes, rbConjunto, navPlantilla, navColumnas, navSalida, navAcciones, navLisp;
        RadioButton subObjetos, subDato, subVarios, rbTodas, rbAlguna;
        CheckBox chkDesplegar, chkGuia, chkPorElemento, chkAplicarAcc;
        CheckBox chkVista, chkEncab, chkLote, chkComa, chkOrdenGuia, chkAgregar, chkAbrir, chkResaltar, chkSeleccion;
        UIElement secPlantilla, secColumnas, secSalida, secAcciones, secLisp;
        UIElement pagObjetos, pagDato, pagVarios;
        Border panelDetalle;
        DataGrid gCols, gReglas, gAcc, gPreview;
        DataGridComboBoxColumn colReglaOp, colAccTipo, colAccCol;
        ListBox lstLisp;
        Button btnExportar, btnMenu, btnMenuProp;

        readonly ObservableCollection<FilaColumnaVM> colsVM = new ObservableCollection<FilaColumnaVM>();
        readonly ObservableCollection<FilaReglaVM> reglasVM = new ObservableCollection<FilaReglaVM>();
        readonly ObservableCollection<FilaAccionVM> accVM = new ObservableCollection<FilaAccionVM>();

        static readonly string[] NombresProceso = { "Lista (todos)", "Únicos", "Primero", "Último", "Suma", "Promedio", "Mínimo", "Máximo", "Cantidad", "Cantidad de únicos" };
        static readonly string[] AyudasProceso =
        {
            "Todos los valores separados por el separador, en el orden elegido.",
            "Los valores distintos, sin repetir (p. ej. las capas usadas).",
            "Solo el primer valor según el orden elegido.",
            "Solo el último valor según el orden elegido.",
            "Suma de los valores numéricos (p. ej. área total del lote).",
            "Promedio de los valores numéricos.",
            "El menor valor numérico.",
            "El mayor valor numérico.",
            "Cuántos objetos aportan a la columna.",
            "Cuántos valores distintos hay.",
        };
        static readonly string[] NombresOrden = { "Como se designaron", "X (izquierda → derecha)", "Y (arriba → abajo)", "Valor ascendente", "Valor descendente" };
        static readonly string[] NombresAsociacion = { "El más cercano", "Dentro del contorno" };

        readonly Action alCambiarEstado;

        public VentanaExportar()
        {
            Title = "Exportar datos · CoAD";
            MinWidth = 880;
            MinHeight = 620;
            ShowInTaskbar = true;
            WindowStartupLocation = WindowStartupLocation.Manual;

            raiz = (FrameworkElement)XamlReader.Parse(VentanaXaml.Construir());
            Content = raiz;
            AplicarTema();
            CargarGeometria();
            EnlazarControles();

            alCambiarEstado = () => { try { Dispatcher.BeginInvoke((Action)Cargar); } catch { } };
            Estado.Cambio += alCambiarEstado;

            PreviewKeyDown += (s, e) =>
            {
                if (e.Key == Key.S && Keyboard.Modifiers == ModifierKeys.Control) { Guardar(); e.Handled = true; }
            };
            Closing += (s, e) =>
            {
                GuardarGeometria();
                Estado.Cambio -= alCambiarEstado;
            };
        }

        public void AplicarTema() => VentanaXaml.AplicarRecursos(Resources, Plugin.TemaOscuro());

        T F<T>(string nombre) where T : class => raiz.FindName(nombre) as T;

        Columna ColActual
        {
            get
            {
                int i = gCols?.SelectedIndex ?? -1;
                return i >= 0 && P != null && i < P.Columnas.Count ? P.Columnas[i] : null;
            }
        }

        void Cambio(bool refrescarPreview = true)
        {
            if (cargando) return;
            modificado = true;
            Estado.SinGuardar = true;
            if (lblMod != null) lblMod.Text = "● sin guardar";
            Resumen();
            if (refrescarPreview) ActualizarVistaPrevia();
        }

        // ============================================================= enlace de controles

        void EnlazarControles()
        {
            // Barra superior
            cboPlantilla = F<ComboBox>("cboPlantilla");
            lblMod = F<TextBlock>("lblMod");
            rbLotes = F<RadioButton>("rbLotes");
            rbConjunto = F<RadioButton>("rbConjunto");
            btnMenu = F<Button>("btnMenu");

            cboPlantilla.SelectionChanged += (s, e) =>
            {
                if (cargando) return;
                var n = cboPlantilla.SelectedItem as string;
                if (n == null || n == P.Nombre) return;
                if (modificado && MessageBox.Show(this, "La plantilla \"" + P.Nombre + "\" tiene cambios sin guardar. ¿Descartarlos?", "Exportar datos", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes)
                { cargando = true; cboPlantilla.SelectedItem = P.Nombre; cargando = false; return; }
                if (!Estado.Cargar(n, out var err)) MessageBox.Show(this, err, "Exportar datos");
                modificado = false;
            };
            F<Button>("btnGuardar").Click += (s, e) => Guardar();
            F<Button>("btnNueva").Click += (s, e) => Nueva(false);
            btnMenu.Click += (s, e) => MostrarMenuPlantilla();

            rbLotes.Checked += (s, e) => { if (!cargando) { P.Modo = ModoIngreso.Lotes; Cambio(); } };
            rbConjunto.Checked += (s, e) => { if (!cargando) { P.Modo = ModoIngreso.Conjunto; Cambio(); } };

            // Navegación lateral
            navPlantilla = F<RadioButton>("navPlantilla");
            navColumnas = F<RadioButton>("navColumnas");
            navSalida = F<RadioButton>("navSalida");
            navAcciones = F<RadioButton>("navAcciones");
            navLisp = F<RadioButton>("navLisp");
            secPlantilla = F<UIElement>("secPlantilla");
            secColumnas = F<UIElement>("secColumnas");
            secSalida = F<UIElement>("secSalida");
            secAcciones = F<UIElement>("secAcciones");
            secLisp = F<UIElement>("secLisp");
            lblEstado = F<TextBlock>("lblEstado");

            void MostrarSeccion(UIElement cual)
            {
                secPlantilla.Visibility = cual == secPlantilla ? WpfVis.Visible : WpfVis.Collapsed;
                secColumnas.Visibility = cual == secColumnas ? WpfVis.Visible : WpfVis.Collapsed;
                secSalida.Visibility = cual == secSalida ? WpfVis.Visible : WpfVis.Collapsed;
                secAcciones.Visibility = cual == secAcciones ? WpfVis.Visible : WpfVis.Collapsed;
                secLisp.Visibility = cual == secLisp ? WpfVis.Visible : WpfVis.Collapsed;
                if (cual == secAcciones) CargarAcciones();
                Resumen();
            }
            navPlantilla.Checked += (s, e) => MostrarSeccion(secPlantilla);
            navColumnas.Checked += (s, e) => MostrarSeccion(secColumnas);
            navSalida.Checked += (s, e) => MostrarSeccion(secSalida);
            navAcciones.Checked += (s, e) => MostrarSeccion(secAcciones);
            navLisp.Checked += (s, e) => MostrarSeccion(secLisp);

            // Sección Plantilla
            txtDesc = F<TextBox>("txtDesc");
            lblModo = F<TextBlock>("lblModo");
            txtDesc.TextChanged += (s, e) => { if (!cargando) { P.Descripcion = txtDesc.Text; Cambio(false); } };
            F<Button>("btnPlDuplicar").Click += (s, e) => Nueva(true);
            F<Button>("btnPlRenombrar").Click += (s, e) => Renombrar();
            F<Button>("btnPlGuardarComo").Click += (s, e) => GuardarComo();
            F<Button>("btnPlAbrir").Click += (s, e) => AbrirArchivo();
            F<Button>("btnPlEliminar").Click += (s, e) => Eliminar();
            F<Button>("btnPlCarpeta").Click += (s, e) => Abrir(Estado.CarpetaPlantillas);
            F<Button>("btnPlEjemplos").Click += (s, e) => RestaurarEjemplos();

            // Sección Columnas
            gCols = F<DataGrid>("gCols");
            gCols.ItemsSource = colsVM;
            gCols.SelectionChanged += (s, e) => CargarDetalle();
            gCols.PreviewKeyDown += (s, e) => { if (e.Key == Key.Delete && !(Keyboard.FocusedElement is TextBox)) { QuitarColumna(); e.Handled = true; } };
            F<Button>("btnColObjeto").Click += (s, e) => ColumnaDesdeObjeto();
            F<Button>("btnColVacia").Click += (s, e) => AgregarColumna(null);
            F<Button>("btnColDup").Click += (s, e) => { var c = ColActual; if (c != null) { var n = c.Clonar(); n.Nombre += " 2"; n.Guia = false; AgregarColumna(n); } };
            F<Button>("btnColQuitar").Click += (s, e) => QuitarColumna();
            F<Button>("btnColSubir").Click += (s, e) => MoverColumna(-1);
            F<Button>("btnColBajar").Click += (s, e) => MoverColumna(1);

            // Detalle de columna
            panelDetalle = F<Border>("panelDetalle");
            lblColSel = F<TextBlock>("lblColSel");
            subObjetos = F<RadioButton>("subObjetos");
            subDato = F<RadioButton>("subDato");
            subVarios = F<RadioButton>("subVarios");
            pagObjetos = F<UIElement>("pagObjetos");
            pagDato = F<UIElement>("pagDato");
            pagVarios = F<UIElement>("pagVarios");
            void MostrarSub(UIElement cual)
            {
                pagObjetos.Visibility = cual == pagObjetos ? WpfVis.Visible : WpfVis.Collapsed;
                pagDato.Visibility = cual == pagDato ? WpfVis.Visible : WpfVis.Collapsed;
                pagVarios.Visibility = cual == pagVarios ? WpfVis.Visible : WpfVis.Collapsed;
            }
            subObjetos.Checked += (s, e) => MostrarSub(pagObjetos);
            subDato.Checked += (s, e) => MostrarSub(pagDato);
            subVarios.Checked += (s, e) => MostrarSub(pagVarios);

            // Sub-pestaña Objetos (reglas)
            rbTodas = F<RadioButton>("rbTodas");
            rbAlguna = F<RadioButton>("rbAlguna");
            rbTodas.Checked += (s, e) => { if (!cargando && ColActual != null) { ColActual.TodasLasReglas = true; RefrescarFilaCol(); Cambio(); } };
            rbAlguna.Checked += (s, e) => { if (!cargando && ColActual != null) { ColActual.TodasLasReglas = false; RefrescarFilaCol(); Cambio(); } };
            gReglas = F<DataGrid>("gReglas");
            colReglaOp = (DataGridComboBoxColumn)gReglas.Columns[2];
            colReglaOp.ItemsSource = Patron.Operadores;
            gReglas.ItemsSource = reglasVM;
            gReglas.PreviewKeyDown += (s, e) => { if (e.Key == Key.Delete && !(Keyboard.FocusedElement is TextBox)) { QuitarRegla(); e.Handled = true; } };
            gReglas.ContextMenu = CrearMenuPropiedades(k =>
            {
                var c = ColActual; int idx = gReglas.SelectedIndex;
                if (c == null || idx < 0 || idx >= c.Reglas.Count) return;
                c.Reglas[idx].Propiedad = k;
                CargarReglas(); RefrescarFilaCol(); Cambio();
            });
            F<Button>("btnReglaMas").Click += (s, e) => AgregarRegla(new Regla { Propiedad = "Capa", Operador = "Coincide", Valor = "*" });
            F<Button>("btnReglaObj").Click += (s, e) => ReglasDesdeObjeto();
            F<Button>("btnReglaQuitar").Click += (s, e) => QuitarRegla();

            // Sub-pestaña Dato
            cboProp = F<ComboBox>("cboProp");
            foreach (var k in Propiedades.Todas()) cboProp.Items.Add(k);
            lblAyudaProp = F<TextBlock>("lblAyudaProp");
            cboProp.AddHandler(System.Windows.Controls.Primitives.TextBoxBase.TextChangedEvent, new TextChangedEventHandler((s, e) =>
            {
                if (cargando || ColActual == null) return;
                var txt = (cboProp.Text ?? "").Trim();
                ColActual.Propiedad = txt;
                lblAyudaProp.Text = Propiedades.Ayuda(txt.EndsWith(":") ? txt : txt.Contains(':') ? txt.Substring(0, txt.IndexOf(':') + 1) : txt);
                RefrescarFilaCol(); Cambio();
            }));
            cboProp.SelectionChanged += (s, e) =>
            {
                if (cargando || ColActual == null || cboProp.SelectedItem == null) return;
                var txt = cboProp.SelectedItem.ToString();
                ColActual.Propiedad = txt;
                lblAyudaProp.Text = Propiedades.Ayuda(txt);
                RefrescarFilaCol(); Cambio();
            };
            btnMenuProp = F<Button>("btnMenuProp");
            btnMenuProp.Click += (s, e) =>
            {
                var cm = CrearMenuPropiedades(k => { cboProp.Text = k; cboProp.Focus(); });
                cm.PlacementTarget = btnMenuProp;
                cm.IsOpen = true;
            };
            F<Button>("btnLeerObj").Click += (s, e) =>
                Ventana.PedirObjeto("Elegir el dato a exportar", false, (l, tipo) =>
                {
                    var c = ColActual; if (c == null || l.Count == 0) return;
                    c.Propiedad = l[0].Item1;
                    if (c.Reglas.Count == 0) c.Reglas.Add(new Regla { Propiedad = "Tipo", Operador = "Coincide", Valor = tipo });
                    CargarColumnas(); Cambio();
                });

            txtFactor = F<TextBox>("txtFactor");
            txtDecimales = F<TextBox>("txtDecimales");
            txtPrefijo = F<TextBox>("txtPrefijo");
            txtSufijo = F<TextBox>("txtSufijo");
            txtFactor.TextChanged += (s, e) => { if (!cargando && ColActual != null && Texto.Numero(txtFactor.Text, out var v)) { ColActual.Factor = v; Cambio(); } };
            txtDecimales.TextChanged += (s, e) => { if (!cargando && ColActual != null && int.TryParse(txtDecimales.Text.Trim(), out var d)) { ColActual.Decimales = Math.Max(-1, Math.Min(10, d)); Cambio(); } };
            txtPrefijo.TextChanged += (s, e) => { if (!cargando && ColActual != null) { ColActual.Prefijo = txtPrefijo.Text; Cambio(); } };
            txtSufijo.TextChanged += (s, e) => { if (!cargando && ColActual != null) { ColActual.Sufijo = txtSufijo.Text; Cambio(); } };

            // Sub-pestaña Varios elementos
            cboProceso = F<ComboBox>("cboProceso");
            foreach (var n in NombresProceso) cboProceso.Items.Add(n);
            lblAyudaProceso = F<TextBlock>("lblAyudaProceso");
            cboProceso.SelectionChanged += (s, e) =>
            {
                if (cboProceso.SelectedIndex >= 0) lblAyudaProceso.Text = AyudasProceso[cboProceso.SelectedIndex];
                if (!cargando && ColActual != null && cboProceso.SelectedIndex >= 0) { ColActual.Proceso = (Proceso)cboProceso.SelectedIndex; RefrescarFilaCol(); Cambio(); }
            };
            txtSep = F<TextBox>("txtSep");
            txtSep.TextChanged += (s, e) => { if (!cargando && ColActual != null) { ColActual.Separador = txtSep.Text; Cambio(); } };
            cboOrden = F<ComboBox>("cboOrden");
            foreach (var n in NombresOrden) cboOrden.Items.Add(n);
            cboOrden.SelectionChanged += (s, e) => { if (!cargando && ColActual != null && cboOrden.SelectedIndex >= 0) { ColActual.Orden = (OrdenElementos)cboOrden.SelectedIndex; Cambio(); } };
            chkDesplegar = F<CheckBox>("chkDesplegar");
            chkGuia = F<CheckBox>("chkGuia");
            chkPorElemento = F<CheckBox>("chkPorElemento");
            cboAsoc = F<ComboBox>("cboAsoc");
            foreach (var n in NombresAsociacion) cboAsoc.Items.Add(n);
            chkDesplegar.Click += (s, e) => { if (!cargando && ColActual != null) { ColActual.Desplegar = chkDesplegar.IsChecked == true; RefrescarFilaCol(); Cambio(); } };
            chkGuia.Click += (s, e) =>
            {
                if (cargando || ColActual == null) return;
                bool v = chkGuia.IsChecked == true;
                ColActual.Guia = v;
                if (v) foreach (var o in P.Columnas) if (o != ColActual) o.Guia = false;
                CargarColumnas(); Cambio();
            };
            chkPorElemento.Click += (s, e) => { if (!cargando && ColActual != null) { ColActual.FilaPorElemento = chkPorElemento.IsChecked == true; cboAsoc.IsEnabled = ColActual.Guia && ColActual.FilaPorElemento; Cambio(); } };
            cboAsoc.SelectionChanged += (s, e) => { if (!cargando && ColActual != null && cboAsoc.SelectedIndex >= 0) { ColActual.Asociacion = (Asociacion)cboAsoc.SelectedIndex; Cambio(); } };

            // Sección Salida
            cboFormato = F<ComboBox>("cboFormato");
            foreach (var fmt in Salida.Formatos) cboFormato.Items.Add(fmt);
            cboFormato.SelectionChanged += (s, e) => { if (!cargando && cboFormato.SelectedItem is string f) { P.Salida.Formato = f; Cambio(false); } };
            cboSepSalida = F<ComboBox>("cboSepSalida");
            foreach (var sp in new[] { ";", ",", "tab", "|" }) cboSepSalida.Items.Add(sp);
            cboSepSalida.AddHandler(System.Windows.Controls.Primitives.TextBoxBase.TextChangedEvent, new TextChangedEventHandler((s, e) => { if (!cargando) { P.Salida.Separador = cboSepSalida.Text; Cambio(false); } }));
            cboSepSalida.SelectionChanged += (s, e) => { if (!cargando && cboSepSalida.SelectedItem is string sp) { P.Salida.Separador = sp; Cambio(false); } };
            txtRuta = F<TextBox>("txtRuta");
            txtRuta.TextChanged += (s, e) => { if (!cargando) { P.Salida.Ruta = txtRuta.Text; Cambio(false); } };
            F<Button>("btnRuta").Click += (s, e) =>
            {
                using (var d = new WinForms.SaveFileDialog { Filter = "Todos (*.*)|*.*", FileName = "{DWG}_{PLANTILLA}", OverwritePrompt = false })
                    if (d.ShowDialog(DueñoWinForms()) == WinForms.DialogResult.OK)
                        txtRuta.Text = Path.Combine(Path.GetDirectoryName(d.FileName), Path.GetFileNameWithoutExtension(d.FileName));
            };
            txtAltura = F<TextBox>("txtAltura");
            txtAltura.TextChanged += (s, e) => { if (!cargando && Texto.Numero(txtAltura.Text, out var v)) { P.Salida.AlturaTabla = v; Cambio(false); } };

            chkVista = F<CheckBox>("chkVista");
            chkEncab = F<CheckBox>("chkEncab");
            chkLote = F<CheckBox>("chkLote");
            chkComa = F<CheckBox>("chkComa");
            chkOrdenGuia = F<CheckBox>("chkOrdenGuia");
            chkAgregar = F<CheckBox>("chkAgregar");
            chkAbrir = F<CheckBox>("chkAbrir");
            chkResaltar = F<CheckBox>("chkResaltar");
            chkSeleccion = F<CheckBox>("chkSeleccion");

            chkVista.Click += (s, e) => { if (!cargando) { P.Salida.VistaPrevia = chkVista.IsChecked == true; Cambio(false); } };
            chkEncab.Click += (s, e) => { if (!cargando) { P.Salida.Encabezado = chkEncab.IsChecked == true; Cambio(); } };
            chkLote.Click += (s, e) => { if (!cargando) { P.Salida.ColumnaLote = chkLote.IsChecked == true; Cambio(); } };
            chkComa.Click += (s, e) => { if (!cargando) { P.Salida.ComaDecimal = chkComa.IsChecked == true; Cambio(); } };
            chkOrdenGuia.Click += (s, e) => { if (!cargando) { P.Salida.OrdenarPorGuia = chkOrdenGuia.IsChecked == true; Cambio(); } };
            chkAgregar.Click += (s, e) => { if (!cargando) { P.Salida.Agregar = chkAgregar.IsChecked == true; Cambio(false); } };
            chkAbrir.Click += (s, e) => { if (!cargando) { P.Salida.Abrir = chkAbrir.IsChecked == true; Cambio(false); } };
            chkResaltar.Click += (s, e) => { if (!cargando) { P.Salida.ResaltarLotes = chkResaltar.IsChecked == true; Cambio(false); } };
            chkSeleccion.Click += (s, e) => { if (!cargando) { P.Salida.DejarSeleccion = chkSeleccion.IsChecked == true; Cambio(false); } };

            // Sección Acciones
            gAcc = F<DataGrid>("gAcc");
            colAccTipo = (DataGridComboBoxColumn)gAcc.Columns[1];
            colAccCol = (DataGridComboBoxColumn)gAcc.Columns[2];
            colAccTipo.ItemsSource = Motor.TiposAccion;
            gAcc.ItemsSource = accVM;
            gAcc.SelectionChanged += (s, e) => AyudaAccion();
            lblAyudaAcc = F<TextBlock>("lblAyudaAcc");
            chkAplicarAcc = F<CheckBox>("chkAplicarAcc");
            chkAplicarAcc.Click += (s, e) => { if (!cargando) { P.SinAcciones = chkAplicarAcc.IsChecked != true; Cambio(false); } };
            F<Button>("btnAccMas").Click += (s, e) => { P.Acciones.Add(new Accion { Columna = P.Columnas.FirstOrDefault()?.Nombre ?? "" }); CargarAcciones(); Cambio(false); };
            F<Button>("btnAccQuitar").Click += (s, e) => { int i = gAcc.SelectedIndex; if (i >= 0 && i < P.Acciones.Count) { P.Acciones.RemoveAt(i); CargarAcciones(); Cambio(false); } };
            F<Button>("btnAccSubir").Click += (s, e) => MoverAccion(-1);
            F<Button>("btnAccBajar").Click += (s, e) => MoverAccion(1);

            // Sección LISP
            lstLisp = F<ListBox>("lstLisp");
            F<Button>("btnLispAgregar").Click += (s, e) =>
            {
                using (var d = new WinForms.OpenFileDialog { Filter = "AutoLISP (*.lsp)|*.lsp", Multiselect = true, InitialDirectory = Path.Combine(Estado.CarpetaContenido, "LISP") })
                    if (d.ShowDialog(DueñoWinForms()) == WinForms.DialogResult.OK)
                    { foreach (var f in d.FileNames) if (!P.ArchivosLisp.Contains(f)) P.ArchivosLisp.Add(f); CargarLisp(); Cambio(false); }
            };
            F<Button>("btnLispQuitar").Click += (s, e) => { if (lstLisp.SelectedIndex >= 0) { P.ArchivosLisp.RemoveAt(lstLisp.SelectedIndex); CargarLisp(); Cambio(false); } };
            F<Button>("btnLispCargar").Click += (s, e) => Enviar("EXDCARGARLISP");
            F<Button>("btnLispEjemplos").Click += (s, e) => Abrir(Path.Combine(Estado.CarpetaContenido, "LISP"));
            F<Button>("btnLispGuia").Click += (s, e) => Abrir(Path.Combine(Estado.CarpetaContenido, "GUIA_LISP.md"));

            // Vista previa en vivo
            gPreview = F<DataGrid>("gPreview");
            lblPreviewInfo = F<TextBlock>("lblPreviewInfo");
            F<Button>("btnPrevActualizar").Click += (s, e) => LeerDibujoParaPreview();
            F<Button>("btnPrevCopiar").Click += (s, e) => CopiarVistaPrevia();
            F<Button>("btnPrevLimpiar").Click += (s, e) => { lotesPreview = null; resultadoPreview = null; previewDesdeExterno = false; ActualizarVistaPrevia(); };

            // Barra inferior
            btnExportar = F<Button>("btnExportar");
            lblPaso = F<TextBlock>("lblPaso");
            btnExportar.Click += (s, e) => Enviar("EXDEXPORTAR");
            F<Button>("btnProbar").Click += (s, e) => Enviar("EXDPROBAR");
            F<Button>("btnUltimo").Click += (s, e) => Enviar("EXDULTIMO");
            F<Button>("btnDiag").Click += (s, e) => Enviar("EXDDIAG");
            F<Button>("btnAyuda").Click += (s, e) => Enviar("EXDAYUDA");
        }

        // ============================================================= cargar datos en la interfaz

        public void Cargar()
        {
            if (P == null) return;
            cargando = true;
            try
            {
                cboPlantilla.Items.Clear();
                var l = Estado.Lista();
                if (!l.Contains(P.Nombre)) l.Insert(0, P.Nombre);
                foreach (var x in l) cboPlantilla.Items.Add(x);
                cboPlantilla.SelectedItem = P.Nombre;
                txtDesc.Text = P.Descripcion;
                rbLotes.IsChecked = P.Modo == ModoIngreso.Lotes;
                rbConjunto.IsChecked = P.Modo == ModoIngreso.Conjunto;
                modificado = Estado.RutaActual == null || Estado.SinGuardar;
                lblMod.Text = modificado ? "● sin guardar" : "";

                var o = P.Salida;
                cboFormato.SelectedItem = Salida.Formatos.Contains(o.Formato) ? o.Formato : "CSV";
                cboSepSalida.Text = o.Separador;
                txtRuta.Text = o.Ruta;
                txtAltura.Text = o.AlturaTabla.ToString(Texto.Inv);
                chkComa.IsChecked = o.ComaDecimal; chkEncab.IsChecked = o.Encabezado; chkLote.IsChecked = o.ColumnaLote;
                chkAgregar.IsChecked = o.Agregar; chkAbrir.IsChecked = o.Abrir; chkVista.IsChecked = o.VistaPrevia;
                chkOrdenGuia.IsChecked = o.OrdenarPorGuia; chkResaltar.IsChecked = o.ResaltarLotes; chkSeleccion.IsChecked = o.DejarSeleccion;
                chkAplicarAcc.IsChecked = !P.SinAcciones;
            }
            finally { cargando = false; }

            CargarColumnas();
            CargarAcciones();
            CargarLisp();
            Resumen();
            ActualizarVistaPrevia();
        }

        void Resumen()
        {
            if (P == null || lblEstado == null || btnExportar == null || lblPaso == null) return;
            bool lotes = P.Modo == ModoIngreso.Lotes;
            var guia = P.Columnas.FirstOrDefault(c => c.Guia);
            if (lblModo != null)
                lblModo.Text = lotes
                    ? "Por lotes: designe un grupo de objetos y pulse Enter (una fila). Enter sin designar termina y guarda."
                    : "Conjunto: una sola selección y Enter." + (guia != null && guia.FilaPorElemento ? " Una fila por cada «" + guia.Nombre + "»." : " Todo queda en una fila salvo columna guía con «Una fila por elemento guía».");
            btnExportar.Content = lotes ? "▶ Exportar por lotes" : "▶ Exportar conjunto";
            string destino = P.Salida.Formato == "Tabla" ? "Tabla" : P.Salida.Formato == "Portapapeles" ? "Portapapeles" : P.Salida.Formato;
            int acc = P.SinAcciones ? 0 : P.Acciones.Count(a => a.Usar);
            lblEstado.Text = P.Columnas.Count + " columna(s)" + (guia != null ? "\nGuía: " + guia.Nombre : "") + (acc > 0 ? "\n" + acc + " acción(es)" : "") + "\nSalida: " + destino;
            lblPaso.Text = P.Columnas.Count == 0
                ? "Pulse «+ Desde objeto…» para crear la primera columna."
                : P.Columnas.All(c => string.IsNullOrWhiteSpace(c.Propiedad))
                ? "Elija en «Dato» la propiedad de cada columna."
                : modificado ? "Sin guardar (Ctrl+S). Use «Probar» o «Leer dibujo» para verificar."
                : "Listo: pulse «" + btnExportar.Content.ToString().TrimStart('▶', ' ') + "» o «Probar».";
        }

        void CargarColumnas(int seleccionar = -1)
        {
            int sel = seleccionar >= 0 ? seleccionar : gCols.SelectedIndex;
            cargando = true;
            try
            {
                colsVM.Clear();
                foreach (var c in P.Columnas)
                    colsVM.Add(new FilaColumnaVM(c, () =>
                    {
                        if (cargando) return;
                        if (c.Guia) foreach (var o in P.Columnas) if (o != c) o.Guia = false;
                        Dispatcher.BeginInvoke((Action)(() => { CargarColumnas(P.Columnas.IndexOf(c)); Cambio(); }));
                    }, (viejo, nuevo) =>
                    {
                        if (cargando) return;
                        foreach (var a in P.Acciones) if (a.Columna == viejo) a.Columna = nuevo;
                        lblColSel.Text = "Columna «" + c.Nombre + "»" + (c.Guia ? "  (guía)" : "");
                        Cambio();
                    }, () => { if (!cargando) { CargarDetalle(); Cambio(); } }));
                if (colsVM.Count > 0) gCols.SelectedIndex = Math.Max(0, Math.Min(sel < 0 ? 0 : sel, colsVM.Count - 1));
            }
            finally { cargando = false; }
            CargarDetalle();
        }

        void RefrescarFilaCol()
        {
            int i = gCols.SelectedIndex;
            if (i >= 0 && i < colsVM.Count) colsVM[i].Notificar();
        }

        void CargarDetalle()
        {
            if (cargando) return;
            var c = ColActual;
            panelDetalle.IsEnabled = c != null;
            if (c == null) { reglasVM.Clear(); lblColSel.Text = "Agregue una columna para configurarla aquí."; return; }
            cargando = true;
            try
            {
                lblColSel.Text = "Columna «" + c.Nombre + "»" + (c.Guia ? "  (guía)" : "");
                rbTodas.IsChecked = c.TodasLasReglas;
                rbAlguna.IsChecked = !c.TodasLasReglas;
                cboProp.Text = c.Propiedad;
                lblAyudaProp.Text = Propiedades.Ayuda(c.Propiedad);
                txtFactor.Text = c.Factor.ToString(Texto.Inv);
                txtDecimales.Text = c.Decimales.ToString(CultureInfo.InvariantCulture);
                txtPrefijo.Text = c.Prefijo;
                txtSufijo.Text = c.Sufijo;
                cboProceso.SelectedIndex = (int)c.Proceso;
                lblAyudaProceso.Text = AyudasProceso[(int)c.Proceso];
                txtSep.Text = c.Separador;
                cboOrden.SelectedIndex = (int)c.Orden;
                chkDesplegar.IsChecked = c.Desplegar;
                chkGuia.IsChecked = c.Guia;
                chkPorElemento.IsChecked = c.FilaPorElemento;
                chkPorElemento.IsEnabled = c.Guia;
                cboAsoc.SelectedIndex = (int)c.Asociacion;
                cboAsoc.IsEnabled = c.Guia && c.FilaPorElemento;
            }
            finally { cargando = false; }
            CargarReglas();
        }

        void CargarReglas()
        {
            var c = ColActual;
            if (c == null) return;
            int sel = gReglas.SelectedIndex;
            cargando = true;
            try
            {
                reglasVM.Clear();
                foreach (var r in c.Reglas)
                    reglasVM.Add(new FilaReglaVM(r, () => { if (!cargando) { RefrescarFilaCol(); Cambio(); } }));
                if (reglasVM.Count > 0) gReglas.SelectedIndex = Math.Max(0, Math.Min(sel < 0 ? 0 : sel, reglasVM.Count - 1));
            }
            finally { cargando = false; }
        }

        void CargarAcciones()
        {
            cargando = true;
            try
            {
                var cols = new List<string> { "(todas)" };
                foreach (var c in P.Columnas) if (!cols.Contains(c.Nombre)) cols.Add(c.Nombre);
                foreach (var a in P.Acciones) if (!string.IsNullOrEmpty(a.Columna) && !cols.Contains(a.Columna)) cols.Add(a.Columna);
                colAccCol.ItemsSource = cols;
                accVM.Clear();
                foreach (var a in P.Acciones)
                    accVM.Add(new FilaAccionVM(a, () => { if (!cargando) { AyudaAccion(); Cambio(false); } }));
            }
            finally { cargando = false; }
            AyudaAccion();
        }

        void AyudaAccion()
        {
            int i = gAcc?.SelectedIndex ?? -1;
            var a = i >= 0 && i < P.Acciones.Count ? P.Acciones[i] : null;
            lblAyudaAcc.Text = a == null
                ? "Las acciones se ejecutan en orden, por cada fila, después de la vista previa. Todo se deshace con un solo U."
                : Motor.AyudaAccion(a.Tipo);
        }

        void CargarLisp()
        {
            lstLisp.Items.Clear();
            foreach (var f in P.ArchivosLisp) lstLisp.Items.Add(f);
        }

        // ============================================================= vista previa en vivo

        public void MostrarResultadoExterno(Resultado r)
        {
            if (r == null) return;
            resultadoPreview = r;
            previewDesdeExterno = true;
            PintarTablaResultado(r, "Último resultado");
        }

        void LeerDibujoParaPreview()
        {
            var doc = AcCore.DocumentManager.MdiActiveDocument;
            if (doc == null || P == null) return;
            if (P.Columnas.Count == 0) { lblPreviewInfo.Text = "Agregue al menos una columna."; return; }
            try
            {
                using (doc.LockDocument())
                {
                    var ed = doc.Editor;
                    var imp = ed.SelectImplied();
                    ObjectId[] ids = null;
                    string origen;
                    if (imp.Status == PromptStatus.OK && imp.Value != null && imp.Value.Count > 0)
                    {
                        ids = imp.Value.GetObjectIds();
                        origen = "selección (" + ids.Length + " obj)";
                    }
                    else
                    {
                        var db = doc.Database;
                        string layout = db.TileMode || Convert.ToInt16(AcApp.GetSystemVariable("CVPORT")) != 1 ? "Model" : LayoutManager.Current.CurrentLayout;
                        var todo = ed.SelectAll(new SelectionFilter(new[] { new TypedValue((int)DxfCode.LayoutName, layout) }));
                        if (todo.Status == PromptStatus.OK && todo.Value != null && todo.Value.Count > 0)
                            ids = todo.Value.GetObjectIds();
                        origen = "espacio actual (" + (ids?.Length ?? 0) + " obj)";
                    }
                    if (ids == null || ids.Length == 0)
                    {
                        lotesPreview = null; resultadoPreview = null; previewDesdeExterno = false;
                        ActualizarVistaPrevia();
                        lblPreviewInfo.Text = "No hay objetos en " + origen + ".";
                        return;
                    }
                    var avisos = new List<string>();
                    var lote = Motor.LeerLote(doc.Database, P, ids, 1, avisos);
                    lotesPreview = new List<LoteDatos> { lote };
                    previewDesdeExterno = false;
                    ActualizarVistaPrevia(origen);
                }
            }
            catch (Exception ex) { lblPreviewInfo.Text = "No se pudo leer el dibujo: " + ex.Message; }
        }

        void ActualizarVistaPrevia(string origen = null)
        {
            if (gPreview == null || P == null) return;
            if (lotesPreview != null && lotesPreview.Count > 0 && lotesPreview[0].PorColumna.Length == P.Columnas.Count)
            {
                resultadoPreview = Armado.Construir(P, lotesPreview);
                PintarTablaResultado(resultadoPreview, origen ?? "En vivo");
                return;
            }
            if (previewDesdeExterno && resultadoPreview != null)
            {
                PintarTablaResultado(resultadoPreview, "Último resultado");
                return;
            }
            // Vista previa de estructura en tiempo real (sin leer el dibujo)
            var dt = new SysDataTable();
            var orden = Armado.OrdenSalida(P);
            if (P.Salida.ColumnaLote) dt.Columns.Add("Lote");
            var usados = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var idx in orden)
            {
                var c = P.Columnas[idx];
                string h = (c.Guia ? "★ " : "") + (string.IsNullOrWhiteSpace(c.Nombre) ? "Columna" : c.Nombre);
                string uniq = h; int k = 2;
                while (!usados.Add(uniq)) uniq = h + " (" + k++ + ")";
                dt.Columns.Add(uniq);
            }
            if (dt.Columns.Count > 0)
            {
                var f1 = dt.NewRow();
                var f2 = dt.NewRow();
                int col = 0;
                if (P.Salida.ColumnaLote) { f1[col] = "1"; f2[col] = "2"; col++; }
                foreach (var idx in orden)
                {
                    var c = P.Columnas[idx];
                    f1[col] = c.Prefijo + "[" + c.Propiedad + " · " + NombresProceso[(int)c.Proceso] + "]" + c.Sufijo;
                    f2[col] = "Filtro: " + c.ResumenFiltro();
                    col++;
                }
                dt.Rows.Add(f1);
                dt.Rows.Add(f2);
            }
            gPreview.ItemsSource = dt.DefaultView;
            lblPreviewInfo.Text = "Estructura (" + orden.Length + " col. visibles) · Pulse «Leer dibujo» para ver datos reales";
        }

        void PintarTablaResultado(Resultado r, string etiqueta)
        {
            var dt = new SysDataTable();
            var usados = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var h in r.Encabezados)
            {
                string baseH = string.IsNullOrWhiteSpace(h) ? "Col" : h;
                string uniq = baseH; int k = 2;
                while (!usados.Add(uniq)) uniq = baseH + " (" + k++ + ")";
                dt.Columns.Add(uniq);
            }
            foreach (var fila in r.Filas.Take(200))
            {
                var dr = dt.NewRow();
                for (int i = 0; i < Math.Min(dt.Columns.Count, fila.Celdas.Length); i++)
                    dr[i] = (fila.Detalle && i == 0 ? "  ↳ " : "") + fila.Celdas[i];
                dt.Rows.Add(dr);
            }
            gPreview.ItemsSource = dt.DefaultView;
            int det = r.Filas.Count - r.FilasPrincipales;
            lblPreviewInfo.Text = etiqueta + " · " + r.FilasPrincipales + " fila(s)" + (det > 0 ? " + " + det + " detalle" : "") + " · " + r.Objetos + " obj" + (r.Filas.Count > 200 ? " (primeras 200)" : "");
        }

        void CopiarVistaPrevia()
        {
            try
            {
                if (resultadoPreview != null)
                {
                    Clipboard.SetText(Salida.TextoDelimitado(resultadoPreview, "\t", P.Salida.Encabezado));
                    lblPaso.Text = "Vista previa copiada al portapapeles.";
                }
            }
            catch { }
        }

        // ============================================================= operaciones de columnas / reglas / acciones

        void AgregarColumna(Columna c)
        {
            c ??= new Columna { Nombre = "Dato " + (P.Columnas.Count + 1), Propiedad = "Capa", Reglas = { new Regla { Propiedad = "Tipo", Operador = "Coincide", Valor = "*" } } };
            int i = Math.Min(P.Columnas.Count, Math.Max(0, gCols.SelectedIndex + 1));
            P.Columnas.Insert(i, c);
            lotesPreview = null;
            CargarColumnas(i); Cambio();
        }

        void ColumnaDesdeObjeto()
        {
            Ventana.PedirObjeto("Nueva columna: elija el dato", false, (l, tipo) =>
            {
                var (k, _) = l[0];
                Dispatcher.BeginInvoke((Action)(() =>
                    AgregarColumna(new Columna { Nombre = k.Contains(':') ? k.Substring(k.IndexOf(':') + 1) : k, Propiedad = k, Reglas = { new Regla { Propiedad = "Tipo", Operador = "Coincide", Valor = tipo } } })));
            });
        }

        void QuitarColumna()
        {
            int i = gCols.SelectedIndex;
            if (i < 0 || i >= P.Columnas.Count) return;
            P.Columnas.RemoveAt(i);
            lotesPreview = null;
            CargarColumnas(Math.Max(0, i - 1)); Cambio();
        }

        void MoverColumna(int d)
        {
            int i = gCols.SelectedIndex, j = i + d;
            if (i < 0 || j < 0 || j >= P.Columnas.Count) return;
            var c = P.Columnas[i]; P.Columnas.RemoveAt(i); P.Columnas.Insert(j, c);
            lotesPreview = null;
            CargarColumnas(j); Cambio();
        }

        void MoverAccion(int d)
        {
            int i = gAcc.SelectedIndex, j = i + d;
            if (i < 0 || j < 0 || j >= P.Acciones.Count) return;
            var a = P.Acciones[i]; P.Acciones.RemoveAt(i); P.Acciones.Insert(j, a);
            CargarAcciones(); gAcc.SelectedIndex = j; Cambio(false);
        }

        void AgregarRegla(Regla r)
        {
            var c = ColActual; if (c == null) return;
            c.Reglas.Add(r);
            lotesPreview = null;
            CargarReglas(); gReglas.SelectedIndex = c.Reglas.Count - 1; RefrescarFilaCol(); Cambio();
        }

        void QuitarRegla()
        {
            var c = ColActual; int i = gReglas.SelectedIndex;
            if (c == null || i < 0 || i >= c.Reglas.Count) return;
            c.Reglas.RemoveAt(i);
            lotesPreview = null;
            CargarReglas(); RefrescarFilaCol(); Cambio();
        }

        void ReglasDesdeObjeto()
        {
            Ventana.PedirObjeto("Crear reglas desde un objeto", true, (l, tipo) =>
            {
                Dispatcher.BeginInvoke((Action)(() =>
                {
                    var c = ColActual; if (c == null) return;
                    foreach (var (k, v) in l) c.Reglas.Add(new Regla { Propiedad = k, Operador = "=", Valor = v });
                    lotesPreview = null;
                    CargarReglas(); RefrescarFilaCol(); Cambio();
                }));
            });
        }

        ContextMenu CrearMenuPropiedades(Action<string> alElegir)
        {
            var cm = new ContextMenu();
            foreach (var (grupo, claves) in Propiedades.Grupos)
            {
                var g = new MenuItem { Header = grupo };
                foreach (var k in claves)
                {
                    var it = new MenuItem { Header = k, ToolTip = Propiedades.Ayuda(k) };
                    it.Click += (s, e) => alElegir(k);
                    g.Items.Add(it);
                }
                cm.Items.Add(g);
            }
            return cm;
        }

        void MostrarMenuPlantilla()
        {
            var cm = new ContextMenu();
            void Item(string t, Action a) { var m = new MenuItem { Header = t }; m.Click += (s, e) => a(); cm.Items.Add(m); }
            Item("Nueva", () => Nueva(false));
            Item("Duplicar", () => Nueva(true));
            Item("Renombrar…", Renombrar);
            cm.Items.Add(new Separator());
            Item("Guardar  (Ctrl+S)", Guardar);
            Item("Guardar como…", GuardarComo);
            Item("Abrir…", AbrirArchivo);
            cm.Items.Add(new Separator());
            Item("Eliminar", Eliminar);
            Item("Carpeta de plantillas", () => Abrir(Estado.CarpetaPlantillas));
            Item("Restaurar ejemplos", RestaurarEjemplos);
            cm.Items.Add(new Separator());
            Item("Restablecer tamaño", () => Ventana.RestablecerTamano());
            cm.PlacementTarget = btnMenu;
            cm.IsOpen = true;
        }

        // ============================================================= operaciones de plantilla

        WinForms.IWin32Window DueñoWinForms() => new Win32Owner(new WindowInteropHelper(this).Handle);

        sealed class Win32Owner : WinForms.IWin32Window
        {
            public IntPtr Handle { get; }
            public Win32Owner(IntPtr h) => Handle = h;
        }

        void Nueva(bool duplicar)
        {
            var nombre = PedirTexto.Pedir(DueñoWinForms(), duplicar ? "Duplicar plantilla" : "Nueva plantilla", "Nombre:", duplicar ? P.Nombre + " (copia)" : "Nueva plantilla");
            if (string.IsNullOrWhiteSpace(nombre)) return;
            if (File.Exists(Estado.RutaDe(nombre)) && MessageBox.Show(this, "Ya existe \"" + nombre + "\". ¿Reemplazarla?", "Exportar datos", MessageBoxButton.YesNo) != MessageBoxResult.Yes) return;
            var p = duplicar ? P.Clonar() : new Plantilla
            {
                Columnas = { new Columna { Nombre = "Nombre", Guia = true, Propiedad = "Texto", Proceso = Proceso.Unicos, Reglas = { new Regla { Propiedad = "Tipo", Operador = "Coincide", Valor = "TEXT,MTEXT" } } } }
            };
            p.Nombre = nombre;
            Estado.Actual = p;
            Estado.RutaActual = null;
            Estado.Guardar(Estado.RutaDe(nombre));
            modificado = false;
        }

        void Renombrar()
        {
            var nombre = PedirTexto.Pedir(DueñoWinForms(), "Renombrar plantilla", "Nombre nuevo:", P.Nombre);
            if (string.IsNullOrWhiteSpace(nombre) || nombre == P.Nombre) return;
            var vieja = Estado.RutaActual;
            P.Nombre = nombre;
            Estado.Guardar(Estado.RutaDe(nombre));
            try { if (vieja != null && File.Exists(vieja) && !vieja.Equals(Estado.RutaActual, StringComparison.OrdinalIgnoreCase)) File.Delete(vieja); } catch { }
            modificado = false;
            Estado.Avisar();
        }

        void Guardar()
        {
            try
            {
                gCols.CommitEdit(); gReglas.CommitEdit(); gAcc.CommitEdit();
                var r = Estado.Guardar();
                modificado = false;
                lblMod.Text = "";
                Resumen();
                lblPaso.Text = "Guardado: " + Path.GetFileName(r);
            }
            catch (Exception ex) { MessageBox.Show(this, "No se pudo guardar: " + ex.Message, "Exportar datos"); }
        }

        void GuardarComo()
        {
            using (var d = new WinForms.SaveFileDialog { Filter = "Plantilla ExportarDatos (*.json)|*.json", FileName = Salida.Limpiar(P.Nombre) + ".json" })
            {
                if (d.ShowDialog(DueñoWinForms()) != WinForms.DialogResult.OK) return;
                try { P.Guardar(d.FileName); lblPaso.Text = "Copia guardada en " + Path.GetFileName(d.FileName); }
                catch (Exception ex) { MessageBox.Show(this, ex.Message, "Exportar datos"); }
            }
        }

        void AbrirArchivo()
        {
            using (var d = new WinForms.OpenFileDialog { Filter = "Plantilla ExportarDatos (*.json)|*.json" })
            {
                if (d.ShowDialog(DueñoWinForms()) != WinForms.DialogResult.OK) return;
                try
                {
                    var p = Plantilla.Leer(d.FileName);
                    var destino = Estado.RutaDe(p.Nombre);
                    if (File.Exists(destino) && MessageBox.Show(this, "Ya existe una plantilla \"" + p.Nombre + "\". ¿Reemplazarla con la del archivo?", "Exportar datos", MessageBoxButton.YesNo) != MessageBoxResult.Yes) return;
                    Estado.Actual = p;
                    Estado.Guardar(destino);
                    modificado = false;
                }
                catch (Exception ex) { MessageBox.Show(this, "No es una plantilla válida: " + ex.Message, "Exportar datos"); }
            }
        }

        void Eliminar()
        {
            if (Estado.RutaActual == null) return;
            if (MessageBox.Show(this, "¿Eliminar la plantilla \"" + P.Nombre + "\"? El archivo va a la papelera de reciclaje.", "Exportar datos", MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes) return;
            try
            {
                Microsoft.VisualBasic.FileIO.FileSystem.DeleteFile(Estado.RutaActual, Microsoft.VisualBasic.FileIO.UIOption.OnlyErrorDialogs, Microsoft.VisualBasic.FileIO.RecycleOption.SendToRecycleBin);
            }
            catch (Exception ex) { MessageBox.Show(this, ex.Message, "Exportar datos"); return; }
            Estado.RutaActual = null;
            var primera = Estado.Lista().FirstOrDefault();
            if (primera == null || !Estado.Cargar(primera, out _)) { Estado.Iniciar(); Estado.Avisar(); }
            modificado = false;
        }

        void RestaurarEjemplos()
        {
            foreach (var p in Estado.Ejemplos()) p.Guardar(Estado.RutaDe(p.Nombre));
            Estado.Avisar();
            lblPaso.Text = "Plantillas de ejemplo restauradas.";
        }

        void Enviar(string comando)
        {
            gCols.CommitEdit(); gReglas.CommitEdit(); gAcc.CommitEdit();
            var doc = AcCore.DocumentManager.MdiActiveDocument;
            if (doc == null) return;
            doc.SendStringToExecute("\x03\x03_" + comando + " ", true, false, true);
            try { Autodesk.AutoCAD.Internal.Utils.SetFocusToDwgView(); } catch { }
        }

        static void Abrir(string ruta)
        {
            try
            {
                if (!File.Exists(ruta) && !Directory.Exists(ruta)) { MessageBox.Show("No se encuentra:\n" + ruta, "Exportar datos"); return; }
                Process.Start(new ProcessStartInfo(ruta) { UseShellExecute = true });
            }
            catch { }
        }

        // ============================================================= posición y tamaño

        internal void TamanoPorDefecto()
        {
            var area = SystemParameters.WorkArea;
            Width = Math.Min(1080, area.Width - 60);
            Height = Math.Min(780, area.Height - 60);
            Left = area.Left + (area.Width - Width) / 2;
            Top = area.Top + (area.Height - Height) / 2;
        }

        void CargarGeometria()
        {
            try
            {
                if (File.Exists(Ventana.ArchivoGeometria))
                {
                    var p = File.ReadAllText(Ventana.ArchivoGeometria).Split(',');
                    if (p.Length == 4
                        && double.TryParse(p[0], NumberStyles.Float, CultureInfo.InvariantCulture, out var l)
                        && double.TryParse(p[1], NumberStyles.Float, CultureInfo.InvariantCulture, out var t)
                        && double.TryParse(p[2], NumberStyles.Float, CultureInfo.InvariantCulture, out var w)
                        && double.TryParse(p[3], NumberStyles.Float, CultureInfo.InvariantCulture, out var h))
                    {
                        var area = SystemParameters.VirtualScreenWidth > 0
                            ? new Rect(SystemParameters.VirtualScreenLeft, SystemParameters.VirtualScreenTop, SystemParameters.VirtualScreenWidth, SystemParameters.VirtualScreenHeight)
                            : SystemParameters.WorkArea;
                        Width = Math.Max(MinWidth, Math.Min(w, area.Width));
                        Height = Math.Max(MinHeight, Math.Min(h, area.Height));
                        Left = Math.Max(area.Left, Math.Min(l, area.Right - 120));
                        Top = Math.Max(area.Top, Math.Min(t, area.Bottom - 80));
                        return;
                    }
                }
            }
            catch { }
            TamanoPorDefecto();
        }

        void GuardarGeometria()
        {
            try
            {
                var r = WindowState == WindowState.Normal ? new Rect(Left, Top, Width, Height) : RestoreBounds;
                Directory.CreateDirectory(Estado.Carpeta);
                File.WriteAllText(Ventana.ArchivoGeometria,
                    string.Join(",", r.Left.ToString(CultureInfo.InvariantCulture), r.Top.ToString(CultureInfo.InvariantCulture),
                                     r.Width.ToString(CultureInfo.InvariantCulture), r.Height.ToString(CultureInfo.InvariantCulture)));
            }
            catch { }
        }

        // ============================================================= ViewModels de filas

        sealed class FilaColumnaVM : INotifyPropertyChanged
        {
            public readonly Columna Col;
            readonly Action alGuia, alCambio;
            readonly Action<string, string> alNombre;
            public event PropertyChangedEventHandler PropertyChanged;

            public FilaColumnaVM(Columna col, Action alGuia, Action<string, string> alNombre, Action alCambio)
            { Col = col; this.alGuia = alGuia; this.alNombre = alNombre; this.alCambio = alCambio; }

            public bool Guia { get => Col.Guia; set { if (Col.Guia == value) return; Col.Guia = value; On(nameof(Guia)); alGuia(); } }
            public string Nombre { get => Col.Nombre; set { var n = (value ?? "").Trim(); if (Col.Nombre == n) return; var v = Col.Nombre; Col.Nombre = n; On(nameof(Nombre)); alNombre(v, n); } }
            public string Propiedad => Col.Propiedad;
            public string ProcesoTexto => NombresProceso[(int)Col.Proceso];
            public bool Desplegar { get => Col.Desplegar; set { if (Col.Desplegar == value) return; Col.Desplegar = value; On(nameof(Desplegar)); alCambio(); } }
            public bool Visible { get => Col.Visible; set { if (Col.Visible == value) return; Col.Visible = value; On(nameof(Visible)); alCambio(); } }
            public string FiltroResumen => Col.ResumenFiltro();

            public void Notificar() { On(nameof(Propiedad)); On(nameof(ProcesoTexto)); On(nameof(Desplegar)); On(nameof(Visible)); On(nameof(FiltroResumen)); On(nameof(Guia)); }
            void On(string p) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(p));
        }

        sealed class FilaReglaVM : INotifyPropertyChanged
        {
            public readonly Regla R;
            readonly Action alCambio;
            public event PropertyChangedEventHandler PropertyChanged;
            public FilaReglaVM(Regla r, Action alCambio) { R = r; this.alCambio = alCambio; }

            public bool Usar { get => R.Usar; set { if (R.Usar == value) return; R.Usar = value; On(nameof(Usar)); alCambio(); } }
            public string Propiedad { get => R.Propiedad; set { var v = (value ?? "").Trim(); if (R.Propiedad == v) return; R.Propiedad = v; On(nameof(Propiedad)); alCambio(); } }
            public string Operador { get => Patron.Operadores.Contains(R.Operador) ? R.Operador : "Coincide"; set { var v = value ?? "Coincide"; if (R.Operador == v) return; R.Operador = v; On(nameof(Operador)); alCambio(); } }
            public string Valor { get => R.Valor; set { var v = value ?? ""; if (R.Valor == v) return; R.Valor = v; On(nameof(Valor)); alCambio(); } }
            void On(string p) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(p));
        }

        sealed class FilaAccionVM : INotifyPropertyChanged
        {
            public readonly Accion A;
            readonly Action alCambio;
            public event PropertyChangedEventHandler PropertyChanged;
            public FilaAccionVM(Accion a, Action alCambio) { A = a; this.alCambio = alCambio; }

            public bool Usar { get => A.Usar; set { if (A.Usar == value) return; A.Usar = value; On(nameof(Usar)); alCambio(); } }
            public string Tipo { get => Motor.TiposAccion.Contains(A.Tipo) ? A.Tipo : "ColorAlternado"; set { var v = value ?? "ColorAlternado"; if (A.Tipo == v) return; A.Tipo = v; On(nameof(Tipo)); alCambio(); } }
            public string ColumnaTexto { get => string.IsNullOrEmpty(A.Columna) ? "(todas)" : A.Columna; set { var v = value == "(todas)" ? "" : (value ?? ""); if (A.Columna == v) return; A.Columna = v; On(nameof(ColumnaTexto)); alCambio(); } }
            public string Parametro { get => A.Parametro; set { var v = value ?? ""; if (A.Parametro == v) return; A.Parametro = v; On(nameof(Parametro)); alCambio(); } }
            public string DXTexto { get => A.DX.ToString(Texto.Inv); set { if (Texto.Numero(value, out var n)) { A.DX = n; On(nameof(DXTexto)); alCambio(); } } }
            public string DYTexto { get => A.DY.ToString(Texto.Inv); set { if (Texto.Numero(value, out var n)) { A.DY = n; On(nameof(DYTexto)); alCambio(); } } }
            public string AlturaTexto { get => A.Altura.ToString(Texto.Inv); set { if (Texto.Numero(value, out var n)) { A.Altura = n; On(nameof(AlturaTexto)); alCambio(); } } }
            public string ColumnaResultado { get => A.ColumnaResultado; set { var v = (value ?? "").Trim(); if (A.ColumnaResultado == v) return; A.ColumnaResultado = v; On(nameof(ColumnaResultado)); alCambio(); } }
            void On(string p) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(p));
        }
    }
}
