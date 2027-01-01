// Ventana de Configuración: reúne en un solo lugar las opciones del complemento (antes repartidas en la cinta y en excel.json).
using System;
using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using VinculosMetrado;

namespace VinculosMetradoExcel
{
    public sealed class VentanaConfig : Window
    {
        /// <summary>Abre la ventana (modal, en el hilo de Excel) y aplica lo que se guarde.</summary>
        public static void Abrir()
        {
            var w = new VentanaConfig(Vmx.Pref.Copia());
            try { new WindowInteropHelper(w).Owner = new IntPtr(Vmx.App.Hwnd); } catch { }
            w.ShowDialog();
        }

        readonly PreferenciasVmx p;
        readonly ComboBox cbTema = new ComboBox { Width = 140, HorizontalAlignment = HorizontalAlignment.Left };
        readonly CheckBox ckGuiaVisual = Casilla("Guía visual de fila y columna en Excel (sin alterar colores)",
            "Resalta visualmente la fila, columna y encabezados de la celda activa, siguiendo el desplazamiento (scroll) sin interferir con la selección nativa de Excel.");
        readonly ComboBox cbColorGuia = new ComboBox { Width = 210, HorizontalAlignment = HorizontalAlignment.Left };
        readonly CheckBox ckActivarCad = Casilla("Pasar a AutoCAD como ventana activa",
            "Al ir a los objetos (doble clic, Ir a objetos, Procesar), AutoCAD o Civil 3D pasa al frente. Desactivado, encuadra y selecciona sin quitarle el foco a Excel.");
        readonly CheckBox ckCursorCad = Casilla("Llevar el puntero al centro de AutoCAD",
            "Al pasar a AutoCAD, el cursor del mouse va al centro de su ventana.", true);
        readonly CheckBox ckSelIr = Casilla("Dejar los objetos seleccionados",
            "AutoCAD queda con los objetos seleccionados (con pinzamientos), listos para editar.");
        readonly CheckBox ckResaltar = Casilla("Resaltar sus objetos en AutoCAD",
            "Resalta los objetos de la celda elegida (el dibujo no se modifica).");
        readonly CheckBox ckIrSel = Casilla("Encuadrar sus objetos en AutoCAD",
            "Encuadra los objetos cada vez que eliges una celda, sin quitarle el foco a Excel.");
        readonly CheckBox ckMedir = Casilla("Medir la celda en el dibujo",
            "Mide en vivo las celdas con regla al elegirlas.");
        readonly CheckBox ckActivarExcel = Casilla("Pasar a Excel como ventana activa",
            "Con VMTCELDAS o VMTAGREGAR desde AutoCAD, Excel pasa al frente.");
        readonly CheckBox ckCursorExcel = Casilla("Llevar el puntero al centro de Excel",
            "Al pasar a Excel, el cursor del mouse va al centro de su ventana. Necesita el conector de AutoCAD 0.2.6 o posterior; con uno anterior el cursor se mueve igual.", true);
        readonly CheckBox ckAnalizar = Casilla("Analizar al abrir",
            "Analiza los libros con datos de VMT al abrirlos, y otra vez cuando cambia la estructura de la hoja.");
        readonly CheckBox ckAzul = Casilla("Escribir en azul los valores medidos",
            "Al escribir lo medido en las celdas, las pinta en azul para distinguirlas de lo escrito a mano.");
        readonly CheckBox ckEspejo = Casilla("Copia <libro>.vmx.json al guardar",
            "Respaldo de reglas, avance y notas junto al libro (se usa si el libro pierde su parte XML).");
        readonly CheckBox ckAvisarCopia = Casilla("Avisar al copiar/pegar celdas con notas o vínculos",
            "Muestra un aviso discreto en el panel para transferir notas y/o vínculos tras Ctrl+C → Ctrl+V.");
        readonly CheckBox ckReintentar = Casilla("Reintentar cuando AutoCAD quede libre (sin preguntar)",
            "Si AutoCAD tiene un cuadro de diálogo abierto o está en un comando, no se muestra la ventana de opciones: el último pedido (ir a objetos, designar) se repite solo en cuanto AutoCAD quede libre (hasta 3 min). Desactivado, se pregunta qué hacer: cancelar el comando, traer AutoCAD, reintentar o esperar.");
        readonly CheckBox ckPintarRevision = Casilla("Pintar en Excel el estado de las celdas revisadas",
            "Observada (amarillo o rojo), Corregida (azul), Aprobada (verde) y No aplica (gris). Al quitar la marca vuelve el color que tenía la celda.");
        readonly CheckBox ckCriterios = Casilla("Criterios de regla (en pausa)",
            "Reglas por capa, clase o propiedad y el botón «Proponer». Desactivado, los objetos de cada celda se eligen a mano y el resto del complemento no cambia. El panel se reorganiza al reiniciar Excel.");
        readonly TextBox edPuerto = new TextBox { Width = 70, HorizontalAlignment = HorizontalAlignment.Left };
        readonly TextBlock tAviso = new TextBlock { TextWrapping = TextWrapping.Wrap, FontSize = 11.5, Margin = new Thickness(0, 6, 0, 0) };

