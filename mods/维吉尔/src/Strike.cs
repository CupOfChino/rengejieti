using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using BattleSkillEvent;
using BusCombat;
using Game;
using Game.SkillData;
using GamePlayEvent;
using HarmonyLib;
using MOD;
using UnityEngine;
using B=BusCombat.BattleStatus;
using R=Vergil945.Rules;

namespace Vergil945
{
    internal sealed class Strike
    {
        sealed class Target {
            internal bool Attempted,Hit,Lost,Dodge,Clash;
            internal int Flat,Percent;
            internal EDiceResult Result;
            internal readonly R.Ledger Ledger=new();
        }
        sealed class Segment:DamageAdditionalData {internal int Bonus;internal bool Landed;}
        static readonly ConditionalWeakTable<BattleActiveBehaviorData,Strike> Actions=new();
        readonly Dictionary<BattleRole,Target> results=new();
        readonly BattleFightContent fight=CurrentGame.FightContent;
        readonly BattleActiveBehaviorData action;
        readonly BattleRole owner;
        readonly BattleSkillData skill;
        readonly int id,mang,initial,capacityCount;
        readonly bool counter;
        bool played,offense;
        ClashOutcome coinResult;
        readonly int round=CurrentGame.FightContent.Round;

        static ClashPower Power(BattleActiveBehaviorData a,BattleRole t,Strike use){
            int move=a.BattleSkillData.Id,stacks=Stacks(t);
            return new ClashPower(a.BattleSkillData.Config.Name.InputText,R.BasePower(move),
                R.FacePower(move,use.mang,stacks),R.Segments(move),
                BattleClash.Heads(a.Self,R.CoinChanceBonus(move,use.initial,stacks)),
                R.Ego(move)?ClashCoin.Red:ClashCoin.Normal);
        }
        internal static int SkillBonus(BattleActiveBehaviorData a,BattleRole t){
            int move=a.BattleSkillData.Id;
            if(!Battle.Mine(a.Self)||!R.Attack(move))return 0;
            // 皇帝战、试战都只有一个敌人。这里只读本招和「心」，不把拼点修正当增伤。
            var use=new Strike(a.Self,a.BattleSkillData,new[]{t},a);
            return use.results.TryGetValue(t,out var row)?row.Percent+(use.Heart?50:0):0;
        }
        internal static ClashPower Preview(BattleActiveBehaviorData a,BattleRole t){
            if(!R.Can(Battle.Kind(a.Self),Battle.Bloomed(a.Self),a.BattleSkillData.Id))return null;
            // 试选只需主目标。不要替换原始 Targets，也不要将这次试算写入 Actions。
            var use=new Strike(a.Self,a.BattleSkillData,new[]{t},a);
            return use.results.ContainsKey(t)?Power(a,t,use):null;
        }
        internal static ClashMove Clash(BattleActiveBehaviorData a,BattleRole t){
            int move=a.BattleSkillData.Id;
            if(!R.Can(Battle.Kind(a.Self),Battle.Bloomed(a.Self),move))return null;
            bool ready=Actions.TryGetValue(a,out var use)&&use.round==CurrentGame.FightContent.Round&&
                use.fight==CurrentGame.FightContent&&use.id==move;
            if(!ready)use=new Strike(a.Self,a.BattleSkillData,a.Targets,a);
            if(use.played||!use.results.ContainsKey(t))return null;
            return new ClashMove(Power(a,t,use),use.Consume){
                Prepare=async ()=>{
                    if(ready)return;
                    Actions.Remove(a);Actions.Add(a,use);
                    await use.Start(Task.CompletedTask);
                },
                OnResult=result=>{
                    if(!result.Remains)use.played=true;
                    return Task.CompletedTask;
                }
            };
        }

