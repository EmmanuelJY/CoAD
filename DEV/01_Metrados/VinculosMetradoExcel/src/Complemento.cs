// Entrada del complemento de Excel: eventos de Excel, acciones de la cinta y pedidos que llegan desde AutoCAD.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using ExcelDna.Integration;
using VinculosMetrado;
using Excel = Microsoft.Office.Interop.Excel;

namespace VinculosMetradoExcel
{
    public sealed class Complemento : IExcelAddIn
    {
        static Escucha escucha;
        static Excel.Application app;

        public void AutoOpen()
        {
            try
            {
                Vmx.IniciarTema();
                app = Vmx.App;
                app.SheetSelectionChange += AlCambiarSeleccion;
                app.WorkbookActivate += wb => { Vmx.Panel?.AlActivar(); Vmx.Cinta?.Invalidar(); };
                app.WindowActivate += (wb, w) => Vmx.Cinta?.Invalidar();
                app.WorkbookBeforeClose += (Excel.Workbook wb, ref bool cancelar) => Vmx.Olvidar(wb);
                try { escucha = new Escucha(); escucha.Iniciar(Vmx.Pref.Puerto); }
                catch (Exception ex) { Registro.Log("no se pudo abrir el puerto " + Vmx.Pref.Puerto + ": " + ex.Message); escucha = null; }
                _ = LibroVmt.Cad.Buscar_YConectar();
            }
            catch (Exception ex) { Registro.Log("AutoOpen: " + ex); }
        }

        public void AutoClose() { escucha?.Detener(); }

        static void AlCambiarSeleccion(object hoja, Excel.Range rango) => Vmx.Panel?.AlSeleccionar();

        // ============================================================ cinta

        public static void Accion(string id) => Vmx.EnUi(() => Ejecutar(id));

        static async Task Ejecutar(string id)
        {
            try
            {
                switch (id)
                {
                    case "analizar": Analizar(); break;
                    case "conectar":
                        if (!Vmx.PanelVisible) Vmx.MostrarPanel(true);
                        await Vmx.Panel.BuscarCad();
                        break;
                    case "proponer": await Proponer(); break;
                    case "medir": await MedirPartida(); break;
                    case "medirTodo": await MedirHoja(); break;
                    case "escribir": await EscribirPartida(); break;
                    case "informe": Informe(); break;
                    case "ir":
                        if (!Vmx.PanelVisible) Vmx.MostrarPanel(true);
                        await IrAObjetosDeCelda();
                        break;
                    case "celdasCad": await CeldasDeSeleccionCad(); break;
                    case "ayuda": Ayuda(); break;
                }
            }
            catch (Exception ex)
            {
                Registro.Log(id + ": " + ex);
                Mensaje(ex.Message, MessageBoxImage.Warning);
            }
        }

        static LibroVmt Requerir(bool analizado = true)
        {
            var lv = Vmx.Actual ?? throw new InvalidOperationException("Abre el libro del metrado.");
            if (analizado && !lv.Analizado) Analizar();
            return lv;
        }

        static void Analizar()
        {
            var lv = Vmx.Actual ?? throw new InvalidOperationException("Abre el libro del metrado.");
            app.StatusBar = "VMT: analizando partidas…";
            try { lv.Analizar(null); }   // la hoja activa si tiene partidas; si no, la última analizada o la primera "M. …"
            finally { app.StatusBar = false; }
            if (!Vmx.PanelVisible) Vmx.MostrarPanel(true);
            Vmx.Panel?.Mostrar();
            var msg = "Hoja \"" + lv.Hoja + "\": " + lv.Partidas.Count + " partidas, " + lv.Datos.Count + " datos, " + lv.Proyecto.Celdas.Count + " reglas" +
                      (lv.Origen != null && lv.Origen != "libro" ? " (importadas de " + lv.Origen + ")" : "") + ".";
            if (lv.Avisos.Count > 0) msg += "\n\n" + string.Join("\n", lv.Avisos.Take(10));
            app.StatusBar = "VMT: " + msg.Split('\n')[0];
            _ = Task.Delay(6000).ContinueWith(_ => Vmx.EnMacro(() => app.StatusBar = false));
            if (lv.Avisos.Count > 0) Mensaje(msg, MessageBoxImage.Information);
        }

        static PartidaXl PartidaActual(LibroVmt lv)
        {
            var c = app.ActiveCell;
            if (c == null || !string.Equals(((Excel.Worksheet)c.Worksheet).Name, lv.Hoja, StringComparison.OrdinalIgnoreCase)) return null;
            return lv.PartidaDe(c.Row);
        }

        public static async Task Proponer()
        {
            var lv = Requerir();
            var p = PartidaActual(lv) ?? throw new InvalidOperationException("Coloca el cursor dentro de una partida.");
            await AsegurarCad();
            int n = await lv.Proponer(lv.DatosDe(p));
            await lv.Evaluar(lv.DatosDe(p), false);
            Vmx.Panel?.Mostrar();
            Estado(n + " regla(s) propuestas en " + p.Codigo + ". Revísalas y confirma las correctas.");
        }

