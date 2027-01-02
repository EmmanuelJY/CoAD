// Estado que muestra la cinta. Sin dependencias.
using System;

namespace MediaRibbon
{
    /// <summary>Lo que está sonando, tal como lo informa Windows.</summary>
    internal sealed class NowPlaying
    {
        public bool Active, Playing, Shuffle;
        public bool CanToggle, CanNext, CanPrevious, CanSeek, CanShuffle, CanRepeat;
        public int Repeat;
        public int SourceCount;
        public long Position, Duration;
        public string Title = "Nada en reproducción";
        public string Artist = "";
        public string Status = "Pon música en el navegador";
        public DateTime At = DateTime.UtcNow;

        public long PositionNow => !Playing ? Position
            : Math.Min(Duration > 0 ? Duration : long.MaxValue, Position + (long)(DateTime.UtcNow - At).TotalMilliseconds);
    }
}
