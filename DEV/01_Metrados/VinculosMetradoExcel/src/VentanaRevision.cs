// Ventana de seguimiento de revisión celda por celda en Excel (VMX 0.6.0), homóloga a la paleta VMTSEC / VMTREV de AutoCAD.
// Funciona de forma 100% independiente de AutoCAD (sin errores ni bloqueos si AutoCAD está cerrado) y guarda los Grupos de
// Revisión dentro del libro (DatosInternos.GruposRevision -> urn:coad:vinculosmetrado:1 + .vmx.json).
// Al marcar un estado, aplica el color oficial de la paleta de metrados a la celda en Excel y permite restaurar con "Quitar marca".
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using VinculosMetrado;
using Excel = Microsoft.Office.Interop.Excel;

namespace VinculosMetradoExcel
{
    public sealed class VentanaRevision : Window
    {
        static VentanaRevision instancia;

        public static void Abrir()
        {
            if (instancia != null && instancia.IsLoaded)
            {
                instancia.CargarLibro();
                instancia.Activate();
                return;
            }
            instancia = new VentanaRevision();
            instancia.Closed += (s, e) => instancia = null;
            instancia.Show();
        }

        public static void RefrescarSiAbierta()
        {
            if (instancia != null && instancia.IsLoaded)
                instancia.Dispatcher.BeginInvoke(new Action(() => instancia?.CargarLibro()));
        }

        // ------------------------------------------------------------------ controles

        readonly ComboBox cbGrupo = new ComboBox { MinWidth = 200 };
        readonly TextBlock tLibro = new TextBlock { FontSize = 11.5, TextTrimming = TextTrimming.CharacterEllipsis };
        readonly TextBlock tResumen = new TextBlock { TextWrapping = TextWrapping.Wrap, FontSize = 11.5, Margin = new Thickness(0, 4, 0, 2) };
        readonly ProgressBar barra = new ProgressBar { Height = 6, Maximum = 1, Margin = new Thickness(0, 2, 0, 6) };
        readonly ComboBox cbVista = new ComboBox { Width = 122 };
        readonly TextBox edBuscar = new TextBox { ToolTip = "Buscar por celda, elemento, columna, valor o comentario" };
        readonly ListBox lista = new ListBox { SelectionMode = SelectionMode.Extended, Margin = new Thickness(0, 4, 0, 4) };
        readonly TextBlock tDetalle = new TextBlock { TextWrapping = TextWrapping.Wrap, FontSize = 11.5, Margin = new Thickness(0, 2, 0, 4) };
        readonly TextBox edComentario = new TextBox { AcceptsReturn = true, TextWrapping = TextWrapping.Wrap, Height = 56, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, ToolTip = "Comentario de revisión (se guarda al pulsar un estado o Solo comentario)" };
        readonly CheckBox ckPintar = new CheckBox { Content = "Cambiar color de celda en Excel", IsChecked = true, Margin = new Thickness(0, 4, 12, 0) };
        readonly CheckBox ckNotaVmt = new CheckBox { Content = "Guardar comentario en Notas VMT", IsChecked = false, Margin = new Thickness(0, 4, 12, 0), ToolTip = "Agrega una entrada en el historial de Notas VMT de la celda al comentar" };
        readonly CheckBox ckCad = new CheckBox { Content = "Encuadrar en AutoCAD (si está conectado)", IsChecked = false, Margin = new Thickness(0, 4, 0, 0), ToolTip = "Opcional y no bloqueante: si AutoCAD no está conectado, no muestra error" };
        readonly TextBlock tPie = new TextBlock { FontSize = 11.5, TextWrapping = TextWrapping.Wrap };

        LibroVmt lv;
        GrupoRevision grupo;
        bool cargando, comentarioEditado;
        int hueco;

