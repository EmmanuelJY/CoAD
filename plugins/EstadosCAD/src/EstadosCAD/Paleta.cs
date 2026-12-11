using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Threading;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Application;
using AcCore = Autodesk.AutoCAD.ApplicationServices.Core.Application;

namespace EstadosCAD
{
    /// <summary>Contenido WPF de la paleta ESTADOS.</summary>
    public sealed class Paleta : UserControl
    {
        // ---- vista-modelo de la lista de grupos
        public sealed class GrupoVM
        {
            public string Clave { get; set; }
            public string Nombre { get; set; }
            public string Detalle { get; set; }
            public double Progreso { get; set; }
            public double Opacidad { get; set; }
            public FontStyle Estilo { get; set; }
            public string Marca { get; set; }
            public string Tip { get; set; }
        }

        const int MaxHijos = 400;
        static bool verCerrados;
        bool cargando;

        FrameworkElement raiz;
        ListBox lstGrupos;
        TextBlock txtInfo, txtSel, txtVacio, txtAislado;
        ProgressBar barra;
        RadioButton rbModo3, rbModo2;
        CheckBox chkCerrados, chkColores;
        Button btnCerrar, btnProceso;
        TreeView arbol;
        readonly Dictionary<Estado, (TextBlock nombre, TextBlock cuenta, CheckBox visible, FrameworkElement fila)> filas =
            new Dictionary<Estado, (TextBlock, TextBlock, CheckBox, FrameworkElement)>();

        Document doc;
        Grupo activo;
        Dictionary<ObjectId, Estado> mapaActivo = new Dictionary<ObjectId, Estado>();
        readonly HashSet<Estado> expandidos = new HashSet<Estado>();

        public Paleta()
        {
            AplicarTema();
            raiz = (FrameworkElement)XamlReader.Parse(PaletaXaml.Construir());
            Content = raiz;
            T<Button>("btnNuevo").Click += (s, e) => NuevoGrupo();
            T<Button>("btnRenombrar").Click += (s, e) => Renombrar();
            btnCerrar = T<Button>("btnCerrar"); btnCerrar.Click += (s, e) => CerrarReabrir();
            T<Button>("btnEliminar").Click += (s, e) => Eliminar();
            T<Button>("btnImportar").Click += (s, e) => Plugin.Enviar("_ESTIMPORTAR");
            T<Button>("btnPegar").Click += (s, e) => { Comandos.Param = "PORTAPAPELES"; Plugin.Enviar("_ESTIMPORTAR"); };
            T<Button>("btnExportar").Click += (s, e) => Plugin.Enviar("_ESTEXPORTAR");
            // Los botones actúan al pulsar (ClickMode=Press, en el XAML): si la paleta no está activa,
            // AutoCAD consume el soltar del primer clic al activarla y el botón no respondería.
            lstGrupos = T<ListBox>("lstGrupos");
            lstGrupos.SelectionChanged += (s, e) => { if (!cargando && lstGrupos.SelectedItem is GrupoVM vm) Activar(vm.Clave); };
            lstGrupos.MouseDoubleClick += (s, e) => Renombrar();
            txtInfo = T<TextBlock>("txtInfo");
            txtSel = T<TextBlock>("txtSel");
            txtVacio = T<TextBlock>("txtVacio");
            txtAislado = T<TextBlock>("txtAislado");
            barra = T<ProgressBar>("barra");
            chkCerrados = T<CheckBox>("chkCerrados");
            chkCerrados.IsChecked = verCerrados;
            chkCerrados.Click += (s, e) => { verCerrados = chkCerrados.IsChecked == true; Plugin.MarcarSucio(); };
            rbModo3 = T<RadioButton>("rbModo3"); rbModo2 = T<RadioButton>("rbModo2");
            rbModo3.Click += (s, e) => CambiarModo(3);
            rbModo2.Click += (s, e) => CambiarModo(2);

            T<Button>("btnToDo").Click += (s, e) => Plugin.Enviar("_ESTTODO");
            btnProceso = T<Button>("btnProceso"); btnProceso.Click += (s, e) => Plugin.Enviar("_ESTPROCESO");
            T<Button>("btnCompleto").Click += (s, e) => Plugin.Enviar("_ESTCOMPLETO");
            T<Button>("btnCiclar").Click += (s, e) => Plugin.Enviar("_ESTCICLAR");
            T<Button>("btnQuitar").Click += (s, e) => Plugin.Enviar("_ESTQUITAR");
            T<Button>("btnInfo").Click += (s, e) => Plugin.Enviar("_ESTINFO");

            foreach (var est in Estados.Todos)
            {
                var k = est.ToString();
                var vis = T<CheckBox>("vis" + k);
                var e1 = est;
                vis.Click += (s, e) => { Comandos.Param = k; Plugin.Enviar(vis.IsChecked == true ? "_ESTMOSTRAR" : "_ESTOCULTAR"); };
                T<Button>("sel" + k).Click += (s, e) => { Comandos.Param = k; Plugin.Enviar("_ESTSEL"); };
                T<Button>("ais" + k).Click += (s, e) => { Comandos.Param = k; Plugin.Enviar("_ESTAISLAR"); };
                filas[est] = (T<TextBlock>("nom" + k), T<TextBlock>("cnt" + k), vis, T<FrameworkElement>("fila" + k));
            }
            T<Button>("btnAislarGrupo").Click += (s, e) => { Comandos.Param = "Grupo"; Plugin.Enviar("_ESTAISLAR"); };
            T<Button>("btnSelGrupo").Click += (s, e) => { Comandos.Param = "Grupo"; Plugin.Enviar("_ESTSEL"); };
            T<Button>("btnFinAislar").Click += (s, e) => Plugin.Enviar("_ESTFINAISLAR");
            T<Button>("btnMostrarTodo").Click += (s, e) => Plugin.Enviar("_ESTMOSTRARTODO");
            chkColores = T<CheckBox>("chkColores");
            chkColores.Click += (s, e) => { Comandos.Param = chkColores.IsChecked == true ? "1" : "0"; Plugin.Enviar("_ESTCOLORES"); };

            arbol = T<TreeView>("arbol");
            arbol.MouseDoubleClick += (s, e) =>
            {
                if (arbol.SelectedItem is TreeViewItem it && it.Tag is ObjectId id && !id.IsNull)
                {
                    Comandos.IrA = id;
                    Plugin.Enviar("_ESTIR");
                    e.Handled = true;
                }
            };
        }

