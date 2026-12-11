using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using System.Threading;

namespace AcadMcp.Core
{
    /// <summary>Definición de una herramienta MCP.</summary>
    public sealed class ToolDef
    {
        public string Name;
        public string Title;
        public string Description;
        public Dictionary<string, object> InputSchema;
        public bool ReadOnly;
        public bool Destructive;
        public Func<Dictionary<string, object>, ToolResult> Handler;
    }

    /// <summary>Resultado de una herramienta: texto (JSON) y/o imágenes.</summary>
    public sealed class ToolResult
    {
        public readonly List<object> Content = new List<object>();
        public bool IsError;

        public static ToolResult Data(object data) => new ToolResult().AddText(data is string s ? s : Json.Serialize(data));

        public static ToolResult Error(string message)
        {
            var r = new ToolResult { IsError = true };
            r.AddText(message);
            return r;
        }

        public ToolResult AddText(string text)
        {
            Content.Add(new Dictionary<string, object> { ["type"] = "text", ["text"] = text });
            return this;
        }

        public ToolResult AddImage(byte[] png, string mime = "image/png")
        {
            Content.Add(new Dictionary<string, object>
            {
                ["type"] = "image",
                ["data"] = Convert.ToBase64String(png),
                ["mimeType"] = mime
            });
            return this;
        }
    }

    /// <summary>Ayudas para escribir JSON Schema de forma compacta.</summary>
    public static class Schema
    {
        public static Dictionary<string, object> Obj(Dictionary<string, object> props, params string[] required)
        {
            var s = new Dictionary<string, object> { ["type"] = "object", ["properties"] = props ?? new Dictionary<string, object>() };
            if (required != null && required.Length > 0) s["required"] = required.ToList();
            return s;
        }

        public static Dictionary<string, object> Str(string desc, params string[] options)
        {
            var s = new Dictionary<string, object> { ["type"] = "string", ["description"] = desc };
            if (options != null && options.Length > 0) s["enum"] = options.ToList();
            return s;
        }

        public static Dictionary<string, object> Num(string desc) =>
            new Dictionary<string, object> { ["type"] = "number", ["description"] = desc };

        public static Dictionary<string, object> Int(string desc) =>
            new Dictionary<string, object> { ["type"] = "integer", ["description"] = desc };

        public static Dictionary<string, object> Bool(string desc) =>
            new Dictionary<string, object> { ["type"] = "boolean", ["description"] = desc };

        public static Dictionary<string, object> Arr(object items, string desc) =>
            new Dictionary<string, object> { ["type"] = "array", ["items"] = items, ["description"] = desc };

        public static Dictionary<string, object> StrArr(string desc) => Arr(new Dictionary<string, object> { ["type"] = "string" }, desc);

        public static Dictionary<string, object> Point(string desc) =>
            Arr(new Dictionary<string, object> { ["type"] = "number" }, desc + " [x, y] o [x, y, z]");

        public static Dictionary<string, object> AnyObj(string desc) =>
            new Dictionary<string, object> { ["type"] = "object", ["description"] = desc, ["additionalProperties"] = true };

        public static Dictionary<string, object> Any(string desc) =>
            new Dictionary<string, object> { ["description"] = desc };
    }

    /// <summary>
    /// Servidor MCP sobre HTTP ("Streamable HTTP", modo sin estado con respuestas JSON).
    /// Escucha solo en localhost. No depende de AutoCAD: el plugin le pasa las herramientas.
    /// </summary>
    public sealed class McpServer
    {
        public static readonly string[] SupportedProtocolVersions = { "2025-11-25", "2025-06-18", "2025-03-26", "2024-11-05" };

        private readonly string _name;
        private readonly string _version;
        private readonly string _instructions;
        private readonly Dictionary<string, ToolDef> _tools;
        private readonly Action<string> _log;
        private readonly string _token;
        private HttpListener _listener;
        private Thread _thread;
        private readonly object _toolLock = new object();

