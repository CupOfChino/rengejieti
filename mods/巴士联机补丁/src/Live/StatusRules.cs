using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using Game;
using Game.SkillData;
using MOD;
using ProjectX.Modding;
using IndexRules = RienPartner.Rules;

namespace BusCoop
{
    public sealed partial class Entry
    {
        // 用内层入口保证即使原生攻击排队，拍到的也是这一击开始时的状态。
        readonly ConditionalWeakTable<object[], Combat.StatusHit> statusHits = new();
        bool RegisterStatusRules()
        {
            const string actor = "Game.BattleRole";
            return ModHooks.Register(actor, "OnHitCore", prefix: BeginStatusHit, postfix: FinishStatusHit,
                parameterTypeNames: new[] { actor, "System.Int32", "MOD.DamageData", "DamageAdditionalData",
                    "MOD.DamageSourceRecord", "BattleSkillEffectLogData", "UnityEngine.Events.UnityAction",
                    "Game.BattleSettlementContext", "System.Int32", "System.Boolean" }, owner: HooksOwner) &&
                ModHooks.Register(actor, "SetDamage", prefix: FinalDamage, postfix: null,
                    parameterTypeNames: new[] { "System.UInt32", "System.Boolean", "System.Boolean",
                        "Game.RoleHitData", "Game.BattleSettlementContext" }, owner: HooksOwner);
        }
        bool BeginStatusHit(object self, object[] args, ref object result)
        {
            try
            {
                if (self is BattleRole target && args?.Length >= 5 && args[1] is int damage &&
                    Match(target) is Combat match && match.CanRun && match.InBattle(target))
                {
                    var hit = match.BeginHit(args[0] as BattleRole, target, args[3] as DamageAdditionalData,
                        (args[4] as DamageSourceRecord)?.BattleSkill, ref damage);
                    args[1] = damage;
                    if (hit != null) statusHits.Add(args, hit);
                }
            }
            catch (Exception e) { Warn("受击状态沿用原值 " + e.GetType().Name); }
            return true;
        }
        void FinishStatusHit(object self, object[] args, ref object result)
        {
            if (args == null || !statusHits.TryGetValue(args, out var hit)) return;
            statusHits.Remove(args);
            if (result is Task original) result = Then(original, () => Match(hit.Target) == hit.Combat ?
                hit.Combat.EndHit(hit) : Task.CompletedTask);
        }
        bool FinalDamage(object self, object[] args, ref object result)
        {
            try
            {
                if (self is BattleRole target && args?[0] is uint n && n > 0 &&
                    Match(target) is Combat match && match.CanRun && match.InBattle(target))
                    args[0] = match.FinishDamage(target, n, args[3] as RoleHitData);
            }
            catch (Exception e) { Warn("最终伤害沿用原值 " + e.GetType().Name); }
            return true;
        }
    }

    internal sealed partial class Combat
    {
        const int Concealed = 886151, Wound = 886152, Addiction = 886157;
        const int AttackLevel = 97264006, DefenceDown = 97264013, Vulnerable = 97264017;
        const int Rupture = 97264020;
        readonly Dictionary<BattleRole,int> karmaRound = new(), decayRound = new();
        readonly ConditionalWeakTable<DamageAdditionalData,StatusHit> criticalHits = new();

        internal sealed class StatusHit
        {
            internal Combat Combat;
            internal BattleRole Source, Target;
            internal BuffData BreathBuff, San, Hp;
            internal DamageAdditionalData Roll;
            internal bool Enhanced, Applied;
            internal int SanCount, HpCount, Round;
            internal Guid Session;
            internal bool Current => Combat.CanRun && Combat.fight.Round == Round &&
                Session == Combat.room.Host.AttackSession && Combat.Belongs(Target);
            internal bool Live => Current && Combat.InBattle(Target);
        }

