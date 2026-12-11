using System;
using System.Collections.Generic;

namespace RuedaCAD
{
    /// <summary>Icono por defecto según el comando (para sectores sin "Icono" y para importar la configuración LISP).</summary>
    internal static class Adivinar
    {
        private static readonly Dictionary<string, string> Mapa = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["LINE"] = "linea", ["XLINE"] = "linea", ["RAY"] = "linea", ["PLINE"] = "polilinea", ["SPLINE"] = "polilinea",
            ["3DPOLY"] = "polilinea", ["CIRCLE"] = "circulo", ["ARC"] = "arco", ["ELLIPSE"] = "circulo",
            ["RECTANG"] = "rectangulo", ["POLYGON"] = "rectangulo", ["MTEXT"] = "texto", ["TEXT"] = "texto", ["DTEXT"] = "texto",
            ["TEXTEDIT"] = "texto", ["DDEDIT"] = "texto", ["HATCH"] = "sombreado", ["BHATCH"] = "sombreado", ["HATCHEDIT"] = "sombreado",
            ["DIMALIGNED"] = "cota", ["DIMLINEAR"] = "cota", ["DIM"] = "cota", ["DIMANGULAR"] = "cota",
            ["MOVE"] = "mover", ["COPY"] = "copiar", ["COPYCLIP"] = "copiar", ["ROTATE"] = "girar", ["SCALE"] = "escala",
            ["MIRROR"] = "simetria", ["OFFSET"] = "desfase", ["TRIM"] = "recortar", ["EXTEND"] = "alargar",
            ["FILLET"] = "empalme", ["CHAMFER"] = "empalme", ["JOIN"] = "unir", ["STRETCH"] = "estirar",
            ["EXPLODE"] = "explotar", ["ARRAY"] = "matriz", ["ARRAYRECT"] = "matriz", ["ARRAYPOLAR"] = "matriz",
            ["ERASE"] = "borrar", ["ZOOM"] = "zoom", ["PAN"] = "mover", ["LAYER"] = "capa", ["LAYISO"] = "capa",
            ["LAYOFF"] = "capa", ["LAYON"] = "capa", ["LAYMCUR"] = "capa", ["MATCHPROP"] = "igualar", ["PAINTER"] = "igualar",
            ["PROPERTIES"] = "propiedades", ["MEASUREGEOM"] = "medir", ["DIST"] = "medir", ["AREA"] = "area",
            ["INSERT"] = "bloque", ["BLOCK"] = "bloque", ["BEDIT"] = "bloque", ["MVIEW"] = "presentacion",
            ["MSPACE"] = "modelo", ["PSPACE"] = "papel", ["PLOT"] = "imprimir", ["PUBLISH"] = "imprimir",
            ["QSAVE"] = "guardar", ["SAVE"] = "guardar", ["U"] = "deshacer", ["UNDO"] = "deshacer", ["REDO"] = "rehacer",
            ["REGEN"] = "regenerar", ["REGENALL"] = "regenerar", ["POINT"] = "punto", ["QSELECT"] = "seleccion",
            ["SELECTSIMILAR"] = "seleccion", ["OPTIONS"] = "engranaje",
        };

        public static string Icono(string comando)
        {
            string c = (comando ?? "").Trim();
            if (c.StartsWith("(")) return "lisp";
            while (c.StartsWith("^C", StringComparison.OrdinalIgnoreCase)) c = c.Substring(2);
            int fin = c.IndexOfAny(new[] { ';', ' ', '\n' });
            if (fin >= 0) c = c.Substring(0, fin);
            c = c.TrimStart('\'', '_', '.', '-');
            return Mapa.TryGetValue(c, out string ico) ? ico : "";
        }
    }
}
