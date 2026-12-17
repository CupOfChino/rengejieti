using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Reflection.Emit;

namespace HarmonyLib
{
    // 只描述原方法和变换后的指令表。此处不生成代码，也不安装补丁。
    public sealed class CodeInstruction
    {
        public OpCode opcode;
        public object operand;

        // 分支和 switch 使用原始 IL 字节偏移作逻辑标签，插入指令时标签可随入口移动。
        public readonly List<int> labels = new List<int>();
        public readonly List<ExceptionBoundary> blocks = new List<ExceptionBoundary>();

        public CodeInstruction(OpCode opcode, object operand = null)
        {
            this.opcode = opcode;
            this.operand = operand;
        }
    }

    public enum BoundaryKind { TryStart, TryEnd, FilterStart, HandlerStart, HandlerEnd }

    public readonly struct ExceptionBoundary
    {
        // Start 位于指令之前，End 位于指令之后。共享 try 的多个 clause 分别保留。
        public readonly ExceptionHandlingClause Clause;
        public readonly BoundaryKind Kind;
        internal ExceptionBoundary(ExceptionHandlingClause clause, BoundaryKind kind)
        {
            Clause = clause;
            Kind = kind;
        }
    }

    public static class CodeInstructionExtensions
    {
        public static bool Calls(this CodeInstruction code, MethodInfo method) =>
            method != null && (code.opcode == OpCodes.Call || code.opcode == OpCodes.Callvirt) &&
            Equals(code.operand, method);

        public static bool LoadsField(this CodeInstruction code, FieldInfo field, bool byAddress = false) =>
            field != null && Equals(code.operand, field) && code.opcode == (field.IsStatic
                ? (byAddress ? OpCodes.Ldsflda : OpCodes.Ldsfld)
                : (byAddress ? OpCodes.Ldflda : OpCodes.Ldfld));

        public static bool StoresField(this CodeInstruction code, FieldInfo field) =>
            field != null && Equals(code.operand, field) && code.opcode == (field.IsStatic ? OpCodes.Stsfld : OpCodes.Stfld);

        public static bool IsLdloc(this CodeInstruction code) =>
            code.opcode == OpCodes.Ldloc || code.opcode == OpCodes.Ldloc_S ||
            (code.opcode.Value >= OpCodes.Ldloc_0.Value && code.opcode.Value <= OpCodes.Ldloc_3.Value);

        public static bool IsStloc(this CodeInstruction code) =>
            code.opcode == OpCodes.Stloc || code.opcode == OpCodes.Stloc_S ||
            (code.opcode.Value >= OpCodes.Stloc_0.Value && code.opcode.Value <= OpCodes.Stloc_3.Value);

        public static bool LoadsConstant(this CodeInstruction code, long value)
        {
            var op = code.opcode;
            if (op.Value >= OpCodes.Ldc_I4_M1.Value && op.Value <= OpCodes.Ldc_I4_8.Value)
                return op.Value - OpCodes.Ldc_I4_0.Value == value;
            return (op == OpCodes.Ldc_I4_S || op == OpCodes.Ldc_I4 || op == OpCodes.Ldc_I8) &&
                   code.operand != null && Convert.ToInt64(code.operand) == value;
        }

        public static CodeInstruction MoveLabelsFrom(this CodeInstruction target, CodeInstruction source)
        {
            if (ReferenceEquals(target, source)) return target;
            target.labels.AddRange(source.labels);
            source.labels.Clear();
            return target;
        }

        public static CodeInstruction MoveBlocksFrom(this CodeInstruction target, CodeInstruction source)
        {
            if (ReferenceEquals(target, source)) return target;
            target.blocks.AddRange(source.blocks);
            source.blocks.Clear();
            return target;
        }

        public static IEnumerable<CodeInstruction> MethodReplacer(this IEnumerable<CodeInstruction> instructions,
            MethodBase from, MethodBase to)
        {
            if (from == null) throw new ArgumentNullException(nameof(from));
            if (to == null) throw new ArgumentNullException(nameof(to));
            foreach (var code in instructions)
            {
                var op = code.opcode;
                if ((op == OpCodes.Call || op == OpCodes.Callvirt || op == OpCodes.Newobj) && Equals(code.operand, from))
                {
                    code.opcode = to is ConstructorInfo ? OpCodes.Newobj :
                        (!to.IsStatic && op == OpCodes.Callvirt ? OpCodes.Callvirt : OpCodes.Call);
                    code.operand = to;
                }
                yield return code;
            }
        }
    }

    public static class PatchProcessor
    {
        public static List<CodeInstruction> GetOriginalInstructions(MethodBase method)
        {
            if (method == null) throw new ArgumentNullException(nameof(method));
            try
            {
                var body = method.GetMethodBody();
                var bytes = body?.GetILAsByteArray();
                if (bytes == null || bytes.Length == 0) throw new NotSupportedException("方法没有可读的 IL 方法体");
                return Decode(method, body, bytes);
            }
            catch (Exception ex) when (ex is NotSupportedException || ex is NotImplementedException ||
                                       ex is InvalidOperationException || ex is MissingMethodException)
            {
                throw new PlatformNotSupportedException(
                    $"当前运行时无法读取 {method.DeclaringType?.FullName}.{method.Name} 的原始 IL 或元数据，" +
                    "请在可读取该版本托管程序集的环境中解析目标。", ex);
            }
        }

