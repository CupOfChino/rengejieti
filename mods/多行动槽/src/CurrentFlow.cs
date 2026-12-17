#if DEP_CURRENT
using System;
using System.Threading.Tasks;
using Game;
using HarmonyLib;
using MOD;

namespace DuoActionSlot
{
    // 正式版独立于旧版 OnCalculationResult 替换逻辑。只接单机普通战斗，
    // 保留原生的行动队列、换波、战败、重开、收尾，以及游戏自带的特殊控制槽。
    internal static class CurrentSlots
    {
        internal static bool IsLocal(BattleFightContent fight) =>
            DuoActionSlotPlugin.ModEnabled && !CoreHelper.IsInNetworkWorld && fight != null &&
            !fight.IsSpecialBattleActive && ReferenceEquals(fight, CurrentGame.FightContent);

        internal static bool Stale(BattleRole role, BattleFightContent fight, SlotState state) =>
            !IsLocal(fight) || fight.IsFightOver || fight.CurrentResult != EFightResult.None ||
            fight.IsRestartBattleBreak || fight.IsGiveUpBattleBreak || state.LastCalcRound != fight.Round ||
            !ReferenceEquals(SlotManager.Peek(role), state);

        // 游戏仍按角色触发一次。额外槽共用原生执行器，不重复触发角色级开始及结束效果。
        internal static bool SkipRoleEvent(BattleRole role)
        {
            var state = SlotManager.Peek(role);
            return state != null && state.Executing && state.ExecIndex > 0 &&
                DuoActionSlotPlugin.EachSlotBuffs?.Value != true && IsLocal(role.CurFightContent);
        }
    }

    [HarmonyPatch(typeof(BattleFightContent), nameof(BattleFightContent.UpdateControlRoleOnRoundStart))]
    internal static class Patch_RoundStart
    {
        private static void Postfix(BattleFightContent __instance, ref Task __result)
        {
            if (CurrentSlots.IsLocal(__instance)) __result = Refresh(__result, __instance);
        }

        private static async Task Refresh(Task prior, BattleFightContent fight)
        {
            await prior;
            if (!CurrentSlots.IsLocal(fight)) return;
            // Clear 会等待卸下技能和武器。先依次卸掉上一幕的额外技能，
            // 防止延迟完成的卸载覆盖新一幕已装备的效果。
            int round = fight.Round;
            var roles = new System.Collections.Generic.List<BattleRole>();
            if (fight.Allies != null) roles.AddRange(fight.Allies);
            if (fight.CurWaveEnemies != null) roles.AddRange(fight.CurWaveEnemies);
            // #88 初始化战斗也刷新操控名单，此时 BeforeRoundStart 还没发额外槽。
            // 这里仅交接已有的上一幕，兼容不经常规选招、直接收槽的终局对决。
            if (!roles.Exists(role => SlotManager.Peek(role) is SlotState previous &&
                previous.LastCalcRound >= 0 && previous.LastCalcRound < round)) return;
            foreach (var role in roles)
            {
                var state = SlotManager.Peek(role);
                if (state == null || !state.EverMulti || state.LastCalcRound == round) continue;
                foreach (var entry in state.Slots)
                {
                    if (!CurrentSlots.IsLocal(fight) || fight.Round != round ||
                        SlotManager.Peek(role) != state || fight.IsRestartBattleBreak || fight.IsGiveUpBattleBreak) return;
                    if (entry.Data == null || SlotManager.IsEmptyAction(entry.Data)) continue;
                    try { await entry.Data.Clear(); }
                    catch (Exception ex) { DuoActionSlotPlugin.LogError("卸下上一幕行动失败：" + ex.Message); }
                }
            }
            if (CurrentSlots.IsLocal(fight) && fight.Round == round &&
                !fight.IsRestartBattleBreak && !fight.IsGiveUpBattleBreak)
                SlotManager.RecalculateAll("正式版换幕");
        }
    }