        public static async Task MedirPartida()
        {
            var lv = Requerir();
            var p = PartidaActual(lv) ?? throw new InvalidOperationException("Coloca el cursor dentro de una partida.");
            await AsegurarCad();
            lv.RefrescarValores(lv.DatosDe(p));
            int n = await lv.Evaluar(lv.DatosDe(p), false);
            Vmx.Panel?.Mostrar();
            Estado(n + " celda(s) medidas en " + p.Codigo + ".");
            app.Calculate();
        }

        static async Task MedirHoja()
        {
            var lv = Requerir();
            await AsegurarCad();
            var ds = lv.Partidas.SelectMany(lv.DatosDe).ToList();
            lv.RefrescarValores(ds);
            int n = await lv.Evaluar(ds, false);
            Vmx.Panel?.Mostrar();
            int dif = ds.Count(d => lv.Estado(d) == EstadoDato.Difiere);
            Estado(n + " celda(s) medidas en la hoja · " + dif + " difieren del dibujo.");
            app.Calculate();
        }

        static async Task EscribirPartida()
        {
            var lv = Requerir();
            var p = PartidaActual(lv) ?? throw new InvalidOperationException("Coloca el cursor dentro de una partida.");
            await AsegurarCad();
            var ds = lv.DatosDe(p).Where(d => lv.Celda(d)?.Regla.Estado == EstadoRegla.Confirmada).ToList();
            await lv.Evaluar(ds, false);
            var cambian = ds.Where(d => lv.Resultados.TryGetValue(d.Clave, out var r) && r.Valor != null && Math.Abs(r.Valor.Value - d.Valor) > 1e-9).ToList();
            if (cambian.Count == 0) { Estado("Nada que escribir en " + p.Codigo + ": las confirmadas ya coinciden con el dibujo."); return; }
            var sb = new StringBuilder("Se escribirán " + cambian.Count + " celda(s) confirmadas de " + p.Codigo + ":\n\n");
            foreach (var d in cambian.Take(15)) sb.AppendLine(d.Etiqueta + ":  " + d.Valor.ToString("0.###") + "  →  " + lv.Resultados[d.Clave].Valor.Value.ToString("0.###"));
            if (cambian.Count > 15) sb.AppendLine("…");
            sb.AppendLine("\nAntes de la primera escritura se guarda un respaldo idéntico del archivo.");
            if (MessageBox.Show(sb.ToString(), "Vínculos de metrado", MessageBoxButton.OKCancel, MessageBoxImage.Question) != MessageBoxResult.OK) return;
            int n = lv.EscribirMedidos(cambian, true, Vmx.Pref.PintarAzul);
            Vmx.Panel?.Mostrar();
            Estado(n + " celda(s) escritas" + (lv.Respaldo != null ? " · respaldo en " + Path.GetFileName(Path.GetDirectoryName(lv.Respaldo)) : "") + ". Guarda el libro cuando lo revises.");
        }

        static void Informe()
        {
            var lv = Requerir();
            var dir = Path.GetDirectoryName(lv.Ruta);
            if (string.IsNullOrEmpty(dir)) dir = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
            var ruta = Path.Combine(dir, Path.GetFileNameWithoutExtension(lv.Wb.Name) + "_vinculos_" + DateTime.Now.ToString("yyyyMMdd_HHmm") + ".csv");
            File.WriteAllText(ruta, lv.InformeCsv(), new UTF8Encoding(true));
            Estado("Informe guardado: " + ruta);
        }

        static async Task IrAObjetosDeCelda()
        {
            await AsegurarCad();
            Vmx.Panel?.Mostrar();
            await Task.Delay(50);
            var lv = Requerir();
            var c = app.ActiveCell;
            var d = lv.DatosEn(c.Row, c.Column).FirstOrDefault();
            if (d == null || lv.Celda(d) == null) { Estado("La celda activa no tiene vínculos."); return; }
            if (!lv.Resultados.TryGetValue(d.Clave, out var r)) { await lv.Evaluar(new[] { d }, true); lv.Resultados.TryGetValue(d.Clave, out r); }
            var hs = (r?.Handles ?? new List<string>()).Union(lv.Celda(d).Regla.Handles ?? new List<string>()).Distinct().ToList();
            if (hs.Count == 0) { Estado("La celda no tiene objetos en el dibujo."); return; }
            await LibroVmt.Cad.Ir(hs);
            Estado(hs.Count + " objeto(s) seleccionados en AutoCAD.");
        }

        static async Task CeldasDeSeleccionCad()
        {
            await AsegurarCad();
            var hs = await LibroVmt.Cad.Seleccion();
            if (hs.Count == 0) { Estado("No hay nada seleccionado en AutoCAD."); return; }
            DesdeCad("celdas", hs);
        }

