using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using BattleSkillEvent;
using BusCombat;
using Game;
using Game.SkillData;
using GamePlayEvent;
using HarmonyLib;
using MOD;
using UnityEngine;
using B=BusCombat.BattleStatus;
using R=Vergil945.Rules;

namespace Vergil945
{
    internal static partial class Battle
    {
        internal sealed class State
        {
            internal bool Ego,Changing,Started,Fallen;
            internal int Turn=-1,End=-1,Convert=-1,FirstSword=-1,Heal,Investigators;
            internal Task Running;
            internal EmperorShell Shell;
            internal EmperorState Crown;
            internal int PestRound=-1;
        }
        static readonly ConditionalWeakTable<BattleFightContent,Dictionary<BattleRole,State>> States=new();
        internal static State For(BattleRole x){
            var f=CurrentGame.FightContent;
            if(f==null||x==null)return null;
            var members=States.GetOrCreateValue(f);
            if(!members.TryGetValue(x,out var s))members[x]=s=new State();
            return s;
        }
        internal static Func<BattleActiveBehaviorData,BattleRole,int,bool> Severed { get;set; }
        internal static Task Transform(BattleRole x){
            var s=For(x);
            if(s==null||!Alive(x)||!Mine(x))return Task.CompletedTask;
            if(s.Changing)return s.Running??Task.CompletedTask;
            if(s.Ego)return Task.CompletedTask;
            s.Changing=true;
            return s.Running=Bloom(x,s,CurrentGame.FightContent);
        }
        static async Task Bloom(BattleRole x,State s,BattleFightContent f){
            try {
                await Film.Play(x,Array.Empty<BattleRole>(),R.Transform,0,()=>Live(f)&&Alive(x),_=>false,null);
                if(!Live(f)||!Alive(x)||For(x)!=s)return;
                await B.GrantLayers(x,x,R.Form,1,false,null);
                if(!Live(f)||For(x)!=s)return;
                s.Ego=true;
                Film.Bind(x);
                if(Playable(x))AttackHand.Get(x);
            } finally {s.Changing=false;}
        }
        [HarmonyPatch(typeof(BattleActiveBehaviorData),"TriggerHandOptionEffect")]
        static class Manual {
            static void Postfix(BattleActiveBehaviorData __instance,EBattleSkillTrigger __0,ref Task __result){
                if(__0==EBattleSkillTrigger.DiceSuccess&&__instance.BattleSkillData?.Id==R.Transform&&Playable(__instance.Self))
                    __result=Use(__result,__instance.Self,CurrentGame.FightContent);
            }
            static async Task Use(Task prior,BattleRole actor,BattleFightContent f){
                await prior;
                if(Live(f)&&!CoreHelper.GameOptionIsBreak&&Alive(actor)&&!Bloomed(actor))
                    await Transform(actor);
            }
        }
        [HarmonyPatch(typeof(RoleData),nameof(RoleData.Speed),MethodType.Getter)]
        static class Speed {
            static void Postfix(RoleData __instance,ref int __result){
                if(IsEmperor(__instance.Role)&&For(__instance.Role)?.Crown is {} crown){
                    __result=Math.Max(1,crown.Speed+B.Layers(__instance.Role,B.HasteId)-B.Layers(__instance.Role,B.BindId));
                    return;
                }
                if(Mine(__instance.Role)&&B.Layers(__instance.Role,R.Heart)>0)__result+=50;
            }
        }
        [HarmonyPatch(typeof(BuffData),nameof(BuffData.TriggerBuff))]
        static class IgnoreBleed {
            static bool Prefix(BuffData __instance,BattleRole __0,EBuffTriggerType __1,ref Task __result){
                if(__instance.Id!=B.BleedId||__1!=EBuffTriggerType.RoundStart||!Bloomed(__0)||
                    __instance.DisableBuff||__instance.CurLayer<=0)return true;
                __result=__instance.ChangeLayer(__0,-1);
                return false;
            }
        }
        internal static bool IsInvestigator(BattleRole x)=>x?.Data!=null&&x.IsAlly&&!Assist(x)&&!x.IsSummonRole&&!x.IsNPCSummonRole&&
            x.Data.RoleType!=ERoleType.Partner&&x.Data is not PartnerRoleData&&
            (x.IsHero||x.Data.RoleType==ERoleType.Investigator||x.Data is HeroRoleData||x is BattleNpcRole {IsHeroNpc:true});
        static async Task Start(BattleFightContent f,BattleRole x,State s){
            if(s.Started)return;
            s.Started=true;
            if(x.GetBuff(R.Form)!=null&&!s.Ego)await x.RemoveBuff(R.Form,showChangeTip:false);
            s.Investigators=f.Allies.Count(a=>IsInvestigator(a)&&Alive(a));
            Film.Bind(x);
            if(B.Layers(x,R.Heart)==0)await B.GrantLayers(x,x,R.Heart,1,false,null);
        }
        static async Task Round(BattleFightContent f,BattleRole x,State s){
            int round=f.Round;
            if(s.Turn==round)return;
            s.Turn=round;
            await Start(f,x,s);
            if(R.Automatic(Kind(x),round))await Transform(x);
            if(!Live(f)||!Alive(x))return;
            if(s.Ego)await B.Grant(x,x,B.HasteId,3);
            // 若剧情与伙伴同场，屏障取本轮所有在场血幕的最高值，避免互相覆盖。
            var members=f.Allies.Where(Alive).Distinct().ToArray();
            var sources=members.Where(Mine).ToArray();
            int san=R.Sanity(Kind(x));
            foreach(var y in members){
                if(!Live(f)||!Alive(x))break;
                if(!Alive(y))continue;
                int Shield(BattleRole giver)=>Assist(giver)&&Coins(f)?600:R.Barrier(Kind(giver),giver==y,s.Investigators);
                int amount=Shield(x);
                if(!sources.Any(z=>z!=x&&Shield(z)>amount)){
                    await BattleSupport.ResetBarrier(x,y,amount);
                    Field.Shield(f,y);
                }
                if(san>0&&x.GetTraitData(R.GuideTrait)!=null&&y.Data.GetRoleExtraAttrMaxValue(ERoleExtraAttribute.CurrentSan)>0)
                    await y.Data.ChangeAttr(true,new ChangeAttrData(ERoleExtraAttribute.CurrentSan,san.ToString()),playAnim:false);
            }
        }
        static async Task End(BattleFightContent f,BattleRole x,State s){
            if(s.End==f.Round)return;
            s.End=f.Round;
            int blind=B.Layers(x,R.Blind),blood=B.Layers(x,B.BleedId);
            int loss=R.BlindLoss(blood,blind);
            if(loss>0){
                await Film.Play(x,Array.Empty<BattleRole>(),R.Thorn,0,()=>Live(f)&&Alive(x),_=>false,null);
                if(!Live(f)||!Alive(x)||B.Layers(x,R.Blind)==0)return;
                await x.Data.ChangeAttr(true,new ChangeAttrData(ERoleExtraAttribute.CurrentHp,(-loss).ToString()),playAnim:false);
                if(Live(f)&&Alive(x)&&B.Layers(x,B.BleedId)>0)
                    await x.GetBuff(B.BleedId).TriggerBuff(x,EBuffTriggerType.RoundStart);
            }
            if(Mine(x)&&Alive(x)&&Live(f))
                foreach(var y in f.CurWaveEnemies.Where(Alive).ToArray())
                    if(2L*y.Data.Hp.Value>=y.Data.Hp.MaxValue)NextRoundBuffs.Queue(x,y,B.BindId,3);
        }
        [HarmonyPatch(typeof(BattleRole),nameof(BattleRole.TriggerBuffs),new[]{typeof(EBuffTriggerType),typeof(object[])})]
        static class Turns {
            static void Postfix(BattleRole __instance,EBuffTriggerType __0,ref Task __result){
                if(__0 is EBuffTriggerType.BeforeRoundStart or EBuffTriggerType.RoundEnd or EBuffTriggerType.BattleEnd)
                    if(HasCarapace(__instance))__result=ShellTurn(__result,__instance,__0);
                if(__instance?.Data!=null&&(__instance.Data.ConfigId==R.Emperor||
                    __instance.IsAlly&&(__0==EBuffTriggerType.BattleEnd||__0==EBuffTriggerType.RoundStart||
                    __0==EBuffTriggerType.RoundEnd||__0==EBuffTriggerType.Death)))
                    __result=EmperorTurn(__result,__instance,__0);
                if(__0==EBuffTriggerType.BattleStart&&(Spar(__instance)||IsEmperor(__instance)))
                    __result=JoinGuide(__result,__instance.CurFightContent,__instance);
                if(__0==EBuffTriggerType.StrickBackStart&&!__instance.IsAlly)__result=Strike.BeforeCounter(__result,__instance);
                if(__0 is not(EBuffTriggerType.BattleStart or EBuffTriggerType.BeforeRoundStart or EBuffTriggerType.RoundStart or
                    EBuffTriggerType.RoundEnd or EBuffTriggerType.BattleEnd))return;
                if(!Mine(__instance)&&__instance?.Data?.BuffList?.Exists(b=>b?.Id==R.Blind)!=true)return;
                __result=After(__result,__instance,__0,CurrentGame.FightContent);
            }
            static async Task After(Task prior,BattleRole x,EBuffTriggerType phase,BattleFightContent f){
                await prior;
                if(phase==EBuffTriggerType.BattleEnd){
                    foreach(int id in new[]{R.Heart,R.Form,R.Blind})if(x.GetBuff(id)!=null)await x.RemoveBuff(id,showChangeTip:false);
                    if(f!=null&&States.TryGetValue(f,out var roles))roles.Remove(x);
                    if(Mine(x))Film.Unbind(x);
                    return;
                }
                if(!Live(f)||!Alive(x))return;
                var s=For(x);
                if(phase==EBuffTriggerType.BattleStart&&Mine(x))await Start(f,x,s);
                if(phase==EBuffTriggerType.BeforeRoundStart&&Mine(x))await Round(f,x,s);
                if(phase==EBuffTriggerType.RoundEnd)await End(f,x,s);
                // 等原生回合开始流血结算完毕再转换，不让新增流血立刻跳伤。
                if(phase==EBuffTriggerType.RoundStart&&s.Convert!=f.Round&&B.Layers(x,R.Blind)>0){
                    s.Convert=f.Round;
                    int n=B.Layers(x,R.Blind);
                    await x.RemoveBuff(R.Blind,showChangeTip:false);
                    await B.Grant(x,x,B.BindId,n);
                    await B.Grant(x,x,B.BleedId,n);
                }
            }
        }
        [HarmonyPatch(typeof(BattleFightContent),nameof(BattleFightContent.UninstallOnRestart))]
        static class Restart {
            static void Prefix(BattleFightContent __instance){ForecastView.Clear(__instance);Field.Clear(__instance);ClearPests(__instance);States.Remove(__instance);Film.Clear();}
        }
    }
}
