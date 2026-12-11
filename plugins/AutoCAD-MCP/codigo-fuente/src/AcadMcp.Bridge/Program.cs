using System;
using System.IO;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace AcadMcp.Bridge
{
    /// <summary>
    /// Puente stdio -> HTTP para clientes MCP que solo lanzan servidores locales por stdio (p. ej. Claude Desktop).
    /// Lee mensajes JSON-RPC (uno por línea) de stdin, los envía al plugin de AutoCAD por HTTP
    /// y escribe las respuestas en stdout. Los mensajes de diagnóstico van a stderr.
    ///
    /// Uso: AcadMcpBridge.exe [--url http://localhost:7777/mcp] [--token XXX]
    /// También: variables de entorno ACAD_MCP_URL, ACAD_MCP_PORT y ACAD_MCP_TOKEN.
    /// </summary>
    internal static class Program
    {
        private static readonly UTF8Encoding Utf8 = new UTF8Encoding(false);

        private static async Task<int> Main(string[] args)
        {
            string url = Environment.GetEnvironmentVariable("ACAD_MCP_URL");
            string port = Environment.GetEnvironmentVariable("ACAD_MCP_PORT");
            if (string.IsNullOrEmpty(url)) url = "http://localhost:" + (string.IsNullOrEmpty(port) ? "7777" : port) + "/mcp";
            string token = Environment.GetEnvironmentVariable("ACAD_MCP_TOKEN");
            for (int i = 0; i < args.Length - 1; i++)
            {
                if (args[i] == "--url") url = args[i + 1];
                if (args[i] == "--token") token = args[i + 1];
            }

            Log("AcadMcpBridge 1.0.0 -> " + url);

            using var http = new HttpClient(new SocketsHttpHandler { UseProxy = false }) { Timeout = Timeout.InfiniteTimeSpan };
            if (!string.IsNullOrEmpty(token)) http.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", token);

            var stdin = new StreamReader(Console.OpenStandardInput(), Utf8);
            var stdout = Console.OpenStandardOutput();

            string line;
            while ((line = await stdin.ReadLineAsync()) != null)
            {
                if (string.IsNullOrWhiteSpace(line)) continue;
                string response;
                try
                {
                    using var content = new StringContent(line, Utf8, "application/json");
                    using var req = new HttpRequestMessage(HttpMethod.Post, url) { Content = content };
                    req.Headers.Accept.ParseAdd("application/json");
                    req.Headers.Accept.ParseAdd("text/event-stream");
                    using var cts = new CancellationTokenSource(TimeSpan.FromMinutes(10));
                    using var res = await http.SendAsync(req, cts.Token);
                    string body = await res.Content.ReadAsStringAsync();
                    if (res.StatusCode == System.Net.HttpStatusCode.Accepted || string.IsNullOrWhiteSpace(body))
                        continue; // notificación: no hay respuesta
                    if (!res.IsSuccessStatusCode)
                        response = ErrorFor(line, -32603, "El plugin respondió HTTP " + (int)res.StatusCode + ": " + body);
                    else
                        response = body.Replace("\r", "").Replace("\n", "");
                }
                catch (HttpRequestException ex)
                {
                    Log("Sin conexión con AutoCAD: " + ex.Message);
                    response = ErrorFor(line, -32000,
                        "No hay conexión con AutoCAD en " + url + ". Abra AutoCAD con el plugin AcadMcp cargado " +
                        "(comando MCPSTATUS para comprobarlo) y vuelva a intentarlo.");
                }
                catch (TaskCanceledException)
                {
                    response = ErrorFor(line, -32001, "AutoCAD tardó demasiado en responder.");
                }
                if (response == null) continue;
                var bytes = Utf8.GetBytes(response + "\n");
                await stdout.WriteAsync(bytes, 0, bytes.Length);
                await stdout.FlushAsync();
            }
            return 0;
        }

        /// <summary>Construye un error JSON-RPC con el mismo id. Devuelve null si el mensaje era una notificación.</summary>
        private static string ErrorFor(string request, int code, string message)
        {
            JsonElement id;
            try
            {
                using var doc = JsonDocument.Parse(request);
                if (doc.RootElement.ValueKind != JsonValueKind.Object || !doc.RootElement.TryGetProperty("id", out var idEl))
                    return null;
                id = idEl.Clone();
            }
            catch { return null; }

            using var ms = new MemoryStream();
            using (var w = new Utf8JsonWriter(ms))
            {
                w.WriteStartObject();
                w.WriteString("jsonrpc", "2.0");
                w.WritePropertyName("id");
                id.WriteTo(w);
                w.WriteStartObject("error");
                w.WriteNumber("code", code);
                w.WriteString("message", message);
                w.WriteEndObject();
                w.WriteEndObject();
            }
            return Utf8.GetString(ms.ToArray());
        }

        private static void Log(string msg)
        {
            try { Console.Error.WriteLine("[AcadMcpBridge] " + msg); } catch { }
        }
    }
}