        // 按需读取操作码表，使用现有指令做匹配或替换时不需要枚举运行库元数据。
        private static class OpTable
        {
            internal static readonly Dictionary<short, OpCode> Values = new Dictionary<short, OpCode>();
            static OpTable()
            {
                foreach (var field in typeof(OpCodes).GetFields(BindingFlags.Public | BindingFlags.Static))
                    if (field.FieldType == typeof(OpCode) && field.GetValue(null) is OpCode op)
                        Values[op.Value] = op;
            }
        }

        private static List<CodeInstruction> Decode(MethodBase method, MethodBody body, byte[] bytes)
        {
            var list = new List<CodeInstruction>();
            var indices = new Dictionary<int, int>();
            var targets = new HashSet<int>();
            var types = method.DeclaringType?.IsGenericType == true ? method.DeclaringType.GetGenericArguments() : null;
            var args = method.IsGenericMethod ? method.GetGenericArguments() : null;
            using var reader = new BinaryReader(new MemoryStream(bytes, false));
            while (reader.BaseStream.Position < bytes.Length)
            {
                int offset = (int)reader.BaseStream.Position;
                indices.Add(offset, list.Count);
                short key = reader.ReadByte();
                if (key == 0xfe) key = unchecked((short)(0xfe00 | reader.ReadByte()));
                if (!OpTable.Values.TryGetValue(key, out var op))
                    throw new BadImageFormatException($"IL_{offset:x4} 操作码无法识别 {key:x4}");
                list.Add(new CodeInstruction(op, ReadOperand(reader, op, method.Module, types, args, targets)));
            }
            foreach (int target in targets)
            {
                if (!indices.TryGetValue(target, out int index))
                    throw new BadImageFormatException($"无效分支目标 IL_{target:x4}");
                list[index].labels.Add(target);
            }

            indices.Add(bytes.Length, list.Count);
            foreach (var clause in body.ExceptionHandlingClauses)
            {
                void Mark(int offset, BoundaryKind kind, bool end = false)
                {
                    int index = indices[offset] - (end ? 1 : 0);
                    list[index].blocks.Add(new ExceptionBoundary(clause, kind));
                }
                Mark(clause.TryOffset, BoundaryKind.TryStart);
                Mark(clause.TryOffset + clause.TryLength, BoundaryKind.TryEnd, true);
                if (clause.Flags == ExceptionHandlingClauseOptions.Filter)
                    Mark(clause.FilterOffset, BoundaryKind.FilterStart);
                Mark(clause.HandlerOffset, BoundaryKind.HandlerStart);
                Mark(clause.HandlerOffset + clause.HandlerLength, BoundaryKind.HandlerEnd, true);
            }
            return list;
        }

        private static object ReadOperand(BinaryReader reader, OpCode op, Module module,
            Type[] types, Type[] args, HashSet<int> targets)
        {
            switch (op.OperandType)
            {
                case OperandType.InlineNone: return null;
                case OperandType.ShortInlineI:
                    if (op == OpCodes.Ldc_I4_S) return reader.ReadSByte();
                    return reader.ReadByte();
                case OperandType.InlineI: return reader.ReadInt32();
                case OperandType.InlineI8: return reader.ReadInt64();
                case OperandType.ShortInlineR: return reader.ReadSingle();
                case OperandType.InlineR: return reader.ReadDouble();
                case OperandType.ShortInlineVar: return (int)reader.ReadByte();
                case OperandType.InlineVar: return (int)reader.ReadUInt16();
                case OperandType.InlineMethod: return module.ResolveMethod(reader.ReadInt32(), types, args);
                case OperandType.InlineField: return module.ResolveField(reader.ReadInt32(), types, args);
                case OperandType.InlineType: return module.ResolveType(reader.ReadInt32(), types, args);
                case OperandType.InlineTok: return module.ResolveMember(reader.ReadInt32(), types, args);
                case OperandType.InlineString: return module.ResolveString(reader.ReadInt32());
                case OperandType.InlineSig: return module.ResolveSignature(reader.ReadInt32());
                case OperandType.ShortInlineBrTarget:
                case OperandType.InlineBrTarget:
                {
                    int delta = op.OperandType == OperandType.ShortInlineBrTarget ? reader.ReadSByte() : reader.ReadInt32();
                    int target = checked((int)reader.BaseStream.Position + delta);
                    targets.Add(target);
                    return target;
                }
                case OperandType.InlineSwitch:
                {
                    int count = reader.ReadInt32();
                    var stream = reader.BaseStream;
                    if (count < 0 || count > (stream.Length - stream.Position) / 4)
                        throw new BadImageFormatException("switch 分支表长度无效");
                    int baseOffset = checked((int)stream.Position + count * 4);
                    var labels = new int[count];
                    for (int i = 0; i < count; i++)
                    {
                        labels[i] = checked(baseOffset + reader.ReadInt32());
                        targets.Add(labels[i]);
                    }
                    return labels;
                }
                default: throw new NotSupportedException($"未支持的操作数类型 {op.OperandType}");
            }
        }
    }
}
