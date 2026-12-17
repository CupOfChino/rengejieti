using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using Game;
using Game.SkillData;
using GamePlayEvent;
using HarmonyLib;
using MOD;
using UnityEngine;

namespace BusCombat
{
    // 仅在作者显式调用 Calculate 时接入这次伤害计算。嵌套计算在返回时恢复上层上下文。
    public static class DamageRoll
    {
        private sealed class Frame
        {
            internal DamageData Data;
            internal BattleRole Source, Target;
            internal DamageAdditionalData Extra;
            internal DiceDefence Defence;
        }
#if DEP_CURRENT
        private static readonly System.Threading.AsyncLocal<Frame> Scope = new();
        private static Frame _next { get => Scope.Value; set => Scope.Value = value; }
#else
        [ThreadStatic] private static Frame _next, _active;
#endif
        private static bool _installed;
        private static bool _matched;

#if DEP_CURRENT
        public static async System.Threading.Tasks.Task<int> Calculate(DamageData data, BattleRole attacker, BattleRole target,
#else
        public static int Calculate(DamageData data, BattleRole attacker, BattleRole target,
#endif
            DamageAdditionalData extra, DiceDefence defence)
        {
            if (data == null || attacker == null || target == null || extra == null)
                throw new ArgumentNullException("伤害、来源、目标和附加参数都需要提供。");
            EnsureInstalled();
            if (!_matched) throw new NotSupportedException("当前伤害计算结构已变，请使用 DiceDefence 的显式分段接口。");
            Frame old = _next;
            try
            {
                _next = new Frame { Source = attacker, Target = target, Data = data, Extra = extra, Defence = defence };
#if DEP_CURRENT
                return await BattleHelper.CalculationDamage(data, attacker, target, extra);
#else
                return BattleHelper.CalculationDamage(data, attacker, target, extra);
#endif
            }
            finally { _next = old; }
        }

        // 纯手动骰段的模组无须挂接游戏方法。自动定位失败也不会使框架其余功能失效。
        private static void EnsureInstalled()
        {
            if (_installed) return;
            var patch = new Harmony(BusPlugin.Id + ".damage-roll");
            var method = AccessTools.Method(typeof(BattleHelper), nameof(BattleHelper.CalculationDamage));
            HarmonyMethod Hook(string name) => new HarmonyMethod(typeof(DamageRoll), name);
            var transform = Hook(nameof(Insert));
            transform.priority = Priority.Last;
#if DEP_CURRENT
            method = AccessTools.Method(method.GetCustomAttribute<System.Runtime.CompilerServices.AsyncStateMachineAttribute>().StateMachineType, "MoveNext");
            patch.Patch(method, transpiler: transform);
#else
            patch.Patch(method, prefix: Hook(nameof(Enter)), transpiler: transform, finalizer: Hook(nameof(Leave)));
#endif
            _installed = true;
        }

#if DEP_CURRENT
        private static int Apply(int value, DamageData data, DamageAdditionalData extra, BattleRole source, BattleRole target, bool subtotal)
        {
            var n = _next;
            if (n == null || !ReferenceEquals(n.Data, data) || !ReferenceEquals(n.Extra, extra) ||
                !ReferenceEquals(n.Source, source) || !ReferenceEquals(n.Target, target)) return value;
            return subtotal ? n.Defence.BeforeDefence(value) : n.Defence.OnRoll(value);
        }

        private static IEnumerable<CodeInstruction> Insert(IEnumerable<CodeInstruction> instructions, MethodBase __originalMethod)
        {
            var code = new List<CodeInstruction>(instructions);
            int roll = code.FindIndex(i => i.operand is MethodInfo { Name: "GetDiceResult" });
            int raw = roll < 0 ? -1 : code.FindIndex(roll+1, i => i.Calls(AccessTools.Method(typeof(Mathf), nameof(Mathf.Abs), new[]{typeof(int)})));
            int bonus = code.FindIndex(i => i.operand is MethodInfo {Name:"GetAdditionalGetDamageValue"});
            int lethal = code.FindIndex(i => i.operand is MethodInfo {Name:"GetRoleExtraAttrMaxValue"});
            // 正式版的小计保存在异步状态机字段，取受击方附加值并入该字段前的整数。
            int sum = bonus < 0 ? -1 : code.FindIndex(bonus+1, i => i.opcode == OpCodes.Add);
            _matched = raw > roll && roll >= 0 && bonus > raw && sum > bonus && sum+1 < code.Count &&
                code[sum+1].opcode == OpCodes.Stfld && code[sum+1].operand is FieldInfo {FieldType: var t} && t == typeof(int) &&
                lethal >= 0 && lethal+2 < code.Count && code[lethal+1].LoadsConstant(1) && code[lethal+2].opcode == OpCodes.Add;
            for (int i=0; i<code.Count; i++)
            {
                yield return code[i];
                if (!_matched || (i!=raw && i!=sum && i!=lethal+2)) continue;
                foreach (string name in new[]{"damageData","addData","source","target"})
                {
                    yield return new CodeInstruction(OpCodes.Ldarg_0);
                    yield return new CodeInstruction(OpCodes.Ldfld, AccessTools.Field(__originalMethod.DeclaringType, name));
                }
                yield return new CodeInstruction(i==raw ? OpCodes.Ldc_I4_0 : OpCodes.Ldc_I4_1);
                yield return new CodeInstruction(OpCodes.Call, AccessTools.Method(typeof(DamageRoll), nameof(Apply)));
            }
#else
        private static void Enter(DamageData __0, BattleRole __1, BattleRole __2, DamageAdditionalData __3, out Frame __state)
        {
            __state = _active;
            var n = _next;
            _active = null;
            if (n == null || !ReferenceEquals(n.Data,__0) || !ReferenceEquals(n.Source,__1) ||
                !ReferenceEquals(n.Target,__2) || !ReferenceEquals(n.Extra,__3)) return;
            _active = n;
            _next = null;
        }
        private static void Leave(Frame __state) => _active = __state;
        private static int Rolled(int value) => _active == null ? value : _active.Defence.OnRoll(value);
        private static int Subtotal(int value) => _active == null ? value : _active.Defence.BeforeDefence(value);

        private static IEnumerable<CodeInstruction> Insert(IEnumerable<CodeInstruction> instructions)
        {
            var code = new List<CodeInstruction>(instructions);
            int roll = code.FindIndex(i => i.operand is MethodInfo m && m.DeclaringType == typeof(BattleHelper) &&
                m.Name == nameof(BattleHelper.GetDiceResult));
            int raw = roll < 0 ? -1 : code.FindIndex(roll+1, i => i.Calls(AccessTools.Method(typeof(Mathf),nameof(Mathf.Abs),new[]{typeof(int)})));
            int bonus = code.FindIndex(i => i.Calls(AccessTools.Method(typeof(RoleData),nameof(RoleData.GetAdditionalGetDamageValue))));
            int lethal = code.FindIndex(i => i.Calls(AccessTools.Method(typeof(RoleData),nameof(RoleData.GetRoleExtraAttrMaxValue))));
            _matched = raw > roll && roll >= 0 && bonus > raw && bonus+2 < code.Count &&
                code[bonus+1].IsStloc() && code[bonus+2].IsLdloc() &&
                lethal >= 0 && lethal+2 < code.Count && code[lethal+1].LoadsConstant(1) && code[lethal+2].opcode == OpCodes.Add;
            if (!_matched) return code;
            var result = new List<CodeInstruction>(code.Count+3);
            for(int i=0; i<code.Count; i++)
            {
                result.Add(code[i]);
                if(i==raw || i==bonus+2 || i==lethal+2)
                    result.Add(new CodeInstruction(OpCodes.Call, AccessTools.Method(typeof(DamageRoll),
                        i==raw ? nameof(Rolled) : nameof(Subtotal))));
            }
            return result;
#endif
        }
    }
}
