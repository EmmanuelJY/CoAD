using System;
using System.Collections.Generic;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using AcadMcp.Core;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Geometry;
using static AcadMcp.AcadUtil;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Application;

namespace AcadMcp
{
    internal sealed class NativeLispUnavailableException : Exception
    {
        public NativeLispUnavailableException(string m) : base(m) { }
    }

    /// <summary>LISP, comandos, vista, selección interactiva, captura y variables de sistema.</summary>
    internal static partial class ToolCatalog
    {
        // acedEvaluateLisp no está expuesto en .NET; se llama directamente desde accore.dll (x64).
        [DllImport("accore.dll", CharSet = CharSet.Unicode, CallingConvention = CallingConvention.Cdecl,
                   EntryPoint = "?acedEvaluateLisp@@YAHPEB_WAEAPEAUresbuf@@@Z")]
        private static extern int acedEvaluateLisp(string lispExpression, out IntPtr result);

        private const int RTNORM = 5100;

        /// <summary>Evalúa AutoLISP y convierte el resultado a JSON. Lanza excepción con el mensaje de error de LISP.</summary>
        internal static object EvalLisp(string code)
        {
            string wrapped =
                "(progn (vl-load-com) " +
                "(setq *mcp-r* (vl-catch-all-apply (function (lambda () " + code + "\n)) nil)) " +
                "(if (vl-catch-all-error-p *mcp-r*) (list \"__MCP_ERR__\" (vl-catch-all-error-message *mcp-r*)) (list \"__MCP_OK__\" *mcp-r*)))";

            int status;
            IntPtr ptr;
            try { status = acedEvaluateLisp(wrapped, out ptr); }
            catch (EntryPointNotFoundException ex) { throw new NativeLispUnavailableException(ex.Message); }
            catch (DllNotFoundException ex) { throw new NativeLispUnavailableException(ex.Message); }
            // El código va envuelto en vl-catch-all-apply: si aun así no devuelve RTNORM, la vía nativa no funciona aquí.
            if (status != RTNORM)
                throw new NativeLispUnavailableException("acedEvaluateLisp devolvió " + status);
            if (ptr == IntPtr.Zero) return null;

            using (var rb = ResultBuffer.Create(ptr, true))
            {
                var arr = rb.AsArray();
                int i = 0;
                var top = arr.Length > 0 ? ParseRb(arr, ref i) : null;
                if (top is List<object> l && l.Count == 2 && l[0] is string tag)
                {
                    if (tag == "__MCP_ERR__") throw new InvalidOperationException("Error de AutoLISP: " + l[1]);
                    if (tag == "__MCP_OK__") return l[1];
                }
                return top;
            }
        }

        internal static object ParseRbPublic(TypedValue[] arr, ref int i) => ParseRb(arr, ref i);

        private static object ParseRb(TypedValue[] arr, ref int i)
        {
            var tv = arr[i++];
            switch ((int)tv.TypeCode)
            {
                case 5016: // RTLB
                    {
                        var list = new List<object>();
                        while (i < arr.Length)
                        {
                            int code = (int)arr[i].TypeCode;
                            if (code == 5017) { i++; return list; }               // RTLE
                            if (code == 5018)                                      // RTDOTE: (a . b)
                            {
                                i++;
                                if (list.Count == 2) return new List<object> { list[0], ".", list[1] };
                                list.Insert(list.Count - 1, ".");
                                return list;
                            }
                            list.Add(ParseRb(arr, ref i));
                        }
                        return list;
                    }
                case 5019: return null;              // nil
                case 5021: return true;              // T
                case 5003: case 5010: return Convert.ToInt64(tv.Value);
                case 5001: case 5004: case 5008: return R(Convert.ToDouble(tv.Value));
                case 5005: return tv.Value as string;
                case 5002:
                    if (tv.Value is Point2d p2) return P2(p2);
                    if (tv.Value is Point3d p2b) return P2(p2b);
                    return tv.Value?.ToString();
                case 5009:
                    if (tv.Value is Point3d p3) return P(p3);
                    return tv.Value?.ToString();
                case 5006:
                    if (tv.Value is ObjectId id)
                    {
                        string h = id.IsNull ? null : H(id);
                        return new Dictionary<string, object> { ["ename"] = h };
                    }
                    return tv.Value?.ToString();
                case 5007:
                    if (tv.Value is SelectionSet ss)
                        return new Dictionary<string, object> { ["selection_set"] = ss.GetObjectIds().Select(o => (object)H(o)).ToList() };
                    return "<selection set>";
                case 5014: return null;              // void
                default: return ToJsonValue(tv.Value);
            }
        }

