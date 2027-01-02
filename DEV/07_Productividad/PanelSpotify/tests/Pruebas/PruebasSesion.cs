// Inicio de sesión y renovación contra un servidor de cuentas simulado.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;
using System.Web;

namespace PanelSpotify.Pruebas
{
    internal static class PruebasSesion
    {
        private const string Servidor = "http://127.0.0.1:9911";

        // Lo que recuerda el servidor y el navegador simulados.
        private static string _challenge = "", _redirect = "", _vigente = "R0", _modo = "ok", _pagina = "";
        private static bool _revocada;
        private static int _renovaciones, _fallos;
        private static readonly List<string> Respuestas = new List<string>();

        public static int Ejecutar() => Task.Run(EjecutarAsync).GetAwaiter().GetResult();

        private static void Ok(string nombre, bool bien)
        {
            Console.WriteLine((bien ? "OK    " : "FALLA ") + nombre);
            if (!bien) _fallos++;
        }

        private static async Task<int> EjecutarAsync()
        {
            using var servidor = new HttpListener();
            servidor.Prefixes.Add(Servidor + "/");
            servidor.Start();
            _ = AtenderAsync(servidor);

            string carpeta = Path.Combine(Path.GetTempPath(), "PanelSpotify-" + Guid.NewGuid().ToString("N"));
            byte[] Cifrar(byte[] b) => b.Select(x => (byte)(x ^ 90)).ToArray();
            SpotifyAuth Nueva() => new SpotifyAuth(carpeta, Cifrar, Cifrar, Navegador, Servidor);
            try
            {
                SpotifyAuth a = Nueva();
                Ok("Client ID no válido rechazado", Lanza<ArgumentException>(() => a.SetClientId("corto")));
                a.SetClientId(" " + new string('a', 32) + " ");
                Ok("Client ID guardado", Nueva().ClientId == new string('a', 32));

                await a.LoginAsync();
                Ok("inicio de sesión con PKCE", a.HasSession && (await a.GetAccessTokenAsync()).Token == "A0");
                Ok("favicon y estado falso descartados", string.Join(",", Respuestas) == "404,400");
                await Task.Delay(200);
                Ok("página final", _pagina.Contains("Cuenta conectada"));

                AccessToken[] t = await Task.WhenAll(Enumerable.Range(0, 6).Select(_ => Nueva().GetAccessTokenAsync("A0")));
                Ok("dos programas a la vez: una sola renovación", _renovaciones == 1 && t.All(x => x.Token == "A1"));
                Ok("la sesión no queda en texto plano", !File.ReadAllText(Path.Combine(carpeta, "sesion.bin")).Contains("A1"));

                var ocupado = new TcpListener(IPAddress.Loopback, SpotifyAuth.PreferredPort);
                ocupado.Start();
                await a.LoginAsync();
                ocupado.Stop();
                Ok("puerto ocupado: usa otro", !_redirect.Contains(":" + SpotifyAuth.PreferredPort + "/"));

                _modo = "negar";
                Ok("permiso denegado", await LanzaAsync<InvalidOperationException>(a.LoginAsync()));
                _modo = "nada";
                Task espera = a.LoginAsync();
                await Task.Delay(100);
                a.CancelLogin();
                Ok("cancelar", await LanzaAsync<OperationCanceledException>(espera));
                _revocada = true;
                Ok("sesión caducada: pide entrar de nuevo", await LanzaAsync<LoginRequiredException>(a.GetAccessTokenAsync("A0")) && !a.HasSession);
            }
            finally { if (Directory.Exists(carpeta)) Directory.Delete(carpeta, true); }
            return _fallos;
        }

        private static async Task AtenderAsync(HttpListener servidor)
        {
            while (true)
            {
                HttpListenerContext c;
                try { c = await servidor.GetContextAsync(); }
                catch (Exception e) when (e is HttpListenerException or ObjectDisposedException) { return; }
                var f = HttpUtility.ParseQueryString(await new StreamReader(c.Request.InputStream).ReadToEndAsync());
                string json = "{\"error\":\"invalid_grant\"}";
                bool bien;
                if (f["grant_type"] == "authorization_code")
                {
                    string h = Convert.ToBase64String(SHA256.HashData(Encoding.ASCII.GetBytes(f["code_verifier"] ?? "")))
                        .TrimEnd('=').Replace('+', '-').Replace('/', '_');
                    bien = h == _challenge && f["redirect_uri"] == _redirect && f["code"] == "abc+1";
                    if (bien) json = "{\"access_token\":\"A0\",\"refresh_token\":\"R0\",\"expires_in\":3600}";
                }
                else
                {
                    bien = !_revocada && f["refresh_token"] == _vigente;
                    if (bien)
                    {
                        _vigente = "R" + ++_renovaciones; // Spotify puede cambiarlo en cada uso
                        await Task.Delay(150);
                        json = "{\"access_token\":\"A" + _renovaciones + "\",\"refresh_token\":\"" + _vigente + "\",\"expires_in\":3600}";
                    }
                }
                c.Response.StatusCode = bien ? 200 : 400;
                c.Response.OutputStream.Write(Encoding.UTF8.GetBytes(json));
                c.Response.Close();
            }
        }

        private static void Navegador(string url)
        {
            var q = HttpUtility.ParseQueryString(new Uri(url).Query);
            _challenge = q["code_challenge"] ?? "";
            _redirect = q["redirect_uri"] ?? "";
            string estado = q["state"] ?? "";
            if (_modo == "nada") return;
            _ = Task.Run(async () =>
            {
                int puerto = new Uri(_redirect).Port;
                using var muda = new TcpClient("127.0.0.1", puerto); // conexión especulativa que no envía nada
                using var http = new HttpClient();
                Respuestas.Add(((int)(await http.GetAsync("http://127.0.0.1:" + puerto + "/favicon.ico")).StatusCode).ToString());
                Respuestas.Add(((int)(await http.GetAsync(_redirect + "?code=falso&state=x")).StatusCode).ToString());
                _pagina = await http.GetStringAsync(_redirect + (_modo == "negar" ? "?error=access_denied" : "?code=abc%2B1") + "&state=" + estado);
            });
        }

        private static bool Lanza<T>(Action a) where T : Exception
        {
            try { a(); return false; } catch (T) { return true; }
        }

        private static async Task<bool> LanzaAsync<T>(Task t) where T : Exception
        {
            try { await t; return false; } catch (T) { return true; }
        }
    }
}
