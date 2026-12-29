using System;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using Game;
using MOD;
using ProjectX.Modding;

namespace BusCoop
{
    // 普通战斗私有入口。一次性按精确参数解析，热更变动时整组拒绝握手。
    internal static class SlotNative
    {
        internal static Func<BattleFightContent,BattleRole,int> Version;
        internal static Func<BattleRole,bool> Editable;
        internal static Func<UIBattlePanel,bool> CanConfirm;
        internal static Func<ETargetSelect,List<string>,bool> Targets;
        internal static Func<GameBattleRecord,bool> Pending;
        internal static Func<BattleFightContent,BattleRole,Action<BattleActiveBehaviorData>,Task<bool>> Run;
        internal static void Bind()
        {
            const BindingFlags flags = BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static | BindingFlags.Instance;
            T Get<T>(Type t, string name, params Type[] args) where T : Delegate =>
                (T)(t.GetMethod(name, flags, null, args, null) ?? throw new MissingMethodException(name)).CreateDelegate(typeof(T));
            var ui = typeof(UIBattlePanel);
            FieldInfo Field<T>(string name)
            {
                var field = ui.GetField(name, flags);
                return field?.FieldType == typeof(T) && !field.IsStatic ? field : throw new MissingFieldException(name);
            }
            var busy = Get<Func<UIBattlePanel,bool>>(ui, "get_IsManualActionEntryBusy");
            var wait = Get<Func<UIBattlePanel,bool>>(ui, "IsOrdinaryActionReadOnlyWait");
            var hidden = Field<int>("_battleOperationHideCount");
            var pending = Field<bool>("_ordinaryReadyRequestPending");
            var editing = Field<bool>("_isEditingTargets");
            var item = Field<bool>("_selectItem");
            var mode = Field<EBattleActionType>("_curActionType");
            // 只在点击确认时使用。保留原生只读、编辑目标、投掷与物品分支。
            CanConfirm = panel => !panel.IsUsingItem && !busy(panel) && !wait(panel) &&
                (int)hidden.GetValue(panel) <= 0 && !(bool)pending.GetValue(panel) &&
                !(bool)editing.GetValue(panel) && !(bool)item.GetValue(panel) &&
                (EBattleActionType)mode.GetValue(panel) != EBattleActionType.Throw;
            var fight = typeof(BattleFightContent);
            Version = Get<Func<BattleFightContent,BattleRole,int>>(fight, "GetOrdinaryActionSelectionVersion", typeof(BattleRole));
            Editable = Get<Func<BattleRole,bool>>(fight, "CanEditManualActionSelection", typeof(BattleRole));
            Targets = Get<Func<ETargetSelect,List<string>,bool>>(typeof(GameRoleCommand), "CanSelectManualActionTargets",
                typeof(ETargetSelect), typeof(List<string>));
            Pending = Get<Func<GameBattleRecord,bool>>(fight, "HasPendingNextWave", typeof(GameBattleRecord));
            Run = Get<Func<BattleFightContent,BattleRole,Action<BattleActiveBehaviorData>,Task<bool>>>(fight,
                "ExecuteCurrentRoleAction", typeof(BattleRole), typeof(Action<BattleActiveBehaviorData>));
        }
    }

    public sealed partial class Entry
    {
        bool slotHooks;
        void RegisterSlots()
        {
            try
            {
                SlotNative.Bind();
                bool Bind(string type, string name, ModPrefixHandler pre, ModPostfixHandler post, params string[] args) =>
                    ModHooks.Register(type, name, prefix: pre, postfix: post, parameterTypeNames: args, owner: HooksOwner);
                const string f = "Game.BattleFightContent", role = "Game.BattleRole", ui = "UIBattlePanel",
                    trigger = "GameNetRoleTrigger", str = "System.String", num = "System.Int32";
                slotHooks = Bind(ui, "_OnNextPhaseButtonClicked", ConfirmSlot, null) &&
                    Bind(ui, "UpdateNextPhaseButton", null, ShowSlots, role) &&
                    (!server || (Bind(f, "ExecuteCurrentRoleAction", RunSlots, null, role, "System.Action`1<BattleActiveBehaviorData>") &&
                    Bind(trigger, "RoundStart", null, PrepareSlots, role) &&
                    Bind(role, "ActionStart", RoleStart, null) &&
                    Bind(trigger, "Buff", RoleEnd, null, role, "EBuffTriggerType", "System.Object[]") &&
                    Bind(f, "ServerCancelActionSelectionTransaction", BeforeCancel, CancelSlot, str, str, num) &&
                    Bind(f, "ServerSetPlayerActionReady", BeforeCancel, CancelSlot, str, str, num, num, "System.Boolean", "IntList")));
                if (!slotHooks) Warn("多行动槽回调不完整，暂停多槽联机");
                else Log("多行动槽入口已登记");
            }
            catch (Exception e) { Warn("多行动槽未登记 " + e.GetType().Name + " " + e.Message); }
        }
        bool RunSlots(object self, object[] args, ref object result)
        {
            if (!slotHooks || self is not BattleFightContent f || args?[0] is not BattleRole actor ||
                !Ordinary(f) || Match(actor) is not Combat combat || !ReferenceEquals(f, actor.CurFightContent)) return true;
            try
            {
                if (!combat.ExecuteSlots(actor, args[1] as Action<BattleActiveBehaviorData>, out var task)) return true;
                result = task;
                return false;
            }
            catch (Exception e) { Warn("多行动槽无法接管 " + e.GetType().Name); return true; }
        }
        void PrepareSlots(object self, object[] args, ref object result)
        {
            if (slotHooks && args?[0] is BattleRole a && Match(a) is Combat match && result is Task original)
                result = Then(original, () => match.PrepareSlots(a));
        }
        bool RoleStart(object self, object[] args, ref object result)
        {
            if (!slotHooks || self is not BattleRole a || Match(a)?.Suppress(a) != true) return true;
            result = Task.CompletedTask;
            return false;
        }
        bool RoleEnd(object self, object[] args, ref object result)
        {
            if (args?[1] is not EBuffTriggerType.ActionEnd) return true;
            return RoleStart(args[0], args, ref result);
        }
        readonly ConditionalWeakTable<object[], Action> cancellations = new();
        bool BeforeCancel(object self, object[] args, ref object result)
        {
            // 两个撤销 RPC 都是静态的。普通撤销不增加重选版本，不能只靠下一帧轮询。
            if (!slotHooks || !server || !running || !CoreHelper.IsInNetworkWorld ||
                args?[0] is not string record || args[1] is not string key ||
                !Sync.Rooms.TryGetValue(record, out var room) || room.Fight is not BattleFightContent f ||
                !ReferenceEquals(CoreHelper.GetFightContent(record), f) || !matches.TryGetValue(room, out var match)) return true;
            bool group = args.Length == 6;
            if (group && args[4] is not false) return true;
            var watch = match.WatchCancellation(key, group);
            if (watch != null) cancellations.Add(args, watch);
            return true;
        }
        void CancelSlot(object self, object[] args, ref object result)
        {
            if (args == null || !cancellations.TryGetValue(args, out var watch)) return;
            cancellations.Remove(args);
            if (result is Task original)
                result = Then(original, () => { watch(); return Task.CompletedTask; });
        }
    }
}
