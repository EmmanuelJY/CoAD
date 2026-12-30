// Clics, arrastres y dibujo del minirreproductor de la cinta.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Reflection;
using System.Windows.Forms;

namespace MediaRibbon.Pruebas
{
    internal static class PruebasMini
    {
        /// <param name="imagen">Si se indica, guarda ahí una vista previa.</param>
        public static void Ejecutar(Action<string, bool> ok, string imagen)
        {
            var ordenes = new List<string>();
            var mini = new MiniPlayer((o, v) => ordenes.Add(o + ":" + v.ToString(CultureInfo.InvariantCulture)), () => ordenes.Add("abrir"));
            var ventana = new Form { ClientSize = new Size(1400, 200), ShowInTaskbar = false };
            ventana.Controls.Add(mini);
            ventana.Show();
            mini.Size = new Size(MiniPlayer.LogicalWidth, MiniPlayer.LogicalHeight);

            void Raton(string metodo, float x, float y) =>
                typeof(MiniPlayer).GetMethod(metodo, BindingFlags.NonPublic | BindingFlags.Instance)
                    .Invoke(mini, new object[] { new MouseEventArgs(MouseButtons.Left, 1, (int)x, (int)y, 0) });
            string Clic(float x, float y)
            {
                ordenes.Clear();
                Raton("OnMouseMove", x, y);
                Raton("OnMouseDown", x, y);
                Raton("OnMouseUp", x, y);
                return string.Join(",", ordenes);
            }

            const int filas = 4;
            var hoja = new Bitmap(MiniPlayer.LogicalWidth * 2, MiniPlayer.LogicalHeight * 2 * filas);
            int fila = 0;
            void Foto()
            {
                mini.Size = new Size(MiniPlayer.LogicalWidth * 2, MiniPlayer.LogicalHeight * 2);
                mini.DrawToBitmap(hoja, new Rectangle(0, mini.Height * fila++, mini.Width, mini.Height));
                mini.Size = new Size(MiniPlayer.LogicalWidth, MiniPlayer.LogicalHeight);
            }

            NowPlayingHub.Current = new NowPlaying();
            Raton("OnMouseMove", -5, -5);
            Foto();
            ok("sin música los botones no hacen nada", Clic(361, 28) + Clic(297, 28) + Clic(425, 28) + Clic(486, 28) + Clic(607, 28) + Clic(125, 56) == "");
            ok("la portada abre YouTube Music", Clic(100, 20) == "abrir");

            NowPlaying s = NowPlayingHub.Current = new NowPlaying
            {
                Active = true, Playing = true, Title = "Una canción de prueba con título largo", Artist = "Grupo de ejemplo", Status = "Edge",
                CanToggle = true, CanNext = true, CanPrevious = true, CanSeek = true, CanShuffle = true, CanRepeat = true,
                SourceCount = 2, Position = 70000, Duration = 200000
            };
            Raton("OnMouseMove", -5, -5);
            Foto();
            ok("anterior", Clic(297, 28) == "previous:0");
            ok("reproducir o pausar", Clic(361, 28) == "toggle:0");
            ok("siguiente", Clic(425, 28) == "next:0");
            ok("aleatorio", Clic(486, 28) == "shuffle:0");
            ok("repetir", Clic(546, 28) == "repeat:0");
            ok("fuente", Clic(607, 28) == "source:0");
            ok("avanzar a la mitad", Clic(62 + 63, 56) == "seek:100000");
            s.CanSeek = s.CanShuffle = s.CanRepeat = false;
            s.SourceCount = 1;
            ok("solo lo que el programa permite", Clic(125, 56) + Clic(486, 28) + Clic(546, 28) + Clic(607, 28) == "" && Clic(425, 28) == "next:0");
            Raton("OnMouseMove", -5, -5);
            Foto();
            s.CanSeek = s.CanShuffle = s.CanRepeat = s.Shuffle = true;
            s.Repeat = 2;
            s.Playing = false;
            NowPlayingHub.Dark = false;
            Raton("OnMouseMove", 425, 28);
            Foto();
            ok("sigue el tema claro y oscuro", hoja.GetPixel(2, 20) != hoja.GetPixel(2, hoja.Height - 20));
            mini.Size = new Size(MiniPlayer.LogicalWidth * 2, MiniPlayer.LogicalHeight * 2);
            ok("clic correcto con la pantalla al 200 %", Clic(722, 56) == "toggle:0");
            NowPlayingHub.Dark = true;
            if (imagen != null) hoja.Save(imagen);
            ventana.Close();
        }
    }
}
