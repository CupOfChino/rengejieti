#Requires -Version 7.2
# 只在离线测试中用轻量对象代替游戏服务和画面，直接跑业务技能代码。
$ErrorActionPreference='Stop'
$vg=Split-Path $PSScriptRoot
$bus=Join-Path (Split-Path $vg) '巴士战斗框架'
$code=Get-Content "$vg/src/EmperorStrike.cs" -Raw
$rules=Get-Content "$vg/src/EmperorRules.cs" -Raw
$coins=Get-Content "$bus/src/CoinClash.cs" -Raw
$cs=@'
using System.Linq;
using System.Threading.Tasks;
using B=BusCombat.BattleStatus;
using K=Vergil945.EmperorRules;
// COINS
// RULES
namespace BusCombat {
    class DamageAdditionalData{public EDamageSourceType SourceType;public EDiceResult DiceResult; public bool EnableChangeDamageValue;}
    static class BattleStatus {
        internal const int BurnId=104,BleedId=103,TremorId=5,RuptureId=6,SinkingId=7,ChargeId=97264026,BreathId=97264010,AttackLevelDownId=8,DefenceLevelDownId=9,BindId=10,PowerDownId=11,VulnerableId=12,BloodShieldId=97264031,BloodBarrierId=97264030;
        public static int Layers(BattleRole t,int id)=>t.GetBuff(id)?.CurLayer??0;
        public static Task Grant(BattleRole x,BattleRole t,int id,int n){
            if(t.GetBuff(id)==null)t.Data.BuffList.Add(new BuffData{Id=id,BuffEffectType=id==103||id==104||id==5||id==K.Swarm?EBuffEffectType.Negative:EBuffEffectType.Positive});
            return t.GetBuff(id).ChangeLayer(t,n);
        }
        public static Task GrantLayers(BattleRole x,BattleRole t,int id,int n,bool tip,object p)=>Grant(x,t,id,n);
    }
    class BattleRole {
        public bool IsAlly=true,IsDeath=false; public BattleFightContent CurFightContent=new();
        public RoleData Data=new(); public BuffData GetBuff(int id)=>Data.BuffList.Find(b=>b.Id==id);
        public Task RemoveBuff(int id){Data.BuffList.RemoveAll(b=>b.Id==id);return Task.CompletedTask;}
        public List<int> Hits=new(),Direct=new();
        public Task SetDamage(uint n,bool playAnim=false){Direct.Add((int)n); BattleSupport.SpendBarrier(this,(int)n);return Task.CompletedTask;}
        public Task OnHit(BattleRole x,int amount,Template d,DamageAdditionalData meta,object source,object log){
            Hits.Add(amount);BattleSupport.SpendBarrier(this,amount);
            meta.GetType().GetField("Landed",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).SetValue(meta,true);
            return Task.CompletedTask;
        }
    }
    class RoleData{
        public int MaxValue=100,Heal; public RoleData Hp=>this;
        public List<BuffData> BuffList=new();
        public Task ChangeAttr(bool b,ChangeAttrData data){Heal+=data.n;return Task.CompletedTask;}
    }
    class BuffData{
        public int Id,CurLayer;public EBuffEffectType BuffEffectType; public bool DisableBuff=false;
        public BuffData Config=>this;
        public Task ChangeLayer(BattleRole t,int n){CurLayer+=n;return Task.CompletedTask;}
    }
    class ChangeAttrData {public int n;public ChangeAttrData(ERoleExtraAttribute id,string number){n=int.Parse(number);}}
    class Template {public int DB_Bonus;public string Value;public Template Clone()=>new();}
    class BattleSkillData {public int Id; public BattleSkillData Config=>this;public Template CustomDamage=new();}
    class BattleActiveBehaviorData{public BattleRole Self;public BattleSkillData BattleSkillData=new();public List<BattleRole> Targets=new();}
    class BattleFightContent{public int Round=1;}
    class DamageSourceRecord{public BattleRole Source;public BattleSkillData BattleSkill;public EDamageSourceType SourceType;public enum EDamageSourceType{BattleSkill}}
    class BattleSkillEffectLogData{public EBattleLogType LogType;public EBattleLogEffectType EffectType;}
    enum EDamageSourceType{BattleSkill} enum EDiceResult{Success} enum EBuffEffectType{Positive=1,Negative=2}
    enum EBattleLogType{BattleSkill} enum EBattleLogEffectType{Damage} enum ERoleExtraAttribute{CurrentHp}
    class ClashMove{
        public ClashPower Power;public Func<ClashOutcome,Task> Attack,OnResult;public Func<Task> Prepare;
        public ClashMove(ClashPower p,Func<ClashOutcome,Task> a){Power=p;Attack=a;}
    }
    class CoreHelper{public static int RandomRange(int a,int b)=>a;public static bool GameOptionIsBreak=false;
        public static Task<int> CalculationDamage(Template d,params object[] others)=>Task.FromResult(int.Parse(d.Value));}
    class BattleSupport { public static void SpendBarrier(BattleRole t,int n){
        if(t.GetBuff(B.BloodBarrierId) is BuffData b)b.CurLayer=Math.Max(0,b.CurLayer-n);
    }}
    class NextRoundBuffs{ public static void Queue(BattleRole x,BattleRole y,int id,int n)=>B.Grant(x,y,id,n);}
    class Tremor{public static Task ConvertToScorch(BattleRole t,BattleRole u)=>Task.CompletedTask; public static Task BurstBatch(BattleRole t,BattleRole u,int n)=>Task.CompletedTask;}
}
namespace Vergil945{
    using BusCombat;
    class EmperorShell{public const int OrderMark=886153;}
    class Battle{
        public static readonly System.Threading.AsyncLocal<BattleRole> NoStagger=new();
        public static bool Live(BattleFightContent f)=>true;
        public static bool Alive(BattleRole x)=>!x.IsDeath;
        public static Task San(BattleRole x,int n)=>Task.CompletedTask;
        public static bool IsInvestigator(BattleRole t)=>false;
        public readonly Dictionary<BattleActiveBehaviorData,BattleRole> Guards=new();
        public static Battle For(BattleRole x)=>new(); public Armor Shell=>new Armor(); public class Armor {public int Pests=10;}
        public static Battle Crown(BattleRole x)=>new();
        public K.Mind Mind=new();
        public static Task Pests(BattleRole x,BattleRole y,int n)=>B.Grant(x,y,K.Swarm,n-B.Layers(y,K.Swarm));
    }
    class Film{
        public static async Task Play(BattleRole x,BattleRole[] targets,int id,int k,Func<bool> valid,Func<BattleRole,bool> connected,Func<int,Task> hit,int skip){
            if(!K.Get(id).Hits)return;
            for(int i=skip;i<K.Get(id).Count;i++)await hit(i);
        }
    }
    // STRIKE
    public static class Cases{
        public static void Run()=>Test().GetAwaiter().GetResult();
        static void Check(bool ok,string s){if(!ok)throw new Exception(s);}
        static async Task Test(){
            foreach(var m in K.Moves){
                var x=new BattleRole{IsAlly=false};
                var a=new BattleActiveBehaviorData{Self=x};a.BattleSkillData.Id=m.Id;
                for(int j=0;j<7;j++)a.Targets.Add(new BattleRole());
                var t=a.Targets[0];
                if(m.Lock||m.Id==K.Banquet)foreach(var y in a.Targets)await B.Grant(y,y,B.BloodBarrierId,600);
                if(m.Id==K.Feast){
                    await B.Grant(t,t,97264015,2);await B.Grant(t,t,97264030,600);await B.Grant(t,t,97264032,1);
                    await B.Grant(t,t,K.Swarm,7);await B.Grant(t,t,B.BleedId,3);
                }
                var move=EmperorStrike.Describe(a,t);
                await move.Prepare();
                var result=new CoinClash(move.Power,new ClashPower("低威力",0,0,1,0),n=>0).First;
                await move.OnResult(result);await move.Attack(result);await move.Attack(result);
                Check(a.Targets.Sum(y=>y.Hits.Count)==(m.Hits?m.Count*m.Capacity:0),m.Name+" 容量与触发次数");
                if(m.Id==K.Scourge)Check(a.Targets.All(y=>y.Hits.SequenceEqual(new[]{27,80}))&&B.Layers(x,B.ChargeId)==0,"笞刑全体共用五充能");
                if(m.Id==K.Heart)Check(a.Targets.All(y=>y.Direct.SequenceEqual(new[]{537,25,25,25,25})&&B.Layers(y,B.BurnId)==16),"心脏全体破盾后真伤");
                if(m.Id==K.Banquet)Check(B.Layers(t,K.Paralysis)==3&&x.Data.Heal==25&&B.Layers(t,B.BloodBarrierId)==0,"晚宴");
                // 拼赢先施加 3 虫，捕食将 10 减为 5，军势再加 1。600 屏障只扣本招 26 点伤害。
                if(m.Id==K.Feast)Check(B.Layers(t,K.Swarm)==6&&B.Layers(x,97264015)==2&&B.Layers(t,97264030)==574&&B.Layers(t,97264032)==1&&B.Layers(x,B.BleedId)==3,$"捕食 {B.Layers(t,K.Swarm)},{B.Layers(x,97264015)},{B.Layers(t,97264030)},{B.Layers(t,97264032)},{B.Layers(x,B.BleedId)}");
                if(m.Id==K.Fist)Check(B.Layers(t,B.BurnId)==6&&B.Layers(t,K.Swarm)==5,"拳");
                if(m.Id==K.Rustle)Check(a.Targets.All(y=>B.Layers(y,B.TremorId)==7),"窸窣");
                if(m.Id==K.March)Check(B.Layers(t,K.Swarm)==13,"行军");
                if(m.Id==K.Whip)Check(B.Layers(x,B.BreathId)==5,"鞭与拳");
                if(m.Id==K.Sever)Check(a.Targets.All(y=>B.Layers(y,B.AttackLevelDownId)==5&&B.Layers(y,B.DefenceLevelDownId)==5),"截除");
                if(m.Id==K.Guard)Check(B.Layers(t,B.BindId)==3,"盾");
            }
            for(int lost=0;lost<=4;lost++){
                var a=new BattleActiveBehaviorData{Self=new BattleRole{IsAlly=false}};a.BattleSkillData.Id=K.Heart;
                for(int j=0;j<7;j++)a.Targets.Add(new BattleRole());
                var move=EmperorStrike.Describe(a,a.Targets[0]);await move.Prepare();
                var r=new ClashOutcome(move.Power,null,lost,n=>0,5);await move.OnResult(r);await move.Attack(r);
                Check(a.Targets.All(y=>y.Hits.Count==4&&y.Direct.Count==4-lost),"碎币 "+lost);
            }
            Check(Battle.NoStagger.Value==null,"上下文清理");
        }
    }
}
'@
$body=$code.Substring($code.IndexOf('internal sealed class EmperorStrike'))
$body=$body.Substring(0,$body.IndexOf('[HarmonyPatch'))+"}"
$cs=$cs.Replace('// COINS',$coins).Replace('// RULES',$rules.Substring($rules.IndexOf('namespace Vergil945'))).Replace('// STRIKE',$body)
Add-Type -TypeDefinition $cs -CompilerOptions '/nowarn:0649'
[Vergil945.Cases]::Run()
Write-Output '十招命中和五种碎币模拟通过'