    [HarmonyPatch(typeof(BattleRole), nameof(BattleRole.ServerActionSelect))]
    internal static class Patch_RoleEnterActionStage
    {
        private static void Prefix(BattleRole __instance, out SlotState __state)
        {
            __state = null;
            var fight = __instance.CurFightContent;
            if (!CurrentSlots.IsLocal(fight) || fight.IsRestartBattleBreak || fight.IsGiveUpBattleBreak) return;
            // 双方 BeforeRoundStart 已结束，首位角色即将选招。一次定好全场，
            // 其余角色及同幕再次进入时复用已选技能。新入场角色由 RecalculateOne 单独补齐。
            if (SlotManager.Peek(__instance)?.LastCalcRound != fight.Round)
                SlotManager.RecalculateAll("正式版选招前");
            var state = SlotManager.Peek(__instance);
            if (state == null || state.SlotCount < 2) return;
            state.EditingIndex = 0;
            state.SetPointer(__instance, 0);
            if (__instance.IsUnableAct || __instance.SkipBattleAction)
            {
                foreach (var entry in state.Slots) entry.Skipped = true;
                return;
            }
            __state = state;
        }

        private static void Postfix(BattleRole __instance, SlotState __state, ref Task<bool> __result)
        {
            if (__state != null) __result = FinishAI(__result, __instance, __state, __instance.CurFightContent);
        }

        private static async Task<bool> FinishAI(Task<bool> original, BattleRole role, SlotState state, BattleFightContent fight)
        {
            bool selected = await original;
            // 返回 false 表示还要等待玩家操作。最终确认仍走游戏自己的下令方法。
            if (!selected || CurrentSlots.Stale(role, fight, state) || fight.IsPlayerOperatedBattleRole(role))
                return selected;
            try
            {
                for (int i = 0; i < state.SlotCount; ++i)
                {
                    if (CurrentSlots.Stale(role, fight, state) || role.IsDeath || role.IsUnableAct) break;
                    if (i > 0)
                    {
                        state.EditingIndex = i;
                        state.SetPointer(role, i);
                        if (!await role.ServerOnSelectBehaviorAction()) break;
                    }
                    if (CurrentSlots.Stale(role, fight, state)) break;
                    state.SyncFromGame(role);
                    SlotManager.SetChosen(role, i, !SlotManager.IsEmptyAction(state.GetData(i)));
                }
            }
            finally
            {
                if (SlotManager.Peek(role) == state)
                {
                    state.EditingIndex = 0;
                    state.SetPointer(role, 0);
                    SlotManager.MarkDirty(role);
                }
            }
            return selected;
        }
    }

    [HarmonyPatch(typeof(BattleFightContent), nameof(BattleFightContent.ServerEnterPhase))]
    internal static class Patch_BeginResultSlots
    {
        private static void Prefix(BattleFightContent __instance, EFightPhase __0)
        {
            if (__0 != EFightPhase.ResultStage || !CurrentSlots.IsLocal(__instance)) return;
            foreach (var role in __instance.Allies)
            {
                var state = SlotManager.Peek(role);
                if (state == null || state.SlotCount < 2) continue;
                state.SyncFromGame(role);
                state.EditingIndex = 0;
                state.SetPointer(role, 0);
            }
        }
    }

    [HarmonyPatch(typeof(GameNetRoleTrigger), nameof(GameNetRoleTrigger.RoundStart))]
    internal static class Patch_PrepareOtherSlots
    {
        private static void Postfix(BattleRole __0, ref Task __result)
        {
            var state = SlotManager.Peek(__0);
            if (state == null || state.SlotCount < 2 || !CurrentSlots.IsLocal(__0.CurFightContent)) return;
            __result = Prepare(__result, __0, __0.CurFightContent, state);
        }

