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

        /// <summary>Lee "hwnd" de una respuesta JSON y trae esa ventana.</summary>
        public static bool Traer(JsonElement j, bool centrarCursor = true)
        {
            try { return j.ValueKind == JsonValueKind.Object && j.TryGetProperty("hwnd", out var v) && v.TryGetInt64(out long n) && n != 0 && Traer(new IntPtr(n), centrarCursor); }
            catch { return false; }
        }

        /// <summary>Permite que otro proceso (el que recibe el pedido) se traiga al frente por su cuenta.</summary>
        public static void Permitir() { try { AllowSetForegroundWindow(-1); } catch { } }   // ASFW_ANY
    }
}