        internal StatusHit BeginHit(BattleRole source, BattleRole target, DamageAdditionalData data,
            BattleSkillData skill, ref int damage)
        {
            bool enemy = InBattle(source) && source.IsAlly != target.IsAlly;
            bool weapon = data?.IsWeaponDamage == true;
            bool action = enemy && (weapon || data?.SourceType is EDamageSourceType.BattleSkill or
                EDamageSourceType.Pursuit or EDamageSourceType.StrickBack);
            bool managed = enemy && team.TryGetValue(source, out var member) && PartyCards.Managed(member.Type, skill?.Id ?? 0);
            if (damage > 0)
            {
                int bonus = 10 * Count(target, Vulnerable) + Count(target, DefenceDown) - Count(target,97264012);
                if (enemy)
                {
                    bonus -= Count(source,97264011);
                    if (weapon || (managed && skill.Id >= 886121)) bonus += Count(source,AttackLevel);
                }
                if (bonus != 0) damage = IndexRules.Scale(damage, 1000 + 10 * bonus);
                if ((cast & Cast.Index) != 0 && enemy)
                {
                    bool Staff(BattleRole x) => WearsWeapon(x,886119,886362) || WearsWeapon(x,886111,886361);
                    if (action && Staff(source))
                        damage = IndexRules.Scale(damage, 1000 + IndexRules.StaffBonus(Count(source,Breath) + Count(target,Sinking)));
                    if (action && Staff(target))
                        damage = IndexRules.Scale(damage, 1000 - 50 * Math.Min(10, Count(target,Breath) + Count(source,Sinking)));
                    if (action && Equipped(target,886115) && Count(source,Order) > 0)
                        damage = IndexRules.Scale(damage,750);
                }
            }
            int breath = enemy && data != null && !data.IsCritical && damage > 0 &&
                (managed || weapon || (action && source.CurrentBehaviourData?.IsAttackAction == true))
                ? Count(source,Breath) : 0;
            int san = Count(target,Sinking), hp = Count(target,Rupture);
            bool critical = breath > 0 && rolls.Next(100) < Math.Min(breath,20) * 5;
            if (!critical && san == 0 && hp == 0) return null;
            var hit = new StatusHit { Combat = this, Target = target, Source = source,
                Round = fight.Round, Session = room.Host.AttackSession, SanCount = san, HpCount = hp,
                San = target.GetBuff(Sinking), Hp = target.GetBuff(Rupture) };
            if (critical)
            {
                hit.BreathBuff = source.GetBuff(Breath);
                hit.Roll = data;
                hit.Enhanced = breath > 10;
                criticalHits.Remove(data);
                criticalHits.Add(data, hit);
            }
            return hit;
        }
        internal uint FinishDamage(BattleRole t, uint value, RoleHitData detail)
        {
            int damage = (int)Math.Min(int.MaxValue, value);
            if (detail?.AddData is DamageAdditionalData data && !data.IsCritical &&
                criticalHits.TryGetValue(data, out var hit) && hit.Live && !hit.Applied &&
                hit.Source == detail.Attacker && hit.Target == t)
            {
                damage = (int)Math.Min(int.MaxValue, ((hit.Enhanced ? 14L : 12L) * damage + 5) / 10);
                hit.Applied = true;
                data.IsCritical = true;
            }
            damage = AfterPursuit(t, damage, detail);
            if (team.TryGetValue(t,out var m) && m.Type == Fighter.Rien && Equipped(t,886112))
            {
                if (Count(t,Wound) > 0) damage = IndexRules.Scale(damage,600);
                else if (Count(t,Concealed) > 0)
                {
                    int available = t.Data.GetRoleExtraAttrValue(ERoleExtraAttribute.CurrentHp) - MaskFloor(t);
                    damage = m.BreakRound >= 0 ? 0 : Math.Min(Math.Max(0,available), IndexRules.Scale(damage,750));
                }
            }
            if ((uint)damage == value) return value;
            if (detail != null) detail.Damage = damage;
            return (uint)damage;
        }
        static async Task ConsumeStatus(BattleRole actor, BuffData b, int n)
        {
            if (b == null || b.DisableBuff || n <= 0 || actor.GetBuff(b.Id) != b) return;
            if (b.CurLayer <= n) await actor.RemoveBuff(b.Id, false, b.SourceKey);
            else await b.ChangeLayer(actor, -n, false, false);
        }
        internal async Task EndHit(StatusHit hit)
        {
            if (hit.Roll != null && criticalHits.TryGetValue(hit.Roll,out var current) && current == hit)
                criticalHits.Remove(hit.Roll);
            if (!hit.Current) return;
            if (hit.Applied && InBattle(hit.Source))
                await ConsumeStatus(hit.Source,hit.BreathBuff,hit.Enhanced ? 2 : 1);
            async Task Impact(BuffData b, int count, bool rupture)
            {
                var target = hit.Target;
                if (!hit.Live || b == null || count <= 0 || target.GetBuff(b.Id) != b) return;
                await ConsumeStatus(target,b,count > 10 ? 3 : 1);
                if (!hit.Live) return;
                int loss = 1 + (count - 1) / (count > 10 ? 3 : 4);
                if (rupture) await Change(target,ERoleExtraAttribute.CurrentHp,-loss);
                else if (target.Data.RoleType is ERoleType.Human or ERoleType.Investigator or ERoleType.Partner)
                    await Change(target,ERoleExtraAttribute.CurrentSan,-loss);
                else await target.SetDamage((uint)loss);
            }
            await Impact(hit.San,hit.SanCount,false);
            await Impact(hit.Hp,hit.HpCount,true);
        }

