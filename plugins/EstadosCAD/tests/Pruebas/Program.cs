using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using EstadosCAD;

static class Program
{
    static int fallos, total;
    static void Ok(bool c, string n) { total++; if (!c) { fallos++; Console.WriteLine("FALLO: " + n); } }

    [STAThread]
    static int Main(string[] args)
    {
        // ---- lista de grupos
        var l = ListaGrupos.Leer("Nombre;Descripcion;Modo;Estado\nTramo 1;Pilas P1-P4;3;Abierto\nTramo 2;;2;Cerrado\n\n# comentario\ntramo 1;dup\n\"Eje; A\";con punto y coma\n");
        Ok(l.Count == 3, "cuenta con cabecera y duplicado");
        Ok(l[0].Nombre == "Tramo 1" && l[0].Descripcion == "Pilas P1-P4" && l[0].Modo == 3 && !l[0].Cerrado, "fila 1");
        Ok(l[1].Modo == 2 && l[1].Cerrado, "fila 2 modo 2 cerrado");
        Ok(l[2].Nombre == "Eje; A", "comillas");
        var l2 = ListaGrupos.Leer("Viaducto 1\r\nViaducto 2\r\nViaducto 3, margen izq.\r\n");
        Ok(l2.Count == 3 && l2[2].Nombre == "Viaducto 3, margen izq.", "una columna con comas sueltas");
        var l3 = ListaGrupos.Leer("A,desc a\nB,desc b\n");
        Ok(l3.Count == 2 && l3[1].Descripcion == "desc b", "csv con comas");
        var l4 = ListaGrupos.Leer("Grupo\tDesc\nX\tY\n");
        Ok(l4.Count == 1 && l4[0].Descripcion == "Y", "tabuladores (pegado de Excel)");
        var tmp = Path.GetTempFileName();
        File.WriteAllBytes(tmp, System.Text.Encoding.Latin1.GetBytes("Señal ñandú\nPuente Ávila\n"));
        var l5 = ListaGrupos.LeerArchivo(tmp);
        Ok(l5.Count == 2 && l5[1].Nombre == "Puente Ávila", "latin-1");
        File.Delete(tmp);

        // ---- XAML de la paleta
        foreach (var oscuro in new[] { true, false })
        {
            var host = new UserControl();
            void B(string k, string hex) => host.Resources[k] = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));
            if (oscuro) { B("Fondo", "#2B2F36"); B("Panel", "#353A42"); B("Texto", "#E6E8EB"); B("TextoSuave", "#9AA3AE"); B("Borde", "#4A515C"); B("Boton", "#3C424B"); B("Acento", "#4AA3DF"); B("Seleccion", "#2F5C80"); }
            else { B("Fondo", "#F3F3F3"); B("Panel", "#FFFFFF"); B("Texto", "#1F2328"); B("TextoSuave", "#5F6875"); B("Borde", "#C9CED6"); B("Boton", "#E8EAED"); B("Acento", "#1F7AC2"); B("Seleccion", "#CFE5F7"); }
            B("CToDo", "#E05A4F"); B("CProcess", "#E8A33D"); B("CComplete", "#4CAF50");
            FrameworkElement raiz = null;
            try { raiz = (FrameworkElement)XamlReader.Parse(PaletaXaml.Construir()); }
            catch (Exception ex) { Ok(false, "XAML: " + ex.Message); continue; }
            host.Content = raiz;
            string[] nombres = { "btnNuevo","btnRenombrar","btnCerrar","btnEliminar","btnImportar","btnPegar","btnExportar","lstGrupos","txtInfo","txtSel","txtVacio","txtAislado","barra","chkCerrados",
                "rbModo3","rbModo2","btnToDo","btnProceso","btnCompleto","btnCiclar","btnQuitar","btnInfo","btnAislarGrupo","btnSelGrupo","btnFinAislar","btnMostrarTodo",
                "chkColores","arbol","panelEstados","panelModo","panelVista","panelAsignar" };
            foreach (var n in nombres) Ok(raiz.FindName(n) != null, "falta " + n);
            foreach (var e in new[] { "ToDo", "Process", "Complete" })
                foreach (var p in new[] { "fila", "nom", "cnt", "vis", "sel", "ais" }) Ok(raiz.FindName(p + e) != null, "falta " + p + e);

