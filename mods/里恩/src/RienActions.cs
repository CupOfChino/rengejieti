using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using BattleSkillEvent;
using Game;
using Game.SkillData;
using GamePlayEvent;
using HarmonyLib;
using MOD;
using Newtonsoft.Json;
using UnityEngine;
using BusCombat;
using B = BusCombat.BattleStatus;
using Rng = UnityEngine.Random;

namespace RienPartner
{
    internal static partial class Rien
    {
        sealed class Strike {
            public State State;
            public BattleSkillData Skill;
            public BattleRole Actor;
            public BattleRole[] Scope;
            public int[] Weapons;
            public int Rings,Flat,Clash;
            public bool Marked,Clashed,Addicted;
            public int Id=>Skill.Id;
            public bool Finale=>Id>=Replica&&Id<=Last;
            public BattleRole CounterTarget;
            public bool DodgeCounter,Weakened;
            public bool Started,WonClash,WeakFinish,WeakOrder;
            public int Pattern;
            public int Index;
            public BattleRole Target;
            public Func<bool,Task> Resolve;
            public WeaponRoll Pending,Resolving;
        }
        static readonly ConditionalWeakTable<BattleActiveBehaviorData,Strike> Actions=new();
        static bool Tagged(BattleRole x,State s,BattleSkillData skill){
            if(s==null||s.Roof!=null||skill==null||!Skill(skill.Id))return false;
            int slot=skill.Id>=Replica?9:AttackHand.Get(x)?.SlotOf(skill)??(skill.Id-First);
            return slot>=0&&s.Tagged.Contains(slot);
        }
        [HarmonyPatch(typeof(UIBattlePanel),"_SetSkillSelectButtonElement")]
        static class Menu {
            [HarmonyPriority(Priority.Last)]
            static void Prefix(List<SkillInfoElementData> __0,EBattleActionType __1){
                var x=BattleHelper.BattleHeroInfo;
                if(__0==null||__1!=EBattleActionType.Attack||!Mine(x))return;
                var s=StateFor(x);
                int shown=s?.Ready==true?Replica+s.Version:0;
                __0.RemoveAll(t=>!ShowAttack(t?.Skill?.Id??0,shown));
            }
        }
        // 与巴士手牌一样按实际槽位查占用。三个版本共用一次，改选或撤销无需维护额外标志。
        static bool FuriosoReserved(BattleRole x,int id){
            if(id<Replica||id>Last||!Mine(x)||SlotCount==null||SlotData==null)return false;
            int count=SlotCount(x);
            for(int i=0;i<count;i++){
                var slot=SlotData(x,i);
                if(slot==null||slot==x.CurrentBehaviourData||slot.ActionFinish)continue;
                if(slot.ActionType==EBattleActionType.Attack&&slot.BattleSkillData?.Id is >=Replica and <=Last)return true;
            }
            return false;
        }
        [HarmonyPatch(typeof(BattleSkillSelectElement),nameof(BattleSkillSelectElement.SetMasked))]
        static class ReserveFurioso {
            static void Prefix(BattleSkillSelectElement __instance,ref bool __0){
                if(!__0&&__instance.SkillData?.Id is >=Replica and <=Last)
                    __0=FuriosoReserved(BattleHelper.BattleHeroInfo,__instance.SkillData.Id);
            }
        }
        [HarmonyPatch(typeof(UIBattlePanel),"_OnClickBattleSkillSelectElement")]
        static class ChooseFurioso {
            static void Postfix(UIBattlePanel __instance,BattleSkillSelectElement __0,ref Task __result){
                if(Board is {} duel&&__0?.SkillData==duel.Menu[0])
                    __result=EquipForest(__result,__instance,duel);
            }
            static bool Prefix(BattleSkillSelectElement __0,ref Task __result){
                if(Board is {} duel&&__0?.SkillData!=duel.Menu[0]){__result=Task.CompletedTask;return false;}
                if(!FuriosoReserved(BattleHelper.BattleHeroInfo,__0?.SkillData?.Id??0))return true;
                __0.SetMasked(true);
                __result=Task.CompletedTask;
                return false;
            }
        }
        [HarmonyPatch(typeof(UIBattlePanel),"_OnClickUseLastSkillButton")]
        static class RepeatFurioso {
            static bool Prefix(){
                var x=BattleHelper.BattleHeroInfo;
                if(Board!=null)return false;
                int id=x?.LastSkillRecord?.BattleSkillData?.Id??0;
                if(!FuriosoReserved(x,id))return true;
                _=PrefabSingleton<UIMsgHintPanel>.Instance.ShowPopup("行动不可用提示",needClick:false);
                return false;
            }
        }
        [HarmonyPatch(typeof(BattleSkillSelectElement),nameof(BattleSkillSelectElement.SetSkillElement))]
        static class Stamp {
            static void Prefix(BattleSkillSelectElement __instance){
                if(forestRow==__instance)HideForestCard();
            }
#if DEP_CURRENT
            static void Postfix(BattleSkillSelectElement __instance,SkillInfoElementData __1,ref Task<bool> __result){
                if(__1?.Skill?.Id==RoofRules.Forest||Skill(__1?.Skill?.Id??0))__result=After(__result,__instance,__1.Skill);
            }
            static async Task<bool> After(Task<bool> original,BattleSkillSelectElement element,BattleSkillData skill){
                var ready=await original;
                if(!ready||element==null||element.SkillData!=skill)return ready;
                if(skill.Id==RoofRules.Forest){ShowForestCard(element);return ready;}
                Seal.Tag(element.Image_CheckSkillIcon,element.ImageSwitch_Bg?.transform as RectTransform,skill.Role??BattleHelper.BattleHeroInfo,skill);
                return ready;
#else
            static void Postfix(BattleSkillSelectElement __instance,SkillInfoElementData __1,ref Task __result){
                if(__1?.Skill?.Id==RoofRules.Forest||Skill(__1?.Skill?.Id??0))__result=After(__result,__instance,__1.Skill);
            }
            static async Task After(Task original,BattleSkillSelectElement element,BattleSkillData skill){
                await original;
                if(element==null||element.SkillData!=skill)return;
                if(skill.Id==RoofRules.Forest){ShowForestCard(element);return;}
                Seal.Tag(element.Image_CheckSkillIcon,element.ImageSwitch_Bg?.transform as RectTransform,skill.Role??BattleHelper.BattleHeroInfo,skill);
#endif
            }
        }
#if DEP_CURRENT
        [HarmonyPatch(typeof(BattleHelper),nameof(BattleHelper.GetDiceChangeDetailList),new[]{typeof(BattleRole),typeof(EDiceValueType),typeof(int),typeof(DiceVariableData),typeof(CheckDetailAdditionalData)})]
#else
        [HarmonyPatch(typeof(BattleHelper),nameof(BattleHelper.GetDiceChangeDetailList))]
#endif
        static class ExtraDice {
            static void Postfix(BattleRole __0,List<CheckDetailData> __result){
                if(__0?.Data==null||__result==null)return;
                var tool=__0.Data.Equips?.Find(i=>Id(i,Tool));
                if(tool!=null)__result.Add(new CheckDetailData{SourceType=ESourceType.Equip,Id=Tool,EquipData=tool,ChangeValue=1});
                var target=__0.CurrentBehaviourData?.Targets?.FirstOrDefault(t=>!IsRoofBoss(t)&&Layers(t,Wound)>0);
                if(target!=null)__result.Add(new CheckDetailData{SourceType=ESourceType.Buff,Id=Wound,BuffData=target.GetBuff(Wound),ChangeValue=-1});
            }
        }
        static bool Pass(EDiceResult d)=>d!=EDiceResult.None&&d.GetLevel()>=EDiceResult.Success.GetLevel();
        // 跳过整招检定会同时跳过武器分段入口。只为里恩的十二张攻击牌保留此入口。
        [HarmonyPatch(typeof(BattleRole),nameof(BattleRole.HaveBattleSkillSkipDiceData))]
        static class KeepWeaponChecks {
            static void Postfix(BattleRole __instance,int __0,bool __1,ref bool __result){
                if(__result&&!__1&&Skill(__0)&&Mine(__instance))__result=false;
            }
        }
        // 外层只分段。每段用同一行动、当前目标调用一次原生检定，保留闪避骰、预知眼、日志和骰面。
        [HarmonyPatch(typeof(BattleActiveBehaviorData),nameof(BattleActiveBehaviorData.DiceCheckProcess))]
        static class WeaponChecks {
            static bool Prefix(BattleActiveBehaviorData __instance,ref Task __result){
                if(!Actions.TryGetValue(__instance,out var a)){
#if DEP_CURRENT
                    // 确认目标后可能换行动实例。只在实际掷骰的对象上准备一次，内层各段仍走原生攻闪。
                    if(!Skill(__instance.BattleSkillData?.Id??0)||!Mine(__instance.Self))return true;
                    __result=BeginAndPlay(__instance);
                    return false;
#else
                    return true;
#endif
                }
                if(a.Target!=null)return true;
                __result=a.Started?Task.CompletedTask:Play(__instance,a);
                return false;
            }
#if DEP_CURRENT
            static async Task BeginAndPlay(BattleActiveBehaviorData action){
                await Begin(Task.CompletedTask,action);
                if(!Actions.TryGetValue(action,out var strike)){
                    if(Alive(action.Self)&&!Stopped(action.Self)&&!BattleHelper.GameOptionIsBreak)
                        Plugin.Warn($"里恩未能准备分段，技能 {action.BattleSkillData?.Id}，目标 {action.Targets?.Count}，强技就绪 {StateFor(action.Self)?.Ready}");
                    return;
                }
                try{await Play(action,strike);}
                finally{Actions.Remove(action);}
            }
#endif
        }
        // 原生追击会沿用旧骰再走一次演出。武器段数由技能给定，当前段只结算一次。
        [HarmonyPatch(typeof(BattleActiveBehaviorData),nameof(BattleActiveBehaviorData.CanPursueAttack),MethodType.Getter)]
        static class NoExtraRoll {
            static void Postfix(BattleActiveBehaviorData __instance,ref bool __result){
                if(__result&&Actions.TryGetValue(__instance,out var a)&&a.Target!=null)__result=false;
            }
        }
        [HarmonyPatch(typeof(BattleActiveBehaviorData),"_GetDiceResultList")]
        static class WeaponDie {
            static void Postfix(BattleActiveBehaviorData __instance,bool __3,List<DiceResultData> __result){
                if(__result==null||!Actions.TryGetValue(__instance,out var a)||a.Target==null)return;
                if(__3){
                    if(a.Id==Daughter){
                        foreach(var die in __result.Where(d=>d?.Role==a.Target)){
                            die.IsNoRoll=true;die.CheckType=EDiceValueType.None;
                        }
                        return;
                    }
                    if(a.CounterTarget!=null&&a.Target.CurrentDefenceData!=null)
                        a.Target.CurrentDefenceData.DefenceType=EBattleDefenceType.DodgeOnly;
                    return;
                }
                var d=__result.Find(die=>die?.Role==a.Actor);
                if(d==null||d.CheckType==EDiceValueType.None)return;
                int w=a.Weapons[a.Index];
                var data=a.Actor.Data;
                d.CheckValue=Rules.CheckValue(w,d.CheckValue,data.GetAttributeValue(EHeroAttribute.STR),
                    data.GetAttributeValue(EHeroAttribute.DEX));
                d.CheckNameKey=new LocalizationKeyData{InputText=Rules.CheckName(w)};
                if(a.Id==Daughter)d.FixedResult=EDiceResult.Success;
                if(a.Finale)d.CheckValue=Math.Min(100,d.CheckValue+30);
                if(w==Rules.Scythe)d.CheckValue=Math.Max(1,d.CheckValue);
            }
        }
        // 在框架合并区间之前只为本颗骰子加减一次，复用骰子时由框架还原。
        [HarmonyPatch(typeof(StatusDice),"Bonus")]
        static class PrescriptRange {
            static bool Rolls(DiceResultData d)=>d?.Role?.Data!=null&&!d.IsNoRoll&&
                d.CheckType!=EDiceValueType.None&&d.CheckValue>0&&d.FixedResult==EDiceResult.None;

