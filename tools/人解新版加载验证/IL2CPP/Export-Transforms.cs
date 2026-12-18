// 配合 Inspect-Transforms.cs 和 CECIL_TRANSFORMS 编译。只为核对过的 #78、#88 或 #103 隔离副本生成新文件。
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text;
using Mono.Cecil;
using Mono.Cecil.Cil;
using MethodInfo = System.Reflection.MethodInfo;
using FieldInfo = System.Reflection.FieldInfo;
using LocalInfo = System.Reflection.LocalVariableInfo;
using Clause = System.Reflection.ExceptionHandlingClause;
using ReflectOp = System.Reflection.Emit.OpCode;

internal static partial class InspectTransforms
{
    const string RuntimeName = "Project.Scripts.Runtime.dll.bytes";
    const string BridgeName = "BusCombat.Gameplay.TransformSites";
    static string RulesOutput(string value) => OutputDirectory(value);
    static string OutputDirectory(string value, [CallerFilePath] string source = "")
    {
        var repo = new FileInfo(source).Directory?.Parent?.Parent?.Parent;
        if (repo == null || !File.Exists(source)) throw new IOException("无法确定仓库根目录");
        string root = Path.Combine(repo.FullName, "mods", "巴士战斗框架", "temp");
        string output = Path.TrimEndingDirectorySeparator(Path.GetFullPath(value));
        string relative = Path.GetRelativePath(root, output);
        if (!Directory.Exists(root) || Path.Exists(output) || Path.IsPathRooted(relative) ||
            relative.Contains(':') || relative.Split(Path.DirectorySeparatorChar)
                .Any(s => s == "." || s == ".." || s.EndsWith('.') || s.EndsWith(' ')))
            throw new IOException("只允许在巴士框架 temp 下新建独立输出目录");
        for (var dir = new DirectoryInfo(output); dir != null; dir = dir.Parent)
            if (dir.LinkTarget != null || (dir.Exists && (dir.Attributes & FileAttributes.ReparsePoint) != 0))
                throw new IOException("不使用重定向的输出路径 " + dir.FullName);
        return output;
    }

    static void Report(string file, IEnumerable<string> lines)
    {
        using var destination = new FileStream(file, FileMode.CreateNew, FileAccess.Write, FileShare.None);
        using var writer = new StreamWriter(destination, new UTF8Encoding(false));
        foreach (string line in lines) writer.WriteLine(line);
    }

    sealed class Resolver : DefaultAssemblyResolver
    {
        public Resolver(string code, string managed)
        {
            foreach (var dir in GetSearchDirectories()) RemoveSearchDirectory(dir);
            AddSearchDirectory(Path.GetFullPath(managed));
            foreach (string name in new[]{ "Project.Data.Runtime", "Project.ES3.Generated", "Assembly-CSharp", "RTSLTypeModel" })
                RegisterAssembly(AssemblyDefinition.ReadAssembly(Path.Combine(code, name + ".dll.bytes"),
                    new ReaderParameters { AssemblyResolver = this }));
        }
    }

    // 复制的游戏程序集只引用其已有的类型，业务方法在启动后由游戏侧宿主按清单绑定。
    sealed class Sites
    {
        readonly ModuleDefinition module;
        readonly TypeDefinition host;
        readonly TypeReference obj, array;
        readonly FieldDefinition enabled, invoke;
        readonly MethodReference dispatch;
        readonly Dictionary<MethodInfo,MethodDefinition> stubs = new();
        internal readonly List<string> Rows = new();
        internal readonly MethodDefinition Active;

