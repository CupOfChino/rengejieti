using System;
using System.Linq;
using System.Collections.Generic;
using System.Threading.Tasks;
using Game;
using MOD;
using ProjectX.Modding;
using Game.SkillData;

public partial class GameBattleRecord { public bool NextWave; }
public static partial class CoreHelper
{
    public static BattleRole BattleHeroInfo;
    public static bool TryGetBattleRole(string key, out BattleRole role)
    {
        role = Fights.Values.SelectMany(f => f.Allies.Concat(f.CurWaveEnemies)).FirstOrDefault(a => a?.Key == key);
        return role != null;
    }
}
public partial class UIBattlePanel
{
    public enum EShowType { ActionShow, TargetSelect }
    public EShowType ShowType = EShowType.TargetSelect;
    public bool IsUsingItem;
    public bool _ordinaryReadyRequestPending, _isEditingTargets, _selectItem;
    public int _battleOperationHideCount;
    public EBattleActionType _curActionType;
    bool IsManualActionEntryBusy => false;
    bool IsOrdinaryActionReadOnlyWait() => false;
    public int NativeClicks, Clears;
    public Task HoldClear;
    public Task ClearActionBehaviorSelect()
    {
        Clears++;
        CoreHelper.BattleHeroInfo.CurrentBehaviourData = null;
        return HoldClear ?? Task.CompletedTask;
    }
    public Task SwitchToShow(EShowType show) { ShowType = show; return Task.CompletedTask; }
    public void UpdateNextPhaseButton(BattleRole a)
    {
        object result = null;
        ModHooks.After["UpdateNextPhaseButton"](this, new object[] { a }, ref result);
    }
    public Task RequestSkillIconAndActionOrderRefresh() => Task.CompletedTask;
    public Task Confirm()
    {
        object result = null;
        if (!ModHooks.Before["_OnNextPhaseButtonClicked"](this, Array.Empty<object>(), ref result)) return (Task)result;
        NativeClicks++;
        return Task.CompletedTask;
    }
    public void OnClickNextPhaseButton() => _ = Confirm();
}
public static class GameRoleCommand
{
    public static Task HoldSnapshot;
    public static Task SyncPreparedActionSnapshot(BattleRole actor) => HoldSnapshot ?? Task.CompletedTask;
    static bool CanSelectManualActionTargets(ETargetSelect mode, List<string> keys) => keys.Count > 0;
}
public class BattleTemporaryActionData
{
    public string RoleKey, SkillSourceKey, MagicSourceKey;
    public EBattleActionType ActionType;
    public ETargetSelect TargetSelectType;
    public List<string> TargetKeys;
}
namespace Game.SkillData
{
    public partial class BattleSkillData
    {
        public bool IsItemSkill, IsUseItem;
        public List<TestItem> SelectItems = new();
    }
}
namespace MOD
{
    public static class BattleSkillSelectionUtility
    {
        public static bool CanSelectSnapshot(BattleRole a, BattleTemporaryActionData data) => !a.Denied;
        public static bool CanSelectAction(BattleRole a, EBattleActionType action, BattleSkillData skill) => !a.Denied;
    }
    public static class BattleActionSealUtility
    {
        public static bool IsEntryRestricted(BattleRole actor, EBattleActionType type) => actor.Denied;
        public static bool IsBattleSkillSealed(BattleRole actor, BattleSkillData skill) => actor.Sealed == skill.Id;
        public static bool IsMagicSealed(BattleRole actor, BattleSkillData skill) => actor.Sealed == skill.Id;
    }
}
namespace Game
{
    public enum EFightResult { None, Victory }
    public partial class BattleRole
    {
        public bool SkipBattleAction, IsActionDecision, IsActionSelectionFinish, Denied;
        public int Version = 1, Sealed;
        public List<BattleSkillData> MagicSkills = new();
        public BattleFightContent CurFightContent => CoreHelper.Fights.GetValueOrDefault(BattleRecordKey);
        public static void BattleRole_SetCurrentBehaviorData(string key, BattleActiveBehaviorData data)
        {
            var role = CoreHelper.Fights.Values.SelectMany(f => f.Allies).Single(a => a.Key == key);
            role.CurrentBehaviourData = data;
        }
    }
    public partial class BattleFightContent
    {
        public EFightResult CurrentResult;
        public List<string> ActionSelectedRoles = new();
        public bool IsOrdinaryActionReady(BattleRole actor) => ActionSelectedRoles.Contains(actor.Key);
        public bool IsActionSelectionPhaseFor(BattleRole actor) => CurrentPhase == EFightPhase.ActionStage;
        public bool CanSubmitManualAction(BattleRole actor, string key) => !actor.Denied && CanPlayerControlBattleRole(actor, key);
        int GetOrdinaryActionSelectionVersion(BattleRole actor) => actor.Version;
        static bool CanEditManualActionSelection(BattleRole actor) => !actor.Denied;
        public GameBattleRecord BattleRecord => CoreHelper.BattleRecords[Key];
        static bool HasPendingNextWave(GameBattleRecord record) => record.NextWave;
        public int Starts, Ends, Checks;
        public bool Stop;
        public Action<BattleRole> AfterAction;
        public Task CheckFightOver(bool includeRound) { Checks++; return Task.CompletedTask; }
        public List<int> Executions = new();
        public Task<bool> Execute(BattleRole actor, Action<BattleActiveBehaviorData> onEnd = null) =>
            ExecuteCurrentRoleAction(actor, onEnd);
        async Task<bool> ExecuteCurrentRoleAction(BattleRole actor, Action<BattleActiveBehaviorData> onEnd)
        {
            object result = null;
            if (!ModHooks.Before["ExecuteCurrentRoleAction"](this,new object[] { actor, onEnd }, ref result))
                return await (Task<bool>)result;
            var action = actor.CurrentBehaviourData;
            if (action == null) return false;
            if (ModHooks.Before["ActionStart"](actor, Array.Empty<object>(), ref result)) Starts++;
            Executions.Add(action.BattleSkillData?.Id ?? -action.MagicData.Id);
            await action.Fire(EBattleSkillTrigger.ActionStart);
            await action.Check(EDiceResult.Success);
            await action.Fire(EBattleSkillTrigger.ActionEnd);
            onEnd?.Invoke(action);
            if (ModHooks.Before["Buff"](null, new object[] { actor, EBuffTriggerType.ActionEnd, null }, ref result)) Ends++;
            action.IsCompleted = true;
            AfterAction?.Invoke(actor);
            return !Stop;
        }
    }
}
public partial class BattleActiveBehaviorData
{
    public bool MagicNoCost, SkipTargetCheckProcess, IsRunning, IsCompleted, ActionFinish, IsThrowItemSkill;
    public string MagicDataSourceKey;
    public int Started;
    public Task ConfirmNPCFinalTargets() => Task.CompletedTask;
    public Task TriggeOptionEffect(EBattleSkillTrigger trigger, object data, object result)
    {
        if (trigger == EBattleSkillTrigger.RoundStart) Started++;
        return Fire(trigger);
    }
    public static Task HoldBuild;
    public static int Builds;
    public static Task ServerApplyActionDataSnapshot(BattleTemporaryActionData data)
    {
        var a = CoreHelper.Fights.Values.SelectMany(f => f.Allies).Single(x => x.Key == data.RoleKey);
        var c = a.CurrentBehaviourData;
        c.ActionType = data.ActionType; c.TargetSelectType = data.TargetSelectType;
        c.TargetsKey = data.TargetKeys.ToList();
        c.BattleSkillDataSourceKey = data.SkillSourceKey; c.MagicDataSourceKey = data.MagicSourceKey;
        c.BattleSkillData = a.BattleSkills.Find(x => x.SourceKey == data.SkillSourceKey);
        c.MagicData = a.MagicSkills.Find(x => x.SourceKey == data.MagicSourceKey);
        Builds++;
        return HoldBuild ?? Task.CompletedTask;
    }
}
namespace BusCoop
{
    internal sealed class SlotOverlay
    {
        internal static Action Undo, Finish;
        public SlotOverlay(Action undo, Action finish) { Undo = undo; Finish = finish; }
        public void Draw(UIBattlePanel panel, SlotView view, bool busy, string message) { }
        public void Close() { Undo = Finish = null; }
        public void Hide() { }
    }
}