        async Task Consume(ClashOutcome result){
            if(played||!Alive())return;
            coinResult=result;
            foreach(var row in results.Values){
                row.Attempted=row.Hit=true;row.Lost=result.Defeated;row.Result=EDiceResult.Success;
            }
            await Finish(Task.CompletedTask);
        }
        static int Stacks(BattleRole role)=>B.Layers(role,B.BurnId)+B.Layers(role,B.BleedId);
        static bool Gladius(MOD_Dynamic_Item item)=>item?.Config?.ItemId==R.Sword||item?.Id==R.Sword;
        static bool Armed(BattleRole x)=>x?.Data?.Weapons?.Exists(Gladius)==true;
        bool Alive()=>Battle.Live(fight)&&Battle.Alive(owner)&&!CoreHelper.GameOptionIsBreak&&
            (counter||R.Can(Battle.Kind(owner),Battle.Bloomed(owner),id));
        bool Heart=>B.Layers(owner,R.Heart)>0;
        Strike(BattleRole actor,BattleSkillData weapon,IEnumerable<BattleRole> targets,BattleActiveBehaviorData a){
            owner=actor;skill=weapon;action=a;counter=a==null;
            id=counter&&Battle.Bloomed(owner)?R.Counter:skill.Id;
            initial=B.Layers(owner,B.BleedId);
            if(!counter&&actor.Data.GetRoleSanState() is not(ESanState.Weak or ESanState.Collapse))mang=R.Mang(id);
            var scope=targets.Where(t=>Battle.Alive(t)&&t.IsAlly!=actor.IsAlly&&
                R.CanTarget(actor.Data.ConfigId,t.Data.ConfigId)).Distinct().Take(R.Capacity(id)).ToArray();
            capacityCount=scope.Length;
            foreach(var t in scope)results.Add(t,Snapshot(t));
        }
        Target Snapshot(BattleRole t)=>new Target{
            Flat=id==R.Counter?0:R.Flat(id,Stacks(t)),
            Percent=R.Percent(id,initial+R.SelfBlood(id),B.Layers(t,B.BleedId),capacityCount,mang)
        };
        internal static (int Flat,int Permille) Bonus(DamageStep step){
            int flat=step.Extra?.SourceType==EDamageSourceType.BattleSkill && step.Data?.DB_Bonus==0 &&
                Battle.Coins(step.Source?.CurFightContent)?B.Layers(step.Source,B.StrongId)-B.Layers(step.Source,B.WeakId):0;
            if(!Battle.Mine(step.Source))return (flat,0);
            int heart=B.Layers(step.Source,R.Heart)>0?500:0;
            return (flat,heart+(step.Extra is Segment d?10*d.Bonus:0));
        }
        [HarmonyPatch(typeof(RoleData),nameof(RoleData.GetDiceBorderAddValue))]
        static class GazeRanks {
            static void Postfix(RoleData __instance,EDiceResult __0,EExploreSkill __2,ref int __result){
                if(__2==EExploreSkill.Combat&&__0 is EDiceResult.DiffSuc or EDiceResult.GreatSuccess&&
                    Battle.Mine(__instance.Role)&&__instance.Role.GetTraitData(R.Gaze)!=null)__result+=10;
            }
        }
        [HarmonyPatch(typeof(StatusDice),"Bonus")]
        static class Range {
            static void Postfix(BattleRole __0,EDiceValueType __1,int __2,bool __3,ref int __result){
                var rolls=StatusDice.Current;
                if(__0==null||rolls==null||!CurrentGame.IsInBattle)return;
                var other=rolls.FirstOrDefault(d=>d?.Role!=null&&d.Role.IsAlly!=__0.IsAlly)?.Role;
                if(other==null)return;
                if(__1==EDiceValueType.ExtraAttr&&__2==(int)ERoleExtraAttribute.Dodge&&
                    other.CurrentBehaviourData is {IsRunning:true,IsAttackAction:true,MagicData:null} attack&&
                    attack.Targets.Contains(__0)&&Armed(other))__result-=R.DodgePenalty(Stacks(__0));
                if(!__3||__2!=(int)EExploreSkill.Combat||__0.CurrentBehaviourData is not {IsRunning:true} a||
                    !Actions.TryGetValue(a,out var s)||!rolls.Contains(a.RollDice)||!s.results.TryGetValue(other,out var target))return;
                target.Clash=true;
                __result+=R.Clash(s.id,s.initial,Stacks(other),s.mang);
            }
        }
        async Task Start(Task previous){
            await previous;
            if(!Alive()||results.Count==0||id==R.Counter)return;
            if(mang>0)await owner.Data.ChangeAttr(true,new ChangeAttrData(ERoleExtraAttribute.CurrentSan,(-mang).ToString()),playAnim:false);
            await BattleSupport.PayBloodCost(owner,R.Cost(owner.Data.Hp.MaxValue));
            if(Alive()&&R.SelfBlood(id)>0)await B.Grant(owner,owner,B.BleedId,R.SelfBlood(id));
        }
        [HarmonyPatch(typeof(BattleActiveBehaviorData),"TriggerHandOptionEffect")]
        static class Use {
            static void Postfix(BattleActiveBehaviorData __instance,EBattleSkillTrigger __0,ref Task __result){
                var a=__instance;
                __result=BeforeEnemyRoll(__result,a,__0);
                int move=a.BattleSkillData?.Id??0;
                if(!Battle.Mine(a.Self)||!R.Attack(move))return;
                if(__0==EBattleSkillTrigger.ActionEnd){
                    if(Actions.TryGetValue(a,out var finished)){
                        Actions.Remove(a);
                        __result=finished.Finish(__result);
                    }
                    return;
                }
                if(BattleClash.Consumed(a))return;
                if(Actions.TryGetValue(a,out var prev)&&(prev.fight!=CurrentGame.FightContent||prev.round!=CurrentGame.FightContent.Round))
                    Actions.Remove(a);
                if(__0 is not (EBattleSkillTrigger.ActionStart or EBattleSkillTrigger.BeforeDiceCheck)||
                    !R.Can(Battle.Kind(a.Self),Battle.Bloomed(a.Self),move)||Actions.TryGetValue(a,out _))return;
                var use=new Strike(a.Self,a.BattleSkillData,a.Targets,a);
                Actions.Add(a,use);
                __result=use.Start(__result);
            }
        }
        [HarmonyPatch(typeof(BattleActiveBehaviorData),nameof(BattleActiveBehaviorData.ClearOnActionEnd))]
        static class Cleanup {
            static void Postfix(BattleActiveBehaviorData __instance){
                Actions.Remove(__instance);EndGaze(__instance);
            }
        }
        // 保存原生防守结果，普通未命中和闪避不能走红币对抗失败分支。
        static bool Dodge(DiceResultData d)=>d!=null&&!d.IsNoRoll&&
            (d.OriginExtraAttr==ERoleExtraAttribute.Dodge||d.CheckType==EDiceValueType.ExtraAttr&&d.CheckId==(int)ERoleExtraAttribute.Dodge);
        static bool Passed(EDiceResult d)=>d!=EDiceResult.None&&d.GetLevel()>=EDiceResult.Success.GetLevel();
        sealed class Batch {
            internal BattleActiveBehaviorData Action;
            internal List<DiceResultData> Dice;
            internal readonly HashSet<BattleRole> Countered=new();
        }
        static readonly System.Threading.AsyncLocal<Batch> Rolls=new();
        [HarmonyPatch(typeof(BattleActiveBehaviorData),nameof(BattleActiveBehaviorData.DiceShowAndTriggerEffectProcess))]
        static class BatchScope {
            static void Prefix(BattleActiveBehaviorData __instance,List<DiceResultData> ____targetDices,out Batch __state){
                __state=Rolls.Value;
                Rolls.Value=new Batch{Action=__instance,Dice=____targetDices};
            }
            static void Finalizer(Batch __state)=>Rolls.Value=__state;
        }
        [HarmonyPatch(typeof(BattleActiveBehaviorData),"ResolveForcedDodgesBeforeAttackEffect")]
        static class Forced {
            static void Postfix(BattleActiveBehaviorData __instance,ref Task<List<BeforeAttackEffectOnTargetContext>> __result){
                if(Actions.TryGetValue(__instance,out var s))__result=Observe(__result,s);
            }
            static async Task<List<BeforeAttackEffectOnTargetContext>> Observe(Task<List<BeforeAttackEffectOnTargetContext>> prior,Strike s){
                var list=await prior;
                if(list!=null)foreach(var c in list)if(c?.IsForcedDodge==true){
                    foreach(var role in new[]{c.OriginalTarget,c.ResolvedTarget})
                        if(role!=null&&s.results.TryGetValue(role,out var t))t.Dodge=true;
                }
                return list;
            }
        }
        [HarmonyPatch(typeof(BattleActiveBehaviorData),nameof(BattleActiveBehaviorData.ActionEffectProcess))]
        static class Result {
            static void Postfix(BattleActiveBehaviorData __instance,EDiceResult __0,List<BattleRole> __1,bool __5,bool __runOriginal,
                List<DiceResultData> ____targetDices,ref Task __result){
                if(!__5&&__runOriginal&&__0!=EDiceResult.None&&__1!=null&&Actions.TryGetValue(__instance,out var s))
                    __result=s.Resolve(__result,__0,__1.ToArray(),____targetDices);
            }
        }
        async Task Resolve(Task prior,EDiceResult roll,BattleRole[] targets,List<DiceResultData> defences){
            await prior;
            if(played||!Alive())return;
            foreach(var original in targets){
                if(original==null)continue;
                var t=SupportDefense.Target(action,original)??original;
                if(!Battle.Alive(t)||t.IsAlly==owner.IsAlly||!R.CanTarget(owner.Data.ConfigId,t.Data.ConfigId))continue;
                if(!results.TryGetValue(t,out var row)){
                    if(R.Capacity(id)!=1||results.Count!=1)continue;
                    results.Clear();results[t]=row=Snapshot(t);
                }
                if(row.Attempted)continue;
                var die=defences?.Find(d=>d?.Role==original&&!d.IsNoRoll);
                row.Attempted=true;
                row.Dodge|=Dodge(die)&&Passed(die.Result);
                row.Lost=R.Ego(id)&&!row.Dodge&&!Passed(roll)&&die!=null&&!Dodge(die)&&
                    (row.Clash||die.IsSkillCompareDice||action.RollDice?.IsSkillCompareDice==true);
                row.Hit=!row.Dodge&&(Passed(roll)||row.Lost);
                row.Result=row.Lost?EDiceResult.Success:roll;
            }
            if(results.All(p=>p.Value.Attempted||!Battle.Alive(p.Key)))await Finish(Task.CompletedTask);
        }
        async Task Finish(Task prior){
            await prior;
            if(played||!Alive())return;
            played=true;
            var targets=results.Where(p=>p.Value.Attempted&&Battle.Alive(p.Key)).Select(p=>p.Key).ToArray();
            if(targets.Length==0)return;
            await Film.Play(owner,targets,id,mang,Alive,t=>results[t].Hit,Hit,coinResult?.Removed??0);
        }
        static async Task Recover(BattleRole x,int loss){
            if(!Battle.Alive(x)||loss<=0)return;
            var s=Battle.For(x);
            s.Heal+=loss;
            int amount=s.Heal/10;s.Heal%=10;
            if(amount>0&&x.Data.Hp.Value<x.Data.Hp.MaxValue)
                await x.Data.ChangeAttr(true,new ChangeAttrData(ERoleExtraAttribute.CurrentHp,amount.ToString()),playAnim:false);
        }
        [HarmonyPatch(typeof(BattleRole),nameof(BattleRole.SetDamage),
            new[]{typeof(uint),typeof(bool),typeof(bool),typeof(RoleHitData),typeof(Game.BattleSettlementContext)})]
        static class Contact {
            static void Prefix(RoleHitData __3){if(__3?.AddData is Segment part)part.Landed=true;}
        }
        async Task Hit(int i){
            if(coinResult!=null&&coinResult.Power[i]<0)return;
            foreach(var pair in results.ToArray()){
                var t=pair.Key;var row=pair.Value;
                if(!row.Hit||!Alive()||!Battle.Alive(t)||(!counter&&Battle.Severed?.Invoke(action,t,i)==true))continue;
                var dmg=skill.Config.CustomDamage.Clone();
                if(coinResult!=null){
                    dmg.Value=coinResult.Power[i].ToString();
                    dmg.DB_Bonus=0f;
                }else{
                    int sides=B.DamageDieSides(owner,t,R.Die(id,i));
                    dmg.Value=(CoreHelper.RandomRange(1,sides+1)+row.Flat+mang).ToString();
                    dmg.DB_Bonus=1f;
                }
                var sword=owner.Data.Weapons?.Find(Gladius);
                bool blade=!R.Ego(id)&&id!=R.Counter&&sword!=null;
                var extra=new Segment{Bonus=row.Percent,Weapon=blade?sword:null,DiceResult=row.Result,IsWeaponDamage=blade,
                    EnableChangeDamageValue=true,SourceType=EDamageSourceType.BattleSkill};
                var source=new DamageSourceRecord{Source=owner,BattleSkill=skill,SourceType=DamageSourceRecord.EDamageSourceType.BattleSkill};
                var log=new BattleSkillEffectLogData{LogType=EBattleLogType.BattleSkill,EffectType=EBattleLogEffectType.Damage};
                int points=await CoreHelper.CalculationDamage(dmg,owner,t,extra);
                int hp=t.Data.Hp.Value;
                await t.OnHit(owner,row.Ledger.Scale(points,counter?2:row.Lost?10:1),dmg,extra,source,log);
                if(!extra.Landed||!Alive())continue;
                if(id!=R.Counter)await Recover(owner,hp-t.Data.Hp.Value);
                if(!Battle.Alive(t))continue;
                var status=R.Inflict(id,i,Heart,row.Lost);
                // 先用整笔燃烧削甲，仅余量参与上限和短剑溢出。穿透时本轮虫甲已为零。
                int fireLeft=Battle.FilterStatus(owner,t,B.BurnId,status.Fire);
                if(fireLeft>0){
                    int burn=B.Layers(t,B.BurnId);
                    int room=Math.Max(0,5-burn);
                    if(room>0)await B.Grant(owner,t,B.BurnId,Math.Min(room,fireLeft));
                    if(B.Layers(t,B.BurnId)>=5){
                        int heat=row.Ledger.Heat(burn,fireLeft,sword!=null);
                        if(heat>0)await B.Grant(owner,t,B.HeatDeviceId,heat);
                    }
                }
                if(status.Blood>0)await B.Grant(owner,t,B.BleedId,status.Blood);
                if(row.Lost||id==R.Counter||!Battle.Alive(t))continue;
                if(i==1){
                    if(id is 887403 or 887404 or R.Slash)await B.Grant(owner,t,B.VulnerableId);
                    if(id==887404&&!offense)offense=NextRoundBuffs.Queue(owner,owner,B.AttackLevelId,3);
                    if(id==887405)NextRoundBuffs.Queue(owner,t,B.DefenceLevelDownId,3);
                }
                int blood=B.Layers(t,B.BleedId);
                int blind=R.BlindCount(id,i,blood+B.Layers(owner,B.BleedId));
                if(blind>0)await B.GrantLayers(owner,t,R.Blind,blind,true,null);
                if(id==R.Internal&&i==2&&blood>=3)await t.GetBuff(B.BleedId).TriggerBuff(t,EBuffTriggerType.RoundStart);
                if(i>=2&&(!R.Ego(id)||id==R.Slash&&B.Layers(t,B.BurnId)>=3)){
                    if(t.GetBuff(B.BurnId) is BuffData fire&&B.Layers(t,B.BurnId)>0){
                        var data=new DamageData{DamageType=EDamageType.Explosion,Value=fire.CurLayer.ToString()};
                        var add=new DamageAdditionalData{SourceType=EDamageSourceType.BattleSkill,EnableChangeDamageValue=true};
                        int n=id==R.Slash?fire.CurLayer:await CoreHelper.CalculationDamage(data,owner,t,add);
                        n=row.Ledger.Scale(n,counter?2:1);
                        if(Battle.IsEmperor(t))n=(n+1)/2;
                        int before=t.Data.Hp.Value;
                        await t.SetDamage((uint)n,playAnim:false,hitData:new RoleHitData(data,add,n,0,false){Attacker=owner,Target=t});
                        await Recover(owner,before-t.Data.Hp.Value);
                        if(ReferenceEquals(fire,t.GetBuff(B.BurnId)))await fire.ChangeLayer(t,-1);
                    }
                }
                if(blade&&Battle.Alive(t))await SwordHit(owner,t);
            }
        }
        static async Task SwordHit(BattleRole x,BattleRole t){
            var s=Battle.For(x);
            int round=CurrentGame.FightContent.Round;
            bool first=s.FirstSword!=round;
            s.FirstSword=round;
            await B.Grant(x,t,B.HeatDeviceId,first?2:1);
            if(first&&B.Layers(t,B.BurnId)>0)await t.GetBuff(B.BurnId).TriggerBuff(t,EBuffTriggerType.RoundStart);
        }
        [HarmonyPatch(typeof(BattleRole),nameof(BattleRole.OnHit))]
        static class BasicSword {
            static void Postfix(BattleRole __instance,BattleRole __0,DamageAdditionalData __3,ref Task __result,bool __runOriginal){
                if(__runOriginal&&__3 is not Segment&&__3?.IsWeaponDamage==true&&Gladius(__3.Weapon)&&
                    __0!=null&&__instance.IsAlly!=__0.IsAlly)__result=After(__result,__0,__instance);
            }
            static async Task After(Task prior,BattleRole x,BattleRole t){
                await prior;
                if(Battle.Alive(x)&&Battle.Alive(t)&&CurrentGame.IsInBattle)await SwordHit(x,t);
            }
        }
        [HarmonyPatch(typeof(CoreHelper),nameof(CoreHelper.StrickBackProcess))]
        static class Counter {
            static bool Prefix(BattleRole __0,BattleRole __1,ref Task __result){
                var batch=Rolls.Value;
                if(Battle.Assist(__0)&&Battle.Alive(__1)&&!R.CanTarget(R.Guide,__1.Data.ConfigId)){
                    __result=Task.CompletedTask;return false;
                }
                if(!Battle.Mine(__0)||!Battle.Alive(__1)||__1.IsAlly==__0.IsAlly||batch?.Action.Self!=__1||
                    batch.Dice?.Any(d=>d.Role==__0&&Dodge(d)&&Passed(d.Result))!=true)return true;
                __result=batch.Countered.Add(__0)&&Battle.Alive(__0)?Answer(__0,__1):Task.CompletedTask;
                return false;
            }
            static async Task Answer(BattleRole x,BattleRole y){
                var skill=new BattleSkillData{RoleKey=x.Key,Id=Battle.Bloomed(x)?R.Internal:R.Cut};
                skill.Reload(x.Key);
                if(skill.Config==null)return;
                var s=new Strike(x,skill,new[]{y},null);
                if(!s.results.TryGetValue(y,out var row))return;
                await x.TriggerBuffs(EBuffTriggerType.StrickBackStart);
                try{
                    row.Attempted=row.Hit=true;row.Result=EDiceResult.Success;
                    await s.Start(Task.CompletedTask);
                    await s.Finish(Task.CompletedTask);
                }finally{if(s.Alive())await x.TriggerBuffs(EBuffTriggerType.StrickBackFinish);}
            }
        }
        // 只在实际指向向导后占用。多段、转火重投及内外两层回调共享同一个发放任务。
        internal sealed class GazeUse
        {
            private System.Threading.Tasks.Task _grant;
            internal System.Threading.Tasks.Task Once(Func<System.Threading.Tasks.Task> grant) =>
                _grant ??= grant();
        }
        private static readonly ConditionalWeakTable<BattleActiveBehaviorData,GazeUse> GazeActions = new();
        internal static void EndGaze(BattleActiveBehaviorData action) => GazeActions.Remove(action);

