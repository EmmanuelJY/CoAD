// Pestaña «Revisión» del panel (MLINK 0.8.0): las celdas por revisar del libro, de todos los grupos o de uno.
// Doble clic o Enter lleva a la celda; «Abrir revisión» abre la ventana completa para marcar estados y escribir notas.
// Como las demás pestañas, solo se llena cuando está a la vista.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using VinculosMetrado;

namespace VinculosMetradoExcel
{
    public sealed class VistaRevisionPanel : UserControl
    {
        public Action<string> Estado = s => { };
        /// <summary>Se contó de nuevo lo que falta revisar (para el título de la pestaña).</summary>
        public Action<int> Cuenta = n => { };

        LibroVmt lv;
        string celdaActual = "";
        bool sucio = true, cargando;

        readonly TextBlock tTitulo = new TextBlock { FontSize = 15, FontWeight = FontWeights.SemiBold };
        readonly TextBlock tResumen = new TextBlock { FontSize = 11.5, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 2, 0, 0) };
        readonly ProgressBar barra = new ProgressBar { Height = 5, Maximum = 1, Margin = new Thickness(0, 6, 0, 0) };
        readonly ComboBox cbGrupo = new ComboBox { ToolTip = "Grupo de revisión" };
        readonly ComboBox cbVista = new ComboBox { Width = 140, Margin = new Thickness(0, 0, 6, 0), ToolTip = "Qué celdas se muestran" };
        readonly ListBox lista = new ListBox { HorizontalContentAlignment = HorizontalAlignment.Stretch, BorderThickness = new Thickness(0) };
        readonly TextBlock vacio = new TextBlock { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(6, 14, 6, 0) };

        public VistaRevisionPanel()
        {
            var raiz = new DockPanel { Margin = new Thickness(10, 6, 10, 8) };
            var cab = new StackPanel();
            var l1 = new DockPanel();
            var bAbrir = VistaNotas.Btn("Abrir revisión", "Ventana completa: estados, notas y grupos", () => VentanaRevision.Abrir(), true);
            bAbrir.Margin = new Thickness(0);
            DockPanel.SetDock(bAbrir, Dock.Right);
            l1.Children.Add(bAbrir);
            tTitulo.Text = "Revisión de celdas";
            l1.Children.Add(tTitulo);
            cab.Children.Add(l1);
            tResumen.SetResourceReference(TextBlock.ForegroundProperty, "Texto2");
            cab.Children.Add(tResumen);
            barra.SetResourceReference(ForegroundProperty, "Ok");
            cab.Children.Add(barra);
            var f = new DockPanel { Margin = new Thickness(0, 8, 0, 0) };
            foreach (var v in RevisionCeldas.Vistas) cbVista.Items.Add(v);
            cbVista.SelectedItem = RevisionCeldas.VistaPorRevisar;
            DockPanel.SetDock(cbVista, Dock.Left);
            f.Children.Add(cbVista);
            f.Children.Add(cbGrupo);
            cab.Children.Add(f);
            DockPanel.SetDock(cab, Dock.Top);
            raiz.Children.Add(cab);

            ScrollViewer.SetHorizontalScrollBarVisibility(lista, ScrollBarVisibility.Disabled);
            VirtualizingPanel.SetIsVirtualizing(lista, true);
            VirtualizingPanel.SetVirtualizationMode(lista, VirtualizationMode.Recycling);
            VirtualizingPanel.SetScrollUnit(lista, ScrollUnit.Pixel);
            lista.ItemTemplate = new DataTemplate { VisualTree = new FrameworkElementFactory(typeof(FilaCeldaUi)) };
            lista.SetResourceReference(BackgroundProperty, "Superficie");
            lista.MouseDoubleClick += (s, e) => Ir();
            lista.KeyDown += (s, e) => { if (e.Key == Key.Enter) { Ir(); e.Handled = true; } };
            lista.ToolTip = "Doble clic o Enter: ir a la celda";
            var marco = new Border { CornerRadius = new CornerRadius(8), BorderThickness = new Thickness(1), Margin = new Thickness(0, 8, 0, 0), Padding = new Thickness(2), Child = lista };
            marco.SetResourceReference(Border.BackgroundProperty, "Superficie");
            marco.SetResourceReference(Border.BorderBrushProperty, "Borde");
            var cont = new Grid();
            cont.Children.Add(marco);
            vacio.SetResourceReference(TextBlock.ForegroundProperty, "Texto2");
            vacio.VerticalAlignment = VerticalAlignment.Top;
            vacio.Margin = new Thickness(12, 20, 12, 0);
            cont.Children.Add(vacio);
            raiz.Children.Add(cont);
            Content = raiz;

            cbVista.SelectionChanged += (s, e) => { if (!cargando) Recargar(); };
            cbGrupo.SelectionChanged += (s, e) => { if (!cargando) Recargar(); };
            IsVisibleChanged += (s, e) => { if (IsVisible && sucio) Recargar(); };
        }

        /// <summary>Lo llama el panel al cambiar de celda o de libro. Solo dibuja si la pestaña está a la vista.</summary>
        public void Cargar(LibroVmt libro, string claveCelda)
        {
            lv = libro; celdaActual = claveCelda ?? "";
            sucio = true;
            if (IsVisible) Recargar();
            else ContarSolo();
        }

        public void MarcarSucio() { sucio = true; if (IsVisible) Recargar(); else ContarSolo(); }

