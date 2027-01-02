// Estados de celda de la revisión en Excel (MLINK Excel 0.8.0). Sin dependencias de UI ni de Office.
// La celda dice en qué etapa está; las notas solo explican:
//   Pendiente (sin dato) y Por verificar (con dato, sin revisar) los pone MLINK según el valor de la celda;
//   Observada (duda en amarillo o error en rojo), Aprobada y No aplica los pone el revisor;
//   Corregida la pone MLINK cuando cambia el valor de una celda observada. Si cambia una aprobada, vuelve a Por verificar.
// Una misma celda puede estar en varios grupos: el estado es uno solo y se copia a todos.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace VinculosMetrado
{
    public static class EstadoCelda
    {
        // guardados en ItemRevision.Estado
        public const string Observada = "Observada", Corregida = "Corregida", Aprobada = EstadoRevisionMetrado.Aprobada, NoAplica = EstadoRevisionMetrado.NoAplica;
        // visibles: los dos primeros salen del valor de la celda; Error es una observada grave
        public const string Pendiente = "Pendiente", PorVerificar = "Por verificar", Error = "Error";               // 0.9.4: se muestra solo «Error» (se guarda como Observada grave)
        // 0.9.0: Pendiente también se puede poner a mano (p. ej. una celda con dato que aún falta sustentar); se guarda como «Pendiente»
        // 0.9.1: Sin estado: la celda sigue en el grupo pero sin ninguna etapa ni color de MLINK (vuelve su relleno original); no cuenta como cerrada
        public const string SinEstado = "Sin estado";
        // acciones del revisor
        public const string AccionError = "Error", AccionQuitar = "Quitar";

        /// <summary>Orden de etapas para listas y leyendas.</summary>
        public static readonly string[] Visibles = { SinEstado, Pendiente, PorVerificar, Observada, Error, Corregida, Aprobada, NoAplica };

        /// <summary>Estado guardado canónico ("" = sin marca). Acepta también los nombres de la paleta antigua.</summary>
        public static string Normalizar(string s)
        {
            var n = Analizador.Normal(s);
            if (n.Length == 0) return "";
            if (n.StartsWith("obs") || n.StartsWith("rev") || n.StartsWith("aler") || n.StartsWith("err")) return Observada;
            if (n.StartsWith("corr")) return Corregida;
            if (n.StartsWith("pend")) return Pendiente;
            if (n.StartsWith("sin est") || n == "ninguno" || n == "ninguna") return SinEstado;
            if (n.StartsWith("apro") || n.StartsWith("conf")) return Aprobada;
            if (n == "no aplica" || n == "noaplica" || n == "na") return NoAplica;
            return "";
        }

        public static bool ValorVacio(string v)
        {
            v = (v ?? "").Trim();
            return v.Length == 0 || v == "0" || v == "-" || v == "—";
        }

        /// <summary>Etapa que se muestra: la marcada o, sin marca, Pendiente / Por verificar según el valor.</summary>
        public static string Visible(ItemRevision it)
        {
            if (it == null) return Pendiente;
            switch (it.Estado ?? "")
            {
                case Observada: return it.Grave ? Error : Observada;
                case Corregida: return Corregida;
                case Aprobada: return Aprobada;
                case NoAplica: return NoAplica;
                case Pendiente: return Pendiente;           // marcada a mano
                case SinEstado: return SinEstado;
                default: return ValorVacio(it.ValorTexto) ? Pendiente : PorVerificar;
            }
        }

        public static bool Cerrada(ItemRevision it) => it != null && (it.Estado == Aprobada || it.Estado == NoAplica);

        public static string Icono(string visible)
        {
            switch (visible)
            {
                case Pendiente: return "○";
                case PorVerificar: return "◔";
                case Observada: return "⚑";
                case Error: return "⚠";
                case Corregida: return "↻";
                case Aprobada: return "✔";
                case NoAplica: return "—";
                case SinEstado: return "◌";
                default: return "○";
            }
        }

        /// <summary>Color fuerte para iconos y botones (claro y oscuro).</summary>
        public static string HexFuerte(string visible)
        {
            switch (visible)
            {
                case Observada: return "#B58900";
                case Error: return "#C0392B";
                case Corregida: return "#1E6FD9";
                case Aprobada: return "#2E8B57";
                case NoAplica: return "#6B7280";
                case PorVerificar: return "#7E57C2";
                case SinEstado: return "#8A94A6";
                default: return "#E07B39";       // Pendiente
            }
        }

        // rellenos propios de 0.8.5 (BGR): Pendiente naranja claro (#F8CBAD) y Por verificar lila (#E4D7F5)
        public const int BgrPendiente = 0xADCBF8, BgrPorVerificar = 0xF5D7E4;

        /// <summary>El relleno es uno de los que pone MLINK (estados nuevos o paleta antigua): no es el color original de la celda.</summary>
        public static bool EsRellenoMlink(int bgr) => bgr == BgrPendiente || bgr == BgrPorVerificar || EstadoRevisionMetrado.DesdeBgrExcel(bgr).Length > 0;

        /// <summary>Relleno de la celda en Excel como BGR (Interior.Color). Desde 0.8.5 todos los estados tienen color.</summary>
        public static int BgrExcel(ItemRevision it)
        {
            switch (Visible(it))
            {
                case Pendiente: return BgrPendiente;                                                  // naranja claro
                case PorVerificar: return BgrPorVerificar;                                            // lila
                case Observada: return EstadoRevisionMetrado.BgrExcel(EstadoRevisionMetrado.Revisar);   // amarillo
                case Error: return EstadoRevisionMetrado.BgrExcel(EstadoRevisionMetrado.Alerta);        // rojo
                case Corregida: return EstadoRevisionMetrado.BgrExcel(EstadoRevisionMetrado.Directo);   // azul
                case Aprobada: return EstadoRevisionMetrado.BgrExcel(EstadoRevisionMetrado.Aprobada);   // verde
                case NoAplica: return EstadoRevisionMetrado.BgrExcel(EstadoRevisionMetrado.NoAplica);   // gris
                default: return -1;                                                                     // Sin estado: su relleno original
            }
        }

        /// <summary>Estado (y gravedad) que sugiere el relleno de una celda al agregarla a un grupo.</summary>
        public static (string estado, bool grave) DesdeBgr(int bgr)
        {
            var e = EstadoRevisionMetrado.DesdeBgrExcel(bgr);
            switch (e)
            {
                case EstadoRevisionMetrado.Aprobada: return (Aprobada, false);
                case EstadoRevisionMetrado.NoAplica: return (NoAplica, false);
                case EstadoRevisionMetrado.Revisar: return (Observada, false);
                case EstadoRevisionMetrado.Alerta: return (Observada, true);
                case EstadoRevisionMetrado.Directo: return (Corregida, false);
                default: return ("", false);
            }
        }
    }

    public sealed class ResumenCeldas
    {
        public int Total, Pendiente, PorVerificar, Observada, Error, Corregida, Aprobada, NoAplica, SinEstado;
        public int Cerradas => Aprobada + NoAplica;
        public int PorRevisar => Total - Cerradas;
        public double PctCerrado => Total == 0 ? 0 : (double)Cerradas / Total;
        public bool Completa => Total > 0 && Cerradas == Total;
    }

    public static class RevisionCeldas
    {
        // filtro de la lista: los mismos nombres que los botones de estado. «Sin cerrar» = todo lo que no es Aprobada ni No aplica.
        public const string VistaPorRevisar = "Sin cerrar", VistaTodas = "Todas", VistaConNotas = "Con notas", VistaSinNotas = "Sin notas", VistaError = "Error";
        public static readonly string[] Vistas =
        {
            VistaTodas, VistaPorRevisar, EstadoCelda.SinEstado, EstadoCelda.Pendiente, EstadoCelda.PorVerificar, EstadoCelda.Observada, VistaError,
            EstadoCelda.Corregida, EstadoCelda.Aprobada, EstadoCelda.NoAplica,
        };

        /// <summary>Nombre en el filtro de un estado visible (la observada grave se llama Error, como su botón).</summary>
        public static string VistaDe(string visible) => visible == EstadoCelda.Error ? VistaError : visible;

        public const string EnTodo = MotorRevision.EnTodo, EnCelda = MotorRevision.EnCelda, EnElemento = MotorRevision.EnElemento, EnNota = "Nota";
        public static readonly string[] Campos = { EnTodo, EnCelda, EnElemento, EnNota };
        public static readonly string[] FiltrosNotas = { "Con o sin notas", VistaConNotas, VistaSinNotas };

        // ------------------------------------------------------------ paso de la paleta antigua

        /// <summary>
        /// Pasa un ítem de la paleta antigua a los estados de celda. Revisar → Observada; Alerta → Observada grave;
        /// Directo y Supuesto dejan de ser estados: quedan sin marca (y sin su color). Devuelve true si cambió algo.
        /// </summary>
        public static bool Migrar(ItemRevision it)
        {
            if (it == null || it.Esquema >= 3) return false;
            if (it.Esquema == 2)
            {
                // 0.8.5: Pendiente y Por verificar también tienen color; se pintan una vez
                it.Esquema = 3;
                var vv = EstadoCelda.Visible(it);
                if (vv == EstadoCelda.Pendiente || vv == EstadoCelda.PorVerificar) it.Repintar = true;
                return true;
            }
            var antes = it.Estado ?? "";
            it.Sustento = it.Sustento ?? "";
            switch (EstadoRevisionMetrado.Normalizar(antes))
            {
                case EstadoRevisionMetrado.Revisar: it.Estado = EstadoCelda.Observada; it.Grave = false; break;
                case EstadoRevisionMetrado.Alerta: it.Estado = EstadoCelda.Observada; it.Grave = true; break;
                case EstadoRevisionMetrado.Directo:
                    it.Estado = ""; it.Repintar = true; break;
                case EstadoRevisionMetrado.Supuesto:
                    it.Estado = ""; it.Repintar = true; break;
                case EstadoRevisionMetrado.Aprobada: it.Estado = EstadoCelda.Aprobada; break;
                case EstadoRevisionMetrado.NoAplica: it.Estado = EstadoCelda.NoAplica; break;
                default: it.Estado = EstadoCelda.Normalizar(antes); break;
            }
            it.Esquema = 3;
            var vis = EstadoCelda.Visible(it);
            if (vis == EstadoCelda.Pendiente || vis == EstadoCelda.PorVerificar) it.Repintar = true;
            return true;
        }

        public static int MigrarTodo(IEnumerable<GrupoRevision> grupos)
        {
            int n = 0;
            foreach (var g in grupos ?? Enumerable.Empty<GrupoRevision>())
                foreach (var it in g.Items ?? new List<ItemRevision>())
                    if (Migrar(it)) n++;
            return n;
        }

        // ------------------------------------------------------------ una celda, un estado en todos los grupos

        /// <summary>Copia el estado (y lo que lo acompaña) de una celda a otra aparición de la misma celda.</summary>
        public static void CopiarEstado(ItemRevision de, ItemRevision a)
        {
            if (de == null || a == null || ReferenceEquals(de, a)) return;
            a.Estado = de.Estado; a.Grave = de.Grave; a.Sustento = de.Sustento; a.ValorMarcado = de.ValorMarcado;
            a.EstadoInicial = de.EstadoInicial; a.Autor = de.Autor; a.Fecha = de.Fecha; a.Esquema = de.Esquema;
            if (a.ColorPrevioExcel == null) a.ColorPrevioExcel = de.ColorPrevioExcel;
            if (!string.IsNullOrEmpty(de.ValorTexto)) a.ValorTexto = de.ValorTexto;
        }

        public static IEnumerable<ItemRevision> Apariciones(IEnumerable<GrupoRevision> grupos, string id) =>
            (grupos ?? Enumerable.Empty<GrupoRevision>()).SelectMany(g => g.Items ?? new List<ItemRevision>())
                .Where(x => string.Equals(x.Id, id, StringComparison.OrdinalIgnoreCase));

        /// <summary>Lleva el estado de este ítem a las demás apariciones de su celda. Devuelve cuántas cambió.</summary>
        public static int Sincronizar(IEnumerable<GrupoRevision> grupos, ItemRevision de)
        {
            int n = 0;
            foreach (var x in Apariciones(grupos, de.Id)) if (!ReferenceEquals(x, de)) { CopiarEstado(de, x); n++; }
            return n;
        }

        /// <summary>
        /// Deja un solo estado por celda: si la misma celda quedó con estados distintos en dos grupos (versiones anteriores),
        /// vale el que se marcó más tarde. Devuelve cuántas apariciones cambió.
        /// </summary>
        public static int Unificar(IEnumerable<GrupoRevision> grupos)
        {
            int n = 0;
            var porId = (grupos ?? Enumerable.Empty<GrupoRevision>()).SelectMany(g => g.Items ?? new List<ItemRevision>())
                .GroupBy(x => x.Id ?? "", StringComparer.OrdinalIgnoreCase).Where(g => g.Count() > 1);
            foreach (var g in porId)
            {
                var vale = g.OrderByDescending(x => x.Fecha ?? DateTime.MinValue).ThenByDescending(x => (x.Estado ?? "").Length).First();
                foreach (var x in g)
                    if (!ReferenceEquals(x, vale) && (x.Estado != vale.Estado || x.Grave != vale.Grave || x.Sustento != vale.Sustento || x.Fecha != vale.Fecha))
                    { CopiarEstado(vale, x); n++; }
            }
            return n;
        }

        /// <summary>
        /// Los grupos que reúnen a otros (Incluye) reciben las celdas que les falten de esos grupos, con su mismo estado.
        /// No quita las que ya tenían. Sigue grupos anidados y no se enreda con ciclos. Devuelve cuántas agregó.
        /// </summary>
        public static int Expandir(IList<GrupoRevision> grupos)
        {
            int n = 0;
            if (grupos == null) return 0;
            var porIdGrupo = grupos.Where(g => g != null).GroupBy(g => g.Id).ToDictionary(g => g.Key, g => g.First());
            foreach (var g in grupos)
            {
                if (g?.Incluye == null || g.Incluye.Count == 0) continue;
                var tiene = new HashSet<string>((g.Items ?? new List<ItemRevision>()).Select(x => x.Id), StringComparer.OrdinalIgnoreCase);
                foreach (var it in CeldasDe(g, porIdGrupo, new HashSet<string>()))
                {
                    if (!tiene.Add(it.Id)) continue;
                    var c = new ItemRevision
                    {
                        Id = it.Id, Etiqueta = it.Etiqueta, Partida = it.Partida, Elemento = it.Elemento, Columna = it.Columna,
                        ValorTexto = it.ValorTexto, Handles = (it.Handles ?? new List<string>()).ToList(), Comentario = "",
                    };
                    CopiarEstado(it, c);
                    g.Items.Add(c);
                    n++;
                }
            }
            return n;
        }

        static IEnumerable<ItemRevision> CeldasDe(GrupoRevision g, Dictionary<string, GrupoRevision> grupos, HashSet<string> vistos)
        {
            if (g == null || !vistos.Add(g.Id)) yield break;
            foreach (var id in g.Incluye ?? new List<string>())
            {
                if (!grupos.TryGetValue(id, out var sub)) continue;
                foreach (var it in sub.Items ?? new List<ItemRevision>()) yield return it;
                foreach (var it in CeldasDe(sub, grupos, vistos)) yield return it;
            }
        }

        // ------------------------------------------------------------ marcar y seguir los cambios de valor

        /// <summary>
        /// Pone un estado del revisor: Observada, Error (observada grave), Corregida, Aprobada, No aplica o Quitar.
        /// Guarda el valor actual para saber después si la celda cambió.
        /// </summary>
        public static void Poner(ItemRevision it, string accion, string autor, DateTime cuando)
        {
            if (it == null) return;
            if (accion == EstadoCelda.AccionQuitar) { it.Estado = ""; it.Grave = false; it.Fecha = cuando; }
            else
            {
                bool grave = accion == EstadoCelda.AccionError;
                var est = grave ? EstadoCelda.Observada : EstadoCelda.Normalizar(accion);
                if (est.Length == 0) return;
                if (it.EstadoInicial.Length == 0 && (it.Estado ?? "").Length > 0 && est != it.Estado) it.EstadoInicial = it.Estado;
                it.Estado = est; it.Grave = est == EstadoCelda.Observada && grave;
                it.Fecha = cuando;
                if (!string.IsNullOrWhiteSpace(autor)) it.Autor = autor.Trim();
            }
            it.ValorMarcado = it.ValorTexto ?? "";
            it.Esquema = 3;
        }

        /// <summary>
        /// Lleva el valor actual de la celda al ítem. Si cambió desde que se marcó: una observada pasa a Corregida y una aprobada
        /// vuelve a Por verificar (sin marca). Devuelve true si cambió el estado (hay que repintar la celda).
        /// </summary>
        public static bool ActualizarValor(ItemRevision it, string valor)
        {
            if (it == null) return false;
            valor = (valor ?? "").Trim();
            it.ValorTexto = valor;
            if (it.ValorMarcado == null) { it.ValorMarcado = valor; return false; }      // primera lectura: queda como referencia
            if (MismoValor(it.ValorMarcado, valor)) return false;
            it.ValorMarcado = valor;
            if (it.Estado == EstadoCelda.Observada) { it.Estado = EstadoCelda.Corregida; it.Grave = false; it.Autor = "MLINK"; it.Fecha = DateTime.Now; return true; }
            if (it.Estado == EstadoCelda.Aprobada) { it.Estado = ""; it.Autor = "MLINK"; it.Fecha = DateTime.Now; return true; }
            return false;
        }

        public static bool MismoValor(string a, string b)
        {
            a = (a ?? "").Trim(); b = (b ?? "").Trim();
            if (string.Equals(a, b, StringComparison.Ordinal)) return true;
            if (double.TryParse(a, NumberStyles.Float, CultureInfo.InvariantCulture, out var x) && double.TryParse(b, NumberStyles.Float, CultureInfo.InvariantCulture, out var y))
                return Math.Abs(x - y) <= 1e-9 * Math.Max(1, Math.Max(Math.Abs(x), Math.Abs(y)));
            return false;
        }

        /// <summary>Texto estable del valor de una celda (Value2): números en invariante, sin depender del formato ni del ancho de la columna.</summary>
        public static string TextoValor(object value2)
        {
            switch (value2)
            {
                case null: return "";
                case double d: return d.ToString("0.#########", CultureInfo.InvariantCulture);
                case bool b: return b ? "VERDADERO" : "FALSO";
                case int i: return ((double)i).ToString("0.#########", CultureInfo.InvariantCulture);
                case string s: return s.Trim();
                default: return Convert.ToString(value2, CultureInfo.InvariantCulture)?.Trim() ?? "";
            }
        }

        /// <summary>Valor para mostrar en la lista (números con la cultura actual).</summary>
        public static string ParaMostrar(string valor)
        {
            if (double.TryParse(valor, NumberStyles.Float, CultureInfo.InvariantCulture, out var d)) return d.ToString("0.###", CultureInfo.CurrentCulture);
            return valor ?? "";
        }

        // ------------------------------------------------------------ listas

        public static ResumenCeldas Resumir(IEnumerable<ItemRevision> items)
        {
            var r = new ResumenCeldas();
            foreach (var it in items ?? Enumerable.Empty<ItemRevision>())
            {
                r.Total++;
                switch (EstadoCelda.Visible(it))
                {
                    case EstadoCelda.Pendiente: r.Pendiente++; break;
                    case EstadoCelda.PorVerificar: r.PorVerificar++; break;
                    case EstadoCelda.Observada: r.Observada++; break;
                    case EstadoCelda.Error: r.Error++; break;
                    case EstadoCelda.Corregida: r.Corregida++; break;
                    case EstadoCelda.Aprobada: r.Aprobada++; break;
                    case EstadoCelda.NoAplica: r.NoAplica++; break;
                    case EstadoCelda.SinEstado: r.SinEstado++; break;
                }
            }
            return r;
        }

        /// <summary>
        /// Filtra por etapa, por texto en un campo y por si tiene notas. textoNotas da el texto de las notas de una celda
        /// (títulos y contenido) y tieneNotas si tiene alguna; pueden ser null si no se usan.
        /// </summary>
        public static List<ItemRevision> Filtrar(IEnumerable<ItemRevision> items, string vista, string campo, string texto, string notas,
                                                 Func<ItemRevision, string> textoNotas = null, Func<ItemRevision, bool> tieneNotas = null)
        {
            var q = Analizador.Normal(texto);
            campo = campo ?? EnTodo;
            return (items ?? Enumerable.Empty<ItemRevision>()).Where(it =>
            {
                var v = EstadoCelda.Visible(it);
                bool ok = vista == null || vista == "" || vista == VistaTodas ? true
                        : vista == VistaPorRevisar || vista == "Por revisar" ? !EstadoCelda.Cerrada(it)
                        : v == vista || VistaDe(v) == vista;
                if (!ok) return false;
                if (notas == VistaConNotas && tieneNotas != null && !tieneNotas(it)) return false;
                if (notas == VistaSinNotas && tieneNotas != null && tieneNotas(it)) return false;
                if (q.Length == 0) return true;
                if (campo == EnCelda) return MotorRevision.EsCelda(it, texto);
                if (campo == EnElemento) return Analizador.Normal(it.Elemento + " " + it.Columna).Contains(q);
                if (campo == EnNota) return Analizador.Normal(textoNotas?.Invoke(it)).Contains(q);
                var bolsa = Analizador.Normal(it.Etiqueta + " " + it.Elemento + " " + it.Columna + " " + it.Partida + " " + it.ValorTexto + " " + v + " " + it.Sustento + " " + textoNotas?.Invoke(it));
                return bolsa.Contains(q);
            }).ToList();
        }
    }
}
