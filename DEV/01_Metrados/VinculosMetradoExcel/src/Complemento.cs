// Entrada del complemento de Excel: eventos de Excel, acciones de la cinta y pedidos que llegan desde AutoCAD.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using ExcelDna.Integration;
using VinculosMetrado;
using Excel = Microsoft.Office.Interop.Excel;

namespace VinculosMetradoExcel
{
    public sealed class Complemento : IExcelAddIn
    {
        static Escucha escucha;
        static Excel.Application app;

        public void AutoOpen()
        {
            try
            {
                Vmx.IniciarTema();
                app = Vmx.App;
                app.SheetSelectionChange += AlCambiarSeleccion;
                app.WorkbookActivate += wb => { Vmx.Panel?.AlActivar(); Vmx.Cinta?.Invalidar(); ServicioResaltador.NotificarCeldaActiva(true); };
                app.WindowActivate += (wb, w) => { try { Vmx.HwndExcel = w.Hwnd; } catch { } Vmx.Cinta?.Invalidar(); ServicioResaltador.NotificarCeldaActiva(true); };
                Vmx.RecordarVentana();
                Vmx.Pref.AplicarACad();
                app.WorkbookBeforeClose += (Excel.Workbook wb, ref bool cancelar) => { _ = Task.Delay(3000).ContinueWith(_ => Vmx.EnMacro(Vmx.OlvidarCerrados)); try { if (app.Workbooks.Count <= 1) ServicioResaltador.OcultarTemporal(); } catch { } };
                app.WorkbookOpen += AlAbrirLibro;
                app.SheetChange += AlCambiarHoja;
                app.SheetActivate += hoja => { try { VentanaRevision.CeldaCambiada(Vmx.App.ActiveCell); } catch { } RevisarNombreHoja(hoja as Excel.Worksheet); ServicioResaltador.NotificarCeldaActiva(true); };
                app.WorkbookBeforeSave += (Excel.Workbook wb, bool comoUi, ref bool cancelar) => AntesDeGuardar(wb);
                app.WorkbookAfterSave += (wb, ok) => { if (ok) DespuesDeGuardar(wb); };
                // libros que ya estaban abiertos cuando cargó el complemento (Excel abierto con doble clic en el archivo)
                try { foreach (Excel.Workbook wb in app.Workbooks) AlAbrirLibro(wb); } catch { }
                try { escucha = new Escucha(); escucha.Iniciar(Vmx.Pref.Puerto); }
                catch (Exception ex) { Registro.Log("no se pudo abrir el puerto " + Vmx.Pref.Puerto + ": " + ex.Message); escucha = null; }
                if (Vmx.Pref.GuiaVisualCelda) ServicioResaltador.EstablecerActivo(true, false);
                Vmx.EnUi(async () => { await LibroVmt.Cad.Buscar_YConectar(); if (LibroVmt.Cad.Conectado) Vmx.Panel?.TrasConectar(); });
            }
            catch (Exception ex) { Registro.Log("AutoOpen: " + ex); }
        }

        public void AutoClose() { escucha?.Detener(); ServicioResaltador.Detener(); }

        static void AlCambiarSeleccion(object hoja, Excel.Range rango)
        {
            // Guía visual primero (t = 0 ms) antes de actualizar el panel lateral
            ServicioResaltador.NotificarDesdeRango(rango);
            VentanaRevision.CeldaCambiada(rango);
            if (VentanaProcesar.Capturando)
            {   // la fórmula de Procesar toma la referencia; el panel se queda en su celda
                try { VentanaProcesar.Referencia(RefDe(rango, VentanaProcesar.HojaCaptura, VentanaProcesar.SepCaptura)); }
                catch (Exception ex) { Registro.Log("referencia: " + ex.Message); }
                return;
            }
            RevisarNombreHoja(hoja as Excel.Worksheet);
            try
            {
                var ws = hoja as Excel.Worksheet;
                var lvSel = Vmx.Existente(ws?.Parent as Excel.Workbook);
                if (lvSel != null) CopiaMetadatos.ObservarSeleccion(lvSel, rango);
            }
            catch { }
            Vmx.Panel?.AlSeleccionar();
            AccionesSecciones.AlSeleccionar(Estado);
        }

        /// <summary>Referencia A1 relativa de lo elegido ("B3", "B3:B7"); con el nombre de la hoja si no es la de la celda; varias áreas separadas por el separador de lista.</summary>
        internal static string RefDe(Excel.Range r, string hojaCelda, string sepLista)
        {
            var ws = (Excel.Worksheet)r.Worksheet;
            string pre = "";
            if (!string.Equals(ws.Name, hojaCelda, StringComparison.OrdinalIgnoreCase))
                pre = (System.Text.RegularExpressions.Regex.IsMatch(ws.Name, @"^[A-Za-z_][A-Za-z0-9_.]*$") ? ws.Name : "'" + ws.Name.Replace("'", "''") + "'") + "!";
            var partes = new List<string>();
            foreach (Excel.Range a in r.Areas) partes.Add(pre + (string)a.get_Address(false, false, Excel.XlReferenceStyle.xlA1));
            return string.Join(sepLista, partes);
        }

