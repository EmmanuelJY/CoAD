// Utilidad CLI de lote para VinculosMetradoExcel (VMX 0.6.0):
// Valida, extrae e inyecta la parte XML personalizada urn:coad:vinculosmetrado:1 y el espejo .vmx.json
// directamente sobre archivos .xlsx sin necesidad de abrir Excel COM.
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using VinculosMetrado;
using VinculosMetradoExcel;

namespace VinculosMetradoExcel.Lote
{
    sealed class AnclaDto { public string Tipo { get; set; } = ""; public string Clave { get; set; } = ""; }
    sealed class AvanceDto { public string Estado { get; set; } = "Pendiente"; public string Nota { get; set; } = ""; public DateTime Fecha { get; set; } = DateTime.Now; }

    sealed class DatosInternosDto
    {
        public int Version { get; set; } = 1;
        public Proyecto Proyecto { get; set; } = new Proyecto();
        public Dictionary<string, AvanceDto> Avance { get; set; } = new Dictionary<string, AvanceDto>(StringComparer.OrdinalIgnoreCase);
        public Dictionary<string, NotaVmt> Notas { get; set; } = new Dictionary<string, NotaVmt>(StringComparer.OrdinalIgnoreCase);
        public Dictionary<string, AnclaDto> Anclas { get; set; } = new Dictionary<string, AnclaDto>(StringComparer.OrdinalIgnoreCase);
        public List<GrupoRevision> GruposRevision { get; set; } = new List<GrupoRevision>();
        public DateTime Guardado { get; set; } = DateTime.Now;
    }

    static class Program
    {
        const string Espacio = "urn:coad:vinculosmetrado:1";
        static readonly XNamespace NsRel = "http://schemas.openxmlformats.org/package/2006/relationships";
        static readonly XNamespace NsCt = "http://schemas.openxmlformats.org/package/2006/content-types";
        static readonly XNamespace NsDs = "http://schemas.openxmlformats.org/officeDocument/2006/customXml";
        const string TypeCustomXml = "http://schemas.openxmlformats.org/officeDocument/2006/relationships/customXml";
        const string TypeCustomXmlProps = "http://schemas.openxmlformats.org/officeDocument/2006/relationships/customXmlProps";

        static readonly JsonSerializerOptions JsonMin = new JsonSerializerOptions
        {
            WriteIndented = false,
            Converters = { new JsonStringEnumConverter() },
            Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
            DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
            PropertyNameCaseInsensitive = true,
            AllowTrailingCommas = true,
        };

        static readonly JsonSerializerOptions JsonPretty = new JsonSerializerOptions(JsonMin) { WriteIndented = true };

        static int Main(string[] args)
        {
            Console.OutputEncoding = Encoding.UTF8;
            if (args.Length < 2)
            {
                Uso();
                return 2;
            }
            try
            {
                switch (args[0].ToLowerInvariant())
                {
                    case "validar": return Validar(args);
                    case "inyectar": return Inyectar(args);
                    case "extraer": return Extraer(args);
                    default: Uso(); return 2;
                }
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine("ERROR: " + ex.Message);
                return 1;
            }
        }

        static void Uso()
        {
            Console.WriteLine("VmxLote 0.6.0 — Utilidad de lote para VinculosMetradoExcel");
            Console.WriteLine("  validar  <archivo.vmx.json> [--dwg <volcado.json>]");
            Console.WriteLine("  inyectar <libro.xlsx> <archivo.vmx.json> [--espejo]");
            Console.WriteLine("  extraer  <libro.xlsx> <salida.vmx.json>");
        }

