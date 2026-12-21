using System;
using System.Collections.Generic;
using System.Linq;

namespace RienPartner
{
    // 屋顶规则只读回合快照。二阶段从换相当轮开始计 1。
    internal static class RoofRules
    {
        internal const int Daughter=886134,Counter=886133,Replica=886130;
        internal static bool RoomOnly(int id)=>id==Daughter||id is >=886321 and <=886333;
        internal const int DuelHp=10,Forest=886335;
        // 最终锁只属于摘面具之后。直接改血未发事件时，在下一轮准备入口补检。
        internal static bool DuelDue(bool open,int hp,int locked,int round)=>
            open&&hp>0&&(locked>=0?round>locked:hp<=DuelHp);
        internal static int DuelDamage(int hp,int damage)=>Math.Min(damage,Math.Max(0,hp-DuelHp));
        // 父辈只统计本回合获得坚守前的实扣，状态自身的两档进度由框架单独维护。
        internal sealed class FatherLoss {
            int round=-1,hp=-1,loss;
            bool claimed;
            internal void Observe(int turn,int current){
                if(turn!=round){round=turn;loss=0;claimed=false;}
                if(hp>current)loss=Math.Min(20,loss+hp-current);
                hp=current;
            }
            internal bool Claim(int turn){
                if(turn!=round||claimed||loss<20)return false;
                claimed=true;
                return true;
            }
        }
        internal static int HermesCap(int round)=>round<=2?8:9;
        internal static int Floor(int max)=>(int)(((long)max*55+50)/100);
        internal static int Version(bool open,int hp,int max)=>!open?0:(long)hp*4<=max?2:1;
        internal static int Slots(int opposition,bool special)=>special?1:opposition>3?opposition+1:3;
        // 只在转阶段的普通槽分配完成后取一次值。强力技临时独槽不改这个数。
        internal static int SecondSlots(int locked,int investigators)=>locked>0?locked:Math.Max(3,investigators);
        internal static bool Fill(bool open,int round,int lastCast)=>
            round>=(lastCast>0?lastCast+4:open?4:5);
        internal static bool Addicted(int round)=>round>0&&round%2==0;
        // 普通轮从第 4 槽开始反击。成瘾有足够槽时保留女儿和三次攻击。
        static readonly int[][] Rows={new[]{2,2},new[]{3,1},new[]{3,2,1},new[]{3,3,2},new[]{3,3,1},new[]{3,3,3},new[]{4,3,3,3}};
        internal static int Card(bool open,int round,bool addicted,int index,int slots){
            bool daughter=open&&addicted;
            if(slots>1&&index==slots-1&&!(daughter&&slots==4))return 0;
            var row=Rows[daughter?6:(open?3:0)+(Math.Max(1,round)-1)%3];
            return index<row.Length?row[index]:0;
        }
        // 仅在开战和转阶段各选一次。优先非良秀，同槽时先选速度快的。
        internal static int ExtraSlot(bool open,(bool lead,int speed,int slots)[] party)=>
            Enumerable.Range(0,party.Length).OrderBy(i=>party[i].lead)
                .ThenBy(i=>open?party[i].slots:0).ThenByDescending(i=>party[i].speed).DefaultIfEmpty(-1).First();
        internal static bool CanPull(int speed,int bossSpeed,bool marked,bool locked)=>
            speed>bossSpeed&&!marked&&!locked;
        // 手选先逐槽比速，同速保留先选者。失手的手选不能转为第二次自动拦截。
        internal static int[] Redirect(int count,int mark,int speed,IEnumerable<(int actor,int speed)> attacks,
            int lead=-1,bool locked=false,IEnumerable<(int actor,int speed,int slot,int order)> picks=null){
            var result=Enumerable.Repeat(mark,count).ToArray();
            if(picks!=null){
                foreach(var p in picks.OrderByDescending(p=>p.speed).ThenBy(p=>p.order))
                    if(p.slot>=0&&p.slot<count&&result[p.slot]==mark&&CanPull(p.speed,speed,p.actor==mark,locked&&p.actor==lead))
                        result[p.slot]=p.actor;
            }
            int i=0;
            foreach(var attack in attacks.Where(p=>CanPull(p.speed,speed,p.actor==mark,locked&&p.actor==lead))
                .OrderByDescending(p=>p.actor==lead).ThenByDescending(p=>p.speed)){
                while(i<count&&result[i]!=mark)i++;
                if(i==count)break;
                result[i++]=attack.actor;
            }
            return result;
        }
        // 召唤单位只参与指令选敌。是否单独入场只在开战时判定一次。
        internal static bool Companion(bool self,bool excluded,bool living)=>!self&&!excluded&&living;
        internal static int CrownStock(int investigators,bool solo)=>solo?6:Math.Max(0,12-investigators);
        // 胜利回复看持有状态，不看剩余层数。满精神或超上限时不倒扣。
        internal static int CrownRecovery(bool victory,bool holder,int current,int maximum)=>
            victory&&holder?(int)Math.Min(50L,Math.Max(0L,(long)maximum-current)):0;
        internal static bool Share(bool member,bool lead,bool solo)=>member&&(!lead||solo);
        internal static bool IssueBlade(int round,bool company)=>round==1||company;
        internal static bool OrderCandidate(bool lead,bool first,bool open,int hp)=>!lead&&(first||!open||hp>1);
        internal sealed class Reward {
            public bool Started,Spent;
            int shieldRound=-1,hitRound=-1,recoveryRound=-1,poise,sinking;
            internal bool Recover(int round){
                if(recoveryRound==round)return false;
                recoveryRound=round;
                return true;
            }
            internal int Guard(int hp,int amount,int round){
                if(amount>=0||hp<1)return amount;
                if(Spent)return shieldRound==round?0:amount;
                if(amount> -hp)return amount;
                Spent=true;shieldRound=round;
                return 1-hp;
            }
            internal (bool sink,bool breathe) Hit(int round,bool liveTarget){
                if(hitRound!=round){hitRound=round;sinking=poise=0;}
                bool sink=liveTarget&&sinking<3,breathe=poise<3;
                if(sink)sinking++;
                if(breathe)poise++;
                return (sink,breathe);
            }
        }
        internal static (int amount,bool spend) GuardHp(int hp,int amount,bool saved,bool blood,bool eligible,int stock){
            if(amount>=0)return (amount,false);
            if(saved)return (0,false);
            if(hp+amount>0)return (amount,false);
            if(blood)return (Math.Min(0,1-hp),false);
            return eligible&&stock>0?(Math.Min(0,1-hp),true):(amount,false);
        }
        // 入参是有符号的体力变化。仅预测原生数字，原生下限仍由游戏结算。
        // value 为 0 时不接管，expected 为 0 时原生不会出字，需补一次。
        internal static (int value,int expected) GuardDisplay(int requested,int applied,int hp=0,int floor=0){
            if(requested>=0||applied>0)return default;
            if(floor>0&&hp>0)applied=Math.Max(applied,Math.Min(0,floor-hp));
            if(applied<=requested)return default;
            return (requested==int.MinValue?int.MaxValue:-requested,-applied);
        }
        internal static int Bonus(bool open,int layers,bool marked)=>
            layers>=9?(open?500:300):marked?Math.Max(0,layers)*(open?50:25):0;
        internal static int Guard(int blessing,int karma)=>Math.Max(0,Math.Min(9,blessing)-karma/20);
        internal static int HealthStage(int hp,int max)=>(long)hp*100<=(long)max*75?3:
            (long)hp*100<=(long)max*85?2:(long)hp*100<=(long)max*95?1:0;
        internal static (int stage,int blessing,int debt) Unlock(int round,int stage,int blessing,int hp,int max){
            int fromHp=HealthStage(hp,max);
            int floor=round>=4?2:round>=1?1:0;
            int next=Math.Max(Math.Max(stage,blessing/3),Math.Max(floor,fromHp));
            // 同轮跨越血线和保底回合只补一次，正常靠指令加护晋级时差额为零。
            int grant=next>stage?Math.Max(0,3*next-blessing):0;
            return (next,blessing+grant,10*grant);
        }
        internal static int Inherit(int karma,int debt)=>Math.Min(200,karma+debt+10);
        internal static bool Completed(bool open,int stage,bool markedHit,int hits,bool used,bool kill,bool markedKill)=>
            open?markedKill:stage switch {0=>markedHit,1=>markedHit||hits>=4,2=>used,_=>kill};
        internal static (int sanity,int blessing,int karma,int power) Settle(bool open,int stage,bool done,bool used,int blessing){
            if(open)return done?(7,Math.Min(9,blessing+1),0,0):
                (0,Math.Max(0,blessing-(used?3:1)),used?15:10,2);
            if(done)return (5,Math.Max(blessing,Math.Min(Math.Min(9,(stage+1)*3),blessing+3)),0,0);
            return (0,Math.Min(9,blessing+(stage==0?1:0)),blessing>=9?0:8,1);
        }
        internal static bool NewSkill(ref int bits,int skill){
            if(skill>=886121&&skill<=886129)return Rules.TryDraw(ref bits,skill-886121);
            if(skill==Daughter||skill==Counter)return Rules.TryDraw(ref bits,skill==Daughter?9:10);
            return false;
        }
        // 仅首段补缺，次段独立从九种中抽，可与首段重复。
        internal static int[] Missing(int bits,Func<double> next)=>
            new[]{Rules.CounterWeapon(bits,next()),Rules.CounterWeapon(0,next())};
        internal const int ClashWeakness=3;
    }
}
