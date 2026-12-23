using System;
using System.Collections.Generic;
using System.Linq;

namespace BusCoop
{
    [Flags]
    internal enum Cast : byte { None = 0, Index = 1, Thumb = 2, RienModel = 4, ValennaModel = 8, LucioModel = 16 }
    internal enum Fighter { None, Rien, Valenna, Lucio }

    // 每个演员持有一份。只有房主抽牌。私有快照包含牌位和本轮可见结果，不包含牌池或随机种子。
    internal sealed class PartyCards
    {
        internal const byte Hand = 4, Targets = 5;
        internal const int Execute = 885129, LastSlot = 9;
        internal static readonly int[] Index = Enumerable.Range(886121, 9).ToArray();
        internal static readonly int[] Master = { 885121, 885124, 885127, 885126, 885128 };
        internal static readonly int[] Pupil = { 885301, 885302, 885303, 885304 };
        internal static int[] Deck(Fighter type) => type switch
        {
            Fighter.Rien => Index, Fighter.Valenna => Master, Fighter.Lucio => Pupil, _ => Array.Empty<int>()
        };
        internal static bool Managed(Fighter type, int id) => Array.IndexOf(Deck(type), id) >= 0 ||
            (type == Fighter.Valenna && id is Execute or 885125) || (type == Fighter.Rien && id is >= 886130 and <= 886132);
        internal static Cast Enabled(Func<string,bool> loaded)
        {
            Cast flags = Cast.None;
            if (!loaded("BusCombat")) return flags;
            if (loaded("RienPartner"))
            {
                flags |= Cast.Index;
                if (loaded("RienInvestigator")) flags |= Cast.RienModel;
            }
            if (loaded("ValennaBattle"))
            {
                flags |= Cast.Thumb;
                if (loaded("ValennaInvestigator")) flags |= Cast.ValennaModel;
                if (loaded("LucioInvestigator")) flags |= Cast.LucioModel;
            }
            return flags;
        }
        internal static IEnumerable<int> Skills(Cast flags)
        {
            if ((flags & Cast.Index) != 0)
                foreach (int id in Enumerable.Range(886121, 12)) yield return id;
            if ((flags & Cast.Thumb) != 0)
                foreach (int id in Master.Concat(Pupil).Concat(new[] { Execute, 885125 })) yield return id;
        }
        // 只定位本场角色，房主还会用真实控制权核对，绝不使用姓名和 ConfigId 作为实例键。
        internal static int Token(string key)
        {
            int code = 17;
            if (string.IsNullOrEmpty(key)) return 0;
            foreach (char c in key) code = unchecked(31 * code + c);
            return code == 0 ? 1 : code;
        }

        readonly Queue<int> pool = new();
        readonly Random rng;
        readonly int[] baseCards = new int[3];
        int offset, spent, execution = -1, preferred = -1;
        internal int Round { get; private set; } = -1;
        internal int Marked { get; private set; }
        internal int Ultimate { get; private set; }
        internal readonly Fighter Type;
        internal readonly bool Full;
        internal int Count => Full ? Deck(Type).Length : 3;
        internal PartyCards(Fighter type, bool full, Random random)
        {
            Type = type;
            Full = full;
            rng = random;
        }
        void Refill()
        {
            var batch = new int[9];
            int n = 0;
            for (int tier = 0; tier < 3; tier++)
                for (int i = 0; i < 4 - tier; i++)
                    batch[n++] = Type switch
                    {
                        Fighter.Rien => Index[3 * tier + rng.Next(3)],
                        Fighter.Valenna => tier == 2 ? Master[4] : Master[tier * 2 + (i + (tier == 1 ? offset : 0)) % 2],
                        _ => tier == 1 ? Pupil[1 + (i + offset) % 2] : Pupil[tier == 0 ? 0 : 3]
                    };
            offset ^= 1;
            for (int i = batch.Length; i > 0; i--)
            {
                int pick = rng.Next(i);
                pool.Enqueue(batch[pick]);
                batch[pick] = batch[i - 1];
            }
        }
        internal void Begin(int round, bool hunt, int ultimate)
        {
            if (round <= Round) return;
            if (!Full)
                for (int i = 0; i < 3; i++)
                    if (baseCards[i] == 0 || Spent(i))
                    {
                        if (pool.Count == 0) Refill();
                        baseCards[i] = pool.Dequeue();
                    }
            Round = round;
            spent = Marked = 0;
            preferred = execution = -1;
            Ultimate = Type == Fighter.Rien ? ultimate : 0;
            if (Type == Fighter.Valenna && hunt)
            {
                if (Full) execution = Count;
                else execution = Enumerable.Range(0, 3).OrderBy(i => Array.IndexOf(Master, baseCards[i]) / 2).First();
            }
            if (Type == Fighter.Rien)
            {
                int first = rng.Next(Count), other = rng.Next(Count - 1);
                int second = Ultimate != 0 ? LastSlot : other >= first ? other + 1 : other;
                Marked = (1 << first) | (1 << second);
            }
        }
        internal bool Spent(int slot) => (spent & (1 << slot)) != 0;
        internal int Card(int slot)
        {
            if (slot < 0 || slot > LastSlot || Spent(slot)) return 0;
            if (slot == execution) return Execute;
            if (slot == LastSlot) return Ultimate;
            if (slot >= Count) return 0;
            return Full ? Deck(Type)[slot] : baseCards[slot];
        }
        internal bool Select(int slot, int id)
        {
            if (id == 0 || Card(slot) != id) return false;
            preferred = slot;
            return true;
        }
        internal int Available(int id, int reserved, int hint = -1)
        {
            if (id <= 0) return -1;
            bool Legal(int slot) => Card(slot) == id && (reserved & (1 << slot)) == 0;
            if (hint >= 0) return Legal(hint) ? hint : -1;
            if (Legal(preferred)) return preferred;
            for (int i = 0; i <= LastSlot; i++) if (Legal(i)) return i;
            return -1;
        }
        internal int Spend(int id, int exact = -1)
        {
            if (id <= 0) return -1;
            int chosen = Available(id, 0, exact);
            if (preferred == chosen || exact < 0) preferred = -1;
            if (chosen >= 0 && (!Full || chosen >= Count)) spent |= 1 << chosen;
            return chosen;
        }

        internal const int Width = 13;
        internal void Write(List<int> output, int actor, int reserved = 0)
        {
            output.Add(actor);
            output.Add((int)Type);
            output.Add(Marked);
            for (int i = 0; i <= LastSlot; i++) output.Add((reserved & (1 << i)) == 0 ? Card(i) : 0);
        }
        internal static int Find(int[] packet, int round, int actor)
        {
            if (packet == null || packet.Length < 1 || packet[0] != round || (packet.Length - 1) % Width != 0) return -1;
            for (int j = 1; j < packet.Length; j += Width) if (packet[j] == actor) return j;
            return -1;
        }
    }
}
