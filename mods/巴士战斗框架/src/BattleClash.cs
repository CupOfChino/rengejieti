#if DEP_CURRENT
using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using Game;
using Game.SkillData;
using GamePlayEvent;
using HarmonyLib;
using MOD;
using UnityEngine;

namespace BusCombat
{
    public sealed partial class BusProfile
    {
        // 场景所有者显式启用。其他包可以只提供自身的招式，不会因此启用任何战斗。
        public Func<BattleFightContent,bool> ClashBattle;
        public Func<BattleActiveBehaviorData,BattleRole,ClashMove> ClashAttack;
    }

    public static partial class BusApi
    {
        static partial void CopyClash(BusProfile config, BusProfile profile){
            profile.ClashBattle=config.ClashBattle;
            profile.ClashAttack=config.ClashAttack;
        }
    }

    public sealed class ClashMove
    {
        public readonly ClashPower Power;
        public readonly Func<ClashOutcome,Task> Attack;
        public Func<Task> Prepare;
        public Func<ClashOutcome,Task> OnResult;
        public ClashMove(ClashPower power,Func<ClashOutcome,Task> attack){
            Power=power??throw new ArgumentNullException(nameof(power));
            Attack=attack??throw new ArgumentNullException(nameof(attack));
        }
    }

    public static class BattleClash
    {
        sealed class RoundState
        {
            internal readonly int Round;
            internal readonly HashSet<BattleActiveBehaviorData> Used=new();
            internal readonly Dictionary<BattleActiveBehaviorData,Aim> Aims=new();
            internal int Order;
            internal RoundState(int round){Round=round;}
        }
        sealed class Aim {
            internal object Skill;
            internal BattleRole Target,Original;
            internal BattleActiveBehaviorData Slot,Claim;
            internal Action<BattleRole> Redirect;
            internal bool Locked,DirectedGuard;
            internal int Order;
        }
        // 目标名单仍由游戏持有。主目标可用于普通战斗的箭头，指定攻击槽只参与拼点。
        public static void SetPrimary(BattleActiveBehaviorData action,BattleRole target,BattleActiveBehaviorData slot=null,
            bool locked=false,Action<BattleRole> redirect=null){
            var fight=action?.Self?.CurFightContent;
            if(fight==null||!ReferenceEquals(fight,CurrentGame.FightContent)||CoreHelper.IsInNetworkWorld)return;
            var state=State(fight);
            if(state.Aims.TryGetValue(action,out var before)&&before.Locked&&
               ReferenceEquals(action.BattleSkillData,before.Skill)&&target!=null)return;
            state.Aims.Remove(action);
            if(!Alive(target)||action.BattleSkillData==null||target.IsAlly==action.Self.IsAlly||
                !ReferenceEquals(target.CurFightContent,fight)||action.Targets?.Contains(target)!=true){
                if(before?.Slot!=null)RefreshClaims(fight);
                return;
            }
            state.Aims[action]=new Aim{Skill=action.BattleSkillData,Target=target,Original=target,Order=++state.Order,
                Slot=slot?.Self==target&&Enabled(fight)?slot:null,Locked=locked,Redirect=redirect};
            if(slot!=null||redirect!=null||before?.Slot!=null)RefreshClaims(fight);
        }
        static Aim Selected(BattleActiveBehaviorData action){
            var f=action?.Self?.CurFightContent;
            return f!=null&&Active.TryGetValue(f,out var state)&&state.Round==f.Round&&
                state.Aims.TryGetValue(action,out var aim)&&ReferenceEquals(aim.Skill,action.BattleSkillData)&&
                action.Targets?.Contains(aim.Target)==true?aim:null;
        }
        public static BattleRole MainTarget(BattleActiveBehaviorData action)=>Selected(action)?.Target;
        // 防御依旧占用原拼点槽。只标记这次选定的行动，箭头由可视化模组统一绘制。
        public static void MarkDirectedGuard(BattleActiveBehaviorData action){
            if(Selected(action) is {} aim)aim.DirectedGuard=true;
        }
        public static bool IsDirectedGuard(BattleActiveBehaviorData action)=>Selected(action)?.DirectedGuard==true;
        public static BattleActiveBehaviorData TargetSlot(BattleActiveBehaviorData action){
            var aim=Selected(action);
            return aim?.Claim??aim?.Slot;
        }
        public static bool CanChallenge(BattleActiveBehaviorData action,BattleActiveBehaviorData enemy){
            if(action==null||enemy==null||!Alive(action.Self)||!Alive(enemy.Self)||action.Self.IsAlly==enemy.Self.IsAlly)return false;
            var aim=Selected(enemy);
            if(aim==null)return enemy.Targets?.Contains(action.Self)==true;
            if(aim.Locked)return aim.Slot!=null?aim.Slot==action:aim.Original==action.Self;
            if(aim.Original==action.Self)return true;
            return aim.Redirect!=null&&action.Self.Data.Speed>enemy.Self.Data.Speed;
        }
        // 只在选招变动和首次执行前重算。撤回最快者会恢复第二人，再撤回恢复原名单。
        public static void RefreshClaims(BattleFightContent fight){
            if(!Enabled(fight)||!Active.TryGetValue(fight,out var state)||state.Round!=fight.Round||state.Used.Count!=0)return;
            foreach(var pair in state.Aims.ToArray()){
                var enemy=pair.Key;
                var aim=pair.Value;
                if(aim.Redirect==null||aim.Locked||Selected(enemy)!=aim||!Alive(enemy.Self))continue;
                var best=state.Aims.Where(p=>p.Value.Slot==enemy&&!p.Value.Locked&&Selected(p.Key)==p.Value&&
                    !p.Key.ActionFinish&&Attack(p.Key)&&CanChallenge(p.Key,enemy)&&
                    Slots(p.Key.Self).Contains(p.Key)&&Find(p.Key,enemy.Self)!=null&&Find(enemy,p.Key.Self)!=null)
                    .OrderByDescending(p=>p.Key.Self.Data.Speed).ThenBy(p=>p.Value.Order)
                    .Select(p=>p.Key).FirstOrDefault();
                if(aim.Claim==best)continue;
                var target=best?.Self??aim.Original;
                if(aim.Target!=target)aim.Redirect(target);
                aim.Claim=best;
                aim.Target=target;
            }
        }
        static readonly ConditionalWeakTable<BattleFightContent,RoundState> Active=new();
        static readonly HashSet<Delegate> Bad=new();
        static void Error(Delegate fn,Exception e){
            if(Bad.Add(fn))Debug.LogError("[BusClash] "+e);
        }
        public static bool Enabled(BattleFightContent fight){
            if(fight==null||fight.IsSpecialBattleActive||CoreHelper.IsInNetworkWorld||fight.IsFightOver||
               fight.IsRestartBattleBreak||fight.IsGiveUpBattleBreak||!ReferenceEquals(CurrentGame.FightContent,fight))return false;
            foreach(var profile in BusApi.Profiles){
                if(profile.ClashBattle==null)continue;
                try{if(profile.ClashBattle(fight))return true;}
                catch(Exception e){Error(profile.ClashBattle,e);}
            }
            return false;
        }

