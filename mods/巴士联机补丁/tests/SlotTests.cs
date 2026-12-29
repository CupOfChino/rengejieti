using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using BusCoop;
using Game;
using Game.SkillData;
using MOD;
using ProjectX.Modding;
using UnityEngine;

public static partial class Scenarios
{
    // 模拟 Unity 的下一帧继续，不额外启动线程或让游戏客户端联网。
    sealed class Frames : SynchronizationContext
    {
        readonly Queue<Action> work = new();
        public override void Post(SendOrPostCallback fn, object state) => work.Enqueue(() => fn(state));
        public void Next()
        {
            for (int i = work.Count; i > 0; i--) work.Dequeue()();
        }
    }
    static void SlotTests()
    {
        Test(SlotView.Count(false, 500) == 1 && SlotView.Count(true, 99) == 1 &&
            SlotView.Count(true, 100) == 2 && SlotView.Count(true, 299) == 2 && SlotView.Count(true, 300) == 3, "苏醒与两个速度分界");
        Test(!SlotView.Try(new[] { 1, 34, 3 }, 1, 34, out _), "不完整的多槽快照");
        bool sent = false;
        var one = new Schema(Array.Empty<Rule>());
        var many = new Schema(Array.Empty<Rule>(), 32);
        var missing = new Replica("mix", roles[0], roles, one, () => one.Capture(null), _ => sent = true, _ => {});
        var offer = new Packet(Kind.Offer, Guid.NewGuid(), "mix", roles[0], 1,
            Wire.Write(w => Wire.Key(w, many.Signature)));
        Test(!missing.Receive(0, offer, 1) && !sent && missing.Current == null, "有玩家没开多槽就不接受房间规则");
        var c = new PartyCards(Fighter.Rien, true, new System.Random(15));
        c.Begin(1, false, 886130);
        Test(c.Spend(886121, 0) == 0 && c.Spend(886121, 0) == 0 && c.Spend(886130, 9) == 9 &&
            c.Spend(886130, 9) == -1, "佩骰可复用普通技能但大招仅一次");
        var twins = Enumerable.Range(0, 128).Select(seed =>
        {
            var hand = new PartyCards(Fighter.Lucio, false, new System.Random(seed));
            hand.Begin(1, false, 0);
            return hand;
        }).First(hand => hand.Card(0) == hand.Card(1));
        int same = twins.Card(0);
        twins.Select(1, same);
        Test(twins.Available(same, 2) == 0 && twins.Spend(same, 0) == 0 && twins.Card(1) == same &&
            twins.Spend(same, 1) == 1, "相同技能按所选卡位各消费一次");
        var prev = SynchronizationContext.Current;
        var frames = new Frames();
        SynchronizationContext.SetSynchronizationContext(frames);
        try
        {
            SlotRoom(frames, false);
            SlotRoom(frames, true);
        }
        finally { SynchronizationContext.SetSynchronizationContext(prev); }
    }

