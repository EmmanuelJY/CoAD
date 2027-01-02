// Pestañas "Notas" e "Índice" del panel lateral.
//  · Notas: las notas de la celda (o de la partida / de toda la hoja), con título, categoría, propiedades y texto en Markdown.
//    Cada nota se despliega para leerla y se edita en el mismo lugar. La lista se virtualiza: solo se dibuja lo que se ve.
//  · Índice: resumen de todas las partidas de la hoja (avance, vínculos, diferencias, notas); doble clic = ir a la partida.
// Ambas pestañas se llenan solo cuando están a la vista, así no frenan el movimiento por las celdas.
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using VinculosMetrado;

namespace VinculosMetradoExcel
{
    // ====================================================================== notas

    public sealed class FilaNota
    {
        public VistaNotas Dueno;
        public string Clave = "", Etiqueta = "";
        public EntradaNota E;
        public string Llave => Clave + "|" + E.Id;
        public bool Abierta
        {
            get => Dueno.Abiertas.Contains(Llave);
            set { if (value) Dueno.Abiertas.Add(Llave); else Dueno.Abiertas.Remove(Llave); }
        }
        public bool Editando => Dueno.Borradores.ContainsKey(Llave);
    }

    /// <summary>Pestaña Notas: las notas de la celda (o de la partida, o de la hoja), cada una con título, categoría y propiedades.
    /// Una nota se despliega para leerla y se edita en el mismo lugar con el editor de Markdown en vivo.</summary>
    public sealed class VistaNotas : UserControl
    {
        public readonly HashSet<string> Abiertas = new HashSet<string>();
        public readonly Dictionary<string, BorradorNota> Borradores = new Dictionary<string, BorradorNota>();
        public Action<string> Estado = s => { };
        public Action Cambio = () => { };

        LibroVmt lv;
        string clave = "", etiqueta = "";
        PartidaXl partida;
        double? valor;
        bool sucio;
        BorradorNota nueva;          // nota nueva a medio escribir (sobrevive al cambiar de celda)
        string claveNueva = "";

        readonly TextBlock tTitulo = new TextBlock { FontSize = 15, FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center };
        readonly TextBlock tCuenta = new TextBlock { FontSize = 11.5, Margin = new Thickness(8, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
        readonly ComboBox cbAmbito = new ComboBox { Width = 118 };
        readonly ComboBox cbTipo = new ComboBox { Width = 150, Margin = new Thickness(6, 0, 0, 0) };
        readonly TextBox edBuscar = new TextBox { ToolTip = "Buscar en título, texto, propiedades, autor o celda" };
        readonly Border composer = new Border { CornerRadius = new CornerRadius(8), BorderThickness = new Thickness(1), Padding = new Thickness(12, 10, 12, 10), Margin = new Thickness(0, 8, 0, 4), Visibility = Visibility.Collapsed };
        readonly ListBox lista = new ListBox { HorizontalContentAlignment = HorizontalAlignment.Stretch, Margin = new Thickness(0, 8, 0, 0), BorderThickness = new Thickness(0), Background = Brushes.Transparent };
        readonly TextBlock vacio = new TextBlock { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(6, 14, 6, 0) };

        public bool VariasCeldas => cbAmbito.SelectedIndex > 0;
        public List<DefPropiedad> Esquema => lv?.EsquemaNotas ?? DefPropiedad.PorDefecto();

        public VistaNotas()
        {
            var raiz = new DockPanel { Margin = new Thickness(10, 6, 10, 8) };

            var cab = new StackPanel();
            var l1 = new DockPanel();
            var bNueva = Btn("＋ Nueva nota", "Escribe una nota en esta celda: motivo de una observación, criterio, supuesto, consulta…", NuevaNota, true);
            bNueva.Margin = new Thickness(0);
            DockPanel.SetDock(bNueva, Dock.Right);
            l1.Children.Add(bNueva);
            var t = new StackPanel { Orientation = Orientation.Horizontal };
            t.Children.Add(tTitulo); t.Children.Add(tCuenta);
            l1.Children.Add(t);
            cab.Children.Add(l1);
            tCuenta.SetResourceReference(TextBlock.ForegroundProperty, "Texto2");

            // filtros en dos filas: el panel suele ser angosto
            var l2 = new Grid { Margin = new Thickness(0, 8, 0, 0) };
            l2.ColumnDefinitions.Add(new ColumnDefinition());
            l2.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(6) });
            l2.ColumnDefinitions.Add(new ColumnDefinition());
            foreach (var s in new[] { "Esta celda", "Esta partida", "Toda la hoja" }) cbAmbito.Items.Add(s);
            cbAmbito.SelectedIndex = 0;
            cbTipo.Items.Add("Todas las categorías");
            foreach (var s in TiposNota.Todos) cbTipo.Items.Add(s);
            cbTipo.SelectedIndex = 0;
            cbAmbito.Width = double.NaN; cbTipo.Width = double.NaN; cbTipo.Margin = new Thickness(0);
            Grid.SetColumn(cbTipo, 2);
            l2.Children.Add(cbAmbito); l2.Children.Add(cbTipo);
            cab.Children.Add(l2);
            var gb = ConHint(edBuscar, "Buscar en título, texto o propiedades…");
            gb.Margin = new Thickness(0, 6, 0, 0);
            cab.Children.Add(gb);

            composer.SetResourceReference(Border.BackgroundProperty, "Superficie");
            composer.SetResourceReference(Border.BorderBrushProperty, "Acento");
            cab.Children.Add(composer);
            DockPanel.SetDock(cab, Dock.Top);
            raiz.Children.Add(cab);

            ScrollViewer.SetHorizontalScrollBarVisibility(lista, ScrollBarVisibility.Disabled);
            VirtualizingPanel.SetIsVirtualizing(lista, true);
            VirtualizingPanel.SetScrollUnit(lista, ScrollUnit.Pixel);
            lista.ItemTemplate = new DataTemplate { VisualTree = new FrameworkElementFactory(typeof(TarjetaNota)) };
            // las tarjetas tienen su propio estilo: la lista no pinta selección encima
            var estItem = new Style(typeof(ListBoxItem));
            estItem.Setters.Add(new Setter(Control.TemplateProperty, new ControlTemplate(typeof(ListBoxItem)) { VisualTree = new FrameworkElementFactory(typeof(ContentPresenter)) }));
            estItem.Setters.Add(new Setter(FrameworkElement.FocusVisualStyleProperty, null));
            lista.ItemContainerStyle = estItem;
            var cont = new Grid();
            cont.Children.Add(lista);
            vacio.SetResourceReference(TextBlock.ForegroundProperty, "Texto2");
            vacio.VerticalAlignment = VerticalAlignment.Top;
            cont.Children.Add(vacio);
            raiz.Children.Add(cont);
            Content = raiz;

            cbAmbito.SelectionChanged += (a, b) => Marcar();
            cbTipo.SelectionChanged += (a, b) => Marcar();
            edBuscar.TextChanged += (a, b) => Marcar();
            IsVisibleChanged += (a, b) => { if (IsVisible && sucio) Recargar(); };
        }

