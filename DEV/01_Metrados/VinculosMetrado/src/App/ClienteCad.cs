// Cliente de la API del conector que corre dentro de AutoCAD / Civil 3D (localhost 7794-7797).
using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading.Tasks;

namespace VinculosMetrado
{
    public sealed class ResultadoEval
    {
        public string Clave { get; set; }
        public double? Valor { get; set; }
        public Medida Medida { get; set; }
        public int Objetos { get; set; }
        public int Posiciones { get; set; }
        public List<string> Avisos { get; set; } = new List<string>();
        public List<string> Handles { get; set; } = new List<string>();
        public List<string> Capas { get; set; } = new List<string>();
        public List<JsonElement> Detalle { get; set; }
    }

    /// <summary>Clase de objeto presente en el dibujo, con sus propiedades (de /api/clases).</summary>
    public sealed class ClaseDibujo
    {
        public string Clase { get; set; } = "";
        public string Nombre { get; set; } = "";
        public string Tipo { get; set; } = "";
        public int Objetos { get; set; }
        public List<string> Capas { get; set; } = new List<string>();
        public List<PropDibujo> Propiedades { get; set; } = new List<PropDibujo>();
    }

    public sealed class PropDibujo
    {
        public string Nombre { get; set; } = "";
        public int Objetos { get; set; }
        public List<string> Ejemplos { get; set; } = new List<string>();
    }

    public sealed class ClienteCad
    {
        public static readonly int[] Puertos = { 7797, 7796, 7795, 7794 };
        public static readonly JsonSerializerOptions Json = new JsonSerializerOptions
        {
            Converters = { new JsonStringEnumConverter() },
            DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
            PropertyNameCaseInsensitive = true,
            Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        };

        readonly HttpClient http = new HttpClient { Timeout = TimeSpan.FromMinutes(11) };
        public int Puerto { get; private set; }
        public string Producto { get; private set; } = "";
        public string Dibujo { get; private set; } = "";
        public double FactorSugerido { get; private set; } = 1;
        public bool Conectado => Puerto > 0;
        string Base => "http://localhost:" + Puerto;

        /// <summary>Lista los AutoCAD / Civil 3D con el conector activo.</summary>
        public static async Task<List<(int puerto, string producto, string dibujo)>> Buscar()
        {
            var res = new List<(int, string, string)>();
            using (var h = new HttpClient { Timeout = TimeSpan.FromSeconds(3) })
                foreach (var p in Puertos)
                {
                    try
                    {
                        var j = JsonDocument.Parse(await h.GetStringAsync("http://localhost:" + p + "/api/estado")).RootElement;
                        res.Add((p, Str(j, "producto") + " " + VersionAnio(Str(j, "version")), Str(j, "dibujo") ?? ""));
                    }
                    catch { }
                }
            return res;
        }

        static string VersionAnio(string v) => v == null ? "" : v.StartsWith("26.0") ? "2027" : v.StartsWith("25.1") ? "2026" : v.StartsWith("25.0") ? "2025" : v.StartsWith("24.3") ? "2024" : v;

        public async Task<bool> Conectar(int puerto)
        {
            Puerto = puerto;
            try { await Refrescar(); return true; }
            catch { Puerto = 0; return false; }
        }

        public async Task Refrescar()
        {
            var j = await Get("/api/estado");
            Producto = Str(j, "producto") + " " + VersionAnio(Str(j, "version"));
            Dibujo = Str(j, "dibujo") ?? "";
            if (j.TryGetProperty("factorSugerido", out var f) && f.ValueKind == JsonValueKind.Number) FactorSugerido = f.GetDouble();
            LeerHwnd(j);
        }

        public async Task<JsonElement> Get(string ruta) => JsonDocument.Parse(await Verificar(await http.GetAsync(Base + ruta))).RootElement.Clone();

        public async Task<JsonElement> Post(string ruta, object cuerpo)
        {
            var c = new StringContent(JsonSerializer.Serialize(cuerpo, Json), Encoding.UTF8, "application/json");
            return JsonDocument.Parse(await Verificar(await http.PostAsync(Base + ruta, c))).RootElement.Clone();
        }

