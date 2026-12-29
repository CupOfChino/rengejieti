using System;
using System.Linq;
using System.Collections.Generic;
using System.Threading.Tasks;
using BusCoop;
using Game;
using Game.SkillData;
using GamePlayEvent;
using MOD;
using ProjectX.Modding;
using UnityEngine;

public static partial class Scenarios
{
    static void TraitTests()
    {
        const string key="trait-room";
        var ctx=new ModContext();
        var entry=new Entry();
        CoreHelper.IsInNetworkWorld=true;
        CoreHelper.Fights.Clear();
        CoreHelper.BattleRecords.Clear();
        RuntimeModLoader.LoadedMods.Clear();
        foreach(string name in new[]{"BusCombat","ValennaBattle","ValennaInvestigator","LucioInvestigator"})
            RuntimeModLoader.LoadedMods.Add(new Loaded{Id="cupofchino."+name});
        MultiplayerNetworkManager.Instance=new();
        var fight=new BattleFightContent{Key=key,Round=1,EnterRoomFinish=true,CurrentPhase=EFightPhase.ActionStage};
        var a=new HeroRoleData{Key="alice",Controller="alice",BattleRecordKey=key,Custom_RoleModelName="valenna_investigator_v1",
            Custom_ProfessionId=886512,Traits=new[]{885141,885156,885142,885144,885155,885143}.Select(
                id=>new Trait{Id=id,IsInitGet=true,CurrentState=ETraitState.Wake}).ToList()};
        a.Equips.Add(new TestItem{Id=885112});
        a.Equips.Add(new TestItem{Id=885316});
        a.Weapons.Add(new TestItem{Id=885111});
        var foe=new BattleRole{Key="foe",IsAlly=false,BattleRecordKey=key};
        fight.Allies.Add(a);
        fight.CurWaveEnemies.Add(foe);
        CoreHelper.Fights.Add(key,fight);
        CoreHelper.BattleRecords.Add(key,new GameBattleRecord{RecordKey=key,Players=new(){a.Key}});
        void Wait(){ for(int i=0;i<8;i++){Time.realtimeSinceStartup+=.3f;ctx.Tick();} }
        void Do(Task t)=>t.GetAwaiter().GetResult();
        int Layers(int id)=>a.GetBuff(id)?.CurLayer??0;
        BattleActiveBehaviorData Attack(BattleRole x,BattleRole y,int id)=>x.CurrentBehaviourData=new(){
            Self=x, TargetsKey=new(){y.Key},ActionType=EBattleActionType.Attack,
            BattleSkillData=new BattleSkillData{Id=id,RoleKey=x.Key,SourceKey=x.Key+"."+id}};
        entry.OnLoad(ctx);
        try
        {
            Wait();
            Test(Layers(885135)==30 && Layers(885137)==10 && foe.GetBuff(885139)!=null &&
                a.Skills.Any(p=>p.Item1==885151) && a.Skills.Any(p=>p.Item1==885152),"开场义眼、弹药、狩猎和装填 "+string.Join("/",ctx.Log));
            var shot=Attack(a,foe,885124);
            Do(shot.Run());
            Wait();
            Test(Layers(885137)==8 && foe.Hits.Count==2 && foe.GetBuff(97264001)!=null,
                "两段攻击分别耗弹和施加震颤，刷新不补弹");
            var reload=Attack(a,foe,885152);
            void Refill()=>Do(ModHooks.Fire("TriggerHandOptionEffect",reload,new object[]{EBattleSkillTrigger.DiceSuccess}));
            Refill();
            Test(Layers(885137)==10,"快速装填补满");
            CoreHelper.TestShot=EDiceResult.Fail;
            Do(Attack(a,foe,885127).Run());
            CoreHelper.TestShot=EDiceResult.Success;
            Refill();
            Test(Layers(885137)==8,"补枪失败仍耗弹，快速装填每轮一次");
            BattleActiveBehaviorData Dodge(bool check)
            {
                var act=Attack(foe,a,1);
                act.IsRunning=act.IsCompleted=true;
                act.RollDice=new DiceResultData{Key=foe.Key,CheckType=EDiceValueType.Skill,CheckValue=50,Result=EDiceResult.Success};
                var die=new DiceResultData{Key=a.Key,CheckType=EDiceValueType.ExtraAttr,CheckId=(int)ERoleExtraAttribute.Dodge,
                    CheckValue=40,Result=EDiceResult.GreatSuccess,TmpRewardDice=1};
                a.CurrentDefenceData=new BattleDefenceData{RollDice=die,DefenceType=EBattleDefenceType.DodgeAndStrickBack};
                int bonus=0, value=0;
                Do(ModHooks.Fire("UpdateDiceResultData",null,new object[]{new List<DiceResultData>{act.RollDice,die}},
                    ()=>{bonus=die.TmpRewardDice;value=die.CheckValue;}));
                if(check) Test(value==100 && bonus==4 && die.CheckValue==40 && die.TmpRewardDice==1 &&
                    a.CurrentDefenceData.DefenceType==EBattleDefenceType.DodgeOnly,"义眼仅在投骰时加值并临时接管反击");
                return act;
            }
            void Hit()=>Do(ModHooks.Fire("OnHit",a,new object[]{foe,1,null,new DamageAdditionalData{SourceType=EDamageSourceType.BattleSkill}}));
            int before=foe.Hits.Count;
            var action=Dodge(true);
            Test(Layers(885135)==25 && Layers(885138)==1,"义眼闪避一次，获得未来");
            Do(ModHooks.Fire("Run",action,new object[]{null}));
            Do(ModHooks.Fire("Run",action,new object[]{null}));
            Test(foe.Hits.Skip(before).Count(h=>h.Item2==EDamageType.Ordinary)==2 &&
                a.CurrentDefenceData.DefenceType==EBattleDefenceType.DodgeAndStrickBack && Layers(885138)==1,
                "完整闪避只触发一次解兔，保留未来并恢复防御");
            before=foe.Hits.Count;
            action=Dodge(false);
            Hit();
            Do(ModHooks.Fire("Run",action,new object[]{null}));
            Test(foe.Hits.Count==before && Layers(885135)==15,"部分命中取消反击，闪避与受击各耗五点");
            action=Dodge(false);
            object fault=Task.FromException(new InvalidOperationException("cancel"));
            ModHooks.After["Run"](action,new object[]{null},ref fault);
            bool failed=false;
            try{Do((Task)fault);}catch(InvalidOperationException err){failed=err.Message=="cancel";}
            Test(failed && foe.Hits.Count==before && a.CurrentDefenceData.DefenceType==EBattleDefenceType.DodgeAndStrickBack,
                "失败行动归还防御，不反击，不吞原异常");
            Hit(); Hit();
            Test(a.GetBuff(885136)!=null && Layers(885135)==0,"义眼清空进入过热");
            var delayed=new TaskCompletionSource<bool>();
            object pending=delayed.Task;
            ModHooks.After["TriggerHandOptionEffect"](reload,new object[]{EBattleSkillTrigger.DiceSuccess},ref pending);
            fight.Round=2;Wait();
            delayed.SetResult(true);
            Do((Task)pending);
            Test(Layers(885137)==8 && Layers(885136)==10,"跨轮晚到的旧装填不补弹，过热只恢复一次");
            Refill();
            Test(Layers(885137)==10,"旧回调不会抢占当前轮的装填次数");
            for(int r=3;r<=4;r++){fight.Round=r;Wait();}
            Test(Layers(885135)==30 && a.GetBuff(885136)==null,"过热三轮恢复");
            var old=Dodge(false);
            var oldSession=Sync.Local(key).Session;
            fight.Blocked=a.Key;
            Wait();
            Test(a.CurrentDefenceData.DefenceType==EBattleDefenceType.DodgeAndStrickBack,
                "控制权丢失时立即归还防御，无需等待旧行动结束");
            fight.Blocked=null;Wait();
            Do(ModHooks.Fire("Run",old,new object[]{null}));
            Test(oldSession!=Sync.Local(key).Session && foe.Hits.Count==before,"重连后旧反击不补打");
            Dodge(false);
            fight.IsFightOver=true;
            Wait();
            Test(a.CurrentDefenceData.DefenceType==EBattleDefenceType.DodgeAndStrickBack && a.Skills.Count==0,
                "结束战斗直接清理未完成的反击窗口和临时技能");
            Test(!ctx.Log.Any(s=>s.Contains("失败")),"义眼与反击回调无报错 "+string.Join("/",ctx.Log));
        }
        finally {CoreHelper.TestShot=EDiceResult.Success; entry.OnUnload();}
        ThumbStrikeTests();
    }

