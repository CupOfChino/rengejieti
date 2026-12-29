using System;
using System.Collections.Generic;
using System.Linq;
using Game;
using ProjectX.Modding;
using UnityEngine;

namespace BusCoop
{
    // 不调用单机框架的启动器、补丁注册器或玩家存档接口。
    public sealed partial class Entry : IProjectXModWithContext
    {
        const string Channel = "battle";
        const string Tag = "[BusCoop] ";
        ModContext context;
        readonly Queue<(ulong sender, byte[] bytes)> inbox = new();
        readonly Dictionary<ulong, int> counts = new();
        readonly HashSet<string> warnings = new(StringComparer.Ordinal);
        float next;
        bool running, server, heart, domain, multi;
        Cast cast;
        ulong endpoint;
        object world;

        public void OnLoad(ModContext ctx)
        {
            if (context != null) return;
            context = ctx;
            try
            {
                ctx.Network.RegisterHandler(Channel, Receive);
                ModLifecycleEvents.OnEnterWorld += Reset;
                ModLifecycleEvents.OnLeaveWorld += Reset;
                ModLifecycleEvents.OnEnterHall += Reset;
                ctx.Host.AddUpdateListener(Update);
                BindKitLookup();
                BindPresentation();
                BindAttackShows();
                Log("0.7.0 协议 " + Wire.Version + "，普通战斗、入本装备、角色特质与招式同步");
            }
            catch { OnUnload(); throw; }
        }

        public void OnUnload()
        {
            var ctx = context;
            if (ctx == null) return;
            RemoveAttackShows();
            RemoveKitLookup();
            RemovePresentation();
            context = null;
            ModLifecycleEvents.OnEnterWorld -= Reset;
            ModLifecycleEvents.OnLeaveWorld -= Reset;
            ModLifecycleEvents.OnEnterHall -= Reset;
            Stop();
            Sync.Clear();
            try { ctx.Host.RemoveUpdateListener(Update); }
            finally { ctx.Network.UnregisterHandler(Channel); }
        }

        void Log(string text) => context?.Logger.Info(Tag + text);
        void Warn(string text)
        {
            if (warnings.Count < 32 && warnings.Add(text)) context?.Logger.Warning(Tag + text);
        }
        void Reset(ModWorldEventArgs evt) => Stop();
        void DiscardMessages()
        {
            lock (inbox) { inbox.Clear(); counts.Clear(); }
        }
        void Stop()
        {
            running = false;
            ClearAttackShows();
            StopKits();
            StopCombat();
            StopPresentation();
            world = null;
            Sync.Rooms.Clear();
            warnings.Clear();
            DiscardMessages();
        }

        // 官方收包回调只入队。消息体受限，单人发包过多不会无限占用游戏线程。
        void Receive(ulong sender, byte[] bytes)
        {
            if (!running || bytes == null || bytes.Length > Wire.MaxBytes || bytes.Length == 0) return;
            lock (inbox)
            {
                counts.TryGetValue(sender, out int count);
                if (count >= 24 || inbox.Count >= 128) return;
                counts[sender] = count + 1;
                inbox.Enqueue((sender, bytes));
            }
        }