        // ============================================================ conservación: análisis automático, anclas, espejo

        /// <summary>Libro con datos de VMT: se analiza solo, poco después de abrirlo.</summary>
        static void AlAbrirLibro(Excel.Workbook wb)
        {
            try
            {
                if (!Vmx.Pref.AnalizarAlAbrir || wb == null || wb.IsAddin) return;
                var lv = Vmx.Libro(wb);
                if (lv.Origen == null || lv.Analizado) return;
                _ = Task.Delay(400).ContinueWith(_ => Vmx.EnMacro(() => AnalizarSolo(lv, "al abrir")));
            }
            catch (Exception ex) { Registro.Log("al abrir: " + ex.Message); }
        }

        static void AnalizarSolo(LibroVmt lv, string motivo)
        {
            try
            {
                if (lv.Analizado && motivo == "al abrir") return;
                var hoja = !string.IsNullOrEmpty(lv.Hoja) && lv.HojaExiste(lv.Hoja) ? lv.Hoja : lv.HojaExiste(lv.Proyecto.Hoja) ? lv.Proyecto.Hoja : null;
                lv.Analizar(hoja);
                RefrescarPanel(lv);
                var msg = "hoja \"" + lv.Hoja + "\" analizada " + motivo + ": " + lv.Partidas.Count + " partidas, " + lv.Proyecto.Celdas.Count + " reglas, " + lv.Internos.Notas.Count + " notas" +
                          (lv.Avisos.Count > 0 ? " · " + lv.Avisos[0] : "");
                Estado(msg);
                if (lv.Avisos.Count > 0) Registro.Log(motivo + ": " + string.Join(" | ", lv.Avisos));
            }
            catch (Exception ex) { Registro.Log("análisis automático: " + ex.Message); }
        }

        static void RefrescarPanel(LibroVmt lv)
        {
            try { if (Vmx.Panel != null && Vmx.Actual == lv) Vmx.Panel.Mostrar(); } catch { }
        }

        static System.Threading.Timer reloj;
        static readonly Dictionary<LibroVmt, bool> pendientes = new Dictionary<LibroVmt, bool>();   // libro → ¿filas o columnas enteras?

        /// <summary>Cualquier cambio en una hoja de un libro analizado: poco después se leen las anclas (Excel las movió si
        /// se insertaron, borraron o movieron filas, columnas o celdas). Si cambió algo, se vuelve a analizar.</summary>
        static void AlCambiarHoja(object hoja, Excel.Range rango)
        {
            try
            {
                var ws = hoja as Excel.Worksheet;
                var lv = Vmx.Existente(ws?.Parent as Excel.Workbook);
                // Detección discreta de copia y pegado de celdas que tenían notas o vínculos (MLINK 0.7.0)
                if (lv != null && Vmx.Pref.AvisarCopiaMetadatos)
                {
                    var pegado = CopiaMetadatos.DetectarPegado(lv, ws, rango);
                    if (pegado != null)
                        Vmx.Panel?.MostrarAvisoCopia(pegado.Value.origen, pegado.Value.hojaDest, pegado.Value.refsDest);
                }
                if (!Vmx.Pref.AnalizarAlAbrir) return;
                if (lv == null || !lv.Analizado) return;
                bool estructura = false;
                if (string.Equals(ws.Name, lv.Hoja, StringComparison.OrdinalIgnoreCase))
                    estructura = rango.Rows.Count == ws.Rows.Count || rango.Columns.Count == ws.Columns.Count;   // filas o columnas enteras
                if (!estructura && !lv.Internos.HayAnclas) return;
                pendientes[lv] = estructura || (pendientes.TryGetValue(lv, out var ya) && ya);
                reloj?.Dispose();
                reloj = new System.Threading.Timer(_ => Vmx.EnMacro(RevisarPendiente), null, 1200, System.Threading.Timeout.Infinite);
            }
            catch (Exception ex) { Registro.Log("cambio de hoja: " + ex.Message); }
        }

        static void RevisarPendiente()
        {
            var l = pendientes.ToList();
            pendientes.Clear();
            foreach (var kv in l) Revisar(kv.Key, kv.Value);
        }

        static void Revisar(LibroVmt lv, bool estructura)
        {
            try
            {
                int n = lv.Reanclar();    // reanaliza si algo se movió
                if (n > 0) { RefrescarPanel(lv); VentanaRevision.RefrescarSiAbierta(); Estado(n + " vínculo(s), nota(s), avance(s) o revisiones siguieron a su celda."); }
                else if (estructura) AnalizarSolo(lv, "por filas o columnas insertadas o borradas");
            }
            catch (Exception ex) { Registro.Log("revisar anclas: " + ex.Message); }
        }

