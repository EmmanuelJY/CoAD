// Muestra en el dibujo solo los recuadros y objetos de la partida que se revisa en la paleta VMTSEC, con el resto del dibujo a la vista.
// Lo de las otras partidas se oculta al dibujarlo (DrawableOverrule con filtro de XDATA): esos objetos y sus capas no se modifican.
// Las capas de la partida en revisión que estaban apagadas o inutilizadas se activan, y vuelven a como estaban al quitar la opción.
using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.GraphicsInterface;
using Autodesk.AutoCAD.Runtime;
using AcCore = Autodesk.AutoCAD.ApplicationServices.Core.Application;

namespace VinculosMetrado
{
    static class SoloPartida
    {
        sealed class Oculto : DrawableOverrule
        {
            public override bool WorldDraw(Drawable d, WorldDraw wd) => true;   // dibujado, sin geometría
            public override void ViewportDraw(Drawable d, ViewportDraw vd) { }
        }

        sealed class Estado { public string App = ""; public bool Redibujar; public List<(ObjectId Id, bool Off, bool Frozen)> Capas = new List<(ObjectId, bool, bool)>(), AlMarcar = new List<(ObjectId, bool, bool)>(); }

        static readonly Dictionary<string, Oculto> ocultos = new Dictionary<string, Oculto>();
        static readonly Dictionary<Document, Estado> estados = new Dictionary<Document, Estado>();
        static string activa = "";

        // al leer otro dibujo pueden aparecer revisiones nuevas, que también hay que ocultar
        static List<string> Otras(string app) => app.Length == 0 ? new List<string>() : Rutina.Todas.Select(r => r.App).Where(a => a != app).ToList();
        static bool AlDia(string app) => activa == app && Otras(app).All(ocultos.ContainsKey);

        /// <summary>Quedó un cambio sin aplicar porque había un comando en curso.</summary>
        public static bool Pendiente { get; private set; }

        public static void Olvidar(Document doc) { if (doc != null) estados.Remove(doc); }

        /// <summary>Deja a la vista solo la partida de esa rutina; "" = todas. Sin cambios no hace nada: Leer lo llama en cada actualización.</summary>
        public static void Aplicar(Document doc, string app)
        {
            Pendiente = false;
            if (doc == null) return;
            if (!estados.TryGetValue(doc, out var e)) e = new Estado();
            if (e.App == app && AlDia(app) && !e.Redibujar) return;
            if (!string.IsNullOrEmpty(doc.CommandInProgress)) { Pendiente = true; return; }
            if (e.App != app) Capas(doc, e, app);
            estados[doc] = e;
            Ocultar(app);
            e.Redibujar = false;
            doc.Editor.Regen();
        }

        /// <summary>Quita la opción en todos los dibujos abiertos: ninguno queda con las capas cambiadas. Los que no están a la vista se redibujan al volver a ellos.</summary>
        public static void Quitar()
        {
            var activo = AcCore.DocumentManager.MdiActiveDocument;
            bool falta = false;
            foreach (var kv in estados.Where(x => x.Key != activo && x.Value.App.Length > 0).ToList())
            {
                if (!string.IsNullOrEmpty(kv.Key.CommandInProgress)) { falta = true; continue; }
                try { Capas(kv.Key, kv.Value, ""); kv.Value.Redibujar = true; }
                catch (System.Exception ex) { falta = true; Plugin.Log("devolver capas en " + kv.Key.Name + ": " + ex.Message); }
            }
            try { Aplicar(activo, ""); }
            catch (System.Exception ex) { falta = true; Ocultar(""); Plugin.Log("devolver capas: " + ex.Message); }
            if (falta) Pendiente = true;   // se reintenta al terminar el próximo comando
        }

        /// <summary>Tras U: true si se deshizo el encendido de las capas (todas; una sola la pudo apagar el usuario). Se olvidan, para no volver a encenderlas y anular el U.</summary>
        public static bool Deshecho(Document doc)
        {
            if (doc == null || !estados.TryGetValue(doc, out var e) || e.Capas.Count == 0) return false;
            using (var tr = doc.Database.TransactionManager.StartOpenCloseTransaction())
            {
                bool si = e.Capas.All(c => !c.Id.IsErased && tr.GetObject(c.Id, OpenMode.ForRead) is LayerTableRecord l && (l.IsOff || l.IsFrozen));
                tr.Commit();
                if (si) e.Capas.Clear();
                return si;
            }
        }

