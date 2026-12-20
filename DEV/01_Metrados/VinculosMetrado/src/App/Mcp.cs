// Servidor MCP de la aplicación (Streamable HTTP sin estado, solo localhost, puerto 7790): Claude ve y edita lo que muestra la ventana.
// Mismo esquema que AutoCAD-MCP (DEV/08_IA/AutoCAD-MCP). Las herramientas corren en el hilo de la ventana, así la vista se actualiza al momento.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading;
using System.Threading.Tasks;

namespace VinculosMetrado
{
    public sealed class Herramienta
    {
        public string Nombre, Titulo, Descripcion;
        public JsonObject Esquema;
        public bool SoloLectura, Destructiva;
        public Func<JsonElement, Task<object>> Ejecutar;
    }

    public sealed class ServidorMcp
    {
        public const int PuertoPorDefecto = 7790;
        static readonly JsonSerializerOptions Opc = new JsonSerializerOptions { Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping };
        static readonly string[] Protocolos = { "2025-11-25", "2025-06-18", "2025-03-26", "2024-11-05" };

        readonly Dictionary<string, Herramienta> herramientas;
        readonly Func<Func<Task<object>>, Task<object>> enUi;
        readonly Action<string> log;
        readonly SemaphoreSlim cerrojo = new SemaphoreSlim(1, 1);
        HttpListener listener;
        public int Puerto { get; private set; }
        public string Url => "http://localhost:" + Puerto + "/mcp";
        public bool Activo => listener != null && listener.IsListening;

        public ServidorMcp(IEnumerable<Herramienta> hs, Func<Func<Task<object>>, Task<object>> enUi, Action<string> log)
        {
            herramientas = hs.ToDictionary(h => h.Nombre);
            this.enUi = enUi;
            this.log = log ?? (_ => { });
        }

        public void Iniciar(int puerto)
        {
            Puerto = puerto;
            var l = new HttpListener();
            l.Prefixes.Add("http://localhost:" + puerto + "/");
            l.Start();
            listener = l;
            new Thread(() =>
            {
                while (l.IsListening)
                {
                    HttpListenerContext ctx;
                    try { ctx = l.GetContext(); } catch { break; }
                    _ = Task.Run(() => Atender(ctx));
                }
            }) { IsBackground = true, Name = "VMT-MCP" }.Start();
        }

        public void Detener() { try { listener?.Stop(); listener?.Close(); } catch { } listener = null; }

        async Task Atender(HttpListenerContext ctx)
        {
            try
            {
                var req = ctx.Request;
                var origen = req.Headers["Origin"];
                if (!string.IsNullOrEmpty(origen) && !(origen.StartsWith("http://localhost") || origen.StartsWith("http://127.0.0.1")))
                { Responder(ctx, 403, "text/plain", "Origen no permitido"); return; }
                var ruta = req.Url.AbsolutePath.TrimEnd('/');
                if (req.HttpMethod == "GET" && (ruta == "" || ruta == "/health"))
                { Responder(ctx, 200, "application/json", JsonSerializer.Serialize(new { server = "vinculos-metrado", mcp = Url, tools = herramientas.Count })); return; }
                if (ruta != "/mcp") { Responder(ctx, 404, "text/plain", "Use " + Url); return; }
                if (req.HttpMethod != "POST") { ctx.Response.AddHeader("Allow", "POST"); Responder(ctx, 405, "text/plain", "Solo POST"); return; }
                string cuerpo;
                using (var r = new StreamReader(req.InputStream, new UTF8Encoding(false))) cuerpo = await r.ReadToEndAsync();
                var resp = await Mensaje(cuerpo);
                if (resp == null) { ctx.Response.StatusCode = 202; ctx.Response.Close(); return; }
                Responder(ctx, 200, "application/json", resp);
            }
            catch (Exception ex)
            {
                log("MCP: " + ex);
                try { Responder(ctx, 500, "text/plain", ex.Message); } catch { }
            }
        }

        static void Responder(HttpListenerContext ctx, int estado, string tipo, string texto)
        {
            var b = new UTF8Encoding(false).GetBytes(texto ?? "");
            ctx.Response.StatusCode = estado;
            ctx.Response.ContentType = tipo + "; charset=utf-8";
            ctx.Response.ContentLength64 = b.Length;
            ctx.Response.OutputStream.Write(b, 0, b.Length);
            ctx.Response.Close();
        }

