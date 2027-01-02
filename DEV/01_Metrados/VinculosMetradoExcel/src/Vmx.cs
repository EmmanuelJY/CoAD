// Estado global del complemento: Excel, libros con VMT, paneles por ventana, preferencias y ayudas para correr código en el hilo de Excel.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows;
using ExcelDna.Integration;
using ExcelDna.Integration.CustomUI;
using VinculosMetrado;
using Excel = Microsoft.Office.Interop.Excel;

namespace VinculosMetradoExcel
{
    public sealed class PreferenciasVmx
    {
        public string Tema { get; set; } = "Sistema";
        public bool ResaltarEnCad { get; set; } = true;
        public bool IrAlSeleccionar { get; set; } = false;
        public bool SeleccionarAlIr { get; set; } = true;     // al ir, dejar los objetos seleccionados en AutoCAD
        public bool PintarAzul { get; set; } = true;
        public bool MedirAlSeleccionar { get; set; } = true;
        public int Puerto { get; set; } = Escucha.PuertoPorDefecto;
        /// <summary>Analiza al abrir los libros que ya tienen datos de VMT, y otra vez cuando cambia la estructura de la hoja.</summary>
        public bool AnalizarAlAbrir { get; set; } = true;
        /// <summary>Al guardar el libro, escribe también &lt;libro&gt;.vmx.json con reglas, avance y notas.</summary>
        public bool EspejoJson { get; set; } = true;
        /// <summary>Al ir a los objetos, AutoCAD pasa a ser la ventana activa.</summary>
        public bool ActivarCadAlIr { get; set; } = true;
        /// <summary>Al pasar a AutoCAD, el cursor va al centro de su ventana.</summary>
        public bool CursorACad { get; set; } = true;
        /// <summary>Con un pedido desde AutoCAD (VMTCELDAS, VMTAGREGAR), Excel pasa a ser la ventana activa.</summary>
        public bool ActivarExcelDesdeCad { get; set; } = true;
        /// <summary>Al pasar a Excel, el cursor va al centro de su ventana.</summary>
        public bool CursorAExcel { get; set; } = true;
        /// <summary>Si AutoCAD está bloqueado (cuadro de diálogo o comando), no preguntar: repetir el último pedido cuando quede libre.</summary>
        public bool ReintentarAlLiberar { get; set; } = false;
        /// <summary>Mostrar un aviso discreto en el panel cuando se copia y pega una celda que tenía notas o vínculos (MLINK 0.7.0).</summary>
        public bool AvisarCopiaMetadatos { get; set; } = true;
        /// <summary>Guía visual en cruz (fila, columna y encabezados) para la celda activa de Excel, sin alterar el archivo.</summary>
        public bool GuiaVisualCelda { get; set; } = false;
        /// <summary>Paleta de color de la guía visual de celda activa: violeta | cian | magenta | esmeralda.</summary>
        public string ColorGuiaVisual { get; set; } = "violeta";
        /// <summary>Revisión celdas: al poner un estado, elegir la celda siguiente de la lista.</summary>
        public bool AvanzarAlMarcar { get; set; } = true;
        /// <summary>Ventana Revisión en vista compacta (una celda a la vez).</summary>
        public bool RevisionCompacta { get; set; }
        /// <summary>Revisión celdas: rótulos pequeños (CELDA · ESTADO · VALOR · ELEMENTO) encima de la fila de la celda.</summary>
        public bool RevisionRotulos { get; set; } = true;
        /// <summary>Revisión celdas: al dejar una celda Aprobada o No aplica, dar por resueltas también sus notas.</summary>
        public bool ResolverNotasAlAprobar { get; set; } = true;
        /// <summary>Revisión celdas: orden de la lista (MotorRevision.Ordenes) y si va al revés.</summary>
        public string OrdenRevision { get; set; } = MotorRevision.OrdenGrupo;
        public bool OrdenRevisionAlReves { get; set; } = false;
        /// <summary>Revisión celdas: pintar la celda en Excel con el color de su estado.</summary>
        public bool PintarRevision { get; set; } = true;
        /// <summary>Revisión celdas: filtro de la lista (RevisionCeldas.Vistas).</summary>
        public string VistaRevision { get; set; } = RevisionCeldas.VistaPorRevisar;
        /// <summary>Sección «Criterio de la regla» y propuestas por criterio (capas, bloques, texto cercano). Desactivada desde la 0.8.0
        /// mientras se rehace: con false el motor solo usa los objetos elegidos a mano y no se ofrece «Proponer».</summary>
        /// <summary>Sistema de reglas por criterio: retirado en 0.8.1 (la variabilidad de los planos no da propiedades repetibles). Se lee y se ignora.</summary>
        public bool CriteriosRegla { get => false; set { } }

