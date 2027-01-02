// Pruebas fuera de AutoCAD: inicio de sesión contra un servidor simulado y clics del minirreproductor.
using System;

namespace PanelSpotify.Pruebas
{
    internal static class Program
    {
        [STAThread]
        private static int Main()
        {
            int fallos = PruebasSesion.Ejecutar() + PruebasMini.Ejecutar(null);
            Console.WriteLine(fallos == 0 ? "Todas las pruebas pasaron." : "Fallos: " + fallos);
            return fallos;
        }
    }
}
