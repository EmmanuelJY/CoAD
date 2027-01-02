// Datos internos de VMT guardados DENTRO del libro de Excel (parte XML personalizada, invisible en las hojas):
// reglas de cada celda, avance por partida y notas propias por celda. Viajan con el archivo .xlsx / .xlsm.
using System;
using System.Collections.Generic;
using System.IO;
using System.Security;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Xml.Linq;
using VinculosMetrado;
using Excel = Microsoft.Office.Interop.Excel;

namespace VinculosMetradoExcel
{
    /// <summary>Nombre oculto del libro que apunta a la celda de una regla, nota o avance. Excel lo mueve solo
    /// al insertar o borrar filas y columnas, al cortar y pegar celdas y al renombrar la hoja.</summary>
    public sealed class AnclaVmt
    {
        public string Tipo { get; set; } = "";     // regla | nota | avance
        public string Clave { get; set; } = "";    // clave del elemento cuando se ancló por última vez
    }

    public sealed class AvancePartida
    {
        public string Estado { get; set; } = EstadosAvance.Pendiente;
        public string Nota { get; set; } = "";
        public DateTime Fecha { get; set; } = DateTime.Now;
    }

    public static class EstadosAvance
    {
        public const string Pendiente = "Pendiente", EnProceso = "En proceso", Completa = "Completa", Revisada = "Revisada";
        public static readonly string[] Todos = { Pendiente, EnProceso, Completa, Revisada };
    }

    /// <summary>Todo lo que VMT guarda en el libro.</summary>
    public sealed class DatosInternos
    {
        public int Version { get; set; } = 1;
        public Proyecto Proyecto { get; set; } = new Proyecto();
        /// <summary>Clave: "Hoja|código de partida|fila inicial".</summary>
        public Dictionary<string, AvancePartida> Avance { get; set; } = new Dictionary<string, AvancePartida>(StringComparer.OrdinalIgnoreCase);
        /// <summary>Clave: "Hoja!REF" de la celda.</summary>
        public Dictionary<string, NotaVmt> Notas { get; set; } = new Dictionary<string, NotaVmt>(StringComparer.OrdinalIgnoreCase);
        /// <summary>Clave: nombre oculto del libro ("_VMT_xxxxxxxx").</summary>
        public Dictionary<string, AnclaVmt> Anclas { get; set; } = new Dictionary<string, AnclaVmt>(StringComparer.OrdinalIgnoreCase);
        /// <summary>Como Anclas, para las celdas de los grupos de revisión que no tienen ya regla ni nota. Va aparte: las versiones anteriores a la 0.7.9 no conocen este tipo.</summary>
        public Dictionary<string, AnclaVmt> AnclasRevision { get; set; } = new Dictionary<string, AnclaVmt>(StringComparer.OrdinalIgnoreCase);
        [JsonIgnore] public bool HayAnclas => Anclas.Count > 0 || AnclasRevision.Count > 0;
        /// <summary>Grupos de revisión celda por celda (p. ej. "504.A - Subestructura"), independientes de AutoCAD.</summary>
        public List<GrupoRevision> GruposRevision { get; set; } = new List<GrupoRevision>();
        /// <summary>Definiciones manuales de partidas puntuales (MLINK 0.7.0).</summary>
        public List<PartidaManual> PartidasManuales { get; set; } = new List<PartidaManual>();
        /// <summary>Id del perfil reutilizable de reconocimiento de planilla elegido para este libro (vacío = automático).</summary>
        public string PerfilId { get; set; } = "";
        /// <summary>Propiedades de las notas del libro (Etiquetas, Plano o lámina, Consultar a, Prioridad y las del usuario). null = las de siempre.</summary>
        public List<DefPropiedad> PropiedadesNotas { get; set; }
        /// <summary>Hora en que se guardaron estos datos (para elegir entre el libro y el espejo).</summary>
        public DateTime Guardado { get; set; }
    }

    public static class Almacen
    {
        public const string Espacio = "urn:coad:vinculosmetrado:1";

