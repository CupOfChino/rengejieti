using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Game;
using Game.SkillData;
using Game.FixedSkill;
using GamePlayEvent;
using HarmonyLib;
using MOD;
using UnityEngine;
using Rng = UnityEngine.Random;

namespace RienPartner
{
    internal static partial class Rien
    {
        // 原版 OneByOne 在 CreateDiceElement 前已掷完双方的骰子。保留其后半段，
        // 让援护、反击、装备事件和命中仍按各段的实际出手顺序执行。
        sealed class WeaponRoll
        {
            public readonly int Index;
            public readonly BattleRole Victim;
            public readonly bool Hidden;
            public readonly TaskCompletionSource<bool> Ready=new(TaskCreationOptions.RunContinuationsAsynchronously);
            readonly TaskCompletionSource<bool> release=new();
            public Task Native;
            public List<BattleDiceData> Dice;
            public BattleRole Evaded;
            DiceResultData attack,defence;
            List<DiceResultData> defenders;
            EBattleDefenceType defenceType;
            bool clashed;
            public WeaponRoll(int index,BattleRole victim,bool hidden){
                Index=index;Victim=victim;Hidden=hidden;
            }
            public bool Dodged(BattleRole victim){
                var d=Dice?.FirstOrDefault()?.TargetData;
                if(d?.Role!=victim)d=defenders?.Find(die=>die?.Role==victim);
                return d!=null&&!d.IsNoRoll&&d.OriginExtraAttr==ERoleExtraAttribute.Dodge&&Pass(d.Result);
            }
            public Task Capture(BattleActiveBehaviorData action,Strike a,List<BattleDiceData> dice){
                Dice=dice;
                attack=action.RollDice;
                defenders=CounterDice.Dice(action);
                defence=Victim.CurrentDefenceData?.RollDice;
                defenceType=Victim.CurrentDefenceData?.DefenceType??EBattleDefenceType.None;
                clashed=a.Clashed;
                Ready.TrySetResult(true);
                return release.Task;
            }
            public async Task Complete(BattleActiveBehaviorData action,Strike a,Func<bool,Task> resolve){
                if(Dice==null||release.Task.IsCompleted)return;
#if DEP_CURRENT
                var targets=action.TargetsKey;
#else
                var targets=action.Targets;
#endif
                var oldAttack=action.RollDice;
                var oldDefenders=CounterDice.Dice(action);
                try{
#if DEP_CURRENT
                    action.TargetsKey=new List<string>{Victim.Key};
#else
                    action.Targets=new List<BattleRole>{Victim};
#endif
                    action.RollDice=attack;
                    CounterDice.Dice(action)=defenders;
                    if(resolve!=null&&Victim.CurrentDefenceData!=null){
                        Victim.CurrentDefenceData.RollDice=defence;
                        Victim.CurrentDefenceData.DefenceType=defenceType;
                    }
                    a.Index=Index;
                    a.Clashed=clashed;
                    a.WeakFinish=false;a.WeakOrder=false;
                    a.Target=Victim;
                    a.Resolve=resolve;
                    a.Resolving=resolve==null?null:this;
                    // 跳过已经失效的目标时仍释放原生任务，但不能让旧结果触发命中或反击。
                    if(resolve==null)Dice.Clear();
                    release.SetResult(true);
                    await Native;
                    // 原生闪避过滤可能清空全部目标，导致没有可交给 Result 的目标。仍播放一次挥空。
                    if(resolve!=null&&a.Resolve!=null&&(Evaded!=null||Dodged(Victim))){
                        a.Resolve=null;
                        await resolve(false);
                    }
                }finally{
#if DEP_CURRENT
                    action.TargetsKey=targets;
#else
                    action.Targets=targets;
#endif
                    if(resolve==null){
                        action.RollDice=oldAttack;
                        CounterDice.Dice(action)=oldDefenders;
                    }
                    a.Resolve=null;
                    a.Resolving=null;
                    a.Target=null;
                }
            }
        }

        [HarmonyPatch(typeof(UIBattlePanel),nameof(UIBattlePanel.CreateDiceElement),
#if DEP_CURRENT
            new[]{typeof(List<BattleDiceData>),typeof(bool),typeof(DiceResultData)})]
#else
            new[]{typeof(List<BattleDiceData>),typeof(bool)})]
