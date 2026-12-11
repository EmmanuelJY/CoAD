using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

namespace RuedaCAD
{
    internal sealed class Sector
    {
        public string Etiqueta { get; set; } = "";
        public string Comando { get; set; } = "";        // _LINE | _ZOOM;_E; | (c:CPL) | 'CAL
        public string Rueda { get; set; } = "";          // si no está vacío, abre esa rueda (subrueda)
        public string Icono { get; set; } = "";          // nombre interno, path:..., archivo .png/.ico o 1-3 letras
        public string Tecla { get; set; } = "";          // letra de acceso directo dentro de la rueda
        public string Descripcion { get; set; } = "";
        public string Color { get; set; } = "";          // color de acento propio (opcional)
        public int Anillo { get; set; } = 1;             // 1 = anillo interior, 2 = anillo exterior
        public string Lisp { get; set; } = "";           // archivo .lsp que define el comando (se carga si hace falta)

        public bool EsSubrueda => !string.IsNullOrWhiteSpace(Rueda);
        public bool EsVacio => string.IsNullOrWhiteSpace(Comando) && !EsSubrueda;
    }

    internal sealed class Rueda
    {
        public string Nombre { get; set; } = "";
        public double AnguloInicial { get; set; } = 90;  // 90 = arriba
        public bool Horario { get; set; } = true;
        // tamaño y color propios (0 o "" = usar los de Apariencia)
        public double Escala { get; set; } = 1.0;
        public double RadioInterior { get; set; } = 0;
        public double RadioExterior { get; set; } = 0;
        public double AnchoAnillo2 { get; set; } = 0;
        public string ColorAcento { get; set; } = "";
        public bool AutoAgrandar { get; set; } = false;   // agrandar el anillo si hay muchos sectores
        public List<Sector> Sectores { get; set; } = new List<Sector>();

        public List<Sector> DelAnillo(int a) => Sectores.Where(s => (s.Anillo >= 2 ? 2 : 1) == a).ToList();
    }

    internal sealed class Contexto
    {
        public string Si { get; set; } = "";             // Seleccion | SinSeleccion | EspacioPapel | EspacioModelo | VentanaGrafica
        public List<string> Tipos { get; set; } = new List<string>();   // DXF: LINE, LWPOLYLINE, TEXT, MTEXT, INSERT, AECC_*...
        public string Rueda { get; set; } = "";
        public int MinObjetos { get; set; } = 0;         // con Seleccion: mínimo de objetos (0 = sin mínimo)
        public int MaxObjetos { get; set; } = 0;         // con Seleccion: máximo de objetos (0 = sin máximo)
        public string TiposTexto
        {
            get => string.Join(", ", Tipos);
            set => Tipos = (value ?? "").Split(new[] { ',', ';', ' ' }, StringSplitOptions.RemoveEmptyEntries)
                                        .Select(x => x.Trim().ToUpperInvariant()).ToList();
        }
    }

    internal sealed class Config
    {
        // --- Teclas
        public bool Activa = true;
        public string Tecla = "Tab";
        public Dictionary<string, string> TeclasExtra = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        public string RuedaPrincipal = "Principal";
        public bool NoAbrirConTextoEscrito = true;
        public List<string> CarpetasRutinas = new List<string>();   // dónde buscar los .lsp de sus rutinas

        // --- Comportamiento
        public string Posicion = "Ventana";     // Ventana | Cursor | Monitor
        public bool CentrarCursor = true;
        public bool RestaurarCursor = true;
        public int MantenerMs = 220;
        public double ZonaMuerta = 30;
        public bool EjecutarAlSalir = false;
        public bool SubruedaAlSalir = true;
        public bool CentroRepiteUltimo = false;
        public bool RuedaDelRatonGira = true;
        public bool EcoComando = true;
        public bool Animacion = true;
        public int AnimacionMs = 110;

