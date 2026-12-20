// Pruebas de la logica de ExportarDatos que no depende de AutoCAD (patrones, armado de filas, salida y plantillas).
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text.Json;
using System.Windows;
using System.Windows.Markup;
using ExportarDatos;
using ExportarDatos.Interfaz;

static class Program
{
    static int fallos, total;
    static void Ok(bool c, string n) { total++; if (!c) { fallos++; Console.WriteLine("FALLO: " + n); } }

    static Item It(string t, double? n, double x, double y, object id = null, double[] contorno = null) =>
        new Item { Texto = t, Numero = n, X = x, Y = y, Id = id ?? Guid.NewGuid(), Contorno = contorno };

    [STAThread]
    static int Main(string[] args)
    {
        // ---- Patrones (sintaxis común CoAD)
        Ok(Patron.Coincide("EJE-PRINCIPAL", "eje"), "contiene");
        Ok(Patron.Coincide("C-MURO", "C-*"), "comodín *");
        Ok(!Patron.Coincide("XC-MURO", "C-*"), "comodín ancla inicio");
        Ok(Patron.Coincide("A1", "?1"), "comodín ?");
        Ok(Patron.Coincide("LOSA", "muro, losa"), "varios términos");
        Ok(!Patron.Coincide("MURO_TEMP", "muro*, !*temp*"), "negación");
        Ok(Patron.Coincide("0", "=0") && !Patron.Coincide("10", "=0"), "exacto");
        Ok(Patron.Coincide("Sección", "SECCION"), "sin tildes");
        Ok(Patron.Coincide("LWPOLYLINE", "TEXT,LWPOLYLINE"), "lista de tipos");
        Ok(!Patron.Coincide("MTEXT", "=TEXT"), "exacto no contiene");
        Ok(Patron.Evaluar(">", "12.5", 12.5, "10") && !Patron.Evaluar("<", "12.5", 12.5, "10"), "comparación numérica");
        Ok(Patron.Evaluar("=", "Si", null, "si"), "igual texto");
        Ok(Patron.Evaluar("No coincide", null, null, "x"), "no coincide con propiedad que no aplica");
        Ok(!Patron.Evaluar("Coincide", null, null, "*"), "coincide exige propiedad");

        // ---- Texto
        Ok(Texto.Numero("L=12,50 m", out var v) && Math.Abs(v - 12.5) < 1e-12, "número dentro de texto");
        Ok(Texto.Num(3.14159, 2, true) == "3,14" && Texto.Num(2.5, -1, false) == "2.5" && Texto.Num(2.0, -1, false) == "2", "formato numérico");
        var l = new List<string> { "M-10", "M-2", "M-1" }; l.Sort(Texto.Natural);
        Ok(string.Join(",", l) == "M-1,M-2,M-10", "orden natural");

        // ---- Lotes: texto guía + áreas con suma y desplegar
        var p = new Plantilla
        {
            Nombre = "t", Modo = ModoIngreso.Lotes,
            Columnas =
            {
                new Columna { Nombre = "Area", Proceso = Proceso.Suma, Decimales = 2, Desplegar = true },
                new Columna { Nombre = "Nombre", Guia = true, Proceso = Proceso.Primero },
                new Columna { Nombre = "N", Proceso = Proceso.Conteo }
            }
        };
        var l1 = new LoteDatos(1, 3); l1.Objetos = 4;
        l1.PorColumna[0].AddRange(new[] { It("", 10, 0, 0), It("", 20, 1, 0), It("", 30, 2, 0) });
        l1.PorColumna[1].Add(It("M-1", null, 0, 0));
        l1.PorColumna[2].AddRange(new[] { It("a", null, 0, 0), It("b", null, 0, 0), It("c", null, 0, 0) });
        var l2 = new LoteDatos(2, 3); l2.Objetos = 2;
        l2.PorColumna[0].Add(It("", 5.5, 0, 0));
        l2.PorColumna[1].Add(It("M-2", null, 0, 0));
        l2.PorColumna[2].Add(It("a", null, 0, 0));
        var r = Armado.Construir(p, new[] { l1, l2 });
        Ok(string.Join("|", r.Encabezados) == "Lote|Nombre|Area|N", "encabezados con guía primero: " + string.Join("|", r.Encabezados));
        Ok(r.Filas.Count == 5, "2 filas + 3 de detalle: " + r.Filas.Count);
        Ok(r.Filas[0].Celdas[1] == "M-1" && r.Filas[0].Celdas[2] == "60.00" && r.Filas[0].Celdas[3] == "3", "fila 1: " + string.Join("|", r.Filas[0].Celdas));
        Ok(r.Filas[1].Detalle && r.Filas[1].Celdas[2] == "10.00" && r.Filas[1].Celdas[1] == "", "detalle 1");
        Ok(r.Filas[4].Celdas[1] == "M-2" && r.Filas[4].Celdas[2] == "5.50" && !r.Filas[4].Detalle, "fila 2 sin detalle (1 elemento)");
        Ok(r.Filas[0].Numeros[2] == 60, "valor numérico para Excel");
        Ok(r.FilasPrincipales == 2 && r.Objetos == 6, "conteos");

        // Procesos
        var c = new Columna { Proceso = Proceso.Promedio };
        var items = new List<Item> { It("", 2, 0, 0), It("", 4, 0, 0) };
        Ok(Armado.Procesar(c, items, false, out _) == "3", "promedio");
        c.Proceso = Proceso.Maximo; Ok(Armado.Procesar(c, items, false, out _) == "4", "máximo");
        c.Proceso = Proceso.Minimo; c.Factor = 0.5; Ok(Armado.Procesar(c, items, false, out _) == "1", "mínimo con factor");
        var tx = new List<Item> { It("A", null, 0, 0), It("b", null, 0, 0), It("a", null, 0, 0) };
        var cu = new Columna { Proceso = Proceso.Unicos, Separador = "; " };
        Ok(Armado.Procesar(cu, tx, false, out _) == "A; b", "únicos sin distinguir mayúsculas");
        cu.Proceso = Proceso.ConteoUnicos; Ok(Armado.Procesar(cu, tx, false, out _) == "2", "conteo de únicos");
        var cs = new Columna { Proceso = Proceso.Suma, Sufijo = " m" };
        Ok(Armado.Procesar(cs, new List<Item> { It("L=1,5", null, 0, 0), It("2.5 m", null, 0, 0) }, false, out _) == "4 m", "suma de números en textos con sufijo");
        var cl = new Columna { Proceso = Proceso.Conteo }; Ok(Armado.Procesar(cl, new List<Item>(), false, out _) == "0", "conteo vacío = 0");

        // ---- Conjunto: una fila por polilínea guía, textos dentro
        var q1 = new[] { 0.0, 0, 10, 0, 10, 10, 0, 10 };
        var q2 = new[] { 20.0, 0, 30, 0, 30, 10, 20, 10 };
        var pc = new Plantilla
        {
            Modo = ModoIngreso.Conjunto, Salida = new OpcionesSalida { ColumnaLote = false, OrdenarPorGuia = false },
            Columnas =
            {
                new Columna { Nombre = "Area", Guia = true, FilaPorElemento = true, Asociacion = Asociacion.Dentro, Proceso = Proceso.Primero },
                new Columna { Nombre = "Texto", Proceso = Proceso.Lista, Separador = "/", Orden = OrdenElementos.Y }
            }
        };
        var lc = new LoteDatos(1, 2);
        lc.PorColumna[0].Add(It("", 100, 5, 5, "p1", q1));
        lc.PorColumna[0].Add(It("", 100, 25, 5, "p2", q2));
        lc.PorColumna[1].AddRange(new[] { It("B", null, 5, 2), It("A", null, 5, 8), It("C", null, 25, 5), It("fuera", null, 50, 50) });
        var rc = Armado.Construir(pc, new[] { lc });
        Ok(rc.Filas.Count == 2 && rc.Filas[0].Celdas[1] == "A/B" && rc.Filas[1].Celdas[1] == "C", "asociación Dentro: " + string.Join(" ; ", rc.Filas.Select(f => string.Join("|", f.Celdas))));
        Ok(rc.Avisos.Any(a => a.Contains("1 elemento")), "aviso de elemento sin asociar");
        pc.Columnas[0].Asociacion = Asociacion.MasCercano;
        var rm = Armado.Construir(pc, new[] { lc });
        Ok(rm.Filas[1].Celdas[1].Contains("fuera"), "más cercano asigna todo");
        // mismo objeto en dos columnas va con su guía
        var ps = new Plantilla { Salida = new OpcionesSalida { ColumnaLote = false },
            Columnas = { new Columna { Nombre = "B", Guia = true, FilaPorElemento = true, Proceso = Proceso.Primero }, new Columna { Nombre = "X", Proceso = Proceso.Primero } } };
        var ls = new LoteDatos(1, 2);
        ls.PorColumna[0].AddRange(new[] { It("b1", null, 0, 0, 1), It("b2", null, 1, 0, 2) });
        ls.PorColumna[1].AddRange(new[] { It("", 1, 0.9, 0, 1), It("", 2, 0.1, 0, 2) });
        var rs = Armado.Construir(ps, new[] { ls });
        Ok(rs.Filas[0].Celdas[1] == "1" && rs.Filas[1].Celdas[1] == "2", "el mismo objeto se asocia a sí mismo");
        // ordenar por guía
        ps.Salida.OrdenarPorGuia = true;
        ls.PorColumna[0][0].Texto = "M-10"; ls.PorColumna[0][1].Texto = "M-9";
        var ro = Armado.Construir(ps, new[] { ls });
        Ok(ro.Filas[0].Celdas[0] == "M-9" && ro.Filas[0].Grupo == 1, "ordenar por guía");

        // ---- Salida
        Ok(Salida.Campo("a;b", ";") == "\"a;b\"" && Salida.Campo("di\"jo", ",") == "\"di\"\"jo\"", "comillas CSV");
        Ok(Salida.Ref(0, 1) == "A1" && Salida.Ref(26, 3) == "AA3", "referencias de celda");
        var ruta = Salida.Ruta("{DWGDIR}\\{DWG}_{PLANTILLA}", @"C:\obra\plano 1.dwg", "Muros/1", "XLSX", new DateTime(2026, 12, 11));
        Ok(ruta == @"C:\obra\plano 1_Muros_1.xlsx", "ruta con variables: " + ruta);
        var dir = Path.Combine(Path.GetTempPath(), "exd_pruebas_" + Guid.NewGuid().ToString("N").Substring(0, 6));
        Directory.CreateDirectory(dir);
        try
        {
            var av = new List<string>();
            var csv = Salida.Escribir(r, new OpcionesSalida { Formato = "CSV" }, Path.Combine(dir, "a.csv"), av);
            var lineas = File.ReadAllLines(csv);
            Ok(lineas.Length == 6 && lineas[0] == "Lote;Nombre;Area;N" && lineas[1] == "1;M-1;60.00;3", "CSV: " + string.Join(" / ", lineas.Take(2)));
            Salida.Escribir(r, new OpcionesSalida { Formato = "CSV", Agregar = true }, csv, av);
            Ok(File.ReadAllLines(csv).Length == 11, "agregar sin repetir encabezado");
            var xlsx = Salida.Escribir(r, new OpcionesSalida { Formato = "XLSX" }, Path.Combine(dir, "a.xlsx"), av);
            using (var z = ZipFile.OpenRead(xlsx))
            {
                var hoja = new StreamReader(z.GetEntry("xl/worksheets/sheet1.xml").Open()).ReadToEnd();
                Ok(hoja.Contains("<v>60</v>") && hoja.Contains("M-1") && hoja.Contains("outlineLevel"), "XLSX con número, texto y detalle");
                Ok(z.GetEntry("[Content_Types].xml") != null && z.GetEntry("xl/styles.xml") != null, "XLSX partes");
                System.Xml.Linq.XDocument.Parse(hoja);   // XML bien formado
            }
            // archivo abierto (bloqueado) → se guarda con otro nombre
            using (new FileStream(xlsx, FileMode.Open, FileAccess.Read, FileShare.None))
            {
                var otro = Salida.Escribir(r, new OpcionesSalida { Formato = "XLSX" }, xlsx, av);
                Ok(otro != xlsx && File.Exists(otro), "archivo bloqueado → otro nombre");
            }
            var json = File.ReadAllText(Salida.Escribir(r, new OpcionesSalida { Formato = "JSON" }, Path.Combine(dir, "a.json"), av));
            var doc = JsonDocument.Parse(json);
            Ok(doc.RootElement.GetProperty("filas").GetArrayLength() == 2 && doc.RootElement.GetProperty("filas")[0].GetProperty("Detalle").GetArrayLength() == 3, "JSON con detalle anidado");
        }
        finally { try { Directory.Delete(dir, true); } catch { } }

        // ---- Plantillas: ida y vuelta en JSON, ejemplos válidos
        foreach (var e in Estado.Ejemplos())
        {
            var j = e.ToJson();
            var b = Plantilla.FromJson(j);
            Ok(b.ToJson() == j, "ida y vuelta " + e.Nombre);
            Ok(j.Contains("\"Proceso\": \"") && !j.Contains("\\u00"), "enums como texto y tildes legibles");
            Ok(b.Columnas.Count > 0 && b.Columnas.Count(x => x.Guia) <= 1, "ejemplo con una sola guía " + e.Nombre);
        }
        var vieja = Plantilla.FromJson("{ \"Nombre\": \"x\", \"Columnas\": [ { \"Nombre\": \"a\" } ], }");
        Ok(vieja.Columnas[0].Reglas != null && vieja.Salida != null && vieja.Acciones != null, "plantilla incompleta se completa");

        // ---- Interfaz WPF: XAML válido en tema oscuro y claro + todos los controles presentes
        foreach (var oscuro in new[] { true, false })
        {
            var host = new System.Windows.Controls.UserControl();
            VentanaXaml.AplicarRecursos(host.Resources, oscuro);
            FrameworkElement raiz = null;
            try { raiz = (FrameworkElement)XamlReader.Parse(VentanaXaml.Construir()); }
            catch (Exception ex) { Ok(false, "XAML (" + (oscuro ? "oscuro" : "claro") + "): " + ex.Message + " -> " + ex.InnerException?.Message); continue; }
            host.Content = raiz;
            string[] nombres = {
                "cboPlantilla", "btnGuardar", "btnNueva", "btnMenu", "lblMod", "rbLotes", "rbConjunto",
                "navPlantilla", "navColumnas", "navSalida", "navAcciones", "navLisp", "lblEstado",
                "secPlantilla", "secColumnas", "secSalida", "secAcciones", "secLisp",
                "txtDesc", "lblModo", "btnPlDuplicar", "btnPlRenombrar", "btnPlGuardarComo", "btnPlAbrir", "btnPlEliminar", "btnPlCarpeta", "btnPlEjemplos",
                "gCols", "btnColObjeto", "btnColVacia", "btnColDup", "btnColQuitar", "btnColSubir", "btnColBajar",
                "panelDetalle", "lblColSel", "subObjetos", "subDato", "subVarios", "pagObjetos", "pagDato", "pagVarios",
                "btnReglaMas", "btnReglaObj", "btnReglaQuitar", "rbTodas", "rbAlguna", "gReglas",
                "cboProp", "btnMenuProp", "btnLeerObj", "lblAyudaProp", "txtFactor", "txtDecimales", "txtPrefijo", "txtSufijo",
                "cboProceso", "txtSep", "lblAyudaProceso", "cboOrden", "chkDesplegar", "chkGuia", "chkPorElemento", "cboAsoc",
                "cboFormato", "cboSepSalida", "txtAltura", "txtRuta", "btnRuta",
                "chkVista", "chkEncab", "chkLote", "chkComa", "chkOrdenGuia", "chkAgregar", "chkAbrir", "chkResaltar", "chkSeleccion",
                "chkAplicarAcc", "btnAccMas", "btnAccQuitar", "btnAccSubir", "btnAccBajar", "gAcc", "lblAyudaAcc",
                "btnLispAgregar", "btnLispQuitar", "btnLispCargar", "btnLispEjemplos", "btnLispGuia", "lstLisp",
                "gPreview", "lblPreviewInfo", "btnPrevActualizar", "btnPrevCopiar", "btnPrevLimpiar",
                "btnExportar", "btnProbar", "btnUltimo", "btnDiag", "btnAyuda", "lblPaso"
            };
            bool todos = true;
            foreach (var n in nombres) if (raiz.FindName(n) == null) { todos = false; Ok(false, "falta control " + n); }
            Ok(todos, "XAML controles completos (" + (oscuro ? "oscuro" : "claro") + ")");
        }

        Console.WriteLine($"Pruebas: {total - fallos}/{total} correctas");
        return fallos == 0 ? 0 : 1;
    }
}
