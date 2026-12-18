using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using Game;
using Game.SkillData;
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
        const string RoofSlotKey="rien.roof.slots";
        const int ClashTrait=886347;
        static readonly Func<BattleRole,int> EditRoofSlot=BindSlotApi<Func<BattleRole,int>>("GetEditingIndex");
        static readonly Func<BattleRole,int> BaseSlots=AccessTools.Method("DuoActionSlot.SlotManager:CalcTargetCount")?.CreateDelegate(typeof(Func<BattleRole,int>)) as Func<BattleRole,int>;
        static void RegisterRoofSlots(bool add){
            if(SlotApi==null)return;
            var chosen=SlotApi.GetEvent("SlotChosen");
            Action<BattleRole,int> refresh=OnSlotChosen;
            if(add){
                BindSlotApi<Action<string,Func<BattleRole,int>>>("RegisterSlotCountProvider")?.Invoke(RoofSlotKey,ExtraRoofSlots);
                chosen?.AddEventHandler(null,refresh);
            }else{
                chosen?.RemoveEventHandler(null,refresh);
                BindSlotApi<Action<string>>("UnregisterSlotCountProvider")?.Invoke(RoofSlotKey);
            }
        }
        static void PrepareRoofSlots(State s){
            var r=s.Roof;
            // 加槽跟人，不随速度、减员或召唤转移。不要用可被攻击判定筛掉暂时不可选的队员。
            if(r.PhaseRound!=1)return;
            var party=BattleHelper.FightContent.Allies.Where(y=>RoofMember(y)&&Alive(y)&&Hp(y)>0).Distinct().ToArray();
            // 转阶段时原生 CalcTargetCount 已包含开战那一槽和其他模组加成。
            var members=party.Select(y=>(lead:y==s.Mistaken,speed:y.Data.Speed,
                slots:r.Open?BaseSlots?.Invoke(y)??(1+RoofBonus(r,y)):1)).ToArray();
            int picked=RoofRules.ExtraSlot(r.Open,members);
            if(picked>=0){
                if(r.Open)r.SecondExtra=party[picked];
                else r.Extra=party[picked];
            }
            if(!r.Open)return;
            int count=members.Sum(y=>y.slots)+(picked>=0?1:0);
            r.SecondSlots=RoofRules.SecondSlots(r.SecondSlots,count);
            Plugin.RoofLog($"转阶段非召唤队员 {party.Length} 人合计 {count} 槽，里恩普通回合固定 {r.SecondSlots} 槽");
        }
        static int RoofBonus(RoofBattle r,BattleRole y)=>(y==r.Extra?1:0)+(y==r.SecondExtra?1:0);
        static int ExtraRoofSlots(BattleRole y){
            var x=RoofActor();
            var r=StateFor(x)?.Roof;
            if(r==null||r.Round==0||y==null||r.FinalRound>=0)return 0;
            if(y!=x)return RoofBonus(r,y);
            if(r.Special)return 0;
            if(r.Open)return Math.Max(3,r.SecondSlots)-1;
            // 这里只读对方基础槽，提供者在对方分支只加该角色的额外槽，不递归计算总和。
            int sum=Opposite(x).Sum(other=>BaseSlots?.Invoke(other)??(1+RoofBonus(r,other)));
            return RoofRules.Slots(sum,false)-1;
        }
        static int RoofCard(BattleRole x,State s){
            var r=s.Roof;
            if(r.Special)return Replica+s.Version;
            int n=Math.Max(1,SlotCount?.Invoke(x)??1);
            int index=EditRoofSlot?.Invoke(x)??0;
            int tier=RoofRules.Card(r.Open,r.PhaseRound,r.Addicted,index,n);
            return tier==0?Counter:tier==4?Daughter:First+(tier-1)*3+Rng.Range(0,3);
        }
        // 正式版会在确认时换掉当前行动对象，按出手者和逻辑槽保存选择。
        static BattleActiveBehaviorData RoofCommand(BattleRole role,int index)=>
            (index==(EditRoofSlot?.Invoke(role)??0)?role.CurrentBehaviourData:null)??SlotData?.Invoke(role,index);
        static bool OrdinaryPlan(BattleActiveBehaviorData a)=>a?.BattleSkillData?.Id is >=First and <Replica;
        static bool Attacking(BattleActiveBehaviorData a)=>a!=null&&!a.ActionFinish&&(a.IsAttackAction||Threat(a));
        static bool SinglePull(BattleActiveBehaviorData a)=>Attacking(a)&&
            a.TargetSelectType is ETargetSelect.Enemy_Single or ETargetSelect.All_Single or ETargetSelect.All_Single_ExceptSelf
            &&a.GetMaxSelectCount()==1;
        sealed class RoofChoice {
            internal BattleRole Actor,Boss;
            internal RoofBattle Roof;
            internal int Round,Slot;
            internal BattleActiveBehaviorData Plan;
            internal void Apply(){
                if(StateFor(Boss)?.Roof!=Roof||Roof.Round!=Round||BattleHelper.FightContent?.CurrentPhase==EFightPhase.ResultStage)return;
                var command=RoofCommand(Actor,Slot);
                var key=(Actor,Slot);
                if(Plan!=null&&Roof.Plans.Contains(Plan)&&SinglePull(command)&&command.Targets.Contains(Boss)){
                    if(!Roof.Picks.TryGetValue(key,out var old)||old.plan!=Plan)
                        Roof.Picks[key]=(Plan,++Roof.PickOrder);
                }else Roof.Picks.Remove(key);
                OnSlotChosen(Actor,Slot);
            }
        }
        static RoofChoice CaptureChoice(){
            var boss=RoofActor();
            if(StateFor(boss)?.Roof is not {} roof||BattleHelper.BattleHeroInfo is not {} actor)return null;
            return new RoofChoice{Actor=actor,Boss=boss,Slot=EditRoofSlot?.Invoke(actor)??0,
                                  Roof=roof,Round=roof.Round,Plan=clickedPlan};
        }