        public async Task<string> Mensaje(string cuerpo)
        {
            JsonNode raiz;
            try { raiz = JsonNode.Parse(cuerpo); }
            catch (Exception ex) { return Error(null, -32700, "JSON inválido: " + ex.Message).ToJsonString(Opc); }
            if (raiz is JsonArray lote)
            {
                var res = new JsonArray();
                foreach (var m in lote) { var r = await Uno(m as JsonObject); if (r != null) res.Add(r); }
                return res.Count == 0 ? null : res.ToJsonString(Opc);
            }
            var u = await Uno(raiz as JsonObject);
            return u?.ToJsonString(Opc);
        }

        async Task<JsonObject> Uno(JsonObject m)
        {
            if (m == null) return Error(null, -32600, "Solicitud inválida");
            var metodo = (string)m["method"];
            if (metodo == null) return null;
            if (!m.ContainsKey("id")) return null;        // notificación
            var id = m["id"]?.DeepClone();
            var p = m["params"] as JsonObject ?? new JsonObject();
            try
            {
                switch (metodo)
                {
                    case "initialize":
                        try { var ci = (string)p["clientInfo"]?["name"]; if (!string.IsNullOrWhiteSpace(ci)) Cliente.Nombre = ci; } catch { }
                        var pv = (string)p["protocolVersion"];
                        return Ok(id, new JsonObject
                        {
                            ["protocolVersion"] = Protocolos.Contains(pv) ? pv : Protocolos[0],
                            ["capabilities"] = new JsonObject { ["tools"] = new JsonObject { ["listChanged"] = false } },
                            ["serverInfo"] = new JsonObject { ["name"] = "vinculos-metrado", ["version"] = App.Version },
                            ["instructions"] = Instrucciones,
                        });
                    case "ping": return Ok(id, new JsonObject());
                    case "tools/list":
                        var arr = new JsonArray();
                        foreach (var h in herramientas.Values)
                            arr.Add(new JsonObject
                            {
                                ["name"] = h.Nombre, ["title"] = h.Titulo, ["description"] = h.Descripcion,
                                ["inputSchema"] = h.Esquema?.DeepClone() ?? new JsonObject { ["type"] = "object", ["properties"] = new JsonObject() },
                                ["annotations"] = new JsonObject { ["title"] = h.Titulo, ["readOnlyHint"] = h.SoloLectura, ["destructiveHint"] = h.Destructiva, ["openWorldHint"] = false },
                            });
                        return Ok(id, new JsonObject { ["tools"] = arr });
                    case "tools/call": return Ok(id, await Llamar(p));
                    case "resources/list": return Ok(id, new JsonObject { ["resources"] = new JsonArray() });
                    case "prompts/list": return Ok(id, new JsonObject { ["prompts"] = new JsonArray() });
                    default: return Error(id, -32601, "Método no soportado: " + metodo);
                }
            }
            catch (Exception ex) { return Error(id, -32603, ex.Message); }
        }

        async Task<JsonObject> Llamar(JsonObject p)
        {
            var nombre = (string)p["name"];
            if (nombre == null || !herramientas.TryGetValue(nombre, out var h)) throw new InvalidOperationException("Herramienta desconocida: " + nombre);
            var args = JsonSerializer.SerializeToElement(p["arguments"] ?? new JsonObject());
            string texto; bool error = false;
            await cerrojo.WaitAsync();
            try
            {
                var r = await enUi(() => h.Ejecutar(args));
                texto = r as string ?? JsonSerializer.Serialize(r, ClienteCad.Json);
            }
            catch (Exception ex)
            {
                var e = ex is AggregateException a && a.InnerException != null ? a.InnerException : ex;
                texto = e.Message; error = true;
                log("tool " + nombre + ": " + e);
            }
            finally { cerrojo.Release(); }
            return new JsonObject { ["content"] = new JsonArray(new JsonObject { ["type"] = "text", ["text"] = texto }), ["isError"] = error };
        }

        static JsonObject Ok(JsonNode id, JsonNode res) => new JsonObject { ["jsonrpc"] = "2.0", ["id"] = id, ["result"] = res };
        static JsonObject Error(JsonNode id, int code, string msg) =>
            new JsonObject { ["jsonrpc"] = "2.0", ["id"] = id, ["error"] = new JsonObject { ["code"] = code, ["message"] = msg } };

