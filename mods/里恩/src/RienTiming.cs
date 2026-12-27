using System;

namespace RienPartner
{
    // 帧号从 0 开始。原工程 contacts 是闪光起点，下面按靶身的亮度峰和二次出刃校正。
    internal static class RienTiming
    {
        static readonly int[][] Peaks={
            new[]{13},new[]{16},new[]{15},new[]{12,18,33},new[]{13},new[]{33},new[]{14},new[]{11,19},new[]{26},
            Array.Empty<int>(),Array.Empty<int>(),Array.Empty<int>(),Array.Empty<int>(),
            new[]{4},new[]{10},new[]{12,17,21},new[]{17},new[]{9,18},new[]{12},new[]{11,15,18},
            new[]{11,29},new[]{15},new[]{12},new[]{7,18},new[]{19},new[]{7},new[]{11},new[]{13,16},
            new[]{22},new[]{7,35},new[]{16},new[]{7,19},new[]{11,26},new[]{18,34},new[]{14},new[]{3},
            new[]{12},new[]{21},new[]{4},new[]{10,22},new[]{13},new[]{13},new[]{16},new[]{12}
        };
        internal static int[] Beats(int index)=>Peaks[index];
        internal static int MissBeat(int id)=>id==15?1:Peaks[id].Length;
        internal static int LanceRings(int id)=>id==6?1:id is 20 or 36?2:0;
        // 枪身出现后才起风，双刺收枪期间完全熄灭。进度跟随人物时钟，穿身停顿也保持贴枪。
        internal static (float flow,float alpha) LanceWind(int id,float t){
            bool first=id==20&&t<20;
            float start=id==20?(first?8:25):id==36?10:9;
            float peak=Peaks[id][id==20&&!first?1:0];
            float end=first?16:peak+8;
            if(t<start||t>=end)return (0,0);
            float alpha=Ease((t-start+1)/(peak-start+1))*(1-Ease((t-peak-1)/(end-peak-1)));
            return (Ease((t-start)/(end-start)),alpha);
        }
        // 本地原片 3224–3229 单刺一圈，796、835 和 2555 帧前大后小。压身切图高约 350。
        internal static (float x,float radius,float light) LanceRing(int id,int i,float flow,float alpha){
            float open=Ease((alpha-.08f*i)/.9f);
            float x=(id==6?284:214)+flow*194+i*162;
            float radius=(id==6?368:i==0?330:209)*(.21f+.79f*Math.Max(open,flow));
            return (x,radius,alpha*(i==0?1:.84f));
        }
        internal static bool Through(int id)=>id is 3 or 24 or 32 or 34 or 36;
        // 戴面具断空 37 滑步后的脚点，距靶心 365 个工程像素。
        internal const float ThroughReach=365;
        internal static bool SpaceCut(int id)=>id is 8 or 37;
        internal const float CutAngle=34.8f;
        internal const float AttackRate=40f;
        internal const int WindupFrames=8;
        internal static int Blink(int id)=>Peaks[id][0]-4;
        // 光瓣与收腕、后撤共用同一个八帧区间。连刺的短点刺间不重复蓄力。
        internal static int WindupEnd(int id,float t)=>id switch {
            1 or 42=>12,3=>t<18?9:29,6 or 15 or 36=>8,20=>t<11?8:25,
            24=>16,32=>t<11?8:22,34=>11,8 or 37=>Blink(id),_=>-1
        };
        internal static bool SingleThrust(int id,int hit)=>Pierce(id)&&id!=15&&
            (id!=3&&id!=32||hit==Peaks[id].Length-1);
        internal const float StopFrames=.2f*AttackRate,Opening=.3f*AttackRate,Hold=.3f*AttackRate,Closing=.6f*AttackRate;
        // 从停顿结束、再次前冲的瞬间计时。刀光、错位和余墨同帧结束。
        internal static float Remaining(float age)=>1-Ease((age-Opening-Hold)/Closing);
        internal static float Separation(float age)=>Ease(age/Opening)*Remaining(age);
        // 官方斜光落刃后一帧展开，错位同拍。S3 的收势只有一秒，尾段须在交还角色前归零。
        internal static float CutClock(float age,float available){
            float t=age-1,close=Opening+Hold;
            if(t<=close)return t;
            float span=Math.Max(1,Math.Min(Closing,available-1-close));
            return close+(t-close)*Closing/span;
        }
        internal const float SwitchFrame=6f;
        internal static float SwitchAlpha(float t)=>t<SwitchFrame?
            1-.82f*Ease((t-1)/(SwitchFrame-1)):.18f+.82f*Ease((t-SwitchFrame)/3.5f);
        internal static float SwitchInk(float t)=>.76f+.10f*Ease(t/SwitchFrame)-.42f*Ease((t-SwitchFrame)/4);
        // 刀口两边反向滑开，左右出刀只镜像沿刃方向。间隙留给原有的银白刃光。
        internal const float CutSlide=.46f;
        internal static (float slide,float gap) CutShift(int attackSide,int bank,float amount)
            =>((attackSide>0?1:-1)*bank*CutSlide*amount,bank*.065f*amount);
        internal static float InkTime(float sample,int hit)=>sample<=hit?sample:hit+(sample-hit)*.5f;

