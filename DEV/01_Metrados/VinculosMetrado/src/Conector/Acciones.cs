// Acciones sobre el dibujo que pide la aplicación: ir a objetos (cambiando de layout), selección, designar, elegir zona y resaltar.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Geometry;
using Autodesk.AutoCAD.GraphicsInterface;
using Autodesk.AutoCAD.Runtime;
using AcCore = Autodesk.AutoCAD.ApplicationServices.Core.Application;
using Polyline = Autodesk.AutoCAD.DatabaseServices.Polyline;

namespace VinculosMetrado
{
    internal sealed class ResultadoIr
    {
        public bool Ok;
        public bool DibujoNoAbierto;
        public string Dibujo = "";
        public string Espacio = "";
        public int Objetos;
        public int Faltan;
        public int OtrosEspacios;
        public List<string> Borrados = new List<string>();
        public List<string> OcultosHide = new List<string>();
        public List<string> OtraPartida = new List<string>();   // no se dibujan por «Ver solo …» de la paleta de secciones
        public List<string> CapasApagadas = new List<string>();
        public List<string> CapasInutilizadas = new List<string>();
        public bool HayOcultos => OcultosHide.Count > 0 || OtraPartida.Count > 0 || CapasApagadas.Count > 0 || CapasInutilizadas.Count > 0;
        public string Advertencia = "";
        public string Mensaje = "";
        public long Hwnd;

        public object AObjetoApi() => new
        {
            ok = Ok,
            dibujoNoAbierto = DibujoNoAbierto,
            dibujo = Dibujo,
            espacio = Espacio,
            objetos = Objetos,
            faltan = Faltan,
            otrosEspacios = OtrosEspacios,
            borrados = Borrados,
            ocultosHide = OcultosHide,
            otraPartida = OtraPartida,
            capasApagadas = CapasApagadas,
            capasInutilizadas = CapasInutilizadas,
            hayOcultos = HayOcultos,
            advertencia = Advertencia,
            mensaje = string.IsNullOrEmpty(Mensaje) ? Advertencia : Mensaje,
            hwnd = Hwnd,
        };
    }

    internal static class Acciones
    {
        static Document Doc => AcCore.DocumentManager.MdiActiveDocument ?? throw new InvalidOperationException("No hay un dibujo abierto en AutoCAD.");

        /// <summary>Documento abierto por su ruta o, si el pedido no trae carpeta, por su nombre (con o sin .dwg). Vacío = el activo; null = no está abierto.</summary>
        public static Document ResolverDoc(string dibujo = null)
        {
            var dm = AcCore.DocumentManager;
            if (string.IsNullOrWhiteSpace(dibujo)) return dm.MdiActiveDocument;
            var l = dm.Cast<Document>().Where(d => d != null).ToList();
            var ruta = DibujoPedido.Abierto(l.Select(d => d.Name), dibujo);
            return ruta == null ? null : l.First(d => d.Name == ruta);
        }

        /// <summary>Pasa a ese dibujo. Solo fuera del contexto de comando. Si AutoCAD no cambia, error: lo que sigue actuaría sobre el que no es.</summary>
        internal static void Activar(Document doc)
        {
            var dm = AcCore.DocumentManager;
            if (dm.MdiActiveDocument != doc) dm.MdiActiveDocument = doc;
            if (dm.MdiActiveDocument != doc) throw new InvalidOperationException("AutoCAD no pudo pasar al dibujo " + Path.GetFileName(doc.Name) + ". Actívalo y repite.");
        }

        /// <summary>Lista todos los dibujos abiertos actualmente en esta instancia de AutoCAD (Multi-DWG).</summary>
        public static object DibujosAbiertos()
        {
            var dm = AcCore.DocumentManager;
            var activo = dm.MdiActiveDocument;
            var lista = new List<object>();
            foreach (Document d in dm)
            {
                if (d == null) continue;
                double factor = 1.0;
                string ins = "";
                try
                {
                    ins = d.Database.Insunits.ToString();
                    factor = d.Database.Insunits == UnitsValue.Centimeters ? 0.01 : d.Database.Insunits == UnitsValue.Millimeters ? 0.001 : 1.0;
                }
                catch { }
                lista.Add(new
                {
                    nombre = Path.GetFileName(d.Name ?? ""),
                    ruta = d.Name ?? "",
                    activo = ReferenceEquals(d, activo),
                    insunits = ins,
                    factorSugerido = factor,
                });
            }
            return new { dibujos = lista, hwnd = Ventana() };
        }

