// Contenido del panel: WebView2 con la interfaz web y el reproductor oficial de Spotify.
using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Security.Cryptography;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

namespace PanelSpotify
{
    /// <summary>Contenido del panel: la interfaz web y el reproductor oficial de Spotify dentro de WebView2.</summary>
    internal sealed class PlayerControl : UserControl
    {
        // Host virtual con https: el DRM del navegador solo funciona en un origen seguro.
        private const string Host = "panelspotify.example";
        private const string Origin = "https://" + Host + "/";

        private readonly WebView2 _web = new WebView2 { Dock = DockStyle.Fill };
        private readonly Label _status = new Label
        {
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleCenter,
            Padding = new Padding(16),
            Text = "Cargando Spotify…"
        };
        private readonly string _deviceName;
        private readonly SpotifyAuth _auth;
        private readonly string _dataDir;
        public bool FirstRun { get; }
        private bool _started;
        private bool _playerReady;
        private bool _dark;
        private string? _pending;

        /// <summary>true mientras el usuario escribe en un campo del panel.</summary>
        public event Action<bool>? TypingChanged;
        /// <summary>El usuario pulsó algo que no es un campo de texto: devolver el teclado al dibujo.</summary>
        public event Action? ReleaseFocus;

        public PlayerControl(string deviceName, bool dark)
        {
            _deviceName = deviceName;
            _dataDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "PanelSpotify");
            _auth = new SpotifyAuth(_dataDir,
                b => ProtectedData.Protect(b, null, DataProtectionScope.CurrentUser),
                b => ProtectedData.Unprotect(b, null, DataProtectionScope.CurrentUser),
                OpenInBrowser);
            string mark = Path.Combine(_dataDir, "panel-acoplado.ini");
            FirstRun = !File.Exists(mark);
            if (FirstRun) File.WriteAllText(mark, "1");
            Controls.Add(_web);
            Controls.Add(_status);
            _status.BringToFront();
            SetTheme(dark);
        }

        protected override void OnLoad(EventArgs e)
        {
            base.OnLoad(e);
            _ = StartAsync();
        }

        private async Task StartAsync()
        {
            if (_started) return;
            _started = true;
            try
            {
                if (SynchronizationContext.Current == null)
                    SynchronizationContext.SetSynchronizationContext(new WindowsFormsSynchronizationContext());

                string dir = Path.GetDirectoryName(typeof(PlayerControl).Assembly.Location)!;
                try { CoreWebView2Environment.SetLoaderDllFolderPath(dir); }
                catch (InvalidOperationException) { /* otro plugin ya cargó WebView2 */ }

                var options = new CoreWebView2EnvironmentOptions("--autoplay-policy=no-user-gesture-required");
                CoreWebView2Environment env = await CoreWebView2Environment.CreateAsync(null, Path.Combine(_dataDir, "WebView2"), options);
                await _web.EnsureCoreWebView2Async(env);

                CoreWebView2 core = _web.CoreWebView2;
                core.Settings.AreDevToolsEnabled = false;
                core.Settings.AreDefaultContextMenusEnabled = false;
                core.Settings.IsStatusBarEnabled = false;
                core.Settings.IsZoomControlEnabled = false;
                core.Settings.AreBrowserAcceleratorKeysEnabled = false;
                core.SetVirtualHostNameToFolderMapping(Host, Path.Combine(dir, "web"), CoreWebView2HostResourceAccessKind.DenyCors);
                core.NavigationStarting += (_, a) => { if (!a.Uri.StartsWith(Origin, StringComparison.Ordinal)) a.Cancel = true; };
                core.NewWindowRequested += (_, a) => { a.Handled = true; OpenLink(a.Uri); };
                core.NavigationCompleted += (_, a) =>
                {
                    if (a.IsSuccess) _status.Visible = false;
                    else ShowStatus("No se pudo abrir la interfaz del panel (" + a.WebErrorStatus + ").");
                };
                core.ProcessFailed += OnProcessFailed;
                core.WebMessageReceived += OnMessage;
                core.Navigate(Origin + "index.html");
            }
            catch (WebView2RuntimeNotFoundException)
            {
                ShowStatus("Falta Microsoft Edge WebView2 Runtime. Instálalo desde la página de Microsoft y reinicia AutoCAD.");
            }
            catch (Exception ex)
            {
                ShowStatus("No se pudo iniciar el panel de Spotify.\n\n" + ex.Message);
            }
        }

