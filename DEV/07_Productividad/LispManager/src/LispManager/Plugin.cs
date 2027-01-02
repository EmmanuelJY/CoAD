// LispManager · @version 1.0.0 · @comandos LSM, LSMSCAN, LSMNEWS, LSMSEEN, LSMCFG, LSMHELP · @datos-dwg (nada)
// Arranque del plugin: catalogo en memoria, vigilancia de carpetas y acciones sobre las rutinas.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Threading;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.Runtime;
using Autodesk.AutoCAD.Windows;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Application;
using AcCore = Autodesk.AutoCAD.ApplicationServices.Core.Application;

[assembly: ExtensionApplication(typeof(LispManager.Plugin))]
[assembly: CommandClass(typeof(LispManager.Commands))]

namespace LispManager
{
    public sealed class Plugin : IExtensionApplication
    {
        public const string Version = "1.0.0";
        static readonly Guid PaletteGuid = new Guid("3C9A51E7-2B8D-4A63-9F10-7D4E62B8A1C5");

        public static Config Config = new Config();
        public static State State = new State();
        public static List<LispFile> Files = new List<LispFile>();

        static PaletteSet palette;
        static Panel panel;
        static Dispatcher ui;
        static DispatcherTimer debounce;
        static readonly List<FileSystemWatcher> watchers = new List<FileSystemWatcher>();
        static readonly HashSet<Document> autoloaded = new HashSet<Document>();
        static bool scanning, again, noticePending = true;

