// Motor de ExportarDatos: lectura de cada lote con los filtros de la plantilla, acciones sobre los objetos
// exportados (colores, capa, multileader y funciones LISP) y salida como tabla de AutoCAD.
using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.Colors;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using Autodesk.AutoCAD.Runtime;
using AcCore = Autodesk.AutoCAD.ApplicationServices.Core.Application;

namespace ExportarDatos
{
    public static class Motor
    {
        public static readonly string[] TiposAccion = { "ColorAlternado", "Color", "Capa", "Multileader", "LISP" };

        public static string AyudaAccion(string tipo)
        {
            switch (tipo)
            {
                case "ColorAlternado": return "Parámetro: colores que se alternan por fila, p. ej. rojo,amarillo,verde o 1,2,3 (ACI) o #FF8000.";
                case "Color": return "Parámetro: un color (rojo, 3, #00FF00, PorCapa).";
                case "Capa": return "Parámetro: nombre de capa; admite {lote}, {fila} y {valor}. Se crea si no existe.";
                case "Multileader": return "Parámetro: texto, p. ej. A = {valor} m² o {Nombre}: {Area}. Se ancla en el primer objeto de la columna. DX/DY = desfase del texto, Altura 0 = la del estilo.";
                case "LISP": return "Parámetro: NOMBRE [texto], p. ej. EXD-COLORES 1,2,3. La función debe estar registrada con (vl-acad-defun 'NOMBRE); recibe FILA, LOTE, PARAM (el texto), VALOR, OBJETOS, DATOS y COLUMNAS. Ver GUIA_LISP.md.";
                default: return "";
            }
        }

        // ------------------------------------------------------------- lectura

        public static bool Pasa(Transaction tr, Entity e, Columna c)
        {
            bool hay = false;
            foreach (var r in c.Reglas)
            {
                if (!r.Usar) continue;
                hay = true;
                string t = null; double? n = null;
                if (!Propiedades.Leer(tr, e, r.Propiedad, out t, out n)) t = null;
                bool ok = Patron.Evaluar(r.Operador, t, n, r.Valor ?? "");
                if (c.TodasLasReglas && !ok) return false;
                if (!c.TodasLasReglas && ok) return true;
            }
            return !hay || c.TodasLasReglas;
        }

        public static LoteDatos LeerLote(Database db, Plantilla p, IEnumerable<ObjectId> ids, int numero, List<string> avisos)
        {
            var lote = new LoteDatos(numero, p.Columnas.Count);
            var sinProp = new int[p.Columnas.Count];
            using (var tr = db.TransactionManager.StartTransaction())
            {
                foreach (var id in ids)
                {
                    if (id.IsNull || id.IsErased) continue;
                    var e = tr.GetObject(id, OpenMode.ForRead, false) as Entity;
                    if (e == null) continue;
                    lote.Objetos++;
                    bool centro = false; double x = 0, y = 0;
                    for (int k = 0; k < p.Columnas.Count; k++)
                    {
                        var c = p.Columnas[k];
                        if (!Pasa(tr, e, c)) continue;
                        if (!Propiedades.Leer(tr, e, c.Propiedad, out var t, out var n)) { sinProp[k]++; continue; }
                        if (!centro) { Propiedades.Centro(e, out x, out y); centro = true; }
                        var it = new Item { Texto = t ?? "", Numero = n, X = x, Y = y, Id = id };
                        if (c.Guia && c.FilaPorElemento && c.Asociacion == Asociacion.Dentro) it.Contorno = Propiedades.Contorno(e);
                        lote.PorColumna[k].Add(it);
                    }
                }
                tr.Commit();
            }
            for (int k = 0; k < sinProp.Length; k++)
                if (sinProp[k] > 0)
                    avisos?.Add(p.Columnas[k].Nombre + ": " + sinProp[k] + " objeto(s) cumplen el filtro pero no tienen la propiedad " + p.Columnas[k].Propiedad + ".");
            return lote;
        }

        // ------------------------------------------------------------- acciones

