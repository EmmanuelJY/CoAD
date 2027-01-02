// MLINK CAD (VinculosMetrado.Conector) · @version 0.7.4 · @comandos MLINK, MLINKCELDAS, MLINKAGREGAR, MLINKLIMPIAR, MLINKCONECTOR, MLINKESTADO, MLINKCAMBIOS, MLINKREV, MLINKREVAGREGAR, MLINKREVEXPORTAR, MLINKSEC, MLINKSECMARCAR, MLINKSECIR, MLINKSECEXCEL, MLINKSECEXPORTAR, MLINKAYUDA, VMT, VMTCELDAS, VMTAGREGAR, VMTLIMPIAR, VMTCONECTOR, VMTVOLCAR, VMTESTADO, VMTCAMBIOS, VMTMARCAR, VMTSEC, VMTSECMARCAR, VMTSECIR, VMTSECEXCEL, VMTSECEXPORTAR, VMTREV, VMTREVAGREGAR, VMTREVMARCAR, VMTREVEXPORTAR, VMTAYUDA · @datos-dwg diccionarios VMT_REVISION y VMT_REVISION_GRUPOS
// Arranque del conector: API local en localhost (7797 en 2027, 7796 en 2026, 7795 en 2025, 7794 en 2024) para MLINK Excel y la aplicación MLINK.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.Json;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.Runtime;
using AcCore = Autodesk.AutoCAD.ApplicationServices.Core.Application;

[assembly: ExtensionApplication(typeof(VinculosMetrado.Plugin))]
[assembly: CommandClass(typeof(VinculosMetrado.Comandos))]

namespace VinculosMetrado
{
    public sealed class Plugin : IExtensionApplication
    {
        public const string Version = "0.7.4";

        /// <summary>Versión completa de la compilación (versión+commit) y su fecha, para identificar exactamente lo instalado.</summary>
        public static string Compilacion
        {
            get
            {
                try
                {
                    var asm = typeof(Plugin).Assembly;
                    var info = ((System.Reflection.AssemblyInformationalVersionAttribute)Attribute.GetCustomAttribute(asm, typeof(System.Reflection.AssemblyInformationalVersionAttribute)))?.InformationalVersion ?? Version;
                    int mas = info.IndexOf('+');
                    if (mas > 0 && info.Length > mas + 8) info = info.Substring(0, mas + 8);   // hash corto del commit
                    var fecha = Attribute.GetCustomAttributes(asm, typeof(System.Reflection.AssemblyMetadataAttribute))
                                         .OfType<System.Reflection.AssemblyMetadataAttribute>().FirstOrDefault(a => a.Key == "FechaCompilacion")?.Value;
                    return info + (string.IsNullOrEmpty(fecha) ? "" : " (" + fecha + ")");
                }
                catch { return Version; }
            }
        }
        internal static ApiServidor Api;

        public void Initialize()
        {
#if NETFRAMEWORK
            // AutoCAD 2024 (.NET Framework 4.8): System.Text.Json y sus dependencias van junto al conector.
            // Si AutoCAD ya cargó otra versión de alguna, se usa la que hay; si no, la de esta carpeta.
            AppDomain.CurrentDomain.AssemblyResolve += ResolverDependencia;
#endif
            bool headless = EsConsola();
            try
            {
                AcadThread.Init();
                if (!headless)
                {
                    Bloqueo.Recordar(Acciones.Ventana());
                    Iniciar();
                }
            }
            catch (System.Exception ex) { Log("inicio: " + ex); }
            if (!headless)
            {
                // la cinta no existe en accoreconsole: se carga aparte para que su ausencia no impida el resto
                try { IniciarCinta(); } catch (System.Exception ex) { Log("cinta: " + ex.Message); }
                try { Vigilante.Iniciar(); } catch (System.Exception ex) { Log("vigilante: " + ex.Message); }
            }
        }

