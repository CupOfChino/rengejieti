using System;

namespace Vergil945
{
    // 不依赖游戏对象。技能编号、行动逻辑和逐段结算在离线回归与正式代码中共用。
    internal static class Rules
    {
        public const int Guide=887400, Partner=887420, Sword=887410, Transform=887419;
        public const int Gaze=887413, GuideTrait=887421, Form=887431, Blind=887432, Heart=887433;
        public const int Emperor=887450;
        public const string StoryKey="VERGIL945", GuidedWin="VG945_GUIDED_WIN", SoloWin="VG945_SOLO_WIN";
        public const int NormalDeck=887441, EgoDeck=887442;
        public const int First=887401, Cut=887402, Internal=887406, Slash=887407,
            Drown=887408, Funeral=887409, Counter=-1, Thorn=-2;
        public static bool Attack(int id)=>id>=First && id<=Funeral;
        public static bool Ego(int id)=>id>=Internal && id<=Funeral;
        public static bool Own(int role)=>role==Guide || role==Partner;
        public static bool Can(int role,bool ego,int id) => id==Transform ? role==Partner && !ego :
            Own(role) && Attack(id) && Ego(id)==ego;
        public static bool CanTarget(int role,int enemy)=>role!=Guide||enemy==Emperor||enemy==887480;
        public static bool Immune(int role,int status)=>role==Guide&&status is 101 or 108;
        public static bool Defeated(int role,bool fallen,int entered,bool survivor)=>
            role==Guide&&(fallen||entered>0&&!survivor);
        public static bool Cleared(string module,string ending,bool real)=>
            real&&module==StoryKey&&ending is GuidedWin or SoloWin;
        public static bool Automatic(int role,int round)=>role==Guide && round>=3;
        public static int Barrier(int role,bool self,int players)=>role==Partner ? (self?60:10) :
            role==Guide ? (self?600:players==1?150:100) : 0;
        public static int Sanity(int role)=>role==Partner?2:0;
        // 绽放静息。以脚底为轴缓升缓落，吐气稍长，滴血与呼吸各自循环。
        public static float Breath(float seconds){
            double t=seconds/2.8;
            double p=t-Math.Floor(t);
            double k=p<.42?p/.42:(1-p)/.58;
            return (float)(1+.019*k*k*(3-2*k));
        }
        public const int RestCount=82, Tile=192;
        public static int RestFrame(float seconds)=>(int)(seconds*21)%RestCount;
        // 图集从左上计数，前七行各十格，末两行各六格，右下留给躯干。
        public static (int X,int Y) RestTile(int i)=>i<70?
            (2+i%10*196,2+i/10*196):(2+(i-70)%6*196,2+(7+(i-70)/6)*196);

        // 同档招式各自入池，三张手牌沿用框架的抽取、保留和消耗时机。
        public static int Tier(int id)=>id switch {
            First or Cut or Internal=>1, 887403 or 887404 or Slash=>2,
            887405 or Drown or Funeral=>3, _=>0
        };
        public static int Copies(int id)=>Tier(id) switch {1=>3,2=>2,3=>1,_=>0};
        // 表中为从 1 开始的技能序号。决胜行只由正式战的瞄准心脏触发。
        static readonly int[,] BattleOrder={{3,3,4},{3,4,5},{6,7,8},{7,7,8},{7,8,9}};
        static readonly int[,] TrialOrder={{1,2,3},{2,1,3},{6,7,8},{8,6,7},{7,9,6},{6,8,9},{9,7,8}};
        static readonly int[] Power={14,15,18,21,23,26,27,35,45};
        public static int BasePower(int id)=>Power[id-First];
        public static int FacePower(int id,int mang,int target){
            int raw=id==Funeral?1:id is 887404 or 887405 or Drown?3:2;
            return raw+mang+(Ego(id)?0:Math.Min(target/6,2+Mang(id)));
        }
        public static int CoinChanceBonus(int id,int self,int target)=>
            5*Math.Min(2,(target+(Ego(id)?self:0))/2);
        public static int Plan(int round,int slot,bool heart=false) {
            int row=round<=1?0:round==2?1:heart?4:round<=4?2:3;
            return Guide+BattleOrder[row,Math.Min(slot,2)];
        }
        public static int TrialPlan(int round,int slot) {
            int row=round<=2?Math.Max(0,round-1):2+(round-3)%5;
            return Guide+TrialOrder[row,slot<=2?slot:1];
        }
        public static int Capacity(int id)=>id switch {
            Internal=>3,Slash=>4,Drown=>5,Funeral=>4,887403=>2,887404=>3,887405=>4,_=>1
        };
        public static int Segments(int id)=>id==Counter?1:id==Funeral?5:id==887405?4:Attack(id)?3:0;
        public static int Die(int id,int i)=>id switch {
            Funeral when i>=3=>10, Funeral or Drown when i==2=>8,Counter=>Die(Internal,2),_=>6
        };
        public static int Mang(int id)=>id switch {887404=>1,887405 or Drown=>2,Funeral=>3,_=>0};
        public static int SelfBlood(int id)=>id switch {Internal or Slash=>1,Drown=>2,Funeral=>3,_=>0};
        public static int Flat(int id,int target)=>Ego(id)?0:Math.Min(2+Mang(id),target);
        public static int Clash(int id,int self,int target,int mang)=>
            (Ego(id)?15+10*Math.Min(4,self+target):10*Flat(id,target))+5*mang;
        public static int Percent(int id,int self,int target,int count,int mang) {
            int limit=id==Funeral?50:id==Drown?30:20;
            return 15*mang+(Ego(id)?Math.Min(limit,5*(self+target))+10*Math.Max(0,Capacity(id)-Math.Max(1,count)):0);
        }
        public static int BlindCount(int id,int i,int blood) =>
            id==Drown&&i==1?Math.Min(3,blood/3):id==Funeral&&i==2?Math.Min(5,blood/3):0;
        public static int BlindLoss(int blood,int blind)=>Math.Min(15,Math.Min(15,blood)*Math.Min(5,blind));
        public static int Plus(int n,bool heart)=>n>0&&heart?n+1:n;
        public static (int Fire,int Blood) Inflict(int id,int i,bool heart,bool lost=false) {
            if(id==Counter)return (0,1);
            if(lost)return (0,Ego(id)&&i==0?Plus(1,heart):0);
            int fire=id switch {Internal or Funeral=>1,Slash=>i==0?1:0,Drown=>2,
                _=>i==0||i==1&&id!=887403&&id!=887404?1:0};
            int blood=id switch {Internal=>1,Slash=>i==0?1:2,Drown=>2,Funeral=>i<2?1:2,_=>0};
            return (Plus(fire,heart),Plus(blood,heart));
        }
        public static int DodgePenalty(int stacks)=>10+Math.Min(10,2*stacks);
        public static int Cost(int max)=>(max*3+99)/100;
        // 账本由每次攻击的每个实际目标独占，销毁行动即丢弃余层。
        internal sealed class Ledger
        {
            int overflow, points;
            public int Heat(int burn,int add,bool sword) {
                if(!sword)return 0;
                overflow+=Math.Max(0,burn+add-5);
                int result=overflow/2;
                overflow%=2;
                return result;
            }
            public int Scale(int damage,int divisor) {
                if(damage<=0)return 0;
                int before=points;
                points+=damage;
                return (points+divisor-1)/divisor-(before+divisor-1)/divisor;
            }
        }
    }
}
