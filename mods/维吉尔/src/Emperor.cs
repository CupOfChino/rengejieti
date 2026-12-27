using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using BattleSkillEvent;
using BusCombat;
using Game;
using Game.SkillData;
using GamePlayEvent;
using HarmonyLib;
using MOD;
using B=BusCombat.BattleStatus;
using K=Vergil945.EmperorRules;
using R=Vergil945.Rules;

namespace Vergil945
{
    internal static partial class Battle
    {
        internal sealed class EmperorState {
            internal readonly K.Mind Mind=new();
            internal readonly EncounterPairing Pairing=new();
            internal int Start=-1,End=-1,Speed=1;
            internal bool Initialized;
            internal readonly Dictionary<BattleActiveBehaviorData,BattleRole> Guards=new();
        }
        internal static bool IsEmperor(BattleRole x)=>x?.Data?.ConfigId==R.Emperor&&!x.IsAlly&&
            Live(x.CurFightContent)&&Coins(x.CurFightContent)&&!Trial(x.CurFightContent);
        internal static EmperorState Crown(BattleRole x)=>For(x).Crown??=new EmperorState();
        const string PestKey="vg945.offensive.pests";

        static BattleRole EmperorIn(BattleFightContent f)=>Live(f)&&Coins(f)&&!Trial(f)
            ?f.CurWaveEnemies.FirstOrDefault(y=>Alive(y)&&IsEmperor(y)):null;
        static void Reassign(BattleFightContent f,bool executing=false){
            var boss=EmperorIn(f);
            if(boss!=null)Crown(boss).Pairing.Refresh(f,executing);
        }
        static async Task PlanEmperor(BattleRole x){
            var a=x.CurrentBehaviourData;
            var f=x.CurFightContent;
            var primary=f.Allies.FirstOrDefault(t=>Alive(t)&&Assist(t));
            if(a==null||primary==null||!Alive(x))return;
            int slot=Math.Max(0,Index?.Invoke(x)??0),round=f.Round;
            int id=K.Plan(round,Crown(x).Mind.WrathRound,slot);
            var move=K.Get(id);
            var skill=new BattleSkillData{Id=id,RoleKey=x.Key};
            skill.Reload(x.Key);
            await Equip(a,skill.SourceKey,skill);
            if(!Live(f)||f.Round!=round||!Alive(x))return;
            a.ActionType=EBattleActionType.Attack;
            await skill.UpdateValidTargetSelectData(x);
            if(!Live(f)||f.Round!=round||!Alive(x)||!Alive(primary))return;
            var pool=f.Allies.Where(y=>Alive(y)&&y.CheckCanBeSelectedAsTarget(x)).ToArray();
            var targets=SelectArea(pool,primary,move.Capacity,t=>t.Data.Speed,n=>CoreHelper.RandomRange(0,n));
            a.TargetsKey.Clear();
            foreach(var y in targets)a.TargetsKey.Add(y.Key);
            a.TargetSelectType=move.Capacity==1?ETargetSelect.Enemy_Single:ETargetSelect.Enemy_All;
            // 即使皇帝先选招，也必须从第一帧就禁止玩家接管心脏。
            BindArea(a,primary,pool,move.Capacity,locked:move.Lock);
            var guards=Crown(x).Guards;
            guards.Remove(a);
            if(id==K.Guard){
                BattleClash.MarkDirectedGuard(a);
                guards[a]=null;
            }
            Crown(x).Pairing.Add(a,slot);
        }
        // 盾没有被拉走时直接摆防御姿势。它仍按蓝线减伤，不与落单的助战技能拼点。
        static Task Defend(BattleActiveBehaviorData a,BattleRole guide){
            var boss=a.Self;
            var guards=Crown(boss).Guards;
            if(guards.TryGetValue(a,out var previous)&&previous!=null)return Task.CompletedTask;
            guards[a]=guide;
            var f=boss.CurFightContent;
            int round=f.Round;
            return Film.Play(boss,new[]{guide},K.Guard,0,
                ()=>Live(f)&&f.Round==round&&Alive(boss)&&Alive(guide)&&!CoreHelper.GameOptionIsBreak,_=>false,null);
        }

