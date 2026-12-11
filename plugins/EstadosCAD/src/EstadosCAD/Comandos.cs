using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Geometry;
using Autodesk.AutoCAD.Runtime;
using AcCore = Autodesk.AutoCAD.ApplicationServices.Core.Application;

namespace EstadosCAD
{
    public sealed class Comandos
    {
        /// <summary>Parámetro que deja la paleta antes de enviar un comando (evita el diálogo de opciones).</summary>
        internal static string Param;
        internal static ObjectId IrA = ObjectId.Null;

        static Document Doc => AcCore.DocumentManager.MdiActiveDocument;
        static Editor Ed => Doc.Editor;
        static void Decir(string s) => Ed.WriteMessage(s);

        static string TomarParam() { var p = Param; Param = null; return p; }

        // ======================================================= paleta y ayuda

        [CommandMethod("ESTADOS", CommandFlags.Modal)]
        public void Estados_() => Plugin.MostrarPaleta();

        [CommandMethod("ESTAYUDA", CommandFlags.Modal)]
        public void Ayuda()
        {
            Decir("\n--- EstadosCAD " + Plugin.Version + " ---" +
                  "\nESTADOS        Abre la paleta (acoplable a los bordes)" +
                  "\nESTTODO / ESTPROCESO / ESTCOMPLETO   Asigna el estado a la selección en el grupo activo" +
                  "\nESTCICLAR      Pasa al estado siguiente (según el modo del grupo)" +
                  "\nESTQUITAR      Quita la selección del grupo activo" +
                  "\nESTGRUPO       Grupos principales: Nuevo, Activar, Renombrar, Cerrar, Reabrir, Modo, Eliminar, Listar" +
                  "\nESTSEL         Selecciona los elementos de un estado o de todo el grupo" +
                  "\nESTOCULTAR / ESTMOSTRAR   Oculta o muestra un estado" +
                  "\nESTAISLAR      Aísla el grupo activo o uno de sus estados" +
                  "\nESTFINAISLAR   Termina el aislamiento" +
                  "\nESTMOSTRARTODO Muestra todo: termina el aislamiento y revela los estados ocultos" +
                  "\nESTCOLORES     Activa o desactiva el coloreado por estado (no modifica los objetos)" +
                  "\nESTINFO        Indica en qué grupos y estados está un objeto" +
                  "\nESTIMPORTAR    Importa una lista de grupos principales (.txt/.csv)" +
                  "\nESTEXPORTAR    Exporta un informe CSV de grupos, estados y elementos" +
                  "\nESTLIMPIAR     Quita de los grupos los objetos que ya no existen\n");
        }

        // ======================================================= cambio de estado

        [CommandMethod("ESTTODO", CommandFlags.Modal | CommandFlags.UsePickSet | CommandFlags.Redraw)]
        public void EstToDo() => Asignar(Estado.ToDo);

        [CommandMethod("ESTPROCESO", CommandFlags.Modal | CommandFlags.UsePickSet | CommandFlags.Redraw)]
        public void EstProceso() => Asignar(Estado.Process);

        [CommandMethod("ESTCOMPLETO", CommandFlags.Modal | CommandFlags.UsePickSet | CommandFlags.Redraw)]
        public void EstCompleto() => Asignar(Estado.Complete);

        [CommandMethod("ESTCICLAR", CommandFlags.Modal | CommandFlags.UsePickSet | CommandFlags.Redraw)]
        public void EstCiclar() => Asignar(null);

