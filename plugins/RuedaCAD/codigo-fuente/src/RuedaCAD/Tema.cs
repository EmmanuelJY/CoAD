using System;
using System.Windows.Media;

namespace RuedaCAD
{
    /// <summary>Colores de la rueda, a juego con los temas oscuro y claro de AutoCAD.</summary>
    internal sealed class Tema
    {
        public Brush Sombra0, Fondo, Sector, SectorBorde, SectorHover, SectorHoverBorde, Texto, TextoSuave,
                     TextoHover, Hub, HubBorde, Acento, AcentoSuave, Insignia;
        public Color AcentoColor;

        public static Tema Crear(string nombre, string acento, double opacidad)
        {
            bool oscuro = true;
            string n = (nombre ?? "Auto").Trim().ToLowerInvariant();
            if (n == "claro" || n == "light") oscuro = false;
            else if (n == "auto")
            {
                try
                {
                    object v = Autodesk.AutoCAD.ApplicationServices.Core.Application.GetSystemVariable("COLORTHEME");
                    oscuro = Convert.ToInt32(v) == 0;
                }
                catch { }
            }
            Color ac = Parse(acento, Color.FromRgb(0x06, 0x96, 0xD7));
            byte a = (byte)Math.Round(255 * Math.Max(0.3, Math.Min(1, opacidad)));
            var t = new Tema { AcentoColor = ac };
            t.Acento = B(ac);
            t.AcentoSuave = B(Color.FromArgb(0x55, ac.R, ac.G, ac.B));
            t.SectorHover = B(Color.FromArgb(0xE6, ac.R, ac.G, ac.B));
            t.SectorHoverBorde = B(Lighten(ac, 0.35));
            t.TextoHover = B(Colors.White);
            if (oscuro)
            {
                t.Fondo = B(Color.FromArgb(a, 0x1B, 0x20, 0x27));
                t.Sector = B(Color.FromArgb(a, 0x2E, 0x35, 0x40));
                t.SectorBorde = B(Color.FromArgb(0xFF, 0x46, 0x50, 0x5E));
                t.Texto = B(Color.FromRgb(0xE6, 0xE9, 0xED));
                t.TextoSuave = B(Color.FromRgb(0x98, 0xA2, 0xAF));
                t.Hub = B(Color.FromArgb(a, 0x23, 0x29, 0x31));
                t.HubBorde = B(Color.FromRgb(0x3B, 0x44, 0x52));
                t.Insignia = B(Color.FromRgb(0x7D, 0x88, 0x96));
                t.Sombra0 = B(Color.FromArgb(0x70, 0, 0, 0));
            }
            else
            {
                t.Fondo = B(Color.FromArgb(a, 0xE4, 0xE7, 0xEB));
                t.Sector = B(Color.FromArgb(a, 0xFB, 0xFC, 0xFD));
                t.SectorBorde = B(Color.FromRgb(0xC3, 0xC9, 0xD1));
                t.Texto = B(Color.FromRgb(0x1F, 0x24, 0x2B));
                t.TextoSuave = B(Color.FromRgb(0x5E, 0x67, 0x73));
                t.Hub = B(Color.FromArgb(a, 0xF3, 0xF4, 0xF6));
                t.HubBorde = B(Color.FromRgb(0xC3, 0xC9, 0xD1));
                t.Insignia = B(Color.FromRgb(0x7A, 0x84, 0x90));
                t.Sombra0 = B(Color.FromArgb(0x40, 0, 0, 0));
            }
            return t;
        }

        /// <summary>Tema de la configuración, con el acento de la rueda (si tiene) y los colores propios de Apariencia.Colores.</summary>
        public static Tema Crear(Config c, string acentoRueda)
        {
            var t = Crear(c.Tema, string.IsNullOrWhiteSpace(acentoRueda) ? c.ColorAcento : acentoRueda, c.Opacidad);
            byte a = (byte)Math.Round(255 * Math.Max(0.3, Math.Min(1, c.Opacidad)));
            Brush Col(string k, Brush def, bool conOpacidad)
            {
                if (c.Colores == null || !c.Colores.TryGetValue(k, out string v) || string.IsNullOrWhiteSpace(v)) return def;
                var x = Parse(v, Colors.Transparent);
                if (x.A == 0 && x != Colors.Transparent) return def;
                if (conOpacidad && v.Trim().Length <= 7) x = Color.FromArgb(a, x.R, x.G, x.B);
                return B(x);
            }
            t.Fondo = Col("Fondo", t.Fondo, true);
            t.Sector = Col("Sector", t.Sector, true);
            t.SectorBorde = Col("Borde", t.SectorBorde, false);
            t.Texto = Col("Texto", t.Texto, false);
            t.TextoSuave = Col("TextoSuave", t.TextoSuave, false);
            t.Insignia = Col("TextoSuave", t.Insignia, false);
            t.Hub = Col("Centro", t.Hub, true);
            t.SectorHover = Col("Hover", t.SectorHover, false);
            return t;
        }

        /// <summary>Clave que cambia cuando cambia algo que afecta a los colores (para la caché de ruedas).</summary>
        public static string Clave(Config c)
        {
            string tema = c.Tema;
            if ((tema ?? "").Trim().Equals("auto", StringComparison.OrdinalIgnoreCase))
                try { tema = "auto" + Convert.ToInt32(Autodesk.AutoCAD.ApplicationServices.Core.Application.GetSystemVariable("COLORTHEME")); } catch { }
            return tema;
        }

        public static Color Parse(string s, Color def)
        {
            if (string.IsNullOrWhiteSpace(s)) return def;
            try { return (Color)ColorConverter.ConvertFromString(s.Trim()); }
            catch { return def; }
        }

        private static Color Lighten(Color c, double f) =>
            Color.FromRgb((byte)(c.R + (255 - c.R) * f), (byte)(c.G + (255 - c.G) * f), (byte)(c.B + (255 - c.B) * f));

        public static SolidColorBrush B(Color c)
        {
            var b = new SolidColorBrush(c);
            b.Freeze();
            return b;
        }
    }
}
