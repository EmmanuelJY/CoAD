// Pestaña "CoAD" de la cinta con el panel "Exportar datos". Se vuelve a crear al cambiar de espacio de trabajo.
// La pestaña tiene un Id fijo (COAD_TAB) para que otros plugins CoAD agreguen sus paneles a la misma pestaña.
using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Autodesk.Windows;
using AcCore = Autodesk.AutoCAD.ApplicationServices.Core.Application;

namespace ExportarDatos
{
    public static class Cinta
    {
        public const string IdPestana = "COAD_TAB";
        const string IdPanel = "COAD_EXD_PANEL";
        const string IdPanelRapido = "COAD_EXD_RAPIDO";

        // Panel "Ejecución rápida": plantilla, modo, formato y opciones básicas, como el panel de cotas de Anotar
        static RibbonCombo cboPlantillas, cboModo, cboFormato;
        static RibbonToggleButton tglVista, tglAbrir, tglAcciones;
        static bool sincronizando;
        static bool suscrito;

        public static void Iniciar()
        {
            if (ComponentManager.Ribbon != null) Crear();
            else ComponentManager.ItemInitialized += AlIniciar;
            AcCore.SystemVariableChanged += (s, e) =>
            {
                if (string.Equals(e.Name, "WSCURRENT", StringComparison.OrdinalIgnoreCase)) try { Crear(); } catch { }
            };
        }

        static void AlIniciar(object s, RibbonItemEventArgs e)
        {
            if (ComponentManager.Ribbon == null) return;
            ComponentManager.ItemInitialized -= AlIniciar;
            try { Crear(); } catch { }
        }

        public static void Crear()
        {
            var cinta = ComponentManager.Ribbon;
            if (cinta == null) return;
            var tab = cinta.Tabs.FirstOrDefault(t => t.Id == IdPestana);
            if (tab == null)
            {
                tab = new RibbonTab { Title = "CoAD", Id = IdPestana };
                cinta.Tabs.Add(tab);
            }
            var viejo = tab.Panels.FirstOrDefault(p => p.Source?.Id == IdPanel);
            if (viejo != null) tab.Panels.Remove(viejo);

            var src = new RibbonPanelSource { Title = "Exportar datos", Id = IdPanel };
            src.Items.Add(Boton("Exportar\ndatos", "EXD", "Abre la ventana de ExportarDatos: plantillas, columnas, filtros, acciones y salida.", Icono("EXD", Color.FromRgb(0x1F, 0x6F, 0xB2)), true));
            var col = new RibbonRowPanel();
            col.Items.Add(Boton("Por lotes", "EXDLOTES", "Cada selección + Enter es una fila. Enter sin designar termina y exporta.", Icono("L", Color.FromRgb(0x2E, 0x8B, 0x57)), false));
            col.Items.Add(new RibbonRowBreak());
            col.Items.Add(Boton("Conjunto", "EXDCONJUNTO", "Exporta una sola selección (Enter = todo el espacio actual).", Icono("C", Color.FromRgb(0xC0, 0x7A, 0x12)), false));
            col.Items.Add(new RibbonRowBreak());
            col.Items.Add(Boton("Último resultado", "EXDULTIMO", "Muestra el último resultado para copiarlo o guardarlo en otro formato.", Icono("≡", Color.FromRgb(0x6A, 0x5A, 0xCD)), false));
            src.Items.Add(col);
            var col2 = new RibbonRowPanel();
            col2.Items.Add(Boton("Plantilla", "EXDPLANTILLA", "Cambia la plantilla activa desde la línea de comandos.", Icono("P", Color.FromRgb(0x55, 0x65, 0x75)), false));
            col2.Items.Add(new RibbonRowBreak());
            col2.Items.Add(Boton("Diagnóstico", "EXDDIAG", "Explica cuántos objetos cumplen cada regla de cada columna.", Icono("?", Color.FromRgb(0xB2, 0x3A, 0x3A)), false));
            col2.Items.Add(new RibbonRowBreak());
            col2.Items.Add(Boton("Ayuda", "EXDAYUDA", "Lista de comandos y funciones LISP.", Icono("i", Color.FromRgb(0x55, 0x65, 0x75)), false));
            src.Items.Add(col2);
            tab.Panels.Add(new RibbonPanel { Source = src });

            var vr = tab.Panels.FirstOrDefault(p => p.Source?.Id == IdPanelRapido);
            if (vr != null) tab.Panels.Remove(vr);
            tab.Panels.Add(new RibbonPanel { Source = PanelRapido() });
            if (!suscrito) { Estado.Cambio += Sincronizar; suscrito = true; }
            Sincronizar();
        }

