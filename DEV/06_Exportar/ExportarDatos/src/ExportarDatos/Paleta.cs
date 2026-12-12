// Paleta acoplable "Exportar datos" (comando EXD): plantillas, columnas con filtros apilables, proceso por lote,
// acciones, salida y archivos LISP. Los botones envían comandos, así quedan en el historial y se deshacen con U.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using Entity = Autodesk.AutoCAD.DatabaseServices.Entity;
using OpenMode = Autodesk.AutoCAD.DatabaseServices.OpenMode;
using Autodesk.AutoCAD.EditorInput;
using PaletteSet = Autodesk.AutoCAD.Windows.PaletteSet;
using PaletteSetStyles = Autodesk.AutoCAD.Windows.PaletteSetStyles;
using DockSides = Autodesk.AutoCAD.Windows.DockSides;
using AcCore = Autodesk.AutoCAD.ApplicationServices.Core.Application;

namespace ExportarDatos.Interfaz
{
    public static class Paleta
    {
        static PaletteSet ps;
        static PanelExportar panel;

        public static void Mostrar()
        {
            if (ps == null)
            {
                ps = new PaletteSet("Exportar datos", "EXD", new Guid("6C1D2E7A-4B8F-4E21-9A55-3F0B7D2C8E14"))
                {
                    Style = PaletteSetStyles.UsePaletteNameAsTitleForSingle | PaletteSetStyles.ShowCloseButton | PaletteSetStyles.ShowAutoHideButton | PaletteSetStyles.ShowPropertiesMenu,
                    MinimumSize = new Size(360, 520),
                    DockEnabled = DockSides.Left | DockSides.Right | DockSides.None
                };
                panel = new PanelExportar();
                ps.Add("Exportar datos", panel);
                AcCore.SystemVariableChanged += (s, e) =>
                {
                    if (string.Equals(e.Name, "COLORTHEME", StringComparison.OrdinalIgnoreCase)) try { Tema.Aplicar(panel); panel.Invalidate(true); } catch { }
                };
                Estado.Cambio += () => { try { panel.Cargar(); } catch { } };
            }
            ps.Visible = true;
            // La primera vez se le da un tamaño cómodo; después AutoCAD recuerda el que deje el usuario (GUID fijo)
            if (!File.Exists(MarcaTamano))
            {
                RestablecerTamano();
                try { Directory.CreateDirectory(Estado.Carpeta); File.WriteAllText(MarcaTamano, "1"); } catch { }
            }
            panel.Cargar();
        }

        static string MarcaTamano => Path.Combine(Estado.Carpeta, "paleta_tamano.txt");

        /// <summary>Paleta flotante de unos 500 × 900 px (escalado a los ppp de la pantalla y limitado a su área útil).</summary>
        public static void RestablecerTamano()
        {
            if (ps == null) return;
            void Aplicar()
            {
                try
                {
                    double esc = 1;
                    using (var g = Graphics.FromHwnd(IntPtr.Zero)) esc = Math.Max(1, g.DpiX / 96.0);
                    var area = Screen.FromPoint(Cursor.Position).WorkingArea;
                    int w = Math.Min((int)(500 * esc), area.Width - 40), h = Math.Min((int)(900 * esc), area.Height - 60);
                    if (ps.Dock != DockSides.None) ps.Dock = DockSides.None;
                    ps.Size = new Size(w, h);
                    ps.Location = new Point(area.Right - w - 60, area.Top + 40);
                }
                catch { }
            }
            Aplicar();
            // AutoCAD puede restaurar su tamaño guardado justo después de mostrarla: se aplica otra vez en reposo
            EventHandler una = null;
            una = (s, e) => { System.Windows.Forms.Application.Idle -= una; Aplicar(); };
            System.Windows.Forms.Application.Idle += una;
        }

        // ------------------------------------------------------------- tomar datos de un objeto (comando EXDTOMAR)

        internal static Action<List<(string, string)>, string> Pendiente;
        internal static bool PendienteVarias;
        internal static string PendienteTitulo = "Propiedades del objeto";

        internal static void PedirObjeto(string titulo, bool varias, Action<List<(string, string)>, string> alElegir)
        {
            Pendiente = alElegir; PendienteVarias = varias; PendienteTitulo = titulo;
            AcCore.DocumentManager.MdiActiveDocument?.SendStringToExecute("_EXDTOMAR ", true, false, false);
        }

        /// <summary>Lo ejecuta el comando EXDTOMAR: designar un objeto y elegir propiedades.</summary>
        internal static void Tomar()
        {
            var accion = Pendiente;
            Pendiente = null;
            var doc = AcCore.DocumentManager.MdiActiveDocument;
            var r = doc.Editor.GetEntity("\nDesigne un objeto de muestra: ");
            if (r.Status != PromptStatus.OK) return;
            List<(string, string)> props; string tipo;
            using (var tr = doc.Database.TransactionManager.StartTransaction())
            {
                var e = (Entity)tr.GetObject(r.ObjectId, OpenMode.ForRead);
                props = Propiedades.Catalogo(tr, e);
                Propiedades.Leer(tr, e, "Tipo", out tipo, out _);
                tr.Commit();
            }
            var elegidas = SelectorPropiedad.Elegir(PendienteTitulo + " (" + tipo + ")", props, PendienteVarias);
            if (elegidas == null || accion == null) return;
            accion(elegidas, tipo);
        }
    }

    public sealed class PanelExportar : UserControl
    {
        readonly ToolTip tt = new ToolTip { AutoPopDelay = 15000 };
        bool cargando;
        bool modificado;
        Plantilla P => Estado.Actual;

        // Plantilla
        ComboBox cboPlantilla; Label lblMod; TextBox txtDesc; RadioButton rbLotes, rbConjunto;
        // Columnas
        DataGridView gCols, gReglas; RadioButton rbTodas, rbAlguna;
        ComboBox cboProp, cboProceso, cboOrden, cboAsoc; TextBox txtFactor, txtPrefijo, txtSufijo, txtSep; NumericUpDown numDec;
        CheckBox chkDesplegar, chkGuia, chkPorElemento; Label lblAyudaProp; TabControl tabDetalle;
        // Acciones
        DataGridView gAcc; Label lblAyudaAcc; CheckBox chkAplicarAcc;
        // Salida
        ComboBox cboFormato, cboSepSalida; TextBox txtRuta, txtAltura;
        CheckBox chkComa, chkEncab, chkLote, chkAgregar, chkAbrir, chkVista, chkOrdenGuia, chkResaltar, chkSeleccion;
        // LISP
        ListBox lstLisp;
        Label lblEstado, lblPaso, lblModo, lblColSel, lblAyudaProceso;
        Button btnExportar;
        TabControl tabs;

        public PanelExportar()
        {
            Font = Tema.Fuente;
            Dock = DockStyle.Fill;
            Construir();
            Tema.Aplicar(this);
        }

        Columna ColActual => gCols != null && gCols.CurrentRow != null && gCols.CurrentRow.Index < P.Columnas.Count ? P.Columnas[gCols.CurrentRow.Index] : null;

        void Cambio()
        {
            if (cargando) return;
            modificado = true;
            Estado.SinGuardar = true;
            if (lblMod != null) lblMod.Text = "● sin guardar";
            Resumen();
        }

        // ============================================================= construcción

