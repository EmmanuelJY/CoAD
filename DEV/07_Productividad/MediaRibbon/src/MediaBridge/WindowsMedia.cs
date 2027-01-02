// Acceso a los controles multimedia de Windows (Windows.Media.Control) por reflexión:
// .NET Framework lee la definición de la API del propio Windows, sin SDK ni paquetes.
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;

namespace MediaBridge
{
    internal sealed class WindowsMedia
    {
        private const string Space = "Windows.Media.Control.GlobalSystemMediaTransportControls";
        private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(4);

        private static readonly Assembly Interop =
            Assembly.Load("System.Runtime.WindowsRuntime, Version=4.0.0.0, Culture=neutral, PublicKeyToken=b77a5c561934e089");

        private static readonly MethodInfo AsTask = Interop.GetType("System.WindowsRuntimeSystemExtensions", true).GetMethods()
            .First(m => m.Name == "AsTask" && m.GetGenericArguments().Length == 1 && m.GetParameters().Length == 1 &&
                        m.GetParameters()[0].ParameterType.Name == "IAsyncOperation`1");

        private static readonly MethodInfo AsStream = Interop.GetType("System.IO.WindowsRuntimeStreamExtensions", true).GetMethods()
            .First(m => m.Name == "AsStreamForRead" && m.GetParameters().Length == 1 &&
                        m.GetParameters()[0].ParameterType.Name == "IInputStream");

        private static readonly Type Manager = WinRt(Space + "SessionManager", "Windows.Media.Control");
        private static readonly Type Session = WinRt(Space + "Session", "Windows.Media.Control");
        private static readonly Type Properties = WinRt(Space + "SessionMediaProperties", "Windows.Media.Control");
        private static readonly Type Playbacks = WinRt(Space + "SessionPlaybackInfo", "Windows.Media.Control");
        private static readonly Type Controls = WinRt(Space + "SessionPlaybackControls", "Windows.Media.Control");
        private static readonly Type Timeline = WinRt(Space + "SessionTimelineProperties", "Windows.Media.Control");
        private static readonly Type Reference = WinRt("Windows.Storage.Streams.IRandomAccessStreamReference", "Windows.Storage.Streams");
        private static readonly Type ContentStream = WinRt("Windows.Storage.Streams.IRandomAccessStreamWithContentType", "Windows.Storage.Streams");

        private readonly object _manager;
        private readonly Dictionary<string, object> _sessions = new Dictionary<string, object>();

        public WindowsMedia() => _manager = Await(Manager.GetMethod("RequestAsync").Invoke(null, null), Manager);

        public Snapshot Read(string pinned)
        {
            var s = new Snapshot();
            _sessions.Clear();
            foreach (object session in (IEnumerable)Manager.GetMethod("GetSessions").Invoke(_manager, null))
            {
                string id = (string)Get(Session, session, "SourceAppUserModelId");
                if (string.IsNullOrEmpty(id) || _sessions.ContainsKey(id)) continue;
                _sessions[id] = session;
                s.Sources.Add(new Source { Id = id, Playing = IsPlaying(Playback(session)) });
            }
            object current = Manager.GetMethod("GetCurrentSession").Invoke(_manager, null);
            s.SourceId = Rules.Pick(s.Sources, pinned, current == null ? null : (string)Get(Session, current, "SourceAppUserModelId"));
            s.Auto = s.SourceId != pinned;
            if (s.SourceId.Length == 0) return s;

            object chosen = _sessions[s.SourceId];
            object playback = Playback(chosen);
            object controls = Get(Playbacks, playback, "Controls");
            s.Playing = IsPlaying(playback);
            s.Shuffle = Get(Playbacks, playback, "IsShuffleActive") as bool? ?? false;
            // MediaPlaybackAutoRepeatMode: None 0, Track 1, List 2.
            object repeat = Get(Playbacks, playback, "AutoRepeatMode");
            int mode = repeat == null ? 0 : Convert.ToInt32(repeat);
            s.Repeat = mode == 2 ? 1 : mode == 1 ? 2 : 0;
            bool Can(string name) => (bool)Get(Controls, controls, name);
            s.CanToggle = Can("IsPlayPauseToggleEnabled") || Can("IsPlayEnabled") || Can("IsPauseEnabled");
            s.CanNext = Can("IsNextEnabled");
            s.CanPrevious = Can("IsPreviousEnabled");
            s.CanSeek = Can("IsPlaybackPositionEnabled");
            s.CanShuffle = Can("IsShuffleEnabled");
            s.CanRepeat = Can("IsRepeatEnabled");

            object timeline = Session.GetMethod("GetTimelineProperties").Invoke(chosen, null);
            var start = (TimeSpan)Get(Timeline, timeline, "StartTime");
            TimeSpan end = (TimeSpan)Get(Timeline, timeline, "EndTime") - start;
            s.Duration = Math.Max(0, (long)end.TotalMilliseconds);
            s.Position = Rules.Position((TimeSpan)Get(Timeline, timeline, "Position") - start, (DateTimeOffset)Get(Timeline, timeline, "LastUpdatedTime"),
                s.Playing, end, DateTimeOffset.UtcNow);

            object media = Media(chosen);
            if (media != null)
            {
                s.Title = Get(Properties, media, "Title") as string ?? "";
                s.Artist = Get(Properties, media, "Artist") as string ?? "";
            }
            return s;
        }