        // --- Apariencia
        public string Tema = "Auto";            // Auto | Oscuro | Claro
        public double Escala = 1.0;
        public double RadioInterior = 50;
        public double RadioExterior = 140;
        public double AnchoAnillo2 = 64;
        public double Opacidad = 0.96;
        public string ColorAcento = "#0696D7";
        public string Fuente = "Artifakt Element, Segoe UI";
        public double TamanoTexto = 12;
        public bool MostrarIconos = true;
        public bool MostrarNumeros = true;
        public bool MostrarComando = true;
        public string Etiquetas = "IconoYTexto";   // IconoYTexto | SoloIcono | SoloTexto
        public double TamanoIcono = 22;
        public double Separacion = 2.2;            // separación entre sectores (px)
        public double EmpujeHover = 4;             // cuánto sale el sector señalado (px)
        public bool Sombra = true;
        public bool MostrarCentro = true;          // textos del centro (nombre, comando...)
        // colores propios del tema (vacío = los del tema): Fondo, Sector, Borde, Texto, TextoSuave, Centro, Hover
        public Dictionary<string, string> Colores = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        public List<Contexto> Contextos = new List<Contexto>();
        public List<Rueda> Ruedas = new List<Rueda>();

        public Rueda Buscar(string nombre) =>
            Ruedas.FirstOrDefault(r => string.Equals(r.Nombre, nombre?.Trim(), StringComparison.OrdinalIgnoreCase));

        // =============================================================== archivo

        public static string Carpeta
        {
            get
            {
                string d = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "RuedaCAD");
                Directory.CreateDirectory(d);
                return d;
            }
        }

        public static string Archivo => Path.Combine(Carpeta, "RuedaCAD.json");

        /// <summary>Lee el archivo. Si no existe lo crea con los valores por defecto. Si tiene errores lanza FormatException.</summary>
        public static Config Cargar()
        {
            string f = Archivo;
            if (!File.Exists(f))
            {
                var def = PorDefecto();
                def.Guardar();
                return def;
            }
            return Desde(File.ReadAllText(f, Encoding.UTF8));
        }

        public void Guardar(string ruta = null)
        {
            ruta = ruta ?? Archivo;
            if (File.Exists(ruta))
            {
                try { File.Copy(ruta, ruta + ".bak", true); } catch { }
            }
            File.WriteAllText(ruta, ToJson(), new UTF8Encoding(false));
        }

        // =============================================================== lectura

