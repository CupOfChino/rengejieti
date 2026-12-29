using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;

namespace BusCoop
{
    // 只有房主能发送 Offer、Plan 和 Snapshot。消息头中的角色标识不能代替发送者校验。
    internal enum Kind : byte { Offer = 1, Submit, Plan, Ack, Snapshot, Input }

    internal static class Wire
    {
        internal const byte Version = 7;
        internal const int MaxBytes = 16384, MaxSeats = 8, MaxValues = 128;
        static readonly Encoding Utf8 = new UTF8Encoding(false, true);
        internal static void Check(bool value)
        {
            if (!value) throw new InvalidDataException("BusCoop 数据不合规");
        }
        internal static byte[] Write(Action<BinaryWriter> encode)
        {
            using var stream = new MemoryStream();
            using var writer = new BinaryWriter(stream, Utf8, true);
            encode(writer);
            writer.Flush();
            Check(stream.Length <= MaxBytes);
            return stream.ToArray();
        }
        internal static T Read<T>(byte[] bytes, Func<BinaryReader, T> decode)
        {
            Check(bytes != null && bytes.Length > 0 && bytes.Length <= MaxBytes);
            using var s = new MemoryStream(bytes, false);
            using var r = new BinaryReader(s, Utf8);
            var value = decode(r);
            Check(s.Position == s.Length);
            return value;
        }
        internal static byte[] Take(BinaryReader r, int n)
        {
            Check(n >= 0 && n <= MaxBytes && n <= r.BaseStream.Length - r.BaseStream.Position);
            return r.ReadBytes(n);
        }
        internal static void Key(BinaryWriter w, string key)
        {
            Check(!string.IsNullOrEmpty(key) && key.Length <= 192 && !key.Any(char.IsControl));
            var bytes = Utf8.GetBytes(key);
            Check(bytes.Length <= 192);
            w.Write((byte)bytes.Length);
            w.Write(bytes);
        }
        internal static string Key(BinaryReader r)
        {
            int length = r.ReadByte();
            Check(length > 0 && length <= 192);
            string value = Utf8.GetString(Take(r, length));
            Check(!value.Any(char.IsControl));
            return value;
        }
        internal static void Values(BinaryWriter w, int[] values)
        {
            Check(values != null && values.Length <= MaxValues);
            w.Write((byte)values.Length);
            foreach (int value in values) w.Write(value);
        }
        internal static int[] Values(BinaryReader r)
        {
            int n = r.ReadByte();
            Check(n <= MaxValues);
            var a = new int[n];
            for (int i = 0; i < n; i++) a[i] = r.ReadInt32();
            return a;
        }
        internal static string Hash(byte[] bytes)
        {
            using var hash = SHA256.Create();
            return BitConverter.ToString(hash.ComputeHash(bytes)).Replace("-", "");
        }
    }

    internal sealed class Packet
    {
        internal readonly Kind Type;
        internal readonly Guid Session;
        internal readonly string Battle, Seat;
        internal readonly int Serial;
        internal readonly byte[] Body;
        internal Packet(Kind type, Guid session, string battle, string seat, int serial, byte[] body)
        {
            Type = type;
            Session = session;
            Battle = battle;
            Seat = seat;
            Serial = serial;
            Body = body;
        }
        internal byte[] Encode() => Wire.Write(w =>
        {
            w.Write(Wire.Version);
            w.Write((byte)Type);
            w.Write(Session.ToByteArray());
            Wire.Key(w, Battle);
            Wire.Key(w, Seat);
            w.Write(Serial);
            w.Write(Body);
        });
        internal static Packet Decode(byte[] bytes) => Wire.Read(bytes, r =>
        {
            Wire.Check(r.ReadByte() == Wire.Version);
            var kind = (Kind)r.ReadByte();
            var session = new Guid(Wire.Take(r, 16));
            string battle = Wire.Key(r), seat = Wire.Key(r);
            int serial = r.ReadInt32();
            Wire.Check(kind >= Kind.Offer && kind <= Kind.Input && session != Guid.Empty && serial > 0);
            return new Packet(kind, session, battle, seat, serial,
                Wire.Take(r, (int)(r.BaseStream.Length - r.BaseStream.Position)));
        });
    }

    // 规则由共享的验证器逐项检查，临时编号只供房间查询，不注册到游戏的全局状态表。
    internal sealed class Rule
    {
        internal readonly byte Id;
        internal readonly Func<string, int[]> ReadLocal;
        internal readonly Func<int[], int> CheckAndCount;
        internal Rule(byte id, Func<string, int[]> readLocal, Func<int[], int> checkAndCount)
        {
            Id = id;
            ReadLocal = readLocal;
            CheckAndCount = checkAndCount;
        }
    }

