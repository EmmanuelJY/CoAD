// Minirreproductor de la cinta (WinForms, dibujado a mano). Sin dependencias de AutoCAD.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Windows.Forms;

namespace MediaRibbon
{
    /// <summary>Estado compartido entre el puente y la cinta. Solo se usa desde el hilo de la interfaz.</summary>
    internal static class NowPlayingHub
    {
        public static NowPlaying Current = new NowPlaying();
        public static Bitmap Cover;
        public static bool Dark = true;
        public static event Action Changed;
        public static void Notify() => Changed?.Invoke();
    }

    /// <summary>Minirreproductor que se aloja dentro de la pestaña de la cinta.</summary>
    internal sealed class MiniPlayer : Control
    {
        public const int LogicalWidth = 636, LogicalHeight = 66;

        private enum Part { None, Cover, Previous, Play, Next, Shuffle, Repeat, Source, Seek }

        private static readonly Dictionary<Part, RectangleF> Hit = new Dictionary<Part, RectangleF>
        {
            [Part.Cover] = new RectangleF(0, 0, 256, 46),
            [Part.Previous] = new RectangleF(268, 1, 58, 62),
            [Part.Play] = new RectangleF(328, 1, 66, 62),
            [Part.Next] = new RectangleF(396, 1, 58, 62),
            [Part.Shuffle] = new RectangleF(456, 1, 60, 62),
            [Part.Repeat] = new RectangleF(518, 1, 56, 62),
            [Part.Source] = new RectangleF(580, 1, 54, 62),
            [Part.Seek] = new RectangleF(58, 47, 134, 18)
        };
        private const float SeekX = 62, SeekW = 126, IconY = 21;

        /// <summary>Colores de la cinta de AutoCAD para cada tema.</summary>
        private sealed class Palette
        {
            public Color Back, Text, Dim, Off, Hover, HoverEdge, Press, On, Accent, Track, Line, Empty;
        }

        private static readonly Palette DarkTheme = new Palette
        {
            Back = Color.FromArgb(59, 68, 83), Text = Color.FromArgb(238, 240, 243), Dim = Color.FromArgb(180, 188, 199),
            Off = Color.FromArgb(112, 122, 137), Hover = Color.FromArgb(77, 89, 107), HoverEdge = Color.FromArgb(102, 117, 138),
            Press = Color.FromArgb(44, 52, 65), On = Color.FromArgb(48, 82, 108), Accent = Color.FromArgb(103, 184, 232),
            Track = Color.FromArgb(93, 104, 121), Line = Color.FromArgb(83, 94, 111), Empty = Color.FromArgb(46, 54, 66)
        };
        private static readonly Palette LightTheme = new Palette
        {
            Back = Color.FromArgb(245, 245, 245), Text = Color.FromArgb(38, 43, 50), Dim = Color.FromArgb(92, 100, 111),
            Off = Color.FromArgb(166, 172, 180), Hover = Color.FromArgb(222, 233, 242), HoverEdge = Color.FromArgb(166, 196, 219),
            Press = Color.FromArgb(203, 220, 233), On = Color.FromArgb(204, 227, 243), Accent = Color.FromArgb(6, 116, 176),
            Track = Color.FromArgb(200, 206, 213), Line = Color.FromArgb(208, 212, 218), Empty = Color.FromArgb(226, 230, 235)
        };
        private static Palette C => NowPlayingHub.Dark ? DarkTheme : LightTheme;

        private readonly Action<string, double> _send;
        private readonly Action _openPlayer;
        private readonly Timer _timer = new Timer { Interval = 500 };
        private readonly ToolTip _tip = new ToolTip { InitialDelay = 500, ReshowDelay = 200 };
        private Part _hover, _down;
        private double _dragSeek = -1;

        public MiniPlayer(Action<string, double> send, Action openPlayer)
        {
            _send = send;
            _openPlayer = openPlayer;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            // No toma el foco: el teclado sigue en el dibujo.
            SetStyle(ControlStyles.Selectable | ControlStyles.StandardDoubleClick, false);
            TabStop = false;
            AccessibleName = "Controles de música";
            Size = new Size(LogicalWidth, LogicalHeight);
            _timer.Tick += (_, _) => { if (NowPlayingHub.Current.Playing && Visible) Invalidate(); };
        }

