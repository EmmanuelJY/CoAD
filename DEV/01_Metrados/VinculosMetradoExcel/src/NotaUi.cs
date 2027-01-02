// Piezas de interfaz de las notas (MLINK Excel 0.8.0), compartidas por la pestaña Notas del panel y la ventana de revisión:
//  · EditorNota: título, categoría, propiedades al estilo de Notion (con «+ Agregar propiedad») y el texto en Markdown en vivo;
//  · VisorNota: la nota en lectura (propiedades y texto con formato);
//  · FilaNota: una línea de lista con el título, la categoría, las etiquetas y la fecha.
// No guardan nada por sí mismas: devuelven un BorradorNota y quien las usa lo escribe en el libro desde el hilo de Excel.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using VinculosMetrado;

namespace VinculosMetradoExcel
{
    public sealed class BorradorNota
    {
        public string Titulo = "", Tipo = TiposNota.Observacion, Texto = "";
        public bool Resuelta;
        public Dictionary<string, string> Propiedades = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        public static BorradorNota De(EntradaNota e) => new BorradorNota
        {
            Titulo = e.Titulo ?? "", Tipo = string.IsNullOrEmpty(e.Tipo) ? TiposNota.Observacion : e.Tipo, Texto = e.Texto ?? "", Resuelta = e.Resuelta,
            Propiedades = new Dictionary<string, string>(e.Propiedades ?? new Dictionary<string, string>(), StringComparer.OrdinalIgnoreCase),
        };

        /// <summary>Copia lo escrito a una entrada (título, categoría, texto y propiedades).</summary>
        public void Aplicar(EntradaNota e)
        {
            e.Texto = (Texto ?? "").Trim();
            e.Titulo = EntradaNota.TituloDe(Titulo, e.Texto);
            if (!string.IsNullOrEmpty(Tipo)) e.Tipo = Tipo;
            e.Resuelta = Resuelta;
            var p = (Propiedades ?? new Dictionary<string, string>()).Where(kv => !string.IsNullOrWhiteSpace(kv.Key) && !string.IsNullOrWhiteSpace(kv.Value))
                                                                    .ToDictionary(kv => kv.Key.Trim(), kv => kv.Value.Trim(), StringComparer.OrdinalIgnoreCase);
            e.Propiedades = p.Count == 0 ? null : p;
        }
    }

    public static class NotaUi
    {
        public static Brush Pincel(string hex) { var b = (Brush)new BrushConverter().ConvertFromString(hex); b.Freeze(); return b; }

        public static TextBlock Texto(string s, double tam = 12.5, string color = "Texto", FontWeight? peso = null)
        {
            var t = new TextBlock { Text = s ?? "", FontSize = tam, TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center };
            if (peso != null) t.FontWeight = peso.Value;
            t.SetResourceReference(TextBlock.ForegroundProperty, color);
            return t;
        }

        /// <summary>Etiqueta redondeada de color (categoría, etiqueta, estado).</summary>
        public static Border Chip(string texto, string hexFondo, double tam = 11, Action quitar = null)
        {
            var sp = new StackPanel { Orientation = Orientation.Horizontal };
            sp.Children.Add(new TextBlock { Text = texto, FontSize = tam, FontWeight = FontWeights.SemiBold, Foreground = Brushes.Black, VerticalAlignment = VerticalAlignment.Center });
            if (quitar != null)
            {
                var x = new TextBlock { Text = " ×", FontSize = tam, Foreground = Brushes.Black, Opacity = 0.6, Cursor = Cursors.Hand, ToolTip = "Quitar", VerticalAlignment = VerticalAlignment.Center };
                x.MouseLeftButtonUp += (s, e) => { e.Handled = true; quitar(); };
                sp.Children.Add(x);
            }
            return new Border
            {
                CornerRadius = new CornerRadius(9), Padding = new Thickness(7, 1, 7, 1), Margin = new Thickness(0, 1, 4, 1),
                VerticalAlignment = VerticalAlignment.Center, Background = Pincel(hexFondo), Child = sp,
            };
        }

