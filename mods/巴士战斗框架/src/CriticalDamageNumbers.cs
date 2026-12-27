using System;
using System.Runtime.CompilerServices;
using System.Threading;
#if DEP_CURRENT
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using System.Threading.Tasks;
using Game;
using MOD;
#endif
using HarmonyLib;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace BusCombat
{
#if DEP_CURRENT
    // 单机受击数字。作用域跟随异步调用链，实际伤害、护盾消耗和吸血仍由战斗逻辑结算。
    public static class DeferredDamageNumbers
    {
        private static readonly AsyncLocal<Replacement> Next = new();
        private static readonly AsyncLocal<Capture> Active = new();

        public static float ScaleFor(int value) => CriticalDamageNumbers.ScaleFor(value);

        // 仅替换该角色下一次匹配的受击数字。直接扣血、锁血与护盾的数值由调用者决定。
        public static IDisposable ReplaceNext(BattleRole target, int value, int? expected = null)
        {
            if (value <= 0 || target?.Model?.Hud == null || CoreHelper.IsInNetworkWorld) return null;
            return Next.Value = new Replacement { Previous = Next.Value, Target = target, Hud = target.Model.Hud,
                Value = value, Expected = expected };
        }

        private sealed class Replacement : IDisposable
        {
            internal Replacement Previous;
            internal BattleRole Target;
            internal HUDElement Hud;
            internal int Value;
            internal int? Expected;
            internal bool Used;

            public void Dispose()
            {
                if (ReferenceEquals(Next.Value, this)) Next.Value = Previous;
            }
        }

        // 另一段受击不能消耗父调用为自身护盾保留的显示值。
        [HarmonyPatch(typeof(BattleRole), nameof(BattleRole.SetDamage))]
        private static class NestedHit
        {
            [HarmonyPriority(Priority.First)]
            private static void Prefix(out Replacement __state)
            {
                __state = Next.Value;
                if (__state != null) Next.Value = null;
            }

            private static void Finalizer(Replacement __state)
            {
                if (__state != null) Next.Value = __state;
            }
        }

        // 每次受击最多提交一条。传入空回调可隔离嵌套的普通伤害，不借用前一刀的提交点。
        public static IDisposable CaptureHit(BattleRole target, Func<BattleRole, bool> expects, Action<Action> enqueue)
        {
            if (CoreHelper.IsInNetworkWorld || target == null || enqueue == null || expects?.Invoke(target) != true)
            {
                if (Active.Value == null) return null;
                target = null;
            }
            return Active.Value = new Capture { Previous = Active.Value, Target = target, Expects = expects, Enqueue = enqueue };
        }

        private sealed class Capture : IDisposable
        {
            internal Capture Previous;
            internal BattleRole Target;
            internal Func<BattleRole, bool> Expects;
            internal Action<Action> Enqueue;
            internal bool Queued;
            internal bool Waiting;

            public void Dispose()
            {
                if (ReferenceEquals(Active.Value, this)) Active.Value = Previous;
            }
        }

        // 同一份记录只走即时显示或延迟显示之一。先还原护盾/锁血前的数值，再截取最终样式。
        internal static bool TryDefer(BattleRole target, HUDElement hud, Transform position, ref int value)
        {
            if (target == null || hud == null || !ReferenceEquals(target.Model?.Hud, hud)) return false;
            var next = Next.Value;
            if (next != null && !next.Used && ReferenceEquals(next.Target, target) && ReferenceEquals(next.Hud, hud) &&
                (!next.Expected.HasValue || next.Expected.Value == value))
            {
                next.Used = true;
                value = next.Value;
            }
            var capture = Active.Value;
            if (capture == null || capture.Queued || !ReferenceEquals(capture.Target, target) ||
                position == null || !capture.Expects(target)) return false;

            var roleData = target.Data;
            var fight = target.CurFightContent;
            var style = CriticalDamageNumbers.TakeStyle(hud);
            int displayed = value;
            bool shown = false;
            capture.Queued = capture.Waiting = true;
            capture.Enqueue(() =>
            {
                if (shown) return;
                shown = true;
                if (CoreHelper.IsInNetworkWorld || fight == null || !ReferenceEquals(fight, target.CurFightContent) ||
                    fight.IsGiveUpBattleBreak || fight.IsRestartBattleBreak || !ReferenceEquals(target.Data, roleData) ||
                    position == null || hud == null || target.Model?.Hud != hud) return;
                CriticalDamageNumbers.Replay(hud, position, displayed, style);
            });
            return true;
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

            private static Task Wait(float seconds, RoleData owner)
            {
                var capture = Active.Value;
                if (capture?.Waiting != true || !ReferenceEquals(capture.Target?.Data, owner))
                    return EffectShowStageExecution.WaitForPresentation(seconds);
                capture.Waiting = false;
                return Task.CompletedTask;
            }

            // 只改变本次 HP 分支的读取，原生锁血来源及其他角色不受影响。
            private static AttributeBottomLimitData ReadLimit(RoleData data) =>
                data.HpBottomLimit?.BottomValue == 1 && BattleSupport.BeforeLastHp(data.Role)
                    ? null : data.HpBottomLimit;

            private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions,
                MethodBase __originalMethod)
            {
                var code = new List<CodeInstruction>(instructions);
                var limit = AccessTools.Field(typeof(RoleData), nameof(RoleData.HpBottomLimit));
                int guards = 0;
                for (int i = 0; i + 1 < code.Count; i++)
                {
                    if (code[i].opcode != OpCodes.Ldfld || !Equals(code[i].operand, limit) ||
                        (code[i+1].opcode != OpCodes.Brfalse && code[i+1].opcode != OpCodes.Brfalse_S)) continue;
                    code[i].opcode = OpCodes.Call;
                    code[i].operand = AccessTools.Method(typeof(HealthNumberWait), nameof(ReadLimit));
                    guards++;
                }
                if (guards != 1) throw new InvalidOperationException("安瓿：原生生命下限分支已变化");
                var wait = AccessTools.Method(typeof(EffectShowStageExecution),
                    nameof(EffectShowStageExecution.WaitForPresentation), new[] { typeof(float) });
                var owner = AccessTools.Field(__originalMethod.DeclaringType, "<>4__this");
                int match = -1;
                for (int i = 1; i < code.Count; i++)
                {
                    if (!code[i].Calls(wait) || code[i - 1].opcode != OpCodes.Ldc_R4 ||
                        !Equals(code[i - 1].operand, 0.3f)) continue;
                    if (match >= 0) return code;
                    match = i;
                }
                // 只缩短当前已截取的受击数字所对应的等待。入口变化时保留原生时长。
                if (match < 0 || owner?.FieldType != typeof(RoleData)) return code;
                code[match].operand = AccessTools.Method(typeof(HealthNumberWait), nameof(Wait));
                code.Insert(match, new CodeInstruction(OpCodes.Ldfld, owner));
                code.Insert(match, new CodeInstruction(OpCodes.Ldarg_0));
                return code;
            }
        }
    }
