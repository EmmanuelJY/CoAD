// Llamadas por reflexión a la API de Civil 3D: conversión de argumentos JSON, elección de sobrecarga y ejecución.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using AcadMcp;
using AcadMcp.Core;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using Autodesk.Civil.ApplicationServices;
using D = System.Collections.Generic.Dictionary<string, object>;

namespace Civil3DMcp
{
    internal static class Reflect
    {
        private static List<Type> _types;

        /// <summary>
        /// Tipos permitidos: API de Civil 3D, más geometría y base de datos de AutoCAD. Quedan fuera System.*, archivos y procesos,
        /// para que api_call no sirva para ejecutar código ajeno al dibujo.
        /// </summary>
        public static List<Type> Types()
        {
            if (_types != null) return _types;
            var asms = new[] { typeof(CivilDocument).Assembly, typeof(CivilDocumentPressurePipesExtension).Assembly,
                               typeof(Autodesk.Civil.DataShortcuts.DataShortcuts).Assembly, typeof(Database).Assembly };
            var list = new List<Type>();
            foreach (var asm in asms.Distinct())
            {
                Type[] ts;
                try { ts = asm.GetExportedTypes(); }
                catch (ReflectionTypeLoadException ex) { ts = ex.Types.Where(t => t != null && t.IsPublic).ToArray(); }
                list.AddRange(ts.Where(t => (t.Namespace ?? "").StartsWith("Autodesk.Civil") || t.Namespace == "Autodesk.AutoCAD.DatabaseServices" || t.Namespace == "Autodesk.AutoCAD.Geometry"));
            }
            return _types = list;
        }

        public static Type FindType(string name)
        {
            var hits = Types().Where(t => t.FullName == name || t.Name == name || (t.FullName ?? "").EndsWith("." + name)).ToList();
            var civil = hits.Where(t => t.Namespace.StartsWith("Autodesk.Civil")).ToList();
            if (hits.Any(t => t.FullName == name)) return hits.First(t => t.FullName == name);
            if (civil.Count == 1) return civil[0];
            if (hits.Count == 1) return hits[0];
            if (hits.Count == 0) throw new ArgumentException("No existe la clase '" + name + "'. Búscala con api_search.");
            throw new ArgumentException("Varias clases se llaman '" + name + "': " + string.Join(", ", hits.Select(t => t.FullName)));
        }

        public static string TypeName(Type t)
        {
            if (t.IsByRef) return "ref " + TypeName(t.GetElementType());
            if (t.IsArray) return TypeName(t.GetElementType()) + "[]";
            if (t.IsGenericType) return t.Name.Split('`')[0] + "<" + string.Join(", ", t.GetGenericArguments().Select(TypeName)) + ">";
            return t.Name;
        }

        public static string Signature(MethodBase m) =>
            (m.IsStatic ? "static " : "") + (m is MethodInfo mi ? TypeName(mi.ReturnType) + " " + m.Name : "new " + m.DeclaringType.Name) +
            "(" + string.Join(", ", m.GetParameters().Select(p => TypeName(p.ParameterType) + " " + p.Name)) + ")";

