#Requires -Version 7.2
# 仅读取独立规则，串行遍历双方轮次、可抢槽组合和转阶段时点。
$ErrorActionPreference='Stop'
$mod=Split-Path $PSScriptRoot
$cs="using System;`nusing System.Linq;`nusing K=Vergil945.EmperorRules;`nusing R=Vergil945.Rules;`n"
foreach($name in 'Rules','EmperorRules','EmperorShell','EncounterOrder'){
    $part=Get-Content "$mod/src/$name.cs" -Raw -Encoding UTF8
    $cs+=$part.Substring($part.IndexOf('namespace Vergil945'))+[Environment]::NewLine
}
$cs+=@'
namespace Vergil945 {
    public static class EncounterCases {
        static int count;
        static void Check(bool value,string msg){
            count++;
            if(!value)throw new InvalidOperationException(msg);
        }
        static int[] Boss(int round,int wrath,int n)=>Enumerable.Range(0,n).Select(i=>K.Plan(round,wrath,i)).ToArray();
        static int[] Guide(int round,bool heart)=>Enumerable.Range(0,3).Select(i=>R.Plan(round,i,heart)).ToArray();
        static int[] Match(int round,int wrath,int mask=0,int slots=4){
            var boss=Boss(round,wrath,slots);
            return EncounterOrder.Match(Guide(round,boss[0]==K.Heart),boss,i=>(mask&(1<<i))!=0);
        }
        public static int Run(){
            const int W=K.Whip,F=K.Fist,C=K.Scourge,G=K.Guard,M=K.March,B=K.Banquet,S=K.Sever,N=K.Rustle;
            var first=new[]{new[]{W,F,F,F},new[]{C,W,F,F},new[]{G,C,F,F},new[]{K.Feast,C,M,F}};
            var second=new[]{new[]{M,S,B,W},new[]{G,B,M,F},new[]{N,S,M,F},new[]{K.Heart,N,B,W}};
            var expected=new[]{"334","345","678","678","778","778","778"};
            var trials=new[]{"123","213","678","867","796","689","978"};
            string Digits(int[] ids)=>string.Concat(ids.Select(i=>i-R.Guide));
            for(int r=1;r<=7;r++){
                Check(Digits(Guide(r,false))==expected[r-1],"常态与绽放三槽");
                Check(Digits(Enumerable.Range(0,3).Select(i=>R.TrialPlan(r,i)).ToArray())==trials[r-1],"旧试战独立");
            }
            for(int r=1;r<=24;r++){
                int row=r==1?0:1+(r-2)%3;
                Check(Boss(r,-1,4).SequenceEqual(first[row]),"一阶段顺序");
                Check(Boss(r,r,4).SequenceEqual(first[row]),"转阶段不改已选招");
                Check(K.Plan(r,-1,9)==F,"一阶段多槽");
                foreach(int start in new[]{1,3,7,13}){
                    var line=Boss(start+r,start,4);
                    Check(line.SequenceEqual(second[(r-1)%4]),"二阶段另起循环");
                    Check(K.Plan(start+r,start,11)==line.Last(),"二阶段多槽");
                    Check(Digits(Guide(start+r,line[0]==K.Heart))==(r%4==0?"789":start+r<=2?"345":start+r<=4?"678":"778"),"决胜专属行");
                }
            }
            var state=new K.Mind();
            var shell=new EmperorShell();shell.Begin(6);shell.Pay(300);
            Check(state.Enrage(1519,false,6)&&state.WrathRound==6&&!state.Enrage(1200,true,7),"只记首次震怒");
            shell.Enrage();Check(shell.Pests==50&&shell.Cloak==1100,"本回合仅回虫甲");
            shell.Begin(7);Check(shell.Pests==50&&shell.Cloak==2000,"二阶段首回合满甲");
            shell.Begin(8);Check(shell.Pests==47&&shell.Cloak==1880,"二阶段重新衰减");
            shell.Refill();shell.Begin(9);Check(shell.Pests==44,"破甲恢复不重置阶段");
            Check(Match(1,-1).SequenceEqual(new[]{1,2,0}),"开拓接鞭与拳");
            Check(Match(2,-1).SequenceEqual(new[]{2,1,0}),"闭嘴接笞刑");
            Check(Match(3,-1).SequenceEqual(new[]{3,2,1}),"避盾，溺死接笞刑");
            Check(Match(4,-1).SequenceEqual(new[]{0,2,1}),"内出血接捕食，溺死接笞刑");
            Check(Match(6,5).SequenceEqual(new[]{1,2,0}),"双方两枚绿技都由小招接");
            Check(Match(6,5,2).SequenceEqual(new[]{2,3,0}),"抢截除后改接鞭与拳");
            Check(Match(6,5,4).SequenceEqual(new[]{1,3,0}),"换到晚宴后归还截除");
            Check(Match(7,5,2).SequenceEqual(new[]{3,-1,2}),"剩盾时空出一招单攻");
            Check(Match(8,5).SequenceEqual(new[]{1,2,0}),"溺死接窸窣");
            Check(Match(9,5).SequenceEqual(new[]{2,1,0}),"葬礼决胜，溺死接窸窣");
            Check(Match(9,5,5).SequenceEqual(new[]{3,1,0}),"锁定心脏，玩家接晚宴");
            for(int round=1;round<=14;round++)foreach(int wrath in new[]{-1,3,6})
            for(int n=4;n<=8;n++)for(int mask=0;mask<(1<<n);mask++){
                var enemy=Boss(round,wrath,n);var row=Match(round,wrath,mask,n);
                var ids=row.Where(j=>j>=0).ToArray();
                bool Open(int j)=>enemy[j]!=K.Guard&&(enemy[j]==K.Heart||(mask&(1<<j))==0);
                Check(ids.Distinct().Count()==ids.Length&&ids.All(Open),"抢占、盾或重复");
                Check(ids.Length==Math.Min(3,Enumerable.Range(0,n).Count(Open)),"空闲槽补齐");
                Check(!enemy.Contains(K.Heart)||row[2]==0,"心脏绝对锁三槽");
                Check(Enumerable.Range(0,n).Where(j=>Open(j)&&K.Get(enemy[j]).Coin==K.Kind.Sever).All(ids.Contains),"接剩余绿币");
            }
            return count;
        }
    }
}
'@
Add-Type -TypeDefinition $cs
Write-Host "$([Vergil945.EncounterCases]::Run()) 项排招、补位、转阶段和抢线组合通过"
