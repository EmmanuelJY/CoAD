using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using Autodesk.AutoCAD.Colors;
using Autodesk.AutoCAD.DatabaseServices;

namespace FiltroSel
{
    /// Una propiedad por la que se puede filtrar (una pestaña del cuadro).
    public sealed class Propiedad
    {
        public string Clave, Nombre;
        public string[] Valores;      // valores distintos, ordenados
        public bool[] Marcado;        // valor marcado (pasa el filtro)
        public int[] Total;           // objetos con ese valor
        public int[] EnResultado;     // objetos con ese valor que cumplen los demas filtros
        public bool Activa;           // la propiedad participa en el filtro

        public int NumMarcados { get { int n = 0; foreach (var b in Marcado) if (b) n++; return n; } }
        public bool TodoMarcado => Marcado.All(b => b);

        // Filtro que viene de otro dibujo o de una lectura anterior (ventana independiente)
        public HashSet<string> Extra = new HashSet<string>(StringComparer.Ordinal);   // valores marcados que aqui no existen
        public bool Restringe;        // aunque todo lo visible este marcado, los valores no vistos no pasan
        public bool Filtra => Activa && (Restringe || !TodoMarcado);

        /// El usuario cambio las marcas: la propiedad pasa a filtrar.
        public void Cambiada()
        {
            Activa = true;
            if (TodoMarcado) { Restringe = false; Extra.Clear(); }
            else if (NumMarcados == 0) Extra.Clear();
        }
    }

    /// Estado de un filtro para repetirlo (FSELR / boton "Ultimo filtro").
    public sealed class EstadoFiltro
    {
        public Dictionary<string, HashSet<string>> Marcados = new Dictionary<string, HashSet<string>>();
        public bool Invertir;
        public bool Vacio => Marcados.Count == 0 && !Invertir;
    }

    public sealed class Modelo
    {
        public const string NA = "(no aplica)";
        public ObjectId[] Ids;
        public List<Propiedad> Props = new List<Propiedad>();
        public int[][] Val;            // [propiedad][objeto] -> indice del valor
        public bool[] Pasa;
        public bool Invertir;
        public int Resultado;          // objetos que se seleccionaran (ya considera Invertir)

        // ------------------------------------------------------------ filtro
        public void Recalcular()
        {
            int n = Ids.Length, P = Props.Count, cumplen = 0;
            foreach (var p in Props) Array.Clear(p.EnResultado, 0, p.EnResultado.Length);
            var act = Props.Select(p => p.Filtra).ToArray();
            for (int i = 0; i < n; i++)
            {
                int fallos = 0, fp = -1;
                for (int p = 0; p < P; p++)
                {
                    if (act[p] && !Props[p].Marcado[Val[p][i]]) { fallos++; fp = p; if (fallos > 1) break; }
                }
                Pasa[i] = fallos == 0;
                if (fallos == 0) { cumplen++; for (int p = 0; p < P; p++) Props[p].EnResultado[Val[p][i]]++; }
                else if (fallos == 1) Props[fp].EnResultado[Val[fp][i]]++;
            }
            Resultado = Invertir ? n - cumplen : cumplen;
        }

        public ObjectId[] Seleccion()
        {
            var l = new List<ObjectId>(Resultado);
            for (int i = 0; i < Ids.Length; i++) if (Pasa[i] != Invertir) l.Add(Ids[i]);
            return l.ToArray();
        }

        public void Restablecer()
        {
            foreach (var p in Props) { p.Activa = p.Restringe = false; p.Extra.Clear(); for (int i = 0; i < p.Marcado.Length; i++) p.Marcado[i] = true; }
            Invertir = false;
        }

        public EstadoFiltro Estado()
        {
            var e = new EstadoFiltro { Invertir = Invertir };
            foreach (var p in Props)
                if (p.Filtra)
                    e.Marcados[p.Clave] = new HashSet<string>(p.Valores.Where((v, i) => p.Marcado[i]).Concat(p.Extra), StringComparer.Ordinal);
            return e;
        }

        public void AplicarEstado(EstadoFiltro e)
        {
            Restablecer();
            if (e == null) return;
            Invertir = e.Invertir;
            foreach (var p in Props)
            {
                if (!e.Marcados.TryGetValue(p.Clave, out var set)) continue;
                p.Activa = p.Restringe = true;
                for (int i = 0; i < p.Valores.Length; i++) p.Marcado[i] = set.Contains(p.Valores[i]);
                p.Extra.UnionWith(set);
                p.Extra.ExceptWith(p.Valores);
            }
        }

