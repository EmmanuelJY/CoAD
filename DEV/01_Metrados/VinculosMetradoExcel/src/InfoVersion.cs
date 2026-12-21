// Versión de compilación del complemento y del conector de AutoCAD conectado: para saber exactamente qué está instalado.
using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using ExcelDna.Integration;
using VinculosMetrado;

namespace VinculosMetradoExcel
{
    public static class InfoVersion
    {
        /// <summary>Conector de AutoCAD con el que esta versión funciona completa (cancelar comando, aviso de bloqueo, compilación).</summary>
        public const string ConectorEsperado = "0.2.7";

        /// <summary>Versión + commit corto (de la compilación) y fecha de compilación.</summary>
        public static string Compilacion
        {
            get
            {
                var asm = typeof(Vmx).Assembly;
                var info = asm.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? Vmx.Version;
                int mas = info.IndexOf('+');
                if (mas > 0 && info.Length > mas + 8) info = info.Substring(0, mas + 8);
                return info + (Fecha.Length > 0 ? " (" + Fecha + ")" : "");
            }
        }

        public static string Fecha =>
            typeof(Vmx).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>().FirstOrDefault(a => a.Key == "FechaCompilacion")?.Value ?? "";

        public static string Xll { get { try { return ExcelDnaUtil.XllPath ?? ""; } catch { return ""; } } }

        /// <summary>¿El conector conectado es anterior al esperado? (vacío = no se sabe, se considera anterior a 0.2.7, que ya lo informa).</summary>
        public static bool ConectorViejo(string v) =>
            !Version.TryParse(v ?? "", out var x) || x < Version.Parse(ConectorEsperado);

        public static async Task<string> Texto()
        {
            var cad = LibroVmt.Cad;
            if (cad.Conectado) { try { await Task.WhenAny(cad.Refrescar(), Task.Delay(4000)); } catch { } }
            var sb = new StringBuilder();
            sb.AppendLine("Vínculos de metrado para Excel " + Vmx.Version);
            sb.AppendLine("Compilación: " + Compilacion);
            var xll = Xll;
            if (xll.Length > 0)
            {
                sb.AppendLine("Complemento cargado: " + xll);
                try { sb.AppendLine("Archivo del .xll: " + File.GetLastWriteTime(xll).ToString("yyyy-MM-dd HH:mm")); } catch { }
            }
            sb.AppendLine("Preferencias: " + PreferenciasVmx.Ruta);
            sb.AppendLine("Puerto local: " + Vmx.Pref.Puerto);
            sb.AppendLine();
            if (!cad.Conectado) sb.AppendLine("Conector de AutoCAD: sin conectar (pulsa Conectar AutoCAD para ver su versión).");
            else
            {
                var v = cad.Conector;
                sb.AppendLine("Conector de AutoCAD: " + (v.Length > 0 ? v : "anterior a 0.2.6 (no informa su versión)") +
                              (cad.Compilacion.Length > 0 ? " · compilación " + cad.Compilacion : ""));
                sb.AppendLine("Programa: " + cad.Producto.Trim() + (cad.Dibujo.Length > 0 ? " · dibujo " + Path.GetFileName(cad.Dibujo) : ""));
                if (ConectorViejo(v))
                    sb.AppendLine("⚠ Esta versión espera el conector " + ConectorEsperado + " o posterior: con uno anterior no se puede cancelar un comando desde Excel " +
                                  "ni se avisa al momento si AutoCAD está en un comando. Cierra AutoCAD y ejecuta VinculosMetrado\\Instalar.bat.");
            }
            return sb.ToString().TrimEnd();
        }

        /// <summary>Ventana con la información de versión y un botón para copiarla.</summary>
        public static async Task Mostrar(Window dueño = null)
        {
            var texto = await Texto();
            var w = new Window
            {
                Title = "Versión · Vínculos de metrado",
                Width = 560, SizeToContent = SizeToContent.Height, ResizeMode = ResizeMode.NoResize,
                WindowStartupLocation = WindowStartupLocation.CenterScreen, ShowInTaskbar = false,
                FontFamily = new FontFamily("Segoe UI Variable Text, Segoe UI"), FontSize = 12.5,
            };
            w.Resources.MergedDictionaries.Add(Vmx.Recursos);
            w.SetResourceReference(Control.BackgroundProperty, "Fondo");
            w.SetResourceReference(Control.ForegroundProperty, "Texto");
            w.SourceInitialized += (a, b) => Tema.BarraDe(w);
            w.KeyDown += (a, e) => { if (e.Key == System.Windows.Input.Key.Escape) w.Close(); };
            if (dueño != null) w.Owner = dueño;
            else { try { new WindowInteropHelper(w).Owner = new IntPtr(Vmx.App.Hwnd); } catch { } }

            var caja = new TextBox
            {
                Text = texto, IsReadOnly = true, TextWrapping = TextWrapping.Wrap, BorderThickness = new Thickness(0),
                Background = Brushes.Transparent, FontFamily = new FontFamily("Cascadia Mono, Consolas"), FontSize = 12,
                Margin = new Thickness(14, 12, 14, 6),
            };
            caja.SetResourceReference(Control.ForegroundProperty, "Texto");
            var aviso = new TextBlock { Margin = new Thickness(14, 0, 14, 0), FontSize = 11.5 };
            aviso.SetResourceReference(TextBlock.ForegroundProperty, "Texto2");

            var pie = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(14, 6, 14, 12) };
            var bCopiar = new Button { Content = "Copiar", Padding = new Thickness(12, 4, 12, 4), Margin = new Thickness(0, 0, 6, 0), MinWidth = 76 };
            bCopiar.SetResourceReference(FrameworkElement.StyleProperty, "Primario");
            bCopiar.Click += (a, b) => { try { Clipboard.SetText(texto); aviso.Text = "Copiado al portapapeles."; } catch (Exception ex) { aviso.Text = "⚠ " + ex.Message; } };
            var bCerrar = new Button { Content = "Cerrar", Padding = new Thickness(12, 4, 12, 4), MinWidth = 76, IsCancel = true, IsDefault = true };
            bCerrar.Click += (a, b) => w.Close();
            pie.Children.Add(bCopiar); pie.Children.Add(bCerrar);

            var raiz = new StackPanel();
            raiz.Children.Add(caja); raiz.Children.Add(aviso); raiz.Children.Add(pie);
            w.Content = raiz;
            w.ShowDialog();
        }
    }
}
