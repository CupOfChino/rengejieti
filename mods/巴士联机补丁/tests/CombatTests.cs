using System;
using System.Linq;
using System.Threading.Tasks;
using BusCoop;
using Game;
using Game.SkillData;
using MOD;
using ProjectX.Modding;
using Attr = ERoleExtraAttribute;

public static partial class Scenarios
{
    static void FireRound(BattleRole actor, EBuffTriggerType phase) =>
        ModHooks.Fire("TriggerBuffFlow", null, new object[] { actor, phase, Array.Empty<object>() }).GetAwaiter().GetResult();

    static void Action(BattleRole actor, int id, EBattleSkillTrigger trigger) =>
        ModHooks.Fire("TriggeOptionEffect", new BattleActiveBehaviorData { Self = actor, BattleSkillData = new Trait { Id = id } },
            new object[] { trigger, null, null }).GetAwaiter().GetResult();

    static void InitCombat(BattleFightContent f)
    {
        var a = f.Allies[0];
        a.GetTraitData(880901).CurrentState = ETraitState.Wake;
        a.Buffs[880901] = new BuffData(880901); // 握手前已经有默认心。
        a.Skills.Add((881005, "other"));
        f.CurWaveEnemies.Add(new BattleRole { Key = "enemy", IsAlly = false, BattleRecordKey = "b1" });
    }

    static void OpenCombat(BattleFightContent f, Action<int> wait)
    {
        var a = f.Allies[0]; var b = f.Allies[1]; var c = f.Allies[2]; var enemy = f.CurWaveEnemies[0];
        var original = Singleton<ResManager>.Instance.GetConfig(880901);
        var buff = a.GetBuff(880901);
        Test(buff != null && buff.Config != original && original.Arrts.Count == 0 && original.Events.Count == 2,
            "实例配置不修改共享模板");
        Test(buff.Config.Arrts.All(x => x.IsTrackSource) && buff.Config.Arrts[0].RoleExAttr.Value == "38" &&
            buff.Config.Arrts[1].RoleExAttr.Value == "3" && buff.Config.Arrts[2].RoleExAttr.Value == "50", "心属性来源");
        Test(buff.Config.Events.Count(x => x.EBuffTrigger == EBuffTriggerType.BeforeRoundStart) == 2 &&
            buff.Config.Events.Last() == original.Events.Last(), "原维持事件只保留一份，附加效果优先");
        Test(!a.Skills.Any(x => x.Item1 == 880904) && b.Skills.Any(x => x.Item1 == 880904) &&
            b.Skills.All(x => x.Item1 != 881005) && c.Skills.Any(x => x.Item1 == 881005), "按特质与配置发放技能");
        Test(a.Net(Attr.CurrentHp) == -4 && c.Net(Attr.CurrentMp) == 0, "开场只扣展开代价");
        Action(b, 880904, EBattleSkillTrigger.ActionStart);
        Test(!b.Buffs.ContainsKey(880901), "激活心尚未结束");
        b.SanState = ESanState.Weak;
        Action(b, 880904, EBattleSkillTrigger.ActionEnd);
        Test(!b.Buffs.ContainsKey(880901), "衰弱不激活");
        b.SanState = ESanState.Normal;
        Action(b, 880904, EBattleSkillTrigger.ActionEnd);
        var second = b.GetBuff(880901);
        Test(second != null && second.Config.Arrts[0].RoleExAttr.Value == "11" && buff.Config.Arrts[0].RoleExAttr.Value == "38",
            "相同心编号，两名调查员独立");
        Test(second.Config.Events.SelectMany(e => e.Funcs).OfType<Buff_ImmuneDamageOption>().Single()
            .Data.ReductionList.Count(v => v.ReduceValue == 2) == 3, "普通、爆炸、魔法固定减伤");
        Action(b, 880904, EBattleSkillTrigger.ActionEnd);
        Test(b.GetBuff(880901) == second && !b.Skills.Any(x => x.Item1 == 880904) && b.Net(Attr.CurrentSan) == 0,
            "重复行动结束不重挂，不重复扣技能表里的费用");
        FireRound(b, EBuffTriggerType.BeforeRoundStart);
        Test(a.Net(Attr.CurrentHp) == -4, "其他演员的轮开始不扣领域代价");
        FireRound(a, EBuffTriggerType.BeforeRoundStart);
        FireRound(a, EBuffTriggerType.BeforeRoundStart);
        wait(3);
        Test(a.Net(Attr.CurrentHp) == -8 && b.Net(Attr.CurrentHp) == 0, "轮开始另付一次，重入去重");
        Test(f.Allies.All(x => x.Rates.Count == 1 && x.Rates.Values.Single().ChangePercent == .2f &&
             x.Rates.Values.Single().DamageTypes[0] == EDamageType.Magic) &&
             enemy.Rates.Values.Single().ChangePercent == .1f, "全队法术加成，敌方物理易伤");
        var option = buff.Config.Events.Single(x => x.EBuffTrigger == EBuffTriggerType.ActionStart).Funcs.Single();
        option.OnAction(buff, a, null).GetAwaiter().GetResult();
        option.OnAction(buff, a, null).GetAwaiter().GetResult();
        Test(f.Allies.All(x => x.Rates.Count == 2), "心附加效果重复触发不突破设定层数");
        a.RemoveBuff(880901, false, buff.SourceKey).GetAwaiter().GetResult();
        Test(f.Allies.All(x => x.Rates.Count == 1), "摘心只撤本来源加成");
        var list = CoreHelper.BattleRecords["b1"].Players;
        list.Remove("coco");
        wait(1);
        Test(Sync.HostPlan("b1") == null, "名单缩短期间暂停");
        var synced = new BuffData(880901) { SourceKey = second.SourceKey };
        b.Buffs[880901] = synced;
        list.Clear();
        wait(1);
        Test(Sync.HostPlan("b1") == null && Sync.Rooms.ContainsKey("b1"), "名单暂空保留已结算的战斗");
        list.AddRange(roles);
        wait(5);
        Test(b.GetBuff(880901) == synced && synced.Config.Arrts[0].RoleExAttr.Value == "11",
            "读回同一来源的新实例，仅恢复配置不再挂心");
        FireRound(new BattleRole { BattleRecordKey = "b1", Key = "alice" }, EBuffTriggerType.BattleEnd);
        Test(a.Skills.Count == 2, "忽略同战斗键旧实例的结束回调");
        Test(Sync.HostPlan("b1") != null && a.Net(Attr.CurrentHp) == -8 && a.GetBuff(880901) == null, "重连不重扣、不复活已移除的心");
    }

