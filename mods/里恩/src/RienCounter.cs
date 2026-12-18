using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using BattleSkillEvent;
using Game;
using Game.SkillData;
using GamePlayEvent;
using HarmonyLib;
using MOD;
using UnityEngine.Events;
using Rng = UnityEngine.Random;

namespace RienPartner
{
    internal static partial class Rien
    {
        // 与 LucioGuard 一样，在选招结束后按实际行动对象去重，先锁定槽数。
        // 技艺自己的 Run 可能先于敌人结束，不能等到受击时才查看当前槽。
        static readonly Type SlotApi=AccessTools.TypeByName("DuoActionSlot.ExtraActionSlotApi");
        static T BindSlotApi<T>(string name) where T:Delegate {
            var method=SlotApi==null?null:AccessTools.Method(SlotApi,name);
            return method==null?null:Delegate.CreateDelegate(typeof(T),method,false) as T;
        }
        static readonly Func<BattleRole,int> SlotCount=BindSlotApi<Func<BattleRole,int>>("GetSlotCount");
        static readonly Func<BattleRole,int,BattleActiveBehaviorData> SlotData=BindSlotApi<Func<BattleRole,int,BattleActiveBehaviorData>>("GetSlotData");

        static int CountCounters(BattleRole x){
            var slots=new HashSet<BattleActiveBehaviorData>();
            void Add(BattleActiveBehaviorData slot){
                if(slot?.BattleSkillData?.Id==Counter&&!slot.ActionFinish)slots.Add(slot);
            }
            Add(x.CurrentBehaviourData);
            if(SlotCount!=null&&SlotData!=null){
                int count=SlotCount(x);
                for(int i=0;i<count;i++)Add(SlotData(x,i));
            }
            return slots.Count;
        }
        static void CaptureCounters(BattleRole x,State s){
            if(s.CountersSet)return;
            // 反击次数会消耗，装备减伤和下令守护始终按本轮锁定的不同槽数计算。
            s.CounterSlots=CountCounters(x);
            s.CountersSet=true;
        }
        [HarmonyPatch(typeof(BattleRole),nameof(BattleRole.TriggerBuffs),new[]{typeof(EBuffTriggerType),typeof(object[])})]
        static class CounterSlots {
            static void Prefix(BattleRole __instance,EBuffTriggerType __0){
                if(__0==EBuffTriggerType.RoundStart&&BattleHelper.FightContent?.CurrentPhase==EFightPhase.ResultStage&&
                    Mine(__instance)&&StateFor(__instance) is {} s)CaptureCounters(__instance,s);
            }
        }

