using System;
using Game;
using Game.SkillData;
using MOD;

namespace BusCombat
{
    public sealed partial class BusProfile
    {
        // 逐目标、逐段调用。所有作者的加值先汇总，再统一取整。
        public Func<DamageStep, (int Flat, int Permille)> DamageBonus;
        // 独立折扣与减伤，用传入的当前值计算。无关目标须原样返回。
        public Func<DamageStep, int, int> BeforeReduction;
    }

    public struct DamageStep
    {
        public BattleRole Source { get; }
        public BattleRole Target { get; }
        public DamageData Data { get; }
        public DamageAdditionalData Extra { get; }
        // 汇总结果只在 BeforeReduction 时可用。
        public int BaseDamage { get; internal set; }
        public int BonusPermille { get; internal set; }

        public DamageStep(BattleRole source, BattleRole target, DamageData data, DamageAdditionalData extra)
        {
            Source = source;
            Target = target;
            Data = data;
            Extra = extra;
            BaseDamage = BonusPermille = 0;
        }

        public bool IsOrdinaryAttack => Data?.DamageType == EDamageType.Ordinary &&
            Extra is { MagicId: 0, IsDirectDamage: false, MaxHpDamage: false } &&
            (Extra.IsWeaponDamage || Extra.SourceType is EDamageSourceType.BattleSkill or
                EDamageSourceType.Pursuit or EDamageSourceType.StrickBack) &&
            Source != null && Target != null && Source.IsAlly != Target.IsAlly;

        internal static int Base(int damage, int flat) =>
            (int)Math.Max(0L, Math.Min(int.MaxValue, (long)damage + flat));

        // 手动结算可单独使用。千分数允许 2.5% 等精度，先加固定值，最后只进位一次。
        public static int Calculate(int damage, int flat, int bonusPermille)
        {
            long product = Base(damage, flat) * Math.Max(0L, 1000L + bonusPermille);
            return (int)Math.Min(int.MaxValue, (product + 999) / 1000);
        }
    }
}