        public void Initialize()
        {
            try
            {
                ui = Dispatcher.CurrentDispatcher;
                Config = Store.Load<Config>("config.json");
                State = Store.Load<State>("state.json");
                debounce = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) };
                debounce.Tick += (s, e) => { debounce.Stop(); Rescan(); };
                Ribbon.Start();
                var dm = AcCore.DocumentManager;
                dm.DocumentActivated += (s, e) => Autoload(e.Document);
                dm.DocumentToBeDestroyed += (s, e) => autoloaded.Remove(e.Document);
                AcCore.SystemVariableChanged += (s, e) =>
                {
                    if (string.Equals(e.Name, "COLORTHEME", StringComparison.OrdinalIgnoreCase)) panel?.ApplyTheme();
                };
                AcApp.Idle += FirstIdle;
                Say("\nLispManager " + Version + " cargado. LSM abre el administrador de LISP · LSMHELP lista los comandos\n");
            }
            catch (System.Exception ex) { Say("\nLispManager: " + ex.Message + "\n"); }
        }

        public void Terminate() { }

        static void FirstIdle(object s, EventArgs e)
        {
            AcApp.Idle -= FirstIdle;
            try { Watch(); Rescan(); Autoload(AcCore.DocumentManager.MdiActiveDocument); }
            catch (System.Exception ex) { Say("\nLispManager: " + ex.Message + "\n"); }
        }

        public static void Say(string s) => AcCore.DocumentManager.MdiActiveDocument?.Editor.WriteMessage(s);

        public static bool Dark
        {
            get { try { return Convert.ToInt32(AcCore.GetSystemVariable("COLORTHEME")) == 0; } catch { return true; } }
        }

        // ------------------------------------------------------------ catalogo

        public static void Rescan()
        {
            if (scanning) { again = true; return; }
            scanning = true;
            var roots = Config.Folders.ToList();
            var excluded = Config.Excluded.ToList();
            Task.Run(() =>
            {
                var files = Scanner.Scan(roots, excluded, out var scanned);
                return (files, scanned);
            }).ContinueWith(t => ui.BeginInvoke(new Action(() =>
            {
                scanning = false;
                try
                {
                    if (t.IsFaulted) Say("\nLispManager: no se pudo leer las carpetas (" + t.Exception.GetBaseException().Message + ")\n");
                    else Apply(t.Result.files, t.Result.scanned, roots);
                }
                catch (System.Exception ex) { Say("\nLispManager: no se pudo actualizar (" + ex.Message + ")\n"); }
                if (again) { again = false; Rescan(); }
            })));
        }

        static void Apply(List<LispFile> files, List<string> scanned, List<string> roots)
        {
            Files = files;
            // se vuelve a leer: otro AutoCAD abierto puede haber marcado novedades como vistas
            State = Store.Load<State>("state.json");
            var events = State.Merge(files, scanned, roots, DateTime.Now);
            Store.Save("state.json", State);
            Refresh();
            if (noticePending)
            {
                noticePending = false;
                var (lisps, commands) = Count();
                if (Config.Folders.Count == 0) Say("\nLispManager: agrega la carpeta de tus rutinas con LSMCFG.\n");
                else if (Config.StartupNotice && lisps + commands > 0)
                    Say("\nLispManager: " + lisps + " LISP y " + commands + " comando(s) con novedades. Escribe LSM para verlos.\n");
            }
            else if (events.Count > 0)
                Say("\nLispManager: " + events.Count + " cambio(s) en las rutinas. LSMNEWS los lista.\n");
        }

        public static void Refresh()
        {
            var (lisps, commands) = Count();
            Ribbon.SetNews(lisps + commands);
            panel?.Show();
        }

        public static bool IsNew(Entry e) => State.Recent(e?.Added, Config.NewDays, DateTime.Now);
        public static bool IsUpdated(Entry e) => !IsNew(e) && State.Recent(e?.Changed, Config.NewDays, DateTime.Now);
        public static bool IsNewCommand(Entry e, string name) =>
            e != null && e.NewCommands.TryGetValue(name, out var d) && State.Recent(d, Config.NewDays, DateTime.Now);

        static (int lisps, int commands) Count()
        {
            int lisps = State.Files.Count(e => IsNew(e) || IsUpdated(e));
            int commands = State.Files.Sum(e => e.NewCommands.Keys.Count(n => IsNewCommand(e, n)));
            return (lisps, commands);
        }

        public static void MarkSeen()
        {
            State = Store.Load<State>("state.json");
            State.SeenUpTo = DateTime.Now;
            Store.Save("state.json", State);
            Refresh();
        }

        public static void SaveConfig()
        {
            Store.Save("config.json", Config);
        }

        public static void AddFolder(string folder)
        {
            if (string.IsNullOrWhiteSpace(folder) || Config.Folders.Contains(folder, StringComparer.OrdinalIgnoreCase)) return;
            Config.Folders.Add(folder);
            SaveConfig(); Watch(); Rescan();
        }

        public static void RemoveFolder(string folder)
        {
            Config.Folders.Remove(folder);
            SaveConfig(); Watch(); Rescan();
        }

        static void Watch()
        {
            foreach (var w in watchers) w.Dispose();
            watchers.Clear();
            foreach (var raw in Config.Folders)
            {
                try
                {
                    var folder = Environment.ExpandEnvironmentVariables(raw);
                    if (!Directory.Exists(folder)) continue;
                    var w = new FileSystemWatcher(folder) { IncludeSubdirectories = true };
                    FileSystemEventHandler changed = (s, e) =>
                    {
                        var x = Path.GetExtension(e.FullPath).ToLowerInvariant();
                        if (x == ".lsp" || x == ".fas" || x == ".vlx" || x == "")
                            ui.BeginInvoke(new Action(() => { debounce.Stop(); debounce.Start(); }));
                    };
                    w.Changed += changed; w.Created += changed; w.Deleted += changed;
                    w.Renamed += (s, e) => changed(s, e);
                    w.EnableRaisingEvents = true;
                    watchers.Add(w);
                }
                catch (System.Exception) { /* unidades que no admiten vigilancia: queda LSMSCAN */ }
            }
        }

        // ------------------------------------------------------------ acciones

        static string LoadExpression(string path) => "(load \"" + path.Replace('\\', '/').Replace("\"", "\\\"") + "\")";

        /// <summary>Carga el archivo y, si se indica, ejecuta el comando.</summary>
        public static void Run(string path, string command)
        {
            var doc = AcCore.DocumentManager.MdiActiveDocument;
            if (doc == null) return;
            if (!string.IsNullOrEmpty(doc.CommandInProgress))
            {
                Say("\nTermina o cancela el comando en curso (" + doc.CommandInProgress + ") antes de usar el administrador.\n");
                return;
            }
            if (!File.Exists(path)) { Say("\nYa no existe: " + path + "\n"); Rescan(); return; }
            try { Autodesk.AutoCAD.Internal.Utils.SetFocusToDwgView(); } catch { }
            doc.SendStringToExecute(LoadExpression(path) + "\n" + (command == null ? "" : command + " "), true, false, true);
        }

        static void Autoload(Document doc)
        {
            try
            {
                if (doc == null || Config.Autoload.Count == 0 || !autoloaded.Add(doc)) return;
                var load = string.Concat(Config.Autoload.Where(File.Exists).Select(LoadExpression));
                if (load.Length > 0) doc.SendStringToExecute("(progn " + load + " (princ))\n", true, false, false);
            }
            catch (System.Exception ex) { Say("\nLispManager: " + ex.Message + "\n"); }
        }

        /// <summary>Mientras se escribe en la busqueda, AutoCAD no se queda con las teclas.</summary>
        public static void KeepFocus(bool on) { if (palette != null) palette.KeepFocus = on; }

        public static void ShowPalette(bool news = false)
        {
            if (palette == null)
            {
                palette = new PaletteSet("LISP", "LSM", PaletteGuid)
                {
                    Style = PaletteSetStyles.ShowAutoHideButton | PaletteSetStyles.ShowCloseButton | PaletteSetStyles.ShowPropertiesMenu,
                    MinimumSize = new System.Drawing.Size(280, 420),
                    DockEnabled = DockSides.Left | DockSides.Right,
                    KeepFocus = false,
                };
                panel = new Panel();
                palette.AddVisual("Administrador", panel);
            }
            palette.Visible = true;
            if (news) panel.ShowNews();
            panel.Show();
        }
    }
}
