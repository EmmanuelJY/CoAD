// Personalización del reconocimiento de partidas. Desde la 0.8.0 las partidas puntuales se definen en VentanaRangos (Rangos de partida).
// VentanaPerfiles: elige, crea, edita o elimina perfiles reutilizables (PerfilMetrado) guardados en %APPDATA%\VinculosMetrado\perfiles.json.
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
