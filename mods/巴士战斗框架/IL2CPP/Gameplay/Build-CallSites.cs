// .NET 8 + Mono.Cecil。仅对本机单机测试副本生成同步业务入口。
// Build-CallSites <Project.Scripts.Runtime.dll.bytes> <targets.tsv> <新的巴士 temp 子目录> [Managed [游戏侧模组目录]]
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text;
using Mono.Cecil;
using Mono.Cecil.Cil;

internal static class BuildCallSites
{
    const string Runtime = "Project.Scripts.Runtime.dll";
    const string Hooks = "BusCombat.Gameplay.CallSites";
    const string DamageStep = "System.Void CoreHelper/<CalculationDamage>d__478::MoveNext()";
    const string DamageStep88 = "System.Void CoreHelper/<CalculationDamage>d__479::MoveNext()";
    const string DamageStep391 = "System.Void CoreHelper/<CalculationDamage>d__483::MoveNext()";
    const string DamageStep660 = "System.Void CoreHelper/<CalculationDamage>d__491::MoveNext()";
    const string DamageStep621 = "System.Void CoreHelper/<CalculationDamage>d__490::MoveNext()";
    const string DamageStep597 = "System.Void CoreHelper/<CalculationDamage>d__489::MoveNext()";
    const string DamageStep510 = "System.Void CoreHelper/<CalculationDamage>d__485::MoveNext()";
    const string DamageStep369 = "System.Void CoreHelper/<CalculationDamage>d__482::MoveNext()";
    const string DamageStep292 = "System.Void CoreHelper/<CalculationDamage>d__481::MoveNext()";
    const string DamageStep154 = "System.Void CoreHelper/<CalculationDamage>d__480::MoveNext()";

    // 从仓库源文件定位允许的输出范围。拒绝已有目录、链接、目录联接和备用数据流。
    static string NewDirectory(string destination, [CallerFilePath] string source = "")
    {
        var bus = new FileInfo(source).Directory?.Parent?.Parent;
        if (bus?.Name != "巴士战斗框架" || bus.Parent?.Name != "mods" || !File.Exists(source) ||
            !File.Exists(Path.Combine(bus.FullName, "IL2CPP", "Resolve-GameCode.ps1")))
            throw new IOException("无法从编译源文件定位巴士仓库");
        string root = Path.Combine(bus.FullName, "temp");
        string path = Path.TrimEndingDirectorySeparator(Path.GetFullPath(destination));
        string relative = Path.GetRelativePath(root, path);
        if (Path.IsPathRooted(relative) || relative.Contains(':') ||
            relative.Split(Path.DirectorySeparatorChar).Any(x => x == "." || x == ".." || x.EndsWith('.') || x.EndsWith(' ')))
            throw new IOException("输出只允许位于 " + root + " 的新子目录");
        if (Path.Exists(path)) throw new IOException("拒绝覆盖已有路径 " + path);
        for (var p = new DirectoryInfo(path); p != null; p = p.Parent)
            if (p.LinkTarget != null || (p.Exists && (p.Attributes & FileAttributes.ReparsePoint) != 0))
                throw new IOException("不允许通过链接或联接写入 " + p.FullName);
        return path;
    }

    static FileStream Create(string path) => new(path, FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None);

    static void Report(string path, List<string> lines)
    {
        using var stream = Create(path);
        using var writer = new StreamWriter(stream, new UTF8Encoding(false));
        foreach (string row in lines) writer.WriteLine(row);
    }

