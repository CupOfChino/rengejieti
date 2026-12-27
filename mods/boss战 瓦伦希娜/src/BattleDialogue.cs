using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using Game;
using HarmonyLib;
using MOD;

namespace ValennaBattle
{
    internal static class BattleDialogue
    {
        private sealed class RoleEvents
        {
            internal bool RecoveredSpoken, HeartPending, GuideHeart, GuideLoss;
            internal int ClashAt = -1, StaggerAt = -1;
            internal int LastReadyCheck = -1;
            internal int RecoverAt = -1;
        }

        private static readonly ConditionalWeakTable<BattleFightContent, ConditionalWeakTable<BattleRole, RoleEvents>>
            Battles = new();

        private static RoleEvents Events(BattleFightContent fight, BattleRole role) =>
            Battles.GetOrCreateValue(fight).GetValue(role, _ => new RoleEvents());

        internal static void GuideClash(BattleRole actor, BattleRole other)
        {
            var guide = ValennaBossBattle.IsGuide(actor) ? actor : other;
            var fight = BattleHelper.FightContent;
            if (!ValennaBossBattle.IsGuide(guide) || !ValennaBossEncounter.IsLucio(guide == actor ? other : actor) ||
                !StrikeSequence.CanContinueBattle(fight)) return;
            var events = Events(fight, guide);
            if (events.ClashAt != fight.Round && ValennaEventAudio.GuideLine("guideClash", guide))
                events.ClashAt = fight.Round;
        }

        internal static void GuideRound(BattleFightContent fight, BattleRole guide)
        {
            if (!StrikeSequence.CanContinueBattle(fight) || !ValennaBossBattle.IsGuide(guide)) return;
            var events = Events(fight, guide);
            if (!events.GuideHeart && guide.GetBuff(VergiliusRules.Heart) != null)
                events.GuideHeart = ValennaEventAudio.GuideLine("guideHeart", guide);
            else if (!events.GuideLoss && fight.AllAllies.Any(a => a != null && a != guide && a.IsDeath &&
                !a.IsSummonRole && !a.IsNPCSummonRole && (ValennaBossBattle.IsInvestigator(a) ||
                a.Data is PartnerRoleData || a.Data?.RoleType == ERoleType.Partner)))
                events.GuideLoss = ValennaEventAudio.GuideLine("guideLoss", guide);
        }

        private static bool IsValencina(BattleRole role) => role != null &&
            (ValennaPlugin.IsValennaPartner(role) || ValennaBossEncounter.IsBoss(role));

        private static BattleRole Teacher(BattleFightContent fight, BattleRole lucio)
        {
            if (!StrikeSequence.CanContinueBattle(fight) || lucio == null) return null;
            IEnumerable<BattleRole> side = lucio.IsAlly ? fight.Allies : fight.CurWaveEnemies.Cast<BattleRole>();
            return side.FirstOrDefault(role => role.IsAlly == lucio.IsAlly && IsValencina(role) && LucioBattle.IsPresent(role));
        }

        // 复仇随阵营，只由下一轮仍在场的一名师傅接手。
        private static readonly ConditionalWeakTable<BattleFightContent, Dictionary<bool, (int Round, BattleRole Killer)>>
            FallenBySide = new();

        internal static void Clear(BattleFightContent fight)
        {
            Battles.Remove(fight);
            FallenBySide.Remove(fight);
        }

        [HarmonyPatch(typeof(BattleRole), nameof(BattleRole.TriggerBuffs), new[] { typeof(EBuffTriggerType), typeof(object[]) })]
        private static class DeerReadyAtRoundStart
        {
            private static void Postfix(BattleRole __instance, EBuffTriggerType __0, ref Task __result)
            {
                var fight = BattleHelper.FightContent;
                if (__0 == EBuffTriggerType.BeforeRoundStart && LucioShows.IsFighter(__instance) &&
                    fight?.CurrentPhase is EFightPhase.LookStage or EFightPhase.PreprepareStage)
                    __result = Check(__result, fight, __instance);
            }

            private static async Task Check(Task original, BattleFightContent fight, BattleRole lucio)
            {
                await original;
                if (!StrikeSequence.CanContinueBattle(fight) || !ReferenceEquals(fight, BattleHelper.FightContent)) return;
                var events = Events(fight, lucio);
                if (events.LastReadyCheck == fight.Round) return;
                events.LastReadyCheck = fight.Round;
                if (LucioActions.ReadyTarget(fight, lucio) != null) ValennaEventAudio.Announce("deerReady", null, lucio);
            }
        }

