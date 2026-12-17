// 源码兼容的声明和登记表。只向游戏侧 HookRegistry 提交回调，登记不等于原方法已经执行。
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using BusCombat.Gameplay;
using UnityEngine;

namespace HarmonyLib
{
    public enum MethodType { Normal, Getter, Setter }

    public static class Priority
    {
        public const int First = 800, VeryHigh = 700, High = 600, HigherThanNormal = 500,
            Normal = 400, LowerThanNormal = 300, Low = 200, VeryLow = 100, Last = 0;
    }

    [AttributeUsage(AttributeTargets.Method)] public sealed class HarmonyPrefix : Attribute { }
    [AttributeUsage(AttributeTargets.Method)] public sealed class HarmonyPostfix : Attribute { }
    [AttributeUsage(AttributeTargets.Method)] public sealed class HarmonyTranspiler : Attribute { }
    [AttributeUsage(AttributeTargets.Method)] public sealed class HarmonyFinalizer : Attribute { }

    [AttributeUsage(AttributeTargets.Class | AttributeTargets.Method, Inherited = false)]
    public sealed class HarmonyPriority : Attribute
    {
        public readonly int priority;
        public HarmonyPriority(int priority) => this.priority = priority;
    }

    [AttributeUsage(AttributeTargets.Class | AttributeTargets.Method, Inherited = false)]
    public sealed class HarmonyBefore : Attribute
    {
        public readonly string[] before;
        public HarmonyBefore(params string[] before) => this.before = before;
    }

    [AttributeUsage(AttributeTargets.Class | AttributeTargets.Method, Inherited = false)]
    public sealed class HarmonyAfter : Attribute
    {
        public readonly string[] after;
        public HarmonyAfter(params string[] after) => this.after = after;
    }

    [AttributeUsage(AttributeTargets.Class | AttributeTargets.Method, Inherited = false, AllowMultiple = true)]
    public sealed class HarmonyPatch : Attribute
    {
        internal readonly Type Type;
        internal readonly string Name;
        internal readonly Type[] Arguments;
        internal readonly MethodType Kind;
        public HarmonyPatch() { }
        public HarmonyPatch(Type type) => Type = type;
        public HarmonyPatch(string name) => Name = name;
        public HarmonyPatch(Type type, string name) : this(type) => Name = name;
        public HarmonyPatch(Type type, string name, MethodType kind) : this(type, name) => Kind = kind;
        public HarmonyPatch(Type type, string name, params Type[] arguments) : this(type, name) => Arguments = arguments;
    }

    public sealed class HarmonyMethod
    {
        public readonly MethodInfo method;
        public int priority;
        public HarmonyMethod(MethodInfo method)
        {
            this.method = method ?? throw new ArgumentNullException(nameof(method));
            priority = PriorityOf(method);
        }
        public HarmonyMethod(Type type, string name) : this(
            type.GetMethod(name, PatchClassProcessor.Local) ?? throw new MissingMethodException(type.FullName, name)) { }

        internal static int PriorityOf(MethodInfo method) =>
            method.GetCustomAttribute<HarmonyPriority>(false)?.priority ??
            method.DeclaringType?.GetCustomAttribute<HarmonyPriority>(false)?.priority ?? Priority.Normal;
    }

    public sealed class Patch
    {
        public readonly string owner;
        public readonly int priority;
        public readonly MethodInfo PatchMethod;
        internal readonly string Kind;
        internal Patch(string owner, MethodInfo callback, string kind, int priority)
        {
            this.owner = owner;
            this.priority = priority;
            PatchMethod = callback;
            Kind = kind;
        }
    }

    // 返回快照，调用方不能改写实际登记表。
    public sealed class Patches
    {
        public readonly Patch[] Prefixes, Postfixes, Transpilers, Finalizers;
        internal Patches(List<Patch> rows)
        {
            Prefixes = rows.Where(p => p.Kind == "Prefix").ToArray();
            Postfixes = rows.Where(p => p.Kind == "Postfix").ToArray();
            Transpilers = rows.Where(p => p.Kind == "Transpiler").ToArray();
            Finalizers = rows.Where(p => p.Kind == "Finalizer").ToArray();
        }
    }

