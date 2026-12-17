using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using Game;
using Game.SkillData;
using HarmonyLib;
using static ValennaBattle.LucioKit;

namespace ValennaBattle
{
    internal static class LucioActions
    {
        internal const int Palermo = 885301;
        internal const int Deer = 885304;
        private static readonly ConditionalWeakTable<BattleActiveBehaviorData, BattleRole> PrimaryTargets =
            new ConditionalWeakTable<BattleActiveBehaviorData, BattleRole>();
        private static readonly AsyncLocal<BattleRole> Pursuing = new AsyncLocal<BattleRole>();

        private static bool MayHunt(BattleActiveBehaviorData action) =>
            action?.BattleSkillData?.Id == Deer && Has(action.Self, HuntTrait) && BattleHelper.IsInBattle &&
            !action.Self.HaveRoleTag(ERoleTag.BeCharmed);

        internal static bool CanTarget(BattleRole owner, BattleRole role, int skillId) =>
            LucioBattle.IsPresent(role) && role.IsAlly != owner.IsAlly && role.CheckCanBeSelectedAsTarget(owner) &&
            role.Data.ImmuneSkillsData?.Skills.Contains(skillId) != true;

        private static BattleRole ChoosePrimary(BattleRole owner, IEnumerable<BattleRole> candidates)
        {
            BattleRole primary = null;
            foreach (var role in candidates)
                if (LucioBattle.Layers(role, DuelStatus(owner)) == 5 && CanTarget(owner, role, Deer) &&
                    (primary == null || role.PositionInBattle < primary.PositionInBattle)) primary = role;
            return primary;
        }

        internal static BattleRole ReadyTarget(BattleFightContent fight, BattleRole owner) =>
            LucioBattle.IsPresent(owner) && !ValennaBossBattle.DeerResting(fight, owner) && Has(owner, HuntTrait) && !owner.HaveRoleTag(ERoleTag.BeCharmed)
                ? ChoosePrimary(owner, owner.IsAlly ? (IEnumerable<BattleRole>)fight.CurWaveEnemies : fight.Allies) : null;

        internal static BattleRole TakePrimary(BattleActiveBehaviorData action)
        {
            PrimaryTargets.TryGetValue(action, out var primary);
            PrimaryTargets.Remove(action);
            return primary;
        }

        private static void Prioritize(List<BattleRole> targets, BattleRole primary)
        {
            if (targets.Remove(primary)) targets.Insert(0, primary);
        }

        [HarmonyPatch(typeof(UIBattlePanel), nameof(UIBattlePanel.ShowTargetSelectMenu))]
        private static class DeerMenu
        {
            private static void Prefix(BattleSkillData __7, bool ____selectItem, ref ETargetSelect __3,
                ref List<BattleRole> __4, out BattleActiveBehaviorData __state)
            {
                __state = null;
                BattleRole actor = BattleHelper.BattleHeroInfo;
                BattleActiveBehaviorData action = actor?.CurrentBehaviourData;
                if (____selectItem || !MayHunt(action) || !ReferenceEquals(action.BattleSkillData, __7) || __4 == null)
                    return;

                PrimaryTargets.Remove(action);
                if (ValennaBossBattle.DeerResting(BattleHelper.FightContent, actor)) return;
                var candidates = __4.Where(role => CanTarget(actor, role, Deer)).Distinct().ToList();
                BattleRole primary = ChoosePrimary(actor, candidates);
                if (primary == null) return;
                PrimaryTargets.Add(action, primary);
                __3 = ETargetSelect.Enemy_All;
                __4 = candidates;
                __state = action;
            }

            private static void Postfix(BattleActiveBehaviorData __state, ref Task __result)
            {
                if (__state != null) __result = ReorderAfterSelection(__result, __state);
            }

            private static async Task ReorderAfterSelection(Task original, BattleActiveBehaviorData action)
            {
                await original;
                if (action.BattleSkillData?.Id == Deer && PrimaryTargets.TryGetValue(action, out BattleRole primary))
#if DEP_CURRENT
            {
                var targets = action.Targets;
                Prioritize(targets, primary);
                ValennaRuntime.ReplaceTargets(action, targets);
            }
#else
                    Prioritize(action.Targets, primary);
#endif
            }
        }

#if DEP_CURRENT
        [HarmonyPatch(typeof(BattleActiveBehaviorData), nameof(BattleActiveBehaviorData.Run),
            new[] { typeof(System.Action<BattleActiveBehaviorData>) })]
#else
        [HarmonyPatch(typeof(BattleActiveBehaviorData), nameof(BattleActiveBehaviorData.Run))]
#endif
        private static class DeerExecution
        {
            private static void Prefix(BattleActiveBehaviorData __instance) => RefreshDeerTargets(__instance);
        }

