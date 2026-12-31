// Cliente de la API del conector que corre dentro de AutoCAD / Civil 3D (localhost 7794-7797).
using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading;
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
        /// <summary>Se midió en un dibujo que no es el del libro: sirve para verlo, no para escribirlo en la celda.</summary>
        [System.Text.Json.Serialization.JsonIgnore] public bool OtroDibujo { get; set; }
        /// <summary>Lectura propia de los objetos a los que la medida de la regla no da valor (handle → valor). No interviene en Valor.</summary>
        [System.Text.Json.Serialization.JsonIgnore] public Dictionary<string, double> Lecturas { get; set; }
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

    /// <summary>AutoCAD no puede atender el pedido ahora. Tipo: "modal" (cuadro de diálogo abierto), "comando" (comando en curso)
    /// u "ocupado" (no responde). Lo detecta el propio cliente (cuadro modal) o el conector 0.2.7+ (respuesta 409).</summary>
    public sealed class CadOcupadoException : InvalidOperationException
    {
        public string Tipo { get; }
        public string Comando { get; }
        public string Ventana { get; }
        public long Hwnd { get; }
        /// <summary>Solo un comando se puede cancelar desde fuera (Esc Esc); un cuadro de diálogo lo cierra el usuario.</summary>
        public bool PuedeCancelar => Tipo == "comando";

        public CadOcupadoException(string tipo, string mensaje, string comando = null, string ventana = null, long hwnd = 0) : base(mensaje)
        {
            Tipo = tipo; Comando = comando; Ventana = ventana; Hwnd = hwnd;
        }
    }

    /// <summary>Dibujo abierto en una instancia de AutoCAD (de /api/dibujos, Multi-DWG).</summary>
    public sealed class DibujoAbierto
    {
        public string Nombre { get; set; } = "";
        public string Ruta { get; set; } = "";
        public bool Activo { get; set; }
        public string Insunits { get; set; } = "";
        public double FactorSugerido { get; set; } = 1.0;
        public int Puerto { get; set; }
    }

    /// <summary>Resultado detallado de /api/ir incluyendo diagnóstico de elementos ocultos (HIDEOBJECTS / capas) o dibujo no abierto.</summary>
    public sealed class ResultadoIrCad
    {
        public bool Ok { get; set; }
        public bool DibujoNoAbierto { get; set; }
        public string Dibujo { get; set; } = "";
        public string Espacio { get; set; } = "";
        public int Objetos { get; set; }
        public int Faltan { get; set; }
        public bool HayOcultos { get; set; }
        public string Advertencia { get; set; } = "";
        public string Mensaje { get; set; } = "";
        public List<string> Borrados { get; set; } = new List<string>();
        public List<string> OcultosHide { get; set; } = new List<string>();
        public List<string> CapasApagadas { get; set; } = new List<string>();
        public List<string> CapasInutilizadas { get; set; } = new List<string>();

        public static ResultadoIrCad De(JsonElement j)
        {
            var r = new ResultadoIrCad();
            if (j.ValueKind != JsonValueKind.Object) return r;
            if (j.TryGetProperty("ok", out var ok) && ok.ValueKind == JsonValueKind.True) r.Ok = true;
            if (j.TryGetProperty("dibujoNoAbierto", out var dna) && dna.ValueKind == JsonValueKind.True) r.DibujoNoAbierto = true;
            if (j.TryGetProperty("hayOcultos", out var ho) && ho.ValueKind == JsonValueKind.True) r.HayOcultos = true;
            if (j.TryGetProperty("dibujo", out var d) && d.ValueKind == JsonValueKind.String) r.Dibujo = d.GetString() ?? "";
            if (j.TryGetProperty("espacio", out var es) && es.ValueKind == JsonValueKind.String) r.Espacio = es.GetString() ?? "";
            if (j.TryGetProperty("advertencia", out var av) && av.ValueKind == JsonValueKind.String) r.Advertencia = av.GetString() ?? "";
            if (j.TryGetProperty("mensaje", out var ms) && ms.ValueKind == JsonValueKind.String) r.Mensaje = ms.GetString() ?? "";
            if (j.TryGetProperty("objetos", out var ob) && ob.TryGetInt32(out int nob)) r.Objetos = nob;
            if (j.TryGetProperty("faltan", out var fa) && fa.TryGetInt32(out int nfa)) r.Faltan = nfa;
            List<string> LeerLista(string k) =>
                j.TryGetProperty(k, out var a) && a.ValueKind == JsonValueKind.Array
                    ? a.EnumerateArray().Where(x => x.ValueKind == JsonValueKind.String).Select(x => x.GetString()).ToList()
                    : new List<string>();
            r.Borrados = LeerLista("borrados");
            r.OcultosHide = LeerLista("ocultosHide");
            r.CapasApagadas = LeerLista("capasApagadas");
            r.CapasInutilizadas = LeerLista("capasInutilizadas");
            return r;
        }
    }

    public sealed class ClienteCad
    {
        /// <summary>La cabecera Origin es de esta máquina. Se compara el nombre completo: «http://localhost.otro.com» no lo es.</summary>
        public static bool OrigenLocal(string o) =>
            Uri.TryCreate(o, UriKind.Absolute, out var u) && (u.Host == "localhost" || u.Host == "127.0.0.1" || u.Host == "[::1]");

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
            // los puertos se consultan a la vez: sin AutoCAD abierto la búsqueda tarda 3 s, no 3 s por puerto
            using (var h = new HttpClient { Timeout = TimeSpan.FromSeconds(3) })
            {
                var tareas = Puertos.Select(async p =>
                {
                    try
                    {
                        var j = JsonDocument.Parse(await h.GetStringAsync("http://localhost:" + p + "/api/estado")).RootElement;
                        return (ok: true, p, producto: Str(j, "producto") + " " + VersionAnio(Str(j, "version")), dibujo: Str(j, "dibujo") ?? "");
                    }
                    catch { return (ok: false, p, producto: "", dibujo: ""); }
                }).ToList();
                var todos = await Task.WhenAll(tareas);
                return todos.Where(x => x.ok).Select(x => (x.p, x.producto, x.dibujo)).ToList();
            }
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
            Conector = Str(j, "conector") ?? "";
            Compilacion = Str(j, "compilacion") ?? "";
            if (j.TryGetProperty("factorSugerido", out var f) && f.ValueKind == JsonValueKind.Number) FactorSugerido = f.GetDouble();
            LeerHwnd(j);
        }

        /// <summary>Versión del conector de AutoCAD conectado (de /api/estado) y su compilación (0.2.7+; vacía en los anteriores).</summary>
        public string Conector { get; private set; } = "";
        public string Compilacion { get; private set; } = "";

        // ------------------------------------------------------------ AutoCAD bloqueado (cuadro de diálogo o comando en curso)

        /// <summary>Si AutoCAD tiene un cuadro de diálogo abierto, lanza CadOcupadoException al momento (sin enviar el pedido,
        /// que quedaría esperando). Funciona con cualquier versión del conector: lo ve Windows, no AutoCAD.</summary>
        public void ComprobarLibre()
        {
            if (Hwnd != 0 && Foco.Modal(new IntPtr(Hwnd), out var t, out var d))
                throw new CadOcupadoException("modal", "AutoCAD tiene un cuadro de diálogo abierto" + (string.IsNullOrEmpty(t) ? "" : " («" + t + "»)") +
                                              ": ciérralo y vuelve a intentarlo.", null, t, d != IntPtr.Zero ? d.ToInt64() : Hwnd);
        }

        /// <summary>¿AutoCAD está libre para atender? Sin cuadro de diálogo y (con conector 0.2.7+) sin comando en curso.</summary>
        public async Task<bool> Libre()
        {
            if (!Conectado) return false;
            try { ComprobarLibre(); } catch (CadOcupadoException) { return false; }
            try
            {
                var j = await Get("/api/estado", 4);
                if (j.TryGetProperty("modal", out var m) && m.ValueKind == JsonValueKind.True) return false;
                if (j.TryGetProperty("ocupado", out var o) && o.TryGetInt32(out int n) && (n & (1 | 2 | 4 | 8 | 16 | 64)) != 0) return false;
                return true;
            }
            catch { return false; }
        }

        /// <summary>Cancela el comando en curso en AutoCAD (Esc Esc). Necesita el conector 0.2.7 o posterior.</summary>
        public async Task<JsonElement> CancelarComando()
        {
            try { return await Post("/api/cancelar", new { }, 8); }
            catch (InvalidOperationException ex) when (!(ex is CadOcupadoException) && ex.Message.Contains("Ruta desconocida"))
            {
                throw new InvalidOperationException("Cancelar el comando desde aquí necesita el conector de AutoCAD 0.2.7 o posterior (instalado: " +
                                                    (Conector.Length > 0 ? Conector : "anterior") + "). Pulsa Esc en AutoCAD.");
            }
        }

        /// <summary>Trae al frente lo que bloquea (el cuadro de diálogo, si se conoce) o la ventana de AutoCAD, sin mover el cursor.</summary>
        public bool TraerBloqueo(CadOcupadoException e) =>
            Foco.Traer(new IntPtr(e != null && e.Hwnd != 0 ? e.Hwnd : Hwnd), false);

        /// <summary>segundos &gt; 0: tiempo máximo de espera de este pedido (si no, el general de 11 min).</summary>
        public async Task<JsonElement> Get(string ruta, int segundos = 0)
        {
            using (var cts = Limite(segundos))
                return JsonDocument.Parse(await Verificar(await Enviar(() => http.GetAsync(Base + ruta, cts.Token), segundos))).RootElement.Clone();
        }

        public async Task<JsonElement> Post(string ruta, object cuerpo, int segundos = 0)
        {
            var c = new StringContent(JsonSerializer.Serialize(cuerpo, Json), Encoding.UTF8, "application/json");
            using (var cts = Limite(segundos))
                return JsonDocument.Parse(await Verificar(await Enviar(() => http.PostAsync(Base + ruta, c, cts.Token), segundos))).RootElement.Clone();
        }

        /// <summary>¿Sigue abierto el AutoCAD conectado? Si no responde por estar ocupado, se considera vivo; si se cerró, la conexión se suelta.</summary>
        public async Task<bool> Vivo()
        {
            if (!Conectado) return false;
            try
            {
                var j = await Get("/api/estado", 5);
                var dib = Str(j, "dibujo");
                if (dib != null) Dibujo = dib;      // el usuario pudo cambiar de dibujo en AutoCAD
                return true;
            }
            catch (TimeoutException) { return true; }
            catch { return Conectado; }
        }

        static CancellationTokenSource Limite(int segundos) =>
            segundos > 0 ? new CancellationTokenSource(TimeSpan.FromSeconds(segundos)) : new CancellationTokenSource();

        /// <summary>Si AutoCAD (o el dibujo) se cerró, la conexión se da por perdida para que la próxima vez se busque de nuevo.</summary>
        async Task<HttpResponseMessage> Enviar(Func<Task<HttpResponseMessage>> f, int segundos)
        {
            try { return await f(); }
            catch (HttpRequestException ex)
            {
                Puerto = 0;
                throw new InvalidOperationException("Se perdió la conexión con AutoCAD (¿se cerró AutoCAD o el conector?). Vuelve a intentarlo para reconectar.", ex);
            }
            catch (TaskCanceledException ex)
            {
                throw new TimeoutException("AutoCAD no respondió" + (segundos > 0 ? " en " + segundos + " s" : "") +
                                           ". Puede haber un comando o un cuadro de diálogo abierto: pulsa Esc en AutoCAD y vuelve a intentarlo.", ex);
            }
        }

        static async Task<string> Verificar(HttpResponseMessage r)
        {
            var s = await r.Content.ReadAsStringAsync();
            if ((int)r.StatusCode == 409)
            {
                // conector 0.2.7+: AutoCAD no puede atender ahora (cuadro de diálogo o comando en curso)
                try
                {
                    var j = JsonDocument.Parse(s).RootElement;
                    long hw = j.TryGetProperty("hwnd", out var h) && h.TryGetInt64(out long n) ? n : 0;
                    throw new CadOcupadoException(Str(j, "bloqueo") ?? "ocupado", Str(j, "error") ?? "AutoCAD está ocupado.", Str(j, "comando"), Str(j, "ventana"), hw);
                }
                catch (JsonException) { throw new CadOcupadoException("ocupado", "AutoCAD está ocupado: " + s); }
            }
            if (!r.IsSuccessStatusCode)
            {
                string msg = s;
                try { msg = JsonDocument.Parse(s).RootElement.GetProperty("error").GetString(); } catch { }
                throw new InvalidOperationException(msg);
            }
            return s;
        }

        /// <summary>Lista todos los dibujos abiertos en el AutoCAD conectado (Multi-DWG).</summary>
        public async Task<List<DibujoAbierto>> Dibujos()
        {
            if (!Conectado) return new List<DibujoAbierto>();
            try
            {
                var j = await Get("/api/dibujos", 8);
                var lista = j.TryGetProperty("dibujos", out var d) ? d.Deserialize<List<DibujoAbierto>>(Json) ?? new List<DibujoAbierto>() : new List<DibujoAbierto>();
                foreach (var x in lista) x.Puerto = Puerto;
                return lista;
            }
            catch
            {
                // Conector anterior sin /api/dibujos: devolver al menos el dibujo activo
                return string.IsNullOrEmpty(Dibujo) ? new List<DibujoAbierto>() : new List<DibujoAbierto> { new DibujoAbierto { Nombre = System.IO.Path.GetFileName(Dibujo), Ruta = Dibujo, Activo = true, FactorSugerido = FactorSugerido, Puerto = Puerto } };
            }
        }

        /// <summary>Busca en todas las instancias activas de AutoCAD (puertos 7794-7797) si el dibujo indicado ya está abierto.</summary>
        public static async Task<(int puerto, DibujoAbierto dibujo)?> BuscarDibujoEnInstancias(string nombreORuta)
        {
            if (string.IsNullOrWhiteSpace(nombreORuta)) return null;
            using (var h = new HttpClient { Timeout = TimeSpan.FromSeconds(3) })
            {
                foreach (var p in Puertos)
                {
                    try
                    {
                        var j = JsonDocument.Parse(await h.GetStringAsync("http://localhost:" + p + "/api/dibujos")).RootElement;
                        if (!j.TryGetProperty("dibujos", out var d)) continue;
                        var lista = d.Deserialize<List<DibujoAbierto>>(Json) ?? new List<DibujoAbierto>();
                        var ruta = DibujoPedido.Abierto(lista.Select(x => x.Ruta), nombreORuta);
                        var hit = ruta == null ? null : lista.First(x => x.Ruta == ruta);
                        if (hit != null) { hit.Puerto = p; return (p, hit); }
                    }
                    catch { }
                }
            }
            return null;
        }

        /// <summary>Abre un archivo DWG en el AutoCAD conectado (tras confirmación del usuario en modo Multi-DWG).</summary>
        public async Task<JsonElement> AbrirDibujo(string ruta)
        {
            ComprobarLibre();
            var j = await Post("/api/abrir", new { ruta }, 190);
            LeerHwnd(j);
            if (j.TryGetProperty("dibujo", out var d) && d.ValueKind == JsonValueKind.String) Dibujo = d.GetString() ?? Dibujo;
            return j;
        }

        public async Task<List<ResultadoEval>> Evaluar(IEnumerable<(string clave, Regla regla, Medida medida)> reglas, Config cfg, bool detalle = false, int segundos = 0, string dibujo = null)
        {
            var cuerpo = new { dibujo = string.IsNullOrWhiteSpace(dibujo) ? null : dibujo, config = cfg, detalle = detalle ? "true" : "false", reglas = reglas.Select(x => new { clave = x.clave, regla = x.regla, medida = x.medida.ToString() }).ToList() };
            var j = await Post("/api/evaluar", cuerpo, segundos);
            return j.GetProperty("resultados").Deserialize<List<ResultadoEval>>(Json);
        }

        /// <summary>Ventana principal del AutoCAD conectado (de /api/estado o /api/ir).</summary>
        public long Hwnd { get; private set; }

        /// <summary>Al ir, dejar los objetos seleccionados en AutoCAD (con pinzamientos), listos para editar.</summary>
        public bool SeleccionarAlIr { get; set; } = true;

        /// <summary>Al ir a los objetos, AutoCAD pasa a ser la ventana activa. Desactivado, encuadra y selecciona sin quitarle el foco a quien llama.</summary>
        public bool ActivarAlIr { get; set; } = true;

        /// <summary>Al traer AutoCAD al frente, llevar el cursor al centro de su ventana.</summary>
        public bool CentrarCursor { get; set; } = true;

        /// <summary>Selecciona y encuadra los objetos en AutoCAD (soporta Multi-DWG y mostrarOcultos). Con traer=true, AutoCAD pasa a ser la ventana activa.</summary>
        public async Task<JsonElement> Ir(IEnumerable<string> handles, bool traer = true, string dibujo = null, bool mostrarOcultos = false)
        {
            ComprobarLibre();
            traer = traer && ActivarAlIr;
            bool traido = traer && TraerCad();
            var j = await Post("/api/ir", new
            {
                handles = handles.ToList(),
                seleccionar = SeleccionarAlIr ? "true" : "false",
                dibujo = string.IsNullOrWhiteSpace(dibujo) ? null : dibujo,
                mostrarOcultos = mostrarOcultos ? "true" : "false",
            }, 30);
            LeerHwnd(j);
            if (traer && !traido) TraerCad();
            return j;
        }

        /// <summary>Pone AutoCAD al frente con el cursor en el centro de su ventana (si CentrarCursor lo permite).
        /// Designar y Zona siempre lo traen: el usuario tiene que elegir ahí mismo.</summary>
        public bool TraerCad(bool centrarCursor = true) => Hwnd != 0 && Foco.Traer(new IntPtr(Hwnd), centrarCursor && CentrarCursor);

        void LeerHwnd(JsonElement j)
        {
            if (j.ValueKind == JsonValueKind.Object && j.TryGetProperty("hwnd", out var h) && h.TryGetInt64(out long n) && n != 0) Hwnd = n;
        }

        public async Task<JsonElement> Resaltar(Dictionary<string, short> mapa, string dibujo = null)
        {
            ComprobarLibre();
            return await Post("/api/resaltar", new { mapa, dibujo = string.IsNullOrWhiteSpace(dibujo) ? null : dibujo }, 30);
        }
        public Task<JsonElement> Contexto(string dibujo = null) =>
            string.IsNullOrWhiteSpace(dibujo) ? Get("/api/contexto") : Post("/api/contexto", new { dibujo });

        public async Task<List<ClaseDibujo>> Clases(string capas, string dibujo = null)
        {
            var j = await Post("/api/clases", new { capas, dibujo = string.IsNullOrWhiteSpace(dibujo) ? null : dibujo });
            return j.Deserialize<List<ClaseDibujo>>(Json) ?? new List<ClaseDibujo>();
        }

        public async Task<List<string>> Seleccion()
        {
            var j = await Get("/api/seleccion", 15);
            return j.GetProperty("handles").EnumerateArray().Select(x => x.GetString()).ToList();
        }

        /// <summary>Pide designar objetos en AutoCAD: AutoCAD pasa al frente para que el usuario designe ahí mismo.</summary>
        public async Task<List<string>> Designar(string mensaje)
        {
            ComprobarLibre();
            TraerCad();
            var j = await Post("/api/designar", new { mensaje });
            return j.GetProperty("handles").EnumerateArray().Select(x => x.GetString()).ToList();
        }

        public async Task<List<double[]>> Zona()
        {
            ComprobarLibre();
            TraerCad();
            var j = await Post("/api/zona", new { });
            return j.GetProperty("puntos").EnumerateArray().Select(p => p.EnumerateArray().Select(x => x.GetDouble()).ToArray()).ToList();
        }

        static string Str(JsonElement e, string k) => e.TryGetProperty(k, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;
    }
}
