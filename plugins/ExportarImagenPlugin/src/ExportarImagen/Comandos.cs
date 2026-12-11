using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Geometry;
using Autodesk.AutoCAD.Runtime;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Application;
using AcCore = Autodesk.AutoCAD.ApplicationServices.Core.Application;

[assembly: ExtensionApplication(typeof(ExportarImagen.Plugin))]
[assembly: CommandClass(typeof(ExportarImagen.Comandos))]

namespace ExportarImagen
{
    public sealed class Plugin : IExtensionApplication
    {
        public const string Version = "1.0.0";
        public void Initialize()
        {
            try
            {
                AcCore.DocumentManager.MdiActiveDocument?.Editor.WriteMessage(
                    "\nExportarImagen " + Version + " (plugin) cargado. EXPIMG = marco / captura, EXPIMGMARCO, EXPIMGCFG, EXPIMGEXCEL, EXPIMGDIAG\n");
            }
            catch { }
        }
        public void Terminate() { }
    }

    public sealed class Comandos
    {
        const string CAPA = "EXPIMG-MARCO";
        static string ultimo;            // ultima imagen (para EXPIMGEXCEL)
        static double ultW, ultH;
        static readonly CultureInfo IC = CultureInfo.InvariantCulture;

        static Document Doc => AcCore.DocumentManager.MdiActiveDocument;
        static Editor Ed => Doc.Editor;
        static void Decir(string s) => Ed.WriteMessage(s);

        // ======================= comandos =======================
        [CommandMethod("EXPIMG", CommandFlags.Modal | CommandFlags.Redraw)]
        public void ExpImg()
        {
            var cfg = Config.Leer();
            var marco = BuscarMarco();
            if (marco.IsNull) { PedirMarco(cfg); return; }
            Ed.SetImpliedSelection(new ObjectId[0]);
            try { Capturar(marco, cfg); }
            catch (System.Exception ex) { Decir("\nError: " + ex.Message); }
        }

        [CommandMethod("EXPIMGMARCO", CommandFlags.Modal | CommandFlags.Redraw)]
        public void ExpImgMarco() => PedirMarco(Config.Leer());

        [CommandMethod("EXPIMGCFG", CommandFlags.Modal)]
        public void ExpImgCfg()
        {
            var cfg = Config.Leer();
            if (Dialogo.Mostrar(cfg)) cfg.Guardar();
            Decir("\nAjustes: " + cfg.Resumen());
        }

        [CommandMethod("-EXPIMGCFG", CommandFlags.Modal)]
        public void ExpImgCfgLinea()
        {
            var cfg = Config.Leer();
            while (true)
            {
                Decir("\nAjustes: " + cfg.Resumen());
                var o = new PromptKeywordOptions("\nOpcion [Formato/Modo/Fondo/Grosor/Excel] <salir>: ", "Formato Modo Fondo Grosor Excel");
                o.AllowNone = true;
                var r = Ed.GetKeywords(o);
                if (r.Status != PromptStatus.OK || string.IsNullOrEmpty(r.StringResult)) break;
                Opcion(cfg, r.StringResult);
            }
            cfg.Guardar();
        }

        [CommandMethod("EXPIMGEXCEL", CommandFlags.Modal)]
        public void ExpImgExcel()
        {
            var cfg = Config.Leer();
            if (cfg.Excel == "No") cfg.Excel = "Insertar";
            if (ultimo == null || !File.Exists(ultimo)) { Decir("\nTodavia no hay ninguna imagen en esta sesion."); return; }
            Lanzar(cfg, null, ultimo, ultW, ultH, "ninguno", false);
        }

