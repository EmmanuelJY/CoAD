// Reporte de secciones en Excel (una fila por sección, clave corredor + progresiva) contra las marcas de revisión de los dibujos:
// ubica las columnas por su título, une cada fila con su sección y arma la lista de cambios. Sin Excel ni AutoCAD, para poder probarlo aparte.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace VinculosMetrado
{
    /// <summary>Lugar de cada columna de la hoja (1 = A). 0 = no está.</summary>
    public sealed class ColumnasSecciones
    {
        public const string TCalculado = "Estado calculado", TComentario = "Comentario de la revisión", TFecha = "Fecha de la marca", TAtendido = "Atendido";
        public static readonly string[] Nuevas = { TCalculado, TComentario, TFecha, TAtendido };

        public int Titulos, Corredor, Seccion, Estado, Longitud, Area, Calculado, Comentario, Fecha, Atendido;
        public int Ultima;   // última columna con título
        public string App = "";   // rutina de la partida que nombra el título de la longitud o, si no hay, el del área; "" = no dice

        /// <summary>Busca los títulos en las primeras filas. null = la hoja no es un reporte de secciones.</summary>
        public static ColumnasSecciones Buscar(Func<int, int, object> celda, int filas, int columnas)
        {
            for (int f = 1; f <= Math.Min(filas, 15); f++)
            {
                var c = new ColumnasSecciones { Titulos = f };
                for (int k = 1; k <= columnas; k++)
                {
                    var t = Analizador.Normal(Regex.Replace(Convert.ToString(celda(f, k), CultureInfo.InvariantCulture) ?? "", @"\s+", " "));
                    if (t.Length == 0) continue;
                    c.Ultima = k;
                    if (c.Corredor == 0 && t == "corredor") c.Corredor = k;
                    else if (c.Seccion == 0 && (t == "progresiva" || t == "seccion" || t == "alcantarilla")) c.Seccion = k;
                    else if (c.Estado == 0 && t == "estado") c.Estado = k;
                    else if (c.Longitud == 0 && t.StartsWith("longitud")) { c.Longitud = k; c.App = Rutina.EnTexto(t); }
                    else if (c.Area == 0 && t.StartsWith("area del tramo")) c.Area = k;
                    else if (c.Longitud == 0 && c.App.Length == 0 && t.StartsWith("area")) c.App = Rutina.EnTexto(t);   // 202 y 205.A se miden por área
                    else if (t == Analizador.Normal(TCalculado)) c.Calculado = k;
                    else if (t == Analizador.Normal(TComentario)) c.Comentario = k;
                    else if (t == Analizador.Normal(TFecha)) c.Fecha = k;
                    else if (t == Analizador.Normal(TAtendido)) c.Atendido = k;
                }
                if (c.Seccion > 0 && c.Estado > 0) return c;
            }
            return null;
        }
    }

    public sealed class FilaSeccion
    {
        public int Fila { get; set; }
        public string Corredor { get; set; } = "";
        public string Seccion { get; set; } = "";       // como está escrita en la hoja
        public string Estado { get; set; } = "";
        public double? Longitud { get; set; }
        public double? Area { get; set; }
        public string Calculado { get; set; } = "";
        public string Comentario { get; set; } = "";
        public bool Marcada { get; set; }               // tiene fecha de marca: su estado viene del usuario
        public string Atendido { get; set; } = "";

        public static FilaSeccion De(ColumnasSecciones c, int fila, Func<int, object> celda)
        {
            string T(int col) => col == 0 ? "" : MarcaSeccion.Limpio(Convert.ToString(celda(col), CultureInfo.InvariantCulture));
            double? N(int col) => col > 0 && celda(col) is double d ? d : (double?)null;
            var s = c.Seccion == 0 ? "" : ReporteSecciones.Texto(celda(c.Seccion));
            if (s.Length == 0) return null;
            return new FilaSeccion
            {
                Fila = fila, Corredor = T(c.Corredor), Seccion = s, Estado = EstadoSeccion.Normalizar(T(c.Estado)), Longitud = N(c.Longitud), Area = N(c.Area),
                Calculado = EstadoSeccion.Normalizar(T(c.Calculado)), Comentario = T(c.Comentario), Marcada = T(c.Fecha).Length > 0, Atendido = T(c.Atendido),
            };
        }

        /// <summary>Celda vacía. Un 0 escrito sí es una medida: en la 201.B, toda la sección puede ser vía existente.</summary>
        public bool SinMedida => Longitud == null;
        public bool PorAtender => Atendido.StartsWith(ReporteSecciones.PorAtender, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>Sección leída del dibujo por la API del conector (/api/secciones).</summary>
    public sealed class SeccionDibujo
    {
        public string App { get; set; } = "";
        public string Seccion { get; set; } = "";
        public string Estado { get; set; } = "";
        public string Calculado { get; set; } = "";
        public string Usuario { get; set; } = "";
        public string Comentario { get; set; } = "";
        public bool Pendiente { get; set; }
        public string Fecha { get; set; } = "";         // "" = sin marca
        public string Respuesta { get; set; } = "";
        public double? Longitud { get; set; }
        public string Aviso { get; set; } = "";
    }

    public sealed class LecturaDibujo
    {
        public string Dibujo = "";
        public string Corredor = "";
        public List<SeccionDibujo> Secciones = new List<SeccionDibujo>();
    }

    /// <summary>Una diferencia entre el dibujo y el reporte.</summary>
    public sealed class CambioSeccion
    {
        public const string Pasar = "Pasar", Atender = "Leer comentario", Medir = "Volver a medir", Quitada = "Marca quitada";

        public string Dibujo { get; set; } = "";
        public string Corredor { get; set; } = "";
        public string Seccion { get; set; } = "";
        public string App { get; set; } = "";
        public int Fila { get; set; }
        public string Tipo { get; set; } = Pasar;
        public string Antes { get; set; } = "";
        public string Despues { get; set; } = "";
        public string Calculado { get; set; } = "";
        public string Comentario { get; set; } = "";
        public string Fecha { get; set; } = "";
        public bool Pendiente { get; set; }
        public double? Area { get; set; }
        public double? LongitudReporte { get; set; }
        public double? LongitudDibujo { get; set; }
        public string Motivo { get; set; } = "";
        public string Respuesta { get; set; } = "";     // qué se hizo; va al Excel y a la marca

        /// <summary>Se puede pasar sin que nadie lo revise: solo cambia el estado, y la medida del reporte sigue valiendo.</summary>
        public bool Directo => Tipo == Pasar || Tipo == Quitada;
    }

    public sealed class AvanceCorredor
    {
        public string Corredor { get; set; } = "";
        public string Dibujo { get; set; } = "";        // el dibujo abierto que le corresponde; "" = ninguno
        public int Total { get; set; }
        public int Conforme { get; set; }
        public int Revisar { get; set; }
        public int Error { get; set; }
        public int NoAplica { get; set; }
        /// <summary>Secciones que los controles dejaron en REVISAR o ERROR.</summary>
        public int PorRevisar { get; set; }
        /// <summary>De ellas, las que el usuario ya decidió.</summary>
        public int Revisadas { get; set; }
        public int PorAtender { get; set; }
        public double Area { get; set; }
        public double Porcentaje => PorRevisar == 0 ? 100 : Math.Round(100.0 * Revisadas / PorRevisar, 1);
    }

    public sealed class PlanSecciones
    {
        public List<CambioSeccion> Cambios = new List<CambioSeccion>();
        /// <summary>Marcas del dibujo que no tienen una fila única en el reporte.</summary>
        public List<string> SinFila = new List<string>();
        /// <summary>Secciones sin marca cuyo trazo ya no mide lo que dice el reporte.</summary>
        public List<string> TrazoDistinto = new List<string>();
        /// <summary>Recuadros cambiados a mano, sin marca (capa y rótulo no coinciden…).</summary>
        public List<string> Avisos = new List<string>();
    }

    public static class ReporteSecciones
    {
        /// <summary>Diferencia de longitud desde la que el trazo cuenta como editado (m).</summary>
        public const double Tolerancia = 0.02;

        public const string PorAtender = "Por atender";

        static readonly Regex Prog = new Regex(@"^(\d+)\+(\d+(?:\.\d+)?)$", RegexOptions.Compiled);

        /// <summary>Texto de la sección; una progresiva escrita como número (181400) pasa a 181+400.00.</summary>
        public static string Texto(object v)
        {
            if (v is double d) return d < 0 || d > 1e8 ? "" : ((long)Math.Floor(Math.Round(d, 2) / 1000)).ToString(CultureInfo.InvariantCulture) + "+" + (Math.Round(d, 2) % 1000).ToString("000.00", CultureInfo.InvariantCulture);
            return MarcaSeccion.Limpio(Convert.ToString(v, CultureInfo.InvariantCulture));
        }

        /// <summary>Clave de la sección: 181+400, 181 + 400.00 y 181+400.0 son la misma.</summary>
        public static string Clave(string seccion)
        {
            var s = Regex.Replace(seccion ?? "", @"\s+", "").ToUpperInvariant();
            var m = Prog.Match(s);
            return m.Success && decimal.TryParse(m.Groups[2].Value, NumberStyles.Number, CultureInfo.InvariantCulture, out var r) && long.TryParse(m.Groups[1].Value, out var km)
                ? (km * 1000 + r).ToString("0.00", CultureInfo.InvariantCulture) : s;
        }

        static string Clave(string corredor, string seccion) => (corredor ?? "").Trim().ToUpperInvariant() + "|" + Clave(seccion);

        /// <summary>¿El nombre del archivo es del corredor? 0 = no; más alto, mejor. CORR-1 no es CORR-15 ni CORR-1-2.</summary>
        public static int Coincide(string corredor, string archivo)
        {
            corredor = (corredor ?? "").Trim();
            if (corredor.Length == 0) return 0;
            var n = Path.GetFileNameWithoutExtension((archivo ?? "").Replace('\\', '/'));
            if (string.Equals(n, corredor + "_MTR", StringComparison.OrdinalIgnoreCase)) return 4;
            if (string.Equals(n, corredor, StringComparison.OrdinalIgnoreCase)) return 3;
            var m = Regex.Match(n, @"(?<![A-Za-z0-9])" + Regex.Escape(corredor) + @"(?![A-Za-z0-9]|-\d)", RegexOptions.IgnoreCase);
            return !m.Success ? 0 : n.EndsWith("_MTR", StringComparison.OrdinalIgnoreCase) ? 2 : 1;
        }

        /// <summary>
        /// Dibujo de cada corredor: el que eligió el usuario (elegidos) y, si no está en la lista, el que mejor coincide por nombre.
        /// Si dos coinciden igual, ninguno: lo decide el usuario. Con un solo corredor sin nombre y un solo dibujo, es ese.
        /// </summary>
        public static Dictionary<string, string> Unir(IEnumerable<string> corredores, ICollection<string> dibujos, IDictionary<string, string> elegidos)
        {
            var res = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            var l = corredores.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            foreach (var c in l)
            {
                string e = null;
                if (elegidos != null && elegidos.TryGetValue(c, out var ruta)) e = dibujos.FirstOrDefault(d => string.Equals(d, ruta, StringComparison.OrdinalIgnoreCase));
                if (e == null)
                {
                    var mejores = dibujos.Select(d => (d, n: Coincide(c, d))).Where(x => x.n > 0).GroupBy(x => x.n).OrderByDescending(g => g.Key).FirstOrDefault()?.ToList();
                    if (mejores?.Count == 1) e = mejores[0].d;
                    else if (mejores == null && c.Length == 0 && l.Count == 1 && dibujos.Count == 1) e = dibujos.First();
                }
                if (e != null) res[c] = e;
            }
            return res;
        }

        /// <summary>app: rutina de la partida del reporte. Un dibujo puede tener la misma progresiva en varias partidas; solo se compara esa.</summary>
        public static PlanSecciones Comparar(IEnumerable<FilaSeccion> filas, IEnumerable<LecturaDibujo> dibujos, string app = "")
        {
            var plan = new PlanSecciones();
            var porClave = filas.ToLookup(f => Clave(f.Corredor, f.Seccion));
            foreach (var dib in dibujos)
            {
                if (string.IsNullOrEmpty(app) && dib.Secciones.Select(s => s.App).Distinct().Count() > 1)
                    throw new InvalidOperationException(Path.GetFileName(dib.Dibujo) + " tiene secciones de varias partidas. Escribe la partida en el título de la columna de longitud (por ejemplo, Longitud 210.A).");
                foreach (var s in dib.Secciones.Where(s => string.IsNullOrEmpty(app) || s.App == app))
                {
                    var l = porClave[Clave(dib.Corredor, s.Seccion)].ToList();
                    bool marca = s.Fecha.Length > 0;
                    var nombre = (dib.Corredor + " " + s.Seccion).Trim();
                    if (l.Count != 1)
                    {
                        if (marca) plan.SinFila.Add(nombre + (l.Count == 0 ? ": no está en el reporte" : ": " + l.Count + " filas en el reporte"));
                        continue;
                    }
                    var f = l[0];
                    bool trazo = s.Longitud != null && Math.Abs(s.Longitud.Value - (f.Longitud ?? 0)) > Tolerancia;
                    var c = new CambioSeccion
                    {
                        Dibujo = dib.Dibujo, Corredor = dib.Corredor, Seccion = s.Seccion, App = s.App, Fila = f.Fila, Antes = f.Estado, Calculado = s.Calculado, Comentario = s.Comentario,
                        Fecha = s.Fecha, Pendiente = s.Pendiente, Area = f.Area, LongitudReporte = f.Longitud, LongitudDibujo = s.Longitud, Respuesta = s.Pendiente ? "" : s.Respuesta,
                    };
                    if (!marca)
                    {
                        if (f.Marcada)
                        {
                            c.Tipo = CambioSeccion.Quitada; c.Despues = s.Estado.Length > 0 ? s.Estado : f.Calculado; c.Motivo = "Quitaste la marca en el dibujo: vuelve al estado calculado";
                            Medida(c, f, trazo);
                            plan.Cambios.Add(c);
                        }
                        else if (s.Aviso.Length > 0) plan.Avisos.Add(nombre + ": " + s.Aviso);
                        else if (trazo) plan.TrazoDistinto.Add(nombre + ": " + Num(s.Longitud) + " m en el dibujo, " + Num(f.Longitud) + " m en el reporte");
                        continue;
                    }
                    c.Despues = s.Usuario.Length > 0 ? s.Usuario : f.Estado;
                    // una marca ya atendida vuelve a salir si el Excel no la tiene: pudo cerrarse sin guardar
                    if (!s.Pendiente && c.Despues == f.Estado && s.Comentario == f.Comentario) continue;
                    if (s.Comentario.Length > 0 && s.Pendiente) { c.Tipo = CambioSeccion.Atender; c.Motivo = "Tiene un comentario: puede pedir algo más que el estado"; }
                    else if (!s.Pendiente) c.Motivo = "Ya atendida en el dibujo, pero el reporte no la tiene";
                    Medida(c, f, trazo);
                    plan.Cambios.Add(c);
                }
            }
            plan.Cambios = plan.Cambios.OrderBy(c => c.Fila).ToList();
            return plan;
        }

        /// <summary>Casos en que cambiar solo el estado dejaría mal el metrado.</summary>
        static void Medida(CambioSeccion c, FilaSeccion f, bool trazo)
        {
            string m = trazo ? "El trazo mide " + Num(c.LongitudDibujo) + " m y el reporte dice " + Num(f.Longitud) + " m"
                     : c.Despues == EstadoSeccion.Conforme && f.SinMedida && Rutina.De(c.App).MideLongitud ? "CONFORME sin longitud en el reporte"
                     : c.Despues == EstadoSeccion.NoAplica && (f.Longitud ?? 0) > 1e-6 ? "NO APLICA con longitud en el reporte: hay que quitarla y rehacer el promedio del tramo siguiente"
                     : null;
            if (m == null) return;
            c.Motivo = c.Tipo == CambioSeccion.Atender ? m + ". " + c.Motivo : m;
            c.Tipo = CambioSeccion.Medir;
        }

        static string Num(double? v) => (v ?? 0).ToString("0.00", CultureInfo.InvariantCulture);

        /// <summary>Área del reporte por estado, y cómo queda al pasar los cambios.</summary>
        public static SortedDictionary<string, double[]> Areas(IEnumerable<FilaSeccion> filas, IEnumerable<CambioSeccion> cambios)
        {
            var nuevo = cambios.GroupBy(c => c.Fila).ToDictionary(g => g.Key, g => g.Last().Despues);
            var res = new SortedDictionary<string, double[]>();
            foreach (var e in EstadoSeccion.Todos) res[e] = new double[2];
            foreach (var f in filas)
            {
                if (res.TryGetValue(f.Estado, out var a)) a[0] += f.Area ?? 0;
                if (res.TryGetValue(nuevo.TryGetValue(f.Fila, out var d) ? d : f.Estado, out var b)) b[1] += f.Area ?? 0;
            }
            foreach (var v in res.Values) { v[0] = Math.Round(v[0], 2); v[1] = Math.Round(v[1], 2); }
            return res;
        }

        public static List<AvanceCorredor> Avance(IEnumerable<FilaSeccion> filas, IDictionary<string, string> dibujos)
        {
            return filas.GroupBy(f => f.Corredor, StringComparer.OrdinalIgnoreCase).Select(g =>
            {
                bool Control(FilaSeccion f) { var e = f.Calculado.Length > 0 ? f.Calculado : f.Estado; return e == EstadoSeccion.Revisar || e == EstadoSeccion.Error; }
                return new AvanceCorredor
                {
                    Corredor = g.Key, Dibujo = dibujos != null && dibujos.TryGetValue(g.Key, out var d) ? d : "", Total = g.Count(),
                    Conforme = g.Count(f => f.Estado == EstadoSeccion.Conforme), Revisar = g.Count(f => f.Estado == EstadoSeccion.Revisar),
                    Error = g.Count(f => f.Estado == EstadoSeccion.Error), NoAplica = g.Count(f => f.Estado == EstadoSeccion.NoAplica),
                    PorRevisar = g.Count(Control), Revisadas = g.Count(f => Control(f) && f.Marcada && !f.PorAtender), PorAtender = g.Count(f => f.PorAtender),
                    Area = Math.Round(g.Sum(f => f.Area ?? 0), 2),
                };
            }).OrderBy(a => a.Corredor, Comparer<string>.Create(Revisiones.Comparar)).ToList();
        }

        /// <summary>Fila de una sección. corredor null = cualquiera, si solo hay una con esa progresiva.</summary>
        public static FilaSeccion Buscar(IEnumerable<FilaSeccion> filas, string corredor, string seccion)
        {
            var k = Clave(seccion);
            var l = filas.Where(f => (corredor == null || string.Equals(f.Corredor, corredor, StringComparison.OrdinalIgnoreCase)) && Clave(f.Seccion) == k).ToList();
            return l.Count == 1 ? l[0] : null;
        }
    }
}
