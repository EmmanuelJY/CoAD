// Estado de VMT para un libro abierto en Excel: partidas analizadas, reglas, avance, notas y resultados de la última medición.
// El análisis de partidas usa el núcleo de VinculosMetrado sobre una copia del libro (SaveCopyAs), así ve lo que hay en pantalla aunque no esté guardado.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using VinculosMetrado;
using Excel = Microsoft.Office.Interop.Excel;

namespace VinculosMetradoExcel
{
    public sealed class LibroVmt
    {
        public static readonly ClienteCad Cad = new ClienteCad();   // un AutoCAD para todos los libros

        public readonly Excel.Workbook Wb;
        public LibroXl Libro;
        public string Hoja = "";
        public List<PartidaXl> Partidas = new List<PartidaXl>();
        public readonly Dictionary<string, DatoXl> Datos = new Dictionary<string, DatoXl>(StringComparer.OrdinalIgnoreCase);
        public DatosInternos Internos = new DatosInternos();
        public readonly Dictionary<string, ResultadoEval> Resultados = new Dictionary<string, ResultadoEval>(StringComparer.OrdinalIgnoreCase);
        public List<string> Avisos = new List<string>();
        public string Origen;                    // de dónde salieron los datos internos: "libro", "<archivo>.vmt.json" o null
        public string Respaldo;
        Catalogo catalogo;
        JsonElement? contexto;

        public Proyecto Proyecto => Internos.Proyecto;
        public Config Cfg => Proyecto.Config;
        public string Ruta => Wb.FullName as string ?? "";
        public bool Analizado => Libro != null;

        public LibroVmt(Excel.Workbook wb)
        {
            Wb = wb;
            (Internos, Origen) = Almacen.Leer(wb);
        }

        // ======================================================= análisis

        /// <summary>Analiza la hoja indicada (o la activa si tiene partidas, o la primera "M. …").</summary>
        public void Analizar(string hoja = null)
        {
            var perdidos = new List<string>();
            int anclados = 0;
            try { anclados = Anclas.Reanclar(this, perdidos); } catch (Exception ex) { Registro.Log("reanclar: " + ex.Message); }
            if (hoja != null && anclados > 0 && !string.IsNullOrEmpty(Hoja) && !HojaExiste(hoja)) hoja = Hoja;   // la hoja pedida se renombró
            var tmp = Path.Combine(Path.GetTempPath(), "VMX_" + Guid.NewGuid().ToString("N") + Extension());
            try
            {
                Copiando = true;
                try { Wb.SaveCopyAs(tmp); } finally { Copiando = false; }
                Libro = LibroXl.Leer(tmp);
            }
            finally { try { File.Delete(tmp); } catch { } }

            string activa = null;
            try { activa = ((Excel.Worksheet)Wb.ActiveSheet).Name; } catch { }
            if (hoja == null && activa != null && Libro.NombresHojas.Contains(activa) && Analizador.Analizar(Libro.Hoja(activa), Libro).Count > 0) hoja = activa;
            Hoja = hoja ?? (Libro.NombresHojas.Contains(Proyecto.Hoja) ? Proyecto.Hoja : Analizador.HojaPorDefecto(Libro.NombresHojas));
            CargarCatalogo();

            Partidas = Analizador.Analizar(Libro.Hoja(Hoja), Libro);
            Datos.Clear();
            foreach (var d in Partidas.SelectMany(p => p.Datos)) Datos[d.Clave] = d;
            var (_, movidos, huerfanos) = Proyecto.Unir(Datos.Values);
            Avisos = new List<string>();
            foreach (var (c, antes) in movidos) Avisos.Add("La regla de " + antes + " pasó a " + c.Clave + " (se movieron filas).");
            foreach (var c in huerfanos.ToList())
            {
                var d = DatoPorClave(c.Clave, false);
                if (d != null) { Datos[d.Clave] = d; huerfanos.Remove(c); }
            }
            foreach (var c in huerfanos) Avisos.Add("La regla de " + c.Clave + " no encuentra su celda.");
            foreach (var k in perdidos) Avisos.Add("Se borró la celda de " + k + "; su regla o nota queda guardada con la clave anterior.");
            int notas = ReubicarNotasPorHuella(), avances = ReubicarAvancePorCodigo();
            if (anclados > 0) Avisos.Insert(0, anclados + " vínculo(s), nota(s) o avance(s) siguieron a su celda (filas o columnas movidas).");
            Proyecto.Hoja = Hoja;
            Proyecto.Excel = Path.GetFileName(Ruta);
            try { HojaCodigo = ((Excel.Worksheet)Wb.Worksheets[Hoja]).CodeName ?? ""; } catch { HojaCodigo = ""; }
            Resultados.Clear();
            if (movidos.Count > 0 || anclados > 0 || notas > 0 || avances > 0 || perdidos.Count > 0 || Origen != "libro" || Anclas.Faltan(this)) Guardar();
        }

