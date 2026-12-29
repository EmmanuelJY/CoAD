// Cambios en objetos vinculados (VMX-08): vigila las ediciones del dibujo y muestra en la cinta a qué celda del Excel
// pertenece el objeto seleccionado. El índice handle → celdas lo da el complemento de Excel (7791) y se guarda en memoria,
// así los eventos de AutoCAD solo consultan un diccionario (sin llamadas HTTP dentro de ellos). No escribe nada en el DWG.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using AcCore = Autodesk.AutoCAD.ApplicationServices.Core.Application;

namespace VinculosMetrado
{
    /// <summary>Preferencias del conector en %APPDATA%\VinculosMetrado\conector.json.</summary>
    public sealed class PrefConector
    {
        public string ModoCambios { get; set; } = "Confirmacion";   // Confirmacion · Desactivado
        public string UltimaOpcion { get; set; } = "Aprobar";       // Aprobar · Pendiente · Omitir
        public bool SoloPartida { get; set; }                      // VMTSEC: en el dibujo, solo la partida que se revisa
        public bool AvanzarAlMarcar { get; set; } = true;           // VMTSEC: tras poner un estado pasa a la siguiente sección

        static string Ruta => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "VinculosMetrado", "conector.json");

        public static PrefConector Cargar()
        {
            try { if (File.Exists(Ruta)) return JsonSerializer.Deserialize<PrefConector>(File.ReadAllText(Ruta)) ?? new PrefConector(); }
            catch { }
            return new PrefConector();
        }

