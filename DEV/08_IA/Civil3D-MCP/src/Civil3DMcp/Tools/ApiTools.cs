// Cobertura del resto de Civil 3D: búsqueda en la API, llamadas por pasos y comandos.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using AcadMcp;
using AcadMcp.Core;
using Autodesk.AutoCAD.DatabaseServices;
using D = System.Collections.Generic.Dictionary<string, object>;

namespace Civil3DMcp
{
    internal static partial class ToolCatalog
    {
        private static ToolDef ApiSearch() => new ToolDef
        {
            Name = "api_search", Title = "Buscar en la API de Civil 3D", ReadOnly = true,
            Description = "Busca en la API .NET instalada. Con 'type' da las firmas exactas de una clase o los valores de un enumerado; con 'query' busca " +
                          "clases y miembros que contengan ese texto (en inglés). Úsala antes de api_call.",
            InputSchema = Schema.Obj(new D
            {
                ["query"] = Schema.Str("Texto, p. ej. \"superelevation\""), ["type"] = Schema.Str("Clase, p. ej. \"Alignment\""),
                ["inherited"] = Schema.Bool("Con 'type', incluir miembros heredados"), ["limit"] = Schema.Int("Máximo de resultados (80)")
            }),
            Handler = a => ToolResult.Data(MainThread.Run(() =>
            {
                const BindingFlags own = BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly;
                int limit = Args.Int(a, "limit", 80);
                if (Args.Has(a, "type"))
                {
                    var t = Reflect.FindType(Args.Str(a, "type"));
                    if (t.IsEnum) return (object)new D { ["type"] = t.FullName, ["values"] = Enum.GetNames(t).ToList() };
                    var bf = Args.Bool(a, "inherited") ? BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static | BindingFlags.FlattenHierarchy : own;
                    return new D
                    {
                        ["type"] = t.FullName, ["base"] = t.BaseType?.FullName,
                        ["constructors"] = t.GetConstructors().Select(Reflect.Signature).ToList(),
                        ["properties"] = t.GetProperties(bf).Select(p => Reflect.TypeName(p.PropertyType) + " " + p.Name + (p.GetIndexParameters().Length > 0 ? "[" + string.Join(", ", p.GetIndexParameters().Select(i => i.ParameterType.Name)) + "]" : "") +
                                                                 " {" + (p.CanRead ? "get;" : "") + (p.CanWrite ? "set;" : "") + "}").ToList(),
                        ["methods"] = t.GetMethods(bf).Where(m => !m.IsSpecialName && m.DeclaringType != typeof(object)).Select(Reflect.Signature).ToList()
                    };
                }
                string q = Args.Str(a, "query");
                if (string.IsNullOrWhiteSpace(q)) throw new ArgumentException("Indica 'query' o 'type'.");
                Func<string, bool> has = s => s != null && s.IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0;
                var civil = Reflect.Types().Where(t => t.Namespace.StartsWith("Autodesk.Civil")).ToList();
                var types = civil.Where(t => has(t.Name)).Select(t => t.FullName).ToList();
                var members = civil.Where(t => !t.IsEnum).SelectMany(t => t.GetMembers(own).Where(m => has(m.Name) && !(m is MethodInfo mi && mi.IsSpecialName) && !(m is ConstructorInfo) && !(m is Type))
                    .Select(m => t.Name + "." + (m is MethodInfo mm ? Reflect.Signature(mm) : m.Name))).Distinct().ToList();
                return new D { ["types_found"] = types.Count, ["types"] = types.Take(limit).ToList(), ["members_found"] = members.Count, ["members"] = members.Take(limit).ToList() };
            }, 60000, waitIdle: false))
        };

        private static ToolDef ApiCall() => WriteTool("api_call", "Llamar a la API de Civil 3D",
            "Ejecuta pasos con la API .NET de Civil 3D en una sola transacción (si uno falla, no queda nada). Cubre lo que no tiene herramienta propia. " +
            "Cada paso lleva UNA acción:\n" +
            "- {open: objeto, write: true} abre un objeto por nombre, handle o variable ObjectId\n" +
            "- {on: \"$x\", get: \"Propiedad\"} | {on: \"$x\", index: clave} | {on: \"$x\", set: \"Propiedad\", value: v} | {on: \"$x\", call: \"Metodo\", args: [...]}\n" +
            "- {type: \"Clase\", call: \"MetodoEstatico\", args: [...]} | {type: \"Clase\", get: \"PropiedadEstatica\"} | {type: \"Clase\", new: true, args: [...]}\n" +
            "'as' da nombre al resultado ($nombre); también $0, $1... por índice. Fijas: $civil, $db, $styles, $settings. " +
            "Los parámetros ref de salida se omiten y se devuelven en 'out'. ObjectId: nombre, tipo:nombre, handle:XX o \"null\". Puntos: [x, y] o [x, y, z]. Enumerados por nombre.\n" +
            "Ejemplo: [{\"open\":\"alignment:EJE\",\"write\":true,\"as\":\"a\"},{\"on\":\"$a\",\"call\":\"GetStationSet\",\"args\":[\"Major\",100]}]", new D
            {
                ["steps"] = Schema.Arr(Schema.AnyObj("Paso"), "Pasos en orden"),
                ["depth"] = Schema.Int("Detalle de los resultados (1 por defecto, máximo 4)"), ["max_items"] = Schema.Int("Máximo por colección (50)"),
                ["return_only_last"] = Schema.Bool("Devolver solo el último resultado"),
                ["dry_run"] = Schema.Bool("Ejecutar y deshacer: sirve para comprobar sin cambiar el dibujo")
            }, R("steps"), (c, a) =>
            {
                var vars = new Dictionary<string, object>();
                var steps = Args.List(a, "steps");
                int depth = Math.Max(1, Math.Min(4, Args.Int(a, "depth", 1))), max = Args.Int(a, "max_items", 50);
                bool last = Args.Bool(a, "return_only_last");
                var results = new List<object>();
                for (int i = 0; i < steps.Count; i++)
                {
                    var s = steps[i] as D ?? throw new ArgumentException("steps[" + i + "] no es un objeto.");
                    var outs = new D();
                    object r;
                    try { r = Step(c, s, vars, outs); }
                    catch (Exception ex) { throw new InvalidOperationException("Paso " + i + ": " + ex.Message + " No se guardó ningún cambio.", ex); }
                    vars[i.ToString()] = r;
                    if (Args.Has(s, "as")) vars[Args.Str(s, "as")] = r;
                    foreach (var kv in outs) vars[(Args.Str(s, "as") ?? i.ToString()) + "." + kv.Key] = kv.Value;
                    if (last && i < steps.Count - 1) continue;
                    var d = new D { ["step"] = i, ["result"] = Civ.Describe(c, r, depth, max) };
                    if (outs.Count > 0) d["out"] = outs.ToDictionary(k => k.Key, k => Civ.Describe(c, k.Value, 1, max));
                    results.Add(d);
                }
                var res = new D { ["results"] = results };
                if (Args.Bool(a, "dry_run")) throw new DryRun(AcadMcp.Core.Json.Serialize(res));
                return res;
            }, destructive: true, timeoutMs: 600000).WithDryRun();

