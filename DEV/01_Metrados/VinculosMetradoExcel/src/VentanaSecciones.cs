// Ventana Cambios y avance: compara la hoja de secciones con las marcas de los dibujos abiertos, pasa al Excel las que elija el usuario
// y muestra el avance de la revisión por corredor. Queda abierta mientras se trabaja en Excel o en AutoCAD.
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Interop;
using System.Windows.Media;
using VinculosMetrado;

namespace VinculosMetradoExcel
{
    public sealed class VentanaSecciones : Window
    {
        static VentanaSecciones abierta;

        public static void Abrir()
        {
            if (abierta == null)
            {
                abierta = new VentanaSecciones();
                System.Windows.Forms.Integration.ElementHost.EnableModelessKeyboardInterop(abierta);
                abierta.Closed += (a, b) => abierta = null;
                try { new WindowInteropHelper(abierta).Owner = new IntPtr(Vmx.App.Hwnd); } catch { }
                abierta.Show();
            }
            else abierta.Activate();
            abierta.Leer();
        }

        sealed class Linea : INotifyPropertyChanged
        {
            public CambioSeccion C { get; set; }
            bool pasar, atendida;
            public bool Pasar { get => pasar; set { pasar = value; Avisar(nameof(Pasar)); } }
            public bool Atendida { get => atendida; set { atendida = value; Avisar(nameof(Atendida)); } }
            public string Estado => C.Antes == C.Despues ? C.Antes : C.Antes + " → " + C.Despues;
            public string Archivo => Path.GetFileName(C.Dibujo);
            public string Area => C.Area?.ToString("N2") ?? "";
            public event PropertyChangedEventHandler PropertyChanged;
            void Avisar(string p) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(p));
        }

