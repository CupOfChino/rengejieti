using System;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using Game;
using HarmonyLib;
using UnityEngine;
using R=Vergil945.Rules;

namespace Vergil945
{
    internal static partial class Battle
    {
        [HarmonyPatch(typeof(BuffHelper),nameof(BuffHelper.HaveImmunizationBuff))]
        static class GuideImmunity {
            static bool Prefix(RoleData __0,int __1,ref bool __result){
                if(!R.Immune(__0?.ConfigId??0,__1))return true;
                __result=true;
                return false;
            }
        }

        // 在公共屏障抵扣前取受击姿势，全额吸收也有反馈。血泪和盲血等直接扣血不经这里。
        [HarmonyPatch(typeof(BattleRole),nameof(BattleRole.SetDamage))]
        static class GuardPose {
            static void Prefix(BattleRole __instance,uint __0,ref bool __1,RoleHitData __3,bool __runOriginal){
                if(__runOriginal&&__0>0&&Mine(__instance)&&(__1||__3?.Attacker!=null)&&Film.Guard(__instance))
                    __1=false;
            }
        }

        // 倒地后可能已从在场列表移除。只认这场战斗中已入场的剧情助战。
        [HarmonyPatch(typeof(BattleRole),nameof(BattleRole.SetLiftState))]
        static class FallenGuide {
            static void Postfix(BattleRole __instance,ELifeState __0,ref Task __result){
                var f=CurrentGame.FightContent;
                if(__0==ELifeState.Death&&Assist(__instance)&&f!=null&&States.TryGetValue(f,out var members)
                    &&members.TryGetValue(__instance,out var s))__result=Observe(__result,__instance,s);
            }
            static async Task Observe(Task prior,BattleRole x,State s){
                await prior;
                if(x.IsDeath)s.Fallen=true;
            }
        }

        static bool Defeated(string key){
            var f=CurrentGame.FightContent;
            if(f==null||f.Key!=key||f.IsRestartBattleBreak||f.IsGiveUpBattleBreak||
                !States.TryGetValue(f,out var members))return false;
            foreach(var pair in members){
                var x=pair.Key;
                var s=pair.Value;
                if(!s.Started||!Assist(x))continue;
                return R.Defeated(x.Data.ConfigId,s.Fallen||x.IsDeath,s.Investigators,
                    f.AllAllies.Any(a=>IsInvestigator(a)&&!a.IsDeath));
            }
            return false;
        }
        [HarmonyPatch(typeof(BattleFightContent),nameof(BattleFightContent.ServerCheckAllyAllDead))]
        static class LostGuide {
            static void Postfix(string __0,ref bool __result){
                if(!__result&&Defeated(__0))__result=true;
            }
        }
        [HarmonyPatch(typeof(BattleFightContent),nameof(BattleFightContent.ServerCheckEnemiesAllDead))]
        static class MutualDefeat {
            static void Postfix(string __0,ref bool __result){
                if(__result&&Defeated(__0))__result=false;
            }
        }
    }

    // 只消费大厅实际记录的通关结局。PartnerData.EndingKeys 属于伙伴经历。
    internal static class Reward
    {
        static readonly ConditionalWeakTable<GameHallData,Pending> Jobs=new();
        sealed class Pending { internal Task Work; }
        static bool Won(ModuleEndingData e)=>e!=null&&R.Cleared(e.ModuleKey,e.EndingKey,e.IsReal);

        [HarmonyPatch(typeof(HallWorld),nameof(HallWorld.AddModuleEnding))]
        static class Ending {
            static void Postfix(HallWorld __instance,ModuleEndingData __0,StoryModuleData __1,bool __runOriginal){
                if(__runOriginal&&Won(__0)&&__1?.Endings?.Exists(Won)==true)_=Check(__instance);
            }
        }
        [HarmonyPatch(typeof(HallWorld),nameof(HallWorld.FreshLibPartner))]
        static class Library {
            static void Postfix(HallWorld __instance,ref Task __result,bool __runOriginal){
                if(__runOriginal)__result=After(__result,__instance);
            }
            static async Task After(Task prior,HallWorld hall){
                await prior;
                // 旧版伙伴底卡可能尚无固定投影。只修复本伙伴的第一档。
                var partners=hall.HallData?.PartnerData?.LibraryPartners;
                if(partners!=null)foreach(var p in partners)Gear.FixProjection(p?.BaseData);
                await Check(hall);
            }
        }
        static Task Check(HallWorld hall){
            var data=hall.HallData;
            if(data?.PartnerData?.LibraryPartners==null||data.HallModule?.StoryModules==null)return Task.CompletedTask;
            var job=Jobs.GetOrCreateValue(data);
            return job.Work is {IsCompleted:false} ? job.Work : job.Work=Unlock(hall,data);
        }
        static async Task Unlock(HallWorld hall,GameHallData data){
            try{
                var list=data.PartnerData.LibraryPartners;
                var guide=list.Find(p=>p?.BaseData?.ConfigId==R.Partner);
                if(guide==null||list.Exists(p=>p?.BaseData?.ConfigId==R.Partner&&p.Unlock)||
                    !hall.IsPartnerAvailable(guide))return;
                if(hall.GetStoredEndingModuleList().Exists(m=>m?.Endings?.Exists(Won)==true))
                    await hall.UnlockPartner(R.Partner);
            }catch(Exception e){
                Debug.LogError("维吉尔伙伴解锁未完成，下次刷新伙伴库时重试。"+e);
            }
        }
    }
}