        void Send(ulong target, Packet message)
        {
            var data = message.Encode();
            if (target == endpoint) Receive(endpoint, data);
            else if (!context.Network.SendToClient(target, Channel, data, true)) Warn("向参与者发送失败，等待重试");
        }
        void Reply(Packet message)
        {
            var data = message.Encode();
            if (server) Receive(endpoint, data);
            else if (!context.Network.SendToServer(Channel, data, true)) Warn("向房主发送失败，等待重新核对");
        }
        void Drain(double now)
        {
            // 先核对本次战斗和控制权，再处理消息。房主自身也经过相同协议。
            for (int i = 0; i < 128; i++)
            {
                (ulong sender, byte[] bytes) x;
                lock (inbox)
                {
                    if (inbox.Count == 0) break;
                    x = inbox.Dequeue();
                }
                try
                {
                    var p = Packet.Decode(x.bytes);
                    if (!Sync.Rooms.TryGetValue(p.Battle, out var room)) continue;
                    if (!room.Receive(x.sender, p, now)) Warn("已忽略非本轮、非本人或重复消息 " + p.Type);
                }
                catch (Exception e) { Warn("未接纳本次同步数据 " + e.GetType().Name); }
            }
            lock (inbox) counts.Clear();
        }
        void PauseRoom(Room room)
        {
            if (room == null) return;
            room.Suspend();
            if (matches.TryGetValue(room, out var match)) match.ClearDefences();
        }
        void Update()
        {
            float now = Time.realtimeSinceStartup;
            if (now < next || context == null) return;
            next = now + .25f;
            try
            {
                var net = context.Network;
                if (!CoreHelper.IsInNetworkWorld || !net.IsConnected ||
                    (!net.IsClient && !net.IsServer) || !MultiplayerNetworkManager.HasInstance)
                {
                    if (running) Stop();
                    return;
                }
                var current = CoreHelper.World;
                if (current == null) { if (running) Stop(); return; }
                if (!running || server != net.IsServer || net.LocalClientId != endpoint || !ReferenceEquals(world, current))
                {
                    Stop();
                    server = net.IsServer;
                    heart = Loaded("XinEditor");
                    domain = Loaded("CustomBattleBg");
                    cast = PartyCards.Enabled(Loaded);
                    multi = Loaded("DuoActionSlot");
                    endpoint = net.LocalClientId;
                    world = current;
                    running = true;
                    ActivatePresentation();
                    Log(server ? "房主通道已连接" : "玩家通道已连接");
                }
                var manager = MultiplayerNetworkManager.Instance;
                var local = manager.NetworkPlayerId;
                if (cast != Cast.None && !string.IsNullOrEmpty(local))
                    try { TickKits(); }
                    catch (Exception e) { Warn("入本装备检查失败 " + e.GetType().Name); }
                var records = CoreHelper.BattleRecords;
                if (records == null || string.IsNullOrEmpty(local))
                {
                    DiscardMessages();
                    foreach (var room in Sync.Rooms.Values) PauseRoom(room);
                    return;
                }
                var keep = new HashSet<string>(StringComparer.Ordinal);
                foreach (var record in records.Values)
                {
                    if (record == null || string.IsNullOrEmpty(record.RecordKey)) continue;
                    string key = record.RecordKey;
                    if (record.Players == null || record.Players.Count == 0 || record.Players.Count > Wire.MaxSeats ||
                        record.Players.Any(string.IsNullOrEmpty) || record.Players.Distinct().Count() != record.Players.Count)
                    {
                        if (Sync.Rooms.TryGetValue(key, out var paused))
                        {
                            keep.Add(key);
                            PauseRoom(paused);
                        }
                        continue;
                    }
                    var own = record.Players.Contains(local) ? local : null;
                    if (!server && own == null) continue;
                    var fight = CoreHelper.GetFightContent(key);
                    if (!Ordinary(fight) || fight.Round < 0) continue;
                    var players = record.Players.OrderBy(s => s, StringComparer.Ordinal).ToArray();
                    keep.Add(key);
                    Sync.Rooms.TryGetValue(key, out Room room);
                    // 同场名单暂时缩短不是战斗重开。保留原费用和状态记录，等原操作者回来再握手。
                    if (room != null && ReferenceEquals(room.Fight, fight) && fight.Round >= room.Round &&
                        !room.Matches(fight, players, own, fight.Round, server))
                    {
                        PauseRoom(room);
                        continue;
                    }
                    if (room != null && !room.Matches(fight, players, own, fight.Round, server))
                    {
                        Sync.Rooms.Remove(key);
                        room = null;
                    }
                    var owners = server ? Resolve(fight, manager, players, local) : null;
                    var mine = own == null ? null : Find(fight, own);
                    if ((server && owners == null) || (own != null && mine?.Data == null))
                    {
                        PauseRoom(room);
                        Warn("无法核对全员的角色控制权，暂不启用");
                        continue;
                    }
                    bool NeedsKey(BattleRole actor) => actor?.Data?.Traits?.Exists(t =>
                        t != null && ((heart && t.Id == 880901) || (domain && t.Id == 881001))) == true;
                    if (NeedsKey(mine) && string.IsNullOrWhiteSpace(mine.Data.RoleLibraryKey))
                    {
                        PauseRoom(room);
                        Warn("调查员编号未就绪，等待本机配置");
                        continue;
                    }
                    if (room == null)
                    {
                        BattleRole Self() => own == null ? null : Find(fight, own);
                        var schema = CreateSchema(Self);
                        byte[] Capture()
                        {
                            var currentRole = Self();
                            if (currentRole?.Data == null || (NeedsKey(currentRole) &&
                                string.IsNullOrWhiteSpace(currentRole.Data.RoleLibraryKey)))
                                throw new InvalidOperationException("调查员未就绪");
                            var proposal = schema.Capture(currentRole.Data.RoleLibraryKey);
                            var values = schema.Parse(proposal);
                            for (int i = 0; i < values.Length; i++)
                            {
                                bool isHeart = schema.Rules[i].Id == Profiles.Heart;
                                int trait = isHeart ? 880901 : 881001;
                                if (values[i].Length == 0 &&
                                    currentRole.Data.Traits?.Exists(t => t != null && t.Id == trait) == true)
                                    Warn((isHeart ? "心" : "领域") + "未匹配到本机自定义数值，不按姓名补认");
                            }
                            return proposal;
                        }
                        room = new Room(key, fight, fight.Round, players, own, schema,
                            Capture, owners, Send, Reply, Log);
                        Sync.Rooms.Add(key, room);
                    }
                    room.Advance(now, fight.Round, owners);
                    if (mine != null && (heart || domain) && room.Active)
                    {
                        int traits = (heart && mine.Data.GetTraitData(880901) != null ? 1 : 0) |
                            (domain && mine.Data.GetTraitData(881001) != null ? 2 : 0);
                        room.Peer.RefreshMissing(traits, now);
                    }
                    TickCombat(room, fight);
                }
                foreach (var key in Sync.Rooms.Keys.Where(k => !keep.Contains(k)).ToArray())
                {
                    Sync.Rooms.Remove(key);
                    Log("战斗已结束或已重开，回收同步数据");
                }
                PruneCombat();
                Drain(now);
            }
            catch (Exception ex)
            {
                foreach (var room in Sync.Rooms.Values) PauseRoom(room);
                DiscardMessages();
                Warn("同步暂停 " + ex.GetType().Name);
            }
        }
        static BattleRole Find(BattleFightContent fight, string key) =>
            fight.Allies?.Find(x => x != null && x.Key == key && x.BattleRecordKey == fight.Key);

