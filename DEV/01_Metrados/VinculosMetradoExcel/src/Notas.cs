// Notas de VMT: cada celda puede tener varias entradas (una por revisión o actualización del metrado).
// Las notas antiguas, de un solo texto, pasan solas a ser la primera entrada. Este archivo no depende de Excel.
using System;
using System.Collections.Generic;
using System.Linq;

namespace VinculosMetradoExcel
{
    /// <summary>Categoría de la nota (se guarda en EntradaNota.Tipo). Revisión y Pendiente son de versiones anteriores:
    /// se conservan en las notas que ya los tienen, pero no se ofrecen para notas nuevas.</summary>
    public static class TiposNota
    {
        public const string Revision = "Revisión", Observacion = "Observación", Supuesto = "Supuesto",
                            Pendiente = "Pendiente", Referencia = "Referencia", Medicion = "Medición",
                            Criterio = "Criterio de metrado", Consulta = "Consulta";
        // Supuesto ya no se ofrece (0.8.1): las notas que lo tienen lo conservan.
        /// <summary>Las que se ofrecen al escribir una nota.</summary>
        public static readonly string[] Categorias = { Observacion, Criterio, Consulta, Referencia, Medicion };
        /// <summary>Todas las conocidas, para filtrar.</summary>
        public static readonly string[] Todos = { Observacion, Criterio, Supuesto, Consulta, Referencia, Medicion, Revision, Pendiente };

        public static string Color(string tipo)
        {
            switch (tipo)
            {
                case Observacion: return "#FFE08A";
                case Criterio: return "#A9CCF4";
                case Supuesto: return "#D9C8F0";
                case Consulta: return "#F7C6A3";
                case Referencia: return "#A8E0D8";
                case Medicion: return "#B6E3B0";
                case Pendiente: return "#FFD79A";
                default: return "#D5DAE0";
            }
        }
    }

    /// <summary>Tipos de propiedad de una nota, como en Notion.</summary>
    public static class TiposPropiedad
    {
        public const string Texto = "Texto", Numero = "Número", Fecha = "Fecha", Casilla = "Casilla", Seleccion = "Selección", Etiquetas = "Etiquetas";
        public static readonly string[] Todos = { Texto, Numero, Fecha, Casilla, Seleccion, Etiquetas };
    }

    /// <summary>Una propiedad que pueden tener las notas del libro (además de título y categoría).</summary>
    public sealed class DefPropiedad
    {
        public string Nombre { get; set; } = "";
        public string Tipo { get; set; } = TiposPropiedad.Texto;
        public List<string> Opciones { get; set; } = new List<string>();

        public static List<DefPropiedad> PorDefecto() => new List<DefPropiedad>
        {
            new DefPropiedad { Nombre = "Etiquetas", Tipo = TiposPropiedad.Etiquetas },
            new DefPropiedad { Nombre = "Prioridad", Tipo = TiposPropiedad.Seleccion, Opciones = new List<string> { "Alta", "Media", "Baja" } },
        };

        /// <summary>Propiedades que traía la 0.8.0 por defecto y se retiraron: se quitan del esquema del libro si nadie las usó.</summary>
        public static readonly string[] Retiradas = { "Plano o lámina", "Consultar a" };

        public static List<DefPropiedad> Copiar(IEnumerable<DefPropiedad> l) =>
            (l ?? Enumerable.Empty<DefPropiedad>()).Select(d => new DefPropiedad { Nombre = d.Nombre, Tipo = d.Tipo, Opciones = (d.Opciones ?? new List<string>()).ToList() }).ToList();