        [CommandMethod("EXPIMGDIAG", CommandFlags.Modal)]
        public void ExpImgDiag()
        {
            var cfg = Config.Leer();
            var sel = Ed.GetSelection();
            if (sel.Status != PromptStatus.OK) return;
            var doc = Doc; var db = doc.Database;
            string ruta = Path.Combine(Path.GetTempPath(), "ExportarImagen_diag.txt");
            var sb = new StringBuilder();
            using (var tr = db.TransactionManager.StartOpenCloseTransaction())
            {
                var view = Ed.GetCurrentView();
                var w2e = MatrizVista(view).Inverse();
                double k = PantallaAlto() / view.Height;
                foreach (ObjectId id in sel.Value.GetObjectIds())
                {
                    var e = (Entity)tr.GetObject(id, OpenMode.ForRead);
                    var x = new Exportador(tr, db, cfg, w2e, view.ViewDirection) { K = k, X0 = view.CenterPoint.X - view.Width / 2, Y1 = view.CenterPoint.Y + view.Height / 2 };
                    var t = Stopwatch.StartNew();
                    x.Procesar(e);
                    sb.AppendLine("=== " + e.GetRXClass().DxfName + "  handle " + e.Handle + "  capa " + e.Layer + "  (" + t.ElapsedMilliseconds + " ms, " + x.Salida.Count + " elementos)");
                    foreach (var s in x.Salida) sb.AppendLine(s.Length > 600 ? s.Substring(0, 600) + " ..." : s);
                    foreach (var o in x.Omitidos) sb.AppendLine("--- omitido: " + o.Key + " x" + o.Value);
                    foreach (var er in x.Errores) sb.AppendLine("--- ERROR: " + er);
                }
                tr.Commit();
            }
            File.WriteAllText(ruta, sb.ToString(), Encoding.UTF8);
            Decir("\nInforme escrito en: " + ruta);
            try { Process.Start(new ProcessStartInfo("notepad.exe", "\"" + ruta + "\"") { UseShellExecute = true }); } catch { }
        }

        /// Prueba sin preguntas: exporta la vista actual completa a %TEMP%\ExportarImagen_prueba.svg
        /// e informa tiempos (no crea marco ni envia a Excel).
        [CommandMethod("EXPIMGPRUEBA", CommandFlags.Modal)]
        public void ExpImgPrueba()
        {
            var cfg = Config.Leer();
            var db = Doc.Database;
            var reloj = Stopwatch.StartNew();
            var view = Ed.GetCurrentView();
            var e2w = MatrizVista(view); var w2e = e2w.Inverse();
            double K = PantallaAlto() / view.Height;
            double x0 = view.CenterPoint.X - view.Width / 2, x1 = view.CenterPoint.X + view.Width / 2;
            double y0 = view.CenterPoint.Y - view.Height / 2, y1 = view.CenterPoint.Y + view.Height / 2;
            var ucsInv = Ed.CurrentUserCoordinateSystem.Inverse();
            Func<double, double, Point3d> U = (a, b) => new Point3d(a, b, 0).TransformBy(e2w).TransformBy(ucsInv);
            var sel = Ed.SelectCrossingWindow(U(x0, y0), U(x1, y1));
            if (sel.Status != PromptStatus.OK) { Decir("\nEXPIMGPRUEBA: no hay objetos en la vista."); return; }
            string ruta = Path.Combine(Path.GetTempPath(), "ExportarImagen_prueba.svg");
            Exportador x; double w = (x1 - x0) * K, h = (y1 - y0) * K; int n;
            using (var tr = db.TransactionManager.StartOpenCloseTransaction())
            {
                var ids = Ordenar(tr, db, sel.Value.GetObjectIds().ToList());
                n = ids.Count;
                x = new Exportador(tr, db, cfg, w2e, view.ViewDirection) { K = K, X0 = x0, Y1 = y1 };
                foreach (var id in ids) { var e = tr.GetObject(id, OpenMode.ForRead) as Entity; if (e != null) x.Procesar(e); }
                string clip = "M0,0L" + Exportador.N(w) + ",0L" + Exportador.N(w) + "," + Exportador.N(h) + "L0," + Exportador.N(h) + "Z";
                File.WriteAllText(ruta, x.Svg(w, h, clip), new UTF8Encoding(false));
                tr.Commit();
            }
            Decir("\nEXPIMGPRUEBA: " + n + " objetos, " + x.Salida.Count + " elementos, " +
                  reloj.Elapsed.TotalSeconds.ToString("0.00", IC) + " s -> " + ruta);
            if (x.Omitidos.Count > 0) Decir("\n  Omitidos:" + string.Concat(x.Omitidos.Select(o => " " + o.Key + "=" + o.Value)));
            foreach (var er in x.Errores.Take(10)) Decir("\n  ERROR " + er);
        }

