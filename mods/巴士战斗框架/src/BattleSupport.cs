#if DEP_CURRENT
using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using Game;
using MOD;
using UnityEngine;

namespace BusCombat
{
    using static BattleStatus;

    public sealed class BloodShieldRules
    {
        public readonly int InitialLayers, Armor, RoundRecovery, BindOnHit, BindStatusId;
        public BloodShieldRules(int initialLayers, int armor = 0, int roundRecovery = 0, int bindOnHit = 0,
            int bindStatusId = BattleStatus.BindId)
        {
            if (initialLayers < 0 || initialLayers > 300 || armor < 0 || roundRecovery < 0 || bindOnHit < 0 || bindStatusId <= 0)
                throw new ArgumentOutOfRangeException(nameof(initialLayers));
            InitialLayers = initialLayers;
            Armor = armor;
            RoundRecovery = roundRecovery;
            BindOnHit = bindOnHit;
            BindStatusId = bindStatusId;
        }
    }

    // 剧本只在入场和恢复战斗时绑定规则。层数直接存于游戏 BuffData，不写跨战斗的静态角色表。
    public static partial class BattleSupport
    {
        private const string ArmorKey = "bus97264.shield.armor";
        private const string HpKey = "bus97264.ampule.hp";
        private const string LegacyHpKey = "valenna.reception.ampule.hp";
        private static readonly ConditionalWeakTable<BattleFightContent, Battle> Battles = new();
        private sealed class Battle
        {
            internal readonly Dictionary<BattleRole, Member> Roles = new();
            internal readonly Dictionary<bool, Pool> Teams = new();
            internal bool Closed;
            internal Member For(BattleRole role)
            {
                if (!Roles.TryGetValue(role, out var member)) Roles.Add(role, member = new Member());
                return member;
            }
        }

        private sealed class Member
        {
            internal Pool Pool;
            internal BloodShieldRules Shield;
            internal int LastRecovery = -1, LastHeat = -1;
            internal bool Rescuing, Ended;
            internal Task Binding;
        }

        private static Battle Current(BattleFightContent fight) =>
            fight != null && Battles.TryGetValue(fight, out var battle) && !battle.Closed ? battle : null;

        private static bool Live(BattleFightContent fight) =>
            fight != null && ReferenceEquals(fight, BattleHelper.FightContent) && BattleHelper.IsInBattle &&
            !BattleHelper.GameOptionIsBreak && !fight.IsRestartBattleBreak && !fight.IsGiveUpBattleBreak && !fight.IsFightOver;

        private static Member Find(BattleRole role)
        {
            var battle = Current(BattleHelper.FightContent);
            return role != null && battle != null && battle.Roles.TryGetValue(role, out var m) && !m.Ended ? m : null;
        }

        private static BuffData Raw(BattleRole role, int id) => role?.Data?.BuffList == null ? null : role.GetBuff(id);
        private static BuffData Active(BattleRole role, int id) => Raw(role,id) is { DisableBuff:false } b ? b : null;
        private static void Refresh(BattleRole role)
        {
            if (PrefabSingleton<UIBattlePanel>.HasInstance)
                PrefabSingleton<UIBattlePanel>.Instance.UpdateRoleBuffShow(role);
        }

        private static async Task<BuffData> Set(BattleRole source, BattleRole target, int id, int value)
        {
            var fight = BattleHelper.FightContent;
            if (!Live(fight) || !CanHit(target)) return null;
            var buff = Raw(target, id);
            if (buff == null)
            {
                await Tremor.AddLayers(source ?? target, target, id, Math.Max(1, value), false, null);
                if (!Live(fight) || !CanHit(target)) return null;
                buff = Raw(target, id);
                if (buff == null) throw new InvalidOperationException("无法授予公共状态 " + id);
            }
            buff.CurLayer = value;
            Refresh(target);
            return buff;
        }

        public static Task ResetBarrier(BattleRole source, BattleRole target, int layers) =>
            Set(source, target, BloodBarrierId, Math.Max(0, Math.Min(600, layers)));

        private static int Spend(BattleRole role, BuffData buff, int amount)
        {
            if (buff == null || amount <= 0 || buff.CurLayer <= 0) return 0;
            int paid = Math.Min(buff.CurLayer, amount);
            buff.CurLayer -= paid;
            Refresh(role);
            return paid;
        }

        public static int SpendBarrier(BattleRole role, int amount) =>
            Live(BattleHelper.FightContent) ? Spend(role, Active(role, BloodBarrierId), amount) : 0;