        /// <summary>Valores de etiquetas guardados como "a; b; c".</summary>
        public static List<string> Partir(string v) =>
            (v ?? "").Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries).Select(x => x.Trim()).Where(x => x.Length > 0).Distinct(StringComparer.CurrentCultureIgnoreCase).ToList();
        public static string Unir(IEnumerable<string> l) => string.Join("; ", (l ?? Enumerable.Empty<string>()).Select(x => (x ?? "").Trim()).Where(x => x.Length > 0).Distinct(StringComparer.CurrentCultureIgnoreCase));
    }

    /// <summary>Una entrada del historial de notas de una celda. El texto admite markdown.</summary>
    public sealed class EntradaNota
    {
        public string Id { get; set; } = NuevoId();
        public DateTime Fecha { get; set; } = DateTime.Now;
        public string Autor { get; set; } = "";
        public string Tipo { get; set; } = TiposNota.Revision;
        public string Titulo { get; set; } = "";
        public string Texto { get; set; } = "";
        public bool Resuelta { get; set; }
        /// <summary>Valor de la celda cuando se escribió la entrada (para ver cómo cambió entre revisiones).</summary>
        public double? Valor { get; set; }
        /// <summary>Estado de la celda en la revisión cuando se escribió la entrada (Observada, Aprobada…).</summary>
        public string EstadoCelda { get; set; }
        /// <summary>Propiedades propias de la nota (Etiquetas, Prioridad y las que agregue el usuario).
        /// Las etiquetas se guardan como "a; b".</summary>
        public Dictionary<string, string> Propiedades { get; set; }

        public string Propiedad(string nombre) => Propiedades != null && Propiedades.TryGetValue(nombre ?? "", out var v) ? v ?? "" : "";

        public static string NuevoId() => Guid.NewGuid().ToString("N").Substring(0, 8);

        /// <summary>Se puede dar por resuelta con su revisión. Una referencia o una medición es un registro: no hay nada que resolver.</summary>
        public bool PorResolver => !Resuelta && Tipo != TiposNota.Referencia && Tipo != TiposNota.Medicion;

        public bool PendienteAbierta => Tipo == TiposNota.Pendiente && !Resuelta;

        /// <summary>Título corto: el escrito o, si falta, la primera línea del texto.</summary>
        public static string TituloDe(string titulo, string texto)
        {
            if (!string.IsNullOrWhiteSpace(titulo)) return titulo.Trim();
            foreach (var l in (texto ?? "").Split('\n'))
            {
                var s = l.Trim().TrimStart('#', '-', '*', '>', ' ').Trim();
                if (s.Length == 0) continue;
                return s.Length > 60 ? s.Substring(0, 57) + "…" : s;
            }
            return "Nota";
        }
    }

    /// <summary>Notas de una celda. Texto, Autor y Fecha reflejan siempre la entrada más reciente (los leen VMT.NOTA, el MCP
    /// y las versiones anteriores del complemento).</summary>
    public sealed class NotaVmt
    {
        public string Texto { get; set; } = "";
        public string Autor { get; set; } = "";
        public DateTime Fecha { get; set; } = DateTime.Now;
        /// <summary>Huella del dato (partida, grupo, elemento, columna) para reubicar la nota si se pierde el ancla.</summary>
        public string Huella { get; set; }
        /// <summary>Historial, de la más antigua a la más reciente.</summary>
        public List<EntradaNota> Entradas { get; set; } = new List<EntradaNota>();

        /// <summary>Completa lo que falte: una nota antigua de un solo texto se vuelve la primera entrada.</summary>
        public void Asegurar()
        {
            Entradas = Entradas ?? new List<EntradaNota>();
            if (Entradas.Count == 0 && !string.IsNullOrWhiteSpace(Texto))
                Entradas.Add(new EntradaNota { Fecha = Fecha, Autor = Autor ?? "", Tipo = TiposNota.Observacion, Titulo = EntradaNota.TituloDe(null, Texto), Texto = Texto });
            var vistos = new HashSet<string>();
            foreach (var e in Entradas)
            {
                if (string.IsNullOrEmpty(e.Id) || !vistos.Add(e.Id)) { e.Id = EntradaNota.NuevoId(); vistos.Add(e.Id); }
                e.Texto = e.Texto ?? ""; e.Titulo = e.Titulo ?? ""; e.Autor = e.Autor ?? "";
                if (string.IsNullOrEmpty(e.Tipo)) e.Tipo = TiposNota.Observacion;
                if (e.Propiedades != null)
                {
                    e.Propiedades = new Dictionary<string, string>(e.Propiedades.Where(kv => !string.IsNullOrWhiteSpace(kv.Key) && !string.IsNullOrWhiteSpace(kv.Value))
                                                                   .ToDictionary(kv => kv.Key.Trim(), kv => kv.Value.Trim()), StringComparer.OrdinalIgnoreCase);
                    if (e.Propiedades.Count == 0) e.Propiedades = null;
                }
            }
            Resumir();
        }

        public void Resumir()
        {
            if (Entradas.Count == 0) { Texto = ""; return; }
            var u = Entradas[Entradas.Count - 1];
            Texto = u.Texto; Autor = u.Autor; Fecha = u.Fecha;
        }

        public EntradaNota Agregar(string titulo, string tipo, string texto, string autor, double? valor = null)
        {
            var e = new EntradaNota
            {
                Fecha = DateTime.Now, Autor = autor ?? "", Tipo = string.IsNullOrEmpty(tipo) ? TiposNota.Revision : tipo,
                Titulo = EntradaNota.TituloDe(titulo, texto), Texto = (texto ?? "").Trim(), Valor = valor,
            };
            Entradas.Add(e);
            Resumir();
            return e;
        }

        public EntradaNota Entrada(string id) => Entradas.FirstOrDefault(e => e.Id == id);

        public bool Quitar(string id)
        {
            int n = Entradas.RemoveAll(e => e.Id == id);
            Resumir();
            return n > 0;
        }

        public int Pendientes => Entradas.Count(e => e.PendienteAbierta);
    }
}