#if DEP_CURRENT
        static async Task AfterRoofSelection(Task selection,RoofChoice choice){
            await selection;
            choice.Apply();
        }
        [HarmonyPatch(typeof(UIBattlePanel),"AddTargetAsync")]
        static class PreviewRedirect {
            static void Prefix(out RoofChoice __state,bool ____isEditingTargets,bool ____ordinaryReadyRequestPending)=>
                __state=____isEditingTargets||____ordinaryReadyRequestPending?null:CaptureChoice();
            static void Postfix(RoofChoice __state,ref Task __result){
                if(__state!=null)__result=AfterRoofSelection(__result,__state);
            }
        }
        [HarmonyPatch(typeof(UIBattlePanel),nameof(UIBattlePanel.RemoveLastSelectTarget))]
        static class UndoRedirect {
            static void Postfix(ref Task __result)=>__result=AfterUndo(__result,BattleHelper.FightContent);
            static async Task AfterUndo(Task prior,BattleFightContent fight){
                await prior;
                if(fight==BattleHelper.FightContent&&fight?.CurrentPhase!=EFightPhase.ResultStage)OnSlotChosen(null,0);
            }
        }
#else
        [HarmonyPatch(typeof(UIBattlePanel),nameof(UIBattlePanel.AddTarget))]
        static class PreviewRedirect {
            static void Prefix(out RoofChoice __state)=>__state=CaptureChoice();
            static void Postfix(RoofChoice __state)=>__state?.Apply();
        }
        [HarmonyPatch(typeof(UIBattlePanel),nameof(UIBattlePanel.RemoveLastSelectTarget))]
        static class UndoRedirect {
            static void Postfix()=>OnSlotChosen(null,0);
        }