        // 只在命中穿身时增加局部停顿。场景、UI、其余角色和战斗时钟继续走。
        internal sealed class Crossing
        {
            internal readonly float PauseAt,Resume,End;
            readonly float thrustLead;
            Crossing(int id,float pauseAt,int count){
                PauseAt=pauseAt;Resume=pauseAt+StopFrames;
                End=SpaceCut(id)?Resume+Opening+Hold+Closing:count+StopFrames;
                // 双刺的第二段原片以 17/9 倍速播放。五种穿刺在停身时都前放约一帧半原片。
                thrustLead=Through(id)?(id==32?1.5f*9/17:1.5f):0;
            }
            internal static bool Crosses(int id,int[][] path,float x)=>Travel(id)&&
                Position(id,path,x,0)*Position(id,path,x,Frames(id,path.Length)-1)<0;
            internal static Crossing Find(int id,int[][] path,float x){
                if(!Crosses(id,path,x))return null;
                int count=Frames(id,path.Length);
                if(SpaceCut(id))return new Crossing(id,Blink(id),count);
                float lo=0,hi=count-1;
                float start=Position(id,path,x,lo);
                // 从实际的平滑轨迹求过靶时刻，含横扫派生位移和重排过的连刺。
                for(int n=0;n<22;n++){
                    float t=(lo+hi)*.5f;
                    if(start*Position(id,path,x,t)>0)lo=t;else hi=t;
                }
                return new Crossing(id,(lo+hi)*.5f,count);
            }
            internal float Frame(float elapsed)=>elapsed<PauseAt?elapsed:elapsed<Resume?PauseAt:elapsed-StopFrames;
            // 只让特效先走。起步后的四帧逐渐追平时间，分镜顺播，伤害与声音沿用人物时钟。
            internal float EffectTime(float elapsed,float sample){
                if(thrustLead==0||elapsed<=PauseAt)return sample;
                float lead=elapsed<Resume?(elapsed-PauseAt)/StopFrames:1-Ease((elapsed-Resume)/4);
                return sample+thrustLead*lead;
            }
            // 工程像素。锋线和墨迹一同沿出手方向前送，末端不往靶心倒滑。
            internal float EffectAdvance(float elapsed){
                if(thrustLead==0||elapsed<=PauseAt)return 0;
                float t=Math.Min(1,(elapsed-PauseAt)/StopFrames);
                return 26*t+10*Ease((elapsed-Resume)/4);
            }
            internal float When(float frame)=>frame<=PauseAt?frame:frame+StopFrames;
        }
        internal static int Frames(int id,int count)=>id switch {3=>count+9,15=>count+7,20=>43,32=>42,36=>count+2,_=>count};
        internal static float Speed(int id,bool finale=false)=>id switch {9=>finale?60f:30f,12=>39f,10 or 11=>30f,_=>AttackRate};
        internal static bool Fast(int id)=>Pierce(id)||id is 2 or 5 or 7 or 16 or 17 or 19 or 21 or 23 or 27 or 29 or 39;
        internal static int Placement(int id)=>id is 2 or 13 or 22 or 35?8:0;
        // 盘镰原片 32 帧。补斩的第 0 帧紧接其后，两段共用一个播放队列。
        internal const float SpinEnd=32f/30f;
        internal static float AudioTime(int id,float cursor,float sourceFrame)=>
            id==43?SpinEnd+cursor/AttackRate:id is 37 or 40 or 41 or 42?cursor/AttackRate:sourceFrame/30f;
        internal static int LinkFrames(int id,float distance){
            int baseFrames=Placement(id);
            if(distance<=2)return baseFrames;
            return Math.Max(baseFrames,Math.Min(9,3+(int)Math.Ceiling(distance/36f)));
        }
        // 提速只作用于出招。一次渲染若跨过两种速度的边界，剩余时间按新速度推进。
        internal static float Advance(int id,float cursor,float dt,Crossing crossing,bool finale=false){
            float ticks=dt*Speed(id,finale);
            // Furioso 回环、盘镰用 40 帧。下劈打完再把最后 12 帧定姿压进 7 帧，跨界只加速余量。
            if(finale){
                if(id is 17 or 19)return cursor+ticks;
                if(id==43)return cursor+ticks+Math.Max(0,ticks-Math.Max(0,19-cursor))*(12f/7f-1);
            }
            if(!Fast(id))return cursor+ticks;
            const float rate=1.25f;
            float next=cursor+ticks*rate;
            void Normal(float start,float finish){
                float from=Math.Max(cursor,start);
                if(from>=finish||next<=from)return;
                next-=(rate-1)*Math.Min((next-from)/rate,finish-from);
            }
            if(cursor<0)Normal(-Placement(id),0);
            if(Pierce(id)){
                int a=WindupEnd(id,0),b=WindupEnd(id,100);
                Normal(a-WindupFrames,a);
                if(b!=a)Normal(b-WindupFrames,b);
            }
            if(crossing!=null)Normal(crossing.PauseAt,crossing.Resume);
            return next;
        }
        // 停身按实耗时间结束。单次长帧只允许带走 50ms 的复动，避免从靶心跳到落点。
        internal static float RenderStep(int id,float cursor,float dt,Crossing crossing,float end,bool cutPlaying,bool finale=false){
            bool paused=crossing!=null&&cursor>=crossing.PauseAt&&cursor<crossing.Resume;
            if(!cutPlaying&&!paused)dt=Math.Min(dt,.05f);
            if(paused&&Through(id))dt=Math.Min(dt,(crossing.Resume-cursor)/AttackRate+.05f);
            float next=Advance(id,cursor,Math.Max(0,dt),crossing,finale);
            return Through(id)&&cursor<end-1&&next>=end?end-1:next;
        }
        // 盘镰补刀接断空时，把短距离收脚并入举镰，人物与贴身墨迹沿同一条轨迹渐进。
        internal static float EntryOffset(float offset,float cursor,int frames)=>
            frames>0?offset*(1-Ease(cursor/frames)):0;
        // 仅在整招结束时使用，余墨前半留姿，后半随墨退场。
        internal static float SettleAlpha(float progress)=>1-Ease(2*progress-1);
        // 演出帧与原片帧分开。连刺按出力点对齐原图及音轨，压短长枪中间的收枪等待。
        internal static float SourceTime(int id,float t){
            float Map(float a,float b,float c,float d)=>c+(d-c)*(t-a)/(b-a);
            return id switch {
                3=>t<12?Map(0,12,0,17):t<18?Map(12,18,17,19):t<22?Map(18,22,19,22):
                    t<29?22:t<33?Map(29,33,22,24):t-9,
                15=>Math.Max(0,t-7),
                20=>t<14?Math.Max(0,t-9):t<25?Map(14,25,5,38):t<29?Map(25,29,38,43):t+14,
                32=>t<11?Map(0,11,0,17):t<22?Map(11,22,17,28):t<26?Map(22,26,28,32):
                    t<35?Map(26,35,32,49):Map(35,42,49,62),
                36=>Math.Max(0,t-2),
                _=>t
            };
        }
        internal static bool Pierce(int id)=>id is 1 or 3 or 6 or 15 or 20 or 24 or 32 or 34 or 36 or 42;
        internal static bool Travel(int id)=>Pierce(id)||id is 8 or 14 or 26 or 30 or 31 or 33 or 35 or 37 or 38 or 40 or 41;
        // 穿身保持惯性。大剑越身回劈有第二次独立举剑，随第 20 帧新姿势换向。
        internal static int AttackSide(int id,int entry,int actual,int frame)=>
            id==33&&frame>=20?-entry:Travel(id)?entry:actual;
        internal static int Slash(int id)=>id switch {26=>11,30=>16,31=>7,33=>34,43=>12,_=>-1};
        // 距离按 800×480 工程坐标给出。穿身和拼点不加长柄推距，避免改变越靶时机。
        internal static int Push(int id)=>id switch {
            7=>65,23=>92,29=>84,17 or 18 or 19 or 43=>42,21 or 27 or 39=>33,_=>0
        };
        internal static float Lift(int id)=>id switch {13=>.235f,22=>.28f,15=>.71f,_=>0};
        // 原片 2785 已挑到剑尖，三次出锋共用一个悬空段，2802 落地。
        internal static float UpperLift(float frame){
            int first=Peaks[15][0],last=Peaks[15][2];
            float rise=Ease((frame-first+2)/2);
            float hold=.63f+(Lift(15)-.63f)*Ease((frame-first)/5);
            return rise*hold*(1-Ease((frame-last-3)/5));
        }
        // 3 的原片只有连刺残像。借用同态 32 的回腕斜架，身体和眼部一起切换。
        internal static int PoseClip(int id,int f)=>id==3&&f>=21&&f<29?32:id;
        // 刺穿后继续用原方向的出剑图。24、32 旧素材已烘入翻面，不能直接取它们的末帧。
        internal static int Pose(int id,int f)=>id switch {
            1 or 42=>f<4?0:f<13?6:f<30?13:30,
            3=>f<9?0:f<15?12:f<19?15:f<21?27:f<29?28:27,
            // 单刺在命中前伸直手臂，让枪尖实际抵靶。
            6=>f<9?1:f<12?7:23,
            // 长柄保留真正发力的举落。跳过一两帧的空手、重复高举和收招前的待机闪回。
            7=>f<2?0:f<6?2:f<18?6:18,
            8=>f<Blink(id)?2:22,
            14 when f<9=>f<2?0:1,
            15=>Math.Max(0,f-7),
            17=>f<7?0:f<13?7:f<17?13:17,
            18=>f<5?0:f<16?5:16,
            43=>f<5?0:5,
            19=>f<10?0:f<14?10:f<18?12:f<24?17:24,
            20=>f<8?30:f<9?36:f<10?0:f<16?1:f<17?25:f<25?30:f<26?36:38,
            21=>f<3?0:f<6?3:f<11?6:f<14?12:f<22?14:22,
            24=>f<16?0:14,
            27=>f<3?0:f<8?3:f<11?9:f<15?11:15,
            // 直接拉开鞭链，顺势举至头顶后回抽，避开两次反向折腕。
            29=>f<3?0:f<13?5:f<31?20:31,
            30 when f==15=>16,
            32=>f<9?9:f<14?12:f<22?28:31,
            34=>f<12?6:13,
            36=>f<10?2:9,
            37=>f<Blink(id)?0:17,
            38=>f<3?0:f<6?4:6,
            39=>f<4?0:f<9?4:f<13?9:f<21?13:21,
            _=>f
        };
        internal static bool Sweep(int id)=>id is 0 or 4 or 40 or 41;
        // 只叠加原地横挥与穿身之间的位移差。回斩原片的弧光以第 16 帧的收剑位置为中心。
        internal static float ArcOffset(int id,float t,float drawX,int[][] path,float x){
            if(id is 40 or 41)return drawX-Position(RienMoves.Source(id),path,x,t);
            if(id==30&&t>=14&&t<19)return drawX-(path[16][0]-x)*(1-Ease((t-17)/2))
                -(path[19][0]-x)*Ease((t-17)/2);
            return 0;
        }
        internal static float Ease(float t){
            t=Math.Max(0,Math.Min(1,t));
            return t*t*(3-2*t);
        }
        // 连续采样，只修正水平平移。换姿、出刃、音效和收势帧保持原片节奏。
        internal static float Position(int id,int[][] path,float x,float t){
            if(SpaceCut(id)){
                // 不插值经过靶心。瞬移落在收势位置前约四分之一个身高，停住后顺势滑完。
                int blink=Blink(id),hit=Peaks[id][0];
                if(t<blink)return path[0][0]-x;
                float remaining=1-Ease((t-blink)/(hit-blink));
                return path[hit][0]-x-42*remaining;
            }
            float baseTime=id==15?SourceTime(id,t):t;
            int k=Math.Min((int)baseTime,path.Length-1);
            float start=path[k][0]-x;
            float source=start+(path[Math.Min(k+1,path.Length-1)][0]-x-start)*(baseTime-k);
            float Slide(int a,int b)=>path[a][0]-x+(path[b][0]-path[a][0])*Ease((t-a)/(b-a));
            float Jab(float peak,float reach)=>reach*(Ease((t-peak+4)/4)-Ease((t-peak-1)/6));
            float Dash(float startX,float endX,float from,float span)=>startX+(endX-startX)*Ease((t-from)/span);
            float Pass(float startX,float from,float span)=>Dash(startX,-ThroughReach,from,span);
            // 这些刺击原片从正坐标起手。先远离靶心，渲染时随起手侧统一镜像。
            float Pull(float from,float to)=>Dash(from,to,WindupEnd(id,t)-WindupFrames,WindupFrames);
            return id switch {
                1=>t<12?Pull(244,265):t<16?Dash(265,path[16][0]-x-32,12,4):source-Jab(16,32),
                // 锥 42 沿用平刺原画，以深踏步和停身区分短刺 1 与穿身 34。
                42=>t<12?Pull(244,277):t<16?Dash(277,164,12,4):Dash(164,184,22,8),
                // 两次短刺后定住三帧，回腕退步，再以单剑穿身。
                3=>t<9?Pull(251,270):t<12?Dash(270,190,9,3):t<15?Dash(190,221,12,3):
                    t<18?Dash(221,170,15,3):t<29?Pull(170,238):Pass(238,29,10),
                6=>t<8?Pull(405,426):t<14?Dash(426,path[14][0]-x-34,8,6):source-Jab(14,34),
                14 when t<=6=>Slide(0,6),
                // 原片的空中靶比地面靶靠近里恩 64 像素。与 bake.mjs 的 upper 对齐。
                15=>(t<8?Pull(path[0][0]-x,256):t<12?Dash(256,path[5][0]-x,8,4):source)-64,
                20=>t<8?Pull(374,396):t<11?Dash(396,328,8,3):t<25?Pull(328,399):
                    t<29?Dash(399,321,25,4):Dash(321,374,31,6),
                24=>t<16?Pull(path[0][0]-x,273):Pass(273,16,13),
                // 第 14 帧亮弧，15 帧挥出，16 帧命中，穿过后收住。音轨沿用原片。
                30 when t>=13&&t<=16=>Dash(path[13][0]-x,6,13,3),
                30 when t>=16&&t<=19=>Dash(6,path[19][0]-x,16,3),
                32=>t<8?Pull(183,203):t<11?Dash(203,138,8,3):t<22?Pull(138,206):Pass(206,22,10),
                33 when t>=17&&t<=24=>Slide(17,24),
                // 最后两个采样点都要到位，20 FPS 跳过末帧时也能保留相同收势。
                34=>t<11?Pull(268,291):Pass(291,11,9),
                35 when t<=3=>Slide(0,3),
                36=>t<8?Pull(387,412):Pass(412,8,11),
                38 when t<=4=>Slide(0,4),
                // 横扫掠过目标，保持来向收势。原地横扫仍独立保留。
                40 when t>=10=>path[10][0]-x+(181-(path[10][0]-x))*Ease((t-10)/7)-12*Ease((t-17)/5),
                41 when t>=10=>path[10][0]-x+(224-(path[10][0]-x))*Ease((t-10)/8)-14*Ease((t-18)/6),
                _=>source
            };
        }
    }
}
