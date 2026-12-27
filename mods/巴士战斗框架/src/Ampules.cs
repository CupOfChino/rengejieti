#if DEP_CURRENT
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Game;
using MOD;
using UnityEngine;

namespace BusCombat
{
    using static BattleStatus;

    public sealed class AmpuleRules
    {
        public readonly int InitialLayers, MaxHpBonus;
        public readonly bool Shared, Rescue, RestoreShield, ClearStagger, RequireOtherAlly, BeforeOneHpLock;

        public AmpuleRules(int initialLayers, int maxHpBonus = 0, bool shared = true, bool rescue = true,
            bool restoreShield = false, bool clearStagger = false, bool requireOtherAlly = false, bool beforeOneHpLock = false)
        {
            if (initialLayers < 0 || initialLayers > 9999 || maxHpBonus < 0)
                throw new ArgumentOutOfRangeException(nameof(initialLayers));
            InitialLayers = initialLayers;
            MaxHpBonus = maxHpBonus;
            Shared = shared;
            Rescue = rescue;
            RestoreShield = restoreShield;
            ClearStagger = clearStagger;
            RequireOtherAlly = requireOtherAlly;
            BeforeOneHpLock = beforeOneHpLock;
        }

        internal bool Same(AmpuleRules r) => InitialLayers == r.InitialLayers && MaxHpBonus == r.MaxHpBonus &&
            Shared == r.Shared && Rescue == r.Rescue && RestoreShield == r.RestoreShield && ClearStagger == r.ClearStagger &&
            RequireOtherAlly == r.RequireOtherAlly && BeforeOneHpLock == r.BeforeOneHpLock;
    }

    public static partial class BattleSupport
    {
        private sealed class Pool
        {
            internal BattleRole[] Members;
            internal AmpuleRules Rules;
            internal int Remaining;
            internal Task Binding;
        }

        private static bool HasMax(BattleRole role, string key) =>
            role.Data.Hp?._maxSources?.Exists(entry => entry?.Key == key) == true;

        public static Task ConfigureAmpules(BattleFightContent fight, IEnumerable<BattleRole> beneficiaries, AmpuleRules rules)
        {
            if (rules == null || beneficiaries == null) throw new ArgumentNullException();
            if (!Live(fight)) return Task.CompletedTask;
            var roles = beneficiaries.Distinct().ToArray();
            if (roles.Length == 0) return Task.CompletedTask;
            if (roles.Any(r => r?.Data?.Hp == null || r.IsAlly != roles[0].IsAlly ||
                !(r.IsAlly ? fight.Allies.Contains(r) : fight.CurWaveEnemies.Any(enemy => ReferenceEquals(enemy,r)))))
                throw new ArgumentException("安瓿受益人必须属于当前战斗的同一方");
            var battle = Battles.GetOrCreateValue(fight);
            if (battle.Teams.TryGetValue(roles[0].IsAlly, out var old))
            {
                if (!rules.Same(old.Rules) || !new HashSet<BattleRole>(roles).SetEquals(old.Members))
                    throw new InvalidOperationException("同一阵营已绑定不同安瓿规则或受益人");
                return old.Binding;
            }
            if (roles.Any(r => Raw(r,885207) != null || Raw(r,885229) != null))
                throw new InvalidOperationException("请先停用旧安瓿结算并迁移旧状态");
            // 同队读档取现存最小值，0 表示已经耗尽，不能用初始层数替代。
            var pool = new Pool { Members = roles, Rules = rules, Remaining = rules.InitialLayers };
            foreach (var role in roles)
            {
                if (Raw(role,AmpuleId) is BuffData buff) pool.Remaining = Math.Min(pool.Remaining,Math.Max(0,buff.CurLayer));
                battle.For(role).Pool = pool;
            }
            battle.Teams.Add(roles[0].IsAlly,pool);
            return pool.Binding = InstallAmpules(fight, pool);
        }