        static RibbonPanelSource PanelRapido()
        {
            var src = new RibbonPanelSource { Title = "Ejecución rápida", Id = IdPanelRapido };
            src.Items.Add(Boton("Ejecutar", "EXDEXPORTAR", "Exporta con la plantilla, el modo y el formato elegidos en este panel.", Icono("▶", Color.FromRgb(0x1F, 0x6F, 0xB2)), true));

            cboPlantillas = new RibbonCombo { Width = 230, ShowText = false, IsEditable = false, ToolTip = new RibbonToolTip { Title = "Plantilla", Content = "Plantilla activa. Se configuran en la ventana (EXD)." } };
            cboModo = new RibbonCombo { Width = 105, ShowText = false, IsEditable = false, ToolTip = new RibbonToolTip { Title = "Modo", Content = "Por lotes: cada selección + Enter es una fila. Conjunto: una sola selección." } };
            foreach (var t in new[] { "Por lotes", "Conjunto" }) cboModo.Items.Add(new RibbonButton { Text = t, ShowText = true });
            cboFormato = new RibbonCombo { Width = 110, ShowText = false, IsEditable = false, ToolTip = new RibbonToolTip { Title = "Formato de salida", Content = "CSV, XLSX, TXT, JSON, Tabla en el dibujo o Portapapeles." } };
            foreach (var f in Salida.Formatos) cboFormato.Items.Add(new RibbonButton { Text = f, ShowText = true });
            tglVista = Alternar("Vista previa", "Muestra la tabla antes de guardar.");
            tglAbrir = Alternar("Abrir archivo", "Abre el archivo al terminar.");
            tglAcciones = Alternar("Acciones", "Aplica las acciones de la plantilla (colores, capa, multileader, LISP). Desactivado: solo exporta.");

            var filas = new RibbonRowPanel();
            filas.Items.Add(cboPlantillas);
            filas.Items.Add(new RibbonRowBreak());
            filas.Items.Add(cboModo);
            filas.Items.Add(cboFormato);
            filas.Items.Add(new RibbonRowBreak());
            filas.Items.Add(tglVista);
            filas.Items.Add(tglAbrir);
            filas.Items.Add(tglAcciones);
            src.Items.Add(filas);

            var otros = new RibbonRowPanel();
            otros.Items.Add(Boton("Probar", "EXDPROBAR", "Designe como al exportar y vea la tabla, sin guardar archivo ni modificar objetos.", Icono("▷", Color.FromRgb(0x2E, 0x8B, 0x57)), false));
            otros.Items.Add(new RibbonRowBreak());
            otros.Items.Add(Boton("Guardar plantilla", "EXDGUARDAR", "Guarda en la plantilla el modo, el formato y las opciones elegidos aquí.", Icono("S", Color.FromRgb(0x55, 0x65, 0x75)), false));
            otros.Items.Add(new RibbonRowBreak());
            otros.Items.Add(Boton("Configurar", "EXD", "Abre la ventana para editar columnas, filtros, acciones y salida.", Icono("≡", Color.FromRgb(0x55, 0x65, 0x75)), false));
            src.Items.Add(otros);

            cboPlantillas.CurrentChanged += AlCambiarPlantilla;
            cboModo.CurrentChanged += (s, e) => Aplicar(p => p.Modo = cboModo.Current == cboModo.Items[1] ? ModoIngreso.Conjunto : ModoIngreso.Lotes);
            cboFormato.CurrentChanged += (s, e) => Aplicar(p => { if (cboFormato.Current is RibbonButton b) p.Salida.Formato = b.Text; });
            tglVista.CheckStateChanged += (s, e) => Aplicar(p => p.Salida.VistaPrevia = tglVista.IsChecked);
            tglAbrir.CheckStateChanged += (s, e) => Aplicar(p => p.Salida.Abrir = tglAbrir.IsChecked);
            tglAcciones.CheckStateChanged += (s, e) => Aplicar(p => p.SinAcciones = !tglAcciones.IsChecked);
            return src;
        }

        static RibbonToggleButton Alternar(string texto, string ayuda) => new RibbonToggleButton
        {
            Text = texto, ShowText = true, ShowImage = false, Size = RibbonItemSize.Standard, Orientation = Orientation.Horizontal,
            ToolTip = new RibbonToolTip { Title = texto, Content = ayuda }
        };