        static bool EsConsola()
        {
            try
            {
                if (string.Equals(Environment.GetEnvironmentVariable("VMT_HEADLESS"), "1", StringComparison.Ordinal)) return true;
                var proc = Process.GetCurrentProcess().ProcessName ?? "";
                return proc.IndexOf("accoreconsole", StringComparison.OrdinalIgnoreCase) >= 0;
            }
            catch { return false; }
        }

#if NETFRAMEWORK
        static System.Reflection.Assembly ResolverDependencia(object s, ResolveEventArgs e)
        {
            try
            {
                var nombre = new System.Reflection.AssemblyName(e.Name).Name;
                var yaCargado = AppDomain.CurrentDomain.GetAssemblies().FirstOrDefault(x => x.GetName().Name == nombre);
                if (yaCargado != null) return yaCargado;
                var ruta = Path.Combine(Path.GetDirectoryName(typeof(Plugin).Assembly.Location), nombre + ".dll");
                return File.Exists(ruta) ? System.Reflection.Assembly.LoadFrom(ruta) : null;
            }
            catch { return null; }
        }
#endif

        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        static void IniciarCinta() => Cinta.Iniciar();

        public void Terminate() { try { Api?.Detener(); } catch { } }

        internal static int Puerto()
        {
            var s = Environment.GetEnvironmentVariable("VMT_PUERTO");
            if (int.TryParse(s, out int p) && p > 0 && p < 65536) return p;
            var v = AcCore.Version;
            int anio = v.Major == 24 ? 2024 : v.Major == 25 ? (v.Minor >= 1 ? 2026 : 2025) : v.Major == 26 ? (v.Minor >= 1 ? 2028 : 2027) : 2027;
            return 7797 - (2027 - anio);
        }

        internal static void Iniciar()
        {
            Api?.Detener();
            var a = new ApiServidor(Log);
            Rutas(a);
            int puerto = Puerto();
            try
            {
                a.Iniciar(puerto);
                Api = a;
                Decir("\nMLINK CAD (VinculosMetrado) conector " + Version + " listo en " + a.Url + " · MLINK/VMT abre la app · MLINKAYUDA lista los comandos\n");
            }
            catch (System.Exception ex)
            {
                Decir("\nVinculosMetrado: no se pudo usar el puerto " + puerto + " (" + ex.Message + "). ¿Hay otro AutoCAD de la misma versión abierto?\n");
            }
        }