        private static ToolDef ExecuteLisp() => new ToolDef
        {
            Name = "execute_lisp",
            Title = "Ejecutar AutoLISP",
            Destructive = true,
            Description =
                "Evalúa código AutoLISP en el dibujo activo y devuelve el valor de la última expresión convertido a JSON " +
                "(listas -> arreglos, pares punteados -> [a, \".\", b], entidades -> {ename: handle}). " +
                "Puede contener varias expresiones. Úsalo para llamar funciones LISP ya cargadas (p. ej. (mi-funcion arg)), " +
                "leer datos con entget/vla-get-*, o definir funciones nuevas con defun. Los errores de LISP se devuelven como error. " +
                "Se ejecuta por la línea de comandos, así que (command ...) funciona. Si el código pide datos al usuario " +
                "(getpoint, ssget...), espera a que responda en AutoCAD hasta timeout_s; avísale antes. " +
                "Falla si hay otro comando en curso en AutoCAD.",
            InputSchema = Schema.Obj(new Dictionary<string, object>
            {
                ["code"] = Schema.Str("Código AutoLISP, p. ej. (length (vl-remove-if-not ...))"),
                ["timeout_s"] = Schema.Int("Tiempo máximo en segundos (por defecto 60)")
            }, "code"),
            Handler = a =>
            {
                string code = Args.Str(a, "code");
                if (string.IsNullOrWhiteSpace(code)) throw new ArgumentException("Falta 'code'");
                int timeout = Math.Max(5, Args.Int(a, "timeout_s", 60)) * 1000;
                var result = EvalLispAuto(code, timeout, out string method);
                return ToolResult.Data(new Dictionary<string, object> { ["result"] = result, ["method"] = method });
            }
        };

        // La vía nativa (acedEvaluateLisp) devuelve error 1 cuando se llama desde el contexto de comando del plugin
        // (AutoLISP no está activo ahí; comprobado en AutoCAD 2026 y 2027). Por eso la vía por defecto es la
        // línea de comandos; la nativa solo se prueba si se pide con ACAD_MCP_LISP=native.
        private static volatile bool _nativeLispDisabled =
            Environment.GetEnvironmentVariable("ACAD_MCP_LISP") != "native";

        /// <summary>
        /// Evalúa LISP: primero por la vía nativa (síncrona y rápida); si no está disponible en esta versión de AutoCAD,
        /// por la línea de comandos con retorno a través de (acadmcp-return). Llamar desde el hilo del servidor HTTP.
        /// </summary>
        internal static object EvalLispAuto(string code, int timeoutMs, out string method)
        {
            if (!_nativeLispDisabled)
            {
                try
                {
                    var r = AcadThread.Run(() =>
                    {
                        using (Doc().LockDocument()) return EvalLisp(code);
                    }, timeoutMs);
                    method = "native";
                    return r;
                }
                catch (NativeLispUnavailableException ex)
                {
                    _nativeLispDisabled = true;
                    Core.FileLog.Write("acedEvaluateLisp no disponible, se usa la línea de comandos: " + ex.Message);
                }
            }
            method = "command_line";
            return LispBridge.Eval(code, timeoutMs);
        }

