using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Game;
using Game.SkillData;
using MOD;
using ProjectX.Modding;
using Weapons = RienPartner.Rules;

namespace BusCoop
{
    public sealed partial class Entry
    {
        bool RegisterStrikes()
        {
            const string list = "System.Collections.Generic.List`1<", roles = list + "Game.BattleRole>";
            const string type = "BattleActiveBehaviorData", flag = "System.Boolean";
            return ModHooks.Register(type, "ActionEffectProcess", prefix: null, postfix: AfterCheck, owner: HooksOwner,
                parameterTypeNames: new[] { "EDiceResult", roles, flag, flag, "UnityEngine.Events.UnityAction", flag,
                    "BattleSkillEvent.ParamTransmitionData", flag, list + "BattleAttackTargetRoute>", flag }) &&
                ModHooks.Register(type, "ApplyForcedDodgeTargetFilter", prefix: null, postfix: Filtered,
                    owner: HooksOwner, parameterTypeNames: new[] { roles, list + "BeforeAttackEffectOnTargetContext>" });
        }
        void Filtered(object self, object[] args, ref object result)
        {
            if (self is BattleActiveBehaviorData a && args?[0] is List<BattleRole> targets &&
                result is Task<IReadOnlyCollection<string>> task && Match(a.Self) is Combat c && c.Tracks(a.Self))
            {
                var save = c.CaptureFilter(a, targets);
                if (save != null) result = SaveTargets(task, save);
            }
        }
        static async Task<IReadOnlyCollection<string>> SaveTargets(Task<IReadOnlyCollection<string>> task,
            Action<IReadOnlyCollection<string>> save)
        {
            var excluded = await task;
            save(excluded);
            return excluded;
        }
        void AfterCheck(object self, object[] args, ref object result)
        {
            if (self is not BattleActiveBehaviorData a || args?[0] is not EDiceResult die ||
                args[1] is not List<BattleRole> targets || args[2] is true || args[5] is true ||
                result is not Task task || Match(a.Self) is not Combat c || !c.Tracks(a.Self)) return;
            var initial = targets.ToArray();
            var pending = c.AfterResult(a, die, initial);
            if (pending != null) result = Then(task, pending);
        }
    }

