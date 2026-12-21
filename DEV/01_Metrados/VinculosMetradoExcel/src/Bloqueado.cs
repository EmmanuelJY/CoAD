// AutoCAD no puede atender un pedido (cuadro de diálogo abierto o comando en curso): explica el motivo y ofrece
// cancelar el comando, traer AutoCAD, reintentar o esperar a que quede libre (solo el último pedido espera).
using System;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using VinculosMetrado;

namespace VinculosMetradoExcel
{
    public static class Bloqueado
    {
        static int turno;   // cada pedido nuevo invalida la espera del anterior

        /// <summary>Corre un pedido a AutoCAD iniciado por el usuario. Si AutoCAD está bloqueado, muestra el motivo con opciones
        /// (o, con "Reintentar cuando AutoCAD quede libre", espera y lo repite solo). Devuelve true si el pedido se completó ahora.
        /// El pedido debe incluir lo que se hace con su resultado, porque puede repetirse más tarde.</summary>
        public static async Task<bool> Pedir(Func<Task> pedido, Action<string> estado)
        {
            int mio = ++turno;
            while (true)
            {
                try { await pedido(); return true; }
                catch (CadOcupadoException e)
                {
                    Registro.Log("AutoCAD bloqueado (" + e.Tipo + "): " + e.Message);
                    if (mio != turno) return false;
                    if (Vmx.Pref.ReintentarAlLiberar)
                    {
                        estado?.Invoke("⏳ " + e.Message + " Se hará en cuanto AutoCAD quede libre.");
                        Esperar(mio, pedido, estado);
                        return false;
                    }
                    switch (Ventana.Preguntar(e))
                    {
                        case Opcion.Cancelar:
                            try
                            {
                                await LibroVmt.Cad.CancelarComando();
                                await Task.Delay(400);         // AutoCAD procesa el Esc
                            }
                            catch (Exception ex) { estado?.Invoke("⚠ " + ex.Message); return false; }
                            continue;
                        case Opcion.Reintentar: continue;
                        case Opcion.Traer:
                            LibroVmt.Cad.TraerBloqueo(e);
                            estado?.Invoke(e.Message);
                            return false;
                        case Opcion.Esperar:
                            estado?.Invoke("⏳ Esperando a que AutoCAD quede libre…");
                            Esperar(mio, pedido, estado);
                            return false;
                        default:
                            estado?.Invoke("⚠ " + e.Message);
                            return false;
                    }
                }
            }
        }

        /// <summary>Consulta cada 1,5 s si AutoCAD quedó libre (hasta 3 min) y entonces repite el pedido. Si llega otro pedido, deja de esperar.</summary>
        static async void Esperar(int mio, Func<Task> pedido, Action<string> estado)
        {
            var fin = DateTime.Now.AddMinutes(3);
            try
            {
                while (DateTime.Now < fin)
                {
                    await Task.Delay(1500);
                    if (mio != turno || !LibroVmt.Cad.Conectado) return;
                    if (!await LibroVmt.Cad.Libre()) continue;
                    if (mio != turno) return;
                    try { await pedido(); return; }
                    catch (CadOcupadoException) { }      // volvió a ocuparse: seguir esperando
                }
                if (mio == turno) estado?.Invoke("⚠ AutoCAD siguió ocupado 3 minutos; se dejó de esperar. Vuelve a intentarlo.");
            }
            catch (Exception ex) { Registro.Log("espera de AutoCAD: " + ex); estado?.Invoke("⚠ " + ex.Message); }
        }

        public enum Opcion { Cerrar, Cancelar, Traer, Reintentar, Esperar }

        sealed class Ventana : Window
        {
            Opcion resultado = Opcion.Cerrar;

            public static Opcion Preguntar(CadOcupadoException e)
            {
                var w = new Ventana(e);
                try { new WindowInteropHelper(w).Owner = new IntPtr(Vmx.App.Hwnd); } catch { }
                w.ShowDialog();
                return w.resultado;
            }

