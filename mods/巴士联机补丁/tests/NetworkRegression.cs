using System;
using System.Linq;
using System.Threading.Tasks;
using BusCoop;
using Game;
using Game.SkillData;
using MOD;
using ProjectX.Modding;
using UnityEngine;

public enum ERoleType { Human, Investigator, Partner, Monster }
namespace MOD { public class DamageSourceRecord { public BattleSkillData BattleSkill; } }
namespace Game
{
    public class RoleHitData { public BattleRole Attacker; public DamageAdditionalData AddData; public int Damage; }
    public class TestLimit { public string SourceKey; public int Floor; }
    public partial class BattleRole
    {
        public ERoleType RoleType;
        public TestLimit HpBottomLimit;
        public bool StatsForStatusTest;
        public Task AddHpBottomLimit(int hp,string key) { HpBottomLimit = new TestLimit { SourceKey=key, Floor=hp }; return Task.CompletedTask; }
        public Task RemoveHpBottomLimit(string key) { if (HpBottomLimit?.SourceKey == key) HpBottomLimit=null; return Task.CompletedTask; }
        public Task SetDamage(uint hp) => ChangeAttr(true, Hearts.Attribute(ERoleExtraAttribute.CurrentHp,-(int)hp),"",false,false);
    }
}

public static partial class Scenarios
{
    static void SoloRoom(string key,BattleRole actor,Action<BattleFightContent,Action<int>> test,params string[] mods)
    {
        CoreHelper.BattleRecords.Clear(); CoreHelper.Fights.Clear(); RuntimeModLoader.LoadedMods.Clear();
        foreach (var name in mods) RuntimeModLoader.LoadedMods.Add(new Loaded { Id="cupofchino."+name });
        MultiplayerNetworkManager.Instance = new();
        CoreHelper.IsInNetworkWorld = true;
        actor.BattleRecordKey = key;
        var fight = new BattleFightContent { Key=key, EnterRoomFinish=true, Round=1, CurrentPhase=EFightPhase.ActionStage };
        fight.Allies.Add(actor);
        fight.CurWaveEnemies.Add(new BattleRole { Key="enemy", BattleRecordKey=key, IsAlly=false });
        CoreHelper.Fights.Add(key,fight);
        CoreHelper.BattleRecords.Add(key,new GameBattleRecord { RecordKey=key, Players=new(){actor.Key} });
        var entry = new Entry(); var ctx = new ModContext();
        entry.OnLoad(ctx);
        void Wait(int count) { for (int i=0;i<count;i++) { Time.realtimeSinceStartup+=.31f; ctx.Tick(); } }
        try
        {
            Wait(10);
            if (Sync.Local(key)==null) throw new Exception(key+" "+string.Join("/",ctx.Log));
            test(fight,Wait);
        }
        finally { entry.OnUnload(); }
    }
    static void LateActionTests()
    {
        LateRemote();
        foreach (bool reconnect in new[]{false,true})
        foreach (bool heart in new[]{false,true})
        {
            var a = new BattleRole { Key="alice", RoleLibraryKey="library-a" };
            SoloRoom("旧任务",a,(fight,wait)=>{
                var old = Sync.Local(fight.Key).Session;
                var action = new BattleActiveBehaviorData { Self=a, BattleSkillData=new Trait{Id=heart?880904:881005} };
                var gate = new TaskCompletionSource<bool>(); object result = gate.Task;
                ModHooks.Bound(action,new object[]{ heart?EBattleSkillTrigger.ActionEnd:EBattleSkillTrigger.ActionStart,null,null },ref result);
                if (reconnect) { fight.Blocked=a.Key; wait(2); fight.Blocked=null; wait(10); }
                else { fight.Round++; wait(6); }
                Test((old!=Sync.Local(fight.Key).Session)==reconnect,"会话切换符合测试条件");
                int hp = a.Net(ERoleExtraAttribute.CurrentHp);
                gate.SetResult(true); ((Task)result).GetAwaiter().GetResult(); wait(3);
                Test(a.Net(ERoleExtraAttribute.CurrentHp)==hp && a.GetBuff(880901)==null &&
                    Sync.Rooms[fight.Key].Schedule.Owner==null,"换轮及重连丢弃旧领域和旧激活");
            },"XinEditor","CustomBattleBg");
        }
        var late = new BattleRole { Key="alice", RoleLibraryKey="library-a", Traits=new() };
        SoloRoom("晚到资料",late,(fight,wait)=>{
            Test(late.GetBuff(880901)==null && !late.Skills.Any(),"空特质无配置");
            late.Traits.Add(new Trait { Id=880901, CurrentState=ETraitState.Wake });
            late.Traits.Add(new Trait { Id=881001, CurrentState=ETraitState.Wake });
            wait(13);
            Test(late.GetBuff(880901)!=null && late.Skills.Any(p=>p.Item1==881005) &&
                Sync.Rooms[fight.Key].Schedule.Owner=="alice","晚到苏醒特质补齐心、领域技艺和开场");
            int hp = late.Net(ERoleExtraAttribute.CurrentHp);
            wait(12);
            Test(hp==-8 && late.Net(ERoleExtraAttribute.CurrentHp)==hp,"补握手只付开场和首轮费用各一次");
        },"XinEditor","CustomBattleBg");
    }

