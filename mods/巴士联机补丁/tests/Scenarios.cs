using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Collections.Generic;
using BusCoop;
using UnityEngine;
using ProjectX.Modding;
using Game;

public static partial class Scenarios
{
    static int checks;
    static void Test(bool ok, string label)
    {
        if (!ok) throw new Exception("场景失败 " + label);
        checks++;
    }
    static void Reject(Action test, string label)
    {
        try { test(); }
        catch (Exception e) when (e is IOException || e is InvalidDataException || e is ArgumentException)
            { checks++; return; }
        throw new Exception("未拦截 " + label);
    }
    static Schema schema;
    static string[] roles = { "alice", "ben", "coco" };
    static int actions;
    static readonly string[] keys = { "library-a", "library-b", "library-c" };
    static byte[] Sample(int i) => schema.Capture(keys[i]);

    static void Config()
    {
        var own = schema.Parse(Sample(0));
        Test(own[0][0] == 38 && own[0][1] == 3 && own[0][3] == 50 && own[0][11] == 30, "四类心数值");
        Test(own[1][3] == 1 && own[1][9] == 4, "领域消耗");
        Test(schema.Parse(Sample(1))[0][2] == 2, "同名调查员互不覆盖");
        Test(schema.Parse(Sample(2))[0].Length == 0, "未创建心");
        Test(schema.Parse(schema.Capture("alice")).All(v => v.Length == 0), "禁用姓名回退");
        Test(schema.Parse(schema.Capture(null)).All(v => v.Length == 0), "未绑定时不读全库");
        Test(schema.Parse(schema.Capture("blank"))[1].Length == 0, "空领域");
        Test(schema.Parse(schema.Capture("video"))[1].All(x => x == 0) &&
            schema.Parse(schema.Capture("video"))[1].Length == 10, "纯媒体领域");
        var off = Profiles.Create(Application.persistentDataPath, true, true, t => false);
        Test(off.Parse(off.Capture(keys[0])).All(v => v.Length == 0), "禁用特质");
        foreach (string k in new[] { "invalid", "badCost", "reserved", "duplicate" })
            Reject(() => schema.Capture(k), k);
        var proposals = roles.Select((role, i) => (role, data: Sample(i))).ToDictionary(x => x.role, x => x.data);
        var packed = BattlePlan.Pack(proposals);
        var plan = new BattlePlan(schema, packed);
        Test(plan.Participants == 3 && plan.Definition("ben", 1)[0] == 11, "房间配置");
        Test(plan.Slots("alice", 1).Length == 3 && plan.Slots("alice", 2).Length == 3, "含隐藏状态");
        Test(plan.Slots("alice", 1).Intersect(plan.Slots("ben", 1)).Count() == 0, "相同本地心编号");
        Test(plan.Slots("alice", 2).Intersect(plan.Slots("coco", 2)).Count() == 0, "相同本地领域编号");
        var damage = new BattlePlan(schema, BattlePlan.Pack(new() { ["actor"] = schema.Capture("damage") }));
        Test(damage.Slots("actor", 2).Length == 2, "只计已启用目标的伤害槽");
        Test(plan.Digest == new BattlePlan(schema, BattlePlan.Pack(proposals.Reverse()
            .ToDictionary(x => x.Key, x => x.Value))).Digest, "登记顺序独立");
        int[] copy = plan.Definition("alice", 1);
        copy[0] = 42;
        Test(plan.Definition("alice", 1)[0] == 38, "只读隔离");
        var visible = Encoding.UTF8.GetString(packed);
        foreach (string secret in new[] { "library-", "private", "同名", "不进网络", "song.ogg", "other" })
            Test(!visible.Contains(secret), "排除 " + secret);
        Reject(() => new BattlePlan(Profiles.Create("", false, true, _ => false), packed), "缺少依赖");
        Reject(() => schema.Parse(Sample(0).Concat(new byte[] { 9 }).ToArray()), "配置尾部多数据");
        Reject(() => new BattlePlan(schema, packed.Take(packed.Length - 1).ToArray()), "截断");
        Reject(() => Packet.Decode(new byte[Wire.MaxBytes + 1]), "消息过大");
        Reject(() => Packet.Decode(new byte[] { 99 }), "未知协议");
        Reject(() => BattlePlan.Pack(new()), "空房间");
        Reject(() => Wire.Write(w => Wire.Key(w, "x\n")), "非法角色键");
    }

