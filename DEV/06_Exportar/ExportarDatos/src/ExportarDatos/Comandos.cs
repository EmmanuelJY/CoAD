// Comandos y funciones LISP de ExportarDatos. Todo lo que hace un botón de la paleta o de la cinta existe aquí como comando.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Geometry;
using Autodesk.AutoCAD.Runtime;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Application;
using AcCore = Autodesk.AutoCAD.ApplicationServices.Core.Application;

namespace ExportarDatos
{
    public sealed class Comandos
    {
        static Document Doc => AcCore.DocumentManager.MdiActiveDocument;
        static Editor Ed => Doc.Editor;
        static void Decir(string s) { try { Ed.WriteMessage(s); } catch { } }

        static Plantilla Activa()
        {
            if (Estado.Actual == null) Estado.Iniciar();
            return Estado.Actual;
        }

        // ------------------------------------------------------------- comandos

        [CommandMethod("EXD", CommandFlags.Modal)]
        public void VentanaPrincipal()
        {
            try { Interfaz.Ventana.Mostrar(); }
            catch (System.Exception ex) { Decir("\nEXD: no se pudo abrir la ventana: " + ex.Message); }
        }

        [CommandMethod("EXDCONJUNTO", CommandFlags.Modal | CommandFlags.UsePickSet | CommandFlags.Redraw)]
        public void Conjunto() => Ejecutar(ModoIngreso.Conjunto);

        [CommandMethod("EXDLOTES", CommandFlags.Modal | CommandFlags.Redraw)]
        public void Lotes() => Ejecutar(ModoIngreso.Lotes);

        [CommandMethod("EXDEXPORTAR", CommandFlags.Modal | CommandFlags.UsePickSet | CommandFlags.Redraw)]
        public void Exportar() => Ejecutar(Activa().Modo);

        /// <summary>Probar la plantilla: designa como al exportar y muestra la tabla, sin guardar ni modificar nada.</summary>
        [CommandMethod("EXDPROBAR", CommandFlags.Modal | CommandFlags.UsePickSet | CommandFlags.Redraw)]
        public void Probar() => Ejecutar(Activa().Modo, probar: true);

        /// <summary>Versión de línea de comandos (scripts y macros): plantilla y modo sin diálogos.</summary>
        [CommandMethod("-EXD", CommandFlags.Modal | CommandFlags.UsePickSet | CommandFlags.Redraw)]
        public void LineaComandos()
        {
            try
            {
                var p = Activa();
                var ps = new PromptStringOptions("\nPlantilla <" + p.Nombre + ">: ") { AllowSpaces = true };
                var r = Ed.GetString(ps);
                if (r.Status != PromptStatus.OK) return;
                if (!string.IsNullOrWhiteSpace(r.StringResult) && r.StringResult.Trim() != p.Nombre)
                {
                    if (!Estado.Cargar(r.StringResult.Trim(), out var err)) { Decir("\nEXD: " + err); return; }
                    p = Estado.Actual;
                }
                var pk = new PromptKeywordOptions("\nModo de ingreso [Conjunto/Lotes] <" + p.Modo + ">: ", "Conjunto Lotes") { AllowNone = true };
                var k = Ed.GetKeywords(pk);
                if (k.Status == PromptStatus.Cancel) return;
                var modo = k.Status == PromptStatus.OK && !string.IsNullOrEmpty(k.StringResult)
                    ? (ModoIngreso)Enum.Parse(typeof(ModoIngreso), k.StringResult) : p.Modo;
                Ejecutar(modo, interactivo: false);
            }
            catch (System.Exception ex) { Decir("\nError en -EXD: " + ex.Message); }
        }

