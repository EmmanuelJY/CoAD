// Lista de herramientas MCP y ayudas para definirlas.
using System;
using System.Collections.Generic;
using System.Linq;
using AcadMcp.Core;
using D = System.Collections.Generic.Dictionary<string, object>;

namespace Civil3DMcp
{
    internal static partial class ToolCatalog
    {
        public static List<ToolDef> Build() => new List<ToolDef>
        {
            // generales
            CivilInfo(), ListObjects(), GetObject(), SetProperties(), DeleteObjects(), ListStyles(), RebuildObjects(),
            // puntos
            CreatePoints(), QueryPoints(), CreatePointGroup(), ImportExportPoints(),
            // superficies
            CreateSurface(), EditSurface(), QuerySurface(), ExtractSurface(),
            // alineamientos y perfiles
            CreateAlignment(), EditAlignment(), QueryAlignment(),
            CreateProfile(), EditProfile(), QueryProfile(), CreateProfileView(),
            // ensamblajes y corredores
            CreateAssembly(), CreateCorridor(), EditCorridor(), QueryCorridor(),
            // secciones y volúmenes
            CreateSampleLines(), QuerySections(), SectionVolumes(), CreateSectionViews(),
            // redes, líneas características, etiquetas y referencias
            CreatePipeNetwork(), QueryPipeNetwork(), CreateFeatureLine(), EditFeatureLine(), CreateLabels(), DataShortcutsTool(),
            // cobertura del resto de la API
            ApiSearch(), ApiCall(), RunCivilCommand()
        };

        private static ToolDef ReadTool(string name, string title, string desc, D props, string[] req, Func<Ctx, D, object> f) =>
            new ToolDef
            {
                Name = name, Title = title, Description = desc, ReadOnly = true, InputSchema = Schema.Obj(props, req),
                Handler = a => Civ.Run(c => f(c, a))
            };

        private static ToolDef WriteTool(string name, string title, string desc, D props, string[] req, Func<Ctx, D, object> f,
                                         bool destructive = false, int timeoutMs = 300000) =>
            new ToolDef
            {
                Name = name, Title = title, Description = desc, Destructive = destructive, InputSchema = Schema.Obj(props, req),
                Handler = a => Civ.Run(c => f(c, a), timeoutMs, write: true)
            };

        private static string[] R(params string[] names) => names;

        private static D PointList(string desc) =>
            Schema.Arr(new D { ["type"] = "array", ["items"] = new D { ["type"] = "number" } }, desc);

        private static D StationArg(string desc) =>
            new D { ["description"] = desc + " Número o texto tipo \"1+250.50\".", ["type"] = new List<object> { "number", "string" } };
    }
}
