// Hoja de secciones del reporte (una fila por sección, clave corredor + progresiva) unida a los recuadros de estado de AutoCAD.
// No usa el análisis de partidas: trabaja con cualquier libro abierto que tenga las columnas Progresiva y Estado.
// El dibujo de cada corredor se busca por nombre entre los abiertos (CORR-1 ↔ CORR-1_MTR.dwg); si no, lo elige el usuario y queda guardado en el libro.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security;
using System.Text.Json;
using System.Threading.Tasks;
using System.Xml.Linq;
using VinculosMetrado;
using Excel = Microsoft.Office.Interop.Excel;

namespace VinculosMetradoExcel
{
    public sealed class HojaSecciones
    {
        const string Espacio = "urn:coad:vinculosmetrado:secciones:1";

        public Excel.Workbook Wb;
        public Excel.Worksheet Ws;
        public ColumnasSecciones Col;
        public List<FilaSeccion> Filas = new List<FilaSeccion>();

        // ------------------------------------------------------------ lectura

        /// <summary>La hoja de secciones de un libro: la activa si lo es, la que se llama Secciones, o la primera que tenga las columnas con longitud. null = no hay.</summary>
        public static HojaSecciones De(Excel.Workbook wb, bool conFilas = true)
        {
            if (wb == null) return null;
            var hojas = new List<Excel.Worksheet>();
            if (wb.ActiveSheet is Excel.Worksheet act) hojas.Add(act);
            foreach (var o in wb.Worksheets) if (o is Excel.Worksheet w && (hojas.Count == 0 || w.Name != hojas[0].Name)) hojas.Add(w);
            foreach (var ws in hojas.OrderBy(w => string.Equals(w.Name, "Secciones", StringComparison.OrdinalIgnoreCase) ? 0 : 1))
            {
                var h = De(wb, ws, conFilas);
                if (h != null) return h;
            }
            return null;
        }

        static HojaSecciones De(Excel.Workbook wb, Excel.Worksheet ws, bool conFilas)
        {
            var u = ws.UsedRange;
            int filas = u.Row + u.Rows.Count - 1, cols = Math.Min(u.Column + u.Columns.Count - 1, 200);
            if (filas < 2 || cols < 2) return null;
            var cab = Valores(ws, 1, Math.Min(filas, 15), cols);
            var c = ColumnasSecciones.Buscar((f, k) => cab[f, k], Math.Min(filas, 15), cols);
            if (c == null || c.Longitud == 0 && !string.Equals(ws.Name, "Secciones", StringComparison.OrdinalIgnoreCase)) return null;
            var h = new HojaSecciones { Wb = wb, Ws = ws, Col = c };
            if (conFilas && filas > c.Titulos)
            {
                var v = Valores(ws, c.Titulos + 1, filas, cols);
                for (int i = 1; i <= filas - c.Titulos; i++)
                {
                    int n = i;
                    var f = FilaSeccion.De(c, c.Titulos + i, k => v[n, k]);
                    if (f != null) h.Filas.Add(f);
                }
            }
            return h;
        }

        static object[,] Valores(Excel.Worksheet ws, int f1, int f2, int cols) =>
            (object[,])ws.Range[ws.Cells[f1, 1], ws.Cells[f2, cols]].Value2;   // al menos dos columnas: siempre una matriz

        /// <summary>La hoja del libro activo; si no tiene, la de otro libro abierto.</summary>
        public static HojaSecciones Actual()
        {
            var app = Vmx.App;
            var h = De(app.ActiveWorkbook);
            if (h != null) return h;
            foreach (Excel.Workbook wb in app.Workbooks) { h = De(wb); if (h != null) return h; }
            return null;
        }

        public static HojaSecciones Requerir() => Actual() ?? throw new InvalidOperationException("Ningún libro abierto tiene una hoja de secciones (columnas Progresiva, Estado y Longitud).");

        /// <summary>Fila de la celda activa, si está en esta hoja.</summary>
        public FilaSeccion FilaActiva()
        {
            var c = Vmx.App.ActiveCell;
            if (c == null || ((Excel.Worksheet)c.Worksheet).Name != Ws.Name || !ReferenceEquals(Wb, Vmx.App.ActiveWorkbook) && Wb.FullName != Vmx.App.ActiveWorkbook.FullName) return null;
            int f = c.Row;
            return Filas.FirstOrDefault(x => x.Fila == f);
        }