        static void Rutas(ApiServidor a)
        {
            a.Ruta("/health", _ => AcadThread.Run(Acciones.Info, 10000, false));
            a.Ruta("/api/estado", _ => AcadThread.Run(Acciones.Info, 10000, false));
            a.Ruta("/api/dibujos", _ => AcadThread.Run(Acciones.DibujosAbiertos, 10000, false));
            a.Ruta("/api/abrir", b => { var ruta = ApiServidor.Str(b, "ruta"); Bloqueo.Comprobar(); return AcadThread.Run(() => Acciones.AbrirDibujo(ruta), 180000, false); });   // abrir y activar no se puede en contexto de comando
            Secciones.Rutas(a);
            a.Ruta("/api/contexto", b => { var dib = ApiServidor.Str(b, "dibujo"); return AcadThread.Leer(() => Contexto(dib), 120000); });
            a.Ruta("/api/objetos", b =>
            {
                var dib = ApiServidor.Str(b, "dibujo");
                var capas = Patron.Compilar(ApiServidor.Str(b, "capas"));
                var tipos = new HashSet<string>(ApiServidor.Lista(b, "tipos"), StringComparer.OrdinalIgnoreCase);
                int max = int.TryParse(ApiServidor.Str(b, "max"), out int m) ? m : 20000;
                return AcadThread.Leer(() =>
                {
                    var l = Todos(dib).Where(c => (capas == null || capas(c.Capa)) && (tipos.Count == 0 || tipos.Contains(c.Tipo))).ToList();
                    return new { total = l.Count, objetos = l.Take(max) };
                }, 120000);
            });
            a.Ruta("/api/propiedades", b =>
            {
                // propiedades de unos objetos (para elegir cuál usar como medida)
                var dib = ApiServidor.Str(b, "dibujo");
                var hs = new HashSet<string>(ApiServidor.Lista(b, "handles"), StringComparer.OrdinalIgnoreCase);
                return AcadThread.Leer(() =>
                {
                    var l = Todos(dib).Where(c => hs.Contains(c.Handle)).ToList();
                    return new { objetos = l.Select(c => new { handle = c.Handle, clase = c.Clase, propiedades = c.Propiedades }).ToList() };
                }, 120000);
            });
            a.Ruta("/api/clases", b =>
            {
                // objetos del dibujo agrupados por clase DXF con las propiedades que tiene cada una
                var dib = ApiServidor.Str(b, "dibujo");
                var capas = Patron.Compilar(ApiServidor.Str(b, "capas"));
                return AcadThread.Leer(() =>
                {
                    var l = Todos(dib).Where(c => capas == null || capas(c.Capa)).ToList();
                    return l.GroupBy(c => c.Clase, StringComparer.OrdinalIgnoreCase).OrderByDescending(g => g.Count()).Select(g => new
                    {
                        clase = g.Key, nombre = ClasesCad.Nombre(g.Key), tipo = g.First().Tipo, objetos = g.Count(),
                        capas = g.GroupBy(c => c.Capa).OrderByDescending(x => x.Count()).Take(8).Select(x => x.Key).ToList(),
                        propiedades = g.Where(c => c.Propiedades != null).SelectMany(c => c.Propiedades)
                                       .GroupBy(kv => kv.Key, StringComparer.OrdinalIgnoreCase)
                                       .Select(x => new { nombre = x.Key, objetos = x.Count(), ejemplos = x.Select(v => v.Value).Distinct().Take(4).ToList() })
                                       .OrderBy(x => x.nombre).ToList(),
                    }).ToList();
                }, 120000);
            });
            a.Ruta("/api/evaluar", b =>
            {
                // { "dibujo": "opcional.dwg", "reglas": [ { "clave": "M. PTE 05!F104", "regla": {...}, "medida": "Volumen", "factor": 1 } ], "detalle": true }
                var dib = ApiServidor.Str(b, "dibujo");
                var items = new List<(string clave, Regla r, Medida def)>();
                var cfg = new Config();
                if (b.TryGetProperty("config", out var jc)) cfg = jc.Deserialize<Config>(ApiServidor.Json) ?? cfg;
                if (b.TryGetProperty("reglas", out var jr) && jr.ValueKind == JsonValueKind.Array)
                    foreach (var x in jr.EnumerateArray())
                    {
                        var r = x.GetProperty("regla").Deserialize<Regla>(ApiServidor.Json);
                        var def = Enum.TryParse<Medida>(ApiServidor.Str(x, "medida") ?? "", true, out var md) ? md : Medida.Valor;
                        items.Add((ApiServidor.Str(x, "clave") ?? "", r, def));
                    }
                bool detalle = ApiServidor.Str(b, "detalle") == "true";
                return AcadThread.Leer(() => Evaluar(items, cfg, detalle, dib), 180000);
            });
            // ir, designar, zona y resaltar necesitan a AutoCAD libre: con un cuadro de diálogo o un comando abierto se responde
            // al momento con el motivo (409) en lugar de quedar esperando hasta el tiempo de espera
            a.Ruta("/api/ir", b =>
            {
                var hs = ApiServidor.Lista(b, "handles");
                var sel = ApiServidor.Str(b, "seleccionar", "true") != "false";
                var dib = ApiServidor.Str(b, "dibujo");
                var mostrarOcultos = ApiServidor.Str(b, "mostrarOcultos", "false") == "true";
                Bloqueo.Comprobar();
                // primero se pasa al dibujo y después se encuadra, ya con él activo; sin contexto de comando, que en segundo plano no arranca
                if (!string.IsNullOrWhiteSpace(dib))
                    dib = AcadThread.Run(() => { var d = Acciones.ResolverDoc(dib); if (d != null) Acciones.Activar(d); return d?.Name ?? dib; }, 20000, false);
                return AcadThread.Run(() => Acciones.Ir(hs, sel, dib, mostrarOcultos), 20000, false);
            });
            a.Ruta("/api/seleccion", _ => AcadThread.Run(Acciones.Seleccion, 10000, false));
            a.Ruta("/api/designar", b => { var m = ApiServidor.Str(b, "mensaje"); Bloqueo.Comprobar(); return AcadThread.Run(() => Acciones.Designar(m), 600000); });
            a.Ruta("/api/zona", _ => { Bloqueo.Comprobar(); return AcadThread.Run(Acciones.Zona, 600000); });
            a.Ruta("/api/cancelar", _ => Bloqueo.Cancelar());
            a.Ruta("/api/resaltar", b =>
            {
                var dib = ApiServidor.Str(b, "dibujo");
                var mapa = new Dictionary<string, short>(StringComparer.OrdinalIgnoreCase);
                if (b.TryGetProperty("mapa", out var jm) && jm.ValueKind == JsonValueKind.Object)
                    foreach (var p in jm.EnumerateObject()) if (p.Value.TryGetInt16(out short c)) mapa[p.Name] = c;
                Bloqueo.Comprobar();
                return AcadThread.Run<object>(() =>
                {
                    var doc = string.IsNullOrWhiteSpace(dib) ? AcCore.DocumentManager.MdiActiveDocument : Acciones.ResolverDoc(dib);
                    if (doc == null) return new { objetos = 0, dibujoNoAbierto = true };
                    Resaltado.Poner(doc.Database, mapa);
                    try { doc.Editor.Regen(); } catch { }
                    return new { objetos = mapa.Count };
                });
            });
        }