        [HarmonyPatch(typeof(BuffData), nameof(BuffData.RemoveBuff))]
        private static class StaggerRemoved
        {
            private static void Prefix(BuffData __instance, BattleRole __0, out bool __state) =>
                __state = __instance.Id == StrikeProfiles.StunnedId && IsValencina(__0) &&
                    ReferenceEquals(__0.GetBuff(StrikeProfiles.StunnedId), __instance);

            private static void Postfix(BattleRole __0, bool __state)
            {
                var fight = BattleHelper.FightContent;
                if (!__state || !StrikeSequence.CanContinueBattle(fight) || __0.GetBuff(StrikeProfiles.StunnedId) != null) return;
                var events = Events(fight, __0);
                if (!events.RecoveredSpoken) events.RecoverAt = fight.Round + 1;
            }
        }

#if DEP_CURRENT
        [HarmonyPatch(typeof(BuffData), nameof(BuffData.AddBuff),
            new[] { typeof(Game.BattleRole), typeof(Game.BattleRole), typeof(bool), typeof(object[]), typeof(DyncBuffAttrData), typeof(bool), typeof(System.Action<BuffData, int>) })]
#else
        [HarmonyPatch(typeof(BuffData), nameof(BuffData.AddBuff))]
#endif
        private static class HeartGained
        {
            private static void Postfix(BuffData __instance, BattleRole __0, ref Task __result)
            {
                var fight = BattleHelper.FightContent;
                if (__instance.Id is 101 or 108 && ValennaBossEncounter.IsBoss(__0) &&
                    StrikeSequence.CanContinueBattle(fight))
                    __result = AfterStagger(__result, fight, __0, __instance);
                if (__instance.Id == ValennaPlugin.HeartPreviewId && IsValencina(__0) &&
                    StrikeSequence.CanContinueBattle(fight)) Events(fight, __0).HeartPending = true;
            }

            private static async Task AfterStagger(Task prior, BattleFightContent fight, BattleRole boss, BuffData buff)
            {
                await prior;
                if (fight != BattleHelper.FightContent || !StrikeSequence.CanContinueBattle(fight) ||
                    !ReferenceEquals(boss.GetBuff(buff.Id), buff) || buff.DisableBuff ||
                    fight.Allies.Find(ValennaBossBattle.IsGuide) is not BattleRole guide) return;
                var events = Events(fight, guide);
                if (events.StaggerAt != fight.Round && ValennaEventAudio.GuideLine("guideStagger", guide))
                    events.StaggerAt = fight.Round;
            }
        }

        internal static async Task BeforeRound(BattleRole teacher)
        {
            var fight = BattleHelper.FightContent;
            if (!IsValencina(teacher) || !StrikeSequence.CanContinueBattle(fight) || !LucioBattle.IsPresent(teacher)) return;
            var events = Events(fight, teacher);
            if (FallenBySide.TryGetValue(fight, out var pending) &&
                pending.TryGetValue(teacher.IsAlly, out var loss) && loss.Round <= fight.Round)
            {
                BattleRole killer = loss.Killer;
                pending.Remove(teacher.IsAlly);
                ValennaEventAudio.Announce("lucioFallen", teacher);
                await ValennaHunt.Avenge(teacher, killer);
            }
            if (events.RecoverAt >= 0 && events.RecoverAt <= fight.Round)
            {
                events.RecoverAt = -1;
                if (teacher.GetBuff(StrikeProfiles.StunnedId) == null)
                    events.RecoveredSpoken = ValennaEventAudio.Announce("staggerRecovered", teacher);
            }
            if (events.HeartPending)
            {
                events.HeartPending = false;
                if (teacher.GetBuff(ValennaPlugin.HeartPreviewId) != null)
                    ValennaEventAudio.Announce("heartGained", teacher);
            }
        }