        public static void AplicarAcciones(Document doc, Plantilla p, Resultado r, List<string> avisos)
        {
            var db = doc.Database;
            foreach (var a in p.Acciones.Where(x => x.Usar))
            {
                try
                {
                    if (a.Tipo == "LISP") { AccionLisp(p, r, a, avisos); continue; }
                    int hechos = 0, bloqueados = 0;
                    using (var tr = db.TransactionManager.StartTransaction())
                    {
                        Color[] colores = null;
                        if (a.Tipo == "ColorAlternado" || a.Tipo == "Color")
                        {
                            colores = (a.Parametro ?? "").Split(new[] { ',', ';' }, StringSplitOptions.RemoveEmptyEntries).Select(LeerColor).Where(c => c != null).ToArray();
                            if (colores.Length == 0) { avisos.Add("Acción " + a.Tipo + ": no hay colores válidos en \"" + a.Parametro + "\"."); continue; }
                        }
                        foreach (var f in r.Filas.Where(x => !x.Detalle))
                        {
                            var objs = ObjetosAccion(p, f, a).ToList();
                            if (objs.Count == 0) continue;
                            switch (a.Tipo)
                            {
                                case "ColorAlternado":
                                case "Color":
                                {
                                    var col = colores[(f.Grupo - 1) % colores.Length];
                                    if (a.Tipo == "Color") col = colores[0];
                                    foreach (var id in objs)
                                    {
                                        var e = Abrir(tr, id, ref bloqueados);
                                        if (e == null) continue;
                                        e.Color = col; hechos++;
                                    }
                                    break;
                                }
                                case "Capa":
                                {
                                    var capa = Reemplazar(string.IsNullOrWhiteSpace(a.Parametro) ? "EXD_EXPORTADO" : a.Parametro, p, r, f, a);
                                    capa = Salida.Limpiar(capa).Replace(';', '_').Replace(',', '_').Replace('=', '_').Replace('`', '_');
                                    CrearCapa(db, tr, capa);
                                    foreach (var id in objs)
                                    {
                                        var e = Abrir(tr, id, ref bloqueados);
                                        if (e == null) continue;
                                        e.Layer = capa; hechos++;
                                    }
                                    break;
                                }
                                case "Multileader":
                                {
                                    if (CrearMultileader(db, tr, objs[0], Reemplazar(string.IsNullOrWhiteSpace(a.Parametro) ? "{valor}" : a.Parametro, p, r, f, a), a)) hechos++;
                                    break;
                                }
                            }
                        }
                        tr.Commit();
                    }
                    if (bloqueados > 0) avisos.Add("Acción " + a.Tipo + ": " + bloqueados + " objeto(s) en capas bloqueadas no se modificaron.");
                    avisos.Add("Acción " + a.Tipo + ": " + hechos + (a.Tipo == "Multileader" ? " multileader(s) creados." : " objeto(s) modificados."));
                }
                catch (System.Exception ex)
                {
                    avisos.Add("Acción " + a.Tipo + " falló: " + ex.Message);
                }
            }
        }

        static IEnumerable<ObjectId> ObjetosAccion(Plantilla p, Fila f, Accion a)
        {
            if (string.IsNullOrWhiteSpace(a.Columna) || a.Columna == "(todas)")
                return f.Objetos.SelectMany(l => l).OfType<ObjectId>().Distinct();
            int k = p.Columnas.FindIndex(c => string.Equals(c.Nombre, a.Columna, StringComparison.OrdinalIgnoreCase));
            if (k < 0) return Enumerable.Empty<ObjectId>();
            return f.Objetos[k].OfType<ObjectId>().Distinct();
        }

        static Entity Abrir(Transaction tr, ObjectId id, ref int bloqueados)
        {
            if (id.IsNull || id.IsErased) return null;
            var e = tr.GetObject(id, OpenMode.ForRead) as Entity;
            if (e == null) return null;
            var lt = tr.GetObject(e.LayerId, OpenMode.ForRead) as LayerTableRecord;
            if (lt != null && lt.IsLocked) { bloqueados++; return null; }
            e.UpgradeOpen();
            return e;
        }