        /// <summary>La hoja analizada cambió de nombre (se reconoce por su nombre de código, que no cambia).</summary>
        static void RevisarNombreHoja(Excel.Worksheet ws)
        {
            try
            {
                if (ws == null) return;
                var lv = Vmx.Existente(ws.Parent as Excel.Workbook);
                if (lv == null || !lv.Analizado || string.IsNullOrEmpty(lv.HojaCodigo)) return;
                if (ws.CodeName != lv.HojaCodigo || string.Equals(ws.Name, lv.Hoja, StringComparison.Ordinal)) return;
                var antes = lv.Hoja;
                _ = Vmx.EnMacro(() =>
                {
                    if (lv.Reanclar() == 0 || !string.Equals(lv.Hoja, ws.Name, StringComparison.OrdinalIgnoreCase))
                    {
                        // sin anclas en esa hoja: se sigue por el nombre de código
                        lv.Proyecto.Hoja = ws.Name;
                        lv.Analizar(ws.Name);
                    }
                    RefrescarPanel(lv);
                    Estado("la hoja \"" + antes + "\" ahora se llama \"" + lv.Hoja + "\"; los vínculos la siguen.");
                });
            }
            catch (Exception ex) { Registro.Log("nombre de hoja: " + ex.Message); }
        }

        static bool TieneDatos(LibroVmt lv) =>
            lv != null && (lv.Origen != null || lv.Proyecto.Celdas.Count > 0 || lv.Internos.Notas.Count > 0 || lv.Internos.Avance.Count > 0 || lv.Internos.GruposRevision.Count > 0);

        /// <summary>Antes de guardar: anclas al día y datos escritos en el libro, para que lo guardado coincida con las celdas.</summary>
        static void AntesDeGuardar(Excel.Workbook wb)
        {
            try
            {
                var lv = Vmx.Existente(wb);
                if (!TieneDatos(lv) || guardando || lv.Copiando) return;
                guardando = true;
                // sin reanalizar aquí (el análisis hace SaveCopyAs): solo claves al día; el análisis queda para después
                int n = 0;
                try { n = Anclas.Reanclar(lv); } catch (Exception ex) { Registro.Log("reanclar al guardar: " + ex.Message); }   // los datos se escriben igual
                lv.Guardar();
                if (n > 0 && lv.Analizado) _ = Task.Delay(500).ContinueWith(_ => Vmx.EnMacro(() => AnalizarSolo(lv, "después de guardar")));
            }
            catch (Exception ex) { Registro.Log("antes de guardar: " + ex.Message); }
            finally { guardando = false; }
        }

        static bool guardando;

        /// <summary>Después de guardar: copia de los datos en &lt;libro&gt;.vmx.json (sirve si el libro se guarda como .xls o pierde la parte).</summary>
        static void DespuesDeGuardar(Excel.Workbook wb)
        {
            try
            {
                if (!Vmx.Pref.EspejoJson) return;
                var lv = Vmx.Existente(wb);
                if (!TieneDatos(lv) || lv.Copiando) return;
                Almacen.EscribirEspejo(wb.FullName, lv.Internos);
            }
            catch (Exception ex) { Registro.Log("espejo: " + ex.Message); }
        }

        // ============================================================ cinta

        public static void Accion(string id) => Vmx.EnUi(() => Ejecutar(id));

        static async Task Ejecutar(string id)
        {
            try
            {
                switch (id)
                {
                    case "analizar": Analizar(); break;
                    case "definirPartida": VentanaRangos.Abrir(); break;
                    case "perfiles": VentanaPerfiles.Abrir(); break;
                    case "copiarMeta": CopiarMetadatos(); break;
                    case "pegarMeta": PegarMetadatos(); break;
                    case "conectar":
                        if (!Vmx.PanelVisible) Vmx.MostrarPanel(true);
                        await Vmx.Panel.BuscarCad();
                        break;
                    case "proponer": await Proponer(); break;
                    case "medir": await MedirPartida(); break;
                    case "medirTodo": await MedirHoja(); break;
                    case "escribir": await EscribirPartida(); break;
                    case "informe": Informe(); break;
                    case "ir":
                        if (!Vmx.PanelVisible) Vmx.MostrarPanel(true);
                        await IrAObjetosDeCelda();
                        break;
                    case "celdasCad": await CeldasDeSeleccionCad(); break;
                    case "procesar": await AbrirProcesar(); break;
                    case "revision": VentanaRevision.Abrir(); break;
                    case "secVer": await AccionesSecciones.Ver(Estado); break;
                    case "secSiguiente": await AccionesSecciones.Siguiente(Estado); break;
                    case "secCambios": VentanaSecciones.Abrir(); break;
                    case "config": VentanaConfig.Abrir(); break;
                    case "version": await InfoVersion.Mostrar(); break;
                    case "ayuda": Ayuda(); break;
                }
            }
            catch (Exception ex)
            {
                Registro.Log(id + ": " + ex);
                Mensaje(ex.Message, MessageBoxImage.Warning);
            }
        }

        static LibroVmt Requerir(bool analizado = true)
        {
            var lv = Vmx.Actual ?? throw new InvalidOperationException("Abre el libro del metrado.");
            if (analizado && !lv.Analizado) Analizar();
            return lv;
        }

