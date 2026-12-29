using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Game;
using Game.SkillData;
using GamePlayEvent;
using MOD;

namespace BusCoop
{
    internal sealed partial class Combat
    {
        const int Eye = 885135, Heat = 885136, Ammo = 885137, Future = 885138;
        const int Foresight = 885158, ImperfectCharge = 885159, ImperfectHeat = 885160;
        const int Duel = 885331, Tendon = 885332, Manual = 885334, Scorch = 97264002;
        sealed class TraitState
        {
            internal int Round = -1, Ended = -1, DodgeSan, DodgeBreath, SwordHits, BurstRewards, Reloaded = -1;
            internal int Stagger, StunUntil, NextHaste, NextPower, NextDamage;
            internal BuffData Stun;
            internal bool Started, ImperfectBurst;
            internal int InstalledEye;
        }
        readonly Dictionary<BattleRole,TraitState> traitStates = new();
        TraitState State(BattleRole a)
        {
            if (!traitStates.TryGetValue(a, out var v)) traitStates[a] = v = new();
            return v;
        }
        static bool WearsWeapon(BattleRole a, int id, int alt = -1) =>
            a?.Data?.Weapons?.Exists(w => w != null && (w.Id == id || w.Config?.ItemId == id ||
                alt > 0 && (w.Id == alt || w.Config?.ItemId == alt))) == true;
        static bool HasTrait(BattleRole a, int id) => a?.Data?.GetTraitData(id) != null;
        static bool WearsEye(BattleRole a) => HasTrait(a, 885142) && Equipped(a, 885112);
        static bool Imperfect(BattleRole a) => a?.Data != null && Equipped(a,885157) && !WearsEye(a);
        static bool HasEye(BattleRole a) => WearsEye(a) || Imperfect(a);
        static int ChargeId(BattleRole a) => Imperfect(a) ? ImperfectCharge : Eye;
        static int HeatId(BattleRole a) => Imperfect(a) ? ImperfectHeat : Heat;
        static int FutureId(BattleRole a) => Imperfect(a) ? Foresight : Future;
        static bool ReadyEye(BattleRole a) => HasEye(a) && a.GetBuff(HeatId(a)) == null && Count(a, ChargeId(a)) > 0;
        static int HeartBonus(BattleRole a) => a.Data.GetTraitData(885155)?.CurrentState == ETraitState.Wake ? 1 : 0;
        static int Conditions(BattleRole t) => Count(t, Burn) + Count(t, Tremor) + Count(t, Scorch);
        static int DuelLevel(BattleRole a, BattleRole t) => t != null && a.IsAlly != t.IsAlly && HasTrait(a,885323)
            ? Math.Min(5,Count(t,Duel)) : 0;
        static async Task ClearStatus(BattleRole a, int id)
        {
            if (a.GetBuff(id) is BuffData b) await a.RemoveBuff(id, false, b.SourceKey);
        }
        static async Task Refill(BattleRole a, int id, int limit, int gain)
        {
            var b = a.GetBuff(id);
            if (b == null) await a.AddBuff(a,id);
            else if (b.CurLayer < limit) await b.ChangeLayer(a, Math.Min(limit-b.CurLayer, gain), true, false);
        }
        async Task PrepareTraits(BattleRole a, Fighter type, int round)
        {
            if (type != Fighter.Valenna && type != Fighter.Lucio && !HasTrait(a,885144) &&
                !WearsWeapon(a,885111,885211) && !HasEye(a) && !traitStates.ContainsKey(a)) return;
            var st = State(a);
            bool Live() => CanRun && fight.Round == round && InBattle(a);
            if (!st.Started && (HasTrait(a,885144) || WearsWeapon(a,885111,885211)))
            {
                await Refill(a,Ammo,10,10);
                st.Started = a.GetBuff(Ammo) != null;
            }
            if (!Live()) return;
            int charge=ChargeId(a), heat=HeatId(a);
            if (st.InstalledEye==ImperfectCharge && !Imperfect(a))
            {
                foreach(int id in new[]{ImperfectCharge,ImperfectHeat,Foresight})
                    if (Live()) await ClearStatus(a,id);
                st.InstalledEye=0;
            }
            if (Live() && HasEye(a) && st.InstalledEye!=charge)
            {
                if (a.GetBuff(heat)==null && a.GetBuff(charge)==null) await a.AddBuff(a,charge);
                if (a.GetBuff(heat)!=null || a.GetBuff(charge)!=null) st.InstalledEye=charge;
            }
            if (!Live() || st.Round == round) return;
            int previous = st.Round;
            st.Round = round;
            st.DodgeBreath = st.SwordHits = st.BurstRewards = 0;
            st.ImperfectBurst = false;
            if (type == Fighter.Valenna)
            {
                if (a.Data.BattleSkills?.Any(x=>x?.Id==885151) == false) await Skill(a,885151,true);
                if (Live() && HasTrait(a,885142) && a.Data.BattleSkills?.Any(x=>x?.Id==885152) == false)
                    await Skill(a,885152,true);
            }
            if (previous < 0 || !Live()) return;
            if (HasEye(a))
            {
                if (a.GetBuff(heat) is BuffData hot)
                {
                    await Refill(a,heat,30,10);
                    if (Live() && hot.CurLayer >= 30)
                    {
                        await Refill(a,charge,30,30);
                        if (Live() && a.GetBuff(charge)!=null) await ClearStatus(a,heat);
                    }
                }
                else await Refill(a,charge,30,10);
            }
            if (!Live()) return;
            int haste=st.NextHaste, power=st.NextPower, damage=st.NextDamage;
            st.NextHaste=st.NextPower=st.NextDamage=0;
            if (haste > 0) await Effects.Layers("traits.round.",a,a,97264007,haste);
            if (power > 0 && Live()) await Effects.Layers("traits.round.",a,a,97264006,power);
            if (damage > 0 && Live())
            {
                await Effects.Layers("traits.round.",a,a,97264004,damage);
                if (Live()) await Effects.Percent("traits.round.gun",a,2,Math.Min(damage,Count(a,97264004)));
            }
        }
        async Task EndTraits(BattleRole a, int round)
        {
            if (!traitStates.TryGetValue(a,out var st) || st.Ended >= round) return;
            st.Ended=round;
            await Effects.Release("traits.round.",a);
            if (!CanRun || fight.Round != round) return;
            if (st.Stun != null && st.StunUntil <= round && a.GetBuff(101) == st.Stun)
            {
                await ClearStatus(a,101);
                st.Stun=null;
            }
            foreach(int id in new[]{Tendon, Scorch, Tremor})
                if (CanRun && fight.Round == round && Count(a,id)>0)
                    await a.GetBuff(id).ChangeLayer(a,-1,false,false);
        }
        internal async Task Reload(BattleRole a,int id)
        {
            if (!CanRun || !InBattle(a) || !team.TryGetValue(a,out var member) || member.Type!=Fighter.Valenna) return;
            var st=State(a);
            if (id==885152)
            {
                if (!HasTrait(a,885142) || st.Reloaded == fight.Round) return;
                st.Reloaded=fight.Round;
            }
            await Refill(a,Ammo,10,10);
        }
        async Task SpendEye(BattleRole a)
        {
            if (!ReadyEye(a)) return;
            int charge=ChargeId(a), heat=HeatId(a), round=fight.Round;
            Guid session=room.Host.AttackSession;
            var eye=a.GetBuff(charge);
            await eye.ChangeLayer(a,-Math.Min(5,eye.CurLayer),false,false);
            if (CanRun && fight.Round==round && room.Host.AttackSession==session && InBattle(a) &&
                HasEye(a) && ChargeId(a)==charge && Count(a,charge)==0 && a.GetBuff(heat)==null)
                await a.AddBuff(a,heat);
        }
        async Task<bool> Shot(BattleRole a,int rounds,bool payFirst)
        {
            int round=fight.Round;
            Guid session=room.Host.AttackSession;
            bool Live()=>CanRun && fight.Round==round && room.Host.AttackSession==session && InBattle(a);
            var ammo=a.GetBuff(Ammo);
            if (!Live() || ammo==null || rounds<=0 || Count(a,Ammo)<rounds) return false;
            if (payFirst) await ammo.ChangeLayer(a,-rounds,false,false);
            if (!Live()) return false;
            var shot=new DiceResultData{Key=a.Key, CheckType=EDiceValueType.Skill, CheckId=(int)EExploreSkill.LongRange,
                OriginSkill=EExploreSkill.LongRange, CheckValue=CoreHelper.GetDiceCheckValue(a,EExploreSkill.LongRange)};
            await CoreHelper.UpdateDiceResultData(new List<DiceResultData>{shot});
            if (!shot.IsSuccess || !Live()) return false;
            if (!payFirst)
            {
                if (a.GetBuff(Ammo)!=ammo || Count(a,Ammo)<rounds) return false;
                await ammo.ChangeLayer(a,-rounds,false,false);
            }
            if (!Live()) return false;
            await Effects.Layers("traits.breath.",a,a,Breath,rounds);
            return true;
        }
        async Task<(bool spent,bool hit)> FireShot(Attack attack,int i)
        {
            var a=attack.Member.Actor;
            int cost=attack.Id switch {
                885124 or 885127 when i<2 => 1, 885128 when i<3 => 1,
                885129 when i==4 => Math.Min(5,Count(a,Ammo)), _=>0 };
            bool spent=cost>0 && Count(a,Ammo)>=cost;
            return (spent,spent && await Shot(a,cost,true));
        }
        async Task AddTremor(BattleRole a,BattleRole t,int amount)
        {
            if (amount<=0 || !CanRun || !InBattle(t)) return;
            State(t);
            await Effects.Layers(null,t,a,Count(t,Scorch)>0 ? Scorch : Tremor,amount);
        }
        async Task ConvertTremor(BattleRole a,BattleRole t)
        {
            int n=Count(t,Tremor);
            if (n==0 || Config(Scorch)==null || BuffHelper.HaveImmunizationBuff(t.Data,Scorch,false)) return;
            await Effects.Layers(null,t,a,Scorch,n);
            if (Count(t,Scorch)>0) await ClearStatus(t,Tremor);
        }
        // 原生分发器即使没有技能也会填 BattleSkill。区分补枪、焦灼爆炸和主攻击，避免二次触发命中效果。
        readonly AsyncLocal<bool> additionalDamage=new();
        async Task AdditionalDamage(BattleRole source,BattleRole target,int value,EDamageType type)
        {
            bool saved=additionalDamage.Value;
            try
            {
                additionalDamage.Value=true;
                await BattleRuntimeRuleDispatcher.DealCalculatedDamage(source,target,value,type,null,false);
            }
            finally { additionalDamage.Value=saved; }
        }
        // 参考框架 Tremor.Burst。只由房主推进意志槽，原生状态与爆炸伤害走游戏同步。
        async Task Burst(BattleRole a,BattleRole t,int times,bool empowered=false)
        {
            int round=fight.Round;
            for(int i=0;i<times && CanRun && fight.Round==round && InBattle(t) && InBattle(a);i++)
            {
                bool scorch=Count(t,Scorch)>0;
                var b=t.GetBuff(scorch?Scorch:Tremor);
                if (b==null || b.DisableBuff || b.CurLayer<=0 || BuffHelper.HaveImmunizationBuff(t.Data,97264003,false)) return;
                int layers=b.CurLayer, extra=layers>=5 ? Math.Min(3,layers/3) : 0;
                int fire=scorch?Count(t,Burn):0;
                var st=State(t);
                int threshold=Math.Max(1,t.Data.GetAttributeValue(EHeroAttribute.POW));
                int gain=(layers+1)/2;
                if (extra>0) gain=(gain*5+3)/4;
                if(t.GetBuff(101)==null)
                {
                    st.Stagger+=Math.Min(gain,Math.Max(1,threshold/3))*(empowered?2:1);
                    if(st.Stagger>=threshold)
                    {
                        st.Stagger=0;
                        await Effects.Layers("traits.stun.",t,a,101,1);
                        st.Stun=t.GetBuff(101);
                        st.StunUntil=round+1;
                    }
                }
                if (!CanRun || fight.Round!=round || !InBattle(t)) return;
                if (WearsWeapon(a,885111,885211) && State(a).BurstRewards++ < 3) State(a).NextDamage++;
                else if (WearsWeapon(a,885310,885311) && State(a).BurstRewards++ < 3) State(a).NextPower+=2;
                if (b==t.GetBuff(b.Id)) await b.ChangeLayer(t,-1-extra,false,false);
                if (!scorch || !CanRun || !InBattle(t)) continue;
                if (fire>0 && t.GetBuff(Burn) is BuffData burn) await burn.ChangeLayer(t,-1,false,false);
                int damage=extra>0?(layers+fire)*5/8:(layers+fire)/2;
                if (damage>0 && CanRun && InBattle(t))
                    await AdditionalDamage(a,t,damage*(empowered?2:1),EDamageType.Explosion);
            }
        }
    }
}