        static void Asignar(Estado? destino)
        {
            var db = Doc.Database;
            using (var tr = db.TransactionManager.StartTransaction())
            {
                var g = GrupoEditable(db, tr);
                if (g == null) return;
                if (destino == Estado.Process && g.Modo == 2)
                {
                    Decir("\nEl grupo \"" + g.Nombre + "\" está en modo de 2 estados (To Do / Completed). Cambia el modo para usar Process.");
                    return;
                }
                var titulo = destino == null ? "ciclar estado" : Estados.Nombre(destino.Value, g.Modo);
                var ids = Seleccion("\nDesigna objetos para " + titulo + ": ");
                if (ids == null || ids.Count == 0) return;

                var cambios = new Dictionary<ObjectId, Estado>();
                if (destino != null) foreach (var id in ids) cambios[id] = destino.Value;
                else
                {
                    var mapa = Mapa(g);
                    foreach (var id in ids)
                        cambios[id] = Estados.Siguiente(mapa.TryGetValue(id, out var e) ? e : (Estado?)null, g.Modo);
                }
                g.Quitar(cambios.Keys);
                foreach (var kv in cambios) g.Miembros[(int)kv.Value].Add(kv.Key);
                Almacen.Guardar(db, tr, g);
                Colores.ActualizarMapa(db, g);

                foreach (var kv in cambios) AjustarVisible(tr, kv.Key, !g.Oculto(kv.Value), Colores.Activo);
                tr.Commit();

                var resumen = string.Join(", ", cambios.GroupBy(k => k.Value).OrderBy(x => x.Key)
                    .Select(x => x.Count() + " → " + Estados.Nombre(x.Key, g.Modo)));
                Decir("\n" + g.Nombre + ": " + resumen + ".");
            }
            Plugin.MarcarSucio();
        }

        [CommandMethod("ESTQUITAR", CommandFlags.Modal | CommandFlags.UsePickSet | CommandFlags.Redraw)]
        public void EstQuitar()
        {
            var db = Doc.Database;
            using (var tr = db.TransactionManager.StartTransaction())
            {
                var g = GrupoEditable(db, tr);
                if (g == null) return;
                var ids = Seleccion("\nDesigna objetos para quitar del grupo \"" + g.Nombre + "\": ");
                if (ids == null) return;
                var set = new HashSet<ObjectId>(ids);
                int n = g.Quitar(set);
                Almacen.Guardar(db, tr, g);
                Colores.ActualizarMapa(db, g);
                foreach (var id in set) AjustarVisible(tr, id, true, Colores.Activo);
                tr.Commit();
                Decir("\n" + n + " objeto(s) quitados de \"" + g.Nombre + "\".");
            }
            Plugin.MarcarSucio();
        }

        // ======================================================= grupos principales

