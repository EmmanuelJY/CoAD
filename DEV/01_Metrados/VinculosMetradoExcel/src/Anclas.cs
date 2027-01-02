// Anclas: cada regla, nota y avance tiene un nombre oculto del libro ("_VMT_xxxxxxxx") que apunta a su celda.
// Excel actualiza esos nombres solo cuando se insertan o borran filas y columnas, se cortan y pegan celdas o se
// renombra la hoja. Al reanclar se leen los nombres y se cambian las claves para que todo siga a su celda.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using VinculosMetrado;
using Excel = Microsoft.Office.Interop.Excel;

namespace VinculosMetradoExcel
{
    public static class Anclas
    {
        public const string Prefijo = "_VMT_";
        public const string Regla = "regla", Nota = "nota", Avance = "avance", Revision = "revision";

        static readonly Regex ReClave = new Regex(@"^(.+)!\$?([A-Za-z]{1,3})\$?(\d+)(?:\.(\d+))?$");
        static readonly Regex ReRefiere = new Regex(@"^=\s*(?:'((?:[^']|'')+)'|([^'!]+))!\$?([A-Za-z]{1,3})\$?(\d+)$");

        /// <summary>Hoja, fila y columna a las que debe apuntar el ancla de un elemento.</summary>
        static bool Destino(string tipo, string clave, out string hoja, out int fila, out int col, out string resto)
        {
            hoja = null; fila = col = 0; resto = "";
            if (tipo == Avance)
            {
                // "Hoja|código|filaIni": se ancla a la columna A de la fila inicial de la partida
                var p = clave.Split('|');
                if (p.Length < 3 || !int.TryParse(p[p.Length - 1], out fila)) return false;
                hoja = string.Join("|", p.Take(p.Length - 2));
                resto = p[p.Length - 2];
                col = 1;
                return true;
            }
            var m = ReClave.Match(clave);
            if (!m.Success) return false;
            hoja = m.Groups[1].Value.Trim('\'');
            RefXl.Parse(m.Groups[2].Value + m.Groups[3].Value, out fila, out col);
            resto = m.Groups[4].Success ? "." + m.Groups[4].Value : "";
            return true;
        }

        static string Componer(string tipo, string hoja, int fila, int col, string resto) =>
            tipo == Avance ? hoja + "|" + resto + "|" + fila : hoja + "!" + RefXl.Letras(col) + fila + resto;

        static IEnumerable<(string tipo, string clave)> Deseadas(LibroVmt lv)
        {
            foreach (var c in lv.Proyecto.Celdas) yield return (Regla, c.Clave);
            foreach (var k in lv.Internos.Notas.Keys) yield return (Nota, k);
            foreach (var k in lv.Internos.Avance.Keys) yield return (Avance, k);
        }

        /// <summary>Celdas de los grupos de revisión que necesitan ancla propia: las que ya tienen regla o nota siguen a la de estas.</summary>
        static IEnumerable<(string tipo, string clave)> DeRevision(LibroVmt lv)
        {
            var vistas = new HashSet<string>(lv.Proyecto.Celdas.Select(c => VentanaRevision.ClaveBase(c.Clave)).Concat(lv.Internos.Notas.Keys.Select(VentanaRevision.ClaveBase)), StringComparer.OrdinalIgnoreCase);
            foreach (var g in lv.Internos.GruposRevision)
                foreach (var it in g.Items)
                    if (vistas.Add(it.Id ?? "")) yield return (Revision, it.Id ?? "");
        }

        /// <summary>Crea las anclas que faltan y borra las de elementos que ya no existen. Devuelve si cambió algo.</summary>
        public static bool Sincronizar(LibroVmt lv) =>
            Sincronizar(lv, lv.Internos.Anclas, Deseadas(lv).ToList()) | Sincronizar(lv, lv.Internos.AnclasRevision, DeRevision(lv).ToList());

        static bool Sincronizar(LibroVmt lv, Dictionary<string, AnclaVmt> an, List<(string tipo, string clave)> lista)
        {
            var porClave = new Dictionary<(string, string), string>();
            foreach (var kv in an) porClave[(kv.Value.Tipo, kv.Value.Clave.ToUpperInvariant())] = kv.Key;
            var deseadas = new HashSet<(string, string)>(lista.Select(x => (x.tipo, x.clave.ToUpperInvariant())));
            bool cambio = false;

            foreach (var kv in an.ToList())
            {
                if (deseadas.Contains((kv.Value.Tipo, kv.Value.Clave.ToUpperInvariant()))) continue;
                Borrar(lv.Wb, kv.Key);
                an.Remove(kv.Key);
                cambio = true;
            }
            foreach (var (tipo, clave) in lista)
            {
                if (porClave.ContainsKey((tipo, clave.ToUpperInvariant()))) continue;
                if (!Destino(tipo, clave, out var hoja, out int fila, out int col, out _)) continue;
                var id = Prefijo + Guid.NewGuid().ToString("N").Substring(0, 10);
                try
                {
                    lv.Wb.Names.Add(id, "='" + hoja.Replace("'", "''") + "'!$" + RefXl.Letras(col) + "$" + fila, false);
                    an[id] = new AnclaVmt { Tipo = tipo, Clave = clave };
                    porClave[(tipo, clave.ToUpperInvariant())] = id;
                    cambio = true;
                }
                catch (Exception ex) { Registro.Log("anclar " + clave + ": " + ex.Message); }
            }
            return cambio;
        }

