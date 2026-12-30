// Inicio de sesión OAuth (PKCE) y renovación de la sesión. Sin dependencias de AutoCAD.
using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace PanelSpotify
{
    /// <summary>No hay sesión válida: hay que volver a conectar la cuenta.</summary>
    public sealed class LoginRequiredException : Exception
    {
        public LoginRequiredException(string message) : base(message) { }
    }

    public sealed record AccessToken(string Token, DateTimeOffset ExpiresAt);

    /// <summary>
    /// Inicio de sesión OAuth con PKCE. La contraseña se escribe en el navegador del usuario,
    /// nunca en el plugin, y no se necesita el Client Secret.
    /// </summary>
    public sealed class SpotifyAuth
    {
        public const int PreferredPort = 8765;
        public static readonly string RedirectUri = $"http://127.0.0.1:{PreferredPort}/callback";

        private const string Scopes =
            "streaming user-read-email user-read-private user-read-playback-state user-modify-playback-state " +
            "user-read-currently-playing user-read-recently-played playlist-read-private " +
            "playlist-read-collaborative user-library-read user-library-modify";

        private sealed class Tokens
        {
            public string Access { get; set; } = "";
            public string Refresh { get; set; } = "";
            public DateTimeOffset ExpiresAt { get; set; }
        }

        private sealed class Config
        {
            public string ClientId { get; set; } = "";
        }

        private static readonly HttpClient Http = new HttpClient { Timeout = TimeSpan.FromSeconds(20) };

        private readonly string _dir;
        private readonly Func<byte[], byte[]> _protect;
        private readonly Func<byte[], byte[]> _unprotect;
        private readonly Action<string> _openBrowser;
        private readonly string _accounts;
        private CancellationTokenSource? _login;

        public SpotifyAuth(string dir, Func<byte[], byte[]> protect, Func<byte[], byte[]> unprotect,
            Action<string> openBrowser, string accounts = "https://accounts.spotify.com")
        {
            _dir = dir;
            _protect = protect;
            _unprotect = unprotect;
            _openBrowser = openBrowser;
            _accounts = accounts;
            Directory.CreateDirectory(dir);
        }

        private string ConfigPath => Path.Combine(_dir, "config.json");
        private string TokenPath => Path.Combine(_dir, "sesion.bin");

        public string ClientId
        {
            get
            {
                try { return JsonSerializer.Deserialize<Config>(File.ReadAllText(ConfigPath))?.ClientId ?? ""; }
                catch (Exception e) when (e is IOException or JsonException or UnauthorizedAccessException) { return ""; }
            }
        }

        public bool HasSession => File.Exists(TokenPath);

        public static bool IsValidClientId(string? id)
        {
            if (id is not { Length: 32 }) return false;
            foreach (char c in id) if (!Uri.IsHexDigit(c)) return false;
            return true;
        }

        public void SetClientId(string id)
        {
            id = (id ?? "").Trim();
            if (!IsValidClientId(id))
                throw new ArgumentException("El Client ID debe tener 32 caracteres (números y letras de la a a la f).");
            if (id != ClientId) Logout();
            File.WriteAllText(ConfigPath, JsonSerializer.Serialize(new Config { ClientId = id }));
        }

        public void Logout()
        {
            CancelLogin();
            try { File.Delete(TokenPath); } catch (IOException) { }
        }

        public void CancelLogin() => _login?.Cancel();

        // ---------------------------------------------------------------- login

        public async Task LoginAsync()
        {
            string clientId = ClientId;
            if (!IsValidClientId(clientId)) throw new LoginRequiredException("Falta el Client ID.");

            CancelLogin();
            using var cts = new CancellationTokenSource(TimeSpan.FromMinutes(5));
            _login = cts;
            TcpListener listener = StartListener();
            try
            {
                int port = ((IPEndPoint)listener.LocalEndpoint).Port;
                string redirect = $"http://127.0.0.1:{port}/callback";
                string verifier = Base64Url(RandomNumberGenerator.GetBytes(64));
                string challenge = Base64Url(SHA256.HashData(Encoding.ASCII.GetBytes(verifier)));
                string state = Base64Url(RandomNumberGenerator.GetBytes(16));

                _openBrowser(_accounts + "/authorize?response_type=code" +
                    "&client_id=" + clientId +
                    "&scope=" + Uri.EscapeDataString(Scopes) +
                    "&redirect_uri=" + Uri.EscapeDataString(redirect) +
                    "&code_challenge_method=S256&code_challenge=" + challenge +
                    "&state=" + state);

                string code = await WaitForCodeAsync(listener, state, cts.Token).ConfigureAwait(false);
                Tokens t = await RequestTokensAsync(new Dictionary<string, string>
                {
                    ["grant_type"] = "authorization_code",
                    ["code"] = code,
                    ["redirect_uri"] = redirect,
                    ["client_id"] = clientId,
                    ["code_verifier"] = verifier
                }, null, cts.Token).ConfigureAwait(false);
                using (await LockAsync().ConfigureAwait(false)) Save(t);
            }
            finally
            {
                listener.Stop();
                if (ReferenceEquals(_login, cts)) _login = null;
            }
        }

        private static TcpListener StartListener()
        {
            try
            {
                var l = new TcpListener(IPAddress.Loopback, PreferredPort);
                l.Start();
                return l;
            }
            catch (SocketException)
            {
                // Puerto ocupado: con PKCE Spotify acepta cualquier puerto en 127.0.0.1.
                var l = new TcpListener(IPAddress.Loopback, 0);
                l.Start();
                return l;
            }
        }

        private static async Task<string> WaitForCodeAsync(TcpListener listener, string state, CancellationToken ct)
        {
            while (true)
            {
                using TcpClient client = await listener.AcceptTcpClientAsync(ct).ConfigureAwait(false);
                string? target;
                using var perClient = CancellationTokenSource.CreateLinkedTokenSource(ct);
                perClient.CancelAfter(TimeSpan.FromSeconds(3)); // conexiones especulativas del navegador
                NetworkStream stream = client.GetStream();
                try { target = await ReadTargetAsync(stream, perClient.Token).ConfigureAwait(false); }
                catch (Exception e) when (e is IOException || (e is OperationCanceledException && !ct.IsCancellationRequested)) { continue; }

                if (target == null || !target.StartsWith("/callback?", StringComparison.Ordinal))
                {
                    await ReplyAsync(stream, "404 Not Found", "No encontrado", ct).ConfigureAwait(false);
                    continue;
                }

                Dictionary<string, string> q = ParseQuery(target.Substring(target.IndexOf('?') + 1));
                if (!q.TryGetValue("state", out string? got) || got != state)
                {
                    await ReplyAsync(stream, "400 Bad Request", "Esta respuesta no corresponde al inicio de sesión en curso.", ct).ConfigureAwait(false);
                    continue;
                }
                if (q.TryGetValue("code", out string? code) && code.Length > 0)
                {
                    await ReplyAsync(stream, "200 OK", "Cuenta conectada. Ya puedes volver a AutoCAD y cerrar esta pestaña.", ct).ConfigureAwait(false);
                    return code;
                }
                await ReplyAsync(stream, "200 OK", "No se autorizó el acceso. Vuelve a AutoCAD para intentarlo otra vez.", ct).ConfigureAwait(false);
                throw new InvalidOperationException("No se autorizó el acceso en Spotify.");
            }
        }

        private static async Task<string?> ReadTargetAsync(NetworkStream s, CancellationToken ct)
        {
            var buf = new byte[16384];
            int n = 0;
            while (n < buf.Length)
            {
                int r = await s.ReadAsync(buf.AsMemory(n), ct).ConfigureAwait(false);
                if (r == 0) break;
                n += r;
                if (Encoding.ASCII.GetString(buf, 0, n).Contains("\r\n\r\n", StringComparison.Ordinal)) break;
            }
            string[] first = Encoding.ASCII.GetString(buf, 0, n).Split("\r\n")[0].Split(' ');
            return first.Length >= 2 && first[0] == "GET" ? first[1] : null;
        }

        private static async Task ReplyAsync(NetworkStream s, string status, string text, CancellationToken ct)
        {
            byte[] body = Encoding.UTF8.GetBytes(
                "<!doctype html><html lang=es><meta charset=utf-8><title>Panel de Spotify</title>" +
                "<body style=\"font:18px Segoe UI,sans-serif;display:grid;place-items:center;height:90vh;background:#222933;color:#e8ecf1\"><p>" +
                WebUtility.HtmlEncode(text) + "</p></body></html>");
            byte[] head = Encoding.ASCII.GetBytes($"HTTP/1.1 {status}\r\nContent-Type: text/html; charset=utf-8\r\n" +
                $"Content-Length: {body.Length}\r\nCache-Control: no-store\r\nConnection: close\r\n\r\n");
            try
            {
                await s.WriteAsync(head, ct).ConfigureAwait(false);
                await s.WriteAsync(body, ct).ConfigureAwait(false);
                await s.FlushAsync(ct).ConfigureAwait(false);
            }
            catch (IOException) { }
        }

        private static Dictionary<string, string> ParseQuery(string q)
        {
            var d = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (string part in q.Split('&'))
            {
                int i = part.IndexOf('=');
                if (i > 0) d[Uri.UnescapeDataString(part.Substring(0, i))] = Uri.UnescapeDataString(part.Substring(i + 1).Replace('+', ' '));
            }
            return d;
        }

        // --------------------------------------------------------------- tokens

        /// <summary>Devuelve un token vigente; lo renueva si caduca pronto o si <paramref name="rejected"/> es el actual.</summary>
        public async Task<AccessToken> GetAccessTokenAsync(string? rejected = null)
        {
            // El candado es un archivo: AutoCAD y Civil 3D abiertos a la vez comparten la sesión,
            // y Spotify puede cambiar el token de renovación en cada uso.
            using (await LockAsync().ConfigureAwait(false))
            {
                Tokens t = Load() ?? throw new LoginRequiredException("Conecta tu cuenta de Spotify.");
                bool fresh = t.ExpiresAt > DateTimeOffset.UtcNow.AddMinutes(2) && t.Access != rejected;
                if (!fresh)
                {
                    try
                    {
                        t = await RequestTokensAsync(new Dictionary<string, string>
                        {
                            ["grant_type"] = "refresh_token",
                            ["refresh_token"] = t.Refresh,
                            ["client_id"] = ClientId
                        }, t.Refresh, CancellationToken.None).ConfigureAwait(false);
                    }
                    catch (LoginRequiredException)
                    {
                        File.Delete(TokenPath);
                        throw;
                    }
                    Save(t);
                }
                return new AccessToken(t.Access, t.ExpiresAt);
            }
        }

        private async Task<Tokens> RequestTokensAsync(Dictionary<string, string> form, string? oldRefresh, CancellationToken ct)
        {
            using var content = new FormUrlEncodedContent(form);
            using HttpResponseMessage r = await Http.PostAsync(_accounts + "/api/token", content, ct).ConfigureAwait(false);
            string json = await r.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
            if (!r.IsSuccessStatusCode)
            {
                if (json.Contains("invalid_grant", StringComparison.Ordinal))
                    throw new LoginRequiredException("La sesión de Spotify caducó. Conéctate de nuevo.");
                if (json.Contains("invalid_client", StringComparison.Ordinal))
                    throw new LoginRequiredException("Spotify no reconoce el Client ID. Revísalo.");
                throw new HttpRequestException($"Spotify respondió {(int)r.StatusCode} al pedir la sesión.");
            }
            using JsonDocument doc = JsonDocument.Parse(json);
            JsonElement e = doc.RootElement;
            string? refresh = e.TryGetProperty("refresh_token", out JsonElement rt) ? rt.GetString() : null;
            return new Tokens
            {
                Access = e.GetProperty("access_token").GetString() ?? "",
                Refresh = string.IsNullOrEmpty(refresh) ? oldRefresh ?? "" : refresh,
                ExpiresAt = DateTimeOffset.UtcNow.AddSeconds(e.GetProperty("expires_in").GetInt32())
            };
        }

        private Tokens? Load()
        {
            try { return JsonSerializer.Deserialize<Tokens>(_unprotect(File.ReadAllBytes(TokenPath))); }
            catch (Exception e) when (e is FileNotFoundException or CryptographicException or JsonException) { return null; }
        }

        private void Save(Tokens t)
        {
            string tmp = TokenPath + ".tmp";
            File.WriteAllBytes(tmp, _protect(JsonSerializer.SerializeToUtf8Bytes(t)));
            File.Move(tmp, TokenPath, true);
        }

        private async Task<IDisposable> LockAsync()
        {
            string path = Path.Combine(_dir, "sesion.lock");
            for (int i = 0; ; i++)
            {
                try { return new FileStream(path, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None); }
                catch (IOException) when (i < 300) { await Task.Delay(100).ConfigureAwait(false); }
            }
        }

        private static string Base64Url(byte[] b) =>
            Convert.ToBase64String(b).TrimEnd('=').Replace('+', '-').Replace('/', '_');
    }
}
