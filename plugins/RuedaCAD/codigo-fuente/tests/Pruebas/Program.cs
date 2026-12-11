using System;
using System.IO;
using System.Linq;
using RuedaCAD;

static class P
{
    static int fallos = 0, ok = 0;
    static void T(bool c, string n) { if (c) ok++; else { fallos++; Console.WriteLine("FALLA: " + n); } }

    static int Main()
    {
        // --- JSON tolerante
        var o = MiniJson.Parse("// c\n{ \"a\": [1, 2,], /* x */ \"b\": \"h\\\"o\\u00f1\", }") as System.Collections.Generic.Dictionary<string, object>;
        T(o != null && ((System.Collections.Generic.List<object>)o["A"]).Count == 2, "json lista con coma final + clave sin distinguir mayúsculas");
        T((string)o["b"] == "h\"oñ", "json escapes");
        try { MiniJson.Parse("{ \"a\": 1 \"b\": 2 }"); T(false, "json debe fallar"); }
        catch (FormatException ex) { T(ex.Message.Contains("línea 1"), "json error con línea: " + ex.Message); }

        // --- Config: ida y vuelta
        var def = Config.PorDefecto();
        string json = def.ToJson();
        var c2 = Config.Desde(json);
        T(c2.ToJson() == json, "ida y vuelta de la configuración por defecto");
        T(c2.Ruedas.Count == def.Ruedas.Count && c2.Ruedas.Sum(r => r.Sectores.Count) == def.Ruedas.Sum(r => r.Sectores.Count), "ruedas y sectores");
        T(c2.Contextos.Count == 3 && c2.Contextos[0].Tipos.SequenceEqual(new[] { "TEXT", "MTEXT" }), "contextos");
        T(c2.Buscar("principal") != null, "buscar sin distinguir mayúsculas");
        T(c2.Buscar("Principal").DelAnillo(2).Count == 8, "anillo 2 en Principal");
        foreach (var r in c2.Ruedas) foreach (var s in r.Sectores.Where(x => x.EsSubrueda))
            T(c2.Buscar(s.Rueda) != null, "subrueda existe: " + s.Rueda);
        foreach (var cx in c2.Contextos) T(c2.Buscar(cx.Rueda) != null, "contexto apunta a rueda existente: " + cx.Rueda);
        foreach (var r in c2.Ruedas) foreach (var s in r.Sectores)
            T(string.IsNullOrEmpty(s.Icono) || Iconos.Trazo(s.Icono) != null, "icono interno existe: " + s.Icono);
        File.WriteAllText("/tmp/RuedaCAD.default.json", json);

        // compatibilidad: ">Edicion" en Comando
        var c3 = Config.Desde("{ \"Ruedas\": [ { \"Nombre\": \"A\", \"Sectores\": [ { \"Etiqueta\": \"x\", \"Comando\": \">B\" } ] }, { \"Nombre\": \"B\" } ] }");
        T(c3.Ruedas[0].Sectores[0].EsSubrueda && c3.Ruedas[0].Sectores[0].Rueda == "B", "compatibilidad >Rueda");
        T(c3.RuedaPrincipal == "A", "rueda principal inexistente -> primera");
        // límites
        var c4 = Config.Desde("{ \"Apariencia\": { \"RadioInterior\": 5, \"RadioExterior\": 10, \"Escala\": 9 } }");
        T(c4.RadioInterior == 20 && c4.RadioExterior == 60 && c4.Escala == 3, "límites de apariencia");

        // --- Ángulos: 8 sectores, primero arriba (90°), sentido horario
        T(Geometria.IndiceSector(90, 90, true, 8) == 0, "arriba = sector 1");
        T(Geometria.IndiceSector(45, 90, true, 8) == 1, "arriba-derecha = sector 2 (horario)");
        T(Geometria.IndiceSector(0, 90, true, 8) == 2, "derecha = sector 3");
        T(Geometria.IndiceSector(-90, 90, true, 8) == 4, "abajo = sector 5");
        T(Geometria.IndiceSector(180, 90, true, 8) == 6, "izquierda = sector 7");
        T(Geometria.IndiceSector(135, 90, true, 8) == 7, "arriba-izquierda = sector 8");
        T(Geometria.IndiceSector(112, 90, true, 8) == 0 && Geometria.IndiceSector(113, 90, true, 8) == 7, "frontera a 22.5°");
        T(Geometria.IndiceSector(45, 90, false, 8) == 7, "antihorario");
        T(Geometria.IndiceSector(-179.9, 90, true, 3) == 2 && Geometria.IndiceSector(0, 90, true, 3) == 1, "3 sectores");
        T(Geometria.IndiceSector(10, 90, true, 1) == 0, "1 sector");

        // --- Macros
        T(Geometria.Macro("_LINE") == "_LINE\n", "macro simple");
        T(Geometria.Macro("'_ZOOM;_E;") == "'_ZOOM\n_E\n", "macro con ;");
        T(Geometria.Macro("^C^C_MOVE") == "_MOVE\n", "macro ^C^C");
        T(Geometria.Macro("(c:CPL)") == "(c:CPL)\n", "lisp");
        T(Geometria.Macro("(command \"_ZOOM\" \"_E\");x") == "(command \"_ZOOM\" \"_E\");x\n", "lisp no toca ;");

        // --- Iconos por comando
        T(Adivinar.Icono("_CIRCLE") == "circulo" && Adivinar.Icono("^C^C_.COPY") == "copiar" && Adivinar.Icono("'_ZOOM;_E;") == "zoom" && Adivinar.Icono("(c:CPL)") == "lisp", "adivinar iconos");

        // --- Teclas
        var d1 = Disparador.Parse("Shift+Tab", null);
        T(d1 != null && d1.Vk == 9 && d1.Shift && !d1.Ctrl, "Shift+Tab");
        T(Disparador.Parse("F3", null).Vk == 0x72, "F3");
        T(Disparador.Parse("Ctrl+Space", null).Vk == 0x20, "Ctrl+Space");
        T(Disparador.Parse("Raton4", null).XBoton == 1, "Raton4");
        T(Disparador.Parse("VK:0xDC", null).Vk == 0xDC, "VK");
        T(Disparador.Parse("Nada", null) == null, "tecla inválida");

        // --- Importar la configuración LISP
        string lsp = @";; RuedaComandos - archivo de configuracion
;; Sector = (""Etiqueta"" . ""Comando"")
(
 (OPCIONES
   (RADIO_INT . 45)
   (RADIO_EXT . 130)
   (ANG_INI . 90.0)
   (HORARIO)
   (MODO . ""CLIC"")
   (LINEA_GUIA))
 (RUEDAS
   (""Principal""
      (""Linea"" . ""_LINE"")
      (""Circulo"" . ""_CIRCLE"")
      (""Rutina"" . ""(c:CPL)"")
      (""Mas"" . "">Edicion""))
   (""Edicion""
      (""Zoom Ext"" . ""_ZOOM;_E;"")
      (""Volver"" . "">Principal"")))
)
";
        File.WriteAllText("/tmp/RuedaComandos.cfg", lsp);
        var imp = ImportarLisp.Convertir("/tmp/RuedaComandos.cfg", def, out int nr, out int ns);
        T(nr == 2 && ns == 6, "importar: cuenta " + nr + "/" + ns);
        T(imp.Ruedas[0].Sectores[3].Rueda == "Edicion" && imp.Ruedas[0].Sectores[2].Comando == "(c:CPL)", "importar: sectores");
        T(!imp.Ruedas[0].Horario, "importar: HORARIO nil");
        T(imp.Ruedas[0].Sectores[1].Icono == "circulo", "importar: icono");
        T(imp.Contextos.All(x => imp.Buscar(x.Rueda) != null), "importar: contextos válidos");
        T(Config.Desde(imp.ToJson()).Ruedas.Count == 2, "importar: JSON válido");

        // --- Rutinas LISP
        T(Rutinas.NombreComando("CPL") == "CPL" && Rutinas.NombreComando("(c:HTN)") == "HTN" && Rutinas.NombreComando("_LINE") == null
          && Rutinas.NombreComando("'_ZOOM;_E;") == null && Rutinas.NombreComando("(command \"x\")") == null, "nombre de comando LISP");
        var dir = Path.Combine(Path.GetTempPath(), "rutinas-prueba"); var sub = Path.Combine(dir, "sub");
        Directory.CreateDirectory(sub);
        File.WriteAllText(Path.Combine(dir, "CPL.lsp"), "(defun c:CPL ( / a) (princ))\n(DEFUN C:cpl2 () nil)");
        File.WriteAllText(Path.Combine(sub, "HatchTramos.lsp"), "(defun  c:HTN () (princ))");
        var cs = Rutinas.Carpetas(new[] { dir }, new[] { dir, "" });
        T(cs.Count == 1, "carpetas sin repetir");
        T(Rutinas.Buscar("cpl", cs) == Path.Combine(dir, "CPL.lsp") && Rutinas.Buscar("CPL2", cs) != null, "buscar rutina (sin distinguir mayúsculas)");
        T(Rutinas.Buscar("HTN", cs, true) == null, "subcarpeta no incluida por defecto");
        var cs2 = Rutinas.Carpetas(new[] { dir + "\\..." }, null);
        T(cs2[0].StartsWith("+"), "marca de subcarpetas");
        var cs3 = Rutinas.Carpetas(new[] { dir + "/..." }, null);
        T(Rutinas.Buscar("HTN", cs3, true) == Path.Combine(sub, "HatchTramos.lsp"), "buscar en subcarpetas");
        T(Rutinas.ExprCargar(@"C:\a b\CPL.lsp") == "(load \"C:/a b/CPL.lsp\")", "expresión load");
        T(def.Buscar("Mis rutinas").Sectores[0].Lisp == "CPL.lsp" && c2.Buscar("Mis rutinas").Sectores[1].Lisp == "HatchTramos.lsp", "Lisp por defecto y lectura");
        var cr = Config.Desde("{ \"CarpetasRutinas\": [\"C:/Rutinas\"] }");
        T(cr.CarpetasRutinas.Count == 1 && Config.Desde(cr.ToJson()).CarpetasRutinas[0] == "C:/Rutinas", "CarpetasRutinas ida y vuelta");
        var ctx = new Contexto(); ctx.TiposTexto = "text, mtext;INSERT";
        T(ctx.Tipos.Count == 3 && ctx.TiposTexto == "TEXT, MTEXT, INSERT", "TiposTexto");

        // --- Personalización 2.2
        var cp = Config.Desde(@"{ ""Apariencia"": { ""Etiquetas"": ""SoloIcono"", ""Separacion"": 0, ""Sombra"": false, ""Colores"": { ""Fondo"": ""#102030"", ""Hover"": """" } },
            ""Contextos"": [ { ""Si"": ""Seleccion"", ""MinObjetos"": 2, ""MaxObjetos"": 5, ""Rueda"": ""A"" } ],
            ""Ruedas"": [ { ""Nombre"": ""A"", ""Escala"": 0.8, ""RadioExterior"": 120, ""ColorAcento"": ""#FF0000"", ""AutoAgrandar"": true } ] }");
        T(cp.Etiquetas == "SoloIcono" && cp.Separacion == 0 && !cp.Sombra, "apariencia nueva");
        T(cp.Colores.Count == 1 && cp.Colores["fondo"] == "#102030", "colores propios (vacíos se ignoran)");
        T(cp.Contextos[0].MinObjetos == 2 && cp.Contextos[0].MaxObjetos == 5, "min/max objetos");
        var ra = cp.Ruedas[0];
        T(ra.Escala == 0.8 && ra.RadioExterior == 120 && ra.ColorAcento == "#FF0000" && ra.AutoAgrandar && ra.RadioInterior == 0, "tamaño por rueda");
        var cp2 = Config.Desde(cp.ToJson());
        T(cp2.ToJson() == cp.ToJson(), "ida y vuelta 2.2");
        T(def.Buscar("Mis rutinas").Escala == 0.9 && def.Buscar("Mis rutinas").DelAnillo(1).Count == 8, "Mis rutinas compacta por defecto");
        T(Config.Desde("{ \"Ruedas\": [ { \"Nombre\": \"X\", \"Escala\": 99 } ] }").Ruedas[0].Escala == 3, "límite de escala por rueda");

        Console.WriteLine($"{ok} correctas, {fallos} fallidas");
        return fallos == 0 ? 0 : 1;
    }
}
