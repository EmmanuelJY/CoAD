// Panel "Vínculos de metrado" en la pestaña CoAD de la cinta (AutoCAD y Civil 3D). Se vuelve a crear al cambiar de espacio de trabajo.
// La pestaña usa el Id compartido COAD_TAB: si otro plugin CoAD ya la creó, el panel se agrega a la misma pestaña.
using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Autodesk.Windows;
using AcCore = Autodesk.AutoCAD.ApplicationServices.Core.Application;

namespace VinculosMetrado
{
    public static class Cinta
    {
        public const string IdPestana = "COAD_TAB";
        const string IdPanel = "COAD_VMT_PANEL";
        static readonly Color Azul = Color.FromRgb(0x0F, 0x6C, 0xBD), Verde = Color.FromRgb(0x1F, 0x8A, 0x4C),
                              Ambar = Color.FromRgb(0xC2, 0x7C, 0x0E), Gris = Color.FromRgb(0x55, 0x60, 0x6E), Morado = Color.FromRgb(0x6B, 0x4F, 0xBB);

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

            var src = new RibbonPanelSource { Title = "Vínculos de metrado", Id = IdPanel };
            src.Items.Add(Boton("Vínculos\nde metrado", "VMT", "Abre la aplicación: el Excel de metrados por partidas, con el formato original, y el editor de reglas que vinculan cada celda con sus objetos.", Icono("VM", Azul), true));

            var col1 = new RibbonRowPanel();
            col1.Items.Add(Boton("Celdas del objeto", "VMTCELDAS", "Designa objetos y la aplicación muestra qué celdas del metrado los usan.", Icono("▦", Verde), false));
            col1.Items.Add(new RibbonRowBreak());
            col1.Items.Add(Boton("Agregar a la celda", "VMTAGREGAR", "Designa objetos y se agregan como fuente de la celda abierta en la aplicación.", Icono("+", Ambar), false));
            col1.Items.Add(new RibbonRowBreak());
            col1.Items.Add(Boton("Quitar resaltado", "VMTLIMPIAR", "Quita los colores con que la aplicación resalta los objetos (el dibujo no se modifica).", Icono("×", Gris), false));
            src.Items.Add(col1);

            var col2 = new RibbonRowPanel();
            col2.Items.Add(Boton("Conector", "VMTCONECTOR", "Muestra el estado del conector con la aplicación y lo reinicia si está detenido.", Icono("⇄", Morado), false));
            col2.Items.Add(new RibbonRowBreak());
            col2.Items.Add(Boton("Volcar objetos", "VMTVOLCAR", "Guarda en %TEMP% los objetos tal como los lee el conector, con sus propiedades (revisión).", Icono("{ }", Gris), false));
            col2.Items.Add(new RibbonRowBreak());
            col2.Items.Add(Boton("Ayuda", "VMTAYUDA", "Lista de comandos de VinculosMetrado.", Icono("?", Gris), false));
            src.Items.Add(col2);

