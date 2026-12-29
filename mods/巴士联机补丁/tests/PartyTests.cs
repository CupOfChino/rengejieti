using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using BusCoop;
using Game;
using Game.SkillData;
using MOD;
using ProjectX.Modding;
using UnityEngine;

public static partial class Scenarios
{
    static void PartyTests()
    {
        int carry = 0, other = 0;
        Test(Combat.HuntDamage(4, true, ref carry) == 4 && Combat.HuntDamage(1, true, ref other) == 1 &&
            Combat.HuntDamage(1, true, ref carry) == 2 && Combat.HuntDamage(10, false, ref other) == 10,
            "狩猎增幅只在活标生效，每次攻击独立累计余数");
        var flags = PartyCards.Enabled(_ => true);
        Test(flags == (Cast)31 && PartyCards.Enabled(name => name != "BusCombat") == 0, "所需表包与可选角色");
        var all = new Schema(Array.Empty<Rule>(), (byte)flags);
        var none = new Schema(Array.Empty<Rule>());
        Reject(() => all.Parse(none.Capture("unused")), "缺角色包不能确认同一轮握手");
        foreach (Fighter kind in new[] { Fighter.Rien, Fighter.Valenna, Fighter.Lucio })
        {
            var cards = new PartyCards(kind, false, new System.Random(792));
            var draws = new List<int>();
            for (int round = 1; round <= 3; round++)
            {
                cards.Begin(round, false, 0);
                for (int i = 0; i < 3; i++)
                {
                    int id = cards.Card(i);
                    Test(id > 0 && cards.Select(i, id) && cards.Spend(id) == i, "按槽消耗");
                    draws.Add(id);
                }
            }
            int Tier(int id) => kind == Fighter.Rien ? (id - 886121) / 3 : kind == Fighter.Valenna ?
                Array.IndexOf(PartyCards.Master, id) / 2 : id == 885301 ? 0 : id == 885304 ? 2 : 1;
            Test(draws.GroupBy(Tier).OrderBy(g => g.Key).Select(g => g.Count()).SequenceEqual(new[] { 4, 3, 2 }), "九张牌池分档");
        }
        var duplicate = Enumerable.Range(0, 100).Select(seed =>
        {
            var c = new PartyCards(Fighter.Lucio, false, new System.Random(seed));
            c.Begin(1, false, 0); return c;
        }).First(c => c.Card(0) == c.Card(2));
        int keep = duplicate.Card(1), same = duplicate.Card(0);
        Test(duplicate.Select(2, same) && duplicate.Card(2) == same && !duplicate.Select(0, 886121), "选牌及拒绝错误牌位");
        Test(duplicate.Spend(same) == 2 && duplicate.Card(0) == same && duplicate.Card(2) == 0, "同名牌各自消费");
        duplicate.Begin(1, false, 0);
        Test(duplicate.Card(2) == 0, "同轮重复刷新不补");
        duplicate.Begin(2, false, 0);
        Test(duplicate.Card(0) == same && duplicate.Card(1) == keep && duplicate.Card(2) != 0, "只补用过的牌");
        var full = new PartyCards(Fighter.Rien, true, new System.Random(1));
        full.Begin(1, false, 886132);
        Test(full.Count == 9 && full.Card(9) == 886132 && (full.Marked & 512) != 0, "骰子全牌与大招标记");
        var converted = new PartyCards(Fighter.Valenna, false, new System.Random(4));
        converted.Begin(1, false, 0);
        var original = Enumerable.Range(0, 3).Select(converted.Card).ToArray();
        converted.Begin(2, true, 0);
        int replaced = Enumerable.Range(0, 3).Single(i => converted.Card(i) == PartyCards.Execute);
        Test(Array.IndexOf(PartyCards.Master, original[replaced]) / 2 ==
            original.Min(id => Array.IndexOf(PartyCards.Master, id) / 2), "只转换最低档");
        converted.Begin(3, false, 0);
        Test(original.SequenceEqual(Enumerable.Range(0, 3).Select(converted.Card)), "未出的处置失标后还原");

        var db = Singleton<ResManager>.Instance.Items;
        foreach (int id in PartyCards.Skills(flags).Concat(new[] { 886153, 886154, 886156, 886163, 886164, 886165,
            886166, 886167, 886168, 886169, 97264010, 97264016, 97264019, 885139, 97264001, 104,
            885135, 885136, 885137, 885138, 885151, 885152, 885153, 885331, 885332, 885334, 97264002,
            97264003, 97264004, 97264006, 97264007, 101, 128, 103, 885158, 885159, 885160,
            886151, 886152, 886157, 97264013, 97264017 }))
            db[id] = new BuffTableData { Id = id, OverlayType = id == 885139 ? EBuffOverlyingType.None : EBuffOverlyingType.OverlyLayer };
        for (int i = 886130; i <= 886132; i++) db[i].TargetSelectDatas[0].TargetType = 3;
        all.CheckPlan = plan => Combat.Validate(plan, _ => {}, false, false, flags);
        var proposals = roles.ToDictionary(k => k, k => all.Capture(k));
        db[885301].NeedDamage = true;
        Reject(() => new BattlePlan(all, BattlePlan.Pack(proposals)), "表改为原生伤害不重复结算");
        db[885301].NeedDamage = false;
        db[885301].EffectList.Add(new TestEffect { EffectOption = new() { 7 } });
        Reject(() => new BattlePlan(all, BattlePlan.Pack(proposals)), "原表另带效果时拒绝重复结算");
        db[885301].EffectList.Clear();
        PartyLoop(all, flags);
    }