        /// <summary>Al cambiar de estado el recuadro puede pasar a una capa apagada: con la opción puesta se activa en la misma transacción, así U deshace las dos cosas.</summary>
        public static void AlMarcar(Database db, Transaction tr, ObjectId capa, string app)
        {
            var doc = AcCore.DocumentManager.GetDocument(db);
            if (doc == null || !estados.TryGetValue(doc, out var e) || e.App != app) return;
            var l = (LayerTableRecord)tr.GetObject(capa, OpenMode.ForRead);
            if (!l.IsOff && !l.IsFrozen) return;
            if (!e.Capas.Concat(e.AlMarcar).Any(c => c.Id == capa)) e.AlMarcar.Add((capa, l.IsOff, l.IsFrozen));
            l.UpgradeOpen();
            l.IsOff = false;
            if (l.IsFrozen) l.IsFrozen = false;
        }

        /// <summary>El objeto es de otra partida y ahora no se dibuja.</summary>
        public static bool Oculta(Entity ent)
        {
            foreach (var app in ocultos.Keys)
                using (var rb = ent.GetXDataForApplication(app)) if (rb != null) return true;
            return false;
        }

        /// <summary>El usuario pidió ver estas capas: no se vuelven a apagar al quitar la opción.</summary>
        public static void Conservar(Document doc, ICollection<ObjectId> capas)
        {
            if (doc != null && estados.TryGetValue(doc, out var e)) { e.Capas.RemoveAll(c => capas.Contains(c.Id)); e.AlMarcar.RemoveAll(c => capas.Contains(c.Id)); }
        }

        static void Ocultar(string app)
        {
            if (AlDia(app)) return;
            var clase = RXObject.GetClass(typeof(Entity));
            foreach (var o in ocultos.Values) Overrule.RemoveOverrule(clase, o);
            ocultos.Clear();
            activa = app;
            if (app.Length == 0) return;
            foreach (var otra in Otras(app))
            {
                var o = new Oculto();
                o.SetXDataFilter(otra);
                Overrule.AddOverrule(clase, o, true);
                ocultos[otra] = o;
            }
            Overrule.Overruling = true;
        }

        static void Capas(Document doc, Estado e, string app)
        {
            var db = doc.Database;
            var nuevas = new List<(ObjectId, bool, bool)>();
            using (doc.LockDocument())
            using (var tr = db.TransactionManager.StartTransaction())
            {
                foreach (var (id, off, frozen) in e.Capas.Concat(e.AlMarcar))
                {
                    if (id.IsErased || !(tr.GetObject(id, OpenMode.ForWrite) is LayerTableRecord l)) continue;
                    if (off) l.IsOff = true;
                    if (frozen && db.Clayer != id) l.IsFrozen = true;
                }
                if (app.Length > 0 && ((RegAppTable)tr.GetObject(db.RegAppTableId, OpenMode.ForRead)).Has(app))
                {
                    var capas = new HashSet<ObjectId>();
                    foreach (ObjectId id in (BlockTableRecord)tr.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(db), OpenMode.ForRead))
                    {
                        if (!(tr.GetObject(id, OpenMode.ForRead) is Entity ent) || capas.Contains(ent.LayerId)) continue;
                        using (var rb = ent.GetXDataForApplication(app)) if (rb != null) capas.Add(ent.LayerId);
                    }
                    foreach (var id in capas)
                    {
                        var l = (LayerTableRecord)tr.GetObject(id, OpenMode.ForRead);
                        if (!l.IsOff && !l.IsFrozen) continue;
                        nuevas.Add((id, l.IsOff, l.IsFrozen));
                        l.UpgradeOpen();
                        l.IsOff = false;
                        if (l.IsFrozen) l.IsFrozen = false;
                    }
                }
                tr.Commit();
            }
            e.Capas = nuevas; e.AlMarcar.Clear(); e.App = app;   // solo con los cambios ya confirmados
        }
    }
}
