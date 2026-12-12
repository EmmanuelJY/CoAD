// Modelo de ExportarDatos: plantilla (columnas, reglas, acciones, salida), patrones de búsqueda,
// procesamiento por lote y armado de filas. No usa la API de AutoCAD: se prueba en tests/Pruebas.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

namespace ExportarDatos
{
    public enum ModoIngreso { Conjunto, Lotes }

    /// <summary>Qué hacer cuando un dato tiene más de un elemento dentro del lote.</summary>
    public enum Proceso { Lista, Unicos, Primero, Ultimo, Suma, Promedio, Minimo, Maximo, Conteo, ConteoUnicos }

    /// <summary>Cómo se reparten los objetos entre los elementos guía cuando la guía genera una fila por elemento.</summary>
    public enum Asociacion { MasCercano, Dentro }

    public enum OrdenElementos { Ninguno, X, Y, ValorAsc, ValorDesc }

    /// <summary>Una regla del filtro de una columna: propiedad, operador y valor.</summary>
    public sealed class Regla
    {
        public bool Usar { get; set; } = true;
        public string Propiedad { get; set; } = "Tipo";
        /// <summary>Coincide, No coincide, =, &lt;&gt;, &gt;, &gt;=, &lt;, &lt;=</summary>
        public string Operador { get; set; } = "Coincide";
        public string Valor { get; set; } = "";
        public Regla Clonar() => (Regla)MemberwiseClone();
        public override string ToString() => Propiedad + " " + Operador + " " + Valor;
    }

    /// <summary>Un dato de exportación (una columna del archivo).</summary>
    public sealed class Columna
    {
        public string Nombre { get; set; } = "Dato";
        public bool Visible { get; set; } = true;
        public List<Regla> Reglas { get; set; } = new List<Regla>();
        /// <summary>true = deben cumplirse todas las reglas (Y); false = basta una (O).</summary>
        public bool TodasLasReglas { get; set; } = true;
        public string Propiedad { get; set; } = "Capa";
        public double Factor { get; set; } = 1;
        /// <summary>-1 = automático (hasta 4 decimales sin ceros a la derecha).</summary>
        public int Decimales { get; set; } = -1;
        public string Prefijo { get; set; } = "";
        public string Sufijo { get; set; } = "";
        public Proceso Proceso { get; set; } = Proceso.Lista;
        public string Separador { get; set; } = ", ";
        public OrdenElementos Orden { get; set; } = OrdenElementos.Ninguno;
        public bool Desplegar { get; set; }
        public bool Guia { get; set; }
        public bool FilaPorElemento { get; set; }
        public Asociacion Asociacion { get; set; } = Asociacion.MasCercano;

        public Columna Clonar()
        {
            var c = (Columna)MemberwiseClone();
            c.Reglas = Reglas.Select(r => r.Clonar()).ToList();
            return c;
        }

        public string ResumenFiltro()
        {
            var act = Reglas.Where(r => r.Usar).ToList();
            if (act.Count == 0) return "(todos)";
            return string.Join(TodasLasReglas ? " y " : " o ", act.Select(r => r.ToString()));
        }
    }

    /// <summary>Acción que modifica los objetos exportados (después de la vista previa, antes de escribir el archivo).</summary>
    public sealed class Accion
    {
        public bool Usar { get; set; } = true;
        /// <summary>ColorAlternado, Color, Capa, Multileader, LISP</summary>
        public string Tipo { get; set; } = "ColorAlternado";
        /// <summary>Columna cuyos objetos se modifican ("" = todos los objetos de la fila).</summary>
        public string Columna { get; set; } = "";
        /// <summary>Colores "1,2,3" · capa · texto del multileader "{valor}" · nombre de la función LISP.</summary>
        public string Parametro { get; set; } = "1,2,3";
        public double DX { get; set; } = 5;
        public double DY { get; set; } = 5;
        /// <summary>Altura de texto del multileader (0 = la del estilo).</summary>
        public double Altura { get; set; }
        /// <summary>Solo LISP: si la función devuelve un texto o número, se escribe en esta columna nueva.</summary>
        public string ColumnaResultado { get; set; } = "";
        public Accion Clonar() => (Accion)MemberwiseClone();
    }

