#if DEP_CURRENT
using System;
using System.Linq;
using System.Threading.Tasks;
using Game;
using Game.SkillData;
using HarmonyLib;
using MOD;
using B = BusCombat.BattleStatus;
using R = ValennaBattle.VergiliusRules;
namespace ValennaBattle
{
    internal static partial class ValennaBossBattle
    {
        [HarmonyPatch(typeof(BattleRole),nameof(BattleRole.TriggerBuffs),new[]{typeof(EBuffTriggerType),typeof(object[])})]
        private static class BloodCurtain
        {
            private static void Postfix(BattleRole __instance,EBuffTriggerType __0,ref Task __result)
            {
                if(!BattleHelper.IsInBattle || BattleHelper.FightContent is not BattleFightContent f ||
                    !Encounters.TryGetValue(f,out var e) || e.Classic || e.Guide==null) return;
                if(__0==EBuffTriggerType.StrickBackStart && f.CurActionRole==e.Guide && !__instance.IsAlly &&
                    !LucioShows.IsFighter(__instance))
                    __result=VergiliusAttack.Threaten(__result,__instance,e.Guide);
                else if(__0==EBuffTriggerType.BeforeRoundStart && __instance==e.Guide)
                    __result=Start(__result,f,e);
                else if(__0==EBuffTriggerType.RoundEnd && StatusOf(__instance,R.Heat)!=null)
                    __result=Heat(__result,__instance);
                else if(__0==EBuffTriggerType.AfterRoundEnd && __instance==e.Guide && e.GazeRound!=f.Round)
                {
                    e.GazeRound=f.Round;
                    __result=Bind(__result,f,e);
                }
                else if(__0==EBuffTriggerType.BattleEnd && __instance==e.Guide)
                    VergiliusFilm.Clear();
            }
            private static async Task Start(Task prior,BattleFightContent fight,Encounter e)
            {
                await prior;
                if(fight!=BattleHelper.FightContent || !StrikeSequence.CanContinueBattle(fight) || !IsActiveFoe(e.Guide))return;
                VergiliusFilm.Bind(e.Guide);
                await GiveBloodScreen(fight,e);
                BattleDialogue.GuideRound(fight,e.Guide);
            }
            private static async Task Heat(Task prior,BattleRole role)
            {
                await prior;
                if(!IsActiveFoe(role) || StatusOf(role,R.Heat) is not BuffData heat)return;
                int hp=role.Data.Hp.Value;
                int amount=R.HeatCost(role.Data.Hp.MaxValue,heat.CurLayer);
                if(amount>0)
                    await role.Data.ChangeAttr(true,new ChangeAttrData(ERoleExtraAttribute.CurrentHp,(-amount).ToString()),
                        playAnim:false,showChangeTip:false);
                BusCombat.Tremor.ShowStatusLoss(role,VergiliusFilm.Icon("heat"),Math.Max(0,hp-role.Data.Hp.Value));
                if(ReferenceEquals(heat,role.GetBuff(R.Heat)))await role.RemoveBuff(R.Heat,showChangeTip:false);
            }
            private static async Task Bind(Task prior,BattleFightContent fight,Encounter e)
            {
                await prior;
                if(!IsActiveFoe(e.Guide) || fight!=BattleHelper.FightContent || fight.IsFightOver)return;
                foreach(var role in fight.CurWaveEnemies.Where(IsActiveFoe))
                    if(role.Data.Hp.Value*2>=role.Data.Hp.MaxValue)
                        ValennaNextRoundBuffs.Queue(e.Guide,role,B.BindId,3);
            }
        }

        [HarmonyPatch(typeof(BattleRole),nameof(BattleRole.SetLiftState))]
        private static class FallenGuide
        {
            private static void Postfix(BattleRole __instance,ELifeState __0,ref Task __result)
            {
                if(__0==ELifeState.Death && IsGuide(__instance) && FindEncounter() is Encounter e)
                    __result=AfterDeath(__result,__instance,e);
            }
            private static async Task AfterDeath(Task prior,BattleRole role,Encounter e)
            {
                await prior;
                if(!role.IsDeath)return;
                e.GuideFell=true;
                if(role.Model!=null)role.Model.PlaySpriteAnim("death",1f);
            }
        }
    }
}
#endif