        /// <summary>Texto con {valor}, {lote}, {fila} y {NombreDeColumna}.</summary>
        public static string Reemplazar(string s, Plantilla p, Resultado r, Fila f, Accion a)
        {
            int k = p.Columnas.FindIndex(c => string.Equals(c.Nombre, a.Columna, StringComparison.OrdinalIgnoreCase));
            if (k < 0) k = p.Columnas.FindIndex(c => c.Visible);
            string valor = k >= 0 ? f.Valores[k] : "";
            s = s.Replace("{valor}", valor ?? "", StringComparison.OrdinalIgnoreCase)
                 .Replace("{lote}", f.Lote.ToString(), StringComparison.OrdinalIgnoreCase)
                 .Replace("{fila}", f.Grupo.ToString(), StringComparison.OrdinalIgnoreCase);
            for (int i = 0; i < p.Columnas.Count; i++)
                s = s.Replace("{" + p.Columnas[i].Nombre + "}", f.Valores[i] ?? "", StringComparison.OrdinalIgnoreCase);
            return s;
        }

        static readonly Dictionary<string, short> Nombres = new Dictionary<string, short>(StringComparer.OrdinalIgnoreCase)
        {
            ["rojo"] = 1, ["amarillo"] = 2, ["verde"] = 3, ["cian"] = 4, ["azul"] = 5, ["magenta"] = 6, ["blanco"] = 7, ["gris"] = 8,
            ["naranja"] = 30, ["red"] = 1, ["yellow"] = 2, ["green"] = 3, ["cyan"] = 4, ["blue"] = 5, ["white"] = 7
        };

        public static Color LeerColor(string s)
        {
            s = (s ?? "").Trim();
            if (s.Length == 0) return null;
            if (s.Equals("PorCapa", StringComparison.OrdinalIgnoreCase) || s.Equals("ByLayer", StringComparison.OrdinalIgnoreCase)) return Color.FromColorIndex(ColorMethod.ByLayer, 256);
            if (s.Equals("PorBloque", StringComparison.OrdinalIgnoreCase) || s.Equals("ByBlock", StringComparison.OrdinalIgnoreCase)) return Color.FromColorIndex(ColorMethod.ByBlock, 0);
            if (Nombres.TryGetValue(s, out var aci)) return Color.FromColorIndex(ColorMethod.ByAci, aci);
            if (short.TryParse(s, out var n) && n >= 1 && n <= 255) return Color.FromColorIndex(ColorMethod.ByAci, n);
            try
            {
                if (s.StartsWith("#") && s.Length == 7)
                    return Color.FromRgb(Convert.ToByte(s.Substring(1, 2), 16), Convert.ToByte(s.Substring(3, 2), 16), Convert.ToByte(s.Substring(5, 2), 16));
                var p = s.Split('-');
                if (p.Length == 3) return Color.FromRgb(byte.Parse(p[0]), byte.Parse(p[1]), byte.Parse(p[2]));
            }
            catch { }
            return null;
        }

        static void CrearCapa(Database db, Transaction tr, string nombre)
        {
            var lt = (LayerTable)tr.GetObject(db.LayerTableId, OpenMode.ForRead);
            if (lt.Has(nombre)) return;
            lt.UpgradeOpen();
            var l = new LayerTableRecord { Name = nombre };
            lt.Add(l);
            tr.AddNewlyCreatedDBObject(l, true);
        }

        static bool CrearMultileader(Database db, Transaction tr, ObjectId ancla, string texto, Accion a)
        {
            var e = tr.GetObject(ancla, OpenMode.ForRead) as Entity;
            if (e == null) return false;
            Propiedades.Centro(e, out var x, out var y);
            double z = 0;
            if (Propiedades.Extension(e, out var ex)) z = ex.MinPoint.Z;
            var p0 = new Point3d(x, y, z);
            var ml = new MLeader();
            ml.SetDatabaseDefaults(db);
            ml.ContentType = ContentType.MTextContent;
            var mt = new MText();
            mt.SetDatabaseDefaults(db);
            mt.Contents = texto.Replace("\\", "\\\\").Replace("{", "\\{").Replace("}", "\\}");
            if (a.Altura > 0) mt.TextHeight = a.Altura;
            ml.MText = mt;
            if (a.Altura > 0) ml.TextHeight = a.Altura;
            ml.AddLeaderLine(p0);
            ml.TextLocation = new Point3d(x + a.DX, y + a.DY, z);
            var btr = (BlockTableRecord)tr.GetObject(e.OwnerId, OpenMode.ForWrite);
            btr.AppendEntity(ml);
            tr.AddNewlyCreatedDBObject(ml, true);
            return true;
        }