    sealed class GameResolver : DefaultAssemblyResolver
    {
        public void Include(string file) => RegisterAssembly(AssemblyDefinition.ReadAssembly(file,
            new ReaderParameters { AssemblyResolver = this }));
    }
    // #78 的单机登记日志。按声明程序集及完整签名定位，包含 GetMythicalItem 的两个实际重载。
    // 模组的编号属于各自模块，不能照搬接口检查产物的编号，也不能把 Unity 的输入类编入此清单。
    static readonly Dictionary<string, string[]> Extra = new(StringComparer.Ordinal)
    {
        [Runtime] = new[]
        {
            "System.Threading.Tasks.Task Game.BattleFightContent::ServerUpdateCurrentWaveEnemies(System.String,System.Boolean)",
            "System.Threading.Tasks.Task Game.BattleFightContent::TriggerEnemyAddedInBattle(Game.BattleRole)",
            "System.Collections.Generic.List`1<MythicalGradeData> RoleData::GetMythicalItems()",
            "MythicalGradeData RoleData::GetMythicalItem(EMythicalItemPriceGrade)",
            "MythicalGradeData RoleData::GetMythicalItem(System.Int32)",
            "System.Threading.Tasks.Task UIBattlePanel::_OnClickReorganizeEquipButton()",
            "System.Threading.Tasks.Task UIBattlePanel::_OnClickReorganizeItemButton()",
            DamageStep,
            "System.Boolean RoleData/<>c__DisplayClass337_0::<CheckCrazyTraitState>b__2(MOD.TraitData)",
            "System.Boolean RoleData/<>c::<CheckCrazyTraitState>b__337_0(MOD_Dynamic_Trait)",
            "System.Boolean TraitHelper/<>c::<WakeCrazyTrait>b__28_0(MOD_Dynamic_Trait)"
        },
        ["BusCombat.dll"] = new[]
        {
            "System.Int32 BusCombat.StatusDice::Bonus(Game.BattleRole,EDiceValueType,System.Int32,System.Boolean)",
            "BuffData BusCombat.Poise::TryCritical(Game.BattleRole,DamageAdditionalData,MOD.DamageSourceRecord,System.Int32)"
        },
        ["DuoActionSlot.dll"] = new[]
        {
            "System.Int32 DuoActionSlot.SlotManager::CalcTargetCount(Game.BattleRole)",
            "System.Void DuoActionSlot.SlotHudView::SetSlotIcon(System.Int32,UnityEngine.Sprite,System.Boolean)",
            "System.Void DuoActionSlot.SlotHudView::SyncSlotsVisible(DuoActionSlot.SlotState,System.Boolean)"
        },
        ["XinEditor.dll"] = new[]
        {
            "System.Void XinEditor.HeartEditorWindow::Open(HeroRoleData)",
            "System.Void XinEditor.HeartVisualEditor::Open(HeroRoleData)",
            "System.Void XinEditor.HeartMenu::AddHeartTrait(HeroRoleData)",
            "System.Void XinEditor.HeartMenu::RemoveHeartTrait(HeroRoleData)",
            "System.Void XinEditor.HeartBattleSkill::AddSkill(Game.BattleRole)",
            "System.Void XinEditor.HeartVisualPlacement::LateUpdate()"
        },
        ["ValennaBattle.dll"] = new[]
        {
            "Game.BattleRole ValennaBattle.LucioGuard::FindGuard(ValennaBattle.LucioGuard/RollBatch,Game.BattleRole)"
        },
        ["AttackTargetVisualizer.dll"] = new[]
        {
            "System.Void AttackTargetVisualizer.ArrowLayer::Collect()",
            "System.Void AttackTargetVisualizer.ArrowGraphic::SampleCurve(UnityEngine.Vector2,UnityEngine.Vector2,UnityEngine.Vector2,System.Single)"
        }
    };

    static string Row(MethodDefinition method) => string.Join("\t", method.Module.Name, method.DeclaringType.Namespace,
        method.DeclaringType.Name, method.Name, method.Parameters.Count.ToString(CultureInfo.InvariantCulture),
        method.IsStatic.ToString(), method.MetadataToken.ToInt32().ToString(CultureInfo.InvariantCulture), method.FullName);