        // ======================= marco =======================
        static string Espacio()
        {
            int tile = Convert.ToInt32(AcCore.GetSystemVariable("TILEMODE"));
            int cv = Convert.ToInt32(AcCore.GetSystemVariable("CVPORT"));
            return (tile == 0 && cv == 1) ? (string)AcCore.GetSystemVariable("CTAB") : "Model";
        }

        static ObjectId[] Marcos()
        {
            var f = new SelectionFilter(new[] {
                new TypedValue((int)DxfCode.Start, "LWPOLYLINE"),
                new TypedValue((int)DxfCode.LayerName, CAPA),
                new TypedValue(410, Espacio()) });
            var r = Ed.SelectAll(f);
            return r.Status == PromptStatus.OK ? r.Value.GetObjectIds() : new ObjectId[0];
        }

        static ObjectId BuscarMarco()
        {
            var ids = Marcos();
            return ids.Length > 0 ? ids[ids.Length - 1] : ObjectId.Null;
        }

        static void BorrarMarcos()
        {
            var ids = Marcos();
            if (ids.Length == 0) return;
            using (Doc.LockDocument())
            using (var tr = Doc.Database.TransactionManager.StartTransaction())
            {
                foreach (var id in ids)
                {
                    var e = (Entity)tr.GetObject(id, OpenMode.ForWrite, false, true);
                    e.Erase();
                }
                tr.Commit();
            }
        }

        static void Opcion(Config cfg, string op)
        {
            switch (op)
            {
                case "Configurar":
                    if (Dialogo.Mostrar(cfg)) cfg.Guardar();
                    break;
                case "Formato":
                    cfg.Formato = Palabra("\nFormato [SVG/EMF/PNG/JPG] <" + cfg.Formato + ">: ", "SVG EMF PNG JPG", cfg.Formato);
                    if (cfg.Formato == "JPG") cfg.Fondo = "Blanco";
                    if (cfg.Formato == "EMF")
                    {
                        cfg.EmfTipo = Palabra("\nTipo de EMF [Plus/Clasico] <" + cfg.EmfTipo + ">: ", "Plus Clasico", cfg.EmfTipo);
                        cfg.EmfTexto = Palabra("\nTextos del EMF [Texto/Curvas] <" + cfg.EmfTexto + ">: ", "Texto Curvas", cfg.EmfTexto);
                    }
                    if (cfg.Formato == "PNG" || cfg.Formato == "JPG")
                    {
                        var o = new PromptIntegerOptions("\nResolucion en ppp (150 pantalla, 300 impresion, 600 alta) <" + cfg.Dpi + ">: ")
                        { AllowNone = true, AllowNegative = false, AllowZero = false, LowerLimit = 96, UpperLimit = 1200, UseDefaultValue = true, DefaultValue = cfg.Dpi };
                        var r = Ed.GetInteger(o);
                        if (r.Status == PromptStatus.OK) cfg.Dpi = r.Value;
                    }
                    break;
                case "Modo":
                    cfg.Modo = Palabra("\nModo de color [Original/Contraste/Negro] <" + cfg.Modo + ">: ", "Original Contraste Negro", cfg.Modo); break;
                case "Fondo":
                    cfg.Fondo = Palabra("\nFondo [Transparente/Blanco] <" + cfg.Fondo + ">: ", "Transparente Blanco", cfg.Fondo); break;
                case "Grosor":
                    cfg.Grosor = Palabra("\nGrosor de linea [Reales/Uniforme] <" + cfg.Grosor + ">: ", "Reales Uniforme", cfg.Grosor); break;
                case "Excel":
                    cfg.Excel = Palabra("\nEnvio a Excel [Insertar/Macro/No] <" + cfg.Excel + ">: ", "Insertar Macro No", cfg.Excel);
                    if (cfg.Excel == "Macro")
                    {
                        var r = Ed.GetString(new PromptStringOptions("\nNombre de la macro de Excel <" + cfg.Macro + ">: ") { AllowSpaces = true });
                        if (r.Status == PromptStatus.OK && r.StringResult.Trim() != "") cfg.Macro = r.StringResult.Trim();
                    }
                    break;
            }
        }

