// Estados de celda de la revisión aplicados al libro de Excel (MLINK 0.8.0). Todo corre en el hilo de Excel (Vmx.EnMacro).
//  · Marcar: pone el estado, lo copia a todas las apariciones de la celda en los grupos y pinta la celda.
//  · ActualizarValores: lee de una vez los valores de las celdas de los grupos; si cambió una observada pasa a Corregida
//    y si cambió una aprobada vuelve a Por verificar.
//  · RevisarCompletas: una partida queda Completa cuando todas sus celdas en revisión están Aprobadas o No aplica.
using System;
using System.Collections.Generic;
using System.Linq;
using VinculosMetrado;
using Excel = Microsoft.Office.Interop.Excel;

namespace VinculosMetradoExcel
{
    public static class RevisionExcel
    {
        const int SinRelleno = -4142;

        static Excel.Range Celda(Excel.Workbook wb, string id)
        {
            if (!LibroVmt.ParteDeClave(id, out var hoja, out int f, out int c)) return null;
            try { return (Excel.Range)((Excel.Worksheet)wb.Worksheets[hoja]).Cells[f, c]; } catch { return null; }
        }

        /// <summary>Pinta la celda según su estado. La primera vez guarda el relleno que tenía, para devolverlo al quitar la marca.</summary>
        public static void Pintar(Excel.Workbook wb, ItemRevision it, IEnumerable<ItemRevision> mismas = null)
        {
            var rng = Celda(wb, it.Id);
            if (rng == null) return;
            try
            {
                if (it.ColorPrevioExcel == null)
                {
                    // el color previo de otra aparición de la celda vale para todas
                    var otro = mismas?.FirstOrDefault(x => x.ColorPrevioExcel != null)?.ColorPrevioExcel;
                    if (otro != null) it.ColorPrevioExcel = otro;
                    else
                    {
                        int pat = Convert.ToInt32(rng.Interior.Pattern);
                        it.ColorPrevioExcel = pat == SinRelleno ? -1 : Convert.ToInt32(rng.Interior.Color);
                        // el relleno actual es de una marca anterior de MLINK: no es el color original
                        if (it.ColorPrevioExcel >= 0 && EstadoCelda.EsRellenoMlink(it.ColorPrevioExcel.Value)) it.ColorPrevioExcel = -1;
                    }
                }
                int bgr = EstadoCelda.BgrExcel(it);
                if (bgr >= 0) rng.Interior.Color = bgr;
                else if (it.ColorPrevioExcel == null || it.ColorPrevioExcel < 0 || EstadoCelda.EsRellenoMlink(it.ColorPrevioExcel.Value)) rng.Interior.Pattern = SinRelleno;
                else rng.Interior.Color = it.ColorPrevioExcel.Value;
                if (mismas != null) foreach (var x in mismas) if (x.ColorPrevioExcel == null) x.ColorPrevioExcel = it.ColorPrevioExcel;
                it.Repintar = false;
            }
            catch (Exception ex) { Registro.Log("pintar " + it.Id + ": " + ex.Message); }
        }

        /// <summary>Devuelve a la celda el relleno que tenía antes de la revisión (al quitarla de todos los grupos).</summary>
        public static void Restaurar(Excel.Workbook wb, ItemRevision it)
        {
            var rng = Celda(wb, it.Id);
            if (rng == null || it.ColorPrevioExcel == null) return;
            try
            {
                if (it.ColorPrevioExcel < 0 || EstadoCelda.EsRellenoMlink(it.ColorPrevioExcel.Value)) rng.Interior.Pattern = SinRelleno;
                else rng.Interior.Color = it.ColorPrevioExcel.Value;
            }
            catch (Exception ex) { Registro.Log("restaurar " + it.Id + ": " + ex.Message); }
        }

        /// <summary>Pone un estado (Observada, Error, Aprobada, No aplica, Corregida o Quitar) en las celdas y en todos sus grupos. No guarda.</summary>
        public static int Marcar(LibroVmt lv, IEnumerable<ItemRevision> items, string accion, string autor, bool pintar)
        {
            int n = 0;
            var gs = lv.Internos.GruposRevision;
            var cuando = DateTime.Now;
            var hechos = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var it in items)
            {
                if (!hechos.Add(it.Id)) continue;
                LeerValor(lv, it);          // el estado se pone sobre el valor que tiene ahora la celda (si no, al releer parecería corregida)
                RevisionCeldas.Poner(it, accion, autor, cuando);
                RevisionCeldas.Sincronizar(gs, it);
                var mismas = RevisionCeldas.Apariciones(gs, it.Id).ToList();
                if (pintar) Pintar(lv.Wb, it, mismas);
                foreach (var x in mismas) x.Repintar = !pintar && x.Repintar;
                foreach (var g in gs.Where(g => g.Items.Any(x => ReferenceEquals(x, it) || mismas.Contains(x)))) g.Actualizado = cuando;
                n++;
            }
            RevisarCompletas(lv);
            return n;
        }

        static void LeerValor(LibroVmt lv, ItemRevision it)
        {
            try
            {
                if (!LibroVmt.ParteDeClave(it.Id, out var hoja, out int f, out int c)) return;
                var ws = (Excel.Worksheet)lv.Wb.Worksheets[hoja];
                var v = ((Excel.Range)ws.Cells[f, c]).Value2;
                it.ValorTexto = v is int err && err < 0 ? "#¡ERROR!" : RevisionCeldas.TextoValor(v);
            }
            catch (Exception ex) { Registro.Log("leer " + it.Id + ": " + ex.Message); }
        }

