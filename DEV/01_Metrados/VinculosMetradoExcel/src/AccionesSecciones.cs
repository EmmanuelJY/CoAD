// Acciones de la hoja de secciones: de la fila a AutoCAD, de AutoCAD a la fila, siguiente por revisar y encuadre al elegir.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Threading;
using VinculosMetrado;
using Excel = Microsoft.Office.Interop.Excel;

namespace VinculosMetradoExcel
{
    public static class AccionesSecciones
    {
        /// <summary>Encuadra en AutoCAD la sección de la fila activa. Si su dibujo no está abierto, ofrece abrirlo.</summary>
        public static async Task Ver(Action<string> estado)
        {
            var h = HojaSecciones.Requerir();
            var f = h.FilaActiva() ?? throw new InvalidOperationException("Coloca el cursor en una fila de la hoja " + h.Ws.Name + ".");
            await Bloqueado.Pedir(async () => { var s = await h.Ver(f, p => Preguntar(f.Corredor, p)); if (s.Length > 0) estado(s); }, estado);
        }

        /// <summary>Pasa a la siguiente fila visible en REVISAR o ERROR que el usuario no ha decidido, y la muestra en AutoCAD.</summary>
        public static async Task Siguiente(Action<string> estado)
        {
            var h = HojaSecciones.Requerir();
            int desde = h.FilaActiva()?.Fila ?? h.Col.Titulos;
            var f = h.Filas.Where(x => x.Fila > desde && (x.Estado == EstadoSeccion.Revisar || x.Estado == EstadoSeccion.Error) && (!x.Marcada || x.PorAtender))
                           .FirstOrDefault(x => !(bool)((Excel.Range)h.Ws.Cells[x.Fila, 1]).EntireRow.Hidden);
            if (f == null) { estado("No quedan secciones por revisar más abajo."); return; }
            saltar = DateTime.Now.AddSeconds(1);
            await Vmx.EnMacro(() => h.IrA(f));
            // sin preguntar ni quitar el foco a Excel: se recorre la lista mirando el dibujo al lado
            await Bloqueado.Pedir(async () => estado(await h.Ver(f, null, false)), estado);
        }

        /// <summary>Pedido desde AutoCAD: la fila de la sección, buscada en los libros abiertos. Devuelve un texto si no se encuentra.</summary>
        public static string MostrarFila(string dibujo, string app, string seccion)
        {
            var libros = new List<Excel.Workbook>();
            if (Vmx.App.ActiveWorkbook != null) libros.Add(Vmx.App.ActiveWorkbook);
            foreach (Excel.Workbook wb in Vmx.App.Workbooks) if (libros.Count == 0 || wb.FullName != libros[0].FullName) libros.Add(wb);
            bool hay = false;
            foreach (var wb in libros)
            {
                var h = HojaSecciones.De(wb);
                if (h == null || h.Col.App.Length > 0 && app.Length > 0 && h.Col.App != app) continue;   // el reporte es de otra partida
                hay = true;
                var mapa = ReporteSecciones.Unir(h.Corredores, new[] { dibujo }, h.Elegidos());
                // sin corredor para el dibujo, sirve la progresiva si aparece una sola vez
                var f = mapa.Count > 0 ? mapa.Keys.Select(c => ReporteSecciones.Buscar(h.Filas, c, seccion)).FirstOrDefault(x => x != null) : ReporteSecciones.Buscar(h.Filas, null, seccion);
                if (f == null) continue;
                saltar = DateTime.Now.AddSeconds(1);
                _ = Vmx.EnMacro(() => { Vmx.TraerExcel(); h.IrA(f); });
                return null;
            }
            return hay ? "La sección " + seccion + " de " + Path.GetFileName(dibujo) + " no tiene una fila única en el reporte abierto." : "Ningún libro abierto en Excel tiene una hoja de secciones" + (app.Length > 0 ? " de " + Rutina.De(app).Partida : "") + ".";
        }

        // ------------------------------------------------------------ encuadrar al elegir (opción de la cinta)

        static DispatcherTimer reloj;
        static DateTime saltar;   // la selección la hizo el propio complemento: no hace falta volver a encuadrar
        static string ultima = "";

        public static void AlSeleccionar(Action<string> estado)
        {
            if (!Vmx.Pref.IrAlSeleccionar || DateTime.Now < saltar) return;
            if (reloj == null)
            {
                reloj = new DispatcherTimer(DispatcherPriority.Background, Vmx.Ui) { Interval = TimeSpan.FromMilliseconds(400) };
                reloj.Tick += (a, b) => { reloj.Stop(); Vmx.EnUi(() => Seguir(estado)); };
            }
            reloj.Stop(); reloj.Start();
        }

        static async Task Seguir(Action<string> estado)
        {
            try
            {
                var wb = Vmx.App.ActiveWorkbook;
                var h = HojaSecciones.De(wb, false);
                if (h == null || ((Excel.Worksheet)Vmx.App.ActiveCell.Worksheet).Name != h.Ws.Name) return;
                h = HojaSecciones.De(wb);
                var f = h.FilaActiva();
                if (f == null || ultima == f.Corredor + f.Seccion) return;
                ultima = f.Corredor + f.Seccion;
                estado(await h.Ver(f, null, false));
            }
            catch (Exception ex) { Registro.Log("encuadrar sección: " + ex.Message); }
        }

        // ------------------------------------------------------------ dibujo por abrir

        static string Preguntar(string corredor, string propuesto)
        {
            if (propuesto == null) return Complemento.ElegirArchivo(corredor, null);
            var r = MessageBox.Show("El dibujo de " + corredor + " no está abierto en AutoCAD.\n\n" + propuesto + "\n\n¿Abrirlo?\n(No = elegir otro archivo)", "Vínculos de metrado", MessageBoxButton.YesNoCancel, MessageBoxImage.Question);
            return r == MessageBoxResult.Yes ? propuesto : r == MessageBoxResult.No ? Complemento.ElegirArchivo(corredor, propuesto) : null;
        }
    }
}