        /// <summary>Bytes de la portada, o null si el programa no la ofrece.</summary>
        public byte[] Cover(string id)
        {
            if (!_sessions.TryGetValue(id, out object session)) return null;
            object media = Media(session);
            object reference = media == null ? null : Get(Properties, media, "Thumbnail");
            if (reference == null) return null;
            object content = Await(Reference.GetMethod("OpenReadAsync").Invoke(reference, null), ContentStream);
            using (content as IDisposable)
            using (var stream = (Stream)AsStream.Invoke(null, new[] { content }))
            using (var copy = new MemoryStream())
            {
                var buffer = new byte[65536];
                int n;
                while ((n = stream.Read(buffer, 0, buffer.Length)) > 0)
                {
                    copy.Write(buffer, 0, n);
                    if (copy.Length > 8000000) return null;
                }
                return copy.ToArray();
            }
        }

        public void Toggle(string id) => Call(id, "TryTogglePlayPauseAsync");
        public void Next(string id) => Call(id, "TrySkipNextAsync");
        public void Previous(string id) => Call(id, "TrySkipPreviousAsync");
        public void Seek(string id, long ms) => Call(id, "TryChangePlaybackPositionAsync", ms * TimeSpan.TicksPerMillisecond);
        public void Shuffle(string id, bool on) => Call(id, "TryChangeShuffleActiveAsync", on);

        public void Repeat(string id, int repeat)
        {
            MethodInfo m = Session.GetMethod("TryChangeAutoRepeatModeAsync");
            Call(id, m.Name, Enum.ToObject(m.GetParameters()[0].ParameterType, repeat == 1 ? 2 : repeat == 2 ? 1 : 0));
        }

        private void Call(string id, string method, params object[] args)
        {
            if (_sessions.TryGetValue(id, out object session))
                Await(Session.GetMethod(method).Invoke(session, args), typeof(bool));
        }

        private static object Playback(object session) => Session.GetMethod("GetPlaybackInfo").Invoke(session, null);

        // GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing = 4
        private static bool IsPlaying(object playback) => Convert.ToInt32(Get(Playbacks, playback, "PlaybackStatus")) == 4;

        private static object Media(object session) => Await(Session.GetMethod("TryGetMediaPropertiesAsync").Invoke(session, null), Properties);

        private static object Await(object operation, Type result)
        {
            var task = (Task)AsTask.MakeGenericMethod(result).Invoke(null, new[] { operation });
            if (!task.Wait(Timeout)) throw new TimeoutException("Windows no respondió a tiempo.");
            return task.GetType().GetProperty("Result").GetValue(task, null);
        }

        private static object Get(Type type, object target, string property) => type.GetProperty(property).GetValue(target, null);

        private static Type WinRt(string name, string assembly) =>
            Type.GetType(name + ", " + assembly + ", ContentType=WindowsRuntime", true);
    }
}