    public sealed class Harmony
    {
        // 所有插件登记、查询和退出都由同一游戏线程负责。相同 owner 的多个 Harmony 共享登记。
        private static readonly Dictionary<MethodBase, List<Patch>> Registered = new();
        private static readonly HashSet<string> Reported = new(StringComparer.Ordinal);
        public string Id { get; }
        public Harmony(string id) => Id = !string.IsNullOrWhiteSpace(id) ? id : throw new ArgumentException(nameof(id));

        internal void Report(string location, Exception ex)
        {
            if (ex is TargetInvocationException && ex.InnerException != null) ex = ex.InnerException;
            string key = Id + " " + location;
            if (!Reported.Add(key)) return;
            string text = "[巴士登记] " + key + " " + ex.GetType().Name + " " + ex.Message;
            if (ex is NotSupportedException) Debug.LogWarning(text);
            else Debug.LogError(text);
        }

        internal int Add(MethodBase original, MethodInfo callback, string kind, int priority)
        {
            try
            {
                if (original == null) throw new MissingMethodException("缺少目标方法");
                if (callback == null || !callback.IsStatic || callback.ContainsGenericParameters)
                    throw new ArgumentException("回调必须是已确定类型的静态方法");
                if (Registered.TryGetValue(original, out var list) &&
                    list.Any(p => p.owner == Id && p.PatchMethod == callback && p.Kind == kind)) return 0;
                HookRegistry.Register(Id, original, callback, kind, priority);
                if (list == null) Registered.Add(original, list = new List<Patch>());
                list.Add(new Patch(Id, callback, kind, priority));
                return 1;
            }
            catch (Exception ex)
            {
                Report(callback?.DeclaringType?.FullName + "." + callback?.Name + " " + kind + " -> " +
                    original?.DeclaringType?.FullName + "." + original, ex);
                return 0;
            }
        }

        public int Patch(MethodBase original, HarmonyMethod prefix = null, HarmonyMethod postfix = null,
            HarmonyMethod transpiler = null, HarmonyMethod finalizer = null)
        {
            int Apply(HarmonyMethod patch, string kind) =>
                patch == null ? 0 : Add(original, patch.method, kind, patch.priority);
            return Apply(prefix, "Prefix") + Apply(postfix, "Postfix") +
                Apply(transpiler, "Transpiler") + Apply(finalizer, "Finalizer");
        }

        public PatchClassProcessor CreateClassProcessor(Type type) => new(this, type);

        public void PatchAll(Assembly assembly)
        {
            foreach (var type in AccessTools.GetTypesFromAssembly(assembly))
            {
                if (type == null || !type.IsClass) continue;
                try
                {
                    if (type.IsDefined(typeof(HarmonyPatch), false) ||
                        type.GetMethods(PatchClassProcessor.Local).Any(m => m.IsDefined(typeof(HarmonyPatch), false)))
                        CreateClassProcessor(type).Patch();
                }
                catch (Exception ex) { Report(type.FullName, ex); }
            }
        }

        public static Patches GetPatchInfo(MethodBase original) =>
            original != null && Registered.TryGetValue(original, out var rows) ? new Patches(rows) : null;

        public IEnumerable<MethodBase> GetPatchedMethods() =>
            Registered.Where(pair => pair.Value.Any(p => p.owner == Id)).Select(pair => pair.Key).ToArray();

        public void UnpatchSelf()
        {
            HookRegistry.Unregister(Id);
            foreach (var key in Registered.Keys.ToArray())
            {
                var list = Registered[key];
                list.RemoveAll(p => p.owner == Id);
                if (list.Count == 0) Registered.Remove(key);
            }
        }

        public static void ClearRegistrations()
        {
            var owners = Registered.Values.SelectMany(rows => rows).Select(p => p.owner).Distinct().ToArray();
            foreach (var owner in owners)
            {
                var harmony = new Harmony(owner);
                try { harmony.UnpatchSelf(); }
                catch (Exception ex) { harmony.Report("卸载", ex); }
            }
            Reported.Clear();
        }
    }

    public sealed class PatchClassProcessor
    {
        internal const BindingFlags Local = BindingFlags.Public | BindingFlags.NonPublic |
            BindingFlags.Static | BindingFlags.DeclaredOnly;
        private readonly Harmony harmony;
        private readonly Type type;
        internal PatchClassProcessor(Harmony harmony, Type type)
        {
            this.harmony = harmony;
            this.type = type ?? throw new ArgumentNullException(nameof(type));
        }