        static string Palabra(string msg, string kws, string def)
        {
            var o = new PromptKeywordOptions(msg, kws) { AllowNone = true };
            var r = Ed.GetKeywords(o);
            return r.Status == PromptStatus.OK && !string.IsNullOrEmpty(r.StringResult) ? r.StringResult : def;
        }

        static void PedirMarco(Config cfg)
        {
            Point3d p1;
            while (true)
            {
                Decir("\nAjustes: " + cfg.Resumen());
                var o = new PromptPointOptions("\nPrimera esquina del marco o ");
                foreach (var k in new[] { "Configurar", "Formato", "Modo", "Fondo", "Grosor", "Excel" }) o.Keywords.Add(k);
                o.AppendKeywordsToMessage = true;
                var r = Ed.GetPoint(o);
                if (r.Status == PromptStatus.Keyword) { Opcion(cfg, r.StringResult); cfg.Guardar(); continue; }
                if (r.Status != PromptStatus.OK) return;
                p1 = r.Value; break;
            }
            var r2 = Ed.GetCorner(new PromptCornerOptions("\nEsquina opuesta (izq->der = ventana, der->izq = cruce): ", p1));
            if (r2.Status != PromptStatus.OK) return;
            Point3d p2 = r2.Value;

            var doc = Doc; var db = doc.Database;
            var view = Ed.GetCurrentView();
            var e2w = MatrizVista(view); var w2e = e2w.Inverse();
            var ucs = Ed.CurrentUserCoordinateSystem;
            Point3d d1 = p1.TransformBy(ucs).TransformBy(w2e), d2 = p2.TransformBy(ucs).TransformBy(w2e);
            bool cruce = d2.X < d1.X;
            double z = d1.Z;
            var esq = new[] { new Point3d(d1.X, d1.Y, z), new Point3d(d2.X, d1.Y, z), new Point3d(d2.X, d2.Y, z), new Point3d(d1.X, d2.Y, z) }
                      .Select(q => q.TransformBy(e2w)).ToArray();

            BorrarMarcos();
            ObjectId nuevo;
            using (doc.LockDocument())
            using (var tr = db.TransactionManager.StartTransaction())
            {
                var lt = (LayerTable)tr.GetObject(db.LayerTableId, OpenMode.ForRead);
                if (!lt.Has(CAPA))
                {
                    lt.UpgradeOpen();
                    var l = new LayerTableRecord { Name = CAPA, IsPlottable = false,
                        Color = Autodesk.AutoCAD.Colors.Color.FromColorIndex(Autodesk.AutoCAD.Colors.ColorMethod.ByAci, 6) };
                    lt.Add(l); tr.AddNewlyCreatedDBObject(l, true);
                }
                var n = view.ViewDirection.GetNormal();
                var w2p = Matrix3d.WorldToPlane(n);
                var pl = new Polyline();
                pl.Normal = n;
                var o0 = esq[0].TransformBy(w2p);
                for (int i = 0; i < 4; i++) { var q = esq[i].TransformBy(w2p); pl.AddVertexAt(i, new Point2d(q.X, q.Y), 0, 0, 0); }
                pl.Elevation = o0.Z;
                pl.Closed = true;
                pl.Layer = CAPA;
                pl.ColorIndex = cruce ? 3 : 5;
                var esp = (BlockTableRecord)tr.GetObject(db.CurrentSpaceId, OpenMode.ForWrite);
                nuevo = esp.AppendEntity(pl);
                tr.AddNewlyCreatedDBObject(pl, true);
                tr.Commit();
            }
            Decir("\nMarco creado (" + (cruce ? "CRUCE, verde" : "VENTANA, azul") + ") y seleccionado." +
                  "\nEditelo con sus pinzamientos (verde = cruce, azul = ventana). Pulse ENTER para capturar.");
            if (Convert.ToInt32(AcCore.GetSystemVariable("PICKFIRST")) == 0) AcCore.SetSystemVariable("PICKFIRST", 1);
            Ed.SetImpliedSelection(new[] { nuevo });
        }

