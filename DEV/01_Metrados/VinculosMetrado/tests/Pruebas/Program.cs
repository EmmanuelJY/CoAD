// Pruebas fuera de AutoCAD: lectura del Excel, análisis de partidas, números en fórmulas, catálogo, motor de propuesta, JSON y paleta.
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using VinculosMetrado;

static class Program
{
    static int fallos, total;
    static void Ok(bool c, string n) { total++; if (!c) { fallos++; Console.WriteLine("FALLO: " + n); } }
    static bool Cerca(double a, double b) => Math.Abs(a - b) < 1e-9;

    [STAThread]
    static int Main(string[] args)
    {
        // Con --excel <ruta> solo muestra lo que el plugin lee de un libro real (no se versiona ningún Excel de proyecto).
        int ie = Array.IndexOf(args, "--excel");
        if (ie >= 0 && ie + 1 < args.Length) return Volcar(args[ie + 1], ie + 2 < args.Length ? args[ie + 2] : null);

        PruebasLiterales();
        PruebasExcelYAnalisis();
        PruebasCatalogoYMotor();
        PruebasJsonYReubicar();
        PruebasObjetosYFormato();
        PruebasRevisiones();
        PruebasReporteSecciones();
        Console.WriteLine($"{total - fallos}/{total} pruebas correctas");
        return fallos == 0 ? 0 : 1;
    }

    static void PruebasRevisiones()
    {
        var rot = "222+340.00   CONFORME   210.A  L=4.29 m";
        Ok(EstadoSeccion.EsRotulo(rot, "222+340.00") && !EstadoSeccion.EsRotulo(rot, "222+340.0") && !EstadoSeccion.EsRotulo("501.E 62.96 m3 CONFORME", "ALC-1"), "rótulo principal de la sección");
        Ok(!EstadoSeccion.EsRotulo("ALC-10  REVISAR", "ALC-1") && EstadoSeccion.EsRotulo("ALC-1  REVISAR", "ALC-1"), "ALC-1 no es ALC-10");
        Ok(EstadoSeccion.CambiarRotulo(rot, "ERROR") == "222+340.00   ERROR   210.A  L=4.29 m", "cambia solo el estado del rótulo");
        Ok(EstadoSeccion.Todos.All(e => EstadoSeccion.DeCapa(EstadoSeccion.Capa(e)) == e) && EstadoSeccion.DeCapa("0") == "", "estado y capa");
        Ok(MarcaSeccion.Clave("MPF", "222+340.00") == "MPF_222_2B_340_2E_00" && MarcaSeccion.Clave("MPF", "1+2") != MarcaSeccion.Clave("MPF", "1_2"), "clave del diccionario");

        var t0 = new DateTime(2026, 12, 24, 9, 0, 0);
        var m = new MarcaSeccion { App = "MPF", Id = "1+000.00" };
        m.Marcar("Conforme", "ok\n  visto", "ERROR", t0);
        Ok(m.Estado == "CONFORME" && m.Calculado == "ERROR" && m.Pendiente && m.Comentario == "ok visto", "marca nueva");
        m.Atender("Pasada al Excel", t0.AddHours(1));
        Ok(!m.Pendiente && m.Atendida > m.Fecha, "marca atendida");
        m.Marcar("Revisar", null, "CONFORME", t0.AddHours(2));
        Ok(m.Pendiente && m.Estado == "REVISAR" && m.Calculado == "ERROR" && m.Comentario == "ok visto" && m.Respuesta == "", "segunda marca conserva el estado calculado");
        Ok(SeccionLeida.Fecha(t0.ToOADate()) != SeccionLeida.Fecha(t0.AddMilliseconds(40).ToOADate()) && SeccionLeida.Fecha(t0.ToOADate()) == "2026-12-24 09:00:00.000", "dos marcas en el mismo minuto se distinguen");
        m.Marcar(null, "", "REVISAR", t0);
        Ok(m.Estado == "REVISAR" && m.Comentario == "", "solo comentario no cambia el estado");

        SeccionLeida S(string id, string est, string rotulo, double l, MarcaSeccion ma = null) => new SeccionLeida { App = "MPF", Id = id, Estado = est, Rotulo = rotulo, Longitud = l, Recuadro = "A1", Marca = ma };
        var todas = new List<SeccionLeida> { S("1+000.00", "REVISAR", "REVISAR", 5, m), S("1+020.00", "ERROR", "ERROR", 0), S("1+040.00", "CONFORME", "CONFORME", 5), S("1+060.00", "CONFORME", "ERROR", 5) };
        Ok(todas[3].Aviso.Contains("rótulo") && todas[0].Aviso == "" && todas[2].Aviso == "", "aviso de recuadro cambiado a mano");
        Ok(string.Join(",", Revisiones.Filtrar(todas, "Por revisar", "").Select(s => s.Id)) == "1+020.00,1+060.00", "vista Por revisar");
        Ok(Revisiones.Filtrar(todas, "Pendientes", "").Count == 1 && Revisiones.Filtrar(todas, "Todas", "1+04").Count == 1, "vista Pendientes y búsqueda");
        var sm = new MarcaSeccion(); sm.Marcar("CONFORME", null, "ERROR", t0);
        Ok(S("x", "CONFORME", "CONFORME", 0, sm).Aviso.Contains("sin longitud"), "CONFORME sin medida");
        var na = EstadoSeccion.CambiarRotulo(rot, "NO APLICA");
        Ok(EstadoSeccion.Normalizar("Noaplica") == "NO APLICA" && EstadoSeccion.EnRotulo(na) == "NO APLICA" && EstadoSeccion.CambiarRotulo(na, "CONFORME") == rot && EstadoSeccion.Capa("NO APLICA") == "95-EMET-NA", "estado NO APLICA");
        Ok(S("x", "NO APLICA", "NO APLICA", 5).Aviso.Contains("con longitud") && S("x", "NO APLICA", "NO APLICA", 0).Aviso == "" && Revisiones.Filtrar(new[] { S("x", "NO APLICA", "NO APLICA", 0) }, "Por revisar", "").Count == 0, "NO APLICA no queda por revisar");
        var lp = new[] { "99+900.00", "100+000.00", "100+020.00" }.Select(i => S(i, "REVISAR", "REVISAR", 5)).ToList();
        Ok(Revisiones.Siguiente(lp, "100+000.00") == 2 && Revisiones.Siguiente(lp, "99+950.00") == 1 && Revisiones.Siguiente(lp, "100+020.00") == -1, "siguiente sección desde la marcada, esté o no en la lista");
        Ok(Revisiones.Comparar("ALC-2", "ALC-10") < 0 && Revisiones.Comparar("99+900.00", "100+000.00") < 0, "orden natural");
        todas[0].Marca.Comentario = "a; \"b\"";
        var inf = Revisiones.Informe(todas, "x.dwg");
        Ok(inf.Split('\n').Length == 4 && inf.Contains("\"a; \"\"b\"\"\""), "informe de marcas");
    }