        public const string Instrucciones =
            "VinculosMetrado vincula celdas de un Excel de metrados con los objetos de AutoCAD / Civil 3D que son su fuente. " +
            "Cada celda tiene una REGLA POR CRITERIO (capas, tipos, bloques, zona, texto cercano, objetos fijos) y una medida (Longitud, Area, Volumen, Conteo, Valor, Propiedad). " +
            "No busques objetos cuyo valor se parezca al del Excel: decide por criterio qué objetos son la fuente. " +
            "Flujo: vmt_estado → vmt_partidas → vmt_celdas(partida) → vmt_clases/vmt_capas para conocer el dibujo → vmt_regla_poner → vmt_probar → (el usuario confirma) → vmt_escribir. " +
            "Las reglas que pongas quedan como 'Propuesta' salvo que el usuario pida confirmarlas. vmt_escribir sin confirmar=true solo devuelve el plan; nunca escribas sin que el usuario lo haya pedido. " +
            "Celdas: 'F31', 'F31.2' (2.º número dentro de la fórmula) o 'Hoja!F31'. Patrones de capa: * ? , ! =.";
    }

    /// <summary>Catálogo de herramientas MCP sobre la sesión de la aplicación.</summary>
    public static class Herramientas
    {
        static JsonObject Obj(params (string n, string tipo, string desc)[] props) => ObjReq(null, props);
        static JsonObject ObjReq(string[] req, params (string n, string tipo, string desc)[] props)
        {
            var p = new JsonObject();
            foreach (var (n, tipo, desc) in props)
            {
                if (tipo == "string[]") p[n] = new JsonObject { ["type"] = "array", ["items"] = new JsonObject { ["type"] = "string" }, ["description"] = desc };
                else if (tipo == "object") p[n] = new JsonObject { ["type"] = "object", ["description"] = desc, ["additionalProperties"] = true };
                else p[n] = new JsonObject { ["type"] = tipo, ["description"] = desc };
            }
            var o = new JsonObject { ["type"] = "object", ["properties"] = p };
            if (req != null) o["required"] = new JsonArray(req.Select(x => (JsonNode)x).ToArray());
            return o;
        }

        static string S(JsonElement e, string k) => e.ValueKind == JsonValueKind.Object && e.TryGetProperty(k, out var v) ? (v.ValueKind == JsonValueKind.String ? v.GetString() : v.ValueKind is JsonValueKind.Null or JsonValueKind.Undefined ? null : v.GetRawText()) : null;
        static bool B(JsonElement e, string k) => e.ValueKind == JsonValueKind.Object && e.TryGetProperty(k, out var v) && (v.ValueKind == JsonValueKind.True || (v.ValueKind == JsonValueKind.String && v.GetString() == "true"));
        static List<string> L(JsonElement e, string k)
        {
            var r = new List<string>();
            if (e.ValueKind == JsonValueKind.Object && e.TryGetProperty(k, out var v))
            {
                if (v.ValueKind == JsonValueKind.Array) foreach (var x in v.EnumerateArray()) r.Add(x.ValueKind == JsonValueKind.String ? x.GetString() : x.GetRawText());
                else if (v.ValueKind == JsonValueKind.String) r.AddRange(v.GetString().Split(new[] { ',', ';', ' ' }, StringSplitOptions.RemoveEmptyEntries));
            }
            return r;
        }

        static object Fila(Sesion s, DatoXl d)
        {
            var c = s.Celda(d);
            s.Resultados.TryGetValue(d.Clave, out var r);
            return new
            {
                celda = d.Etiqueta, clave = d.Clave, grupo = d.Grupo, elemento = d.Elemento, columna = d.Encabezado, unidad = d.Unidad,
                excel = d.Valor, formula = d.Formula, medido = r?.Valor, objetos = r?.Objetos, estado = Comparar.Texto(s.Estado(d)).Substring(2),
                regla = c?.Regla.Resumen(), estadoRegla = c?.Regla.Estado.ToString(), autor = c?.Regla.Autor,
            };
        }

        static List<DatoXl> Seleccion(Sesion s, JsonElement a)
        {
            var celdas = L(a, "celdas");
            if (celdas.Count > 0) return celdas.Select(x => s.DatoPorClave(x) ?? throw new ArgumentException("Celda no válida: " + x)).ToList();
            var part = S(a, "partida");
            if (!string.IsNullOrEmpty(part)) return s.DatosDe(s.Partida(part) ?? throw new ArgumentException("No hay partida " + part)).ToList();
            return s.Partidas.SelectMany(s.DatosDe).ToList();
        }

