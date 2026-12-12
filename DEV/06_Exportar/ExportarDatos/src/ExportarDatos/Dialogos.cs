// Diálogos modales: vista previa del resultado, selector de propiedades de un objeto y cuadro de texto simple.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Application;

namespace ExportarDatos.Interfaz
{
    /// <summary>Tabla con el resultado antes de guardar (o el último resultado, con Copiar y Guardar como).</summary>
    public sealed class VistaPrevia : Form
    {
        public static bool Mostrar(Resultado r, Plantilla p, bool soloVer, string titulo = null)
        {
            using (var f = new VistaPrevia(r, p, soloVer))
            {
                if (titulo != null) f.Text = titulo + " · " + r.Plantilla;
                return AcApp.ShowModalDialog(f) == DialogResult.OK;
            }
        }

        readonly Resultado res;
        readonly Plantilla plantilla;

        VistaPrevia(Resultado r, Plantilla p, bool soloVer)
        {
            res = r; plantilla = p;
            Text = (soloVer ? "Último resultado" : "Vista previa") + " · " + r.Plantilla;
            Font = Tema.Fuente;
            StartPosition = FormStartPosition.CenterParent;
            Size = new Size(900, 560);
            MinimumSize = new Size(500, 300);
            KeyPreview = true;
            ShowInTaskbar = false;
            var tt = new ToolTip();

            var g = new DataGridView
            {
                Dock = DockStyle.Fill, ReadOnly = true, AllowUserToAddRows = false, AllowUserToDeleteRows = false,
                RowHeadersVisible = false, SelectionMode = DataGridViewSelectionMode.CellSelect,
                AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.DisplayedCells, ClipboardCopyMode = DataGridViewClipboardCopyMode.EnableAlwaysIncludeHeaderText
            };
            foreach (var h in r.Encabezados) g.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = h, SortMode = DataGridViewColumnSortMode.NotSortable });
            foreach (var fila in r.Filas.Take(5000))
            {
                int i = g.Rows.Add(fila.Celdas.Cast<object>().ToArray());
                if (fila.Detalle)
                {
                    g.Rows[i].DefaultCellStyle.ForeColor = Color.Gray;
                    g.Rows[i].DefaultCellStyle.Font = new Font(Tema.Fuente, FontStyle.Italic);
                }
                else if (r.Filas.Any(x => x.Detalle)) g.Rows[i].DefaultCellStyle.Font = Tema.FuenteNegrita;
            }

            int det = r.Filas.Count - r.FilasPrincipales;
            var info = Tema.Etiqueta(r.Lotes + " lote(s) · " + r.FilasPrincipales + " fila(s)" + (det > 0 ? " + " + det + " de detalle" : "") + " · " + r.Objetos + " objeto(s)" +
                                     (r.Filas.Count > 5000 ? " · se muestran las primeras 5000 filas" : ""));
            var avisos = new TextBox { Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical, Dock = DockStyle.Bottom, Height = 70, Text = string.Join(Environment.NewLine, r.Avisos), Visible = r.Avisos.Count > 0 };

            var abajo = new FlowLayoutPanel { Dock = DockStyle.Bottom, AutoSize = true, FlowDirection = FlowDirection.RightToLeft, Padding = new Padding(4) };
            if (soloVer)
            {
                abajo.Controls.Add(Tema.Boton("Cerrar", null, tt, (s, e) => { DialogResult = DialogResult.Cancel; Close(); }));
                abajo.Controls.Add(Tema.Boton("Guardar como…", "CSV, Excel, TXT o JSON", tt, (s, e) => GuardarComo()));
            }
            else
            {
                abajo.Controls.Add(Tema.Boton("Cancelar", "No guarda ni modifica nada (Esc)", tt, (s, e) => { DialogResult = DialogResult.Cancel; Close(); }));
                var ok = Tema.Boton("Guardar y aplicar acciones", "Escribe la salida y ejecuta las acciones de la plantilla (Enter)", tt, (s, e) => { DialogResult = DialogResult.OK; Close(); }, true);
                abajo.Controls.Add(ok);
                AcceptButton = ok;
                if (p.Acciones.Any(a => a.Usar && a.Tipo == "LISP" && !string.IsNullOrWhiteSpace(a.ColumnaResultado)))
                    abajo.Controls.Add(Tema.Etiqueta("Las columnas calculadas por LISP se agregan al aplicar las acciones.", true));
            }
            abajo.Controls.Add(Tema.Boton("Copiar", "Copia la tabla para pegar en Excel (Ctrl+C copia las celdas seleccionadas)", tt, (s, e) =>
            {
                try { Clipboard.SetText(Salida.TextoDelimitado(res, "\t", true)); } catch { }
            }));