    internal sealed partial class Combat
    {
        const int Breath = 97264010, Sinking = 97264016, Tremor = 97264001, Burn = 104;
        sealed class Attack
        {
            internal Member Member;
            internal int Round, Id, Remainder;
            internal BattleSkillData Skill;
            internal BattleRole[] Final;
            internal BattleRole Target;
            internal bool Marked, Resolved, Hit;
        }
        readonly Dictionary<BattleActiveBehaviorData, Attack> attacks = new();
        readonly HashSet<BattleActiveBehaviorData> support = new();
        readonly Dictionary<BattleActiveBehaviorData,int> finished = new();
        internal Action<IReadOnlyCollection<string>> CaptureFilter(BattleActiveBehaviorData a, List<BattleRole> targets)
        {
            if (!attacks.TryGetValue(a, out var strike) || strike.Resolved) return null;
            return excluded =>
            {
                if (!CanRun || strike.Round != fight.Round || strike.Resolved) return;
                strike.Final = targets.Where(t => t != null && excluded?.Contains(t.Key) != true).ToArray();
            };
        }
        internal async Task Action(BattleActiveBehaviorData a, EBattleSkillTrigger trigger)
        {
            if (!CanRun || a.Self == null || !team.TryGetValue(a.Self, out var m) || !Active(m)) return;
            int round = fight.Round;
            if (trigger == EBattleSkillTrigger.ActionStart)
            {
                await Queue(() => BeginAttack(a, m, round));
                return;
            }
            if (trigger != EBattleSkillTrigger.ActionEnd) return;
            BattleRole follow = null;
            await Queue(async () =>
            {
                if (!CanRun || fight.Round != round || !attacks.TryGetValue(a, out var strike)) return;
                attacks.Remove(a);
                finished[a] = round;
                if (strike.Round != round) return;
                if (strike.Id == PartyCards.Execute && strike.Hit) await ConsumeHunt(strike.Target);
                if (strike.Id is >= 886130 and <= 886132)
                {
                    m.Bits = 0;
                    await Effects.Release(m.Scope + "hermes.");
                }
                if (m.Type == Fighter.Valenna && !support.Contains(a))
                    follow = strike.Target ?? a.Targets?.FirstOrDefault(t => Enemy(m.Actor, t));
                if (CanRun) await Targeting();
                PublishParty();
            });
            // Run 会再次调用行动和判定入口。必须离开当前队列后再等子行动，避免自己等待自己。
            if (follow != null && CanRun && round == fight.Round) await Follow(m, follow, round);
        }
        async Task BeginAttack(BattleActiveBehaviorData a, Member m, int round)
        {
            if (!CanRun || fight.Round != round || m.Cards.Round != round || m.LastEnd >= round || !Active(m) ||
                attacks.ContainsKey(a) || (finished.TryGetValue(a, out int done) && done == round) ||
                Owner(m.Actor) != m.Owner) return;
            var skill = a.BattleSkillData;
            int id = skill?.Id ?? 0;
            bool managed = PartyCards.Managed(m.Type, id);
            int slot = -1;
            if (managed)
            {
                if (a.ActionType != EBattleActionType.Attack || skill.Config == null || skill.Config.NeedDamage) return;
                if (id == PartyCards.Execute)
                {
                    var locked = LiveHunt ? prey : consumedRound == round ? spentPrey : null;
                    if (!m.Hunter || !Enemy(m.Actor, locked) || a.Targets?.Contains(locked) != true) return;
                }
                if (!support.Contains(a))
                {
                    slot = m.Cards.Spend(id, BoundHand(m.Actor, a));
                    if (slot < 0) return;
                }
            }
            else if (m.Type != Fighter.Valenna) return;
            var strike = new Attack { Member = m, Round = round, Id = id, Skill = skill,
                Marked = slot >= 0 && (m.Cards.Marked & (1 << slot)) != 0 };
            attacks[a] = strike;
            PublishParty();
            if (!managed) return;
            if (m.Type == Fighter.Rien)
            {
                bool finale = id >= 886130;
                m.Done |= (m.Stage == 0 && strike.Marked) || (m.Stage == 2 && finale);
                int version = id - 886129;
                if (finale && Hearts.Healthy(m.Actor) && m.Actor.Data.GetRoleExtraAttrValue(ERoleExtraAttribute.CurrentSan) > 0) await Change(m.Actor, ERoleExtraAttribute.CurrentSan, -3 * version);
                if (CanRun) await Effects.Layers(m.Scope + "breath.", m.Actor, m.Actor, Breath, finale ? 3 * version : 2);
            }
            else if (id is 885126 or 885127 or 885128 or 885129)
                await Effects.Layers(m.Scope + "breath.", m.Actor, m.Actor, Breath, id == 885126 ? 4 : id == 885127 ? 2 : 3);
        }

        internal Func<Task> AfterResult(BattleActiveBehaviorData a, EDiceResult die, BattleRole[] supplied)
        {
            if (!attacks.TryGetValue(a, out var started)) return null;
            return () => attacks.TryGetValue(a, out var live) && live == started ?
                Resolve(a, die, supplied) : Task.CompletedTask;
        }
        Task Resolve(BattleActiveBehaviorData a, EDiceResult die, BattleRole[] supplied) => Queue(async () =>
        {
            if (!CanRun || !attacks.TryGetValue(a, out var s) || s.Resolved || s.Round != fight.Round ||
                !Active(s.Member) || !PartyCards.Managed(s.Member.Type, s.Id) || die == EDiceResult.None) return;
            s.Resolved = true;
            var x = s.Member.Actor;
            var legal = (s.Final ?? supplied).Where(t => Enemy(x, t)).Distinct().ToArray();
            if (legal.Length == 0 || die.GetLevel() < EDiceResult.Success.GetLevel()) return;
            var target = legal[0];
            if (s.Id == PartyCards.Execute && target != (LiveHunt ? prey : spentPrey)) return;
            s.Target = target;
            if (s.Member.Type == Fighter.Rien) await ResolveIndex(s, legal);
            else await ResolveThumb(s, target);
        });

