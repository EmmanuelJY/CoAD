using System;
using System.Collections.Generic;
using System.Globalization;

namespace RuedaCAD
{
    /// <summary>Tecla o botón que abre una rueda: "Tab", "Shift+Tab", "Ctrl+Space", "F3", "Raton4", "VK:0xDC"...</summary>
    internal sealed class Disparador
    {
        public int Vk;            // tecla virtual (0 si es un botón del ratón)
        public int XBoton;        // 1 = Raton4 (XButton1), 2 = Raton5 (XButton2)
        public bool Ctrl, Shift, Alt;
        public string Rueda;      // null = rueda según contexto
        public string Texto;

        public static Disparador Parse(string spec, string rueda)
        {
            if (string.IsNullOrWhiteSpace(spec)) return null;
            var d = new Disparador { Rueda = rueda, Texto = spec.Trim() };
            foreach (var raw in spec.Split('+'))
            {
                string t = raw.Trim();
                string u = t.ToUpperInvariant();
                if (u.Length == 0) continue;
                if (u == "CTRL" || u == "CONTROL") { d.Ctrl = true; continue; }
                if (u == "SHIFT" || u == "MAYUS" || u == "MAYÚS") { d.Shift = true; continue; }
                if (u == "ALT") { d.Alt = true; continue; }
                if (u == "RATON4" || u == "RATÓN4" || u == "XBUTTON1" || u == "MOUSE4") { d.XBoton = 1; continue; }
                if (u == "RATON5" || u == "RATÓN5" || u == "XBUTTON2" || u == "MOUSE5") { d.XBoton = 2; continue; }
                int vk = VkDe(u, t);
                if (vk == 0) return null;
                d.Vk = vk;
            }
            return d.Vk != 0 || d.XBoton != 0 ? d : null;
        }

        private static readonly Dictionary<string, int> Nombres = new Dictionary<string, int>
        {
            ["TAB"] = 0x09, ["SPACE"] = 0x20, ["ESPACIO"] = 0x20, ["ENTER"] = 0x0D,
            ["`"] = 0xC0, ["º"] = 0xDC, ["ª"] = 0xDC, ["\\"] = 0xDC, ["|"] = 0xDC,
            ["INSERT"] = 0x2D, ["INS"] = 0x2D, ["HOME"] = 0x24, ["INICIO"] = 0x24, ["END"] = 0x23, ["FIN"] = 0x23,
            ["PAUSE"] = 0x13, ["PAUSA"] = 0x13, ["SCROLLLOCK"] = 0x91, ["APPS"] = 0x5D, ["MENU"] = 0x5D,
        };

        private static int VkDe(string u, string original)
        {
            if (Nombres.TryGetValue(u, out int v)) return v;
            if (Nombres.TryGetValue(original, out v)) return v;
            if (u.StartsWith("VK:"))
            {
                string n = u.Substring(3).Replace("0X", "");
                return int.TryParse(n, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out v) ? v : 0;
            }
            if (u.Length >= 2 && u[0] == 'F' && int.TryParse(u.Substring(1), out int f) && f >= 1 && f <= 24) return 0x6F + f;
            if (u.Length == 1 && ((u[0] >= 'A' && u[0] <= 'Z') || (u[0] >= '0' && u[0] <= '9'))) return u[0];
            return 0;
        }

        public bool ModsOk() =>
            Ctrl == Native.KeyDown(Native.VK_CONTROL) &&
            Shift == Native.KeyDown(Native.VK_SHIFT) &&
            Alt == Native.KeyDown(Native.VK_MENU);
    }
}