        private static ToolDef LoadLisp() => new ToolDef
        {
            Name = "load_lisp",
            Title = "Cargar archivos LISP",
            Destructive = true,
            Description = "Carga uno o varios archivos .lsp/.fas/.vlx en el dibujo activo (equivale a APPLOAD / (load \"ruta\")). " +
                          "Si SECURELOAD está activo y la carpeta no está en TRUSTEDPATHS, no carga y lo indica (el aviso de seguridad " +
                          "es modal y bloquearía AutoCAD). En ese caso pide al usuario que agregue la carpeta a las ubicaciones de confianza, " +
                          "o reintenta con allow_security_prompt=true si el usuario está frente a AutoCAD para aceptar el aviso.",
            InputSchema = Schema.Obj(new Dictionary<string, object>
            {
                ["paths"] = Schema.StrArr("Rutas completas de los archivos"),
                ["allow_security_prompt"] = Schema.Bool("Cargar aunque aparezca el aviso de seguridad (el usuario debe aceptarlo en pantalla)")
            }, "paths"),
            Handler = a =>
            {
                var paths = Args.List(a, "paths")?.Select(o => Convert.ToString(o)).Where(p => !string.IsNullOrWhiteSpace(p)).ToList()
                            ?? new List<string>();
                var results = new List<object>();
                foreach (var p in paths)
                {
                    var item = new Dictionary<string, object> { ["path"] = p };
                    try
                    {
                        if (!File.Exists(p)) throw new FileNotFoundException("No existe el archivo");
                        // Con SECURELOAD activo, una carpeta que no es de confianza abre un aviso modal que bloquea la carga.
                        // No se cambia TRUSTEDPATHS desde aquí: se informa para que el usuario decida.
                        var trust = Args.Bool(a, "allow_security_prompt") ? null
                            : AcadThread.Run(() => TrustStatus(Path.GetDirectoryName(Path.GetFullPath(p))), 30000, commandContext: false);
                        if (trust != null)
                        {
                            item["loaded"] = false;
                            item["error"] = trust;
                            results.Add(item);
                            continue;
                        }
                        string lispPath = p.Replace("\\", "/").Replace("\"", "\\\"");
                        EvalLispAuto("(load \"" + lispPath + "\")", 120000, out string method);
                        item["loaded"] = true;
                        item["method"] = method;
                    }
                    catch (System.Exception ex)
                    {
                        item["loaded"] = false;
                        item["error"] = ex.Message;
                    }
                    results.Add(item);
                }
                return ToolResult.Data(new Dictionary<string, object> { ["files"] = results });
            }
        };

        /// <summary>null si la carpeta se puede cargar sin aviso; si no, el motivo y cómo resolverlo.</summary>
        internal static string TrustStatus(string folder)
        {
            int secure = Convert.ToInt32(AcApp.GetSystemVariable("SECURELOAD"));
            if (secure == 0) return null;
            string trusted = Convert.ToString(AcApp.GetSystemVariable("TRUSTEDPATHS")) ?? "";
            string norm = folder.TrimEnd('\\', '/');
            foreach (var part in trusted.Split(';'))
            {
                string q = part.Trim();
                bool sub = q.EndsWith("\\...");
                if (sub) q = q.Substring(0, q.Length - 4);
                q = q.TrimEnd('\\', '/');
                if (q.Length == 0) continue;
                if (norm.Equals(q, StringComparison.OrdinalIgnoreCase)) return null;
                if (sub && norm.StartsWith(q + "\\", StringComparison.OrdinalIgnoreCase)) return null;
            }
            return "La carpeta '" + norm + "' no es de confianza (SECURELOAD=" + secure + ") y AutoCAD mostraría un aviso que bloquea la carga" +
                   (secure == 2 ? " o la rechazaría" : "") + ". Agrégala en Opciones > Archivos > Ubicaciones de confianza " +
                   "(o en TRUSTEDPATHS, con '\\...' al final para incluir subcarpetas).";
        }