        static readonly Dictionary<int, int[]> faces = new()
        {
            [885121] = new[] { 4, 4 }, [885124] = new[] { 3, 4 }, [885125] = new[] { 3, 4 },
            [885126] = new[] { 6, 6, 6 }, [885127] = new[] { 4, 4, 6 }, [885128] = new[] { 4, 4, 6, 6 },
            [885129] = new[] { 0, 0, 0, 0, 0 },
            [885301] = new[] { 2, 2 }, [885302] = new[] { 2, 3, 4 }, [885303] = new[] { 3, 3, 4 },
            [885304] = new[] { 3, 3, 4, 4 }
        };
        internal static int[] Faces(int id) => (int[])faces[id].Clone();
        bool Current(Attack s, BattleRole t) => CanRun && fight.Round == s.Round && Active(s.Member) &&
            InBattle(t) && t.IsAlly != s.Member.Actor.IsAlly;
        internal static int HuntDamage(int value, bool marked, ref int remainder)
        {
            if (!marked) return value;
            long scaled = value * 20L + remainder;
            remainder = (int)(scaled % 100);
            return (int)Math.Min(int.MaxValue, value + scaled / 100);
        }
        async Task Damage(Attack s, BattleRole target, int value)
        {
            if (!Current(s, target)) return;
            value = HuntDamage(value, s.Member.Hunter && target == prey && LiveHunt, ref s.Remainder);
            await BattleRuntimeRuleDispatcher.DealCalculatedDamage(s.Member.Actor, target, value,
                EDamageType.Ordinary, s.Skill, false);
            s.Hit = true;
        }
        async Task ResolveThumb(Attack s, BattleRole t)
        {
            var x = s.Member.Actor;
            int id = s.Id;
            int Conditions() => Count(t, Burn) + Count(t, Tremor) + Count(t, 97264002);
            int flat = id is >= 885302 and <= 885304 ? Math.Min(2, Conditions() / 6) : 0;
            var dice = faces[id];
            for (int i = 0; i < dice.Length && Current(s, t); i++)
            {
                int sides = id == PartyCards.Execute ? Math.Min(6, Count(x, 885135) / 10 * 2) : dice[i];
                int points = (sides == 0 ? 0 : rolls.Next(1, sides + 1)) + flat;
                if (id is 885126 or 885127 or 885128 or 885129) points += Math.Min(id == 885127 ? 1 : 2, Conditions() / 6);
                if (s.Member.Type == Fighter.Valenna && Count(x, Breath) >= 6) points++;
                if (id == PartyCards.Execute)
                {
                    points++;
                    if (t.Data.GetRoleExtraAttrValue(ERoleExtraAttribute.CurrentHp) * 2L <=
                        t.Data.GetRoleExtraAttrMaxValue(ERoleExtraAttribute.CurrentHp)) points *= 2;
                    int pct = Math.Min(10, Conditions()) * (t.Data.GetRoleExtraAttrValue(ERoleExtraAttribute.Armor) > 0 ? 20 : 10);
                    points += points * pct / 100;
                }
                await Damage(s, t, points);
                if (!Current(s, t)) break;
                int tremor = (id, i) switch
                {
                    (885124 or 885127, 0 or 1) or (885126, 0) or (885129 or 885301, _) => 1,
                    (885125 or 885302, 0) or (885126, 1) or (885128 or 885303 or 885304, 0 or 1) => 2, _ => 0
                };
                int burn = (id, i) switch
                {
                    (885121 or 885126, 0) or (885128, 0 or 1) or (885129, _) or (885302, 1) => 1,
                    (885304, 0 or 1) => 2, _ => 0
                };
                if (tremor > 0) await Effects.Layers(null, t, x, Tremor, tremor);
                if (burn > 0 && Current(s, t)) await Effects.Layers(null, t, x, Burn, burn);
            }
        }
        async Task ResolveIndex(Attack s, BattleRole[] legal)
        {
            var m = s.Member;
            var x = m.Actor;
            bool finale = s.Id >= 886130;
            int n = finale ? 9 : 2 + Weapons.Tier(s.Id);
            int stock = Count(x, Breath) + Count(s.Target, Sinking);
            for (int i = 0; i < n && CanRun && fight.Round == s.Round && Active(m); i++)
            {
                var t = s.Target;
                if (finale)
                {
                    var live = legal.Where(y => Enemy(x, y)).ToArray();
                    if (live.Length == 0) break;
                    t = i == 0 && live.Contains(directive) ? directive : live[rolls.Next(live.Length)];
                }
                if (!Current(s, t)) break;
                int w = Weapons.Draw(s.Id, Count(x, Karma), rolls.NextDouble(), i);
                if (!finale && Weapons.TryDraw(ref m.Bits, w))
                    await Effects.Layers(m.Scope + "hermes.", x, x, Hermes, 1);
                int points = rolls.Next(1, Weapons.Faces[w] + 1) + Weapons.Flat(s.Id, stock, s.Marked, 0);
                int bonus = Weapons.Bonus(s.Id, w, s.Marked, finale && i == 8, Count(x, 886157) > 0) * 10;
                int lead = x.Data.GetRoleExtraAttrValue(ERoleExtraAttribute.CurrentSan) -
                    t.Data.GetRoleExtraAttrValue(ERoleExtraAttribute.CurrentSan);
                bonus += Weapons.IndexBonus(t == directive, Count(x, Guard), lead);
                await Damage(s, t, Weapons.Scale(points, 1000 + bonus));
                if (s.Hit && s.Marked && m.Stage == 1 && t == directive) m.Done = true;
                if (!Current(s, t)) continue;
                int sink = (w == 1 ? 2 : 0) + ((Weapons.Tier(s.Id) == 0 && i == 1) || Weapons.Tier(s.Id) == 1 ? 1 : 0);
                if (sink > 0) await Effects.Layers(null, t, x, Sinking, sink);
                if (Current(s, t) && w == 0) await Effects.Layers(m.Scope + "breath.", x, x, Breath, 2);
                if (Current(s, t) && w == 6)
                    await Change(t, ERoleExtraAttribute.Armor, -Math.Clamp(t.Data.GetRoleExtraAttrValue(ERoleExtraAttribute.Armor), 0, 2));
            }
        }

