// .NET 8。只读已核验的热更或 Steam 安装基线与本机业务产物。始终用 #78 的原始日志核对 22 对目标。
// 不运行任何原游戏方法，不执行转换后的指令。默认只读，离线生成另外由 Build-Transforms.ps1 启用。
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;
using System.Runtime.Loader;
using System.Security.Cryptography;
using System.Text;

internal static partial class InspectTransforms
{
    const string Hp = "RoleData+<_ChangeAttr>d__282";
    const string Hp103 = "RoleData+<_ChangeAttr>d__283";
    const string Damage = "CoreHelper+<CalculationDamage>d__478";
    const string Damage88 = "CoreHelper+<CalculationDamage>d__479";
    const string Damage154 = "CoreHelper+<CalculationDamage>d__480";
    const string Hp369 = "RoleData+<_ChangeAttr>d__286";
    const string Damage369 = "CoreHelper+<CalculationDamage>d__482";
    const string Hp292 = "RoleData+<_ChangeAttr>d__285";
    const string Damage292 = "CoreHelper+<CalculationDamage>d__481";
    const string Apply = "Game.BattleRole+<SetDamageCore>d__222";
    const string Clash = "BattleActiveBehaviorData+<DiceShowAndTriggerEffectProcess>d__118";
    const string Skills = "UICharacterSpecailSkillInfoPage+<Open>d__10";
    const string Bus = "BusCombat", Vfx = "AttackTargetVisualizer", Val = "ValennaBattle";
    const BindingFlags Flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;

    sealed record Check(string Module, string Class, string Target, string Method = "MoveNext")
    {
        internal string Callback => Module + "." + Class;
        internal string Original => Target + "." + Method;
        internal bool Matches(string line) =>
            line.StartsWith("[巴士登记] ", StringComparison.Ordinal) &&
            line.Contains(" " + Callback + ".Transpiler Transpiler -> " + Target + ".Void " + Method + "(", StringComparison.Ordinal) &&
            line.EndsWith(" NotSupportedException 当前构建未接入 Transpiler " + Original, StringComparison.Ordinal);
    }

    static readonly Check[] Known =
    {
        new(Bus, "DeferredDamageNumbers+HealthNumberWait", Hp),
        new(Bus, "NextRoundBuffs+RoundStart", "Game.BattleFightContent+<ServerEnterPhase>d__523"),
        new(Bus, "NextRoundBuffs+ShowPending", "HUDElement+<ShowRoleBuff>d__128"),
        new(Bus, "StatusDamage+DamageBeforeArmor", Damage),
        new(Vfx, "Patch_JingJi_AttackerBonus", Damage),
        new(Vfx, "HideDefaultSecretTraits", "UICharacterTraitInfoPage", "Open"),
        new(Vfx, "Patch_Moli_ReduceSanLoss", Hp),
        new(Vfx, "Patch_Moli_DodgeCounter", Clash),
        new(Vfx, "Patch_JingJi_DamageDisplay", Apply),
        new("TableCompanions", "PartnerRosterVisibility+PartnerSelectors", "UIRoleSelectPanel", "FreshCards"),
        new("TableCompanions", "PartnerRosterVisibility+PartnerSelectors", "UIInterludePanel+<FreshLibRole>d__66"),
        new(Val, "LucioAttack+BurstDamageNumber", Apply),
        new(Val, "LucioGuard+CounterBeforeDodge", Clash),
        new(Val, "LucioGuard+CounterBeforeDodge", "BattleActiveBehaviorData+<RunAfterTargetResolution>d__107"),
        new(Val, "LucioGuard+DamageDice+RollAdjustment", Damage),
        new(Val, "LucioManualDefence+BeforeTargetModifiers", Damage),
        new(Val, "LucioManualDefence+ForwardCalculatedHit", "Game.BattleRole+<OnHitCore>d__220"),
        new(Val, "ValennaBossSkillPool+ShowBossMoves", Skills),
        new(Val, "ValennaHeart+NativeSkillGrant", "BattleSkillEvent.BuffChangeOption+<Run>d__25"),
        new(Val, "ValennaReceptionWeapons+OffHandPenalty", Clash),
        new("RienPartner", "Rien+DiceHook", Damage),
        new("RienPartner", "Rien+RoofSkillMoves", Skills)
    };

