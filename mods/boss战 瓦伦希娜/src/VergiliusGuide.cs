using System;
using System.Collections.Generic;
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
        internal static bool IsGuide(BattleRole role) => role?.Data?.ConfigId == R.Guide && role.IsAlly;
        internal static bool IsInvestigator(BattleRole role) =>
            role?.Data != null && role.IsAlly && !IsGuide(role) && !role.IsSummonRole && !role.IsNPCSummonRole &&
            role.Data is not PartnerRoleData && role.Data.ConfigData is not PartnerData &&
            role.Data.RoleType != ERoleType.Partner && (role.IsHero || role is BattleNpcRole { IsHeroNpc:true } ||
            role.Data.RoleType == ERoleType.Investigator || role.Data is HeroRoleData);
        private static bool Guarded(BattleRole target) =>
            target?.Data != null && BattleHelper.FightContent is BattleFightContent fight &&
            Encounters.TryGetValue(fight,out var e) && e.Hardened.TryGetValue(target.Data,out int round) && round == fight.Round;

#if DEP_CURRENT
        private static async Task PlaceGuide(BattleFightContent fight, Encounter e)
        {
            e.Guide ??= fight.Allies.Find(IsGuide);
            if (e.Guide == null)
            {
                var rear = fight.Allies.Where(IsActiveFoe).OrderBy(x=>x.PositionInBattle).FirstOrDefault();
                if (rear == null) throw new InvalidOperationException("向导入场时友方队列为空。");
                await fight.AddSummonRole(rear,R.Guide,isFront:false,isPartner:false,callBack: role=>e.Guide=role);
                e.Guide ??= fight.Allies.Find(IsGuide);
            }
            if (e.Guide == null || !fight.Allies.Contains(e.Guide))
                throw new InvalidOperationException("向导未能加入友方队列。");
            e.JoinRound = fight.Round;
            VergiliusFilm.Bind(e.Guide);
            e.Guide.Data.AddSanBottomLimit(45,"valenna.redgaze");
            int san = e.Guide.Data.GetRoleExtraAttrValue(ERoleExtraAttribute.CurrentSan);
            if (san < 45) await e.Guide.Data.ChangeAttr(true,new ChangeAttrData(ERoleExtraAttribute.CurrentSan,(45-san).ToString()),playAnim:false,showChangeTip:false);
            for(int id=885401;id<=885405;id++) StrikeAudio.PrepareSkill(id);
            ValennaPlugin.Instance.Report($"向导入场，第 {fight.Round} 回合，站位 {e.Guide.PositionInBattle}，生命 {e.Guide.Data.Hp.MaxValue}，速度 {e.Guide.Data.Speed}，闪避 {e.Guide.Data.Dodge}。");
        }

        private static async Task GiveBloodScreen(BattleFightContent fight, Encounter e)
        {
            if(e.Classic || !IsActiveFoe(e.Guide) || e.ShieldRound==fight.Round) return;
            e.ShieldRound = fight.Round;
            foreach(var ally in fight.Allies.Where(IsActiveFoe).ToArray())
            {
                if(fight.IsFightOver || fight!=BattleHelper.FightContent) return;
                int amount=R.Shield(ally==e.Guide,e.EntryInvestigators);
                if(ally.GetBuff(R.Screen)==null) await B.GrantLayers(e.Guide,ally,R.Screen,amount,false,null);
                if(ally.GetBuff(R.Screen) is BuffData shield) shield.CurLayer=amount;
                RefreshSupportHud(ally);
            }
        }

        private static bool Defeated(string key)
        {
            var fight=BattleHelper.FightContent;
            return fight!=null && fight.Key==key && Encounters.TryGetValue(fight,out var e) && !e.Classic &&
                e.Started && !fight.IsRestartBattleBreak && (e.GuideFell || e.Guide?.IsDeath==true ||
                (e.EntryInvestigators>0 && !fight.AllAllies.Any(a=>IsInvestigator(a) && !a.IsDeath)));
        }

        [HarmonyPatch(typeof(BattleFightContent),nameof(BattleFightContent.ServerCheckAllyAllDead))]
        private static class LostGuide
        {
            private static void Postfix(string __0,ref bool __result)
            {
                if(!__result && Defeated(__0)) __result=true;
            }
        }
        [HarmonyPatch(typeof(BattleFightContent),nameof(BattleFightContent.ServerCheckEnemiesAllDead))]
        private static class PreventMutualVictory
        {
            private static void Postfix(string __0,ref bool __result)
            {
                if(__result && Defeated(__0)) __result=false;
            }
        }

        private static Func<BattleRole,int,BattleActiveBehaviorData> _slotData;
        private static void GuideSlotChanged(BattleRole actor,int index)
        {
            var fight=BattleHelper.FightContent;
            if (fight!=null && Encounters.TryGetValue(fight,out var e) && e.Guide!=null) RedirectGuide(e);
        }

        [HarmonyPatch(typeof(UIBattlePanel),nameof(UIBattlePanel.RemoveLastSelectTarget))]
        private static class UndoGuideAim
        {
            private static void Postfix() => GuideSlotChanged(null,0);
        }

        private static void Aim(BattleActiveBehaviorData action,BattleRole role)
        {
            if(role==null || action.IsRunning || action.ActionFinish) return;
            action.TargetSelectType=ETargetSelect.Enemy_Single;
            action.TargetsKey.Clear();
            action.TargetsKey.Add(role.Key);
        }
        private static void GuideTargets(BattleActiveBehaviorData action,BattleRole primary)
        {
            int size=R.Capacity(action.BattleSkillData.Id);
            if(size==1) { Aim(action,primary); return; }
            var targets=BattleHelper.FightContent.CurWaveEnemies.Where(x=>CanTarget(action.Self,x))
                .OrderByDescending(x=>x==primary).Take(size).Cast<BattleRole>().ToList();
            action.TargetSelectType=ETargetSelect.Enemy_All;
            ValennaRuntime.ReplaceTargets(action,targets);
        }

        // 多槽确认可能替换指令实例。按操作者和逻辑槽重读，撤销时从原目标重排。
        private static void RedirectGuide(Encounter e)
        {
            if(!e.Joined || e.Classic || e.Guide==null || !IsActiveFoe(e.Guide)) return;
            var fight=BattleHelper.FightContent;
            var plans=e.PlannedActions.OrderBy(p=>p.Value).Select(p=>p.Key).ToArray();
            if (plans.Length==0 || plans.Any(a=>a.IsRunning || a.ActionFinish)) return;
            bool duel=CanTarget(e.Guide,e.Lucio);
            var contributors=new List<BattleRole>();
            e.SeenPlayerActions.Clear();
            foreach(var role in fight.Allies.Where(a=>EligibleForShield(a) && IsActiveFoe(a) && !IsGuide(a)))
            {
                for(int i=0,n=Math.Max(1,_actualSlotCount?.Invoke(role)??1);i<n;i++)
                {
                    var a=(i==(_editIndex?.Invoke(role)??0)?role.CurrentBehaviourData:null)??_slotData?.Invoke(role,i);
                    if(a!=null && e.SeenPlayerActions.Add(a) && !a.ActionFinish && (a.IsAttackAction || a.MagicData!=null) &&
                        a.Targets?.Contains(e.Lucio)==true) contributors.Add(role);
                }
            }
            var singles=plans.Where(a=>a.Self==e.Guide && R.Capacity(a.BattleSkillData.Id)==1).ToArray();
            int round=GuideRound(e);
            int count=Enumerable.Range(0,2).Count(i=>R.Capacity(R.Move(round,i))==1);
            e.ReleaseCount=duel && CanTarget(e.Guide,e.Boss)?Math.Min(count,contributors.Count):0;
            e.Released.Clear();
            for(int i=0;i<singles.Length;i++)
            {
                if(i<e.ReleaseCount) e.Released.Add(singles[i]);
                Aim(singles[i], !duel || i<e.ReleaseCount ? e.Boss:e.Lucio);
            }
            // 按槽位从右向左，只拉走可对抗的攻击。处置永远保留原来的调查员目标。
            foreach(var pair in e.Pulled) if(CanTarget(e.Boss,pair.Value)) Aim(pair.Key,pair.Value);
            e.Pulled.Clear();
            foreach(var a in plans.Reverse().Where(a=>a.Self==e.Boss && a.IsAttackAction &&
                a.TargetSelectType==ETargetSelect.Enemy_Single && a.BattleSkillData?.Id!=StrikeProfiles.ExecutionId).Take(e.ReleaseCount))
            {
                e.Pulled[a]=a.Targets.FirstOrDefault();
                Aim(a,e.Guide);
            }
            int next=0;
            foreach(var a in plans.Where(a=>a.Self==e.Lucio && a.IsAttackAction &&
                a.TargetSelectType==ETargetSelect.Enemy_Single && a.BattleSkillData?.Id!=LucioGuard.CounterSkill))
            {
                int slot=next++;
                BattleRole focus=slot<e.ReleaseCount?contributors[slot]:slot<count?e.Guide:null;
                if(focus==null || !CanTarget(e.Lucio,focus))
                    focus=InvestigatorTarget(e,e.Lucio,e.PlannedActions[a]);
                Aim(a,focus);
            }
        }
        private static BattleRole InvestigatorTarget(Encounter e,BattleRole owner,int slot)
        {
            var pool=BattleHelper.FightContent.Allies.FindAll(r=>!IsGuide(r) && CanTarget(owner,r));
            if(pool.Exists(IsInvestigator))pool.RemoveAll(r=>!IsInvestigator(r));
            return BalancedTarget(e,~slot,pool);
        }
#endif
    }
}