        internal Sites(ModuleDefinition module)
        {
            this.module = module;
            var types = module.TypeSystem;
            obj = types.Object;
            array = new ArrayType(obj);
            host = new TypeDefinition("BusCombat.Gameplay", "TransformSites",
                TypeAttributes.Public | TypeAttributes.Abstract | TypeAttributes.Sealed | TypeAttributes.BeforeFieldInit, obj);
            module.Types.Add(host);
            (invoke, dispatch) = FuncField("Invoke", types.Int32, array, obj);
            var gate = FuncField("Enabled", types.Boolean);
            enabled = gate.Field;
            Active = Method("IsEnabled", types.Boolean);
            var il = Active.Body.GetILProcessor();
            var skip = Instruction.Create(OpCodes.Ldc_I4_0);
            il.Emit(OpCodes.Ldsfld, invoke);
            il.Emit(OpCodes.Brfalse, skip);
            il.Emit(OpCodes.Ldsfld, enabled);
            il.Emit(OpCodes.Brfalse, skip);
            il.Emit(OpCodes.Ldsfld, enabled);
            il.Emit(OpCodes.Callvirt, gate.Call);
            il.Emit(OpCodes.Ret);
            il.Append(skip);
            il.Emit(OpCodes.Ret);
        }

        (FieldDefinition Field, MethodReference Call) FuncField(string name, params TypeReference[] types)
        {
            var func = new TypeReference("System", "Func" + (char)96 + types.Length, module, module.TypeSystem.CoreLibrary);
            foreach (var _ in types) func.GenericParameters.Add(new GenericParameter(func));
            var instance = new GenericInstanceType(func);
            foreach (var type in types) instance.GenericArguments.Add(type);
            var field = new FieldDefinition(name, FieldAttributes.Public | FieldAttributes.Static, instance);
            host.Fields.Add(field);
            var call = new MethodReference("Invoke", func.GenericParameters[types.Length - 1], instance) { HasThis = true };
            for (int i = 0; i < types.Length - 1; i++) call.Parameters.Add(new ParameterDefinition(func.GenericParameters[i]));
            return (field, call);
        }

        MethodDefinition Method(string name, TypeReference returns)
        {
            var method = new MethodDefinition(name, MethodAttributes.Assembly | MethodAttributes.HideBySig |
                MethodAttributes.Static, returns);
            host.Methods.Add(method);
            method.Body.InitLocals = true;
            return method;
        }

        // 不用 .NET 8 ImportReference，以免将主机的 System.Private.CoreLib 引入 Unity。
        internal TypeReference Map(Type type)
        {
            if (type.IsByRef) return new ByReferenceType(Map(type.GetElementType()));
            if (type.IsArray && type.GetArrayRank() == 1) return new ArrayType(Map(type.GetElementType()));
            if (type.IsConstructedGenericType)
            {
                var result = new GenericInstanceType(Map(type.GetGenericTypeDefinition()));
                foreach (Type arg in type.GetGenericArguments()) result.GenericArguments.Add(Map(arg));
                return result;
            }
            if (type.Assembly.GetName().Name == module.Assembly.Name.Name)
            {
                var own = (TypeDefinition)module.LookupToken(type.MetadataToken);
                if (own.FullName != type.FullName.Replace('+', '/')) throw new InvalidDataException(type.FullName);
                return own;
            }
            var s = module.TypeSystem;
            if (type == typeof(void)) return s.Void;
            if (type == typeof(object)) return obj;
            if (type == typeof(string)) return s.String;
            if (type == typeof(int)) return s.Int32;
            if (type == typeof(bool)) return s.Boolean;
            if (type == typeof(uint)) return s.UInt32;
            if (type == typeof(float)) return s.Single;
            string name = type.FullName.Replace('+', '/');
            return module.GetTypeReferences().Single(t => t.FullName == name);
        }

