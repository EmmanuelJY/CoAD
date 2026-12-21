// Pasa el foco de Windows entre AutoCAD, Excel y la aplicación.
// Windows solo deja traer una ventana al frente al proceso que está en primer plano (el que el usuario acaba de usar),
// por eso lo hace quien hace el pedido: el destino devuelve su "hwnd" y el que llama lo activa y centra el cursor.
using System;
using System.Runtime.InteropServices;
using System.Text.Json;

namespace VinculosMetrado
{
    public static class Foco
    {
        [StructLayout(LayoutKind.Sequential)] struct Rect { public int L, T, R, B; }

        [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr h);
        [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] static extern bool ShowWindow(IntPtr h, int cmd);
        [DllImport("user32.dll")] static extern bool IsIconic(IntPtr h);
        [DllImport("user32.dll")] static extern bool IsWindow(IntPtr h);
        [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h, out Rect r);
        [DllImport("user32.dll")] static extern bool SetCursorPos(int x, int y);
        [DllImport("user32.dll")] static extern bool AllowSetForegroundWindow(int pid);
        [DllImport("user32.dll")] static extern void keybd_event(byte vk, byte scan, uint flags, UIntPtr extra);
        [DllImport("user32.dll")] static extern bool IsWindowEnabled(IntPtr h);
        [DllImport("user32.dll")] static extern IntPtr GetLastActivePopup(IntPtr h);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetWindowText(IntPtr h, System.Text.StringBuilder s, int n);

        /// <summary>¿La ventana tiene abierto un cuadro de diálogo modal? Windows deshabilita la ventana dueña mientras el cuadro está abierto,
        /// así que se sabe sin que el programa responda. Devuelve el cuadro (si se encuentra) y su título. Se puede llamar desde cualquier hilo.</summary>
        public static bool Modal(IntPtr h, out string titulo, out IntPtr dialogo)
        {
            titulo = null; dialogo = IntPtr.Zero;
            try
            {
                if (h == IntPtr.Zero || !IsWindow(h) || IsWindowEnabled(h)) return false;
                var p = GetLastActivePopup(h);
                if (p != IntPtr.Zero && p != h)
                {
                    dialogo = p;
                    var sb = new System.Text.StringBuilder(256);
                    GetWindowText(p, sb, sb.Capacity);
                    titulo = sb.ToString();
                }
                return true;
            }
            catch { return false; }
        }

        /// <summary>Restaura si está minimizada, trae al frente y (si se pide) lleva el cursor al centro de la ventana.</summary>
        public static bool Traer(IntPtr h, bool centrarCursor = true)
        {
            try
            {
                if (h == IntPtr.Zero || !IsWindow(h)) return false;
                if (IsIconic(h)) ShowWindow(h, 9);          // SW_RESTORE
                if (GetForegroundWindow() != h && !SetForegroundWindow(h))
                {
                    // si Windows bloquea el cambio: una pulsación de Alt libera el bloqueo de primer plano
                    keybd_event(0x12, 0, 0, UIntPtr.Zero);
                    keybd_event(0x12, 0, 2, UIntPtr.Zero);
                    SetForegroundWindow(h);
                }
                if (centrarCursor && GetWindowRect(h, out var r) && r.R > r.L && r.B > r.T)
                    SetCursorPos((r.L + r.R) / 2, (r.T + r.B) / 2);
                return GetForegroundWindow() == h;
            }
            catch { return false; }
        }

        /// <summary>Lee "hwnd" de una respuesta JSON y trae esa ventana. Con "cursor": false en la respuesta no mueve el cursor
        /// (el destino lo pide así cuando su usuario lo desactivó). Sin "hwnd" (o 0) no cambia de ventana.</summary>
        public static bool Traer(JsonElement j, bool centrarCursor = true)
        {
            try
            {
                if (j.ValueKind != JsonValueKind.Object) return false;
                if (j.TryGetProperty("cursor", out var c) && c.ValueKind == JsonValueKind.False) centrarCursor = false;
                return j.TryGetProperty("hwnd", out var v) && v.TryGetInt64(out long n) && n != 0 && Traer(new IntPtr(n), centrarCursor);
            }
            catch { return false; }
        }

        /// <summary>Permite que otro proceso (el que recibe el pedido) se traiga al frente por su cuenta.</summary>
        public static void Permitir() { try { AllowSetForegroundWindow(-1); } catch { } }   // ASFW_ANY
    }
}