        [CommandMethod("EXDPLANTILLA", CommandFlags.Modal)]
        public void ElegirPlantilla()
        {
            try
            {
                var l = Estado.Lista();
                if (l.Count == 0) { Decir("\nEXD: no hay plantillas en " + Estado.CarpetaPlantillas); return; }
                Decir("\nPlantillas (" + Estado.CarpetaPlantillas + "):");
                for (int i = 0; i < l.Count; i++) Decir("\n  " + (i + 1) + ". " + l[i] + (l[i] == Estado.Actual?.Nombre ? "  (activa)" : ""));
                var r = Ed.GetString(new PromptStringOptions("\nNúmero o nombre de la plantilla <" + Estado.Actual?.Nombre + ">: ") { AllowSpaces = true });
                if (r.Status != PromptStatus.OK || string.IsNullOrWhiteSpace(r.StringResult)) return;
                var s = r.StringResult.Trim();
                if (int.TryParse(s, out var n) && n >= 1 && n <= l.Count) s = l[n - 1];
                else s = l.FirstOrDefault(x => Patron.Coincide(x, s)) ?? s;
                Decir(Estado.Cargar(s, out var err) ? "\nEXD: plantilla activa: " + Estado.Actual.Nombre : "\nEXD: " + err);
            }
            catch (System.Exception ex) { Decir("\nError en EXDPLANTILLA: " + ex.Message); }
        }

        [CommandMethod("EXDGUARDAR", CommandFlags.Modal)]
        public void GuardarPlantilla()
        {
            try { var r = Estado.Guardar(); Decir("\nEXD: plantilla \"" + Activa().Nombre + "\" guardada en " + r); }
            catch (System.Exception ex) { Decir("\nEXD: no se pudo guardar la plantilla: " + ex.Message); }
        }

        [CommandMethod("EXDULTIMO", CommandFlags.Modal)]
        public void UltimoResultado()
        {
            try
            {
                if (Estado.Ultimo == null) { Decir("\nEXD: aún no hay una exportación en esta sesión."); return; }
                Interfaz.VistaPrevia.Mostrar(Estado.Ultimo, Activa(), soloVer: true);
            }
            catch (System.Exception ex) { Decir("\nError en EXDULTIMO: " + ex.Message); }
        }

        /// <summary>Explica, columna por columna, cuántos objetos cumplen cada regla y cuántos tienen la propiedad.</summary>
        [CommandMethod("EXDDIAG", CommandFlags.Modal | CommandFlags.UsePickSet)]
        public void Diagnostico()
        {
            try
            {
                var p = Activa();
                var ids = PedirConjunto("\nDesigne objetos para diagnosticar la plantilla <Enter = todo el espacio actual>: ");
                if (ids == null) return;
                var db = Doc.Database;
                Decir("\n--- Diagnóstico de \"" + p.Nombre + "\" con " + ids.Length + " objetos ---");
                using (var tr = db.TransactionManager.StartTransaction())
                {
                    var ents = ids.Select(id => tr.GetObject(id, OpenMode.ForRead) as Entity).Where(e => e != null).ToList();
                    var tipos = ents.GroupBy(e => { Propiedades.Leer(tr, e, "Tipo", out var t, out _); return t; }).Select(g => g.Key + "×" + g.Count());
                    Decir("\nTipos en la selección: " + string.Join(", ", tipos));
                    foreach (var c in p.Columnas)
                    {
                        Decir("\n[" + c.Nombre + "] filtro " + (c.TodasLasReglas ? "(todas)" : "(alguna)") + ":");
                        foreach (var rg in c.Reglas)
                        {
                            int n = ents.Count(e => { var ok = Propiedades.Leer(tr, e, rg.Propiedad, out var t, out var num); return Patron.Evaluar(rg.Operador, ok ? t : null, num, rg.Valor ?? ""); });
                            Decir("\n   " + (rg.Usar ? "" : "(desactivada) ") + rg + " → " + n + " objeto(s)");
                        }
                        var pasan = ents.Where(e => Motor.Pasa(tr, e, c)).ToList();
                        int conProp = pasan.Count(e => Propiedades.Leer(tr, e, c.Propiedad, out _, out _));
                        Decir("\n   Cumplen el filtro: " + pasan.Count + " · con la propiedad " + c.Propiedad + ": " + conProp);
                    }
                    tr.Commit();
                }
                Decir("\n");
            }
            catch (System.Exception ex) { Decir("\nError en EXDDIAG: " + ex.Message); }
        }

