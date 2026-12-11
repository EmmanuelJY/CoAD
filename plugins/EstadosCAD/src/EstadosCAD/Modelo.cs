using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;

namespace EstadosCAD
{
    public enum Estado { ToDo = 0, Process = 1, Complete = 2 }

    public static class Estados
    {
        public static readonly Estado[] Todos = { Estado.ToDo, Estado.Process, Estado.Complete };
        public static string Nombre(Estado e, int modo) =>
            e == Estado.ToDo ? "To Do" : e == Estado.Process ? "Process" : (modo == 2 ? "Completed" : "Complete");
        /// <summary>Color ACI usado al colorear por estado.</summary>
        public static short Aci(Estado e) => e == Estado.ToDo ? (short)1 : e == Estado.Process ? (short)30 : (short)3;
        public static string Hex(Estado e) => e == Estado.ToDo ? "#E05A4F" : e == Estado.Process ? "#E8A33D" : "#4CAF50";

        /// <summary>Siguiente estado al ciclar. null = sin estado en el grupo.</summary>
        public static Estado Siguiente(Estado? actual, int modo)
        {
            if (actual == null) return Estado.ToDo;
            if (modo == 2) return actual == Estado.Complete ? Estado.ToDo : Estado.Complete;
            return actual == Estado.ToDo ? Estado.Process : actual == Estado.Process ? Estado.Complete : Estado.ToDo;
        }

        public static bool TryParse(string s, out Estado e)
        {
            e = Estado.ToDo;
            if (string.IsNullOrEmpty(s)) return false;
            s = s.Trim().ToUpperInvariant().Replace(" ", "");
            if (s.StartsWith("TO") || s == "TODO" || s.StartsWith("PEND")) { e = Estado.ToDo; return true; }
            if (s.StartsWith("PRO")) { e = Estado.Process; return true; }
            if (s.StartsWith("COM")) { e = Estado.Complete; return true; }
            return false;
        }
    }

    /// <summary>Grupo principal: contiene los subgrupos de estado (To Do / Process / Complete).</summary>
    public sealed class Grupo
    {
        public string Clave;                 // nombre de la entrada en el diccionario (G0001...)
        public string Nombre = "";
        public string Descripcion = "";
        public bool Cerrado;
        public int Modo = 3;                 // 3 o 2 estados
        public int Ocultos;                  // bit por estado oculto
        public double Creado, FechaCierre;   // fechas OLE (DateTime.ToOADate)
        public readonly List<ObjectId>[] Miembros = { new List<ObjectId>(), new List<ObjectId>(), new List<ObjectId>() };

        public int Total => Miembros[0].Count + Miembros[1].Count + Miembros[2].Count;
        public int Cuenta(Estado e) => Miembros[(int)e].Count;
        public bool Oculto(Estado e) => (Ocultos & (1 << (int)e)) != 0;
        public void SetOculto(Estado e, bool v) { if (v) Ocultos |= 1 << (int)e; else Ocultos &= ~(1 << (int)e); }
        public double Progreso => Total == 0 ? 0 : (Cuenta(Estado.Complete) + (Modo == 3 ? 0.5 * Cuenta(Estado.Process) : 0)) / Total;

        public Estado? EstadoDe(ObjectId id)
        {
            for (int i = 0; i < 3; i++) if (Miembros[i].Contains(id)) return (Estado)i;
            return null;
        }

        public IEnumerable<ObjectId> TodosLosMiembros() => Miembros[0].Concat(Miembros[1]).Concat(Miembros[2]);

        /// <summary>Quita los ids de todos los estados. Devuelve cuántos estaban en el grupo.</summary>
        public int Quitar(ICollection<ObjectId> ids)
        {
            var set = ids as HashSet<ObjectId> ?? new HashSet<ObjectId>(ids);
            int n = 0;
            for (int i = 0; i < 3; i++) n += Miembros[i].RemoveAll(set.Contains);
            return n;
        }

        public void Asignar(ICollection<ObjectId> ids, Estado e)
        {
            Quitar(ids);
            Miembros[(int)e].AddRange(ids);
        }
    }

    /// <summary>
    /// Persistencia en el DWG. Todo vive en el diccionario de objetos con nombre (NOD):
    ///   EST_ESTADOS (DBDictionary)
    ///     CONFIG    Xrecord  (1 clave del grupo activo)(70 versión)
    ///     AISLADOS  Xrecord  (330 ids que ocultó el último aislamiento)
    ///     G0001...  DBDictionary por grupo principal
    ///       INFO    Xrecord  (1 nombre)(300 descripción)(70 cerrado)(71 modo)(72 ocultos)(40 creado)(41 cierre)
    ///       E0/E1/E2 Xrecord (330 ids de los elementos en To Do / Process / Complete)
    /// Los ids se guardan como punteros suaves (código 330): AutoCAD los traduce a handles al
    /// guardar y los vuelve a resolver al abrir, por lo que la agrupación se mantiene entre sesiones.
    /// </summary>
    public static class Almacen
    {
        public const string Dict = "EST_ESTADOS";
        const int VersionDatos = 1;