        internal static void RefreshDeerTargets(BattleActiveBehaviorData action)
        {
            if (!MayHunt(action)) return;
            var fight = BattleHelper.FightContent;
            BattleRole owner = action.Self;
            IEnumerable<BattleRole> side = owner.IsAlly ? fight.CurWaveEnemies.Cast<BattleRole>() : fight.Allies;
            var candidates = side.Where(role => CanTarget(owner, role, Deer)).ToList();
            PrimaryTargets.TryGetValue(action, out BattleRole selected);
            BattleRole primary = null;
            if (!ValennaBossBattle.DeerResting(fight, owner))
                primary = candidates.Contains(selected) && LucioBattle.Layers(selected, DuelStatus(owner)) >= 5
                    ? selected : ChoosePrimary(owner, candidates);
            PrimaryTargets.Remove(action);
            if (primary != null)
            {
                PrimaryTargets.Add(action, primary);
                action.TargetSelectType = ETargetSelect.Enemy_All;
#if DEP_CURRENT
                Prioritize(candidates, primary);
                ValennaRuntime.ReplaceTargets(action, candidates);
#else
                action.Targets.Clear();
                action.Targets.AddRange(candidates);
                Prioritize(action.Targets, primary);
#endif
            }
            else if (action.TargetSelectType == ETargetSelect.Enemy_All)
            {
                // 原来的满层目标失效且全场没有替补时，回到本次点选可用的单体目标。
                BattleRole fallback = action.Targets.Find(candidates.Contains);
                action.TargetSelectType = ETargetSelect.Enemy_Single;
#if DEP_CURRENT
                action.TargetsKey.Clear();
                if (fallback != null) action.TargetsKey.Add(fallback.Key);
#else
                action.Targets.Clear();
                if (fallback != null) action.Targets.Add(fallback);
#endif
            }
        }

        internal static async Task FollowUp(BattleRole actor, BattleRole target, System.Action confirm)
        {
            if (!CanTarget(actor, target, Palermo)) return;
#if DEP_CURRENT
            var skill = new BattleSkillData { Id = Palermo, RoleKey = actor.Key };
            skill.Reload(actor.Key);
#else
            var skill = new BattleSkillData { Id = Palermo, Role = actor };
            skill.Reload(actor);
#endif
            if (skill.Config == null) return;

            BattleActiveBehaviorData previous = actor.CurrentBehaviourData;
            var follow = new BattleActiveBehaviorData
            {
#if DEP_CURRENT
                Key = actor.Key, ActionType = EBattleActionType.Attack, TargetSelectType = ETargetSelect.Enemy_Single
#else
                Self = actor, ActionType = EBattleActionType.Attack, TargetSelectType = ETargetSelect.Enemy_Single
#endif
            };
#if DEP_CURRENT
            follow.RollDice.Key = actor.Key;
#else
            follow.RollDice.Role = actor;
#endif
            BattleRole oldPursuer = Pursuing.Value;
            actor.CurrentBehaviourData = follow;
            Pursuing.Value = actor;
            try
            {
#if DEP_CURRENT
                await ValennaRuntime.Equip(follow, skill);
#else
                await follow.EquipSkill(skill);
#endif
                if (!BattleHelper.IsInBattle || !CanTarget(actor, target, Palermo)) return;
#if DEP_CURRENT
                follow.TargetsKey.Add(target.Key);
#else
                follow.Targets.Add(target);
#endif
                confirm();
                await follow.Run();
            }
            finally
            {
                Pursuing.Value = oldPursuer;
                if (ReferenceEquals(actor.CurrentBehaviourData, follow))
                    actor.CurrentBehaviourData = previous;
            }
        }

        [HarmonyPatch(typeof(HUDElement), nameof(HUDElement.CloseSkillIcon))]
        private static class KeepPlannedActionIcon
        {
            private static bool Prefix(HUDElement __instance, ref Task __result)
            {
                if (Pursuing.Value?.Model?.Hud != __instance) return true;
                __result = Task.CompletedTask;
                return false;
            }
        }
    }
}