        async Task Follow(Member teacher, BattleRole target, int round)
        {
            foreach (var m in team.Values.Where(m => m.Type == Fighter.Lucio).ToArray())
            {
                if (!CanRun || round != fight.Round || !InBattle(target)) break;
                var actor = m.Actor;
                bool Eligible() => CanRun && round == fight.Round && Active(m) && !actor.IsUnableAct &&
                    Owner(actor) == m.Owner && m.Has(885325) && actor.IsAlly == teacher.Actor.IsAlly && Enemy(actor, target) && m.Followed != round;
                if (m.Preparing || !Eligible()) continue;
                m.Preparing = true;
                var prior = actor.CurrentBehaviourData;
                BattleActiveBehaviorData follow = null;
                try
                {
                    var skill = new BattleSkillData { Id = 885301, RoleKey = actor.Key };
                    skill.Reload(actor.Key);
                    if (skill.Config == null || string.IsNullOrEmpty(skill.SourceKey)) continue;
                    follow = new BattleActiveBehaviorData { Key = actor.Key, ActionType = EBattleActionType.Attack,
                        TargetSelectType = ETargetSelect.Enemy_Single, TemporarySkillData = skill, BattleSkillDataSourceKey = skill.SourceKey };
                    follow.RollDice.Key = actor.Key;
                    follow.TargetsKey.Add(target.Key);
                    await skill.ReloadWeapon(actor);
                    if (!Eligible() || actor.CurrentBehaviourData != prior || follow.BattleSkillData?.Id != 885301) continue;
                    actor.CurrentBehaviourData = follow;
                    support.Add(follow);
                    m.Followed = round;
                    await follow.Run();
                }
                catch (Exception ex) { Warning("卢西奥协攻", ex); }
                finally
                {
                    if (follow != null)
                    {
                        support.Remove(follow);
                        attacks.Remove(follow);
                        if (actor.CurrentBehaviourData == follow) actor.CurrentBehaviourData = prior;
                    }
                    m.Preparing = false;
                }
            }
        }
    }
}
