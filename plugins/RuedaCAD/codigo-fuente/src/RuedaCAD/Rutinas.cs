using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace RuedaCAD
{
    /// <summary>
    /// Localiza el .lsp que define un comando (defun c:NOMBRE ...) para cargarlo antes de ejecutarlo.
    /// Busca en las CarpetasRutinas de la configuración, en la ruta de soporte de AutoCAD y en las ubicaciones de confianza.
    /// </summary>
    internal static class Rutinas
    {
        private static readonly Regex Defun = new Regex(@"\(\s*defun\s+c:([^\s()]+)", RegexOptions.IgnoreCase | RegexOptions.Compiled);
        private static readonly Dictionary<string, (DateTime fecha, List<string> cmds)> archivos =
            new Dictionary<string, (DateTime, List<string>)>(StringComparer.OrdinalIgnoreCase);
        private static Dictionary<string, string> indice = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        private static DateTime ultimoEscaneo = DateTime.MinValue;
        private static string firmaCarpetas = "";
        private static readonly object sync = new object();   // el índice se crea también en segundo plano

        /// <summary>Nombre del comando LISP de un campo Comando: "CPL" o "(c:CPL)" -> CPL. Null si es un comando con _ . ' o una macro.</summary>
        public static string NombreComando(string comando)
        {
            string c = (comando ?? "").Trim();
            var m = Regex.Match(c, @"^\(\s*c:([^\s()]+)\s*\)$", RegexOptions.IgnoreCase);
            if (m.Success) return m.Groups[1].Value;
            if (Regex.IsMatch(c, @"^[A-Za-z0-9][A-Za-z0-9\-]*$")) return c;
            return null;
        }

        /// <summary>Carpetas donde buscar, sin repetir.</summary>
        public static List<string> Carpetas(IEnumerable<string> propias, IEnumerable<string> extra)
        {
            var res = new List<string>();
            foreach (var raw in (propias ?? Enumerable.Empty<string>()).Concat(extra ?? Enumerable.Empty<string>()))
            {
                if (string.IsNullOrWhiteSpace(raw)) continue;
                string d = Environment.ExpandEnvironmentVariables(raw.Trim().Trim('"'));
                bool sub = d.EndsWith("\\...") || d.EndsWith("/...");
                if (sub) d = d.Substring(0, d.Length - 4);
                d = d.TrimEnd('\\', '/');
                if (d.Length == 0) continue;
                string k = (sub ? "+" : "") + d;
                if (!res.Contains(k, StringComparer.OrdinalIgnoreCase)) res.Add(k);
            }
            return res;
        }

        /// <summary>Ruta del .lsp que define c:nombre, o null.</summary>
        public static string Buscar(string nombre, List<string> carpetas, bool forzar = false)
        {
            if (string.IsNullOrEmpty(nombre)) return null;
            lock (sync) return BuscarSinBloqueo(nombre, carpetas, forzar);
        }

        private static string BuscarSinBloqueo(string nombre, List<string> carpetas, bool forzar)
        {
            string firma = string.Join("|", carpetas);
            if (indice.TryGetValue(nombre, out string p) && File.Exists(p) && firma == firmaCarpetas) return p;
            // no estaba: volver a escanear (como mucho cada 3 s, salvo que cambien las carpetas)
            if (forzar || firma != firmaCarpetas || (DateTime.Now - ultimoEscaneo).TotalSeconds > 3)
            {
                EscanearSinBloqueo(carpetas);
                firmaCarpetas = firma;
                if (indice.TryGetValue(nombre, out p)) return p;
            }
            return null;
        }

        public static int Escanear(List<string> carpetas)
        {
            lock (sync)
            {
                int n = EscanearSinBloqueo(carpetas);
                firmaCarpetas = string.Join("|", carpetas);
                return n;
            }
        }

        private static int EscanearSinBloqueo(List<string> carpetas)
        {
            ultimoEscaneo = DateTime.Now;
            var nuevo = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var k in carpetas)
            {
                bool sub = k.StartsWith("+");
                string d = sub ? k.Substring(1) : k;
                IEnumerable<string> lsp;
                try
                {
                    if (!Directory.Exists(d)) continue;
                    lsp = Directory.EnumerateFiles(d, "*.lsp", sub ? SearchOption.AllDirectories : SearchOption.TopDirectoryOnly);
                }
                catch { continue; }
                int n = 0;
                foreach (var f in lsp)
                {
                    if (++n > 2000) break;
                    foreach (var c in Comandos(f))
                        if (!nuevo.ContainsKey(c)) nuevo[c] = f;   // la primera carpeta de la lista gana
                }
            }
            indice = nuevo;
            return nuevo.Count;
        }

        private static List<string> Comandos(string archivo)
        {
            try
            {
                var fi = new FileInfo(archivo);
                if (fi.Length > 5_000_000) return new List<string>();
                if (archivos.TryGetValue(archivo, out var e) && e.fecha == fi.LastWriteTimeUtc) return e.cmds;
                string txt = File.ReadAllText(archivo, Encoding.Default);
                var cmds = Defun.Matches(txt).Cast<Match>().Select(m => m.Groups[1].Value).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
                archivos[archivo] = (fi.LastWriteTimeUtc, cmds);
                return cmds;
            }
            catch { return new List<string>(); }
        }

        public static int Total => indice.Count;

        /// <summary>Expresión LISP que carga el archivo (rutas con /).</summary>
        public static string ExprCargar(string ruta) =>
            "(load \"" + ruta.Replace("\\", "/").Replace("\"", "\\\"") + "\")";
    }
}