        private sealed class DryRun : Exception
        {
            public DryRun(string json) : base(json) { }
        }

        private static ToolDef WithDryRun(this ToolDef t)
        {
            var inner = t.Handler;
            t.Handler = a =>
            {
                try { return inner(a); }
                catch (DryRun d) { return ToolResult.Data("{\"dry_run\":true,\"changes_saved\":false,\"data\":" + d.Message + "}"); }
            };
            return t;
        }

        private static object Step(Ctx c, D s, Dictionary<string, object> vars, D outs)
        {
            if (Args.Has(s, "open"))
            {
                string o = Args.Str(s, "open");
                ObjectId id;
                if (o.StartsWith("$"))
                {
                    var v = Reflect.Var(c, o, vars);
                    id = v is ObjectId oid ? oid : v is Autodesk.AutoCAD.DatabaseServices.DBObject dbo ? dbo.ObjectId : throw new ArgumentException(o + " no es un ObjectId.");
                }
                else id = Civ.Find(c, o);
                return c.Tr.GetObject(id, Args.Bool(s, "write") ? OpenMode.ForWrite : OpenMode.ForRead);
            }
            object target = null;
            Type type;
            if (Args.Has(s, "on"))
            {
                string on = Args.Str(s, "on");
                target = Reflect.Var(c, on.StartsWith("$") ? on : "$" + on, vars) ?? throw new ArgumentException(on + " está vacío.");
                type = target.GetType();
            }
            else type = Reflect.FindType(Civ.Req(s, "type"));

            if (Args.Bool(s, "new")) return Reflect.Invoke(c, type, null, null, Args.List(s, "args"), vars, outs);
            if (Args.Has(s, "call")) return Reflect.Invoke(c, type, target, Args.Str(s, "call"), Args.List(s, "args"), vars, outs);
            if (Args.Has(s, "get")) return Reflect.GetProperty(type, target, Args.Str(s, "get"));
            if (s.ContainsKey("index")) return Reflect.GetIndex(c, target, s["index"], vars);
            if (Args.Has(s, "set"))
            {
                if (target == null) throw new ArgumentException("'set' necesita 'on'.");
                if (target.GetType().IsValueType) throw new ArgumentException("No se puede cambiar una estructura suelta: crea otra con new.");
                Reflect.SetProperty(c, target, Args.Str(s, "set"), Args.Get(s, "value"), vars);
                return Civ.Try(() => Reflect.GetProperty(type, target, Args.Str(s, "set")));
            }
            throw new ArgumentException("El paso no tiene acción (open, get, index, set, call o new).");
        }

        private static ToolDef RunCivilCommand() => new ToolDef
        {
            Name = "run_civil_command", Title = "Ejecutar comando de Civil 3D", Destructive = true,
            Description = "Envía un comando a la línea de comandos, para lo que Civil 3D no ofrece en su API: _AeccExportLandXML, _AeccImportLandXML, " +
                          "_AeccCreateParcelFromObjects, _AeccCreateGrading, _AeccCreateViewFrames, _AeccCreateSheets, _AeccReportsManager... " +
                          "Casi todos abren un cuadro de diálogo que el usuario completa en pantalla: avísale antes. Vuelve enseguida, sin esperar.",
            InputSchema = Schema.Obj(new D { ["command"] = Schema.Str("Texto tal como se escribe (espacio o \\n = Intro)") }, "command"),
            Handler = a =>
            {
                string cmd = Civ.Req(a, "command");
                if (!cmd.EndsWith(" ") && !cmd.EndsWith("\n")) cmd += "\n";
                MainThread.Run(() => { AcadUtil.Doc().SendStringToExecute(cmd, true, false, true); return true; }, 30000, waitIdle: false);
                return ToolResult.Data(new D { ["status"] = "enviado", ["note"] = "Si abre un cuadro de diálogo, el usuario debe completarlo. Hasta entonces las demás herramientas esperan." });
            }
        };
    }
}
