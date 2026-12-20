// Editor de fórmula avanzado: caja de texto con funciones rápidas, un tramo "objetos" que se actualiza solo
// (lo arma la ventana Procesar) y referencias de celdas o rangos tomadas con el cursor en Excel.
// Pensado para compartirse entre la ventana Procesar objetos y el panel.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;

namespace VinculosMetradoExcel
{
    public sealed class EditorFormula : StackPanel
    {
        /// <summary>Parte del texto que el editor sigue mientras el usuario escribe alrededor (Ini = -1: no hay).</summary>
        sealed class Tramo { public int Ini = -1, Len; public bool Vale => Ini >= 0; public void Quitar() { Ini = -1; Len = 0; } }

        public readonly TextBox Caja = new TextBox
        {
            FontFamily = new FontFamily("Cascadia Mono, Consolas"), FontSize = 13, TextWrapping = TextWrapping.Wrap, AcceptsReturn = false,
            MinHeight = 46, MaxHeight = 120, VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
        };
        readonly ToggleButton bRef = new ToggleButton { Content = "⌖ Celdas de Excel", Padding = new Thickness(10, 3, 10, 3), Margin = new Thickness(0, 0, 6, 0) };
        readonly TextBlock tAyuda = new TextBlock { FontSize = 11.5, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 3, 0, 0) };
        readonly Tramo bloque = new Tramo(), referencia = new Tramo();
        readonly List<Tramo> tramos;
        bool interno;
        int caret;   // posición del cursor aunque la caja no tenga el foco (al elegir celdas en Excel)

        public bool Espanol;
        public string SepLista = ",";
        /// <summary>Se activa o desactiva el modo de tomar referencias de Excel.</summary>
        public event Action<bool> CambioCaptura;
        public event Action CambioTexto;

        public string Texto { get => Caja.Text; set { interno = true; Caja.Text = value ?? ""; interno = false; bloque.Quitar(); referencia.Quitar(); } }
        public bool Capturando => bRef.IsChecked == true;
        /// <summary>El tramo de objetos sigue en la fórmula (se actualiza al cambiar las opciones).</summary>
        public bool TieneBloque => bloque.Vale;

        public EditorFormula()
        {
            tramos = new List<Tramo> { bloque, referencia };
            Children.Add(Caja);
            var barra = new WrapPanel { Margin = new Thickness(0, 4, 0, 0) };
            bRef.ToolTip = "Activo: lo que selecciones en Excel entra como referencia en el cursor.";
            bRef.Checked += (a, e) => { referencia.Quitar(); Ayuda(); CambioCaptura?.Invoke(true); };
            bRef.Unchecked += (a, e) => { referencia.Quitar(); Ayuda(); CambioCaptura?.Invoke(false); };
            barra.Children.Add(bRef);
            barra.Children.Add(BotonF("SUM", "Suma lo elegido (o inserta la función)", () => Funcion("SUM", "")));
            barra.Children.Add(BotonF("AVERAGE", "Promedio de lo elegido (o inserta la función)", () => Funcion("AVERAGE", "")));
            barra.Children.Add(BotonF("ROUND", "Redondea lo elegido o toda la fórmula a 2 decimales", () => Funcion("ROUND", "2", true)));
            barra.Children.Add(BotonF("× n", "Multiplica lo elegido o toda la fórmula", () => Por()));
            Children.Add(barra);
            tAyuda.SetResourceReference(TextBlock.ForegroundProperty, "Texto2");
            Children.Add(tAyuda);
            Caja.TextChanged += AlCambiar;
            Caja.SelectionChanged += (a, e) => { if (Caja.IsKeyboardFocusWithin) caret = Caja.SelectionStart + Caja.SelectionLength; };
            Caja.PreviewKeyDown += (a, e) => { if (e.Key == System.Windows.Input.Key.Escape && Capturando) { bRef.IsChecked = false; e.Handled = true; } };
            Ayuda();
        }

        Button BotonF(string ingles, string tip, Action f)
        {
            var b = new Button { Padding = new Thickness(8, 2, 8, 2), Margin = new Thickness(0, 0, 4, 0), ToolTip = tip, Tag = ingles };
            b.Click += (a, e) => { f(); Caja.Focus(); };
            Loaded += (a, e) => b.Content = Nombre(ingles);
            return b;
        }

        string Nombre(string ingles)
        {
            var f = Formulas.Catalogo.FirstOrDefault(x => x.Ingles == ingles);
            return f == null ? ingles : f.Nombre(Espanol);
        }

        void Ayuda() => tAyuda.Text = Capturando
            ? "Elige celdas o rangos en Excel: entran en el cursor. Esc o el botón para terminar."
            : bloque.Vale ? "La parte de los objetos se actualiza sola con las opciones de arriba." : "";

        // ------------------------------------------------------------------ seguimiento de tramos

        void AlCambiar(object s, TextChangedEventArgs e)
        {
            if (interno) return;
            foreach (var c in e.Changes)
                foreach (var t in tramos)
                {
                    if (!t.Vale) continue;
                    if (c.Offset + c.RemovedLength <= t.Ini) t.Ini += c.AddedLength - c.RemovedLength;
                    else if (c.Offset >= t.Ini + t.Len) { }
                    else t.Quitar();
                }
            referencia.Quitar();   // al escribir, la próxima celda elegida se agrega en vez de reemplazar
            Ayuda();
            CambioTexto?.Invoke();
        }