        // ======================= captura =======================
        /// Vista actual: DCS -> WCS
        static Matrix3d MatrizVista(ViewTableRecord v) =>
            Matrix3d.Rotation(-v.ViewTwist, v.ViewDirection, v.Target) *
            Matrix3d.Displacement(v.Target - Point3d.Origin) *
            Matrix3d.PlaneToWorld(v.ViewDirection);

        static double PantallaAlto()
        {
            var s = AcCore.GetSystemVariable("SCREENSIZE");
            if (s is Point2d p2) return p2.Y;
            if (s is Point3d p3) return p3.Y;
            return 1000;
        }

        static string RutaAuto(Config cfg)
        {
            string dir = (!string.IsNullOrWhiteSpace(cfg.Carpeta) && Directory.Exists(cfg.Carpeta))
                ? cfg.Carpeta : Convert.ToString(AcCore.GetSystemVariable("DWGPREFIX"));
            if (string.IsNullOrEmpty(dir) || !Directory.Exists(dir))
                dir = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
            string nom = Path.GetFileNameWithoutExtension(Convert.ToString(AcCore.GetSystemVariable("DWGNAME")));
            for (int i = 1; ; i++)
            {
                string r = Path.Combine(dir, nom + "_cap_" + i.ToString("00") + "." + cfg.Ext);
                if (!File.Exists(r)) return r;
            }
        }