        public static string ColorEtiqueta(string t)
        {
            var paleta = new[] { "#E3E2E0", "#EEE0DA", "#FADEC9", "#FDECC8", "#DBEDDB", "#D3E5EF", "#E8DEEE", "#F5E0E9" };
            int h = 0;
            foreach (var ch in (t ?? "").ToLowerInvariant()) h = (h * 31 + ch) & 0x7fffffff;
            return paleta[h % paleta.Length];
        }

        public static string Glifo(string tipo)
        {
            switch (tipo)
            {
                case TiposPropiedad.Numero: return "#";
                case TiposPropiedad.Fecha: return "◷";
                case TiposPropiedad.Casilla: return "☑";
                case TiposPropiedad.Seleccion: return "◉";
                case TiposPropiedad.Etiquetas: return "☰";
                default: return "≡";
            }
        }

        public static string Fecha(DateTime f) => f.ToString("d MMM yyyy, HH:mm", CultureInfo.CurrentCulture);

        /// <summary>Etiquetas ya usadas en las notas del libro, para sugerirlas.</summary>
        public static List<string> EtiquetasDe(IEnumerable<EntradaNota> notas) =>
            (notas ?? Enumerable.Empty<EntradaNota>()).SelectMany(e => DefPropiedad.Partir(e.Propiedad("Etiquetas")))
                .Distinct(StringComparer.CurrentCultureIgnoreCase).OrderBy(x => x, StringComparer.CurrentCultureIgnoreCase).ToList();