    static IEnumerable<string> DynamicRows(ModuleDefinition module, List<string> skipped)
    {
        // 只有同一批已验证的两个筛选谓词可以成对登记。下方还会检查筛选条件。
        var index = module.Name != Runtime ? null : new[] { "353", "351", "350", "341", "340", "338", "337" }.Single(i =>
            module.GetType("RoleData/<>c")?.Methods.Any(m =>
                m.FullName == $"System.Boolean RoleData/<>c::<CheckCrazyTraitState>b__{i}_0(MOD_Dynamic_Trait)") == true);
        foreach (string expected in Extra[module.Name])
        {
            // 编译器为状态机生成的编号会随热更改变，仍须核对完整 MoveNext 签名与两个角色字段。
            string signature = expected != DamageStep ? expected
                : module.GetType("CoreHelper/<CalculationDamage>d__491") != null ? DamageStep660
                : module.GetType("CoreHelper/<CalculationDamage>d__490") != null ? DamageStep621
                : module.GetType("CoreHelper/<CalculationDamage>d__489") != null ? DamageStep597
                : module.GetType("CoreHelper/<CalculationDamage>d__485") != null ? DamageStep510
                : module.GetType("CoreHelper/<CalculationDamage>d__483") != null ? DamageStep391
                : module.GetType("CoreHelper/<CalculationDamage>d__482") != null ? DamageStep369
                : module.GetType("CoreHelper/<CalculationDamage>d__481") != null ? DamageStep292
                : module.GetType("CoreHelper/<CalculationDamage>d__480") != null ? DamageStep154
                : module.GetType("CoreHelper/<CalculationDamage>d__479") != null ? DamageStep88 : expected;
            if (index != null && signature.Contains("<CheckCrazyTraitState>"))
                signature = signature.Replace("337_0", index + "_0");
            string owner = signature[(signature.IndexOf(' ') + 1)..signature.IndexOf("::", StringComparison.Ordinal)];
            var target = module.GetType(owner)?.Methods.SingleOrDefault(m => m.FullName == signature);
            if (target != null && (signature.Contains("<CheckCrazyTraitState>") || signature.Contains("<WakeCrazyTrait>")))
            {
                string selector = signature.EndsWith("(MOD.TraitData)", StringComparison.Ordinal)
                    ? "MOD.ETraitType MOD.TraitData::Type" : "System.Boolean MOD_Dynamic_Trait::get_IsCrazyTrait()";
                if (!target.HasBody || !target.Body.Instructions.Any(i => i.Operand is MemberReference member && member.FullName == selector))
                    throw new InvalidDataException("特质筛选条件已变化，请复核 " + signature);
            }
            if (target != null) yield return Row(target);
            else skipped.Add(module.Name + "\t\t" + owner + "\t\t\t\t\t" + signature + "\t未匹配动态签名");
        }
    }

    static int Main(string[] args)
    {
        if (args.Length is not (3 or 4 or 5) || Path.GetFileName(args[0]) != Runtime + ".bytes")
            throw new ArgumentException("需要 Project.Scripts.Runtime.dll.bytes、targets.tsv、新输出目录、可选 Managed 目录和游戏侧模组目录");
        string output = NewDirectory(args[2]);
        string modOutput = args.Length == 5 ? NewDirectory(Path.Combine(Path.GetDirectoryName(output), "patched-mods")) : null;
        if (string.Equals(output, modOutput, StringComparison.OrdinalIgnoreCase))
            throw new IOException("游戏与模组需分开输出");
        using var resolver = new GameResolver();
        foreach (var old in resolver.GetSearchDirectories()) resolver.RemoveSearchDirectory(old);
        if (args.Length >= 4) resolver.AddSearchDirectory(Path.GetFullPath(args[3]));
        foreach (var file in Directory.GetFiles(Path.GetDirectoryName(Path.GetFullPath(args[0])), "*.dll.bytes"))
            if (Path.GetFileName(file) != Runtime + ".bytes") resolver.Include(file);

        var skipped = new List<string>();
        Directory.CreateDirectory(output);
        WriteCopy(resolver, args[0], Runtime, File.ReadLines(args[1]), output, skipped);
        Report(Path.Combine(output, "skipped.tsv"), skipped);
        if (modOutput == null) return 0;

        string mods = Path.GetFullPath(args[4]);
        resolver.AddSearchDirectory(mods);
        resolver.Include(args[0]);
        Directory.CreateDirectory(modOutput);
        skipped.Clear();
        // 模组之间的声明式补丁也来自本批清单。没有订阅该模块时，不添加它专用的调用点。
        var declared = File.ReadLines(args[1]).ToLookup(row => row.Split('\t')[0], StringComparer.Ordinal);
        foreach (string name in Extra.Keys.Where(n => n != Runtime))
        {
            string path = Path.Combine(mods, name);
            if (!File.Exists(path))
            {
                foreach (var signature in Extra[name])
                    skipped.Add(name + "\t\t\t\t\t\t\t" + signature + "\t缺少游戏侧产物");
                continue;
            }
            WriteCopy(resolver, path, name, declared[name], modOutput, skipped);
        }
        Report(Path.Combine(modOutput, "skipped.tsv"), skipped);
        if (skipped.Count != 0) Console.WriteLine($"未接入模组目标 {skipped.Count}，详见 {modOutput}/skipped.tsv");
        return 0;
    }

