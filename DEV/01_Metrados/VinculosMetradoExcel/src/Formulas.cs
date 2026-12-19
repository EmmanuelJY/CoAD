// Asistente de fórmulas (nivel básico): explica cada referencia en términos del metrado, avisa de problemas y sugiere funciones.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using VinculosMetrado;
using Excel = Microsoft.Office.Interop.Excel;

namespace VinculosMetradoExcel
{
    public sealed class FuncionXl
    {
        public string Ingles, Espanol, Sintaxis, Ayuda;
        public string Nombre(bool es) => es ? Espanol : Ingles;
    }

    public sealed class ReferenciaXl
    {
        public string Texto = "";        // como aparece en la fórmula
        public string Hoja;              // null = la misma hoja
        public int F1, C1, F2, C2;
        public bool Rango => F1 != F2 || C1 != C2;
        public int Celdas => (Math.Abs(F2 - F1) + 1) * (Math.Abs(C2 - C1) + 1);
    }

    public sealed class LineaExplicacion
    {
        public string Ref { get; set; } = "";
        public string Valor { get; set; } = "";
        public string Que { get; set; } = "";
        public string Vinculo { get; set; } = "";
        public bool Aviso { get; set; }
    }

    public static class Formulas
    {
        public static readonly List<FuncionXl> Catalogo = new List<FuncionXl>
        {
            new FuncionXl { Ingles = "SUM", Espanol = "SUMA", Sintaxis = "(número1; número2; …)", Ayuda = "Suma números o rangos." },
            new FuncionXl { Ingles = "AVERAGE", Espanol = "PROMEDIO", Sintaxis = "(número1; número2; …)", Ayuda = "Promedio, por ejemplo de alturas o anchos medidos en varias secciones." },
            new FuncionXl { Ingles = "PRODUCT", Espanol = "PRODUCTO", Sintaxis = "(número1; número2; …)", Ayuda = "Multiplica todos los valores (largo × ancho × alto)." },
            new FuncionXl { Ingles = "SUMPRODUCT", Espanol = "SUMAPRODUCTO", Sintaxis = "(matriz1; matriz2)", Ayuda = "Suma de productos fila a fila (cantidad × longitud)." },
            new FuncionXl { Ingles = "ROUND", Espanol = "REDONDEAR", Sintaxis = "(número; decimales)", Ayuda = "Redondea al número de decimales indicado." },
            new FuncionXl { Ingles = "ROUNDUP", Espanol = "REDONDEAR.MAS", Sintaxis = "(número; decimales)", Ayuda = "Redondea hacia arriba." },
            new FuncionXl { Ingles = "ROUNDDOWN", Espanol = "REDONDEAR.MENOS", Sintaxis = "(número; decimales)", Ayuda = "Redondea hacia abajo." },
            new FuncionXl { Ingles = "MAX", Espanol = "MAX", Sintaxis = "(número1; número2; …)", Ayuda = "Valor mayor." },
            new FuncionXl { Ingles = "MIN", Espanol = "MIN", Sintaxis = "(número1; número2; …)", Ayuda = "Valor menor." },
            new FuncionXl { Ingles = "ABS", Espanol = "ABS", Sintaxis = "(número)", Ayuda = "Valor absoluto." },
            new FuncionXl { Ingles = "SQRT", Espanol = "RAIZ", Sintaxis = "(número)", Ayuda = "Raíz cuadrada." },
            new FuncionXl { Ingles = "PI", Espanol = "PI", Sintaxis = "()", Ayuda = "3.14159… (áreas y volúmenes circulares)." },
            new FuncionXl { Ingles = "IF", Espanol = "SI", Sintaxis = "(condición; si_verdadero; si_falso)", Ayuda = "Elige un valor según una condición." },
            new FuncionXl { Ingles = "COUNT", Espanol = "CONTAR", Sintaxis = "(valor1; valor2; …)", Ayuda = "Cuenta celdas con números." },
            new FuncionXl { Ingles = "INT", Espanol = "ENTERO", Sintaxis = "(número)", Ayuda = "Parte entera." },
            new FuncionXl { Ingles = "CEILING", Espanol = "MULTIPLO.SUPERIOR", Sintaxis = "(número; múltiplo)", Ayuda = "Redondea hacia arriba al múltiplo (piezas, planchas)." },
        };

        /// <summary>Excel en español (los nombres de función y el separador de argumentos cambian).</summary>
        public static bool EnEspanol(Excel.Application app)
        {
            try { int id = (int)((dynamic)app).LanguageSettings.LanguageID[2]; return (id & 0x3FF) == 0x0A; }   // msoLanguageIDUI
            catch { return false; }
        }

