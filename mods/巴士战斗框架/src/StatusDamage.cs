using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using Game;
using Game.SkillData;
using HarmonyLib;
using MOD;
using Modifier = DamageChangePercentData.DamageChangePercentElement;

namespace BusCombat
{
    internal static class StatusDamage
    {
        // 保留 Outgoing（百分数）与 Combine 的签名，旧版里恩 0.4.28 会在此接管自己的武器段。
        private struct DamageBonus { internal int Flat, Outgoing, Permille; }

        private static Modifier AttackUp(DamageStep step)
        {
            if (!step.IsOrdinaryAttack || !step.Extra.EnableChangeDamageValue ||
                step.Source.Data?.CauseDamageChangePercentData?.Records is not { Count: > 0 } records ||
                step.Source.GetBuff(BattleStatus.AttackUpId) is not { DisableBuff: false, CurLayer: > 0 } buff)
                return null;
            foreach (var record in records)
                if (record.SourceKey == buff.SourceKey && record.DamageChangeElement is
                    { ChangeByValue: false, FloorDamageValue: 0 } entry &&
                    entry.DamageTypes?.Contains(EDamageType.Ordinary) == true) return entry;
            return null;
        }

        private static int AdjustDamage(int damage, DamageAdditionalData extra, BattleRole source, BattleRole target,
            DamageData data, out Modifier merged)
        {
            merged = null;
            var fight = BattleHelper.FightContent;
            if (!BattleHelper.IsInBattle || BattleHelper.GameOptionIsBreak || fight == null ||
                fight.IsRestartBattleBreak || fight.IsGiveUpBattleBreak || damage <= 0 || target?.Data == null) return damage;

            var step = new DamageStep(source, target, data, extra);
            DamageBonus change = default;
            change.Flat = BattleStatus.Layers(source, BattleStatus.PowerUpId) - BattleStatus.Layers(source, BattleStatus.PowerDownId);
            if (extra?.IsWeaponDamage == true)
            {
                if (data.DB_Bonus != 0) change.Flat += BattleStatus.Layers(source, BattleStatus.StrongId) - BattleStatus.Layers(source, BattleStatus.WeakId);
                change.Flat += BattleStatus.Layers(source, BattleStatus.ShinId);
            }
            change.Outgoing = 10 * BattleStatus.Layers(target, BattleStatus.VulnerableId) + BattleStatus.Layers(target, BattleStatus.DefenceLevelDownId) -
                BattleStatus.Layers(target, BattleStatus.DefenceLevelId) - BattleStatus.Layers(source, BattleStatus.AttackLevelDownId);
            bool ordinaryWeapon = extra?.IsWeaponDamage == true && extra.MagicId == 0 &&
                extra.SourceType is (EDamageSourceType.BattleSkill or EDamageSourceType.Pursuit or EDamageSourceType.StrickBack) &&
                source != null && target.IsAlly != source.IsAlly && data.DamageType == EDamageType.Ordinary;
            if (ordinaryWeapon)
                change.Outgoing += BattleStatus.Layers(source, BattleStatus.AttackLevelId);

            merged = AttackUp(step);
            if (merged != null) change.Permille = (int)Math.Round(merged.Percent * 1000f);
            foreach (var profile in BusApi.Profiles)
            {
                if (profile.DamageBonus == null) continue;
                try
                {
                    var bonus = profile.DamageBonus(step);
                    change.Flat += bonus.Flat;
                    change.Permille += bonus.Permille;
                }
                catch (Exception ex) { BusPlugin.LogError("伤害加值 " + ex); }
            }
            step.BaseDamage = DamageStep.Base(damage, change.Flat);
            step.BonusPermille = change.Outgoing * 10 + change.Permille;
            damage = Combine(damage, change);
            foreach (var profile in BusApi.Profiles)
            {
                if (profile.BeforeReduction == null) continue;
                try { damage = Math.Max(0, profile.BeforeReduction(step, damage)); }
                catch (Exception ex) { BusPlugin.LogError("减伤前处理 " + ex); }
            }
            // 共享同一个护甲前入口，外部组仍保留其原乘区、向上取整和最终修正。
            for (int i = 1; i < StatusSet.All.Length && damage > 0; i++)
            {
                var set = StatusSet.All[i];
                try
                {
                    var bonus = set.Bonus(extra, source, target, data);
                    bonus.Flat -= BattleStatus.Layers(source, set.PowerDown);
                    if (!bonus.ExcludeAttackLevel && ordinaryWeapon)
                        bonus.Outgoing += BattleStatus.Layers(source, set.AttackLevel);
                    damage = set.BeforeArmor(CombineExternal(damage, bonus), extra);
                }
                catch (Exception ex) { BusPlugin.LogError("扩展状态伤害 " + ex); }
            }
            return damage;
        }

        private static int CombineExternal(int damage, StatusDamageBonus change)
        {
            if (change.Flat == 0 && change.Outgoing == 0 && change.Incoming == 0 && !change.Half) return damage;
            int divisor = change.Half ? 20000 : 10000;
            long value = Math.Max(0L, damage + (long)change.Flat) * (100L + change.Outgoing) * Math.Max(0, 100 - change.Incoming);
            return (int)Math.Min(int.MaxValue, (value + divisor - 1) / divisor);
        }

        private static int Combine(int damage, DamageBonus change) =>
            DamageStep.Calculate(damage, change.Flat, change.Outgoing * 10 + change.Permille);

#if DEP_CURRENT
        [HarmonyPatch]
        private static class DamageBeforeArmor
        {
            static MethodBase TargetMethod() => AccessTools.Method(AccessTools.Method(typeof(BattleHelper),
                nameof(BattleHelper.CalculationDamage)).GetCustomAttribute<System.Runtime.CompilerServices.AsyncStateMachineAttribute>().StateMachineType, "MoveNext");

