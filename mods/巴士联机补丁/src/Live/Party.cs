using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Game;
using MOD;

namespace BusCoop
{
    internal sealed partial class Combat
    {
        const int Hunt = 885139, Order = 886153, Guard = 886154, Hermes = 886156, Karma = 97264019;
        const string HuntScope = "party.hunt.", OrderScope = "party.order.";
        readonly Cast cast;
        readonly Random rolls = new();
        internal sealed class Member
        {
            internal BattleRole Actor;
            internal PartyCards Cards;
            internal Fighter Type => Cards.Type;
            internal string Owner;
            internal int Token, Stage, Bits, LastEnd = -1, Followed = -1, Paid = -1;
            internal bool Done, Preparing, Hunter;
            internal int MaskRound = -1, BreakRound = -1, Waiting;
            internal bool Has(int trait) => Actor.Data.GetTraitData(trait) != null;
            internal string Scope => "party.member." + Token + ".";
        }
        readonly Dictionary<BattleRole, Member> team = new();
        BattleRole prey, directive, spentPrey;
        int orderRound = -1, nextHunt, consumedRound = -1, partyRound = -1;
        internal bool Tracks(BattleRole actor) => team.ContainsKey(actor);
        static int Count(BattleRole a, int id) => a?.GetBuff(id) is BuffData b && !b.DisableBuff ? Math.Max(0, b.CurLayer) : 0;
        static bool Equipped(BattleRole a, int id) =>
            a.Data.Equips?.Exists(x => x != null && (x.Id == id || x.Config?.ItemId == id)) == true;
        internal static Fighter Identify(BattleRole a, Cast enabled)
        {
            var d = a?.Data;
            if (d == null || a.IsSummonRole) return Fighter.None;
            if (d is PartnerRoleData || d.ConfigData is PartnerData)
                return d.ConfigId switch
                {
                    886101 when (enabled & Cast.Index) != 0 => Fighter.Rien,
                    885101 when (enabled & Cast.Thumb) != 0 => Fighter.Valenna,
                    885300 when (enabled & Cast.Thumb) != 0 => Fighter.Lucio,
                    _ => Fighter.None
                };
            if (d is not HeroRoleData) return Fighter.None;
            var model = string.IsNullOrEmpty(d.Custom_RoleModelName) ? d.Custom_ModelReference?.Key : d.Custom_RoleModelName;
            bool Initial(int id) => d.Traits?.Exists(t => t?.Id == id && t.IsInitGet) == true;
            return d.Custom_ProfessionId switch
            {
                886502 when (enabled & Cast.RienModel) != 0 && model == "rien_investigator_v1" &&
                    d.GetTraitData(886141) != null && d.GetTraitData(886149) != null => Fighter.Rien,
                886512 when (enabled & Cast.ValennaModel) != 0 && model == "valenna_investigator_v1" &&
                    Initial(885141) && Initial(885156) => Fighter.Valenna,
                886522 when (enabled & Cast.LucioModel) != 0 && model == "lucio_investigator_v1" &&
                    Initial(885321) && Initial(885325) => Fighter.Lucio,
                _ => Fighter.None
            };
        }
        string Owner(BattleRole actor)
        {
            string result = null;
            foreach (string key in roster)
                if (fight.CanPlayerControlBattleRole(actor, key))
                {
                    if (result != null) return null;
                    result = key;
                }
            return result;
        }
        bool Active(Member m) => m.Owner != null && InBattle(m.Actor) && m.Actor.IsAlly;
        bool Enemy(BattleRole actor, BattleRole target) => InBattle(actor) && InBattle(target) &&
            actor.IsAlly != target.IsAlly && target.CheckCanBeSelectedAsTarget(actor);
        bool LiveHunt => InBattle(prey) && Count(prey, Hunt) > 0;
        BattleRole Choose(Member[] members, bool hunting)
        {
            if (members.Length == 0) return null;
            var choices = fight.CurWaveEnemies.Cast<BattleRole>().Where(t =>
                members.Any(m => Enemy(m.Actor, t)) && (!hunting || (t.Data.ConfigId is not (885101 or 885201 or 885220 or 885227) &&
                    Identify(t, cast) != Fighter.Valenna && !BuffHelper.HaveImmunizationBuff(t.Data, Hunt, false)))).ToArray();
            return choices.Length == 0 ? null : choices[rolls.Next(choices.Length)];
        }
        async Task Targeting()
        {
            int round = fight.Round;
            var members = team.Values.Where(Active).ToArray();
            var index = members.Where(m => m.Type == Fighter.Rien).ToArray();
            if (round != orderRound || (directive != null && !index.Any(m => Enemy(m.Actor, directive))) ||
                (directive == null && index.Length != 0))
            {
                orderRound = round;
                var next = Choose(index, false);
                if (directive != next)
                {
                    directive = next;
                    await Effects.Release(OrderScope);
                }
                if (CanRun && next != null && Count(next, Order) == 0)
                    await Effects.Layers(OrderScope, next, index.First(m => Enemy(m.Actor, next)).Actor, Order, 1);
            }
            if (!CanRun || fight.Round != round) return;
            var hunters = members.Where(m => m.Hunter).ToArray();
            // 致死 OnHit 和 ActionEnd 之间可能已经跑过一次 Update，等猎人结算击杀与清标。
            if (prey != null && prey.IsDeath && attacks.Values.Any(s =>
                s.Member.Hunter && s.Target == prey && LiveAttack(s))) return;
            if (prey != null && (!LiveHunt || hunters.Length == 0))
            {
                // 非处置击杀在下一个三轮周期补标，处置独立按命中或击杀计算。
                if (prey.IsDeath) nextHunt = round + (3 - round % 3) % 3 + 1;
                prey = null;
                await Effects.Release(HuntScope);
            }
            if (prey == null && CanRun && round >= nextHunt && hunters.Length > 0)
            {
                var next = Choose(hunters, true);
                if (next == null) return;
                if (Count(next, Hunt) == 0)
                    await Effects.Layers(HuntScope, next, hunters.First(m => Enemy(m.Actor, next)).Actor, Hunt, 1);
                if (Count(next, Hunt) > 0) prey = next;
            }
        }
        async Task ConsumeHunt(BattleRole target)
        {
            if (prey != target || target == null) return;
            consumedRound = fight.Round;
            spentPrey = target;
            prey = null;
            nextHunt = fight.Round + (target.IsDeath ? 1 : 4);
            await Effects.Release(HuntScope);
        }
        async Task PrepareParty()
        {
            int round = fight.Round;
            if (round <= ended || !CanRun) return;
            if (partyRound != round)
            {
                partyRound = round;
                ClearDefences();
                attacks.Clear();
                finished.Clear();
                spentPrey = null;
            }
            roster ??= room.Host.Plan.Roles;
            foreach (var member in team.Values) member.Owner = null;
            foreach (var actor in fight.Allies.ToArray())
            {
                if (!InBattle(actor) || !actor.IsAlly || string.IsNullOrEmpty(actor.Key)) continue;
                var type = Identify(actor, cast);
                if ((cast & Cast.Thumb) != 0 && (type != Fighter.None || room.HasPlayer(actor.Key)) && Owner(actor) != null)
                    await PrepareTraits(actor, type, round);
                if (!CanRun || fight.Round != round) return;
                if (type == Fighter.None) continue;
                var owner = Owner(actor);
                int token = PartyCards.Token(actor.Key);
                if (owner == null || fight.Allies.Count(x => x != null && PartyCards.Token(x.Key) == token) != 1) continue;
                if (team.Values.Count(x => x.Owner == owner) >= (Wire.MaxValues - 1) / PartyCards.Width) continue;
                if (!team.TryGetValue(actor, out var m))
                {
                    bool full = Equipped(actor, type == Fighter.Rien ? 886117 : 885316);
                    team[actor] = m = new Member { Actor = actor, Token = token, Cards = new PartyCards(type, full, rolls) };
                }
                if (m.Type != type) continue;
                m.Owner = owner;
                m.Hunter = type == Fighter.Valenna && m.Has(885141) && m.Has(885143);
            }
            if (team.Count == 0) return;
            if (team.Values.All(m => !Active(m)) && directive == null && prey == null)
            {
                PublishParty();
                return;
            }
            await Targeting();
            foreach (var m in team.Values.Where(Active).ToArray())
            {
                if (!CanRun || fight.Round != round) return;
                if (m.Cards.Round == round)
                {
                    if (m.Type == Fighter.Rien) CheckMask(m,round);
                    continue;
                }
                var actor = m.Actor;
                int ultimate = 0;
                if (m.Type == Fighter.Rien)
                {
                    await PrepareMask(m, round);
                    if (!CanRun || fight.Round != round) return;
                    m.Done = false;
                    m.Stage = Math.Min(3, Count(actor, Guard) / 3);
                    for (int i = 0; i < 3; i++) if (Count(actor, 886163 + i) > 0) m.Stage = Math.Max(i + 1, m.Stage);
                    if (m.Stage > 0 && m.Paid != round)
                    {
                        m.Paid = round;
                        await Change(actor, ERoleExtraAttribute.CurrentSan, m.Stage);
                        if (!CanRun || fight.Round != round) return;
                    }
                    if (Count(actor, Hermes) >= 9)
                    {
                        bool wounded = Count(actor, 886152) > 0;
                        ultimate = !wounded ? 886130 : actor.Data.GetRoleExtraAttrValue(ERoleExtraAttribute.CurrentHp) * 5L <=
                            actor.Data.GetRoleExtraAttrMaxValue(ERoleExtraAttribute.CurrentHp) * 2L ? 886132 : 886131;
                    }
                    if (Count(actor, 886166 + m.Stage) == 0)
                        await Effects.Layers(m.Scope + "order.", actor, actor, 886166 + m.Stage, 1);
                }
                // 只补本战菜单所缺的来源。已有的角色技能与物品照常由游戏管理。
                foreach (int id in PartyCards.Skills(cast).Where(id => PartyCards.Managed(m.Type, id)))
                {
                    if (!CanRun || round != fight.Round) return;
                    bool enabled = id == PartyCards.Execute ? m.Hunter && LiveHunt :
                        id >= 886130 ? id == ultimate : id != 885125;
                    bool present = actor.Data.BattleSkills?.Exists(s => s?.Id == id) == true;
                    if (!enabled || !present) await Skill(actor, id, enabled);
                }
                if (CanRun && round == fight.Round && Owner(actor) == m.Owner)
                    m.Cards.Begin(round, m.Hunter && LiveHunt, ultimate);
            }
            PublishParty();
        }
        void PublishParty()
        {
            if (!CanRun || team.Count == 0) return;
            foreach (var key in roster)
            {
                var values = new List<int> { fight.Round };
                foreach (var m in team.Values)
                    if (m.Owner == key && Active(m) && m.Cards.Round == fight.Round) m.Cards.Write(values, m.Token, Reserved(m.Actor));
                room.Host.Publish(key, PartyCards.Hand, values.Count == 1 ? Array.Empty<int>() : values.ToArray());
            }
            room.Host.Publish(null, PartyCards.Targets, new[] { fight.Round,
                PartyCards.Token(directive?.Key), LiveHunt ? PartyCards.Token(prey.Key) : 0 });
        }
        internal bool Prefer(string owner, int[] input)
        {
            if (!CanRun || input?.Length != 4 || input[0] != fight.Round || string.IsNullOrEmpty(owner)) return false;
            var m = team.Values.FirstOrDefault(x => x.Token == input[1] && x.Owner == owner && Active(x));
            return m != null && m.Cards.Round == fight.Round && Owner(m.Actor) == owner &&
                (Reserved(m.Actor) & (1 << input[2])) == 0 && m.Cards.Select(input[2], input[3]);
        }
        bool Victory() => !fight.IsGiveUpBattleBreak && !fight.IsRestartBattleBreak &&
            fight.AllEnemies?.Count > 0 && !fight.AllEnemies.Any(t => t != null && !t.IsDeath && !t.IsRemoved);
        async Task EndTurn(BattleRole actor, int round, bool battleEnd = false)
        {
            if (!team.TryGetValue(actor, out var m) || m.Cards.Round != round || m.LastEnd >= round || !Active(m)) return;
            m.LastEnd = round;
            if (m.Type != Fighter.Rien) return;
            bool victory = battleEnd || Victory();
            if (m.Stage == 3 && victory) m.Done = true;
            await Effects.Release(m.Scope + "order.");
            if (m.Done)
            {
                await Effects.Layers(m.Scope + "guard.", actor, actor, Guard, 3);
                if (CanRun || battleEnd) await Change(actor, ERoleExtraAttribute.CurrentSan, 2 + (m.Stage == 3 ? rolls.Next(1, 5) : 0));
            }
            else if (m.Stage != 2 && Count(actor, Guard) < 9)
                await Effects.Layers(m.Scope + "karma.", actor, actor, Karma, 8);
            int stage = Math.Min(3, Math.Max(m.Stage + (m.Done ? 1 : 0), Count(actor, Guard) / 3));
            await Effects.Release(m.Scope + "unlock.");
            if (stage > 0 && CanRun && Count(actor, 886162 + stage) == 0)
                await Effects.Layers(m.Scope + "unlock.", actor, actor, 886162 + stage, 1);
        }
    }
}
