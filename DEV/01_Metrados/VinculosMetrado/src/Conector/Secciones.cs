// Revisión por secciones: lee los recuadros CONFORME / REVISAR / ERROR / NO APLICA que dibujan MetradoPerfilado (XDATA MPF), el metrado de desbroce 201.B (XDATA MDB) y PrepMetradoAlc (XDATA PMA),
// cambia su estado (capa y rótulo juntos) y guarda la marca del usuario en el DWG, aparte del recuadro:
//   diccionario VMT_REVISION, un Xrecord por sección:
//   (1 rutina)(2 sección)(3 estado del usuario)(4 estado calculado)(300 comentario)(301 respuesta)(70 1 = pendiente, 0 = atendida)(40 fecha)(41 fecha de atención)
// Otras rutinas pueden usar el mismo panel: declaran su revisión en el diccionario VMT_REVISIONES, un Xrecord por rutina:
//   (1 rutina)(2 nombre)(3 partida o "")(4 sufijo de sus capas de estado)(70 1 = sus objetos TRAZO miden longitud)
// Una que no se declare se reconoce por sus recuadros (polilínea en 95-EMET-… con XDATA: sección, ESTADO) y sale como «Sin nombre».
// MPFCAMBIA y PMACAMBIA leen ese diccionario para no pisar lo que decidió el usuario.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.Colors;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Geometry;
using Autodesk.AutoCAD.Runtime;
using AcCore = Autodesk.AutoCAD.ApplicationServices.Core.Application;

[assembly: CommandClass(typeof(VinculosMetrado.ComandosSecciones))]

namespace VinculosMetrado
{
    public static class Secciones
    {
        public const string Dicc = "VMT_REVISION";
        public const string DiccRevisiones = "VMT_REVISIONES";
        internal const string SinRecuadros = "\nEste dibujo no tiene recuadros de estado de ninguna revisión.\n";

        sealed class Objeto { public ObjectId Id; public string App, Seccion, Tipo, Texto = ""; public Extents3d? Ext; public double Largo; public string Capa; }

        // ------------------------------------------------------------------ lectura

        /// <summary>Revisiones que declara el dibujo.</summary>
        static List<Rutina> Declaradas(Database db, Transaction tr)
        {
            var res = new List<Rutina>();
            var nod = (DBDictionary)tr.GetObject(db.NamedObjectsDictionaryId, OpenMode.ForRead);
            if (!nod.Contains(DiccRevisiones) || !(tr.GetObject(nod.GetAt(DiccRevisiones), OpenMode.ForRead) is DBDictionary d)) return res;
            foreach (DBDictionaryEntry en in d)
            {
                if (!(tr.GetObject(en.Value, OpenMode.ForRead) is Xrecord xr)) continue;
                using (var rb = xr.Data)
                {
                    if (rb == null) continue;
                    var r = new Rutina { App = en.Key };
                    foreach (var v in rb.AsArray())
                        switch (v.TypeCode)
                        {
                            case 1: if (v.Value is string a && a.Trim().Length > 0) r.App = a.Trim(); break;
                            case 2: r.Nombre = MarcaSeccion.Limpio(v.Value as string); break;
                            case 3: r.Partida = MarcaSeccion.Limpio(v.Value as string); break;
                            case 4: r.Sufijo = (v.Value as string ?? "").Trim(); break;
                            case 70: r.MideLongitud = Convert.ToInt32(v.Value) != 0; break;
                        }
                    res.Add(r);
                }
            }
            return res;
        }

        /// <summary>Pone al día las revisiones conocidas con las de este dibujo: las que declara y las que se reconocen por sus recuadros.</summary>
        static void Reconocer(Database db, Transaction tr, Dictionary<ObjectId, string> capas)
        {
            var l = Declaradas(db, tr);
            var vistas = new HashSet<string>(l.Select(r => r.App));
            var estado = new HashSet<ObjectId>(capas.Where(c => EstadoSeccion.DeCapa(c.Value).Length > 0).Select(c => c.Key));
            if (estado.Count > 0)
            {
                var clase = RXObject.GetClass(typeof(Polyline)).UnmanagedObject;
                foreach (ObjectId id in (BlockTableRecord)tr.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(db), OpenMode.ForRead))
                {
                    if (id.ObjectClass.UnmanagedObject != clase) continue;
                    var e = (Entity)tr.GetObject(id, OpenMode.ForRead);
                    if (!estado.Contains(e.LayerId)) continue;
                    using (var rb = e.XData)
                    {
                        if (rb == null) continue;
                        string app = ""; int n = 0;
                        foreach (var v in rb.AsArray())
                            if (v.TypeCode == (int)DxfCode.ExtendedDataRegAppName) { app = v.Value as string ?? ""; n = 0; }
                            else if (v.TypeCode == (int)DxfCode.ExtendedDataAsciiString && ++n == 2 && v.Value as string == "ESTADO" && !Rutina.EsFija(app) && vistas.Add(app))
                                l.Add(new Rutina { App = app, Sufijo = EstadoSeccion.SufijoDeCapa(capas[e.LayerId]) });
                    }
                }
            }
            Rutina.Registrar(l);
        }