#endif
        static void OnSlotChosen(BattleRole actor,int index){
            var x=RoofActor();
            if(StateFor(x) is {Roof:not null} s)RedirectRoof(x,s);
        }
        static void RedirectRoof(BattleRole x,State s){
            var r=s.Roof;
            if(r==null||r.Special||r.Plans.Count==0)return;
            var pool=Opposite(x).ToArray();
            var focus=pool.Contains(s.Target)?s.Target:Replacement(x,s,false);
            var plans=r.Plans.Where(OrdinaryPlan).ToList();
            bool locked=false;
            foreach(var a in r.Plans.Where(a=>a.BattleSkillData?.Id==Daughter)){
#if DEP_CURRENT
                a.TargetsKey.Clear();
#else
                a.Targets.Clear();
#endif
                var victim=pool.Contains(s.Mistaken)?s.Mistaken:focus??pool.FirstOrDefault();
#if DEP_CURRENT
                if(victim!=null)a.TargetsKey.Add((victim).Key);
#else
                if(victim!=null)a.Targets.Add(victim);
#endif
                locked|=victim!=null&&victim==s.Mistaken;
            }
            var pulls=new List<(int,int)>();
            var picks=new List<(int,int,int,int)>();
            bool canPull=x.GetTraitData(ClashTrait)!=null;
            for(int j=0;canPull&&j<pool.Length;j++){
                var y=pool[j];
                var seen=new HashSet<BattleActiveBehaviorData>();
                int count=Math.Max(1,SlotCount?.Invoke(y)??1);
                for(int k=0;k<count;k++){
                    var a=RoofCommand(y,k);
                    if(!Attacking(a)||!seen.Add(a)||a.Targets?.Contains(x)!=true){
                        r.Picks.Remove((y,k));continue;
                    }
                    if(r.Picks.TryGetValue((y,k),out var p)&&SinglePull(a))
                        picks.Add((j,y.Data.Speed,plans.IndexOf(p.plan),p.order));
                    else pulls.Add((j,y.Data.Speed));
                }
            }
            int[] targets=RoofRules.Redirect(plans.Count,Array.IndexOf(pool,focus),x.Data.Speed,pulls,Array.IndexOf(pool,s.Mistaken),locked,picks);
            for(int i=0;i<plans.Count;i++){
                var slot=plans[i];
                if(slot.IsRunning||slot.ActionFinish)continue;
#if DEP_CURRENT
                slot.TargetsKey.Clear();
#else
                slot.Targets.Clear();
#endif
#if DEP_CURRENT
                if(targets[i]>=0)slot.TargetsKey.Add((pool[targets[i]]).Key);
#else
                if(targets[i]>=0)slot.Targets.Add(pool[targets[i]]);
#endif
            }
        }
        [HarmonyPatch(typeof(BattleActiveBehaviorData),nameof(BattleActiveBehaviorData.ConfirmNPCFinalTargets))]
        static class RoofTarget {
#if DEP_CURRENT
            static bool Prefix(BattleActiveBehaviorData __instance,ref Task __result){
#else
            static bool Prefix(BattleActiveBehaviorData __instance){
#endif
                var a=__instance;var x=a.Self;
                if(!IsRoofBoss(x)||StateFor(x) is not {Roof:not null} s||!s.Roof.Plans.Contains(a))return true;
                if(s.Roof.Special){
#if DEP_CURRENT
                    a.TargetsKey.Clear();a.TargetsKey.AddRange(Opposite(x).Select(y=>y.Key));
#else
                    a.Targets.Clear();a.Targets.AddRange(Opposite(x));
#endif
                }else if(a.BattleSkillData?.Id!=Counter){
                    if(BattleHelper.FightContent?.CurrentPhase!=EFightPhase.ResultStage)RedirectRoof(x,s);
                    if(!a.Targets.Any(y=>Enemy(x,y))){
                        var focus=a.BattleSkillData?.Id==Daughter&&Enemy(x,s.Mistaken)?s.Mistaken:
                            Enemy(x,s.Target)?s.Target:Replacement(x,s,false);
#if DEP_CURRENT
                        a.TargetsKey.Clear();if(focus!=null)a.TargetsKey.Add((focus).Key);
#else
                        a.Targets.Clear();if(focus!=null)a.Targets.Add(focus);
#endif
                    }
                }
#if DEP_CURRENT
                __result=Task.CompletedTask;
#endif
                return false;
            }
        }
        static async Task RoofClashes(BattleRole x,State s){
            var r=s.Roof;
            if(r==null||Stopped(x)||r.StartClash==s.Round||BattleHelper.FightContent?.CurrentPhase!=EFightPhase.ResultStage)return;
            r.StartClash=s.Round;
            RedirectRoof(x,s);
            if(!r.Special)return;
            // 逐人算骰、逐次扣威力。仅把显示放到各自 HUD，同一段 1.8 秒内看完。
            var results=new List<(DiceResultData attack,DiceResultData defence)>();
            foreach(var y in Opposite(x).ToArray()){
                if(StateFor(x)!=s||BattleHelper.GameOptionIsBreak)return;
                if(!Enemy(x,y))continue;
                if(await LostCombat(x,y,results))await Give(x,x,DamageDown,RoofRules.ClashWeakness);
            }
            if(StateFor(x)!=s||BattleHelper.GameOptionIsBreak)return;
            var hud=PrefabSingleton<UIBattlePanel>.Instance;
            await Task.WhenAll(results.Where(p=>p.defence.Role?.Model!=null&&p.defence.Role.Model.Hud!=null)
                .Select(p=>hud.PlayCompareDiceAnim(p.attack,p.defence,selfCompare:false)));
        }
        static async Task<bool> LostCombat(BattleRole x,BattleRole y,
            List<(DiceResultData attack,DiceResultData defence)> results=null){
            var attack=CombatDie(x);var defence=CombatDie(y);
            await BattleHelper.UpdateDiceResultData(new List<DiceResultData>{attack,defence});
            if(results==null)await ShowClash(x,attack,defence);
            else results.Add((attack,defence));
            return !Pass(attack.Result)||Holds(defence.Result,attack.Result);
        }
        // 等整招、追击、行动结束事件都交还控制权。保留队首给原生/多槽流程移除。
        // 其余角色不逐个运行空行动，也不模拟回合结束，统一进入原生 RoundEnd。
        [HarmonyPatch(typeof(BattleRole),nameof(BattleRole.ActionEnd))]
        static class FinishFurioso {
            static void Postfix(BattleRole __instance,ref Task __result){
                if(!IsRoofBoss(__instance)||Stopped(__instance)||StateFor(__instance) is not {Roof:{Special:true},Used:true} s)return;
                var fight=BattleHelper.FightContent;
                if(fight?.CurActionRole==__instance)__result=After(__result,fight,__instance,s,s.Round);
            }
            static async Task After(Task prior,BattleFightContent fight,BattleRole x,State s,int round){
                await prior;
                if(BattleHelper.FightContent!=fight||BattleHelper.GameOptionIsBreak||fight.IsFightOver||
                    fight.IsRestartBattleBreak||fight.IsGiveUpBattleBreak||StateFor(x)!=s||s.Round!=round)return;
                EndAllActions(fight,x);
            }
        }
        static void EndAllActions(BattleFightContent fight,BattleRole x){
            var queue=fight.SequenceList;
            if(queue!=null&&queue.Count>1&&queue[0]==x&&fight.CurActionRole==x)
                queue.RemoveRange(1,queue.Count-1);
        }
    }
}