        // ------------------------------------------------------------------ run_command
        private static ToolDef RunCommand() => new ToolDef
        {
            Name = "run_command",
            Title = "Ejecutar comando",
            Destructive = true,
            Description =
                "Ejecuta comandos de AutoCAD (también comandos LISP del usuario como HATCHTRAMOS).\n" +
                "- Modo asíncrono (por defecto): 'command' es el texto tal cual se escribiría en la línea de comandos " +
                "(espacio o \\n = Intro), p. ej. \"_.ZOOM _E \" o \"HATCHTRAMOS\". Vuelve enseguida; el comando sigue en AutoCAD " +
                "y puede pedir datos al usuario. Usa esto para comandos interactivos.\n" +
                "- Modo síncrono (wait=true): 'tokens' es la lista de argumentos para Editor.Command, p. ej. " +
                "[\"_.LAYER\", \"_M\", \"EJE\", \"\"] o [\"_.LINE\", [0,0], [10,0], \"\"]. Espera a que termine. " +
                "Solo para comandos no interactivos con todas las respuestas incluidas.",
            InputSchema = Schema.Obj(new Dictionary<string, object>
            {
                ["command"] = Schema.Str("Texto del comando (modo asíncrono)"),
                ["tokens"] = Schema.Arr(Schema.Any("Texto, número o punto [x,y]"), "Argumentos (modo síncrono)"),
                ["wait"] = Schema.Bool("true = síncrono con 'tokens'")
            }),
            Handler = a =>
            {
                bool wait = Args.Bool(a, "wait") || Args.Has(a, "tokens");
                if (wait)
                {
                    var tokens = Args.List(a, "tokens");
                    if (tokens == null || tokens.Count == 0) throw new ArgumentException("Falta 'tokens'");
                    var args = tokens.Select(t =>
                    {
                        if (t is List<object>) return (object)ToP3(Args.Point(t));
                        if (t is double || t is long) return Args.ToDouble(t, 0);
                        return Convert.ToString(t, System.Globalization.CultureInfo.InvariantCulture);
                    }).ToArray();
                    AcadThread.Run(() =>
                    {
                        var ed = Doc().Editor;
                        ed.Command(args);
                        return true;
                    }, 120000);
                    return ToolResult.Data(new Dictionary<string, object> { ["status"] = "completado" });
                }
                string cmd = Args.Str(a, "command");
                if (string.IsNullOrWhiteSpace(cmd)) throw new ArgumentException("Falta 'command'");
                if (!cmd.EndsWith(" ") && !cmd.EndsWith("\n")) cmd += "\n";
                AcadThread.Run(() =>
                {
                    Doc().SendStringToExecute(cmd, true, false, true);
                    return true;
                }, 30000, commandContext: false);
                return ToolResult.Data(new Dictionary<string, object>
                {
                    ["status"] = "enviado",
                    ["note"] = "El comando se ejecuta en AutoCAD de forma asíncrona; si pide datos, el usuario debe responder en pantalla. " +
                               "Consulta el resultado después con query_entities o capture_view."
                });
            }
        };

        // ------------------------------------------------------------------ zoom_to
        private static ToolDef ZoomTo() => new ToolDef
        {
            Name = "zoom_to",
            Title = "Hacer zoom / resaltar",
            ReadOnly = true,
            Description = "Mueve la vista actual: a las entidades indicadas (handles), a una ventana [minX,minY,maxX,maxY] o a la extensión. " +
                          "Con select=true deja las entidades seleccionadas (con pinzamientos) para que el usuario las vea.",
            InputSchema = Schema.Obj(new Dictionary<string, object>
            {
                ["handles"] = Schema.StrArr("Entidades a encuadrar"),
                ["window"] = Schema.Arr(new Dictionary<string, object> { ["type"] = "number" }, "[minX, minY, maxX, maxY]"),
                ["extents"] = Schema.Bool("Zoom extensión"),
                ["margin"] = Schema.Num("Margen relativo (0.1 = 10 %, por defecto)"),
                ["select"] = Schema.Bool("Seleccionar las entidades")
            }),
            Handler = a => ToolResult.Data(AcadThread.Run(() =>
            {
                var doc = Doc();
                var db = doc.Database;
                var ed = doc.Editor;
                double margin = Args.Dbl(a, "margin", 0.1);
                var handles = Args.StrList(a, "handles");
                Extents3d? ext = null;
                var ids = new List<ObjectId>();
                using (doc.LockDocument())
                using (var tr = db.TransactionManager.StartTransaction())
                {
                    if (handles != null && handles.Count > 0)
                    {
                        foreach (var h in handles)
                        {
                            var id = IdFromHandle(db, h);
                            ids.Add(id);
                            if (tr.GetObject(id, OpenMode.ForRead) is Entity e && TryExtents(e, out var ee))
                            {
                                if (ext.HasValue) { var x = ext.Value; x.AddExtents(ee); ext = x; } else ext = ee;
                            }
                        }
                    }
                    else if (Args.List(a, "window") is List<object> w && w.Count == 4)
                    {
                        var v = w.Select(o => Args.ToDouble(o, 0)).ToArray();
                        ext = new Extents3d(new Point3d(Math.Min(v[0], v[2]), Math.Min(v[1], v[3]), 0),
                                            new Point3d(Math.Max(v[0], v[2]), Math.Max(v[1], v[3]), 0));
                    }
                    else
                    {
                        db.UpdateExt(true);
                        bool model = db.TileMode;
                        ext = model ? new Extents3d(db.Extmin, db.Extmax) : new Extents3d(db.Pextmin, db.Pextmax);
                    }
                    tr.Commit();
                }
                if (!ext.HasValue) throw new InvalidOperationException("No se pudo calcular la extensión.");
                ZoomExtents(ed, ext.Value, margin);
                if (Args.Bool(a, "select") && ids.Count > 0) ed.SetImpliedSelection(ids.ToArray());
                return new Dictionary<string, object> { ["window"] = Ext(ext.Value) };
            }))
        };

