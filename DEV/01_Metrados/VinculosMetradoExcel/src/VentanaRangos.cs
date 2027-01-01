// Rangos de partida (MLINK 0.8.0): las partidas que MLINK detecta en una hoja, con sus filas y columnas de medida.
// Se revisa cada una y, si hace falta, se corrige (filas, encabezados, columnas de entrada u omitidas) o se define una
// partida propia desde la selección de Excel. Lo corregido se guarda en el libro como partida personalizada (PartidaManual)
// y tiene prioridad sobre la detección automática; «Volver a automática» la quita.
// Corre en el hilo de Excel (como la antigua «Definir partida»): lee la selección y reanaliza el libro directamente.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using VinculosMetrado;
using Excel = Microsoft.Office.Interop.Excel;

namespace VinculosMetradoExcel
{
    public sealed class FilaRango
    {
        public PartidaXl P;
        public PartidaManual M;            // null = detectada automáticamente
        public bool Nueva;                 // definida en esta ventana y aún sin guardar
        public string Origen => Nueva ? "Nueva" : M != null ? "Personalizada" : "Automática";
        public string Icono => Nueva ? "＋" : M != null ? "✎" : "◇";
        public string Codigo => P?.Codigo ?? M?.Codigo ?? "";
        public string Nombre => P?.Nombre ?? M?.Nombre ?? "";
        public string Filas => P != null ? P.FilaIni + "–" + P.FilaFin : M != null ? M.FilaIni + "–" + M.FilaFin : "";
        public int Celdas => P?.Datos.Count ?? 0;
    }

    public sealed class VentanaRangos : Window
    {
        readonly LibroVmt lv;
        string hoja;
        bool cargando;
        FilaRango actual;

        readonly ComboBox cbHoja = new ComboBox { MinWidth = 180 };
        readonly TextBlock tResumen = new TextBlock { FontSize = 11.5, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 4, 0, 0) };
        readonly ListView lista = new ListView();

