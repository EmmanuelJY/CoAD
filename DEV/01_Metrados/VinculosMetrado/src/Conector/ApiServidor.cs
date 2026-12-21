// Servidor HTTP local (solo localhost) con rutas JSON: la API que usa la aplicación VinculosMetrado.
using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading;

namespace VinculosMetrado
{
    public sealed class ApiServidor
    {
        public static readonly JsonSerializerOptions Json = new JsonSerializerOptions
        {
            Converters = { new JsonStringEnumConverter() },
            DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
            Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
            PropertyNameCaseInsensitive = true,
        };

        readonly Dictionary<string, Func<JsonElement, object>> rutas = new Dictionary<string, Func<JsonElement, object>>(StringComparer.OrdinalIgnoreCase);
        readonly Action<string> log;
        HttpListener listener;

        public int Puerto { get; private set; }
        public bool Activo => listener != null && listener.IsListening;
        public string Url => "http://localhost:" + Puerto + "/";

        public ApiServidor(Action<string> log) { this.log = log ?? (_ => { }); }

        /// <summary>Registra una ruta. El manejador recibe el cuerpo JSON (o {} en GET con los parámetros de la consulta).</summary>
        public void Ruta(string ruta, Func<JsonElement, object> manejador) => rutas[ruta.TrimEnd('/')] = manejador;

        public void Iniciar(int puerto)
        {
            if (Activo) return;
            Puerto = puerto;
            var l = new HttpListener();
            l.Prefixes.Add("http://localhost:" + puerto + "/");
            l.Start();
            listener = l;
            new Thread(Bucle) { IsBackground = true, Name = "VMT-HTTP" }.Start();
            log("API escuchando en " + Url);
        }

        public void Detener()
        {
            var l = listener;
            listener = null;
            try { l?.Stop(); l?.Close(); } catch { }
        }

        void Bucle()
        {
            var l = listener;
            while (l != null && l.IsListening)
            {
                HttpListenerContext ctx;
                try { ctx = l.GetContext(); } catch { break; }
                ThreadPool.QueueUserWorkItem(_ =>
                {
                    try { Atender(ctx); }
                    catch (Exception ex) { log("HTTP: " + ex); try { Responder(ctx, 500, new { error = ex.Message }); } catch { } }
                });
            }
        }

        void Atender(HttpListenerContext ctx)
        {
            var req = ctx.Request;
            var origen = req.Headers["Origin"];
            if (!string.IsNullOrEmpty(origen) && !OrigenLocal(origen)) { Responder(ctx, 403, new { error = "Origen no permitido" }); return; }
            var ruta = req.Url.AbsolutePath.TrimEnd('/');
            if (!rutas.TryGetValue(ruta, out var h)) { Responder(ctx, 404, new { error = "Ruta desconocida: " + ruta }); return; }

            JsonElement cuerpo;
            if (req.HttpMethod == "POST")
            {
                string texto;
                using (var r = new StreamReader(req.InputStream, new UTF8Encoding(false))) texto = r.ReadToEnd();
                cuerpo = string.IsNullOrWhiteSpace(texto) ? Vacio() : JsonDocument.Parse(texto).RootElement.Clone();
            }
            else
            {
                var d = new Dictionary<string, string>();
                foreach (string k in req.QueryString.AllKeys) if (k != null) d[k] = req.QueryString[k];
                cuerpo = JsonSerializer.SerializeToElement(d);
            }
            try { Responder(ctx, 200, h(cuerpo)); }
            catch (Exception ex)
            {
                var e = ex is System.Reflection.TargetInvocationException t && t.InnerException != null ? t.InnerException : ex;
                if (e is CadOcupado co)
                {
                    // AutoCAD no puede atender ahora: se responde al momento con el motivo para que quien pide pueda ofrecer salidas
                    Responder(ctx, 409, new { error = co.Message, bloqueo = co.Tipo, comando = co.Comando, ventana = co.Ventana, hwnd = co.Hwnd });
                    return;
                }
                log("Ruta " + ruta + ": " + e);
                Responder(ctx, 400, new { error = e.Message });
            }
        }

        static JsonElement Vacio() => JsonDocument.Parse("{}").RootElement.Clone();

        static bool OrigenLocal(string o)
        {
            try { var u = new Uri(o); return u.Host == "localhost" || u.Host == "127.0.0.1" || u.Host == "[::1]"; } catch { return false; }
        }

        static void Responder(HttpListenerContext ctx, int estado, object datos)
        {
            var bytes = JsonSerializer.SerializeToUtf8Bytes(datos, Json);
            ctx.Response.StatusCode = estado;
            ctx.Response.ContentType = "application/json; charset=utf-8";
            ctx.Response.ContentLength64 = bytes.Length;
            ctx.Response.OutputStream.Write(bytes, 0, bytes.Length);
            ctx.Response.Close();
        }

        // ---- lectura cómoda de parámetros
        public static string Str(JsonElement e, string k, string def = null)
        {
            if (e.ValueKind == JsonValueKind.Object && e.TryGetProperty(k, out var v))
                return v.ValueKind == JsonValueKind.String ? v.GetString() : v.ValueKind == JsonValueKind.Undefined || v.ValueKind == JsonValueKind.Null ? def : v.GetRawText();
            return def;
        }

        public static List<string> Lista(JsonElement e, string k)
        {
            var res = new List<string>();
            if (e.ValueKind == JsonValueKind.Object && e.TryGetProperty(k, out var v))
            {
                if (v.ValueKind == JsonValueKind.Array) foreach (var x in v.EnumerateArray()) { if (x.ValueKind == JsonValueKind.String) res.Add(x.GetString()); }
                else if (v.ValueKind == JsonValueKind.String) res.AddRange(v.GetString().Split(new[] { ',', ' ' }, StringSplitOptions.RemoveEmptyEntries));
            }
            return res;
        }
    }
}
