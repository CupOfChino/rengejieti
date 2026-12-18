using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using Game;
using Game.SkillData;
using HarmonyLib;
using MOD;
using B=BusCombat.BattleStatus;

namespace RienPartner
{
    internal static partial class Rien
    {
        // 原杖只留在里恩的固定投影。读旧档只过滤可选列表，不删除大厅藏品。
#if DEP_CURRENT
        [HarmonyPatch(typeof(HallWorld),nameof(HallWorld.AllMythicalItem),MethodType.Getter)]
        static class PlayerProjections {
            static void Postfix(ref List<MOD_Dynamic_MythicalItem> __result){
                if(__result!=null)__result=__result.FindAll(i=>i?.Index!=Staff);
            }
#else
        [HarmonyPatch(typeof(HallWorld),nameof(HallWorld.GetMythicalItemList))]
        static class PlayerProjections {
            static void Postfix(List<MOD_Dynamic_MythicalItem> __result)=>__result?.RemoveAll(i=>i?.Index==Staff);
#endif
        }
        [HarmonyPatch(typeof(HallWorld),nameof(HallWorld.AddMythicalItem))]
        static class PrivateStaff {
            static bool Prefix(int __0)=>__0!=Staff;
        }
        [HarmonyPatch(typeof(RoleData),nameof(RoleData.SetMythicalItem))]
        static class StaffSelection {
            static bool Prefix(RoleData __instance,MythicalGradeData __0)=>__0?.MythicalId!=Staff||IsRienPartner(__instance);
        }
        static readonly ConditionalWeakTable<BattleFightContent,Dictionary<BattleRole,RoofRules.Reward>> Rewards=new();
        static RoofRules.Reward RewardOf(BattleFightContent fight,BattleRole y){
            var all=Rewards.GetOrCreateValue(fight);
            if(!all.TryGetValue(y,out var reward))all[y]=reward=new RoofRules.Reward();
            return reward;
        }
        static async Task ReunionRound(Task prior,BattleRole role,BattleFightContent fight,int round){
            await prior;
            if(fight!=BattleHelper.FightContent||fight.Round!=round||!BattleHelper.IsInBattle||
                BattleHelper.GameOptionIsBreak||!Alive(role)||Hp(role)<=0||
                role.GetTraitData(Reunion)?.CurrentState!=ETraitState.Wake||
                !RewardOf(fight,role).Recover(round))return;
            await Change(role,ERoleExtraAttribute.CurrentHp,1);
            if(fight==BattleHelper.FightContent&&!BattleHelper.GameOptionIsBreak)await Sanity(role,1);
        }

        // 两态共用 CreateEvent 的三组原生奖励骰。自定义判定单列于 CommonExDice。
#if DEP_CURRENT
        [HarmonyPatch(typeof(BattleHelper),nameof(BattleHelper.GetDiceChangeDetailList),new[]{
            typeof(RoleData),typeof(EDiceValueType),typeof(int),typeof(DiceVariableData),
            typeof(CheckDetailAdditionalData),typeof(BattleRole)})]
        static class ReunionCustomDice {
            static void Postfix(RoleData roleData,EDiceValueType __1,BattleRole runtimeRole,List<CheckDetailData> __result){
                BattleRole __0=runtimeRole??roleData?.Role;
#else
        [HarmonyPatch(typeof(BattleHelper),nameof(BattleHelper.GetDiceChangeDetailList))]
        static class ReunionCustomDice {
            static void Postfix(BattleRole __0,EDiceValueType __1,List<CheckDetailData> __result){
#endif
                if(__1!=EDiceValueType.Custom||__result==null||__0?.GetTraitData(Reunion) is not {} trait)return;
                if(__result.Exists(q=>q?.TraitData==trait))return;
                var row=BattleHelper.GetSourceKeyDetailData(__0,trait.SourceKey,1);
                if(row!=null)__result.Add(row);
            }
        }
        [HarmonyPatch(typeof(BattleFightContent),"_UpdateRoleStateOnBattleEnd")]
        static class ReunionRecovery {
            static void Postfix(BattleFightContent __instance,ref Task __result){
                if(Rewards.TryGetValue(__instance,out var all))__result=Finish(__result,__instance,all);
            }
            static async Task Finish(Task prior,BattleFightContent fight,Dictionary<BattleRole,RoofRules.Reward> all){
                await prior;
                Rewards.Remove(fight);
                foreach(var p in all.ToArray()){
                    var role=p.Key;
                    if(p.Value.Spent&&role?.Data?.LifeState==ELifeState.SevereWound)
                        await role.SetLiftState(ELifeState.Healthy);
                }
            }
        }
        static async Task OracleOpening(Task prior,BattleRole role,BattleFightContent fight){
            await prior;
            if(fight!=BattleHelper.FightContent||!Alive(role)||!WearsOracle(role))return;
            var state=RewardOf(fight,role);
            if(state.Started)return;
            state.Started=true;
            // 按阵营施加开场状态。这里不筛选可点击目标，亦不占用命中触发的限额。
            var present=fight.Allies.Concat(fight.CurWaveEnemies.Cast<BattleRole>()).Where(Alive).Distinct().ToArray();
            foreach(var y in present){
                if(fight!=BattleHelper.FightContent||BattleHelper.GameOptionIsBreak)return;
                await Give(role,y,y.IsAlly==role.IsAlly?B.BreathId:B.SinkingId,5);
            }
        }
        static async Task OracleContact(Task prior,BattleRole owner,BattleRole victim,BattleFightContent fight,int round){
            await prior;
            if(BattleHelper.FightContent!=fight||!Alive(owner)||BattleHelper.GameOptionIsBreak)return;
            var (sink,breathe)=RewardOf(fight,owner).Hit(round,Alive(victim));
            if(sink)await Give(owner,victim,B.SinkingId,1);
            if(breathe)await Give(owner,owner,B.BreathId,1);
        }
    }
}
