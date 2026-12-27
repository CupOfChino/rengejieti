#Requires -Version 7.2
# 读取实际回合逻辑。替身只记录发盾和回精神，不需要启动游戏。
$ErrorActionPreference='Stop'
$src=Get-Content -LiteralPath "$PSScriptRoot/../src/Turns.cs" -Raw
$start=$src.IndexOf('static async Task Round(')
$end=$src.IndexOf('static async Task End(')
if($start -lt 0 -or $end -le $start){throw '请核对 Turns.Round 的位置'}
$body=$src.Substring($start,$end-$start)
$rules=Get-Content -LiteralPath "$PSScriptRoot/../src/Rules.cs" -Raw
$test=@'
using System.Linq;
using System.Threading.Tasks;
using R=Vergil945.Rules;
'@ + [Environment]::NewLine + $rules + [Environment]::NewLine + @'
public static class BarrierCases {
    class State { public int Turn=-1,Investigators=1;public bool Ego=false; }
    enum ERoleExtraAttribute { CurrentSan }
    class ChangeAttrData {public ChangeAttrData(ERoleExtraAttribute k,string v){}}
    class BattleRole {
        public int Id,Amount,Writes,San;
        public State State=new State();
        public BattleRole(int id){Id=id;}
        public BattleRole Data=>this;
        public object GetTraitData(int id)=>Id==R.Partner?this:null;
        public int GetRoleExtraAttrMaxValue(ERoleExtraAttribute k)=>99;
        public Task ChangeAttr(bool apply,ChangeAttrData c,bool playAnim){San+=2;return Task.CompletedTask;}
    }
    class BattleFightContent {public int Round=1;public BattleRole[] Allies;public bool Clash;}
    static bool Coins(BattleFightContent f)=>f.Clash;
    static bool Assist(BattleRole r)=>r.Id==R.Guide;
    static bool Mine(BattleRole r)=>R.Own(r.Id);
    static int Kind(BattleRole r)=>r.Id;
    static bool Alive(BattleRole r)=>true;
    static bool Live(BattleFightContent f)=>true;
    static Task Start(BattleFightContent f,BattleRole x,State s)=>Task.CompletedTask;
    static Task Transform(BattleRole x)=>Task.CompletedTask;
    static class B {public const int HasteId=1; public static Task Grant(BattleRole x,BattleRole y,int id,int n)=>Task.CompletedTask;}
    static class Field {
        public static void Shield(BattleFightContent f,BattleRole y){
            if(y.Amount<=0||!f.Allies.Contains(y))throw new Exception("血幕登记时机错误");
            Marked++;
        }
        public static int Marked;
    }
    static class BattleSupport {
        public static Task ResetBarrier(BattleRole x,BattleRole y,int n){y.Amount=n;y.Writes++;return Task.CompletedTask;}
    }
    // ROUND
    public static void Run(){
        int count=0;
        foreach(bool clash in new[]{false,true})
        foreach(bool guideFirst in new[]{false,true})
        foreach(int players in new[]{1,2}){
            var g=new BattleRole(R.Guide);var p=new BattleRole(R.Partner);var t=new BattleRole(0);
            var f=new BattleFightContent{Allies=guideFirst?new[]{g,p,t}:new[]{p,g,t},Clash=clash};
            foreach(var x in f.Allies){x.State.Investigators=players;x.Amount=411;}
            void Trigger(BattleRole x)=>Round(f,x,x.State).GetAwaiter().GetResult();
            foreach(var x in f.Allies.Where(Mine))Trigger(x);
            int other=clash?600:players==1?150:100;
            if(g.Amount!=600||p.Amount!=other||t.Amount!=other||f.Allies.Any(x=>x.Writes!=1||x.San!=2))
                throw new Exception("同场发盾或回精神错误");
            t.Amount-=7;
            Trigger(g);Trigger(p);
            if(t.Amount!=other-7||t.Writes!=1)throw new Exception("同回合重复补盾");
            f.Allies=new[]{p,t};f.Round++;Trigger(p);
            if(p.Amount!=60||t.Amount!=10)throw new Exception("旧余额影响新回合");
            if(Field.Marked!=5)throw new Exception("血幕登记遗漏或重复");
            Field.Marked=0;count++;
        }
        Console.WriteLine($"血幕通过 {count} 组回合顺序与重置检查");
    }
}
'@
Add-Type -TypeDefinition ($test.Replace('// ROUND',$body))
[BarrierCases]::Run()