        static void ExigirExcel(Sesion s) { if (s.Libro == null) throw new InvalidOperationException("No hay un Excel abierto en VinculosMetrado. Pide al usuario que lo abra (o usa vmt_abrir)."); }

        public static List<Herramienta> Crear(Sesion s, Func<DatoXl, Task> mostrar, Action<string, List<string>> desdeCad = null) => new List<Herramienta>
        {
            new Herramienta
            {
                Nombre = "vmt_estado", Titulo = "Estado", SoloLectura = true,
                Descripcion = "Excel, hoja, dibujo conectado, configuración (tolerancias, factor de unidades) y resumen de reglas.",
                Ejecutar = async _ => new
                {
                    excel = s.RutaExcel, hoja = s.Hoja, hojas = s.Libro?.NombresHojas, cad = s.Cad.Conectado ? s.Cad.Producto + " · " + s.Cad.Dibujo : "sin conexión",
                    config = s.Cfg, partidas = s.Partidas.Count, reglas = s.Proyecto.Celdas.Count,
                    confirmadas = s.Proyecto.Celdas.Count(c => c.Regla.Estado == EstadoRegla.Confirmada), avisos = s.Avisos,
                    catalogoCapas = s.Catalogo != null,
                },
            },
            new Herramienta
            {
                Nombre = "vmt_abrir", Titulo = "Abrir Excel",
                Descripcion = "Abre un Excel de metrados (solo lectura del archivo; las reglas se guardan en <excel>.vmt.json).",
                Esquema = ObjReq(new[] { "ruta" }, ("ruta", "string", "Ruta completa del .xlsx"), ("hoja", "string", "Hoja de metrado (opcional)")),
                Ejecutar = async a => { s.AbrirExcel(S(a, "ruta"), S(a, "hoja")); return new { hoja = s.Hoja, partidas = s.Partidas.Count }; },
            },
            new Herramienta
            {
                Nombre = "vmt_partidas", Titulo = "Partidas", SoloLectura = true,
                Descripcion = "Lista las partidas de la hoja con su unidad, filas, n.º de datos y cuántos tienen regla / están OK.",
                Ejecutar = async _ =>
                {
                    ExigirExcel(s);
                    return s.Partidas.Select(p =>
                    {
                        var ds = s.DatosDe(p).ToList();
                        return new { codigo = p.Codigo, nombre = p.Nombre, unidad = p.Unidad, filas = p.FilaIni + "-" + p.FilaFin, datos = ds.Count,
                                     conRegla = ds.Count(d => s.Celda(d) != null), ok = ds.Count(d => s.Estado(d) == EstadoDato.Ok), difieren = ds.Count(d => s.Estado(d) == EstadoDato.Difiere) };
                    }).ToList();
                },
            },
            new Herramienta
            {
                Nombre = "vmt_celdas", Titulo = "Celdas de una partida", SoloLectura = true,
                Descripcion = "Datos (celdas) de una partida o de celdas sueltas: valor del Excel, fórmula, regla, valor medido y estado. También sirve para cualquier celda fuera de las columnas de medida.",
                Esquema = Obj(("partida", "string", "Código de la partida, p. ej. 501.E"), ("celdas", "string[]", "Celdas: F31, F31.2, Hoja!F31")),
                Ejecutar = async a => { ExigirExcel(s); return Seleccion(s, a).Select(d => Fila(s, d)).ToList(); },
            },
            new Herramienta
            {
                Nombre = "vmt_capas", Titulo = "Capas, bloques y layouts del dibujo", SoloLectura = true,
                Descripcion = "Capas (con encendida/inutilizada), bloques y layouts del dibujo activo en AutoCAD / Civil 3D.",
                Ejecutar = async _ => { var j = await s.Contexto(true); return j.GetProperty("basico").Clone(); },
            },
            new Herramienta
            {
                Nombre = "vmt_clases", Titulo = "Objetos y propiedades del dibujo", SoloLectura = true,
                Descripcion = "Lista los objetos del dibujo por clase DXF (DIMENSION, MULTILEADER, INSERT, LWPOLYLINE, AECC_*…) con su cantidad, capas y las propiedades que se pueden medir o filtrar (Medicion, TextoCota, atributos, propiedades dinámicas, propiedades de Civil 3D…). Úsalo antes de poner 'objetos', 'filtro' o medida 'Propiedad' en una regla.",
                Esquema = Obj(("capas", "string", "Patrón de capas para limitar (opcional)")),
                Ejecutar = async a => { await s.CargarClases(S(a, "capas")); s.Avisar(); return s.Clases; },
            },
            new Herramienta
            {
                Nombre = "vmt_objetos", Titulo = "Objetos del dibujo", SoloLectura = true,
                Descripcion = "Objetos del dibujo filtrados por capa y tipo, con sus medidas (longitud, área, volumen, valor), espacio y posición.",
                Esquema = Obj(("capas", "string", "Patrón de capas: *-EXC*, !*TXT*"), ("tipos", "string[]", "Linea, Polilinea, Arco, Circulo, Hatch, Region, Solido3d, Bloque, Cota, Texto, Punto, Civil"), ("max", "integer", "Máximo a devolver (200)")),
                Ejecutar = async a =>
                {
                    var j = await s.Cad.Post("/api/objetos", new { capas = S(a, "capas"), tipos = L(a, "tipos"), max = S(a, "max") ?? "200" });
                    return j;
                },
            },
            new Herramienta
            {
                Nombre = "vmt_regla_ver", Titulo = "Ver regla", SoloLectura = true,
                Descripcion = "Regla completa (JSON) de una celda.",
                Esquema = ObjReq(new[] { "celda" }, ("celda", "string", "F31, F31.2 o Hoja!F31")),
                Ejecutar = async a => { ExigirExcel(s); var d = s.DatoPorClave(S(a, "celda")); var c = s.Celda(d); return c == null ? (object)"La celda no tiene regla." : new { celda = Fila(s, d), regla = c.Regla }; },
            },
            new Herramienta
            {
                Nombre = "vmt_regla_poner", Titulo = "Poner regla",
                Descripcion = "Crea o reemplaza la regla de una o varias celdas. Campos: capas, objetos[] (clases DXF: DIMENSION, MULTILEADER, INSERT, AECC_*; ver vmt_clases), filtro (NOMBRE=patrón; Prop>n), tipos[], bloques, espacio (Model|layout|*), zona [[x,y]...], zonaNombre, textoCerca, radioTexto, soloVisibles, handles[] (objetos fijos), medida, agregacion (Suma|Promedio|Conteo|Maximo), propiedad, factor, decimales, motivo. Queda 'Propuesta' salvo confirmar=true (solo si el usuario lo pidió).",
                Esquema = ObjReq(new[] { "regla" }, ("celda", "string", "Celda"), ("celdas", "string[]", "Varias celdas con la misma regla"), ("regla", "object", "La regla (los campos que no pongas quedan por defecto)"), ("confirmar", "boolean", "Marcar como confirmada")),
                Ejecutar = async a =>
                {
                    ExigirExcel(s);
                    var claves = L(a, "celdas"); var una = S(a, "celda"); if (una != null) claves.Add(una);
                    if (claves.Count == 0) throw new ArgumentException("Falta celda o celdas.");
                    var res = new List<object>();
                    foreach (var k in claves)
                    {
                        var d = s.DatoPorClave(k) ?? throw new ArgumentException("Celda no válida: " + k);
                        var r = a.GetProperty("regla").Deserialize<Regla>(ClienteCad.Json);
                        r.Autor = Cliente.Nombre; r.Sub = d.Sub;
                        r.Estado = B(a, "confirmar") ? EstadoRegla.Confirmada : EstadoRegla.Propuesta;
                        if (r.Medida == Medida.Auto) r.Medida = d.MedidaSugerida;
                        s.PonerRegla(d, r);
                        res.Add(new { celda = d.Etiqueta, regla = r.Resumen() });
                    }
                    if (claves.Count == 1) await mostrar(s.DatoPorClave(claves[0]));
                    return res;
                },
            },
            new Herramienta
            {
                Nombre = "vmt_regla_quitar", Titulo = "Quitar regla", Destructiva = true,
                Descripcion = "Quita la regla de una o varias celdas (no toca el Excel).",
                Esquema = Obj(("celdas", "string[]", "Celdas")),
                Ejecutar = async a => { ExigirExcel(s); return L(a, "celdas").Count(k => { var d = s.DatoPorClave(k); return d != null && s.QuitarRegla(d); }) + " regla(s) quitadas"; },
            },
            new Herramienta
            {
                Nombre = "vmt_proponer", Titulo = "Proponer reglas",
                Descripcion = "El motor propone reglas por criterio (catálogo de capas NomCapas, nombres de capa y bloques, texto cercano del grupo) para las celdas sin regla de una partida o de todas. No usa el valor del Excel.",
                Esquema = Obj(("partida", "string", "Código de partida (vacío = todas)"), ("celdas", "string[]", "Celdas concretas"), ("reemplazar", "boolean", "Reemplazar propuestas existentes (nunca las confirmadas)")),
                Ejecutar = async a => { ExigirExcel(s); var n = await s.Proponer(Seleccion(s, a), B(a, "reemplazar")); return n + " regla(s) propuesta(s)"; },
            },
            new Herramienta
            {
                Nombre = "vmt_probar", Titulo = "Medir (probar reglas)", SoloLectura = true,
                Descripcion = "Evalúa las reglas en el dibujo y devuelve valor medido, objetos, avisos y estado frente al Excel. Con detalle=true incluye cada objeto.",
                Esquema = Obj(("partida", "string", "Código de partida"), ("celdas", "string[]", "Celdas"), ("detalle", "boolean", "Incluir objetos")),
                Ejecutar = async a =>
                {
                    ExigirExcel(s);
                    var ds = Seleccion(s, a);
                    await s.Evaluar(ds, B(a, "detalle"));
                    return ds.Where(d => s.Celda(d) != null).Select(d =>
                    {
                        s.Resultados.TryGetValue(d.Clave, out var r);
                        return new { fila = Fila(s, d), avisos = r?.Avisos, capas = r?.Capas, detalle = r?.Detalle };
                    }).ToList();
                },
            },
            new Herramienta
            {
                Nombre = "vmt_confirmar", Titulo = "Confirmar reglas",
                Descripcion = "Marca reglas como confirmadas. Úsalo solo cuando el usuario lo pida.",
                Esquema = Obj(("partida", "string", "Código de partida"), ("celdas", "string[]", "Celdas")),
                Ejecutar = async a => { ExigirExcel(s); return s.Confirmar(Seleccion(s, a)) + " regla(s) confirmadas"; },
            },
            new Herramienta
            {
                Nombre = "vmt_ir", Titulo = "Ir a la celda / objetos",
                Descripcion = "Muestra la celda en la ventana y selecciona y encuadra sus objetos en AutoCAD (cambia de layout si hace falta). Con handles, va a esos objetos.",
                Esquema = Obj(("celda", "string", "Celda"), ("handles", "string[]", "Handles de objetos")),
                Ejecutar = async a =>
                {
                    var hs = L(a, "handles");
                    var k = S(a, "celda");
                    if (k != null)
                    {
                        var d = s.DatoPorClave(k) ?? throw new ArgumentException("Celda no válida");
                        await mostrar(d);
                        if (hs.Count == 0) { if (!s.Resultados.ContainsKey(d.Clave)) await s.Evaluar(new[] { d }); if (s.Resultados.TryGetValue(d.Clave, out var r)) hs = r.Handles; }
                    }
                    return hs.Count == 0 ? (object)"Sin objetos." : await s.Cad.Ir(hs, false);
                },
            },
            new Herramienta
            {
                Nombre = "vmt_celdas_de_objeto", Titulo = "Celdas de un objeto", SoloLectura = true,
                Descripcion = "Qué celdas usan un objeto (por handle, o la selección actual de AutoCAD), según la última medición.",
                Esquema = Obj(("handles", "string[]", "Handles (vacío = selección actual)")),
                Ejecutar = async a =>
                {
                    var hs = L(a, "handles"); if (hs.Count == 0) hs = await s.Cad.Seleccion();
                    if (s.Resultados.Count == 0) await s.Evaluar(s.Partidas.SelectMany(s.DatosDe));
                    return hs.ToDictionary(h => h, h => s.CeldasDeObjeto(h).Select(d => d.Partida?.Codigo + " " + d.Etiqueta + " " + d.Descripcion).ToList());
                },
            },
            new Herramienta
            {
                Nombre = "vmt_desde_cad", Titulo = "Pedido desde AutoCAD", SoloLectura = true,
                Descripcion = "Lo usa la cinta de AutoCAD. accion=celdas: la ventana muestra las celdas que usan los objetos; accion=agregar: los agrega como fuente de la celda abierta. Responde enseguida.",
                Esquema = Obj(("accion", "string", "celdas | agregar"), ("handles", "string[]", "Handles de los objetos")),
                Ejecutar = async a =>
                {
                    var hs = L(a, "handles");
                    if (hs.Count == 0) throw new ArgumentException("No se recibieron objetos.");
                    if (desdeCad == null) throw new InvalidOperationException("La ventana no está lista.");
                    desdeCad(S(a, "accion") ?? "celdas", hs);
                    await Task.CompletedTask;
                    // AutoCAD (en primer plano) usa hwnd para traer esta ventana al frente y centrar el cursor
                    long hwnd = 0;
                    try { hwnd = System.Diagnostics.Process.GetCurrentProcess().MainWindowHandle.ToInt64(); } catch { }
                    return new { ok = true, hwnd };
                },
            },
            new Herramienta
            {
                Nombre = "vmt_config", Titulo = "Configuración",
                Descripcion = "Cambia la configuración del proyecto: factor (unidades del dibujo → m, p. ej. 0.01 si el dibujo está en cm), tolAbs, tolRel, radioTextos, tolPosicion.",
                Esquema = Obj(("factor", "number", ""), ("tolAbs", "number", ""), ("tolRel", "number", ""), ("radioTextos", "number", ""), ("tolPosicion", "number", "")),
                Ejecutar = async a =>
                {
                    double? N(string k) => double.TryParse(S(a, k), NumberStyles.Float, CultureInfo.InvariantCulture, out var v) ? v : (double?)null;
                    var c = s.Cfg;
                    c.Factor = N("factor") ?? c.Factor; c.TolAbs = N("tolAbs") ?? c.TolAbs; c.TolRel = N("tolRel") ?? c.TolRel;
                    c.RadioTextos = N("radioTextos") ?? c.RadioTextos; c.TolPosicion = N("tolPosicion") ?? c.TolPosicion;
                    s.Resultados.Clear(); s.GuardarProyecto(); s.Avisar();
                    return c;
                },
            },
            new Herramienta
            {
                Nombre = "vmt_escribir", Titulo = "Escribir en el Excel", Destructiva = true,
                Descripcion = "Escribe en el Excel los valores medidos de reglas CONFIRMADAS (con respaldo previo, comentario con la fuente y, si pintar=true, azul claro). Sin confirmar=true solo devuelve el plan. No lo ejecutes sin que el usuario lo pida.",
                Esquema = Obj(("partida", "string", ""), ("celdas", "string[]", ""), ("pintar", "boolean", "Pintar azul claro (dato directo del plano)"), ("confirmar", "boolean", "Escribir de verdad")),
                Ejecutar = async a =>
                {
                    ExigirExcel(s);
                    var ds = Seleccion(s, a);
                    await s.Evaluar(ds.Where(d => s.Celda(d)?.Regla.Estado == EstadoRegla.Confirmada));
                    var plan = s.PlanEscritura(ds, B(a, "pintar"));
                    var lista = plan.Select(p => new { celda = p.Dato.Etiqueta, antes = p.Dato.Valor, nuevo = p.Nuevo }).ToList();
                    if (!B(a, "confirmar")) return new { plan = lista, nota = "Solo plan. Para escribir, vuelve a llamar con confirmar=true cuando el usuario lo apruebe." };
                    return new { escrito = lista, resultado = s.Escribir(plan) };
                },
            },
            new Herramienta
            {
                Nombre = "vmt_informe", Titulo = "Informe CSV",
                Descripcion = "Guarda el informe celda → regla → objetos → valores junto al Excel (<excel>_vinculos.csv) y devuelve la ruta.",
                Ejecutar = async _ =>
                {
                    ExigirExcel(s);
                    var ruta = Path.Combine(Path.GetDirectoryName(s.RutaExcel) ?? "", Path.GetFileNameWithoutExtension(s.RutaExcel) + "_vinculos.csv");
                    File.WriteAllText(ruta, s.InformeCsv(), new UTF8Encoding(true));
                    return ruta;
                },
            },
        };
    }
}