        internal MethodDefinition Stub(MethodInfo method)
        {
            if (stubs.TryGetValue(method, out var found)) return found;
            if (!method.IsStatic || method.ContainsGenericParameters || method.ReturnType.IsByRef ||
                method.DeclaringType.GetMethods(Flags | System.Reflection.BindingFlags.Static).Count(m => m.Name == method.Name) != 1)
                throw new NotSupportedException("无法唯一绑定 " + method);
            int id = Rows.Count + 1;
            var wrapper = Method("Invoke" + id, Map(method.ReturnType));
            var parameters = method.GetParameters();
            foreach (var p in parameters) wrapper.Parameters.Add(new ParameterDefinition(Map(p.ParameterType)));
            var args = new VariableDefinition(array);
            var result = new VariableDefinition(obj);
            wrapper.Body.Variables.Add(args);
            wrapper.Body.Variables.Add(result);
            var il = wrapper.Body.GetILProcessor();
            il.Emit(OpCodes.Ldc_I4, parameters.Length);
            il.Emit(OpCodes.Newarr, obj);
            il.Emit(OpCodes.Stloc, args);
            foreach (var p in wrapper.Parameters)
            {
                if (parameters[p.Index].IsOut) continue;
                il.Emit(OpCodes.Ldloc, args);
                il.Emit(OpCodes.Ldc_I4, p.Index);
                il.Emit(OpCodes.Ldarg, p);
                var type = p.ParameterType;
                if (type is ByReferenceType reference)
                {
                    type = reference.ElementType;
                    il.Emit(OpCodes.Ldobj, type);
                }
                if (type.IsValueType) il.Emit(OpCodes.Box, type);
                il.Emit(OpCodes.Stelem_Ref);
            }
            il.Emit(OpCodes.Ldsfld, invoke);
            il.Emit(OpCodes.Ldc_I4, id);
            il.Emit(OpCodes.Ldloc, args);
            il.Emit(OpCodes.Callvirt, dispatch);
            il.Emit(OpCodes.Stloc, result);
            foreach (var p in wrapper.Parameters)
            {
                if (p.ParameterType is not ByReferenceType reference) continue;
                var type = reference.ElementType;
                il.Emit(OpCodes.Ldarg, p);
                il.Emit(OpCodes.Ldloc, args);
                il.Emit(OpCodes.Ldc_I4, p.Index);
                il.Emit(OpCodes.Ldelem_Ref);
                il.Emit(type.IsValueType ? OpCodes.Unbox_Any : OpCodes.Castclass, type);
                il.Emit(OpCodes.Stobj, type);
            }
            if (method.ReturnType != typeof(void))
            {
                il.Emit(OpCodes.Ldloc, result);
                il.Emit(wrapper.ReturnType.IsValueType ? OpCodes.Unbox_Any : OpCodes.Castclass, wrapper.ReturnType);
            }
            il.Emit(OpCodes.Ret);
            Rows.Add(string.Join("\t", id, method.Module.Assembly.GetName().Name, method.DeclaringType.FullName, method.Name));
            stubs.Add(method, wrapper);
            return wrapper;
        }
    }

    sealed partial class Reader
    {
        static readonly Dictionary<short,OpCode> Opcodes = typeof(OpCodes).GetFields(Flags | System.Reflection.BindingFlags.Static)
            .Where(f => f.FieldType == typeof(OpCode)).Select(f => (OpCode)f.GetValue(null)).ToDictionary(o => o.Value);
        static readonly Dictionary<string,OpCode> Long = Opcodes.Values.Where(o => o.OperandType == OperandType.InlineBrTarget)
            .ToDictionary(o => o.Name, StringComparer.Ordinal);

