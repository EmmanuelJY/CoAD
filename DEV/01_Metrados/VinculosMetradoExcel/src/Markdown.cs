// Visor de markdown mínimo para las notas del panel (sin dependencias): títulos, negrita, cursiva, código, tachado,
// listas con viñetas, numeradas y casillas, citas, líneas, tablas y bloques de código. Devuelve controles WPF que toman
// los colores del tema (recursos dinámicos), así cambian solos con el tema claro/oscuro.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;

namespace VinculosMetradoExcel
{
    public static class Markdown
    {
        static readonly Regex ReInline = new Regex(@"(\*\*.+?\*\*|__.+?__|~~.+?~~|`.+?`|\[[^\]]+\]\([^)]+\)|\*[^*\s][^*]*?\*|(?<![A-Za-z0-9])_[^_\s][^_]*?_(?![A-Za-z0-9]))", RegexOptions.Compiled);
        static readonly Regex ReLista = new Regex(@"^(\s*)([-*+]|\d+[.)])\s+(\[[ xX]\]\s+)?(.*)$", RegexOptions.Compiled);
        static readonly Regex ReTitulo = new Regex(@"^(#{1,4})\s+(.*)$", RegexOptions.Compiled);
        static readonly Regex ReRegla = new Regex(@"^\s*([-*_])(\s*\1){2,}\s*$", RegexOptions.Compiled);
        static readonly Regex ReSeparadorTabla = new Regex(@"^\s*\|?\s*:?-{2,}:?\s*(\|\s*:?-{2,}:?\s*)*\|?\s*$", RegexOptions.Compiled);

        public static UIElement Render(string md, double tamano = 12.5)
        {
            var raiz = new StackPanel();
            if (string.IsNullOrWhiteSpace(md)) return raiz;
            var lineas = md.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
            var parrafo = new List<string>();
            void CerrarParrafo()
            {
                if (parrafo.Count == 0) return;
                raiz.Children.Add(Texto(parrafo, tamano, FontWeights.Normal, new Thickness(0, 0, 0, 5)));
                parrafo.Clear();
            }

            for (int i = 0; i < lineas.Length; i++)
            {
                var l = lineas[i];
                if (l.TrimStart().StartsWith("```"))
                {
                    CerrarParrafo();
                    var codigo = new List<string>();
                    for (i++; i < lineas.Length && !lineas[i].TrimStart().StartsWith("```"); i++) codigo.Add(lineas[i]);
                    var tb = new TextBlock { Text = string.Join("\n", codigo), FontFamily = new FontFamily("Cascadia Mono, Consolas"), FontSize = tamano - 0.5, TextWrapping = TextWrapping.Wrap };
                    tb.SetResourceReference(TextBlock.ForegroundProperty, "Texto");
                    var b = new Border { Child = tb, CornerRadius = new CornerRadius(4), Padding = new Thickness(6, 4, 6, 4), Margin = new Thickness(0, 0, 0, 5) };
                    b.SetResourceReference(Border.BackgroundProperty, "AcentoSuave");
                    raiz.Children.Add(b);
                    continue;
                }
                if (string.IsNullOrWhiteSpace(l)) { CerrarParrafo(); continue; }

                var m = ReTitulo.Match(l);
                if (m.Success)
                {
                    CerrarParrafo();
                    int n = m.Groups[1].Length;
                    raiz.Children.Add(Texto(new List<string> { m.Groups[2].Value }, tamano + (n == 1 ? 3 : n == 2 ? 1.5 : 0.5), FontWeights.SemiBold, new Thickness(0, n == 1 ? 4 : 2, 0, 3)));
                    continue;
                }
                if (ReRegla.IsMatch(l))
                {
                    CerrarParrafo();
                    var r = new Border { Height = 1, Margin = new Thickness(0, 4, 0, 6) };
                    r.SetResourceReference(Border.BackgroundProperty, "Borde");
                    raiz.Children.Add(r);
                    continue;
                }
                if (l.TrimStart().StartsWith(">"))
                {
                    CerrarParrafo();
                    var cita = new List<string>();
                    for (; i < lineas.Length && lineas[i].TrimStart().StartsWith(">"); i++) cita.Add(lineas[i].TrimStart().Substring(1).TrimStart());
                    i--;
                    var t = Texto(cita, tamano, FontWeights.Normal, new Thickness(0));
                    t.SetResourceReference(TextBlock.ForegroundProperty, "Texto2");
                    var b = new Border { Child = t, BorderThickness = new Thickness(3, 0, 0, 0), Padding = new Thickness(8, 1, 0, 1), Margin = new Thickness(0, 0, 0, 5) };
                    b.SetResourceReference(Border.BorderBrushProperty, "Borde");
                    raiz.Children.Add(b);
                    continue;
                }
                if (l.TrimStart().StartsWith("|"))
                {
                    CerrarParrafo();
                    var filas = new List<string>();
                    for (; i < lineas.Length && lineas[i].TrimStart().StartsWith("|"); i++) filas.Add(lineas[i]);
                    i--;
                    raiz.Children.Add(Tabla(filas, tamano));
                    continue;
                }
                m = ReLista.Match(l);
                if (m.Success)
                {
                    CerrarParrafo();
                    int nivel = Math.Min(4, m.Groups[1].Value.Replace("\t", "    ").Length / 2);
                    string marca = m.Groups[3].Success ? (m.Groups[3].Value.Contains("[ ]") ? "☐" : "☑") : (char.IsDigit(m.Groups[2].Value[0]) ? m.Groups[2].Value : "•");
                    var fila = new DockPanel { Margin = new Thickness(8 + nivel * 14, 0, 0, 2) };
                    var mk = new TextBlock { Text = marca, Width = marca.Length > 1 && char.IsDigit(marca[0]) ? 22 : 16, FontSize = tamano };
                    mk.SetResourceReference(TextBlock.ForegroundProperty, "Texto2");
                    DockPanel.SetDock(mk, Dock.Left);
                    fila.Children.Add(mk);
                    var cuerpo = Texto(new List<string> { m.Groups[4].Value }, tamano, FontWeights.Normal, new Thickness(0));
                    if (marca == "☑") cuerpo.TextDecorations = TextDecorations.Strikethrough;
                    fila.Children.Add(cuerpo);
                    raiz.Children.Add(fila);
                    continue;
                }
                parrafo.Add(l);
            }
            CerrarParrafo();
            return raiz;
        }