        public int Port { get; private set; }
        /// <summary>Texto libre del anfitrión (versión de AutoCAD) que se muestra en /health.</summary>
        public string HostInfo { get; set; }
        public bool IsRunning => _listener != null && _listener.IsListening;
        public string Url => "http://localhost:" + Port + "/mcp";
        public IEnumerable<ToolDef> Tools => _tools.Values;

        public McpServer(string name, string version, string instructions, IEnumerable<ToolDef> tools, Action<string> log, string token = null)
        {
            _name = name;
            _version = version;
            _instructions = instructions;
            _tools = tools.ToDictionary(t => t.Name, StringComparer.Ordinal);
            _log = log ?? (_ => { });
            _token = string.IsNullOrEmpty(token) ? null : token;
        }

        // ---------------------------------------------------------------- HTTP
        public void Start(int port)
        {
            if (IsRunning) return;
            Port = port;
            var l = new HttpListener();
            l.Prefixes.Add("http://localhost:" + port + "/");
            l.Start();
            _listener = l;
            _thread = new Thread(Loop) { IsBackground = true, Name = "AcadMcp-HTTP" };
            _thread.Start();
            _log("Servidor MCP escuchando en " + Url);
        }

        public void Stop()
        {
            var l = _listener;
            _listener = null;
            if (l == null) return;
            try { l.Stop(); l.Close(); } catch { /* ignorar */ }
            _log("Servidor MCP detenido");
        }

        private void Loop()
        {
            var l = _listener;
            while (l != null && l.IsListening)
            {
                HttpListenerContext ctx;
                try { ctx = l.GetContext(); }
                catch { break; } // listener detenido
                // Cada petición en su propio hilo (ping, tools/list... no esperan a una herramienta lenta);
                // las llamadas a herramientas se serializan en CallTool porque AutoCAD es de un solo hilo.
                ThreadPool.QueueUserWorkItem(_ =>
                {
                    try { HandleHttp(ctx); }
                    catch (Exception ex)
                    {
                        _log("Error HTTP: " + ex);
                        try { Respond(ctx, 500, "text/plain", ex.Message); } catch { }
                    }
                });
            }
        }

        private void HandleHttp(HttpListenerContext ctx)
        {
            var req = ctx.Request;

            // Protección contra "DNS rebinding": solo aceptamos orígenes locales.
            string origin = req.Headers["Origin"];
            if (!string.IsNullOrEmpty(origin) && !IsLocalOrigin(origin))
            {
                Respond(ctx, 403, "text/plain", "Origen no permitido");
                return;
            }
            if (_token != null)
            {
                string auth = req.Headers["Authorization"] ?? "";
                if (auth != "Bearer " + _token)
                {
                    Respond(ctx, 401, "text/plain", "Token inválido");
                    return;
                }
            }

            string path = req.Url.AbsolutePath.TrimEnd('/');
            if (req.HttpMethod == "GET" && (path == "" || path == "/health"))
            {
                Respond(ctx, 200, "application/json", Json.Serialize(new Dictionary<string, object>
                {
                    ["server"] = _name, ["version"] = _version, ["mcp"] = Url, ["tools"] = _tools.Count, ["host"] = HostInfo
                }));
                return;
            }
            if (path != "/mcp")
            {
                Respond(ctx, 404, "text/plain", "Use " + Url);
                return;
            }
            if (req.HttpMethod != "POST")
            {
                // Sin canal SSE: el servidor no envía mensajes espontáneos.
                ctx.Response.AddHeader("Allow", "POST");
                Respond(ctx, 405, "text/plain", "Solo POST");
                return;
            }

            string body;
            using (var reader = new StreamReader(req.InputStream, new UTF8Encoding(false)))
                body = reader.ReadToEnd();

            string response = HandleMessage(body);
            if (response == null)
            {
                ctx.Response.StatusCode = 202; // notificación o respuesta: sin cuerpo
                ctx.Response.Close();
                return;
            }
            Respond(ctx, 200, "application/json", response);
        }

