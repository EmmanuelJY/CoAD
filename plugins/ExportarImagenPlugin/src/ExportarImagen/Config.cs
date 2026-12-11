using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;

namespace ExportarImagen
{
    /// Opciones guardadas en %APPDATA%\ExportarImagen\config.txt (clave=valor)
    public sealed class Config
    {
        public string Formato = "PNG";       // SVG EMF PNG JPG
        public int Dpi = 300;
        public int Calidad = 92;
        public string EmfTipo = "Plus";      // Plus Clasico
        public string EmfTexto = "Texto";    // Texto Curvas
        public string Motor = "Rapido";      // Rapido Navegador
        public string Modo = "Contraste";    // Original Contraste Negro
        public string Fondo = "Transparente";// Transparente Blanco
        public string Grosor = "Reales";     // Reales Uniforme
        public string Excel = "Insertar";    // No Insertar Macro
        public string Macro = "RecibirImagen";
        public string Segundo = "Si";        // Si No (segundo plano)
        public string Carpeta = "";

        public static string Dir =>
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "ExportarImagen");
        static string Archivo => Path.Combine(Dir, "config.txt");

        public static Config Leer()
        {
            var c = new Config();
            try
            {
                if (!File.Exists(Archivo)) return c;
                var d = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                foreach (var l in File.ReadAllLines(Archivo))
                {
                    int i = l.IndexOf('=');
                    if (i > 0) d[l.Substring(0, i).Trim()] = l.Substring(i + 1).Trim();
                }
                string v;
                if (d.TryGetValue("Formato", out v)) c.Formato = Uno(v, "PNG", "SVG", "EMF", "PNG", "JPG");
                if (d.TryGetValue("Dpi", out v)) c.Dpi = Ent(v, 300, 96, 1200);
                if (d.TryGetValue("Calidad", out v)) c.Calidad = Ent(v, 92, 30, 100);
                if (d.TryGetValue("EmfTipo", out v)) c.EmfTipo = Uno(v, "Plus", "Plus", "Clasico");
                if (d.TryGetValue("EmfTexto", out v)) c.EmfTexto = Uno(v, "Texto", "Texto", "Curvas");
                if (d.TryGetValue("Motor", out v)) c.Motor = Uno(v, "Rapido", "Rapido", "Navegador");
                if (d.TryGetValue("Modo", out v)) c.Modo = Uno(v, "Contraste", "Original", "Contraste", "Negro");
                if (d.TryGetValue("Fondo", out v)) c.Fondo = Uno(v, "Transparente", "Transparente", "Blanco");
                if (d.TryGetValue("Grosor", out v)) c.Grosor = Uno(v, "Reales", "Reales", "Uniforme");
                if (d.TryGetValue("Excel", out v)) c.Excel = Uno(v, "Insertar", "No", "Insertar", "Macro");
                if (d.TryGetValue("Macro", out v) && v != "") c.Macro = v;
                if (d.TryGetValue("Segundo", out v)) c.Segundo = Uno(v, "Si", "Si", "No");
                if (d.TryGetValue("Carpeta", out v)) c.Carpeta = v;
                if (c.Formato == "JPG") c.Fondo = "Blanco";
            }
            catch { }
            return c;
        }

        public void Guardar()
        {
            try
            {
                Directory.CreateDirectory(Dir);
                File.WriteAllLines(Archivo, new[] {
                    "Formato=" + Formato, "Dpi=" + Dpi.ToString(CultureInfo.InvariantCulture),
                    "Calidad=" + Calidad.ToString(CultureInfo.InvariantCulture),
                    "EmfTipo=" + EmfTipo, "EmfTexto=" + EmfTexto, "Motor=" + Motor,
                    "Modo=" + Modo, "Fondo=" + Fondo, "Grosor=" + Grosor,
                    "Excel=" + Excel, "Macro=" + Macro, "Segundo=" + Segundo, "Carpeta=" + Carpeta });
            }
            catch { }
        }

        public string Ext => Formato.ToLowerInvariant();

        public string Resumen()
        {
            string s = "Formato=" + Formato;
            if (Formato == "PNG" || Formato == "JPG") s += " " + Dpi + "ppp" + (Motor == "Navegador" ? " (Edge)" : "");
            if (Formato == "JPG") s += " q" + Calidad;
            if (Formato == "EMF") s += " " + (EmfTipo == "Plus" ? "EMF+" : "clasico") + (EmfTexto == "Curvas" ? " textos-curvas" : "");
            s += "  Modo=" + Modo + "  Fondo=" + Fondo + "  Grosor=" + Grosor + "  Excel=" + Excel;
            if (Excel == "Macro") s += " (" + Macro + ")";
            if (Segundo == "Si") s += "  [segundo plano]";
            return s;
        }

        static string Uno(string v, string def, params string[] ok)
        {
            foreach (var o in ok) if (string.Equals(o, v, StringComparison.OrdinalIgnoreCase)) return o;
            return def;
        }
        static int Ent(string v, int def, int min, int max)
        {
            int n;
            return int.TryParse(v, NumberStyles.Integer, CultureInfo.InvariantCulture, out n) ? Math.Max(min, Math.Min(max, n)) : def;
        }
    }
}