    // 接口库与游戏侧模组的条件编译不同。仅为模组声明按完整签名取得本批编号，
    // 其余各列留给 WriteCopy 逐一验证。游戏运行库始终保留原编号校验。
    static IEnumerable<string> BindModRows(ModuleDefinition module, IEnumerable<string> rows)
    {
        foreach (var row in rows)
        {
            var c = row.Split('\t');
            if (c.Length != 8 || !int.TryParse(c[6], NumberStyles.None, CultureInfo.InvariantCulture, out int token) ||
                (token >> 24) != 6 || (token & 0xffffff) == 0)
                throw new InvalidDataException("无效的模组回调声明 " + row);
            var target = module.GetTypes().Where(t => t.Namespace == c[1] && t.Name == c[2])
                .SelectMany(t => t.Methods).SingleOrDefault(m => m.FullName == c[7]);
            if (target == null) throw new InvalidDataException("未匹配模组回调签名 " + row);
            c[6] = target.MetadataToken.ToInt32().ToString(CultureInfo.InvariantCulture);
            yield return string.Join("\t", c);
        }
    }

    static void WriteCopy(GameResolver resolver, string input, string name, IEnumerable<string> rows,
        string output, List<string> skipped)
    {
        bool game = name == Runtime;
        using var module = ModuleDefinition.ReadModule(Path.GetFullPath(input), new ReaderParameters
        {
            AssemblyResolver = resolver, ReadSymbols = false, ReadWrite = false, ReadingMode = ReadingMode.Deferred
        });
        if (module.Name != name || module.GetType(Hooks) != null ||
            module.TypeSystem.CoreLibrary.Name != "mscorlib" ||
            (!game && !module.AssemblyReferences.Any(x => x.Name == "BusCombat.GameEvents")))
            throw new InvalidDataException("只接受未添加测试回调的游戏或游戏侧模组程序集 " + name);
        var selected = new Dictionary<int, (MethodDefinition Method, string Row)>();
        // 在本批编号下只合并与既有动态登记完全相同的行。
        if (!game) rows = BindModRows(module, rows).ToArray();
        var dynamicRows = DynamicRows(module, skipped);
        foreach (var row in rows.Concat(game ? dynamicRows : dynamicRows.Except(rows, StringComparer.Ordinal)))
        {
            var c = row.Split('\t');
            if (c[0] != name) continue;
            if (c.Length != 8 || !int.TryParse(c[6], NumberStyles.None, CultureInfo.InvariantCulture, out int token) ||
                (token >> 24) != 6 || module.LookupToken(token) is not MethodDefinition method ||
                method.MetadataToken.ToInt32() != token || method.DeclaringType.Namespace != c[1] ||
                method.DeclaringType.Name != c[2] || method.Name != c[3] ||
                method.Parameters.Count.ToString(CultureInfo.InvariantCulture) != c[4] ||
                !bool.TryParse(c[5], out bool isStatic) || isStatic != method.IsStatic || method.FullName != c[7])
            {
                skipped.Add(row + "\t编号或签名与当前代码不匹配");
                continue;
            }
            var reason = Unsupported(method);
            if (reason != null) skipped.Add(row + "\t" + reason);
            else if (!selected.TryAdd(token, (method, row))) skipped.Add(row + "\t重复");
        }

        if (selected.Count == 0)
        {
            if (!game) return;
            Report(Path.Combine(output, "skipped.tsv"), skipped);
            throw new InvalidDataException("没有可接入的业务方法");
        }
        var references = module.AssemblyReferences.Select(x => x.FullName).ToHashSet(StringComparer.Ordinal);
        var sites = new CallSites(module);
        // Roslyn 把嵌套类型放在末尾，Cecil 则紧随其父类型。业务 DLL 的委托与清单都使用输出编号。
        if (!game)
        {
            var ordered = module.GetTypes().SelectMany(t => t.Methods)
                .Select((method,index) => (method,id:0x06000001 + index))
                .ToDictionary(x => x.method, x => x.id);
            var old = selected.Values.ToArray();
            selected.Clear();
            foreach (var entry in old)
            {
                int id = ordered[entry.Method];
                var cols = entry.Row.Split('\t');
                cols[6] = id.ToString(CultureInfo.InvariantCulture);
                selected.Add(id,(entry.Method,string.Join("\t",cols)));
            }
        }
        foreach (var pair in selected) sites.Attach(pair.Key, pair.Value.Method);

        string copy = Path.Combine(output, game ? Runtime + ".bytes" : name);
        using (var file = Create(copy)) module.Write(file);
        // 重新读取，仅核对元数据。回调 ID 始终取原表编号，不在运行时查找补丁。
        using var check = ModuleDefinition.ReadModule(copy);
        if (check.GetType(Hooks)?.Fields.Count != 2 ||
            check.AssemblyReferences.Any(r => !references.Contains(r.FullName)))
            throw new InvalidDataException("输出的事件类型或程序集引用异常");
        foreach (var pair in selected)
        {
            var original = pair.Value.Method;
            var actual = check.LookupToken(original.MetadataToken.ToInt32()) as MethodDefinition;
            if (original.MetadataToken.ToInt32() != pair.Key || actual?.FullName != original.FullName ||
                !actual.Body.Instructions.Any(i => i.OpCode == OpCodes.Ldc_I4 && (int)i.Operand == pair.Key))
                throw new InvalidDataException("写出后方法校验未通过 " + original.FullName);
        }
        if (!game)
        {
            var assets = module.Resources;
            if (check.Resources.Count != assets.Count) throw new InvalidDataException("模组资源数量改变 " + name);
            for (int i = 0; i < assets.Count; i++)
            {
                if (assets[i] is not EmbeddedResource old || check.Resources[i] is not EmbeddedResource current ||
                    old.Name != current.Name || old.Attributes != current.Attributes)
                    throw new InvalidDataException("模组资源表改变 " + name);
                using var a = old.GetResourceStream();
                using var b = current.GetResourceStream();
                if (!System.Security.Cryptography.SHA256.HashData(a).SequenceEqual(System.Security.Cryptography.SHA256.HashData(b)))
                    throw new InvalidDataException("模组资源内容改变 " + old.Name);
            }
        }
        string report = game ? "applied.tsv" : Path.ChangeExtension(name, ".tsv");
        Report(Path.Combine(output, report), selected.Values.Select(x => x.Row).ToList());
        Console.WriteLine($"已写入单机测试副本 {copy}，接入 {selected.Count}");
    }