    static void ThumbStrikeTests()
    {
        const string key="trait-strikes";
        var ctx=new ModContext();
        var entry=new Entry();
        CoreHelper.Fights.Clear();
        CoreHelper.BattleRecords.Clear();
        MultiplayerNetworkManager.Instance=new();
        var fight=new BattleFightContent{Key=key,Round=1,EnterRoomFinish=true,CurrentPhase=EFightPhase.ActionStage};
        var hero=new HeroRoleData{Key="alice",Controller="alice",BattleRecordKey=key,Traits=new()};
        hero.Equips.Add(new TestItem{Id=885157});
        fight.Allies.Add(hero);
        BattleRole Partner(string name,int id,params int[] traits)
        {
            var x=new PartnerRoleData{Key=name,Controller=hero.Key,BattleRecordKey=key,ConfigId=id,
                Traits=traits.Select(v=>new Trait{Id=v,IsInitGet=true}).ToList()};
            x.Equips.Add(new TestItem{Id=885316});
            fight.Allies.Add(x);
            return x;
        }
        var master=Partner("master",885101,885141,885144);
        var pupil=Partner("pupil",885300,885321,885322,885323,885324,885325);
        BattleRole Foe(string name,int duel=0)
        {
            var t=new BattleRole{Key=name,IsAlly=false,BattleRecordKey=key,PositionInBattle=fight.CurWaveEnemies.Count};
            if (duel>0) t.Buffs[885331]=new BuffData(885331){CurLayer=duel};
            fight.CurWaveEnemies.Add(t);
            return t;
        }
        var light=Foe("light");
        var immune=Foe("immune",5);
        immune.ImmuneSkillsData=new TestImmuneSkills();
        immune.ImmuneSkillsData.Skills.Add(885304);
        var main=Foe("main",5);
        var dodged=Foe("dodged");
        var plain=Foe("plain");
        CoreHelper.Fights.Add(key,fight);
        CoreHelper.BattleRecords.Add(key,new GameBattleRecord{RecordKey=key,Players=new(){hero.Key}});
        var raw=new Dictionary<BattleRole,int>();
        void Wait(){ for(int i=0;i<8;i++){Time.realtimeSinceStartup+=.3f;ctx.Tick();} }
        void Do(Task t)=>t.GetAwaiter().GetResult();
        int Layers(BattleRole a,int id)=>a.GetBuff(id)?.CurLayer??0;
        int Hits(BattleRole t,EDamageType type)=>t.Hits.Count(h=>h.Item2==type);
        bool Reduced(BattleRole t)=>raw.ContainsKey(t) &&
            t.Hits.Where(h=>h.Item2==EDamageType.Ordinary).Sum(h=>h.Item3)==(raw[t]+9)/10;
        BattleActiveBehaviorData Attack(BattleRole x,BattleRole target,int id)
        {
            var a=x.CurrentBehaviourData=new BattleActiveBehaviorData{Self=x,IsRunning=true,IsCompleted=true,
                TargetsKey=new(){target.Key},ActionType=EBattleActionType.Attack,
                BattleSkillData=new BattleSkillData{Id=id,RoleKey=x.Key,SourceKey=x.Key+"."+id}};
            object result=null;
            ModHooks.Before["Run"](a,new object[]{null},ref result);
            Do(a.Fire(EBattleSkillTrigger.ActionStart));
            return a;
        }
        void End(BattleActiveBehaviorData a)
        {
            Do(a.Fire(EBattleSkillTrigger.ActionEnd));
            object result=Task.CompletedTask;
            ModHooks.After["Run"](a,new object[]{null},ref result);
            Do((Task)result);
        }
        void Resolve(BattleActiveBehaviorData a,EDiceResult result,params BattleRole[] targets)=>
            Do(ModHooks.Fire("ActionEffectProcess",a,new object[]{result,targets.ToList(),false,false,null,false,null,false,null,false}));
        DiceResultData Die(BattleRole x,EDiceResult result)=>new(){Key=x.Key,CheckType=EDiceValueType.Skill,
            CheckId=(int)EExploreSkill.Combat,CheckValue=40,Result=result,IsSkillCompareDice=true};
        void Oppose(BattleActiveBehaviorData a,EDiceResult result,params DiceResultData[] dice)
        {
            a.RollDice=Die(a.Self,result);
            Do(ModHooks.Fire("UpdateDiceResultData",null,new object[]{new[]{a.RollDice}.Concat(dice).ToList()}));
        }
        entry.OnLoad(ctx);
        TestStrikeDamage.Observe=(t,n)=>raw[t]=raw.GetValueOrDefault(t)+n;
        try
        {
            Wait();
            Test(Layers(hero,885159)==30 && Layers(hero,885135)==0,"普通调查员单独安装残缺眼 "+string.Join("/",ctx.Log));
            var deer=Attack(pupil,light,885304);
            Test(deer.TargetSelectType==ETargetSelect.Enemy_All && deer.TargetsKey[0]==main.Key &&
                deer.TargetsKey.Count==4 && !deer.TargetsKey.Contains(immune.Key),"解鹿先找可选满决斗目标，排除技能免疫");
            Oppose(deer,EDiceResult.Success,Die(light,EDiceResult.GreatSuccess),Die(main,EDiceResult.Fail),
                Die(dodged,EDiceResult.GreatSuccess));
            Resolve(deer,EDiceResult.Fail,light,plain);
            Test(light.Hits.Count==0 && main.Hits.Count==0,"解鹿等全部分组判定再同步播放");
            object excluded=Task.FromResult<IReadOnlyCollection<string>>(new[]{dodged.Key});
            ModHooks.After["ApplyForcedDodgeTargetFilter"](deer,new object[]{new List<BattleRole>{dodged}},ref excluded);
            Do((Task)excluded);
            Resolve(deer,EDiceResult.Fail,dodged);
            Resolve(deer,EDiceResult.Success,main);
            Resolve(deer,EDiceResult.Success,main);
            End(deer);
            Test(Hits(main,EDamageType.Ordinary)==4 && Hits(light,EDamageType.Ordinary)==4 && Reduced(light) &&
                Hits(light,EDamageType.Explosion)==1 && Layers(light,104)==3 && Layers(light,97264002)==3 &&
                Layers(main,885331)==0 && Layers(pupil,885334)==1,
                "解鹿各自按开招决斗层数、对抗结果及尾数结算，败北最多引爆一次，重复结果不多算");
            Test(plain.Hits.Count==0 && immune.Hits.Count==0 && dodged.Hits.Count==0,
                "独立普通失败、免疫与强制闪避都不跟随主目标扣血");
            plain.Buffs[885331]=new BuffData(885331){CurLayer=4};
            var single=Attack(pupil,plain,885304);
            Oppose(single,EDiceResult.Success,Die(plain,EDiceResult.Fail));
            Resolve(single,EDiceResult.Success,plain);
            End(single);
            Test(single.TargetSelectType==ETargetSelect.Enemy_Single && Hits(main,EDamageType.Ordinary)==4 &&
                Layers(plain,885331)==5,"对抗后刚满五层的解鹿本次仍按单体结算");
            pupil.IsUnableAct=true; // 分离师傅的追击伤害和徒弟的自动协攻。
            foreach(int id in new[]{885126,885128})
            {
                var target=Foe("master-"+id);
                var move=Attack(master,target,id);
                Oppose(move,EDiceResult.GreatFail,Die(target,EDiceResult.Success));
                Resolve(move,EDiceResult.GreatFail,target);
                End(move);
                Test(Hits(target,EDamageType.Ordinary)==Combat.Faces(id).Length && Reduced(target) &&
                    Hits(target,EDamageType.Explosion)==1,id+" 真实败北按整招一成向上取整，原值 "+raw.GetValueOrDefault(target)+
                    "，实际 "+string.Join("/",target.Hits.Select(h=>h.Item2+" "+h.Item3))+" "+string.Join("/",ctx.Log));
            }
            var failed=Attack(master,plain,885126);
            int before=plain.Hits.Count;
            Oppose(failed,EDiceResult.Fail,new DiceResultData{Key=plain.Key,CheckType=EDiceValueType.Skill,
                CheckValue=40,FixedResult=EDiceResult.Success,Result=EDiceResult.Success});
            Resolve(failed,EDiceResult.Fail,plain);
            End(failed);
            Test(before==plain.Hits.Count,"固定对手骰不会误触败北追击");
            void Dodge(int expectedCheck,int expectedReward)
            {
                var a=Attack(plain,hero,1);
                a.RollDice=Die(plain,EDiceResult.Success);
                var d=new DiceResultData{Key=hero.Key,CheckType=EDiceValueType.ExtraAttr,
                    CheckId=(int)ERoleExtraAttribute.Dodge,CheckValue=40,Result=EDiceResult.GreatSuccess};
                hero.CurrentDefenceData=new BattleDefenceData{RollDice=d,DefenceType=EBattleDefenceType.DodgeAndStrickBack};
                int check=0,reward=0;
                Do(ModHooks.Fire("UpdateDiceResultData",null,new object[]{new List<DiceResultData>{a.RollDice,d}},
                    ()=>{check=d.CheckValue;reward=d.TmpRewardDice;}));
                Test(check==expectedCheck && reward==expectedReward &&
                    hero.CurrentDefenceData.DefenceType==EBattleDefenceType.DodgeAndStrickBack,
                    "残缺眼按充能分档奖励，保留原版防御 "+check+"/"+reward);
                End(a);
            }
            Dodge(70,2);
            Test(Layers(hero,885159)==25 && Layers(hero,885158)==1 && Layers(hero,885138)==0 &&
                hero.Net(ERoleExtraAttribute.CurrentSan)==1 && Layers(hero,97264010)==0,
                "残缺眼闪避消耗五点，真实对抗赢得瞬时预知，仅回一点理智");
            hero.GetBuff(885159).CurLayer=5;
            Dodge(50,1);
            Test(Layers(hero,885158)==2 && hero.GetBuff(885160)!=null && hero.GetBuff(885136)==null,
                "低电量的最后一次闪避仍获得瞬时预知，过热使用独立状态");
            var normal=Attack(hero,plain,99);
            Resolve(normal,EDiceResult.Success,plain);
            Test(TestStrikeDamage.Apply(hero,plain,10,normal.BattleSkillData)==11,"瞬时预知加成普通调查员的攻击");
            End(normal);
            Test(Layers(hero,885158)==0,"执行完普通攻击清除瞬时预知");
            var shaking=Foe("shaking");
            shaking.Buffs[97264001]=new BuffData(97264001){CurLayer=4};
            void Contact()=>Do(ModHooks.Fire("OnHit",shaking,new object[]{hero,1,null,
                new DamageAdditionalData{SourceType=EDamageSourceType.BattleSkill}}));
            Contact(); Contact();
            Test(Layers(shaking,97264001)==3,"每轮首次命中震颤敌人额外引爆一次");
            fight.Round++; Wait();
            Contact();
            Test(Layers(shaking,97264001)==2 && Layers(hero,885160)==10,"次轮刷新残缺眼引爆及过热");
            for(int i=0;i<2;i++){ fight.Round++; Wait(); }
            Test(Layers(hero,885159)==30 && hero.GetBuff(885160)==null,"残缺眼过热三轮恢复");
        }
        finally { TestStrikeDamage.Observe=null; entry.OnUnload(); }
    }
}
