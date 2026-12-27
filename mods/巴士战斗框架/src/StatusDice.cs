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
namespace BusCombat
{
    public static class StatusDice
    {
        private static readonly AsyncLocal<List<DiceResultData>> CurrentDice = new();
        public static List<DiceResultData> Current => CurrentDice.Value;
        public static int Expand(int value, int layers) => CheckRange.Expand(value, layers);

        private static int SharedBonus(BattleRole role, EDiceValueType type, int id, bool clash, StatusSet set)
        {
            int amount = (type is EDiceValueType.Skill or EDiceValueType.Unite) && id == (int)EExploreSkill.Combat
                ? BattleStatus.Layers(role, set.AttackLevel) / 3 : 0;
            if (clash) amount -= 5 * BattleStatus.Layers(role, set.PowerDown);
            return amount;
        }

        internal static int ClashBonus(BattleRole role) =>
            Bonus(role, EDiceValueType.Skill, (int)EExploreSkill.Combat, true);

        private static int Bonus(BattleRole role, EDiceValueType type, int id, bool clash)
        {
            int amount = SharedBonus(role, type, id, clash, StatusSet.Standard);
            if ((type is EDiceValueType.Skill or EDiceValueType.Unite) && id == (int)EExploreSkill.Combat)
                amount -= BattleStatus.Layers(role, BattleStatus.AttackLevelDownId) / 3;
            if (type == EDiceValueType.ExtraAttr && id == (int)ERoleExtraAttribute.Dodge)
                amount += BattleStatus.Layers(role, BattleStatus.DefenceLevelId) / 3 - BattleStatus.Layers(role, BattleStatus.DefenceLevelDownId) / 3;
            if (clash || (type == EDiceValueType.Attr && id == (int)EHeroAttribute.STR) ||
                ((type is EDiceValueType.Skill or EDiceValueType.Unite) && id == (int)EExploreSkill.Combat))
                amount += 5 * (BattleStatus.Layers(role, BattleStatus.StrongId) - BattleStatus.Layers(role, BattleStatus.WeakId));
            // 一颗骰同时满足闪避和技艺对抗也只加一次。普通进攻对闪避不属于技艺对抗。
            bool dodge = type == EDiceValueType.ExtraAttr && id == (int)ERoleExtraAttribute.Dodge;
            bool skillClash = clash && (Current == null || Current.Exists(d => d?.Role == role && d.IsSkillCompareDice &&
                !d.IsNoRoll && d.CheckType == type && d.CheckId == id));
            if (dodge || skillClash)
                amount += 5 * (BattleStatus.Layers(role, BattleStatus.EnduranceId) - BattleStatus.Layers(role, BattleStatus.DisarmId));
            if (clash) amount += 5 * (BattleStatus.Layers(role, BattleStatus.ClashPowerUpId) - BattleStatus.Layers(role, BattleStatus.ClashPowerDownId));
            if (clash) amount += 5 * BattleStatus.Layers(role, BattleStatus.PowerUpId);
            return amount;
        }

#if DEP_CURRENT
        [HarmonyPatch(typeof(BattleHelper), nameof(BattleHelper.GetDiceChangeDetailList), new[]{typeof(BattleRole),typeof(EDiceValueType),typeof(int),typeof(DiceVariableData),typeof(CheckDetailAdditionalData)})]
#else
        [HarmonyPatch(typeof(BattleHelper), nameof(BattleHelper.GetDiceChangeDetailList))]
#endif
        private static class Shin
        {
            static void Postfix(BattleRole __0, CheckDetailAdditionalData __4, List<CheckDetailData> __result)
            {
                int layers = BattleStatus.Layers(__0, BattleStatus.ShinId);
                if (layers <= 0 || __4?.IsSkillCompareCheck != true || __result == null) return;
                __result.Add(new CheckDetailData { SourceType = ESourceType.Buff, Id = BattleStatus.ShinId,
                    BuffData = __0.GetBuff(BattleStatus.ShinId), ChangeValue = layers });
            }
        }

        // 临时反击和援护技能有自己的行动，角色当前槽仍可能指向原来的待行动技艺。
        private static readonly AsyncLocal<BattleActiveBehaviorData> Rolling = new();
        [HarmonyPatch(typeof(BattleActiveBehaviorData), nameof(BattleActiveBehaviorData.DiceShowAndTriggerEffectProcess))]
        private static class ActiveRoll
        {
            private static void Prefix(BattleActiveBehaviorData __instance, out BattleActiveBehaviorData __state)
            {
                __state = Rolling.Value;
                Rolling.Value = __instance;
            }
            private static void Finalizer(BattleActiveBehaviorData __state) => Rolling.Value = __state;
        }

        private static bool Opposed(DiceResultData dice, List<DiceResultData> rolls)
        {
            if (dice.IsSkillCompareDice)
                return rolls.Exists(other => other?.Role != null && other.Role != dice.Role && !other.IsNoRoll &&
                    other.CheckType != EDiceValueType.None);
            if (rolls.Count < 2) return false;
            var attack = rolls[0];
            var action = Rolling.Value;
            if (action == null || !ReferenceEquals(action.RollDice, attack)) action = attack?.Role?.CurrentBehaviourData;
            if (attack == null || attack.IsNoRoll || action?.IsRunning != true ||
                !ReferenceEquals(action.RollDice, attack) || !(action.IsAttackAction || action.BattleSkillData?.Config?.NeedDamage == true)) return false;
            return rolls.Exists(other => other?.Role != null && !other.IsSkillCompareDice && !other.IsNoRoll &&
                other.CheckType == EDiceValueType.ExtraAttr && other.CheckId == (int)ERoleExtraAttribute.Dodge &&
                other.Role.IsAlly != attack.Role.IsAlly && action.Targets?.Contains(other.Role) == true &&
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
#if DEP_CURRENT
        [HarmonyPatch(typeof(BattleHelper), nameof(BattleHelper.UpdateDiceResultData), new[]{typeof(List<DiceResultData>),typeof(System.Func<DiceResultData,bool>),typeof(bool),typeof(bool),typeof(bool)})]
#else
        [HarmonyPatch(typeof(BattleHelper), nameof(BattleHelper.UpdateDiceResultData))]
#endif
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
                    bool clash = Opposed(dice, __0);
                    int bonus = Bonus(dice.Role, dice.CheckType, dice.CheckId, clash);
                    for (int i = 1; i < StatusSet.All.Length; i++)
                    {
                        var set = StatusSet.All[i];
                        bool opposed = set.Opposed(dice, __0, clash);
                        bonus += SharedBonus(dice.Role, dice.CheckType, dice.CheckId, opposed, set)
                            + set.BattleBonus(dice, __0, opposed);
                    }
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
                bool clash = __0.CheckDetailAddData?.IsSkillCompareCheck == true;
                int layers = Bonus(role, __0.RollType, __0.RollId, clash);
                for (int i = 1; i < StatusSet.All.Length; i++)
                {
                    var set = StatusSet.All[i];
                    layers += SharedBonus(role, __0.RollType, __0.RollId, clash, set) + set.ExploreBonus(role, __0);
                }
                if (layers == 0) return;
                var range = new CheckRange(__0.CheckValue);
                __0.CheckValue = range.Apply(__0.CheckValue, layers);
                ExploreRanges.Add(__0, range);
            }
        }

    }
}
