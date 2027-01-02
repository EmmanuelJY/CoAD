// Comandos de LispManager. Todo lo que hace la paleta se puede hacer tambien desde aqui.
using System;
using System.IO;
using System.Linq;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Runtime;
using AcCore = Autodesk.AutoCAD.ApplicationServices.Core.Application;

namespace LispManager
{
    public sealed class Commands
    {
        static Editor Ed => AcCore.DocumentManager.MdiActiveDocument.Editor;

        static void Safe(Action action)
        {
            try { action(); }
            catch (System.Exception ex) { Plugin.Say("\nError en LispManager: " + ex.Message + "\n"); }
        }

        [CommandMethod("LSM", CommandFlags.Modal)]
        public void Open() => Safe(() => Plugin.ShowPalette());

        [CommandMethod("LSMSCAN", CommandFlags.Modal)]
        public void Scan() => Safe(() => { Plugin.Rescan(); Plugin.Say("\nActualizando la lista de rutinas...\n"); });

        [CommandMethod("LSMNEWS", CommandFlags.Modal)]
        public void News() => Safe(() =>
        {
            int n = 0;
            foreach (var e in Plugin.State.Files)
            {
                var commands = e.NewCommands.Keys.Where(c => Plugin.IsNewCommand(e, c)).ToList();
                var kind = Plugin.IsNew(e) ? State.NewLisp : Plugin.IsUpdated(e) ? State.UpdatedLisp : null;
                if (kind == null && commands.Count == 0) continue;
                Plugin.Say("\n" + (kind ?? "Comandos nuevos") + ": " + Path.GetFileName(e.Path) +
                           (commands.Count > 0 ? "  -> nuevos: " + string.Join(", ", commands) : ""));
                n++;
            }
            Plugin.Say(n == 0 ? "\nSin novedades.\n" : "\n" + n + " rutina(s) con novedades. LSMSEEN las marca como vistas.\n");
        });

        [CommandMethod("LSMSEEN", CommandFlags.Modal)]
        public void Seen() => Safe(() => { Plugin.MarkSeen(); Plugin.Say("\nNovedades marcadas como vistas.\n"); });

        [CommandMethod("LSMCFG", CommandFlags.Modal)]
        public void Configure() => Safe(() =>
        {
            Plugin.Say("\nCarpetas: " + (Plugin.Config.Folders.Count == 0 ? "(ninguna)" : ""));
            for (int i = 0; i < Plugin.Config.Folders.Count; i++) Plugin.Say("\n  " + (i + 1) + ". " + Plugin.Config.Folders[i]);
            var k = new PromptKeywordOptions("\nAccion [Agregar/Quitar/Dias/Salir] <Salir>: ", "Agregar Quitar Dias Salir") { AllowNone = true };
            var r = Ed.GetKeywords(k);
            if (r.Status != PromptStatus.OK) return;
            if (r.StringResult == "Agregar")
            {
                var p = Ed.GetString(new PromptStringOptions("\nRuta de la carpeta: ") { AllowSpaces = true });
                var folder = p.StringResult.Trim().Trim('"');
                if (p.Status != PromptStatus.OK || folder.Length == 0) return;
                if (!Directory.Exists(folder)) { Plugin.Say("\nNo existe esa carpeta.\n"); return; }
                Plugin.AddFolder(folder);
            }
            else if (r.StringResult == "Quitar")
            {
                var p = Ed.GetInteger(new PromptIntegerOptions("\nNumero de la carpeta a quitar: ") { LowerLimit = 1, UpperLimit = Math.Max(1, Plugin.Config.Folders.Count) });
                if (p.Status == PromptStatus.OK && p.Value <= Plugin.Config.Folders.Count) Plugin.RemoveFolder(Plugin.Config.Folders[p.Value - 1]);
            }
            else if (r.StringResult == "Dias")
            {
                var p = Ed.GetInteger(new PromptIntegerOptions("\nDias que una novedad se muestra como nueva: ") { DefaultValue = Plugin.Config.NewDays, LowerLimit = 1, UpperLimit = 365 });
                if (p.Status != PromptStatus.OK) return;
                Plugin.Config.NewDays = p.Value;
                Plugin.SaveConfig();
                Plugin.Refresh();
            }
        });

        [CommandMethod("LSMHELP", CommandFlags.Modal)]
        public void Help() => Plugin.Say("\n--- LispManager " + Plugin.Version + " ---" +
            "\nLSM       Abre el administrador (paleta acoplable)" +
            "\nLSMSCAN   Vuelve a leer las carpetas" +
            "\nLSMNEWS   Lista las novedades en la linea de comandos" +
            "\nLSMSEEN   Marca las novedades como vistas" +
            "\nLSMCFG    Carpetas y dias de novedad" +
            "\nLSMHELP   Esta lista\n");
    }
}
