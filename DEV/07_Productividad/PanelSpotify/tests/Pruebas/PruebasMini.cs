// Clics, arrastres y dibujo del minirreproductor de la cinta.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Reflection;
using System.Windows.Forms;

namespace PanelSpotify.Pruebas
{
    internal static class PruebasMini
    {
        private static int _fallos;

        private static void Ok(string nombre, bool bien)
        {
            Console.WriteLine((bien ? "OK    " : "FALLA ") + nombre);
            if (!bien) _fallos++;
        }

        /// <param name="imagen">Si se indica, guarda ahí una vista previa en tema oscuro y claro.</param>
        public static int Ejecutar(string? imagen)
        {
            var ordenes = new List<string>();
            using var mini = new MiniPlayer(
                (orden, valor) => ordenes.Add(orden + ":" + Math.Round(valor, 2).ToString(CultureInfo.InvariantCulture)),
                () => ordenes.Add("panel"));
            using var ventana = new Form { ClientSize = new Size(1400, 200), ShowInTaskbar = false };
            ventana.Controls.Add(mini);
            ventana.Show();
            mini.Size = new Size(MiniPlayer.LogicalWidth, MiniPlayer.LogicalHeight);

            void Raton(string metodo, float x, float y) =>
                typeof(MiniPlayer).GetMethod(metodo, BindingFlags.NonPublic | BindingFlags.Instance)!
                    .Invoke(mini, new object[] { new MouseEventArgs(MouseButtons.Left, 1, (int)x, (int)y, 0) });
            string Clic(float x, float y)
            {
                ordenes.Clear();
                Raton("OnMouseMove", x, y);
                Raton("OnMouseDown", x, y);
                Raton("OnMouseUp", x, y);
                return string.Join(",", ordenes);
            }

            Ok("sin música no se puede guardar", Clic(297, 28) == "");
            Ok("sin música sí se puede reproducir", Clic(524, 28) == "toggle:0");
            Ok("la portada abre el panel", Clic(100, 20) == "panel");

            NowPlayingHub.Current = new NowPlaying
            {
                Active = true, Playing = true, Title = "Una canción de prueba con título largo", Artist = "Grupo de ejemplo",
                Status = "AutoCAD (panel)", Duration = 200000, Position = 70000, Volume = 0.7
            };
            NowPlayingHub.Notify();
            Ok("guardar", Clic(297, 28) == "like:0");
            Ok("silenciar", Clic(346, 21) == "mute:0");
            Ok("anterior", Clic(460, 28) == "prev:0");
            Ok("siguiente", Clic(588, 28) == "next:0");
            Ok("repetir", Clic(646, 28) == "repeat:0");
            Ok("avanzar a la mitad", Clic(62 + 63, 56) == "seek:100000");
            Ok("volumen al 50 %", Clic(394, 21) == "volume:0.5");
            mini.Size = new Size(MiniPlayer.LogicalWidth * 2, MiniPlayer.LogicalHeight * 2);
            Ok("clic correcto con la pantalla al 200 %", Clic(1048, 56) == "toggle:0");

            Raton("OnMouseMove", -5, -5);
            using var hoja = new Bitmap(mini.Width, mini.Height * 2);
            foreach (bool oscuro in new[] { true, false })
            {
                NowPlayingHub.Dark = oscuro;
                mini.DrawToBitmap(hoja, new Rectangle(0, oscuro ? 0 : mini.Height, mini.Width, mini.Height));
            }
            Ok("sigue el tema claro y oscuro", hoja.GetPixel(2, mini.Height / 2) != hoja.GetPixel(2, mini.Height * 3 / 2));
            if (imagen != null) hoja.Save(imagen);
            return _fallos;
        }
    }
}
