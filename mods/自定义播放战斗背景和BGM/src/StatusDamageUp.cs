using System;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using CustomBattleBg;
using Game;
using HarmonyLib;
using MOD;

namespace CustomBattleBg.Status
{
    internal static class StatusDamageUp
    {
        private static readonly ConditionalWeakTable<LocalizationKeyData, DamageTotal> Totals =
            new ConditionalWeakTable<LocalizationKeyData, DamageTotal>();
        private sealed class DamageTotal { internal int Percent; }
        private static readonly LocalizationKeyData TotalText =
            StatusText.Key("damageUp.total", "当前普通伤害加成：+{0}%。");

        internal static BuffTableData Create(int layers)
        {
            var profile = new DomainProfile
            {
                AllyTarget = 1,
                AllyEffectType = DomainEffectPreset.PhysicalDamageBonus,
                AllyEffectValue = layers
            };
            BuffTableData config = DomainBuffBuilder.Build(profile, DomainBuffBuilder.KindAlly, BattleStatus.DamageUpId);
            var definition = Singleton<ResManager>.Instance.BuffFactory.GetConfig(BattleStatus.DamageUpId);
            var rules = definition?.Des;
            if (!string.IsNullOrEmpty(rules?.InputText))
            {
                config.Name = definition.Name;
                config.Des = new LocalizationBuffKeyData { TarKey = rules.TargetKey, InputText = rules.InputText };
                Totals.Add(config.Des, new DamageTotal { Percent = layers * 10 });
            }
            return config;
        }

        [HarmonyPatch(typeof(LocalizationKeyData), nameof(LocalizationKeyData.GetValueByChinese))]
        private static class ShowDamageTotal
        {
            private static void Postfix(LocalizationKeyData __instance, ref string __result)
            {
                if (__instance.TarKey == "valenna.Buff.885153.Des" && Totals.TryGetValue(__instance, out var total))
                    __result += "\n" + string.Format(TotalText.GetValue(), total.Percent);
            }
        }

#if DEP_CURRENT
        // 正式版 Config 在第一次访问时按 Id 缓存。动态倍率和预告只替换本次实例。
        private static readonly AccessTools.FieldRef<BuffData, BuffTableData> CachedConfig =
            AccessTools.FieldRefAccess<BuffData, BuffTableData>("_config");

        internal static void SetConfig(BuffData buff, BuffTableData config) => CachedConfig(buff) = config;

        [HarmonyPatch(typeof(BuffData), nameof(BuffData.AddBuff), new[] {
            typeof(BattleRole), typeof(BattleRole), typeof(bool), typeof(object[]),
            typeof(DyncBuffAttrData), typeof(bool), typeof(Action<BuffData, int>) })]
#else
        [HarmonyPatch(typeof(BuffData), nameof(BuffData.AddBuff))]
#endif
        private static class InstallPreset
        {
            private static void Prefix(BuffData __instance)
            {
                if (__instance.Id == BattleStatus.DamageUpId)
#if DEP_CURRENT
                    SetConfig(__instance, Create(__instance.CurLayer));
#else
                    __instance.Config = Create(__instance.CurLayer);
#endif
            }
        }

#if DEP_CURRENT
        [HarmonyPatch(typeof(BuffData), nameof(BuffData.ChangeLayer), new[] {
            typeof(BattleRole), typeof(int), typeof(bool), typeof(bool),
            typeof(BattleSettlementContext), typeof(Action<BuffData, int>) })]
#else
        [HarmonyPatch(typeof(BuffData), nameof(BuffData.ChangeLayer))]
#endif
        private static class UpdateLayers
        {
            private static void Postfix(BuffData __instance, BattleRole __0, ref Task __result)
            {
                if (__instance.Id == BattleStatus.DamageUpId)
                    __result = RefreshAfter(__result, __instance, __0);
            }
        }

#if DEP_CURRENT
        [HarmonyPatch(typeof(BuffData), nameof(BuffData.Reload))]
        private static class RestorePreset
        {
            private static void Postfix(BuffData __instance, ref Task __result)
            {
                if (__instance.Id == BattleStatus.DamageUpId)
                    __result = RefreshAfter(__result, __instance, null);
            }
        }
#else
        [HarmonyPatch(typeof(BuffData), nameof(BuffData.Reload))]
        private static class RestorePreset
        {
            private static void Postfix(BuffData __instance, BattleRole __0, ref Task __result)
            {
                if (__instance.Id == BattleStatus.DamageUpId)
                    __result = RefreshAfter(__result, __instance, __0);
            }
        }
#endif

        private static async Task RefreshAfter(Task original, BuffData buff, BattleRole role)
        {
            await original;
#if DEP_CURRENT
            role = role ?? buff.TargetRole;
            if (role?.Data?.BuffList?.Contains(buff) != true) return;
            SetConfig(buff, Create(buff.CurLayer));
#else
            if (role?.Data?.BuffList?.Contains(buff) != true) return;
            buff.Config = Create(buff.CurLayer);
#endif
            // 同一来源先撤旧值，保留别的领域与装备来源；禁用时只更新描述，等待原生启用事件。
            foreach (var effect in buff.Config.Events)
                if (effect.EBuffTrigger == EBuffTriggerType.Stable)
                    foreach (var option in effect.Funcs)
                    {
                        await option.OnRemove(buff, role);
                        if (!buff.DisableBuff && buff.CurLayer > 0) await option.OnAction(buff, role);
                    }
        }
    }
}
