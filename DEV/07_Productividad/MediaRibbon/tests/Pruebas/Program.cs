// Pruebas fuera de AutoCAD: reglas del puente, mensajes y clics del minirreproductor.
using System;

namespace MediaRibbon.Pruebas
{
    internal static class Program
    {
        private static int _fallos;

        internal static void Ok(string nombre, bool bien)
        {
            Console.WriteLine((bien ? "OK    " : "FALLA ") + nombre);
            if (!bien) _fallos++;
        }

        [STAThread]
        private static int Main()
        {
            PruebasPuente.Ejecutar(Ok);
            PruebasMini.Ejecutar(Ok, null);
            Console.WriteLine(_fallos == 0 ? "Todas las pruebas pasaron." : "Fallos: " + _fallos);
            return _fallos;
        }
    }
}