        static TextBlock Texto(List<string> lineas, double tamano, FontWeight peso, Thickness margen)
        {
            var tb = new TextBlock { TextWrapping = TextWrapping.Wrap, FontSize = tamano, FontWeight = peso, Margin = margen };
            tb.SetResourceReference(TextBlock.ForegroundProperty, "Texto");
            for (int k = 0; k < lineas.Count; k++)
            {
                if (k > 0) tb.Inlines.Add(new LineBreak());
                Inlines(tb.Inlines, lineas[k]);
            }
            return tb;
        }

        static void Inlines(InlineCollection col, string s)
        {
            int pos = 0;
            foreach (Match m in ReInline.Matches(s))
            {
                if (m.Index > pos) col.Add(new Run(s.Substring(pos, m.Index - pos)));
                var t = m.Value;
                Run r;
                if (t.StartsWith("**") || t.StartsWith("__")) r = new Run(t.Substring(2, t.Length - 4)) { FontWeight = FontWeights.Bold };
                else if (t.StartsWith("~~")) r = new Run(t.Substring(2, t.Length - 4)) { TextDecorations = TextDecorations.Strikethrough };
                else if (t.StartsWith("`"))
                {
                    r = new Run(t.Substring(1, t.Length - 2)) { FontFamily = new FontFamily("Cascadia Mono, Consolas") };
                    r.SetResourceReference(TextElement.BackgroundProperty, "AcentoSuave");
                }
                else if (t.StartsWith("["))
                {
                    int c = t.IndexOf("](", StringComparison.Ordinal);
                    r = new Run(t.Substring(1, c - 1)) { TextDecorations = TextDecorations.Underline };
                    r.SetResourceReference(TextElement.ForegroundProperty, "Acento");
                    r.ToolTip = t.Substring(c + 2, t.Length - c - 3);
                }
                else r = new Run(t.Substring(1, t.Length - 2)) { FontStyle = FontStyles.Italic };
                col.Add(r);
                pos = m.Index + m.Length;
            }
            if (pos < s.Length) col.Add(new Run(s.Substring(pos)));
        }

        static List<string> Celdas(string fila)
        {
            var t = fila.Trim();
            if (t.StartsWith("|")) t = t.Substring(1);
            if (t.EndsWith("|")) t = t.Substring(0, t.Length - 1);
            return t.Split('|').Select(x => x.Trim()).ToList();
        }

        static UIElement Tabla(List<string> filas, double tamano)
        {
            bool conEncabezado = filas.Count > 1 && ReSeparadorTabla.IsMatch(filas[1]);
            var datos = filas.Where((f, k) => !(conEncabezado && k == 1)).Select(Celdas).ToList();
            int cols = datos.Max(f => f.Count);
            var g = new Grid { Margin = new Thickness(0, 0, 0, 6) };
            for (int c = 0; c < cols; c++) g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            for (int r = 0; r < datos.Count; r++)
            {
                g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
                for (int c = 0; c < cols; c++)
                {
                    var tb = Texto(new List<string> { c < datos[r].Count ? datos[r][c] : "" }, tamano - 0.5, conEncabezado && r == 0 ? FontWeights.SemiBold : FontWeights.Normal, new Thickness(0));
                    var b = new Border { Child = tb, BorderThickness = new Thickness(0, 0, 0, 1), Padding = new Thickness(4, 2, 4, 2) };
                    b.SetResourceReference(Border.BorderBrushProperty, "Borde");
                    Grid.SetRow(b, r); Grid.SetColumn(b, c);
                    g.Children.Add(b);
                }
            }
            return g;
        }
    }
}
