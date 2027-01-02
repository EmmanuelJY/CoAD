// Lectura de rutinas LISP sin AutoCAD: comandos (defun c:), cabecera CoAD y herramientas.json.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace LispManager
{
    public sealed class LispCommand
    {
        public string Name { get; set; }
        public string Note { get; set; } = "";
    }

    public sealed class LispFile
    {
        public string Path { get; set; }
        public string Root { get; set; }
        public string Group { get; set; }
        public string Name => System.IO.Path.GetFileName(Path);
        public string Hash { get; set; }
        public string Version { get; set; } = "";
        public string Description { get; set; } = "";
        public string Status { get; set; } = "";
        public bool Compiled { get; set; }
        public List<LispCommand> Commands { get; set; } = new List<LispCommand>();
    }

    public static class Scanner
    {
        static readonly string[] Extensions = { ".lsp", ".fas", ".vlx" };

        /// <summary>Recorre las carpetas. Las que no existen (unidad desconectada) se omiten y no aparecen en Scanned.</summary>
        public static List<LispFile> Scan(IEnumerable<string> roots, IEnumerable<string> excluded, out List<string> scanned)
        {
            var skip = (excluded ?? Enumerable.Empty<string>()).Where(x => !string.IsNullOrWhiteSpace(x))
                .Select(x => Wildcard(x.Trim(), true)).ToList();
            var result = new Dictionary<string, LispFile>(StringComparer.OrdinalIgnoreCase);
            scanned = new List<string>();
            foreach (var raw in roots ?? Enumerable.Empty<string>())
            {
                var root = Environment.ExpandEnvironmentVariables(raw ?? "").TrimEnd('\\', '/');
                if (root.Length == 0 || !Directory.Exists(root)) continue;
                var meta = Manifest.Find(root);
                var pending = new Stack<string>();
                pending.Push(root);
                bool complete = true;
                while (pending.Count > 0 && result.Count < 3000)
                {
                    var dir = pending.Pop();
                    try
                    {
                        foreach (var sub in Directory.EnumerateDirectories(dir))
                        {
                            var n = System.IO.Path.GetFileName(sub);
                            if (!skip.Any(r => r.IsMatch(n))) pending.Push(sub);
                        }
                        foreach (var f in Directory.EnumerateFiles(dir))
                        {
                            if (!Extensions.Contains(System.IO.Path.GetExtension(f).ToLowerInvariant())) continue;
                            if (result.ContainsKey(f)) continue;
                            var lf = Read(f);
                            if (lf == null) { complete = false; continue; }
                            lf.Root = root;
                            var rel = System.IO.Path.GetRelativePath(root, dir);
                            lf.Group = rel == "." ? System.IO.Path.GetFileName(root) : rel.Split('\\', '/')[0];
                            meta?.Apply(lf);
                            result[f] = lf;
                        }
                    }
                    catch (IOException) { complete = false; }
                    catch (UnauthorizedAccessException) { complete = false; }
                }
                if (complete) scanned.Add(root);
            }
            return result.Values.OrderBy(f => f.Group, StringComparer.OrdinalIgnoreCase)
                .ThenBy(f => f.Name, StringComparer.OrdinalIgnoreCase).ToList();
        }

        public static LispFile Read(string path)
        {
            try
            {
                var bytes = File.ReadAllBytes(path);
                var file = new LispFile { Path = path, Compiled = !path.EndsWith(".lsp", StringComparison.OrdinalIgnoreCase) };
                if (file.Compiled || bytes.Length > 5_000_000)
                {
                    file.Hash = Convert.ToHexString(SHA256.HashData(bytes));
                    return file;
                }
                var text = Decode(bytes).Replace("\r\n", "\n");
                file.Hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text)));
                file.Commands = Commands(text);
                ReadHeader(text, file);
                return file;
            }
            catch (IOException) { return null; }
            catch (UnauthorizedAccessException) { return null; }
        }

        static string Decode(byte[] b)
        {
            try { return new UTF8Encoding(false, true).GetString(b).TrimStart('\uFEFF'); }
            catch (DecoderFallbackException) { return Encoding.Latin1.GetString(b); }
        }

        /// <summary>Comandos c: del texto, sin contar los que estan en comentarios o cadenas.</summary>
        public static List<LispCommand> Commands(string s)
        {
            var list = new List<LispCommand>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            string comment = "", token = "";
            bool afterDefun = false, open = false;
            int i = 0, newlines = 0;
            while (i < s.Length)
            {
                char c = s[i];
                if (c == ';')
                {
                    if (i + 1 < s.Length && s[i + 1] == '|')
                    {
                        int end = s.IndexOf("|;", i + 2, StringComparison.Ordinal);
                        i = end < 0 ? s.Length : end + 2;
                        continue;
                    }
                    int eol = s.IndexOf('\n', i);
                    if (eol < 0) eol = s.Length;
                    var line = s.Substring(i, eol - i).TrimStart(';').Trim();
                    if (line.Any(char.IsLetter)) { comment = line; newlines = 0; }
                    i = eol;
                    continue;
                }
                if (c == '"')
                {
                    for (i++; i < s.Length && s[i] != '"'; i++) if (s[i] == '\\') i++;
                    i++;
                    open = afterDefun = false;
                    continue;
                }
                if (c == '(') { open = true; afterDefun = false; i++; continue; }
                if (char.IsWhiteSpace(c))
                {
                    if (c == '\n' && ++newlines > 1) comment = "";
                    i++;
                    continue;
                }
                if (c == ')' || c == '\'') { open = afterDefun = false; i++; continue; }
                int start = i;
                while (i < s.Length && !char.IsWhiteSpace(s[i]) && "();\"'".IndexOf(s[i]) < 0) i++;
                token = s.Substring(start, i - start);
                if (afterDefun && token.Length > 2 && token.StartsWith("c:", StringComparison.OrdinalIgnoreCase))
                {
                    var name = token.Substring(2).ToUpperInvariant();
                    if (seen.Add(name)) list.Add(new LispCommand { Name = name, Note = comment });
                    comment = "";
                }
                afterDefun = open && (token.Equals("defun", StringComparison.OrdinalIgnoreCase) || token.Equals("defun-q", StringComparison.OrdinalIgnoreCase));
                open = false;
                newlines = 0;
            }
            return list;
        }

        /// <summary>Version y descripcion de la cabecera estandar CoAD (o el primer bloque de comentarios).</summary>
        static void ReadHeader(string text, LispFile file)
        {
            var v = Regex.Match(text, @"^;+\s*@version\s+(.+)$", RegexOptions.Multiline);
            if (v.Success) file.Version = v.Groups[1].Value.Trim();
            var description = new List<string>();
            bool afterTags = !text.Contains("@herramienta");
            foreach (var raw in text.Split('\n').Take(40))
            {
                var line = raw.Trim();
                if (line.Length == 0) continue;
                if (!line.StartsWith(";")) break;
                var body = line.TrimStart(';').Trim();
                if (body.StartsWith("@")) { afterTags = true; continue; }
                if (!afterTags || !body.Any(char.IsLetter)) continue;
                if (body.StartsWith("Uso:", StringComparison.OrdinalIgnoreCase)) break;
                description.Add(body);
                if (description.Count == 6) break;
            }
            file.Description = string.Join(" ", description);
        }

        public static Regex Wildcard(string pattern, bool whole)
        {
            var r = Regex.Escape(pattern).Replace("\\*", ".*").Replace("\\?", ".");
            return new Regex(whole ? "^" + r + "$" : r, RegexOptions.IgnoreCase);
        }
    }

    /// <summary>herramientas.json del repositorio que contiene la carpeta, si existe.</summary>
    public sealed class Manifest
    {
        string folder;
        readonly List<(string path, string purpose, string status)> tools = new List<(string, string, string)>();

        public static Manifest Find(string start)
        {
            try
            {
                for (var d = new DirectoryInfo(start); d != null; d = d.Parent)
                {
                    var json = System.IO.Path.Combine(d.FullName, "herramientas.json");
                    if (!File.Exists(json)) continue;
                    var m = new Manifest { folder = d.FullName };
                    using var doc = JsonDocument.Parse(File.ReadAllText(json));
                    foreach (var h in doc.RootElement.GetProperty("herramientas").EnumerateArray())
                    {
                        string Get(string k) => h.TryGetProperty(k, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : "";
                        m.tools.Add((Get("ruta").Replace('\\', '/'), Get("proposito"), Get("estado")));
                    }
                    return m;
                }
            }
            catch (Exception) { /* un manifiesto roto no impide listar las rutinas */ }
            return null;
        }

        public void Apply(LispFile f)
        {
            var rel = System.IO.Path.GetRelativePath(folder, f.Path).Replace('\\', '/');
            foreach (var t in tools)
                if (t.path.Length > 0 && rel.StartsWith(t.path + "/", StringComparison.OrdinalIgnoreCase))
                {
                    if (f.Description.Length == 0) f.Description = t.purpose;
                    f.Status = t.status;
                    return;
                }
        }
    }
}