        public static async Task<int> PayBloodCost(BattleRole role, int amount)
        {
            var fight = BattleHelper.FightContent;
            if (!Live(fight) || !CanHit(role) || amount <= 0) return 0;
            int paid = SpendBarrier(role, amount);
            int hp = role.Data.Hp.Value;
            int loss = Math.Min(amount - paid, hp - 1);
            if (loss > 0)
            {
                await LoseHp(role, loss);
                paid += Math.Max(0, hp - role.Data.Hp.Value);
            }
            if (paid > 0 && Live(fight) && role.Model != null)
                role.Model.Hud?.ShowHudNum(paid, role.Model.transform, isHit:true);
            return paid;
        }

        private static Task LoseHp(BattleRole role, int amount) =>
            role.Data.ChangeAttr(true, new ChangeAttrData(ERoleExtraAttribute.CurrentHp, (-amount).ToString()),
                playAnim:false, showChangeTip:false);

        public static Task ConfigureShield(BattleFightContent fight, BattleRole role, BloodShieldRules rules)
        {
            if (rules == null) throw new ArgumentNullException(nameof(rules));
            if (!Live(fight) || !CanHit(role)) return Task.CompletedTask;
            if (Raw(role,885204) != null) throw new InvalidOperationException("先迁移旧鲜血护盾");
            var m = Battles.GetOrCreateValue(fight).For(role);
            if (m.Shield != null)
            {
                var r = m.Shield;
                if (r.InitialLayers != rules.InitialLayers || r.Armor != rules.Armor ||
                    r.RoundRecovery != rules.RoundRecovery || r.BindOnHit != rules.BindOnHit || r.BindStatusId != rules.BindStatusId)
                    throw new InvalidOperationException("同一角色已绑定不同的鲜血护盾规则");
                return m.Binding;
            }
            m.Shield = rules;
            return m.Binding = InstallShield(fight, role, m, rules);
        }

        private static async Task InstallShield(BattleFightContent fight, BattleRole role, Member m, BloodShieldRules rules)
        {
            var existing = Raw(role, BloodShieldId);
            var shield = existing ?? await Set(role, role, BloodShieldId, rules.InitialLayers);
            if (shield == null || !Live(fight) || Find(role) != m) return;
            SyncArmor(role,rules);
            Refresh(role);
        }

        private static void SyncArmor(BattleRole role, BloodShieldRules rules)
        {
            role.Data.Armor.Remove(ArmorKey);
            if (rules.Armor > 0 && Active(role,BloodShieldId) != null)
                role.Data.Armor.Add(ArmorKey,rules.Armor);
        }

        internal static int HeatLoss(int maxHp, int layers) =>
            (int)Math.Min(int.MaxValue, ((long)Math.Max(0,maxHp) * Math.Max(0,layers) + 199) / 200);

        private static async Task HeatEnd(BattleFightContent fight, BattleRole role, BuffData heat)
        {
            int hp = role.Data.Hp.Value;
            int amount = HeatLoss(role.Data.Hp.MaxValue, heat.CurLayer);
            var reference = heat.Config?.IconPathReference;
            if (amount > 0) await LoseHp(role, amount);
            int lost = Math.Max(0, hp - role.Data.Hp.Value);
            if (ReferenceEquals(heat,Raw(role,HeatDeviceId))) await role.RemoveBuff(HeatDeviceId, showChangeTip:false);
            if (lost <= 0 || !Live(fight)) return;
            Sprite icon = null;
            if (reference != null) await reference.GetResLoad((Sprite value) => icon = value);
            if (Live(fight)) Tremor.ShowStatusLoss(role, icon, lost);
        }

        // 旧状态交由原模组处理，只有停用旧结算后的剧本才可在恢复时显式接管。
        public static async Task ImportValennaSave(BattleRole role)
        {
            if (!Live(BattleHelper.FightContent) || !CanHit(role)) return;
            foreach (var pair in new[] { (885432,HeatDeviceId), (885431,BloodBarrierId), (885204,BloodShieldId),
                                         (885207,AmpuleId), (885229,AmpuleId) })
            {
                var old = Raw(role,pair.Item1);
                if (old == null) continue;
                var existing = Raw(role,pair.Item2);
                int count = Math.Max(0,old.CurLayer);
                // 已经部分迁移时绝不相加；安瓿以较少的次数为准，保留耗尽的零层。
                if (existing == null || (pair.Item2 == AmpuleId && count < existing.CurLayer))
                    if (await Set(role, role, pair.Item2, count) == null) return;
                if (ReferenceEquals(old,Raw(role,pair.Item1))) await role.RemoveBuff(pair.Item1,showChangeTip:false);
            }
        }
    }
}
#endif