        [CommandMethod("ESTGRUPO", CommandFlags.Modal)]
        public void EstGrupo()
        {
            var op = TomarParam();
            if (op == null)
            {
                var o = new PromptKeywordOptions("\nGrupo principal [Nuevo/Activar/Renombrar/Cerrar/Reabrir/Modo/Eliminar/Listar] <Listar>: ",
                    "Nuevo Activar RENombrar Cerrar REAbrir Modo Eliminar Listar") { AllowNone = true };
                var r = Ed.GetKeywords(o);
                if (r.Status == PromptStatus.None) op = "Listar";
                else if (r.Status != PromptStatus.OK) return;
                else op = r.StringResult;
            }
            var db = Doc.Database;
            using (var tr = db.TransactionManager.StartTransaction())
            {
                var grupos = Almacen.Grupos(db, tr);
                var activo = Almacen.GrupoActivo(db, tr);
                switch (op)
                {
                    case "Nuevo":
                        {
                            var nombre = PedirTexto("\nNombre del nuevo grupo principal: ");
                            if (string.IsNullOrWhiteSpace(nombre)) return;
                            if (grupos.Any(x => x.Nombre.Equals(nombre, StringComparison.OrdinalIgnoreCase))) { Decir("\nYa existe un grupo con ese nombre."); return; }
                            var g = Almacen.Crear(db, tr, ListaGrupos.Limpiar(nombre));
                            Almacen.SetActivo(db, tr, g.Clave);
                            Decir("\nGrupo \"" + g.Nombre + "\" creado y activo.");
                            break;
                        }
                    case "Activar":
                        {
                            var g = ElegirGrupo(grupos, "\nNombre o número del grupo a activar: ");
                            if (g == null) return;
                            Almacen.SetActivo(db, tr, g.Clave);
                            Decir("\nGrupo activo: " + g.Nombre + (g.Cerrado ? " (cerrado)" : ""));
                            break;
                        }
                    case "RENombrar":
                        {
                            if (activo == null) { SinGrupo(); return; }
                            var nombre = PedirTexto("\nNuevo nombre para \"" + activo.Nombre + "\": ");
                            if (string.IsNullOrWhiteSpace(nombre)) return;
                            activo.Nombre = ListaGrupos.Limpiar(nombre);
                            Almacen.Guardar(db, tr, activo, false);
                            break;
                        }
                    case "Cerrar":
                    case "REAbrir":
                        {
                            if (activo == null) { SinGrupo(); return; }
                            activo.Cerrado = op == "Cerrar";
                            activo.FechaCierre = activo.Cerrado ? DateTime.Now.ToOADate() : 0;
                            Almacen.Guardar(db, tr, activo, false);
                            Decir("\nGrupo \"" + activo.Nombre + "\" " + (activo.Cerrado ? "cerrado (terminado)." : "reabierto."));
                            break;
                        }
                    case "Modo":
                        {
                            if (activo == null) { SinGrupo(); return; }
                            CambiarModo(activo, activo.Modo == 3 ? 2 : 3);
                            Almacen.Guardar(db, tr, activo);
                            Decir("\nModo de \"" + activo.Nombre + "\": " + (activo.Modo == 3 ? "To Do / Process / Complete" : "To Do / Completed"));
                            break;
                        }
                    case "Eliminar":
                        {
                            if (activo == null) { SinGrupo(); return; }
                            var k = new PromptKeywordOptions("\n¿Eliminar el grupo \"" + activo.Nombre + "\"? Los objetos no se borran [Si/No] <No>: ", "Si No") { AllowNone = true };
                            var r = Ed.GetKeywords(k);
                            if (r.Status != PromptStatus.OK || r.StringResult != "Si") return;
                            foreach (var id in activo.TodosLosMiembros()) AjustarVisible(tr, id, true, false);
                            Almacen.Eliminar(db, tr, activo.Clave);
                            Decir("\nGrupo eliminado.");
                            break;
                        }
                    default:
                        {
                            if (grupos.Count == 0) { Decir("\nNo hay grupos en este dibujo. Usa ESTGRUPO > Nuevo o ESTIMPORTAR."); break; }
                            int i = 1;
                            foreach (var g in grupos)
                                Decir(string.Format("\n{0,3}. {1}{2}  [{3} To Do · {4} Process · {5} Complete]{6}", i++, g.Nombre,
                                    g.Clave == activo?.Clave ? "  (activo)" : "", g.Cuenta(Estado.ToDo), g.Cuenta(Estado.Process),
                                    g.Cuenta(Estado.Complete), g.Cerrado ? "  CERRADO" : ""));
                            break;
                        }
                }
                tr.Commit();
            }
            Plugin.MarcarSucio();
        }

        /// <summary>Al pasar a 2 estados, lo que estaba en Process vuelve a To Do.</summary>
        internal static void CambiarModo(Grupo g, int modo)
        {
            if (modo == 2 && g.Modo == 3)
            {
                g.Miembros[0].AddRange(g.Miembros[1]);
                g.Miembros[1].Clear();
                g.SetOculto(Estado.Process, false);
            }
            g.Modo = modo;
        }

        // ======================================================= visibilidad

        [CommandMethod("ESTOCULTAR", CommandFlags.Modal)]
        public void EstOcultar() => Visibilidad(true);

        [CommandMethod("ESTMOSTRAR", CommandFlags.Modal)]
        public void EstMostrar() => Visibilidad(false);

        static void Visibilidad(bool ocultar)
        {
            var db = Doc.Database;
            using (var tr = db.TransactionManager.StartTransaction())
            {
                var g = Almacen.GrupoActivo(db, tr);
                if (g == null) { SinGrupo(); return; }
                var est = PedirEstado(ocultar ? "ocultar" : "mostrar", g, false);
                if (est == null) return;
                g.SetOculto(est.Value, ocultar);
                Almacen.Guardar(db, tr, g, false);
                foreach (var id in g.Miembros[(int)est.Value]) AjustarVisible(tr, id, !ocultar, false);
                tr.Commit();
                Decir("\n" + Estados.Nombre(est.Value, g.Modo) + (ocultar ? " oculto" : " visible") + " (" + g.Cuenta(est.Value) + " objetos).");
            }
            Plugin.MarcarSucio();
        }

