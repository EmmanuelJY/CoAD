// Servidor MCP del complemento en http://localhost:7791/mcp (Streamable HTTP sin estado, solo localhost).
// - vmt_desde_cad: pedidos de la cinta de AutoCAD (VMTCELDAS, VMTAGREGAR). Responde enseguida y hace el trabajo en el hilo de Excel.
// - el resto (HerramientasVmx): Claude trabaja sobre el libro abierto. Corren de una en una en el hilo de Excel.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading;
using System.Threading.Tasks;
using VinculosMetrado;

namespace VinculosMetradoExcel
{
    public sealed class Escucha
    {
        public const int PuertoPorDefecto = 7791;
        static readonly string[] Protocolos = { "2025-11-25", "2025-06-18", "2025-03-26", "2024-11-05" };
        static readonly JsonSerializerOptions Opc = new JsonSerializerOptions { Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping };
        readonly Dictionary<string, HerramientaVmx> herramientas = HerramientasVmx.Crear().ToDictionary(h => h.Nombre);
        readonly SemaphoreSlim cerrojo = new SemaphoreSlim(1, 1);
        HttpListener http;
        public string Url { get; private set; } = "";

        public void Iniciar(int puerto)
        {
            http = new HttpListener();
            Url = "http://localhost:" + puerto + "/mcp";
            http.Prefixes.Add("http://localhost:" + puerto + "/");
            http.Start();
            var l = http;
            new Thread(() =>
            {
                while (l.IsListening)
                {
                    HttpListenerContext ctx;
                    try { ctx = l.GetContext(); } catch { return; }
                    _ = Task.Run(() => Atender(ctx));
                }
            }) { IsBackground = true, Name = "VMX escucha" }.Start();
        }

        public void Detener() { try { http?.Stop(); http?.Close(); } catch { } }

        async Task Atender(HttpListenerContext ctx)
        {
            try
            {
                var req = ctx.Request;
                var origen = req.Headers["Origin"];
                if (!string.IsNullOrEmpty(origen) && !(origen.StartsWith("http://localhost") || origen.StartsWith("http://127.0.0.1")))
                { Responder(ctx, 403, "Origen no permitido"); return; }
                if (req.HttpMethod == "GET")
                {
                    Responder(ctx, 200, new JsonObject { ["producto"] = "VinculosMetradoExcel", ["version"] = Vmx.Version, ["compilacion"] = InfoVersion.Compilacion, ["mcp"] = Url, ["tools"] = herramientas.Count + 1 }.ToJsonString(Opc));
                    return;
                }
                string cuerpo;
                using (var sr = new StreamReader(req.InputStream, Encoding.UTF8)) cuerpo = await sr.ReadToEndAsync();
                var raiz = JsonNode.Parse(cuerpo);
                JsonNode resp;
                if (raiz is JsonArray lote)
                {
                    var arr = new JsonArray();
                    foreach (var m in lote) { var r = await Uno(m as JsonObject); if (r != null) arr.Add(r); }
                    resp = arr.Count == 0 ? null : arr;
                }
                else resp = await Uno(raiz as JsonObject);
                if (resp == null) { ctx.Response.StatusCode = 202; ctx.Response.Close(); return; }
                Responder(ctx, 200, resp.ToJsonString(Opc));
            }
            catch (Exception ex)
            {
                Registro.Log("escucha: " + ex.Message);
                try { Responder(ctx, 500, ex.Message); } catch { }
            }
        }