        void Construir()
        {
            // ---- Arriba: plantilla y modo
            cboPlantilla = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 230 };
            cboPlantilla.SelectionChangeCommitted += (s, e) =>
            {
                var n = cboPlantilla.SelectedItem as string;
                if (n == null || n == P.Nombre) return;
                if (modificado && MessageBox.Show(this, "La plantilla \"" + P.Nombre + "\" tiene cambios sin guardar. ¿Descartarlos?", "Exportar datos", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
                { cboPlantilla.SelectedItem = P.Nombre; return; }
                if (!Estado.Cargar(n, out var err)) MessageBox.Show(this, err, "Exportar datos");
                modificado = false;
            };
            tt.SetToolTip(cboPlantilla, "Plantilla activa. Se guardan en " + Estado.CarpetaPlantillas);
            var menu = new ContextMenuStrip();
            menu.Items.Add("Nueva", null, (s, e) => Nueva(false));
            menu.Items.Add("Duplicar", null, (s, e) => Nueva(true));
            menu.Items.Add("Renombrar…", null, (s, e) => Renombrar());
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add("Guardar  (Ctrl+S)", null, (s, e) => Guardar());
            menu.Items.Add("Guardar como archivo…", null, (s, e) => GuardarComo());
            menu.Items.Add("Abrir archivo…", null, (s, e) => AbrirArchivo());
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add("Eliminar", null, (s, e) => Eliminar());
            menu.Items.Add("Abrir carpeta de plantillas", null, (s, e) => Abrir(Estado.CarpetaPlantillas));
            menu.Items.Add("Restaurar plantillas de ejemplo", null, (s, e) => RestaurarEjemplos());
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add("Restablecer tamaño de la paleta", null, (s, e) => Paleta.RestablecerTamano());
            Button btnMenu = null;
            btnMenu = Tema.Boton("☰", "Nueva, duplicar, renombrar, guardar como, abrir, eliminar", tt, (s, e) => { Tema.Menu(menu); menu.Show(btnMenu, 0, btnMenu.Height); });
            var btnGuardar = Tema.Boton("Guardar", "Guarda la plantilla (Ctrl+S)", tt, (s, e) => Guardar());
            lblMod = Tema.Etiqueta("", true);
            txtDesc = new TextBox { Width = 360 };
            tt.SetToolTip(txtDesc, "Descripción de la plantilla");
            txtDesc.TextChanged += (s, e) => { if (!cargando) { P.Descripcion = txtDesc.Text; Cambio(); } };
            rbLotes = new RadioButton { Text = "Por lotes", AutoSize = true, Margin = new Padding(3, 5, 3, 3) };
            rbConjunto = new RadioButton { Text = "Conjunto", AutoSize = true, Margin = new Padding(3, 5, 3, 3) };
            tt.SetToolTip(rbLotes, "Cada selección + Enter es un lote (una fila). Enter sin designar termina y exporta.");
            tt.SetToolTip(rbConjunto, "Una sola selección; Enter exporta. Con una columna guía «una fila por elemento» se obtiene una fila por objeto guía.");
            rbLotes.CheckedChanged += (s, e) => { if (!cargando && rbLotes.Checked) { P.Modo = ModoIngreso.Lotes; Cambio(); Resumen(); } };
            rbConjunto.CheckedChanged += (s, e) => { if (!cargando && rbConjunto.Checked) { P.Modo = ModoIngreso.Conjunto; Cambio(); Resumen(); } };
            lblModo = Tema.Etiqueta("", true);
            lblModo.MaximumSize = new Size(440, 0);
            var btnNueva = Tema.Boton("Nueva", "Crea una plantilla nueva", tt, (s, e) => Nueva(false));

            var arriba = new Panel { Dock = DockStyle.Top, AutoSize = true, Padding = new Padding(2) };
            var f4 = Tema.Fila(lblModo);
            var f3 = Tema.Fila(Tema.Etiqueta("Modo:"), rbLotes, rbConjunto, lblMod);
            var f2 = Tema.Fila(Tema.Etiqueta("Descripción:"), txtDesc);
            var f1 = Tema.Fila(Tema.Etiqueta("Plantilla:"), cboPlantilla, btnGuardar, btnNueva, btnMenu);
            arriba.Controls.Add(f4); arriba.Controls.Add(f3); arriba.Controls.Add(f2); arriba.Controls.Add(f1);

            // ---- Pestañas
            tabs = new TabControl { Dock = DockStyle.Fill };
            Tema.Pestanas(tabs);
            tabs.TabPages.Add(PaginaColumnas());
            tabs.TabPages.Add(PaginaSalida());
            tabs.TabPages.Add(PaginaAcciones());
            tabs.TabPages.Add(PaginaLisp());
            tabs.ShowToolTips = true;
            tabs.SelectedIndexChanged += (s, e) => { if (tabs.SelectedIndex == 2) CargarAcciones(); Resumen(); };

            // ---- Abajo: exportar
            lblEstado = Tema.Etiqueta("", true);
            lblEstado.MaximumSize = new Size(440, 0);
            lblPaso = Tema.Etiqueta("");
            lblPaso.MaximumSize = new Size(440, 0);
            lblPaso.Tag = "acento";
            var abajo = new Panel { Dock = DockStyle.Bottom, AutoSize = true };
            btnExportar = Tema.Boton("▶ Exportar", "Designe los objetos en el dibujo; al terminar se guarda el archivo", tt, (s, e) => Enviar("EXDEXPORTAR"), true);
            btnExportar.Font = Tema.FuenteNegrita; btnExportar.Padding = new Padding(10, 3, 10, 3);
            var fb = Tema.Fila(
                btnExportar,
                Tema.Boton("Probar", "EXDPROBAR: designe como al exportar y vea la tabla, sin guardar archivo ni modificar objetos", tt, (s, e) => Enviar("EXDPROBAR")),
                Tema.Boton("Último", "EXDULTIMO: ver, copiar o guardar el último resultado", tt, (s, e) => Enviar("EXDULTIMO")),
                Tema.Boton("Diagnóstico", "EXDDIAG: cuántos objetos cumplen cada filtro (útil si sale vacío)", tt, (s, e) => Enviar("EXDDIAG")),
                Tema.Boton("?", "EXDAYUDA", tt, (s, e) => Enviar("EXDAYUDA")));
            abajo.Controls.Add(Tema.Fila(lblEstado));
            abajo.Controls.Add(fb);
            abajo.Controls.Add(Tema.Fila(lblPaso));

            Controls.Add(tabs);
            Controls.Add(arriba);
            Controls.Add(abajo);
        }

        // ------------------------------------------------------------- pestaña Columnas

        TabPage PaginaColumnas()
        {
            var pag = new TabPage("1 · Columnas") { ToolTipText = "Qué datos exportar: una columna por dato" };
            gCols = Grilla();
            gCols.Columns.Add(new DataGridViewCheckBoxColumn { HeaderText = "Guía", Width = 38, ToolTipText = "Columna guía: va primero e identifica la fila; puede generar una fila por elemento" });
            gCols.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Nombre", Width = 95, ToolTipText = "Encabezado de la columna en el archivo" });
            gCols.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Dato", Width = 80, ReadOnly = true });
            gCols.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Proceso", Width = 80, ReadOnly = true });
            gCols.Columns.Add(new DataGridViewCheckBoxColumn { HeaderText = "Desp.", Width = 40, ToolTipText = "Desplegar: con más de un elemento, cada uno en una fila debajo" });
            gCols.Columns.Add(new DataGridViewCheckBoxColumn { HeaderText = "Ver", Width = 32, ToolTipText = "Incluir en el archivo (desmarcada = columna auxiliar para acciones)" });
            gCols.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Objetos (filtro)", AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill, ReadOnly = true });
            gCols.SelectionChanged += (s, e) => CargarDetalle();
            gCols.CellValueChanged += (s, e) =>
            {
                if (cargando || e.RowIndex < 0 || e.RowIndex >= P.Columnas.Count) return;
                var c = P.Columnas[e.RowIndex];
                var v = gCols.Rows[e.RowIndex].Cells[e.ColumnIndex].Value;
                switch (e.ColumnIndex)
                {
                    case 0:
                        c.Guia = v is bool b && b;
                        if (c.Guia) foreach (var o in P.Columnas) if (o != c) o.Guia = false;
                        BeginInvoke((Action)(() => CargarColumnas())); break;
                    case 1:
                        var viejo = c.Nombre; c.Nombre = (v as string ?? "").Trim();
                        foreach (var a in P.Acciones) if (a.Columna == viejo) a.Columna = c.Nombre;
                        lblColSel.Text = "Columna «" + c.Nombre + "»" + (c.Guia ? "  (guía)" : "");
                        break;
                    case 4: c.Desplegar = v is bool d && d; CargarDetalle(); break;
                    case 5: c.Visible = v is bool vi && vi; break;
                }
                Cambio();
            };
            gCols.KeyDown += (s, e) => { if (e.KeyCode == Keys.Delete && !gCols.IsCurrentCellInEditMode) { QuitarColumna(); e.Handled = true; } };

            var barra = Tema.Fila(
                Tema.Boton("+ Desde objeto…", "Lo más rápido: designe un objeto en el dibujo y elija el dato; la columna se crea con su filtro de tipo", tt, (s, e) => ColumnaDesdeObjeto(), true),
                Tema.Boton("+ Vacía", "Agrega una columna para configurarla a mano", tt, (s, e) => AgregarColumna(null)),
                Tema.Boton("Duplicar", null, tt, (s, e) => { var c = ColActual; if (c != null) { var n = c.Clonar(); n.Nombre += " 2"; n.Guia = false; AgregarColumna(n); } }),
                Tema.Boton("Quitar", "Quita la columna (Supr)", tt, (s, e) => QuitarColumna()),
                Tema.Boton("▲", "Subir", tt, (s, e) => MoverColumna(-1)),
                Tema.Boton("▼", "Bajar", tt, (s, e) => MoverColumna(1)));

            tabDetalle = new TabControl { Dock = DockStyle.Fill };
            Tema.Pestanas(tabDetalle);
            tabDetalle.TabPages.Add(PaginaFiltro());
            tabDetalle.TabPages.Add(PaginaDato());
            tabDetalle.TabPages.Add(PaginaVarios());
            tabDetalle.ShowToolTips = true;

            var split = new SplitContainer { Dock = DockStyle.Fill, Orientation = Orientation.Horizontal, SplitterDistance = 150, Panel1MinSize = 90 };
            split.Panel1.Controls.Add(gCols);
            split.Panel1.Controls.Add(barra);
            lblColSel = new Label { Dock = DockStyle.Top, Height = 22, Font = Tema.FuenteNegrita, TextAlign = ContentAlignment.MiddleLeft, Padding = new Padding(4, 0, 0, 0) };
            split.Panel2.Controls.Add(tabDetalle);
            split.Panel2.Controls.Add(lblColSel);
            pag.Controls.Add(split);
            // La lista de columnas toma lo justo (hasta ~40 %); el resto queda para configurar la columna seleccionada
            void Repartir() { try { if (split.Height > 300) split.SplitterDistance = Math.Max(130, Math.Min(240, (int)(split.Height * 0.38))); } catch { } }
            pag.HandleCreated += (s, e) => Repartir();
            split.SizeChanged += (s, e) => Repartir();
            return pag;
        }

        TabPage PaginaFiltro()
        {
            var pag = new TabPage("Objetos") { ToolTipText = "Filtro: qué objetos del lote aportan a esta columna" };
            rbTodas = new RadioButton { Text = "Cumplir todas (Y)", AutoSize = true, Checked = true };
            rbAlguna = new RadioButton { Text = "Cumplir alguna (O)", AutoSize = true };
            rbTodas.CheckedChanged += (s, e) => { if (!cargando && ColActual != null) { ColActual.TodasLasReglas = rbTodas.Checked; Cambio(); RefrescarFilaCol(); } };
            gReglas = Grilla();
            gReglas.Columns.Add(new DataGridViewCheckBoxColumn { HeaderText = "Usar", Width = 38 });
            gReglas.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Propiedad", Width = 95, ToolTipText = "Clave de propiedad (Tipo, Capa, Color, Texto, Area, Atributo:TAG…). Clic derecho: lista." });
            var op = new DataGridViewComboBoxColumn { HeaderText = "Operador", Width = 85, FlatStyle = FlatStyle.Flat, DisplayStyle = DataGridViewComboBoxDisplayStyle.ComboBox };
            op.Items.AddRange(Patron.Operadores);
            gReglas.Columns.Add(op);
            gReglas.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Valor", AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill, ToolTipText = "Coincide: texto, * ?, a,b (o), !x (excluir), =exacto" });
            gReglas.DataError += (s, e) => e.ThrowException = false;
            gReglas.EditingControlShowing += (s, e) =>
            {
                if (gReglas.CurrentCell?.ColumnIndex == 1 && e.Control is TextBox tb)
                {
                    tb.AutoCompleteMode = AutoCompleteMode.SuggestAppend;
                    tb.AutoCompleteSource = AutoCompleteSource.CustomSource;
                    var src = new AutoCompleteStringCollection(); src.AddRange(Propiedades.Todas().ToArray());
                    tb.AutoCompleteCustomSource = src;
                }
            };
            gReglas.CellValueChanged += (s, e) =>
            {
                var c = ColActual;
                if (cargando || c == null || e.RowIndex < 0 || e.RowIndex >= c.Reglas.Count) return;
                var r = c.Reglas[e.RowIndex];
                var v = gReglas.Rows[e.RowIndex].Cells[e.ColumnIndex].Value;
                switch (e.ColumnIndex)
                {
                    case 0: r.Usar = v is bool b && b; break;
                    case 1: r.Propiedad = (v as string ?? "").Trim(); break;
                    case 2: r.Operador = v as string ?? "Coincide"; break;
                    case 3: r.Valor = v as string ?? ""; break;
                }
                Cambio(); RefrescarFilaCol();
            };
            gReglas.KeyDown += (s, e) => { if (e.KeyCode == Keys.Delete && !gReglas.IsCurrentCellInEditMode) { QuitarRegla(); e.Handled = true; } };
            var menuProp = MenuPropiedades(k =>
            {
                var c = ColActual; if (c == null || gReglas.CurrentRow == null || gReglas.CurrentRow.Index >= c.Reglas.Count) return;
                c.Reglas[gReglas.CurrentRow.Index].Propiedad = k; Cambio(); CargarReglas(); RefrescarFilaCol();
            });
            gReglas.CellMouseDown += (s, e) =>
            {
                if (e.Button != MouseButtons.Right || e.RowIndex < 0) return;
                gReglas.CurrentCell = gReglas.Rows[e.RowIndex].Cells[Math.Max(0, e.ColumnIndex)];
                if (e.ColumnIndex == 1) { Tema.Menu(menuProp); menuProp.Show(Cursor.Position); }
            };
            var barra = Tema.Fila(
                Tema.Boton("+ Regla", "Agrega una regla (se apilan)", tt, (s, e) => AgregarRegla(new Regla { Propiedad = "Capa", Operador = "Coincide", Valor = "*" })),
                Tema.Boton("Desde objeto…", "Designe un objeto y marque propiedades: cada una se vuelve una regla = valor", tt, (s, e) => ReglasDesdeObjeto()),
                Tema.Boton("Quitar", "Quita la regla (Supr)", tt, (s, e) => QuitarRegla()),
                rbTodas, rbAlguna);
            pag.Controls.Add(gReglas);
            pag.Controls.Add(barra);
            pag.Controls.Add(new Label { Dock = DockStyle.Bottom, Height = 32, Tag = "suave", Text = "Sin reglas activas la columna toma todos los objetos del lote. Clic derecho en Propiedad: lista de propiedades." });
            return pag;
        }

        TabPage PaginaDato()
        {
            var pag = new TabPage("Dato") { ToolTipText = "La propiedad que se lee de cada objeto y su formato" };
            cboProp = new ComboBox { DropDownStyle = ComboBoxStyle.DropDown, Width = 170, AutoCompleteMode = AutoCompleteMode.SuggestAppend, AutoCompleteSource = AutoCompleteSource.ListItems };
            cboProp.Items.AddRange(Propiedades.Todas().ToArray());
            cboProp.TextChanged += (s, e) =>
            {
                if (cargando || ColActual == null) return;
                ColActual.Propiedad = cboProp.Text.Trim(); Cambio(); RefrescarFilaCol();
                lblAyudaProp.Text = Propiedades.Ayuda(cboProp.Text.Trim().EndsWith(":") ? cboProp.Text.Trim() : cboProp.Text.Contains(':') ? cboProp.Text.Substring(0, cboProp.Text.IndexOf(':') + 1) : cboProp.Text.Trim());
            };
            var btnLeer = Tema.Boton("Leer de objeto…", "Designe un objeto: lista todas sus propiedades (atributos, bloques dinámicos, Civil 3D, .NET) con su valor", tt, (s, e) =>
                Paleta.PedirObjeto("Elegir el dato a exportar", false, (l, tipo) =>
                {
                    var c = ColActual; if (c == null || l.Count == 0) return;
                    c.Propiedad = l[0].Item1;
                    if (c.Reglas.Count == 0) c.Reglas.Add(new Regla { Propiedad = "Tipo", Operador = "Coincide", Valor = tipo });
                    Cambio(); CargarColumnas();
                }));
            var bProp = Tema.Boton("▾", "Lista de propiedades por grupo", tt, null);
            var menuProp = MenuPropiedades(k => { cboProp.Text = k; if (k.EndsWith(":")) { cboProp.Focus(); cboProp.SelectionStart = k.Length; } });
            bProp.Click += (s, e) => { Tema.Menu(menuProp); menuProp.Show(bProp, 0, bProp.Height); };
            lblAyudaProp = Tema.Etiqueta("", true);
            lblAyudaProp.MaximumSize = new Size(360, 0);
            txtFactor = new TextBox { Width = 70 };
            tt.SetToolTip(txtFactor, "Multiplica los valores numéricos (p. ej. 0.001 para mm → m, 0.0001 para cm² → m²)");
            txtFactor.TextChanged += (s, e) => { if (!cargando && ColActual != null && Texto.Numero(txtFactor.Text, out var v)) { ColActual.Factor = v; Cambio(); } };
            numDec = new NumericUpDown { Minimum = -1, Maximum = 10, Width = 50 };
            tt.SetToolTip(numDec, "-1 = automático (hasta 4 decimales)");
            numDec.ValueChanged += (s, e) => { if (!cargando && ColActual != null) { ColActual.Decimales = (int)numDec.Value; Cambio(); } };
            txtPrefijo = new TextBox { Width = 60 }; txtSufijo = new TextBox { Width = 60 };
            txtPrefijo.TextChanged += (s, e) => { if (!cargando && ColActual != null) { ColActual.Prefijo = txtPrefijo.Text; Cambio(); } };
            txtSufijo.TextChanged += (s, e) => { if (!cargando && ColActual != null) { ColActual.Sufijo = txtSufijo.Text; Cambio(); } };

            var cont = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoScroll = true };
            cont.Controls.Add(Tema.Fila(Tema.Etiqueta("Propiedad:"), cboProp, bProp, btnLeer));
            cont.Controls.Add(Tema.Fila(lblAyudaProp));
            cont.Controls.Add(Tema.Fila(Tema.Etiqueta("Factor:"), txtFactor, Tema.Etiqueta("Decimales:"), numDec));
            cont.Controls.Add(Tema.Fila(Tema.Etiqueta("Prefijo:"), txtPrefijo, Tema.Etiqueta("Sufijo:"), txtSufijo));
            pag.Controls.Add(cont);
            return pag;
        }