    public sealed class OpcionesSalida
    {
        /// <summary>CSV, XLSX, TXT, JSON, Tabla, Portapapeles</summary>
        public string Formato { get; set; } = "CSV";
        public string Ruta { get; set; } = "{DWGDIR}\\{DWG}_{PLANTILLA}";
        public string Separador { get; set; } = ";";
        public bool ComaDecimal { get; set; }
        public bool Encabezado { get; set; } = true;
        public bool ColumnaLote { get; set; } = true;
        public bool Agregar { get; set; }
        public bool Abrir { get; set; } = true;
        public bool VistaPrevia { get; set; } = true;
        public bool OrdenarPorGuia { get; set; }
        public bool ResaltarLotes { get; set; } = true;
        public bool DejarSeleccion { get; set; }
        public double AlturaTabla { get; set; } = 2.5;
    }

    public sealed class Plantilla
    {
        public int Formato { get; set; } = 1;
        public string Nombre { get; set; } = "Nueva";
        public string Descripcion { get; set; } = "";
        public ModoIngreso Modo { get; set; } = ModoIngreso.Lotes;
        public List<Columna> Columnas { get; set; } = new List<Columna>();
        public List<Accion> Acciones { get; set; } = new List<Accion>();
        public OpcionesSalida Salida { get; set; } = new OpcionesSalida();
        /// <summary>true = exportar sin aplicar las acciones (se conservan en la plantilla).</summary>
        public bool SinAcciones { get; set; }
        /// <summary>Archivos .lsp con funciones de transformación que usa la plantilla.</summary>
        public List<string> ArchivosLisp { get; set; } = new List<string>();

        static readonly JsonSerializerOptions Json = new JsonSerializerOptions
        {
            WriteIndented = true,
            Converters = { new JsonStringEnumConverter() },
            Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
            ReadCommentHandling = JsonCommentHandling.Skip,
            AllowTrailingCommas = true
        };

        public string ToJson() => JsonSerializer.Serialize(this, Json);
        public static Plantilla FromJson(string s)
        {
            var p = JsonSerializer.Deserialize<Plantilla>(s, Json) ?? new Plantilla();
            p.Columnas ??= new List<Columna>();
            p.Acciones ??= new List<Accion>();
            p.Salida ??= new OpcionesSalida();
            p.ArchivosLisp ??= new List<string>();
            foreach (var c in p.Columnas) c.Reglas ??= new List<Regla>();
            return p;
        }
        public Plantilla Clonar() => FromJson(ToJson());

