using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Threading;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Runtime;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Application;
using AcCore = Autodesk.AutoCAD.ApplicationServices.Core.Application;

[assembly: ExtensionApplication(typeof(RuedaCAD.Plugin))]
[assembly: CommandClass(typeof(RuedaCAD.Comandos))]

namespace RuedaCAD
{
    public sealed class Plugin : IExtensionApplication
    {
        public const string Version = "2.2.0";

        internal static Config Cfg = new Config();
        internal static string UltimoError;
        internal static string UltimoRechazo;
        internal static RuedaVentana Ventana;
        internal static List<Disparador> Disparadores = new List<Disparador>();
        internal static Dispatcher Ui;

        private static FileSystemWatcher vigilante;
        private static DispatcherTimer recarga;
        private static int letrasEscritas;
        private static DateTime ultimaLetra;

        public void Initialize()
        {
            Ui = Dispatcher.CurrentDispatcher;
            Recargar(false);
            try
            {
                AcApp.PreTranslateMessage += AlMensaje;
                var dm = AcApp.DocumentManager;
                dm.DocumentActivated += (s, e) => letrasEscritas = 0;
                foreach (Document d in dm) Enganchar(d);
                dm.DocumentCreated += (s, e) => Enganchar(e.Document);
            }
            catch (System.Exception ex) { UltimoError = ex.Message; }

            Vigilar();
            PrepararEnReposo();   // ventana y ruedas listas antes de la primera pulsación
            Decir("\nRuedaCAD " + Version + " cargado. Tecla: " + Cfg.Tecla +
                  "  |  WHEEL abrir · WHEELCFG configurar · WHEELHELP comandos");
        }

        public void Terminate()
        {
            try { AcApp.PreTranslateMessage -= AlMensaje; } catch { }
            try { vigilante?.Dispose(); } catch { }
        }

        private static void Enganchar(Document d)
        {
            if (d == null) return;
            d.CommandWillStart += (s, e) => letrasEscritas = 0;
            d.CommandEnded += (s, e) => letrasEscritas = 0;
            d.CommandCancelled += (s, e) => letrasEscritas = 0;
            d.LispWillStart += (s, e) => letrasEscritas = 0;
        }

        internal static void Decir(string t)
        {
            try { AcCore.DocumentManager.MdiActiveDocument?.Editor.WriteMessage(t); } catch { }
        }

        // =====================================================================
        // Configuración
        // =====================================================================

        internal static bool Recargar(bool avisar)
        {
            try
            {
                Aplicar(Config.Cargar());
                if (avisar) Decir("\nRuedaCAD: configuración recargada (" + Cfg.Ruedas.Count + " ruedas)." +
                                  (UltimoError != null ? "  Aviso: " + UltimoError : ""));
                return true;
            }
            catch (System.Exception ex)
            {
                UltimoError = ex.Message;
                Decir("\nRuedaCAD: el archivo de configuración tiene un error y se sigue usando la configuración anterior.\n  " +
                      ex.Message + "\n  Archivo: " + Config.Archivo);
                return false;
            }
        }

        private static void Aplicar(Config c)
        {
            {
                Cfg = c;
                PrepararEnReposo();
                UltimoError = null;
                Disparadores = new List<Disparador>();
                var principal = Disparador.Parse(Cfg.Tecla, null);
                if (principal != null) Disparadores.Add(principal);
                else UltimoError = "Tecla no reconocida: \"" + Cfg.Tecla + "\"";
                foreach (var kv in Cfg.TeclasExtra)
                {
                    var d = Disparador.Parse(kv.Key, kv.Value);
                    if (d != null) Disparadores.Add(d);
                    else UltimoError = "Tecla extra no reconocida: \"" + kv.Key + "\"";
                }
            }
        }

        private static DateTime guardadoPropio = DateTime.MinValue;
        private static bool preparacionPendiente;