    static void Transport()
    {
        var ids = new Dictionary<string, ulong> { ["alice"] = 0, ["ben"] = 3, ["coco"] = 7 };
        var down = new List<(ulong target, Packet p)>();
        var up = new List<(ulong sender, Packet p)>();
        var host = new Authority("one", schema, ids, (id, p) => down.Add((id, Packet.Decode(p.Encode()))), _ => {});
        host.ActionRequested = (owner, feature, body) =>
        {
            Test(owner == "ben" && feature == 3 && body.SequenceEqual(new[] { 17, 4 }), "受理身份");
            actions++;
        };
        var peers = roles.Select((role, i) => new Replica("one", role, roles, schema,
            () => Sample(i), p => up.Add((ids[role], Packet.Decode(p.Encode()))), _ => {})).ToArray();
        double now = 1;
        void Cycle()
        {
            down.Clear();
            host.Tick(now, 1);
            foreach (var item in down)
            {
                int i = Array.FindIndex(roles, k => ids[k] == item.target);
                Test(peers[i].Receive(0, item.p, now), "房主投递 " + item.p.Type);
            }
            foreach (var item in up) Test(host.Receive(item.sender, item.p, now), "房主收取 " + item.p.Type);
            up.Clear();
            now++;
        }
        Cycle();
        var old = down[1].p;
        Test(!host.Ready && peers[1].Current == null, "汇总前不可用");
        Test(!peers[1].Receive(7, old, now), "拒绝客户端假冒房主");
        var wrong = new Packet(Kind.Plan, Guid.NewGuid(), "one", "ben", 2,
            BattlePlan.Pack(new() { ["ben"] = Sample(1) }));
        Test(!peers[1].Receive(0, wrong, now), "拒绝伪造名单");
        var mismatched = new Packet(Kind.Plan, Guid.NewGuid(), "one", "ben", 2,
            BattlePlan.Pack(new() { ["alice"]=Sample(0), ["ben"]=Sample(0), ["coco"]=Sample(2) }));
        Test(!peers[1].Receive(0, mismatched, now), "重连仍核对本人值");
        Cycle();
        Test(host.Ready && peers[2].Current == null, "全员回执后方可提交");
        host.Publish(null, 3, new[] { 5, 2 });
        host.Publish("ben", 3, new[] { 111, 112 });
        Cycle();
        Test(peers.All(p => p.Current.Plan.Digest == host.Plan.Digest), "三端摘要");
        Test(peers.All(p => p.Current.Shared(3)[0] == 5), "共享标记");
        Test(peers.Select(p => p.Current.Personal(3).Length).SequenceEqual(new[] { 0, 2, 0 }), "私人手牌");
        Test(!peers[1].Receive(0, down[1].p, now), "拒绝重复快照");
        Test(peers[1].Submit(3, new[] { 17, 4 }), "提交操作");
        var input = up.Single().p;
        Test(!host.Receive(7, input, now), "拒绝代人申请");
        Test(!host.Receive(3, new Packet(Kind.Input, input.Session, "two", "ben", 2, input.Body), now), "不同战斗");
        up.Clear();  // 丢第一次请求
        peers[1].Tick(now + 1);
        Test(up.Single().p.Serial == input.Serial && host.Receive(3, up.Single().p, now), "丢包重传");
        up.Clear();
        down.Clear();
        host.Tick(now, 1); // 丢第一次回执
        peers[1].Tick(now + 3);
        Test(!host.Receive(3, up.Single().p, now + 3) && actions == 1, "重传不重复出手");
        up.Clear();
        now += 3;
        Cycle();
        Test(peers[1].Current.ProcessedRequest == input.Serial && actions == 1, "后续快照补回执");
        Test(peers[1].Submit(3, new[] { 17, 4 }), "确认后继续");
        var late = up.Single().p;
        up.Clear();
        host.Tick(now, 2);
        Test(!host.Receive(3, late, now), "旧回合消息");
        ids["ben"] = 9;
        host.Reconnect(ids);
        Test(!host.Ready && !host.Receive(9, late, now), "旧会话隔离");
        peers[1] = new Replica("one", "ben", roles, schema, () => Sample(1),
            p => up.Add((9, Packet.Decode(p.Encode()))), _ => {});
        Cycle();
        Cycle();
        Test(peers[1].Current.Personal(3)[1] == 112 && actions == 1, "新客户端只恢复结果");
        Test(!peers[0].Receive(0, new Packet(Kind.Offer, old.Session, "one", "alice", 777, old.Body), now), "不回退会话");
        now += 12;
        host.Tick(now, 1);
        foreach (var p in peers) p.Tick(now);
        Test(!host.Ready && peers.All(p => p.Current == null), "掉线超时");
        Test(!peers[0].Submit(3, new[] { 42 }), "未同步禁操作");
    }