        public static Config Desde(string json)
        {
            var root = MiniJson.Parse(json) as Dictionary<string, object>;
            if (root == null) throw new FormatException("El archivo debe empezar con { ... }.");
            var c = new Config();
            var t = Obj(root, "Teclas") ?? root;
            var b = Obj(root, "Comportamiento") ?? root;
            var a = Obj(root, "Apariencia") ?? root;

            c.Activa = B(t, "Activa", c.Activa);
            c.Tecla = S(t, "Tecla", c.Tecla);
            c.RuedaPrincipal = S(t, "RuedaPrincipal", S(root, "RuedaPrincipal", c.RuedaPrincipal));
            c.NoAbrirConTextoEscrito = B(t, "NoAbrirConTextoEscrito", c.NoAbrirConTextoEscrito);
            if (root.TryGetValue("CarpetasRutinas", out object cr) && cr is List<object> lcr)
                c.CarpetasRutinas = lcr.OfType<string>().Where(x => !string.IsNullOrWhiteSpace(x)).ToList();
            var ex = Obj(t, "TeclasExtra");
            if (ex != null) foreach (var kv in ex) if (kv.Value is string v) c.TeclasExtra[kv.Key] = v;

            c.Posicion = S(b, "Posicion", c.Posicion);
            c.CentrarCursor = B(b, "CentrarCursor", c.CentrarCursor);
            c.RestaurarCursor = B(b, "RestaurarCursor", c.RestaurarCursor);
            c.MantenerMs = (int)D(b, "MantenerMs", c.MantenerMs);
            c.ZonaMuerta = D(b, "ZonaMuerta", c.ZonaMuerta);
            c.EjecutarAlSalir = B(b, "EjecutarAlSalir", c.EjecutarAlSalir);
            c.SubruedaAlSalir = B(b, "SubruedaAlSalir", c.SubruedaAlSalir);
            c.CentroRepiteUltimo = B(b, "CentroRepiteUltimo", c.CentroRepiteUltimo);
            c.RuedaDelRatonGira = B(b, "RuedaDelRatonGira", c.RuedaDelRatonGira);
            c.EcoComando = B(b, "EcoComando", c.EcoComando);
            c.Animacion = B(b, "Animacion", c.Animacion);
            c.AnimacionMs = (int)D(b, "AnimacionMs", c.AnimacionMs);

            c.Tema = S(a, "Tema", c.Tema);
            c.Escala = Clamp(D(a, "Escala", c.Escala), 0.5, 3);
            c.RadioInterior = Clamp(D(a, "RadioInterior", c.RadioInterior), 20, 200);
            c.RadioExterior = Clamp(D(a, "RadioExterior", c.RadioExterior), c.RadioInterior + 40, 500);
            c.AnchoAnillo2 = Clamp(D(a, "AnchoAnillo2", c.AnchoAnillo2), 30, 200);
            c.Opacidad = Clamp(D(a, "Opacidad", c.Opacidad), 0.3, 1);
            c.ColorAcento = S(a, "ColorAcento", c.ColorAcento);
            c.Fuente = S(a, "Fuente", c.Fuente);
            c.TamanoTexto = Clamp(D(a, "TamanoTexto", c.TamanoTexto), 7, 30);
            c.MostrarIconos = B(a, "MostrarIconos", c.MostrarIconos);
            c.MostrarNumeros = B(a, "MostrarNumeros", c.MostrarNumeros);
            c.MostrarComando = B(a, "MostrarComando", c.MostrarComando);
            c.Etiquetas = S(a, "Etiquetas", c.Etiquetas);
            c.TamanoIcono = Clamp(D(a, "TamanoIcono", c.TamanoIcono), 10, 64);
            c.Separacion = Clamp(D(a, "Separacion", c.Separacion), 0, 20);
            c.EmpujeHover = Clamp(D(a, "EmpujeHover", c.EmpujeHover), 0, 30);
            c.Sombra = B(a, "Sombra", c.Sombra);
            c.MostrarCentro = B(a, "MostrarCentro", c.MostrarCentro);
            var col = Obj(a, "Colores");
            if (col != null) foreach (var kv in col) if (kv.Value is string cv && cv.Trim().Length > 0) c.Colores[kv.Key] = cv.Trim();
            c.ZonaMuerta = Clamp(c.ZonaMuerta, 5, c.RadioInterior);

            if (root.TryGetValue("Contextos", out object ctx) && ctx is List<object> lc)
                foreach (var o in lc.OfType<Dictionary<string, object>>())
                    c.Contextos.Add(new Contexto
                    {
                        Si = S(o, "Si", ""),
                        Rueda = S(o, "Rueda", ""),
                        MinObjetos = (int)D(o, "MinObjetos", 0),
                        MaxObjetos = (int)D(o, "MaxObjetos", 0),
                        Tipos = (o.TryGetValue("Tipos", out object tp) && tp is List<object> tl)
                                ? tl.OfType<string>().Select(x => x.Trim().ToUpperInvariant()).ToList()
                                : new List<string>()
                    });

            if (root.TryGetValue("Ruedas", out object rr) && rr is List<object> lr)
            {
                foreach (var o in lr.OfType<Dictionary<string, object>>())
                {
                    var r = new Rueda
                    {
                        Nombre = S(o, "Nombre", "Rueda " + (c.Ruedas.Count + 1)),
                        AnguloInicial = D(o, "AnguloInicial", 90),
                        Horario = B(o, "Horario", true),
                        Escala = Clamp(D(o, "Escala", 1), 0.3, 3),
                        RadioInterior = D(o, "RadioInterior", 0),
                        RadioExterior = D(o, "RadioExterior", 0),
                        AnchoAnillo2 = D(o, "AnchoAnillo2", 0),
                        ColorAcento = S(o, "ColorAcento", ""),
                        AutoAgrandar = B(o, "AutoAgrandar", false)
                    };
                    if (o.TryGetValue("Sectores", out object ss) && ss is List<object> ls)
                        foreach (var so in ls.OfType<Dictionary<string, object>>())
                        {
                            var s = new Sector
                            {
                                Etiqueta = S(so, "Etiqueta", ""),
                                Comando = S(so, "Comando", ""),
                                Rueda = S(so, "Rueda", ""),
                                Icono = S(so, "Icono", ""),
                                Tecla = S(so, "Tecla", ""),
                                Descripcion = S(so, "Descripcion", ""),
                                Color = S(so, "Color", ""),
                                Anillo = (int)D(so, "Anillo", 1),
                                Lisp = S(so, "Lisp", "")
                            };
                            // compatibilidad con la versión LISP: ">Edicion" abre una rueda
                            if (!s.EsSubrueda && s.Comando.StartsWith(">"))
                            {
                                s.Rueda = s.Comando.Substring(1).Trim();
                                s.Comando = "";
                            }
                            r.Sectores.Add(s);
                        }
                    c.Ruedas.Add(r);
                }
            }
            if (c.Ruedas.Count == 0) c.Ruedas = PorDefecto().Ruedas;
            if (c.Buscar(c.RuedaPrincipal) == null) c.RuedaPrincipal = c.Ruedas[0].Nombre;
            return c;
        }