        /// <summary>Carga los archivos LISP de la plantilla (al terminar el comando, por la cola de comandos).</summary>
        [CommandMethod("EXDCARGARLISP", CommandFlags.Modal)]
        public void CargarLisp()
        {
            var l = Activa().ArchivosLisp.Where(a => !string.IsNullOrWhiteSpace(a)).ToList();
            if (l.Count == 0) { Decir("\nEXD: la plantilla no tiene archivos LISP. Los ejemplos están en " + Path.Combine(Estado.CarpetaContenido, "LISP")); return; }
            CargarArchivosLisp(l);
        }

        internal static void CargarArchivosLisp(IEnumerable<string> archivos)
        {
            foreach (var a in archivos)
            {
                var ruta = File.Exists(a) ? a : Path.Combine(Estado.CarpetaContenido, "LISP", a);
                if (!File.Exists(ruta)) { Decir("\nEXD: no se encuentra " + a); continue; }
                Doc.SendStringToExecute("(load \"" + ruta.Replace("\\", "/") + "\") ", true, false, false);
            }
        }

        /// <summary>Uso interno de la ventana: designar un objeto de muestra y elegir propiedades.</summary>
        [CommandMethod("EXDTOMAR", CommandFlags.Modal)]
        public void Tomar()
        {
            try { Interfaz.Ventana.Tomar(); }
            catch (System.Exception ex) { Decir("\nEXDTOMAR: " + ex.Message); }
        }

        [CommandMethod("EXDCINTA", CommandFlags.Modal)]
        public void RehacerCinta()
        {
            try { Cinta.Crear(); Decir("\nEXD: pestaña CoAD de la cinta creada."); }
            catch (System.Exception ex) { Decir("\nEXD: no se pudo crear la pestaña: " + ex.Message); }
        }

        [CommandMethod("EXDAYUDA", CommandFlags.Modal)]
        public void Ayuda()
        {
            Decir("\n--- ExportarDatos " + Plugin.Version + " (plantilla activa: " + Estado.Actual?.Nombre + ") ---" +
                  "\nEXD            Ventana para crear y editar plantillas de exportación" +
                  "\nEXDLOTES       Exporta por lotes: cada selección + Enter es una fila; Enter vacío termina" +
                  "\nEXDCONJUNTO    Exporta una sola selección (Enter sin designar = todo el espacio actual)" +
                  "\nEXDEXPORTAR    Exporta con el modo guardado en la plantilla" +
                  "\n-EXD           Igual, sin diálogos (scripts): pide plantilla y modo" +
                  "\nEXDPLANTILLA   Cambia la plantilla activa desde la línea de comandos" +
                  "\nEXDPROBAR      Designa como al exportar y muestra la tabla, sin guardar ni modificar nada" +
                  "\nEXDGUARDAR     Guarda la plantilla activa (útil tras cambiar opciones en la cinta)" +
                  "\nEXDULTIMO      Muestra el último resultado (copiar o guardar en otro formato)" +
                  "\nEXDDIAG        Explica cuántos objetos cumplen cada regla de cada columna" +
                  "\nEXDCARGARLISP  Carga los LISP de transformación de la plantilla" +
                  "\nEXDCINTA       Vuelve a crear la pestaña CoAD de la cinta" +
                  "\nLISP: (exd-plantilla \"nombre\") (exd-exportar ss [ruta]) (exd-iniciar) (exd-agregar ss) (exd-terminar [ruta]) (exd-valores ss) (exd-lista)" +
                  "\nPlantillas en: " + Estado.CarpetaPlantillas + "\n");
        }

