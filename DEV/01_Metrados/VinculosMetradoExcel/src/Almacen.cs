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
    public sealed class NotaVmt
    {
        public string Texto { get; set; } = "";
        public string Autor { get; set; } = "";
        public DateTime Fecha { get; set; } = DateTime.Now;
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
                    var x = XDocument.Parse(partes[1].XML);
                    var json = x.Root?.Value ?? "";
                    var d = JsonSerializer.Deserialize<DatosInternos>(json, Json);
                    if (d != null) { Normalizar(d); return (d, "libro"); }
                }
            }
            catch (Exception ex) { Registro.Log("leer datos del libro: " + ex.Message); }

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

        static void Normalizar(DatosInternos d)
        {
            d.Proyecto ??= new Proyecto();
            d.Avance = new Dictionary<string, AvancePartida>(d.Avance ?? new Dictionary<string, AvancePartida>(), StringComparer.OrdinalIgnoreCase);
            d.Notas = new Dictionary<string, NotaVmt>(d.Notas ?? new Dictionary<string, NotaVmt>(), StringComparer.OrdinalIgnoreCase);
        }

        /// <summary>Reemplaza la parte XML de VMT en el libro (el libro queda con cambios sin guardar, como cualquier edición).</summary>
        public static void Escribir(Excel.Workbook wb, DatosInternos d)
        {
            var json = JsonSerializer.Serialize(d, Json);
            var xml = "<vmt xmlns=\"" + Espacio + "\" version=\"" + d.Version + "\">" + SecurityElement.Escape(json) + "</vmt>";
            var partes = wb.CustomXMLParts.SelectByNamespace(Espacio);
            for (int i = partes.Count; i >= 1; i--) partes[i].Delete();
            wb.CustomXMLParts.Add(xml);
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
