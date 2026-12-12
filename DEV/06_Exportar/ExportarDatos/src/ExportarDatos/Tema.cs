// Tema claro/oscuro de la interfaz según COLORTHEME de AutoCAD, y pequeños ayudantes de WinForms.
using System;
using System.Drawing;
using System.Windows.Forms;

namespace ExportarDatos.Interfaz
{
    public static class Tema
    {
        public static bool Oscuro = true;
        public static Color Fondo => Oscuro ? Color.FromArgb(59, 68, 83) : Color.FromArgb(240, 240, 240);
        public static Color FondoEntrada => Oscuro ? Color.FromArgb(42, 49, 60) : Color.White;
        public static Color FondoBoton => Oscuro ? Color.FromArgb(74, 84, 100) : Color.FromArgb(225, 225, 225);
        public static Color Texto => Oscuro ? Color.FromArgb(238, 238, 238) : Color.FromArgb(30, 30, 30);
        public static Color TextoSuave => Oscuro ? Color.FromArgb(170, 178, 190) : Color.FromArgb(105, 105, 105);
        public static Color Borde => Oscuro ? Color.FromArgb(90, 100, 116) : Color.FromArgb(190, 190, 190);
        public static readonly Color Acento = Color.FromArgb(31, 111, 178);
        public static readonly Font Fuente = new Font("Segoe UI", 9f);
        public static readonly Font FuenteNegrita = new Font("Segoe UI", 9f, FontStyle.Bold);

        public static void Aplicar(Control c)
        {
            Oscuro = Plugin.TemaOscuro();
            Recorrer(c);
        }

        static void Recorrer(Control c)
        {
            switch (c)
            {
                case DataGridView g:
                    g.EnableHeadersVisualStyles = false;
                    g.BackgroundColor = FondoEntrada;
                    g.GridColor = Borde;
                    g.BorderStyle = BorderStyle.FixedSingle;
                    g.DefaultCellStyle.BackColor = FondoEntrada;
                    g.DefaultCellStyle.ForeColor = Texto;
                    g.DefaultCellStyle.SelectionBackColor = Acento;
                    g.DefaultCellStyle.SelectionForeColor = Color.White;
                    g.ColumnHeadersDefaultCellStyle.BackColor = FondoBoton;
                    g.ColumnHeadersDefaultCellStyle.ForeColor = Texto;
                    g.ColumnHeadersDefaultCellStyle.SelectionBackColor = FondoBoton;
                    g.RowHeadersDefaultCellStyle.BackColor = FondoBoton;
                    g.RowHeadersDefaultCellStyle.SelectionBackColor = Acento;
                    break;
                case Button b:
                    b.FlatStyle = FlatStyle.Flat;
                    b.FlatAppearance.BorderColor = Borde;
                    bool primario = "primario".Equals(b.Tag);
                    b.BackColor = primario ? Acento : FondoBoton;
                    b.ForeColor = primario ? Color.White : Texto;
                    break;
                case TextBox _:
                case ComboBox _:
                case NumericUpDown _:
                case ListBox _:
                case ListView _:
                    c.BackColor = FondoEntrada;
                    c.ForeColor = Texto;
                    if (c is TextBox t) t.BorderStyle = BorderStyle.FixedSingle;
                    if (c is ComboBox cb) cb.FlatStyle = FlatStyle.Flat;
                    break;
                case Label l:
                    l.ForeColor = "suave".Equals(l.Tag) ? TextoSuave : "acento".Equals(l.Tag) ? (Oscuro ? Color.FromArgb(120, 185, 240) : Acento) : Texto;
                    l.BackColor = Color.Transparent;
                    break;
                default:
                    c.BackColor = Fondo;
                    c.ForeColor = Texto;
                    break;
            }
            foreach (Control h in c.Controls) Recorrer(h);
            if (c.ContextMenuStrip != null) Menu(c.ContextMenuStrip);
        }

        public static void Menu(ToolStrip m)
        {
            m.BackColor = Fondo;
            m.ForeColor = Texto;
            m.RenderMode = ToolStripRenderMode.System;
            foreach (ToolStripItem i in m.Items) { i.BackColor = Fondo; i.ForeColor = Texto; if (i is ToolStripMenuItem mi) foreach (ToolStripItem j in mi.DropDownItems) { j.BackColor = Fondo; j.ForeColor = Texto; } }
        }

        /// <summary>Pestañas dibujadas con los colores del tema (las de sistema quedan blancas en tema oscuro).</summary>
        public static void Pestanas(TabControl tc)
        {
            tc.DrawMode = TabDrawMode.OwnerDrawFixed;
            tc.Padding = new Point(12, 4);
            tc.DrawItem += (s, e) =>
            {
                var t = (TabControl)s;
                bool sel = e.Index == t.SelectedIndex;
                using (var b = new SolidBrush(sel ? Acento : FondoBoton)) e.Graphics.FillRectangle(b, e.Bounds);
                TextRenderer.DrawText(e.Graphics, t.TabPages[e.Index].Text, sel ? FuenteNegrita : Fuente, e.Bounds, sel ? Color.White : Texto,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            };
        }

        public static Button Boton(string texto, string ayuda, ToolTip tt, EventHandler clic, bool primario = false)
        {
            var b = new Button { Text = texto, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Margin = new Padding(2), Padding = new Padding(4, 1, 4, 1), Font = Fuente, Tag = primario ? "primario" : null, UseVisualStyleBackColor = false };
            if (clic != null) b.Click += clic;
            if (!string.IsNullOrEmpty(ayuda)) tt?.SetToolTip(b, ayuda);
            return b;
        }

        public static Label Etiqueta(string texto, bool suave = false) =>
            new Label { Text = texto, AutoSize = true, Margin = new Padding(3, 6, 3, 3), Font = Fuente, Tag = suave ? "suave" : null };

        public static FlowLayoutPanel Fila(params Control[] cs)
        {
            var f = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, WrapContents = true, Padding = new Padding(2), Margin = new Padding(0) };
            f.Controls.AddRange(cs);
            return f;
        }
    }
}