        static DatosInternosDto LeerJson(string ruta)
        {
            var txt = File.ReadAllText(ruta, Encoding.UTF8);
            var d = JsonSerializer.Deserialize<DatosInternosDto>(txt, JsonMin)
                ?? throw new InvalidDataException("No se pudo deserializar DatosInternos desde " + ruta);
            d.Proyecto ??= new Proyecto();
            d.Avance ??= new Dictionary<string, AvanceDto>(StringComparer.OrdinalIgnoreCase);
            d.Notas ??= new Dictionary<string, NotaVmt>(StringComparer.OrdinalIgnoreCase);
            foreach (var kv in d.Notas) kv.Value?.Asegurar();
            d.Anclas ??= new Dictionary<string, AnclaDto>(StringComparer.OrdinalIgnoreCase);
            d.GruposRevision ??= new List<GrupoRevision>();
            return d;
        }

        static int Validar(string[] args)
        {
            string vmxPath = args[1];
            string dwgPath = null;
            for (int i = 2; i < args.Length - 1; i++)
                if (args[i] == "--dwg") dwgPath = args[i + 1];

            var d = LeerJson(vmxPath);
            int reglas = d.Proyecto.Celdas?.Count ?? 0;
            int fichas = d.Proyecto.Celdas?.Sum(c => c.Objetos?.Count ?? 0) ?? 0;
            int notas = d.Notas.Values.Sum(n => n.Entradas?.Count ?? 0);
            int grupos = d.GruposRevision.Count;
            int itemsRev = d.GruposRevision.Sum(g => g.Items?.Count ?? 0);

            var handles = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var c in d.Proyecto.Celdas ?? Enumerable.Empty<CeldaProyecto>())
            {
                if (c.Regla?.Handles != null) foreach (var h in c.Regla.Handles) if (!string.IsNullOrWhiteSpace(h)) handles.Add(h.Trim());
                if (c.Regla?.HandlesRestar != null) foreach (var h in c.Regla.HandlesRestar) if (!string.IsNullOrWhiteSpace(h)) handles.Add(h.Trim());
                if (c.Objetos != null) foreach (var o in c.Objetos) if (!string.IsNullOrWhiteSpace(o.Handle)) handles.Add(o.Handle.Trim());
            }

            int faltantes = 0;
            if (!string.IsNullOrEmpty(dwgPath))
            {
                var doc = JsonDocument.Parse(File.ReadAllText(dwgPath, Encoding.UTF8)).RootElement;
                var existentes = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                void Recoger(JsonElement arr)
                {
                    foreach (var el in arr.EnumerateArray())
                    {
                        if (el.TryGetProperty("Handle", out var h) && h.ValueKind == JsonValueKind.String) existentes.Add(h.GetString());
                        else if (el.TryGetProperty("handle", out var h2) && h2.ValueKind == JsonValueKind.String) existentes.Add(h2.GetString());
                    }
                }
                if (doc.ValueKind == JsonValueKind.Array) Recoger(doc);
                else if (doc.ValueKind == JsonValueKind.Object)
                {
                    if (doc.TryGetProperty("entities", out var e1) && e1.ValueKind == JsonValueKind.Array) Recoger(e1);
                    else if (doc.TryGetProperty("objetos", out var e2) && e2.ValueKind == JsonValueKind.Array) Recoger(e2);
                }
                var miss = handles.Where(h => !existentes.Contains(h)).OrderBy(x => x).ToList();
                faltantes = miss.Count;
                if (faltantes > 0)
                    Console.Error.WriteLine("Handles faltantes (" + faltantes + "): " + string.Join(", ", miss.Take(20)));
            }

            Console.WriteLine($"OK {Path.GetFileName(vmxPath)}: reglas={reglas}, fichas={fichas}, notas={notas}, gruposRev={grupos} ({itemsRev} ítems), handlesUnicos={handles.Count}, faltantes={faltantes}");
            return faltantes == 0 ? 0 : 3;
        }