        private static async Task Prepare(Task original, BattleRole role, BattleFightContent fight, SlotState state)
        {
            await original;
            try
            {
                for (int i = 1; i < state.SlotCount; ++i)
                {
                    if (CurrentSlots.Stale(role, fight, state) || role.IsDeath) break;
                    var slot = state.Slots[i];
                    if (slot.Skipped || SlotManager.IsEmptyAction(slot.Data)) continue;
                    state.SetPointer(role, i);
                    await slot.Data.ConfirmNPCFinalTargets();
                    if (CurrentSlots.Stale(role, fight, state) || role.IsDeath) break;
                    await slot.Data.TriggeOptionEffect(EBattleSkillTrigger.RoundStart, null);
                }
            }
            finally
            {
                if (state == SlotManager.Peek(role)) state.SetPointer(role, 0);
            }
        }
    }

    [HarmonyPatch(typeof(BattleFightContent), "ExecuteCurrentRoleAction")]
    internal static class Patch_OnCalculationResult
    {
        private static readonly Func<BattleFightContent, BattleRole, Action<BattleActiveBehaviorData>, Task<bool>> RunOne =
            AccessTools.MethodDelegate<Func<BattleFightContent, BattleRole, Action<BattleActiveBehaviorData>, Task<bool>>>(
                AccessTools.Method(typeof(BattleFightContent), "ExecuteCurrentRoleAction"));
        private static readonly Func<GameBattleRecord, bool> PendingWave =
            AccessTools.MethodDelegate<Func<GameBattleRecord, bool>>(AccessTools.Method(typeof(BattleFightContent), "HasPendingNextWave"));

        private static bool Prefix(BattleFightContent __instance, BattleRole __0,
            Action<BattleActiveBehaviorData> __1, ref Task<bool> __result)
        {
            var state = SlotManager.Peek(__0);
            if (state == null || state.SlotCount < 2 || state.Executing || !CurrentSlots.IsLocal(__instance)) return true;
            __result = RunAll(__instance, __0, __1, state);
            return false;
        }

        private static async Task<bool> RunAll(BattleFightContent fight, BattleRole role,
            Action<BattleActiveBehaviorData> onEnd, SlotState state)
        {
            state.Executing = true;
            try
            {
                for (int i = 0; i < state.SlotCount; ++i)
                {
                    if (fight.IsRestartBattleBreak || fight.IsGiveUpBattleBreak) return false;
                    if (CurrentSlots.Stale(role, fight, state) || role.IsDeath || role.IsEscape || PendingWave(fight.BattleRecord)) break;
                    if (state.Slots[i].Skipped || state.Slots[i].Executed) continue;
                    state.ExecIndex = i;
                    state.SetPointer(role, i);
                    if (!await RunOne(fight, role, onEnd)) return false;
                    if (SlotManager.Peek(role) != state) return false;
                    SlotManager.SetExecuted(role, i);
                    if (i + 1 < state.SlotCount && !fight.IsFightOver)
                    {
                        if (fight.IsRestartBattleBreak || fight.IsGiveUpBattleBreak) return false;
                        await fight.CheckFightOver(includeRound: true);
                    }
                }
                return true;
            }
            finally
            {
                state.Executing = false;
                if (state == SlotManager.Peek(role)) SlotManager.MarkDirty(role);
            }
        }
    }

    [HarmonyPatch(typeof(BattleRole), nameof(BattleRole.ActionStart))]
    internal static class Patch_SlotRoleStart
    {
        private static bool Prefix(BattleRole __instance, ref Task __result)
        {
            if (!CurrentSlots.SkipRoleEvent(__instance)) return true;
            __result = Task.CompletedTask;
            return false;
        }
    }

    // 仅去重角色级 Buff。保留原生 ActionEnd 里的免伤解除、AI 记录及结算通知。
    [HarmonyPatch(typeof(GameNetRoleTrigger), nameof(GameNetRoleTrigger.Buff),
        new[] { typeof(BattleRole), typeof(EBuffTriggerType), typeof(object[]) })]
    internal static class Patch_SlotRoleEnd
    {
        private static bool Prefix(BattleRole __0, EBuffTriggerType __1, ref Task __result)
        {
            if (__1 != EBuffTriggerType.ActionEnd || !CurrentSlots.SkipRoleEvent(__0)) return true;
            __result = Task.CompletedTask;
            return false;
        }
    }
}
#endif
