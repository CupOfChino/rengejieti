using System;
using System.Threading.Tasks;
using Game;
using GamePlayEvent;
using HarmonyLib;

namespace ValennaBattle
{
    internal static class AcceleratedFuture
    {
        private static bool HasTrait(BattleRole role) =>
            role?.Data != null && role.GetTraitData(StrikeProfiles.AcceleratedFutureTraitId)?.Config != null;

        internal static int StatusId(BattleRole role) => ValennaEyeEquipment.UsesImperfectEye(role)
            ? StrikeProfiles.MomentaryForesightId : StrikeProfiles.AcceleratedFutureId;

        internal static bool EyeReady(BattleRole role) =>
            ValennaEyeEquipment.HasEquippedEye(role) && !ValennaPrescience.IsOverheated(role);

        internal static Task Clear(BattleRole role)
        {
            int id = StatusId(role);
            return role?.Data?.BuffList != null && role.GetBuff(id) != null
                ? role.RemoveBuff(id, showChangeTip: false) : Task.CompletedTask;
        }

        internal static async Task Grant(BattleRole role, bool startedWithEyeReady, bool opposed = false)
        {
            if (!startedWithEyeReady || !StrikeSequence.CanHit(role)) return;
            int id = StatusId(role);
            if (id == StrikeProfiles.MomentaryForesightId ? !opposed :
                !HasTrait(role) || !ValennaEyeEquipment.IsWorn(role)) return;

            BuffData future = role.GetBuff(id);
            if (future == null)
                await role.AddBuff(role, id, showChangeTip: false);
            else if (future.CurLayer < StrikeProfiles.AcceleratedFutureMax)
                await future.ChangeLayer(role, 1);
        }

        internal static AttackUse BeginAttack(BattleActiveBehaviorData action)
        {
            if (!action.IsAttackAction || action.BattleSkillData?.Id == StrikeProfiles.RabbitId ||
                action.Self?.Data?.BuffList == null) return null;

            int id = StatusId(action.Self);
            BuffData future = action.Self.GetBuff(id);
            return future != null || id == StrikeProfiles.MomentaryForesightId || HasTrait(action.Self)
                ? new AttackUse(StackCount(future)) : null;
        }

        private static int StackCount(BuffData future) => future == null || future.DisableBuff ? 0 :
            Math.Max(0, Math.Min(future.CurLayer, StrikeProfiles.AcceleratedFutureMax));

        internal static int RangeBonus(BattleRole role, bool clashOnly = false) => role?.Data?.BuffList == null ? 0 :
            StackCount(role.GetBuff(StatusId(role))) *
                (clashOnly ? StrikeProfiles.ForesightClashRangePerStack : StrikeProfiles.ForesightRangePerStack);

        internal static int RewardDice(BattleRole role, bool magic)
        {
            if (!BattleHelper.IsInBattle || magic || role?.Data?.BuffList == null) return 0;
            return StackCount(role.GetBuff(StatusId(role))) == StrikeProfiles.AcceleratedFutureMax ? 1 : 0;
        }

        private static int StatBonus(RoleData role, EExploreSkill skill)
        {
            if (skill is not (EExploreSkill.Combat or EExploreSkill.Motion) || role?.BuffList == null) return 0;
            int id = StatusId(role.Role);
            BuffData future = role.BuffList.Find(buff => buff?.Id == id);
            int tendon = LucioBattle.Layers(role.Role, LucioKit.TendonBuff);
            int tendonPenalty = skill == EExploreSkill.Motion ? 5 * tendon : tendon > 0 ? 10 : 0;
            return StackCount(future) - tendonPenalty;
        }

        private static int WithStatBonus(RoleData role, EExploreSkill skill, int value, int bonus)
        {
            int max = role.GetSkillMaxValue(skill);
            int adjusted = bonus < 0 ? Math.Max(role.GetSkillMinValue(skill), value + bonus) : value + bonus;
            return max > 0 ? Math.Min(max, adjusted) : adjusted;
        }

        internal sealed class AttackUse
        {
            private int _perMille;
            private int _remainder;

            internal AttackUse(int stacks) => _perMille = StrikeProfiles.AcceleratedFutureDamagePerMille * stacks;

            internal int Boost(int damage)
            {
                if (damage <= 0) return damage;

                // 同一招式累计小数，避免把每个 1 点伤害段都向上取整为 2 点。
                long scaled = (long)damage * _perMille + _remainder;
                _remainder = (int)(scaled % 1000);
                return (int)Math.Min(int.MaxValue, damage + scaled / 1000);
            }

            internal void LoseOpposition()
            {
                _perMille = 0;
                _remainder = 0;
            }
        }

        [HarmonyPatch(typeof(RoleData), nameof(RoleData.GetSkillValue), new[] { typeof(EExploreSkill) })]
        private static class SkillBonus
        {
            private static void Postfix(RoleData __instance, EExploreSkill __0, ref int __result)
            {
                int bonus = StatBonus(__instance, __0);
                if (bonus != 0) __result = WithStatBonus(__instance, __0, __result, bonus);
            }
        }

#if DEP_CURRENT
        [HarmonyPatch(typeof(BattleHelper), nameof(BattleHelper.GetFinalCheckDetailBaseValue),
            new[] { typeof(Game.BattleRole), typeof(EDiceValueType), typeof(int), typeof(VariableData<int>), typeof(int), typeof(float) })]
#else
        [HarmonyPatch(typeof(BattleHelper), nameof(BattleHelper.GetFinalCheckDetailBaseValue))]
#endif
        private static class SkillDetailBonus
        {
            private static void Postfix(BattleRole __0, EDiceValueType __1, int __2, VariableData<int> __3,
                int __4, float __5, ref int __result)
            {
                if (__4 > 0 || __3 == null) return;
                if (__1 == EDiceValueType.ExtraAttr && __2 == (int)ERoleExtraAttribute.Dodge)
                {
                    if (LucioBattle.Layers(__0?.Data?.Role, LucioKit.TendonBuff) > 0)
                        __result = (int)(__0.Data.Dodge * __5);
                    return;
                }
                if (__1 is not (EDiceValueType.Skill or EDiceValueType.Unite)) return;
                var skill = (EExploreSkill)__2;
                int bonus = StatBonus(__0?.Data, skill);
                if (bonus == 0) return;
                // 幸运攻击重算底值和检定说明直接从变量数据读取，未经过 GetSkillValue。
                int baseValue = BattleHelper.CalculateCheckDetailBaseValue(
                    BattleHelper.GetSourceDetailValueDatas(__0, __3), __3);
                __result = (int)(WithStatBonus(__0.Data, skill, baseValue, bonus) * __5);
            }
        }
    }
}
