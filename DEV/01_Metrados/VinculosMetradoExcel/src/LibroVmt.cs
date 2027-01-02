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
            try { MigrarRevision(); } catch (Exception ex) { Registro.Log("migrar revisión: " + ex); }
        }

        /// <summary>Cambios de la revisión de este libro hechos al abrirlo y aún no guardados (solo en memoria).</summary>
        public int CambiosMigracion;

        /// <summary>
        /// Pasa los datos de versiones anteriores a la 0.8.0, solo en memoria (se guardan con el siguiente cambio):
        /// estados de la paleta antigua a estados de celda, comentarios de la revisión a notas, un solo estado por celda en
        /// todos los grupos y celdas de los grupos que reúnen a otros. Se puede repetir sin duplicar nada.
        /// </summary>
        public int MigrarRevision()
        {
            int n = RevisionCeldas.MigrarTodo(Internos.GruposRevision);
            n += ComentariosANotas();
            n += RevisionCeldas.Unificar(Internos.GruposRevision);
            n += RevisionCeldas.Expandir(Internos.GruposRevision);
            CambiosMigracion += n;
            return n;
        }

        /// <summary>Los comentarios de la revisión pasan a ser notas de la celda (si no hay ya una con el mismo texto o título).</summary>
        int ComentariosANotas()
        {
            int n = 0;
            foreach (var it in Internos.GruposRevision.SelectMany(g => g.Items))
            {
                var com = (it.Comentario ?? "").Trim();
                if (com.Length == 0) continue;
                var ya = NotasDeCelda(VentanaRevision.ClaveBase(it.Id)).Any(x => (x.e.Texto ?? "").Trim() == com || (x.e.Titulo ?? "").Trim() == com);
                if (!ya)
                {
                    var e = NotaParaEscribir(it.Id).Agregar(null, TiposNota.Observacion, com, string.IsNullOrEmpty(it.Autor) ? Environment.UserName : it.Autor);
                    if (it.Fecha.HasValue) e.Fecha = it.Fecha.Value;
                    e.EstadoCelda = EstadoCelda.Visible(it);
                    n++;
                }
                it.Comentario = "";
            }
            return n;
        }

        /// <summary>Propiedades de las notas del libro (las de siempre si el libro no tiene otras).</summary>
        public List<DefPropiedad> EsquemaNotas
        {
            get
            {
                if (Internos.PropiedadesNotas == null) return Internos.PropiedadesNotas = DefPropiedad.PorDefecto();
                // las propiedades retiradas en 0.8.1 salen del esquema si ninguna nota las tiene escritas
                Internos.PropiedadesNotas.RemoveAll(d => DefPropiedad.Retiradas.Contains(d.Nombre)
                    && !TodasLasNotas().Any(e => e.Propiedad(d.Nombre).Length > 0));
                return Internos.PropiedadesNotas;
            }
        }

        /// <summary>Todas las entradas de notas del libro.</summary>
        public IEnumerable<EntradaNota> TodasLasNotas() => Internos.Notas.Values.SelectMany(n => n.Entradas);

        /// <summary>Texto de las notas de una celda (títulos, textos y propiedades) para buscar.</summary>
        public string TextoNotas(string claveBase) =>
            string.Join(" ", NotasDeCelda(claveBase).Select(x => x.e.Titulo + " " + x.e.Texto + " " + x.e.Tipo + " " + string.Join(" ", (x.e.Propiedades ?? new Dictionary<string, string>()).Values)));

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
                bool delDisco = false;
                Copiando = true;
                try { if (!(delDisco = CopiarDelDisco(tmp))) Wb.SaveCopyAs(tmp); } finally { Copiando = false; }
                try
                {
                    Libro = LibroXl.Leer(tmp);
                    // Excel da por guardado un libro escrito por otro programa sin los valores de sus fórmulas: en el disco no están
                    if (delDisco && new[] { hoja, Proyecto.Hoja, ((dynamic)Wb.ActiveSheet).Name as string }.Any(x => x != null && Libro.NombresHojas.Contains(x) && Libro.Hoja(x).SinValor > 0))
                        throw new InvalidDataException("hay fórmulas sin su valor guardado");
                }
                catch (Exception ex) when (delDisco)
                {
                    Registro.Log("copia del disco no usada: " + ex.Message);
                    File.Delete(tmp);
                    Copiando = true;
                    try { Wb.SaveCopyAs(tmp); } finally { Copiando = false; }
                    Libro = LibroXl.Leer(tmp);
                }
            }
            finally { try { File.Delete(tmp); } catch { } }

            var perfil = PerfilesMetrado.PorId(Internos.PerfilId);
            string activa = null;
            try { activa = ((Excel.Worksheet)Wb.ActiveSheet).Name; } catch { }
            if (hoja == null && activa != null && Libro.NombresHojas.Contains(activa) && Analizador.Analizar(Libro.Hoja(activa), Libro, perfil, Internos.PartidasManuales).Count > 0) hoja = activa;
            Hoja = hoja ?? (Libro.NombresHojas.Contains(Proyecto.Hoja) ? Proyecto.Hoja : Analizador.HojaPorDefecto(Libro.NombresHojas));
            CargarCatalogo();

            Partidas = Analizador.Analizar(Libro.Hoja(Hoja), Libro, perfil, Internos.PartidasManuales);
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

        /// <summary>
        /// Recién abierto y sin cambios, el archivo del disco es igual a lo que hay en Excel: copiarlo es mucho más rápido que SaveCopyAs.
        /// En cualquier otro caso (cambios sin guardar, ruta web, archivo que no se puede leer) devuelve false.
        /// </summary>
        bool CopiarDelDisco(string destino)
        {
            try
            {
                if (Libro != null || !Wb.Saved || !Path.IsPathRooted(Ruta) || !File.Exists(Ruta)) return false;
                using (var de = new FileStream(Ruta, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                using (var a = new FileStream(destino, FileMode.Create, FileAccess.Write)) de.CopyTo(a);
                return true;
            }
            catch (Exception ex) { Registro.Log("copia del disco: " + ex.Message); return false; }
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
            if (!Internos.HayAnclas) return 0;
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
            // el DWG del proyecto solo se fija la primera vez; si después hay otro abierto, lo decide el usuario (UsarDibujoActual)
            if (Cad.Conectado && Cad.Dibujo.Length > 0 && string.IsNullOrEmpty(Proyecto.Dwg)) Proyecto.Dwg = Path.GetFileName(Cad.Dibujo);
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

        /// <summary>Código de la partida para mostrar; si el código se repite en la hoja, lleva su número de aparición: «501.A (2)».</summary>
        public string EtiquetaPartida(PartidaXl p)
        {
            if (p == null) return "";
            var mismas = Partidas.Where(x => string.Equals(x.Codigo, p.Codigo, StringComparison.OrdinalIgnoreCase)).OrderBy(x => x.FilaIni).ToList();
            return mismas.Count < 2 ? p.Codigo : p.Codigo + " (" + (mismas.IndexOf(p) + 1) + ")";
        }

        // ------------------------------------------------------------ revisión por partida
        // Una revisión es de una sola celda; los grupos de revisión reúnen celdas sin exclusividad y no dependen de las partidas.
        // El avance de una partida sale de las celdas que están dentro de SU rango de filas, aunque otra partida tenga el mismo código.

        /// <summary>Un ítem por celda en revisión (el estado es uno solo aunque la celda esté en varios grupos).</summary>
        public List<ItemRevision> ItemsRevision() =>
            Internos.GruposRevision.SelectMany(g => g.Items)
                .GroupBy(i => i.Id, StringComparer.OrdinalIgnoreCase)
                .Select(g => g.OrderByDescending(i => i.Fecha ?? DateTime.MinValue).First()).ToList();

        /// <summary>Partida (por rango de filas en la hoja analizada) de una celda en revisión; null si está fuera de todas.</summary>
        public PartidaXl PartidaDeItem(ItemRevision it) =>
            it != null && Analizado && ParteDeClave(it.Id, out var h, out var fila, out _) && string.Equals(h, Hoja, StringComparison.OrdinalIgnoreCase) ? PartidaDe(fila) : null;

        /// <summary>Celdas en revisión de cada partida según su rango (cada aparición de un código repetido va aparte).</summary>
        public Dictionary<PartidaXl, List<ItemRevision>> RevisionPorPartida()
        {
            var r = new Dictionary<PartidaXl, List<ItemRevision>>();
            if (!Analizado) return r;
            foreach (var it in ItemsRevision())
            {
                var p = PartidaDeItem(it);
                if (p == null) continue;
                if (!r.TryGetValue(p, out var l)) r[p] = l = new List<ItemRevision>();
                l.Add(it);
            }
            return r;
        }

        public List<ItemRevision> RevisionDe(PartidaXl p) =>
            p == null ? new List<ItemRevision>() : ItemsRevision().Where(it => PartidaDeItem(it) == p).ToList();

        /// <summary>Partidas que tienen celdas en un grupo de revisión, en el orden de la hoja.</summary>
        public List<PartidaXl> PartidasDe(GrupoRevision g) =>
            g == null || !Analizado ? new List<PartidaXl>()
            : g.Items.Select(PartidaDeItem).Where(p => p != null).Distinct().OrderBy(p => p.FilaIni).ToList();

        public IEnumerable<DatoXl> DatosDe(PartidaXl p) =>
            Datos.Values.Where(d => d.Partida == p).OrderBy(d => d.Fila).ThenBy(d => d.Col).ThenBy(d => d.Sub);

        public CeldaProyecto Celda(DatoXl d) => d == null ? null : Proyecto.Celda(d.Clave);

        public EstadoDato Estado(DatoXl d)
        {
            var c = Celda(d);
            Resultados.TryGetValue(d.Clave, out var r);
            if (c != null && r == null) return EstadoDato.SinObjetos;
            return Comparacion(d.Valor, r?.Valor, c?.Regla, Cfg);
        }

        /// <summary>Como Comparar.Estado, sin «Propuesta»: desde 0.8.1 no hay reglas por confirmar y solo cuenta si el dibujo coincide.</summary>
        public static EstadoDato Comparacion(double excel, double? medido, Regla r, Config cfg)
        {
            if (r == null) return EstadoDato.SinRegla;
            if (medido == null) return EstadoDato.SinObjetos;
            if (r.Referencia) return EstadoDato.Ok;
            return Math.Abs(medido.Value - excel) <= cfg.Tolerancia(excel) ? EstadoDato.Ok : EstadoDato.Difiere;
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
                        var lits = Analizador.Literales(celda.Formula as string ?? "", true);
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

        /// <summary>Agrega una nota completa (con propiedades) y guarda. estadoCelda: estado de la revisión en ese momento.</summary>
        public EntradaNota AgregarNota(string clave, BorradorNota b, double? valor, string estadoCelda, bool guardar = true)
        {
            var e = NotaParaEscribir(clave).Agregar(b.Titulo, b.Tipo, b.Texto, Environment.UserName, valor);
            b.Aplicar(e);
            e.EstadoCelda = string.IsNullOrEmpty(estadoCelda) ? null : estadoCelda;
            Nota(clave)?.Resumir();
            if (guardar) Guardar();
            return e;
        }

        /// <summary>Cambia título, categoría, texto y propiedades de una entrada. Devuelve false si ya no existe.</summary>
        public bool CambiarEntrada(string clave, string id, BorradorNota b)
        {
            var n = Nota(clave);
            var e = n?.Entrada(id);
            if (e == null) return false;
            b.Aplicar(e);
            n.Resumir();
            Guardar();
            return true;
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

        /// <summary>Notas de una celda y de sus números (F350, F350.1, F350.2…), de la más reciente a la más antigua.</summary>
        public List<(string clave, EntradaNota e)> NotasDeCelda(string claveBase) =>
            Internos.Notas.Where(kv => string.Equals(VentanaRevision.ClaveBase(kv.Key), claveBase, StringComparison.OrdinalIgnoreCase))
                    .SelectMany(kv => kv.Value.Entradas.Select(e => (kv.Key, e))).OrderByDescending(x => x.e.Fecha).ToList();

        /// <summary>Da por resueltas las notas abiertas de la celda. Devuelve cuántas. No guarda: lo hace quien llama.</summary>
        public int ResolverNotas(string claveBase)
        {
            var l = NotasDeCelda(claveBase).Where(x => x.e.PorResolver).ToList();
            foreach (var (_, e) in l) e.Resuelta = true;
            return l.Count;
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

        public async Task<int> Evaluar(IEnumerable<DatoXl> datos, bool detalle = false, int segundos = 0, bool guardar = true)
        {
            if (!Cad.Conectado) throw new InvalidOperationException("No hay conexión con AutoCAD / Civil 3D. Pulsa Conectar en la cinta.");
            var lista = datos.Select(d => (d, c: Celda(d))).Where(x => x.c != null).ToList();
            if (lista.Count == 0) return 0;
            await Cad.Vivo();          // dibujo activo al día: decide si es el del libro
            var dwgActivo = Path.GetFileName(Cad.Dibujo ?? "");
            var abiertos = await Cad.Dibujos();

            // Agrupar por dibujo fuente efectivo (soporte Multi-DWG)
            var grupos = lista.GroupBy(x =>
            {
                var rDwg = x.c.Regla?.Dwg;
                if (string.IsNullOrWhiteSpace(rDwg)) return "";
                return Proyecto.DwgEfectivo(x.c);
            }, StringComparer.OrdinalIgnoreCase).ToList();

            int total = 0;
            bool cambio = false;
            foreach (var g in grupos)
            {
                var dwgGrupo = g.Key;
                string paramDibujo = null;
                bool mismo;
                string dwgParaFicha;

                if (string.IsNullOrEmpty(dwgGrupo))
                {
                    mismo = DwgCoincide;
                    ComprobarActivo(abiertos);
                    if (abiertos.Count > 0 && Cad.Dibujo.Length > 0) paramDibujo = Cad.Dibujo;   // aunque el usuario cambie de dibujo mientras se mide
                    if (detalle && mismo) cambio |= RecordarRuta(dwgActivo);
                    dwgParaFicha = dwgActivo;
                }
                else
                {
                    var abierto = AbiertoDelLibro(abiertos, dwgGrupo);
                    if (abierto == null) continue;   // ese DWG secundario no está abierto ahora; no sobrescribe lo guardado
                    paramDibujo = abierto.Ruta;
                    mismo = true;
                    dwgParaFicha = abierto.Nombre;
                }

                var cfgEval = CfgDe(dwgGrupo);

                var claves = g.Select(x => (x.d.Clave, x.c)).ToList();
                var res = await Cad.Evaluar(g.Select(x => (x.d.Clave, x.c.Regla, x.d.MedidaSugerida)), cfgEval, detalle, segundos, paramDibujo);
                total += res.Count;
                if (detalle) await LeerPropios(res, cfgEval, segundos, paramDibujo);
                // por la celda que se pidió, no por su clave: mientras AutoCAD medía pudieron insertarse filas y la clave ser ya de otra
                var pedidas = new Dictionary<string, CeldaProyecto>(StringComparer.OrdinalIgnoreCase);
                foreach (var (clave, x) in claves) pedidas[clave] = x;
                foreach (var r in res)
                {
                    if (!pedidas.TryGetValue(r.Clave, out var c) || !Proyecto.Celdas.Contains(c)) continue;
                    r.Clave = c.Clave;
                    r.OtroDibujo = !mismo;
                    Resultados[r.Clave] = r;
                    if (!mismo) continue;
                    c.UltimoValor = r.Valor;
                    if (r.Detalle != null)
                    {
                        cambio |= c.ActualizarFichas(r.Detalle.Select(FichaDe), r.Handles.Concat(c.Regla.Handles ?? new List<string>()).ToList(), dwgParaFicha);
                        if (r.Lecturas != null)
                            foreach (var o in r.Detalle.Select(FichaDe))
                            {
                                var f = c.Ficha(o.Handle);
                                double? v = r.Lecturas.TryGetValue(o.Handle, out var x) ? x : (double?)null;
                                if (f == null || ObjetoVinculado.Igual(f.Lectura, v)) continue;
                                f.Lectura = v; cambio = true;
                            }
                    }
                }
            }
            // al recorrer celdas lo leído queda en memoria y se escribe al guardar el libro (AntesDeGuardar)
            if (cambio && guardar) { try { Guardar(); } catch (Exception ex) { Registro.Log("guardar fichas: " + ex.Message); } }
            return total;
        }

        /// <summary>
        /// Objetos a los que la medida de la regla no les da valor (una cota en una celda «Automática» de longitud, por ejemplo): se lee su valor propio
        /// para mostrarlo en el panel. No cambia el valor medido de la celda. Si falla, la medición sigue igual.
        /// </summary>
        async Task LeerPropios(List<ResultadoEval> res, Config cfg, int segundos, string dibujo)
        {
            try
            {
                var faltan = new Dictionary<string, (string clase, string texto)>(StringComparer.OrdinalIgnoreCase);
                foreach (var r in res)
                {
                    if (r.Detalle == null) continue;
                    r.Lecturas = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
                    foreach (var o in r.Detalle)
                    {
                        var f = FichaDe(o);
                        if (f.Medida != null || f.Handle.Length == 0) continue;
                        var clase = o.TryGetProperty("Clase", out var jc) && jc.ValueKind == JsonValueKind.String && jc.GetString().Length > 0 ? jc.GetString()
                                  : o.TryGetProperty("Tipo", out var jt) && jt.ValueKind == JsonValueKind.String ? jt.GetString() : "";
                        faltan[f.Handle] = (clase, f.Texto);
                    }
                }
                var pedidos = new List<(string, Regla, Medida)>();
                foreach (var g in faltan.GroupBy(x => LecturaPropia.MedidaDe(x.Value.clase)).Where(g => g.Key != Medida.Conteo))
                {
                    var hs = g.Select(x => x.Key).ToList();
                    for (int i = 0; i < hs.Count; i += 200)      // el conector detalla hasta 200 objetos por regla
                        pedidos.Add(("lectura:" + g.Key + ":" + i, new Regla { Handles = hs.Skip(i).Take(200).ToList(), Medida = g.Key, SoloVisibles = false }, g.Key));
                }
                if (pedidos.Count == 0) return;
                var leidos = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
                foreach (var r in await Cad.Evaluar(pedidos, cfg, true, segundos, dibujo))
                    foreach (var o in r.Detalle ?? new List<JsonElement>())
                    {
                        var f = FichaDe(o);
                        if (faltan.TryGetValue(f.Handle, out var q) && LecturaPropia.Valor(q.clase, q.texto, f.Medida, cfg.Factor) is double v) leidos[f.Handle] = v;
                    }
                foreach (var r in res)
                    if (r.Detalle != null)
                        foreach (var h in r.Detalle.Select(o => FichaDe(o)).Where(f => f.Medida == null && leidos.ContainsKey(f.Handle)).Select(f => f.Handle)) r.Lecturas[h] = leidos[h];
            }
            catch (Exception ex) { Registro.Log("lectura de objetos: " + ex.Message); }
        }

        /// <summary>Factor de unidades propio de la fuente, si se configuró.</summary>
        Config CfgDe(string dwg)
        {
            var f = string.IsNullOrEmpty(dwg) ? null : Proyecto.Fuente(dwg);
            return f == null || f.Factor <= 0 || Math.Abs(f.Factor - Cfg.Factor) <= 1e-9 ? Cfg
                : new Config { Factor = f.Factor, TolAbs = Cfg.TolAbs, TolRel = Cfg.TolRel, RadioTextos = Cfg.RadioTextos, TolPosicion = Cfg.TolPosicion };
        }

        /// <summary>Error si el dibujo activo se llama como el del libro pero es una copia de otra carpeta, o si hay varios abiertos con ese nombre.</summary>
        void ComprobarActivo(List<DibujoAbierto> abiertos)
        {
            var activo = Path.GetFileName(Cad.Dibujo ?? "");
            if (activo.Length > 0 && DwgCoincide && AbiertoDelLibro(abiertos, activo) is DibujoAbierto a && !string.Equals(a.Ruta, Cad.Dibujo, StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("El dibujo activo es " + Cad.Dibujo + ", pero el libro usa " + a.Ruta + ". Activa ese dibujo en AutoCAD y repite.");
        }

        /// <summary>Guarda de qué carpeta es el dibujo del libro la primera vez que se mide, para distinguirlo después de sus copias.</summary>
        bool RecordarRuta(string dwg)
        {
            if (string.IsNullOrEmpty(Proyecto.Dwg) || !Path.IsPathRooted(Cad.Dibujo) || !File.Exists(Cad.Dibujo) || !string.IsNullOrWhiteSpace(Proyecto.Fuente(dwg)?.Ruta)) return false;
            Proyecto.RegistrarFuente(Cad.Dibujo);
            return true;
        }

        /// <summary>Dibujo donde se miden los objetos de una celda (el de su regla o el activo; c null = el activo), ya comprobado, y su configuración.</summary>
        public async Task<(string dibujo, Config cfg)> OrigenDe(CeldaProyecto c)
        {
            await Cad.Vivo();
            var abiertos = await Cad.Dibujos();
            if (string.IsNullOrWhiteSpace(c?.Regla?.Dwg)) { ComprobarActivo(abiertos); return (Cad.Dibujo, Cfg); }
            var dwg = Proyecto.DwgEfectivo(c);
            var a = AbiertoDelLibro(abiertos, dwg) ?? throw new InvalidOperationException("El dibujo «" + dwg + "» de la celda no está abierto en AutoCAD.");
            return (a.Ruta, CfgDe(dwg));
        }

        /// <summary>El dibujo abierto que corresponde a una fuente del libro. Error si solo hay una copia de otra carpeta o varias con ese nombre; null si no está abierto.</summary>
        DibujoAbierto AbiertoDelLibro(List<DibujoAbierto> abiertos, string dwg)
        {
            var r = DibujoPedido.DelLibro(abiertos.Select(a => a.Ruta), dwg, RutaRegistrada(dwg), File.Exists);
            return r == null ? null : abiertos.First(a => a.Ruta == r);
        }

        /// <summary>Ruta completa de la fuente (las relativas salen de la carpeta del libro); "" si no se registró.</summary>
        string RutaRegistrada(string dwg)
        {
            var r = Proyecto.Fuente(dwg)?.Ruta;
            if (string.IsNullOrWhiteSpace(r)) return "";
            try { return Path.GetFullPath(Path.IsPathRooted(r) ? r : Path.Combine(Path.GetDirectoryName(Ruta) ?? "", r)); } catch { return r; }
        }

        /// <summary>
        /// Lleva a los objetos en AutoCAD soportando Multi-DWG y diagnóstico de ocultos.
        /// Si el DWG del vínculo no está abierto, pregunta al usuario si desea abrirlo antes de saltar.
        /// </summary>
        public async Task<ResultadoIrCad> IrAObjetosMultiDwg(List<string> handles, string dibujoObjetivo = null, bool traer = true, bool mostrarOcultos = false)
        {
            if (handles == null || handles.Count == 0)
                return new ResultadoIrCad { Ok = false, Mensaje = "La celda no tiene objetos vinculados." };
            if (!Cad.Conectado)
                return new ResultadoIrCad { Ok = false, Mensaje = "No hay conexión con AutoCAD / Civil 3D." };

            string target = string.IsNullOrWhiteSpace(dibujoObjetivo) ? null : dibujoObjetivo.Trim();
            if (!string.IsNullOrEmpty(target))
            {
                var nomTarget = Path.GetFileName(target);
                var abiertos = await Cad.Dibujos();
                DibujoAbierto abierto;
                try { abierto = AbiertoDelLibro(abiertos, target); }
                catch (InvalidOperationException ex) { return new ResultadoIrCad { Ok = false, Dibujo = nomTarget, Mensaje = ex.Message }; }
                bool yaAbierto = abierto != null;
                if (yaAbierto) target = abierto.Ruta;

                if (!yaAbierto)
                {
                    // Buscar si está abierto en otra instancia de AutoCAD / Civil 3D (puertos 7794-7797)
                    var otro = await ClienteCad.BuscarDibujoEnInstancias(File.Exists(RutaRegistrada(target)) ? RutaRegistrada(target) : target);
                    if (otro != null)
                    {
                        await Cad.Conectar(otro.Value.puerto);
                        yaAbierto = true;
                        target = otro.Value.dibujo.Ruta;
                    }
                }

                if (!yaAbierto && traer)
                {
                    // Preguntar al usuario antes de abrir un DWG cerrado (opción elegida por el usuario)
                    var fuente = Proyecto.Fuente(target);
                    string rutaAbrir = fuente == null ? null : RutaRegistrada(target);
                    if (string.IsNullOrWhiteSpace(rutaAbrir) || !File.Exists(rutaAbrir))
                    {
                        var dirExcel = Path.GetDirectoryName(Ruta) ?? "";
                        var cand = Path.Combine(dirExcel, nomTarget);
                        if (File.Exists(cand)) rutaAbrir = cand;
                    }
                    var resp = System.Windows.MessageBox.Show(
                        "El vínculo pertenece al archivo:\n\n  " + nomTarget + "\n\nEste dibujo no está abierto actualmente en AutoCAD. ¿Deseas abrirlo ahora?",
                        "MLINK · Multi-DWG", System.Windows.MessageBoxButton.YesNo, System.Windows.MessageBoxImage.Question);
                    if (resp != System.Windows.MessageBoxResult.Yes)
                        return new ResultadoIrCad { Ok = false, DibujoNoAbierto = true, Dibujo = nomTarget, Mensaje = "Se canceló la apertura de «" + nomTarget + "»." };

                    if (string.IsNullOrWhiteSpace(rutaAbrir) || !File.Exists(rutaAbrir))
                    {
                        var ofd = new Microsoft.Win32.OpenFileDialog
                        {
                            Title = "Ubicar archivo DWG: " + nomTarget,
                            Filter = "Dibujos AutoCAD (*.dwg)|*.dwg|Todos (*.*)|*.*",
                            FileName = nomTarget,
                            InitialDirectory = Directory.Exists(Path.GetDirectoryName(Ruta) ?? "") ? Path.GetDirectoryName(Ruta) : "",
                        };
                        if (ofd.ShowDialog() != true)
                            return new ResultadoIrCad { Ok = false, DibujoNoAbierto = true, Dibujo = nomTarget, Mensaje = "No se seleccionó el archivo «" + nomTarget + "»." };
                        rutaAbrir = ofd.FileName;
                    }
                    Proyecto.RegistrarFuente(rutaAbrir);
                    Guardar();
                    var jAb = await Cad.AbrirDibujo(rutaAbrir);
                    if (jAb.TryGetProperty("ok", out var okAb) && okAb.ValueKind != JsonValueKind.True)
                        return new ResultadoIrCad { Ok = false, Dibujo = nomTarget, Mensaje = jAb.TryGetProperty("mensaje", out var m) ? m.GetString() : "No se pudo abrir el dibujo." };
                    target = rutaAbrir;
                }
                else if (!yaAbierto && !traer)
                {
                    return new ResultadoIrCad { Ok = false, DibujoNoAbierto = true, Dibujo = nomTarget, Mensaje = "El dibujo «" + nomTarget + "» no está abierto en AutoCAD." };
                }
            }

            var j = await Cad.Ir(handles, traer, target, mostrarOcultos);
            return ResultadoIrCad.De(j);
        }

        /// <summary>Ficha de un objeto a partir del detalle que devuelve el conector.</summary>
        public static ObjetoVinculado FichaDe(JsonElement o)
        {
            string S(string k) => o.TryGetProperty(k, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : "";
            var clase = S("Clase");
            return new ObjetoVinculado
            {
                Handle = S("Handle"),
                Clase = string.IsNullOrEmpty(clase) ? S("Tipo") : ClasesCad.Nombre(clase) ?? clase,
                Capa = S("Capa"),
                Medida = o.TryGetProperty("medida", out var m) && m.ValueKind == JsonValueKind.Number ? m.GetDouble() : (double?)null,
                Texto = S("Texto"),
            };
        }

        // ======================================================= dibujo vinculado (VMX-07)

        /// <summary>El DWG abierto en AutoCAD es el de los vínculos del libro (o el libro aún no tiene uno).</summary>
        public bool DwgCoincide =>
            !Cad.Conectado || string.IsNullOrEmpty(Cad.Dibujo) || string.IsNullOrEmpty(Proyecto.Dwg) ||
            string.Equals(Proyecto.Dwg, Path.GetFileName(Cad.Dibujo), StringComparison.OrdinalIgnoreCase);

        /// <summary>Dibujo que el usuario eligió no usar en esta sesión (solo ver lo guardado).</summary>
        public string DwgIgnorado = "";

        /// <summary>El dibujo abierto pasa a ser el de los vínculos (renombrado o nueva versión: los handles siguen valiendo).</summary>
        public void UsarDibujoActual()
        {
            if (!Cad.Conectado || string.IsNullOrEmpty(Cad.Dibujo)) return;
            Proyecto.Dwg = Path.GetFileName(Cad.Dibujo);
            var f = Proyecto.Fuente(Proyecto.Dwg);
            if (f != null && !string.IsNullOrWhiteSpace(f.Ruta)) f.Ruta = Cad.Dibujo;
            DwgIgnorado = "";
            Resultados.Clear();
            Guardar();
        }

        /// <summary>Resultado de comprobar handles en el dibujo abierto (texto para el aviso) y para qué dibujo se hizo.</summary>
        public string ComprobacionDwg, ComprobadoPara;

        /// <summary>
        /// Mira si una muestra de los objetos guardados existe en el dibujo abierto y con la misma capa y clase:
        /// si coinciden, probablemente es una versión renombrada del mismo archivo; si no existe ninguno, es otro archivo.
        /// </summary>
        public async Task<string> ComprobarDibujo()
        {
            var abierto = Path.GetFileName(Cad.Dibujo ?? "");
            var fichas = Proyecto.Celdas.SelectMany(c => c.Objetos ?? new List<ObjetoVinculado>())
                                 .GroupBy(o => o.Handle, StringComparer.OrdinalIgnoreCase).Select(g => g.First()).Take(25).ToList();
            var muestra = fichas.Select(o => o.Handle).ToList();
            if (muestra.Count == 0)
                muestra = Proyecto.Celdas.SelectMany(c => c.Regla.Handles ?? new List<string>()).Distinct(StringComparer.OrdinalIgnoreCase).Take(25).ToList();
            string texto;
            if (muestra.Count == 0) texto = "";
            else
            {
                var r = new Regla { PorCriterio = false, SoloVisibles = false, Handles = muestra, Medida = Medida.Conteo };
                var res = await Cad.Evaluar(new[] { ("__vmt_comprobar", r, Medida.Conteo) }, Cfg, true, 20);
                var vivos = (res.FirstOrDefault()?.Detalle ?? new List<JsonElement>()).Select(FichaDe).ToList();
                int existen = vivos.Count;
                int iguales = vivos.Count(v => fichas.Any(f => string.Equals(f.Handle, v.Handle, StringComparison.OrdinalIgnoreCase)
                                                             && string.Equals(f.Capa, v.Capa, StringComparison.OrdinalIgnoreCase) && f.Clase == v.Clase));
                if (existen == 0) texto = "Ninguno de los " + muestra.Count + " objetos guardados existe en este dibujo: parece otro archivo.";
                else if (fichas.Count > 0 && iguales >= Math.Max(1, (int)Math.Ceiling(0.8 * fichas.Count)))
                    texto = iguales + " de " + fichas.Count + " objetos guardados existen aquí con la misma capa y clase: parece una versión del mismo archivo.";
                else if (fichas.Count > 0)
                    texto = existen + " de " + muestra.Count + " objetos existen, pero solo " + iguales + " con la misma capa y clase: revisa si es el mismo archivo.";
                else texto = existen + " de " + muestra.Count + " objetos elegidos a mano existen en este dibujo.";
            }
            ComprobacionDwg = texto;
            ComprobadoPara = abierto;
            return texto;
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
                if (c != null && (!reemplazar || c.Regla.Estado == EstadoRegla.Confirmada || c.Regla.Referencia)) continue;   // un listado de referencia lo armó el usuario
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
                if (c == null || c.Regla.Referencia || (soloConfirmadas && c.Regla.Estado != EstadoRegla.Confirmada)) continue;
                if (!Resultados.TryGetValue(d.Clave, out var r) || r.Valor == null) continue;
                if (Math.Abs(r.Valor.Value - d.Valor) < 1e-9) continue;
                plan.Add((d, r.Valor.Value, r));
            }
            if (plan.Count == 0) return 0;
            // se comprueba todo antes de escribir nada
            var ws = (Excel.Worksheet)Wb.Worksheets[Hoja];
            var no = new List<string>();
            foreach (var (d, _, r) in plan)
            {
                var celda = (Excel.Range)ws.Cells[d.Fila, d.Col];
                var motivo = r.OtroDibujo ? "se midió en un dibujo que no es el del libro"
                           : Analizador.MotivoNoEscribir(d.Sub, d.Valor, d.Formula, (bool)celda.HasFormula ? celda.Formula as string : null, celda.Value2 as double?);
                if (motivo != null) no.Add(d.Etiqueta + ": " + motivo);
            }
            if (no.Count > 0)
                throw new InvalidOperationException("No se escribió nada. " + string.Join("; ", no.Take(8)) + (no.Count > 8 ? "…" : "") +
                                                    ". Activa el dibujo del libro o pulsa Analizar hoja, según el caso, y vuelve a medir.");
            if (Respaldo == null && File.Exists(Ruta)) Respaldo = Respaldar(Ruta);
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
        public static string ReemplazarLiteral(string formula, int n, double valor) => Analizador.ReemplazarLiteral(formula, n, valor);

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
