using System;
using System.Drawing;
using System.IO;
using System.Windows.Forms;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Application;

namespace ExportarImagen
{
    /// Cuadro de configuracion (EXPIMGCFG)
    static class Dialogo
    {
        static readonly int[] Dpis = { 96, 150, 200, 300, 400, 600, 1200 };

        public static bool Mostrar(Config c)
        {
            using (var f = new Form())
            {
                f.Text = "Exportar imagen - configuracion";
                f.FormBorderStyle = FormBorderStyle.FixedDialog;
                f.MaximizeBox = false; f.MinimizeBox = false;
                f.StartPosition = FormStartPosition.CenterScreen;
                f.AutoScaleMode = AutoScaleMode.Dpi;
                f.Font = new Font("Segoe UI", 9f);
                f.ClientSize = new Size(560, 520);

                // --- formato
                var gFmt = Grupo(f, "Formato (se guarda y se inserta)", 10, 10, 260, 140);
                var rSvg = Radio(gFmt, "SVG  (vectorial, Office 365)", 22);
                var rEmf = Radio(gFmt, "EMF  (vectorial, todo Office)", 50);
                var rPng = Radio(gFmt, "PNG  (transparente)", 78);
                var rJpg = Radio(gFmt, "JPEG (fondo blanco, liviano)", 106);

                var gRas = Grupo(f, "PNG / JPEG", 280, 10, 270, 140);
                Etiqueta(gRas, "Resolucion (ppp):", 12, 26);
                var cDpi = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Left = 140, Top = 22, Width = 110 };
                foreach (var d in Dpis) cDpi.Items.Add(d.ToString());
                if (Array.IndexOf(Dpis, c.Dpi) < 0) cDpi.Items.Add(c.Dpi.ToString());
                cDpi.SelectedItem = c.Dpi.ToString();
                gRas.Controls.Add(cDpi);
                Etiqueta(gRas, "Calidad JPEG:", 12, 60);
                var nCal = new NumericUpDown { Minimum = 30, Maximum = 100, Value = c.Calidad, Left = 140, Top = 56, Width = 70 };
                gRas.Controls.Add(nCal);
                var kNav = new CheckBox { Text = "Generar con Edge (mas lento)", Left = 12, Top = 96, Width = 250, Checked = c.Motor == "Navegador" };
                gRas.Controls.Add(kNav);

                var gEmf = Grupo(f, "EMF", 10, 156, 540, 60);
                var pTipo = new Panel { Left = 8, Top = 20, Width = 300, Height = 30 };
                gEmf.Controls.Add(pTipo);
                var rPlus = new RadioButton { Text = "EMF+ (transparencia)", Left = 0, Top = 4, Width = 150, Checked = c.EmfTipo == "Plus" };
                var rClas = new RadioButton { Text = "Clasico (GDI)", Left = 155, Top = 4, Width = 130, Checked = c.EmfTipo != "Plus" };
                pTipo.Controls.Add(rPlus); pTipo.Controls.Add(rClas);
                var kCurv = new CheckBox { Text = "Textos como curvas", Left = 320, Top = 24, Width = 200, Checked = c.EmfTexto == "Curvas" };
                gEmf.Controls.Add(kCurv);

                // --- color / fondo / grosor
                var gCol = Grupo(f, "Color", 10, 222, 260, 110);
                var rOri = Radio(gCol, "Original", 22);
                var rCon = Radio(gCol, "Contraste (oscurece claros)", 50);
                var rNeg = Radio(gCol, "Negro (monocromo)", 78);
                var gFon = Grupo(f, "Fondo", 280, 222, 270, 52);
                var rTra = Radio(gFon, "Transparente", 20, 10, 120);
                var rBla = Radio(gFon, "Blanco", 20, 140, 100);
                var gGro = Grupo(f, "Grosor de linea", 280, 280, 270, 52);
                var rRea = Radio(gGro, "Reales", 20, 10, 120);
                var rUni = Radio(gGro, "Uniforme", 20, 140, 100);

                // --- excel
                var gXl = Grupo(f, "Excel", 10, 338, 540, 110);
                var pXl = new Panel { Left = 8, Top = 18, Width = 520, Height = 26 };
                gXl.Controls.Add(pXl);
                var rNo = new RadioButton { Text = "No enviar", Left = 0, Top = 2, Width = 100 };
                var rIns = new RadioButton { Text = "Insertar en la celda activa", Left = 105, Top = 2, Width = 200 };
                var rMac = new RadioButton { Text = "Enviar a macro:", Left = 310, Top = 2, Width = 120 };
                pXl.Controls.Add(rNo); pXl.Controls.Add(rIns); pXl.Controls.Add(rMac);
                var tMac = new TextBox { Left = 118, Top = 48, Width = 410, Text = c.Macro };
                Etiqueta(gXl, "Macro:", 12, 51);
                gXl.Controls.Add(tMac);
                var kSeg = new CheckBox { Text = "Convertir y enviar en segundo plano (AutoCAD queda libre al instante)", Left = 12, Top = 78, Width = 520, Checked = c.Segundo == "Si" };
                gXl.Controls.Add(kSeg);

                // --- carpeta
                var gDir = Grupo(f, "Carpeta de salida (vacio = junto al dibujo)", 10, 452, 540, 52);
                var tDir = new TextBox { Left = 12, Top = 20, Width = 440, Text = c.Carpeta };
                var bDir = new Button { Text = "...", Left = 460, Top = 18, Width = 60 };
                gDir.Controls.Add(tDir); gDir.Controls.Add(bDir);
                bDir.Click += (s, e) =>
                {
                    using (var fb = new FolderBrowserDialog { Description = "Carpeta de salida de las imagenes" })
                    {
                        if (Directory.Exists(tDir.Text)) fb.SelectedPath = tDir.Text;
                        if (fb.ShowDialog(f) == DialogResult.OK) tDir.Text = fb.SelectedPath;
                    }
                };

                var ok = new Button { Text = "Aceptar", DialogResult = DialogResult.OK, Left = 380, Top = 0, Width = 80 };
                var ca = new Button { Text = "Cancelar", DialogResult = DialogResult.Cancel, Left = 470, Top = 0, Width = 80 };
                f.ClientSize = new Size(560, 550);
                ok.Top = ca.Top = 514;
                f.Controls.Add(ok); f.Controls.Add(ca);
                f.AcceptButton = ok; f.CancelButton = ca;

                // valores
                (c.Formato == "SVG" ? rSvg : c.Formato == "EMF" ? rEmf : c.Formato == "JPG" ? rJpg : rPng).Checked = true;
                (c.Modo == "Original" ? rOri : c.Modo == "Negro" ? rNeg : rCon).Checked = true;
                (c.Fondo == "Blanco" ? rBla : rTra).Checked = true;
                (c.Grosor == "Uniforme" ? rUni : rRea).Checked = true;
                (c.Excel == "No" ? rNo : c.Excel == "Macro" ? rMac : rIns).Checked = true;

                Action estado = () =>
                {
                    bool ras = rPng.Checked || rJpg.Checked;
                    cDpi.Enabled = ras; kNav.Enabled = ras;
                    nCal.Enabled = rJpg.Checked;
                    gEmf.Enabled = rEmf.Checked;
                    if (rJpg.Checked) rBla.Checked = true;
                    rTra.Enabled = !rJpg.Checked;
                    tMac.Enabled = rMac.Checked;
                    kSeg.Enabled = !rSvg.Checked || !rNo.Checked;
                };
                foreach (var r in new[] { rSvg, rEmf, rPng, rJpg, rNo, rIns, rMac }) r.CheckedChanged += (s, e) => estado();
                estado();

                f.FormClosing += (s, e) =>
                {
                    if (f.DialogResult != DialogResult.OK) return;
                    string dir = tDir.Text.Trim().Trim('"');
                    if (dir != "" && !Directory.Exists(dir)) { MessageBox.Show(f, "La carpeta de salida no existe.", f.Text); e.Cancel = true; return; }
                    if (rMac.Checked && tMac.Text.Trim() == "") { MessageBox.Show(f, "Escriba el nombre de la macro.", f.Text); e.Cancel = true; return; }
                };

                if (AcApp.ShowModalDialog(f) != DialogResult.OK) return false;

                c.Formato = rSvg.Checked ? "SVG" : rEmf.Checked ? "EMF" : rJpg.Checked ? "JPG" : "PNG";
                c.Dpi = int.Parse((string)cDpi.SelectedItem);
                c.Calidad = (int)nCal.Value;
                c.Motor = kNav.Checked ? "Navegador" : "Rapido";
                c.EmfTipo = rPlus.Checked ? "Plus" : "Clasico";
                c.EmfTexto = kCurv.Checked ? "Curvas" : "Texto";
                c.Modo = rOri.Checked ? "Original" : rNeg.Checked ? "Negro" : "Contraste";
                c.Fondo = rBla.Checked ? "Blanco" : "Transparente";
                c.Grosor = rUni.Checked ? "Uniforme" : "Reales";
                c.Excel = rNo.Checked ? "No" : rMac.Checked ? "Macro" : "Insertar";
                c.Macro = tMac.Text.Trim() == "" ? c.Macro : tMac.Text.Trim();
                c.Segundo = kSeg.Checked ? "Si" : "No";
                c.Carpeta = tDir.Text.Trim().Trim('"');
                if (c.Formato == "JPG") c.Fondo = "Blanco";
                return true;
            }
        }

        static GroupBox Grupo(Control p, string t, int x, int y, int w, int h)
        {
            var g = new GroupBox { Text = t, Left = x, Top = y, Width = w, Height = h };
            p.Controls.Add(g); return g;
        }
        static RadioButton Radio(Control p, string t, int y, int x = 12, int w = 240)
        {
            var r = new RadioButton { Text = t, Left = x, Top = y, Width = w };
            p.Controls.Add(r); return r;
        }
        static void Etiqueta(Control p, string t, int x, int y)
        {
            p.Controls.Add(new Label { Text = t, Left = x, Top = y, AutoSize = true });
        }
    }
}
