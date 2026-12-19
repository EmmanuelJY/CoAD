// Recibe los pedidos de la cinta de AutoCAD (VMTCELDAS, VMTAGREGAR) en http://localhost:7791/mcp, con el mismo formato que la aplicación VMT.
// Responde enseguida y hace el trabajo en el hilo de Excel, así AutoCAD no se queda esperando.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading;

namespace VinculosMetradoExcel
{
    public sealed class Escucha
    {
        public const int PuertoPorDefecto = 7791;
        HttpListener http;
        Thread hilo;
        public string Url { get; private set; } = "";

        public void Iniciar(int puerto)
        {
            http = new HttpListener();
            Url = "http://localhost:" + puerto + "/mcp";
            http.Prefixes.Add("http://localhost:" + puerto + "/");
            http.Start();
            hilo = new Thread(Bucle) { IsBackground = true, Name = "VMX escucha" };
            hilo.Start();
        }

        public void Detener() { try { http?.Stop(); http?.Close(); } catch { } }

        void Bucle()
        {
            while (http != null && http.IsListening)
            {
                HttpListenerContext ctx;
                try { ctx = http.GetContext(); } catch { return; }
                try { Atender(ctx); }
                catch (Exception ex) { Registro.Log("escucha: " + ex.Message); try { ctx.Response.StatusCode = 500; ctx.Response.Close(); } catch { } }
            }
        }

        void Atender(HttpListenerContext ctx)
        {
            var req = ctx.Request;
            if (req.HttpMethod == "GET")
            {
                Responder(ctx, new JsonObject { ["producto"] = "VinculosMetradoExcel", ["version"] = Vmx.Version });
                return;
            }
            string cuerpo;
            using (var sr = new StreamReader(req.InputStream, Encoding.UTF8)) cuerpo = sr.ReadToEnd();
            var j = JsonNode.Parse(cuerpo)?.AsObject() ?? new JsonObject();
            var id = j["id"]?.DeepClone();
            var metodo = (string)j["method"] ?? "";
            JsonObject resultado;
            if (metodo == "initialize")
                resultado = new JsonObject { ["protocolVersion"] = "2025-06-18", ["serverInfo"] = new JsonObject { ["name"] = "vinculos-metrado-excel", ["version"] = Vmx.Version }, ["capabilities"] = new JsonObject { ["tools"] = new JsonObject() } };
            else if (metodo == "tools/list")
                resultado = new JsonObject { ["tools"] = new JsonArray(new JsonObject { ["name"] = "vmt_desde_cad", ["description"] = "Pedido de la cinta de AutoCAD: accion = celdas | agregar, handles = objetos." }) };
            else if (metodo == "tools/call")
            {
                var p = j["params"]?.AsObject();
                var nombre = (string)p?["name"];
                var args = p?["arguments"]?.AsObject() ?? new JsonObject();
                string texto; bool error = false;
                if (nombre != "vmt_desde_cad") { texto = "Herramienta desconocida: " + nombre; error = true; }
                else
                {
                    var accion = (string)args["accion"] ?? "celdas";
                    var hs = args["handles"] is JsonArray a ? a.Select(x => (string)x).Where(x => !string.IsNullOrEmpty(x)).ToList() : new List<string>();
                    if (hs.Count == 0) { texto = "No se recibieron objetos."; error = true; }
                    else
                    {
                        // en el hilo de Excel, cuando esté libre
                        _ = Vmx.EnMacro(() => Complemento.DesdeCad(accion, hs));
                        texto = "ok";
                    }
                }
                resultado = new JsonObject { ["content"] = new JsonArray(new JsonObject { ["type"] = "text", ["text"] = texto }), ["isError"] = error };
            }
            else resultado = new JsonObject();
            Responder(ctx, new JsonObject { ["jsonrpc"] = "2.0", ["id"] = id, ["result"] = resultado });
        }

        static void Responder(HttpListenerContext ctx, JsonNode j)
        {
            var b = Encoding.UTF8.GetBytes(j.ToJsonString());
            ctx.Response.ContentType = "application/json; charset=utf-8";
            ctx.Response.ContentLength64 = b.Length;
            ctx.Response.OutputStream.Write(b, 0, b.Length);
            ctx.Response.Close();
        }
    }
}
