// Instalador del Panel de Spotify. Con ventana, o sin ella: /S instala y /S /uninstall quita.
using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;

namespace PanelSpotify.Setup
{
    internal static class Program
    {
        public static string Version => Assembly.GetExecutingAssembly().GetName().Version.ToString(3);

        public static Stream Bundle() => Assembly.GetExecutingAssembly().GetManifestResourceStream("bundle.zip");

        [STAThread]
        private static int Main(string[] args)
        {
            bool Has(string flag) => args.Any(a => string.Equals(a, flag, StringComparison.OrdinalIgnoreCase));
            if (Has("/S"))
            {
                try
                {
                    if (Has("/uninstall")) Installer.Uninstall(Installer.DefaultTarget);
                    else using (Stream zip = Bundle()) Installer.Install(zip, Installer.DefaultTarget);
                    return 0;
                }
                catch (Exception e)
                {
                    Console.Error.WriteLine(e.Message);
                    return 1;
                }
            }
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new SetupForm(Installer.DefaultTarget));
            return 0;
        }
    }
}
