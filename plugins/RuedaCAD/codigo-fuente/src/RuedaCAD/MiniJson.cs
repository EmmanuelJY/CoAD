using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace RuedaCAD
{
    /// <summary>
    /// Lector JSON tolerante: admite comentarios // y /* */ y comas sobrantes al final.
    /// Objetos -> Dictionary(string, object) sin distinguir mayúsculas; arrays -> List(object);
    /// números -> double; true/false -> bool; null -> null.
    /// </summary>
    internal sealed class MiniJson
    {
        private readonly string s;
        private int i;

        private MiniJson(string text) { s = text ?? ""; }

        public static object Parse(string text)
        {
            var p = new MiniJson(text);
            p.Ws();
            var v = p.Value();
            p.Ws();
            if (p.i < p.s.Length) throw p.Err("texto sobrante después del final");
            return v;
        }

        private Exception Err(string msg)
        {
            int line = 1, col = 1;
            for (int k = 0; k < i && k < s.Length; k++) { if (s[k] == '\n') { line++; col = 1; } else col++; }
            return new FormatException("JSON, línea " + line + ", columna " + col + ": " + msg);
        }

        private void Ws()
        {
            while (i < s.Length)
            {
                char c = s[i];
                if (char.IsWhiteSpace(c) || c == '﻿') { i++; continue; }
                if (c == '/' && i + 1 < s.Length && s[i + 1] == '/')
                {
                    while (i < s.Length && s[i] != '\n') i++;
                    continue;
                }
                if (c == '/' && i + 1 < s.Length && s[i + 1] == '*')
                {
                    int e = s.IndexOf("*/", i + 2, StringComparison.Ordinal);
                    if (e < 0) throw Err("comentario /* sin cerrar");
                    i = e + 2;
                    continue;
                }
                break;
            }
        }

        private object Value()
        {
            if (i >= s.Length) throw Err("se esperaba un valor");
            char c = s[i];
            if (c == '{') return Obj();
            if (c == '[') return Arr();
            if (c == '"') return Str();
            if (c == '-' || char.IsDigit(c)) return Num();
            if (Match("true")) return true;
            if (Match("false")) return false;
            if (Match("null")) return null;
            throw Err("carácter inesperado '" + c + "'");
        }

        private bool Match(string w)
        {
            if (string.CompareOrdinal(s, i, w, 0, w.Length) == 0) { i += w.Length; return true; }
            return false;
        }

        private Dictionary<string, object> Obj()
        {
            var d = new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase);
            i++;
            while (true)
            {
                Ws();
                if (i >= s.Length) throw Err("objeto sin cerrar (falta })");
                if (s[i] == '}') { i++; return d; }
                if (s[i] != '"') throw Err("se esperaba el nombre de una propiedad entre comillas");
                string k = Str();
                Ws();
                if (i >= s.Length || s[i] != ':') throw Err("se esperaba ':' después de \"" + k + "\"");
                i++;
                Ws();
                d[k] = Value();
                Ws();
                if (i < s.Length && s[i] == ',') { i++; continue; }
                if (i < s.Length && s[i] == '}') { i++; return d; }
                throw Err("se esperaba ',' o '}' (¿falta una coma?)");
            }
        }

        private List<object> Arr()
        {
            var l = new List<object>();
            i++;
            while (true)
            {
                Ws();
                if (i >= s.Length) throw Err("lista sin cerrar (falta ])");
                if (s[i] == ']') { i++; return l; }
                l.Add(Value());
                Ws();
                if (i < s.Length && s[i] == ',') { i++; continue; }
                if (i < s.Length && s[i] == ']') { i++; return l; }
                throw Err("se esperaba ',' o ']' (¿falta una coma?)");
            }
        }

        private string Str()
        {
            var sb = new StringBuilder();
            i++;
            while (i < s.Length)
            {
                char c = s[i++];
                if (c == '"') return sb.ToString();
                if (c != '\\') { sb.Append(c); continue; }
                if (i >= s.Length) break;
                char e = s[i++];
                switch (e)
                {
                    case 'n': sb.Append('\n'); break;
                    case 't': sb.Append('\t'); break;
                    case 'r': sb.Append('\r'); break;
                    case 'b': sb.Append('\b'); break;
                    case 'f': sb.Append('\f'); break;
                    case 'u':
                        if (i + 4 > s.Length) throw Err("secuencia \\u incompleta");
                        sb.Append((char)int.Parse(s.Substring(i, 4), NumberStyles.HexNumber));
                        i += 4;
                        break;
                    default: sb.Append(e); break;   // \" \\ \/ y, por tolerancia, cualquier otro
                }
            }
            throw Err("texto sin cerrar (falta \")");
        }

        private double Num()
        {
            int st = i;
            if (s[i] == '-') i++;
            while (i < s.Length && (char.IsDigit(s[i]) || s[i] == '.' || s[i] == 'e' || s[i] == 'E' || s[i] == '+' || s[i] == '-')) i++;
            if (!double.TryParse(s.Substring(st, i - st), NumberStyles.Float, CultureInfo.InvariantCulture, out double v))
                throw Err("número no válido");
            return v;
        }

        // ---------------------------------------------------------------- escritura

        public static string Quote(string v)
        {
            if (v == null) return "null";
            var sb = new StringBuilder("\"");
            foreach (char c in v)
            {
                switch (c)
                {
                    case '"': sb.Append("\\\""); break;
                    case '\\': sb.Append("\\\\"); break;
                    case '\n': sb.Append("\\n"); break;
                    case '\r': sb.Append("\\r"); break;
                    case '\t': sb.Append("\\t"); break;
                    default:
                        if (c < 0x20) sb.Append("\\u").Append(((int)c).ToString("x4"));
                        else sb.Append(c);
                        break;
                }
            }
            return sb.Append('"').ToString();
        }

        public static string Num(double v) => v.ToString("0.###", CultureInfo.InvariantCulture);
        public static string Bool(bool v) => v ? "true" : "false";
    }
}
