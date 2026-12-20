// Estado de la aplicación (Excel, hoja, partidas, proyecto de reglas, resultados) y las operaciones que usan la ventana y el MCP.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace VinculosMetrado
{
    public sealed class Sesion
    {
        public LibroXl Libro;
        public string RutaExcel = "";
        public string Hoja = "";
        public List<PartidaXl> Partidas = new List<PartidaXl>();
        public Proyecto Proyecto = new Proyecto();
        public readonly Dictionary<string, ResultadoEval> Resultados = new Dictionary<string, ResultadoEval>(StringComparer.OrdinalIgnoreCase);
        public readonly Dictionary<string, DatoXl> Datos = new Dictionary<string, DatoXl>(StringComparer.OrdinalIgnoreCase);
        public Catalogo Catalogo;
        public readonly ClienteCad Cad = new ClienteCad();
        public string Respaldo;                 // respaldo hecho en esta sesión (uno por sesión)
        public List<string> Avisos = new List<string>();
        public List<ClaseDibujo> Clases = new List<ClaseDibujo>();   // objetos del dibujo por clase, con sus propiedades
        public string ClasesCapas = "";

        public async Task CargarClases(string capas)
        {
            if (!Cad.Conectado) throw new InvalidOperationException("No hay conexión con AutoCAD / Civil 3D.");
            Clases = await Cad.Clases(string.IsNullOrWhiteSpace(capas) ? null : capas);
            ClasesCapas = capas ?? "";
        }
        JsonElement? contexto;

        /// <summary>Se dispara cuando cambia algo que la ventana debe volver a mostrar (también desde el MCP).</summary>
        public event Action Cambio;
        public void Avisar() => Cambio?.Invoke();

        public Config Cfg => Proyecto.Config;

        // ======================================================= Excel y proyecto

        public void AbrirExcel(string ruta, string hoja = null)
        {
            var libro = LibroXl.Leer(ruta);
            Libro = libro;
            RutaExcel = ruta;
            Proyecto = Proyecto.Abrir(ruta);
            Hoja = hoja ?? (libro.NombresHojas.Contains(Proyecto.Hoja) ? Proyecto.Hoja : Analizador.HojaPorDefecto(libro.NombresHojas));
            Respaldo = null;
            Resultados.Clear();
            CargarCatalogo();
            Analizar();
        }

        public void CambiarHoja(string hoja) { Hoja = hoja; Resultados.Clear(); Analizar(); }

        public void Recargar()
        {
            if (string.IsNullOrEmpty(RutaExcel)) return;
            var hoja = Hoja;
            Libro = LibroXl.Leer(RutaExcel);
            Hoja = hoja;
            Analizar();
        }

        void Analizar()
        {
            Partidas = Analizador.Analizar(Libro.Hoja(Hoja), Libro);
            Datos.Clear();
            foreach (var d in Partidas.SelectMany(p => p.Datos)) Datos[d.Clave] = d;
            var (union, movidos, huerfanos) = Proyecto.Unir(Datos.Values);
            Avisos = new List<string>();
            foreach (var (c, antes) in movidos) Avisos.Add("La regla de " + antes + " pasó a " + c.Clave + " (se movieron filas en el Excel).");
            // celdas libres (fuera de las columnas de medida) que tienen regla
            foreach (var c in huerfanos.ToList())
            {
                var d = DatoPorClave(c.Clave, false);
                if (d != null) { Datos[d.Clave] = d; huerfanos.Remove(c); }
            }
            foreach (var c in huerfanos) Avisos.Add("La regla de " + c.Clave + " no encuentra su celda en el Excel.");
            if (movidos.Count > 0) GuardarProyecto();
            Proyecto.Hoja = Hoja;
            Avisar();
        }

        void CargarCatalogo()
        {
            Catalogo = null;
            var candidatos = new[]
            {
                Proyecto.Config is Config ? Path.Combine(AppContext.BaseDirectory, "NomCapas_catalogo.csv") : null,
                Path.Combine(Path.GetDirectoryName(RutaExcel) ?? "", "NomCapas_catalogo.csv"),
            };
            foreach (var r in candidatos.Where(x => x != null))
                if (File.Exists(r)) { try { Catalogo = Catalogo.LeerArchivo(r); break; } catch { } }
        }

        public void GuardarProyecto()
        {
            if (string.IsNullOrEmpty(Proyecto.Ruta)) return;
            Proyecto.Excel = Path.GetFileName(RutaExcel);
            Proyecto.Hoja = Hoja;
            if (Cad.Conectado && Cad.Dibujo.Length > 0) Proyecto.Dwg = Path.GetFileName(Cad.Dibujo);
            Proyecto.Guardar();
        }

        // ======================================================= celdas

        static readonly Regex ReCelda = new Regex(@"^(?:(.+)!)?\$?([A-Za-z]{1,3})\$?(\d+)(?:\.(\d+))?$");

        /// <summary>Dato de una clave ("M. PTE 05!F31.2", "F31.2" o "F45"). Las celdas fuera de las columnas de medida se crean al pedirlas.</summary>
        public DatoXl DatoPorClave(string clave, bool crear = true)
        {
            if (string.IsNullOrWhiteSpace(clave)) return null;
            clave = clave.Trim();
            if (Datos.TryGetValue(clave, out var d)) return d;
            if (Datos.TryGetValue(Hoja + "!" + clave, out d)) return d;
            var m = ReCelda.Match(clave);
            if (!m.Success || Libro == null) return null;
            var hoja = m.Groups[1].Success ? m.Groups[1].Value.Trim('\'') : Hoja;
            if (!string.Equals(hoja, Hoja, StringComparison.OrdinalIgnoreCase)) return null;
            RefXl.Parse(m.Groups[2].Value + m.Groups[3].Value, out int f, out int c);
            int sub = m.Groups[4].Success ? int.Parse(m.Groups[4].Value, CultureInfo.InvariantCulture) : 0;
            d = Analizador.DatoLibre(Libro.Hoja(Hoja), f, c, Partidas, sub);
            if (crear) Datos[d.Clave] = d;
            return d;
        }

        public CeldaProyecto Celda(DatoXl d) => d == null ? null : Proyecto.Celda(d.Clave);

        public EstadoDato Estado(DatoXl d)
        {
            var c = Celda(d);
            Resultados.TryGetValue(d.Clave, out var r);
            if (c != null && r == null) return c.Regla.Estado == EstadoRegla.Propuesta ? EstadoDato.Propuesta : EstadoDato.SinObjetos;
            return Comparar.Estado(d.Valor, r?.Valor, c?.Regla, Cfg);
        }

        public IEnumerable<DatoXl> DatosDe(PartidaXl p) =>
            Datos.Values.Where(d => d.Partida == p).OrderBy(d => d.Fila).ThenBy(d => d.Col).ThenBy(d => d.Sub);

        public PartidaXl Partida(string codigoOTitulo) =>
            Partidas.FirstOrDefault(p => p.Codigos.Any(c => string.Equals(c, codigoOTitulo, StringComparison.OrdinalIgnoreCase)) ||
                                         string.Equals(p.Codigo, codigoOTitulo, StringComparison.OrdinalIgnoreCase) ||
                                         p.FilaIni.ToString() == codigoOTitulo);

        public void PonerRegla(DatoXl d, Regla r)
        {
            r.Fecha = DateTime.Now;
            Proyecto.Poner(d, r);
            Resultados.Remove(d.Clave);
            GuardarProyecto();
            Avisar();
        }

        public bool QuitarRegla(DatoXl d)
        {
            bool ok = Proyecto.Quitar(d.Clave);
            Resultados.Remove(d.Clave);
            if (ok) GuardarProyecto();
            Avisar();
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
            if (n > 0) { GuardarProyecto(); Avisar(); }
            return n;
        }

        // ======================================================= dibujo

        public async Task<int> Evaluar(IEnumerable<DatoXl> datos, bool detalle = false)
        {
            if (!Cad.Conectado) throw new InvalidOperationException("No hay conexión con AutoCAD / Civil 3D.");
            var lista = datos.Select(d => (d, c: Celda(d))).Where(x => x.c != null).ToList();
            if (lista.Count == 0) return 0;
            var res = await Cad.Evaluar(lista.Select(x => (x.d.Clave, x.c.Regla, x.d.MedidaSugerida)), Cfg, detalle);
            foreach (var r in res)
            {
                Resultados[r.Clave] = r;
                var c = Proyecto.Celda(r.Clave);
                if (c != null) c.UltimoValor = r.Valor;
            }
            Avisar();
            return res.Count;
        }

        /// <summary>Propone reglas por criterio para los datos sin regla (o todos, si se pide). No mira el valor del Excel.</summary>
        public async Task<int> Proponer(IEnumerable<DatoXl> datos, bool reemplazar = false)
        {
            var ctx = await Contexto();
            var capas = ctx.GetProperty("basico").GetProperty("capas").EnumerateArray().Select(x => x.GetProperty("nombre").GetString()).ToList();
            var bloques = ctx.GetProperty("basico").GetProperty("bloques").EnumerateArray().Select(x => x.GetString()).ToList();
            var textos = ctx.GetProperty("textos").EnumerateArray().Select(x => x.GetString()).ToList();
            int n = 0;
            foreach (var d in datos.ToList())
            {
                var c = Celda(d);
                if (c != null && !reemplazar) continue;
                if (c != null && c.Regla.Estado == EstadoRegla.Confirmada) continue;   // lo confirmado no se pisa
                var r = Motor.Proponer(d, Catalogo, capas, bloques, textos);
                Proyecto.Poner(d, r);
                Resultados.Remove(d.Clave);
                n++;
            }
            if (n > 0) GuardarProyecto();
            Avisar();
            return n;
        }

        public async Task<JsonElement> Contexto(bool refrescar = false)
        {
            if (!Cad.Conectado) throw new InvalidOperationException("No hay conexión con AutoCAD / Civil 3D.");
            if (contexto == null || refrescar) contexto = await Cad.Contexto();
            return contexto.Value;
        }

        public void OlvidarContexto() => contexto = null;

        /// <summary>Celdas del dato a las que pertenece un objeto (según la última evaluación).</summary>
        public List<DatoXl> CeldasDeObjeto(string handle) =>
            Resultados.Values.Where(r => r.Handles.Contains(handle, StringComparer.OrdinalIgnoreCase))
                             .Select(r => DatoPorClave(r.Clave, false)).Where(d => d != null).ToList();

        // ======================================================= escribir en el Excel

        /// <summary>Plan de escritura: solo reglas confirmadas con valor medido distinto del actual.</summary>
        public List<Escritura> PlanEscritura(IEnumerable<DatoXl> datos, bool pintar)
        {
            var plan = new List<Escritura>();
            foreach (var d in datos)
            {
                var c = Celda(d);
                if (c == null || c.Regla.Estado != EstadoRegla.Confirmada || c.Regla.Referencia) continue;   // solo referencia: no se escribe
                if (!Resultados.TryGetValue(d.Clave, out var r) || r.Valor == null) continue;
                if (Math.Abs(r.Valor.Value - d.Valor) < 1e-9) continue;
                plan.Add(new Escritura { Dato = d, Nuevo = r.Valor.Value, Pintar = pintar, Comentario = ExcelCom.TextoComentario(d, c.Regla, r, Cad.Dibujo, d.Valor) });
            }
            return plan;
        }

        public string Escribir(List<Escritura> plan)
        {
            if (plan.Count == 0) return "No hay valores nuevos que escribir (solo se escriben reglas confirmadas y ya medidas).";
            if (Respaldo == null) Respaldo = ExcelCom.Respaldar(RutaExcel);
            var msg = ExcelCom.Escribir(RutaExcel, plan);
            foreach (var e in plan)
            {
                e.Dato.Valor = e.Nuevo;
                var c = Celda(e.Dato);
                if (c != null) c.Escrito = DateTime.Now;
            }
            GuardarProyecto();
            Avisar();
            return msg + " Respaldo: " + Path.GetFileName(Path.GetDirectoryName(Respaldo)) + "\\" + Path.GetFileName(Respaldo);
        }

        public string InformeCsv()
        {
            var filas = Partidas.SelectMany(DatosDe).Select(d =>
            {
                Resultados.TryGetValue(d.Clave, out var r);
                return new FilaInforme { Dato = d, Celda = Celda(d), Medido = r?.Valor, Estado = Estado(d), Objetos = r?.Objetos ?? 0, Capas = r == null ? "" : string.Join(" ", r.Capas) };
            });
            return Informe.Csv(filas, RutaExcel, Cad.Dibujo);
        }
    }
}