        /// <summary>True mientras se hace la copia temporal para el análisis (no es un guardado del usuario).</summary>
        public bool Copiando;

        /// <summary>Nombre de código de la hoja analizada (no cambia al renombrarla).</summary>
        public string HojaCodigo = "";

        public bool HojaExiste(string nombre)
        {
            try { foreach (Excel.Worksheet ws in Wb.Worksheets) if (string.Equals(ws.Name, nombre, StringComparison.OrdinalIgnoreCase)) return true; } catch { }
            return false;
        }

        /// <summary>Lee las anclas y mueve claves si Excel movió celdas. Si algo cambió, vuelve a analizar la hoja.</summary>
        public int Reanclar()
        {
            if (Internos.Anclas.Count == 0) return 0;
            var perdidos = new List<string>();
            int n = Anclas.Reanclar(this, perdidos);
            if (n == 0 && perdidos.Count == 0) return 0;
            if (Analizado) Analizar(Hoja);     // reanaliza con las claves nuevas y guarda
            else Guardar();
            return n + perdidos.Count;
        }

        /// <summary>Notas sin ancla (libro de otra versión, nombres borrados): se reubican por la huella del dato.</summary>
        int ReubicarNotasPorHuella()
        {
            var conAncla = new HashSet<string>(Internos.Anclas.Values.Where(a => a.Tipo == Anclas.Nota).Select(a => a.Clave), StringComparer.OrdinalIgnoreCase);
            var porHuella = new Dictionary<string, DatoXl>(StringComparer.OrdinalIgnoreCase);
            foreach (var d in Datos.Values) if (!string.IsNullOrEmpty(d.Huella) && !porHuella.ContainsKey(d.Huella)) porHuella[d.Huella] = d;
            int n = 0;
            foreach (var kv in Internos.Notas.ToList())
            {
                var nota = kv.Value;
                if (conAncla.Contains(kv.Key) || string.IsNullOrEmpty(nota.Huella)) continue;
                if (Datos.TryGetValue(kv.Key, out var aqui) && aqui.Huella == nota.Huella) continue;
                if (!porHuella.TryGetValue(nota.Huella, out var d) || Internos.Notas.ContainsKey(d.Clave)) continue;
                Internos.Notas.Remove(kv.Key);
                Internos.Notas[d.Clave] = nota;
                Avisos.Add("La nota de " + kv.Key + " pasó a " + d.Clave + ".");
                n++;
            }
            return n;
        }