        IEnumerable<ItemRevision> Celdas(string idGrupo)
        {
            var gs = lv?.Internos.GruposRevision ?? new List<GrupoRevision>();
            var items = string.IsNullOrEmpty(idGrupo) ? gs.SelectMany(g => g.Items) : gs.Where(g => g.Id == idGrupo).SelectMany(g => g.Items);
            return items.GroupBy(x => x.Id, StringComparer.OrdinalIgnoreCase).Select(g => g.OrderByDescending(x => x.Fecha ?? DateTime.MinValue).First());   // una celda, una vez
        }

        void ContarSolo()
        {
            try { Cuenta(lv == null ? 0 : Celdas(null).Count(x => !EstadoCelda.Cerrada(x))); } catch { }
        }

        void Recargar()
        {
            sucio = false;
            if (lv == null)
            {
                lista.ItemsSource = null; tResumen.Text = ""; barra.Value = 0;
                vacio.Text = "Abre un libro con grupos de revisión."; vacio.Visibility = Visibility.Visible;
                Cuenta(0);
                return;
            }
            // grupos
            var gs = lv.Internos.GruposRevision;
            var elegido = (cbGrupo.SelectedItem as ComboBoxItem)?.Tag as string ?? "";
            cargando = true;
            cbGrupo.Items.Clear();
            cbGrupo.Items.Add(new ComboBoxItem { Content = "Todos los grupos", Tag = "" });
            foreach (var g in gs) cbGrupo.Items.Add(new ComboBoxItem { Content = (g.Incluye.Count > 0 ? "⊕ " : "") + g.Nombre, Tag = g.Id });
            cbGrupo.SelectedItem = cbGrupo.Items.OfType<ComboBoxItem>().FirstOrDefault(i => (string)i.Tag == elegido) ?? cbGrupo.Items[0];
            cargando = false;
            elegido = (cbGrupo.SelectedItem as ComboBoxItem)?.Tag as string ?? "";

            var todas = Celdas(elegido).ToList();
            var r = RevisionCeldas.Resumir(todas);
            barra.Value = r.PctCerrado;
            Cuenta(string.IsNullOrEmpty(elegido) ? r.PorRevisar : Celdas(null).Count(x => !EstadoCelda.Cerrada(x)));
            tResumen.Text = gs.Count == 0 ? "" : r.Total + " celdas · " + r.PorRevisar + " por revisar"
                + (r.Observada + r.Error > 0 ? " · " + (r.Observada + r.Error) + " observadas" : "")
                + (r.Corregida > 0 ? " · " + r.Corregida + " corregidas" : "")
                + " · " + r.PctCerrado.ToString("P0", CultureInfo.CurrentCulture) + " cerrado";

            var notas = new Dictionary<string, List<EntradaNota>>(StringComparer.OrdinalIgnoreCase);
            foreach (var kv in lv.Internos.Notas)
            {
                var k = VentanaRevision.ClaveBase(kv.Key);
                if (!notas.TryGetValue(k, out var l)) notas[k] = l = new List<EntradaNota>();
                l.AddRange(kv.Value.Entradas);
            }
            var filas = RevisionCeldas.Filtrar(todas, cbVista.SelectedItem as string, null, "", null)
                .OrderBy(x => Orden(x)).ThenBy(x => LibroVmt.ParteDeClave(x.Id, out _, out int fi, out _) ? fi : 0).ThenBy(x => x.Id, StringComparer.OrdinalIgnoreCase)
                .Select(x =>
                {
                    notas.TryGetValue(VentanaRevision.ClaveBase(x.Id), out var l);
                    return new FilaRevision { It = x, Nota = l?.OrderByDescending(e => e.Fecha).FirstOrDefault()?.Titulo ?? "", Notas = l?.Count ?? 0 };
                }).ToList();
            lista.ItemsSource = filas;
            var actual = filas.FirstOrDefault(x => string.Equals(VentanaRevision.ClaveBase(x.It.Id), celdaActual, StringComparison.OrdinalIgnoreCase));
            if (actual != null) { lista.SelectedItem = actual; lista.ScrollIntoView(actual); }
            if (filas.Count == 0)
            {
                vacio.Visibility = Visibility.Visible;
                vacio.Text = gs.Count == 0 ? "Este libro aún no tiene grupos de revisión. Pulsa «Abrir revisión» y crea uno desde una partida."
                           : (cbVista.SelectedItem as string) == RevisionCeldas.VistaPorRevisar ? "✓ No queda nada por revisar en " + (elegido.Length == 0 ? "los grupos" : "este grupo") + "."
                           : "Ninguna celda en ese estado.";
            }
            else vacio.Visibility = Visibility.Collapsed;
        }

        /// <summary>Primero lo que pide acción: errores, observadas, corregidas, por verificar, pendientes.</summary>
        static int Orden(ItemRevision it)
        {
            switch (EstadoCelda.Visible(it))
            {
                case EstadoCelda.Error: return 0;
                case EstadoCelda.Observada: return 1;
                case EstadoCelda.Corregida: return 2;
                case EstadoCelda.PorVerificar: return 3;
                case EstadoCelda.Pendiente: return 4;
                default: return 5;
            }
        }

        void Ir()
        {
            if (lv == null || !(lista.SelectedItem is FilaRevision f)) return;
            if (!LibroVmt.ParteDeClave(f.It.Id, out var hoja, out int fi, out int co)) return;
            try { Vmx.IrACelda(lv, fi, co, hoja); Estado(f.It.Etiqueta + ": " + EstadoCelda.Visible(f.It) + (f.Nota.Length > 0 ? " · " + f.Nota : "")); }
            catch (Exception ex) { Estado("⚠ " + ex.Message); }
        }
    }
}