        private static void ZoomExtents(Editor ed, Extents3d ext, double margin)
        {
            using (var view = ed.GetCurrentView())
            {
                Matrix3d wcs2dcs =
                    (Matrix3d.Rotation(-view.ViewTwist, view.ViewDirection, view.Target) *
                     Matrix3d.Displacement(view.Target - Point3d.Origin) *
                     Matrix3d.PlaneToWorld(view.ViewDirection)).Inverse();
                ext.TransformBy(wcs2dcs);
                double w = Math.Max(ext.MaxPoint.X - ext.MinPoint.X, 1e-6);
                double h = Math.Max(ext.MaxPoint.Y - ext.MinPoint.Y, 1e-6);
                view.CenterPoint = new Point2d((ext.MinPoint.X + ext.MaxPoint.X) / 2, (ext.MinPoint.Y + ext.MaxPoint.Y) / 2);
                double ratio = view.Width / view.Height;
                if (w / h > ratio) h = w / ratio; else w = h * ratio;
                view.Width = w * (1 + margin);
                view.Height = h * (1 + margin);
                ed.SetCurrentView(view);
            }
        }

        // ------------------------------------------------------------------ selección interactiva
        private static ToolDef PickEntities() => new ToolDef
        {
            Name = "pick_entities",
            Title = "Pedir selección al usuario",
            ReadOnly = true,
            Description = "Pide al usuario que seleccione entidades en AutoCAD (espera hasta 5 minutos) y devuelve sus datos. " +
                          "Si ya había entidades seleccionadas antes de llamar, devuelve esas sin preguntar (use_current=true por defecto). " +
                          "Avisa al usuario en el chat antes de llamarla.",
            InputSchema = Schema.Obj(new Dictionary<string, object>
            {
                ["prompt"] = Schema.Str("Mensaje en la línea de comandos"),
                ["single"] = Schema.Bool("Solo una entidad"),
                ["use_current"] = Schema.Bool("Usar la selección ya hecha si existe (por defecto true)"),
                ["detail"] = Schema.Str("Nivel de detalle", "handles", "summary", "full")
            }),
            Handler = a => ToolResult.Data(AcadThread.Run(() =>
            {
                var doc = Doc();
                var ed = doc.Editor;
                ObjectId[] ids = null;
                if (Args.Bool(a, "use_current", true))
                {
                    var implied = ed.SelectImplied();
                    if (implied.Status == PromptStatus.OK && implied.Value != null) ids = implied.Value.GetObjectIds();
                }
                if (ids == null || ids.Length == 0)
                {
                    FocusDrawing();
                    var opts = new PromptSelectionOptions
                    {
                        MessageForAdding = "\n" + Args.Str(a, "prompt", "Seleccione objetos para Claude") + ": ",
                        SingleOnly = Args.Bool(a, "single"),
                        SinglePickInSpace = Args.Bool(a, "single")
                    };
                    var res = ed.GetSelection(opts);
                    if (res.Status != PromptStatus.OK) return new Dictionary<string, object> { ["status"] = "cancelado", ["entities"] = new List<object>() };
                    ids = res.Value.GetObjectIds();
                }
                string detail = Args.Str(a, "detail", "summary");
                var list = new List<object>();
                using (doc.LockDocument())
                using (var tr = doc.Database.TransactionManager.StartTransaction())
                {
                    foreach (var id in ids)
                    {
                        if (detail == "handles") { list.Add(H(id)); continue; }
                        if (tr.GetObject(id, OpenMode.ForRead) is Entity e) list.Add(EntityInfo.Describe(e, tr, detail == "full"));
                    }
                    tr.Commit();
                }
                return new Dictionary<string, object> { ["status"] = "ok", ["count"] = ids.Length, ["entities"] = list };
            }, 300000))
        };