    static void PruebasReporteSecciones()
    {
        // corredor y archivo
        Ok(ReporteSecciones.Coincide("CORR-1", @"C:\x\CORR-1_MTR.dwg") == 4 && ReporteSecciones.Coincide("CORR-1", "CORR-15_MTR.dwg") == 0 && ReporteSecciones.Coincide("CORR-1", "CORR-1-2.dwg") == 0 && ReporteSecciones.Coincide("CORR-1", "P01 CORR-1 rev2.dwg") == 1, "CORR-1 no es CORR-15 ni CORR-1-2");
        var dibs = new[] { "C:/a/CORR-1.dwg", "C:/a/CORR-1_MTR.dwg", "C:/a/CORR-15_MTR.dwg", "C:/a/otro.dwg" };
        var u = ReporteSecciones.Unir(new[] { "CORR-1", "CORR-15", "CORR-2" }, dibs, new Dictionary<string, string> { ["CORR-2"] = "C:/a/otro.dwg" });
        Ok(u["CORR-1"].EndsWith("1_MTR.dwg") && u["CORR-15"].EndsWith("15_MTR.dwg") && u["CORR-2"].EndsWith("otro.dwg"), "dibujo de cada corredor");
        Ok(ReporteSecciones.Unir(new[] { "CORR-1" }, new[] { "a/CORR-1_MTR.dwg", "b/CORR-1_MTR.dwg" }, null).Count == 0, "dos dibujos iguales: decide el usuario");
        Ok(ReporteSecciones.Unir(new[] { "" }, new[] { "x.dwg" }, null).Count == 1 && ReporteSecciones.Unir(new[] { "CORR-1" }, new[] { "x.dwg" }, null).Count == 0, "sin corredor, el único dibujo");

        // progresivas
        Ok(ReporteSecciones.Clave("181+400") == ReporteSecciones.Clave(" 181 + 400.00") && ReporteSecciones.Clave("181+400.5") != ReporteSecciones.Clave("181+400") && ReporteSecciones.Clave("ALC-1") != ReporteSecciones.Clave("ALC-10"), "clave de la progresiva");
        Ok(ReporteSecciones.Texto(181400.0) == "181+400.00" && ReporteSecciones.Texto(5.5) == "0+005.50", "progresiva escrita como número");

        // columnas por título, en cualquier orden
        var hoja = new object[,]
        {
            { "Reporte", null, null, null, null, null },
            { "Corredor", "Progresiva", "Motivo del estado", "ESTADO", "Longitud 210.A\n(m)", "Área del tramo (m²)" },
            { "CORR-1", "1+000.00", null, "CONFORME", 10.0, null },
            { "CORR-1", "1+010.00", "x", "REVISAR", 11.0, 105.0 },
            { "CORR-1", "1+020.00", "x", "ERROR", null, null },
            { "CORR-1", "1+030.00", null, "CONFORME", 12.0, 230.0 },
            { "CORR-1", "1+040.00", "x", "REVISAR", 10.0, 110.0 },
            { "CORR-1", "1+050.00", "x", "REVISAR", 10.0, 100.0 },
            { "CORR-1", "1+050.00", "x", "REVISAR", 10.0, 100.0 },
            { "CORR-2", "1+010.00", "x", "REVISAR", 9.0, 90.0 },
        };
        var col = ColumnasSecciones.Buscar((f, k) => hoja[f - 1, k - 1], 10, 6);
        Ok(col != null && col.Titulos == 2 && col.Corredor == 1 && col.Seccion == 2 && col.Estado == 4 && col.Longitud == 5 && col.Area == 6 && col.Calculado == 0 && col.Ultima == 6, "columnas por título");
        Ok(ColumnasSecciones.Buscar((f, k) => f == 1 ? "Tema" : null, 3, 3) == null, "otra hoja no es un reporte de secciones");
        var filas = Enumerable.Range(3, 8).Select(f => FilaSeccion.De(col, f, k => k == 0 ? null : hoja[f - 1, k - 1])).ToList();
        Ok(filas.Count == 8 && filas[0].Fila == 3 && filas[2].SinMedida && filas[1].Area == 105, "lectura de filas");

        SeccionDibujo M(string id, string est, string usuario, double? l, string coment = "", bool pend = true, string fecha = "2026-12-24 09:00:00.000") =>
            new SeccionDibujo { App = "MPF", Seccion = id, Estado = usuario.Length > 0 ? usuario : est, Calculado = est, Usuario = usuario, Longitud = l, Comentario = coment, Pendiente = pend, Fecha = fecha };
        PlanSecciones P(params SeccionDibujo[] s) => ReporteSecciones.Comparar(filas, new[] { new LecturaDibujo { Dibujo = "CORR-1_MTR.dwg", Corredor = "CORR-1", Secciones = s.ToList() } });
        var p1 = P(M("1+010.00", "REVISAR", "CONFORME", 11.0));
        Ok(p1.Cambios.Count == 1 && p1.Cambios[0].Fila == 4 && p1.Cambios[0].Tipo == CambioSeccion.Pasar && p1.Cambios[0].Despues == "CONFORME", "solo cambia el estado, en su corredor");
        // dos partidas en el mismo dibujo
        var db = M("1+010.00", "REVISAR", "ERROR", 11.0); db.App = "MDB";
        var dos = new[] { new LecturaDibujo { Dibujo = "CORR-1_MTR.dwg", Corredor = "CORR-1", Secciones = { M("1+010.00", "REVISAR", "CONFORME", 11.0), db } } };
        Ok(ReporteSecciones.Comparar(filas, dos, "MPF").Cambios.Single().Despues == "CONFORME" && ReporteSecciones.Comparar(filas, dos, "MDB").Cambios.Single().Despues == "ERROR", "cada reporte toma las marcas de su partida");
        bool pide = false; try { ReporteSecciones.Comparar(filas, dos); } catch (InvalidOperationException) { pide = true; }
        Ok(pide && col.App == "MPF" && Rutina.EnTexto("longitud 201.b, sin via existente (m)") == "MDB" && Rutina.EnTexto("Longitud (m)") == "", "partida del título de la longitud");
        Ok(EstadoSeccion.Capa("REVISAR", "MDB") == "95-EMET-REV-201B" && EstadoSeccion.DeCapa("95-EMET-REV-201B") == "REVISAR" && EstadoSeccion.Capa("REVISAR", "MPF") == "95-EMET-REV" && EstadoSeccion.DeCapa("95-EMET-REVX") == "", "capas de la 201.B");
        Ok(Revisiones.Filtrar(new[] { new SeccionLeida { App = "MDB", Id = "1+000.00", Estado = "REVISAR", Longitud = 5, Recuadro = "A", Motivo = "No se distingue la vía existente" } }, "Por revisar", "via existente").Count == 1, "filtro por el texto del motivo");
        // revisiones declaradas en el dibujo: nombre siempre, partida solo si la hay
        Ok(Rutina.De("MPF").Titulo == "Perfilado · 210.A" && Rutina.De("PMA").Titulo == "Alcantarillas" && Rutina.De("XYZ").Titulo == "Sin nombre (XYZ)", "título de la revisión");
        Rutina.Registrar(new[] { new Rutina { App = "MHS", Nombre = "Muros secciones", Sufijo = "-MURSEC" }, new Rutina { App = "MHP", Nombre = "Muros perfil", Sufijo = "-MURPERF" }, new Rutina { App = "MCO", Sufijo = "-202" }, new Rutina { App = "MPF", Nombre = "Otro", Sufijo = "-X" } });
        Ok(Rutina.Todas.Length == 8 && Rutina.De("MPF").Titulo == "Perfilado · 210.A" && EstadoSeccion.Capa("REVISAR", "MPF") == "95-EMET-REV", "un dibujo no cambia las revisiones fijas");
        Ok(EstadoSeccion.Capa("ERROR", "MHS") == "95-EMET-ERR-MURSEC" && EstadoSeccion.DeCapa("95-EMET-NA-MURPERF") == "NO APLICA" && EstadoSeccion.SufijoDeCapa("95-EMET-REV-202") == "-202" && EstadoSeccion.SufijoDeCapa("95-EMET-REV") == "" && EstadoSeccion.SufijoDeCapa("00-MTR") == "", "capas de una revisión nueva");
        Rutina.Registrar(new[] { new Rutina { App = "MCO", Nombre = "Corte", Partida = "202", Sufijo = "-202" } });
        Rutina.Registrar(new[] { new Rutina { App = "MCO", Sufijo = "-202B" } });
        Ok(Rutina.Todas.Length == 8 && Rutina.De("MCO").Titulo == "Corte · 202" && Rutina.De("MCO").Sufijo == "-202B", "se actualiza sin repetirla ni perder el nombre");
        var cl = Rutina.Claves(new[] { "MPF", "MHS", "MHP", "PMA", "XYZ" });
        Ok(cl["MPF"] == "Perfilado210A" && cl["MHS"] == "MurosSecciones" && cl["MHP"] == "MurosPerfil" && cl["PMA"] == "Alcantarillas" && cl["XYZ"] == "XYZ", "palabras clave de la línea de comandos");
        Rutina.Registrar(new[] { new Rutina { App = "MH2", Nombre = "Muros - secciones" } });
        Ok(Rutina.Claves(new[] { "MHS", "MH2" }).Values.Distinct(StringComparer.OrdinalIgnoreCase).Count() == 2, "dos revisiones con el mismo nombre no comparten palabra clave");
        Ok(Rutina.EnTexto("Longitud 201.B (m)") == "MDB" && Rutina.EnTexto("Alcantarillas") == "" && Rutina.EnTexto("Longitud 2026") == "" && Rutina.EnTexto("Longitud 1202 m") == "", "revisiones sin partida en el título de la hoja");
        Ok(EstadoSeccion.EsRotulo("MU01 180+370.00 (2) REVISAR", "MU01 180+370.00 (2)") && EstadoSeccion.EsRotulo("MU01 REVISAR", "MU01") && Revisiones.Comparar("MU02 180+000.00", "MU10 180+000.00") < 0, "secciones de muros");
        Ok(new SeccionLeida { App = "MHS", Id = "MU01 180+370.00", Estado = "CONFORME", Rotulo = "CONFORME", Recuadro = "A", Recuadros = 1 }.Aviso == "", "una revisión sin medida no avisa por la longitud");
        // 202 y 205.A: medidas por área, la partida está en el título del área y no se pide una longitud
        var t202 = new[] { "Corredor", "Progresiva", "Área 202 usada (m2)", "Estado" }; var t205 = new[] { "Corredor", "Progresiva", "Área 205.A usada (m2)", "Estado" };
        var c202 = ColumnasSecciones.Buscar((f, k) => f == 1 ? t202[k - 1] : null, 3, 4);
        Ok(c202 != null && c202.App == "MEX" && c202.Longitud == 0 && ColumnasSecciones.Buscar((f, k) => f == 1 ? t205[k - 1] : null, 3, 4).App == "MTE", "partida del título del área");
        var f202 = new[] { new FilaSeccion { Fila = 2, Corredor = "CORR-1", Seccion = "IN-04 0+020.00", Estado = "REVISAR" } };
        SeccionDibujo S202(string app, string usuario) { var x = M("IN-04 0+020.00", "REVISAR", usuario, null); x.App = app; return x; }
        var p202 = ReporteSecciones.Comparar(f202, new[] { new LecturaDibujo { Dibujo = "a.dwg", Corredor = "CORR-1", Secciones = { S202("MEX", "CONFORME"), S202("MTE", "ERROR") } } }, "MEX");
        Ok(p202.Cambios.Single().Despues == "CONFORME" && p202.Cambios[0].Tipo == CambioSeccion.Pasar, "202 conforme pasa sin pedir longitud");
        var ar = ReporteSecciones.Areas(filas, p1.Cambios);
        Ok(ar["CONFORME"][0] == 230 && ar["CONFORME"][1] == 335 && ar["REVISAR"][0] - ar["REVISAR"][1] == 105, "área por estado antes y después");
        Ok(P(M("1+010.00", "REVISAR", "CONFORME", 11.0, "ver borde")).Cambios[0].Tipo == CambioSeccion.Atender, "con comentario hay que leerlo");
        Ok(P(M("1+010.00", "REVISAR", "CONFORME", 11.5)).Cambios[0].Tipo == CambioSeccion.Medir, "trazo editado: volver a medir");
        Ok(P(M("1+020.00", "ERROR", "CONFORME", 0)).Cambios[0].Motivo.Contains("sin longitud"), "CONFORME sin medida");
        filas[2].Longitud = 0;
        Ok(P(M("1+020.00", "REVISAR", "CONFORME", 0)).Cambios[0].Tipo == CambioSeccion.Pasar, "un 0 medido sí es una medida");
        filas[2].Longitud = null;
        Ok(P(M("1+040.00", "REVISAR", "NO APLICA", 10)).Cambios[0].Tipo == CambioSeccion.Medir, "NO APLICA con medida");
        Ok(P(M("1+050.00", "REVISAR", "CONFORME", 10), M("9+000.00", "REVISAR", "CONFORME", 10)).SinFila.Count == 2, "fila repetida o inexistente no se toca");
        Ok(P(M("1+010.00", "REVISAR", "CONFORME", 11.0, "", false)).Cambios.Count == 1, "atendida que el Excel no tiene vuelve a salir");
        Ok(P(M("1+000.00", "CONFORME", "CONFORME", 10.0, "", false)).Cambios.Count == 0, "atendida y ya en el Excel no sale");
        var sinMarca = P(M("1+000.00", "CONFORME", "", 10.5, "", false, ""), M("1+030.00", "CONFORME", "", 12.0, "", false, ""));
        Ok(sinMarca.Cambios.Count == 0 && sinMarca.TrazoDistinto.Count == 1, "trazo distinto sin marca");
        filas[1].Marcada = true; filas[1].Calculado = "REVISAR"; filas[1].Estado = "CONFORME";
        var q = P(M("1+010.00", "REVISAR", "", 11.0, "", false, ""));
        Ok(q.Cambios.Count == 1 && q.Cambios[0].Tipo == CambioSeccion.Quitada && q.Cambios[0].Despues == "REVISAR", "marca quitada en el dibujo");
        var av = ReporteSecciones.Avance(filas, u);
        Ok(av.Count == 2 && av[0].Corredor == "CORR-1" && av[0].Total == 7 && av[0].PorRevisar == 5 && av[0].Revisadas == 1 && av[0].Porcentaje == 20 && av[0].Dibujo.Length > 0, "avance por corredor");
        filas[1].Atendido = "Por atender";
        Ok(ReporteSecciones.Avance(filas, null)[0].Revisadas == 0 && ReporteSecciones.Avance(filas, null)[0].PorAtender == 1, "por atender no cuenta como revisada");
        Ok(ReporteSecciones.Buscar(filas, null, "1+010.00") == null && ReporteSecciones.Buscar(filas, "corr-2", "1+010")?.Fila == 10, "progresiva repetida en dos corredores");
    }

