// Civil3DMcp · @version 1.0.0 · @comandos C3MSTART, C3MSTOP, C3MSTATUS, C3MLOG, C3MHELP · @datos-dwg (nada)
// Arranque del plugin: servidor MCP propio de Civil 3D, comandos y mensaje de carga.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using AcadMcp;
using AcadMcp.Core;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Runtime;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Application;

[assembly: ExtensionApplication(typeof(Civil3DMcp.Plugin))]
[assembly: CommandClass(typeof(Civil3DMcp.Commands))]

namespace Civil3DMcp
{
    public sealed class Plugin : IExtensionApplication
    {
        public const string Version = "1.0.0";
        internal static McpServer Server;
        private static readonly List<string> Pending = new List<string>();
        private static bool _idleHooked;

        public void Initialize()
        {
            FileLog.PathName = Path.Combine(Path.GetTempPath(), "Civil3DMcp.log");
            MainThread.Init();
            if (Environment.GetEnvironmentVariable("C3D_MCP_AUTOSTART") == "0")
            {
                Say("\nCivil3D-MCP " + Version + " cargado. C3MSTART inicia el servidor.");
                return;
            }
            StartServer(DefaultPort());
        }

        public void Terminate()
        {
            try { Server?.Stop(); } catch { }
        }

        /// <summary>2027 -> 7787, 2026 -> 7786. No choca con AutoCAD-MCP (7777, 7776...).</summary>
        internal static int DefaultPort()
        {
            var s = Environment.GetEnvironmentVariable("C3D_MCP_PORT");
            if (int.TryParse(s, out int p) && p > 0 && p < 65536) return p;
            return AcApp.Version.Major >= 26 ? 7787 : 7786;
        }

        internal static bool StartServer(int port)
        {
            try
            {
                Server?.Stop();
                Server = new McpServer("civil3d-mcp", Version, Instructions, ToolCatalog.Build(), FileLog.Write,
                                       Environment.GetEnvironmentVariable("C3D_MCP_TOKEN"));
                try { Server.HostInfo = Convert.ToString(AcApp.GetSystemVariable("PRODUCT")) + " " + AcApp.Version; } catch { }
                Server.Start(port);
                Say("\nCivil3D-MCP " + Version + " listo en " + Server.Url + " (" + Server.Tools.Count() + " herramientas). C3MHELP lista los comandos.");
                return true;
            }
            catch (System.Exception ex)
            {
                Server = null;
                Say("\nCivil3D-MCP: no se pudo usar el puerto " + port + " (" + ex.Message +
                    "). ¿Hay otro Civil 3D con el servidor activo? Use C3MSTART con otro puerto.");
                return false;
            }
        }

        internal static void Say(string msg)
        {
            FileLog.Write(msg.Trim());
            try
            {
                var doc = AcApp.DocumentManager.MdiActiveDocument;
                if (doc != null && Pending.Count == 0) { doc.Editor.WriteMessage(msg); return; }
            }
            catch { }
            Pending.Add(msg);
            if (!_idleHooked) { AcApp.Idle += OnIdle; _idleHooked = true; }
        }

        private static void OnIdle(object sender, EventArgs e)
        {
            var doc = AcApp.DocumentManager.MdiActiveDocument;
            if (doc == null) return;
            AcApp.Idle -= OnIdle;
            _idleHooked = false;
            try { foreach (var m in Pending) doc.Editor.WriteMessage(m); doc.Editor.WriteMessage("\n"); } catch { }
            Pending.Clear();
        }

        internal const string Instructions =
@"Servidor MCP para los objetos de Civil 3D del dibujo activo. Complementa a AutoCAD-MCP (capas, entidades, LISP, capturas).
Pautas:
- Empieza con civil_info; list_objects y get_object dan nombres, handles y propiedades.
- Los objetos se citan por nombre (""EJE-01""), por 'tipo:nombre' (""surface:TN"") o por handle (""handle:2A3F"").
- Las progresivas aceptan números (1250.5) o texto (""1+250.50""). Son progresivas brutas (raw), sin ecuaciones de empalme.
- Pendientes y peraltes en tanto por uno (0.02 = 2 %). Distancias en las unidades del dibujo.
- Si no se indica estilo, se usa el llamado Standard o el primero del dibujo. list_styles muestra los disponibles.
- Lo que no tenga herramienta propia se hace con api_search (busca clases y miembros) y api_call (los ejecuta).
- Las funciones que Civil 3D solo ofrece como comando (LandXML, parcelas, explanaciones, planos) van con run_civil_command.
- Cada herramienta de escritura es una transacción: si falla, no deja nada a medias. Confirma con el usuario antes de borrar.
- Nunca pruebes en un dibujo de proyecto sin guardar.";
    }

    public sealed class Commands
    {
        [CommandMethod("C3MSTART")]
        public void Start()
        {
            try
            {
                var ed = AcApp.DocumentManager.MdiActiveDocument.Editor;
                var opt = new PromptIntegerOptions("\nPuerto del servidor Civil3D-MCP")
                {
                    DefaultValue = Plugin.Server?.Port > 0 ? Plugin.Server.Port : Plugin.DefaultPort(),
                    UseDefaultValue = true, AllowNegative = false, AllowZero = false, LowerLimit = 1, UpperLimit = 65535
                };
                var r = ed.GetInteger(opt);
                if (r.Status == PromptStatus.OK) Plugin.StartServer(r.Value);
            }
            catch (System.Exception ex) { Plugin.Say("\nError: " + ex.Message); }
        }

        [CommandMethod("C3MSTOP")]
        public void Stop()
        {
            Plugin.Server?.Stop();
            Plugin.Say("\nCivil3D-MCP detenido.");
        }

        [CommandMethod("C3MSTATUS")]
        public void Status()
        {
            var s = Plugin.Server;
            Plugin.Say(s != null && s.IsRunning
                ? "\nCivil3D-MCP activo en " + s.Url + ". Registro: " + FileLog.PathName
                : "\nCivil3D-MCP detenido. Use C3MSTART. Registro: " + FileLog.PathName);
        }

        [CommandMethod("C3MLOG")]
        public void Log()
        {
            try { Process.Start(new ProcessStartInfo(FileLog.PathName) { UseShellExecute = true }); }
            catch (System.Exception ex) { Plugin.Say("\nNo se pudo abrir el registro: " + ex.Message); }
        }

        [CommandMethod("C3MHELP")]
        public void Help() => Plugin.Say(
            "\nC3MSTART inicia el servidor · C3MSTOP lo detiene · C3MSTATUS muestra el estado · C3MLOG abre el registro · C3MHELP esta ayuda");
    }
}
