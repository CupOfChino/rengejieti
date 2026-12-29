using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using Game;
using Game.SkillData;
using GamePlayEvent;
using MOD;
using ProjectX.Modding;

namespace BusCoop
{
    public sealed partial class Entry
    {
        bool RegisterTraits()
        {
            if ((cast & Cast.Thumb)==0) return true;
            const string role="Game.BattleRole", type="BattleActiveBehaviorData";
            bool Hook(string owner,string name,ModPrefixHandler before,ModPostfixHandler after,params string[] args) =>
                ModHooks.Register(owner,name,prefix:before,postfix:after,parameterTypeNames:args,owner:HooksOwner);
            return Hook("CoreHelper","UpdateDiceResultData",BeforeChecks,AfterChecks,
                "System.Collections.Generic.List`1<DiceResultData>","System.Func`2<DiceResultData,System.Boolean>",
                "System.Boolean","System.Boolean","System.Boolean") &&
                Hook(role,"OnHit",BeforeHit,AfterHit,role,"System.Int32","MOD.DamageData","DamageAdditionalData",
                    "MOD.DamageSourceRecord","BattleSkillEffectLogData","UnityEngine.Events.UnityAction",
                    "Game.BattleSettlementContext","System.Int32","System.Boolean") &&
                Hook(type,"Run",StartDefence,FinishDefence,"System.Action`1<BattleActiveBehaviorData>") &&
                Hook(type,"TriggerHandOptionEffect",null,AfterTechnique,"MOD.EBattleSkillTrigger",
                    "BattleSkillEvent.ParamTransmitionData","System.Boolean","DiceResultData","BattleSkillEvent.TemporarySkillChanges");
        }

        readonly ConditionalWeakTable<object[],Combat.RollBatch> rollsInFlight=new();
        bool BeforeChecks(object self,object[] args,ref object result)
        {
            try
            {
                if (!running || !server || args?[0] is not List<DiceResultData> dice || dice.Count==0 ||
                    dice[0]?.Role is not BattleRole x || Match(x) is not Combat c || !c.CanRun ||
                    x.CurrentBehaviourData is not BattleActiveBehaviorData action || !action.IsRunning ||
                    !ReferenceEquals(action.RollDice,dice[0])) return true;
                var batch=c.BeforeRoll(action,dice);
                if (batch!=null) rollsInFlight.Add(args,batch);
            }
            catch(Exception e){Warn("联机战斗检定沿用原值 "+e.GetType().Name);}
            return true;
        }
        void AfterChecks(object self,object[] args,ref object result)
        {
            if (args==null || !rollsInFlight.TryGetValue(args,out var batch)) return;
            rollsInFlight.Remove(args);
            if (result is Task task) result=FinishRoll(task,batch);
            else batch.Restore();
        }
        async Task FinishRoll(Task task,Combat.RollBatch batch)
        {
            try { await task; }
            finally { batch.Restore(); }
            try { if (Match(batch.Actor)==batch.Owner) await batch.Owner.AfterRoll(batch); }
            catch(Exception ex){ Warn("联机对抗结算失败 "+ex.GetType().Name); }
        }
        bool BeforeHit(object self,object[] args,ref object result)
        {
            try
            {
                if (self is BattleRole t && args?[0] is BattleRole x && args[1] is int damage && damage>=0 &&
                    args[3] is DamageAdditionalData info && Match(t) is Combat c && c.CanRun &&
                    info.SourceType is EDamageSourceType.BattleSkill or EDamageSourceType.StrickBack or EDamageSourceType.Pursuit)
                    args[1]=c.GuardDamage(x,t,damage,info);
            }
            catch(Exception ex){ Warn("联机减伤回退 "+ex.GetType().Name); }
            return true;
        }
        void AfterHit(object self,object[] args,ref object result)
        {
            if (self is not BattleRole t || args?[0] is not BattleRole x || args[3] is not DamageAdditionalData info ||
                info.SourceType is EDamageSourceType.Buff or EDamageSourceType.DamageAttrInteraction ||
                result is not Task original || Match(t) is not Combat c || !c.CanRun || !c.Belongs(x) || x.IsAlly==t.IsAlly) return;
            var after=c.Contact(x,t,info);
            if (after!=null) result=Then(original,after);
        }
        bool StartDefence(object self,object[] args,ref object result)
        {
            try
            {
                if (running && server && self is BattleActiveBehaviorData a && a.Self!=null &&
                    Match(a.Self) is Combat c && c.CanRun) c.StartDefence(a);
            }
            catch(Exception e){ Warn("联机行动准备沿用原值 "+e.GetType().Name); }
            return true;
        }
        void FinishDefence(object self,object[] args,ref object result)
        {
            if (self is not BattleActiveBehaviorData a || result is not Task t || !running || !server ||
                Match(a.Self) is not Combat c || !c.CanRun) return;
            result=CompleteRun(t,c,a);
        }
        async Task CompleteRun(Task original,Combat c,BattleActiveBehaviorData a)
        {
            int round=c.DefenceRound;
            Guid session=c.DefenceSession;
            try { await original; }
            finally
            {
                if (original.Status!=TaskStatus.RanToCompletion || !c.CanRun || Match(a.Self)!=c)
                    c.CancelDefence(a,round,session);
            }
            try { await c.EndDefence(a,round,session); }
            catch(Exception e){ Warn("联机反击失败 "+e.GetType().Name); }
        }
        void AfterTechnique(object self,object[] args,ref object result)
        {
            if (self is not BattleActiveBehaviorData a || args?[0] is not EBattleSkillTrigger.DiceSuccess ||
                result is not Task t || Match(a.Self) is not Combat c || !c.CanRun) return;
            var actor=a.Self;
            int id=a.BattleSkillData?.Id ?? 0;
            if (id is not (885151 or 885152)) return;
            int round=c.DefenceRound;
            Guid session=c.DefenceSession;
            result=Then(t,()=>Match(actor)==c && c.CanRun && round==c.DefenceRound && session==c.DefenceSession ?
                c.Reload(actor,id) : Task.CompletedTask);
        }
    }