        // 发动死亡判定的是原生生命值变更。保留当次扣血来源，直接致死且无来源时按后备目标处理。
        private static readonly AsyncLocal<(BattleRole Victim, BattleRole Source)> LifeChange = new();

#if DEP_CURRENT
        [HarmonyPatch(typeof(RoleData), nameof(RoleData.ChangeAttr), new[] { typeof(bool), typeof(List<ChangeAttrData>),
            typeof(string), typeof(bool), typeof(bool), typeof(BattleRole),
                typeof(bool), typeof(Game.BattleSettlementContext), typeof(System.Action<ChangeInfoData>) })]
#else
        [HarmonyPatch(typeof(RoleData), nameof(RoleData.ChangeAttr), new[] { typeof(bool), typeof(List<ChangeAttrData>),
            typeof(string), typeof(bool), typeof(bool), typeof(BattleRole) })]
#endif
        private static class LifeChangeSource
        {
            private static void Prefix(RoleData __instance, List<ChangeAttrData> __1, BattleRole __5,
                out (BattleRole Victim, BattleRole Source) __state)
            {
                __state = LifeChange.Value;
                var role = __instance.Role;
                if (LucioShows.IsPartner(role) && __1?.Exists(attr => attr?.RoleExAttr?.Type ==
                    ERoleExtraAttribute.CurrentHp) == true)
                    LifeChange.Value = (role, __5);
            }
            private static void Finalizer((BattleRole Victim, BattleRole Source) __state) => LifeChange.Value = __state;
        }

        [HarmonyPatch(typeof(BattleRole), nameof(BattleRole.SetLiftState))]
        private static class Fallen
        {
            private static void Prefix(BattleRole __instance, ELifeState __0, out bool __state) =>
                __state = __0 == ELifeState.Death && LucioShows.IsPartner(__instance) && !__instance.IsDeath;

            private static void Postfix(BattleRole __instance, bool __state, ref Task __result)
            {
                var fight = BattleHelper.FightContent;
                if (!__state || !StrikeSequence.CanContinueBattle(fight)) return;
                var source = LifeChange.Value;
                var fightEvents = Battles.GetOrCreateValue(fight);
                __result = After(__result, fight, fightEvents, __instance, source.Victim == __instance ? source.Source : null, fight.Round);
            }

            private static async Task After(Task original, BattleFightContent fight,
                ConditionalWeakTable<BattleRole, RoleEvents> fightEvents, BattleRole victim, BattleRole killer, int round)
            {
                await original;
                if (!victim.IsDeath || !ReferenceEquals(fight, BattleHelper.FightContent) ||
                    !Battles.TryGetValue(fight, out var current) || !ReferenceEquals(current, fightEvents)) return;
                BattleRole teacher = Teacher(fight, victim);
                if (teacher == null) return;
                FallenBySide.GetOrCreateValue(fight)[teacher.IsAlly] = (round + 1, killer);
            }
        }

        [HarmonyPatch(typeof(BattleRole), nameof(BattleRole.SetDamage))]
        private static class HeavyHit
        {
            [HarmonyPriority(Priority.Last)]
            private static void Prefix(BattleRole __instance, uint __0, RoleHitData __3, bool __runOriginal,
                out BattleRole __state)
            {
                __state = null;
                if (!__runOriginal || __0 == 0 || !LucioShows.IsPartner(__instance) || __instance.IsDeath ||
                    __3?.Attacker == null || __3.Attacker == __instance || __3.AddData?.SourceType is not
                    (EDamageSourceType.BattleSkill or EDamageSourceType.Pursuit or EDamageSourceType.StrickBack)) return;
                int max = __instance.Data.GetRoleExtraAttrMaxValue(ERoleExtraAttribute.CurrentHp);
                long damage = __0;
                var floor = __instance.Data.HpBottomLimit;
                if (floor != null && !string.IsNullOrEmpty(floor.SourceKey) && floor.BottomValue > 0)
                    damage = Math.Min(damage, Math.Max(0,
                        __instance.Data.GetRoleExtraAttrValue(ERoleExtraAttribute.CurrentHp) - floor.BottomValue));
                if (max > 0 && 3L * damage > max) __state = Teacher(BattleHelper.FightContent, __instance);
            }

            private static void Postfix(BattleRole __instance, bool __runOriginal, BattleRole __state, ref Task __result)
            {
                if (__runOriginal && __state != null)
                    __result = After(__result, BattleHelper.FightContent, __instance, __state);
            }

            private static async Task After(Task original, BattleFightContent fight, BattleRole lucio, BattleRole teacher)
            {
                await original;
                if (!ReferenceEquals(fight, BattleHelper.FightContent) || !StrikeSequence.CanContinueBattle(fight) ||
                    !LucioBattle.IsPresent(lucio) || !LucioBattle.IsPresent(teacher)) return;
                ValennaEventAudio.Announce("lucioHurt", teacher, lucio);
            }
        }
    }
}