    sealed class LocalInputs : AssemblyLoadContext
    {
        // 负值表示安装基线，避免和热更编号冲突。
        internal const int Steam401 = -401, Steam402 = -402;
        internal readonly int Version;
        readonly Dictionary<string,string> paths = new(StringComparer.OrdinalIgnoreCase);
        readonly string sdk = Path.GetDirectoryName(typeof(object).Assembly.Location);
        readonly string managed;
        public LocalInputs(string[] args) : base("LocalInputs")
        {
            managed = Path.GetFullPath(args[3]);
            foreach (string name in new[]{ Bus, "DuoActionSlot", Vfx, "XinEditor", "TableCompanions", "CustomBattleBg", Val, "RienPartner" })
                Add(name, Path.Combine(args[0], name + ".dll"));
            Add("BusCombat.GameEvents", args[1]);
            foreach (string name in new[]{ "Project.Scripts.Runtime", "Project.Data.Runtime", "Project.ES3.Generated", "Assembly-CSharp", "RTSLTypeModel" })
                Add(name, Path.Combine(args[2], name + ".dll.bytes"));
            string Hash(string name)
            {
                using var input = File.OpenRead(paths[name]);
                return Convert.ToHexString(SHA256.HashData(input));
            }
            Version = Hash("Project.Scripts.Runtime") switch
            {
                "9471581C177CD8884687174E8FF984AA92DB53621F0B8C3566A37451197D183C" => 78,
                "1C22A0468A179C699334C05E897F808634B050951F4956190888C8A7ABB26B0B" => 88,
                "B08161D0344139669AD8D39BB761E65D691806A6991FF7F1BFCC91A63BB3D5DC" => 103,
                "BC71E1B8F123E33F91F4A08DAB5E3BBBCABA41F85005938900400B5AD2ABF957" => 144,
                "5F85022CE5851AAEA657FDE39BD2B0FF6180E3ED39C1F27F98EEF723CA7E381B" => 149,
                "A3CE90BC5DD7EB7F117B96BD35E889C4E04D278693ADB326C42DFA523EA50B3B" => 154,
                "9B152D8A85AF6BE516EB5E10E1BFFD136405CEE50212B900DBCCBA05138F3A28" => 270,
                "CA282C94977AA4BEE8B922FA9A095C53520A911E0EC66E18AECDF994DAD655BF" => 292,
                "CC8C91208DAA1EA19BD3CCB9C5B532DFA7869CEFA2A2C23149DDB867AD885ECA" => 369,
                "304C89809455D80F88113802AF2AC424043C4869C35009055509B22E5BCEAE32" => 391,
                "0AFF9BCBA33B17F3D315FB43957149B9561AA516A2F8C77C5452090CCEB3326F" => 400,
                "57643E9B08C9F3BECCE3B38C6A40706797393BEAD84C4559A1E5019D012662F4" => 510,
                "CC7BBB0908E864E7B620085C0F1C1A89674DFFF9BF0C284D6C9A4ABF6115E5C3" => 597,
                "750CABF48233737B06F91C394A1B570A2EDEDEAF1AEB0F08421FC16224472C59" => 621,
                "49447835A0885E16800B9947A409747750078F1E304584BD12DC39783B22FB28" => 660,
                "9649E6DF409A1859918DE3C8913CB107EA2D80ACAB2B5C4700B1DEB5F488781D" => 526,
                "41152DEC7284983953061D33709A5AA36DF831ED441CC12ECBB9E41B7DCF412E" => Steam401,
                "4021EA47EFB12B1AB92BC3C56730B9D48C1D1B014904B40AB7958CCF2C4A2D5D" => Steam402,
                _ => throw new InvalidDataException("不是核对过的 #78、#88、#103、#144、#149、#154、#270、#292、#369、#391、#400、#510、#526、#597、#621、#660 或 4.0.1 / 4.0.2 安装基线，停止复核")
            };
            void Verify(string name, string hash78, string hash88, string hash103, string hash144, string hash149, string hash154, string hash270, string hash292, string hash369, string hash391, string hash400, string hash401, string hash402, string hash510, string hash526, string hash597, string hash621, string hash660)
            {
                if (Hash(name) != (Version switch { 78 => hash78, 88 => hash88, 103 => hash103, 144 => hash144, 149 => hash149, 154 => hash154, 270 => hash270, 292 => hash292, 369 => hash369, 391 => hash391, 400 => hash400, Steam401 => hash401, Steam402 => hash402, 510 => hash510, 526 => hash526, 597 => hash597, 621 => hash621, 660 => hash660, _ => throw new InvalidDataException() }))
                    throw new InvalidDataException($"#{Version} 引用不符，拒绝混用 {name}");
            }
            Verify("Assembly-CSharp", "2AE31DF884947F3CE8E26E7C5E724FEED6F9AD02D69609173209602DE5EA43DE",
                "8AFC2F864D4E88C4291A1AD2488BF9ABBBEDBF5B455A3BC0EB88F65964F8A110",
                "37EBB13E673B9360E7CB2820E5459F8407A0C4DEAAD020B7E09717E7A62BDE46",
                "ED0B4C574A2CBCBFF527781595762AF77A8A196FA169BD3DA039ED605F655ECC",
                "955903F4898AAE573CFF5B30137329FC16038A06230BF023D4ACD166BC87C052",
                "158D44B05D042142991EFE79D64C68B4572B33B8F1954FAC81A212D60F63AECA",
                "5FD7DDA811B4AE0041BA14E800E7925A011D49D8530406EA42DBB794FE664C49",
                "FAB805CCC604A6DB59D1C7BDA7E6C898120DA74ADF712CD1503C48166B1A8C3F",
                "2A44084FF213AB14E43D73B248FF526A19C5A98F4965A4237CBE8996BA7A830A",
                "90686D4B3FF3FE804F1EEB275DF6DCE274270206DA20530F159F0C8EBA022FF3",
                "6199B744D965681782F2AD3B26A97A1393F74AD207EF1115CFD62C3DCE29C048",
                "8FBF6044E7D5B0DB333B1B5238FD658DB9D4109362917790C0F69981F1CD710B",
                "C9690D1513D16C078EE16D6BE4AF8B306DA2683CE190A6F7A21FE406A06AFB3D",
                "ED735E5B90A069EB590ABF2F486781542DE960866A3FDCFE57816B86746F40DD",
                "D1841C4A1CE1E413DE906F7C6F080D5661E20FF259CB3BAABE6EFD3A46DCF0C0",
                "2393019715981F7D39B7F74780593E68829808CC797F9945760FDA8715AF4C4E",
                "D85CE8E3EB2B88EEACA5C2F54B164468076D06B787AE60F1D30B3F7EB3634BBD",
                "1AC357E7CFDFFC1B1283B9958042DDD50254A82FFFDAE7A7B2A58C68B78A79F8");
            Verify("Project.Data.Runtime", "ADDE1CFFCF970E4A58BCFEE95C40D44347114089F9E138335AD3EA1ABEDB12D2",
                "EE2337D4552B156927A23C1C1D12CAC1EC0BB46D205036A17E1A8EED67A9DB68",
                "D075AD1E3F9356084A6774427E9AD2621E3476860C7138680B73A9738E3045A8",
                "6479C6EF02982BC3E9953BA7620692CB87AA8BD7D36E80AAB7B4BFD5636AD119",
                "A0AC301FCC04C2F7077F2498BD1CF8C81B6108E6BC00EC8954A234C0D6C97DCA",
                "F8E82DF0ACF65DD08F9D249E4A8495B1381816DE80E28B67FC130AC809F462C1",
                "45584BF7F1E6D39D780B5D3891849E4944E842998D60A11647D2C555746BCD1F",
                "45584BF7F1E6D39D780B5D3891849E4944E842998D60A11647D2C555746BCD1F",
                "45584BF7F1E6D39D780B5D3891849E4944E842998D60A11647D2C555746BCD1F",
                "45584BF7F1E6D39D780B5D3891849E4944E842998D60A11647D2C555746BCD1F",
                "35C65822E92DF7CC1B031F24AA492C4BB18D97A2ED755293ABBFE8F7C264348E",
                "B3BC2AE20CBD0735D3BDCB481BB0F7AA24DE2EAC1EA078ADC86885F341D9F988",
                "9640331C734145F938D467DAF297907CB3EE99AA34FB6C5E0A3B698A3946EB41",
                "35C65822E92DF7CC1B031F24AA492C4BB18D97A2ED755293ABBFE8F7C264348E",
                "35C65822E92DF7CC1B031F24AA492C4BB18D97A2ED755293ABBFE8F7C264348E",
                "35C65822E92DF7CC1B031F24AA492C4BB18D97A2ED755293ABBFE8F7C264348E",
                "35C65822E92DF7CC1B031F24AA492C4BB18D97A2ED755293ABBFE8F7C264348E",
                "35C65822E92DF7CC1B031F24AA492C4BB18D97A2ED755293ABBFE8F7C264348E");
            Verify("Project.ES3.Generated", "A47D32DC463137921FB78B14B10557026720EF4DF45415B9F40D9EF08FE29679",
                "3B2496D3881C5299707959C901501887D8D68F48B5FA78B202AD330581221237",
                "DB9636A2E81B360F169EDFB30908B346CDA1DD8BA5FA3F81B88D6C6C83A077C8",
                "285C9196E82E166F4738718D144B65E114663C0FD620ACFC3373E553B5099FBB",
                "F793B3F2724125FCFA2D3167702E635207BD94E0450E5B5B0E73C8E108EF07F9",
                "1928E8010AF7654E17F228A8FEAEFE0AA1DD3EA36E0703A1059B35487E73443D",
                "34603744DCDBDFC7417F8F9DB4908CD3CD7D60D0DDA7BF733C786828F6D30D7B",
                "2F523146387E1C34484CEB3F691AAA2A3588BAC1A8298E459AF2BD5093B4FAE7",
                "4F47DF3DDE12B3BB3C667A036B1988F07CBB1113077BFD5EEA8DD3AC1B455AA4",
                "E6EEA34BC6B550CED903E393EB6F84F7C0A7E79966ABF36E27B6B4A0C010DCF0",
                "9C7025424129E77632014E2CAB51A4CEDD54275F24BB27BB21DC9A3B9B9899D8",
                "99C3E087563AD352461867A8B3156470329FFA3FA797311FF5673994DE9DF0AF",
                "DA8F3A2EFD819FF97E30947C88BFDBA4208C59D2A4DEFBDD069D0EAB42C9A800",
                "231C3A1A02D0967DB8128F040AD9916ECBF23CB51220D158BCFE5848D2B0AD25",
                "AA35F85120EF41C56B868F4F8A66611EE9F77E7510007386417005F20490BCDE",
                "AAB0241341D224D4556C69E14FC4F8D02A6241522DEB80993FB55F1C37DC250F",
                "4B424B5992F3F9100DC914E25DEA76714B62D62055EF888124AD3B08FDED7E83",
                "1DE983B43714C159E6C903E5D3822617BB98E3BBB677A2AD9880C49C4FA9166A");
            if (Hash("RTSLTypeModel") != "649B835E5F6AA7993A0C0820E4B23E5D905D26BE854B664E2D958D1BDD9FE6F0")
                throw new InvalidDataException($"#{Version} RTSLTypeModel 不符");
            if (Version is 270 or 292 or 369 or 391 or 400 or 510 or 526 or 597 or 621 or 660)
            {
                foreach (var name in new[] { "Project.ModPatcher.Runtime", "Mono.Cecil" })
                    Add(name, Path.Combine(args[2], name + ".dll.bytes"));
                if (Hash("Project.ModPatcher.Runtime") != (Version is 400 or 510 or 526 or 597 or 621 or 660
                        ? "D5D0F938102FDAA6FA9E7D0723FB6BC70661E1C3074109FE7061D4F01337B128"
                        : Version is 369 or 391
                        ? "CB9E3AEAA310EF3D16C97CE8961CE8B93D5E7BE58567E45781DDD698F70FF5C1"
                        : "77889971B9C1A1AF9DFD097F6FD63F23871FBCED2D0CCCEAB798095D93D38DA0") ||
                    Hash("Mono.Cecil") != "C07648367D29E366B89588AA743CF7606F00EBADDCD4717A449B0D9CE3EC3385")
                    throw new InvalidDataException($"#{Version} 补丁库与游戏代码不匹配");
            }
        }
        void Add(string name, string file)
        {
            file = Path.GetFullPath(file);
            if (AssemblyName.GetAssemblyName(file).Name != name) throw new InvalidDataException(file);
            paths.Add(name, file);
        }
        internal Assembly Read(string name) => LoadFromAssemblyName(new AssemblyName(name));
        protected override IntPtr LoadUnmanagedDll(string name) => throw new DllNotFoundException("拒绝加载本机库 " + name);
        protected override Assembly Load(AssemblyName request)
        {
            string name = request.Name;
            if (string.IsNullOrWhiteSpace(name) || name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
                throw new FileNotFoundException("无效的程序集名称");
            if (paths.TryGetValue(name, out string path)) return LoadFromAssemblyPath(path);
            if (File.Exists(Path.Combine(sdk, name + ".dll")))
            {
                var framework = Default.LoadFromAssemblyName(new AssemblyName(name));
                if (!string.Equals(Path.GetDirectoryName(framework.Location), sdk, StringComparison.OrdinalIgnoreCase))
                    throw new FileLoadException("标准库路径不符 " + name);
                return framework;
            }
            path = Path.Combine(managed, name + ".dll");
            if (!File.Exists(path) || (File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0)
                throw new FileNotFoundException("缺少受限目录内的引用 " + name);
            return LoadFromAssemblyPath(path);
        }
    }

    static ILGenerator Scratch(MethodBase method)
    {
        // 仅提供 DeclareLocal，原有局部变量排在前面。没有委托或 Invoke。
        var generator = new DynamicMethod("LocalSlots", typeof(void), Type.EmptyTypes).GetILGenerator();
        foreach (var local in method.GetMethodBody().LocalVariables)
            generator.DeclareLocal(local.LocalType, local.IsPinned);
        return generator;
    }

    sealed partial class Reader
    {
        internal readonly Check[] Checks;
        readonly LocalInputs context;
        readonly Assembly game;
        readonly MethodInfo read;
        readonly Type instructions;
        readonly FieldInfo opcode, operand, labels, blocks, clause, kind;

        internal Reader(LocalInputs context)
        {
            this.context = context;
            game = context.Read("Project.Scripts.Runtime");
            string AsyncState(string type, string method, Type parameter)
            {
                var entry = game.GetType(type, true).GetMethod(method, Flags | BindingFlags.Instance,
                    null, new[] { parameter }, null);
                return entry?.GetCustomAttribute<AsyncStateMachineAttribute>()?.StateMachineType.FullName
                    ?? throw new MissingMethodException(type, method);
            }
            // 保留 #78 日志的原名，按当前库中精确重载的异步状态机定位回合与结算。
            Checks = Known.Select(c => c.Target switch
            {
                Damage when context.Version == 660 => c with { Target = "CoreHelper+<CalculationDamage>d__491" },
                Damage when context.Version == 621 => c with { Target = "CoreHelper+<CalculationDamage>d__490" },
                Damage when context.Version == 597 => c with { Target = "CoreHelper+<CalculationDamage>d__489" },
                Hp when context.Version is 597 or 621 or 660 => c with { Target = "RoleData+<_ChangeAttr>d__298" },
                Clash when context.Version is 597 or 621 or 660 => c with { Target = "BattleActiveBehaviorData+<DiceShowAndTriggerEffectProcess>d__125" },
                "BattleActiveBehaviorData+<RunAfterTargetResolution>d__107" when context.Version is 597 or 621 or 660 =>
                    c with { Target = "BattleActiveBehaviorData+<RunAfterTargetResolution>d__113" },
                Damage when context.Version is 510 or 526 => c with { Target = "CoreHelper+<CalculationDamage>d__485" },
                Hp when context.Version is 510 or 526 => c with { Target = "RoleData+<_ChangeAttr>d__296" },
                Damage when context.Version is 391 or 400 or LocalInputs.Steam402 => c with { Target = "CoreHelper+<CalculationDamage>d__483" },
                Damage when context.Version == 369 => c with { Target = Damage369 },
                Hp when context.Version is 400 or LocalInputs.Steam402 => c with { Target = "RoleData+<_ChangeAttr>d__295" },
                Clash when context.Version is 400 or 510 or 526 or LocalInputs.Steam402 => c with { Target = "BattleActiveBehaviorData+<DiceShowAndTriggerEffectProcess>d__123" },
                "BattleActiveBehaviorData+<RunAfterTargetResolution>d__107" when context.Version is 400 or 510 or 526 or LocalInputs.Steam402 =>
                    c with { Target = "BattleActiveBehaviorData+<RunAfterTargetResolution>d__111" },
                Hp when context.Version is 369 or 391 => c with { Target = Hp369 },
                Clash when context.Version is 369 or 391 => c with { Target = "BattleActiveBehaviorData+<DiceShowAndTriggerEffectProcess>d__120" },
                "BattleActiveBehaviorData+<RunAfterTargetResolution>d__107" when context.Version is 369 or 391 =>
                    c with { Target = "BattleActiveBehaviorData+<RunAfterTargetResolution>d__108" },
                Damage when context.Version == 292 => c with { Target = Damage292 },
                Hp when context.Version == 292 => c with { Target = Hp292 },
                Damage when context.Version is 154 or 270 => c with { Target = Damage154 },
                Damage when context.Version is 88 or 103 or 144 or 149 or LocalInputs.Steam401 => c with { Target = Damage88 },
                Hp when context.Version is 103 or 144 or 149 or 154 or 270 or LocalInputs.Steam401 => c with { Target = Hp103 },
                _ when context.Version is 292 or 369 or 391 or 400 or 510 or 526 or 597 or 621 or 660 or LocalInputs.Steam402 && c.Class == "NextRoundBuffs+ShowPending" =>
                    c with { Target = AsyncState("HUDElement", "ShowRoleBuff", game.GetType("Game.BattleRole", true)) },
                _ when context.Version is 154 or 270 or 292 or 369 or 391 or 400 or 510 or 526 or 597 or 621 or 660 or LocalInputs.Steam402 && c.Class == "NextRoundBuffs+RoundStart" =>
                    c with { Target = AsyncState("Game.BattleFightContent", "ServerEnterPhase", game.GetType("Game.EFightPhase", true)) },
                _ => c
            }).ToArray();
            // 结算生成和展示独立于 #78 的历史日志，跟随当前版本的两个异步状态机。
            if (context.Version is 154 or 270 or 292 or 369 or 391 or 400 or 510 or 526 or 597 or 621 or 660 or LocalInputs.Steam402)
            {
                Checks = Checks.Append(new Check(Bus, "SettlementMythicals",
                    AsyncState("UIModuleClearPanel", "RenderDetailedInformation", typeof(bool))))
                    .Append(new Check(Bus, "SettlementItemTags",
                    AsyncState("GameRecordManager", "GenerateClearData", typeof(string)))).ToArray();
            }
            var bridge = context.Read("BusCombat.GameEvents");
            read = bridge.GetType("HarmonyLib.PatchProcessor", true).GetMethod("GetOriginalInstructions", Flags | BindingFlags.Static);
            var item = bridge.GetType("HarmonyLib.CodeInstruction", true);
            instructions = typeof(IEnumerable<>).MakeGenericType(item);
            opcode = item.GetField("opcode");
            operand = item.GetField("operand");
            labels = item.GetField("labels");
            blocks = item.GetField("blocks");
            var boundary = bridge.GetType("HarmonyLib.ExceptionBoundary", true);
            clause = boundary.GetField("Clause");
            kind = boundary.GetField("Kind");
        }

        static string Describe(object value) => value switch
        {
            null => "",
            string text => "str#" + Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text)))[..16],
            MemberInfo member => member.DeclaringType?.FullName + "::" + member + "#" + member.MetadataToken.ToString("x8"),
            int[] targets => string.Join(",", targets),
            byte[] signature => Convert.ToHexString(signature),
            LocalVariableInfo slot => "local " + slot.LocalIndex + " " + slot.LocalType,
            _ => Convert.ToString(value, CultureInfo.InvariantCulture)
        };

