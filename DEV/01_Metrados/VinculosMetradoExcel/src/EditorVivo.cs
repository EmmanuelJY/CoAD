// Editor de notas con Markdown en vivo (MLINK Excel 0.8.0), como la vista en vivo de Obsidian:
//  · el texto es siempre Markdown: cada párrafo del cuadro es una línea, y guardar es unir las líneas (no hay conversión);
//  · en la línea del cursor se ven los signos (#, **, `…) atenuados; en las demás se ocultan y queda solo el formato;
//  · las casillas - [ ] se marcan con un clic, y Enter continúa listas, casillas, numeración y citas.
// El formato se recalcula desde el texto después de cada cambio, así que nunca se guarda algo distinto de lo que se ve.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

namespace VinculosMetradoExcel
{
    public sealed class EditorVivo : UserControl
    {
        public Action AlGuardar = () => { };
        public Action AlCancelar = () => { };
        public Action<string> AlCambiar = s => { };
        public double MinAlto { get => rtb.MinHeight; set => rtb.MinHeight = value; }
        public double MaxAlto { get => rtb.MaxHeight; set => rtb.MaxHeight = value; }
        public double Tamano { get; set; } = 12.5;
        public bool BarraVisible { get => barra.Visibility == Visibility.Visible; set => barra.Visibility = value ? Visibility.Visible : Visibility.Collapsed; }

        readonly RichTextBox rtb = new RichTextBox
        {
            AcceptsReturn = true, AcceptsTab = true, IsUndoEnabled = false,
            MinHeight = 110, MaxHeight = 320,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            Padding = new Thickness(4, 6, 4, 6), BorderThickness = new Thickness(1),
        };
        readonly WrapPanel barra = new WrapPanel { Margin = new Thickness(0, 0, 0, 4) };

        bool aplicando;
        Paragraph actual;                      // párrafo con el cursor: muestra sus signos
        readonly DispatcherTimer reestilo;
        readonly List<(string texto, int linea, int col)> deshacer = new List<(string, int, int)>();
        readonly List<(string texto, int linea, int col)> rehacer = new List<(string, int, int)>();
        string ultimoTexto = "";
        DateTime ultimoCambio;

        static readonly FontFamily Mono = new FontFamily("Cascadia Mono, Consolas");
        static readonly FontFamily Base = new FontFamily("Segoe UI Variable Text, Segoe UI");
        const string Adorno = "adorno";

        public EditorVivo()
        {
            rtb.SetResourceReference(BackgroundProperty, "Superficie");
            rtb.SetResourceReference(ForegroundProperty, "Texto");
            rtb.SetResourceReference(BorderBrushProperty, "Borde");
            rtb.SetResourceReference(System.Windows.Controls.Primitives.TextBoxBase.CaretBrushProperty, "Texto");
            rtb.Document = NuevoDocumento();

            Button F(string txt, string tip, Action acc, FontWeight? peso = null, FontStyle? estilo = null)
            {
                var b = new Button { Content = txt, ToolTip = tip, Padding = new Thickness(7, 1, 7, 1), Margin = new Thickness(0, 0, 3, 0), FontSize = 11.5, Focusable = false, MinWidth = 26 };
                if (peso != null) b.FontWeight = peso.Value;
                if (estilo != null) b.FontStyle = estilo.Value;
                b.Click += (s, e) => { acc(); rtb.Focus(); };
                return b;
            }
            barra.Children.Add(F("B", "Negrita · Ctrl+B", () => Envolver("**"), FontWeights.Bold));
            barra.Children.Add(F("I", "Cursiva · Ctrl+I", () => Envolver("*"), null, FontStyles.Italic));
            barra.Children.Add(F("S", "Tachado · Ctrl+Mayús+X", () => Envolver("~~")));
            barra.Children.Add(F("</>", "Código o handle · Ctrl+E", () => Envolver("`")));
            barra.Children.Add(Separador());
            barra.Children.Add(F("H", "Título: cambia entre #, ## y ### · Ctrl+Mayús+H", CiclarTitulo));
            barra.Children.Add(F("•", "Lista · escribe «- » al inicio", () => Prefijo("- ")));
            barra.Children.Add(F("1.", "Lista numerada · escribe «1. » al inicio", () => Prefijo("1. ")));
            barra.Children.Add(F("☐", "Casilla · escribe «- [ ] » al inicio", () => Prefijo("- [ ] ")));
            barra.Children.Add(F("❝", "Cita · escribe «> » al inicio", () => Prefijo("> ")));
            barra.Children.Add(F("▦", "Tabla de dos columnas", InsertarTabla));
            barra.Children.Add(F("—", "Línea divisoria", () => InsertarLinea("---")));

            var raiz = new DockPanel();
            DockPanel.SetDock(barra, Dock.Top);
            raiz.Children.Add(barra);
            raiz.Children.Add(rtb);
            Content = raiz;

            reestilo = new DispatcherTimer(DispatcherPriority.Background, Dispatcher) { Interval = TimeSpan.FromMilliseconds(15) };
            reestilo.Tick += (s, e) => { reestilo.Stop(); EstilarCambio(); };
            rtb.TextChanged += (s, e) => { if (!aplicando) { reestilo.Stop(); reestilo.Start(); } };
            rtb.SelectionChanged += (s, e) => { if (!aplicando) CursorMovido(); };
            rtb.PreviewKeyDown += Tecla;
            DataObject.AddPastingHandler(rtb, Pegar);
            rtb.LostKeyboardFocus += (s, e) => { if (!aplicando && actual != null) { var p = actual; actual = null; Estilar(p); } };
        }

