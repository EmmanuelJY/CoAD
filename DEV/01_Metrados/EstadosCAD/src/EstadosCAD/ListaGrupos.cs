using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace EstadosCAD
{
    /// <summary>Una fila de una lista de grupos principales importada desde texto o CSV.</summary>
    public sealed class FilaGrupo
    {
        public string Nombre;
        public string Descripcion = "";
        public int Modo = 3;          // 3 = To Do / Process / Complete, 2 = To Do / Completed
        public bool Cerrado;
    }

    /// <summary>
    /// Lee listas de grupos. Formato: una fila por grupo, columnas separadas por ';' o tabulador
    /// (opcionalmente ','): Nombre;Descripcion;Modo;Estado. Solo el nombre es obligatorio.
    /// Se ignoran filas vacías, las que empiezan con '#' y una cabecera (Nombre/Grupo/Name).
    /// </summary>
    public static class ListaGrupos
    {
        public static List<FilaGrupo> Leer(string texto)
        {
            var res = new List<FilaGrupo>();
            if (string.IsNullOrWhiteSpace(texto)) return res;
            var lineas = texto.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
            char sep = DetectarSeparador(lineas);
            var vistos = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            bool primera = true;
            foreach (var l0 in lineas)
            {
                var l = l0.Trim().TrimStart('﻿');
                if (l.Length == 0 || l.StartsWith("#")) continue;
                var c = Partir(l, sep);
                for (int i = 0; i < c.Count; i++) c[i] = c[i].Trim();
                if (primera)
                {
                    primera = false;
                    var h = c[0].ToLowerInvariant();
                    if (h == "nombre" || h == "grupo" || h == "name" || h == "group" || h == "grupo principal") continue;
                }
                if (c[0].Length == 0) continue;
                var f = new FilaGrupo { Nombre = Limpiar(c[0]) };
                if (c.Count > 1) f.Descripcion = c[1];
                if (c.Count > 2) f.Modo = c[2].Trim() == "2" || c[2].Trim().StartsWith("2") ? 2 : 3;
                if (c.Count > 3)
                {
                    var e = c[3].ToLowerInvariant();
                    f.Cerrado = e.StartsWith("cerr") || e.StartsWith("clos") || e.StartsWith("termin") || e == "1" || e == "si" || e == "sí";
                }
                if (f.Nombre.Length == 0 || !vistos.Add(f.Nombre)) continue;
                res.Add(f);
            }
            return res;
        }

        public static List<FilaGrupo> LeerArchivo(string ruta) => Leer(LeerTexto(ruta));

        /// <summary>UTF-8 (con o sin BOM); si no es UTF-8 válido, Latin-1 (CSV de Excel en Windows en español).</summary>
        public static string LeerTexto(string ruta)
        {
            var b = File.ReadAllBytes(ruta);
            try { return new UTF8Encoding(false, true).GetString(b); }
            catch (DecoderFallbackException) { return Encoding.Latin1.GetString(b); }
        }

        /// <summary>Nombres válidos como texto de Xrecord: sin saltos de línea ni caracteres de control.</summary>
        public static string Limpiar(string s)
        {
            if (s == null) return "";
            var sb = new StringBuilder(s.Length);
            foreach (var ch in s) if (!char.IsControl(ch)) sb.Append(ch);
            var r = sb.ToString().Trim();
            if (r.Length > 2 && r[0] == '"' && r[r.Length - 1] == '"') r = r.Substring(1, r.Length - 2).Replace("\"\"", "\"").Trim();
            return r.Length > 250 ? r.Substring(0, 250) : r;
        }

        static char DetectarSeparador(string[] lineas)
        {
            int pc = 0, tab = 0, coma = 0;
            foreach (var l in lineas)
            {
                foreach (var ch in l) { if (ch == ';') pc++; else if (ch == '\t') tab++; else if (ch == ',') coma++; }
            }
            if (pc > 0 && pc >= tab) return ';';
            if (tab > 0) return '\t';
            // la coma solo cuenta como separador si casi todas las filas tienen alguna
            int conComa = 0, total = 0;
            foreach (var l in lineas) { if (l.Trim().Length == 0) continue; total++; if (l.Contains(",")) conComa++; }
            return total > 1 && conComa == total && coma > 0 ? ',' : '\0';
        }

        static List<string> Partir(string l, char sep)
        {
            var r = new List<string>();
            if (sep == '\0') { r.Add(l); return r; }
            var sb = new StringBuilder();
            bool comillas = false;
            for (int i = 0; i < l.Length; i++)
            {
                char ch = l[i];
                if (ch == '"') { if (comillas && i + 1 < l.Length && l[i + 1] == '"') { sb.Append('"'); i++; } else comillas = !comillas; }
                else if (ch == sep && !comillas) { r.Add(sb.ToString()); sb.Clear(); }
                else sb.Append(ch);
            }
            r.Add(sb.ToString());
            return r;
        }
    }
}