        /// <summary>Una fila de propiedad al estilo de Notion: nombre atenuado a la izquierda, valor a la derecha.</summary>
        public static Grid Propiedad(string glifo, string nombre, UIElement valor, double ancho = 124)
        {
            var g = new Grid { Margin = new Thickness(0, 1, 0, 1), MinHeight = 26 };
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(ancho) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            var sp = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, 5, 6, 0) };
            var gl = Texto(glifo, 11.5, "Apagado"); gl.Width = 16; gl.TextWrapping = TextWrapping.NoWrap;
            var nm = Texto(nombre, 12, "Texto2"); nm.TextTrimming = TextTrimming.CharacterEllipsis; nm.TextWrapping = TextWrapping.NoWrap;
            sp.Children.Add(gl); sp.Children.Add(nm);
            sp.ToolTip = nombre;
            g.Children.Add(sp);
            if (valor is FrameworkElement fe) fe.VerticalAlignment = VerticalAlignment.Center;
            Grid.SetColumn(valor, 1);
            g.Children.Add(valor);
            return g;
        }

        public static Button Boton(string texto, string tip, Action accion, bool primario = false, bool plano = false)
        {
            var b = new Button { Content = texto, ToolTip = tip, Padding = new Thickness(10, 3, 10, 3), Margin = new Thickness(0, 0, 6, 0) };
            if (primario) b.SetResourceReference(FrameworkElement.StyleProperty, "Primario");
            else if (plano) b.SetResourceReference(FrameworkElement.StyleProperty, "Plano");
            b.Click += (a, e) => { try { accion(); } catch (Exception ex) { Registro.Log(ex.ToString()); } };
            return b;
        }

        public static Border Separador(double arriba = 8, double abajo = 8)
        {
            var b = new Border { Height = 1, Margin = new Thickness(0, arriba, 0, abajo) };
            b.SetResourceReference(Border.BackgroundProperty, "Borde");
            return b;
        }
    }

    /// <summary>Editor de una nota: título grande, propiedades y cuerpo en Markdown en vivo. Esc cancela, Ctrl+Enter guarda.</summary>
    public sealed class EditorNota : UserControl
    {
        public Action<BorradorNota> AlGuardar = b => { };
        public Action AlCancelar = () => { };
        /// <summary>El usuario agregó una propiedad a las notas del libro: hay que guardarla.</summary>
        public Action<DefPropiedad> AlNuevaPropiedad = d => { };
        /// <summary>El usuario quitó una propiedad de las notas del libro.</summary>
        public Action<DefPropiedad> AlQuitarPropiedad = d => { };
        /// <summary>Se cambió algo (para conservar el borrador si se cambia de celda).</summary>
        public Action<BorradorNota> AlCambiar = b => { };

        readonly BorradorNota b;
        readonly List<DefPropiedad> esquema;
        readonly List<string> etiquetasLibro;
        readonly TextBox edTitulo = new TextBox { FontSize = 16, FontWeight = FontWeights.SemiBold, BorderThickness = new Thickness(0, 0, 0, 1), Padding = new Thickness(2, 3, 2, 4), Background = Brushes.Transparent };
        readonly ComboBox cbTipo = new ComboBox { MinWidth = 160, HorizontalAlignment = HorizontalAlignment.Left };
        readonly StackPanel props = new StackPanel { Margin = new Thickness(0, 6, 0, 0) };
        readonly EditorVivo cuerpo = new EditorVivo { MinAlto = 120, MaxAlto = 360 };
        readonly TextBlock tInfo = new TextBlock { FontSize = 11.5, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 2) };

        public EditorNota(BorradorNota borrador, List<DefPropiedad> esquemaLibro, IEnumerable<string> etiquetas, string info = null, bool conBotones = true)
        {
            b = borrador ?? new BorradorNota();
            esquema = esquemaLibro ?? DefPropiedad.PorDefecto();
            etiquetasLibro = (etiquetas ?? Enumerable.Empty<string>()).ToList();

            var raiz = new StackPanel();
            tInfo.SetResourceReference(TextBlock.ForegroundProperty, "Texto2");
            tInfo.Text = info ?? "";
            tInfo.Visibility = string.IsNullOrEmpty(info) ? Visibility.Collapsed : Visibility.Visible;
            raiz.Children.Add(tInfo);

            edTitulo.Text = b.Titulo;
            edTitulo.SetResourceReference(TextBox.BorderBrushProperty, "Borde");
            var gT = VistaNotas.ConHint(edTitulo, "Título de la nota");
            ((TextBlock)((Grid)gT).Children[1]).FontSize = 15;
            raiz.Children.Add(gT);
            edTitulo.TextChanged += (s, e) => { b.Titulo = edTitulo.Text; AlCambiar(b); };

            foreach (var t in TiposNota.Categorias) cbTipo.Items.Add(t);
            if (!string.IsNullOrEmpty(b.Tipo) && !cbTipo.Items.Contains(b.Tipo)) cbTipo.Items.Add(b.Tipo);      // categorías antiguas
            cbTipo.SelectedItem = string.IsNullOrEmpty(b.Tipo) ? TiposNota.Observacion : b.Tipo;
            cbTipo.SelectionChanged += (s, e) => { b.Tipo = cbTipo.SelectedItem as string ?? b.Tipo; AlCambiar(b); };
            raiz.Children.Add(props);
            DibujarPropiedades();

            cuerpo.Margin = new Thickness(0, 8, 0, 0);
            cuerpo.Texto = b.Texto;
            cuerpo.AlCambiar = t => { b.Texto = t; AlCambiar(b); };
            cuerpo.AlGuardar = Guardar;
            cuerpo.AlCancelar = () => AlCancelar();
            raiz.Children.Add(cuerpo);

            if (conBotones)
            {
                var bt = new DockPanel { Margin = new Thickness(0, 8, 0, 0), LastChildFill = false };
                var ayuda = NotaUi.Texto("Ctrl+Enter guarda · Esc cancela", 11, "Apagado");
                DockPanel.SetDock(ayuda, Dock.Right);
                bt.Children.Add(ayuda);
                bt.Children.Add(NotaUi.Boton("Guardar", "Ctrl+Enter", Guardar, true));
                bt.Children.Add(NotaUi.Boton("Cancelar", "Esc", () => AlCancelar()));
                raiz.Children.Add(bt);
            }
            Content = raiz;
            PreviewKeyDown += (s, e) =>
            {
                if (e.Key == Key.Enter && (Keyboard.Modifiers & ModifierKeys.Control) != 0) { e.Handled = true; Guardar(); }
                else if (e.Key == Key.Escape) { e.Handled = true; AlCancelar(); }
            };
        }

        public void Enfocar(bool titulo = false)
        {
            Dispatcher.BeginInvoke(new Action(() => { if (titulo || edTitulo.Text.Length == 0 && b.Texto.Length > 0) { edTitulo.Focus(); edTitulo.CaretIndex = edTitulo.Text.Length; } else cuerpo.Enfocar(); }),
                                   System.Windows.Threading.DispatcherPriority.Input);
        }

        public BorradorNota Borrador => b;

        void Guardar()
        {
            b.Titulo = edTitulo.Text;
            b.Texto = cuerpo.Texto;
            b.Tipo = cbTipo.SelectedItem as string ?? b.Tipo;
            AlGuardar(b);
        }

        void DibujarPropiedades()
        {
            props.Children.Clear();
            props.Children.Add(NotaUi.Propiedad("◉", "Categoría", cbTipo));
            foreach (var d in esquema.ToList())
            {
                var fila = NotaUi.Propiedad(NotaUi.Glifo(d.Tipo), d.Nombre, Control(d));
                var dl = d;
                var cm = new ContextMenu();
                var mi = new MenuItem { Header = "Quitar «" + d.Nombre + "» de las notas del libro" };
                mi.Click += (s, e) =>
                {
                    esquema.Remove(dl);
                    AlQuitarPropiedad(dl);
                    DibujarPropiedades();
                };
                cm.Items.Add(mi);
                ((FrameworkElement)fila.Children[0]).ContextMenu = cm;
                props.Children.Add(fila);
            }
            var mas = new TextBlock { Text = "＋ Agregar propiedad", FontSize = 12, Cursor = Cursors.Hand, Margin = new Thickness(0, 4, 0, 0), ToolTip = "Agrega una propiedad a todas las notas de este libro" };
            mas.SetResourceReference(TextBlock.ForegroundProperty, "Texto2");
            mas.MouseEnter += (s, e) => mas.SetResourceReference(TextBlock.ForegroundProperty, "Acento");
            mas.MouseLeave += (s, e) => mas.SetResourceReference(TextBlock.ForegroundProperty, "Texto2");
            mas.MouseLeftButtonUp += (s, e) =>
            {
                var d = DialogoPropiedad.Pedir(Window.GetWindow(this), esquema);
                if (d == null) return;
                esquema.Add(d);
                AlNuevaPropiedad(d);
                DibujarPropiedades();
            };
            props.Children.Add(mas);
        }

        string Valor(DefPropiedad d) => b.Propiedades.TryGetValue(d.Nombre, out var v) ? v ?? "" : "";
        void Poner(DefPropiedad d, string v)
        {
            if (string.IsNullOrWhiteSpace(v)) b.Propiedades.Remove(d.Nombre); else b.Propiedades[d.Nombre] = v.Trim();
            AlCambiar(b);
        }

        UIElement Control(DefPropiedad d)
        {
            switch (d.Tipo)
            {
                case TiposPropiedad.Casilla:
                {
                    var ck = new CheckBox { IsChecked = Valor(d) == "Sí", VerticalAlignment = VerticalAlignment.Center };
                    ck.Click += (s, e) => Poner(d, ck.IsChecked == true ? "Sí" : "");
                    return ck;
                }
                case TiposPropiedad.Seleccion:
                {
                    var cb = new ComboBox { MinWidth = 160, HorizontalAlignment = HorizontalAlignment.Left };
                    const string nueva = "＋ Otra opción…";
                    void Llenar(string elegido)
                    {
                        cb.Items.Clear();
                        cb.Items.Add("—");
                        foreach (var o in d.Opciones) cb.Items.Add(o);
                        if (elegido.Length > 0 && !d.Opciones.Contains(elegido)) cb.Items.Add(elegido);
                        cb.Items.Add(nueva);
                        cb.SelectedItem = elegido.Length > 0 ? elegido : "—";
                    }
                    Llenar(Valor(d));
                    cb.SelectionChanged += (s, e) =>
                    {
                        var v = cb.SelectedItem as string;
                        if (v == null) return;
                        if (v == nueva)
                        {
                            var t = DialogoPropiedad.Texto(Window.GetWindow(this), "Nueva opción de «" + d.Nombre + "»", "");
                            if (string.IsNullOrWhiteSpace(t)) { Llenar(Valor(d)); return; }
                            t = t.Trim();
                            if (!d.Opciones.Contains(t)) { d.Opciones.Add(t); AlNuevaPropiedad(null); }
                            Poner(d, t);
                            Dispatcher.BeginInvoke(new Action(() => Llenar(t)));
                            return;
                        }
                        Poner(d, v == "—" ? "" : v);
                    };
                    return cb;
                }
                case TiposPropiedad.Etiquetas:
                {
                    var wp = new WrapPanel { VerticalAlignment = VerticalAlignment.Center };
                    var ed = new TextBox { MinWidth = 110, Padding = new Thickness(4, 2, 4, 2), ToolTip = "Escribe y pulsa Enter (o coma) para agregar" };
                    var hint = VistaNotas.ConHint(ed, "Agregar…");
                    var sug = new ComboBox { Width = 26, Margin = new Thickness(2, 0, 0, 0), ToolTip = "Etiquetas ya usadas en el libro" };
                    void Dibujar()
                    {
                        wp.Children.Clear();
                        var l = DefPropiedad.Partir(Valor(d));
                        foreach (var t in l)
                        {
                            var tt = t;
                            wp.Children.Add(NotaUi.Chip(t, NotaUi.ColorEtiqueta(t), 11, () => { Poner(d, DefPropiedad.Unir(DefPropiedad.Partir(Valor(d)).Where(x => !string.Equals(x, tt, StringComparison.CurrentCultureIgnoreCase)))); Dibujar(); }));
                        }
                        wp.Children.Add(hint);
                        sug.Items.Clear();
                        foreach (var t in etiquetasLibro.Concat(d.Opciones).Distinct(StringComparer.CurrentCultureIgnoreCase).Where(x => !l.Contains(x, StringComparer.CurrentCultureIgnoreCase))) sug.Items.Add(t);
                        sug.Visibility = sug.Items.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
                        wp.Children.Add(sug);
                    }
                    void Agregar(string t)
                    {
                        t = (t ?? "").Trim().Trim(',', ';').Trim();
                        if (t.Length == 0) return;
                        Poner(d, DefPropiedad.Unir(DefPropiedad.Partir(Valor(d)).Concat(new[] { t })));
                        Dibujar();
                        ed.Focus();
                    }
                    ed.PreviewKeyDown += (s, e) =>
                    {
                        if (e.Key == Key.Enter || e.Key == Key.OemComma || e.Key == Key.Tab && ed.Text.Trim().Length > 0)
                        {
                            e.Handled = true; var t = ed.Text; ed.Text = ""; Agregar(t);
                        }
                        else if (e.Key == Key.Back && ed.Text.Length == 0)
                        {
                            var l = DefPropiedad.Partir(Valor(d));
                            if (l.Count > 0) { l.RemoveAt(l.Count - 1); Poner(d, DefPropiedad.Unir(l)); Dibujar(); ed.Focus(); e.Handled = true; }
                        }
                    };
                    ed.LostKeyboardFocus += (s, e) => { if (ed.Text.Trim().Length > 0) { var t = ed.Text; ed.Text = ""; Agregar(t); } };
                    sug.SelectionChanged += (s, e) => { if (sug.SelectedItem is string t) Dispatcher.BeginInvoke(new Action(() => Agregar(t))); };
                    Dibujar();
                    return wp;
                }
                default:
                {
                    var tb = new TextBox { Text = Valor(d), Padding = new Thickness(5, 3, 5, 3) };
                    var hint = d.Tipo == TiposPropiedad.Fecha ? "aaaa-mm-dd" : d.Tipo == TiposPropiedad.Numero ? "0" : "Vacío";
                    tb.TextChanged += (s, e) => Poner(d, tb.Text);
                    if (d.Tipo == TiposPropiedad.Fecha)
                        tb.LostKeyboardFocus += (s, e) =>
                        {
                            if (DateTime.TryParse(tb.Text, CultureInfo.CurrentCulture, DateTimeStyles.None, out var f)) tb.Text = f.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
                        };
                    return VistaNotas.ConHint(tb, hint);
                }
            }
        }
    }

    /// <summary>Diálogos pequeños: nueva propiedad y pedir un texto.</summary>
    static class DialogoPropiedad
    {
        static Window Ventana(Window duenio, string titulo)
        {
            var w = new Window
            {
                Title = titulo, Width = 400, SizeToContent = SizeToContent.Height, ResizeMode = ResizeMode.NoResize,
                WindowStartupLocation = duenio != null ? WindowStartupLocation.CenterOwner : WindowStartupLocation.CenterScreen,
                ShowInTaskbar = false,
            };
            try { if (duenio != null && duenio.IsLoaded) w.Owner = duenio; } catch { }
            Tema.Llenar(w.Resources);      // recursos propios: el diálogo puede abrirse desde el hilo del panel o desde el de la ventana de revisión
            Tema.Preparar(w);
            w.FontSize = 12.5;
            return w;
        }

        public static string Texto(Window duenio, string titulo, string defecto)
        {
            var w = Ventana(duenio, titulo);
            var sp = new StackPanel { Margin = new Thickness(14) };
            var tb = new TextBox { Text = defecto ?? "" };
            sp.Children.Add(tb);
            string r = null;
            sp.Children.Add(Pie(w, () => { r = tb.Text; return true; }));
            w.Content = sp;
            w.Loaded += (s, e) => { tb.Focus(); tb.SelectAll(); };
            w.ShowDialog();
            return r;
        }

        public static DefPropiedad Pedir(Window duenio, List<DefPropiedad> existentes)
        {
            var w = Ventana(duenio, "Agregar propiedad a las notas");
            var sp = new StackPanel { Margin = new Thickness(14) };
            sp.Children.Add(NotaUi.Texto("Nombre", 12, "Texto2"));
            var edN = new TextBox { Margin = new Thickness(0, 2, 0, 8) };
            sp.Children.Add(edN);
            sp.Children.Add(NotaUi.Texto("Tipo", 12, "Texto2"));
            var cb = new ComboBox { Margin = new Thickness(0, 2, 0, 8) };
            foreach (var t in TiposPropiedad.Todos) cb.Items.Add(t);
            cb.SelectedItem = TiposPropiedad.Texto;
            sp.Children.Add(cb);
            var lOp = NotaUi.Texto("Opciones (separadas por coma)", 12, "Texto2");
            var edO = new TextBox { Margin = new Thickness(0, 2, 0, 0) };
            sp.Children.Add(lOp); sp.Children.Add(edO);
            void Ver() { var v = cb.SelectedItem as string; lOp.Visibility = edO.Visibility = v == TiposPropiedad.Seleccion || v == TiposPropiedad.Etiquetas ? Visibility.Visible : Visibility.Collapsed; }
            cb.SelectionChanged += (s, e) => Ver();
            Ver();
            DefPropiedad r = null;
            var aviso = NotaUi.Texto("", 11.5, "Texto2");
            sp.Children.Add(aviso);
            sp.Children.Add(Pie(w, () =>
            {
                var n = edN.Text.Trim();
                if (n.Length == 0) { aviso.Text = "Escribe el nombre."; return false; }
                if (string.Equals(n, "Categoría", StringComparison.CurrentCultureIgnoreCase) || string.Equals(n, "Título", StringComparison.CurrentCultureIgnoreCase)
                    || existentes.Any(x => string.Equals(x.Nombre, n, StringComparison.CurrentCultureIgnoreCase))) { aviso.Text = "Ya hay una propiedad con ese nombre."; return false; }
                r = new DefPropiedad
                {
                    Nombre = n, Tipo = cb.SelectedItem as string ?? TiposPropiedad.Texto,
                    Opciones = edO.Text.Split(new[] { ',', ';' }, StringSplitOptions.RemoveEmptyEntries).Select(x => x.Trim()).Where(x => x.Length > 0).Distinct().ToList(),
                };
                return true;
            }));
            w.Content = sp;
            w.Loaded += (s, e) => edN.Focus();
            w.ShowDialog();
            return r;
        }

        static UIElement Pie(Window w, Func<bool> aceptar)
        {
            var bp = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 14, 0, 0) };
            var ok = new Button { Content = "Aceptar", MinWidth = 84, IsDefault = true, Margin = new Thickness(0, 0, 6, 0) };
            ok.SetResourceReference(FrameworkElement.StyleProperty, "Primario");
            var can = new Button { Content = "Cancelar", MinWidth = 84, IsCancel = true };
            ok.Click += (s, e) => { if (aceptar()) { w.DialogResult = true; w.Close(); } };
            bp.Children.Add(ok); bp.Children.Add(can);
            return bp;
        }
    }

    /// <summary>La nota en lectura: título, propiedades con valor y el texto con formato.</summary>
    public static class VisorNota
    {
        /// <param name="compacto">Sin título ni categoría (ya están en la cabecera de la tarjeta).</param>
        public static FrameworkElement Crear(EntradaNota e, List<DefPropiedad> esquema, string celda = null, Action<int, bool> casilla = null, double tam = 12.5, bool compacto = false)
        {
            var sp = new StackPanel();
            var tipo = string.IsNullOrEmpty(e.Tipo) ? TiposNota.Observacion : e.Tipo;
            if (!compacto)
            {
                var t = NotaUi.Texto(e.Titulo, tam + 4, "Texto", FontWeights.SemiBold);
                t.Margin = new Thickness(0, 0, 0, 6);
                sp.Children.Add(t);
                sp.Children.Add(NotaUi.Propiedad("◉", "Categoría", NotaUi.Chip((e.Resuelta ? "✓ " : "") + tipo, TiposNota.Color(tipo))));
            }
            var quien = NotaUi.Texto(NotaUi.Fecha(e.Fecha) + (string.IsNullOrEmpty(e.Autor) ? "" : " · " + e.Autor), 12);
            sp.Children.Add(NotaUi.Propiedad("◷", "Creada", quien));
            if (!string.IsNullOrEmpty(celda)) sp.Children.Add(NotaUi.Propiedad("▦", "Celda", NotaUi.Texto(celda, 12)));
            if (e.Valor.HasValue || !string.IsNullOrEmpty(e.EstadoCelda))
            {
                var s = (e.Valor.HasValue ? e.Valor.Value.ToString("0.###", CultureInfo.CurrentCulture) : "") + (!string.IsNullOrEmpty(e.EstadoCelda) ? (e.Valor.HasValue ? " · " : "") + e.EstadoCelda : "");
                sp.Children.Add(NotaUi.Propiedad("#", "Celda entonces", NotaUi.Texto(s, 12)));
            }
            var nombres = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var d in esquema ?? new List<DefPropiedad>())
            {
                nombres.Add(d.Nombre);
                var v = e.Propiedad(d.Nombre);
                if (v.Length == 0) continue;
                sp.Children.Add(NotaUi.Propiedad(NotaUi.Glifo(d.Tipo), d.Nombre, Valor(d.Tipo, v)));
            }
            // propiedades que ya no están en el libro: se muestran igual para no esconder datos
            foreach (var kv in e.Propiedades ?? new Dictionary<string, string>())
                if (!nombres.Contains(kv.Key) && !string.IsNullOrWhiteSpace(kv.Value))
                    sp.Children.Add(NotaUi.Propiedad("≡", kv.Key, Valor(TiposPropiedad.Texto, kv.Value)));

            sp.Children.Add(NotaUi.Separador(8, 6));
            if (!string.IsNullOrWhiteSpace(e.Texto) && e.Texto.Trim() != e.Titulo.Trim())
                sp.Children.Add(Markdown.Render(e.Texto, tam, casilla));
            else
            {
                var v = NotaUi.Texto("Sin texto además del título.", 12, "Apagado");
                sp.Children.Add(v);
            }
            return sp;
        }

        static UIElement Valor(string tipo, string v)
        {
            if (tipo == TiposPropiedad.Etiquetas)
            {
                var wp = new WrapPanel();
                foreach (var t in DefPropiedad.Partir(v)) wp.Children.Add(NotaUi.Chip(t, NotaUi.ColorEtiqueta(t)));
                return wp;
            }
            if (tipo == TiposPropiedad.Seleccion) { var w = new WrapPanel(); w.Children.Add(NotaUi.Chip(v, NotaUi.ColorEtiqueta(v))); return w; }
            if (tipo == TiposPropiedad.Casilla) return NotaUi.Texto(v == "Sí" ? "☑" : "☐", 13);
            return NotaUi.Texto(v, 12);
        }
    }

    /// <summary>Una nota como línea de lista: punto de color de la categoría, título, etiquetas y fecha.</summary>
    public static class FilaNotaUi
    {
        public static FrameworkElement Crear(EntradaNota e, string celda, Action abrir)
        {
            var b = new Border { CornerRadius = new CornerRadius(6), Padding = new Thickness(8, 5, 8, 5), Margin = new Thickness(0, 0, 0, 3), Cursor = Cursors.Hand, BorderThickness = new Thickness(1) };
            b.SetResourceReference(Border.BackgroundProperty, "Superficie");
            b.SetResourceReference(Border.BorderBrushProperty, "Borde");
            b.MouseEnter += (s, x) => b.SetResourceReference(Border.BackgroundProperty, "Hover");
            b.MouseLeave += (s, x) => b.SetResourceReference(Border.BackgroundProperty, "Superficie");
            var tipo = string.IsNullOrEmpty(e.Tipo) ? TiposNota.Observacion : e.Tipo;
            b.ToolTip = tipo + " · " + NotaUi.Fecha(e.Fecha) + (string.IsNullOrEmpty(e.Autor) ? "" : " · " + e.Autor) + "\nClic para leerla";

            var dp = new DockPanel();
            var punto = new Border { Width = 9, Height = 9, CornerRadius = new CornerRadius(5), Margin = new Thickness(0, 0, 8, 0), Background = NotaUi.Pincel(TiposNota.Color(tipo)), VerticalAlignment = VerticalAlignment.Center };
            DockPanel.SetDock(punto, Dock.Left);
            dp.Children.Add(punto);
            var fecha = NotaUi.Texto(e.Fecha.ToString("d MMM", CultureInfo.CurrentCulture), 11, "Texto2");
            fecha.Margin = new Thickness(8, 0, 0, 0); fecha.TextWrapping = TextWrapping.NoWrap;
            DockPanel.SetDock(fecha, Dock.Right);
            dp.Children.Add(fecha);
            var sp = new StackPanel();
            var t = NotaUi.Texto((string.IsNullOrEmpty(celda) ? "" : celda + " · ") + e.Titulo, 12.5, "Texto", FontWeights.SemiBold);
            t.TextWrapping = TextWrapping.NoWrap; t.TextTrimming = TextTrimming.CharacterEllipsis;
            sp.Children.Add(t);
            var etiquetas = DefPropiedad.Partir(e.Propiedad("Etiquetas"));
            var prio = e.Propiedad("Prioridad");
            if (etiquetas.Count > 0 || prio.Length > 0)
            {
                var wp = new WrapPanel { Margin = new Thickness(0, 2, 0, 0) };
                if (prio.Length > 0) wp.Children.Add(NotaUi.Chip("Prioridad " + prio.ToLowerInvariant(), prio.StartsWith("Alta", StringComparison.OrdinalIgnoreCase) ? "#FFD2CC" : "#EDEDED", 10.5));
                foreach (var x in etiquetas.Take(4)) wp.Children.Add(NotaUi.Chip(x, NotaUi.ColorEtiqueta(x), 10.5));
                sp.Children.Add(wp);
            }
            dp.Children.Add(sp);
            b.Child = dp;
            // un botón sin aspecto propio: se abre con clic, Enter o Espacio y los lectores de pantalla la ven como botón
            var plantilla = new ControlTemplate(typeof(Button)) { VisualTree = new FrameworkElementFactory(typeof(ContentPresenter)) };
            var btn = new Button { Content = b, Template = plantilla, HorizontalContentAlignment = HorizontalAlignment.Stretch, Cursor = Cursors.Hand, ToolTip = b.ToolTip };
            b.ToolTip = null;
            System.Windows.Automation.AutomationProperties.SetName(btn, "Nota: " + e.Titulo);
            btn.GotKeyboardFocus += (s, x) => b.SetResourceReference(Border.BorderBrushProperty, "Acento");
            btn.LostKeyboardFocus += (s, x) => b.SetResourceReference(Border.BorderBrushProperty, "Borde");
            btn.Click += (s, x) => abrir?.Invoke();
            return btn;
        }
    }
}
