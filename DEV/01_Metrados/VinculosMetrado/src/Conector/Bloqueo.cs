// Detecta lo que impide atender un pedido en AutoCAD (un cuadro de diálogo abierto o un comando en curso)
// para responder al momento con el motivo, en lugar de esperar a que venza el tiempo de espera.
using System;
using AcCore = Autodesk.AutoCAD.ApplicationServices.Core.Application;

namespace VinculosMetrado
{
    /// <summary>AutoCAD no puede atender el pedido ahora. La API responde 409 con el motivo (tipo: modal, comando u ocupado).</summary>
    public sealed class CadOcupado : Exception
    {
        public string Tipo { get; }
        public string Comando { get; }
        public string Ventana { get; }
        public long Hwnd { get; }

        public CadOcupado(string tipo, string mensaje, string comando = null, string ventana = null, long hwnd = 0) : base(mensaje)
        {
            Tipo = tipo; Comando = comando; Ventana = ventana; Hwnd = hwnd;
        }
    }

    internal static class Bloqueo
    {
        // CMDACTIVE: 1 comando, 2 transparente, 4 guion, 8 cuadro de diálogo, 16 DDE, 32 AutoLISP, 64 comando ObjectARX.
        // 32 solo no cuenta: puede ser la línea (sssetfirst ...) que el propio conector deja al ir a los objetos.
        const int Comandos = 1 | 2 | 4 | 64, Dialogo = 8 | 16;

        static long principal;

        /// <summary>Ventana principal de AutoCAD (se toma en el hilo de AutoCAD; luego se consulta desde cualquier hilo).</summary>
        public static void Recordar(long hwnd) { if (hwnd != 0) principal = hwnd; }

        /// <summary>¿Hay un cuadro de diálogo modal abierto en AutoCAD? Sirve desde cualquier hilo, aunque AutoCAD no responda.</summary>
        public static bool Modal(out string titulo, out long hwnd)
        {
            hwnd = 0;
            bool m = Foco.Modal(new IntPtr(principal), out titulo, out var d);
            if (m) hwnd = d != IntPtr.Zero ? d.ToInt64() : principal;
            return m;
        }

        /// <summary>CMDACTIVE y CMDNAMES. Solo en el hilo de AutoCAD.</summary>
        public static (int activo, string nombres) Comando()
        {
            int a = 0; string n = "";
            try { a = Convert.ToInt32(AcCore.GetSystemVariable("CMDACTIVE")); } catch { }
            try { n = Convert.ToString(AcCore.GetSystemVariable("CMDNAMES")) ?? ""; } catch { }
            return (a, n);
        }

        public static bool HayComando(int cmdactive) => (cmdactive & Comandos) != 0;
        public static bool HayDialogo(int cmdactive) => (cmdactive & Dialogo) != 0;

        /// <summary>Lanza CadOcupado si AutoCAD tiene un cuadro de diálogo abierto o un comando en curso.
        /// Se llama desde el hilo del servidor antes de los pedidos que necesitan a AutoCAD libre (ir, designar, zona, resaltar).</summary>
        public static void Comprobar()
        {
            if (Modal(out var t, out var hw)) throw ModalAbierto(t, hw);
            (int activo, string nombres) c;
            try { c = AcadThread.Run(Comando, 3000, false); }
            catch (TimeoutException)
            {
                throw new CadOcupado("ocupado", "AutoCAD está ocupado y no responde (puede estar calculando o regenerando). Espera un momento y vuelve a intentarlo.");
            }
            if (HayDialogo(c.activo)) throw ModalAbierto(null, principal);
            if (HayComando(c.activo))
            {
                var nombre = Nombre(c.nombres);
                throw new CadOcupado("comando", "AutoCAD está en el comando " + (nombre.Length > 0 ? nombre : "en curso") +
                                     ": termínalo o cancélalo (Esc) y vuelve a intentarlo.", nombre);
            }
        }

        static CadOcupado ModalAbierto(string titulo, long hwnd) =>
            new CadOcupado("modal", "AutoCAD tiene un cuadro de diálogo abierto" + (string.IsNullOrEmpty(titulo) ? "" : " («" + titulo + "»)") +
                           ": ciérralo y vuelve a intentarlo.", null, titulo, hwnd);

        /// <summary>CMDNAMES trae los comandos anidados separados por apóstrofo (LINE'ZOOM): se muestran con flechas.</summary>
        public static string Nombre(string cmdnames) =>
            string.Join(" › ", (cmdnames ?? "").Split(new[] { '\'' }, StringSplitOptions.RemoveEmptyEntries));

        /// <summary>Cancela el comando en curso (Esc Esc). No cierra cuadros de diálogo: eso lo hace el usuario.</summary>
        public static object Cancelar()
        {
            if (Modal(out var t, out var hw))
                throw new CadOcupado("modal", "Un cuadro de diálogo de AutoCAD" + (string.IsNullOrEmpty(t) ? "" : " («" + t + "»)") +
                                     " no se puede cancelar desde Excel: ciérralo en AutoCAD.", null, t, hw);
            return AcadThread.Run(() =>
            {
                var (activo, nombres) = Comando();
                var doc = AcCore.DocumentManager.MdiActiveDocument;
                if (doc == null || !HayComando(activo)) return (object)new { ok = true, cancelado = false, mensaje = "AutoCAD no tenía ningún comando en curso." };
                doc.SendStringToExecute("\x03\x03", true, false, false);
                return (object)new { ok = true, cancelado = true, comando = Nombre(nombres) };
            }, 5000, false);
        }
    }
}