        /// <summary>Abre un archivo DWG en AutoCAD (cuando el usuario confirma abrir un dibujo cerrado en modo Multi-DWG).</summary>
        public static object AbrirDibujo(string ruta)
        {
            if (string.IsNullOrWhiteSpace(ruta)) return new { ok = false, mensaje = "No se indicó la ruta del dibujo." };
            var ya = ResolverDoc(ruta);
            if (ya != null)
            {
                Activar(ya);
                return new { ok = true, yaAbierto = true, dibujo = ya.Name, nombre = Path.GetFileName(ya.Name), hwnd = Ventana() };
            }
            if (!File.Exists(ruta))
                return new { ok = false, mensaje = "El archivo no existe en disco: " + ruta };
            var doc = AcCore.DocumentManager.Open(ruta, false);
            Activar(doc);
            return new { ok = true, yaAbierto = false, dibujo = doc.Name, nombre = Path.GetFileName(doc.Name), hwnd = Ventana() };
        }

        public static ObjectId Id(Database db, string handle)
        {
            try
            {
                var h = new Handle(Convert.ToInt64(handle, 16));
                return db.TryGetObjectId(h, out var id) && !id.IsErased ? id : ObjectId.Null;
            }
            catch { return ObjectId.Null; }
        }

        /// <summary>Selecciona los objetos y encuadra la vista (soporta Multi-DWG, diagnóstico de ocultos por HIDEOBJECTS/capas y opción mostrarOcultos).</summary>
        public static object Ir(List<string> handles, bool seleccionar = true, string dibujo = null, bool mostrarOcultos = false) =>
            IrDetallado(handles, seleccionar, dibujo, mostrarOcultos).AObjetoApi();

        internal static ResultadoIr IrDetallado(List<string> handles, bool seleccionar = true, string dibujo = null, bool mostrarOcultos = false)
        {
            var res = new ResultadoIr { Hwnd = Ventana() };
            if (handles == null || handles.Count == 0) { res.Mensaje = "No se indicaron objetos."; return res; }
            Document doc;
            if (!string.IsNullOrWhiteSpace(dibujo))
            {
                doc = ResolverDoc(dibujo);
                if (doc == null)
                {
                    res.DibujoNoAbierto = true;
                    res.Dibujo = dibujo;
                    res.Mensaje = "El dibujo «" + Path.GetFileName(dibujo) + "» no está abierto en AutoCAD.";
                    return res;
                }
                Activar(doc);
            }
            else
            {
                doc = Doc;
            }

            res.Dibujo = Path.GetFileName(doc.Name ?? "");
            var db = doc.Database;
            var ed = doc.Editor;
            var ids = new List<ObjectId>();
            var vistos = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var h in handles)
            {
                if (string.IsNullOrWhiteSpace(h) || !vistos.Add(h.Trim())) continue;
                var id = Id(db, h.Trim());
                if (id.IsNull) res.Borrados.Add(h.Trim());
                else ids.Add(id);
            }
            res.Faltan = res.Borrados.Count;
            if (ids.Count == 0)
            {
                res.Mensaje = "Ningún objeto vinculado existe en el dibujo «" + res.Dibujo + "» (fueron borrados o pertenecen a otro DWG).";
                res.Advertencia = res.Mensaje;
                return res;
            }

            string espacio = null;
            Extents3d? ext = null;
            var enEspacio = new List<ObjectId>();
            var capasApagadas = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var capasInutilizadas = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var idsOcultosHide = new List<ObjectId>();
            var idsCapasMostrar = new HashSet<ObjectId>();
            var capasObjetos = new HashSet<ObjectId>();

