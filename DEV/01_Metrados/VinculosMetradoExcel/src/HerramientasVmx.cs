// Herramientas MCP del complemento (http://localhost:7791/mcp): Claude trabaja sobre el libro abierto en Excel.
// Puede leer partidas y celdas, conocer el dibujo, proponer y probar reglas y dejar notas. Las reglas que pone quedan
// "Propuesta" con autor "claude"; no escribe en las celdas del metrado (eso lo hace el usuario con Escribir confirmadas).
// La excepción es la hoja de secciones: vmt_secciones_aplicar pasa las marcas que el usuario ya puso en AutoCAD y confirmó en la conversación.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading.Tasks;
using VinculosMetrado;
using Excel = Microsoft.Office.Interop.Excel;

namespace VinculosMetradoExcel
{
    public sealed class HerramientaVmx
    {
        public string Nombre, Titulo, Descripcion;
        public JsonObject Esquema;
        public bool SoloLectura, Destructiva;
        public Func<JsonElement, Task<object>> Ejecutar;
    }

    public static class HerramientasVmx
    {
        public const string Instrucciones =
            "Complemento de Excel de VinculosMetrado: trabaja sobre el libro de metrados ABIERTO en Excel. " +
            "Cada celda del metrado puede tener una REGLA POR CRITERIO (capas, clases DXF, bloques, zona, texto cercano, objetos fijos por handle) y una medida (Longitud, Area, Volumen, Conteo, Valor, Propiedad). " +
            "No busques objetos cuyo valor se parezca al del Excel: decide por criterio qué objetos son la fuente. " +
            "Flujo: vmt_estado → vmt_partidas → vmt_celdas(partida) → vmt_clases / vmt_capas para conocer el dibujo → vmt_regla_poner → vmt_probar. " +
            "Las reglas que pongas quedan 'Propuesta' con el nombre de tu cliente MCP como autor; el usuario las revisa y confirma en el panel. Este servidor no escribe en las celdas, salvo vmt_secciones_aplicar. " +
            "Reporte por secciones ('revisa los cambios'): vmt_secciones_cambios lista lo que el usuario marcó en AutoCAD. Muéstrale la lista con el área antes y después, y espera su visto bueno. " +
            "'Pasar': solo cambia el estado. 'Leer comentario': haz lo que pide o pregunta, y responde en 'respuesta'. 'Volver a medir': corrige antes la medida de la fila; el estado solo no basta. " +
            "Luego vmt_secciones_aplicar escribe, con respaldo, y marca como atendidas. El estado que puso el usuario prevalece sobre el calculado: si no estás de acuerdo, dilo, no lo cambies. " +
            "Celdas: 'F31', 'F31.2' (2.º número dentro de la fórmula) o 'Hoja!F31'. Patrones de capa: * ? , ! =.";

        static JsonObject Obj(params (string n, string tipo, string desc)[] props) => ObjReq(null, props);
        static JsonObject ObjReq(string[] req, params (string n, string tipo, string desc)[] props)
        {
            var p = new JsonObject();
            foreach (var (n, tipo, desc) in props)
            {
                if (tipo == "string[]") p[n] = new JsonObject { ["type"] = "array", ["items"] = new JsonObject { ["type"] = "string" }, ["description"] = desc };
                else if (tipo == "object") p[n] = new JsonObject { ["type"] = "object", ["description"] = desc, ["additionalProperties"] = true };
                else p[n] = new JsonObject { ["type"] = tipo, ["description"] = desc };
            }
            var o = new JsonObject { ["type"] = "object", ["properties"] = p };
            if (req != null) o["required"] = new JsonArray(req.Select(x => (JsonNode)x).ToArray());
            return o;
        }

        static string S(JsonElement e, string k) => e.ValueKind == JsonValueKind.Object && e.TryGetProperty(k, out var v) ? (v.ValueKind == JsonValueKind.String ? v.GetString() : v.ValueKind is JsonValueKind.Null or JsonValueKind.Undefined ? null : v.GetRawText()) : null;
        static bool B(JsonElement e, string k) => e.ValueKind == JsonValueKind.Object && e.TryGetProperty(k, out var v) && (v.ValueKind == JsonValueKind.True || (v.ValueKind == JsonValueKind.String && v.GetString() == "true"));
        static List<string> L(JsonElement e, string k)
        {
            var r = new List<string>();
            if (e.ValueKind == JsonValueKind.Object && e.TryGetProperty(k, out var v))
            {
                if (v.ValueKind == JsonValueKind.Array) foreach (var x in v.EnumerateArray()) r.Add(x.ValueKind == JsonValueKind.String ? x.GetString() : x.GetRawText());
                else if (v.ValueKind == JsonValueKind.String) r.AddRange(v.GetString().Split(new[] { ',', ';', ' ' }, StringSplitOptions.RemoveEmptyEntries));
            }
            return r;
        }

        /// <summary>El libro activo de Excel, analizado.</summary>
        static LibroVmt Libro()
        {
            var lv = Vmx.Actual ?? throw new InvalidOperationException("No hay un libro abierto en Excel.");
            if (!lv.Analizado) lv.Analizar(null);
            return lv;
        }

        static async Task<LibroVmt> LibroConCad()
        {
            var lv = Libro();
            await LibroVmt.Cad.Buscar_YConectar();
            if (!LibroVmt.Cad.Conectado) throw new InvalidOperationException("No hay AutoCAD / Civil 3D con el conector de VinculosMetrado abierto (comando VMTCONECTOR).");
            return lv;
        }

        static PartidaXl Partida(LibroVmt lv, string codigo) =>
            lv.Partidas.FirstOrDefault(p => string.Equals(p.Codigo, codigo, StringComparison.OrdinalIgnoreCase)) ?? throw new ArgumentException("No hay partida " + codigo + " en la hoja " + lv.Hoja + ".");