        private static ToolDef PickPoint() => new ToolDef
        {
            Name = "pick_point",
            Title = "Pedir un punto al usuario",
            ReadOnly = true,
            Description = "Pide al usuario que designe un punto en AutoCAD (espera hasta 5 minutos). Opcionalmente con punto base (línea elástica). " +
                          "Avisa al usuario en el chat antes de llamarla.",
            InputSchema = Schema.Obj(new Dictionary<string, object>
            {
                ["prompt"] = Schema.Str("Mensaje en la línea de comandos"),
                ["base_point"] = Schema.Point("Punto base")
            }),
            Handler = a => ToolResult.Data(AcadThread.Run(() =>
            {
                var ed = Doc().Editor;
                FocusDrawing();
                var opts = new PromptPointOptions("\n" + Args.Str(a, "prompt", "Designe un punto para Claude") + ": ");
                var bp = Args.Point(a, "base_point");
                if (bp != null) { opts.UseBasePoint = true; opts.BasePoint = ToP3(bp); }
                var res = ed.GetPoint(opts);
                if (res.Status != PromptStatus.OK) return new Dictionary<string, object> { ["status"] = "cancelado" };
                // GetPoint devuelve coordenadas en el SCP actual: se convierten al SCU.
                var wcs = res.Value.TransformBy(ed.CurrentUserCoordinateSystem);
                return new Dictionary<string, object> { ["status"] = "ok", ["point"] = P(wcs) };
            }, 300000))
        };

        private static void FocusDrawing()
        {
            try { Autodesk.AutoCAD.Internal.Utils.SetFocusToDwgView(); } catch { }
        }

        // ------------------------------------------------------------------ capture_view
        private static ToolDef CaptureView() => new ToolDef
        {
            Name = "capture_view",
            Title = "Captura de la vista",
            ReadOnly = true,
            Description = "Devuelve una imagen PNG de la vista actual del dibujo para ver el resultado. " +
                          "Combínala con zoom_to para encuadrar antes la zona de interés.",
            InputSchema = Schema.Obj(new Dictionary<string, object>
            {
                ["width"] = Schema.Int("Ancho en píxeles (por defecto 1280)"),
                ["height"] = Schema.Int("Alto en píxeles (por defecto 800)")
            }),
            Handler = a =>
            {
                uint w = (uint)Math.Max(200, Math.Min(4000, Args.Int(a, "width", 1280)));
                uint h = (uint)Math.Max(200, Math.Min(4000, Args.Int(a, "height", 800)));
                byte[] png = AcadThread.Run(() =>
                {
                    var doc = Doc();
                    using (var bmp = doc.CapturePreviewImage(w, h))
                    using (var ms = new MemoryStream())
                    {
                        bmp.Save(ms, ImageFormat.Png);
                        return ms.ToArray();
                    }
                }, 60000, commandContext: false);
                return new ToolResult().AddImage(png).AddText("Captura " + w + "x" + h + " de la vista actual.");
            }
        };

        // ------------------------------------------------------------------ system_variables
        private static ToolDef SystemVariables() => new ToolDef
        {
            Name = "system_variables",
            Title = "Variables de sistema",
            Destructive = true,
            Description = "Lee (get) y/o cambia (set) variables de sistema de AutoCAD, p. ej. get: [\"CLAYER\",\"INSUNITS\",\"CTAB\"], " +
                          "set: {\"OSMODE\": 0, \"CTAB\": \"Layout1\"}. Las de solo lectura dan error.",
            InputSchema = Schema.Obj(new Dictionary<string, object>
            {
                ["get"] = Schema.StrArr("Variables a leer"),
                ["set"] = Schema.AnyObj("Variables a cambiar {NOMBRE: valor}")
            }),
            Handler = a => ToolResult.Data(AcadThread.Run(() =>
            {
                var values = new Dictionary<string, object>();
                var errors = new Dictionary<string, object>();
                using (Doc().LockDocument())
                {
                    var set = Args.Dict(a, "set");
                    if (set != null)
                    {
                        foreach (var kv in set)
                        {
                            try
                            {
                                object cur = AcApp.GetSystemVariable(kv.Key);
                                AcApp.SetSystemVariable(kv.Key, CoerceLike(cur, kv.Value));
                            }
                            catch (System.Exception ex) { errors[kv.Key] = ex.Message; }
                        }
                    }
                    var names = (Args.StrList(a, "get") ?? new List<string>()).Concat(set?.Keys ?? Enumerable.Empty<string>()).Distinct();
                    foreach (var n in names)
                    {
                        try { values[n.ToUpperInvariant()] = ToJsonValue(AcApp.GetSystemVariable(n)); }
                        catch (System.Exception ex) { errors[n] = ex.Message; }
                    }
                }
                var r = new Dictionary<string, object> { ["values"] = values };
                if (errors.Count > 0) r["errors"] = errors;
                return r;
            }))
        };
    }
}