            using (var tr = db.TransactionManager.StartOpenCloseTransaction())
            {
                var entidades = new List<(ObjectId id, Entity ent)>();
                foreach (var i in ids)
                {
                    if (tr.GetObject(i, OpenMode.ForRead, false) is Entity ent) entidades.Add((i, ent));
                    else res.Borrados.Add(i.Handle.ToString());
                }
                if (entidades.Count == 0)
                {
                    tr.Commit();
                    res.Faltan = res.Borrados.Count;
                    res.Mensaje = "Ningún objeto gráfico vinculado existe en «" + res.Dibujo + "».";
                    res.Advertencia = res.Mensaje;
                    return res;
                }
                var porEspacio = entidades.GroupBy(x => x.ent.OwnerId).OrderByDescending(g => g.Count()).First();
                var btr = (BlockTableRecord)tr.GetObject(porEspacio.Key, OpenMode.ForRead);
                espacio = btr.LayoutId.IsNull ? "Model" : ((Layout)tr.GetObject(btr.LayoutId, OpenMode.ForRead)).LayoutName;
                foreach (var (i, ent) in porEspacio)
                {
                    enEspacio.Add(i);
                    capasObjetos.Add(ent.LayerId);
                    if (SoloPartida.Oculta(ent)) res.OtraPartida.Add(i.Handle.ToString());
                    if (!ent.Visible)
                    {
                        res.OcultosHide.Add(i.Handle.ToString());
                        idsOcultosHide.Add(i);
                    }
                    try
                    {
                        var ltr = (LayerTableRecord)tr.GetObject(ent.LayerId, OpenMode.ForRead);
                        if (ltr.IsOff) { capasApagadas.Add(ltr.Name); idsCapasMostrar.Add(ent.LayerId); }
                        if (ltr.IsFrozen) { capasInutilizadas.Add(ltr.Name); idsCapasMostrar.Add(ent.LayerId); }
                    }
                    catch { }
                    try { var e = ent.GeometricExtents; if (ext == null) ext = e; else { var x = ext.Value; x.AddExtents(e); ext = x; } } catch { }
                }
                tr.Commit();
            }

            if (mostrarOcultos && res.OtraPartida.Count > 0)
            {
                // todas las capas de los objetos, también las que encendió la opción: al quitarla se apagarían y dejarían de verse
                SoloPartida.Conservar(doc, capasObjetos);
                PaletaSecciones.MostrarTodo();
                if (SoloPartida.Pendiente) PaletaSecciones.Refrescar();   // dentro de un comando se completa cuando AutoCAD quede libre
                res.OtraPartida.Clear();
            }
            else if (mostrarOcultos) SoloPartida.Conservar(doc, capasObjetos);

            // Si el usuario pidió explícitamente mostrar los elementos ocultos (botón "Mostrar / Encender")
            if (mostrarOcultos && (idsOcultosHide.Count > 0 || idsCapasMostrar.Count > 0))
            {
                using (doc.LockDocument())
                using (var tr = db.TransactionManager.StartTransaction())
                {
                    foreach (var lid in idsCapasMostrar)
                    {
                        try
                        {
                            var ltr = (LayerTableRecord)tr.GetObject(lid, OpenMode.ForWrite);
                            if (ltr.IsOff) ltr.IsOff = false;
                            if (ltr.IsFrozen && lid != db.Clayer) ltr.IsFrozen = false;
                        }
                        catch { }
                    }
                    foreach (var eid in idsOcultosHide)
                    {
                        try
                        {
                            var ent = (Entity)tr.GetObject(eid, OpenMode.ForWrite);
                            ent.Visible = true;
                        }
                        catch { }
                    }
                    tr.Commit();
                }
                // Recalcular extensión tras mostrar y limpiar avisos ya resueltos
                capasApagadas.Clear();
                capasInutilizadas.Clear();
                res.OcultosHide.Clear();
                ext = null;
                using (var tr = db.TransactionManager.StartOpenCloseTransaction())
                {
                    foreach (var i in enEspacio)
                        try { var e = ((Entity)tr.GetObject(i, OpenMode.ForRead)).GeometricExtents; if (ext == null) ext = e; else { var x = ext.Value; x.AddExtents(e); ext = x; } } catch { }
                    tr.Commit();
                }
                try { ed.Regen(); } catch { }
            }

            res.CapasApagadas.AddRange(capasApagadas.OrderBy(x => x, StringComparer.OrdinalIgnoreCase));
            res.CapasInutilizadas.AddRange(capasInutilizadas.OrderBy(x => x, StringComparer.OrdinalIgnoreCase));