        internal int Export(string[] args)
        {
            string output = OutputDirectory(args[5]);
            using var resolver = new Resolver(args[2], args[3]);
            using var module = ModuleDefinition.ReadModule(Path.Combine(args[2], RuntimeName),
                new ReaderParameters { AssemblyResolver = resolver });
            var refs = module.AssemblyReferences.Select(r => r.FullName).ToHashSet();
            var sites = new Sites(module);
            var applied = new List<string>();
            var targets = new Dictionary<int,(string Signature, int Regions)>();
            foreach (var group in Checks.GroupBy(c => c.Original))
            {
                var original = Target(group.First());
                var method = (MethodDefinition)module.LookupToken(original.MetadataToken);
                targets.Add(original.MetadataToken, (method.FullName, method.Body.ExceptionHandlers.Count));
                ApplyGroup(group, original, method, sites, applied);
            }
            if (applied.Count != Checks.Length) throw new InvalidDataException("复核总数异常");
            Directory.CreateDirectory(output);
            string file = Path.Combine(output, RuntimeName);
            using (var stream = new FileStream(file, FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None)) module.Write(stream);
            using var checkModule = ModuleDefinition.ReadModule(file);
            var host = checkModule.GetType(BridgeName);
            if (host == null || host.Fields.Count != 2 || host.Methods.Count != sites.Rows.Count + 1 ||
                !refs.SetEquals(checkModule.AssemblyReferences.Select(r => r.FullName)))
                throw new InvalidDataException("延迟调用表或引用不匹配");
            foreach (var pair in targets)
            {
                var actual = (MethodDefinition)checkModule.LookupToken(pair.Key);
                if (actual.FullName != pair.Value.Signature || actual.Body.ExceptionHandlers.Count != pair.Value.Regions * 2 ||
                    actual.Body.Instructions[0].Operand is not MethodReference { Name: "IsEnabled" })
                    throw new InvalidDataException("输出目标不匹配 " + pair.Value.Signature);
                ValidateBody(actual);
            }
            foreach (var stub in host.Methods) ValidateBody(stub);
            Report(Path.Combine(output, "transforms.tsv"), sites.Rows);
            Report(Path.Combine(output, "transformed.tsv"), applied);
            Console.WriteLine($"TOTAL\t{applied.Count} transformations\t{targets.Count} bodies\t{sites.Rows.Count} callbacks");
            return 0;
        }

        void ApplyGroup(IEnumerable<Check> group, MethodInfo original, MethodDefinition method, Sites sites, List<string> applied)
        {
            var data = (IList)read.Invoke(null, new object[]{ original });
            var old = new Dictionary<object,(Instruction Ins, object Operand)>(ReferenceEqualityComparer.Instance);
            if (method.Body.Instructions.Count != data.Count) throw new InvalidDataException("指令读取不一致 " + method.FullName);
            for (int i = 0; i < data.Count; i++)
                old.Add(data[i], (method.Body.Instructions[i], operand.GetValue(data[i])));
            // 卢西奥需先在原生 Attr 之后插入结算，再由荆棘替换这一处 Attr。
            // 里恩伤害骰按原声明的 Priority.Last 在其他数值修正完成后插入。
            foreach (var check in group.OrderBy(c => c.Class == "LucioAttack+BurstDamageNumber" ? -1 :
                c.Class == "Rien+DiceHook" ? 1 : 0))
            {
                string[] before = data.Cast<object>().Select(Snapshot).ToArray();
                var transformed = Transform(check, original, data);
                var next = (IList)Activator.CreateInstance(data.GetType());
                foreach (object item in transformed) next.Add(item);
                string[] after = next.Cast<object>().Select(Snapshot).ToArray();
                var edits = Diff(before, after);
                if (edits.Count == 0) throw new InvalidDataException("合并后没有变化 " + check.Callback);
                Console.WriteLine($"APPLY\t{check.Callback}\t{check.Original}\t{before.Length}\t{after.Length}\t{edits.Count}");
                applied.Add(string.Join("\t", check.Module, check.Callback, original.MetadataToken));
                data = next;
            }
            Attach(method, sites, old, data);
        }