        TabPage PaginaVarios()
        {
            var pag = new TabPage("Varios elementos") { ToolTipText = "Qué escribir cuando el lote tiene más de un objeto para esta columna" };
            cboProceso = Combo(NombresProceso, 140);
            tt.SetToolTip(cboProceso, "Qué escribir cuando el lote tiene más de un elemento para esta columna: Lista, Únicos, Primero, Último, Suma, Promedio, Mínimo, Máximo, Conteo, ConteoUnicos");
            cboProceso.SelectedIndexChanged += (s, e) =>
            {
                if (cboProceso.SelectedIndex >= 0) lblAyudaProceso.Text = AyudasProceso[cboProceso.SelectedIndex];
                if (!cargando && ColActual != null && cboProceso.SelectedIndex >= 0) { ColActual.Proceso = (Proceso)cboProceso.SelectedIndex; Cambio(); RefrescarFilaCol(); }
            };
            lblAyudaProceso = Tema.Etiqueta("", true);
            lblAyudaProceso.MaximumSize = new Size(420, 0);
            txtSep = new TextBox { Width = 50 };
            tt.SetToolTip(txtSep, "Separador para Lista y Únicos");
            txtSep.TextChanged += (s, e) => { if (!cargando && ColActual != null) { ColActual.Separador = txtSep.Text; Cambio(); } };
            cboOrden = Combo(NombresOrden, 170);
            tt.SetToolTip(cboOrden, "Orden de los elementos (Lista, Primero, Último y filas desplegadas). Y = de arriba hacia abajo.");
            cboOrden.SelectedIndexChanged += (s, e) => { if (!cargando && ColActual != null && cboOrden.SelectedIndex >= 0) { ColActual.Orden = (OrdenElementos)cboOrden.SelectedIndex; Cambio(); } };
            chkDesplegar = Casilla("Desplegar: cada elemento en una fila debajo de la fila del lote", v => { ColActual.Desplegar = v; RefrescarFilaCol(); });
            chkGuia = Casilla("Columna guía (identifica la fila y va primero)", v =>
            {
                ColActual.Guia = v;
                if (v) foreach (var o in P.Columnas) if (o != ColActual) o.Guia = false;
                CargarColumnas();
            });
            chkPorElemento = Casilla("Una fila por cada elemento guía del lote", v => { ColActual.FilaPorElemento = v; cboAsoc.Enabled = v; });
            cboAsoc = Combo(NombresAsociacion, 150);
            tt.SetToolTip(cboAsoc, "Cómo se reparten los demás objetos entre los elementos guía: el más cercano, o dentro del contorno (guía = polilínea cerrada)");
            cboAsoc.SelectedIndexChanged += (s, e) => { if (!cargando && ColActual != null && cboAsoc.SelectedIndex >= 0) { ColActual.Asociacion = (Asociacion)cboAsoc.SelectedIndex; Cambio(); } };

            var cont = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoScroll = true };
            cont.Controls.Add(Tema.Fila(Tema.Etiqueta("Escribir:"), cboProceso, Tema.Etiqueta("Separador:"), txtSep));
            cont.Controls.Add(Tema.Fila(lblAyudaProceso));
            cont.Controls.Add(Tema.Fila(Tema.Etiqueta("Ordenar por:"), cboOrden));
            cont.Controls.Add(Tema.Fila(chkDesplegar));
            cont.Controls.Add(Tema.Fila(chkGuia));
            cont.Controls.Add(Tema.Fila(chkPorElemento, Tema.Etiqueta("Asociar:"), cboAsoc));
            var ayuda = Tema.Etiqueta("Ejemplo: en modo Conjunto, guía = polilíneas cerradas con «una fila por elemento» y «Dentro», y otra columna con los textos: cada fila es una polilínea con los textos que contiene.", true);
            ayuda.MaximumSize = new Size(360, 0);
            cont.Controls.Add(Tema.Fila(ayuda));
            pag.Controls.Add(cont);
            return pag;
        }

