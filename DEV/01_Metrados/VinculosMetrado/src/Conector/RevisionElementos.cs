// Revisión de elementos de metrado por grupos dentro del DWG (puentes, obras de arte, detalles).
// Guarda los grupos en el diccionario VMT_REVISION_GRUPOS del DWG (Xrecord con JSON en bloques de 240 chars,
// 100% compatible con AUDIT y deshacible con un solo U) y refleja el estado visualmente con DrawableOverrule
// sin modificar las capas ni propiedades reales del dibujo.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Runtime;
using AcCore = Autodesk.AutoCAD.ApplicationServices.Core.Application;

[assembly: CommandClass(typeof(VinculosMetrado.ComandosRevision))]

namespace VinculosMetrado
{
    public static class RevisionElementos
    {
        public const string Dicc = "VMT_REVISION_GRUPOS";
        const string ClaveDatos = "GRUPOS_JSON";

        static readonly JsonSerializerOptions JsonOpc = new JsonSerializerOptions
        {
            WriteIndented = false,
            Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
            DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
            PropertyNameCaseInsensitive = true,
        };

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

        public static List<GrupoRevision> Leer(Database db)
        {
            if (db == null) return new List<GrupoRevision>();
            using (var tr = db.TransactionManager.StartOpenCloseTransaction())
            {
                var d = Raiz(db, tr, false);
                if (d == null || !d.Contains(ClaveDatos)) { tr.Commit(); return new List<GrupoRevision>(); }
                var xr = (Xrecord)tr.GetObject(d.GetAt(ClaveDatos), OpenMode.ForRead);
                var sb = new StringBuilder();
                if (xr.Data != null)
                    foreach (TypedValue tv in xr.Data)
                        if (tv.TypeCode == (int)DxfCode.Text && tv.Value is string s) sb.Append(s);
                tr.Commit();
                var json = sb.ToString();
                if (string.IsNullOrWhiteSpace(json)) return new List<GrupoRevision>();
                try { return JsonSerializer.Deserialize<List<GrupoRevision>>(json, JsonOpc) ?? new List<GrupoRevision>(); }
                catch (System.Exception ex) { Plugin.Log("leer VMT_REVISION_GRUPOS: " + ex.Message); return new List<GrupoRevision>(); }
            }
        }

        public static void Guardar(Database db, List<GrupoRevision> grupos)
        {
            if (db == null) return;
            var json = JsonSerializer.Serialize(grupos ?? new List<GrupoRevision>(), JsonOpc);
            // Trocear en cadenas de 240 caracteres para compatibilidad total con DXF/DWG y AUDIT
            var vals = new List<TypedValue>();
            const int tam = 240;
            for (int i = 0; i < json.Length; i += tam)
                vals.Add(new TypedValue((int)DxfCode.Text, json.Substring(i, Math.Min(tam, json.Length - i))));
            if (vals.Count == 0) vals.Add(new TypedValue((int)DxfCode.Text, "[]"));

            using (var tr = db.TransactionManager.StartTransaction())
            {
                var d = Raiz(db, tr, true);
                Xrecord xr;
                if (d.Contains(ClaveDatos))
                {
                    xr = (Xrecord)tr.GetObject(d.GetAt(ClaveDatos), OpenMode.ForWrite);
                }
                else
                {
                    xr = new Xrecord();
                    d.SetAt(ClaveDatos, xr);
                    tr.AddNewlyCreatedDBObject(xr, true);
                }
                xr.Data = new ResultBuffer(vals.ToArray());
                tr.Commit();
            }
        }

        /// <summary>Aplica o limpia el coloreado visual no destructivo (DrawableOverrule) por estado del grupo activo.</summary>
        public static void AplicarColores(Database db, GrupoRevision grupo, bool mostrar)
        {
            if (db == null) return;
            var mapa = new Dictionary<string, short>(StringComparer.OrdinalIgnoreCase);
            if (mostrar && grupo?.Items != null)
            {
                foreach (var it in grupo.Items)
                {
                    short aci = EstadoRevisionMetrado.AciCad(it.Estado);
                    if (aci <= 0 || it.Handles == null) continue;
                    foreach (var h in it.Handles)
                        if (!string.IsNullOrWhiteSpace(h)) mapa[h] = aci;
                }
            }
            Resaltado.PonerRevision(db, mapa);
            try { AcCore.DocumentManager.MdiActiveDocument?.Editor.Regen(); } catch { }
        }