        // 一次来袭最多占用一个槽。反击在敌人整次行动结束后发出，不能插进伤害回调。
        sealed class Reply {
            public BattleRole Defender;
            public State State;
            public bool Held,Through;
        }
        sealed class CounterWindow {
            public readonly Dictionary<BattleRole,DiceResultData> Defence=new();
            public readonly Dictionary<BattleRole,Reply> Used=new();
        }
        static readonly ConditionalWeakTable<BattleActiveBehaviorData,CounterWindow> Counters=new();
        // 与瓦伦希娜 StrikeProfiles.ExecutionId、LucioGuard 对齐，无需安装该模组也能独立运行。
        static bool Execution(BattleActiveBehaviorData action)=>action?.BattleSkillData?.Id==885129;
        static bool Threat(BattleActiveBehaviorData action){
            if(action==null||Execution(action))return false;
            if(action.MagicData?.Config is {} magic)
                return magic.Type is not (EMagicType.Defence or EMagicType.Gain)&&
                    (magic.Type==EMagicType.Attack||magic.NeedDamage||
                     action.TargetSelectType is ETargetSelect.Enemy_Single or ETargetSelect.Enemy_All or ETargetSelect.Enemy_Random);
            return action.IsAttackAction||action.IsThrowItemSkill||action.BattleSkillData?.Config?.NeedDamage==true;
        }
        static bool CanRespond(BattleRole x,BattleRole attacker){
            return Mine(x)&&!Stopped(x)&&Alive(x)&&Alive(attacker)&&attacker.IsAlly!=x.IsAlly&&!x.IsUnableAct&&!x.IsGrabbed&&
                !x.HaveRoleTag(ERoleTag.BeCharmed)&&!BattleHelper.GameOptionIsBreak;
        }
        static bool Available(BattleRole x,BattleRole attacker,out State s){
            s=null;
            if(!CanRespond(x,attacker)||(s=StateFor(x))==null||s.Running||s.End==s.Round)return false;
            CaptureCounters(x,s);
            return s.CounterSpent<s.CounterSlots;
        }
        static DiceResultData CombatDie(BattleRole x){
            const EExploreSkill skill=EExploreSkill.Combat;
#if DEP_CURRENT
            return new DiceResultData{Key=x.Key,CheckType=EDiceValueType.Skill,CheckId=(int)skill,
#else
            return new DiceResultData{Role=x,CheckType=EDiceValueType.Skill,CheckId=(int)skill,
#endif
                OriginSkill=skill,CheckNameKey=skill.GetLocalizationKeyData(),IsSkillCompareDice=true,
                CheckValue=BattleHelper.GetDiceCheckValue(x,skill,isCompareDice:true)};
        }
        static bool Holds(EDiceResult defence,EDiceResult attack)=>
            Pass(defence)&&defence.GetLevel()>=attack.GetLevel();
        static async Task ShowClash(BattleRole x,DiceResultData attack,DiceResultData defence){
            if(x.Model!=null&&x.Model.Hud!=null)
                await PrefabSingleton<UIBattlePanel>.Instance.PlayCompareDiceAnim(attack,defence,selfCompare:true);
        }

        // 单体和群体闪避都在此异步流程中调用 StrickBackProcess。限定来袭者和原生闪避骰，
        // 避免把其他技能或状态单独发起的反击改成抽取武器。
        static readonly AsyncLocal<BattleActiveBehaviorData> Rolling=new();
        [HarmonyPatch(typeof(BattleActiveBehaviorData),nameof(BattleActiveBehaviorData.DiceShowAndTriggerEffectProcess))]
        static class TrackIncomingDice {
            static void Prefix(BattleActiveBehaviorData __instance,out BattleActiveBehaviorData __state){
                __state=Rolling.Value;
                Rolling.Value=__instance;
            }
            static void Finalizer(BattleActiveBehaviorData __state)=>Rolling.Value=__state;
        }
        [HarmonyPatch(typeof(BattleHelper),nameof(BattleHelper.StrickBackProcess))]
        static class DodgeCounter {
            [HarmonyPriority(Priority.First)]
            static bool Prefix(BattleRole __0,BattleRole __1,ref Task __result){
                var x=__0;var attacker=__1;var action=Rolling.Value;
                if(Stopped(x)){__result=Task.CompletedTask;return false;}
                if(action==null||attacker==null||action.Self!=attacker)return true;
                // 只拦当前这次闪避引出的原生回击。技艺反击和预知整招结束后的解兔有自己的入口。
                if(Wears(attacker,Staff)&&CounterDice.Dice(action)?.Exists(d=>d?.Role==x&&!d.IsNoRoll&&
                    (d.OriginExtraAttr==ERoleExtraAttribute.Dodge||
                     d.CheckType==EDiceValueType.ExtraAttr&&d.CheckId==(int)ERoleExtraAttribute.Dodge))==true){
                    __result=Task.CompletedTask;
                    return false;
                }
                if(!Mine(x))return true;
                if(Execution(action)||Counters.TryGetValue(action,out var window)&&window.Used.ContainsKey(x)){
                    __result=Task.CompletedTask;
                    return false;
                }
                if(CounterDice.Dice(action)?.Exists(d=>d?.Role==x&&d.OriginExtraAttr==ERoleExtraAttribute.Dodge)!=true)
                    return true;
                __result=Task.CompletedTask;
                if(!CanRespond(x,attacker))return false;
                // 保留原版黑手套对闪避反击的限制。
                if(attacker.EnableExtraCheck&&BattleHelper.GetExtraVaule(ERoleExtraAttribute.Dodge,x.Data)<
                    BattleHelper.GetSkillVaule(EExploreSkill.Combat,attacker.Data))return false;
                var s=StateFor(x,true);
                if(s!=null&&!s.Running&&s.CounterFocus==null)__result=Respond(x,s,attacker);
                return false;
            }
        }

        // 有原生守方骰时只替换本批中里恩的闪避骰，保留同批其他目标和奖惩骰。
        [HarmonyPatch(typeof(BattleActiveBehaviorData),nameof(BattleActiveBehaviorData.DiceShowAndTriggerEffectProcess))]
        static class CounterDice {
            [HarmonyPriority(Priority.First)]
            static void Prefix(BattleActiveBehaviorData __instance,ref List<DiceResultData> ____targetDices,out List<DiceResultData> __state){
                __state=null;
                var a=__instance;
                if(a.BattleSkillData?.Id==Daughter)return;
                if(____targetDices==null||a.RollDice==null||a.RollDice.CheckType==EDiceValueType.None||!Threat(a))return;
                for(int i=0;i<____targetDices.Count;i++){
                    var d=____targetDices[i];
                    if(d?.Role==null||!(d.IsNoRoll||d.CheckType==EDiceValueType.ExtraAttr&&d.CheckId==(int)ERoleExtraAttribute.Dodge)
                        ||!Available(d.Role,a.Self,out _)||!a.Targets.Contains(d.Role))continue;
                    var window=Counters.GetOrCreateValue(a);
                    if(window.Used.ContainsKey(d.Role))continue;
                    if(__state==null){__state=____targetDices;____targetDices=new List<DiceResultData>(__state);}
                    var combat=CombatDie(d.Role);
                    combat.IsSkillCompareDice=d.IsSkillCompareDice;
                    combat.TmpRewardDice=d.TmpRewardDice;combat.TmpPunishDice=d.TmpPunishDice;
                    window.Defence[d.Role]=____targetDices[i]=combat;
                }
            }
            internal static readonly AccessTools.FieldRef<BattleActiveBehaviorData,List<DiceResultData>> Dice=
                AccessTools.FieldRefAccess<BattleActiveBehaviorData,List<DiceResultData>>("_targetDices");
            static void Postfix(BattleActiveBehaviorData __instance,List<DiceResultData> ____targetDices,List<DiceResultData> __state,ref Task __result){
                if(__state!=null)__result=Restore(__result,__instance,____targetDices,__state);
            }
            static async Task Restore(Task original,BattleActiveBehaviorData a,List<DiceResultData> batch,List<DiceResultData> prior){
                try{await original;}finally{if(ReferenceEquals(Dice(a),batch))Dice(a)=prior;}
            }
        }

        [HarmonyPatch(typeof(BattleActiveBehaviorData),nameof(BattleActiveBehaviorData.ActionEffectProcess))]
        static class Defend {
            static bool Prefix(BattleActiveBehaviorData __instance,EDiceResult __0,List<BattleRole> __1,
                bool __2,bool __3,UnityAction __4,bool __5,ParamTransmitionData __6,bool __7,ref Task __result){
                var a=__instance;
                if(a.BattleSkillData?.Id==Daughter||__0==EDiceResult.None||__1==null||!__1.Exists(Mine)||!Threat(a))return true;
                // 只在尚未对抗的目标上介入，分流后的原生结算沿用原回调。
                if(!__1.Exists(x=>Counters.TryGetValue(a,out var w)&&w.Used.TryGetValue(x,out var previous)
                    ?previous.Held&&!previous.Through&&Pass(__0):Available(x,a.Self,out _)))return true;
                __result=Resolve(a,__0,new List<BattleRole>(__1),__2,__3,__4,__5,__6,__7);
                return false;
            }
            static async Task Resolve(BattleActiveBehaviorData a,EDiceResult result,List<BattleRole> targets,
                bool offhand,bool area,UnityAction callback,bool pursue,ParamTransmitionData data,bool ignore){
                var window=Counters.GetOrCreateValue(a);
                var held=new List<BattleRole>();
                foreach(var x in targets.Distinct()){
                    if(window.Used.TryGetValue(x,out var previous)){
                        if(previous.Held&&!previous.Through)held.Add(x);
                        continue;
                    }
                    if(!Available(x,a.Self,out var s))continue;
                    var reply=new Reply{Defender=x,State=s};
                    window.Used.Add(x,reply);s.CounterSpent++;
                    // 单方攻击保留已掷出的攻击骰。无检定攻击才补双方斗殴骰。
                    var attack=a.RollDice;
                    if(!window.Defence.TryGetValue(x,out var defence)||defence.Result==EDiceResult.None){
                        defence=CombatDie(x);
                        var dice=new List<DiceResultData>();
                        if(attack==null||attack.CheckType==EDiceValueType.None||attack.Result==EDiceResult.None){
                            attack=CombatDie(a.Self);dice.Add(attack);
                        }
                        dice.Add(defence);
                        await BattleHelper.UpdateDiceResultData(dice);
                        await ShowClash(x,attack,defence);
                    }
                    reply.Held=Holds(defence.Result,attack.Result);
                    if(reply.Held&&HasBlade(a.Self)&&IsRoofBoss(x))
                        reply.Through=!await DodgeRoof(x,a);
                    if(reply.Held&&!reply.Through)held.Add(x);
                }
                var rest=targets.Where(t=>!held.Contains(t)).ToList();
                if(held.Count!=0)
                    await a.ActionEffectProcess(EDiceResult.Fail,held,offhand,area,rest.Count==0?callback:null,pursue,data,ignore);
                if(rest.Count!=0){
                    bool through=rest.Count==1&&window.Used.TryGetValue(rest[0],out var used)&&used.Through;
                    await a.ActionEffectProcess(through?EDiceResult.Success:result,rest,offhand,area,callback,pursue,data,ignore);
                }
            }
        }
#if DEP_CURRENT
        [HarmonyPatch(typeof(BattleActiveBehaviorData),nameof(BattleActiveBehaviorData.Run),new[]{typeof(Action<BattleActiveBehaviorData>)})]
#else
        [HarmonyPatch(typeof(BattleActiveBehaviorData),nameof(BattleActiveBehaviorData.Run))]
#endif
        static class ReturnStrike {
            static void Prefix(BattleActiveBehaviorData __instance){
                if(__instance.BattleSkillData?.Id==Counter&&!Actions.TryGetValue(__instance,out _)&&Mine(__instance.Self)&&StateFor(__instance.Self) is {} s)
                    CaptureCounters(__instance.Self,s);
            }
            static void Postfix(BattleActiveBehaviorData __instance,ref Task __result)=>
                __result=After(__result,__instance,__instance.Self);
            static async Task After(Task original,BattleActiveBehaviorData action,BattleRole attacker){
                try{await original;}
                catch{Counters.Remove(action);throw;}
                if(!Counters.TryGetValue(action,out var w))return;
                Counters.Remove(action);
                if(Execution(action))return;
                foreach(var reply in w.Used.Values)await Respond(reply.Defender,reply.State,attacker,reply);
            }
        }
        // 原技艺是无骰的自身技能。反击单独配置斗殴对闪避，不依赖手牌或修改原技艺。
        // 只进入 Run 的攻击窗口和分段流程，不重放手牌、消耗行动槽或改变角色的原行动。
        static async Task CounterAttack(Strike a){
#if DEP_CURRENT
            var skill=new BattleSkillData{RoleKey=a.Actor.Key};
            InstallTemporary(skill,a.Actor,new BattleSkillTableData{
#else
            var skill=new BattleSkillData{Role=a.Actor};
            skill.Install(new BattleSkillTableData{
#endif
                Id=Counter,Name=a.Skill.Config.Name,ActionType=EBattleActionType.Attack,SkillType=ESkillType.Attack,
                NeedDice=true,DiceType=EDiceType.Normal,DiceCheckType=EDiceCheckType.OneByOne,
                DiceConfig=new DiceCheckConfigData{
                    SelfDiceData=new DiceCheckElementData{
                        TargetType=ETargetType.Self,TargetResult=EDiceResult.Success,CheckValueRatio=1,
                        CheckType=EDiceValueType.Skill,Skill=EExploreSkill.Combat},
                    TargetDiceData=new DiceCheckElementData{
                        TargetType=ETargetType.SelectTarget,TargetResult=EDiceResult.Fail,CheckValueRatio=1,
                        CheckType=EDiceValueType.ExtraAttr,ExtraAttr=ERoleExtraAttribute.Dodge}
                }
            });
            var action=new BattleActiveBehaviorData{
#if DEP_CURRENT
                Key=a.Actor.Key,ActionType=EBattleActionType.Attack,TemporarySkillData=skill,BattleSkillDataSourceKey=skill.SourceKey,
                TargetSelectType=ETargetSelect.Enemy_Single,TargetsKey=new List<string>{a.CounterTarget.Key}
#else
                Self=a.Actor,ActionType=EBattleActionType.Attack,BattleSkillData=skill,
                TargetSelectType=ETargetSelect.Enemy_Single,Targets=new List<BattleRole>{a.CounterTarget}
#endif
            };
            Actions.Add(action,a);
            try{await action.Run();}
            finally{Actions.Remove(action);}
        }
#if DEP_CURRENT
        [HarmonyPatch(typeof(BattleActiveBehaviorData),nameof(BattleActiveBehaviorData.Run),new[]{typeof(Action<BattleActiveBehaviorData>)})]
#else
        [HarmonyPatch(typeof(BattleActiveBehaviorData),nameof(BattleActiveBehaviorData.Run))]
#endif
        static class CounterAction {
            [HarmonyPriority(Priority.Last)]
            static bool Prefix(BattleActiveBehaviorData __instance,ref Task __result){
                if(Stopped(__instance.Self)){
                    __result=__instance.ClearOnActionEnd();return false;
                }
                if(!Actions.TryGetValue(__instance,out var a)||a.CounterTarget==null)return true;
                __result=Run(__instance,a);
                return false;
            }
            static async Task Run(BattleActiveBehaviorData action,Strike a){
                action.IsRunning=true;
                try{await Play(action,a);}
                finally{await action.ClearOnActionEnd();}
            }
        }
        // 普通闪避反击仅一段。技艺反击在防守判定后直接逐段对抗闪避。
        static async Task Respond(BattleRole x,State s,BattleRole attacker,Reply reply=null){
            if(!CanRespond(x,attacker)||StateFor(x)!=s)return;
            var skill=s.Roof==null?x.Data.BattleSkills.Find(k=>k.Id==Counter):RoofSkill(x,Counter);
            if(skill?.Config==null)return;
            int missingAtStart=s.Roof?.Weapons??s.Bits;
            await x.TriggerBuffs(EBuffTriggerType.StrickBackStart);
            try{
                s.CounterFocus=attacker;
                Aura.FaceTarget(x,attacker);
                if(!CanRespond(x,attacker)||StateFor(x)!=s)return;
                var log=reply==null?BattleHelper.FightContent?.LogRecorder:null;
                log?.AddBattleSkillEffectLog(new BattleSkillEffectLogData{LogType=EBattleLogType.BattleSkill,
#if DEP_CURRENT
                    EffectType=EBattleLogEffectType.StrickBack},BattleLogEffectArguments.Roles(
                    new BattleLogRoleReference{RoleKey=x.Key},new BattleLogRoleReference{RoleKey=attacker.Key}));
#else
                    EffectType=EBattleLogEffectType.StrickBack},x,attacker);
#endif
                // 防守失败仍出招，伙伴三段、屋顶两段。
                var strike=new Strike{State=s,Actor=x,Skill=skill,CounterTarget=attacker,
                    DodgeCounter=reply==null,Weakened=reply!=null&&!reply.Held,
                    Weapons=reply==null?new[]{Rules.AnyWeapon(Rng.value)}:
                        s.Roof!=null?RoofRules.Missing(missingAtStart,()=>Rng.value):
                        Enumerable.Range(0,3).Select(_=>Rules.CounterWeapon(missingAtStart,Rng.value)).ToArray()};
                await CounterAttack(strike);
                if(log!=null&&BattleHelper.IsInBattle&&BattleHelper.FightContent?.LogRecorder==log&&PrefabSingleton<UIBattlePanel>.HasInstance)
#if DEP_CURRENT
                    await PrefabSingleton<UIBattlePanel>.Instance.ShowBattleLog(log.CommitBattleSkillLog(true));
#else
                    await PrefabSingleton<UIBattlePanel>.Instance.ShowBattleLog(log.GetBattleSkillLog(withEffect:true));
#endif
            }finally{
                s.CounterFocus=null;
                if(StateFor(x)==s&&Alive(x)&&Alive(s.Target)&&!s.Running)Aura.FaceTarget(x,s.Target);
                if(StateFor(x)==s&&Alive(x))await x.TriggerBuffs(EBuffTriggerType.StrickBackFinish);
            }
        }
    }
}
