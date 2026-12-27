using System;
using System.Collections.Generic;

namespace BusCombat
{
    public enum ClashCoin { Normal, Red, Sever }

    // 仅保存这次出手的快照。DB、减威等拼点修正不进入命中威力。
    public sealed class ClashPower
    {
        public readonly string Name;
        public readonly double Base, Face, Modifier;
        public readonly int Count, Heads, AntiRed;
        public readonly ClashCoin Coin;
        // 本次技能原段号中，前若干枚保留正反面和命中，威力变动固定为 0。
        public int ZeroCoins {get;private set;}
        public ClashPower Adjusted(double modifier,int zeroCoins=0)=>
            new ClashPower(Name,Base,Face,Count,Heads,Coin,Modifier+modifier,AntiRed){
                ZeroCoins=Math.Min(Count,Math.Max(0,zeroCoins))
            };
        public ClashPower(string name,double power,double face,int count,int heads,
            ClashCoin coin=ClashCoin.Normal,double modifier=0,int antiRed=0)
        {
            if(count<1||count>64||power<0||face<0||!Finite(power+face*count+Math.Abs(modifier)))
                throw new ArgumentOutOfRangeException(nameof(count),"无效的拼点威力或硬币数");
            Name=name??"";Base=power;Face=face;Count=count;Coin=coin;
            Heads=Math.Max(0,Math.Min(100,heads));Modifier=modifier;AntiRed=antiRed;
        }
        static bool Finite(double n)=>!double.IsNaN(n)&&!double.IsInfinity(n);
        public double Start(ClashPower other)=>Base+(other?.Coin==ClashCoin.Red?AntiRed*other.Count:0);
        public double Low(ClashPower other)=>Start(other)+Modifier;
        public double High(ClashPower other)=>Low(other)+Face*(Count-ZeroCoins);
    }

    public sealed class ClashRoll
    {
        public readonly bool[] Faces;
        public readonly double Value;
        internal ClashRoll(ClashPower skill,ClashPower enemy,int lost,Func<int,int> draw){
            Faces=new bool[skill.Count-lost];
            int count=0;
            for(int i=0;i<Faces.Length;i++){
                Faces[i]=draw(100)<skill.Heads;
                if(Faces[i]&&i+lost>=skill.ZeroCoins)count++;
            }
            Value=skill.Low(enemy)+skill.Face*count;
        }
    }

    public sealed class ClashRound
    {
        public readonly ClashRoll First,Second;
        public readonly int Winner; // -1 平局，0 先手，1 后手
        internal ClashRound(ClashRoll a,ClashRoll b,int winner){First=a;Second=b;Winner=winner;}
    }

    public sealed class ClashOutcome
    {
        public readonly ClashPower Skill;
        public readonly int Lost,Removed,Clashes;
        public readonly bool Defeated;
        // 段号从零开始，-1 表示整段已移除；0 仍是一次命中。
        public readonly int[] Power;
        public readonly bool[] Heads;
        internal ClashOutcome(ClashPower skill,ClashPower enemy,int lost,Func<int,int> draw,int clashes){
            Clashes=clashes;
            Skill=skill;Lost=lost;Defeated=lost==skill.Count;
            Removed=skill.Coin==ClashCoin.Normal||skill.Coin==ClashCoin.Red&&enemy?.Coin==ClashCoin.Sever?lost:0;
            Power=new int[skill.Count];Heads=new bool[skill.Count];
            double value=skill.Start(enemy);
            for(int i=0;i<skill.Count;i++){
                if(i<Removed){Power[i]=-1;continue;}
                Heads[i]=draw(100)<skill.Heads;
                if(Heads[i]&&i>=skill.ZeroCoins)value+=Defeated?1:skill.Face;
                Power[i]=(int)Math.Round(value,MidpointRounding.AwayFromZero);
            }
        }
        public bool Remains=>Removed<Power.Length;
    }