        public static int Heads(BattleRole actor,int bonus=0){
            int skill=actor.Data.GetSkillValue(EExploreSkill.Combat);
            int change=StatusDice.ClashBonus(actor)+bonus;
            return Math.Max(0,Math.Min(100,skill+change/5*5));
        }

        static bool Alive(BattleRole x)=>x?.Data!=null&&!x.IsDeath&&!x.IsEscape&&!x.IsRemoved;
        static bool Attack(BattleActiveBehaviorData a)=>a!=null&&a.ActionType==EBattleActionType.Attack&&
            a.BattleSkillData?.Config!=null&&a.MagicData==null&&!a.IsThrowItemSkill&&Alive(a.Self)&&
            !a.Self.IsUnableAct&&!AttackHand.IsAutomaticRepeat(a);
        static ClashMove Find(BattleActiveBehaviorData a,BattleRole target){
            foreach(var profile in BusApi.Profiles){
                var handler=profile.ClashAttack;
                if(handler==null)continue;
                try{
                    var move=handler(a,target);
                    if(move!=null)return move;
                }catch(Exception e){Error(handler,e);return null;}
            }
            return null;
        }
        static BattleRole Primary(BattleActiveBehaviorData a)=>MainTarget(a) is {} primary?
            (Alive(primary)?primary:null):a.Targets?.FirstOrDefault(t=>Alive(t)&&t.IsAlly!=a.Self.IsAlly);
        static bool AimsAt(BattleActiveBehaviorData a,BattleActiveBehaviorData b){
            var aim=Selected(a);
            var slot=aim?.Claim??aim?.Slot;
            return aim!=null?aim.Target==b.Self&&(slot==null||slot==b):
                a.Targets?.Contains(b.Self)==true;
        }
        // 两边都从同一批互指的槽中选择。副目标的高速行动不能抢走显式指定的主槽。
        static IEnumerable<BattleActiveBehaviorData> Candidates(BattleActiveBehaviorData a,RoundState state,BattleActiveBehaviorData running){
            var aim=Selected(a);
            var targets=aim==null?a.Targets.Where(Alive).Distinct():new[]{aim.Target}.AsEnumerable();
            var candidates=targets.Where(t=>Alive(t)&&t.IsAlly!=a.Self.IsAlly).SelectMany(Slots)
                .Where(b=>b!=null&&(!b.IsRunning||b==running)&&!b.ActionFinish&&!state.Used.Contains(b)&&
                    Attack(b)&&AimsAt(a,b)&&AimsAt(b,a))
                .OrderByDescending(b=>TargetSlot(b)==a)
                .ThenByDescending(b=>b.Self.Data.Speed)
                .ThenBy(b=>Selected(b)?.Order??int.MaxValue);
            foreach(var b in candidates){
                if(Find(b,a.Self)!=null&&Find(a,b.Self)!=null)yield return b;
            }
        }
        static bool Accepts(BattleActiveBehaviorData b,BattleActiveBehaviorData running,RoundState state){
            // 一般的同角色多槽继续按出手顺序配对，只有显式点槽或多名应战者才需要比较优先级。
            if(TargetSlot(b)!=null)return TargetSlot(b)==running;
            var best=Candidates(b,state,running).FirstOrDefault();
            return best==running||best!=null&&best.Self==running.Self&&TargetSlot(best)!=b;
        }
        static BattleActiveBehaviorData Opponent(BattleActiveBehaviorData a,RoundState state)=>
            Candidates(a,state,a).FirstOrDefault(b=>Accepts(b,a,state));
        // 只读当前已确认的配对。不能为悬停重排目标、重抽副目标或启动 Prepare。
        public static BattleActiveBehaviorData PreviewOpponent(BattleActiveBehaviorData a){
            var fight=a?.Self?.CurFightContent;
            if(!Enabled(fight)||!Attack(a)||a.ActionFinish||a.IsRunning||a.Targets==null)return null;
            if(!Active.TryGetValue(fight,out var state)||state.Round!=fight.Round)state=new RoundState(fight.Round);
            return state.Used.Contains(a)?null:Opponent(a,state);
        }
        // 假设此刻才确认，已有抢线者同速时保留先确认的一方。尚未选目标的技能由调用方验明威力。
        public static bool CanPreviewClaim(BattleActiveBehaviorData a,BattleActiveBehaviorData enemy){
            var fight=a?.Self?.CurFightContent;
            if(!Enabled(fight)||!CanChallenge(a,enemy)||!ReferenceEquals(enemy.Self.CurFightContent,fight)||
                !Attack(enemy)||a.ActionFinish||a.IsRunning||enemy.ActionFinish||enemy.IsRunning||
                Consumed(a)||Consumed(enemy)||a.Self.IsUnableAct)return false;
            var taken=Selected(enemy)?.Claim;
            return taken==null||taken==a||taken.ActionFinish||!Alive(taken.Self)||a.Self.Data.Speed>taken.Self.Data.Speed;
        }
        static IEnumerable<BattleActiveBehaviorData> Slots(BattleRole x){
            int n=BusActionWarning.GetSlotCount?.Invoke(x)??1;
            if(n<=1||BusActionWarning.GetSlotData==null){yield return x.CurrentBehaviourData;yield break;}
            for(int i=0;i<n;i++)yield return BusActionWarning.GetSlotData(x,i);
        }
        static RoundState State(BattleFightContent fight){
            if(Active.TryGetValue(fight,out var state)&&state.Round==fight.Round)return state;
            Active.Remove(fight);
            state=new RoundState(fight.Round);Active.Add(fight,state);return state;
        }
        static bool Valid(BattleFightContent fight,RoundState state)=>!CoreHelper.GameOptionIsBreak&&
            !fight.IsFightOver&&!fight.IsRestartBattleBreak&&!fight.IsGiveUpBattleBreak&&
            fight.Round==state.Round&&ReferenceEquals(CurrentGame.FightContent,fight)&&
            Active.TryGetValue(fight,out var active)&&ReferenceEquals(active,state);
        public static bool Consumed(BattleActiveBehaviorData a){
            var f=a?.Self?.CurFightContent;
            return f!=null&&Active.TryGetValue(f,out var s)&&s.Round==f.Round&&s.Used.Contains(a);
        }