        private static bool IsLocalOrigin(string origin)
        {
            if (origin == "null") return false;
            try
            {
                var u = new Uri(origin);
                return u.Host == "localhost" || u.Host == "127.0.0.1" || u.Host == "[::1]" || u.Host == "::1";
            }
            catch { return false; }
        }

        private static void Respond(HttpListenerContext ctx, int status, string contentType, string text)
        {
            var bytes = new UTF8Encoding(false).GetBytes(text ?? "");
            ctx.Response.StatusCode = status;
            ctx.Response.ContentType = contentType + "; charset=utf-8";
            ctx.Response.ContentLength64 = bytes.Length;
            ctx.Response.OutputStream.Write(bytes, 0, bytes.Length);
            ctx.Response.Close();
        }

        // ---------------------------------------------------------------- JSON-RPC
        /// <summary>Procesa un mensaje (o lote) JSON-RPC. Devuelve null si no hay nada que responder.</summary>
        public string HandleMessage(string body)
        {
            object parsed;
            try { parsed = Json.Parse(body); }
            catch (Exception ex) { return Json.Serialize(ErrorResponse(null, -32700, "JSON inválido: " + ex.Message)); }

            if (parsed is List<object> batch)
            {
                if (batch.Count == 0) return Json.Serialize(ErrorResponse(null, -32600, "Lote vacío"));
                var responses = new List<object>();
                foreach (var item in batch)
                {
                    var r = HandleOne(item);
                    if (r != null) responses.Add(r);
                }
                return responses.Count == 0 ? null : Json.Serialize(responses);
            }
            var single = HandleOne(parsed);
            return single == null ? null : Json.Serialize(single);
        }

        private object HandleOne(object msg)
        {
            var m = msg as Dictionary<string, object>;
            if (m == null) return ErrorResponse(null, -32600, "Solicitud inválida");

            bool hasId = m.ContainsKey("id");
            object id = Args.Get(m, "id");
            string method = Args.Str(m, "method");

            if (method == null) return null; // es una respuesta del cliente: la ignoramos
            if (!hasId) { OnNotification(method); return null; }

            try
            {
                var p = Args.Dict(m, "params") ?? new Dictionary<string, object>();
                switch (method)
                {
                    case "initialize": return Result(id, Initialize(p));
                    case "ping": return Result(id, new Dictionary<string, object>());
                    case "tools/list": return Result(id, ListTools());
                    case "tools/call": return Result(id, CallTool(p));
                    case "resources/list": return Result(id, new Dictionary<string, object> { ["resources"] = new List<object>() });
                    case "prompts/list": return Result(id, new Dictionary<string, object> { ["prompts"] = new List<object>() });
                    default: return ErrorResponse(id, -32601, "Método no soportado: " + method);
                }
            }
            catch (McpProtocolException pe)
            {
                return ErrorResponse(id, pe.Code, pe.Message);
            }
            catch (Exception ex)
            {
                _log("Error en " + method + ": " + ex);
                return ErrorResponse(id, -32603, ex.Message);
            }
        }

        private void OnNotification(string method)
        {
            if (method == "notifications/initialized") _log("Cliente MCP conectado");
        }

        private Dictionary<string, object> Initialize(Dictionary<string, object> p)
        {
            string requested = Args.Str(p, "protocolVersion");
            string version = SupportedProtocolVersions.Contains(requested) ? requested : SupportedProtocolVersions[0];
            var client = Args.Dict(p, "clientInfo");
            _log("initialize de " + (client != null ? Args.Str(client, "name", "?") + " " + Args.Str(client, "version", "") : "cliente") +
                 " (protocolo " + version + ")");
            return new Dictionary<string, object>
            {
                ["protocolVersion"] = version,
                ["capabilities"] = new Dictionary<string, object>
                {
                    ["tools"] = new Dictionary<string, object> { ["listChanged"] = false }
                },
                ["serverInfo"] = new Dictionary<string, object> { ["name"] = _name, ["version"] = _version },
                ["instructions"] = _instructions
            };
        }