        // ------------------------------------------------------------- LISP

        static void AccionLisp(Plantilla p, Resultado r, Accion a, List<string> avisos)
        {
            // "NOMBRE resto": la primera palabra es la función y el resto llega como PARAM
            var partes = (a.Parametro ?? "").Trim().Split(new[] { ' ' }, 2, StringSplitOptions.RemoveEmptyEntries);
            var fn = partes.Length > 0 ? partes[0] : "";
            var param = partes.Length > 1 ? partes[1].Trim() : "";
            if (fn.Length == 0) { avisos.Add("Acción LISP sin nombre de función."); return; }
            int colRes = -1;
            if (!string.IsNullOrWhiteSpace(a.ColumnaResultado)) colRes = r.AgregarColumna(a.ColumnaResultado.Trim());
            int ok = 0;
            foreach (var f in r.Filas.Where(x => !x.Detalle))
            {
                var res = Invocar(fn, param, p, r, f, a, out var error);
                if (error != null)
                {
                    avisos.Add("LISP " + fn + ": " + error);
                    if (ok == 0) return;   // la función no existe o falla siempre: no insistir en cada fila
                    continue;
                }
                ok++;
                if (colRes >= 0 && res != null)
                {
                    if (res is double d) { f.Celdas[colRes] = Texto.Num(d, -1, p.Salida.ComaDecimal); f.Numeros[colRes] = d; }
                    else f.Celdas[colRes] = Convert.ToString(res, Texto.Inv);
                }
            }
            avisos.Add("LISP " + fn + ": aplicada a " + ok + " fila(s).");
        }

        /// <summary>
        /// Llama a (fn fila) con fila = lista de asociación:
        /// (("FILA" . n) ("LOTE" . n) ("PARAM" . "texto") ("COLUMNA" . "nombre") ("VALOR" . "texto")
        ///  ("OBJETOS" ename ...) ("DATOS" ("Col" . "valor") ...) ("COLUMNAS" ("Col" "valor" ename ...) ...))
        /// </summary>
        public static object Invocar(string fn, string param, Plantilla p, Resultado r, Fila f, Accion a, out string error)
        {
            error = null;
            var l = new List<TypedValue> { new TypedValue((int)LispDataType.Text, fn), new TypedValue((int)LispDataType.ListBegin) };
            // Par punteado en un resbuf de LISP: ListBegin, car, DottedPair, cdr, ListEnd
            void Par(string k, TypedValue v) { l.Add(new TypedValue((int)LispDataType.ListBegin)); l.Add(new TypedValue((int)LispDataType.Text, k)); l.Add(new TypedValue((int)LispDataType.DottedPair)); l.Add(v); l.Add(new TypedValue((int)LispDataType.ListEnd)); }
            TypedValue Txt(string s) => new TypedValue((int)LispDataType.Text, s ?? "");
            Par("FILA", new TypedValue((int)LispDataType.Int32, f.Grupo));
            Par("LOTE", new TypedValue((int)LispDataType.Int32, f.Lote));
            Par("PARAM", Txt(param));
            Par("COLUMNA", Txt(a.Columna));
            int k0 = p.Columnas.FindIndex(c => string.Equals(c.Nombre, a.Columna, StringComparison.OrdinalIgnoreCase));
            if (k0 < 0) k0 = p.Columnas.FindIndex(c => c.Visible);
            Par("VALOR", Txt(k0 >= 0 ? f.Valores[k0] : ""));
            l.Add(new TypedValue((int)LispDataType.ListBegin)); l.Add(Txt("OBJETOS"));
            foreach (var id in ObjetosAccion(p, f, a)) l.Add(new TypedValue((int)LispDataType.ObjectId, id));
            l.Add(new TypedValue((int)LispDataType.ListEnd));
            l.Add(new TypedValue((int)LispDataType.ListBegin)); l.Add(Txt("DATOS"));
            for (int i = 0; i < p.Columnas.Count; i++) Par(p.Columnas[i].Nombre, Txt(f.Valores[i]));
            l.Add(new TypedValue((int)LispDataType.ListEnd));
            l.Add(new TypedValue((int)LispDataType.ListBegin)); l.Add(Txt("COLUMNAS"));
            for (int i = 0; i < p.Columnas.Count; i++)
            {
                l.Add(new TypedValue((int)LispDataType.ListBegin));
                l.Add(Txt(p.Columnas[i].Nombre)); l.Add(Txt(f.Valores[i]));
                foreach (var id in f.Objetos[i].OfType<ObjectId>()) l.Add(new TypedValue((int)LispDataType.ObjectId, id));
                l.Add(new TypedValue((int)LispDataType.ListEnd));
            }
            l.Add(new TypedValue((int)LispDataType.ListEnd));
            l.Add(new TypedValue((int)LispDataType.ListEnd));
            try
            {
                using (var rb = new ResultBuffer(l.ToArray()))
                using (var res = AcCore.Invoke(rb))
                {
                    if (res == null) return null;
                    foreach (TypedValue tv in res)
                    {
                        switch ((LispDataType)tv.TypeCode)
                        {
                            case LispDataType.Text: return (string)tv.Value;
                            case LispDataType.Double: return (double)tv.Value;
                            case LispDataType.Int16: return (double)(short)tv.Value;
                            case LispDataType.Int32: return (double)(int)tv.Value;
                            default: return null;
                        }
                    }
                }
                return null;
            }
            catch (Autodesk.AutoCAD.Runtime.Exception ex)
            {
                error = ex.ErrorStatus == ErrorStatus.InvalidInput
                    ? "la función no está cargada o no se registró con (vl-acad-defun '" + fn + ")."
                    : "error " + ex.ErrorStatus + " (" + ex.Message + ").";
                return null;
            }
            catch (System.Exception ex) { error = (ex.InnerException ?? ex).Message; return null; }
        }