        // ------------------------------------------------------------- exportación interactiva

        internal static void Ejecutar(ModoIngreso modo, bool interactivo = true, bool probar = false)
        {
            var doc = Doc;
            if (doc == null) return;
            var resaltados = new List<ObjectId>();
            try
            {
                var p = Activa();
                if (p.Columnas.Count == 0) { Decir("\nEXD: la plantilla \"" + p.Nombre + "\" no tiene columnas. Use EXD para configurarla."); return; }
                var avisos = new List<string>();
                var lotes = new List<LoteDatos>();
                Decir("\nEXD" + (probar ? " (prueba: no se guarda ni se modifica nada)" : "") + ": plantilla \"" + p.Nombre + "\" · " + p.Columnas.Count + " columna(s) · modo " + modo + ".");

                if (modo == ModoIngreso.Conjunto)
                {
                    var ids = PedirConjunto("\nDesigne los objetos a exportar <Enter = todo el espacio actual>: ");
                    if (ids == null) return;
                    lotes.Add(Motor.LeerLote(doc.Database, p, ids, 1, avisos));
                }
                else if (!PedirLotes(p, lotes, avisos, resaltados)) return;

                if (lotes.Count == 0) { Decir("\nEXD: no se designó ningún lote."); return; }
                if (probar)
                {
                    var r = Armado.Construir(p, lotes);
                    r.Avisos.InsertRange(0, avisos.Distinct());
                    foreach (var a in r.Avisos) Decir("\n  Aviso: " + a);
                    if (r.Filas.Count == 0) { Decir("\nEXD: ningún objeto cumplió los filtros de las columnas. Pruebe EXDDIAG para ver por qué."); return; }
                    Decir("\nEXD: prueba con " + lotes.Count + " lote(s), " + r.FilasPrincipales + " fila(s).");
                    Interfaz.Ventana.NotificarResultado(r);
                    Interfaz.VistaPrevia.Mostrar(r, p, soloVer: true, titulo: "Prueba (no se guardó nada)");
                    return;
                }
                Finalizar(doc, p, lotes, avisos, interactivo, null, out _);
            }
            catch (System.Exception ex) { Decir("\nError en ExportarDatos: " + ex.Message); }
            finally { if (resaltados.Count > 0) Motor.Resaltar(doc.Database, resaltados, false); }
        }

        static bool PedirLotes(Plantilla p, List<LoteDatos> lotes, List<string> avisos, List<ObjectId> resaltados)
        {
            var db = Doc.Database;
            var idsLote = new List<ObjectId[]>();
            while (true)
            {
                var o = new PromptSelectionOptions { AllowDuplicates = false };
                o.Keywords.Add("Deshacer");
                o.MessageForAdding = "\nLote " + (lotes.Count + 1) + ": designe objetos [Deshacer] <Enter = terminar y exportar>: ";
                o.MessageForRemoval = "\nQuitar objetos del lote: ";
                o.KeywordInput += (s, e) =>
                {
                    if (lotes.Count == 0) { Decir("\nNo hay lotes para deshacer."); return; }
                    var ult = idsLote[idsLote.Count - 1];
                    Motor.Resaltar(db, ult, false);
                    idsLote.RemoveAt(idsLote.Count - 1);
                    lotes.RemoveAt(lotes.Count - 1);
                    Decir("\nLote " + (lotes.Count + 1) + " deshecho. Siga designando el lote " + (lotes.Count + 1) + ".");
                };
                var r = Ed.GetSelection(o);
                if (r.Status == PromptStatus.OK)
                {
                    var ids = r.Value.GetObjectIds();
                    var lote = Motor.LeerLote(db, p, ids, lotes.Count + 1, avisos);
                    lotes.Add(lote);
                    idsLote.Add(ids);
                    Decir("\n  " + ResumenLote(p, lote));
                    if (p.Salida.ResaltarLotes) { Motor.Resaltar(db, ids, true); resaltados.AddRange(ids); }
                    continue;
                }
                if (r.Status == PromptStatus.Cancel)
                {
                    if (lotes.Count == 0) return false;
                    var k = Ed.GetKeywords(new PromptKeywordOptions("\n¿Exportar los " + lotes.Count + " lote(s) ya designados? [Si/No] <Si>: ", "Si No") { AllowNone = true });
                    if (k.Status == PromptStatus.Cancel || k.StringResult == "No") { Decir("\nEXD: cancelado, no se exportó nada."); return false; }
                }
                break;   // Enter sin designar: terminar
            }
            // Numerar de nuevo por si se deshizo algún lote
            for (int i = 0; i < lotes.Count; i++) lotes[i].Numero = i + 1;
            return true;
        }

