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
                if (LucioBattle.Layers(role, DuelBuff) == 5 && CanTarget(owner, role, Deer) &&
                    (primary == null || role.PositionInBattle < primary.PositionInBattle)) primary = role;
            return primary;
        }

        internal static BattleRole ReadyTarget(BattleFightContent fight, BattleRole owner) =>
            LucioBattle.IsPresent(owner) && Has(owner, HuntTrait) && !owner.HaveRoleTag(ERoleTag.BeCharmed)
                ? ChoosePrimary(owner, fight.CurWaveEnemies) : null;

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
                    Prioritize(action.Targets, primary);
            }
        }

        [HarmonyPatch(typeof(BattleActiveBehaviorData), nameof(BattleActiveBehaviorData.Run))]
        private static class DeerExecution
        {
            private static void Prefix(BattleActiveBehaviorData __instance)
            {
                if (!MayHunt(__instance)) return;
                var fight = BattleHelper.FightContent;
                BattleRole owner = __instance.Self;
                IEnumerable<BattleRole> side = owner.IsAlly ? fight.CurWaveEnemies.Cast<BattleRole>() : fight.Allies;
                var candidates = side.Where(role => CanTarget(owner, role, Deer)).ToList();
                PrimaryTargets.TryGetValue(__instance, out BattleRole selected);
                BattleRole primary = candidates.Contains(selected) && LucioBattle.Layers(selected, DuelBuff) >= 5
                    ? selected : ChoosePrimary(owner, candidates);
                PrimaryTargets.Remove(__instance);
                if (primary != null)
                {
                    PrimaryTargets.Add(__instance, primary);
                    __instance.TargetSelectType = ETargetSelect.Enemy_All;
                    __instance.Targets.Clear();
                    __instance.Targets.AddRange(candidates);
                    Prioritize(__instance.Targets, primary);
                }
                else if (__instance.TargetSelectType == ETargetSelect.Enemy_All)
                {
                    // 原来的满层目标失效且全场没有替补时，回到本次点选可用的单体目标。
                    BattleRole fallback = __instance.Targets.Find(candidates.Contains);
                    __instance.TargetSelectType = ETargetSelect.Enemy_Single;
                    __instance.Targets.Clear();
                    if (fallback != null) __instance.Targets.Add(fallback);
                }
            }
        }

        internal static async Task FollowUp(BattleRole actor, BattleRole target, System.Action confirm)
        {
            if (!CanTarget(actor, target, Palermo)) return;
            var skill = new BattleSkillData { Id = Palermo, Role = actor };
            skill.Reload(actor);
            if (skill.Config == null) return;

            BattleActiveBehaviorData previous = actor.CurrentBehaviourData;
            var follow = new BattleActiveBehaviorData
            {
                Self = actor, ActionType = EBattleActionType.Attack, TargetSelectType = ETargetSelect.Enemy_Single
            };
            follow.RollDice.Role = actor;
            BattleRole oldPursuer = Pursuing.Value;
            actor.CurrentBehaviourData = follow;
            Pursuing.Value = actor;
            try
            {
                await follow.EquipSkill(skill);
                if (!BattleHelper.IsInBattle || !CanTarget(actor, target, Palermo)) return;
                follow.Targets.Add(target);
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
