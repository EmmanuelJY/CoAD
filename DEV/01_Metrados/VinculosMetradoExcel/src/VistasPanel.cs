// Pestañas "Notas" e "Índice" del panel lateral.
//  · Notas: historial de entradas de la celda (o de la partida / de toda la hoja). Cada entrada se despliega hacia abajo,
//    admite markdown, tiene tipo y se puede marcar como resuelta. La lista se virtualiza: solo se dibuja lo que se ve.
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
using System.Windows.Input;
using System.Windows.Media;
using VinculosMetrado;

namespace VinculosMetradoExcel
{
    // ====================================================================== notas

    public sealed class BorradorNota
    {
        public string Titulo = "", Tipo = TiposNota.Revision, Texto = "";
        public bool Resuelta;
    }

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
        const bool cargando = false;

        readonly TextBlock tTitulo = new TextBlock { FontSize = 15, FontWeight = FontWeights.SemiBold };
        readonly TextBlock tCuenta = new TextBlock { FontSize = 11.5, Margin = new Thickness(8, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
        readonly ComboBox cbAmbito = new ComboBox { Width = 112 };
        readonly ComboBox cbTipo = new ComboBox { Width = 120, Margin = new Thickness(4, 0, 0, 0) };
        readonly CheckBox ckPend = new CheckBox { Content = "Pendientes", Margin = new Thickness(8, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center, ToolTip = "Solo los pendientes sin resolver" };
        readonly TextBox edBuscar = new TextBox { ToolTip = "Buscar en título, texto, autor o celda" };
        readonly Border composer = new Border { CornerRadius = new CornerRadius(8), BorderThickness = new Thickness(1), Padding = new Thickness(8), Margin = new Thickness(0, 6, 0, 4), Visibility = Visibility.Collapsed };
        readonly TextBlock tComposer = new TextBlock { FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 4) };
        readonly TextBox edNTitulo = new TextBox { ToolTip = "Título corto (opcional: si lo dejas vacío se usa la primera línea)" };
        readonly ComboBox cbNTipo = new ComboBox { Width = 130, Margin = new Thickness(0, 4, 0, 0), HorizontalAlignment = HorizontalAlignment.Left };
        readonly TextBox edNTexto = new TextBox { AcceptsReturn = true, TextWrapping = TextWrapping.Wrap, MinHeight = 90, MaxHeight = 240, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Margin = new Thickness(0, 4, 0, 0) };
        readonly ListBox lista = new ListBox { HorizontalContentAlignment = HorizontalAlignment.Stretch, Margin = new Thickness(0, 4, 0, 0) };
        readonly TextBlock vacio = new TextBlock { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(6, 14, 6, 0) };

        public bool VariasCeldas => cbAmbito.SelectedIndex > 0;

        public VistaNotas()
        {
            var raiz = new DockPanel { Margin = new Thickness(10, 4, 10, 8) };

            var cab = new StackPanel();
            var l1 = new DockPanel();
            var bNueva = Btn("+ Nueva nota", "Agrega una entrada al historial de la celda (una por revisión o actualización del metrado)", NuevaNota, true);
            DockPanel.SetDock(bNueva, Dock.Right);
            l1.Children.Add(bNueva);
            var t = new StackPanel { Orientation = Orientation.Horizontal };
            t.Children.Add(tTitulo); t.Children.Add(tCuenta);
            l1.Children.Add(t);
            cab.Children.Add(l1);
            tCuenta.SetResourceReference(TextBlock.ForegroundProperty, "Texto2");

            var l2 = new WrapPanel { Margin = new Thickness(0, 6, 0, 0) };
            foreach (var s in new[] { "Esta celda", "Esta partida", "Toda la hoja" }) cbAmbito.Items.Add(s);
            cbAmbito.SelectedIndex = 0;
            cbTipo.Items.Add("Todos");
            foreach (var s in TiposNota.Todos) cbTipo.Items.Add(s);
            cbTipo.SelectedIndex = 0;
            l2.Children.Add(cbAmbito); l2.Children.Add(cbTipo); l2.Children.Add(ckPend);
            cab.Children.Add(l2);
            var gb = ConHint(edBuscar, "Buscar en las notas…");
            gb.Margin = new Thickness(0, 6, 0, 0);
            cab.Children.Add(gb);

            // redactor de la nota nueva
            var sc = new StackPanel();
            sc.Children.Add(tComposer);
            sc.Children.Add(ConHint(edNTitulo, "Título (opcional)"));
            foreach (var s in TiposNota.Todos) cbNTipo.Items.Add(s);
            cbNTipo.SelectedItem = TiposNota.Revision;
            sc.Children.Add(cbNTipo);
            sc.Children.Add(edNTexto);
            sc.Children.Add(Ayuda());
            var bc = new WrapPanel { Margin = new Thickness(0, 6, 0, 0) };
            bc.Children.Add(Btn("Guardar", "Ctrl+Enter", GuardarNueva, true));
            bc.Children.Add(Btn("Cancelar", null, () => { composer.Visibility = Visibility.Collapsed; }));
            sc.Children.Add(bc);
            composer.Child = sc;
            composer.SetResourceReference(Border.BackgroundProperty, "AcentoSuave");
            composer.SetResourceReference(Border.BorderBrushProperty, "Borde");
            edNTexto.PreviewKeyDown += (a, b) =>
            {
                if (b.Key == Key.Enter && (Keyboard.Modifiers & ModifierKeys.Control) != 0) { b.Handled = true; GuardarNueva(); }
                else if (b.Key == Key.Escape) { b.Handled = true; composer.Visibility = Visibility.Collapsed; }
            };
            cab.Children.Add(composer);
            DockPanel.SetDock(cab, Dock.Top);
            raiz.Children.Add(cab);

            // lista virtualizada
            ScrollViewer.SetHorizontalScrollBarVisibility(lista, ScrollBarVisibility.Disabled);
            VirtualizingPanel.SetIsVirtualizing(lista, true);
            VirtualizingPanel.SetScrollUnit(lista, ScrollUnit.Pixel);
            lista.ItemTemplate = new DataTemplate { VisualTree = new FrameworkElementFactory(typeof(TarjetaNota)) };
            var cont = new Grid();
            cont.Children.Add(lista);
            vacio.SetResourceReference(TextBlock.ForegroundProperty, "Texto2");
            vacio.VerticalAlignment = VerticalAlignment.Top;
            cont.Children.Add(vacio);
            raiz.Children.Add(cont);
            Content = raiz;

            cbAmbito.SelectionChanged += (a, b) => { if (!cargando) { Marcar(); } };
            cbTipo.SelectionChanged += (a, b) => { if (!cargando) Marcar(); };
            ckPend.Click += (a, b) => Marcar();
            edBuscar.TextChanged += (a, b) => { if (!cargando) Marcar(); };
            IsVisibleChanged += (a, b) => { if (IsVisible && sucio) Recargar(); };
        }

        public static FrameworkElement ConHint(TextBox t, string hint)
        {
            var g = new Grid();
            g.Children.Add(t);
            var h = new TextBlock { Text = hint, IsHitTestVisible = false, Margin = new Thickness(8, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center, FontSize = 12 };
            h.SetResourceReference(TextBlock.ForegroundProperty, "Apagado");
            g.Children.Add(h);
            t.TextChanged += (a, b) => h.Visibility = t.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
            return g;
        }

        public static TextBlock Ayuda()
        {
            var t = new TextBlock { Text = "Markdown: **negrita** · *cursiva* · `código` · - lista · - [ ] casilla · > cita · # título · | tabla |", TextWrapping = TextWrapping.Wrap, FontSize = 11, Margin = new Thickness(0, 4, 0, 0) };
            t.SetResourceReference(TextBlock.ForegroundProperty, "Texto2");
            return t;
        }

        public static Button Btn(string texto, string tip, Action accion, bool primario = false)
        {
            var b = new Button { Content = texto, ToolTip = tip, Padding = new Thickness(8, 2, 8, 2), Margin = new Thickness(0, 0, 4, 0) };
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
                // la entrada más reciente de la celda queda abierta; las demás cerradas
                var n = lv?.Nota(clave);
                if (n != null && n.Entradas.Count > 0)
                {
                    var llave = clave + "|" + n.Entradas[n.Entradas.Count - 1].Id;
                    Abiertas.Add(llave);
                }
                tComposer.Text = "Nueva nota en " + etiqueta;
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
            tComposer.Text = "Nueva nota en " + etiqueta;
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
                bool soloPend = ckPend.IsChecked == true;
                foreach (var (k, n) in fuentes)
                {
                    var et = k.Substring(k.LastIndexOf('!') + 1);
                    foreach (var e in n.Entradas)
                    {
                        if (tipo != null && e.Tipo != tipo) continue;
                        if (soloPend && !e.PendienteAbierta) continue;
                        if (q.Length > 0 && !(Tiene(e.Titulo, q) || Tiene(e.Texto, q) || Tiene(e.Autor, q) || Tiene(et, q))) continue;
                        items.Add(new FilaNota { Dueno = this, Clave = k, Etiqueta = et, E = e });
                    }
                }
            }
            items.Sort((a, b) => b.E.Fecha.CompareTo(a.E.Fecha));
            lista.ItemsSource = items;
            tCuenta.Text = items.Count == 0 ? "" : items.Count + (items.Count == 1 ? " entrada" : " entradas");
            if (items.Count == 0)
            {
                vacio.Visibility = Visibility.Visible;
                vacio.Text = lv == null ? "Abre un libro y elige una celda."
                    : cbAmbito.SelectedIndex == 0 && string.IsNullOrEmpty(edBuscar.Text) && cbTipo.SelectedIndex == 0 && ckPend.IsChecked != true
                        ? "Esta celda aún no tiene notas. Pulsa «+ Nueva nota» para guardar una por cada revisión o actualización del metrado."
                        : "No hay notas que cumplan el filtro.";
            }
            else vacio.Visibility = Visibility.Collapsed;
        }

        static bool Tiene(string s, string q) => s != null && s.IndexOf(q, StringComparison.CurrentCultureIgnoreCase) >= 0;

        // ---------------------------------------------------------- acciones

        public void NuevaNota()
        {
            composer.Visibility = Visibility.Visible;
            tComposer.Text = "Nueva nota en " + etiqueta;
            edNTexto.Focus();
        }

        void GuardarNueva()
        {
            if (lv == null || string.IsNullOrEmpty(clave)) return;
            var texto = edNTexto.Text;
            if (string.IsNullOrWhiteSpace(texto)) { Estado("Escribe el texto de la nota."); return; }
            var titulo = edNTitulo.Text; var tipo = cbNTipo.SelectedItem as string; var k = clave; var v = valor; var libro = lv;
            EntradaNota nueva = null;
            Ejecutar(() => nueva = libro.AgregarNota(k, titulo, tipo, texto, null, v), "Nota agregada en " + etiqueta + ".", () =>
            {
                if (nueva != null) Abiertas.Add(k + "|" + nueva.Id);
                edNTitulo.Text = ""; edNTexto.Text = ""; composer.Visibility = Visibility.Collapsed;
            });
        }

        public void Editar(FilaNota f)
        {
            Borradores[f.Llave] = new BorradorNota { Titulo = f.E.Titulo, Tipo = f.E.Tipo, Texto = f.E.Texto, Resuelta = f.E.Resuelta };
        }

        public void GuardarEdicion(FilaNota f, BorradorNota b)
        {
            if (string.IsNullOrWhiteSpace(b.Texto)) { Estado("La nota no puede quedar vacía. Para quitarla usa Borrar."); return; }
            var libro = lv; var k = f.Clave; var id = f.E.Id; var llave = f.Llave;
            var t = b.Titulo; var tipo = b.Tipo; var texto = b.Texto; var res = b.Resuelta;
            Ejecutar(() => { if (!libro.CambiarEntrada(k, id, t, tipo, texto, res)) throw new InvalidOperationException("La nota ya no existe."); },
                     "Nota guardada.", () => Borradores.Remove(llave));
        }

        public void Resolver(FilaNota f)
        {
            var libro = lv; var k = f.Clave; var e = f.E; bool nueva = !e.Resuelta;
            Ejecutar(() => libro.CambiarEntrada(k, e.Id, e.Titulo, e.Tipo, e.Texto, nueva), nueva ? "Pendiente marcado como resuelto." : "Pendiente reabierto.");
        }

        public void Borrar(FilaNota f)
        {
            if (MessageBox.Show("¿Borrar la nota «" + f.E.Titulo + "»? No se puede deshacer.", "VMT", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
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
            })));
        }

