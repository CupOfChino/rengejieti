using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using System.Threading.Tasks;
using Game;
using Game.SkillData;
using GamePlayEvent;
using MOD;
using BusCombat;
using HarmonyLib;
using UnityEngine.Events;
using B = BusCombat.BattleStatus;

// 只由带专用命令行参数的后台探针调用。替代游戏存档、掷骰随机点数与战斗表现。
internal static class BusMechanics
{
    static BattleFightContent fight;
    static BattleRole receiver;
    static EDiceResult result;
    static int hp;
    static bool Yes(ref bool __result) { __result = true; return false; }
    static bool No() => false;
    static bool Fight(ref BattleFightContent __result) { __result = fight; return false; }
    static bool Skip(ref Task __result) { __result = Task.CompletedTask; return false; }
    static bool Spend(BuffData __instance, int __1, ref Task __result)
    {
        __instance.CurLayer += __1;
        return Skip(ref __result);
    }
    static bool Remove(BattleRole __0, int __1, ref Task __result)
    {
        __0.Data.BuffList.RemoveAll(b => b.Id == __1);
        return Skip(ref __result);
    }
    static bool Loss(ChangeAttrData __1, bool __4, ref Task __result)
    {
        if (__1.RoleExAttr.Type == ERoleExtraAttribute.CurrentHp && !__4) hp += int.Parse(__1.RoleExAttr.Value);
        return Skip(ref __result);
    }
    // 只替换原生方法体。HarmonyX 在更早补丁已接管本次结算时仍会调用后面的前缀。
    static IEnumerable<CodeInstruction> Body()
    {
        yield return new CodeInstruction(OpCodes.Ldarg_1);
        yield return new CodeInstruction(OpCodes.Ldarg_2);
        yield return new CodeInstruction(OpCodes.Ldarg_S, (byte)5);
        yield return new CodeInstruction(OpCodes.Call, AccessTools.Method(typeof(BusMechanics), nameof(Act)));
        yield return new CodeInstruction(OpCodes.Ret);
    }
    static Task Act(EDiceResult outcome, List<BattleRole> targets, UnityAction callback)
    {
        receiver = targets.Single(); result = outcome; callback?.Invoke();
        return Task.CompletedTask;
    }
    static void Check(bool ok, string name) { if (!ok) throw new InvalidOperationException(name); }
    static void Wait(Task task) { Check(task.IsCompleted, "意外等待异步资源"); task.GetAwaiter().GetResult(); }
    static BattleRole Unit(bool ally)
    {
        var x = new BattleRole { Data = new RoleData() };
        x.Data.Role = x;
        if (ally) fight.Allies.Add(x);
        return x;
    }
    static void Give(BattleRole role, int id, int count) => role.Data.BuffList.Add(new BuffData { Id=id, CurLayer=count });
    private static void CheckDamage(BattleRole x, BattleRole y)
    {
        var method = AccessTools.Method(typeof(BusApi).Assembly.GetType("BusCombat.StatusDamage"),"AdjustDamage");
        var extra = new DamageAdditionalData { IsWeaponDamage=true, EnableChangeDamageValue=true,
            SourceType=EDamageSourceType.BattleSkill };
        var data = new DamageData { DamageType=EDamageType.Ordinary, DB_Bonus=1 };
        var arguments = new object[] { 10, extra, x, y, data, null };
        int Hit() => (int)method.Invoke(null, arguments);
        Give(x,B.StrongId,3);
        Give(x,B.AttackLevelId,6);
        Give(y,B.VulnerableId,1);
        Give(x,B.AttackUpId,5);
        var up = x.GetBuff(B.AttackUpId);
        up.SourceKey = "test.attack";
        var list = x.Data.CauseDamageChangePercentData = new DamageChangePercentData();
        var types = new List<EDamageType>{ EDamageType.Ordinary };
        list.Add("test.other", false, .5f, 0, 0, types);
        list.Add(up.SourceKey, false, .5f, 0, 0, types);
        var entry = list.Records[1].DamageChangeElement;
        Check(Hit()==22 && ReferenceEquals(entry,arguments[5]),"普通攻击应为 13 × 1.66，不能合并同值的其他来源");
        var p = new BusProfile { DamageBonus = step => step.Source==x && step.IsOrdinaryAttack ? (1,25) : default };
        using(BusApi.Register("ttrpg.test.additive",p))
        {
            p.DamageBonus = null;
            Check(Hit()==24 && ReferenceEquals(entry,arguments[5]),"登记后的加值应为 14 × 1.685");
            extra.MagicId=1;
            Check(Hit()==15 && arguments[5]==null,"法术不得接管攻击强化");
            extra.MagicId=0;
            extra.EnableChangeDamageValue=false;
            Check(Hit()==17 && arguments[5]==null,"不允许修改倍率的攻击不能补算攻击强化");
            extra.EnableChangeDamageValue=true;
        }
        Check(Hit()==22 && ReferenceEquals(entry,arguments[5]),"退出登记后加值仍残留");
        up.CurLayer=0;
        Check(Hit()==16 && arguments[5]==null,"失效状态不能合并");
    }
    internal static void Run(Action<string> note)
    {
        var h = new Harmony("ttrpg.test.bus.rules");
        void Stub(MethodInfo target, string method, int priority = Priority.First+50) =>
            h.Patch(target, prefix:new HarmonyMethod(typeof(BusMechanics),method){priority=priority});
        try
        {
            var asm = typeof(BusApi).Assembly;
            var plugins = BepInEx.Bootstrap.Chainloader.PluginInfos;
            if (plugins.TryGetValue("ttrpg.valenna-battle", out var old))
            {
                var legacy = old.Instance.GetType().Assembly;
                Check(!legacy.GetReferencedAssemblies().Any(a=>a.Name=="BusCombat"), "瓦伦希娜存在硬依赖");
                var bridge = asm.GetType("BusCombat.LucioCompatibility");
                AccessTools.Method(bridge,"Connect").Invoke(null,null);
                Check(AccessTools.Field(bridge,"_action").GetValue(null)!=null,"卢西奥连接");
                note("瓦伦希娜引用清单无框架，卢西奥可选连接已加载");
            }
            fight = new BattleFightContent { Room=new BattleRoom(), Round=1 };
            Stub(AccessTools.PropertyGetter(typeof(BattleHelper),"FightContent"),nameof(Fight));
            Stub(AccessTools.PropertyGetter(typeof(BattleHelper),"IsInBattle"),nameof(Yes));
            Stub(AccessTools.PropertyGetter(typeof(BattleHelper),"GameOptionIsBreak"),nameof(No));
            Stub(AccessTools.Method(typeof(BattleRole),"CheckCanBeSelectedAsTarget"),nameof(Yes));
            Stub(AccessTools.Method(typeof(BattleFightContent),"CheckInCurWaveRoles"),nameof(Yes));
            Stub(AccessTools.Method(typeof(BattleRole),"TriggerBuffs",new[]{typeof(EBuffTriggerType),typeof(object[])}),nameof(Skip));
            Stub(AccessTools.Method(typeof(BuffData),"ChangeLayer"),nameof(Spend));
            Stub(AccessTools.Method(typeof(BuffHelper),"RemoveBuff"),nameof(Remove));
            Stub(AccessTools.Method(typeof(BattleRole),"OnHit"),nameof(Skip),Priority.Last-50);
            Stub(AccessTools.Method(typeof(RoleData),"ChangeAttr",new[]{typeof(bool),typeof(ChangeAttrData),typeof(string),
                typeof(bool),typeof(bool),typeof(BattleRole)}),nameof(Loss));
            h.Patch(AccessTools.Method(typeof(BattleActiveBehaviorData),"ActionEffectProcess"),
                transpiler:new HarmonyMethod(typeof(BusMechanics),nameof(Body)));

            var sample = Unit(true);
            try { CheckDamage(sample,Unit(false)); }
            finally { fight.Allies.Remove(sample); }
            var ally = Unit(true); var guard = Unit(true); var other = Unit(true); var enemy = Unit(false);
            var profile = new BusProfile();
            int triggered=0, count=0, complete=0;
            profile.SupportSkills[70] = hit => { count++; return Task.CompletedTask; };
            profile.SupportSkills[71] = hit => { count++; hit.Block(); return Task.CompletedTask; };
            profile.SkillTags[72]=SkillTag.Ultimate;
            profile.TraitPages[73]=new TraitPage { Terms={ B.ChargeId }, ClickOnly={ B.WeakId } };
            profile.ProfessionTags["示例"]=new[]{"试验职业"};
            profile.OnBuffGained(73,B.ChargeId,x=>{
                triggered++;
                return triggered<4 ? x.TriggerBuffs(EBuffTriggerType.BuffChanged,B.ChargeId,true) : Task.CompletedTask;
            },true);
            var action = new BattleActiveBehaviorData { Self=enemy, IsRunning=true, ActionType=EBattleActionType.Attack,
                Targets=new List<BattleRole>{ally}, TargetSelectType=ETargetSelect.Enemy_Single };
            var orig = action.Targets;
            // 同装 0.4.24 时直接走里恩 Result 补丁。只用回调记录本把武器收到的对象，不播放动画。
            object strike = null;
            FieldInfo selected = null, resolve = null;
            if (plugins.TryGetValue("ttrpg.rien.partner", out var partner) &&
                partner.Metadata.Version >= new Version(0,4,24))
            {
                var rien = partner.Instance.GetType().Assembly.GetType("RienPartner.Rien",true);
                var records = AccessTools.Field(rien,"Actions").GetValue(null);
                var type = AccessTools.Inner(rien,"Strike");
                strike = Activator.CreateInstance(type,true);
                AccessTools.Field(type,"Skill").SetValue(strike,new BattleSkillData{Id=886121});
                selected = AccessTools.Field(type,"Target");
                resolve = AccessTools.Field(type,"Resolve");
                records.GetType().GetMethod("Add").Invoke(records,new object[]{action,strike});
            }
            void Play(EDiceResult outcome=EDiceResult.Success)
            {
                receiver=null;
                int before = complete;
                BattleRole resolved = null;
                int callbacks=0;
                bool landed=false;
                if (strike!=null)
                {
                    selected.SetValue(strike,ally);
                    resolve.SetValue(strike,(Func<bool,Task>)(land=>{
                        resolved=(BattleRole)selected.GetValue(strike);
                        landed=land;
                        callbacks++;
                        return Task.CompletedTask;
                    }));
                }
                Wait(action.ActionEffectProcess(outcome,new List<BattleRole>{ally},callback:()=>complete++));
                if (strike!=null) Check(callbacks==1 && resolved==receiver && (result==EDiceResult.Success)==landed,
                    $"里恩交接失败，回调 {callbacks} 次，目标相同 {resolved==receiver}，命中 {landed}，结果 {result}");
                Check(complete==before+1 && action.Targets==orig && orig[0]==ally,$"回调 {complete-before}，目标恢复 {action.Targets==orig}，已援护 {count}，结果 {outcome}");
            }
            using (BusApi.Register("test.rules",profile))
            {
                profile.ProfessionTags["示例"][0]="不同职业";
                ally.Data.Custom_CareerNameKeyData=new LocalizationKeyData{InputText="试验职业"};
                Check(BusApi.HasTag(ally.Data,"示例"),"职业注册快照");
                Give(ally,B.ChargeId,2);
                Wait(ally.TriggerBuffs(EBuffTriggerType.BattleStart));
                Check(triggered==0,"无特质误触发");
                ally.Data.Traits.Add(new MOD_Dynamic_Trait{Id=73});
                Wait(ally.TriggerBuffs(EBuffTriggerType.BattleStart));
                Wait(ally.TriggerBuffs(EBuffTriggerType.BuffChanged,B.ChargeId,false));
                Wait(ally.TriggerBuffs(EBuffTriggerType.BuffChanged,B.ChargeId,true));
                Check(triggered==2,"特质回调重入或漏发 "+triggered);
                note("特质过滤、带状态开战、战中获得、同源重入和职业映射通过");

                Give(guard,B.SupportDefenseId,2); Give(other,B.SupportDefenseId,1);
                SupportDefense.Bind(guard,70);
                Play(EDiceResult.Fail);
                Check(count==0 && receiver==ally,"闪避成功误消耗");
                foreach (int id in new[]{72,885129,886130,886131,886132})
                {
                    action.BattleSkillData=new BattleSkillData{Id=id};
                    Check(!SupportDefense.CanCover(action),"大招漏网 "+id);
                }
                action.BattleSkillData=null;
                action.ActionType=EBattleActionType.Magic;
                Check(!SupportDefense.CanCover(action),"法术");
                action.ActionType=EBattleActionType.Attack;
                action.TargetSelectType=ETargetSelect.Enemy_All;
                Check(!SupportDefense.CanCover(action),"群攻");
                action.TargetSelectType=ETargetSelect.Enemy_Single;
                Play(); Play();
                Check(count==1 && receiver==guard && B.Layers(guard,B.SupportDefenseId)==1,"同一招多次触发或未替身 "+count);
                Wait(SupportDefense.BeginSegment(action)); Play(EDiceResult.Fail);
                Check(receiver==ally && count==1,"下一把原目标闪避仍被接走");
                Play();
                Check(receiver==guard && count==2 && guard.GetBuff(B.SupportDefenseId)==null,"继续援护");
                Wait(SupportDefense.BeginSegment(action)); Play();
                Check(receiver==ally && count==2,"层数耗尽或未绑定");
                SupportDefense.Bind(other,71); Play();
                Check(receiver==other && count==3 && result==EDiceResult.Fail,"主动防御失败");
                Wait(SupportDefense.BeginSegment(action));
                SupportDefense.TagAction(action,SkillTag.NoSupport);
                Check(!SupportDefense.CanCover(action),"行动标签失效");
                if (strike!=null) note("里恩实际分段回调的目标、成功与失败、逐次触发全部匹配");
                note("单体承伤、成功闪避、同招只耗一次、下一把重新判定、耗尽、阻挡、排除大招/法术/群攻通过");
            }
            Check(!BusApi.HasTag(ally.Data,"示例"),"注销职业");
            Wait(ally.TriggerBuffs(EBuffTriggerType.BuffChanged,B.ChargeId,true));
            Check(triggered==2,"注销特质");
            Give(ally,B.RuptureId,11);
            Wait(ally.OnHit(enemy,2,new DamageData(),new DamageAdditionalData(),null));
            Check(hp==-4 && B.Layers(ally,B.RuptureId)==8,"破裂高档 "+hp);
            Wait(ally.OnHit(enemy,2,new DamageData(),new DamageAdditionalData(),null));
            Check(hp==-6 && B.Layers(ally,B.RuptureId)==7,"破裂低档 "+hp);
            var bonus=AccessTools.Method(typeof(StatusDice),"Bonus");
            int Range(bool clash, bool dodge=false)=>(int)bonus.Invoke(null,new object[]{ally,
                dodge?EDiceValueType.ExtraAttr:EDiceValueType.Skill,dodge?(int)ERoleExtraAttribute.Dodge:(int)EExploreSkill.Combat,clash});
            Give(ally,B.ClashPowerUpId,2);Give(ally,B.ClashPowerDownId,1);
            Check(Range(false)==0 && Range(true)==5, "拼点威力");
            Give(ally,B.WeakId,2);Give(ally,B.StrongId,1);
            Check(Range(false)==-5 && Range(true)==0, "强壮与虚弱");
            Give(ally,B.EnduranceId,3);Give(ally,B.DisarmId,1);
            Check(Range(false,true)==10 && Range(true,true)==10 && Range(true)==10 && Range(false)==-5, "忍耐与破绽");
            var damage = AccessTools.Method(asm.GetType("BusCombat.StatusDamage"),"AdjustDamage");
            int Amount(int db)=>(int)damage.Invoke(null,new object[]{20,new DamageAdditionalData { IsWeaponDamage=true },
                ally,enemy,new DamageData { DB_Bonus=db }, null});
            Check(Amount(0)==20 && Amount(1)==19,"虚弱或拼点威力错误影响伤害");
            Give(ally,B.PowerUpId,2);Give(ally,B.PowerDownId,1);
            Check(Amount(0)==21 && Amount(1)==20,"普通威力未叠加");
            Check(Range(true)==15 && Range(false)==-5, "旧威力与拼点威力");
            Wait(ally.TriggerBuffs(EBuffTriggerType.RoundEnd));
            Check(B.Layers(ally,B.ChargeId)==1 && B.Layers(ally,B.RuptureId)==7 && Range(true)==0 &&
                ally.Data.BuffList.Count==2, "回合清理或充能衰减");
            Wait(ally.TriggerBuffs(EBuffTriggerType.RoundEnd));
            Check(ally.GetBuff(B.ChargeId)==null,"充能未归零");
            note("破裂两档、充能逐轮消耗、拼点威力与威力叠加、强壮/虚弱、忍耐/破绽与清理通过");
        }
        finally { h.UnpatchSelf(); }
    }
}