        [HarmonyPatch(typeof(BattleFightContent),nameof(BattleFightContent.UninstallOnRestart))]
        static class Restart { static void Prefix(BattleFightContent __instance)=>Active.Remove(__instance); }
        [HarmonyPatch(typeof(BattleFightContent),nameof(BattleFightContent.UnInstall))]
        static class Exit { static void Prefix(BattleFightContent __instance)=>Active.Remove(__instance); }

        // 保留引擎的行动开始、收尾和换槽。只替换匹配的攻击检定，重入时不再调用原版骰。
        [HarmonyPatch(typeof(BattleActiveBehaviorData),nameof(BattleActiveBehaviorData.DiceCheckProcess))]
        static class Execute
        {
            [HarmonyPriority(Priority.Last)]
            static bool Prefix(BattleActiveBehaviorData __instance,ref Task __result){
                var a=__instance;
                var fight=a.Self?.CurFightContent;
                if(!Enabled(fight))return true;
                var state=State(fight);
                if(state.Used.Contains(a)){__result=Task.CompletedTask;return false;}
                if(!Attack(a)||CoreHelper.GameOptionIsBreak)return true;
                if(state.Used.Count==0)RefreshClaims(fight);
                var target=Primary(a);
                if(target==null)return true;
                var other=Opponent(a,state);
                if(other!=null)target=other.Self;
                var first=Find(a,target);
                if(first==null)return true;
                var second=other==null?null:Find(other,a.Self);
                if(second==null)other=null;
                state.Used.Add(a);
                if(other!=null)state.Used.Add(other);
                __result=Resolve(fight,state,a.Self,target,first,second);
                return false;
            }
        }
        static async Task Resolve(BattleFightContent f,RoundState s,BattleRole actor,BattleRole target,ClashMove first,ClashMove second){
            bool Live()=>Valid(f,s)&&Alive(actor)&&Alive(target);
            if(first.Prepare!=null)await first.Prepare();
            if(!Live())return;
            if(second?.Prepare!=null)await second.Prepare();
            if(!Live())return;
            var clash=new CoinClash(first.Power,second?.Power,n=>CoreHelper.RandomRange(0,n));
            if(second!=null){
                await ClashView.Show(actor,target,clash,Live);
                if(!Live())return;
                if(first.OnResult!=null)await first.OnResult(clash.First);
                if(Live()&&second.OnResult!=null)await second.OnResult(clash.Second);
            }
            if(!Live())return;
            var winner=clash.First.Defeated?second:first;
            var loser=clash.First.Defeated?first:second;
            var win=clash.First.Defeated?clash.Second:clash.First;
            var lose=clash.First.Defeated?clash.First:clash.Second;
            await winner.Attack(win);
            if(Live()&&lose?.Remains==true)await loser.Attack(lose);
        }
    }
}
#endif
