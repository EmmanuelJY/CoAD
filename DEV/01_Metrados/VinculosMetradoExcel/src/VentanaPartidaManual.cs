// Personalización del reconocimiento de partidas (MLINK 0.7.0):
// 1) VentanaPartidaManual: define una partida puntual desde la selección actual en Excel (rangos, encabezados, columnas de entrada/omitir).
// 2) VentanaPerfiles: elige, crea, edita o elimina perfiles reutilizables (PerfilMetrado) guardados en %APPDATA%\VinculosMetrado\perfiles.json.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using VinculosMetrado;
using Excel = Microsoft.Office.Interop.Excel;

namespace VinculosMetradoExcel
{
    public sealed class VentanaPartidaManual : Window
    {
        readonly LibroVmt lv;
        readonly TextBox edHoja = new TextBox { IsReadOnly = true };
        readonly TextBox edCodigo = new TextBox();
        readonly TextBox edNombre = new TextBox();
        readonly TextBox edUnidad = new TextBox { Width = 90 };
        readonly TextBox edFilaIni = new TextBox { Width = 70 };
        readonly TextBox edFilaFin = new TextBox { Width = 70 };
        readonly TextBox edFilaEnc = new TextBox { Width = 70, ToolTip = "0 = detectar automáticamente" };
        readonly TextBox edFilaUnd = new TextBox { Width = 70, ToolTip = "0 = detectar automáticamente" };
        readonly TextBox edColElem = new TextBox { Width = 70, ToolTip = "Letra de columna con la descripción (por defecto A)" };
        readonly TextBox edColsEntrada = new TextBox { ToolTip = "Opcional: letras separadas por coma (ej. F, G, H, J, K). Vacío = todas las columnas con encabezado." };
        readonly TextBox edColsOmitir = new TextBox { ToolTip = "Opcional: columnas calculadas a omitir (ej. I, M)." };
        readonly CheckBox ckFormulasRef = new CheckBox { Content = "Incluir también fórmulas con referencias como celdas analizables", Margin = new Thickness(0, 6, 0, 4) };
        readonly ListBox lbManuales = new ListBox { Height = 100 };

        public static void Abrir()
        {
            var lv = Vmx.Actual;
            if (lv == null) { MessageBox.Show("Abre primero el libro de metrados.", "MLINK", MessageBoxButton.OK, MessageBoxImage.Information); return; }
            var w = new VentanaPartidaManual(lv);
            try { new System.Windows.Interop.WindowInteropHelper(w).Owner = new IntPtr(Vmx.App.Hwnd); } catch { }
            System.Windows.Forms.Integration.ElementHost.EnableModelessKeyboardInterop(w);
            w.ShowDialog();
        }

        VentanaPartidaManual(LibroVmt libro)
        {
            lv = libro;
            Title = "Definir partida personalizada — MLINK";
            Width = 490; SizeToContent = SizeToContent.Height; MaxHeight = 680;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            Resources.MergedDictionaries.Add(Vmx.Recursos);
            SetResourceReference(BackgroundProperty, "Fondo");
            SetResourceReference(ForegroundProperty, "Texto");
            FontFamily = new FontFamily("Segoe UI Variable Text, Segoe UI");
            FontSize = 12.5;

            var sp = new StackPanel { Margin = new Thickness(14) };
            sp.Children.Add(new TextBlock
            {
                Text = "Define el rango y las columnas de una partida con formato particular. Se guarda dentro del libro y tiene prioridad sobre la detección automática.",
                TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 10), Opacity = 0.85,
            });