#endif

    internal static class CriticalDamageNumbers
    {
        private static readonly AsyncLocal<Scope> Active = new AsyncLocal<Scope>();
        private static readonly ConditionalWeakTable<UIHudNumElement, AppliedStyle> Styles =
            new ConditionalWeakTable<UIHudNumElement, AppliedStyle>();
        private static readonly Color32 CriticalGold = new Color32(254, 247, 131, 255);
        private static readonly Color32 CriticalRed = new Color32(211, 31, 31, 255);
        private const float DamageAtDoubleSize = 30f;
        [ThreadStatic] private static Scope _drawing;

        internal static Scope Current { get => Active.Value; set => Active.Value = value; }

        internal static float ScaleFor(int value) =>
            1f + Mathf.Clamp01(Mathf.Abs((float)value) / DamageAtDoubleSize);

        internal sealed class Scope
        {
            internal readonly HUDElement Hud;
            internal bool Used;
            internal Scope(HUDElement hud) { Hud = hud; }
        }

        private sealed class AppliedStyle
        {
            internal readonly Outline Outline;
            internal Vector3 OriginalScale;
            internal Color OriginalColor;
            internal bool Applied;

            internal AppliedStyle(Text text)
            {
                Outline = text.gameObject.AddComponent<Outline>();
                Outline.effectColor = CriticalRed;
                Outline.effectDistance = new Vector2(1.25f, -1.25f);
            }
        }

#if DEP_CURRENT
        // 延迟回放要消费原暴击一次，回放时再用一份独立样式，避免染到同一刀的其他数字。
        internal static Scope TakeStyle(HUDElement hud)
        {
            var style = Current;
            if (hud == null || style == null || style.Used || style.Hud != hud) return null;
            style.Used = true;
            return new Scope(hud);
        }

        [ThreadStatic] private static bool _replaying;

        internal static void Replay(HUDElement hud, Transform position, int value, Scope style)
        {
            var previous = Current;
            bool replaying = _replaying;
            _replaying = true;
            Current = style;
            try { hud.ShowHudNumLocal(value, position, true); }
            finally
            {
                Current = previous;
                _replaying = replaying;
            }
        }

        // 正式版先记录再提交。每场结算各自排队，普通伤害也要占位，保证同值数字不会串色。
        private sealed class Batch
        {
            internal readonly Dictionary<string, Queue<(int value, Scope style)>> Rows = new();
        }

        private static readonly ConditionalWeakTable<BattleSettlementContext, Batch> Batches = new();
        private static readonly AsyncLocal<Batch> Showing = new();

        [HarmonyPatch(typeof(BattleSettlementContext), nameof(BattleSettlementContext.RecordHudNum))]
        private static class Record
        {
            [HarmonyPriority(Priority.Last)]
            private static bool Prefix(BattleRole __0, ref int __1, bool __2, bool __runOriginal)
            {
                if (!__runOriginal || !__2 || __1 == 0 || string.IsNullOrEmpty(__0?.Key) ||
                    CoreHelper.IsInNetworkWorld || __0.Model == null) return true;
                return !DeferredDamageNumbers.TryDefer(__0, __0.Model.Hud, __0.Model.transform, ref __1);
            }

            private static void Postfix(BattleSettlementContext __instance, BattleRole __0, int __1, bool __2, bool __runOriginal)
            {
                // 已由同一击的回调接管时，原生队列不会增加记录，样式表也不能再占一格。
                if (!__runOriginal || !__2 || __1 == 0 || string.IsNullOrEmpty(__0?.Key) ||
                    CoreHelper.IsInNetworkWorld) return;
                var rows = Batches.GetOrCreateValue(__instance).Rows;
                if (!rows.TryGetValue(__0.Key, out var queue)) rows[__0.Key] = queue = new();
                queue.Enqueue((__1, TakeStyle(__0.Model?.Hud)));
            }
        }

        [HarmonyPatch(typeof(BattleSettlementContext), nameof(BattleSettlementContext.Commit))]
        private static class Present
        {
            private static void Prefix(BattleSettlementContext __instance, out Batch __state)
            {
                __state = Showing.Value;
                Batches.TryGetValue(__instance, out var batch);
                Showing.Value = batch;
                Batches.Remove(__instance);
            }

            private static void Finalizer(Batch __state) => Showing.Value = __state;
        }

        [HarmonyPatch(typeof(HUDElement), nameof(HUDElement.ShowHudNumLocal))]
        private static class SameHud
        {
            [HarmonyPriority(Priority.Last)]
            private static bool Prefix(HUDElement __instance, ref int __0, Transform __1, bool __2,
                bool __runOriginal, out Scope __state)
            {
                __state = _drawing;
                _drawing = null;
                if (!__runOriginal || !__2 || CoreHelper.IsInNetworkWorld) return true;

                var hit = Current;
                if (!_replaying)
                {
                    var target = __instance.Model?.Role;
                    if (Showing.Value is Batch batch && target?.Key is string key &&
                        batch.Rows.TryGetValue(key, out var queue) && queue.Count > 0 && queue.Peek().value == __0)
                        hit = queue.Dequeue().style;
                    else if (DeferredDamageNumbers.TryDefer(target, __instance, __1, ref __0)) return false;
                }
                if (hit != null && !hit.Used && hit.Hud == __instance) _drawing = hit;
                return true;
            }

            private static void Finalizer(Scope __state) => _drawing = __state;
        }
#else
        [HarmonyPatch(typeof(HUDElement), nameof(HUDElement.ShowHudNum))]
        private static class SameHud
        {
            private static void Prefix(HUDElement __instance, int __0, bool __2, out Scope __state)
            {
                __state = _drawing;
                Scope hit = Current;
                _drawing = __2 && hit != null && !hit.Used && hit.Hud == __instance ? hit : null;
            }

            private static void Finalizer(Scope __state) { _drawing = __state; }
        }
#endif

        [HarmonyPatch(typeof(UIHudNumElement), nameof(UIHudNumElement.Reset))]
        private static class ResetPooledStyle
        {
            private static void Postfix(UIHudNumElement __instance)
            {
                var text = __instance.Text_Value;
                if (text == null || !Styles.TryGetValue(__instance, out AppliedStyle style) || !style.Applied)
                    return;

                text.rectTransform.localScale = style.OriginalScale;
                text.color = style.OriginalColor;
                style.Outline.enabled = false;
                style.Applied = false;
            }
        }

        [HarmonyPatch(typeof(UIHudNumElement), nameof(UIHudNumElement.SetElement),
            new[] { typeof(int), typeof(bool), typeof(UnityAction<UIHudNumElement>) })]
        private static class GoldCritical
        {
            private static void Postfix(UIHudNumElement __instance, int __0, bool __1)
            {
                if (!__1 || _drawing == null || _drawing.Used || __instance.Text_Value == null) return;

                var text = __instance.Text_Value;
                AppliedStyle style = Styles.GetValue(__instance, _ => new AppliedStyle(text));
                style.OriginalScale = text.rectTransform.localScale;
                style.OriginalColor = text.color;
                style.Applied = true;
                text.rectTransform.localScale = style.OriginalScale * ScaleFor(__0);
                text.color = CriticalGold;
                style.Outline.enabled = true;
                _drawing.Used = true;
            }
        }
    }
}
