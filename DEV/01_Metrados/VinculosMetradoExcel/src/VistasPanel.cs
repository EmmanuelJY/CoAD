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
using System.Windows.Documents;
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
        readonly EditorMarkdown edNMarkdown = new EditorMarkdown { MinAlto = 100, MaxAlto = 240 };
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

            // redactor de la nota nueva (con barra de formato Markdown, plantillas y vista previa en vivo)
            var sc = new StackPanel();
            sc.Children.Add(tComposer);
            sc.Children.Add(ConHint(edNTitulo, "Título (opcional)"));
            foreach (var s in TiposNota.Todos) cbNTipo.Items.Add(s);
            cbNTipo.SelectedItem = TiposNota.Revision;
            sc.Children.Add(cbNTipo);
            edNMarkdown.Margin = new Thickness(0, 4, 0, 0);
            edNMarkdown.AlGuardar = GuardarNueva;
            edNMarkdown.AlCancelar = () => { composer.Visibility = Visibility.Collapsed; };
            sc.Children.Add(edNMarkdown);
            var bc = new WrapPanel { Margin = new Thickness(0, 6, 0, 0) };
            bc.Children.Add(Btn("Guardar", "Ctrl+Enter", GuardarNueva, true));
            bc.Children.Add(Btn("Cancelar", "Esc", () => { composer.Visibility = Visibility.Collapsed; }));
            sc.Children.Add(bc);
            composer.Child = sc;
            composer.SetResourceReference(Border.BackgroundProperty, "AcentoSuave");
            composer.SetResourceReference(Border.BorderBrushProperty, "Borde");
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
            edNMarkdown.Enfocar();
        }

        void GuardarNueva()
        {
            if (lv == null || string.IsNullOrEmpty(clave)) return;
            var texto = edNMarkdown.Texto;
            if (string.IsNullOrWhiteSpace(texto)) { Estado("Escribe el texto de la nota."); return; }
            var titulo = edNTitulo.Text; var tipo = cbNTipo.SelectedItem as string; var k = clave; var v = valor; var libro = lv;
            EntradaNota nueva = null;
            Ejecutar(() => nueva = libro.AgregarNota(k, titulo, tipo, texto, null, v), "Nota agregada en " + etiqueta + ".", () =>
            {
                if (nueva != null) Abiertas.Add(k + "|" + nueva.Id);
                edNTitulo.Text = ""; edNMarkdown.Texto = ""; composer.Visibility = Visibility.Collapsed;
            });
        }

        public void AlternarCasilla(FilaNota f, int indiceCasilla, bool marcada)
        {
            if (lv == null || f?.E == null) return;
            var nuevoTexto = Markdown.AlternarCasilla(f.E.Texto, indiceCasilla, marcada);
            if (nuevoTexto == f.E.Texto) return;
            var libro = lv; var k = f.Clave; var e = f.E;
            Ejecutar(() => libro.CambiarEntrada(k, e.Id, e.Titulo, e.Tipo, nuevoTexto, e.Resuelta),
                     marcada ? "Casilla marcada y guardada." : "Casilla desmarcada y guardada.");
        }

        public void Ampliar(FilaNota f)
        {
            if (f?.E == null) return;
            var dlg = new Window
            {
                Title = "Nota · " + f.Etiqueta + " — " + f.E.Titulo,
                Width = 640, Height = 540, MinWidth = 420, MinHeight = 360,
                WindowStartupLocation = WindowStartupLocation.CenterScreen,
            };
            dlg.Resources.MergedDictionaries.Add(Vmx.Recursos);
            dlg.SetResourceReference(Window.BackgroundProperty, "Fondo");
            dlg.SetResourceReference(Window.ForegroundProperty, "Texto");
            var dp = new DockPanel { Margin = new Thickness(12) };
            var ed = new EditorMarkdown { Texto = f.E.Texto, MinAlto = 260, MaxAlto = 1000 };
            var edT = new TextBox { Text = f.E.Titulo, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 6) };
            var cbT = new ComboBox { Width = 140, Margin = new Thickness(0, 0, 8, 6) };
            foreach (var s in TiposNota.Todos) cbT.Items.Add(s);
            cbT.SelectedItem = f.E.Tipo;
            var top = new StackPanel();
            top.Children.Add(edT);
            var ft = new StackPanel { Orientation = Orientation.Horizontal };
            ft.Children.Add(cbT);
            var ckR = new CheckBox { Content = "Resuelta", IsChecked = f.E.Resuelta, VerticalAlignment = VerticalAlignment.Center, Visibility = f.E.Tipo == TiposNota.Pendiente ? Visibility.Visible : Visibility.Collapsed };
            cbT.SelectionChanged += (s, ev) => ckR.Visibility = (cbT.SelectedItem as string) == TiposNota.Pendiente ? Visibility.Visible : Visibility.Collapsed;
            ft.Children.Add(ckR);
            top.Children.Add(ft);
            DockPanel.SetDock(top, Dock.Top);
            dp.Children.Add(top);

            var pie = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 8, 0, 0) };
            Action guardar = () =>
            {
                var bor = new BorradorNota { Titulo = edT.Text, Tipo = cbT.SelectedItem as string ?? f.E.Tipo, Texto = ed.Texto, Resuelta = ckR.IsChecked == true };
                GuardarEdicion(f, bor);
                dlg.Close();
            };
            ed.AlGuardar = guardar;
            ed.AlCancelar = () => dlg.Close();
            pie.Children.Add(Btn("Guardar (Ctrl+Enter)", "Ctrl+Enter", guardar, true));
            pie.Children.Add(Btn("Cerrar", "Esc", () => dlg.Close()));
            DockPanel.SetDock(pie, Dock.Bottom);
            dp.Children.Add(pie);
            dp.Children.Add(ed);
            dlg.Content = dp;
            dlg.Show();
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
            Ejecutar(() => libro.CambiarEntrada(k, e.Id, e.Titulo, e.Tipo, e.Texto, nueva), nueva ? "Nota marcada como resuelta." : "Nota reabierta.");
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

        internal static (string fondo, string marca) Estilo(EntradaNota e)
        {
            if (e.Resuelta) return ("#B6E3B0", "✓ ");
            switch (e.Tipo)
            {
                case TiposNota.Revision: return ("#A9CCF4", "");
                case TiposNota.Supuesto: return ("#D9C8F0", "");
                case TiposNota.Pendiente: return ("#FFD79A", "⚑ ");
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
                    var visorWrap = new Border
                    {
                        Background = Brushes.Transparent, Padding = new Thickness(2, 2, 2, 2),
                        ToolTip = "Doble clic para editar rápido · Clic en las casillas para marcar/desmarcar",
                        Child = Markdown.Render(e.Texto, 12.5, (idx, on) => f.Dueno.AlternarCasilla(f, idx, on)),
                    };
                    visorWrap.MouseLeftButtonDown += (s, ev) =>
                    {
                        if (ev.ClickCount == 2 && !(ev.OriginalSource is CheckBox))
                        {
                            ev.Handled = true;
                            f.Dueno.Editar(f);
                            Construir();
                        }
                    };
                    cuerpo.Children.Add(visorWrap);
                    var acc = new WrapPanel { Margin = new Thickness(0, 4, 0, 0) };
                    acc.Children.Add(VistaNotas.Btn("✎ Editar", "Edita la nota (también doble clic sobre el texto)", () => { f.Dueno.Editar(f); Construir(); }));
                    acc.Children.Add(VistaNotas.Btn("⤢ Ampliar", "Abre editor amplio con vista previa dividida", () => f.Dueno.Ampliar(f)));
                    acc.Children.Add(VistaNotas.Btn("Copiar", "Copia el texto Markdown al portapapeles", () => { try { Clipboard.SetText(e.Texto ?? ""); f.Dueno.Estado("Nota copiada al portapapeles."); } catch { } }));
                    if (e.Tipo == TiposNota.Pendiente || e.Resuelta) acc.Children.Add(VistaNotas.Btn(e.Resuelta ? "↺ Reabrir" : "✓ Resuelta", e.Resuelta ? "Vuelve a dejar la nota abierta" : "Marca el pendiente como resuelto", () => f.Dueno.Resolver(f)));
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
            Action guardar = () => f.Dueno.GuardarEdicion(f, b);
            Action cancelar = () => { f.Dueno.Borradores.Remove(f.Llave); Construir(); };
            var edMd = new EditorMarkdown { Texto = b.Texto, MinAlto = 105, MaxAlto = 280, Margin = new Thickness(0, 4, 0, 0), AlGuardar = guardar, AlCancelar = cancelar };
            edT.TextChanged += (x, y) => b.Titulo = edT.Text;
            cbT.SelectionChanged += (x, y) => { b.Tipo = cbT.SelectedItem as string ?? b.Tipo; ck.Visibility = b.Tipo == TiposNota.Pendiente ? Visibility.Visible : Visibility.Collapsed; };
            ck.Click += (x, y) => b.Resuelta = ck.IsChecked == true;
            edMd.AlCambiar = txt => b.Texto = txt;
            cuerpo.Children.Add(edT);
            cuerpo.Children.Add(cbT);
            cuerpo.Children.Add(ck);
            cuerpo.Children.Add(edMd);
            var bt = new WrapPanel { Margin = new Thickness(0, 6, 0, 0) };
            bt.Children.Add(VistaNotas.Btn("Guardar", "Ctrl+Enter", guardar, true));
            bt.Children.Add(VistaNotas.Btn("Cancelar", "Esc", cancelar));
            cuerpo.Children.Add(bt);
        }
    }

    /// <summary>Editor visual directo de Markdown básico (RichTextBox ⇄ Markdown): ves el estilo (títulos, negrita,
    /// cursiva, tachado, código, listas, casillas clicables y citas) en el mismo cuadro mientras escribes, con atajos
    /// instantáneos (# , - , 1. , - [ ] , > , **texto**, *texto*, `código`) y botón discreto MD para texto crudo.</summary>
    sealed class EditorMarkdown : UserControl
    {
        public Action AlGuardar = () => { };
        public Action AlCancelar = () => { };
        public Action<string> AlCambiar = s => { };
        public double MinAlto { get => rtb.MinHeight; set { rtb.MinHeight = value; tbRaw.MinHeight = value; } }
        public double MaxAlto { get => rtb.MaxHeight; set { rtb.MaxHeight = value; tbRaw.MaxHeight = value; } }

        readonly RichTextBox rtb = new RichTextBox
        {
            AcceptsReturn = true, AcceptsTab = true,
            MinHeight = 110, MaxHeight = 280,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            Padding = new Thickness(2),
            BorderThickness = new Thickness(1),
        };
        readonly TextBox tbRaw = new TextBox
        {
            AcceptsReturn = true, AcceptsTab = true, TextWrapping = TextWrapping.Wrap,
            FontFamily = new FontFamily("Cascadia Mono, Consolas"), FontSize = 12,
            MinHeight = 110, MaxHeight = 280, VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            Padding = new Thickness(6), Visibility = Visibility.Collapsed,
        };
        readonly Button bRaw;
        bool cargando, modoRaw;
        string ultimoMd = "";

        public string Texto
        {
            get => modoRaw ? tbRaw.Text : Markdown.DesdeFlujo(rtb.Document);
            set
            {
                ultimoMd = value ?? "";
                cargando = true;
                try
                {
                    if (modoRaw) tbRaw.Text = ultimoMd;
                    else rtb.Document = Markdown.AFlujo(ultimoMd, 12.5, NotificarCambio);
                }
                finally { cargando = false; }
            }
        }

        public void Enfocar()
        {
            if (modoRaw) { tbRaw.Focus(); tbRaw.CaretIndex = tbRaw.Text.Length; }
            else { rtb.Focus(); rtb.CaretPosition = rtb.Document.ContentEnd; }
        }

        public EditorMarkdown()
        {
            rtb.SetResourceReference(BackgroundProperty, "Superficie");
            rtb.SetResourceReference(ForegroundProperty, "Texto");
            rtb.SetResourceReference(BorderBrushProperty, "Borde");
            rtb.SetResourceReference(RichTextBox.CaretBrushProperty, "Texto");
            rtb.Document = Markdown.AFlujo("", 12.5, NotificarCambio);

            var raiz = new StackPanel();
            var bar = new WrapPanel { Margin = new Thickness(0, 0, 0, 3) };
            Button F(string txt, string tip, Action acc, bool negrita = false)
            {
                var b = new Button { Content = txt, ToolTip = tip, Padding = new Thickness(6, 1, 6, 1), Margin = new Thickness(0, 0, 3, 2), FontSize = 11.5, Focusable = false };
                if (negrita) b.FontWeight = FontWeights.Bold;
                b.Click += (s, e) => { acc(); if (!modoRaw) rtb.Focus(); else tbRaw.Focus(); };
                return b;
            }

            bar.Children.Add(F("B", "Negrita (Ctrl+B o **texto**)", ToggleBold, true));
            bar.Children.Add(F("I", "Cursiva (Ctrl+I o *texto*)", ToggleItalic));
            bar.Children.Add(F("S", "Tachado (~~texto~~)", ToggleStrike));
            bar.Children.Add(F("`<>`", "Código / handle (Ctrl+` o `texto`)", ToggleCode));
            bar.Children.Add(F("H", "Título (# / ## / ### / Normal)", CiclarTitulo));
            bar.Children.Add(F("•", "Lista con viñetas (- + Espacio)", () => { if (!modoRaw) EditingCommands.ToggleBullets.Execute(null, rtb); else PrefijoRaw("- "); }));
            bar.Children.Add(F("1.", "Lista numerada (1. + Espacio)", () => { if (!modoRaw) EditingCommands.ToggleNumbering.Execute(null, rtb); else PrefijoRaw("1. "); }));
            bar.Children.Add(F("☑", "Casilla clicable (- [ ] + Espacio)", ToggleCasilla));
            bar.Children.Add(F(">", "Cita (> + Espacio)", ToggleCita));

            bar.Children.Add(new TextBlock { Text = " ", VerticalAlignment = VerticalAlignment.Center });
            bRaw = F("MD", "Alternar entre edición visual directa y texto Markdown crudo", AlternarRaw);
            bar.Children.Add(bRaw);

            raiz.Children.Add(bar);
            raiz.Children.Add(rtb);
            raiz.Children.Add(tbRaw);
            Content = raiz;

            rtb.TextChanged += (s, e) => NotificarCambio();
            rtb.PreviewKeyDown += AlTeclaVisual;
            rtb.PreviewTextInput += AlEscribirVisual;

            tbRaw.TextChanged += (s, e) => { if (!cargando) { ultimoMd = tbRaw.Text; AlCambiar(ultimoMd); } };
            tbRaw.PreviewKeyDown += (s, e) =>
            {
                var ctrl = (Keyboard.Modifiers & ModifierKeys.Control) != 0;
                if (ctrl && e.Key == Key.Enter) { e.Handled = true; AlGuardar(); }
                else if (e.Key == Key.Escape) { e.Handled = true; AlCancelar(); }
            };
        }

        void NotificarCambio()
        {
            if (cargando) return;
            ultimoMd = modoRaw ? tbRaw.Text : Markdown.DesdeFlujo(rtb.Document);
            AlCambiar(ultimoMd);
        }

        void AlternarRaw()
        {
            var actual = Texto;
            modoRaw = !modoRaw;
            cargando = true;
            try
            {
                if (modoRaw)
                {
                    tbRaw.Text = actual;
                    rtb.Visibility = Visibility.Collapsed;
                    tbRaw.Visibility = Visibility.Visible;
                    bRaw.FontWeight = FontWeights.Bold;
                }
                else
                {
                    rtb.Document = Markdown.AFlujo(actual, 12.5, NotificarCambio);
                    tbRaw.Visibility = Visibility.Collapsed;
                    rtb.Visibility = Visibility.Visible;
                    bRaw.FontWeight = FontWeights.Normal;
                }
            }
            finally { cargando = false; }
        }

        // ---- acciones de formato sobre selección o párrafo actual

        void ToggleBold()
        {
            if (modoRaw) { EnvolverRaw("**", "**", "texto"); return; }
            EditingCommands.ToggleBold.Execute(null, rtb);
        }

        void ToggleItalic()
        {
            if (modoRaw) { EnvolverRaw("*", "*", "texto"); return; }
            EditingCommands.ToggleItalic.Execute(null, rtb);
        }

        void ToggleStrike()
        {
            if (modoRaw) { EnvolverRaw("~~", "~~", "texto"); return; }
            var sel = rtb.Selection;
            var cur = sel.GetPropertyValue(Inline.TextDecorationsProperty) as TextDecorationCollection;
            bool tiene = cur != null && cur.Any(t => t.Location == TextDecorationLocation.Strikethrough);
            sel.ApplyPropertyValue(Inline.TextDecorationsProperty, tiene ? null : TextDecorations.Strikethrough);
        }

        void ToggleCode()
        {
            if (modoRaw) { EnvolverRaw("`", "`", "código"); return; }
            var sel = rtb.Selection;
            var ff = sel.GetPropertyValue(TextElement.FontFamilyProperty) as FontFamily;
            bool esMono = ff != null && (ff.Source.IndexOf("Consolas", StringComparison.OrdinalIgnoreCase) >= 0 || ff.Source.IndexOf("Mono", StringComparison.OrdinalIgnoreCase) >= 0);
            if (esMono)
            {
                sel.ApplyPropertyValue(TextElement.FontFamilyProperty, new FontFamily("Segoe UI Variable Text, Segoe UI"));
                sel.ApplyPropertyValue(TextElement.BackgroundProperty, DependencyProperty.UnsetValue);
            }
            else
            {
                sel.ApplyPropertyValue(TextElement.FontFamilyProperty, new FontFamily("Cascadia Mono, Consolas"));
                sel.ApplyPropertyValue(TextElement.BackgroundProperty, Tema.B("AcentoSuave"));
            }
        }

        Paragraph ParrafoActual() => rtb.CaretPosition?.Paragraph;

        void CiclarTitulo()
        {
            if (modoRaw) { PrefijoRaw("## "); return; }
            var p = ParrafoActual();
            if (p == null) return;
            var tag = p.Tag as string ?? "";
            string sig = tag == "" ? "h2" : tag == "h2" ? "h1" : tag == "h1" ? "h3" : "";
            QuitarCasillaSiTiene(p);
            Markdown.AplicarEstiloParrafo(p, sig);
            NotificarCambio();
        }

        void ToggleCita()
        {
            if (modoRaw) { PrefijoRaw("> "); return; }
            var p = ParrafoActual();
            if (p == null) return;
            var tag = p.Tag as string ?? "";
            QuitarCasillaSiTiene(p);
            Markdown.AplicarEstiloParrafo(p, tag == "quote" ? "" : "quote");
            NotificarCambio();
        }

        void ToggleCasilla()
        {
            if (modoRaw) { PrefijoRaw("- [ ] "); return; }
            var p = ParrafoActual();
            if (p == null) return;
            if (QuitarCasillaSiTiene(p))
            {
                Markdown.AplicarEstiloParrafo(p, "");
            }
            else
            {
                Markdown.AplicarEstiloParrafo(p, "todo");
                var chk = Markdown.CrearCasilla(false, NotificarCambio);
                if (p.Inlines.FirstInline != null) p.Inlines.InsertBefore(p.Inlines.FirstInline, chk);
                else p.Inlines.Add(chk);
                rtb.CaretPosition = p.ContentEnd;
            }
            NotificarCambio();
        }

        static bool QuitarCasillaSiTiene(Paragraph p)
        {
            var uic = p.Inlines.OfType<InlineUIContainer>().FirstOrDefault(x => x.Child is CheckBox);
            if (uic == null) return false;
            p.Inlines.Remove(uic);
            return true;
        }

        // ---- atajos al escribir en el editor visual directo (estilo Notion / Obsidian)

        void AlTeclaVisual(object s, KeyEventArgs e)
        {
            var ctrl = (Keyboard.Modifiers & ModifierKeys.Control) != 0;
            if (ctrl && e.Key == Key.Enter) { e.Handled = true; AlGuardar(); return; }
            if (e.Key == Key.Escape) { e.Handled = true; AlCancelar(); return; }
            if (ctrl && e.Key == Key.Oem3) { e.Handled = true; ToggleCode(); return; }

            if (e.Key == Key.Space && !ctrl)
            {
                if (IntentarAtajoBloque()) { e.Handled = true; return; }
            }
            else if (e.Key == Key.Enter && !ctrl)
            {
                var p = ParrafoActual();
                if (p != null)
                {
                    var tag = p.Tag as string ?? "";
                    if (tag == "h1" || tag == "h2" || tag == "h3" || tag == "quote")
                    {
                        // Al pulsar Enter al final de un título o cita, el siguiente párrafo vuelve a Normal
                        if (rtb.CaretPosition.GetOffsetToPosition(p.ContentEnd) <= 1)
                        {
                            e.Handled = true;
                            var nuevo = new Paragraph();
                            Markdown.AplicarEstiloParrafo(nuevo, "");
                            rtb.Document.Blocks.InsertAfter(p, nuevo);
                            rtb.CaretPosition = nuevo.ContentStart;
                            NotificarCambio();
                            return;
                        }
                    }
                    else if (tag == "todo")
                    {
                        var textoLinea = new TextRange(p.ContentStart, p.ContentEnd).Text.Trim();
                        e.Handled = true;
                        if (textoLinea.Length == 0)
                        {
                            // Enter en casilla vacía -> salir de lista de casillas
                            QuitarCasillaSiTiene(p);
                            Markdown.AplicarEstiloParrafo(p, "");
                            rtb.CaretPosition = p.ContentStart;
                        }
                        else
                        {
                            var nuevo = new Paragraph();
                            Markdown.AplicarEstiloParrafo(nuevo, "todo");
                            nuevo.Inlines.Add(Markdown.CrearCasilla(false, NotificarCambio));
                            rtb.Document.Blocks.InsertAfter(p, nuevo);
                            rtb.CaretPosition = nuevo.ContentEnd;
                        }
                        NotificarCambio();
                        return;
                    }
                }
            }
            else if (e.Key == Key.Back && !ctrl && rtb.Selection.IsEmpty)
            {
                var p = ParrafoActual();
                if (p != null)
                {
                    var tag = p.Tag as string ?? "";
                    var antes = new TextRange(p.ContentStart, rtb.CaretPosition).Text;
                    if (antes.Length == 0 && (tag == "h1" || tag == "h2" || tag == "h3" || tag == "quote" || tag == "todo"))
                    {
                        e.Handled = true;
                        QuitarCasillaSiTiene(p);
                        Markdown.AplicarEstiloParrafo(p, "");
                        NotificarCambio();
                    }
                }
            }
        }

        /// <summary>Convierte prefijos Markdown (# , ## , ### , - , * , 1. , - [ ] , [] , > ) al pulsar Espacio.</summary>
        bool IntentarAtajoBloque()
        {
            var p = ParrafoActual();
            if (p == null || !rtb.Selection.IsEmpty) return false;
            if ((p.Tag as string ?? "").Length > 0) return false;
            var rangoAntes = new TextRange(p.ContentStart, rtb.CaretPosition);
            var pref = rangoAntes.Text;
            if (pref == "#" || pref == "##" || pref == "###")
            {
                rangoAntes.Text = "";
                Markdown.AplicarEstiloParrafo(p, "h" + pref.Length);
                NotificarCambio();
                return true;
            }
            if (pref == ">")
            {
                rangoAntes.Text = "";
                Markdown.AplicarEstiloParrafo(p, "quote");
                NotificarCambio();
                return true;
            }
            if (pref == "- [ ]" || pref == "[]" || pref == "[ ]")
            {
                rangoAntes.Text = "";
                Markdown.AplicarEstiloParrafo(p, "todo");
                var chk = Markdown.CrearCasilla(false, NotificarCambio);
                if (p.Inlines.FirstInline != null) p.Inlines.InsertBefore(p.Inlines.FirstInline, chk);
                else p.Inlines.Add(chk);
                rtb.CaretPosition = p.ContentEnd;
                NotificarCambio();
                return true;
            }
            if (pref == "-" || pref == "*")
            {
                rangoAntes.Text = "";
                EditingCommands.ToggleBullets.Execute(null, rtb);
                NotificarCambio();
                return true;
            }
            if (pref == "1.")
            {
                rangoAntes.Text = "";
                EditingCommands.ToggleNumbering.Execute(null, rtb);
                NotificarCambio();
                return true;
            }
            return false;
        }

        /// <summary>Al cerrar **texto**, *texto* o `código`, aplica el estilo visual al vuelo.</summary>
        void AlEscribirVisual(object s, TextCompositionEventArgs e)
        {
            if (e.Text != "*" && e.Text != "`") return;
            var p = ParrafoActual();
            if (p == null || !rtb.Selection.IsEmpty) return;
            var caret = rtb.CaretPosition;
            var txtAntes = new TextRange(p.ContentStart, caret).Text + e.Text;

            System.Text.RegularExpressions.Match m;
            if (e.Text == "`")
            {
                m = System.Text.RegularExpressions.Regex.Match(txtAntes, @"`([^`\r\n]+)`$");
                if (m.Success)
                {
                    e.Handled = true;
                    ReemplazarInlineVisual(caret, m.Value.Length - 1, m.Groups[1].Value, "code");
                }
            }
            else if (e.Text == "*")
            {
                m = System.Text.RegularExpressions.Regex.Match(txtAntes, @"\*\*([^*\r\n]+)\*\*$");
                if (m.Success)
                {
                    e.Handled = true;
                    ReemplazarInlineVisual(caret, m.Value.Length - 1, m.Groups[1].Value, "bold");
                    return;
                }
                m = System.Text.RegularExpressions.Regex.Match(txtAntes, @"(?<!\*)\*([^*\s\r\n][^*\r\n]*)\*$");
                if (m.Success)
                {
                    e.Handled = true;
                    ReemplazarInlineVisual(caret, m.Value.Length - 1, m.Groups[1].Value, "italic");
                }
            }
        }

        void ReemplazarInlineVisual(TextPointer caret, int charsAntes, string contenido, string estilo)
        {
            var ini = RetrocederChars(caret, charsAntes);
            if (ini == null) return;
            var rng = new TextRange(ini, caret) { Text = "" };
            var run = new Run(contenido);
            if (estilo == "bold") run.FontWeight = FontWeights.Bold;
            else if (estilo == "italic") run.FontStyle = FontStyles.Italic;
            else if (estilo == "code") Markdown.AplicarEstiloCodigo(run);
            var fin = InsertarRunYRestaurar(rng.Start, run);
            if (fin != null) rtb.CaretPosition = fin;
            NotificarCambio();
        }

        static TextPointer RetrocederChars(TextPointer desde, int n)
        {
            var p = desde;
            int restantes = n;
            while (p != null && restantes > 0)
            {
                if (p.GetPointerContext(LogicalDirection.Backward) == TextPointerContext.Text)
                {
                    var runTxt = p.GetTextInRun(LogicalDirection.Backward);
                    int paso = Math.Min(restantes, runTxt.Length);
                    p = p.GetPositionAtOffset(-paso);
                    restantes -= paso;
                }
                else p = p.GetNextContextPosition(LogicalDirection.Backward);
            }
            return restantes == 0 ? p : null;
        }

        static TextPointer InsertarRunYRestaurar(TextPointer donde, Run run)
        {
            var p = donde.Paragraph;
            if (p == null) return null;
            // Insertar run formateado seguido de un espacio normal para que lo siguiente no herede el estilo
            var rNorm = new Run(" ");
            rNorm.FontWeight = FontWeights.Normal;
            rNorm.FontStyle = FontStyles.Normal;
            rNorm.FontFamily = new FontFamily("Segoe UI Variable Text, Segoe UI");
            rNorm.ClearValue(TextElement.BackgroundProperty);
            var cur = donde.Parent as Run;
            if (cur != null)
            {
                // Dividir el Run actual si es necesario
                var izq = new TextRange(cur.ContentStart, donde).Text;
                var der = new TextRange(donde, cur.ContentEnd).Text;
                cur.Text = izq;
                p.Inlines.InsertAfter(cur, run);
                p.Inlines.InsertAfter(run, rNorm);
                if (der.Length > 0) p.Inlines.InsertAfter(rNorm, new Run(der));
            }
            else
            {
                p.Inlines.Add(run);
                p.Inlines.Add(rNorm);
            }
            return rNorm.ContentEnd;
        }

        void EnvolverRaw(string izq, string der, string porDef)
        {
            int ini = tbRaw.SelectionStart, len = tbRaw.SelectionLength;
            string sel = len > 0 ? tbRaw.SelectedText : porDef;
            tbRaw.Text = tbRaw.Text.Remove(ini, len).Insert(ini, izq + sel + der);
            tbRaw.SelectionStart = ini + izq.Length;
            tbRaw.SelectionLength = sel.Length;
        }

        void PrefijoRaw(string pref)
        {
            int pos = tbRaw.SelectionStart;
            int ini = pos > 0 ? tbRaw.Text.LastIndexOf('\n', pos - 1) + 1 : 0;
            tbRaw.Text = tbRaw.Text.Insert(ini, pref);
            tbRaw.CaretIndex = pos + pref.Length;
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
            gv.Columns.Add(Col("Avance", "AvanceTxt", "OrdenAvance", 108));
            gv.Columns.Add(Col("Vínculos", "Vinculos", "Pct", 60));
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