        [CommandMethod("ESTAISLAR", CommandFlags.Modal)]
        public void EstAislar()
        {
            var db = Doc.Database;
            using (var tr = db.TransactionManager.StartTransaction())
            {
                var g = Almacen.GrupoActivo(db, tr);
                if (g == null) { SinGrupo(); return; }
                var p = TomarParam();
                Estado? est = null;
                if (p == null)
                {
                    var etiquetas = g.Modo == 3 ? "Grupo ToDo Process Complete" : "Grupo ToDo Complete";
                    var o = new PromptKeywordOptions("\nAislar [" + etiquetas.Replace(' ', '/') + "] <Grupo>: ", etiquetas) { AllowNone = true };
                    var r = Ed.GetKeywords(o);
                    if (r.Status == PromptStatus.OK && r.StringResult != "Grupo" && Estados.TryParse(r.StringResult, out var e1)) est = e1;
                    else if (r.Status != PromptStatus.OK && r.Status != PromptStatus.None) return;
                }
                else if (Estados.TryParse(p, out var e2)) est = e2;

                var quedan = new HashSet<ObjectId>(est == null ? g.TodosLosMiembros() : g.Miembros[(int)est.Value]);
                // terminar el aislamiento anterior antes de empezar otro
                var previos = Almacen.Aislados(db, tr);
                RestaurarAislados(tr, g, previos);

                var ocultados = new List<ObjectId>();
                var esp = (BlockTableRecord)tr.GetObject(db.CurrentSpaceId, OpenMode.ForRead);
                foreach (ObjectId id in esp)
                {
                    if (quedan.Contains(id)) continue;
                    var ent = tr.GetObject(id, OpenMode.ForRead) as Entity;
                    if (ent == null || !ent.Visible || ent is Viewport) continue;
                    ent = (Entity)tr.GetObject(id, OpenMode.ForWrite, false, true);
                    ent.Visible = false;
                    ocultados.Add(id);
                }
                // los miembros que quedan aislados se muestran aunque su estado estuviera oculto
                if (est != null) { foreach (var id in quedan) AjustarVisible(tr, id, true, false); }
                Almacen.SetAislados(db, tr, ocultados);
                tr.Commit();
                Decir("\nAislado: " + g.Nombre + (est == null ? "" : " / " + Estados.Nombre(est.Value, g.Modo)) +
                      " (" + quedan.Count + " visibles, " + ocultados.Count + " ocultos). ESTFINAISLAR para volver.");
            }
            Plugin.MarcarSucio();
        }

        [CommandMethod("ESTFINAISLAR", CommandFlags.Modal)]
        public void EstFinAislar()
        {
            var db = Doc.Database;
            using (var tr = db.TransactionManager.StartTransaction())
            {
                var ids = Almacen.Aislados(db, tr);
                var g = Almacen.GrupoActivo(db, tr);
                int n = RestaurarAislados(tr, g, ids);
                // los estados ocultos vuelven a ocultarse (por si el aislamiento de un estado los mostró)
                if (g != null)
                    foreach (var e in Estados.Todos)
                        if (g.Oculto(e)) foreach (var id in g.Miembros[(int)e]) AjustarVisible(tr, id, false, false);
                Almacen.SetAislados(db, tr, new ObjectId[0]);
                tr.Commit();
                Decir("\nAislamiento terminado: " + n + " objeto(s) visibles de nuevo.");
            }
            Plugin.MarcarSucio();
        }

        static int RestaurarAislados(Transaction tr, Grupo g, List<ObjectId> ids)
        {
            int n = 0;
            var mapa = g != null ? Mapa(g) : new Dictionary<ObjectId, Estado>();
            foreach (var id in ids)
            {
                if (mapa.TryGetValue(id, out var e) && g.Oculto(e)) continue;
                if (AjustarVisible(tr, id, true, false)) n++;
            }
            return n;
        }

