// Estado de la sesión: plantilla activa, carpeta de plantillas (%APPDATA%\CoAD\ExportarDatos), último resultado
// y plantillas de ejemplo que se crean la primera vez.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace ExportarDatos
{
    public static class Estado
    {
        public static string Carpeta => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "CoAD", "ExportarDatos");
        public static string CarpetaPlantillas => Path.Combine(Carpeta, "Plantillas");
        static string ArchivoUltima => Path.Combine(Carpeta, "ultima.txt");

        public static Plantilla Actual;
        /// <summary>Archivo de la plantilla activa (null si aún no se guardó).</summary>
        public static string RutaActual;
        /// <summary>La plantilla activa tiene cambios sin guardar (desde la paleta o desde la cinta).</summary>
        public static bool SinGuardar;
        public static Resultado Ultimo;
        public static string UltimoArchivo;

        /// <summary>Se dispara cuando cambia la plantilla activa o la lista de plantillas.</summary>
        public static event Action Cambio;
        public static void Avisar() { try { Cambio?.Invoke(); } catch { } }

        /// <summary>Carpeta del bundle (…\ExportarDatos.bundle\Contents), donde están LISP\ y GUIA_LISP.md.</summary>
        public static string CarpetaContenido
        {
            get
            {
                var dll = Path.GetDirectoryName(typeof(Estado).Assembly.Location);
                var arriba = Path.GetDirectoryName(dll);
                if (arriba != null && Directory.Exists(Path.Combine(arriba, "LISP"))) return arriba;
                // Compilación de desarrollo: build\bin\<v>\ → carpeta raíz del proyecto
                var d = new DirectoryInfo(dll);
                for (int i = 0; i < 4 && d != null; i++, d = d.Parent)
                    if (Directory.Exists(Path.Combine(d.FullName, "LISP"))) return d.FullName;
                return dll;
            }
        }

        public static void Iniciar()
        {
            Directory.CreateDirectory(CarpetaPlantillas);
            if (!Directory.EnumerateFiles(CarpetaPlantillas, "*.json").Any())
                foreach (var p in Ejemplos()) try { p.Guardar(RutaDe(p.Nombre)); } catch { }
            string ultima = null;
            try { if (File.Exists(ArchivoUltima)) ultima = File.ReadAllText(ArchivoUltima).Trim(); } catch { }
            if (string.IsNullOrEmpty(ultima) || !Cargar(ultima, out _))
            {
                var primera = Lista().FirstOrDefault();
                if (primera == null || !Cargar(primera, out _)) { Actual = Ejemplos()[0]; RutaActual = null; }
            }
        }

        public static string RutaDe(string nombre) => Path.Combine(CarpetaPlantillas, Salida.Limpiar(nombre) + ".json");

        public static List<string> Lista()
        {
            try
            {
                return Directory.EnumerateFiles(CarpetaPlantillas, "*.json").Select(Path.GetFileNameWithoutExtension)
                                .OrderBy(s => s, Comparer<string>.Create(Texto.Natural)).ToList();
            }
            catch { return new List<string>(); }
        }

        /// <summary>Carga una plantilla por nombre (de la carpeta) o por ruta de archivo.</summary>
        public static bool Cargar(string nombreORuta, out string error)
        {
            error = null;
            try
            {
                var ruta = File.Exists(nombreORuta) ? nombreORuta : RutaDe(nombreORuta);
                if (!File.Exists(ruta)) { error = "No existe la plantilla \"" + nombreORuta + "\"."; return false; }
                Actual = Plantilla.Leer(ruta);
                if (string.IsNullOrWhiteSpace(Actual.Nombre)) Actual.Nombre = Path.GetFileNameWithoutExtension(ruta);
                RutaActual = ruta;
                SinGuardar = false;
                RecordarUltima();
                Avisar();
                return true;
            }
            catch (Exception ex) { error = "No se pudo leer la plantilla: " + ex.Message; return false; }
        }

        public static string Guardar(string ruta = null)
        {
            ruta ??= RutaActual ?? RutaDe(Actual.Nombre);
            Actual.Guardar(ruta);
            RutaActual = ruta;
            SinGuardar = false;
            RecordarUltima();
            Avisar();
            return ruta;
        }

        static void RecordarUltima()
        {
            try
            {
                Directory.CreateDirectory(Carpeta);
                var v = RutaActual != null && Path.GetDirectoryName(RutaActual).Equals(CarpetaPlantillas, StringComparison.OrdinalIgnoreCase)
                    ? Path.GetFileNameWithoutExtension(RutaActual) : RutaActual;
                File.WriteAllText(ArchivoUltima, v ?? "");
            }
            catch { }
        }

        // ------------------------------------------------------------- plantillas de ejemplo

        static Regla R(string prop, string op, string val) => new Regla { Propiedad = prop, Operador = op, Valor = val };

        public static List<Plantilla> Ejemplos()
        {
            var muros = new Plantilla
            {
                Nombre = "Ejemplo - Lotes texto y areas",
                Descripcion = "Por lote: un texto identificador (guía) y las polilíneas cerradas o sombreados. Suma de áreas con detalle desplegado.",
                Modo = ModoIngreso.Lotes,
                Columnas =
                {
                    new Columna { Nombre = "Nombre", Guia = true, Propiedad = "Texto", Proceso = Proceso.Unicos, Reglas = { R("Tipo", "Coincide", "TEXT,MTEXT") } },
                    new Columna { Nombre = "Area", Propiedad = "Area", Proceso = Proceso.Suma, Decimales = 2, Desplegar = true, Orden = OrdenElementos.ValorDesc,
                                  Reglas = { R("Tipo", "Coincide", "LWPOLYLINE,POLYLINE,HATCH,CIRCLE,REGION") } },
                    new Columna { Nombre = "Cantidad", Propiedad = "Tipo", Proceso = Proceso.Conteo,
                                  Reglas = { R("Tipo", "Coincide", "LWPOLYLINE,POLYLINE,HATCH,CIRCLE,REGION") } },
                    new Columna { Nombre = "Capas", Propiedad = "Capa", Proceso = Proceso.Unicos,
                                  Reglas = { R("Tipo", "Coincide", "LWPOLYLINE,POLYLINE,HATCH,CIRCLE,REGION") } }
                },
                Acciones =
                {
                    new Accion { Tipo = "ColorAlternado", Columna = "Area", Parametro = "rojo,amarillo,verde" },
                    new Accion { Tipo = "Multileader", Columna = "Area", Parametro = "{Nombre}: {valor} m2", Usar = false }
                }
            };
            var bloques = new Plantilla
            {
                Nombre = "Ejemplo - Bloques y atributos",
                Descripcion = "Una fila por bloque de la selección con nombre, capa, posición y atributos.",
                Modo = ModoIngreso.Conjunto,
                Salida = new OpcionesSalida { Formato = "XLSX", ColumnaLote = false, OrdenarPorGuia = true },
                Columnas =
                {
                    new Columna { Nombre = "Bloque", Guia = true, FilaPorElemento = true, Propiedad = "Bloque", Proceso = Proceso.Primero, Reglas = { R("Tipo", "Coincide", "INSERT") } },
                    new Columna { Nombre = "Capa", Propiedad = "Capa", Proceso = Proceso.Primero, Reglas = { R("Tipo", "Coincide", "INSERT") } },
                    new Columna { Nombre = "X", Propiedad = "InsercionX", Proceso = Proceso.Primero, Decimales = 3, Reglas = { R("Tipo", "Coincide", "INSERT") } },
                    new Columna { Nombre = "Y", Propiedad = "InsercionY", Proceso = Proceso.Primero, Decimales = 3, Reglas = { R("Tipo", "Coincide", "INSERT") } },
                    new Columna { Nombre = "Rotacion", Propiedad = "Rotacion", Proceso = Proceso.Primero, Decimales = 2, Reglas = { R("Tipo", "Coincide", "INSERT") } }
                }
            };
            var parcelas = new Plantilla
            {
                Nombre = "Ejemplo - Textos dentro de polilineas",
                Descripcion = "Cada polilínea cerrada es una fila; los textos que caen dentro se asocian a ella.",
                Modo = ModoIngreso.Conjunto,
                Salida = new OpcionesSalida { ColumnaLote = false, OrdenarPorGuia = false },
                Columnas =
                {
                    new Columna { Nombre = "Area", Guia = true, FilaPorElemento = true, Asociacion = Asociacion.Dentro, Propiedad = "Area", Decimales = 2,
                                  Proceso = Proceso.Primero, Reglas = { R("Tipo", "Coincide", "LWPOLYLINE"), R("Cerrado", "=", "Si") } },
                    new Columna { Nombre = "Textos", Propiedad = "Texto", Proceso = Proceso.Lista, Separador = " / ", Orden = OrdenElementos.Y, Reglas = { R("Tipo", "Coincide", "TEXT,MTEXT") } },
                    new Columna { Nombre = "Perimetro", Propiedad = "Perimetro", Decimales = 2, Proceso = Proceso.Primero, Visible = true,
                                  Reglas = { R("Tipo", "Coincide", "LWPOLYLINE"), R("Cerrado", "=", "Si") } }
                },
                Acciones = { new Accion { Tipo = "Multileader", Columna = "Area", Parametro = "{Textos}: {valor}", Usar = false } }
            };
            return new List<Plantilla> { muros, bloques, parcelas };
        }
    }
}
