using System;
using System.Linq;
using BusCombat;

public static class CoinClashCases
{
    static int tests;
    static void Assert(bool ok,string message){
        if(!ok)throw new Exception(message);
        tests++;
    }
    static int Zero(int max)=>0;
    static void Forecast(ClashPower a,ClashPower b,double expected,string message){
        double ab=ClashForecast.WinChance(a,b),ba=ClashForecast.WinChance(b,a);
        Assert(ab>=0&&ab<=1&&ba>=0&&ba<=1&&Math.Abs(ab-expected)<1e-12&&Math.Abs(ab+ba-1)<1e-12,
            message+" / "+ab+" / "+ba);
    }
    static void ForecastCases(){
        var flat=new ClashPower("恒定",3,0,1,50);
        Forecast(flat,flat,.5,"恒等平局");
        Forecast(new ClashPower("同点两币",3,0,2,100),flat,.75,"平局只裁定当前一枚");
        Forecast(new ClashPower("平或胜",3,1,1,10),flat,1-.5*Math.Pow(.9,8),"连续八次平局");
        var zero=new ClashPower("零",0,0,1,0);
        Forecast(new ClashPower("微差",.999e-7,0,1,0),zero,.5,"小于误差");
        Forecast(new ClashPower("临界",1e-7,0,1,0),zero,1,"等于误差不算平局");
        var pair=new ClashPower("双击",3,1,2,50);
        var half=new ClashPower("半点DB",3,0,1,0,modifier:.5);
        Forecast(pair,half,.875,"首轮四分之三，碎币后半数翻盘");
        Forecast(pair.Adjusted(0,1),half,.75,"首枚麻痹碎后尾币仍有威力");
        Forecast(pair.Adjusted(0,9),half,0,"全麻痹");
        Forecast(pair.Adjusted(1,2),half,1,"麻痹保留拼点修正");
        var sever=new ClashPower("截除",12,8,2,50,ClashCoin.Sever,antiRed:20);
        var drown=new ClashPower("溺死于血中",35,5,3,100,ClashCoin.Red);
        Forecast(drown,sever,0,"截除按初始三红加六十，碎币后不递减");
        Forecast(drown.Adjusted(0,3),sever,0,"麻痹不取消红币身份");
        Forecast(new ClashPower("普通调查员",35,5,3,100),sever,1,"非红币不触发截除加成");
        var trial=new ClashPower("皇帝的拳",12,11,2,50);
        Forecast(new ClashPower("调查员",18,0,1,90),trial,.125,"敌方两币先全反再单反");
        var maximum=new ClashPower("六十四枚",9,.25,64,87,modifier:-1.5).Adjusted(0,7);
        Forecast(maximum,maximum,.5,"六十四枚对称");
        Assert(pair.ZeroCoins==0&&drown.Count==3&&sever.Low(drown)==72,"预览不改写快照");
    }
    public static void Main(){
        ForecastCases();
        var knife=new ClashPower("小刀",3,3,1,90,modifier:2);
        var funeral=new ClashPower("葬礼",45,4,5,100,ClashCoin.Red);
        var dummy=new ClashPower("皇帝的拳",12,11,2,50);
        var trial=new CoinClash(funeral,dummy,Zero);
        Assert(trial.Rounds.Count==2&&trial.First.Lost==0&&!trial.Second.Remains,"先手完胜");
        Assert(trial.First.Power.SequenceEqual(new[]{49,53,57,61,65}),"满望葬礼攻击重投");
        Assert(new CoinClash(knife,null,Zero).First.Power.Single()==6&&knife.High(null)==8,"单方与仅拼点的DB");
        var many=new ClashPower("三击",3,1,3,50);
        var foe=new ClashPower("一击",4,0,1,0);
        int[] draws={99,99,99,0, 0,0,0, 0,99};int i=0;
        var partial=new CoinClash(many,foe,n=>draws[i++]);
        Assert(partial.First.Power.SequenceEqual(new[]{-1,4,4})&&partial.First.Removed==1,"失去首段，反面保留累计威力");
        Assert(partial.Rounds[1].First.Faces.Length==2&&partial.Rounds[1].Winner==0,"剩余硬币重投");
        var boss=new ClashPower("决胜",80,1,1,100);
        var red=new CoinClash(boss,funeral,Zero);
        Assert(red.Second.Defeated&&red.Second.Remains&&red.Second.Power.SequenceEqual(new[]{46,47,48,49,50}),"红币败退保留，面值降为1");
        var green=new ClashPower("截除",10,1,1,100,ClashCoin.Sever,antiRed:20);
        Assert(green.Low(funeral)==110&&green.Low(knife)==10,"按敌对红币数克制");
        Assert(!new CoinClash(green,funeral,Zero).Second.Remains,"截除红币");
        Assert(new CoinClash(foe,foe,Zero).Rounds.Count==8,"恒等平局兜底");
        var mixed=new ClashPower("半点",3,1.5,2,100,modifier:.5);
        Assert(new CoinClash(mixed,null,Zero).First.Power.SequenceEqual(new[]{5,6})&&mixed.High(null)==6.5,"小数保留到出伤");
        var random=new Random(945);
        for(int k=0;k<1000;k++){
            var clash=new CoinClash(many,dummy,random.Next);
            Assert(clash.First.Defeated!=clash.Second.Defeated&&clash.Rounds.Count<=8*4,"唯一胜者及有界重投");
            Assert(clash.Rounds.Count(r=>r.Winner==1)==clash.First.Lost&&
                clash.Rounds.Count(r=>r.Winner==0)==clash.Second.Lost,"逐拼扣币");
        }
        Console.WriteLine($"拼点规则通过 {tests} 项");
    }
}