        /// Dice que objetos cumplen un filtro guardado, leyendo solo las propiedades que usa.
        /// Un valor que no estaba marcado (o que no existia al crear el filtro) no pasa.
        public static bool[] Evaluar(Database db, IList<ObjectId> ids, EstadoFiltro e)
        {
            var res = new bool[ids.Count];
            var usar = Defs.Select(d => e.Marcados.ContainsKey(d.Clave)).ToArray();
            var sets = Defs.Select(d => e.Marcados.TryGetValue(d.Clave, out var h) ? h : null).ToArray();
            var fila = Defs.Select(d => new string[1]).ToArray();
            var lector = new Lector();
            using (var tr = db.TransactionManager.StartOpenCloseTransaction())
            {
                for (int i = 0; i < res.Length; i++)
                {
                    Entity ent = null;
                    try { ent = tr.GetObject(ids[i], OpenMode.ForRead, false, true) as Entity; } catch { }
                    lector.Leer(ent, tr, fila, 0, usar);
                    bool ok = true;
                    for (int p = 0; ok && p < sets.Length; p++) if (sets[p] != null && !sets[p].Contains(fila[p][0])) ok = false;
                    res[i] = ok != e.Invertir;
                }
                tr.Commit();
            }
            return res;
        }

        // ------------------------------------------------------------ lectura
        sealed class Def
        {
            public string Clave, Nombre; public bool Siempre;
            public Def(string c, string n, bool s) { Clave = c; Nombre = n; Siempre = s; }
        }

        static readonly Def[] Defs =
        {
            new Def("tipo",    "Tipo de objeto", true),
            new Def("capa",    "Capa", true),
            new Def("color",   "Color", true),
            new Def("tl",      "Tipo de línea", true),
            new Def("grosor",  "Grosor de línea", true),
            new Def("transp",  "Transparencia", false),
            new Def("escTl",   "Escala tipo de línea", false),
            new Def("bloque",  "Nombre de bloque", false),
            new Def("estilo",  "Estilo", false),
            new Def("texto",   "Contenido de texto", false),
            new Def("patron",  "Patrón de sombreado", false),
            new Def("cerrado", "Cerrado", false),
            new Def("nombre",  "Nombre (Civil 3D)", false),
        };

        public static string[] Claves => Defs.Select(d => d.Clave).ToArray();

        /// forzar: filtro cuyas propiedades se incluyen aunque ningun objeto las tenga.
        public static Modelo Construir(Database db, ObjectId[] ids, EstadoFiltro forzar = null)
        {
            int n = ids.Length, P = Defs.Length;
            var raw = new string[P][];
            for (int p = 0; p < P; p++) raw[p] = new string[n];
            var lector = new Lector();
            if (n > 0) using (var tr = db.TransactionManager.StartOpenCloseTransaction())
            {
                for (int i = 0; i < n; i++)
                {
                    Entity ent = null;
                    try { ent = tr.GetObject(ids[i], OpenMode.ForRead, false, true) as Entity; } catch { }
                    lector.Leer(ent, tr, raw, i);
                }
                tr.Commit();
            }

            var m = new Modelo { Ids = ids, Pasa = new bool[n] };
            var vals = new List<int[]>();
            for (int p = 0; p < P; p++)
            {
                var col = raw[p];
                var distintos = new HashSet<string>(col, StringComparer.Ordinal);
                if (!Defs[p].Siempre && !(forzar != null && forzar.Marcados.ContainsKey(Defs[p].Clave)) && (distintos.Count == 0 || (distintos.Count == 1 && distintos.Contains(NA)))) continue;
                var orden = distintos.ToList();
                orden.Sort(Comparar);
                var idx = new Dictionary<string, int>(StringComparer.Ordinal);
                for (int k = 0; k < orden.Count; k++) idx[orden[k]] = k;
                var v = new int[n];
                var tot = new int[orden.Count];
                for (int i = 0; i < n; i++) { v[i] = idx[col[i]]; tot[v[i]]++; }
                m.Props.Add(new Propiedad
                {
                    Clave = Defs[p].Clave, Nombre = Defs[p].Nombre, Valores = orden.ToArray(),
                    Marcado = Enumerable.Repeat(true, orden.Count).ToArray(), Total = tot, EnResultado = new int[orden.Count]
                });
                vals.Add(v);
            }
            m.Val = vals.ToArray();
            m.Recalcular();
            return m;
        }

