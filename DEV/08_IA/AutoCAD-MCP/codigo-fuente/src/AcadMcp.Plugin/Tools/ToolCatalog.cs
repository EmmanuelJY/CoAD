using System.Collections.Generic;
using AcadMcp.Core;

namespace AcadMcp
{
    internal static partial class ToolCatalog
    {
        public static List<ToolDef> Build() => new List<ToolDef>
        {
            // lectura
            DrawingInfo(),
            ListLayers(),
            QueryEntities(),
            GetEntities(),
            ListBlocks(),
            ListLayouts(),
            // escritura
            CreateEntities(),
            ModifyEntities(),
            ManageLayers(),
            // LISP y comandos
            ExecuteLisp(),
            LoadLisp(),
            RunCommand(),
            SystemVariables(),
            // vista e interacción
            ZoomTo(),
            CaptureView(),
            PickEntities(),
            PickPoint()
        };
    }
}
