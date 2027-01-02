// Reglas de vínculo por criterio (sin AutoCAD): qué objetos son la fuente de una celda, cómo se miden y la propuesta preliminar.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace VinculosMetrado
{
    /// <summary>Configuración general del proyecto.</summary>
    public sealed class Config
    {
        public double TolAbs { get; set; } = 0.05;        // diferencia aceptada al comparar con el Excel (directiva de metrados 2.2)
        public double TolRel { get; set; } = 0.001;       // 0.1 % para valores grandes
        public double Factor { get; set; } = 1.0;         // unidades del dibujo a metros (1 = m, 0.01 = cm, 0.001 = mm)
        public double RadioTextos { get; set; } = 10.0;   // radio (m) para "texto cercano"
        public double TolPosicion { get; set; } = 0.01;   // dos objetos a menos de esto cuentan como la misma posición
        public double Tolerancia(double v) => Math.Max(TolAbs, TolRel * Math.Abs(v));
    }

    public enum EstadoRegla { Propuesta = 0, Confirmada = 1 }

    /// <summary>Estado de una celda en la revisión.</summary>
    public enum EstadoDato { SinRegla = 0, Propuesta = 1, Ok = 2, Difiere = 3, SinObjetos = 4 }

    /// <summary>
    /// Regla de una celda: filtros que eligen los objetos fuente, la medida, cómo se combinan y el ajuste.
    /// Los filtros vacíos no filtran. Los handles manuales se suman a lo que cumple el filtro.
    /// </summary>
    public sealed class Regla
    {
        public bool PorCriterio { get; set; } = true;
        public string Dwg { get; set; } = "";              // alias o nombre de archivo DWG (vacío = DWG principal del libro, Multi-DWG)
        public string Capas { get; set; } = "";            // patrones con * y ?, separados por coma; ! niega
        public List<string> Tipos { get; set; } = new List<string>();   // Tipos.* (vacío = todos)
        public List<string> Objetos { get; set; } = new List<string>(); // clases DXF a considerar: DIMENSION, MULTILEADER, INSERT, AECC_* (vacío = todas)
        public string Filtro { get; set; } = "";           // filtros por propiedad separados por ';': "TIPO=ZAP*; Medicion>0.5; Estilo!=*ISO*"
        public string Bloques { get; set; } = "";          // patrones de nombre de bloque
        public string Espacio { get; set; } = "";          // "Model", nombre de layout o patrón
        public List<double[]> Zona { get; set; }           // contorno [x,y] en unidades del dibujo (null = sin zona)
        public string ZonaNombre { get; set; } = "";       // descripción de la zona (por ejemplo, el título de la vista)
        public string TextoCerca { get; set; } = "";       // patrón de texto que debe estar cerca del objeto
        public double RadioTexto { get; set; }             // 0 = el de la configuración
        public bool SoloVisibles { get; set; } = true;     // capa encendida y no inutilizada
        public List<string> Handles { get; set; } = new List<string>();  // objetos elegidos a mano
        public List<string> HandlesRestar { get; set; }                  // handles cuyo valor se resta (p. ej. traslapes o huecos)
        public Medida Medida { get; set; } = Medida.Auto;
        public Agregacion Agregacion { get; set; } = Agregacion.Suma;
        public string Propiedad { get; set; } = "";        // atributo de bloque o propiedad (Medida.Propiedad)
        public double Offset { get; set; }                 // ajuste lineal constante en m sumado antes de Factor (p. ej. -0.80 traslape o -0.10 recubrimiento)
        public double Factor { get; set; } = 1.0;          // multiplicador final (por ejemplo, N° de veces)
        public int Decimales { get; set; } = -1;           // -1 = sin redondeo
        public int Sub { get; set; }                       // 0 = toda la celda; n = n-ésimo número de la fórmula
        /// <summary>Solo listado de objetos de sustento de la celda (fórmulas complejas): no se compara con el Excel ni se escribe.</summary>
        public bool Referencia { get; set; }

        public EstadoRegla Estado { get; set; } = EstadoRegla.Propuesta;
        public string Autor { get; set; } = "";            // usuario, motor, claude
        public string Motivo { get; set; } = "";
        public DateTime Fecha { get; set; } = DateTime.Now;

        public Regla Copia() => Proyecto.ReglaDeJson(Proyecto.ReglaAJson(this));

        /// <summary>Resumen corto para la lista: "3D-02-ZAPATA* · Sólido 3D · Volumen".</summary>
        public string Resumen()
        {
            var p = new List<string>();
            if (!string.IsNullOrWhiteSpace(Dwg)) p.Add("[" + Dwg.Trim() + "]");
            if (Referencia) p.Add("Solo referencia");
            if (PorCriterio)
            {
                if (Capas.Length > 0) p.Add(Capas);
                if (Tipos.Count > 0) p.Add(string.Join("/", Tipos.Select(Tipos_.Nombre)));
                if (Objetos != null && Objetos.Count > 0) p.Add(string.Join("/", Objetos));
                if (!string.IsNullOrWhiteSpace(Filtro)) p.Add("[" + Filtro.Trim() + "]");
                if (Bloques.Length > 0) p.Add("bloque " + Bloques);
                if (ZonaNombre.Length > 0 || Zona != null) p.Add("zona " + (ZonaNombre.Length > 0 ? ZonaNombre : "dibujada"));
                if (TextoCerca.Length > 0) p.Add("cerca de \"" + TextoCerca + "\"");
            }
            if (Handles.Count > 0) p.Add(Handles.Count + " a mano");
            if (HandlesRestar != null && HandlesRestar.Count > 0) p.Add("-" + HandlesRestar.Count + " rest.");
            p.Add(Nombres.De(Medida) + (Agregacion != Agregacion.Suma && Medida != Medida.Conteo ? " (" + Nombres.De(Agregacion) + ")" : ""));
            if (Math.Abs(Offset) > 1e-12) p.Add((Offset > 0 ? "+ " : "- ") + Math.Abs(Offset).ToString("0.###", CultureInfo.CurrentCulture));
            if (Math.Abs(Factor - 1) > 1e-12) p.Add("× " + Factor.ToString("0.###", CultureInfo.CurrentCulture));
            return string.Join(" · ", p);
        }
    }

    /// <summary>Nombres canónicos de tipo de objeto (los pone el conector al leer el dibujo).</summary>
    public static class Tipos_
    {
        public const string Linea = "Linea", Polilinea = "Polilinea", Arco = "Arco", Circulo = "Circulo", Elipse = "Elipse", Spline = "Spline",
            Hatch = "Hatch", Region = "Region", Solido3d = "Solido3d", Bloque = "Bloque", Cota = "Cota", Texto = "Texto", Punto = "Punto", Civil = "Civil",
            Directriz = "Directriz", Otro = "Otro";

        public static readonly string[] Todos = { Linea, Polilinea, Arco, Circulo, Elipse, Spline, Hatch, Region, Solido3d, Bloque, Cota, Texto, Punto, Civil };

        public static string Nombre(string t) => t switch
        {
            Linea => "Línea", Polilinea => "Polilínea", Arco => "Arco", Circulo => "Círculo", Elipse => "Elipse", Spline => "Spline",
            Hatch => "Sombreado", Region => "Región", Solido3d => "Sólido 3D", Bloque => "Bloque", Cota => "Cota", Texto => "Texto",
            Punto => "Punto", Civil => "Civil 3D", _ => t,
        };

        /// <summary>Tipos que tiene sentido medir con cada medida (para proponer).</summary>
        public static List<string> Para(Medida m) => m switch
        {
            Medida.Longitud => new List<string> { Linea, Polilinea, Arco, Spline, Civil },
            Medida.Area => new List<string> { Polilinea, Circulo, Hatch, Region },
            Medida.Volumen => new List<string> { Solido3d, Civil },
            Medida.Conteo => new List<string> { Bloque },
            Medida.Valor => new List<string> { Cota, Texto },
            _ => new List<string>(),
        };
    }

    /// <summary>
    /// Objetos de AutoCAD / Civil 3D que se pueden considerar (clase DXF) y las propiedades que el conector lee de cada uno.
    /// La lista real sale del dibujo (/api/clases); esta es la de referencia cuando no hay conexión.
    /// </summary>
    public static class ClasesCad
    {
        public sealed class Clase
        {
            public string Dxf, Nombre;
            public string[] Propiedades;
            public Clase(string dxf, string nombre, params string[] props) { Dxf = dxf; Nombre = nombre; Propiedades = props; }
        }

        public static readonly Clase[] Todas =
        {
            new Clase("LINE", "Línea", "Longitud", "Angulo", "DeltaZ"),
            new Clase("LWPOLYLINE", "Polilínea", "Longitud", "Area", "Vertices", "Elevacion", "AnchoConstante", "Cerrada"),
            new Clase("POLYLINE", "Polilínea 2D/3D", "Longitud", "Area", "Vertices", "Cerrada"),
            new Clase("ARC", "Arco", "Longitud", "Radio", "AnguloTotal"),
            new Clase("CIRCLE", "Círculo", "Radio", "Diametro", "Longitud", "Area"),
            new Clase("ELLIPSE", "Elipse", "Longitud", "Area"),
            new Clase("SPLINE", "Spline", "Longitud", "Area"),
            new Clase("HATCH", "Sombreado", "Area", "Patron", "Escala"),
            new Clase("REGION", "Región", "Area", "Perimetro"),
            new Clase("3DSOLID", "Sólido 3D", "Volumen", "AreaSuperficie"),
            new Clase("INSERT", "Bloque (inserción)", "Nombre del bloque", "Atributos", "Propiedades dinámicas", "EscalaX", "EscalaY", "EscalaZ", "Rotacion"),
            new Clase("DIMENSION", "Cota (todas)", "Medicion", "TextoCota", "EstiloCota", "TipoCota"),
            new Clase("MULTILEADER", "Directriz múltiple", "Texto", "Valor", "Bloque", "EstiloDirectriz"),
            new Clase("LEADER", "Directriz", "Vertices"),
            new Clase("TEXT", "Texto", "Texto", "Valor", "Altura", "Estilo"),
            new Clase("MTEXT", "Texto de líneas múltiples", "Texto", "Valor", "Altura", "Estilo"),
            new Clase("ATTDEF", "Definición de atributo", "Etiqueta", "Texto"),
            new Clase("POINT", "Punto", "Z"),
            new Clase("ACAD_TABLE", "Tabla", "Filas", "Columnas"),
            new Clase("AECC_ALIGNMENT", "Civil 3D: alineamiento", "Length", "StartingStation", "EndingStation", "Name"),
            new Clase("AECC_PROFILE", "Civil 3D: perfil", "Length", "Name"),
            new Clase("AECC_TIN_SURFACE", "Civil 3D: superficie TIN", "Area2D", "Area3D", "Name"),
            new Clase("AECC_TIN_VOLUME_SURFACE", "Civil 3D: superficie de volumen", "Corte", "Relleno", "Neto", "Name"),
            new Clase("AECC_CORRIDOR", "Civil 3D: obra lineal", "Name"),
            new Clase("AECC_FEATURE_LINE", "Civil 3D: línea característica", "Length2D", "Length3D", "Name"),
            new Clase("AECC_PARCEL", "Civil 3D: parcela", "Area", "Perimeter", "Name"),
            new Clase("AECC_PIPE", "Civil 3D: tubería", "Length2D", "Length3D", "InnerDiameterOrWidth", "Name"),
            new Clase("AECC_STRUCTURE", "Civil 3D: estructura", "Name", "SumpDepth"),
            new Clase("AECC_COGO_POINT", "Civil 3D: punto COGO", "Elevation", "RawDescription", "PointNumber"),
        };

        public static string Nombre(string dxf) => Todas.FirstOrDefault(c => c.Dxf.Equals(dxf, StringComparison.OrdinalIgnoreCase))?.Nombre ?? dxf;
    }

    /// <summary>Un objeto del dibujo tal como lo informa el conector (medidas en unidades del dibujo).</summary>
    public sealed class Candidato
    {
        public string Handle { get; set; } = "";
        public string Tipo { get; set; } = "";             // Tipos_.*
        public string Clase { get; set; } = "";            // clase DXF o .NET (para Civil 3D)
        public string Capa { get; set; } = "";
        public string Bloque { get; set; } = "";
        public string Espacio { get; set; } = "Model";
        public double X { get; set; }
        public double Y { get; set; }
        public bool Visible { get; set; } = true;
        public bool Cerrada { get; set; }
        public double? Longitud { get; set; }
        public double? Area { get; set; }
        public double? Volumen { get; set; }
        public double? Valor { get; set; }                 // valor de cota o número de un texto
        public string Texto { get; set; } = "";            // contenido si es texto (para "texto cercano")
        public Dictionary<string, string> Propiedades { get; set; }   // atributos de bloque y propiedades leídas

        /// <summary>Texto que se ve en el objeto (el reemplazado de una cota, aunque tenga &lt;&gt;), sin códigos de MText y corto, para su ficha.</summary>
        public string TextoParaFicha(int largo = 160)
        {
            var t = !string.IsNullOrEmpty(Texto) ? Texto : Propiedades != null && Propiedades.TryGetValue("TextoCota", out var tc) ? tc : "";
            if (string.IsNullOrEmpty(t)) return "";
            t = Regex.Replace(Regex.Replace(t, @"\\[A-Za-z][^;\\{}]*;|\\P|[{}]", " "), @"\s+", " ").Trim();
            return t.Length > largo ? t.Substring(0, largo) + "…" : t;
        }

        public double? Medir(Medida m, string propiedad, double factor)
        {
            switch (m)
            {
                case Medida.Longitud: return Longitud * factor;
                case Medida.Area: return Area * factor * factor;
                case Medida.Volumen: return Volumen * factor * factor * factor;
                case Medida.Valor: return Valor;
                case Medida.Propiedad:
                    return Motor.NumeroEnTexto(FiltroPropiedades.Leer(this, propiedad ?? ""));
                default: return null;
            }
        }
    }

    public sealed class ResultadoRegla
    {
        public readonly List<Candidato> Objetos = new List<Candidato>();
        public double? Valor;
        public int Posiciones;
        public int SinMedida;                 // objetos que cumplen pero no tienen la medida pedida
        public readonly List<string> Avisos = new List<string>();
        public Medida Medida;
    }

    public static class Motor
    {
        /// <summary>false = los criterios de búsqueda (capas, clases, filtros, bloques, zona, texto cercano) no eligen objetos:
        /// solo cuentan los elegidos a mano. Lo apaga el complemento de Excel mientras la sección «Criterio de la regla» está desactivada.</summary>
        public static bool CriteriosActivos = true;

        // ======================================================= evaluar una regla

        /// <summary>Objetos que cumplen la regla y su medida combinada (en metros).</summary>
        public static ResultadoRegla Evaluar(Regla r, IList<Candidato> todos, Config cfg, Medida porDefecto = Medida.Valor,
                                             Func<double, double, double, IEnumerable<Candidato>> textosCerca = null)
        {
            cfg = cfg ?? new Config();
            var res = new ResultadoRegla { Medida = r.Medida == Medida.Auto ? porDefecto : r.Medida };
            var manuales = new HashSet<string>(r.Handles ?? new List<string>(), StringComparer.OrdinalIgnoreCase);
            var restados = new HashSet<string>(r.HandlesRestar ?? Enumerable.Empty<string>(), StringComparer.OrdinalIgnoreCase);
            var capas = Patron.Compilar(r.Capas);
            var bloques = Patron.Compilar(r.Bloques);
            var espacio = Patron.Compilar(r.Espacio);
            var texto = Patron.Compilar(r.TextoCerca);
            double radio = (r.RadioTexto > 0 ? r.RadioTexto : cfg.RadioTextos) / (cfg.Factor > 0 ? cfg.Factor : 1);
            var tipos = new HashSet<string>(r.Tipos ?? new List<string>(), StringComparer.OrdinalIgnoreCase);
            var clases = Patron.Compilar(r.Objetos == null || r.Objetos.Count == 0 ? null : string.Join(",", r.Objetos));
            var filtro = FiltroPropiedades.Compilar(r.Filtro);
            bool hayCriterio = CriteriosActivos && r.PorCriterio && (capas != null || bloques != null || tipos.Count > 0 || r.Zona != null || texto != null || espacio != null
                                                 || clases != null || filtro != null);

            foreach (var c in todos)
            {
                bool ok = manuales.Contains(c.Handle) || restados.Contains(c.Handle);
                if (!ok && hayCriterio)
                {
                    ok = (capas == null || capas(c.Capa))
                         && (tipos.Count == 0 || tipos.Contains(c.Tipo))
                         && (clases == null || clases(c.Clase))
                         && (filtro == null || filtro(c))
                         && (bloques == null || bloques(c.Bloque))
                         && (espacio == null || espacio(c.Espacio))
                         && (!r.SoloVisibles || c.Visible)
                         && (r.Zona == null || DentroDe(r.Zona, c.X, c.Y));
                    if (ok && texto != null)
                    {
                        var cerca = textosCerca?.Invoke(c.X, c.Y, radio) ?? Enumerable.Empty<Candidato>();
                        ok = cerca.Any(t => t.Handle != c.Handle && texto(t.Texto));
                    }
                }
                if (ok) res.Objetos.Add(c);
            }
            if (!hayCriterio && manuales.Count == 0 && restados.Count == 0) res.Avisos.Add("La regla no tiene criterio ni objetos elegidos.");

            var valores = new List<double>();
            foreach (var c in res.Objetos)
            {
                var v = c.Medir(res.Medida, r.Propiedad, cfg.Factor);
                if (v == null) res.SinMedida++;
                else valores.Add(restados.Contains(c.Handle) && !manuales.Contains(c.Handle) ? -v.Value : v.Value);
            }
            res.Posiciones = Posiciones(res.Objetos, cfg.TolPosicion);
            var ag = res.Medida == Medida.Conteo ? Agregacion.Conteo : r.Agregacion;
            if (res.Medida == Medida.Conteo) res.Valor = res.Posiciones;
            else res.Valor = Comparar.Agregar(valores, ag, res.Posiciones);
            if (res.Valor != null)
            {
                if (Math.Abs(r.Offset) > 1e-12) res.Valor += r.Offset;
                res.Valor *= r.Factor;
                if (r.Decimales >= 0) res.Valor = Math.Round(res.Valor.Value, r.Decimales, MidpointRounding.AwayFromZero);
            }
            if (res.SinMedida > 0 && res.Medida != Medida.Conteo)
                res.Avisos.Add(res.SinMedida + " objeto(s) sin " + Nombres.De(res.Medida).ToLowerInvariant() + " (no suman).");
            if (res.Objetos.Count > 0 && res.Medida == Medida.Conteo && res.Posiciones < res.Objetos.Count)
                res.Avisos.Add((res.Objetos.Count - res.Posiciones) + " objeto(s) superpuestos se contaron una sola vez.");
            return res;
        }

        /// <summary>Posiciones distintas (directiva de metrados 1.2: un elemento dibujado con varios objetos se cuenta una vez).</summary>
        public static int Posiciones(IEnumerable<Candidato> cs, double tol)
        {
            var vistos = new List<(double x, double y)>();
            foreach (var c in cs)
                if (!vistos.Any(p => Math.Abs(p.x - c.X) <= tol && Math.Abs(p.y - c.Y) <= tol)) vistos.Add((c.X, c.Y));
            return vistos.Count;
        }

        public static bool DentroDe(IList<double[]> poli, double x, double y)
        {
            if (poli == null || poli.Count < 3) return false;
            bool dentro = false;
            for (int i = 0, j = poli.Count - 1; i < poli.Count; j = i++)
            {
                double xi = poli[i][0], yi = poli[i][1], xj = poli[j][0], yj = poli[j][1];
                if ((yi > y) != (yj > y) && x < (xj - xi) * (y - yi) / (yj - yi + 1e-300) + xi) dentro = !dentro;
            }
            return dentro;
        }

        // ======================================================= propuesta preliminar por criterio

        /// <summary>
        /// Propone una regla para un dato según criterio: la medida sale de la columna, las capas del catálogo
        /// de NomCapas (partida + medición) o, si no hay, de las capas del dibujo con nombre afín, y el texto
        /// cercano del grupo de filas (ESTRIBO IZQUIERDO...). No mira el valor que ya tiene el Excel.
        /// </summary>
        public static Regla Proponer(DatoXl d, Catalogo cat, IEnumerable<string> capasDibujo, IEnumerable<string> bloquesDibujo,
                                     IEnumerable<string> textosDibujo = null)
        {
            var med = d.MedidaSugerida;
            var r = new Regla { Medida = med, Sub = d.Sub, Autor = "motor", Estado = EstadoRegla.Propuesta, Agregacion = med == Medida.Conteo ? Agregacion.Conteo : Agregacion.Suma };
            var motivos = new List<string> { "columna " + (d.Encabezado.Length > 0 ? d.Encabezado : "?") + (d.Unidad.Length > 0 ? " (" + d.Unidad + ")" : "") + " → " + Nombres.De(med).ToLowerInvariant() };
            r.Tipos = Tipos_.Para(med);
            var capas = (capasDibujo ?? Enumerable.Empty<string>()).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            var codigos = d.Partida?.Codigos.ToList() ?? new List<string>();
            var contexto = d.Elemento + " " + d.Grupo + " " + d.Partida?.Nombre;

            // 1) catálogo: capas del dibujo cuya partida es la de la celda
            var delCatalogo = new List<string>();
            if (cat != null)
                foreach (var capa in capas)
                {
                    var info = cat.Buscar(capa);
                    if (info != null && codigos.Any(c => string.Equals(c, info.Value.partida, StringComparison.OrdinalIgnoreCase))) delCatalogo.Add(capa);
                }
            // si hay varias, se prefieren las que además nombran el elemento
            if (delCatalogo.Count > 1)
            {
                var afines = delCatalogo.Where(c => Afinidad(Analizador.Normal(c), d.Elemento + " " + d.Grupo) > 0).ToList();
                if (afines.Count > 0) delCatalogo = afines;
            }
            if (delCatalogo.Count > 0)
            {
                r.Capas = string.Join(", ", delCatalogo.Take(6));
                motivos.Add("catálogo NomCapas: capa(s) de la partida " + string.Join("/", codigos));
            }
            else
            {
                // 2) capas del dibujo con nombre afín al elemento o a la partida
                var afin = capas.Select(c => (c, a: Afinidad(Analizador.Normal(c), contexto))).Where(x => x.a > 0)
                                .OrderByDescending(x => x.a).ThenBy(x => x.c.Length).ToList();
                if (afin.Count > 0)
                {
                    int mejor = afin[0].a;
                    r.Capas = string.Join(", ", afin.Where(x => x.a == mejor).Select(x => x.c).Take(4));
                    motivos.Add("capa con nombre afín a \"" + contexto.Trim() + "\"");
                }
                else motivos.Add("sin capa afín: falta elegir capas u objetos");
            }

            // 3) conteo: bloques con nombre afín
            if (med == Medida.Conteo && bloquesDibujo != null)
            {
                var bl = bloquesDibujo.Distinct(StringComparer.OrdinalIgnoreCase)
                    .Select(b => (b, a: Afinidad(Analizador.Normal(b), contexto))).Where(x => x.a > 0).OrderByDescending(x => x.a).ToList();
                if (bl.Count > 0)
                {
                    r.Bloques = string.Join(", ", bl.Where(x => x.a == bl[0].a).Select(x => x.b).Take(4));
                    motivos.Add("bloque con nombre afín");
                }
            }

            // 4) zona por texto: el grupo de filas suele ser el título de la vista (ESTRIBO IZQUIERDO, ALERO...)
            if (d.Grupo.Length > 0 && textosDibujo != null)
            {
                var g = Analizador.Normal(d.Grupo);
                var t = textosDibujo.FirstOrDefault(x => Analizador.Normal(x).Contains(g));
                if (t != null) { r.TextoCerca = "*" + d.Grupo.Trim() + "*"; motivos.Add("cerca del texto \"" + t.Trim() + "\""); }
            }
            r.Motivo = string.Join("; ", motivos);
            return r;
        }

        // ======================================================= utilidades

        static readonly Dictionary<string, string[]> Sinonimos = new Dictionary<string, string[]>
        {
            ["exc"] = new[] { "excavacion", "excav" }, ["conc"] = new[] { "concreto" }, ["encf"] = new[] { "encofrado" },
            ["enc"] = new[] { "encofrado" }, ["rell"] = new[] { "relleno", "rellenos" }, ["zap"] = new[] { "zapata", "zapatas" },
            ["est"] = new[] { "estribo", "estribos" }, ["ale"] = new[] { "alero", "aleros" }, ["ver"] = new[] { "vereda", "veredas" },
            ["bar"] = new[] { "baranda" }, ["sum"] = new[] { "sumidero", "sumideros" }, ["mac"] = new[] { "asfaltico", "asfalto" },
            ["sol"] = new[] { "solado" }, ["dem"] = new[] { "demolicion" }, ["acero"] = new[] { "refuerzo" }, ["apo"] = new[] { "apoyo", "apoyos" },
            ["jun"] = new[] { "junta" }, ["nj"] = new[] { "jersey" }, ["sube"] = new[] { "subestructura" }, ["supe"] = new[] { "superestructura" },
        };

        static readonly HashSet<string> Vacias = new HashSet<string> { "del", "los", "las", "para", "con", "por", "tipo", "eje", "puente", "partida", "total", "clase" };

        /// <summary>Cuántas palabras (3 letras o más) de a aparecen en b, por prefijo o sinónimo.</summary>
        public static int Afinidad(string aNormal, string b)
        {
            var ta = Palabras(aNormal);
            var tb = Palabras(Analizador.Normal(b));
            if (ta.Count == 0 || tb.Count == 0) return 0;
            int n = 0;
            foreach (var x in ta)
            {
                bool ok = tb.Any(y => y.StartsWith(x) || x.StartsWith(y));
                if (!ok && Sinonimos.TryGetValue(x, out var sin)) ok = tb.Any(y => sin.Any(z => y.StartsWith(z) || z.StartsWith(y)));
                if (ok) n++;
            }
            return n;
        }

        static List<string> Palabras(string s)
        {
            var sb = new StringBuilder();
            foreach (var ch in s) sb.Append(char.IsLetter(ch) ? ch : ' ');
            return sb.ToString().Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries).Where(w => w.Length >= 3 && !Vacias.Contains(w)).Distinct().ToList();
        }

        /// <summary>Número dentro de un texto: "L=7.36 m" → 7.36; "50,54" → 50.54.</summary>
        public static double? NumeroEnTexto(string t)
        {
            if (string.IsNullOrWhiteSpace(t)) return null;
            var s = Regex.Replace(t, @"\\[A-Za-z][^;\\{}]*;|\\P|[{}]", " ");
            var m = Regex.Match(s, @"(?<![\w.])-?\d+(?:[.,]\d+)?");
            if (!m.Success) return null;
            return double.TryParse(m.Value.Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out double v) ? v : (double?)null;
        }

        static readonly Regex ReVarRango = new Regex(
            @"(?:VAR(?:IABLE)?\.?\s*[:=]?\s*)?(\d+(?:[.,]\d+)?|<>)\s*(?:-|–|—|\ba\b)\s*(\d+(?:[.,]\d+)?|<>)",
            RegexOptions.IgnoreCase | RegexOptions.Compiled);

        /// <summary>
        /// Extrae mínimo, máximo y promedio de una cota o texto con rango variable:
        /// "VAR 0.65-0.80" → (0.65, 0.80, 0.725); "VAR 4.55-&lt;&gt;" con medición 4.75 → (4.55, 4.75, 4.65); "Variable 1,3-5" → (1.3, 5.0, 3.15).
        /// </summary>
        public static (double min, double max, double promedio)? RangoVariable(string texto, double? medicionCota = null)
        {
            if (string.IsNullOrWhiteSpace(texto)) return null;
            var limpio = Regex.Replace(texto, @"\\[A-Za-z][^;\\{}]*;|\\P|[{}]", " ");
            var m = ReVarRango.Match(limpio);
            if (!m.Success) return null;
            double? ParseExtremo(string g)
            {
                if (g == "<>") return medicionCota;
                return double.TryParse(g.Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out double x) ? x : (double?)null;
            }
            var a = ParseExtremo(m.Groups[1].Value);
            var b = ParseExtremo(m.Groups[2].Value);
            if (a == null || b == null) return null;
            double min = Math.Min(a.Value, b.Value), max = Math.Max(a.Value, b.Value);
            return (min, max, (min + max) / 2.0);
        }
    }

    /// <summary>
    /// Filtros por propiedad del objeto: cláusulas separadas por ';'. Cada una es "Nombre op valor" con op = (=, !=, &gt;, &lt;, &gt;=, &lt;=).
    /// Con = y != el valor es un patrón (* ? , !). Nombres especiales: Capa, Bloque, Clase, Tipo, Espacio, Texto, Longitud, Area, Volumen, Valor.
    /// </summary>
    public static class FiltroPropiedades
    {
        static readonly Regex Clausula = new Regex(@"^\s*(.+?)\s*(>=|<=|!=|=|>|<)\s*(.*?)\s*$");

        public static string Leer(Candidato c, string nombre)
        {
            // primero las propiedades del objeto (atributos, Civil 3D…), luego los nombres generales
            if (c.Propiedades != null)
            {
                if (c.Propiedades.TryGetValue(nombre, out var pv)) return pv;
                var nn = Analizador.Normal(nombre);
                foreach (var kv in c.Propiedades) if (Analizador.Normal(kv.Key) == nn) return kv.Value;
            }
            switch (Analizador.Normal(nombre))
            {
                case "capa": return c.Capa;
                case "bloque": return c.Bloque;
                case "clase": return c.Clase;
                case "tipo": return c.Tipo;
                case "espacio": return c.Espacio;
                case "texto": return c.Texto;
                case "longitud": return c.Longitud?.ToString(CultureInfo.InvariantCulture);
                case "area": return c.Area?.ToString(CultureInfo.InvariantCulture);
                case "volumen": return c.Volumen?.ToString(CultureInfo.InvariantCulture);
                case "valor": return c.Valor?.ToString(CultureInfo.InvariantCulture);
                case "promediovariable":
                case "minvariable":
                case "maxvariable":
                    {
                        double? med = null;
                        if (c.Propiedades != null && c.Propiedades.TryGetValue("Medicion", out var ms)) med = Motor.NumeroEnTexto(ms);
                        var txt = !string.IsNullOrEmpty(c.Texto) ? c.Texto : (c.Propiedades != null && c.Propiedades.TryGetValue("TextoCota", out var tc) ? tc : "");
                        var rv = Motor.RangoVariable(txt, med ?? c.Valor);
                        if (rv == null) return null;
                        var n2 = Analizador.Normal(nombre);
                        double val = n2 == "minvariable" ? rv.Value.min : n2 == "maxvariable" ? rv.Value.max : rv.Value.promedio;
                        return val.ToString(CultureInfo.InvariantCulture);
                    }
            }
            return null;
        }

        public static Func<Candidato, bool> Compilar(string filtro)
        {
            if (string.IsNullOrWhiteSpace(filtro)) return null;
            var conds = new List<Func<Candidato, bool>>();
            foreach (var parte in filtro.Split(';'))
            {
                if (parte.Trim().Length == 0) continue;
                var m = Clausula.Match(parte);
                if (!m.Success) throw new FormatException("Filtro no válido: \"" + parte.Trim() + "\". Usa Nombre=valor, Nombre>n…");
                string nombre = m.Groups[1].Value, op = m.Groups[2].Value, val = m.Groups[3].Value;
                if (op == "=" || op == "!=")
                {
                    var p = Patron.Compilar(val.Length == 0 ? "=" : val);
                    bool neg = op == "!=";
                    conds.Add(c => { var x = Leer(c, nombre) ?? ""; bool ok = p == null ? x.Length == 0 : p(x); return neg ? !ok : ok; });
                }
                else
                {
                    if (!double.TryParse(val.Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out double n))
                        throw new FormatException("Filtro no válido: \"" + parte.Trim() + "\" (se esperaba un número).");
                    conds.Add(c =>
                    {
                        var x = Motor.NumeroEnTexto(Leer(c, nombre));
                        if (x == null) return false;
                        return op switch { ">" => x > n, "<" => x < n, ">=" => x >= n, _ => x <= n };
                    });
                }
            }
            return conds.Count == 0 ? null : c => conds.All(f => f(c));
        }
    }

    /// <summary>Patrones de búsqueda (directiva 5.3): comodines * y ?, varios con coma, ! niega, = exacto; sin mayúsculas ni tildes.</summary>
    public static class Patron
    {
        public static Func<string, bool> Compilar(string patrones)
        {
            if (string.IsNullOrWhiteSpace(patrones)) return null;
            var si = new List<Regex>();
            var no = new List<Regex>();
            foreach (var p0 in patrones.Split(new[] { ',', ';' }, StringSplitOptions.RemoveEmptyEntries))
            {
                var p = p0.Trim();
                bool neg = p.StartsWith("!");
                if (neg) p = p.Substring(1).Trim();
                if (p.Length == 0) continue;
                string rx;
                if (p.StartsWith("=")) rx = "^" + Regex.Escape(Analizador.Normal(p.Substring(1))) + "$";
                else if (p.Contains("*") || p.Contains("?")) rx = "^" + Regex.Escape(Analizador.Normal(p)).Replace("\\*", ".*").Replace("\\?", ".") + "$";
                else rx = "^" + Regex.Escape(Analizador.Normal(p)) + "$";
                (neg ? no : si).Add(new Regex(rx, RegexOptions.CultureInvariant));
            }
            if (si.Count == 0 && no.Count == 0) return null;
            return s =>
            {
                var n = Analizador.Normal(s ?? "");
                return (si.Count == 0 || si.Any(r => r.IsMatch(n))) && !no.Any(r => r.IsMatch(n));
            };
        }
    }

    public static class Comparar
    {
        public static EstadoDato Estado(double excel, double? medido, Regla r, Config cfg)
        {
            if (r == null) return EstadoDato.SinRegla;
            if (medido == null) return EstadoDato.SinObjetos;
            if (r.Estado == EstadoRegla.Propuesta) return EstadoDato.Propuesta;
            if (r.Referencia) return EstadoDato.Ok;     // listado de sustento: tiene objetos, no se compara la suma con la fórmula
            return Math.Abs(medido.Value - excel) <= cfg.Tolerancia(excel) ? EstadoDato.Ok : EstadoDato.Difiere;
        }

        public static string Texto(EstadoDato e) => e switch
        {
            EstadoDato.Ok => "✔ OK", EstadoDato.Difiere => "≠ Difiere", EstadoDato.Propuesta => "? Propuesta",
            EstadoDato.SinObjetos => "⚠ Sin objetos", _ => "○ Sin regla",
        };

        public static string Hex(EstadoDato e) => e switch
        {
            EstadoDato.Ok => "#4CAF50", EstadoDato.Difiere => "#E05A4F", EstadoDato.Propuesta => "#D9A400",
            EstadoDato.SinObjetos => "#E8823D", _ => "#8A939E",
        };

        public static short Aci(EstadoDato e) => e switch
        {
            EstadoDato.Ok => 3, EstadoDato.Difiere => 1, EstadoDato.Propuesta => 2, EstadoDato.SinObjetos => 30, _ => 8,
        };

        public static double? Agregar(IList<double> valores, Agregacion a, int posiciones)
        {
            if (a == Agregacion.Conteo) return posiciones;
            if (valores == null || valores.Count == 0) return null;
            return a switch { Agregacion.Promedio => valores.Average(), Agregacion.Maximo => valores.Max(), _ => valores.Sum() };
        }

        public static string Diferencia(double excel, double? medido)
        {
            if (medido == null) return "";
            var d = medido.Value - excel;
            var s = (d >= 0 ? "+" : "") + d.ToString("N2", CultureInfo.CurrentCulture);
            if (Math.Abs(excel) > 1e-9) s += " (" + (d >= 0 ? "+" : "") + (d / excel * 100).ToString("N1", CultureInfo.CurrentCulture) + " %)";
            return s;
        }
    }

    /// <summary>Catálogo de NomCapas: qué partida, unidad y medición corresponde a cada capa.</summary>
    public sealed class Catalogo
    {
        sealed class Entrada { public string[] Patron; public string Partida, Unidad, Medicion; public int Peso; }
        readonly List<Entrada> reglas = new List<Entrada>();
        public int Cantidad => reglas.Count;
        public string Ruta;

        public static Catalogo Leer(string texto)
        {
            var c = new Catalogo();
            var lineas = texto.Replace("\r", "").Split('\n');
            var cab = lineas[0].Split(';').Select(x => Analizador.Normal(x)).ToList();
            int iCod = cab.IndexOf("codigo"), iPar = cab.IndexOf("partida"), iUnd = cab.IndexOf("unidad"), iMed = cab.IndexOf("medicion");
            if (iCod < 0 || iPar < 0) return c;
            foreach (var l in lineas.Skip(1))
            {
                if (l.Trim().Length == 0 || l.StartsWith("#")) continue;
                var p = l.Split(';');
                string Campo(int i) => i >= 0 && i < p.Length ? p[i].Trim() : "";
                if (Campo(iPar).Length == 0) continue;
                var pat = Campo(iCod).ToUpperInvariant().Split('-');
                c.reglas.Add(new Entrada { Patron = pat, Partida = Campo(iPar), Unidad = Campo(iUnd), Medicion = Campo(iMed), Peso = pat.Count(x => x != "*") * 10 + pat.Length });
            }
            return c;
        }

        public static Catalogo LeerArchivo(string ruta)
        {
            var b = File.ReadAllBytes(ruta);
            string t;
            try { t = new UTF8Encoding(false, true).GetString(b).TrimStart('﻿'); }
            catch (DecoderFallbackException) { t = Encoding.GetEncoding(28591).GetString(b); }   // Latin-1 (también en .NET Framework, AutoCAD 2024)
            var c = Leer(t);
            c.Ruta = ruta;
            return c;
        }

        public (string partida, string unidad, string medicion)? Buscar(string capa)
        {
            if (string.IsNullOrEmpty(capa)) return null;
            var seg = capa.ToUpperInvariant().Split('-');
            Entrada mejor = null;
            foreach (var r in reglas)
            {
                if (r.Patron.Length > seg.Length) continue;
                bool ok = true;
                for (int i = 0; i < r.Patron.Length && ok; i++) ok = r.Patron[i] == "*" || r.Patron[i] == seg[i];
                if (ok && (mejor == null || r.Peso > mejor.Peso)) mejor = r;
            }
            if (mejor == null) return null;
            var partida = mejor.Partida;
            if (partida.Contains("<X>"))
            {
                var letra = seg.Length > mejor.Patron.Length ? seg[mejor.Patron.Length] : "?";
                partida = partida.Replace("<X>", letra.Length <= 3 ? letra : "?");
            }
            return (partida, mejor.Unidad, mejor.Medicion);
        }
    }
}