        // objetos del dibujo leídos una vez y reutilizados mientras no cambie nada (Vigilante.Cambios cuenta altas, cambios y borrados)
        static readonly Dictionary<Autodesk.AutoCAD.DatabaseServices.Database, (long version, List<Candidato> objetos)> leidos =
            new Dictionary<Autodesk.AutoCAD.DatabaseServices.Database, (long, List<Candidato>)>();

        /// <summary>Todos los objetos del dibujo indicado (o el activo si dibujo es vacío), en caché hasta que cambie. Solo en el hilo de AutoCAD.</summary>
        internal static List<Candidato> Todos(string dibujo = null)
        {
            var db = Db(dibujo);
            long v = System.Threading.Interlocked.Read(ref Vigilante.Cambios);
            if (Vigilante.Activo && leidos.TryGetValue(db, out var c) && c.version == v) return c.objetos;
            var sw = Stopwatch.StartNew();
            var l = Lector.Candidatos(db);
            foreach (var k in leidos.Keys.Where(k => k.IsDisposed).ToList()) leidos.Remove(k);
            leidos[db] = (v, l);
            if (sw.ElapsedMilliseconds > 500) Log("lectura del dibujo: " + l.Count + " objetos en " + sw.ElapsedMilliseconds + " ms");
            return l;
        }

        static Autodesk.AutoCAD.DatabaseServices.Database Db(string dibujo = null)
        {
            if (string.IsNullOrWhiteSpace(dibujo))
                return AcCore.DocumentManager.MdiActiveDocument?.Database ?? throw new InvalidOperationException("No hay un dibujo abierto en AutoCAD.");
            var doc = Acciones.ResolverDoc(dibujo);
            if (doc == null) throw new InvalidOperationException("El dibujo «" + Path.GetFileName(dibujo) + "» no está abierto en AutoCAD.");
            return doc.Database;
        }

        /// <summary>Capas, bloques, layouts y textos del dibujo: lo que el motor usa para proponer reglas.</summary>
        static object Contexto(string dibujo = null)
        {
            var basico = Acciones.Capas(dibujo);
            var textos = Todos(dibujo).Where(c => c.Tipo == Tipos_.Texto && !string.IsNullOrWhiteSpace(c.Texto))
                               .Select(c => c.Texto.Trim()).Where(t => t.Length > 2 && t.Length < 120).Distinct().Take(5000).ToList();
            return new { basico, textos };
        }

        static object Evaluar(List<(string clave, Regla r, Medida def)> items, Config cfg, bool detalle, string dibujo = null)
        {
            var todos = Todos(dibujo);
            var textos = todos.Where(c => c.Tipo == Tipos_.Texto && !string.IsNullOrEmpty(c.Texto)).ToList();
            IEnumerable<Candidato> Cerca(double x, double y, double r) => textos.Where(t => Math.Abs(t.X - x) <= r && Math.Abs(t.Y - y) <= r);
            var res = new List<object>();
            foreach (var (clave, r, def) in items)
            {
                var e = Motor.Evaluar(r, todos, cfg, def, Cerca);
                res.Add(new
                {
                    clave, valor = e.Valor, medida = e.Medida, objetos = e.Objetos.Count, posiciones = e.Posiciones, avisos = e.Avisos,
                    handles = e.Objetos.Select(o => o.Handle).Distinct().ToList(),
                    capas = e.Objetos.Select(o => o.Capa).Distinct().Take(10).ToList(),
                    detalle = detalle ? e.Objetos.Take(200).Select(o => new { o.Handle, o.Tipo, o.Clase, o.Capa, o.Bloque, o.Espacio, medida = o.Medir(e.Medida, r.Propiedad, cfg.Factor), Texto = o.TextoParaFicha() }) : null,
                });
            }
            return new { resultados = res, objetosDibujo = todos.Count };
        }