        [CommandMethod("ESTMOSTRARTODO", CommandFlags.Modal)]
        public void EstMostrarTodo()
        {
            var db = Doc.Database;
            using (var tr = db.TransactionManager.StartTransaction())
            {
                int n = 0;
                foreach (var id in Almacen.Aislados(db, tr)) if (AjustarVisible(tr, id, true, false)) n++;
                Almacen.SetAislados(db, tr, new ObjectId[0]);
                foreach (var g in Almacen.Grupos(db, tr))
                {
                    if (g.Ocultos == 0) continue;
                    foreach (var e in Estados.Todos)
                        if (g.Oculto(e)) foreach (var id in g.Miembros[(int)e]) if (AjustarVisible(tr, id, true, false)) n++;
                    g.Ocultos = 0;
                    Almacen.Guardar(db, tr, g, false);
                }
                tr.Commit();
                Decir("\nTodo visible (" + n + " objeto(s) revelados).");
            }
            Plugin.MarcarSucio();
        }

        // ======================================================= selección y consulta

        [CommandMethod("ESTSEL", CommandFlags.Modal | CommandFlags.Redraw)]
        public void EstSel()
        {
            var db = Doc.Database;
            List<ObjectId> ids;
            string que;
            using (var tr = db.TransactionManager.StartOpenCloseTransaction())
            {
                var g = Almacen.GrupoActivo(db, tr);
                if (g == null) { SinGrupo(); return; }
                var est = PedirEstado("seleccionar", g, true, out bool todo);
                if (est == null && !todo) return;
                var origen = todo ? g.TodosLosMiembros() : g.Miembros[(int)est.Value];
                // solo lo que está en el espacio actual y visible (lo demás no se puede seleccionar)
                ids = origen.Where(id =>
                {
                    var ent = tr.GetObject(id, OpenMode.ForRead) as Entity;
                    return ent != null && ent.OwnerId == db.CurrentSpaceId && ent.Visible;
                }).ToList();
                que = g.Nombre + (todo ? "" : " / " + Estados.Nombre(est.Value, g.Modo));
                tr.Commit();
            }
            Ed.SetImpliedSelection(ids.ToArray());
            Decir("\n" + ids.Count + " objeto(s) seleccionados de " + que + ".");
        }

        /// <summary>Uso interno de la paleta: selecciona un objeto y encuadra la vista en él.</summary>
        [CommandMethod("ESTIR", CommandFlags.Modal | CommandFlags.Redraw)]
        public void EstIr()
        {
            var id = IrA;
            IrA = ObjectId.Null;
            if (id.IsNull || id.IsErased || id.Database != Doc.Database) return;
            var db = Doc.Database;
            Extents3d? ext = null;
            bool enEspacio;
            using (var tr = db.TransactionManager.StartOpenCloseTransaction())
            {
                var ent = (Entity)tr.GetObject(id, OpenMode.ForRead);
                enEspacio = ent.OwnerId == db.CurrentSpaceId;
                try { ext = ent.GeometricExtents; } catch { }
                tr.Commit();
            }
            if (!enEspacio) { Decir("\nEl objeto está en otro espacio o presentación."); return; }
            if (ext != null) Encuadrar(Ed, ext.Value);
            Ed.SetImpliedSelection(new[] { id });
        }

        [CommandMethod("ESTINFO", CommandFlags.Modal | CommandFlags.UsePickSet)]
        public void EstInfo()
        {
            var ids = Seleccion("\nDesigna objetos a consultar: ");
            if (ids == null) return;
            var db = Doc.Database;
            using (var tr = db.TransactionManager.StartOpenCloseTransaction())
            {
                var grupos = Almacen.Grupos(db, tr);
                foreach (var id in ids.Take(30))
                {
                    var ent = tr.GetObject(id, OpenMode.ForRead) as Entity;
                    var en = grupos.Select(g => new { g, e = g.EstadoDe(id) }).Where(x => x.e != null)
                        .Select(x => x.g.Nombre + ": " + Estados.Nombre(x.e.Value, x.g.Modo) + (x.g.Cerrado ? " (cerrado)" : "")).ToList();
                    Decir("\n" + Describir(ent) + " → " + (en.Count == 0 ? "sin grupo" : string.Join(" | ", en)));
                }
                if (ids.Count > 30) Decir("\n... y " + (ids.Count - 30) + " más.");
                tr.Commit();
            }
        }

        [CommandMethod("ESTLIMPIAR", CommandFlags.Modal)]
        public void EstLimpiar()
        {
            // Al leer ya se descartan los objetos borrados; reescribir cada grupo los quita del DWG.
            var db = Doc.Database;
            using (var tr = db.TransactionManager.StartTransaction())
            {
                var gs = Almacen.Grupos(db, tr);
                foreach (var g in gs) Almacen.Guardar(db, tr, g);
                tr.Commit();
                Decir("\n" + gs.Count + " grupo(s) revisados.");
            }
            Plugin.MarcarSucio();
        }

