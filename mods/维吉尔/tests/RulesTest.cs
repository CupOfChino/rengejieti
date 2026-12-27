using System;
using System.Linq;
using System.IO;
using R=Vergil945.Rules;
using System.Collections.Generic;

static class RulesTest
{
    static int checks;
    static void Check(bool value,string name){
        if(!value)throw new Exception(name);
        checks++;
    }
    static void Main(string[] args){
        int[] attacks=Enumerable.Range(R.First,9).ToArray();
        Check(attacks.Select(R.BasePower).SequenceEqual(new[]{14,15,18,21,23,26,27,35,45}),"九招基础");
        Check(attacks.Select(id=>R.FacePower(id,0,0)).SequenceEqual(new[]{2,2,2,3,3,2,2,3,1}),"九招硬币");
        Check(attacks.Select(id=>R.FacePower(id,R.Mang(id),60)).SequenceEqual(new[]{4,4,4,7,9,2,2,5,4}),"异常上限与望");
        Check(R.CoinChanceBonus(R.First,9,1)==0&&R.CoinChanceBonus(R.Internal,2,1)==5&&R.CoinChanceBonus(R.Funeral,4,5)==10,"正面率条件");
        Check(R.CanTarget(R.Guide,887480)&&!R.Cleared("VG945TRIAL",R.GuidedWin,true),"试战目标和结局隔离");
        foreach(int role in new[]{R.Guide,R.Partner,885400,0})foreach(bool ego in new[]{false,true}){
            var pool=attacks.Where(id=>R.Can(role,ego,id)).ToArray();
            Check(pool.Length==(R.Own(role)?(ego?4:5):0),"分形态");
            Check(pool.All(id=>R.Ego(id)==ego),"错牌");
            Check(R.Can(role,ego,R.Transform)==(role==R.Partner&&!ego),"变身资格");
            Check(!R.Can(role,ego,R.Counter),"反击不可手选");
            if(role==R.Partner){
                var deck=pool.SelectMany(id=>Enumerable.Repeat(id,R.Copies(id))).ToArray();
                Check(deck.Length>=3,"起手");
                if(ego)Check(deck.Where(id=>R.Tier(id)==3).SequenceEqual(new[]{R.Drown,R.Funeral}),"两个三技能");
            }
        }
        for(int round=1;round<=100;round++){
            bool ego=round>=3;
            Check(R.Automatic(R.Guide,round)==ego&&!R.Automatic(R.Partner,round),"助战第三轮");
            for(int slot=0;slot<3;slot++)
                Check(R.Can(R.Guide,ego,R.Plan(round,slot)),"助战三槽");
        }
        Check(R.CanTarget(R.Guide,R.Emperor)&&!R.CanTarget(R.Guide,0)&&R.CanTarget(R.Partner,0),"助战锁定与伙伴自由选敌");
        int[] gap={20,30,40,30};
        for(int i=0;i<gap.Length;i++){
            int id=R.Internal+i;
            Check(R.Percent(id,0,0,1,0)==gap[i]&&R.Percent(id,0,0,R.Capacity(id),0)==0,"单皇帝容量差");
            Check(R.Percent(id,7,2,1,2)-R.Percent(id,7,2,R.Capacity(id),2)==gap[i],"容量增伤和望、流血相加");
        }
        foreach(int role in new[]{R.Guide,R.Partner,885400,0}){
            foreach(int buff in new[]{101,103,104,108,0})
                Check(R.Immune(role,buff)==(role==R.Guide&&(buff==101||buff==108)),"助战专属免疫");
            foreach(bool fell in new[]{true,false})foreach(bool alive in new[]{true,false})foreach(int entered in new[]{0,1,2})
                Check(R.Defeated(role,fell,entered,alive)==(role==R.Guide&&(fell||(!alive&&entered!=0))),"偏离命运");
        }
        Check(R.GuidedWin!=R.SoloWin,"两条胜利结局各自记录");
        foreach(var ending in new[]{R.GuidedWin,R.SoloWin}){
            Check(R.Cleared(R.StoryKey,ending,true),"通关解锁");
            Check(!R.Cleared(R.StoryKey,ending,false)&&!R.Cleared("VALENNABOSS",ending,true),"不匹配临时记录或其他剧本");
        }
        Check(!R.Cleared(R.StoryKey,null,true)&&!R.Cleared(R.StoryKey,"VG945_LOSS",true),"非胜利结局不解锁");
        Check(R.Breath(0)==1&&Math.Abs(R.Breath(1.176f)-1.019f)<.00001&&R.Breath(2.8f)==1,"待机脚点与呼吸周期");
        Check(Enumerable.Range(0,164).All(i=>R.RestFrame((i+.5f)/21)==i%82),"披风与滴血完整循环");
        var tiles=Enumerable.Range(0,R.RestCount).Select(R.RestTile).ToArray();
        Check(tiles.Length==82&&tiles.Distinct().Count()==82&&tiles.All(a=>a.X>=2&&a.Y>=2&&
            a.X+R.Tile<=1958&&a.Y+R.Tile<=1834&&(a.X+R.Tile<1178||a.Y+R.Tile<1374)),"待机图集边界");
        Check(tiles.All(a=>tiles.All(b=>a==b||Math.Abs(a.X-b.X)>=196||Math.Abs(a.Y-b.Y)>=196)),"帧格不串色");
        Check(R.Sanity(R.Partner)==2&&R.Sanity(R.Guide)==0,"向导");
        Check(R.Barrier(R.Guide,true,1)==600&&R.Barrier(R.Guide,false,1)==150&&R.Barrier(R.Guide,false,2)==100,"助战血幕");
        Check(R.Barrier(R.Partner,true,1)==60&&R.Barrier(R.Partner,false,2)==10&&R.Barrier(R.Partner,false,1)==10,"伙伴血幕");
        Check(R.Cost(330)==10&&R.Cost(20)==1,"血泪");
        Check(R.Segments(R.Counter)==1&&R.Die(R.Counter,0)==6&&R.Inflict(R.Counter,0,true)==(0,1),"血刃");
        Check(R.BlindLoss(21,5)==15&&R.BlindLoss(0,5)==0&&R.BlindLoss(4,2)==8,"盲血");
        foreach(int div in new[]{2,10}){
            var ledger=new R.Ledger();
            int total=0,damage=0;
            for(int i=0;i<40;i++){
                damage+=i;total+=ledger.Scale(i,div);
                Check(total==(damage+div-1)/div,"合计进位");
            }
        }
        var a=new R.Ledger();var b=new R.Ledger();
        Check(a.Heat(5,1,true)==0&&b.Heat(5,1,true)==0&&a.Heat(5,1,true)==1&&new R.Ledger().Heat(5,1,true)==0,"按招按人");
        // 给两张设计页提供独立的实装数值样本。
        using var writer=new StreamWriter(args[0]);
        for(int id=R.Internal;id<=R.Funeral;id++)
        foreach(int self in new[]{0,3,8})foreach(int blood in new[]{0,2,5,18})
        for(int burn=0;burn<=5;burn++)for(int count=1;count<=R.Capacity(id);count++)
        foreach(bool heart in new[]{false,true})foreach(bool ready in new[]{false,true})
        foreach(bool sword in new[]{false,true})foreach(string mode in new[]{"hit","lose","armor","miss"}){
            int own=self+R.SelfBlood(id),enemy=blood,heat=0,fire=burn,blind=0;
            int mang=ready?R.Mang(id):0;
            int up=R.Percent(id,own,enemy,count,mang)+(heart?50:0);
            int clash=R.Clash(id,self,burn+blood,mang);
            var ledger=new R.Ledger();
            for(int i=0;i<R.Segments(id);i++){
                if(mode=="miss")continue;
                var layer=R.Inflict(id,i,heart,mode=="lose");
                if(mode!="armor"){
                    enemy+=layer.Blood;
                    heat+=ledger.Heat(fire,layer.Fire,sword);
                    fire=Math.Min(5,fire+layer.Fire);
                }
                if(mode=="lose")continue;
                blind+=R.BlindCount(id,i,own+enemy);
                if(i==2&&id==R.Internal&&enemy>=3)enemy--;
                if(i==2&&id==R.Slash&&fire>=3)fire--;
            }
            writer.WriteLine(string.Join(",",id,self,blood,burn,count,heart?1:0,ready?1:0,sword?1:0,mode,
                own,enemy,fire,heat,blind,up,clash,R.BlindLoss(enemy,blind)));
        }
        Console.WriteLine(checks+" 项规则通过");
    }
}
