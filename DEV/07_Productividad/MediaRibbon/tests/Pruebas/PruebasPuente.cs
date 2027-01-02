// Elección del programa, posición, nombres y mensajes entre MediaBridge.exe y el plugin.
using System;
using System.Collections.Generic;
using MediaBridge;

namespace MediaRibbon.Pruebas
{
    internal static class PruebasPuente
    {
        public static void Ejecutar(Action<string, bool> ok)
        {
            var dos = new List<Source> { new Source { Id = "Chrome" }, new Source { Id = "Spotify.exe", Playing = true } };
            ok("elige el que suena", Rules.Pick(dos, null, "Chrome") == "Spotify.exe");
            ok("respeta el fijado aunque esté en pausa", Rules.Pick(dos, "Chrome", "Spotify.exe") == "Chrome");
            ok("si el fijado se cerró, vuelve al automático", Rules.Pick(dos, "VLC", "Chrome") == "Spotify.exe");
            dos[1].Playing = false;
            ok("todo en pausa: el actual de Windows", Rules.Pick(dos, null, "Spotify.exe") == "Spotify.exe");
            ok("sin programas", Rules.Pick(new List<Source>(), null, null) == "");

            DateTimeOffset ahora = DateTimeOffset.UtcNow;
            TimeSpan S(double x) => TimeSpan.FromSeconds(x);
            ok("suma el tiempo transcurrido", Rules.Position(S(10), ahora - S(5), true, S(200), ahora) == 15000);
            ok("en pausa no avanza", Rules.Position(S(10), ahora - S(5), false, S(200), ahora) == 10000);
            ok("no pasa del final", Rules.Position(S(198), ahora - S(60), true, S(200), ahora) == 200000);
            ok("ignora fechas de 1601", Rules.Position(S(10), new DateTimeOffset(1601, 1, 1, 0, 0, 0, TimeSpan.Zero), true, S(200), ahora) == 10000);

            ok("nombre de navegador", Names.Friendly("MSEdge") == "Edge" && Names.Friendly("Brave") == "Brave");
            ok("nombre de app web", Names.Friendly("Chrome._crx_cinhimbnkkaeohfgghhklpknlkffjgod") == "Chrome (app)");
            ok("nombre de app de la tienda", Names.Friendly("Microsoft.ZuneMusic_8wekyb3d8bbwe!Microsoft.ZuneMusic") == "Reproductor multimedia");
            ok("nombre desconocido", Names.Friendly(@"C:\Apps\foobar2000.exe") == "foobar2000");

            var s = new Snapshot
            {
                Sources = dos, SourceId = "Chrome", Title = "Canción \"rara\" \\ 日本 🎵\n", Artist = "Ñandú", Playing = true,
                CanToggle = true, CanNext = true, CanSeek = true, Repeat = 2, Position = 61000, Duration = 200000, CoverKey = "AB"
            };
            string json = s.ToJson();
            BridgeMessage m = BridgeMessage.Parse(json);
            ok("un mensaje por línea y solo ASCII", json.IndexOf('\n') < 0 && json.TrimStart().Length == System.Text.Encoding.UTF8.GetByteCount(json));
            ok("los textos llegan intactos", m.State.Title == s.Title && m.State.Artist == "Ñandú" && m.State.Status == "Chrome");
            ok("los datos llegan intactos", m.State.Playing && m.State.CanSeek && !m.State.CanShuffle && m.State.Repeat == 2 &&
                                            m.State.Position == 61000 && m.State.Duration == 200000 && m.State.SourceCount == 2);
            ok("sin programas: estado vacío", !BridgeMessage.Parse(new Snapshot().ToJson()).State.Active);
            ok("portada", BridgeMessage.Parse("{\"type\":\"cover\",\"key\":\"A\",\"data\":\"AQID\"}").Cover.Length == 3 &&
                          BridgeMessage.Parse("{\"type\":\"cover\",\"key\":\"\",\"data\":\"\"}").Cover == null);
            string antes = s.Signature();
            s.Position += 5000;
            ok("la posición sola no cambia la firma", s.Signature() == antes);

            string f1 = BridgeMessage.NextSource(m.Sources, null), f2 = BridgeMessage.NextSource(m.Sources, f1);
            ok("Fuente recorre los programas y vuelve al automático", f1 == "Chrome" && f2 == "Spotify.exe" && BridgeMessage.NextSource(m.Sources, f2) == null);
        }
    }
}
