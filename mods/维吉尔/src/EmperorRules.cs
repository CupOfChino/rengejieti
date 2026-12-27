using System;

namespace Vergil945
{
    // 行号按 9-45 敌人技能编号，保持与十份分镜一致。tools/emperor.cjs 同步读取此表。
    internal static class EmperorRules
    {
        internal const int Fist=887451,Whip=887452,Feast=887453,Scourge=887454,March=887455,
            Rustle=887456,Sever=887457,Banquet=887458,Heart=887459,Guard=887460;
        internal const int Swarm=887436,Paralysis=887437,Health=3041,Half=1520,StartSan=60;
        internal enum Kind {Normal,Red,Sever}
        internal sealed class Move {
            internal readonly int Id,Level,Capacity,Power,Face,Count,AntiRed;
            internal readonly Kind Coin;
            internal readonly string Name;
            internal Move(int id,string name,int level,int capacity,int power,int face,int count,Kind coin,int antiRed){
                Id=id;Name=name;Level=level;Capacity=capacity;Power=power;Face=face;Count=count;Coin=coin;AntiRed=antiRed;
            }
            internal bool Lock=>Id==Heart;
            internal bool Hits=>Id!=Guard;
            internal int Bonus(int debuffs,int pests){
                int stacks=Id==Feast||Id==Heart||Id==Guard?0:Math.Min(50,pests)/2*10;
                return stacks+(Id==Fist||Id==Whip||Id==Scourge||Id==Sever||Id==Banquet?20*Math.Min(5,debuffs):0);
            }
        }
        internal static readonly Move[] Moves={
            new Move(887451,"皇帝的拳",92,1,12,11,2,Kind.Normal,0),
            new Move(887452,"皇帝的鞭与拳",93,1,12,8,3,Kind.Red,0),
            new Move(887453,"皇帝的捕食",90,1,13,13,1,Kind.Sever,10),
            new Move(887454,"皇帝的笞刑",90,7,14,13,2,Kind.Red,0),
            new Move(887455,"蜚蠊行军",90,1,10,10,3,Kind.Normal,0),
            new Move(887456,"皇帝的窸窣",95,7,17,8,4,Kind.Normal,0),
            new Move(887457,"皇帝的截除",90,7,12,8,2,Kind.Sever,20),
            new Move(887458,"皇帝的晚宴",90,1,10,9,2,Kind.Sever,20),
            new Move(887459,"…儿子，要瞄准心脏才行。",95,7,60,3,4,Kind.Red,0),
            new Move(887460,"皇帝的盾",90,1,10,10,1,Kind.Red,0)
        };
        internal static Move Get(int id)=>id>=Fist&&id<=Guard?Moves[id-Fist]:null;
        // 第一阶段首轮鞭与拳，第二圈起在同一位置换成捕食。第二阶段从震怒后的下一轮起计。
        static readonly int[][] Opening={
            new[]{Whip,Fist,Fist},new[]{Scourge,Whip,Fist},new[]{Guard,Scourge,Fist},new[]{Feast,Scourge,March,Fist}
        };
        static readonly int[][] Enraged={
            new[]{March,Sever,Banquet,Whip},new[]{Guard,Banquet,March,Fist},
            new[]{Rustle,Sever,March,Fist},new[]{Heart,Rustle,Banquet,Whip}
        };
        internal static int Plan(int round,int wrathRound,int slot){
            round=Math.Max(1,round);
            int phase=wrathRound>=1?round-wrathRound:0;
            var row=phase>0?Enraged[(phase-1)%4]:Opening[round==1?0:1+(round-2)%3];
            return row[Math.Min(slot,row.Length-1)];
        }
        internal static int Layers(int strength,int count)=>count+strength/2;
        internal static int Damage(int raw,int bonus,int charge,bool defeated,bool pulled)=>
            (int)Math.Ceiling(Math.Max(0,raw)*(100m+bonus+charge*20)/100*(defeated?.2m:1m)*(pulled?.6m:1m));
        internal static int RandomLayers(int id,int i)=>id switch{
            Fist=>Layers(2,2), Whip when i<2=>Layers(3,3), Scourge when i==0=>Layers(3,3),
            Sever=>Layers(3,3), Heart=>Layers(5,2),_=>0
        };
        internal static int OnHitPests(int id,int i,bool angry)=>(angry?2:1)+(id==March?(i==2?3:2):0);
        internal static int MaxLoss(int max,int pests)=>Math.Min(Math.Max(0,max-1),(int)((long)max*Math.Min(pests,50)/100));
        internal static int Quarter(int max)=>(max+3)/4;
        internal static int LostSan(int rounds)=>3+Math.Max(0,rounds-1)*3/10;
        internal static (int Clash,int Power) Penalty(int san,int hp){
            int blood=2*Math.Min(3,Math.Max(0,Health-hp)*4/Health);
            return (san<=25?10:san<=50?8:0,blood+(san<=25?5:san<=50?3:0));
        }
        internal static bool CanTake(int id)=>id is 97264006 or 97264012 or 97264014 or 97264021 or 97264015
            or 97264010 or 97264026 or 97264007 or 97264005 or 97264024;
        internal static bool CommonImmune(int id)=>id is 101 or 105 or 113 or 128;
        internal sealed class Mind {
            internal int RestoreAt=-1;
            internal int WrathRound {get;private set;}=-1;
            internal bool Angry=>WrathRound>=0;
            internal bool Enrage(int hp,bool staggered,int round=1){
                if(Angry||hp<=0||hp>Half&&!staggered)return false;
                WrathRound=Math.Max(1,round);RestoreAt=-1;return true;
            }
            internal bool End(int round,int san){
                if(RestoreAt==round){RestoreAt=-1;return true;}
                if(san==0&&RestoreAt<0)RestoreAt=round+1;
                return false;
            }
        }
    }
}
