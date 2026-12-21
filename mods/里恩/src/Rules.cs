using System;
namespace RienPartner
{
    internal static class Rules
    {
        internal static bool IndexProfession(string name)=>name?.Trim() is "神谕代行者" or "代行者" or "苦行者" or "传令员";
        internal static (int attack,int strong) HeartLayers(int hp,int max,bool boss=false){
            max=Math.Max(1,max);
            long lost=Math.Max(0L,(long)max-hp);
            // 按完整百分比计层，不能先把 438 的百分比取整。
            return ((int)Math.Min(5,lost*100/(boss?15:10)/max),(int)Math.Min(4,lost*5/max));
        }
        // 斧、锤、鞭为打击。锥、刺剑、长枪为突刺。手半剑、大剑、镰刀为斩击。
        internal static readonly int[] Kind={0,1,2,1,0,2,1,0,2};
        internal static readonly int[] Faces={4,4,6,6,4,8,8,8,10};
        internal static readonly int[] Power={0,0,5,5,0,10,10,10,20};
        // 联合检定共用一次投掷，必须同时通过斗殴和相应属性。
        static readonly int[] Check={0,2,0,2,1,1,0,2,2};
        static readonly string[] Names={"手斧","锥","手半剑","刺剑","锤子","大剑","长枪","鞭子","镰刀"};
        internal static string CheckName(int weapon)=>Names[weapon]+" · "+(Check[weapon] switch {
            1=>"力量＋斗殴",2=>"敏捷＋斗殴",_=>"斗殴"});
        internal static int CheckValue(int weapon,int combat,int strength,int dexterity)=>Check[weapon] switch {
            1=>Math.Min(combat,strength),2=>Math.Min(combat,dexterity),_=>combat};
        internal const int Scythe=8;
        internal static int Threshold(int max)=>Math.Max(1,max*60/100);
        internal static int Draw(int skill,int karma,double u,int index){
            if(skill>=886130)return index==8?Scythe:AnyWeapon(u);
            int category=(skill-886121)%3;
            double p=345.0/945.0*(1-Math.Min(50,Math.Max(0,karma))*.01);
            bool match=u<p;
            int choice=match?(int)(u/p*3):(int)((u-p)/(1-p)*6);
            for(int w=0;w<9;w++)if((Kind[w]==category)==match&&choice--==0)return w;
            throw new ArgumentOutOfRangeException(nameof(u));
        }
        internal static bool TryDraw(ref int mask,int weapon){
            int bit=1<<weapon;
            if((mask&bit)!=0)return false;
            mask|=bit;return true;
        }
        // 伙伴摘面后只累计回合开始时没有 Furioso 的连续回合。留牌期间计数始终为零。
        internal static (bool fill,bool grant) PartnerCharge(ref int waiting,int hermes,bool addicted){
            bool ready=hermes>=9;
            if(!ready&&++waiting<3)return (false,false);
            waiting=0;
            return (!ready,!addicted);
        }
        internal static int Tier(int skill)=>(skill-886121)/3;
        // 普通闪避等权抽一把。只有技艺反击才读取反击开始时的缺口，三次允许重复。
        internal static int AnyWeapon(double u)=>Math.Min(8,(int)(u*9));
        internal static int CounterWeapon(int bits,double u){
            int missing=(~bits)&511;
            if(missing==0)missing=511;
            int count=0;
            for(int i=0;i<9;i++)if((missing&(1<<i))!=0)count++;
            int pick=Math.Min(count-1,(int)(u*count));
            for(int i=0;i<9;i++)if((missing&(1<<i))!=0&&pick--==0)return i;
            throw new ArgumentOutOfRangeException(nameof(u));
        }
        internal static int CounterDamage(int points,bool boss=false)=>Scale(points,boss?50:200);
        // 西装与反击槽共用 SetDamage 的同一份伤害。先判定门槛，加算后仅取整一次。
        internal static int CounterGuard(int damage,int slots,bool suit=false){
            bool high=damage>=10;
            long reduction=Math.Max(0,slots)*(high?100L:50L);
            if(suit)reduction+=high?200:50;
            return (int)Math.Max(0L,1000L-reduction);
        }
        internal static int FinalCounterDamage(int damage,int slots,bool suit=false)=>
            damage<=0?damage:Scale(damage,CounterGuard(damage,slots,suit));
        internal static int TakeCounterProtection(int slots,int round,ref int grantedRound){
            if(slots<=0||grantedRound==round)return 0;
            grantedRound=round;
            return slots;
        }
        // 成瘾的通用沉沦 +1 由 Give 结算。只有伙伴的 Furioso 另加 2 层。
        internal static int ExtraSinking(bool boss,bool finale,bool addicted)=>!boss&&finale&&addicted?2:0;
        internal static int Bonus(int id,int w,bool marked,bool final,bool addict){
            int tier=Tier(id);
            int add=Power[w];
            if(tier<3){
                int m=tier==0?10:tier==1?15:25;
                return add+(Kind[w]==(id-886121)%3?m:-m)+(marked&&tier==2?20:0);
            }
            return add+(marked?10:0)+(addict?30:0)+(final?(id==886130?90:id==886131?120:180):0);
        }
        internal static int Flat(int id,int total,bool tag,int rings)=>Tier(id) switch {
            1=>tag?1:0,2=>total>=6?1:0,3=>rings+Math.Min(id==886132?3:2,total/6),_=>0};
        internal static int Clash(int id,int karma,int total,bool tag)=>Tier(id) switch {
            0=>tag?10:0,2=>Math.Min(20,2*total),3=>(id-886129)*(10-Math.Min(5,karma/20)),_=>0};
        internal static int StaffDodgeLoss(int sinking)=>10+2*Math.Clamp(sinking,0,5);
        // 进攻统一用千分数，双蛇杖与指令加护的半个百分点不提前舍入。
        internal static int StaffBonus(int stock)=>25*Math.Clamp(stock,0,10);
        internal static int IndexBonus(bool marked,int guard,int sanityLead)=>
            (marked?100:0)+(guard==9?300:marked?25*guard:0)+10*Math.Clamp(sanityLead/2,0,30);
        internal static int Scale(int value,int units)=>value<=0?value:(int)Math.Min(int.MaxValue,((long)value*Math.Max(0,units)+999)/1000);
    }
}
