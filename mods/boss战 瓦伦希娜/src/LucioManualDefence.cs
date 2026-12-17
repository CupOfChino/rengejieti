using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using Game;
using GamePlayEvent;
using HarmonyLib;
using MOD;

namespace ValennaBattle
{
    internal static class LucioManualDefence
    {
        // 一次攻击可共用附加参数处理多个目标，也可先计算数段再依次播放。
        private static readonly ConditionalWeakTable<object, Dictionary<(BattleRole, DamageData), int>> Calculated = new();
        [ThreadStatic] private static RoleHitData _forwardedHit;

        internal static uint Reduce(uint damage, int combat)
        {
            int percent = Math.Min(50, Math.Max(0, combat) / 2);
            return (uint)(((ulong)damage * (uint)(100 - percent) + 99) / 100);
        }

        private static int BeforeDefences(int points, BattleRole target, DamageData damage, DamageAdditionalData extra)
            => LucioGuard.AfterManual(CalculateIncoming(points, target, damage, extra));

        private static uint ReduceIncoming(uint points, BattleRole target, out bool active)
        {
            bool hasBook = LucioBooks.HasManual(target);
            if (hasBook)
                points = Reduce(points, target.Data.GetSkillValue(EExploreSkill.Combat));
            uint support = (uint)LucioGuard.SupportLayers(target);
            active = hasBook || support > 0;
            return points - Math.Min(points, support);
        }

        private static int CalculateIncoming(int points, BattleRole target, DamageData damage, DamageAdditionalData extra)
        {
            if (points <= 0 && !LucioGuard.ReducesDamageDie) return points;
            uint reduced = ReduceIncoming((uint)Math.Max(0, points), target, out bool active);
            if (!active && !LucioGuard.ReducesDamageDie) return points;
            var counts = Calculated.GetOrCreateValue((object)extra ?? damage);
            var key = (target, damage);
            counts.TryGetValue(key, out int count);
            counts[key] = count + 1;
            return (int)reduced;
        }

        private static bool TakeCalculation(BattleRole target, DamageData damage, DamageAdditionalData extra)
        {
            object context = (object)extra ?? damage;
            if (context == null || !Calculated.TryGetValue(context, out var counts)) return false;
            var key = (target, damage);
            if (!counts.TryGetValue(key, out int count)) return false;
            if (count == 1) counts.Remove(key);
            else counts[key] = count - 1;
            return true;
        }

#if DEP_CURRENT
        [HarmonyPatch]
#else
        [HarmonyPatch(typeof(BattleHelper), nameof(BattleHelper.CalculationDamage))]
#endif
        private static class BeforeTargetModifiers
        {
#if DEP_CURRENT
            private static MethodBase TargetMethod() => ValennaRuntime.DamageStep();

            private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> original, MethodBase __originalMethod)
            {
                var code = new List<CodeInstruction>(original);
                var state = __originalMethod.DeclaringType;
                var target = AccessTools.Field(state, "target");
                var damage = AccessTools.Field(state, "damageData");
                var extra = AccessTools.Field(state, "addData");
                var preview = AccessTools.Field(state, "previewOnly");
                var adjust = AccessTools.Method(typeof(BeforeTargetModifiers), nameof(Adjust));
                int targetBonus = code.FindIndex(i => i.Calls(AccessTools.Method(typeof(RoleData), nameof(RoleData.GetAdditionalGetDamageValue))));
                int maxHp = code.FindIndex(i => i.Calls(AccessTools.Method(typeof(RoleData), nameof(RoleData.GetRoleExtraAttrMaxValue))));
                // 正式版合计伤害在状态机字段中。只处理加受击修正之前的值和独立的致命一击分支。
                if (target == null || damage == null || extra == null || preview == null ||
                    targetBonus < 0 || targetBonus + 5 >= code.Count || !code[targetBonus + 1].IsStloc() ||
                    code[targetBonus + 4].opcode != OpCodes.Ldfld || !code[targetBonus + 5].IsLdloc() ||
                    maxHp < 0 || maxHp + 2 >= code.Count || !code[maxHp + 1].LoadsConstant(1) ||
                    code[maxHp + 2].opcode != OpCodes.Add)
                    throw new InvalidOperationException("巴勒莫教材：无法定位正式版受击修正入口");
                for (int i = 0; i < code.Count; i++)
                {
                    yield return code[i];
                    if (i != targetBonus + 4 && i != maxHp + 2) continue;
                    foreach (var field in new[] { target, damage, extra, preview })
                    {
                        yield return new CodeInstruction(OpCodes.Ldarg_0);
                        yield return new CodeInstruction(OpCodes.Ldfld, field);
                    }
                    yield return new CodeInstruction(OpCodes.Call, adjust);
                }
            }