        static void Analizar()
        {
            var lv = Vmx.Actual ?? throw new InvalidOperationException("Abre el libro del metrado.");
            app.StatusBar = "VMT: analizando partidas…";
            try { lv.Analizar(null); }   // la hoja activa si tiene partidas; si no, la última analizada o la primera "M. …"
            finally { app.StatusBar = false; }
            if (!Vmx.PanelVisible) Vmx.MostrarPanel(true);
            Vmx.Panel?.Mostrar();
            var msg = "Hoja \"" + lv.Hoja + "\": " + lv.Partidas.Count + " partidas, " + lv.Datos.Count + " datos, " + lv.Proyecto.Celdas.Count + " reglas" +
                      (lv.Origen != null && lv.Origen != "libro" ? " (importadas de " + lv.Origen + ")" : "") + ".";
            if (lv.Avisos.Count > 0) msg += "\n\n" + string.Join("\n", lv.Avisos.Take(10));
            app.StatusBar = "VMT: " + msg.Split('\n')[0];
            _ = Task.Delay(6000).ContinueWith(_ => Vmx.EnMacro(() => app.StatusBar = false));
            if (lv.Avisos.Count > 0) Mensaje(msg, MessageBoxImage.Information);
        }

        static PartidaXl PartidaActual(LibroVmt lv)
        {
            var c = app.ActiveCell;
            if (c == null || !string.Equals(((Excel.Worksheet)c.Worksheet).Name, lv.Hoja, StringComparison.OrdinalIgnoreCase)) return null;
            return lv.PartidaDe(c.Row);
        }

        public static async Task Proponer()
        {
            if (!Vmx.Pref.CriteriosRegla) throw new InvalidOperationException("El sistema de reglas por criterio se retiró en MLINK 0.8.1: los objetos de cada celda se eligen a mano.");
            var lv = Requerir();
            var p = PartidaActual(lv) ?? throw new InvalidOperationException("Coloca el cursor dentro de una partida.");
            await AsegurarCad();
            int n = await lv.Proponer(lv.DatosDe(p));
            await lv.Evaluar(lv.DatosDe(p), false);
            Vmx.Panel?.Mostrar();
            Estado(n + " regla(s) propuestas en " + p.Codigo + ". Revísalas y confirma las correctas.");
        }

        public static async Task MedirPartida()
        {
            var lv = Requerir();
            var p = PartidaActual(lv) ?? throw new InvalidOperationException("Coloca el cursor dentro de una partida.");
            await AsegurarCad();
            lv.RefrescarValores(lv.DatosDe(p));
            int n = await lv.Evaluar(lv.DatosDe(p), false);
            Vmx.Panel?.Mostrar();
            Estado(n + " celda(s) medidas en " + p.Codigo + ".");
            app.Calculate();
        }

        static async Task MedirHoja()
        {
            var lv = Requerir();
            await AsegurarCad();
            var ds = lv.Partidas.SelectMany(lv.DatosDe).ToList();
            lv.RefrescarValores(ds);
            int n = await lv.Evaluar(ds, false);
            Vmx.Panel?.Mostrar();
            int dif = ds.Count(d => lv.Estado(d) == EstadoDato.Difiere);
            Estado(n + " celda(s) medidas en la hoja · " + dif + " difieren del dibujo.");
            app.Calculate();
        }

        static async Task EscribirPartida()
        {
            var lv = Requerir();
            var p = PartidaActual(lv) ?? throw new InvalidOperationException("Coloca el cursor dentro de una partida.");
            await AsegurarCad();
            var ds = lv.DatosDe(p).Where(d => lv.Celda(d)?.Regla.Estado == EstadoRegla.Confirmada).ToList();
            lv.RefrescarValores(ds);      // la lista de cambios muestra lo que hay ahora en la celda
            await lv.Evaluar(ds, false);
            var cambian = ds.Where(d => lv.Resultados.TryGetValue(d.Clave, out var r) && r.Valor != null && Math.Abs(r.Valor.Value - d.Valor) > 1e-9).ToList();
            if (cambian.Count == 0) { Estado("Nada que escribir en " + p.Codigo + ": las confirmadas ya coinciden con el dibujo."); return; }
            var sb = new StringBuilder("Se escribirán " + cambian.Count + " celda(s) confirmadas de " + p.Codigo + ":\n\n");
            foreach (var d in cambian.Take(15)) sb.AppendLine(d.Etiqueta + ":  " + d.Valor.ToString("0.###") + "  →  " + lv.Resultados[d.Clave].Valor.Value.ToString("0.###"));
            if (cambian.Count > 15) sb.AppendLine("…");
            sb.AppendLine("\nAntes de la primera escritura se guarda un respaldo idéntico del archivo.");
            if (MessageBox.Show(sb.ToString(), "Vínculos de metrado", MessageBoxButton.OKCancel, MessageBoxImage.Question) != MessageBoxResult.OK) return;
            int n = lv.EscribirMedidos(cambian, true, Vmx.Pref.PintarAzul);
            Vmx.Panel?.Mostrar();
            Estado(n + " celda(s) escritas" + (lv.Respaldo != null ? " · respaldo en " + Path.GetFileName(Path.GetDirectoryName(lv.Respaldo)) : "") + ". Guarda el libro cuando lo revises.");
        }

