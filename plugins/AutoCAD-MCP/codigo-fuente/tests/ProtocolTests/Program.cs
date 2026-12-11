using System.Diagnostics;
using System.Net;
using System.Text;
using AcadMcp.Core;

// Pruebas del protocolo MCP sin AutoCAD: servidor real con herramientas simuladas + puente stdio.
int fails = 0;
void Check(bool ok, string name) { Console.WriteLine((ok ? "OK   " : "FAIL ") + name); if (!ok) fails++; }

var tools = new List<ToolDef> {
  new ToolDef { Name="echo", Title="Echo", ReadOnly=true, Description="Devuelve los argumentos",
     InputSchema = Schema.Obj(new() { ["text"] = Schema.Str("texto") }, "text"),
     Handler = a => ToolResult.Data(new Dictionary<string, object>{ ["echo"] = Args.Str(a,"text"), ["pt"] = Args.Point(a,"pt") }) },
  new ToolDef { Name="boom", Description="Falla", Handler = a => throw new InvalidOperationException("explotó á") },
  new ToolDef { Name="img", Description="Imagen", Handler = a => new ToolResult().AddImage(new byte[]{1,2,3}).AddText("img") },
};
var server = new McpServer("autocad-mcp", "1.0.0", "instr", tools, s => Console.WriteLine("   log: " + s));
server.Start(7799);
if (args.Length > 0 && args[0] == "serve") { Console.WriteLine("sirviendo"); await Task.Delay(-1); }
var http = new HttpClient();
async Task<(HttpStatusCode, string)> Post(string body, string origin = null) {
  var req = new HttpRequestMessage(HttpMethod.Post, "http://localhost:7799/mcp") { Content = new StringContent(body, Encoding.UTF8, "application/json") };
  if (origin != null) req.Headers.Add("Origin", origin);
  var r = await http.SendAsync(req); return (r.StatusCode, await r.Content.ReadAsStringAsync());
}
Dictionary<string, object> J(string s) => (Dictionary<string, object>)Json.Parse(s);

var (st, body) = await Post("{\"jsonrpc\":\"2.0\",\"id\":1,\"method\":\"initialize\",\"params\":{\"protocolVersion\":\"2025-06-18\",\"capabilities\":{},\"clientInfo\":{\"name\":\"test\",\"version\":\"1\"}}}");
var init = J(body); var res = (Dictionary<string, object>)init["result"];
Check(st == HttpStatusCode.OK && (string)res["protocolVersion"] == "2025-06-18" && res.ContainsKey("capabilities"), "initialize negocia versión");
(st, body) = await Post("{\"jsonrpc\":\"2.0\",\"id\":2,\"method\":\"initialize\",\"params\":{\"protocolVersion\":\"1999-01-01\"}}");
Check((string)((Dictionary<string, object>)J(body)["result"])["protocolVersion"] == "2025-11-25", "initialize con versión desconocida usa la última");
(st, body) = await Post("{\"jsonrpc\":\"2.0\",\"method\":\"notifications/initialized\"}");
Check(st == HttpStatusCode.Accepted && body == "", "notificación -> 202 sin cuerpo");
(st, body) = await Post("{\"jsonrpc\":\"2.0\",\"id\":\"abc\",\"method\":\"tools/list\"}");
var tl = (List<object>)((Dictionary<string, object>)J(body)["result"])["tools"];
Check(tl.Count == 3 && (string)J(body)["id"] == "abc", "tools/list devuelve 3 y conserva id string");
var echoDef = (Dictionary<string, object>)tl[0];
Check(((Dictionary<string, object>)echoDef["annotations"])["readOnlyHint"] is true && echoDef.ContainsKey("inputSchema"), "anotaciones e inputSchema");
(st, body) = await Post("{\"jsonrpc\":\"2.0\",\"id\":3,\"method\":\"tools/call\",\"params\":{\"name\":\"echo\",\"arguments\":{\"text\":\"Hola ñandú \\\"x\\\"\\n\",\"pt\":[1.5,2]}}}");
var cr = (Dictionary<string, object>)J(body)["result"]; var txt = (string)((Dictionary<string, object>)((List<object>)cr["content"])[0])["text"];
var inner = J(txt);
Check(cr["isError"] is false && (string)inner["echo"] == "Hola ñandú \"x\"\n" && ((List<object>)inner["pt"]).Count == 3, "tools/call con UTF-8, escapes y punto");
(st, body) = await Post("{\"jsonrpc\":\"2.0\",\"id\":4,\"method\":\"tools/call\",\"params\":{\"name\":\"boom\",\"arguments\":{}}}");
cr = (Dictionary<string, object>)J(body)["result"];
Check(cr["isError"] is true && body.Contains("explotó á"), "error de herramienta -> isError con mensaje");
(st, body) = await Post("{\"jsonrpc\":\"2.0\",\"id\":5,\"method\":\"tools/call\",\"params\":{\"name\":\"nope\"}}");
Check(((Dictionary<string, object>)J(body)["error"])["code"] is long c && c == -32602, "herramienta desconocida -> -32602");
(st, body) = await Post("{\"jsonrpc\":\"2.0\",\"id\":6,\"method\":\"foo/bar\"}");
Check(body.Contains("-32601"), "método desconocido -> -32601");
(st, body) = await Post("{bad json");
Check(body.Contains("-32700"), "JSON inválido -> -32700");
(st, body) = await Post("[{\"jsonrpc\":\"2.0\",\"id\":7,\"method\":\"ping\"},{\"jsonrpc\":\"2.0\",\"method\":\"notifications/x\"},{\"jsonrpc\":\"2.0\",\"id\":8,\"method\":\"ping\"}]");
Check(Json.Parse(body) is List<object> bl && bl.Count == 2, "lote JSON-RPC");
(st, body) = await Post("{\"jsonrpc\":\"2.0\",\"id\":9,\"method\":\"tools/call\",\"params\":{\"name\":\"img\"}}");
Check(body.Contains("\"type\":\"image\"") && body.Contains("\"data\":\"AQID\""), "contenido de imagen base64");
(st, body) = await Post("{\"jsonrpc\":\"2.0\",\"id\":10,\"method\":\"ping\"}", "http://evil.example.com");
Check(st == HttpStatusCode.Forbidden, "origen externo rechazado (DNS rebinding)");
(st, body) = await Post("{\"jsonrpc\":\"2.0\",\"id\":11,\"method\":\"ping\"}", "http://localhost:3000");
Check(st == HttpStatusCode.OK, "origen localhost aceptado");
var g = await http.GetAsync("http://localhost:7799/mcp");
Check(g.StatusCode == HttpStatusCode.MethodNotAllowed, "GET /mcp -> 405");
var h = await http.GetStringAsync("http://localhost:7799/health");
Check(h.Contains("autocad-mcp"), "GET /health");
Check(Json.Serialize(new Dictionary<string, object>{["a"]=0.1+0.2,["b"]=3.0,["c"]=double.NaN,["d"]=1e-7}) == "{\"a\":0.3,\"b\":3,\"c\":null,\"d\":1E-07}", "serialización de números " + Json.Serialize(new Dictionary<string, object>{["a"]=0.1+0.2,["b"]=3.0,["c"]=double.NaN,["d"]=1e-7}));

