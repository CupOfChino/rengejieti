#Requires -Version 7.2
# 直接载入生产规则与框架掷币器，无需游戏或候选包。
$ErrorActionPreference='Stop'
$root=Split-Path $PSScriptRoot
$rules=Get-Content -LiteralPath "$root/src/EmperorRules.cs" -Raw
$shell=Get-Content -LiteralPath "$root/src/EmperorShell.cs" -Raw
$coins=Get-Content -LiteralPath "$root/../巴士战斗框架/src/CoinClash.cs" -Raw
$cases=@'
namespace Vergil945 {
    using BusCombat;
    using K=EmperorRules;
    public static class EmperorCases {
        static void Check(bool ok,string reason){if(!ok)throw new Exception(reason);}
        static ClashPower Make(int id){
            var m=K.Get(id);
            return new ClashPower(m.Name,m.Power,m.Face,m.Count,50,(ClashCoin)(int)m.Coin,antiRed:m.AntiRed);
        }
        public static void Run(){
            Check(K.Moves.Length==10&&K.Get(887450)==null&&K.Get(887461)==null,"技能边界");
            var expected=new[]{"92/1/12/11/2/Normal/0","93/1/12/8/3/Red/0","90/1/13/13/1/Sever/10",
                "90/7/14/13/2/Red/0","90/1/10/10/3/Normal/0","95/7/17/8/4/Normal/0","90/7/12/8/2/Sever/20",
                "90/1/10/9/2/Sever/20","95/7/60/3/4/Red/0","90/1/10/10/1/Red/0"};
            int hits=0;
            for(int i=0;i<10;i++){
                var m=K.Get(K.Fist+i);
                Check(m.Id==K.Fist+i&&m.Lock==(i==8)&&m.Hits==(i!=9),"锁槽或防御");
                Check($"{m.Level}/{m.Capacity}/{m.Power}/{m.Face}/{m.Count}/{m.Coin}/{m.AntiRed}"==expected[i],m.Name);
                if(m.Hits)hits+=m.Count;
            }
            Check(hits==23,"主命中数");
            Check(K.Layers(5,2)==4&&K.Layers(3,3)==4&&K.Layers(2,2)==3&&K.Layers(5,0)==2&&
                K.Layers(5,3)==5&&K.Layers(10,4)==9&&K.Layers(10,0)==5&&K.Layers(0,3)==3,"层数加半强度向下取整");
            Check(K.RandomLayers(K.Whip,2)==0&&K.RandomLayers(K.Scourge,1)==0&&K.RandomLayers(K.Heart,3)==4,"分段随机异常");
            Check(K.OnHitPests(K.March,2,true)==5&&K.OnHitPests(K.March,0,false)==3&&K.OnHitPests(K.Fist,0,true)==2,"震怒仅翻倍军势");
            Check(K.MaxLoss(20,50)==10&&K.MaxLoss(330,50)==165&&K.MaxLoss(20,10)==2&&K.MaxLoss(1,50)==0,"上限独立计算");
            Check(K.Quarter(21)==6&&K.Quarter(330)==83&&K.Quarter(3041)==761,"25%取整");
            var shell=new EmperorShell();
            shell.Begin(1);shell.Pay(300);shell.Filter(103,50,true,false);
            shell.Enrage();Check(shell.Pests==50&&shell.Cloak==1700,"转阶段不重发盾");
            var mind=new K.Mind();
            Check(!mind.End(3,1)&&!mind.End(4,0)&&mind.RestoreAt==5&&!mind.End(4,0)&&mind.End(5,0)&&!mind.End(6,60),"归零完整回合");
            Check(!mind.End(7,0)&&!mind.Enrage(1521,false)&&mind.Enrage(1520,false)&&!mind.End(8,25)&&!mind.Enrage(789,true),"一次转阶段清预约");
            Check(new K.Mind().Enrage(2200,true)&&!new K.Mind().Enrage(0,false),"混乱与阵亡");
            Check(K.Penalty(51,3041)==(0,0)&&K.Penalty(50,3041)==(8,3)&&K.Penalty(26,2280)==(8,5)&&K.Penalty(25,1520)==(10,9)&&K.Penalty(0,760)==(10,11),"精神与血量档");
            Check(K.LostSan(1)==3&&K.LostSan(5)==4&&K.LostSan(11)==6,"精神按交锋次数");
            for(int id=97264001;id<=97264035;id++)
                Check(K.CanTake(id)==(new[]{6,12,14,21,15,10,26,7,5,24}).Contains(id-97264000),"捕食 "+id);
            Check(!K.CanTake(887421)&&!K.CanTake(887436)&&!K.CanTake(886153),"保护专属状态");
            Check(K.Get(K.Fist).Bonus(7,7)==130&&K.Get(K.Rustle).Bonus(5,6)==30&&K.Get(K.Heart).Bonus(8,50)==0,"逐目标加成");
            Check(K.Damage(100,0,5,false,false)==200&&K.Damage(100,0,5,true,false)==40&&K.Damage(100,0,0,false,true)==60,"充能及接招");
            var heart=Make(K.Heart);
            var strong=new ClashPower("胜方",110,0,1,100);
            var clash=new CoinClash(heart,strong,n=>0);
            Check(clash.First.Clashes==4&&clash.First.Lost==4&&clash.First.Removed==0&&clash.First.Power.SequenceEqual(new[]{61,62,63,64}),"心脏败退保留四段");
            Check(Make(K.Sever).Low(heart)==92&&Make(K.Feast).Low(heart)==53&&Make(K.Banquet).Low(null)==10,"截除反红");
            Check(!new CoinClash(heart,Make(K.Sever),n=>0).First.Remains,"截除可碎红");
            var weak=heart.Adjusted(-15,3);
            Check(weak.Low(null)==45&&weak.High(null)==48&&heart.High(null)==72,"麻痹预览与原值隔离");
            var attack=new CoinClash(weak,null,n=>0).First;
            Check(attack.Clashes==0&&attack.Power.SequenceEqual(new[]{60,60,60,63})&&attack.Heads.All(h=>h),"麻痹仍命中，拼点修正不进入基础出伤");
            var other=new ClashPower("对手",61,0,1,100);
            var draws=new Queue<int>(new[]{99,99,99,99,0});
            var win=new CoinClash(heart,other,n=>draws.Count==0?0:draws.Dequeue()).First;
            Check(!win.Defeated&&win.Lost==1&&win.Removed==0&&win.Clashes==2,"先碎一枚再拼赢，仅剩三段未碎");
        }
    }
}
'@
Add-Type -TypeDefinition ("using System.Linq;`n"+$coins+$rules.Substring($rules.IndexOf('namespace Vergil945'))+$shell.Substring($shell.IndexOf('namespace Vergil945'))+$cases)
[Vergil945.EmperorCases]::Run()
Write-Host '皇帝十招、23 段、层数折算、虫甲、震怒、精神、白名单、麻痹与碎币通过'