        string Snapshot(object item)
        {
            var op = (OpCode)opcode.GetValue(item);
            object value = operand.GetValue(item);
            if (value == null && op.OperandType != OperandType.InlineNone)
                throw new InvalidDataException("操作数为空 " + op.Name);
            string s = op.Name + " " + Describe(value);
            foreach (int label in (IEnumerable)labels.GetValue(item)) s += " @" + label;
            foreach (object edge in (IEnumerable)blocks.GetValue(item))
            {
                var part = (ExceptionHandlingClause)clause.GetValue(edge);
                s += " " + kind.GetValue(edge) + ":" + part.TryOffset + ":" + part.HandlerOffset;
            }
            return s.TrimEnd();
        }

        MethodInfo Target(Check check)
        {
            var owner = game.GetType(check.Target, true);
            Type[] signature = check.Method == "Open"
                ? new[]{ game.GetType("RoleData", true), game.GetType("RoleLibraryData", true) }
                : Type.EmptyTypes;
            return owner.GetMethod(check.Method, Flags | BindingFlags.Instance, null, signature, null)
                ?? throw new MissingMethodException(check.Original);
        }

        IEnumerable Transform(Check check, MethodInfo original, IEnumerable data)
        {
            var callback = context.Read(check.Module).GetType(check.Callback, true)
                .GetMethod("Transpiler", Flags | BindingFlags.Static) ?? throw new MissingMethodException(check.Callback);
            if (!instructions.IsAssignableFrom(callback.ReturnType))
                throw new InvalidDataException("返回类型不是指令集合");
            object Argument(ParameterInfo p)
            {
                if (p.ParameterType == instructions) return data;
                if (p.ParameterType == typeof(MethodBase)) return original;
                if (p.ParameterType == typeof(ILGenerator)) return Scratch(original);
                throw new NotSupportedException("未知转换参数 " + p.ParameterType);
            }
            return (IEnumerable)callback.Invoke(null, callback.GetParameters().Select(Argument).ToArray());
        }