    static void Switched(BattleFightContent f)
    {
        var c = f.Allies[2];
        Test(f.Allies.All(a => a.Rates.Count == 0) && f.CurWaveEnemies[0].Rates.Count == 0, "替换旧领域清理友敌百分比");
        FireRound(c, EBuffTriggerType.BeforeRoundStart);
        Test(c.Net(Attr.CurrentMp) == 0, "挂载行动当轮不追付轮效果");
        f.Round++;
        FireRound(c, EBuffTriggerType.BeforeRoundStart);
        FireRound(c, EBuffTriggerType.BeforeRoundStart);
        Test(c.Net(Attr.CurrentMp) == 15 && f.Allies[0].Net(Attr.CurrentMp) == 0, "次轮仅本人获得一次 MP");
        FireRound(c, EBuffTriggerType.RoundEnd);
        FireRound(c, EBuffTriggerType.BeforeRoundStart);
        Test(c.Net(Attr.CurrentMp) == 15, "轮结束后拒绝迟到事件");
    }

    static void FinishCombat(BattleFightContent f)
    {
        Test(f.Allies[2].Net(Attr.CurrentMp) == 15, "换人重连不补发资源");
        FireRound(f.Allies[0], EBuffTriggerType.BattleEnd);
        FireRound(f.Allies[1], EBuffTriggerType.BattleEnd);
        Test(f.Allies[0].Skills.SetEquals(new[] { (881005, "other") }) && f.Allies.Skip(1).All(a => a.Skills.Count == 0),
            "战斗结束按来源撤技能");
        f.Allies[0].GetTraitData(880901).CurrentState = ETraitState.Sleep;
        f.CurWaveEnemies.Clear();
    }

