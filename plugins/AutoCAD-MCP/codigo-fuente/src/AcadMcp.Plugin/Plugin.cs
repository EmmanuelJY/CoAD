using System;
using System.Diagnostics;
using AcadMcp.Core;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Runtime;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Application;

[assembly: ExtensionApplication(typeof(AcadMcp.Plugin))]
[assembly: CommandClass(typeof(AcadMcp.Commands))]
[assembly: CommandClass(typeof(AcadMcp.LispBridge))]

namespace AcadMcp
{
    public sealed class Plugin : IExtensionApplication
    {
        public const string Version = "1.1.1";
        public const int DefaultPort = 7777;
        internal static McpServer Server;

        public void Initialize()
        {
            AcadThread.Init();
            FileLog.Write("AcadMcp " + Version + " cargado en AutoCAD " + AcApp.Version);

            if (Environment.GetEnvironmentVariable("ACAD_MCP_AUTOSTART") == "0")
            {
                Say("\nAutoCAD MCP cargado. Escriba MCPSTART para iniciar el servidor.");
                return;
            }
            StartServer(PortFromEnv());
        }

        public void Terminate()
        {
            try { Server?.Stop(); } catch { }
        }

        internal static int PortFromEnv()
        {
            var s = Environment.GetEnvironmentVariable("ACAD_MCP_PORT");
            return int.TryParse(s, out int p) && p > 0 && p < 65536 ? p : PortForRelease();
        }

        /// <summary>
        /// Un puerto fijo por versión, para que AutoCAD 2027 y Civil 3D 2026 (u otras) puedan estar abiertos a la vez:
        /// 2027 -> 7777, 2026 -> 7776, 2025 -> 7775, 2024 -> 7774.
        /// </summary>
        internal static int PortForRelease()
        {
            var v = AcApp.Version;
            int year;
            if (v.Major == 24) year = 2024;
            else if (v.Major == 25) year = v.Minor >= 1 ? 2026 : 2025;
            else if (v.Major == 26) year = v.Minor >= 1 ? 2028 : 2027;
            else return DefaultPort;
            return DefaultPort - (2027 - year);
        }

        internal static bool StartServer(int port)
        {
            try
            {
                Server?.Stop();
                Server = new McpServer("autocad-mcp", Version, Instructions, ToolCatalog.Build(), FileLog.Write,
                                       Environment.GetEnvironmentVariable("ACAD_MCP_TOKEN"));
                try { Server.HostInfo = Convert.ToString(AcApp.GetSystemVariable("PRODUCT")) + " " + AcApp.Version; } catch { }
                Server.Start(port);
                Say("\nAutoCAD MCP listo en " + Server.Url + " (" + System.Linq.Enumerable.Count(Server.Tools) + " herramientas).");
                return true;
            }
            catch (System.Exception ex)
            {
                Server = null;
                FileLog.Write("No se pudo iniciar en el puerto " + port + ": " + ex);
                Say("\nAutoCAD MCP: no se pudo usar el puerto " + port + " (" + ex.Message +
                    "). ¿Hay otro AutoCAD con el servidor activo? Use MCPSTART con otro puerto.");
                return false;
            }
        }

        private static readonly System.Collections.Generic.List<string> Pending = new System.Collections.Generic.List<string>();
        private static bool _idleHooked;

        /// <summary>
        /// Escribe en la línea de comandos. Si AutoCAD aún está arrancando (sin dibujo activo), guarda el mensaje
        /// y lo muestra en cuanto haya un dibujo listo.
        /// </summary>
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
@"Servidor MCP que controla la sesión de AutoCAD abierta (dibujo activo) mediante un plugin .NET.
Pautas:
- Empieza con drawing_info para conocer unidades, capas, presentaciones y extensión del dibujo.
- Las entidades se identifican por su 'handle' (texto hexadecimal). Ángulos en grados. Coordenadas en el SCU (WCS).
- query_entities filtra por tipo DXF (LWPOLYLINE, TEXT, MTEXT, INSERT, HATCH, LINE, ARC, CIRCLE...), capa (comodines * ?),
  ventana, texto y nombre de bloque; usa 'limit' y 'detail' para no traer más datos de los necesarios.
- execute_lisp evalúa AutoLISP y devuelve el resultado: sirve para llamar funciones LISP ya cargadas por el usuario.
  Para comandos LISP interactivos (c:XXX que piden datos) usa run_command en modo asíncrono.
- Antes de cambios grandes (borrar, modificar muchas entidades) confirma con el usuario. Todo cambio se puede deshacer con run_command '_.U'.
- pick_entities y pick_point piden al usuario que seleccione en pantalla; avísale antes de usarlas.";
    }

    public sealed class Commands
    {
        [CommandMethod("MCPSTART")]
        public void McpStart()
        {
            var ed = AcApp.DocumentManager.MdiActiveDocument.Editor;
            var opt = new PromptIntegerOptions("\nPuerto del servidor MCP")
            {
                DefaultValue = Plugin.Server?.Port > 0 ? Plugin.Server.Port : Plugin.PortFromEnv(),
                UseDefaultValue = true,
                AllowNegative = false,
                AllowZero = false,
                LowerLimit = 1,
                UpperLimit = 65535
            };
            var r = ed.GetInteger(opt);
            if (r.Status != PromptStatus.OK) return;
            Plugin.StartServer(r.Value);
        }

        [CommandMethod("MCPSTOP")]
        public void McpStop()
        {
            Plugin.Server?.Stop();
            Plugin.Say("\nAutoCAD MCP detenido.");
        }

        [CommandMethod("MCPSTATUS")]
        public void McpStatus()
        {
            var s = Plugin.Server;
            if (s != null && s.IsRunning)
                Plugin.Say("\nAutoCAD MCP activo en " + s.Url + ". Registro: " + FileLog.PathName);
            else
                Plugin.Say("\nAutoCAD MCP detenido. Use MCPSTART. Registro: " + FileLog.PathName);
        }

        [CommandMethod("MCPLOG")]
        public void McpLog()
        {
            try { Process.Start(new ProcessStartInfo(FileLog.PathName) { UseShellExecute = true }); }
            catch (System.Exception ex) { Plugin.Say("\nNo se pudo abrir el registro: " + ex.Message); }
        }
    }
}