        // 等待虚弱实际入表才放行技能的使用事件。已完成的同招任务直接放行，不再调度。
        [HarmonyPatch(typeof(BattleActiveBehaviorData),nameof(BattleActiveBehaviorData.TriggeOptionEffect),
            new[]{typeof(EBattleSkillTrigger),typeof(ParamTransmitionData),typeof(DiceResultData)})]
        private static class GazeStart
        {
            [HarmonyPriority(Priority.First)]
            private static bool Prefix(BattleActiveBehaviorData __instance,EBattleSkillTrigger __0,
                ParamTransmitionData __1,DiceResultData __2,ref Task __result)
            {
                var ready=BeforeEnemyRoll(Task.CompletedTask,__instance,__0);
                if(ready.Status==TaskStatus.RanToCompletion)return true;
                __result=Resume(ready,__instance,__0,__1,__2,CurrentGame.FightContent);
                return false;
            }

            private static async Task Resume(Task ready,BattleActiveBehaviorData action,EBattleSkillTrigger trigger,
                ParamTransmitionData data,DiceResultData dice,BattleFightContent fight)
            {
                await ready;
                if(!ReferenceEquals(fight,CurrentGame.FightContent) || CoreHelper.GameOptionIsBreak ||
                    !Battle.Alive(action.Self))return;
                await action.TriggeOptionEffect(trigger,data,dice);
            }
        }

