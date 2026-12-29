// Copia y pegado de metadatos MLINK (notas, reglas y fichas de objetos vinculados) entre celdas de Excel.
// Excel por defecto solo transfiere los nombres ocultos (_VMT_*) al CORTAR (Ctrl+X), pero NO al COPIAR (Ctrl+C).
// Este módulo ofrece: (1) botones explícitos Copiar/Pegar metadatos y (2) detección discreta de pegado desde una celda con metadatos.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using VinculosMetrado;
using Excel = Microsoft.Office.Interop.Excel;

namespace VinculosMetradoExcel
{
    public sealed class CapturaMetadatos
    {
        public string LibroClave = "";
        public string Hoja = "";
        public string RefCelda = "";          // p. ej. "F160"
        public string ClaveBase = "";         // p. ej. "M. PTE 06!F160"
        public List<CeldaProyecto> Celdas = new List<CeldaProyecto>();   // regla principal y sub-celdas (.1, .2…)
        public NotaVmt Nota;
        public DateTime Capturado = DateTime.Now;

        public bool TieneVinculos => Celdas.Count > 0;
        public bool TieneNotas => Nota != null && Nota.Entradas != null && Nota.Entradas.Count > 0;
        public bool TieneAlgo => TieneVinculos || TieneNotas;

        public string Resumen()
        {
            var p = new List<string>();
            if (TieneNotas) p.Add(Nota.Entradas.Count + " nota(s)");
            if (TieneVinculos) p.Add(Celdas.Count + " vínculo(s)");
            return string.Join(" y ", p);
        }
    }

    public static class CopiaMetadatos
    {
        /// <summary>Última captura hecha con el botón "Copiar metadatos".</summary>
        public static CapturaMetadatos Portapapeles { get; private set; }

        /// <summary>Última celda con metadatos detectada cuando Excel entró en modo Copia (Ctrl+C).</summary>
        public static CapturaMetadatos OrigenCopiaExcel { get; private set; }

        /// <summary>Captura una copia profunda de reglas, fichas y notas de la celda indicada.</summary>
        public static CapturaMetadatos Capturar(LibroVmt lv, string hoja, string refCelda)
        {
            if (lv == null || string.IsNullOrWhiteSpace(hoja) || string.IsNullOrWhiteSpace(refCelda)) return null;
            var claveBase = hoja + "!" + refCelda;
            var cap = new CapturaMetadatos
            {
                LibroClave = Vmx.Clave(lv.Wb),
                Hoja = hoja,
                RefCelda = refCelda,
                ClaveBase = claveBase,
                Capturado = DateTime.Now,
            };

            // Regla principal y sub-celdas (Hoja!F160, Hoja!F160.1, Hoja!F160.2…)
            foreach (var c in lv.Proyecto.Celdas)
            {
                if (string.Equals(c.Clave, claveBase, StringComparison.OrdinalIgnoreCase) ||
                    c.Clave.StartsWith(claveBase + ".", StringComparison.OrdinalIgnoreCase))
                {
                    var clon = JsonSerializer.Deserialize<CeldaProyecto>(JsonSerializer.Serialize(c, Almacen.Json), Almacen.Json);
                    if (clon != null) cap.Celdas.Add(clon);
                }
            }

            var nota = lv.Nota(claveBase);
            if (nota != null && nota.Entradas != null && nota.Entradas.Count > 0)
            {
                cap.Nota = JsonSerializer.Deserialize<NotaVmt>(JsonSerializer.Serialize(nota, Almacen.Json), Almacen.Json);
            }
            return cap.TieneAlgo ? cap : null;
        }

        /// <summary>Botón explícito "Copiar metadatos" sobre la celda activa.</summary>
        public static CapturaMetadatos CopiarActiva(LibroVmt lv)
        {
            if (lv == null) return null;
            var c = Vmx.App.ActiveCell;
            if (c == null) return null;
            var ws = (Excel.Worksheet)c.Worksheet;
            var refC = RefXl.Ref(c.Row, c.Column);
            var cap = Capturar(lv, ws.Name, refC);
            if (cap != null) Portapapeles = cap;
            return cap;
        }

        /// <summary>Registra el origen si Excel está en modo Copia (xlCopy) sobre una celda que tiene metadatos MLINK.</summary>
        public static void RegistrarSiModoCopia(LibroVmt lv, Excel.Range rango)
        {
            try
            {
                if (lv == null || rango == null) return;
                if (Vmx.App.CutCopyMode != Excel.XlCutCopyMode.xlCopy)
                {
                    // Si se salió del modo copia hace más de 10 s, limpiar
                    if (OrigenCopiaExcel != null && (DateTime.Now - OrigenCopiaExcel.Capturado).TotalSeconds > 10)
                        OrigenCopiaExcel = null;
                    return;
                }
                if (rango.Rows.Count == 1 && rango.Columns.Count == 1)
                {
                    var ws = (Excel.Worksheet)rango.Worksheet;
                    var cap = Capturar(lv, ws.Name, RefXl.Ref(rango.Row, rango.Column));
                    if (cap != null) OrigenCopiaExcel = cap;
                }
            }
            catch { }
        }

        /// <summary>Recuerda una celda única con metadatos al seleccionarla (antes de que el usuario pulse Ctrl+C).</summary>
        static CapturaMetadatos ultimaConMeta;