        // ------------------------------------------------------------- tabla de AutoCAD y resaltado

        public static void InsertarTabla(Database db, Resultado r, Point3d pt, double altura, bool encabezado)
        {
            using (var tr = db.TransactionManager.StartTransaction())
            {
                int nc = r.Encabezados.Length;
                int nr = r.Filas.Count + (encabezado ? 1 : 0) + 1;
                var t = new Table();
                t.SetDatabaseDefaults(db);
                t.TableStyle = db.Tablestyle;
                t.Position = pt;
                t.SetSize(nr, Math.Max(1, nc));
                int fila = 0;
                t.Cells[0, 0].TextString = r.Plantilla;
                if (nc > 1) t.MergeCells(CellRange.Create(t, 0, 0, 0, nc - 1));
                t.Cells[0, 0].TextHeight = altura * 1.2;
                fila++;
                var anchos = new double[nc];
                if (encabezado)
                {
                    for (int c = 0; c < nc; c++) { t.Cells[fila, c].TextString = r.Encabezados[c]; t.Cells[fila, c].TextHeight = altura; anchos[c] = r.Encabezados[c].Length; }
                    fila++;
                }
                foreach (var f in r.Filas)
                {
                    for (int c = 0; c < nc && c < f.Celdas.Length; c++)
                    {
                        t.Cells[fila, c].TextString = f.Celdas[c] ?? "";
                        t.Cells[fila, c].TextHeight = f.Detalle ? altura * 0.85 : altura;
                        anchos[c] = Math.Max(anchos[c], (f.Celdas[c] ?? "").Length);
                    }
                    fila++;
                }
                for (int c = 0; c < nc; c++) t.Columns[c].Width = Math.Max(4, Math.Min(60, anchos[c])) * altura * 0.85 + altura * 2;
                for (int i = 0; i < nr; i++) t.Rows[i].Height = altura * 1.8;
                t.GenerateLayout();
                var btr = (BlockTableRecord)tr.GetObject(db.CurrentSpaceId, OpenMode.ForWrite);
                btr.AppendEntity(t);
                tr.AddNewlyCreatedDBObject(t, true);
                tr.Commit();
            }
        }

        public static void Resaltar(Database db, IEnumerable<ObjectId> ids, bool encender)
        {
            try
            {
                using (var tr = db.TransactionManager.StartTransaction())
                {
                    foreach (var id in ids)
                    {
                        if (id.IsNull || id.IsErased) continue;
                        if (tr.GetObject(id, OpenMode.ForRead) is Entity e) { if (encender) e.Highlight(); else e.Unhighlight(); }
                    }
                    tr.Commit();
                }
            }
            catch { }
        }
    }
}