        static string ResumenLote(Plantilla p, LoteDatos lote)
        {
            try
            {
                var r = Armado.Construir(p, new[] { lote });
                var f = r.Filas.FirstOrDefault(x => !x.Detalle);
                if (f == null) return "Lote " + lote.Numero + ": " + lote.Objetos + " objeto(s), sin datos.";
                var partes = new List<string>();
                for (int k = 0; k < p.Columnas.Count; k++)
                    if (p.Columnas[k].Visible) partes.Add(p.Columnas[k].Nombre + "=" + (string.IsNullOrEmpty(f.Valores[k]) ? "—" : Corto(f.Valores[k])));
                int filas = r.FilasPrincipales;
                return "Lote " + lote.Numero + " (" + lote.Objetos + " obj" + (filas > 1 ? ", " + filas + " filas" : "") + "): " + string.Join(" | ", partes);
            }
            catch { return "Lote " + lote.Numero + ": " + lote.Objetos + " objeto(s)."; }
        }

        static string Corto(string s) => s.Length > 40 ? s.Substring(0, 37) + "…" : s;

        /// <summary>Selección implícita; si no hay, se pide. Enter sin designar = todo el espacio actual.</summary>
        internal static ObjectId[] PedirConjunto(string mensaje)
        {
            var ed = Ed;
            var imp = ed.SelectImplied();
            if (imp.Status == PromptStatus.OK && imp.Value != null && imp.Value.Count > 0)
            {
                ed.SetImpliedSelection(new ObjectId[0]);
                Decir("\nEXD: se usan los " + imp.Value.Count + " objetos ya seleccionados.");
                return imp.Value.GetObjectIds();
            }
            var r = ed.GetSelection(new PromptSelectionOptions { MessageForAdding = mensaje, AllowDuplicates = false });
            if (r.Status == PromptStatus.OK) return r.Value.GetObjectIds();
            if (r.Status == PromptStatus.Cancel) return null;
            var db = Doc.Database;
            string layout = db.TileMode || Convert.ToInt16(AcApp.GetSystemVariable("CVPORT")) != 1 ? "Model" : LayoutManager.Current.CurrentLayout;
            var todo = ed.SelectAll(new SelectionFilter(new[] { new TypedValue((int)DxfCode.LayoutName, layout) }));
            if (todo.Status != PromptStatus.OK || todo.Value == null) { Decir("\nEXD: no hay objetos en el espacio actual."); return null; }
            Decir("\nEXD: se exportará todo el espacio actual (" + todo.Value.Count + " objetos).");
            return todo.Value.GetObjectIds();
        }

