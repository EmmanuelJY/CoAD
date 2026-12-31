// Notas de VMT: cada celda puede tener varias entradas (una por revisión o actualización del metrado).
// Las notas antiguas, de un solo texto, pasan solas a ser la primera entrada. Este archivo no depende de Excel.
using System;
using System.Collections.Generic;
using System.Linq;

namespace VinculosMetradoExcel
{
    public static class TiposNota
    {
        public const string Revision = "Revisión", Observacion = "Observación", Supuesto = "Supuesto",
                            Pendiente = "Pendiente", Referencia = "Referencia", Medicion = "Medición";
        public static readonly string[] Todos = { Revision, Observacion, Supuesto, Pendiente, Referencia, Medicion };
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
