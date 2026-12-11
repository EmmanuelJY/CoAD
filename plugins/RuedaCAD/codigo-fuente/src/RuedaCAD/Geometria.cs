using System;

namespace RuedaCAD
{
    /// <summary>Cálculos puros (sin AutoCAD ni WPF), probados aparte.</summary>
    internal static class Geometria
    {
        /// <summary>
        /// Sector señalado por un ángulo (grados, 0 = derecha, antihorario) en una rueda de n sectores
        /// cuyo primer sector está centrado en angIni y avanza en sentido horario o antihorario.
        /// </summary>
        public static int IndiceSector(double ang, double angIni, bool horario, int n)
        {
            if (n <= 0) return -1;
            double paso = 360.0 / n;
            double rel = horario ? angIni - ang : ang - angIni;
            rel = ((rel + paso / 2) % 360 + 360) % 360;
            return (int)Math.Floor(rel / paso) % n;
        }

        /// <summary>
        /// Convierte el campo Comando en texto para la línea de comandos:
        ///  "(c:CPL)" -> "(c:CPL)\n" ;  "_ZOOM;_E;" -> "_ZOOM\n_E\n" ;  "_LINE" -> "_LINE\n" ;  "^C^C_MOVE" -> "_MOVE\n".
        /// </summary>
        public static string Macro(string comando)
        {
            string c = (comando ?? "").Trim();
            while (c.StartsWith("^C", StringComparison.OrdinalIgnoreCase)) c = c.Substring(2);
            if (c.StartsWith("(")) return c + "\n";
            c = c.Replace(";", "\n");
            if (!c.EndsWith("\n") && !c.EndsWith(" ")) c += "\n";
            return c;
        }
    }
}
