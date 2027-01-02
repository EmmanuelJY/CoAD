// Paleta VMTREV: seguimiento de revisión por grupos de elementos de metrado en AutoCAD (homóloga a VMTSEC y a VMX en Excel).
// Totalmente independiente de Excel; guarda los grupos en el diccionario VMT_REVISION_GRUPOS del DWG y colorea
// los elementos en pantalla con DrawableOverrule no destructivo (sin alterar capas ni colores reales del plano).
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.Windows;
using AcCore = Autodesk.AutoCAD.ApplicationServices.Core.Application;

namespace VinculosMetrado
{
    public sealed class PaletaRevision : UserControl
    {
        static PaletteSet ps;
        static PaletaRevision panel;
        static bool sucia;

        internal static string GrupoActivoId => panel?.grupo?.Id ?? "";
        internal static string SeleccionarGrupoId = "";
        internal static bool ColorearActivo => panel == null || panel.ckColorear.IsChecked == true;

        public static void Mostrar()
        {
            bool nueva = ps == null;
            if (nueva)
            {
                ps = new PaletteSet("MLINK · Revisión", "VMTREV", new Guid("9F4C2A11-6B7D-4E83-A1C9-3D5E7F0B2C44"))
                {
                    Style = PaletteSetStyles.ShowAutoHideButton | PaletteSetStyles.ShowCloseButton | PaletteSetStyles.ShowPropertiesMenu,
                    MinimumSize = new System.Drawing.Size(280, 460), DockEnabled = DockSides.Left | DockSides.Right, KeepFocus = false,
                };
                panel = new PaletaRevision();
                ps.AddVisual("Revisión", panel);
                var dm = AcCore.DocumentManager;
                foreach (Document d in dm) Enganchar(d);
                dm.DocumentCreated += (s, e) => Enganchar(e.Document);
                dm.DocumentActivated += (s, e) => Refrescar();
                dm.DocumentDestroyed += (s, e) => Refrescar();
                ps.StateChanged += (s, e) => { if (e.NewState == StateEventIndex.Show) Refrescar(); };
                AcCore.SystemVariableChanged += (s, e) => { if (string.Equals(e.Name, "COLORTHEME", StringComparison.OrdinalIgnoreCase)) panel.Tema(); };
            }
            ps.Visible = true;
            if (nueva)
                try { var t = ps.Size; if (t.Width < 350 || t.Height < 600) ps.Size = new System.Drawing.Size(Math.Max(t.Width, 350), Math.Max(t.Height, 660)); }
                catch (Exception ex) { Plugin.Log("tamaño paleta VMTREV: " + ex.Message); }
            Refrescar();
        }

        static void Enganchar(Document d)
        {
            if (d == null) return;
            d.CommandEnded += (s, e) =>
            {
                var c = (e.GlobalCommandName ?? "").ToUpperInvariant();
                if (c == "U" || c == "UNDO" || c == "REDO" || c == "MREDO") Refrescar();
            };
        }

        public static void Refrescar()
        {
            if (panel == null || sucia) return;
            sucia = true;
            AcCore.Idle += AlReposo;
        }

        static void AlReposo(object s, EventArgs e)
        {
            AcCore.Idle -= AlReposo;
            sucia = false;
            if (ps == null || !ps.Visible) return;
            try { panel.Leer(); } catch (Exception ex) { Plugin.Log("paleta VMTREV: " + ex.Message); }
        }

        static void Enviar(ComandosRevision.Pedido pedido)
        {
            var doc = AcCore.DocumentManager.MdiActiveDocument;
            if (doc == null) return;
            if (!string.IsNullOrEmpty(doc.CommandInProgress)) { Plugin.Decir("\nTermina o cancela el comando en curso antes de usar la paleta de revisión."); return; }
            ComandosRevision.Siguiente = pedido;
            try { Autodesk.AutoCAD.Internal.Utils.SetFocusToDwgView(); } catch { }
            doc.SendStringToExecute("_VMTREVMARCAR ", true, false, false);
        }

        // ------------------------------------------------------------------ UI

