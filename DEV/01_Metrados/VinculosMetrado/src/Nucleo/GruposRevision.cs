// Seguimiento de revisión por grupos (compartido por Excel VMX y AutoCAD VMT, sin dependencias de UI ni Office/CAD).
// Cada grupo agrupa revisiones (p. ej. "504.A - Subestructura") con la paleta completa de estados de metrado:
// Aprobada (Verde), Directo (Azul), Supuesto (Naranja), Revisar (Amarillo), Alerta (Rojo), No aplica (Gris) o sin marca.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace VinculosMetrado
{
    /// <summary>Estados y paleta oficial de revisión de metrados (directiva general §3.4), mapeados para Excel y AutoCAD.</summary>
    public static class EstadoRevisionMetrado
    {
        public const string Aprobada = "Aprobada";
        public const string Directo = "Directo";
        public const string Supuesto = "Supuesto";
        public const string Revisar = "Revisar";
        public const string Alerta = "Alerta";
        public const string NoAplica = "No aplica";

        public static readonly string[] Todos = { Aprobada, Directo, Supuesto, Revisar, Alerta, NoAplica };

        /// <summary>Nombre canónico del estado; "" = sin marca.</summary>
        public static string Normalizar(string s)
        {
            s = (s ?? "").Trim();
            if (s.Length == 0) return "";
            var n = Analizador.Normal(s);
            if (n.StartsWith("apro") || n.StartsWith("conf") || n == "verde" || n == "ok") return Aprobada;
            if (n.StartsWith("dir") || n.StartsWith("actu") || n == "azul") return Directo;
            if (n.StartsWith("sup") || n == "naranja" || n.StartsWith("conflic")) return Supuesto;
            if (n.StartsWith("rev") || n.StartsWith("pend") || n == "amarillo" || n.StartsWith("sin verif")) return Revisar;
            if (n.StartsWith("aler") || n.StartsWith("err") || n == "rojo" || n.StartsWith("sobr")) return Alerta;
            if (n == "no aplica" || n == "noaplica" || n == "na" || n == "gris") return NoAplica;
            if (n.StartsWith("quit") || n.StartsWith("limp") || n.StartsWith("ning") || n == "sin marca" || n == "none") return "";
            return "";
        }

        public static string Icono(string estado)
        {
            switch (Normalizar(estado))
            {
                case Aprobada: return "✔";
                case Directo: return "●";
                case Supuesto: return "◆";
                case Revisar: return "⚑";
                case Alerta: return "⚠";
                case NoAplica: return "—";
                default: return "○";
            }
        }

        /// <summary>Color de relleno pastel para celdas de Excel (#RRGGBB); null = sin relleno.</summary>
        public static string HexExcel(string estado)
        {
            switch (Normalizar(estado))
            {
                case Aprobada: return "#E2EFDA";  // RGB(226, 239, 218) Verde tenue
                case Directo: return "#DDEBF7";   // RGB(221, 235, 247) Azul claro
                case Supuesto: return "#FCE4D6";  // RGB(252, 228, 214) Naranja tenue
                case Revisar: return "#FFEB9C";   // RGB(255, 235, 156) Amarillo
                case Alerta: return "#FFC7CE";    // RGB(255, 199, 206) Rojo tenue
                case NoAplica: return "#D9D9D9";  // RGB(217, 217, 217) Gris tenue
                default: return null;
            }
        }

        /// <summary>Color entero BGR que espera Excel COM (Interior.Color = R + G*256 + B*65536); -1 = sin relleno.</summary>
        public static int BgrExcel(string estado)
        {
            switch (Normalizar(estado))
            {
                case Aprobada: return 226 + 239 * 256 + 218 * 65536; // 14348258
                case Directo: return 221 + 235 * 256 + 247 * 65536;  // 16247773
                case Supuesto: return 252 + 228 * 256 + 214 * 65536; // 14083324
                case Revisar: return 255 + 235 * 256 + 156 * 65536;  // 10284031
                case Alerta: return 255 + 199 * 256 + 206 * 65536;   // 13551615
                case NoAplica: return 217 + 217 * 256 + 217 * 65536; // 14277081
                default: return -1;
            }
        }

        /// <summary>Inverso de BgrExcel: detecta el estado correspondiente al relleno actual de una celda Excel ("" si no es de la paleta).</summary>
        public static string DesdeBgrExcel(int bgr)
        {
            foreach (var e in Todos) if (BgrExcel(e) == bgr) return e;
            return "";
        }

        /// <summary>Color vivo para botones e indicadores en paneles WPF (claro y oscuro).</summary>
        public static string HexBoton(string estado)
        {
            switch (Normalizar(estado))
            {
                case Aprobada: return "#2E8B57";
                case Directo: return "#1E6FD9";
                case Supuesto: return "#D97706";
                case Revisar: return "#B58900";
                case Alerta: return "#C0392B";
                case NoAplica: return "#6B7280";
                default: return "#8A939E";
            }
        }

        /// <summary>Color ACI adecuado para AutoCAD (DrawableOverrule no destructivo sobre fondo oscuro/claro).</summary>
        public static short AciCad(string estado)
        {
            switch (Normalizar(estado))
            {
                case Aprobada: return 3;    // Verde
                case Directo: return 150;   // Azul claro visible en fondo oscuro y claro
                case Supuesto: return 30;   // Naranja
                case Revisar: return 2;     // Amarillo
                case Alerta: return 1;      // Rojo
                case NoAplica: return 8;    // Gris
                default: return 0;
            }
        }
    }

    /// <summary>Un ítem dentro de un Grupo de Revisión: una celda de Excel (VMX) o un elemento/conjunto de handles en AutoCAD (VMT).</summary>
    public sealed class ItemRevision
    {
        public string Id { get; set; } = "";            // Excel: "Hoja!F755" · CAD: identificador único del elemento
        public string Etiqueta { get; set; } = "";      // Excel: "F755" · CAD: nombre corto ("Z1 Zapata EI", "V6 Ext.")
        public string Partida { get; set; } = "";       // p. ej. "504.A"
        public string Elemento { get; set; } = "";      // p. ej. "Estribo Izquierdo / Zapata / Z1"
        public string Columna { get; set; } = "";       // Excel: "Longitud", "Cantidad" · CAD: tipo o zona
        public string ValorTexto { get; set; } = "";    // valor actual resumido para la lista
        public List<string> Handles { get; set; } = new List<string>();
        public string Estado { get; set; } = "";        // EstadoRevisionMetrado.* o "" (sin marca)
        public string EstadoInicial { get; set; } = ""; // estado antes de la primera decisión del revisor
        public int? ColorPrevioExcel { get; set; }      // BGR previo antes de pintar (-1 = sin relleno, null = no registrado)
        public string Comentario { get; set; } = "";
        public string Autor { get; set; } = "";
        public DateTime? Fecha { get; set; }

        // ---- estados de celda (MLINK Excel 0.8.0, ver RevisionCeldas): los usa solo el complemento de Excel
        /// <summary>Observada con error (rojo) en lugar de duda (amarillo).</summary>
        public bool Grave { get; set; }
        /// <summary>De dónde sale el dato: Directo del plano, Sin cota, Calculado o Supuesto. No es un estado.</summary>
        public string Sustento { get; set; } = "";
        /// <summary>Valor de la celda al poner el estado; null = aún sin valor de referencia.</summary>
        public string ValorMarcado { get; set; }
        /// <summary>0 = paleta antigua (Directo, Supuesto, Revisar, Alerta); 2 = estados de celda.</summary>
        public int Esquema { get; set; }
        /// <summary>El color de la celda en Excel debe volver a ponerse (tras pasar a los estados de celda).</summary>
        public bool Repintar { get; set; }

        public bool PendienteRevision => Estado != EstadoRevisionMetrado.Aprobada && Estado != EstadoRevisionMetrado.NoAplica;

        public void Marcar(string estado, string comentario, string autor, DateTime cuando, bool cambiarEstado = true)
        {
            if (cambiarEstado)
            {
                var norm = EstadoRevisionMetrado.Normalizar(estado);
                if (EstadoInicial.Length == 0 && Estado.Length > 0 && norm != Estado) EstadoInicial = Estado;
                Estado = norm;
            }
            if (comentario != null) Comentario = comentario.Trim();
            if (!string.IsNullOrWhiteSpace(autor)) Autor = autor.Trim();
            Fecha = cuando;
        }

        public void QuitarMarca()
        {
            Estado = "";
            Comentario = "";
            Fecha = null;
            Grave = false;
        }
    }

    /// <summary>Agrupa ítems de revisión para una partida, sección o frente de trabajo (p. ej. "504.A - Losa y Vigas").</summary>
    public sealed class GrupoRevision
    {
        public string Id { get; set; } = Guid.NewGuid().ToString("N").Substring(0, 8);
        public string Nombre { get; set; } = "";
        public string Partida { get; set; } = "";
        public string Hoja { get; set; } = "";
        public string Descripcion { get; set; } = "";
        public DateTime Creado { get; set; } = DateTime.Now;
        public DateTime Actualizado { get; set; } = DateTime.Now;
        public List<ItemRevision> Items { get; set; } = new List<ItemRevision>();
        /// <summary>Grupos que reúne (p. ej. «Todo P04»): sus celdas aparecen también aquí, con el mismo estado. Vacío = grupo simple.</summary>
        public List<string> Incluye { get; set; } = new List<string>();

        public ItemRevision Item(string id) =>
            Items?.FirstOrDefault(x => string.Equals(x.Id, id, StringComparison.OrdinalIgnoreCase));
    }

    public sealed class ResumenGrupoRevision
    {
        public int Total;
        public int SinMarca;
        public int Aprobadas;
        public int Directo;
        public int Supuesto;
        public int Revisar;
        public int Alerta;
        public int NoAplica;
        public int PorRevisar => Total - Aprobadas - NoAplica;
        public double PctCerrado => Total == 0 ? 0 : (double)(Aprobadas + NoAplica) / Total;
    }

    public static class MotorRevision
    {
        /// <summary>
        /// Las celdas de los grupos siguen a su celda de Excel (filas insertadas, borradas o movidas). movidas: clave anterior → nueva;
        /// borradas: claves cuya celda ya no existe (quedan en el grupo como registro, sin apuntar a la celda que ocupó su lugar).
        /// </summary>
        public static int Mover(IEnumerable<GrupoRevision> grupos, IDictionary<string, string> movidas, ICollection<string> borradas)
        {
            int n = 0;
            foreach (var g in grupos ?? Enumerable.Empty<GrupoRevision>())
                foreach (var it in g.Items ?? new List<ItemRevision>())
                {
                    var id = it.Id ?? "";
                    int i = id.LastIndexOf('!');
                    if (i < 0) continue;
                    if (movidas.TryGetValue(id, out var nueva)) { it.Id = nueva; it.Etiqueta = nueva.Substring(nueva.LastIndexOf('!') + 1); n++; }
                    else if (borradas.Contains(id)) { it.Id = id.Substring(0, i + 1) + "#BORRADA:" + id.Substring(i + 1); it.Etiqueta = id.Substring(i + 1) + " (borrada)"; n++; }
                }
            return n;
        }

        public static readonly string[] Vistas =
        {
            "Por revisar", "Sin marca", "Marcados",
            EstadoRevisionMetrado.Aprobada, EstadoRevisionMetrado.Directo, EstadoRevisionMetrado.Supuesto,
            EstadoRevisionMetrado.Revisar, EstadoRevisionMetrado.Alerta, EstadoRevisionMetrado.NoAplica,
            "Todas",
        };

        // ------------------------------------------------------------ dónde buscar, comentario y orden (0.7.6)

        public const string EnTodo = "Todo", EnCelda = "Celda", EnElemento = "Elemento", EnComentario = "Comentario";
        public static readonly string[] Campos = { EnTodo, EnCelda, EnElemento, EnComentario };

        public const string ConComentario = "Con comentario", SinComentario = "Sin comentario";
        public static readonly string[] FiltrosComentario = { "Con o sin comentario", ConComentario, SinComentario };

        public const string OrdenGrupo = "Orden del grupo", OrdenHoja = "Por fila", OrdenColumna = "Por columna", OrdenEstado = "Por estado",
                            OrdenElemento = "Por elemento", OrdenFecha = "Por fecha de revisión";
        public static readonly string[] Ordenes = { OrdenGrupo, OrdenHoja, OrdenColumna, OrdenEstado, OrdenElemento, OrdenFecha };

        /// <summary>Filtra por vista, por texto en un campo y por si tiene comentario. En «Celda» valen F350, F (columna), 350 (fila), F350:L360, F:H, 350:360 y varias con coma o espacio.</summary>
        public static List<ItemRevision> Filtrar(IEnumerable<ItemRevision> items, string vista, string campo, string texto, string comentario)
        {
            var l = Filtrar(items, vista, campo == null || campo == EnTodo ? texto : "");
            if (comentario == ConComentario) l = l.Where(x => !string.IsNullOrWhiteSpace(x.Comentario)).ToList();
            else if (comentario == SinComentario) l = l.Where(x => string.IsNullOrWhiteSpace(x.Comentario)).ToList();
            if (string.IsNullOrWhiteSpace(texto)) return l;
            if (campo == EnCelda) return l.Where(x => EsCelda(x, texto)).ToList();
            var q = Analizador.Normal(texto);
            if (campo == EnElemento) return l.Where(x => Analizador.Normal(x.Elemento + " " + x.Columna).Contains(q)).ToList();
            if (campo == EnComentario) return l.Where(x => Analizador.Normal(x.Comentario).Contains(q)).ToList();
            return l;
        }

        static bool Posicion(ItemRevision it, out string hoja, out int fila, out int col)
        {
            var id = it?.Id ?? "";
            int b = id.LastIndexOf('!');
            hoja = b > 0 ? id.Substring(0, b) : "";
            var r = id.Substring(b + 1);
            int p = r.IndexOf('.');
            return RefXl.Parse(p > 0 ? r.Substring(0, p) : r, out fila, out col);
        }

        /// <summary>Extremo de un rango: celda, columna sola (fila 0) o fila sola (columna 0).</summary>
        static bool Extremo(string s, out int fila, out int col)
        {
            fila = col = 0;
            s = s.Replace("$", "").Trim().ToUpperInvariant();
            if (s.Length == 0) return false;
            if (s.All(c => c >= '0' && c <= '9')) return int.TryParse(s, out fila) && fila > 0;
            if (s.Length <= 3 && s.All(c => c >= 'A' && c <= 'Z')) { foreach (var c in s) col = col * 26 + (c - 'A' + 1); return true; }
            return RefXl.Parse(s, out fila, out col);
        }

        public static bool EsCelda(ItemRevision it, string texto)
        {
            if (!Posicion(it, out _, out int f, out int c)) return Analizador.Normal(it?.Etiqueta).Contains(Analizador.Normal(texto));
            var limpio = System.Text.RegularExpressions.Regex.Replace(texto, @"\s*:\s*", ":");
            foreach (var parte in limpio.Split(new[] { ',', ';', ' ' }, StringSplitOptions.RemoveEmptyEntries))
            {
                int dp = parte.IndexOf(':');
                if (dp >= 0)
                {
                    if (!Extremo(parte.Substring(0, dp), out int f1, out int c1)) continue;
                    if (!Extremo(parte.Substring(dp + 1), out int f2, out int c2)) { f2 = f1; c2 = c1; }     // «F350:» mientras se escribe
                    bool filas = f1 == 0 || f2 == 0 || (f >= Math.Min(f1, f2) && f <= Math.Max(f1, f2));
                    bool cols = c1 == 0 || c2 == 0 || (c >= Math.Min(c1, c2) && c <= Math.Max(c1, c2));
                    if (filas && cols) return true;
                    continue;
                }
                if (!Extremo(parte, out int fu, out int cu)) continue;
                // la fila vale por su comienzo, para que la lista se vaya reduciendo mientras se escribe: F35 muestra F35, F350, F351…
                if ((cu == 0 || cu == c) && (fu == 0 || f.ToString(CultureInfo.InvariantCulture).StartsWith(fu.ToString(CultureInfo.InvariantCulture), StringComparison.Ordinal))) return true;
            }
            return false;
        }

        /// <summary>Lo que más atención pide va primero; lo cerrado, al final.</summary>
        static int Urgencia(ItemRevision it)
        {
            // estados de celda (Excel 0.8.0)
            if (it.Estado == EstadoCelda.Observada) return it.Grave ? 0 : 1;
            if (it.Estado == EstadoCelda.Corregida) return 2;
            switch (EstadoRevisionMetrado.Normalizar(it.Estado))
            {
                case EstadoRevisionMetrado.Alerta: return 0;
                case EstadoRevisionMetrado.Revisar: return 1;
                case EstadoRevisionMetrado.Supuesto: return 2;
                case "": return 3;
                case EstadoRevisionMetrado.Directo: return 4;
                case EstadoRevisionMetrado.NoAplica: return 5;
                default: return 6;
            }
        }

        /// <summary>Lista ordenada (los empates siguen la posición en la hoja). «Orden del grupo» la deja como está; al revés, la invierte.</summary>
        public static List<ItemRevision> Ordenar(IEnumerable<ItemRevision> items, string orden, bool alReves = false)
        {
            var l = (items ?? Enumerable.Empty<ItemRevision>()).ToList();
            int Hoja(ItemRevision a, ItemRevision b, bool porColumna)
            {
                bool pa = Posicion(a, out var ha, out int fa, out int ca), pb = Posicion(b, out var hb, out int fb, out int cb);
                if (pa != pb) return pa ? -1 : 1;
                if (!pa) return Revisiones.Comparar(a.Etiqueta, b.Etiqueta);
                int r = string.Compare(ha, hb, StringComparison.OrdinalIgnoreCase);
                if (r != 0) return r;
                return porColumna ? (ca != cb ? ca.CompareTo(cb) : fa.CompareTo(fb)) : (fa != fb ? fa.CompareTo(fb) : ca.CompareTo(cb));
            }
            Comparison<ItemRevision> cmp;
            switch (orden)
            {
                case OrdenHoja: cmp = (a, b) => 0; break;
                case OrdenColumna: cmp = (a, b) => Hoja(a, b, true); break;
                case OrdenEstado: cmp = (a, b) => Urgencia(a).CompareTo(Urgencia(b)); break;
                case OrdenElemento: cmp = (a, b) => Revisiones.Comparar(a.Elemento, b.Elemento); break;
                case OrdenFecha: cmp = (a, b) => (a.Fecha ?? DateTime.MinValue).CompareTo(b.Fecha ?? DateTime.MinValue); break;
                default: if (alReves) l.Reverse(); return l;
            }
            int s = alReves ? -1 : 1;
            bool invertirEmpate = orden == OrdenHoja && alReves;
            return l.OrderBy(x => x, Comparer<ItemRevision>.Create((a, b) =>
            {
                int r = s * cmp(a, b);
                return r != 0 ? r : invertirEmpate ? -Hoja(a, b, false) : Hoja(a, b, false);
            })).ToList();
        }

        /// <summary>
        /// Celda que sigue después de marcar: la primera que venía detrás de la última marcada y continúa en la lista. null si no hay más.
        /// Se toma el orden de antes de marcar, porque la marca puede sacar la celda del filtro o moverla.
        /// </summary>
        public static string SiguienteId(IList<string> antes, ICollection<string> marcadas, ICollection<string> ahora)
        {
            int u = -1;
            for (int i = 0; i < antes.Count; i++) if (marcadas.Contains(antes[i])) u = i;
            for (int i = u + 1; i < antes.Count; i++) if (ahora.Contains(antes[i])) return antes[i];
            return null;
        }

        public static List<ItemRevision> Filtrar(IEnumerable<ItemRevision> items, string vista, string texto)
        {
            var q = Analizador.Normal(texto);
            return (items ?? Enumerable.Empty<ItemRevision>()).Where(it =>
            {
                bool ok;
                switch (vista)
                {
                    case "Por revisar": ok = it.PendienteRevision; break;
                    case "Sin marca": ok = string.IsNullOrEmpty(it.Estado); break;
                    case "Marcados": ok = !string.IsNullOrEmpty(it.Estado); break;
                    case "Todas":
                    case null:
                    case "": ok = true; break;
                    default:
                        var est = EstadoRevisionMetrado.Normalizar(vista);
                        ok = est.Length == 0 || string.Equals(it.Estado, est, StringComparison.OrdinalIgnoreCase);
                        break;
                }
                if (!ok) return false;
                if (q.Length == 0) return true;
                var bolsa = Analizador.Normal(it.Etiqueta + " " + it.Elemento + " " + it.Columna + " " + it.Partida + " " + it.ValorTexto + " " + it.Comentario + " " + it.Estado);
                return bolsa.Contains(q);
            }).ToList();
        }

        public static ResumenGrupoRevision Resumir(GrupoRevision g)
        {
            var r = new ResumenGrupoRevision();
            if (g?.Items == null) return r;
            r.Total = g.Items.Count;
            foreach (var it in g.Items)
            {
                switch (EstadoRevisionMetrado.Normalizar(it.Estado))
                {
                    case EstadoRevisionMetrado.Aprobada: r.Aprobadas++; break;
                    case EstadoRevisionMetrado.Directo: r.Directo++; break;
                    case EstadoRevisionMetrado.Supuesto: r.Supuesto++; break;
                    case EstadoRevisionMetrado.Revisar: r.Revisar++; break;
                    case EstadoRevisionMetrado.Alerta: r.Alerta++; break;
                    case EstadoRevisionMetrado.NoAplica: r.NoAplica++; break;
                    default: r.SinMarca++; break;
                }
            }
            return r;
        }

        static string Csv(string s)
        {
            s = s ?? "";
            return s.IndexOfAny(new[] { ';', '"', '\n', '\r' }) >= 0 ? "\"" + s.Replace("\"", "\"\"") + "\"" : s;
        }

        public static string ExportarCsv(GrupoRevision g, string origen)
        {
            var sb = new StringBuilder();
            sb.AppendLine("# VinculosMetrado Revisión · Grupo: " + (g?.Nombre ?? "") + " · Origen: " + (origen ?? "") + " · " + DateTime.Now.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture));
            sb.AppendLine("Id;Etiqueta;Partida;Elemento;Columna;Valor;Estado;Estado inicial;Comentario;Handles;Autor;Fecha");
            foreach (var it in g?.Items ?? Enumerable.Empty<ItemRevision>())
            {
                sb.AppendLine(string.Join(";", new[]
                {
                    it.Id, it.Etiqueta, it.Partida, it.Elemento, it.Columna, it.ValorTexto,
                    it.Estado, it.EstadoInicial, it.Comentario,
                    it.Handles != null ? string.Join(" ", it.Handles) : "",
                    it.Autor, it.Fecha?.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture) ?? "",
                }.Select(Csv)));
            }
            return sb.ToString();
        }
    }
}
