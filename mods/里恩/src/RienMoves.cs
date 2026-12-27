using System;

namespace RienPartner
{
    // 武器和伤害骰已经由 Rules 抽好。分镜只读取段位，两种形态用相同逻辑编号，分开查画面与声音。
    internal sealed class RienMoves
    {
        // 每行依次为起手、中途、收尾。镰刀的两个中途动作是回环和多段连斩。
        static readonly int[][] Pool={
            new[]{0,13,40},new[]{1,42,34},new[]{2,30,26},new[]{3,15,32},
            new[]{4,22,41},new[]{5,28,33},new[]{6,20,36},new[]{7,23,29},
            new[]{27,17,19,37}
        };
        readonly int[] middle=new int[9];
        internal static int Source(int clip)=>clip switch {40=>0,41=>4,42=>1,43=>18,_=>clip};
        internal static int AudioId(int clip)=>clip is 19 or 43?886245:886201+clip;
        // 每次行动各用一份。换手和官方零秒墨声共用计数，不影响其他打击声。
        internal sealed class InkMix
        {
            internal const string File="04 战斗音效/组 02/indexfather_2_2-1-01.ogg";
            internal const string OfficialFile="04 战斗音效/官方原声/indexfather_2_2-1.ogg";
            float last=float.NegativeInfinity,queuedSpeed,previousSpeed;
            int count;
            bool handoff;

            internal void Begin(int clip){
                handoff=clip==9;
                previousSpeed=queuedSpeed;
                queuedSpeed=0;
            }
            internal float Gain(string file,float at,float speed,float now){
                if((file!=File&&file!=OfficialFile)||at!=0)return 1;
                if(!handoff&&previousSpeed==speed)return 0;
                float gap=now-last;
                last=now;
                count=gap>=1.92f?1:count+1;
                if(handoff)queuedSpeed=speed;
                else if(file!=OfficialFile||speed!=1)return 1;
                float full=handoff?.70f:1;
                if(count==1)return full;
                float soft=handoff?(count==2?.225f:.15f):(count==2?.62f:.46f);
                return soft+(full-soft)*RienTiming.Ease((gap-1f)/.92f);
            }
        }
        // 判定期间可以提前读取确定的起手，不推进中间段的轮换。
        internal static int Opening(int weapon,int count){
            var row=Pool[weapon];
            return row[count==1?row.Length-1:0];
        }
        int Preview(int weapon,int segment,int count){
            var row=Pool[weapon];
            if(segment==count-1)return row[row.Length-1];
            // 长连招中同武器重复占用中间段时轮换，始终把收尾留给末段。
            if(weapon!=8)return row[1-middle[weapon]%2];
            bool first=middle[weapon]%2==0;
            return first==(count==9)?17:19;
        }
        // 只提示预读哪条分镜。转火或援护改变目标后，仍以实际出招为准。
        internal int Following(int previous,int weapon,int next,int count,bool chain,bool finale){
            if(!chain)return 9;
            return Preview(weapon,next,count);
        }
        internal int Pick(int weapon,int segment,int count){
            if(segment==0){
                Array.Clear(middle,0,middle.Length);
                return Opening(weapon,count);
            }
            int clip=Preview(weapon,segment,count);
            if(segment<count-1){
                middle[weapon]++;
            }
            return clip;
        }

        // 旧编号只负责武器池的起手、中途和收尾选择。素材按形态及独立的动作段查找。
        internal static string OfficialKey(int clip,bool open,bool finale){
            string id=clip switch {
                0=>"2-3",13=>"2-1",40=>"2-2",
                1=>"5-3",42=>"5-1",34=>"5-2",
                2=>"1-3",30=>"1-1",26=>"1-2",
                3=>"4-2",15=>"4-1",32=>"4-3",
                4=>"7-3",22=>"7-1",41=>"7-2",
                5=>"8-1",28=>"8-2",33=>"8-3",
                6=>"6-1",20=>"6-2",36=>"6-3",
                7=>"9-2",23=>"9-1",29=>"9-3",
                27 or 17=>"3-1",19=>finale?"3-3":"3-2",37=>finale?"10-1":"3-3",
                _=>throw new ArgumentOutOfRangeException(nameof(clip))
            };
            return (open?"1348-S":"1347-S")+id;
        }
        // 负值为画面左侧。actorSide 是工程中使用的角色槽，越靶分镜的第一帧可能在相反一侧。
        internal static int Side(float distance,int fallback)=>Math.Abs(distance)<.001f?fallback:distance<0?-1:1;
        internal static int Entry(int current,bool sameTarget,bool crossed)=>sameTarget&&!crossed?-current:current;
        internal static bool Flip(int source,int entry)=>source!=entry;
        internal static bool BodyFlip(int side,bool localRightInView)=>(side>0)==localRightInView;
        internal static int StartFrame(int clip)=>clip==12?124:clip==11?36:0;
        internal const int LoopFrames=109;
    }
}