        VentanaConfig(PreferenciasVmx pref)
        {
            p = pref;
            Title = "Configuración · MLINK " + Vmx.Version;
            Width = 470; SizeToContent = SizeToContent.Height; ResizeMode = ResizeMode.NoResize;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            ShowInTaskbar = false;
            Resources.MergedDictionaries.Add(Vmx.Recursos);
            SetResourceReference(BackgroundProperty, "Fondo");
            SetResourceReference(ForegroundProperty, "Texto");
            FontFamily = new FontFamily("Segoe UI Variable Text, Segoe UI");
            FontSize = 12.5;
            SourceInitialized += (a, b) => Tema.BarraDe(this);
            KeyDown += (a, e) => { if (e.Key == System.Windows.Input.Key.Escape) Close(); };
            Construir();
            Cargar(p);
        }

        static CheckBox Casilla(string texto, string tip, bool sangria = false) =>
            new CheckBox { Content = texto, ToolTip = tip, Margin = new Thickness(sangria ? 22 : 0, 3, 0, 3) };

        void Construir()
        {
            var cuerpo = new StackPanel { Margin = new Thickness(14, 10, 14, 10) };
            foreach (var t in new[] { "Sistema", "Claro", "Oscuro" }) cbTema.Items.Add(t);
            foreach (var pal in PaletaResaltador.Todas) cbColorGuia.Items.Add(new ComboBoxItem { Content = pal.Nombre, Tag = pal.Id });

            cuerpo.Children.Add(Seccion("Apariencia", Fila("Tema", cbTema), ckGuiaVisual, Fila("Color guía", cbColorGuia)));
            cuerpo.Children.Add(Seccion("Al ir a los objetos en AutoCAD", ckActivarCad, ckCursorCad, ckSelIr));
            cuerpo.Children.Add(Seccion("Al elegir una celda en Excel", ckResaltar, ckIrSel, ckMedir));
            cuerpo.Children.Add(Seccion("Pedidos desde AutoCAD (VMTCELDAS, VMTAGREGAR)", ckActivarExcel, ckCursorExcel));
            cuerpo.Children.Add(Seccion("Libro", ckAnalizar, ckAzul, ckEspejo, ckAvisarCopia));
            cuerpo.Children.Add(Seccion("Revisión", ckPintarRevision, ckCriterios));
            var puerto = Fila("Puerto local", edPuerto);
            puerto.ToolTip = "Puerto donde el complemento escucha los pedidos de AutoCAD y de Claude. Se aplica al reiniciar Excel.";
            cuerpo.Children.Add(Seccion("Conexión", puerto, ckReintentar));

            // versión de compilación instalada (el detalle, con la del conector y botón Copiar, en «Ver versión…»)
            var tVer = new TextBlock { Text = "Vínculos de metrado " + InfoVersion.Compilacion, VerticalAlignment = VerticalAlignment.Center, TextWrapping = TextWrapping.Wrap };
            var bVer = Boton("Ver versión…", async (a, b) => await InfoVersion.Mostrar(this));
            bVer.ToolTip = "Versión y compilación del complemento, archivo cargado y versión del conector de AutoCAD";
            var filaVer = new DockPanel { Margin = new Thickness(0, 3, 0, 3) };
            DockPanel.SetDock(bVer, Dock.Right); filaVer.Children.Add(bVer); filaVer.Children.Add(tVer);
            cuerpo.Children.Add(Seccion("Versión", filaVer));

            // el puntero solo tiene sentido si la ventana pasa al frente
            ckActivarCad.Checked += (a, b) => ckCursorCad.IsEnabled = true;
            ckActivarCad.Unchecked += (a, b) => ckCursorCad.IsEnabled = false;
            ckActivarExcel.Checked += (a, b) => ckCursorExcel.IsEnabled = true;
            ckActivarExcel.Unchecked += (a, b) => ckCursorExcel.IsEnabled = false;

            tAviso.SetResourceReference(TextBlock.ForegroundProperty, "Texto2");
            cuerpo.Children.Add(tAviso);

            var pie = new DockPanel { Margin = new Thickness(14, 4, 14, 12), LastChildFill = false };
            var bArchivo = Boton("Abrir excel.json", (a, b) => AbrirArchivo());
            bArchivo.ToolTip = PreferenciasVmx.Ruta;
            var bRest = Boton("Restablecer", (a, b) => { Cargar(new PreferenciasVmx { Puerto = p.Puerto }); tAviso.Text = "Valores por defecto cargados. Pulsa Guardar para aplicarlos."; });
            bRest.ToolTip = "Vuelve a los valores por defecto (sin guardar todavía)";
            var bCancelar = Boton("Cancelar", (a, b) => Close());
            bCancelar.IsCancel = true;
            var bGuardar = Boton("Guardar", (a, b) => Guardar());
            bGuardar.IsDefault = true;
            bGuardar.SetResourceReference(StyleProperty, "Primario");
            DockPanel.SetDock(bArchivo, Dock.Left); DockPanel.SetDock(bRest, Dock.Left);
            DockPanel.SetDock(bGuardar, Dock.Right); DockPanel.SetDock(bCancelar, Dock.Right);
            pie.Children.Add(bArchivo); pie.Children.Add(bRest); pie.Children.Add(bGuardar); pie.Children.Add(bCancelar);

            var raiz = new DockPanel();
            DockPanel.SetDock(pie, Dock.Bottom);
            raiz.Children.Add(pie);
            raiz.Children.Add(cuerpo);
            Content = raiz;
        }

