// Escritura del resultado: CSV, TXT (tabulado), JSON y XLSX (sin Excel instalado), y texto para el portapapeles.
// No usa la API de AutoCAD: se prueba en tests/Pruebas.
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security;
using System.Text;
using System.Text.Json;

namespace ExportarDatos
{
    public static class Salida
    {
        public static readonly string[] Formatos = { "CSV", "XLSX", "TXT", "JSON", "Tabla", "Portapapeles" };

        public static string Extension(string formato)
        {
            switch ((formato ?? "").ToUpperInvariant())
            {
                case "XLSX": return ".xlsx";
                case "TXT": return ".txt";
                case "JSON": return ".json";
                default: return ".csv";
            }
        }

        public static bool EsArchivo(string formato) => formato != "Tabla" && formato != "Portapapeles";

        /// <summary>Reemplaza {DWG} {DWGDIR} {PLANTILLA} {FECHA} {HORA} y pone la extensión del formato.</summary>
        public static string Ruta(string patron, string dwg, string plantilla, string formato, DateTime ahora)
        {
            if (string.IsNullOrWhiteSpace(patron)) patron = "{DWGDIR}\\{DWG}_{PLANTILLA}";
            string dir = string.IsNullOrEmpty(dwg) ? "" : Path.GetDirectoryName(dwg);
            if (string.IsNullOrEmpty(dir)) dir = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
            string nombre = string.IsNullOrEmpty(dwg) ? "Dibujo" : Path.GetFileNameWithoutExtension(dwg);
            var r = patron.Replace("{DWGDIR}", dir, StringComparison.OrdinalIgnoreCase)
                          .Replace("{DWG}", nombre, StringComparison.OrdinalIgnoreCase)
                          .Replace("{PLANTILLA}", Limpiar(plantilla), StringComparison.OrdinalIgnoreCase)
                          .Replace("{FECHA}", ahora.ToString("yyyy-MM-dd"), StringComparison.OrdinalIgnoreCase)
                          .Replace("{HORA}", ahora.ToString("HHmmss"), StringComparison.OrdinalIgnoreCase);
            if (!Path.IsPathRooted(r)) r = Path.Combine(dir, r);
            var ext = Extension(formato);
            if (!string.Equals(Path.GetExtension(r), ext, StringComparison.OrdinalIgnoreCase)) r += ext;
            return r;
        }

        public static string Limpiar(string s)
        {
            if (string.IsNullOrEmpty(s)) return "datos";
            foreach (var c in Path.GetInvalidFileNameChars()) s = s.Replace(c, '_');
            return s.Trim();
        }