        void Attach(MethodDefinition method, Sites sites, Dictionary<object,(Instruction Ins, object Operand)> old, IList data)
        {
            var body = method.Body;
            var code = body.Instructions;
            var original = code.ToArray();
            var fallback = Instruction.Create(OpCodes.Nop);
            var clone = new List<Instruction>();
            var labelsByOffset = new Dictionary<int,Instruction>();
            var regions = new Dictionary<(int Handler, string Kind),int>();
            var referenced = new HashSet<MethodInfo>();
            for (int i = 0; i < data.Count; i++)
            {
                object item = data[i];
                var op = Opcodes[((ReflectOp)opcode.GetValue(item)).Value];
                var ins = Instruction.Create(OpCodes.Nop);
                ins.OpCode = op.OperandType == OperandType.ShortInlineBrTarget ? Long[op.Name[..^2]] : op;
                clone.Add(ins);
                foreach (int offset in (IEnumerable)labels.GetValue(item)) labelsByOffset.Add(offset, ins);
                foreach (object block in (IEnumerable)blocks.GetValue(item))
                {
                    var part = (Clause)clause.GetValue(block);
                    string edge = kind.GetValue(block).ToString();
                    regions.Add((part.HandlerOffset, edge), edge.EndsWith("End", StringComparison.Ordinal) ? i + 1 : i);
                }
            }
            for (int i = 0; i < data.Count; i++)
            {
                object item = data[i];
                object value = operand.GetValue(item);
                var ins = clone[i];
                if (ins.OpCode.OperandType == OperandType.InlineBrTarget) ins.Operand = labelsByOffset[(int)value];
                else if (ins.OpCode.OperandType == OperandType.InlineSwitch)
                    ins.Operand = ((int[])value).Select(label => labelsByOffset[label]).ToArray();
                else if (old.TryGetValue(item, out var source) && source.Ins.OpCode == ins.OpCode &&
                    Equals(source.Operand, value)) ins.Operand = source.Ins.Operand;
                else if (value == null && ins.OpCode.OperandType == OperandType.InlineNone) ins.Operand = null;
                else if (value is FieldInfo field && field.Module == game.ManifestModule)
                    ins.Operand = (FieldDefinition)method.Module.LookupToken(field.MetadataToken);
                else if (value is LocalInfo local)
                {
                    if (local.LocalIndex == body.Variables.Count)
                        body.Variables.Add(new VariableDefinition(sites.Map(local.LocalType)));
                    var variable = body.Variables[local.LocalIndex];
                    if (variable.VariableType.FullName != sites.Map(local.LocalType).FullName)
                        throw new InvalidDataException("局部变量冲突 " + local.LocalIndex);
                    ins.Operand = variable;
                }
                else if (ins.OpCode == OpCodes.Call && value is MethodInfo callback &&
                    Checks.Any(c => c.Module == callback.Module.Assembly.GetName().Name))
                {
                    ins.Operand = sites.Stub(callback);
                    referenced.Add(callback);
                }
                else throw new NotSupportedException("未知变换 " + Snapshot(item));
            }
            if (referenced.Count == 0) throw new InvalidDataException("缺少业务回调 " + method.FullName);

            // 同一个方法内保留两套控制流。入口分支只落在 try 外的 NOP，原始分支和处理块不重用新标签。
            var il = body.GetILProcessor();
            code.Clear();
            il.Emit(OpCodes.Call, sites.Active);
            il.Emit(OpCodes.Brfalse, fallback);
            il.Emit(OpCodes.Nop);
            foreach (var ins in clone) il.Append(ins);
            il.Append(fallback);
            foreach (var ins in original) il.Append(ins);
            foreach (var handler in body.ExceptionHandlers.ToArray())
            {
                Instruction At(string name)
                {
                    int index = regions[(handler.HandlerStart.Offset, name)];
                    return index == clone.Count ? fallback : clone[index];
                }
                body.ExceptionHandlers.Add(new ExceptionHandler(handler.HandlerType)
                {
                    CatchType = handler.CatchType,
                    TryStart = At("TryStart"), TryEnd = At("TryEnd"),
                    HandlerStart = At("HandlerStart"), HandlerEnd = At("HandlerEnd"),
                    FilterStart = handler.FilterStart == null ? null : At("FilterStart")
                });
            }
        }