        /// <summary>Arma las filas, muestra la vista previa, aplica las acciones y escribe la salida.</summary>
        internal static Resultado Finalizar(Document doc, Plantilla p, List<LoteDatos> lotes, List<string> avisos, bool interactivo, string rutaForzada, out string destino)
        {
            destino = null;
            var r = Armado.Construir(p, lotes);
            r.Avisos.InsertRange(0, avisos.Distinct());
            if (r.Filas.Count == 0)
            {
                Decir("\nEXD: ningún objeto cumplió los filtros de las columnas. Pruebe EXDDIAG para ver por qué.");
                return r;
            }
            var o = p.Salida;
            if (interactivo && o.VistaPrevia && !Interfaz.VistaPrevia.Mostrar(r, p, soloVer: false))
            {
                Decir("\nEXD: cancelado en la vista previa; no se guardó ni se modificó nada.");
                return null;
            }

            if (!p.SinAcciones && p.Acciones.Any(a => a.Usar)) Motor.AplicarAcciones(doc, p, r, r.Avisos);

            string formato = o.Formato;
            if (!string.IsNullOrEmpty(rutaForzada))
            {
                var ext = Path.GetExtension(rutaForzada).TrimStart('.').ToUpperInvariant();
                if (ext == "XLSX" || ext == "CSV" || ext == "TXT" || ext == "JSON") formato = ext;
            }
            var oo = new OpcionesSalida
            {
                Formato = formato, Separador = o.Separador, ComaDecimal = o.ComaDecimal, Encabezado = o.Encabezado, Agregar = o.Agregar,
                ColumnaLote = o.ColumnaLote, AlturaTabla = o.AlturaTabla
            };
            if (formato == "Tabla")
            {
                Point3d pt = Point3d.Origin;
                if (interactivo)
                {
                    var pr = doc.Editor.GetPoint("\nPunto de inserción de la tabla: ");
                    if (pr.Status != PromptStatus.OK) { Decir("\nEXD: no se insertó la tabla."); return r; }
                    pt = pr.Value.TransformBy(doc.Editor.CurrentUserCoordinateSystem);
                }
                else r.Avisos.Add("Tabla insertada en 0,0 (modo sin diálogos).");
                Motor.InsertarTabla(doc.Database, r, pt, o.AlturaTabla > 0 ? o.AlturaTabla : 2.5, o.Encabezado);
                destino = "tabla en el dibujo";
            }
            else if (formato == "Portapapeles")
            {
                System.Windows.Forms.Clipboard.SetText(Salida.TextoDelimitado(r, "\t", o.Encabezado));
                destino = "portapapeles (pegue en Excel con Ctrl+V)";
            }
            else
            {
                var ruta = !string.IsNullOrEmpty(rutaForzada) ? rutaForzada
                    : Salida.Ruta(o.Ruta, doc.Database.Filename == "" ? doc.Name : doc.Database.Filename, p.Nombre, formato, DateTime.Now);
                if (!Path.IsPathRooted(ruta)) ruta = Path.GetFullPath(ruta);
                destino = Salida.Escribir(r, oo, ruta, r.Avisos);
                Estado.UltimoArchivo = destino;
            }
            Estado.Ultimo = r;
            Interfaz.Ventana.NotificarResultado(r);

            int det = r.Filas.Count - r.FilasPrincipales;
            Decir("\nEXD: " + r.Lotes + " lote(s), " + r.FilasPrincipales + " fila(s)" + (det > 0 ? " + " + det + " de detalle" : "") + ", " + r.Objetos + " objeto(s) → " + destino);
            foreach (var a in r.Avisos.Distinct()) Decir("\n  Aviso: " + a);
            Decir("\n");

            if (o.DejarSeleccion && interactivo)
            {
                var ids = r.Filas.Where(f => !f.Detalle).SelectMany(f => f.Objetos.SelectMany(x => x)).OfType<ObjectId>().Distinct().ToArray();
                try { doc.Editor.SetImpliedSelection(ids); } catch { }
            }
            if (o.Abrir && interactivo && destino != null && File.Exists(destino))
                try { Process.Start(new ProcessStartInfo(destino) { UseShellExecute = true }); } catch { }
            return r;
        }

        // ------------------------------------------------------------- funciones LISP (lisp maestro / lotes)

        static List<LoteDatos> sesion;
        static List<string> avisosSesion;