    static void PartyLoop(Schema rules, Cast flags)
    {
        const string battle = "private-party";
        var ctx = new ModContext();
        var e = new Entry();
        CoreHelper.IsInNetworkWorld = true;
        CoreHelper.BattleRecords.Clear();
        CoreHelper.Fights.Clear();
        RuntimeModLoader.LoadedMods.Clear();
        foreach (string name in new[] { "BusCombat", "RienPartner", "ValennaBattle", "RienInvestigator", "ValennaInvestigator", "LucioInvestigator" })
            RuntimeModLoader.LoadedMods.Add(new Loaded { Id = "cupofchino." + name });
        MultiplayerNetworkManager.Instance = new MultiplayerNetworkManager();
        var f = new BattleFightContent { Key = battle, CurrentPhase = EFightPhase.ActionStage };
        CoreHelper.Fights.Add(battle, f);
        CoreHelper.BattleRecords.Add(battle, new GameBattleRecord { RecordKey = battle, Players = roles.ToList() });
        var victim = new BattleRole { Key = "enemy", BattleRecordKey = battle, IsAlly = false };
        var immune = new BattleRole { Key = "immune", BattleRecordKey = battle, IsAlly = false, Immune = true };
        f.CurWaveEnemies.Add(victim);
        f.CurWaveEnemies.Add(immune);
        BattleRole Add(string key, string owner, int id, params int[] traits)
        {
            BattleRole a = id == 0 ? new HeroRoleData() : new PartnerRoleData();
            a.ConfigId = id; a.Key = key; a.Controller = owner; a.BattleRecordKey = battle;
            a.Traits = traits.Select(t => new Trait { Id = t, IsInitGet = true }).ToList();
            f.Allies.Add(a);
            return a;
        }
        var master = Add("alice", "alice", 0, 885141, 885156, 885143);
        master.Custom_RoleModelName = "valenna_investigator_v1";
        master.Custom_ProfessionId = 886512;
        var index = Add("ben", "ben", 0, 886141, 886149);
        index.Custom_ProfessionId = 886502;
        index.Custom_ModelReference = new TestRef { Key = "rien_investigator_v1" };
        var boy = Add("coco", "coco", 0, 885321, 885325);
        boy.Custom_ProfessionId = 886522;
        boy.Custom_RoleModelName = "lucio_investigator_v1";
        var masters = new[] { master, Add("v1", "alice", 885101, 885141, 885143), Add("v2", "coco", 885101, 885141, 885143) };
        var liens = new[] { index, Add("r1", "ben", 886101), Add("r2", "coco", 886101) };
        var boys = new[] { boy, Add("l1", "alice", 885300, 885325), Add("l2", "ben", 885300, 885325) };
        var normal = Add("extra", "alice", 0, 885141);
        normal.ConfigId = 885101;
        Test(Combat.Identify(normal, flags) == Fighter.None && Combat.Identify(index, flags) == Fighter.Rien, "编号或姓名不能单独转职");
        Test(Combat.Identify(master, flags & ~Cast.ValennaModel) == Fighter.None, "缺模型不转职");
        boy.Traits[1].IsInitGet = false;
        Test(Combat.Identify(boy, flags) == Fighter.None, "临时特质不能冒充建卡");
        boy.Traits[1].IsInitGet = true;
        index.Custom_RoleModelName = "other";
        Test(Combat.Identify(index, flags) == Fighter.None, "明确模型名优先于旧引用");
        index.Custom_RoleModelName = null;
        var peers = new Dictionary<ulong,Replica>();
        foreach (int i in new[] { 1, 2 })
        {
            ulong id = i == 1 ? 3UL : 7UL;
            peers[id] = new Replica(battle, roles[i], roles, rules, () => rules.Capture(null),
                p => ctx.In(id, p.Encode()), _ => {});
        }
        ctx.Out = (to, bytes) => peers[to].Receive(0, Packet.Decode(bytes), Time.realtimeSinceStartup);
        void Wait(int steps = 3)
        {
            for (int i = 0; i < steps; i++) { Time.realtimeSinceStartup += .3f; ctx.Tick(); ctx.Late?.Invoke(); }
        }
        View ViewOf(string key) => key == "alice" ? Sync.Local(battle) : peers[key == "ben" ? 3UL : 7UL].Current;
        int[] Cards(BattleRole actor)
        {
            int[] values = ViewOf(actor.Controller).Personal(PartyCards.Hand);
            int first = PartyCards.Find(values, f.Round, PartyCards.Token(actor.Key));
            if (first < 0) throw new Exception("缺少本轮手牌 " + actor.Key + " " + string.Join("/", ctx.Log));
            return values.Skip(first + 3).Take(10).ToArray();
        }
        e.OnLoad(ctx);
        Wait(1);
        var panel = new UIBattlePanel();
        panel.Trans_SkillSelect.activeInHierarchy = true;
        var early = new List<SkillInfoElementData> { new SkillInfoElementData { RoleKey = master.Key } };
        ModHooks.Fire("_SetSkillSelectButtonElement", panel, new object[] { early, EBattleActionType.Attack }).GetAwaiter().GetResult();
        Wait(10);
        Test(panel.Refreshes == 1 && early.Count == 1, "首轮握手晚到只补建一次已经打开的菜单");
        var host = ViewOf("alice");
        Test(host != null && f.Allies.All(a => a == normal || a.Skills.Count > 0), "三人入场登记 " + string.Join("/",ctx.Log));
        Test(normal.Skills.Count == 0 && f.Allies.Where(a => a != normal).All(a => Cards(a).Count(c => c != 0) == 3), "三组同队角色各自三张");
        Test(PartyCards.Find(host.Personal(4), 1, PartyCards.Token(index.Key)) < 0 &&
            PartyCards.Find(ViewOf("ben").Personal(4), 1, PartyCards.Token(master.Key)) < 0, "看不到别人的牌");
        Test(f.CurWaveEnemies.Count(t => t.GetBuff(886153) != null) == 1 &&
            victim.GetBuff(885139) != null && immune.GetBuff(885139) == null, "全队各一个目标与狩猎免疫");
        Test(masters.All(a => Cards(a).Count(c => c == 885129) == 1), "三名师傅同一猎物");
        var menu = master.BattleSkills.Where(s => s.Id is not (885151 or 885152)).Select(skill => new SkillInfoElementData { RoleKey = master.Key,
            SkillSourceKey = skill.SourceKey, Targets = f.CurWaveEnemies }).ToList();
        ModHooks.Fire("_SetSkillSelectButtonElement", null, new object[] { menu, EBattleActionType.Attack }).GetAwaiter().GetResult();
        Test(menu.Count == 3 && menu.Single(r => r.Skill.Id == 885129).Targets.Single() == victim &&
            f.CurWaveEnemies.Count == 2, "原菜单只改本地三张，处置只允许猎物");
        var button = new BattleSkillSelectElement { RoleKey = master.Key, SkillData = menu[0].Skill };
        ModHooks.Fire("SetSkillElement", button, new object[] { EBattleActionType.Attack, menu[0] }).GetAwaiter().GetResult();
        ModHooks.Fire("_OnClickBattleSkillSelectElement", null, new object[] { button }).GetAwaiter().GetResult();
        Wait();
        Test(Cards(master).Count(c => c != 0) == 3, "选了又撤不消费");
        BattleActiveBehaviorData Attack(BattleRole actor, int id, BattleRole target) =>
            new() { Self = actor, ActionType = EBattleActionType.Attack, TargetsKey = new() { target.Key },
                BattleSkillData = new BattleSkillData { Id = id, RoleKey = actor.Key, SourceKey = actor.Key + "." + id } };
        void Start(BattleActiveBehaviorData a) => a.Fire(EBattleSkillTrigger.ActionStart).GetAwaiter().GetResult();
        void End(BattleActiveBehaviorData a) => a.Fire(EBattleSkillTrigger.ActionEnd).GetAwaiter().GetResult();
        void Hit(BattleActiveBehaviorData a) => a.Check(EDiceResult.Success).GetAwaiter().GetResult();
        var first = Attack(master, 885129, victim);
        var second = Attack(masters[1], 885129, victim);
        var third = Attack(masters[2], 885129, victim);
        var reserve = boys.Select(a => Cards(a)).ToArray();
        var plans = boys.Select(a => a.CurrentBehaviourData = Attack(a, Cards(a)[0], immune)).ToArray();
        var runs = BattleActiveBehaviorData.Runs;
        runs.Clear();
        boys[2].IsUnableAct = true;
        AttackShows.Played.Clear();
        Start(first); Start(first);
        first.Check(EDiceResult.Fail).GetAwaiter().GetResult();
        End(first); End(first);
        Test(victim.GetBuff(885139) != null && runs.Count == 2, "处置落空不清标，无法行动的小卢不占次数");
        Test(AttackShows.Played.Count(p => p.actor == master && !p.hit && p.skill == 885129) == 1 &&
             !victim.Hits.Any(h => h.Item1 == master), "落空保留出招，伤害不重放");
        boys[2].IsUnableAct = false;
        Start(second); Hit(second); Hit(second); End(second);
        Test(victim.GetBuff(885139) == null && victim.Hits.Count(x => x.Item1 == masters[1] &&
            x.Item2 == EDamageType.Ordinary) == 5, "命中一次清标且只有五段直接攻击");
        Test(AttackShows.Played.Where(p => p.actor == masters[1] && p.hit).Select(p => p.segment)
            .SequenceEqual(Enumerable.Range(0,5)), "处置的五次命中各一次演出");
        Start(third); Hit(third); End(third);
        Test(victim.Hits.Count(x => x.Item1 == masters[2] && x.Item2 == EDamageType.Ordinary) == 5 &&
            third.Targets.Single() == victim, "已指向的第三发保留");
        Test(runs.Count == 3 && runs.Select(a => a.Self).Distinct().Count() == 3 &&
            boys.All(a => victim.Hits.Count(h => h.Item1 == a) == 2), "每小卢一次且出两段");
        Test(boys.All(a => AttackShows.Played.Count(p => p.actor == a && p.skill == 885301 && p.hit) == 2),
            "协攻保留出招");
        Wait();
        Test(Enumerable.Range(0, 3).All(i => reserve[i].SequenceEqual(Cards(boys[i])) &&
            boys[i].CurrentBehaviourData == plans[i]), "协攻保留手牌和预定行动");
        var orders = ViewOf("ben").Shared(5);
        var ordered = f.CurWaveEnemies.Single(y => PartyCards.Token(y.Key) == orders[1]);
        var hand = ViewOf("ben").Personal(4);
        int pos = PartyCards.Find(hand, 1, PartyCards.Token(index.Key));
        int tag = Enumerable.Range(0, 3).First(i => (hand[pos + 2] & (1 << i)) != 0);
        var iid = Cards(index)[tag];
        var input = new[] { 1, PartyCards.Token(index.Key), tag, iid };
        Test(peers[3].Submit(4, input), "远端牌位确认意向");
        Wait();
        var attack = Attack(index, iid, ordered);
        Start(attack); Hit(attack); End(attack);
        Test(AttackShows.Played.Count(p => p.actor == index && p.hit && p.weapon >= 0) == 2 + (iid - 886121) / 3,
            "里恩按实际抽取的武器逐段出招");
        FireRound(index, EBuffTriggerType.RoundEnd);
        FireRound(index, EBuffTriggerType.RoundEnd);
        Wait();
        Test(ordered.GetBuff(886153) != null && ordered.Hits.Count(h => h.Item1 == index) ==
            2 + (iid - 886121) / 3 && index.GetBuff(886154)?.CurLayer == 3, "标记命中后目标保留，指令只奖励一次");
        Test(Cards(index)[tag] == 0 && Cards(liens[1]).Count(x => x > 0) == 3, "确认换实例、伙伴不串牌");
        var before = Cards(index);
        f.Blocked = "ben"; Wait();
        Test(Sync.Local(battle) == null, "失联撤下视图");
        f.Blocked = null; Wait(11);
        Test(before.SequenceEqual(Cards(index)) && runs.Count == 3 && index.GetBuff(886154)?.CurLayer == 3,
            "重连不重抽或重放");
        var oldAction = Attack(liens[1], Cards(liens[1])[0], victim);
        var delayed = new TaskCompletionSource<bool>();
        object task = delayed.Task;
        ModHooks.After["TriggeOptionEffect"](oldAction, new object[] { EBattleSkillTrigger.ActionStart }, ref task);
        var oldCards = Cards(liens[1]);
        f.Round++;
        Wait(5);
        delayed.SetResult(true);
        ((Task)task).GetAwaiter().GetResult();
        Hit(oldAction); End(oldAction); Wait();
        Test(oldCards.SequenceEqual(Cards(liens[1])) && victim.Hits.All(h => h.Item1 != liens[1]), "旧轮异步回调不能消费新轮或补打");
        Test(index.Net(ERoleExtraAttribute.CurrentSan) == 3, "完成指令加二与下轮阶段加一只结算一次");
        Test(Cards(index)[tag] != 0 && Enumerable.Range(0, 3).All(i => i == tag || Cards(index)[i] == before[i]), "次轮只替换实打牌");
        Test(masters.All(a => Cards(a).All(x => x != PartyCards.Execute)), "等待补标期间不再提供处置");
        var evade = Attack(boy, Cards(boy)[0], victim);
        Start(evade);
        int hits = victim.Hits.Count;
        object result = Task.FromResult<IReadOnlyCollection<string>>(new[] { victim.Key });
        ModHooks.After["ApplyForcedDodgeTargetFilter"](evade, new object[] { new List<BattleRole> { victim } }, ref result);
        ((Task)result).GetAwaiter().GetResult();
        Hit(evade); End(evade);
        Test(victim.Hits.Count == hits && runs.Count == 3, "强制闪避不补伤害、不递归");
        var teacher = Attack(master, Cards(master)[0], victim);
        Start(teacher); Hit(teacher);
        BattleSkillData.BeforeReady = _ => victim.IsDeath = true;
        End(teacher);
        BattleSkillData.BeforeReady = null;
        Test(runs.Count == 3, "准备时目标死亡不扣协攻");
        victim.IsDeath = false;
        teacher = Attack(masters[1], Cards(masters[1])[0], victim);
        Start(teacher); Hit(teacher); End(teacher);
        Test(runs.Count == 6, "新一轮重新判定，目标已死未浪费协攻");
        for (int i = 3; i <= 5; i++)
        {
            f.Round = i;
            Wait(5);
            Test((victim.GetBuff(885139) != null) == (i == 5), "非击杀处置补标轮 " + i);
        }
        var kill = Attack(master, 885129, victim);
        Start(kill); Hit(kill); victim.IsDeath = true;
        immune.Immune = false; immune.IsHuman = true;
        CoreHelper.TestShot = EDiceResult.Fail;
        End(kill);
        CoreHelper.TestShot = EDiceResult.Success;
        Test(immune.GetBuff(128) != null, "处置击杀后场上人类意志检定失败触发恐惧");
        f.Round++; Wait(5);
        Test(immune.GetBuff(885139) != null && immune.GetBuff(886153) != null, "处置击杀次轮重标，指令改派");
        var failed = Attack(master, Cards(master)[0], immune);
        var initial = Cards(master);
        object fault = Task.FromException(new InvalidOperationException("原版未出手"));
        ModHooks.After["TriggeOptionEffect"](failed, new object[] { EBattleSkillTrigger.ActionStart }, ref fault);
        bool propagated = false;
        try { ((Task)fault).GetAwaiter().GetResult(); }
        catch (InvalidOperationException err) { propagated = err.Message == "原版未出手"; }
        Wait();
        Test(propagated && initial.SequenceEqual(Cards(master)), "原版任务失败透传，手牌保留");
        var more = Attack(index, Cards(index)[0], immune);
        Start(more);
        int beforeLate = immune.Hits.Count;
        var pending = new TaskCompletionSource<bool>();
        object delayedResult = pending.Task;
        ModHooks.After["ActionEffectProcess"](more, new object[] { EDiceResult.Success, more.Targets, false, false, null, false }, ref delayedResult);
        f.Round++; Wait(5);
        pending.SetResult(true);
        ((Task)delayedResult).GetAwaiter().GetResult();
        Test(immune.Hits.Count == beforeLate && !((Task)delayedResult).IsFaulted, "过期判定返回时不重放");
        ReplayCases(e, f, index, master, immune, () => Wait(4), Cards);
        Test(!ctx.Log.Any(s => s.Contains("失败")), "角色回调无异常 " + string.Join("/",ctx.Log));
        f.IsFightOver = true; Wait();
        Test(f.Allies.All(a => a.Skills.Count == 0) && immune.GetBuff(885139) == null && immune.GetBuff(886153) == null,
            "离场回收本场技能与共享标记");
        e.OnUnload();
        Test(ModHooks.After.Count == 0 && ModHooks.Before.Count == 0, "卸载释放角色回调");
    }
}