        /// <summary>Selecciona la fila (columna de la sección) y la deja a la vista. Si un filtro la oculta, lo dice.</summary>
        public string IrA(FilaSeccion f)
        {
            ((Excel._Workbook)Wb).Activate();
            ((Excel._Worksheet)Ws).Activate();
            var c = (Excel.Range)Ws.Cells[f.Fila, Col.Seccion];
            c.Select();
            try
            {
                var w = Vmx.App.ActiveWindow;
                if (Vmx.App.Intersect(w.VisibleRange, c) == null) w.ScrollRow = Math.Max(Col.Titulos + 1, f.Fila - 8);
            }
            catch { }
            return (bool)c.EntireRow.Hidden ? "La fila " + f.Fila + " está oculta por un filtro." : "";
        }

        // ------------------------------------------------------------ dibujo de cada corredor (elegido por el usuario, guardado en el libro)

        public Dictionary<string, string> Elegidos()
        {
            try
            {
                var p = Wb.CustomXMLParts.SelectByNamespace(Espacio);
                if (p.Count > 0) return new Dictionary<string, string>(JsonSerializer.Deserialize<Dictionary<string, string>>(XDocument.Parse(p[1].XML).Root.Value), StringComparer.OrdinalIgnoreCase);
            }
            catch (Exception ex) { Registro.Log("dibujos por corredor: " + ex.Message); }
            return new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        }

        public void Elegir(string corredor, string dwg)
        {
            var d = Elegidos();
            if (d.TryGetValue(corredor, out var antes) && string.Equals(antes, dwg, StringComparison.OrdinalIgnoreCase)) return;
            d[corredor] = dwg;
            var nueva = Wb.CustomXMLParts.Add("<vmt xmlns=\"" + Espacio + "\">" + SecurityElement.Escape(JsonSerializer.Serialize(d, Almacen.Json)) + "</vmt>");
            var id = nueva.Id;
            var partes = Wb.CustomXMLParts.SelectByNamespace(Espacio);
            for (int i = partes.Count; i >= 1; i--) if (partes[i].Id != id) partes[i].Delete();
        }

        public IEnumerable<string> Corredores => Filas.Select(f => f.Corredor).Distinct(StringComparer.OrdinalIgnoreCase);

        // ------------------------------------------------------------ dibujos abiertos

        public sealed class Abiertos
        {
            public readonly Dictionary<string, ClienteCad> Cad = new Dictionary<string, ClienteCad>(StringComparer.OrdinalIgnoreCase);   // ruta → su AutoCAD
            public readonly List<ClienteCad> Autocad = new List<ClienteCad>();
            public string Aviso = "";
        }

        /// <summary>Dibujos con secciones en todos los AutoCAD abiertos, no solo en el conectado.</summary>
        public static async Task<Abiertos> Dibujos()
        {
            var r = new Abiertos();
            foreach (var (puerto, producto, _) in await ClienteCad.Buscar())
            {
                var cad = new ClienteCad { SeleccionarAlIr = false, ActivarAlIr = Vmx.Pref.ActivarCadAlIr, CentrarCursor = Vmx.Pref.CursorACad };
                if (!await cad.Conectar(puerto)) continue;
                try
                {
                    var j = await cad.Get("/api/secciones/dibujos", 60);
                    r.Autocad.Add(cad);
                    foreach (var d in j.GetProperty("dibujos").EnumerateArray()) r.Cad[d.GetProperty("dibujo").GetString()] = cad;
                }
                catch (CadOcupadoException) { throw; }
                catch (Exception ex)
                {
                    r.Aviso = ex.Message.Contains("Ruta desconocida") ? producto + " tiene el conector " + cad.Conector + ": la revisión de secciones desde Excel necesita el 0.4.0 o posterior." : producto + ": " + ex.Message;
                }
            }
            return r;
        }

