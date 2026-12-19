// Escritura en el Excel por COM (directiva de metrados 3.1): respaldo verificado, valor o número dentro de la fórmula, comentario y color.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace VinculosMetrado
{
    public sealed class Escritura
    {
        public DatoXl Dato;
        public double Nuevo;
        public string Comentario = "";
        public bool Pintar;                    // azul claro RGB(221,235,247): dato directo del plano
    }

    public static class ExcelCom
    {
        [DllImport("ole32.dll", CharSet = CharSet.Unicode)] static extern int CLSIDFromProgID(string progId, out Guid clsid);
        [DllImport("oleaut32.dll")] static extern int GetActiveObject(ref Guid clsid, IntPtr reservado, [MarshalAs(UnmanagedType.IUnknown)] out object obj);

        static object Activo(string progId)
        {
            if (CLSIDFromProgID(progId, out var clsid) != 0) return null;
            return GetActiveObject(ref clsid, IntPtr.Zero, out var o) == 0 ? o : null;
        }

        /// <summary>
        /// Respaldo idéntico del Excel en una carpeta "_RESPALDO_antes_vinculos_AAAAMMDD" junto al archivo, verificado por hash.
        /// Nunca sobrescribe un respaldo existente. Devuelve la ruta del respaldo.
        /// </summary>
        public static string Respaldar(string excel)
        {
            var dir = Path.Combine(Path.GetDirectoryName(excel) ?? "", "_RESPALDO_antes_vinculos_" + DateTime.Now.ToString("yyyyMMdd"));
            Directory.CreateDirectory(dir);
            var baseN = Path.GetFileNameWithoutExtension(excel);
            var ext = Path.GetExtension(excel);
            string destino = Path.Combine(dir, baseN + ext);
            for (int i = 2; File.Exists(destino); i++) destino = Path.Combine(dir, baseN + "_" + i + ext);
            using (var src = new FileStream(excel, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            using (var dst = new FileStream(destino, FileMode.CreateNew)) src.CopyTo(dst);
            if (!Hash(excel).SequenceEqual(Hash(destino))) { File.Delete(destino); throw new IOException("El respaldo no quedó idéntico al Excel; no se escribió nada."); }
            return destino;
        }

        static byte[] Hash(string ruta)
        {
            using (var fs = new FileStream(ruta, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            using (var sha = SHA256.Create()) return sha.ComputeHash(fs);
        }

        /// <summary>
        /// Escribe por COM en el libro. Si Excel ya lo tiene abierto, escribe ahí (el usuario ve el cambio y decide cuándo guardar);
        /// si no, lo abre, escribe, guarda y lo cierra. Devuelve un resumen.
        /// </summary>
        public static string Escribir(string excel, IList<Escritura> cambios)
        {
            if (cambios.Count == 0) return "Nada que escribir.";
            dynamic app = Activo("Excel.Application");
            bool nuevaApp = app == null;
            if (nuevaApp)
            {
                var t = Type.GetTypeFromProgID("Excel.Application") ?? throw new InvalidOperationException("Excel no está instalado en este PC.");
                app = Activator.CreateInstance(t);
                app.Visible = false;
                app.DisplayAlerts = false;
            }
            dynamic libro = null;
            bool abiertoPorMi = false;
            try
            {
                foreach (dynamic wb in app.Workbooks)
                    if (string.Equals((string)wb.FullName, excel, StringComparison.OrdinalIgnoreCase)) { libro = wb; break; }
                if (libro == null) { libro = app.Workbooks.Open(excel); abiertoPorMi = true; }
                int n = 0;
                foreach (var c in cambios)
                {
                    dynamic hoja = libro.Worksheets.Item(c.Dato.Hoja);
                    dynamic celda = hoja.Range(c.Dato.Ref);
                    string formula = celda.HasFormula ? (string)celda.Formula : null;
                    if (c.Dato.Sub > 0 && formula != null) celda.Formula = ReemplazarLiteral(formula, c.Dato.Sub, c.Nuevo);
                    else celda.Value2 = c.Nuevo;
                    if (!string.IsNullOrEmpty(c.Comentario))
                    {
                        try { if (celda.Comment != null) celda.Comment.Delete(); } catch { }
                        try { celda.AddComment(c.Comentario); } catch { }
                    }
                    if (c.Pintar) celda.Interior.Color = 221 + 235 * 256 + 247 * 65536;
                    n++;
                }
                if (abiertoPorMi) { libro.Save(); libro.Close(false); }
                return n + " celda(s) escritas" + (abiertoPorMi ? " y guardadas." : " en el Excel abierto (guárdalo cuando lo revises).");
            }
            finally
            {
                if (nuevaApp) { try { app.Quit(); } catch { } }
                try { if (libro != null) Marshal.FinalReleaseComObject(libro); } catch { }
                try { Marshal.FinalReleaseComObject(app); } catch { }
            }
        }

        /// <summary>Cambia el n-ésimo número escrito de una fórmula (=AVERAGE(7.36,6.94) → =AVERAGE(7.36,7.02)).</summary>
        public static string ReemplazarLiteral(string formula, int n, double valor)
        {
            int k = 0;
            var v = valor.ToString("0.####", CultureInfo.InvariantCulture);
            // mismos números que Analizador.Literales (sin los decimales de ROUND): se recorren en orden
            var lits = Analizador.Literales(formula);
            if (lits == null || n < 1 || n > lits.Count) return formula;
            return Regex.Replace(formula, @"(?<![A-Za-z_$\d.])\d+(?:\.\d+)?(?:[eE][+-]?\d+)?", m =>
            {
                if (!double.TryParse(m.Value, NumberStyles.Float, CultureInfo.InvariantCulture, out double x)) return m.Value;
                if (k < lits.Count && Math.Abs(Math.Abs(lits[k]) - x) < 1e-12) { k++; return k == n ? v : m.Value; }
                return m.Value;
            });
        }

        public static string TextoComentario(DatoXl d, Regla r, ResultadoEval e, string dwg, double? anterior) =>
            "VinculosMetrado " + DateTime.Now.ToString("yyyy-MM-dd") + "\n" +
            "Antes: " + (anterior?.ToString("0.###", CultureInfo.InvariantCulture) ?? "-") + "\n" +
            "Fuente: " + Path.GetFileName(dwg ?? "") + "\n" + r.Resumen() + "\n" + (e?.Objetos ?? 0) + " objeto(s)";
    }
}
