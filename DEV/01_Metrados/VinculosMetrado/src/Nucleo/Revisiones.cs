// Revisión de secciones por el usuario: la marca (estado, comentario, pendiente o atendida) y los textos del recuadro.
// Sin AutoCAD, para poder probarlo aparte. La guarda en el DWG el conector (Secciones.cs).
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace VinculosMetrado
{
    /// <summary>Estados de una sección (directiva general de metrados, 3.6) y su capa.</summary>
    public static class EstadoSeccion
    {
        public const string Conforme = "CONFORME", Revisar = "REVISAR", Error = "ERROR", NoAplica = "NO APLICA";
        public static readonly string[] Todos = { Conforme, Revisar, Error, NoAplica };

        /// <summary>Nombre canónico; "" si no es un estado.</summary>
        public static string Normalizar(string s)
        {
            s = (s ?? "").Trim().ToUpperInvariant();
            return s.StartsWith("CONF") ? Conforme : s.StartsWith("REV") ? Revisar : s.StartsWith("ERR") ? Error : Regex.IsMatch(s, @"^NO\s*APLICA$") ? NoAplica : "";
        }

        /// <summary>Lo que sigue al estado en el nombre de la capa: "-202" en 95-EMET-REV-202; "" si no lleva nada o no es una capa de estado.</summary>
        public static string SufijoDeCapa(string capa) { var e = DeCapa(capa); return e.Length == 0 ? "" : capa.Substring(Base(e).Length); }

        static string Base(string estado) =>
            estado == Conforme ? "95-EMET-CONF" : estado == Revisar ? "95-EMET-REV" : estado == Error ? "95-EMET-ERR" : estado == NoAplica ? "95-EMET-NA" : "";

        /// <summary>Capa del recuadro. Cada partida puede tener las suyas, con su código al final (95-EMET-CONF-201B).</summary>
        public static string Capa(string estado, string app = "") { var b = Base(estado); return b.Length == 0 ? "" : b + Rutina.De(app).Sufijo; }

        public static string DeCapa(string capa) => Todos.FirstOrDefault(e => string.Equals(Base(e), capa, StringComparison.OrdinalIgnoreCase) ||
                                                                             (capa ?? "").StartsWith(Base(e) + "-", StringComparison.OrdinalIgnoreCase)) ?? "";
        public static short Color(string estado) => estado == Conforme ? (short)3 : estado == Revisar ? (short)30 : estado == NoAplica ? (short)8 : (short)1;

        static readonly Regex Palabra = new Regex(@"\b(CONFORME|REVISAR|ERROR|NO APLICA)\b", RegexOptions.Compiled);

        /// <summary>El texto es el rótulo principal de la sección: empieza por su nombre y trae un estado escrito.</summary>
        public static bool EsRotulo(string texto, string id)
        {
            texto = (texto ?? "").TrimStart();
            return !string.IsNullOrEmpty(id) && texto.StartsWith(id, StringComparison.OrdinalIgnoreCase) &&
                   (texto.Length == id.Length || char.IsWhiteSpace(texto[id.Length])) && Palabra.IsMatch(texto, id.Length);
        }

        public static string EnRotulo(string texto) { var m = Palabra.Match(texto ?? ""); return m.Success ? m.Value : ""; }
        public static string CambiarRotulo(string texto, string estado) => Palabra.Replace(texto ?? "", estado, 1);
    }

    /// <summary>
    /// Una revisión: los recuadros que dibuja una rutina, reconocidos por la aplicación de su XDATA. Una misma progresiva puede tener recuadro en varias.
    /// Tiene nombre siempre; partida, solo si corresponde a una. Además de las fijas, cada dibujo puede declarar las suyas (diccionario VMT_REVISIONES).
    /// </summary>
    public sealed class Rutina
    {
        public string App = "", Nombre = "", Partida = "", Sufijo = "";
        public bool MideLongitud;     // sus objetos TRAZO dan la longitud de la sección

        static readonly Rutina[] Fijas =
        {
            new Rutina { App = "MPF", Nombre = "Perfilado", Partida = "210.A", MideLongitud = true },
            new Rutina { App = "MDB", Nombre = "Desbroce", Partida = "201.B", Sufijo = "-201B", MideLongitud = true },
            new Rutina { App = "PMA", Nombre = "Alcantarillas" },
            new Rutina { App = "MEX", Nombre = "Corte", Partida = "202", Sufijo = "-202" },           // su medida es un área (HATCH)
            new Rutina { App = "MTE", Nombre = "Terraplén", Partida = "205.A", Sufijo = "-205A" },
        };
        static Rutina[] todas = Fijas;

        public static bool EsFija(string app) => Fijas.Any(f => f.App == app);

        /// <summary>Las fijas y las que se han leído de los dibujos.</summary>
        public static Rutina[] Todas => todas;

        public static Rutina De(string app) => todas.FirstOrDefault(r => r.App == app) ?? new Rutina { App = app ?? "" };

        /// <summary>
        /// Agrega o actualiza las revisiones de un dibujo. Las fijas no cambian. Sin nombre no se pierde el que ya se conocía por otro dibujo.
        /// </summary>
        public static void Registrar(IEnumerable<Rutina> delDibujo)
        {
            var l = todas.ToList();
            foreach (var r in delDibujo)
            {
                if (string.IsNullOrEmpty(r.App) || EsFija(r.App)) continue;
                int i = l.FindIndex(x => x.App == r.App);
                if (i < 0) { l.Add(r); continue; }
                l[i] = r.Nombre.Length > 0 ? r : new Rutina { App = r.App, Nombre = l[i].Nombre, Partida = l[i].Partida, Sufijo = r.Sufijo, MideLongitud = l[i].MideLongitud };
            }
            todas = l.ToArray();
        }

        /// <summary>Cómo se muestra: "Alcantarillas", "Perfilado · 210.A" o, si no declara su nombre, "Sin nombre (XYZ)".</summary>
        public string Titulo => (Nombre.Length > 0 ? Nombre : "Sin nombre (" + App + ")") + (Partida.Length > 0 ? " · " + Partida : "");

        /// <summary>Palabra clave de cada revisión para la línea de comandos: sin espacios ni signos, y distinta de las demás.</summary>
        public static Dictionary<string, string> Claves(IEnumerable<string> apps)
        {
            var res = new Dictionary<string, string>();
            foreach (var a in apps)
            {
                var r = De(a);
                var sb = new StringBuilder();
                foreach (var p in Regex.Split((r.Nombre.Length > 0 ? r.Nombre : a) + " " + r.Partida, @"[^\p{L}\p{Nd}]+"))
                    if (p.Length > 0) sb.Append(char.ToUpperInvariant(p[0])).Append(p.Substring(1));
                var k = sb.ToString();
                if (k.Length == 0 || res.Values.Contains(k, StringComparer.OrdinalIgnoreCase)) k += Regex.Replace(a, @"[^\p{L}\p{Nd}]+", "");
                for (int n = 2; k.Length == 0 || res.Values.Contains(k, StringComparer.OrdinalIgnoreCase); n++) k = sb + n.ToString(CultureInfo.InvariantCulture);
                res[a] = k;
            }
            return res;
        }

        /// <summary>App cuya partida aparece en un texto ("Longitud 201.B, sin vía existente (m)" → MDB); "" si ninguna.</summary>
        public static string EnTexto(string texto) =>
            Todas.FirstOrDefault(r => r.Partida.Length > 0 && char.IsDigit(r.Partida[0]) && Regex.IsMatch(texto ?? "", @"(?<![\w.])" + Regex.Escape(r.Partida) + @"(?!\w|\.\w)", RegexOptions.IgnoreCase))?.App ?? "";
    }

    /// <summary>Lo que el usuario decidió o pidió sobre una sección. Se guarda en el DWG, aparte del recuadro.</summary>
    public sealed class MarcaSeccion
    {
        public string App = "";              // MPF (perfilado), MDB (desbroce), PMA (alcantarillas) o la de otra revisión
        public string Id = "";               // progresiva o alcantarilla
        public string Estado = "";           // estado que decide el usuario; "" = solo dejó un comentario
        public string Calculado = "";        // estado que tenía el recuadro antes de la primera marca, o el del último recálculo
        public string Comentario = "";
        public bool Pendiente = true;        // falta pasarla al reporte
        public double Fecha;                 // fecha OLE de la última marca
        public double Atendida;              // fecha OLE en que se pasó al reporte
        public string Respuesta = "";        // qué se hizo al atenderla

        /// <summary>
        /// Registra lo que marca el usuario. estado null = no cambia el estado; comentario null = no cambia el comentario.
        /// actual: estado del recuadro antes de marcar.
        /// </summary>
        public void Marcar(string estado, string comentario, string actual, DateTime cuando)
        {
            if (Calculado.Length == 0) Calculado = EstadoSeccion.Normalizar(actual);
            if (estado != null) Estado = EstadoSeccion.Normalizar(estado);
            if (comentario != null) Comentario = Limpio(comentario);
            Pendiente = true; Fecha = cuando.ToOADate(); Atendida = 0; Respuesta = "";
        }

        public void Atender(string respuesta, DateTime cuando) { Pendiente = false; Atendida = cuando.ToOADate(); Respuesta = Limpio(respuesta); }

        public static string Limpio(string s) => Regex.Replace(s ?? "", @"\s+", " ").Trim();

        /// <summary>Clave en el diccionario del DWG: solo letras, números, guion y guion bajo, distinta para cada sección.</summary>
        public static string Clave(string app, string id)
        {
            var sb = new StringBuilder(app).Append('_');
            foreach (var ch in (id ?? "").ToUpperInvariant())
                if ((ch >= 'A' && ch <= 'Z') || (ch >= '0' && ch <= '9') || ch == '-') sb.Append(ch);
                else sb.Append('_').Append(((int)ch).ToString("X", CultureInfo.InvariantCulture)).Append('_');
            return sb.ToString();
        }
    }

    /// <summary>Una sección del dibujo con su recuadro y, si la hay, la marca del usuario.</summary>
    public sealed class SeccionLeida
    {
        public string App { get; set; } = "";
        public string Id { get; set; } = "";
        public string Estado { get; set; } = "";        // el del recuadro (por su capa)
        public string Rotulo { get; set; } = "";        // el escrito en el rótulo
        public string Motivo { get; set; } = "";
        public double? Longitud { get; set; }           // suma de trazos (solo rutinas que miden longitudes)
        public string Recuadro { get; set; } = "";      // handle
        public double X0, Y0, X1, Y1;
        public int Recuadros;                           // con esa progresiva en la misma partida: debería haber uno
        public MarcaSeccion Marca;

        public string Calculado => Marca != null && Marca.Calculado.Length > 0 ? Marca.Calculado : Estado;
        public bool Pendiente => Marca != null && Marca.Pendiente;
        /// <summary>Tiene un trazo medible, o es de una rutina que no mide longitudes.</summary>
        public bool SinMedida => Rutina.De(App).MideLongitud && (Longitud ?? 0) < 1e-6;

        /// <summary>El recuadro se cambió a mano, sin pasar por VMTSECMARCAR: capa y rótulo no dicen lo mismo, o no es lo que decidió el usuario.</summary>
        public string Aviso
        {
            get
            {
                if (Recuadro.Length == 0) return "La marca no tiene recuadro en el dibujo";
                if (Recuadros > 1 && Rutina.De(App).MideLongitud) return "Hay " + Recuadros + " recuadros con esta progresiva: el estado se aplica a todos";
                if (Estado.Length == 0) return "El recuadro no está en una capa de estado";
                if (Rotulo.Length > 0 && Rotulo != Estado) return "La capa dice " + Estado + " y el rótulo " + Rotulo;
                if (Marca != null && Marca.Estado.Length > 0 && Marca.Estado != Estado) return "El usuario marcó " + Marca.Estado + " y el recuadro dice " + Estado;
                if (Marca != null && Marca.Estado == EstadoSeccion.Conforme && SinMedida) return "CONFORME sin longitud medida";
                if (Estado == EstadoSeccion.NoAplica && Rutina.De(App).MideLongitud && !SinMedida) return "NO APLICA con longitud medida";
                return "";
            }
        }

        public object ParaApi() => new
        {
            app = App, revision = Rutina.De(App).Titulo, seccion = Id, estado = Estado, calculado = Calculado, usuario = Marca?.Estado ?? "", comentario = Marca?.Comentario ?? "",
            pendiente = Pendiente, fecha = Fecha(Marca?.Fecha), atendida = Fecha(Marca?.Atendida), respuesta = Marca?.Respuesta ?? "",
            motivo = Motivo, longitud = Longitud == null ? (double?)null : Math.Round(Longitud.Value, 4), recuadro = Recuadro, aviso = Aviso,
        };

        /// <summary>Con milésimas: identifica la marca al atenderla, y dos marcas pueden caer en el mismo minuto.</summary>
        public static string Fecha(double? f) => f == null || f.Value <= 0 ? "" : DateTime.FromOADate(f.Value).ToString("yyyy-MM-dd HH:mm:ss.fff", CultureInfo.InvariantCulture);
    }

    public static class Revisiones
    {
        /// <summary>Filtro de la paleta: Por revisar (sin decidir por el usuario y no CONFORME ni NO APLICA), Pendientes, Marcadas, un estado o Todas; y un texto.</summary>
        public static List<SeccionLeida> Filtrar(IEnumerable<SeccionLeida> l, string vista, string texto)
        {
            texto = Analizador.Normal(texto);
            return l.Where(s =>
            {
                bool v = vista == "Por revisar" ? s.Estado != EstadoSeccion.Conforme && s.Estado != EstadoSeccion.NoAplica && s.Marca == null || s.Aviso.Length > 0
                       : vista == "Pendientes" ? s.Pendiente
                       : vista == "Marcadas" ? s.Marca != null
                       : EstadoSeccion.Todos.Contains(vista) ? s.Estado == vista : true;
                return v && (texto.Length == 0 || Analizador.Normal(s.Id + " " + s.Motivo + " " + s.Marca?.Comentario).Contains(texto));
            }).ToList();
        }

        /// <summary>Lugar de la primera sección que sigue a esa en una lista ordenada, esté o no la propia sección en ella; -1 si no hay más.</summary>
        public static int Siguiente(IList<SeccionLeida> l, string id)
        {
            for (int i = 0; i < l.Count; i++) if (Comparar(l[i].Id, id) > 0) return i;
            return -1;
        }

        /// <summary>Orden natural: 2 antes que 10, y las progresivas por su valor.</summary>
        public static int Comparar(string a, string b)
        {
            var ra = Regex.Matches(a ?? "", @"\d+|\D+"); var rb = Regex.Matches(b ?? "", @"\d+|\D+");
            for (int i = 0; i < Math.Min(ra.Count, rb.Count); i++)
            {
                int c = long.TryParse(ra[i].Value, out long x) && long.TryParse(rb[i].Value, out long y)
                    ? x.CompareTo(y) : string.Compare(ra[i].Value, rb[i].Value, StringComparison.OrdinalIgnoreCase);
                if (c != 0) return c;
            }
            return ra.Count.CompareTo(rb.Count);
        }

        static string Csv(string s) { s = s ?? ""; return s.IndexOfAny(new[] { ';', '"', '\n', '\r' }) >= 0 ? "\"" + s.Replace("\"", "\"\"") + "\"" : s; }

        /// <summary>Marcas y avisos del dibujo, una fila por sección.</summary>
        public static string Informe(IEnumerable<SeccionLeida> l, string dibujo)
        {
            var sb = new StringBuilder("Dibujo;Rutina;Revision;Seccion;Estado del recuadro;Estado calculado;Estado del usuario;Comentario;Pendiente;Fecha;Atendida;Respuesta;Motivo;Longitud (m);Aviso\r\n");
            foreach (var s in l.Where(x => x.Marca != null || x.Aviso.Length > 0))
                sb.Append(string.Join(";", new[]
                {
                    dibujo, s.App, Rutina.De(s.App).Titulo, s.Id, s.Estado, s.Calculado, s.Marca?.Estado, s.Marca?.Comentario, s.Pendiente ? "Si" : "No", SeccionLeida.Fecha(s.Marca?.Fecha),
                    SeccionLeida.Fecha(s.Marca?.Atendida), s.Marca?.Respuesta, s.Motivo, s.Longitud?.ToString("0.0000", CultureInfo.InvariantCulture), s.Aviso,
                }.Select(Csv))).Append("\r\n");
            return sb.ToString();
        }
    }
}