            var lm = LayoutManager.Current;
            if (!string.Equals(lm.CurrentLayout, espacio, StringComparison.OrdinalIgnoreCase))
                using (doc.LockDocument())
                    // recién activado el dibujo, LayoutManager puede fallar con eSetFailed; a Modelo también se llega por TILEMODE
                    try { lm.CurrentLayout = espacio; } catch (Autodesk.AutoCAD.Runtime.Exception) when (espacio == "Model") { AcCore.SetSystemVariable("TILEMODE", 1); }
            else if (espacio != "Model" && db.TileMode == false)
                try { ed.SwitchToPaperSpace(); } catch { }
            if (ext != null) Encuadrar(ed, ext.Value);
            if (seleccionar)
            {
                ed.SetImpliedSelection(enEspacio.ToArray());
                if (enEspacio.Count <= 400)
                {
                    var hs = string.Join(" ", enEspacio.Select(i => "\"" + i.Handle.ToString() + "\""));
                    try { doc.SendStringToExecute("(progn (setq vmt:ss (ssadd)) (foreach h '(" + hs + ") (if (handent h) (ssadd (handent h) vmt:ss))) (sssetfirst nil vmt:ss) (setq vmt:ss nil) (princ)) ", true, false, false); } catch { }
                }
            }
            else ed.SetImpliedSelection(new ObjectId[0]);
            try { Autodesk.AutoCAD.Internal.Utils.SetFocusToDwgView(); } catch { }

            var partesAviso = new List<string>();
            if (res.OcultosHide.Count > 0)
                partesAviso.Add(res.OcultosHide.Count + " objeto(s) oculto(s) mediante HIDEOBJECTS/ISOLATEOBJECTS (" + string.Join(", ", res.OcultosHide.Take(5)) + (res.OcultosHide.Count > 5 ? "…" : "") + ")");
            if (res.OtraPartida.Count > 0)
                partesAviso.Add(res.OtraPartida.Count + " objeto(s) de otra revisión: oculto(s) por «Ver solo " + Rutina.De(PaletaSecciones.Partida).Titulo + "» (" + string.Join(", ", res.OtraPartida.Take(5)) + (res.OtraPartida.Count > 5 ? "…" : "") + ")");
            if (res.CapasApagadas.Count > 0)
                partesAviso.Add("capa(s) apagada(s): " + string.Join(", ", res.CapasApagadas));
            if (res.CapasInutilizadas.Count > 0)
                partesAviso.Add("capa(s) inutilizada(s): " + string.Join(", ", res.CapasInutilizadas));
            if (res.Borrados.Count > 0)
                partesAviso.Add(res.Borrados.Count + " handle(s) no existen o fueron borrados (" + string.Join(", ", res.Borrados.Take(5)) + ")");
            if (partesAviso.Count > 0)
                res.Advertencia = "Elemento(s) no visible(s) en «" + res.Dibujo + "»: " + string.Join(" · ", partesAviso) + ".";

            res.Ok = true;
            res.Espacio = espacio;
            res.Objetos = enEspacio.Count;
            res.OtrosEspacios = ids.Count - enEspacio.Count;
            res.Hwnd = Ventana();
            return res;
        }

        public static object Seleccion()
        {
            var doc = AcCore.DocumentManager.MdiActiveDocument;
            if (doc == null) return new { handles = new string[0] };
            var r = doc.Editor.SelectImplied();
            var hs = r.Status == PromptStatus.OK && r.Value != null ? r.Value.GetObjectIds().Select(i => i.Handle.ToString()).ToArray() : new string[0];
            return new { handles = hs };
        }

        /// <summary>Pide al usuario designar objetos en AutoCAD (o usa la selección actual).</summary>
        public static object Designar(string mensaje)
        {
            var doc = Doc; var ed = doc.Editor;
            try { Autodesk.AutoCAD.Internal.Utils.SetFocusToDwgView(); } catch { }
            var imp = ed.SelectImplied();
            if (imp.Status == PromptStatus.OK && imp.Value != null && imp.Value.Count > 0)
                return new { handles = imp.Value.GetObjectIds().Select(i => i.Handle.ToString()).ToArray(), deSeleccionPrevia = true };
            var r = ed.GetSelection(new PromptSelectionOptions { MessageForAdding = "\n" + (string.IsNullOrEmpty(mensaje) ? "Designa los objetos fuente de la celda" : mensaje) + ": " });
            if (r.Status != PromptStatus.OK) return new { handles = new string[0], cancelado = true };
            return new { handles = r.Value.GetObjectIds().Select(i => i.Handle.ToString()).ToArray() };
        }

