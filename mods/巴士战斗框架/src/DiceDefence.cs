using System;

namespace BusCombat
{
    // 每个技能的每个目标各持有一个实例，跨段保留余数。不得在不同目标或不同次出招之间共用。
    public sealed class FollowThrough
    {
        public int Percent { get; }
        public int BurstsLeft { get; private set; }
        private int _carry = 99;

        public FollowThrough(int percent = 10, int maxBursts = 1)
        {
            if (percent < 0 || percent > 100) throw new ArgumentOutOfRangeException(nameof(percent));
            if (maxBursts < 0) throw new ArgumentOutOfRangeException(nameof(maxBursts));
            Percent = percent;
            BurstsLeft = maxBursts;
        }

        public int Damage(int points)
        {
            if (points <= 0) return 0;
            long scaled = (long)points * Percent + _carry;
            _carry = (int)(scaled % 100);
            return (int)(scaled / 100);
        }

        // 调用方仅在确实能引爆时传入可执行次数。空目标和免疫不扣额度。
        public int TakeBursts(int requested, bool canBurst)
        {
            if (!canBurst || requested <= 0) return 0;
            int used = Math.Min(requested, BurstsLeft);
            BurstsLeft -= used;
            return used;
        }
    }

    // 固定防御骰先削原始点数。有教材时延后到百分比减伤之后，两个入口互斥。
    public readonly struct DiceDefence
    {
        public readonly int Guard, Support, ReductionPercent;
        public readonly bool HasManual;
        public DiceDefence(int guard, int? manualCombat = null, int support = 0)
        {
            Guard = Math.Max(0, guard);
            Support = Math.Max(0, support);
            HasManual = manualCombat.HasValue;
            ReductionPercent = Math.Min(50, Math.Max(0, manualCombat ?? 0) / 2);
        }

        public int OnRoll(int points) => HasManual ? points : Math.Max(0, Math.Max(0, points) - Guard);
        public int BeforeDefence(int subtotal)
        {
            if (subtotal <= 0) return subtotal;
            long scaled = ((long)subtotal * (100 - ReductionPercent) + 99) / 100;
            return (int)Math.Max(0L, scaled - Support - (HasManual ? Guard : 0));
        }
    }
}