// ---- Puente stdio
string bridge = args.Length > 0 ? args[0] : null;
if (bridge != null) {
  var psi = new ProcessStartInfo("dotnet", bridge) { RedirectStandardInput = true, RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false };
  psi.Environment["ACAD_MCP_PORT"] = "7799";
  psi.StandardInputEncoding = new UTF8Encoding(false); psi.StandardOutputEncoding = Encoding.UTF8;
  var p = Process.Start(psi)!;
  p.StandardInput.WriteLine("{\"jsonrpc\":\"2.0\",\"id\":1,\"method\":\"initialize\",\"params\":{\"protocolVersion\":\"2025-06-18\"}}");
  var l1 = p.StandardOutput.ReadLine();
  p.StandardInput.WriteLine("{\"jsonrpc\":\"2.0\",\"method\":\"notifications/initialized\"}");
  p.StandardInput.WriteLine("{\"jsonrpc\":\"2.0\",\"id\":2,\"method\":\"tools/call\",\"params\":{\"name\":\"echo\",\"arguments\":{\"text\":\"línea\\nnueva\"}}}");
  var l2 = p.StandardOutput.ReadLine();
  Check(l1 != null && l1.Contains("\"protocolVersion\":\"2025-06-18\""), "puente: initialize");
  Check(l2 != null && l2.Contains("\"id\":2") && l2.Contains("l\\u00edneanueva") == false && l2.Contains("línea"), "puente: notificación omitida y tools/call en una línea");
  server.Stop();
  p.StandardInput.WriteLine("{\"jsonrpc\":\"2.0\",\"id\":3,\"method\":\"tools/list\"}");
  var l3 = p.StandardOutput.ReadLine();
  Check(l3 != null && l3.Contains("\"id\":3") && l3.Contains("-32000") && l3.Contains("No hay conexi"), "puente: AutoCAD cerrado -> error claro con mismo id");
  p.StandardInput.Close(); p.WaitForExit(5000);
  Check(p.HasExited, "puente: termina al cerrar stdin");
}
server.Stop();
Console.WriteLine(fails == 0 ? "\nTODAS LAS PRUEBAS PASARON" : $"\n{fails} PRUEBAS FALLARON");
return fails;