        private static async Task InstallAmpules(BattleFightContent fight, Pool pool)
        {
            var rules = pool.Rules;
            foreach (var role in pool.Members)
            {
                if (!Live(fight)) return;
                if (!CanHit(role)) continue;
                int value = rules.Shared ? pool.Remaining :
                    Math.Max(0, Math.Min(rules.InitialLayers,Raw(role,AmpuleId)?.CurLayer ?? rules.InitialLayers));
                if (await Set(role,role,AmpuleId,value) == null || Find(role)?.Pool != pool) continue;
                // 迁移旧存档时沿用已有的 +10 来源，直至战斗结束，避免删后重加导致满血被截断。
                if (HasMax(role,LegacyHpKey) && (rules.MaxHpBonus != 10 || HasMax(role,HpKey)))
                    role.Data.Hp.RemoveMax(LegacyHpKey);
                if (rules.MaxHpBonus > 0 && !HasMax(role,HpKey) && !HasMax(role,LegacyHpKey))
                    await role.Data.ChangeMaxValue(true,rules.MaxHpBonus.ToString(),HpKey,extraAttr:ERoleExtraAttribute.CurrentHp);
                Refresh(role);
            }
        }

        // 存活门槛查询当前友军，不限于领取安瓿的人。召唤物是否领取由传入名单决定。
        private static bool CanRescue(BattleRole role, Member m)
        {
            var fight = BattleHelper.FightContent;
            var pool = m?.Pool;
            if (pool?.Binding?.Status != TaskStatus.RanToCompletion || !pool.Rules.Rescue || m.Rescuing || !Live(fight) || !CanHit(role) ||
                Layers(role,AmpuleId) == 0 || (pool.Rules.Shared && pool.Remaining <= 0)) return false;
            if (!pool.Rules.RequireOtherAlly) return true;
            bool Alive(BattleRole ally) => !ReferenceEquals(ally,role) && CanHit(ally) && ally.Data.Hp.Value > 0;
            return role.IsAlly ? fight.Allies.Any(Alive) : fight.CurWaveEnemies.Any(Alive);
        }

        internal static bool BeforeLastHp(BattleRole role)
        {
            var m = Find(role);
            return m?.Pool?.Rules.BeforeOneHpLock == true && CanRescue(role,m);
        }

        private static bool TryRescue(BattleRole role, ELifeState next, ref Task result)
        {
            if (next is not (ELifeState.Death or ELifeState.SevereWound) || role?.Data?.Hp == null || role.Data.Hp.Value > 0)
                return false;
            var m = Find(role);
            if (m?.Rescuing == true) { result = Task.CompletedTask; return true; }
            if (!CanRescue(role,m)) return false;
            // 生命状态写入前同步占用，首个 await 之前完成扣层和回血，杜绝重伤与死亡各扣一层。
            m.Rescuing = true;
            var pool = m.Pool;
            if (pool.Rules.Shared)
            {
                pool.Remaining--;
                foreach (var other in pool.Members)
                    if (Raw(other,AmpuleId) is BuffData item) item.CurLayer = pool.Remaining;
            }
            else Raw(role,AmpuleId).CurLayer--;
            result = Restore(BattleHelper.FightContent,role,m);
            return true;
        }

        private static async Task Restore(BattleFightContent fight, BattleRole role, Member m)
        {
            try
            {
                var rules = m.Pool.Rules;
                var hp = role.Data.Hp;
                int before = hp.Value;
                hp.Assign(hp.MaxValue - hp._sources.Sum(s => s.Value));
                foreach (var ally in m.Pool.Members) if (ally?.Data != null) Refresh(ally);
                if (role.Data.LifeState == ELifeState.SevereWound) await role.SetLiftState(ELifeState.Healthy);
                if (!Live(fight) || m.Ended) return;
                if (rules.ClearStagger)
                {
                    foreach (var set in StatusSet.All) await Tremor.ClearBurstStun(role,true,set);
                    foreach (int id in new[]{ StunnedId, 108 })
                        if (Raw(role,id) != null) await role.RemoveBuff(id,showChangeTip:false);
                }
                if (!Live(fight) || m.Ended) return;
                if (rules.RestoreShield && m.Shield != null &&
                    await Set(role,role,BloodShieldId,m.Shield.InitialLayers) != null)
                    SyncArmor(role,m.Shield);
                if (!Live(fight) || role.Model == null) return;
                role.Model.PlayRecover();
                role.Model.Hud?.ShowHudNum(hp.Value-before,role.Model.transform,isHit:false);
            }
            finally { m.Rescuing = false; }
        }
    }
}
#endif
