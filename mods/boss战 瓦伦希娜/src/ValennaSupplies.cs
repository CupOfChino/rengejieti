using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Game;
using Game.SkillData;
using HarmonyLib;
using MOD;

namespace ValennaBattle
{
    internal static class ValennaSupplies
    {
        private const string LegacyDrunkExpiryKey = "valenna_drunk_until";
        private const string DamagePenaltyKey = "ttrpg.valenna-battle.outgoing-damage";
        private static readonly List<EDamageType> DamageTypes = new()
            { EDamageType.Ordinary, EDamageType.Explosion, EDamageType.Magic };

        private static bool IsVodka(MOD_Dynamic_Item item) =>
            ValennaKit.IsItem(item, StrikeProfiles.VodkaId) || ValennaKit.IsItem(item, ValennaBossEncounter.Vodka);

        private static bool ReducesOutgoingDamage(MOD_Dynamic_Item item) =>
            IsVodka(item) || ValennaKit.IsItem(item, LucioBooks.TextbookId);

        [HarmonyPatch(typeof(UIItemManagementPanel), "_GetCanUseItemsInBattle")]
        private static class EquippedSupplies
        {
            private static void Postfix(UIItemManagementPanel __instance, List<MOD_Dynamic_Item> __result)
            {
                RoleData data = __instance.CurSelectRole?.Data;
                if (data?.Equips == null || __result == null) return;
                // 战斗道具列表默认只显示背包，穿戴在身上的补给也可直接使用。
                foreach (var item in data.Equips)
                    if ((ValennaKit.IsCigar(item) || ReducesOutgoingDamage(item)) && item.GetCharge(data) > 0 &&
                        item.CheckCanUseInBattle() && !__result.Contains(item)) __result.Add(item);
            }
        }

#if DEP_CURRENT
        [HarmonyPatch]
#else
        [HarmonyPatch(typeof(BattleHelper), nameof(BattleHelper.CalculationDamage))]
#endif
        private static class OutgoingDamage
        {
#if DEP_CURRENT
            private static System.Reflection.MethodBase TargetMethod() => ValennaRuntime.DamageStep();

            private static void Prefix(BattleRole ___source, out DamageChangePercentData __state)
            {
                BattleRole __1 = ___source;
#else
            private static void Prefix(BattleRole __1, out DamageChangePercentData __state)
            {
#endif
                __state = null;
                var damage = __1?.Data?.CauseDamageChangePercentData;
                if (damage == null || damage.Records.Exists(record => record.SourceKey == DamagePenaltyKey)) return;

                var equips = __1.Data.Equips;
                if (equips == null) return;
                int penalties = equips.Exists(IsVodka) ? 1 : 0;
                if (equips.Exists(item => ValennaKit.IsItem(item, LucioBooks.TextbookId))) penalties++;
                if (penalties == 0) return;

                // 原版先用 float 算 1 + 倍率再向上取整，向下邻近的 -90% 避免 10 点伤害被进到 2。
                damage.Add(DamagePenaltyKey, false, -0.90000004f * penalties, 0, 0, DamageTypes);
                __state = damage;
            }

            private static void Finalizer(DamageChangePercentData __state) => __state?.Remove(DamagePenaltyKey);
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

#if DEP_CURRENT
        [HarmonyPatch(typeof(BattleHelper), nameof(BattleHelper.GetDiceChangeDetailList),
            new[] { typeof(Game.BattleRole), typeof(EDiceValueType), typeof(int), typeof(DiceVariableData), typeof(MOD.CheckDetailAdditionalData) })]
#else
        [HarmonyPatch(typeof(BattleHelper), nameof(BattleHelper.GetDiceChangeDetailList))]
#endif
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
