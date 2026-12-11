// MiPlugin · @version 1.0.0 · @comandos MIP, MIPAYUDA · @datos-dwg (nada)
// Arranque del plugin: registro de comandos y mensaje de carga.
using System;
using Autodesk.AutoCAD.Runtime;
using AcCore = Autodesk.AutoCAD.ApplicationServices.Core.Application;

[assembly: ExtensionApplication(typeof(MiPlugin.Plugin))]
[assembly: CommandClass(typeof(MiPlugin.Comandos))]

namespace MiPlugin
{
    public sealed class Plugin : IExtensionApplication
    {
        /// <summary>Unica fuente de la version: actualizar tambien .csproj y PackageContents.xml.</summary>
        public const string Version = "1.0.0";

        public void Initialize()
        {
            try
            {
                AcCore.DocumentManager.MdiActiveDocument?.Editor.WriteMessage(
                    "\nMiPlugin " + Version + " cargado. MIP ejecuta · MIPAYUDA lista los comandos\n");
            }
            catch { /* nunca dejar escapar una excepcion al cargar */ }
        }

        public void Terminate() { }

        /// <summary>Tema de AutoCAD: true = oscuro (COLORTHEME 0).</summary>
        public static bool TemaOscuro()
        {
            try { return Convert.ToInt32(AcCore.GetSystemVariable("COLORTHEME")) == 0; }
            catch { return true; }
        }
    }
}