        /// <summary>Avance cuya partida ya no empieza en la misma fila: se busca la partida por su código (si es única).</summary>
        int ReubicarAvancePorCodigo()
        {
            var validas = new HashSet<string>(Partidas.Select(p => ClaveAvance(p, Hoja)), StringComparer.OrdinalIgnoreCase);
            int n = 0;
            foreach (var kv in Internos.Avance.ToList())
            {
                if (validas.Contains(kv.Key)) continue;
                var partes = kv.Key.Split('|');
                if (partes.Length < 3) continue;
                var hoja = string.Join("|", partes.Take(partes.Length - 2));
                var codigo = partes[partes.Length - 2];
                if (!string.Equals(hoja, Hoja, StringComparison.OrdinalIgnoreCase)) continue;
                var ps = Partidas.Where(p => string.Equals(p.Codigo, codigo, StringComparison.OrdinalIgnoreCase)).ToList();
                if (ps.Count != 1) continue;
                var nueva = ClaveAvance(ps[0], Hoja);
                if (Internos.Avance.ContainsKey(nueva)) continue;
                Internos.Avance.Remove(kv.Key);
                Internos.Avance[nueva] = kv.Value;
                n++;
            }
            return n;
        }

        string Extension()
        {
            var e = Path.GetExtension(Ruta);
            return string.IsNullOrEmpty(e) ? ".xlsx" : e;
        }

        void CargarCatalogo()
        {
            catalogo = null;
            var dirs = new[] { Path.GetDirectoryName(typeof(LibroVmt).Assembly.Location), Path.GetDirectoryName(Ruta) };
            foreach (var d in dirs.Where(x => !string.IsNullOrEmpty(x)))
            {
                var r = Path.Combine(d, "NomCapas_catalogo.csv");
                if (File.Exists(r)) { try { catalogo = Catalogo.LeerArchivo(r); break; } catch { } }
            }
        }

        /// <summary>Guarda reglas, avance y notas dentro del libro.</summary>
        public void Guardar()
        {
            if (Cad.Conectado && Cad.Dibujo.Length > 0) Proyecto.Dwg = Path.GetFileName(Cad.Dibujo);
            try { Anclas.Sincronizar(this); } catch (Exception ex) { Registro.Log("anclas: " + ex.Message); }
            Almacen.Escribir(Wb, Internos);
            Origen = "libro";
        }

        // ======================================================= celdas

        static readonly Regex ReCelda = new Regex(@"^(?:(.+)!)?\$?([A-Za-z]{1,3})\$?(\d+)(?:\.(\d+))?$");

        public DatoXl DatoPorClave(string clave, bool crear = true)
        {
            if (string.IsNullOrWhiteSpace(clave) || Libro == null) return null;
            clave = clave.Trim();
            if (Datos.TryGetValue(clave, out var d)) return d;
            if (Datos.TryGetValue(Hoja + "!" + clave, out d)) return d;
            var m = ReCelda.Match(clave);
            if (!m.Success) return null;
            var hoja = m.Groups[1].Success ? m.Groups[1].Value.Trim('\'') : Hoja;
            if (!string.Equals(hoja, Hoja, StringComparison.OrdinalIgnoreCase)) return null;
            RefXl.Parse(m.Groups[2].Value + m.Groups[3].Value, out int f, out int c);
            int sub = m.Groups[4].Success ? int.Parse(m.Groups[4].Value, CultureInfo.InvariantCulture) : 0;
            d = Analizador.DatoLibre(Libro.Hoja(Hoja), f, c, Partidas, sub);
            if (crear) Datos[d.Clave] = d;
            return d;
        }

        /// <summary>Datos de una celda de la hoja (varios si la fórmula tiene varios números).</summary>
        public List<DatoXl> DatosEn(int fila, int col) =>
            Datos.Values.Where(d => d.Fila == fila && d.Col == col).OrderBy(d => d.Sub).ToList();

        public PartidaXl PartidaDe(int fila) => Partidas.FirstOrDefault(p => fila >= p.FilaIni && fila <= p.FilaFin);

        public IEnumerable<DatoXl> DatosDe(PartidaXl p) =>
            Datos.Values.Where(d => d.Partida == p).OrderBy(d => d.Fila).ThenBy(d => d.Col).ThenBy(d => d.Sub);

        public CeldaProyecto Celda(DatoXl d) => d == null ? null : Proyecto.Celda(d.Clave);