        /// <summary>Zona: designar una polilínea cerrada o marcar los vértices. Devuelve el contorno en unidades del dibujo.</summary>
        public static object Zona()
        {
            var doc = Doc; var ed = doc.Editor; var db = doc.Database;
            try { Autodesk.AutoCAD.Internal.Utils.SetFocusToDwgView(); } catch { }
            var po = new PromptEntityOptions("\nDesigna una polilínea cerrada como zona [Puntos]: ") { AllowNone = true };
            po.Keywords.Add("Puntos");
            po.SetRejectMessage("\nDebe ser una polilínea.");
            po.AddAllowedClass(typeof(Polyline), true);
            var r = ed.GetEntity(po);
            var pts = new List<double[]>();
            if (r.Status == PromptStatus.OK)
            {
                using (var tr = db.TransactionManager.StartOpenCloseTransaction())
                {
                    var pl = (Polyline)tr.GetObject(r.ObjectId, OpenMode.ForRead);
                    for (int i = 0; i < pl.NumberOfVertices; i++) { var p = pl.GetPoint2dAt(i); pts.Add(new[] { p.X, p.Y }); }
                    tr.Commit();
                }
                return new { puntos = pts, handle = r.ObjectId.Handle.ToString() };
            }
            if (r.Status != PromptStatus.Keyword) return new { puntos = pts, cancelado = true };
            var pr = ed.GetPoint("\nPrimer punto de la zona: ");
            while (pr.Status == PromptStatus.OK)
            {
                pts.Add(new[] { pr.Value.X, pr.Value.Y });
                var opt = new PromptPointOptions("\nSiguiente punto (Intro para cerrar): ") { UseBasePoint = true, BasePoint = pr.Value, AllowNone = true };
                pr = ed.GetPoint(opt);
            }
            return new { puntos = pts, cancelado = pts.Count < 3 };
        }

        internal static void Encuadrar(Editor ed, Extents3d ext)
        {
            using (var view = ed.GetCurrentView())
            {
                var m = Matrix3d.PlaneToWorld(view.ViewDirection);
                m = Matrix3d.Displacement(view.Target - Point3d.Origin) * m;
                m = Matrix3d.Rotation(-view.ViewTwist, view.ViewDirection, view.Target) * m;
                ext.TransformBy(m.Inverse());
                double w = Math.Max(ext.MaxPoint.X - ext.MinPoint.X, 1e-6), h = Math.Max(ext.MaxPoint.Y - ext.MinPoint.Y, 1e-6);
                double asp = view.Width / Math.Max(view.Height, 1e-9);
                if (w / h > asp) h = w / asp; else w = h * asp;
                view.CenterPoint = new Point2d((ext.MinPoint.X + ext.MaxPoint.X) / 2, (ext.MinPoint.Y + ext.MaxPoint.Y) / 2);
                view.Width = w * 1.6;
                view.Height = h * 1.6;
                ed.SetCurrentView(view);
            }
        }

        /// <summary>Centro (en coordenadas universales) y ancho de la vista actual.</summary>
        internal static (Point3d centro, double ancho) Vista(Editor ed)
        {
            using (var view = ed.GetCurrentView())
            {
                var m = Matrix3d.PlaneToWorld(view.ViewDirection);
                m = Matrix3d.Displacement(view.Target - Point3d.Origin) * m;
                m = Matrix3d.Rotation(-view.ViewTwist, view.ViewDirection, view.Target) * m;
                return (new Point3d(view.CenterPoint.X, view.CenterPoint.Y, 0).TransformBy(m), view.Width);
            }
        }

        public static object Info()
        {
            var doc = AcCore.DocumentManager.MdiActiveDocument;
            string producto = "";
            try { producto = Convert.ToString(AcCore.GetSystemVariable("PRODUCT")); } catch { }
            long hwnd = Ventana();
            Bloqueo.Recordar(hwnd);
            // ocupado: CMDACTIVE (0 = libre); comando: CMDNAMES; modal: hay un cuadro de diálogo abierto
            var (ocupado, nombres) = Bloqueo.Comando();
            bool modal = Bloqueo.Modal(out _, out _) || Bloqueo.HayDialogo(ocupado);
            string comando = Bloqueo.Nombre(nombres);
            if (doc == null) return new { producto, version = AcCore.Version.ToString(), conector = Plugin.Version, compilacion = Plugin.Compilacion, dibujo = (string)null, hwnd, ocupado, comando, modal };
            var db = doc.Database;
            double factor = db.Insunits switch { UnitsValue.Centimeters => 0.01, UnitsValue.Millimeters => 0.001, _ => 1.0 };
            return new
            {
                producto, version = AcCore.Version.ToString(), conector = Plugin.Version, compilacion = Plugin.Compilacion,
                dibujo = doc.Name, insunits = db.Insunits.ToString(), factorSugerido = factor,
                layout = LayoutManager.Current.CurrentLayout, civil = AppDomain.CurrentDomain.GetAssemblies().Any(a => a.GetName().Name == "AeccDbMgd"),
                hwnd, ocupado, comando, modal,
            };
        }