        static DBDictionary Raiz(Database db, Transaction tr, bool crear)
        {
            var nod = (DBDictionary)tr.GetObject(db.NamedObjectsDictionaryId, OpenMode.ForRead);
            if (nod.Contains(Dict)) return (DBDictionary)tr.GetObject(nod.GetAt(Dict), crear ? OpenMode.ForWrite : OpenMode.ForRead);
            if (!crear) return null;
            nod.UpgradeOpen();
            var d = new DBDictionary();
            nod.SetAt(Dict, d);
            tr.AddNewlyCreatedDBObject(d, true);
            return d;
        }

        static TypedValue[] LeerXr(DBDictionary d, string clave, Transaction tr)
        {
            if (d == null || !d.Contains(clave)) return new TypedValue[0];
            var xr = tr.GetObject(d.GetAt(clave), OpenMode.ForRead) as Xrecord;
            return xr?.Data?.AsArray() ?? new TypedValue[0];
        }

        static void EscribirXr(DBDictionary d, string clave, Transaction tr, IEnumerable<TypedValue> datos)
        {
            var arr = datos.ToArray();
            using (var rb = arr.Length == 0 ? new ResultBuffer(new TypedValue(70, (short)0)) : new ResultBuffer(arr))
            {
                if (d.Contains(clave))
                {
                    var xr = (Xrecord)tr.GetObject(d.GetAt(clave), OpenMode.ForWrite);
                    xr.Data = rb;
                }
                else
                {
                    if (!d.IsWriteEnabled) d.UpgradeOpen();
                    var xr = new Xrecord { Data = rb };
                    d.SetAt(clave, xr);
                    tr.AddNewlyCreatedDBObject(xr, true);
                }
            }
        }

        static List<ObjectId> Ids(TypedValue[] tv)
        {
            var r = new List<ObjectId>();
            var vistos = new HashSet<ObjectId>();
            foreach (var t in tv)
            {
                if (t.TypeCode != (short)DxfCode.SoftPointerId && t.TypeCode != (short)DxfCode.HardPointerId) continue;
                var id = (ObjectId)t.Value;
                if (id.IsNull || !id.IsValid || id.IsErased) continue;
                if (vistos.Add(id)) r.Add(id);
            }
            return r;
        }

        static IEnumerable<TypedValue> TvIds(IEnumerable<ObjectId> ids) =>
            ids.Where(i => !i.IsNull).Select(i => new TypedValue((int)DxfCode.SoftPointerId, i));

        // ----------------------------------------------------------- grupos

        public static List<Grupo> Grupos(Database db, Transaction tr)
        {
            var res = new List<Grupo>();
            var raiz = Raiz(db, tr, false);
            if (raiz == null) return res;
            foreach (DBDictionaryEntry e in raiz)
            {
                if (!e.Key.StartsWith("G")) continue;
                var gd = tr.GetObject(e.Value, OpenMode.ForRead) as DBDictionary;
                if (gd == null) continue;
                res.Add(LeerGrupo(e.Key, gd, tr));
            }
            res.Sort((a, b) => string.CompareOrdinal(a.Clave, b.Clave));
            return res;
        }

        public static Grupo Grupo(Database db, Transaction tr, string clave)
        {
            if (string.IsNullOrEmpty(clave)) return null;
            var raiz = Raiz(db, tr, false);
            if (raiz == null || !raiz.Contains(clave)) return null;
            var gd = tr.GetObject(raiz.GetAt(clave), OpenMode.ForRead) as DBDictionary;
            return gd == null ? null : LeerGrupo(clave, gd, tr);
        }

