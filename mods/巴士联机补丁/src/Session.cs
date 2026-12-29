using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace BusCoop
{
    // 仅保存结果。晚到或重连的玩家恢复这一刻的状态，不重放扣血、扣费等动作。
    internal sealed class States
    {
        readonly SortedDictionary<byte, int[]> values = new();
        internal bool Set(byte id, int[] data)
        {
            Wire.Check(id != 0 && data != null && data.Length <= Wire.MaxValues);
            if (values.TryGetValue(id, out var before) && before.SequenceEqual(data)) return false;
            if (data.Length == 0) return values.Remove(id);
            Wire.Check(values.Count < 8 || values.ContainsKey(id));
            values[id] = (int[])data.Clone();
            return true;
        }
        internal int[] Get(byte id) => values.TryGetValue(id, out var data)
            ? (int[])data.Clone() : Array.Empty<int>();
        internal void Write(BinaryWriter w)
        {
            w.Write((byte)values.Count);
            foreach (var entry in values)
            {
                w.Write(entry.Key);
                Wire.Values(w, entry.Value);
            }
        }
        internal static States Read(BinaryReader r)
        {
            var result = new States();
            int count = r.ReadByte();
            Wire.Check(count <= 8);
            int prev = 0;
            for (int i = 0; i < count; i++)
            {
                byte id = r.ReadByte();
                Wire.Check(id > prev && result.Set(id, Wire.Values(r)));
                prev = id;
            }
            return result;
        }
    }

    public sealed class View
    {
        public BattlePlan Plan { get; }
        public int Round { get; }
        public int Revision { get; }
        public int ProcessedRequest { get; }
        public Guid Session { get; }
        readonly States shared, personal;
        public int[] Shared(byte id) => shared.Get(id);
        public int[] Personal(byte id) => personal.Get(id);
        internal View(Guid session, BattlePlan plan, BinaryReader r)
        {
            Session = session;
            Plan = plan;
            Wire.Check(Wire.Key(r) == plan.Digest);
            Round = r.ReadInt32();
            Revision = r.ReadInt32();
            ProcessedRequest = r.ReadInt32();
            Wire.Check(Round >= 0 && Revision >= 0 && ProcessedRequest >= 0);
            shared = States.Read(r);
            personal = States.Read(r);
        }
    }

    internal sealed class Authority
    {
        internal const double Lease = 10;
        sealed class Seat
        {
            internal ulong Owner;
            internal int Sent, Answer, LastAction, FirstPlan;
            internal double LastSeen;
            internal bool Mismatch;
            internal readonly States Personal = new();
        }
        readonly Dictionary<string, Seat> seats = new(StringComparer.Ordinal);
        readonly Dictionary<string, byte[]> offers = new(StringComparer.Ordinal);
        readonly Schema schema;
        readonly Action<ulong, Packet> send;
        readonly Action<string> log;
        readonly States shared = new();
        readonly string battle;
        byte[] frozen;
        int revision;
        Guid session;
        internal Guid AttackSession => session;
        double nextSend, nextNotice;
        bool dirty;
        internal BattlePlan Plan { get; private set; }
        internal int Round { get; private set; }
        internal bool Ready { get; private set; }
        internal Action<string, byte, int[]> ActionRequested;

        internal Authority(string key, Schema rules, Dictionary<string, ulong> owners,
            Action<ulong, Packet> send, Action<string> log)
        {
            battle = key;
            schema = rules;
            this.send = send;
            this.log = log;
            Wire.Check(owners.Count > 0 && owners.Count <= Wire.MaxSeats &&
                owners.Values.Distinct().Count() == owners.Count);
            foreach (var pair in owners) seats.Add(pair.Key, new Seat { Owner = pair.Value });
            Renew("等待配置");
        }
        void Renew(string reason)
        {
            session = Guid.NewGuid();
            Ready = false;
            nextSend = 0;
            nextNotice = 0;
            if (Plan == null) offers.Clear();
            foreach (var seat in seats.Values)
            {
                seat.Sent = seat.Answer = seat.LastAction = seat.FirstPlan = 0;
                seat.LastSeen = 0;
            }
            log(reason + "，人数 " + seats.Count);
        }
        internal bool SamePlayers(Dictionary<string, ulong> owners) =>
            owners.Count == seats.Count && seats.Keys.All(owners.ContainsKey);

        // 掉线时立即冻结。原角色重连沿用旧定义和状态，只更换通信会话。
        internal void Reconnect(Dictionary<string, ulong> owners)
        {
            Wire.Check(SamePlayers(owners) && owners.Values.Distinct().Count() == owners.Count);
            foreach (var pair in owners) seats[pair.Key].Owner = pair.Value;
            Renew("重连核对");
        }

        internal void Publish(string role, byte feature, int[] data)
        {
            Wire.Check(Ready);
            if (!(role == null ? shared : seats[role].Personal).Set(feature, data)) return;
            revision++;
            dirty = true;
        }
        internal bool Receive(ulong from, Packet p, double now)
        {
            if (p.Session != session || p.Battle != battle || !seats.TryGetValue(p.Seat, out var seat) ||
                seat.Owner != from || seat.Sent == 0) return false;
            if (p.Type == Kind.Input)
            {
                if (!Ready || p.Serial <= seat.LastAction || now - seat.LastSeen > Lease) return false;
                var command = Wire.Read(p.Body, r => (r.ReadInt32(), r.ReadByte(), Wire.Values(r)));
                if (command.Item1 != Round || command.Item2 == 0) return false;
                seat.LastAction = p.Serial;
                dirty = true;
                ActionRequested?.Invoke(p.Seat, command.Item2, command.Item3);
                return true;
            }
            // 玩家只能补齐本席位原来为空的功能。沿用原有战斗、手牌和扣费记录。
            if (p.Type == Kind.Submit && Ready && Plan != null && p.Serial > 0 && p.Serial <= seat.Sent)
            {
                var prior = schema.Parse(offers[p.Seat]);
                var next = schema.Parse(p.Body);
                bool added = false;
                for (int i = 0; i < prior.Length; i++)
                {
                    if (prior[i].Length != 0 && !prior[i].SequenceEqual(next[i])) return false;
                    if (prior[i].Length == 0 && next[i].Length != 0) added = true;
                }
                if (!added) return false;
                var update = new Dictionary<string, byte[]>(offers) { [p.Seat] = (byte[])p.Body.Clone() };
                var packed = BattlePlan.Pack(update);
                var extended = new BattlePlan(schema, packed);
                offers[p.Seat] = update[p.Seat];
                frozen = packed;
                Plan = extended;
                Renew("特质就绪，补充核对");
                return true;
            }
            if (p.Serial <= seat.Answer || p.Serial > seat.Sent) return false;
            if (p.Type == Kind.Submit && Plan == null)
            {
                schema.Parse(p.Body);
                if (offers.TryGetValue(p.Seat, out var first) && !first.SequenceEqual(p.Body)) return false;
                offers[p.Seat] = (byte[])p.Body.Clone();
                seat.Answer = p.Serial;
                if (offers.Count == seats.Count)
                {
                    frozen = BattlePlan.Pack(offers);
                    Plan = new BattlePlan(schema, frozen);
                    log("已汇总，等待全员确认 " + Plan.Digest.Substring(0, 10));
                    nextSend = 0;
                }
                return true;
            }
            if (p.Type != Kind.Ack || Plan == null || seat.FirstPlan == 0 || p.Serial < seat.FirstPlan) return false;
            if (Wire.Read(p.Body, Wire.Key) != Plan.Digest)
            {
                if (!seat.Mismatch) log("规则摘要不符，请核对联机补丁与手选状态的版本");
                seat.Mismatch = true;
                return false;
            }
            seat.Answer = p.Serial;
            seat.LastSeen = now;
            if (!Ready && seats.Values.All(x => x.LastSeen > 0 && now - x.LastSeen <= Lease))
            {
                Ready = true;
                nextSend = 0;
                log("全员规则一致 " + Plan.Digest.Substring(0, 10));
            }
            return true;
        }
        internal void Tick(double now, int round)
        {
            if (Ready && seats.Values.Any(s => now - s.LastSeen > Lease)) Renew("确认超时，重新核对");
            if (Round != round) { Round = round; dirty = true; }
            if (!dirty && now < nextSend) return;
            dirty = false;
            nextSend = now + 2;
            if (!Ready)
            {
                if (nextNotice == 0) nextNotice = now + 12;
                if (now >= nextNotice)
                {
                    int missing = Plan == null ? seats.Count - offers.Count :
                        seats.Values.Count(x => x.LastSeen == 0 || now - x.LastSeen > Lease);
                    log("同步未完成，等待 " + missing + " 人，原版战斗继续");
                    nextNotice = now + 30;
                }
            }
            foreach (var row in seats)
            {
                var seat = row.Value;
                Kind kind = Plan == null ? Kind.Offer : Ready ? Kind.Snapshot : Kind.Plan;
                byte[] payload = kind == Kind.Offer ? Wire.Write(w => Wire.Key(w, schema.Signature)) :
                    kind == Kind.Plan ? frozen : Wire.Write(w =>
                    {
                        Wire.Key(w, Plan.Digest);
                        w.Write(Round);
                        w.Write(revision);
                        w.Write(seat.LastAction);
                        shared.Write(w);
                        seat.Personal.Write(w);
                    });
                if (kind == Kind.Plan && seat.FirstPlan == 0) seat.FirstPlan = seat.Sent + 1;
                send(seat.Owner, new Packet(kind, session, battle, row.Key, ++seat.Sent, payload));
            }
        }
    }

    internal sealed class Replica
    {
        readonly Schema schema;
        readonly string battle, role;
        readonly string[] roster;
        readonly Action<Packet> reply;
        readonly Func<byte[]> local;
        readonly Action<string> log;
        readonly HashSet<Guid> retired = new();
        Guid session;
        byte[] captured;
        byte[] extension;
        int checkedTraits;
        double retryExtension;
        internal void RefreshMissing(int traits, double now)
        {
            if (Current == null || captured == null) return;
            if ((traits & ~checkedTraits) != 0 && extension == null)
            {
                var original = schema.Parse(captured);
                var next = local();
                var values = schema.Parse(next);
                checkedTraits |= traits;
                bool added = false;
                for (int i = 0; i < values.Length; i++)
                {
                    if (original[i].Length != 0 && !original[i].SequenceEqual(values[i])) return;
                    if (original[i].Length == 0 && values[i].Length != 0) added = true;
                }
                if (added) extension = next;
            }
            if (extension == null || now < retryExtension) return;
            retryExtension = now + 1;
            reply(new Packet(Kind.Submit, session, battle, role, serial, extension));
        }
        int serial, request;
        internal int LastSubmitted => request;
        double lastSnapshot, retry, pendingUntil;
        Packet pending;
        BattlePlan plan;
        internal View Current { get; private set; }
        internal Replica(string key, string owner, string[] participants, Schema rules, Func<byte[]> read, Action<Packet> reply, Action<string> log)
        {
            battle = key;
            role = owner;
            roster = participants.OrderBy(x => x, StringComparer.Ordinal).ToArray();
            schema = rules;
            local = read;
            this.reply = reply;
            this.log = log;
        }
        string lastRefusal;
        bool Refuse(string reason)
        {
            if (lastRefusal != reason) log(reason);
            lastRefusal = reason;
            Invalidate();
            return false;
        }
        internal void Invalidate() { Current = null; pending = null; }
        // 界面只可释放自己提交的那一笔，不能取消随后提交的手牌或新会话中的同号请求。
        internal void LimitPending(Guid owner, int serial, double until)
        {
            if (session != owner || pending?.Serial != serial) return;
            if (until <= 0) pending = null;
            else pendingUntil = until;
        }
        internal void Tick(double now)
        {
            if (Current != null && now - lastSnapshot > Authority.Lease)
            {
                Invalidate();
                log("房主确认超时，暂停同步");
            }
            if (pending != null && now >= pendingUntil) pending = null;
            if (pending != null && now >= retry)
            {
                retry = now + 1;
                reply(pending);
            }
        }
        internal bool Submit(byte feature, int[] values)
        {
            if (Current == null || feature == 0 || pending != null) return false;
            var body = Wire.Write(w => { w.Write(Current.Round); w.Write(feature); Wire.Values(w, values); });
            pending = new Packet(Kind.Input, session, battle, role, ++request, body);
            pendingUntil = double.PositiveInfinity;
            retry = lastSnapshot + 1;
            reply(pending);
            return true;
        }
        internal bool Receive(ulong from, Packet p, double now)
        {
            if (from != 0 || p.Battle != battle || p.Seat != role || retired.Contains(p.Session) ||
                (p.Session == session && p.Serial <= serial)) return false;
            bool fresh = p.Session != session;
            byte[] response;
            BattlePlan accepted = plan;
            View next = null;
            if (p.Type == Kind.Offer)
            {
                if (!fresh && plan != null) return false;
                if (Wire.Read(p.Body, Wire.Key) != schema.Signature)
                    return Refuse("配置通道不一致，请核对心、背景、角色、多行动槽及联机补丁版本");
                captured ??= local();
                response = captured;
                accepted = null;
            }
            else if (p.Type == Kind.Plan)
            {
                accepted = new BattlePlan(schema, p.Body);
                if (!accepted.Roles.SequenceEqual(roster) || !accepted.Roles.Contains(role))
                    return Refuse("战斗参与者名单不一致");
                if (plan != null && plan.Digest != accepted.Digest)
                {
                    if (!fresh) return Refuse("本场规则已发生变化");
                    bool added = false;
                    foreach (var name in roster)
                    foreach (var rule in schema.Rules)
                    {
                        var old = plan.Definition(name, rule.Id);
                        var value = accepted.Definition(name, rule.Id);
                        if (old.Length > 0 && !old.SequenceEqual(value)) return Refuse("本场规则已发生变化");
                        if (old.Length == 0 && value.Length > 0) added = true;
                    }
                    if (!added) return Refuse("本场规则已发生变化");
                }
                captured ??= local();
                if (extension != null)
                {
                    var extra = schema.Parse(extension);
                    if (extra.Select((value, i) => value.SequenceEqual(accepted.Definition(role, schema.Rules[i].Id))).All(x => x))
                    {
                        captured = extension;
                        extension = null;
                    }
                }
                var submitted = schema.Parse(captured);
                for (int i = 0; i < submitted.Length; i++)
                    if (!submitted[i].SequenceEqual(accepted.Definition(role, schema.Rules[i].Id)))
                        return Refuse("房主快照和本人配置不符，通道 " + schema.Rules[i].Id);
                response = Wire.Write(w => Wire.Key(w, accepted.Digest));
            }
            else if (p.Type == Kind.Snapshot && !fresh && plan != null)
            {
                next = Wire.Read(p.Body, r => new View(session, plan, r));
                if (Current != null && next.Revision < Current.Revision) return false;
                lastSnapshot = now;
                response = Wire.Write(w => Wire.Key(w, plan.Digest));
            }
            else return false;
            if (fresh)
            {
                if (session != Guid.Empty) retired.Add(session);
                session = p.Session;
                request = 0;
            }
            if (next != null && Current == null) log("已接收房主快照 " + next.Plan.Digest.Substring(0, 10));
            if (next == null || (pending != null &&
                (next.Round != Current?.Round || next.ProcessedRequest >= pending.Serial))) pending = null;
            Current = next;
            plan = accepted;
            serial = p.Serial;
            reply(new Packet(p.Type == Kind.Offer ? Kind.Submit : Kind.Ack, session, battle, role, serial, response));
            return true;
        }
    }
}
