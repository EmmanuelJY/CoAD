// Ventana del instalador: qué hay en el equipo, instalar o actualizar, y desinstalar.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Windows.Forms;

namespace PanelSpotify.Setup
{
    internal sealed class SetupForm : Form
    {
        private static readonly Color Ink = Color.FromArgb(38, 43, 50), Dim = Color.FromArgb(92, 100, 111),
            Accent = Color.FromArgb(6, 116, 176), Good = Color.FromArgb(20, 110, 60), Bad = Color.FromArgb(170, 35, 25);

        private readonly string _target;
        private readonly Label _found = NewLabel(10f, Ink);
        private readonly Label _status = NewLabel(10f, Dim);
        private readonly Button _install = new Button();
        private readonly Button _remove = new Button();

        public SetupForm(string target)
        {
            _target = target;
            Text = "Instalador del Panel de Spotify";
            Font = new Font("Segoe UI", 10f);
            BackColor = Color.White;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            AutoScaleDimensions = new SizeF(96f, 96f);
            AutoScaleMode = AutoScaleMode.Dpi;
            ClientSize = new Size(480, 330);
            using (Stream s = Assembly.GetExecutingAssembly().GetManifestResourceStream("setup.ico"))
                if (s != null) Icon = new Icon(s);

            Label title = NewLabel(17f, Ink);
            title.Font = new Font("Segoe UI Semibold", 17f);
            title.Text = "Panel de Spotify para AutoCAD";
            title.SetBounds(24, 20, 432, 38);
            Label sub = NewLabel(10f, Dim);
            sub.Text = "Versión " + Program.Version + ". Se instala solo para tu usuario, sin permisos de administrador.";
            sub.SetBounds(24, 60, 432, 42);
            _found.SetBounds(24, 110, 432, 72);
            _status.SetBounds(24, 188, 432, 72);

            Style(_install, true);
            _install.SetBounds(24, 272, 150, 38);
            _install.Click += (s, e) => Run(Install);
            Style(_remove, false);
            _remove.Text = "Desinstalar";
            _remove.SetBounds(184, 272, 130, 38);
            _remove.Click += (s, e) => Run(Remove);
            var close = new Button { Text = "Cerrar", DialogResult = DialogResult.Cancel };
            Style(close, false);
            close.SetBounds(346, 272, 110, 38);
            close.Click += (s, e) => Close();

            Controls.AddRange(new Control[] { title, sub, _found, _status, _install, _remove, close });
            AcceptButton = _install;
            CancelButton = close;

            List<string> products = Machine.Products();
            if (products.Count > 3)
            {
                int more = products.Count - 2;
                products.RemoveRange(2, more);
                products.Add("y " + more + " más");
            }
            _found.Text = products.Count > 0
                ? "Encontrado en este equipo:\n" + string.Join("\n", products.ToArray())
                : "No encontré AutoCAD ni Civil 3D 2026 o 2027.\nPuedes instalarlo igual: se cargará cuando los tengas.";
            RefreshButtons();
            Say(Machine.HasWebView2() ? "" : "Falta Microsoft Edge WebView2 Runtime. Sin él, el panel no podrá abrirse.", Bad);
        }

        private void Install()
        {
            bool inUse;
            using (Stream zip = Program.Bundle()) inUse = Installer.Install(zip, _target);
            Say((inUse || Machine.IsAutoCadRunning()
                    ? "Listo. Guarda tus dibujos y reinicia AutoCAD o Civil 3D para usar esta versión."
                    : "Listo. Abre AutoCAD o Civil 3D.") + "\nDespués escribe SPOTIFY o usa la pestaña Spotify.", Good);
        }

        private void Remove()
        {
            if (MessageBox.Show(this, "¿Quitar el Panel de Spotify de AutoCAD y Civil 3D?", Text,
                    MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) != DialogResult.Yes) return;
            Installer.Uninstall(_target);
            Say("Desinstalado. Tus dibujos no se tocaron.", Good);
        }

        private void Run(Action action)
        {
            _install.Enabled = _remove.Enabled = false;
            UseWaitCursor = true;
            try { action(); }
            catch (Exception e) { Say("No se pudo completar: " + e.Message, Bad); }
            finally { UseWaitCursor = false; RefreshButtons(); }
        }

        private void RefreshButtons()
        {
            string version = Installer.InstalledVersion(_target);
            _install.Enabled = true;
            _install.Text = version == null ? "Instalar" : version == Program.Version ? "Reinstalar" : "Actualizar";
            _remove.Enabled = version != null;
        }

        private void Say(string text, Color color)
        {
            _status.ForeColor = color;
            _status.Text = text;
        }

        private static Label NewLabel(float size, Color color) =>
            new Label { AutoSize = false, Font = new Font("Segoe UI", size), ForeColor = color };

        private static void Style(Button b, bool primary)
        {
            b.FlatStyle = FlatStyle.Flat;
            b.FlatAppearance.BorderColor = primary ? Accent : Color.FromArgb(190, 197, 205);
            b.BackColor = primary ? Accent : Color.White;
            b.ForeColor = primary ? Color.White : Ink;
        }
    }
}