        static Grupo LeerGrupo(string clave, DBDictionary gd, Transaction tr)
        {
            var g = new Grupo { Clave = clave };
            foreach (var t in LeerXr(gd, "INFO", tr))
            {
                switch (t.TypeCode)
                {
                    case 1: g.Nombre = (string)t.Value; break;
                    case 300: g.Descripcion = (string)t.Value; break;
                    case 70: g.Cerrado = Convert.ToInt32(t.Value) != 0; break;
                    case 71: g.Modo = Convert.ToInt32(t.Value) == 2 ? 2 : 3; break;
                    case 72: g.Ocultos = Convert.ToInt32(t.Value); break;
                    case 40: g.Creado = (double)t.Value; break;
                    case 41: g.FechaCierre = (double)t.Value; break;
                }
            }
            for (int i = 0; i < 3; i++) g.Miembros[i].AddRange(Ids(LeerXr(gd, "E" + i, tr)));
            // un elemento solo puede estar en un estado dentro del grupo
            var vistos = new HashSet<ObjectId>();
            for (int i = 2; i >= 0; i--) g.Miembros[i].RemoveAll(id => !vistos.Add(id));
            if (string.IsNullOrEmpty(g.Nombre)) g.Nombre = clave;
            return g;
        }

        public static void Guardar(Database db, Transaction tr, Grupo g, bool conMiembros = true)
        {
            var raiz = Raiz(db, tr, true);
            if (string.IsNullOrEmpty(g.Clave)) g.Clave = NuevaClave(raiz);
            DBDictionary gd;
            if (raiz.Contains(g.Clave)) gd = (DBDictionary)tr.GetObject(raiz.GetAt(g.Clave), OpenMode.ForWrite);
            else
            {
                gd = new DBDictionary();
                raiz.SetAt(g.Clave, gd);
                tr.AddNewlyCreatedDBObject(gd, true);
            }
            EscribirXr(gd, "INFO", tr, new[]
            {
                new TypedValue(1, g.Nombre ?? ""),
                new TypedValue(300, g.Descripcion ?? ""),
                new TypedValue(70, (short)(g.Cerrado ? 1 : 0)),
                new TypedValue(71, (short)g.Modo),
                new TypedValue(72, (short)g.Ocultos),
                new TypedValue(40, g.Creado),
                new TypedValue(41, g.FechaCierre),
            });
            if (conMiembros)
                for (int i = 0; i < 3; i++) EscribirXr(gd, "E" + i, tr, TvIds(g.Miembros[i]));
        }

        static string NuevaClave(DBDictionary raiz)
        {
            int max = 0;
            foreach (DBDictionaryEntry e in raiz)
                if (e.Key.Length > 1 && e.Key[0] == 'G' && int.TryParse(e.Key.Substring(1), out int n)) max = Math.Max(max, n);
            return "G" + (max + 1).ToString("0000");
        }

        public static Grupo Crear(Database db, Transaction tr, string nombre, string descripcion = "", int modo = 3, bool cerrado = false)
        {
            var g = new Grupo { Nombre = nombre, Descripcion = descripcion ?? "", Modo = modo, Cerrado = cerrado, Creado = DateTime.Now.ToOADate() };
            if (cerrado) g.FechaCierre = g.Creado;
            Guardar(db, tr, g);
            return g;
        }

        public static void Eliminar(Database db, Transaction tr, string clave)
        {
            var raiz = Raiz(db, tr, true);
            if (!raiz.Contains(clave)) return;
            var gd = (DBDictionary)tr.GetObject(raiz.GetAt(clave), OpenMode.ForWrite);
            foreach (DBDictionaryEntry e in gd) tr.GetObject(e.Value, OpenMode.ForWrite).Erase();
            raiz.Remove(clave);
            gd.Erase();
            if (Activo(db, tr) == clave) SetActivo(db, tr, null);
        }

        // ----------------------------------------------------------- configuración

        public static string Activo(Database db, Transaction tr)
        {
            foreach (var t in LeerXr(Raiz(db, tr, false), "CONFIG", tr)) if (t.TypeCode == 1) return (string)t.Value;
            return null;
        }

        public static void SetActivo(Database db, Transaction tr, string clave) =>
            EscribirXr(Raiz(db, tr, true), "CONFIG", tr, new[] { new TypedValue(1, clave ?? ""), new TypedValue(70, (short)VersionDatos) });

        public static List<ObjectId> Aislados(Database db, Transaction tr) => Ids(LeerXr(Raiz(db, tr, false), "AISLADOS", tr));

        public static void SetAislados(Database db, Transaction tr, IEnumerable<ObjectId> ids) =>
            EscribirXr(Raiz(db, tr, true), "AISLADOS", tr, TvIds(ids));

        /// <summary>Grupo activo; si no hay o ya no existe, el primero abierto (y lo marca activo si se puede escribir).</summary>
        public static Grupo GrupoActivo(Database db, Transaction tr)
        {
            var g = Grupo(db, tr, Activo(db, tr));
            if (g != null) return g;
            return Grupos(db, tr).FirstOrDefault(x => !x.Cerrado);
        }
    }
}