        // ======================================================= colores

        [CommandMethod("ESTCOLORES", CommandFlags.Modal)]
        public void EstColores()
        {
            var p = TomarParam();
            bool on = p == null ? !Colores.Activo : p == "1";
            var db = Doc.Database;
            using (var tr = db.TransactionManager.StartOpenCloseTransaction())
            {
                Colores.ActualizarMapa(db, Almacen.GrupoActivo(db, tr));
                tr.Commit();
            }
            Colores.Activar(on);
            Ed.Regen();
            Decir("\nColorear por estado: " + (on ? "activado (To Do rojo, Process naranja, Complete verde)" : "desactivado") + ".");
            Plugin.MarcarSucio();
        }

        // ======================================================= importar / exportar

        [CommandMethod("ESTIMPORTAR", CommandFlags.Modal)]
        public void EstImportar()
        {
            List<FilaGrupo> filas;
            var p = TomarParam();
            if (p == "PORTAPAPELES")
            {
                string txt = "";
                try { txt = System.Windows.Forms.Clipboard.GetText(); } catch { }
                filas = ListaGrupos.Leer(txt);
                if (filas.Count == 0) { Decir("\nEl portapapeles no contiene una lista de nombres."); return; }
            }
            else
            {
                string ruta = p;
                if (string.IsNullOrEmpty(ruta) && SinDialogos()) ruta = PedirRuta("\nArchivo de lista (.txt/.csv): ");
                if (string.IsNullOrEmpty(ruta))
                {
                    using (var dlg = new System.Windows.Forms.OpenFileDialog
                    {
                        Title = "Importar lista de grupos principales",
                        Filter = "Listas (*.txt;*.csv)|*.txt;*.csv|Todos los archivos (*.*)|*.*",
                    })
                    {
                        if (dlg.ShowDialog() != System.Windows.Forms.DialogResult.OK) return;
                        ruta = dlg.FileName;
                    }
                }
                try { filas = ListaGrupos.LeerArchivo(ruta); }
                catch (System.Exception ex) { Decir("\nNo se pudo leer el archivo: " + ex.Message); return; }
            }
            Importar(filas);
        }

        internal static void Importar(List<FilaGrupo> filas)
        {
            var db = Doc.Database;
            int nuevos = 0, repetidos = 0;
            using (var tr = db.TransactionManager.StartTransaction())
            {
                var existentes = new HashSet<string>(Almacen.Grupos(db, tr).Select(g => g.Nombre), StringComparer.OrdinalIgnoreCase);
                Grupo primero = null;
                foreach (var f in filas)
                {
                    if (!existentes.Add(f.Nombre)) { repetidos++; continue; }
                    var g = Almacen.Crear(db, tr, f.Nombre, f.Descripcion, f.Modo, f.Cerrado);
                    if (primero == null && !g.Cerrado) primero = g;
                    nuevos++;
                }
                if (Almacen.Activo(db, tr) is var a && (string.IsNullOrEmpty(a) || Almacen.Grupo(db, tr, a) == null) && primero != null)
                    Almacen.SetActivo(db, tr, primero.Clave);
                tr.Commit();
            }
            Decir("\nImportados " + nuevos + " grupo(s)" + (repetidos > 0 ? "; " + repetidos + " ya existían y se omitieron" : "") + ".");
            Plugin.MarcarSucio();
        }