        readonly ComboBox cGrupo = new ComboBox { Margin = new Thickness(2), ToolTip = "Grupo de revisión activo (p. ej. 504.A - Subestructura)" };
        readonly TextBlock tResumen = new TextBlock { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(2, 2, 2, 4) };
        readonly CheckBox ckColorear = new CheckBox { Content = "Colorear en dibujo (visual)", IsChecked = true, Margin = new Thickness(2, 0, 2, 4), ToolTip = "Muestra colores de estado sobre los elementos con Overrule, sin alterar capas ni propiedades del DWG" };
        readonly ComboBox cVista = new ComboBox { Margin = new Thickness(2) };
        readonly TextBox tBuscar = new TextBox { Margin = new Thickness(2), Padding = new Thickness(3), ToolTip = "Buscar por etiqueta, elemento, capa o comentario" };
        readonly ListBox lista = new ListBox { Margin = new Thickness(2), SelectionMode = SelectionMode.Extended };
        readonly Border bAvisoOcultos = new Border { Margin = new Thickness(2, 4, 2, 2), Padding = new Thickness(6), CornerRadius = new CornerRadius(3), BorderThickness = new Thickness(1), BorderBrush = new SolidColorBrush(Color.FromRgb(0xD9, 0x7A, 0x06)), Visibility = Visibility.Collapsed };
        readonly TextBlock tAvisoOcultos = new TextBlock { TextWrapping = TextWrapping.Wrap, FontSize = 11.5 };
        readonly Button btnMostrarOcultos = new Button { Content = "Mostrar ocultos / Encender capa", Margin = new Thickness(0, 4, 0, 0), Padding = new Thickness(6, 2, 6, 2), HorizontalAlignment = HorizontalAlignment.Left, Focusable = false };
        List<string> ultimosHandlesOcultos = new List<string>();
        readonly TextBlock tDetalle = new TextBlock { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(2, 6, 2, 4) };
        readonly TextBox tComentario = new TextBox { Margin = new Thickness(2), Padding = new Thickness(3), Height = 52, TextWrapping = TextWrapping.Wrap, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, ToolTip = "Se guarda al pulsar un estado o Solo comentario" };

        List<GrupoRevision> grupos = new List<GrupoRevision>();
        GrupoRevision grupo;
        Document leido;
        bool cargando, comentarioEditado;
        int hueco;

        const string Estilos = @"
<ResourceDictionary xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml'>
  <Style TargetType='Button'>
    <Setter Property='Template'><Setter.Value>
      <ControlTemplate TargetType='Button'>
        <Border x:Name='b' Background='{TemplateBinding Background}' BorderBrush='{TemplateBinding BorderBrush}' BorderThickness='1' CornerRadius='3' Padding='{TemplateBinding Padding}'>
          <ContentPresenter HorizontalAlignment='Center' VerticalAlignment='Center'/>
        </Border>
        <ControlTemplate.Triggers>
          <Trigger Property='IsMouseOver' Value='True'><Setter TargetName='b' Property='BorderBrush' Value='{DynamicResource Texto}'/></Trigger>
          <Trigger Property='IsPressed' Value='True'><Setter TargetName='b' Property='Opacity' Value='0.7'/></Trigger>
        </ControlTemplate.Triggers>
      </ControlTemplate>
    </Setter.Value></Setter>
  </Style>
  <Style TargetType='ComboBoxItem'>
    <Setter Property='Foreground' Value='{DynamicResource Texto}'/>
    <Setter Property='Template'><Setter.Value>
      <ControlTemplate TargetType='ComboBoxItem'>
        <Border x:Name='b' Background='Transparent' Padding='6,3'><ContentPresenter/></Border>
        <ControlTemplate.Triggers>
          <Trigger Property='IsHighlighted' Value='True'><Setter TargetName='b' Property='Background' Value='{DynamicResource Boton}'/></Trigger>
        </ControlTemplate.Triggers>
      </ControlTemplate>
    </Setter.Value></Setter>
  </Style>
  <Style TargetType='ComboBox'>
    <Setter Property='Foreground' Value='{DynamicResource Texto}'/>
    <Setter Property='Template'><Setter.Value>
      <ControlTemplate TargetType='ComboBox'>
        <Grid>
          <ToggleButton Focusable='False' ClickMode='Press' IsChecked='{Binding IsDropDownOpen, Mode=TwoWay, RelativeSource={RelativeSource TemplatedParent}}'>
            <ToggleButton.Template>
              <ControlTemplate TargetType='ToggleButton'>
                <Border Background='{DynamicResource Panel}' BorderBrush='{DynamicResource Borde}' BorderThickness='1' CornerRadius='3'>
                  <Path HorizontalAlignment='Right' VerticalAlignment='Center' Margin='0,0,7,0' Data='M0,0 L4,4 8,0' Stroke='{DynamicResource Texto}'/>
                </Border>
              </ControlTemplate>
            </ToggleButton.Template>
          </ToggleButton>
          <ContentPresenter IsHitTestVisible='False' Content='{TemplateBinding SelectionBoxItem}' Margin='6,3,20,3' VerticalAlignment='Center'/>
          <Popup x:Name='PART_Popup' IsOpen='{TemplateBinding IsDropDownOpen}' Placement='Bottom' AllowsTransparency='True' Focusable='False'>
            <Border Background='{DynamicResource Panel}' BorderBrush='{DynamicResource Borde}' BorderThickness='1' MinWidth='{TemplateBinding ActualWidth}' MaxHeight='{TemplateBinding MaxDropDownHeight}'>
              <ScrollViewer VerticalScrollBarVisibility='Auto'><ItemsPresenter/></ScrollViewer>
            </Border>
          </Popup>
        </Grid>
      </ControlTemplate>
    </Setter.Value></Setter>
  </Style>
</ResourceDictionary>";