        // 与运行时查找共用同一个重载规则，显式参数表需要精确匹配。
        private static MethodBase Declared(IEnumerable<HarmonyPatch> declarations)
        {
            Type owner = null;
            string name = null;
            Type[] signature = null;
            MethodType kind = MethodType.Normal;
            foreach (var part in declarations)
            {
                if (part.Type != null) owner = part.Type;
                if (part.Name != null)
                {
                    name = part.Name;
                    signature = part.Arguments;
                    kind = part.Kind;
                }
            }
            if (owner == null || string.IsNullOrEmpty(name)) throw new MissingMethodException("未声明完整目标");
            if (kind == MethodType.Getter) name = "get_" + name;
            if (kind == MethodType.Setter) name = "set_" + name;
            return AccessTools.Method(owner, name, signature) ?? throw new MissingMethodException(owner.FullName, name);
        }

        private static string CallbackKind(MethodInfo method)
        {
            if (method.IsDefined(typeof(HarmonyPrefix), false)) return "Prefix";
            if (method.IsDefined(typeof(HarmonyPostfix), false)) return "Postfix";
            if (method.IsDefined(typeof(HarmonyFinalizer), false)) return "Finalizer";
            if (method.IsDefined(typeof(HarmonyTranspiler), false)) return "Transpiler";
            return method.Name is "Prefix" or "Postfix" or "Finalizer" or "Transpiler" ? method.Name : null;
        }

        private MethodInfo Helper(string name) => type.GetMethod(name, Local, null, Type.EmptyTypes, null);

        private List<MethodBase> Targets(HarmonyPatch[] declarations)
        {
            var result = new List<MethodBase>();
            try
            {
                var multiple = Helper("TargetMethods");
                var single = Helper("TargetMethod");
                if (multiple != null && single != null)
                    throw new AmbiguousMatchException("同时声明了 TargetMethod 与 TargetMethods");
                if (multiple != null)
                {
                    var sequence = multiple.Invoke(null, null) as IEnumerable<MethodBase>
                        ?? throw new MissingMethodException("TargetMethods 未返回目标列表");
                    // 不重复枚举。目标选择器部分失败时仍保留已经返回的有效项。
                    int index = 0;
                    foreach (var target in sequence)
                    {
                        if (target != null) result.Add(target);
                        else harmony.Report(type.FullName + ".TargetMethods[" + index + "]", new MissingMethodException());
                        index++;
                    }
                    if (index == 0) throw new MissingMethodException("TargetMethods 未找到目标");
                }
                else if (single != null)
                    result.Add(single.Invoke(null, null) as MethodBase
                        ?? throw new MissingMethodException("TargetMethod 未找到目标"));
                else result.Add(Declared(declarations));
            }
            catch (Exception ex) { harmony.Report(type.FullName + " 解析目标", ex); }
            return result;
        }

        public int Patch()
        {
            int count = 0;
            try
            {
                var prepare = Helper("Prepare");
                if (prepare != null)
                {
                    if (prepare.ReturnType != typeof(bool)) throw new NotSupportedException("Prepare 需要返回 bool");
                    if (!(bool)prepare.Invoke(null, null)) return 0;
                }
                var defaults = type.GetCustomAttributes<HarmonyPatch>(false).ToArray();
                List<MethodBase> shared = null;
                foreach (var callback in type.GetMethods(Local))
                {
                    try
                    {
                        string kind = CallbackKind(callback);
                        if (kind == null) continue;
                        var local = callback.GetCustomAttributes<HarmonyPatch>(false).ToArray();
                        if (defaults.Length == 0 && local.Length == 0) continue;
                        int priority = HarmonyMethod.PriorityOf(callback);
                        if (local.Length != 0)
                        {
                            var original = Declared(defaults.Concat(local));
                            count += harmony.Add(original, callback, kind, priority);
                        }
                        else
                        {
                            shared ??= Targets(defaults);
                            foreach (var original in shared)
                                count += harmony.Add(original, callback, kind, priority);
                        }
                    }
                    catch (Exception ex) { harmony.Report(type.FullName + "." + callback.Name, ex); }
                }
            }
            catch (Exception ex) { harmony.Report(type.FullName, ex); }
            return count;
        }
    }
}