        async Task<JsonObject> Uno(JsonObject m)
        {
            if (m == null) return Error(null, -32600, "Solicitud inválida");
            var metodo = (string)m["method"];
            if (metodo == null || !m.ContainsKey("id")) return null;     // notificación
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
                            ["serverInfo"] = new JsonObject { ["name"] = "vinculos-metrado-excel", ["version"] = Vmx.Version },
                            ["instructions"] = HerramientasVmx.Instrucciones,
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
                        arr.Add(new JsonObject
                        {
                            ["name"] = "vmt_desde_cad", ["title"] = "Pedido desde AutoCAD",
                            ["description"] = "Lo usa la cinta de AutoCAD: accion = celdas | agregar | seccion | indice_vinculos | marcar_cambio, handles = objetos, estado, origen, desde; con seccion: dibujo y seccion.",
                            ["inputSchema"] = new JsonObject { ["type"] = "object", ["properties"] = new JsonObject { ["accion"] = new JsonObject { ["type"] = "string" }, ["handles"] = new JsonObject { ["type"] = "array", ["items"] = new JsonObject { ["type"] = "string" } } } },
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
            var argsNodo = p["arguments"] as JsonObject ?? new JsonObject();
            string texto; bool error = false;
            if (nombre == "vmt_desde_cad")
            {
                var accion = (string)argsNodo["accion"] ?? "celdas";
                var hs = argsNodo["handles"] is JsonArray a ? a.Select(x => (string)x).Where(x => !string.IsNullOrEmpty(x)).ToList() : new List<string>();
                if (accion == "indice_vinculos")
                {
                    // solo lee: no espera a que Excel salga de la edición de una celda
                    var desde = (string)argsNodo["desde"];
                    try { texto = await Vmx.EnUiResultado(() => Task.FromResult(CambiosCad.Indice(desde))); }
                    catch (Exception ex) { texto = ex.Message; error = true; }
                }
                else if (accion == "seccion")
                {
                    string dib = (string)argsNodo["dibujo"] ?? "", sec = (string)argsNodo["seccion"] ?? "";
                    try
                    {
                        var falta = await Vmx.EnUiResultado(() => Task.FromResult(AccionesSecciones.MostrarFila(dib, (string)argsNodo["app"] ?? "", sec)));
                        error = falta != null;
                        texto = falta ?? JsonSerializer.Serialize(new { ok = true, hwnd = Vmx.Pref.ActivarExcelDesdeCad ? Vmx.HwndExcel : 0L, cursor = Vmx.Pref.CursorAExcel });
                    }
                    catch (System.Runtime.InteropServices.COMException) { texto = "Excel está ocupado (editando una celda o con un cuadro abierto). Termina y vuelve a intentarlo."; error = true; }
                    catch (Exception ex) { texto = ex.Message; error = true; }
                }
                else if (accion == "marcar_cambio")
                {
                    var estado = (string)argsNodo["estado"] ?? "";
                    var origen = (string)argsNodo["origen"] ?? "cad";
                    if (hs.Count == 0) { texto = "No se recibieron objetos."; error = true; }
                    else
                    {
                        // responde enseguida (AutoCAD no espera); la marca se guarda cuando Excel queda libre
                        _ = Vmx.EnMacro(() => CambiosCad.Marcar(hs, estado, origen));
                        texto = JsonSerializer.Serialize(new { ok = true, objetos = hs.Count });
                    }
                }
                else if (hs.Count == 0) { texto = "No se recibieron objetos."; error = true; }
                else
                {
                    _ = Vmx.EnMacro(() => Complemento.DesdeCad(accion, hs));
                    // AutoCAD (que está en primer plano) usa hwnd para traer Excel al frente y centrar el cursor.
                    // Si el usuario lo desactivó en Configuración: hwnd 0 (no cambia de ventana) y cursor false (no lo mueve).
                    texto = JsonSerializer.Serialize(new { ok = true, hwnd = Vmx.Pref.ActivarExcelDesdeCad ? Vmx.HwndExcel : 0L, cursor = Vmx.Pref.CursorAExcel });
                }
            }
            else if (nombre == null || !herramientas.TryGetValue(nombre, out var h)) { texto = "Herramienta desconocida: " + nombre; error = true; }
            else
            {
                var args = JsonSerializer.SerializeToElement(argsNodo);
                await cerrojo.WaitAsync();
                try
                {
                    // las que escriben en el libro esperan a que Excel esté libre (no editando una celda ni con un cuadro abierto)
                    if (!h.SoloLectura) await Vmx.EnMacro(() => { });
                    var r = await Vmx.EnUiResultado(() => h.Ejecutar(args));
                    texto = r as string ?? JsonSerializer.Serialize(r, ClienteCad.Json);
                    Registro.Log("mcp " + nombre + ": ok");
                }
                catch (Exception ex)
                {
                    var e = ex is AggregateException ag && ag.InnerException != null ? ag.InnerException : ex;
                    texto = e.Message; error = true;
                    Registro.Log("mcp " + nombre + ": " + e.Message);
                }
                finally { cerrojo.Release(); }
            }
            return new JsonObject { ["content"] = new JsonArray(new JsonObject { ["type"] = "text", ["text"] = texto }), ["isError"] = error };
        }

        static JsonObject Ok(JsonNode id, JsonNode res) => new JsonObject { ["jsonrpc"] = "2.0", ["id"] = id, ["result"] = res };
        static JsonObject Error(JsonNode id, int code, string msg) =>
            new JsonObject { ["jsonrpc"] = "2.0", ["id"] = id, ["error"] = new JsonObject { ["code"] = code, ["message"] = msg } };

        static void Responder(HttpListenerContext ctx, int estado, string texto)
        {
            var b = new UTF8Encoding(false).GetBytes(texto ?? "");
            ctx.Response.StatusCode = estado;
            ctx.Response.ContentType = "application/json; charset=utf-8";
            ctx.Response.ContentLength64 = b.Length;
            ctx.Response.OutputStream.Write(b, 0, b.Length);
            ctx.Response.Close();
        }
    }
}