    static async Task TestDomainRules(string root)
    {
        var local = Profiles.Create(root, true, true, _ => true);
        local.CheckPlan = p => Combat.Validate(p, _ => {}, true, true);
        var table = Singleton<ResManager>.Instance.Items;
        var bytes = BattlePlan.Pack(new() { ["one"] = local.Capture("refs") });
        Reject(() => new BattlePlan(local, bytes), "缺外部状态不确认");
        table[903] = new BuffTableData { Id = 903, MaxLayer = 10, OverlayType = EBuffOverlyingType.OverlyLayer };
        string digest = new BattlePlan(local, bytes).Digest;
        table[903].Arrts.Add(Hearts.Attribute(Attr.Speed,99));
        Test(digest != new BattlePlan(local, bytes).Digest, "同编号状态改变属性数值必须拒绝");
        table[903].Arrts.Clear();
        var effect = new Buff_ChangeAddOrReducePercentOption { Percent = .1f };
        table[903].Events.Add(new BuffEventData { Funcs = new() { effect } });
        string first = new BattlePlan(local, bytes).Digest;
        effect.Percent = .2f;
        Test(first != new BattlePlan(local, bytes).Digest, "相同事件类型改变倍率必须拒绝");
        table[903].Events.Clear();
        table[903].MaxLayer = 12;
        Test(digest != new BattlePlan(local, bytes).Digest, "同编号不同叠层规则必须拒绝");
        table.Remove(881005);
        Reject(() => new BattlePlan(local, bytes), "主动技艺缺失不确认");
        table[881005] = new BuffTableData { Id = 881005 };
        CoreHelper.IsInNetworkWorld = true;
        foreach (string profile in new[] { "refs", "damage", "resources" })
        {
            var f = new BattleFightContent { Key = "second", EnterRoomFinish = true };
            var a = new BattleRole { Key = "one", BattleRecordKey = f.Key };
            var ally = new BattleRole { Key = "partner", BattleRecordKey = f.Key };
            var e = new BattleRole { Key = "npc", BattleRecordKey = f.Key, IsAlly = false };
            var dead = new BattleRole { Key = "dead", BattleRecordKey = f.Key, IsAlly = false, IsDeath = true };
            f.Allies.AddRange(new[] { a, ally });
            f.CurWaveEnemies.AddRange(new[] { e, dead });
            Room room = null;
            var ids = new System.Collections.Generic.Dictionary<string,ulong> { ["one"] = 0 };
            double now = 1;
            room = new Room(f.Key,f,1,new[] { a.Key },a.Key,local,() => local.Capture(profile),ids,
                (_,p) => room.Receive(0,p,now),p => room.Receive(0,p,now),_ => {});
            for(int i=0;i<4;i++) room.Advance(now++,1,ids);
            Test(room.Host.Ready, "模拟权威战斗握手 " + profile);
            var combat = new Combat(room,false,true,s => throw new Exception(s),() =>
            {
                if (!room.Schedule.Started) room.Schedule.Begin(room.Host, a.Key);
            });
            await combat.Tick();
            Test(ally.Skills.Count == 0 && a.Skills.Count == 1, "不向伙伴误发领域技能");
            if (profile == "refs")
                Test(a.GetBuff(903)?.CurLayer == 3 && ally.GetBuff(903)?.CurLayer == 3 &&
                     e.GetBuff(901) == null && a.Net(Attr.CurrentSan) == -4, "常驻展开即挂，衰减状态等轮开始");
            else if (profile == "resources")
                Test(a.Net(Attr.CurrentMp) == -5 && a.Net(Attr.CurrentSan) == 0, "MP代价与恢复分离");
            else Test(e.Hits.Count == 0, "物理魔法伤害不开场触发");
            await combat.Pulse(a, EBuffTriggerType.BeforeRoundStart);
            await combat.Pulse(a, EBuffTriggerType.BeforeRoundStart);
            Test(dead.Hits.Count == 0 && dead.Buffs.Count == 0 && dead.Values.Count == 0, "不影响已死亡目标");
            if (profile == "refs")
                Test(a.GetBuff(903)?.CurLayer == 3 && e.GetBuff(901)?.CurLayer == 2 && a.Net(Attr.CurrentSan) == -8,
                    "同轮不重挂常驻，不重复扣费");
            else if (profile == "resources")
                Test(a.Net(Attr.CurrentMp) == -10 && a.Net(Attr.CurrentSan) == 2 && e.Net(Attr.CurrentMp) == -3,
                    "资源数值与方向");
            else Test(e.Hits.Single() == (a, EDamageType.Magic, 17) && !a.Hits.Any(), "魔法伤害按原数值且仅对敌");
            await combat.Close();
            if (profile == "refs")
                Test(a.GetBuff(903) == null && ally.GetBuff(903) == null && e.GetBuff(901)?.CurLayer == 2,
                    "只撤常驻，衰减状态自行到期");
        }
        CoreHelper.IsInNetworkWorld = false;
    }