        static async Task AsegurarCad()
        {
            if (LibroVmt.Cad.Conectado) return;
            await LibroVmt.Cad.Buscar_YConectar();
            if (!LibroVmt.Cad.Conectado) throw new InvalidOperationException("No hay AutoCAD / Civil 3D con el conector de VinculosMetrado abierto.");
        }

        // ============================================================ pedidos desde AutoCAD (cinta de AutoCAD: VMTCELDAS, VMTAGREGAR)

        /// <summary>Corre en el hilo de Excel.</summary>
        public static void DesdeCad(string accion, List<string> hs)
        {
            Vmx.TraerExcel();
            if (accion == "agregar")
            {
                if (!Vmx.PanelVisible) Vmx.MostrarPanel(true);
                Vmx.Panel?.AgregarHandles(hs);
                return;
            }
            Vmx.EnUi(() => CeldasDe(hs));
        }

        static async Task CeldasDe(List<string> hs)
        {
            try
            {
                var lv = Requerir();
                await AsegurarCad();
                // reglas que todavía no se midieron: medirlas para saber qué celdas usan los objetos
                var faltan = lv.Proyecto.Celdas.Where(c => !lv.Resultados.ContainsKey(c.Clave)).Select(c => lv.DatoPorClave(c.Clave, false)).Where(d => d != null).ToList();
                if (faltan.Count > 0) await lv.Evaluar(faltan, false);
                var hsN = new HashSet<string>(hs, StringComparer.OrdinalIgnoreCase);
                var ds = lv.Resultados.Values.Where(r => r.Handles.Any(hsN.Contains)).Select(r => lv.DatoPorClave(r.Clave, false))
                           .Concat(lv.Proyecto.Celdas.Where(c => c.Regla.Handles?.Any(hsN.Contains) == true).Select(c => lv.DatoPorClave(c.Clave, false)))
                           .Where(d => d != null).Distinct().OrderBy(d => d.Fila).ThenBy(d => d.Col).ToList();
                if (!Vmx.PanelVisible) Vmx.MostrarPanel(true);
                if (ds.Count > 0) await Vmx.EnMacro(() => Vmx.IrACelda(lv, ds[0].Fila, ds[0].Col));
                Vmx.Panel?.MostrarCeldasDeObjetos(ds, hs.Count);
                Estado(hs.Count + " objeto(s) de AutoCAD → " + (ds.Count == 0 ? "ninguna celda los usa." : ds.Count + " celda(s): " + string.Join(", ", ds.Take(8).Select(d => d.Etiqueta))));
            }
            catch (Exception ex) { Mensaje(ex.Message, MessageBoxImage.Warning); }
        }

        // ============================================================ ayudas

        static void Estado(string s)
        {
            _ = Vmx.EnMacro(() => app.StatusBar = "VMT: " + s);
            _ = Task.Delay(8000).ContinueWith(_ => Vmx.EnMacro(() => app.StatusBar = false));
        }

        static void Mensaje(string s, MessageBoxImage icono) => MessageBox.Show(s, "Vínculos de metrado", MessageBoxButton.OK, icono);

        static void Ayuda()
        {
            Mensaje("Vínculos de metrado para Excel " + Vmx.Version + "\n\n" +
                "1. Abre el metrado y pulsa Analizar hoja.\n" +
                "2. Abre AutoCAD o Civil 3D con el conector de VinculosMetrado (comando VMTCONECTOR) y pulsa Conectar.\n" +
                "3. Elige una celda: el panel muestra la partida, el avance, los objetos vinculados, la regla, la fórmula y la nota.\n" +
                "   Doble clic en un objeto lo selecciona en AutoCAD. Designar en AutoCAD guarda sus marcas en la celda.\n" +
                "4. Proponer y Medir trabajan con la partida donde está el cursor. Escribir confirmadas cambia el Excel con respaldo.\n\n" +
                "Desde AutoCAD: VMTCELDAS salta a la celda que usa lo seleccionado; VMTAGREGAR lo agrega a la celda activa.\n\n" +
                "Funciones de hoja: =VMT.MEDIDO(celda), =VMT.ESTADO(celda), =VMT.NOTA(celda), =VMT.AVANCE(celda).\n" +
                "Las reglas, el avance y las notas se guardan dentro del libro." +
                (escucha == null ? "\n\nAviso: el puerto " + Vmx.Pref.Puerto + " está ocupado; los pedidos desde AutoCAD no llegarán." : ""),
                MessageBoxImage.Information);
        }
    }

    static class ExtCad
    {
        /// <summary>Busca AutoCAD con el conector y se conecta al primero (si no estaba conectado).</summary>
        public static async Task Buscar_YConectar(this ClienteCad cad)
        {
            try
            {
                if (cad.Conectado) return;
                var l = await ClienteCad.Buscar();
                if (l.Count > 0) await cad.Conectar(l[0].puerto);
            }
            catch { }
        }
    }
}