        /// <summary>
        /// Lee los valores actuales de todas las celdas de los grupos (un bloque por hoja) y aplica los cambios de estado.
        /// Repinta también las celdas que quedaron pendientes de color tras pasar a los estados nuevos. No guarda.
        /// Devuelve los cambios de estado, para avisar.
        /// </summary>
        public static List<string> ActualizarValores(LibroVmt lv, bool pintar)
        {
            var cambios = new List<string>();
            var gs = lv.Internos.GruposRevision;
            var porId = gs.SelectMany(g => g.Items).GroupBy(x => x.Id ?? "", StringComparer.OrdinalIgnoreCase).ToList();
            var porHoja = new Dictionary<string, List<(int f, int c, List<ItemRevision> l)>>(StringComparer.OrdinalIgnoreCase);
            foreach (var g in porId)
            {
                if (!LibroVmt.ParteDeClave(g.Key, out var hoja, out int f, out int c)) continue;
                if (!porHoja.TryGetValue(hoja, out var l)) porHoja[hoja] = l = new List<(int, int, List<ItemRevision>)>();
                l.Add((f, c, g.ToList()));
            }
            foreach (var kv in porHoja)
            {
                Excel.Worksheet ws;
                try { ws = (Excel.Worksheet)lv.Wb.Worksheets[kv.Key]; } catch { continue; }
                int f0 = kv.Value.Min(x => x.f), f1 = kv.Value.Max(x => x.f), c0 = kv.Value.Min(x => x.c), c1 = kv.Value.Max(x => x.c);
                object[,] vals = null; object uno = null;
                try
                {
                    var rng = ws.Range[ws.Cells[f0, c0], ws.Cells[f1, c1]];
                    var v = rng.Value2;
                    if (v is object[,] a) vals = a; else uno = v;
                }
                catch (Exception ex) { Registro.Log("leer valores de " + kv.Key + ": " + ex.Message); continue; }
                foreach (var (f, c, l) in kv.Value)
                {
                    object v = vals != null ? vals[f - f0 + vals.GetLowerBound(0), c - c0 + vals.GetLowerBound(1)] : uno;
                    var txt = v is int err && err < 0 ? "#¡ERROR!" : RevisionCeldas.TextoValor(v);
                    var principal = l.OrderByDescending(x => x.Fecha ?? DateTime.MinValue).First();
                    var antes = EstadoCelda.Visible(principal);
                    bool cambio = RevisionCeldas.ActualizarValor(principal, txt);
                    foreach (var x in l) if (!ReferenceEquals(x, principal)) { RevisionCeldas.CopiarEstado(principal, x); x.ValorTexto = principal.ValorTexto; }
                    if (!cambio && antes != EstadoCelda.Visible(principal)) foreach (var x in l) x.Repintar = true;   // Pendiente ↔ Por verificar
                    if (cambio)
                    {
                        cambios.Add(principal.Etiqueta + ": " + antes + " → " + EstadoCelda.Visible(principal));
                        foreach (var x in l) x.Repintar = true;
                    }
                    if (pintar && l.Any(x => x.Repintar)) Pintar(lv.Wb, principal, l);
                    if (pintar) foreach (var x in l) x.Repintar = false;
                }
            }
            if (cambios.Count > 0) RevisarCompletas(lv);
            return cambios;
        }

        /// <summary>
        /// Avance de las partidas según sus celdas en revisión: todas Aprobadas o No aplica → Completa; si una vuelve a abrirse,
        /// una partida Completa pasa a En proceso. Nunca cambia una partida Revisada (esa la marca el usuario). No guarda.
        /// </summary>
        public static void RevisarCompletas(LibroVmt lv)
        {
            if (!lv.Analizado || lv.Partidas.Count == 0) return;
            var porPartida = lv.Internos.GruposRevision.SelectMany(g => g.Items)
                .Where(x => !string.IsNullOrEmpty(x.Partida) && LibroVmt.ParteDeClave(x.Id, out var h, out _, out _) && string.Equals(h, lv.Hoja, StringComparison.OrdinalIgnoreCase))
                .GroupBy(x => x.Partida, StringComparer.OrdinalIgnoreCase);
            foreach (var g in porPartida)
            {
                var p = lv.Partidas.FirstOrDefault(x => string.Equals(x.Codigo, g.Key, StringComparison.OrdinalIgnoreCase));
                if (p == null) continue;
                var celdas = g.GroupBy(x => x.Id, StringComparer.OrdinalIgnoreCase).Select(x => x.First()).ToList();
                bool completa = celdas.Count > 0 && celdas.All(EstadoCelda.Cerrada);
                var a = lv.Avance(p);
                var est = a?.Estado ?? EstadosAvance.Pendiente;
                if (est == EstadosAvance.Revisada) continue;
                if (completa && est != EstadosAvance.Completa) Avance(lv, p, EstadosAvance.Completa);
                else if (!completa && est == EstadosAvance.Completa) Avance(lv, p, EstadosAvance.EnProceso);
                else if (!completa && est == EstadosAvance.Pendiente && celdas.Any(x => !string.IsNullOrEmpty(x.Estado))) Avance(lv, p, EstadosAvance.EnProceso);
            }
        }

        static void Avance(LibroVmt lv, PartidaXl p, string estado)
        {
            var clave = LibroVmt.ClaveAvance(p, lv.Hoja);
            var a = lv.Avance(p) ?? new AvancePartida();
            a.Estado = estado; a.Fecha = DateTime.Now;
            lv.Internos.Avance[clave] = a;
        }
    }
}