        /// <summary>Crea una etiqueta legible para un conjunto de objetos leídos del DWG.</summary>
        public static (string etiqueta, string elemento, string valor) ResumirObjetos(Database db, List<string> handles)
        {
            if (db == null || handles == null || handles.Count == 0) return ("Elemento", "", "");
            var textos = new List<string>();
            var capas = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var clases = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            string valor = "";
            using (var tr = db.TransactionManager.StartOpenCloseTransaction())
            {
                foreach (var h in handles.Take(25))
                {
                    var id = Acciones.Id(db, h);
                    if (id.IsNull) continue;
                    try
                    {
                        var e = tr.GetObject(id, OpenMode.ForRead, false) as Entity;
                        if (e == null) continue;
                        var c = Lector.Leer(e, tr);
                        if (c == null) continue;
                        if (!string.IsNullOrEmpty(e.Layer)) capas.Add(e.Layer);
                        if (!string.IsNullOrEmpty(c.Clase)) clases.Add(c.Clase);
                        var tf = c.TextoParaFicha(60);
                        if (!string.IsNullOrEmpty(tf)) textos.Add(tf);
                        if (valor.Length == 0)
                        {
                            if (c.Valor != null) valor = c.Valor.Value.ToString("0.###", System.Globalization.CultureInfo.CurrentCulture);
                            else if (c.Longitud != null) valor = c.Longitud.Value.ToString("0.###", System.Globalization.CultureInfo.CurrentCulture) + " m";
                            else if (c.Area != null) valor = c.Area.Value.ToString("0.###", System.Globalization.CultureInfo.CurrentCulture) + " m²";
                        }
                    }
                    catch { }
                }
                tr.Commit();
            }
            string et = textos.Count > 0 ? textos[0] : (handles.Count == 1 ? clases.FirstOrDefault() + " " + handles[0] : handles.Count + " objetos (" + string.Join("/", clases.Take(2)) + ")");
            if (et.Length > 48) et = et.Substring(0, 48) + "…";
            string elem = capas.Count > 0 ? string.Join(", ", capas.Take(3)) : string.Join(", ", clases.Take(3));
            return (et, elem, valor);
        }
    }

    public sealed class ComandosRevision
    {
        public sealed class Pedido
        {
            public string Accion;         // CrearGrupo | RenombrarGrupo | BorrarGrupo | Agregar | AgregarUnoPorUno | ImportarExcel | Marcar | QuitarItem | Ir | Exportar
            public string GrupoId;
            public string Nombre;
            public string Partida;
            public string Estado;
            public string Comentario;
            public bool MostrarOcultos;
            public List<string> ItemIds = new List<string>();
            public List<string> Handles = new List<string>();
        }

        internal static Pedido Siguiente;

        static Pedido Tomar() { var p = Siguiente; Siguiente = null; return p; }

        [CommandMethod("MLINKREV", CommandFlags.Modal)]
        [CommandMethod("VMTREV", CommandFlags.Modal)]
        public void AbrirPaleta()
        {
            try { PaletaRevision.Mostrar(); }
            catch (System.Exception ex) { Plugin.Decir("\nVMTREV: " + ex.Message + "\n"); }
        }