        /// <summary>Lee los dibujos abiertos de este reporte y los compara con sus filas.</summary>
        public async Task<(PlanSecciones plan, Dictionary<string, string> dibujos, Abiertos abiertos)> Comparar()
        {
            var ab = await Dibujos();
            if (ab.Autocad.Count == 0) throw new InvalidOperationException(ab.Aviso.Length > 0 ? ab.Aviso : "No hay AutoCAD / Civil 3D con el conector de VinculosMetrado abierto (comando VMTCONECTOR).");
            var mapa = ReporteSecciones.Unir(Corredores, ab.Cad.Keys.ToList(), Elegidos());
            var lecturas = new List<LecturaDibujo>();
            foreach (var kv in mapa)
            {
                var j = await ab.Cad[kv.Value].Post("/api/secciones", new { todas = "true", dibujo = kv.Value }, 60);
                lecturas.Add(new LecturaDibujo { Corredor = kv.Key, Dibujo = kv.Value, Secciones = j.GetProperty("secciones").Deserialize<List<SeccionDibujo>>(ClienteCad.Json) });
            }
            return (ReporteSecciones.Comparar(Filas, lecturas, Col.App), mapa, ab);
        }

        // ------------------------------------------------------------ ir de la fila al dibujo

        /// <summary>
        /// Encuadra la sección de la fila en su dibujo. Si el dibujo no está abierto, elegirDwg devuelve el archivo por abrir (null = cancelar).
        /// Con elegirDwg null solo va a un dibujo ya abierto. Devuelve lo que pasó, para la barra de estado.
        /// </summary>
        public async Task<string> Ver(FilaSeccion f, Func<string, string> elegirDwg, bool traer = true)
        {
            var ab = await Dibujos();
            if (ab.Autocad.Count == 0) throw new InvalidOperationException(ab.Aviso.Length > 0 ? ab.Aviso : "No hay AutoCAD / Civil 3D con el conector de VinculosMetrado abierto (comando VMTCONECTOR).");
            var elegidos = Elegidos();
            var mapa = ReporteSecciones.Unir(Corredores, ab.Cad.Keys.ToList(), elegidos);
            bool abrir = !mapa.TryGetValue(f.Corredor, out var dwg);
            var cad = abrir ? ab.Autocad[0] : ab.Cad[dwg];
            if (abrir)
            {
                if (elegirDwg == null) return "El dibujo de " + f.Corredor + " no está abierto.";
                dwg = elegirDwg(Propuesto(f.Corredor, elegidos, ab.Cad.Keys));
                if (dwg == null) return "";
            }
            cad.ComprobarLibre();
            traer = traer && Vmx.Pref.ActivarCadAlIr;
            if (traer) cad.TraerCad();
            var j = await cad.Post("/api/secciones/ir", new { dibujo = dwg, app = Col.App, seccion = f.Seccion, abrir = abrir ? "true" : "false" }, abrir ? 200 : 30);
            if (abrir) await Vmx.EnMacro(() => Elegir(f.Corredor, dwg));
            var s = j.GetProperty("seccion").Deserialize<SeccionDibujo>(ClienteCad.Json);
            return f.Corredor + " " + f.Seccion + " · " + Path.GetFileName(dwg) + " · " + s.Estado + (s.Estado != f.Estado ? " (el reporte dice " + f.Estado + ")" : "") + (s.Pendiente ? " · marca pendiente de pasar" : "");
        }

        /// <summary>Archivo probable de un corredor: el elegido antes, o el que mejor coincide por nombre junto al libro o junto a los dibujos conocidos. null = no se sabe.</summary>
        string Propuesto(string corredor, Dictionary<string, string> elegidos, IEnumerable<string> abiertos)
        {
            if (elegidos.TryGetValue(corredor, out var e) && File.Exists(e)) return e;
            var carpetas = abiertos.Concat(elegidos.Values).Append(Wb.FullName).Select(r => { try { return Path.GetDirectoryName(r); } catch { return null; } })
                                   .Where(d => !string.IsNullOrEmpty(d) && Directory.Exists(d)).Distinct(StringComparer.OrdinalIgnoreCase);
            var l = carpetas.SelectMany(d => { try { return Directory.GetFiles(d, "*.dwg"); } catch { return new string[0]; } })
                            .Select(a => (a, n: ReporteSecciones.Coincide(corredor, a))).Where(x => x.n > 0).GroupBy(x => x.n).OrderByDescending(g => g.Key).FirstOrDefault()?.ToList();
            return l?.Count == 1 ? l[0].a : null;
        }

        // ------------------------------------------------------------ escritura