    internal sealed class Schema
    {
        internal readonly Rule[] Rules;
        internal Func<BattlePlan, string> CheckPlan { get; set; }
        internal readonly string Signature;
        internal Schema(IEnumerable<Rule> rules, byte characters = 0)
        {
            Rules = rules.OrderBy(x => x.Id).ToArray();
            Wire.Check(Rules.Length <= 8 && Rules.Select(x => x.Id).Distinct().Count() == Rules.Length);
            Signature = Wire.Hash(Wire.Write(w =>
            {
                w.Write(Wire.Version);
                w.Write(characters);
                foreach (var rule in Rules) w.Write(rule.Id);
            }));
        }
        internal byte[] Capture(string libraryKey) => Wire.Write(w =>
        {
            Wire.Key(w, Signature);
            foreach (var rule in Rules)
            {
                var values = string.IsNullOrEmpty(libraryKey) ? Array.Empty<int>() : rule.ReadLocal(libraryKey);
                rule.CheckAndCount(values);
                Wire.Values(w, values);
            }
        });
        internal int[][] Parse(byte[] bytes) => Wire.Read(bytes, r =>
        {
            Wire.Check(Wire.Key(r) == Signature);
            var values = new int[Rules.Length][];
            for (int i = 0; i < Rules.Length; i++)
            {
                values[i] = Wire.Values(r);
                int count = Rules[i].CheckAndCount(values[i]);
                Wire.Check(count >= 0 && count <= 16);
            }
            return values;
        });
    }

    public sealed class BattlePlan
    {
        public string Digest { get; }
        public int Participants => definitions.Count;
        readonly Dictionary<string, Dictionary<byte, int[]>> definitions = new(StringComparer.Ordinal);
        readonly Dictionary<string, Dictionary<byte, int[]>> slots = new(StringComparer.Ordinal);
        public string[] Roles => definitions.Keys.OrderBy(x => x, StringComparer.Ordinal).ToArray();
        public int[] Definition(string role, byte feature) => Copy(definitions, role, feature);
        public int[] Slots(string role, byte feature) => Copy(slots, role, feature);
        static int[] Copy(Dictionary<string, Dictionary<byte, int[]>> table, string role, byte feature) =>
            table.TryGetValue(role, out var row) && row.TryGetValue(feature, out var data)
                ? (int[])data.Clone() : Array.Empty<int>();

        internal static byte[] Pack(Dictionary<string, byte[]> data) => Wire.Write(w =>
        {
            Wire.Check(data.Count > 0 && data.Count <= Wire.MaxSeats);
            w.Write((byte)data.Count);
            foreach (string role in data.Keys.OrderBy(x => x, StringComparer.Ordinal))
            {
                Wire.Key(w, role);
                w.Write((ushort)data[role].Length);
                w.Write(data[role]);
            }
        });
        internal BattlePlan(Schema schema, byte[] bytes)
        {
            Digest = Wire.Hash(bytes);
            Wire.Read(bytes, r =>
            {
                int n = r.ReadByte();
                Wire.Check(n > 0 && n <= Wire.MaxSeats);
                string last = null;
                for (int i = 0; i < n; i++)
                {
                    string role = Wire.Key(r);
                    Wire.Check(string.CompareOrdinal(role, last) > 0);
                    last = role;
                    int[][] values = schema.Parse(Wire.Take(r, r.ReadUInt16()));
                    var configs = new Dictionary<byte, int[]>();
                    var ids = new Dictionary<byte, int[]>();
                    for (int j = 0; j < schema.Rules.Length; j++)
                    {
                        var rule = schema.Rules[j];
                        int count = rule.CheckAndCount(values[j]);
                        configs.Add(rule.Id, values[j]);
                        // 按席位与功能保留固定编号。晚到的特质不能挤占其他人的已用来源。
                        ids.Add(rule.Id, Enumerable.Range(1 + (i * 8 + j) * 16, count).ToArray());
                    }
                    definitions.Add(role, configs);
                    slots.Add(role, ids);
                }
                return true;
            });
            string referenced = schema.CheckPlan?.Invoke(this);
            if (!string.IsNullOrEmpty(referenced))
                Digest = Wire.Hash(Encoding.UTF8.GetBytes(Digest + referenced));
        }
    }
}