        /// <summary>
        /// Cuando AutoCAD queda libre: construye todas las ruedas (para que abrir sea instantáneo) e indexa
        /// en segundo plano las rutinas LISP (para que el primer uso de una rutina no espere a la búsqueda).
        /// </summary>
        private static void PrepararEnReposo()
        {
            if (preparacionPendiente || Ui == null) return;
            preparacionPendiente = true;
            Ui.BeginInvoke(DispatcherPriority.ApplicationIdle, new Action(() =>
            {
                preparacionPendiente = false;
                try { if (Ventana == null || !Ventana.Abierta) ObtenerVentana().Precalentar(VentanaAutoCAD(), Cfg); }
                catch (System.Exception ex) { UltimoError = "Precarga: " + ex.Message; }
                try
                {
                    var carpetas = CarpetasBusqueda();
                    System.Threading.Tasks.Task.Run(() => { try { Rutinas.Escanear(carpetas); } catch { } });
                }
                catch { }
            }));
        }

        /// <summary>Guarda la configuración que viene del editor y la aplica de inmediato.</summary>
        internal static void GuardarDesdeEditor(Config c)
        {
            guardadoPropio = DateTime.Now;
            c.Guardar();
            Aplicar(c);
            Decir("\nRuedaCAD: configuración guardada (" + Cfg.Ruedas.Count + " ruedas)." + (UltimoError != null ? "  Aviso: " + UltimoError : ""));
        }

        internal static bool Prueba;

        /// <summary>Abre una rueda con una configuración sin guardar; lo elegido no se ejecuta.</summary>
        internal static void Probar(Config c, string rueda)
        {
            var r = c.Buscar(rueda);
            if (r == null) return;
            Prueba = true;
            ObtenerVentana().Abrir(c, r, null, false, "modo de prueba", VentanaAutoCAD(), Centro(c));
        }

        private static void Vigilar()
        {
            try
            {
                recarga = new DispatcherTimer(TimeSpan.FromMilliseconds(400), DispatcherPriority.Background, (s, e) =>
                {
                    recarga.Stop();
                    if ((DateTime.Now - guardadoPropio).TotalSeconds < 2) return;
                    Recargar(true);
                }, Ui);
                recarga.Stop();
                vigilante = new FileSystemWatcher(Config.Carpeta, "RuedaCAD.json")
                {
                    NotifyFilter = NotifyFilters.LastWrite | NotifyFilters.FileName | NotifyFilters.Size
                };
                FileSystemEventHandler h = (s, e) => Ui.BeginInvoke(new Action(() => { recarga.Stop(); recarga.Start(); }));
                vigilante.Changed += h;
                vigilante.Created += h;
                vigilante.Renamed += (s, e) => h(s, e);
                vigilante.EnableRaisingEvents = true;
            }
            catch (System.Exception ex) { UltimoError = "No se pudo vigilar el archivo: " + ex.Message; }
        }

        // =====================================================================
        // Tecla
        // =====================================================================