            void Fila(string lbl, UIElement ctrl)
            {
                var g = new Grid { Margin = new Thickness(0, 0, 0, 5) };
                g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(145) });
                g.ColumnDefinitions.Add(new ColumnDefinition());
                g.Children.Add(new TextBlock { Text = lbl, VerticalAlignment = VerticalAlignment.Center });
                Grid.SetColumn(ctrl, 1);
                g.Children.Add(ctrl);
                sp.Children.Add(g);
            }

            Fila("Hoja:", edHoja);
            Fila("Código de partida:", edCodigo);
            Fila("Nombre / descripción:", edNombre);
            Fila("Unidad (m³, kg, m²…):", edUnidad);

            var rFilas = new StackPanel { Orientation = Orientation.Horizontal };
            rFilas.Children.Add(edFilaIni);
            rFilas.Children.Add(new TextBlock { Text = "  a  ", VerticalAlignment = VerticalAlignment.Center });
            rFilas.Children.Add(edFilaFin);
            Fila("Filas (inicio a fin):", rFilas);

            var rEnc = new StackPanel { Orientation = Orientation.Horizontal };
            rEnc.Children.Add(edFilaEnc);
            rEnc.Children.Add(new TextBlock { Text = "  Unidades: ", VerticalAlignment = VerticalAlignment.Center });
            rEnc.Children.Add(edFilaUnd);
            Fila("Fila encabezados (0=auto):", rEnc);

            Fila("Columna elemento:", edColElem);
            Fila("Solo cols. entrada:", edColsEntrada);
            Fila("Omitir columnas:", edColsOmitir);
            sp.Children.Add(ckFormulasRef);

            // Partidas manuales ya guardadas en este libro
            sp.Children.Add(new TextBlock { Text = "Partidas personalizadas guardadas en este libro:", FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 8, 0, 4) });
            sp.Children.Add(lbManuales);

            var bMan = new WrapPanel { Margin = new Thickness(0, 4, 0, 8) };
            var bCargar = new Button { Content = "Cargar seleccionada", Margin = new Thickness(0, 0, 6, 0), Padding = new Thickness(8, 3, 8, 3) };
            bCargar.Click += (s, e) => CargarSeleccionada();
            var bBorrar = new Button { Content = "Eliminar seleccionada", Padding = new Thickness(8, 3, 8, 3) };
            bBorrar.Click += (s, e) => EliminarSeleccionada();
            bMan.Children.Add(bCargar); bMan.Children.Add(bBorrar);
            sp.Children.Add(bMan);

            var pie = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 6, 0, 0) };
            var bOk = new Button { Content = "Guardar y reanalizar", Padding = new Thickness(12, 5, 12, 5), Margin = new Thickness(0, 0, 8, 0), IsDefault = true };
            bOk.SetResourceReference(StyleProperty, "Primario");
            bOk.Click += (s, e) => Guardar();
            var bCan = new Button { Content = "Cerrar", Padding = new Thickness(12, 5, 12, 5), IsCancel = true };
            pie.Children.Add(bOk); pie.Children.Add(bCan);
            sp.Children.Add(pie);

            Content = sp;
            PrecargarDesdeSeleccion();
            RefrescarLista();
        }

        void PrecargarDesdeSeleccion()
        {
            try
            {
                var sel = Vmx.App.Selection as Excel.Range;
                if (sel == null) return;
                var ws = (Excel.Worksheet)sel.Worksheet;
                edHoja.Text = ws.Name;
                int f1 = sel.Row;
                int f2 = sel.Row + sel.Rows.Count - 1;
                edFilaIni.Text = f1.ToString();
                edFilaFin.Text = Math.Max(f1 + 1, f2).ToString();
                edFilaEnc.Text = "0";
                edFilaUnd.Text = "0";
                edColElem.Text = "A";
                try
                {
                    edCodigo.Text = (Convert.ToString(((Excel.Range)ws.Cells[f1, 1]).Text) ?? "").Trim();
                    edNombre.Text = (Convert.ToString(((Excel.Range)ws.Cells[f1, 2]).Text) ?? "").Trim();
                    if (string.IsNullOrEmpty(edCodigo.Text)) edCodigo.Text = "PART-" + f1;
                }
                catch { }
            }
            catch { }
        }

        void RefrescarLista()
        {
            lbManuales.Items.Clear();
            foreach (var m in lv.Internos.PartidasManuales)
                lbManuales.Items.Add(new ListBoxItem { Content = m.Hoja + " · " + m.Codigo + " " + m.Nombre + " (filas " + m.FilaIni + "–" + m.FilaFin + ")", Tag = m });
        }

        void CargarSeleccionada()
        {
            if (!((lbManuales.SelectedItem as ListBoxItem)?.Tag is PartidaManual m)) return;
            edHoja.Text = m.Hoja;
            edCodigo.Text = m.Codigo;
            edNombre.Text = m.Nombre;
            edUnidad.Text = m.Unidad;
            edFilaIni.Text = m.FilaIni.ToString();
            edFilaFin.Text = m.FilaFin.ToString();
            edFilaEnc.Text = m.FilaEnc.ToString();
            edFilaUnd.Text = m.FilaUnd.ToString();
            edColElem.Text = RefXl.Letras(Math.Max(1, m.ColElemento));
            edColsEntrada.Text = string.Join(", ", m.ColumnasEntrada.Select(RefXl.Letras));
            edColsOmitir.Text = string.Join(", ", m.ColumnasOmitir.Select(RefXl.Letras));
            ckFormulasRef.IsChecked = m.IncluirFormulasConRef;
        }

        void EliminarSeleccionada()
        {
            if (!((lbManuales.SelectedItem as ListBoxItem)?.Tag is PartidaManual m)) return;
            lv.Internos.PartidasManuales.Remove(m);
            lv.Guardar();
            lv.Analizar(lv.Hoja);
            Vmx.Panel?.Mostrar();
            RefrescarLista();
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

        void Guardar()
        {
            if (!int.TryParse(edFilaIni.Text.Trim(), out int f1) || !int.TryParse(edFilaFin.Text.Trim(), out int f2) || f1 < 1 || f2 < f1)
            {
                MessageBox.Show("Indica un rango de filas válido (inicio <= fin).", "MLINK", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
            int.TryParse(edFilaEnc.Text.Trim(), out int fEnc);
            int.TryParse(edFilaUnd.Text.Trim(), out int fUnd);
            var colEl = ParseCols(edColElem.Text).FirstOrDefault();
            if (colEl <= 0) colEl = 1;

            var pm = new PartidaManual
            {
                Hoja = string.IsNullOrWhiteSpace(edHoja.Text) ? lv.Hoja : edHoja.Text.Trim(),
                Codigo = string.IsNullOrWhiteSpace(edCodigo.Text) ? "PART-" + f1 : edCodigo.Text.Trim(),
                Nombre = edNombre.Text.Trim(),
                Unidad = edUnidad.Text.Trim(),
                FilaIni = f1,
                FilaFin = f2,
                FilaEnc = Math.Max(0, fEnc),
                FilaUnd = Math.Max(0, fUnd),
                ColElemento = colEl,
                ColumnasEntrada = ParseCols(edColsEntrada.Text),
                ColumnasOmitir = ParseCols(edColsOmitir.Text),
                IncluirFormulasConRef = ckFormulasRef.IsChecked == true,
            };

            try
            {
                lv.Internos.PartidasManuales.RemoveAll(x => string.Equals(x.Hoja, pm.Hoja, StringComparison.OrdinalIgnoreCase) && x.FilaIni == pm.FilaIni && x.FilaFin == pm.FilaFin);
                lv.Internos.PartidasManuales.Add(pm);
                lv.Guardar();
                lv.Analizar(pm.Hoja);
                Vmx.Panel?.Mostrar();
                RefrescarLista();
                DialogResult = true;
                Close();
            }
            catch (Exception ex)
            {
                MessageBox.Show("No se pudo guardar o analizar la partida: " + ex.Message, "MLINK", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }
    }

    public sealed class VentanaPerfiles : Window
    {
        readonly LibroVmt lv;
        readonly ListBox lbPerfiles = new ListBox { Height = 150 };
        readonly TextBox edNombre = new TextBox();
        readonly TextBox edDesc = new TextBox();
        readonly TextBox edRegex = new TextBox { FontFamily = new FontFamily("Cascadia Mono, Consolas") };
        readonly TextBox edColCod = new TextBox { Width = 60 };
        readonly TextBox edColNom = new TextBox { Width = 60 };
        readonly TextBox edTotal = new TextBox { Width = 120 };
        readonly TextBox edEncElem = new TextBox();
        readonly TextBox edOmitir = new TextBox();
        List<PerfilMetrado> perfiles = new List<PerfilMetrado>();

        public static void Abrir()
        {
            var lv = Vmx.Actual;
            if (lv == null) { MessageBox.Show("Abre primero el libro de metrados.", "MLINK", MessageBoxButton.OK, MessageBoxImage.Information); return; }
            var w = new VentanaPerfiles(lv);
            try { new System.Windows.Interop.WindowInteropHelper(w).Owner = new IntPtr(Vmx.App.Hwnd); } catch { }
            System.Windows.Forms.Integration.ElementHost.EnableModelessKeyboardInterop(w);
            w.ShowDialog();
        }

        VentanaPerfiles(LibroVmt libro)
        {
            lv = libro;
            Title = "Perfiles de reconocimiento de planillas — MLINK";
            Width = 540; SizeToContent = SizeToContent.Height; MaxHeight = 720;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            Resources.MergedDictionaries.Add(Vmx.Recursos);
            SetResourceReference(BackgroundProperty, "Fondo");
            SetResourceReference(ForegroundProperty, "Texto");
            FontFamily = new FontFamily("Segoe UI Variable Text, Segoe UI");
            FontSize = 12.5;

            var sp = new StackPanel { Margin = new Thickness(14) };
            sp.Children.Add(new TextBlock
            {
                Text = "Elige el perfil de planilla para este libro o crea perfiles reutilizables para formatos particulares (guardados en %APPDATA%\\VinculosMetrado\\perfiles.json).",
                TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 8), Opacity = 0.85,
            });
            lbPerfiles.SelectionChanged += (s, e) => MostrarSeleccionado();
            sp.Children.Add(lbPerfiles);

            void Fila(string lbl, UIElement ctrl)
            {
                var g = new Grid { Margin = new Thickness(0, 4, 0, 2) };
                g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(160) });
                g.ColumnDefinitions.Add(new ColumnDefinition());
                g.Children.Add(new TextBlock { Text = lbl, VerticalAlignment = VerticalAlignment.Center });
                Grid.SetColumn(ctrl, 1);
                g.Children.Add(ctrl);
                sp.Children.Add(g);
            }

            Fila("Nombre del perfil:", edNombre);
            Fila("Descripción:", edDesc);
            Fila("Regex de código:", edRegex);
            var rCols = new StackPanel { Orientation = Orientation.Horizontal };
            rCols.Children.Add(edColCod);
            rCols.Children.Add(new TextBlock { Text = "  Col. nombre (núm): ", VerticalAlignment = VerticalAlignment.Center });
            rCols.Children.Add(edColNom);
            Fila("Col. código (1=A):", rCols);
            Fila("Palabra de cierre:", edTotal);
            Fila("Encabezados elemento:", edEncElem);
            Fila("Omitir cols/encab.:", edOmitir);

            var acc = new WrapPanel { Margin = new Thickness(0, 10, 0, 0), HorizontalAlignment = HorizontalAlignment.Right };
            var bGuardarPerfil = new Button { Content = "Guardar como perfil propio", Margin = new Thickness(0, 0, 6, 0), Padding = new Thickness(8, 4, 8, 4) };
            bGuardarPerfil.Click += (s, e) => GuardarPerfilPropio();
            var bBorrar = new Button { Content = "Eliminar perfil propio", Margin = new Thickness(0, 0, 6, 0), Padding = new Thickness(8, 4, 8, 4) };
            bBorrar.Click += (s, e) => BorrarPerfil();
            var bAplicar = new Button { Content = "Aplicar al libro y analizar", Margin = new Thickness(0, 0, 6, 0), Padding = new Thickness(10, 4, 10, 4), IsDefault = true };
            bAplicar.SetResourceReference(StyleProperty, "Primario");
            bAplicar.Click += (s, e) => AplicarAlLibro();
            var bCerrar = new Button { Content = "Cerrar", Padding = new Thickness(10, 4, 10, 4), IsCancel = true };
            acc.Children.Add(bGuardarPerfil); acc.Children.Add(bBorrar); acc.Children.Add(bAplicar); acc.Children.Add(bCerrar);
            sp.Children.Add(acc);

            Content = sp;
            Recargar(lv.Internos.PerfilId);
        }

        void Recargar(string selId)
        {
            perfiles = PerfilesMetrado.Todos();
            lbPerfiles.Items.Clear();
            int idx = 0;
            for (int i = 0; i < perfiles.Count; i++)
            {
                var p = perfiles[i];
                var tag = p.Predefinido ? " [Predefinido]" : " [Propio]";
                lbPerfiles.Items.Add(new ListBoxItem { Content = p.Nombre + tag, Tag = p, ToolTip = p.Descripcion });
                if (!string.IsNullOrEmpty(selId) && string.Equals(p.Id, selId, StringComparison.OrdinalIgnoreCase)) idx = i;
            }
            if (lbPerfiles.Items.Count > 0) lbPerfiles.SelectedIndex = idx;
        }

        PerfilMetrado Actual => (lbPerfiles.SelectedItem as ListBoxItem)?.Tag as PerfilMetrado;

        void MostrarSeleccionado()
        {
            var p = Actual;
            if (p == null) return;
            edNombre.Text = p.Nombre;
            edDesc.Text = p.Descripcion;
            edRegex.Text = p.RegexCodigo;
            edColCod.Text = p.ColCodigo.ToString();
            edColNom.Text = p.ColNombre.ToString();
            edTotal.Text = p.PalabraTotal;
            edEncElem.Text = string.Join(", ", p.EncabezadosElemento ?? new List<string>());
            edOmitir.Text = string.Join(", ", p.ColumnasOmitir ?? new List<string>());
        }

        PerfilMetrado LeerFormulario(string idExistente)
        {
            int.TryParse(edColCod.Text.Trim(), out int cc);
            int.TryParse(edColNom.Text.Trim(), out int cn);
            return new PerfilMetrado
            {
                Id = idExistente ?? "",
                Nombre = string.IsNullOrWhiteSpace(edNombre.Text) ? "Perfil personalizado" : edNombre.Text.Trim(),
                Descripcion = edDesc.Text.Trim(),
                RegexCodigo = string.IsNullOrWhiteSpace(edRegex.Text) ? @"^\s*\d{3,4}(\.[0-9A-Za-z]+)+\s*$" : edRegex.Text.Trim(),
                ColCodigo = cc > 0 ? cc : 1,
                ColNombre = cn > 0 ? cn : 2,
                PalabraTotal = string.IsNullOrWhiteSpace(edTotal.Text) ? "TOTAL" : edTotal.Text.Trim(),
                EncabezadosElemento = edEncElem.Text.Split(new[] { ',', ';' }, StringSplitOptions.RemoveEmptyEntries).Select(x => x.Trim()).Where(x => x.Length > 0).ToList(),
                ColumnasOmitir = edOmitir.Text.Split(new[] { ',', ';' }, StringSplitOptions.RemoveEmptyEntries).Select(x => x.Trim()).Where(x => x.Length > 0).ToList(),
                Predefinido = false,
            };
        }

        void GuardarPerfilPropio()
        {
            var baseP = Actual;
            var p = LeerFormulario(baseP != null && !baseP.Predefinido ? baseP.Id : null);
            PerfilesMetrado.GuardarUsuario(p);
            Recargar(p.Id);
        }

        void BorrarPerfil()
        {
            var p = Actual;
            if (p == null || p.Predefinido) { MessageBox.Show("Solo se pueden eliminar perfiles propios.", "MLINK", MessageBoxButton.OK, MessageBoxImage.Information); return; }
            PerfilesMetrado.BorrarUsuario(p.Id);
            Recargar("estandar");
        }

        void AplicarAlLibro()
        {
            var p = Actual;
            if (p == null) return;
            try
            {
                lv.Internos.PerfilId = p.Id == "estandar" ? "" : p.Id;
                lv.Guardar();
                lv.Analizar(lv.Hoja);
                Vmx.Panel?.Mostrar();
                DialogResult = true;
                Close();
            }
            catch (Exception ex)
            {
                MessageBox.Show("No se pudo aplicar el perfil: " + ex.Message, "MLINK", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }
    }
}