    static void SlotRoom(Frames frames, bool withParty)
    {
        const string key = "slots";
        CoreHelper.BattleRecords.Clear(); CoreHelper.Fights.Clear();
        RuntimeModLoader.LoadedMods.Clear();
        foreach (string name in withParty ? new[] { "BusCombat", "RienPartner", "DuoActionSlot" } : new[] { "DuoActionSlot" })
            RuntimeModLoader.LoadedMods.Add(new Loaded { Id = "cupofchino." + name });
        var rules = new Schema(Array.Empty<Rule>(), (byte)(withParty ? 33 : 32));
        rules.CheckPlan = p => Combat.Validate(p, _ => {}, false, false, withParty ? Cast.Index : Cast.None);
        var f = new BattleFightContent { Key = key, EnterRoomFinish = true, CurrentPhase = EFightPhase.ActionStage };
        CoreHelper.BattleRecords.Add(key, new GameBattleRecord { RecordKey = key, Players = roles.ToList() });
        CoreHelper.Fights.Add(key, f);
        var enemy = new BattleRole { Key = "target1", BattleRecordKey = key, IsAlly = false };
        var enemy2 = new BattleRole { Key = "target2", BattleRecordKey = key, IsAlly = false };
        f.CurWaveEnemies.AddRange(new[] { enemy, enemy2 });
        BattleRole Add(string name, int speed, bool awake = true, string owner = null)
        {
            BattleRole a = owner == null ? new HeroRoleData() : new PartnerRoleData { ConfigId = 886101 };
            a.Key = name; a.Controller = owner ?? name; a.BattleRecordKey = key; a.Speed = speed;
            a.Traits = new() { new Trait { Id = 882001, CurrentState = awake ? ETraitState.Wake : ETraitState.Sleep } };
            a.BattleSkills.AddRange(new[] { 1, 2, 3 }.Select(i => new BattleSkillData { RoleKey = name, Id = i, SourceKey = name + i }));
            a.MagicSkills.Add(new BattleSkillData { Id = 110, SourceKey = name + "m" });
            f.Allies.Add(a); return a;
        }
        var host = Add("alice", 300);
        var remote = Add("ben", 100);
        var single = Add("coco", 400, false);
        var partner = Add("partner", 325, true, "alice");
        CoreHelper.BattleHeroInfo = host;
        var ctx = new ModContext();
        var e = new Entry();
        MultiplayerNetworkManager.Instance = new MultiplayerNetworkManager();
        var peers = new Dictionary<ulong, Replica>();
        bool dropInput = false;
        int dropped = 0;
        foreach (int i in new[] { 1, 2 })
        {
            ulong id = i == 1 ? 3UL : 7UL;
            peers[id] = new Replica(key, roles[i], roles, rules, () => rules.Capture(null),
                p =>
                {
                    if (dropInput && p.Type == Kind.Input) { dropped++; return; }
                    ctx.In(id, p.Encode());
                }, _ => {});
        }
        ctx.Out = (to, bytes) => peers[to].Receive(0, Packet.Decode(bytes), Time.realtimeSinceStartup);
        void Wait(int steps = 4)
        {
            for (int i = 0; i < steps; i++)
            {
                Time.realtimeSinceStartup += .3f;
                ctx.Tick(); ctx.Late(); frames.Next();
            }
        }
        int Token(BattleRole role) => PartyCards.Token(role.Key);
        View Mine() => Sync.Local(key);
        SlotView Row(BattleRole role)
        {
            var view = role == remote ? peers[3].Current : Mine();
            if (view == null || !SlotView.Try(view.Personal(6), f.Round, Token(role), out var row))
                throw new Exception("多槽未就绪 " + role.Key + " " + string.Join("/", ctx.Log));
            return row;
        }
        BattleActiveBehaviorData Draft(BattleRole role, int id, BattleRole t = null)
        {
            var skill = (id < 0 ? role.MagicSkills : role.BattleSkills).First(x => x.Id == Math.Abs(id));
            return role.CurrentBehaviourData = new BattleActiveBehaviorData { Self = role,
                ActionType = id < 0 ? EBattleActionType.Magic : EBattleActionType.Attack,
                TargetSelectType = ETargetSelect.Enemy_Single, TargetsKey = new() { (t ?? enemy).Key },
                BattleSkillData = id < 0 ? null : skill, MagicData = id < 0 ? skill : null,
                BattleSkillDataSourceKey = id < 0 ? null : skill.SourceKey, MagicDataSourceKey = id < 0 ? skill.SourceKey : null };
        }
        int[] Put(BattleRole actor, int card = -1)
        {
            var act = SavedAction.Capture(actor);
            return Row(actor).Command(1, act.Id, act.Stamp, card);
        }
        void Send(BattleRole role, int[] data)
        {
            bool ok = role == remote ? peers[3].Submit(6, data) : Sync.Submit(key, 6, data);
            if (!ok) throw new Exception("输入通道忙");
            Wait();
        }
        void Next()
        {
            f.Round++; f.CurrentPhase = EFightPhase.ActionStage;
            f.ActionSelectedRoles.Clear(); f.Executions.Clear(); f.AfterAction = null;
            f.Starts = f.Ends = f.Checks = 0; f.Stop = false; f.BattleRecord.NextWave = false;
            host.Speed = 300; host.IsDeath = false; host.Sealed = 0; enemy.IsDeath = false;
            Wait(6);
        }
        bool Run(BattleRole actor, Action<BattleActiveBehaviorData> end = null)
        {
            f.CurrentPhase = EFightPhase.ResultStage;
            ModHooks.Fire("RoundStart", null, new object[] { actor }).GetAwaiter().GetResult();
            return f.Execute(actor, end).GetAwaiter().GetResult();
        }
        e.OnLoad(ctx);
        Wait(12);
        if (!withParty)
        {
            Draft(host, 1);
            var locked = new UIBattlePanel { _ordinaryReadyRequestPending = true };
            locked.Confirm().GetAwaiter().GetResult();
            locked._ordinaryReadyRequestPending = false;
            locked._isEditingTargets = true;
            locked.Confirm().GetAwaiter().GetResult();
            locked._isEditingTargets = false;
            locked._curActionType = EBattleActionType.Throw;
            locked.Confirm().GetAwaiter().GetResult();
            Test(locked.NativeClicks == 3 && Row(host).Used == 0, "准备请求中、编辑目标、投掷交回官方逻辑");
            Send(host, Put(host));
            Draft(host, 3);
            Test(Run(host) && f.Executions.SequenceEqual(new[] { 1, 3 }) && Mine().Personal(4).Length == 0,
                "单独启用多行动槽，无需加载角色、心、领域或箭头");
            f.IsFightOver = true; Wait(); e.OnUnload();
            CoreHelper.BattleHeroInfo = null;
            return;
        }
        Test(Row(host).Total == 3 && Row(remote).Total == 2 && Row(partner).Total == 3 &&
            peers[7].Current.Personal(6).Length == 0, "调查员、伙伴按速度与唯一操作者独立分槽");
        CoreHelper.BattleHeroInfo = partner;
        Test(LocalSelection.Mine(f, partner, host.Key) && !LocalSelection.Mine(f, partner, remote.Key) &&
            !LocalSelection.Mine(f, remote, host.Key) && !LocalSelection.Mine(f, enemy, host.Key),
            "本机操控的伙伴可预览，其他玩家和敌人不显示草稿");
        CoreHelper.BattleHeroInfo = host;
        Test(!LocalSelection.Mine(f, partner, host.Key), "切回调查员后不再显示伙伴预选");
        Draft(remote, 1);
        var peer = peers[3];
        dropInput = true;
        Test(peer.Submit(SlotView.Channel, Put(remote)), "模拟单向丢包");
        int serial = peer.LastSubmitted;
        var session = peer.Current.Session;
        peer.LimitPending(session, serial, Time.realtimeSinceStartup + 5);
        Wait(5); peer.Tick(Time.realtimeSinceStartup);
        Test(dropped == 2, "超时前仍可重发暂存");
        Wait(13); dropInput = false;
        peer.Tick(Time.realtimeSinceStartup); Wait();
        Test(Row(remote).Used == 0 && peer.Submit(SlotView.Channel, Put(remote)), "超时后不再重发旧操作，新提交不受阻");
        peer.LimitPending(session, serial, 0);
        peer.LimitPending(Guid.NewGuid(), peer.LastSubmitted, 0);
        Test(!peer.Submit(SlotView.Channel, Put(remote)), "过期操作不能释放另一序号或另一会话的提交");
        Wait();
        Test(Row(remote).Used == 1, "新暂存只执行一次");
        Send(remote, Row(remote).Command(-1));

        var delayed = new UIBattlePanel();
        Draft(host, 1);
        var gate = new TaskCompletionSource<bool>();
        GameRoleCommand.HoldSnapshot = gate.Task;
        var syncing = delayed.Confirm();
        Wait(18);
        Test(syncing.IsCompletedSuccessfully && Row(host).Used == 0, "原生选招同步未返回也能在五秒后结束等待");
        GameRoleCommand.HoldSnapshot = null;
        var replacementDraft = Draft(host, 2);
        gate.SetResult(true); Wait();
        Test(host.CurrentBehaviourData == replacementDraft && delayed.Clears == 0 && Row(host).Used == 0,
            "同步迟到不能暂存或清除新招");
        gate = new TaskCompletionSource<bool>();
        GameRoleCommand.HoldSnapshot = gate.Task;
        syncing = delayed.Confirm();
        CoreHelper.BattleHeroInfo = single;
        delayed.Confirm().GetAwaiter().GetResult();
        GameRoleCommand.HoldSnapshot = null;
        gate.SetResult(true); Wait();
        Test(delayed.NativeClicks == 1 && syncing.IsCompletedSuccessfully && Row(host).Used == 0,
            "另一角色的原生确认不受旧等待影响");
        CoreHelper.BattleHeroInfo = host;
        gate = new TaskCompletionSource<bool>();
        delayed.HoldClear = gate.Task;
        syncing = delayed.Confirm();
        Wait(18);
        Test(syncing.IsCompletedSuccessfully && Row(host).Used == 1 && delayed.Clears == 1, "清选回调超时只释放输入，不重复占槽");
        replacementDraft = Draft(host, 3);
        delayed.HoldClear = null;
        gate.SetResult(true); Wait();
        Test(host.CurrentBehaviourData == replacementDraft && delayed.ShowType == UIBattlePanel.EShowType.TargetSelect,
            "清选回调迟到不再切走新目标页");
        Send(host, Row(host).Command(-1));
        host.Speed = 30; Wait();
        Test(Row(host).Total == 3, "行动阶段中途降速不收槽");
        Draft(host, 1);
        var bad = Put(host); bad[6] ^= 1;
        Send(host, bad);
        Test(Row(host).Used == 0, "房主行动与请求指纹不符");
        var valid = Put(host);
        Send(remote, valid);
        Test(Row(host).Used == 0, "跨操作者提交拒绝");
        host.Sealed = 1; Send(host, valid); host.Sealed = 0;
        Test(Row(host).Used == 0, "禁用技能不能占槽");
        var ui = new UIBattlePanel();
        ui.UpdateNextPhaseButton(host);
        host.Sealed = 1;
        int prior = Mine().ProcessedRequest;
        var reject = ui.Confirm(); Wait(20);
        Test(reject.IsCompletedSuccessfully && ui.Clears == 0 && Mine().ProcessedRequest == prior + 3 &&
            host.CurrentBehaviourData != null && Row(host).Used == 0, "拒绝时有界重试并保留原选择");
        var confirm = ui.Confirm(); _ = ui.Confirm();
        Wait(1); host.Sealed = 0;
        Wait(6); confirm.GetAwaiter().GetResult();
        Test(ui.NativeClicks == 0 && ui.Clears == 1 && host.CurrentBehaviourData == null && Row(host).Used == 1,
            "中间槽收到回执再清空，快速双击只记一次");
        Send(host, valid);
        Test(Row(host).Used == 1 && peers[3].Current.Shared(7).Length == 0, "旧版本不重复存，未就绪不发箭头");
        Test(SlotView.HasArrows(Mine().Personal(7), f.Round) && Mine().Personal(7)[3] == Token(enemy) &&
            peers[3].Current.Personal(7).Length == 0 && !SlotView.HasArrows(Mine().Personal(7), f.Round + 1),
            "未确认的指向只给本人且不可跨轮");
        SlotOverlay.Undo(); Wait(5);
        Test(Row(host).Used == 0 && Mine().Personal(7).Length == 0, "撤回一个已存槽和对应箭头");
        Draft(host, 1);
        Send(host, Put(host));
        Draft(host, -110, enemy2);
        Send(host, Put(host));
        Test(Row(host).Used == 2 && Row(host).Id(1) == -110 && Row(host).Target(1) == Token(enemy2), "多个目标与法术位置");
        var last = Draft(host, 3);
        ui.ShowType = UIBattlePanel.EShowType.TargetSelect;
        ui.Confirm().GetAwaiter().GetResult();
        Test(ui.NativeClicks == 1 && host.CurrentBehaviourData == last, "最终确认仍走原版");
        f.ActionSelectedRoles.Add(host.Key); Wait();
        Test(Mine().Personal(7).Length == 0 && peers[3].Current.Shared(7).Length == 9 && !SlotView.Try(peers[3].Current.Personal(6), f.Round, Token(host), out _),
            "只公开已确认的指向，不发其他操作者的草稿");
        f.Blocked = "ben"; Wait(); Test(Mine() == null, "断线暂停选择");
        f.Blocked = null; Wait(11);
        Test(Row(host).Used == 2 && f.Executions.Count == 0, "同轮重连恢复槽位不执行");
        var callbacks = new List<BattleActiveBehaviorData>();
        Test(Run(host, callbacks.Add) && f.Executions.SequenceEqual(new[] { 1, -110, 3 }) &&
            callbacks.Count == 3 && callbacks[0].Started == 1 && callbacks[1].Started == 1 && callbacks[2] == last,
            "原执行器按顺序处理，额外槽技能轮开始各一次");
        Test(f.Starts == 1 && f.Ends == 1 && f.Checks == 2 && host.CurrentBehaviourData == last, "角色级事件每轮一次，恢复原行动");
        Run(host);
        Test(f.Executions.Count == 3, "网络重入不重复出手");
        Next();
        Draft(remote, 2); var old = Put(remote); Send(remote, old);
        remote.Version++; Wait();
        Test(Row(remote).Used == 0, "原版强制重选版本变更，释放暂存");
        Send(remote, old);
        Test(Row(remote).Used == 0, "重选前请求失效");
        Draft(remote, 2); Send(remote, Put(remote));
        f.ActionSelectedRoles.Add(remote.Key);
        ModHooks.Fire("ServerSetPlayerActionReady", null, new object[] { key, remote.Key, f.Round, 1, false, null },
            () => f.ActionSelectedRoles.Remove(remote.Key)).GetAwaiter().GetResult();
        Wait();
        Test(Row(remote).Used == 0 && peers[7].Current.Shared(7).Length == 0, "撤准备释放旧槽和公开箭头");
        Draft(remote, 2); Send(remote, Put(remote));
        f.ActionSelectedRoles.Add(remote.Key);
        ModHooks.Fire("ServerCancelActionSelectionTransaction", null, new object[] { key, remote.Key, remote.Version },
            () => f.ActionSelectedRoles.Remove(remote.Key)).GetAwaiter().GetResult();
        Wait();
        Test(Row(remote).Used == 0, "两帧之间快速准备再撤回，清空暂存");
        Draft(remote, 2); Send(remote, Put(remote)); Draft(remote, 3);
        Test(Run(remote) && f.Executions.SequenceEqual(new[] { 2, 3 }), "远端角色两槽");
        Next();
        var invalid = Draft(host, 2);
        invalid.TargetsKey[0] = "out-of-battle";
        Send(host, Put(host));
        Test(Row(host).Used == 0, "场外目标不可占用敌方单体攻击槽");
        var item = Draft(host, 1); item.BattleSkillData.IsUseItem = true;
        Test(SavedAction.Capture(host) == null, "物品不复制");
        item.BattleSkillData.IsUseItem = false; item.MagicNoCost = true;
        Test(SavedAction.Capture(host) == null, "免费行动不复制");
        item.MagicNoCost = false;
        SlotOverlay.Finish();
        Test(ui.NativeClicks == 2 && Row(host).Used == 0, "可以提前用原生确认结束");
        Draft(host, 1); Send(host, Put(host)); Draft(host, 2);
        f.AfterAction = x => x.IsDeath = true;
        Test(Run(host) && f.Executions.Count == 1, "死亡停止余槽");
        Next();
        Draft(host, 1); Send(host, Put(host)); Draft(host, 2);
        f.AfterAction = x => f.BattleRecord.NextWave = true;
        Test(Run(host) && f.Executions.Count == 1, "待换波停止余槽");
        Next();
        Draft(host, 1); Send(host, Put(host)); Draft(host, 2);
        f.Stop = true;
        Test(!Run(host) && f.Executions.Count == 1, "官方执行器返回中断不补打");
        Test(!Run(host) && f.Executions.Count == 1, "重复调用仍返回同一个中断结果");
        Next();
        Draft(host, 1); Send(host, Put(host)); Draft(host, 2);
        host.Sealed = 1;
        Test(Run(host) && f.Executions.SequenceEqual(new[] { 2 }), "暂存后被封印仅跳过该槽");
        Next();
        Draft(host, 1); Send(host, Put(host)); Draft(host, 2);
        host.Version++;
        Test(Run(host) && f.Executions.SequenceEqual(new[] { 2 }), "最后一次刷新后变更选择版本，拒绝旧槽");
        Next();
        Draft(host, 1); Send(host, Put(host)); Draft(host, 2); Send(host, Put(host)); Draft(host, 3, enemy2);
        f.AfterAction = x => enemy.IsDeath = true;
        Test(Run(host) && f.Executions.SequenceEqual(new[] { 1, 3 }) && f.Starts == 1 && f.Ends == 1,
            "第二槽单攻目标已死，跳过且不影响其他目标");
        Next();
        Draft(host, 1); Send(host, Put(host)); var final = Draft(host, 2);
        var release = new TaskCompletionSource<bool>();
        BattleActiveBehaviorData.HoldBuild = release.Task;
        int builds = BattleActiveBehaviorData.Builds;
        f.CurrentPhase = EFightPhase.ResultStage;
        var first = ModHooks.Fire("RoundStart", null, new object[] { host });
        var again = ModHooks.Fire("RoundStart", null, new object[] { host });
        var running = f.Execute(host);
        Test(!first.IsCompleted && !again.IsCompleted && !running.IsCompleted && f.Executions.Count == 0,
            "异步重建期间等待同一批次");
        BattleActiveBehaviorData.HoldBuild = null;
        release.SetResult(true); Wait();
        Test(first.IsCompletedSuccessfully && again.IsCompletedSuccessfully && running.IsCompletedSuccessfully &&
            BattleActiveBehaviorData.Builds == builds + 1 && f.Executions.SequenceEqual(new[] { 1, 2 }) &&
            host.CurrentBehaviourData == final, "只重建一次，等待结束后恢复正确的末槽");
        Next();
        Draft(host, 1); Send(host, Put(host)); Draft(host, 2);
        release = new TaskCompletionSource<bool>();
        BattleActiveBehaviorData.HoldBuild = release.Task;
        f.CurrentPhase = EFightPhase.ResultStage;
        var interrupted = f.Execute(host);
        var replacement = Draft(host, 3);
        BattleActiveBehaviorData.HoldBuild = null;
        release.SetResult(true); Wait();
        Test(interrupted.IsCompletedSuccessfully && host.CurrentBehaviourData == replacement &&
            f.Executions.SequenceEqual(new[] { 3 }), "重建期间原版改招，保留新行动且不补打旧槽");
        Next();
        Draft(host, 1); Send(host, Put(host)); Draft(host, 2);
        f.CurrentPhase = EFightPhase.ResultStage;
        ModHooks.Fire("RoundStart", null, new object[] { host }).GetAwaiter().GetResult();
        replacement = Draft(host, 3);
        Test(f.Execute(host).GetAwaiter().GetResult() && host.CurrentBehaviourData == replacement &&
            f.Executions.SequenceEqual(new[] { 3 }), "准备完成后原版改招，放弃旧额外槽");
        Next();
        Draft(host, 1); Send(host, Put(host)); Draft(host, 2);
        f.AfterAction = a => replacement = Draft(a, 3);
        Test(Run(host) && host.CurrentBehaviourData == replacement && f.Executions.SequenceEqual(new[] { 1 }),
            "出手中途更换行动后，旧末槽不可覆盖新指针");
        Next();
        Draft(host, 1); Send(host, Put(host)); final = Draft(host, 2);
        f.CurrentPhase = EFightPhase.ResultStage;
        release = new TaskCompletionSource<bool>();
        BattleActiveBehaviorData.HoldBuild = release.Task;
        var paused = f.Execute(host);
        Sync.Rooms[key].Suspend();
        BattleActiveBehaviorData.HoldBuild = null;
        release.SetResult(true); frames.Next();
        Test(paused.IsCompletedSuccessfully && paused.Result && host.CurrentBehaviourData == final &&
            f.Executions.SequenceEqual(new[] { 2 }), "准备中断线仍由原生执行末槽");
        Wait(11);
        Test(Run(host) && f.Executions.Count == 1, "重连不会重复执行已移交的末槽");
        Next();
        Draft(host, 1); Send(host, Put(host)); Draft(host, 2); Send(host, Put(host)); final = Draft(host, 3);
        f.AfterAction = a => Sync.Rooms[key].Suspend();
        Test(Run(host) && host.CurrentBehaviourData == final && f.Executions.SequenceEqual(new[] { 1, 3 }),
            "额外槽之间断线，剩余额外槽停用，末槽仍执行一次");
        Wait(11);
        Next();
        var other = new BattleFightContent { Key = key, Round = f.Round };
        var reused = new HeroRoleData { Key = host.Key, BattleRecordKey = key };
        other.Allies.Add(reused);
        var fresh = reused.CurrentBehaviourData = new BattleActiveBehaviorData { Self = reused };
        Draft(host, 1); Send(host, Put(host)); Draft(host, 2);
        release = new TaskCompletionSource<bool>();
        BattleActiveBehaviorData.HoldBuild = release.Task;
        f.CurrentPhase = EFightPhase.ResultStage;
        var retired = f.Execute(host);
        CoreHelper.Fights[key] = other;
        BattleActiveBehaviorData.HoldBuild = null;
        release.SetResult(true); frames.Next();
        Test(retired.IsCompletedSuccessfully && reused.CurrentBehaviourData == fresh && f.Executions.Count == 0,
            "重建跨同键读档时不可把旧末槽写给新角色");
        CoreHelper.Fights[key] = f;
        Next();
        Draft(host, 1); Send(host, Put(host)); Draft(host, 2);
        f.AfterAction = a => CoreHelper.Fights[key] = other;
        Test(Run(host) && reused.CurrentBehaviourData == fresh && f.Executions.SequenceEqual(new[] { 1 }),
            "执行中换战时不跨场恢复旧行动");
        CoreHelper.Fights[key] = f;
        Next();
        int[] Hand()
        {
            var packet = Mine().Personal(4);
            int offset = PartyCards.Find(packet, f.Round, Token(partner));
            return packet.Skip(offset + 3).Take(3).ToArray();
        }
        var cards = Hand();
        Draft(partner, cards[2]); Send(partner, Put(partner, 2));
        Test(Hand().SequenceEqual(new[] { cards[0], cards[1], 0 }), "选第二个行动时隐藏已占用的手牌");
        Send(partner, Put(partner, 2));
        Test(Row(partner).Used == 1, "同一张手牌不能装两槽");
        Send(partner, Row(partner).Command(-1));
        Test(Hand().SequenceEqual(cards), "撤回原位返牌");
        Draft(partner, cards[2]); Send(partner, Put(partner, 2)); Draft(partner, cards[0]); Send(partner, Put(partner, 0));
        CoreHelper.BattleHeroInfo = partner;
        ui.ShowType = UIBattlePanel.EShowType.TargetSelect;
        int clicks = ui.NativeClicks;
        Draft(partner, cards[2]);
        ui.Confirm().GetAwaiter().GetResult();
        Test(ui.NativeClicks == clicks + (cards[1] == cards[2] ? 1 : 0), "末槽沿用技能也按剩余同名牌判定");
        Draft(partner, cards[1]); Run(partner); Wait();
        CoreHelper.BattleHeroInfo = host;
        Test(f.Executions.SequenceEqual(new[] { cards[2], cards[0], cards[1] }) && Hand().All(id => id == 0),
            "三个行动绑定指定卡位并各消费一次");
        Next(); Test(Hand().All(x => x > 0), "下一轮补满");
        cards = Hand();
        Draft(partner, cards[1]); Send(partner, Put(partner, 1));
        Draft(partner, 2); partner.Sealed = cards[1]; Run(partner); Wait();
        Test(Hand().SequenceEqual(cards) && f.Executions.SequenceEqual(new[] { 2 }), "封印未打出的槽返还原牌");
        partner.Sealed = 0;
        Test(!ctx.Log.Any(s => s.Contains("失败") || s.Contains("异常")), "多槽日志 " + string.Join("/",ctx.Log));
        f.IsFightOver = true; Wait();
        e.OnUnload();
        CoreHelper.BattleHeroInfo = null;
        Test(ModHooks.Before.Count == 0 && SlotOverlay.Undo == null && !Sync.Rooms.Any(), "退出收回多槽回调、界面与计划");
    }
}