        static void Informe()
        {
            var lv = Requerir();
            var dir = Path.GetDirectoryName(lv.Ruta);
            if (string.IsNullOrEmpty(dir)) dir = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
            var ruta = Path.Combine(dir, Path.GetFileNameWithoutExtension(lv.Wb.Name) + "_vinculos_" + DateTime.Now.ToString("yyyyMMdd_HHmm") + ".csv");
            File.WriteAllText(ruta, lv.InformeCsv(), new UTF8Encoding(true));
            Estado("Informe guardado: " + ruta);
        }

        static async Task IrAObjetosDeCelda()
        {
            await AsegurarCad();
            Vmx.Panel?.Mostrar();
            await Task.Delay(50);
            var lv = Requerir();
            var cAct = app.ActiveCell;
            if (cAct == null) { Estado("Selecciona una celda del metrado."); return; }
            var wsAct = (Excel.Worksheet)cAct.Worksheet;
            var claveAct = wsAct.Name + "!" + RefXl.Ref(cAct.Row, cAct.Column);
            // Reunir todas las reglas/fichas de la celda activa (celda base y sub-celdas .1, .2…)
            var celdasP = lv.Proyecto.Celdas.Where(cp => string.Equals(VentanaRevision.ClaveBase(cp.Clave), claveAct, StringComparison.OrdinalIgnoreCase)).ToList();
            if (celdasP.Count == 0) { Estado("La celda activa no tiene vínculos" + (lv.Hoja != null ? " (o no está en la hoja \"" + lv.Hoja + "\")" : "") + "."); return; }
            var sinEval = celdasP.Where(cp => !lv.Resultados.ContainsKey(cp.Clave))
                                 .Select(cp => lv.DatoPorClave(cp.Clave, false)).Where(d => d != null).ToList();
            if (sinEval.Count > 0) await lv.Evaluar(sinEval, true);
            var hs = new List<string>();
            foreach (var cp in celdasP)
            {
                if (lv.Resultados.TryGetValue(cp.Clave, out var r) && r?.Handles != null) hs.AddRange(r.Handles);
                if (cp.Regla?.Handles != null) hs.AddRange(cp.Regla.Handles);
                if (cp.Objetos != null) hs.AddRange(cp.Objetos.Select(o => o.Handle));
            }
            hs = hs.Where(h => !string.IsNullOrWhiteSpace(h)).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            if (hs.Count == 0) { Estado("La celda no tiene objetos en el dibujo."); return; }
            var dwg = lv.Proyecto.DwgEfectivo(lv.Proyecto.CeldaDelDibujo(celdasP, LibroVmt.Cad.Dibujo) ?? celdasP[0]);
            await Bloqueado.Pedir(async () =>
            {
                var res = await lv.IrAObjetosMultiDwg(hs, dwg, true, false);
                Vmx.Panel?.MostrarAvisoIr(res, hs, dwg);
                if (!string.IsNullOrEmpty(res.Advertencia)) Estado("⚠ " + res.Advertencia);
                else if (!res.Ok) Estado("⚠ " + res.Mensaje);
                else Estado(res.Objetos + " objeto(s) seleccionados en " + (string.IsNullOrEmpty(res.Dibujo) ? "AutoCAD" : res.Dibujo) + ".");
            }, s => Estado(s));
        }

        static void CopiarMetadatos()
        {
            var lv = Vmx.Actual ?? throw new InvalidOperationException("Abre el libro del metrado.");
            var cap = CopiaMetadatos.CopiarActiva(lv);
            if (cap == null) { Estado("La celda activa no tiene notas ni vínculos MLINK para copiar."); return; }
            Estado("Copiados metadatos de " + cap.RefCelda + " (" + cap.Resumen() + "). Selecciona destino y pulsa Pegar metadatos.");
        }

        static void PegarMetadatos()
        {
            var lv = Vmx.Actual ?? throw new InvalidOperationException("Abre el libro del metrado.");
            var cap = CopiaMetadatos.Portapapeles ?? CopiaMetadatos.OrigenCopiaExcel;
            if (cap == null) { Estado("No hay metadatos copiados. Selecciona una celda con notas o vínculos y pulsa Copiar metadatos."); return; }
            var sel = app.Selection as Excel.Range;
            if (sel == null) return;
            var ws = (Excel.Worksheet)sel.Worksheet;
            var dests = new List<string>();
            int lim = 0;
            foreach (Excel.Range area in sel.Areas)
                foreach (Excel.Range c in area.Cells)
                {
                    if (++lim > 200) break;
                    dests.Add(RefXl.Ref(c.Row, c.Column));
                }
            var (nNotas, nVinc) = CopiaMetadatos.PegarEn(lv, cap, ws.Name, dests, true, true);
            Vmx.Panel?.Mostrar();
            Estado("Pegados metadatos desde " + cap.RefCelda + ": " + nNotas + " nota(s) y " + nVinc + " vínculo(s).");
        }