        static UIElement Separador() => new Border { Width = 1, Margin = new Thickness(3, 3, 6, 3), Background = Brushes.Gray, Opacity = 0.35 };

        // ============================================================ texto

        public string Texto
        {
            get => string.Join("\n", Lineas());
            set
            {
                Cargar(value ?? "", -1, 0);
                deshacer.Clear(); rehacer.Clear();
                ultimoTexto = value ?? "";
            }
        }

        public void Enfocar()
        {
            rtb.Focus();
            var ps = Parrafos();
            if (ps.Count > 0) rtb.CaretPosition = ps[ps.Count - 1].ContentEnd;
        }

        List<Paragraph> Parrafos() => rtb.Document.Blocks.OfType<Paragraph>().ToList();

        List<string> Lineas() => Parrafos().Select(TextoDe).ToList();

        static string TextoDe(Paragraph p)
        {
            var sb = new StringBuilder();
            void R(InlineCollection c)
            {
                foreach (var i in c)
                {
                    if (i is Run r) { if (!(r.Tag is string t && t == Adorno)) sb.Append(r.Text); }
                    else if (i is Span s) R(s.Inlines);
                    else if (i is LineBreak) sb.Append(' ');
                }
            }
            R(p.Inlines);
            return sb.ToString().Replace("\r", "").Replace("\n", " ");
        }

        static IEnumerable<Run> Runs(InlineCollection c)
        {
            foreach (var i in c)
            {
                if (i is Run r) { if (!(r.Tag is string t && t == Adorno)) yield return r; }
                else if (i is Span s) foreach (var x in Runs(s.Inlines)) yield return x;
            }
        }

        /// <summary>Columna (en caracteres del texto) de un puntero dentro de su párrafo.</summary>
        static int Columna(Paragraph p, TextPointer tp)
        {
            int col = 0;
            foreach (var r in Runs(p.Inlines))
            {
                if (tp.CompareTo(r.ContentStart) < 0) break;
                if (tp.CompareTo(r.ContentEnd) <= 0) return col + Math.Max(0, Math.Min(r.Text.Length, r.ContentStart.GetOffsetToPosition(tp)));
                col += r.Text.Length;
            }
            return col;
        }

        static TextPointer Puntero(Paragraph p, int col)
        {
            int acc = 0;
            Run ultimo = null;
            foreach (var r in Runs(p.Inlines))
            {
                if (col <= acc + r.Text.Length && r.Text.Length > 0) return r.ContentStart.GetPositionAtOffset(col - acc) ?? r.ContentEnd;
                acc += r.Text.Length;
                ultimo = r;
            }
            return ultimo?.ContentEnd ?? p.ContentEnd;
        }

        (int linea, int col) Posicion(TextPointer tp)
        {
            var ps = Parrafos();
            var p = tp?.Paragraph;
            int i = p == null ? -1 : ps.IndexOf(p);
            if (i < 0) return (Math.Max(0, ps.Count - 1), ps.Count == 0 ? 0 : TextoDe(ps[ps.Count - 1]).Length);
            return (i, Columna(p, tp));
        }

