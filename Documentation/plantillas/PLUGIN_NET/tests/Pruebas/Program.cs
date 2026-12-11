using System;

static class Program
{
    static int fallos, total;
    static void Ok(bool c, string n) { total++; if (!c) { fallos++; Console.WriteLine("FALLO: " + n); } }

    static int Main(string[] args)
    {
        Ok(1 + 1 == 2, "ejemplo");   // reemplazar por pruebas de la logica del plugin
        Console.WriteLine($"Pruebas: {total - fallos}/{total} correctas");
        return fallos == 0 ? 0 : 1;
    }
}
