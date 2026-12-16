namespace RienPartner
{
    // 每个参战的里恩各一份。消耗大招只清就绪标记，解放和首次就绪记录保留到战斗结束。
    internal sealed class Announcements
    {
        int stages, seen;
        int ready = -1;
        internal int Stage(int stage, bool obtained)
        {
            if (stage < 1 || stage > 3 || obtained != (stage == 3)) return 0;
            int bit = 1 << stage;
            if ((stages & bit) != 0) return 0;
            stages |= bit;
            return 2 + stage;
        }
        internal static int Draw(int before, int after) =>
            after == before + 1 && after >= 1 && after <= 9 ? 9 + after : 0;

        // 角色页的“使用技能”按整招抽一句。就绪、抽取和解放另有独立触发点。
        internal static string[] Attack(int id, bool unmasked) => id switch {
            886127 => new[]{unmasked ? "28" : "19"},
            886128 => new[]{unmasked ? "29" : "20"},
            886129 => new[]{unmasked ? "30" : "21"},
            886130 => new[]{"24","24-01","25"},
            886131 => new[]{"33","34"},
            886132 => new[]{"36","36-01","37","37-01"},
            _ => System.Array.Empty<string>()
        };

        internal int Ready(bool available, int version)
        {
            if (!available) { Consume(); return 0; }
            if (version == ready || version < 0 || version > 2) return 0;
            ready = version;
            int bit = 1 << version;
            bool first = (seen & bit) == 0;
            seen |= bit;
            return version == 2 ? 35 : (version == 0 ? 22 : 31) + (first ? 0 : 1);
        }
        internal void Consume() => ready = -1;
    }
}