        public void Guardar()
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(Ruta));
                File.WriteAllText(Ruta, JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true }));
            }
            catch (System.Exception ex) { Plugin.Log("preferencias del conector: " + ex.Message); }
        }

        public bool ConConfirmacion => !string.Equals(ModoCambios, "Desactivado", StringComparison.OrdinalIgnoreCase);
    }

    public static class Vigilante
    {
        public sealed class Vinculo
        {
            public string c { get; set; } = "";   // clave de la celda: "M. PTE 05!J368.1"
            public string p { get; set; } = "";   // partida · elemento · columna
            public string e { get; set; } = "";   // estado de revisión del objeto en esa celda
            public string r { get; set; } = "";   // estado de la regla
            public double? v { get; set; }        // último valor guardado del objeto
        }

        public static PrefConector Pref = PrefConector.Cargar();
        /// <summary>Cuenta altas, cambios y borrados en los dibujos: invalida la caché de objetos leídos.</summary>
        public static long Cambios;
        /// <summary>Los eventos del dibujo están enganchados: sin ellos no se usa la caché de objetos.</summary>
        public static bool Activo;

        /// <summary>Copia instantánea del índice en memoria (handle → celdas vinculadas) para importar en VMTREV sin bloquear Excel.</summary>
        public static Dictionary<string, List<(string Clave, string Partida, string Elemento)>> TodoElIndice()
        {
            var src = indice;
            var res = new Dictionary<string, List<(string, string, string)>>(StringComparer.OrdinalIgnoreCase);
            if (src == null) return res;
            foreach (var kv in src)
            {
                var lista = new List<(string, string, string)>();
                foreach (var v in kv.Value)
                {
                    var partes = (v.p ?? "").Split(new[] { " · " }, StringSplitOptions.None);
                    string part = partes.Length > 0 ? partes[0].Trim() : "";
                    string elem = partes.Length > 1 ? string.Join(" · ", partes.Skip(1)).Trim() : v.p ?? "";
                    lista.Add((v.c ?? "", part, elem));
                }
                if (lista.Count > 0) res[kv.Key] = lista;
            }
            return res;
        }

        // el índice se reemplaza entero (nunca se modifica en sitio): los eventos lo leen sin cerrojos
        static volatile Dictionary<string, List<Vinculo>> indice = new Dictionary<string, List<Vinculo>>(StringComparer.OrdinalIgnoreCase);
        static volatile string dwgLibro = "", libro = "", firma = "";
        static volatile bool excelConectado;
        static Timer reloj;
        static int ocupado;
        static readonly System.Net.Http.HttpClient Http = new System.Net.Http.HttpClient { Timeout = TimeSpan.FromSeconds(4) };

        static readonly HashSet<string> pendientes = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        static Document docPendiente;
        static volatile bool revisar, refrescarCinta;
        static readonly HashSet<Document> enganchados = new HashSet<Document>();

        // comandos que modifican objetos pero no son una edición a aprobar
        static readonly HashSet<string> Ignorar = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        { "UNDO", "U", "REDO", "MREDO", "QSAVE", "SAVE", "SAVEAS", "REGEN", "REGENALL", "OPEN", "CLOSE", "AUDIT", "RECOVER", "PURGE", "-PURGE" };

        public static void Iniciar()
        {
            var dm = AcCore.DocumentManager;
            foreach (Document d in dm) Enganchar(d);
            dm.DocumentCreated += (s, e) => Enganchar(e.Document);
            dm.DocumentToBeDestroyed += (s, e) => Soltar(e.Document);
            dm.DocumentActivated += (s, e) => refrescarCinta = true;
            AcCore.Idle += AlIdle;
            reloj = new Timer(_ => Refrescar(), null, 3000, 8000);
            Activo = true;
        }

        static void Enganchar(Document d)
        {
            if (d == null || !enganchados.Add(d)) return;
            d.CommandWillStart += AlEmpezar;
            d.CommandEnded += AlTerminar;
            d.CommandCancelled += AlCancelar;
            d.CommandFailed += AlCancelar;
            d.ImpliedSelectionChanged += AlSeleccionar;
            d.Database.ObjectModified += AlModificar;
            d.Database.ObjectAppended += AlCambiarDibujo;
            d.Database.ObjectErased += AlCambiarDibujo;
        }

        static void AlCambiarDibujo(object s, EventArgs e) => Interlocked.Increment(ref Cambios);

        static void Soltar(Document d)
        {
            if (d == null || !enganchados.Remove(d)) return;
            try
            {
                d.CommandWillStart -= AlEmpezar; d.CommandEnded -= AlTerminar; d.CommandCancelled -= AlCancelar; d.CommandFailed -= AlCancelar;
                d.ImpliedSelectionChanged -= AlSeleccionar; d.Database.ObjectModified -= AlModificar;
                d.Database.ObjectAppended -= AlCambiarDibujo; d.Database.ObjectErased -= AlCambiarDibujo;
            }
            catch { }
        }

        // ------------------------------------------------------------------ índice desde Excel

        /// <summary>Pide al complemento de Excel el índice de vínculos (en un hilo aparte; nunca en el de AutoCAD).</summary>
        public static void Refrescar()
        {
            if (Interlocked.Exchange(ref ocupado, 1) == 1) return;
            try
            {
                var cuerpo = JsonSerializer.Serialize(new
                {
                    jsonrpc = "2.0", id = 1, method = "tools/call",
                    @params = new { name = "vmt_desde_cad", arguments = new { accion = "indice_vinculos", desde = firma } },
                });
                string texto;
                try
                {
                    var r = Http.PostAsync("http://localhost:" + Comandos.PuertoExcel() + "/mcp", new System.Net.Http.StringContent(cuerpo, System.Text.Encoding.UTF8, "application/json")).GetAwaiter().GetResult();
                    using (var j = JsonDocument.Parse(r.Content.ReadAsStringAsync().GetAwaiter().GetResult()))
                    {
                        var res = j.RootElement.GetProperty("result");
                        if (res.TryGetProperty("isError", out var er) && er.GetBoolean()) return;   // Excel ocupado: se queda el índice anterior
                        texto = res.GetProperty("content")[0].GetProperty("text").GetString();
                    }
                }
                catch
                {
                    // Excel cerrado o sin el complemento: sin índice
                    if (excelConectado || indice.Count > 0) { indice = new Dictionary<string, List<Vinculo>>(StringComparer.OrdinalIgnoreCase); firma = ""; refrescarCinta = true; }
                    excelConectado = false;
                    return;
                }
                excelConectado = true;
                using (var d = JsonDocument.Parse(texto))
                {
                    var o = d.RootElement;
                    if (!o.TryGetProperty("ok", out var ok) || !ok.GetBoolean())
                    {
                        if (indice.Count > 0) { indice = new Dictionary<string, List<Vinculo>>(StringComparer.OrdinalIgnoreCase); refrescarCinta = true; }
                        libro = ""; firma = "";
                        return;
                    }
                    dwgLibro = o.TryGetProperty("dwg", out var dw) ? dw.GetString() ?? "" : "";
                    if (o.TryGetProperty("igual", out var ig) && ig.GetBoolean()) return;
                    var nuevo = new Dictionary<string, List<Vinculo>>(StringComparer.OrdinalIgnoreCase);
                    if (o.TryGetProperty("objetos", out var obj) && obj.ValueKind == JsonValueKind.Object)
                        foreach (var p in obj.EnumerateObject())
                            nuevo[p.Name] = p.Value.Deserialize<List<Vinculo>>() ?? new List<Vinculo>();
                    libro = o.TryGetProperty("libro", out var lb) ? lb.GetString() ?? "" : "";
                    firma = o.TryGetProperty("firma", out var fi) ? fi.GetString() ?? "" : "";
                    indice = nuevo;
                    refrescarCinta = true;
                }
            }
            catch (System.Exception ex) { Plugin.Log("índice de vínculos: " + ex.Message); }
            finally { Interlocked.Exchange(ref ocupado, 0); }
        }

        /// <summary>Pide el índice otra vez pronto (tras marcar un cambio).</summary>
        public static void RefrescarPronto() { try { reloj?.Change(1500, 8000); } catch { } }

        /// <summary>El dibujo activo es el de los vínculos del libro (o el libro aún no tiene uno).</summary>
        static bool MismoDwg(Document d) =>
            d != null && (string.IsNullOrEmpty(dwgLibro) || string.Equals(dwgLibro, Path.GetFileName(d.Name), StringComparison.OrdinalIgnoreCase));

        public static List<Vinculo> De(string h) => indice.TryGetValue(h, out var l) ? l : null;

        // ------------------------------------------------------------------ ediciones

        static void AlEmpezar(object s, CommandEventArgs e)
        {
            // VMTMARCAR es el aviso de los cambios del comando anterior: no los borra
            if (string.Equals(e.GlobalCommandName, "VMTMARCAR", StringComparison.OrdinalIgnoreCase)) return;
            lock (pendientes) pendientes.Clear();
        }

        static void AlModificar(object s, ObjectEventArgs e)
        {
            Interlocked.Increment(ref Cambios);
            if (!Pref.ConConfirmacion) return;
            var ind = indice;
            if (ind.Count == 0) return;
            string h;
            try { h = e.DBObject.ObjectId.Handle.ToString(); } catch { return; }
            if (ind.ContainsKey(h)) lock (pendientes) pendientes.Add(h);
        }

        static void AlTerminar(object s, CommandEventArgs e)
        {
            var nombre = e.GlobalCommandName ?? "";
            if (nombre.StartsWith("VMT", StringComparison.OrdinalIgnoreCase) || nombre.StartsWith("MLINK", StringComparison.OrdinalIgnoreCase) || Ignorar.Contains(nombre)) { lock (pendientes) pendientes.Clear(); return; }
            int n; lock (pendientes) n = pendientes.Count;
            if (n == 0 || !Pref.ConConfirmacion) return;
            var d = s as Document;
            if (!MismoDwg(d)) { lock (pendientes) pendientes.Clear(); return; }
            docPendiente = d;
            revisar = true;
        }

        static void AlCancelar(object s, CommandEventArgs e) { lock (pendientes) pendientes.Clear(); }

        static void AlIdle(object s, EventArgs e)
        {
            if (refrescarCinta) { refrescarCinta = false; try { MostrarSeleccion(AcCore.DocumentManager.MdiActiveDocument); } catch { } }
            if (!revisar) return;
            try { if (Convert.ToInt32(AcCore.GetSystemVariable("CMDACTIVE")) != 0) return; } catch { return; }
            revisar = false;
            var d = AcCore.DocumentManager.MdiActiveDocument;
            if (d == null || d != docPendiente) { lock (pendientes) pendientes.Clear(); return; }
            // el aviso va en un comando propio: así la entrada dinámica funciona junto al cursor
            d.SendStringToExecute("_VMTMARCAR ", true, false, false);
        }

        /// <summary>Objetos editados en el último comando (y los vacía).</summary>
        public static List<string> TomarPendientes()
        {
            lock (pendientes) { var l = pendientes.ToList(); pendientes.Clear(); return l; }
        }

        /// <summary>Resumen corto de las celdas de unos objetos: "M. PTE 05!J368.1" o "2 celdas: J368.1, F368".</summary>
        public static string Celdas(IEnumerable<string> handles, int max = 3)
        {
            var cs = handles.Select(De).Where(l => l != null).SelectMany(l => l).Select(v => v.c).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            if (cs.Count == 0) return "";
            if (cs.Count == 1) return cs[0];
            string Corta(string c) { int i = c.LastIndexOf('!'); return i >= 0 ? c.Substring(i + 1) : c; }
            return cs.Count + " celdas: " + string.Join(", ", cs.Take(max).Select(Corta)) + (cs.Count > max ? "…" : "");
        }

        /// <summary>Envía la marca a Excel. Excel responde enseguida y la guarda cuando queda libre.</summary>
        public static string EnviarMarca(List<string> handles, string estado, string origen)
        {
            var cuerpo = JsonSerializer.Serialize(new
            {
                jsonrpc = "2.0", id = 1, method = "tools/call",
                @params = new { name = "vmt_desde_cad", arguments = new { accion = "marcar_cambio", handles, estado, origen } },
            });
            try
            {
                var r = Http.PostAsync("http://localhost:" + Comandos.PuertoExcel() + "/mcp", new System.Net.Http.StringContent(cuerpo, System.Text.Encoding.UTF8, "application/json")).GetAwaiter().GetResult();
                using (var j = JsonDocument.Parse(r.Content.ReadAsStringAsync().GetAwaiter().GetResult()))
                {
                    var res = j.RootElement.GetProperty("result");
                    if (res.TryGetProperty("isError", out var er) && er.GetBoolean()) return res.GetProperty("content")[0].GetProperty("text").GetString();
                }
            }
            catch (System.Exception) { return "Excel con el complemento de vínculos no responde."; }
            // a la vista enseguida en la cinta, sin esperar al próximo índice
            var est = Revision.Normalizar(estado) ?? "";
            foreach (var h in handles) { var l = De(h); if (l != null) foreach (var v in l) v.e = est; }
            refrescarCinta = true;
            RefrescarPronto();
            return null;
        }

        // ------------------------------------------------------------------ inspector en la cinta

        static void AlSeleccionar(object s, EventArgs e) { try { MostrarSeleccion(s as Document); } catch { } }

        static void MostrarSeleccion(Document d)
        {
            if (d == null || !Cinta.HayInspector) return;
            if (!excelConectado) { Cinta.Inspector("Excel sin conectar", "Abre el Excel con el complemento de vínculos", null); return; }
            if (indice.Count == 0 && string.IsNullOrEmpty(libro)) { Cinta.Inspector("Sin libro en Excel", "", null); return; }
            if (!MismoDwg(d)) { Cinta.Inspector("Otro dibujo", "El libro usa " + dwgLibro, "El libro " + libro + " vincula objetos de " + dwgLibro + "; el dibujo activo es " + Path.GetFileName(d.Name) + "."); return; }
            List<string> hs;
            try
            {
                var sel = d.Editor.SelectImplied();
                hs = sel.Status == PromptStatus.OK && sel.Value != null ? sel.Value.GetObjectIds().Take(500).Select(id => id.Handle.ToString()).ToList() : new List<string>();
            }
            catch { hs = new List<string>(); }
            if (hs.Count == 0) { Cinta.Inspector("Selecciona un objeto", "Vínculos de " + (libro.Length > 0 ? libro : "Excel"), null); return; }
            var vinc = hs.Select(h => (h, l: De(h))).Where(x => x.l != null).ToList();
            if (vinc.Count == 0) { Cinta.Inspector("Sin vínculo", hs.Count == 1 ? "Objeto " + hs[0] : hs.Count + " objetos", null); return; }

            var todos = vinc.SelectMany(x => x.l).ToList();
            var linea1 = Celdas(vinc.Select(x => x.h));
            string linea2;
            if (hs.Count == 1)
            {
                var v = todos[0];
                var est = Revision.Normalizar(v.e);
                linea2 = (est != null ? Revision.Icono(est) + " " + est : "Sin marca") + " · regla " + v.r;
            }
            else
            {
                int ap = todos.Count(v => Revision.Normalizar(v.e) == Revision.Aprobado), pe = todos.Count(v => Revision.Normalizar(v.e) == Revision.Pendiente);
                linea2 = vinc.Count + " de " + hs.Count + " vinculados" + (ap > 0 ? " · ✔ " + ap : "") + (pe > 0 ? " · ⚑ " + pe : "");
            }
            var tip = string.Join("\n", todos.Take(8).Select(v => v.c + (v.p.Length > 0 ? " — " + v.p : "") +
                                   (v.v != null ? " · valor " + v.v.Value.ToString("0.###", System.Globalization.CultureInfo.CurrentCulture) : "") +
                                   (Revision.Normalizar(v.e) is string es ? " · " + es : ""))) + (todos.Count > 8 ? "\n…" : "");
            Cinta.Inspector(linea1, linea2, tip);
        }
    }
}