    static void GameLoop()
    {
        var ctx = new ModContext();
        var e = new Entry();
        e.OnLoad(ctx);
        var record = new GameBattleRecord { RecordKey = "b1", Players = roles.ToList() };
        CoreHelper.BattleRecords.Add("b1", record);
        var f = new BattleFightContent { Key = "b1" };
        CoreHelper.Fights.Add("b1", f);
        for (int i = 0; i < roles.Length; i++) f.Allies.Add(new BattleRole {
            BattleRecordKey = "b1", Key = roles[i], RoleLibraryKey = keys[i] });
        var peers = new Dictionary<ulong, Replica>();
        foreach (int i in new[] { 1, 2 })
        {
            ulong id = i == 1 ? 3UL : 7UL;
            peers[id] = new Replica("b1", roles[i], roles, schema, () => Sample(i),
                p => ctx.In(id, p.Encode()), _ => {});
        }
        ctx.Out = (to, bytes) => peers[to].Receive(0, Packet.Decode(bytes), Time.realtimeSinceStartup);
        void Wait(int ticks = 1)
        {
            for (int i = 0; i < ticks; i++) { Time.realtimeSinceStartup += .3f; ctx.Tick(); ctx.Late?.Invoke(); }
        }
        RuntimeModLoader.LoadedMods.Add(new Loaded { Id = "cupofchino.AttackTargetVisualizer" });
        RuntimeModLoader.LoadedMods.Add(new Loaded { Id = "cupofchino.XinEditor" });
        RuntimeModLoader.LoadedMods.Add(new Loaded { Id = "cupofchino.CustomBattleBg" });
        Wait();
        Test(Sync.Rooms.Count == 0, "单机不启用");
        CoreHelper.IsInNetworkWorld = true;
        f.IsSpecialBattleActive = true;
        Wait();
        Test(Sync.Rooms.Count == 0, "跳过特殊战");
        f.IsSpecialBattleActive = false;
        f.Allies[0].RoleLibraryKey = "";
        Wait(2);
        Test(Sync.Rooms.Count == 0, "调查员编号到达前不冻结为空");
        f.Allies[0].RoleLibraryKey = keys[0];
        Wait(4);
        Test(Sync.Local("b1") != null && Sync.HostPlan("b1") != null, "房主同时参战 " + string.Join("/", ctx.Log));
        Test(Sync.Publish("b1", "ben", 8, 17, 19) && !Sync.Publish("b1", "other", 8, 123), "接收者限定");
        Wait();
        Test(peers[3].Current.Personal(8).Length == 2 && Sync.Local("b1").Personal(8).Length == 0, "实际发包定向");
        int calls = 0;
        Sync.OnRequest += (b, owner, type, values) => { if (b == "b1" && owner == "alice") calls++; };
        Test(Sync.Submit("b1", 5, 12), "房主走相同入口");
        Wait(2);
        Test(calls == 1, "房主本地回环一次");
        var previous = Sync.Local("b1").Session;
        f.Blocked = "coco";
        Wait();
        Test(Sync.Local("b1") == null && Sync.HostPlan("b1") == null, "控制权异常冻结");
        f.Blocked = null;
        Wait();
        Test(Sync.Local("b1") == null && !Sync.Submit("b1", 5, 12), "重连期间禁止旧手牌");
        Wait(3);
        Test(Sync.Local("b1")?.Session != previous && Sync.Local("b1") != null, "重连新会话");
        f.Round++;
        Wait();
        Test(Sync.Local("b1")?.Round == 2 && !Sync.Rooms["b1"].Matches(f, roles, "alice", 1, true), "回合切换与回退检测");
        var connected = MultiplayerNetworkManager.Instance.ConnectedClientsIds;
        connected.Remove(7);
        Wait();
        Test(Sync.Local("b1") == null && !Sync.Publish("b1", null, 9, 8), "离线时禁用");
        connected.Add(7);
        Wait(4);
        Test(Sync.Local("b1")?.Round == 2, "原角色恢复");
        f.IsRestartBattleBreak = true;
        Wait();
        Test(Sync.Rooms.Count == 0, "战斗重开清空");
        f.IsRestartBattleBreak = false;
        Wait(4);
        Test(Sync.Local("b1") != null && peers[3].Current.Personal(8).Length == 0, "新战不继承手牌");
        PresentationLoop(f, peers, Wait);
        f.IsRestartBattleBreak = true;
        Wait();
        f.IsRestartBattleBreak = false;
        record.Players.Remove("alice");
        foreach (int i in new[] { 1, 2 })
        {
            ulong id = i == 1 ? 3UL : 7UL;
            peers[id] = new Replica("b1", roles[i], record.Players.ToArray(), schema, () => Sample(i),
                p => ctx.In(id, p.Encode()), _ => {});
        }
        f.CurrentPhase = EFightPhase.ActionStage;
        Wait(7);
        Test(Sync.Local("b1") == null && Sync.HostPlan("b1") != null &&
            Sync.Rooms["b1"].Schedule.Owner == "coco" && peers[7].Current.Shared(DomainSchedule.Channel).Length == 2,
            "房主未参战也可调度，跳过非参战人");
        Test(Playback.Files == null && Arrows.Local == null, "未参战房主无画面");
        record.Players = roles.ToList();
        f.CurrentPhase = EFightPhase.None;
        ModLifecycleEvents.OnLeaveWorld(null);
        Test(Sync.Rooms.Count == 0, "退出世界");
        e.OnUnload();
        Test(ctx.In == null && ctx.Tick == null && ctx.Late == null && ModHooks.Bound == null && ModLifecycleEvents.OnEnterWorld == null, "卸载清理");
    }