        PaletaRevision()
        {
            Resources.MergedDictionaries.Add((ResourceDictionary)System.Windows.Markup.XamlReader.Parse(Estilos));
            Tema();
            var g = new Grid { Margin = new Thickness(6) };
            g.SetResourceReference(BackgroundProperty, "Fondo");
            SetResourceReference(BackgroundProperty, "Fondo");
            SetResourceReference(ForegroundProperty, "Texto");
            void Poner(UIElement u, GridLength alto) { g.RowDefinitions.Add(new RowDefinition { Height = alto }); Grid.SetRow(u, g.RowDefinitions.Count - 1); g.Children.Add(u); }

            foreach (var c in new Control[] { tBuscar, tComentario, lista })
            {
                c.SetResourceReference(BackgroundProperty, "Panel"); c.SetResourceReference(ForegroundProperty, "Texto"); c.SetResourceReference(BorderBrushProperty, "Borde");
            }
            ckColorear.SetResourceReference(ForegroundProperty, "Texto");
            tBuscar.SetResourceReference(TextBox.CaretBrushProperty, "Texto");
            tComentario.SetResourceReference(TextBox.CaretBrushProperty, "Texto");
            foreach (var t in new[] { tBuscar, tComentario })
            {
                t.GotKeyboardFocus += (s, e) => { if (ps != null) ps.KeepFocus = true; };
                t.LostKeyboardFocus += (s, e) => { if (ps != null) ps.KeepFocus = false; };
            }

            cGrupo.SelectionChanged += (s, e) =>
            {
                if (cargando || !(cGrupo.SelectedItem is ComboBoxItem it)) return;
                grupo = grupos.FirstOrDefault(x => x.Id == (string)it.Tag);
                SeleccionarGrupoId = grupo?.Id ?? "";
                AplicarColores();
                ActualizarResumenYLista();
                hueco = 0;
            };
            Poner(cGrupo, GridLength.Auto);
            Poner(Botones(
                ("+ Grupo", NuevoGrupo, "Crear un nuevo grupo de revisión (p. ej. 504.A - Subestructura)"),
                ("+ Designar", () => Enviar(new ComandosRevision.Pedido { Accion = "Agregar", GrupoId = grupo?.Id }), "Agrega la selección como un elemento del grupo"),
                ("+ 1 c/u", () => Enviar(new ComandosRevision.Pedido { Accion = "AgregarUnoPorUno", GrupoId = grupo?.Id }), "Agrega cada objeto designado como elemento independiente"),
                ("Borrar grp", BorrarGrupo, "Elimina el grupo de revisión actual")), GridLength.Auto);

            Poner(tResumen, GridLength.Auto);
            ckColorear.Click += (s, e) => AplicarColores();
            Poner(ckColorear, GridLength.Auto);

            foreach (var v in MotorRevision.Vistas) cVista.Items.Add(v);
            cVista.SelectedIndex = 0;
            cVista.SelectionChanged += (s, e) => { Listar(); hueco = 0; };
            tBuscar.TextChanged += (s, e) => { Listar(); hueco = 0; };
            var filtro = new Grid();
            filtro.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(110) });
            filtro.ColumnDefinitions.Add(new ColumnDefinition());
            Grid.SetColumn(tBuscar, 1);
            filtro.Children.Add(cVista); filtro.Children.Add(tBuscar);
            Poner(filtro, GridLength.Auto);