        Dictionary<string, ulong> Resolve(BattleFightContent fight, MultiplayerNetworkManager manager,
            string[] players, string local)
        {
            var result = new Dictionary<string, ulong>(StringComparer.Ordinal);
            foreach (string owner in players)
            {
                var actor = Find(fight, owner);
                if (actor == null || !fight.IsPersistentPlayerRole(actor) || !fight.CanPlayerControlBattleRole(actor, owner))
                    return null;
                long id = owner == local ? (long)endpoint : manager.GetClientIdByPlayerId(owner);
                if (id < 0 || result.ContainsValue((ulong)id) ||
                    (owner != local && (id == (long)endpoint || manager.GetPlayerIdByClientId((ulong)id) != owner ||
                    !manager.NetworkManager.ConnectedClientsIds.Contains((ulong)id))))
                    return null;
                result.Add(owner, (ulong)id);
            }
            return result;
        }
        static bool Loaded(string name) => RuntimeModLoader.LoadedMods.Any(m =>
            string.Equals(m.Id, "cupofchino." + name, StringComparison.OrdinalIgnoreCase));
        Schema CreateSchema(Func<BattleRole> self)
        {
            bool Has(int trait) => self()?.Data?.Traits?.Exists(t => t != null && t.Id == trait) == true;
            var schema = Profiles.Create(Application.persistentDataPath, heart, domain, Has, (byte)((int)cast | (multi ? 32 : 0)));
            schema.CheckPlan = plan =>
            {
                Wire.Check(!multi || (slotHooks && (!server || combatHooks)));
                return Combat.Validate(plan, Warn, heart, domain, cast);
            };
            Log("配置通道 " + schema.Signature.Substring(0, 10) + "，心 " + (heart ? "开" : "关") +
                "，领域 " + (domain ? "开" : "关") + "，角色 " + cast + "，多行动槽 " + (multi ? "开" : "关"));
            return schema;
        }
    }
}