        private void OnProcessFailed(object? sender, CoreWebView2ProcessFailedEventArgs a)
        {
            _playerReady = false;
            if (a.ProcessFailedKind == CoreWebView2ProcessFailedKind.RenderProcessExited)
                BeginInvoke(new Action(() => _web.CoreWebView2?.Reload()));
            else if (a.ProcessFailedKind == CoreWebView2ProcessFailedKind.BrowserProcessExited)
                ShowStatus("El reproductor se cerró de forma inesperada. Reinicia AutoCAD para volver a usarlo.");
        }

        private void ShowStatus(string text)
        {
            _status.Text = text;
            _status.Visible = true;
            _status.BringToFront();
        }

        public void SetTheme(bool dark)
        {
            _dark = dark;
            BackColor = dark ? Color.FromArgb(0x22, 0x29, 0x33) : Color.FromArgb(0xF5, 0xF5, 0xF5);
            _status.BackColor = BackColor;
            _status.ForeColor = dark ? Color.FromArgb(0xE8, 0xEC, 0xF1) : Color.FromArgb(0x1D, 0x23, 0x2B);
            _web.DefaultBackgroundColor = BackColor;
            Send(new { type = "theme", dark });
        }

        /// <summary>Órdenes de la cinta y de los comandos: toggle, next, prev, logout, like, repeat, mute, seek, volume.</summary>
        public void Command(string cmd, double value = 0)
        {
            if (cmd == "logout")
            {
                _auth.Logout();
                _playerReady = false;
                _pending = null;
                Send(new { type = "command", cmd });
            }
            else if (_playerReady) Send(new { type = "command", cmd, value });
            else if (cmd is "toggle" or "next" or "prev") _pending = cmd; // se ejecuta cuando el reproductor esté listo
        }

        private void Send(object message)
        {
            if (IsDisposed || !IsHandleCreated) return;
            if (InvokeRequired) { BeginInvoke(new Action(() => Send(message))); return; }
            _web.CoreWebView2?.PostWebMessageAsJson(JsonSerializer.Serialize(message));
        }

        private async void OnMessage(object? sender, CoreWebView2WebMessageReceivedEventArgs a)
        {
            int id = 0;
            try
            {
                if (!a.Source.StartsWith(Origin, StringComparison.Ordinal)) return;
                using JsonDocument doc = JsonDocument.Parse(a.WebMessageAsJson);
                JsonElement m = doc.RootElement;
                if (m.TryGetProperty("id", out JsonElement idEl)) id = idEl.GetInt32();
                string value = m.TryGetProperty("value", out JsonElement v) && v.ValueKind == JsonValueKind.String ? v.GetString()! : "";

                switch (m.GetProperty("type").GetString())
                {
                    case "init":
                        _playerReady = false;
                        Reply(id, new
                        {
                            clientId = _auth.ClientId,
                            session = _auth.HasSession,
                            device = _deviceName,
                            dark = _dark,
                            redirect = SpotifyAuth.RedirectUri
                        });
                        break;
                    case "token":
                        AccessToken t = await Task.Run(() => _auth.GetAccessTokenAsync(value.Length > 0 ? value : null));
                        Reply(id, new { token = t.Token, expires = t.ExpiresAt.ToUnixTimeMilliseconds() });
                        break;
                    case "clientId":
                        _auth.SetClientId(value);
                        Reply(id, true);
                        break;
                    case "login":
                        _pending = null;
                        await Task.Run(() => _auth.LoginAsync());
                        Reply(id, true);
                        break;
                    case "cancelLogin": _auth.CancelLogin(); break;
                    case "logout":
                        _auth.Logout();
                        _playerReady = false;
                        Reply(id, true);
                        break;
                    case "playerReady":
                        _playerReady = true;
                        if (_pending != null) { string p = _pending; _pending = null; Command(p); }
                        break;
                    case "playerLost": _playerReady = false; break;
                    case "state": await ShowInRibbonAsync(m.GetProperty("value")); break;
                    case "copy": if (value.Length > 0) Clipboard.SetText(value); break;
                    case "open": OpenLink(value); break;
                    case "typing": TypingChanged?.Invoke(m.GetProperty("value").GetBoolean()); break;
                    case "release": ReleaseFocus?.Invoke(); break;
                }
            }
            catch (Exception ex)
            {
                // async void: ninguna excepción debe llegar a AutoCAD.
                if (id != 0) Send(new { type = "reply", id, error = Describe(ex), login = ex is LoginRequiredException, canceled = ex is OperationCanceledException });
                else Debug.WriteLine(ex);
            }
        }