            VirtualizingPanel.SetIsVirtualizing(lista, true);
            lista.SelectionChanged += (s, e) => { if (!cargando) { OcultarAvisoIr(); Detalle(); if (lista.SelectedItems.Count == 1) IrA(); } };
            // Doble clic y Enter siempre encuadran aunque la fila ya estuviera seleccionada
            lista.MouseDoubleClick += (s, e) => { if (!cargando && lista.SelectedItems.Count >= 1) IrA(); };
            lista.KeyDown += (s, e) => { if (!cargando && e.Key == Key.Enter && lista.SelectedItems.Count >= 1) { IrA(); e.Handled = true; } };
            Poner(lista, new GridLength(1, GridUnitType.Star));

            var spAv = new StackPanel();
            spAv.Children.Add(tAvisoOcultos);
            btnMostrarOcultos.SetResourceReference(BackgroundProperty, "Boton");
            btnMostrarOcultos.SetResourceReference(ForegroundProperty, "Texto");
            btnMostrarOcultos.SetResourceReference(BorderBrushProperty, "Borde");
            btnMostrarOcultos.Click += (s, e) =>
            {
                if (ultimosHandlesOcultos.Count > 0)
                    Enviar(new ComandosRevision.Pedido { Accion = "Ir", Handles = ultimosHandlesOcultos.ToList(), MostrarOcultos = true });
            };
            spAv.Children.Add(btnMostrarOcultos);
            bAvisoOcultos.Child = spAv;
            bAvisoOcultos.SetResourceReference(BackgroundProperty, "Panel");
            Poner(bAvisoOcultos, GridLength.Auto);

            Poner(Botones(
                ("◀ Ant.", () => Mover(-1), "Elemento anterior"),
                ("◎ Ir", IrA, "Encuadrar y seleccionar el elemento elegido (funciona también sobre la misma fila)"),
                ("Sig. ▶", () => Mover(1), "Elemento siguiente"),
                ("↻", Refrescar, "Volver a leer el dibujo")), GridLength.Auto);
            Poner(tDetalle, GridLength.Auto);
            tComentario.TextChanged += (s, e) => { if (!cargando) comentarioEditado = true; };
            Poner(tComentario, GridLength.Auto);

