using System;

namespace Vergil945
{
    // 每位皇帝每场战斗各一份。虫甲拦截异常，披风吸收伤害，回合中两者独立变化。
    internal sealed class EmperorShell
    {
        internal const int PestsId=887434,CloakId=887435,OrderMark=886153,PowerDown=97264009;
        internal int Turn {get;private set;}=-1;
        internal int Pests {get;private set;}
        internal int Cloak {get;private set;}
        internal bool Exposed {get;private set;}
        internal bool Closed {get;private set;}
        internal bool Displayed;
        int openAt=-1,firstRound=1;
        internal void Begin(int round){
            if(round<=Turn)return;
            Turn=round;
            Closed=false;
            Displayed=false;
            Exposed=round==openAt;
            Pests=Exposed?0:50-Math.Min(20,3*Math.Max(0,round-firstRound));
            Cloak=Pests*40;
        }
        internal void End(){
            Closed=true;
            Pests=0;
        }
        internal void Enrage(){
            firstRound=Turn+1;
            Refill();
        }
        internal void Refill(){
            Pests=50;
            Exposed=false;
            openAt=-1;
            // 半血转阶段不重新发放本轮披风护盾。
        }
        internal static bool Blockable(int id,bool negative,bool own)=>
            negative&&!own&&id!=OrderMark&&id!=PowerDown;
        internal int Filter(int id,int count,bool negative,bool own){
            if(count<=0||Pests<=0||!Blockable(id,negative,own))return count;
            int cost=Math.Min(Pests,count);
            Pests-=cost;
            if(Pests==0)openAt=Turn+1;
            return count-cost;
        }
        internal uint Pay(uint points){
            uint paid=Math.Min((uint)Cloak,points);
            Cloak-=(int)paid;
            return points-paid;
        }
    }
}