    static string Unsupported(MethodDefinition m)
    {
        if (!m.HasBody || m.IsConstructor || m.IsAbstract || m.IsPInvokeImpl ||
            m.CallingConvention != MethodCallingConvention.Default) return "无普通托管方法体";
        if (m.HasGenericParameters || m.DeclaringType.HasGenericParameters)
            return "泛型或值类型声明";
        if (m.DeclaringType.IsValueType && (m.Module.Name != Runtime || (m.FullName != DamageStep && m.FullName != DamageStep88 && m.FullName != DamageStep154 && m.FullName != DamageStep292 && m.FullName != DamageStep369 && m.FullName != DamageStep391 && m.FullName != DamageStep510 && m.FullName != DamageStep597 && m.FullName != DamageStep621 && m.FullName != DamageStep660) ||
            m.IsStatic || !new[] { "source", "target" }.All(name => m.DeclaringType.Fields.Any(f =>
                !f.IsStatic && f.Name == name && f.FieldType.FullName == "Game.BattleRole"))))
            return "不支持此值类型或伤害结算字段已变化";
        if (!Boxable(m.ReturnType) || m.Parameters.Any(p => !Boxable(Element(p))))
            return "无法安全装箱或返回托管引用";
        if (!m.Body.Instructions.Any(i => i.OpCode == OpCodes.Ret) ||
            m.Body.Instructions.Any(i => i.OpCode == OpCodes.Tail || i.OpCode == OpCodes.Jmp))
            return "无普通返回或尾调用";
        return null;
    }