        /// <summary>Ventana principal de AutoCAD, para que quien pide "ir" la traiga al frente (Windows solo deja hacerlo al proceso en primer plano).</summary>
        public static long Ventana()
        {
            try { return Autodesk.AutoCAD.ApplicationServices.Application.MainWindow.Handle.ToInt64(); }
            catch { try { return System.Diagnostics.Process.GetCurrentProcess().MainWindowHandle.ToInt64(); } catch { return 0; } }
        }

        public static object Capas(string dibujo = null)
        {
            var doc = string.IsNullOrWhiteSpace(dibujo) ? Doc : (ResolverDoc(dibujo) ?? throw new InvalidOperationException("El dibujo «" + Path.GetFileName(dibujo) + "» no está abierto en AutoCAD."));
            var db = doc.Database;
            var capas = new List<object>();
            var bloques = new SortedSet<string>(StringComparer.OrdinalIgnoreCase);
            var layouts = new List<string>();
            using (var tr = db.TransactionManager.StartOpenCloseTransaction())
            {
                foreach (ObjectId id in (LayerTable)tr.GetObject(db.LayerTableId, OpenMode.ForRead))
                {
                    var l = (LayerTableRecord)tr.GetObject(id, OpenMode.ForRead);
                    capas.Add(new { nombre = l.Name, encendida = !l.IsOff, inutilizada = l.IsFrozen, color = l.Color.ColorIndex });
                }
                foreach (ObjectId id in (BlockTable)tr.GetObject(db.BlockTableId, OpenMode.ForRead))
                {
                    var b = (BlockTableRecord)tr.GetObject(id, OpenMode.ForRead);
                    if (b.IsLayout) { if (!b.LayoutId.IsNull) layouts.Add(((Layout)tr.GetObject(b.LayoutId, OpenMode.ForRead)).LayoutName); }
                    else if (!b.IsAnonymous && !b.IsFromExternalReference && !b.IsDependent) bloques.Add(b.Name);
                }
                tr.Commit();
            }
            return new { capas, bloques, layouts };
        }
    }

    /// <summary>Resaltar sin modificar: un DrawableOverrule cambia el color con que se dibujan los objetos indicados.
    /// Soporta dos capas independientes: selección temporal (Poner) y colores de revisión por estado (PonerRevision).</summary>
    public sealed class Resaltado : DrawableOverrule
    {
        static Resaltado inst;
        static volatile Dictionary<ObjectId, short> mapaSel = new Dictionary<ObjectId, short>();
        static volatile Dictionary<ObjectId, short> mapaRev = new Dictionary<ObjectId, short>();

        static Dictionary<ObjectId, short> Convertir(Database db, Dictionary<string, short> porHandle)
        {
            var m = new Dictionary<ObjectId, short>();
            if (db != null && porHandle != null)
                foreach (var kv in porHandle) { var id = Acciones.Id(db, kv.Key); if (!id.IsNull) m[id] = kv.Value; }
            return m;
        }

        static void Sincronizar()
        {
            bool on = mapaSel.Count > 0 || mapaRev.Count > 0;
            if (on && inst == null)
            {
                inst = new Resaltado(); inst.SetCustomFilter();
                AddOverrule(RXObject.GetClass(typeof(Entity)), inst, false);
                Overruling = true;
            }
            else if (!on && inst != null)
            {
                RemoveOverrule(RXObject.GetClass(typeof(Entity)), inst);
                inst = null;
            }
        }

        public static void Poner(Database db, Dictionary<string, short> porHandle)
        {
            mapaSel = Convertir(db, porHandle);
            Sincronizar();
        }

        public static void PonerRevision(Database db, Dictionary<string, short> porHandle)
        {
            mapaRev = Convertir(db, porHandle);
            Sincronizar();
        }

        public override bool IsApplicable(RXObject o)
        {
            try { return o is Entity e && (mapaSel.ContainsKey(e.ObjectId) || mapaRev.ContainsKey(e.ObjectId)); }
            catch { return false; }
        }

        public override int SetAttributes(Drawable d, DrawableTraits t)
        {
            int r = base.SetAttributes(d, t);
            try
            {
                if (d is Entity e)
                {
                    if (mapaSel.TryGetValue(e.ObjectId, out var cs)) t.Color = cs;
                    else if (mapaRev.TryGetValue(e.ObjectId, out var cr)) t.Color = cr;
                }
            }
            catch { }
            return r;
        }
    }
}