        static async Task CeldasDeSeleccionCad()
        {
            await AsegurarCad();
            var hs = await LibroVmt.Cad.Seleccion();
            if (hs.Count == 0) { Estado("No hay nada seleccionado en AutoCAD."); return; }
            DesdeCad("celdas", hs);
        }

        /// <summary>Abre la ventana Procesar objetos con los objetos de la celda activa (medidos si hace falta).</summary>
        /// <summary>La ventana se abre al momento: lo que hay que pedir a AutoCAD lo pide ella después, ya abierta.</summary>
        public static Task AbrirProcesar()
        {
            var ctx = new ContextoProcesar();
            try { ctx.SepDecimal = (string)app.International[Excel.XlApplicationInternational.xlDecimalSeparator]; } catch { }
            ctx.SepLista = Formulas.Separador(app);
            ctx.Espanol = Formulas.EnEspanol(app);
            var lv = Vmx.Actual;
            if (lv != null)
            {
                ctx.Cfg = lv.Cfg;
                ctx.OrigenActivo = () => lv.OrigenDe(null);
                ctx.UsarMedida = (m, prop, hs) => Vmx.EnUiResultado(async () =>
                {
                    var pedidos = new HashSet<string>(hs, StringComparer.OrdinalIgnoreCase);
                    var celdas = lv.Proyecto.Celdas.Where(c => CambiosCad.HandlesDe(lv, c).Overlaps(pedidos)).ToList();
                    if (celdas.Count == 0) return "Ninguna regla del libro usa estos objetos: guarda primero la regla de la celda.";
                    foreach (var c in celdas)
                    {
                        c.Regla.Medida = m;
                        c.Regla.Propiedad = m == Medida.Propiedad ? prop ?? "" : c.Regla.Propiedad;
                        lv.Resultados.Remove(c.Clave);
                    }
                    lv.Guardar();
                    var datos = celdas.Select(c => lv.Datos.TryGetValue(c.Clave, out var x) ? x : null).Where(x => x != null).ToList();
                    if (LibroVmt.Cad.Conectado && datos.Count > 0) { try { await lv.Evaluar(datos, true, 60); } catch (Exception ex) { Registro.Log("usar medida: " + ex.Message); } }
                    try { Vmx.Panel?.Mostrar(); } catch { }
                    var nombre = m == Medida.Propiedad ? "la propiedad " + prop : Nombres.De(m).ToLowerInvariant();
                    return "Medida de " + string.Join(", ", celdas.Select(c => c.Clave.Substring(c.Clave.LastIndexOf('!') + 1)).Take(6)) + (celdas.Count > 6 ? "…" : "") + ": " + nombre + ". Se volvió a medir.";
                });
                if (!lv.Analizado)
                {   // sin mensajes que tapen la ventana: los avisos del análisis quedan en el registro
                    try { lv.Analizar(null); Vmx.Panel?.Mostrar(); if (lv.Avisos.Count > 0) Registro.Log("procesar: análisis: " + string.Join(" | ", lv.Avisos)); }
                    catch (Exception ex) { Registro.Log("procesar: análisis: " + ex.Message); }
                }
                var f = FuenteActiva(lv);
                if (f != null)
                {
                    ctx.Celda = f.Celda; ctx.UnidadCelda = f.Unidad;
                    ctx.Fuente = f;
                }
                ctx.LeerFuente = () => Vmx.EnUiResultado(() => Task.FromResult(FuenteActiva(lv)));
            }
            // "Insertar en la celda": la celda activa al abrir la ventana, aunque luego se cambie de selección
            try
            {
                var c0 = app.ActiveCell;
                if (c0 != null)
                {
                    var ws0 = (Excel.Worksheet)c0.Worksheet;
                    var wb0 = (Excel.Workbook)ws0.Parent;
                    string hoja0 = ws0.Name; int f0 = c0.Row, k0 = c0.Column;
                    ctx.Hoja = hoja0;
                    if (string.IsNullOrEmpty(ctx.Celda)) ctx.Celda = RefXl.Ref(f0, k0);
                    Excel.Range Celda0() => (Excel.Range)((Excel.Worksheet)wb0.Worksheets[hoja0]).Cells[f0, k0];
                    ctx.ContenidoCelda = async () =>
                    {
                        string s = "";
                        await Vmx.EnMacro(() => { try { s = Celda0().FormulaLocal as string ?? ""; } catch { } });
                        return s;
                    };
                    ctx.VolverACelda = () => Vmx.EnMacro(() =>
                    {
                        try { ((Excel.Worksheet)wb0.Worksheets[hoja0]).Activate(); Celda0().Select(); } catch { }
                    });
                    ctx.InsertarEnCelda = async t =>
                    {
                        string error = null;
                        await Vmx.EnMacro(() =>
                        {
                            try
                            {
                                Celda0().FormulaLocal = t;
                                Vmx.Panel?.Mostrar();
                            }
                            catch (Exception ex) { error = ex.Message; }
                        });
                        return error;
                    };
                }
            }
            catch (Exception ex) { Registro.Log("procesar: celda activa: " + ex.Message); }
            if (!Vmx.PanelVisible) Vmx.MostrarPanel(true);
            ctx.Insertar = t => { if (!Vmx.PanelVisible) Vmx.MostrarPanel(true); Vmx.Panel?.InsertarEnFormula(t); };
            Registro.Log("procesar: " + ctx.Celda + " · " + (ctx.Fuente?.Numeros ?? 0) + " número(s) · " + (ctx.Fuente?.Handles.Count ?? 0) + " objeto(s)" + (ctx.Fuente?.Medir != null ? " + regla por medir" : ""));
            VentanaProcesar.Abrir(ctx);
            return Task.CompletedTask;
        }

