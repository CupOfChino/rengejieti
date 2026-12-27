using System;
using System.Collections.Generic;
using BusCombat;
using K=Vergil945.EmperorRules;
using R=Vergil945.Rules;

namespace Vergil945
{
    // 原点在画面上沿中点。两侧共用一组坐标，特效排版与离线样张走同一份绘制列表。
    internal static class ForecastPanel
    {
        internal const int Text=-1,Block=-2,Left=-3,Right=-4,Body=-5,Buff=-6;
        const int White=0xffefd5,Gold=0xffda65,Light=0xfff369,Red=0xff5148,Ink=0x090609;
        static readonly int[] Ratings={0xff4944,0xff9357,0xffefd5,0xffcf5b,0xffea21};
        // 与行动槽读同一份颜色，保留其他作者的自定义色。未登记的普通攻击沿用旧外框。
        internal static int Accent(int id){
            if(!BusApi.TrySkillColor(id,out var color))return 0xb38455;
            return (color.r<<16)|(color.g<<8)|color.b;
        }
        internal static int Frame(int id)=>id switch{
            >=R.First and <=R.Funeral or K.Rustle or K.Sever or K.Banquet or K.Heart=>2,
            K.Whip or K.Feast or K.Scourge or K.March=>1,_=>0
        };
        internal sealed class Part {
            public int Kind,X,Y,W,H,Rgb,Font,Angle,Alpha,HeadingId;
            public int Warning=>HeadingId==0?0:BusApi.SkillLevel(HeadingId);
            public string Value;
        }
        internal sealed class Sheet {
            internal readonly List<Part> Parts=new();
            internal void Add(int kind,int x,int y,int w,int h,int rgb=0xffffff,int angle=0,int alpha=255,
                string text=null,int font=0,int headingId=0){
                Parts.Add(new Part{Kind=kind,X=x,Y=y,W=w,H=h,Rgb=rgb,Angle=angle,Alpha=alpha,Value=text,Font=font,HeadingId=headingId});
            }
            internal void Print(string s,int x,int y,int w,int size,int color=White,int angle=0){
                if(!string.IsNullOrEmpty(s))Add(Text,x,y,w,size+10,color,angle,255,s,size);
            }
        }
        internal static (string,string) Keyword(int id)=>id switch{
            R.Internal or R.Slash=>("不可摧毁","不可摧毁硬币退出拼点后\n仍能攻击，但可被截除。"),
            R.Drown or R.Funeral=>("盲血","回合结束时，失去等于流血与盲血\n层数乘积的生命值（至多15点），\n随后额外触发1次流血。"),
            887404 or 887405=>("望","每层望使硬币威力 +1，\n本招伤害 +15%。\n精神衰弱或精神枯竭时无法获得。"),
            K.Feast or K.Sever or K.Banquet=>("截除","截除硬币能摧毁不可摧毁硬币。\n被截除的段数不再发动。"),
            K.Heart=>("不可摧毁","不可摧毁硬币退出拼点后\n仍能攻击所有目标，但不再\n造成额外的真实伤害。"),
            K.Guard=>("定向防御","被指向的目标对皇帝造成的\n攻击技能伤害减半。速度高于\n皇帝时可改由自己接下防御。"),
            K.Rustle=>("震颤","引爆时结算目标当前的震颤形态。"),
            K.Scourge or K.Whip=>("不可摧毁","拼点失败后仍能攻击，\n伤害-80%，无法造成混乱。"),
            K.Fist or K.March=>("攻击害虫【蜚蠊】","每层使生命值上限降低1%。\n回合开始时每层造成12点固定伤害，\n优先消耗护盾。"),
            _=>("拼点","每轮失利退出一枚硬币。\n正面率影响每枚硬币的结果。")
        };
        static void Box(Sheet s,int x,int y,int sign,int rgb,string heading,int h,int skill=0){
            s.Add(Block,x,y+19+h/2,302,h,Ink,0,232);
            s.Add(Block,x,y+19+h,302,1,rgb,0,180);
            s.Add(8,x,y,-sign*308,39,rgb);
            s.Add(Text,x+sign*53,y,174,34,text:heading,font:24,rgb:White,headingId:skill);
        }
        static void Side(Sheet s,int d,int id,ClashPower p,ClashPower other,int bonus){
            int rgb=Accent(id),cx=d*179;
            int count=Math.Min(9,p.Count);
            for(int i=0;i<count;i++){
                int tile=p.Coin==ClashCoin.Red?5:p.Coin==ClashCoin.Sever?6:4;
                s.Add(tile,d*(321+24*i),53,22,22,0xffffff,0,i<p.ZeroCoins?100:255);
            }
            if(count<p.Count)s.Print("×"+p.Count,d*572,52,64,20,Gold);
            s.Print("+"+ForecastCard.Number(p.Face),d*281,53,60,30,Gold);
            s.Add(10,cx,112,146,146);
            s.Add(d<0?Left:Right,cx,112,95,95);
            s.Add(Frame(id),cx,112,146,146,rgb);
            s.Print(bonus>=0?"+"+bonus+"%":"",cx,27,148,34,Light);
            s.Print(ForecastCard.Number(p.Low(other)),d*78,84,58,32,Light);
            s.Add(Block,d*78,109,14,3,White);
            s.Print(ForecastCard.Number(p.High(other)),d*78,136,62,40,Light);
            s.Add(7,d*191,209,-d*242,46,rgb,d*14);
            s.Print(p.Name,d*191,209,203,23,White,d*14);
            int cap=R.Attack(id)?R.Capacity(id):K.Get(id)?.Capacity??1;
            string kind=p.Coin==ClashCoin.Red?"不可摧毁":p.Coin==ClashCoin.Sever?"截除":"普通";
            s.Print(kind+"×"+p.Count+"  正面"+p.Heads+"%",d*437-52,104,178,17,Gold);
            s.Add(11,d*437+56,104,17,17);
            s.Print("容量 "+cap,d*437+102,104,70,19,Gold);
            Box(s,d*437,148,d,rgb,"技能效果",299,id);
            Box(s,d*766,181,d,rgb,"关键词",265);
            if(p.AntiRed>0&&other!=null){
                int n=other.Coin==ClashCoin.Red?other.Count:0;
                s.Print("不可摧毁硬币×"+n+"，基础威力+"+n*p.AntiRed,d*766,445,282,17,Red);
            }
            if(id==K.Fist||id==K.March)s.Print("攻击害虫【蜚蠊】优先消耗护盾",d*766,445,282,17,Gold);
            if(p.ZeroCoins>0){
                s.Add(Buff,d*437-124,76,17,17,text:K.Paralysis.ToString());
                s.Print("麻痹   前 "+p.ZeroCoins+" 枚硬币威力归零",d*437+10,76,240,16,Red);
            }
        }
        internal static Sheet Make(ForecastCard pair,int allyId,int enemyId,int allyBonus,int enemyBonus,
            string status,ClashPower single=null){
            var s=new Sheet();
            s.Add(9,0,211,1960,434);
            if(pair!=null){
                Side(s,-1,allyId,pair.Ally,pair.Enemy,allyBonus);
                Side(s,1,enemyId,pair.Enemy,pair.Ally,enemyBonus);
                s.Add(3,0,106,103,110);
                s.Print(pair.Verdict,0,30,167,34,Ratings[pair.Grade]);
                s.Print("拼赢 "+pair.Percent,0,177,134,19,Gold);
                s.Print(pair.Label,0,239,216,18);
                s.Print(status,0,259,246,18,Red);
            }else if(single!=null){
                int d=enemyId==0?-1:1;
                Side(s,d,d<0?allyId:enemyId,single,null,d<0?allyBonus:enemyBonus);
                s.Print(status,-d*80,108,220,26,Gold);
            }
            return s;
        }
    }
}