    static async Task Shares()
    {
        var a = new BattleRole { Key = "t" };
        var effects = new Contributions(s => throw new Exception(s));
        var items = Singleton<ResManager>.Instance.Items;
        items[901] = new BuffTableData { Id = 901, OverlayType = EBuffOverlyingType.OverlyLayer };
        items[902] = new BuffTableData { Id = 902 };
        await a.AddBuff(a, 901);
        var buff = a.GetBuff(901);
        buff.CurLayer = 4;
        await effects.Layers("H.1", a, a, 901, 3);
        await effects.Layers("D.1", a, a, 901, 6);
        Test(buff.CurLayer == 10, "只记录实际增量");
        await effects.Release("D.");
        Test(buff.CurLayer == 7, "只回收实际获得的领域层数");
        await buff.ChangeLayer(a, -2, false, false);
        effects.Spent(buff, 2);
        await buff.ChangeLayer(a, 2, false, false);
        await effects.Release("H.");
        Test(buff.CurLayer == 6, "先消耗再补同名层数，保留后加的层数");
        await effects.Layers("D.1", a, a, 901, 2);
        a.Buffs[901] = new BuffData(901);
        await effects.Release();
        Test(a.GetBuff(901)?.CurLayer == 1, "同号新实例不能被旧来源清除");
        await a.AddBuff(a, 902);
        await effects.Layers("D.1", a, a, 902, 1);
        await effects.Release();
        Test(a.GetBuff(902) != null, "不可叠加的旧状态不覆盖");
        Test(!Contributions.Decays(items[901]), "常驻判定");
        var e = new BuffEventData(); e.Funcs.Add(new Buff_BuffLayerOption()); items[901].Events.Add(e);
        Test(Contributions.Decays(items[901]), "自动减层判定");
        foreach (var type in new[] { 2, 3, 5, 6, 11, 12, 13, 14 })
        {
            await effects.Percent("D." + type, a, type, 3);
            var data = a.Rates.Values.Single();
            Test(data.ChangePercent == (type is 3 or 6 or 11 or 13 ? -.3f : .3f) &&
                data.DamageTypes.Single() == (type is 2 or 3 or 11 or 12 ? EDamageType.Ordinary : EDamageType.Magic),
                "百分比预设 " + type);
            await effects.Release();
        }
        var active = schema.Parse(Sample(0))[0];
        var filtered = Hearts.Available(active, false);
        Test(active[15] == 2 && filtered[15] == 0 && filtered[19] == 0 && filtered[0] == active[0], "缺背景不误报心预设生效");
        var template = new BuffData(880901);
        var stats = new int[21]; stats[0] = 22;
        for (int i = 4; i <= 12; i++) stats[i] = 20;
        Hearts.Bind(template, stats, null, "actor");
        Test(template.Config.Arrts.Count == 6 && template.Config.Arrts.All(x => x.IsTrackSource), "意志和四种技能");
        var pct = template.Config.Events.SelectMany(x => x.Funcs).OfType<Buff_ChangeAddOrReducePercentOption>().ToList();
        Test(pct.Count == 4 && pct.Take(2).All(x => x.Percent == -.2f) && pct.Skip(2).All(x => x.Percent == .2f), "心受到与造成百分比方向");
    }
}
