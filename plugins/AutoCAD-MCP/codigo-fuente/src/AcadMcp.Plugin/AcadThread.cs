using System;
using System.Runtime.ExceptionServices;
using System.Threading.Tasks;
using System.Windows.Forms;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Application;

namespace AcadMcp
{
    /// <summary>
    /// AutoCAD solo permite tocar el dibujo desde su hilo principal. El servidor HTTP corre en otro hilo,
    /// así que cada herramienta se "envía" al hilo principal y se ejecuta en contexto de comando
    /// (como si fuera un comando escrito por el usuario: puede bloquear el dibujo, pedir selección, usar Editor.Command...).
    /// </summary>
    internal static class AcadThread
    {
        private static Control _marshal;

        /// <summary>Debe llamarse desde el hilo principal (IExtensionApplication.Initialize).</summary>
        public static void Init()
        {
            if (_marshal != null) return;
            _marshal = new Control();
            _marshal.CreateControl();
            var _ = _marshal.Handle; // fuerza la creación del handle en el hilo principal
        }

        public static T Run<T>(Func<T> work, int timeoutMs = 60000, bool commandContext = true)
        {
            if (_marshal == null) throw new InvalidOperationException("AcadThread no inicializado");

            var tcs = new TaskCompletionSource<T>(TaskCreationOptions.RunContinuationsAsynchronously);
            _marshal.BeginInvoke((Action)(() =>
            {
                try
                {
                    var dm = AcApp.DocumentManager;
                    if (!commandContext || dm.MdiActiveDocument == null)
                    {
                        tcs.TrySetResult(work());
                        return;
                    }
                    try
                    {
                        dm.ExecuteInCommandContextAsync(_ =>
                        {
                            try { tcs.TrySetResult(work()); }
                            catch (Exception ex) { tcs.TrySetException(ex); }
                            return Task.CompletedTask;
                        }, null);
                    }
                    catch (Exception)
                    {
                        // Si AutoCAD no acepta contexto de comando ahora mismo, intentamos en contexto de aplicación.
                        if (!tcs.Task.IsCompleted) tcs.TrySetResult(work());
                    }
                }
                catch (Exception ex) { tcs.TrySetException(ex); }
            }));

            try
            {
                if (!tcs.Task.Wait(timeoutMs))
                    throw new TimeoutException("AutoCAD no respondió en " + (timeoutMs / 1000) +
                        " s. Puede haber un comando o un cuadro de diálogo abierto (pulse ESC en AutoCAD) o la operación sigue en curso.");
                return tcs.Task.Result;
            }
            catch (AggregateException ae) when (ae.InnerException != null)
            {
                ExceptionDispatchInfo.Capture(ae.InnerException).Throw();
                throw; // inalcanzable
            }
        }
    }
}
