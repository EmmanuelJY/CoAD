// ExportarDatos · @version 1.3.0 · @comandos EXD, EXDCONJUNTO, EXDLOTES, EXDEXPORTAR, EXDPROBAR, EXDGUARDAR, -EXD, EXDPLANTILLA, EXDULTIMO, EXDDIAG, EXDCARGARLISP, EXDCINTA, EXDAYUDA · @datos-dwg (nada)
// Arranque del plugin: plantillas, pestaña CoAD de la cinta y mensaje de carga.
using System;
using Autodesk.AutoCAD.Runtime;
using AcCore = Autodesk.AutoCAD.ApplicationServices.Core.Application;

[assembly: ExtensionApplication(typeof(ExportarDatos.Plugin))]
[assembly: CommandClass(typeof(ExportarDatos.Comandos))]

namespace ExportarDatos
{
    public sealed class Plugin : IExtensionApplication
    {
        /// <summary>Unica fuente de la version: actualizar tambien .csproj y PackageContents.xml.</summary>
        public const string Version = "1.3.0";

        public void Initialize()
        {
            try { Estado.Iniciar(); } catch { /* sin plantillas: se usará un ejemplo en memoria */ }
            try { Cinta.Iniciar(); } catch { }
            try
            {
                AcCore.DocumentManager.MdiActiveDocument?.Editor.WriteMessage(
                    "\nExportarDatos " + Version + " cargado. EXD abre la ventana · EXDLOTES / EXDCONJUNTO exportan · EXDAYUDA lista los comandos\n");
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
