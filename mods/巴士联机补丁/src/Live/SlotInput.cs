using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Game;
using UnityEngine;

namespace BusCoop
{
    internal static class LocalSelection
    {
        // 调查员和他当前操控的伙伴共用一名操作者，角色实例键不同。
        internal static bool Mine(BattleFightContent fight, BattleRole actor, string player) =>
            actor.IsAlly && (actor.Key == player || actor == CoreHelper.BattleHeroInfo) &&
            actor.CurFightContent == fight && fight.CanPlayerControlBattleRole(actor, player);
    }

    public sealed partial class Entry
    {
        UIBattlePanel panel, failedPanel;
        SlotOverlay overlay;
        readonly Dictionary<string,Option> selected = new(StringComparer.Ordinal);
        sealed class SlotOperation
        {
            internal UIBattlePanel Panel;
            internal BattleRole Actor;
            internal Room Room;
            internal Guid Session;
            internal int Round, Version, Submitted;
            internal float Deadline;
            internal bool Selecting;
        }
        SlotOperation advancing;
        bool finishNow;
        string slotHint;
        float hintUntil, nextSlotFrame;
        void RememberSlot(Option value) => selected[value.Role] = value;

        void StopSlots()
        {
            multi = slotHooks = false;
            ResetSlotUI();
        }
        void ResetSlotUI()
        {
            failedPanel = null;
            selected.Clear();
            ReleaseSlot(advancing);
            panel = null;
            overlay?.Close();
            overlay = null;
            slotHint = null;
            nextSlotFrame = 0;
        }
        void Hint(string value)
        {
            slotHint = value;
            hintUntil = Time.realtimeSinceStartup + 3;
            nextSlotFrame = 0;
        }
        void ShowSlots(object self, object[] args, ref object result)
        {
            if (!slotHooks || !running || self is not UIBattlePanel ui) return;
            panel = ui;
            nextSlotFrame = 0;
        }