        FlowDocument NuevoDocumento()
        {
            var d = new FlowDocument { PagePadding = new Thickness(4, 2, 4, 2), FontFamily = Base, FontSize = Tamano, LineHeight = Tamano * 1.45 };
            d.SetResourceReference(TextElement.ForegroundProperty, "Texto");
            return d;
        }

        /// <summary>Carga un texto y deja el cursor en (línea, columna); línea -1 = al final.</summary>
        void Cargar(string md, int linea, int col)
        {
            aplicando = true;
            try
            {
                var doc = NuevoDocumento();
                foreach (var l in md.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n'))
                    doc.Blocks.Add(new Paragraph(new Run(l)));
                rtb.Document = doc;
                var ps = Parrafos();
                if (linea < 0 || linea >= ps.Count) { linea = ps.Count - 1; col = int.MaxValue; }
                actual = rtb.IsKeyboardFocusWithin ? ps[linea] : null;
                EstilarTodo();
                rtb.CaretPosition = Puntero(ps[linea], Math.Min(col, TextoDe(ps[linea]).Length));
            }
            finally { aplicando = false; }
        }

        // ============================================================ estilo

        void CursorMovido()
        {
            var p = rtb.CaretPosition?.Paragraph;
            if (p == actual) return;
            var antes = actual;
            actual = p;
            int col = p == null ? 0 : Columna(p, rtb.CaretPosition);
            if (antes != null && antes.Parent != null) Estilar(antes);
            if (p != null) { Estilar(p); Poner(p, col); }
        }

        void Poner(Paragraph p, int col)
        {
            aplicando = true;
            try { rtb.CaretPosition = Puntero(p, col); } finally { aplicando = false; }
        }

        /// <summary>Tras escribir: vuelve a dar formato a la línea del cursor (o a todo si cambió un bloque de código) y avisa.</summary>
        void EstilarCambio()
        {
            var texto = Texto;
            if (texto == ultimoTexto) return;
            if ((DateTime.Now - ultimoCambio).TotalMilliseconds > 700 || deshacer.Count == 0)
            {
                var (l, c) = Posicion(rtb.CaretPosition);
                deshacer.Add((ultimoTexto, l, c));
                if (deshacer.Count > 200) deshacer.RemoveAt(0);
                rehacer.Clear();
            }
            ultimoCambio = DateTime.Now;
            bool bloque = Cercas(ultimoTexto) != Cercas(texto) || texto.Split('\n').Length != ultimoTexto.Split('\n').Length;
            ultimoTexto = texto;
            var p = rtb.CaretPosition?.Paragraph;
            actual = p;
            if (bloque) { var (l, c) = Posicion(rtb.CaretPosition); aplicando = true; try { EstilarTodo(); } finally { aplicando = false; } var ps = Parrafos(); if (l < ps.Count) Poner(ps[l], c); }
            else if (p != null) { int col = Columna(p, rtb.CaretPosition); Estilar(p); Poner(p, col); }
            AlCambiar(texto);
        }

        static int Cercas(string s) => Regex.Matches(s ?? "", @"(?m)^\s*```").Count;

        void EstilarTodo()
        {
            bool enCodigo = false;
            foreach (var p in Parrafos())
            {
                var t = TextoDe(p);
                bool cerca = t.TrimStart().StartsWith("```");
                Aplicar(p, t, cerca || enCodigo ? (cerca ? "cerca" : "codigo") : "");
                if (cerca) enCodigo = !enCodigo;
            }
        }

        void Estilar(Paragraph p)
        {
            if (p == null || p.Parent == null) return;
            // el bloque de código depende de las cercas de arriba
            bool enCodigo = false;
            foreach (var q in Parrafos())
            {
                var t = TextoDe(q);
                bool cerca = t.TrimStart().StartsWith("```");
                if (q == p) { aplicando = true; try { Aplicar(p, t, cerca ? "cerca" : enCodigo ? "codigo" : ""); } finally { aplicando = false; } return; }
                if (cerca) enCodigo = !enCodigo;
            }
        }

        static readonly Regex ReTitulo = new Regex(@"^(#{1,6})(\s+)(.*)$");
        static readonly Regex ReCasilla = new Regex(@"^(\s*)([-*+]|\d+[.)])(\s+)\[( |x|X)\](\s+)(.*)$");
        static readonly Regex ReLista = new Regex(@"^(\s*)([-*+])(\s+)(.*)$");
        static readonly Regex ReNumero = new Regex(@"^(\s*)(\d+[.)])(\s+)(.*)$");
        static readonly Regex ReCita = new Regex(@"^(\s*>\s?)(.*)$");
        static readonly Regex ReRegla = new Regex(@"^\s*([-*_])(\s*\1){2,}\s*$");
        static readonly Regex ReInline = new Regex(
            @"(?<b>\*\*(?<bt>[^*]+?)\*\*)|(?<b2>__(?<b2t>[^_]+?)__)|(?<s>~~(?<st>.+?)~~)|(?<c>`(?<ct>[^`]+)`)|(?<l>\[(?<lt>[^\]]+)\]\((?<lu>[^)\s]*)\))|(?<i>\*(?<it>[^*\s][^*]*?)\*)|(?<i2>(?<![\p{L}\p{N}])_(?<i2t>[^_\s][^_]*?)_(?![\p{L}\p{N}]))",
            RegexOptions.Compiled);

        /// <summary>Rehace los trozos de una línea con su formato. bloque: "" normal, "cerca" (```), "codigo" (dentro de un bloque).</summary>
        void Aplicar(Paragraph p, string t, string bloque)
        {
            bool vivo = p == actual;
            p.Inlines.Clear();
            p.ClearValue(Block.BorderBrushProperty); p.ClearValue(Block.BackgroundProperty);
            p.BorderThickness = new Thickness(0); p.Padding = new Thickness(0); p.Margin = new Thickness(0, 0, 0, 2);
            p.FontFamily = Base; p.FontSize = Tamano; p.FontWeight = FontWeights.Normal; p.TextIndent = 0;
            p.SetResourceReference(TextElement.ForegroundProperty, "Texto");

            if (bloque.Length > 0)
            {
                p.FontFamily = Mono; p.FontSize = Tamano - 0.5;
                p.Padding = new Thickness(8, 1, 8, 1); p.Margin = new Thickness(0);
                p.SetResourceReference(Block.BackgroundProperty, "AcentoSuave");
                if (bloque == "cerca") p.Inlines.Add(Signo(t, true));
                else p.Inlines.Add(new Run(t));
                return;
            }
            if (t.TrimStart().StartsWith("|"))
            {
                p.FontFamily = Mono; p.FontSize = Tamano - 0.5;
                int k = 0;
                foreach (Match m in Regex.Matches(t, @"\||:?-{2,}:?"))
                {
                    if (m.Index > k) p.Inlines.Add(new Run(t.Substring(k, m.Index - k)));
                    p.Inlines.Add(Signo(m.Value, true));
                    k = m.Index + m.Length;
                }
                if (k < t.Length) p.Inlines.Add(new Run(t.Substring(k)));
                return;
            }
            if (ReRegla.IsMatch(t))
            {
                if (!vivo) { p.BorderThickness = new Thickness(0, 0, 0, 1); p.SetResourceReference(Block.BorderBrushProperty, "Borde"); p.Margin = new Thickness(0, 0, 0, 8); }
                p.Inlines.Add(Signo(t, vivo));
                return;
            }
            Match mt = ReTitulo.Match(t);
            if (mt.Success)
            {
                int n = mt.Groups[1].Length;
                p.FontSize = Tamano + (n == 1 ? 5 : n == 2 ? 3 : n == 3 ? 1.5 : 0.5);
                p.FontWeight = FontWeights.SemiBold;
                p.Margin = new Thickness(0, n <= 2 ? 6 : 4, 0, 3);
                p.Inlines.Add(Signo(mt.Groups[1].Value + mt.Groups[2].Value, vivo));
                EnLinea(p, mt.Groups[3].Value, vivo, false);
                return;
            }
            Match mc = ReCasilla.Match(t);
            if (mc.Success)
            {
                bool marcada = mc.Groups[4].Value != " ";
                p.Inlines.Add(new Run(mc.Groups[1].Value));
                if (!vivo) p.Inlines.Add(Casilla(p, marcada));
                p.Inlines.Add(Signo(mc.Groups[2].Value + mc.Groups[3].Value + "[" + mc.Groups[4].Value + "]" + mc.Groups[5].Value, vivo));
                EnLinea(p, mc.Groups[6].Value, vivo, marcada);
                return;
            }
            Match ml = ReLista.Match(t);
            if (ml.Success)
            {
                p.Inlines.Add(new Run(ml.Groups[1].Value));
                if (!vivo) p.Inlines.Add(Vineta(ml.Groups[1].Value.Length));
                p.Inlines.Add(Signo(ml.Groups[2].Value + ml.Groups[3].Value, vivo));
                EnLinea(p, ml.Groups[4].Value, vivo, false);
                return;
            }
            Match mn = ReNumero.Match(t);
            if (mn.Success)
            {
                p.Inlines.Add(new Run(mn.Groups[1].Value));
                var num = new Run(mn.Groups[2].Value + mn.Groups[3].Value) { FontWeight = FontWeights.SemiBold };
                num.SetResourceReference(TextElement.ForegroundProperty, "Texto2");
                p.Inlines.Add(num);
                EnLinea(p, mn.Groups[4].Value, vivo, false);
                return;
            }
            Match mq = ReCita.Match(t);
            if (mq.Success)
            {
                p.BorderThickness = new Thickness(3, 0, 0, 0);
                p.Padding = new Thickness(8, 1, 4, 1);
                p.SetResourceReference(Block.BorderBrushProperty, "Acento");
                p.SetResourceReference(Block.BackgroundProperty, "AcentoSuave");
                p.SetResourceReference(TextElement.ForegroundProperty, "Texto2");
                p.Inlines.Add(Signo(mq.Groups[1].Value, vivo));
                EnLinea(p, mq.Groups[2].Value, vivo, false);
                return;
            }
            EnLinea(p, t, vivo, false);
        }

        /// <summary>Negrita, cursiva, tachado, código y enlaces dentro de una línea.</summary>
        void EnLinea(Paragraph p, string s, bool vivo, bool tachar)
        {
            int k = 0;
            foreach (Match m in ReInline.Matches(s))
            {
                if (m.Index > k) p.Inlines.Add(Cuerpo(new Run(s.Substring(k, m.Index - k)), tachar));
                if (m.Groups["b"].Success || m.Groups["b2"].Success)
                {
                    var g = m.Groups["b"].Success ? "bt" : "b2t"; var mk = m.Value.Substring(0, 2);
                    p.Inlines.Add(Signo(mk, vivo));
                    p.Inlines.Add(Cuerpo(new Run(m.Groups[g].Value) { FontWeight = FontWeights.Bold }, tachar));
                    p.Inlines.Add(Signo(mk, vivo));
                }
                else if (m.Groups["s"].Success)
                {
                    p.Inlines.Add(Signo("~~", vivo));
                    p.Inlines.Add(new Run(m.Groups["st"].Value) { TextDecorations = TextDecorations.Strikethrough });
                    p.Inlines.Add(Signo("~~", vivo));
                }
                else if (m.Groups["c"].Success)
                {
                    p.Inlines.Add(Signo("`", vivo));
                    var r = new Run(m.Groups["ct"].Value) { FontFamily = Mono };
                    r.SetResourceReference(TextElement.BackgroundProperty, "AcentoSuave");
                    p.Inlines.Add(r);
                    p.Inlines.Add(Signo("`", vivo));
                }
                else if (m.Groups["l"].Success)
                {
                    p.Inlines.Add(Signo("[", vivo));
                    var r = new Run(m.Groups["lt"].Value) { TextDecorations = TextDecorations.Underline, ToolTip = m.Groups["lu"].Value };
                    r.SetResourceReference(TextElement.ForegroundProperty, "Acento");
                    p.Inlines.Add(r);
                    p.Inlines.Add(Signo("](" + m.Groups["lu"].Value + ")", vivo));
                }
                else
                {
                    var g = m.Groups["i"].Success ? "it" : "i2t"; var mk = m.Value.Substring(0, 1);
                    p.Inlines.Add(Signo(mk, vivo));
                    p.Inlines.Add(Cuerpo(new Run(m.Groups[g].Value) { FontStyle = FontStyles.Italic }, tachar));
                    p.Inlines.Add(Signo(mk, vivo));
                }
                k = m.Index + m.Length;
            }
            if (k < s.Length || s.Length == 0) p.Inlines.Add(Cuerpo(new Run(s.Substring(Math.Min(k, s.Length))), tachar));
        }

        static Run Cuerpo(Run r, bool tachar)
        {
            if (tachar) { r.TextDecorations = TextDecorations.Strikethrough; r.SetResourceReference(TextElement.ForegroundProperty, "Texto2"); }
            return r;
        }

        /// <summary>Signos de Markdown: atenuados en la línea del cursor, casi invisibles en las demás (siguen en el texto).</summary>
        Run Signo(string s, bool vivo)
        {
            var r = new Run(s) { FontWeight = FontWeights.Normal, FontStyle = FontStyles.Normal, FontFamily = Mono };
            if (vivo) { r.FontSize = Math.Max(9, Tamano - 1.5); r.SetResourceReference(TextElement.ForegroundProperty, "Apagado"); }
            else { r.FontSize = 0.5; r.Foreground = Brushes.Transparent; }
            return r;
        }

        InlineUIContainer Casilla(Paragraph p, bool marcada)
        {
            var ck = new CheckBox { IsChecked = marcada, Focusable = false, Cursor = Cursors.Hand, Margin = new Thickness(0, 0, 5, 0), VerticalAlignment = VerticalAlignment.Center, ToolTip = "Marcar o desmarcar" };
            ck.Click += (s, e) => AlternarCasilla(p);
            return new InlineUIContainer(ck) { BaselineAlignment = BaselineAlignment.Center };
        }

        static InlineUIContainer Vineta(int sangria)
        {
            var t = new TextBlock { Text = sangria >= 2 ? "◦" : "•", FontWeight = FontWeights.Bold, Margin = new Thickness(2, 0, 6, 0) };
            t.SetResourceReference(TextBlock.ForegroundProperty, "Texto2");
            return new InlineUIContainer(t) { BaselineAlignment = BaselineAlignment.Center };
        }

        // ============================================================ ediciones sobre el texto

        /// <summary>Cambia las líneas y deja el cursor donde se indica, con su paso de deshacer.</summary>
        void Editar(Func<List<string>, (int linea, int col)> cambio)
        {
            var antes = Texto;
            var (l0, c0) = Posicion(rtb.CaretPosition);
            var ls = Lineas();
            var (l, c) = cambio(ls);
            var nuevo = string.Join("\n", ls);
            if (nuevo == antes) { var ps0 = Parrafos(); if (l < ps0.Count) Poner(ps0[l], c); return; }
            deshacer.Add((antes, l0, c0)); rehacer.Clear();
            Cargar(nuevo, l, c);
            ultimoTexto = nuevo; ultimoCambio = DateTime.MinValue;
            AlCambiar(nuevo);
        }

        void AlternarCasilla(Paragraph p)
        {
            int i = Parrafos().IndexOf(p);
            if (i < 0) return;
            Editar(ls =>
            {
                var m = ReCasilla.Match(ls[i]);
                if (m.Success)
                {
                    var g = m.Groups[4];
                    ls[i] = ls[i].Substring(0, g.Index) + (g.Value == " " ? "x" : " ") + ls[i].Substring(g.Index + 1);
                }
                return (i, ls[i].Length);
            });
        }

        void Envolver(string mk)
        {
            var (l1, c1) = Posicion(rtb.Selection.Start);
            var (l2, c2) = Posicion(rtb.Selection.End);
            Editar(ls =>
            {
                if (l1 != l2) { c2 = ls[l1].Length; }
                var s = ls[l1];
                var sel = s.Substring(c1, c2 - c1);
                if (sel.Length == 0)
                {
                    ls[l1] = s.Insert(c1, mk + mk);
                    return (l1, c1 + mk.Length);
                }
                // si ya está envuelto, lo quita
                if (c1 >= mk.Length && c2 + mk.Length <= s.Length && s.Substring(c1 - mk.Length, mk.Length) == mk && s.Substring(c2, mk.Length) == mk)
                {
                    ls[l1] = s.Remove(c2, mk.Length).Remove(c1 - mk.Length, mk.Length);
                    return (l1, c2 - mk.Length);
                }
                ls[l1] = s.Insert(c2, mk).Insert(c1, mk);
                return (l1, c2 + 2 * mk.Length);
            });
        }

        static readonly Regex RePrefijo = new Regex(@"^(\s*)(#{1,6}\s+|[-*+]\s+\[[ xX]\]\s+|[-*+]\s+|\d+[.)]\s+|>\s?)?");

        /// <summary>Pone (o quita, si ya lo tiene) un prefijo de bloque en las líneas elegidas.</summary>
        void Prefijo(string pre)
        {
            var (l1, _) = Posicion(rtb.Selection.Start);
            var (l2, _) = Posicion(rtb.Selection.End);
            var (lc, cc) = Posicion(rtb.CaretPosition);
            Editar(ls =>
            {
                int delta = 0;
                for (int i = l1; i <= l2 && i < ls.Count; i++)
                {
                    var m = RePrefijo.Match(ls[i]);
                    var sangria = m.Groups[1].Value; var tiene = m.Groups[2].Value;
                    var cuerpo = ls[i].Substring(m.Length);
                    bool mismo = tiene.Length > 0 && Regex.Replace(tiene, @"\d+", "1").Replace("[x]", "[ ]").Replace("[X]", "[ ]").TrimEnd() == pre.TrimEnd();
                    var nuevo = sangria + (mismo ? "" : pre) + cuerpo;
                    if (i == lc) delta = nuevo.Length - ls[i].Length;
                    ls[i] = nuevo;
                }
                return (lc, Math.Max(0, cc + delta));
            });
        }

        void CiclarTitulo()
        {
            var (l, c) = Posicion(rtb.CaretPosition);
            Editar(ls =>
            {
                var m = ReTitulo.Match(ls[l]);
                string cuerpo = m.Success ? m.Groups[3].Value : ls[l];
                int n = m.Success ? m.Groups[1].Length : 0;
                string pre = n == 0 ? "## " : n == 2 ? "# " : n == 1 ? "### " : "";
                int antes = ls[l].Length;
                ls[l] = pre + cuerpo;
                return (l, Math.Max(0, c + ls[l].Length - antes));
            });
        }

        void InsertarTabla() => InsertarLinea("| Concepto | Valor |\n| --- | --- |\n|  |  |");

        void InsertarLinea(string bloque)
        {
            var (l, _) = Posicion(rtb.CaretPosition);
            Editar(ls =>
            {
                var nuevas = bloque.Split('\n');
                int donde = ls[l].Trim().Length == 0 ? l : l + 1;
                if (donde == l) ls.RemoveAt(l);
                ls.InsertRange(donde, nuevas);
                int fin = donde + nuevas.Length - 1;
                return (fin, ls[fin].Length);
            });
        }

        // ============================================================ teclado

        static readonly Regex ReContinuar = new Regex(@"^(\s*)([-*+]\s+\[[ xX]\]\s+|[-*+]\s+|(\d+)([.)])\s+|>\s?)(.*)$");

        void Tecla(object s, KeyEventArgs e)
        {
            var mod = Keyboard.Modifiers;
            bool ctrl = (mod & ModifierKeys.Control) != 0, mayus = (mod & ModifierKeys.Shift) != 0;
            var k = e.Key == Key.System ? e.SystemKey : e.Key;

            if (ctrl && k == Key.Enter) { e.Handled = true; AlGuardar(); return; }
            if (k == Key.Escape) { e.Handled = true; AlCancelar(); return; }
            if (ctrl && k == Key.Z) { e.Handled = true; Deshacer(); return; }
            if (ctrl && (k == Key.Y || (mayus && k == Key.Z))) { e.Handled = true; Rehacer(); return; }
            if (ctrl && k == Key.B) { e.Handled = true; Envolver("**"); return; }
            if (ctrl && k == Key.I) { e.Handled = true; Envolver("*"); return; }
            if (ctrl && k == Key.E) { e.Handled = true; Envolver("`"); return; }
            if (ctrl && mayus && k == Key.X) { e.Handled = true; Envolver("~~"); return; }
            if (ctrl && mayus && k == Key.H) { e.Handled = true; CiclarTitulo(); return; }
            // formato propio de RichTextBox (subrayado, alineación, tamaño, listas): no existe en Markdown
            if (ctrl && (k == Key.U || k == Key.L || k == Key.R || k == Key.J || k == Key.OemOpenBrackets || k == Key.OemCloseBrackets || k == Key.OemPlus || k == Key.OemMinus || (mayus && k == Key.N))) { e.Handled = true; return; }

            if (k == Key.Enter)
            {
                e.Handled = true;
                var (l, c) = Posicion(rtb.Selection.Start);
                var (l2, c2) = Posicion(rtb.Selection.End);
                Editar(ls =>
                {
                    if (l2 != l || c2 != c) { ls[l] = ls[l].Substring(0, c) + ls[l2].Substring(c2); ls.RemoveRange(l + 1, l2 - l); }
                    var linea = ls[l];
                    var m = ReContinuar.Match(linea);
                    if (!mayus && m.Success && c >= m.Groups[1].Length + m.Groups[2].Length)
                    {
                        var sangria = m.Groups[1].Value;
                        var pre = m.Groups[2].Value;
                        if (m.Groups[5].Value.Trim().Length == 0)
                        {
                            ls[l] = sangria.Length >= 2 ? sangria.Substring(2) + pre : "";      // casilla o viñeta vacía: sale de la lista
                            return (l, ls[l].Length);
                        }
                        if (m.Groups[3].Success) pre = (int.Parse(m.Groups[3].Value) + 1) + m.Groups[4].Value + " ";
                        else pre = Regex.Replace(pre, @"\[[xX]\]", "[ ]");
                        ls[l] = linea.Substring(0, c);
                        ls.Insert(l + 1, sangria + pre + linea.Substring(c));
                        return (l + 1, (sangria + pre).Length);
                    }
                    ls[l] = linea.Substring(0, c);
                    ls.Insert(l + 1, linea.Substring(c));
                    return (l + 1, 0);
                });
                return;
            }
            if (k == Key.Tab)
            {
                e.Handled = true;
                var (l, c) = Posicion(rtb.CaretPosition);
                Editar(ls =>
                {
                    bool lista = ReContinuar.IsMatch(ls[l]);
                    if (mayus)
                    {
                        int q = ls[l].StartsWith("  ") ? 2 : ls[l].StartsWith(" ") ? 1 : 0;
                        ls[l] = ls[l].Substring(q);
                        return (l, Math.Max(0, c - q));
                    }
                    if (lista) { ls[l] = "  " + ls[l]; return (l, c + 2); }
                    ls[l] = ls[l].Insert(c, "    ");
                    return (l, c + 4);
                });
                return;
            }
        }

        void Pegar(object s, DataObjectPastingEventArgs e)
        {
            e.CancelCommand();
            string txt = null;
            try { if (Clipboard.ContainsText()) txt = Clipboard.GetText(); } catch { }
            if (string.IsNullOrEmpty(txt)) return;
            var (l, c) = Posicion(rtb.Selection.Start);
            var (l2, c2) = Posicion(rtb.Selection.End);
            Editar(ls =>
            {
                var cola = ls[l2].Substring(c2);
                var partes = txt.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
                var cabeza = ls[l].Substring(0, c);
                ls.RemoveRange(l, l2 - l + 1);
                var nuevas = new List<string>();
                for (int i = 0; i < partes.Length; i++) nuevas.Add((i == 0 ? cabeza : "") + partes[i] + (i == partes.Length - 1 ? cola : ""));
                ls.InsertRange(l, nuevas);
                int fin = l + partes.Length - 1;
                return (fin, (partes.Length == 1 ? cabeza.Length : 0) + partes[partes.Length - 1].Length);
            });
        }

        void Deshacer()
        {
            EstilarCambio();        // lo recién escrito cuenta como un paso
            if (deshacer.Count == 0) return;
            var (l0, c0) = Posicion(rtb.CaretPosition);
            rehacer.Add((Texto, l0, c0));
            var (t, l, c) = deshacer[deshacer.Count - 1];
            deshacer.RemoveAt(deshacer.Count - 1);
            Cargar(t, l, c);
            ultimoTexto = t; ultimoCambio = DateTime.MinValue;
            AlCambiar(t);
        }

        void Rehacer()
        {
            if (rehacer.Count == 0) return;
            var (l0, c0) = Posicion(rtb.CaretPosition);
            deshacer.Add((Texto, l0, c0));
            var (t, l, c) = rehacer[rehacer.Count - 1];
            rehacer.RemoveAt(rehacer.Count - 1);
            Cargar(t, l, c);
            ultimoTexto = t; ultimoCambio = DateTime.MinValue;
            AlCambiar(t);
        }
    }
}
