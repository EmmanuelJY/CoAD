using System;
using System.Collections.Generic;

namespace RuedaCAD
{
    /// <summary>Iconos vectoriales de trazo, dibujados en un cuadro de 24 x 24 (lenguaje de trazados de WPF).</summary>
    internal static class Iconos
    {
        public static readonly Dictionary<string, string> Trazos = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["linea"]        = "M4,20 L20,4 M2.5,18.5 h3 v3 h-3 Z M18.5,2.5 h3 v3 h-3 Z",
            ["polilinea"]    = "M3,19 L9,8 L15,15 L21,5",
            ["circulo"]      = "M20,12 A8,8 0 1 1 4,12 A8,8 0 1 1 20,12 Z M11,12 H13 M12,11 V13",
            ["arco"]         = "M4,18 A9,9 0 0 1 20,18 M2.5,16.5 h3 v3 h-3 Z M18.5,16.5 h3 v3 h-3 Z",
            ["rectangulo"]   = "M3,6 H21 V18 H3 Z",
            ["texto"]        = "M5,5 H19 V7 M5,5 V7 M12,5 V20 M9,20 H15",
            ["sombreado"]    = "M4,4 H20 V20 H4 Z M4,12 L12,4 M4,20 L20,4 M12,20 L20,12",
            ["cota"]         = "M3,7 V20 M21,7 V20 M3,15 H21 M3,15 L6,13 M3,15 L6,17 M21,15 L18,13 M21,15 L18,17 M9,10 H15",
            ["mover"]        = "M12,3 V21 M3,12 H21 M12,3 L9,6 M12,3 L15,6 M12,21 L9,18 M12,21 L15,18 M3,12 L6,9 M3,12 L6,15 M21,12 L18,9 M21,12 L18,15",
            ["copiar"]       = "M9,9 H20 V20 H9 Z M5,15 H4 V4 H15 V5",
            ["girar"]        = "M19,12 A7,7 0 1 1 16.9,7 M17,2.5 V7 H12.5",
            ["escala"]       = "M4,20 L20,4 M13,4 H20 V11 M4,13 V20 H11",
            ["simetria"]     = "M12,2 V4 M12,7 V9 M12,12 V14 M12,17 V19 M12,22 V22 M9,6 L3,18 H9 Z M15,6 L21,18 H15 Z",
            ["desfase"]      = "M3,15 Q12,3 21,15 M3,21 Q12,9 21,21",
            ["recortar"]     = "M14,3 V21 M3,12 H14 M16.5,12 H18 M20,12 H21.5 M5,9 L8,12 L5,15",
            ["alargar"]      = "M20,3 V21 M3,12 H17 M14,9 L17,12 L14,15",
            ["empalme"]      = "M4,3 V11 A9,9 0 0 0 13,20 H21",
            ["unir"]         = "M3,18 L10,11 M14,11 L21,4 M10,11 H14 M8.5,9.5 h3 v3 h-3 Z M12.5,9.5 h3 v3 h-3 Z",
            ["estirar"]      = "M3,4 H13 V14 H3 Z M13,14 L20,21 M15,21 H20 V16",
            ["explotar"]     = "M12,2 V7 M12,17 V22 M2,12 H7 M17,12 H22 M5,5 L8.5,8.5 M15.5,15.5 L19,19 M19,5 L15.5,8.5 M8.5,15.5 L5,19",
            ["matriz"]       = "M3,3 h5 v5 h-5 Z M10,3 h5 v5 h-5 Z M17,3 h4 v5 h-4 Z M3,10 h5 v5 h-5 Z M10,10 h5 v5 h-5 Z M17,10 h4 v5 h-4 Z M3,17 h5 v4 h-5 Z M10,17 h5 v4 h-5 Z M17,17 h4 v4 h-4 Z",
            ["borrar"]       = "M4,7 H20 M9,7 V4 H15 V7 M6,7 L7,21 H17 L18,7 M10,11 V17 M14,11 V17",
            ["zoom"]         = "M16,10 A6,6 0 1 1 4,10 A6,6 0 1 1 16,10 Z M14.5,14.5 L21,21 M7,10 H13 M10,7 V13",
            ["capa"]         = "M12,3 L21,8 L12,13 L3,8 Z M3,12 L12,17 L21,12 M3,16 L12,21 L21,16",
            ["igualar"]      = "M14,3 L21,10 L13,18 L6,11 Z M6,11 L3,21 L13,18 M9,15 L7,17",
            ["propiedades"]  = "M4,6 H20 M4,12 H20 M4,18 H20 M8,4 V8 M15,10 V14 M10,16 V20",
            ["medir"]        = "M3,15 L15,3 L21,9 L9,21 Z M7,11 L9,13 M10,8 L12,10 M13,5 L15,7",
            ["area"]         = "M4,19 L7,5 L19,8 L20,20 Z M8,15 L11,12 M10,18 L16,12 M14,18 L18,14",
            ["bloque"]       = "M12,3 L20,7.5 V16.5 L12,21 L4,16.5 V7.5 Z M4,7.5 L12,12 L20,7.5 M12,12 V21",
            ["lisp"]         = "M9,4 Q4,12 9,20 M15,4 Q20,12 15,20 M10.5,12 H13.5",
            ["presentacion"] = "M3,5 H21 V19 H3 Z M6,8 H18 V16 H6 Z",
            ["modelo"]       = "M4,8 L12,4 L20,8 V16 L12,20 L4,16 Z M4,8 L12,12 L20,8 M12,12 V20",
            ["papel"]        = "M6,3 H14 L19,8 V21 H6 Z M14,3 V8 H19",
            ["imprimir"]     = "M7,9 V3 H17 V9 M7,17 H4 V9 H20 V17 H17 M7,14 H17 V21 H7 Z",
            ["bloqueo"]      = "M6,11 H18 V21 H6 Z M8.5,11 V7.5 A3.5,3.5 0 0 1 15.5,7.5 V11",
            ["punto"]        = "M12,4 V20 M4,12 H20 M15,12 A3,3 0 1 1 9,12 A3,3 0 1 1 15,12 Z",
            ["seleccion"]    = "M3,3 H8 M11,3 H14 M17,3 H21 V7 M21,10 V13 M3,6 V9 M3,12 V16 M3,19 V21 H8 M12,12 L21,21 M12,12 V18 M12,12 H18",
            ["color"]        = "M12,3 Q20,12 20,15 A8,8 0 0 1 4,15 Q4,12 12,3 Z",
            ["exportar"]     = "M12,15 V3 M8,7 L12,3 L16,7 M5,12 V20 H19 V12",
            ["guardar"]      = "M4,4 H17 L20,7 V20 H4 Z M8,4 V9 H15 V4 M7,20 V14 H17 V20",
            ["deshacer"]     = "M9,6 L4,11 L9,16 M4,11 H14 A5,5 0 0 1 14,21 H11",
            ["rehacer"]      = "M15,6 L20,11 L15,16 M20,11 H10 A5,5 0 0 0 10,21 H13",
            ["regenerar"]    = "M20,5 V10 H15 M4,19 V14 H9 M19,10 A8,8 0 0 0 5,9 M5,14 A8,8 0 0 0 19,15",
            ["mas"]          = "M5,12 m-1.6,0 a1.6,1.6 0 1 0 3.2,0 a1.6,1.6 0 1 0 -3.2,0 M12,12 m-1.6,0 a1.6,1.6 0 1 0 3.2,0 a1.6,1.6 0 1 0 -3.2,0 M19,12 m-1.6,0 a1.6,1.6 0 1 0 3.2,0 a1.6,1.6 0 1 0 -3.2,0",
            ["volver"]       = "M10,6 L4,12 L10,18 M4,12 H20",
            ["estrella"]     = "M12,3 L14.6,9 L21,9.3 L16,13.4 L17.7,20 L12,16.4 L6.3,20 L8,13.4 L3,9.3 L9.4,9 Z",
            ["engranaje"]    = "M12,8 A4,4 0 1 1 11.99,8 Z M12,2 V5 M12,19 V22 M2,12 H5 M19,12 H22 M4.9,4.9 L7,7 M17,17 L19.1,19.1 M19.1,4.9 L17,7 M7,17 L4.9,19.1",
        };

        public static string Trazo(string nombre)
        {
            if (string.IsNullOrWhiteSpace(nombre)) return null;
            if (nombre.StartsWith("path:", StringComparison.OrdinalIgnoreCase)) return nombre.Substring(5);
            return Trazos.TryGetValue(nombre.Trim(), out string p) ? p : null;
        }
    }
}