        bool ReadSlot(BattleRole actor, out Room room, out SlotView info)
        {
            room = null;
            info = default;
            if (!multi || !slotHooks || !running || !CoreHelper.IsInNetworkWorld || actor?.Data == null ||
                string.IsNullOrEmpty(actor.BattleRecordKey) || !Sync.Rooms.TryGetValue(actor.BattleRecordKey, out room) ||
                !room.Active || room.Fight is not BattleFightContent f || actor.CurFightContent != f || !Ordinary(f) ||
                f.Round != room.Round || f.CurrentPhase != EFightPhase.ActionStage || actor.IsUnableAct ||
                actor.IsActionSelectionFinish || actor.IsActionDecision || f.IsOrdinaryActionReady(actor) ||
                !f.IsActionSelectionPhaseFor(actor) || !f.CanPlayerControlBattleRole(actor, room.LocalRole)) return false;
            return SlotView.Try(room.Peer.Current.Personal(SlotView.Channel), f.Round, PartyCards.Token(actor.Key), out info)
                && info.Version == SlotNative.Version(f, actor);
        }
        void ReleaseSlot(SlotOperation op)
        {
            if (op == null || op != advancing) return;
            advancing = null;
            if (op.Submitted > 0) op.Room.Peer.LimitPending(op.Session, op.Submitted, 0);
        }
        bool CurrentSlot(SlotOperation op, out SlotView now)
        {
            now = default;
            if (op == null || op != advancing) return false;
            bool expired = Time.realtimeSinceStartup >= op.Deadline;
            if (!expired && op.Panel != null && op.Panel == panel && op.Actor == CoreHelper.BattleHeroInfo &&
                (!op.Selecting || op.Panel.ShowType == UIBattlePanel.EShowType.TargetSelect) &&
                ReadSlot(op.Actor, out var room, out now) && room == op.Room && now.Round == op.Round &&
                now.Version == op.Version && room.Peer.Current.Session == op.Session) return true;
            ReleaseSlot(op);
            if (expired) Hint("暂存未确认，请核对槽位");
            return false;
        }
        // 原生网络调用不能强行取消。等待期间也检查界面和截止时间，迟到的回调不再切换新界面。
        static async Task ObserveSlotTask(Task task)
        {
            try { await task; }
            catch (Exception) { } // 操作已失效，只观察迟到的异常。
        }
        async Task<bool> WaitSlot(SlotOperation op, Task task)
        {
            while (!task.IsCompleted)
            {
                if (!CurrentSlot(op, out _)) { _ = ObserveSlotTask(task); return false; }
                await Task.Yield();
            }
            await task;
            return CurrentSlot(op, out _);
        }
        void SlotFrame()
        {
            if (Time.realtimeSinceStartup < nextSlotFrame) return;
            nextSlotFrame = Time.realtimeSinceStartup + .12f;
            if (panel == null || panel == failedPanel || !ReadSlot(CoreHelper.BattleHeroInfo, out var room, out var row))
            {
                overlay?.Hide();
                return;
            }
            overlay ??= new SlotOverlay(UndoSlot, FinishSlots);
            overlay.Draw(panel, row, CurrentSlot(advancing, out _), hintUntil > Time.realtimeSinceStartup ? slotHint : null);
        }
        void FinishSlots()
        {
            if (CurrentSlot(advancing, out _) || panel == null || !ReadSlot(CoreHelper.BattleHeroInfo, out _, out var row) || !row.Another) return;
            try
            {
                finishNow = true;
                panel.OnClickNextPhaseButton();
            }
            finally { finishNow = false; }
        }
        void UndoSlot()
        {
            var actor = CoreHelper.BattleHeroInfo;
            if (!CurrentSlot(advancing, out _) && panel != null && ReadSlot(actor, out var room, out var row) && row.Used > 0)
                _ = Advance(panel, actor, room, row, null);
        }
        bool ConfirmSlot(object self, object[] args, ref object result)
        {
            if (!slotHooks || self is not UIBattlePanel ui || ui == failedPanel || !running) return true;
            try
            {
                panel = ui;
                if (CurrentSlot(advancing, out _)) { result = Task.CompletedTask; return false; }
                var actor = CoreHelper.BattleHeroInfo;
                if (ui.ShowType != UIBattlePanel.EShowType.TargetSelect || !SlotNative.CanConfirm(ui) ||
                    !ReadSlot(actor, out var room, out var row) || !SlotNative.Editable(actor)) return true;
                var draft = SavedAction.Capture(actor);
                if (draft == null) return true;
                if (row.Used > 0 && draft.Id > 0)
                {
                    // “沿用上次行动”可能绕过手牌菜单。末槽也不能再用已经占掉的唯一一张。
                    var hand = room.Peer.Current.Personal(PartyCards.Hand);
                    int at = PartyCards.Find(hand, row.Round, row.Token);
                    if (at >= 0 && PartyCards.Managed((Fighter)hand[at + 1], draft.Id) &&
                        Array.IndexOf(hand, draft.Id, at + 3, PartyCards.LastSlot + 1) < 0)
                    {
                        Hint("这张牌不可用，请重选或撤回上一槽");
                        result = Task.CompletedTask;
                        return false;
                    }
                }
                if (finishNow || !row.Another) return true;
                result = Advance(ui, actor, room, row, draft);
                return false;
            }
            catch (Exception e) { Warn("选槽入口回退 " + e.GetType().Name); return true; }
        }
        async Task Advance(UIBattlePanel ui, BattleRole actor, Room room, SlotView row, SavedAction draft)
        {
            var session = room.Peer.Current.Session;
            int round = row.Round, revision = row.Revision;
            var operation = advancing = new SlotOperation
            {
                Panel = ui, Actor = actor, Room = room, Session = session, Round = round, Version = row.Version,
                Deadline = Time.realtimeSinceStartup + 5, Selecting = draft != null
            };
            try
            {
                string key = actor.Key;
                int card = -1;
                if (draft != null)
                {
                    if (selected.TryGetValue(key, out var option) && option.Room == room && option.Round == round &&
                        option.Session == session && option.Id == draft.Id) card = option.Slot;
                    if (!await WaitSlot(operation, GameRoleCommand.SyncPreparedActionSnapshot(actor)) ||
                        !CurrentSlot(operation, out var version) || version.Revision != revision ||
                        SavedAction.Capture(actor)?.Stamp != draft.Stamp) return;
                }
                var input = draft == null ? row.Command(-1) : row.Command(1, draft.Id, draft.Stamp, card);
                int attempt = 0;
                float retryAt = 0;
                while (CurrentSlot(operation, out var current))
                {
                    if (operation.Submitted != 0 && current.Revision == revision + 1 && current.Used == row.Used + (draft == null ? -1 : 1) &&
                        (draft == null || current.Stamp(row.Used) == draft.Stamp))
                    {
                        selected.Remove(key);
                        if (draft != null)
                        {
                            if (ui.ShowType != UIBattlePanel.EShowType.TargetSelect ||
                                SavedAction.Capture(actor)?.Stamp != draft.Stamp) return;
                            operation.Selecting = false;
                            if (!await WaitSlot(operation, ui.ClearActionBehaviorSelect()) ||
                                !await WaitSlot(operation, ui.SwitchToShow(UIBattlePanel.EShowType.ActionShow))) return;
                        }
                        if (!CurrentSlot(operation, out _)) return;
                        ui.UpdateNextPhaseButton(actor);
                        if (!await WaitSlot(operation, ui.RequestSkillIconAndActionOrderRefresh())) return;
                        Hint(draft == null ? "已撤回上一槽" : "已暂存，请选下一槽");
                        return;
                    }
                    if (current.Revision != revision) return;
                    // 官方选招和补丁请求走两条通道。只在已回执、槽位未变且仍是同一选招时重试。
                    if (Time.realtimeSinceStartup >= retryAt &&
                        (operation.Submitted == 0 || room.Peer.Current.ProcessedRequest >= operation.Submitted))
                    {
                        if (draft != null && (ui.ShowType != UIBattlePanel.EShowType.TargetSelect ||
                            SavedAction.Capture(actor)?.Stamp != draft.Stamp)) return;
                        if (attempt >= 3)
                        {
                            Hint("房主未接受，请重选或用本槽结束选择");
                            return;
                        }
                        if (Sync.Submit(actor.BattleRecordKey, SlotView.Channel, input))
                        {
                            operation.Submitted = room.Peer.LastSubmitted;
                            room.Peer.LimitPending(session, operation.Submitted, operation.Deadline);
                            attempt++;
                            retryAt = Time.realtimeSinceStartup + .35f;
                        }
                    }
                    await Task.Yield();
                }
            }
            catch (Exception e)
            {
                if (operation == advancing) { Warn("额外槽未确认 " + e.GetType().Name); Hint("未确认，请重新选择"); }
            }
            finally { ReleaseSlot(operation); }
        }
    }
}