        VentanaRevision()
        {
            Title = "Revisión de metrados por grupos — VMX";
            Width = 520; Height = 700; MinWidth = 420; MinHeight = 520;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            Resources.MergedDictionaries.Add(Vmx.Recursos);
            SetResourceReference(BackgroundProperty, "Fondo");
            SetResourceReference(ForegroundProperty, "Texto");
            FontFamily = new FontFamily("Segoe UI Variable Text, Segoe UI");
            FontSize = 12.5;

            var raiz = new DockPanel { Margin = new Thickness(10) };

            // pie de estado
            var pie = new Border { Padding = new Thickness(8, 5, 8, 5), BorderThickness = new Thickness(0, 1, 0, 0), Margin = new Thickness(-10, 6, -10, -10), Child = tPie };
            pie.SetResourceReference(Border.BackgroundProperty, "Superficie");
            pie.SetResourceReference(Border.BorderBrushProperty, "Borde");
            tPie.SetResourceReference(TextBlock.ForegroundProperty, "Texto2");
            DockPanel.SetDock(pie, Dock.Bottom);
            raiz.Children.Add(pie);

            // cabecera y grupo
            var top = new StackPanel();
            tLibro.SetResourceReference(TextBlock.ForegroundProperty, "Texto2");
            top.Children.Add(tLibro);

            var filaGrupo = new DockPanel { Margin = new Thickness(0, 4, 0, 4) };
            var bAct = Btn("↻", "Recargar grupos del libro activo", CargarLibro);
            DockPanel.SetDock(bAct, Dock.Right);
            filaGrupo.Children.Add(bAct);
            cbGrupo.SelectionChanged += (s, e) =>
            {
                if (cargando || !(cbGrupo.SelectedItem is ComboBoxItem it)) return;
                grupo = lv?.Internos.GruposRevision.FirstOrDefault(x => x.Id == (string)it.Tag);
                hueco = 0;
                ActualizarResumenYLista();
            };
            filaGrupo.Children.Add(cbGrupo);
            top.Children.Add(filaGrupo);

            var bGrupos = new WrapPanel { Margin = new Thickness(0, 0, 0, 4) };
            bGrupos.Children.Add(Btn("+ Desde partida", "Crea un grupo de revisión con todas las celdas de la partida activa (detectando sus colores actuales)", () => _ = CrearDesdePartida(), true));
            bGrupos.Children.Add(Btn("+ Desde selección", "Agrega las celdas seleccionadas en Excel al grupo activo (o crea uno nuevo)", () => _ = AgregarDesdeSeleccion()));
            bGrupos.Children.Add(Btn("+ Grupo vacío", "Crea un grupo de revisión nuevo", CrearGrupoVacio));
            bGrupos.Children.Add(Btn("Borrar grupo", "Elimina el grupo de revisión actual", BorrarGrupo));
            bGrupos.Children.Add(Btn("Exportar CSV", "Guarda el avance del grupo en un CSV junto al libro", ExportarCsv));
            top.Children.Add(bGrupos);

            tResumen.SetResourceReference(TextBlock.ForegroundProperty, "Texto2");
            top.Children.Add(tResumen);
            top.Children.Add(barra);

            // filtros
            foreach (var v in MotorRevision.Vistas) cbVista.Items.Add(v);
            cbVista.SelectedIndex = 0;
            cbVista.SelectionChanged += (s, e) => { Listar(); hueco = 0; };
            edBuscar.TextChanged += (s, e) => { Listar(); hueco = 0; };
            var filt = new Grid();
            filt.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(126) });
            filt.ColumnDefinitions.Add(new ColumnDefinition());
            Grid.SetColumn(edBuscar, 1);
            var hBuscar = VistaNotas.ConHint(edBuscar, "Buscar celda, elemento o comentario…");
            hBuscar.Margin = new Thickness(6, 0, 0, 0);
            Grid.SetColumn(hBuscar, 1);
            filt.Children.Add(cbVista);
            filt.Children.Add(hBuscar);
            top.Children.Add(filt);

            DockPanel.SetDock(top, Dock.Top);
            raiz.Children.Add(top);