        [DllImport("shlwapi.dll", CharSet = CharSet.Unicode)]
        static extern int StrCmpLogicalW(string a, string b);

        public static int Comparar(string a, string b)
        {
            if (a == b) return 0;
            if (a == NA) return 1;
            if (b == NA) return -1;
            try { return StrCmpLogicalW(a, b); }
            catch { return string.Compare(a, b, StringComparison.CurrentCultureIgnoreCase); }
        }

        /// Lee las propiedades de cada objeto. Las columnas siguen el orden de Defs.
        sealed class Lector
        {
            static readonly CultureInfo IC = CultureInfo.InvariantCulture;
            readonly Dictionary<ObjectId, string> nombresBloque = new Dictionary<ObjectId, string>();
            readonly Dictionary<ObjectId, bool> esXref = new Dictionary<ObjectId, bool>();
            readonly Dictionary<ObjectId, string> nombresObj = new Dictionary<ObjectId, string>();
            readonly Dictionary<Type, PropertyInfo[]> civil = new Dictionary<Type, PropertyInfo[]>();

            /// usar: columnas que hacen falta (null = todas).
            public void Leer(Entity e, Transaction tr, string[][] r, int i, bool[] usar = null)
            {
                bool U(int p) => usar == null || usar[p];
                if (e == null) { for (int p = 0; p < r.Length; p++) r[p][i] = NA; r[0][i] = "(no legible)"; return; }
                string bloque = NA; bool xref = false;
                if (e is BlockReference br) { bloque = NombreBloque(br, tr, out xref); }

                r[0][i] = Tipo(e, xref);
                if (U(1)) r[1][i] = Seguro(() => e.Layer);
                if (U(2)) r[2][i] = Seguro(() => Color(e.Color));
                if (U(3)) r[3][i] = Seguro(() => Lt(e.Linetype));
                if (U(4)) r[4][i] = Seguro(() => Grosor(e.LineWeight));
                if (U(5)) r[5][i] = Seguro(() => Transp(e.Transparency));
                if (U(6)) r[6][i] = Seguro(() => e.LinetypeScale.ToString("0.####", IC));
                r[7][i] = bloque;
                if (U(8)) r[8][i] = Seguro(() => Estilo(e, tr));
                if (U(9)) r[9][i] = Seguro(() => Texto(e));
                if (U(10)) r[10][i] = Seguro(() => Patron(e));
                if (U(11)) r[11][i] = Seguro(() => Cerrado(e));
                if (U(12)) r[12][i] = Seguro(() => Civil(e, "Name"));
            }

            static string Seguro(Func<string> f)
            {
                try { var s = f(); return string.IsNullOrEmpty(s) ? NA : s; } catch { return NA; }
            }

            string NombreBloque(BlockReference br, Transaction tr, out bool xref)
            {
                xref = false;
                try
                {
                    var id = br.IsDynamicBlock ? br.DynamicBlockTableRecord : br.BlockTableRecord;
                    if (!nombresBloque.TryGetValue(id, out var nom))
                    {
                        var btr = (BlockTableRecord)tr.GetObject(id, OpenMode.ForRead);
                        nom = btr.Name;
                        nombresBloque[id] = nom;
                        esXref[id] = btr.IsFromExternalReference || btr.IsFromOverlayReference;
                    }
                    xref = esXref[id];
                    return nom;
                }
                catch { return NA; }
            }

