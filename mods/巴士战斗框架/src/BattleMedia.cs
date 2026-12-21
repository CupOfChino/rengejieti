using System;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.CompilerServices;
using Game;
using HarmonyLib;

namespace BusCombat
{
    /// <summary>在当前战斗内保护演出方的背景与音乐。申请和释放均在游戏主线程进行。</summary>
    public static class BattleMedia
    {
        private sealed class Guard
        {
            internal string Owner;
            internal int Count;
        }

        private static readonly ConditionalWeakTable<BattleFightContent, Guard> Guards = new();

        // 媒体提供方用它取消已发出但还未完成的旧请求。
        public static event Action<BattleFightContent> ProtectionStarted;

        /// <summary>同一 owner 可嵌套。若其他演出已占用此战斗，返回 null，不抢占。</summary>
        public static IDisposable Protect(BattleFightContent fight, string owner)
        {
            if (fight == null) throw new ArgumentNullException(nameof(fight));
            if (string.IsNullOrWhiteSpace(owner)) throw new ArgumentException("需要演出方标识", nameof(owner));
            owner = owner.Trim();
            var guard = Guards.GetValue(fight, _ => new Guard { Owner = owner });
            if (guard.Owner != owner) return null;
            var lease = new Lease(fight, guard);
            if (++guard.Count == 1 && ProtectionStarted is { } handlers)
            {
                foreach (Action<BattleFightContent> handler in handlers.GetInvocationList())
                {
                    try { handler(fight); }
                    catch (Exception error) { BusPlugin.LogError("战斗演出保护通知失败 " + error); }
                }
            }
            return lease;
        }

        /// <summary>玩家领域没有演出方标识，传 null。战斗以外不拦截。</summary>
        public static bool Allows(BattleFightContent fight, string requester) =>
            fight == null || !Guards.TryGetValue(fight, out var guard) || guard.Owner == requester?.Trim();

        private sealed class Lease : IDisposable
        {
            private BattleFightContent _fight;
            private readonly Guard _guard;
            internal Lease(BattleFightContent fight, Guard guard) { _fight = fight; _guard = guard; }

            public void Dispose()
            {
                var fight = _fight;
                _fight = null;
                // 重开可能复用战斗对象。旧句柄不得释放新一场的保护。
                if (fight != null && Guards.TryGetValue(fight, out var guard) &&
                    ReferenceEquals(guard, _guard) && --guard.Count == 0) Guards.Remove(fight);
            }
        }

        [HarmonyPatch]
        private static class EndFight
        {
            private static IEnumerable<MethodBase> TargetMethods()
            {
                yield return AccessTools.Method(typeof(BattleFightContent), nameof(BattleFightContent.UnInstall));
                yield return AccessTools.Method(typeof(BattleFightContent), nameof(BattleFightContent.UninstallOnRestart));
            }
            private static void Prefix(BattleFightContent __instance) => Guards.Remove(__instance);
        }
    }
}
