using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Game;
using BattleSkillEvent;
using Game.SkillData;
using GamePlayEvent;
using MOD;
using UnityEngine;

namespace BusCombat
{
    public static class SkillRules
    {
        public static bool Holds(EDiceResult defence, EDiceResult attack) =>
            defence.GetLevel() >= Math.Max(EDiceResult.Success.GetLevel(), attack.GetLevel());

        // 卢西奥援护用斗殴对斗殴，反击用斗殴对闪避。两者同级成功时均由守方获胜。
        public static async Task<(EDiceResult attack, EDiceResult defence)> RollOpposed(
            BattleRole attacker, BattleRole defender, bool dodge = true)
        {
            if (!BattleHelper.IsInBattle || BattleHelper.GameOptionIsBreak || !BattleStatus.CanHit(attacker) ||
                !BattleStatus.CanHit(defender) || attacker.IsAlly == defender.IsAlly) return (EDiceResult.None, EDiceResult.None);
            DiceResultData Combat(BattleRole actor) => new DiceResultData {
#if DEP_CURRENT
                Key = actor.Key, CheckType = EDiceValueType.Skill, CheckId = (int)EExploreSkill.Combat,
#else
                Role = actor, CheckType = EDiceValueType.Skill, CheckId = (int)EExploreSkill.Combat,
#endif
                OriginSkill = EExploreSkill.Combat, IsSkillCompareDice = true,
                CheckNameKey = EExploreSkill.Combat.GetLocalizationKeyData(),
                CheckValue = BattleHelper.GetDiceCheckValue(actor, EExploreSkill.Combat, isCompareDice:true)
            };
            var first = Combat(attacker);
            var second = !dodge ? Combat(defender) : new DiceResultData {
#if DEP_CURRENT
                Key = defender.Key, CheckType = EDiceValueType.ExtraAttr, CheckId = (int)ERoleExtraAttribute.Dodge,
#else
                Role = defender, CheckType = EDiceValueType.ExtraAttr, CheckId = (int)ERoleExtraAttribute.Dodge,
#endif
                OriginExtraAttr = ERoleExtraAttribute.Dodge, IsSkillCompareDice = true,
                CheckNameKey = ERoleExtraAttribute.Dodge.GetLocalizationKeyData(),
                CheckValue = BattleHelper.GetDiceCheckValue(defender, extraType:ERoleExtraAttribute.Dodge, isCompareDice:true)
            };
            try
            {
                await BattleHelper.UpdateDiceResultData(new List<DiceResultData> { first, second });
                if (attacker.Model != null && attacker.Model.Hud != null && PrefabSingleton<UIBattlePanel>.Instance != null)
                    await PrefabSingleton<UIBattlePanel>.Instance.PlayCompareDiceAnim(first, second, selfCompare:true);
                return (first.Result, second.Result);
            }
            finally
            {
                first.ClearDiceCount(); first.ClearDiceResultList();
                second.ClearDiceCount(); second.ClearDiceResultList();
            }
        }

        // 只有作者确认这次结果来自该目标赢下的对抗，才可突破失败分支。
        public static bool CanFollowThrough(EDiceResult result, bool lostOpposedRoll,
            bool targetSelectable, bool dodged = false) =>
            lostOpposedRoll && targetSelectable && !dodged &&
            (result == EDiceResult.Fail || result == EDiceResult.GreatFail);

        public static bool CanSupplement(bool hostile, bool ableToAct, bool nativeDodge,
            bool counterFirst, bool enabled) =>
            enabled && hostile && ableToAct && !nativeDodge && !counterFirst;

        // 使用游戏的闪避属性和判定链。是否显示骰子、特殊资源和奖励由作者决定。
        public static async Task<bool> RollDodge(BattleRole defender)
        {
            if (!BattleStatus.CanHit(defender) || defender.IsUnableAct || !BattleHelper.IsInBattle ||
                BattleHelper.GameOptionIsBreak) return false;
            var die = new DiceResultData
            {
#if DEP_CURRENT
                Key = defender.Key,
                CheckType = EDiceValueType.ExtraAttr,
#else
                Role = defender,
                CheckType = EDiceValueType.ExtraAttr,
#endif
                CheckId = (int)ERoleExtraAttribute.Dodge,
                OriginExtraAttr = ERoleExtraAttribute.Dodge,
                CheckNameKey = ERoleExtraAttribute.Dodge.GetLocalizationKeyData()
            };
            die.CheckValue = Mathf.Clamp(BattleHelper.GetFinalCheckValue(defender, die.CheckType, die.CheckId,
                new CheckDetailAdditionalData()), die.MinCheckValue, die.MaxCheckValue);
            if (die.CheckValue <= 0) return false;
            await BattleHelper.UpdateDiceResultData(new List<DiceResultData> { die });
            return die.Result.GetLevel() >= EDiceResult.Success.GetLevel();
        }
    }

    // 每次来袭对每个目标各建一份。伤害和命中附效须共同询问同一个实例。
    public sealed class DodgeWindow
    {
        private Task<bool> _decision;
        private bool _resolving;
        public Task<bool> TryEvade(BattleRole attacker, BattleRole defender, bool nativeDodge = false,
            bool counterFirst = false, Func<BattleRole, Task<bool>> roll = null)
        {
            if (_decision != null) return _decision;
            if (_resolving) throw new InvalidOperationException("闪避委托不能递归调用同一次闪避。");
            if (!BattleHelper.IsInBattle || BattleHelper.GameOptionIsBreak ||
                !BattleStatus.CanHit(attacker) || !BattleStatus.CanHit(defender) ||
                !SkillRules.CanSupplement(attacker.IsAlly != defender.IsAlly, !defender.IsUnableAct,
                    nativeDodge, counterFirst, true))
                return _decision = Task.FromResult(false);
            _resolving = true;
            try { return _decision = (roll ?? SkillRules.RollDodge)(defender); }
            finally { _resolving = false; }
        }
    }
}