        /// <summary>Lleva al cliente de AutoCAD las opciones que usa al ir y al traer su ventana.</summary>
        public void AplicarACad()
        {
            LibroVmt.Cad.SeleccionarAlIr = SeleccionarAlIr;
            LibroVmt.Cad.ActivarAlIr = ActivarCadAlIr;
            LibroVmt.Cad.CentrarCursor = CursorACad;
        }

        public PreferenciasVmx Copia() => (PreferenciasVmx)MemberwiseClone();

        /// <summary>%APPDATA%\VinculosMetrado\excel.json, salvo que haya un excel.json junto al .xll (uso portátil o pruebas aisladas).</summary>
        public static string Ruta
        {
            get
            {
                try
                {
                    var xll = ExcelDnaUtil.XllPath;
                    var local = string.IsNullOrEmpty(xll) ? null : Path.Combine(Path.GetDirectoryName(xll), "excel.json");
                    if (local != null && File.Exists(local)) return local;
                }
                catch { }
                return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "VinculosMetrado", "excel.json");
            }
        }

        public static PreferenciasVmx Cargar()
        {
            PreferenciasVmx p = null;
            try { if (File.Exists(Ruta)) p = JsonSerializer.Deserialize<PreferenciasVmx>(File.ReadAllText(Ruta)); } catch { }
            p ??= new PreferenciasVmx();
            Motor.CriteriosActivos = p.CriteriosRegla;
            return p;
        }

