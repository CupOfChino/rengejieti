#if DEP_CURRENT
using System.Collections.Generic;
using Game;
using Game.SkillData;
using GamePlayEvent;
using MOD;

namespace CustomBattleBg.Status
{
    public static class StatusDice
    {
        public static List<DiceResultData> Current => BusCombat.StatusDice.Current;
        public static int Expand(int value, int layers) => BusCombat.StatusDice.Expand(value, layers);
    }
}
#else
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using Game;
using Game.SkillData;
using GamePlayEvent;
using HarmonyLib;
using MOD;
using UnityEngine;
namespace CustomBattleBg.Status
{
    public static class StatusDice
    {
        private static readonly AsyncLocal<List<DiceResultData>> CurrentDice = new();
        public static List<DiceResultData> Current => CurrentDice.Value;
        public static int Expand(int value, int layers) => CheckRange.Expand(value, layers);

        private static int Bonus(BattleRole role, EDiceValueType type, int id, bool clash)
        {
            int amount = (type is EDiceValueType.Skill or EDiceValueType.Unite) && id == (int)EExploreSkill.Combat
                ? BattleStatus.Layers(role, BattleStatus.AttackLevelId) / 3 : 0;
            if (clash) amount -= 5 * BattleStatus.Layers(role, BattleStatus.PowerDownId);
            return amount;
        }

        private static bool Opposed(DiceResultData dice, List<DiceResultData> rolls)
        {
            if (dice.IsSkillCompareDice)
                return rolls.Exists(other => other?.Role != null && other.Role != dice.Role && !other.IsNoRoll &&
                    other.CheckType != EDiceValueType.None);
            if (rolls.Count < 2) return false;
            var attack = rolls[0];
            var action = attack?.Role?.CurrentBehaviourData;
            if (attack == null || attack.IsNoRoll || action?.IsRunning != true ||
                !ReferenceEquals(action.RollDice, attack) || !(action.IsAttackAction || action.BattleSkillData?.Config?.NeedDamage == true)) return false;
            return rolls.Exists(other => other?.Role != null && !other.IsSkillCompareDice && !other.IsNoRoll &&
                other.CheckType == EDiceValueType.ExtraAttr && other.CheckId == (int)ERoleExtraAttribute.Dodge &&
                other.Role.IsAlly != attack.Role.IsAlly && action.Targets.Contains(other.Role) &&
                (ReferenceEquals(dice, attack) || ReferenceEquals(dice, other)));
        }

        private sealed class CheckRange
        {
            private int _base;
            private int _adjusted;

            internal CheckRange(int value) { _base = _adjusted = value; }

            internal int Apply(int value, int layers)
            {
                _base = Revert(value);
                _adjusted = Expand(_base, layers);
                return _adjusted;
            }

            internal int Revert(int value) => value == _adjusted ? _base : value;

            internal static int Expand(int value, int layers) =>
                value > 0 && (value < 100 || layers < 0) ? Math.Max(1, Math.Min(100, value + layers)) : value;
        }

        private static readonly ConditionalWeakTable<DiceResultData, CheckRange> BattleRanges =
            new ConditionalWeakTable<DiceResultData, CheckRange>();
        private static readonly ConditionalWeakTable<CheckDiceData, CheckRange> ExploreRanges =
            new ConditionalWeakTable<CheckDiceData, CheckRange>();
        [HarmonyPatch(typeof(BattleHelper), nameof(BattleHelper.UpdateDiceResultData))]
        private static class RollBattleRange
        {
            private static void Prefix(List<DiceResultData> __0, out List<DiceResultData> __state)
            {
                __state = CurrentDice.Value;
                CurrentDice.Value = __0;
                if (__0 == null) return;
                foreach (DiceResultData dice in __0)
                {
                    if (dice?.Role == null || dice.IsNoRoll || dice.CheckType == EDiceValueType.None) continue;
                    bool clash = StatusHooks.IsOpposed?.Invoke(dice, __0) ?? Opposed(dice, __0);
                    int bonus = Bonus(dice.Role, dice.CheckType, dice.CheckId, clash)
                        + (StatusHooks.BattleBonus?.Invoke(dice, __0, clash) ?? 0);
                    if (!BattleRanges.TryGetValue(dice, out CheckRange range))
                    {
                        if (bonus == 0) continue;
                        range = new CheckRange(dice.CheckValue);
                        BattleRanges.Add(dice, range);
                    }
                    dice.CheckValue = range.Apply(dice.CheckValue, bonus);
                }
            }

            private static void Finalizer(List<DiceResultData> __state) => CurrentDice.Value = __state;
        }

        [HarmonyPatch(typeof(DiceResultData), nameof(DiceResultData.ClearDiceResultList))]
        private static class ClearBattleRange
        {
            private static void Prefix(DiceResultData __instance)
            {
                if (!BattleRanges.TryGetValue(__instance, out CheckRange range)) return;
                __instance.CheckValue = range.Revert(__instance.CheckValue);
                BattleRanges.Remove(__instance);
            }
        }

        [HarmonyPatch(typeof(BattleDiceHelper), nameof(BattleDiceHelper.LimitCheckSkillValue))]
        private static class RollExploreRange
        {
            private static void Prefix(CheckDiceData __0)
            {
                if (__0 != null && ExploreRanges.TryGetValue(__0, out CheckRange range))
                {
                    __0.CheckValue = range.Revert(__0.CheckValue);
                    ExploreRanges.Remove(__0);
                }
            }

            private static void Postfix(CheckDiceData __0)
            {
                if (__0 == null || __0.RollType == EDiceValueType.None || (__0.UsShopConfig && __0.Source == null)) return;
                BattleRole role = __0.Source ?? BattleHelper.SceneHeroInfo;
                int layers = Bonus(role, __0.RollType, __0.RollId, __0.CheckDetailAddData?.IsSkillCompareCheck == true)
                    + (StatusHooks.ExploreBonus?.Invoke(role, __0) ?? 0);
                if (layers == 0) return;
                var range = new CheckRange(__0.CheckValue);
                __0.CheckValue = range.Apply(__0.CheckValue, layers);
                ExploreRanges.Add(__0, range);
            }
        }

    }
}
#endif