        /// <summary>Escribe el resultado. Si el archivo está abierto en otro programa, escribe en "nombre (2).ext" y lo avisa.</summary>
        public static string Escribir(Resultado r, OpcionesSalida o, string ruta, List<string> avisos)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(ruta));
            string destino = ruta;
            for (int intento = 1; intento <= 20; intento++)
            {
                try
                {
                    EscribirEn(r, o, destino);
                    return destino;
                }
                catch (IOException) when (intento < 20)
                {
                    destino = Path.Combine(Path.GetDirectoryName(ruta), Path.GetFileNameWithoutExtension(ruta) + " (" + (intento + 1) + ")" + Path.GetExtension(ruta));
                    if (intento == 1) avisos?.Add("El archivo estaba abierto en otro programa; se guardó con otro nombre.");
                }
            }
            return destino;
        }

        static void EscribirEn(Resultado r, OpcionesSalida o, string ruta)
        {
            switch ((o.Formato ?? "CSV").ToUpperInvariant())
            {
                case "XLSX": Xlsx(r, o, ruta); break;
                case "JSON": File.WriteAllText(ruta, Json(r), new UTF8Encoding(false)); break;
                case "TXT": Delimitado(r, o, ruta, "\t"); break;
                default: Delimitado(r, o, ruta, Sep(o.Separador)); break;
            }
        }

        public static string Sep(string s)
        {
            if (string.IsNullOrEmpty(s)) return ";";
            if (s.Equals("tab", StringComparison.OrdinalIgnoreCase) || s == "\\t") return "\t";
            return s;
        }

        static void Delimitado(Resultado r, OpcionesSalida o, string ruta, string sep)
        {
            bool agregar = o.Agregar && File.Exists(ruta) && new FileInfo(ruta).Length > 0;
            using (var fs = new FileStream(ruta, agregar ? FileMode.Append : FileMode.Create, FileAccess.Write, FileShare.Read))
            using (var w = new StreamWriter(fs, new UTF8Encoding(!agregar)))   // BOM: Excel lee bien las tildes
            {
                w.Write(TextoDelimitado(r, sep, o.Encabezado && !agregar));
            }
        }

        public static string TextoDelimitado(Resultado r, string sep, bool encabezado)
        {
            var sb = new StringBuilder();
            if (encabezado) sb.Append(string.Join(sep, r.Encabezados.Select(c => Campo(c, sep)))).Append("\r\n");
            foreach (var f in r.Filas) sb.Append(string.Join(sep, f.Celdas.Select(c => Campo(c, sep)))).Append("\r\n");
            return sb.ToString();
        }

        public static string Campo(string s, string sep)
        {
            s ??= "";
            if (s.Contains(sep) || s.Contains('"') || s.Contains('\n') || s.Contains('\r'))
                return "\"" + s.Replace("\"", "\"\"") + "\"";
            return s;
        }

        public static string Json(Resultado r)
        {
            var filas = new List<Dictionary<string, object>>();
            Dictionary<string, object> actual = null;
            foreach (var f in r.Filas)
            {
                var d = new Dictionary<string, object>();
                for (int i = 0; i < r.Encabezados.Length && i < f.Celdas.Length; i++)
                {
                    if (f.Detalle && string.IsNullOrEmpty(f.Celdas[i])) continue;
                    d[r.Encabezados[i]] = f.Numeros[i].HasValue ? (object)f.Numeros[i].Value : f.Celdas[i];
                }
                if (!f.Detalle) { actual = d; filas.Add(d); }
                else if (actual != null)
                {
                    if (!actual.TryGetValue("Detalle", out var l)) actual["Detalle"] = l = new List<Dictionary<string, object>>();
                    ((List<Dictionary<string, object>>)l).Add(d);
                }
            }
            var raiz = new Dictionary<string, object>
            {
                ["plantilla"] = r.Plantilla,
                ["fecha"] = DateTime.Now.ToString("s"),
                ["lotes"] = r.Lotes,
                ["filas"] = filas
            };
            return JsonSerializer.Serialize(raiz, new JsonSerializerOptions { WriteIndented = true, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping });
        }

        // ------------------------------------------------------------- XLSX mínimo (Office Open XML)

        static void Xlsx(Resultado r, OpcionesSalida o, string ruta)
        {
            var tmp = ruta + ".tmp";
            using (var fs = new FileStream(tmp, FileMode.Create))
            using (var zip = new ZipArchive(fs, ZipArchiveMode.Create))
            {
                Parte(zip, "[Content_Types].xml",
                    "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?><Types xmlns=\"http://schemas.openxmlformats.org/package/2006/content-types\">" +
                    "<Default Extension=\"rels\" ContentType=\"application/vnd.openxmlformats-package.relationships+xml\"/><Default Extension=\"xml\" ContentType=\"application/xml\"/>" +
                    "<Override PartName=\"/xl/workbook.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.sheet.main+xml\"/>" +
                    "<Override PartName=\"/xl/worksheets/sheet1.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.worksheet+xml\"/>" +
                    "<Override PartName=\"/xl/styles.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.styles+xml\"/></Types>");
                Parte(zip, "_rels/.rels",
                    "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?><Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\">" +
                    "<Relationship Id=\"rId1\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument\" Target=\"xl/workbook.xml\"/></Relationships>");
                string hoja = SecurityElement.Escape(Hoja(r.Plantilla));
                Parte(zip, "xl/workbook.xml",
                    "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?><workbook xmlns=\"http://schemas.openxmlformats.org/spreadsheetml/2006/main\" xmlns:r=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships\">" +
                    "<sheets><sheet name=\"" + hoja + "\" sheetId=\"1\" r:id=\"rId1\"/></sheets></workbook>");
                Parte(zip, "xl/_rels/workbook.xml.rels",
                    "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?><Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\">" +
                    "<Relationship Id=\"rId1\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/worksheet\" Target=\"worksheets/sheet1.xml\"/>" +
                    "<Relationship Id=\"rId2\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/styles\" Target=\"styles.xml\"/></Relationships>");
                // Estilos: 0 normal, 1 encabezado (negrita + relleno), 2 detalle (gris, sangría)
                Parte(zip, "xl/styles.xml",
                    "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?><styleSheet xmlns=\"http://schemas.openxmlformats.org/spreadsheetml/2006/main\">" +
                    "<fonts count=\"3\"><font><sz val=\"11\"/><name val=\"Calibri\"/></font><font><b/><sz val=\"11\"/><name val=\"Calibri\"/></font><font><i/><sz val=\"10\"/><color rgb=\"FF666666\"/><name val=\"Calibri\"/></font></fonts>" +
                    "<fills count=\"3\"><fill><patternFill patternType=\"none\"/></fill><fill><patternFill patternType=\"gray125\"/></fill><fill><patternFill patternType=\"solid\"><fgColor rgb=\"FFD9E1F2\"/><bgColor indexed=\"64\"/></patternFill></fill></fills>" +
                    "<borders count=\"1\"><border><left/><right/><top/><bottom/><diagonal/></border></borders>" +
                    "<cellStyleXfs count=\"1\"><xf numFmtId=\"0\" fontId=\"0\" fillId=\"0\" borderId=\"0\"/></cellStyleXfs>" +
                    "<cellXfs count=\"3\"><xf numFmtId=\"0\" fontId=\"0\" fillId=\"0\" borderId=\"0\" xfId=\"0\"/>" +
                    "<xf numFmtId=\"0\" fontId=\"1\" fillId=\"2\" borderId=\"0\" xfId=\"0\" applyFont=\"1\" applyFill=\"1\"/>" +
                    "<xf numFmtId=\"0\" fontId=\"2\" fillId=\"0\" borderId=\"0\" xfId=\"0\" applyFont=\"1\" applyAlignment=\"1\"><alignment indent=\"1\"/></xf></cellXfs>" +
                    "</styleSheet>");
                Parte(zip, "xl/worksheets/sheet1.xml", HojaXml(r, o));
            }
            if (File.Exists(ruta)) File.Delete(ruta);   // IOException si está abierto: se reintenta con otro nombre
            File.Move(tmp, ruta);
        }

        static string Hoja(string s)
        {
            s = string.IsNullOrWhiteSpace(s) ? "Datos" : s;
            foreach (var c in new[] { '\\', '/', '?', '*', '[', ']', ':' }) s = s.Replace(c, '_');
            return s.Length > 31 ? s.Substring(0, 31) : s;
        }

        static string HojaXml(Resultado r, OpcionesSalida o)
        {
            int nc = r.Encabezados.Length;
            var anchos = new double[nc];
            for (int i = 0; i < nc; i++) anchos[i] = Math.Max(8, (r.Encabezados[i] ?? "").Length + 2);
            foreach (var f in r.Filas)
                for (int i = 0; i < nc && i < f.Celdas.Length; i++)
                    anchos[i] = Math.Min(60, Math.Max(anchos[i], (f.Celdas[i] ?? "").Length + 2));

            var sb = new StringBuilder();
            sb.Append("<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?><worksheet xmlns=\"http://schemas.openxmlformats.org/spreadsheetml/2006/main\">");
            if (o.Encabezado) sb.Append("<sheetViews><sheetView workbookViewId=\"0\"><pane ySplit=\"1\" topLeftCell=\"A2\" activePane=\"bottomLeft\" state=\"frozen\"/></sheetView></sheetViews>");
            if (nc > 0)
            {
                sb.Append("<cols>");
                for (int i = 0; i < nc; i++) sb.Append("<col min=\"" + (i + 1) + "\" max=\"" + (i + 1) + "\" width=\"" + anchos[i].ToString("0.#", Texto.Inv) + "\" customWidth=\"1\"/>");
                sb.Append("</cols>");
            }
            sb.Append("<sheetData>");
            int fila = 0;
            if (o.Encabezado)
            {
                fila++;
                sb.Append("<row r=\"" + fila + "\">");
                for (int i = 0; i < nc; i++) CeldaTexto(sb, i, fila, r.Encabezados[i], 1);
                sb.Append("</row>");
            }
            foreach (var f in r.Filas)
            {
                fila++;
                sb.Append("<row r=\"" + fila + "\"" + (f.Detalle ? " outlineLevel=\"1\"" : "") + ">");
                for (int i = 0; i < f.Celdas.Length; i++)
                {
                    int estilo = f.Detalle ? 2 : 0;
                    if (f.Numeros[i].HasValue && !double.IsNaN(f.Numeros[i].Value) && !double.IsInfinity(f.Numeros[i].Value))
                        sb.Append("<c r=\"" + Ref(i, fila) + "\"" + (estilo > 0 ? " s=\"" + estilo + "\"" : "") + "><v>" + f.Numeros[i].Value.ToString("R", Texto.Inv) + "</v></c>");
                    else if (!string.IsNullOrEmpty(f.Celdas[i])) CeldaTexto(sb, i, fila, f.Celdas[i], estilo);
                }
                sb.Append("</row>");
            }
            sb.Append("</sheetData>");
            if (o.Encabezado && nc > 0 && fila > 1) sb.Append("<autoFilter ref=\"A1:" + Ref(nc - 1, fila) + "\"/>");
            sb.Append("</worksheet>");
            return sb.ToString();
        }

        static void CeldaTexto(StringBuilder sb, int col, int fila, string s, int estilo)
        {
            sb.Append("<c r=\"" + Ref(col, fila) + "\" t=\"inlineStr\"" + (estilo > 0 ? " s=\"" + estilo + "\"" : "") + "><is><t xml:space=\"preserve\">" + XmlSeguro(s) + "</t></is></c>");
        }

        static string XmlSeguro(string s)
        {
            s = SecurityElement.Escape(s ?? "");
            var sb = new StringBuilder(s.Length);
            foreach (var ch in s) if (ch == '\t' || ch == '\n' || ch == '\r' || ch >= 0x20) sb.Append(ch);
            return sb.ToString();
        }

        public static string Ref(int col, int fila)
        {
            string l = "";
            int c = col + 1;
            while (c > 0) { int m = (c - 1) % 26; l = (char)('A' + m) + l; c = (c - 1) / 26; }
            return l + fila;
        }

        static void Parte(ZipArchive zip, string nombre, string contenido)
        {
            var e = zip.CreateEntry(nombre, CompressionLevel.Optimal);
            using (var w = new StreamWriter(e.Open(), new UTF8Encoding(false))) w.Write(contenido);
        }
    }
}