            // 6 estados de la paleta oficial (3x2)
            var est = Botones(
                ("✔ Aprobada", () => Marcar(EstadoRevisionMetrado.Aprobada), "Aprobada (Verde)"),
                ("● Directo", () => Marcar(EstadoRevisionMetrado.Directo), "Dato directo del plano (Azul)"),
                ("◆ Supuesto", () => Marcar(EstadoRevisionMetrado.Supuesto), "Supuesto / criterio adoptado (Naranja)"),
                ("⚑ Revisar", () => Marcar(EstadoRevisionMetrado.Revisar), "Pendiente / sin verificar (Amarillo)"),
                ("⚠ Alerta", () => Marcar(EstadoRevisionMetrado.Alerta), "Alerta / error / sobrante (Rojo)"),
                ("— No aplica", () => Marcar(EstadoRevisionMetrado.NoAplica), "No aplica (Gris)"));
            est.Rows = 2; est.Columns = 3;
            var estadosOrden = new[] { EstadoRevisionMetrado.Aprobada, EstadoRevisionMetrado.Directo, EstadoRevisionMetrado.Supuesto, EstadoRevisionMetrado.Revisar, EstadoRevisionMetrado.Alerta, EstadoRevisionMetrado.NoAplica };
            for (int i = 0; i < estadosOrden.Length; i++)
            {
                var b = (Button)est.Children[i];
                b.Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString(EstadoRevisionMetrado.HexBoton(estadosOrden[i])));
                b.Foreground = Brushes.White; b.FontWeight = FontWeights.SemiBold; b.Padding = new Thickness(3, 5, 3, 5);
            }
            Poner(est, GridLength.Auto);
            Poner(Botones(
                ("Solo comentario", () => Marcar("Solocomentario"), "Guarda el comentario sin cambiar el estado"),
                ("Quitar marca", () => Marcar("Quitar"), "Quita estado y comentario")), GridLength.Auto);
            Poner(Botones(
                ("Quitar ítem", QuitarItem, "Quita el elemento seleccionado del grupo"),
                ("Importar Excel", () => Enviar(new ComandosRevision.Pedido { Accion = "ImportarExcel", GrupoId = grupo?.Id }), "Importa los objetos vinculados desde Excel (si está abierto)"),
                ("Exportar CSV", () => Enviar(new ComandosRevision.Pedido { Accion = "Exportar", GrupoId = grupo?.Id }), "Guarda <dibujo>_REV_<grupo>.csv")), GridLength.Auto);
            Content = g;
        }

        static System.Windows.Controls.Primitives.UniformGrid Botones(params (string texto, Action accion, string ayuda)[] bs)
        {
            var u = new System.Windows.Controls.Primitives.UniformGrid { Rows = 1 };
            foreach (var (texto, accion, ayuda) in bs)
            {
                var b = new Button { Content = texto, ToolTip = ayuda, Margin = new Thickness(2), Padding = new Thickness(4, 3, 4, 3), ClickMode = ClickMode.Press, Focusable = false };
                b.SetResourceReference(BackgroundProperty, "Boton"); b.SetResourceReference(ForegroundProperty, "Texto"); b.SetResourceReference(BorderBrushProperty, "Borde");
                b.Click += (s, e) => accion();
                u.Children.Add(b);
            }
            return u;
        }

        void Tema()
        {
            bool oscuro = true;
            try { oscuro = Convert.ToInt32(AcCore.GetSystemVariable("COLORTHEME")) == 0; } catch { }
            void B(string k, string osc, string cla) => Resources[k] = new SolidColorBrush((Color)ColorConverter.ConvertFromString(oscuro ? osc : cla));
            B("Fondo", "#2B2F36", "#F3F3F3"); B("Panel", "#353A42", "#FFFFFF"); B("Texto", "#E6E8EB", "#1F2328"); B("Borde", "#4A515C", "#C9CED6"); B("Boton", "#3C424B", "#E8EAED");
        }

        void Leer()
        {
            var doc = AcCore.DocumentManager.MdiActiveDocument;
            grupos = doc == null ? new List<GrupoRevision>() : RevisionElementos.Leer(doc.Database);
            if (doc != leido) { cargando = true; lista.SelectedItems.Clear(); cargando = false; hueco = 0; leido = doc; }

            var idObj = !string.IsNullOrEmpty(SeleccionarGrupoId) ? SeleccionarGrupoId : (grupo?.Id ?? "");
            grupo = grupos.FirstOrDefault(x => x.Id == idObj) ?? grupos.FirstOrDefault();
            SeleccionarGrupoId = grupo?.Id ?? "";

            cargando = true;
            cGrupo.Items.Clear();
            foreach (var gr in grupos)
                cGrupo.Items.Add(new ComboBoxItem { Content = gr.Nombre + " (" + (gr.Items?.Count ?? 0) + ")", Tag = gr.Id, IsSelected = gr.Id == grupo?.Id });
            cargando = false;

            AplicarColores();
            ActualizarResumenYLista();
        }

        void AplicarColores()
        {
            var doc = AcCore.DocumentManager.MdiActiveDocument;
            if (doc != null) RevisionElementos.AplicarColores(doc.Database, grupo, ckColorear.IsChecked == true);
        }

        void ActualizarResumenYLista()
        {
            var doc = AcCore.DocumentManager.MdiActiveDocument;
            if (doc == null) { tResumen.Text = "No hay dibujo abierto."; lista.Items.Clear(); return; }
            if (grupo == null)
            {
                tResumen.Text = Path.GetFileNameWithoutExtension(doc.Name) + "\nSin grupos de revisión. Pulsa «+ Grupo» o «+ Designar».";
                lista.Items.Clear();
                Detalle();
                return;
            }
            var r = MotorRevision.Resumir(grupo);
            tResumen.Text = Path.GetFileNameWithoutExtension(doc.Name) + " · " + grupo.Nombre + "\n"
                + r.Total + " ítems · " + r.Aprobadas + " ✔ · " + r.Directo + " ● · " + r.Supuesto + " ◆ · " + r.Revisar + " ⚑ · " + r.Alerta + " ⚠"
                + " (" + r.PctCerrado.ToString("P0") + " cerrado)";
            Listar();
        }

        void Listar()
        {
            var antes = new HashSet<string>(lista.SelectedItems.OfType<ListBoxItem>().Select(i => ((ItemRevision)i.Tag).Id));
            int pos = lista.SelectedIndex;
            cargando = true;
            try
            {
                lista.Items.Clear();
                if (grupo != null)
                {
                    foreach (var it in MotorRevision.Filtrar(grupo.Items, cVista.SelectedItem as string, tBuscar.Text))
                    {
                        var t = new TextBlock { TextTrimming = TextTrimming.CharacterEllipsis };
                        var col = (Color)ColorConverter.ConvertFromString(EstadoRevisionMetrado.HexBoton(it.Estado));
                        t.Inlines.Add(new System.Windows.Documents.Run(EstadoRevisionMetrado.Icono(it.Estado) + " ") { Foreground = new SolidColorBrush(col), FontWeight = FontWeights.Bold });
                        t.Inlines.Add(new System.Windows.Documents.Run(it.Etiqueta) { FontWeight = FontWeights.SemiBold });
                        var extra = (it.ValorTexto.Length > 0 ? " [" + it.ValorTexto + "]" : "") + (it.Comentario.Length > 0 ? " «" + it.Comentario + "»" : (it.Elemento.Length > 0 ? " · " + it.Elemento : ""));
                        if (extra.Length > 0) t.Inlines.Add(new System.Windows.Documents.Run(extra));
                        var lbi = new ListBoxItem { Content = t, Tag = it, Padding = new Thickness(3, 2, 3, 2) };
                        lbi.SetResourceReference(ForegroundProperty, "Texto");
                        lista.Items.Add(lbi);
                        if (antes.Contains(it.Id)) lbi.IsSelected = true;
                    }
                }
                if (lista.SelectedItems.Count == 0 && pos >= 0) hueco = pos;
            }
            finally { cargando = false; }
            Detalle();
        }

        List<ItemRevision> Elegidos() => lista.SelectedItems.OfType<ListBoxItem>().Select(i => (ItemRevision)i.Tag).ToList();

        void Detalle()
        {
            var l = Elegidos();
            var it = l.Count == 1 ? l[0] : null;
            tDetalle.Text = grupo == null ? "Crea un grupo y designa los elementos a revisar."
                : l.Count == 0 && lista.Items.Count == 0 ? "Ningún elemento cumple el filtro."
                : l.Count == 0 ? lista.Items.Count + " en la lista. Elige uno o pulsa Siguiente."
                : it == null ? l.Count + " elementos elegidos. El estado se aplica a todos."
                : it.Etiqueta + " · " + (it.Estado.Length == 0 ? "Sin marca" : it.Estado)
                  + (it.Handles != null ? " · " + it.Handles.Count + " obj." : "")
                  + (it.ValorTexto.Length > 0 ? " · " + it.ValorTexto : "")
                  + (it.Elemento.Length > 0 ? "\n" + it.Elemento : "");
            cargando = true;
            tComentario.Text = it?.Comentario ?? "";
            comentarioEditado = false;
            cargando = false;
        }

        internal static void MostrarAvisoIr(ResultadoIr r, List<string> handles)
        {
            if (panel == null) return;
            panel.Dispatcher.BeginInvoke(new Action(() =>
            {
                if (r == null || (r.Ok && !r.HayOcultos && r.Faltan == 0))
                {
                    panel.OcultarAvisoIr();
                    return;
                }
                panel.tAvisoOcultos.Text = "⚠ " + (!string.IsNullOrEmpty(r.Advertencia) ? r.Advertencia : r.Mensaje);
                panel.ultimosHandlesOcultos = handles?.ToList() ?? new List<string>();
                panel.btnMostrarOcultos.Visibility = r.HayOcultos ? Visibility.Visible : Visibility.Collapsed;
                panel.bAvisoOcultos.Visibility = Visibility.Visible;
            }));
        }

        void OcultarAvisoIr()
        {
            bAvisoOcultos.Visibility = Visibility.Collapsed;
            ultimosHandlesOcultos.Clear();
        }

        void IrA()
        {
            var l = Elegidos();
            var hs = l.Where(x => x.Handles != null).SelectMany(x => x.Handles).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            if (hs.Count > 0)
                Enviar(new ComandosRevision.Pedido { Accion = "Ir", Handles = hs });
        }

        void Mover(int paso)
        {
            if (lista.Items.Count == 0) return;
            int i = lista.SelectedIndex < 0 ? Math.Max(0, Math.Min(lista.Items.Count - 1, paso > 0 ? hueco : hueco - 1)) : Math.Max(0, Math.Min(lista.Items.Count - 1, lista.SelectedIndex + paso));
            if (i == lista.SelectedIndex) { IrA(); return; }
            cargando = true; lista.SelectedItems.Clear(); cargando = false;
            lista.SelectedIndex = i;
            lista.ScrollIntoView(lista.Items[i]);
        }

        void Marcar(string estado)
        {
            var l = Elegidos();
            if (l.Count == 0) { tDetalle.Text = "Elige uno o más elementos de la lista."; return; }
            if (estado == "Solocomentario" && !comentarioEditado) { tDetalle.Text = "Escribe primero el comentario."; return; }
            Enviar(new ComandosRevision.Pedido
            {
                Accion = "Marcar", GrupoId = grupo?.Id, Estado = estado,
                Comentario = comentarioEditado ? tComentario.Text : null,
                ItemIds = l.Select(x => x.Id).ToList(),
            });
        }

        void QuitarItem()
        {
            var l = Elegidos();
            if (l.Count == 0) return;
            Enviar(new ComandosRevision.Pedido { Accion = "QuitarItem", GrupoId = grupo?.Id, ItemIds = l.Select(x => x.Id).ToList() });
        }

        void NuevoGrupo()
        {
            var dlg = new System.Windows.Window
            {
                Title = "Nuevo grupo de revisión", Width = 340, SizeToContent = SizeToContent.Height,
                WindowStartupLocation = WindowStartupLocation.CenterScreen, ResizeMode = ResizeMode.NoResize,
                Background = (Brush)Resources["Fondo"], Foreground = (Brush)Resources["Texto"],
            };
            var sp = new StackPanel { Margin = new Thickness(12) };
            sp.Children.Add(new TextBlock { Text = "Nombre del grupo (ej. 504.A - Subestructura):", Margin = new Thickness(0, 0, 0, 4) });
            var tbNom = new TextBox { Padding = new Thickness(4), Text = "504.A - Revisión" };
            sp.Children.Add(tbNom);
            sp.Children.Add(new TextBlock { Text = "Código de partida (opcional):", Margin = new Thickness(0, 8, 0, 4) });
            var tbPar = new TextBox { Padding = new Thickness(4), Text = "504.A" };
            sp.Children.Add(tbPar);
            var bp = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 12, 0, 0) };
            var ok = new Button { Content = "Crear", Width = 80, Padding = new Thickness(6, 4, 6, 4), IsDefault = true, Margin = new Thickness(0, 0, 6, 0) };
            var can = new Button { Content = "Cancelar", Width = 80, Padding = new Thickness(6, 4, 6, 4), IsCancel = true };
            ok.Click += (s, e) => { dlg.DialogResult = true; dlg.Close(); };
            bp.Children.Add(ok); bp.Children.Add(can);
            sp.Children.Add(bp);
            dlg.Content = sp;
            tbNom.SelectAll(); tbNom.Focus();
            if (dlg.ShowDialog() == true && !string.IsNullOrWhiteSpace(tbNom.Text))
                Enviar(new ComandosRevision.Pedido { Accion = "CrearGrupo", Nombre = tbNom.Text.Trim(), Partida = tbPar.Text.Trim() });
        }

        void BorrarGrupo()
        {
            if (grupo == null) return;
            if (MessageBox.Show("¿Eliminar el grupo «" + grupo.Nombre + "» y sus " + grupo.Items.Count + " elementos?", "Revisión VMT", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
            Enviar(new ComandosRevision.Pedido { Accion = "BorrarGrupo", GrupoId = grupo.Id });
        }
    }
}