        /// <summary>
        /// Objetos de TODA la celda activa: todos sus números (.1, .2…), con lo medido, la regla y las fichas guardadas.
        /// Si algún número tiene regla y aún no se midió, deja una función para medirlo con la ventana ya abierta.
        /// </summary>
        static FuenteProc FuenteActiva(LibroVmt lv)
        {
            try
            {
                var c = app.ActiveCell;
                if (c == null || !string.Equals(((Excel.Worksheet)c.Worksheet).Name, lv.Hoja, StringComparison.OrdinalIgnoreCase)) return null;
                var datos = lv.DatosEn(c.Row, c.Column);
                var f = new FuenteProc { Celda = RefXl.Ref(c.Row, c.Column), Unidad = datos.FirstOrDefault()?.Unidad ?? "", Numeros = datos.Count };
                HashSet<string> Handles()
                {
                    var hs = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                    foreach (var d in datos)
                    {
                        var cp = lv.Celda(d);
                        if (cp != null) hs.UnionWith(CambiosCad.HandlesDe(lv, cp));
                        else if (lv.Resultados.TryGetValue(d.Clave, out var r) && r.Handles != null) hs.UnionWith(r.Handles);
                    }
                    hs.Remove("");
                    return hs;
                }
                f.Handles = Handles().ToList();
                f.Origen = () =>
                {
                    var celdas = datos.Select(lv.Celda).Where(x => x != null).ToList();
                    return lv.OrigenDe(lv.Proyecto.CeldaDelDibujo(celdas, LibroVmt.Cad.Dibujo));
                };
                var sinMedir = datos.Where(d => lv.Celda(d) != null && !lv.Resultados.ContainsKey(d.Clave)).ToList();
                if (sinMedir.Count > 0)
                    f.Medir = () => Vmx.EnUiResultado(async () =>
                    {
                        await LibroVmt.Cad.Buscar_YConectar();
                        if (LibroVmt.Cad.Conectado) await lv.Evaluar(sinMedir, true, 60);
                        return Handles().ToList();
                    });
                return f;
            }
            catch (Exception ex) { Registro.Log("procesar: fuente: " + ex.Message); return null; }
        }

        /// <summary>Dato del metrado en la celda activa, solo si está en la hoja analizada (en otra hoja, la misma fila y columna no es esa celda).</summary>
        static DatoXl DatoActivo(LibroVmt lv)
        {
            try
            {
                var c = app.ActiveCell;
                if (c == null || !string.Equals(((Excel.Worksheet)c.Worksheet).Name, lv.Hoja, StringComparison.OrdinalIgnoreCase)) return null;
                return lv.DatosEn(c.Row, c.Column).FirstOrDefault();
            }
            catch { return null; }
        }

        static async Task AsegurarCad()
        {
            await LibroVmt.Cad.Buscar_YConectar();
            if (!LibroVmt.Cad.Conectado) throw new InvalidOperationException("No hay AutoCAD / Civil 3D con el conector de VinculosMetrado abierto.");
        }

        // ============================================================ pedidos desde AutoCAD (cinta de AutoCAD: VMTCELDAS, VMTAGREGAR)

        /// <summary>Corre en el hilo de Excel.</summary>
        public static void DesdeCad(string accion, List<string> hs)
        {
            Vmx.TraerExcel();
            if (accion == "agregar")
            {
                // los objetos van como fuente de la celda activa de Excel, que queda seleccionada
                if (!Vmx.PanelVisible) Vmx.MostrarPanel(true);
                Vmx.Panel?.AsegurarCeldaActiva();
                Vmx.Panel?.AgregarHandles(hs);
                return;
            }
            Vmx.EnUi(() => CeldasDe(hs));
        }