        static Button Boton(string t, RoutedEventHandler h)
        {
            var b = new Button { Content = t, Padding = new Thickness(12, 4, 12, 4), Margin = new Thickness(0, 0, 6, 0), MinWidth = 76 };
            b.Click += h;
            return b;
        }

        FrameworkElement Seccion(string titulo, params UIElement[] hijos)
        {
            var sp = new StackPanel { Margin = new Thickness(0, 0, 0, 10) };
            var t = new TextBlock { Text = titulo, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 3) };
            sp.Children.Add(t);
            foreach (var h in hijos) sp.Children.Add(h);
            return sp;
        }

        static FrameworkElement Fila(string etiqueta, FrameworkElement control)
        {
            var dp = new DockPanel { Margin = new Thickness(0, 3, 0, 3) };
            var l = new TextBlock { Text = etiqueta, Width = 110, VerticalAlignment = VerticalAlignment.Center };
            dp.Children.Add(l);
            dp.Children.Add(control);
            return dp;
        }

        void Cargar(PreferenciasVmx x)
        {
            cbTema.SelectedItem = x.Tema == "Claro" || x.Tema == "Oscuro" ? x.Tema : "Sistema";
            ckGuiaVisual.IsChecked = x.GuiaVisualCelda;
            var palId = PaletaResaltador.PorId(x.ColorGuiaVisual).Id;
            cbColorGuia.SelectedIndex = 0;
            foreach (ComboBoxItem it in cbColorGuia.Items)
                if (string.Equals((string)it.Tag, palId, StringComparison.OrdinalIgnoreCase)) { cbColorGuia.SelectedItem = it; break; }
            ckActivarCad.IsChecked = x.ActivarCadAlIr;
            ckCursorCad.IsChecked = x.CursorACad; ckCursorCad.IsEnabled = x.ActivarCadAlIr;
            ckSelIr.IsChecked = x.SeleccionarAlIr;
            ckResaltar.IsChecked = x.ResaltarEnCad;
            ckIrSel.IsChecked = x.IrAlSeleccionar;
            ckMedir.IsChecked = x.MedirAlSeleccionar;
            ckActivarExcel.IsChecked = x.ActivarExcelDesdeCad;
            ckCursorExcel.IsChecked = x.CursorAExcel; ckCursorExcel.IsEnabled = x.ActivarExcelDesdeCad;
            ckAnalizar.IsChecked = x.AnalizarAlAbrir;
            ckAzul.IsChecked = x.PintarAzul;
            ckEspejo.IsChecked = x.EspejoJson;
            ckAvisarCopia.IsChecked = x.AvisarCopiaMetadatos;
            ckReintentar.IsChecked = x.ReintentarAlLiberar;
            ckPintarRevision.IsChecked = x.PintarRevision;
            ckCriterios.IsChecked = x.CriteriosRegla;
            edPuerto.Text = x.Puerto.ToString();
        }