        /// <summary>Reemplaza [ini, ini+len) por texto y corre los tramos que siguen. Devuelve el inicio.</summary>
        int Reemplazar(int ini, int len, string texto, Tramo propio)
        {
            var t = Caja.Text;
            ini = Math.Max(0, Math.Min(ini, t.Length)); len = Math.Max(0, Math.Min(len, t.Length - ini));
            interno = true;
            Caja.Text = t.Substring(0, ini) + texto + t.Substring(ini + len);
            interno = false;
            int d = texto.Length - len;
            foreach (var x in tramos)
            {
                if (x == propio || !x.Vale) continue;
                if (x.Ini >= ini + len) x.Ini += d;
                else if (x.Ini + x.Len > ini) x.Quitar();
            }
            if (propio != null) { propio.Ini = ini; propio.Len = texto.Length; }
            Caja.CaretIndex = caret = ini + texto.Length;
            CambioTexto?.Invoke();
            return ini;
        }

        // ------------------------------------------------------------------ objetos (ventana Procesar)

        /// <summary>Pone el texto de los objetos: actualiza su tramo, o arma "=objetos" si la fórmula está vacía.</summary>
        public void PonerObjetos(string texto)
        {
            texto = (texto ?? "").TrimStart('=');
            if (bloque.Vale) { Reemplazar(bloque.Ini, bloque.Len, texto, bloque); return; }
            var t = Caja.Text.Trim();
            if (t.Length == 0 || t == "=")
            {
                Texto = "=";
                if (texto.Length > 0) Reemplazar(1, 0, texto, bloque);
            }
            Ayuda();
        }

        /// <summary>Inserta los objetos en el cursor (o en lugar de lo elegido) y los sigue desde ahí.</summary>
        public void InsertarObjetos(string texto)
        {
            texto = (texto ?? "").TrimStart('=');
            if (texto.Length == 0) return;
            if (!Caja.Text.TrimStart().StartsWith("=")) { var sin = Caja.Text.Trim(); Texto = "=" + sin; caret = Caja.Text.Length; }
            int ini = Caja.IsKeyboardFocusWithin ? Caja.SelectionStart : Math.Min(caret, Caja.Text.Length);
            int len = Caja.IsKeyboardFocusWithin ? Caja.SelectionLength : 0;
            if (ini == 0) ini = Math.Min(1, Caja.Text.Length);
            bloque.Quitar();
            Reemplazar(ini, len, texto, bloque);
            Ayuda();
        }

        // ------------------------------------------------------------------ referencias de Excel

        /// <summary>Referencia elegida en Excel ("B3:B7" o "'Hoja 2'!B3"): reemplaza la anterior mientras no se escriba nada en medio.</summary>
        public void RecibirReferencia(string r)
        {
            if (!Capturando || string.IsNullOrEmpty(r)) return;
            if (referencia.Vale) { Reemplazar(referencia.Ini, referencia.Len, r, referencia); return; }
            if (!Caja.Text.TrimStart().StartsWith("=")) { Texto = "=" + Caja.Text.Trim(); caret = Caja.Text.Length; }
            int ini = Math.Max(1, Math.Min(caret, Caja.Text.Length));
            Reemplazar(ini, 0, r, referencia);
        }

        public void TerminarCaptura() { if (Capturando) bRef.IsChecked = false; }

        // ------------------------------------------------------------------ funciones

        (int ini, int len) Eleccion(bool todaSiNada)
        {
            int ini = Caja.SelectionStart, len = Caja.SelectionLength;
            if (len == 0 && todaSiNada)
            {
                var t = Caja.Text;
                int i = t.StartsWith("=") ? 1 : 0;
                return (i, t.Length - i);
            }
            return (ini, len);
        }

        /// <summary>Envuelve [ini, ini+len) con pre…post, corriendo los tramos que quedan dentro o después.</summary>
        void Envolver(int ini, int len, string pre, string post, int seleccionar = -1, int largoSel = 0)
        {
            var t = Caja.Text;
            interno = true;
            Caja.Text = t.Substring(0, ini) + pre + t.Substring(ini, len) + post + t.Substring(ini + len);
            interno = false;
            foreach (var x in tramos)
            {
                if (!x.Vale) continue;
                if (x.Ini >= ini && x.Ini + x.Len <= ini + len) x.Ini += pre.Length;
                else if (x.Ini >= ini + len) x.Ini += pre.Length + post.Length;
                else if (x.Ini + x.Len > ini) x.Quitar();
            }
            if (seleccionar >= 0) Caja.Select(seleccionar, largoSel); else Caja.CaretIndex = ini + pre.Length + len;
            caret = Caja.CaretIndex;
            CambioTexto?.Invoke();
        }

        void Funcion(string ingles, string arg, bool todaSiNada = false)
        {
            if (!Caja.Text.TrimStart().StartsWith("=")) { Texto = "=" + Caja.Text.Trim(); }
            var (ini, len) = Eleccion(todaSiNada);
            if (ini == 0 && Caja.Text.StartsWith("=")) { ini = 1; len = Math.Max(0, len - 1); }
            var post = arg.Length > 0 ? SepLista + arg + ")" : ")";
            if (len == 0) Envolver(ini, 0, Nombre(ingles) + "(", post);                      // cursor dentro de los paréntesis
            else if (arg.Length > 0) Envolver(ini, len, Nombre(ingles) + "(", post, ini + Nombre(ingles).Length + 1 + len + SepLista.Length, arg.Length);
            else Envolver(ini, len, Nombre(ingles) + "(", post);
            if (len == 0) { Caja.CaretIndex = caret = ini + Nombre(ingles).Length + 1; }
        }

        void Por()
        {
            if (!Caja.Text.TrimStart().StartsWith("=")) { Texto = "=" + Caja.Text.Trim(); }
            var (ini, len) = Eleccion(true);
            if (len == 0) return;
            Envolver(ini, len, "(", ")*2", ini + len + 3, 1);   // queda elegido el 2 para escribir el número
        }
    }
}