        readonly TextBlock tTitulo = new TextBlock { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 8) };
        readonly TextBlock tPie = new TextBlock { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 8, 0, 8) };
        readonly DataGrid gCambios = Tabla(), gAvance = Tabla();
        readonly TextBox tAvisos = new TextBox { IsReadOnly = true, TextWrapping = TextWrapping.Wrap, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, BorderThickness = new Thickness(0) };
        readonly TabItem pestAvisos = new TabItem();
        readonly TabItem pestCambios = new TabItem();
        readonly Button bPasar;
        HojaSecciones hoja;
        List<Linea> lineas = new List<Linea>();
        bool ocupada;

        VentanaSecciones()
        {
            Title = "Secciones: cambios y avance · Vínculos de metrado " + Vmx.Version;
            Width = 1040; Height = 600; MinWidth = 640; MinHeight = 360;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            ShowInTaskbar = false;
            Resources.MergedDictionaries.Add(Vmx.Recursos);
            SetResourceReference(BackgroundProperty, "Fondo");
            SetResourceReference(ForegroundProperty, "Texto");
            FontFamily = new FontFamily("Segoe UI Variable Text, Segoe UI");
            FontSize = 12.5;
            SourceInitialized += (a, b) => Tema.BarraDe(this);

            gCambios.Columns.Add(Casilla("Pasar", nameof(Linea.Pasar), "Escribe el estado y el comentario en la fila"));
            gCambios.Columns.Add(Casilla("Atendida", nameof(Linea.Atendida), "Además la da por atendida en el dibujo. Sin marcar, queda Por atender en el Excel y pendiente en AutoCAD"));
            Texto(gCambios, "Corredor", "C.Corredor", 85); Texto(gCambios, "Sección", "C.Seccion", 95); Texto(gCambios, "Estado", "Estado", 165); Texto(gCambios, "Qué hacer", "C.Tipo", 115);
            Texto(gCambios, "Comentario", "C.Comentario", 190); Texto(gCambios, "Detalle", "C.Motivo", 240); Texto(gCambios, "Área del tramo (m²)", "Area", 125, true); Texto(gCambios, "Dibujo", "Archivo", 130);
            gCambios.MouseDoubleClick += (a, b) => { if (gCambios.SelectedItem is Linea l) Ver(l); };

            Texto(gAvance, "Corredor", "Corredor", 100); Texto(gAvance, "Secciones", "Total", 80, true); Texto(gAvance, "CONFORME", "Conforme", 90, true); Texto(gAvance, "REVISAR", "Revisar", 80, true);
            Texto(gAvance, "ERROR", "Error", 70, true); Texto(gAvance, "NO APLICA", "NoAplica", 85, true); Texto(gAvance, "Por revisar", "PorRevisar", 90, true); Texto(gAvance, "Ya revisadas", "Revisadas", 95, true);
            Texto(gAvance, "Avance %", "Porcentaje", 80, true); Texto(gAvance, "Por atender", "PorAtender", 90, true); Texto(gAvance, "Dibujo abierto", "Dibujo", 330);

            tAvisos.SetResourceReference(BackgroundProperty, "Superficie"); tAvisos.SetResourceReference(ForegroundProperty, "Texto");
            pestCambios.Header = "Cambios"; pestCambios.Content = gCambios;
            pestAvisos.Header = "Avisos"; pestAvisos.Content = tAvisos;
            var pest = new TabControl();
            pest.Items.Add(pestCambios); pest.Items.Add(new TabItem { Header = "Avance por corredor", Content = gAvance }); pest.Items.Add(pestAvisos);

            var botones = new DockPanel { LastChildFill = false };
            void Boton(string t, string ayuda, Action h, Dock lado, bool primario = false)
            {
                var b = new Button { Content = t, ToolTip = ayuda, Padding = new Thickness(12, 4, 12, 4), Margin = new Thickness(0, 0, 6, 0) };
                if (primario) b.SetResourceReference(StyleProperty, "Primario");
                b.Click += (s, e) => h();
                DockPanel.SetDock(b, lado);
                botones.Children.Add(b);
            }
            Boton("Volver a leer", "Compara otra vez la hoja con los dibujos abiertos", Leer, Dock.Left);
            Boton("Ver en AutoCAD", "Encuadra la sección elegida (o doble clic en la fila)", () => { if (gCambios.SelectedItem is Linea l) Ver(l); else tPie.Text = "Elige una fila de la lista."; }, Dock.Left);
            Boton("Ver en la hoja", "Va a la fila de la sección elegida", () => { if (gCambios.SelectedItem is Linea l) IrFila(l); else tPie.Text = "Elige una fila de la lista."; }, Dock.Left);
            Boton("Elegir DWG del corredor…", "Para dibujos cuyo nombre no contiene el del corredor. Usa el corredor elegido en Avance", ElegirDwg, Dock.Left);
            Boton("Pasar al Excel", "Hace un respaldo del libro y escribe las filas marcadas en Pasar", Pasar, Dock.Right, true);
            bPasar = (Button)botones.Children[botones.Children.Count - 1];

            var raiz = new DockPanel { Margin = new Thickness(12) };
            DockPanel.SetDock(tTitulo, Dock.Top); DockPanel.SetDock(botones, Dock.Bottom); DockPanel.SetDock(tPie, Dock.Bottom);
            raiz.Children.Add(tTitulo); raiz.Children.Add(botones); raiz.Children.Add(tPie); raiz.Children.Add(pest);
            Content = raiz;
        }

        static DataGrid Tabla() => new DataGrid
        {
            AutoGenerateColumns = false, CanUserAddRows = false, CanUserDeleteRows = false, HeadersVisibility = DataGridHeadersVisibility.Column,
            SelectionMode = DataGridSelectionMode.Single, GridLinesVisibility = DataGridGridLinesVisibility.Horizontal, EnableRowVirtualization = true,
        };

        static void Texto(DataGrid g, string titulo, string ruta, double ancho, bool derecha = false)
        {
            var c = new DataGridTextColumn { Header = titulo, Binding = new Binding(ruta) { Mode = BindingMode.OneWay }, Width = ancho, IsReadOnly = true };
            var st = new Style(typeof(TextBlock));
            st.Setters.Add(new Setter(TextBlock.TextTrimmingProperty, TextTrimming.CharacterEllipsis));
            st.Setters.Add(new Setter(ToolTipProperty, new Binding(ruta) { Mode = BindingMode.OneWay }));
            if (derecha) st.Setters.Add(new Setter(TextBlock.TextAlignmentProperty, TextAlignment.Right));
            c.ElementStyle = st;
            g.Columns.Add(c);
        }

        // en una plantilla: la casilla cambia con un clic (la columna de casillas de WPF pide dos)
        static DataGridColumn Casilla(string titulo, string ruta, string ayuda)
        {
            var f = new FrameworkElementFactory(typeof(CheckBox));
            f.SetBinding(ToggleButton.IsCheckedProperty, new Binding(ruta) { Mode = BindingMode.TwoWay, UpdateSourceTrigger = UpdateSourceTrigger.PropertyChanged });
            f.SetValue(HorizontalAlignmentProperty, HorizontalAlignment.Center);
            f.SetValue(ToolTipProperty, ayuda);
            return new DataGridTemplateColumn { Header = titulo, CellTemplate = new DataTemplate { VisualTree = f }, SortMemberPath = ruta, Width = titulo.Length > 6 ? 75 : 60 };
        }

        // ------------------------------------------------------------ acciones

        /// <summary>Un pedido a la vez; los errores se ven en el pie de la ventana.</summary>
        void Hacer(string aviso, Func<Task> f) => Vmx.EnUi(async () =>
        {
            if (ocupada) return;
            ocupada = true; bPasar.IsEnabled = false; tPie.Text = aviso;
            try { await Bloqueado.Pedir(f, s => tPie.Text = s); }
            catch (Exception ex) { Registro.Log("secciones: " + ex); tPie.Text = "⚠ " + ex.Message; }
            finally { ocupada = false; bPasar.IsEnabled = lineas.Count > 0; }
        });

        void Leer() => Hacer("Leyendo la hoja y los dibujos abiertos…", () => Comparar(null));

        async Task Comparar(string resultado)
        {
            hoja = HojaSecciones.Requerir();
            lineas = new List<Linea>(); gCambios.ItemsSource = null;
            gAvance.ItemsSource = ReporteSecciones.Avance(hoja.Filas, null);
            tTitulo.Text = hoja.Wb.Name + " · hoja " + hoja.Ws.Name + " · " + hoja.Filas.Count.ToString("N0") + " secciones";
            var (plan, dibujos, ab) = await hoja.Comparar();
            var avance = ReporteSecciones.Avance(hoja.Filas, dibujos);
            gAvance.ItemsSource = avance;
            // el estado solo se marca para pasar; lo que tiene un comentario por leer o necesita volver a medirse lo decide el usuario
            lineas = plan.Cambios.Select(c => new Linea { C = c, Pasar = c.Tipo != CambioSeccion.Medir, Atendida = c.Directo }).ToList();
            foreach (var l in lineas) l.PropertyChanged += (a, b) => Resumen(null);
            gCambios.ItemsSource = lineas;
            pestCambios.Header = "Cambios (" + lineas.Count + ")";
            var sin = avance.Where(a => a.Dibujo.Length == 0).Select(a => a.Corredor).ToList();
            var av = new List<string>();
            if (ab.Aviso.Length > 0) av.Add(ab.Aviso);
            void Grupo(string t, List<string> l) { if (l.Count > 0) av.Add(t + " (" + l.Count + ")\n" + string.Join("\n", l.Take(300)) + (l.Count > 300 ? "\n…" : "")); }
            Grupo("Marcas sin una fila en el reporte", plan.SinFila);
            Grupo("Secciones sin marca cuyo trazo no mide lo que dice el reporte", plan.TrazoDistinto);
            Grupo("Recuadros que no coinciden con su rótulo o su marca", plan.Avisos);
            Grupo("Corredores sin dibujo abierto", sin);
            tAvisos.Text = av.Count == 0 ? "Sin avisos." : string.Join("\n\n", av);
            pestAvisos.Header = "Avisos (" + (plan.SinFila.Count + plan.TrazoDistinto.Count + plan.Avisos.Count) + ")";
            Resumen(resultado ?? (dibujos.Count == 0 ? "Ningún dibujo abierto corresponde a los corredores de la hoja. Abre el DWG o usa Elegir DWG del corredor." : null));
        }

        void Resumen(string antes)
        {
            var sel = lineas.Where(l => l.Pasar).Select(l => l.C).ToList();
            var a = ReporteSecciones.Areas(hoja.Filas, sel);
            var dif = a.Where(x => Math.Abs(x.Value[0] - x.Value[1]) > 0.004).Select(x => x.Key + ": " + x.Value[0].ToString("N2") + " → " + x.Value[1].ToString("N2") + " m²").ToList();
            tPie.Text = (antes != null ? antes + "\n" : "") + (lineas.Count == 0 ? (antes != null ? "" : "El reporte coincide con las marcas de los dibujos abiertos.")
                      : sel.Count + " de " + lineas.Count + " cambios para pasar." + (dif.Count > 0 ? " Área por estado: " + string.Join(" · ", dif) : " El área por estado no cambia."));
        }

        void Pasar()
        {
            var sel = lineas.Where(l => l.Pasar).ToList();
            if (sel.Count == 0) { tPie.Text = "Marca en la columna Pasar las filas que quieres escribir."; return; }
            int medir = sel.Count(l => l.C.Tipo == CambioSeccion.Medir);
            if (medir > 0 && MessageBox.Show(this, medir + (medir == 1 ? " fila elegida necesita" : " filas elegidas necesitan") + " volver a medirse: pasar solo el estado deja su longitud y su área como están.\n\n¿Pasarlas igual?",
                                             "Secciones", MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes) return;
            // fuera de Bloqueado.Pedir no hay reintento: Aplicar no debe repetirse si AutoCAD se bloquea a medias
            Hacer("Haciendo el respaldo y escribiendo…", async () =>
            {
                string r;
                try { r = await hoja.Aplicar(sel.Select(l => l.C).ToList(), new HashSet<CambioSeccion>(sel.Where(l => l.Atendida).Select(l => l.C))); }
                catch (CadOcupadoException ex) { r = "Las filas se escribieron, pero AutoCAD no pudo marcar las secciones como atendidas: " + ex.Message; }
                try { await Comparar(r); } catch (Exception ex) { tPie.Text = r + "\n⚠ " + ex.Message; }
            });
        }

        void Ver(Linea l) => Hacer("Buscando la sección en AutoCAD…", async () =>
        {
            var f = ReporteSecciones.Buscar(hoja.Filas, l.C.Corredor, l.C.Seccion);
            if (f != null) tPie.Text = await hoja.Ver(f, null);
        });

        void IrFila(Linea l) => _ = Vmx.EnMacro(() =>
        {
            try { var f = ReporteSecciones.Buscar(hoja.Filas, l.C.Corredor, l.C.Seccion); if (f != null) { var s = hoja.IrA(f); if (s.Length > 0) tPie.Text = s; } }
            catch (Exception ex) { tPie.Text = "⚠ " + ex.Message; }
        });

        void ElegirDwg()
        {
            var corredor = (gAvance.SelectedItem as AvanceCorredor)?.Corredor ?? (gCambios.SelectedItem as Linea)?.C.Corredor;
            if (corredor == null || hoja == null) { tPie.Text = "Elige primero el corredor en la pestaña Avance por corredor."; return; }
            var dwg = Complemento.ElegirArchivo(corredor, null);
            if (dwg == null) return;
            Hacer("Guardando…", async () => { await Vmx.EnMacro(() => hoja.Elegir(corredor, dwg)); await Comparar(corredor + " usa " + Path.GetFileName(dwg) + ". Queda guardado en el libro."); });
        }
    }
}