    static void LateRemote()
    {
        bool arrived=false;
        var schema=Profiles.Create(Application.persistentDataPath,true,true,_=>true);
        var owners=new System.Collections.Generic.Dictionary<string,ulong>{{"alice",0},{"ben",3}};
        var peers=new System.Collections.Generic.Dictionary<ulong,Replica>();
        double now=1;
        var host=new Authority("late-client",schema,owners,
            (id,p)=>peers[id].Receive(0,Packet.Decode(p.Encode()),now),_=>{});
        string[] names={"alice","ben"};
        foreach(var pair in owners)
            peers[pair.Value]=new Replica("late-client",pair.Key,names,schema,
                ()=>schema.Capture(pair.Key=="alice" ? (arrived ? "library-a" : null) : "library-b"),
                p=>host.Receive(pair.Value,Packet.Decode(p.Encode()),now),_=>{});
        void Cycle(){for(int i=0;i<6;i++)host.Tick(++now,1);}
        Cycle();
        var other=host.Plan.Slots("ben",Profiles.Heart);
        var old=host.AttackSession;
        host.Publish("ben",PartyCards.Hand,new[]{42});
        arrived=true;
        peers[0].RefreshMissing(3,now);
        Cycle();
        Test(old!=host.AttackSession && host.Ready && host.Plan.Definition("alice",Profiles.Heart).Length>0 &&
            peers.Values.All(p=>p.Current?.Plan.Digest==host.Plan.Digest),"两端接受晚到定义并更换会话");
        Test(other.SequenceEqual(host.Plan.Slots("ben",Profiles.Heart)) &&
            peers[3].Current.Personal(PartyCards.Hand).SequenceEqual(new[]{42}) &&
            peers[0].Current.Personal(PartyCards.Hand).Length==0,"晚到资料不移动别人的状态来源或泄露个人手牌");
        var edit=new Packet(Kind.Submit,host.AttackSession,"late-client","alice",1,schema.Capture("library-b"));
        Test(!host.Receive(0,edit,now) && !host.Receive(3,edit,now),"补齐不能改写原定义或替别的席位提交");
    }

    static void StatusTests()
    {
        var a = new HeroRoleData { Key="alice", StatsForStatusTest=true, Custom_ProfessionId=886502,
            Custom_RoleModelName="rien_investigator_v1", Traits=new(){new Trait{Id=886141},new Trait{Id=886149}} };
        a.Equips.Add(new TestItem {Id=886112});
        a.Values[ERoleExtraAttribute.CurrentHp]=10;
        a.Buffs[97264019]=new BuffData(97264019){CurLayer=20};
        SoloRoom("遮面",a,(f,wait)=>{
            var enemy=f.CurWaveEnemies.Single();
            void End() => ModHooks.Fire("TriggerBuffFlow",null,new object[]{a,EBuffTriggerType.RoundEnd,Array.Empty<object>()}).GetAwaiter().GetResult();
            void Next() { End(); f.Round++; wait(5); }
            int Hurt(int n)
            {
                var args = new object[]{ (uint)n,false,false,new RoleHitData {Attacker=enemy},null };
                ModHooks.Fire("SetDamage",a,args).GetAwaiter().GetResult();
                return (int)(uint)args[0];
            }
            Test(a.GetBuff(886151)!=null && a.HpBottomLimit?.Floor==6 && Hurt(12)==4,"遮面锁至六成体力");
            Test(a.GetBuff(97264013)?.CurLayer==4 && a.GetBuff(97264017)?.CurLayer==1,"业转换与面具的防御降低叠加");
            a.Buffs[97264010]=new BuffData(97264010){CurLayer=20};
            enemy.Buffs[97264016]=new BuffData(97264016){CurLayer=12};
            var hit = new DamageAdditionalData { IsWeaponDamage=true };
            var detail = new RoleHitData { Attacker=a, AddData=hit };
            var damage = new object[]{10u,false,true,detail,null};
            ModHooks.Fire("OnHitCore",enemy,new object[]{a,10,null,hit,null},()=>
                ModHooks.Fire("SetDamage",enemy,damage).GetAwaiter().GetResult()).GetAwaiter().GetResult();
            Test(hit.IsCritical && detail.Damage==14 && a.GetBuff(97264010).CurLayer==18,"呼吸法按实际伤害段暴击一次扣两层");
            Test(enemy.Net(ERoleExtraAttribute.CurrentSan)==-4 && enemy.GetBuff(97264016).CurLayer==9,"沉沦人类扣理智并耗层");
            enemy.RoleType=ERoleType.Monster;
            ModHooks.Fire("OnHitCore",enemy,new object[]{a,10,null,null,null}).GetAwaiter().GetResult();
            Test(enemy.Net(ERoleExtraAttribute.CurrentHp)==-3 && enemy.GetBuff(97264016).CurLayer==8,"沉沦非人扣生命");
            a.Values[ERoleExtraAttribute.CurrentHp]=6;
            End(); End();
            Test(a.GetBuff(97264010).CurLayer==17,"重复回合末只减层一次");
            f.Round++; wait(5);
            Test(a.GetBuff(886152)!=null && a.GetBuff(886151)==null && a.HpBottomLimit==null && Hurt(10)==6,
                "下轮摘面、撤销自身锁血、减伤四成");
            Next(); Next();
            Test(a.GetBuff(886156)?.CurLayer==9 && a.GetBuff(886157)!=null && a.Skills.Any(k=>k.Item1==886131),
                "摘面后第三轮补满代行并启用强化大招");
            int karma = a.GetBuff(97264019).CurLayer;
            a.Values[ERoleExtraAttribute.CurrentHp]=4;
            Next();
            Test(a.Skills.Any(k=>k.Item1==886132) && a.Skills.All(k=>k.Item1!=886131) &&
                a.GetBuff(97264019).CurLayer <= karma + 8,"低血量切换大招，留牌不重复授予成瘾");
        },"BusCombat","RienPartner","RienInvestigator");
        Test(a.HpBottomLimit==null && a.GetBuff(886152)==null,"战后回收面具");
    }
}