            static readonly Dictionary<string, string> Tipos = new Dictionary<string, string>
            {
                ["AcDbLine"] = "Línea", ["AcDbPolyline"] = "Polilínea", ["AcDb2dPolyline"] = "Polilínea 2D",
                ["AcDb3dPolyline"] = "Polilínea 3D", ["AcDbCircle"] = "Círculo", ["AcDbArc"] = "Arco",
                ["AcDbEllipse"] = "Elipse", ["AcDbSpline"] = "Spline", ["AcDbText"] = "Texto",
                ["AcDbMText"] = "Texto múltiple", ["AcDbBlockReference"] = "Referencia a bloque",
                ["AcDbMInsertBlock"] = "Referencia a bloque (múltiple)", ["AcDbHatch"] = "Sombreado",
                ["AcDbPoint"] = "Punto", ["AcDbRotatedDimension"] = "Cota lineal",
                ["AcDbAlignedDimension"] = "Cota alineada", ["AcDbRadialDimension"] = "Cota de radio",
                ["AcDbDiametricDimension"] = "Cota de diámetro", ["AcDb2LineAngularDimension"] = "Cota angular",
                ["AcDb3PointAngularDimension"] = "Cota angular (3 puntos)", ["AcDbArcDimension"] = "Cota de longitud de arco",
                ["AcDbOrdinateDimension"] = "Cota de coordenada", ["AcDbRadialDimensionLarge"] = "Cota de radio con recodo",
                ["AcDbLeader"] = "Directriz", ["AcDbMLeader"] = "Directriz múltiple", ["AcDbTable"] = "Tabla",
                ["AcDbRegion"] = "Región", ["AcDb3dSolid"] = "Sólido 3D", ["AcDbSolid"] = "Sólido 2D",
                ["AcDbFace"] = "Cara 3D", ["AcDbPolyFaceMesh"] = "Malla policara", ["AcDbPolygonMesh"] = "Malla poligonal",
                ["AcDbSubDMesh"] = "Malla", ["AcDbXline"] = "Línea auxiliar", ["AcDbRay"] = "Rayo",
                ["AcDbRasterImage"] = "Imagen raster", ["AcDbWipeout"] = "Cobertura", ["AcDbViewport"] = "Ventana gráfica",
                ["AcDbOle2Frame"] = "Objeto OLE", ["AcDbMline"] = "Línea múltiple", ["AcDbTrace"] = "Trazo",
                ["AcDbAttributeDefinition"] = "Definición de atributo", ["AcDbPdfReference"] = "Calco subyacente PDF",
                ["AcDbDwfReference"] = "Calco subyacente DWF", ["AcDbDgnReference"] = "Calco subyacente DGN",
                ["AcDbFcf"] = "Tolerancia", ["AcDbHelix"] = "Hélice", ["AcDbPointCloudEx"] = "Nube de puntos",
                ["AcDbSurface"] = "Superficie", ["AcDbPlaneSurface"] = "Superficie plana",
                ["AcDbExtrudedSurface"] = "Superficie extruida", ["AcDbLoftedSurface"] = "Superficie solevada",
                ["AcDbNurbSurface"] = "Superficie NURBS", ["AcDbBody"] = "Cuerpo",
                // Civil 3D
                ["AeccDbAlignment"] = "Alineación", ["AeccDbVAlignment"] = "Perfil",
                ["AeccDbGraphProfile"] = "Visualización de perfil", ["AeccDbCogoPoint"] = "Punto COGO",
                ["AeccDbSurfaceTin"] = "Superficie TIN", ["AeccDbSurfaceGrid"] = "Superficie de rejilla",
                ["AeccDbTinVolumeSurface"] = "Superficie de volumen TIN", ["AeccDbGridVolumeSurface"] = "Superficie de volumen de rejilla",
                ["AeccDbFeatureLine"] = "Línea característica", ["AeccDbCorridor"] = "Obra lineal",
                ["AeccDbSampleLine"] = "Línea de muestreo", ["AeccDbSampleLineGroup"] = "Grupo de líneas de muestreo",
                ["AeccDbSection"] = "Sección", ["AeccDbGraphSection"] = "Visualización de sección",
                ["AeccDbSectionView"] = "Visualización de sección", ["AeccDbPipe"] = "Tubería",
                ["AeccDbStructure"] = "Estructura", ["AeccDbParcel"] = "Parcela", ["AeccDbParcelSegment"] = "Segmento de parcela",
                ["AeccDbAssembly"] = "Ensamblaje", ["AeccDbSubassembly"] = "Subensamblaje",
                ["AeccDbSurveyFigure"] = "Figura de levantamiento", ["AeccDbPointGroup"] = "Grupo de puntos",
                ["AeccDbGeneralSegmentLabel"] = "Etiqueta de segmento", ["AeccDbNoteLabel"] = "Etiqueta de nota",
                ["AeccDbPressurePipe"] = "Tubería a presión", ["AeccDbFitting"] = "Accesorio",
                ["AeccDbAppurtenance"] = "Componente", ["AeccDbProfileViewBandSet"] = "Banda de perfil",
                ["AeccDbMatchLine"] = "Línea de coincidencia", ["AeccDbViewFrame"] = "Marco de vista",
                ["AeccDbIntersection"] = "Intersección", ["AeccDbGrading"] = "Explanación",
            };