        private static void AlMensaje(object sender, PreTranslateMessageEventArgs e)
        {
            try
            {
                var m = e.Message;
                int msg = m.message;
                if (Ventana != null && Ventana.Abierta)
                {
                    // con la rueda abierta, sus teclas van directo a ella (sin pasar por los aceleradores de AutoCAD)
                    if (msg == Native.WM_KEYDOWN || msg == Native.WM_SYSKEYDOWN || msg == Native.WM_KEYUP || msg == Native.WM_SYSKEYUP)
                    {
                        bool abajo = msg == Native.WM_KEYDOWN || msg == Native.WM_SYSKEYDOWN;
                        Ventana.ProcesarTecla((int)(long)m.wParam, abajo, abajo && (((long)m.lParam >> 30) & 1) != 0);
                        e.Handled = true;
                    }
                    else if (msg == Native.WM_CHAR || msg == Native.WM_SYSCHAR) e.Handled = true;
                    return;
                }

                if (msg == Native.WM_CHAR)
                {
                    int ch = (int)(long)m.wParam;
                    if (ch == 13 || ch == 27 || ch == 32) letrasEscritas = 0;
                    else if (ch == 8) letrasEscritas = Math.Max(0, letrasEscritas - 1);
                    else if (ch > 32 && !EsCuadroDeTexto(m.hwnd)) { letrasEscritas++; ultimaLetra = DateTime.Now; }
                    return;
                }

                bool tecla = msg == Native.WM_KEYDOWN || msg == Native.WM_SYSKEYDOWN;
                bool boton = msg == Native.WM_XBUTTONDOWN;
                if (!tecla && !boton) return;
                if (tecla && (((long)m.lParam >> 30) & 1) != 0) return;   // repetición automática

                int vk = (int)(long)m.wParam;
                int xb = boton ? (int)(((long)m.wParam >> 16) & 0xFFFF) : 0;
                if (tecla && vk == 0x1B) { letrasEscritas = 0; return; }

                Disparador d = Disparadores.FirstOrDefault(x =>
                    (tecla && x.Vk == vk && x.XBoton == 0 && x.ModsOk()) || (boton && x.XBoton == xb && x.Vk == 0));
                if (d == null) return;
                if (!PuedeAbrir(m.hwnd, out string motivo))
                {
                    UltimoRechazo = DateTime.Now.ToString("HH:mm:ss") + "  " + d.Texto + " no abrió la rueda: " + motivo +
                                    "  [control: " + Native.ClassOf(m.hwnd) + "]";
                    return;
                }

                e.Handled = true;
                Ui.BeginInvoke(DispatcherPriority.Send, new Action(() => Abrir(d.Rueda, d, true)));
            }
            catch (System.Exception ex) { UltimoError = ex.Message; }
        }

        private static readonly string[] ClasesTexto = { "Edit", "RichEdit", "ComboBox", "SysListView32", "SysTreeView32", "Scintilla" };

        private static bool EsCuadroDeTexto(IntPtr hwnd)
        {
            string cls = Native.ClassOf(hwnd);
            if (ClasesTexto.Any(c => cls.IndexOf(c, StringComparison.OrdinalIgnoreCase) >= 0)) return true;
            // paletas WPF (Propiedades, Herramientas...): elemento con foco de tipo texto
            var f = Keyboard.FocusedElement;
            return f is TextBoxBase || f is System.Windows.Controls.PasswordBox || f is System.Windows.Controls.ComboBox;
        }

        internal static bool PuedeAbrir(IntPtr hwnd, out string motivo)
        {
            motivo = null;
            if (!Cfg.Activa) { motivo = "la tecla está desactivada (WHEELKEY)"; return false; }
            var doc = AcCore.DocumentManager.MdiActiveDocument;
            if (doc == null) { motivo = "no hay dibujo activo"; return false; }
            int cmd = Convert.ToInt32(AcCore.GetSystemVariable("CMDACTIVE"));
            if (cmd != 0) { motivo = "hay un comando en curso (CMDACTIVE=" + cmd + ")"; return false; }
            try { if (!doc.Editor.IsQuiescent) { motivo = "AutoCAD está ocupado"; return false; } } catch { }
            if (hwnd != IntPtr.Zero && EsCuadroDeTexto(hwnd)) { motivo = "el foco está en un cuadro de texto"; return false; }
            if ((DateTime.Now - ultimaLetra).TotalSeconds > 30) letrasEscritas = 0;
            if (Cfg.NoAbrirConTextoEscrito && letrasEscritas > 0) { motivo = "hay letras escritas en la línea de comandos"; return false; }
            return true;
        }

        // =====================================================================
        // Abrir y ejecutar
        // =====================================================================

