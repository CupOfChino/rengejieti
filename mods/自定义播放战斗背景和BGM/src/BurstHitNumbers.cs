using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;
using System.Threading;
using Game;
using Game.SkillData;
using HarmonyLib;
using MOD;
using UnityEngine;

namespace CustomBattleBg.Status
{
    // 保留经过护甲、护盾等结算后的原版跳字，在同一刀的所有目标结算完毕时一起显示。
    public static class BurstHitNumbers
    {
        public sealed class Scorch : DamageAdditionalData
        {
            internal Tremor.BurstFeedback Feedback;
        }

#if DEP_CURRENT
        // 震颤的提交点由 BurstFeedback 决定。框架负责采集、去重和本地回放。
        internal sealed class Number
        {
            private readonly Action _show;
            internal Number(Action show) => _show = show;
            internal void Show() => _show();
        }

        [HarmonyPatch(typeof(BattleRole), nameof(BattleRole.SetDamage))]
        private static class BindDamage
        {
            [HarmonyPriority(Priority.First)]
            private static void Prefix(BattleRole __instance, RoleHitData __3, out IDisposable __state)
            {
                var feedback = __3?.AddData switch
                {
                    IBurstHit hit => hit.Feedback,
                    Scorch hit => hit.Feedback,
                    _ => null
                };
                __state = feedback?.SynchronizeDamage == true
                    ? BusCombat.DeferredDamageNumbers.CaptureHit(__instance, feedback.Expects,
                        show => feedback.AddNumber(new Number(show)))
                    : BusCombat.DeferredDamageNumbers.CaptureHit(__instance, null, null);
            }

            private static void Finalizer(IDisposable __state) => __state?.Dispose();
        }
#else
        internal sealed class Capture
        {
            internal BattleRole Target;
            internal Tremor.BurstFeedback Feedback;
            internal bool Queued;
        }

        private static readonly AsyncLocal<Capture> Active = new();

        internal static Capture Enter(BattleRole target, Tremor.BurstFeedback feedback)
        {
            var previous = Active.Value;
            Active.Value = feedback?.SynchronizeDamage == true && feedback.Expects(target)
                ? new Capture { Target = target, Feedback = feedback } : null;
            return previous;
        }

        internal static void Restore(Capture previous) => Active.Value = previous;

        internal sealed class Number
        {
            private readonly BattleRole _role;
            private readonly RoleData _data;
            private readonly HUDElement _hud;
            private readonly Transform _position;
            private readonly int _value;
            private readonly bool _critical;

            internal Number(BattleRole role, HUDElement hud, Transform position, int value)
            {
                _role = role;
                _data = role.Data;
                _hud = hud;
                _position = position;
                _value = value;
                var style = CriticalDamageNumbers.Current;
                _critical = style != null && !style.Used && style.Hud == hud;
                if (_critical) style.Used = true;
            }

            internal void Show()
            {
                if (_hud == null || _position == null || !ReferenceEquals(_role.Data, _data) || _role.Model?.Hud != _hud) return;
                var previous = Active.Value;
                var style = CriticalDamageNumbers.Current;
                Active.Value = null;
                CriticalDamageNumbers.Current = _critical ? new CriticalDamageNumbers.Scope(_hud) : null;
                try { _hud.ShowHudNum(_value, _position, true); }
                finally
                {
                    CriticalDamageNumbers.Current = style;
                    Active.Value = previous;
                }
            }
        }

        [HarmonyPatch(typeof(BattleRole), nameof(BattleRole.SetDamage))]
        private static class BindDamage
        {
            // 全额血障会在 SetDamage 的前缀直接跳字，也要让它走同一提交点。
            [HarmonyPriority(Priority.First)]
            private static void Prefix(BattleRole __instance, RoleHitData __3, out Capture __state) =>
                __state = Enter(__instance, __3?.AddData switch {
                    IBurstHit hit => hit.Feedback,
                    Scorch hit => hit.Feedback,
                    _ => null
                });

            private static void Finalizer(Capture __state) => Restore(__state);
        }

        [HarmonyPatch(typeof(HUDElement), nameof(HUDElement.ShowHudNum))]
        private static class CaptureNumber
        {
            [HarmonyPriority(Priority.Last)]
            private static bool Prefix(HUDElement __instance, int __0, Transform __1, bool __2, bool __runOriginal)
            {
                var capture = Active.Value;
                if (!__runOriginal || !__2 || capture == null || capture.Queued || !capture.Feedback.Expects(capture.Target) ||
                    capture.Target.Model?.Hud != __instance) return true;
                capture.Feedback.AddNumber(new Number(capture.Target, __instance, __1, __0));
                capture.Queued = true;
                return false;
            }
        }

        [HarmonyPatch]
        private static class HealthNumberWait
        {
            private static MethodBase TargetMethod()
            {
                var change = AccessTools.Method(typeof(RoleData), "_ChangeAttr");
                return AccessTools.Method(change.GetCustomAttribute<AsyncStateMachineAttribute>().StateMachineType,
                    nameof(IAsyncStateMachine.MoveNext));
            }

            private static bool ShowAndCheck(HUDElement hud, int value, Transform position, bool isHit)
            {
                var capture = Active.Value;
                bool wasQueued = capture?.Queued == true;
                hud.ShowHudNum(value, position, isHit);
                return !wasQueued && capture?.Queued == true;
            }

            private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions, ILGenerator generator)
            {
                var code = instructions.ToList();
                var show = AccessTools.Method(typeof(HUDElement), nameof(HUDElement.ShowHudNum));
                var wait = AccessTools.Constructor(typeof(WaitForSeconds), new[] { typeof(float) });
                // 仅匹配受击跳字后的视觉等待。治疗跳字和其它属性变化仍走原路径。
                int start = -1;
                for (int i = 1; i + 3 < code.Count; i++)
                {
                    if (!code[i].Calls(show) || code[i - 1].opcode != OpCodes.Ldc_I4_1 ||
                        code[i + 1].opcode != OpCodes.Ldc_R4 || !Equals(code[i + 1].operand, 0.3f) ||
                        code[i + 2].opcode != OpCodes.Newobj || !Equals(code[i + 2].operand, wait) ||
                        code[i + 3].operand is not MethodInfo getAwaiter || getAwaiter.Name != "GetAwaiter") continue;
                    if (start >= 0) { start = -1; break; }
                    start = i;
                }
                if (start >= 0)
                {
                    var awaiter = ((MethodInfo)code[start + 3].operand).ReturnType;
                    int end = code.FindIndex(start + 4, Math.Min(45, code.Count - start - 4), i =>
                        i.operand is MethodInfo method && method.DeclaringType == awaiter && method.Name == "GetResult" &&
                        method.ReturnType == typeof(void));
                    if (end >= 0 && end + 1 < code.Count)
                    {
                        var resume = generator.DefineLabel();
                        code[end + 1].labels.Add(resume);
                        code[start].opcode = OpCodes.Call;
                        code[start].operand = AccessTools.Method(typeof(HealthNumberWait), nameof(ShowAndCheck));
                        code.Insert(start + 1, new CodeInstruction(OpCodes.Brtrue, resume));
                        return code;
                    }
                }
                CustomBattleBgPlugin.LogError("原版受击跳字的等待位置已变更，将保留原版等待并合并显示本刀数字。");
                return code;
            }
        }
#endif
    }
}