            private static int Adjust(int points, BattleRole target, DamageData damage, DamageAdditionalData extra, bool preview)
            {
                if (!preview) return BeforeDefences(points, target, damage, extra);
                // 预览不能登记实际命中，否则下一次直接伤害会被当作已经减免。
                return LucioGuard.AfterManual((int)ReduceIncoming((uint)Math.Max(0, points), target, out _));
            }
#else
            private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> original)
            {
                var code = new List<CodeInstruction>(original);
                var adjust = AccessTools.Method(typeof(LucioManualDefence), nameof(BeforeDefences));
                // 普通分支：装入攻击方合计数值，尚未加受击方修正。致命一击单独用 HP 上限 + 1。
                int targetBonus = code.FindIndex(i => i.Calls(AccessTools.Method(typeof(RoleData), nameof(RoleData.GetAdditionalGetDamageValue))));
                int maxHp = code.FindIndex(i => i.Calls(AccessTools.Method(typeof(RoleData), nameof(RoleData.GetRoleExtraAttrMaxValue))));
                if (targetBonus < 0 || targetBonus + 3 >= code.Count || !code[targetBonus + 1].IsStloc() ||
                    !code[targetBonus + 2].IsLdloc() || !code[targetBonus + 3].IsLdloc() ||
                    maxHp < 0 || maxHp + 2 >= code.Count || !code[maxHp + 1].LoadsConstant(1) || code[maxHp + 2].opcode != OpCodes.Add)
                    throw new InvalidOperationException("巴勒莫教材：无法定位原版基础伤害与受击修正之间的入口");
                for (int i = 0; i < code.Count; i++)
                {
                    yield return code[i];
                    if (i != targetBonus + 2 && i != maxHp + 2) continue;
                    yield return new CodeInstruction(OpCodes.Ldarg_2);
                    yield return new CodeInstruction(OpCodes.Ldarg_0);
                    yield return new CodeInstruction(OpCodes.Ldarg_3);
                    yield return new CodeInstruction(OpCodes.Call, adjust);
                }
            }
#endif
        }

        [HarmonyPatch(typeof(BattleRole), nameof(BattleRole.OnHit))]
        private static class RawHit
        {
            [HarmonyPriority(Priority.Last)]
            private static void Prefix(BattleRole __instance, BattleRole __0, ref int __1, DamageData __2, DamageAdditionalData __3)
            {
                if (!TakeCalculation(__instance, __2, __3) && __1 > 0)
                    __1 = Math.Max(0, (int)ReduceIncoming((uint)__1, __instance, out _) -
                        LucioGuard.RawSupportReduction(__0, __instance, __3));
            }
        }

        // OnHit 已按实际承伤者处理。只跳过它向 SetDamage 转交的那一击，嵌套效果仍独立结算。
#if DEP_CURRENT
        private static Task ForwardHit(BattleRole target, uint damage, bool playAnim, bool showTip, RoleHitData hit, BattleSettlementContext context)
#else
        private static Task ForwardHit(BattleRole target, uint damage, bool playAnim, bool showTip, RoleHitData hit)
#endif
        {
            var previous = _forwardedHit;
            _forwardedHit = hit;
#if DEP_CURRENT
            try { return target.SetDamage(damage, playAnim, showTip, hit, context); }
#else
            try { return target.SetDamage(damage, playAnim, showTip, hit); }
#endif
            finally { _forwardedHit = previous; }
        }

        [HarmonyPatch]
        private static class ForwardCalculatedHit
        {
            private static MethodBase TargetMethod() => AccessTools.Method(
#if DEP_CURRENT
                AccessTools.Method(typeof(BattleRole), "OnHitCore")
#else
                AccessTools.Method(typeof(BattleRole), nameof(BattleRole.OnHit))
#endif
                    .GetCustomAttribute<AsyncStateMachineAttribute>().StateMachineType, nameof(IAsyncStateMachine.MoveNext));

            private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> code) =>
                code.MethodReplacer(AccessTools.Method(typeof(BattleRole), nameof(BattleRole.SetDamage)),
                    AccessTools.Method(typeof(LucioManualDefence), nameof(ForwardHit)));
        }

        [HarmonyPatch(typeof(BattleRole), nameof(BattleRole.SetDamage))]
        private static class DirectDamage
        {
            [HarmonyPriority(Priority.First)]
            private static void Prefix(BattleRole __instance, ref uint __0, RoleHitData __3)
            {
                if (__3 != null && (ReferenceEquals(__3, _forwardedHit) ||
                    TakeCalculation(__instance, __3.DamageData, __3.AddData))) return;
                if (__0 == 0) return;
                uint reduced = ReduceIncoming(__0, __instance, out _);
                if (reduced == __0) return;
                __0 = reduced;
                if (__3 != null) __3.Damage = (int)Math.Min(__0, int.MaxValue);
            }
        }
    }
}