        public static readonly JsonSerializerOptions Json = new JsonSerializerOptions
        {
            WriteIndented = false,
            Converters = { new JsonStringEnumConverter() },
            Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
            DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
            PropertyNameCaseInsensitive = true,
            AllowTrailingCommas = true,
        };

        /// <summary>Lee los datos del libro. Si no hay, importa el .vmt.json de VinculosMetrado que esté junto al archivo.</summary>
        public static (DatosInternos datos, string origen) Leer(Excel.Workbook wb)
        {
            try
            {
                var partes = wb.CustomXMLParts.SelectByNamespace(Espacio);
                if (partes.Count > 0)
                {
                    // si un guardado se cortó pudo quedar también la parte anterior: vale la más reciente
                    DatosInternos mejor = null;
                    for (int i = 1; i <= partes.Count; i++)
                    {
                        var xml = partes[i].XML;
                        try
                        {
                            var d = JsonSerializer.Deserialize<DatosInternos>(XDocument.Parse(xml).Root?.Value ?? "", Json);
                            if (d != null && (mejor == null || d.Guardado > mejor.Guardado)) mejor = d;
                        }
                        catch (Exception ex) when (ex is JsonException || ex is System.Xml.XmlException) { Rescatar(wb, xml, ex); }
                    }
                    if (mejor != null) { Normalizar(mejor); return (mejor, "libro"); }
                }
            }
            // Excel ocupado: no se sabe qué hay en el libro. Seguir como si estuviera vacío lo borraría al guardar.
            catch (System.Runtime.InteropServices.COMException ex) when (Vmx.Ocupado(ex)) { throw; }
            catch (Exception ex) { Registro.Log("leer datos del libro: " + ex.Message); }

            // sin datos en el libro (se guardó como .xls/.csv, o se perdió la parte): el espejo que se escribe al guardar
            try
            {
                var ruta = wb.FullName as string;
                var espejo = string.IsNullOrEmpty(ruta) ? null : RutaEspejo(ruta);
                if (espejo != null && File.Exists(espejo))
                {
                    var d = JsonSerializer.Deserialize<DatosInternos>(File.ReadAllText(espejo, Encoding.UTF8), Json);
                    if (d != null) { Normalizar(d); d.Anclas.Clear(); d.AnclasRevision.Clear(); return (d, Path.GetFileName(espejo)); }
                }
            }
            catch (Exception ex) { Registro.Log("leer espejo: " + ex.Message); }

            try
            {
                var ruta = wb.FullName as string;
                if (!string.IsNullOrEmpty(ruta) && File.Exists(ruta))
                {
                    var vmt = Proyecto.RutaDe(ruta);
                    if (File.Exists(vmt))
                    {
                        var p = Proyecto.DeJson(File.ReadAllText(vmt, Encoding.UTF8));
                        var d = new DatosInternos { Proyecto = p };
                        Normalizar(d);
                        return (d, Path.GetFileName(vmt));
                    }
                }
            }
            catch (Exception ex) { Registro.Log("importar .vmt.json: " + ex.Message); }
            return (new DatosInternos(), null);
        }

        /// <summary>Datos que no se pudieron interpretar: se copian fuera del libro antes de que el próximo guardado los reemplace.</summary>
        static void Rescatar(Excel.Workbook wb, string xml, Exception motivo)
        {
            try
            {
                var dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "VinculosMetrado", "rescatados");
                Directory.CreateDirectory(dir);
                var r = Path.Combine(dir, Path.GetFileNameWithoutExtension(wb.Name) + "_" + DateTime.Now.ToString("yyyyMMdd_HHmmss_fff") + ".xml");
                File.WriteAllText(r, xml, new UTF8Encoding(false));
                Registro.Log("datos del libro ilegibles (" + motivo.Message + "): copia en " + r);
            }
            catch (Exception ex) { Registro.Log("rescatar datos: " + ex.Message); }
        }

