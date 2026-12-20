// Cambios marcados desde AutoCAD (VMX-08): índice liviano handle → celdas para la cinta del conector,
// y marca de revisión (Aprobado / Pendiente / Actualizado) en las fichas de los objetos.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using VinculosMetrado;

namespace VinculosMetradoExcel
{
    public static class CambiosCad
    {
        static LibroVmt ultimo;   // último libro usado: sirve aunque Excel esté editando una celda

        static LibroVmt LibroActual()
        {
            var lv = Vmx.Actual;
            if (lv != null) ultimo = lv;
            return lv ?? ultimo;
        }

        /// <summary>Todos los handles vinculados a la celda: regla a mano, fichas y última medición.</summary>
        public static HashSet<string> HandlesDe(LibroVmt lv, CeldaProyecto c)
        {
            var hs = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (c.Regla?.Handles != null) hs.UnionWith(c.Regla.Handles);
            if (c.Objetos != null) hs.UnionWith(c.Objetos.Select(o => o.Handle));
            if (lv.Resultados.TryGetValue(c.Clave, out var r) && r.Handles != null) hs.UnionWith(r.Handles);
            hs.Remove("");
            return hs;
        }

        /// <summary>
        /// Índice para el conector: { dwg, firma, objetos: { handle: [ { c, p, e, r, v } ] } }.
        /// Si la firma es la misma que <paramref name="desde"/>, solo { igual, dwg, firma }.
        /// </summary>
        public static string Indice(string desde)
        {
            var lv = LibroActual();
            if (lv == null) return JsonSerializer.Serialize(new { ok = false, motivo = "No hay un libro abierto en Excel." });
            var mapa = new SortedDictionary<string, List<object>>(StringComparer.OrdinalIgnoreCase);
            int n = 0;
            foreach (var c in lv.Proyecto.Celdas)
            {
                lv.Datos.TryGetValue(c.Clave, out var d);
                var p = d == null ? "" : string.Join(" · ", new[] { d.Partida?.Codigo, d.Elemento, d.Encabezado }.Where(x => !string.IsNullOrWhiteSpace(x)));
                foreach (var h in HandlesDe(lv, c))
                {
                    if (++n > 60000) break;
                    var f = c.Ficha(h);
                    if (!mapa.TryGetValue(h, out var l)) mapa[h] = l = new List<object>();
                    l.Add(new { c = c.Clave, p, e = Revision.Normalizar(f?.EstadoRevision) ?? "", r = c.Regla.Estado.ToString(), v = f?.Medida ?? f?.ValorExtraido });
                }
            }
            var objetos = JsonSerializer.Serialize(mapa);
            var firma = (objetos.GetHashCode() ^ (lv.Proyecto.Dwg ?? "").GetHashCode()).ToString("x");
            if (firma == desde) return JsonSerializer.Serialize(new { ok = true, igual = true, dwg = lv.Proyecto.Dwg ?? "", firma });
            return "{\"ok\":true,\"dwg\":" + JsonSerializer.Serialize(lv.Proyecto.Dwg ?? "") + ",\"firma\":\"" + firma + "\",\"libro\":" +
                   JsonSerializer.Serialize(SinError(() => lv.Wb.Name)) + ",\"objetos\":" + objetos + "}";
        }

        static string SinError(Func<string> f) { try { return f(); } catch { return ""; } }

        /// <summary>
        /// Marca el estado de revisión de los objetos en todas las celdas que los usan.
        /// origen "cad": cambio hecho en el dibujo; la medida actual queda como valor anterior y las celdas se vuelven a medir.
        /// Devuelve las celdas tocadas.
        /// </summary>
        public static List<string> Marcar(List<string> handles, string estado, string origen)
        {
            var lv = LibroActual() ?? throw new InvalidOperationException("No hay un libro abierto en Excel.");
            var pedidos = new HashSet<string>(handles.Where(h => !string.IsNullOrWhiteSpace(h)).Select(h => h.Trim()), StringComparer.OrdinalIgnoreCase);
            bool desdeCad = origen == "cad";
            var tocadas = new List<CeldaProyecto>();
            foreach (var c in lv.Proyecto.Celdas)
            {
                var hs = HandlesDe(lv, c);
                hs.IntersectWith(pedidos);
                if (hs.Count == 0) continue;
                foreach (var h in hs) c.Ficha(h, true).Marcar(estado, origen, desdeCad);
                tocadas.Add(c);
            }
            if (tocadas.Count == 0) return new List<string>();
            if (desdeCad) foreach (var c in tocadas) lv.Resultados.Remove(c.Clave);
            try { lv.Guardar(); } catch (Exception ex) { Registro.Log("marcar cambio: " + ex.Message); }
            Registro.Log("marcar cambio " + (Revision.Normalizar(estado) ?? "limpiar") + " (" + origen + "): " + pedidos.Count + " objeto(s), " + tocadas.Count + " celda(s)");
            try { Vmx.Panel?.Mostrar(); } catch { }
            // el dibujo cambió: se vuelve a medir para que la ficha tenga la medida nueva (y el valor anterior quede a la vista)
            if (desdeCad && LibroVmt.Cad.Conectado)
            {
                var datos = tocadas.Select(c => lv.Datos.TryGetValue(c.Clave, out var d) ? d : null).Where(d => d != null).ToList();
                if (datos.Count > 0) _ = Remedir(lv, datos);
            }
            return tocadas.Select(c => c.Clave).ToList();
        }

        static async Task Remedir(LibroVmt lv, List<DatoXl> datos)
        {
            try
            {
                await Task.Delay(300);   // deja que AutoCAD termine el comando antes de pedirle la medida
                await lv.Evaluar(datos, true, 60);
                try { Vmx.Panel?.Mostrar(); } catch { }
            }
            catch (Exception ex) { Registro.Log("remedir tras cambio en AutoCAD: " + ex.Message); }
        }

        /// <summary>Objetos aprobados que aún no se pasaron al Excel (para vmt_estado).</summary>
        public static object Aprobados(LibroVmt lv)
        {
            var l = lv.Proyecto.Celdas.SelectMany(c => (c.Objetos ?? new List<ObjetoVinculado>())
                        .Where(o => Revision.Normalizar(o.EstadoRevision) == Revision.Aprobado)
                        .Select(o => new { celda = c.Clave, handle = o.Handle, anterior = o.ValorAnterior, medida = o.Medida, fecha = o.FechaRevision }))
                     .ToList();
            return new { total = l.Count, celdas = l.Select(x => x.celda).Distinct().Count(), objetos = l.Take(50).ToList() };
        }
    }
}
