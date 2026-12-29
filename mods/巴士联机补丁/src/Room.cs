using System;
using System.Collections.Generic;
using System.Linq;

namespace BusCoop
{
    // 房间通信由游戏线程推进。每一场普通战斗独立持有参与者、手牌等快照。
    public static class Sync
    {
        internal static readonly Dictionary<string, Room> Rooms = new(StringComparer.Ordinal);
        public static event Action<string, string, byte, int[]> OnRequest;
        internal static void Request(string battle, string owner, byte feature, int[] values) =>
            OnRequest?.Invoke(battle, owner, feature, values);
        internal static void Clear() { Rooms.Clear(); OnRequest = null; }

        public static View Local(string battle) =>
            Rooms.TryGetValue(battle, out var room) && room.Active ? room.Peer.Current : null;
        public static BattlePlan HostPlan(string battle) =>
            Rooms.TryGetValue(battle, out var room) && room.Online && room.Host?.Ready == true
                ? room.Host.Plan : null;
        public static bool Submit(string battle, byte feature, params int[] values) =>
            Rooms.TryGetValue(battle, out var room) && room.Active && room.Peer.Submit(feature, values);
        public static bool Publish(string battle, string recipient, byte feature, params int[] values)
        {
            if (!Rooms.TryGetValue(battle, out var room) || !room.Online || room.Host?.Ready != true ||
                (recipient != null && !room.HasPlayer(recipient))) return false;
            room.Host.Publish(recipient, feature, values);
            return true;
        }
    }

    internal sealed class Room
    {
        internal readonly object Fight;
        internal readonly DomainSchedule Schedule = new();
        internal readonly string LocalRole;
        internal readonly Authority Host;
        internal readonly Replica Peer;
        internal bool Online { get; private set; }
        internal System.Threading.Tasks.Task WaitingForPhase;
        internal int Round { get; private set; }
        internal bool Active => Online && (Host == null || Host.Ready) && Peer?.Current?.Round == Round;
        readonly string[] players;
        readonly Action<string> log;
        Dictionary<string, ulong> endpoints;
        internal Room(string key, object fight, int round, string[] players, string localRole, Schema schema,
            Func<byte[]> read, Dictionary<string, ulong> owners, Action<ulong, Packet> send, Action<Packet> reply,
            Action<string> log)
        {
            Fight = fight;
            LocalRole = localRole;
            Round = round;
            this.players = players;
            this.log = log;
            endpoints = owners;
            if (owners != null)
            {
                Wire.Check(owners.Count == players.Length && players.All(owners.ContainsKey));
                Host = new Authority(key, schema, owners, send, log);
                Host.ActionRequested = (role, id, body) => Sync.Request(key, role, id, body);
            }
            if (localRole != null)
            {
                Wire.Check(HasPlayer(localRole));
                Peer = new Replica(key, localRole, players, schema, read, reply, log);
            }
            Online = true;
        }
        internal bool HasPlayer(string role) => Array.IndexOf(players, role) >= 0;
        internal bool Matches(object fight, string[] roster, string localRole, int round, bool server) =>
            ReferenceEquals(Fight, fight) && players.SequenceEqual(roster) &&
            localRole == LocalRole && round >= Round && server == (Host != null);
        internal void Suspend()
        {
            if (Online) log("控制权待核对，暂停同步");
            Online = false;
            Peer?.Invalidate();
        }
        internal void Advance(double now, int round, Dictionary<string, ulong> owners)
        {
            if (WaitingForPhase != null)
            {
                if (!WaitingForPhase.IsCompleted) return;
                WaitingForPhase = null;
            }
            if (Round != round) Peer?.Invalidate();
            Round = round;
            if (Host != null)
            {
                if (owners == null) { Suspend(); return; }
                if (!Online || owners.Any(x => !endpoints.TryGetValue(x.Key, out ulong old) || old != x.Value))
                {
                    Peer?.Invalidate();
                    Host.Reconnect(owners);
                }
                endpoints = owners;
            }
            Online = true;
            Host?.Tick(now, round);
            if (Host != null && !Host.Ready) Peer?.Invalidate();
            Peer?.Tick(now);
        }
        internal bool Receive(ulong from, Packet packet, double now)
        {
            if (!Online) return false;
            if (packet.Type == Kind.Offer || packet.Type == Kind.Plan || packet.Type == Kind.Snapshot)
                return Peer?.Receive(from, packet, now) == true;
            return Host?.Receive(from, packet, now) == true;
        }
    }
}