        private Dictionary<string, object> ListTools()
        {
            var list = new List<object>();
            foreach (var t in _tools.Values)
            {
                var d = new Dictionary<string, object>
                {
                    ["name"] = t.Name,
                    ["description"] = t.Description,
                    ["inputSchema"] = t.InputSchema ?? Schema.Obj(null)
                };
                if (t.Title != null) d["title"] = t.Title;
                d["annotations"] = new Dictionary<string, object>
                {
                    ["title"] = t.Title ?? t.Name,
                    ["readOnlyHint"] = t.ReadOnly,
                    ["destructiveHint"] = t.Destructive,
                    ["openWorldHint"] = false
                };
                list.Add(d);
            }
            return new Dictionary<string, object> { ["tools"] = list };
        }

        private Dictionary<string, object> CallTool(Dictionary<string, object> p)
        {
            string name = Args.Str(p, "name");
            if (name == null || !_tools.TryGetValue(name, out var tool))
                throw new McpProtocolException(-32602, "Herramienta desconocida: " + name);

            var args = Args.Dict(p, "arguments") ?? new Dictionary<string, object>();
            _log("tools/call " + name + " inicio " + Truncate(Json.Serialize(args), 300));
            ToolResult result;
            var sw = System.Diagnostics.Stopwatch.StartNew();
            try
            {
                lock (_toolLock) result = tool.Handler(args) ?? ToolResult.Data("ok");
            }
            catch (Exception ex)
            {
                // Los errores de la herramienta se devuelven como resultado (isError) para que el modelo los vea.
                var inner = ex is AggregateException ae && ae.InnerException != null ? ae.InnerException : ex;
                if (inner is System.Reflection.TargetInvocationException tie && tie.InnerException != null) inner = tie.InnerException;
                _log("Herramienta " + name + " falló: " + inner);
                result = ToolResult.Error(inner.GetType().Name + ": " + inner.Message);
            }
            _log("tools/call " + name + " (" + sw.ElapsedMilliseconds + " ms)" + (result.IsError ? " ERROR" : ""));

            return new Dictionary<string, object>
            {
                ["content"] = result.Content,
                ["isError"] = result.IsError
            };
        }

        private static string Truncate(string s, int max) => s.Length <= max ? s : s.Substring(0, max) + "...";

        private static Dictionary<string, object> Result(object id, object result) =>
            new Dictionary<string, object> { ["jsonrpc"] = "2.0", ["id"] = id, ["result"] = result };

        private static Dictionary<string, object> ErrorResponse(object id, int code, string message) =>
            new Dictionary<string, object>
            {
                ["jsonrpc"] = "2.0",
                ["id"] = id,
                ["error"] = new Dictionary<string, object> { ["code"] = code, ["message"] = message }
            };
    }

    public sealed class McpProtocolException : Exception
    {
        public int Code { get; }
        public McpProtocolException(int code, string message) : base(message) { Code = code; }
    }

    /// <summary>Registro en archivo (%TEMP%\AcadMcp.log), seguro desde cualquier hilo.</summary>
    public static class FileLog
    {
        private static readonly object Sync = new object();
        public static string PathName = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "AcadMcp.log");

        public static void Write(string line)
        {
            try
            {
                lock (Sync)
                {
                    var fi = new FileInfo(PathName);
                    if (fi.Exists && fi.Length > 5 * 1024 * 1024) fi.Delete();
                    File.AppendAllText(PathName, DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff") + "  " + line + Environment.NewLine, Encoding.UTF8);
                }
            }
            catch { /* el registro nunca debe romper el plugin */ }
        }
    }
}