        async Task PrepareKarma()
        {
            int round = fight.Round;
            var roles = fight.Allies.Cast<BattleRole>().Concat(fight.CurWaveEnemies.Cast<BattleRole>()).ToArray();
            foreach (var a in roles)
            {
                if (!CanRun || fight.Round != round) return;
                if (!InBattle(a) || (karmaRound.TryGetValue(a,out int seen) && seen == round)) continue;
                karmaRound[a] = round;
                int count = Count(a,Karma);
                if (count < 10) continue;
                await Effects.Layers("bus.round.",a,a,DefenceDown,count/10);
                if (CanRun && fight.Round == round) await Effects.Layers("bus.round.",a,a,Vulnerable,count/20);
            }
        }
        async Task EndStatusRound(BattleRole a, int round)
        {
            if (a == null || (decayRound.TryGetValue(a,out int last) && last >= round)) return;
            decayRound[a] = round;
            if (team.TryGetValue(a,out var m) && m.Type == Fighter.Rien) CheckMask(m,round);
            await Effects.Release("bus.round.",a);
            if (CanRun && round == fight.Round && InBattle(a)) await ConsumeStatus(a,a.GetBuff(Breath),1);
        }
        static int MaskFloor(BattleRole a) => IndexRules.Threshold(a.Data.GetRoleExtraAttrMaxValue(ERoleExtraAttribute.CurrentHp));
        void CheckMask(Member m, int round)
        {
            var a = m.Actor;
            if (m.BreakRound < 0 && Count(a,Concealed) > 0 && Equipped(a,886112) &&
                a.Data.GetRoleExtraAttrValue(ERoleExtraAttribute.CurrentHp) <= MaskFloor(a))
                m.BreakRound = round;
        }
        async Task ReleaseMask(Member m)
        {
            var a = m.Actor;
            string key = skillSource + ".mask";
            if (SameWorld() && a.Data?.HpBottomLimit?.SourceKey == key)
                await a.Data.RemoveHpBottomLimit(key);
        }
        async Task PrepareMask(Member m,int round)
        {
            var a = m.Actor;
            if (m.MaskRound == round) { CheckMask(m,round); return; }
            bool Live() => CanRun && fight.Round == round && Active(m);
            if (m.MaskRound >= 0 && m.BreakRound < 0) CheckMask(m,m.MaskRound);
            m.MaskRound = round;
            if (Equipped(a,886113)) await Change(a,ERoleExtraAttribute.CurrentHp,1);
            if (!Live()) return;
            if (!Equipped(a,886112))
            {
                m.Waiting = 0;
                m.BreakRound = -1;
                await ReleaseMask(m);
                await Effects.Release(m.Scope+"mask.");
                return;
            }
            bool open = Count(a,Wound) > 0 || (m.BreakRound >= 0 && m.BreakRound < round);
            if (open)
            {
                await ReleaseMask(m);
                await Effects.Release(m.Scope+"mask.closed.");
                if (!Live()) return;
                if (Count(a,Wound) == 0) await Effects.Layers(m.Scope+"mask.open.",a,a,Wound,1);
            }
            else
            {
                if (Count(a,Concealed) == 0) await Effects.Layers(m.Scope+"mask.closed.",a,a,Concealed,1);
                if (!Live()) return;
                int hp = a.Data.GetRoleExtraAttrValue(ERoleExtraAttribute.CurrentHp);
                if (hp > 0 && string.IsNullOrEmpty(a.Data.HpBottomLimit?.SourceKey))
                    await a.Data.AddHpBottomLimit(Math.Min(hp,MaskFloor(a)),skillSource+".mask");
                CheckMask(m,round);
            }
            if (!Live()) return;
            await Effects.Layers("bus.round.",a,a,AttackLevel,open ? 6 : 2);
            if (Live()) await Effects.Layers("bus.round.",a,a,DefenceDown,open ? 6 : 2);
            if (!Live() || !open) return;
            await Effects.Layers(null,a,a,103,1);
            if (Live()) await Effects.Layers(null,a,a,104,1);
            if (!Live()) return;
            int charge = Count(a,Hermes);
            var (fill,grant) = IndexRules.PartnerCharge(ref m.Waiting,charge,Count(a,Addiction) > 0);
            if (fill) await Effects.Layers(m.Scope+"hermes.",a,a,Hermes,9-charge);
            if (grant && Live())
            {
                await Effects.Layers(m.Scope+"addiction.",a,a,Addiction,1);
                if (Live()) await Effects.Layers(m.Scope+"karma.",a,a,Karma,5);
            }
        }
    }
}
