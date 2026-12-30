// Configuracion, estado guardado y deteccion de novedades (sin AutoCAD).
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;

namespace LispManager
{
    public sealed class Config
    {
        public List<string> Folders { get; set; } = new List<string>();
        public List<string> Excluded { get; set; } = new List<string> { "_versiones", "*.bundle", "specs", "pruebas", "tests", ".git" };
        public int NewDays { get; set; } = 15;
        public bool StartupNotice { get; set; } = true;
        public List<string> Favorites { get; set; } = new List<string>();
        public List<string> Autoload { get; set; } = new List<string>();
    }

    public sealed class Entry
    {
        public string Path { get; set; }
        public string Root { get; set; }
        public string Hash { get; set; }
        public DateTime? Added { get; set; }
        public DateTime? Changed { get; set; }
        public List<string> Commands { get; set; } = new List<string>();
        public Dictionary<string, DateTime> NewCommands { get; set; } = new Dictionary<string, DateTime>();
    }

    public sealed class Event
    {
        public DateTime Date { get; set; }
        public string Kind { get; set; }
        public string File { get; set; }
        public string Command { get; set; } = "";
    }

    public sealed class State
    {
        public List<string> Roots { get; set; } = new List<string>();
        public List<Entry> Files { get; set; } = new List<Entry>();
        public List<Event> History { get; set; } = new List<Event>();
        public DateTime SeenUpTo { get; set; }

        public const string NewLisp = "LISP nuevo", UpdatedLisp = "LISP actualizado", RemovedLisp = "LISP retirado",
                            NewCommand = "Comando nuevo", RemovedCommand = "Comando retirado";

        /// <summary>Compara el escaneo con lo guardado. La primera vez de cada carpeta es la linea base (nada es nuevo).</summary>
        public List<Event> Merge(List<LispFile> files, List<string> scanned, IEnumerable<string> configured, DateTime now)
        {
            var events = new List<Event>();
            var comparer = StringComparer.OrdinalIgnoreCase;
            var keep = new HashSet<string>(configured.Select(c => Environment.ExpandEnvironmentVariables(c).TrimEnd('\\', '/')), comparer);
            // carpetas quitadas de la configuracion: se olvidan sin avisar
            Files.RemoveAll(e => !keep.Contains(e.Root));
            Roots.RemoveAll(r => !keep.Contains(r));

            var old = Files.GroupBy(e => e.Path, comparer).ToDictionary(g => g.Key, g => g.First(), comparer);
            var present = new HashSet<string>(files.Select(f => f.Path), comparer);
            // solo se dan por retirados los de carpetas que se pudieron leer completas
            var gone = Files.Where(e => !present.Contains(e.Path) && scanned.Contains(e.Root, comparer)).ToList();

            foreach (var f in files)
            {
                var names = f.Commands.Select(c => c.Name).ToList();
                bool baseline = !Roots.Contains(f.Root, comparer);
                if (!old.TryGetValue(f.Path, out var e))
                {
                    var moved = gone.FirstOrDefault(g => g.Hash == f.Hash && System.IO.Path.GetFileName(g.Path).Equals(f.Name, StringComparison.OrdinalIgnoreCase));
                    if (moved != null)
                    {
                        gone.Remove(moved);
                        Files.Remove(moved);
                        moved.Path = f.Path; moved.Root = f.Root;
                        Files.Add(moved);
                        continue;
                    }
                    e = new Entry { Path = f.Path, Root = f.Root, Hash = f.Hash, Commands = names };
                    if (!baseline)
                    {
                        e.Added = now;
                        events.Add(new Event { Date = now, Kind = NewLisp, File = f.Path, Command = string.Join(", ", names) });
                        foreach (var n in names) e.NewCommands[n] = now;
                    }
                    Files.Add(e);
                    continue;
                }
                e.Root = f.Root;
                if (e.Hash == f.Hash) continue;
                var added = names.Except(e.Commands, comparer).ToList();
                var removed = e.Commands.Except(names, comparer).ToList();
                e.Hash = f.Hash;
                e.Commands = names;
                e.Changed = now;
                events.Add(new Event { Date = now, Kind = UpdatedLisp, File = f.Path });
                foreach (var n in added) { e.NewCommands[n] = now; events.Add(new Event { Date = now, Kind = NewCommand, File = f.Path, Command = n }); }
                foreach (var n in removed) { e.NewCommands.Remove(n); events.Add(new Event { Date = now, Kind = RemovedCommand, File = f.Path, Command = n }); }
            }
            foreach (var g in gone)
            {
                Files.Remove(g);
                events.Add(new Event { Date = now, Kind = RemovedLisp, File = g.Path, Command = string.Join(", ", g.Commands) });
            }
            foreach (var r in scanned) if (!Roots.Contains(r, comparer)) Roots.Add(r);
            History.InsertRange(0, events);
            if (History.Count > 500) History.RemoveRange(500, History.Count - 500);
            return events;
        }

        public bool Recent(DateTime? date, int days, DateTime now) =>
            date.HasValue && date.Value > SeenUpTo && date.Value > now.AddDays(-days);
    }

    public static class Store
    {
        public static string Folder = System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "LispManager");
        static readonly JsonSerializerOptions Options = new JsonSerializerOptions { WriteIndented = true };

        public static T Load<T>(string name) where T : new()
        {
            var path = System.IO.Path.Combine(Folder, name);
            try { if (File.Exists(path)) return JsonSerializer.Deserialize<T>(File.ReadAllText(path), Options) ?? new T(); }
            catch (JsonException) { File.Copy(path, path + ".bak", true); }   // no se pierde un archivo danado
            return new T();
        }

        public static void Save<T>(string name, T value)
        {
            Directory.CreateDirectory(Folder);
            var path = System.IO.Path.Combine(Folder, name);
            File.WriteAllText(path + ".tmp", JsonSerializer.Serialize(value, Options));
            File.Move(path + ".tmp", path, true);
        }
    }

    public static class Search
    {
        public static string Fold(string s) => new string((s ?? "").Normalize(NormalizationForm.FormD)
            .Where(c => CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark).ToArray()).ToLowerInvariant();

        /// <summary>Texto contenido, * y ?, varios terminos con coma, ! niega, = exacto.</summary>
        public static bool Match(string query, params string[] fields)
        {
            var terms = (query ?? "").Split(',').Select(t => Fold(t.Trim())).Where(t => t.Length > 0 && t != "!" && t != "=").ToList();
            var folded = fields.Select(Fold).ToArray();
            bool One(string t)
            {
                if (t.StartsWith("=")) return folded.Contains(t.Substring(1));
                var r = Scanner.Wildcard(t, false);
                return folded.Any(f => r.IsMatch(f));
            }
            var positive = terms.Where(t => t[0] != '!').ToList();
            if (terms.Where(t => t[0] == '!').Any(t => One(t.Substring(1)))) return false;
            return positive.Count == 0 || positive.Any(One);
        }
    }
}