        public static FrameworkElement ConHint(TextBox t, string hint)
        {
            var g = new Grid();
            g.Children.Add(t);
            var h = new TextBlock { Text = hint, IsHitTestVisible = false, Margin = new Thickness(8, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center, FontSize = 12 };
            h.SetResourceReference(TextBlock.ForegroundProperty, "Apagado");
            h.Visibility = t.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
            g.Children.Add(h);
            t.TextChanged += (a, b) => h.Visibility = t.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
            return g;
        }

        public static Button Btn(string texto, string tip, Action accion, bool primario = false)
        {
            var b = new Button { Content = texto, ToolTip = tip, Padding = new Thickness(10, 3, 10, 3), Margin = new Thickness(0, 0, 6, 0) };
            if (primario) b.SetResourceReference(FrameworkElement.StyleProperty, "Primario");
            b.Click += (a, e) => { try { accion(); } catch (Exception ex) { Registro.Log(ex.ToString()); } };
            return b;
        }

        // ---------------------------------------------------------- datos

        /// <summary>Lo llama el panel al cambiar la celda activa. Solo dibuja si la pestaña está a la vista.</summary>
        public void Cargar(LibroVmt libro, string claveCelda, string etiquetaCelda, PartidaXl p, double? valorCelda)
        {
            bool otraCelda = claveCelda != clave || libro != lv;
            lv = libro; clave = claveCelda; etiqueta = etiquetaCelda; partida = p; valor = valorCelda;
            if (otraCelda)
            {
                // la nota más reciente de la celda queda abierta
                var n = lv?.Nota(clave);
                if (n != null && n.Entradas.Count > 0) Abiertas.Add(clave + "|" + n.Entradas[n.Entradas.Count - 1].Id);
                // la nota nueva a medio escribir se queda en su celda
                if (nueva != null && claveNueva != clave) composer.Visibility = Visibility.Collapsed;
                else if (nueva != null) MostrarComposer();
            }
            Marcar();
        }

        void Marcar()
        {
            sucio = true;
            if (IsVisible) Recargar();
        }

        void Recargar()
        {
            sucio = false;
            tTitulo.Text = lv == null || string.IsNullOrEmpty(etiqueta) ? "Notas" : "Notas · " + etiqueta;
            var items = new List<FilaNota>();
            if (lv != null)
            {
                IEnumerable<(string k, NotaVmt n)> fuentes;
                switch (cbAmbito.SelectedIndex)
                {
                    case 0: { var n = lv.Nota(clave); fuentes = n == null ? new List<(string, NotaVmt)>() : new List<(string, NotaVmt)> { (clave, n) }; break; }
                    case 1: fuentes = partida == null ? new List<(string, NotaVmt)>() : lv.NotasDe(partida).Select(x => (x.clave, x.nota)); break;
                    default: fuentes = lv.NotasDe(null).Select(x => (x.clave, x.nota)); break;
                }
                var q = edBuscar.Text.Trim();
                var tipo = cbTipo.SelectedIndex > 0 ? cbTipo.SelectedItem as string : null;
                foreach (var (k, n) in fuentes)
                {
                    var et = k.Substring(k.LastIndexOf('!') + 1);
                    foreach (var e in n.Entradas)
                    {
                        if (tipo != null && e.Tipo != tipo) continue;
                        if (q.Length > 0 && !(Tiene(e.Titulo, q) || Tiene(e.Texto, q) || Tiene(e.Autor, q) || Tiene(et, q) || Tiene(e.Tipo, q)
                                              || (e.Propiedades ?? new Dictionary<string, string>()).Values.Any(v => Tiene(v, q)))) continue;
                        items.Add(new FilaNota { Dueno = this, Clave = k, Etiqueta = et, E = e });
                    }
                }
            }
            items.Sort((a, b) => b.E.Fecha.CompareTo(a.E.Fecha));
            lista.ItemsSource = items;
            tCuenta.Text = items.Count == 0 ? "" : items.Count.ToString(CultureInfo.CurrentCulture);
            if (items.Count == 0)
            {
                vacio.Visibility = Visibility.Visible;
                vacio.Text = lv == null ? "Abre un libro y elige una celda."
                    : cbAmbito.SelectedIndex == 0 && string.IsNullOrEmpty(edBuscar.Text) && cbTipo.SelectedIndex == 0
                        ? "Esta celda aún no tiene notas. Con «＋ Nueva nota» guardas el motivo de una observación, un criterio de metrado, un supuesto o una consulta."
                        : "No hay notas que cumplan el filtro.";
            }
            else vacio.Visibility = Visibility.Collapsed;
        }

        static bool Tiene(string s, string q) => s != null && s.IndexOf(q, StringComparison.CurrentCultureIgnoreCase) >= 0;

        // ---------------------------------------------------------- acciones

        public void NuevaNota()
        {
            if (lv == null || string.IsNullOrEmpty(clave)) { Estado("Elige primero una celda."); return; }
            if (nueva == null || claveNueva != clave) { nueva = new BorradorNota(); claveNueva = clave; }
            MostrarComposer();
        }

        void MostrarComposer()
        {
            var esquema = DefPropiedad.Copiar(Esquema);
            var ed = new EditorNota(nueva, esquema, NotaUi.EtiquetasDe(lv?.TodasLasNotas()), "Nueva nota en " + etiqueta + (valor.HasValue ? " · valor " + valor.Value.ToString("0.###", CultureInfo.CurrentCulture) : ""));
            ed.AlGuardar = b => GuardarNueva(b);
            ed.AlCancelar = () => { nueva = null; composer.Visibility = Visibility.Collapsed; };
            ed.AlNuevaPropiedad = d => GuardarEsquema(esquema);
            ed.AlQuitarPropiedad = d => GuardarEsquema(esquema);
            composer.Child = ed;
            composer.Visibility = Visibility.Visible;
            ed.Enfocar(true);
        }

        void GuardarNueva(BorradorNota b)
        {
            if (lv == null || string.IsNullOrEmpty(claveNueva)) return;
            if (string.IsNullOrWhiteSpace(b.Texto) && string.IsNullOrWhiteSpace(b.Titulo)) { Estado("Escribe el título o el texto de la nota."); return; }
            if (string.IsNullOrWhiteSpace(b.Texto)) b.Texto = b.Titulo;
            var k = claveNueva; var v = valor; var libro = lv;
            var estado = EstadoRevisionDe(k);
            EntradaNota e = null;
            Ejecutar(() => e = libro.AgregarNota(k, b, v, estado), "Nota guardada en " + etiqueta + ".", () =>
            {
                if (e != null) Abiertas.Add(k + "|" + e.Id);
                nueva = null; composer.Visibility = Visibility.Collapsed; composer.Child = null;
            });
        }

        /// <summary>Estado de la celda en la revisión (para guardarlo con la nota), o null si no está en ningún grupo.</summary>
        string EstadoRevisionDe(string k)
        {
            var it = lv?.Internos.GruposRevision.SelectMany(g => g.Items).Where(x => string.Equals(VentanaRevision.ClaveBase(x.Id), VentanaRevision.ClaveBase(k), StringComparison.OrdinalIgnoreCase))
                       .OrderByDescending(x => x.Fecha ?? DateTime.MinValue).FirstOrDefault();
            return it == null ? null : EstadoCelda.Visible(it);
        }

        public void GuardarEsquema(List<DefPropiedad> esquema)
        {
            if (lv == null) return;
            var libro = lv; var copia = DefPropiedad.Copiar(esquema);
            Ejecutar(() => { libro.Internos.PropiedadesNotas = copia; libro.Guardar(); }, "Propiedades de las notas guardadas en el libro.");
        }

        public void AlternarCasilla(FilaNota f, int indiceCasilla, bool marcada)
        {
            if (lv == null || f?.E == null) return;
            var nuevoTexto = Markdown.AlternarCasilla(f.E.Texto, indiceCasilla, marcada);
            if (nuevoTexto == f.E.Texto) return;
            var b = BorradorNota.De(f.E); b.Texto = nuevoTexto;
            var libro = lv; var k = f.Clave; var id = f.E.Id;
            Ejecutar(() => libro.CambiarEntrada(k, id, b), marcada ? "Casilla marcada." : "Casilla desmarcada.");
        }

        /// <summary>La nota en una ventana grande, para escribir con más espacio.</summary>
        public void Ampliar(FilaNota f)
        {
            if (f?.E == null) return;
            var dlg = new Window
            {
                Title = "Nota · " + f.Etiqueta + " — " + f.E.Titulo,
                Width = 760, Height = 640, MinWidth = 460, MinHeight = 400,
                WindowStartupLocation = WindowStartupLocation.CenterScreen,
            };
            dlg.Resources.MergedDictionaries.Add(Vmx.Recursos);
            Tema.Preparar(dlg);
            dlg.FontSize = 12.5;
            var esquema = DefPropiedad.Copiar(Esquema);
            var ed = new EditorNota(BorradorNota.De(f.E), esquema, NotaUi.EtiquetasDe(lv?.TodasLasNotas()), "Celda " + f.Etiqueta + " · " + NotaUi.Fecha(f.E.Fecha) + (string.IsNullOrEmpty(f.E.Autor) ? "" : " · " + f.E.Autor));
            ed.AlGuardar = b => { GuardarEdicion(f, b); dlg.Close(); };
            ed.AlCancelar = () => dlg.Close();
            ed.AlNuevaPropiedad = d => GuardarEsquema(esquema);
            ed.AlQuitarPropiedad = d => GuardarEsquema(esquema);
            dlg.Content = new ScrollViewer { Content = new Border { Padding = new Thickness(20, 16, 20, 16), Child = ed }, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
            dlg.Loaded += (s, e) => ed.Enfocar();
            dlg.Show();
        }

        public void Editar(FilaNota f) { Borradores[f.Llave] = BorradorNota.De(f.E); }

        public void GuardarEdicion(FilaNota f, BorradorNota b)
        {
            if (string.IsNullOrWhiteSpace(b.Texto) && string.IsNullOrWhiteSpace(b.Titulo)) { Estado("La nota no puede quedar vacía. Para quitarla usa Borrar."); return; }
            if (string.IsNullOrWhiteSpace(b.Texto)) b.Texto = b.Titulo;
            var libro = lv; var k = f.Clave; var id = f.E.Id; var llave = f.Llave;
            Ejecutar(() => { if (!libro.CambiarEntrada(k, id, b)) throw new InvalidOperationException("La nota ya no existe."); },
                     "Nota guardada.", () => Borradores.Remove(llave));
        }

        public void Borrar(FilaNota f)
        {
            if (MessageBox.Show("¿Borrar la nota «" + f.E.Titulo + "»? No se puede deshacer.", "MLINK", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
            var libro = lv; var k = f.Clave; var id = f.E.Id; var llave = f.Llave;
            Ejecutar(() => libro.BorrarEntrada(k, id), "Nota borrada.", () => { Abiertas.Remove(llave); Borradores.Remove(llave); });
        }

        public void IrALaCelda(FilaNota f)
        {
            if (lv == null || !LibroVmt.ParteDeClave(f.Clave, out var hoja, out int fi, out int co)) return;
            try { Vmx.IrACelda(lv, fi, co, hoja); } catch (Exception ex) { Estado("⚠ " + ex.Message); }
        }

        /// <summary>Cambia el modelo en el hilo de Excel (guarda dentro del libro) y vuelve a dibujar la lista al terminar.</summary>
        void Ejecutar(Action modelo, string mensaje, Action despues = null)
        {
            Vmx.EnMacro(modelo).ContinueWith(t => Dispatcher.BeginInvoke(new Action(() =>
            {
                if (t.IsFaulted) { Estado("⚠ No se pudo guardar: " + t.Exception?.InnerException?.Message); return; }
                despues?.Invoke();
                Estado(mensaje);
                Recargar();
                Cambio();
                VentanaRevision.RefrescarSiAbierta();
            })));
        }

        /// <summary>Redibuja las tarjetas (la lista no cambia de elementos, solo se despliega o entra en edición).</summary>
        public void Refrescar() { lista.Items.Refresh(); }
    }

    /// <summary>Una nota de la lista. Plegada: categoría, título, etiquetas y fecha. Desplegada: la nota completa y sus acciones.
    /// En edición: el editor (el borrador sobrevive aunque cambies de celda).</summary>
    sealed class TarjetaNota : Border
    {
        FilaNota f;

        public TarjetaNota()
        {
            Margin = new Thickness(0, 0, 0, 6);
            CornerRadius = new CornerRadius(8);
            BorderThickness = new Thickness(1);
            Padding = new Thickness(10, 7, 10, 8);
            SetResourceReference(BackgroundProperty, "Superficie");
            SetResourceReference(BorderBrushProperty, "Borde");
            DataContextChanged += (a, b) => { f = DataContext as FilaNota; Construir(); };
        }

        void Construir()
        {
            Child = null;
            if (f == null) return;
            var e = f.E;
            var raiz = new StackPanel();
            var tipo = string.IsNullOrEmpty(e.Tipo) ? TiposNota.Observacion : e.Tipo;

            var cab = new DockPanel { Background = Brushes.Transparent, Cursor = Cursors.Hand, ToolTip = f.Abierta ? "Clic: plegar" : "Clic: leer la nota" };
            var chev = new TextBlock { Text = f.Abierta ? "▾" : "▸", Width = 14, FontSize = 12, VerticalAlignment = VerticalAlignment.Center };
            chev.SetResourceReference(TextBlock.ForegroundProperty, "Texto2");
            DockPanel.SetDock(chev, Dock.Left);
            cab.Children.Add(chev);
            var fecha = NotaUi.Texto(e.Fecha.ToString("d MMM", CultureInfo.CurrentCulture), 11, "Texto2");
            fecha.TextWrapping = TextWrapping.NoWrap; fecha.Margin = new Thickness(6, 0, 0, 0);
            DockPanel.SetDock(fecha, Dock.Right);
            cab.Children.Add(fecha);
            var chip = NotaUi.Chip((e.Resuelta ? "✓ " : "") + tipo, TiposNota.Color(tipo), 10.5);
            DockPanel.SetDock(chip, Dock.Left);
            chip.Margin = new Thickness(0, 0, 6, 0);
            cab.Children.Add(chip);
            var titulo = NotaUi.Texto((f.Dueno.VariasCeldas ? f.Etiqueta + " · " : "") + e.Titulo, 12.5, "Texto", FontWeights.SemiBold);
            titulo.TextWrapping = TextWrapping.NoWrap; titulo.TextTrimming = TextTrimming.CharacterEllipsis;
            cab.Children.Add(titulo);
            cab.MouseLeftButtonUp += (a, b) => { if (f.Editando) return; f.Abierta = !f.Abierta; Construir(); };
            raiz.Children.Add(cab);

            if (!f.Abierta)
            {
                var etiquetas = DefPropiedad.Partir(e.Propiedad("Etiquetas"));
                if (etiquetas.Count > 0)
                {
                    var wp = new WrapPanel { Margin = new Thickness(14, 3, 0, 0) };
                    foreach (var x in etiquetas.Take(5)) wp.Children.Add(NotaUi.Chip(x, NotaUi.ColorEtiqueta(x), 10.5));
                    raiz.Children.Add(wp);
                }
                Child = raiz;
                return;
            }

            var cuerpo = new StackPanel { Margin = new Thickness(0, 8, 0, 0) };
            if (f.Editando) Editor(cuerpo);
            else
            {
                var visor = VisorNota.Crear(e, f.Dueno.Esquema, f.Dueno.VariasCeldas ? f.Etiqueta : null, (idx, on) => f.Dueno.AlternarCasilla(f, idx, on), 12.5, true);
                var visorWrap = new Border { Background = Brushes.Transparent, Child = visor, ToolTip = "Doble clic para editar · clic en las casillas para marcarlas" };
                visorWrap.MouseLeftButtonDown += (s, ev) =>
                {
                    if (ev.ClickCount == 2 && !(ev.OriginalSource is CheckBox)) { ev.Handled = true; f.Dueno.Editar(f); Construir(); }
                };
                cuerpo.Children.Add(visorWrap);
                var acc = new WrapPanel { Margin = new Thickness(0, 8, 0, 0) };
                acc.Children.Add(VistaNotas.Btn("✎ Editar", "Edita la nota aquí mismo (también doble clic sobre el texto)", () => { f.Dueno.Editar(f); Construir(); }));
                acc.Children.Add(VistaNotas.Btn("⤢ Ampliar", "Abre la nota en una ventana grande", () => f.Dueno.Ampliar(f)));
                acc.Children.Add(VistaNotas.Btn("Copiar", "Copia el texto Markdown al portapapeles", () => { try { Clipboard.SetText(e.Texto ?? ""); f.Dueno.Estado("Nota copiada al portapapeles."); } catch { } }));
                if (f.Dueno.VariasCeldas) acc.Children.Add(VistaNotas.Btn("Ir a la celda", "Selecciona la celda de esta nota en la hoja", () => f.Dueno.IrALaCelda(f)));
                acc.Children.Add(VistaNotas.Btn("Borrar", "Borra la nota", () => f.Dueno.Borrar(f)));
                cuerpo.Children.Add(acc);
            }
            raiz.Children.Add(cuerpo);
            Child = raiz;
        }

        void Editor(StackPanel cuerpo)
        {
            var b = f.Dueno.Borradores[f.Llave];
            var esquema = DefPropiedad.Copiar(f.Dueno.Esquema);
            var ed = new EditorNota(b, esquema, Enumerable.Empty<string>());
            ed.AlGuardar = x => f.Dueno.GuardarEdicion(f, x);
            ed.AlCancelar = () => { f.Dueno.Borradores.Remove(f.Llave); Construir(); };
            ed.AlNuevaPropiedad = d => f.Dueno.GuardarEsquema(esquema);
            ed.AlQuitarPropiedad = d => f.Dueno.GuardarEsquema(esquema);
            cuerpo.Children.Add(ed);
            ed.Enfocar();
        }
    }

    // ====================================================================== índice

    public sealed class FilaIndice
    {
        public PartidaXl P;
        public string Codigo { get; set; } = "";
        public string Nombre { get; set; } = "";
        public string Unidad { get; set; } = "";
        public string Avance { get; set; } = "";
        public int Datos { get; set; }
        public int ConRegla { get; set; }
        public int Confirmadas { get; set; }
        public int Coinciden { get; set; }
        public int Difieren { get; set; }
        public int Notas { get; set; }
        public int Pendientes { get; set; }
        public int Fila { get; set; }
        /// <summary>Celdas de la partida en revisión y cuántas están Aprobadas o No aplica.</summary>
        public int EnRevision { get; set; }
        public int Revisadas { get; set; }
        /// <summary>Estados de las celdas en revisión dentro del rango de esta partida (barra por estado).</summary>
        public ResumenCeldas Rev { get; set; }
        public double Pct => EnRevision == 0 ? 0 : (double)Revisadas / EnRevision;
        public string Vinculos => EnRevision == 0 ? "" : Revisadas + "/" + EnRevision;
        public string PctTxt => Datos == 0 ? "" : Pct.ToString("P0", CultureInfo.CurrentCulture);
        public string DifTxt => Difieren == 0 ? "" : Difieren.ToString(CultureInfo.InvariantCulture);
        public string NotasTxt => Notas == 0 ? "" : Notas + (Pendientes > 0 ? " ⚑" + Pendientes : "");
        public bool Alerta => Difieren > 0 || Pendientes > 0;
        public string AvanceTxt => (Avance == EstadosAvance.Revisada ? "✔✔ " : Avance == EstadosAvance.Completa ? "✔ " : Avance == EstadosAvance.EnProceso ? "◐ " : "") + Avance;
        public int OrdenAvance => Array.IndexOf(EstadosAvance.Todos, Avance);
    }

    public sealed class VistaIndice : UserControl
    {
        LibroVmt lv;
        PartidaXl actual;
        bool sucio = true;
        List<FilaIndice> filas = new List<FilaIndice>();
        ICollectionView vista;
        string ordenPropiedad;
        ListSortDirection ordenDireccion;
        public Action<string> Estado = s => { };

        readonly TextBlock tResumen = new TextBlock { TextWrapping = TextWrapping.Wrap };
        readonly BarraEstados barra = new BarraEstados(8) { Margin = new Thickness(0, 7, 0, 3) };
        readonly TextBlock tFiltro = new TextBlock { FontSize = 11.5, Margin = new Thickness(0, 2, 0, 0) };
        readonly TextBox edBuscar = new TextBox { ToolTip = "Buscar por código o nombre de partida" };
        readonly ComboBox cbAvance = new ComboBox { Width = 104, Margin = new Thickness(4, 0, 0, 0) };
        readonly CheckBox ckAlertas = new CheckBox { Content = "Con alertas", Margin = new Thickness(8, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center, ToolTip = "Partidas con diferencias frente al dibujo o con pendientes sin resolver" };
        readonly ListView lvIndice = new ListView { Margin = new Thickness(0, 6, 0, 0) };
        readonly TextBlock vacio = new TextBlock { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(6, 14, 6, 0) };

        public VistaIndice()
        {
            var raiz = new DockPanel { Margin = new Thickness(10, 4, 10, 8) };
            var cab = new StackPanel();
            var l1 = new DockPanel();
            var bots = new StackPanel { Orientation = Orientation.Horizontal };
            bots.Children.Add(VistaNotas.Btn("↻", "Actualizar el índice", () => { sucio = true; Refrescar(); }));
            bots.Children.Add(VistaNotas.Btn("Medir todo", "Mide todas las partidas de la hoja en el dibujo (luego pulsa ↻)", () => Complemento.Accion("medirTodo")));
            DockPanel.SetDock(bots, Dock.Right);
            l1.Children.Add(bots);
            l1.Children.Add(new TextBlock { Text = "Índice de partidas", FontSize = 15, FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center });
            cab.Children.Add(l1);
            tResumen.Margin = new Thickness(0, 6, 0, 0);
            cab.Children.Add(tResumen);
            cab.Children.Add(barra);
            var l2 = new WrapPanel { Margin = new Thickness(0, 6, 0, 0) };
            var gbi = VistaNotas.ConHint(edBuscar, "Buscar partida…");
            gbi.Width = 140;
            l2.Children.Add(gbi);
            cbAvance.Items.Add("Todos");
            foreach (var s in EstadosAvance.Todos) cbAvance.Items.Add(s);
            cbAvance.SelectedIndex = 0;
            l2.Children.Add(cbAvance); l2.Children.Add(ckAlertas);
            cab.Children.Add(l2);
            tFiltro.SetResourceReference(TextBlock.ForegroundProperty, "Texto2");
            cab.Children.Add(tFiltro);
            DockPanel.SetDock(cab, Dock.Top);
            raiz.Children.Add(cab);

            var gv = new GridView();
            gv.Columns.Add(Col("Partida", "Codigo", "Codigo", 60));
            gv.Columns.Add(Col("Avance", "AvanceTxt", "OrdenAvance", 108));
            gv.Columns.Add(Col("Revisadas", "Vinculos", "Pct", 66));
            gv.Columns.Add(ColEstados("Estados", 86));
            gv.Columns.Add(ColAlerta("Dif.", "DifTxt", "Difieren", 36));
            gv.Columns.Add(ColAlerta("Notas", "NotasTxt", "Notas", 54));
            gv.Columns.Add(Col("Nombre", "Nombre", "Nombre", 240));
            gv.Columns.Add(Col("Und", "Unidad", "Unidad", 40));
            lvIndice.View = gv;
            lvIndice.AddHandler(System.Windows.Controls.Primitives.ButtonBase.ClickEvent, new RoutedEventHandler(AlEncabezado));
            lvIndice.ToolTip = "Doble clic o Enter: ir a la partida en la hoja · clic en un encabezado: ordenar · clic derecho: avance";
            lvIndice.SelectionMode = SelectionMode.Extended;
            lvIndice.MouseDoubleClick += (a, b) => Ir();
            lvIndice.KeyDown += (a, b) => { if (b.Key == Key.Enter) Ir(); };
            var est = new Style(typeof(ListViewItem), (Style)Vmx.Recursos[typeof(ListViewItem)]);
            // el color de la fila es el avance; las alertas van aparte, en naranja, en Dif. y Notas
            void Color_(string avance, byte r, byte g, byte b, bool negrita)
            {
                var tr = new DataTrigger { Binding = new Binding("Avance"), Value = avance };
                tr.Setters.Add(new Setter(ForegroundProperty, new SolidColorBrush(Color.FromRgb(r, g, b))));
                if (negrita) tr.Setters.Add(new Setter(FontWeightProperty, FontWeights.SemiBold));
                est.Triggers.Add(tr);
            }
            Color_(EstadosAvance.EnProceso, 0x3B, 0x82, 0xF6, false);
            Color_(EstadosAvance.Completa, 0x2F, 0x9E, 0x5F, false);
            Color_(EstadosAvance.Revisada, 0x2F, 0x9E, 0x5F, true);
            lvIndice.ItemContainerStyle = est;
            var menu = new ContextMenu();
            foreach (var s in EstadosAvance.Todos)
            {
                var e = s;
                var mi = new MenuItem { Header = "Avance: " + e };
                mi.Click += (a, b) => PonerAvance(e);
                menu.Items.Add(mi);
            }
            lvIndice.ContextMenu = menu;
            var cont = new Grid();
            cont.Children.Add(lvIndice);
            vacio.SetResourceReference(TextBlock.ForegroundProperty, "Texto2");
            vacio.VerticalAlignment = VerticalAlignment.Top;
            cont.Children.Add(vacio);
            raiz.Children.Add(cont);
            Content = raiz;

            edBuscar.TextChanged += (a, b) => Filtrar();
            cbAvance.SelectionChanged += (a, b) => Filtrar();
            ckAlertas.Click += (a, b) => Filtrar();
            IsVisibleChanged += (a, b) => { if (IsVisible) { sucio = true; Refrescar(); } };
        }

        static GridViewColumn Col(string titulo, string texto, string orden, double ancho)
        {
            var h = new GridViewColumnHeader { Content = titulo, Tag = orden };
            return new GridViewColumn { Header = h, DisplayMemberBinding = new Binding(texto), Width = ancho };
        }

        /// <summary>Columna con la barra de estados de la revisión de cada partida.</summary>
        static GridViewColumn ColEstados(string titulo, double ancho)
        {
            var h = new GridViewColumnHeader { Content = titulo, Tag = "Pct" };
            var f = new FrameworkElementFactory(typeof(BarraEstados));
            f.SetBinding(BarraEstados.ResumenProperty, new Binding("Rev"));
            f.SetValue(FrameworkElement.WidthProperty, ancho - 14);
            f.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
            return new GridViewColumn { Header = h, Width = ancho, CellTemplate = new DataTemplate { VisualTree = f } };
        }

        /// <summary>Columna de alertas: en naranja cuando la partida tiene diferencias o notas pendientes, sea cual sea su avance.</summary>
        static GridViewColumn ColAlerta(string titulo, string texto, string orden, double ancho)
        {
            var c = Col(titulo, texto, orden, ancho);
            var t = new FrameworkElementFactory(typeof(TextBlock));
            t.SetBinding(TextBlock.TextProperty, new Binding(texto));
            var est = new Style(typeof(TextBlock));
            var tr = new DataTrigger { Binding = new Binding("Alerta"), Value = true };
            tr.Setters.Add(new Setter(TextBlock.ForegroundProperty, new SolidColorBrush(Color.FromRgb(0xD9, 0x7A, 0x06))));
            tr.Setters.Add(new Setter(TextBlock.FontWeightProperty, FontWeights.SemiBold));
            est.Triggers.Add(tr);
            t.SetValue(StyleProperty, est);
            c.DisplayMemberBinding = null;
            c.CellTemplate = new DataTemplate { VisualTree = t };
            return c;
        }

        void AlEncabezado(object o, RoutedEventArgs e)
        {
            if (!(e.OriginalSource is GridViewColumnHeader h) || !(h.Tag is string prop)) return;
            ordenDireccion = prop == ordenPropiedad && ordenDireccion == ListSortDirection.Ascending ? ListSortDirection.Descending : ListSortDirection.Ascending;
            ordenPropiedad = prop;
            AplicarOrden();
        }

        void AplicarOrden()
        {
            if (vista == null) return;
            vista.SortDescriptions.Clear();
            if (ordenPropiedad != null) vista.SortDescriptions.Add(new SortDescription(ordenPropiedad, ordenDireccion));
        }

        /// <summary>Lo llama el panel al cambiar de celda. Con el índice a la vista solo marca la partida de la celda.</summary>
        public void Cargar(LibroVmt libro, PartidaXl p)
        {
            bool otro = libro != lv;
            lv = libro; actual = p;
            if (otro) sucio = true;
            if (!IsVisible) return;
            if (sucio) Refrescar(); else SeleccionarActual();
        }

        public void MarcarSucio() { sucio = true; if (IsVisible) Refrescar(); }

        static void Sumar(ResumenCeldas a, ResumenCeldas b)
        {
            a.Total += b.Total; a.Pendiente += b.Pendiente; a.PorVerificar += b.PorVerificar; a.Observada += b.Observada; a.Error += b.Error;
            a.Corregida += b.Corregida; a.Aprobada += b.Aprobada; a.NoAplica += b.NoAplica;
        }

        public void Refrescar()
        {
            if (!sucio) return;
            sucio = false;
            if (lv == null || !lv.Analizado)
            {
                filas = new List<FilaIndice>();
                lvIndice.ItemsSource = null; vista = null;
                tResumen.Text = ""; barra.Resumen = null; tFiltro.Text = "";
                vacio.Visibility = Visibility.Visible;
                vacio.Text = "Analiza la hoja (pestaña Metrados → Analizar hoja) para ver el índice de partidas.";
                return;
            }
            var res = lv.ResumenPartidas();
            var nts = lv.NotasPorPartida();
            // estados de celda por partida según su rango de filas: una partida repetida lleva su propio avance
            var rev = lv.RevisionPorPartida().ToDictionary(kv => kv.Key, kv => RevisionCeldas.Resumir(kv.Value));
            var total = new ResumenCeldas();
            var nuevo = new List<FilaIndice>(lv.Partidas.Count);
            foreach (var p in lv.Partidas)
            {
                res.TryGetValue(p, out var r);
                nts.TryGetValue(p, out var n);
                lv.Internos.Avance.TryGetValue(LibroVmt.ClaveAvance(p, lv.Hoja), out var av);
                rev.TryGetValue(p, out var rc);
                if (rc != null) Sumar(total, rc);
                nuevo.Add(new FilaIndice
                {
                    P = p, Codigo = lv.EtiquetaPartida(p), Nombre = p.Nombre, Unidad = p.Unidad, Avance = av?.Estado ?? EstadosAvance.Pendiente, Fila = p.FilaIni,
                    Datos = r.datos, ConRegla = r.conRegla, Confirmadas = r.confirmadas, Coinciden = r.ok, Difieren = r.difieren, Notas = n.entradas, Pendientes = n.pendientes,
                    EnRevision = rc?.Total ?? 0, Revisadas = rc?.Cerradas ?? 0, Rev = rc,
                });
            }
            filas = nuevo;
            int datos = filas.Sum(x => x.Datos), enRev = filas.Sum(x => x.EnRevision), revisadas = filas.Sum(x => x.Revisadas), dif = filas.Sum(x => x.Difieren), pend = filas.Sum(x => x.Pendientes);
            int completas = filas.Count(x => x.Avance == EstadosAvance.Completa || x.Avance == EstadosAvance.Revisada);
            tResumen.Text = filas.Count + " partidas · " + completas + " completas o revisadas · " + datos + " datos · " + revisadas + " de " + enRev + " celdas en revisión aprobadas o no aplica"
                            + (dif > 0 ? " · " + dif + " difieren del dibujo" : "") + (pend > 0 ? " · " + pend + " pendientes de nota" : "");
            barra.Resumen = total;
            lvIndice.ItemsSource = filas;
            vista = CollectionViewSource.GetDefaultView(filas);
            vista.Filter = Pasa;
            AplicarOrden();
            Filtrar();
            SeleccionarActual();
        }

        bool Pasa(object o)
        {
            var f = (FilaIndice)o;
            var q = edBuscar.Text.Trim();
            if (q.Length > 0 && f.Codigo.IndexOf(q, StringComparison.CurrentCultureIgnoreCase) < 0 && f.Nombre.IndexOf(q, StringComparison.CurrentCultureIgnoreCase) < 0) return false;
            if (cbAvance.SelectedIndex > 0 && f.Avance != (string)cbAvance.SelectedItem) return false;
            if (ckAlertas.IsChecked == true && !f.Alerta) return false;
            return true;
        }

        void Filtrar()
        {
            if (vista == null) return;
            vista.Refresh();
            int n = vista.Cast<object>().Count();
            tFiltro.Text = n == filas.Count ? "" : "Mostrando " + n + " de " + filas.Count;
            vacio.Visibility = n == 0 ? Visibility.Visible : Visibility.Collapsed;
            vacio.Text = n == 0 ? (filas.Count == 0 ? "La hoja analizada no tiene partidas." : "Ninguna partida cumple el filtro.") : "";
        }

        void SeleccionarActual()
        {
            if (actual == null || vista == null) return;
            var f = filas.FirstOrDefault(x => x.P == actual);
            if (f == null || lvIndice.SelectedItem == f) return;
            lvIndice.SelectedItem = f;
            lvIndice.ScrollIntoView(f);
        }

        void Ir()
        {
            if (!(lvIndice.SelectedItem is FilaIndice f) || lv == null) return;
            try { Vmx.IrACelda(lv, f.P.FilaIni, 1); } catch (Exception ex) { Registro.Log(ex.ToString()); Estado("⚠ " + ex.Message); }
        }

        void PonerAvance(string estado)
        {
            if (lv == null) return;
            try
            {
                var sel = lvIndice.SelectedItems.OfType<FilaIndice>().ToList();
                foreach (var f in sel) lv.PonerAvance(f.P, estado);
                Estado("Avance de " + sel.Count + " partida(s): " + estado + " (guardado en el libro).");
                sucio = true; Refrescar();
            }
            catch (Exception ex) { Registro.Log(ex.ToString()); Estado("⚠ " + ex.Message); }
        }
    }
}
