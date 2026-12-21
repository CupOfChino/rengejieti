using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using Game;
using Game.SkillData;
using BattleSkillEvent;
using GamePlayEvent;
using MOD;
using HarmonyLib;
using BusCombat;
using UnityEngine;
using Rng=UnityEngine.Random;
using B=BusCombat.BattleStatus;
namespace RienPartner
{
    internal static partial class Rien
    {
        // 对抗失败与被闪避分开结算。若技艺反击替换了原生闪避骰，补一次真实闪避。
        static readonly ConditionalWeakTable<DiceResultData,BattleActiveBehaviorData> ExtraDodges=new();
        static async Task<bool> DodgeRoof(BattleRole defender,BattleActiveBehaviorData action){
#if DEP_CURRENT
            var die=new DiceResultData{Key=defender.Key,CheckType=EDiceValueType.ExtraAttr,
#else
            var die=new DiceResultData{Role=defender,CheckType=EDiceValueType.ExtraAttr,
#endif
                CheckId=(int)ERoleExtraAttribute.Dodge,OriginExtraAttr=ERoleExtraAttribute.Dodge,
                CheckNameKey=ERoleExtraAttribute.Dodge.GetLocalizationKeyData(),
                CheckValue=BattleHelper.GetDiceCheckValue(defender,extraType:ERoleExtraAttribute.Dodge,isCompareDice:true)};
            ExtraDodges.Add(die,action);
            try{await BattleHelper.UpdateDiceResultData(new List<DiceResultData>{die});}
            finally{ExtraDodges.Remove(die);}
            return Pass(die.Result);
        }
        [HarmonyPatch(typeof(BattleActiveBehaviorData),nameof(BattleActiveBehaviorData.ActionEffectProcess))]
        static class BladeAttack {
            [HarmonyPriority(Priority.First+1)]
            static void Prefix(BattleActiveBehaviorData __instance,ref EDiceResult __0,List<BattleRole> __1){
                var a=__instance;
                if(__0 is not(EDiceResult.Fail or EDiceResult.GreatFail)||__1?.Count!=1||
                   !HasBlade(a.Self)||!IsRoofBoss(__1[0])||!Threat(a))return;
                var target=__1[0];
                if(Counters.TryGetValue(a,out var window)&&window.Used.TryGetValue(target,out var used)&&used.Held)return;
                var die=CounterDice.Dice(a)?.Find(d=>d?.Role==target);
                if(die==null||die.IsNoRoll||die.CheckType==EDiceValueType.None)return;
                if(die.OriginExtraAttr==ERoleExtraAttribute.Dodge&&Pass(die.Result))return;
                __0=EDiceResult.Success;
            }
        }
        // 阻止诱敌等外部清除。不要拦原生 Clear，行动结束、死亡、重开均需释放槽位。
        [HarmonyPatch(typeof(BattleSkillData),nameof(BattleSkillData.CanBeCancelled),MethodType.Getter)]
        static class KeepRoofAction {
            static void Postfix(BattleSkillData __instance,ref bool __result){
                if(__result&&IsRoofBoss(__instance.Role))__result=false;
            }
        }
        // 缴械直接遍历行动目标，绕过 GetTargets。仅为这次缴械分配独立目标表。
        [HarmonyPatch(typeof(DisarmOption),nameof(DisarmOption.Run))]
        static class RoofDisarm {
            static bool Prefix(ref BattleActiveBehaviorData __0,ref Task __result){
                var targets=__0?.Targets;
                if(targets==null||!targets.Exists(IsRoofBoss))return true;
                var others=targets.FindAll(y=>y!=null&&!IsRoofBoss(y));
                if(others.Count==0){__result=Task.CompletedTask;return false;}
#if DEP_CURRENT
                __0=new BattleActiveBehaviorData{Key=__0.Key,TargetsKey=others.Select(y=>y.Key).ToList()};
#else
                __0=new BattleActiveBehaviorData{Self=__0.Self,Targets=others};
#endif
                return true;
            }
        }
        // 原版直接改异常状态时先写入昏迷，后申请 101。不能只依赖特质表的状态免疫。
        [HarmonyPatch(typeof(BattleRole),nameof(BattleRole.SetAbnormalState))]
        static class RoofComa {
            static bool Prefix(BattleRole __instance,EAbnormalState __0,ref Task __result){
                if(__0!=EAbnormalState.Coma||!IsRoofBoss(__instance))return true;
                __result=Task.CompletedTask;
                return false;
            }
        }
        [HarmonyPatch(typeof(Buff_ComaBuff),nameof(Buff_ComaBuff.OnAction))]
        static class RoofComaEffect {
            static bool Prefix(BattleRole __1,ref Task __result){
                if(!IsRoofBoss(__1))return true;
                __result=Task.CompletedTask;
                return false;
            }
        }
        [HarmonyPatch(typeof(BattleSkillBaseOption),nameof(BattleSkillBaseOption.GetTargets))]
        static class KeepForcedRoofAction {
            static void Postfix(BattleSkillBaseOption __instance,BattleActiveBehaviorData __0,ref List<BattleRole> __result){
                // 原生邪眼术有二次群伤，恐惧注入术还会施加虚弱。仅过滤两种法术的实际结算目标。
                bool blockedSpell=__0?.MagicData?.Id is 6 or 8&&__instance is BuffChangeOption or DirectDamageOption;
                if((blockedSpell||__instance is ClearCurrentActionOption)&&__result!=null&&__result.Exists(IsRoofBoss))
                    __result=__result.Where(y=>!IsRoofBoss(y)).ToList();
            }
        }
        const int DamageDown=886356;
        // 人类模板初始化时会把体质和意志都限制为 90。只替换这一个敌方模板的范围。
        [HarmonyPatch(typeof(RoleData),"_LimitAttrRange")]
        static class RoofLimits {
            static bool Prefix(BaseAttribute __0,CharacterData __1){
                if(__1?.CharacterId!=RoofBoss||__0==null)return true;
                foreach(var entry in __0.AttrDict){
                    var value=entry.Value;
                    value.SetMinMax(value._baseValue,Math.Max(90,value._baseValue));
                }
                return false;
            }
        }
        [HarmonyPatch(typeof(RoleData),nameof(RoleData.ChangeMaxValue))]
        static class RoofCap {
            static void Prefix(RoleData __instance,bool __0,string __1,ref EHeroAttribute __3,ref EExploreSkill __4){
                if(!__0||!IsRoofBoss(__instance.Role)||!int.TryParse(__1,out int delta)||delta>=0)return;
                __3=EHeroAttribute.None;__4=EExploreSkill.None;
            }
        }
        // 直接改写变量的效果也不能穿过基础值。额外属性和检定区间不经过此入口。
        [HarmonyPatch(typeof(RoleData),nameof(RoleData.GetSkillValue))]
        static class RoofSkillFloor {
            static void Postfix(RoleData __instance,EExploreSkill __0,ref int __result){
                if(!IsRoofBoss(__instance.Role)||__0==EExploreSkill.None)return;
                int floor=__instance.RoleSkills?.Find(p=>p.SkillType==__0)?.SkillValue?._baseValue??0;
                __result=Math.Max(__result,floor);
            }
        }

        static int RoofImpact(BattleRole y,int id,int n){
            if(!IsRoofBoss(y)||n<=0)return n;
            return Rules.Scale(n,Unmasked(y)?250:500);
        }
        static bool HasBlade(BattleRole y)=>Layers(y,Blade)>0;
        [HarmonyPatch(typeof(BuffHelper),nameof(BuffHelper.HaveImmunizationBuff))]
        static class BladeStun {
#if DEP_CURRENT
            static void Postfix(RoleData __0,int __1,ref bool __result){
                if(__1==B.StunnedId&&__0!=null&&(IsRoofBoss(__0.Role)||
                    (__0==HurtTarget.Value?.Data&&HasBlade(HurtTarget.Value))))__result=true;
#else
            static void Postfix(BattleRole __0,int __1,ref bool __result){
                if(__1==B.StunnedId&&__0!=null&&(IsRoofBoss(__0)||
                    (__0==HurtTarget.Value&&HasBlade(__0))))__result=true;
#endif
            }
        }
#if DEP_CURRENT
        [HarmonyPatch(typeof(BuffHelper),nameof(BuffHelper.AddBuff),new[]{typeof(BattleRole),typeof(BattleRole),typeof(int),typeof(bool),typeof(object[]),typeof(DyncBuffAttrData)})]
        static class RoofSources {
            static void Prefix(BattleRole __0,BattleRole __1,int __2){
                if(!IsRoofBoss(__0)||StateFor(__0)?.Roof is not {} r)return;
                if(__0==__1)r.Own.Add(__2);
                else if(__0.GetBuff(__2)==null)r.Own.Remove(__2);
#else
        [HarmonyPatch(typeof(BuffHelper),nameof(BuffHelper.AddBuff),new[]{typeof(BattleRole),typeof(BattleRole),typeof(BuffData),typeof(bool),typeof(object[])})]
        static class RoofSources {
            static void Prefix(BattleRole __0,BattleRole __1,BuffData __2){
                if(__2==null||!IsRoofBoss(__0)||StateFor(__0)?.Roof is not {} r)return;
                if(__0==__1)r.Own.Add(__2.Id);
                else if(__0.GetBuff(__2.Id)==null)r.Own.Remove(__2.Id);
#endif
            }
        }
        // 在掷出实际数值后只替换本次事件对应的字段。来源表和其他角色仍然能复用同一条配置。
        static ChangeAttrData CopyChange(ChangeAttrData a)=>new ChangeAttrData{
#if DEP_CURRENT
            RoleAttrs=a.RoleAttrs,RoleSkills=a.RoleSkills,RoleExAttrs=a.RoleExAttrs,
            RoleSystemAttrs=a.RoleSystemAttrs,ExDiceDatas=a.ExDiceDatas,
            AllowSameSourceStack=a.AllowSameSourceStack,RecordModuleSkillGrowth=a.RecordModuleSkillGrowth,
            GrowthOperation=a.GrowthOperation,GrowthTraitId=a.GrowthTraitId,ChangeAttrQuickFlags=a.ChangeAttrQuickFlags,
            EditorSkillCategory=a.EditorSkillCategory,EditorSkillChangeValue=a.EditorSkillChangeValue,HideHudNumbers=a.HideHudNumbers,
#endif
            RoleAttr=a.RoleAttr,RoleSkill=a.RoleSkill,RoleExAttr=a.RoleExAttr,
            RoleSystemAttr=a.RoleSystemAttr,ExDiceData=a.ExDiceData,IsTrackSource=a.IsTrackSource};
        internal static void GuardAttributes(RoleData role,ref ChangeAttrData change){
            if(role==null||change==null)return;
            var attr=change.RoleAttr;var skill=change.RoleSkill;
            bool hasAttr=attr!=null&&attr.Type!=EHeroAttribute.None;
            bool hasSkill=skill!=null&&skill.Type!=EExploreSkill.None;
            bool hasList=false;
#if DEP_CURRENT
            hasList=change.RoleAttrs?.Count>0||change.RoleSkills?.Count>0;
#endif
            if(!hasAttr&&!hasSkill&&!hasList)return;
            var copy=CopyChange(change);
#if DEP_CURRENT
            // OnConfigReady 会将单项移入列表并置空。只修改本次掷出的值，不动其他属性及共享配置。
            if(change.RoleAttrs?.Count>0){
                copy.RoleAttrs=new();
                foreach(var item in change.RoleAttrs){
                    if(item==null||item.Type==EHeroAttribute.None)continue;
                    int n=item.GetValue(role);
                    if(n>=0)copy.RoleAttrs.Add(new(){Type=item.Type,Value=n.ToString()});
                }
            }
            if(change.RoleSkills?.Count>0){
                copy.RoleSkills=new();
                foreach(var item in change.RoleSkills){
                    if(item==null||item.Type==EExploreSkill.None)continue;
                    int n=item.GetValue(role);
                    if(n>=0)copy.RoleSkills.Add(new(){Type=item.Type,Value=n.ToString()});
                }
            }
#endif
            if(hasAttr){
                int n=attr.GetValue(role);
                copy.RoleAttr=n<0?new RoleParamVariableData<EHeroAttribute>():
                    new RoleParamVariableData<EHeroAttribute>{Type=attr.Type,Value=n.ToString()};
            }
            if(hasSkill){
                int n=skill.GetValue(role);
                copy.RoleSkill=n<0?new RoleParamVariableData<EExploreSkill>():
                    new RoleParamVariableData<EExploreSkill>{Type=skill.Type,Value=n.ToString()};
            }
            change=copy;
        }
        static RoleParamVariableData<ERoleExtraAttribute> HpChange(ChangeAttrData data){
            if(data.RoleExAttr?.Type==ERoleExtraAttribute.CurrentHp)return data.RoleExAttr;
#if DEP_CURRENT
            return data.RoleExAttrs?.Find(v=>v?.Type==ERoleExtraAttribute.CurrentHp);
#else
            return null;
#endif
        }
        static ChangeAttrData SetHpChange(ChangeAttrData src,RoleParamVariableData<ERoleExtraAttribute> hp,int amount){
            var data=CopyChange(src);
            var item=new RoleParamVariableData<ERoleExtraAttribute>{Type=ERoleExtraAttribute.CurrentHp,Value=amount.ToString()};
#if DEP_CURRENT
            if(!ReferenceEquals(hp,src.RoleExAttr)){
                data.RoleExAttrs=new(src.RoleExAttrs);
                data.RoleExAttrs[data.RoleExAttrs.IndexOf(hp)]=item;
                return data;
            }
#endif
            data.RoleExAttr=item;
            return data;
        }
        // 仅给这一次原生受击飘字还原锁血前的伤害。真实体力、伤害事件和吸血仍走截断后的值。
#if DEP_CURRENT
        static IDisposable ShowGuardNumber(BattleRole target,(int value,int expected) number,BattleSettlementContext settlement){
            if(number.value<=0||CoreHelper.IsInNetworkWorld||target.Model==null||target.Model.Hud==null)return null;
            if(number.expected>0)return DeferredDamageNumbers.ReplaceNext(target,number.value,number.expected);
            // 完全挡住时按原生的即时或批量路径补字，保留本段的暴击样式和演出时机。
            if(settlement!=null)settlement.RecordHudNum(target,number.value,true);
            else GameplayPresentationSync.ShowBattleHudNum(target,number.value,true);
            return null;
        }
#else
        static readonly AsyncLocal<(HUDElement hud,int damage)> GuardNumber=new();
        [HarmonyPatch(typeof(HUDElement),nameof(HUDElement.ShowHudNum))]
        static class GuardDamageText {
            [HarmonyPriority(Priority.First)]
            static void Prefix(HUDElement __instance,ref int __0,bool __2){
                if(__2)Replace(__instance,ref __0);
            }
            internal static void Replace(HUDElement hud,ref int damage){
                var number=GuardNumber.Value;
                if(number.damage<=0||!ReferenceEquals(number.hud,hud))return;
                GuardNumber.Value=default;
                damage=number.damage;
            }
        }
#endif
        // SetDamage、破裂和直接扣除体力在这里汇合。按人记录本回合免疫，共用次数先扣再刷新图标。
        [HarmonyPatch(typeof(RoleData),nameof(RoleData._ChangeAttr))]
        static class RoofChanges {
#if DEP_CURRENT
            static void Prefix(RoleData __instance,bool __0,ref ChangeAttrData __1,BattleRole __6,BattleSettlementContext __8,out (State sync,BattleRole prior,IDisposable number) __state){
#else
            static void Prefix(RoleData __instance,bool __0,ref ChangeAttrData __1,bool __4,BattleRole __6,out (State sync,BattleRole prior,(HUDElement hud,int damage) number) __state){
#endif
#if DEP_CURRENT
                __state=(null,HurtTarget.Value,null);
#else
                __state=(null,HurtTarget.Value,GuardNumber.Value);
                if(__state.number.damage>0)GuardNumber.Value=default;
#endif
                if(!__0||__1==null||!BattleHelper.IsInBattle||__instance.Role is not {} y)return;
                bool boss=IsRoofBoss(y);
                if(boss)GuardAttributes(__instance,ref __1);
                if(HpChange(__1) is not {} hpChange)return;
                bool stopped=false;
                if(boss&&StateFor(y)?.Roof?.Open==true){
                    // 直扣、持续伤害也经此处。外部状态若移除了原生下限，在实际改血前恢复。
                    stopped=Stopped(y);
                    if(!stopped&&__instance.HpBottomLimit?.SourceKey!=LockKey)
                        __instance.AddHpBottomLimit(RoofRules.DuelHp,LockKey);
                }
                int floor=0;
#if DEP_CURRENT
                if(__instance.HpBottomLimit?.SourceKey==LockKey)floor=__instance.HpBottomLimit.BottomValue;
#endif
                var x=y.IsAlly?RoofActor():null;var s=StateFor(x);var r=s?.Roof;
                bool protectedRole=r!=null&&(y==s.Mistaken||r.Shared.Contains(y));
                bool reunion=y.IsAlly&&y.GetTraitData(Reunion)!=null;
                if(!stopped&&(!Alive(y)||!protectedRole&&!reunion&&floor<=0))return;
                int requested=hpChange.GetValue(__instance);
                int amount=stopped?0:requested;
                if(protectedRole){
                    // 刃在发放后持续到回合末。血缘单独检查非召唤队友，再由共享池承担致死伤害。
                    var result=RoofRules.GuardHp(Hp(y),amount,r.Saved.Contains(y),
                        y==s.Mistaken&&(HasBlade(y)||HasCompany(y)),r.Shared.Contains(y),r.Stock);
                    amount=result.amount;
                    if(result.spend){
                        r.Saved.Add(y);r.Stock--;__state.sync=s;
                        // 只有第一阶段终端 IV 将消耗保命当成击杀。警告必须真正击杀指令对象。
                        if(!r.Open&&(__6==x||RoofDamager.Value==x))CountKill(s,y);
                    }
                    if(amount<0&&y==s.Mistaken)HurtTarget.Value=y;
                }
                if(reunion&&BattleHelper.FightContent is {} battle)
                    amount=RewardOf(battle,y).Guard(Hp(y),amount,battle.Round);
                // 所有保命判定完成后只处理一次。正式版 playAnim 不控制飘字，专属数字由原调用者负责。
#if DEP_CURRENT
                if(!__1.HideHudNumbers)
                    __state.number=ShowGuardNumber(y,RoofRules.GuardDisplay(requested,amount,Hp(y),floor),__8);
#else
                if(__4&&requested<amount&&y.Model!=null&&y.Model.Hud!=null){
                    if(amount<0)GuardNumber.Value=(y.Model.Hud,-requested);
                    else y.Model.Hud.ShowHudNum(-requested,y.Model.transform,true);
                }
#endif
                __1=SetHpChange(__1,hpChange,amount);
            }
#if DEP_CURRENT
            static void Postfix((State sync,BattleRole prior,IDisposable number) __state,ref Task __result){
#else
            static void Postfix((State sync,BattleRole prior,(HUDElement hud,int damage) number) __state,ref Task __result){
#endif
                if(__state.sync!=null)__result=SyncStock(__result,__state.sync);
            }
#if DEP_CURRENT
            static void Finalizer((State sync,BattleRole prior,IDisposable number) __state){
#else
            static void Finalizer((State sync,BattleRole prior,(HUDElement hud,int damage) number) __state){
#endif
#if DEP_CURRENT
                __state.number?.Dispose();
#else
                if(__state.number.damage>0||GuardNumber.Value.damage>0)GuardNumber.Value=__state.number;
#endif
                if(HurtTarget.Value!=__state.prior)HurtTarget.Value=__state.prior;
            }
            static async Task SyncStock(Task prior,State s){
                await prior;
                var x=RoofActor();
                if(s.Roof is not {} r||StateFor(x)!=s)return;
                foreach(var y in r.Shared)await SetCrown(x,r,y);
            }
        }
        static Task GrantSteadfast(BattleRole x,RoofBattle roof){
            if(!BattleHelper.IsInBattle||BattleHelper.GameOptionIsBreak||!Alive(x)||
                BattleHelper.FightContent is not {} fight||fight.IsFightOver||
                StateFor(x) is not {} state||state.Roof!=roof||state.End==fight.Round)return Task.CompletedTask;
            // 若这次扣血没派发 HpChange，按落地后的生命值补记。同一个血量重复读不会多算。
            roof.FatherLoss.Observe(fight.Round,Hp(x));
            if(!roof.FatherLoss.Claim(fight.Round)||
                (x.GetTraitData(886342)==null&&x.GetTraitData(886354)==null))return Task.CompletedTask;
            return Give(x,x,B.SteadfastId,1);
        }
#if DEP_CURRENT
        // 原生伤害先触发 HpChange，之后框架在此入口的前置统计已有坚守的受伤量。
        // 到后置才发新状态，跨过 20 点的这一击不会同时推进坚守自身的档位。
        [HarmonyPatch(typeof(BattleRuntimeRuleDispatcher),nameof(BattleRuntimeRuleDispatcher.NotifyActualHpDamage))]
        static class FatherDamage {
            static void Postfix(BattleRole __1,int __2,ref Task __result){
                if(__2>0&&IsRoofBoss(__1)&&StateFor(__1)?.Roof is {} roof)
                    __result=After(__result,__1,roof);
            }
            static async Task After(Task original,BattleRole x,RoofBattle roof){
                await original;
                await GrantSteadfast(x,roof);
            }
        }
#endif
        static readonly AsyncLocal<BattleRole> RoofDamager=new(),HurtTarget=new();
        [HarmonyPatch(typeof(BattleRole),nameof(BattleRole.SetDamage))]
        static class RoofPayment {
            static void Prefix(BattleRole __instance,uint __0,RoleHitData __3,out (BattleRole source,BattleRole victim,RoofBattle roof) __state){
                var roof=IsRoofBoss(__instance)?StateFor(__instance)?.Roof:null;
                __state=(RoofDamager.Value,HurtTarget.Value,roof);
                if(roof!=null)roof.DamageDepth++;
                RoofDamager.Value=__3?.Attacker;
                HurtTarget.Value=__0>0?__instance:null;
            }
            static void Postfix(BattleRole __instance,(BattleRole source,BattleRole victim,RoofBattle roof) __state,ref Task __result){
                if(__state.roof!=null)__result=Finish(__result,__instance,__state.roof);
            }
            static async Task Finish(Task original,BattleRole x,RoofBattle roof){
                try{await original;}
                finally{roof.DamageDepth--;}
                // 没有净伤害通知时仍可能有独立耗血，例如受击时同步回血。
                if(roof.DamageDepth==0)await GrantSteadfast(x,roof);
            }
            static void Finalizer((BattleRole source,BattleRole victim,RoofBattle roof) __state){
                RoofDamager.Value=__state.source;HurtTarget.Value=__state.victim;
            }
        }
        [HarmonyPatch(typeof(BattleRole),nameof(BattleRole.OnHit))]
        static class RoofHit {
            static void Prefix(BattleRole __instance,BattleRole __0,out int __state){
                __state=Alive(__instance)&&(__instance==RoofActor()||IsRoofBoss(__0))?Hp(__instance):-1;
            }
            static void Postfix(BattleRole __instance,BattleRole __0,DamageAdditionalData __3,int __state,ref Task __result){
                if(__state>=0)__result=After(__result,__0,__instance,__3,__state);
                if(BattleHelper.FightContent is {} fight&&Alive(__0)&&__0.IsAlly!=__instance.IsAlly&&
                   WearsOracle(__0)&&Attack(__3))__result=OracleContact(__result,__0,__instance,fight,fight.Round);
            }
            static async Task After(Task prior,BattleRole a,BattleRole y,DamageAdditionalData extra,int before){
                await prior;
                var x=RoofActor();var s=StateFor(x);
                if(s?.Roof is not {} r||BattleHelper.GameOptionIsBreak)return;
                if(a==x&&y.IsAlly){
                    if(y.IsDeath||Hp(y)<=0)CountKill(s,y);
                    if(!Enemy(x,s.Target)&&!s.Running)await Retarget(x,s,true);
                }
                if(y!=x||!Alive(a)||!HasBlade(a)||!Attack(extra))return;
                var action=a.CurrentBehaviourData;
                if(action==null)return;
                r.Drain.TryGetValue(action,out int spent);
                int amount=Math.Min(1000-spent,Math.Max(0,before-Hp(y)));
                if(amount<=0)return;
                r.Drain[action]=spent+amount;
                int heal=(spent+amount+9)/10-(spent+9)/10;
                if(heal>0)await Change(a,ERoleExtraAttribute.CurrentHp,heal);
            }
        }
    }
}