        static readonly Regex ReFuncion = new Regex(@"[A-Za-zÁÉÍÓÚÑáéíóúñ_][A-Za-zÁÉÍÓÚÑáéíóúñ0-9_.]*\(", RegexOptions.Compiled);
        static readonly Regex ReCelda = new Regex(@"(('[^']+'|[A-Za-z0-9_.ÁÉÍÓÚÑáéíóúñ]+)!)?\$?[A-Za-z]{1,3}\$?\d+(:\$?[A-Za-z]{1,3}\$?\d+)?", RegexOptions.Compiled);
        static readonly Regex ReResto = new Regex(@"^[\d\s.,;()+\-*/^%]*$", RegexOptions.Compiled);

        /// <summary>Si el texto es una operación (números, referencias, funciones y signos) y le falta el "=", se lo pone.
        /// Un número solo o un texto (descripción, nota) se dejan tal cual, para no convertirlos en fórmula.</summary>
        public static string ConIgual(string texto)
        {
            if (string.IsNullOrWhiteSpace(texto)) return texto;
            var t = texto.Trim();
            if (t.StartsWith("=")) return t;
            if (double.TryParse(t, NumberStyles.Float, CultureInfo.CurrentCulture, out _) || double.TryParse(t, NumberStyles.Float, CultureInfo.InvariantCulture, out _)) return texto;
            if (Regex.IsMatch(t, @"^\d{1,4}[/-]\d{1,2}[/-]\d{1,4}$")) return texto;   // fecha
            var resto = ReCelda.Replace(ReFuncion.Replace(t, "("), "1");
            if (!ReResto.IsMatch(resto)) return texto;                       // tiene palabras: es texto
            if (resto.IndexOfAny(new[] { '+', '-', '*', '/', '^', '(' }) < 0) return texto;   // sin operación
            return "=" + (t.StartsWith("+") ? t.Substring(1) : t);
        }

        public static string Separador(Excel.Application app)
        {
            try { return (string)app.International[Excel.XlApplicationInternational.xlListSeparator]; } catch { return ","; }
        }

        static readonly Regex ReRef = new Regex(
            @"(?<![A-Za-z0-9_.])(?:(?:'(?<h>[^']+)'|(?<h>[A-Za-z0-9_.]+))!)?\$?(?<c1>[A-Za-z]{1,3})\$?(?<f1>\d{1,7})(?::\$?(?<c2>[A-Za-z]{1,3})\$?(?<f2>\d{1,7}))?(?![A-Za-z0-9_(])",
            RegexOptions.Compiled);

        /// <summary>Referencias A1 de una fórmula (sin las que están dentro de textos entre comillas).</summary>
        public static List<ReferenciaXl> Referencias(string formula)
        {
            var res = new List<ReferenciaXl>();
            if (string.IsNullOrEmpty(formula)) return res;
            var limpio = Regex.Replace(formula, "\"[^\"]*\"", m => new string(' ', m.Length));
            foreach (Match m in ReRef.Matches(limpio))
            {
                RefXl.Parse(m.Groups["c1"].Value + m.Groups["f1"].Value, out int f1, out int c1);
                int f2 = f1, c2 = c1;
                if (m.Groups["c2"].Success) RefXl.Parse(m.Groups["c2"].Value + m.Groups["f2"].Value, out f2, out c2);
                if (c1 < 1 || c1 > 16384 || f1 < 1) continue;
                res.Add(new ReferenciaXl { Texto = formula.Substring(m.Index, m.Length), Hoja = m.Groups["h"].Success ? m.Groups["h"].Value : null, F1 = Math.Min(f1, f2), C1 = Math.Min(c1, c2), F2 = Math.Max(f1, f2), C2 = Math.Max(c1, c2) });
            }
            return res;
        }