        // ------------------------------------------------------------- pestaña Acciones

        TabPage PaginaAcciones()
        {
            var pag = new TabPage("3 · Acciones") { ToolTipText = "Opcional: modificar los objetos exportados" };
            gAcc = Grilla();
            gAcc.Columns.Add(new DataGridViewCheckBoxColumn { HeaderText = "Usar", Width = 38 });
            var tipo = new DataGridViewComboBoxColumn { HeaderText = "Acción", Width = 100, FlatStyle = FlatStyle.Flat };
            tipo.Items.AddRange(Motor.TiposAccion);
            gAcc.Columns.Add(tipo);
            gAcc.Columns.Add(new DataGridViewComboBoxColumn { HeaderText = "Objetos de", Width = 90, FlatStyle = FlatStyle.Flat, ToolTipText = "Columna cuyos objetos se modifican; (todas) = todos los objetos de la fila" });
            gAcc.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Parámetro", Width = 130 });
            gAcc.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "DX", Width = 40 });
            gAcc.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "DY", Width = 40 });
            gAcc.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Altura", Width = 45 });
            gAcc.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Resultado en columna", Width = 90, ToolTipText = "Solo LISP: si la función devuelve un texto o número, se escribe en esta columna" });
            gAcc.DataError += (s, e) => e.ThrowException = false;
            gAcc.SelectionChanged += (s, e) => AyudaAccion();
            gAcc.CellValueChanged += (s, e) =>
            {
                if (cargando || e.RowIndex < 0 || e.RowIndex >= P.Acciones.Count) return;
                var a = P.Acciones[e.RowIndex];
                var v = gAcc.Rows[e.RowIndex].Cells[e.ColumnIndex].Value;
                string t = v as string ?? Convert.ToString(v, Texto.Inv) ?? "";
                switch (e.ColumnIndex)
                {
                    case 0: a.Usar = v is bool b && b; break;
                    case 1: a.Tipo = t; AyudaAccion(); break;
                    case 2: a.Columna = t == "(todas)" ? "" : t; break;
                    case 3: a.Parametro = t; break;
                    case 4: if (Texto.Numero(t, out var dx)) a.DX = dx; break;
                    case 5: if (Texto.Numero(t, out var dy)) a.DY = dy; break;
                    case 6: if (Texto.Numero(t, out var h)) a.Altura = h; break;
                    case 7: a.ColumnaResultado = t.Trim(); break;
                }
                Cambio();
            };
            lblAyudaAcc = new Label { Dock = DockStyle.Bottom, Height = 64, Tag = "suave" };
            var barra = Tema.Fila(
                Tema.Boton("+ Acción", "Modifica los objetos exportados después de guardar: colores, capa, multileader o LISP", tt, (s, e) =>
                {
                    P.Acciones.Add(new Accion { Columna = P.Columnas.FirstOrDefault()?.Nombre ?? "" }); Cambio(); CargarAcciones();
                }),
                Tema.Boton("Quitar", null, tt, (s, e) => { if (gAcc.CurrentRow != null && gAcc.CurrentRow.Index < P.Acciones.Count) { P.Acciones.RemoveAt(gAcc.CurrentRow.Index); Cambio(); CargarAcciones(); } }),
                Tema.Boton("▲", null, tt, (s, e) => MoverAccion(-1)),
                Tema.Boton("▼", null, tt, (s, e) => MoverAccion(1)));
            chkAplicarAcc = Casilla("Aplicar las acciones al exportar", v => P.SinAcciones = !v, false);
            tt.SetToolTip(chkAplicarAcc, "Desmarcada: solo exporta; las acciones quedan guardadas para otra vez");
            pag.Controls.Add(gAcc);
            pag.Controls.Add(Tema.Fila(chkAplicarAcc));
            pag.Controls.Add(barra);
            pag.Controls.Add(lblAyudaAcc);
            return pag;
        }

        void AyudaAccion()
        {
            var a = gAcc.CurrentRow != null && gAcc.CurrentRow.Index < P.Acciones.Count ? P.Acciones[gAcc.CurrentRow.Index] : null;
            lblAyudaAcc.Text = (a == null ? "Las acciones se ejecutan en orden, por cada fila, después de la vista previa. Todo se deshace con un solo U." : Motor.AyudaAccion(a.Tipo));
        }

        // ------------------------------------------------------------- pestaña Salida

        TabPage PaginaSalida()
        {
            var pag = new TabPage("2 · Salida") { ToolTipText = "Formato y archivo" };
            cboFormato = Combo(Salida.Formatos, 110);
            tt.SetToolTip(cboFormato, "CSV · XLSX (sin Excel instalado) · TXT tabulado · JSON · Tabla de AutoCAD · Portapapeles (pegar en Excel)");
            cboFormato.SelectedIndexChanged += (s, e) => { if (!cargando) { P.Salida.Formato = (string)cboFormato.SelectedItem; Cambio(); } };
            txtRuta = new TextBox { Width = 290 };
            tt.SetToolTip(txtRuta, "Variables: {DWGDIR} carpeta del dibujo · {DWG} nombre del dibujo · {PLANTILLA} · {FECHA} · {HORA}. La extensión se pone sola.");
            txtRuta.TextChanged += (s, e) => { if (!cargando) { P.Salida.Ruta = txtRuta.Text; Cambio(); } };
            var btnRuta = Tema.Boton("…", "Elegir carpeta y nombre", tt, (s, e) =>
            {
                using (var d = new SaveFileDialog { Filter = "Todos (*.*)|*.*", FileName = "{DWG}_{PLANTILLA}", OverwritePrompt = false })
                    if (d.ShowDialog(this) == DialogResult.OK) txtRuta.Text = Path.Combine(Path.GetDirectoryName(d.FileName), Path.GetFileNameWithoutExtension(d.FileName));
            });
            cboSepSalida = new ComboBox { DropDownStyle = ComboBoxStyle.DropDown, Width = 60 };
            cboSepSalida.Items.AddRange(new object[] { ";", ",", "tab", "|" });
            cboSepSalida.TextChanged += (s, e) => { if (!cargando) { P.Salida.Separador = cboSepSalida.Text; Cambio(); } };
            chkComa = Casilla("Coma decimal (12,50)", v => P.Salida.ComaDecimal = v, false);
            chkEncab = Casilla("Fila de encabezados", v => P.Salida.Encabezado = v, false);
            chkLote = Casilla("Columna «Lote» con el número de lote", v => P.Salida.ColumnaLote = v, false);
            chkAgregar = Casilla("Agregar al archivo si existe (CSV/TXT; útil con un LISP maestro)", v => P.Salida.Agregar = v, false);
            chkAbrir = Casilla("Abrir el archivo al terminar", v => P.Salida.Abrir = v, false);
            chkVista = Casilla("Vista previa antes de guardar", v => P.Salida.VistaPrevia = v, false);
            chkOrdenGuia = Casilla("Ordenar las filas por la columna guía (M-2 antes que M-10)", v => P.Salida.OrdenarPorGuia = v, false);
            chkResaltar = Casilla("Resaltar los lotes ya designados", v => P.Salida.ResaltarLotes = v, false);
            chkSeleccion = Casilla("Dejar seleccionados los objetos exportados", v => P.Salida.DejarSeleccion = v, false);
            txtAltura = new TextBox { Width = 50 };
            txtAltura.TextChanged += (s, e) => { if (!cargando && Texto.Numero(txtAltura.Text, out var v)) { P.Salida.AlturaTabla = v; Cambio(); } };

            var cont = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoScroll = true };
            cont.Controls.Add(Tema.Fila(Tema.Etiqueta("Formato:"), cboFormato, Tema.Etiqueta("Separador:"), cboSepSalida));
            cont.Controls.Add(Tema.Fila(Tema.Etiqueta("Archivo:"), txtRuta, btnRuta));
            cont.Controls.Add(Tema.Fila(Tema.Etiqueta("{DWGDIR} {DWG} {PLANTILLA} {FECHA} {HORA}", true)));
            foreach (var c in new Control[] { chkVista, chkEncab, chkLote, chkComa, chkOrdenGuia, chkAgregar, chkAbrir, chkResaltar, chkSeleccion }) cont.Controls.Add(Tema.Fila(c));
            cont.Controls.Add(Tema.Fila(Tema.Etiqueta("Altura de texto (Tabla):"), txtAltura));
            pag.Controls.Add(cont);
            return pag;
        }

        // ------------------------------------------------------------- pestaña LISP

        TabPage PaginaLisp()
        {
            var pag = new TabPage("4 · LISP") { ToolTipText = "Opcional: funciones LISP propias" };
            lstLisp = new ListBox { Dock = DockStyle.Fill, IntegralHeight = false };
            var barra = Tema.Fila(
                Tema.Boton("Agregar…", "Archivos .lsp con funciones de transformación que usa esta plantilla", tt, (s, e) =>
                {
                    using (var d = new OpenFileDialog { Filter = "AutoLISP (*.lsp)|*.lsp", Multiselect = true, InitialDirectory = Path.Combine(Estado.CarpetaContenido, "LISP") })
                        if (d.ShowDialog(this) == DialogResult.OK) { foreach (var f in d.FileNames) if (!P.ArchivosLisp.Contains(f)) P.ArchivosLisp.Add(f); Cambio(); CargarLisp(); }
                }),
                Tema.Boton("Quitar", null, tt, (s, e) => { if (lstLisp.SelectedIndex >= 0) { P.ArchivosLisp.RemoveAt(lstLisp.SelectedIndex); Cambio(); CargarLisp(); } }),
                Tema.Boton("Cargar ahora", "EXDCARGARLISP: carga en el dibujo actual los archivos de la lista", tt, (s, e) => Enviar("EXDCARGARLISP")),
                Tema.Boton("Ejemplos", "Abre la carpeta con los LISP de ejemplo (colores alternos, multileader)", tt, (s, e) => Abrir(Path.Combine(Estado.CarpetaContenido, "LISP"))),
                Tema.Boton("Guía", "Cómo escribir funciones LISP de transformación (GUIA_LISP.md)", tt, (s, e) => Abrir(Path.Combine(Estado.CarpetaContenido, "GUIA_LISP.md"))));
            var ayuda = new Label
            {
                Dock = DockStyle.Bottom, Height = 110, Tag = "suave",
                Text = "Una función de transformación se agrega en Acciones con tipo LISP y su nombre como parámetro. Recibe una lista con FILA, LOTE, VALOR, OBJETOS, DATOS y COLUMNAS; si devuelve un texto o número puede llenar una columna nueva.\n" +
                       "Debe estar registrada con (vl-acad-defun 'NOMBRE). LISP maestro: (exd-plantilla \"…\") (exd-exportar ss \"ruta\") o (exd-iniciar) (exd-agregar ss)… (exd-terminar \"ruta\")."
            };
            pag.Controls.Add(lstLisp);
            pag.Controls.Add(barra);
            pag.Controls.Add(ayuda);
            return pag;
        }

        // ============================================================= cargar datos en la interfaz

        public void Cargar()
        {
            if (P == null) return;
            cargando = true;
            try
            {
                cboPlantilla.Items.Clear();
                var l = Estado.Lista();
                if (!l.Contains(P.Nombre)) l.Insert(0, P.Nombre);
                cboPlantilla.Items.AddRange(l.Cast<object>().ToArray());
                cboPlantilla.SelectedItem = P.Nombre;
                txtDesc.Text = P.Descripcion;
                tt.SetToolTip(txtDesc, P.Descripcion);
                rbLotes.Checked = P.Modo == ModoIngreso.Lotes;
                rbConjunto.Checked = P.Modo == ModoIngreso.Conjunto;
                modificado = Estado.RutaActual == null || Estado.SinGuardar;
                lblMod.Text = modificado ? "● sin guardar" : "";
                var o = P.Salida;
                cboFormato.SelectedItem = Salida.Formatos.Contains(o.Formato) ? o.Formato : "CSV";
                cboSepSalida.Text = o.Separador;
                txtRuta.Text = o.Ruta;
                chkComa.Checked = o.ComaDecimal; chkEncab.Checked = o.Encabezado; chkLote.Checked = o.ColumnaLote; chkAgregar.Checked = o.Agregar;
                chkAbrir.Checked = o.Abrir; chkVista.Checked = o.VistaPrevia; chkOrdenGuia.Checked = o.OrdenarPorGuia; chkResaltar.Checked = o.ResaltarLotes;
                chkSeleccion.Checked = o.DejarSeleccion;
                chkAplicarAcc.Checked = !P.SinAcciones;
                txtAltura.Text = o.AlturaTabla.ToString(Texto.Inv);
            }
            finally { cargando = false; }
            CargarColumnas();
            CargarAcciones();
            CargarLisp();
            Resumen();
        }

        static readonly string[] NombresProceso = { "Lista (todos)", "Únicos", "Primero", "Último", "Suma", "Promedio", "Mínimo", "Máximo", "Cantidad", "Cantidad de únicos" };
        static readonly string[] AyudasProceso =
        {
            "Todos los valores separados por el separador, en el orden elegido.",
            "Los valores distintos, sin repetir (p. ej. las capas usadas).",
            "Solo el primer valor según el orden elegido.",
            "Solo el último valor según el orden elegido.",
            "Suma de los valores numéricos (p. ej. área total del lote).",
            "Promedio de los valores numéricos.",
            "El menor valor numérico.",
            "El mayor valor numérico.",
            "Cuántos objetos aportan a la columna.",
            "Cuántos valores distintos hay.",
        };
        static readonly string[] NombresOrden = { "Como se designaron", "X (izquierda → derecha)", "Y (arriba → abajo)", "Valor ascendente", "Valor descendente" };
        static readonly string[] NombresAsociacion = { "El más cercano", "Dentro del contorno" };

        /// <summary>Explica el modo, resume la plantilla y sugiere el siguiente paso.</summary>
        void Resumen()
        {
            if (P == null || lblEstado == null || btnExportar == null || lblPaso == null) return;
            bool lotes = P.Modo == ModoIngreso.Lotes;
            var guia = P.Columnas.FirstOrDefault(c => c.Guia);
            lblModo.Text = lotes
                ? "Designe un grupo de objetos y pulse Enter: es una fila. Repita con el siguiente grupo; Enter sin designar termina y guarda."
                : "Una sola selección (o la que ya tenga hecha) y Enter: se guarda." + (guia != null && guia.FilaPorElemento ? " Una fila por cada «" + guia.Nombre + "»." : " Todo queda en una fila; para una fila por objeto marque una columna guía con «una fila por elemento».");
            btnExportar.Text = lotes ? "▶ Exportar por lotes" : "▶ Exportar conjunto";
            string destino = P.Salida.Formato == "Tabla" ? "tabla en el dibujo" : P.Salida.Formato == "Portapapeles" ? "portapapeles" :
                P.Salida.Formato + (P.Salida.Ruta.StartsWith("{DWGDIR}", StringComparison.OrdinalIgnoreCase) ? " en la carpeta del dibujo" : "");
            int acc = P.SinAcciones ? 0 : P.Acciones.Count(a => a.Usar);
            lblEstado.Text = P.Columnas.Count + " columna(s)" + (guia != null ? " · guía: " + guia.Nombre : "") + (acc > 0 ? " · " + acc + " acción(es)" : "") + " · " + destino;
            lblPaso.Text = P.Columnas.Count == 0
                ? "Paso 1: pulse «+ Desde objeto…», designe un objeto del dibujo y elija el dato que quiere exportar."
                : P.Columnas.All(c => string.IsNullOrWhiteSpace(c.Propiedad))
                ? "Elija en «Dato» la propiedad de cada columna."
                : modificado ? "Use «Probar» para ver el resultado sin guardar nada. Guarde la plantilla (Ctrl+S) para conservar los cambios."
                : "Listo: pulse «" + btnExportar.Text.TrimStart('▶', ' ') + "» o «Probar» para ver la tabla antes.";
        }

        void CargarColumnas(int seleccionar = -1)
        {
            int sel = seleccionar >= 0 ? seleccionar : gCols.CurrentRow?.Index ?? 0;
            cargando = true;
            try
            {
                gCols.Rows.Clear();
                foreach (var c in P.Columnas)
                {
                    int i = gCols.Rows.Add(c.Guia, c.Nombre, c.Propiedad, NombresProceso[(int)c.Proceso], c.Desplegar, c.Visible, c.ResumenFiltro());
                    if (c.Guia) gCols.Rows[i].DefaultCellStyle.Font = Tema.FuenteNegrita;
                }
                if (gCols.Rows.Count > 0)
                {
                    sel = Math.Max(0, Math.Min(sel, gCols.Rows.Count - 1));
                    gCols.CurrentCell = gCols.Rows[sel].Cells[1];
                }
            }
            finally { cargando = false; }
            CargarDetalle();
        }

        void RefrescarFilaCol()
        {
            var c = ColActual; if (c == null) return;
            var row = gCols.CurrentRow;
            cargando = true;
            try
            {
                row.Cells[2].Value = c.Propiedad; row.Cells[3].Value = NombresProceso[(int)c.Proceso]; row.Cells[4].Value = c.Desplegar; row.Cells[6].Value = c.ResumenFiltro();
            }
            finally { cargando = false; }
        }

        void CargarDetalle()
        {
            if (cargando) return;
            var c = ColActual;
            tabDetalle.Enabled = c != null;
            if (c == null) { gReglas.Rows.Clear(); lblColSel.Text = "Agregue una columna para configurarla aquí."; return; }
            cargando = true;
            try
            {
                rbTodas.Checked = c.TodasLasReglas; rbAlguna.Checked = !c.TodasLasReglas;
                cboProp.Text = c.Propiedad;
                lblAyudaProp.Text = Propiedades.Ayuda(c.Propiedad);
                txtFactor.Text = c.Factor.ToString(Texto.Inv);
                numDec.Value = Math.Max(-1, Math.Min(10, c.Decimales));
                txtPrefijo.Text = c.Prefijo; txtSufijo.Text = c.Sufijo;
                cboProceso.SelectedIndex = (int)c.Proceso;
                lblAyudaProceso.Text = AyudasProceso[(int)c.Proceso];
                lblColSel.Text = "Columna «" + c.Nombre + "»" + (c.Guia ? "  (guía)" : "");
                txtSep.Text = c.Separador;
                cboOrden.SelectedIndex = (int)c.Orden;
                chkDesplegar.Checked = c.Desplegar; chkGuia.Checked = c.Guia; chkPorElemento.Checked = c.FilaPorElemento;
                chkPorElemento.Enabled = c.Guia;
                cboAsoc.SelectedIndex = (int)c.Asociacion; cboAsoc.Enabled = c.Guia && c.FilaPorElemento;
            }
            finally { cargando = false; }
            CargarReglas();
        }

        void CargarReglas()
        {
            var c = ColActual; if (c == null) return;
            int sel = gReglas.CurrentRow?.Index ?? 0;
            cargando = true;
            try
            {
                gReglas.Rows.Clear();
                foreach (var r in c.Reglas)
                {
                    int i = gReglas.Rows.Add(r.Usar, r.Propiedad, Patron.Operadores.Contains(r.Operador) ? r.Operador : "Coincide", r.Valor);
                    gReglas.Rows[i].Cells[1].ToolTipText = Propiedades.Ayuda(r.Propiedad);
                }
                if (gReglas.Rows.Count > 0) gReglas.CurrentCell = gReglas.Rows[Math.Min(sel, gReglas.Rows.Count - 1)].Cells[1];
            }
            finally { cargando = false; }
        }

        void CargarAcciones()
        {
            cargando = true;
            try
            {
                var colCombo = (DataGridViewComboBoxColumn)gAcc.Columns[2];
                colCombo.Items.Clear();
                colCombo.Items.Add("(todas)");
                foreach (var c in P.Columnas) if (!colCombo.Items.Contains(c.Nombre)) colCombo.Items.Add(c.Nombre);
                foreach (var a in P.Acciones) if (!string.IsNullOrEmpty(a.Columna) && !colCombo.Items.Contains(a.Columna)) colCombo.Items.Add(a.Columna);
                gAcc.Rows.Clear();
                foreach (var a in P.Acciones)
                    gAcc.Rows.Add(a.Usar, Motor.TiposAccion.Contains(a.Tipo) ? a.Tipo : "ColorAlternado", string.IsNullOrEmpty(a.Columna) ? "(todas)" : a.Columna, a.Parametro,
                        a.DX.ToString(Texto.Inv), a.DY.ToString(Texto.Inv), a.Altura.ToString(Texto.Inv), a.ColumnaResultado);
            }
            finally { cargando = false; }
            AyudaAccion();
        }

        void CargarLisp()
        {
            lstLisp.Items.Clear();
            foreach (var f in P.ArchivosLisp) lstLisp.Items.Add(f);
        }

        // ============================================================= operaciones

        void AgregarColumna(Columna c)
        {
            c ??= new Columna { Nombre = "Dato " + (P.Columnas.Count + 1), Propiedad = "Capa", Reglas = { new Regla { Propiedad = "Tipo", Operador = "Coincide", Valor = "*" } } };
            int i = Math.Min(P.Columnas.Count, (gCols.CurrentRow?.Index ?? P.Columnas.Count - 1) + 1);
            P.Columnas.Insert(i, c);
            Cambio(); CargarColumnas(i);
        }

        void ColumnaDesdeObjeto()
        {
            Paleta.PedirObjeto("Nueva columna: elija el dato", false, (l, tipo) =>
            {
                var (k, _) = l[0];
                AgregarColumna(new Columna { Nombre = k.Contains(':') ? k.Substring(k.IndexOf(':') + 1) : k, Propiedad = k, Reglas = { new Regla { Propiedad = "Tipo", Operador = "Coincide", Valor = tipo } } });
            });
        }

        void QuitarColumna()
        {
            var c = ColActual; if (c == null) return;
            int i = gCols.CurrentRow.Index;
            P.Columnas.RemoveAt(i);
            Cambio(); CargarColumnas(Math.Max(0, i - 1));
        }

        void MoverColumna(int d)
        {
            var c = ColActual; if (c == null) return;
            int i = gCols.CurrentRow.Index, j = i + d;
            if (j < 0 || j >= P.Columnas.Count) return;
            P.Columnas.RemoveAt(i); P.Columnas.Insert(j, c);
            Cambio(); CargarColumnas(j);
        }

        void MoverAccion(int d)
        {
            if (gAcc.CurrentRow == null) return;
            int i = gAcc.CurrentRow.Index, j = i + d;
            if (i >= P.Acciones.Count || j < 0 || j >= P.Acciones.Count) return;
            var a = P.Acciones[i]; P.Acciones.RemoveAt(i); P.Acciones.Insert(j, a);
            Cambio(); CargarAcciones();
            gAcc.CurrentCell = gAcc.Rows[j].Cells[1];
        }

        void AgregarRegla(Regla r)
        {
            var c = ColActual; if (c == null) return;
            c.Reglas.Add(r);
            Cambio(); CargarReglas(); RefrescarFilaCol();
            gReglas.CurrentCell = gReglas.Rows[gReglas.Rows.Count - 1].Cells[3];
        }

        void QuitarRegla()
        {
            var c = ColActual; if (c == null || gReglas.CurrentRow == null || gReglas.CurrentRow.Index >= c.Reglas.Count) return;
            c.Reglas.RemoveAt(gReglas.CurrentRow.Index);
            Cambio(); CargarReglas(); RefrescarFilaCol();
        }

        void ReglasDesdeObjeto()
        {
            Paleta.PedirObjeto("Crear reglas desde un objeto", true, (l, tipo) =>
            {
                var c = ColActual; if (c == null) return;
                foreach (var (k, v) in l) c.Reglas.Add(new Regla { Propiedad = k, Operador = "=", Valor = v });
                Cambio(); CargarReglas(); RefrescarFilaCol();
            });
        }

        ContextMenuStrip MenuPropiedades(Action<string> alElegir)
        {
            var m = new ContextMenuStrip();
            foreach (var (grupo, claves) in Propiedades.Grupos)
            {
                var g = new ToolStripMenuItem(grupo);
                foreach (var k in claves)
                {
                    var it = new ToolStripMenuItem(k) { ToolTipText = Propiedades.Ayuda(k) };
                    it.Click += (s, e) => alElegir(k);
                    g.DropDownItems.Add(it);
                }
                m.Items.Add(g);
            }
            return m;
        }

        void Nueva(bool duplicar)
        {
            var nombre = PedirTexto.Pedir(this, duplicar ? "Duplicar plantilla" : "Nueva plantilla", "Nombre:", duplicar ? P.Nombre + " (copia)" : "Nueva plantilla");
            if (string.IsNullOrWhiteSpace(nombre)) return;
            if (File.Exists(Estado.RutaDe(nombre)) && MessageBox.Show(this, "Ya existe \"" + nombre + "\". ¿Reemplazarla?", "Exportar datos", MessageBoxButtons.YesNo) != DialogResult.Yes) return;
            var p = duplicar ? P.Clonar() : new Plantilla
            {
                Columnas = { new Columna { Nombre = "Nombre", Guia = true, Propiedad = "Texto", Proceso = Proceso.Unicos, Reglas = { new Regla { Propiedad = "Tipo", Operador = "Coincide", Valor = "TEXT,MTEXT" } } } }
            };
            p.Nombre = nombre;
            Estado.Actual = p;
            Estado.RutaActual = null;
            Estado.Guardar(Estado.RutaDe(nombre));
            modificado = false;
        }

        void Renombrar()
        {
            var nombre = PedirTexto.Pedir(this, "Renombrar plantilla", "Nombre nuevo:", P.Nombre);
            if (string.IsNullOrWhiteSpace(nombre) || nombre == P.Nombre) return;
            var vieja = Estado.RutaActual;
            P.Nombre = nombre;
            Estado.Guardar(Estado.RutaDe(nombre));
            try { if (vieja != null && File.Exists(vieja) && !vieja.Equals(Estado.RutaActual, StringComparison.OrdinalIgnoreCase)) File.Delete(vieja); } catch { }
            modificado = false;
            Estado.Avisar();
        }

        void Guardar()
        {
            try
            {
                gCols.EndEdit(); gReglas.EndEdit(); gAcc.EndEdit();
                var r = Estado.Guardar();
                modificado = false;
                lblMod.Text = "";
                Resumen();
                lblPaso.Text = "Plantilla guardada: " + r;
            }
            catch (Exception ex) { MessageBox.Show(this, "No se pudo guardar: " + ex.Message, "Exportar datos"); }
        }

        void GuardarComo()
        {
            using (var d = new SaveFileDialog { Filter = "Plantilla ExportarDatos (*.json)|*.json", FileName = Salida.Limpiar(P.Nombre) + ".json" })
            {
                if (d.ShowDialog(this) != DialogResult.OK) return;
                try { P.Guardar(d.FileName); lblEstado.Text = "Copia guardada en " + d.FileName; }
                catch (Exception ex) { MessageBox.Show(this, ex.Message, "Exportar datos"); }
            }
        }

        void AbrirArchivo()
        {
            using (var d = new OpenFileDialog { Filter = "Plantilla ExportarDatos (*.json)|*.json" })
            {
                if (d.ShowDialog(this) != DialogResult.OK) return;
                try
                {
                    var p = Plantilla.Leer(d.FileName);
                    var destino = Estado.RutaDe(p.Nombre);
                    if (File.Exists(destino) && MessageBox.Show(this, "Ya existe una plantilla \"" + p.Nombre + "\". ¿Reemplazarla con la del archivo?", "Exportar datos", MessageBoxButtons.YesNo) != DialogResult.Yes) return;
                    Estado.Actual = p;
                    Estado.Guardar(destino);   // se copia a la carpeta de plantillas
                    modificado = false;
                }
                catch (Exception ex) { MessageBox.Show(this, "No es una plantilla válida: " + ex.Message, "Exportar datos"); }
            }
        }

        void Eliminar()
        {
            if (Estado.RutaActual == null) return;
            if (MessageBox.Show(this, "¿Eliminar la plantilla \"" + P.Nombre + "\"? El archivo va a la papelera de reciclaje.", "Exportar datos", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes) return;
            try
            {
                Microsoft.VisualBasic.FileIO.FileSystem.DeleteFile(Estado.RutaActual, Microsoft.VisualBasic.FileIO.UIOption.OnlyErrorDialogs, Microsoft.VisualBasic.FileIO.RecycleOption.SendToRecycleBin);
            }
            catch (Exception ex) { MessageBox.Show(this, ex.Message, "Exportar datos"); return; }
            Estado.RutaActual = null;
            var primera = Estado.Lista().FirstOrDefault();
            if (primera == null || !Estado.Cargar(primera, out _)) { Estado.Iniciar(); Estado.Avisar(); }
            modificado = false;
        }

        void RestaurarEjemplos()
        {
            foreach (var p in Estado.Ejemplos()) p.Guardar(Estado.RutaDe(p.Nombre));
            Estado.Avisar();
            lblEstado.Text = "Plantillas de ejemplo restauradas.";
        }

        void Enviar(string comando)
        {
            gCols.EndEdit(); gReglas.EndEdit(); gAcc.EndEdit();
            var doc = AcCore.DocumentManager.MdiActiveDocument;
            if (doc == null) return;
            if (modificado) lblEstado.Text = "Se usa la plantilla con los cambios sin guardar.";
            doc.SendStringToExecute("\x03\x03_" + comando + " ", true, false, true);
            try { Autodesk.AutoCAD.Internal.Utils.SetFocusToDwgView(); } catch { }
        }

        static void Abrir(string ruta)
        {
            try
            {
                if (!File.Exists(ruta) && !Directory.Exists(ruta)) { MessageBox.Show("No se encuentra:\n" + ruta, "Exportar datos"); return; }
                Process.Start(new ProcessStartInfo(ruta) { UseShellExecute = true });
            }
            catch { }
        }

        // ------------------------------------------------------------- ayudantes

        DataGridView Grilla()
        {
            var g = new DataGridView
            {
                Dock = DockStyle.Fill, AllowUserToAddRows = false, AllowUserToDeleteRows = false, AllowUserToResizeRows = false,
                RowHeadersVisible = false, SelectionMode = DataGridViewSelectionMode.FullRowSelect, MultiSelect = false,
                EditMode = DataGridViewEditMode.EditOnKeystrokeOrF2, ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.AutoSize,
                ShowCellToolTips = true, Font = Tema.Fuente
            };
            g.RowTemplate.Height = 22;
            g.CurrentCellDirtyStateChanged += (s, e) =>
            {
                if (g.IsCurrentCellDirty && (g.CurrentCell is DataGridViewCheckBoxCell || g.CurrentCell is DataGridViewComboBoxCell))
                    g.CommitEdit(DataGridViewDataErrorContexts.Commit);
            };
            g.CellClick += (s, e) =>
            {
                if (e.RowIndex >= 0 && e.ColumnIndex >= 0 && g.Columns[e.ColumnIndex] is DataGridViewComboBoxColumn) { g.BeginEdit(true); if (g.EditingControl is ComboBox cb) cb.DroppedDown = true; }
            };
            return g;
        }

        ComboBox Combo(string[] items, int ancho)
        {
            var c = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = ancho };
            c.Items.AddRange(items);
            return c;
        }

        CheckBox Casilla(string texto, Action<bool> alCambiar, bool deColumna = true)
        {
            var c = new CheckBox { Text = texto, AutoSize = true, Margin = new Padding(3, 4, 3, 2) };
            c.CheckedChanged += (s, e) =>
            {
                if (cargando) return;
                if (deColumna && ColActual == null) return;
                alCambiar(c.Checked);
                Cambio();
                if (deColumna) CargarDetalleSinReglas();
            };
            return c;
        }

        void CargarDetalleSinReglas()
        {
            var c = ColActual; if (c == null) return;
            cargando = true;
            try { chkPorElemento.Enabled = c.Guia; cboAsoc.Enabled = c.Guia && c.FilaPorElemento; }
            finally { cargando = false; }
            RefrescarFilaCol();
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (keyData == (Keys.Control | Keys.S)) { Guardar(); return true; }
            return base.ProcessCmdKey(ref msg, keyData);
        }
    }
}