        public EstadoDato Estado(DatoXl d)
        {
            var c = Celda(d);
            Resultados.TryGetValue(d.Clave, out var r);
            if (c != null && r == null) return c.Regla.Estado == EstadoRegla.Propuesta ? EstadoDato.Propuesta : EstadoDato.SinObjetos;
            return Comparar.Estado(d.Valor, r?.Valor, c?.Regla, Cfg);
        }

        /// <summary>Vuelve a leer del Excel abierto los valores de los datos (el usuario pudo cambiarlos después del análisis).</summary>
        public void RefrescarValores(IEnumerable<DatoXl> datos)
        {
            Excel.Worksheet ws;
            try { ws = (Excel.Worksheet)Wb.Worksheets[Hoja]; } catch { return; }
            foreach (var d in datos)
            {
                try
                {
                    var celda = (Excel.Range)ws.Cells[d.Fila, d.Col];
                    if (d.Sub > 0)
                    {
                        var lits = Analizador.Literales(celda.Formula as string ?? "");
                        if (lits != null && d.Sub <= lits.Count) d.Valor = lits[d.Sub - 1];
                    }
                    else if (celda.Value2 is double v) d.Valor = v;
                }
                catch { }
            }
        }

        // ======================================================= avance y notas

        public static string ClaveAvance(PartidaXl p, string hoja) => hoja + "|" + p.Codigo + "|" + p.FilaIni;

        public AvancePartida Avance(PartidaXl p)
        {
            Internos.Avance.TryGetValue(ClaveAvance(p, Hoja), out var a);
            return a;
        }

        public void PonerAvance(PartidaXl p, string estado, string nota = null)
        {
            var a = Avance(p) ?? new AvancePartida();
            a.Estado = estado; a.Fecha = DateTime.Now;
            if (nota != null) a.Nota = nota;
            Internos.Avance[ClaveAvance(p, Hoja)] = a;
            Guardar();
        }

        /// <summary>Avance calculado: datos con regla, confirmadas y que coinciden con el dibujo.</summary>
        public (int datos, int conRegla, int confirmadas, int ok) Progreso(PartidaXl p)
        {
            var ds = DatosDe(p).ToList();
            int conR = 0, conf = 0, ok = 0;
            foreach (var d in ds)
            {
                var c = Celda(d);
                if (c == null) continue;
                conR++;
                if (c.Regla.Estado == EstadoRegla.Confirmada) conf++;
                if (Estado(d) == EstadoDato.Ok) ok++;
            }
            return (ds.Count, conR, conf, ok);
        }

        public NotaVmt Nota(string clave) => Internos.Notas.TryGetValue(clave, out var n) ? n : null;

        /// <summary>Con texto agrega una entrada nueva al historial de la celda; con texto vacío borra todas sus notas.</summary>
        public void PonerNota(string clave, string texto, string autor = null)
        {
            if (string.IsNullOrWhiteSpace(texto)) { Internos.Notas.Remove(clave); Guardar(); }
            else AgregarNota(clave, null, TiposNota.Observacion, texto, autor);
        }

        NotaVmt NotaParaEscribir(string clave)
        {
            if (!Internos.Notas.TryGetValue(clave, out var n))
            {
                string huella = null;
                if (Datos.TryGetValue(clave, out var d)) huella = d.Huella;
                n = new NotaVmt { Huella = huella };
                Internos.Notas[clave] = n;
            }
            return n;
        }

        public EntradaNota AgregarNota(string clave, string titulo, string tipo, string texto, string autor = null, double? valor = null, bool guardar = true)
        {
            var e = NotaParaEscribir(clave).Agregar(titulo, tipo, texto, autor ?? Environment.UserName, valor);
            if (guardar) Guardar();
            return e;
        }