        // ------------------------------------------------------------ conversión
        /// <summary>Convierte un valor JSON al tipo pedido. Devuelve false si no encaja. cost sirve para elegir sobrecarga.</summary>
        public static bool TryConvert(Ctx c, object v, Type t, Dictionary<string, object> vars, out object result, out int cost)
        {
            cost = 0; result = null;
            if (t.IsByRef) t = t.GetElementType();
            var nn = Nullable.GetUnderlyingType(t);
            if (v == null) return !t.IsValueType || nn != null;
            if (nn != null) t = nn;

            if (v is string s0)
            {
                if (s0.StartsWith("$"))
                {
                    object val = Var(c, s0, vars);
                    if (val == null) return !t.IsValueType;
                    if (t.IsInstanceOfType(val)) { result = val; return true; }
                    if (t == typeof(ObjectId) && val is Autodesk.AutoCAD.DatabaseServices.DBObject dbo) { result = dbo.ObjectId; return true; }
                    v = val;
                }
                if (t == typeof(string)) { result = v as string; return result != null; }
            }
            if (t.IsInstanceOfType(v) && t != typeof(object)) { result = v; return true; }
            if (t == typeof(object)) { result = v; cost = 5; return true; }

            if (t.IsEnum)
            {
                if (!(v is string es)) { if (v is long lv) { result = Enum.ToObject(t, lv); cost = 3; return true; } return false; }
                foreach (var n in Enum.GetNames(t)) if (string.Equals(n, es, StringComparison.OrdinalIgnoreCase)) { result = Enum.Parse(t, n); return true; }
                return false;
            }
            if (t.IsPrimitive && t != typeof(bool) && t != typeof(char))
            {
                bool integral = t != typeof(double) && t != typeof(float);
                if (v is long || v is int || v is uint || v is short) { try { result = Convert.ChangeType(v, t, CultureInfo.InvariantCulture); } catch { return false; } cost = integral ? 0 : 1; return true; }
                if (v is double d) { if (integral) return false; result = Convert.ChangeType(d, t, CultureInfo.InvariantCulture); return true; }
                return false;
            }
            if (t == typeof(Point3d)) { var p = Args.Point(v); if (p == null || v is string) return false; cost = v is List<object> l3 && l3.Count == 3 ? 0 : 1; result = AcadUtil.ToP3(p); return true; }
            if (t == typeof(Point2d)) { var p = Args.Point(v); if (p == null || v is string) return false; cost = v is List<object> l2 && l2.Count == 2 ? 0 : 2; result = AcadUtil.ToP2(p); return true; }
            if (t == typeof(Vector3d)) { var p = Args.Point(v); if (p == null || v is string) return false; result = new Vector3d(p[0], p[1], p[2]); return true; }
            if (t == typeof(Vector2d)) { var p = Args.Point(v); if (p == null || v is string) return false; result = new Vector2d(p[0], p[1]); return true; }
            if (t == typeof(Guid)) { bool ok = Guid.TryParse(v as string, out var g); result = g; return ok; }
            if (t == typeof(ObjectId))
            {
                if (!(v is string os)) return false;
                try { result = os.Equals("null", StringComparison.OrdinalIgnoreCase) ? ObjectId.Null : Civ.Find(c, os); cost = 1; return true; }
                catch (ArgumentException) { return false; }
            }
            if (typeof(Autodesk.AutoCAD.DatabaseServices.DBObject).IsAssignableFrom(t) && v is string ds)
            {
                try { result = c.Tr.GetObject(Civ.Find(c, ds), OpenMode.ForRead); return t.IsInstanceOfType(result); }
                catch (ArgumentException) { return false; }
            }
            if (!(v is List<object> list)) return false;
            if (t == typeof(LineSegment3d))
            {
                if (list.Count != 2 || Args.Point(list[0]) == null || Args.Point(list[1]) == null) return false;
                result = new LineSegment3d(AcadUtil.ToP3(Args.Point(list[0])), AcadUtil.ToP3(Args.Point(list[1])));
                return true;
            }
            Type el = t == typeof(ObjectIdCollection) ? typeof(ObjectId) : t == typeof(Point3dCollection) ? typeof(Point3d) : t == typeof(Point2dCollection) ? typeof(Point2d)
                : t.IsArray ? t.GetElementType() : t.IsGenericType && t.GetGenericArguments().Length == 1 ? t.GetGenericArguments()[0] : null;
            if (el == null) return false;
            var items = new List<object>();
            foreach (var x in list)
            {
                if (!TryConvert(c, x, el, vars, out var item, out int k)) return false;
                cost = Math.Max(cost, k);
                items.Add(item);
            }
            if (t == typeof(ObjectIdCollection)) { result = new ObjectIdCollection(items.Cast<ObjectId>().ToArray()); return true; }
            if (t == typeof(Point3dCollection)) { result = new Point3dCollection(items.Cast<Point3d>().ToArray()); return true; }
            if (t == typeof(Point2dCollection)) { result = new Point2dCollection(items.Cast<Point2d>().ToArray()); return true; }
            if (t.IsArray) { var arr = Array.CreateInstance(el, items.Count); for (int i = 0; i < items.Count; i++) arr.SetValue(items[i], i); result = arr; return true; }
            var made = (IList)Activator.CreateInstance(typeof(List<>).MakeGenericType(el));
            foreach (var x in items) made.Add(x);
            if (!t.IsInstanceOfType(made)) return false;
            result = made;
            return true;
        }

        /// <summary>$civil, $db, $styles, $settings, $0, $1... (resultado de un paso) o $nombre (paso con 'as').</summary>
        public static object Var(Ctx c, string name, Dictionary<string, object> vars)
        {
            switch (name)
            {
                case "$civil": return c.Civil;
                case "$db": return c.Db;
                case "$styles": return c.Civil.Styles;
                case "$settings": return c.Civil.Settings;
            }
            if (vars != null && vars.TryGetValue(name.Substring(1), out var v)) return v;
            throw new ArgumentException("No existe la variable " + name + ".");
        }