    static void ClientLoop()
    {
        var ctx = new ModContext { IsServer = false, LocalClientId = 3 };
        var e = new Entry();
        var f = CoreHelper.Fights["b1"];
        f.Round = 1;
        MultiplayerNetworkManager.Instance.NetworkPlayerId = "ben";
        e.OnLoad(ctx);
        var ids = new Dictionary<string, ulong> { ["alice"] = 0, ["ben"] = 3, ["coco"] = 7 };
        var remote = new Dictionary<ulong, Replica>();
        var queue = new Queue<(ulong id, Packet packet)>();
        var server = new Authority("b1", schema, ids, (to, p) =>
        {
            if (to == 3) ctx.In(0, p.Encode());
            else remote[to].Receive(0, p, Time.realtimeSinceStartup);
        }, _ => {});
        foreach (int i in new[] { 0, 2 })
        {
            ulong id = i == 0 ? 0UL : 7UL;
            remote[id] = new Replica("b1", roles[i], roles, schema, () => Sample(i), p => queue.Enqueue((id, p)), _ => {});
        }
        int sent = 0;
        ctx.Out = (to, bytes) =>
        {
            Test(to == 0, "玩家仅投递房主");
            var p = Packet.Decode(bytes);
            if (p.Type == Kind.Submit) sent++;
            queue.Enqueue((3, p));
        };
        void Pump()
        {
            Time.realtimeSinceStartup += .3f;
            server.Tick(Time.realtimeSinceStartup, f.Round);
            ctx.Tick();
            ctx.Late?.Invoke();
            while (queue.Count > 0)
            {
                var msg = queue.Dequeue();
                server.Receive(msg.id, msg.packet, Time.realtimeSinceStartup);
            }
        }
        var oldRole = f.Allies[1];
        oldRole.RoleLibraryKey = "stale";
        Pump(); // 第一封邀请在客户端载入前到达，应由房主重发。
        f.Allies[1] = new BattleRole { Key = "ben", BattleRecordKey = "b1", RoleLibraryKey = keys[1] };
        for (int i = 0; i < 12; i++) Pump();
        Test(server.Ready && Sync.Local("b1")?.Plan.Definition("ben",1)[0] == 11 && sent == 1, "玩家补入并重新读取当前角色");
        Test(Sync.HostPlan("b1") == null && !Sync.Publish("b1", null, 2, 3), "玩家不可自行裁定");
        f.Round++;
        ctx.Tick();
        Time.realtimeSinceStartup += .3f;
        ctx.Tick();
        Test(Sync.Local("b1") == null && !Sync.Submit("b1", 5, 99), "新轮快照未到前禁读旧手牌");
        Pump();
        Test(Sync.Local("b1")?.Round == 2, "收到新轮快照");
        ctx.In(0, new byte[] { 99 });
        Pump();
        Test(ctx.Log.Any(x => x.Contains("未接纳")) && Sync.Local("b1") != null, "无效消息不破坏会话");
        var fixture = Application.persistentDataPath;
        Application.persistentDataPath = receiver;
        f.Allies[0].Buffs[880901] = new BuffData(880901);
        var beforeHint = f.Allies[0].GetBuff(880901).Config;
        int previousHp = f.Allies[0].Net(ERoleExtraAttribute.CurrentHp);
        server.Publish(null, Profiles.Heart, new[] { 1 });
        Pump(); Pump();
        var hint = f.Allies[0].GetBuff(880901).Config;
        Test(!ReferenceEquals(hint, beforeHint) && hint.Des.InputText.Contains("速度+38") &&
            ReferenceEquals(hint.Events, beforeHint.Events) && ReferenceEquals(hint.Arrts, beforeHint.Arrts) &&
            beforeHint.Des == null, "客户端只更新心说明，不执行第二套心属性");
        var domain = new DomainSchedule();
        domain.Begin(server, "alice");
        f.EnterRoomFinish = true;
        Pump();
        Test(ModHooks.Bound == null && Playback.Files == null && Arrows.Local == "ben", "队友只读等待，不装房主回调");
        double stamp = Time.realtimeSinceStartup;
        Test(domain.Accept(server, "alice", new[] { domain.Serial }.Concat(sampleMedia).ToArray(), stamp), "房主分发媒体");
        for (int i = 0; i < 120 && Playback.Files == null; i++) { Pump(); System.Threading.Thread.Sleep(5); }
        Test(f.Allies[0].Net(ERoleExtraAttribute.CurrentHp) == previousHp, "客户端收到领域快照不再扣费");
        Test(Playback.Files != null && Playback.Files.Background == null && Playback.Files.Music.EndsWith("战斗.ogg")
            && Playback.Stamp == stamp, "访客用本机改名曲目，缺背景不影响音乐");
        Test(ctx.Log.Any(x => x.Contains("未匹配背景")) && !ctx.Log.Any(x => x.Contains(".ogg")), "日志不包含文件名");
        Application.persistentDataPath = fixture;
        ctx.IsConnected = false;
        Pump();
        Test(Sync.Rooms.Count == 0 && Playback.Files == null && Arrows.Local == null, "客户端断线回收画面");
        e.OnUnload();
    }

    public static int Run(string root)
    {
        var template = new MOD.BuffTableData { Id = 880901 };
        template.Events.Add(new MOD.BuffEventData { EBuffTrigger = EBuffTriggerType.Stable });
        template.Events.Add(new MOD.BuffEventData { EBuffTrigger = EBuffTriggerType.BeforeRoundStart });
        Singleton<ResManager>.Instance.Items.Add(880901, template);
        foreach (int id in new[] { 880904, 880905, 880906, 881005 })
            Singleton<ResManager>.Instance.Items.Add(id, new MOD.BuffTableData { Id = id });
        Application.persistentDataPath = root;
        schema = Profiles.Create(root, true, true, t => true);
        Config();
        Transport();
        MediaTests();
        Shares().GetAwaiter().GetResult();
        TestDomainRules(root).GetAwaiter().GetResult();
        GameLoop();
        ClientLoop();
        PartyTests();
        TraitTests();
        PhaseTests();
        SupplyTests();
        SlotTests();
        KitScenarios();
        AttackShowTests();
        LateActionTests();
        StatusTests();
        return checks;
    }
}
