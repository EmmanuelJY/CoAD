using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using WpfPath = System.Windows.Shapes.Path;

namespace RuedaCAD
{
    /// <summary>Editor visual de la configuración (comando WHEELCFG). Trabaja sobre una copia y solo guarda con "Guardar".</summary>
    internal sealed class Editor_ : Window
    {
        private static Editor_ abierto;

        public static void Mostrar()
        {
            if (abierto != null) { abierto.Activate(); return; }
            abierto = new Editor_(Config.Desde(Plugin.Cfg.ToJson()));
            abierto.Closed += (s, e) => abierto = null;
            Autodesk.AutoCAD.ApplicationServices.Application.ShowModelessWindow(abierto);
        }

        private Config cfg;
        private readonly List<Action> aplicar = new List<Action>();
        private ObservableCollection<Rueda> ruedas;
        private readonly Dictionary<Rueda, ObservableCollection<Sector>> sectores = new Dictionary<Rueda, ObservableCollection<Sector>>();
        private ObservableCollection<Contexto> contextos;
        private ObservableCollection<string> carpetas;
        private ListBox lstRuedas;
        private DataGrid gridSectores, gridContextos;
        private TextBox txtNombre, txtAngulo;
        private CheckBox chkHorario, chkAgrandar;
        private TextBox txtEscalaR, txtRIntR, txtRExtR, txtAnchoR, txtAcentoR;
        private TextBlock estado;
        private bool cargando;

        private Editor_(Config c)
        {
            Title = "RuedaCAD " + Plugin.Version + " - Configuración";
            Width = 1180; Height = 720; MinWidth = 900; MinHeight = 560;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            FontFamily = new FontFamily("Segoe UI");
            FontSize = 12.5;
            Cargar(c);
        }

        private void Cargar(Config c)
        {
            cfg = c;
            aplicar.Clear();
            sectores.Clear();
            ruedas = new ObservableCollection<Rueda>(cfg.Ruedas);
            foreach (var r in ruedas) sectores[r] = new ObservableCollection<Sector>(r.Sectores);
            contextos = new ObservableCollection<Contexto>(cfg.Contextos);
            carpetas = new ObservableCollection<string>(cfg.CarpetasRutinas);

            var tabs = new TabControl { Margin = new Thickness(8, 8, 8, 0) };
            tabs.Items.Add(new TabItem { Header = "  Ruedas y sectores  ", Content = PestanaRuedas() });
            tabs.Items.Add(new TabItem { Header = "  Teclas y comportamiento  ", Content = PestanaComportamiento() });
            tabs.Items.Add(new TabItem { Header = "  Apariencia  ", Content = PestanaApariencia() });
            tabs.Items.Add(new TabItem { Header = "  Contextos  ", Content = PestanaContextos() });
            tabs.Items.Add(new TabItem { Header = "  Rutinas LISP  ", Content = PestanaRutinas() });

            var pie = new DockPanel { Margin = new Thickness(8), LastChildFill = true };
            var der = new StackPanel { Orientation = Orientation.Horizontal };
            der.Children.Add(Boton("Guardar", (s, e) => Guardar(false), true));
            der.Children.Add(Boton("Guardar y cerrar", (s, e) => Guardar(true)));
            der.Children.Add(Boton("Cerrar sin guardar", (s, e) => Close()));
            DockPanel.SetDock(der, Dock.Right);
            pie.Children.Add(der);
            var izq = new StackPanel { Orientation = Orientation.Horizontal };
            izq.Children.Add(Boton("Abrir JSON", (s, e) => Process.Start(new ProcessStartInfo("notepad.exe", "\"" + Config.Archivo + "\"") { UseShellExecute = true })));
            izq.Children.Add(Boton("Valores por defecto", (s, e) =>
            {
                if (MessageBox.Show(this, "¿Cargar la configuración por defecto en el editor?\nNo se guarda hasta que pulse Guardar.",
                    "RuedaCAD", MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes)
                    Cargar(Config.PorDefecto());
            }));
            estado = new TextBlock { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(12, 0, 0, 0), Foreground = Brushes.DimGray };
            izq.Children.Add(estado);
            pie.Children.Add(izq);

            var dock = new DockPanel();
            DockPanel.SetDock(pie, Dock.Bottom);
            dock.Children.Add(pie);
            dock.Children.Add(tabs);
            Content = dock;
            if (ruedas.Count > 0) lstRuedas.SelectedIndex = 0;
        }

        // =====================================================================
        // Pestaña: ruedas y sectores
        // =====================================================================

        private UIElement PestanaRuedas()
        {
            var g = new Grid { Margin = new Thickness(8) };
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(210) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(200) });