        static List<Objeto> Objetos(Database db, Transaction tr)
        {
            var res = new List<Objeto>();
            var capas = new Dictionary<ObjectId, string>();
            foreach (ObjectId id in (LayerTable)tr.GetObject(db.LayerTableId, OpenMode.ForRead))
                capas[id] = ((LayerTableRecord)tr.GetObject(id, OpenMode.ForRead)).Name;
            Reconocer(db, tr, capas);
            var rat = (RegAppTable)tr.GetObject(db.RegAppTableId, OpenMode.ForRead);
            var apps = Rutina.Todas.Select(r => r.App).Where(rat.Has).ToList();
            if (apps.Count == 0) return res;
            var clases = new HashSet<IntPtr>(new[] { typeof(Polyline), typeof(MText), typeof(DBText) }.Select(t => RXObject.GetClass(t).UnmanagedObject));
            var ms = (BlockTableRecord)tr.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(db), OpenMode.ForRead);
            foreach (ObjectId id in ms)
            {
                if (!clases.Contains(id.ObjectClass.UnmanagedObject)) continue;
                var e = (Entity)tr.GetObject(id, OpenMode.ForRead);
                foreach (var app in apps)
                {
                    TypedValue[] xd;
                    using (var rb = e.GetXDataForApplication(app)) { if (rb == null) continue; xd = rb.AsArray(); }
                    var t = xd.Where(v => v.TypeCode == (int)DxfCode.ExtendedDataAsciiString).Select(v => v.Value as string ?? "").ToList();
                    if (t.Count < 2) break;
                    var o = new Objeto { Id = id, App = app, Seccion = t[0], Tipo = Tipo(app, t[1], e), Capa = capas.TryGetValue(e.LayerId, out var c) ? c : "" };
                    if (o.Tipo == null) break;
                    if (e is Polyline p) { if (o.Tipo == "ESTADO") try { o.Ext = p.GeometricExtents; } catch { } else o.Largo = p.Length; }
                    else o.Texto = e is MText m ? m.Contents : ((DBText)e).TextString;
                    res.Add(o);
                    break;
                }
            }
            return res;
        }

        /// <summary>Papel del objeto en la sección, igual para todas las rutinas; null = no interesa.</summary>
        static string Tipo(string app, string etiqueta, Entity e)
        {
            bool linea = e is Polyline;
            if (app != "PMA") return linea ? (etiqueta == "ESTADO" || etiqueta == "TRAZO" ? etiqueta : null) : etiqueta == "ROTULO" || etiqueta == "MOTIVO" ? etiqueta : null;
            if (etiqueta == "MET-ESTADO") return linea ? "ESTADO" : "ROTULO";
            return !linea && etiqueta == "MET-OBS" ? "MOTIVO" : null;
        }

        public static List<SeccionLeida> Leer(Database db)
        {
            using (var tr = db.TransactionManager.StartOpenCloseTransaction())
            {
                var mapa = new Dictionary<string, SeccionLeida>(StringComparer.OrdinalIgnoreCase);
                SeccionLeida De(string app, string id)
                {
                    var k = app + "|" + id;
                    if (!mapa.TryGetValue(k, out var s)) mapa[k] = s = new SeccionLeida { App = app, Id = id };
                    return s;
                }
                foreach (var o in Objetos(db, tr))
                {
                    var s = De(o.App, o.Seccion);
                    if (o.Tipo == "ESTADO")
                    {
                        s.Recuadros++;
                        s.Recuadro = o.Id.Handle.ToString(); s.Estado = EstadoSeccion.DeCapa(o.Capa);
                        if (o.Ext is Extents3d x) { s.X0 = x.MinPoint.X; s.Y0 = x.MinPoint.Y; s.X1 = x.MaxPoint.X; s.Y1 = x.MaxPoint.Y; }
                    }
                    else if (o.Tipo == "ROTULO") { if (EstadoSeccion.EsRotulo(o.Texto, o.Seccion)) s.Rotulo = EstadoSeccion.EnRotulo(o.Texto); }
                    else if (o.Tipo == "MOTIVO") s.Motivo = (s.Motivo.Length > 0 ? s.Motivo + " " : "") + MarcaSeccion.Limpio(o.Texto.Replace("\\P", " "));
                    else if (o.Tipo == "TRAZO") s.Longitud = (s.Longitud ?? 0) + o.Largo;
                }
                foreach (var m in Marcas(db, tr)) De(m.App, m.Id).Marca = m;
                tr.Commit();
                // los objetos de apoyo de PMA (guías sin metrado) no son una sección con estado
                var l = mapa.Values.Where(s => s.Recuadro.Length > 0 || s.Marca != null).ToList();
                foreach (var s in l) if (Rutina.De(s.App).MideLongitud && s.Longitud == null) s.Longitud = 0;
                l.Sort((a, b) => Revisiones.Comparar(a.Id, b.Id));
                return l;
            }
        }

        // ------------------------------------------------------------------ marcas en el DWG

        static DBDictionary Raiz(Database db, Transaction tr, bool crear)
        {
            var nod = (DBDictionary)tr.GetObject(db.NamedObjectsDictionaryId, OpenMode.ForRead);
            if (nod.Contains(Dicc)) return (DBDictionary)tr.GetObject(nod.GetAt(Dicc), crear ? OpenMode.ForWrite : OpenMode.ForRead);
            if (!crear) return null;
            nod.UpgradeOpen();
            var d = new DBDictionary();
            nod.SetAt(Dicc, d);
            tr.AddNewlyCreatedDBObject(d, true);
            return d;
        }

        static List<MarcaSeccion> Marcas(Database db, Transaction tr)
        {
            var res = new List<MarcaSeccion>();
            var raiz = Raiz(db, tr, false);
            if (raiz == null) return res;
            foreach (DBDictionaryEntry en in raiz)
            {
                if (!(tr.GetObject(en.Value, OpenMode.ForRead) is Xrecord xr)) continue;
                using (var rb = xr.Data)
                {
                    if (rb == null) continue;
                    var m = new MarcaSeccion();
                    foreach (var v in rb.AsArray())
                        switch (v.TypeCode)
                        {
                            case 1: m.App = (string)v.Value; break;
                            case 2: m.Id = (string)v.Value; break;
                            case 3: m.Estado = EstadoSeccion.Normalizar((string)v.Value); break;
                            case 4: m.Calculado = EstadoSeccion.Normalizar((string)v.Value); break;
                            case 300: m.Comentario = (string)v.Value; break;
                            case 301: m.Respuesta = (string)v.Value; break;
                            case 70: m.Pendiente = Convert.ToInt32(v.Value) != 0; break;
                            case 40: m.Fecha = Convert.ToDouble(v.Value); break;
                            case 41: m.Atendida = Convert.ToDouble(v.Value); break;
                        }
                    if (m.App.Length > 0 && m.Id.Length > 0) res.Add(m);
                }
            }
            return res;
        }

        static void Guardar(DBDictionary raiz, Transaction tr, MarcaSeccion m)
        {
            var k = MarcaSeccion.Clave(m.App, m.Id);
            using (var rb = new ResultBuffer(new TypedValue(1, m.App), new TypedValue(2, m.Id), new TypedValue(3, m.Estado), new TypedValue(4, m.Calculado),
                       new TypedValue(300, m.Comentario), new TypedValue(301, m.Respuesta), new TypedValue(70, (short)(m.Pendiente ? 1 : 0)),
                       new TypedValue(40, m.Fecha), new TypedValue(41, m.Atendida)))
            {
                if (raiz.Contains(k)) { ((Xrecord)tr.GetObject(raiz.GetAt(k), OpenMode.ForWrite)).Data = rb; return; }
                var xr = new Xrecord { Data = rb };
                raiz.SetAt(k, xr);
                tr.AddNewlyCreatedDBObject(xr, true);
            }
        }

        static ObjectId Capa(Database db, Transaction tr, string estado, string app)
        {
            var lt = (LayerTable)tr.GetObject(db.LayerTableId, OpenMode.ForRead);
            var n = EstadoSeccion.Capa(estado, app);
            if (lt.Has(n)) return lt[n];
            lt.UpgradeOpen();
            var l = new LayerTableRecord { Name = n, Color = Color.FromColorIndex(ColorMethod.ByAci, EstadoSeccion.Color(estado)), LineWeight = LineWeight.LineWeight050, IsPlottable = false };
            var id = lt.Add(l);
            tr.AddNewlyCreatedDBObject(l, true);
            return id;
        }

        /// <summary>Pone el estado en el recuadro y en el rótulo principal. No toca los rótulos por partida ni el motivo.</summary>
        static void Pintar(Database db, Transaction tr, IEnumerable<Objeto> objetos, string estado)
        {
            foreach (var o in objetos)
            {
                if (o.Tipo != "ESTADO" && !(o.Tipo == "ROTULO" && EstadoSeccion.EsRotulo(o.Texto, o.Seccion))) continue;
                var e = (Entity)tr.GetObject(o.Id, OpenMode.ForWrite, false, true);   // también en capa bloqueada
                e.LayerId = Capa(db, tr, estado, o.App);
                SoloPartida.AlMarcar(db, tr, e.LayerId, o.App);
                if (e is MText m) m.Contents = EstadoSeccion.CambiarRotulo(m.Contents, estado);
                else if (e is DBText t) t.TextString = EstadoSeccion.CambiarRotulo(t.TextString, estado);
            }
        }

        /// <summary>Marca secciones: estado null = solo comentario; comentario null = deja el que había. Devuelve cuántas.</summary>
        public static int Marcar(Database db, ICollection<SeccionLeida> secciones, string estado, string comentario)
        {
            if (secciones.Count == 0) return 0;
            using (var tr = db.TransactionManager.StartTransaction())
            {
                var porSeccion = Objetos(db, tr).ToLookup(o => o.App + "|" + o.Seccion, StringComparer.OrdinalIgnoreCase);
                var raiz = Raiz(db, tr, true);
                foreach (var s in secciones)
                {
                    var m = s.Marca ?? new MarcaSeccion { App = s.App, Id = s.Id };
                    m.Marcar(estado, comentario, s.Estado, DateTime.Now);
                    Guardar(raiz, tr, m);
                    if (estado != null) Pintar(db, tr, porSeccion[s.App + "|" + s.Id], m.Estado);
                }
                tr.Commit();
            }
            return secciones.Count;
        }

        /// <summary>Quita la marca y devuelve el recuadro a su estado calculado.</summary>
        public static int Quitar(Database db, ICollection<SeccionLeida> secciones)
        {
            var con = secciones.Where(s => s.Marca != null).ToList();
            if (con.Count == 0) return 0;
            using (var tr = db.TransactionManager.StartTransaction())
            {
                var porSeccion = Objetos(db, tr).ToLookup(o => o.App + "|" + o.Seccion, StringComparer.OrdinalIgnoreCase);
                var raiz = Raiz(db, tr, true);
                foreach (var s in con)
                {
                    var k = MarcaSeccion.Clave(s.App, s.Id);
                    if (raiz.Contains(k)) { var o = tr.GetObject(raiz.GetAt(k), OpenMode.ForWrite); raiz.Remove(k); o.Erase(); }
                    if (s.Marca.Estado.Length > 0 && s.Marca.Calculado.Length > 0) Pintar(db, tr, porSeccion[s.App + "|" + s.Id], s.Marca.Calculado);
                }
                tr.Commit();
            }
            return con.Count;
        }

        /// <summary>Marca como atendidas las secciones ya pasadas al reporte. calculado: estado nuevo de los controles, si se volvieron a correr.</summary>
        public static object Atender(Database db, List<(string app, string id, string fecha, string respuesta, string calculado)> pedidos)
        {
            int n = 0; var faltan = new List<string>(); var cambiadas = new List<string>();
            using (var tr = db.TransactionManager.StartTransaction())
            {
                var marcas = Marcas(db, tr);
                foreach (var p in pedidos)
                {
                    var l = marcas.Where(m => string.Equals(m.Id, p.id, StringComparison.OrdinalIgnoreCase) && (string.IsNullOrEmpty(p.app) || m.App == p.app)).ToList();
                    if (l.Count != 1) { faltan.Add(p.id); continue; }
                    // si el usuario volvió a marcar después de que se leyó la lista, sigue pendiente
                    if (!string.IsNullOrEmpty(p.fecha) && SeccionLeida.Fecha(l[0].Fecha) != p.fecha) { cambiadas.Add(p.id); continue; }
                    l[0].Atender(p.respuesta, DateTime.Now);
                    var c = EstadoSeccion.Normalizar(p.calculado);
                    if (c.Length > 0) l[0].Calculado = c;
                    Guardar(Raiz(db, tr, true), tr, l[0]);
                    n++;
                }
                tr.Commit();
            }
            return new { atendidas = n, noEncontradas = faltan, marcadasDespues = cambiadas };
        }

        // ------------------------------------------------------------------ API local

        public static void Rutas(ApiServidor a)
        {
            // dibujos abiertos donde trabajó alguna de las rutinas, sea o no el activo. No recorre sus objetos: Excel lo pide en cada salto
            a.Ruta("/api/secciones/dibujos", _ => AcadThread.Leer(() =>
            {
                var activo = AcCore.DocumentManager.MdiActiveDocument;
                var l = new List<object>();
                foreach (Document d in AcCore.DocumentManager)
                {
                    using (var tr = d.Database.TransactionManager.StartOpenCloseTransaction())
                    {
                        var rat = (RegAppTable)tr.GetObject(d.Database.RegAppTableId, OpenMode.ForRead);
                        var nod = (DBDictionary)tr.GetObject(d.Database.NamedObjectsDictionaryId, OpenMode.ForRead);
                        if (nod.Contains(DiccRevisiones) || Rutina.Todas.Any(r => rat.Has(r.App))) l.Add(new { dibujo = d.Name, activo = d == activo });
                        tr.Commit();
                    }
                }
                return new { conector = Plugin.Version, dibujos = l };
            }, 60000));
            // { "dibujo": "C:\\...\\x.dwg", "seccion": "222+340.00", "app": "MPF", "abrir": true } = pasa a ese dibujo (o lo abre) y encuadra la sección
            a.Ruta("/api/secciones/ir", b =>
            {
                string id = ApiServidor.Str(b, "seccion") ?? "", app = ApiServidor.Str(b, "app") ?? "", ruta = ApiServidor.Str(b, "dibujo") ?? "";
                bool abrir = ApiServidor.Str(b, "abrir") == "true";
                Bloqueo.Comprobar();
                // activar o abrir un dibujo solo se puede fuera del contexto de comando; se encuadra después, ya con el dibujo activo
                var nombre = AcadThread.Run(() =>
                {
                    var dm = AcCore.DocumentManager;
                    var doc = Abierto(ruta);
                    if (doc == null)
                    {
                        if (!abrir) throw new InvalidOperationException("El dibujo " + Path.GetFileName(ruta) + " no está abierto en AutoCAD.");
                        if (!File.Exists(ruta)) throw new InvalidOperationException("No se encuentra el archivo " + ruta + ".");
                        doc = dm.Open(ruta, false);
                    }
                    if (dm.MdiActiveDocument != doc) dm.MdiActiveDocument = doc;
                    return doc.Name;
                }, 180000, false);
                return AcadThread.Run(() =>
                {
                    var doc = Abierto(nombre) ?? throw new InvalidOperationException("El dibujo se cerró.");
                    var l = Leer(doc.Database).Where(x => string.Equals(x.Id, id, StringComparison.OrdinalIgnoreCase) && (app.Length == 0 || x.App == app)).ToList();
                    var s = l.FirstOrDefault(x => x.Recuadro.Length > 0) ?? throw new InvalidOperationException("La sección " + id + " no tiene recuadro en " + Path.GetFileName(nombre) + ".");
                    Encuadrar(doc, s);
                    PaletaSecciones.Elegir(s);
                    return new { ok = true, dibujo = nombre, seccion = s.ParaApi(), hwnd = Acciones.Ventana() };
                }, 30000, false);
            });
            // { "todas": true } = todas las secciones; si no, solo las pendientes y las que tienen un aviso
            a.Ruta("/api/secciones", b =>
            {
                bool todas = ApiServidor.Str(b, "todas") == "true";
                return AcadThread.Leer(() =>
                {
                    var doc = Doc(b);
                    var l = Leer(doc.Database);
                    return new
                    {
                        dibujo = doc.Name, total = l.Count, conforme = l.Count(s => s.Estado == EstadoSeccion.Conforme), revisar = l.Count(s => s.Estado == EstadoSeccion.Revisar),
                        error = l.Count(s => s.Estado == EstadoSeccion.Error), noAplica = l.Count(s => s.Estado == EstadoSeccion.NoAplica), pendientes = l.Count(s => s.Pendiente),
                        secciones = l.Where(s => todas || s.Pendiente || s.Aviso.Length > 0).Select(s => s.ParaApi()).ToList(),
                    };
                }, 60000);
            });
            // { "dibujo": "x.dwg", "secciones": [ { "seccion": "222+340.00", "app": "MPF", "fecha": "...", "respuesta": "...", "calculado": "REVISAR" } ] }
            a.Ruta("/api/secciones/atender", b =>
            {
                var l = new List<(string, string, string, string, string)>();
                if (b.TryGetProperty("secciones", out var js) && js.ValueKind == JsonValueKind.Array)
                    foreach (var x in js.EnumerateArray())
                        l.Add((ApiServidor.Str(x, "app") ?? "", ApiServidor.Str(x, "seccion") ?? "", ApiServidor.Str(x, "fecha") ?? "", ApiServidor.Str(x, "respuesta") ?? "", ApiServidor.Str(x, "calculado") ?? ""));
                Bloqueo.Comprobar();
                return AcadThread.Run(() =>
                {
                    var doc = Doc(b);
                    object r;
                    using (doc.LockDocument()) r = Atender(doc.Database, l);
                    PaletaSecciones.Refrescar();
                    return r;
                }, 60000, false);   // con el dibujo bloqueado no hace falta un comando, que en segundo plano no arranca hasta que se toca la ventana
            });
        }

        /// <summary>El dibujo que nombra el pedido, si está abierto; sin nombre, el activo. Nunca otro: las progresivas podrían existir en los dos.</summary>
        static Document Doc(JsonElement b)
        {
            var pedido = ApiServidor.Str(b, "dibujo");
            if (string.IsNullOrEmpty(pedido)) return AcCore.DocumentManager.MdiActiveDocument ?? throw new InvalidOperationException("No hay un dibujo abierto en AutoCAD.");
            return Abierto(pedido) ?? throw new InvalidOperationException("El dibujo " + Path.GetFileName(pedido) + " no está abierto en AutoCAD.");
        }

        /// <summary>Dibujo abierto por su ruta, o por su nombre si el pedido no trae carpeta. null = no está abierto.</summary>
        static Document Abierto(string pedido)
        {
            var l = AcCore.DocumentManager.Cast<Document>().ToList();
            var exacto = l.FirstOrDefault(d => string.Equals(d.Name, pedido, StringComparison.OrdinalIgnoreCase));
            if (exacto != null || Path.GetFileName(pedido) != pedido) return exacto;
            var iguales = l.Where(d => string.Equals(Path.GetFileName(d.Name), pedido, StringComparison.OrdinalIgnoreCase)).ToList();
            if (iguales.Count > 1) throw new InvalidOperationException("Hay " + iguales.Count + " dibujos abiertos con el nombre " + pedido + ": indica la carpeta.");
            return iguales.FirstOrDefault();
        }

        internal static void Encuadrar(Document doc, SeccionLeida s)
        {
            using (doc.LockDocument())
                if (!doc.Database.TileMode)
                    // recién activado el dibujo, LayoutManager puede fallar con eSetFailed; la variable hace lo mismo
                    try { LayoutManager.Current.CurrentLayout = "Model"; } catch (Autodesk.AutoCAD.Runtime.Exception) { AcCore.SetSystemVariable("TILEMODE", 1); }
            Acciones.Encuadrar(doc.Editor, new Extents3d(new Point3d(s.X0, s.Y0, 0), new Point3d(s.X1, s.Y1, 0)));
        }

        internal static SeccionLeida EnPunto(IEnumerable<SeccionLeida> l, double x, double y) =>
            l.Where(s => s.Recuadro.Length > 0)
             .Where(s => { double m = 0.01 * (s.X1 - s.X0); return x >= s.X0 - m && x <= s.X1 + m && y >= s.Y0 - m && y <= s.Y1 + m; })
             .OrderBy(s => (s.X1 - s.X0) * (s.Y1 - s.Y0)).FirstOrDefault();
    }

    public sealed class ComandosSecciones
    {
        /// <summary>Lo que pide la paleta al siguiente comando (se usa una vez).</summary>
        internal sealed class Pedido { public string Accion, Comentario; public List<string> Claves; }
        internal static Pedido Siguiente;
        static Pedido Tomar() { var p = Siguiente; Siguiente = null; return p; }

        static string ultima = "Conforme";

        [CommandMethod("MLINKSEC", CommandFlags.Modal)]
        [CommandMethod("VMTSEC", CommandFlags.Modal)]
        public void Paleta() => PaletaSecciones.Mostrar();

        [CommandMethod("MLINKSECMARCAR", CommandFlags.Modal | CommandFlags.UsePickSet | CommandFlags.Redraw)]
        [CommandMethod("VMTSECMARCAR", CommandFlags.Modal | CommandFlags.UsePickSet | CommandFlags.Redraw)]
        public void Marcar()
        {
            var ped = Tomar();
            var doc = AcCore.DocumentManager.MdiActiveDocument;
            if (doc == null) return;
            var ed = doc.Editor;
            var todas = Secciones.Leer(doc.Database);
            if (todas.Count == 0) { Plugin.Decir(Secciones.SinRecuadros); return; }
            var l = ped?.Claves != null ? todas.Where(s => ped.Claves.Contains(s.App + "|" + s.Id)).ToList() : Elegir(ed, todas);
            if (l == null || l.Count == 0) { if (l != null) Plugin.Decir("\nNinguna sección en lo designado.\n"); return; }

            var accion = ped?.Accion;
            var comentario = ped?.Comentario;
            if (accion == null)
            {
                var pko = new PromptKeywordOptions("\n" + (l.Count == 1 ? "Sección " + l[0].Id + " (" + l[0].Estado + ")" : l.Count + " secciones")) { AllowNone = true, AppendKeywordsToMessage = true };
                foreach (var k in new[] { "Conforme", "Revisar", "Error", "Noaplica", "Solocomentario", "Quitar" }) pko.Keywords.Add(k, k, k);
                pko.Keywords.Default = ultima;
                var r = ed.GetKeywords(pko);
                if (r.Status != PromptStatus.OK) return;
                accion = r.StringResult;
                if (accion != "Quitar")
                {
                    ultima = accion;
                    var pc = ed.GetString(new PromptStringOptions("\nComentario o pedido" + (accion == "Solocomentario" ? ": " : " (Intro = dejar el que tenga): ")) { AllowSpaces = true });
                    if (pc.Status != PromptStatus.OK) return;
                    comentario = pc.StringResult.Trim().Length == 0 ? null : pc.StringResult;
                    if (accion == "Solocomentario" && comentario == null) return;
                }
            }
            if (accion == "Quitar") Plugin.Decir("\n" + Secciones.Quitar(doc.Database, l) + " marca(s) quitadas; el recuadro vuelve a su estado calculado.\n");
            else
            {
                var estado = accion == "Solocomentario" ? null : EstadoSeccion.Normalizar(accion);
                int n = Secciones.Marcar(doc.Database, l, estado, comentario);
                Plugin.Decir("\n" + n + (n == 1 ? " sección: " + l[0].Id : " secciones") + " · " + (estado ?? "comentario") + ", pendiente de pasar al reporte.\n");
                int sin = estado == EstadoSeccion.Conforme ? l.Count(s => s.SinMedida) : 0;
                if (sin > 0) Plugin.Decir("Aviso: " + sin + " sin longitud medida. CONFORME no agrega una medida al reporte.\n");
                if (estado != null) { PaletaSecciones.Marcada(l); return; }
            }
            PaletaSecciones.Refrescar();
        }

        /// <summary>Secciones de la selección previa; si no hay, un clic dentro del recuadro o una ventana. null = cancelado.</summary>
        static List<SeccionLeida> Elegir(Editor ed, List<SeccionLeida> todas)
        {
            var imp = ed.SelectImplied();
            var ids = imp.Status == PromptStatus.OK && imp.Value != null ? imp.Value.GetObjectIds() : new ObjectId[0];
            if (ids.Length > 0) ed.SetImpliedSelection(new ObjectId[0]);
            // los recuadros de dos revisiones se superponen: un clic no dice de cuál es
            todas = DeRevision(ed, todas);
            if (todas == null) return null;
            if (ids.Length > 0) return DeObjetos(ids, todas);
            var pp = new PromptPointOptions("\nClic dentro de la sección o [Varias]: ") { AllowNone = true };
            pp.Keywords.Add("Varias", "Varias", "Varias", false, true);
            var r = ed.GetPoint(pp);
            if (r.Status == PromptStatus.Keyword)
            {
                var s = ed.GetSelection(new PromptSelectionOptions { MessageForAdding = "\nDesigna los recuadros: " });
                return s.Status == PromptStatus.OK ? DeObjetos(s.Value.GetObjectIds(), todas) : null;
            }
            if (r.Status != PromptStatus.OK) return null;
            var p = r.Value.TransformBy(ed.CurrentUserCoordinateSystem);
            var una = Secciones.EnPunto(todas, p.X, p.Y);
            return una == null ? new List<SeccionLeida>() : new List<SeccionLeida> { una };
        }

        /// <summary>Con varias revisiones en el dibujo, las secciones de una: la elegida en la paleta o la que diga el usuario. null = cancelado.</summary>
        static List<SeccionLeida> DeRevision(Editor ed, List<SeccionLeida> todas)
        {
            var apps = todas.Select(s => s.App).Distinct().ToList();
            if (apps.Count < 2) return todas;
            var app = PaletaSecciones.Partida;
            if (!apps.Contains(app))
            {
                var claves = Rutina.Claves(apps);
                var o = new PromptKeywordOptions("\nRevisión") { AllowNone = true, AppendKeywordsToMessage = true };
                foreach (var a in apps) o.Keywords.Add(claves[a], claves[a], claves[a]);
                o.Keywords.Default = claves[apps.Contains(partida) ? partida : apps[0]];
                var r = ed.GetKeywords(o);
                if (r.Status != PromptStatus.OK) return null;
                app = partida = apps.First(a => claves[a] == r.StringResult);
            }
            return todas.Where(s => s.App == app).ToList();
        }
        static string partida = "";

        /// <summary>La sección de cada objeto: por su recuadro o, si es otro objeto, por el recuadro que lo contiene.</summary>
        static List<SeccionLeida> DeObjetos(ObjectId[] ids, List<SeccionLeida> todas)
        {
            var res = new HashSet<SeccionLeida>();
            var porHandle = todas.Where(s => s.Recuadro.Length > 0).ToDictionary(s => s.Recuadro, StringComparer.OrdinalIgnoreCase);
            var otros = new List<ObjectId>();
            foreach (var id in ids) if (porHandle.TryGetValue(id.Handle.ToString(), out var s)) res.Add(s); else otros.Add(id);
            // con recuadros en la selección, lo demás es el contenido que entró en la misma ventana
            if (res.Count == 0 && otros.Count > 0)
                using (var tr = otros[0].Database.TransactionManager.StartOpenCloseTransaction())
                {
                    foreach (var id in otros)
                        try
                        {
                            var x = ((Entity)tr.GetObject(id, OpenMode.ForRead)).GeometricExtents;
                            var s = Secciones.EnPunto(todas, (x.MinPoint.X + x.MaxPoint.X) / 2, (x.MinPoint.Y + x.MaxPoint.Y) / 2);
                            if (s != null) res.Add(s);
                        }
                        catch { }
                    tr.Commit();
                }
            return res.ToList();
        }

        /// <summary>Encuadra una sección (lo lanza la paleta al recorrer la lista).</summary>
        [CommandMethod("MLINKSECIR", CommandFlags.Modal | CommandFlags.NoHistory | CommandFlags.NoUndoMarker)]
        [CommandMethod("VMTSECIR", CommandFlags.Modal | CommandFlags.NoHistory | CommandFlags.NoUndoMarker)]
        public void Ir()
        {
            var ped = Tomar();
            var doc = AcCore.DocumentManager.MdiActiveDocument;
            if (doc == null) return;
            string clave = ped?.Claves?.FirstOrDefault();
            if (clave == null)
            {
                var r = doc.Editor.GetString(new PromptStringOptions("\nSección: ") { AllowSpaces = true });   // "MU01 180+370.00"
                if (r.Status != PromptStatus.OK || r.StringResult.Length == 0) return;
                clave = r.StringResult;
            }
            var s = Secciones.Leer(doc.Database).Where(x => string.Equals(x.App + "|" + x.Id, clave, StringComparison.OrdinalIgnoreCase) || string.Equals(x.Id, clave, StringComparison.OrdinalIgnoreCase))
                             .OrderBy(x => x.App == PaletaSecciones.Partida ? 0 : 1).FirstOrDefault();
            if (s == null || s.Recuadro.Length == 0) { Plugin.Decir("\nNo está el recuadro de " + clave.Substring(clave.IndexOf('|') + 1) + ".\n"); return; }
            Secciones.Encuadrar(doc, s);
        }

        /// <summary>Va a la fila de la sección en el Excel abierto con el complemento de vínculos.</summary>
        [CommandMethod("MLINKSECEXCEL", CommandFlags.Modal | CommandFlags.UsePickSet | CommandFlags.NoUndoMarker)]
        [CommandMethod("VMTSECEXCEL", CommandFlags.Modal | CommandFlags.UsePickSet | CommandFlags.NoUndoMarker)]
        public void VerEnExcel()
        {
            var ped = Tomar();
            var doc = AcCore.DocumentManager.MdiActiveDocument;
            if (doc == null) return;
            var todas = Secciones.Leer(doc.Database);
            if (todas.Count == 0) { Plugin.Decir(Secciones.SinRecuadros); return; }
            var l = ped?.Claves != null ? todas.Where(s => ped.Claves.Contains(s.App + "|" + s.Id)).ToList() : Elegir(doc.Editor, todas);
            if (l == null) return;
            if (l.Count != 1) { Plugin.Decir(l.Count == 0 ? "\nNinguna sección en lo designado.\n" : "\nElige una sola sección.\n"); return; }
            Comandos.EnviarSeccion(doc.Name, l[0].App, l[0].Id);
        }

        /// <summary>Guarda las marcas en &lt;dibujo&gt;_REVISION.csv, junto al DWG.</summary>
        [CommandMethod("MLINKSECEXPORTAR", CommandFlags.Modal)]
        [CommandMethod("VMTSECEXPORTAR", CommandFlags.Modal)]
        public void Exportar()
        {
            var doc = AcCore.DocumentManager.MdiActiveDocument;
            if (doc == null) return;
            if (!File.Exists(doc.Name)) { Plugin.Decir("\nGuarda primero el dibujo: el archivo va junto al DWG.\n"); return; }
            var l = Secciones.Leer(doc.Database);
            var ruta = Path.Combine(Path.GetDirectoryName(doc.Name) ?? "", Path.GetFileNameWithoutExtension(doc.Name) + "_REVISION.csv");
            try { File.WriteAllText(ruta, Revisiones.Informe(l, Path.GetFileName(doc.Name)), new UTF8Encoding(true)); }
            catch (System.Exception ex) { Plugin.Decir("\nNo se pudo guardar " + ruta + ": " + ex.Message + "\n"); return; }
            Plugin.Decir("\n" + l.Count(s => s.Marca != null) + " marca(s), " + l.Count(s => s.Pendiente) + " pendientes: " + ruta + "\n");
        }
    }
}
