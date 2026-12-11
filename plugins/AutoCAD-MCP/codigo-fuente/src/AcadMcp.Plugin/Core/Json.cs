using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace AcadMcp.Core
{
    /// <summary>
    /// JSON mínimo sin dependencias externas (así el plugin carga igual en .NET Framework 4.8 y .NET 8/10
    /// sin conflictos de versiones con las DLL que trae AutoCAD).
    /// Objetos -> Dictionary&lt;string, object&gt;, arreglos -> List&lt;object&gt;, números -> long o double.
    /// </summary>
    public static class Json
    {
        // ---------------------------------------------------------------- Serializar
        public static string Serialize(object value)
        {
            var sb = new StringBuilder(256);
            Write(sb, value);
            return sb.ToString();
        }

        private static void Write(StringBuilder sb, object v)
        {
            switch (v)
            {
                case null: sb.Append("null"); return;
                case string s: WriteString(sb, s); return;
                case bool b: sb.Append(b ? "true" : "false"); return;
                case double d: WriteDouble(sb, d); return;
                case float f: WriteDouble(sb, f); return;
                case decimal m: sb.Append(m.ToString(CultureInfo.InvariantCulture)); return;
                case int i: sb.Append(i.ToString(CultureInfo.InvariantCulture)); return;
                case long l: sb.Append(l.ToString(CultureInfo.InvariantCulture)); return;
                case short sh: sb.Append(sh.ToString(CultureInfo.InvariantCulture)); return;
                case uint ui: sb.Append(ui.ToString(CultureInfo.InvariantCulture)); return;
                case ulong ul: sb.Append(ul.ToString(CultureInfo.InvariantCulture)); return;
                case byte by: sb.Append(by.ToString(CultureInfo.InvariantCulture)); return;
                case Enum e: WriteString(sb, e.ToString()); return;
                case RawJson raw: sb.Append(raw.Text); return;
                case IDictionary<string, object> dict:
                    {
                        sb.Append('{');
                        bool first = true;
                        foreach (var kv in dict)
                        {
                            if (!first) sb.Append(',');
                            first = false;
                            WriteString(sb, kv.Key);
                            sb.Append(':');
                            Write(sb, kv.Value);
                        }
                        sb.Append('}');
                        return;
                    }
                case IDictionary dict2:
                    {
                        sb.Append('{');
                        bool first = true;
                        foreach (DictionaryEntry kv in dict2)
                        {
                            if (!first) sb.Append(',');
                            first = false;
                            WriteString(sb, Convert.ToString(kv.Key, CultureInfo.InvariantCulture));
                            sb.Append(':');
                            Write(sb, kv.Value);
                        }
                        sb.Append('}');
                        return;
                    }
                case IEnumerable list:
                    {
                        sb.Append('[');
                        bool first = true;
                        foreach (var item in list)
                        {
                            if (!first) sb.Append(',');
                            first = false;
                            Write(sb, item);
                        }
                        sb.Append(']');
                        return;
                    }
                default:
                    WriteString(sb, Convert.ToString(v, CultureInfo.InvariantCulture));
                    return;
            }
        }

        private static void WriteDouble(StringBuilder sb, double d)
        {
            if (double.IsNaN(d) || double.IsInfinity(d)) { sb.Append("null"); return; }
            // Redondeo a 9 decimales: suficiente para planos y ahorra texto.
            double r = Math.Round(d, 9);
            if (r == Math.Floor(r) && Math.Abs(r) < 1e15)
                sb.Append(((long)r).ToString(CultureInfo.InvariantCulture));
            else
                sb.Append(r.ToString("R", CultureInfo.InvariantCulture));
        }

        private static void WriteString(StringBuilder sb, string s)
        {
            sb.Append('"');
            foreach (char c in s)
            {
                switch (c)
                {
                    case '"': sb.Append("\\\""); break;
                    case '\\': sb.Append("\\\\"); break;
                    case '\n': sb.Append("\\n"); break;
                    case '\r': sb.Append("\\r"); break;
                    case '\t': sb.Append("\\t"); break;
                    case '\b': sb.Append("\\b"); break;
                    case '\f': sb.Append("\\f"); break;
                    default:
                        if (c < 0x20 || c == (char)0x2028 || c == (char)0x2029)
                            sb.Append("\\u").Append(((int)c).ToString("x4"));
                        else
                            sb.Append(c);
                        break;
                }
            }
            sb.Append('"');
        }

        // ---------------------------------------------------------------- Parsear
        public static object Parse(string text)
        {
            if (text == null) throw new ArgumentNullException(nameof(text));
            int pos = 0;
            SkipWs(text, ref pos);
            object v = ParseValue(text, ref pos);
            SkipWs(text, ref pos);
            if (pos != text.Length) throw new FormatException("JSON: texto sobrante en la posición " + pos);
            return v;
        }

        private static void SkipWs(string t, ref int p)
        {
            while (p < t.Length && (t[p] == ' ' || t[p] == '\t' || t[p] == '\n' || t[p] == '\r' || t[p] == '﻿')) p++;
        }

        private static object ParseValue(string t, ref int p)
        {
            if (p >= t.Length) throw new FormatException("JSON: fin inesperado");
            char c = t[p];
            if (c == '{') return ParseObject(t, ref p);
            if (c == '[') return ParseArray(t, ref p);
            if (c == '"') return ParseString(t, ref p);
            if (c == 't' && Match(t, p, "true")) { p += 4; return true; }
            if (c == 'f' && Match(t, p, "false")) { p += 5; return false; }
            if (c == 'n' && Match(t, p, "null")) { p += 4; return null; }
            if (c == '-' || (c >= '0' && c <= '9')) return ParseNumber(t, ref p);
            throw new FormatException("JSON: carácter inesperado '" + c + "' en " + p);
        }

        private static bool Match(string t, int p, string word) =>
            string.CompareOrdinal(t, p, word, 0, word.Length) == 0;

        private static Dictionary<string, object> ParseObject(string t, ref int p)
        {
            var d = new Dictionary<string, object>(StringComparer.Ordinal);
            p++; // {
            SkipWs(t, ref p);
            if (p < t.Length && t[p] == '}') { p++; return d; }
            while (true)
            {
                SkipWs(t, ref p);
                if (p >= t.Length || t[p] != '"') throw new FormatException("JSON: se esperaba una clave en " + p);
                string key = ParseString(t, ref p);
                SkipWs(t, ref p);
                if (p >= t.Length || t[p] != ':') throw new FormatException("JSON: se esperaba ':' en " + p);
                p++;
                SkipWs(t, ref p);
                d[key] = ParseValue(t, ref p);
                SkipWs(t, ref p);
                if (p >= t.Length) throw new FormatException("JSON: objeto sin cerrar");
                if (t[p] == ',') { p++; continue; }
                if (t[p] == '}') { p++; return d; }
                throw new FormatException("JSON: se esperaba ',' o '}' en " + p);
            }
        }

        private static List<object> ParseArray(string t, ref int p)
        {
            var list = new List<object>();
            p++; // [
            SkipWs(t, ref p);
            if (p < t.Length && t[p] == ']') { p++; return list; }
            while (true)
            {
                SkipWs(t, ref p);
                list.Add(ParseValue(t, ref p));
                SkipWs(t, ref p);
                if (p >= t.Length) throw new FormatException("JSON: arreglo sin cerrar");
                if (t[p] == ',') { p++; continue; }
                if (t[p] == ']') { p++; return list; }
                throw new FormatException("JSON: se esperaba ',' o ']' en " + p);
            }
        }

        private static string ParseString(string t, ref int p)
        {
            p++; // "
            var sb = new StringBuilder();
            while (p < t.Length)
            {
                char c = t[p++];
                if (c == '"') return sb.ToString();
                if (c != '\\') { sb.Append(c); continue; }
                if (p >= t.Length) break;
                char e = t[p++];
                switch (e)
                {
                    case '"': sb.Append('"'); break;
                    case '\\': sb.Append('\\'); break;
                    case '/': sb.Append('/'); break;
                    case 'b': sb.Append('\b'); break;
                    case 'f': sb.Append('\f'); break;
                    case 'n': sb.Append('\n'); break;
                    case 'r': sb.Append('\r'); break;
                    case 't': sb.Append('\t'); break;
                    case 'u':
                        if (p + 4 > t.Length) throw new FormatException("JSON: escape \\u incompleto");
                        sb.Append((char)int.Parse(t.Substring(p, 4), NumberStyles.HexNumber, CultureInfo.InvariantCulture));
                        p += 4;
                        break;
                    default: throw new FormatException("JSON: escape inválido \\" + e);
                }
            }
            throw new FormatException("JSON: cadena sin cerrar");
        }

        private static object ParseNumber(string t, ref int p)
        {
            int start = p;
            if (t[p] == '-') p++;
            while (p < t.Length && char.IsDigit(t[p])) p++;
            bool isFloat = false;
            if (p < t.Length && t[p] == '.') { isFloat = true; p++; while (p < t.Length && char.IsDigit(t[p])) p++; }
            if (p < t.Length && (t[p] == 'e' || t[p] == 'E'))
            {
                isFloat = true; p++;
                if (p < t.Length && (t[p] == '+' || t[p] == '-')) p++;
                while (p < t.Length && char.IsDigit(t[p])) p++;
            }
            string s = t.Substring(start, p - start);
            if (!isFloat && long.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out long l)) return l;
            return double.Parse(s, NumberStyles.Float, CultureInfo.InvariantCulture);
        }
    }

    /// <summary>Fragmento JSON ya serializado que se inserta tal cual.</summary>
    public sealed class RawJson
    {
        public RawJson(string text) { Text = text; }
        public string Text { get; }
    }

    /// <summary>Lectura cómoda y tolerante de argumentos de herramientas.</summary>
    public static class Args
    {
        public static bool Has(IDictionary<string, object> a, string k) => a != null && a.ContainsKey(k) && a[k] != null;

        public static object Get(IDictionary<string, object> a, string k) =>
            a != null && a.TryGetValue(k, out var v) ? v : null;

        public static string Str(IDictionary<string, object> a, string k, string def = null)
        {
            var v = Get(a, k);
            return v == null ? def : Convert.ToString(v, CultureInfo.InvariantCulture);
        }

        public static double Dbl(IDictionary<string, object> a, string k, double def = 0) => ToDouble(Get(a, k), def);

        public static int Int(IDictionary<string, object> a, string k, int def = 0)
        {
            var v = Get(a, k);
            if (v == null) return def;
            return (int)Math.Round(ToDouble(v, def));
        }

        public static bool Bool(IDictionary<string, object> a, string k, bool def = false)
        {
            var v = Get(a, k);
            if (v == null) return def;
            if (v is bool b) return b;
            if (v is string s)
            {
                s = s.Trim().ToLowerInvariant();
                return s == "true" || s == "1" || s == "yes" || s == "si" || s == "sí";
            }
            return ToDouble(v, 0) != 0;
        }

        public static List<object> List(IDictionary<string, object> a, string k)
        {
            var v = Get(a, k);
            if (v == null) return null;
            if (v is List<object> l) return l;
            return new List<object> { v }; // un valor suelto se trata como lista de uno
        }

        public static List<string> StrList(IDictionary<string, object> a, string k)
        {
            var l = List(a, k);
            if (l == null) return null;
            var r = new List<string>();
            foreach (var o in l)
            {
                if (o == null) continue;
                // admite "A,B,C" además de ["A","B","C"]
                foreach (var part in Convert.ToString(o, CultureInfo.InvariantCulture).Split(','))
                {
                    var s = part.Trim();
                    if (s.Length > 0) r.Add(s);
                }
            }
            return r;
        }

        public static Dictionary<string, object> Dict(IDictionary<string, object> a, string k) =>
            Get(a, k) as Dictionary<string, object>;

        public static double[] Point(object v)
        {
            if (v is List<object> l && l.Count >= 2)
                return new[] { ToDouble(l[0], 0), ToDouble(l[1], 0), l.Count > 2 ? ToDouble(l[2], 0) : 0 };
            if (v is Dictionary<string, object> d && d.ContainsKey("x") && d.ContainsKey("y"))
                return new[] { ToDouble(d["x"], 0), ToDouble(d["y"], 0), d.ContainsKey("z") ? ToDouble(d["z"], 0) : 0 };
            if (v is string s)
            {
                var parts = s.Split(',');
                if (parts.Length >= 2)
                    return new[] { ToDouble(parts[0], 0), ToDouble(parts[1], 0), parts.Length > 2 ? ToDouble(parts[2], 0) : 0 };
            }
            return null;
        }

        public static double[] Point(IDictionary<string, object> a, string k) => Point(Get(a, k));

        public static double ToDouble(object v, double def)
        {
            switch (v)
            {
                case null: return def;
                case double d: return d;
                case long l: return l;
                case int i: return i;
                case float f: return f;
                case decimal m: return (double)m;
                case short s: return s;
                case bool b: return b ? 1 : 0;
                case string str:
                    return double.TryParse(str.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out var r) ? r : def;
                default:
                    try { return Convert.ToDouble(v, CultureInfo.InvariantCulture); } catch { return def; }
            }
        }
    }
}