            // datos de ejemplo para la vista previa
            var lst = (ListBox)raiz.FindName("lstGrupos");
            lst.ItemsSource = new[] {
                new { Nombre = "Tramo 1 – Pilas P1-P4", Marca = "", Detalle = "18/24", Progreso = 75.0, Opacidad = 1.0, Estilo = FontStyles.Normal, Tip = "" },
                new { Nombre = "Tramo 2 – Estribo E2", Marca = "", Detalle = "3/15", Progreso = 30.0, Opacidad = 1.0, Estilo = FontStyles.Normal, Tip = "" },
                new { Nombre = "Revisión geometría", Marca = "", Detalle = "0/9", Progreso = 5.0, Opacidad = 1.0, Estilo = FontStyles.Normal, Tip = "" },
                new { Nombre = "Tramo 0 – Replanteo", Marca = "✔ ", Detalle = "12/12", Progreso = 100.0, Opacidad = 0.55, Estilo = FontStyles.Italic, Tip = "" } }.ToList();
            lst.SelectedIndex = 0;
            ((TextBlock)raiz.FindName("txtVacio")).Visibility = Visibility.Collapsed;
            ((TextBlock)raiz.FindName("txtAislado")).Visibility = Visibility.Collapsed;
            ((TextBlock)raiz.FindName("txtInfo")).Text = "Tramo 1 – Pilas P1-P4\n24 elementos · 75 % completado";
            ((ProgressBar)raiz.FindName("barra")).Value = 75;
            ((RadioButton)raiz.FindName("rbModo3")).IsChecked = true;
            ((TextBlock)raiz.FindName("txtSel")).Text = "Selección: 3 objeto(s) · 2 To Do · 1 sin estado";
            int[] cnt = { 2, 4, 18 }; string[] nom = { "To Do", "Process", "Complete" }; int i = 0;
            foreach (var e in new[] { "ToDo", "Process", "Complete" })
            {
                ((TextBlock)raiz.FindName("nom" + e)).Text = nom[i];
                ((TextBlock)raiz.FindName("cnt" + e)).Text = cnt[i].ToString();
                ((CheckBox)raiz.FindName("vis" + e)).IsChecked = i != 2;
                i++;
            }
            var tv = (TreeView)raiz.FindName("arbol");
            var n1 = new TreeViewItem { Header = "To Do (2)" }; n1.Items.Add(new TreeViewItem { Header = "LWPOLYLINE · PILAS · [2F1A]" }); n1.Items.Add(new TreeViewItem { Header = "AECC_ALIGNMENT · EJE · [3B07]" }); n1.IsExpanded = true;
            tv.Items.Add(n1); tv.Items.Add(new TreeViewItem { Header = "Process (4)" }); tv.Items.Add(new TreeViewItem { Header = "Complete (18)  · oculto" });

            var w = new Window { Content = host, Width = 300, Height = 900, WindowStyle = WindowStyle.None, ShowInTaskbar = false, Left = -4000, Top = 0 };
            w.Show();
            w.UpdateLayout();
            var rtb = new RenderTargetBitmap(600, 1800, 192, 192, PixelFormats.Pbgra32);
            rtb.Render(host);
            var enc = new PngBitmapEncoder(); enc.Frames.Add(BitmapFrame.Create(rtb));
            var salida = args.Length > 0 ? args[0] : ".";
            using (var fs = File.Create(Path.Combine(salida, oscuro ? "vista-previa.png" : "vista-previa-clara.png"))) enc.Save(fs);
            w.Close();
        }
        Console.WriteLine($"{total - fallos}/{total} pruebas correctas");
        return fallos == 0 ? 0 : 1;
    }
}
