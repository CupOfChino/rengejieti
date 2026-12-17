using System;
using System.Collections.Generic;
using Game;
using Game.SkillData;
using MOD;
using GamePlayEvent;

namespace BusCombat
{
    // 每组状态保留自己的表号和存档。底层只安装一次战斗钩子，展示与角色专属规则由注册方提供。
    public class StatusSet
    {
        public readonly int Breath, Tremor, Scorch, Burst, AttackUp, Bind, AttackLevel, Protection, Haste, PowerDown;
        internal readonly int[] Temporary;
        internal readonly int[] Persistent;
        private static readonly Dictionary<int, StatusSet> ById = new();
        internal static readonly StatusSet Standard = new(BattleStatus.BreathId, BattleStatus.TremorId,
            BattleStatus.ScorchTremorId, BattleStatus.TremorBurstId, BattleStatus.AttackUpId, BattleStatus.BindId,
            BattleStatus.AttackLevelId, BattleStatus.ProtectionId, BattleStatus.HasteId, BattleStatus.PowerDownId);
        internal static StatusSet[] All { get; private set; } = new[] { Standard };
        static StatusSet() => Standard.Index();

        protected StatusSet(int breath, int tremor, int scorch, int burst, int attackUp, int bind,
            int attackLevel, int protection, int haste, int powerDown)
        {
            Breath = breath; Tremor = tremor; Scorch = scorch; Burst = burst;
            AttackUp = attackUp; Bind = bind; AttackLevel = attackLevel;
            Protection = protection; Haste = haste; PowerDown = powerDown;
            Temporary = new[] { PowerDown, AttackLevel, Bind, AttackUp, Protection, Haste };
            Persistent = new[] { Breath, Tremor, Scorch };
        }

        private void Index()
        {
            var ids = new HashSet<int>(Temporary);
            ids.UnionWith(Persistent);
            ids.Add(Burst);
            if (ids.Count != 10) throw new ArgumentException("同一状态组内的表号不能重复。");
            foreach (int id in ids)
                if (id <= 0 || ById.ContainsKey(id) ||
                    (this != Standard && id >= BattleStatus.TremorId && id <= BattleStatus.LastId))
                    throw new ArgumentException("状态表号已占用或无效：" + id);
            foreach (int id in ids) ById.Add(id, this);
        }

        public void Register()
        {
            if (Array.IndexOf(All, this) >= 0) return;
            Index();
            var updated = new StatusSet[All.Length + 1];
            Array.Copy(All, updated, All.Length);
            updated[All.Length] = this;
            All = updated;
        }

        internal static StatusSet Find(int id) => ById.TryGetValue(id, out var set) ? set : null;
        internal static bool IsTremor(int id) => Find(id) is { } set &&
            (id == set.Tremor || id == set.Scorch || id == set.Burst);

        public virtual bool AttackSkill(int id) => false;
        public virtual int BattleBonus(DiceResultData dice, List<DiceResultData> rolls, bool opposed) => 0;
        public virtual int ExploreBonus(BattleRole role, CheckDiceData data) => 0;
        public virtual bool Opposed(DiceResultData dice, List<DiceResultData> rolls, bool fallback) => fallback;
        public virtual StatusDamageBonus Bonus(DamageAdditionalData extra, BattleRole source, BattleRole target, DamageData data) => default;
        public virtual int BeforeArmor(int damage, DamageAdditionalData extra) => damage;

        public virtual void RewardBurst(BattleRole source) => StatusHooks.RewardBurst(source);
        public virtual DamageAdditionalData ScorchHit(IBurstFeedback feedback) => new DamageAdditionalData();
        public virtual int PreviewDamage(BattleRole target, int damage, DamageData data, DamageAdditionalData extra) => damage;
        public virtual void Watch(BattleRole target) => TremorBurstDisplay.Watch(target);
        public virtual void TrackStun(BattleRole target, BuffData stun) => TremorBurstDisplay.TrackStun(target, stun);
        public virtual void Refresh(BattleFightContent fight) => TremorBurstDisplay.RefreshCombatants(fight);
        public virtual IBurstFeedback Feedback(BattleRole source, BattleRole target) =>
            new BusCombat.Tremor.BurstFeedback(source, new[] { target });
    }

    public struct StatusDamageBonus
    {
        public int Flat, Outgoing, Incoming;
        public bool Half, ExcludeAttackLevel;
    }

    public interface IBurstFeedback
    {
        bool Expects(BattleRole target);
        bool DeferNumbers { get; }
        void Add(BattleRole target, int increase, int? scorch);
        void FinishTarget(BattleRole target);
    }
}
