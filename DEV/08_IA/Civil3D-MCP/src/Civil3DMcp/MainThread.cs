// Ejecución de las herramientas en el hilo principal de Civil 3D, cuando no hay comandos activos.
using System;
using System.Runtime.ExceptionServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Application;

namespace Civil3DMcp
{
    /// <summary>
    /// Variante del AcadThread de AutoCAD-MCP. No usa ExecuteInCommandContextAsync: tras reconstruir un corredor (se abre el Visor de
    /// eventos) ese trabajo quedaba en cola hasta que el usuario movía el ratón. Aquí se espera a que el dibujo no tenga ningún comando
    /// activo y se ejecuta en contexto de aplicación, con el dibujo bloqueado. Lo que no llegó a empezar antes del límite se descarta,
    /// para que no se ejecute cuando el cliente ya recibió un error.
    /// </summary>
    internal static class MainThread
    {
        private const int MaxQueueMs = 30000; // espera máxima a que el usuario termine su comando
        private static Control _marshal;

        public static void Init()
        {
            if (_marshal != null) return;
            _marshal = new Control();
            _marshal.CreateControl();
            _ = _marshal.Handle;
        }

        public static T Run<T>(Func<T> work, int timeoutMs = 60000, bool waitIdle = true)
        {
            if (_marshal == null) throw new InvalidOperationException("MainThread no inicializado");
            var tcs = new TaskCompletionSource<T>(TaskCreationOptions.RunContinuationsAsynchronously);
            int state = 0; // 0 en cola, 1 empezó, 2 descartado
            Action run = () =>
            {
                if (Interlocked.CompareExchange(ref state, 1, 0) != 0) return;
                try { tcs.TrySetResult(work()); }
                catch (Exception ex) { tcs.TrySetException(ex); }
            };
            Action attempt = () =>
            {
                try
                {
                    var doc = AcApp.DocumentManager.MdiActiveDocument;
                    if (!waitIdle || doc == null || doc.Editor.IsQuiescent) run();
                }
                catch (Exception ex) { tcs.TrySetException(ex); }
            };
            _marshal.BeginInvoke(attempt);

            try
            {
                long start = Environment.TickCount64, end = start + timeoutMs, queueEnd = start + Math.Min(timeoutMs, MaxQueueMs);
                while (!tcs.Task.Wait(200))
                {
                    long now = Environment.TickCount64;
                    if (now > queueEnd && Interlocked.CompareExchange(ref state, 2, 0) == 0)
                        throw new TimeoutException("Civil 3D está ocupado: hay un comando, una selección o un cuadro de diálogo sin terminar. " +
                                                   "Pide al usuario que pulse ESC en Civil 3D y repite. No se hizo ningún cambio.");
                    if (now > end)
                    {
                        throw new TimeoutException("La operación superó " + timeoutMs / 1000 + " s y sigue en curso. Comprueba el resultado con una consulta antes de repetirla.");
                    }
                    if (Volatile.Read(ref state) == 0) _marshal.BeginInvoke(attempt);
                }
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
