// Visor y editor visual de markdown para las notas del panel (sin dependencias):
//  · Render(): visor compacto para tarjetas de historial (títulos, negrita, cursiva, código, tachado, listas,
//    casillas clicables, citas/callouts, tablas y bloques de código).
//  · AFlujo() / DesdeFlujo(): conversión bidireccional Markdown básico ⇄ FlowDocument para edición visual
//    directa en RichTextBox (estilo Notion/OneNote) guardando Markdown estándar limpio.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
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
        static readonly Regex ReCallout = new Regex(@"^\[!(NOTA|NOTE|TIP|IMPORTANTE|IMPORTANT|ALERTA|WARNING|CAUTION|PENDIENTE)\]\s*(.*)$", RegexOptions.IgnoreCase | RegexOptions.Compiled);

        /// <summary>Alterna la n-ésima casilla (- [ ] / - [x]) dentro de un texto Markdown y devuelve el texto actualizado.</summary>
        public static string AlternarCasilla(string md, int indiceCasilla, bool marcada)
        {
            if (string.IsNullOrEmpty(md) || indiceCasilla < 0) return md ?? "";
            var lineas = md.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
            int idx = 0;
            bool enCodigo = false;
            for (int i = 0; i < lineas.Length; i++)
            {
                if (lineas[i].TrimStart().StartsWith("```")) { enCodigo = !enCodigo; continue; }
                if (enCodigo) continue;
                var m = ReLista.Match(lineas[i]);
                if (m.Success && m.Groups[3].Success)
                {
                    if (idx == indiceCasilla)
                    {
                        var pref = m.Groups[1].Value + m.Groups[2].Value + " " + (marcada ? "[x] " : "[ ] ");
                        lineas[i] = pref + m.Groups[4].Value;
                        break;
                    }
                    idx++;
                }
            }
            return string.Join("\n", lineas);
        }

        public static UIElement Render(string md, double tamano = 12.5, Action<int, bool> alAlternarCasilla = null)
        {
            var raiz = new StackPanel();
            if (string.IsNullOrWhiteSpace(md)) return raiz;
            var lineas = md.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
            var parrafo = new List<string>();
            int indiceCasilla = 0;

            void CerrarParrafo()
            {
                if (parrafo.Count == 0) return;
                raiz.Children.Add(Texto(parrafo, tamano, FontWeights.Normal, new Thickness(0, 0, 0, 6)));
                parrafo.Clear();
            }

            for (int i = 0; i < lineas.Length; i++)
            {
                var l = lineas[i];
                if (l.TrimStart().StartsWith("```"))
                {
                    CerrarParrafo();
                    var lang = l.Trim().Length > 3 ? l.Trim().Substring(3).Trim() : "";
                    var codigo = new List<string>();
                    for (i++; i < lineas.Length && !lineas[i].TrimStart().StartsWith("```"); i++) codigo.Add(lineas[i]);
                    var spCod = new StackPanel();
                    if (lang.Length > 0)
                    {
                        var tl = new TextBlock { Text = lang.ToUpperInvariant(), FontSize = 9.5, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 3), Opacity = 0.7 };
                        tl.SetResourceReference(TextBlock.ForegroundProperty, "Texto2");
                        spCod.Children.Add(tl);
                    }
                    var tb = new TextBlock { Text = string.Join("\n", codigo), FontFamily = new FontFamily("Cascadia Mono, Consolas"), FontSize = tamano - 0.5, TextWrapping = TextWrapping.Wrap };
                    tb.SetResourceReference(TextBlock.ForegroundProperty, "Texto");
                    spCod.Children.Add(tb);
                    var b = new Border { Child = spCod, CornerRadius = new CornerRadius(5), BorderThickness = new Thickness(1), Padding = new Thickness(8, 5, 8, 5), Margin = new Thickness(0, 2, 0, 6) };
                    b.SetResourceReference(Border.BackgroundProperty, "AcentoSuave");
                    b.SetResourceReference(Border.BorderBrushProperty, "Borde");
                    raiz.Children.Add(b);
                    continue;
                }
                if (string.IsNullOrWhiteSpace(l)) { CerrarParrafo(); continue; }

                var m = ReTitulo.Match(l);
                if (m.Success)
                {
                    CerrarParrafo();
                    int n = m.Groups[1].Length;
                    double sz = tamano + (n == 1 ? 3.5 : n == 2 ? 2.0 : n == 3 ? 0.8 : 0.0);
                    var tb = Texto(new List<string> { m.Groups[2].Value }, sz, FontWeights.SemiBold, new Thickness(0, n == 1 ? 6 : 4, 0, n <= 2 ? 2 : 3));
                    if (n <= 2)
                    {
                        var spH = new StackPanel { Margin = new Thickness(0, 0, 0, 4) };
                        spH.Children.Add(tb);
                        var lin = new Border { Height = 1, Opacity = n == 1 ? 0.65 : 0.35 };
                        lin.SetResourceReference(Border.BackgroundProperty, "Borde");
                        spH.Children.Add(lin);
                        raiz.Children.Add(spH);
                    }
                    else raiz.Children.Add(tb);
                    continue;
                }
                if (ReRegla.IsMatch(l))
                {
                    CerrarParrafo();
                    var r = new Border { Height = 1, Margin = new Thickness(0, 5, 0, 7) };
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
                    Brush acento = null;
                    string etiquetaCallout = null;
                    if (cita.Count > 0)
                    {
                        var mc = ReCallout.Match(cita[0]);
                        if (mc.Success)
                        {
                            var k = mc.Groups[1].Value.ToUpperInvariant();
                            etiquetaCallout = k == "NOTE" ? "NOTA" : k == "WARNING" || k == "CAUTION" ? "ALERTA" : k == "IMPORTANT" ? "IMPORTANTE" : k;
                            acento = (k == "ALERTA" || k == "WARNING" || k == "CAUTION") ? new SolidColorBrush(Color.FromRgb(0xC0, 0x39, 0x2B))
                                   : (k == "PENDIENTE") ? new SolidColorBrush(Color.FromRgb(0xD9, 0x77, 0x06))
                                   : (k == "TIP") ? new SolidColorBrush(Color.FromRgb(0x2E, 0x8B, 0x57))
                                   : new SolidColorBrush(Color.FromRgb(0x1E, 0x6F, 0xD9));
                            if (string.IsNullOrWhiteSpace(mc.Groups[2].Value)) cita.RemoveAt(0);
                            else cita[0] = mc.Groups[2].Value;
                        }
                    }
                    var spC = new StackPanel();
                    if (etiquetaCallout != null)
                        spC.Children.Add(new TextBlock { Text = etiquetaCallout, FontSize = 10.5, FontWeight = FontWeights.Bold, Foreground = acento, Margin = new Thickness(0, 0, 0, 2) });
                    if (cita.Count > 0)
                    {
                        var t = Texto(cita, tamano, FontWeights.Normal, new Thickness(0));
                        t.SetResourceReference(TextBlock.ForegroundProperty, etiquetaCallout != null ? "Texto" : "Texto2");
                        spC.Children.Add(t);
                    }
                    var b = new Border { Child = spC, BorderThickness = new Thickness(3, 0, 0, 0), CornerRadius = new CornerRadius(0, 4, 4, 0), Padding = new Thickness(9, 4, 7, 4), Margin = new Thickness(0, 2, 0, 6) };
                    b.SetResourceReference(Border.BackgroundProperty, "AcentoSuave");
                    if (acento != null) b.BorderBrush = acento;
                    else b.SetResourceReference(Border.BorderBrushProperty, "Acento");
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
                    bool esCasilla = m.Groups[3].Success;
                    bool marcada = esCasilla && !m.Groups[3].Value.Contains("[ ]");
                    var fila = new DockPanel { Margin = new Thickness(6 + nivel * 14, 1, 0, 3) };
                    if (esCasilla && alAlternarCasilla != null)
                    {
                        int idxActual = indiceCasilla++;
                        var chk = new CheckBox { IsChecked = marcada, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, 2, 6, 0), ToolTip = "Clic para marcar o desmarcar esta casilla" };
                        chk.Click += (s, e) => alAlternarCasilla(idxActual, chk.IsChecked == true);
                        DockPanel.SetDock(chk, Dock.Left);
                        fila.Children.Add(chk);
                    }
                    else
                    {
                        if (esCasilla) indiceCasilla++;
                        string marca = esCasilla ? (marcada ? "☑" : "☐") : (char.IsDigit(m.Groups[2].Value[0]) ? m.Groups[2].Value : "•");
                        var mk = new TextBlock { Text = marca, Width = marca.Length > 1 && char.IsDigit(marca[0]) ? 22 : 16, FontSize = tamano, FontWeight = esCasilla ? FontWeights.Normal : FontWeights.Bold };
                        mk.SetResourceReference(TextBlock.ForegroundProperty, esCasilla && marcada ? "Acento" : "Texto2");
                        DockPanel.SetDock(mk, Dock.Left);
                        fila.Children.Add(mk);
                    }
                    var cuerpo = Texto(new List<string> { m.Groups[4].Value }, tamano, FontWeights.Normal, new Thickness(0));
                    if (marcada)
                    {
                        cuerpo.TextDecorations = TextDecorations.Strikethrough;
                        cuerpo.Opacity = 0.7;
                    }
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
            var tb = new TextBlock { TextWrapping = TextWrapping.Wrap, FontSize = tamano, FontWeight = peso, Margin = margen, LineHeight = tamano * 1.42 };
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
                    r = new Run(" " + t.Substring(1, t.Length - 2) + " ") { FontFamily = new FontFamily("Cascadia Mono, Consolas") };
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
            if (datos.Count == 0) return new StackPanel();
            int cols = datos.Max(f => f.Count);
            var g = new Grid();
            for (int c = 0; c < cols; c++) g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            for (int r = 0; r < datos.Count; r++)
            {
                g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
                bool esCab = conEncabezado && r == 0;
                for (int c = 0; c < cols; c++)
                {
                    var tb = Texto(new List<string> { c < datos[r].Count ? datos[r][c] : "" }, tamano - 0.5, esCab ? FontWeights.SemiBold : FontWeights.Normal, new Thickness(0));
                    var b = new Border
                    {
                        Child = tb,
                        BorderThickness = new Thickness(c == 0 ? 0 : 0.5, r == 0 ? 0 : 0.5, 0, 0),
                        Padding = new Thickness(5, 3, 5, 3),
                    };
                    if (esCab) b.SetResourceReference(Border.BackgroundProperty, "AcentoSuave");
                    else if (r % 2 == 0) b.SetResourceReference(Border.BackgroundProperty, "Hover");
                    b.SetResourceReference(Border.BorderBrushProperty, "Borde");
                    Grid.SetRow(b, r); Grid.SetColumn(b, c);
                    g.Children.Add(b);
                }
            }
            var marco = new Border { Child = g, CornerRadius = new CornerRadius(4), BorderThickness = new Thickness(1), Margin = new Thickness(0, 2, 0, 6) };
            marco.SetResourceReference(Border.BorderBrushProperty, "Borde");
            return marco;
        }

        // ============================================================ conversión Markdown ⇄ FlowDocument (editor visual directo)

        static readonly FontFamily FuenteMono = new FontFamily("Cascadia Mono, Consolas");
        static readonly FontFamily FuenteBase = new FontFamily("Segoe UI Variable Text, Segoe UI");

        /// <summary>Aplica el estilo visual de párrafo en el editor directo según su etiqueta ("", "h1", "h2", "h3", "quote", "todo", "raw").</summary>
        public static void AplicarEstiloParrafo(Paragraph p, string tag, double tamano = 12.5)
        {
            tag = tag ?? "";
            p.Tag = tag;
            p.ClearValue(Block.BorderBrushProperty);
            p.ClearValue(Block.BackgroundProperty);
            p.BorderThickness = new Thickness(0);
            p.Padding = new Thickness(0);
            p.FontFamily = FuenteBase;
            p.FontSize = tamano;
            p.FontWeight = FontWeights.Normal;
            p.FontStyle = FontStyles.Normal;
            p.SetResourceReference(TextElement.ForegroundProperty, "Texto");

            switch (tag)
            {
                case "h1":
                    p.FontSize = tamano + 4.0; p.FontWeight = FontWeights.SemiBold;
                    p.Margin = new Thickness(0, 6, 0, 3);
                    break;
                case "h2":
                    p.FontSize = tamano + 2.2; p.FontWeight = FontWeights.SemiBold;
                    p.Margin = new Thickness(0, 5, 0, 2);
                    break;
                case "h3":
                    p.FontSize = tamano + 0.8; p.FontWeight = FontWeights.SemiBold;
                    p.Margin = new Thickness(0, 4, 0, 2);
                    break;
                case "quote":
                    p.BorderThickness = new Thickness(3, 0, 0, 0);
                    p.Padding = new Thickness(8, 3, 6, 3);
                    p.Margin = new Thickness(0, 2, 0, 5);
                    p.SetResourceReference(Block.BorderBrushProperty, "Acento");
                    p.SetResourceReference(Block.BackgroundProperty, "AcentoSuave");
                    p.SetResourceReference(TextElement.ForegroundProperty, "Texto2");
                    break;
                case "todo":
                    p.Margin = new Thickness(6, 1, 0, 3);
                    break;
                case "raw":
                    p.FontFamily = FuenteMono;
                    p.FontSize = tamano - 0.5;
                    p.Padding = new Thickness(6, 3, 6, 3);
                    p.Margin = new Thickness(0, 2, 0, 4);
                    p.SetResourceReference(Block.BackgroundProperty, "AcentoSuave");
                    break;
                default:
                    p.Margin = new Thickness(0, 0, 0, 4);
                    break;
            }
        }

        public static InlineUIContainer CrearCasilla(bool marcada, Action alCambiar = null)
        {
            var chk = new CheckBox
            {
                IsChecked = marcada,
                Focusable = false,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 6, 0),
                Cursor = System.Windows.Input.Cursors.Hand,
            };
            chk.Click += (s, e) => alCambiar?.Invoke();
            return new InlineUIContainer(chk) { BaselineAlignment = BaselineAlignment.Center, Tag = "todo-chk" };
        }

        public static void AplicarEstiloCodigo(Run r)
        {
            r.Tag = "code";
            r.FontFamily = FuenteMono;
            r.SetResourceReference(TextElement.BackgroundProperty, "AcentoSuave");
        }

        /// <summary>Convierte Markdown básico en un FlowDocument editable con formato visual directo.</summary>
        public static FlowDocument AFlujo(string md, double tamano = 12.5, Action alCambiarCasilla = null)
        {
            var doc = new FlowDocument
            {
                PagePadding = new Thickness(6, 4, 6, 4),
                FontFamily = FuenteBase,
                FontSize = tamano,
                LineHeight = tamano * 1.42,
            };
            doc.SetResourceReference(TextElement.ForegroundProperty, "Texto");

            if (string.IsNullOrEmpty(md))
            {
                var p0 = new Paragraph();
                AplicarEstiloParrafo(p0, "", tamano);
                doc.Blocks.Add(p0);
                return doc;
            }

            var lineas = md.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
            List listaActiva = null;
            bool listaNumerada = false;

            void CerrarLista() { listaActiva = null; }

            for (int i = 0; i < lineas.Length; i++)
            {
                var l = lineas[i];

                // Bloques de código (``` ... ```) o tablas (| ... |) se conservan íntegros en estilo monoespaciado
                if (l.TrimStart().StartsWith("```"))
                {
                    CerrarLista();
                    var blk = new List<string> { l };
                    for (i++; i < lineas.Length; i++) { blk.Add(lineas[i]); if (lineas[i].TrimStart().StartsWith("```")) break; }
                    var p = new Paragraph();
                    AplicarEstiloParrafo(p, "raw", tamano);
                    p.Inlines.Add(new Run(string.Join("\n", blk)));
                    doc.Blocks.Add(p);
                    continue;
                }
                if (l.TrimStart().StartsWith("|"))
                {
                    CerrarLista();
                    var blk = new List<string> { l };
                    for (i++; i < lineas.Length && lineas[i].TrimStart().StartsWith("|"); i++) blk.Add(lineas[i]);
                    i--;
                    var p = new Paragraph();
                    AplicarEstiloParrafo(p, "raw", tamano);
                    p.Inlines.Add(new Run(string.Join("\n", blk)));
                    doc.Blocks.Add(p);
                    continue;
                }

                // Títulos (#, ##, ###)
                var mt = ReTitulo.Match(l);
                if (mt.Success)
                {
                    CerrarLista();
                    int n = Math.Min(3, mt.Groups[1].Length);
                    var p = new Paragraph();
                    AplicarEstiloParrafo(p, "h" + n, tamano);
                    InlinesEditor(p.Inlines, mt.Groups[2].Value);
                    doc.Blocks.Add(p);
                    continue;
                }

                // Citas (> ...)
                if (l.TrimStart().StartsWith(">"))
                {
                    CerrarLista();
                    var txt = l.TrimStart().Substring(1);
                    if (txt.StartsWith(" ")) txt = txt.Substring(1);
                    var p = new Paragraph();
                    AplicarEstiloParrafo(p, "quote", tamano);
                    InlinesEditor(p.Inlines, txt);
                    doc.Blocks.Add(p);
                    continue;
                }

                // Listas y casillas (- [ ] / - / 1.)
                var ml = ReLista.Match(l);
                if (ml.Success)
                {
                    if (ml.Groups[3].Success)
                    {
                        CerrarLista();
                        bool marcada = !ml.Groups[3].Value.Contains("[ ]");
                        var p = new Paragraph();
                        AplicarEstiloParrafo(p, "todo", tamano);
                        p.Inlines.Add(CrearCasilla(marcada, alCambiarCasilla));
                        InlinesEditor(p.Inlines, ml.Groups[4].Value);
                        doc.Blocks.Add(p);
                        continue;
                    }
                    bool esNum = char.IsDigit(ml.Groups[2].Value[0]);
                    if (listaActiva == null || listaNumerada != esNum)
                    {
                        listaActiva = new List
                        {
                            MarkerStyle = esNum ? TextMarkerStyle.Decimal : TextMarkerStyle.Disc,
                            Margin = new Thickness(esNum ? 20 : 18, 1, 0, 4),
                            Padding = new Thickness(0),
                        };
                        listaNumerada = esNum;
                        doc.Blocks.Add(listaActiva);
                    }
                    var lp = new Paragraph { Margin = new Thickness(0, 0, 0, 2) };
                    InlinesEditor(lp.Inlines, ml.Groups[4].Value);
                    listaActiva.ListItems.Add(new ListItem(lp));
                    continue;
                }

                // Línea en blanco
                if (string.IsNullOrWhiteSpace(l))
                {
                    CerrarLista();
                    // Solo añadir línea vacía si hay más contenido después y el bloque anterior no era ya vacío
                    if (doc.Blocks.Count > 0 && i < lineas.Length - 1)
                    {
                        var pVacio = new Paragraph();
                        AplicarEstiloParrafo(pVacio, "", tamano);
                        doc.Blocks.Add(pVacio);
                    }
                    continue;
                }

                // Párrafo normal
                CerrarLista();
                var pn = new Paragraph();
                AplicarEstiloParrafo(pn, "", tamano);
                InlinesEditor(pn.Inlines, l);
                doc.Blocks.Add(pn);
            }

            if (doc.Blocks.Count == 0)
            {
                var p0 = new Paragraph();
                AplicarEstiloParrafo(p0, "", tamano);
                doc.Blocks.Add(p0);
            }
            return doc;
        }

        static void InlinesEditor(InlineCollection col, string s)
        {
            if (string.IsNullOrEmpty(s)) return;
            int pos = 0;
            foreach (Match m in ReInline.Matches(s))
            {
                if (m.Index > pos) col.Add(new Run(s.Substring(pos, m.Index - pos)));
                var t = m.Value;
                Run r;
                if (t.StartsWith("**") || t.StartsWith("__"))
                    r = new Run(t.Substring(2, t.Length - 4)) { FontWeight = FontWeights.Bold };
                else if (t.StartsWith("~~"))
                    r = new Run(t.Substring(2, t.Length - 4)) { TextDecorations = TextDecorations.Strikethrough };
                else if (t.StartsWith("`"))
                {
                    r = new Run(t.Substring(1, t.Length - 2));
                    AplicarEstiloCodigo(r);
                }
                else if (t.StartsWith("["))
                    r = new Run(t); // conservar enlaces Markdown intactos al editar
                else
                    r = new Run(t.Substring(1, t.Length - 2)) { FontStyle = FontStyles.Italic };
                col.Add(r);
                pos = m.Index + m.Length;
            }
            if (pos < s.Length) col.Add(new Run(s.Substring(pos)));
        }

        /// <summary>Serializa un FlowDocument editado en RichTextBox de vuelta a Markdown estándar limpio.</summary>
        public static string DesdeFlujo(FlowDocument doc)
        {
            if (doc == null) return "";
            var salida = new List<string>();
            foreach (var b in doc.Blocks)
            {
                if (b is List lst)
                {
                    int idx = 1;
                    bool num = lst.MarkerStyle == TextMarkerStyle.Decimal;
                    foreach (var li in lst.ListItems)
                    {
                        var partes = new List<string>();
                        foreach (var sub in li.Blocks)
                            if (sub is Paragraph sp) partes.Add(SerializarInlines(sp.Inlines, false));
                        var pref = num ? (idx++) + ". " : "- ";
                        salida.Add(pref + string.Join("\n", partes).Trim());
                    }
                }
                else if (b is Paragraph p)
                {
                    var tag = p.Tag as string ?? "";
                    if (tag == "raw")
                    {
                        var crudo = new TextRange(p.ContentStart, p.ContentEnd).Text.TrimEnd('\r', '\n');
                        salida.Add(crudo);
                        continue;
                    }
                    // Detectar casilla aunque el Tag haya cambiado al pegar/dividir
                    CheckBox chk = null;
                    foreach (var inl in p.Inlines)
                        if (inl is InlineUIContainer uic && uic.Child is CheckBox cb) { chk = cb; break; }
                    if (chk != null || tag == "todo")
                    {
                        var txt = SerializarInlines(p.Inlines, false).Trim();
                        salida.Add((chk?.IsChecked == true ? "- [x] " : "- [ ] ") + txt);
                        continue;
                    }
                    bool esTitulo = tag == "h1" || tag == "h2" || tag == "h3";
                    var cuerpo = SerializarInlines(p.Inlines, esTitulo);
                    if (tag == "h1") salida.Add("# " + cuerpo.Trim());
                    else if (tag == "h2") salida.Add("## " + cuerpo.Trim());
                    else if (tag == "h3") salida.Add("### " + cuerpo.Trim());
                    else if (tag == "quote") salida.Add("> " + cuerpo.Trim());
                    else salida.Add(cuerpo);
                }
            }
            // Quitar líneas vacías sobrantes al inicio/fin y colapsar 3+ saltos seguidos
            while (salida.Count > 0 && string.IsNullOrWhiteSpace(salida[0])) salida.RemoveAt(0);
            while (salida.Count > 0 && string.IsNullOrWhiteSpace(salida[salida.Count - 1])) salida.RemoveAt(salida.Count - 1);
            var res = new List<string>();
            bool prevVacia = false;
            foreach (var l in salida)
            {
                bool vacia = string.IsNullOrWhiteSpace(l);
                if (vacia && prevVacia) continue;
                res.Add(l);
                prevVacia = vacia;
            }
            return string.Join("\n", res);
        }

        sealed class SegInline { public string Txt; public bool Bold, Italic, Strike, Code; }

        static string SerializarInlines(InlineCollection col, bool dentroTitulo)
        {
            var segs = new List<SegInline>();
            void Recorrer(IEnumerable<Inline> items, bool b0, bool i0, bool s0, bool c0)
            {
                foreach (var inl in items)
                {
                    if (inl is InlineUIContainer) continue; // las casillas se serializan como prefijo del párrafo
                    if (inl is LineBreak) { segs.Add(new SegInline { Txt = "\n" }); continue; }
                    bool b = b0 || (!dentroTitulo && inl.FontWeight.ToOpenTypeWeight() >= FontWeights.SemiBold.ToOpenTypeWeight());
                    bool it = i0 || inl.FontStyle == FontStyles.Italic;
                    bool st = s0 || (inl.TextDecorations != null && inl.TextDecorations.Any(td => td.Location == TextDecorationLocation.Strikethrough));
                    bool cd = c0 || string.Equals(inl.Tag as string, "code", StringComparison.Ordinal)
                              || (inl.FontFamily != null && (inl.FontFamily.Source.IndexOf("Consolas", StringComparison.OrdinalIgnoreCase) >= 0 || inl.FontFamily.Source.IndexOf("Mono", StringComparison.OrdinalIgnoreCase) >= 0));
                    if (inl is Run run)
                    {
                        var t = run.Text ?? "";
                        if (t.Length == 0) continue;
                        if (segs.Count > 0 && segs[segs.Count - 1].Txt != "\n" && segs[segs.Count - 1].Bold == b && segs[segs.Count - 1].Italic == it && segs[segs.Count - 1].Strike == st && segs[segs.Count - 1].Code == cd)
                            segs[segs.Count - 1].Txt += t;
                        else
                            segs.Add(new SegInline { Txt = t, Bold = b, Italic = it, Strike = st, Code = cd });
                    }
                    else if (inl is Span span)
                    {
                        bool bSp = b || (!dentroTitulo && span is Bold);
                        bool iSp = it || span is Italic;
                        Recorrer(span.Inlines, bSp, iSp, st, cd);
                    }
                }
            }
            Recorrer(col, false, false, false, false);

            var sb = new StringBuilder();
            foreach (var sg in segs)
            {
                var t = sg.Txt;
                if (t == "\n" || string.IsNullOrWhiteSpace(t)) { sb.Append(t); continue; }
                // Preservar espacios externos fuera de los delimitadores (**texto** y no ** texto **)
                int lead = 0; while (lead < t.Length && char.IsWhiteSpace(t[lead])) lead++;
                int trail = t.Length; while (trail > lead && char.IsWhiteSpace(t[trail - 1])) trail--;
                var pre = t.Substring(0, lead);
                var mid = t.Substring(lead, trail - lead);
                var post = t.Substring(trail);
                if (sg.Code) mid = "`" + mid + "`";
                else
                {
                    if (sg.Strike) mid = "~~" + mid + "~~";
                    if (sg.Italic) mid = "*" + mid + "*";
                    if (sg.Bold) mid = "**" + mid + "**";
                }
                sb.Append(pre).Append(mid).Append(post);
            }
            return sb.ToString();
        }
    }
}