        // 拼点专属修正不进伤害。威力提升和降低由 StatusDamage 在实际命中时加减一次。
        static ClashPower AdjustPower(BattleRole x,ClashPower power){
            int N(int id)=>B.Layers(x,id);
            int modifier=N(B.PowerUpId)-N(B.PowerDownId)+N(B.StrongId)-N(B.WeakId)
                +N(B.ClashPowerUpId)-N(B.ClashPowerDownId)+N(B.AttackLevelId)/3-N(B.AttackLevelDownId)/3;
            return power.Adjusted(modifier,N(K.Paralysis));
        }
        static ClashMove WithPower(BattleRole x,ClashMove raw){
            var p=AdjustPower(x,raw.Power);
            return new ClashMove(p,raw.Attack){
                Prepare=async ()=>{
                    if(raw.Prepare!=null)await raw.Prepare();
                    if(Alive(x)&&p.ZeroCoins>0&&x.GetBuff(K.Paralysis) is BuffData b)
                        await b.ChangeLayer(x,-Math.Min(b.CurLayer,p.ZeroCoins));
                },OnResult=raw.OnResult
            };
        }
        internal static int GuardReduction(DamageStep step,int damage){
            if(!IsEmperor(step.Target)||step.Source==null||step.Extra?.SourceType!=EDamageSourceType.BattleSkill)return damage;
            var guards=Crown(step.Target).Guards;
            // 选招时跟随蓝线，执行时记住最后接招者，避免行动槽结算清空使减伤提前消失。
            return guards.Any(g=>(g.Value??BattleClash.MainTarget(g.Key))==step.Source)?(damage+1)/2:damage;
        }
        internal static readonly AsyncLocal<BattleRole> NoStagger=new();
        static readonly AsyncLocal<BattleRole> BleedingOrBurning=new();
        static readonly AsyncLocal<BattleFightContent> Casting=new();
        static bool BlockSpell(BattleRole target)=>Casting.Value!=null&&target?.CurFightContent==Casting.Value&&IsEmperor(target);
        internal static int StatusImpact(BattleRole target,int id,int amount){
            if(IsEmperor(target)&&id is B.TremorId or B.RuptureId or B.SinkingId)amount=(amount+1)/2;
            if(id==B.TremorId&&target!=null&&(target==NoStagger.Value||IsEmperor(target)))
                return Math.Min(amount,Math.Max(0,Tremor.Threshold(target)-Tremor.Stagger(target)-1));
            return amount;
        }
        internal static Task San(BattleRole x,int amount)=>amount==0||!Alive(x)?Task.CompletedTask:
            x.Data.ChangeAttr(true,new ChangeAttrData(ERoleExtraAttribute.CurrentSan,amount.ToString()),playAnim:false);
        static Task ResetSan(BattleRole x)=>San(x,K.StartSan-x.Data.San.Value);
        static async Task Cleanse(BattleRole x){
            foreach(var b in x.Data.BuffList.ToArray()){
                if(!Alive(x))return;
                if(b?.Config==null||b.Id==EmperorShell.OrderMark)continue;
                if(b.Id is B.StunnedId or 108||b.Config.BuffEffectType==EBuffEffectType.Negative)
                    await x.RemoveBuff(b.Id,showChangeTip:false);
            }
        }
        internal static async Task CheckWrath(BattleRole x,bool staggered=false){
            if(!IsEmperor(x)||!Alive(x)||!Crown(x).Mind.Enrage(x.Data.Hp.Value,staggered,x.CurFightContent.Round))return;
            var shell=Carapace(x);
            shell.Enrage();
            await Cleanse(x);
            if(!IsEmperor(x)||!Alive(x))return;
            await ResetSan(x);
            RefreshShell(x,shell);
        }
        static async Task EmperorTurn(Task prior,BattleRole x,EBuffTriggerType phase){
            var f=x.CurFightContent;
            await prior;
            if(phase==EBuffTriggerType.BattleEnd||phase==EBuffTriggerType.Death){
                if(x.IsAlly&&f!=null&&States.TryGetValue(f,out var all)&&all.TryGetValue(x,out var s)&&s.PestRound!=-1)
                    x.Data.Hp.RemoveMax(PestKey);
                if(x.IsAlly&&phase==EBuffTriggerType.BattleEnd)
                    foreach(int id in new[]{K.Swarm,K.Paralysis})
                        if(x.GetBuff(id)!=null)await x.RemoveBuff(id,showChangeTip:false);
                return;
            }
            if(!Live(f)||!Alive(x)||!Coins(f))return;
            if(x.IsAlly){
                if(phase==EBuffTriggerType.RoundEnd&&x.GetBuff(K.Paralysis)!=null)await x.RemoveBuff(K.Paralysis);
                if(phase==EBuffTriggerType.RoundStart&&B.Layers(x,K.Swarm)>0){
                    var s=For(x);
                    if(s.PestRound==f.Round)return;
                    s.PestRound=f.Round;
                    await x.SetDamage((uint)(12*B.Layers(x,K.Swarm)),playAnim:false);
                }
                return;
            }
            if(!IsEmperor(x))return;
            var c=Crown(x);
            if(phase is EBuffTriggerType.BattleStart or EBuffTriggerType.BeforeRoundStart)Field.Emperor(x);
            if(phase==EBuffTriggerType.HpChange&&c.Initialized){await CheckWrath(x);return;}
            if(!c.Initialized&&phase is EBuffTriggerType.BattleStart or EBuffTriggerType.BeforeRoundStart){
                c.Initialized=true;
                await x.AddRoleTag(ERoleTag.MagicImmu);
                await x.AddRoleTag(ERoleTag.IgnoreCannotSelectLimit);
                await ResetSan(x);
            }
            if(phase==EBuffTriggerType.BeforeRoundStart&&c.Start!=f.Round){
                c.Start=f.Round;c.Speed=CoreHelper.RandomRange(1,3);c.Guards.Clear();
                var (clash,down)=K.Penalty(x.Data.San.Value,x.Data.Hp.Value);
                if(clash>0)await B.Grant(x,x,B.ClashPowerDownId,clash);
                if(down>0)await B.Grant(x,x,B.PowerDownId,down);
            }
            if(phase==EBuffTriggerType.RoundEnd&&c.End!=f.Round){
                c.End=f.Round;
                if(Carapace(x) is {Exposed:true} shell){
                    await Cleanse(x);
                    shell.Refill();
                    RefreshShell(x,shell);
                }
                if(c.Mind.End(f.Round,x.Data.San.Value)){
                    await ResetSan(x);
                    NextRoundBuffs.Queue(x,x,B.PowerDownId,2);
                }
            }
        }