            static string Tipo(Entity e, bool xref)
            {
                if (xref) return "Referencia externa";
                string rx;
                try { rx = e.GetRXClass().Name; } catch { rx = e.GetType().Name; }
                if (e is BlockReference br && rx == "AcDbBlockReference")
                {
                    try { if (br.IsDynamicBlock) return "Referencia a bloque dinámico"; } catch { }
                }
                if (Tipos.TryGetValue(rx, out var nom)) return nom;
                if (rx.StartsWith("AeccDb", StringComparison.Ordinal)) return "Civil 3D: " + rx.Substring(6);
                if (rx.StartsWith("AcDb", StringComparison.Ordinal)) return rx.Substring(4);
                return rx;
            }

            static readonly string[] Aci = { "", "Rojo", "Amarillo", "Verde", "Cian", "Azul", "Magenta", "Blanco" };

            static string Color(Color c)
            {
                if (c.IsByLayer) return "PorCapa";
                if (c.IsByBlock) return "PorBloque";
                if (c.IsByAci)
                {
                    int k = c.ColorIndex;
                    return k >= 1 && k <= 7 ? k + " " + Aci[k] : "Color " + k;
                }
                if (c.IsByColor)
                {
                    if (c.HasBookName) return c.BookName + ": " + c.ColorName;
                    return "RGB " + c.Red + "," + c.Green + "," + c.Blue;
                }
                if (c.IsForeground) return "7 Blanco";
                return c.ColorNameForDisplay;
            }

            static string Lt(string lt)
            {
                if (lt.Equals("ByLayer", StringComparison.OrdinalIgnoreCase)) return "PorCapa";
                if (lt.Equals("ByBlock", StringComparison.OrdinalIgnoreCase)) return "PorBloque";
                return lt;
            }

            static string Grosor(LineWeight lw)
            {
                switch (lw)
                {
                    case LineWeight.ByLayer: return "PorCapa";
                    case LineWeight.ByBlock: return "PorBloque";
                    case LineWeight.ByLineWeightDefault: return "Por defecto";
                    default: return ((int)lw / 100.0).ToString("0.00", IC) + " mm";
                }
            }

            static string Transp(Transparency t)
            {
                if (t.IsByLayer) return "PorCapa";
                if (t.IsByBlock) return "PorBloque";
                if (t.IsByAlpha)
                {
                    int pct = (int)Math.Round((255 - t.Alpha) * 100 / 255.0);
                    return pct.ToString(IC);
                }
                return NA;
            }

            string NombreObj(ObjectId id, Transaction tr)
            {
                if (id.IsNull) return NA;
                if (nombresObj.TryGetValue(id, out var s)) return s;
                s = NA;
                try
                {
                    var o = tr.GetObject(id, OpenMode.ForRead);
                    switch (o)
                    {
                        case MLeaderStyle ms: s = ms.Name; break;
                        case TableStyle ts: s = ts.Name; break;
                        case MlineStyle mls: s = mls.Name; break;
                        case SymbolTableRecord str: s = str.Name; break;
                    }
                }
                catch { }
                nombresObj[id] = s;
                return s;
            }

            string Estilo(Entity e, Transaction tr)
            {
                switch (e)
                {
                    case Dimension d: return d.DimensionStyleName;
                    case Leader l: return l.DimensionStyleName;
                    case MText mt: return mt.TextStyleName;
                    case DBText t: return t.TextStyleName;
                    case MLeader ml: return NombreObj(ml.MLeaderStyle, tr);
                    case Table tb: return NombreObj(tb.TableStyle, tr);
                    case Mline mln: return NombreObj(mln.Style, tr);
                }
                return Civil(e, "StyleName");
            }

            static string Plano(string s, int max = 120)
            {
                if (s == null) return null;
                s = s.Replace("\r\n", " ").Replace('\n', ' ').Replace('\r', ' ').Trim();
                return s.Length > max ? s.Substring(0, max) + "…" : s;
            }