        /// <summary>Explicación de la fórmula, una línea por referencia, con avisos.</summary>
        public static List<LineaExplicacion> Explicar(string formula, Excel.Worksheet ws, LibroVmt lv, int filaCelda)
        {
            var lineas = new List<LineaExplicacion>();
            if (string.IsNullOrWhiteSpace(formula) || !formula.TrimStart().StartsWith("=")) return lineas;
            var cul = CultureInfo.CurrentCulture;
            var partida = lv?.PartidaDe(filaCelda);
            foreach (var r in Referencias(formula))
            {
                var l = new LineaExplicacion { Ref = r.Texto };
                try
                {
                    Excel.Worksheet hoja = ws;
                    if (r.Hoja != null) hoja = (Excel.Worksheet)((Excel.Workbook)ws.Parent).Worksheets[r.Hoja];
                    bool mismaHoja = lv != null && string.Equals(hoja.Name, lv.Hoja, StringComparison.OrdinalIgnoreCase) && lv.Analizado;
                    if (r.Rango)
                    {
                        var rg = hoja.Range[hoja.Cells[r.F1, r.C1], hoja.Cells[r.F2, r.C2]];
                        double suma = 0; int nums = 0, vacias = 0;
                        foreach (Excel.Range c in rg.Cells)
                        {
                            if (c.Value2 is double v) { suma += v; nums++; } else if (c.Value2 == null) vacias++;
                            if (nums + vacias > 5000) break;
                        }
                        l.Valor = "Σ " + suma.ToString("0.###", cul);
                        l.Que = r.Celdas + " celdas · " + nums + " con número" + (vacias > 0 ? " · " + vacias + " vacías" : "");
                        if (mismaHoja)
                        {
                            int vinc = lv.Datos.Values.Count(d => d.Fila >= r.F1 && d.Fila <= r.F2 && d.Col >= r.C1 && d.Col <= r.C2 && lv.Celda(d) != null);
                            l.Vinculo = vinc > 0 ? vinc + " vinculada(s)" : "sin vínculos";
                        }
                    }
                    else
                    {
                        var c = (Excel.Range)hoja.Cells[r.F1, r.C1];
                        object v = c.Value2;
                        l.Valor = v is double dv ? dv.ToString("0.###", cul) : v == null ? "(vacía)" : Convert.ToString(v, cul);
                        if (v == null) { l.Aviso = true; l.Que = "Celda vacía: cuenta como 0."; }
                        else if (v is int) { l.Aviso = true; l.Que = "Error en la celda (" + c.Text + ")."; }
                        else if (!(v is double)) { l.Aviso = true; l.Que = "Es texto, no número."; }
                        if (mismaHoja)
                        {
                            var ds = lv.DatosEn(r.F1, r.C1);
                            var d = ds.FirstOrDefault();
                            if (d != null)
                            {
                                if (string.IsNullOrEmpty(l.Que)) l.Que = Texto(d.Encabezado) + (string.IsNullOrEmpty(d.Unidad) ? "" : " (" + d.Unidad + ")") + " · " + Texto(d.Descripcion);
                                var cp = lv.Celda(d);
                                if (cp == null) { l.Vinculo = "sin vínculo"; }
                                else
                                {
                                    lv.Resultados.TryGetValue(d.Clave, out var res);
                                    l.Vinculo = (cp.Regla.Estado == EstadoRegla.Confirmada ? "✔ " : "· ") + (res == null ? "sin medir" : (res.Objetos + " obj. · medido " + (res.Valor?.ToString("0.###", cul) ?? "—")));
                                    if (lv.Estado(d) == EstadoDato.Difiere) { l.Aviso = true; l.Vinculo += " · difiere del dibujo"; }
                                }
                                if (partida != null && d.Partida != null && d.Partida != partida) { l.Aviso = true; l.Que += " · es de otra partida (" + d.Partida.Codigo + ")"; }
                            }
                            else if (string.IsNullOrEmpty(l.Que))
                            {
                                var ot = lv.PartidaDe(r.F1);
                                l.Que = ot == null ? "fuera de las partidas" : "celda de " + ot.Codigo;
                                if (partida != null && ot != null && ot != partida) l.Aviso = true;
                            }
                        }
                    }
                }
                catch (Exception ex) { l.Aviso = true; l.Que = "No se pudo leer: " + ex.Message; }
                lineas.Add(l);
            }
            if (formula.Contains("#REF!")) lineas.Add(new LineaExplicacion { Ref = "#REF!", Aviso = true, Que = "La fórmula apunta a una celda que ya no existe (se borró una fila o columna)." });
            return lineas;
        }

        static string Texto(string s) => string.IsNullOrWhiteSpace(s) ? "—" : s.Trim();

        /// <summary>Palabra que se está escribiendo justo antes del cursor (para sugerir funciones).</summary>
        public static string PalabraAntes(string texto, int cursor)
        {
            int i = Math.Min(cursor, texto.Length);
            int j = i;
            while (j > 0 && (char.IsLetter(texto[j - 1]) || texto[j - 1] == '.')) j--;
            if (j == i) return "";
            if (j > 0 && (char.IsDigit(texto[j - 1]) || texto[j - 1] == '$' || texto[j - 1] == '"')) return "";
            return texto.Substring(j, i - j);
        }

        public static IEnumerable<FuncionXl> Sugerencias(string prefijo, bool es) =>
            prefijo.Length == 0 ? Enumerable.Empty<FuncionXl>() :
            Catalogo.Where(f => f.Nombre(es).StartsWith(prefijo, StringComparison.OrdinalIgnoreCase)).Take(8);
    }
}
