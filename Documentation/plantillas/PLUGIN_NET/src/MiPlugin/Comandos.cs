// Comandos de MiPlugin. Todo lo que hace un boton de la interfaz existe tambien aqui como comando.
using System;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Runtime;
using AcCore = Autodesk.AutoCAD.ApplicationServices.Core.Application;

namespace MiPlugin
{
    public sealed class Comandos
    {
        static Document Doc => AcCore.DocumentManager.MdiActiveDocument;
        static Editor Ed => Doc.Editor;
        static void Decir(string s) => Ed.WriteMessage(s);

        [CommandMethod("MIP", CommandFlags.Modal | CommandFlags.UsePickSet)]
        public void Principal()
        {
            try
            {
                // Seleccion implicita si existe; si no, pedir designar
                var psr = Ed.SelectImplied();
                if (psr.Status != PromptStatus.OK)
                {
                    psr = Ed.GetSelection(new PromptSelectionOptions { MessageForAdding = "\nDesigna objetos: " });
                    if (psr.Status != PromptStatus.OK) return;   // Esc: sin mensaje de error
                }

                int n = 0;
                var db = Doc.Database;
                using (var tr = db.TransactionManager.StartTransaction())
                {
                    foreach (SelectedObject so in psr.Value)
                    {
                        var ent = tr.GetObject(so.ObjectId, OpenMode.ForRead) as Entity;
                        if (ent == null) continue;
                        // ... trabajo; abrir ForWrite solo lo que se modifica
                        n++;
                    }
                    tr.Commit();
                }
                Decir("\nMiPlugin: " + n + " objeto(s) procesados.");
            }
            catch (System.Exception ex)
            {
                // Una excepcion sin capturar puede cerrar AutoCAD y perder el trabajo del usuario
                Decir("\nError en MiPlugin: " + ex.Message);
            }
        }

        [CommandMethod("MIPAYUDA", CommandFlags.Modal)]
        public void Ayuda()
        {
            Decir("\n--- MiPlugin " + Plugin.Version + " ---" +
                  "\nMIP        Comando principal" +
                  "\nMIPAYUDA   Esta lista\n");
        }
    }
}