        /// <summary>Cambia una entrada (título, tipo, texto, resuelta). Devuelve false si ya no existe.</summary>
        public bool CambiarEntrada(string clave, string id, string titulo, string tipo, string texto, bool resuelta)
        {
            var n = Nota(clave);
            var e = n?.Entrada(id);
            if (e == null) return false;
            e.Texto = (texto ?? "").Trim();
            e.Titulo = EntradaNota.TituloDe(titulo, e.Texto);
            if (!string.IsNullOrEmpty(tipo)) e.Tipo = tipo;
            e.Resuelta = resuelta;
            n.Resumir();
            Guardar();
            return true;
        }

        public bool BorrarEntrada(string clave, string id)
        {
            var n = Nota(clave);
            if (n == null || !n.Quitar(id)) return false;
            if (n.Entradas.Count == 0) Internos.Notas.Remove(clave);
            Guardar();
            return true;
        }

        /// <summary>Notas por partida de la hoja analizada: (entradas, pendientes sin resolver). Una sola pasada.</summary>
        public Dictionary<PartidaXl, (int entradas, int pendientes)> NotasPorPartida()
        {
            var r = new Dictionary<PartidaXl, (int, int)>();
            foreach (var kv in Internos.Notas)
            {
                if (!ParteDeClave(kv.Key, out var hoja, out int fila, out _) || !string.Equals(hoja, Hoja, StringComparison.OrdinalIgnoreCase)) continue;
                var p = PartidaDe(fila);
                if (p == null) continue;
                r.TryGetValue(p, out var a);
                r[p] = (a.Item1 + kv.Value.Entradas.Count, a.Item2 + kv.Value.Pendientes);
            }
            return r;
        }

        /// <summary>Claves de notas de la hoja analizada que caen en las filas de una partida (null = toda la hoja).</summary>
        public List<(string clave, NotaVmt nota)> NotasDe(PartidaXl p)
        {
            var r = new List<(string, NotaVmt)>();
            foreach (var kv in Internos.Notas)
            {
                if (!ParteDeClave(kv.Key, out var hoja, out int fila, out _) || !string.Equals(hoja, Hoja, StringComparison.OrdinalIgnoreCase)) continue;
                if (p == null || (fila >= p.FilaIni && fila <= p.FilaFin)) r.Add((kv.Key, kv.Value));
            }
            return r;
        }

        static readonly Regex ReClaveNota = new Regex(@"^(.+)!\$?([A-Za-z]{1,3})\$?(\d+)(?:\.(\d+))?$");

        public static bool ParteDeClave(string clave, out string hoja, out int fila, out int col)
        {
            hoja = null; fila = col = 0;
            var m = ReClaveNota.Match(clave ?? "");
            if (!m.Success) return false;
            hoja = m.Groups[1].Value.Trim('\'');
            RefXl.Parse(m.Groups[2].Value + m.Groups[3].Value, out fila, out col);
            return fila > 0;
        }

        /// <summary>Resumen de todas las partidas en una sola pasada por los datos (no una consulta por partida).</summary>
        public Dictionary<PartidaXl, (int datos, int conRegla, int confirmadas, int ok, int difieren)> ResumenPartidas()
        {
            var r = new Dictionary<PartidaXl, (int, int, int, int, int)>();
            foreach (var d in Datos.Values)
            {
                if (d.Partida == null) continue;
                r.TryGetValue(d.Partida, out var a);
                int conR = 0, conf = 0, ok = 0, dif = 0;
                var c = Celda(d);
                if (c != null)
                {
                    conR = 1;
                    if (c.Regla.Estado == EstadoRegla.Confirmada) conf = 1;
                    var e = Estado(d);
                    if (e == EstadoDato.Ok) ok = 1; else if (e == EstadoDato.Difiere) dif = 1;
                }
                r[d.Partida] = (a.Item1 + 1, a.Item2 + conR, a.Item3 + conf, a.Item4 + ok, a.Item5 + dif);
            }
            return r;
        }

        // ======================================================= reglas y medición

        public void PonerRegla(DatoXl d, Regla r)
        {
            r.Fecha = DateTime.Now;
            Proyecto.Poner(d, r);
            Resultados.Remove(d.Clave);
            Guardar();
        }

