using System;

namespace RienPartner
{
    // 武器和伤害骰已经由 Rules 抽好。分镜只读取段位，两个面具形态共用编号和音轨。
    internal sealed class RienMoves
    {
        // 每行依次为起手、中途、收尾。镰刀的两个中途动作是回环和盘镰接下劈。
        static readonly int[][] Pool={
            new[]{0,13,40},new[]{1,42,34},new[]{2,30,26},new[]{3,15,32},
            new[]{4,22,41},new[]{5,28,33},new[]{6,20,36},new[]{7,23,29},
            new[]{27,17,19,37}
        };
        readonly int[] middle=new int[9];
        bool spinNext;
        internal static int Source(int clip)=>clip switch {40=>0,41=>4,42=>1,43=>18,_=>clip};
        internal static int AudioId(int clip)=>clip is 19 or 43?886245:886201+clip;
        // 判定期间可以提前读取确定的起手，不推进中间段的轮换。
        internal static int Opening(int weapon,int count){
            var row=Pool[weapon];
            return row[count==1?row.Length-1:0];
        }
        internal int Pick(int weapon,int segment,int count){
            if(segment==0){
                Array.Clear(middle,0,middle.Length);
                return Opening(weapon,count);
            }
            var row=Pool[weapon];
            if(segment==count-1)return row[row.Length-1];
            // 长连招中同武器重复占用中间段时轮换，始终把收尾留给末段。
            if(weapon!=8)return row[1-middle[weapon]++%2];
            // 同一招两次抽到中途镰刀就顺接。只有一个中间段的技能也能轮到盘镰。
            if(middle[weapon]++==0&&count>3)spinNext=false;
            int clip=spinNext?19:17;
            spinNext=!spinNext;
            return clip;
        }

        // 连段已有连斩就直接接断空。单独抽到末段镰刀时保留前导，补刀只在盘镰内部播放。
        static readonly int[] Reap={17},Spin={19},Finale={17,19};
        internal static int[] LeadIn(int clip,int previous,bool finale){
            if(clip!=37||previous==19)return Array.Empty<int>();
            if(previous==17)return finale?Spin:Array.Empty<int>();
            return finale?Finale:Reap;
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
