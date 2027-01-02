// Interpreta las líneas que envía MediaBridge.exe. Sin dependencias de AutoCAD.
using System;
using System.Collections.Generic;
using System.Text.Json;

namespace MediaRibbon
{
    internal sealed class MediaSource
    {
        public string Id, Name;
        public bool Playing;
    }

    internal sealed class BridgeMessage
    {
        public string Type = "";
        public string Error = "";
        public NowPlaying State;
        public List<MediaSource> Sources = new List<MediaSource>();
        public string SourceId = "";
        public bool Auto = true;
        public string CoverKey = "";
        public byte[] Cover;

        public static BridgeMessage Parse(string line)
        {
            using (JsonDocument doc = JsonDocument.Parse(line))
            {
                JsonElement e = doc.RootElement;
                string Text(string n) => e.GetProperty(n).GetString() ?? "";
                bool Flag(string n) => e.GetProperty(n).GetBoolean();
                var m = new BridgeMessage { Type = Text("type") };
                if (m.Type == "error") m.Error = Text("message");
                else if (m.Type == "cover")
                {
                    m.CoverKey = Text("key");
                    if (m.CoverKey.Length > 0) m.Cover = Convert.FromBase64String(Text("data"));
                }
                else if (m.Type == "state")
                {
                    foreach (JsonElement s in e.GetProperty("sources").EnumerateArray())
                        m.Sources.Add(new MediaSource { Id = s.GetProperty("id").GetString(), Name = s.GetProperty("name").GetString(), Playing = s.GetProperty("playing").GetBoolean() });
                    m.SourceId = Text("source");
                    m.Auto = Flag("auto");
                    if (m.SourceId.Length > 0)
                        m.State = new NowPlaying
                        {
                            Active = true,
                            Title = Text("title").Length > 0 ? Text("title") : "Sin título",
                            Artist = Text("artist"),
                            Status = Text("name"),
                            Playing = Flag("playing"),
                            Shuffle = Flag("shuffle"),
                            CanToggle = Flag("canToggle"),
                            CanNext = Flag("canNext"),
                            CanPrevious = Flag("canPrevious"),
                            CanSeek = Flag("canSeek"),
                            CanShuffle = Flag("canShuffle"),
                            CanRepeat = Flag("canRepeat"),
                            Repeat = e.GetProperty("repeat").GetInt32(),
                            Position = e.GetProperty("position").GetInt64(),
                            Duration = e.GetProperty("duration").GetInt64(),
                            SourceCount = m.Sources.Count
                        };
                    else m.State = new NowPlaying();
                }
                return m;
            }
        }

        /// <summary>Siguiente programa al pulsar Fuente: automático, luego cada uno, y otra vez automático (null).</summary>
        public static string NextSource(IList<MediaSource> sources, string pinned)
        {
            if (sources.Count == 0) return null;
            if (pinned == null) return sources[0].Id;
            for (int i = 0; i < sources.Count; i++)
                if (sources[i].Id == pinned) return i + 1 < sources.Count ? sources[i + 1].Id : null;
            return null;
        }
    }
}
