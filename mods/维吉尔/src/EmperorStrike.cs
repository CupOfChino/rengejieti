using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using BattleSkillEvent;
using BusCombat;
using Game;
using Game.SkillData;
using GamePlayEvent;
using HarmonyLib;
using MOD;
using B=BusCombat.BattleStatus;
using K=Vergil945.EmperorRules;

namespace Vergil945
{
    // 每次实际执行一个实例。选槽预览只读，不掷异常、不扣资源。
    internal sealed class EmperorStrike
    {
        sealed class Contact:DamageAdditionalData {internal bool Landed,NoCritical;}
        static readonly int[] RandomDebuffs={B.BurnId,B.BleedId,B.TremorId,B.RuptureId,B.SinkingId};
        readonly BattleActiveBehaviorData action;
        readonly BattleSkillData skill;
        readonly BattleRole x,main;
        readonly K.Move m;
        readonly BattleFightContent fight;
        readonly int round;
        BattleRole[] targets;
        readonly Dictionary<BattleRole,int> bonus=new();
        ClashOutcome outcome;
        bool pulled,finished;
        EmperorStrike(BattleActiveBehaviorData a,BattleRole t,K.Move move){
            action=a;skill=a.BattleSkillData;x=a.Self;main=t;m=move;fight=x.CurFightContent;round=fight.Round;
        }
        bool Live()=>Battle.Live(fight)&&Battle.Alive(x)&&fight.Round==round&&!CoreHelper.GameOptionIsBreak;
        internal static ClashMove Describe(BattleActiveBehaviorData a,BattleRole t){
            var move=K.Get(a.BattleSkillData.Id);
            if(move==null||!Battle.Alive(t)||!t.IsAlly)return null;
            var instance=new EmperorStrike(a,t,move);
            var coin=move.Coin switch {K.Kind.Red=>ClashCoin.Red,K.Kind.Sever=>ClashCoin.Sever,_=>ClashCoin.Normal};
            return new ClashMove(new ClashPower(move.Name,move.Power,move.Face,move.Count,50,coin,antiRed:move.AntiRed),
                instance.Attack){Prepare=instance.Prepare,OnResult=instance.Result};
        }
        internal static int SkillBonus(K.Move move,BattleRole t){
            int kinds=t.Data.BuffList.Where(b=>b?.Config?.BuffEffectType==EBuffEffectType.Negative&&
                !b.DisableBuff&&b.CurLayer>0).Select(b=>b.Id).Distinct().Count();
            return move.Bonus(kinds,B.Layers(t,K.Swarm));
        }
        async Task Prepare(){
            targets=action.Targets.Where(t=>Battle.Alive(t)&&t.IsAlly).Distinct().Take(m.Capacity).ToArray();
            foreach(var t in targets)bonus[t]=SkillBonus(m,t);
            if(m.Id==K.Scourge)await B.Grant(x,x,B.ChargeId,10);
            if(m.Id==K.Heart)await B.Grant(x,x,B.BreathId,K.Layers(10,4));
            if(m.Id==K.Guard)Battle.Crown(x).Guards[action]=main;
        }
        async Task Spend(int id,int count){
            var b=x.GetBuff(id);
            if(b!=null&&b.CurLayer>0&&count>0)await b.ChangeLayer(x,-Math.Min(count,b.CurLayer));
        }
        async Task Result(ClashOutcome r){
            if(!Live())return;
            if(m.Id==K.Scourge)await Spend(B.ChargeId,5);
            if(r.Defeated){
                await Battle.San(x,-K.LostSan(r.Clashes));
                if(m.Id==K.Heart)NextRoundBuffs.Queue(x,x,B.VulnerableId,5);
                if(m.Id==K.Guard)await Battle.San(main,15);
                return;
            }
            pulled=Battle.IsInvestigator(main);
            if(pulled)await Battle.San(x,-5);
            if(!Live())return;
            await AddBugs(main,Battle.Crown(x).Mind.Angry?6:3);
            if(m.Id==K.Heart)await B.Grant(x,x,B.BreathId,K.Layers(10,0));
            if(m.Id==K.Guard)NextRoundBuffs.Queue(x,main,B.BindId,3);
        }
        Task AddBugs(BattleRole t,int number)=>Battle.Pests(x,t,B.Layers(t,K.Swarm)+number);
        async Task Attack(ClashOutcome r){
            if(finished||!Live()||!r.Remains||targets==null)return;
            finished=true;outcome=r;
            await Film.Play(x,targets,m.Id,0,Live,t=>m.Hits&&Battle.Alive(t),Hit,r.Removed);
        }
        async Task Hit(int i){
            if(!Live()||!m.Hits||outcome.Power[i]<0)return;
            bool intact=i>=outcome.Lost;
            int charge=0;
            if(i==1&&m.Id==K.Scourge&&targets.Any(Battle.Alive)){
                charge=B.Layers(x,B.ChargeId);
                await Spend(B.ChargeId,charge);
            }
            foreach(var t in targets){
                if(!Live()||!Battle.Alive(t))continue;
                var dmg=skill.Config.CustomDamage.Clone();
                dmg.DB_Bonus=0;
                dmg.Value=outcome.Power[i].ToString();
                var extra=new Contact{SourceType=EDamageSourceType.BattleSkill,DiceResult=EDiceResult.Success,
                    EnableChangeDamageValue=true,NoCritical=m.Lock&&outcome.Defeated};
                var source=new DamageSourceRecord{Source=x,BattleSkill=skill,SourceType=DamageSourceRecord.EDamageSourceType.BattleSkill};
                var log=new BattleSkillEffectLogData{LogType=EBattleLogType.BattleSkill,EffectType=EBattleLogEffectType.Damage};
                int raw=await CoreHelper.CalculationDamage(dmg,x,t,extra);
                if(!Live()||!Battle.Alive(t))continue;
                int damage=K.Damage(raw,bonus[t],charge,outcome.Defeated,pulled&&t==main);
                var prior=Battle.NoStagger.Value;
                try{
                    if(m.Lock||outcome.Defeated)Battle.NoStagger.Value=t;
                    await t.OnHit(x,damage,dmg,extra,source,log);
                    if(!Live())return;
                    if(!Battle.Alive(t)){if(t.IsDeath)await Battle.San(x,-90);continue;}
                    if(!extra.Landed)continue;
                    await Apply(t,i,intact);
                    if(!Battle.Alive(t)){if(t.IsDeath)await Battle.San(x,-90);continue;}
                    if(Live())await AddBugs(t,K.OnHitPests(m.Id,i,Battle.Crown(x).Mind.Angry));
                }finally{Battle.NoStagger.Value=prior;}
            }
        }
        // 破盾按命中后余额结算。直接走 SetDamage，让保命、锁血与安瓿各自生效。
        async Task Apply(BattleRole t,int i,bool intact){
            int count=K.RandomLayers(m.Id,i);
            if(count>0)await B.Grant(x,t,RandomDebuffs[CoreHelper.RandomRange(0,RandomDebuffs.Length)],count);
            if(!Live()||!Battle.Alive(t))return;
            switch(m.Id){
                case K.Whip when i==2&&intact:
                    await B.Grant(x,x,B.BreathId,K.Layers(5,3));break;
                case K.Feast:
                    await Devour(t,intact);break;
                case K.Rustle:
                    if(i<3){
                        await B.Grant(x,t,B.TremorId,i==2?3:K.Layers(5,0));
                        if(i==2&&CoreHelper.RandomRange(0,2)==1)await Tremor.ConvertToScorch(x,t);
                    }else await Tremor.BurstBatch(x,t,1);
                    break;
                case K.Sever when intact:
                    await B.Grant(x,t,i==0?B.AttackLevelDownId:B.DefenceLevelDownId,5);break;
                case K.Banquet when intact:
                    if(i==0){
                        BattleSupport.SpendBarrier(t,int.MaxValue);
                        if(t.GetBuff(B.BloodShieldId)!=null)await t.RemoveBuff(B.BloodShieldId);
                        await B.GrantLayers(x,t,K.Paralysis,3,true,null);
                    }else await x.Data.ChangeAttr(true,new ChangeAttrData(ERoleExtraAttribute.CurrentHp,K.Quarter(x.Data.Hp.MaxValue).ToString()));
                    break;
                case K.Heart when intact:
                    int barrier=B.Layers(t,B.BloodBarrierId);
                    if(barrier>0)await t.SetDamage((uint)barrier,playAnim:false);
                    if(Live()&&Battle.Alive(t))await t.SetDamage((uint)K.Quarter(t.Data.Hp.MaxValue),playAnim:false);
                    break;
            }
        }
        async Task Devour(BattleRole t,bool intact){
            var buffs=t.Data.BuffList.Where(b=>b?.Config!=null&&!b.DisableBuff&&b.CurLayer>0&&
                b.Id!=K.Swarm&&b.Id!=EmperorShell.OrderMark&&
                (b.Config.BuffEffectType==EBuffEffectType.Negative||intact&&K.CanTake(b.Id))).ToArray();
            await Battle.Pests(x,t,B.Layers(t,K.Swarm)/2);
            foreach(var b in buffs){
                if(!Live()||!Battle.Alive(t)||!ReferenceEquals(t.GetBuff(b.Id),b))continue;
                int id=b.Id,n=b.CurLayer;
                await t.RemoveBuff(id);
                if(!Live()||n<=0||t.GetBuff(id)!=null)continue;
                if(id==B.BleedId||id==B.BurnId)await B.Grant(t,x,id,n);
                else await B.GrantLayers(t,x,id,n,true,null);
            }
            if(Live()&&Battle.For(x).Shell?.Pests==0)NextRoundBuffs.Queue(x,x,B.PowerDownId,2);
        }
        [HarmonyPatch(typeof(BattleRole),nameof(BattleRole.SetDamage),new[]{typeof(uint),typeof(bool),typeof(bool),
            typeof(RoleHitData),typeof(BattleSettlementContext)})]
        static class RecordHit {
            static void Prefix(RoleHitData __3){if(__3?.AddData is Contact hit)hit.Landed=true;}
        }
        [HarmonyPatch(typeof(Poise),"TryCritical")]
        static class NoCritical {
            static bool Prefix(DamageAdditionalData __1,ref BuffData __result){
                if(__1 is not Contact{NoCritical:true})return true;
                __result=null;return false;
            }
        }
    }
}