    internal sealed partial class Combat
    {
        internal sealed class RollBatch
        {
            internal Combat Owner;
            internal BattleRole Actor;
            internal BattleActiveBehaviorData Action;
            internal int Round;
            internal Guid Session;
            internal DiceResultData Attack;
            internal bool Opposed, Ready;
            internal readonly List<(DiceResultData die,int value,int adjusted,int reward,int penalty,bool eye,int beforeReward,int beforePenalty)> Items=new();
            internal void Restore()
            {
                foreach(var p in Items)
                {
                    if (p.die.CheckValue==p.adjusted) p.die.CheckValue=p.value;
                    // 原版 GetExDice 会清零临时骰，未投出的骰才回收本次加值。
                    if (p.die.TmpRewardDice==p.beforeReward+p.reward) p.die.TmpRewardDice=p.beforeReward;
                    if (p.die.TmpPunishDice==p.beforePenalty+p.penalty) p.die.TmpPunishDice=p.beforePenalty;
                }
            }
        }
        sealed class DefenceWindow
        {
            internal int Round;
            internal Guid Session;
            internal readonly HashSet<BattleRole> Evaded=new(), Connected=new(), Clashed=new();
            internal readonly Dictionary<BattleRole,int> Assisted=new();
            internal int FutureStatus, FutureAtStart, FutureCarry;
            internal bool Executed;
            internal readonly Dictionary<BattleDefenceData,EBattleDefenceType> Native=new();
            internal void Restore()
            {
                foreach(var p in Native)
                    if (p.Key.DefenceType==EBattleDefenceType.DodgeOnly) p.Key.DefenceType=p.Value;
                Native.Clear();
            }
        }
        readonly Dictionary<BattleActiveBehaviorData,DefenceWindow> incoming=new();
        internal int DefenceRound=>fight.Round;
        internal Guid DefenceSession=>room.Host.AttackSession;
        internal void StartDefence(BattleActiveBehaviorData a)
        {
            if (!a.IsAttackAction || !InBattle(a.Self)) return;
            // RunCore 会先解析行动的目标列表，须在这一步之前声明群体攻击。
            if (a.BattleSkillData?.Id==885304) RefreshDeer(a);
            if (HasEye(a.Self) && a.BattleSkillData?.Id!=885125) Watch(a);
        }
        DefenceWindow Watch(BattleActiveBehaviorData a)
        {
            if (incoming.TryGetValue(a,out var w)) return w;
            w=new DefenceWindow{Round=fight.Round,Session=room.Host.AttackSession};
            if (a.IsAttackAction && a.BattleSkillData?.Id!=885125 && HasEye(a.Self) &&
                (!team.TryGetValue(a.Self,out var m) || !PartyCards.Managed(m.Type,a.BattleSkillData?.Id??0)))
            {
                w.FutureStatus=FutureId(a.Self);
                w.FutureAtStart=Math.Min(5,Count(a.Self,w.FutureStatus));
            }
            return incoming[a]=w;
        }
        internal void RecordEffect(BattleActiveBehaviorData a)
        {
            if (incoming.TryGetValue(a,out var w)) w.Executed=true;
        }
        internal void ClearDefences()
        {
            foreach(var window in incoming.Values) window.Restore();
            incoming.Clear();
        }
        internal void CancelDefence(BattleActiveBehaviorData a,int round,Guid session)
        {
            if(!incoming.TryGetValue(a,out var w) || w.Round!=round || w.Session!=session) return;
            incoming.Remove(a);
            w.Restore();
        }
        static bool Dodge(DiceResultData die) => die.CheckType==EDiceValueType.ExtraAttr && die.CheckId==(int)ERoleExtraAttribute.Dodge;
        static bool Actual(DiceResultData d) => d?.Role!=null && !d.IsNoRoll && d.CheckType!=EDiceValueType.None &&
            d.CheckValue>0 && d.FixedResult==EDiceResult.None;
        internal RollBatch BeforeRoll(BattleActiveBehaviorData action,List<DiceResultData> dice)
        {
            var x=action.Self;
            if (!CanRun || !InBattle(x) || action.BattleSkillData?.Id==PartyCards.Execute && !Actual(dice[0])) return null;
            var defenders=dice.Skip(1).Where(d=>Actual(d) && InBattle(d.Role) && d.Role.IsAlly!=x.IsAlly &&
                action.Targets?.Contains(d.Role)==true).ToArray();
            bool opposed=Actual(dice[0]) && defenders.Any(d=>d.IsSkillCompareDice || dice[0].IsSkillCompareDice ||
                Dodge(d) && action.IsAttackAction);
            var batch=new RollBatch{Owner=this, Actor=x, Action=action, Attack=dice[0], Round=fight.Round,
                Session=room.Host.AttackSession, Opposed=opposed, Ready=ReadyEye(x)};
            var watch=Watch(action);
            foreach(var die in new[]{dice[0]}.Concat(defenders).Distinct())
            {
                if (!Actual(die)) continue;
                var a=die.Role;
                var t=a==x ? (attacks.TryGetValue(action,out var strike) ? strike.DeerPrimary : null) ??
                    action.Targets?.FirstOrDefault(y=>y!=null && y.IsAlly!=x.IsAlly) ?? defenders.FirstOrDefault()?.Role : x;
                bool dodge=Dodge(die) && a!=x && action.IsAttackAction && action.BattleSkillData?.Id!=PartyCards.Execute;
                bool eye=ReadyEye(a);
                bool dedicated=WearsEye(a);
                int charge=eye?Math.Min(30,Count(a,ChargeId(a))):0;
                int future=Math.Min(5,Count(a,FutureId(a))), duel=DuelLevel(a,t);
                int bonus=charge*(dodge && dedicated?2:1)+future*(opposed?5:2)+duel*2+2*Math.Min(5,Count(a,Manual));
                if (die.CheckType is EDiceValueType.Skill or EDiceValueType.Unite &&
                    die.CheckId is (int)EExploreSkill.Combat or (int)EExploreSkill.Motion)
                    bonus+=future+(die.CheckId==(int)EExploreSkill.Combat?Count(a,97264006)/3:0);
                int reward=(opposed && dedicated?1:0)+(opposed && Equipped(a,885315)?1:0)+
                    (future>=5 && action.MagicData==null?1:0)+(duel>=3?1:0);
                int penalty=dodge && HasEye(a) && a.GetBuff(HeatId(a))!=null ? 1 : 0;
                if (Count(a,Tendon)>0)
                {
                    bonus-=5;
                    if (die.CheckType==EDiceValueType.Skill && die.CheckId==(int)EExploreSkill.Combat) bonus-=10;
                    if (die.CheckType==EDiceValueType.Skill && die.CheckId==(int)EExploreSkill.Motion) bonus-=5*Count(a,Tendon);
                }
                if (a==x && t!=null && die.CheckId==(int)EExploreSkill.Combat)
                {
                    int levels=Math.Min(5,Count(t,Duel));
                    bonus+=action.BattleSkillData?.Id switch {
                        885301 when opposed && Count(t,Tremor)+Count(t,Scorch)>=3=>5,
                        885303 when levels>=2=>5, 885304=>5*(levels/2),_=>0};
                }
                if (dodge && HasEye(a) && !a.IsUnableAct && a.CurrentDefenceData is BattleDefenceData defence &&
                    defence.RollDice==die && defence.DefenceType!=EBattleDefenceType.None)
                {
                    if (watch.Assisted.TryGetValue(a,out int prior)) reward+=prior;
                    else if(charge>=5) reward+=dedicated || charge>=10 ? 2 : 1;
                    if (dedicated && action.MagicData==null && action.ActionType!=EBattleActionType.Throw)
                    {
                        watch.Native.TryAdd(defence,defence.DefenceType);
                        defence.DefenceType=EBattleDefenceType.DodgeOnly;
                    }
                }
                int check=die.CheckValue;
                int adjusted=check<100 || bonus<0 ? Math.Clamp(check+bonus,1,100) : check;
                batch.Items.Add((die,check,adjusted,reward,penalty,eye,die.TmpRewardDice,die.TmpPunishDice));
                die.CheckValue=adjusted; die.TmpRewardDice+=reward; die.TmpPunishDice+=penalty;
            }
            return batch;
        }
        async Task GrantFuture(BattleRole a,bool ready,bool opposed=true)
        {
            if (!ready || !InBattle(a) || (Imperfect(a) ? !opposed : !WearsEye(a) || !HasTrait(a,885156))) return;
            int id=FutureId(a);
            if (Count(a,id)<5) await Effects.Layers("traits.future.",a,a,id,1);
        }
        async Task MarkDuel(BattleRole a,BattleRole t)
        {
            if (HasTrait(a,885322) && InBattle(t) && Count(t,Duel)<5)
                await Effects.Layers("traits.duel.",t,a,Duel,1);
        }
        internal async Task AfterRoll(RollBatch r)
        {
            bool Live()=> CanRun && fight.Round==r.Round && room.Host.AttackSession==r.Session && InBattle(r.Actor);
            if(!Live() || !incoming.TryGetValue(r.Action,out var w))return;
            var x=r.Actor;
            bool lost=false;
            int won=0;
            foreach(var item in r.Items)
            {
                var d=item.die; var a=d.Role;
                if (!Live() || a==null || a==x || !InBattle(a) || d.Result==EDiceResult.None) continue;
                bool dodge=Dodge(d) && r.Action.IsAttackAction && r.Action.BattleSkillData?.Id!=PartyCards.Execute;
                if(dodge && item.eye && !a.IsUnableAct && a.CurrentDefenceData is BattleDefenceData defence &&
                    defence.RollDice==d && defence.DefenceType!=EBattleDefenceType.None && Count(a,ChargeId(a))>=5 &&
                    w.Assisted.TryAdd(a,WearsEye(a) || Count(a,ChargeId(a))>=10 ? 2 : 1))
                    await SpendEye(a);
                if (!Live()) return;
                int success=EDiceResult.Success.GetLevel();
                int attack=r.Attack.Result.GetLevel(), defend=d.Result.GetLevel();
                bool clash=r.Opposed && (dodge || d.IsSkillCompareDice || r.Attack.IsSkillCompareDice) &&
                    r.Attack.Result!=EDiceResult.None;
                // 只登记真正投过的双方对抗。普通失败、固定骰及被强制闪避的对象没有追击资格。
                if (clash && attacks.TryGetValue(r.Action,out var strike) &&
                    strike.Id is (885126 or 885128 or 885304) && strike.Victims.TryGetValue(a,out var v))
                    v.Lost=defend>=attack;
                if(clash && w.Clashed.Add(a))
                {
                    await MarkDuel(x,a);
                    if(!Live()) return;
                    await MarkDuel(a,x);
                    if (attack>defend) won++; else lost=true;
                    var winner=attack>defend?x:a;
                    if (Math.Max(attack,defend)>=success && Equipped(winner,885315))
                        await Change(winner,ERoleExtraAttribute.CurrentSan,1);
                    if(defend>=attack && (defend>=success || !dodge)) await GrantFuture(a,item.eye);
                    else if (Count(a,FutureId(a))>0) await ClearStatus(a,FutureId(a));
                }
                if(!dodge || !HasEye(a) || !Live() || (!r.Attack.IsNoRoll && attack<success)) continue;
                if (defend<success || (!r.Attack.IsNoRoll && defend<attack)) { w.Connected.Add(a); continue; }
                if (!clash) await GrantFuture(a,item.eye,false);
                if (Imperfect(a))
                {
                    await Change(a,ERoleExtraAttribute.CurrentSan,1);
                    continue;
                }
                if (a.CurrentDefenceData!=null && w.Native.ContainsKey(a.CurrentDefenceData)) w.Evaded.Add(a);
                var st=State(a);
                await Change(a,ERoleExtraAttribute.CurrentSan,st.DodgeSan++<2?2:1);
                if(st.DodgeBreath++<2 && Live()) await Effects.Layers("traits.breath.",a,a,Breath,1+HeartBonus(a));
            }
            if(!Live())return;
            if(lost)
            {
                if (attacks.TryGetValue(r.Action,out var s)) s.FutureAtStart=0;
                w.FutureAtStart=w.FutureCarry=0;
                if (Count(x,FutureId(x))>0) await ClearStatus(x,FutureId(x));
            }
            else for(int i=0;i<won && Live();i++)await GrantFuture(x,r.Ready);
        }
        readonly ConditionalWeakTable<DamageAdditionalData,StrikeContact> pursuits=new();
        int AfterPursuit(BattleRole target,int damage,RoleHitData detail)
        {
            // 易损和暴击结算后再取一成。按本次接触的数据定位，避免异步回调切槽后借到下一刀的尾数。
            if (damage<=0 || detail?.AddData is not DamageAdditionalData info ||
                !pursuits.TryGetValue(info,out var hit) || hit.Target!=target ||
                hit.Action.Member.Actor!=detail.Attacker || !LiveAttack(hit.Action)) return damage;
            return hit.Victim.Reduce(damage);
        }
        internal int GuardDamage(BattleRole x,BattleRole t,int damage,DamageAdditionalData info)
        {
            int reduction=5*(DuelLevel(t,x)+Math.Min(5,Count(t,Manual)));
            if (reduction>0) damage=(int)(((long)damage*(100-reduction)+50)/100);
            if (info.SourceType!=EDamageSourceType.BattleSkill || additionalDamage.Value) return damage;
            // DealCalculatedDamage 在计算护甲后调用 OnHit，限本段首次接触，防止派生的追伤也被缩放。
            var current=contact.Value;
            if (current!=null && current.Data==null && current.Target==t && current.Action.Member.Actor==x &&
                LiveAttack(current.Action))
            {
                current.Data=info;
                if (current.Victim.Pursuit)
                {
                    pursuits.Remove(info);
                    pursuits.Add(info,current);
                }
            }
            else if (current==null && x.CurrentBehaviourData is BattleActiveBehaviorData a &&
                a.IsRunning && a.Self==x && incoming.TryGetValue(a,out var w) && w.FutureAtStart>0 &&
                w.Round==fight.Round && w.Session==room.Host.AttackSession && a.Targets?.Contains(t)==true)
            {
                long scaled=(long)damage*w.FutureAtStart*50+w.FutureCarry;
                damage=(int)Math.Min(int.MaxValue,damage+scaled/1000);
                w.FutureCarry=(int)(scaled%1000);
            }
            return damage;
        }
        internal Func<Task> Contact(BattleRole x,BattleRole t,DamageAdditionalData hit)
        {
            if (additionalDamage.Value) return null;
            if (x.CurrentBehaviourData is BattleActiveBehaviorData action && incoming.TryGetValue(action,out var w))
                w.Connected.Add(t);
            int weapon=hit.IsWeaponDamage ? hit.Weapon?.Config?.ItemId ?? hit.Weapon?.Id ?? 0 : 0;
            var current=contact.Value;
            bool imperfect=Imperfect(x) && !(current?.Data==hit && current.Victim.Pursuit);
            if(!ReadyEye(t) && !imperfect && weapon is not (885211 or 885213)) return null;
            int round=fight.Round;
            Guid session=room.Host.AttackSession;
            return async () =>
            {
                bool Live()=>CanRun && fight.Round==round && room.Host.AttackSession==session && InBattle(t);
                if(!Live())return;
                if (ReadyEye(t))await SpendEye(t);
                if(!Live() || !InBattle(x))return;
                if (imperfect && Imperfect(x) && Count(t,Tremor)+Count(t,Scorch)>0 && !State(x).ImperfectBurst)
                {
                    State(x).ImperfectBurst=true;
                    await Burst(x,t,1);
                    if (!Live() || !InBattle(x)) return;
                }
                if(weapon==885211 && await Shot(x,1,false) && Live())
                {
                    await Effects.Layers(null,t,x,Burn,1);
                    await AddTremor(x,t,1);
                    if (Live()) await AdditionalDamage(x,t,rolls.Next(1,7),EDamageType.Ordinary);
                    if(Live())await Burst(x,t,1);
                }
                else if(weapon==885213)
                {
                    await AddTremor(x,t,2);
                    if(hit.SourceType==EDamageSourceType.StrickBack && Live())
                    { await ConvertTremor(x,t); await Burst(x,t,1); }
                }
            };
        }
        internal async Task EndDefence(BattleActiveBehaviorData a,int round,Guid session)
        {
            if(!incoming.TryGetValue(a,out var w) || w.Round!=round || w.Session!=session)return;
            incoming.Remove(a); w.Restore();
            var x=a.Self;
            bool Live()=>CanRun && w.Round==fight.Round && room.Host.AttackSession==w.Session && InBattle(x);
            if (Live() && a.IsCompleted && w.Executed && w.FutureStatus!=0 && Count(x,w.FutureStatus)>0)
                await ClearStatus(x,w.FutureStatus);
            if(!Live() || !a.IsCompleted || !a.IsAttackAction || a.MagicData!=null || a.ActionType==EBattleActionType.Throw ||
                a.BattleSkillData?.Id is 885125 or PartyCards.Execute) return;
            foreach(var defender in w.Evaded)
            {
                if (!Live() || w.Connected.Contains(defender) || !team.TryGetValue(defender,out var m) ||
                    !Active(m) || m.Type!=Fighter.Valenna || defender.IsUnableAct || !WearsEye(defender) || !Enemy(defender,x)) continue;
                var skill=new BattleSkillData{Id=885125,RoleKey=defender.Key};
                skill.Reload(defender.Key);
                if(skill.Config==null) continue;
                var counter=new Attack{Member=m,Round=w.Round,Session=w.Session,Id=885125,Skill=skill,Target=x};
                await ResolveThumb(counter,x);
                if (Live() && counter.Hit)await Follow(m,x,w.Round);
            }
        }
    }
}
