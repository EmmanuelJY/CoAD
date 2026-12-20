// Lectura de la estructura del metrado: partidas (título → TOTAL), encabezados y unidades de columna, y celdas de dato.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace VinculosMetrado
{
    /// <summary>Qué se mide de los objetos vinculados.</summary>
    public enum Medida { Auto = 0, Longitud = 1, Area = 2, Volumen = 3, Conteo = 4, Valor = 5, Propiedad = 6 }

    /// <summary>Cómo se combinan las medidas de varios objetos de una celda.</summary>
    public enum Agregacion { Suma = 0, Promedio = 1, Conteo = 2, Maximo = 3 }

    public static class Nombres
    {
        public static string De(Medida m) => m switch
        {
            Medida.Longitud => "Longitud", Medida.Area => "Área", Medida.Volumen => "Volumen",
            Medida.Conteo => "Conteo", Medida.Valor => "Valor (cota o texto)", Medida.Propiedad => "Atributo o propiedad", _ => "Automática",
        };
        public static string De(Agregacion a) => a switch
        {
            Agregacion.Promedio => "Promedio", Agregacion.Conteo => "Conteo", Agregacion.Maximo => "Máximo", _ => "Suma",
        };
    }

    /// <summary>Partida del metrado: desde su fila de código hasta su fila TOTAL.</summary>
    public sealed class PartidaXl
    {
        public string Codigo = "";           // "501.E" o "205.B / 502.A" si comparten bloque
        public string Nombre = "";
        public string Unidad = "";
        public int FilaIni, FilaFin;
        public readonly List<DatoXl> Datos = new List<DatoXl>();
        public string Titulo => (Codigo + " " + Nombre).Trim() + (Unidad.Length > 0 ? " (" + Unidad + ")" : "");
        public IEnumerable<string> Codigos => Codigo.Split('/').Select(s => s.Trim()).Where(s => s.Length > 0);
    }

    /// <summary>Un dato del Excel que puede salir de objetos del dibujo: un número escrito o un número dentro de una fórmula.</summary>
    public sealed class DatoXl
    {
        public string Hoja = "";
        public int Fila, Col;
        public int Sub;                       // 0 = toda la celda; 1..n = n-ésimo número de una fórmula como =AVERAGE(7.36,6.94)
        public double Valor;
        public string Formula;               // fórmula de la celda (si el dato está dentro de una)
        public PartidaXl Partida;
        public string Grupo = "";            // encabezado de grupo de filas (ESTRIBO IZQUIERDO...)
        public string Elemento = "";         // texto de la fila (o el heredado de la fila de arriba)
        public string Encabezado = "";       // título de la columna (LONGITUD, AREA...)
        public string Unidad = "";           // unidad de la columna (m, m2, m3, u...)
        public string Huella = "";           // identifica el dato aunque se inserten filas en el Excel

        public string Ref => RefXl.Ref(Fila, Col);
        public string Etiqueta => Ref + (Sub > 0 ? "." + Sub : "");
        public string Clave => Hoja + "!" + Etiqueta;
        public Medida MedidaSugerida => Analizador.MedidaDeUnidad(Unidad, Encabezado);
        public string Descripcion => (Grupo.Length > 0 && !Grupo.Equals(Elemento, StringComparison.OrdinalIgnoreCase) ? Grupo + " / " : "") + Elemento;
    }

    public static class Analizador
    {
        static readonly Regex ReCodigo = new Regex(@"^\s*\d{3,4}(\.[0-9A-Za-z]+)+\s*$", RegexOptions.Compiled);
        static readonly Regex ReUnidad = new Regex(@"^\s*\((.{1,12})\)\s*$", RegexOptions.Compiled);
        static readonly Regex ReRefHoja = new Regex(@"(?:'((?:[^']|'')+)'|([A-Za-z0-9_.]+))!\$?([A-Z]{1,3})\$?(\d+)", RegexOptions.Compiled);

        public static bool EsCodigo(string s) => !string.IsNullOrWhiteSpace(s) && ReCodigo.IsMatch(s);

        public static Medida MedidaDeUnidad(string unidad, string encabezado = "")
        {
            var u = Normal(unidad).Replace(" ", "").Replace("²", "2").Replace("³", "3");
            var e = Normal(encabezado);
            if (u == "m" || u == "ml" || u == "km") return Medida.Longitud;
            if (u == "m2") return Medida.Area;
            if (u == "m3") return Medida.Volumen;
            if (u == "u" || u == "und" || u == "unid" || u == "un" || u == "pza" || u == "glb" || u == "nro" || u == "n°") return Medida.Conteo;
            if (u.Length == 0 && (e.Contains("veces") || e.Contains("cant") || e.Contains("n°") || e.StartsWith("nro") || e.StartsWith("num"))) return Medida.Conteo;
            if (u.Length == 0 && (e.Contains("long") || e.Contains("ancho") || e.Contains("alto") || e.Contains("altura") || e.Contains("espesor") || e.Contains("largo"))) return Medida.Longitud;
            if (u.Length == 0 && e.Contains("area")) return Medida.Area;
            if (u.Length == 0 && e.Contains("vol")) return Medida.Volumen;
            return Medida.Valor;
        }

        /// <summary>Minúsculas y sin tildes, para comparar textos.</summary>
        public static string Normal(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            var f = s.Trim().ToLowerInvariant().Normalize(NormalizationForm.FormD);
            var sb = new StringBuilder(f.Length);
            foreach (var ch in f) if (CharUnicodeInfo.GetUnicodeCategory(ch) != UnicodeCategory.NonSpacingMark) sb.Append(ch);
            return sb.ToString().Normalize(NormalizationForm.FormC);
        }

        /// <summary>Hoja por defecto: la primera que empieza con "M." (M. PTE xx) o contiene "METRADO".</summary>
        public static string HojaPorDefecto(IList<string> hojas)
        {
            return hojas.FirstOrDefault(h => Regex.IsMatch(h, @"^\s*M\s*\.", RegexOptions.IgnoreCase))
                ?? hojas.FirstOrDefault(h => h.IndexOf("METRADO", StringComparison.OrdinalIgnoreCase) >= 0)
                ?? hojas.FirstOrDefault();
        }

        // ======================================================= partidas

        public static List<PartidaXl> Analizar(HojaXl h, LibroXl libro = null)
        {
            var res = new List<PartidaXl>();
            if (h == null) return res;
            int r = 1;
            while (r <= h.MaxFila)
            {
                if (!EsCodigo(h.Texto(r, 1))) { r++; continue; }
                // filas de código consecutivas forman un bloque (dos partidas que comparten el mismo cálculo)
                int ini = r;
                var codigos = new List<(string cod, string nom, string und)>();
                while (r <= h.MaxFila && EsCodigo(h.Texto(r, 1)))
                {
                    codigos.Add((h.Texto(r, 1), h.Texto(r, 2), UnidadDeResumen(h.Get(r, 1), libro)));
                    r++;
                }
                // sin unidad = subcapítulo (por ejemplo 1003.02 LOSA Y VIGAS), salvo que ninguna tenga unidad
                var validos = codigos.Where(c => c.und.Length > 0).ToList();
                if (validos.Count == 0) validos = codigos.Skip(codigos.Count - 1).ToList();
                int fin = BuscarTotal(h, r, out int siguiente);
                var p = new PartidaXl
                {
                    Codigo = string.Join(" / ", validos.Select(c => c.cod)),
                    Nombre = string.Join(" / ", validos.Select(c => c.nom).Distinct()),
                    Unidad = validos.Select(c => c.und).FirstOrDefault(u => u.Length > 0) ?? "",
                    FilaIni = ini,
                    FilaFin = fin,
                };
                LeerDatos(h, p, r);
                if (p.Unidad.Length == 0) p.Unidad = UnidadPartidaPorColumna(h, p, r);
                res.Add(p);
                r = siguiente;
            }
            return res;
        }

        /// <summary>Fila TOTAL del bloque. Si aparece otro código antes, el bloque termina en la fila anterior.</summary>
        static int BuscarTotal(HojaXl h, int desde, out int siguiente)
        {
            for (int f = desde; f <= h.MaxFila; f++)
            {
                var a = h.Texto(f, 1);
                if (EsCodigo(a)) { siguiente = f; return f - 1; }
                if (a.Equals("TOTAL", StringComparison.OrdinalIgnoreCase) || a.StartsWith("TOTAL ", StringComparison.OrdinalIgnoreCase)) { siguiente = f + 1; return f; }
            }
            siguiente = h.MaxFila + 1;
            return h.MaxFila;
        }

        /// <summary>La celda de código suele ser ='RES. PTE xx'!B15: la unidad está en la misma fila del resumen, columna UND.</summary>
        static string UnidadDeResumen(CeldaXl c, LibroXl libro)
        {
            if (c?.Formula == null || libro == null) return "";
            var m = ReRefHoja.Match(c.Formula);
            if (!m.Success) return "";
            var nombre = m.Groups[1].Success ? m.Groups[1].Value.Replace("''", "'") : m.Groups[2].Value;
            HojaXl res;
            try { res = libro.Hoja(nombre); } catch { return ""; }
            if (res == null) return "";
            int fila = int.Parse(m.Groups[4].Value, CultureInfo.InvariantCulture);
            int colUnd = 0;
            for (int f = 1; f <= Math.Min(fila, 30) && colUnd == 0; f++)
                for (int k = 1; k <= Math.Min(res.MaxCol, 12); k++)
                {
                    var t = Normal(res.Texto(f, k));
                    if (t == "und" || t == "unidad" || t == "und." || t == "unid") { colUnd = k; break; }
                }
            if (colUnd == 0) colUnd = 4;
            return res.Texto(fila, colUnd);
        }

        static string UnidadPartidaPorColumna(HojaXl h, PartidaXl p, int desde)
        {
            // columna cuyo encabezado es "PARTIDA": su fila de unidades
            for (int f = desde; f < Math.Min(desde + 6, p.FilaFin); f++)
                for (int k = 2; k <= h.MaxCol; k++)
                    if (Normal(h.Texto(f, k)) == "partida")
                        for (int g = f; g < Math.Min(f + 4, p.FilaFin); g++)
                        {
                            var m = ReUnidad.Match(h.Texto(g, k));
                            if (m.Success) return m.Groups[1].Value.Trim();
                        }
            return "";
        }

        static void LeerDatos(HojaXl h, PartidaXl p, int desde)
        {
            int filaEnc = 0, filaUnd = 0;
            for (int f = desde; f < Math.Min(desde + 8, p.FilaFin); f++)
            {
                var a = Normal(h.Texto(f, 1));
                if (filaEnc == 0 && (a == "elemento" || a.StartsWith("descripcion") || a == "item" || a == "elementos")) filaEnc = f;
                if (filaEnc > 0 && filaUnd == 0)
                    for (int k = 2; k <= h.MaxCol; k++)
                        if (ReUnidad.IsMatch(h.Texto(f, k))) { filaUnd = f; break; }
                if (filaUnd > 0) break;
            }
            if (filaEnc == 0 && filaUnd == 0) return;           // bloque sin tabla reconocible
            if (filaEnc == 0) filaEnc = filaUnd;
            if (filaUnd == 0) filaUnd = filaEnc;

            // encabezado y unidad de cada columna
            var cols = new Dictionary<int, (string enc, string und)>();
            for (int k = 2; k <= h.MaxCol; k++)
            {
                var partes = new List<string>();
                for (int f = filaEnc; f <= filaUnd; f++)
                {
                    var c = h.Get(f, k);
                    var t = c?.Texto?.Trim() ?? "";
                    if (t.Length == 0 || ReUnidad.IsMatch(t) || c.Numero != null) continue;
                    if (EsCodigo(t)) t = "PARTIDA";
                    if (!partes.Contains(t, StringComparer.OrdinalIgnoreCase)) partes.Add(t);
                }
                var mu = ReUnidad.Match(h.Texto(filaUnd, k));
                var und = mu.Success ? mu.Groups[1].Value.Trim() : "";
                if (partes.Count > 0 || und.Length > 0) cols[k] = (string.Join(" ", partes), und);
            }

            string grupo = "", elemento = "";
            var ocurrencias = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            for (int f = filaUnd + 1; f < p.FilaFin; f++)
            {
                var texto = TextoDeFila(h, f, cols);
                var datos = new List<DatoXl>();
                foreach (var kv in cols)
                {
                    var c = h.Get(f, kv.Key);
                    if (c == null) continue;
                    foreach (var (sub, valor) in DatosDeCelda(c))
                        datos.Add(new DatoXl
                        {
                            Hoja = h.Nombre ?? "", Fila = f, Col = kv.Key, Sub = sub, Valor = valor,
                            Formula = c.Formula, Partida = p, Encabezado = kv.Value.enc, Unidad = kv.Value.und,
                        });
                }
                if (datos.Count == 0)
                {
                    if (texto.Length > 0) { grupo = texto; elemento = ""; }
                    continue;
                }
                if (texto.Length > 0) elemento = texto;
                foreach (var d in datos)
                {
                    d.Grupo = grupo;
                    d.Elemento = elemento.Length > 0 ? elemento : grupo;
                    var baseH = Normal(p.Codigo) + "|" + Normal(d.Grupo) + "|" + Normal(d.Elemento) + "|" + Normal(d.Encabezado);
                    var kOc = baseH + "|" + d.Sub;
                    ocurrencias.TryGetValue(kOc, out int n);
                    ocurrencias[kOc] = n + 1;
                    d.Huella = baseH + "|" + (n + 1) + "|" + d.Sub;
                    p.Datos.Add(d);
                }
            }
        }

        /// <summary>Texto descriptivo de la fila: columnas a la izquierda de la primera columna de datos.</summary>
        static string TextoDeFila(HojaXl h, int f, Dictionary<int, (string enc, string und)> cols)
        {
            int primera = cols.Count == 0 ? 6 : cols.Keys.Min();
            var partes = new List<string>();
            for (int k = 1; k < primera; k++)
            {
                var c = h.Get(f, k);
                if (c == null || c.Numero != null) continue;
                var t = c.Texto?.Trim() ?? "";
                if (t.Length > 0) partes.Add(t);
            }
            return string.Join(" ", partes);
        }

        /// <summary>Datos de una celda: un número escrito, o cada número de una fórmula sin referencias.</summary>
        public static IEnumerable<(int sub, double valor)> DatosDeCelda(CeldaXl c)
        {
            if (c == null) yield break;
            if (!c.EsFormula)
            {
                if (c.Numero != null) yield return (0, c.Numero.Value);
                else if (c.Texto != null && double.TryParse(c.Texto.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out double t)) yield return (0, t);
                yield break;
            }
            if (c.Compartida || string.IsNullOrEmpty(c.Formula)) yield break;
            var lits = Literales(c.Formula);
            if (lits == null || lits.Count == 0) yield break;     // tiene referencias: es un cálculo
            if (lits.Count == 1) { yield return (0, c.Numero ?? lits[0]); yield break; }
            for (int i = 0; i < lits.Count; i++) yield return (i + 1, lits[i]);
        }

        static readonly HashSet<string> FuncDigitos = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            { "ROUND", "ROUNDUP", "ROUNDDOWN", "TRUNC", "REDONDEAR", "REDONDEAR.MAS", "REDONDEAR.MENOS", "TRUNCAR", "FIXED" };

        /// <summary>
        /// Números escritos dentro de una fórmula. Devuelve null si la fórmula tiene referencias a celdas,
        /// rangos, nombres u otras hojas (entonces es un cálculo, no un dato). Se omite el número de
        /// decimales de ROUND y similares.
        /// </summary>
        public static List<double> Literales(string formula) => Literales(formula, false);

        /// <summary>
        /// Con conReferencias=true las referencias (C405, $A$1, A1:B2, Hoja!B2, 'Hoja x'!B2, nombres) se saltan en vez de
        /// devolver null: quedan solo los números escritos (=18.89-0.05*2+2*C405 → 18.89, 0.05, 2, 2). Se usa cuando el usuario
        /// elige una sub-celda de una fórmula con referencias; el análisis automático sigue tratando esas fórmulas como cálculo.
        /// </summary>
        public static List<double> Literales(string formula, bool conReferencias) => Literales(formula, conReferencias, null);

        /// <summary>Igual que Literales, y en pos deja dónde está cada número en la fórmula (inicio y largo).</summary>
        public static List<double> Literales(string formula, bool conReferencias, List<(int ini, int largo)> pos)
        {
            if (formula == null) return null;
            if (conReferencias) formula = QuitarReferencias(formula);   // mismo largo: las posiciones siguen valiendo
            var s = formula.TrimStart('=', '+', ' ');
            int desplazado = formula.Length - s.Length;
            var res = new List<double>();
            var pila = new Stack<(string func, int arg)>();
            int i = 0;
            char previo = '(';                       // último carácter significativo
            while (i < s.Length)
            {
                char ch = s[i];
                if (char.IsWhiteSpace(ch)) { i++; continue; }
                if (ch == '"')
                {
                    int j = s.IndexOf('"', i + 1);
                    i = j < 0 ? s.Length : j + 1; previo = 'a'; continue;
                }
                if (ch == '!' || ch == '\'' || ch == '[' || ch == ':' || ch == '$') return null;
                if (char.IsLetter(ch) || ch == '_')
                {
                    int j = i;
                    while (j < s.Length && (char.IsLetterOrDigit(s[j]) || s[j] == '_' || s[j] == '.')) j++;
                    var id = s.Substring(i, j - i);
                    int k = j;
                    while (k < s.Length && char.IsWhiteSpace(s[k])) k++;
                    if (k < s.Length && s[k] == '(')
                    {
                        pila.Push((id.ToUpperInvariant(), 0));
                        i = k + 1; previo = '('; continue;
                    }
                    var u = id.ToUpperInvariant();
                    if (u == "TRUE" || u == "FALSE" || u == "VERDADERO" || u == "FALSO" || (conReferencias && u.Trim('_').Length == 0)) { i = j; previo = 'a'; continue; }
                    return null;                     // referencia a celda o nombre definido
                }
                if (char.IsDigit(ch) || (ch == '.' && i + 1 < s.Length && char.IsDigit(s[i + 1])))
                {
                    int j = i;
                    while (j < s.Length && (char.IsDigit(s[j]) || s[j] == '.')) j++;
                    if (j < s.Length && (s[j] == 'E' || s[j] == 'e') && j + 1 < s.Length && (char.IsDigit(s[j + 1]) || s[j + 1] == '+' || s[j + 1] == '-'))
                    {
                        j += 2;
                        while (j < s.Length && char.IsDigit(s[j])) j++;
                    }
                    if (j < s.Length && (char.IsLetter(s[j]) || s[j] == ':')) return null;   // 1:1 o similar
                    if (!double.TryParse(s.Substring(i, j - i), NumberStyles.Float, CultureInfo.InvariantCulture, out double v)) return null;
                    bool negativo = i > 0 && NegativoUnario(s, i);
                    if (negativo) v = -v;
                    bool esDigitos = pila.Count > 0 && FuncDigitos.Contains(pila.Peek().func) && pila.Peek().arg >= 1;
                    if (!esDigitos) { res.Add(v); pos?.Add((i + desplazado, j - i)); }
                    i = j; previo = '0'; continue;
                }
                if (ch == '(') { pila.Push(("", 0)); i++; previo = '('; continue; }
                if (ch == ')') { if (pila.Count > 0) pila.Pop(); i++; previo = ')'; continue; }
                if (ch == ',' || ch == ';')
                {
                    if (pila.Count > 0) { var t = pila.Pop(); pila.Push((t.func, t.arg + 1)); }
                    i++; previo = ','; continue;
                }
                i++; previo = ch;
            }
            return res;
        }

        /// <summary>
        /// Cambia cada referencia de la fórmula por guiones bajos del mismo largo, sin tocar números escritos ni funciones:
        /// 'Hoja x'!B2, Hoja!B2, $A$1, A1:B10, 1:1, A:A, [Tabla] y nombres definidos. Lo que queda solo tiene literales.
        /// </summary>
        static string QuitarReferencias(string f)
        {
            var sb = new StringBuilder(f.Length);
            int i = 0;
            while (i < f.Length)
            {
                char ch = f[i];
                if (ch == '"')
                {   // texto entre comillas: se copia tal cual
                    int j = f.IndexOf('"', i + 1);
                    j = j < 0 ? f.Length : j + 1;
                    sb.Append(f, i, j - i); i = j; continue;
                }
                if (ch == '\'' || ch == '[' || ch == '$' || char.IsLetter(ch) || ch == '_' || char.IsDigit(ch) || ch == '.')
                {
                    // un "token" de referencia: letras, dígitos, $, !, :, ., hojas entre comillas y [..]
                    int j = i;
                    bool letras = false, hoja = false, dosPuntos = false, dolar = false;
                    while (j < f.Length)
                    {
                        char c = f[j];
                        if (c == '\'') { int q = f.IndexOf('\'', j + 1); while (q >= 0 && q + 1 < f.Length && f[q + 1] == '\'') q = f.IndexOf('\'', q + 2); j = q < 0 ? f.Length : q + 1; hoja = true; continue; }
                        if (c == '[') { int q = f.IndexOf(']', j + 1); j = q < 0 ? f.Length : q + 1; letras = true; continue; }
                        if (char.IsLetter(c) || c == '_') { letras = true; j++; continue; }
                        if (char.IsDigit(c) || c == '.') { j++; continue; }
                        if (c == '$') { dolar = true; j++; continue; }
                        if (c == '!') { hoja = true; j++; continue; }
                        if (c == ':') { dosPuntos = true; j++; continue; }
                        break;
                    }
                    // 1.5E-3: el signo del exponente cortó el token
                    if (j < f.Length && (f[j] == '+' || f[j] == '-') && Regex.IsMatch(f.Substring(i, j - i), @"^\d+(\.\d+)?[eE]$"))
                    {
                        j++;
                        while (j < f.Length && char.IsDigit(f[j])) j++;
                        sb.Append(f, i, j - i); i = j; continue;
                    }
                    var tok = f.Substring(i, j - i);
                    int k = j;
                    while (k < f.Length && char.IsWhiteSpace(f[k])) k++;
                    bool funcion = k < f.Length && f[k] == '(' && !hoja && !dolar && !dosPuntos;
                    bool numero = !letras && !hoja && !dolar && !dosPuntos;
                    if (funcion || numero || EsLiteralCientifico(tok)) sb.Append(tok);
                    else
                    {
                        var u = tok.ToUpperInvariant();
                        sb.Append(u == "TRUE" || u == "FALSE" || u == "VERDADERO" || u == "FALSO" ? tok : new string('_', tok.Length));   // referencia → "___" (sin números, mismo largo)
                    }
                    i = j; continue;
                }
                sb.Append(ch); i++;
            }
            return sb.ToString();
        }

        static bool EsLiteralCientifico(string t) =>
            Regex.IsMatch(t, @"^\d+(\.\d+)?[eE]\d+$");

        /// <summary>
        /// Cambia el n-ésimo número escrito de una fórmula (=AVERAGE(7.36,6.94) → =AVERAGE(7.36,7.02)), también en fórmulas con
        /// referencias: usa la posición exacta del número, así no toca C405, 'PTE 05'!B2 ni los decimales de ROUND.
        /// </summary>
        public static string ReemplazarLiteral(string formula, int n, double valor)
        {
            var pos = new List<(int ini, int largo)>();
            var lits = Literales(formula, true, pos);
            if (lits == null || n < 1 || n > pos.Count) return formula;
            var (ini, largo) = pos[n - 1];
            return formula.Substring(0, ini) + Math.Abs(valor).ToString("0.####", CultureInfo.InvariantCulture) + formula.Substring(ini + largo);
        }

        /// <summary>El "-" antes de la posición i es un signo (no una resta).</summary>
        static bool NegativoUnario(string s, int i)
        {
            int k = i - 1;
            while (k >= 0 && char.IsWhiteSpace(s[k])) k--;
            if (k < 0 || s[k] != '-') return false;
            int m = k - 1;
            while (m >= 0 && char.IsWhiteSpace(s[m])) m--;
            return m < 0 || s[m] == '(' || s[m] == ',' || s[m] == ';' || s[m] == '*' || s[m] == '/' || s[m] == '^' || s[m] == '=';
        }

        /// <summary>
        /// Dato de cualquier celda (no solo de las columnas de medida): toma la partida por el rango de filas,
        /// el elemento del texto de la fila y el encabezado de un dato vecino de la misma columna.
        /// </summary>
        public static DatoXl DatoLibre(HojaXl h, int fila, int col, IList<PartidaXl> partidas, int sub = 0)
        {
            var c = h.Get(fila, col);
            var p = partidas?.FirstOrDefault(x => fila >= x.FilaIni && fila <= x.FilaFin);
            var existente = p?.Datos.FirstOrDefault(d => d.Fila == fila && d.Col == col && d.Sub == sub);
            if (existente != null) return existente;
            var vecino = p?.Datos.FirstOrDefault(d => d.Col == col);
            var deFila = p?.Datos.FirstOrDefault(d => d.Fila == fila);
            var d = new DatoXl
            {
                Hoja = h.Nombre ?? "", Fila = fila, Col = col, Sub = sub, Partida = p, Formula = c?.Formula,
                Valor = c?.Numero ?? 0, Encabezado = vecino?.Encabezado ?? "", Unidad = vecino?.Unidad ?? "",
                Grupo = deFila?.Grupo ?? "", Elemento = deFila?.Elemento ?? "",
            };
            if (d.Elemento.Length == 0)
                for (int k = 1; k < Math.Min(col, 6); k++) { var t = h.Texto(fila, k); if (t.Length > 0 && h.Get(fila, k)?.Numero == null) { d.Elemento = t; break; } }
            if (sub > 0)
            {
                var lits = Literales(c?.Formula, true);
                if (lits != null && sub <= lits.Count) d.Valor = lits[sub - 1];
            }
            // la huella de un dato de la misma fila ya lleva el n.º de ocurrencia: así dos bloques iguales de la partida
            // (estribo izquierdo y derecho) no comparten huella en sus celdas libres
            var baseFila = deFila != null && deFila.Huella.Length > 0 ? deFila.Huella.Substring(0, deFila.Huella.LastIndexOf('|')) : Normal(p?.Codigo) + "|" + Normal(d.Grupo) + "|" + Normal(d.Elemento) + "|" + Normal(d.Encabezado);
            d.Huella = baseFila + "|libre:" + RefXl.Letras(col) + "|" + sub;
            return d;
        }

        public static string Num(double v, int dec = 2) => v.ToString("N" + dec, CultureInfo.CurrentCulture);
    }
}