        internal static RuedaVentana ObtenerVentana()
        {
            if (Ventana == null)
            {
                Ventana = new RuedaVentana();
                Ventana.AlEjecutar = Ejecutar;
                Ventana.Precalentar(VentanaAutoCAD(), Cfg);
            }
            return Ventana;
        }

        private static IntPtr VentanaAutoCAD()
        {
            try { return AcApp.MainWindow.Handle; } catch { return IntPtr.Zero; }
        }

        /// <param name="nombre">Rueda concreta, o null para elegirla según el contexto.</param>
        internal static void Abrir(string nombre, Disparador d, bool teclaMantenida)
        {
            try
            {
                var doc = AcCore.DocumentManager.MdiActiveDocument;
                if (doc == null) return;
                string ctxTxt = "";
                Rueda r = nombre != null ? Cfg.Buscar(nombre) : ElegirPorContexto(doc, out ctxTxt);
                if (r == null)
                {
                    Decir("\nRuedaCAD: no existe la rueda \"" + nombre + "\".");
                    return;
                }
                var v = ObtenerVentana();
                v.Abrir(Cfg, r, d, teclaMantenida && d != null, ctxTxt, VentanaAutoCAD(), Centro());
            }
            catch (System.Exception ex)
            {
                UltimoError = ex.ToString();
                Decir("\nRuedaCAD: no se pudo abrir la rueda: " + ex.Message);
            }
        }

        private static Rueda ElegirPorContexto(Document doc, out string texto)
        {
            texto = "";
            ObjectId[] sel = new ObjectId[0];
            try
            {
                var psr = doc.Editor.SelectImplied();
                if (psr.Status == PromptStatus.OK && psr.Value != null) sel = psr.Value.GetObjectIds();
            }
            catch { }
            var tipos = sel.Select(id => { try { return id.ObjectClass.DxfName.ToUpperInvariant(); } catch { return ""; } }).ToList();

            int tile = 1, cvport = 2;
            try { tile = Convert.ToInt32(AcCore.GetSystemVariable("TILEMODE")); } catch { }
            try { cvport = Convert.ToInt32(AcCore.GetSystemVariable("CVPORT")); } catch { }

            texto = sel.Length > 0 ? (sel.Length == 1 ? "1 objeto: " + Bonito(tipos[0]) : sel.Length + " objetos") :
                    tile == 0 ? (cvport == 1 ? "espacio papel" : "dentro de ventana") : "";

            foreach (var cx in Cfg.Contextos)
            {
                bool ok = true;
                foreach (var cond in (cx.Si ?? "").Split('+').Select(x => x.Trim().ToLowerInvariant()).Where(x => x.Length > 0))
                {
                    switch (cond.Replace("ó", "o").Replace("í", "i"))
                    {
                        case "seleccion":
                            ok &= sel.Length > 0 && (cx.Tipos.Count == 0 || tipos.All(t => cx.Tipos.Any(p => Coincide(t, p))))
                                  && (cx.MinObjetos <= 0 || sel.Length >= cx.MinObjetos) && (cx.MaxObjetos <= 0 || sel.Length <= cx.MaxObjetos);
                            break;
                        case "sinseleccion": ok &= sel.Length == 0; break;
                        case "espaciopapel": ok &= tile == 0 && cvport == 1; break;
                        case "espaciomodelo": ok &= tile == 1; break;
                        case "ventanagrafica": ok &= tile == 0 && cvport != 1; break;
                        case "siempre": break;
                        default: ok = false; break;
                    }
                }
                if (!ok) continue;
                var r = Cfg.Buscar(cx.Rueda);
                if (r != null) return r;
            }
            return Cfg.Buscar(Cfg.RuedaPrincipal) ?? Cfg.Ruedas.FirstOrDefault();
        }