    static void PruebasObjetosYFormato()
    {
        // objetos por clase DXF y filtro por propiedad
        Candidato C(string h, string clase, string tipo, double x, params (string k, string v)[] p)
        {
            var c = new Candidato { Handle = h, Clase = clase, Tipo = tipo, Capa = "COTAS", X = x, Propiedades = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase) };
            foreach (var (k, v) in p) c.Propiedades[k] = v;
            return c;
        }
        var todos = new List<Candidato>
        {
            C("1", "DIMENSION", "Cota", 0, ("Medicion", "10"), ("TipoCota", "Rotated")),
            C("2", "DIMENSION", "Cota", 5, ("Medicion", "5"), ("TipoCota", "Rotated")),
            C("3", "DIMENSION", "Cota", 9, ("Medicion", "11.18"), ("TipoCota", "Aligned")),
            C("4", "MULTILEADER", "Directriz", 20, ("Texto", "H=4.25"), ("Valor", "4.25")),
            C("5", "INSERT", "Bloque", 30, ("TIPO", "ZAPATA"), ("LARGO", "2.5")),
            C("6", "INSERT", "Bloque", 40, ("TIPO", "PILOTE"), ("LARGO", "12")),
        };
        var r = new Regla { Objetos = new List<string> { "DIMENSION" }, Filtro = "TipoCota=Rotated", Medida = Medida.Propiedad, Propiedad = "Medicion" };
        var e = Motor.Evaluar(r, todos, new Config());
        Ok(e.Objetos.Count == 2 && Cerca(e.Valor ?? 0, 15), "objetos DIMENSION + filtro TipoCota = 15");
        r = new Regla { Objetos = new List<string> { "MULTILEADER" }, Medida = Medida.Propiedad, Propiedad = "Valor" };
        Ok(Cerca(Motor.Evaluar(r, todos, new Config()).Valor ?? 0, 4.25), "MULTILEADER valor 4.25");
        r = new Regla { Objetos = new List<string> { "INSERT" }, Filtro = "TIPO=ZAP*; LARGO>1", Medida = Medida.Propiedad, Propiedad = "largo" };
        Ok(Cerca(Motor.Evaluar(r, todos, new Config()).Valor ?? 0, 2.5), "INSERT filtro por atributo y número");
        r = new Regla { Objetos = new List<string> { "INSERT", "MULTILEADER" }, Filtro = "TIPO!=ZAP*", Medida = Medida.Conteo };
        Ok(Motor.Evaluar(r, todos, new Config()).Objetos.Count == 2, "filtro != incluye objetos sin la propiedad");
        bool error = false;
        try { FiltroPropiedades.Compilar("LARGO>abc"); } catch (FormatException) { error = true; }
        Ok(error, "filtro numérico no válido avisa");
        Ok(new Regla { Objetos = new List<string> { "DIMENSION" }, Filtro = "TipoCota=Rotated" }.Resumen().Contains("DIMENSION"), "resumen con objetos");
        var rj = Proyecto.ReglaDeJson(Proyecto.ReglaAJson(new Regla { Objetos = new List<string> { "AECC_*" }, Filtro = "Name=EJE*" }));
        Ok(rj.Objetos.Count == 1 && rj.Filtro == "Name=EJE*", "objetos y filtro se guardan en el proyecto");