            // --- ruedas
            var izq = new DockPanel { Margin = new Thickness(0, 0, 8, 0) };
            var cab = Titulo("Ruedas");
            DockPanel.SetDock(cab, Dock.Top);
            izq.Children.Add(cab);
            var props = new StackPanel();
            DockPanel.SetDock(props, Dock.Bottom);
            txtNombre = new TextBox { Margin = new Thickness(0, 4, 0, 4) };
            props.Children.Add(new TextBlock { Text = "Nombre:" });
            props.Children.Add(txtNombre);
            var fila = new WrapPanel();
            fila.Children.Add(BotonPeq("Nueva", (s, e) => NuevaRueda(false)));
            fila.Children.Add(BotonPeq("Duplicar", (s, e) => NuevaRueda(true)));
            fila.Children.Add(BotonPeq("Renombrar", (s, e) => Renombrar()));
            fila.Children.Add(BotonPeq("Eliminar", (s, e) => EliminarRueda()));
            fila.Children.Add(BotonPeq("▲", (s, e) => MoverRueda(-1)));
            fila.Children.Add(BotonPeq("▼", (s, e) => MoverRueda(1)));
            props.Children.Add(fila);
            var ang = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 8, 0, 0) };
            ang.Children.Add(new TextBlock { Text = "Ángulo del 1.er sector:", VerticalAlignment = VerticalAlignment.Center });
            txtAngulo = new TextBox { Width = 50, Margin = new Thickness(6, 0, 0, 0) };
            txtAngulo.LostFocus += (s, e) => { if (lstRuedas.SelectedItem is Rueda r) r.AnguloInicial = Num(txtAngulo.Text, r.AnguloInicial); };
            ang.Children.Add(txtAngulo);
            props.Children.Add(ang);
            props.Children.Add(new TextBlock { Text = "90 = arriba, 0 = derecha", Foreground = Brushes.Gray, FontSize = 11 });
            chkHorario = new CheckBox { Content = "Sentido horario", Margin = new Thickness(0, 6, 0, 0) };
            chkHorario.Click += (s, e) => { if (lstRuedas.SelectedItem is Rueda r) r.Horario = chkHorario.IsChecked == true; };
            props.Children.Add(chkHorario);
            props.Children.Add(new TextBlock { Text = "Tamaño de esta rueda (0 = el general):", Margin = new Thickness(0, 10, 0, 2), FontWeight = FontWeights.SemiBold });
            var gr = new Grid();
            gr.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            gr.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(70) });
            txtEscalaR = CampoRueda(gr, "Escala (1 = normal)", (r, v) => r.Escala = v <= 0 ? 1 : v);
            txtRIntR = CampoRueda(gr, "Radio interior", (r, v) => r.RadioInterior = Math.Max(0, v));
            txtRExtR = CampoRueda(gr, "Radio exterior", (r, v) => r.RadioExterior = Math.Max(0, v));
            txtAnchoR = CampoRueda(gr, "Ancho anillo 2", (r, v) => r.AnchoAnillo2 = Math.Max(0, v));
            props.Children.Add(gr);
            var acr = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 2, 0, 0) };
            acr.Children.Add(new TextBlock { Text = "Color de acento:", VerticalAlignment = VerticalAlignment.Center });
            txtAcentoR = new TextBox { Width = 80, Margin = new Thickness(6, 0, 0, 0), ToolTip = "#RRGGBB; vacío = el general" };
            txtAcentoR.LostFocus += (s, e) => { if (RuedaSel != null) RuedaSel.ColorAcento = txtAcentoR.Text.Trim(); };
            acr.Children.Add(txtAcentoR);
            props.Children.Add(acr);
            chkAgrandar = new CheckBox { Content = "Agrandar si hay muchos sectores", Margin = new Thickness(0, 6, 0, 0) };
            chkAgrandar.Click += (s, e) => { if (RuedaSel != null) RuedaSel.AutoAgrandar = chkAgrandar.IsChecked == true; };
            props.Children.Add(chkAgrandar);
            props.Children.Add(Boton("Probar esta rueda", (s, e) => Probar(), false, new Thickness(0, 10, 0, 0)));
            izq.Children.Add(props);
            lstRuedas = new ListBox { ItemsSource = ruedas, DisplayMemberPath = "Nombre", Margin = new Thickness(0, 4, 0, 6) };
            lstRuedas.SelectionChanged += (s, e) => RuedaElegida();
            izq.Children.Add(lstRuedas);
            g.Children.Add(izq);

            // --- sectores
            var centro = new DockPanel();
            Grid.SetColumn(centro, 1);
            var cab2 = Titulo("Sectores de la rueda (doble clic en una celda para editarla)");
            DockPanel.SetDock(cab2, Dock.Top);
            centro.Children.Add(cab2);
            var botones = new WrapPanel { Margin = new Thickness(0, 6, 0, 0) };
            DockPanel.SetDock(botones, Dock.Bottom);
            botones.Children.Add(BotonPeq("+ Agregar sector", (s, e) => AgregarSector()));
            botones.Children.Add(BotonPeq("Duplicar", (s, e) => DuplicarSector()));
            botones.Children.Add(BotonPeq("Eliminar", (s, e) => EliminarSector()));
            botones.Children.Add(BotonPeq("▲ Subir", (s, e) => MoverSector(-1)));
            botones.Children.Add(BotonPeq("▼ Bajar", (s, e) => MoverSector(1)));
            botones.Children.Add(BotonPeq("Anillo 1 ⇄ 2", (s, e) => CambiarAnillo()));
            botones.Children.Add(BotonPeq("Elegir .lsp…", (s, e) => ElegirLisp()));
            botones.Children.Add(BotonPeq("Icono desde imagen…", (s, e) => ElegirImagen()));
            centro.Children.Add(botones);
            var ayuda = new TextBlock
            {
                TextWrapping = TextWrapping.Wrap, Foreground = Brushes.DimGray, FontSize = 11, Margin = new Thickness(0, 4, 0, 0),
                Text = "Comando: _LINE  ·  macro _ZOOM;_E;  (; = Enter)  ·  rutina CPL o (c:CPL).   Subrueda: nombre de otra rueda (deje Comando vacío).   " +
                       "Anillo: 1 interior, 2 exterior.   Lisp: archivo que define la rutina (si se deja vacío se busca solo).   Orden: el 1.º va en el ángulo inicial."
            };
            DockPanel.SetDock(ayuda, Dock.Bottom);
            centro.Children.Add(ayuda);
            gridSectores = new DataGrid
            {
                AutoGenerateColumns = false, CanUserAddRows = false, CanUserDeleteRows = false, CanUserSortColumns = false,
                SelectionMode = DataGridSelectionMode.Single, HeadersVisibility = DataGridHeadersVisibility.Column,
                RowHeight = 28, GridLinesVisibility = DataGridGridLinesVisibility.Horizontal,
                HorizontalGridLinesBrush = new SolidColorBrush(Color.FromRgb(0xE3, 0xE6, 0xEA)), Margin = new Thickness(0, 4, 0, 0)
            };
            gridSectores.Columns.Add(ColIcono());
            gridSectores.Columns.Add(ColTexto("Etiqueta", "Etiqueta", 120));
            gridSectores.Columns.Add(ColTexto("Comando", "Comando", 130));
            gridSectores.Columns.Add(ColTexto("Subrueda", "Rueda", 95));
            gridSectores.Columns.Add(ColTexto("Anillo", "Anillo", 50));
            gridSectores.Columns.Add(ColTexto("Tecla", "Tecla", 45));
            gridSectores.Columns.Add(ColTexto("Icono", "Icono", 90));
            gridSectores.Columns.Add(ColTexto("Lisp", "Lisp", 130));
            gridSectores.Columns.Add(ColTexto("Descripción", "Descripcion", 150));
            gridSectores.Columns.Add(ColTexto("Color", "Color", 70));
            centro.Children.Add(gridSectores);
            g.Children.Add(centro);

            // --- iconos
            var galeria = new DockPanel { Margin = new Thickness(8, 0, 0, 0) };
            Grid.SetColumn(galeria, 2);
            var cab3 = Titulo("Iconos (clic = asignar)");
            DockPanel.SetDock(cab3, Dock.Top);
            galeria.Children.Add(cab3);
            var wrap = new WrapPanel();
            foreach (var kv in Iconos.Trazos.OrderBy(k => k.Key))
            {
                var b = new Button
                {
                    Width = 34, Height = 34, Margin = new Thickness(2), ToolTip = kv.Key, Background = Brushes.White,
                    Content = IconoPath(kv.Value, 20)
                };
                string nombre = kv.Key;
                b.Click += (s, e) => AsignarIcono(nombre);
                wrap.Children.Add(b);
            }
            galeria.Children.Add(new ScrollViewer { Content = wrap, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Margin = new Thickness(0, 4, 0, 0) });
            g.Children.Add(galeria);
            return g;
        }

        private TextBox CampoRueda(Grid g, string etiqueta, Action<Rueda, double> set)
        {
            int f = g.RowDefinitions.Count;
            g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            var l = new TextBlock { Text = etiqueta, VerticalAlignment = VerticalAlignment.Center };
            Grid.SetRow(l, f);
            g.Children.Add(l);
            var t = new TextBox { Margin = new Thickness(0, 1, 0, 1) };
            t.LostFocus += (s, e) => { if (RuedaSel != null && !cargando) set(RuedaSel, Num(t.Text, 0)); };
            Grid.SetRow(t, f); Grid.SetColumn(t, 1);
            g.Children.Add(t);
            return t;
        }

        private DataGridTextColumn ColTexto(string titulo, string prop, double ancho) =>
            new DataGridTextColumn
            {
                Header = titulo, Width = new DataGridLength(ancho, DataGridLengthUnitType.Star),
                Binding = new Binding(prop) { Mode = BindingMode.TwoWay, UpdateSourceTrigger = UpdateSourceTrigger.LostFocus }
            };

        private DataGridTemplateColumn ColIcono()
        {
            var f = new FrameworkElementFactory(typeof(WpfPath));
            f.SetBinding(WpfPath.DataProperty, new Binding("Icono") { Converter = new IconoConv() });
            f.SetValue(WpfPath.StrokeProperty, Brushes.Black);
            f.SetValue(WpfPath.StrokeThicknessProperty, 1.6);
            f.SetValue(WpfPath.StrokeLineJoinProperty, PenLineJoin.Round);
            f.SetValue(WpfPath.StrokeStartLineCapProperty, PenLineCap.Round);
            f.SetValue(WpfPath.StrokeEndLineCapProperty, PenLineCap.Round);
            f.SetValue(FrameworkElement.WidthProperty, 24.0);
            f.SetValue(FrameworkElement.HeightProperty, 24.0);
            f.SetValue(FrameworkElement.LayoutTransformProperty, new ScaleTransform(0.8, 0.8));
            return new DataGridTemplateColumn { Header = "", Width = new DataGridLength(32), CellTemplate = new DataTemplate { VisualTree = f } };
        }

        private sealed class IconoConv : IValueConverter
        {
            public object Convert(object value, Type t, object p, CultureInfo c)
            {
                string tr = Iconos.Trazo(value as string);
                if (tr == null) return null;
                try { return Geometry.Parse(tr); } catch { return null; }
            }
            public object ConvertBack(object value, Type t, object p, CultureInfo c) => throw new NotSupportedException();
        }

        private static WpfPath IconoPath(string datos, double tam) => new WpfPath
        {
            Data = Geometry.Parse(datos), Stroke = Brushes.Black, StrokeThickness = 1.6,
            StrokeLineJoin = PenLineJoin.Round, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round,
            Width = 24, Height = 24, LayoutTransform = new ScaleTransform(tam / 24, tam / 24)
        };

        private Rueda RuedaSel => lstRuedas.SelectedItem as Rueda;
        private ObservableCollection<Sector> SectoresSel => RuedaSel != null ? sectores[RuedaSel] : null;
        private Sector SectorSel => gridSectores.SelectedItem as Sector;

        private void RuedaElegida()
        {
            gridSectores.CommitEdit(DataGridEditingUnit.Row, true);
            var r = RuedaSel;
            cargando = true;
            gridSectores.ItemsSource = r != null ? sectores[r] : null;
            txtNombre.Text = r?.Nombre ?? "";
            txtAngulo.Text = r != null ? r.AnguloInicial.ToString(CultureInfo.InvariantCulture) : "";
            chkHorario.IsChecked = r?.Horario ?? true;
            string F(double v) => r == null ? "" : v.ToString(CultureInfo.InvariantCulture);
            txtEscalaR.Text = F(r?.Escala ?? 1);
            txtRIntR.Text = F(r?.RadioInterior ?? 0);
            txtRExtR.Text = F(r?.RadioExterior ?? 0);
            txtAnchoR.Text = F(r?.AnchoAnillo2 ?? 0);
            txtAcentoR.Text = r?.ColorAcento ?? "";
            chkAgrandar.IsChecked = r?.AutoAgrandar ?? false;
            cargando = false;
        }

        private void NuevaRueda(bool duplicar)
        {
            string nombre = (txtNombre.Text ?? "").Trim();
            if (nombre.Length == 0 || ruedas.Any(x => x.Nombre.Equals(nombre, StringComparison.OrdinalIgnoreCase)))
            {
                int i = 1;
                string b = duplicar && RuedaSel != null ? RuedaSel.Nombre + " copia" : "Nueva rueda";
                nombre = b;
                while (ruedas.Any(x => x.Nombre.Equals(nombre, StringComparison.OrdinalIgnoreCase))) nombre = b + " " + (++i);
            }
            var r = new Rueda { Nombre = nombre };
            if (duplicar && RuedaSel != null)
            {
                r.AnguloInicial = RuedaSel.AnguloInicial;
                r.Horario = RuedaSel.Horario;
                sectores[r] = new ObservableCollection<Sector>(SectoresSel.Select(Copia));
            }
            else sectores[r] = new ObservableCollection<Sector>();
            ruedas.Add(r);
            lstRuedas.SelectedItem = r;
        }

        private void Renombrar()
        {
            var r = RuedaSel;
            string nuevo = (txtNombre.Text ?? "").Trim();
            if (r == null || nuevo.Length == 0 || nuevo == r.Nombre) return;
            if (ruedas.Any(x => x != r && x.Nombre.Equals(nuevo, StringComparison.OrdinalIgnoreCase)))
            {
                MessageBox.Show(this, "Ya existe una rueda con ese nombre.", "RuedaCAD");
                return;
            }
            string viejo = r.Nombre;
            r.Nombre = nuevo;
            // actualizar las referencias
            foreach (var col in sectores.Values) foreach (var s in col)
                if (s.Rueda.Equals(viejo, StringComparison.OrdinalIgnoreCase)) s.Rueda = nuevo;
            foreach (var cx in contextos) if (cx.Rueda.Equals(viejo, StringComparison.OrdinalIgnoreCase)) cx.Rueda = nuevo;
            if (cfg.RuedaPrincipal.Equals(viejo, StringComparison.OrdinalIgnoreCase)) cfg.RuedaPrincipal = nuevo;
            foreach (var k in cfg.TeclasExtra.Keys.ToList())
                if (cfg.TeclasExtra[k].Equals(viejo, StringComparison.OrdinalIgnoreCase)) cfg.TeclasExtra[k] = nuevo;
            lstRuedas.Items.Refresh();
            gridSectores.Items.Refresh();
            gridContextos?.Items.Refresh();
            Estado("Rueda renombrada; se actualizaron las subruedas y contextos que la usaban.");
        }

        private void EliminarRueda()
        {
            var r = RuedaSel;
            if (r == null) return;
            if (ruedas.Count == 1) { MessageBox.Show(this, "Debe quedar al menos una rueda.", "RuedaCAD"); return; }
            if (MessageBox.Show(this, "¿Eliminar la rueda \"" + r.Nombre + "\" y sus " + sectores[r].Count + " sectores?", "RuedaCAD",
                MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes) return;
            int i = ruedas.IndexOf(r);
            ruedas.Remove(r);
            sectores.Remove(r);
            lstRuedas.SelectedIndex = Math.Min(i, ruedas.Count - 1);
        }

        private void MoverRueda(int d)
        {
            var r = RuedaSel;
            if (r == null) return;
            int i = ruedas.IndexOf(r), j = i + d;
            if (j < 0 || j >= ruedas.Count) return;
            ruedas.Move(i, j);
            lstRuedas.SelectedItem = r;
        }

        private static Sector Copia(Sector s) => new Sector
        {
            Etiqueta = s.Etiqueta, Comando = s.Comando, Rueda = s.Rueda, Icono = s.Icono, Tecla = s.Tecla,
            Descripcion = s.Descripcion, Color = s.Color, Anillo = s.Anillo, Lisp = s.Lisp
        };

        private void AgregarSector()
        {
            if (SectoresSel == null) return;
            gridSectores.CommitEdit(DataGridEditingUnit.Row, true);
            var s = new Sector { Etiqueta = "Nuevo", Comando = "_LINE", Icono = "", Anillo = SectorSel?.Anillo ?? 1 };
            int i = SectorSel != null ? SectoresSel.IndexOf(SectorSel) + 1 : SectoresSel.Count;
            SectoresSel.Insert(i, s);
            gridSectores.SelectedItem = s;
            gridSectores.ScrollIntoView(s);
            gridSectores.CurrentCell = new DataGridCellInfo(s, gridSectores.Columns[1]);
            gridSectores.BeginEdit();
        }

        private void DuplicarSector()
        {
            if (SectorSel == null) return;
            gridSectores.CommitEdit(DataGridEditingUnit.Row, true);
            var c = Copia(SectorSel);
            SectoresSel.Insert(SectoresSel.IndexOf(SectorSel) + 1, c);
            gridSectores.SelectedItem = c;
        }

        private void EliminarSector()
        {
            if (SectorSel == null) return;
            int i = SectoresSel.IndexOf(SectorSel);
            SectoresSel.Remove(SectorSel);
            if (SectoresSel.Count > 0) gridSectores.SelectedIndex = Math.Min(i, SectoresSel.Count - 1);
        }

        private void MoverSector(int d)
        {
            var s = SectorSel;
            if (s == null) return;
            gridSectores.CommitEdit(DataGridEditingUnit.Row, true);
            int i = SectoresSel.IndexOf(s), j = i + d;
            if (j < 0 || j >= SectoresSel.Count) return;
            SectoresSel.Move(i, j);
            gridSectores.SelectedItem = s;
        }

        private void CambiarAnillo()
        {
            if (SectorSel == null) return;
            SectorSel.Anillo = SectorSel.Anillo >= 2 ? 1 : 2;
            gridSectores.Items.Refresh();
        }

        private void AsignarIcono(string nombre)
        {
            if (SectorSel == null) { Estado("Seleccione primero un sector."); return; }
            gridSectores.CommitEdit(DataGridEditingUnit.Row, true);
            SectorSel.Icono = nombre;
            gridSectores.Items.Refresh();
        }

        private void ElegirLisp()
        {
            if (SectorSel == null) { Estado("Seleccione primero un sector."); return; }
            var d = new Microsoft.Win32.OpenFileDialog { Filter = "Rutinas LISP (*.lsp;*.fas;*.vlx)|*.lsp;*.fas;*.vlx|Todos (*.*)|*.*", Title = "Archivo que define la rutina" };
            if (d.ShowDialog(this) != true) return;
            SectorSel.Lisp = d.FileName;
            // si el comando está vacío, proponer el primero que define el archivo
            if (string.IsNullOrWhiteSpace(SectorSel.Comando))
                try
                {
                    var m = System.Text.RegularExpressions.Regex.Match(File.ReadAllText(d.FileName), @"\(\s*defun\s+c:([^\s()]+)", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
                    if (m.Success) SectorSel.Comando = m.Groups[1].Value;
                }
                catch { }
            gridSectores.Items.Refresh();
        }

        private void ElegirImagen()
        {
            if (SectorSel == null) { Estado("Seleccione primero un sector."); return; }
            var d = new Microsoft.Win32.OpenFileDialog { Filter = "Imágenes (*.png;*.ico;*.jpg;*.bmp)|*.png;*.ico;*.jpg;*.bmp", Title = "Icono del sector" };
            if (d.ShowDialog(this) != true) return;
            SectorSel.Icono = d.FileName;
            gridSectores.Items.Refresh();
        }

        // =====================================================================
        // Pestañas de opciones
        // =====================================================================

        private UIElement PestanaComportamiento()
        {
            var f = new Formulario(this);
            f.Seccion("Teclas");
            f.Texto("Tecla que abre la rueda", () => cfg.Tecla, v => cfg.Tecla = v,
                "Tab, Shift+Tab, Ctrl+Space, F1…F12, º, Raton4 o Raton5 (botones laterales del ratón).");
            f.Texto("Teclas extra", () => string.Join("; ", cfg.TeclasExtra.Select(kv => kv.Key + " = " + kv.Value)),
                v =>
                {
                    cfg.TeclasExtra.Clear();
                    foreach (var par in (v ?? "").Split(';'))
                    {
                        var p = par.Split('=');
                        if (p.Length == 2 && p[0].Trim().Length > 0 && p[1].Trim().Length > 0) cfg.TeclasExtra[p[0].Trim()] = p[1].Trim();
                    }
                }, "Abren una rueda concreta. Ejemplo: Shift+Tab = Mis rutinas; F3 = Edicion");
            f.Combo("Rueda principal", () => cfg.RuedaPrincipal, v => cfg.RuedaPrincipal = v, ruedas.Select(r => r.Nombre).ToArray(), true,
                "La que se abre si ningún contexto se cumple.");
            f.Check("Tecla activa", () => cfg.Activa, v => cfg.Activa = v, "");
            f.Check("No abrir si hay letras escritas", () => cfg.NoAbrirConTextoEscrito, v => cfg.NoAbrirConTextoEscrito = v,
                "Así Tab sigue autocompletando en la línea de comandos.");
            f.Seccion("Comportamiento");
            f.Combo("Posición de la rueda", () => cfg.Posicion, v => cfg.Posicion = v, new[] { "Ventana", "Cursor", "Monitor" }, false,
                "Ventana = centro de AutoCAD.");
            f.Check("Llevar el cursor al centro", () => cfg.CentrarCursor, v => cfg.CentrarCursor = v, "");
            f.Check("Devolver el cursor al cerrar", () => cfg.RestaurarCursor, v => cfg.RestaurarCursor = v, "");
            f.Numero("Mantener y soltar (ms)", () => cfg.MantenerMs, v => cfg.MantenerMs = (int)v,
                "Si mantiene la tecla más de este tiempo, al soltarla se ejecuta lo señalado.");
            f.Numero("Zona muerta (px)", () => cfg.ZonaMuerta, v => cfg.ZonaMuerta = v, "Sensibilidad: radio central donde no se elige nada.");
            f.Check("Ejecutar al salir del borde", () => cfg.EjecutarAlSalir, v => cfg.EjecutarAlSalir = v, "Modo gesto: basta con salir de la rueda.");
            f.Check("Abrir subrueda al salir del borde", () => cfg.SubruedaAlSalir, v => cfg.SubruedaAlSalir = v, "");
            f.Check("Clic en el centro repite el último", () => cfg.CentroRepiteUltimo, v => cfg.CentroRepiteUltimo = v, "");
            f.Check("La rueda del ratón recorre los sectores", () => cfg.RuedaDelRatonGira, v => cfg.RuedaDelRatonGira = v, "");
            f.Check("Mostrar el comando en la línea de comandos", () => cfg.EcoComando, v => cfg.EcoComando = v, "");
            f.Check("Animación", () => cfg.Animacion, v => cfg.Animacion = v, "");
            f.Numero("Duración de la animación (ms)", () => cfg.AnimacionMs, v => cfg.AnimacionMs = (int)v, "");
            return f.Vista;
        }

        private UIElement PestanaApariencia()
        {
            var f = new Formulario(this);
            f.Seccion("General");
            f.Combo("Tema", () => cfg.Tema, v => cfg.Tema = v, new[] { "Auto", "Oscuro", "Claro" }, false, "Auto sigue el tema de AutoCAD.");
            f.Numero("Escala", () => cfg.Escala, v => cfg.Escala = v, "Agranda o achica toda la rueda (0.5 a 3).");
            f.Numero("Radio interior", () => cfg.RadioInterior, v => cfg.RadioInterior = v, "");
            f.Numero("Radio exterior (anillo 1)", () => cfg.RadioExterior, v => cfg.RadioExterior = v, "");
            f.Numero("Ancho del anillo 2", () => cfg.AnchoAnillo2, v => cfg.AnchoAnillo2 = v, "");
            f.Numero("Opacidad", () => cfg.Opacidad, v => cfg.Opacidad = v, "0.3 a 1");
            f.Color("Color de acento", () => cfg.ColorAcento, v => cfg.ColorAcento = v);
            f.Combo("Fuente", () => cfg.Fuente, v => cfg.Fuente = v,
                new[] { "Artifakt Element, Segoe UI", "Segoe UI", "Arial", "Calibri", "Consolas" }, true, "");
            f.Numero("Tamaño del texto", () => cfg.TamanoTexto, v => cfg.TamanoTexto = v, "");
            f.Check("Mostrar iconos", () => cfg.MostrarIconos, v => cfg.MostrarIconos = v, "");
            f.Check("Mostrar números y teclas", () => cfg.MostrarNumeros, v => cfg.MostrarNumeros = v, "");
            f.Check("Mostrar el comando en el centro", () => cfg.MostrarComando, v => cfg.MostrarComando = v, "");
            f.Check("Mostrar textos en el centro", () => cfg.MostrarCentro, v => cfg.MostrarCentro = v, "Nombre de la rueda y del sector señalado.");
            f.Combo("Etiquetas de los sectores", () => cfg.Etiquetas, v => cfg.Etiquetas = v, new[] { "IconoYTexto", "SoloIcono", "SoloTexto" }, false,
                "SoloIcono da una rueda más limpia y compacta.");
            f.Numero("Tamaño de los iconos", () => cfg.TamanoIcono, v => cfg.TamanoIcono = v, "");
            f.Numero("Separación entre sectores (px)", () => cfg.Separacion, v => cfg.Separacion = v, "");
            f.Numero("Empuje del sector señalado (px)", () => cfg.EmpujeHover, v => cfg.EmpujeHover = v, "0 = sin desplazamiento.");
            f.Check("Sombra", () => cfg.Sombra, v => cfg.Sombra = v, "");
            f.Seccion("Colores propios (vacío = los del tema)");
            foreach (var k in new[] { "Fondo", "Sector", "Borde", "Texto", "TextoSuave", "Centro", "Hover" })
            {
                string clave = k;
                f.Color(k, () => cfg.Colores.TryGetValue(clave, out string v) ? v : "",
                        v => { if (string.IsNullOrWhiteSpace(v)) cfg.Colores.Remove(clave); else cfg.Colores[clave] = v.Trim(); });
            }
            return f.Vista;
        }

        private UIElement PestanaContextos()
        {
            var d = new DockPanel { Margin = new Thickness(8) };
            var ayuda = new TextBlock
            {
                TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 6),
                Text = "Qué rueda abre la tecla principal según la situación. Se usa la PRIMERA regla que se cumpla; si ninguna se cumple, la rueda principal.\n" +
                       "Si: Seleccion, SinSeleccion, EspacioPapel, EspacioModelo, VentanaGrafica (se combinan con +, p. ej. Seleccion+EspacioPapel).\n" +
                       "Tipos (opcional): nombres DXF separados por comas; todos los objetos seleccionados deben ser de esos tipos. Admite * (AECC_* = objetos de Civil 3D)."
            };
            DockPanel.SetDock(ayuda, Dock.Top);
            d.Children.Add(ayuda);
            var bot = new WrapPanel { Margin = new Thickness(0, 6, 0, 0) };
            DockPanel.SetDock(bot, Dock.Bottom);
            bot.Children.Add(BotonPeq("+ Agregar regla", (s, e) => { var c = new Contexto { Si = "Seleccion", Rueda = RuedaSel?.Nombre ?? cfg.RuedaPrincipal }; contextos.Add(c); gridContextos.SelectedItem = c; }));
            bot.Children.Add(BotonPeq("Eliminar", (s, e) => { if (gridContextos.SelectedItem is Contexto c) contextos.Remove(c); }));
            bot.Children.Add(BotonPeq("▲ Subir", (s, e) => MoverCtx(-1)));
            bot.Children.Add(BotonPeq("▼ Bajar", (s, e) => MoverCtx(1)));
            d.Children.Add(bot);
            gridContextos = new DataGrid
            {
                AutoGenerateColumns = false, CanUserAddRows = false, CanUserSortColumns = false, ItemsSource = contextos,
                SelectionMode = DataGridSelectionMode.Single, HeadersVisibility = DataGridHeadersVisibility.Column, RowHeight = 26
            };
            gridContextos.Columns.Add(ColTexto("Si", "Si", 150));
            gridContextos.Columns.Add(ColTexto("Tipos de objeto", "TiposTexto", 220));
            gridContextos.Columns.Add(ColTexto("Mín. objetos", "MinObjetos", 70));
            gridContextos.Columns.Add(ColTexto("Máx. objetos", "MaxObjetos", 70));
            gridContextos.Columns.Add(ColTexto("Rueda", "Rueda", 150));
            d.Children.Add(gridContextos);
            return d;
        }

        private void MoverCtx(int dlt)
        {
            if (!(gridContextos.SelectedItem is Contexto c)) return;
            int i = contextos.IndexOf(c), j = i + dlt;
            if (j < 0 || j >= contextos.Count) return;
            contextos.Move(i, j);
            gridContextos.SelectedItem = c;
        }

        private UIElement PestanaRutinas()
        {
            var d = new DockPanel { Margin = new Thickness(8) };
            var ayuda = new TextBlock
            {
                TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 6),
                Text = "Si un sector usa una rutina LISP (por ejemplo CPL) que todavía no está cargada en el dibujo, RuedaCAD busca el .lsp que contiene " +
                       "(defun c:CPL ...) y lo carga antes de ejecutarla. Busca en estas carpetas y además en las del Conjunto de inicio (APPLOAD), " +
                       "la ruta de búsqueda de soporte y las ubicaciones de confianza. Termine una ruta en \\... para incluir sus subcarpetas."
            };
            DockPanel.SetDock(ayuda, Dock.Top);
            d.Children.Add(ayuda);
            var lst = new ListBox { ItemsSource = carpetas, Height = 140 };
            DockPanel.SetDock(lst, Dock.Top);
            d.Children.Add(lst);
            var bot = new WrapPanel { Margin = new Thickness(0, 6, 0, 6) };
            DockPanel.SetDock(bot, Dock.Top);
            bot.Children.Add(BotonPeq("Agregar carpeta…", (s, e) =>
            {
                using (var fb = new System.Windows.Forms.FolderBrowserDialog { Description = "Carpeta de sus rutinas LISP" })
                    if (fb.ShowDialog() == System.Windows.Forms.DialogResult.OK) carpetas.Add(fb.SelectedPath);
            }));
            bot.Children.Add(BotonPeq("Agregar con subcarpetas…", (s, e) =>
            {
                using (var fb = new System.Windows.Forms.FolderBrowserDialog { Description = "Carpeta de sus rutinas LISP (con subcarpetas)" })
                    if (fb.ShowDialog() == System.Windows.Forms.DialogResult.OK) carpetas.Add(fb.SelectedPath.TrimEnd('\\') + "\\...");
            }));
            bot.Children.Add(BotonPeq("Quitar", (s, e) => { if (lst.SelectedItem is string x) carpetas.Remove(x); }));
            var resultado = new TextBox
            {
                IsReadOnly = true, FontFamily = new FontFamily("Consolas"), FontSize = 12,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Auto
            };
            bot.Children.Add(BotonPeq("Buscar rutinas ahora", (s, e) => resultado.Text = InformeRutinas()));
            d.Children.Add(bot);
            d.Children.Add(resultado);
            return d;
        }

        private string InformeRutinas()
        {
            var guardadas = cfg.CarpetasRutinas;
            cfg.CarpetasRutinas = carpetas.ToList();
            var antes = Plugin.Cfg.CarpetasRutinas;
            Plugin.Cfg.CarpetasRutinas = cfg.CarpetasRutinas;
            try
            {
                var lista = Plugin.CarpetasBusqueda();
                int n = Rutinas.Escanear(lista);
                var sb = new System.Text.StringBuilder();
                sb.AppendLine(n + " comandos LISP encontrados en " + lista.Count + " carpetas.");
                sb.AppendLine();
                sb.AppendLine("Sectores con rutinas:");
                foreach (var r in ruedas)
                    foreach (var s in sectores[r])
                    {
                        string nom = Rutinas.NombreComando(s.Comando);
                        if (nom == null || (Plugin.Definido(nom) && Rutinas.Buscar(nom, lista) == null)) continue;
                        string f = Rutinas.Buscar(nom, lista);
                        sb.AppendLine((f != null ? "  OK  " : "  ??  ") + (r.Nombre + " > " + s.Etiqueta).PadRight(34) + nom.PadRight(12) +
                                      (f ?? (Plugin.Definido(nom) ? "(ya cargado)" : "NO ENCONTRADO: agregue su carpeta o indique el archivo en la columna Lisp")));
                    }
                sb.AppendLine();
                sb.AppendLine("Carpetas revisadas:");
                foreach (var c in lista) sb.AppendLine("  " + c.TrimStart('+') + (c.StartsWith("+") ? "  (con subcarpetas)" : ""));
                return sb.ToString();
            }
            finally { Plugin.Cfg.CarpetasRutinas = antes; cfg.CarpetasRutinas = guardadas; }
        }

        // =====================================================================
        // Guardar / probar
        // =====================================================================

        private Config Recoger()
        {
            gridSectores.CommitEdit(DataGridEditingUnit.Row, true);
            gridContextos.CommitEdit(DataGridEditingUnit.Row, true);
            if (RuedaSel != null && !cargando)
            {
                var r = RuedaSel;
                r.AnguloInicial = Num(txtAngulo.Text, r.AnguloInicial);
                r.Escala = Num(txtEscalaR.Text, 1) <= 0 ? 1 : Num(txtEscalaR.Text, 1);
                r.RadioInterior = Math.Max(0, Num(txtRIntR.Text, 0));
                r.RadioExterior = Math.Max(0, Num(txtRExtR.Text, 0));
                r.AnchoAnillo2 = Math.Max(0, Num(txtAnchoR.Text, 0));
                r.ColorAcento = (txtAcentoR.Text ?? "").Trim();
            }
            foreach (var a in aplicar) a();
            cfg.Ruedas = ruedas.ToList();
            foreach (var r in cfg.Ruedas)
            {
                r.Sectores = sectores[r].ToList();
                foreach (var s in r.Sectores)
                    if (!s.EsSubrueda && (s.Comando ?? "").StartsWith(">")) { s.Rueda = s.Comando.Substring(1).Trim(); s.Comando = ""; }
            }
            cfg.Contextos = contextos.ToList();
            cfg.CarpetasRutinas = carpetas.ToList();
            // validar volviendo a leer lo que se va a guardar
            return Config.Desde(cfg.ToJson());
        }

        private void Guardar(bool cerrar)
        {
            try
            {
                var c = Recoger();
                var faltan = c.Ruedas.SelectMany(r => r.Sectores).Where(s => s.EsSubrueda && c.Buscar(s.Rueda) == null).Select(s => s.Rueda).Distinct().ToList();
                faltan.AddRange(c.Contextos.Where(x => c.Buscar(x.Rueda) == null).Select(x => x.Rueda));
                if (faltan.Count > 0 && MessageBox.Show(this, "Estas ruedas se nombran pero no existen:\n  " + string.Join("\n  ", faltan.Distinct()) +
                    "\n\n¿Guardar de todos modos?", "RuedaCAD", MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes) return;
                Plugin.GuardarDesdeEditor(c);
                Estado("Guardado " + DateTime.Now.ToString("HH:mm:ss") + " en " + Config.Archivo);
                if (cerrar) Close();
            }
            catch (System.Exception ex) { MessageBox.Show(this, "No se pudo guardar:\n" + ex.Message, "RuedaCAD", MessageBoxButton.OK, MessageBoxImage.Error); }
        }

        private void Probar()
        {
            if (RuedaSel == null) return;
            try
            {
                var c = Recoger();
                Plugin.Probar(c, RuedaSel.Nombre);
            }
            catch (System.Exception ex) { MessageBox.Show(this, ex.Message, "RuedaCAD"); }
        }

        // =====================================================================
        // utilidades de interfaz
        // =====================================================================

        private void Estado(string t) { if (estado != null) estado.Text = t; }

        private static TextBlock Titulo(string t) => new TextBlock { Text = t, FontWeight = FontWeights.SemiBold, FontSize = 13, Margin = new Thickness(0, 0, 0, 2) };

        private static Button Boton(string t, RoutedEventHandler h, bool principal = false, Thickness? m = null)
        {
            var b = new Button { Content = t, Padding = new Thickness(14, 5, 14, 5), Margin = m ?? new Thickness(4, 0, 0, 0), IsDefault = principal };
            if (principal) { b.Background = new SolidColorBrush(Color.FromRgb(0x06, 0x96, 0xD7)); b.Foreground = Brushes.White; b.FontWeight = FontWeights.SemiBold; }
            b.Click += h;
            return b;
        }

        private static Button BotonPeq(string t, RoutedEventHandler h)
        {
            var b = new Button { Content = t, Padding = new Thickness(8, 3, 8, 3), Margin = new Thickness(0, 0, 4, 4) };
            b.Click += h;
            return b;
        }

        internal static double Num(string t, double def)
        {
            t = (t ?? "").Trim().Replace(',', '.');
            return double.TryParse(t, NumberStyles.Float, CultureInfo.InvariantCulture, out double v) ? v : def;
        }

        /// <summary>Formulario de dos columnas (etiqueta, control y ayuda).</summary>
        private sealed class Formulario
        {
            private readonly Editor_ ed;
            private readonly Grid g = new Grid { Margin = new Thickness(16, 10, 16, 10) };
            public UIElement Vista => new ScrollViewer { Content = g, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };

            public Formulario(Editor_ e)
            {
                ed = e;
                g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(260) });
                g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(260) });
                g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            }

            private void Fila(string etiqueta, FrameworkElement control, string ayuda)
            {
                int r = g.RowDefinitions.Count;
                g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
                var l = new TextBlock { Text = etiqueta, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 4, 8, 4) };
                Grid.SetRow(l, r);
                g.Children.Add(l);
                control.Margin = new Thickness(0, 4, 8, 4);
                control.VerticalAlignment = VerticalAlignment.Center;
                Grid.SetRow(control, r); Grid.SetColumn(control, 1);
                g.Children.Add(control);
                if (!string.IsNullOrEmpty(ayuda))
                {
                    var a = new TextBlock { Text = ayuda, Foreground = Brushes.Gray, FontSize = 11, TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center };
                    Grid.SetRow(a, r); Grid.SetColumn(a, 2);
                    g.Children.Add(a);
                }
            }

            public void Seccion(string t)
            {
                int r = g.RowDefinitions.Count;
                g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
                var tb = new TextBlock { Text = t, FontWeight = FontWeights.SemiBold, FontSize = 14, Margin = new Thickness(0, r == 0 ? 0 : 14, 0, 4) };
                Grid.SetRow(tb, r); Grid.SetColumnSpan(tb, 3);
                g.Children.Add(tb);
            }

            public void Texto(string et, Func<string> get, Action<string> set, string ayuda)
            {
                var t = new TextBox { Text = get() };
                ed.aplicar.Add(() => set(t.Text));
                Fila(et, t, ayuda);
            }

            public void Numero(string et, Func<double> get, Action<double> set, string ayuda)
            {
                var t = new TextBox { Text = get().ToString(CultureInfo.InvariantCulture), Width = 90, HorizontalAlignment = HorizontalAlignment.Left };
                ed.aplicar.Add(() => set(Num(t.Text, get())));
                Fila(et, t, ayuda);
            }

            public void Check(string et, Func<bool> get, Action<bool> set, string ayuda)
            {
                var c = new CheckBox { IsChecked = get() };
                ed.aplicar.Add(() => set(c.IsChecked == true));
                Fila(et, c, ayuda);
            }

            public void Combo(string et, Func<string> get, Action<string> set, string[] items, bool editable, string ayuda)
            {
                var c = new ComboBox { IsEditable = editable, ItemsSource = items, Text = get() };
                if (!editable) c.SelectedItem = items.FirstOrDefault(x => x.Equals(get(), StringComparison.OrdinalIgnoreCase)) ?? items[0];
                ed.aplicar.Add(() => set(editable ? c.Text : (string)c.SelectedItem));
                Fila(et, c, ayuda);
            }

            public void Color(string et, Func<string> get, Action<string> set)
            {
                var sp = new StackPanel { Orientation = Orientation.Horizontal };
                var muestra = new Border { Width = 22, Height = 22, BorderBrush = Brushes.Gray, BorderThickness = new Thickness(1), Margin = new Thickness(0, 0, 6, 0) };
                var t = new TextBox { Text = get(), Width = 90 };
                Action pintar = () => muestra.Background = new SolidColorBrush(Tema.Parse(t.Text, Colors.Transparent));
                t.TextChanged += (s, e) => pintar();
                pintar();
                var b = new Button { Content = "Elegir…", Padding = new Thickness(8, 1, 8, 1), Margin = new Thickness(6, 0, 0, 0) };
                b.Click += (s, e) =>
                {
                    var col = Tema.Parse(t.Text, Colors.SteelBlue);
                    using (var cd = new System.Windows.Forms.ColorDialog { Color = System.Drawing.Color.FromArgb(col.R, col.G, col.B), FullOpen = true })
                        if (cd.ShowDialog() == System.Windows.Forms.DialogResult.OK)
                            t.Text = "#" + cd.Color.R.ToString("X2") + cd.Color.G.ToString("X2") + cd.Color.B.ToString("X2");
                };
                sp.Children.Add(muestra); sp.Children.Add(t); sp.Children.Add(b);
                ed.aplicar.Add(() => set(t.Text));
                Fila(et, sp, "");
            }
        }
    }
}