        // 正式版通过三参入口开始行动，掷骰和个别脚本招式直接进入五参入口。
        // 只在实际行动中判断。里恩会在同一 action 上反复换目标、掷骰和重投。
        private static Task BeforeEnemyRoll(Task prior,BattleActiveBehaviorData action,EBattleSkillTrigger trigger)
        {
            if(trigger==EBattleSkillTrigger.ActionEnd) { EndGaze(action); return prior; }
            if(trigger is not (EBattleSkillTrigger.ActionStart or EBattleSkillTrigger.Attack or EBattleSkillTrigger.BeforeDiceCheck)
                || !CurrentGame.IsInBattle || CoreHelper.GameOptionIsBreak ||
                action.Self is not { IsAlly:false } actor) return prior;
            bool rolling=trigger==EBattleSkillTrigger.BeforeDiceCheck;
            if(rolling && !action.IsRunning)return prior;
            var targets=rolling && action.CurDiceCheckTargets?.Count>0 ? action.CurDiceCheckTargets : action.Targets;
            var guide=targets?.Find(x=>Battle.Mine(x)&&Battle.Alive(x)&&x.GetTraitData(R.Gaze)!=null);
            if(guide==null || !Battle.Alive(guide) || !Battle.Alive(actor)) return prior;
            if(!rolling && !action.IsAttackAction &&
                action.TargetSelectType is not (ETargetSelect.Enemy_Single or ETargetSelect.Enemy_All or ETargetSelect.Enemy_Random))
                return prior;
            var counter=Reprisal.Value;
            var use=GazeActions.GetValue(action,_=>counter?.Actor==actor && counter.Target==guide ? counter.Use : new GazeUse());
            return AwaitGaze(prior,use,actor,guide);
        }