        private static string Bonito(string dxf)
        {
            switch (dxf)
            {
                case "LWPOLYLINE": case "POLYLINE": return "polilínea";
                case "LINE": return "línea";
                case "CIRCLE": return "círculo";
                case "ARC": return "arco";
                case "TEXT": return "texto";
                case "MTEXT": return "texto múltiple";
                case "INSERT": return "bloque";
                case "HATCH": return "sombreado";
                case "DIMENSION": return "cota";
                case "VIEWPORT": return "ventana";
                default: return dxf.ToLowerInvariant();
            }
        }

        private static bool Coincide(string texto, string patron)
        {
            if (string.IsNullOrEmpty(patron)) return false;
            if (!patron.Contains("*")) return texto == patron;
            var partes = patron.Split('*');
            int pos = 0;
            for (int i = 0; i < partes.Length; i++)
            {
                var p = partes[i];
                if (p.Length == 0) continue;
                int k = texto.IndexOf(p, pos, StringComparison.Ordinal);
                if (k < 0 || (i == 0 && k != 0)) return false;
                pos = k + p.Length;
            }
            return patron.EndsWith("*") || pos == texto.Length;
        }

        /// <summary>Centro de la rueda en píxeles de pantalla.</summary>
        private static Native.POINT Centro(Config cfgUsada = null)
        {
            var Cfg = cfgUsada ?? Plugin.Cfg;
            var cur = Native.Cursor();
            string pos = (Cfg.Posicion ?? "").Trim().ToLowerInvariant();
            Native.POINT c = cur;
            if (pos == "ventana")
            {
                IntPtr h = IntPtr.Zero;
                try { h = AcCore.DocumentManager.MdiActiveDocument.Window.Handle; } catch { }
                if (h == IntPtr.Zero) h = VentanaAutoCAD();
                if (h != IntPtr.Zero && Native.GetWindowRect(h, out Native.RECT r) && r.Right > r.Left)
                    c = new Native.POINT { X = (r.Left + r.Right) / 2, Y = (r.Top + r.Bottom) / 2 };
            }
            var mi = new Native.MONITORINFO { cbSize = System.Runtime.InteropServices.Marshal.SizeOf(typeof(Native.MONITORINFO)) };
            IntPtr mon = Native.MonitorFromPoint(pos == "ventana" ? c : cur, 2);
            if (mon != IntPtr.Zero && Native.GetMonitorInfo(mon, ref mi))
            {
                var w = mi.rcWork;
                if (pos == "monitor") c = new Native.POINT { X = (w.Left + w.Right) / 2, Y = (w.Top + w.Bottom) / 2 };
                // que la rueda quepa entera en el monitor
                int margen = (int)((Cfg.RadioExterior + Cfg.AnchoAnillo2 + 30) * Cfg.Escala * Native.DpiScale(VentanaAutoCAD()));
                if (w.Right - w.Left > 2 * margen) c.X = Math.Max(w.Left + margen, Math.Min(w.Right - margen, c.X));
                if (w.Bottom - w.Top > 2 * margen) c.Y = Math.Max(w.Top + margen, Math.Min(w.Bottom - margen, c.Y));
            }
            return c;
        }

        /// <summary>¿El comando ya existe (nativo, .NET, ARX o LISP cargado)? Si la API no está disponible, se supone que sí.</summary>
        internal static bool Definido(string nombre)
        {
            try { return DefinidoApi(nombre); } catch { return true; }
        }

        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        private static bool DefinidoApi(string nombre) =>
            Autodesk.AutoCAD.Internal.Utils.IsCommandDefined(nombre) || Autodesk.AutoCAD.Internal.Utils.IsLispCommandDefined(nombre);