        internal static void Decir(string s) { try { AcCore.DocumentManager.MdiActiveDocument?.Editor.WriteMessage(s); } catch { } }

        internal static void Log(string s)
        {
            try { File.AppendAllText(Path.Combine(Path.GetTempPath(), "VinculosMetrado.log"), DateTime.Now.ToString("s") + " " + s + Environment.NewLine); } catch { }
        }
    }

    public sealed class Comandos
    {
        [CommandMethod("MLINK", CommandFlags.Modal)]
        [CommandMethod("VMT", CommandFlags.Modal)]
        public void Abrir()
        {
            // la aplicación viaja en el mismo bundle: Contents\App\VinculosMetrado.exe
            var dll = typeof(Plugin).Assembly.Location;
            var exe = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(dll) ?? "", "..", "App", "VinculosMetrado.exe"));
            if (!File.Exists(exe)) { Plugin.Decir("\nNo se encontró la aplicación en " + exe + ". Reinstala VinculosMetrado.\n"); return; }
            try { Process.Start(new ProcessStartInfo(exe, "--puerto " + Plugin.Puerto()) { UseShellExecute = true }); }
            catch (System.Exception ex) { Plugin.Decir("\nNo se pudo abrir la aplicación: " + ex.Message + "\n"); }
        }

        /// <summary>Objetos → celdas: la aplicación muestra qué celdas usan los objetos designados.</summary>
        [CommandMethod("MLINKCELDAS", CommandFlags.Modal | CommandFlags.UsePickSet)]
        [CommandMethod("VMTCELDAS", CommandFlags.Modal | CommandFlags.UsePickSet)]
        public void Celdas()
        {
            var hs = Designar("\nDesigna los objetos para ver sus celdas: ");
            if (hs != null) Enviar("celdas", hs);
        }

        /// <summary>Agrega los objetos designados como fuente de la celda abierta en la aplicación.</summary>
        [CommandMethod("MLINKAGREGAR", CommandFlags.Modal | CommandFlags.UsePickSet)]
        [CommandMethod("VMTAGREGAR", CommandFlags.Modal | CommandFlags.UsePickSet)]
        public void Agregar()
        {
            var hs = Designar("\nDesigna los objetos fuente de la celda abierta en la aplicación: ");
            if (hs != null) Enviar("agregar", hs);
        }

        [CommandMethod("MLINKLIMPIAR", CommandFlags.Modal)]
        [CommandMethod("VMTLIMPIAR", CommandFlags.Modal)]
        public void Limpiar()
        {
            var doc = AcCore.DocumentManager.MdiActiveDocument;
            if (doc == null) return;
            Resaltado.Poner(doc.Database, null);
            doc.Editor.Regen();
            Plugin.Decir("\nResaltado quitado.\n");
        }

        static List<string> Designar(string msg)
        {
            var ed = AcCore.DocumentManager.MdiActiveDocument?.Editor;
            if (ed == null) return null;
            var imp = ed.SelectImplied();
            var ss = imp.Status == Autodesk.AutoCAD.EditorInput.PromptStatus.OK ? imp.Value : null;
            if (ss == null)
            {
                var r = ed.GetSelection(new Autodesk.AutoCAD.EditorInput.PromptSelectionOptions { MessageForAdding = msg });
                if (r.Status != Autodesk.AutoCAD.EditorInput.PromptStatus.OK) return null;
                ss = r.Value;
            }
            return ss.GetObjectIds().Select(id => id.Handle.ToString()).ToList();
        }

        /// <summary>Puerto MCP de la aplicación (preferencias del usuario, 7790 por defecto).</summary>
        static int PuertoApp()
        {
            try
            {
                var p = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "VinculosMetrado", "preferencias.json");
                if (File.Exists(p) && JsonDocument.Parse(File.ReadAllText(p)).RootElement.TryGetProperty("PuertoMcp", out var v) && v.TryGetInt32(out int n) && n > 0) return n;
            }
            catch { }
            return 7790;
        }

        /// <summary>Pasa los objetos a la aplicación. La aplicación responde enseguida y hace el trabajo después, así AutoCAD no queda esperando.</summary>
        static void Enviar(string accion, List<string> hs)
        {
            // primero el Excel vinculado (complemento VMX, 7791); la aplicación VMT (7790) solo si Excel no responde.
            // Así un mismo pedido no se procesa dos veces.
            if (!Enviar(new { accion, handles = hs }, hs.Count + " objeto(s) enviados a ", ("Excel", PuertoExcel()), ("VinculosMetrado", PuertoApp())))
                Plugin.Decir("\nNo está abierto Excel con el complemento de vínculos ni la aplicación VinculosMetrado (VMT). Abre uno de los dos y vuelve a intentarlo.\n");
        }

        /// <summary>Pide al Excel la fila de una sección. La aplicación VMT no trabaja con la hoja de secciones.</summary>
        internal static void EnviarSeccion(string dibujo, string app, string seccion)
        {
            if (!Enviar(new { accion = "seccion", dibujo, app, seccion }, seccion + ": fila mostrada en ", ("Excel", PuertoExcel())))
                Plugin.Decir("\nNo se pudo mostrar la fila. Abre el reporte en Excel con el complemento de vínculos 0.5.0 o posterior.\n");
        }

        /// <summary>Devuelve true si un destino atendió el pedido.</summary>
        static bool Enviar(object pedido, string hecho, params (string nombre, int puerto)[] destinos)
        {
            var cuerpo = JsonSerializer.Serialize(new { jsonrpc = "2.0", id = 1, method = "tools/call", @params = new { name = "vmt_desde_cad", arguments = pedido } });
            Foco.Permitir();   // AutoCAD está en primer plano: deja que el destino también pueda traerse al frente
            foreach (var (nombre, puerto) in destinos)
            {
                try
                {
                    var r = Http.PostAsync("http://localhost:" + puerto + "/mcp", new System.Net.Http.StringContent(cuerpo, System.Text.Encoding.UTF8, "application/json")).GetAwaiter().GetResult();
                    var j = JsonDocument.Parse(r.Content.ReadAsStringAsync().GetAwaiter().GetResult()).RootElement;
                    if (!j.TryGetProperty("result", out var res)) continue;
                    var texto = res.TryGetProperty("content", out var c) && c.GetArrayLength() > 0 && c[0].TryGetProperty("text", out var t) ? t.GetString() : "";
                    if (res.TryGetProperty("isError", out var e) && e.GetBoolean())
                    {
                        Plugin.Decir("\n" + nombre + ": " + texto + "\n");
                        continue;
                    }
                    Plugin.Decir("\n" + hecho + nombre + ".\n");
                    // la respuesta trae la ventana del destino: pasa a ser la activa, con el cursor en su centro
                    try { using (var d = JsonDocument.Parse(texto)) Foco.Traer(d.RootElement); } catch { }
                    return true;
                }
                catch (System.Exception) { }
            }
            return false;
        }

        // un solo cliente para todos los envíos: sin abrir conexiones nuevas cada vez
        static readonly System.Net.Http.HttpClient Http = new System.Net.Http.HttpClient { Timeout = TimeSpan.FromSeconds(3) };

        internal static int PuertoExcel()
        {
            try
            {
                var p = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "VinculosMetrado", "excel.json");
                if (File.Exists(p) && JsonDocument.Parse(File.ReadAllText(p)).RootElement.TryGetProperty("Puerto", out var v) && v.TryGetInt32(out int n) && n > 0) return n;
            }
            catch { }
            return 7791;
        }

        [CommandMethod("MLINKCONECTOR", CommandFlags.Modal)]
        [CommandMethod("VMTCONECTOR", CommandFlags.Modal)]
        public void Estado()
        {
            if (Plugin.Api != null && Plugin.Api.Activo) Plugin.Decir("\nConector activo en " + Plugin.Api.Url + "\n");
            else Plugin.Iniciar();
        }

        /// <summary>Vuelca a un JSON (ruta en VMT_VOLCAR_SALIDA o %TEMP%\VinculosMetrado_objetos.json) los objetos tal como los lee el conector.</summary>
        [CommandMethod("VMTVOLCAR", CommandFlags.Modal)]
        public void Volcar()
        {
            try
            {
                var db = AcCore.DocumentManager.MdiActiveDocument.Database;
                var l = Lector.Candidatos(db);
                var envRuta = Environment.GetEnvironmentVariable("VMT_VOLCAR_SALIDA");
                var ruta = !string.IsNullOrWhiteSpace(envRuta) ? envRuta.Trim() : Path.Combine(Path.GetTempPath(), "VinculosMetrado_objetos.json");
                var dir = Path.GetDirectoryName(ruta);
                if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(ruta, JsonSerializer.Serialize(l, ApiServidor.Json), new System.Text.UTF8Encoding(false));
                // regla de prueba opcional en %TEMP%\VinculosMetrado_regla.json → resultado en VinculosMetrado_resultado.json
                var rr = Path.Combine(Path.GetTempPath(), "VinculosMetrado_regla.json");
                if (File.Exists(rr))
                {
                    var r = JsonSerializer.Deserialize<Regla>(File.ReadAllText(rr), ApiServidor.Json);
                    var textos = l.Where(c => c.Tipo == Tipos_.Texto).ToList();
                    var e = Motor.Evaluar(r, l, new Config(), Medida.Valor, (x, y, rad) => textos.Where(t => Math.Abs(t.X - x) <= rad && Math.Abs(t.Y - y) <= rad));
                    File.WriteAllText(Path.Combine(Path.GetTempPath(), "VinculosMetrado_resultado.json"),
                        JsonSerializer.Serialize(new { e.Valor, e.Medida, objetos = e.Objetos.Select(o => o.Handle), e.Posiciones, e.Avisos }, ApiServidor.Json));
                }
                Plugin.Decir("\n" + l.Count + " objeto(s) volcados en " + ruta + "\n");
            }
            catch (System.Exception ex) { Plugin.Decir("\nVMTVOLCAR: " + ex.Message + "\n"); }
        }

        /// <summary>Lo lanza el conector al terminar un comando que editó objetos vinculados (modo Con confirmación).</summary>
        [CommandMethod("VMTMARCAR", CommandFlags.Modal | CommandFlags.NoHistory | CommandFlags.NoUndoMarker)]
        public void Marcar()
        {
            var hs = Vigilante.TomarPendientes();
            var ed = AcCore.DocumentManager.MdiActiveDocument?.Editor;
            if (hs.Count == 0 || ed == null) return;
            var celdas = Vigilante.Celdas(hs);
            var pko = new Autodesk.AutoCAD.EditorInput.PromptKeywordOptions("\nCambio en " + (hs.Count == 1 ? "objeto vinculado " + hs[0] : hs.Count + " objetos vinculados") + (celdas.Length > 0 ? " (" + celdas + ")" : ""))
            { AllowNone = true, AppendKeywordsToMessage = true };
            foreach (var k in new[] { "Aprobar", "Pendiente", "Omitir" }) pko.Keywords.Add(k, k, k);
            var ultima = new[] { "Aprobar", "Pendiente", "Omitir" }.Contains(Vigilante.Pref.UltimaOpcion) ? Vigilante.Pref.UltimaOpcion : "Aprobar";
            pko.Keywords.Default = ultima;
            var r = ed.GetKeywords(pko);
            if (r.Status == Autodesk.AutoCAD.EditorInput.PromptStatus.Cancel || r.Status == Autodesk.AutoCAD.EditorInput.PromptStatus.Error) return;
            var op = r.Status == Autodesk.AutoCAD.EditorInput.PromptStatus.OK && !string.IsNullOrEmpty(r.StringResult) ? r.StringResult : ultima;
            if (op != Vigilante.Pref.UltimaOpcion) { Vigilante.Pref.UltimaOpcion = op; Vigilante.Pref.Guardar(); }
            if (op == "Omitir") return;
            var error = Vigilante.EnviarMarca(hs, op == "Aprobar" ? Revision.Aprobado : Revision.Pendiente, "cad");
            Plugin.Decir(error != null ? "\n" + error + " El cambio no quedó marcado.\n" : "\n" + hs.Count + " objeto(s) " + (op == "Aprobar" ? "aprobados" : "pendientes") + " en Excel.\n");
        }

        /// <summary>Marca a mano el estado de revisión de los objetos designados.</summary>
        [CommandMethod("MLINKESTADO", CommandFlags.Modal | CommandFlags.UsePickSet)]
        [CommandMethod("VMTESTADO", CommandFlags.Modal | CommandFlags.UsePickSet)]
        public void EstadoObjeto()
        {
            var hs = Designar("\nDesigna los objetos vinculados a marcar: ");
            var ed = AcCore.DocumentManager.MdiActiveDocument?.Editor;
            if (hs == null || ed == null) return;
            var vinc = hs.Where(h => Vigilante.De(h) != null).ToList();
            if (vinc.Count == 0) { Plugin.Decir("\nNinguno de los objetos está vinculado a una celda del Excel abierto.\n"); return; }
            var pko = new Autodesk.AutoCAD.EditorInput.PromptKeywordOptions("\nEstado de " + vinc.Count + " objeto(s) (" + Vigilante.Celdas(vinc) + ")") { AllowNone = false, AppendKeywordsToMessage = true };
            foreach (var k in new[] { "Aprobado", "Pendiente", "Actualizado", "Limpiar" }) pko.Keywords.Add(k, k, k);
            pko.Keywords.Default = "Aprobado";
            var r = ed.GetKeywords(pko);
            if (r.Status != Autodesk.AutoCAD.EditorInput.PromptStatus.OK) return;
            var error = Vigilante.EnviarMarca(vinc, r.StringResult == "Limpiar" ? "" : r.StringResult, "cad-manual");
            Plugin.Decir(error != null ? "\n" + error + "\n" : "\n" + vinc.Count + " objeto(s): " + (r.StringResult == "Limpiar" ? "sin marca" : r.StringResult.ToLowerInvariant()) + ".\n");
        }

        /// <summary>Modo de los cambios en objetos vinculados desde la línea de comandos.</summary>
        [CommandMethod("MLINKCAMBIOS", CommandFlags.Modal)]
        [CommandMethod("VMTCAMBIOS", CommandFlags.Modal)]
        public void Cambios()
        {
            var ed = AcCore.DocumentManager.MdiActiveDocument?.Editor;
            if (ed == null) return;
            var pko = new Autodesk.AutoCAD.EditorInput.PromptKeywordOptions("\nCambios en objetos vinculados") { AllowNone = true, AppendKeywordsToMessage = true };
            pko.Keywords.Add("Confirmacion", "Confirmacion", "Confirmación");
            pko.Keywords.Add("Desactivado", "Desactivado", "Desactivado");
            pko.Keywords.Default = Vigilante.Pref.ConConfirmacion ? "Confirmacion" : "Desactivado";
            var r = ed.GetKeywords(pko);
            if (r.Status != Autodesk.AutoCAD.EditorInput.PromptStatus.OK) return;
            Vigilante.Pref.ModoCambios = r.StringResult;
            Vigilante.Pref.Guardar();
            try { Cinta.Crear(); } catch { }
            Plugin.Decir("\nCambios en objetos vinculados: " + (Vigilante.Pref.ConConfirmacion ? "con confirmación" : "desactivado") + ".\n");
        }

        [CommandMethod("MLINKAYUDA", CommandFlags.Modal)]
        [CommandMethod("VMTAYUDA", CommandFlags.Modal)]
        public void Ayuda() => Plugin.Decir("\n--- MLINK CAD (VinculosMetrado) " + Plugin.Version + " ---" +
            "\nMLINK / VMT          Abre la aplicación MLINK" +
            "\nMLINKCELDAS / VMTCELDAS    Objetos → celdas en Excel / MLINK" +
            "\nMLINKAGREGAR / VMTAGREGAR  Agrega los objetos designados a la celda activa" +
            "\nMLINKLIMPIAR / VMTLIMPIAR  Quita el resaltado de objetos" +
            "\nMLINKCONECTOR / VMTCONECTOR Estado del conector (soporte Multi-DWG)" +
            "\nVMTVOLCAR                  Vuelca a %TEMP% los objetos leídos por el conector" +
            "\nMLINKESTADO / VMTESTADO    Marca los objetos designados (Aprobado/Pendiente/Actualizado)" +
            "\nMLINKCAMBIOS / VMTCAMBIOS  Modo confirmación al editar objetos vinculados" +
            "\nMLINKSEC / VMTSEC          Paleta de revisión por secciones" +
            "\nMLINKSECMARCAR / VMTSECMARCAR  Marca el estado de las secciones designadas" +
            "\nMLINKSECIR / VMTSECIR      Encuadra una sección por su nombre" +
            "\nMLINKSECEXCEL / VMTSECEXCEL  Va a la fila de la sección en el reporte abierto en Excel" +
            "\nMLINKSECEXPORTAR / VMTSECEXPORTAR  Guarda las marcas en <dibujo>_REVISION.csv" +
            "\nMLINKREV / VMTREV          Paleta de revisión por grupos de elementos (doble clic + aviso ocultos)" +
            "\nMLINKAYUDA / VMTAYUDA      Esta lista\n");
    }
}