            static string Texto(Entity e)
            {
                switch (e)
                {
                    case MText mt: return Plano(mt.Text);
                    case AttributeDefinition ad: return Plano(ad.Tag);
                    case DBText t: return Plano(t.TextString);
                    case MLeader ml:
                        return ml.ContentType == ContentType.MTextContent && ml.MText != null ? Plano(ml.MText.Text) : NA;
                    case Dimension d:
                        {
                            string med = d.Measurement.ToString("0.###", IC);
                            string s = d.DimensionText;
                            if (string.IsNullOrEmpty(s)) return med;
                            return Plano(s.Replace("<>", med));
                        }
                }
                return NA;
            }

            static string Patron(Entity e)
            {
                if (!(e is Hatch h)) return NA;
                if (h.IsGradient) return "Degradado " + h.GradientName;
                return h.PatternName;
            }

            static string Cerrado(Entity e)
            {
                bool? c = null;
                switch (e)
                {
                    case Polyline p: c = p.Closed; break;
                    case Polyline2d p2: c = p2.Closed; break;
                    case Polyline3d p3: c = p3.Closed; break;
                    case Xline _: case Ray _: break;
                    case Curve cv: c = cv.Closed; break;
                }
                return c == null ? NA : (c.Value ? "Sí" : "No");
            }

            /// Lee StyleName / Name de objetos de Civil 3D por reflexion (sin referenciar las DLL de Civil).
            string Civil(Entity e, string prop)
            {
                var t = e.GetType();
                if (t.Namespace == null || !t.Namespace.StartsWith("Autodesk.Civil", StringComparison.Ordinal)) return NA;
                if (!civil.TryGetValue(t, out var pis))
                {
                    pis = new[] { Prop(t, "StyleName"), Prop(t, "Name") };
                    civil[t] = pis;
                }
                var pi = prop == "StyleName" ? pis[0] : pis[1];
                if (pi == null) return NA;
                try { return pi.GetValue(e) as string; } catch { return NA; }
            }

            static PropertyInfo Prop(Type t, string n)
            {
                try
                {
                    var pi = t.GetProperty(n, BindingFlags.Public | BindingFlags.Instance);
                    return pi != null && pi.PropertyType == typeof(string) && pi.GetIndexParameters().Length == 0 ? pi : null;
                }
                catch (AmbiguousMatchException)
                {
                    return t.GetProperties(BindingFlags.Public | BindingFlags.Instance)
                            .FirstOrDefault(p => p.Name == n && p.PropertyType == typeof(string) && p.GetIndexParameters().Length == 0);
                }
            }
        }
    }

    /// Patron de busqueda: terminos separados por coma o punto y coma; * y ? como comodines;
    /// sin comodines busca "contiene"; '=' delante exige coincidencia exacta; '!' delante excluye.
    public sealed class Patron
    {
        readonly List<Func<string, bool>> si = new List<Func<string, bool>>(), no = new List<Func<string, bool>>();
        public bool Vacio => si.Count == 0 && no.Count == 0;

        public Patron(string texto)
        {
            foreach (var crudo in (texto ?? "").Split(new[] { ',', ';' }, StringSplitOptions.RemoveEmptyEntries))
            {
                var t = crudo.Trim();
                if (t.Length == 0) continue;
                bool neg = false;
                if (t[0] == '!') { neg = true; t = t.Substring(1).Trim(); if (t.Length == 0) continue; }
                Func<string, bool> f;
                if (t[0] == '=')
                {
                    var ex = t.Substring(1).Trim();
                    f = v => string.Equals(v, ex, StringComparison.CurrentCultureIgnoreCase);
                }
                else if (t.IndexOfAny(new[] { '*', '?' }) >= 0)
                {
                    var rx = new Regex("^" + Regex.Escape(t).Replace(@"\*", ".*").Replace(@"\?", ".") + "$",
                                       RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
                    f = v => rx.IsMatch(v);
                }
                else
                {
                    var tt = t;
                    f = v => CultureInfo.CurrentCulture.CompareInfo.IndexOf(v, tt,
                              CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace) >= 0;
                }
                (neg ? no : si).Add(f);
            }
        }

        public bool Cumple(string v)
        {
            if (v == null) v = "";
            if (si.Count > 0 && !si.Any(f => f(v))) return false;
            return !no.Any(f => f(v));
        }
    }
}
