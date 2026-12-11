using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

namespace RuedaCAD
{
    /// <summary>
    /// Convierte el RuedaComandos.cfg de la versión LISP (RuedaComandos.lsp) a la configuración de RuedaCAD.
    /// Formato: ((OPCIONES (RADIO_INT . 45) ...) (RUEDAS ("Principal" ("Linea" . "_LINE") ...) ...))
    /// </summary>
    internal static class ImportarLisp
    {
        private sealed class Par { public object A, D; }   // par punteado (a . d)

        public static Config Convertir(string ruta, Config baseCfg, out int nRuedas, out int nSectores)
        {
            var sb = new StringBuilder();
            foreach (var l in File.ReadAllLines(ruta, Encoding.Default))
                if (!l.TrimStart().StartsWith(";")) sb.AppendLine(l);
            int i = 0;
            var dato = Leer(sb.ToString(), ref i) as List<object>;
            if (dato == null) throw new FormatException("El archivo no tiene el formato de RuedaComandos.cfg.");

            var opciones = new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase);
            List<object> ruedas = null;
            foreach (var bloque in dato.OfType<List<object>>())
            {
                string clave = (bloque.FirstOrDefault() as string) ?? "";
                if (clave.Equals("OPCIONES", StringComparison.OrdinalIgnoreCase))
                {
                    foreach (var p in bloque.Skip(1).OfType<Par>()) if (p.A is string k) opciones[k] = p.D;
                    // (HORARIO . nil) se escribe como (HORARIO)
                    foreach (var l in bloque.Skip(1).OfType<List<object>>()) if (l.Count == 1 && l[0] is string k1) opciones[k1] = "nil";
                }
                if (clave.Equals("RUEDAS", StringComparison.OrdinalIgnoreCase)) ruedas = bloque.Skip(1).ToList();
            }
            if (ruedas == null) throw new FormatException("No se encontró la lista RUEDAS en el archivo.");

            var c = Config.Desde(baseCfg.ToJson());   // copia
            double ang = Num(opciones, "ANG_INI", 90);
            bool horario = !opciones.TryGetValue("HORARIO", out object h) || (h is string hs ? !hs.Equals("nil", StringComparison.OrdinalIgnoreCase) : h != null);
            if (opciones.ContainsKey("RADIO_INT")) c.RadioInterior = Math.Max(40, Num(opciones, "RADIO_INT", 45) + 10);
            if (opciones.ContainsKey("RADIO_EXT")) c.RadioExterior = Math.Max(c.RadioInterior + 70, Num(opciones, "RADIO_EXT", 130) + 20);

            c.Ruedas.Clear();
            nSectores = 0;
            foreach (var r in ruedas.OfType<List<object>>())
            {
                // en LISP, ("Nombre" ("A" . "B") ...) se lee como lista; ("Nombre" . (...)) es lo mismo
                if (r.Count == 0 || !(r[0] is LispStr nombre)) continue;
                var rueda = new Rueda { Nombre = nombre.V, AnguloInicial = ang, Horario = horario };
                foreach (var p in r.Skip(1).OfType<Par>())
                {
                    string et = (p.A as LispStr)?.V ?? "";
                    string cmd = (p.D as LispStr)?.V ?? "";
                    var s = new Sector { Etiqueta = et };
                    if (cmd.StartsWith(">")) { s.Rueda = cmd.Substring(1).Trim(); s.Icono = "mas"; }
                    else { s.Comando = cmd; s.Icono = Adivinar.Icono(cmd); }
                    rueda.Sectores.Add(s);
                    nSectores++;
                }
                // más de 8 sectores: los siguientes pasan al segundo anillo
                if (rueda.Sectores.Count > 10)
                    for (int k = 8; k < rueda.Sectores.Count; k++) rueda.Sectores[k].Anillo = 2;
                c.Ruedas.Add(rueda);
            }
            if (c.Ruedas.Count == 0) throw new FormatException("El archivo no contiene ruedas.");
            nRuedas = c.Ruedas.Count;
            c.RuedaPrincipal = c.Ruedas[0].Nombre;
            // los contextos que apuntan a ruedas inexistentes se quitan
            c.Contextos = c.Contextos.Where(x => c.Buscar(x.Rueda) != null).ToList();
            return c;
        }

        private sealed class LispStr { public string V; }

        private static double Num(Dictionary<string, object> d, string k, double def)
        {
            if (!d.TryGetValue(k, out object v) || !(v is string s)) return def;
            return double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out double x) ? x : def;
        }

        private static void Ws(string s, ref int i) { while (i < s.Length && char.IsWhiteSpace(s[i])) i++; }

        private static object Leer(string s, ref int i)
        {
            Ws(s, ref i);
            if (i >= s.Length) return null;
            char c = s[i];
            if (c == '(')
            {
                i++;
                var l = new List<object>();
                while (true)
                {
                    Ws(s, ref i);
                    if (i >= s.Length) throw new FormatException("Paréntesis sin cerrar.");
                    if (s[i] == ')') { i++; break; }
                    if (s[i] == '.' && i + 1 < s.Length && char.IsWhiteSpace(s[i + 1]))
                    {
                        i++;
                        object d = Leer(s, ref i);
                        Ws(s, ref i);
                        if (i < s.Length && s[i] == ')') i++;
                        if (l.Count == 1) return new Par { A = l[0], D = d };
                        // (a b . c): poco habitual, se agrega al final
                        l.Add(d);
                        return l;
                    }
                    l.Add(Leer(s, ref i));
                }
                return l;
            }
            if (c == '"')
            {
                i++;
                var sb = new StringBuilder();
                while (i < s.Length && s[i] != '"')
                {
                    if (s[i] == '\\' && i + 1 < s.Length)
                    {
                        i++;
                        char e = s[i];
                        sb.Append(e == 'n' ? '\n' : e == 't' ? '\t' : e);
                    }
                    else sb.Append(s[i]);
                    i++;
                }
                i++;
                return new LispStr { V = sb.ToString() };
            }
            int st = i;
            while (i < s.Length && !char.IsWhiteSpace(s[i]) && s[i] != '(' && s[i] != ')') i++;
            string tok = s.Substring(st, i - st);
            if (tok == "'") return Leer(s, ref i);
            return tok;   // símbolo o número (como texto)
        }
    }
}
