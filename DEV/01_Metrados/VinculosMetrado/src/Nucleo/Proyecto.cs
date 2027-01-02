// Proyecto de vínculos (archivo <excel>.vmt.json junto al Excel): reglas por celda, reubicación por huella e informe CSV.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace VinculosMetrado
{
    public sealed class CeldaProyecto
    {
        public string Clave { get; set; } = "";       // "M. PTE 05!F104" o "M. PTE 05!F31.2"
        public string Huella { get; set; } = "";
        public string Partida { get; set; } = "";
        public string Elemento { get; set; } = "";
        public string Encabezado { get; set; } = "";
        public Regla Regla { get; set; } = new Regla();
        public double? UltimoValor { get; set; }       // último valor medido
        public DateTime? Escrito { get; set; }         // última vez que se escribió en el Excel
        /// <summary>Ficha de cada objeto vinculado: lo leído del dibujo y el comentario del usuario o de Claude (se ve sin AutoCAD).</summary>
        public List<ObjetoVinculado> Objetos { get; set; } = new List<ObjetoVinculado>();

        public ObjetoVinculado Ficha(string handle, bool crear = false)
        {
            if (string.IsNullOrEmpty(handle)) return null;
            if (Objetos == null) Objetos = new List<ObjetoVinculado>();
            var f = Objetos.FirstOrDefault(o => string.Equals(o.Handle, handle, StringComparison.OrdinalIgnoreCase));
            if (f == null && crear) { f = new ObjetoVinculado { Handle = handle }; Objetos.Add(f); }
            return f;
        }

        /// <summary>Quita objetos elegidos a mano de la regla, con sus fichas. Los que salen del criterio no se tocan. Devuelve cuántos quitó.</summary>
        public int QuitarManuales(ICollection<string> handles)
        {
            if (Regla?.Handles == null || handles == null) return 0;
            var quitar = new HashSet<string>(Regla.Handles.Where(h => handles.Contains(h, StringComparer.OrdinalIgnoreCase)), StringComparer.OrdinalIgnoreCase);
            Regla.Handles.RemoveAll(quitar.Contains);
            Objetos?.RemoveAll(o => quitar.Contains(o.Handle ?? ""));
            return quitar.Count;
        }

        /// <summary>
        /// Pone al día las fichas con lo leído en vivo del dibujo, sin tocar el valor extraído ni el comentario.
        /// vigentes: todos los objetos que hoy son de la celda (null = no quitar ninguno); las fichas de los demás se quitan.
        /// Devuelve true si algo cambió (para guardar el libro solo entonces).
        /// </summary>
        public bool ActualizarFichas(IEnumerable<ObjetoVinculado> leidos, ICollection<string> vigentes, string dwg)
        {
            if (Objetos == null) Objetos = new List<ObjetoVinculado>();
            bool cambio = false;
            foreach (var l in leidos ?? Enumerable.Empty<ObjetoVinculado>())
            {
                if (string.IsNullOrEmpty(l?.Handle)) continue;
                var f = Ficha(l.Handle);
                if (f == null) { f = new ObjetoVinculado { Handle = l.Handle }; Objetos.Add(f); cambio = true; }
                if (f.Clase != (l.Clase ?? "") || f.Capa != (l.Capa ?? "") || !ObjetoVinculado.Igual(f.Medida, l.Medida) || f.Texto != (l.Texto ?? "") || f.Dwg != (dwg ?? ""))
                {
                    f.Clase = l.Clase ?? ""; f.Capa = l.Capa ?? ""; f.Medida = l.Medida; f.Texto = l.Texto ?? ""; f.Dwg = dwg ?? "";
                    f.Leido = DateTime.Now;
                    // Si hay valor recortado en un objeto textual/compuesto y aún no hay comentario, conservar la versión completa del texto
                    if ((f.ValorExtraido != null || !string.IsNullOrWhiteSpace(f.ValorTexto)) && string.IsNullOrWhiteSpace(f.Comentario) && !string.IsNullOrWhiteSpace(f.Texto) && f.EsTextualOCompuesto())
                        f.Comentario = f.Texto.Trim();
                    cambio = true;
                }
            }
            if (vigentes != null)
            {
                var set = new HashSet<string>(vigentes, StringComparer.OrdinalIgnoreCase);
                if (Objetos.RemoveAll(o => !set.Contains(o.Handle)) > 0) cambio = true;
            }
            return cambio;
        }
    }

    /// <summary>Valor que un objeto muestra por sí mismo, sin que la regla diga cómo medirlo (0.7.7).</summary>
    public static class LecturaPropia
    {
        /// <summary>Medida natural de una clase DXF: la cota y el texto, su valor; la línea, su longitud; el sombreado, su área…</summary>
        public static Medida MedidaDe(string clase)
        {
            var c = (clase ?? "").ToUpperInvariant();
            bool Es(params string[] xs) => xs.Contains(c);
            if (EsCota(c)) return Medida.Valor;
            if (Es("MULTILEADER", "MLEADER", "TEXT", "MTEXT", "ATTRIB", "TEXTO", "DIRECTRIZ")) return Medida.Valor;
            if (Es("HATCH", "REGION") || c.Contains("SURFACE")) return Medida.Area;
            if (Es("3DSOLID", "SOLIDO3D")) return Medida.Volumen;
            if (Es("INSERT", "BLOQUE", "POINT", "PUNTO")) return Medida.Conteo;
            if (c.Contains("LINE") || c.Contains("LINEA") || Es("ARC", "ARCO", "CIRCLE", "CIRCULO", "SPLINE", "ELLIPSE", "ELIPSE", "CIVIL") || c.Contains("ALIGNMENT") || c.Contains("FEATURE")) return Medida.Longitud;
            return Medida.Valor;
        }

        public static bool EsCota(string clase) { var c = (clase ?? "").ToUpperInvariant(); return c == "COTA" || c.Contains("DIMENSION"); }

        /// <summary>
        /// Valor que se muestra. La cota sin texto propio está en unidades del dibujo y pasa a metros. Un texto solo da valor si tiene un único
        /// número: en «5 Ø1/2" @ 0.20» no se sabe cuál es, y mostrar uno cualquiera engañaría.
        /// </summary>
        public static double? Valor(string clase, string texto, double? leido, double factor)
        {
            if (leido == null) return null;
            if (MedidaDe(clase) != Medida.Valor) return leido;
            if (string.IsNullOrWhiteSpace(texto)) return EsCota(clase) ? leido * (factor > 0 ? factor : 1) : (double?)null;
            return System.Text.RegularExpressions.Regex.Matches(texto, @"\d+(?:[.,]\d+)*").Count == 1 ? leido : (double?)null;
        }
    }

    /// <summary>Lo que se sabe de un objeto vinculado a una celda, guardado en el libro (VMX-06).</summary>
    public sealed class ObjetoVinculado
    {
        public string Handle { get; set; } = "";
        public string Clase { get; set; } = "";        // nombre legible (Cota alineada, Polilínea…)
        public string Capa { get; set; } = "";
        public double? Medida { get; set; }            // medida leída con la regla de la celda
        public double? Lectura { get; set; }           // sin medida de la regla: valor propio del objeto (longitud de una cota…), solo para mostrarlo
        public string Texto { get; set; } = "";        // texto visible (cota reemplazada, MText…), corto
        public double? ValorExtraido { get; set; }     // valor numérico recortado que va a la celda (p. ej. 0.15 de "Acero Z1: 1/2\" @ 0.15" o 3.15 de "VAR 1.3-5")
        public string ValorTexto { get; set; }         // valor textual recortado si la celda no es numérica (p. ej. "1/2\"" de "Acero Z1: 1/2\" @ 0.15")
        public string Comentario { get; set; } = "";   // versión completa del texto original si se recortó, o nota breve que distingue el objeto
        public string Dwg { get; set; } = "";          // dibujo del que se leyó
        public DateTime? Leido { get; set; }
        // revisión (VMX-08): cambio hecho en el dibujo y aprobado (o dejado pendiente) por el usuario
        public string EstadoRevision { get; set; }     // null/"" = sin marca · Aprobado · Pendiente · Actualizado
        public double? ValorAnterior { get; set; }     // medida antes del cambio marcado
        public DateTime? FechaRevision { get; set; }
        public string OrigenRevision { get; set; }     // cad · excel · ia

        public static bool Igual(double? a, double? b) => a == null ? b == null : b != null && Math.Abs(a.Value - b.Value) < 1e-9;

        /// <summary>True si el texto es solo un número simple (p. ej. "14.80" o "4,55 m").</summary>
        public static bool EsNumeroPuro(string t)
        {
            if (string.IsNullOrWhiteSpace(t)) return false;
            var s = t.Trim();
            if (s.EndsWith("m", StringComparison.OrdinalIgnoreCase)) s = s.Substring(0, s.Length - 1).Trim();
            return double.TryParse(s.Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out _);
        }

        /// <summary>True si es un objeto textual/directriz/bloque o una cota con texto compuesto o sobreescrito (donde se recorta un valor y el comentario guarda el texto completo).</summary>
        public bool EsTextualOCompuesto()
        {
            var cl = (Clase ?? "").Trim().ToUpperInvariant();
            if (cl.Contains("LEADER") || cl.Contains("DIRECTRIZ") || cl.Contains("TEXT") || cl == "ATTDEF" || cl == "INSERT" || cl == "BLOQUE")
                return true;
            return !string.IsNullOrWhiteSpace(Texto) && !EsNumeroPuro(Texto);
        }

        /// <summary>
        /// Asigna el valor recortado que va a la celda y, si se recortó de un texto completo y no se indicó otro comentario,
        /// guarda la versión completa del texto original en Comentario (p. ej. Valor=0.15, Comentario="Acero Z1: 1/2\" @ 0.15").
        /// </summary>
        public void AplicarValorRecortado(double? valorNum, string valorTxt, string comentarioOpcional = null)
        {
            ValorExtraido = valorNum;
            ValorTexto = string.IsNullOrWhiteSpace(valorTxt) ? null : valorTxt.Trim();
            if (comentarioOpcional != null) Comentario = comentarioOpcional.Trim();
            else if ((ValorExtraido != null || !string.IsNullOrWhiteSpace(ValorTexto)) && string.IsNullOrWhiteSpace(Comentario) && !string.IsNullOrWhiteSpace(Texto) && !EsNumeroPuro(Texto))
                Comentario = Texto.Trim();
        }

        /// <summary>Marca el estado de revisión. Con guardarAnterior, la medida actual pasa a ser el valor anterior (antes de remedir).</summary>
        public void Marcar(string estado, string origen, bool guardarAnterior)
        {
            estado = Revision.Normalizar(estado);
            if (estado == null) { EstadoRevision = null; ValorAnterior = null; FechaRevision = null; OrigenRevision = null; return; }
            if (guardarAnterior && Medida != null && (EstadoRevision == null || EstadoRevision == Revision.Actualizado)) ValorAnterior = Medida;
            EstadoRevision = estado;
            FechaRevision = DateTime.Now;
            OrigenRevision = origen;
        }
    }

    /// <summary>Cliente MCP que hace los cambios (Claude, Cursor, Codex, Gemini, ChatGPT…): su nombre queda como autor.</summary>
    public static class Cliente
    {
        static string nombre = "ia";
        /// <summary>Nombre que el cliente envía en initialize (clientInfo.name), limpio y corto; "ia" si no lo envía.</summary>
        public static string Nombre
        {
            get => nombre;
            set
            {
                var s = new string((value ?? "").Trim().ToLowerInvariant().Select(ch => char.IsLetterOrDigit(ch) || ch == '-' || ch == '_' || ch == '.' ? ch : '-').ToArray()).Trim('-');
                nombre = s.Length == 0 ? "ia" : s.Length > 32 ? s.Substring(0, 32) : s;
            }
        }
    }

    /// <summary>Estados de revisión de un objeto vinculado (VMX-08), compartidos por el conector, la aplicación y el complemento.</summary>
    public static class Revision
    {
        public const string Aprobado = "Aprobado", Pendiente = "Pendiente", Actualizado = "Actualizado";

        /// <summary>Nombre canónico del estado; null = sin marca (vacío, Limpiar, Omitir, Ninguno).</summary>
        public static string Normalizar(string s)
        {
            s = (s ?? "").Trim().ToLowerInvariant();
            if (s.StartsWith("apro")) return Aprobado;
            if (s.StartsWith("pend")) return Pendiente;
            if (s.StartsWith("actu")) return Actualizado;
            return null;
        }

        public static string Icono(string estado)
        {
            switch (Normalizar(estado))
            {
                case Aprobado: return "✔";
                case Pendiente: return "⚑";
                case Actualizado: return "↻";
                default: return "";
            }
        }

        static string N(double? v) => v == null ? "?" : v.Value.ToString("0.###", System.Globalization.CultureInfo.CurrentCulture);

        /// <summary>Texto para tooltip: "✔ Aprobado en AutoCAD: 1.7 → 1.6 (19/12 21:30)".</summary>
        public static string Texto(ObjetoVinculado f)
        {
            if (f == null || Normalizar(f.EstadoRevision) == null) return "";
            var origen = (f.OrigenRevision ?? "").StartsWith("cad") ? " en AutoCAD" : (f.OrigenRevision ?? "").StartsWith("ia") ? " por " + ((f.OrigenRevision ?? "").Length > 3 ? f.OrigenRevision.Substring(3) : "IA") : f.OrigenRevision == "excel" ? " en Excel" : "";
            var cambio = f.ValorAnterior != null ? ": " + N(f.ValorAnterior) + " → " + N(f.Medida) : "";
            var fecha = f.FechaRevision != null ? " (" + f.FechaRevision.Value.ToString("dd/MM HH:mm") + ")" : "";
            return Icono(f.EstadoRevision) + " " + Normalizar(f.EstadoRevision) + origen + cambio + fecha;
        }
    }

    /// <summary>Fuente CAD registrada en un proyecto Multi-DWG (MLINK 0.6.0): permite vincular celdas a distintos archivos DWG.</summary>
    public sealed class FuenteDwg
    {
        public string Alias { get; set; } = "";         // identificador corto (p. ej. "PTE05", "ESTRIBO", "DETALLES")
        public string Nombre { get; set; } = "";        // nombre del archivo DWG (p. ej. "PUENTE_ESTRIBOS_MTR.dwg")
        public string Ruta { get; set; } = "";          // ruta completa o relativa al libro
        public double Factor { get; set; } = 0;         // 0 = hereda Config.Factor; >0 = factor específico de este dibujo
        public string CodigoPlano { get; set; } = "";   // código de lámina / plano (p. ej. "ES-01")
        public string Descripcion { get; set; } = "";
    }

    /// <summary>Qué dibujo abierto corresponde a un pedido. Puede haber copias del mismo nombre en otras carpetas: nunca se toma una por otra.</summary>
    public static class DibujoPedido
    {
        /// <summary>Con carpeta, solo esa ruta. Con el nombre solo (con o sin .dwg), el único abierto que se llame así; si hay varios, error. null = no está abierto.</summary>
        public static string Abierto(IEnumerable<string> rutas, string pedido)
        {
            pedido = (pedido ?? "").Trim();
            if (pedido.Length == 0) return null;
            var l = rutas.Where(r => !string.IsNullOrEmpty(r)).ToList();
            var exacta = l.FirstOrDefault(r => string.Equals(r, pedido, StringComparison.OrdinalIgnoreCase));
            if (exacta != null || Nombre(pedido) != pedido) return exacta;
            bool ext = pedido.EndsWith(".dwg", StringComparison.OrdinalIgnoreCase);
            var iguales = l.Where(r => string.Equals(ext ? Nombre(r) : Path.GetFileNameWithoutExtension(Nombre(r)), pedido, StringComparison.OrdinalIgnoreCase)).ToList();
            if (iguales.Count > 1)
                throw new InvalidOperationException("Hay " + iguales.Count + " dibujos abiertos con el nombre «" + pedido + "». Cierra las copias que no correspondan: " + string.Join(" · ", iguales));
            return iguales.FirstOrDefault();
        }

        /// <summary>Como Abierto, con la ruta que registró el libro. Si ese archivo existe y lo abierto es una copia de otra carpeta, error; si no existe (otro equipo), vale el nombre.</summary>
        public static string DelLibro(IEnumerable<string> rutas, string nombre, string registrada, Func<string, bool> existe)
        {
            var l = rutas.ToList();
            if (string.IsNullOrWhiteSpace(registrada) || !existe(registrada)) return Abierto(l, nombre);
            var r = Abierto(l, registrada);
            if (r != null) return r;
            var otra = Abierto(l, Nombre(registrada));
            if (otra != null)
                throw new InvalidOperationException("AutoCAD tiene abierta una copia de otra carpeta: " + otra + ". El libro usa " + registrada + ". Abre ese dibujo, o registra el nuevo archivo en las fuentes DWG del libro.");
            return null;
        }

        static string Nombre(string ruta) { int i = ruta.LastIndexOfAny(new[] { '\\', '/' }); return i < 0 ? ruta : ruta.Substring(i + 1); }
    }

    /// <summary>
    /// Proyecto de metrado: el Excel (plantilla), la hoja, el DWG fuente (o múltiples fuentes DWG) y la regla de cada celda.
    /// Las reglas son portables: la misma plantilla sirve para otro DWG.
    /// </summary>
    public sealed class Proyecto
    {
        public int Version { get; set; } = 1;
        public string Excel { get; set; } = "";        // nombre del archivo (relativo a la carpeta del proyecto)
        public string Hoja { get; set; } = "";
        public string Dwg { get; set; } = "";          // DWG principal / por defecto del libro
        public List<FuenteDwg> FuentesDwg { get; set; } = new List<FuenteDwg>();   // fuentes adicionales para proyectos Multi-DWG
        public Config Config { get; set; } = new Config();
        public List<CeldaProyecto> Celdas { get; set; } = new List<CeldaProyecto>();

        /// <summary>Busca una fuente DWG registrada por Ruta, Nombre de archivo o Alias. Error si el alias es de varias: no se elige una por otra.</summary>
        public FuenteDwg Fuente(string aliasONombre)
        {
            if (string.IsNullOrWhiteSpace(aliasONombre) || FuentesDwg == null) return null;
            var k = aliasONombre.Trim();
            var nombre = Path.GetFileName(k);
            var directa = FuentesDwg.FirstOrDefault(f => !string.IsNullOrEmpty(f.Ruta) && string.Equals(f.Ruta, k, StringComparison.OrdinalIgnoreCase))
                       ?? FuentesDwg.FirstOrDefault(f => string.Equals(f.Nombre, nombre, StringComparison.OrdinalIgnoreCase));
            if (directa != null) return directa;
            var conAlias = ConAlias(k);
            if (conAlias.Count > 1)
                throw new InvalidOperationException("El alias «" + k + "» es de varios dibujos del libro (" + string.Join(", ", conAlias.Select(f => f.Nombre)) + "). Elige otra vez el dibujo en la regla de la celda.");
            return conAlias.FirstOrDefault();
        }

        List<FuenteDwg> ConAlias(string alias) => FuentesDwg.Where(f => string.Equals(f.Alias, alias, StringComparison.OrdinalIgnoreCase)).ToList();

        /// <summary>Lo que guarda una regla para señalar esa fuente: su alias, o el nombre del archivo si el alias está repetido.</summary>
        public string ClaveFuente(FuenteDwg f) => string.IsNullOrWhiteSpace(f.Alias) || ConAlias(f.Alias).Count > 1 ? f.Nombre : f.Alias;

        /// <summary>Registra o actualiza una fuente DWG en el proyecto. Si Dwg principal está vacío, lo fija también.</summary>
        public FuenteDwg RegistrarFuente(string rutaONombre, string alias = null, string codigoPlano = null, double factor = 0, string descripcion = null)
        {
            if (string.IsNullOrWhiteSpace(rutaONombre)) return null;
            if (FuentesDwg == null) FuentesDwg = new List<FuenteDwg>();
            var limpio = rutaONombre.Trim();
            var nombre = Path.GetFileName(limpio);
            var f = Fuente(alias) ?? Fuente(limpio);
            if (f == null)
            {
                var al = string.IsNullOrWhiteSpace(alias) ? Path.GetFileNameWithoutExtension(nombre) : alias.Trim();
                // sin recortar: los nombres de una serie (…CORR-1, …CORR-16) solo se distinguen al final
                if (ConAlias(al).Count > 0) al = nombre;
                f = new FuenteDwg { Alias = al, Nombre = nombre };
                FuentesDwg.Add(f);
            }
            if (!string.IsNullOrWhiteSpace(alias)) f.Alias = alias.Trim();
            if (!string.IsNullOrWhiteSpace(nombre)) f.Nombre = nombre;
            if (limpio.IndexOf('\\') >= 0 || limpio.IndexOf('/') >= 0) f.Ruta = limpio;
            if (!string.IsNullOrWhiteSpace(codigoPlano)) f.CodigoPlano = codigoPlano.Trim();
            if (factor > 0) f.Factor = factor;
            if (!string.IsNullOrWhiteSpace(descripcion)) f.Descripcion = descripcion.Trim();
            if (string.IsNullOrEmpty(Dwg)) Dwg = f.Nombre;
            return f;
        }

        /// <summary>Nombre de archivo DWG efectivo para una celda (de su regla, de sus fichas o del DWG principal del libro).</summary>
        public string DwgEfectivo(CeldaProyecto c)
        {
            var rDwg = c?.Regla?.Dwg;
            if (!string.IsNullOrWhiteSpace(rDwg))
            {
                var f = Fuente(rDwg);
                return !string.IsNullOrEmpty(f?.Nombre) ? f.Nombre : Path.GetFileName(rDwg.Trim());
            }
            var fDwg = c?.Objetos?.FirstOrDefault(o => !string.IsNullOrWhiteSpace(o.Dwg))?.Dwg;
            if (!string.IsNullOrWhiteSpace(fDwg)) return Path.GetFileName(fDwg.Trim());
            return Dwg ?? "";
        }

        /// <summary>
        /// Celda que indica en qué dibujo leer juntos los objetos de varias (los números de una misma celda de Excel).
        /// Una regla sin dibujo escrito se compara por el de sus fichas o, si no tiene, por el activo, que es donde se mide:
        /// dejarlo en blanco no la hace de otro dibujo. Error si de verdad son dibujos distintos; null si ninguna lo escribe.
        /// </summary>
        public CeldaProyecto CeldaDelDibujo(IEnumerable<CeldaProyecto> celdas, string activo)
        {
            var lista = (celdas ?? Enumerable.Empty<CeldaProyecto>()).Where(c => c != null).ToList();
            var con = lista.Where(c => !string.IsNullOrWhiteSpace(c.Regla?.Dwg)).ToList();
            if (con.Count == 0) return null;
            string De(CeldaProyecto c)
            {
                bool propio = !string.IsNullOrWhiteSpace(c.Regla?.Dwg) || (c.Objetos?.Any(o => !string.IsNullOrWhiteSpace(o.Dwg)) ?? false);
                return propio || string.IsNullOrWhiteSpace(activo) ? DwgEfectivo(c) : Path.GetFileName(activo.Trim());
            }
            var dibujos = lista.Select(De).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            if (dibujos.Count > 1)
                throw new InvalidOperationException("Los números de esta celda salen de dibujos distintos (" + string.Join(", ", dibujos) + "): revísalos uno por uno en el panel.");
            return con[0];
        }

        /// <summary>Ruta completa (si está registrada) o nombre de archivo efectivo de una celda para abrir/resolver en AutoCAD.</summary>
        public string RutaDwgEfectiva(CeldaProyecto c)
        {
            var rDwg = c?.Regla?.Dwg;
            if (!string.IsNullOrWhiteSpace(rDwg))
            {
                var f = Fuente(rDwg);
                if (f != null && !string.IsNullOrWhiteSpace(f.Ruta)) return f.Ruta;
                return rDwg.Trim();
            }
            var nom = DwgEfectivo(c);
            var f2 = Fuente(nom);
            if (f2 != null && !string.IsNullOrWhiteSpace(f2.Ruta)) return f2.Ruta;
            return nom;
        }

        [JsonIgnore] public string Ruta;

        public static string RutaDe(string excel) => Path.Combine(Path.GetDirectoryName(excel) ?? "", Path.GetFileNameWithoutExtension(excel) + ".vmt.json");

        static readonly JsonSerializerOptions Opciones = new JsonSerializerOptions
        {
            WriteIndented = true,
            Converters = { new JsonStringEnumConverter() },
            Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
            DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
            AllowTrailingCommas = true,
            ReadCommentHandling = JsonCommentHandling.Skip,
            PropertyNameCaseInsensitive = true,
        };

        public string AJson() => JsonSerializer.Serialize(this, Opciones);
        public static Proyecto DeJson(string json) => JsonSerializer.Deserialize<Proyecto>(json, Opciones) ?? new Proyecto();
        public static string ReglaAJson(Regla r) => JsonSerializer.Serialize(r, Opciones);
        public static Regla ReglaDeJson(string json) => JsonSerializer.Deserialize<Regla>(json, Opciones);

        /// <summary>Abre el proyecto del Excel, o crea uno vacío si no existe.</summary>
        public static Proyecto Abrir(string excel)
        {
            var ruta = RutaDe(excel);
            var p = File.Exists(ruta) ? DeJson(File.ReadAllText(ruta, Encoding.UTF8)) : new Proyecto { Excel = Path.GetFileName(excel) };
            p.Ruta = ruta;
            return p;
        }

        /// <summary>Guarda con escritura atómica (archivo temporal y reemplazo), conservando el anterior como .bak.</summary>
        public void Guardar()
        {
            if (string.IsNullOrEmpty(Ruta)) throw new InvalidOperationException("El proyecto no tiene ruta.");
            var tmp = Ruta + ".tmp";
            File.WriteAllText(tmp, AJson(), new UTF8Encoding(false));
            if (File.Exists(Ruta)) File.Replace(tmp, Ruta, Ruta + ".bak");
            else File.Move(tmp, Ruta);
        }

        public CeldaProyecto Celda(string clave) => Celdas.FirstOrDefault(c => string.Equals(c.Clave, clave, StringComparison.OrdinalIgnoreCase));

        public CeldaProyecto Poner(DatoXl d, Regla r)
        {
            var c = Celda(d.Clave);
            if (c == null) { c = new CeldaProyecto { Clave = d.Clave }; Celdas.Add(c); }
            c.Huella = d.Huella; c.Partida = d.Partida?.Codigo ?? ""; c.Elemento = d.Descripcion; c.Encabezado = d.Encabezado;
            r.Sub = d.Sub;
            c.Regla = r;
            return c;
        }

        public bool Quitar(string clave) => Celdas.RemoveAll(c => string.Equals(c.Clave, clave, StringComparison.OrdinalIgnoreCase)) > 0;

        /// <summary>
        /// Une cada celda del proyecto con su dato del Excel. Si en la celda ya no está el mismo dato (se insertaron
        /// filas), busca el dato con la misma huella y mueve la regla. Devuelve los movidos y los huérfanos.
        /// </summary>
        public (Dictionary<CeldaProyecto, DatoXl> union, List<(CeldaProyecto c, string antes)> movidos, List<CeldaProyecto> huerfanos)
            Unir(IEnumerable<DatoXl> datos)
        {
            var porClave = new Dictionary<string, DatoXl>(StringComparer.OrdinalIgnoreCase);
            var porHuella = new Dictionary<string, DatoXl>(StringComparer.OrdinalIgnoreCase);
            var repetidas = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var d in datos)
            {
                porClave[d.Clave] = d;
                var kh = d.Hoja + "|" + d.Huella;
                if (!porHuella.ContainsKey(kh)) porHuella[kh] = d; else repetidas.Add(kh);
            }
            // una huella que tienen varios datos no dice a cuál ir: no se mueve por ella
            foreach (var kh in repetidas) porHuella.Remove(kh);
            var union = new Dictionary<CeldaProyecto, DatoXl>();
            var movidos = new List<(CeldaProyecto, string)>();
            var huerfanos = new List<CeldaProyecto>();
            foreach (var c in Celdas)
            {
                var hoja = c.Clave.Contains("!") ? c.Clave.Substring(0, c.Clave.LastIndexOf('!')) : "";
                porClave.TryGetValue(c.Clave, out var d);
                if (d != null && (string.IsNullOrEmpty(c.Huella) || d.Huella == c.Huella)) { union[c] = d; continue; }
                // misma celda con el mismo contenido (partida, elemento y columna): solo cambió el n.º de ocurrencia de la huella
                // (bloques repetidos como estribo izquierdo y derecho). La clave estable manda: la regla se queda.
                if (d != null && MismoContenido(c, d)) { c.Huella = d.Huella; union[c] = d; continue; }
                if (!string.IsNullOrEmpty(c.Huella) && porHuella.TryGetValue(hoja + "|" + c.Huella, out var d2) && !union.Values.Contains(d2))
                {
                    movidos.Add((c, c.Clave));
                    c.Clave = d2.Clave;
                    union[c] = d2;
                    continue;
                }
                if (d != null) { union[c] = d; continue; }   // celda libre o con otro contenido: se conserva
                huerfanos.Add(c);
            }
            return (union, movidos, huerfanos);
        }

        static bool MismoContenido(CeldaProyecto c, DatoXl d) =>
            !string.IsNullOrEmpty(c.Elemento) && c.Regla != null && c.Regla.Sub == d.Sub &&
            string.Equals(c.Partida ?? "", d.Partida?.Codigo ?? "", StringComparison.OrdinalIgnoreCase) &&
            string.Equals(Analizador.Normal(c.Elemento), Analizador.Normal(d.Descripcion), StringComparison.Ordinal) &&
            string.Equals(Analizador.Normal(c.Encabezado), Analizador.Normal(d.Encabezado), StringComparison.Ordinal);
    }

    // ======================================================= informe

    public sealed class FilaInforme
    {
        public DatoXl Dato;
        public CeldaProyecto Celda;
        public double? Medido;
        public EstadoDato Estado;
        public int Objetos;
        public string Capas = "";
    }

    public static class Informe
    {
        public static string Csv(IEnumerable<FilaInforme> filas, string excel, string dibujo)
        {
            var c = CultureInfo.CurrentCulture;
            string N(double? v) => v == null ? "" : v.Value.ToString("0.###", c);
            string Q(string s)
            {
                s = s ?? "";
                return s.IndexOfAny(new[] { ';', '"', '\n', '\r' }) >= 0 ? "\"" + s.Replace("\"", "\"\"") + "\"" : s;
            }
            var sb = new StringBuilder();
            sb.AppendLine("# VinculosMetrado " + DateTime.Now.ToString("yyyy-MM-dd HH:mm") + " · Excel: " + Path.GetFileName(excel ?? "") + " · Dibujo: " + Path.GetFileName(dibujo ?? ""));
            sb.AppendLine("Partida;Celda;Grupo;Elemento;Columna;Unidad;Valor Excel;Valor medido;Diferencia;Dif %;Estado;Regla;Objetos;Capas;Estado regla;Autor;Motivo");
            foreach (var f in filas)
            {
                var d = f.Dato;
                var r = f.Celda?.Regla;
                double? dif = f.Medido == null ? (double?)null : f.Medido.Value - d.Valor;
                double? pct = dif == null || Math.Abs(d.Valor) < 1e-9 ? (double?)null : dif.Value / d.Valor * 100;
                sb.AppendLine(string.Join(";", new[]
                {
                    Q(d.Partida?.Codigo), Q(d.Etiqueta), Q(d.Grupo), Q(d.Elemento), Q(d.Encabezado), Q(d.Unidad),
                    N(d.Valor), N(f.Medido), N(dif), pct == null ? "" : pct.Value.ToString("0.0", c), Q(Comparar.Texto(f.Estado).Substring(2)),
                    Q(r?.Resumen()), r == null ? "" : f.Objetos.ToString(), Q(f.Capas),
                    r == null ? "" : (r.Estado == EstadoRegla.Confirmada ? "confirmada" : "propuesta"), Q(r?.Autor), Q(r?.Motivo),
                }));
            }
            return sb.ToString();
        }
    }
}
