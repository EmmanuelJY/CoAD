using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Text;
using System.Threading.Tasks;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Runtime;
using static AcadMcp.AcadUtil;

namespace AcadMcp
{
    /// <summary>
    /// Evaluación de AutoLISP por la vía documentada: el código se envía a la línea de comandos con
    /// SendStringToExecute y el resultado vuelve a .NET a través de la función LISP (acadmcp-return ...),
    /// registrada con [LispFunction]. No depende de funciones internas de accore.dll, no necesita archivos
    /// temporales (así que no dispara el aviso de SECURELOAD) y admite código de cualquier longitud.
    /// </summary>
    public sealed class LispBridge
    {
        private static readonly ConcurrentDictionary<string, TaskCompletionSource<object>> Pending =
            new ConcurrentDictionary<string, TaskCompletionSource<object>>();

        private const int ChunkSize = 400;

        /// <summary>Se llama desde un hilo que NO es el principal de AutoCAD.</summary>
        internal static object Eval(string code, int timeoutMs)
        {
            string id = Guid.NewGuid().ToString("N").Substring(0, 12);
            var tcs = new TaskCompletionSource<object>(TaskCreationOptions.RunContinuationsAsynchronously);
            Pending[id] = tcs;
            try
            {
                string script = BuildScript(id, code);
                AcadThread.Run(() =>
                {
                    var doc = Doc();
                    string active = doc.CommandInProgress;
                    if (!string.IsNullOrEmpty(active))
                        throw new InvalidOperationException("AutoCAD está ejecutando el comando " + active +
                            ". Termínelo o pulse ESC y vuelva a intentarlo.");
                    doc.SendStringToExecute(script, true, false, false);
                    return true;
                }, 30000, commandContext: false);

                if (!tcs.Task.Wait(timeoutMs))
                    throw new TimeoutException("El código LISP no devolvió resultado en " + (timeoutMs / 1000) +
                        " s. Puede estar esperando datos en la línea de comandos (pulse ESC en AutoCAD) o tardar más.");
                return tcs.Task.Result;
            }
            catch (AggregateException ae) when (ae.InnerException != null)
            {
                System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(ae.InnerException).Throw();
                throw;
            }
            finally
            {
                Pending.TryRemove(id, out _);
            }
        }

        /// <summary>
        /// Arma el texto para la línea de comandos. El código se transmite como cadena LISP por trozos
        /// (la línea de comandos limita la longitud de cada entrada) y luego se evalúa con read/eval
        /// dentro de vl-catch-all-apply para capturar cualquier error.
        /// </summary>
        internal static string BuildScript(string id, string code)
        {
            var sb = new StringBuilder();
            sb.Append("(progn (setq *acadmcp-src* \"\") (princ))\n");
            for (int i = 0; i < code.Length; i += ChunkSize)
            {
                string part = code.Substring(i, Math.Min(ChunkSize, code.Length - i));
                sb.Append("(progn (setq *acadmcp-src* (strcat *acadmcp-src* \"").Append(EscapeLisp(part)).Append("\")) (princ))\n");
            }
            // acadmcp-clean convierte lo que .NET no puede recibir (símbolos como :vlax-true, objetos VLA, variantes,
            // safearrays, archivos) en texto. Sin esto, (acadmcp-return ...) fallaba y la llamada terminaba en timeout.
            sb.Append("(progn (defun acadmcp-clean (x) (cond ((null x) nil) ((= x T) T) ")
              .Append("((and (listp x) (cdr x) (atom (cdr x))) (cons (acadmcp-clean (car x)) (acadmcp-clean (cdr x)))) ")
              .Append("((listp x) (mapcar (function acadmcp-clean) x)) ")
              .Append("((member (type x) (quote (INT REAL STR ENAME PICKSET))) x) ")
              .Append("((= (type x) (quote SYM)) (vl-symbol-name x)) ")
              .Append("(T (vl-princ-to-string x)))) (princ))\n");
            sb.Append("(progn (vl-load-com) ")
              .Append("(setq *acadmcp-r* (vl-catch-all-apply (function (lambda () (eval (read (strcat \"(progn \" *acadmcp-src* \"\\n)\"))))) nil)) ")
              .Append("(if (vl-catch-all-error-p *acadmcp-r*) ")
              .Append("(acadmcp-return \"").Append(id).Append("\" \"ERR\" (vl-catch-all-error-message *acadmcp-r*)) ")
              .Append("(if (vl-catch-all-error-p (vl-catch-all-apply (function (lambda () (acadmcp-return \"").Append(id).Append("\" \"OK\" (acadmcp-clean *acadmcp-r*)))) nil)) ")
              // Último recurso: devolver el resultado como texto para que la llamada nunca quede sin respuesta.
              .Append("(acadmcp-return \"").Append(id).Append("\" \"OK\" (vl-princ-to-string *acadmcp-r*)))) ")
              .Append("(setq *acadmcp-src* nil *acadmcp-r* nil) (princ))\n");
            return sb.ToString();
        }

        internal static string EscapeLisp(string s)
        {
            var sb = new StringBuilder(s.Length + 16);
            foreach (char c in s)
            {
                switch (c)
                {
                    case '\\': sb.Append("\\\\"); break;
                    case '"': sb.Append("\\\""); break;
                    case '\n': sb.Append("\\n"); break;
                    case '\r': break;
                    case '\t': sb.Append("\\t"); break;
                    default: sb.Append(c); break;
                }
            }
            return sb.ToString();
        }

        /// <summary>(acadmcp-return id estado valor) — la llama el script generado; no es para uso manual.</summary>
        [LispFunction("acadmcp-return")]
        public object Return(ResultBuffer args)
        {
            try
            {
                var arr = args?.AsArray() ?? new TypedValue[0];
                if (arr.Length < 2) return null;
                string id = arr[0].Value as string;
                string status = arr[1].Value as string;
                if (id == null || !Pending.TryGetValue(id, out var tcs)) return null;

                object value = null;
                if (arr.Length > 2)
                {
                    int i = 2;
                    value = ToolCatalog.ParseRbPublic(arr, ref i);
                }
                if (status == "ERR") tcs.TrySetException(new InvalidOperationException("Error de AutoLISP: " + value));
                else tcs.TrySetResult(value);
            }
            catch (System.Exception ex)
            {
                Core.FileLog.Write("acadmcp-return: " + ex);
            }
            return null;
        }
    }
}