        // ------------------------------------------------------------ llamadas
        public static object Invoke(Ctx c, Type t, object target, string name, List<object> args, Dictionary<string, object> vars, D outs)
        {
            args = args ?? new List<object>();
            MethodBase[] all = name == null
                ? t.GetConstructors().Cast<MethodBase>().ToArray()
                : t.GetMethods(BindingFlags.Public | (target == null ? BindingFlags.Static : BindingFlags.Instance | BindingFlags.Static) | BindingFlags.FlattenHierarchy).Where(m => m.Name == name && !m.IsGenericMethod).Cast<MethodBase>().ToArray();
            if (all.Length == 0) throw new ArgumentException(t.Name + " no tiene " + (name == null ? "constructor público" : (target == null ? "el método estático '" : "el método '") + name + "'") + ".");
            MethodBase best = null; object[] bestArgs = null; int bestCost = int.MaxValue;
            foreach (var m in all)
            {
                var ps = m.GetParameters();
                bool skipRefs = ps.Length != args.Count && ps.Count(p => !p.ParameterType.IsByRef) == args.Count; // las salidas 'ref' se pueden omitir
                if (!skipRefs && ps.Length != args.Count) continue;
                var conv = new object[ps.Length];
                int total = 0, ai = 0; bool ok = true;
                for (int i = 0; i < ps.Length && ok; i++)
                {
                    if (skipRefs && ps[i].ParameterType.IsByRef)
                    {
                        var et = ps[i].ParameterType.GetElementType();
                        conv[i] = et.IsValueType ? Activator.CreateInstance(et) : null;
                        continue;
                    }
                    ok = TryConvert(c, args[ai++], ps[i].ParameterType, vars, out conv[i], out int k);
                    total += k;
                }
                if (ok && total < bestCost) { best = m; bestArgs = conv; bestCost = total; }
            }
            if (best == null) throw new ArgumentException("Los argumentos no encajan. Firmas disponibles: " + string.Join(" | ", all.Select(Signature)));
            object r;
            try { r = best is ConstructorInfo ci ? ci.Invoke(bestArgs) : best.Invoke(best.IsStatic ? null : target, bestArgs); }
            catch (TargetInvocationException ex) when (ex.InnerException != null) { throw new InvalidOperationException(best.Name + ": " + ex.InnerException.Message, ex.InnerException); }
            var pars = best.GetParameters();
            for (int i = 0; i < pars.Length; i++) if (pars[i].ParameterType.IsByRef) outs[pars[i].Name] = bestArgs[i];
            return r;
        }

        private static PropertyInfo Prop(Type type, string name, bool write, int indexes)
        {
            for (var t = type; t != null; t = t.BaseType)
                foreach (var p in t.GetProperties(BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly))
                    if (p.Name == name && (write ? p.CanWrite : p.CanRead) && p.GetIndexParameters().Length == indexes) return p;
            return null;
        }

        public static object GetProperty(Type t, object o, string name)
        {
            if (Civ.Fatal(t, name)) throw new ArgumentException("Leer " + t.Name + "." + name + " cierra Civil 3D: está bloqueada.");
            var p = Prop(t, name, false, 0) ?? throw new ArgumentException(t.Name + " no tiene la propiedad '" + name + "'.");
            try { return p.GetValue(o); }
            catch (TargetInvocationException ex) when (ex.InnerException != null) { throw new InvalidOperationException(name + ": " + ex.InnerException.Message, ex.InnerException); }
        }

        public static object GetIndex(Ctx c, object o, object key, Dictionary<string, object> vars)
        {
            for (var t = o.GetType(); t != null; t = t.BaseType)
                foreach (var p in t.GetProperties(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly))
                {
                    var ix = p.GetIndexParameters();
                    if (ix.Length != 1 || !p.CanRead || !TryConvert(c, key, ix[0].ParameterType, vars, out var k, out _)) continue;
                    try { return p.GetValue(o, new[] { k }); }
                    catch (TargetInvocationException ex) when (ex.InnerException != null) { throw new InvalidOperationException("[" + key + "]: " + ex.InnerException.Message, ex.InnerException); }
                }
            if (o is IList l && key is long i) return l[(int)i];
            throw new ArgumentException(o.GetType().Name + " no se puede indexar con '" + key + "'.");
        }

        public static void SetProperty(Ctx c, object o, string name, object value, Dictionary<string, object> vars)
        {
            var p = Prop(o.GetType(), name, true, 0) ?? throw new ArgumentException(o.GetType().Name + " no permite cambiar '" + name + "'.");
            if (!TryConvert(c, value, p.PropertyType, vars, out var v, out _))
                throw new ArgumentException("El valor de '" + name + "' no encaja con " + TypeName(p.PropertyType) +
                    (p.PropertyType.IsEnum ? " (" + string.Join(", ", Enum.GetNames(p.PropertyType)) + ")" : "") + ".");
            try { p.SetValue(o, v); }
            catch (TargetInvocationException ex) when (ex.InnerException != null) { throw new InvalidOperationException(name + ": " + ex.InnerException.Message, ex.InnerException); }
        }
    }
}