        static async Task<string> Verificar(HttpResponseMessage r)
        {
            var s = await r.Content.ReadAsStringAsync();
            if (!r.IsSuccessStatusCode)
            {
                string msg = s;
                try { msg = JsonDocument.Parse(s).RootElement.GetProperty("error").GetString(); } catch { }
                throw new InvalidOperationException(msg);
            }
            return s;
        }

        public async Task<List<ResultadoEval>> Evaluar(IEnumerable<(string clave, Regla regla, Medida medida)> reglas, Config cfg, bool detalle = false)
        {
            var cuerpo = new { config = cfg, detalle = detalle ? "true" : "false", reglas = reglas.Select(x => new { clave = x.clave, regla = x.regla, medida = x.medida.ToString() }).ToList() };
            var j = await Post("/api/evaluar", cuerpo);
            return j.GetProperty("resultados").Deserialize<List<ResultadoEval>>(Json);
        }

        /// <summary>Ventana principal del AutoCAD conectado (de /api/estado o /api/ir).</summary>
        public long Hwnd { get; private set; }

        /// <summary>Al ir, dejar los objetos seleccionados en AutoCAD (con pinzamientos), listos para editar.</summary>
        public bool SeleccionarAlIr { get; set; } = true;

        /// <summary>Selecciona y encuadra los objetos en AutoCAD. Con traer=true, AutoCAD pasa a ser la ventana activa y el cursor va a su centro.</summary>
        public async Task<JsonElement> Ir(IEnumerable<string> handles, bool traer = true)
        {
            // se trae AutoCAD antes del pedido (mientras quien llama aún está en primer plano, que es cuando Windows lo permite)
            // y el encuadre se ve al momento; si aún no se conocía la ventana, se trae con la que devuelve la respuesta
            bool traido = traer && TraerCad();
            var j = await Post("/api/ir", new { handles = handles.ToList(), seleccionar = SeleccionarAlIr ? "true" : "false" });
            LeerHwnd(j);
            if (traer && !traido) TraerCad();
            return j;
        }

        /// <summary>Pone AutoCAD al frente con el cursor en el centro de su ventana.</summary>
        public bool TraerCad(bool centrarCursor = true) => Hwnd != 0 && Foco.Traer(new IntPtr(Hwnd), centrarCursor);

        void LeerHwnd(JsonElement j)
        {
            if (j.ValueKind == JsonValueKind.Object && j.TryGetProperty("hwnd", out var h) && h.TryGetInt64(out long n) && n != 0) Hwnd = n;
        }

        public Task<JsonElement> Resaltar(Dictionary<string, short> mapa) => Post("/api/resaltar", new { mapa });
        public Task<JsonElement> Contexto() => Get("/api/contexto");

        public async Task<List<ClaseDibujo>> Clases(string capas)
        {
            var j = await Post("/api/clases", new { capas });
            return j.Deserialize<List<ClaseDibujo>>(Json) ?? new List<ClaseDibujo>();
        }

        public async Task<List<string>> Seleccion()
        {
            var j = await Get("/api/seleccion");
            return j.GetProperty("handles").EnumerateArray().Select(x => x.GetString()).ToList();
        }

        /// <summary>Pide designar objetos en AutoCAD: AutoCAD pasa al frente para que el usuario designe ahí mismo.</summary>
        public async Task<List<string>> Designar(string mensaje)
        {
            TraerCad();
            var j = await Post("/api/designar", new { mensaje });
            return j.GetProperty("handles").EnumerateArray().Select(x => x.GetString()).ToList();
        }

        public async Task<List<double[]>> Zona()
        {
            TraerCad();
            var j = await Post("/api/zona", new { });
            return j.GetProperty("puntos").EnumerateArray().Select(p => p.EnumerateArray().Select(x => x.GetDouble()).ToArray()).ToList();
        }

        static string Str(JsonElement e, string k) => e.TryGetProperty(k, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;
    }
}