        internal static async Task Pests(BattleRole x,BattleRole y,int value){
            if(!Alive(y)||!IsEmperor(x))return;
            int old=B.Layers(y,K.Swarm),next=Math.Min(50,Math.Max(0,value));
            if(old==next)return;
            var state=For(y);
            if(state.PestRound==-1)state.PestRound=x.CurFightContent.Round;
            if(next==0)await y.RemoveBuff(K.Swarm);
            else if(next>old)await B.GrantLayers(x,y,K.Swarm,next-old,true,null);
            else await y.GetBuff(K.Swarm).ChangeLayer(y,next-old);
            if(!Alive(y)||!IsEmperor(x))return;
            y.Data.Hp.RemoveMax(PestKey);
            int layers=B.Layers(y,K.Swarm);
            if(layers>0)Field.Infested(y);
            int loss=K.MaxLoss(y.Data.Hp.MaxValue,layers);
            if(loss>0)await y.Data.ChangeMaxValue(true,(-loss).ToString(),PestKey,extraAttr:ERoleExtraAttribute.CurrentHp);
        }
        static void ClearPests(BattleFightContent f){
            if(f==null||!States.TryGetValue(f,out var roles))return;
            foreach(var pair in roles)if(pair.Value.PestRound!=-1)pair.Key?.Data?.Hp?.RemoveMax(PestKey);
        }
        [HarmonyPatch(typeof(BattleFightContent),nameof(BattleFightContent.UnInstall))]
        static class EmperorExit {
            static void Prefix(BattleFightContent __instance){ForecastView.Clear(__instance);Field.Clear(__instance);ClearPests(__instance);}
        }
        [HarmonyPatch(typeof(RoleData),nameof(RoleData.GetRoleSanState))]
        static class KeepCalm {
            static void Postfix(RoleData __instance,ref ESanState __result){
                if(IsEmperor(__instance.Role))__result=ESanState.Full;
            }
        }
        [HarmonyPatch(typeof(BuffData),nameof(BuffData.RemoveBuff))]
        static class PestRemoval {
            static void Postfix(BuffData __instance,BattleRole __0,ref Task __result){
                if(__instance.Id==K.Swarm&&__0!=null)__result=After(__result,__0);
            }
            static async Task After(Task prior,BattleRole x){
                await prior;
                if(B.Layers(x,K.Swarm)==0)x.Data?.Hp?.RemoveMax(PestKey);
            }
        }
        // 只沿本次异步原生状态触发传播，收回调用方上下文，防止同帧其他技能误减半。
        [HarmonyPatch(typeof(BuffData),nameof(BuffData.TriggerBuff))]
        static class NativeStatus {
            static void Prefix(BuffData __instance,BattleRole __0,out BattleRole __state){
                __state=BleedingOrBurning.Value;
                if(__instance.Id is B.BleedId or B.BurnId&&IsEmperor(__0))BleedingOrBurning.Value=__0;
            }
            static void Finalizer(BattleRole __state){BleedingOrBurning.Value=__state;}
        }
        [HarmonyPatch(typeof(BattleActiveBehaviorData),"RunAfterTargetResolution")]
        static class SpellScope {
            static void Prefix(BattleActiveBehaviorData __instance,out BattleFightContent __state){
                __state=Casting.Value;
                if(__instance.MagicData!=null&&Coins(__instance.Self?.CurFightContent))Casting.Value=__instance.Self.CurFightContent;
            }
            static void Finalizer(BattleFightContent __state){Casting.Value=__state;}
        }
        [HarmonyPatch(typeof(RoleData),"_ChangeAttr")]
        static class IgnoreSpellAttributes {
            static bool Prefix(RoleData __instance,ref Task __result){
                if(!BlockSpell(__instance.Role))return true;
                __result=Task.CompletedTask;return false;
            }
        }
        [HarmonyPatch(typeof(BattleActiveBehaviorData),nameof(BattleActiveBehaviorData.Targets),MethodType.Getter)]
        static class IgnoreMagicTarget {
            static void Postfix(BattleActiveBehaviorData __instance,ref List<BattleRole> __result){
                if(__instance.MagicData!=null&&__result?.Exists(IsEmperor)==true)
                    __result=__result.Where(t=>!IsEmperor(t)).ToList();
            }
        }
        [HarmonyPatch(typeof(BattleSkillBaseOption),nameof(BattleSkillBaseOption.GetTargets))]
        static class IgnoreSpells {
            static void Postfix(BattleActiveBehaviorData __0,ref List<BattleRole> __result){
                if(__0?.MagicData!=null&&__result?.Exists(IsEmperor)==true)
                    __result=__result.Where(t=>!IsEmperor(t)).ToList();
            }
        }
        [HarmonyPatch(typeof(BuffHelper),nameof(BuffHelper.HaveImmunizationBuff))]
        static class EmperorImmunity {
            static void Postfix(RoleData __0,int __1,ref bool __result){
                if(K.CommonImmune(__1)&&IsEmperor(__0?.Role)||
                    __1 is B.StunnedId or 108&&NoStagger.Value!=null&&__0?.Role==NoStagger.Value)__result=true;
            }
        }
        [HarmonyPatch(typeof(BattleRole),nameof(BattleRole.SetDamage),new[]{typeof(uint),typeof(bool),typeof(bool),
            typeof(RoleHitData),typeof(BattleSettlementContext)})]
        static class Resist {
            [HarmonyPriority(Priority.First)]
            static void Prefix(BattleRole __instance,ref uint __0,RoleHitData __3){
                if(!IsEmperor(__instance))return;
                if(BlockSpell(__instance)||__3?.DamageData?.DamageType==EDamageType.Magic||__3?.AddData?.MagicId>0)__0=0;
                else if(BleedingOrBurning.Value==__instance||
                    __3?.AddData?.SourceType==EDamageSourceType.Buff&&__3.DamageData?.DamageType==EDamageType.Explosion&&
                    B.Layers(__instance,B.TremorId)>0)__0=__0/2+__0%2;
            }
            static void Postfix(BattleRole __instance,ref Task __result){
                if(IsEmperor(__instance))__result=After(__result,__instance);
            }
            static async Task After(Task prior,BattleRole x){await prior;await CheckWrath(x);}
        }
    }
}