        static List<TypedValue> Args(ResultBuffer rb) => rb == null ? new List<TypedValue>() : rb.Cast<TypedValue>().ToList();

        /// <summary>(exd-plantilla ["nombre"]) → activa la plantilla y devuelve su nombre, o nil.</summary>
        [LispFunction("EXD-PLANTILLA")]
        public object LispPlantilla(ResultBuffer rb)
        {
            try
            {
                var a = Args(rb);
                if (a.Count > 0 && a[0].Value is string s && !string.IsNullOrWhiteSpace(s))
                {
                    if (!Estado.Cargar(s, out var err)) { Decir("\nEXD: " + err); return null; }
                }
                return Activa().Nombre;
            }
            catch (System.Exception ex) { Decir("\nEXD-PLANTILLA: " + ex.Message); return null; }
        }

        /// <summary>(exd-lista) → lista de nombres de plantillas.</summary>
        [LispFunction("EXD-LISTA")]
        public object LispLista(ResultBuffer rb)
        {
            var l = Estado.Lista();
            if (l.Count == 0) return null;
            return new ResultBuffer(l.Select(s => new TypedValue((int)LispDataType.Text, s)).ToArray());
        }

        /// <summary>(exd-exportar ss [ruta]) o (exd-exportar (list ss1 ss2 …) [ruta]) → número de filas, o nil.</summary>
        [LispFunction("EXD-EXPORTAR")]
        public object LispExportar(ResultBuffer rb)
        {
            try
            {
                var a = Args(rb);
                var conjuntos = LeerConjuntos(a, out int usados);
                string ruta = a.Skip(usados).Select(t => t.Value as string).FirstOrDefault(s => !string.IsNullOrWhiteSpace(s));
                if (conjuntos.Count == 0) { Decir("\nEXD-EXPORTAR: indique un conjunto de selección o una lista de ellos."); return null; }
                var p = Activa();
                var avisos = new List<string>();
                var lotes = conjuntos.Select((ids, i) => Motor.LeerLote(Doc.Database, p, ids, i + 1, avisos)).ToList();
                var r = Finalizar(Doc, p, lotes, avisos, false, ruta, out _);
                return r == null ? null : (object)r.FilasPrincipales;
            }
            catch (System.Exception ex) { Decir("\nEXD-EXPORTAR: " + (ex.InnerException ?? ex).Message + "\n" + (ex.InnerException ?? ex).StackTrace); return null; }
        }

        /// <summary>(exd-iniciar ["plantilla"]) → empieza una exportación por lotes desde LISP.</summary>
        [LispFunction("EXD-INICIAR")]
        public object LispIniciar(ResultBuffer rb)
        {
            if (LispPlantilla(rb) == null) return null;
            sesion = new List<LoteDatos>();
            avisosSesion = new List<string>();
            return true;
        }

        /// <summary>(exd-agregar ss) → agrega un lote y devuelve sus valores (lista de textos), o nil.</summary>
        [LispFunction("EXD-AGREGAR")]
        public object LispAgregar(ResultBuffer rb)
        {
            try
            {
                if (sesion == null) { sesion = new List<LoteDatos>(); avisosSesion = new List<string>(); }
                var c = LeerConjuntos(Args(rb), out _);
                if (c.Count == 0) return null;
                var p = Activa();
                var lote = Motor.LeerLote(Doc.Database, p, c.SelectMany(x => x), sesion.Count + 1, avisosSesion);
                sesion.Add(lote);
                var r = Armado.Construir(p, new[] { lote });
                var f = r.Filas.FirstOrDefault(x => !x.Detalle);
                if (f == null) return null;
                return new ResultBuffer(f.Valores.Select(v => new TypedValue((int)LispDataType.Text, v ?? "")).ToArray());
            }
            catch (System.Exception ex) { Decir("\nEXD-AGREGAR: " + ex.Message); return null; }
        }