            Controls.Add(g);
            Controls.Add(avisos);
            Controls.Add(Tema.Fila(info));
            Controls.Add(abajo);
            KeyDown += (s, e) => { if (e.KeyCode == Keys.Escape) { DialogResult = DialogResult.Cancel; Close(); } };
            Tema.Aplicar(this);
        }

        void GuardarComo()
        {
            using (var d = new SaveFileDialog
            {
                Filter = "CSV (*.csv)|*.csv|Excel (*.xlsx)|*.xlsx|Texto tabulado (*.txt)|*.txt|JSON (*.json)|*.json",
                FileName = Salida.Limpiar(res.Plantilla),
                InitialDirectory = Estado.UltimoArchivo != null ? Path.GetDirectoryName(Estado.UltimoArchivo) : ""
            })
            {
                if (d.ShowDialog(this) != DialogResult.OK) return;
                var fmt = new[] { "CSV", "XLSX", "TXT", "JSON" }[Math.Max(0, d.FilterIndex - 1)];
                var o = plantilla.Salida;
                var oo = new OpcionesSalida { Formato = fmt, Separador = o.Separador, ComaDecimal = o.ComaDecimal, Encabezado = true, ColumnaLote = o.ColumnaLote };
                var av = new List<string>();
                try
                {
                    var ruta = Salida.Escribir(res, oo, d.FileName, av);
                    MessageBox.Show(this, "Guardado en:\n" + ruta + (av.Count > 0 ? "\n\n" + string.Join("\n", av) : ""), "Exportar datos", MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
                catch (Exception ex) { MessageBox.Show(this, "No se pudo guardar: " + ex.Message, "Exportar datos", MessageBoxButtons.OK, MessageBoxIcon.Warning); }
            }
        }
    }

    /// <summary>Lista de propiedades de un objeto con su valor actual; se elige una o varias.</summary>
    public sealed class SelectorPropiedad : Form
    {
        public List<(string clave, string valor)> Elegidas = new List<(string, string)>();
        readonly List<(string clave, string valor)> todas;
        readonly ListView lista;
        readonly TextBox buscar;
        readonly bool varias;

        public static List<(string clave, string valor)> Elegir(string titulo, List<(string, string)> props, bool varias)
        {
            using (var f = new SelectorPropiedad(titulo, props, varias))
                return AcApp.ShowModalDialog(f) == DialogResult.OK ? f.Elegidas : null;
        }

        SelectorPropiedad(string titulo, List<(string, string)> props, bool varias)
        {
            todas = props; this.varias = varias;
            Text = titulo;
            Font = Tema.Fuente;
            Size = new Size(520, 560);
            StartPosition = FormStartPosition.CenterParent;
            ShowInTaskbar = false;
            KeyPreview = true;
            var tt = new ToolTip();
            buscar = new TextBox { Dock = DockStyle.Top };
            tt.SetToolTip(buscar, "Buscar: texto, * ?, varios términos con coma, ! para excluir, = exacto");
            lista = new ListView { Dock = DockStyle.Fill, View = View.Details, FullRowSelect = true, CheckBoxes = varias, HideSelection = false, MultiSelect = false };
            lista.Columns.Add("Propiedad", 200);
            lista.Columns.Add("Valor", 270);
            lista.DoubleClick += (s, e) => { if (!varias) Aceptar(); };
            buscar.TextChanged += (s, e) => Llenar();
            var abajo = new FlowLayoutPanel { Dock = DockStyle.Bottom, AutoSize = true, FlowDirection = FlowDirection.RightToLeft, Padding = new Padding(4) };
            abajo.Controls.Add(Tema.Boton("Cancelar", null, tt, (s, e) => { DialogResult = DialogResult.Cancel; Close(); }));
            var ok = Tema.Boton(varias ? "Crear reglas" : "Usar", null, tt, (s, e) => Aceptar(), true);
            abajo.Controls.Add(ok);
            if (varias) abajo.Controls.Add(Tema.Etiqueta("Marque las propiedades: cada una será una regla = valor.", true));
            Controls.Add(lista);
            Controls.Add(Tema.Fila(Tema.Etiqueta("Buscar:"), buscar));
            buscar.Width = 400;
            Controls.Add(abajo);
            KeyDown += (s, e) =>
            {
                if (e.KeyCode == Keys.Escape) { if (buscar.Text.Length > 0) buscar.Clear(); else { DialogResult = DialogResult.Cancel; Close(); } e.Handled = true; }
                else if (e.KeyCode == Keys.Enter) { Aceptar(); e.Handled = true; }
                else if (e.KeyCode == Keys.Down && buscar.Focused && lista.Items.Count > 0) { lista.Focus(); lista.Items[0].Selected = true; }
            };
            Llenar();
            Tema.Aplicar(this);
            Shown += (s, e) => buscar.Focus();
        }

        void Llenar()
        {
            var marcadas = new HashSet<string>(lista.CheckedItems.Cast<ListViewItem>().Select(i => i.Text));
            lista.BeginUpdate();
            lista.Items.Clear();
            foreach (var (k, v) in todas)
            {
                if (buscar.Text.Length > 0 && !Patron.Coincide(k + " " + v, buscar.Text)) continue;
                var it = new ListViewItem(new[] { k, v }) { Checked = marcadas.Contains(k), ToolTipText = Propiedades.Ayuda(k) };
                lista.Items.Add(it);
            }
            lista.EndUpdate();
            if (!varias && lista.Items.Count > 0) lista.Items[0].Selected = true;
        }

        void Aceptar()
        {
            if (varias) Elegidas = lista.CheckedItems.Cast<ListViewItem>().Select(i => (i.Text, i.SubItems[1].Text)).ToList();
            if (Elegidas.Count == 0 && lista.SelectedItems.Count > 0) Elegidas.Add((lista.SelectedItems[0].Text, lista.SelectedItems[0].SubItems[1].Text));
            if (Elegidas.Count == 0) return;
            DialogResult = DialogResult.OK;
            Close();
        }
    }

    public sealed class PedirTexto : Form
    {
        public static string Pedir(IWin32Window dueño, string titulo, string etiqueta, string valor)
        {
            using (var f = new PedirTexto(titulo, etiqueta, valor))
                return f.ShowDialog(dueño) == DialogResult.OK ? f.caja.Text.Trim() : null;
        }

        readonly TextBox caja;
        PedirTexto(string titulo, string etiqueta, string valor)
        {
            Text = titulo; Font = Tema.Fuente; FormBorderStyle = FormBorderStyle.FixedDialog; MaximizeBox = MinimizeBox = false;
            StartPosition = FormStartPosition.CenterParent; ShowInTaskbar = false;
            ClientSize = new Size(380, 100);
            caja = new TextBox { Text = valor ?? "", Left = 12, Top = 32, Width = 356 };
            var l = new Label { Text = etiqueta, Left = 12, Top = 10, AutoSize = true };
            var ok = new Button { Text = "Aceptar", DialogResult = DialogResult.OK, Left = 212, Top = 64, Width = 75, Tag = "primario" };
            var no = new Button { Text = "Cancelar", DialogResult = DialogResult.Cancel, Left = 293, Top = 64, Width = 75 };
            Controls.AddRange(new Control[] { l, caja, ok, no });
            AcceptButton = ok; CancelButton = no;
            Tema.Aplicar(this);
        }
    }
}
