#Requires -Version 7.2
# 只读加载框架本身的抢线、配对和结算入口。游戏角色、界面、随机数沿用框架测试桩。
$ErrorActionPreference='Stop'
$mod=Split-Path $PSScriptRoot
$bus=Join-Path (Split-Path $mod) '巴士战斗框架'
$cs=@'
#define DEP_CURRENT
using BusCombat;
using K=Vergil945.EmperorRules;
using R=Vergil945.Rules;
'@
$cs+=[Environment]::NewLine+(Get-Content "$bus/src/BattleClash.cs" -Raw -Encoding UTF8)
$rules=Get-Content "$bus/src/CoinClash.cs" -Raw -Encoding UTF8
$cs+=[Environment]::NewLine+$rules.Substring($rules.IndexOf('namespace BusCombat'))
$stub=Get-Content "$bus/tests/ClashFlowCases.cs" -Raw -Encoding UTF8
$cs+=[Environment]::NewLine+$stub.Replace('public object MagicData','public int Id; public object MagicData').Replace('static bool Roll(','public static bool Roll(')
foreach($name in 'Rules','EmperorRules','EncounterOrder','EncounterPairing'){
    $part=Get-Content "$mod/src/$name.cs" -Raw -Encoding UTF8
    $cs+=[Environment]::NewLine+$part.Substring($part.IndexOf('namespace Vergil945'))
}
$cs+=@'
namespace Vergil945 {
    static class Battle {
        public static BattleRole guide;
        public static bool Assist(BattleRole r)=>r!=null&&r==guide;
    }
    public static class LivePairCases {
        static int checks;
        static void Check(bool ok,string info){checks++;if(!ok)throw new Exception(info);}
        public static int Run(){
            var f=CurrentGame.FightContent=new BattleFightContent();
            var pairs=new EncounterPairing();
            var prepared=new List<BattleActiveBehaviorData>();
            BusApi.Profiles.Add(new BusProfile{
                ClashBattle=ctx=>ctx==f,
                ClashAttack=(a,t)=>EncounterPairing.SoloGuard(a,t)?null:
                    new ClashMove(new ClashPower("验证",a.Self.IsAlly?15:12,1,1,100),r=>Task.CompletedTask){
                        Prepare=()=>{prepared.Add(a);return Task.CompletedTask;}
                    }
            });
            BattleRole Role(bool ally,int speed)=>new BattleRole{CurFightContent=f,IsAlly=ally,Speed=speed};
            var x=Battle.guide=Role(true,100);
            var y=Role(false,2);
            var player=Role(true,5);
            var fast=Role(true,9);
            var slow=Role(true,2);
            BattleActiveBehaviorData Add(BattleRole actor,BattleRole target,int id){
                var a=new BattleActiveBehaviorData{Id=id,Self=actor};
                a.Targets.Add(target);
                actor.Slots.Add(a);
                actor.CurrentBehaviourData=a;
                return a;
            }
            var p=Add(player,y,1);
            var q=Add(fast,y,2);
            var s=Add(slow,y,3);
            var g=x.Slots;var e=y.Slots;
            void Plan(int round,bool bossFirst,int count=4){
                f.Round=round;g.Clear();e.Clear();prepared.Clear();ClashView.Shows=0;
                bool heart=K.Plan(round,5,0)==K.Heart;
                void Guide(){
                    for(int i=0;i<3;i++){
                        var a=Add(x,y,R.Plan(round,i,heart));
                        BattleClash.SetPrimary(a,y);
                        pairs.Add(a,i);
                    }
                }
                void Enemy(){
                    for(int i=0;i<count;i++){
                        int id=K.Plan(round,5,i);
                        var a=Add(y,x,id);
                        void Redirect(BattleRole t){a.Targets.Clear();a.Targets.Add(t);}
                        BattleClash.SetPrimary(a,x,locked:id==K.Heart,redirect:id==K.Heart?null:Redirect);
                        if(id==K.Guard)BattleClash.MarkDirectedGuard(a);
                        pairs.Add(a,i);
                        Check(BattleClash.MainTarget(a)==x,"所有招式初始指向维导");
                        Check(BattleClash.CanChallenge(p,a)==(id!=K.Heart),"仅心脏不可改线");
                        Check(!BattleClash.CanChallenge(s,a),"同速不可接管");
                    }
                }
                if(bossFirst){Enemy();Guide();}else{Guide();Enemy();}
            }
            void Take(BattleActiveBehaviorData a,int slot){
                BattleClash.SetPrimary(a,slot<0?null:y,slot<0?null:e[slot]);
                pairs.Refresh(f);
            }
            void Expected(params int[] row){
                for(int i=0;i<3;i++)Check(BattleClash.TargetSlot(g[i])==(row[i]<0?null:e[row[i]]),
                    "回合 "+f.Round+" 助战槽 "+i+" 实际 "+e.IndexOf(BattleClash.TargetSlot(g[i]))+" 应为 "+row[i]);
            }
            void Resolve(BattleActiveBehaviorData a,BattleActiveBehaviorData other){
                int before=prepared.Count;
                Check(BattleClash.PreviewOpponent(a)==other,"悬停与随后实际对象一致 "+a.Id);
                if(other!=null)Check(BattleClash.PreviewOpponent(other)==a,"反向悬停对象一致 "+other.Id);
                Check(prepared.Count==before&&!BattleClash.Consumed(a),"悬停不消费");
                pairs.Refresh(f,true);
                int n=ClashView.Shows;
                prepared.Clear();
                Check(!ClashFlowCases.Roll(a),"进入拼点战");
                Check(prepared.SequenceEqual(other==null?new[]{a}:new[]{a,other}),"实际拼点对象 "+a.Id);
                Check(ClashView.Shows==n+(other==null?0:1),"单方与互拼区分");
                if(other!=null)Check(!ClashFlowCases.Roll(other)&&prepared.Count==2,"另一侧不重复结算");
            }
            Plan(1,true,6);Expected(1,2,0);
            Take(p,1);Expected(2,3,0);
            // 游戏撤销也可能只移除目标，不经过 SetPrimary(null)。
            p.Targets.Clear();pairs.Refresh(f);
            Check(BattleClash.MainTarget(e[1])==x,"撤销目标后恢复维导");Expected(1,2,0);
            BattleClash.SetPrimary(p,null);p.Targets.Add(y);
            Take(p,0);Take(q,1);Expected(3,4,2);
            Resolve(e[5],null);Resolve(g[2],e[2]);Resolve(e[0],p);Resolve(e[1],q);
            Resolve(g[0],e[3]);Resolve(e[4],g[1]);
            Plan(2,false);Expected(2,1,0); Resolve(e[0],g[2]);Resolve(g[0],e[2]);Resolve(e[3],null);
            Plan(6,true);Expected(1,2,0);
            Check(BattleClash.PreviewOpponent(e[1])==g[0]&&BattleClash.CanPreviewClaim(p,e[1]),"绿币试选保留原配对");
            Check(!BattleClash.CanPreviewClaim(s,e[1]),"同速玩家不能试接");
            Take(p,1);Expected(2,3,0);
            Check(BattleClash.PreviewOpponent(e[1])==p&&BattleClash.PreviewOpponent(g[0])==e[2],"改选后两人预览均更新");
            Check(BattleClash.MainTarget(e[1])==player&&BattleClash.TargetSlot(e[1])==p,"高速助战不抢回绿币");
            Take(q,1);Check(BattleClash.MainTarget(e[1])==fast,"两个玩家按速度抢线");
            Take(q,-1);Check(BattleClash.MainTarget(e[1])==player,"撤销恢复前一人");
            Take(p,2);Expected(1,3,0);Check(BattleClash.MainTarget(e[1])==x,"改选归还上一个绿币");
            Take(p,-1);Expected(1,2,0);Take(p,1);Take(q,2);Expected(3,-1,0);
            Resolve(g[1],null);Resolve(e[1],p);Resolve(q,e[2]);Resolve(g[2],e[0]);Resolve(e[3],g[0]);
            Plan(7,false);Take(p,1);Expected(3,-1,2);
            Check(BattleClash.PreviewOpponent(e[0])==null,"空盾不显示胜率");
            Check(BattleClash.IsDirectedGuard(e[0])&&EncounterPairing.SoloGuard(e[0],x),"未接的盾只摆姿势");
            Resolve(g[1],null);Check(!BattleClash.Consumed(e[0]),"落单招不碰盾");
            Resolve(e[2],g[2]);Resolve(e[3],g[0]);Resolve(p,e[1]);
            Plan(3,true);Take(p,0);Expected(3,2,1);
            Check(BattleClash.IsDirectedGuard(e[0])&&BattleClash.MainTarget(e[0])==player,"拉盾保留蓝线");
            Resolve(e[0],p);Resolve(g[2],e[1]);
            foreach(int r in new[]{9,13}){
                Plan(r,r==9);Expected(2,1,0);
                Check(!BattleClash.CanPreviewClaim(q,e[0])&&BattleClash.PreviewOpponent(e[0])==g[2],"决胜槽只显示维导");
                Take(q,0);Check(BattleClash.TargetSlot(e[0])==g[2]&&BattleClash.MainTarget(e[0])==x,"指定心脏也不能抢");
                Take(q,2);Expected(3,1,0);
                if(r==9)Resolve(g[2],e[0]);else Resolve(e[0],g[2]);
                Resolve(g[1],e[1]);Resolve(e[2],q);
            }
            return checks;
        }
    }
}
'@
Add-Type -TypeDefinition $cs -CompilerOptions '/warn:0'
Write-Output ("选槽和拼点回归通过 {0} 项" -f [Vergil945.LivePairCases]::Run())