        readonly TextBlock tCab = new TextBlock { FontSize = 15, FontWeight = FontWeights.SemiBold, TextWrapping = TextWrapping.Wrap };
        readonly TextBlock tOrigen = new TextBlock { FontSize = 11.5, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 2, 0, 10) };
        readonly TextBox edCodigo = new TextBox(), edNombre = new TextBox(), edUnidad = new TextBox { Width = 80, HorizontalAlignment = HorizontalAlignment.Left };
        readonly TextBox edIni = new TextBox { Width = 64 }, edFin = new TextBox { Width = 64 };
        readonly TextBox edEnc = new TextBox { Width = 64, ToolTip = "Vacío o 0 = la detecta MLINK" }, edUnd = new TextBox { Width = 64, ToolTip = "Vacío o 0 = la detecta MLINK" };
        readonly TextBox edElem = new TextBox { Width = 64, HorizontalAlignment = HorizontalAlignment.Left, ToolTip = "Letra de la columna con la descripción del elemento (A por defecto)" };
        readonly TextBox edEntrada = new TextBox { ToolTip = "Letras separadas por coma (F, G, H). Vacío = todas las columnas con encabezado." };
        readonly TextBox edOmitir = new TextBox { ToolTip = "Columnas calculadas o que no son medidas (I, M)." };
        readonly CheckBox ckFormulas = new CheckBox { Content = "Tomar también las celdas con fórmulas que usan referencias", Margin = new Thickness(0, 6, 0, 0) };
        readonly WrapPanel columnas = new WrapPanel { Margin = new Thickness(0, 2, 0, 0) };
        readonly TextBlock tPrevia = new TextBlock { FontSize = 11.5, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 8, 0, 0) };
        readonly Button bGuardar = new Button { Content = "Guardar rango", Padding = new Thickness(14, 5, 14, 5) };
        readonly Button bRevertir = new Button { Content = "Volver a automática", Padding = new Thickness(12, 5, 12, 5), Margin = new Thickness(0, 0, 8, 0) };
        readonly StackPanel editor = new StackPanel();
        readonly TextBlock vacio = new TextBlock { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(4, 30, 4, 0), TextAlignment = TextAlignment.Center };
        readonly DispatcherTimer espera = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(350) };

        public static void Abrir()
        {
            var lv = Vmx.Actual;
            if (lv == null) { MessageBox.Show("Abre primero el libro de metrados.", "MLINK", MessageBoxButton.OK, MessageBoxImage.Information); return; }
            try { if (!lv.Analizado) lv.Analizar(null); }
            catch (Exception ex) { MessageBox.Show("No se pudo analizar el libro: " + ex.Message, "MLINK", MessageBoxButton.OK, MessageBoxImage.Warning); return; }
            var w = new VentanaRangos(lv);
            try { new System.Windows.Interop.WindowInteropHelper(w).Owner = new IntPtr(Vmx.App.Hwnd); } catch { }
            System.Windows.Forms.Integration.ElementHost.EnableModelessKeyboardInterop(w);
            w.ShowDialog();
        }

        VentanaRangos(LibroVmt libro)
        {
            lv = libro;
            hoja = lv.Hoja;
            Title = "Rangos de partida — MLINK";
            Width = 960; Height = 680; MinWidth = 760; MinHeight = 480;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            Resources.MergedDictionaries.Add(Vmx.Recursos);
            Tema.Preparar(this);
            FontSize = 12.5;
            espera.Tick += (s, e) => { espera.Stop(); Previsualizar(); };

            var raiz = new DockPanel { Margin = new Thickness(16, 12, 16, 14) };

            // ---- cabecera
            var cab = new StackPanel { Margin = new Thickness(0, 0, 0, 10) };
            var l1 = new DockPanel();
            var bRe = Btn("↻ Reanalizar", "Vuelve a leer el libro (después de cambiar la hoja en Excel)", Reanalizar);
            DockPanel.SetDock(bRe, Dock.Right);
            l1.Children.Add(bRe);
            var tit = new TextBlock { Text = "Rangos de partida", FontSize = 18, FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 14, 0) };
            DockPanel.SetDock(tit, Dock.Left);
            l1.Children.Add(tit);
            var hh = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            hh.Children.Add(new TextBlock { Text = "Hoja", VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 6, 0), Opacity = 0.75 });
            hh.Children.Add(cbHoja);
            l1.Children.Add(hh);
            cab.Children.Add(l1);
            var ayuda = new TextBlock
            {
                Text = "MLINK detecta cada partida por su código y su fila TOTAL. Elige una para verla en Excel; si sus filas o columnas no son las correctas, corrígelas y guarda. Lo corregido queda como partida personalizada dentro del libro.",
                TextWrapping = TextWrapping.Wrap, FontSize = 11.5, Margin = new Thickness(0, 6, 0, 0),
            };
            ayuda.SetResourceReference(TextBlock.ForegroundProperty, "Texto2");
            cab.Children.Add(ayuda);
            DockPanel.SetDock(cab, Dock.Top);
            raiz.Children.Add(cab);

            // ---- pie
            var pie = new DockPanel { Margin = new Thickness(0, 12, 0, 0) };
            var bCerrar = new Button { Content = "Cerrar", Padding = new Thickness(14, 5, 14, 5), IsCancel = true };
            bCerrar.Click += (s, e) => Close();
            DockPanel.SetDock(bCerrar, Dock.Right);
            pie.Children.Add(bCerrar);
            tResumen.SetResourceReference(TextBlock.ForegroundProperty, "Texto2");
            tResumen.VerticalAlignment = VerticalAlignment.Center;
            pie.Children.Add(tResumen);
            DockPanel.SetDock(pie, Dock.Bottom);
            raiz.Children.Add(pie);

            // ---- cuerpo: lista | editor
            var g = new Grid();
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.15, GridUnitType.Star), MinWidth = 320 });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(14) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star), MinWidth = 330 });

            var izq = new DockPanel();
            var accL = new WrapPanel { Margin = new Thickness(0, 8, 0, 0) };
            accL.Children.Add(Btn("＋ Nueva desde la selección", "Define una partida propia con las filas seleccionadas en Excel", NuevaDesdeSeleccion));
            DockPanel.SetDock(accL, Dock.Bottom);
            izq.Children.Add(accL);
            var gv = new GridView();
            gv.Columns.Add(Col("", "Icono", 26));
            gv.Columns.Add(Col("Código", "Codigo", 76));
            gv.Columns.Add(Col("Nombre", "Nombre", 150));
            gv.Columns.Add(Col("Filas", "Filas", 62));
            gv.Columns.Add(Col("Celdas", "Celdas", 52));
            gv.Columns.Add(Col("Origen", "Origen", 96));
            lista.View = gv;
            lista.SelectionMode = SelectionMode.Single;
            lista.SelectionChanged += (s, e) => { if (!cargando) Elegir(lista.SelectedItem as FilaRango, true); };
            izq.Children.Add(Marco(lista));
            g.Children.Add(izq);

            var der = Marco(null);
            der.Padding = new Thickness(16, 12, 16, 14);
            Grid.SetColumn(der, 2);
            var cont = new Grid();
            cont.Children.Add(new ScrollViewer { Content = editor, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled });
            vacio.Text = "Elige una partida de la lista para ver y corregir su rango,\no define una nueva desde la selección de Excel.";
            vacio.SetResourceReference(TextBlock.ForegroundProperty, "Texto2");
            cont.Children.Add(vacio);
            der.Child = cont;
            g.Children.Add(der);
            raiz.Children.Add(g);
            Content = raiz;

            ConstruirEditor();
            cbHoja.SelectionChanged += (s, e) => { if (!cargando && cbHoja.SelectedItem is string h) { hoja = h; Cargar(null); } };
            KeyDown += (s, e) => { if (e.Key == Key.Enter && Keyboard.Modifiers == ModifierKeys.Control && editor.Visibility == Visibility.Visible) { Guardar(); e.Handled = true; } };
            LlenarHojas();
            Cargar(null);
        }

        // ------------------------------------------------------------ construcción

        void ConstruirEditor()
        {
            tOrigen.SetResourceReference(TextBlock.ForegroundProperty, "Texto2");
            editor.Children.Add(tCab);
            editor.Children.Add(tOrigen);

            editor.Children.Add(Titulo("Partida"));
            editor.Children.Add(Fila("Código", edCodigo));
            editor.Children.Add(Fila("Nombre", edNombre));
            editor.Children.Add(Fila("Unidad", edUnidad));

            editor.Children.Add(Titulo("Filas"));
            var rf = new StackPanel { Orientation = Orientation.Horizontal };
            rf.Children.Add(edIni);
            rf.Children.Add(new TextBlock { Text = "a", VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(8, 0, 8, 0), Opacity = 0.7 });
            rf.Children.Add(edFin);
            var bSel = Btn("Tomar selección", "Usa las filas seleccionadas en Excel", TomarSeleccion);
            bSel.Margin = new Thickness(10, 0, 0, 0);
            rf.Children.Add(bSel);
            editor.Children.Add(Fila("Desde – hasta", rf));
            var re = new StackPanel { Orientation = Orientation.Horizontal };
            re.Children.Add(edEnc);
            re.Children.Add(new TextBlock { Text = "Unidades", VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(12, 0, 8, 0), Opacity = 0.7 });
            re.Children.Add(edUnd);
            editor.Children.Add(Fila("Encabezados", re));

            editor.Children.Add(Titulo("Columnas de medida"));
            editor.Children.Add(Fila("Elemento", edElem));
            editor.Children.Add(Fila("Solo estas", edEntrada));
            editor.Children.Add(Fila("Omitir", edOmitir));
            editor.Children.Add(ckFormulas);
            var tCols = new TextBlock { Text = "Detectadas (clic para omitir o volver a incluir):", FontSize = 11.5, Margin = new Thickness(0, 10, 0, 2) };
            tCols.SetResourceReference(TextBlock.ForegroundProperty, "Texto2");
            editor.Children.Add(tCols);
            editor.Children.Add(columnas);
            tPrevia.SetResourceReference(TextBlock.ForegroundProperty, "Texto2");
            editor.Children.Add(tPrevia);

            var acc = new DockPanel { Margin = new Thickness(0, 14, 0, 0), LastChildFill = false };
            bGuardar.SetResourceReference(StyleProperty, "Primario");
            bGuardar.ToolTip = "Guarda el rango en el libro y vuelve a analizar la hoja (Ctrl+Enter)";
            bGuardar.Click += (s, e) => Guardar();
            DockPanel.SetDock(bGuardar, Dock.Right);
            acc.Children.Add(bGuardar);
            bRevertir.ToolTip = "Quita la personalización: la partida vuelve a detectarse sola";
            bRevertir.Click += (s, e) => Revertir();
            DockPanel.SetDock(bRevertir, Dock.Right);
            acc.Children.Add(bRevertir);
            editor.Children.Add(acc);

            foreach (var t in new[] { edCodigo, edNombre, edUnidad, edIni, edFin, edEnc, edUnd, edElem, edEntrada, edOmitir })
                t.TextChanged += (s, e) => { if (!cargando) { espera.Stop(); espera.Start(); } };
            ckFormulas.Click += (s, e) => { if (!cargando) Previsualizar(); };
        }

        static TextBlock Titulo(string t) => new TextBlock { Text = t, FontWeight = FontWeights.SemiBold, FontSize = 12.5, Margin = new Thickness(0, 10, 0, 6) };

        static FrameworkElement Fila(string etiqueta, FrameworkElement c)
        {
            var g = new Grid { Margin = new Thickness(0, 0, 0, 6) };
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(104) });
            g.ColumnDefinitions.Add(new ColumnDefinition());
            var t = new TextBlock { Text = etiqueta, VerticalAlignment = VerticalAlignment.Center };
            t.SetResourceReference(TextBlock.ForegroundProperty, "Texto2");
            g.Children.Add(t);
            Grid.SetColumn(c, 1);
            g.Children.Add(c);
            return g;
        }

        static Border Marco(UIElement hijo)
        {
            var b = new Border { CornerRadius = new CornerRadius(8), BorderThickness = new Thickness(1), Child = hijo, Padding = new Thickness(2) };
            b.SetResourceReference(Border.BackgroundProperty, "Superficie");
            b.SetResourceReference(Border.BorderBrushProperty, "Borde");
            return b;
        }

        static GridViewColumn Col(string t, string prop, double ancho) =>
            new GridViewColumn { Header = t, DisplayMemberBinding = new System.Windows.Data.Binding(prop), Width = ancho };

        Button Btn(string t, string tip, Action a)
        {
            var b = new Button { Content = t, ToolTip = tip, Padding = new Thickness(10, 4, 10, 4), Margin = new Thickness(0, 0, 6, 0) };
            b.Click += (s, e) => { try { a(); } catch (Exception ex) { Registro.Log(ex.ToString()); MessageBox.Show(ex.Message, "MLINK", MessageBoxButton.OK, MessageBoxImage.Warning); } };
            return b;
        }

        // ------------------------------------------------------------ datos

        void LlenarHojas()
        {
            cargando = true;
            cbHoja.Items.Clear();
            var perfil = PerfilesMetrado.PorId(lv.Internos.PerfilId);
            foreach (var n in lv.Libro.NombresHojas)
            {
                bool tiene;
                try { tiene = n == hoja || lv.Internos.PartidasManuales.Any(m => string.Equals(m.Hoja, n, StringComparison.OrdinalIgnoreCase)) || Analizador.Analizar(lv.Libro.Hoja(n), lv.Libro, perfil, lv.Internos.PartidasManuales).Count > 0; }
                catch { tiene = false; }
                if (tiene) cbHoja.Items.Add(n);
            }
            if (!cbHoja.Items.Contains(hoja)) cbHoja.Items.Insert(0, hoja);
            cbHoja.SelectedItem = hoja;
            cargando = false;
        }

        List<PartidaManual> Manuales(string h) => lv.Internos.PartidasManuales.Where(m => string.Equals(m.Hoja, h, StringComparison.OrdinalIgnoreCase) || (string.IsNullOrWhiteSpace(m.Hoja) && h == lv.Hoja)).ToList();

        List<PartidaXl> Analizar(string h, IEnumerable<PartidaManual> manuales)
        {
            var perfil = PerfilesMetrado.PorId(lv.Internos.PerfilId);
            return Analizador.Analizar(lv.Libro.Hoja(h), lv.Libro, perfil, manuales);
        }

        void Cargar(PartidaManual elegir)
        {
            var mans = Manuales(hoja);
            List<PartidaXl> ps;
            try { ps = Analizar(hoja, lv.Internos.PartidasManuales); }
            catch (Exception ex) { ps = new List<PartidaXl>(); tResumen.Text = "⚠ " + ex.Message; }
            var filas = ps.Select(p => new FilaRango { P = p, M = mans.FirstOrDefault(m => m.FilaIni == p.FilaIni) }).ToList();
            cargando = true;
            lista.ItemsSource = filas;
            cargando = false;
            int pers = filas.Count(f => f.M != null);
            tResumen.Text = filas.Count + (filas.Count == 1 ? " partida" : " partidas") + " en «" + hoja + "» · " + (filas.Count - pers) + " automáticas · " + pers + " personalizadas · " + filas.Sum(f => f.Celdas) + " celdas de medida";
            var sel = elegir == null ? null : filas.FirstOrDefault(f => f.M != null && f.M.FilaIni == elegir.FilaIni);
            if (sel != null) { cargando = true; lista.SelectedItem = sel; lista.ScrollIntoView(sel); cargando = false; }
            Elegir(sel, false);
        }

        void Elegir(FilaRango f, bool irEnExcel)
        {
            actual = f;
            editor.Visibility = f == null ? Visibility.Collapsed : Visibility.Visible;
            vacio.Visibility = f == null ? Visibility.Visible : Visibility.Collapsed;
            if (f == null) return;
            cargando = true;
            var m = f.M;
            var p = f.P;
            tCab.Text = string.IsNullOrWhiteSpace(f.Codigo) ? "Partida nueva" : (f.Codigo + " " + f.Nombre).Trim();
            tOrigen.Text = f.Nueva ? "Nueva partida: revisa las filas y columnas, y guárdala."
                         : m != null ? "✎ Personalizada: MLINK usa este rango en lugar de la detección automática."
                         : "◇ Detectada automáticamente. Si cambias algo y guardas, pasa a ser personalizada.";
            edCodigo.Text = m?.Codigo ?? p?.Codigo ?? "";
            edNombre.Text = m?.Nombre ?? p?.Nombre ?? "";
            edUnidad.Text = m?.Unidad ?? p?.Unidad ?? "";
            edIni.Text = (m?.FilaIni ?? p?.FilaIni ?? 0).ToString(CultureInfo.InvariantCulture);
            edFin.Text = (m?.FilaFin ?? p?.FilaFin ?? 0).ToString(CultureInfo.InvariantCulture);
            edEnc.Text = m != null && m.FilaEnc > 0 ? m.FilaEnc.ToString(CultureInfo.InvariantCulture) : "";
            edUnd.Text = m != null && m.FilaUnd > 0 ? m.FilaUnd.ToString(CultureInfo.InvariantCulture) : "";
            edElem.Text = RefXl.Letras(Math.Max(1, m?.ColElemento ?? 1));
            edEntrada.Text = m == null ? "" : string.Join(", ", m.ColumnasEntrada.Select(RefXl.Letras));
            edOmitir.Text = m == null ? "" : string.Join(", ", m.ColumnasOmitir.Select(RefXl.Letras));
            ckFormulas.IsChecked = m?.IncluirFormulasConRef ?? false;
            bRevertir.Visibility = m != null && !f.Nueva ? Visibility.Visible : Visibility.Collapsed;
            bGuardar.Content = f.Nueva ? "Guardar partida" : "Guardar rango";
            cargando = false;
            Previsualizar();
            if (irEnExcel) SeleccionarEnExcel(m?.FilaIni ?? p?.FilaIni ?? 0, m?.FilaFin ?? p?.FilaFin ?? 0);
        }

        /// <summary>La partida tal como queda con lo escrito, o null si el rango no es válido.</summary>
        PartidaManual Leer(out string error)
        {
            error = null;
            int N(TextBox t) => int.TryParse(t.Text.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out int v) ? v : 0;
            int f1 = N(edIni), f2 = N(edFin);
            if (f1 < 1 || f2 < f1) { error = "Indica un rango de filas válido (desde ≤ hasta)."; return null; }
            var colEl = ParseCols(edElem.Text).FirstOrDefault();
            return new PartidaManual
            {
                Id = actual?.M?.Id ?? Guid.NewGuid().ToString("N").Substring(0, 8),
                Hoja = hoja,
                Codigo = string.IsNullOrWhiteSpace(edCodigo.Text) ? "PART-" + f1 : edCodigo.Text.Trim(),
                Nombre = edNombre.Text.Trim(),
                Unidad = edUnidad.Text.Trim(),
                FilaIni = f1, FilaFin = f2,
                FilaEnc = Math.Max(0, N(edEnc)), FilaUnd = Math.Max(0, N(edUnd)),
                ColElemento = colEl > 0 ? colEl : 1,
                ColumnasEntrada = ParseCols(edEntrada.Text),
                ColumnasOmitir = ParseCols(edOmitir.Text),
                IncluirFormulasConRef = ckFormulas.IsChecked == true,
            };
        }

        /// <summary>Las demás partidas personalizadas de la hoja, sin la que se está editando (ni las que pisa el nuevo rango).</summary>
        List<PartidaManual> Otras(PartidaManual pm) =>
            lv.Internos.PartidasManuales.Where(x => x != actual?.M && !(string.Equals(x.Hoja, pm.Hoja, StringComparison.OrdinalIgnoreCase) && x.FilaIni <= pm.FilaFin && x.FilaFin >= pm.FilaIni)).ToList();

        /// <summary>Analiza la hoja en memoria con el rango escrito (sin guardar nada) y muestra qué celdas tomaría.</summary>
        void Previsualizar()
        {
            columnas.Children.Clear();
            var pm = Leer(out var error);
            if (pm == null) { tPrevia.Text = "⚠ " + error; bGuardar.IsEnabled = false; return; }
            bGuardar.IsEnabled = true;
            PartidaXl p;
            try
            {
                var lista = Otras(pm); lista.Add(pm);
                p = Analizar(hoja, lista).FirstOrDefault(x => x.FilaIni == pm.FilaIni);
            }
            catch (Exception ex) { tPrevia.Text = "⚠ " + ex.Message; return; }
            if (p == null || p.Datos.Count == 0)
            {
                tPrevia.Text = "⚠ Con este rango no se encuentra ninguna celda de medida. Revisa la fila de encabezados y las columnas.";
                return;
            }
            var omitidas = new HashSet<int>(pm.ColumnasOmitir);
            // columnas con encabezado dentro del rango: las tomadas y las omitidas (para poder volver a incluirlas)
            var cols = p.Datos.GroupBy(d => d.Col).Select(gr => (col: gr.Key, enc: gr.First().Encabezado, n: gr.Count(), tomada: true)).ToList();
            foreach (var c in omitidas.Where(c => cols.All(x => x.col != c))) cols.Add((c, actual?.P?.Datos.FirstOrDefault(d => d.Col == c)?.Encabezado ?? "", 0, false));
            foreach (var c in cols.OrderBy(x => x.col))
            {
                var txt = RefXl.Letras(c.col) + (string.IsNullOrWhiteSpace(c.enc) ? "" : " · " + Corto(c.enc)) + (c.tomada ? "  " + c.n : "");
                var chip = new Border { CornerRadius = new CornerRadius(10), Padding = new Thickness(8, 2, 8, 3), Margin = new Thickness(0, 0, 6, 6), Cursor = Cursors.Hand, BorderThickness = new Thickness(1) };
                chip.SetResourceReference(Border.BorderBrushProperty, c.tomada ? "Acento" : "Borde");
                chip.SetResourceReference(Border.BackgroundProperty, c.tomada ? "AcentoSuave" : "Superficie2");
                var t = new TextBlock { Text = txt, FontSize = 11.5, TextDecorations = c.tomada ? null : TextDecorations.Strikethrough };
                t.SetResourceReference(TextBlock.ForegroundProperty, c.tomada ? "Texto" : "Texto2");
                chip.Child = t;
                chip.ToolTip = c.tomada ? c.n + " celdas en la columna " + RefXl.Letras(c.col) + ". Clic para omitirla." : "Omitida. Clic para volver a incluirla.";
                int col = c.col; bool tomada = c.tomada;
                chip.MouseLeftButtonUp += (s, e) => AlternarColumna(col, tomada);
                columnas.Children.Add(chip);
            }
            var antes = actual?.P?.Datos.Count ?? 0;
            tPrevia.Text = "Con este rango: " + p.Datos.Count + " celdas de medida en " + p.Datos.Select(d => d.Col).Distinct().Count() + " columnas"
                + (actual?.P != null && antes != p.Datos.Count ? " (ahora " + antes + ")" : "") + (p.Unidad.Length > 0 ? " · unidad " + p.Unidad : "") + ".";
        }

        static string Corto(string s) { s = s.Trim(); return s.Length > 16 ? s.Substring(0, 15) + "…" : s; }

        void AlternarColumna(int col, bool omitir)
        {
            var om = ParseCols(edOmitir.Text);
            var en = ParseCols(edEntrada.Text);
            if (omitir) { if (!om.Contains(col)) om.Add(col); en.Remove(col); }
            else { om.Remove(col); if (en.Count > 0 && !en.Contains(col)) en.Add(col); }
            cargando = true;
            edOmitir.Text = string.Join(", ", om.OrderBy(x => x).Select(RefXl.Letras));
            edEntrada.Text = string.Join(", ", en.OrderBy(x => x).Select(RefXl.Letras));
            cargando = false;
            Previsualizar();
        }

        static List<int> ParseCols(string texto)
        {
            var res = new List<int>();
            foreach (var tok in (texto ?? "").Split(new[] { ',', ';', ' ' }, StringSplitOptions.RemoveEmptyEntries))
            {
                if (int.TryParse(tok, out int n) && n > 0) { res.Add(n); continue; }
                RefXl.Parse(tok.Trim().ToUpperInvariant() + "1", out _, out int col);
                if (col > 0) res.Add(col);
            }
            return res.Distinct().ToList();
        }

        // ------------------------------------------------------------ acciones

        void Guardar()
        {
            var pm = Leer(out var error);
            if (pm == null) { MessageBox.Show(error, "MLINK", MessageBoxButton.OK, MessageBoxImage.Warning); return; }
            var pisadas = lv.Internos.PartidasManuales.Where(x => x != actual?.M && string.Equals(x.Hoja, pm.Hoja, StringComparison.OrdinalIgnoreCase) && x.FilaIni <= pm.FilaFin && x.FilaFin >= pm.FilaIni).ToList();
            if (pisadas.Count > 0 && MessageBox.Show("El rango se cruza con " + pisadas.Count + " partida(s) personalizada(s): " + string.Join(", ", pisadas.Select(x => x.Codigo)) + ".\n¿Reemplazarlas por esta?", "MLINK", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
            var lista = Otras(pm);
            lista.Add(pm);
            lv.Internos.PartidasManuales = lista;
            Aplicar("Rango de " + pm.Codigo + " guardado.", pm);
        }

        void Revertir()
        {
            if (actual?.M == null) return;
            var m = actual.M;
            lv.Internos.PartidasManuales.Remove(m);
            Aplicar(m.Codigo + " vuelve a detectarse automáticamente.", null);
        }

        void Aplicar(string mensaje, PartidaManual elegir)
        {
            try
            {
                lv.Guardar();
                if (string.Equals(hoja, lv.Hoja, StringComparison.OrdinalIgnoreCase)) { lv.Analizar(lv.Hoja); Vmx.Panel?.Mostrar(); }
                Cargar(elegir);
                tResumen.Text = "✓ " + mensaje + "  " + tResumen.Text;
            }
            catch (Exception ex) { MessageBox.Show("No se pudo guardar o analizar: " + ex.Message, "MLINK", MessageBoxButton.OK, MessageBoxImage.Warning); }
        }

        void Reanalizar()
        {
            try
            {
                lv.Analizar(lv.Hoja);
                Vmx.Panel?.Mostrar();
                LlenarHojas();
                Cargar(actual?.M);
            }
            catch (Exception ex) { MessageBox.Show("No se pudo analizar: " + ex.Message, "MLINK", MessageBoxButton.OK, MessageBoxImage.Warning); }
        }

        bool Seleccion(out string hojaSel, out int f1, out int f2)
        {
            hojaSel = null; f1 = f2 = 0;
            try
            {
                if (!(Vmx.App.Selection is Excel.Range sel)) return false;
                hojaSel = ((Excel.Worksheet)sel.Worksheet).Name;
                f1 = sel.Row; f2 = sel.Row + sel.Rows.Count - 1;
                return true;
            }
            catch { return false; }
        }

        void TomarSeleccion()
        {
            if (!Seleccion(out var hs, out int f1, out int f2)) { MessageBox.Show("Selecciona en Excel las filas de la partida.", "MLINK", MessageBoxButton.OK, MessageBoxImage.Information); return; }
            if (!string.Equals(hs, hoja, StringComparison.OrdinalIgnoreCase)) { MessageBox.Show("La selección está en «" + hs + "» y la partida en «" + hoja + "».", "MLINK", MessageBoxButton.OK, MessageBoxImage.Information); return; }
            edIni.Text = f1.ToString(CultureInfo.InvariantCulture);
            edFin.Text = Math.Max(f1 + 1, f2).ToString(CultureInfo.InvariantCulture);
        }

        void NuevaDesdeSeleccion()
        {
            if (!Seleccion(out var hs, out int f1, out int f2)) { MessageBox.Show("Selecciona en Excel las filas de la partida nueva.", "MLINK", MessageBoxButton.OK, MessageBoxImage.Information); return; }
            if (!lv.Libro.NombresHojas.Contains(hs)) { MessageBox.Show("La hoja «" + hs + "» no está en la última lectura del libro. Pulsa «↻ Reanalizar».", "MLINK", MessageBoxButton.OK, MessageBoxImage.Information); return; }
            if (!string.Equals(hs, hoja, StringComparison.OrdinalIgnoreCase))
            {
                hoja = hs; cargando = true;
                if (!cbHoja.Items.Contains(hs)) cbHoja.Items.Add(hs);
                cbHoja.SelectedItem = hs; cargando = false;
                Cargar(null);
            }
            string cod = "", nom = "";
            try
            {
                var h = lv.Libro.Hoja(hs);
                cod = h.Texto(f1, 1).Trim(); nom = h.Texto(f1, 2).Trim();
            }
            catch { }
            var m = new PartidaManual { Hoja = hs, Codigo = string.IsNullOrEmpty(cod) ? "PART-" + f1 : cod, Nombre = nom, FilaIni = f1, FilaFin = Math.Max(f1 + 1, f2) };
            cargando = true; lista.SelectedItem = null; cargando = false;
            Elegir(new FilaRango { M = m, Nueva = true }, false);
            edCodigo.Focus(); edCodigo.SelectAll();
        }

        void SeleccionarEnExcel(int f1, int f2)
        {
            if (f1 < 1 || f2 < f1) return;
            try
            {
                var ws = (Excel.Worksheet)lv.Wb.Worksheets[hoja];
                int ultima = Math.Max(2, lv.Libro.Hoja(hoja).MaxCol);
                if (((Excel.Worksheet)lv.Wb.ActiveSheet).Name != ws.Name) ws.Activate();
                var r = ws.Range[ws.Cells[f1, 1], ws.Cells[f2, ultima]];
                r.Select();
                Vmx.App.ActiveWindow.ScrollRow = Math.Max(1, f1 - 2);
            }
            catch (Exception ex) { Registro.Log("rangos: " + ex.Message); }
        }
    }
}