        T T<T>(string nombre) where T : class => (T)raiz.FindName(nombre);

        // ======================================================= tema

        public void AplicarTema()
        {
            bool oscuro = true;
            try { oscuro = Convert.ToInt32(AcCore.GetSystemVariable("COLORTHEME")) == 0; } catch { }
            void B(string k, string hex) => Resources[k] = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));
            if (oscuro)
            {
                B("Fondo", "#2B2F36"); B("Panel", "#353A42"); B("Texto", "#E6E8EB"); B("TextoSuave", "#9AA3AE");
                B("Borde", "#4A515C"); B("Boton", "#3C424B"); B("Acento", "#4AA3DF"); B("Seleccion", "#2F5C80");
            }
            else
            {
                B("Fondo", "#F3F3F3"); B("Panel", "#FFFFFF"); B("Texto", "#1F2328"); B("TextoSuave", "#5F6875");
                B("Borde", "#C9CED6"); B("Boton", "#E8EAED"); B("Acento", "#1F7AC2"); B("Seleccion", "#CFE5F7");
            }
            foreach (var e in Estados.Todos) B("C" + e, Estados.Hex(e));
        }

        // ======================================================= refresco

        public void Mostrar(Document d, List<Grupo> grupos, Grupo act, bool hayAislamiento)
        {
            cargando = true;
            try
            {
                doc = d;
                activo = act;
                mapaActivo = act == null ? new Dictionary<ObjectId, Estado>() : Comandos.Mapa(act);
                IsEnabled = d != null;

                var vms = grupos.Where(g => verCerrados || !g.Cerrado || g.Clave == act?.Clave).Select(g => new GrupoVM
                {
                    Clave = g.Clave,
                    Nombre = g.Nombre,
                    Marca = g.Cerrado ? "✔ " : "",
                    Detalle = g.Cuenta(Estado.Complete) + "/" + g.Total,
                    Progreso = g.Progreso * 100,
                    Opacidad = g.Cerrado ? 0.55 : 1,
                    Estilo = g.Cerrado ? FontStyles.Italic : FontStyles.Normal,
                    Tip = (string.IsNullOrEmpty(g.Descripcion) ? "" : g.Descripcion + "\n") +
                          (g.Cerrado ? "Cerrado " + Fecha(g.FechaCierre) : "Abierto") + " · creado " + Fecha(g.Creado),
                }).ToList();
                lstGrupos.ItemsSource = vms;
                lstGrupos.SelectedItem = vms.FirstOrDefault(v => v.Clave == act?.Clave);
                if (lstGrupos.SelectedItem != null) lstGrupos.ScrollIntoView(lstGrupos.SelectedItem);
                int ocultosCerrados = grupos.Count(g => g.Cerrado) - vms.Count(v => v.Marca != "");
                chkCerrados.Content = "Ver cerrados" + (ocultosCerrados > 0 ? " (" + ocultosCerrados + ")" : "");
                txtVacio.Visibility = grupos.Count == 0 ? System.Windows.Visibility.Visible : System.Windows.Visibility.Collapsed;
                txtAislado.Visibility = hayAislamiento ? System.Windows.Visibility.Visible : System.Windows.Visibility.Collapsed;

                bool hay = act != null;
                btnCerrar.Content = act != null && act.Cerrado ? "Reabrir" : "Cerrar";
                btnCerrar.ToolTip = act != null && act.Cerrado ? "Reabrir el grupo para seguir cambiando estados" : "Marcar el grupo como terminado (no admite más cambios)";
                foreach (var n in new[] { "btnRenombrar", "btnCerrar", "btnEliminar", "panelEstados", "panelModo", "panelVista" })
                    T<FrameworkElement>(n).IsEnabled = hay;
                T<FrameworkElement>("panelAsignar").IsEnabled = hay && !act.Cerrado;
                rbModo3.IsChecked = act == null || act.Modo == 3;
                rbModo2.IsChecked = act != null && act.Modo == 2;
                rbModo3.IsEnabled = rbModo2.IsEnabled = hay && !act.Cerrado;
                btnProceso.Visibility = act != null && act.Modo == 2 ? System.Windows.Visibility.Collapsed : System.Windows.Visibility.Visible;
                T<Button>("btnCompleto").Content = act != null && act.Modo == 2 ? "Completed" : "Complete";
                chkColores.IsChecked = Colores.Activo;

                if (act == null) { txtInfo.Text = "Sin grupo activo"; barra.Value = 0; }
                else
                {
                    txtInfo.Text = act.Nombre + (act.Cerrado ? "  ·  CERRADO" : "") + "\n" + act.Total + " elementos · " +
                                   Math.Round(act.Progreso * 100) + " % completado";
                    barra.Value = act.Progreso * 100;
                }
                foreach (var e in Estados.Todos)
                {
                    var f = filas[e];
                    int modo = act?.Modo ?? 3;
                    f.nombre.Text = Estados.Nombre(e, modo);
                    f.cuenta.Text = act == null ? "–" : act.Cuenta(e).ToString();
                    f.visible.IsChecked = act == null || !act.Oculto(e);
                    f.fila.Visibility = e == Estado.Process && modo == 2 && (act == null || act.Cuenta(e) == 0) ? System.Windows.Visibility.Collapsed : System.Windows.Visibility.Visible;
                }
                LlenarArbol();
            }
            finally { cargando = false; }
            SeleccionCambio();
        }

        static string Fecha(double oa) => oa > 0 ? DateTime.FromOADate(oa).ToString("dd/MM/yyyy HH:mm") : "–";

        void LlenarArbol()
        {
            foreach (TreeViewItem it in arbol.Items) if (it.Tag is Estado e0) { if (it.IsExpanded) expandidos.Add(e0); else expandidos.Remove(e0); }
            arbol.Items.Clear();
            if (activo == null) return;
            foreach (var e in Estados.Todos)
            {
                if (e == Estado.Process && activo.Modo == 2 && activo.Cuenta(e) == 0) continue;
                var cab = new StackPanel { Orientation = Orientation.Horizontal };
                cab.Children.Add(new Border { Width = 10, Height = 10, CornerRadius = new CornerRadius(2), Margin = new Thickness(0, 0, 6, 0), Background = (Brush)Resources["C" + e] });
                cab.Children.Add(new TextBlock { Text = Estados.Nombre(e, activo.Modo) + " (" + activo.Cuenta(e) + ")" + (activo.Oculto(e) ? "  · oculto" : "") });
                var nodo = new TreeViewItem { Header = cab, Tag = e };
                var ids = activo.Miembros[(int)e];
                if (ids.Count > 0)
                {
                    nodo.Items.Add(new TreeViewItem { Header = "…" });
                    var e1 = e;
                    nodo.Expanded += (s, a) => { if (ReferenceEquals(a.OriginalSource, nodo)) Poblar(nodo, e1); };
                }
                arbol.Items.Add(nodo);
                if (expandidos.Contains(e) && ids.Count > 0) nodo.IsExpanded = true;
            }
        }

        void Poblar(TreeViewItem nodo, Estado e)
        {
            if (activo == null || doc == null) return;
            nodo.Items.Clear();
            var ids = activo.Miembros[(int)e];
            var db = doc.Database;
            try
            {
                using (var tr = db.TransactionManager.StartOpenCloseTransaction())
                {
                    foreach (var id in ids.Take(MaxHijos))
                    {
                        var ent = tr.GetObject(id, OpenMode.ForRead, false) as Entity;
                        var it = new TreeViewItem { Header = Comandos.Describir(ent), Tag = id, ToolTip = "Doble clic: seleccionar y encuadrar" };
                        if (ent != null && !ent.Visible) it.Opacity = 0.5;
                        nodo.Items.Add(it);
                    }
                    tr.Commit();
                }
            }
            catch (System.Exception ex) { Plugin.Log("poblar: " + ex.Message); }
            if (ids.Count > MaxHijos)
                nodo.Items.Add(new TreeViewItem { Header = "… y " + (ids.Count - MaxHijos) + " más (usa Sel)", IsEnabled = false });
        }

        /// <summary>Resumen de la selección actual respecto al grupo activo.</summary>
        public void SeleccionCambio()
        {
            Dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(() =>
            {
                try
                {
                    var d = AcCore.DocumentManager.MdiActiveDocument;
                    if (d == null || activo == null) { txtSel.Text = ""; return; }
                    var r = d.Editor.SelectImplied();
                    if (r.Status != Autodesk.AutoCAD.EditorInput.PromptStatus.OK || r.Value == null || r.Value.Count == 0)
                    {
                        txtSel.Text = "Sin selección: los botones pedirán designar objetos.";
                        return;
                    }
                    var ids = r.Value.GetObjectIds();
                    int[] c = new int[3]; int sin = 0;
                    foreach (var id in ids) { if (mapaActivo.TryGetValue(id, out var e)) c[(int)e]++; else sin++; }
                    var partes = new List<string>();
                    foreach (var e in Estados.Todos) if (c[(int)e] > 0) partes.Add(c[(int)e] + " " + Estados.Nombre(e, activo.Modo));
                    if (sin > 0) partes.Add(sin + " sin estado");
                    txtSel.Text = "Selección: " + ids.Length + " objeto(s) · " + string.Join(" · ", partes);
                }
                catch { txtSel.Text = ""; }
            }));
        }

        // ======================================================= acciones de grupo (escriben directamente en el DWG)

        bool Editar(Action<Database, Transaction> accion, bool regenerar = false)
        {
            var d = AcCore.DocumentManager.MdiActiveDocument;
            if (d == null) return false;
            if (!string.IsNullOrEmpty(d.CommandInProgress))
            {
                d.Editor.WriteMessage("\nTermina o cancela el comando en curso antes de usar la paleta.");
                return false;
            }
            try
            {
                using (d.LockDocument())
                using (var tr = d.Database.TransactionManager.StartTransaction())
                {
                    accion(d.Database, tr);
                    var g = Almacen.GrupoActivo(d.Database, tr);
                    Colores.ActualizarMapa(d.Database, g);
                    tr.Commit();
                    if (regenerar && Colores.Activo) d.Editor.Regen();
                }
            }
            catch (System.Exception ex)
            {
                d.Editor.WriteMessage("\nEstadosCAD: " + ex.Message);
                Plugin.Log(ex.ToString());
            }
            Plugin.MarcarSucio();
            return true;
        }

        void Activar(string clave)
        {
            if (activo != null && activo.Clave == clave) return;
            Editar((db, tr) => Almacen.SetActivo(db, tr, clave), true);
        }

        void NuevoGrupo()
        {
            var nombre = Entrada.Pedir("Nuevo grupo principal", "Nombre del grupo:", "");
            if (string.IsNullOrWhiteSpace(nombre)) return;
            nombre = ListaGrupos.Limpiar(nombre);
            Editar((db, tr) =>
            {
                if (Almacen.Grupos(db, tr).Any(g => g.Nombre.Equals(nombre, StringComparison.OrdinalIgnoreCase)))
                    throw new InvalidOperationException("Ya existe un grupo llamado \"" + nombre + "\".");
                var g2 = Almacen.Crear(db, tr, nombre, "", activo?.Modo ?? 3);
                Almacen.SetActivo(db, tr, g2.Clave);
            }, true);
        }

        void Renombrar()
        {
            if (activo == null) return;
            var clave = activo.Clave;
            var nombre = Entrada.Pedir("Renombrar grupo", "Nombre del grupo:", activo.Nombre, "Descripción (opcional):", activo.Descripcion, out string desc);
            if (string.IsNullOrWhiteSpace(nombre)) return;
            Editar((db, tr) =>
            {
                var g = Almacen.Grupo(db, tr, clave);
                if (g == null) return;
                g.Nombre = ListaGrupos.Limpiar(nombre);
                g.Descripcion = ListaGrupos.Limpiar(desc ?? "");
                Almacen.Guardar(db, tr, g, false);
            });
        }

        void CerrarReabrir()
        {
            if (activo == null) return;
            var clave = activo.Clave;
            bool cerrar = !activo.Cerrado;
            Editar((db, tr) =>
            {
                var g = Almacen.Grupo(db, tr, clave);
                if (g == null) return;
                g.Cerrado = cerrar;
                g.FechaCierre = cerrar ? DateTime.Now.ToOADate() : 0;
                Almacen.Guardar(db, tr, g, false);
                // al cerrar, se activa el siguiente grupo abierto para seguir trabajando
                if (cerrar)
                {
                    var sig = Almacen.Grupos(db, tr).FirstOrDefault(x => !x.Cerrado && x.Clave != clave);
                    if (sig != null) Almacen.SetActivo(db, tr, sig.Clave);
                }
            }, true);
        }

        void Eliminar()
        {
            if (activo == null) return;
            var r = MessageBox.Show("¿Eliminar el grupo principal \"" + activo.Nombre + "\"?\n\nLos objetos del dibujo NO se borran; solo se pierde su clasificación (" +
                                    activo.Total + " elementos).", "EstadosCAD", MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No);
            if (r != MessageBoxResult.Yes) return;
            var clave = activo.Clave;
            Editar((db, tr) =>
            {
                var g = Almacen.Grupo(db, tr, clave);
                if (g == null) return;
                foreach (var id in g.TodosLosMiembros()) Comandos.AjustarVisible(tr, id, true, false);
                Almacen.Eliminar(db, tr, clave);
            }, true);
        }

        void CambiarModo(int modo)
        {
            if (cargando || activo == null || activo.Modo == modo) return;
            if (modo == 2 && activo.Cuenta(Estado.Process) > 0)
            {
                var r = MessageBox.Show(activo.Cuenta(Estado.Process) + " elemento(s) en Process pasarán a To Do. ¿Continuar?", "EstadosCAD",
                                        MessageBoxButton.YesNo, MessageBoxImage.Question);
                if (r != MessageBoxResult.Yes) { Plugin.MarcarSucio(); return; }
            }
            var clave = activo.Clave;
            Editar((db, tr) =>
            {
                var g = Almacen.Grupo(db, tr, clave);
                if (g == null) return;
                bool procOculto = g.Oculto(Estado.Process);
                Comandos.CambiarModo(g, modo);
                Almacen.Guardar(db, tr, g);
                if (procOculto) foreach (var id in g.Miembros[0]) Comandos.AjustarVisible(tr, id, !g.Oculto(Estado.ToDo), false);
            }, true);
        }


    }
}