        static async Task CeldasDe(List<string> hs)
        {
            try
            {
                var lv = Requerir();
                await AsegurarCad();
                // reglas que todavía no se midieron: medirlas para saber qué celdas usan los objetos
                var faltan = lv.Proyecto.Celdas.Where(c => !lv.Resultados.ContainsKey(c.Clave)).Select(c => lv.DatoPorClave(c.Clave, false)).Where(d => d != null).ToList();
                if (faltan.Count > 0) await lv.Evaluar(faltan, false);
                var hsN = new HashSet<string>(hs, StringComparer.OrdinalIgnoreCase);
                var ds = lv.Resultados.Values.Where(r => r.Handles.Any(hsN.Contains)).Select(r => lv.DatoPorClave(r.Clave, false))
                           .Concat(lv.Proyecto.Celdas.Where(c => c.Regla.Handles?.Any(hsN.Contains) == true).Select(c => lv.DatoPorClave(c.Clave, false)))
                           .Where(d => d != null).Distinct().OrderBy(d => d.Fila).ThenBy(d => d.Col).ToList();
                if (!Vmx.PanelVisible) Vmx.MostrarPanel(true);
                if (ds.Count > 0) await Vmx.EnMacro(() => Vmx.IrACelda(lv, ds[0].Fila, ds[0].Col));
                Vmx.Panel?.MostrarCeldasDeObjetos(ds, hs.Count);
                Estado(hs.Count + " objeto(s) de AutoCAD → " + (ds.Count == 0 ? "ninguna celda los usa." : ds.Count + " celda(s): " + string.Join(", ", ds.Take(8).Select(d => d.Etiqueta))));
            }
            catch (Exception ex) { Mensaje(ex.Message, MessageBoxImage.Warning); }
        }

        // ============================================================ ayudas

        static void Estado(string s)
        {
            _ = Vmx.EnMacro(() => app.StatusBar = "VMT: " + s);
            _ = Task.Delay(8000).ContinueWith(_ => Vmx.EnMacro(() => app.StatusBar = false));
        }

        /// <summary>El usuario elige el DWG de un corredor. null = canceló.</summary>
        internal static string ElegirArchivo(string corredor, string actual)
        {
            var d = new Microsoft.Win32.OpenFileDialog { Title = "Dibujo de " + (corredor.Length > 0 ? corredor : "la hoja de secciones"), Filter = "Dibujos de AutoCAD (*.dwg)|*.dwg", CheckFileExists = true };
            try { if (actual != null) d.InitialDirectory = Path.GetDirectoryName(actual); } catch { }
            return d.ShowDialog() == true ? d.FileName : null;
        }

        static void Mensaje(string s, MessageBoxImage icono) => MessageBox.Show(s, "Vínculos de metrado", MessageBoxButton.OK, icono);

        static void Ayuda()
        {
            Mensaje("Vínculos de metrado para Excel " + Vmx.Version + " · compilación " + InfoVersion.Compilacion + "\n(botón Versión: detalle y versión del conector)\n\n" +
                "1. Abre el metrado y pulsa Analizar hoja.\n" +
                "2. Abre AutoCAD o Civil 3D con el conector de VinculosMetrado (comando VMTCONECTOR) y pulsa Conectar.\n" +
                "3. Elige una celda: el panel muestra la partida, el avance, los objetos vinculados, la regla, la fórmula y la nota.\n" +
                "   Doble clic en un objeto lo selecciona en AutoCAD. Designar en AutoCAD guarda sus marcas en la celda.\n" +
                "4. Proponer y Medir trabajan con la partida donde está el cursor. Escribir confirmadas cambia el Excel con respaldo.\n\n" +
                "Desde AutoCAD: VMTCELDAS salta a la celda que usa lo seleccionado; VMTAGREGAR lo agrega a la celda activa.\n\n" +
                "Reporte por secciones (columnas Corredor, Progresiva y Estado): Ver sección encuadra la fila activa en su dibujo; Cambios y avance pasa al Excel lo que marcaste en AutoCAD.\n" +
                "Desde la paleta VMTSEC, Ver en Excel va a la fila de la sección.\n\n" +
                "Funciones de hoja: =VMT.MEDIDO(celda), =VMT.ESTADO(celda), =VMT.NOTA(celda), =VMT.AVANCE(celda).\n" +
                "Las reglas, el avance y las notas se guardan dentro del libro." +
                (escucha == null ? "\n\nAviso: el puerto " + Vmx.Pref.Puerto + " está ocupado; los pedidos desde AutoCAD no llegarán." : ""),
                MessageBoxImage.Information);
        }
    }

    static class ExtCad
    {
        /// <summary>Busca AutoCAD con el conector y se conecta al primero (si no estaba conectado).</summary>
        public static async Task Buscar_YConectar(this ClienteCad cad)
        {
            try
            {
                // conectado, pero AutoCAD pudo cerrarse después: se comprueba antes de usar la conexión
                if (cad.Conectado && await cad.Vivo()) return;
                var l = await ClienteCad.Buscar();
                if (l.Count == 0) return;
                // con varios AutoCAD abiertos, el que tiene el dibujo del libro
                string dwg = null;
                try { dwg = Vmx.Existente(Vmx.App.ActiveWorkbook)?.Proyecto.Dwg; } catch { }
                int i = string.IsNullOrEmpty(dwg) ? -1 : l.FindIndex(x => string.Equals(Path.GetFileName(x.dibujo), dwg, StringComparison.OrdinalIgnoreCase));
                await cad.Conectar(l[Math.Max(0, i)].puerto);
            }
            catch { }
        }
    }
}