        /// <summary>Carpetas donde buscar rutinas: las de la configuración, las del Conjunto de inicio, la ruta de soporte y las de confianza.</summary>
        internal static List<string> CarpetasBusqueda()
        {
            var extra = new List<string>();
            try
            {
                string raizReg = Autodesk.AutoCAD.DatabaseServices.HostApplicationServices.Current.UserRegistryProductRootKey;
                string perfil = Convert.ToString(AcCore.GetSystemVariable("CPROFILE"));
                using (var k = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(raizReg + "\\Profiles\\" + perfil + "\\Dialogs\\Appload\\Startup"))
                {
                    if (k != null)
                        foreach (var n in k.GetValueNames())
                            if (n.EndsWith("Startup", StringComparison.OrdinalIgnoreCase) && k.GetValue(n) is string f && f.Length > 0)
                                try { extra.Add(Path.GetDirectoryName(f)); } catch { }
                }
                using (var k = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(raizReg + "\\Profiles\\" + perfil + "\\General"))
                {
                    if (k?.GetValue("ACAD") is string acad) extra.AddRange(acad.Split(';'));
                }
            }
            catch { }
            try { extra.AddRange(Convert.ToString(AcCore.GetSystemVariable("TRUSTEDPATHS")).Split(';')); } catch { }
            return Rutinas.Carpetas(Cfg.CarpetasRutinas, extra);
        }

        private static string ResolverLisp(Sector s, string nombre)
        {
            var carpetas = CarpetasBusqueda();
            string lisp = Environment.ExpandEnvironmentVariables((s.Lisp ?? "").Trim().Trim('"'));
            if (lisp.Length > 0)
            {
                if (Path.IsPathRooted(lisp)) { if (File.Exists(lisp)) return lisp; }
                else
                    foreach (var k in carpetas)
                    {
                        string d = k.TrimStart('+');
                        try { string f = Path.Combine(d, lisp); if (File.Exists(f)) return f; } catch { }
                    }
            }
            return Rutinas.Buscar(nombre, carpetas);
        }

        /// <summary>Lanza el comando del sector. Se llama después de cerrar la rueda.</summary>
        internal static void Ejecutar(Sector s)
        {
            if (Prueba)
            {
                Prueba = false;
                Decir(s == null ? "\nRuedaCAD (prueba): cancelado." :
                      "\nRuedaCAD (prueba): se ejecutaría \"" + s.Etiqueta + "\" -> " + (s.EsSubrueda ? "rueda " + s.Rueda : s.Comando));
                return;
            }
            if (s == null || s.EsVacio)
            {
                Ui.BeginInvoke(DispatcherPriority.Input, new Action(() =>
                {
                    try { Autodesk.AutoCAD.Internal.Utils.SetFocusToDwgView(); } catch { }
                }));
                return;
            }
            string texto = Geometria.Macro(s.Comando);
            // rutina LISP aún no cargada: buscar su .lsp y cargarlo antes
            string nombre = Rutinas.NombreComando(s.Comando);
            if (nombre != null && !Definido(nombre))
            {
                string ruta = ResolverLisp(s, nombre);
                if (ruta == null)
                {
                    Decir("\nRuedaCAD: el comando " + nombre + " no está cargado y no encontré ningún .lsp con (defun c:" + nombre +
                          ").\n  Indique la carpeta de sus rutinas en WHEELCFG > Rutinas LISP, o el archivo en el campo Lisp del sector.");
                    Ui.BeginInvoke(DispatcherPriority.Input, new Action(() => { try { Autodesk.AutoCAD.Internal.Utils.SetFocusToDwgView(); } catch { } }));
                    return;
                }
                texto = Rutinas.ExprCargar(ruta) + "\n" + texto;
            }
            Ui.BeginInvoke(DispatcherPriority.Input, new Action(() =>
            {
                try
                {
                    var doc = AcCore.DocumentManager.MdiActiveDocument;
                    if (doc == null) return;
                    try { Autodesk.AutoCAD.Internal.Utils.SetFocusToDwgView(); } catch { }
                    doc.SendStringToExecute(texto, true, false, Cfg.EcoComando);
                }
                catch (System.Exception ex) { Decir("\nRuedaCAD: no se pudo ejecutar \"" + s.Comando + "\": " + ex.Message); }
            }));
        }
    }
}