        private static Dictionary<string, object> Obj(Dictionary<string, object> d, string k) =>
            d.TryGetValue(k, out object v) ? v as Dictionary<string, object> : null;

        private static string S(Dictionary<string, object> d, string k, string def) =>
            d.TryGetValue(k, out object v) && v != null ? Convert.ToString(v, CultureInfo.InvariantCulture) : def;

        private static double D(Dictionary<string, object> d, string k, double def)
        {
            if (!d.TryGetValue(k, out object v) || v == null) return def;
            if (v is double x) return x;
            return double.TryParse(Convert.ToString(v, CultureInfo.InvariantCulture), NumberStyles.Float,
                                   CultureInfo.InvariantCulture, out double y) ? y : def;
        }

        private static bool B(Dictionary<string, object> d, string k, bool def)
        {
            if (!d.TryGetValue(k, out object v) || v == null) return def;
            if (v is bool b) return b;
            if (v is double x) return x != 0;
            var s = Convert.ToString(v).Trim().ToLowerInvariant();
            return s == "si" || s == "sí" || s == "true" || s == "1";
        }

        private static double Clamp(double v, double lo, double hi) => v < lo ? lo : v > hi ? hi : v;

        // =============================================================== escritura

        public string ToJson()
        {
            var w = new StringBuilder();
            string Q(string x) => MiniJson.Quote(x ?? "");
            string N(double x) => MiniJson.Num(x);
            string Bo(bool x) => MiniJson.Bool(x);

            w.AppendLine("// =====================================================================");
            w.AppendLine("//  RuedaCAD - configuración de la rueda de comandos");
            w.AppendLine("//  Lo más cómodo es editarla con el comando WHEELCFG (editor visual).");
            w.AppendLine("//  Se recarga sola al guardar este archivo (AutoCAD abierto incluido).");
            w.AppendLine("//  Se admiten comentarios con // y comas sobrantes al final.");
            w.AppendLine("//  Si hay un error de escritura, AutoCAD lo indica en la línea de comandos");
            w.AppendLine("//  y sigue usando la última configuración válida.");
            w.AppendLine("// =====================================================================");
            w.AppendLine("{");
            w.AppendLine("  \"Teclas\": {");
            w.AppendLine("    \"Activa\": " + Bo(Activa) + ",                 // false = la tecla no abre la rueda (comando WHEELKEY)");
            w.AppendLine("    // Tab | Shift+Tab | Ctrl+Space | F1..F12 | ` | Raton4 | Raton5 (botones laterales del ratón)");
            w.AppendLine("    \"Tecla\": " + Q(Tecla) + ",");
            w.AppendLine("    \"RuedaPrincipal\": " + Q(RuedaPrincipal) + ",");
            w.AppendLine("    // Otras teclas que abren directamente una rueda concreta (sin usar los contextos)");
            w.Append("    \"TeclasExtra\": {");
            w.Append(string.Join(", ", TeclasExtra.Select(kv => Q(kv.Key) + ": " + Q(kv.Value))));
            w.AppendLine("},");
            w.AppendLine("    // No abrir la rueda si ya escribió letras en la línea de comandos (Tab autocompleta)");
            w.AppendLine("    \"NoAbrirConTextoEscrito\": " + Bo(NoAbrirConTextoEscrito));
            w.AppendLine("  },");

            w.AppendLine("  \"Comportamiento\": {");
            w.AppendLine("    \"Posicion\": " + Q(Posicion) + ",           // Ventana (centro de AutoCAD) | Cursor | Monitor");
            w.AppendLine("    \"CentrarCursor\": " + Bo(CentrarCursor) + ",          // lleva el cursor al centro de la rueda al abrirla");
            w.AppendLine("    \"RestaurarCursor\": " + Bo(RestaurarCursor) + ",        // devuelve el cursor a donde estaba al cerrarla");
            w.AppendLine("    \"MantenerMs\": " + MantenerMs + ",              // si mantiene la tecla más de esto, al SOLTARLA se ejecuta el sector");
            w.AppendLine("    \"ZonaMuerta\": " + N(ZonaMuerta) + ",               // radio central (px) donde no se elige nada");
            w.AppendLine("    \"EjecutarAlSalir\": " + Bo(EjecutarAlSalir) + ",       // gesto: ejecutar al sacar el cursor fuera del anillo");
            w.AppendLine("    \"SubruedaAlSalir\": " + Bo(SubruedaAlSalir) + ",        // pasar por fuera de un sector de subrueda la abre");
            w.AppendLine("    \"CentroRepiteUltimo\": " + Bo(CentroRepiteUltimo) + ",    // clic en el centro repite el último sector usado");
            w.AppendLine("    \"RuedaDelRatonGira\": " + Bo(RuedaDelRatonGira) + ",      // la rueda del ratón recorre los sectores");
            w.AppendLine("    \"EcoComando\": " + Bo(EcoComando) + ",             // mostrar el comando en la línea de comandos");
            w.AppendLine("    \"Animacion\": " + Bo(Animacion) + ",");
            w.AppendLine("    \"AnimacionMs\": " + AnimacionMs);
            w.AppendLine("  },");

            w.AppendLine("  \"Apariencia\": {");
            w.AppendLine("    \"Tema\": " + Q(Tema) + ",                 // Auto (sigue a AutoCAD) | Oscuro | Claro");
            w.AppendLine("    \"Escala\": " + N(Escala) + ",                    // agranda o achica toda la rueda");
            w.AppendLine("    \"RadioInterior\": " + N(RadioInterior) + ",");
            w.AppendLine("    \"RadioExterior\": " + N(RadioExterior) + ",");
            w.AppendLine("    \"AnchoAnillo2\": " + N(AnchoAnillo2) + ",            // ancho del segundo anillo (sectores con \"Anillo\": 2)");
            w.AppendLine("    \"Opacidad\": " + N(Opacidad) + ",");
            w.AppendLine("    \"ColorAcento\": " + Q(ColorAcento) + ",       // #RRGGBB");
            w.AppendLine("    \"Fuente\": " + Q(Fuente) + ",");
            w.AppendLine("    \"TamanoTexto\": " + N(TamanoTexto) + ",");
            w.AppendLine("    \"MostrarIconos\": " + Bo(MostrarIconos) + ",");
            w.AppendLine("    \"MostrarNumeros\": " + Bo(MostrarNumeros) + ",");
            w.AppendLine("    \"MostrarComando\": " + Bo(MostrarComando) + ",");
            w.AppendLine("    \"MostrarCentro\": " + Bo(MostrarCentro) + ",          // textos del centro de la rueda");
            w.AppendLine("    \"Etiquetas\": " + Q(Etiquetas) + ",     // IconoYTexto | SoloIcono | SoloTexto");
            w.AppendLine("    \"TamanoIcono\": " + N(TamanoIcono) + ",");
            w.AppendLine("    \"Separacion\": " + N(Separacion) + ",             // espacio entre sectores (px)");
            w.AppendLine("    \"EmpujeHover\": " + N(EmpujeHover) + ",              // cuánto sale el sector señalado (px)");
            w.AppendLine("    \"Sombra\": " + Bo(Sombra) + ",");
            w.AppendLine("    // Colores propios (#RRGGBB o #AARRGGBB); vacío = los del tema.");
            w.AppendLine("    // Claves: Fondo, Sector, Borde, Texto, TextoSuave, Centro, Hover");
            w.Append("    \"Colores\": {");
            w.Append(string.Join(", ", Colores.Select(kv => Q(kv.Key) + ": " + Q(kv.Value))));
            w.AppendLine("}");
            w.AppendLine("  },");

            w.AppendLine("  // Carpetas donde están sus rutinas .lsp. Si un sector usa un comando LISP que aún no está cargado,");
            w.AppendLine("  // RuedaCAD busca el archivo que contiene (defun c:COMANDO ...) aquí, en la ruta de soporte y en las");
            w.AppendLine("  // ubicaciones de confianza, y lo carga antes de ejecutarlo. Use / o \\\\ en las rutas.");
            w.AppendLine("  \"CarpetasRutinas\": [" + string.Join(", ", CarpetasRutinas.Select(Q)) + "],");
            w.AppendLine("  // Qué rueda abre la tecla principal según la situación. Se usa la PRIMERA regla que se cumpla;");
            w.AppendLine("  // si ninguna se cumple, se abre RuedaPrincipal.");
            w.AppendLine("  //   Si: Seleccion | SinSeleccion | EspacioPapel | EspacioModelo | VentanaGrafica");
            w.AppendLine("  //   Tipos (opcional, con Seleccion): todos los objetos seleccionados deben ser de esos tipos DXF");
            w.AppendLine("  //   MinObjetos / MaxObjetos (opcional, con Seleccion): cuántos objetos debe haber seleccionados");
            w.AppendLine("  \"Contextos\": [");
            for (int k = 0; k < Contextos.Count; k++)
            {
                var cx = Contextos[k];
                w.Append("    { \"Si\": " + Q(cx.Si));
                if (cx.Tipos.Count > 0) w.Append(", \"Tipos\": [" + string.Join(", ", cx.Tipos.Select(Q)) + "]");
                if (cx.MinObjetos > 0) w.Append(", \"MinObjetos\": " + cx.MinObjetos);
                if (cx.MaxObjetos > 0) w.Append(", \"MaxObjetos\": " + cx.MaxObjetos);
                w.Append(", \"Rueda\": " + Q(cx.Rueda) + " }");
                w.AppendLine(k < Contextos.Count - 1 ? "," : "");
            }
            w.AppendLine("  ],");

            w.AppendLine("  // Sector: Etiqueta, Comando, y opcionales Icono, Tecla, Descripcion, Anillo (1 o 2), Color, Rueda, Lisp.");
            w.AppendLine("  //   Lisp:    archivo .lsp que define el comando (opcional: si no se indica, se busca solo)");
            w.AppendLine("  //   Comando: \"_LINE\"  |  macro \"_ZOOM;_E;\" (; = Enter)  |  LISP \"(c:CPL)\"  |  su rutina \"HTN\"");
            w.AppendLine("  //   Rueda:   nombre de otra rueda para abrirla como subrueda (en lugar de Comando)");
            w.AppendLine("  //   Icono:   nombre interno (lista en el README), \"path:M4,20 L20,4\" (dibujo 24x24),");
            w.AppendLine("  //            ruta a un .png/.ico, o 1 a 3 letras");
            w.AppendLine("  \"Ruedas\": [");
            for (int k = 0; k < Ruedas.Count; k++)
            {
                var r = Ruedas[k];
                w.AppendLine("    {");
                w.AppendLine("      \"Nombre\": " + Q(r.Nombre) + ",");
                w.AppendLine("      \"AnguloInicial\": " + N(r.AnguloInicial) + ",   // 90 = el primer sector arriba");
                w.AppendLine("      \"Horario\": " + Bo(r.Horario) + ",");
                // tamaño propio de la rueda (0 = el de Apariencia)
                w.AppendLine("      \"Escala\": " + N(r.Escala) + ", \"RadioInterior\": " + N(r.RadioInterior) + ", \"RadioExterior\": " + N(r.RadioExterior) +
                             ", \"AnchoAnillo2\": " + N(r.AnchoAnillo2) + ", \"ColorAcento\": " + Q(r.ColorAcento) + ", \"AutoAgrandar\": " + Bo(r.AutoAgrandar) + ",");
                w.AppendLine("      \"Sectores\": [");
                for (int j = 0; j < r.Sectores.Count; j++)
                {
                    var s = r.Sectores[j];
                    var p = new List<string> { "\"Etiqueta\": " + Q(s.Etiqueta) };
                    if (s.EsSubrueda) p.Add("\"Rueda\": " + Q(s.Rueda));
                    else p.Add("\"Comando\": " + Q(s.Comando));
                    if (!string.IsNullOrEmpty(s.Icono)) p.Add("\"Icono\": " + Q(s.Icono));
                    if (!string.IsNullOrEmpty(s.Tecla)) p.Add("\"Tecla\": " + Q(s.Tecla));
                    if (s.Anillo >= 2) p.Add("\"Anillo\": 2");
                    if (!string.IsNullOrEmpty(s.Color)) p.Add("\"Color\": " + Q(s.Color));
                    if (!string.IsNullOrEmpty(s.Lisp)) p.Add("\"Lisp\": " + Q(s.Lisp));
                    if (!string.IsNullOrEmpty(s.Descripcion)) p.Add("\"Descripcion\": " + Q(s.Descripcion));
                    w.Append("        { " + string.Join(", ", p) + " }");
                    w.AppendLine(j < r.Sectores.Count - 1 ? "," : "");
                }
                w.AppendLine("      ]");
                w.Append("    }");
                w.AppendLine(k < Ruedas.Count - 1 ? "," : "");
            }
            w.AppendLine("  ]");
            w.AppendLine("}");
            return w.ToString();
        }