        static void AlCambiarPlantilla(object s, RibbonPropertyChangedEventArgs e)
        {
            if (sincronizando || !(cboPlantillas.Current is RibbonButton b)) return;
            var nombre = b.Text;
            if (Estado.Actual != null && nombre == Estado.Actual.Nombre) return;
            if (Estado.SinGuardar && System.Windows.Forms.MessageBox.Show("La plantilla \"" + Estado.Actual.Nombre + "\" tiene cambios sin guardar. ¿Descartarlos?",
                    "Exportar datos", System.Windows.Forms.MessageBoxButtons.YesNo, System.Windows.Forms.MessageBoxIcon.Question) != System.Windows.Forms.DialogResult.Yes)
            { Sincronizar(); return; }
            if (!Estado.Cargar(nombre, out var err)) { System.Windows.Forms.MessageBox.Show(err, "Exportar datos"); Sincronizar(); }
        }

        /// <summary>Cambia una opción de la plantilla activa (en memoria; "Guardar plantilla" la conserva).</summary>
        static void Aplicar(Action<Plantilla> cambio)
        {
            if (sincronizando || Estado.Actual == null) return;
            cambio(Estado.Actual);
            Estado.SinGuardar = true;
            Estado.Avisar();
        }

        /// <summary>Refleja en el panel la plantilla activa y la lista de plantillas.</summary>
        static void Sincronizar()
        {
            if (cboPlantillas == null) return;
            if (Estado.Actual == null) try { Estado.Iniciar(); } catch { return; }
            var p = Estado.Actual;
            sincronizando = true;
            try
            {
                var lista = Estado.Lista();
                if (!lista.Contains(p.Nombre)) lista.Insert(0, p.Nombre);
                var actuales = cboPlantillas.Items.OfType<RibbonButton>().Select(x => x.Text).ToList();
                if (!actuales.SequenceEqual(lista))
                {
                    cboPlantillas.Items.Clear();
                    foreach (var n in lista) cboPlantillas.Items.Add(new RibbonButton { Text = n, ShowText = true });
                }
                cboPlantillas.Current = cboPlantillas.Items.OfType<RibbonButton>().FirstOrDefault(x => x.Text == p.Nombre);
                cboModo.Current = cboModo.Items[p.Modo == ModoIngreso.Conjunto ? 1 : 0];
                cboFormato.Current = cboFormato.Items.OfType<RibbonButton>().FirstOrDefault(x => x.Text == p.Salida.Formato) ?? cboFormato.Items[0];
                tglVista.IsChecked = p.Salida.VistaPrevia;
                tglAbrir.IsChecked = p.Salida.Abrir;
                tglAcciones.IsChecked = !p.SinAcciones;
                tglAcciones.IsEnabled = p.Acciones.Any(a => a.Usar);
            }
            catch { }
            finally { sincronizando = false; }
        }

        static RibbonButton Boton(string texto, string comando, string ayuda, ImageSource img, bool grande)
        {
            return new RibbonButton
            {
                Text = texto,
                ShowText = true,
                ShowImage = true,
                Image = img,
                LargeImage = img,
                Size = grande ? RibbonItemSize.Large : RibbonItemSize.Standard,
                Orientation = grande ? Orientation.Vertical : Orientation.Horizontal,
                CommandParameter = comando,
                CommandHandler = new Manejador(),
                ToolTip = new RibbonToolTip { Title = texto.Replace("\n", " "), Content = ayuda, Command = comando }
            };
        }

        /// <summary>Icono simple dibujado en código (no depende de archivos de imagen).</summary>
        static ImageSource Icono(string letra, Color color)
        {
            const int t = 32;
            var dv = new DrawingVisual();
            using (var dc = dv.RenderOpen())
            {
                dc.DrawRoundedRectangle(new SolidColorBrush(color), null, new Rect(1, 1, t - 2, t - 2), 6, 6);
                var ft = new FormattedText(letra, System.Globalization.CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
                    new Typeface(new FontFamily("Segoe UI"), FontStyles.Normal, FontWeights.Bold, FontStretches.Normal),
                    letra.Length > 1 ? 12 : 18, Brushes.White, 1.0);
                dc.DrawText(ft, new Point((t - ft.Width) / 2, (t - ft.Height) / 2));
            }
            var bmp = new RenderTargetBitmap(t, t, 96, 96, PixelFormats.Pbgra32);
            bmp.Render(dv);
            bmp.Freeze();
            return bmp;
        }

        sealed class Manejador : System.Windows.Input.ICommand
        {
            public event EventHandler CanExecuteChanged { add { } remove { } }
            public bool CanExecute(object parameter) => true;
            public void Execute(object parameter)
            {
                var cmd = (parameter as RibbonButton)?.CommandParameter as string;
                var doc = AcCore.DocumentManager.MdiActiveDocument;
                if (doc == null || string.IsNullOrEmpty(cmd)) return;
                // ^C^C cancela lo que esté en curso, como los botones de AutoCAD
                doc.SendStringToExecute("\x03\x03_" + cmd + " ", true, false, true);
            }
        }
    }
}
