// Paleta VMTSEC: lista de secciones con su estado, filtro, recorrido y marcas. Cada botón lanza un comando, así Ctrl+Z lo deshace.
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
    public sealed class PaletaSecciones : UserControl
    {
        // ------------------------------------------------------------------ paleta acoplable

        static PaletteSet ps;
        static PaletaSecciones panel;
        static bool sucia;

        public static void Mostrar()
        {
            bool nueva = ps == null;
            if (nueva)
            {
                ps = new PaletteSet("MLINK · Secciones", "VMTSEC", new Guid("2D0B9F5E-8C41-4B7B-A3F6-71C5E2D94A18"))
                {
                    Style = PaletteSetStyles.ShowAutoHideButton | PaletteSetStyles.ShowCloseButton | PaletteSetStyles.ShowPropertiesMenu,
                    MinimumSize = new System.Drawing.Size(270, 420), DockEnabled = DockSides.Left | DockSides.Right, KeepFocus = false,
                };
                panel = new PaletaSecciones();
                ps.AddVisual("Secciones", panel);
                var dm = AcCore.DocumentManager;
                foreach (Document d in dm) Enganchar(d);
                dm.DocumentCreated += (s, e) => Enganchar(e.Document);
                dm.DocumentActivated += (s, e) => Refrescar();
                dm.DocumentDestroyed += (s, e) => Refrescar();
                dm.DocumentToBeDestroyed += (s, e) => SoloPartida.Olvidar(e.Document);
                ps.StateChanged += (s, e) => { if (e.NewState == StateEventIndex.Show || e.NewState == StateEventIndex.Hide) Refrescar(); };
                AcCore.SystemVariableChanged += (s, e) => { if (string.Equals(e.Name, "COLORTHEME", StringComparison.OrdinalIgnoreCase)) panel.Tema(); };
            }
            ps.Visible = true;
            // AutoCAD puede abrirla más chica que MinimumSize: con menos alto casi no se ve la lista
            if (nueva)
                try { var t = ps.Size; if (t.Width < 340 || t.Height < 560) ps.Size = new System.Drawing.Size(Math.Max(t.Width, 340), Math.Max(t.Height, 640)); }
                catch (Exception ex) { Plugin.Log("tamaño de la paleta: " + ex.Message); }
            Refrescar();
        }

        // solo se vuelve a leer tras deshacer o tras las rutinas que redibujan secciones; el resto, con ↻
        static void Enganchar(Document d)
        {
            if (d == null) return;
            d.CommandEnded += (s, e) =>
            {
                var c = (e.GlobalCommandName ?? "").ToUpperInvariant();
                if (c == "U" || c == "UNDO" || c == "REDO" || c == "MREDO") { deshecho = true; Refrescar(); }
                else if (SoloPartida.Pendiente) Refrescar();
            };
            d.CommandFailed += (s, e) => { if (SoloPartida.Pendiente) Refrescar(); };
            d.CommandCancelled += (s, e) => { if (SoloPartida.Pendiente) Refrescar(); };
            d.LispEnded += (s, e) => { if (lisp) { lisp = false; Refrescar(); } };
            d.LispWillStart += (s, e) => { var t = (e.FirstLine ?? "").ToUpperInvariant(); lisp = Rutina.Todas.Any(r => t.Contains(r.App)); };
        }
        static bool lisp;
        static bool deshecho;   // U también mueve la vista: se elige en la lista la sección que quedó a la vista

        /// <summary>Vuelve a leer las secciones cuando AutoCAD quede libre.</summary>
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
            if (ps == null) return;
            if (!ps.Visible) { tras = null; Ver(null, ""); return; }   // con la paleta cerrada se ve todo
            var desde = tras; tras = null;
            try
            {
                if (deshecho && SoloPartida.Deshecho(AcCore.DocumentManager.MdiActiveDocument)) panel.QuitarSolo();
                panel.Leer();
                if (deshecho) panel.ElegirVisible();
                else if (desde != null && desde.App == panel.partida) panel.Avanzar(desde.Id);
            }
            catch (Exception ex) { Plugin.Log("paleta de secciones: " + ex.Message); }
            deshecho = false;
        }

        static SeccionLeida tras;   // última sección marcada: desde ella se pasa a la siguiente

        /// <summary>El usuario puso un estado a estas secciones: actualiza la lista y, si está la opción, pasa a la que sigue.</summary>
        internal static void Marcada(List<SeccionLeida> l)
        {
            if (Vigilante.Pref.AvanzarAlMarcar && ps != null && ps.Visible) tras = l.OrderBy(s => s.Id, Comparer<string>.Create(Revisiones.Comparar)).Last();
            Refrescar();
        }

        /// <summary>doc null = vuelve a verse todo en todos los dibujos.</summary>
        static void Ver(Document doc, string app)
        {
            try { if (doc == null) SoloPartida.Quitar(); else SoloPartida.Aplicar(doc, app); } catch (Exception ex) { Plugin.Log("ver solo la revisión: " + ex.Message); }
        }

        /// <summary>Rutina de la revisión elegida en la paleta; "" si no está a la vista.</summary>
        internal static string Partida => ps != null && ps.Visible ? panel.partida : "";

        /// <summary>Elige en la lista una sección que ya se está viendo, sin volver a encuadrarla. Si el filtro no la muestra, no elige ninguna.</summary>
        internal static void Elegir(SeccionLeida s)
        {
            if (ps == null || !ps.Visible) return;
            try { panel.partida = s.App; panel.Leer(); panel.Seleccionar(s); } catch (Exception ex) { Plugin.Log("paleta de secciones: " + ex.Message); }
        }

        static bool Enviar(string comando, ComandosSecciones.Pedido pedido)
        {
            var doc = AcCore.DocumentManager.MdiActiveDocument;
            if (doc == null) return false;
            if (!string.IsNullOrEmpty(doc.CommandInProgress)) { Plugin.Decir("\nTermina o cancela el comando en curso antes de usar la paleta."); return false; }
            ComandosSecciones.Siguiente = pedido;
            try { Autodesk.AutoCAD.Internal.Utils.SetFocusToDwgView(); } catch { }
            doc.SendStringToExecute("_" + comando + " ", true, false, false);
            return true;
        }

        // ------------------------------------------------------------------ contenido

        sealed class Fila
        {
            public SeccionLeida S;
            public string Clave => S.App + "|" + S.Id;
        }

        static readonly string[] Vistas = { "Por revisar", "Pendientes", "Marcadas", "ERROR", "REVISAR", "CONFORME", "NO APLICA", "Todas" };
        readonly TextBlock tResumen = new TextBlock { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(2, 0, 2, 4) };
        readonly TextBlock tDetalle = new TextBlock { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(2, 6, 2, 4) };
        readonly ComboBox cVista = new ComboBox { Margin = new Thickness(2) };
        readonly TextBox tBuscar = new TextBox { Margin = new Thickness(2), Padding = new Thickness(3), ToolTip = "Buscar en progresiva, motivo o comentario. Por ejemplo: via existente" };
        readonly TextBox tComentario = new TextBox { Margin = new Thickness(2), Padding = new Thickness(3), Height = 52, TextWrapping = TextWrapping.Wrap, VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                                                     ToolTip = "Se guarda al pulsar un estado o Solo comentario" };
        readonly ListBox lista = new ListBox { Margin = new Thickness(2), SelectionMode = SelectionMode.Extended };
        List<SeccionLeida> todas = new List<SeccionLeida>();
        Document leido;
        string partida = "";                       // app de la rutina; con varias revisiones en el dibujo se recorre una a la vez
        readonly ComboBox cPartida = new ComboBox { Margin = new Thickness(2), ToolTip = "Revisión que se recorre. La misma progresiva puede tener un recuadro en cada una" };
        bool cargando, comentarioEditado;
        readonly CheckBox oSolo = new CheckBox { Margin = new Thickness(4, 3, 2, 1), ToolTip = "Oculta en el dibujo los recuadros y objetos de las otras revisiones. No los modifica: al quitarla, o al cerrar la paleta, vuelven a verse" };
        readonly CheckBox oAvanzar = new CheckBox { Margin = new Thickness(4, 1, 2, 3), Content = "Pasar a la siguiente al marcar", ToolTip = "Al poner un estado encuadra la sección que sigue en la lista, desde la que acabas de marcar" };
        DateTime pulsado;   // un doble clic en un estado marcaría también la siguiente, sin haberla visto
        int hueco;   // lugar de la sección recién marcada que salió de la lista: desde ahí siguen Anterior y Siguiente

        // las plantillas de Windows ponen fondo celeste al botón pulsado y blanco a la lista desplegable, sin respetar el tema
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

        PaletaSecciones()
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
            tBuscar.SetResourceReference(TextBox.CaretBrushProperty, "Texto");
            tComentario.SetResourceReference(TextBox.CaretBrushProperty, "Texto");
            // sin esto AutoCAD se lleva las teclas a la línea de comandos mientras se escribe en la paleta
            foreach (var t in new[] { tBuscar, tComentario })
            {
                t.GotKeyboardFocus += (s, e) => { if (ps != null) ps.KeepFocus = true; };
                t.LostKeyboardFocus += (s, e) => { if (ps != null) ps.KeepFocus = false; };
            }

            cPartida.SelectionChanged += (s, e) =>
            {
                if (cargando || !(cPartida.SelectedItem is ComboBoxItem it)) return;
                partida = (string)it.Tag;
                cargando = true; lista.SelectedItems.Clear(); cargando = false;
                Leer(); hueco = 0;
            };
            Poner(cPartida, GridLength.Auto);
            Poner(tResumen, GridLength.Auto);
            foreach (var v in Vistas) cVista.Items.Add(v);
            cVista.SelectedIndex = 0;
            cVista.SelectionChanged += (s, e) => { Listar(); hueco = 0; };
            tBuscar.TextChanged += (s, e) => { Listar(); hueco = 0; };
            var filtro = new Grid();
            filtro.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(105) });
            filtro.ColumnDefinitions.Add(new ColumnDefinition());
            Grid.SetColumn(tBuscar, 1);
            filtro.Children.Add(cVista); filtro.Children.Add(tBuscar);
            Poner(filtro, GridLength.Auto);

            foreach (var (o, valor) in new[] { (oSolo, Vigilante.Pref.SoloPartida), (oAvanzar, Vigilante.Pref.AvanzarAlMarcar) })
            {
                o.IsChecked = valor; o.Focusable = false; o.ClickMode = ClickMode.Press;
                o.SetResourceReference(ForegroundProperty, "Texto");
                o.Click += (s, e) =>
                {
                    Vigilante.Pref.SoloPartida = oSolo.IsChecked == true; Vigilante.Pref.AvanzarAlMarcar = oAvanzar.IsChecked == true;
                    Vigilante.Pref.Guardar();
                    if (s == oSolo) Refrescar();
                };
                Poner(o, GridLength.Auto);
            }

            VirtualizingPanel.SetIsVirtualizing(lista, true);
            lista.SelectionChanged += (s, e) => { if (!cargando) { Detalle(); if (lista.SelectedItems.Count == 1) IrA(); } };
            lista.MouseDoubleClick += (s, e) => { if (!cargando && lista.SelectedItems.Count == 1) IrA(); };
            lista.KeyDown += (s, e) => { if (!cargando && e.Key == Key.Enter && lista.SelectedItems.Count == 1) { IrA(); e.Handled = true; } };
            Poner(lista, new GridLength(1, GridUnitType.Star));

            Poner(Botones(("◀ Ant.", () => Mover(-1), "Sección anterior de la lista"), ("◎ Ir", () => IrA(), "Encuadrar la sección elegida (funciona también sobre la misma fila)"), ("Sig. ▶", () => Mover(1), "Sección siguiente de la lista"), ("↻", Refrescar, "Volver a leer el dibujo")), GridLength.Auto);
            Poner(tDetalle, GridLength.Auto);
            tComentario.TextChanged += (s, e) => { if (!cargando) comentarioEditado = true; };
            Poner(tComentario, GridLength.Auto);

            var est = Botones(("Conforme", () => Marcar("Conforme"), "Marca las secciones elegidas como CONFORME"), ("Revisar", () => Marcar("Revisar"), "Marca las secciones elegidas como REVISAR"),
                              ("Error", () => Marcar("Error"), "Marca las secciones elegidas como ERROR"),
                              ("No aplica", () => Marcar("Noaplica"), "Marca las secciones elegidas como NO APLICA: no suman ni entran en el promedio"));
            est.Rows = 2; est.Columns = 2;   // caben también con la paleta angosta
            var colores = new[] { "#2E8B57", "#C9741A", "#C0392B", "#6B7280" };
            for (int i = 0; i < colores.Length; i++)
            {
                var b = (Button)est.Children[i];
                b.Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString(colores[i])); b.Foreground = Brushes.White; b.FontWeight = FontWeights.SemiBold; b.Padding = new Thickness(4, 6, 4, 6);
            }
            Poner(est, GridLength.Auto);
            Poner(Botones(("Solo comentario", () => Marcar("Solocomentario"), "Guarda el comentario sin cambiar el estado"), ("Quitar marca", () => Marcar("Quitar"), "Quita tu marca; el recuadro vuelve al estado calculado")), GridLength.Auto);
            Poner(Botones(("Ver en Excel", VerEnExcel, "Va a la fila de la sección elegida en el reporte abierto en Excel")), GridLength.Auto);
            Poner(Botones(("Marcar en el dibujo", () => Enviar("MLINKSECMARCAR", null), "Haz clic dentro de una sección, o usa la selección actual"), ("Exportar", () => Enviar("MLINKSECEXPORTAR", null), "Guarda <dibujo>_REVISION.csv junto al DWG")), GridLength.Auto);
            Content = g;
        }

        static System.Windows.Controls.Primitives.UniformGrid Botones(params (string texto, Action accion, string ayuda)[] bs)
        {
            var u = new System.Windows.Controls.Primitives.UniformGrid { Rows = 1 };
            foreach (var (texto, accion, ayuda) in bs)
            {
                // al pulsar y no al soltar: AutoCAD consume el soltar del primer clic si la paleta no estaba activa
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
            todas = doc == null ? new List<SeccionLeida>() : Secciones.Leer(doc.Database);
            if (doc != leido)
            {
                // la misma progresiva puede existir en el otro dibujo: no se conserva lo elegido
                cargando = true; lista.SelectedItems.Clear(); cargando = false;
                hueco = 0; leido = doc;
            }
            // también las que solo dejaron marcas: su rutina puede no estar ya en el dibujo
            var apps = Rutina.Todas.Select(r => r.App).Where(a => todas.Any(s => s.App == a)).Concat(todas.Select(s => s.App)).Distinct().ToList();
            if (apps.Count > 0 && !apps.Contains(partida)) partida = apps[0];
            cPartida.Visibility = apps.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
            cargando = true;
            cPartida.Items.Clear();
            foreach (var a in apps) cPartida.Items.Add(new ComboBoxItem { Content = "Revisión: " + Rutina.De(a).Titulo, Tag = a, IsSelected = a == partida });
            cargando = false;
            todas = todas.Where(s => s.App == partida).ToList();
            oSolo.Content = apps.Count == 0 ? "Ver solo la revisión elegida" : "Ver solo " + Rutina.De(partida).Titulo + " en el dibujo";
            if (Vigilante.Pref.SoloPartida && doc != null) Ver(doc, todas.Count > 0 ? partida : ""); else Ver(null, "");
            tResumen.Text = todas.Count == 0
                ? "Este dibujo no tiene recuadros de estado."
                : Path.GetFileNameWithoutExtension(doc.Name) + "\n" + todas.Count + " secciones · " + todas.Count(s => s.Estado == EstadoSeccion.Revisar) + " REVISAR · " + todas.Count(s => s.Estado == EstadoSeccion.Error) +
                  " ERROR\n" + todas.Count(s => s.Marca != null) + " marcadas por ti, " + todas.Count(s => s.Pendiente) + " pendientes de pasar al reporte";
            Listar();
        }

        internal static void MostrarTodo() { if (panel == null) return; panel.QuitarSolo(); Ver(null, ""); }

        void QuitarSolo() { oSolo.IsChecked = false; Vigilante.Pref.SoloPartida = false; Vigilante.Pref.Guardar(); }

        void ElegirVisible() => Seleccionar(Visible());

        /// <summary>La sección que está a la vista; null con la vista alejada.</summary>
        SeccionLeida Visible()
        {
            var ed = AcCore.DocumentManager.MdiActiveDocument?.Editor;
            if (ed == null) return null;
            var (c, ancho) = Acciones.Vista(ed);
            var s = Secciones.EnPunto(todas, c.X, c.Y);
            return s != null && s.X1 - s.X0 > 0.25 * ancho ? s : null;
        }

        /// <summary>Elige y encuadra la primera sección de la lista que sigue a esa.</summary>
        void Avanzar(string id)
        {
            pulsado = DateTime.UtcNow;
            int i = Revisiones.Siguiente(EnLista(), id);
            if (i < 0)
            {
                Seleccionar(null);
                hueco = lista.Items.Count;
                tDetalle.Text = "No hay más secciones después de " + id + " en esta lista." + (lista.Items.Count > 0 ? " ◀ Ant. vuelve a las de antes." : "");
                return;
            }
            Seleccionar(((Fila)((ListBoxItem)lista.Items[i]).Tag).S);
            if (!IrA()) Seleccionar(null);   // sin encuadrarla, el siguiente estado caería en una que no se ve
        }

        List<SeccionLeida> EnLista() => lista.Items.OfType<ListBoxItem>().Select(i => ((Fila)i.Tag).S).ToList();

        void Seleccionar(SeccionLeida s)
        {
            var it = s == null ? null : lista.Items.OfType<ListBoxItem>().FirstOrDefault(i => ((Fila)i.Tag).Clave == s.App + "|" + s.Id);
            cargando = true;
            lista.SelectedItems.Clear();
            if (it != null) { it.IsSelected = true; lista.ScrollIntoView(it); }
            cargando = false;
            Detalle();
        }

        void Listar()
        {
            var antes = new HashSet<string>(lista.SelectedItems.OfType<ListBoxItem>().Select(i => ((Fila)i.Tag).Clave));
            int pos = lista.SelectedIndex;
            cargando = true;
            try
            {
                lista.Items.Clear();
                foreach (var s in Revisiones.Filtrar(todas, cVista.SelectedItem as string, tBuscar.Text))
                {
                    var t = new TextBlock { TextTrimming = TextTrimming.CharacterEllipsis };
                    t.Inlines.Add(new System.Windows.Documents.Run("■ ") { Foreground = s.Estado == EstadoSeccion.Conforme ? Brushes.MediumSeaGreen : s.Estado == EstadoSeccion.Revisar ? Brushes.Orange : s.Estado == EstadoSeccion.NoAplica ? Brushes.Gray : Brushes.Tomato });
                    t.Inlines.Add(new System.Windows.Documents.Run(s.Id) { FontWeight = FontWeights.SemiBold });
                    t.Inlines.Add(new System.Windows.Documents.Run((s.Pendiente ? "  ⚑" : s.Marca != null ? "  ✔" : "") + (s.Aviso.Length > 0 ? "  ⚠" : "") + "  " + (s.Marca != null && s.Marca.Comentario.Length > 0 ? "«" + s.Marca.Comentario + "»" : s.Motivo)));
                    var it = new ListBoxItem { Content = t, Tag = new Fila { S = s }, Padding = new Thickness(3, 2, 3, 2) };
                    it.SetResourceReference(ForegroundProperty, "Texto");
                    lista.Items.Add(it);
                    if (antes.Contains(s.App + "|" + s.Id)) it.IsSelected = true;
                }
                // la sección recién marcada sale de "Por revisar": no se elige otra, porque el dibujo sigue mostrando la anterior
                // y el siguiente estado se aplicaría a una que no se está viendo
                if (lista.SelectedItems.Count == 0 && pos >= 0) hueco = pos;
            }
            finally { cargando = false; }
            Detalle();
        }

        List<SeccionLeida> Elegidas() => lista.SelectedItems.OfType<ListBoxItem>().Select(i => ((Fila)i.Tag).S).ToList();

        void Detalle()
        {
            var l = Elegidas();
            var s = l.Count == 1 ? l[0] : null;
            tDetalle.Text = l.Count == 0 && lista.Items.Count == 0 && todas.Count > 0 ? "Ninguna de las " + todas.Count + " secciones cumple el filtro" + (tBuscar.Text.Trim().Length > 0 ? " «" + tBuscar.Text.Trim() + "»" : "") + "."
                : l.Count == 0 ? lista.Items.Count + " en la lista. Elige una o pulsa Siguiente para verla en el dibujo."
                : s == null ? l.Count + " secciones elegidas. El estado se aplica a todas."
                : s.Id + " · " + s.Estado + (s.Marca != null ? " (calculado: " + s.Calculado + ")" : "") + (Rutina.De(s.App).MideLongitud ? " · L=" + (s.Longitud ?? 0).ToString("0.00") + " m" : "") +
                  (s.Motivo.Length > 0 ? "\n" + s.Motivo : "") + (s.Aviso.Length > 0 ? "\n⚠ " + s.Aviso : "") + (s.Marca != null && s.Marca.Respuesta.Length > 0 ? "\nAtendida: " + s.Marca.Respuesta : "");
            cargando = true;
            tComentario.Text = s?.Marca?.Comentario ?? "";
            comentarioEditado = false;
            cargando = false;
        }

        bool IrA()
        {
            var l = Elegidas();
            return l.Count == 1 && Enviar("MLINKSECIR", new ComandosSecciones.Pedido { Claves = new List<string> { l[0].App + "|" + l[0].Id } });
        }

        void VerEnExcel()
        {
            var l = Elegidas();
            if (l.Count != 1) { tDetalle.Text = "Elige una sola sección de la lista."; return; }
            Enviar("MLINKSECEXCEL", new ComandosSecciones.Pedido { Claves = new List<string> { l[0].App + "|" + l[0].Id } });
        }

        void Mover(int paso)
        {
            if (lista.Items.Count == 0) return;
            if (lista.SelectedIndex < 0 && Visible() is SeccionLeida v)
            {
                // sin nada elegido se sigue desde la sección a la vista
                int k = Revisiones.Siguiente(EnLista(), v.Id);
                hueco = k < 0 ? lista.Items.Count : k;
                if (paso < 0 && hueco > 0 && EnLista()[hueco - 1].Id == v.Id) hueco--;
            }
            int i = lista.SelectedIndex < 0 ? Math.Max(0, Math.Min(lista.Items.Count - 1, paso > 0 ? hueco : hueco - 1)) : Math.Max(0, Math.Min(lista.Items.Count - 1, lista.SelectedIndex + paso));
            if (i == lista.SelectedIndex) { IrA(); return; }
            cargando = true;
            lista.SelectedItems.Clear();
            cargando = false;
            lista.SelectedIndex = i;
            lista.ScrollIntoView(lista.Items[i]);
        }

        void Marcar(string accion)
        {
            if ((DateTime.UtcNow - pulsado).TotalMilliseconds < 500) return;
            var l = Elegidas();
            if (l.Count == 0) { tDetalle.Text = "Elige una o más secciones de la lista, o usa Marcar en el dibujo."; return; }
            if (accion == "Solocomentario" && !comentarioEditado) { tDetalle.Text = "Escribe primero el comentario."; return; }
            if (l.Count > 20 && MessageBox.Show("Se van a marcar " + l.Count + " secciones. ¿Continuar?", "Secciones", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
            pulsado = DateTime.UtcNow;
            Enviar("MLINKSECMARCAR", new ComandosSecciones.Pedido { Accion = accion, Comentario = comentarioEditado ? tComentario.Text : null, Claves = l.Select(s => s.App + "|" + s.Id).ToList() });
        }
    }
}
