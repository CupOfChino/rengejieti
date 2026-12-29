using System;
using System.Threading;
using System.Threading.Tasks;
using BusCoop;
using Game;
using Game.SkillData;
using MOD;
using ProjectX.Modding;
using UnityEngine;

public static partial class GameNetRoleTriggerDispatcher
{
    internal static bool Nested;
    static bool IsExecuting => Nested;
}

public static partial class Scenarios
{
    // 单房主模拟原版按角色串行的效果队列。用手动信号推进，回归时不会无限等在死锁里。
    static void PhaseTests()
    {
        const string key = "phase-entry";
        CoreHelper.BattleRecords.Clear();
        CoreHelper.Fights.Clear();
        RuntimeModLoader.LoadedMods.Clear();
        foreach (string name in new[] { "BusCombat", "RienPartner", "RienInvestigator" })
            RuntimeModLoader.LoadedMods.Add(new Loaded { Id = "cupofchino." + name });
        MultiplayerNetworkManager.Instance = new MultiplayerNetworkManager();
        var index = new HeroRoleData
        {
            Key = "alice", Controller = "alice", BattleRecordKey = key,
            Custom_ProfessionId = 886502, Custom_RoleModelName = "rien_investigator_v1",
            Traits = new() { new Trait { Id = 886141, IsInitGet = true }, new Trait { Id = 886149, IsInitGet = true } }
        };
        var enemy = new BattleRole { Key = "target", BattleRecordKey = key, IsAlly = false };
        var fight = new BattleFightContent { Key = key, EnterRoomFinish = true };
        fight.Allies.Add(index);
        fight.CurWaveEnemies.Add(enemy);
        CoreHelper.Fights.Add(key, fight);
        CoreHelper.BattleRecords.Add(key, new GameBattleRecord { RecordKey = key, Players = new() { index.Key } });
        CoreHelper.IsInNetworkWorld = true;
        var ctx = new ModContext();
        var entry = new Entry();
        var previous = SynchronizationContext.Current;
        var frames = new Frames();
        var command = new TaskCompletionSource<bool>();
        var selfBuff = new TaskCompletionSource<bool>();
        int commands = 0, requests = 0;
        void Pump(int count = 4)
        {
            for (int i = 0; i < count; i++) { Time.realtimeSinceStartup += .3f; ctx.Tick(); frames.Next(); }
        }
        Task Dispatch(EBuffTriggerType phase, Task original, bool nested = false)
        {
            object result = original;
            GameNetRoleTriggerDispatcher.Nested = nested;
            try
            {
                ModHooks.After["TriggerBuffFlow"](null, new object[] { index, phase, Array.Empty<object>() }, ref result);
                return (Task)result;
            }
            finally { GameNetRoleTriggerDispatcher.Nested = false; }
        }
        try
        {
            SynchronizationContext.SetSynchronizationContext(frames);
            BattleRole.BeforeAdd = (role, id) =>
            {
                if (role == enemy && id == 886153) { commands++; return command.Task; }
                if (role == index && id == 886166) { requests++; return selfBuff.Task; }
                return Task.CompletedTask;
            };
            entry.OnLoad(ctx);
            Pump(8);
            Test(commands == 1 && requests == 0 && index.Skills.Count == 0, "开场指令尚未返回");
            var native = new TaskCompletionSource<bool>();
            var outer = Dispatch(EBuffTriggerType.BeforeRoundStart, native.Task);
            command.SetResult(true);
            Pump();
            Test(requests == 1 && !outer.IsCompleted, "原版回合处理中，同角色的状态排在后面");
            var nested = Dispatch(EBuffTriggerType.BeforeRoundStart, Task.CompletedTask, true);
            var inner = ModHooks.Fire("TriggerBuffs", index, new object[] { EBuffTriggerType.BeforeRoundStart, Array.Empty<object>() });
            Test(nested.IsCompletedSuccessfully && inner.IsCompletedSuccessfully, "队列内回调和嵌套请求均须让出角色队列");
            var follow = new BattleActiveBehaviorData { Self=index, ActionType=EBattleActionType.Attack,
                TargetsKey=new(){enemy.Key}, BattleSkillData=new BattleSkillData { Id=1, RoleKey=index.Key } };
            GameNetRoleTriggerDispatcher.Nested = true;
            try { Test(follow.Run().IsCompletedSuccessfully, "角色被动等待的临时攻击不反向等待本批次"); }
            finally { GameNetRoleTriggerDispatcher.Nested = false; }
            native.SetResult(true);
            Pump(1);
            Test(!outer.IsCompleted, "出队后仍有序等待开场状态完成");
            Pump(36);
            Test(outer.IsCompletedSuccessfully && !selfBuff.Task.IsCompleted && Sync.Local(key)==null &&
                ctx.Log.Exists(x=>x.Contains("开场状态等待超时")), "剧情切战后补丁状态回包挂起也放行原生回合");
            selfBuff.SetResult(true);
            Pump(10);
            Test(outer.IsCompletedSuccessfully && requests == 1 && index.GetBuff(886166) != null &&
                PartyCards.Find(Sync.Local(key).Personal(PartyCards.Hand), fight.Round, PartyCards.Token(index.Key)) >= 0,
                "开场状态结束后发牌，允许进入选行动");
            var error = new InvalidOperationException("原生回合失败");
            var failed = Dispatch(EBuffTriggerType.BattleEnd, Task.FromException(error));
            Test(failed.Exception?.InnerException == error && Dispatch(EBuffTriggerType.BattleEnd,
                Task.FromCanceled(new CancellationToken(true))).IsCanceled, "原生失败和取消透传，不清场");
            var delayed = new TaskCompletionSource<bool>();
            var stale = Dispatch(EBuffTriggerType.BattleEnd, delayed.Task);
            fight.Round++;
            delayed.SetResult(true);
            Pump();
            Test(stale.IsCompletedSuccessfully && index.Skills.Count > 0, "跨轮的旧结束任务不清场");
            delayed = new TaskCompletionSource<bool>();
            stale = Dispatch(EBuffTriggerType.BattleEnd, delayed.Task);
            var session = Sync.Local(key).Session;
            fight.Blocked = index.Key;
            Pump(1);
            fight.Blocked = null;
            Pump(6);
            delayed.SetResult(true);
            Pump();
            Test(stale.IsCompletedSuccessfully && session != Sync.Local(key).Session && index.Skills.Count > 0,
                "掉线后旧会话的结束回调不清除新会话技能");
            fight.IsGiveUpBattleBreak = true;
            Pump();
            Test(!Sync.Rooms.ContainsKey(key) && index.Skills.Count == 0 && index.GetBuff(886166) == null,
                "放弃战斗后撤掉本场状态及技能");
        }
        finally
        {
            BattleRole.BeforeAdd = null;
            entry.OnUnload();
            SynchronizationContext.SetSynchronizationContext(previous);
        }
    }
}