    static TypeReference Element(ParameterDefinition p) =>
        p.ParameterType is ByReferenceType value ? value.ElementType : p.ParameterType;

    static bool Boxable(TypeReference t)
    {
        if (t.ContainsGenericParameter || t.MetadataType is MetadataType.Pointer or MetadataType.ByReference
            or MetadataType.FunctionPointer or MetadataType.TypedByReference or MetadataType.Sentinel
            or MetadataType.RequiredModifier or MetadataType.OptionalModifier or MetadataType.Pinned) return false;
        var type = t.GetElementType();
        if (type.FullName is "System.Span`1" or "System.ReadOnlySpan`1" or "System.ArgIterator" or "System.RuntimeArgumentHandle") return false;
        return type is not TypeDefinition own || !own.CustomAttributes.Any(a =>
            a.AttributeType.FullName == "System.Runtime.CompilerServices.IsByRefLikeAttribute");
    }

    internal sealed class CallSites
    {
        readonly TypeReference obj, array, boolean;
        readonly GenericInstanceType callback;
        readonly FieldDefinition before, after;
        readonly MethodReference invoke;

        public CallSites(ModuleDefinition module)
        {
            var types = module.TypeSystem;
            obj = types.Object;
            array = new ArrayType(obj);
            boolean = types.Boolean;
            // 手工构建目标 mscorlib 的 Func<int,object,object[],bool>，不用主机的 System.Private.CoreLib。
            var func = new TypeReference("System", "Func`4", module, types.CoreLibrary);
            for (int i = 0; i < 4; ++i) func.GenericParameters.Add(new GenericParameter(func));
            callback = new GenericInstanceType(func);
            foreach (var arg in new[] { types.Int32, obj, array, boolean }) callback.GenericArguments.Add(arg);
            invoke = new MethodReference("Invoke", func.GenericParameters[3], callback) { HasThis = true };
            for (int i = 0; i < 3; ++i) invoke.Parameters.Add(new ParameterDefinition(func.GenericParameters[i]));
            var host = new TypeDefinition("BusCombat.Gameplay", "CallSites",
                TypeAttributes.Public | TypeAttributes.Sealed | TypeAttributes.Abstract | TypeAttributes.BeforeFieldInit, obj);
            const FieldAttributes flags = FieldAttributes.Public | FieldAttributes.Static;
            host.Fields.Add(before = new FieldDefinition("Before", flags, callback));
            host.Fields.Add(after = new FieldDefinition("After", flags, callback));
            module.Types.Add(host);
        }

