// Lectura de progresivas y listas numéricas. Sin dependencias de AutoCAD, para probarla aparte.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;

namespace Civil3DMcp
{
    public static class Stations
    {
        private static readonly Regex Plus = new Regex(@"^\s*(-?)(\d+)\+(\d+)(\.\d+)?\s*$");

        /// <summary>1250.5, "1250.5" o "1+250.50". Los dígitos tras el '+' dan la base (3 = métrico, 2 = imperial).</summary>
        public static double Parse(object v)
        {
            if (v is string s)
            {
                var m = Plus.Match(s);
                if (m.Success)
                {
                    double val = double.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture) * Math.Pow(10, m.Groups[3].Length)
                               + double.Parse(m.Groups[3].Value + m.Groups[4].Value, CultureInfo.InvariantCulture);
                    return m.Groups[1].Value == "-" ? -val : val;
                }
                if (double.TryParse(s.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out double d)) return d;
            }
            else if (v is double || v is long || v is int) return Convert.ToDouble(v, CultureInfo.InvariantCulture);
            throw new ArgumentException("Progresiva no válida: " + (v ?? "(vacía)"));
        }

        /// <summary>De 'from' a 'to' cada 'step', incluyendo siempre el final.</summary>
        public static List<double> Range(double from, double to, double step, int max = 5000)
        {
            if (step <= 0) throw new ArgumentException("El intervalo debe ser mayor que 0.");
            if (to < from) throw new ArgumentException("La progresiva final es menor que la inicial.");
            if ((to - from) / step > max) throw new ArgumentException("Demasiadas progresivas (máximo " + max + "). Aumenta el intervalo.");
            var list = new List<double>();
            for (int i = 0; from + i * step < to - 1e-6; i++) list.Add(from + i * step);
            list.Add(to);
            return list;
        }
    }
}