        static List<DatoXl> Seleccion(LibroVmt lv, JsonElement a, bool crear = true)
        {
            var celdas = L(a, "celdas");
            var una = S(a, "celda"); if (una != null) celdas.Add(una);
            if (celdas.Count > 0) return celdas.Select(x => lv.DatoPorClave(x, crear) ?? throw new ArgumentException("Celda no válida: " + x)).ToList();
            var part = S(a, "partida");
            if (!string.IsNullOrEmpty(part)) return lv.DatosDe(Partida(lv, part)).ToList();
            return lv.Partidas.SelectMany(lv.DatosDe).ToList();
        }

        static object Fila(LibroVmt lv, DatoXl d)
        {
            var c = lv.Celda(d);
            lv.Resultados.TryGetValue(d.Clave, out var r);
            var est = Comparar.Texto(lv.Estado(d));
            return new
            {
                celda = d.Etiqueta, clave = d.Clave, partida = d.Partida?.Codigo, grupo = d.Grupo, elemento = d.Elemento, columna = d.Encabezado, unidad = d.Unidad,
                excel = d.Valor, formula = d.Formula, medido = r?.Valor, objetos = r?.Objetos, estado = est.Length > 2 ? est.Substring(2) : est,
                regla = c?.Regla.Resumen(), estadoRegla = c?.Regla.Estado.ToString(), autor = c?.Regla.Autor, nota = lv.Nota(d.Clave)?.Texto, notasEnHistorial = lv.Nota(d.Clave)?.Entradas.Count ?? 0,
                fichas = c?.Objetos == null || c.Objetos.Count == 0 ? null : c.Objetos.Select(o => new { handle = o.Handle, objeto = o.Clase, capa = o.Capa, medida = o.Medida, texto = o.Texto, valor = o.ValorExtraido, valorTexto = o.ValorTexto, comentario = o.Comentario, estadoRevision = Revision.Normalizar(o.EstadoRevision), valorAnterior = o.ValorAnterior, fechaRevision = o.FechaRevision }).ToList(),
            };
        }

        /// <summary>Pone valor extraído (numérico o texto recortado) y comentario en la ficha de un objeto (solo los campos presentes en j).
        /// En objetos textuales/compuestos (MULTILEADER, MTEXT, TEXT, cotas sobreescritas) acepta valor recortado y, si no se pasa comentario,
        /// guarda la versión completa del texto en Comentario.</summary>
        static void PonerFicha(CeldaProyecto c, string handle, JsonElement j)
        {
            var f = c.Ficha(handle, true);
            bool tieneTexto = f.EsTextualOCompuesto();
            if (j.TryGetProperty("valor", out var jv) && jv.ValueKind != JsonValueKind.Null && f.Medida != null && !tieneTexto)
                throw new InvalidOperationException("El objeto " + handle + " tiene medida geométrica directa (" + f.Medida.Value.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture) + "): su valor no se escribe a mano. En objetos textuales o cotas con texto sobreescrito sí se acepta el valor recortado.");
            double? vNum = f.ValorExtraido;
            string vTxt = f.ValorTexto;
            bool cambioVal = false;
            if (j.TryGetProperty("valor", out jv))
            {
                cambioVal = true;
                if (jv.ValueKind == JsonValueKind.Null) { vNum = null; vTxt = null; }
                else if (jv.ValueKind == JsonValueKind.Number) { vNum = jv.GetDouble(); vTxt = null; }
                else if (jv.ValueKind == JsonValueKind.String)
                {
                    var s = jv.GetString().Trim();
                    if (s.Length == 0) { vNum = null; vTxt = null; }
                    else if (double.TryParse(s.Replace(',', '.'), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double x)) { vNum = x; vTxt = null; }
                    else { vNum = null; vTxt = s; }
                }
            }
            if (j.TryGetProperty("valorTexto", out var jvt))
            {
                cambioVal = true;
                vTxt = jvt.ValueKind == JsonValueKind.String ? jvt.GetString().Trim() : null;
                if (string.IsNullOrEmpty(vTxt)) vTxt = null;
            }
            string comOpc = null;
            bool tieneCom = j.TryGetProperty("comentario", out var jc);
            if (tieneCom) comOpc = jc.ValueKind == JsonValueKind.String ? jc.GetString().Trim() : "";
            if (cambioVal) f.AplicarValorRecortado(vNum, vTxt, tieneCom ? comOpc : null);
            else if (tieneCom) f.Comentario = comOpc;
            if (j.TryGetProperty("estadoRevision", out var je)) f.Marcar(je.ValueKind == JsonValueKind.String ? je.GetString() : null, "ia:" + Cliente.Nombre, false);
        }

        static void Refrescar() { try { Vmx.Panel?.Mostrar(); } catch { } }

        /// <summary>Herramientas del sistema de reglas por criterio, retirado en 0.8.1: ya no se ofrecen.</summary>
        static readonly string[] Retiradas = { "vmt_regla_poner", "vmt_proponer", "vmt_confirmar" };

        public static List<HerramientaVmx> Crear() => Todas().Where(h => !Retiradas.Contains(h.Nombre)).ToList();