        // 在回读后的副本中沿两套控制流传播求值栈深度。检查异常块入口、栈下溢、
        // 合流高度、返回值及最终 MaxStack，避免仅凭增删条数把错误的调用接入游戏。
        static void ValidateStack(MethodDefinition method)
        {
            var body = method.Body;
            var incoming = new Dictionary<Instruction,int>();
            var work = new Queue<Instruction>();
            void Enter(Instruction target, int depth)
            {
                if (target == null) throw new InvalidDataException("越过方法尾 " + method.FullName);
                if (incoming.TryGetValue(target, out int previous))
                {
                    if (previous != depth)
                        throw new InvalidDataException($"合流栈高度不符 {previous}/{depth} {method.FullName} {target}");
                    return;
                }
                incoming.Add(target, depth);
                work.Enqueue(target);
            }
            Enter(body.Instructions[0], 0);
            foreach (var handler in body.ExceptionHandlers)
            {
                Enter(handler.HandlerStart, handler.HandlerType is ExceptionHandlerType.Catch or ExceptionHandlerType.Filter ? 1 : 0);
                if (handler.FilterStart != null) Enter(handler.FilterStart, 1);
            }
            int maximum = 0;
            while (work.TryDequeue(out var node))
            {
                int depth = incoming[node];
                maximum = Math.Max(maximum, depth);
                var op = node.OpCode;
                int pop = op.StackBehaviourPop switch
                {
                    StackBehaviour.Pop0 => 0,
                    StackBehaviour.PopAll => depth,
                    StackBehaviour.Varpop when op == OpCodes.Ret => method.ReturnType.MetadataType == MetadataType.Void ? 0 : 1,
                    StackBehaviour.Varpop when node.Operand is IMethodSignature call =>
                        call.Parameters.Count + (call.HasThis && op != OpCodes.Newobj ? 1 : 0) + (op == OpCodes.Calli ? 1 : 0),
                    StackBehaviour.Varpop => throw new InvalidDataException(node.ToString()),
                    StackBehaviour.Pop1 or StackBehaviour.Popi or StackBehaviour.Popref => 1,
                    StackBehaviour.Popi_popi_popi or StackBehaviour.Popref_popi_popi or StackBehaviour.Popref_popi_popi8 or
                        StackBehaviour.Popref_popi_popr4 or StackBehaviour.Popref_popi_popr8 or StackBehaviour.Popref_popi_popref => 3,
                    _ => 2
                };
                int push = op.StackBehaviourPush switch
                {
                    StackBehaviour.Push0 => 0,
                    StackBehaviour.Push1_push1 => 2,
                    StackBehaviour.Varpush when node.Operand is IMethodSignature call =>
                        call.ReturnType.MetadataType == MetadataType.Void ? 0 : 1,
                    StackBehaviour.Varpush => throw new InvalidDataException(node.ToString()),
                    _ => 1
                };
                if (pop > depth) throw new InvalidDataException($"栈下溢 {method.FullName} {node}");
                depth += push - pop;
                if (op.FlowControl is FlowControl.Throw or FlowControl.Return)
                {
                    if (depth != 0) throw new InvalidDataException($"返回栈不为空 {method.FullName} {node}");
                    continue;
                }
                if (node.Operand is Instruction target) Enter(target, depth);
                if (node.Operand is Instruction[] targets)
                    foreach (var item in targets) Enter(item, depth);
                if (op.FlowControl != FlowControl.Branch) Enter(node.Next, depth);
            }
            if (maximum > body.MaxStackSize)
                throw new InvalidDataException($"最大栈深度 {maximum} 超过 {body.MaxStackSize} {method.FullName}");
        }

        static void ValidateBody(MethodDefinition method)
        {
            var body = method.Body;
            var valid = body.Instructions.ToHashSet();
            foreach (var ins in valid)
            {
                if (ins.Operand is Instruction target && !valid.Contains(target) ||
                    ins.Operand is Instruction[] targets && targets.Any(t => !valid.Contains(t)) ||
                    ins.OpCode.OperandType != OperandType.InlineNone && ins.Operand == null)
                    throw new InvalidDataException("无效的指令或跳转目标 " + method.FullName + " " + ins.Offset);
            }
            foreach (var region in body.ExceptionHandlers)
            {
                if (!valid.Contains(region.TryStart) || !valid.Contains(region.HandlerStart) ||
                    (region.TryEnd != null && region.TryEnd.Offset <= region.TryStart.Offset) ||
                    (region.HandlerEnd != null && region.HandlerEnd.Offset <= region.HandlerStart.Offset))
                    throw new InvalidDataException("异常处理区域无效 " + method.FullName);
            }
            ValidateStack(method);
        }
    }
}