        public override Size GetPreferredSize(Size proposed)
        {
            float k = DeviceDpi / 96f;
            return new Size((int)Math.Round(LogicalWidth * k), (int)Math.Round(LogicalHeight * k));
        }

        // La cinta puede crear y destruir el control varias veces: se suscribe solo mientras existe.
        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            NowPlayingHub.Changed += OnState;
            _timer.Start();
        }

        protected override void OnHandleDestroyed(EventArgs e)
        {
            NowPlayingHub.Changed -= OnState;
            _timer.Stop();
            base.OnHandleDestroyed(e);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) { NowPlayingHub.Changed -= OnState; _timer.Dispose(); _tip.Dispose(); }
            base.Dispose(disposing);
        }

        private void OnState() => Invalidate();

        protected override void WndProc(ref Message m)
        {
            const int WM_MOUSEACTIVATE = 0x21, MA_NOACTIVATE = 3;
            if (m.Msg == WM_MOUSEACTIVATE) { m.Result = (IntPtr)MA_NOACTIVATE; return; }
            base.WndProc(ref m);
        }

        // ------------------------------------------------------------- ratón

        private float Factor => Math.Max(0.1f, Math.Min(Width / (float)LogicalWidth, Height / (float)LogicalHeight));
        private float OffsetY => (Height - LogicalHeight * Factor) / 2;
        private PointF ToLogical(Point p) => new PointF(p.X / Factor, (p.Y - OffsetY) / Factor);

        private static Part At(PointF p)
        {
            foreach (KeyValuePair<Part, RectangleF> h in Hit)
                if (h.Value.Contains(p)) return IsUsable(h.Key) ? h.Key : Part.None;
            return Part.None;
        }

        private static bool IsUsable(Part p)
        {
            NowPlaying s = NowPlayingHub.Current;
            switch (p)
            {
                case Part.Cover: return true;
                case Part.Previous: return s.CanPrevious;
                case Part.Play: return s.CanToggle;
                case Part.Next: return s.CanNext;
                case Part.Shuffle: return s.CanShuffle;
                case Part.Repeat: return s.CanRepeat;
                case Part.Source: return s.SourceCount > 1;
                case Part.Seek: return s.CanSeek && s.Duration > 0;
                default: return false;
            }
        }

        private static double Ratio(float x, float start, float width) => Math.Max(0, Math.Min(1, (x - start) / width));

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left) return;
            PointF p = ToLogical(e.Location);
            _down = At(p);
            if (_down == Part.Seek) _dragSeek = Ratio(p.X, SeekX, SeekW);
            Invalidate();
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            PointF p = ToLogical(e.Location);
            if (_down == Part.Seek) { _dragSeek = Ratio(p.X, SeekX, SeekW); Invalidate(); return; }
            Part h = At(p);
            if (h == _hover) return;
            _hover = h;
            Cursor = h == Part.None ? Cursors.Default : Cursors.Hand;
            _tip.SetToolTip(this, Tip(h));
            Invalidate();
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (e.Button != MouseButtons.Left) return;
            Part pressed = _down;
            _down = Part.None;
            NowPlaying s = NowPlayingHub.Current;
            if (pressed == Part.Seek && _dragSeek >= 0)
            {
                long ms = (long)(_dragSeek * s.Duration);
                _dragSeek = -1;
                s.Position = ms;
                s.At = DateTime.UtcNow;
                _send("seek", ms);
            }
            else if (pressed != Part.None && pressed == At(ToLogical(e.Location)))
            {
                switch (pressed)
                {
                    case Part.Cover: _openPlayer(); break;
                    case Part.Previous: _send("previous", 0); break;
                    case Part.Play: _send("toggle", 0); break;
                    case Part.Next: _send("next", 0); break;
                    case Part.Shuffle: _send("shuffle", 0); break;
                    case Part.Repeat: _send("repeat", 0); break;
                    case Part.Source: _send("source", 0); break;
                }
            }
            Invalidate();
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            _hover = Part.None;
            Invalidate();
        }

        private static string Tip(Part p)
        {
            NowPlaying s = NowPlayingHub.Current;
            switch (p)
            {
                case Part.Cover: return (s.Active ? s.Title + "\n" + s.Artist + "\n" : "") + "Clic: abrir YouTube Music (MEDIAOPEN)";
                case Part.Previous: return "Anterior (MEDIAPREV)";
                case Part.Play: return (s.Playing ? "Pausar" : "Reproducir") + " (MEDIAPLAY)";
                case Part.Next: return "Siguiente (MEDIANEXT)";
                case Part.Shuffle: return s.Shuffle ? "Aleatorio: sí" : "Aleatorio: no";
                case Part.Source: return "Controlando: " + s.Status + "\nClic: cambiar de programa (MEDIASRC)";
                case Part.Repeat: return new[] { "Repetir: no", "Repetir: toda la lista", "Repetir: esta canción" }[Math.Max(0, Math.Min(2, s.Repeat))];
                case Part.Seek: return "Duración " + Time(s.Duration);
                default: return "";
            }
        }

        private static string Time(long ms) => ms >= 3600000
            ? (ms / 3600000) + ":" + (ms / 60000 % 60).ToString("00") + ":" + (ms / 1000 % 60).ToString("00")
            : (ms / 60000) + ":" + (ms / 1000 % 60).ToString("00");

        // ------------------------------------------------------------- dibujo

        protected override void OnPaintBackground(PaintEventArgs e) => e.Graphics.Clear(C.Back);

        protected override void OnPaint(PaintEventArgs e)
        {
            // Un fallo al dibujar no debe llegar nunca a AutoCAD.
            try { Draw(e.Graphics); }
            catch (Exception ex) { System.Diagnostics.Debug.WriteLine(ex); }
        }

        private void Draw(Graphics g)
        {
            NowPlaying s = NowPlayingHub.Current;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
            g.TranslateTransform(0, OffsetY);
            g.ScaleTransform(Factor, Factor);

            DrawInfo(g, s);
            using (var p = new Pen(C.Line, 1)) g.DrawLine(p, 262, 4, 262, 62);

            DrawButton(g, Part.Previous, "Anterior", false, ink => Skip(g, 297, ink, false));
            DrawButton(g, Part.Play, s.Playing ? "Pausar" : "Reproducir", false, ink =>
            {
                using (var b = new SolidBrush(s.CanToggle ? C.Accent : ink))
                {
                    if (s.Playing) { g.FillRectangle(b, 352, IconY - 11, 6, 22); g.FillRectangle(b, 364, IconY - 11, 6, 22); }
                    else g.FillPolygon(b, new[] { new PointF(352, IconY - 12), new PointF(352, IconY + 12), new PointF(372, IconY) });
                }
            });
            DrawButton(g, Part.Next, "Siguiente", false, ink => Skip(g, 425, ink, true));
            DrawButton(g, Part.Shuffle, "Aleatorio", s.Shuffle, ink => ShuffleIcon(g, 486, IconY, ink));
            DrawButton(g, Part.Repeat, s.Repeat == 2 ? "Repetir 1" : "Repetir", s.Repeat > 0, ink => RepeatIcon(g, 546, IconY, ink));
            using (var p = new Pen(C.Line, 1)) g.DrawLine(p, 577, 4, 577, 62);
            DrawButton(g, Part.Source, "Fuente", false, ink => SourceIcon(g, 607, IconY, ink));
        }

        private Color Ink(Part p) => IsUsable(p) ? C.Text : C.Off;

        /// <summary>Recuadro de botón de la cinta: al pasar el ratón, pulsado o activado.</summary>
        private void Highlight(Graphics g, Part p, bool on)
        {
            bool hover = _hover == p || _down == p;
            if (!hover && !on) return;
            RectangleF box = Hit[p];
            using (GraphicsPath path = Round(new RectangleF(box.X + 0.5f, box.Y + 0.5f, box.Width - 1, box.Height - 1), 2))
            using (var b = new SolidBrush(_down == p ? C.Press : on ? C.On : C.Hover))
            using (var edge = new Pen(on ? C.Accent : C.HoverEdge, 1))
            {
                g.FillPath(b, path);
                g.DrawPath(edge, path);
            }
        }

        private void DrawButton(Graphics g, Part p, string text, bool on, Action<Color> icon)
        {
            on = on && IsUsable(p);
            Highlight(g, p, on);
            icon(on ? C.Accent : Ink(p));
            Label(g, text, Hit[p].X + Hit[p].Width / 2, Ink(p));
        }

        private static void Label(Graphics g, string text, float center, Color color)
        {
            using (var font = new Font("Segoe UI", 12, FontStyle.Regular, GraphicsUnit.Pixel))
            using (var f = new StringFormat(StringFormat.GenericTypographic))
            using (var b = new SolidBrush(color))
                g.DrawString(text, font, b, center - g.MeasureString(text, font, 1000, f).Width / 2, 41, f);
        }

        private void DrawInfo(Graphics g, NowPlaying s)
        {
            if (_hover == Part.Cover)
                using (GraphicsPath path = Round(new RectangleF(0.5f, 0.5f, 255, 65), 2))
                using (var b = new SolidBrush(C.Hover)) g.FillPath(b, path);

            var box = new RectangleF(4, 7, 50, 50);
            Bitmap cover = NowPlayingHub.Cover;
            if (cover != null) g.DrawImage(cover, box);
            else
            {
                using (var b = new SolidBrush(C.Empty)) g.FillRectangle(b, box);
                using (var b = new SolidBrush(C.Dim))
                {
                    g.FillEllipse(b, 20, 36, 10, 8);
                    g.FillRectangle(b, 27.5f, 19, 2.6f, 21);
                    g.FillPolygon(b, new[] { new PointF(27.5f, 19), new PointF(38, 21.5f), new PointF(38, 27), new PointF(27.5f, 24.5f) });
                }
            }
            using (var edge = new Pen(C.Line, 1)) g.DrawRectangle(edge, box.X, box.Y, box.Width, box.Height);

            const float x = 62, width = 190;
            using (var bold = new Font("Segoe UI", 12, FontStyle.Bold, GraphicsUnit.Pixel))
            using (var regular = new Font("Segoe UI", 12, FontStyle.Regular, GraphicsUnit.Pixel))
            using (var small = new Font("Segoe UI", 11, FontStyle.Regular, GraphicsUnit.Pixel))
            using (var f = new StringFormat(StringFormat.GenericTypographic))
            using (var text = new SolidBrush(C.Text))
            using (var dim = new SolidBrush(C.Dim))
            using (var status = new SolidBrush(s.Active ? C.Accent : C.Dim))
            {
                f.FormatFlags |= StringFormatFlags.NoWrap;
                g.DrawString(Fit(g, s.Title, bold, width, f), bold, text, x, 0, f);
                if (!s.Active)
                {
                    g.DrawString(Fit(g, s.Status, regular, width, f), regular, dim, x, 16, f);
                    Bar(g, SeekX, 56, SeekW, 0, false);
                    return;
                }
                g.DrawString(Fit(g, s.Artist, regular, width, f), regular, dim, x, 16, f);
                Speaker(g, x, 40, 0.7f, C.Accent, s.Playing ? 2 : 0, false);
                g.DrawString(Fit(g, s.Status, small, width - 16, f), small, status, x + 16, 32, f);

                if (s.Duration <= 0) return; // emisoras y directos no tienen duración
                double pos = _dragSeek >= 0 ? _dragSeek : s.PositionNow / (double)s.Duration;
                Bar(g, SeekX, 56, SeekW, pos, s.CanSeek);
                g.DrawString(Time((long)(pos * s.Duration)) + "/" + Time(s.Duration), small, dim, SeekX + SeekW + 7, 48, f);
            }
        }

        private static void Skip(Graphics g, float x, Color c, bool forward)
        {
            float d = forward ? 1 : -1;
            using (var b = new SolidBrush(c))
            {
                g.FillRectangle(b, forward ? x + 7 : x - 10, IconY - 9, 3, 18);
                g.FillPolygon(b, new[] { new PointF(x - 9 * d, IconY - 9), new PointF(x - 9 * d, IconY + 9), new PointF(x + 6 * d, IconY) });
            }
        }

        private static void ShuffleIcon(Graphics g, float x, float y, Color c)
        {
            using (var p = Pen(c, 2))
            using (var b = new SolidBrush(c))
            {
                g.DrawLines(p, new[] { new PointF(x - 11, y - 6), new PointF(x - 6, y - 6), new PointF(x + 3, y + 6), new PointF(x + 6, y + 6) });
                g.DrawLines(p, new[] { new PointF(x - 11, y + 6), new PointF(x - 6, y + 6), new PointF(x - 3.6f, y + 2.8f) });
                g.DrawLines(p, new[] { new PointF(x + 0.6f, y - 2.8f), new PointF(x + 3, y - 6), new PointF(x + 6, y - 6) });
                foreach (float dy in new[] { -6f, 6f })
                    g.FillPolygon(b, new[] { new PointF(x + 6, y + dy - 4.5f), new PointF(x + 6, y + dy + 4.5f), new PointF(x + 12, y + dy) });
            }
        }

        private static void SourceIcon(Graphics g, float x, float y, Color c)
        {
            using (var p = Pen(c, 1.8f))
            using (var b = new SolidBrush(c))
            {
                g.DrawRectangle(p, x - 11, y - 9, 22, 17);
                g.DrawLine(p, x - 11, y - 4, x + 11, y - 4);
                g.FillPolygon(b, new[] { new PointF(x - 2.5f, y - 1.5f), new PointF(x - 2.5f, y + 5.5f), new PointF(x + 4, y + 2) });
            }
        }

        /// <summary>Recorta el texto con puntos suspensivos si no cabe en el ancho dado.</summary>
        private static string Fit(Graphics g, string text, Font font, float width, StringFormat f)
        {
            if (g.MeasureString(text, font, 10000, f).Width <= width) return text;
            int low = 0, high = text.Length;
            while (low < high)
            {
                int mid = (low + high + 1) / 2;
                if (g.MeasureString(text.Substring(0, mid).TrimEnd() + "…", font, 10000, f).Width <= width) low = mid;
                else high = mid - 1;
            }
            if (low > 0 && char.IsHighSurrogate(text[low - 1])) low--; // no partir un emoji
            return text.Substring(0, low).TrimEnd() + "…";
        }

        private static void Speaker(Graphics g, float x, float cy, float k, Color c, int waves, bool cross = true)
        {
            using (var b = new SolidBrush(c))
                g.FillPolygon(b, new[]
                {
                    new PointF(x, cy - 2.8f * k), new PointF(x + 3.6f * k, cy - 2.8f * k), new PointF(x + 8.6f * k, cy - 7 * k),
                    new PointF(x + 8.6f * k, cy + 7 * k), new PointF(x + 3.6f * k, cy + 2.8f * k), new PointF(x, cy + 2.8f * k)
                });
            using (var p = Pen(c, 1.6f * k))
            {
                if (waves >= 1) g.DrawArc(p, x + 6 * k, cy - 3.6f * k, 7 * k, 7.2f * k, -55, 110);
                if (waves >= 2) g.DrawArc(p, x + 4 * k, cy - 7 * k, 13 * k, 14 * k, -55, 110);
                if (waves == 0 && cross)
                {
                    g.DrawLine(p, x + 11.5f * k, cy - 2.8f * k, x + 17 * k, cy + 2.8f * k);
                    g.DrawLine(p, x + 17 * k, cy - 2.8f * k, x + 11.5f * k, cy + 2.8f * k);
                }
            }
        }

        private static void RepeatIcon(Graphics g, float x, float y, Color c)
        {
            using (var p = Pen(c, 2))
            using (var b = new SolidBrush(c))
            {
                g.DrawLines(p, new[] { new PointF(x - 10, y - 1), new PointF(x - 10, y - 6), new PointF(x + 5, y - 6) });
                g.DrawLines(p, new[] { new PointF(x + 10, y + 1), new PointF(x + 10, y + 6), new PointF(x - 5, y + 6) });
                g.FillPolygon(b, new[] { new PointF(x + 5, y - 10.5f), new PointF(x + 5, y - 1.5f), new PointF(x + 11, y - 6) });
                g.FillPolygon(b, new[] { new PointF(x - 5, y + 10.5f), new PointF(x - 5, y + 1.5f), new PointF(x - 11, y + 6) });
            }
        }

        private static void Bar(Graphics g, float x, float cy, float w, double value, bool handle)
        {
            float v = (float)(w * Math.Max(0, Math.Min(1, value)));
            using (var b = new SolidBrush(C.Track)) g.FillRectangle(b, x, cy - 1.5f, w, 3);
            using (var b = new SolidBrush(C.Accent)) g.FillRectangle(b, x, cy - 1.5f, v, 3);
            // Tirador rectangular, como los deslizadores de la cinta.
            if (handle) using (var b = new SolidBrush(C.Text)) g.FillRectangle(b, x + v - 2.5f, cy - 6, 5, 12);
        }

        private static Pen Pen(Color c, float w) => new Pen(c, w) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round };

        private static GraphicsPath Round(RectangleF r, float d)
        {
            d *= 2;
            var p = new GraphicsPath();
            p.AddArc(r.X, r.Y, d, d, 180, 90);
            p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }
    }
}