        public void Guardar()
        {
            try { Directory.CreateDirectory(Path.GetDirectoryName(Ruta)); File.WriteAllText(Ruta, JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true })); } catch { }
        }
    }

    public static class Vmx
    {
        public const string Version = "0.9.4";
        public static Excel.Application App => (Excel.Application)ExcelDnaUtil.Application;
        public static PreferenciasVmx Pref = PreferenciasVmx.Cargar();
        public static readonly ResourceDictionary Recursos = new ResourceDictionary();
        static readonly Dictionary<string, LibroVmt> libros = new Dictionary<string, LibroVmt>(StringComparer.OrdinalIgnoreCase);
        static readonly Dictionary<int, (CustomTaskPane ctp, PanelVmt panel)> paneles = new Dictionary<int, (CustomTaskPane, PanelVmt)>();
        public static Cinta Cinta;

        public static System.Windows.Threading.Dispatcher Ui;

        /// <summary>Corre una tarea en el hilo de Excel con el contexto de WPF, para que cada await vuelva a ese hilo.</summary>
        public static void EnUi(Func<Task> f)
        {
            (Ui ?? System.Windows.Threading.Dispatcher.CurrentDispatcher).InvokeAsync(async () =>
            {
                try { await f(); } catch (Exception ex) { Registro.Log(ex.ToString()); }
            });
        }

        public static void IniciarTema()
        {
            Ui = System.Windows.Threading.Dispatcher.CurrentDispatcher;
            Tema.Destino = Recursos;
            Tema.Aplicar(Pref.Tema);
        }

        // ------------------------------------------------------------ libros

        public static string Clave(Excel.Workbook wb) { try { return wb.FullName; } catch { return wb.Name; } }

        public static LibroVmt Libro(Excel.Workbook wb)
        {
            if (wb == null) return null;
            var lv = Existente(wb);
            if (lv == null) { lv = new LibroVmt(wb); libros[Clave(wb)] = lv; }
            return lv;
        }

        /// <summary>El estado del libro si ya se creó (no lo crea).</summary>
        public static LibroVmt Existente(Excel.Workbook wb)
        {
            if (wb == null) return null;
            var k = Clave(wb);
            if (libros.TryGetValue(k, out var lv) && EsMismo(lv.Wb, wb)) return lv;
            // «Guardar como» cambia el nombre: sigue siendo el mismo estado. Con dos, el más viejo pisaría al otro al guardar.
            foreach (var kv in libros.ToList())
                if (EsMismo(kv.Value.Wb, wb)) { libros.Remove(kv.Key); libros[k] = kv.Value; return kv.Value; }
            return null;
        }

        /// <summary>Corre una función en el hilo de Excel (contexto WPF) y devuelve su resultado.</summary>
        public static Task<T> EnUiResultado<T>(Func<Task<T>> f) =>
            (Ui ?? System.Windows.Threading.Dispatcher.CurrentDispatcher).InvokeAsync(f).Task.Unwrap();

        static bool EsMismo(Excel.Workbook a, Excel.Workbook b) { try { return a.FullName == b.FullName; } catch { return false; } }

        public static LibroVmt LibroPorNombre(string nombre) =>
            libros.Values.FirstOrDefault(l => { try { return string.Equals(l.Wb.Name, nombre, StringComparison.OrdinalIgnoreCase); } catch { return false; } });

        public static LibroVmt Actual { get { try { return Libro(App.ActiveWorkbook); } catch { return null; } } }

        /// <summary>Suelta los libros que ya se cerraron. No al empezar a cerrar: Excel todavía puede preguntar si guarda, o el usuario cancelar.</summary>
        public static void OlvidarCerrados()
        {
            foreach (var kv in libros.ToList())
                try { _ = kv.Value.Wb.FullName; }
                catch (COMException ex) when (Ocupado(ex)) { }
                catch { libros.Remove(kv.Key); }
        }

        /// <summary>Excel no atendió la llamada por estar ocupado (editando una celda, con un cuadro abierto): el objeto sí existe.</summary>
        public static bool Ocupado(COMException ex) =>
            ex.HResult == unchecked((int)0x80010001) || ex.HResult == unchecked((int)0x8001010A) || ex.HResult == unchecked((int)0x800AC472);

        // ------------------------------------------------------------ paneles (uno por ventana de Excel)

        static int Ventana() { try { return App.ActiveWindow?.Hwnd ?? 0; } catch { return 0; } }

        public static PanelVmt Panel => paneles.TryGetValue(Ventana(), out var p) && p.ctp.Visible ? p.panel : null;

        public static bool PanelVisible => paneles.TryGetValue(Ventana(), out var p) && p.ctp.Visible;

        public static void MostrarPanel(bool ver)
        {
            int h = Ventana();
            if (!paneles.TryGetValue(h, out var p))
            {
                if (!ver) return;
                var ctp = CustomTaskPaneFactory.CreateCustomTaskPane(new PanelHost(), "MLINK");
                ctp.DockPosition = MsoCTPDockPosition.msoCTPDockPositionRight;
                ctp.Width = 430;
                var host = (PanelHost)ctp.ContentControl;
                p = (ctp, host.Panel);
                paneles[h] = p;
                ctp.VisibleStateChange += _ => Cinta?.Invalidar();
            }
            p.ctp.Visible = ver;
            if (ver) p.panel.AlActivar();
            Cinta?.Invalidar();
        }

        // ------------------------------------------------------------ hilo de Excel

        /// <summary>Corre en el hilo de Excel cuando Excel esté listo (fuera del modo edición de celda).</summary>
        public static Task EnMacro(Action a)
        {
            var tcs = new TaskCompletionSource<bool>();
            ExcelAsyncUtil.QueueAsMacro(() =>
            {
                try { a(); tcs.SetResult(true); }
                catch (Exception ex) { tcs.SetException(ex); }
            });
            return tcs.Task;
        }

        /// <summary>Ventana de Excel del libro activo. Se guarda en el hilo de Excel para poder responderla desde el servidor MCP
        /// (AutoCAD la usa para traer Excel al frente: Windows solo deja cambiar de ventana al proceso que está en primer plano).</summary>
        public static long HwndExcel;

        public static void RecordarVentana()
        {
            try { HwndExcel = App.ActiveWindow?.Hwnd ?? App.Hwnd; } catch { try { HwndExcel = App.Hwnd; } catch { } }
        }

        /// <summary>Trae Excel al frente y lleva el cursor al centro de su ventana (según las opciones de Configuración).</summary>
        public static void TraerExcel()
        {
            try
            {
                RecordarVentana();
                if (!Pref.ActivarExcelDesdeCad) return;
                if (App.WindowState == Excel.XlWindowState.xlMinimized) App.WindowState = Excel.XlWindowState.xlNormal;
                Foco.Traer(new IntPtr(HwndExcel), Pref.CursorAExcel);
            }
            catch { }
        }

        /// <summary>Selecciona una celda de un libro, cambia de hoja si hace falta y la desplaza para que quede claramente visible.</summary>
        public static void IrACelda(LibroVmt lv, int fila, int col, string hoja = null)
        {
            var ws = (Excel.Worksheet)lv.Wb.Worksheets[hoja ?? lv.Hoja];
            ((Excel._Workbook)lv.Wb).Activate();
            ((Excel._Worksheet)ws).Activate();
            var rng = (Excel.Range)ws.Cells[fila, col];
            try { App.Goto(rng, false); } catch { }
            try { rng.Select(); } catch { }
            // Desplazar la ventana para que la celda quede visible arriba-izquierda (no oculta a la izquierda ni tapada por ventanas flotantes)
            try
            {
                var win = App.ActiveWindow;
                if (win != null)
                {
                    win.ScrollRow = Math.Max(1, fila - 6);
                    // Para columnas A..I mantener visible desde col A (descripción/elemento); más a la derecha desplazar suavemente
                    win.ScrollColumn = col <= 9 ? 1 : Math.Max(1, col - 3);
                }
            }
            catch { }
        }
    }
}
