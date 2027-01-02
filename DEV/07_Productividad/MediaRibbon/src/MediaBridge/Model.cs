// Datos y reglas del puente, sin llamadas a Windows: se prueban aparte.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace MediaBridge
{
    /// <summary>Un programa que está reproduciendo o puede reproducir.</summary>
    internal sealed class Source
    {
        public string Id;
        public bool Playing;
    }

    /// <summary>Lo que se muestra del programa elegido.</summary>
    internal sealed class Snapshot
    {
        public List<Source> Sources = new List<Source>();
        public string SourceId = "";
        public bool Auto = true;
        public string Title = "", Artist = "", CoverKey = "";
        public bool Playing, Shuffle;
        public bool CanToggle, CanNext, CanPrevious, CanSeek, CanShuffle, CanRepeat;
        public int Repeat; // 0 no, 1 lista, 2 una canción
        public long Position, Duration; // milisegundos

        /// <summary>Todo menos la posición: si cambia, hay que avisar al plugin.</summary>
        public string Signature()
        {
            var s = new StringBuilder();
            foreach (Source x in Sources) s.Append(x.Id).Append(x.Playing ? '1' : '0').Append('\n');
            return s.Append(string.Join("\n", SourceId, Auto, Title, Artist, CoverKey, Playing, Shuffle, CanToggle, CanNext,
                CanPrevious, CanSeek, CanShuffle, CanRepeat, Repeat, Duration)).ToString();
        }

        public string ToJson()
        {
            var s = new StringBuilder("{\"type\":\"state\",\"sources\":[");
            for (int i = 0; i < Sources.Count; i++)
                s.Append(i > 0 ? "," : "").Append("{\"id\":").Append(Json.Text(Sources[i].Id))
                 .Append(",\"name\":").Append(Json.Text(Names.Friendly(Sources[i].Id)))
                 .Append(",\"playing\":").Append(Json.Bool(Sources[i].Playing)).Append('}');
            s.Append("],\"source\":").Append(Json.Text(SourceId)).Append(",\"name\":").Append(Json.Text(Names.Friendly(SourceId)));
            s.Append(",\"title\":").Append(Json.Text(Title)).Append(",\"artist\":").Append(Json.Text(Artist)).Append(",\"cover\":").Append(Json.Text(CoverKey));
            foreach (KeyValuePair<string, bool> b in new Dictionary<string, bool>
            {
                ["auto"] = Auto, ["playing"] = Playing, ["shuffle"] = Shuffle, ["canToggle"] = CanToggle, ["canNext"] = CanNext,
                ["canPrevious"] = CanPrevious, ["canSeek"] = CanSeek, ["canShuffle"] = CanShuffle, ["canRepeat"] = CanRepeat
            }) s.Append(",\"").Append(b.Key).Append("\":").Append(Json.Bool(b.Value));
            return s.Append(",\"repeat\":").Append(Repeat).Append(",\"position\":").Append(Position.ToString(CultureInfo.InvariantCulture))
                .Append(",\"duration\":").Append(Duration.ToString(CultureInfo.InvariantCulture)).Append('}').ToString();
        }
    }

    internal static class Rules
    {
        /// <summary>
        /// Elige el programa: el fijado por el usuario si sigue abierto; si no, el actual de Windows
        /// cuando suena; si no, el primero que suene; y al final el actual o el primero.
        /// </summary>
        public static string Pick(IList<Source> sources, string pinned, string current)
        {
            Source Find(string id) { foreach (Source s in sources) if (s.Id == id) return s; return null; }
            if (!string.IsNullOrEmpty(pinned) && Find(pinned) != null) return pinned;
            Source now = string.IsNullOrEmpty(current) ? null : Find(current);
            if (now != null && now.Playing) return now.Id;
            foreach (Source s in sources) if (s.Playing) return s.Id;
            return now != null ? now.Id : sources.Count > 0 ? sources[0].Id : "";
        }

        /// <summary>Windows informa la posición de hace un momento: se le suma el tiempo transcurrido.</summary>
        public static long Position(TimeSpan reported, DateTimeOffset updated, bool playing, TimeSpan end, DateTimeOffset now)
        {
            TimeSpan p = reported;
            // Algunos programas dejan la fecha en 1601: entonces no se corrige.
            if (playing && updated.Year > 2000 && now > updated) p += now - updated;
            if (end > TimeSpan.Zero && p > end) p = end;
            return p < TimeSpan.Zero ? 0 : (long)p.TotalMilliseconds;
        }
    }

    internal static class Names
    {
        private static readonly string[,] Known =
        {
            { "msedge", "Edge" }, { "chrome", "Chrome" }, { "brave", "Brave" }, { "opera", "Opera" }, { "vivaldi", "Vivaldi" },
            { "firefox", "Firefox" }, { "308046b0af4a39cb", "Firefox" }, { "spotify", "Spotify" }, { "zunemusic", "Reproductor multimedia" },
            { "vlc", "VLC" }, { "aimp", "AIMP" }, { "applemusic", "Apple Music" }, { "itunes", "iTunes" }, { "youtubemusic", "YouTube Music" }
        };

        /// <summary>Nombre legible a partir del identificador de Windows (por ejemplo "MSEdge" o "Spotify.exe").</summary>
        public static string Friendly(string id)
        {
            if (string.IsNullOrEmpty(id)) return "";
            string flat = id.Replace(" ", "").Replace("-", "").ToLowerInvariant();
            // Las apps web instaladas llevan "._crx_" y un código: son el navegador en su propia ventana.
            string suffix = flat.Contains("_crx_") ? " (app)" : "";
            for (int i = 0; i < Known.GetLength(0); i++) if (flat.Contains(Known[i, 0])) return Known[i, 1] + suffix;
            string name = id.Substring(id.LastIndexOf('\\') + 1);
            int bang = name.IndexOf('!');
            if (bang > 0) name = name.Substring(0, bang);
            int under = name.IndexOf('_');
            if (under > 0) name = name.Substring(0, under);
            if (name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) name = name.Substring(0, name.Length - 4);
            int dot = name.LastIndexOf('.');
            return dot >= 0 && dot < name.Length - 1 ? name.Substring(dot + 1) : name;
        }
    }

    internal static class Json
    {
        public static string Bool(bool b) => b ? "true" : "false";

        public static string Text(string text)
        {
            var s = new StringBuilder("\"");
            foreach (char c in text ?? "")
            {
                if (c == '"' || c == '\\') s.Append('\\').Append(c);
                else if (c < ' ' || c > '~') s.Append("\\u").Append(((int)c).ToString("x4"));
                else s.Append(c);
            }
            return s.Append('"').ToString();
        }
    }
}
