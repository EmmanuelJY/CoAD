// Funciones de hoja VMT.*: usan la información de VMT dentro de las fórmulas (valor medido, estado del vínculo, nota y avance).
using System;
using System.Linq;
using ExcelDna.Integration;
using VinculosMetrado;

namespace VinculosMetradoExcel
{
    public static class Funciones
    {
        static (LibroVmt lv, int fila, int col)? Ubicar(object referencia)
        {
            if (!(referencia is ExcelReference r)) return null;
            var nombre = XlCall.Excel(XlCall.xlSheetNm, r) as string ?? "";      // "[Libro.xlsx]Hoja"
            int i = nombre.IndexOf(']');
            var libro = i > 0 ? nombre.Substring(1, i - 1) : "";
            var hoja = i > 0 ? nombre.Substring(i + 1) : nombre;
            var lv = Vmx.LibroPorNombre(libro);
            if (lv == null || !lv.Analizado || !string.Equals(lv.Hoja, hoja, StringComparison.OrdinalIgnoreCase)) return null;
            return (lv, r.RowFirst + 1, r.ColumnFirst + 1);
        }

        [ExcelFunction(Name = "VMT.MEDIDO", Description = "Valor medido en el dibujo para la celda (última medición de VMT). #N/D si no está medida.", Category = "Vínculos de metrado", IsVolatile = true)]
        public static object Medido([ExcelArgument(AllowReference = true, Description = "Celda del metrado")] object celda)
        {
            var u = Ubicar(celda);
            if (u == null) return ExcelError.ExcelErrorNA;
            var d = u.Value.lv.DatosEn(u.Value.fila, u.Value.col).FirstOrDefault();
            if (d != null && u.Value.lv.Resultados.TryGetValue(d.Clave, out var r) && r.Valor != null) return r.Valor.Value;
            return ExcelError.ExcelErrorNA;
        }

        [ExcelFunction(Name = "VMT.ESTADO", Description = "Estado del vínculo de la celda: Sin regla, Propuesta, OK, Difiere, Sin objetos…", Category = "Vínculos de metrado", IsVolatile = true)]
        public static object EstadoCelda([ExcelArgument(AllowReference = true, Description = "Celda del metrado")] object celda)
        {
            var u = Ubicar(celda);
            if (u == null) return ExcelError.ExcelErrorNA;
            var d = u.Value.lv.DatosEn(u.Value.fila, u.Value.col).FirstOrDefault();
            if (d == null) return "Sin dato";
            return Comparar.Texto(u.Value.lv.Estado(d)).Substring(2);
        }

        [ExcelFunction(Name = "VMT.NOTA", Description = "Nota de VMT guardada para la celda.", Category = "Vínculos de metrado", IsVolatile = true)]
        public static object NotaCelda([ExcelArgument(AllowReference = true, Description = "Celda")] object celda)
        {
            if (!(celda is ExcelReference r)) return ExcelError.ExcelErrorValue;
            var nombre = XlCall.Excel(XlCall.xlSheetNm, r) as string ?? "";
            int i = nombre.IndexOf(']');
            var lv = Vmx.LibroPorNombre(i > 0 ? nombre.Substring(1, i - 1) : "");
            if (lv == null) return "";
            var clave = (i > 0 ? nombre.Substring(i + 1) : nombre) + "!" + RefXl.Ref(r.RowFirst + 1, r.ColumnFirst + 1);
            return lv.Nota(clave)?.Texto ?? "";
        }

        [ExcelFunction(Name = "VMT.AVANCE", Description = "Estado de avance de la partida a la que pertenece la celda (Pendiente, En proceso, Completa, Revisada).", Category = "Vínculos de metrado", IsVolatile = true)]
        public static object AvancePartida([ExcelArgument(AllowReference = true, Description = "Cualquier celda de la partida")] object celda)
        {
            var u = Ubicar(celda);
            if (u == null) return ExcelError.ExcelErrorNA;
            var p = u.Value.lv.PartidaDe(u.Value.fila);
            if (p == null) return ExcelError.ExcelErrorNA;
            return u.Value.lv.Avance(p)?.Estado ?? EstadosAvance.Pendiente;
        }

        // ---- macros (se pueden asignar a un atajo con Alt+F8 → Opciones)

        [ExcelCommand(Name = "VMX.PANEL", Description = "Muestra u oculta el panel de vínculos")]
        public static void Panel() => Vmx.MostrarPanel(!Vmx.PanelVisible);

        [ExcelCommand(Name = "VMX.ANALIZAR")]
        public static void Analizar() => Complemento.Accion("analizar");

        [ExcelCommand(Name = "VMX.IR", Description = "Selecciona en AutoCAD los objetos de la celda activa")]
        public static void Ir() => Complemento.Accion("ir");

        [ExcelCommand(Name = "VMX.PROCESAR", Description = "Ventana para procesar los objetos vinculados de la celda activa")]
        public static void Procesar() => Complemento.Accion("procesar");

        [ExcelCommand(Name = "VMX.REVISION", Description = "Ventana de seguimiento de revisión celda por celda por grupos")]
        public static void Revision() => Complemento.Accion("revision");

        [ExcelCommand(Name = "VMX.RANGOS", Description = "Ventana de rangos de partida: revisa o corrige las filas y columnas de cada partida")]
        public static void Rangos() => Complemento.Accion("definirPartida");

        [ExcelCommand(Name = "VMX.GUIA", Description = "Activa o desactiva la guía visual de fila y columna de la celda activa")]
        public static void GuiaVisual() => ServicioResaltador.Alternar();

        [ExcelCommand(Name = "VMX.MEDIR")]
        public static void Medir() => Complemento.Accion("medir");

        [ExcelCommand(Name = "VMX.CAPTURA", Description = "Guarda una imagen del panel en %TEMP%\\VMX_panel.png (soporte)")]
        public static void Captura() => Vmx.Panel?.Capturar(System.IO.Path.Combine(System.IO.Path.GetTempPath(), "VMX_panel.png"));

        [ExcelCommand(Name = "VMX.TEMA")]
        public static void CambiarTema() { Vmx.Pref.Tema = Tema.Oscuro ? "Claro" : "Oscuro"; Vmx.Pref.Guardar(); Tema.Aplicar(Vmx.Pref.Tema); Vmx.Cinta?.Invalidar(); }
    }
}