#endif
        static class CollectWeaponRoll
        {
            [HarmonyPriority(Priority.Last)]
            static bool Prefix(List<BattleDiceData> __0,bool __1,bool __runOriginal,ref Task __result){
                var action=Rolling.Value??__0?.FirstOrDefault()?.SelfData?.Role?.CurrentBehaviourData;
                if(!__runOriginal||__1||action==null||!Actions.TryGetValue(action,out var a)||
                    a.Pending==null||a.Pending.Dice!=null||__0?.Count!=1||
                    __0[0].SelfData?.Role!=a.Actor||
                    (__0[0].TargetData?.Role is {} defender&&defender!=a.Pending.Victim))return true;
                __result=a.Pending.Capture(action,a,__0);
                return false;
            }
        }

        static async Task<WeaponRoll> RollWeapon(BattleActiveBehaviorData action,Strike a,int index,BattleRole victim,bool hidden){
            var roll=new WeaponRoll(index,victim,hidden);
#if DEP_CURRENT
            var targets=action.TargetsKey;
#else
            var targets=action.Targets;
#endif
            a.Index=index;
            a.Target=victim;
            a.Clashed=false;
            a.Pending=roll;
            try{
#if DEP_CURRENT
                action.TargetsKey=new List<string>{victim.Key};
#else
                action.Targets=new List<BattleRole>{victim};
#endif
                roll.Native=action.DiceCheckProcess();
                // 禁止并发改写同一行动。上一次已停在展示入口或原生已提前结束，才能投下一组。
                await Task.WhenAny(roll.Ready.Task,roll.Native);
                if(roll.Dice==null)await roll.Native;
                return roll;
            }finally{
#if DEP_CURRENT
                action.TargetsKey=targets;
#else
                action.Targets=targets;
#endif
                a.Target=null;
                a.Pending=null;
            }
        }

        static BattleRole RandomLive(Strike a){
            var pool=a.Scope.Where(y=>Enemy(a.Actor,y)).ToArray();
            return pool.Length==0?null:pool[Rng.Range(0,pool.Length)];
        }
        static bool CanPlay(Strike a)=>Alive(a.Actor)&&!Stopped(a.Actor)&&!a.Actor.IsUnableAct&&!BattleHelper.GameOptionIsBreak&&
            BattleHelper.IsInBattle&&StateFor(a.Actor)==a.State;

        static async Task PrepareRolls(BattleActiveBehaviorData action,Strike a,List<WeaponRoll> rolls){
            var first=a.CounterTarget??a.Scope[0];
            // 先定完整段序。只有轮到失效目标的那一段时才重选，不重排余下段。
            var plan=new BattleRole[a.Weapons.Length];
            for(int i=0;i<plan.Length;i++)
                plan[i]=a.Finale&&(i>0||!Enemy(a.Actor,first))?RandomLive(a):first;
            var shown=new HashSet<BattleRole>();
            var dice=new List<BattleDiceData>();
            for(int i=0;i<plan.Length&&CanPlay(a);i++){
                var victim=plan[i];
                if(!Enemy(a.Actor,victim))break;
                var roll=await RollWeapon(action,a,i,victim,shown.Contains(victim));
                rolls.Add(roll);
                if(roll.Dice==null)continue;
                if(shown.Add(victim))dice.Add(roll.Dice[0]);
            }
            // 原版群攻展示每个目标首对攻闪骰。其余段不弹骰、不写明骰日志，仍分发检定后事件。
            foreach(var roll in rolls)
                if(roll.Hidden&&roll.Dice!=null&&CanPlay(a))await SilentChecks.Apply(roll.Dice[0]);
            if(dice.Count==0||!CanPlay(a))return;
            var panel=PrefabSingleton<UIBattlePanel>.Instance;
            try{
                // 原版在此分发 SkillCheckOver、装备和检定后状态。整组只等一次读骰时间。
                await panel.CreateDiceElement(dice,false);
            }finally{
                if(panel!=null)foreach(var pair in dice)
                    panel.RemoveDiceElement(pair.SelfData?.Role,pair.TargetData?.Role);
            }
        }

        // 暗投使用相同攻闪入口和原生检定后事件，省去弹骰、展示延时与重复的明骰日志。
        [HarmonyPatch(typeof(UIBattlePanel),nameof(UIBattlePanel.ShowBattleLog),new[]{typeof(string)})]
        static class HiddenRollLog
        {
            static bool Prefix(ref Task __result){
                var action=Rolling.Value;
                if(action==null||!Actions.TryGetValue(action,out var a)||a.Pending?.Hidden!=true)return true;
                __result=Task.CompletedTask;
                return false;
            }
        }
        static class SilentChecks
        {
            static readonly Func<UIBattlePanel,BattleRole,DiceResultData,bool,bool,EDiceResult,Task> After=
                AccessTools.MethodDelegate<Func<UIBattlePanel,BattleRole,DiceResultData,bool,bool,EDiceResult,Task>>(
                    AccessTools.Method(typeof(UIBattlePanel),"_TriggerAfterDiceCheckBuffEffect"));
            internal static async Task Apply(BattleDiceData pair){
                var panel=PrefabSingleton<UIBattlePanel>.Instance;
                foreach(var die in new[]{pair.SelfData,pair.TargetData}){
                    if(die?.Role==null)continue;
#if DEP_CURRENT
                    _=Singleton<GameEventManager>.Instance.TriggerServerEvent(ShareEvent.EGameEvent_GamePlay.SkillCheckOver,
#else
                    _=Singleton<GameEventManager>.Instance.TriggerEvent(EGameEvent_GamePlay.SkillCheckOver,
#endif
                        die.Role,(int)die.CheckType,die.CheckId,(int)die.Result);
                    if(die.CheckType==EDiceValueType.Skill)_=die.Role.TriggerEquipItemsEffect(ESkillTriggerType.UseSkill);
                }
                foreach(var die in new[]{pair.SelfData,pair.TargetData})
                    if(die?.Role!=null)await After(panel,die.Role,die,false,die.CheckType==EDiceValueType.Custom,EDiceResult.None);
            }
        }
    }
}