        [CommandMethod("ESTEXPORTAR", CommandFlags.Modal)]
        public void EstExportar()
        {
            var doc = Doc;
            string ruta = SinDialogos() ? PedirRuta("\nArchivo CSV de salida: ") : null;
            if (ruta == null)
            using (var dlg = new System.Windows.Forms.SaveFileDialog
            {
                Title = "Exportar informe de estados",
                Filter = "CSV (separado por ;)|*.csv",
                FileName = Path.GetFileNameWithoutExtension(doc.Name) + "_estados.csv",
            })
            {
                if (dlg.ShowDialog() != System.Windows.Forms.DialogResult.OK) return;
                ruta = dlg.FileName;
            }
            var db = doc.Database;
            var sb = new StringBuilder();
            sb.AppendLine("Grupo;Estado del grupo;Modo;Estado;Handle;Tipo;Capa;Espacio");
            int filas = 0;
            using (var tr = db.TransactionManager.StartOpenCloseTransaction())
            {
                foreach (var g in Almacen.Grupos(db, tr))
                {
                    if (g.Total == 0)
                        sb.AppendLine(Csv(g.Nombre) + ";" + (g.Cerrado ? "Cerrado" : "Abierto") + ";" + g.Modo + ";;;;;");
                    foreach (var e in Estados.Todos)
                        foreach (var id in g.Miembros[(int)e])
                        {
                            var ent = tr.GetObject(id, OpenMode.ForRead) as Entity;
                            if (ent == null) continue;
                            var esp = tr.GetObject(ent.OwnerId, OpenMode.ForRead) as BlockTableRecord;
                            string espacio = esp == null ? "" : esp.IsLayout ? ((Layout)tr.GetObject(esp.LayoutId, OpenMode.ForRead)).LayoutName : esp.Name;
                            sb.AppendLine(string.Join(";", Csv(g.Nombre), g.Cerrado ? "Cerrado" : "Abierto", g.Modo.ToString(),
                                Estados.Nombre(e, g.Modo), "'" + ent.Handle, ent.GetRXClass().DxfName, Csv(ent.Layer), Csv(espacio)));
                            filas++;
                        }
                }
                tr.Commit();
            }
            try { File.WriteAllText(ruta, sb.ToString(), new UTF8Encoding(true)); }
            catch (System.Exception ex) { Decir("\nNo se pudo escribir el archivo: " + ex.Message); return; }
            Decir("\nInforme exportado (" + filas + " elementos): " + ruta);
        }

        static string Csv(string s) => s == null ? "" : (s.IndexOfAny(new[] { ';', '"', '\n' }) >= 0 ? "\"" + s.Replace("\"", "\"\"") + "\"" : s);

        // ======================================================= utilidades

        internal static Dictionary<ObjectId, Estado> Mapa(Grupo g)
        {
            var m = new Dictionary<ObjectId, Estado>();
            foreach (var e in Estados.Todos) foreach (var id in g.Miembros[(int)e]) m[id] = e;
            return m;
        }

        /// <summary>Cambia la visibilidad (también en capas bloqueadas). Devuelve true si cambió.</summary>
        internal static bool AjustarVisible(Transaction tr, ObjectId id, bool visible, bool redibujar)
        {
            if (id.IsNull || id.IsErased || !id.IsValid) return false;
            var ent = tr.GetObject(id, OpenMode.ForRead, false) as Entity;
            if (ent == null) return false;
            if (ent.Visible == visible && !redibujar) return false;
            ent = (Entity)tr.GetObject(id, OpenMode.ForWrite, false, true);
            bool cambio = ent.Visible != visible;
            if (cambio) ent.Visible = visible;
            else ent.RecordGraphicsModified(true);
            return cambio;
        }

        static Grupo GrupoEditable(Database db, Transaction tr)
        {
            var g = Almacen.GrupoActivo(db, tr);
            if (g == null) { SinGrupo(); return null; }
            if (g.Cerrado)
            {
                Decir("\nEl grupo \"" + g.Nombre + "\" está cerrado (terminado). Reábrelo para cambiar estados.");
                return null;
            }
            if (Almacen.Activo(db, tr) != g.Clave) Almacen.SetActivo(db, tr, g.Clave);
            return g;
        }

        static void SinGrupo() => Decir("\nNo hay un grupo principal activo. Crea uno desde la paleta (ESTADOS) o con ESTGRUPO > Nuevo.");

        static List<ObjectId> Seleccion(string mensaje)
        {
            var r = Ed.SelectImplied();
            if (r.Status == PromptStatus.OK && r.Value != null && r.Value.Count > 0)
            {
                Ed.SetImpliedSelection(new ObjectId[0]);
                return r.Value.GetObjectIds().ToList();
            }
            var o = new PromptSelectionOptions { MessageForAdding = mensaje };
            r = Ed.GetSelection(o);
            return r.Status == PromptStatus.OK ? r.Value.GetObjectIds().ToList() : null;
        }