        public bool QuitarRegla(DatoXl d)
        {
            bool ok = Proyecto.Quitar(d.Clave);
            Resultados.Remove(d.Clave);
            if (ok) Guardar();
            return ok;
        }

        public int Confirmar(IEnumerable<DatoXl> datos)
        {
            int n = 0;
            foreach (var d in datos)
            {
                var c = Celda(d);
                if (c == null || c.Regla.Estado == EstadoRegla.Confirmada) continue;
                c.Regla.Estado = EstadoRegla.Confirmada;
                n++;
            }
            if (n > 0) Guardar();
            return n;
        }

        public async Task<int> Evaluar(IEnumerable<DatoXl> datos, bool detalle = false, int segundos = 0)
        {
            if (!Cad.Conectado) throw new InvalidOperationException("No hay conexión con AutoCAD / Civil 3D. Pulsa Conectar en la cinta.");
            var lista = datos.Select(d => (d, c: Celda(d))).Where(x => x.c != null).ToList();
            if (lista.Count == 0) return 0;
            var res = await Cad.Evaluar(lista.Select(x => (x.d.Clave, x.c.Regla, x.d.MedidaSugerida)), Cfg, detalle, segundos);
            foreach (var r in res)
            {
                Resultados[r.Clave] = r;
                var c = Proyecto.Celda(r.Clave);
                if (c != null) c.UltimoValor = r.Valor;
            }
            return res.Count;
        }

        public async Task<int> Proponer(IEnumerable<DatoXl> datos, bool reemplazar = false)
        {
            if (!Cad.Conectado) throw new InvalidOperationException("No hay conexión con AutoCAD / Civil 3D.");
            if (contexto == null) contexto = await Cad.Contexto();
            var ctx = contexto.Value;
            var capas = ctx.GetProperty("basico").GetProperty("capas").EnumerateArray().Select(x => x.GetProperty("nombre").GetString()).ToList();
            var bloques = ctx.GetProperty("basico").GetProperty("bloques").EnumerateArray().Select(x => x.GetString()).ToList();
            var textos = ctx.GetProperty("textos").EnumerateArray().Select(x => x.GetString()).ToList();
            int n = 0;
            foreach (var d in datos.ToList())
            {
                var c = Celda(d);
                if (c != null && (!reemplazar || c.Regla.Estado == EstadoRegla.Confirmada)) continue;
                Proyecto.Poner(d, Motor.Proponer(d, catalogo, capas, bloques, textos));
                Resultados.Remove(d.Clave);
                n++;
            }
            if (n > 0) Guardar();
            return n;
        }

        public void OlvidarContexto() => contexto = null;

        public List<DatoXl> CeldasDeObjeto(string handle) =>
            Resultados.Values.Where(r => r.Handles.Contains(handle, StringComparer.OrdinalIgnoreCase))
                             .Select(r => DatoPorClave(r.Clave, false)).Where(d => d != null).Distinct().ToList();

        // ======================================================= escribir