        /// <summary>¿Hay elementos sin ancla?</summary>
        public static bool Faltan(LibroVmt lv)
        {
            bool Falta(Dictionary<string, AnclaVmt> an, IEnumerable<(string tipo, string clave)> lista)
            {
                var hay = new HashSet<(string, string)>(an.Values.Select(a => (a.Tipo, a.Clave.ToUpperInvariant())));
                return lista.Any(x => !hay.Contains((x.tipo, x.clave.ToUpperInvariant())) && Destino(x.tipo, x.clave, out _, out _, out _, out _));
            }
            return Falta(lv.Internos.Anclas, Deseadas(lv)) || Falta(lv.Internos.AnclasRevision, DeRevision(lv));
        }

        static void Borrar(Excel.Workbook wb, string id)
        {
            try { wb.Names.Item(id).Delete(); } catch { }
        }

        /// <summary>
        /// Lee dónde están ahora las anclas y mueve las claves de reglas, notas y avance. Si la hoja analizada cambió de nombre,
        /// la sigue. Devuelve cuántos elementos cambiaron de celda; los que apuntan a una celda borrada quedan en <paramref name="perdidos"/>.
        /// </summary>
        public static int Reanclar(LibroVmt lv, List<string> perdidos = null)
        {
            if (!lv.Internos.HayAnclas) return 0;
            // primero se leen todas: si Excel deja de atender a la mitad, no queda nada a medio mover ni se dan por borradas
            var leidas = new List<(Dictionary<string, AnclaVmt> an, string id, AnclaVmt a, string refiere)>();
            foreach (var an in new[] { lv.Internos.Anclas, lv.Internos.AnclasRevision })
                foreach (var kv in an)
                {
                    string x = null;
                    try { x = lv.Wb.Names.Item(kv.Key).RefersTo as string ?? ""; }
                    catch (System.Runtime.InteropServices.COMException ex) when (Vmx.Ocupado(ex)) { throw; }
                    catch { }                                    // el usuario borró el nombre: se vuelve a crear al guardar
                    leidas.Add((an, kv.Key, kv.Value, x));
                }
            var celdas = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);     // celda (sin .1, .2…) → dónde está ahora
            var borradas = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var mapa = new Dictionary<string, Dictionary<string, string>>
            {
                [Regla] = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase),
                [Nota] = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase),
                [Avance] = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase),
                [Revision] = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase),
            };
            string hojaNueva = null;
            foreach (var (an, id, a, refiere) in leidas)
            {
                if (refiere == null) { an.Remove(id); continue; }
                if (string.IsNullOrEmpty(refiere)) continue;
                var m = ReRefiere.Match(refiere);
                if (!m.Success)
                {
                    if (refiere.Contains("#REF!") || refiere.Contains("#¡REF!"))
                    {
                        if (a.Tipo != Avance) borradas.Add(VentanaRevision.ClaveBase(a.Clave));
                        if (a.Tipo != Revision) perdidos?.Add(a.Clave);
                        Borrar(lv.Wb, id);
                        an.Remove(id);
                    }
                    continue;
                }
                var hoja = m.Groups[1].Success ? m.Groups[1].Value.Replace("''", "'") : m.Groups[2].Value;
                RefXl.Parse(m.Groups[3].Value + m.Groups[4].Value, out int fila, out int col);
                if (!Destino(a.Tipo, a.Clave, out var hojaAntes, out _, out _, out var resto)) continue;
                var nueva = Componer(a.Tipo, hoja, fila, col, resto);
                if (string.Equals(nueva, a.Clave, StringComparison.OrdinalIgnoreCase)) continue;
                mapa[a.Tipo][a.Clave] = nueva;
                if (a.Tipo != Avance) celdas[VentanaRevision.ClaveBase(a.Clave)] = VentanaRevision.ClaveBase(nueva);
                if (!string.Equals(hoja, hojaAntes, StringComparison.OrdinalIgnoreCase) && !lv.HojaExiste(hojaAntes) &&
                    (string.Equals(hojaAntes, lv.Hoja, StringComparison.OrdinalIgnoreCase) || string.Equals(hojaAntes, lv.Proyecto.Hoja, StringComparison.OrdinalIgnoreCase)))
                    hojaNueva = hoja;
                a.Clave = nueva;
            }
            int nRev = MotorRevision.Mover(lv.Internos.GruposRevision, celdas, borradas);
            int n = mapa.Values.Sum(x => x.Count);
            if (n == 0) return nRev;

            foreach (var c in lv.Proyecto.Celdas)
                if (mapa[Regla].TryGetValue(c.Clave, out var k)) c.Clave = k;
            var res = lv.Resultados.ToList();
            lv.Resultados.Clear();
            foreach (var kv in res)
            {
                var k = mapa[Regla].TryGetValue(kv.Key, out var k2) ? k2 : kv.Key;
                kv.Value.Clave = k;
                lv.Resultados[k] = kv.Value;
            }
            lv.Internos.Notas = Remapear(lv.Internos.Notas, mapa[Nota]);
            lv.Internos.Avance = Remapear(lv.Internos.Avance, mapa[Avance]);
            if (hojaNueva != null)
            {
                Registro.Log("la hoja " + lv.Proyecto.Hoja + " ahora se llama " + hojaNueva);
                lv.Proyecto.Hoja = hojaNueva;
                foreach (var g in lv.Internos.GruposRevision) if (!lv.HojaExiste(g.Hoja)) g.Hoja = hojaNueva;
                if (!string.IsNullOrEmpty(lv.Hoja)) lv.Hoja = hojaNueva;
            }
            return n;
        }

        static Dictionary<string, T> Remapear<T>(Dictionary<string, T> d, Dictionary<string, string> mapa)
        {
            if (mapa.Count == 0) return d;
            var r = new Dictionary<string, T>(StringComparer.OrdinalIgnoreCase);
            foreach (var kv in d) r[mapa.TryGetValue(kv.Key, out var k) ? k : kv.Key] = kv.Value;
            return r;
        }
    }
}