        /// <summary>
        /// Pasa los cambios a la hoja, con respaldo del libro, y después marca como atendidas en los dibujos las que correspondan.
        /// Si lo segundo falla, el Excel queda escrito y la marca sigue pendiente: al volver a comparar sale de nuevo.
        /// </summary>
        public async Task<string> Aplicar(List<CambioSeccion> cambios, HashSet<CambioSeccion> atendidas)
        {
            if (cambios.Count == 0) return "No hay cambios elegidos.";
            string respaldo = null;
            await Vmx.EnMacro(() =>
            {
                // la hoja pudo cambiar desde que se leyó (filas insertadas u ordenadas): se vuelve a leer y se comprueba cada fila
                var h = De(Wb, Ws, true) ?? throw new InvalidOperationException("La hoja ya no tiene las columnas de secciones.");
                Col = h.Col; Filas = h.Filas;
                foreach (var c in cambios)
                {
                    var f = ReporteSecciones.Buscar(Filas, c.Corredor, c.Seccion) ?? throw new InvalidOperationException("La sección " + c.Corredor + " " + c.Seccion + " ya no tiene una fila única. No se escribió nada.");
                    if (f.Estado != c.Antes) throw new InvalidOperationException("La fila de " + c.Corredor + " " + c.Seccion + " cambió a " + f.Estado + " desde que se leyó. Vuelve a comparar. No se escribió nada.");
                    c.Fila = f.Fila;
                }
                if (Ws.ProtectContents) throw new InvalidOperationException("La hoja " + Ws.Name + " está protegida. No se escribió nada.");
                respaldo = Respaldar();
                var app = Vmx.App;
                app.ScreenUpdating = false;
                try { Columnas(); foreach (var c in cambios) Escribir(c, atendidas.Contains(c)); }
                finally { app.ScreenUpdating = true; }
                h = De(Wb, Ws, true); Col = h.Col; Filas = h.Filas;
            });
            var res = cambios.Count + (cambios.Count == 1 ? " fila escrita." : " filas escritas.") + " Respaldo: " + respaldo + ".";
            var sin = new List<CambioSeccion>();
            res += await Atender(cambios.Where(c => atendidas.Contains(c) && c.Pendiente).ToList(), sin);
            // lo que el dibujo no registró no puede decir Sí en el Excel
            if (sin.Count > 0)
                await Vmx.EnMacro(() => { foreach (var c in sin) ((Excel.Range)Ws.Cells[c.Fila, Col.Atendido]).Value2 = ReporteSecciones.PorAtender; });
            return res;
        }

        /// <summary>sin: recibe las que no quedaron atendidas en su dibujo.</summary>
        static async Task<string> Atender(List<CambioSeccion> l, List<CambioSeccion> sin)
        {
            if (l.Count == 0) return " Guarda el libro.";
            int n = 0; var avisos = new List<string>();
            Abiertos ab;
            try { ab = await Dibujos(); }
            catch (Exception ex) { sin.AddRange(l); return " ⚠ No se marcaron como atendidas en el dibujo: " + ex.Message + " Siguen pendientes. Guarda el libro."; }
            foreach (var g in l.GroupBy(c => c.Dibujo, StringComparer.OrdinalIgnoreCase))
                try
                {
                    if (!ab.Cad.TryGetValue(g.Key, out var cad)) throw new InvalidOperationException("ya no está abierto");
                    var j = await cad.Post("/api/secciones/atender", new
                    {
                        dibujo = g.Key,
                        secciones = g.Select(c => new { app = c.App, seccion = c.Seccion, fecha = c.Fecha, respuesta = c.Respuesta.Length > 0 ? c.Respuesta : "Pasada al reporte" }).ToList(),
                    }, 60);
                    n += j.GetProperty("atendidas").GetInt32();
                    var otras = j.GetProperty("marcadasDespues").EnumerateArray().Concat(j.GetProperty("noEncontradas").EnumerateArray()).Select(x => x.GetString()).ToList();
                    sin.AddRange(g.Where(c => otras.Contains(c.Seccion, StringComparer.OrdinalIgnoreCase)));
                    if (otras.Count > 0) avisos.Add(otras.Count + " marca(s) de " + Path.GetFileName(g.Key) + " cambiaron mientras tanto y siguen pendientes");
                }
                catch (Exception ex) { sin.AddRange(g); avisos.Add(Path.GetFileName(g.Key) + ": " + ex.Message + " Sus marcas siguen pendientes"); }
            return " " + n + (n == 1 ? " marca atendida" : " marcas atendidas") + " en el dibujo." + (avisos.Count > 0 ? " ⚠ " + string.Join(". ", avisos) + "." : "") + " Guarda el libro y los dibujos.";
        }