        static void Capturar(ObjectId marcoId, Config cfg)
        {
            var doc = Doc; var db = doc.Database;
            var reloj = Stopwatch.StartNew();
            var view = Ed.GetCurrentView();
            var e2w = MatrizVista(view); var w2e = e2w.Inverse();
            double K = PantallaAlto() / view.Height;

            string svgTxt; double w, h; int nObj; bool cruce; Exportador x;
            using (var tr = db.TransactionManager.StartOpenCloseTransaction())
            {
                var pl = (Polyline)tr.GetObject(marcoId, OpenMode.ForRead);
                cruce = pl.ColorIndex == 3;
                int nv = pl.NumberOfVertices;
                if (nv < 3) { Decir("\nEl marco necesita al menos 3 vertices."); return; }
                var pts = new List<Point3d>();
                for (int i = 0; i < nv; i++) pts.Add(pl.GetPoint3dAt(i));
                var dl = pts.Select(q => q.TransformBy(w2e)).ToList();
                // incluir la curvatura de los arcos del marco en sus limites
                for (int i = 0; i < nv; i++)
                    if (Math.Abs(pl.GetBulgeAt(i)) > 1e-9) dl.Add(pl.GetPointAtParameter(i + 0.5).TransformBy(w2e));
                double x0 = dl.Min(q => q.X), x1 = dl.Max(q => q.X), y0 = dl.Min(q => q.Y), y1 = dl.Max(q => q.Y);
                w = (x1 - x0) * K; h = (y1 - y0) * K;
                if (w < 2 || h < 2) { Decir("\nEl marco es demasiado pequeno en pantalla (haga zoom)."); return; }

                // seleccion por poligono (la forma del marco), en SCP
                var ucsInv = Ed.CurrentUserCoordinateSystem.Inverse();
                var poli = new Point3dCollection();
                int muestras = 0;
                for (int i = 0; i < nv; i++)
                {
                    poli.Add(pl.GetPoint3dAt(i).TransformBy(ucsInv));
                    if (Math.Abs(pl.GetBulgeAt(i)) > 1e-9 && (pl.Closed || i < nv - 1))
                        for (int j = 1; j < 8; j++, muestras++) poli.Add(pl.GetPointAtParameter(i + j / 8.0).TransformBy(ucsInv));
                }
                var sel = cruce ? Ed.SelectCrossingPolygon(poli) : Ed.SelectWindowPolygon(poli);
                var ids = sel.Status == PromptStatus.OK ? sel.Value.GetObjectIds().Where(i => i != marcoId).ToList() : new List<ObjectId>();
                if (ids.Count == 0) { Decir("\nNo hay objetos en el marco (debe estar visible en pantalla)."); return; }
                nObj = ids.Count;
                Decir("\nProcesando " + nObj + " objetos...");

                // orden de visualizacion (DRAWORDER)
                ids = Ordenar(tr, db, ids);

                x = new Exportador(tr, db, cfg, w2e, view.ViewDirection) { K = K, X0 = x0, Y1 = y1 };
                foreach (var id in ids)
                {
                    Entity e;
                    try { e = tr.GetObject(id, OpenMode.ForRead) as Entity; } catch { continue; }
                    if (e != null) x.Procesar(e);
                }
                svgTxt = x.Svg(w, h, x.DMarco(pl));
                tr.Commit();
            }
            double tGeo = reloj.Elapsed.TotalSeconds;

            string sal = RutaAuto(cfg);
            bool tmp = cfg.Formato != "SVG";
            string svg = tmp ? Path.Combine(Path.GetTempPath(), "eim_" + Path.GetFileNameWithoutExtension(sal) + ".svg") : sal;
            try { File.WriteAllText(svg, svgTxt, new UTF8Encoding(false)); }
            catch (System.Exception ex) { Decir("\nNo se pudo escribir (abierto en otro programa?): " + svg + " (" + ex.Message + ")"); return; }

            Decir("\n  Marco: " + (cruce ? "CRUCE" : "VENTANA") + "   Tamano: " + Math.Round(w) + " x " + Math.Round(h) + " px" +
                  "   Elementos: " + x.Salida.Count + "   Modo: " + cfg.Modo + "   Fondo: " + cfg.Fondo +
                  "   Geometria: " + tGeo.ToString("0.00", IC) + " s");
            if (x.Omitidos.Count > 0) Decir("\n  Omitidos:" + string.Concat(x.Omitidos.Select(o => " " + o.Key + "=" + o.Value)));
            if (x.Errores.Count > 0)
            {
                Decir("\n  Objetos con error (no exportados): " + x.Errores.Count);
                foreach (var er in x.Errores.Take(10)) Decir("\n    " + er);
            }
            if (!tmp) Decir("\n  SVG creado: " + sal);

            ultW = w; ultH = h;
            bool ok;
            if (!tmp && cfg.Excel == "No") ok = true;
            else ok = Lanzar(cfg, svg, sal, w, h, tmp ? cfg.Ext : "svg", tmp);
            if (ok)
            {
                ultimo = sal;
                BorrarMarcos();
            }
            else Decir("\n  No se guardo ninguna imagen; el marco se conserva para reintentar.");
        }

        static List<ObjectId> Ordenar(Transaction tr, Database db, List<ObjectId> ids)
        {
            try
            {
                var esp = (BlockTableRecord)tr.GetObject(db.CurrentSpaceId, OpenMode.ForRead);
                var st = (DrawOrderTable)tr.GetObject(esp.DrawOrderTableId, OpenMode.ForRead);
                var orden = st.GetFullDrawOrder(0);
                var pos = new Dictionary<ObjectId, int>(orden.Count);
                for (int i = 0; i < orden.Count; i++) pos[orden[i]] = i;
                return ids.OrderBy(i => { int p; return pos.TryGetValue(i, out p) ? p : int.MaxValue; })
                          .ThenBy(i => i.Handle.Value).ToList();
            }
            catch { return ids.OrderBy(i => i.Handle.Value).ToList(); }
        }