        private static readonly System.Net.Http.HttpClient Http = new System.Net.Http.HttpClient { Timeout = TimeSpan.FromSeconds(15) };

        /// <summary>Pasa a la cinta lo que está sonando y descarga la portada cuando cambia.</summary>
        private static async Task ShowInRibbonAsync(JsonElement v)
        {
            string Text(string name) => v.TryGetProperty(name, out JsonElement e) ? e.GetString() ?? "" : "";
            string before = NowPlayingHub.Current.CoverUrl;
            var now = new NowPlaying
            {
                Active = v.GetProperty("active").GetBoolean(),
                Playing = v.GetProperty("playing").GetBoolean(),
                Liked = v.GetProperty("liked").GetBoolean(),
                Muted = v.GetProperty("muted").GetBoolean(),
                Repeat = v.GetProperty("repeat").GetInt32(),
                Volume = v.GetProperty("volume").GetDouble(),
                Position = (long)v.GetProperty("position").GetDouble(),
                Duration = (long)v.GetProperty("duration").GetDouble(),
                Title = Text("title"),
                Artist = Text("artist"),
                Status = Text("status"),
                CoverUrl = Text("cover")
            };
            NowPlayingHub.Current = now;
            string url = now.CoverUrl;
            if (url == before) { NowPlayingHub.Notify(); return; }

            Bitmap? old = NowPlayingHub.Cover;
            NowPlayingHub.Cover = null;
            old?.Dispose();
            NowPlayingHub.Notify();
            if (!Uri.TryCreate(url, UriKind.Absolute, out Uri? u) || u.Scheme != Uri.UriSchemeHttps ||
                !(u.Host.EndsWith(".scdn.co", StringComparison.OrdinalIgnoreCase) || u.Host.EndsWith(".spotifycdn.com", StringComparison.OrdinalIgnoreCase))) return;
            try
            {
                using var ms = new MemoryStream(await Http.GetByteArrayAsync(u));
                using Image img = Image.FromStream(ms);
                var bmp = new Bitmap(img);
                if (NowPlayingHub.Current.CoverUrl != url) { bmp.Dispose(); return; } // ya cambió la canción
                NowPlayingHub.Cover?.Dispose();
                NowPlayingHub.Cover = bmp;
                NowPlayingHub.Notify();
            }
            catch (Exception e) when (e is System.Net.Http.HttpRequestException or OperationCanceledException or ArgumentException)
            {
                // Sin portada: se queda la nota musical.
            }
        }

        private void Reply(int id, object result) => Send(new { type = "reply", id, result });

        private static string Describe(Exception ex) => ex switch
        {
            System.Net.Http.HttpRequestException { StatusCode: null } h when h.InnerException != null => "No hay conexión con Spotify. Revisa tu internet.",
            OperationCanceledException => "Se canceló o venció el tiempo de espera.",
            _ => ex.Message
        };

        private static void OpenLink(string uri)
        {
            if (Uri.TryCreate(uri, UriKind.Absolute, out Uri? u) && u.Scheme == Uri.UriSchemeHttps &&
                (u.Host == "spotify.com" || u.Host.EndsWith(".spotify.com", StringComparison.OrdinalIgnoreCase)))
                OpenInBrowser(u.AbsoluteUri);
        }

        private static void OpenInBrowser(string uri) =>
            Process.Start(new ProcessStartInfo(uri) { UseShellExecute = true })?.Dispose();

        protected override void Dispose(bool disposing)
        {
            if (disposing) { _auth.CancelLogin(); _web.Dispose(); }
            base.Dispose(disposing);
        }
    }
}