        /// <summary>Agrega al final las columnas de seguimiento que falten, con el formato del último título.</summary>
        void Columnas()
        {
            int ultima = Col.Ultima;
            int Poner(int actual, string titulo, double ancho)
            {
                if (actual > 0) return actual;
                var modelo = (Excel.Range)Ws.Cells[Col.Titulos, Col.Ultima];
                var c = (Excel.Range)Ws.Cells[Col.Titulos, ++ultima];
                c.Value2 = titulo;
                c.Font.Bold = modelo.Font.Bold; c.Font.Color = modelo.Font.Color; c.Font.Name = modelo.Font.Name; c.Font.Size = modelo.Font.Size;
                if (!(modelo.Interior.Pattern is int p && p == (int)Excel.XlPattern.xlPatternNone)) c.Interior.Color = modelo.Interior.Color;
                c.HorizontalAlignment = modelo.HorizontalAlignment; c.VerticalAlignment = modelo.VerticalAlignment; c.WrapText = true;
                c.ColumnWidth = ancho;
                return ultima;
            }
            Col.Calculado = Poner(Col.Calculado, ColumnasSecciones.TCalculado, 13);
            Col.Comentario = Poner(Col.Comentario, ColumnasSecciones.TComentario, 40);
            Col.Fecha = Poner(Col.Fecha, ColumnasSecciones.TFecha, 16);
            Col.Atendido = Poner(Col.Atendido, ColumnasSecciones.TAtendido, 30);
        }

        void Escribir(CambioSeccion c, bool atendida)
        {
            Excel.Range R(int col) => (Excel.Range)Ws.Cells[c.Fila, col];
            // el apóstrofo evita que un comentario que empieza con = o + se tome como fórmula
            void T(int col, string s) { if (s.Length == 0) R(col).ClearContents(); else R(col).Value2 = "'" + s; }
            if (c.Despues.Length > 0 && c.Despues != c.Antes) R(Col.Estado).Value2 = c.Despues;
            bool quitada = c.Tipo == CambioSeccion.Quitada || c.Fecha.Length == 0;
            T(Col.Calculado, quitada ? "" : c.Calculado);
            T(Col.Comentario, quitada ? "" : c.Comentario);
            if (!quitada && DateTime.TryParse(c.Fecha, CultureInfo.InvariantCulture, DateTimeStyles.None, out var d)) { R(Col.Fecha).NumberFormat = "yyyy-mm-dd hh:mm"; R(Col.Fecha).Value2 = d.ToOADate(); }
            else R(Col.Fecha).ClearContents();
            T(Col.Atendido, quitada ? "" : !atendida ? ReporteSecciones.PorAtender : "Sí" + (c.Respuesta.Length > 0 ? ": " + c.Respuesta : ""));
        }

        /// <summary>Copia del libro como está en pantalla, con lo que falte guardar. Un libro de OneDrive no da una carpeta local: su copia va a Documentos.</summary>
        string Respaldar()
        {
            string dir = null;
            try { dir = Path.GetDirectoryName(Wb.FullName); } catch { }
            if (string.IsNullOrEmpty(dir) || !Directory.Exists(dir)) dir = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
            dir = Path.Combine(dir, "_RESPALDO_antes_vinculos_" + DateTime.Now.ToString("yyyyMMdd"));
            Directory.CreateDirectory(dir);
            var ext = Path.GetExtension(Wb.Name);
            if (ext.Length == 0) ext = ".xlsx";
            var destino = Path.Combine(dir, Path.GetFileNameWithoutExtension(Wb.Name) + "_" + DateTime.Now.ToString("HHmmss") + ext);
            var lv = Vmx.Existente(Wb);
            if (lv != null) lv.Copiando = true;
            try { Wb.SaveCopyAs(destino); } finally { if (lv != null) lv.Copiando = false; }
            if (!File.Exists(destino) || new FileInfo(destino).Length == 0) throw new IOException("No se pudo hacer el respaldo; no se escribió nada.");
            return destino;
        }
    }
}