        // 只记录原生反击的真实双方。被黑手套或其它规则取消的反击不会进入 StrickBackStart。
        private sealed class CounterScope
        {
            internal BattleRole Actor,Target;
            internal readonly GazeUse Use=new();
        }
        private static readonly System.Threading.AsyncLocal<CounterScope> Reprisal=new();
        [HarmonyPatch(typeof(CoreHelper),nameof(CoreHelper.StrickBackProcess))]
        private static class CounterTarget
        {
            [HarmonyPriority(Priority.First+1)]
            private static void Prefix(BattleRole __0,BattleRole __1,out CounterScope __state)
            {
                __state=Reprisal.Value;
                Reprisal.Value=__0?.IsAlly==false && Battle.Mine(__1)
                    ? new CounterScope{Actor=__0,Target=__1} : null;
            }
            private static void Finalizer(CounterScope __state) => Reprisal.Value=__state;
        }

        internal static Task BeforeCounter(Task prior,BattleRole actor)
        {
            var counter=Reprisal.Value;
            return counter?.Actor==actor ? AwaitGaze(prior,counter.Use,actor,counter.Target) : prior;
        }

        private static async Task AwaitGaze(Task previous,GazeUse use,BattleRole actor,BattleRole target)
        {
            await previous;
            await use.Once(()=>ApplyWeak(actor,target));
        }

        private static async Task ApplyWeak(BattleRole attacker,BattleRole target)
        {
            if(CurrentGame.IsInBattle && !CoreHelper.GameOptionIsBreak && Battle.Mine(target) &&
                target.GetTraitData(R.Gaze)!=null && Battle.Alive(target) && Battle.Alive(attacker) &&
                attacker.IsAlly!=target.IsAlly) await B.Grant(target,attacker,B.WeakId);
        }
    }
}
