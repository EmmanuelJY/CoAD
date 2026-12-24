// Ejecuta trabajo en el hilo principal de AutoCAD (en contexto de comando) desde el hilo del servidor HTTP.
// Tomado de AutoCAD-MCP (DEV/08_IA/AutoCAD-MCP).
using System;
using System.Runtime.ExceptionServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Application;

namespace VinculosMetrado
{
    internal static class AcadThread
    {
        static Control marshal;

        /// <summary>Se llama desde el hilo principal (IExtensionApplication.Initialize).</summary>
        public static void Init()
        {
            if (marshal != null) return;
            marshal = new Control();
            marshal.CreateControl();
            var _ = marshal.Handle;
        }

        /// <summary>
        /// Lectura del dibujo: se hace enseguida en el contexto de la aplicación (sin esperar a que AutoCAD quede libre para un comando,
        /// lo que con AutoCAD en segundo plano podía tardar mucho). Si falla (p. ej. un comando tiene objetos abiertos), se reintenta en contexto de comando.
        /// </summary>
        public static T Leer<T>(Func<T> trabajo, int timeoutMs = 60000)
        {
            try { return Run(trabajo, timeoutMs, false); }
            catch (TimeoutException) { throw; }
            catch (Exception ex) { Plugin.Log("lectura directa falló, reintento en contexto de comando: " + ex.Message); return Run(trabajo, timeoutMs, true); }
        }

        public static T Run<T>(Func<T> trabajo, int timeoutMs = 60000, bool contextoComando = true)
        {
            if (marshal == null) throw new InvalidOperationException("Conector no inicializado");
            var tcs = new TaskCompletionSource<T>(TaskCreationOptions.RunContinuationsAsynchronously);
            // 0 en espera, 1 empezado, 2 descartado: lo que venció sin empezar no se hace más tarde, cuando quien lo pidió ya no lo espera
            int turno = 0;
            var pedido = trabajo;
            trabajo = () =>
            {
                if (Interlocked.CompareExchange(ref turno, 1, 0) != 0) throw new OperationCanceledException();
                return pedido();
            };
            marshal.BeginInvoke((Action)(() =>
            {
                try
                {
                    var dm = AcApp.DocumentManager;
                    if (!contextoComando || dm.MdiActiveDocument == null) { tcs.TrySetResult(trabajo()); return; }
                    try
                    {
                        dm.ExecuteInCommandContextAsync(_ =>
                        {
                            try { tcs.TrySetResult(trabajo()); }
                            catch (Exception ex) { tcs.TrySetException(ex); }
                            return Task.CompletedTask;
                        }, null);
                    }
                    catch (Exception)
                    {
                        if (!tcs.Task.IsCompleted) tcs.TrySetResult(trabajo());
                    }
                }
                catch (Exception ex) { tcs.TrySetException(ex); }
            }));
            try
            {
                if (!tcs.Task.Wait(timeoutMs) && (Interlocked.CompareExchange(ref turno, 2, 0) == 0 || !tcs.Task.Wait(2000)))
                    throw new TimeoutException("AutoCAD no respondió en " + timeoutMs / 1000 + " s. Puede haber un comando o un cuadro de diálogo abierto (pulsa Esc en AutoCAD).");
                return tcs.Task.Result;
            }
            catch (AggregateException ae) when (ae.InnerException != null)
            {
                ExceptionDispatchInfo.Capture(ae.InnerException).Throw();
                throw;
            }
        }
    }
}