            static List<Modifier> Unmerged(List<Modifier> entries, Modifier merged)
            {
                if (merged == null || entries == null) return entries;
                int index = entries.FindIndex(item => ReferenceEquals(item, merged));
                if (index < 0) return entries;
                var copy = new List<Modifier>(entries);
                copy.RemoveAt(index);
                return copy;
            }

            static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions, ILGenerator generator, MethodBase __originalMethod)
            {
                var code = instructions.ToList();
                Steadfast.PrepareDice(code, __originalMethod.DeclaringType);
                int armor = code.FindIndex(i => i.operand is MethodInfo { Name: "CalculateReducDamage" });
                int cause = code.FindIndex(i => i.operand is MethodInfo { Name: "GetDamageChangeElements" });
                if (armor < 0 || cause <= armor) throw new InvalidOperationException("共享状态：护甲或增伤入口已变更");
                var merged = generator.DeclareLocal(typeof(Modifier));
                foreach (var ins in code)
                {
                    if (ins == code[armor])
                    {
                        // 此处栈顶是原生 addData，调用结束后还原。只过滤本次已经合并的攻击强化。
                        yield return new CodeInstruction(OpCodes.Ldarg_0).MoveLabelsFrom(ins).MoveBlocksFrom(ins);
                        foreach (var name in new[]{"source","target","damageData"})
                        {
                            if (name != "source") yield return new CodeInstruction(OpCodes.Ldarg_0);
                            yield return new CodeInstruction(OpCodes.Ldfld, AccessTools.Field(__originalMethod.DeclaringType, name));
                        }
                        yield return new CodeInstruction(OpCodes.Ldloca, merged);
                        yield return new CodeInstruction(OpCodes.Call, AccessTools.Method(typeof(StatusDamage), nameof(AdjustDamage)));
                        yield return new CodeInstruction(OpCodes.Ldarg_0);
                        yield return new CodeInstruction(OpCodes.Ldfld, AccessTools.Field(__originalMethod.DeclaringType, "addData"));
                    }
                    yield return ins;
                    if (ins == code[cause])
                    {
                        yield return new CodeInstruction(OpCodes.Ldloc, merged);
                        yield return new CodeInstruction(OpCodes.Call, AccessTools.Method(typeof(DamageBeforeArmor), nameof(Unmerged)));
                    }
                }
            }
#else
        [HarmonyPatch(typeof(BattleHelper), nameof(BattleHelper.CalculationDamage))]
        private static class DamageBeforeArmor
        {
            private static readonly MethodInfo Adjust = AccessTools.Method(typeof(StatusDamage), nameof(AdjustDamage));

            private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> code, ILGenerator generator)
            {
                var c = code.ToList();
                int armor = c.FindIndex(i => i.operand is MethodInfo { Name: "CalculateReducDamage" });
                var cause = AccessTools.Field(typeof(RoleData), nameof(RoleData.CauseDamageChangePercentData));
                var taken = AccessTools.Field(typeof(RoleData), nameof(RoleData.BeDamageChangePercentData));
                var percent = AccessTools.Field(typeof(Modifier), nameof(Modifier.Percent));
                int start = c.FindIndex(i => i.LoadsField(cause));
                int end = c.FindIndex(i => i.LoadsField(taken));
                int native = start < 0 || end <= start ? -1 : Enumerable.Range(start, end - start).SingleOrDefault(i =>
                    c[i].LoadsField(percent) && c[i+1].opcode == OpCodes.Add && c[i+2].opcode == OpCodes.Mul);
                if (armor < 0 || native <= armor)
                    throw new InvalidOperationException("共享状态：未找到原版护甲前入口或攻击方倍率入口");

                // 记录只存在这次 CalculationDamage 的栈帧里。嵌套调用、复用 extra 都不会串段。
                var merged = generator.DeclareLocal(typeof(Modifier));
                var read = generator.DefineLabel();
                var add = generator.DefineLabel();
                for (int i = 0; i < c.Count; ++i)
                {
                    if (i == armor)
                    {
                        yield return new CodeInstruction(OpCodes.Ldarg_1).MoveLabelsFrom(c[i]).MoveBlocksFrom(c[i]);
                        yield return new CodeInstruction(OpCodes.Ldarg_2);
                        yield return new CodeInstruction(OpCodes.Ldarg_0);
                        yield return new CodeInstruction(OpCodes.Ldloca, merged);
                        yield return new CodeInstruction(OpCodes.Call, Adjust);
                        yield return new CodeInstruction(OpCodes.Ldarg_3);
                    }
                    if (i == native)
                    {
                        // 仅将同一条已合并记录的 Percent 视为 0，其他来源和目标减伤仍走原版。
                        yield return new CodeInstruction(OpCodes.Dup).MoveLabelsFrom(c[i]);
                        yield return new CodeInstruction(OpCodes.Ldloc, merged);
                        yield return new CodeInstruction(OpCodes.Bne_Un, read);
                        yield return new CodeInstruction(OpCodes.Pop);
                        yield return new CodeInstruction(OpCodes.Ldc_R4, 0f);
                        yield return new CodeInstruction(OpCodes.Br, add);
                        c[i].labels.Add(read);
                        c[i+1].labels.Add(add);
                    }
                    yield return c[i];
                }
            }
#endif
        }
    }
}