        public void Attach(int token, MethodDefinition method)
        {
            var body = method.Body;
            var il = body.GetILProcessor();
            var original = body.Instructions.ToArray();
            var start = Instruction.Create(OpCodes.Nop);
            var allocate = Instruction.Create(OpCodes.Nop);
            var finished = Instruction.Create(OpCodes.Nop);
            var post = Instruction.Create(OpCodes.Nop);
            var readResult = Instruction.Create(OpCodes.Nop);
            var normalReturn = Instruction.Create(OpCodes.Nop);
            int count = method.Parameters.Count;
            TypeReference resultType = method.ReturnType;
            VariableDefinition Local(TypeReference type)
            {
                var variable = new VariableDefinition(type);
                body.Variables.Add(variable);
                return variable;
            }
            var prefix = Local(callback);
            var postfix = Local(callback);
            var values = Local(array);
            var proceed = Local(boolean);
            var snapshot = method.DeclaringType.IsValueType ? Local(obj) : null;
            var result = resultType.MetadataType == MetadataType.Void ? null : Local(resultType);

            var instructions = new List<Instruction>();
            void Emit(OpCode code) => instructions.Add(Instruction.Create(code));
            void Index(int n) => instructions.Add(Instruction.Create(OpCodes.Ldc_I4, n));
            void Load(VariableDefinition v) => instructions.Add(Instruction.Create(OpCodes.Ldloc, v));
            void Store(VariableDefinition v) => instructions.Add(Instruction.Create(OpCodes.Stloc, v));
            void Branch(OpCode code, Instruction target) => instructions.Add(Instruction.Create(code, target));
            void Typed(OpCode code, TypeReference type) => instructions.Add(Instruction.Create(code, type));
            void Default(VariableDefinition v)
            {
                instructions.Add(Instruction.Create(OpCodes.Ldloca, v));
                Typed(OpCodes.Initobj, v.VariableType);
            }
            void Box(TypeReference type)
            {
                if (type.IsValueType) Typed(OpCodes.Box, type);
                Emit(OpCodes.Stelem_Ref);
            }
            void Read(int index, TypeReference type)
            {
                Load(values); Index(index); Emit(OpCodes.Ldelem_Ref);
                Typed(type.IsValueType ? OpCodes.Unbox_Any : OpCodes.Castclass, type);
            }
            void Capture(bool initial)
            {
                foreach (var p in method.Parameters)
                {
                    bool byRef = p.ParameterType.IsByReference;
                    var type = Element(p);
                    Load(values); Index(p.Index);
                    if (initial && byRef && p.IsOut && !p.IsIn)
                    {
                        // 不读取尚未初始化的 out 存储位置。
                        var empty = Local(type);
                        Default(empty); Load(empty);
                    }
                    else
                    {
                        instructions.Add(Instruction.Create(OpCodes.Ldarg, p));
                        if (byRef) Typed(OpCodes.Ldobj, type);
                    }
                    Box(type);
                }
                if (result == null || (initial && !resultType.IsValueType)) return;
                if (initial) Default(result);
                Load(values); Index(count); Load(result); Box(resultType);
            }
            void Restore(bool refsOnly)
            {
                foreach (var p in method.Parameters)
                {
                    bool byRef = p.ParameterType.IsByReference;
                    if (byRef ? p.IsIn && !p.IsOut : refsOnly) continue;
                    if (byRef) instructions.Add(Instruction.Create(OpCodes.Ldarg, p));
                    Read(p.Index, Element(p));
                    if (byRef) Typed(OpCodes.Stobj, Element(p));
                    else instructions.Add(Instruction.Create(OpCodes.Starg, p));
                }
            }
            void Notify(VariableDefinition handler)
            {
                Load(handler); Index(token);
                if (snapshot != null) Load(snapshot);
                else Emit(method.IsStatic ? OpCodes.Ldnull : OpCodes.Ldarg_0);
                Load(values);
                instructions.Add(Instruction.Create(OpCodes.Callvirt, invoke));
            }

            // 同一次调用使用相同的委托快照。无人订阅时不分配数组，不装箱。
            instructions.Add(Instruction.Create(OpCodes.Ldsfld, before)); Store(prefix);
            instructions.Add(Instruction.Create(OpCodes.Ldsfld, after)); Store(postfix);
            Emit(OpCodes.Ldnull); Store(values);
            Load(prefix); Branch(OpCodes.Brtrue, allocate);
            Load(postfix); Branch(OpCodes.Brfalse, start);
            instructions.Add(allocate);
            Index(count + 2); Typed(OpCodes.Newarr, obj); Store(values);
            // 只读当前伤害步骤的 source 和 target。状态机的 this 是托管指针，
            // 回调用一次快照，实际 MoveNext 仍在原实例上执行，绝不把快照写回。
            if (snapshot != null)
            {
                Emit(OpCodes.Ldarg_0);
                Typed(OpCodes.Ldobj, method.DeclaringType);
                Typed(OpCodes.Box, method.DeclaringType);
                Store(snapshot);
            }
            Capture(true);
            Load(prefix); Branch(OpCodes.Brfalse, start);
            Notify(prefix); Store(proceed);
            Restore(false);
            Load(proceed); Branch(OpCodes.Brfalse, post);
            // 单独的入口标记保证按原控制流进入方法开头的 try。
            instructions.Add(start);
            foreach (var ins in instructions) il.InsertBefore(original[0], ins);
            instructions.Clear();

            // 保留原分支和异常处理边界指向的指令对象。只合并正常返回，异常照原样传播。
            foreach (var ins in original)
            {
                if (ins.OpCode == OpCodes.Ret)
                {
                    if (result == null) { ins.OpCode = OpCodes.Br; ins.Operand = finished; }
                    else
                    {
                        ins.OpCode = OpCodes.Stloc; ins.Operand = result;
                        il.InsertAfter(ins, Instruction.Create(OpCodes.Br, finished));
                    }
                }
                else if (ins.OpCode.OperandType == OperandType.ShortInlineBrTarget)
                    ins.OpCode = LongBranch(ins.OpCode.Code);
            }
            foreach (var h in body.ExceptionHandlers)
            {
                h.TryEnd ??= finished;
                h.HandlerEnd ??= finished;
            }

            instructions.Add(finished);
            Load(postfix); Branch(OpCodes.Brfalse, normalReturn);
            Capture(false);
            instructions.Add(post);
            Load(postfix); Branch(OpCodes.Brfalse, readResult);
            Notify(postfix); Emit(OpCodes.Pop);
            Restore(true);
            instructions.Add(readResult);
            if (result != null) Read(count, resultType);
            Emit(OpCodes.Ret);
            instructions.Add(normalReturn);
            if (result != null) Load(result);
            Emit(OpCodes.Ret);
            foreach (var ins in instructions) il.Append(ins);
        }

        static OpCode LongBranch(Code code) => code switch
        {
            Code.Br_S => OpCodes.Br, Code.Brtrue_S => OpCodes.Brtrue, Code.Brfalse_S => OpCodes.Brfalse,
            Code.Beq_S => OpCodes.Beq, Code.Bne_Un_S => OpCodes.Bne_Un,
            Code.Bge_S => OpCodes.Bge, Code.Bge_Un_S => OpCodes.Bge_Un,
            Code.Bgt_S => OpCodes.Bgt, Code.Bgt_Un_S => OpCodes.Bgt_Un,
            Code.Ble_S => OpCodes.Ble, Code.Ble_Un_S => OpCodes.Ble_Un,
            Code.Blt_S => OpCodes.Blt, Code.Blt_Un_S => OpCodes.Blt_Un,
            Code.Leave_S => OpCodes.Leave,
            _ => throw new InvalidDataException("未知短分支 " + code)
        };
    }
}