        /// <summary>FILEDIA = 0 (scripts, macros): pedir rutas en la línea de comandos en vez de cuadros de diálogo.</summary>
        static bool SinDialogos()
        {
            try { return Convert.ToInt32(AcCore.GetSystemVariable("FILEDIA")) == 0; } catch { return false; }
        }

        static string PedirRuta(string msg)
        {
            var r = Ed.GetString(new PromptStringOptions(msg) { AllowSpaces = true });
            return r.Status == PromptStatus.OK && r.StringResult.Trim().Length > 0 ? r.StringResult.Trim().Trim('"') : null;
        }

        static string PedirTexto(string msg)
        {
            var p = TomarParam();
            if (p != null) return p;
            var r = Ed.GetString(new PromptStringOptions(msg) { AllowSpaces = true });
            return r.Status == PromptStatus.OK ? r.StringResult.Trim() : null;
        }

        static Grupo ElegirGrupo(List<Grupo> grupos, string msg)
        {
            var t = PedirTexto(msg);
            if (string.IsNullOrWhiteSpace(t)) return null;
            if (int.TryParse(t, out int n) && n >= 1 && n <= grupos.Count) return grupos[n - 1];
            var g = grupos.FirstOrDefault(x => x.Nombre.Equals(t, StringComparison.OrdinalIgnoreCase) || x.Clave == t)
                 ?? grupos.FirstOrDefault(x => x.Nombre.IndexOf(t, StringComparison.OrdinalIgnoreCase) >= 0);
            if (g == null) Decir("\nNo hay ningún grupo \"" + t + "\".");
            return g;
        }

        static Estado? PedirEstado(string accion, Grupo g, bool permitirTodo) => PedirEstado(accion, g, permitirTodo, out _);

        static Estado? PedirEstado(string accion, Grupo g, bool permitirTodo, out bool todo)
        {
            todo = false;
            var p = TomarParam();
            if (p == null)
            {
                var kw = (g.Modo == 3 ? "ToDo Process Complete" : "ToDo Complete") + (permitirTodo ? " Grupo" : "");
                var o = new PromptKeywordOptions("\nEstado a " + accion + " [" + kw.Replace(' ', '/') + "]: ", kw);
                var r = Ed.GetKeywords(o);
                if (r.Status != PromptStatus.OK) return null;
                p = r.StringResult;
            }
            if (permitirTodo && p == "Grupo") { todo = true; return null; }
            return Estados.TryParse(p, out var e) ? e : (Estado?)null;
        }

        internal static string Describir(Entity ent)
        {
            if (ent == null) return "(objeto no disponible)";
            string tipo = ent.GetRXClass().DxfName;
            if (string.IsNullOrEmpty(tipo)) tipo = ent.GetType().Name;
            return tipo + " · " + ent.Layer + " · [" + ent.Handle + "]";
        }

        internal static void Encuadrar(Editor ed, Extents3d ext)
        {
            using (var view = ed.GetCurrentView())
            {
                var wcs2dcs = Matrix3d.PlaneToWorld(view.ViewDirection);
                wcs2dcs = Matrix3d.Displacement(view.Target - Point3d.Origin) * wcs2dcs;
                wcs2dcs = Matrix3d.Rotation(-view.ViewTwist, view.ViewDirection, view.Target) * wcs2dcs;
                wcs2dcs = wcs2dcs.Inverse();
                ext.TransformBy(wcs2dcs);
                double w = Math.Max(ext.MaxPoint.X - ext.MinPoint.X, 1e-6), h = Math.Max(ext.MaxPoint.Y - ext.MinPoint.Y, 1e-6);
                double asp = view.Width / Math.Max(view.Height, 1e-9);
                if (w / h > asp) h = w / asp; else w = h * asp;
                view.CenterPoint = new Point2d((ext.MinPoint.X + ext.MaxPoint.X) / 2, (ext.MinPoint.Y + ext.MaxPoint.Y) / 2);
                view.Width = w * 1.6;
                view.Height = h * 1.6;
                ed.SetCurrentView(view);
            }
        }
    }
}
