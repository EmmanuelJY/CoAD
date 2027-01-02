// Pruebas de lectura de rutinas, novedades y busqueda (sin AutoCAD).
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using LispManager;

int failed = 0, passed = 0;
void Check(bool ok, string name) { if (ok) passed++; else { failed++; Console.WriteLine("FALLA: " + name); } }

var cmds = Scanner.Commands(";;; (defun c:NO1 () )\n;| (defun c:NO2 ()) |;\n(setq s \"(defun c:NO3 ())\")\n; Dibuja algo\n(DEFUN C:abc (/ x) x)\n(defun PFX:util () 1)\n( defun ; nota\n  c:-DEF () )\n(defun c:ABC () )");
Check(cmds.Select(c => c.Name).SequenceEqual(new[] { "ABC", "-DEF" }), "comandos: " + string.Join(",", cmds.Select(c => c.Name)));
Check(cmds[0].Note == "Dibuja algo", "nota del comando");

var tmp = Path.Combine(Path.GetTempPath(), "lsm_" + Guid.NewGuid().ToString("N"));
var dev = Path.Combine(tmp, "DEV");
Directory.CreateDirectory(Path.Combine(dev, "01_Area", "Uno"));
Directory.CreateDirectory(Path.Combine(dev, "_versiones"));
File.WriteAllText(Path.Combine(tmp, "herramientas.json"), "{\"herramientas\":[{\"ruta\":\"DEV/01_Area/Uno\",\"proposito\":\"Proposito uno\",\"estado\":\"beta\"}]}");
var one = Path.Combine(dev, "01_Area", "Uno", "Uno.lsp");
File.WriteAllText(one, ";;; @herramienta Uno\n;;; @version 1.0 2026-01-01\n;;; ----\n(defun c:UNO () )\n");
File.WriteAllText(Path.Combine(dev, "_versiones", "Viejo.lsp"), "(defun c:VIEJO () )");

var roots = new List<string> { dev };
var excluded = new Config().Excluded;
var state = new State();
var now = new DateTime(2026, 6, 1);
List<LispFile> Scan(out List<string> ok) => Scanner.Scan(roots, excluded, out ok);
List<Event> Merge(DateTime at) { var f = Scan(out var ok); return state.Merge(f, ok, roots, at); }

var files = Scan(out _);
Check(files.Count == 1 && files[0].Group == "01_Area", "escaneo y exclusion");
Check(files[0].Version == "1.0 2026-01-01" && files[0].Description == "Proposito uno" && files[0].Status == "beta", "cabecera y manifiesto");
Check(Merge(now).Count == 0, "la primera lectura es linea base");

File.WriteAllText(one, File.ReadAllText(one).Replace("\n", "\r\n"));
Check(Merge(now.AddHours(1)).Count == 0, "cambiar saltos de linea no es novedad");

File.AppendAllText(one, "(defun c:UNODOS () )\n");
var ev = Merge(now.AddHours(2));
Check(ev.Any(e => e.Kind == State.NewCommand && e.Command == "UNODOS") && ev.Any(e => e.Kind == State.UpdatedLisp), "comando nuevo");

var two = Path.Combine(dev, "01_Area", "Dos.lsp");
File.WriteAllText(two, "(defun c:DOS () )");
Check(Merge(now.AddHours(3)).Single().Kind == State.NewLisp, "lisp nuevo");
Check(state.Recent(state.Files.Single(e => e.Path == two).Added, 15, now.AddDays(1)), "novedad vigente");
Check(!state.Recent(state.Files.Single(e => e.Path == two).Added, 15, now.AddDays(30)), "novedad vencida");

var moved = Path.Combine(dev, "Dos.lsp");
File.Move(two, moved);
Check(Merge(now.AddHours(4)).Count == 0 && state.Files.Any(e => e.Path == moved && e.Added != null), "mover no es novedad");

var away = dev + "_fuera";
Directory.Move(dev, away);
Check(Merge(now.AddHours(5)).Count == 0 && state.Files.Count == 2, "carpeta desconectada no borra");
Directory.Move(away, dev);
File.Delete(moved);
Check(Merge(now.AddHours(6)).Single().Kind == State.RemovedLisp, "lisp retirado");

Check(Search.Match("medic*", "Medición") && Search.Match("uno,dos", "DOS") && !Search.Match("!uno", "Uno.lsp") && Search.Match("=uno", "UNO") && !Search.Match("=un", "UNO") && Search.Match("", "x"), "busqueda");

Store.Folder = Path.Combine(tmp, "cfg");
Store.Save("state.json", state);
Check(Store.Load<State>("state.json").Files.Count == state.Files.Count, "guardar y leer");

// Informe de las rutinas del repositorio, si se pasa su carpeta
if (args.Length > 0 && Directory.Exists(Path.Combine(args[0], "..", "..")))
{
    var real = Scanner.Scan(new[] { Path.GetFullPath(Path.Combine(args[0], "..", "..")) }, excluded, out _);
    Console.WriteLine("Repositorio: " + real.Count + " rutinas, " + real.Sum(f => f.Commands.Count) + " comandos.");
}

Directory.Delete(tmp, true);
Console.WriteLine(passed + " pruebas correctas, " + failed + " fallidas");
return failed == 0 ? 0 : 1;