    // 只读威力快照，预览不消耗战斗随机数，也不执行技能的准备或结算回调。
    public static class ClashForecast
    {
        static (double win,double tie) Mix((double win,double tie) tails,(double win,double tie) heads,double p)=>
            (tails.win*(1-p)+heads.win*p,tails.tie*(1-p)+heads.tie*p);

        public static double WinChance(ClashPower ally,ClashPower enemy){
            if(ally==null||enemy==null)throw new ArgumentNullException();
            // 反红加成按对手原始硬币总数计算。麻痹从首段起生效，碎掉前段后有威力的币仍在。
            int a=ally.Count-ally.ZeroCoins,b=enemy.Count-enemy.ZeroCoins;
            double left=ally.Low(enemy),right=enemy.Low(ally);
            if(CoinClash.Compare(left,enemy.High(ally))==0)return 1;
            if(CoinClash.Compare(ally.High(enemy),right)==1)return 0;

            // 初始下标是两边的正面数。分别沿两轴按正面率合并相邻结果，
            // 第 k 轮后下标 k 即 k 枚有效硬币的单次胜、平概率。倒序避免覆盖输入。
            var rolls=new (double win,double tie)[a+1,b+1];
            for(int i=0;i<=a;i++)for(int j=0;j<=b;j++){
                int winner=CoinClash.Compare(left+ally.Face*i,right+enemy.Face*j);
                rolls[i,j]=(winner==0?1d:0d,winner<0?1d:0d);
            }
            double p=ally.Heads/100d,q=enemy.Heads/100d;
            for(int k=1;k<=a;k++)for(int i=a;i>=k;i--)for(int j=0;j<=b;j++)
                rolls[i,j]=Mix(rolls[i-1,j],rolls[i,j],p);
            for(int k=1;k<=b;k++)for(int j=b;j>=k;j--)for(int i=0;i<=a;i++)
                rolls[i,j]=Mix(rolls[i,j-1],rolls[i,j],q);

            // 当前剩 i 对 j 枚。赢一轮转到同一行 j-1，输一轮转到上一行 j。
            var chance=new double[enemy.Count+1];
            chance[0]=1;
            for(int i=1;i<=ally.Count;i++)for(int j=1;j<=enemy.Count;j++){
                var r=rolls[Math.Min(a,i),Math.Min(b,j)];
                double win=.5; // 连续平局达上限后随机裁定这一轮
                for(int k=0;k<CoinClash.TieLimit;k++)win=r.win+r.tie*win;
                win=Math.Min(1,win);
                chance[j]=win*chance[j-1]+(1-win)*chance[j];
            }
            return chance[enemy.Count];
        }
    }

    public sealed class CoinClash
    {
        internal const int TieLimit=8;
        internal static int Compare(double first,double second){
            double difference=first-second;
            return Math.Abs(difference)<1e-7?-1:difference>0?0:1;
        }
        public readonly List<ClashRound> Rounds=new();
        public readonly ClashOutcome First,Second;
        public CoinClash(ClashPower first,ClashPower second,Func<int,int> draw){
            if(first==null||draw==null)throw new ArgumentNullException();
            int a=0,b=0,ties=0;
            if(second!=null){
                while(a<first.Count&&b<second.Count){
                    var left=new ClashRoll(first,second,a,draw);
                    var right=new ClashRoll(second,first,b,draw);
                    int won=Compare(left.Value,right.Value);
                    // 固定点数相同或连续平局时不能卡住战斗。
                    if(won<0&&++ties>=TieLimit)won=draw(2);
                    Rounds.Add(new ClashRound(left,right,won));
                    if(won<0)continue;
                    ties=0;
                    if(won==0)b++;else a++;
                }
                Second=new ClashOutcome(second,first,b,draw,Rounds.Count);
            }
            First=new ClashOutcome(first,second,a,draw,Rounds.Count);
        }
    }
}
