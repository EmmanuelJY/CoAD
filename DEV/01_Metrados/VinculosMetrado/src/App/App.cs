// VinculosMetrado · aplicación independiente que vincula celdas de un Excel de metrados con objetos de AutoCAD / Civil 3D por criterio.
using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Windows;

namespace VinculosMetrado
{
    public sealed class Preferencias
    {
        public string Tema { get; set; } = "Claro";              // Claro | Oscuro
        public double Fuente { get; set; } = 12;
        public double Zoom { get; set; } = 1;                     // zoom de la vista de la partida
        public bool ResaltarEnCad { get; set; } = true;
        public bool PintarAzul { get; set; } = true;
        public bool MedirAlCambiar { get; set; } = true;          // vista previa de la regla mientras se edita
        public bool IrAlSeleccionar { get; set; } = false;        // encuadrar en AutoCAD al elegir una fila
        public int PuertoMcp { get; set; } = ServidorMcp.PuertoPorDefecto;
        public string UltimoExcel { get; set; } = "";
        public double[] Ventana { get; set; }

        static string Ruta => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "VinculosMetrado", "preferencias.json");

        public static Preferencias Leer()
        {
            try { if (File.Exists(Ruta)) return JsonSerializer.Deserialize<Preferencias>(File.ReadAllText(Ruta)) ?? new Preferencias(); } catch { }
            return new Preferencias();
        }

        public void Guardar()
        {
            try { Directory.CreateDirectory(Path.GetDirectoryName(Ruta)); File.WriteAllText(Ruta, JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true })); } catch { }
        }
    }

    public static class App
    {
        public static readonly string Version = typeof(App).Assembly.GetName().Version.ToString(3);

        public static void Log(string s)
        {
            try { File.AppendAllText(Path.Combine(Path.GetTempPath(), "VinculosMetrado.log"), DateTime.Now.ToString("s") + " app " + s + Environment.NewLine); } catch { }
        }

        [STAThread]
        public static int Main(string[] args)
        {
            int puertoCad = 0;
            string excel = null;
            for (int i = 0; i < args.Length; i++)
            {
                if (args[i] == "--puerto" && i + 1 < args.Length) int.TryParse(args[++i], out puertoCad);
                else if (args[i].EndsWith(".xlsx", StringComparison.OrdinalIgnoreCase) || args[i].EndsWith(".xlsm", StringComparison.OrdinalIgnoreCase)) excel = args[i];
            }
            var app = new Application { ShutdownMode = ShutdownMode.OnMainWindowClose };
            app.DispatcherUnhandledException += (s, e) =>
            {
                Log("no controlada: " + e.Exception);
                MessageBox.Show(e.Exception.Message, "VinculosMetrado", MessageBoxButton.OK, MessageBoxImage.Warning);
                e.Handled = true;
            };
            var v = new Ventana(Preferencias.Leer(), puertoCad, excel);
            return app.Run(v);
        }
    }
}