            Ventana(CadOcupadoException e)
            {
                Title = "AutoCAD no puede atender ahora";
                Width = 440; SizeToContent = SizeToContent.Height; ResizeMode = ResizeMode.NoResize;
                WindowStartupLocation = WindowStartupLocation.CenterScreen;
                ShowInTaskbar = false; Topmost = true;
                Resources.MergedDictionaries.Add(Vmx.Recursos);
                SetResourceReference(BackgroundProperty, "Fondo");
                SetResourceReference(ForegroundProperty, "Texto");
                FontFamily = new FontFamily("Segoe UI Variable Text, Segoe UI");
                FontSize = 12.5;
                SourceInitialized += (a, b) => Tema.BarraDe(this);
                KeyDown += (a, k) => { if (k.Key == System.Windows.Input.Key.Escape) Close(); };

                var cuerpo = new StackPanel { Margin = new Thickness(16, 14, 16, 8) };
                string titulo = e.Tipo == "modal" ? "Hay un cuadro de diálogo abierto en AutoCAD"
                              : e.Tipo == "comando" ? "AutoCAD está en medio de un comando"
                              : "AutoCAD está ocupado";
                cuerpo.Children.Add(new TextBlock { Text = titulo, FontWeight = FontWeights.SemiBold, FontSize = 14, Margin = new Thickness(0, 0, 0, 6), TextWrapping = TextWrapping.Wrap });
                cuerpo.Children.Add(new TextBlock { Text = e.Message, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 6) });
                var ayuda = new TextBlock
                {
                    TextWrapping = TextWrapping.Wrap, FontSize = 11.5,
                    Text = e.Tipo == "modal"
                        ? "Mientras el cuadro esté abierto AutoCAD no puede seleccionar ni encuadrar. «Traer AutoCAD» lo pone al frente para que lo cierres; luego pulsa Reintentar."
                        : e.Tipo == "comando"
                        ? "«Cancelar comando» envía Esc Esc a AutoCAD (lo que llevabas del comando se pierde) y repite el pedido."
                        : "Puede estar calculando o regenerando. Espera un momento o déjalo esperando: el pedido se hará cuando AutoCAD quede libre.",
                };
                ayuda.SetResourceReference(TextBlock.ForegroundProperty, "Texto2");
                cuerpo.Children.Add(ayuda);

                var botones = new WrapPanel { Margin = new Thickness(16, 6, 16, 14), HorizontalAlignment = HorizontalAlignment.Right };
                Button primero = null;
                void Agregar(string t, Opcion o, string tip, bool primario = false)
                {
                    var b = new Button { Content = t, Padding = new Thickness(12, 4, 12, 4), Margin = new Thickness(0, 4, 6, 0), MinWidth = 76, ToolTip = tip };
                    b.Click += (a, k) => { resultado = o; Close(); };
                    if (primario) { b.SetResourceReference(StyleProperty, "Primario"); b.IsDefault = true; }
                    if (primero == null) primero = b;
                    botones.Children.Add(b);
                }
                if (e.PuedeCancelar) Agregar("Cancelar comando en AutoCAD", Opcion.Cancelar, "Envía Esc Esc a AutoCAD y repite el pedido", true);
                Agregar("Traer AutoCAD", Opcion.Traer, e.Tipo == "modal" ? "Pone el cuadro de diálogo al frente para cerrarlo" : "Pone AutoCAD al frente", e.Tipo == "modal");
                Agregar("Reintentar", Opcion.Reintentar, "Vuelve a enviar el pedido ahora", e.Tipo == "ocupado");
                Agregar("Esperar y hacerlo luego", Opcion.Esperar, "Repite el pedido solo en cuanto AutoCAD quede libre (hasta 3 min). Se puede dejar siempre así en Configuración.");
                var bc = new Button { Content = "Cerrar", Padding = new Thickness(12, 4, 12, 4), Margin = new Thickness(0, 4, 6, 0), MinWidth = 76, IsCancel = true };
                bc.Click += (a, k) => Close();
                botones.Children.Add(bc);

                var raiz = new DockPanel();
                DockPanel.SetDock(botones, Dock.Bottom);
                raiz.Children.Add(botones);
                raiz.Children.Add(cuerpo);
                Content = raiz;
            }
        }
    }
}