        static void Normalizar(DatosInternos d)
        {
            d.Proyecto ??= new Proyecto();
            d.Avance = new Dictionary<string, AvancePartida>(d.Avance ?? new Dictionary<string, AvancePartida>(), StringComparer.OrdinalIgnoreCase);
            d.Notas = new Dictionary<string, NotaVmt>(d.Notas ?? new Dictionary<string, NotaVmt>(), StringComparer.OrdinalIgnoreCase);
            foreach (var k in new List<string>(d.Notas.Keys))
            {
                if (d.Notas[k] == null) d.Notas.Remove(k); else d.Notas[k].Asegurar();
            }
            d.Anclas = new Dictionary<string, AnclaVmt>(d.Anclas ?? new Dictionary<string, AnclaVmt>(), StringComparer.OrdinalIgnoreCase);
            d.AnclasRevision = new Dictionary<string, AnclaVmt>(d.AnclasRevision ?? new Dictionary<string, AnclaVmt>(), StringComparer.OrdinalIgnoreCase);
            d.GruposRevision = d.GruposRevision ?? new List<GrupoRevision>();
            foreach (var g in d.GruposRevision)
                if (g.Items == null) g.Items = new List<ItemRevision>();
            d.PartidasManuales = d.PartidasManuales ?? new List<PartidaManual>();
            d.PerfilId = d.PerfilId ?? "";
            if (d.PropiedadesNotas != null)
            {
                d.PropiedadesNotas.RemoveAll(x => x == null || string.IsNullOrWhiteSpace(x.Nombre));
                foreach (var x in d.PropiedadesNotas) { x.Opciones = x.Opciones ?? new List<string>(); if (Array.IndexOf(TiposPropiedad.Todos, x.Tipo) < 0) x.Tipo = TiposPropiedad.Texto; }
            }
            foreach (var g in d.GruposRevision) g.Incluye = g.Incluye ?? new List<string>();
            d.Proyecto.FuentesDwg = d.Proyecto.FuentesDwg ?? new List<FuenteDwg>();
        }

        /// <summary>Reemplaza la parte XML de VMT en el libro (el libro queda con cambios sin guardar, como cualquier edición).
        /// Primero agrega la parte nueva y solo después borra las anteriores: si algo falla a mitad, el libro nunca queda sin datos.</summary>
        public static void Escribir(Excel.Workbook wb, DatosInternos d)
        {
            d.Guardado = DateTime.Now;
            var json = JsonSerializer.Serialize(d, Json);
            var xml = "<vmt xmlns=\"" + Espacio + "\" version=\"" + d.Version + "\">" + SecurityElement.Escape(json) + "</vmt>";
            var nueva = wb.CustomXMLParts.Add(xml);
            var idNueva = nueva.Id;
            var partes = wb.CustomXMLParts.SelectByNamespace(Espacio);
            for (int i = partes.Count; i >= 1; i--)
            {
                var p = partes[i];
                if (p.Id != idNueva) p.Delete();
            }
        }

        /// <summary>Copia de los datos junto al libro: "&lt;libro&gt;.vmx.json". Se escribe al guardar el libro.</summary>
        public static string RutaEspejo(string libro) =>
            Path.Combine(Path.GetDirectoryName(libro) ?? "", Path.GetFileNameWithoutExtension(libro) + ".vmx.json");

        /// <summary>Escribe el espejo con reemplazo atómico, conservando el anterior como .bak.</summary>
        public static string EscribirEspejo(string libro, DatosInternos d)
        {
            if (string.IsNullOrEmpty(libro) || !File.Exists(libro)) return null;
            var ruta = RutaEspejo(libro);
            var tmp = ruta + ".tmp";
            var opc = new JsonSerializerOptions(Json) { WriteIndented = true };
            File.WriteAllText(tmp, JsonSerializer.Serialize(d, opc), new UTF8Encoding(false));
            if (File.Exists(ruta)) File.Replace(tmp, ruta, ruta + ".bak", true);
            else File.Move(tmp, ruta);
            return ruta;
        }
    }

    static class Registro
    {
        public static void Log(string s)
        {
            try { File.AppendAllText(Path.Combine(Path.GetTempPath(), "VinculosMetradoExcel.log"), DateTime.Now.ToString("s") + " " + s + Environment.NewLine); } catch { }
        }
    }
}