        internal (string[] Before, string[] After) Inspect(Check check)
        {
            var original = Target(check);
            var data = (IEnumerable)read.Invoke(null, new object[]{ original });
            // 有些转换原地替换指令，必须在调用和枚举前保存不可变快照。
            var before = data.Cast<object>().Select(Snapshot).ToArray();
            var result = Transform(check, original, data);
            var after = result.Cast<object>().Select(Snapshot).ToArray();
            return (before, after);
        }
    }

    // 编辑距离按逐条插入、删除计。等长换调用也会留下差异。
    static List<string> Diff(string[] a, string[] b)
    {
        int limit = Math.Min(a.Length + b.Length, 1024), mid = limit + 1;
        int[] furthest = new int[mid * 2 + 1];
        var trace = new List<int[]>();
        for (int d = 0; d <= limit; d++)
        {
            trace.Add((int[])furthest.Clone());
            for (int k = -d; k <= d; k += 2)
            {
                int p = mid + k;
                int x = k == -d || (k != d && furthest[p - 1] < furthest[p + 1]) ? furthest[p + 1] : furthest[p - 1] + 1;
                int y = x - k;
                while (x < a.Length && y < b.Length && a[x] == b[y]) { x++; y++; }
                furthest[p] = x;
                if (x != a.Length || y != b.Length) continue;
                var edits = new List<string>();
                for (int t = d; t > 0; t--)
                {
                    var previous = trace[t];
                    int delta = x - y;
                    int j = mid + delta;
                    bool inserted = delta == -t || (delta != t && previous[j - 1] < previous[j + 1]);
                    int prevK = delta + (inserted ? 1 : -1);
                    int px = previous[mid + prevK], py = px - prevK;
                    if (inserted) edits.Add("+" + py + " " + b[py]);
                    else edits.Add("-" + px + " " + a[px]);
                    x = px;
                    y = py;
                }
                edits.Reverse();
                return edits;
            }
        }
        throw new InvalidDataException("变化超过 1024 条，需单独复查");
    }

    static int Main(string[] args)
    {
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
        Console.OutputEncoding = new UTF8Encoding(false);
        try
        {
#if CECIL_TRANSFORMS
            if (args.Length is not (5 or 6)) throw new ArgumentException("业务目录 BusCombat.GameEvents.dll 已核对的代码目录 Managed Transforms-78.txt [新输出目录]");
#else
            if (args.Length != 5) throw new ArgumentException("业务目录 BusCombat.GameEvents.dll 已核对的代码目录 Managed Transforms-78.txt");
#endif
            var lines = File.ReadLines(args[4], Encoding.UTF8)
                .Where(s => s.StartsWith("[巴士登记] ", StringComparison.Ordinal) &&
                    s.Contains(" 当前构建未接入 Transpiler ", StringComparison.Ordinal)).ToArray();
            if (lines.Length != Known.Length || Known.Any(item => lines.Count(item.Matches) != 1))
                throw new InvalidDataException("日志与已核定的 22 对目标不符，未运行任何转换");
            var reader = new Reader(new LocalInputs(args));
#if CECIL_TRANSFORMS
            if (args.Length == 6) return reader.Export(args);
#endif
            int changed = 0, unchanged = 0, errors = 0;
            foreach (var check in reader.Checks)
            {
                try
                {
                    var result = reader.Inspect(check);
                    var edits = Diff(result.Before, result.After);
                    if (edits.Count == 0) unchanged++;
                    else changed++;
                    Console.WriteLine($"{(edits.Count == 0 ? "SAME" : "DIFF")}\t{check.Callback}\t{check.Original}\t{result.Before.Length}\t{result.After.Length}\t{edits.Count}");
                    foreach (var edit in edits) Console.WriteLine("  " + edit);
                }
                catch (Exception ex)
                {
                    errors++;
                    Console.WriteLine($"ERROR\t{check.Callback}\t{check.Original}\t{ex.GetBaseException()}");
                }
            }
            Console.WriteLine($"TOTAL\t{reader.Checks.Length}\tchanged={changed}\tunchanged={unchanged}\terrors={errors}");
            return errors > 0 ? 2 : unchanged > 0 ? 1 : 0;
        }
        catch (Exception ex) { Console.Error.WriteLine(ex); return 3; }
    }
}
