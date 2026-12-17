using System;
using System.Collections.Generic;
using System.Reflection;

namespace HarmonyLib
{
    // 仅供热更侧业务源码查找成员。跨模块名称一律使用完整类型名，勿缓存尚未加载的模块。
    public static class AccessTools
    {
        private const BindingFlags Declared = BindingFlags.Public | BindingFlags.NonPublic |
                                              BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly;

        public static Type TypeByName(string name)
        {
            if (string.IsNullOrEmpty(name)) return null;
            var found = Type.GetType(name, false);
            if (found != null) return found;
            foreach (var assembly in AppDomain.CurrentDomain.GetAssemblies())
            {
                found = assembly.GetType(name, false);
                if (found != null) return found;
            }
            return null;
        }

        public static Type[] GetTypesFromAssembly(Assembly assembly)
        {
            try { return assembly.GetTypes(); }
            catch (ReflectionTypeLoadException ex) { return Array.FindAll(ex.Types, type => type != null); }
        }

        public static List<MethodInfo> GetDeclaredMethods(Type type) => new List<MethodInfo>(type.GetMethods(Declared));
        public static List<FieldInfo> GetDeclaredFields(Type type) => new List<FieldInfo>(type.GetFields(Declared));

        public static MethodInfo Method(string typeAndName, Type[] parameters = null)
        {
            if (string.IsNullOrEmpty(typeAndName)) return null;
            int colon = typeAndName.LastIndexOf(':');
            if (colon <= 0 || colon == typeAndName.Length - 1) return null;
            return Method(TypeByName(typeAndName.Substring(0, colon)), typeAndName.Substring(colon + 1), parameters);
        }

        public static MethodInfo Method(Type type, string name, Type[] parameters = null)
        {
            for (; type != null; type = type.BaseType)
            {
                MethodInfo method;
                if (parameters != null)
                    method = type.GetMethod(name, Declared | BindingFlags.ExactBinding, null, parameters, null);
                else
                {
                    try { method = type.GetMethod(name, Declared); }
                    catch (AmbiguousMatchException)
                    {
                        // 未给参数的重载调用沿用无参优先规则，不能随意选中另一个签名。
                        method = type.GetMethod(name, Declared, null, Type.EmptyTypes, null);
                        if (method == null) throw;
                    }
                }
                if (method != null) return method;
            }
            return null;
        }

        public static ConstructorInfo Constructor(Type type, Type[] parameters = null) =>
            type?.GetConstructor(Declared & ~BindingFlags.Static, null, parameters ?? Type.EmptyTypes, null);

        public static FieldInfo Field(Type type, string name)
        {
            for (; type != null; type = type.BaseType)
            {
                var field = type.GetField(name, Declared);
                if (field != null) return field;
            }
            return null;
        }

        public static MethodInfo PropertyGetter(Type type, string name)
        {
            for (; type != null; type = type.BaseType)
            {
                var getter = type.GetProperty(name, Declared)?.GetGetMethod(true);
                if (getter != null) return getter;
            }
            return null;
        }

        // 所有现用方法都是静态或开放实例委托，后者由第一个参数传入对象。
        public static T MethodDelegate<T>(MethodInfo method) where T : Delegate =>
            (T)Delegate.CreateDelegate(typeof(T), method ?? throw new MissingMethodException(typeof(T).FullName));

        // 仅游戏侧编译副本把 field(role) 改写为 field[role]。每次都直接读写真实字段。
        public sealed class FieldRef<T, F> where T : class
        {
            private readonly FieldInfo field;

            internal FieldRef(string name)
            {
                field = Field(typeof(T), name) ?? throw new MissingFieldException(typeof(T).FullName, name);
                if (field.IsStatic || field.FieldType != typeof(F))
                    throw new InvalidOperationException($"字段签名不匹配 {typeof(T).FullName}.{name}，期望实例字段 {typeof(F).FullName}");
            }

            public F this[T instance]
            {
                get => (F)field.GetValue(instance);
                set => field.SetValue(instance, value);
            }
        }

        public static FieldRef<T, F> FieldRefAccess<T, F>(string name) where T : class => new FieldRef<T, F>(name);
    }
}