        public static void ObservarSeleccion(LibroVmt lv, Excel.Range rango)
        {
            try
            {
                if (lv == null || rango == null) return;
                // Si Excel ya está en modo copia y teníamos una celda previa con metadatos, promoverla a OrigenCopiaExcel
                if (Vmx.App.CutCopyMode == Excel.XlCutCopyMode.xlCopy && ultimaConMeta != null && OrigenCopiaExcel == null)
                    OrigenCopiaExcel = ultimaConMeta;

                if (rango.Rows.Count == 1 && rango.Columns.Count == 1)
                {
                    var ws = (Excel.Worksheet)rango.Worksheet;
                    var cap = Capturar(lv, ws.Name, RefXl.Ref(rango.Row, rango.Column));
                    if (cap != null)
                    {
                        ultimaConMeta = cap;
                        if (Vmx.App.CutCopyMode == Excel.XlCutCopyMode.xlCopy) OrigenCopiaExcel = cap;
                    }
                    else if (Vmx.App.CutCopyMode != Excel.XlCutCopyMode.xlCopy)
                    {
                        ultimaConMeta = null;
                    }
                }
            }
            catch { }
        }

        /// <summary>Comprueba si un cambio en una celda parece un pegado desde una celda con metadatos MLINK.</summary>
        public static (CapturaMetadatos origen, string hojaDest, List<string> refsDest)? DetectarPegado(LibroVmt lv, Excel.Worksheet ws, Excel.Range rango)
        {
            try
            {
                if (!Vmx.Pref.AvisarCopiaMetadatos || lv == null || ws == null || rango == null) return null;
                var origen = OrigenCopiaExcel ?? (Vmx.App.CutCopyMode == Excel.XlCutCopyMode.xlCopy ? ultimaConMeta : null);
                if (origen == null || !origen.TieneAlgo) return null;
                if ((DateTime.Now - origen.Capturado).TotalMinutes > 5) { OrigenCopiaExcel = null; return null; }
                if (rango.Cells.Count > 50) return null;   // evitar avisos en pegados masivos de hojas enteras

                var dests = new List<string>();
                foreach (Excel.Range area in rango.Areas)
                {
                    foreach (Excel.Range cel in area.Cells)
                    {
                        var r = RefXl.Ref(cel.Row, cel.Column);
                        var k = ws.Name + "!" + r;
                        if (string.Equals(k, origen.ClaveBase, StringComparison.OrdinalIgnoreCase)) continue;
                        dests.Add(r);
                    }
                }
                if (dests.Count == 0) return null;
                return (origen, ws.Name, dests);
            }
            catch { return null; }
        }

        public static void LimpiarOrigenCopia() { OrigenCopiaExcel = null; }

        /// <summary>Pega las notas y/o reglas capturadas en las celdas destino indicadas.</summary>
        public static (int notas, int vinculos) PegarEn(LibroVmt lv, CapturaMetadatos cap, string hojaDest, IEnumerable<string> refsDest, bool pegarNotas, bool pegarVinculos)
        {
            if (lv == null || cap == null || refsDest == null) return (0, 0);
            int nNotas = 0, nVinc = 0;
            foreach (var refD in refsDest.Distinct(StringComparer.OrdinalIgnoreCase))
            {
                var claveDest = hojaDest + "!" + refD;
                if (string.Equals(claveDest, cap.ClaveBase, StringComparison.OrdinalIgnoreCase)) continue;

                if (pegarNotas && cap.TieneNotas)
                {
                    var notaClon = JsonSerializer.Deserialize<NotaVmt>(JsonSerializer.Serialize(cap.Nota, Almacen.Json), Almacen.Json);
                    if (notaClon != null)
                    {
                        // Nuevos IDs para que editar la nota copiada no colisione con la original
                        foreach (var e in notaClon.Entradas) e.Id = Guid.NewGuid().ToString("N").Substring(0, 8);
                        if (lv.Datos.TryGetValue(claveDest, out var dDest)) notaClon.Huella = dDest.Huella;
                        else notaClon.Huella = null;
                        notaClon.Resumir();
                        lv.Internos.Notas[claveDest] = notaClon;
                        nNotas++;
                    }
                }

                if (pegarVinculos && cap.TieneVinculos)
                {
                    foreach (var cOrig in cap.Celdas)
                    {
                        string sufijo = "";
                        int dot = cOrig.Clave.LastIndexOf('.');
                        if (dot > cOrig.Clave.LastIndexOf('!')) sufijo = cOrig.Clave.Substring(dot);
                        var kNueva = claveDest + sufijo;
                        var cClon = JsonSerializer.Deserialize<CeldaProyecto>(JsonSerializer.Serialize(cOrig, Almacen.Json), Almacen.Json);
                        if (cClon == null) continue;
                        cClon.Clave = kNueva;
                        var dDest = lv.DatoPorClave(kNueva, true);
                        if (dDest != null)
                        {
                            cClon.Huella = dDest.Huella;
                            cClon.Partida = dDest.Partida?.Codigo ?? "";
                            cClon.Elemento = dDest.Descripcion;
                            cClon.Encabezado = dDest.Encabezado;
                        }
                        else
                        {
                            cClon.Huella = "";
                        }
                        lv.Proyecto.Quitar(kNueva);
                        lv.Proyecto.Celdas.Add(cClon);
                        lv.Resultados.Remove(kNueva);
                        nVinc++;
                    }
                }
            }
            if (nNotas > 0 || nVinc > 0) lv.Guardar();
            return (nNotas, nVinc);
        }
    }
}
