// Contenido WPF de la paleta: busqueda, filtros, arbol de rutinas, detalle e historial.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace LispManager
{
    public sealed class Panel : UserControl
    {
        sealed class Node { public LispFile File; public string Command; }

        readonly TextBox search = new TextBox { Padding = new Thickness(4, 3, 4, 3) };
        readonly RadioButton all = Filter("Todos"), news = Filter("Novedades"), favorites = Filter("Favoritos"), history = Filter("Historial");
        readonly TreeView tree = new TreeView { BorderThickness = new Thickness(0) };
        readonly TextBlock detail = new TextBlock { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(6) };
        readonly TextBlock total = new TextBlock { Margin = new Thickness(6, 2, 6, 2), Opacity = 0.7 };
        readonly HashSet<string> collapsed = new HashSet<string>();
        Brush back, fore, field;

        public Panel()
        {
            all.IsChecked = true;
            var root = new DockPanel();
            var top = new StackPanel { Margin = new Thickness(6) };
            search.ToolTip = "Buscar por comando, archivo o descripcion. * y ?, varios con coma, ! excluye, = exacto. Esc limpia.";
            top.Children.Add(search);
            var filters = new WrapPanel { Margin = new Thickness(0, 6, 0, 0) };
            foreach (var r in new[] { all, news, favorites, history }) { filters.Children.Add(r); r.Checked += (s, e) => Show(); }
            top.Children.Add(filters);
            DockPanel.SetDock(top, Dock.Top);
            root.Children.Add(top);

            var bottom = new StackPanel();
            bottom.Children.Add(total);
            bottom.Children.Add(new ScrollViewer { Content = detail, Height = 96, VerticalScrollBarVisibility = ScrollBarVisibility.Auto });
            var buttons = new WrapPanel { Margin = new Thickness(4) };
            buttons.Children.Add(Button("Ejecutar", "Carga la rutina y ejecuta el comando elegido (Enter o doble clic)", Execute));
            buttons.Children.Add(Button("Marcar visto", "Deja de mostrar las novedades actuales", Plugin.MarkSeen));
            buttons.Children.Add(Button("Actualizar", "Vuelve a leer las carpetas", Plugin.Rescan));
            buttons.Children.Add(Button("Carpetas", "Agregar o quitar carpetas de rutinas", Folders));
            buttons.Children.Add(Button("CSV", "Exporta la lista de rutinas y comandos", Export));
            bottom.Children.Add(buttons);
            DockPanel.SetDock(bottom, Dock.Bottom);
            root.Children.Add(bottom);
            root.Children.Add(tree);
            Content = root;

            search.GotKeyboardFocus += (s, e) => Plugin.KeepFocus(true);
            search.LostKeyboardFocus += (s, e) => Plugin.KeepFocus(false);
            search.TextChanged += (s, e) => Show();
            search.KeyDown += (s, e) => { if (e.Key == Key.Escape) search.Clear(); };
            tree.SelectedItemChanged += (s, e) => Detail();
            tree.MouseDoubleClick += (s, e) => { if (Selected?.Command != null) { e.Handled = true; Execute(); } };
            tree.KeyDown += (s, e) => { if (e.Key == Key.Enter) { e.Handled = true; Execute(); } };
            ApplyTheme();
        }

        public void ShowNews() => news.IsChecked = true;

        public void ApplyTheme()
        {
            bool dark = Plugin.Dark;
            back = new SolidColorBrush(dark ? Color.FromRgb(0x3B, 0x44, 0x53) : Color.FromRgb(0xF5, 0xF5, 0xF5));
            field = new SolidColorBrush(dark ? Color.FromRgb(0x2E, 0x36, 0x43) : Colors.White);
            fore = new SolidColorBrush(dark ? Color.FromRgb(0xEC, 0xEC, 0xEC) : Color.FromRgb(0x1F, 0x1F, 0x1F));
            Background = back; Foreground = fore;
            search.Background = tree.Background = field;
            search.Foreground = search.CaretBrush = tree.Foreground = fore;
            foreach (var r in new[] { all, news, favorites, history }) r.Foreground = fore;
            Show();
        }

        Node Selected => (tree.SelectedItem as TreeViewItem)?.Tag as Node;
        static Entry EntryOf(LispFile f) => Plugin.State.Files.FirstOrDefault(e => e.Path.Equals(f.Path, StringComparison.OrdinalIgnoreCase));
        static string Key_(LispFile f, string command) => f.Path + "|" + (command ?? "");
        static bool Favorite(LispFile f, string command) => Plugin.Config.Favorites.Contains(Key_(f, command), StringComparer.OrdinalIgnoreCase);

        public void Show()
        {
            if (back == null) return;
            var selected = Selected == null ? null : Key_(Selected.File, Selected.Command);
            tree.Items.Clear();
            if (history.IsChecked == true) { ShowHistory(); return; }

            var duplicated = Plugin.Files.SelectMany(f => f.Commands).GroupBy(c => c.Name).Where(g => g.Count() > 1).Select(g => g.Key).ToHashSet();
            var entries = Plugin.State.Files.GroupBy(e => e.Path, StringComparer.OrdinalIgnoreCase).ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);
            var query = search.Text;
            var groups = new Dictionary<string, TreeViewItem>(StringComparer.OrdinalIgnoreCase);
            int files = 0, commands = 0;
            foreach (var f in Plugin.Files)
            {
                entries.TryGetValue(f.Path, out var entry);
                bool fileMatch = Search.Match(query, f.Name, f.Group, f.Description);
                var shown = f.Commands.Where(c =>
                    Search.Match(query, c.Name, c.Note, f.Name, f.Group, f.Description) &&
                    (news.IsChecked != true || Plugin.IsNewCommand(entry, c.Name) || Plugin.IsUpdated(entry)) &&
                    (favorites.IsChecked != true || Favorite(f, c.Name) || Favorite(f, null))).ToList();
                bool showFile = shown.Count > 0 || (fileMatch &&
                    (news.IsChecked != true || Plugin.IsNew(entry) || Plugin.IsUpdated(entry)) &&
                    (favorites.IsChecked != true || Favorite(f, null)));
                if (!showFile) continue;

                if (!groups.TryGetValue(f.Group, out var group))
                {
                    var name = f.Group;
                    group = Item(Header(name, null, null, true), null, !collapsed.Contains(name) || query.Length > 0);
                    group.Collapsed += (s, e) => { if (e.OriginalSource == s) collapsed.Add(name); };
                    group.Expanded += (s, e) => { if (e.OriginalSource == s) collapsed.Remove(name); };
                    groups[name] = group;
                    tree.Items.Add(group);
                }
                var badge = Plugin.IsNew(entry) ? "NUEVO" : Plugin.IsUpdated(entry) ? "ACTUALIZADO" : null;
                var mark = (Favorite(f, null) ? "★ " : "") + f.Name + (Plugin.Config.Autoload.Contains(f.Path, StringComparer.OrdinalIgnoreCase) ? "  ⏻" : "");
                var node = new Node { File = f };
                var item = Item(Header(mark, badge, f.Version.Split(' ')[0], false), node, true);
                item.ContextMenu = Menu(node);
                files++;
                foreach (var c in shown)
                {
                    var n = new Node { File = f, Command = c.Name };
                    var text = (Favorite(f, c.Name) ? "★ " : "") + c.Name;
                    var child = Item(Header(text, Plugin.IsNewCommand(entry, c.Name) ? "NUEVO" : null, duplicated.Contains(c.Name) ? "repetido" : null, false), n, false);
                    child.ContextMenu = Menu(n);
                    item.Items.Add(child);
                    commands++;
                    if (selected == Key_(f, c.Name)) child.IsSelected = true;
                }
                if (selected == Key_(f, null)) item.IsSelected = true;
                group.Items.Add(item);
            }
            total.Text = Plugin.Config.Folders.Count == 0
                ? "Sin carpetas. Usa el boton Carpetas."
                : files + " rutina(s) · " + commands + " comando(s)" + (news.IsChecked == true && files == 0 ? " · sin novedades" : "");
            Detail();
        }

        void ShowHistory()
        {
            var list = Plugin.State.History.Where(h => Search.Match(search.Text, h.Kind, Path.GetFileName(h.File), h.Command)).Take(200).ToList();
            foreach (var h in list)
            {
                var text = h.Date.ToString("dd/MM HH:mm") + "  " + h.Kind + ": " + (h.Kind == State.NewCommand || h.Kind == State.RemovedCommand ? h.Command + " (" + Path.GetFileName(h.File) + ")" : Path.GetFileName(h.File));
                var f = Plugin.Files.FirstOrDefault(x => x.Path.Equals(h.File, StringComparison.OrdinalIgnoreCase));
                var command = h.Kind == State.NewCommand && f != null && f.Commands.Any(c => c.Name == h.Command) ? h.Command : null;
                tree.Items.Add(Item(new TextBlock { Text = text, Foreground = fore, ToolTip = h.File }, f == null ? null : new Node { File = f, Command = command }, false));
            }
            total.Text = list.Count == 0 ? "Todavia no hay cambios registrados." : list.Count + " cambio(s)";
            Detail();
        }

        TreeViewItem Item(object header, Node node, bool expanded) =>
            new TreeViewItem { Header = header, Tag = node, IsExpanded = expanded, Foreground = fore };

        object Header(string text, string badge, string note, bool bold)
        {
            var row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 1, 0, 1) };
            row.Children.Add(new TextBlock { Text = text, Foreground = fore, FontWeight = bold ? FontWeights.SemiBold : FontWeights.Normal });
            if (badge != null)
                row.Children.Add(new Border
                {
                    Background = new SolidColorBrush(badge == "NUEVO" ? Color.FromRgb(0x1F, 0x8A, 0x4C) : Color.FromRgb(0xC2, 0x7C, 0x0E)),
                    CornerRadius = new CornerRadius(3), Margin = new Thickness(6, 0, 0, 0), Padding = new Thickness(4, 0, 4, 0),
                    Child = new TextBlock { Text = badge, Foreground = Brushes.White, FontSize = 10 },
                });
            if (!string.IsNullOrEmpty(note))
                row.Children.Add(new TextBlock { Text = note, Foreground = fore, Opacity = 0.55, Margin = new Thickness(6, 0, 0, 0) });
            return row;
        }

        void Detail()
        {
            var n = Selected;
            if (n == null) { detail.Text = "Elige una rutina o un comando."; return; }
            var note = n.File.Commands.FirstOrDefault(c => c.Name == n.Command)?.Note;
            var entry = EntryOf(n.File);
            var lines = new List<string>();
            if (n.Command != null) lines.Add(n.Command + (string.IsNullOrEmpty(note) ? "" : ": " + note));
            if (n.File.Description.Length > 0) lines.Add(n.File.Description);
            var facts = new List<string>();
            if (n.File.Version.Length > 0) facts.Add("Version " + n.File.Version);
            if (n.File.Status.Length > 0) facts.Add("Estado " + n.File.Status);
            if (entry?.Added != null) facts.Add("Ingreso " + entry.Added.Value.ToString("dd/MM/yyyy"));
            if (entry?.Changed != null) facts.Add("Cambio " + entry.Changed.Value.ToString("dd/MM/yyyy"));
            if (facts.Count > 0) lines.Add(string.Join(" · ", facts));
            lines.Add(n.File.Path);
            detail.Text = string.Join("\n", lines);
        }

        void Execute()
        {
            var n = Selected;
            if (n == null) return;
            // al elegir un archivo con un solo comando, se ejecuta ese comando
            var command = n.Command ?? (n.File.Commands.Count == 1 ? n.File.Commands[0].Name : null);
            Plugin.Run(n.File.Path, command);
        }

        ContextMenu Menu(Node n)
        {
            var menu = new ContextMenu();
            void Add(string text, Action action)
            {
                var item = new MenuItem { Header = text };
                item.Click += (s, e) => Guard(action);
                menu.Items.Add(item);
            }
            if (n.Command != null) Add("Ejecutar " + n.Command, () => Plugin.Run(n.File.Path, n.Command));
            Add("Solo cargar", () => Plugin.Run(n.File.Path, null));
            Add(Favorite(n.File, n.Command) ? "Quitar de favoritos" : "Agregar a favoritos", () => Toggle(Plugin.Config.Favorites, Key_(n.File, n.Command)));
            Add(Plugin.Config.Autoload.Contains(n.File.Path, StringComparer.OrdinalIgnoreCase) ? "No cargar al abrir dibujos" : "Cargar al abrir dibujos", () => Toggle(Plugin.Config.Autoload, n.File.Path));
            menu.Items.Add(new Separator());
            Add("Editar archivo", () => Process.Start("notepad.exe", "\"" + n.File.Path + "\""));
            Add("Abrir carpeta", () => Process.Start("explorer.exe", "/select,\"" + n.File.Path + "\""));
            var readme = Path.Combine(Path.GetDirectoryName(n.File.Path), "README.md");
            if (File.Exists(readme)) Add("Abrir README", () => Process.Start(new ProcessStartInfo(readme) { UseShellExecute = true }));
            if (n.Command != null) Add("Copiar comando", () => Clipboard.SetText(n.Command));
            return menu;
        }

        void Toggle(List<string> list, string value)
        {
            if (list.RemoveAll(x => x.Equals(value, StringComparison.OrdinalIgnoreCase)) == 0) list.Add(value);
            Plugin.SaveConfig();
            Show();
        }

        void Folders()
        {
            var menu = new ContextMenu();
            var add = new MenuItem { Header = "Agregar carpeta..." };
            add.Click += (s, e) => Guard(() =>
            {
                var dialog = new Microsoft.Win32.OpenFolderDialog { Title = "Carpeta de rutinas LISP (incluye subcarpetas)" };
                if (dialog.ShowDialog() == true) Plugin.AddFolder(dialog.FolderName);
            });
            menu.Items.Add(add);
            if (Plugin.Config.Folders.Count > 0) menu.Items.Add(new Separator());
            foreach (var folder in Plugin.Config.Folders.ToList())
            {
                var item = new MenuItem { Header = "Quitar  " + folder.Replace("_", "__") };
                item.Click += (s, e) => Guard(() => Plugin.RemoveFolder(folder));
                menu.Items.Add(item);
            }
            menu.IsOpen = true;
        }

        void Export()
        {
            var dialog = new Microsoft.Win32.SaveFileDialog { FileName = "rutinas_lisp.csv", Filter = "CSV|*.csv" };
            if (dialog.ShowDialog() != true) return;
            static string Cell(string s) => "\"" + (s ?? "").Replace("\"", "\"\"") + "\"";
            var csv = new StringBuilder("Grupo;Archivo;Comando;Version;Novedad;Descripcion;Ruta\r\n");
            foreach (var f in Plugin.Files)
            {
                var entry = EntryOf(f);
                foreach (var c in f.Commands.Count > 0 ? f.Commands.Select(x => x.Name) : new[] { "" })
                {
                    var kind = Plugin.IsNew(entry) || Plugin.IsNewCommand(entry, c) ? "Nuevo" : Plugin.IsUpdated(entry) ? "Actualizado" : "";
                    csv.AppendLine(string.Join(";", new[] { f.Group, f.Name, c, f.Version, kind, f.Description, f.Path }.Select(Cell)));
                }
            }
            File.WriteAllText(dialog.FileName, csv.ToString(), new UTF8Encoding(true));
            Plugin.Say("\nLista exportada: " + dialog.FileName + "\n");
        }

        static void Guard(Action action)
        {
            try { action(); }
            catch (Exception ex) { Plugin.Say("\nLispManager: " + ex.Message + "\n"); }
        }

        static RadioButton Filter(string text) => new RadioButton { Content = text, GroupName = "LSMFilter", Margin = new Thickness(0, 0, 10, 0) };

        static Button Button(string text, string tip, Action action)
        {
            var b = new Button { Content = text, ToolTip = tip, Margin = new Thickness(2), Padding = new Thickness(8, 2, 8, 2), ClickMode = ClickMode.Press };
            b.Click += (s, e) => Guard(action);
            return b;
        }
    }
}