        /// <summary>(exd-terminar [ruta]) → escribe los lotes agregados y devuelve la ruta, o nil.</summary>
        [LispFunction("EXD-TERMINAR")]
        public object LispTerminar(ResultBuffer rb)
        {
            try
            {
                if (sesion == null || sesion.Count == 0) { Decir("\nEXD-TERMINAR: no hay lotes; use (exd-agregar ss)."); return null; }
                var ruta = Args(rb).Select(t => t.Value as string).FirstOrDefault(s => !string.IsNullOrWhiteSpace(s));
                var r = Finalizar(Doc, Activa(), sesion, avisosSesion, false, ruta, out var destino);
                sesion = null;
                return r == null ? null : destino;
            }
            catch (System.Exception ex) { Decir("\nEXD-TERMINAR: " + ex.Message); return null; }
        }

        /// <summary>(exd-valores ss) → ((encabezados…) (fila1…) …) sin escribir archivos ni aplicar acciones.</summary>
        [LispFunction("EXD-VALORES")]
        public object LispValores(ResultBuffer rb)
        {
            try
            {
                var c = LeerConjuntos(Args(rb), out _);
                if (c.Count == 0) return null;
                var p = Activa();
                var lotes = c.Select((ids, i) => Motor.LeerLote(Doc.Database, p, ids, i + 1, null)).ToList();
                var r = Armado.Construir(p, lotes);
                var l = new List<TypedValue>();
                void Lista(IEnumerable<string> xs)
                {
                    l.Add(new TypedValue((int)LispDataType.ListBegin));
                    foreach (var x in xs) l.Add(new TypedValue((int)LispDataType.Text, x ?? ""));
                    l.Add(new TypedValue((int)LispDataType.ListEnd));
                }
                Lista(r.Encabezados);
                foreach (var f in r.Filas) Lista(f.Celdas);
                return new ResultBuffer(l.ToArray());
            }
            catch (System.Exception ex) { Decir("\nEXD-VALORES: " + ex.Message); return null; }
        }

        /// <summary>Interpreta: ss · ename · (ss1 ss2 …) · (ename …) · ((ename …) (ename …)). Cada conjunto = un lote.</summary>
        static List<ObjectId[]> LeerConjuntos(List<TypedValue> a, out int usados)
        {
            var res = new List<ObjectId[]>();
            usados = 0;
            if (a.Count == 0) return res;
            if (a[0].TypeCode == (int)LispDataType.SelectionSet) { usados = 1; res.Add(((SelectionSet)a[0].Value).GetObjectIds()); return res; }
            if (a[0].TypeCode == (int)LispDataType.ObjectId) { usados = 1; res.Add(new[] { (ObjectId)a[0].Value }); return res; }
            if (a[0].TypeCode != (int)LispDataType.ListBegin) return res;
            int nivel = 0; List<ObjectId> sueltos = new List<ObjectId>(); List<ObjectId> sub = null;
            for (int i = 0; i < a.Count; i++)
            {
                var t = a[i];
                usados = i + 1;
                if (t.TypeCode == (int)LispDataType.ListBegin) { nivel++; if (nivel == 2) sub = new List<ObjectId>(); continue; }
                if (t.TypeCode == (int)LispDataType.ListEnd)
                {
                    if (nivel == 2 && sub != null) { res.Add(sub.ToArray()); sub = null; }
                    nivel--;
                    if (nivel == 0) break;
                    continue;
                }
                if (t.TypeCode == (int)LispDataType.SelectionSet && nivel == 1) res.Add(((SelectionSet)t.Value).GetObjectIds());
                else if (t.TypeCode == (int)LispDataType.ObjectId) { if (nivel == 2) sub.Add((ObjectId)t.Value); else sueltos.Add((ObjectId)t.Value); }
            }
            if (sueltos.Count > 0) res.Add(sueltos.ToArray());
            return res;
        }
    }
}