        [CommandMethod("VMTREVMARCAR", CommandFlags.Modal)]
        public void EjecutarPedido()
        {
            var p = Tomar();
            var doc = AcCore.DocumentManager.MdiActiveDocument;
            if (doc == null) return;
            var db = doc.Database;
            var ed = doc.Editor;
            if (p == null)
            {
                // Uso directo por línea de comandos: abre la paleta
                AbrirPaleta();
                return;
            }
            try
            {
                var grupos = RevisionElementos.Leer(db);
                var g = grupos.FirstOrDefault(x => x.Id == p.GrupoId) ?? grupos.FirstOrDefault();
                bool guardar = false;

                switch (p.Accion)
                {
                    case "CrearGrupo":
                        var nuevo = new GrupoRevision
                        {
                            Nombre = string.IsNullOrWhiteSpace(p.Nombre) ? "Grupo " + (grupos.Count + 1) : p.Nombre.Trim(),
                            Partida = (p.Partida ?? "").Trim(),
                        };
                        grupos.Add(nuevo);
                        g = nuevo;
                        PaletaRevision.SeleccionarGrupoId = nuevo.Id;
                        guardar = true;
                        Plugin.Decir("\nGrupo de revisión creado: " + nuevo.Nombre + "\n");
                        break;

                    case "RenombrarGrupo":
                        if (g != null && !string.IsNullOrWhiteSpace(p.Nombre))
                        {
                            g.Nombre = p.Nombre.Trim();
                            g.Actualizado = DateTime.Now;
                            guardar = true;
                        }
                        break;

                    case "BorrarGrupo":
                        if (g != null)
                        {
                            grupos.Remove(g);
                            g = grupos.FirstOrDefault();
                            PaletaRevision.SeleccionarGrupoId = g?.Id ?? "";
                            guardar = true;
                            Plugin.Decir("\nGrupo de revisión eliminado.\n");
                        }
                        break;

                    case "Agregar":
                    case "AgregarUnoPorUno":
                        if (g == null)
                        {
                            g = new GrupoRevision { Nombre = "Revisión general" };
                            grupos.Add(g);
                            PaletaRevision.SeleccionarGrupoId = g.Id;
                        }
                        var sel = ed.SelectImplied();
                        if (sel.Status != PromptStatus.OK || sel.Value.Count == 0)
                            sel = ed.GetSelection(new PromptSelectionOptions { MessageForAdding = "\nDesigna los objetos a agregar al grupo «" + g.Nombre + "»: " });
                        if (sel.Status != PromptStatus.OK || sel.Value.Count == 0) return;
                        var hs = sel.Value.GetObjectIds().Select(id => id.Handle.ToString()).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
                        if (p.Accion == "AgregarUnoPorUno")
                        {
                            int add = 0;
                            foreach (var h in hs)
                            {
                                if (g.Items.Any(x => x.Handles.Count == 1 && string.Equals(x.Handles[0], h, StringComparison.OrdinalIgnoreCase))) continue;
                                var (et, el, val) = RevisionElementos.ResumirObjetos(db, new List<string> { h });
                                g.Items.Add(new ItemRevision
                                {
                                    Id = Guid.NewGuid().ToString("N").Substring(0, 8),
                                    Etiqueta = et, Elemento = el, ValorTexto = val, Partida = g.Partida,
                                    Handles = new List<string> { h },
                                });
                                add++;
                            }
                            Plugin.Decir("\nAgregados " + add + " elemento(s) individuales a «" + g.Nombre + "».\n");
                        }
                        else
                        {
                            var (et, el, val) = RevisionElementos.ResumirObjetos(db, hs);
                            var etFinal = string.IsNullOrWhiteSpace(p.Nombre) ? et : p.Nombre.Trim();
                            g.Items.Add(new ItemRevision
                            {
                                Id = Guid.NewGuid().ToString("N").Substring(0, 8),
                                Etiqueta = etFinal, Elemento = el, ValorTexto = val, Partida = g.Partida,
                                Handles = hs,
                            });
                            Plugin.Decir("\nAgregado «" + etFinal + "» (" + hs.Count + " objeto(s)) a «" + g.Nombre + "».\n");
                        }
                        g.Actualizado = DateTime.Now;
                        guardar = true;
                        break;

                    case "ImportarExcel":
                        var vincs = Vigilante.TodoElIndice();
                        if (vincs.Count == 0)
                        {
                            Plugin.Decir("\nNo hay vínculos cargados desde Excel. Conecta Excel o agrega objetos con «+ Designar».\n");
                            return;
                        }
                        if (g == null)
                        {
                            g = new GrupoRevision { Nombre = string.IsNullOrWhiteSpace(p.Nombre) ? "Vínculos Excel" : p.Nombre.Trim(), Partida = p.Partida ?? "" };
                            grupos.Add(g);
                            PaletaRevision.SeleccionarGrupoId = g.Id;
                        }
                        // Agrupar handles por celda de Excel
                        var porCelda = new Dictionary<string, (string partida, string elem, List<string> hs)>(StringComparer.OrdinalIgnoreCase);
                        foreach (var kv in vincs)
                        {
                            foreach (var v in kv.Value)
                            {
                                if (!string.IsNullOrWhiteSpace(p.Partida) && !string.Equals(v.Partida, p.Partida, StringComparison.OrdinalIgnoreCase)) continue;
                                if (!porCelda.TryGetValue(v.Clave, out var tup)) porCelda[v.Clave] = tup = (v.Partida, v.Elemento, new List<string>());
                                if (!tup.hs.Contains(kv.Key, StringComparer.OrdinalIgnoreCase)) tup.hs.Add(kv.Key);
                            }
                        }
                        int imp = 0;
                        foreach (var kv in porCelda)
                        {
                            if (g.Item(kv.Key) != null) continue;
                            var et = kv.Key.Contains("!") ? kv.Key.Substring(kv.Key.LastIndexOf('!') + 1) : kv.Key;
                            g.Items.Add(new ItemRevision
                            {
                                Id = kv.Key, Etiqueta = et, Partida = kv.Value.partida, Elemento = kv.Value.elem,
                                Handles = kv.Value.hs,
                            });
                            imp++;
                        }
                        g.Actualizado = DateTime.Now;
                        guardar = true;
                        Plugin.Decir("\nImportados " + imp + " elemento(s) vinculados en «" + g.Nombre + "».\n");
                        break;

                    case "Marcar":
                        if (g == null) return;
                        foreach (var id in p.ItemIds)
                        {
                            var it = g.Item(id);
                            if (it == null) continue;
                            if (p.Estado == "Quitar") it.QuitarMarca();
                            else if (p.Estado == "Solocomentario") it.Marcar(null, p.Comentario, Environment.UserName, DateTime.Now, false);
                            else it.Marcar(p.Estado, p.Comentario, Environment.UserName, DateTime.Now, true);
                        }
                        g.Actualizado = DateTime.Now;
                        guardar = true;
                        break;

                    case "QuitarItem":
                        if (g == null) return;
                        var ids = new HashSet<string>(p.ItemIds, StringComparer.OrdinalIgnoreCase);
                        if (g.Items.RemoveAll(x => ids.Contains(x.Id)) > 0)
                        {
                            g.Actualizado = DateTime.Now;
                            guardar = true;
                        }
                        break;

                    case "Ir":
                        if (p.Handles != null && p.Handles.Count > 0)
                        {
                            var rIr = Acciones.IrDetallado(p.Handles, true, null, p.MostrarOcultos);
                            if (!string.IsNullOrEmpty(rIr.Advertencia))
                                Plugin.Decir("\n⚠ " + rIr.Advertencia + "\n");
                            else if (!rIr.Ok && !string.IsNullOrEmpty(rIr.Mensaje))
                                Plugin.Decir("\n⚠ " + rIr.Mensaje + "\n");
                            PaletaRevision.MostrarAvisoIr(rIr, p.Handles);
                        }
                        return;

                    case "Exportar":
                        if (g == null) { Plugin.Decir("\nNo hay grupo activo para exportar.\n"); return; }
                        var baseRuta = Path.Combine(Path.GetDirectoryName(doc.Name) ?? Path.GetTempPath(),
                            Path.GetFileNameWithoutExtension(doc.Name) + "_REV_" + Sanear(g.Nombre) + ".csv");
                        File.WriteAllText(baseRuta, MotorRevision.ExportarCsv(g, Path.GetFileName(doc.Name)), new UTF8Encoding(true));
                        Plugin.Decir("\nRevisión exportada a " + baseRuta + "\n");
                        return;
                }

                if (guardar)
                {
                    RevisionElementos.Guardar(db, grupos);
                    RevisionElementos.AplicarColores(db, g, PaletaRevision.ColorearActivo);
                    PaletaRevision.Refrescar();
                }
            }
            catch (System.Exception ex) { Plugin.Decir("\nVMTREV: " + ex.Message + "\n"); }
        }

        [CommandMethod("MLINKREVAGREGAR", CommandFlags.Modal | CommandFlags.UsePickSet)]
        [CommandMethod("VMTREVAGREGAR", CommandFlags.Modal | CommandFlags.UsePickSet)]
        public void AgregarComando()
        {
            Siguiente = new Pedido { Accion = "Agregar", GrupoId = PaletaRevision.GrupoActivoId };
            EjecutarPedido();
        }

        [CommandMethod("MLINKREVEXPORTAR", CommandFlags.Modal)]
        [CommandMethod("VMTREVEXPORTAR", CommandFlags.Modal)]
        public void ExportarComando()
        {
            Siguiente = new Pedido { Accion = "Exportar", GrupoId = PaletaRevision.GrupoActivoId };
            EjecutarPedido();
        }

        static string Sanear(string s)
        {
            var sb = new StringBuilder();
            foreach (var ch in (s ?? "grupo").Trim())
                sb.Append(char.IsLetterOrDigit(ch) || ch == '-' || ch == '_' ? ch : '_');
            return sb.Length == 0 ? "grupo" : sb.ToString();
        }
    }
}
