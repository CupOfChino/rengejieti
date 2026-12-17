using System;
using System.Linq;
namespace RienPartner
{
    public static class RoofChecks
    {
        public static int Run(){
            int count=0;
            void Check(bool ok,string label){
                if(!ok)throw new InvalidOperationException("里恩屋顶规则 "+label);
                count++;
            }
            Check(Rules.CounterDamage(10)==2&&Rules.CounterDamage(25)==5&&Rules.CounterDamage(0)==0,"对抗失败仍反击且减伤80%");
            Check(RoofRules.HermesCap(1)==8&&RoofRules.HermesCap(2)==8&&RoofRules.HermesCap(3)==9,"代行封顶");
            Check(RoofRules.DuelDamage(11,1)==1&&RoofRules.DuelDamage(11,999)==1,"恰好到 10 与溢出伤害");
            Check(RoofRules.DuelDamage(10,999)==0&&RoofRules.DuelDamage(240,5)==5,"锁血不影响此前的伤害");
            Check(!RoofRules.DuelDue(false,10,-1,1)&&!RoofRules.DuelDue(true,11,-1,7),"只在二阶段终局触发");
            Check(!RoofRules.DuelDue(true,10,7,7)&&RoofRules.DuelDue(true,10,7,8),"锁血当轮停手，下轮对决");
            Check(RoofRules.DuelDue(true,10,-1,8)&&!RoofRules.DuelDue(true,0,7,8),"未派发改血事件的边界");
            int granted=-1;
            for(int slots=0;slots<=12;slots++){
                Check(Rules.CounterGuard(9,slots)==Math.Max(0,1000-50*slots),"9 点按每槽 5%");
                Check(Rules.CounterGuard(10,slots)==Math.Max(0,1000-100*slots),"10 点按每槽 10%");
                Check(Rules.CounterGuard(11,slots)==Math.Max(0,1000-100*slots),"反击减伤 11 点门槛");
                Check(Rules.TakeCounterProtection(slots,slots+1,ref granted)==slots,"每个反击槽获得守护");
                Check(Rules.TakeCounterProtection(slots,slots+1,ref granted)==0,"重复下令事件不再加守护");
            }
            Check(Rules.FinalCounterDamage(Rules.Scale(18,500),2)==9,"先按父辈减到9，再按两槽减10%");
            Check(Rules.FinalCounterDamage(Rules.Scale(40,250),2)==8,"二阶段先减到10，再按两槽减20%");
            Check(Rules.FinalCounterDamage(10,1)==9&&Rules.FinalCounterDamage(10,0)==10,"单槽与无反击槽");
            Check(Rules.FinalCounterDamage(0,2)==0&&Rules.FinalCounterDamage(10,15)==0,"保留零伤，不反向治疗");
            Check(Rules.CounterGuard(10,24)==0,"过量减伤不反向治疗");
            Check(RoofRules.RoomOnly(886134)&&RoofRules.RoomOnly(886321)&&RoofRules.RoomOnly(886333)&&!RoofRules.RoomOnly(886133)&&!RoofRules.RoomOnly(886334),"屋顶卡隔离");
            Check(RoofRules.Floor(438)==241,"55%锁血");
            Check(RoofRules.Version(true,110,438)==1&&RoofRules.Version(true,109,438)==2,"25%换招");
            Check(RoofRules.Version(false,109,438)==0,"阶段先后");
            for(int n=0;n<=12;n++){
                Check(RoofRules.Slots(n,false)==(n<=3?3:n+1),"补槽");
                Check(RoofRules.Slots(n,true)==1,"强力技能独槽");
            }
            void Plan(bool open,int round,int n,string expected,bool special=false){
                Check(string.Concat(Enumerable.Range(0,n).Select(i=>RoofRules.Card(open,round,special,i,n)))==expected,expected);
            }
            Plan(false,1,3,"220");Plan(false,2,3,"310");Plan(false,3,4,"3210");
            Plan(false,4,4,"2200");Plan(false,6,6,"321000");
            Plan(true,1,4,"3320");Plan(true,2,4,"3310");Plan(true,3,4,"3330");
            Plan(true,1,6,"332000");Plan(true,2,6,"331000");Plan(true,3,7,"3330000");
            Plan(true,2,4,"4333",true);Plan(true,2,7,"4333000",true);
            Plan(true,2,5,"43330",true);Plan(true,2,3,"430",true);
            void Pull(int mark,int slots,string expected,params (int actor,int speed)[] attacks){
                var actual=RoofRules.Redirect(slots,mark,40,attacks);
                Check(string.Concat(actual)==expected,"按槽转火 "+expected);
            }
            Pull(2,2,"12",(1,60));
            Pull(2,2,"11",(1,60),(1,60));
            Pull(1,2,"21",(1,110),(2,60));
            Pull(3,3,"123",(2,50),(3,120),(1,80),(4,40));
            Pull(3,2,"11",(1,90),(2,80),(1,90));
            Pull(2,2,"22",(1,40),(3,20));
            foreach(bool open in new[]{false,true}){
                int last=0;
                for(int i=1;i<=21;i++){
                    bool fill=RoofRules.Fill(open,i,last);
                    Check(fill==(open?i%4==0:i>1&&i%4==1),"按保底发动");
                    if(fill)last=i;
                    Check(RoofRules.Addicted(i)==(i%2==0),"成瘾");
                }
                foreach(int early in new[]{2,3,4,7,10,16}){
                    for(int gap=1;gap<=5;gap++)
                        Check(RoofRules.Fill(open,early+gap,early)==(gap>=4),"Furioso提前使用后重新数四轮");
                }
            }
            Check(!RoofRules.Fill(false,5,4)&&RoofRules.Fill(false,8,4),"第4轮先开，第5轮不连放");
            Check(!RoofRules.Fill(true,4,3)&&RoofRules.Fill(true,7,3)&&RoofRules.Addicted(4),"提前开不影响成瘾");
            Check(RoofRules.Unlock(1,0,1,438,438)==(1,3,20),"首轮保底补两层，下回合20业");
            Check(RoofRules.Unlock(4,1,2,438,438)==(2,6,40),"四轮保底补缺口");
            Check(RoofRules.Unlock(1,0,3,438,438)==(1,3,0),"自然解放不欠业");
            Check(RoofRules.Unlock(4,1,3,372,438)==(2,6,30),"回合和体力同时强制解放只算一次");
            Check(RoofRules.Inherit(8,20)==38&&RoofRules.Inherit(77,0)==87&&RoofRules.Inherit(160,50)==200,"换相承接全部业和待到账业");
            var team=new[]{(true,180,1),(false,132,1),(false,140,1)};
            Check(RoofRules.ExtraSlot(false,team)==2,"避开良秀，首轮选最快");
            team[2]=(false,90,2);
            Check(RoofRules.ExtraSlot(true,team)==1,"保留最快者已有槽，转阶段只选最少者");
            Check(RoofRules.ExtraSlot(true,team.Take(1).ToArray())==0,"单人可得两槽");
            Check(RoofRules.ExtraSlot(true,new[]{(true,160,1),(false,100,2)})==1,"优先非良秀");
            Check(RoofRules.ExtraSlot(true,Array.Empty<(bool,int,int)>())==-1,"无在场队员");
            var roofParty=new[]{(true,50,1),(false,110,1),(false,55,1)};
            Check(RoofRules.ExtraSlot(false,roofParty)==1,"开战给瓦伦希娜");
            roofParty[1]=(false,110,2);
            Check(RoofRules.ExtraSlot(true,roofParty)==2,"摘面具给卢西奥，避开同槽的良秀");
            Check(RoofRules.SecondSlots(0,roofParty.Sum(p=>p.Item3)+1)==5,"三人编队对齐五槽");
            int locked=RoofRules.SecondSlots(0,5);
            Check(locked==5&&RoofRules.SecondSlots(locked,2)==5&&RoofRules.SecondSlots(locked,9)==5,"转阶段只对齐一次");
            Check(RoofRules.SecondSlots(0,2)==3&&RoofRules.SecondSlots(0,8)==8,"转阶段最少三槽，多槽时持平");
            var pulls=new[]{(0,80),(1,132),(2,140),(0,80)};
            Check(RoofRules.Redirect(3,2,40,pulls,0).SequenceEqual(new[]{0,0,1}),"良秀拦截优先");
            Check(RoofRules.Redirect(3,2,40,pulls,0,true).SequenceEqual(new[]{1,2,2}),"女儿锁定后不能再拦截");
            Check(RoofRules.Redirect(2,2,80,pulls,0).SequenceEqual(new[]{1,2}),"仍需严格快于里恩");
            Check(RoofRules.Unlock(1,0,1,328,438)==(3,9,80),"跨越三个血线");
            Check(RoofRules.Unlock(2,1,3,372,438)==(2,6,30),"补足差额");
            Check(RoofRules.Unlock(2,1,3,373,438)==(1,3,0),"85%上侧");
            Check(RoofRules.Settle(false,0,true,false,1)==(5,3,0,0),"终端I上限");
            Check(RoofRules.Settle(false,1,true,false,5)==(5,6,0,0),"终端II上限");
            Check(RoofRules.Settle(false,0,false,false,0)==(0,1,8,1),"未解放失败");
            Check(RoofRules.Settle(false,3,false,false,9)==(0,9,0,1),"九层免业");
            Check(RoofRules.Settle(true,3,false,true,2)==(0,0,15,2),"强力技能失败");
            Check(RoofRules.Settle(true,3,false,false,7)==(0,6,10,2),"警告失败");
            Check(RoofRules.Settle(true,3,true,true,8)==(7,9,0,0),"警告成功");
            Check(!RoofRules.Completed(false,0,false,4,false,false,false),"终端I必须命中标记");
            Check(RoofRules.Completed(false,1,false,4,false,false,false),"终端II四次命中");
            Check(RoofRules.Completed(false,2,false,0,true,false,false),"终端III出招");
            Check(RoofRules.Completed(false,3,false,0,false,true,false),"终端IV任意击杀");
            Check(!RoofRules.Completed(true,3,true,9,true,true,false),"警告非指定击杀");
            Check(!RoofRules.Completed(true,3,true,9,true,false,false),"警告消耗保命不算击杀");
            Check(RoofRules.Completed(true,3,false,0,false,true,true),"警告真实击杀指令对象");
            Check(RoofRules.Bonus(false,8,true)==200&&RoofRules.Bonus(true,8,true)==400,"指令加成");
            Check(RoofRules.Bonus(false,9,false)==300&&RoofRules.Bonus(true,9,false)==500,"九层全体");
            Check(RoofRules.Guard(8,40)==6&&RoofRules.Guard(1,200)==0,"守护折减");
            Check(RoofRules.GuardHp(3,-9,false,true,false,12)==(-2,false),"良秀保底一");
            Check(RoofRules.GuardHp(1,-1,false,false,false,12)==(-1,false),"独自存活撤销保底");
            Check(!RoofRules.Companion(true,false,true)&&!RoofRules.Companion(false,true,true),"自己和召唤物不续血缘");
            Check(RoofRules.Companion(false,false,true)&&!RoofRules.Companion(false,false,false),"存活的非召唤队友");
            Check(RoofRules.Share(true,true,true)&&!RoofRules.Share(true,true,false),"仅单人良秀进入共享池");
            Check(RoofRules.Share(true,false,false)&&!RoofRules.Share(false,false,true),"伙伴共享保命，召唤物不参与");
            Check(RoofRules.IssueBlade(1,false)&&!RoofRules.IssueBlade(2,false)&&RoofRules.IssueBlade(2,true),"单人首轮有刃");
            Check(RoofRules.OrderCandidate(false,true,true,1)&&!RoofRules.OrderCandidate(true,true,true,1),"蜘蛛可作指令对象");
            var first=RoofRules.GuardHp(8,-40,false,RoofRules.IssueBlade(1,false),true,12);
            Check(first==(-7,false)&&RoofRules.GuardHp(1,-5,false,true,true,12)==(0,false),"刃优先且不消耗共享层");
            Check(RoofRules.GuardHp(1,-5,false,RoofRules.IssueBlade(2,false),true,12)==(0,true),"单人次轮致死消耗一层");
            var reward=new RoofRules.Reward{Started=true};
            Check(reward.Started&&!new RoofRules.Reward().Started,"开场发放记录只限本场");
            Check(reward.Guard(10,first.amount,1)==-7&&!reward.Spent,"锁血不消耗再会");
            Check(reward.Guard(10,-10,1)==-9&&reward.Spent,"再会致死留一");
            Check(reward.Guard(1,-200,1)==0&&reward.Guard(1,12,1)==12,"再会挡后续伤害不拦治疗");
            Check(reward.Guard(13,-14,2)==-14,"再会不跨回合再次触发");
            Check(new RoofRules.Reward().Guard(1,-99,1)==0,"新战斗重置");
            Check(reward.Hit(1,false)==(false,true),"击倒目标仍获呼吸法");
            Check(reward.Hit(1,true)==(true,true)&&reward.Hit(1,true)==(true,true),"命中各自累计");
            Check(reward.Hit(1,true)==(true,false)&&reward.Hit(1,true)==(false,false),"沉沦与呼吸法各限三层");
            Check(reward.Hit(2,true)==(true,true),"下回合重置命中额度");
            int stock=12;
            for(int j=0;j<12;j++){
                Check(RoofRules.GuardHp(4,-4,false,false,true,stock)==(-3,true),"共享保命");
                stock--;
                Check(RoofRules.GuardHp(1,-12,true,false,true,stock)==(0,false),"同回合免疫不重扣");
                Check(RoofRules.GuardHp(1,20,true,false,true,stock)==(20,false),"治疗不被拦截");
            }
            Check(RoofRules.GuardHp(2,-4,false,false,true,stock)==(-4,false),"共享池耗尽");
            int bits=0;
            foreach(int id in Enumerable.Range(886121,9).Concat(new[]{886134,886133})){
                Check(RoofRules.NewSkill(ref bits,id)&&!RoofRules.NewSkill(ref bits,id),"技能只计一次");
            }
            Check(!RoofRules.NewSkill(ref bits,886131),"强力技能不刷代行");
            for(int i=0;i<512;i++){
                var drawn=RoofRules.Missing(i,()=>.43);
                Check(drawn.Length==2,"反击两段");
                Check(i==511||(i&(1<<drawn[0]))==0,"只有首段补缺");
                Check(drawn[1]==3,"次段从九种中抽");
            }
            Check(Rules.CounterDamage(100,true)==5&&Rules.CounterDamage(100)==20,"Boss反击败北独立倍率");
            Check(Rules.HeartLayers(373,438,true)==(0,0)&&Rules.HeartLayers(372,438,true)==(1,0),"首个15%");
            Check(Rules.HeartLayers(350,438,true)==(1,1)&&Rules.HeartLayers(350,438)==(2,1),"两种心");
            Check(Rules.HeartLayers(1,438,true)==(5,4)&&RoofRules.ClashWeakness==3,"层数上限与强技弱化");
            return count;
        }
    }
}