            // cambios en objetos vinculados (VMX-08): modo y lo que el objeto seleccionado tiene en el Excel
            src.Items.Add(new RibbonSeparator());
            var col3 = new RibbonRowPanel();
            var combo = new RibbonCombo { Width = 205, ShowText = true, Text = "Cambios", Id = "COAD_VMT_MODO" };
            RibbonButton conConf = null, desact = null;
            combo.Items.Add(conConf = new RibbonButton { Text = "Con confirmación", ShowText = true, Id = "Confirmacion",
                ToolTip = "Al editar un objeto vinculado, AutoCAD pregunta junto al cursor si el cambio queda Aprobado, Pendiente u Omitido (Enter repite la última opción)." });
            combo.Items.Add(desact = new RibbonButton { Text = "Desactivado", ShowText = true, Id = "Desactivado",
                ToolTip = "No se pregunta ni se marca nada al editar objetos vinculados." });
            combo.Current = Vigilante.Pref.ConConfirmacion ? conConf : desact;
            combo.CurrentChanged += (s, e) =>
            {
                var id = (combo.Current as RibbonItem)?.Id;
                if (string.IsNullOrEmpty(id) || id == Vigilante.Pref.ModoCambios) return;
                Vigilante.Pref.ModoCambios = id;
                Vigilante.Pref.Guardar();
                Plugin.Decir("\nCambios en objetos vinculados: " + (Vigilante.Pref.ConConfirmacion ? "con confirmación" : "desactivado") + ".\n");
            };
            col3.Items.Add(combo);
            col3.Items.Add(new RibbonRowBreak());
            lblCelda = new RibbonLabel { Text = "Selecciona un objeto", Width = 205 };
            col3.Items.Add(lblCelda);
            col3.Items.Add(new RibbonRowBreak());
            lblEstado = new RibbonLabel { Text = "", Width = 205 };
            col3.Items.Add(lblEstado);
            src.Items.Add(col3);
            src.Items.Add(Boton("Estado del\nobjeto", "VMTESTADO", "Marca los objetos designados como Aprobado, Pendiente o Actualizado en el Excel, o les quita la marca.", Icono("✔", Verde), true));

            src.Items.Add(Boton("Secciones", "VMTSEC", "Paleta para recorrer las secciones con recuadro CONFORME, REVISAR o ERROR, cambiar su estado y dejar comentarios.", Icono("▣", Ambar), true));
            src.Items.Add(Boton("Revisión\nelementos", "VMTREV", "Paleta de grupos de revisión para elementos de metrado (puentes, detalles, cotas): cambia el estado y colorea visualmente sin modificar las capas del DWG.", Icono("☑", Azul), true));

            tab.Panels.Add(new RibbonPanel { Source = src });
            Vigilante.RefrescarPronto();
        }

        static RibbonLabel lblCelda, lblEstado;
        public static bool HayInspector => lblCelda != null;

        /// <summary>Muestra en la cinta la celda del Excel y el estado del objeto seleccionado.</summary>
        public static void Inspector(string celda, string estado, string tip)
        {
            if (lblCelda == null) return;
            if (lblCelda.Text != celda) lblCelda.Text = celda;
            if (lblEstado.Text != estado) lblEstado.Text = estado;
            var t = string.IsNullOrEmpty(tip) ? null : new RibbonToolTip { Title = celda, Content = tip };
            lblCelda.ToolTip = t; lblEstado.ToolTip = t;
        }

        static RibbonButton Boton(string texto, string comando, string ayuda, ImageSource img, bool grande) => new RibbonButton
        {
            Text = texto, ShowText = true, ShowImage = true, Image = img, LargeImage = img,
            Size = grande ? RibbonItemSize.Large : RibbonItemSize.Standard,
            Orientation = grande ? Orientation.Vertical : Orientation.Horizontal,
            CommandParameter = comando, CommandHandler = new Manejador(),
            ToolTip = new RibbonToolTip { Title = texto.Replace("\n", " "), Content = ayuda, Command = comando },
        };

        /// <summary>Icono plano dibujado en código (sin archivos de imagen).</summary>
        static ImageSource Icono(string letra, Color color)
        {
            const int t = 32;
            var dv = new DrawingVisual();
            using (var dc = dv.RenderOpen())
            {
                dc.DrawRoundedRectangle(new SolidColorBrush(color), null, new Rect(1, 1, t - 2, t - 2), 7, 7);
                var ft = new FormattedText(letra, System.Globalization.CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
                    new Typeface(new FontFamily("Segoe UI"), FontStyles.Normal, FontWeights.Bold, FontStretches.Normal),
                    letra.Length > 1 ? 13 : 19, Brushes.White, 1.0);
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
                doc.SendStringToExecute("\x03\x03_" + cmd + " ", true, false, true);
            }
        }
    }
}