        // formato de número de Excel
        var cul = System.Globalization.CultureInfo.InvariantCulture;
        string M(double v, string f) => Estilos.Mostrar(new CeldaXl { Numero = v, Texto = v.ToString(cul) }, new EstiloXl { Formato = f }, cul);
        Ok(M(50.54, "0.00") == "50.54", "formato 0.00");
        Ok(M(758.1, "#,##0.00") == "758.10", "formato #,##0.00");
        Ok(M(1234.5, "#,##0.00") == "1,234.50", "formato miles");
        Ok(M(0.25, "0%") == "25%", "formato %");
        Ok(M(-3, "#,##0.00;(#,##0.00)") == "(3.00)", "formato negativo entre paréntesis");
        Ok(M(15, "General") == "15", "formato General");
        Ok(M(2.5, "0.00\" m\"") == "2.50 m", "formato con literal");
        Ok(M(0, "#,##0.00;-#,##0.00;\"-\"") == "-", "formato cero como guion");
    }
    static void PruebasLiterales()
    {
        var l = Analizador.Literales("=AVERAGE(7.36,6.94)");
        Ok(l != null && l.Count == 2 && Cerca(l[0], 7.36) && Cerca(l[1], 6.94), "AVERAGE con dos números");
        Ok(Analizador.Literales("=ROUND(PRODUCT(F31:L31),2)") == null, "fórmula con rango es cálculo");
        Ok(Analizador.Literales("=+AVERAGE(F53:F54)*H54") == null, "fórmula con referencias es cálculo");
        Ok(Analizador.Literales("='RES. PTE 05'!B15") == null, "referencia a otra hoja");
        l = Analizador.Literales("=ROUND(2.5*3.1,2)");
        Ok(l != null && l.Count == 2 && Cerca(l[1], 3.1), "ROUND omite los decimales");
        l = Analizador.Literales("=-2+AVERAGE(-1.5,3)");
        Ok(l != null && l.Count == 3 && Cerca(l[0], -2) && Cerca(l[1], -1.5), "negativos unarios");
        l = Analizador.Literales("=7.4-0.3");
        Ok(l != null && l.Count == 2 && Cerca(l[1], 0.3), "resta no es negativo");
        l = Analizador.Literales("=PROMEDIO(1;0,7)".Replace("0,7", "0.7"));
        Ok(l != null && l.Count == 2, "separador punto y coma");
        Ok(Analizador.Literales("=SUM(Datos)") == null, "nombre definido");
        // VMX-04: con referencias se saltan las celdas y quedan los números escritos
        l = Analizador.Literales("=18.89-0.05*2+2*C405", true);
        Ok(l != null && l.Count == 4 && Cerca(l[0], 18.89) && Cerca(l[1], 0.05) && Cerca(l[3], 2), "literales saltando una referencia");
        l = Analizador.Literales("=ROUNDUP((18.89-2*0.05)/K408,0)-1", true);
        Ok(l != null && l.Count == 4 && Cerca(l[0], 18.89) && Cerca(l[3], 1), "literales con ROUNDUP y referencia (sin el 0 de decimales)");
        l = Analizador.Literales("='RES. PTE 05'!B15*2.5+$A$1+SUM(F3:F9)+Hoja1!C2", true);
        Ok(l != null && l.Count == 1 && Cerca(l[0], 2.5), "literales con hoja, absolutas y rangos");
        l = Analizador.Literales("=1.5E-3*A1+2", true);
        Ok(l != null && l.Count == 2 && Cerca(l[0], 0.0015), "literal científico junto a una referencia");
        Ok(Analizador.Literales("=18.89-0.05*2+2*C405") == null, "sin el modo con referencias sigue siendo cálculo");
        Ok(Analizador.ReemplazarLiteral("=18.89-0.05*2+2*C405", 1, 19.2) == "=18.89-0.05*2+2*C405".Replace("18.89", "19.2"), "reemplazar literal sin tocar C405");
        Ok(Analizador.ReemplazarLiteral("=ROUNDUP((18.89-2*0.05)/K408,0)-1", 1, 19.2) == "=ROUNDUP((19.2-2*0.05)/K408,0)-1", "reemplazar literal sin tocar K408");
        Ok(Analizador.ReemplazarLiteral("=ROUND(2*2.5,2)+A2", 1, 3) == "=ROUND(3*2.5,2)+A2", "reemplazar el primer 2 y no el de decimales");
        Ok(Analizador.ReemplazarLiteral("=AVERAGE(7.36,6.94)", 2, 7.02) == "=AVERAGE(7.36,7.02)", "reemplazar literal en AVERAGE");
        Ok(Analizador.ReemplazarLiteral("=C405*2", 1, 3) == "=C405*3", "reemplazar no toca los dígitos de la referencia");
        Ok(Motor.NumeroEnTexto("L=7.36 m") == 7.36, "número en texto");
        Ok(Motor.NumeroEnTexto("{\\fArial|b0;ÁREA = 50,54 m2}") == 50.54, "número en MText con coma");
        Ok(Motor.NumeroEnTexto("sin número") == null, "texto sin número");
        Ok(Analizador.MedidaDeUnidad("m2") == Medida.Area && Analizador.MedidaDeUnidad("m3") == Medida.Volumen && Analizador.MedidaDeUnidad("m") == Medida.Longitud, "unidad → medida");
        Ok(Analizador.MedidaDeUnidad("", "N° VECES") == Medida.Conteo, "N° VECES es conteo");
        Ok(Analizador.HojaPorDefecto(new[] { "Separador", "RES. PTE 05", "M. PTE 05", "DATOS" }) == "M. PTE 05", "hoja por defecto");
    }

    // ---------------------------------------------------------------- libro sintético

    static byte[] LibroPrueba()
    {
        var sst = new List<string>();
        int S(string s) { int i = sst.IndexOf(s); if (i < 0) { sst.Add(s); i = sst.Count - 1; } return i; }
        var filasM = new StringBuilder();
        void Fila(int r, params string[] celdas) { filasM.Append("<row r=\"" + r + "\">" + string.Concat(celdas) + "</row>"); }
        string T(string rf, string s) => "<c r=\"" + rf + "\" t=\"s\"><v>" + S(s) + "</v></c>";
        string N(string rf, double v) => "<c r=\"" + rf + "\"><v>" + v.ToString(System.Globalization.CultureInfo.InvariantCulture) + "</v></c>";
        string F(string rf, string f, string v, bool texto = false) => "<c r=\"" + rf + "\"" + (texto ? " t=\"str\"" : "") + "><f>" + System.Security.SecurityElement.Escape(f) + "</f><v>" + v + "</v></c>";
        string FS(string rf, string v) => "<c r=\"" + rf + "\"><f t=\"shared\" si=\"0\"/><v>" + v + "</v></c>";

        Fila(10, T("A10", "1002 SUBESTRUCTURA"));
        Fila(12, F("A12", "'RES. PTE 05'!B19", "501.E", true), F("B12", "'RES. PTE 05'!C19", "EXCAVACIÓN NO CLASIFICADA PARA ESTRUCTURAS", true), F("M12", "L24", "95.5"));
        Fila(14, T("A14", "ELEMENTO"), T("F14", "AREA"), T("H14", "ANCHO"), T("I14", "VOLUMEN"), F("L14", "+A12", "501.E", true));
        Fila(15, T("L15", "PARTIDA"));
        Fila(16, T("F16", "(m2)"), T("H16", "(m)"), T("I16", "(m3)"), T("L16", "(m3)"));
        Fila(18, T("A18", "ESTRIBO IZQUIERDO"), F("L18", "SUM(I19:I19)", "50"));
        Fila(19, T("A19", "Eje del puente"), N("F19", 50.54), N("H19", 15), F("I19", "+AVERAGE(F18:F19)*H19", "758.1"));
        Fila(20, T("A20", "Estribos"), F("F20", "AVERAGE(7.36,6.94)", "7.15"), N("H20", 2));
        Fila(21, N("F21", 3.25), FS("I21", "1"));
        Fila(24, T("A24", "TOTAL"), F("L24", "SUM(L17:L23)", "95.5"));
        Fila(26, F("A26", "'RES. PTE 05'!B20", "205.B", true), T("B26", "MATERIAL DE CANTERA"));
        Fila(27, F("A27", "'RES. PTE 05'!B21", "502.A", true), T("B27", "RELLENOS PARA ESTRUCTURAS"));
        Fila(29, T("A29", "ELEMENTO"), T("F29", "N° VECES"), T("H29", "VOLUMEN"));
        Fila(30, T("H30", "(m3)"));
        Fila(31, T("A31", "Zapata"), N("F31", 2), N("H31", 12.5));
        Fila(33, T("A33", "TOTAL"));

        var filasR = new StringBuilder();
        filasR.Append("<row r=\"11\"><c r=\"B11\" t=\"s\"><v>" + S("ITEM") + "</v></c><c r=\"D11\" t=\"s\"><v>" + S("UND") + "</v></c></row>");
        filasR.Append("<row r=\"19\"><c r=\"D19\" t=\"s\"><v>" + S("m3") + "</v></c></row>");
        filasR.Append("<row r=\"20\"><c r=\"D20\" t=\"s\"><v>" + S("m3") + "</v></c></row>");
        filasR.Append("<row r=\"21\"><c r=\"D21\" t=\"s\"><v>" + S("m3") + "</v></c></row>");

        string Hoja(string filas) => "<?xml version=\"1.0\" encoding=\"UTF-8\"?><worksheet xmlns=\"http://schemas.openxmlformats.org/spreadsheetml/2006/main\"><sheetData>" + filas + "</sheetData></worksheet>";
        var ms = new MemoryStream();
        using (var z = new ZipArchive(ms, ZipArchiveMode.Create, true))
        {
            void E(string n, string c) { using (var w = new StreamWriter(z.CreateEntry(n).Open(), new UTF8Encoding(false))) w.Write(c); }
            E("xl/workbook.xml", "<?xml version=\"1.0\"?><workbook xmlns=\"http://schemas.openxmlformats.org/spreadsheetml/2006/main\" xmlns:r=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships\"><sheets><sheet name=\"RES. PTE 05\" sheetId=\"1\" r:id=\"rId1\"/><sheet name=\"M. PTE 05\" sheetId=\"2\" r:id=\"rId2\"/></sheets></workbook>");
            E("xl/_rels/workbook.xml.rels", "<?xml version=\"1.0\"?><Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\"><Relationship Id=\"rId1\" Target=\"worksheets/sheet1.xml\" Type=\"x\"/><Relationship Id=\"rId2\" Target=\"worksheets/sheet2.xml\" Type=\"x\"/></Relationships>");
            E("xl/worksheets/sheet1.xml", Hoja(filasR.ToString()));
            E("xl/worksheets/sheet2.xml", Hoja(filasM.ToString()));
            E("xl/sharedStrings.xml", "<?xml version=\"1.0\"?><sst xmlns=\"http://schemas.openxmlformats.org/spreadsheetml/2006/main\">" +
                string.Concat(sst.Select(s => "<si><t>" + System.Security.SecurityElement.Escape(s) + "</t></si>")) + "</sst>");
        }
        return ms.ToArray();
    }

    static List<PartidaXl> partidas;

    static void PruebasExcelYAnalisis()
    {
        var libro = LibroXl.Desde(LibroPrueba());
        Ok(libro.NombresHojas.SequenceEqual(new[] { "RES. PTE 05", "M. PTE 05" }), "hojas del libro");
        var h = libro.Hoja("m. pte 05");
        Ok(h != null && h.Nombre == "M. PTE 05", "hoja sin distinguir mayúsculas");
        Ok(h.Get(19, 6)?.Numero == 50.54, "número constante");
        Ok(h.Get(20, 6)?.Formula == "AVERAGE(7.36,6.94)" && h.Get(20, 6).Numero == 7.15, "fórmula y valor en caché (v después de f)");
        Ok(h.Get(21, 9)?.Compartida == true, "fórmula compartida");
        Ok(h.Texto(12, 2) == "EXCAVACIÓN NO CLASIFICADA PARA ESTRUCTURAS", "texto de fórmula con tilde");

        partidas = Analizador.Analizar(h, libro);
        Ok(partidas.Count == 2, "dos bloques de partida (" + partidas.Count + ")");
        var p = partidas[0];
        Ok(p.Codigo == "501.E" && p.Unidad == "m3" && p.FilaFin == 24, "partida 501.E con unidad del resumen");
        var claves = p.Datos.Select(d => d.Etiqueta).ToList();
        Ok(claves.SequenceEqual(new[] { "F19", "H19", "F20.1", "F20.2", "H20", "F21" }), "datos de la partida: " + string.Join(",", claves));
        var f19 = p.Datos[0];
        Ok(f19.Grupo == "ESTRIBO IZQUIERDO" && f19.Elemento == "Eje del puente" && f19.Encabezado == "AREA" && f19.Unidad == "m2", "grupo, elemento, encabezado y unidad");
        Ok(f19.MedidaSugerida == Medida.Area && f19.Clave == "M. PTE 05!F19", "medida sugerida y clave");
        var f21 = p.Datos.First(d => d.Etiqueta == "F21");
        Ok(f21.Elemento == "Estribos", "elemento heredado de la fila de arriba");
        Ok(p.Datos.First(d => d.Etiqueta == "F20.2").Valor == 6.94, "segundo número de AVERAGE");
        var p2 = partidas[1];
        Ok(p2.Codigo == "205.B / 502.A" && p2.Codigos.Count() == 2, "partidas que comparten bloque");
        Ok(p2.Datos.Count == 2 && p2.Datos[0].MedidaSugerida == Medida.Conteo, "N° VECES en bloque compartido");
        Ok(partidas.SelectMany(x => x.Datos).Select(d => d.Huella).Distinct().Count() == partidas.Sum(x => x.Datos.Count), "huellas únicas");
    }

    static void PruebasCatalogoYMotor()
    {
        var cat = Catalogo.Leer("Codigo;Nivel;Resto;Descripcion;Color;TipoLinea;Grosor;Imprime;Transp;Estado;Partida;Unidad;Medicion\n" +
                                "*-*-EXC;SUB;;Excavacion;30;;D;;50;VIGENTE;501.E;m3;AREA\n" +
                                "*-*-CONC;SUB;;Concreto;1;;;;;VIGENTE;503.<X>;m3;AREA\n" +
                                "10-SUBE;TEMA;SUB;Subestructura;1;;;;;VIGENTE;;;\n");
        Ok(cat.Cantidad == 2, "reglas del catálogo con partida");
        Ok(cat.Buscar("10-SUBE-EXC-ROCA")?.partida == "501.E", "patrón con comodín");
        Ok(cat.Buscar("10-SUBE-CONC-C-ROCA")?.partida == "503.C", "503.<X> toma la letra del detalle");
        Ok(cat.Buscar("CAPA-LIBRE") == null, "capa fuera del catálogo");

        // patrones de búsqueda
        var pat = Patron.Compilar("3D-02-*, !*-AUX");
        Ok(pat("3d-02-ZAPATA") && !pat("3D-02-AUX") && !pat("10-SUBE"), "patrones con comodín y negación");
        Ok(Patron.Compilar("=Zapata")("ZAPATA") && !Patron.Compilar("=Zapata")("Zapata 2"), "patrón exacto sin mayúsculas");
        Ok(Patron.Compilar("  ") == null, "patrón vacío no filtra");

        // evaluar una regla
        var cands = new List<Candidato>
        {
            new Candidato { Handle = "S1", Tipo = Tipos_.Solido3d, Capa = "3D-02-ZAPATA", Volumen = 20.5, X = 0, Y = 0 },
            new Candidato { Handle = "S2", Tipo = Tipos_.Solido3d, Capa = "3D-02-ZAPATA", Volumen = 24.7, X = 50, Y = 0 },
            new Candidato { Handle = "S3", Tipo = Tipos_.Solido3d, Capa = "3D-02-ZAPATA", Volumen = 99, X = 500, Y = 0, Visible = false },
            new Candidato { Handle = "P1", Tipo = Tipos_.Polilinea, Capa = "10-SUBE-EXC", Area = 50.54, Cerrada = true, X = 2, Y = 2 },
            new Candidato { Handle = "T1", Tipo = Tipos_.Texto, Capa = "TITULOS", Texto = "ESTRIBO IZQUIERDO", X = 1, Y = 5 },
            new Candidato { Handle = "B1", Tipo = Tipos_.Bloque, Capa = "0", Bloque = "SUMIDERO", X = 10, Y = 0 },
            new Candidato { Handle = "B2", Tipo = Tipos_.Bloque, Capa = "0", Bloque = "SUMIDERO", X = 10.001, Y = 0 },
            new Candidato { Handle = "B3", Tipo = Tipos_.Bloque, Capa = "0", Bloque = "SUMIDERO", X = 13, Y = 0 },
            new Candidato { Handle = "A1", Tipo = Tipos_.Bloque, Capa = "0", Bloque = "APOYO", X = 0, Y = 0, Propiedades = new Dictionary<string, string> { ["LARGO"] = "L=0.45 m" } },
        };
        var cfg = new Config();
        var r = new Regla { Capas = "3D-02-ZAPATA", Tipos = { Tipos_.Solido3d }, Medida = Medida.Volumen };
        var e = Motor.Evaluar(r, cands, cfg);
        Ok(e.Objetos.Count == 2 && Cerca(e.Valor.Value, 45.2), "suma de volúmenes visibles (" + e.Valor + ")");
        r.SoloVisibles = false;
        Ok(Motor.Evaluar(r, cands, cfg).Objetos.Count == 3, "incluir capas apagadas");
        r.SoloVisibles = true; r.Agregacion = Agregacion.Promedio;
        Ok(Cerca(Motor.Evaluar(r, cands, cfg).Valor.Value, 22.6), "promedio");
        r.Agregacion = Agregacion.Suma; r.Factor = 2; r.Decimales = 1;
        Ok(Cerca(Motor.Evaluar(r, cands, cfg).Valor.Value, 90.4), "factor y redondeo");
        var zona = new Regla { Capas = "3D-*", Zona = new List<double[]> { new[] { -1.0, -1 }, new[] { 10.0, -1 }, new[] { 10.0, 10 }, new[] { -1.0, 10 } }, Medida = Medida.Volumen };
        Ok(Motor.Evaluar(zona, cands, cfg).Objetos.Select(x => x.Handle).SequenceEqual(new[] { "S1" }), "filtro por zona");
        var cfgCm = new Config { Factor = 0.01 };
        Ok(Cerca(Motor.Evaluar(new Regla { Handles = { "P1" }, Medida = Medida.Area }, cands, cfgCm).Valor.Value, 0.005054), "factor de unidades al cuadrado en áreas");
        var conteo = Motor.Evaluar(new Regla { Bloques = "SUMIDERO", Medida = Medida.Conteo }, cands, cfg);
        Ok(conteo.Valor == 2 && conteo.Objetos.Count == 3 && conteo.Avisos.Count == 1, "conteo una vez por posición distinta");
        var manual = Motor.Evaluar(new Regla { PorCriterio = false, Capas = "3D-*", Handles = { "p1" }, Medida = Medida.Area }, cands, cfg);
        Ok(manual.Objetos.Count == 1 && manual.Valor == 50.54, "solo objetos elegidos a mano");
        var cercaT = Motor.Evaluar(new Regla { Capas = "10-*", TextoCerca = "*izquierdo*", Medida = Medida.Area }, cands, cfg,
            textosCerca: (x, y, rad) => cands.Where(c => c.Tipo == Tipos_.Texto && Math.Abs(c.X - x) <= rad && Math.Abs(c.Y - y) <= rad));
        Ok(cercaT.Objetos.Count == 1 && cercaT.Objetos[0].Handle == "P1", "filtro por texto cercano");
        Ok(Cerca(Motor.Evaluar(new Regla { Bloques = "APOYO", Medida = Medida.Propiedad, Propiedad = "LARGO" }, cands, cfg).Valor.Value, 0.45), "atributo de bloque");
        Ok(Motor.Evaluar(new Regla(), cands, cfg).Avisos.Count > 0, "regla vacía avisa");

        // propuesta por criterio (sin mirar el valor del Excel)
        var datos = partidas[0].Datos;
        var f19 = datos.First(x => x.Etiqueta == "F19");
        var prop = Motor.Proponer(f19, cat, new[] { "0", "10-SUBE-EXC", "10-SUBE-CONC-C", "TITULOS" }, new string[0], new[] { "ESTRIBO IZQUIERDO", "ELEVACION" });
        Ok(prop.Capas == "10-SUBE-EXC" && prop.Medida == Medida.Area && prop.Tipos.Contains(Tipos_.Hatch), "propone capa del catálogo y medida de la columna");
        Ok(prop.TextoCerca.Contains("ESTRIBO IZQUIERDO") && prop.Estado == EstadoRegla.Propuesta && prop.Motivo.Contains("catálogo"), "propone zona por título y queda como propuesta");
        var f20 = datos.First(x => x.Etiqueta == "F20.1");
        var prop2 = Motor.Proponer(f20, null, new[] { "ESTRIBOS-CONTORNO", "COTAS" }, null);
        Ok(prop2.Capas == "ESTRIBOS-CONTORNO" && prop2.Sub == 1, "sin catálogo: capa con nombre afín");
        var conteoDato = partidas[1].Datos.First(x => x.MedidaSugerida == Medida.Conteo);
        var prop3 = Motor.Proponer(conteoDato, null, new[] { "0" }, new[] { "ZAPATA_TIPO", "NORTE" });
        Ok(prop3.Bloques == "ZAPATA_TIPO" && prop3.Agregacion == Agregacion.Conteo, "conteo: bloque afín");
        Ok(Motor.Afinidad(Analizador.Normal("10-SUBE-EXC"), "EXCAVACIÓN NO CLASIFICADA") > 0, "afinidad por sinónimo");

        Ok(Comparar.Estado(50.54, 50.56, new Regla { Estado = EstadoRegla.Confirmada }, cfg) == EstadoDato.Ok, "tolerancia 0.05");
        Ok(Comparar.Estado(50.54, 50.7, new Regla { Estado = EstadoRegla.Confirmada }, cfg) == EstadoDato.Difiere, "difiere");
        Ok(Comparar.Estado(5000, 5004, new Regla { Estado = EstadoRegla.Confirmada }, cfg) == EstadoDato.Ok, "tolerancia relativa");
        Ok(Comparar.Estado(1, 1, new Regla(), cfg) == EstadoDato.Propuesta && Comparar.Estado(1, null, new Regla(), cfg) == EstadoDato.SinObjetos && Comparar.Estado(1, 1, null, cfg) == EstadoDato.SinRegla, "estados");
    }

    static void PruebasJsonYReubicar()
    {
        var datos = partidas.SelectMany(x => x.Datos).ToList();
        var d = datos.First(x => x.Etiqueta == "H19");
        var pr = new Proyecto { Excel = "libro.xlsx", Hoja = "M. PTE 05" };
        var c1 = pr.Poner(d, new Regla { Capas = "COTAS", Tipos = { Tipos_.Cota }, Medida = Medida.Valor, Zona = new List<double[]> { new[] { 0.0, 0 }, new[] { 1.0, 0 }, new[] { 1.0, 1 } } });
        var json = pr.AJson();
        Ok(json.Contains("\"Medida\": \"Valor\"") && json.Contains("COTAS"), "proyecto a JSON con enums en texto");
        var pr2 = Proyecto.DeJson(json);
        Ok(pr2.Celdas.Count == 1 && pr2.Celdas[0].Regla.Tipos[0] == Tipos_.Cota && pr2.Celdas[0].Regla.Zona.Count == 3, "JSON ida y vuelta");
        var copia = c1.Regla.Copia(); copia.Tipos.Add("X");
        Ok(c1.Regla.Tipos.Count == 1, "copia profunda de la regla");

        // reubicación por huella (como si se hubieran insertado filas en el Excel)
        var c2 = new CeldaProyecto { Clave = "M. PTE 05!H25", Huella = d.Huella };
        var c3 = new CeldaProyecto { Clave = "M. PTE 05!Q99", Huella = "no|existe" };
        var pr3 = new Proyecto(); pr3.Celdas.Add(c2); pr3.Celdas.Add(c3);
        var (union, movidos, huerfanos) = pr3.Unir(datos);
        Ok(union.ContainsKey(c2) && union[c2] == d && movidos.Count == 1 && c2.Clave == d.Clave, "reubicación por huella");
        Ok(huerfanos.Count == 1 && huerfanos[0] == c3, "regla huérfana");

        // VMX-03: una huella que tienen dos datos no mueve reglas; una regla en su misma celda y con el mismo contenido se queda
        var dA = new DatoXl { Hoja = "H", Fila = 10, Col = 10, Huella = "p|g|estribo|enc|1|0", Elemento = "Estribo" };
        var dB = new DatoXl { Hoja = "H", Fila = 20, Col = 10, Huella = "p|g|estribo|enc|1|0", Elemento = "Estribo" };
        var cX = new CeldaProyecto { Clave = "H!J5", Huella = "p|g|estribo|enc|1|0", Regla = new Regla() };
        var prX = new Proyecto(); prX.Celdas.Add(cX);
        var (_, movX, huX) = prX.Unir(new[] { dA, dB });
        Ok(movX.Count == 0 && huX.Count == 1 && cX.Clave == "H!J5", "huella repetida no mueve la regla");
        var dC = new DatoXl { Hoja = "H", Fila = 30, Col = 10, Huella = "p|g|estribo|enc|2|0", Elemento = "Estribo" };
        var dD = new DatoXl { Hoja = "H", Fila = 40, Col = 10, Huella = "p|g|estribo|enc|1|0", Elemento = "Estribo" };
        var cY = new CeldaProyecto { Clave = dC.Clave, Huella = "p|g|estribo|enc|1|0", Elemento = "Estribo", Regla = new Regla() };
        var prY = new Proyecto(); prY.Celdas.Add(cY);
        var (uY, movY, _) = prY.Unir(new[] { dC, dD });
        Ok(movY.Count == 0 && uY[cY] == dC && cY.Clave == dC.Clave && cY.Huella == dC.Huella, "misma celda y mismo contenido: la regla se queda");
        Ok(Comparar.Estado(10, 3, new Regla { Estado = EstadoRegla.Confirmada, Referencia = true }, new Config()) == EstadoDato.Ok, "solo referencia no difiere");

        // VMX-06: fichas por objeto
        var cf = new CeldaProyecto { Clave = "H!F10", Regla = new Regla() };
        bool ch = cf.ActualizarFichas(new[] { new ObjetoVinculado { Handle = "1A", Clase = "Cota", Capa = "COTAS", Medida = 4.75, Texto = "VAR 4.55-<>" },
                                              new ObjetoVinculado { Handle = "1B", Clase = "Línea", Capa = "ACERO", Medida = 2 } }, new[] { "1A", "1B" }, "Plano.dwg");
        Ok(ch && cf.Objetos.Count == 2 && cf.Ficha("1a")?.Texto == "VAR 4.55-<>" && cf.Ficha("1A").Dwg == "Plano.dwg", "fichas nuevas al medir");
        var f1 = cf.Ficha("1A"); f1.ValorExtraido = 4.55; f1.Comentario = "mín de la barra variable";
        Ok(!cf.ActualizarFichas(new[] { new ObjetoVinculado { Handle = "1A", Clase = "Cota", Capa = "COTAS", Medida = 4.75, Texto = "VAR 4.55-<>" } }, null, "Plano.dwg"), "sin cambios no se guarda");
        cf.ActualizarFichas(new[] { new ObjetoVinculado { Handle = "1A", Clase = "Cota", Capa = "COTAS-2", Medida = 4.8 } }, new[] { "1A" }, "Plano.dwg");
        Ok(cf.Objetos.Count == 1 && f1.Capa == "COTAS-2" && Cerca(f1.Medida.Value, 4.8) && Cerca(f1.ValorExtraido.Value, 4.55) && f1.Comentario == "mín de la barra variable", "medir actualiza lo leído y conserva valor y comentario; quita los que ya no son de la celda");
        var prF = new Proyecto(); prF.Celdas.Add(cf);
        var cf2 = Proyecto.DeJson(prF.AJson()).Celdas[0];
        Ok(cf2.Objetos.Count == 1 && cf2.Ficha("1A").Comentario == "mín de la barra variable" && Cerca(cf2.Ficha("1A").ValorExtraido.Value, 4.55), "fichas en el JSON del libro");
        Ok(Proyecto.DeJson("{\"Celdas\":[{\"Clave\":\"H!A1\"}]}").Celdas[0].Ficha("X") == null, "libro anterior sin fichas");
        Ok(new Candidato { Texto = "{\\fArial|b0;2 [] Ø3/8\" 1@0.05,\\PR@0.15}" }.TextoParaFicha() == "2 [] Ø3/8\" 1@0.05, R@0.15", "texto de ficha sin códigos de MText");
        Ok(new Candidato { Propiedades = new Dictionary<string, string> { ["TextoCota"] = "Variable 1,3-5" } }.TextoParaFicha() == "Variable 1,3-5", "texto de ficha desde la cota reemplazada");

        // VMX-08: estado de revisión
        Ok(Revision.Normalizar("aprobar") == Revision.Aprobado && Revision.Normalizar("Pendiente") == Revision.Pendiente && Revision.Normalizar("ACTUALIZADO") == Revision.Actualizado
           && Revision.Normalizar("Omitir") == null && Revision.Normalizar("") == null && Revision.Normalizar(null) == null, "estados de revisión normalizados");
        var fr = new ObjetoVinculado { Handle = "2C", Medida = 1.7 };
        fr.Marcar("Aprobar", "cad", true);
        Ok(fr.EstadoRevision == Revision.Aprobado && Cerca(fr.ValorAnterior.Value, 1.7) && fr.FechaRevision != null && fr.OrigenRevision == "cad", "aprobar en AutoCAD guarda la medida anterior");
        var cr = new CeldaProyecto { Clave = "H!J368.1", Regla = new Regla(), Objetos = new List<ObjetoVinculado> { fr } };
        cr.ActualizarFichas(new[] { new ObjetoVinculado { Handle = "2C", Clase = "Cota", Capa = "C", Medida = 1.6 } }, new[] { "2C" }, "P.dwg");
        Ok(fr.EstadoRevision == Revision.Aprobado && Cerca(fr.ValorAnterior.Value, 1.7) && Cerca(fr.Medida.Value, 1.6), "medir de nuevo conserva el estado y el valor anterior");
        Ok(Revision.Texto(fr).Contains("Aprobado en AutoCAD") && Revision.Texto(fr).Contains("→"), "texto del estado: " + Revision.Texto(fr));
        fr.Marcar("Aprobado", "cad", true);
        Ok(Cerca(fr.ValorAnterior.Value, 1.7), "un segundo cambio aprobado no pisa el valor anterior original");
        var prR = new Proyecto(); prR.Celdas.Add(cr);
        var frJ = Proyecto.DeJson(prR.AJson()).Celdas[0].Ficha("2C");
        Ok(frJ.EstadoRevision == Revision.Aprobado && Cerca(frJ.ValorAnterior.Value, 1.7), "estado de revisión en el JSON del libro");
        fr.Marcar("Actualizado", "ia", false);
        Ok(fr.EstadoRevision == Revision.Actualizado && Cerca(fr.ValorAnterior.Value, 1.7), "actualizado conserva el valor anterior");
        fr.Marcar("", "excel", false);
        Ok(fr.EstadoRevision == null && fr.ValorAnterior == null && Revision.Icono(fr.EstadoRevision) == "", "quitar la marca");
        Ok(!prR.AJson().Contains("\"EstadoRevision\""), "sin marca no se escribe en el JSON");

        // cualquier celda
        var libro = LibroXl.Desde(LibroPrueba());
        var h = libro.Hoja("M. PTE 05");
        var libre = Analizador.DatoLibre(h, 19, 9, partidas);
        Ok(libre.Partida?.Codigo == "501.E" && libre.Elemento == "Eje del puente" && libre.Clave == "M. PTE 05!I19" && libre.Huella.Contains("libre"), "celda libre (fuera de columnas de medida)");
        Ok(Analizador.DatoLibre(h, 19, 6, partidas) == datos.First(x => x.Etiqueta == "F19"), "celda libre que ya es dato");
        var f19 = datos.First(x => x.Etiqueta == "F19");
        Ok(libre.Huella.StartsWith(f19.Huella.Substring(0, f19.Huella.LastIndexOf('|')) + "|libre:"), "celda libre hereda la ocurrencia de su fila");

        var csv = Informe.Csv(datos.Select(x => new FilaInforme { Dato = x, Estado = EstadoDato.SinRegla }), "libro.xlsx", "plano.dwg");
        Ok(csv.Split('\n').Length >= datos.Count + 2 && csv.Contains("Valor Excel"), "informe CSV");

        // 0.5.0 / 0.6.0: Valor recortado + Comentario completo en objetos textuales/compuestos
        var fMl = new ObjetoVinculado { Handle = "ML1", Clase = "MULTILEADER", Texto = "Acero Z1: 1/2\" @ 0.15" };
        Ok(fMl.EsTextualOCompuesto(), "MULTILEADER es textual/compuesto");
        fMl.AplicarValorRecortado(0.15, null);
        Ok(Cerca(fMl.ValorExtraido.Value, 0.15) && fMl.Comentario == "Acero Z1: 1/2\" @ 0.15", "valor recortado llena Comentario con texto original completo");
        var fMlDiam = new ObjetoVinculado { Handle = "ML2", Clase = "MULTILEADER", Texto = "Acero Z1: 1/2\" @ 0.15" };
        fMlDiam.AplicarValorRecortado(null, "1/2\"");
        Ok(fMlDiam.ValorTexto == "1/2\"" && fMlDiam.Comentario == "Acero Z1: 1/2\" @ 0.15", "valor textual recortado llena Comentario completo");
        var fCotaSimple = new ObjetoVinculado { Handle = "D1", Clase = "DIMENSION", Texto = "14.80", Medida = 14.80 };
        Ok(!fCotaSimple.EsTextualOCompuesto(), "cota numérica simple no es textual/compuesto");

        // 0.5.0: Regla Offset, HandlesRestar y rangos variables (VAR a-b / VAR a-<>)
        var candsVar = new List<Candidato>
        {
            new Candidato { Handle = "H1", Tipo = Tipos_.Cota, Clase = "DIMENSION", Valor = 8.90 },
            new Candidato { Handle = "H2", Tipo = Tipos_.Cota, Clase = "DIMENSION", Valor = 6.79 },
            new Candidato { Handle = "HT", Tipo = Tipos_.Cota, Clase = "DIMENSION", Valor = 0.80 },
            new Candidato { Handle = "HV1", Tipo = Tipos_.Cota, Clase = "DIMENSION", Valor = 0.80, Texto = "VAR 0.65-0.80", Propiedades = new Dictionary<string, string> { ["Medicion"] = "0.80" } },
            new Candidato { Handle = "HV2", Tipo = Tipos_.Cota, Clase = "DIMENSION", Valor = 4.75, Texto = "VAR 4.55-<>", Propiedades = new Dictionary<string, string> { ["Medicion"] = "4.75" } },
        };
        var rResta = new Regla { PorCriterio = false, Handles = new List<string> { "H1", "H2" }, HandlesRestar = new List<string> { "HT" }, Offset = 0.20, Medida = Medida.Valor };
        Ok(Cerca(Motor.Evaluar(rResta, candsVar, new Config()).Valor.Value, 15.09), "HandlesRestar + Offset en Regla");
        var rv1 = Motor.RangoVariable("VAR 0.65-0.80");
        var rv2 = Motor.RangoVariable("VAR 4.55-<>", 4.75);
        var rv3 = Motor.RangoVariable("Variable 1,3-5");
        Ok(rv1 != null && Cerca(rv1.Value.promedio, 0.725) && rv2 != null && Cerca(rv2.Value.promedio, 4.65) && rv3 != null && Cerca(rv3.Value.promedio, 3.15), "RangoVariable (VAR a-b, VAR a-<>, Variable a,b-c)");
        var rVarProp = new Regla { PorCriterio = false, Handles = new List<string> { "HV2" }, Medida = Medida.Propiedad, Propiedad = "PromedioVariable" };
        Ok(Cerca(Motor.Evaluar(rVarProp, candsVar, new Config()).Valor.Value, 4.65), "Propiedad virtual PromedioVariable");

        // 0.5.0 / 0.6.0: GruposRevision y paleta oficial de 6 estados
        foreach (var est in EstadoRevisionMetrado.Todos)
            Ok(EstadoRevisionMetrado.DesdeBgrExcel(EstadoRevisionMetrado.BgrExcel(est)) == est && EstadoRevisionMetrado.AciCad(est) > 0, "estado paleta ida y vuelta: " + est);
        Ok(EstadoRevisionMetrado.Normalizar("Verde") == EstadoRevisionMetrado.Aprobada && EstadoRevisionMetrado.Normalizar("rojo") == EstadoRevisionMetrado.Alerta && EstadoRevisionMetrado.Normalizar("Quitar") == "", "normalización de estados de metrado");
        var grp = new GrupoRevision { Nombre = "504.A - Losa y Vigas", Partida = "504.A" };
        grp.Items.Add(new ItemRevision { Id = "M. PTE 05!F755", Etiqueta = "F755", Elemento = "L4 Superior", Estado = EstadoRevisionMetrado.Supuesto });
        grp.Items.Add(new ItemRevision { Id = "M. PTE 05!F756", Etiqueta = "F756", Elemento = "L5 Inferior", Estado = EstadoRevisionMetrado.Aprobada });
        grp.Items.Add(new ItemRevision { Id = "M. PTE 05!L760", Etiqueta = "L760", Elemento = "V1", Estado = "" });
        var resGrp = MotorRevision.Resumir(grp);
        Ok(resGrp.Total == 3 && resGrp.Aprobadas == 1 && resGrp.Supuesto == 1 && resGrp.SinMarca == 1 && resGrp.PorRevisar == 2, "resumen de GrupoRevision");
        Ok(MotorRevision.Filtrar(grp.Items, "Por revisar", "").Count == 2 && MotorRevision.Filtrar(grp.Items, "Todas", "L4").Count == 1, "filtros de MotorRevision");
        var csvRev = MotorRevision.ExportarCsv(grp, "libro.xlsx");
        Ok(csvRev.Contains("504.A - Losa y Vigas") && csvRev.Contains("F755") && csvRev.Contains("Supuesto"), "exportación CSV de GrupoRevision");

        // Excel 0.8.0: estados de celda
        {
            var ra = new ItemRevision { Id = "H!F1", Estado = EstadoRevisionMetrado.Revisar };
            var rb = new ItemRevision { Id = "H!F2", Estado = EstadoRevisionMetrado.Alerta };
            var rc = new ItemRevision { Id = "H!F3", Estado = EstadoRevisionMetrado.Directo, ValorTexto = "5" };
            var rd = new ItemRevision { Id = "H!F4", Estado = EstadoRevisionMetrado.Supuesto, ValorTexto = "" };
            var re = new ItemRevision { Id = "H!F5", Estado = EstadoRevisionMetrado.Aprobada };
            foreach (var x in new[] { ra, rb, rc, rd, re }) RevisionCeldas.Migrar(x);
            Ok(ra.Estado == EstadoCelda.Observada && !ra.Grave && rb.Estado == EstadoCelda.Observada && rb.Grave, "paso de Revisar y Alerta a Observada");
            Ok(rc.Estado == "" && rc.Repintar && rd.Estado == "" && rd.Repintar && re.Estado == EstadoCelda.Aprobada, "Directo y Supuesto pasan a sustento");
            Ok(EstadoCelda.Visible(rc) == EstadoCelda.PorVerificar && EstadoCelda.Visible(rd) == EstadoCelda.Pendiente && EstadoCelda.Visible(rb) == EstadoCelda.Error, "etapa visible según el valor");
            Ok(!RevisionCeldas.Migrar(ra) && ra.Esquema == 3, "el paso se hace una sola vez");
            var rf = new ItemRevision { Id = "H!F6", Estado = "", ValorTexto = "2.5", Esquema = 2 };
            var rg = new ItemRevision { Id = "H!F7", Estado = EstadoCelda.Aprobada, ValorTexto = "2.5", Esquema = 2 };
            Ok(RevisionCeldas.Migrar(rf) && rf.Repintar && rf.Esquema == 3 && RevisionCeldas.Migrar(rg) && !rg.Repintar, "0.8.5: las por verificar de 0.8.0 se pintan una vez; las aprobadas no");
            Ok(EstadoCelda.BgrExcel(rf) == EstadoCelda.BgrPorVerificar && EstadoCelda.BgrExcel(rd) == EstadoCelda.BgrPendiente && EstadoCelda.EsRellenoMlink(EstadoCelda.BgrPendiente), "Pendiente y Por verificar tienen color");
            Ok(RevisionCeldas.Filtrar(new[] { rb, ra }, RevisionCeldas.VistaError, null, "", null).Count == 1 && RevisionCeldas.Filtrar(new[] { rb, ra, re }, "Por revisar", null, "", null).Count == 2, "filtro Error y el nombre anterior «Por revisar»");
            var rp = new ItemRevision { Id = "H!F8", ValorTexto = "3.2" };
            RevisionCeldas.Poner(rp, EstadoCelda.Pendiente, "yo", DateTime.Now);
            Ok(rp.Estado == EstadoCelda.Pendiente && EstadoCelda.Visible(rp) == EstadoCelda.Pendiente && !EstadoCelda.Cerrada(rp) && EstadoCelda.BgrExcel(rp) == EstadoCelda.BgrPendiente, "0.9.0: Pendiente se pone a mano aunque la celda tenga dato");
            RevisionCeldas.Poner(rp, EstadoCelda.AccionQuitar, "yo", DateTime.Now);
            Ok(EstadoCelda.Visible(rp) == EstadoCelda.PorVerificar, "quitar la marca de una Pendiente con dato la deja Por verificar");
            RevisionCeldas.Poner(rp, EstadoCelda.SinEstado, "yo", DateTime.Now);
            var rsE = RevisionCeldas.Resumir(new[] { rp });
            Ok(EstadoCelda.Visible(rp) == EstadoCelda.SinEstado && EstadoCelda.BgrExcel(rp) < 0 && rsE.SinEstado == 1 && rsE.Cerradas == 0 && !rsE.Completa, "0.9.1: Sin estado no pinta, se cuenta aparte y no cierra");

            var it = new ItemRevision { Id = "H!G1", ValorTexto = "10" };
            RevisionCeldas.ActualizarValor(it, "10");
            RevisionCeldas.Poner(it, EstadoCelda.Observada, "yo", DateTime.Now);
            Ok(!RevisionCeldas.ActualizarValor(it, "10.0") && it.Estado == EstadoCelda.Observada, "mismo número no es un cambio");
            Ok(RevisionCeldas.ActualizarValor(it, "12") && it.Estado == EstadoCelda.Corregida, "observada que cambia pasa a Corregida");
            RevisionCeldas.Poner(it, EstadoCelda.Aprobada, "yo", DateTime.Now);
            Ok(RevisionCeldas.ActualizarValor(it, "13") && it.Estado == "" && EstadoCelda.Visible(it) == EstadoCelda.PorVerificar, "aprobada que cambia vuelve a Por verificar");
            RevisionCeldas.Poner(it, EstadoCelda.AccionError, "yo", DateTime.Now);
            Ok(it.Estado == EstadoCelda.Observada && it.Grave && EstadoCelda.BgrExcel(it) == EstadoRevisionMetrado.BgrExcel(EstadoRevisionMetrado.Alerta), "error pinta en rojo");

            var g1 = new GrupoRevision { Id = "g1", Nombre = "504.A" };
            var g2 = new GrupoRevision { Id = "g2", Nombre = "505.A" };
            var todo = new GrupoRevision { Id = "t", Nombre = "Todo P04", Incluye = new List<string> { "g1", "g2", "t" } };
            g1.Items.Add(new ItemRevision { Id = "H!A1", Etiqueta = "A1" });
            g2.Items.Add(new ItemRevision { Id = "H!B1", Etiqueta = "B1" });
            var gs = new List<GrupoRevision> { g1, g2, todo };
            Ok(RevisionCeldas.Expandir(gs) == 2 && todo.Items.Count == 2 && RevisionCeldas.Expandir(gs) == 0, "grupo que reúne a otros, sin duplicar ni ciclos");
            var enTodo = todo.Item("H!A1");
            RevisionCeldas.Poner(enTodo, EstadoCelda.Aprobada, "yo", DateTime.Now);
            Ok(RevisionCeldas.Sincronizar(gs, enTodo) == 1 && g1.Item("H!A1").Estado == EstadoCelda.Aprobada, "el estado se copia a todos los grupos");
            g2.Item("H!B1").Estado = EstadoCelda.Observada; g2.Item("H!B1").Fecha = DateTime.Now.AddMinutes(5);
            Ok(RevisionCeldas.Unificar(gs) == 1 && todo.Item("H!B1").Estado == EstadoCelda.Observada, "vale el estado marcado más tarde");
            var rs = RevisionCeldas.Resumir(todo.Items);
            Ok(rs.Total == 2 && rs.Aprobada == 1 && rs.Observada == 1 && !rs.Completa, "resumen por etapa");
            Ok(RevisionCeldas.Filtrar(todo.Items, RevisionCeldas.VistaPorRevisar, null, "", null).Count == 1
               && RevisionCeldas.Filtrar(todo.Items, RevisionCeldas.VistaTodas, RevisionCeldas.EnNota, "gancho", null, x => x.Id == "H!A1" ? "Falta el gancho" : "").Count == 1, "filtros por etapa y por nota");
            Ok(RevisionCeldas.TextoValor(12.5) == "12.5" && RevisionCeldas.TextoValor(null) == "" && !RevisionCeldas.MismoValor("1", "1.001") && RevisionCeldas.MismoValor("1", "1.0000000001"), "texto estable del valor");
        }

        // 0.6.0 / 0.7.0 (MLINK): Multi-DWG (FuentesDwg, Regla.Dwg, DwgEfectivo)
        var prMulti = new Proyecto { Excel = "puente.xlsx", Hoja = "M. PTE 05", Dwg = "PRINCIPAL.dwg" };
        var fSec = prMulti.RegistrarFuente(@"C:\planos\DETALLES_ESTRIBO.dwg", "DET", "ES-02", 0.01, "Detalles en cm");
        Ok(prMulti.FuentesDwg.Count == 1 && fSec.Alias == "DET" && fSec.Nombre == "DETALLES_ESTRIBO.dwg" && Cerca(fSec.Factor, 0.01), "registro de fuente Multi-DWG");
        var cPrinc = new CeldaProyecto { Clave = "M. PTE 05!F10", Regla = new Regla { Handles = new List<string> { "1A" } } };
        var cSec = new CeldaProyecto { Clave = "M. PTE 05!F11", Regla = new Regla { Dwg = "DET", Handles = new List<string> { "2B" } } };
        prMulti.Celdas.Add(cPrinc); prMulti.Celdas.Add(cSec);
        Ok(prMulti.DwgEfectivo(cPrinc) == "PRINCIPAL.dwg" && prMulti.DwgEfectivo(cSec) == "DETALLES_ESTRIBO.dwg", "DwgEfectivo resuelve alias Multi-DWG y fallback principal");
        Ok(cSec.Regla.Resumen().StartsWith("[DET]"), "Resumen de regla muestra alias Multi-DWG");
        var prMulti2 = Proyecto.DeJson(prMulti.AJson());
        Ok(prMulti2.FuentesDwg.Count == 1 && prMulti2.Celdas[1].Regla.Dwg == "DET" && prMulti2.RutaDwgEfectiva(prMulti2.Celdas[1]).EndsWith("DETALLES_ESTRIBO.dwg"), "Multi-DWG JSON ida y vuelta");

        // 0.7.7: valor propio de un objeto que la regla no mide
        Ok(LecturaPropia.Valor("DIMENSION", "", 21.5226, 1) == 21.5226 && LecturaPropia.Valor("DIMENSION", "", 2000, 0.001) == 2 && LecturaPropia.Valor("DIMENSION", "L=3.50", 3.5, 0.001) == 3.5, "cota: su longitud en metros; con texto propio, lo escrito");
        Ok(LecturaPropia.Valor("MULTILEADER", "5 Ø1/2\" @ 0.20", 5, 1) == null && LecturaPropia.Valor("MTEXT", "e = 0.25 m", 0.25, 1) == 0.25 && LecturaPropia.Valor("TEXT", "", 1, 1) == null && LecturaPropia.Valor("DIMENSION", "", null, 1) == null, "texto: solo si tiene un único número");
        Ok(LecturaPropia.MedidaDe("LWPOLYLINE") == Medida.Longitud && LecturaPropia.MedidaDe("HATCH") == Medida.Area && LecturaPropia.MedidaDe("3DSOLID") == Medida.Volumen && LecturaPropia.MedidaDe("INSERT") == Medida.Conteo && LecturaPropia.MedidaDe("ALIGNED_DIMENSION") == Medida.Valor, "medida natural por clase");

        // 0.7.6: buscar por campo, ordenar y pasar a la siguiente
        ItemRevision Ir(string r, string est, string elem, string com, int dia) => new ItemRevision { Id = "M. PTE 04!" + r, Etiqueta = r, Estado = est, Elemento = elem, Comentario = com, Fecha = dia > 0 ? new DateTime(2026, 12, dia) : (DateTime?)null };
        var lr = new List<ItemRevision> { Ir("L350", "Directo", "P10", "", 3), Ir("F350", "Supuesto", "P7", "ver F352", 2), Ir("F352", "Aprobada", "P2", "", 1), Ir("AA35", "", "V01", "eje", 0), Ir("F1350", "Alerta", "P2", "", 4) };
        string Ids(IEnumerable<ItemRevision> x) => string.Join(" ", x.Select(i => i.Etiqueta));
        string Fil(string campo, string t, string com = null, string vista = "Todas") => Ids(MotorRevision.Filtrar(lr, vista, campo, t, com));
        Ok(Fil("Celda", "f35") == "F350 F352" && Fil("Celda", "F") == "F350 F352 F1350" && Fil("Celda", "350") == "L350 F350" && Fil("Celda", "$F$350, AA35") == "F350 AA35", "buscar por celda, columna, fila y varias");
        Ok(Fil("Celda", "F350:L352") == "L350 F350 F352" && Fil("Celda", "l352 : f350") == "L350 F350 F352" && Fil("Celda", "G:AA") == "L350 AA35" && Fil("Celda", "351:2000") == "F352 F1350" && Fil("Celda", "F350:") == "F350" && Fil("Celda", "?") == "", "buscar por rango");
        Ok(Fil("Comentario", "f352") == "F350" && Fil("Todo", "f352") == "F350 F352" && Fil("Elemento", "p2") == "F352 F1350", "buscar solo en el comentario o en el elemento");
        Ok(Fil("Todo", "", "Con comentario") == "F350 AA35" && Fil("Celda", "F", "Sin comentario", "Por revisar") == "F1350", "con y sin comentario, junto con los otros filtros");
        string Ord(string o, bool rev = false) => Ids(MotorRevision.Ordenar(lr, o, rev));
        Ok(Ord("Por fila") == "AA35 F350 L350 F352 F1350" && Ord("Por fila", true) == "F1350 F352 L350 F350 AA35" && Ord("Por columna") == "F350 F352 F1350 L350 AA35", "orden por fila y por columna");
        Ok(Ord("Por estado") == "F1350 F350 AA35 L350 F352" && Ord("Por elemento") == "F352 F1350 F350 L350 AA35" && Ord("Por fecha de revisión") == "AA35 F352 F350 L350 F1350" && Ord("Orden del grupo") == Ids(lr) && Ord("otro") == Ids(lr), "orden por estado, elemento y fecha");
        var an = new[] { "a", "b", "c", "d" };
        Ok(MotorRevision.SiguienteId(an, new[] { "b" }, new[] { "a", "c", "d" }) == "c" && MotorRevision.SiguienteId(an, new[] { "a", "b" }, new[] { "b", "d", "a" }) == "d" && MotorRevision.SiguienteId(an, new[] { "d" }, new[] { "a" }) == null, "la siguiente sale del orden anterior a la marca");

        // 0.7.5: celda con un número de regla con dibujo escrito y un listado de la celda sin él (F350 del puente 04)
        var pr4 = new Proyecto { Dwg = "P04_MTR.dwg" };
        pr4.RegistrarFuente("P04_MTR.dwg", "P04"); pr4.RegistrarFuente("DET.dwg", "DET");
        var c42 = new CeldaProyecto { Clave = "M. PTE 04!F350.2", Regla = new Regla { Dwg = "P04", PorCriterio = false, Handles = new List<string> { "117C16" } } };
        var c40 = new CeldaProyecto { Clave = "M. PTE 04!F350", Regla = new Regla { Handles = new List<string> { "117BE2" } }, Objetos = new List<ObjetoVinculado> { new ObjetoVinculado { Handle = "117BE2", Dwg = "P04_MTR.dwg" } } };
        var cDet = new CeldaProyecto { Clave = "M. PTE 04!F350.3", Regla = new Regla { Dwg = "DET" } };
        var cVacia = new CeldaProyecto { Clave = "M. PTE 04!F350.4", Regla = new Regla { Handles = new List<string> { "1A" } } };
        string Origen(string activo, params CeldaProyecto[] cs) { try { return pr4.CeldaDelDibujo(cs, activo)?.Clave ?? "activo"; } catch (InvalidOperationException) { return "error"; } }
        Ok(Origen(@"C:\v\P04_MTR.dwg", c40, c42) == c42.Clave && Origen(@"C:\v\OTRO.dwg", c40, c42) == c42.Clave, "una regla sin dibujo escrito no se toma como de otro dibujo");
        Ok(Origen(@"C:\v\p04_mtr.DWG", c42, cVacia) == c42.Clave && Origen(@"C:\v\OTRO.dwg", c42, cVacia) == "error", "sin dibujo ni fichas, cuenta el dibujo activo");
        Ok(Origen("", c40, c42, cDet) == "error" && Origen("", c40, cVacia) == "activo" && Origen("") == "activo", "dibujos distintos de verdad siguen dando error");
        c42.Objetos.Add(new ObjetoVinculado { Handle = "117C16" }); c42.Objetos.Add(new ObjetoVinculado { Handle = "9F" });
        Ok(c42.QuitarManuales(new[] { "117c16", "9F" }) == 1 && c42.Regla.Handles.Count == 0 && c42.Objetos.Count == 1 && c42.Objetos[0].Handle == "9F" && c40.QuitarManuales(new[] { "117C16" }) == 0 && c40.Regla.Handles.Count == 1,
           "quitar un objeto a mano lo saca de su regla y no toca los del criterio ni los de otro número");

        // 0.7.9: una fórmula sin <v> no tiene valor guardado; con <v></v> su valor es un texto vacío
        using (var ms = new MemoryStream())
        {
            using (var z = new System.IO.Compression.ZipArchive(ms, System.IO.Compression.ZipArchiveMode.Create, true))
            {
                void P(string n, string x) { using (var w = new StreamWriter(z.CreateEntry(n).Open())) w.Write(x); }
                P("xl/_rels/workbook.xml.rels", "<Relationships><Relationship Id='r1' Target='worksheets/s.xml'/></Relationships>");
                P("xl/workbook.xml", "<workbook xmlns:r='r'><sheets><sheet name='H' r:id='r1'/></sheets></workbook>");
                P("xl/worksheets/s.xml", "<worksheet><sheetData><row r='1'><c r='A1'><f>1+1</f></c><c r='B1'><f>1+1</f><v>2</v></c><c r='C1' t='str'><f>B1</f><v></v></c><c r='D1'><v>3</v></c></row></sheetData></worksheet>");
            }
            Ok(LibroXl.Desde(ms.ToArray()).Hoja("H").SinValor == 1, "fórmulas sin valor guardado");
        }
        // 0.7.9: las revisiones siguen a su celda; no se escribe en una celda que cambió; origen local exacto
        var g79 = new GrupoRevision { Items = { new ItemRevision { Id = "M. PTE 04!F350", Etiqueta = "F350" }, new ItemRevision { Id = "M. PTE 04!F351", Etiqueta = "F351" }, new ItemRevision { Id = "M. PTE 04!F352", Etiqueta = "F352" } } };
        int n79 = MotorRevision.Mover(new[] { g79 }, new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase) { ["m. pte 04!F351"] = "M. PTE 04!F350", ["M. PTE 04!F352"] = "M. PTE 04!F351" }, new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "M. PTE 04!F350" });
        Ok(n79 == 3 && g79.Items[0].Id == "M. PTE 04!#BORRADA:F350" && g79.Items[0].Etiqueta == "F350 (borrada)" && g79.Items[1].Id == "M. PTE 04!F350" && g79.Items[2].Etiqueta == "F351", "las celdas en revisión siguen a su fila");
        Ok(Analizador.MotivoNoEscribir(2, 21.52, "0.15+21.52+0.15-0.1", "=0.15+21.52+0.15-0.1", 21.72) == null && Analizador.MotivoNoEscribir(0, 7.36, null, null, 7.36) == null && Analizador.MotivoNoEscribir(0, 7.36, "7.36", "=7.36", 7.36) == null, "se escribe si la celda sigue igual");
        Ok(Analizador.MotivoNoEscribir(2, 21.52, "0.15+21.52+0.15-0.1", "=1+0.15+21.52+0.15-0.1", 22.72) != null && Analizador.MotivoNoEscribir(2, 21.52, "0.15+21.52", "=0.15+20", 20.15) != null && Analizador.MotivoNoEscribir(1, 2, "2+3", null, 5) != null
           && Analizador.MotivoNoEscribir(0, 7.36, null, null, 8) != null && Analizador.MotivoNoEscribir(0, 7.36, null, "=B2*2", 7.36) != null, "no se escribe si la celda cambió o es un cálculo");

        Ok(new SeccionLeida { App = "MPF", Id = "1+000.00", Estado = "CONFORME", Longitud = 5, Recuadro = "A", Recuadros = 2 }.Aviso.Contains("2 recuadros"), "avisa si una progresiva tiene dos recuadros");
        // dibujos de una serie: el alias no puede confundirlos
        var ps = new Proyecto(); var fs1 = ps.RegistrarFuente(@"C:\v\Secciones Transversales_CORR-16_MTR.dwg"); var fs2 = ps.RegistrarFuente(@"C:\v\Secciones Transversales_CORR-1_MTR.dwg");
        Ok(ps.FuentesDwg.Count == 2 && fs1.Alias != fs2.Alias && ps.Fuente(fs1.Alias) == fs1 && ps.Fuente(fs2.Alias) == fs2, "alias distinto para cada dibujo de una serie");
        fs1.Alias = fs2.Alias = "Secciones Transversales_CORR";
        bool ambiguo = false; try { ps.Fuente(fs1.Alias); } catch (InvalidOperationException) { ambiguo = true; }
        Ok(ambiguo && ps.Fuente(fs2.Nombre) == fs2 && ps.Fuente(ps.ClaveFuente(fs2)) == fs2, "un alias repetido de un libro anterior da error y no mide en el primero");
        // copias del mismo dibujo en carpetas distintas
        string Falla(Func<string> f) { try { return f() ?? "null"; } catch (InvalidOperationException) { return "error"; } }
        var ab = new[] { @"C:\v\C1.dwg", @"C:\v\C2.dwg" }; var dos2 = new[] { @"C:\v\C1.dwg", @"C:\ant\C1.dwg" };
        Ok(Falla(() => DibujoPedido.Abierto(ab, @"c:\V\c1.DWG")) == ab[0] && Falla(() => DibujoPedido.Abierto(ab, @"C:\ant\C1.dwg")) == "null", "con ruta, solo ese dibujo");
        Ok(Falla(() => DibujoPedido.Abierto(ab, "c1")) == ab[0] && Falla(() => DibujoPedido.Abierto(ab, "C2.dwg")) == ab[1] && Falla(() => DibujoPedido.Abierto(dos2, "C1.dwg")) == "error", "por nombre, error si hay dos iguales");
        Ok(Falla(() => DibujoPedido.DelLibro(ab, "C1.dwg", @"C:\ant\C1.dwg", _ => true)) == "error" && Falla(() => DibujoPedido.DelLibro(ab, "C1.dwg", @"D:\otro\C1.dwg", _ => false)) == ab[0] &&
           Falla(() => DibujoPedido.DelLibro(dos2, "C1.dwg", @"C:\ant\C1.dwg", _ => true)) == dos2[1] && Falla(() => DibujoPedido.DelLibro(ab, "C3.dwg", @"C:\v\C3.dwg", _ => true)) == "null", "la copia de otra carpeta no se mide en lugar de la registrada");

        // 0.6.0 / 0.7.0 (MLINK): Personalización del reconocimiento de partidas (PartidaManual + PerfilMetrado)
        var libroPers = LibroXl.Desde(LibroPrueba());
        var hojaPers = libroPers.Hoja("M. PTE 05");
        var pm = new PartidaManual
        {
            Hoja = "M. PTE 05", Codigo = "CUST-01", Nombre = "Partida personalizada", Unidad = "m3",
            FilaIni = 15, FilaFin = 22, FilaEnc = 17, FilaUnd = 18, ColElemento = 1,
            ColumnasEntrada = new List<int> { 6 },
        };
        var psMan = Analizador.Analizar(hojaPers, libroPers, null, new[] { pm });
        var pCust = psMan.FirstOrDefault(x => x.Codigo == "CUST-01");
        Ok(pCust != null && pCust.Datos.Count > 0 && pCust.Datos.All(x => x.Col == 6), "PartidaManual restringe columnas de entrada y reemplaza rango solapado");
        var perf = new PerfilMetrado { Id = "test", Nombre = "Test", ColumnasOmitir = new List<string> { "H" } };
        var psPerf = Analizador.Analizar(hojaPers, libroPers, perf, null);
        Ok(psPerf.Count > 0 && psPerf.SelectMany(x => x.Datos).All(x => x.Col != 8), "PerfilMetrado omite columnas especificadas");
        Ok(PerfilesMetrado.Predefinidos().Count >= 5, "catálogo de perfiles predefinidos disponible");
    }
    // ---------------------------------------------------------------- volcado de un libro real

    static int Volcar(string ruta, string hoja)
    {
        Console.OutputEncoding = Encoding.UTF8;
        var libro = LibroXl.Leer(ruta);
        hoja = hoja ?? Analizador.HojaPorDefecto(libro.NombresHojas);
        Console.WriteLine("Hojas: " + string.Join(" | ", libro.NombresHojas) + "\nHoja analizada: " + hoja);
        var ps = Analizador.Analizar(libro.Hoja(hoja), libro);
        foreach (var p in ps)
        {
            Console.WriteLine($"\n[{p.FilaIni}-{p.FilaFin}] {p.Titulo}  · {p.Datos.Count} datos");
            foreach (var d in p.Datos.Take(8))
                Console.WriteLine($"   {d.Etiqueta,-7} {d.Valor,10:0.###} {d.Unidad,-4} {d.MedidaSugerida,-9} {d.Encabezado,-14} {d.Descripcion}");
            if (p.Datos.Count > 8) Console.WriteLine("   ...");
        }
        Console.WriteLine($"\n{ps.Count} partidas, {ps.Sum(p => p.Datos.Count)} datos.");
        return 0;
    }
}
