using System.Collections.Generic;

namespace BusCoop
{
    // 个人通道保留有序额外槽，末槽始终是游戏自己的行动。公共通道只发布已就绪者的指向。
    internal readonly struct SlotView
    {
        internal const byte Channel = 6, Arrows = 7;
        internal const int Width = 13, ArrowWidth = 4;
        internal readonly int Round, Token, Total, Revision, Version, Used;
        readonly int[] packet;
        readonly int at;
        SlotView(int[] data, int start)
        {
            packet = data;
            at = start;
            Round = data[0]; Token = data[start]; Total = data[start + 1];
            Revision = data[start + 2]; Version = data[start + 3]; Used = data[start + 4];
        }
        internal int Id(int i) => packet[at + 5 + 4 * i];
        internal int Target(int i) => packet[at + 6 + 4 * i];
        internal int Card(int i) => packet[at + 7 + 4 * i];
        internal int Stamp(int i) => packet[at + 8 + 4 * i];
        internal bool Another => Total > Used + 1;
        internal static bool HasArrows(int[] packet, int round) => packet?.Length > 1 &&
            packet[0] == round && (packet.Length - 1) % ArrowWidth == 0;
        internal static int Count(bool awake, int speed) => !awake || speed < 100 ? 1 : speed < 300 ? 2 : 3;
        internal static bool Try(int[] data, int round, int token, out SlotView row)
        {
            row = default;
            if (token == 0 || data == null || data.Length < 1 || data[0] != round || (data.Length - 1) % Width != 0) return false;
            for (int i = 1; i < data.Length; i += Width)
            {
                if (data[i] != token) continue;
                row = new SlotView(data, i);
                return row.Total is 2 or 3 && row.Used >= 0 && row.Used < row.Total && row.Revision >= 0;
            }
            return false;
        }
        internal int[] Command(int op, int id = 0, int stamp = 0, int card = -1) =>
            new[] { Round, Token, Revision, Version, op, id, stamp, card };
        internal static int Fingerprint(int id, string source, int type, int mode, IEnumerable<string> targets)
        {
            int stamp = unchecked(((id * 31 + PartyCards.Token(source)) * 31 + type) * 31 + mode);
            foreach (var key in targets) stamp = unchecked(stamp * 31 + PartyCards.Token(key));
            return stamp;
        }
    }
}
