#if DEP_CURRENT
using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using Game;
using HarmonyLib;
using MOD;

namespace AttackTargetVisualizer
{
    // 正式版伤害计算会等待被动与事件，不能跨 await 暂时摘掉全角色的攻击加成。
    [HarmonyPatch(typeof(CoreHelper), nameof(CoreHelper.CalculationDamage))]
    internal static class Patch_CalculationDamage
    {
        private enum Mode { Ignore, Normal, DefenseOnly }

        private static bool Prefix(ref DamageData damageData, BattleRole source, BattleRole target,
            ref DamageAdditionalData addData, bool previewOnly, out Mode __state, ref Task<int> __result)
        {
            __state = Mode.Ignore;
            if (CoreHelper.IsInNetworkWorld || previewOnly) return true;
            if (SecretTraits.TryBlockMagicDamage(damageData, addData, target))
            {
                __result = Task.FromResult(0);
                return false;
            }

            JingJi.OnDamageCalculate(source, target, addData);
            __state = Mode.Normal;
            if (target == null || !JingJi.IsBaseDamageOnly(addData)) return true;

            // 仅替换本次结算的入参。其它攻击、嵌套伤害和目标侧护甲仍用游戏原值。
            damageData = (damageData ?? addData.Weapon.WeaponDamageData).Clone();
            damageData.Value = JingJi.RollWeaponBaseDamage(addData.Weapon).ToString();
            damageData.DB_Bonus = 0f;
            addData = JingJi.CloneAdditional(addData);
            addData.ExtraItemAddDamage = 0;
            addData.BonusDamage = null;
            addData.DamageRatio = 1f;
            addData.IsCritical = addData.MaxDamage = addData.MaxHpDamage = false;
            __state = Mode.DefenseOnly;
            return true;
        }

        private static void Postfix(DamageData damageData, BattleRole source, BattleRole target,
            DamageAdditionalData addData, Mode __state, ref Task<int> __result)
        {
            if (__state != Mode.Ignore)
                __result = Finish(__result, damageData, source, target, addData, __state);
        }

        private static async Task<int> Finish(Task<int> original, DamageData damage, BattleRole source,
            BattleRole target, DamageAdditionalData add, Mode mode)
        {
            int result = await original;
            try
            {
                if (mode == Mode.Normal)
                    SecretTraits.OnDamageCalculated(damage, source, target, add, ref result);
                SecretTraits.ApplyMoliDamageModifiers(damage, source, target, add, ref result);
            }
            catch (Exception e)
            {
                AttackTargetPlugin.LogError("伤害结算失败：" + e);
            }
            return result;
        }
    }

    [HarmonyPatch]
    internal static class Patch_JingJi_AttackerBonus
    {
        private static MethodBase TargetMethod()
        {
            var damage = AccessTools.Method(typeof(CoreHelper), nameof(CoreHelper.CalculationDamage));
            return AccessTools.Method(damage.GetCustomAttribute<AsyncStateMachineAttribute>().StateMachineType, "MoveNext");
        }

        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions, MethodBase original)
        {
            var add = AccessTools.Field(original.DeclaringType, "addData");
            var percent = AccessTools.Field(typeof(RoleData), nameof(RoleData.CauseDamageChangePercentData));
            var extra = AccessTools.Method(typeof(RoleData), nameof(RoleData.GetAdditionalDamageValue));
            var counts = (percent: 0, extra: 0);
            foreach (var code in instructions)
            {
                if (code.Calls(extra))
                {
                    code.opcode = OpCodes.Call;
                    code.operand = AccessTools.Method(typeof(Patch_JingJi_AttackerBonus), nameof(Extra));
                    counts.extra++;
                }
                else if (code.LoadsField(percent))
                {
                    // 两处读取分别是非空判断及实际取值，只拦攻击侧的字段。
                    code.opcode = OpCodes.Ldarg_0;
                    code.operand = null;
                    yield return code;
                    yield return new CodeInstruction(OpCodes.Ldfld, add);
                    yield return new CodeInstruction(OpCodes.Call,
                        AccessTools.Method(typeof(Patch_JingJi_AttackerBonus), nameof(Percent)));
                    counts.percent++;
                    continue;
                }
                yield return code;
            }
            if (counts.percent != 2 || counts.extra != 1)
                throw new InvalidOperationException("荆棘：攻击侧增伤入口已变化");
        }

        private static bool DefenseOnly(DamageAdditionalData add) =>
            !CoreHelper.IsInNetworkWorld && JingJi.IsBaseDamageOnly(add);

        private static DamageChangePercentData Percent(RoleData role, DamageAdditionalData add) =>
            DefenseOnly(add) ? null : role.CauseDamageChangePercentData;

        private static int Extra(RoleData role, BattleRole source, DamageData damage, DamageAdditionalData add) =>
            DefenseOnly(add) ? 0 : role.GetAdditionalDamageValue(source, damage, add);
    }

    // SetDamage 为外层结算包装。只在实际扣血调用上带入本次命中，防止影响同帧其它跳字。
    [HarmonyPatch]
    internal static class Patch_JingJi_DamageDisplay
    {
        private static readonly AsyncLocal<HUDElement> Hud = new AsyncLocal<HUDElement>();
        internal static HUDElement SplitDamageHud { get => Hud.Value; set => Hud.Value = value; }

        private static MethodBase TargetMethod()
        {
            var damage = AccessTools.Method(typeof(BattleRole), "SetDamageCore");
            return AccessTools.Method(damage.GetCustomAttribute<AsyncStateMachineAttribute>().StateMachineType, "MoveNext");
        }

        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions, MethodBase original)
        {
            var attr = AccessTools.Method(typeof(GameNetRoleTrigger), nameof(GameNetRoleTrigger.Attr),
                new[] { typeof(BattleRole), typeof(bool), typeof(ChangeAttrData), typeof(string),
                    typeof(bool), typeof(bool), typeof(BattleRole), typeof(bool) });
            var hit = AccessTools.Field(original.DeclaringType, "hitData");
            int calls = 0;
            foreach (var code in instructions)
            {
                if (code.Calls(attr))
                {
                    var load = new CodeInstruction(OpCodes.Ldarg_0);
                    load.labels.AddRange(code.labels);
                    code.labels.Clear();
                    yield return load;
                    yield return new CodeInstruction(OpCodes.Ldfld, hit);
                    code.operand = AccessTools.Method(typeof(Patch_JingJi_DamageDisplay), nameof(ChangeHp));
                    calls++;
                }
                yield return code;
            }
            if (calls != 1) throw new InvalidOperationException("荆棘：找不到唯一的 SetDamageCore 扣血调用点");
        }

        private static async Task ChangeHp(BattleRole role, bool add, ChangeAttrData attr, string key,
            bool anim, bool tip, BattleRole source, bool dynamicAttr, RoleHitData hit)
        {
            var previous = SplitDamageHud;
            SplitDamageHud = anim && !CoreHelper.IsInNetworkWorld && JingJi.IsActiveStrike(hit) ? role.Model?.Hud : null;
            try { await GameNetRoleTrigger.Attr(role, add, attr, key, anim, tip, source, dynamicAttr); }
            finally { SplitDamageHud = previous; }
        }
    }
}
#endif