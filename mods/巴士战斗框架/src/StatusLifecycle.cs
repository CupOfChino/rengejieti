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
    using static BattleStatus;
    internal static class StatusLifecycle
    {
        private static readonly List<EDamageType> OrdinaryDamage = new() { EDamageType.Ordinary };

        [HarmonyPatch(typeof(RoleData), nameof(RoleData.Speed), MethodType.Getter)]
        private static class Speed
        {
            [HarmonyPriority(Priority.Normal)]
            private static void Postfix(RoleData __instance, ref int __result)
            {
                foreach (var set in StatusSet.All) __result += 10 * Layers(__instance.Role, set.Haste);
            }
        }

        [HarmonyPatch(typeof(BuffData), nameof(BuffData.TriggerBuff))]
        private static class BindSpeed
        {
            private static void Postfix(BuffData __instance, BattleRole __0, EBuffTriggerType __1, ref Task __result)
            {
                if (__instance.Id == StatusSet.Find(__instance.Id)?.Bind && __0?.Data?.ExtraSpeed != null &&
                    __1 is EBuffTriggerType.Stable or EBuffTriggerType.LayerChanged or EBuffTriggerType.RoundStart)
                    __result = Sync(__result, __instance, __0);
            }

            private static async Task Sync(Task original, BuffData bind, BattleRole target)
            {
                await original;
                target.Data.ExtraSpeed.Remove(bind.SourceKey);
                if (bind.DisableBuff || bind.CurLayer <= 0 || !ReferenceEquals(target.GetBuff(bind.Id), bind)) return;
                int speed = target.Data.GetRoleExtraAttrValue(ERoleExtraAttribute.Speed);
                int cut = (int)Math.Min(Math.Max(0L, speed - 10L), bind.CurLayer * 10L);
                if (cut > 0) target.Data.ExtraSpeed.Add(bind.SourceKey, -cut);
            }
        }

        [HarmonyPatch(typeof(BuffData), nameof(BuffData.RemoveBuff))]
        private static class ClearSpeed
        {
            private static void Prefix(BuffData __instance, BattleRole __0)
            {
                if (__instance.Id == StatusSet.Find(__instance.Id)?.Bind) __0?.Data?.ExtraSpeed?.Remove(__instance.SourceKey);
                if (__instance.Id == SteadfastId) Steadfast.Forget(__instance);
            }
        }

        // 与自定义领域的守护一样，使用原生普通受伤百分比表和 SourceKey 撤销。
        [HarmonyPatch(typeof(BuffData), nameof(BuffData.TriggerBuff))]
        private static class ProtectionLayers
        {
            private static void Postfix(BuffData __instance, BattleRole __0, EBuffTriggerType __1, ref Task __result)
            {
                if ((__instance.Id == StatusSet.Find(__instance.Id)?.Protection || __instance.Id == AttackUpId) && (__1 is EBuffTriggerType.Stable or EBuffTriggerType.LayerChanged))
                    __result = Sync(__result, __instance, __0);
            }

            private static async Task Sync(Task original, BuffData buff, BattleRole role)
            {
                await original;
                if (buff.Id == AttackUpId)
                {
                    var outgoing = role?.Data?.CauseDamageChangePercentData;
                    if (outgoing == null) return;
                    outgoing.Remove(buff.SourceKey);
                    if (ReferenceEquals(role.GetBuff(AttackUpId), buff) && !buff.DisableBuff && buff.CurLayer > 0)
                        outgoing.Add(buff.SourceKey, false, buff.CurLayer / 10f, 0, 0, OrdinaryDamage);
                    return;
                }
                var modifiers = role?.Data?.BeDamageChangePercentData;
                if (modifiers == null) return;
                modifiers.Remove(buff.SourceKey);
                if (ReferenceEquals(role.GetBuff(buff.Id), buff) && !buff.DisableBuff && buff.CurLayer > 0)
                    modifiers.Add(buff.SourceKey, false, -Math.Min(10, buff.CurLayer) / 10f, 0, 0, OrdinaryDamage);
            }
        }

        [HarmonyPatch(typeof(BuffData), nameof(BuffData.RemoveBuff))]
        private static class ClearProtection
        {
            private static void Prefix(BuffData __instance, BattleRole __0)
            {
                if (__instance.Id == StatusSet.Find(__instance.Id)?.Protection) __0?.Data?.BeDamageChangePercentData?.Remove(__instance.SourceKey);
            }
        }

        [HarmonyPatch(typeof(BuffData), nameof(BuffData.RemoveBuff))]
        private static class RemoveDamageBonus
        {
            private static void Prefix(BuffData __instance, BattleRole __0)
            {
                if (__instance.Id == StatusSet.Find(__instance.Id)?.AttackUp)
                    __0?.Data?.CauseDamageChangePercentData?.Remove(__instance.SourceKey);
            }
        }


        [HarmonyPatch(typeof(BattleFightContent), nameof(BattleFightContent.UninstallOnRestart))]
        private static class Restart
        {
            private static void Prefix(BattleFightContent __instance)
            {
                Clear(__instance.Allies);
                Clear(__instance.CurWaveEnemies);
            }

            private static void Clear(IEnumerable<BattleRole> roles)
            {
                if (roles == null) return;
                foreach (var role in roles)
                {
                    if (role?.Data?.BuffList == null) continue;
                    foreach (var status in role.Data.BuffList)
                    {
                        if (status == null) continue;
                        if (status.Id == SteadfastId) Steadfast.Forget(status);
                        var set = StatusSet.Find(status.Id);
                        if (status.Id == set?.AttackUp) role.Data.CauseDamageChangePercentData?.Remove(status.SourceKey);
                        if (status.Id == set?.Protection) role.Data.BeDamageChangePercentData?.Remove(status.SourceKey);
                        if (status.Id == set?.Bind) role.Data.ExtraSpeed?.Remove(status.SourceKey);
                    }
                }
            }
        }

        private static readonly int[] Temporary = { SteadfastId, SupportDefenseId, ClashPowerUpId, ClashPowerDownId, WeakId, EnduranceId, DisarmId,
            StrongId, VulnerableId, ShinId, PowerUpId, DefenceLevelId, DefenceLevelDownId, AttackLevelDownId };
        [HarmonyPatch(typeof(BattleRole), nameof(BattleRole.TriggerBuffs), new[] { typeof(EBuffTriggerType), typeof(object[]) })]
        private static class Tick
        {
            private static void Postfix(BattleRole __instance, EBuffTriggerType __0, ref Task __result)
            {
                if (__0 == EBuffTriggerType.BeforeRoundStart && BattleHelper.IsInBattle && BattleStatus.Layers(__instance, KarmaId) >= 10)
                {
                    __result = Karma(__result, __instance);
                    return;
                }
                if (__0 != EBuffTriggerType.BattleEnd && (__0 != EBuffTriggerType.RoundEnd || !BattleHelper.IsInBattle)) return;
                if (__instance.Data?.BuffList?.Exists(b => b != null &&
                    (b.Id is ChargeId or RuptureId or KarmaId or SinkingId or StunnedId || StatusSet.Find(b.Id) != null || Array.IndexOf(Temporary, b.Id) >= 0)) == true)
                    __result = Expire(__result, __instance, __0 == EBuffTriggerType.BattleEnd);
            }

            private static async Task Karma(Task original, BattleRole role)
            {
                await original;
                int count = BattleStatus.Layers(role, KarmaId);
                await BattleStatus.Grant(role, role, DefenceLevelDownId, count / 10);
                await BattleStatus.Grant(role, role, VulnerableId, count / 20);
            }

            private static async Task Expire(Task original, BattleRole role, bool end)
            {
                await original;
                if (end)
                {
                    foreach (int id in new[] { ChargeId, RuptureId, KarmaId, SinkingId })
                        if (role.GetBuff(id) != null) await role.RemoveBuff(id, showChangeTip: false);
                }
                else
                {
                    if (role.GetBuff(ChargeId) is { DisableBuff:false, CurLayer:>0 } charge)
                    {
                        if (charge.CurLayer == 1) await role.RemoveBuff(ChargeId, showChangeTip:false);
                        else await charge.ChangeLayer(role, -1);
                    }
                }
                // 守护、迅捷及领域预设也有原生移除事件。只处理仍在角色身上的项。
                foreach (var set in StatusSet.All)
                {
                    if (end)
                    {
                        foreach (int id in set.Persistent)
                            if (role.GetBuff(id) != null) await role.RemoveBuff(id, showChangeTip: false);
                        await Tremor.ClearBurstStun(role, true, set);
                    }
                    else
                    {
                        await DecayBreath(role, set.Breath);
                        await Tremor.RoundEnd(role, set);
                    }
                    foreach (int id in set.Temporary)
                        if (role.GetBuff(id) != null) await role.RemoveBuff(id, showChangeTip: false);
                }
                foreach (int id in Temporary)
                    if (role.GetBuff(id) != null) await role.RemoveBuff(id, showChangeTip: false);
            }
        }

        internal static async Task DecayBreath(BattleRole role, int id = BattleStatus.BreathId)
        {
            BuffData breath = role.GetBuff(id);
            if (breath != null && breath.CurLayer > 0 && !breath.DisableBuff)
                await breath.ChangeLayer(role, -1);
        }

    }
}