        public void Guardar(string ruta)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(ruta));
            File.WriteAllText(ruta, ToJson(), new UTF8Encoding(false));
        }
        public static Plantilla Leer(string ruta) => FromJson(File.ReadAllText(ruta));

        /// <summary>Columna guía (la primera marcada), o null.</summary>
        public Columna Guia() => Columnas.FirstOrDefault(c => c.Guia);
    }

    // ----------------------------------------------------------------- datos leídos

    /// <summary>Valor de un objeto para una columna.</summary>
    public sealed class Item
    {
        public string Texto = "";
        public double? Numero;
        public double X, Y;
        /// <summary>ObjectId (como object, para no depender de AutoCAD aquí).</summary>
        public object Id;
        /// <summary>Contorno del objeto (x0,y0,x1,y1,...) si es una curva cerrada; para la asociación "Dentro".</summary>
        public double[] Contorno;
    }

    /// <summary>Lo leído en un lote: una lista de elementos por columna (en el orden de la plantilla).</summary>
    public sealed class LoteDatos
    {
        public int Numero;
        public List<Item>[] PorColumna;
        public int Objetos;
        public LoteDatos(int numero, int columnas)
        {
            Numero = numero;
            PorColumna = new List<Item>[columnas];
            for (int i = 0; i < columnas; i++) PorColumna[i] = new List<Item>();
        }
    }

    public sealed class Fila
    {
        public int Lote;
        /// <summary>Número de fila principal (1, 2, 3...). Las filas de detalle repiten el de su fila.</summary>
        public int Grupo;
        public bool Detalle;
        /// <summary>Celdas en el orden de salida (incluye la columna Lote si está activa).</summary>
        public string[] Celdas;
        /// <summary>Valor numérico de cada celda (para Excel), o null si es texto.</summary>
        public double?[] Numeros;
        /// <summary>Valor y objetos de cada columna de la plantilla (orden de la plantilla). Solo filas principales.</summary>
        public string[] Valores;
        public List<object>[] Objetos;
    }

    public sealed class Resultado
    {
        public string Plantilla = "";
        public string[] Encabezados = new string[0];
        public List<Fila> Filas = new List<Fila>();
        public List<string> Avisos = new List<string>();
        public int Lotes;
        public int Objetos;
        public int FilasPrincipales => Filas.Count(f => !f.Detalle);

        /// <summary>Añade una columna calculada (resultado de una función LISP).</summary>
        public int AgregarColumna(string nombre)
        {
            int i = Array.IndexOf(Encabezados, nombre);
            if (i >= 0) return i;
            Encabezados = Encabezados.Concat(new[] { nombre }).ToArray();
            foreach (var f in Filas)
            {
                f.Celdas = f.Celdas.Concat(new[] { "" }).ToArray();
                f.Numeros = f.Numeros.Concat(new double?[] { null }).ToArray();
            }
            return Encabezados.Length - 1;
        }
    }

    // ----------------------------------------------------------------- utilidades

    public static class Texto
    {
        public static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        /// <summary>Mayúsculas y sin tildes, para comparar.</summary>
        public static string Normal(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            var d = s.Normalize(NormalizationForm.FormD);
            var sb = new StringBuilder(d.Length);
            foreach (var ch in d)
                if (CharUnicodeInfo.GetUnicodeCategory(ch) != UnicodeCategory.NonSpacingMark) sb.Append(ch);
            return sb.ToString().Normalize(NormalizationForm.FormC).ToUpperInvariant();
        }

        static readonly Regex RxNum = new Regex(@"[-+]?\d+(?:[.,]\d+)?", RegexOptions.Compiled);

        /// <summary>Primer número de un texto ("L=12,50 m" → 12.5).</summary>
        public static bool Numero(string s, out double v)
        {
            v = 0;
            if (string.IsNullOrWhiteSpace(s)) return false;
            if (double.TryParse(s.Trim(), NumberStyles.Float, Inv, out v)) return true;
            var m = RxNum.Match(s);
            return m.Success && double.TryParse(m.Value.Replace(',', '.'), NumberStyles.Float, Inv, out v);
        }

        public static string Num(double v, int dec, bool coma)
        {
            string s;
            if (dec >= 0) s = Math.Round(v, Math.Min(dec, 15)).ToString("F" + Math.Min(dec, 15), Inv);
            else
            {
                s = Math.Round(v, 4).ToString("0.####", Inv);
                if (s == "-0") s = "0";
            }
            return coma ? s.Replace('.', ',') : s;
        }

        /// <summary>Comparación "natural": M-2 antes que M-10.</summary>
        public static int Natural(string a, string b)
        {
            a ??= ""; b ??= "";
            int i = 0, j = 0;
            while (i < a.Length && j < b.Length)
            {
                if (char.IsDigit(a[i]) && char.IsDigit(b[j]))
                {
                    int i0 = i, j0 = j;
                    while (i < a.Length && char.IsDigit(a[i])) i++;
                    while (j < b.Length && char.IsDigit(b[j])) j++;
                    var na = a.Substring(i0, i - i0).TrimStart('0');
                    var nb = b.Substring(j0, j - j0).TrimStart('0');
                    if (na.Length != nb.Length) return na.Length.CompareTo(nb.Length);
                    int c = string.CompareOrdinal(na, nb);
                    if (c != 0) return c;
                }
                else
                {
                    int c = string.Compare(Normal(a[i].ToString()), Normal(b[j].ToString()), StringComparison.Ordinal);
                    if (c != 0) return c;
                    i++; j++;
                }
            }
            return (a.Length - i).CompareTo(b.Length - j);
        }
    }

    /// <summary>
    /// Sintaxis común de búsqueda CoAD: texto contenido, comodines * y ?, varios términos con coma (O),
    /// negación con !, exacto con =. Sin distinguir mayúsculas ni tildes.
    /// </summary>
    public static class Patron
    {
        public static bool Coincide(string valor, string patron)
        {
            if (string.IsNullOrWhiteSpace(patron)) return true;
            var v = Texto.Normal(valor);
            bool hayPositivos = false, algunPositivo = false;
            foreach (var t0 in patron.Split(new[] { ',', ';' }, StringSplitOptions.RemoveEmptyEntries))
            {
                var t = t0.Trim();
                if (t.Length == 0) continue;
                bool neg = t.StartsWith("!");
                if (neg) t = t.Substring(1).Trim();
                bool ok = Termino(v, Texto.Normal(t));
                if (neg) { if (ok) return false; }
                else { hayPositivos = true; if (ok) algunPositivo = true; }
            }
            return !hayPositivos || algunPositivo;
        }

        static bool Termino(string v, string t)
        {
            if (t.StartsWith("=")) return v == t.Substring(1).Trim();
            if (t.IndexOf('*') >= 0 || t.IndexOf('?') >= 0)
            {
                var rx = "^" + Regex.Escape(t).Replace("\\*", ".*").Replace("\\?", ".") + "$";
                return Regex.IsMatch(v, rx, RegexOptions.Singleline);
            }
            return v.Contains(t);
        }

        public static readonly string[] Operadores = { "Coincide", "No coincide", "=", "<>", ">", ">=", "<", "<=" };

        /// <summary>Evalúa una regla sobre el valor leído (null = la propiedad no aplica al objeto).</summary>
        public static bool Evaluar(string op, string texto, double? numero, string valor)
        {
            switch (op)
            {
                case "No coincide": return texto == null || !Coincide(texto, valor);
                case "=":
                case "<>":
                {
                    bool igual;
                    if (texto == null) igual = false;
                    else if (numero.HasValue && Texto.Numero(valor, out var vn)) igual = Math.Abs(numero.Value - vn) <= 1e-9 * Math.Max(1, Math.Abs(vn));
                    else igual = Texto.Normal(texto) == Texto.Normal(valor);
                    return op == "=" ? igual : !igual;
                }
                case ">":
                case ">=":
                case "<":
                case "<=":
                {
                    if (texto == null) return false;
                    double a;
                    if (numero.HasValue) a = numero.Value;
                    else if (!Texto.Numero(texto, out a)) return false;
                    if (!Texto.Numero(valor, out var b)) return false;
                    return op == ">" ? a > b : op == ">=" ? a >= b : op == "<" ? a < b : a <= b;
                }
                default: return texto != null && Coincide(texto, valor);
            }
        }
    }

    public static class Geometria
    {
        /// <summary>Punto dentro de un polígono (x0,y0,x1,y1,...), por paridad de cruces.</summary>
        public static bool Dentro(double[] p, double x, double y)
        {
            if (p == null || p.Length < 6) return false;
            bool dentro = false;
            int n = p.Length / 2;
            for (int i = 0, j = n - 1; i < n; j = i++)
            {
                double xi = p[2 * i], yi = p[2 * i + 1], xj = p[2 * j], yj = p[2 * j + 1];
                if ((yi > y) != (yj > y) && x < (xj - xi) * (y - yi) / (yj - yi) + xi) dentro = !dentro;
            }
            return dentro;
        }

        public static double Area(double[] p)
        {
            if (p == null || p.Length < 6) return double.MaxValue;
            double a = 0; int n = p.Length / 2;
            for (int i = 0, j = n - 1; i < n; j = i++) a += (p[2 * j] + p[2 * i]) * (p[2 * j + 1] - p[2 * i + 1]);
            return Math.Abs(a / 2);
        }
    }

    // ----------------------------------------------------------------- armado de filas

    public static class Armado
    {
        /// <summary>Valor de un elemento, con factor, decimales, prefijo y sufijo.</summary>
        public static string FormatoItem(Columna c, Item it, bool coma, out double? num)
        {
            num = null;
            if (it.Numero.HasValue)
            {
                num = it.Numero.Value * c.Factor;
                return Envolver(c, Texto.Num(num.Value, c.Decimales, coma));
            }
            return Envolver(c, it.Texto ?? "");
        }

        static string Envolver(Columna c, string s) => s.Length == 0 ? s : (c.Prefijo ?? "") + s + (c.Sufijo ?? "");

        static bool EsNumerico(Proceso p) => p == Proceso.Suma || p == Proceso.Promedio || p == Proceso.Minimo || p == Proceso.Maximo || p == Proceso.Conteo || p == Proceso.ConteoUnicos;

        /// <summary>Resultado del dato para un grupo de elementos según el proceso elegido.</summary>
        public static string Procesar(Columna c, IList<Item> items, bool coma, out double? num, List<string> avisos = null)
        {
            num = null;
            if (c.Proceso == Proceso.Conteo) { num = items.Count; return Envolver(c, items.Count.ToString(Texto.Inv)); }
            if (items.Count == 0) return "";
            var textos = new List<string>();
            var nums = new List<double>();
            int noNum = 0;
            foreach (var it in items)
            {
                var t = FormatoItem(c, it, coma, out var n);
                textos.Add(t);
                if (n.HasValue) nums.Add(n.Value);
                else if (Texto.Numero(it.Texto, out var v)) nums.Add(v * c.Factor);
                else noNum++;
            }
            switch (c.Proceso)
            {
                case Proceso.Primero: { var t = textos[0]; num = NumDe(items[0], c); return t; }
                case Proceso.Ultimo: { var t = textos[textos.Count - 1]; num = NumDe(items[items.Count - 1], c); return t; }
                case Proceso.Unicos:
                {
                    var u = new List<string>();
                    foreach (var t in textos) if (t.Length > 0 && !u.Any(x => Texto.Normal(x) == Texto.Normal(t))) u.Add(t);
                    if (u.Count == 1) num = NumDe(items[0], c);
                    return string.Join(c.Separador ?? ", ", u);
                }
                case Proceso.ConteoUnicos:
                {
                    int n = textos.Where(t => t.Length > 0).Select(Texto.Normal).Distinct().Count();
                    num = n; return Envolver(c, n.ToString(Texto.Inv));
                }
                case Proceso.Suma:
                case Proceso.Promedio:
                case Proceso.Minimo:
                case Proceso.Maximo:
                {
                    if (noNum > 0 && avisos != null) avisos.Add(c.Nombre + ": " + noNum + " valor(es) sin número se ignoraron en " + c.Proceso + ".");
                    if (nums.Count == 0) return "";
                    double r = c.Proceso == Proceso.Suma ? nums.Sum() : c.Proceso == Proceso.Promedio ? nums.Average() : c.Proceso == Proceso.Minimo ? nums.Min() : nums.Max();
                    num = r;
                    return Envolver(c, Texto.Num(r, c.Decimales, coma));
                }
                default:
                {
                    if (items.Count == 1) num = NumDe(items[0], c);
                    return string.Join(c.Separador ?? ", ", textos.Where(t => t.Length > 0));
                }
            }
        }

        static double? NumDe(Item it, Columna c) => it.Numero.HasValue ? it.Numero.Value * c.Factor : (double?)null;

        static void Ordenar(Columna c, List<Item> l)
        {
            switch (c.Orden)
            {
                case OrdenElementos.X: l.Sort((a, b) => a.X != b.X ? a.X.CompareTo(b.X) : b.Y.CompareTo(a.Y)); break;
                case OrdenElementos.Y: l.Sort((a, b) => a.Y != b.Y ? b.Y.CompareTo(a.Y) : a.X.CompareTo(b.X)); break;   // de arriba hacia abajo
                case OrdenElementos.ValorAsc: l.Sort((a, b) => Comparar(a, b)); break;
                case OrdenElementos.ValorDesc: l.Sort((a, b) => Comparar(b, a)); break;
            }
        }

        static int Comparar(Item a, Item b)
        {
            if (a.Numero.HasValue && b.Numero.HasValue) return a.Numero.Value.CompareTo(b.Numero.Value);
            return Texto.Natural(a.Texto, b.Texto);
        }

        /// <summary>Orden de salida de las columnas: la guía primero, luego las demás visibles.</summary>
        public static int[] OrdenSalida(Plantilla p)
        {
            var l = new List<int>();
            for (int i = 0; i < p.Columnas.Count; i++) if (p.Columnas[i].Guia && p.Columnas[i].Visible) { l.Add(i); break; }
            for (int i = 0; i < p.Columnas.Count; i++) if (p.Columnas[i].Visible && !l.Contains(i)) l.Add(i);
            return l.ToArray();
        }

        /// <summary>Arma las filas del archivo a partir de los lotes leídos.</summary>
        public static Resultado Construir(Plantilla p, IList<LoteDatos> lotes)
        {
            var res = new Resultado { Plantilla = p.Nombre, Lotes = lotes.Count };
            var o = p.Salida;
            int nc = p.Columnas.Count;
            var orden = OrdenSalida(p);
            int extra = o.ColumnaLote ? 1 : 0;
            res.Encabezados = (o.ColumnaLote ? new[] { "Lote" } : new string[0]).Concat(orden.Select(i => p.Columnas[i].Nombre)).ToArray();

            int gi = p.Columnas.FindIndex(c => c.Guia);
            bool porElemento = gi >= 0 && p.Columnas[gi].FilaPorElemento;

            // Cada grupo = (lote, elementos por columna); se ordenan al final si se pide
            var grupos = new List<(int lote, List<Item>[] cols)>();
            foreach (var lote in lotes)
            {
                res.Objetos += lote.Objetos;
                if (porElemento && lote.PorColumna[gi].Count > 0)
                {
                    var guias = lote.PorColumna[gi];
                    var gs = guias.Select(g =>
                    {
                        var arr = new List<Item>[nc];
                        for (int k = 0; k < nc; k++) arr[k] = new List<Item>();
                        arr[gi].Add(g);
                        return arr;
                    }).ToList();
                    int sinAsociar = 0;
                    for (int k = 0; k < nc; k++)
                    {
                        if (k == gi) continue;
                        foreach (var it in lote.PorColumna[k])
                        {
                            int dest = Asignar(guias, it, p.Columnas[gi].Asociacion);
                            if (dest < 0) { sinAsociar++; continue; }
                            gs[dest][k].Add(it);
                        }
                    }
                    if (sinAsociar > 0) res.Avisos.Add("Lote " + lote.Numero + ": " + sinAsociar + " elemento(s) no quedaron dentro de ningún elemento guía y se omitieron.");
                    foreach (var g in gs) grupos.Add((lote.Numero, g));
                }
                else
                {
                    if (gi >= 0 && porElemento) res.Avisos.Add("Lote " + lote.Numero + ": no tiene elementos guía (" + p.Columnas[gi].Nombre + ").");
                    grupos.Add((lote.Numero, lote.PorColumna.Select(l => new List<Item>(l)).ToArray()));
                }
            }

            int grupo = 0;
            var bloques = new List<List<Fila>>();
            foreach (var (loteN, cols) in grupos)
            {
                grupo++;
                for (int k = 0; k < nc; k++) Ordenar(p.Columnas[k], cols[k]);
                var principal = new Fila
                {
                    Lote = loteN, Grupo = grupo,
                    Celdas = new string[extra + orden.Length], Numeros = new double?[extra + orden.Length],
                    Valores = new string[nc], Objetos = new List<object>[nc]
                };
                if (extra == 1) { principal.Celdas[0] = loteN.ToString(Texto.Inv); principal.Numeros[0] = loteN; }
                for (int k = 0; k < nc; k++)
                {
                    var v = Procesar(p.Columnas[k], cols[k], o.ComaDecimal, out var num, res.Avisos);
                    principal.Valores[k] = v;
                    principal.Objetos[k] = cols[k].Select(i => i.Id).Where(id => id != null).ToList();
                    int pos = Array.IndexOf(orden, k);
                    if (pos >= 0) { principal.Celdas[extra + pos] = v; principal.Numeros[extra + pos] = num; }
                }
                var bloque = new List<Fila> { principal };

                // Filas de detalle: columnas con "Desplegar" y más de un elemento
                var desp = orden.Where(k => p.Columnas[k].Desplegar && cols[k].Count > 1).ToList();
                int filasDet = desp.Count == 0 ? 0 : desp.Max(k => cols[k].Count);
                for (int i = 0; i < filasDet; i++)
                {
                    var d = new Fila
                    {
                        Lote = loteN, Grupo = grupo, Detalle = true,
                        Celdas = Enumerable.Repeat("", extra + orden.Length).ToArray(),
                        Numeros = new double?[extra + orden.Length]
                    };
                    foreach (var k in desp)
                    {
                        if (i >= cols[k].Count) continue;
                        int pos = Array.IndexOf(orden, k);
                        d.Celdas[extra + pos] = FormatoItem(p.Columnas[k], cols[k][i], o.ComaDecimal, out var n);
                        d.Numeros[extra + pos] = n;
                    }
                    bloque.Add(d);
                }
                bloques.Add(bloque);
            }

            if (o.OrdenarPorGuia && gi >= 0)
            {
                var ordenados = bloques.OrderBy(b => b[0].Valores[gi], Comparer<string>.Create(Texto.Natural)).ToList();
                bloques = ordenados;
                int g = 0;
                foreach (var b in bloques) { g++; foreach (var f in b) f.Grupo = g; }
            }
            foreach (var b in bloques) res.Filas.AddRange(b);
            res.Avisos = res.Avisos.Distinct().ToList();
            return res;
        }

        /// <summary>Índice del elemento guía al que pertenece un elemento, o -1.</summary>
        public static int Asignar(IList<Item> guias, Item it, Asociacion modo)
        {
            // El mismo objeto que es guía (otra columna del mismo objeto) va siempre con su guía
            if (it.Id != null)
                for (int i = 0; i < guias.Count; i++)
                    if (Equals(guias[i].Id, it.Id)) return i;
            if (modo == Asociacion.Dentro)
            {
                int mejor = -1; double area = double.MaxValue;
                for (int i = 0; i < guias.Count; i++)
                {
                    if (guias[i].Contorno == null || !Geometria.Dentro(guias[i].Contorno, it.X, it.Y)) continue;
                    double a = Geometria.Area(guias[i].Contorno);
                    if (a < area) { area = a; mejor = i; }   // el contorno más pequeño que lo contiene
                }
                return mejor;
            }
            int m = -1; double dmin = double.MaxValue;
            for (int i = 0; i < guias.Count; i++)
            {
                double dx = guias[i].X - it.X, dy = guias[i].Y - it.Y, d = dx * dx + dy * dy;
                if (d < dmin) { dmin = d; m = i; }
            }
            return m;
        }
    }
}