        // =============================================================== valores por defecto

        private static Sector Sc(string et, string cmd, string ico, string tecla = "", string desc = "", int anillo = 1)
        {
            var m = System.Text.RegularExpressions.Regex.Match(desc ?? "", @"[\w\-]+\.lsp");
            return new Sector { Etiqueta = et, Comando = cmd, Icono = ico, Tecla = tecla, Descripcion = desc, Anillo = anillo,
                                Lisp = m.Success ? m.Value : "" };
        }

        private static Sector Sub(string et, string rueda, string ico = "mas", string tecla = "") =>
            new Sector { Etiqueta = et, Rueda = rueda, Icono = ico, Tecla = tecla };

        public static Config PorDefecto()
        {
            var c = new Config();
            c.Contextos.Add(new Contexto { Si = "Seleccion", Tipos = new List<string> { "TEXT", "MTEXT" }, Rueda = "Textos" });
            c.Contextos.Add(new Contexto { Si = "Seleccion", Rueda = "Edicion" });
            c.Contextos.Add(new Contexto { Si = "EspacioPapel", Rueda = "Presentacion" });

            c.Ruedas.Add(new Rueda
            {
                Nombre = "Principal",
                Sectores = {
                    Sc("Línea", "_LINE", "linea", "L"),
                    Sc("Polilínea", "_PLINE", "polilinea", "P"),
                    Sc("Círculo", "_CIRCLE", "circulo", "C"),
                    Sc("Arco", "_ARC", "arco", "A"),
                    Sc("Texto", "_MTEXT", "texto", "T"),
                    Sc("Sombreado", "_HATCH", "sombreado", "H"),
                    Sc("Cota", "_DIMALIGNED", "cota", "D"),
                    Sub("Mis rutinas", "Mis rutinas", "lisp", "R"),
                    // segundo anillo: utilidades
                    Sc("Zoom Ext", "'_ZOOM;_E;", "zoom", "Z", "Zoom a la extensión del dibujo", 2),
                    Sc("Capas", "_LAYER", "capa", "", "Administrador de capas", 2),
                    Sc("Igualar", "_MATCHPROP", "igualar", "", "Igualar propiedades", 2),
                    Sc("Medir", "_MEASUREGEOM;_D;", "medir", "", "Distancia entre dos puntos", 2),
                    Sc("Área", "_MEASUREGEOM;_AR;", "area", "", "Área", 2),
                    Sc("Bloque", "_INSERT", "bloque", "", "Insertar bloque", 2),
                    Sc("Rectángulo", "_RECTANG", "rectangulo", "", "", 2),
                    new Sector { Etiqueta = "Edición", Rueda = "Edicion", Icono = "mover", Tecla = "E", Anillo = 2 },
                }
            });

            c.Ruedas.Add(new Rueda
            {
                Nombre = "Edicion",
                Sectores = {
                    Sc("Desplazar", "_MOVE", "mover", "M"),
                    Sc("Copiar", "_COPY", "copiar", "C"),
                    Sc("Girar", "_ROTATE", "girar", "G"),
                    Sc("Escala", "_SCALE", "escala", "E"),
                    Sc("Simetría", "_MIRROR", "simetria", "S"),
                    Sc("Desfase", "_OFFSET", "desfase", "O"),
                    Sc("Recortar", "_TRIM", "recortar", "R"),
                    Sc("Alargar", "_EXTEND", "alargar", "X"),
                    Sc("Empalme", "_FILLET", "empalme", "", "", 2),
                    Sc("Unir", "_JOIN", "unir", "", "", 2),
                    Sc("Estirar", "_STRETCH", "estirar", "", "", 2),
                    Sc("Descomponer", "_EXPLODE", "explotar", "", "", 2),
                    Sc("Matriz", "_ARRAYRECT", "matriz", "", "", 2),
                    Sc("Igualar", "_MATCHPROP", "igualar", "", "", 2),
                    Sc("Propiedades", "_PROPERTIES", "propiedades", "", "", 2),
                    Sc("Borrar", "_ERASE", "borrar", "", "", 2),
                }
            });

            c.Ruedas.Add(new Rueda
            {
                Nombre = "Textos",
                Sectores = {
                    Sc("Editar", "_TEXTEDIT", "texto", "E"),
                    Sc("Girar textos", "GIRTXT", "girar", "G", "GirarTextos.lsp"),
                    Sc("Exportar CSV", "EXPTXT", "exportar", "X", "ExportarTextosCSV.lsp"),
                    Sc("Sel. cruce", "SELTXTC", "seleccion", "S", "SelTextosCruce.lsp"),
                    Sc("PGR azul", "TXTPGRAZUL", "color", "A", "TextosPGRAzul.lsp"),
                    Sc("Igualar", "_MATCHPROP", "igualar", "I"),
                    Sc("Propiedades", "_PROPERTIES", "propiedades", "P"),
                    Sub("Edición", "Edicion", "mover"),
                }
            });

            c.Ruedas.Add(new Rueda
            {
                Nombre = "Mis rutinas",
                Escala = 0.9,
                Sectores = {
                    Sc("CPL", "CPL", "capa", "1", "Copiar a capa (CPL.lsp)"),
                    Sc("Hatch tramos", "HTN", "sombreado", "2", "HatchTramos.lsp"),
                    Sc("Extender TN", "EXTTN", "alargar", "3", "ExtenderTN.lsp"),
                    Sc("Ext. segmento", "EXTSEG", "alargar", "4", "ExtenderSegmento.lsp"),
                    Sc("Layouts tramo", "LPT", "presentacion", "5", "LayoutsTramo.lsp"),
                    Sc("Graduar VP", "GVP", "escala", "6", "GraduarViewport.lsp"),
                    Sc("Observación", "OBS", "texto", "7", "Observacion.lsp"),
                    Sc("Trim polilínea", "TRSP", "recortar", "8", "TRSP.lsp"),
                    Sc("Lote regiones", "LOTE", "area", "", "LoteRegiones.lsp", 2),
                    Sc("Unir hatch", "UHT", "sombreado", "", "UnirHatchTramos.lsp", 2),
                    Sc("Línea graduada", "LGRAD", "medir", "", "LineaGraduada.lsp", 2),
                    Sc("Guía lados", "GUIALADOS", "cota", "", "GuiaLados.lsp", 2),
                    Sc("Guía", "GUIAV", "linea", "", "LineaGuia.lsp", 2),
                    Sc("Puntos tramos", "PCT", "punto", "", "PuntosTramos.lsp", 2),
                    Sc("Relleno alc.", "RELLALC3", "sombreado", "", "RellenoAlcantarilla3.lsp", 2),
                    new Sector { Etiqueta = "Volver", Rueda = "Principal", Icono = "volver", Anillo = 2 },
                }
            });

            c.Ruedas.Add(new Rueda
            {
                Nombre = "Presentacion",
                Sectores = {
                    Sc("Ventana", "_MVIEW", "presentacion", "V"),
                    Sc("Graduar VP", "GVP", "escala", "G", "GraduarViewport.lsp"),
                    Sc("Bloquear VP", "_MVIEW;_LOCK;_ON;", "bloqueo", "B"),
                    Sc("Espacio modelo", "_MSPACE", "modelo", "M"),
                    Sc("Espacio papel", "_PSPACE", "papel", "P"),
                    Sc("Zoom Ext", "'_ZOOM;_E;", "zoom", "Z"),
                    Sc("Trazar", "_PLOT", "imprimir", "T"),
                    Sc("Puntos layouts", "PCL", "punto", "C", "PuntosLayouts.lsp"),
                }
            });
            return c;
        }
    }
}