        void Guardar()
        {
            if (!int.TryParse(edPuerto.Text.Trim(), out int puerto) || puerto < 1024 || puerto > 65535)
            {
                tAviso.Text = "⚠ El puerto debe ser un número entre 1024 y 65535.";
                edPuerto.Focus();
                return;
            }
            var n = Vmx.Pref;
            var temaAntes = n.Tema;
            bool puertoCambia = puerto != n.Puerto;
            n.Tema = cbTema.SelectedItem as string ?? "Sistema";
            n.GuiaVisualCelda = ckGuiaVisual.IsChecked == true;
            n.ColorGuiaVisual = (cbColorGuia.SelectedItem as ComboBoxItem)?.Tag as string ?? "violeta";
            n.ActivarCadAlIr = ckActivarCad.IsChecked == true;
            n.CursorACad = ckCursorCad.IsChecked == true;
            n.SeleccionarAlIr = ckSelIr.IsChecked == true;
            n.ResaltarEnCad = ckResaltar.IsChecked == true;
            n.IrAlSeleccionar = ckIrSel.IsChecked == true;
            n.MedirAlSeleccionar = ckMedir.IsChecked == true;
            n.ActivarExcelDesdeCad = ckActivarExcel.IsChecked == true;
            n.CursorAExcel = ckCursorExcel.IsChecked == true;
            n.AnalizarAlAbrir = ckAnalizar.IsChecked == true;
            n.PintarAzul = ckAzul.IsChecked == true;
            n.EspejoJson = ckEspejo.IsChecked == true;
            n.AvisarCopiaMetadatos = ckAvisarCopia.IsChecked == true;
            n.ReintentarAlLiberar = ckReintentar.IsChecked == true;
            n.PintarRevision = ckPintarRevision.IsChecked == true;
            bool criteriosCambian = n.CriteriosRegla != (ckCriterios.IsChecked == true);
            n.CriteriosRegla = ckCriterios.IsChecked == true;
            VinculosMetrado.Motor.CriteriosActivos = n.CriteriosRegla;
            n.Puerto = puerto;
            n.AplicarACad();
            n.Guardar();
            if (n.Tema != temaAntes) Tema.Aplicar(n.Tema);
            ServicioResaltador.CambiarColor(n.ColorGuiaVisual, false);
            ServicioResaltador.EstablecerActivo(n.GuiaVisualCelda, false);
            Vmx.Cinta?.Invalidar();
            if (criteriosCambian)
                MessageBox.Show(this, "Los criterios de regla quedan " + (n.CriteriosRegla ? "activados" : "desactivados") + ". El panel se reorganiza al reiniciar Excel.",
                                "Vínculos de metrado", MessageBoxButton.OK, MessageBoxImage.Information);
            if (puertoCambia)
                MessageBox.Show(this, "El puerto nuevo (" + puerto + ") se usará al reiniciar Excel. El conector de AutoCAD tiene que apuntar al mismo puerto.",
                                "Vínculos de metrado", MessageBoxButton.OK, MessageBoxImage.Information);
            Close();
        }

        void AbrirArchivo()
        {
            try
            {
                if (!File.Exists(PreferenciasVmx.Ruta)) Vmx.Pref.Guardar();
                Process.Start(new ProcessStartInfo(PreferenciasVmx.Ruta) { UseShellExecute = true });
            }
            catch (Exception ex) { tAviso.Text = "⚠ " + ex.Message; }
        }
    }
}
