// Interfaz del filtro (WinForms): cuadro modal de FSEL y ventana independiente de FSELW.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace FiltroSel
{
    /// Caja de busqueda: recibe Enter y Esc (no los pasa a los botones del cuadro).
    sealed class CajaBusqueda : TextBox
    {
        protected override bool IsInputKey(Keys k)
        {
            var b = k & Keys.KeyCode;
            return b == Keys.Enter || b == Keys.Escape || base.IsInputKey(k);
        }
    }

    sealed class Dialogo : Form
    {
        // Una pestaña por propiedad, con su lista de valores
        sealed class Pestana
        {
            public Propiedad P;
            public TabPage Page;
            public ListView Lv;
            public CajaBusqueda Txt;
            public Label Info;
            public Patron Filtro = new Patron("");
            public int Col; public bool Desc;
            public bool Llena, Sucia;
        }

        const string AYUDA = "Enter = marcar solo coincidencias · Mayús+Enter = añadir · Ctrl+Enter = quitar · Esc = limpiar\n" +
                             "Comodines * y ?  ·  varios términos con coma  ·  !texto excluye  ·  =texto coincidencia exacta";

        Modelo m;
        readonly bool flotante;        // ventana independiente (FSELW)
        readonly EstadoFiltro ultimo;
        readonly List<Pestana> pest = new List<Pestana>();
        readonly CajaBusqueda txtProps = new CajaBusqueda();
        readonly ListView lvProps = Lista();
        readonly Label infoProps = InfoLabel();
        readonly TabControl tabs = new TabControl { Dock = DockStyle.Fill };
        readonly CheckBox chkInv = new CheckBox { Text = "Invertir resultado", AutoSize = true };
        readonly Label lblRes = new Label { AutoSize = true, Font = new Font("Segoe UI", 9.5f, FontStyle.Bold) };
        readonly Button btnSel = Boton("Seleccionar"), btnCanc = Boton("Cancelar"),
                        btnRest = Boton("Restablecer"), btnUlt = Boton("Último filtro");
        readonly ToolTip tip = new ToolTip { AutoPopDelay = 15000 };
        readonly SplitContainer split = new SplitContainer { Dock = DockStyle.Fill, Orientation = Orientation.Horizontal };
        Patron filtroProps = new Patron("");
        bool guard;
        Font negrita;

        // Solo en la ventana independiente
        readonly CheckBox chkActivo = new CheckBox { Appearance = Appearance.Button, TextAlign = ContentAlignment.MiddleCenter, FlatStyle = FlatStyle.Flat, Dock = DockStyle.Left, Width = 230, Font = new Font("Segoe UI", 9.5f, FontStyle.Bold) };
        readonly Label lblAviso = new Label { Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft, AutoEllipsis = true, Padding = new Padding(8, 0, 0, 0) };
        readonly Button btnFiltrar = Boton("Filtrar selección"), btnAct = Boton("Actualizar");
        public event Action<EstadoFiltro> EstadoCambiado;
        public event Action<bool> ActivoCambiado;
        public event Action PideActualizar;
        public event Action<string> PideComando;

        public Dialogo(Modelo modelo, EstadoFiltro ult, double segLectura, bool ventana = false)
        {
            m = modelo; ultimo = ult; flotante = ventana;
            Font = new Font("Segoe UI", 9f);
            AutoScaleMode = AutoScaleMode.Dpi;
            StartPosition = FormStartPosition.CenterScreen;
            MinimizeBox = false; ShowInTaskbar = false;
            ClientSize = new Size(820, 700);
            MinimumSize = new Size(620, 520);

            // ---------------- apartado superior: propiedades
            var gProps = new GroupBox { Text = "Propiedades  (marcar = usar en el filtro)", Dock = DockStyle.Fill, Padding = new Padding(6) };
            lvProps.Columns.Add("Propiedad", 260);
            lvProps.Columns.Add("Valores marcados", 140);
            lvProps.Columns.Add("Objetos con valor marcado", 170);
            var filaProps = FilaBusqueda(txtProps, infoProps, "Buscar propiedad…");
            gProps.Controls.Add(filaProps);
            gProps.Controls.Add(lvProps);
            lvProps.BringToFront();
            split.Panel1.Controls.Add(gProps);

            // ---------------- apartado inferior: valores por propiedad
            var gVal = new GroupBox { Text = "Valores de cada propiedad  (marcar = el objeto pasa el filtro)", Dock = DockStyle.Fill, Padding = new Padding(6) };
            gVal.Controls.Add(tabs);
            split.Panel2.Controls.Add(gVal);
            CrearPestanas();

            // ---------------- pie
            var ayuda = new Label
            {
                Dock = DockStyle.Bottom, Height = 46, ForeColor = SystemColors.GrayText, Padding = new Padding(8, 2, 8, 0),
                Text = "Búsqueda: " + AYUDA.Replace("\n", "\n                  ")
            };
            var pie = new Panel { Dock = DockStyle.Bottom, Height = 46 };
            chkInv.Location = new Point(10, 14);
            lblRes.Location = new Point(150, 14);
            var botones = new FlowLayoutPanel { Dock = DockStyle.Right, FlowDirection = FlowDirection.RightToLeft, AutoSize = true, Padding = new Padding(0, 8, 6, 0), WrapContents = false };
            botones.Controls.AddRange(flotante ? new Control[] { btnCanc, btnSel, btnFiltrar, btnRest, btnAct }
                                               : new Control[] { btnCanc, btnSel, btnRest, btnUlt });
            btnSel.Width = flotante ? 180 : 150;
            if (flotante) { pie.Height = 82; botones.Dock = DockStyle.Bottom; btnFiltrar.Width = 120; }
            pie.Controls.Add(botones);
            pie.Controls.Add(chkInv);
            pie.Controls.Add(lblRes);

            Controls.Add(split);
            Controls.Add(ayuda);
            Controls.Add(pie);
            if (flotante) Controls.Add(PanelActivo());
            split.BringToFront();

            if (flotante) ConfigurarVentana();
            else
            {
                btnSel.DialogResult = DialogResult.OK;
                btnCanc.DialogResult = DialogResult.Cancel;
                CancelButton = btnCanc;
            }
            btnUlt.Enabled = ultimo != null;
            tip.SetToolTip(btnUlt, "Vuelve a aplicar el último filtro usado (también con el comando FSELR).");
            tip.SetToolTip(btnRest, "Desactiva todas las propiedades y vuelve a marcar todos los valores.");
            tip.SetToolTip(chkInv, "Selecciona los objetos que NO cumplen el filtro.");
            tip.SetToolTip(txtProps, AYUDA);
            Titulo(segLectura);

            // ---------------- eventos
            ConfigurarLista(lvProps, ItemsProps, MarcarProps);
            lvProps.SelectedIndexChanged += (s, e) =>
            {
                if (lvProps.SelectedItems.Count >= 1)
                {
                    var f = lvProps.FocusedItem != null && lvProps.FocusedItem.Selected ? lvProps.FocusedItem : lvProps.SelectedItems[0];
                    tabs.SelectedIndex = (int)f.Tag;
                }
            };
            txtProps.TextChanged += (s, e) => { filtroProps = new Patron(txtProps.Text); LlenarProps(); };
            txtProps.KeyDown += (s, e) => TeclaBusqueda(e, txtProps, mods =>
            {
                var pat = new Patron(txtProps.Text);
                var afectadas = new List<Propiedad>();
                foreach (var p in m.Props)
                {
                    bool c = pat.Cumple(p.Nombre);
                    if (mods == Keys.Shift) { if (c) p.Activa = true; }
                    else if (mods == Keys.Control) { if (c) p.Activa = false; }
                    else p.Activa = c && !pat.Vacio;
                    if (c) afectadas.Add(p);
                }
                if (afectadas.Count > 0 && !pat.Vacio) tabs.SelectedIndex = m.Props.IndexOf(afectadas[0]);
                Recalcular();
            });
            tabs.SelectedIndexChanged += (s, e) => MostrarPestana();
            chkInv.CheckedChanged += (s, e) => { m.Invertir = chkInv.Checked; Recalcular(); };
            btnRest.Click += (s, e) =>
            {
                m.Restablecer();
                guard = true; chkInv.Checked = false; guard = false;
                LimpiarBusquedas();
                Recalcular();
            };
            btnUlt.Click += (s, e) =>
            {
                m.AplicarEstado(ultimo);
                chkInv.Checked = m.Invertir;
                Recalcular();
            };
            Load += (s, e) =>
            {
                try { split.SplitterDistance = Math.Max(150, (int)(split.Height * 0.36)); } catch { }
                LlenarProps();
                Recalcular();
                MostrarPestana();
            };
            Shown += (s, e) => txtProps.Focus();
        }

        // ================================================================ ventana independiente
        Panel PanelActivo()
        {
            var pan = new Panel { Dock = DockStyle.Top, Height = 44, Padding = new Padding(6, 6, 6, 4) };
            pan.Controls.Add(chkActivo);
            pan.Controls.Add(lblAviso);
            lblAviso.BringToFront();
            return pan;
        }

        void ConfigurarVentana()
        {
            MinimumSize = new Size(720, 520);
            MaximizeBox = false;
            btnCanc.Text = "Cerrar";
            btnCanc.Click += (s, e) => Close();
            btnSel.Click += (s, e) => PideComando?.Invoke("FSELT");
            btnFiltrar.Click += (s, e) => PideComando?.Invoke("FSELA");
            btnAct.Click += (s, e) => PideActualizar?.Invoke();
            chkActivo.CheckedChanged += (s, e) => { if (!guard) ActivoCambiado?.Invoke(chkActivo.Checked); };
            tip.SetToolTip(chkActivo, "Con el filtrado activo, al seleccionar en el dibujo solo quedan los objetos que cumplen el filtro.\nSe puede cambiar en medio de un comando. Comando: FSELON");
            tip.SetToolTip(btnSel, "Selecciona todos los objetos del espacio actual que cumplen el filtro. Comando: FSELT");
            tip.SetToolTip(btnFiltrar, "Deja en la selección actual solo los objetos que cumplen el filtro. Comando: FSELA");
            tip.SetToolTip(btnAct, "Vuelve a leer los valores del dibujo y conserva el filtro.");
            tip.SetToolTip(btnCanc, "Cierra la ventana y apaga el filtrado activo.");
            MostrarActivo(false);
        }

        public void MostrarActivo(bool v)
        {
            if (IsDisposed) return;
            guard = true;
            chkActivo.Checked = v;
            guard = false;
            chkActivo.Text = v ? "● Filtrado activo: SÍ" : "○ Filtrado activo: NO";
            chkActivo.BackColor = v ? Color.FromArgb(198, 239, 206) : SystemColors.Control;
            chkActivo.ForeColor = v ? Color.FromArgb(0, 97, 0) : SystemColors.ControlText;
            Aviso(v ? "Seleccione en el dibujo: solo quedarán los objetos que cumplen." : "La selección en el dibujo no se filtra.");
        }

        public void Aviso(string t) { if (!IsDisposed) lblAviso.Text = t; }

        public void Ultima(int quedan, int fuera) =>
            Aviso("Última selección: " + quedan.ToString("N0") + " cumplen, " + fuera.ToString("N0") + " descartados.");

        /// Cambia los datos por una lectura nueva (el filtro ya viene aplicado) sin perder pestaña ni busquedas.
        public void Cargar(Modelo nuevo, double seg)
        {
            bool iguales = nuevo.Props.Count == m.Props.Count &&
                           nuevo.Props.Zip(m.Props, (a, b) => a.Clave == b.Clave && a.Valores.SequenceEqual(b.Valores)).All(x => x);
            string actual = tabs.SelectedIndex >= 0 && tabs.SelectedIndex < pest.Count ? pest[tabs.SelectedIndex].P.Clave : null;
            // Lo marcado en propiedades que no estan filtrando no forma parte del filtro: se conserva aparte
            foreach (var p in nuevo.Props.Where(x => !x.Activa))
            {
                var v = m.Props.Find(x => x.Clave == p.Clave);
                if (v == null) continue;
                p.Activa = v.Activa;
                var sin = new HashSet<string>(v.Valores.Where((x, i) => !v.Marcado[i]));
                if (!v.Activa) for (int i = 0; i < p.Valores.Length; i++) p.Marcado[i] = !sin.Contains(p.Valores[i]);
            }
            m = nuevo;
            if (iguales) for (int i = 0; i < pest.Count; i++) pest[i].P = m.Props[i];
            else
            {
                var antes = pest.ToDictionary(t => t.P.Clave);
                guard = true;
                tabs.SuspendLayout();
                try
                {
                    tabs.TabPages.Clear();
                    pest.Clear();
                    CrearPestanas();
                    foreach (var t in pest)
                        if (antes.TryGetValue(t.P.Clave, out var v)) { t.Col = v.Col; t.Desc = v.Desc; t.Txt.Text = v.Txt.Text; }
                    int k = m.Props.FindIndex(p => p.Clave == actual);
                    if (k >= 0) tabs.SelectedIndex = k;
                }
                finally { tabs.ResumeLayout(); guard = false; }
                foreach (var v in antes.Values) { v.Lv.ContextMenuStrip?.Dispose(); v.Page.Dispose(); }
                LlenarProps();
            }
            Titulo(seg);
            Recalcular();
        }

        /// Marca los valores de una propiedad que cumplen el patron; vacio o * = no filtrar por ella.
        public bool FijarPatron(string clave, string patron)
        {
            int k = m.Props.FindIndex(p => p.Clave.Equals(clave, StringComparison.OrdinalIgnoreCase));
            if (k < 0) return false;
            var pr = m.Props[k];
            var pat = new Patron(patron);
            for (int i = 0; i < pr.Valores.Length; i++) pr.Marcado[i] = pat.Cumple(pr.Valores[i]);
            pr.Extra.Clear();
            pr.Cambiada();
            if (pr.TodoMarcado) pr.Activa = false;
            tabs.SelectedIndex = k;
            Recalcular();
            return true;
        }

        // ================================================================ construccion
        void Titulo(double seg) =>
            Text = (flotante ? "FiltroSel: ventana de filtrado (FSELW)" : "Filtro de selección dinámico (FSEL)") +
                   "   ·   " + m.Ids.Length.ToString("N0") + " objetos leídos en " + seg.ToString("0.00") + " s";

        void CrearPestanas() { foreach (var p in m.Props) pest.Add(CrearPestana(p)); }

        static ListView Lista() => new ListView
        {
            Dock = DockStyle.Fill, View = View.Details, CheckBoxes = true, FullRowSelect = true, MultiSelect = true,
            HideSelection = false, GridLines = false
        };

        static Label InfoLabel() => new Label { Dock = DockStyle.Right, Width = 130, TextAlign = ContentAlignment.MiddleRight, ForeColor = SystemColors.GrayText };

        static Button Boton(string t) => new Button { Text = t, AutoSize = false, Width = 105, Height = 28, Margin = new Padding(4, 0, 0, 0) };

        Panel FilaBusqueda(CajaBusqueda txt, Label info, string marca)
        {
            var fila = new Panel { Dock = DockStyle.Top, Height = 30, Padding = new Padding(0, 2, 0, 4) };
            var lbl = new Label { Text = "🔍", Dock = DockStyle.Left, Width = 26, TextAlign = ContentAlignment.MiddleCenter };
            txt.Dock = DockStyle.Fill;
            txt.PlaceholderText = marca + "  (Enter marca las coincidencias)";
            tip.SetToolTip(txt, AYUDA);
            fila.Controls.Add(lbl);
            fila.Controls.Add(info);
            fila.Controls.Add(txt);
            txt.BringToFront();
            return fila;
        }

        Pestana CrearPestana(Propiedad p)
        {
            var t = new Pestana { P = p, Page = new TabPage(p.Nombre) { Padding = new Padding(4) }, Lv = Lista(), Txt = new CajaBusqueda(), Info = InfoLabel() };
            t.Lv.Columns.Add("Valor", 380);
            t.Lv.Columns.Add("Total", 80, HorizontalAlignment.Right);
            t.Lv.Columns.Add("Coinciden", 90, HorizontalAlignment.Right);
            var fila = FilaBusqueda(t.Txt, t.Info, "Buscar en " + p.Nombre.ToLowerInvariant() + "…");

            var bar = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 34, Padding = new Padding(0, 4, 0, 0), WrapContents = false };
            Button B(string txt, string ayuda, Action a)
            {
                var b = new Button { Text = txt, AutoSize = true, Height = 26, Margin = new Padding(0, 0, 6, 0) };
                b.Click += (s, e) => a();
                tip.SetToolTip(b, ayuda);
                bar.Controls.Add(b);
                return b;
            }
            B("Marcar todo", "Marca todos los valores visibles.", () => MarcarValores(t, Visibles(t), true));
            B("Desmarcar todo", "Desmarca todos los valores visibles.", () => MarcarValores(t, Visibles(t), false));
            B("Invertir", "Invierte la marca de los valores visibles.", () => InvertirValores(t));
            B("Solo con coincidencias", "Marca solo los valores que tienen objetos que cumplen los demás filtros.",
              () => { for (int i = 0; i < t.P.Valores.Length; i++) t.P.Marcado[i] = t.P.EnResultado[i] > 0; t.P.Cambiada(); Recalcular(); });
            var chkAct = new CheckBox { Text = "Usar esta propiedad", AutoSize = true, Margin = new Padding(14, 5, 0, 0) };
            chkAct.Tag = "act";
            chkAct.CheckedChanged += (s, e) => { if (guard || t.P.Activa == chkAct.Checked) return; t.P.Activa = chkAct.Checked; Recalcular(); };
            bar.Controls.Add(chkAct);

            t.Page.Controls.Add(fila);
            t.Page.Controls.Add(bar);
            t.Page.Controls.Add(t.Lv);
            t.Lv.BringToFront();
            tabs.TabPages.Add(t.Page);

            ConfigurarLista(t.Lv, () => t.Lv.Items.Cast<ListViewItem>(), (items, v) => MarcarValores(t, items, v));
            t.Lv.ColumnClick += (s, e) =>
            {
                if (t.Col == e.Column) t.Desc = !t.Desc; else { t.Col = e.Column; t.Desc = e.Column != 0; }
                LlenarValores(t);
            };
            t.Lv.Resize += (s, e) => AjustarColumnas(t.Lv);
            t.Txt.TextChanged += (s, e) => { t.Filtro = new Patron(t.Txt.Text); LlenarValores(t); };
            t.Txt.KeyDown += (s, e) => TeclaBusqueda(e, t.Txt, mods =>
            {
                var pat = new Patron(t.Txt.Text);
                var pr = t.P;
                for (int i = 0; i < pr.Valores.Length; i++)
                {
                    bool c = pat.Cumple(pr.Valores[i]);
                    if (mods == Keys.Shift) { if (c) pr.Marcado[i] = true; }
                    else if (mods == Keys.Control) { if (c) pr.Marcado[i] = false; }
                    else pr.Marcado[i] = c;
                }
                if (mods == Keys.None) pr.Extra.Clear();
                pr.Cambiada();
                Recalcular();
            });
            return t;
        }

        static void AjustarColumnas(ListView lv)
        {
            if (lv.Columns.Count < 3) return;
            int w = lv.ClientSize.Width - lv.Columns[1].Width - lv.Columns[2].Width - 2;
            if (w > 120) lv.Columns[0].Width = w;
        }

        /// Comportamiento comun de las listas: marcar varios a la vez, espacio, Ctrl+A y menu contextual.
        void ConfigurarLista(ListView lv, Func<IEnumerable<ListViewItem>> todos, Action<IEnumerable<ListViewItem>, bool> marcar)
        {
            lv.ItemChecked += (s, e) =>
            {
                if (guard) return;
                var it = e.Item;
                var items = it.Selected && lv.SelectedItems.Count > 1
                    ? lv.SelectedItems.Cast<ListViewItem>().ToList()
                    : new List<ListViewItem> { it };
                marcar(items, it.Checked);
            };
            lv.KeyDown += (s, e) =>
            {
                if (e.KeyCode == Keys.Space && lv.SelectedItems.Count > 0)
                {
                    var f = lv.FocusedItem != null && lv.FocusedItem.Selected ? lv.FocusedItem : lv.SelectedItems[0];
                    marcar(lv.SelectedItems.Cast<ListViewItem>().ToList(), !f.Checked);
                    e.Handled = e.SuppressKeyPress = true;
                }
                else if (e.KeyCode == Keys.A && e.Control)
                {
                    lv.BeginUpdate();
                    foreach (ListViewItem i in lv.Items) i.Selected = true;
                    lv.EndUpdate();
                    e.Handled = e.SuppressKeyPress = true;
                }
            };
            var menu = new ContextMenuStrip();
            menu.Items.Add("Marcar seleccionados", null, (s, e) => marcar(lv.SelectedItems.Cast<ListViewItem>().ToList(), true));
            menu.Items.Add("Desmarcar seleccionados", null, (s, e) => marcar(lv.SelectedItems.Cast<ListViewItem>().ToList(), false));
            menu.Items.Add("Marcar solo los seleccionados", null, (s, e) =>
            {
                var sel = new HashSet<ListViewItem>(lv.SelectedItems.Cast<ListViewItem>());
                var lista = todos().ToList();
                marcar(lista.Where(i => !sel.Contains(i)).ToList(), false);
                marcar(sel.ToList(), true);
            });
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add("Seleccionar todo (Ctrl+A)", null, (s, e) => { foreach (ListViewItem i in lv.Items) i.Selected = true; });
            menu.Opening += (s, e) =>
            {
                bool hay = lv.SelectedItems.Count > 0;
                for (int i = 0; i < 3; i++) menu.Items[i].Enabled = hay;
            };
            lv.ContextMenuStrip = menu;
        }

        void TeclaBusqueda(KeyEventArgs e, CajaBusqueda txt, Action<Keys> aplicar)
        {
            if (e.KeyCode == Keys.Enter)
            {
                aplicar(e.Modifiers & (Keys.Shift | Keys.Control));
                e.Handled = e.SuppressKeyPress = true;
            }
            else if (e.KeyCode == Keys.Escape)
            {
                if (txt.TextLength > 0) txt.Clear();
                else if (flotante) Autodesk.AutoCAD.Internal.Utils.SetFocusToDwgView();   // Esc no cierra la ventana
                else { DialogResult = DialogResult.Cancel; Close(); }
                e.Handled = e.SuppressKeyPress = true;
            }
        }

        void LimpiarBusquedas()
        {
            txtProps.Clear();
            foreach (var t in pest) if (t.Txt.TextLength > 0) t.Txt.Clear();
        }

        // ================================================================ propiedades (arriba)
        IEnumerable<ListViewItem> ItemsProps() => lvProps.Items.Cast<ListViewItem>();

        void MarcarProps(IEnumerable<ListViewItem> items, bool v)
        {
            bool cambio = false;
            foreach (var it in items)
            {
                var p = m.Props[(int)it.Tag];
                if (p.Activa != v) { p.Activa = v; cambio = true; }
            }
            if (cambio) Recalcular(); else RefrescarProps();
        }

        void LlenarProps()
        {
            guard = true;
            lvProps.BeginUpdate();
            try
            {
                lvProps.Items.Clear();
                for (int i = 0; i < m.Props.Count; i++)
                {
                    var p = m.Props[i];
                    if (!filtroProps.Cumple(p.Nombre)) continue;
                    lvProps.Items.Add(new ListViewItem(new[] { p.Nombre, "", "" }) { Tag = i, Checked = p.Activa });
                }
            }
            finally { lvProps.EndUpdate(); guard = false; }
            infoProps.Text = lvProps.Items.Count + " de " + m.Props.Count;
            RefrescarProps();
        }

        void RefrescarProps()
        {
            guard = true;
            lvProps.BeginUpdate();
            try
            {
                foreach (ListViewItem it in lvProps.Items)
                {
                    var p = m.Props[(int)it.Tag];
                    it.Checked = p.Activa;
                    int nm = p.NumMarcados;
                    it.SubItems[1].Text = nm + " de " + p.Valores.Length;
                    int obj = 0;
                    for (int i = 0; i < p.Total.Length; i++) if (p.Marcado[i]) obj += p.Total[i];
                    it.SubItems[2].Text = obj.ToString("N0");
                    bool filtra = p.Filtra;
                    it.Font = filtra ? (negrita ??= new Font(lvProps.Font, FontStyle.Bold)) : lvProps.Font;
                    it.ForeColor = p.Activa ? SystemColors.WindowText : SystemColors.GrayText;
                }
            }
            finally { lvProps.EndUpdate(); guard = false; }
        }

        // ================================================================ valores (abajo)
        IEnumerable<ListViewItem> Visibles(Pestana t) => t.Lv.Items.Cast<ListViewItem>();

        void MarcarValores(Pestana t, IEnumerable<ListViewItem> items, bool v)
        {
            bool cambio = false;
            foreach (var it in items)
            {
                int i = (int)it.Tag;
                if (t.P.Marcado[i] != v) { t.P.Marcado[i] = v; cambio = true; }
            }
            if (!cambio) { if (!guard) RefrescarValores(t); return; }   // evento espurio (p. ej. al crear la lista)
            t.P.Cambiada();
            Recalcular();
        }

        void InvertirValores(Pestana t)
        {
            foreach (ListViewItem it in t.Lv.Items) { int i = (int)it.Tag; t.P.Marcado[i] = !t.P.Marcado[i]; }
            t.P.Cambiada();
            Recalcular();
        }

        int[] Orden(Pestana t)
        {
            var p = t.P;
            var idx = Enumerable.Range(0, p.Valores.Length).Where(i => t.Filtro.Cumple(p.Valores[i])).ToArray();
            Comparison<int> cmp;
            switch (t.Col)
            {
                case 1: cmp = (a, b) => p.Total[a] != p.Total[b] ? p.Total[a].CompareTo(p.Total[b]) : a.CompareTo(b); break;
                case 2: cmp = (a, b) => p.EnResultado[a] != p.EnResultado[b] ? p.EnResultado[a].CompareTo(p.EnResultado[b]) : a.CompareTo(b); break;
                default: cmp = (a, b) => a.CompareTo(b); break;
            }
            Array.Sort(idx, t.Desc ? (a, b) => cmp(b, a) : cmp);
            return idx;
        }

        void LlenarValores(Pestana t)
        {
            var p = t.P;
            var orden = Orden(t);
            guard = true;
            t.Lv.BeginUpdate();
            try
            {
                t.Lv.Items.Clear();
                var items = new ListViewItem[orden.Length];
                for (int k = 0; k < orden.Length; k++)
                {
                    int i = orden[k];
                    items[k] = new ListViewItem(new[] { p.Valores[i], p.Total[i].ToString("N0"), "" }) { Tag = i, Checked = p.Marcado[i], UseItemStyleForSubItems = true };
                }
                t.Lv.Items.AddRange(items);
            }
            finally { t.Lv.EndUpdate(); guard = false; }
            t.Llena = true;
            t.Info.Text = orden.Length.ToString("N0") + " de " + p.Valores.Length.ToString("N0");
            RefrescarValores(t);
        }

        void RefrescarValores(Pestana t)
        {
            var p = t.P;
            guard = true;
            t.Lv.BeginUpdate();
            try
            {
                foreach (ListViewItem it in t.Lv.Items)
                {
                    int i = (int)it.Tag;
                    if (it.Checked != p.Marcado[i]) it.Checked = p.Marcado[i];
                    it.SubItems[1].Text = p.Total[i].ToString("N0");
                    it.SubItems[2].Text = p.EnResultado[i].ToString("N0");
                    var c = p.EnResultado[i] == 0 ? SystemColors.GrayText : SystemColors.WindowText;
                    if (it.ForeColor != c) it.ForeColor = c;
                }
                foreach (Control c in t.Page.Controls)
                    if (c is FlowLayoutPanel fl)
                        foreach (Control x in fl.Controls)
                            if (x is CheckBox cb && (string)cb.Tag == "act") cb.Checked = p.Activa;
            }
            finally { t.Lv.EndUpdate(); guard = false; }
            t.Sucia = false;
        }

        void MostrarPestana()
        {
            int i = tabs.SelectedIndex;
            if (i < 0 || i >= pest.Count) return;
            var t = pest[i];
            if (!t.Llena) { LlenarValores(t); AjustarColumnas(t.Lv); }
            else if (t.Sucia) RefrescarValores(t);
        }

        // ================================================================ recalculo
        void Recalcular()
        {
            if (guard) return;
            m.Recalcular();
            RefrescarProps();
            foreach (var t in pest)
            {
                bool filtra = t.P.Filtra;
                string tit = filtra ? "● " + t.P.Nombre + " (" + t.P.NumMarcados + "/" + t.P.Valores.Length + ")" : t.P.Nombre;
                if (t.Page.Text != tit) t.Page.Text = tit;
                t.Sucia = true;
            }
            MostrarPestana();
            int n = m.Ids.Length;
            lblRes.Text = "Resultado: " + m.Resultado.ToString("N0") + " de " + n.ToString("N0") + " objetos";
            btnSel.Text = (flotante ? "Seleccionar todos (" : "Seleccionar (") + m.Resultado.ToString("N0") + ")";
            btnSel.Enabled = m.Resultado > 0;
            EstadoCambiado?.Invoke(m.Estado());
        }
    }
}