        static List<HerramientaVmx> Todas() => new List<HerramientaVmx>
        {
            new HerramientaVmx
            {
                Nombre = "vmt_estado", Titulo = "Estado", SoloLectura = true,
                Descripcion = "Libro y hoja de Excel, celda activa, dibujo conectado, configuración (tolerancias, factor de unidades) y resumen de reglas, notas y avisos. cambiosAprobados: objetos que el usuario cambió en AutoCAD y aprobó (anterior → medida), pendientes de pasar al Excel; tras actualizar el metrado márcalos como Actualizado con vmt_objeto.",
                Ejecutar = async _ =>
                {
                    var lv = Libro();
                    string activa = null;
                    try { var c = Vmx.App.ActiveCell; activa = ((Excel.Worksheet)c.Worksheet).Name + "!" + RefXl.Letras(c.Column) + c.Row; } catch { }
                    await LibroVmt.Cad.Buscar_YConectar();
                    return new
                    {
                        libro = lv.Wb.Name, hoja = lv.Hoja, celdaActiva = activa, cad = LibroVmt.Cad.Conectado ? LibroVmt.Cad.Producto + " · " + LibroVmt.Cad.Dibujo : "sin conexión",
                        config = lv.Cfg, partidas = lv.Partidas.Count, reglas = lv.Proyecto.Celdas.Count,
                        confirmadas = lv.Proyecto.Celdas.Count(c => c.Regla.Estado == EstadoRegla.Confirmada), notas = lv.Internos.Notas.Count, avisos = lv.Avisos,
                        cambiosAprobados = CambiosCad.Aprobados(lv),
                    };
                },
            },
            new HerramientaVmx
            {
                Nombre = "vmt_partidas", Titulo = "Partidas", SoloLectura = true,
                Descripcion = "Partidas de la hoja con unidad, filas, n.º de datos, cuántos tienen regla, cuántos están confirmados u OK, y el avance marcado por el usuario.",
                Ejecutar = async _ =>
                {
                    var lv = Libro();
                    await Task.CompletedTask;
                    var rev = lv.RevisionPorPartida();
                    return lv.Partidas.Select(p =>
                    {
                        var (datos, conRegla, conf, ok) = lv.Progreso(p);
                        rev.TryGetValue(p, out var its);
                        var r = RevisionCeldas.Resumir(its ?? new List<ItemRevision>());
                        return new
                        {
                            codigo = p.Codigo, etiqueta = lv.EtiquetaPartida(p), nombre = p.Nombre, unidad = p.Unidad, filas = p.FilaIni + "-" + p.FilaFin, datos, conRegla, confirmadas = conf, ok,
                            avance = lv.Avance(p)?.Estado ?? EstadosAvance.Pendiente,
                            revision = new { celdas = r.Total, pendiente = r.Pendiente, porVerificar = r.PorVerificar, observada = r.Observada, error = r.Error, corregida = r.Corregida, aprobada = r.Aprobada, noAplica = r.NoAplica, sinEstado = r.SinEstado, cerrado = Math.Round(r.PctCerrado, 3) },
                        };
                    }).ToList();
                },
            },
            new HerramientaVmx
            {
                Nombre = "vmt_celdas", Titulo = "Celdas", SoloLectura = true,
                Descripcion = "Datos (celdas) de una partida o celdas sueltas: valor del Excel, fórmula, regla, valor medido, estado y nota de VMT.",
                Esquema = Obj(("partida", "string", "Código de la partida, p. ej. 501.E"), ("celdas", "string[]", "Celdas: F31, F31.2, Hoja!F31")),
                Ejecutar = async a => { var lv = Libro(); await Task.CompletedTask; return Seleccion(lv, a, false).Select(d => Fila(lv, d)).ToList(); },
            },
            new HerramientaVmx
            {
                Nombre = "vmt_capas", Titulo = "Capas, bloques y layouts", SoloLectura = true,
                Descripcion = "Capas (encendida / inutilizada), bloques y layouts del dibujo activo en AutoCAD / Civil 3D.",
                Ejecutar = async _ => { await LibroConCad(); var j = await LibroVmt.Cad.Contexto(); return j.GetProperty("basico").Clone(); },
            },
            new HerramientaVmx
            {
                Nombre = "vmt_clases", Titulo = "Objetos por clase", SoloLectura = true,
                Descripcion = "Objetos del dibujo por clase DXF (DIMENSION, MULTILEADER, INSERT, LWPOLYLINE, AECC_*…) con cantidad, capas y propiedades que se pueden medir o filtrar. Úsalo antes de poner 'objetos', 'filtro' o medida 'Propiedad' en una regla.",
                Esquema = Obj(("capas", "string", "Patrón de capas para limitar (opcional)")),
                Ejecutar = async a => { await LibroConCad(); return await LibroVmt.Cad.Clases(S(a, "capas")); },
            },
            new HerramientaVmx
            {
                Nombre = "vmt_objetos", Titulo = "Objetos del dibujo", SoloLectura = true,
                Descripcion = "Objetos filtrados por capa y tipo, con sus medidas (longitud, área, volumen, valor), espacio y posición.",
                Esquema = Obj(("capas", "string", "Patrón de capas: *-EXC*, !*TXT*"), ("tipos", "string[]", "Linea, Polilinea, Arco, Circulo, Hatch, Region, Solido3d, Bloque, Cota, Texto, Punto, Civil"), ("max", "integer", "Máximo a devolver (200)")),
                Ejecutar = async a => { await LibroConCad(); return await LibroVmt.Cad.Post("/api/objetos", new { capas = S(a, "capas"), tipos = L(a, "tipos"), max = S(a, "max") ?? "200" }); },
            },
            new HerramientaVmx
            {
                Nombre = "vmt_regla_ver", Titulo = "Ver regla", SoloLectura = true,
                Descripcion = "Regla completa (JSON) de una celda.",
                Esquema = ObjReq(new[] { "celda" }, ("celda", "string", "F31, F31.2 o Hoja!F31")),
                Ejecutar = async a =>
                {
                    var lv = Libro(); await Task.CompletedTask;
                    var d = lv.DatoPorClave(S(a, "celda"), false) ?? throw new ArgumentException("Celda no válida.");
                    var c = lv.Celda(d);
                    return c == null ? (object)"La celda no tiene regla." : new { celda = Fila(lv, d), regla = c.Regla };
                },
            },
            new HerramientaVmx
            {
                Nombre = "vmt_regla_poner", Titulo = "Proponer regla",
                Descripcion = "Crea o reemplaza la regla de una o varias celdas, siempre como 'Propuesta' con autor claude (el usuario la confirma en el panel). Campos de la regla: capas, objetos[] (clases DXF; ver vmt_clases), filtro (NOMBRE=patrón; Prop>n), tipos[], bloques, espacio (Model|layout|*), zona [[x,y]...], zonaNombre, textoCerca, radioTexto, soloVisibles, handles[] (objetos fijos), medida, agregacion (Suma|Promedio|Conteo|Maximo), propiedad, factor, decimales, motivo, referencia (true = solo listado de objetos de sustento de la celda entera, para fórmulas complejas: no se compara ni se escribe; úsalo con la celda sin .n). En una celda con fórmula de varios números, F31.2 es el 2.º número y F31 la celda entera. Con objetos[] ({handle, valor, comentario}) se agregan esos objetos a mano y se documenta en su ficha qué valor sacaste de cada uno. No reemplaza reglas confirmadas salvo reemplazarConfirmada=true.",
                Esquema = ObjReq(new[] { "regla" }, ("celda", "string", "Celda"), ("celdas", "string[]", "Varias celdas con la misma regla"), ("regla", "object", "La regla (los campos que no pongas quedan por defecto)"), ("objetos", "object[]", "Fichas de objetos: [{handle, valor, comentario}] (valor extraído del objeto y comentario breve)"), ("reemplazarConfirmada", "boolean", "Reemplazar aunque esté confirmada (solo si el usuario lo pidió)")),
                Ejecutar = async a =>
                {
                    var lv = Libro(); await Task.CompletedTask;
                    var ds = Seleccion(lv, a);
                    if (S(a, "celda") == null && L(a, "celdas").Count == 0) throw new ArgumentException("Falta celda o celdas.");
                    var res = new List<object>();
                    foreach (var d in ds)
                    {
                        var c = lv.Celda(d);
                        if (c != null && c.Regla.Estado == EstadoRegla.Confirmada && !B(a, "reemplazarConfirmada")) { res.Add(new { celda = d.Etiqueta, omitida = "ya tiene una regla confirmada" }); continue; }
                        var r = a.GetProperty("regla").Deserialize<Regla>(ClienteCad.Json);
                        r.Autor = Cliente.Nombre; r.Sub = d.Sub; r.Estado = EstadoRegla.Propuesta;
                        if (r.Medida == Medida.Auto) r.Medida = d.MedidaSugerida;
                        var fichas = a.TryGetProperty("objetos", out var jo) && jo.ValueKind == JsonValueKind.Array
                            ? jo.EnumerateArray().Where(x => x.ValueKind == JsonValueKind.Object && x.TryGetProperty("handle", out var jh) && jh.ValueKind == JsonValueKind.String).ToList()
                            : new List<JsonElement>();
                        if (r.Handles == null) r.Handles = new List<string>();
                        foreach (var x in fichas) { var h = x.GetProperty("handle").GetString().Trim(); if (h.Length > 0 && !r.Handles.Contains(h, StringComparer.OrdinalIgnoreCase)) r.Handles.Add(h); }
                        if (!lv.Datos.ContainsKey(d.Clave)) lv.Datos[d.Clave] = d;
                        var cp = lv.Proyecto.Poner(d, r);
                        foreach (var x in fichas) PonerFicha(cp, x.GetProperty("handle").GetString().Trim(), x);
                        lv.PonerRegla(d, r);
                        res.Add(new { celda = d.Etiqueta, regla = r.Resumen() });
                    }
                    Refrescar();
                    return res;
                },
            },
            new HerramientaVmx
            {
                Nombre = "vmt_regla_quitar", Titulo = "Quitar regla", Destructiva = true,
                Descripcion = "Quita reglas propuestas de una o varias celdas (no toca el Excel). Las confirmadas no se quitan.",
                Esquema = Obj(("celdas", "string[]", "Celdas")),
                Ejecutar = async a =>
                {
                    var lv = Libro(); await Task.CompletedTask;
                    int n = 0;
                    foreach (var k in L(a, "celdas"))
                    {
                        var d = lv.DatoPorClave(k, false);
                        if (d == null || lv.Celda(d)?.Regla.Estado == EstadoRegla.Confirmada) continue;
                        if (lv.QuitarRegla(d)) n++;
                    }
                    Refrescar();
                    return n + " regla(s) quitadas";
                },
            },
            new HerramientaVmx
            {
                Nombre = "vmt_proponer", Titulo = "Proponer con el motor",
                Descripcion = "El motor de VMT propone reglas por criterio (catálogo de capas, nombres de capa y bloques, texto cercano) para las celdas sin regla de una partida o de celdas concretas. No usa el valor del Excel.",
                Esquema = Obj(("partida", "string", "Código de partida"), ("celdas", "string[]", "Celdas concretas"), ("reemplazar", "boolean", "Reemplazar propuestas existentes (nunca las confirmadas)")),
                Ejecutar = async a =>
                {
                    if (!Motor.CriteriosActivos) throw new InvalidOperationException("Los criterios de regla están desactivados en MLINK (Configuración). Elige los objetos a mano con vmt_regla_poner.");
                    var lv = await LibroConCad();
                    if (S(a, "partida") == null && L(a, "celdas").Count == 0) throw new ArgumentException("Indica partida o celdas.");
                    var ds = Seleccion(lv, a);
                    int n = await lv.Proponer(ds, B(a, "reemplazar"));
                    foreach (var d in ds) { var c = lv.Celda(d); if (c != null && c.Regla.Estado == EstadoRegla.Propuesta && string.IsNullOrEmpty(c.Regla.Autor)) c.Regla.Autor = Cliente.Nombre; }
                    if (n > 0) lv.Guardar();
                    Refrescar();
                    return n + " regla(s) propuesta(s)";
                },
            },
            new HerramientaVmx
            {
                Nombre = "vmt_probar", Titulo = "Medir (probar reglas)", SoloLectura = true,
                Descripcion = "Evalúa en el dibujo las reglas de una partida o de celdas y devuelve valor medido, objetos, avisos y estado frente al Excel. Con detalle=true incluye cada objeto. Con regla (JSON) y una celda, prueba esa regla sin guardarla.",
                Esquema = Obj(("partida", "string", "Código de partida"), ("celdas", "string[]", "Celdas"), ("celda", "string", "Una celda"), ("regla", "object", "Regla a probar sin guardar (con una celda)"), ("detalle", "boolean", "Incluir objetos")),
                Ejecutar = async a =>
                {
                    var lv = await LibroConCad();
                    var ds = Seleccion(lv, a, false);
                    if (a.TryGetProperty("regla", out var rj) && rj.ValueKind == JsonValueKind.Object)
                    {
                        if (ds.Count != 1) throw new ArgumentException("Para probar una regla sin guardarla indica una sola celda.");
                        var d = ds[0];
                        var r = rj.Deserialize<Regla>(ClienteCad.Json);
                        if (r.Medida == Medida.Auto) r.Medida = d.MedidaSugerida;
                        var (dib, cfg) = await lv.OrigenDe(new CeldaProyecto { Regla = r });
                        var res = (await LibroVmt.Cad.Evaluar(new[] { (d.Clave, r, d.MedidaSugerida) }, cfg, B(a, "detalle"), dibujo: dib)).FirstOrDefault();
                        return new { celda = d.Etiqueta, dibujo = dib, excel = d.Valor, medido = res?.Valor, objetos = res?.Objetos, avisos = res?.Avisos, capas = res?.Capas, detalle = res?.Detalle, estado = Comparar.Texto(LibroVmt.Comparacion(d.Valor, res?.Valor, r, lv.Cfg)) };
                    }
                    lv.RefrescarValores(ds);
                    await lv.Evaluar(ds, B(a, "detalle"));
                    Refrescar();
                    return ds.Where(d => lv.Celda(d) != null).Select(d =>
                    {
                        lv.Resultados.TryGetValue(d.Clave, out var r);
                        return new { fila = Fila(lv, d), avisos = r?.Avisos, capas = r?.Capas, detalle = r?.Detalle };
                    }).ToList();
                },
            },
            new HerramientaVmx
            {
                Nombre = "vmt_confirmar", Titulo = "Confirmar reglas",
                Descripcion = "Marca reglas como confirmadas. Úsalo SOLO cuando el usuario lo pida expresamente; lo normal es que el usuario confirme en el panel.",
                Esquema = Obj(("partida", "string", "Código de partida"), ("celdas", "string[]", "Celdas")),
                Ejecutar = async a => { var lv = Libro(); await Task.CompletedTask; int n = lv.Confirmar(Seleccion(lv, a, false)); Refrescar(); return n + " regla(s) confirmadas"; },
            },
            new HerramientaVmx
            {
                Nombre = "vmt_objeto", Titulo = "Ficha de un objeto",
                Descripcion = "Deja en la ficha de un objeto vinculado a una celda el valor que sacaste de él y un comentario breve que lo distinga del resto del listado (p. ej. de una cota con texto 'Variable 1,3-5': valor 3.15, comentario 'mín=1.3 máx=5.0 → prom.'). valor solo se acepta en objetos sin medida numérica (textos): los que tienen medida la toman de su propiedad y no se editan; para medir con otra propiedad cambia Medida=Propiedad y Propiedad en la regla. Se guarda en el libro y se ve en el panel aunque AutoCAD esté cerrado. Si el objeto aún no es de la celda, se agrega a mano (la regla queda Propuesta); con una regla confirmada solo se documentan objetos que ya son de la celda.",
                Esquema = ObjReq(new[] { "celda", "handle" }, ("celda", "string", "Celda: F31 o F31.2"), ("handle", "string", "Handle del objeto"),
                                 ("valor", "number", "Valor extraído (omitir: no cambia; null: lo borra)"), ("comentario", "string", "Comentario breve (omitir: no cambia; vacío: lo borra)"),
                                 ("estadoRevision", "string", "Aprobado | Pendiente | Actualizado (tras pasar el cambio al Excel) | vacío para quitar la marca")),
                Ejecutar = async a =>
                {
                    var lv = Libro(); await Task.CompletedTask;
                    var d = lv.DatoPorClave(S(a, "celda"), false) ?? throw new ArgumentException("Celda no válida.");
                    var h = (S(a, "handle") ?? "").Trim();
                    if (h.Length == 0) throw new ArgumentException("Falta el handle.");
                    var c = lv.Celda(d);
                    bool deLaCelda = c != null && ((c.Regla.Handles ?? new List<string>()).Contains(h, StringComparer.OrdinalIgnoreCase) || c.Ficha(h) != null
                                     || (lv.Resultados.TryGetValue(d.Clave, out var res) && res.Handles.Contains(h, StringComparer.OrdinalIgnoreCase)));
                    if (c == null)
                    {
                        if (!lv.Datos.ContainsKey(d.Clave)) lv.Datos[d.Clave] = d;
                        c = lv.Proyecto.Poner(d, new Regla { PorCriterio = false, Handles = new List<string> { h }, Autor = Cliente.Nombre, Estado = EstadoRegla.Propuesta, Medida = d.MedidaSugerida, Fecha = DateTime.Now });
                        lv.Resultados.Remove(d.Clave);
                    }
                    else if (!deLaCelda)
                    {
                        if (c.Regla.Estado == EstadoRegla.Confirmada) throw new InvalidOperationException("La regla de " + d.Etiqueta + " está confirmada y el objeto " + h + " no es de la celda; pide al usuario que lo agregue en el panel.");
                        if (c.Regla.Handles == null) c.Regla.Handles = new List<string>();
                        c.Regla.Handles.Add(h);
                        c.Regla.Autor = Cliente.Nombre;
                        lv.Resultados.Remove(d.Clave);
                    }
                    PonerFicha(c, h, a);
                    lv.Guardar();
                    Refrescar();
                    var f = c.Ficha(h);
                    return new { celda = d.Etiqueta, handle = h, valor = f.ValorExtraido, valorTexto = f.ValorTexto, comentario = f.Comentario, estadoRevision = Revision.Normalizar(f.EstadoRevision), agregado = !deLaCelda };
                },
            },
            new HerramientaVmx
            {
                Nombre = "vmt_nota", Titulo = "Nota de VMT",
                Descripcion = "Agrega una entrada nueva al historial de notas de VMT de una celda (no pisa las anteriores; admite markdown), o con texto vacío borra todas las notas de la celda. Se guarda dentro del libro con el nombre de tu cliente MCP como autor; no se ve en la hoja.",
                Esquema = ObjReq(new[] { "celda" }, ("celda", "string", "Celda"), ("texto", "string", "Texto de la nota en markdown (vacío = borrar todas las notas de la celda)"),
                                 ("titulo", "string", "Título corto de la entrada (opcional)"), ("tipo", "string", "Observación, Criterio de metrado, Consulta, Referencia o Medición (opcional)")),
                Ejecutar = async a =>
                {
                    var lv = Libro(); await Task.CompletedTask;
                    // sin crear un dato: en una celda con fórmula descompuesta (J368.1, .2…) un J368 nuevo taparía sus reglas en el panel
                    var d = lv.DatoPorClave(S(a, "celda"), false) ?? throw new ArgumentException("Celda no válida.");
                    var clave = d.Hoja + "!" + d.Ref;      // las notas son de la celda entera, como en el panel
                    var texto = S(a, "texto") ?? "";
                    if (string.IsNullOrWhiteSpace(texto)) lv.PonerNota(clave, "", Cliente.Nombre);
                    else lv.AgregarNota(clave, S(a, "titulo"), TiposNota.Todos.FirstOrDefault(t => string.Equals(t, S(a, "tipo"), StringComparison.OrdinalIgnoreCase)) ?? TiposNota.Observacion, texto, Cliente.Nombre);
                    Refrescar();
                    return string.IsNullOrWhiteSpace(texto) ? "Notas borradas." : "Nota agregada en " + d.Ref + " (" + (lv.Nota(clave)?.Entradas.Count ?? 0) + " en el historial).";
                },
            },
            new HerramientaVmx
            {
                Nombre = "vmt_secciones_cambios", Titulo = "Cambios de secciones", SoloLectura = true,
                Descripcion = "Compara la hoja de secciones del Excel con las marcas del usuario en los dibujos abiertos en AutoCAD: cambios (estado antes y después, comentario, qué hacer, fecha de la marca), área por estado antes y después, avance por corredor, marcas sin fila, trazos que ya no miden lo que dice el reporte y corredores sin dibujo abierto. No cambia nada.",
                Ejecutar = async _ =>
                {
                    var h = HojaSecciones.Requerir();
                    var (plan, dibujos, ab) = await h.Comparar();
                    var avance = ReporteSecciones.Avance(h.Filas, dibujos);
                    return new
                    {
                        libro = h.Wb.Name, hoja = h.Ws.Name, secciones = h.Filas.Count, cambios = plan.Cambios,
                        areaPorEstado = ReporteSecciones.Areas(h.Filas, plan.Cambios.Where(c => c.Tipo != CambioSeccion.Medir)).ToDictionary(x => x.Key, x => new { antes = x.Value[0], despues = x.Value[1] }),
                        sinFila = plan.SinFila, trazoDistinto = plan.TrazoDistinto.Take(200), totalTrazoDistinto = plan.TrazoDistinto.Count, avisos = plan.Avisos.Take(200),
                        avance, corredoresSinDibujo = avance.Where(a => a.Dibujo.Length == 0).Select(a => a.Corredor), avisoConector = ab.Aviso,
                    };
                },
            },
            new HerramientaVmx
            {
                Nombre = "vmt_secciones_aplicar", Titulo = "Pasar cambios de secciones", Destructiva = true,
                Descripcion = "Escribe en la hoja de secciones las marcas indicadas (estado, estado calculado, comentario, fecha y atendido), con respaldo del libro, y las marca como atendidas en el dibujo. No mide ni cambia longitudes. Úsalo solo después de mostrar al usuario la lista de vmt_secciones_cambios y recibir su visto bueno. No guarda el libro ni los dibujos.",
                Esquema = new JsonObject
                {
                    ["type"] = "object", ["required"] = new JsonArray("confirmado", "secciones"),
                    ["properties"] = new JsonObject
                    {
                        ["confirmado"] = new JsonObject { ["type"] = "boolean", ["description"] = "true solo si el usuario vio la lista y aceptó pasarla" },
                        ["secciones"] = new JsonObject
                        {
                            ["type"] = "array",
                            ["items"] = new JsonObject
                            {
                                ["type"] = "object", ["required"] = new JsonArray("corredor", "seccion", "fecha"),
                                ["properties"] = new JsonObject
                                {
                                    ["corredor"] = new JsonObject { ["type"] = "string" }, ["seccion"] = new JsonObject { ["type"] = "string" },
                                    ["fecha"] = new JsonObject { ["type"] = "string", ["description"] = "La que devolvió vmt_secciones_cambios: si el usuario volvió a marcar, no se pasa (vacía en 'Marca quitada')" },
                                    ["respuesta"] = new JsonObject { ["type"] = "string", ["description"] = "Qué se hizo, en una frase" },
                                    ["atendida"] = new JsonObject { ["type"] = "boolean", ["description"] = "false = queda Por atender (por defecto true)" },
                                },
                            },
                        },
                    },
                },
                Ejecutar = async a =>
                {
                    if (!B(a, "confirmado")) throw new InvalidOperationException("Muestra antes la lista de cambios al usuario y espera su visto bueno (confirmado = true).");
                    if (!a.TryGetProperty("secciones", out var js) || js.ValueKind != JsonValueKind.Array || js.GetArrayLength() == 0) throw new ArgumentException("Indica las secciones.");
                    var h = HojaSecciones.Requerir();
                    var (plan, _, _) = await h.Comparar();
                    var l = new List<CambioSeccion>(); var at = new HashSet<CambioSeccion>(); var no = new List<string>();
                    foreach (var x in js.EnumerateArray())
                    {
                        string cor = S(x, "corredor") ?? "", sec = S(x, "seccion") ?? "";
                        var c = plan.Cambios.FirstOrDefault(p => string.Equals(p.Corredor, cor, StringComparison.OrdinalIgnoreCase) && ReporteSecciones.Clave(p.Seccion) == ReporteSecciones.Clave(sec));
                        if (c == null) { no.Add(cor + " " + sec + ": no tiene cambios"); continue; }
                        if (c.Fecha != (S(x, "fecha") ?? "")) { no.Add(cor + " " + sec + ": el usuario la volvió a marcar; vuelve a mostrarle el cambio"); continue; }
                        if (l.Contains(c)) continue;
                        c.Respuesta = MarcaSeccion.Limpio(S(x, "respuesta") ?? c.Respuesta);
                        l.Add(c);
                        if (S(x, "atendida") != "false") at.Add(c);
                    }
                    var antes = ReporteSecciones.Areas(h.Filas, l).ToDictionary(x => x.Key, x => new { antes = x.Value[0], despues = x.Value[1] });
                    return new { resultado = await h.Aplicar(l, at), areaPorEstado = antes, noPasadas = no };
                },
            },
            new HerramientaVmx
            {
                Nombre = "vmt_secciones_ir", Titulo = "Ir a una sección",
                Descripcion = "Selecciona la fila de una sección en Excel y la encuadra en su dibujo, si está abierto. Cambia la vista del usuario: úsalo cuando lo pida.",
                Esquema = ObjReq(new[] { "seccion" }, ("corredor", "string", "Corredor; se puede omitir si la progresiva aparece una sola vez"), ("seccion", "string", "Progresiva, por ejemplo 222+340.00")),
                Ejecutar = async a =>
                {
                    var h = HojaSecciones.Requerir();
                    var f = ReporteSecciones.Buscar(h.Filas, S(a, "corredor"), S(a, "seccion")) ?? throw new ArgumentException("La sección no tiene una fila única en la hoja " + h.Ws.Name + ".");
                    string oculta = "";
                    await Vmx.EnMacro(() => oculta = h.IrA(f));
                    return (await h.Ver(f, null, false) + " " + oculta).Trim();
                },
            },
            new HerramientaVmx
            {
                Nombre = "vmt_ir", Titulo = "Ir a la celda / objetos",
                Descripcion = "Selecciona la celda en Excel y, con objetos=true, selecciona y encuadra en AutoCAD los objetos de esa celda (o los handles dados). Cambia la vista del usuario: úsalo cuando lo pida.",
                Esquema = Obj(("celda", "string", "Celda"), ("objetos", "boolean", "También en AutoCAD"), ("handles", "string[]", "Handles de objetos")),
                Ejecutar = async a =>
                {
                    var lv = Libro();
                    var hs = L(a, "handles");
                    var k = S(a, "celda");
                    CeldaProyecto cp = null;
                    if (k != null)
                    {
                        var d = lv.DatoPorClave(k, false) ?? throw new ArgumentException("Celda no válida.");
                        cp = lv.Celda(d);
                        await Vmx.EnMacro(() => Vmx.IrACelda(lv, d.Fila, d.Col));
                        if (B(a, "objetos") && hs.Count == 0 && lv.Celda(d) != null)
                        {
                            if (!lv.Resultados.ContainsKey(d.Clave)) { await LibroConCad(); await lv.Evaluar(new[] { d }); }
                            if (lv.Resultados.TryGetValue(d.Clave, out var r)) hs = r.Handles;
                        }
                    }
                    if (hs.Count == 0) return k != null ? "Celda seleccionada." : "Sin celda ni objetos.";
                    await LibroConCad();
                    return await LibroVmt.Cad.Ir(hs, false, (await lv.OrigenDe(cp)).dibujo);
                },
            },
            new HerramientaVmx
            {
                Nombre = "vmt_revision_grupos", Titulo = "Grupos de revisión de celdas", SoloLectura = true,
                Descripcion = "Lista los grupos de revisión celda por celda guardados en el libro, con el resumen por estado de celda (Pendiente, Por verificar, Observada, Observada (error), Corregida, Aprobada, No aplica) y, si se pide, sus celdas con el título de su última nota.",
                Esquema = Obj(("grupo", "string", "Nombre o id de un grupo concreto (opcional)"), ("conItems", "boolean", "Incluir todas las celdas del grupo")),
                Ejecutar = async a =>
                {
                    var lv = Libro(); await Task.CompletedTask;
                    var filtro = S(a, "grupo");
                    bool conItems = B(a, "conItems");
                    var gs = lv.Internos.GruposRevision.Where(g => string.IsNullOrEmpty(filtro)
                        || string.Equals(g.Id, filtro, StringComparison.OrdinalIgnoreCase)
                        || string.Equals(g.Nombre, filtro, StringComparison.OrdinalIgnoreCase)).ToList();
                    return gs.Select(g =>
                    {
                        var r = RevisionCeldas.Resumir(g.Items);
                        return new
                        {
                            id = g.Id, nombre = g.Nombre, partida = g.Partida, hoja = g.Hoja, actualizado = g.Actualizado, reune = g.Incluye,
                            resumen = new { r.Total, r.PorRevisar, r.Pendiente, r.PorVerificar, r.Observada, r.Error, r.Corregida, r.Aprobada, r.NoAplica, r.SinEstado, completa = r.Completa },
                            items = conItems ? g.Items.Select(x => new
                            {
                                id = x.Id, x.Etiqueta, x.Partida, x.Elemento, x.Columna, valor = x.ValorTexto, estado = EstadoCelda.Visible(x),
                                ultimaNota = lv.NotasDeCelda(VentanaRevision.ClaveBase(x.Id)).Select(n => n.e.Titulo).FirstOrDefault(),
                            }).ToList() : null,
                        };
                    }).ToList();
                },
            },
            new HerramientaVmx
            {
                Nombre = "vmt_revision_marcar", Titulo = "Marcar estado de celdas en revisión",
                Descripcion = "Pone el estado de una o varias celdas de un grupo de revisión: Observada (duda, amarillo), Error (observada grave, rojo), Aprobada (verde), No aplica (gris), Corregida (azul), Pendiente (naranja, a mano aunque tenga dato), Sin estado (sin etapa ni color, vuelve el relleno original) o Quitar (vuelve a Pendiente si no tiene dato, o Por verificar, lila). El estado es uno solo por celda y se copia a todos los grupos que la tengan. Con nota, agrega una nota a la celda (opcional: el estado no depende de las notas). Pinta las celdas salvo pintar=false.",
                Esquema = ObjReq(new[] { "grupo", "celdas", "estado" }, ("grupo", "string", "Nombre o id del grupo de revisión"), ("celdas", "string[]", "Celdas: F755 o Hoja!F755"),
                                 ("estado", "string", "Observada | Error | Aprobada | No aplica | Corregida | Quitar"),
                                 ("nota", "string", "Texto de la nota (Markdown; la primera línea es el título si no se da titulo)"), ("titulo", "string", "Título de la nota"),
                                 ("pintar", "boolean", "Cambiar color de celda en Excel (por defecto true)")),
                Ejecutar = async a =>
                {
                    var lv = Libro();
                    var nom = S(a, "grupo");
                    var g = lv.Internos.GruposRevision.FirstOrDefault(x => string.Equals(x.Id, nom, StringComparison.OrdinalIgnoreCase) || string.Equals(x.Nombre, nom, StringComparison.OrdinalIgnoreCase))
                        ?? throw new ArgumentException("No existe el grupo de revisión: " + nom);
                    var est = (S(a, "estado") ?? "").Trim();
                    var accion = string.Equals(est, "Error", StringComparison.OrdinalIgnoreCase) || string.Equals(est, "Alerta", StringComparison.OrdinalIgnoreCase) ? EstadoCelda.AccionError
                               : est.Length == 0 || est.StartsWith("Quit", StringComparison.OrdinalIgnoreCase) ? EstadoCelda.AccionQuitar
                               : EstadoCelda.Normalizar(est);
                    if (accion.Length == 0) throw new ArgumentException("Estado no válido: " + est + ". Usa Observada, Error, Aprobada, No aplica, Corregida, Pendiente, Sin estado o Quitar.");
                    var nota = S(a, "nota"); var titulo = S(a, "titulo");
                    bool pintar = S(a, "pintar") != "false";
                    int n = 0;
                    await Vmx.EnMacro(() =>
                    {
                        var items = new List<ItemRevision>();
                        foreach (var k0 in L(a, "celdas"))
                        {
                            var k = k0.Contains("!") ? k0 : lv.Hoja + "!" + k0;
                            var it = g.Item(k);
                            if (it == null)
                            {
                                var et = k.Substring(k.LastIndexOf('!') + 1);
                                it = new ItemRevision { Id = k, Etiqueta = et, Partida = g.Partida, Esquema = 3, Repintar = true };
                                var otra = RevisionCeldas.Apariciones(lv.Internos.GruposRevision, k).FirstOrDefault();
                                if (otra != null) RevisionCeldas.CopiarEstado(otra, it);
                                g.Items.Add(it);
                            }
                            items.Add(it);
                        }
                        n = RevisionExcel.Marcar(lv, items, accion, Cliente.Nombre, pintar);
                        if (!string.IsNullOrWhiteSpace(nota))
                            foreach (var it in items)
                                lv.AgregarNota(it.Id, new BorradorNota { Titulo = titulo ?? "", Texto = nota, Tipo = TiposNota.Observacion }, null, EstadoCelda.Visible(it), false);
                        lv.Guardar();
                    });
                    VentanaRevision.RefrescarSiAbierta();
                    return n + " celda(s) actualizadas en el grupo «" + g.Nombre + "».";
                },
            },
        };
    }
}
