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
        public static readonly string[] Vistas =
        {
            "Por revisar", "Sin marca", "Marcados",
            EstadoRevisionMetrado.Aprobada, EstadoRevisionMetrado.Directo, EstadoRevisionMetrado.Supuesto,
            EstadoRevisionMetrado.Revisar, EstadoRevisionMetrado.Alerta, EstadoRevisionMetrado.NoAplica,
            "Todas",
        };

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