        static int Extraer(string[] args)
        {
            if (args.Length < 3) { Uso(); return 2; }
            string xlsx = args[1], salida = args[2];
            using (var zip = ZipFile.OpenRead(xlsx))
            {
                foreach (var e in zip.Entries)
                {
                    if (!e.FullName.StartsWith("customXml/item", StringComparison.OrdinalIgnoreCase) || !e.FullName.EndsWith(".xml", StringComparison.OrdinalIgnoreCase) || e.FullName.Contains("Props"))
                        continue;
                    using (var sr = new StreamReader(e.Open(), Encoding.UTF8))
                    {
                        var raw = sr.ReadToEnd();
                        if (!raw.Contains(Espacio)) continue;
                        var x = XDocument.Parse(raw);
                        var d = JsonSerializer.Deserialize<DatosInternosDto>(x.Root?.Value ?? "", JsonMin);
                        File.WriteAllText(salida, JsonSerializer.Serialize(d, JsonPretty), new UTF8Encoding(false));
                        Console.WriteLine("Extraído " + e.FullName + " → " + salida);
                        return 0;
                    }
                }
            }
            Console.Error.WriteLine("No se encontró parte XML " + Espacio + " en " + xlsx);
            return 1;
        }

        static int Inyectar(string[] args)
        {
            if (args.Length < 3) { Uso(); return 2; }
            string xlsx = args[1], vmxPath = args[2];
            bool espejo = args.Any(a => a == "--espejo");
            var d = LeerJson(vmxPath);
            d.Guardado = DateTime.Now;
            var jsonMin = JsonSerializer.Serialize(d, JsonMin);
            var xmlPayload = "<vmt xmlns=\"" + Espacio + "\" version=\"" + d.Version + "\">" + SecurityElement.Escape(jsonMin) + "</vmt>";

            var tmp = xlsx + ".vmxlote.tmp";
            File.Copy(xlsx, tmp, true);
            try
            {
                using (var zip = ZipFile.Open(tmp, ZipArchiveMode.Update))
                {
                    string existente = null;
                    int maxN = 0;
                    foreach (var e in zip.Entries)
                    {
                        var m = Regex.Match(e.FullName, @"^customXml/item(\d+)\.xml$", RegexOptions.IgnoreCase);
                        if (!m.Success) continue;
                        int n = int.Parse(m.Groups[1].Value);
                        if (n > maxN) maxN = n;
                        using (var sr = new StreamReader(e.Open(), Encoding.UTF8))
                            if (sr.ReadToEnd().Contains(Espacio)) existente = e.FullName;
                    }

                    if (existente != null)
                    {
                        // Reemplazar contenido de la parte XML existente (conserva rels y Content_Types exactos)
                        zip.GetEntry(existente).Delete();
                        EscribirEntrada(zip, existente, xmlPayload);
                        Console.WriteLine("Actualizada parte existente " + existente + " en " + Path.GetFileName(xlsx) + " (" + xmlPayload.Length + " chars)");
                    }
                    else
                    {
                        // Crear nueva parte customXml/itemN.xml + itemPropsN.xml + rels + Content_Types
                        int n = maxN + 1;
                        string itemPath = "customXml/item" + n + ".xml";
                        string propsPath = "customXml/itemProps" + n + ".xml";
                        string itemRelsPath = "customXml/_rels/item" + n + ".xml.rels";
                        string itemGuid = "{" + Guid.NewGuid().ToString("D").ToUpperInvariant() + "}";

                        EscribirEntrada(zip, itemPath, xmlPayload);

                        var propsXml = new XDocument(new XDeclaration("1.0", "UTF-8", "no"),
                            new XElement(NsDs + "datastoreItem",
                                new XAttribute(XNamespace.Xmlns + "ds", NsDs.NamespaceName),
                                new XAttribute(NsDs + "itemID", itemGuid),
                                new XElement(NsDs + "schemaRefs",
                                    new XElement(NsDs + "schemaRef", new XAttribute(NsDs + "uri", Espacio)))));
                        EscribirEntrada(zip, propsPath, propsXml.ToString(SaveOptions.DisableFormatting));

                        var itemRelsXml = new XDocument(new XDeclaration("1.0", "UTF-8", "yes"),
                            new XElement(NsRel + "Relationships",
                                new XElement(NsRel + "Relationship",
                                    new XAttribute("Id", "rId1"),
                                    new XAttribute("Type", TypeCustomXmlProps),
                                    new XAttribute("Target", "itemProps" + n + ".xml"))));
                        EscribirEntrada(zip, itemRelsPath, itemRelsXml.ToString(SaveOptions.DisableFormatting));

                        // Registrar en xl/_rels/workbook.xml.rels
                        var wbRelsEntry = zip.GetEntry("xl/_rels/workbook.xml.rels") ?? throw new InvalidDataException("Falta xl/_rels/workbook.xml.rels");
                        XDocument wbRelsDoc;
                        using (var sr = new StreamReader(wbRelsEntry.Open(), Encoding.UTF8)) wbRelsDoc = XDocument.Parse(sr.ReadToEnd());
                        int maxRid = 0;
                        foreach (var rel in wbRelsDoc.Root.Elements(NsRel + "Relationship"))
                        {
                            var rid = (string)rel.Attribute("Id") ?? "";
                            if (rid.StartsWith("rId") && int.TryParse(rid.Substring(3), out int rn) && rn > maxRid) maxRid = rn;
                        }
                        wbRelsDoc.Root.Add(new XElement(NsRel + "Relationship",
                            new XAttribute("Id", "rId" + (maxRid + 1)),
                            new XAttribute("Type", TypeCustomXml),
                            new XAttribute("Target", "../" + itemPath)));
                        wbRelsEntry.Delete();
                        EscribirEntrada(zip, "xl/_rels/workbook.xml.rels", wbRelsDoc.ToString(SaveOptions.DisableFormatting));

                        // Registrar en [Content_Types].xml
                        var ctEntry = zip.GetEntry("[Content_Types].xml") ?? throw new InvalidDataException("Falta [Content_Types].xml");
                        XDocument ctDoc;
                        using (var sr = new StreamReader(ctEntry.Open(), Encoding.UTF8)) ctDoc = XDocument.Parse(sr.ReadToEnd());
                        if (!ctDoc.Root.Elements(NsCt + "Override").Any(x => string.Equals((string)x.Attribute("PartName"), "/" + propsPath, StringComparison.OrdinalIgnoreCase)))
                        {
                            ctDoc.Root.Add(new XElement(NsCt + "Override",
                                new XAttribute("PartName", "/" + propsPath),
                                new XAttribute("ContentType", "application/vnd.openxmlformats-officedocument.customXmlProperties+xml")));
                            ctEntry.Delete();
                            EscribirEntrada(zip, "[Content_Types].xml", ctDoc.ToString(SaveOptions.DisableFormatting));
                        }
                        Console.WriteLine("Creada parte nueva " + itemPath + " en " + Path.GetFileName(xlsx) + " (" + xmlPayload.Length + " chars)");
                    }
                }
                File.Move(tmp, xlsx, true);
            }
            catch
            {
                try { if (File.Exists(tmp)) File.Delete(tmp); } catch { }
                throw;
            }

            if (espejo)
            {
                var dstEspejo = Path.Combine(Path.GetDirectoryName(Path.GetFullPath(xlsx)) ?? "", Path.GetFileNameWithoutExtension(xlsx) + ".vmx.json");
                var tmpE = dstEspejo + ".tmp";
                File.WriteAllText(tmpE, JsonSerializer.Serialize(d, JsonPretty), new UTF8Encoding(false));
                File.Move(tmpE, dstEspejo, true);
                Console.WriteLine("Espejo escrito: " + dstEspejo);
            }
            return 0;
        }

        static void EscribirEntrada(ZipArchive zip, string nombre, string contenido)
        {
            var e = zip.CreateEntry(nombre, CompressionLevel.Optimal);
            using (var sw = new StreamWriter(e.Open(), new UTF8Encoding(false))) sw.Write(contenido);
        }
    }
}