        // ======================= conversion y envio =======================
        static string ps1;
        static string Conversor()
        {
            if (ps1 != null && File.Exists(ps1)) return ps1;
            string dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ExportarImagen");
            Directory.CreateDirectory(dir);
            string ruta = Path.Combine(dir, "ConvertirImagen_plugin.ps1");
            using (var s = Assembly.GetExecutingAssembly().GetManifestResourceStream("ConvertirImagen.ps1"))
            using (var m = new MemoryStream())
            {
                s.CopyTo(m);
                var bytes = m.ToArray();
                if (!File.Exists(ruta) || !File.ReadAllBytes(ruta).SequenceEqual(bytes)) File.WriteAllBytes(ruta, bytes);
            }
            return ps1 = ruta;
        }

        static string Q(string s) => "\"" + (s ?? "").Replace("\"", "") + "\"";

        /// Lanza ConvertirImagen.ps1: convierte (si hace falta) y envia a Excel.
        static bool Lanzar(Config cfg, string svg, string sal, double w, double h, string fmt, bool tmp)
        {
            bool fondo = cfg.Segundo == "Si" && fmt != "ninguno";
            string est = Path.Combine(Path.GetTempPath(), "ExportarImagen_estado.txt");
            try { if (File.Exists(est)) File.Delete(est); } catch { }
            string args = "-NoProfile -ExecutionPolicy Bypass -WindowStyle Hidden -File " + Q(Conversor()) +
                " -svg " + Q(svg ?? sal) + " -out " + Q(sal) +
                " -w " + ((int)Math.Ceiling(w)).ToString(IC) + " -h " + ((int)Math.Ceiling(h)).ToString(IC) +
                " -dpi " + cfg.Dpi.ToString(IC) + " -fmt " + fmt + " -q " + cfg.Calidad.ToString(IC) +
                " -emfTipo " + (cfg.EmfTipo == "Plus" ? "plus" : "clasico") +
                " -emfTexto " + (cfg.EmfTexto == "Curvas" ? "curvas" : "texto") +
                " -motor " + (cfg.Motor == "Navegador" ? "navegador" : "gdi") +
                " -excel " + cfg.Excel + " -macro " + Q(cfg.Macro) +
                " -dwg " + Q(Convert.ToString(AcCore.GetSystemVariable("DWGNAME"))) +
                " -tmp " + (tmp ? "1" : "0") + " -aviso " + (fondo ? "1" : "0");
            string txt = fmt == "emf" ? "EMF" : fmt == "jpg" ? "JPEG" : fmt == "png" ? "PNG" : "Imagen";
            Process pr;
            try
            {
                pr = Process.Start(new ProcessStartInfo("powershell.exe", args)
                { UseShellExecute = false, CreateNoWindow = true, WindowStyle = ProcessWindowStyle.Hidden });
            }
            catch (System.Exception ex) { Decir("\n  No se pudo iniciar PowerShell: " + ex.Message); return false; }
            if (fondo)
            {
                Decir("\n  " + (fmt == "svg" ? "Envio a Excel" : txt + (cfg.Excel != "No" ? " y envio a Excel" : "")) +
                      " en segundo plano -> " + sal + "\n  (si algo falla, Windows mostrara un aviso)");
                return true;
            }
            pr.WaitForExit(120000);
            bool ok = false;
            try
            {
                foreach (var l in File.ReadAllLines(est, Encoding.UTF8))
                {
                    if (l.StartsWith("OK ")) { ok = true; if (fmt != "svg" && fmt != "ninguno") Decir("\n  " + txt + " creado: " + l.Substring(3)); }
                    else Decir("\n  " + l);
                }
            }
            catch { }
            return ok || (File.Exists(sal) && fmt != "ninguno");
        }
    }
}
