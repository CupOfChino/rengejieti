using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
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
                result is not Task task || Match(a.Self) is not Combat c || !c.CanRun) return;
            if (die!=EDiceResult.None) c.RecordEffect(a);
            if (!c.Tracks(a.Self)) return;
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
            internal Guid Session;
            internal HashSet<string> Excluded;
            internal BattleSkillData Skill;
            internal BattleRole[] Final;
            internal BattleRole Target, DeerPrimary;
            internal bool Marked, Resolved, Hit, Critical, Focus;
            internal int FutureAtStart, FutureStatus, ManualAtStart, ExecutionBonus;
            internal readonly Dictionary<BattleRole,StrikeTarget> Victims=new();
            internal StrikeTarget Snapshot(BattleRole t)
            {
                if (!Victims.TryGetValue(t,out var v))
                    Victims[t]=v=new StrikeTarget { DuelAtStart=Math.Min(5,Count(t,Duel)),
                        Flat=Id is 885302 or 885303 ? Math.Min(2,Conditions(t)/6) : 0 };
                return v;
            }
        }
        // 同一个行动里的判定可分批回调。决斗快照、伤害尾数和追击引爆次数均归属于具体受击者。
        sealed class StrikeTarget
        {
            internal int DuelAtStart, Flat, Carry, Tenth=9;
            internal bool Attempted, Connected, Lost, Pursuit, BurstUsed;
            internal int Reduce(int value)
            {
                long total=(long)value+Tenth;
                Tenth=(int)(total%10);
                return (int)(total/10);
            }
        }
        sealed class StrikeContact
        {
            internal Attack Action;
            internal BattleRole Target;
            internal StrikeTarget Victim;
            internal DamageAdditionalData Data;
        }
        readonly AsyncLocal<StrikeContact> contact=new();
        readonly Dictionary<BattleActiveBehaviorData, Attack> attacks = new();
        readonly HashSet<BattleActiveBehaviorData> support = new();
        readonly Dictionary<BattleActiveBehaviorData,int> finished = new();
        internal Action<IReadOnlyCollection<string>> CaptureFilter(BattleActiveBehaviorData a, List<BattleRole> targets)
        {
            if (!attacks.TryGetValue(a, out var strike) || strike.Resolved) return null;
            return excluded =>
            {
                if (!LiveAttack(strike) || strike.Resolved) return;
                if (excluded!=null) (strike.Excluded??=new()).UnionWith(excluded);
                strike.Final = targets.Where(t => t != null && strike.Excluded?.Contains(t.Key) != true).ToArray();
            };
        }
        internal async Task Action(BattleActiveBehaviorData a, EBattleSkillTrigger trigger)
        {
            if (!CanRun || a.Self == null || !team.TryGetValue(a.Self, out var m) || !Active(m)) return;
            int round = fight.Round;
            if (trigger == EBattleSkillTrigger.ActionStart)
            {
                // 在进入房主队列前取值，排队执行时可能已切换异步上下文。
                bool replay = BusReplay.ReplayScope.Matches(a.Self, a.BattleSkillData);
                await ActionWork(() => BeginAttack(a, m, round, replay));
                return;
            }
            if (trigger != EBattleSkillTrigger.ActionEnd) return;
            BattleRole follow = null;
            await ActionWork(async () =>
            {
                if (!CanRun || fight.Round != round || !attacks.TryGetValue(a, out var strike)) return;
                attacks.Remove(a);
                finished[a] = round;
                if (strike.Round != round || !LiveAttack(strike)) return;
                if (strike.Id==885304 && !strike.Resolved && strike.Victims.Values.Any(v=>v.Attempted))
                    await FinishDeer(strike);
                if (!LiveAttack(strike)) return;
                if (strike.Resolved && strike.FutureStatus!=0 && Count(m.Actor,strike.FutureStatus)>0)
                    await ClearStatus(m.Actor,strike.FutureStatus);
                if (!LiveAttack(strike)) return;
                bool hunterKill = m.Hunter && strike.Hit && prey == strike.Target && prey?.IsDeath == true;
                if (strike.Id == PartyCards.Execute && strike.Hit) await ConsumeHunt(strike.Target);
                if (hunterKill && LiveAttack(strike)) await Terrify(strike);
                if (!LiveAttack(strike)) return;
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
        async Task BeginAttack(BattleActiveBehaviorData a, Member m, int round, bool replay)
        {
            if (!CanRun || fight.Round != round || m.Cards.Round != round || m.LastEnd >= round || !Active(m) ||
                attacks.ContainsKey(a) || (!replay && finished.TryGetValue(a, out int done) && done == round) ||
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
                if (replay && BusReplay.ReplayScope.Limited(id)) return;
                if (!replay && !support.Contains(a))
                {
                    slot = m.Cards.Spend(id, BoundHand(m.Actor, a));
                    if (slot < 0) return;
                }
            }
            else if (m.Type != Fighter.Valenna) return;
            int futureStatus=a.IsAttackAction && id!=885125 ? FutureId(m.Actor) : 0;
            var strike = new Attack { Member = m, Round = round, Id = id, Skill = skill, Session = room.Host.AttackSession,
                FutureStatus=futureStatus, FutureAtStart=futureStatus==0 ? 0 : Math.Min(5, Count(m.Actor,futureStatus)),
                ManualAtStart = Math.Min(5, Count(m.Actor, Manual)),
                Marked = slot >= 0 && (m.Cards.Marked & (1 << slot)) != 0 };
            if (id==885304 && managed) strike.DeerPrimary=RefreshDeer(a);
            if (managed && m.Type!=Fighter.Rien && a.Targets is List<BattleRole> targets)
                foreach (var target in targets)
                    if (Enemy(m.Actor,target)) strike.Snapshot(target);
            attacks[a] = strike;
            PublishParty();
            if (!managed) return;
            if (m.Type == Fighter.Rien)
            {
                bool finale = id >= 886130;
                m.Done |= (m.Stage == 0 && strike.Marked) || (m.Stage == 2 && finale);
                int version = id - 886129;
                if (finale && Hearts.Healthy(m.Actor) && m.Actor.Data.GetRoleExtraAttrValue(ERoleExtraAttribute.CurrentSan) > 0) await Change(m.Actor, ERoleExtraAttribute.CurrentSan, -3 * version);
                if (LiveAttack(strike)) await Effects.Layers(m.Scope + "breath.", m.Actor, m.Actor, Breath, finale ? 3 * version : 2);
            }
            else if (id is 885126 or 885127 or 885128 or 885129)
            {
                await Effects.Layers(m.Scope + "breath.", m.Actor, m.Actor, Breath,
                    (id == 885126 ? 4 : id == 885127 ? 2 : 3) + HeartBonus(m.Actor));
                if (LiveAttack(strike) && id is (885126 or 885129) && Hearts.Healthy(m.Actor) &&
                    m.Actor.Data.GetRoleExtraAttrValue(ERoleExtraAttribute.CurrentSan) >= 2)
                {
                    await Change(m.Actor, ERoleExtraAttribute.CurrentSan, -2);
                    strike.Focus = true;
                }
            }
        }

        BattleRole RefreshDeer(BattleActiveBehaviorData a)
        {
            var x=a.Self;
            if (a.BattleSkillData?.Id!=885304 || !a.IsAttackAction || !team.TryGetValue(x,out var m) ||
                m.Type!=Fighter.Lucio || !Active(m) || Owner(x)!=m.Owner || a.TargetsKey==null) return null;
            var candidates=fight.CurWaveEnemies.Cast<BattleRole>().Where(t=>Enemy(x,t) &&
                t.Data.ImmuneSkillsData?.Skills.Contains(885304)!=true).Distinct().ToList();
            var primary=m.Has(885324) && !x.HaveRoleTag(ERoleTag.BeCharmed)
                ? candidates.Where(t=>Count(t,Duel)>=5).OrderBy(t=>t.PositionInBattle).FirstOrDefault() : null;
            if (primary!=null)
            {
                candidates.Remove(primary);
                candidates.Insert(0,primary);
                a.TargetSelectType=ETargetSelect.Enemy_All;
                a.TargetsKey.Clear();
                foreach (var target in candidates) a.TargetsKey.Add(target.Key);
            }
            else if (a.TargetSelectType==ETargetSelect.Enemy_All || a.TargetsKey.Count>1)
            {
                var fallback=a.TargetsKey.FirstOrDefault(key=>candidates.Any(t=>t.Key==key));
                a.TargetSelectType=ETargetSelect.Enemy_Single;
                a.TargetsKey.Clear();
                if (fallback!=null) a.TargetsKey.Add(fallback);
            }
            return primary;
        }
        internal Func<Task> AfterResult(BattleActiveBehaviorData a, EDiceResult die, BattleRole[] supplied)
        {
            if (!attacks.TryGetValue(a, out var started)) return null;
            return () => attacks.TryGetValue(a, out var live) && live == started ?
                Resolve(a, die, supplied) : Task.CompletedTask;
        }
        Task Resolve(BattleActiveBehaviorData a, EDiceResult die, BattleRole[] supplied) => ActionWork(async () =>
        {
            if (!CanRun || !attacks.TryGetValue(a, out var s) || s.Resolved || s.Round != fight.Round ||
                !LiveAttack(s) || !PartyCards.Managed(s.Member.Type, s.Id) || die == EDiceResult.None) return;
            var x = s.Member.Actor;
            bool passed=die.GetLevel()>=EDiceResult.Success.GetLevel();
            bool Pursuit(StrikeTarget v) => die is (EDiceResult.Fail or EDiceResult.GreatFail) &&
                s.Id is (885126 or 885128 or 885304) && v.Lost;
            if (s.Id==885304)
            {
                foreach (var victim in supplied)
                {
                    if (victim==null || !s.Victims.TryGetValue(victim,out var v) || v.Attempted) continue;
                    v.Attempted=true;
                    if (!Enemy(x,victim) || s.Excluded?.Contains(victim.Key)==true) continue;
                    v.Pursuit=Pursuit(v);
                    v.Connected=passed || v.Pursuit;
                }
                if (s.Victims.Any(p=>!p.Value.Attempted && Enemy(x,p.Key) && s.Excluded?.Contains(p.Key.Key)!=true))
                    return;
                await FinishDeer(s);
                return;
            }
            s.Resolved = true;
            var legal = (s.Final ?? supplied).Where(t => Enemy(x, t) && s.Excluded?.Contains(t.Key)!=true).Distinct().ToArray();
            bool pursuit=!passed && legal.Length>0 && Pursuit(s.Snapshot(legal[0]));
            if (legal.Length == 0 || (!passed && !pursuit))
            {
                var missed = supplied.FirstOrDefault(t => Enemy(x, t)) ?? a.Targets?.FirstOrDefault(t => Enemy(x, t));
                if (missed != null)
                    await ShowBeat(s, missed, 0, 1, -1, false);
                if (s.Member.Type == Fighter.Valenna && faces.TryGetValue(s.Id, out var missedDice))
                    for (int i = 0; i < missedDice.Length && LiveAttack(s); i++)
                        await FireShot(s, i);
                return;
            }
            var target = legal[0];
            if (s.Id == PartyCards.Execute && target != (LiveHunt ? prey : spentPrey)) return;
            s.Target = target;
            s.Critical = die == EDiceResult.GreatSuccess;
            if (pursuit) s.Snapshot(target).Pursuit=true;
            if (s.Member.Type == Fighter.Rien) await ResolveIndex(s, legal);
            else await ResolveThumb(s, target);
        });

        async Task FinishDeer(Attack s)
        {
            if (s.Resolved || !LiveAttack(s)) return;
            s.Resolved=true;
            var x=s.Member.Actor;
            var victims=s.Victims.Where(p=>p.Value.Connected && Enemy(x,p.Key) && s.Excluded?.Contains(p.Key.Key)!=true)
                .Select(p=>p.Key).OrderByDescending(t=>t==s.DeerPrimary).ToArray();
            if (victims.Length!=0)
            {
                s.Target=victims[0];
                await ResolveThumb(s,s.Target,victims.Skip(1).ToArray());
            }
            else if (s.Victims.Keys.FirstOrDefault(t=>Enemy(x,t)) is BattleRole missed)
                await ShowBeat(s,missed,0,1,-1,false);
            if (!LiveAttack(s)) return;
            if (s.DeerPrimary!=null)
            {
                if (InBattle(s.DeerPrimary)) await ClearStatus(s.DeerPrimary,Duel);
                if (!LiveAttack(s)) return;
                State(x).NextHaste+=2;
                State(x).NextPower+=6;
            }
            if (HasTrait(x,885325) && Count(x,Manual)<5)
                await Effects.Layers("traits.manual.",x,x,Manual,
                    Math.Min(5-Count(x,Manual),1+victims.Count(t=>t.IsDeath)));
        }

        async Task ShowBeat(Attack s, BattleRole target, int segment, int count, int weapon, bool hit)
        {
            try { await AttackShows.Beat(room, fight, s.Member.Actor, target, s.Id, segment, count, weapon, hit); }
            catch (Exception e) { Warning("出招表现", e); }
        }

        static readonly Dictionary<int, int[]> faces = new()
        {
            [885121] = new[] { 4, 4 }, [885124] = new[] { 3, 4 }, [885125] = new[] { 3, 4 },
            [885126] = new[] { 6, 6, 6 }, [885127] = new[] { 4, 4, 6 }, [885128] = new[] { 4, 4, 6, 6 },
            [885129] = new[] { 0, 0, 0, 0, 0 },
            [885301] = new[] { 2, 2 }, [885302] = new[] { 2, 3, 4 }, [885303] = new[] { 3, 3, 4 },
            [885304] = new[] { 3, 3, 4, 4 }
        };
        internal static int[] Faces(int id) => (int[])faces[id].Clone();
        async Task Terrify(Attack strike)
        {
            var owner = strike.Member.Actor;
            var checks = fight.CurWaveEnemies.Cast<BattleRole>().Where(t=>Enemy(owner,t) && t.Data.IsHuman)
                .Select(t=>new DiceResultData { Key=t.Key, CheckType=EDiceValueType.Attr, CheckId=(int)EHeroAttribute.POW,
                    OriginAttr=EHeroAttribute.POW, CheckValue=t.Data.GetAttributeValue(EHeroAttribute.POW) }).ToList();
            if (checks.Count==0) return;
            await CoreHelper.UpdateDiceResultData(checks);
            foreach(var die in checks)
            {
                if(!LiveAttack(strike)) return;
                if(die.Result!=EDiceResult.None && !die.IsSuccess && Enemy(owner,die.Role))
                    await Effects.Layers(null,die.Role,owner,128,1);
            }
        }
        bool LiveAttack(Attack s) => CanRun && fight.Round == s.Round && room.Host.AttackSession == s.Session && Active(s.Member);
        bool Current(Attack s, BattleRole t) => LiveAttack(s) &&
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
            var previous=contact.Value;
            try
            {
                contact.Value=s.Member.Type==Fighter.Rien ? null :
                    new StrikeContact{Action=s,Target=target,Victim=s.Snapshot(target)};
                await BattleRuntimeRuleDispatcher.DealCalculatedDamage(s.Member.Actor, target, value,
                    EDamageType.Ordinary, s.Skill, false);
            }
            finally { contact.Value=previous; }
            s.Hit = true;
        }
        async Task ResolveThumb(Attack s, BattleRole t, BattleRole[] extraTargets=null)
        {
            var x = s.Member.Actor;
            int id = s.Id;
            s.ExecutionBonus = id==PartyCards.Execute ? Math.Min(10,Conditions(t)) *
                (t.GetArmorValue()>0 ? 20 : 10) : 0;
            bool master = s.Member.Type == Fighter.Valenna;
            bool gun = master && WearsWeapon(x,885111,885211);
            bool blade = master && WearsWeapon(x,885113,885213);
            extraTargets??=Array.Empty<BattleRole>();
            var dice = faces[id];
            for (int i = 0; i < dice.Length && LiveAttack(s); i++)
            {
                var lead=Current(s,t) ? t : extraTargets.FirstOrDefault(y=>Current(s,y));
                if (lead==null) break;
                await ShowBeat(s, lead, i, dice.Length, -1, true);
                if (Current(s,t)) await Segment(t,i);
                foreach (var other in extraTargets)
                    if(Current(s,other)) await Segment(other,i);
            }
            async Task Segment(BattleRole victim,int i)
            {
                var t=victim;
                var v=s.Snapshot(t);
                int sides = id==PartyCards.Execute ? Math.Min(6,Count(x,Eye)/10*2) : dice[i];
                var shot=await FireShot(s,i);
                if(!Current(s,t)) return;
                int points=(sides>0 ? rolls.Next(1,sides+1) : 0)+v.Flat;
                if (id is 885126 or 885127 or 885128 or 885129) points+=Math.Min(id==885127?1:2,Conditions(t)/6);
                if (master && Count(x,Breath)>=6) points++;
                if (s.Focus && i==dice.Length-1) points+=2;
                if (id==PartyCards.Execute)
                {
                    points++;
                    if (t.Data.GetRoleExtraAttrValue(ERoleExtraAttribute.CurrentHp)*2L<=
                        t.Data.GetRoleExtraAttrMaxValue(ERoleExtraAttribute.CurrentHp)) points*=2;
                    points+=points*s.ExecutionBonus/100;
                    if(s.Critical)points=(points*3+1)/2;
                }
                if(shot.hit)points=(11*points+5)/10;
                if(blade)points=(points*(100+Math.Min(20,Conditions(t))*(t.GetArmorValue()>0?10:5))+50)/100;
                int duel=DuelLevel(x,t);
                points+=(duel>=2?1:0)+(duel>=4?1:0)-(Count(x,Tendon)>0?1:0);
                int bonus=50*s.FutureAtStart+20*duel+50*s.ManualAtStart+(id==885304?200*s.ManualAtStart:0);
                bonus+=10*Count(x,97264006);
                if(HeartBonus(x)>0)bonus+=25*Math.Clamp((x.Data.Speed-t.Data.Speed)/10,0,10);
                if(!master && WearsWeapon(x,885311))bonus+=20*Math.Min(10,Count(t,Tremor)+Count(t,Scorch));
                int scaled=Math.Max(0,points)*bonus+v.Carry;
                points=Math.Max(0,points+scaled/1000);
                v.Carry=scaled%1000;
                await Damage(s,t,points);
                if(!Current(s,t))return;
                if(i==0)await MarkDuel(x,t);
                if(DuelLevel(x,t)==5 && Count(t,Tendon)<3)
                {
                    State(t);
                    await Effects.Layers("traits.tendon.",t,x,Tendon,3-Count(t,Tendon));
                }
                if(!master && WearsWeapon(x,885310) && State(x).SwordHits++<2)await AddTremor(x,t,1);
                if(shot.hit && gun)
                {
                    await AddTremor(x,t,1);
                    await Effects.Layers(null,t,x,Burn,1);
                }
                int tremor = (id, i) switch
                {
                    (885121,1) when s.Critical => 1,
                    (885304,0 or 1) when v.DuelAtStart>=2 => 3,
                    (885124 or 885127, 0 or 1) or (885126, 0) or (885129 or 885301, _) => 1,
                    (885125 or 885302, 0) or (885126, 1) or (885128 or 885303 or 885304, 0 or 1) => 2, _ => 0
                };
                int burn = (id, i) switch
                {
                    (885121 or 885126, 0) or (885128, 0 or 1) or (885129, _) or (885302, 1) => 1,
                    (885304, 0 or 1) => v.DuelAtStart>=3?3:2, _ => 0
                };
                if (shot.spent && id is (885124 or 885127 or 885128))burn++;
                if (tremor>0)await AddTremor(x,t,tremor+HeartBonus(x)+(s.ManualAtStart>=3?1:0));
                if (burn>0 && Current(s,t))await Effects.Layers(null,t,x,Burn,burn+(s.ManualAtStart>=5?1:0));
                if(!Current(s,t))return;
                if((id,i) is (885125,1) or (885126,2) or (885128,2) or (885129,3) or (885303,1) or (885304,2))
                    await ConvertTremor(x,t);
                int bursts=(id,i) switch {
                    (885125,1) or (885127,2) or (885302,2)=>1, (885126,2) or (885304,2 or 3)=>2,
                    (885128,3)=>s.Critical?4:2, (885129,4)=>s.Critical?5:3, (885303,2)=>s.ManualAtStart>0?2:1, _=>0};
                if(id==885303 && i==2)State(x).NextHaste+=2;
                if (bursts>0 && v.Pursuit)
                {
                    bursts=!v.BurstUsed && Count(t,Tremor)+Count(t,Scorch)>0 ? 1 : 0;
                    if (bursts>0) v.BurstUsed=true;
                }
                if(bursts>0)await Burst(x,t,bursts,id==PartyCards.Execute && LiveHunt && t==prey);
                if(id==885121 && i==1 && Current(s,t) && t.GetBuff(Burn) is BuffData burning)
                    await burning.TriggerBuff(t,EBuffTriggerType.RoundStart,Array.Empty<object>());
            }
        }
        async Task ResolveIndex(Attack s, BattleRole[] legal)
        {
            var m = s.Member;
            var x = m.Actor;
            bool finale = s.Id >= 886130;
            int n = finale ? 9 : 2 + Weapons.Tier(s.Id);
            int stock = Count(x, Breath) + Count(s.Target, Sinking);
            for (int i = 0; i < n && LiveAttack(s); i++)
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
                await ShowBeat(s, t, i, n, w, true);
                if (!Current(s, t)) continue;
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
            var session = room.Host.AttackSession;
            foreach (var m in team.Values.Where(m => m.Type == Fighter.Lucio).ToArray())
            {
                if (!CanRun || session != room.Host.AttackSession || round != fight.Round || !InBattle(target)) break;
                var actor = m.Actor;
                bool Eligible() => CanRun && session == room.Host.AttackSession && round == fight.Round && Active(m) && !actor.IsUnableAct &&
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