            // parte inferior: navegación, detalle, comentario y botones de estado
            var bot = new StackPanel();
            var nav = new System.Windows.Controls.Primitives.UniformGrid { Rows = 1, Margin = new Thickness(0, 2, 0, 4) };
            nav.Children.Add(Btn("◀ Anterior", "Celda anterior de la lista", () => Mover(-1)));
            nav.Children.Add(Btn("Siguiente ▶", "Celda siguiente de la lista", () => Mover(1)));
            nav.Children.Add(Btn("Quitar celda", "Quita las celdas seleccionadas de este grupo", QuitarItems));
            bot.Children.Add(nav);

            tDetalle.SetResourceReference(TextBlock.ForegroundProperty, "Texto2");
            bot.Children.Add(tDetalle);
            edComentario.TextChanged += (s, e) => { if (!cargando) comentarioEditado = true; };
            bot.Children.Add(VistaNotas.ConHint(edComentario, "Comentario de la revisión (opcional)…"));

            var opts = new WrapPanel { Margin = new Thickness(0, 2, 0, 4) };
            opts.Children.Add(ckPintar); opts.Children.Add(ckNotaVmt); opts.Children.Add(ckCad);
            bot.Children.Add(opts);

            var estGrid = new System.Windows.Controls.Primitives.UniformGrid { Rows = 2, Columns = 3, Margin = new Thickness(0, 2, 0, 4) };
            var estados = new[]
            {
                (EstadoRevisionMetrado.Aprobada, "✔ Aprobada", "Aprobada — pinta la celda en Verde (#E2EFDA)"),
                (EstadoRevisionMetrado.Directo, "● Directo", "Dato directo del plano — pinta la celda en Azul (#DDEBF7)"),
                (EstadoRevisionMetrado.Supuesto, "◆ Supuesto", "Supuesto / criterio — pinta la celda en Naranja (#FCE4D6)"),
                (EstadoRevisionMetrado.Revisar, "⚑ Revisar", "Pendiente / sin verificar — pinta la celda en Amarillo (#FFEB9C)"),
                (EstadoRevisionMetrado.Alerta, "⚠ Alerta", "Alerta / error / sobrante — pinta la celda en Rojo (#FFC7CE)"),
                (EstadoRevisionMetrado.NoAplica, "— No aplica", "No aplica — pinta la celda en Gris (#D9D9D9)"),
            };
            foreach (var (est, lbl, tip) in estados)
            {
                var eLocal = est;
                var b = new Button
                {
                    Content = lbl, ToolTip = tip, Margin = new Thickness(2), Padding = new Thickness(6, 6, 6, 6),
                    Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString(EstadoRevisionMetrado.HexBoton(eLocal))),
                    Foreground = Brushes.White, FontWeight = FontWeights.SemiBold,
                };
                b.Click += (s, ev) => _ = Marcar(eLocal);
                estGrid.Children.Add(b);
            }
            bot.Children.Add(estGrid);

            var acc2 = new System.Windows.Controls.Primitives.UniformGrid { Rows = 1 };
            acc2.Children.Add(Btn("Solo comentario", "Guarda el comentario sin cambiar el estado ni el color", () => _ = Marcar("Solocomentario")));
            acc2.Children.Add(Btn("Quitar marca (sin color)", "Quita la marca y restaura el color anterior / sin relleno", () => _ = Marcar("Quitar")));
            bot.Children.Add(acc2);

            DockPanel.SetDock(bot, Dock.Bottom);
            raiz.Children.Add(bot);

            // lista central virtualizada
            VirtualizingPanel.SetIsVirtualizing(lista, true);
            lista.HorizontalContentAlignment = HorizontalAlignment.Stretch;
            lista.SelectionChanged += (s, e) => { if (!cargando) { Detalle(); if (lista.SelectedItems.Count == 1) _ = IrACeldaElegida(); } };
            raiz.Children.Add(lista);

            Content = raiz;
            CargarLibro();
        }

        static Button Btn(string txt, string tip, Action acc, bool primario = false)
        {
            var b = new Button { Content = txt, ToolTip = tip, Margin = new Thickness(0, 0, 4, 2), Padding = new Thickness(8, 3, 8, 3) };
            if (primario) b.SetResourceReference(StyleProperty, "Primario");
            b.Click += (s, e) => { try { acc(); } catch (Exception ex) { Registro.Log("VentanaRevision: " + ex); } };
            return b;
        }

        void Pie(string s) => tPie.Text = s;

        public void CargarLibro()
        {
            lv = Vmx.Actual;
            if (lv == null)
            {
                tLibro.Text = "No hay un libro abierto en Excel.";
                cbGrupo.Items.Clear(); lista.Items.Clear(); tResumen.Text = "";
                return;
            }
            tLibro.Text = lv.Wb.Name + (string.IsNullOrEmpty(lv.Hoja) ? "" : " · hoja " + lv.Hoja);
            var idPrev = grupo?.Id;
            var gs = lv.Internos.GruposRevision;
            grupo = gs.FirstOrDefault(x => x.Id == idPrev) ?? gs.FirstOrDefault();

            cargando = true;
            cbGrupo.Items.Clear();
            foreach (var g in gs)
                cbGrupo.Items.Add(new ComboBoxItem { Content = g.Nombre + " (" + g.Items.Count + ")", Tag = g.Id, IsSelected = g.Id == grupo?.Id });
            cargando = false;

            ActualizarResumenYLista();
        }

        void ActualizarResumenYLista()
        {
            if (grupo == null)
            {
                tResumen.Text = "Sin grupos de revisión en este libro. Pulsa «+ Desde partida» o «+ Desde selección» para crear uno.";
                barra.Value = 0;
                lista.Items.Clear();
                Detalle();
                return;
            }
            var r = MotorRevision.Resumir(grupo);
            barra.Value = r.PctCerrado;
            tResumen.Text = r.Total + " celdas · " + r.PorRevisar + " por revisar · "
                + r.Aprobadas + " ✔ · " + r.Directo + " ● · " + r.Supuesto + " ◆ · " + r.Revisar + " ⚑ · " + r.Alerta + " ⚠ · " + r.NoAplica + " — ("
                + r.PctCerrado.ToString("P0", CultureInfo.CurrentCulture) + " cerrado)";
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
                    foreach (var it in MotorRevision.Filtrar(grupo.Items, cbVista.SelectedItem as string, edBuscar.Text))
                    {
                        var sp = new DockPanel();
                        var col = (Color)ColorConverter.ConvertFromString(EstadoRevisionMetrado.HexBoton(it.Estado));
                        var chip = new TextBlock { Text = EstadoRevisionMetrado.Icono(it.Estado), Foreground = new SolidColorBrush(col), FontWeight = FontWeights.Bold, Width = 18, VerticalAlignment = VerticalAlignment.Center };
                        DockPanel.SetDock(chip, Dock.Left);
                        sp.Children.Add(chip);
                        if (!string.IsNullOrEmpty(it.ValorTexto))
                        {
                            var tv = new TextBlock { Text = it.ValorTexto, FontSize = 11.5, Margin = new Thickness(6, 0, 2, 0), VerticalAlignment = VerticalAlignment.Center, Opacity = 0.85 };
                            tv.SetResourceReference(TextBlock.ForegroundProperty, "Texto2");
                            DockPanel.SetDock(tv, Dock.Right);
                            sp.Children.Add(tv);
                        }
                        var tb = new TextBlock { TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center };
                        tb.Inlines.Add(new System.Windows.Documents.Run(it.Etiqueta) { FontWeight = FontWeights.SemiBold });
                        if (!string.IsNullOrEmpty(it.Columna)) tb.Inlines.Add(new System.Windows.Documents.Run(" · " + it.Columna) { Foreground = Tema.B("Texto2") });
                        if (!string.IsNullOrEmpty(it.Elemento)) tb.Inlines.Add(new System.Windows.Documents.Run(" — " + it.Elemento));
                        if (!string.IsNullOrEmpty(it.Comentario)) tb.Inlines.Add(new System.Windows.Documents.Run(" «" + it.Comentario + "»") { FontStyle = FontStyles.Italic });
                        sp.Children.Add(tb);

                        var lbi = new ListBoxItem { Content = sp, Tag = it, Padding = new Thickness(4, 3, 4, 3) };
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
            tDetalle.Text = grupo == null ? "Crea un grupo para comenzar la revisión celda por celda."
                : l.Count == 0 && lista.Items.Count == 0 ? "Ninguna celda cumple el filtro."
                : l.Count == 0 ? lista.Items.Count + " celda(s) en la lista. Elige una o pulsa Siguiente."
                : it == null ? l.Count + " celdas elegidas. El estado y color se aplican a todas."
                : it.Etiqueta + " (" + (string.IsNullOrEmpty(it.Estado) ? "Sin marca" : it.Estado) + ")"
                  + (it.Columna.Length > 0 ? " · " + it.Columna : "")
                  + (it.ValorTexto.Length > 0 ? " · Valor: " + it.ValorTexto : "")
                  + (it.Handles != null && it.Handles.Count > 0 ? " · " + it.Handles.Count + " obj. CAD" : "")
                  + (it.Elemento.Length > 0 ? "\n" + it.Elemento : "");
            cargando = true;
            edComentario.Text = it?.Comentario ?? "";
            comentarioEditado = false;
            cargando = false;
        }

        async Task IrACeldaElegida()
        {
            var l = Elegidos();
            if (lv == null || l.Count != 1) return;
            var it = l[0];
            if (!LibroVmt.ParteDeClave(it.Id, out var hoja, out int f, out int c)) return;
            await Vmx.EnMacro(() =>
            {
                try { Vmx.IrACelda(lv, f, c, hoja); } catch { }
            });
            // Encuadre opcional en AutoCAD, 100% no bloqueante y sin mensajes de error si AutoCAD está cerrado
            if (ckCad.IsChecked == true && LibroVmt.Cad.Conectado)
            {
                var hs = it.Handles != null && it.Handles.Count > 0 ? it.Handles : HandlesDeCelda(it.Id);
                if (hs.Count > 0) try { await LibroVmt.Cad.Ir(hs, Vmx.Pref.SeleccionarAlIr); } catch { }
            }
        }

        List<string> HandlesDeCelda(string clave)
        {
            var hs = new List<string>();
            if (lv == null) return hs;
            foreach (var c in lv.Proyecto.Celdas)
            {
                var kBase = c.Clave.Contains(".") ? c.Clave.Substring(0, c.Clave.LastIndexOf('.')) : c.Clave;
                if (string.Equals(kBase, clave, StringComparison.OrdinalIgnoreCase))
                {
                    if (c.Regla?.Handles != null) hs.AddRange(c.Regla.Handles);
                    if (c.Objetos != null) hs.AddRange(c.Objetos.Select(o => o.Handle));
                }
            }
            return hs.Where(h => !string.IsNullOrWhiteSpace(h)).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        }

        void Mover(int paso)
        {
            if (lista.Items.Count == 0) return;
            int i = lista.SelectedIndex < 0 ? Math.Max(0, Math.Min(lista.Items.Count - 1, paso > 0 ? hueco : hueco - 1)) : Math.Max(0, Math.Min(lista.Items.Count - 1, lista.SelectedIndex + paso));
            if (i == lista.SelectedIndex) { _ = IrACeldaElegida(); return; }
            cargando = true; lista.SelectedItems.Clear(); cargando = false;
            lista.SelectedIndex = i;
            lista.ScrollIntoView(lista.Items[i]);
        }

        async Task Marcar(string accion)
        {
            var l = Elegidos();
            if (lv == null || grupo == null || l.Count == 0) { Pie("Elige una o más celdas de la lista."); return; }
            if (accion == "Solocomentario" && !comentarioEditado) { Pie("Escribe primero el comentario."); return; }
            bool pintar = ckPintar.IsChecked == true;
            bool guardarNota = ckNotaVmt.IsChecked == true;
            string com = comentarioEditado ? edComentario.Text.Trim() : null;
            var wb = lv.Wb;
            var libro = lv;
            var grp = grupo;

            await Vmx.EnMacro(() =>
            {
                foreach (var it in l)
                {
                    if (LibroVmt.ParteDeClave(it.Id, out var hoja, out int f, out int c))
                    {
                        Excel.Range rng = null;
                        try { rng = (Excel.Range)((Excel.Worksheet)wb.Worksheets[hoja]).Cells[f, c]; } catch { }
                        if (rng != null && pintar)
                        {
                            // Guardar color previo la primera vez para poder restaurarlo con Quitar marca
                            if (it.ColorPrevioExcel == null)
                            {
                                try
                                {
                                    int pat = Convert.ToInt32(rng.Interior.Pattern);
                                    it.ColorPrevioExcel = pat == -4142 ? -1 : Convert.ToInt32(rng.Interior.Color);
                                }
                                catch { it.ColorPrevioExcel = -1; }
                            }
                            if (accion == "Quitar")
                            {
                                if (it.ColorPrevioExcel == null || it.ColorPrevioExcel == -1) rng.Interior.Pattern = -4142;
                                else rng.Interior.Color = it.ColorPrevioExcel.Value;
                            }
                            else if (accion != "Solocomentario")
                            {
                                int bgr = EstadoRevisionMetrado.BgrExcel(accion);
                                if (bgr >= 0) rng.Interior.Color = bgr;
                            }
                        }
                    }

                    if (accion == "Quitar") it.QuitarMarca();
                    else if (accion == "Solocomentario") it.Marcar(null, com, Environment.UserName, DateTime.Now, false);
                    else it.Marcar(accion, com, Environment.UserName, DateTime.Now, true);

                    if (guardarNota && !string.IsNullOrWhiteSpace(com))
                    {
                        string tipoNota = accion == EstadoRevisionMetrado.Alerta || accion == EstadoRevisionMetrado.Revisar ? TiposNota.Pendiente
                                        : accion == EstadoRevisionMetrado.Supuesto ? TiposNota.Supuesto : TiposNota.Revision;
                        libro.AgregarNota(it.Id, "Revisión (" + (string.IsNullOrEmpty(it.Estado) ? "Nota" : it.Estado) + ")", tipoNota, com, Environment.UserName);
                    }
                }
                grp.Actualizado = DateTime.Now;
                libro.Guardar();
            });

            Vmx.Panel?.Mostrar();
            ActualizarResumenYLista();
            Pie(l.Count + " celda(s) actualizadas en «" + grupo.Nombre + "».");
        }

        async Task CrearDesdePartida()
        {
            if (lv == null) { Pie("Abre un libro primero."); return; }
            if (!lv.Analizado) lv.Analizar(null);
            PartidaXl p = null;
            await Vmx.EnMacro(() =>
            {
                try
                {
                    var c = Vmx.App.ActiveCell;
                    if (c != null && string.Equals(((Excel.Worksheet)c.Worksheet).Name, lv.Hoja, StringComparison.OrdinalIgnoreCase))
                        p = lv.PartidaDe(c.Row);
                }
                catch { }
            });
            p = p ?? lv.Partidas.FirstOrDefault();
            if (p == null) { Pie("No se detectaron partidas en la hoja. Pulsa «Analizar hoja»."); return; }

            var nombre = PedirTexto("Crear grupo desde partida", "Nombre del grupo de revisión:", p.Codigo + " - " + p.Nombre);
            if (string.IsNullOrWhiteSpace(nombre)) return;

            var nuevo = new GrupoRevision { Nombre = nombre.Trim(), Partida = p.Codigo, Hoja = lv.Hoja };
            var vistos = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            await Vmx.EnMacro(() =>
            {
                Excel.Worksheet ws = null;
                try { ws = (Excel.Worksheet)lv.Wb.Worksheets[lv.Hoja]; } catch { }
                // Agrupar por celda base (sin .sub) para revisar celda por celda
                foreach (var d in lv.DatosDe(p))
                {
                    var clave = d.Hoja + "!" + d.Ref;
                    if (!vistos.Add(clave)) continue;
                    string estadoIni = "";
                    int? colorPrev = null;
                    string valTxt = d.Valor.ToString("0.###", CultureInfo.CurrentCulture);
                    if (ws != null)
                    {
                        try
                        {
                            var rng = (Excel.Range)ws.Cells[d.Fila, d.Col];
                            int pat = Convert.ToInt32(rng.Interior.Pattern);
                            if (pat != -4142)
                            {
                                int bgr = Convert.ToInt32(rng.Interior.Color);
                                colorPrev = bgr;
                                estadoIni = EstadoRevisionMetrado.DesdeBgrExcel(bgr);
                            }
                            else colorPrev = -1;
                        }
                        catch { }
                    }
                    var hs = HandlesDeCelda(clave);
                    var ultNota = lv.Nota(clave)?.Entradas.LastOrDefault();
                    nuevo.Items.Add(new ItemRevision
                    {
                        Id = clave, Etiqueta = d.Ref, Partida = p.Codigo, Elemento = d.Descripcion, Columna = d.Encabezado,
                        ValorTexto = valTxt, Handles = hs, Estado = estadoIni, EstadoInicial = estadoIni,
                        ColorPrevioExcel = colorPrev, Comentario = ultNota?.Titulo ?? "",
                    });
                }
                lv.Internos.GruposRevision.Add(nuevo);
                lv.Guardar();
            });
            grupo = nuevo;
            CargarLibro();
            Pie("Grupo «" + nuevo.Nombre + "» creado con " + nuevo.Items.Count + " celdas.");
        }

        async Task AgregarDesdeSeleccion()
        {
            if (lv == null) { Pie("Abre un libro primero."); return; }
            if (grupo == null)
            {
                var nom = PedirTexto("Nuevo grupo de revisión", "Nombre del grupo:", "Revisión " + DateTime.Now.ToString("dd-MM"));
                if (string.IsNullOrWhiteSpace(nom)) return;
                grupo = new GrupoRevision { Nombre = nom.Trim(), Hoja = lv.Hoja };
                lv.Internos.GruposRevision.Add(grupo);
            }
            int agregadas = 0;
            await Vmx.EnMacro(() =>
            {
                var sel = Vmx.App.Selection as Excel.Range;
                if (sel == null) return;
                var ws = (Excel.Worksheet)sel.Worksheet;
                int lim = 0;
                foreach (Excel.Range area in sel.Areas)
                {
                    foreach (Excel.Range c in area.Cells)
                    {
                        if (++lim > 500) break;
                        string r = RefXl.Ref(c.Row, c.Column);
                        string clave = ws.Name + "!" + r;
                        if (grupo.Item(clave) != null) continue;
                        string est = ""; int colorPrev = -1;
                        try
                        {
                            if (Convert.ToInt32(c.Interior.Pattern) != -4142) { colorPrev = Convert.ToInt32(c.Interior.Color); est = EstadoRevisionMetrado.DesdeBgrExcel(colorPrev); }
                        }
                        catch { }
                        string val = "";
                        try { val = Convert.ToString(c.Text) ?? ""; } catch { }
                        string elem = "";
                        try { elem = Convert.ToString(((Excel.Range)ws.Cells[c.Row, 1]).Text) ?? ""; } catch { }
                        grupo.Items.Add(new ItemRevision
                        {
                            Id = clave, Etiqueta = r, Partida = grupo.Partida, Elemento = elem.Trim(),
                            ValorTexto = val.Trim(), Handles = HandlesDeCelda(clave), Estado = est, EstadoInicial = est, ColorPrevioExcel = colorPrev,
                        });
                        agregadas++;
                    }
                }
                if (agregadas > 0) { grupo.Actualizado = DateTime.Now; lv.Guardar(); }
            });
            CargarLibro();
            Pie(agregadas + " celda(s) agregadas a «" + grupo.Nombre + "».");
        }

        void CrearGrupoVacio()
        {
            if (lv == null) return;
            var nom = PedirTexto("Nuevo grupo de revisión", "Nombre del grupo (ej. 504.A - Subestructura):", "504.A - Revisión");
            if (string.IsNullOrWhiteSpace(nom)) return;
            var nuevo = new GrupoRevision { Nombre = nom.Trim(), Hoja = lv.Hoja };
            Vmx.EnMacro(() => { lv.Internos.GruposRevision.Add(nuevo); lv.Guardar(); });
            grupo = nuevo;
            CargarLibro();
            Pie("Grupo «" + nuevo.Nombre + "» creado.");
        }

        void BorrarGrupo()
        {
            if (lv == null || grupo == null) return;
            if (MessageBox.Show("¿Eliminar el grupo «" + grupo.Nombre + "»? No cambia los colores que ya tienen las celdas.", "VMX", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
            var g = grupo;
            Vmx.EnMacro(() => { lv.Internos.GruposRevision.Remove(g); lv.Guardar(); });
            grupo = null;
            CargarLibro();
            Pie("Grupo eliminado.");
        }

        void QuitarItems()
        {
            var l = Elegidos();
            if (lv == null || grupo == null || l.Count == 0) return;
            var ids = new HashSet<string>(l.Select(x => x.Id), StringComparer.OrdinalIgnoreCase);
            Vmx.EnMacro(() => { grupo.Items.RemoveAll(x => ids.Contains(x.Id)); grupo.Actualizado = DateTime.Now; lv.Guardar(); });
            CargarLibro();
            Pie(l.Count + " celda(s) quitadas del grupo.");
        }

        void ExportarCsv()
        {
            if (lv == null || grupo == null) { Pie("No hay grupo activo."); return; }
            var dir = Path.GetDirectoryName(lv.Ruta);
            if (string.IsNullOrEmpty(dir) || !Directory.Exists(dir)) dir = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
            var sbNom = new StringBuilder();
            foreach (var ch in grupo.Nombre) sbNom.Append(char.IsLetterOrDigit(ch) || ch == '-' || ch == '_' ? ch : '_');
            var ruta = Path.Combine(dir, Path.GetFileNameWithoutExtension(lv.Wb.Name) + "_REV_" + (sbNom.Length > 0 ? sbNom.ToString() : "grupo") + ".csv");
            File.WriteAllText(ruta, MotorRevision.ExportarCsv(grupo, lv.Wb.Name), new UTF8Encoding(true));
            Pie("Exportado a " + Path.GetFileName(ruta));
        }

        string PedirTexto(string titulo, string pregunta, string defecto)
        {
            var dlg = new Window
            {
                Title = titulo, Width = 380, SizeToContent = SizeToContent.Height, Owner = this,
                WindowStartupLocation = WindowStartupLocation.CenterOwner, ResizeMode = ResizeMode.NoResize,
            };
            dlg.Resources.MergedDictionaries.Add(Vmx.Recursos);
            dlg.SetResourceReference(BackgroundProperty, "Fondo");
            dlg.SetResourceReference(ForegroundProperty, "Texto");
            var sp = new StackPanel { Margin = new Thickness(12) };
            sp.Children.Add(new TextBlock { Text = pregunta, Margin = new Thickness(0, 0, 0, 6) });
            var tb = new TextBox { Text = defecto ?? "", Padding = new Thickness(4) };
            sp.Children.Add(tb);
            var bp = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 12, 0, 0) };
            var ok = new Button { Content = "Aceptar", Width = 84, IsDefault = true, Margin = new Thickness(0, 0, 6, 0) };
            ok.SetResourceReference(StyleProperty, "Primario");
            var can = new Button { Content = "Cancelar", Width = 84, IsCancel = true };
            ok.Click += (s, e) => { dlg.DialogResult = true; dlg.Close(); };
            bp.Children.Add(ok); bp.Children.Add(can);
            sp.Children.Add(bp);
            dlg.Content = sp;
            tb.SelectAll(); tb.Focus();
            return dlg.ShowDialog() == true ? tb.Text : null;
        }
    }
}