        /// <summary>Escribe el valor medido en la celda (o el número dentro de la fórmula), con respaldo del archivo antes de la primera escritura.</summary>
        public int EscribirMedidos(IEnumerable<DatoXl> datos, bool soloConfirmadas, bool pintar)
        {
            var plan = new List<(DatoXl d, double v, ResultadoEval r)>();
            foreach (var d in datos)
            {
                var c = Celda(d);
                if (c == null || (soloConfirmadas && c.Regla.Estado != EstadoRegla.Confirmada)) continue;
                if (!Resultados.TryGetValue(d.Clave, out var r) || r.Valor == null) continue;
                if (Math.Abs(r.Valor.Value - d.Valor) < 1e-9) continue;
                plan.Add((d, r.Valor.Value, r));
            }
            if (plan.Count == 0) return 0;
            if (Respaldo == null && File.Exists(Ruta)) Respaldo = Respaldar(Ruta);
            var ws = (Excel.Worksheet)Wb.Worksheets[Hoja];
            foreach (var (d, v, r) in plan)
            {
                var celda = (Excel.Range)ws.Cells[d.Fila, d.Col];
                string formula = (bool)celda.HasFormula ? celda.Formula as string : null;
                if (d.Sub > 0 && formula != null) celda.Formula = ReemplazarLiteral(formula, d.Sub, v);
                else celda.Value2 = v;
                var anterior = d.Valor;
                d.Valor = v;
                if (pintar) celda.Interior.Color = 221 + 235 * 256 + 247 * 65536;
                var c = Celda(d);
                if (c != null) c.Escrito = DateTime.Now;
                var nota = "Valor escrito: " + anterior.ToString("0.###", CultureInfo.CurrentCulture) + " → **" +
                           v.ToString("0.###", CultureInfo.CurrentCulture) + "**\n\nDibujo: " + Path.GetFileName(Cad.Dibujo) + " · " + r.Objetos + " objeto(s)";
                AgregarNota(d.Clave, "Medido en el dibujo: " + v.ToString("0.###", CultureInfo.CurrentCulture), TiposNota.Medicion, nota, "VMT", v, false);
            }
            Guardar();
            return plan.Count;
        }

        /// <summary>Copia idéntica del archivo en "_RESPALDO_antes_vinculos_AAAAMMDD", verificada por hash (directiva de metrados).</summary>
        static string Respaldar(string excel)
        {
            var dir = Path.Combine(Path.GetDirectoryName(excel) ?? "", "_RESPALDO_antes_vinculos_" + DateTime.Now.ToString("yyyyMMdd"));
            Directory.CreateDirectory(dir);
            var baseN = Path.GetFileNameWithoutExtension(excel);
            var ext = Path.GetExtension(excel);
            string destino = Path.Combine(dir, baseN + ext);
            for (int i = 2; File.Exists(destino); i++) destino = Path.Combine(dir, baseN + "_" + i + ext);
            using (var src = new FileStream(excel, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            using (var dst = new FileStream(destino, FileMode.CreateNew)) src.CopyTo(dst);
            byte[] H(string r) { using (var fs = new FileStream(r, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete)) using (var sha = System.Security.Cryptography.SHA256.Create()) return sha.ComputeHash(fs); }
            if (!H(excel).AsSpan().SequenceEqual(H(destino))) { File.Delete(destino); throw new IOException("El respaldo no quedó idéntico; no se escribió nada."); }
            return destino;
        }

        /// <summary>Cambia el n-ésimo número escrito de una fórmula (=AVERAGE(7.36,6.94) → =AVERAGE(7.36,7.02)).</summary>
        public static string ReemplazarLiteral(string formula, int n, double valor)
        {
            int k = 0;
            var v = valor.ToString("0.####", CultureInfo.InvariantCulture);
            var lits = Analizador.Literales(formula);
            if (lits == null || n < 1 || n > lits.Count) return formula;
            return Regex.Replace(formula, @"(?<![A-Za-z_$\d.])\d+(?:\.\d+)?(?:[eE][+-]?\d+)?", m =>
            {
                if (!double.TryParse(m.Value, NumberStyles.Float, CultureInfo.InvariantCulture, out double x)) return m.Value;
                if (k < lits.Count && Math.Abs(Math.Abs(lits[k]) - x) < 1e-12) { k++; return k == n ? v : m.Value; }
                return m.Value;
            });
        }

        public string InformeCsv()
        {
            var filas = Partidas.SelectMany(DatosDe).Select(d =>
            {
                Resultados.TryGetValue(d.Clave, out var r);
                return new FilaInforme { Dato = d, Celda = Celda(d), Medido = r?.Valor, Estado = Estado(d), Objetos = r?.Objetos ?? 0, Capas = r == null ? "" : string.Join(" ", r.Capas) };
            });
            return Informe.Csv(filas, Ruta, Cad.Dibujo);
        }
    }
}
