// Arranca MediaBridge.exe, le envía órdenes y pasa su estado a la cinta.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace MediaRibbon
{
    internal static class Bridge
    {
        private const int MaxRestarts = 3;

        private static Control _ui; // lleva los mensajes al hilo de la interfaz
        private static Process _process;
        private static StreamWriter _input;
        private static bool _closing;
        private static int _restarts;
        private static string _pinned;
        private static List<MediaSource> _sources = new List<MediaSource>();

        /// <summary>Último error del puente, para MEDIADIAG.</summary>
        public static string LastError { get; private set; } = "";
        public static bool Running => _process != null && !_process.HasExited;
        public static IList<MediaSource> Sources => _sources;
        public static string Pinned => _pinned;

        private static string ExePath => Path.Combine(Path.GetDirectoryName(typeof(Bridge).Assembly.Location), "..", "bridge", "MediaBridge.exe");

        public static void Start()
        {
            if (Running) return;
            _closing = false;
            if (_ui == null)
            {
                _ui = new Control();
                _ui.CreateControl();
                IntPtr force = _ui.Handle; // crea la ventana en este hilo
            }
            var start = new ProcessStartInfo(Path.GetFullPath(ExePath))
            {
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardInput = true,
                RedirectStandardOutput = true,
                StandardOutputEncoding = new UTF8Encoding(false),
                StandardInputEncoding = new UTF8Encoding(false)
            };
            Process p = Process.Start(start);
            _process = p;
            _input = p.StandardInput;
            _input.AutoFlush = true;
            new Thread(() => Read(p)) { IsBackground = true, Name = "MediaBridge" }.Start();
            if (_pinned != null) Send("source " + _pinned);
        }

        public static void Stop()
        {
            _closing = true;
            try { _input?.Dispose(); } // al cerrarse la entrada, el puente termina solo
            catch (IOException) { }
            _input = null;
            _process = null;
        }

        /// <summary>Órdenes: toggle, next, previous, shuffle, repeat, seek (ms) y source (cambiar de programa).</summary>
        public static void Command(string order, double value = 0)
        {
            if (!Running) { _restarts = 0; Start(); }
            if (order == "source")
            {
                _pinned = BridgeMessage.NextSource(_sources, _pinned);
                Send(_pinned == null ? "source" : "source " + _pinned);
            }
            else Send(order == "seek" ? "seek " + (long)value : order);
        }

        private static void Send(string line)
        {
            try { _input?.Write(line + "\n"); }
            catch (IOException) { /* el puente se cerró: OnExit lo vuelve a abrir */ }
        }

        private static void Read(Process p)
        {
            try
            {
                string line;
                while ((line = p.StandardOutput.ReadLine()) != null)
                {
                    BridgeMessage m = BridgeMessage.Parse(line);
                    Post(() => Apply(m));
                }
            }
            catch (Exception e) when (e is IOException || e is ObjectDisposedException || e is InvalidOperationException ||
                                      e is System.Text.Json.JsonException || e is FormatException || e is KeyNotFoundException)
            {
                Post(() => LastError = e.Message);
            }
            Post(() => OnExit(p));
        }

        private static void Post(Action a)
        {
            try
            {
                _ui.BeginInvoke(new Action(() =>
                {
                    try { a(); }
                    catch (Exception e) { LastError = e.Message; }
                }));
            }
            catch (InvalidOperationException) { /* AutoCAD se está cerrando */ }
        }

        private static void Apply(BridgeMessage m)
        {
            if (m.Type == "error") { LastError = m.Error; return; }
            if (m.Type == "cover")
            {
                Bitmap old = NowPlayingHub.Cover;
                NowPlayingHub.Cover = null;
                old?.Dispose();
                if (m.Cover != null)
                {
                    try
                    {
                        using (var stream = new MemoryStream(m.Cover))
                        using (Image image = Image.FromStream(stream)) NowPlayingHub.Cover = Square(image);
                    }
                    catch (ArgumentException) { /* formato no reconocido: se queda la nota musical */ }
                }
            }
            else if (m.Type == "state")
            {
                _restarts = 0;
                _sources = m.Sources;
                NowPlayingHub.Current = m.State;
                if (!m.State.Active) { NowPlayingHub.Cover?.Dispose(); NowPlayingHub.Cover = null; }
            }
            NowPlayingHub.Notify();
        }

        /// <summary>Recorta la portada al centro: los videos de YouTube la envían apaisada.</summary>
        internal static Bitmap Square(Image image)
        {
            int side = Math.Min(image.Width, image.Height), size = Math.Min(side, 256);
            var bmp = new Bitmap(size, size);
            using (Graphics g = Graphics.FromImage(bmp))
            {
                g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
                g.DrawImage(image, new Rectangle(0, 0, size, size),
                    new Rectangle((image.Width - side) / 2, (image.Height - side) / 2, side, side), GraphicsUnit.Pixel);
            }
            return bmp;
        }

        private static void OnExit(Process p)
        {
            if (_closing || p != _process) return;
            _process = null;
            _input = null;
            if (_restarts++ < MaxRestarts) { Start(); return; }
            NowPlayingHub.Current = new NowPlaying { Title = "Sin conexión con Windows", Status = "Escribe MEDIADIAG para ver la causa" };
            NowPlayingHub.Notify();
        }
    }
}
