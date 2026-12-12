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
    internal static class StatusDamage
    {
        private struct DamageBonus { internal int Flat, Outgoing; }

        private static int AdjustDamage(int damage, DamageAdditionalData extra, BattleRole source, BattleRole target,
            DamageData data)
        {
            var fight = BattleHelper.FightContent;
            if (!BattleHelper.IsInBattle || BattleHelper.GameOptionIsBreak || fight == null ||
                fight.IsRestartBattleBreak || fight.IsGiveUpBattleBreak || damage <= 0 || target?.Data == null) return damage;

            DamageBonus change = default;
            change.Flat -= BattleStatus.Layers(source, BattleStatus.PowerDownId);
            if (extra?.IsWeaponDamage == true && extra.MagicId == 0 &&
                extra.SourceType is (EDamageSourceType.BattleSkill or EDamageSourceType.Pursuit or EDamageSourceType.StrickBack) &&
                source != null && target.IsAlly != source.IsAlly && data.DamageType == EDamageType.Ordinary)
                change.Outgoing += BattleStatus.Layers(source, BattleStatus.AttackLevelId);

            damage = Combine(damage, change);
            return damage;
        }

        // 威力、攻击等级等同段合并，护甲前仅一次向上取整。
        private static int Combine(int damage, DamageBonus change)
        {
            long value = Math.Max(0L, damage + (long)change.Flat) * (100L + change.Outgoing);
            return (int)Math.Min(int.MaxValue, (value + 99) / 100);
        }

        [HarmonyPatch(typeof(BattleHelper), nameof(BattleHelper.CalculationDamage))]
        private static class DamageBeforeArmor
        {
            private static readonly MethodInfo Adjust = AccessTools.Method(typeof(StatusDamage), nameof(AdjustDamage));

            private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> code)
            {
                bool inserted = false;
                foreach (CodeInstruction instruction in code)
                {
                    if (!inserted && (instruction.opcode == OpCodes.Call || instruction.opcode == OpCodes.Callvirt) &&
                        instruction.operand is MethodInfo method && method.Name == "CalculateReducDamage")
                    {
                        var source = new CodeInstruction(OpCodes.Ldarg_1);
                        source.labels.AddRange(instruction.labels);
                        source.blocks.AddRange(instruction.blocks);
                        instruction.labels.Clear();
                        instruction.blocks.Clear();
                        yield return source;
                        yield return new CodeInstruction(OpCodes.Ldarg_2);
                        yield return new CodeInstruction(OpCodes.Ldarg_0);
                        yield return new CodeInstruction(OpCodes.Call, Adjust);
                        yield return new CodeInstruction(OpCodes.Ldarg_3);
                        inserted = true;
                    }
                    yield return instruction;
                }
                if (!inserted) BusPlugin.LogError("共享状态：未找到原版伤害计算的护甲前入口");
            }
        }

    }
}