        /// <summary>Redibuja una tarjeta (la lista no cambia de elementos, solo se despliega o entra en edición).</summary>
        public void Refrescar() { lista.Items.Refresh(); }
    }

    /// <summary>Una entrada de la lista: cabecera con tipo, título, fecha y autor; al desplegarla muestra el texto con
    /// formato markdown y las acciones. En edición muestra los campos (el borrador sobrevive aunque cambies de celda).</summary>
    sealed class TarjetaNota : Border
    {
        FilaNota f;

        public TarjetaNota()
        {
            Margin = new Thickness(0, 0, 0, 5);
            CornerRadius = new CornerRadius(8);
            BorderThickness = new Thickness(1);
            Padding = new Thickness(8, 6, 8, 7);
            SetResourceReference(BackgroundProperty, "Superficie");
            SetResourceReference(BorderBrushProperty, "Borde");
            DataContextChanged += (a, b) => { f = DataContext as FilaNota; Construir(); };
        }

        static (string fondo, string marca) Estilo(EntradaNota e)
        {
            switch (e.Tipo)
            {
                case TiposNota.Revision: return ("#A9CCF4", "");
                case TiposNota.Supuesto: return ("#D9C8F0", "");
                case TiposNota.Pendiente: return (e.Resuelta ? "#B6E3B0" : "#FFD79A", e.Resuelta ? "✓ " : "⚑ ");
                case TiposNota.Referencia: return ("#A8E0D8", "");
                case TiposNota.Medicion: return ("#B6E3B0", "");
                default: return ("#D5DAE0", "");
            }
        }

        void Construir()
        {
            Child = null;
            if (f == null) return;
            var e = f.E;
            var raiz = new StackPanel();

            var cab = new DockPanel { Background = Brushes.Transparent, Cursor = Cursors.Hand, ToolTip = "Clic: desplegar o plegar" };
            var chev = new TextBlock { Text = f.Abierta ? "▾" : "▸", Width = 14, FontSize = 12, VerticalAlignment = VerticalAlignment.Center };
            chev.SetResourceReference(TextBlock.ForegroundProperty, "Texto2");
            DockPanel.SetDock(chev, Dock.Left);
            cab.Children.Add(chev);
            var (fondo, marca) = Estilo(e);
            var chip = new Border
            {
                CornerRadius = new CornerRadius(8), Padding = new Thickness(7, 1, 7, 1), Margin = new Thickness(0, 0, 6, 0), VerticalAlignment = VerticalAlignment.Center,
                Background = (Brush)new BrushConverter().ConvertFromString(fondo),
                Child = new TextBlock { Text = marca + e.Tipo, FontSize = 11, FontWeight = FontWeights.SemiBold, Foreground = Brushes.Black },
            };
            DockPanel.SetDock(chip, Dock.Left);
            cab.Children.Add(chip);
            var titulo = new TextBlock { Text = e.Titulo, FontWeight = FontWeights.SemiBold, TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center };
            titulo.SetResourceReference(TextBlock.ForegroundProperty, "Texto");
            cab.Children.Add(titulo);
            cab.MouseLeftButtonUp += (a, b) => { f.Abierta = !f.Abierta; Construir(); };
            raiz.Children.Add(cab);

            var meta = e.Fecha.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture) + (string.IsNullOrEmpty(e.Autor) ? "" : " · " + e.Autor)
                       + (f.Dueno.VariasCeldas ? " · celda " + f.Etiqueta : "")
                       + (e.Valor.HasValue ? " · valor " + e.Valor.Value.ToString("0.###", CultureInfo.CurrentCulture) : "");
            var tm = new TextBlock { Text = meta, FontSize = 11, Margin = new Thickness(14, 1, 0, 0), TextTrimming = TextTrimming.CharacterEllipsis };
            tm.SetResourceReference(TextBlock.ForegroundProperty, "Texto2");
            raiz.Children.Add(tm);

            if (f.Abierta)
            {
                var cuerpo = new StackPanel { Margin = new Thickness(14, 6, 0, 0) };
                if (f.Editando) Editor(cuerpo);
                else
                {
                    cuerpo.Children.Add(Markdown.Render(e.Texto));
                    var acc = new WrapPanel { Margin = new Thickness(0, 4, 0, 0) };
                    acc.Children.Add(VistaNotas.Btn("✎ Editar", null, () => { f.Dueno.Editar(f); Construir(); }));
                    if (e.Tipo == TiposNota.Pendiente) acc.Children.Add(VistaNotas.Btn(e.Resuelta ? "↺ Reabrir" : "✓ Resuelta", "Marca el pendiente como resuelto", () => f.Dueno.Resolver(f)));
                    if (f.Dueno.VariasCeldas) acc.Children.Add(VistaNotas.Btn("Ir a la celda", "Selecciona la celda de esta nota en la hoja", () => f.Dueno.IrALaCelda(f)));
                    acc.Children.Add(VistaNotas.Btn("Borrar", null, () => f.Dueno.Borrar(f)));
                    cuerpo.Children.Add(acc);
                }
                raiz.Children.Add(cuerpo);
            }
            Child = raiz;
        }

        void Editor(StackPanel cuerpo)
        {
            var b = f.Dueno.Borradores[f.Llave];
            var edT = new TextBox { Text = b.Titulo, ToolTip = "Título corto" };
            var cbT = new ComboBox { Width = 130, Margin = new Thickness(0, 4, 0, 0), HorizontalAlignment = HorizontalAlignment.Left };
            foreach (var s in TiposNota.Todos) cbT.Items.Add(s);
            cbT.SelectedItem = b.Tipo;
            var ck = new CheckBox { Content = "Resuelta", IsChecked = b.Resuelta, Margin = new Thickness(0, 4, 0, 0), Visibility = b.Tipo == TiposNota.Pendiente ? Visibility.Visible : Visibility.Collapsed };
            var edX = new TextBox { Text = b.Texto, AcceptsReturn = true, TextWrapping = TextWrapping.Wrap, MinHeight = 100, MaxHeight = 280, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Margin = new Thickness(0, 4, 0, 0) };
            edT.TextChanged += (x, y) => b.Titulo = edT.Text;
            cbT.SelectionChanged += (x, y) => { b.Tipo = cbT.SelectedItem as string ?? b.Tipo; ck.Visibility = b.Tipo == TiposNota.Pendiente ? Visibility.Visible : Visibility.Collapsed; };
            ck.Click += (x, y) => b.Resuelta = ck.IsChecked == true;
            edX.TextChanged += (x, y) => b.Texto = edX.Text;
            Action guardar = () => f.Dueno.GuardarEdicion(f, b);
            Action cancelar = () => { f.Dueno.Borradores.Remove(f.Llave); Construir(); };
            edX.PreviewKeyDown += (x, y) =>
            {
                if (y.Key == Key.Enter && (Keyboard.Modifiers & ModifierKeys.Control) != 0) { y.Handled = true; guardar(); }
                else if (y.Key == Key.Escape) { y.Handled = true; cancelar(); }
            };
            cuerpo.Children.Add(edT);
            cuerpo.Children.Add(cbT);
            cuerpo.Children.Add(ck);
            cuerpo.Children.Add(edX);
            cuerpo.Children.Add(VistaNotas.Ayuda());
            var bt = new WrapPanel { Margin = new Thickness(0, 6, 0, 0) };
            bt.Children.Add(VistaNotas.Btn("Guardar", "Ctrl+Enter", guardar, true));
            bt.Children.Add(VistaNotas.Btn("Cancelar", "Esc", cancelar));
            cuerpo.Children.Add(bt);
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
        public double Pct => Datos == 0 ? 0 : (double)Confirmadas / Datos;
        public string Vinculos => Confirmadas + "/" + Datos;
        public string PctTxt => Datos == 0 ? "" : Pct.ToString("P0", CultureInfo.CurrentCulture);
        public string DifTxt => Difieren == 0 ? "" : Difieren.ToString(CultureInfo.InvariantCulture);
        public string NotasTxt => Notas == 0 ? "" : Notas + (Pendientes > 0 ? " ⚑" + Pendientes : "");
        public bool Alerta => Difieren > 0 || Pendientes > 0;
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
        readonly ProgressBar barra = new ProgressBar { Height = 6, Margin = new Thickness(0, 6, 0, 2), Maximum = 1 };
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
            gv.Columns.Add(Col("Avance", "Avance", "Avance", 74));
            gv.Columns.Add(Col("Vínculos", "Vinculos", "Pct", 60));
            gv.Columns.Add(Col("Dif.", "DifTxt", "Difieren", 36));
            gv.Columns.Add(Col("Notas", "NotasTxt", "Notas", 54));
            gv.Columns.Add(Col("Nombre", "Nombre", "Nombre", 240));
            gv.Columns.Add(Col("Und", "Unidad", "Unidad", 40));
            lvIndice.View = gv;
            lvIndice.AddHandler(System.Windows.Controls.Primitives.ButtonBase.ClickEvent, new RoutedEventHandler(AlEncabezado));
            lvIndice.ToolTip = "Doble clic o Enter: ir a la partida en la hoja · clic en un encabezado: ordenar · clic derecho: avance";
            lvIndice.SelectionMode = SelectionMode.Extended;
            lvIndice.MouseDoubleClick += (a, b) => Ir();
            lvIndice.KeyDown += (a, b) => { if (b.Key == Key.Enter) Ir(); };
            var est = new Style(typeof(ListViewItem), (Style)Vmx.Recursos[typeof(ListViewItem)]);
            var tr = new DataTrigger { Binding = new Binding("Alerta"), Value = true };
            tr.Setters.Add(new Setter(ForegroundProperty, new SolidColorBrush(Color.FromRgb(0xD9, 0x7A, 0x06))));
            est.Triggers.Add(tr);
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

        public void Refrescar()
        {
            if (!sucio) return;
            sucio = false;
            if (lv == null || !lv.Analizado)
            {
                filas = new List<FilaIndice>();
                lvIndice.ItemsSource = null; vista = null;
                tResumen.Text = ""; barra.Value = 0; tFiltro.Text = "";
                vacio.Visibility = Visibility.Visible;
                vacio.Text = "Analiza la hoja (pestaña Metrados → Analizar hoja) para ver el índice de partidas.";
                return;
            }
            var res = lv.ResumenPartidas();
            var nts = lv.NotasPorPartida();
            var nuevo = new List<FilaIndice>(lv.Partidas.Count);
            foreach (var p in lv.Partidas)
            {
                res.TryGetValue(p, out var r);
                nts.TryGetValue(p, out var n);
                lv.Internos.Avance.TryGetValue(LibroVmt.ClaveAvance(p, lv.Hoja), out var av);
                nuevo.Add(new FilaIndice
                {
                    P = p, Codigo = p.Codigo, Nombre = p.Nombre, Unidad = p.Unidad, Avance = av?.Estado ?? EstadosAvance.Pendiente, Fila = p.FilaIni,
                    Datos = r.datos, ConRegla = r.conRegla, Confirmadas = r.confirmadas, Coinciden = r.ok, Difieren = r.difieren, Notas = n.entradas, Pendientes = n.pendientes,
                });
            }
            filas = nuevo;
            int datos = filas.Sum(x => x.Datos), conf = filas.Sum(x => x.Confirmadas), dif = filas.Sum(x => x.Difieren), pend = filas.Sum(x => x.Pendientes);
            int completas = filas.Count(x => x.Avance == EstadosAvance.Completa || x.Avance == EstadosAvance.Revisada);
            tResumen.Text = filas.Count + " partidas · " + completas + " completas o revisadas · " + datos + " datos · " + conf + " con regla confirmada"
                            + (dif > 0 ? " · " + dif + " difieren del dibujo" : "") + (pend > 0 ? " · " + pend + " pendientes de nota" : "");
            barra.Value = datos == 0 ? 0 : (double)conf / datos;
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