            static int StaffDodge(BattleRole target,List<DiceResultData> rolls){
                if(rolls==null||rolls.Count==0||rolls[0]==null)return 0;
                // 普通攻闪和反击共用本次攻击骰。对抗败北后单独补掷的闪避只有守方一颗骰。
                if(!ExtraDodges.TryGetValue(rolls[0],out var action)){
                    action=Rolling.Value;
                    if(action?.RollDice==null||!rolls.Contains(action.RollDice)||
                        action.Targets?.Contains(target)!=true)return 0;
                }
                var actor=action.Self;
                if(actor==null||actor.IsAlly==target.IsAlly||action.BattleSkillData==null||!action.IsAttackAction||
                   !(Has(actor,Oracle)||Has(actor,886343)||Has(actor,886355)))return 0;
                return Rules.StaffDodgeLoss(Layers(target,Sinking));
            }

            static bool Opposed(DiceResultData attack,DiceResultData defence){
                if(attack.IsSkillCompareDice||defence.IsSkillCompareDice)return true;
                // 反击临时创建的行动不会覆盖角色的 CurrentBehaviourData。
                var action=Rolling.Value;
                if(action?.RollDice!=attack)action=attack.Role.CurrentBehaviourData;
                if(action?.IsRunning!=true||action.RollDice!=attack||action.Targets?.Contains(defence.Role)!=true||
                    !(action.IsAttackAction||action.BattleSkillData?.Config?.NeedDamage==true))return false;
                return defence.CheckType==EDiceValueType.ExtraAttr&&defence.CheckId==(int)ERoleExtraAttribute.Dodge||
                    Counters.TryGetValue(action,out var window)&&window.Defence.TryGetValue(defence.Role,out var die)&&die==defence;
            }
            static void Postfix(BattleRole __0,EDiceValueType __1,int __2,bool __3,ref int __result){
                var rolls=StatusDice.Current;
                if(__0!=null&&__1==EDiceValueType.ExtraAttr&&__2==(int)ERoleExtraAttribute.Dodge&&BattleHelper.IsInBattle)
                    __result-=StaffDodge(__0,rolls);
                if(__3&&__0!=null&&BattleHelper.IsInBattle){
                    if(IsRoofBoss(__0)&&Unmasked(__0))__result+=20;
                    if(Layers(__0,Blood)>0)__result+=10;
                    if(Layers(__0,Linked)>0)__result+=20;
                    if(HasBlade(__0))__result+=10;
                    if(__1==EDiceValueType.ExtraAttr&&__2==(int)ERoleExtraAttribute.Dodge&&
                       Rolling.Value is {} slot&&Actions.TryGetValue(slot,out var strike)&&
                       strike.Finale&&strike.State.Roof!=null&&strike.Target==__0)
                        __result-=20+(strike.Id-Replica)*10;
                }
                if(rolls==null||rolls.Count<2||!BattleHelper.IsInBattle||Layers(__0,Mark)<=0)return;
                var attack=rolls[0];
                if(!Rolls(attack))return;
                for(int i=1;i<rolls.Count;i++){
                    var defence=rolls[i];
                    if(!Rolls(defence)||attack.Role.IsAlly==defence.Role.IsAlly)continue;
                    var mine=attack.Role==__0?attack:defence;
                    if(mine.Role!=__0||mine.CheckType!=__1||mine.CheckId!=__2||!Opposed(attack,defence))continue;
                    if(Index(mine==attack?defence.Role:attack.Role)){
                        __result-=10;
                        return;
                    }
                }
            }
        }
        [HarmonyPatch(typeof(RoleData),nameof(RoleData.GetDiceBorderAddValue))]
        static class FuriosoGrades {
            static void Postfix(RoleData __instance,EDiceResult __0,EExploreSkill __2,ref int __result){
                if(__0==EDiceResult.DiffSuc&&IsRoofBoss(__instance.Role)&&Unmasked(__instance.Role)&&
                   StatusDice.Current?.Any(d=>d?.Role==__instance.Role&&d.IsSkillCompareDice)==true)__result+=10;
                if(__2!=EExploreSkill.Combat||__0 is not (EDiceResult.GreatSuccess or EDiceResult.DiffSuc))return;
                var action=Rolling.Value;
                if(action?.Self?.Data==__instance&&Actions.TryGetValue(action,out var a)&&a.Finale&&
                    a.Target!=null&&StatusDice.Current?.Contains(action.RollDice)==true)__result+=20;
            }
        }
#if DEP_CURRENT
        [HarmonyPatch(typeof(BattleHelper),nameof(BattleHelper.UpdateDiceResultData),new[]{typeof(List<DiceResultData>),typeof(System.Func<DiceResultData,bool>),typeof(bool),typeof(bool),typeof(bool)})]
#else
        [HarmonyPatch(typeof(BattleHelper),nameof(BattleHelper.UpdateDiceResultData))]
#endif
        static class CheckAttack {
            [HarmonyPriority(Priority.First)]
            static void Prefix(List<DiceResultData> __0){
                var action=Rolling.Value;
                if(action==null||__0==null||!Actions.TryGetValue(action,out var a)||a.Target==null)return;
                var d=action.RollDice;
                if(d==null||!__0.Contains(d))return;
                a.Clashed=__0.Exists(o=>o?.Role==a.Target&&!o.IsNoRoll&&o.CheckType!=EDiceValueType.None);
                if(a.Clashed)d.CheckValue=StatusDice.Expand(d.CheckValue,a.Clash);
            }
        }
        // 原版在 ActionEffectProcess 内就会弹一次 MISS。只推迟当前武器目标的提示，
        // 不改动原版闪避、预知眼、援护、反击或其他角色的飘字。
        static readonly AsyncLocal<HUDElement> DeferredMiss=new();
        [HarmonyPatch(typeof(HUDElement),nameof(HUDElement.ShowMissTip))]
        static class MissAtContact {
            static bool Prefix(HUDElement __instance)=>!ReferenceEquals(DeferredMiss.Value,__instance);
        }
#if DEP_CURRENT
        // 强制闪避在原生攻闪判定之后才决定，此时入参仍可能是成功。只跟踪当前正在兑现的这一段。
        [HarmonyPatch(typeof(BattleActiveBehaviorData),"ResolveForcedDodgesBeforeAttackEffect")]
        static class ForcedMiss {
            static void Postfix(BattleActiveBehaviorData __instance,ref Task<List<BeforeAttackEffectOnTargetContext>> __result){
                if(Actions.TryGetValue(__instance,out var a)&&a.Resolving is {} roll)
                    __result=Observe(__result,roll);
            }
            static async Task<List<BeforeAttackEffectOnTargetContext>> Observe(
                Task<List<BeforeAttackEffectOnTargetContext>> original,WeaponRoll roll){
                var contexts=await original;
                if(contexts!=null)foreach(var c in contexts){
                    if(c?.IsForcedDodge!=true||c.OriginalTarget!=roll.Victim&&c.ResolvedTarget!=roll.Victim)continue;
                    roll.Evaded=c.ResolvedTarget??roll.Victim;
                    break;
                }
                return contexts;
            }
        }
#endif
        [HarmonyPatch(typeof(BattleActiveBehaviorData),nameof(BattleActiveBehaviorData.ActionEffectProcess))]
        static class Result {
            // 双方骰面和对抗胜负保持原样。仅在实际结算时让第九段的败北变成一次减伤命中。
            [HarmonyPriority(Priority.First)]
            [HarmonyBefore("ttrpg.valenna-battle")]
            static void Prefix(BattleActiveBehaviorData __instance,ref EDiceResult __0,List<BattleRole> __1,bool __5,out HUDElement __state){
                __state=DeferredMiss.Value;
                DeferredMiss.Value=null;
                if(__5||__0 is not (EDiceResult.Fail or EDiceResult.GreatFail)||
                    !Actions.TryGetValue(__instance,out var a)||a.Resolve==null||__1?.Contains(a.Target)!=true)return;
                if(a.Resolving is {} roll&&roll.Dodged(a.Target)){
                    roll.Evaded=a.Target;
                    if(a.Target.Model!=null)DeferredMiss.Value=a.Target.Model.Hud;
                }else if(a.Id==Daughter){
                    __0=EDiceResult.Success;
                }else if(a.State.Roof!=null&&a.CounterTarget==null&&a.Target==a.State.Target&&a.Clashed){
                    var die=CounterDice.Dice(__instance)?.Find(d=>d.Role==a.Target);
                    if(die==null||die.OriginExtraAttr!=ERoleExtraAttribute.Dodge||!Pass(die.Result)){
                        a.WeakOrder=true;
                        __0=EDiceResult.Success;
                    }else if(a.Target.Model!=null)DeferredMiss.Value=a.Target.Model.Hud;
                }else if(a.Finale&&a.Clashed&&a.Index==8&&a.Weapons[a.Index]==Rules.Scythe){
                    a.WeakFinish=true;
                    __0=EDiceResult.Success;
                }else if(a.Target.Model!=null)DeferredMiss.Value=a.Target.Model.Hud;
            }
            static void Finalizer(HUDElement __state)=>DeferredMiss.Value=__state;
            // OneByOne 会等待本次结算。守方替换、追击、重复回调不能让同一段造成第二次伤害。
            [HarmonyPriority(Priority.First)]
            static void Postfix(BattleActiveBehaviorData __instance,EDiceResult __0,List<BattleRole> __1,
                bool __5,bool __runOriginal,ref Task __result){
                if(__5||!__runOriginal||!Actions.TryGetValue(__instance,out var a)||a.Resolve==null)return;
                var actual=SupportDefense.Target(__instance,a.Target);
                if(__1?.Contains(actual)!=true)return;
                a.Target=actual;
                var resolve=a.Resolve;
                a.Resolve=null;
                __result=After(__result,resolve,Pass(__0));
            }
            static async Task After(Task original,Func<bool,Task> resolve,bool land){
                // 原生 Task 已捕获自己的上下文。分镜回调须在没有抑制的上下文中启动。
                DeferredMiss.Value=null;
                await original;
                await resolve(land);
            }
        }
#if !DEP_CURRENT
        [HarmonyPatch(typeof(BattleActiveBehaviorData),nameof(BattleActiveBehaviorData.TriggeOptionEffect),
            new[]{typeof(EBattleSkillTrigger),typeof(ParamTransmitionData)})]
        static class Execute {
            static void Postfix(BattleActiveBehaviorData __instance,EBattleSkillTrigger __0,ref Task __result){
                if(__0==EBattleSkillTrigger.ActionStart&&Mine(__instance.Self)&&Skill(__instance.BattleSkillData?.Id??0)){
                    Actions.Remove(__instance);
                    __result=Begin(__result,__instance);
                }
                if(__0==EBattleSkillTrigger.ActionEnd)Actions.Remove(__instance);
            }
        }
#endif
        static async Task Begin(Task previous,BattleActiveBehaviorData action){
            await previous;
            var x=action.Self;
            var s=StateFor(x,true);
            if(s==null||!Alive(x)||Stopped(x)||BattleHelper.GameOptionIsBreak)return;
            if(s.Round!=BattleHelper.FightContent.Round)await StartRound(x,s);
            if(!Enemy(x,s.Target))await Retarget(x,s,true);
            // 普通攻击使用原生行动已确认的目标。指令标记独立结算，只锁定 Furioso 首段。
            var scope=action.Targets?.Where(y=>Enemy(x,y)).Distinct().ToArray();
            if(scope==null||scope.Length==0)return;
            var skill=action.BattleSkillData;
            if(skill.Id>=Replica&&skill.Id<=Last&&(!s.Ready||s.Running))return;
            var a=new Strike{State=s,Skill=skill,Actor=x,Marked=Tagged(x,s,skill),Addicted=IsAddicted(x)};
            if(a.Finale&&a.Id!=Replica+s.Version)
                a.Skill=s.Roof!=null?RoofSkill(x,Replica+s.Version):x.Data.BattleSkills.Find(k=>k.Id==Replica+s.Version)??skill;
            int id=a.Id;
            int pattern=a.Pattern=id==Daughter?First+6+Rng.Range(0,3):id;
            int count=a.Finale?9:2+Rules.Tier(pattern),karma=Layers(x,s.Roof?.Open==true?Fortune:Karma);
            if(id==Daughter&&scope[0]==s.Mistaken&&await LostCombat(x,scope[0]))await Give(x,x,Wound,1);
            if(a.Finale){
                int marked=Array.IndexOf(scope,s.Target);
                if(marked>0)(scope[0],scope[marked])=(scope[marked],scope[0]);
            }
            var focus=scope[0];
            a.Scope=a.Finale?scope:new[]{focus};
            Aura.FaceTarget(x,focus);
            a.Weapons=Enumerable.Range(0,count).Select(i=>Rules.Draw(pattern,karma,Rng.Range(0,1000000)/1000000.0,i)).ToArray();
            a.Clash=Rules.Clash(pattern,karma,Stock(x,focus),a.Marked);
            if(a.Finale){
                s.NoStack=s.Round;
                if(San(x)>0&&x.Data.SanState is not (ESanState.Collapse or ESanState.Weak)){
                    a.Rings=id-Replica+1;
                    await Sanity(x,-3*a.Rings);
                    await Set(x,x,Shin,a.Rings);
                }
            }
            await Breath(x,a.Finale?3*(id-Replica+1):2);
            // 望的武器伤害骰由框架加算一次。
            a.Flat=Rules.Flat(pattern,Stock(x,focus),a.Marked,0);
            // 屋顶指令只在回合结束结算一次，出招或瞄准不等同于命中。
            if(s.Roof==null)s.Done|=s.Stage==0&&a.Marked||s.Stage==2&&a.Finale;
            Actions.Add(action,a);
        }
        // 仅保底本段的攻击骰。记录实际点数，随后原生仍以双方成功等级决定胜负。
        [HarmonyPatch(typeof(DiceCheckRecord),nameof(DiceCheckRecord.CreateRecord))]
        static class ScytheRecord {
            static void Prefix(DiceResultData __1){
                var action=Rolling.Value;
                if(action!=null&&__1!=null&&ReferenceEquals(__1,action.RollDice)&&
                    Actions.TryGetValue(action,out var a)&&a.Target!=null&&a.Weapons[a.Index]==Rules.Scythe&&
                    !Pass(__1.Result))__1.Result=EDiceResult.Success;
            }
        }
        static async Task Play(BattleActiveBehaviorData action,Strike a){
            a.Started=true;
            var x=a.Actor;var s=a.State;
            bool started=false,voiceChecked=a.DodgeCounter;
            // 和瓦伦希娜连段一致，整招共用同一次起点记录，回身、转火之间不回原位。
            var motion=x.Model==null?null:new CombatMotion.Actor(x);
            s.Running=true;
            Sound.Channel track=null;
            var rolls=new List<WeaponRoll>(a.Weapons.Length);
            try{
                int opening=a.Finale?(Unmasked(x)?11:12):
                    a.Weapons.Length>0?RienMoves.Opening(a.Weapons[0],a.Weapons.Length):-1;
                var prefix=RienMoves.LeadIn(opening,-1,a.Finale);
                Aura.BeginSequence(x,prefix.Length==0?opening:prefix[0]);
                // 判定动画和先前的受击都可能改变原生精灵包围盒，整招按入场时的地面选侧。
                if(a.Scope!=null)foreach(var t in a.Scope)Aura.PinTarget(x,t);
                Aura.PinTarget(x,a.CounterTarget);
                if(!Alive(x)||BattleHelper.GameOptionIsBreak)return;
                var moves=s.Moves;
                BattleRole previousTarget=null;
                int previousClip=-1;
                bool crossed=false;
                await PrepareRolls(action,a,rolls);
                if(rolls.Any(roll=>roll.Dice==null)&&CanPlay(a))
                    Plugin.Warn($"里恩技能 {a.Id} 收到攻闪 {rolls.Count(roll=>roll.Dice!=null)}/{a.Weapons.Length} 段");
                for(int i=0;i<rolls.Count&&CanPlay(a);i++){
                    if(i>0&&!a.Finale)await SupportDefense.BeginSegment(action);
                    var roll=rolls[i];
                    var y=roll.Victim;
                    if(!Enemy(x,y)){
                        // 普通技与反击绝不转火。Furioso 仅重投目标失效的这一段，武器和段位不变。
                        if(!a.Finale)break;
                        await roll.Complete(action,a,null);
                        y=RandomLive(a);
                        if(y==null||!CanPlay(a))break;
                        roll=rolls[i]=await RollWeapon(action,a,i,y,true);
                        if(roll.Dice!=null)await SilentChecks.Apply(roll.Dice[0]);
                    }
                    if(!CanPlay(a))break;
                    if(!Enemy(x,y)||roll.Dice==null)continue;
                    int w=a.Weapons[i];
                    bool open=Unmasked(x);
                    bool finish=a.Finale&&i==a.Weapons.Length-1;
                    int weaponBuff=886171+w;
                    try{
                        await Set(x,x,weaponBuff,1);
                        if(!voiceChecked){voiceChecked=true;Sound.Attack(x,a.Id);}
                        if(s.Roof!=null){
                            if(!a.DodgeCounter||!s.Roof.Open)await BossDraw(x,s,w,a.Id);
                        }else await Draw(x,s,w);
                        await roll.Complete(action,a,ShowSegment);
                        async Task ShowSegment(bool land){
                            // 仅本段演出和命中附效换人，不改写指令对象。
                            y=roll.Evaded??a.Target;
                            if(roll.Evaded!=null)land=false;
                            if(!CanPlay(a)||!Enemy(x,y))return;
                            if(land&&a.WeakOrder&&CounterDice.Dice(action)?.Exists(d=>d?.Role==y&&
                                d.OriginExtraAttr==ERoleExtraAttribute.Dodge)!=true)land=!await DodgeRoof(y,action);
                            if(land&&a.Clashed&&!a.WeakOrder&&!a.WonClash&&Rules.Tier(a.Pattern)==2){
                                a.WonClash=true;
                                await Give(x,y,Sinking,2);
                            }
                            int clip=moves.Pick(w,i,a.Weapons.Length);
                            bool chain=i>0&&previousTarget==y&&w==a.Weapons[i-1];
                            var leads=RienMoves.LeadIn(clip,chain?previousClip:-1,finish);
                            int first=leads.Length==0?clip:leads[0];
                            // 取上次落脚相对靶位的一侧。前一招已穿身或下一招自带穿身，不再额外翻一次。
                            int current=Aura.FaceTarget(x,y);
                            int side=chain?current:RienMoves.Entry(current,previousTarget==y,crossed||Aura.Crosses(first));
                            if(i!=0&&!chain)await Aura.Show(x,y,9,0,side,null,motion,first);
                            if(i==0&&a.Finale)await Aura.Show(x,y,open?11:12,0,side,null,motion,first);
                            if(!CanPlay(a)||!Enemy(x,y))return;
                            if(!started&&!a.DodgeCounter)track=Sound.Track(x,a.Id,true);
                            started=true;
                            // 同一把武器从上个落脚点接下一式，前导只给受击反馈。
                            for(int j=0;j<leads.Length;j++){
                                if(!CanPlay(a)||!Enemy(x,y))return;
                                int upcoming=j+1<leads.Length?leads[j+1]:clip;
                                await Aura.Show(x,y,leads[j],a.Rings,side,land?Aura.RecoilOnly:null,motion,upcoming,chain);
                                chain=true;
                            }
                            if(!CanPlay(a)||!Enemy(x,y))return;
                            var pair=roll.Dice.FirstOrDefault();
                            var trace=$"{a.Id} 第{i+1}/{a.Weapons.Length}段 {Rules.CheckName(w)} 分镜{clip} → {y.Data.Name} "+
                                $"攻{DieText(pair?.SelfData)} 守{DieText(pair?.TargetData)}";
                            if(!land)Plugin.RecordSegment(trace+" MISS");
                            await Aura.Show(x,y,clip,a.Rings,side,
                                land?()=>CanPlay(a)&&Enemy(x,y)?Hit(a,i,y,trace):Task.CompletedTask:null,motion,chain:chain,missed:!land);
                            previousTarget=y;
                            previousClip=clip;
                            crossed=Aura.Crosses(clip);
                        }
                    }finally{await Clear(x,weaponBuff);}
                }
            }finally{
                // 阵亡、逃跑或战斗中断时释放所有尚未执行的原生检定。
                foreach(var pending in rolls){
                    try{await pending.Complete(action,a,null);}
                    catch(Exception ex){Plugin.Warn("里恩释放未出手段失败 "+ex.Message);}
                }
                track?.Dispose();
                Aura.EndSequence(x);
                motion?.Restore();
                s.Running=false;
                var idleFocus=a.CounterTarget??a.Scope?.FirstOrDefault();
                if(Alive(x)&&Alive(idleFocus)&&!BattleHelper.GameOptionIsBreak&&StateFor(x)==s)
                    Aura.FaceTarget(x,idleFocus);
                if(a.Finale){
                    await Clear(x,Shin);
                    if(started&&!Stopped(x)){
                        s.Ready=false;s.Speech.Consume();s.Bits=0;
                        if(s.Roof is {} roof){
                            s.Used=true;roof.LastFurioso=roof.PhaseRound;roof.Weapons=roof.SkillBits=0;
                        }
                        var flags=s.Roof==null?Flags():null;if(flags!=null)flags[Key(x,"draw")]="0";
                        await Clear(x,Hermes);
                        await Clear(x,Addiction);
                        await GainHeart(x);
                        foreach(var t in a.Scope.Where(t=>Enemy(x,t)))
                            foreach(int id in new[]{104,103,B.BindId,Vulnerable})Queue(x,t,id,3);
                    }
                }
                if(started&&Alive(x)&&!Enemy(x,s.Target)&&!BattleHelper.GameOptionIsBreak&&StateFor(x)==s)
                    await Retarget(x,s,true);
            }
        }
        static string DieText(DiceResultData die)=>die==null||die.IsNoRoll||die.CheckType==EDiceValueType.None?
            "无骰":$"{die.ResultValue}/{die.CheckValue}({die.Result})";
        static async Task Hit(Strike a,int index,BattleRole y,string trace){
            var x=a.Actor;var s=a.State;
            int w=a.Weapons[index],tier=Rules.Tier(a.CounterTarget==null?a.Pattern:a.Id);
            var damage=a.Skill.Config.CustomDamage.Clone();
            damage.Value="1D"+Rules.Faces[w];
            damage.DB_Bonus=1;
            var extra=new Segment{DiceResult=EDiceResult.Success,Weapon=a.Skill.CurrentWeapon??x.Data.Weapons?.Find(IsStaff),
                IsWeaponDamage=true,EnableChangeDamageValue=true,
                SourceType=EDamageSourceType.BattleSkill,Scythe=w==Rules.Scythe,
                Flat=a.Flat-(s.Roof is {Open:false}?Rng.Range(1,3):0),Percent=a.CounterTarget!=null?Rules.Power[w]:Rules.Bonus(a.Pattern,w,a.Marked,index==8&&s.Roof==null,a.Addicted)};
            var record=new DamageSourceRecord{Source=x,BattleSkill=a.Skill,SourceType=DamageSourceRecord.EDamageSourceType.BattleSkill};
            var log=new BattleSkillEffectLogData{LogType=EBattleLogType.BattleSkill,EffectType=EBattleLogEffectType.Damage};
#if DEP_CURRENT
            int n=await BattleHelper.CalculationDamage(damage,x,y,extra);
#else
            int n=BattleHelper.CalculationDamage(damage,x,y,extra);
#endif
            int computed=n;
            // 先按正常末刀计算全额伤害，再独立乘 20%，不和各项增伤相抵。
            if(a.WeakOrder)n=Rules.Scale(n,100);
            else if(a.WeakFinish)n=Rules.Scale(n,200);
            if(a.Weakened)n=Rules.CounterDamage(n,s.Roof!=null);
            if(s.Roof!=null){
                s.Roof.Hits++;
                if(y==s.Target&&Layers(y,Mark)>0)s.Roof.HitMark=true;
            }else s.Done|=s.Stage==1&&a.Marked&&y==s.Target;
            int hp=Hp(y);
            await y.OnHit(x,Math.Max(0,n),damage,extra,record,log);
            if(Stopped(x))return;
            if(a.Id==Daughter){await Give(x,y,Sinking,1);await Breath(x,1);}
            bool crit=extra.IsCritical;
            Plugin.RecordSegment(trace+$" 命中 基础{extra.BaseDamage} 合计增伤{extra.BonusUnits/10m}% 计算后{computed} 送入受击{n} 末刀保底{a.WeakFinish} 反击削弱{(a.Weakened?(s.Roof!=null?95:80):0)}% "+
                $"暴击{crit} HP {hp}→{(y.Data==null?"离场":Hp(y).ToString())}");
            Task Sink(int count)=>Give(x,y,Sinking,count+Rules.ExtraSinking(s.Roof!=null,a.Finale,a.Addicted));
            switch(w){
                case 0:await Breath(x,2);break;
                case 1:await Sink(2);break;
                case 2:Queue(x,x,B.AttackLevelId,3);break;
                case 3:Queue(x,y,B.DefenceLevelDownId,3);break;
                case 4:if(Alive(y))await Tremor.AddStagger(x,y,5);break;
                case 5:Queue(x,y,Vulnerable,1);break;
                case 6:if(Alive(y))await Change(y,ERoleExtraAttribute.Armor,-Mathf.Clamp(y.Data.GetRoleExtraAttrValue(ERoleExtraAttribute.Armor),0,2));break;
                case 7:Queue(x,y,B.PowerDownId,1);break;
            }
            switch(tier){
                case 0:
                    if(index==0)Queue(x,x,B.AttackLevelId,1);
                    else {await Sink(1);if(Alive(y))await Tremor.AddStagger(x,y,3);}
                    break;
                case 1:
                    await Sink(index==0&&crit?2:1);
                    if(index==1)Queue(x,y,B.AttackLevelDownId,2);
                    if(index==2&&crit)await Breath(x,1);
                    break;
                case 2:
                    if(index==0)await Breath(x,crit?2:1);
                    else if(index==1){Queue(x,x,B.PowerUpId,1);Queue(x,y,B.PowerDownId,1);}
                    else await Sink(crit?2:1);
                    break;
                case 3:
                    if(Rng.Range(0,2)==0)await Sink(1);else await Breath(x,1);
                    if(index==8)await Sink(3);
                    break;
            }
        }
    }
}
