using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;
using Game;
using Game.SkillData;
using HarmonyLib;
using MOD;

namespace BusCombat
{
    internal static class Steadfast
    {
        // 按这一次获得的状态实例计数。层数始终为 1，治疗不抵消，重复授予不刷新进度。
        private sealed class Wounds { internal int Loss, ReportedRate; }
        private static readonly ConditionalWeakTable<BuffData, Wounds> Progress = new();
        internal static void Forget(BuffData buff) => Progress.Remove(buff);

        private static BuffData Active(BattleRole role)
        {
            if (!BattleHelper.IsInBattle || role?.Data?.BuffList == null) return null;
            var buff = role.GetBuff(BattleStatus.SteadfastId);
            return buff is { DisableBuff: false, CurLayer: > 0 } ? buff : null;
        }

        // 保留正伤害的下限，沿用接待战的向上取整。原本为零的伤害仍为零。
        internal static uint Reduce(uint damage, int loss) =>
            (uint)(((ulong)damage * (loss >= 20 ? 1u : 3u) + 4u) / 5u);

        private static void Report(BattleRole role, string detail) =>
            UnityEngine.Debug.Log($"[BusSteadfast] 第 {BattleHelper.FightContent?.Round} 轮 {role.Data.ConfigId} 坚守{detail}");

        internal static void ReportGrant(BattleRole role) =>
            Report(role, Active(role) != null ? "已生效" : "授予后未查到有效状态");

        private static void TakeDamage(BattleRole target, ref uint damage, RoleHitData hit)
        {
            if (damage == 0 || Active(target) is not { } buff) return;
            var value = Progress.GetValue(buff, _ => new Wounds());
            uint before = damage;
            damage = Reduce(before, value.Loss);
            if (hit != null) hit.Damage = (int)Math.Min((uint)int.MaxValue, damage);
            // 仅在每个减伤档第一次结算时记录。这里的伤害还未经过屏障和生命下限。
            int rate = value.Loss >= 20 ? 80 : 40;
            if (value.ReportedRate == rate) return;
            value.ReportedRate = rate;
            Report(target, $"减伤 {rate}% 屏障前 {before}→{damage}，已累计损失 {value.Loss}");
        }

        private static void Record(BattleRole target, int actual)
        {
            if (actual <= 0 || Active(target) is not { } buff) return;
            var value = Progress.GetValue(buff, _ => new Wounds());
            value.Loss += Math.Min(actual, 40 - value.Loss);
        }

        private static bool Halve(BattleRole source, BattleRole target) =>
            source != null && target != null && source.IsAlly != target.IsAlly &&
            Active(target) is { } buff && Progress.TryGetValue(buff, out var value) && value.Loss >= 40;

        internal static int LimitSides(BattleRole source, BattleRole target, int sides) =>
            sides > 1 && Halve(source, target) ? sides / 2 : sides;

        // DB 可能是攻击者共用的对象。只替换本次掷骰的输入，保留固定值、变量加值和负骰。
        internal static DiceValueData ForTarget(DiceValueData dice, BattleRole source, BattleRole target,
            DamageAdditionalData extra)
        {
            if (dice?.Dices == null || dice.Dices.Count == 0 ||
                extra?.SourceType is EDamageSourceType.Buff or EDamageSourceType.DamageAttrInteraction ||
                !Halve(source, target)) return dice;
            List<DiceData> changed = null;
            for (int i = 0; i < dice.Dices.Count; i++)
            {
                var die = dice.Dices[i];
                if (die == null || die.IsNegativeValue || die.CustomValue <= 1) continue;
                changed ??= new List<DiceData>(dice.Dices);
                changed[i] = new DiceData { Count = die.Count, CustomValue = die.CustomValue / 2, SourceKey = die.SourceKey };
            }
            return changed == null ? dice : new DiceValueData
            {
                StrValue = dice.StrValue, Dices = changed, AddValue = dice.AddValue, AddVariableValue = dice.AddVariableValue
            };
        }

#if DEP_CURRENT
        // 在呼吸法暴击之后、两个角色的护盾和锁血之前处理一次。涵盖没有 hitData 的固定伤害。
        [HarmonyPatch(typeof(BattleRole), nameof(BattleRole.SetDamage))]
        private static class Incoming
        {
            [HarmonyPriority(Priority.Low)]
            static void Prefix(BattleRole __instance, ref uint __0, RoleHitData __3) =>
                TakeDamage(__instance, ref __0, __3);
        }

        // SetDamageCore 在护盾和生命下限结算后只通知一次，生命消耗、治疗和飘字不经过此入口。
        [HarmonyPatch(typeof(BattleRuntimeRuleDispatcher), nameof(BattleRuntimeRuleDispatcher.NotifyActualHpDamage))]
        private static class ActualDamage
        {
            static void Prefix(BattleRole __1, int __2) => Record(__1, __2);
        }

        // 与 DamageBeforeArmor 共用同一个转换。保留 GetDiceResult 本身供角色补丁定位。
        internal static void PrepareDice(List<CodeInstruction> code, Type state)
        {
            var source = AccessTools.Field(state, "source");
            var target = AccessTools.Field(state, "target");
            var extra = AccessTools.Field(state, "addData");
            if (source?.FieldType != typeof(BattleRole) || target?.FieldType != typeof(BattleRole) ||
                extra?.FieldType != typeof(DamageAdditionalData)) throw new InvalidOperationException("坚守：伤害来源或目标字段变更");
            int rolls = 0, bonus = 0, minimum = 0;
            for (int i = code.Count - 1; i >= 0; i--)
            {
                if (code[i].operand is not MethodInfo method) continue;
                int flags;
                if (method.DeclaringType == typeof(BattleHelper) && method.Name == nameof(BattleHelper.GetDiceResult))
                { flags = 2; rolls++; }
                else if (method.DeclaringType == typeof(DiceValueData) && method.Name == nameof(DiceValueData.GetValue))
                { flags = 1; bonus++; }
                else if (method.DeclaringType == typeof(DiceValueData) && method.Name == nameof(DiceValueData.GetMinValue))
                { flags = 0; minimum++; }
                else continue;
                // 栈上先是 DiceValueData，其后才是强制最大/最小值参数。插在参数加载前。
                int at = i;
                for (int j = 0; j < flags; j++)
                {
                    var arg = code[--at];
                    if (arg.opcode == OpCodes.Ldc_I4_0 || arg.opcode == OpCodes.Ldc_I4_1) continue;
                    if (arg.opcode != OpCodes.Ldfld || arg.operand is not FieldInfo f || f.FieldType != typeof(bool) ||
                        code[--at].opcode != OpCodes.Ldarg_0) throw new InvalidOperationException("坚守：伤害骰参数结构变更");
                }
                code.InsertRange(at, new[] {
                    new CodeInstruction(OpCodes.Ldarg_0).MoveLabelsFrom(code[at]).MoveBlocksFrom(code[at]),
                    new CodeInstruction(OpCodes.Ldfld, source),
                    new CodeInstruction(OpCodes.Ldarg_0), new CodeInstruction(OpCodes.Ldfld, target),
                    new CodeInstruction(OpCodes.Ldarg_0), new CodeInstruction(OpCodes.Ldfld, extra),
                    new CodeInstruction(OpCodes.Call, AccessTools.Method(typeof(Steadfast), nameof(ForTarget)))
                });
                i = at;
            }
            if (rolls != 4 || bonus != 2 || minimum != 2)
                throw new InvalidOperationException($"坚守：伤害骰入口变更 {rolls}/{bonus}/{minimum}");
        }
#endif
    }
}
