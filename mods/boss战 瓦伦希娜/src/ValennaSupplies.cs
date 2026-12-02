using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Game;
using HarmonyLib;
using MOD;

namespace ValennaBattle
{
    internal static class ValennaSupplies
    {
        private const string LegacyDrunkExpiryKey = "valenna_drunk_until";

        [HarmonyPatch(typeof(UIItemManagementPanel), "_GetCanUseItemsInBattle")]
        private static class EquippedCigars
        {
            private static void Postfix(UIItemManagementPanel __instance, List<MOD_Dynamic_Item> __result)
            {
                RoleData data = __instance.CurSelectRole?.Data;
                if (data?.Equips == null || __result == null) return;
                // 战斗道具列表默认只显示背包，让已经穿戴的雪茄也可直接使用。
                foreach (var cigar in data.Equips)
                    if (ValennaKit.IsCigar(cigar) && cigar.GetCharge(data) > 0 && cigar.CheckCanUseInBattle() &&
                        !__result.Contains(cigar)) __result.Add(cigar);
            }
        }

        [HarmonyPatch(typeof(Item_RoleAttrOption), nameof(Item_RoleAttrOption.Run))]
        private static class VodkaHeal
        {
            private static bool Prefix(Item_RoleAttrOption __instance, MOD_Dynamic_Item __0, BattleRole __1,
                BattleRole __2, MOD_Dynamic_Item __3, ref Task __result)
            {
                if (__instance.SourceKey != StrikeProfiles.VodkaFullHealOption) return true;
                const ERoleExtraAttribute health = ERoleExtraAttribute.CurrentHp;
                RoleData target = __2?.Data;
                int missing = target == null ? 0 :
                    target.GetRoleExtraAttrMaxValue(health) - target.GetRoleExtraAttrValue(health);
                // 用实际缺血值重建本次原生治疗选项，保留原版治疗事件与跳字。
                __result = missing <= 0 ? Task.CompletedTask : new Item_RoleAttrOption
                {
                    Datas = { new ChangeAttrData(health, missing.ToString()) }
                }.Run(__0, __1, __2, __3);
                return false;
            }
        }

        [HarmonyPatch(typeof(BuffData), nameof(BuffData.TriggerRoundStartEffectOnRoundChangeInMap))]
        private static class DrunkExploreRounds
        {
            private static bool Prefix(BuffData __instance, ref Task __result)
            {
                if (__instance.Id != StrikeProfiles.DrunkId || !BattleHelper.IsInBattle) return true;
                __result = Task.CompletedTask;
                return false;
            }

            private static void Postfix(BuffData __instance, ref Task __result)
            {
                if (__instance.Id == StrikeProfiles.DrunkId && !BattleHelper.IsInBattle)
                    __result = CheckDuration(__result, __instance);
            }

            private static async Task CheckDuration(Task original, BuffData drunk)
            {
                await original;
                // 探索回合使用原生的次数记录，由这里补做回合结束时的到期检查。
                if (ReferenceEquals(drunk.TargetRole?.GetBuff(StrikeProfiles.DrunkId), drunk))
                    await drunk.CheckBuffRound();
            }
        }

        [HarmonyPatch(typeof(BuffData), nameof(BuffData.TriggerBuff))]
        private static class MigrateDrunkDuration
        {
            private static void Prefix(BuffData __instance, EBuffTriggerType __1)
            {
                if (__1 != EBuffTriggerType.RoundStart || __instance.Id != StrikeProfiles.DrunkId) return;
                if (__instance.BuffRecords.RemoveAll(record => record?.Key == LegacyDrunkExpiryKey) > 0)
                    __instance.EffectRounds = 0;
            }
        }

        [HarmonyPatch(typeof(BattleHelper), nameof(BattleHelper.GetDiceChangeDetailList))]
        private static class DrunkPenalty
        {
            private static void Postfix(BattleRole __0, EDiceValueType __1, int __2, List<CheckDetailData> __result)
            {
                if (__result == null || __0?.Data?.BuffList == null ||
                    __0.Data.CheckDisablePunishDice(__1, __2)) return;
                BuffData drunk = __0.GetBuff(StrikeProfiles.DrunkId);
                if (drunk == null || drunk.DisableBuff) return;
                __result.Add(new CheckDetailData
                {
                    SourceType = ESourceType.Buff,
                    BuffData = drunk,
                    Id = StrikeProfiles.DrunkId,
                    ChangeValue = -1
                });
            }
        }
    }
}
