// Puente entre AutoCAD y los controles multimedia de Windows. Lee órdenes por la entrada
// estándar (una por línea) y escribe el estado en JSON. Termina cuando AutoCAD se cierra.
using System;
using System.Collections.Concurrent;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text;
using System.Threading;

namespace MediaBridge
{
    internal static class Program
    {
        private static StreamWriter _out;

        [MTAThread]
        private static int Main()
        {
            _out = new StreamWriter(Console.OpenStandardOutput(), new UTF8Encoding(false)) { AutoFlush = true, NewLine = "\n" };
            var orders = new BlockingCollection<string>();
            var reader = new Thread(() =>
            {
                using (var input = new StreamReader(Console.OpenStandardInput(), new UTF8Encoding(false)))
                {
                    string line;
                    while ((line = input.ReadLine()) != null) orders.Add(line.Trim());
                }
                orders.CompleteAdding(); // AutoCAD se cerró
            }) { IsBackground = true };
            reader.Start();

            try { Loop(orders); return 0; }
            catch (IOException) { return 0; } // ya no hay nadie leyendo
            catch (Exception e) { Error(e); return 1; }
        }

        private static void Loop(BlockingCollection<string> orders)
        {
            var media = new WindowsMedia();
            string pinned = null, sent = null, track = null, coverHash = null;
            long sentPosition = 0;
            int failures = 0, coverTries = 0;
            DateTime sentAt = DateTime.MinValue, trackAt = DateTime.MinValue;
            var state = new Snapshot();

            while (!orders.IsCompleted)
            {
                if (orders.TryTake(out string order, 500))
                {
                    if (order.StartsWith("source ", StringComparison.Ordinal)) pinned = order.Substring(7);
                    else if (order == "source") pinned = null;
                    else if (order == "refresh") sent = null;
                    else
                    {
                        try { Execute(media, state, order); }
                        catch (Exception e) { Error(e); }
                        Thread.Sleep(120); // el programa tarda un poco en reflejar la orden
                    }
                }

                try { state = media.Read(pinned); failures = 0; }
                catch (Exception e)
                {
                    // Una lectura suelta puede fallar justo al cerrar un programa.
                    if (++failures == 6) { Error(e); media = new WindowsMedia(); }
                    if (failures > 20) throw;
                    continue;
                }

                DateTime now = DateTime.UtcNow;
                string key = state.SourceId + "\n" + state.Title + "\n" + state.Artist;
                if (key != track) { track = key; trackAt = now; coverTries = 0; }
                // La portada suele llegar después que el título: se vuelve a pedir un par de veces.
                double age = (now - trackAt).TotalSeconds;
                if (state.SourceId.Length > 0 && (coverTries == 0 || (coverTries == 1 && age > 1.2) || (coverTries == 2 && age > 4)))
                {
                    coverTries++;
                    byte[] cover = null;
                    try { cover = media.Cover(state.SourceId); } catch (Exception) { /* sin portada */ }
                    string hash = cover == null || cover.Length == 0 ? "" : Hash(cover);
                    if (hash != coverHash)
                    {
                        coverHash = hash;
                        _out.WriteLine("{\"type\":\"cover\",\"key\":" + Json.Text(hash) + ",\"data\":\"" + (hash.Length == 0 ? "" : Convert.ToBase64String(cover)) + "\"}");
                    }
                }
                else if (state.SourceId.Length == 0) coverHash = null;
                state.CoverKey = coverHash ?? "";

                string signature = state.Signature();
                long expected = sentPosition + (state.Playing ? (long)(now - sentAt).TotalMilliseconds : 0);
                if (signature != sent || Math.Abs(state.Position - expected) > 1500)
                {
                    sent = signature;
                    sentAt = now;
                    sentPosition = state.Position;
                    _out.WriteLine(state.ToJson());
                }
            }
        }

        private static void Execute(WindowsMedia media, Snapshot s, string order)
        {
            if (s.SourceId.Length == 0) return;
            string[] p = order.Split(' ');
            switch (p[0])
            {
                case "toggle": media.Toggle(s.SourceId); break;
                case "next": media.Next(s.SourceId); break;
                case "previous": media.Previous(s.SourceId); break;
                case "shuffle": media.Shuffle(s.SourceId, !s.Shuffle); break;
                case "repeat": media.Repeat(s.SourceId, (s.Repeat + 1) % 3); break;
                case "seek":
                    if (p.Length > 1 && long.TryParse(p[1], NumberStyles.None, CultureInfo.InvariantCulture, out long ms)) media.Seek(s.SourceId, ms);
                    break;
            }
        }

        private static string Hash(byte[] data)
        {
            using (var sha = System.Security.Cryptography.SHA256.Create())
                return BitConverter.ToString(sha.ComputeHash(data), 0, 8).Replace("-", "");
        }

        private static void Error(Exception e)
        {
            while ((e is TargetInvocationException || e is AggregateException || e is TypeInitializationException) && e.InnerException != null) e = e.InnerException;
            try { _out.WriteLine("{\"type\":\"error\",\"message\":" + Json.Text(e.GetType().Name + ": " + e.Message) + "}"); }
            catch (IOException) { /* AutoCAD ya no escucha */ }
        }
    }
}
