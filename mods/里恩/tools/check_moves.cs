using System;
using System.Collections.Generic;

namespace RienPartner
{
    // 由 verify_partner 单独编译，不随模组加载。
    public static class MoveChecks
    {
        static void Require(bool ok,string reason){
            if(!ok)throw new InvalidOperationException(reason);
        }
        public static int Source(int id)=>RienMoves.Source(id);
        public static string[] AttackVoice(int id,bool unmasked)=>Announcements.Attack(id,unmasked);
        public static void CheckTrack(int id,int[][] path,float x){
            int duration=RienTiming.Frames(id,path.Length);
            int last=-1;
            foreach(int f in RienTiming.Beats(id)){
                Require(f>last&&f<duration-2,"打点越界 "+id);
                last=f;
            }
            if(last<0)return;
            Require(RienTiming.MissBeat(id)==(id==15?1:RienTiming.Beats(id).Length),"落空提示时点 "+id);
            Require(RienTiming.LanceRings(id)==(id==6?1:id is 20 or 36?2:0),"长枪环数 "+id);
            if(RienTiming.LanceRings(id)>0){
                foreach(int hit in RienTiming.Beats(id)){
                    var wind=RienTiming.LanceWind(id,hit);
                    Require(wind.alpha==1,"贯刺时气层未到峰值 "+id);
                    var main=RienTiming.LanceRing(id,0,wind.flow,wind.alpha);
                    Require(main.radius>=320&&main.x>0&&main.x<506,"长枪主环未展开 "+id);
                    if(id!=6){
                        var tail=RienTiming.LanceRing(id,1,wind.flow,wind.alpha);
                        Require(tail.radius<main.radius&&tail.x>main.x&&tail.x<506,"副环顺序 "+id);
                    }
                    Require(RienTiming.Pose(id,hit)==(id==6?23:id==36?9:hit==11?1:38),"命中时未伸枪 "+id);
                }
                int windows=0;
                float previous=-1;
                for(float t=0;t<duration;t+=.25f){
                    var (flow,alpha)=RienTiming.LanceWind(id,t);
                    if(alpha<=0){previous=-1;continue;}
                    if(previous<0)windows++;
                    Require(flow>=previous&&flow<=1&&alpha<=1,"气环中途回滑 "+id);
                    previous=flow;
                    int pose=RienTiming.Pose(id,(int)t);
                    Require(id==6?pose is 7 or 23:id==20?pose is 0 or 1 or 36 or 38:pose==9,"收枪时仍有气环 "+id);
                }
                Require(windows==RienTiming.Beats(id).Length,"气环次数 "+id);
            }
            float stamp=id==43?32f/30f+.5f:id>=40||id==37?.5f:.3f;
            Require(Math.Abs(RienTiming.AudioTime(id,20,9)-stamp)<.0001f,"音轨时钟 "+id);
            int ready=RienTiming.Placement(id);
            Require(ready==(id is 2 or 13 or 22 or 35?8:0),"落位范围 "+id);
            if(ready>0)Require(Math.Abs(RienTiming.Advance(id,-ready,.2f,null))<.001f,"落位时长 "+id);
            bool fast=id is 1 or 2 or 3 or 5 or 6 or 7 or 15 or 16 or 17 or 19 or 20 or 21 or 23 or 24 or 27 or 29 or 32 or 34 or 36 or 39 or 42;
            Require(Math.Abs(RienTiming.Advance(id,50,.02f,null)-50-(fast?1f:.8f))<.001f,"出招速度 "+id);
            if(id==2)Require(Math.Abs(RienTiming.Advance(id,-1,.045f,null)-1)<.001f,"落位转出刃 "+id);
            float max=0,origin=RienTiming.Position(id,path,x,0),p=origin;
            float prev=-1;
            for(int step=0;step<duration*4;step++){
                float t=step*.25f;
                float src=RienTiming.SourceTime(id,t);
                Require(src>=prev&&src<path.Length,"特效时间倒退或越界 "+id);
                prev=src;
            }
            for(int f=0;f<duration;f++){
                int pose=RienTiming.Pose(id,f);
                Require(pose>=0&&pose<path.Length&&path[pose].Length>=2,"基准姿势 "+id);
                float v=RienTiming.Position(id,path,x,f);
                if(RienTiming.Through(id)&&v<0)
                    Require(pose==RienTiming.Pose(id,duration-1),"穿身后换姿 "+id);
                if(!RienTiming.SpaceCut(id)||f!=RienTiming.Blink(id))max=Math.Max(max,Math.Abs(v-p));
                p=v;
            }
            if(RienTiming.Travel(id))Require(max<110,"位移跳变 "+id+" "+max);
            if(RienTiming.Through(id)||id==37)
                Require(Math.Abs(Math.Abs(p)-RienTiming.ThroughReach)<.01f,"落点与戴面具断空不一致 "+id);
            if(RienTiming.Pierce(id)){
                Require((RienTiming.Lift(id)>0)==(id==15),"只有刺剑仰身挑刺可挑起目标 "+id);
                if(id==15){
                    int miss=RienTiming.Beats(id)[RienTiming.MissBeat(id)-1];
                    Require(RienTiming.UpperLift(miss)>=.6f,"闪避挑刺的 MISS 必须在空中");
                    foreach(int hit in RienTiming.Beats(id)){
                        float gap=RienTiming.Position(id,path,x,hit);
                        Require(gap>=85&&gap<=100&&RienTiming.UpperLift(hit)>=.6f,"挑刺距离或空中打点 "+hit);
                    }
                    Require(RienTiming.UpperLift(10)==0&&RienTiming.UpperLift(29)==0,"挑刺起落时机");
                    for(float t=12;t<=24;t+=.25f)
                        Require(RienTiming.UpperLift(t)>=.6f&&RienTiming.UpperLift(t)<=.72f,"挑刺中途落地 "+t);
                }
                if(id==42)Require(Source(id)==1&&p>0&&RienTiming.Position(id,path,x,last)<RienTiming.Position(1,path,x,last),
                    "锥踏步平刺应比短刺更近且不穿身");
                Require(RienTiming.WindupFrames/RienTiming.Speed(id)==.2f,"蓄力时长 "+id);
                int windows=0;
                for(int f=0;f<duration;f++){
                    int top=RienTiming.WindupEnd(id,f);
                    if(f!=top-RienTiming.WindupFrames)continue;
                    windows++;
                    Require(Math.Abs(RienTiming.Advance(id,f,.2f,null)-top)<.001f,"提速后蓄力 "+id);
                    for(int j=f;j<top;j++){
                        Require(RienTiming.WindupEnd(id,j)==top,"聚光中断 "+id);
                        Require(RienTiming.Position(id,path,x,j+1)>RienTiming.Position(id,path,x,j),"后撤中途停步 "+id);
                    }
                }
                Require(windows==(id is 3 or 20 or 32?2:1),"蓄力次数 "+id);
                int first=RienTiming.Beats(id)[0];
                float far=origin;
                for(int f=1;f<first;f++)far=Math.Max(far,RienTiming.Position(id,path,x,f));
                Require(far>origin+14&&RienTiming.Position(id,path,x,first)<far-20,"缺少后撤或前刺 "+id);
                if(id==3||id==32){
                    float thrust=RienTiming.Position(id,path,x,last-4);
                    float held=RienTiming.Position(id,path,x,last-15);
                    Require(held==RienTiming.Position(id,path,x,last-12)&&thrust>held+55,"连刺缺少保持或发力 "+id);
                    Require(RienTiming.PoseClip(id,last-6)==32&&RienTiming.Pose(id,last-6)==28,"连刺未收腕 "+id);
                }
            }
            bool crosses=id is 3 or 8 or 14 or 24 or 26 or 30 or 31 or 32 or 33 or 34 or 35 or 36 or 37 or 38 or 40 or 41;
            var travel=RienTiming.Crossing.Find(id,path,x);
            Require(crosses==(travel!=null),"穿身识别异常 "+id);
            if(crosses){
                foreach(int side in new[]{-1,1}){
                    Require(RienTiming.AttackSide(id,side,side,0)==side&&RienTiming.AttackSide(id,side,-side,19)==side,"穿身回头 "+id);
                    Require(RienTiming.AttackSide(id,side,-side,last)==(id==33?-side:side),"末刀朝向 "+id);
                    if(id==33)Require(RienTiming.AttackSide(id,side,side,20)==-side&&
                        string.Join(",",RienTiming.Beats(id))=="18,34","回劈必须从举剑开始换向");
                    Require(RienMoves.Entry(-side,true,true)==-side,"下一把未按落点转向 "+id);
                }
                if(id==30){
                    Require(RienTiming.Pose(id,15)==16&&travel.PauseAt>last&&travel.PauseAt<last+1,"回斩必须先出剑再越身");
                    Require(RienTiming.Position(id,path,x,15)*origin>0,"回斩过早越身");
                }
                if(id is 40 or 41){
                    for(float t=10;t<duration;t+=.25f){
                        float foot=RienTiming.Position(id,path,x,t);
                        float delta=RienTiming.ArcOffset(id,t,foot,path,x);
                        Require(Math.Abs(RienTiming.Position(Source(id),path,x,t)+delta-foot)<.002f,"主弧未随横扫移动");
                    }
                }
                float fps=RienTiming.Speed(id);
                Require(Math.Abs(RienTiming.Advance(id,travel.PauseAt,.2f,travel)-travel.Resume)<.001f,"提速后停顿 "+id);
                if(fast)Require(Math.Abs(RienTiming.Advance(id,travel.PauseAt-1,.24f,travel)-travel.Resume-1)<.001f,"跨停顿边界 "+id);
                Require(origin*p<0&&Math.Abs((travel.Resume-travel.PauseAt)/fps-.2f)<.0001f,"穿身停顿 "+id);
                float At(float t)=>RienTiming.Position(id,path,x,travel.Frame(t));
                Require(At(travel.PauseAt-0.2f)*At(travel.Resume+0.2f)<0,"停顿后未穿身 "+id);
                float pauseX=RienTiming.SpaceCut(id)?p-42:0;
                for(int n=0;n<=32;n++)Require(Math.Abs(At(travel.PauseAt+n*.25f)-pauseX)<.002f,"停顿位置漂移 "+id);
                float Effect(float t)=>RienTiming.SourceTime(id,travel.EffectTime(t,travel.Frame(t)));
                if(RienTiming.Through(id)){
                    foreach(float t in new[]{travel.PauseAt,travel.Resume-.01f}){
                        float next=RienTiming.RenderStep(id,t,.45f,travel,travel.End,false);
                        Require(next>travel.Resume&&next<=travel.Resume+2.501f&&next<travel.End-1,
                            "长帧跳过穿身 "+id);
                    }
                    Require(last<=travel.PauseAt&&travel.EffectAdvance(last)==0,"命中前特效抢跑 "+id);
                    float before=Effect(travel.PauseAt),atResume=Effect(travel.Resume);
                    Require(Math.Abs(atResume-before-1.5f)<.002f,"过靶特效前放量 "+id);
                    Require(Math.Abs(travel.EffectAdvance(travel.Resume)-26)<.002f,"特效离身过远 "+id);
                    float catchUp=travel.Resume+4;
                    Require(travel.EffectTime(catchUp,travel.Frame(catchUp))==travel.Frame(catchUp)
                        &&Math.Abs(At(catchUp))>travel.EffectAdvance(catchUp),"复动未追上特效 "+id);
                    for(int n=0;n<48;n++){
                        float t=travel.PauseAt+n*.25f;
                        Require(Effect(t+.25f)>Effect(t),"过靶特效停帧或倒放 "+id);
                        Require(travel.EffectAdvance(t+.25f)>=travel.EffectAdvance(t),"过靶特效回缩 "+id);
                    }
                }else Require(travel.EffectAdvance(travel.Resume)==0&&
                    travel.EffectTime(travel.Resume,travel.PauseAt)==travel.PauseAt,"其他穿身被提前 "+id);
                foreach(int rate in new[]{20,30,60,120}){
                    int stops=0;
                    float t=-ready,landing=0,heldSeconds=0;
                    for(int n=0;t<travel.End&&n<rate*4;n++){
                        float next=RienTiming.RenderStep(id,t,1f/rate,travel,travel.End,RienTiming.SpaceCut(id)&&t>=travel.When(last));
                        Require(next>t,"分镜未推进 "+id);
                        // 卡肉边界可能落在两个采样之间，首尾两帧只计真正停住的时间。
                        float overlap=Math.Min(next,travel.Resume)-Math.Max(t,travel.PauseAt);
                        if(overlap>0)heldSeconds+=overlap/fps;
                        if(t>=travel.PauseAt&&t<travel.Resume){
                            stops++;
                            if(RienTiming.Through(id))
                                Require(Effect(next)>Effect(t)&&travel.EffectAdvance(next)>travel.EffectAdvance(t),
                                    "不同帧率的过靶墨光停住 "+id+" "+rate);
                        }
                        if(t>=0)landing=At(t);
                        t=next;
                    }
                    Require(t>=travel.End,"动作超时 "+id);
                    if(RienTiming.Through(id)){
                        Require(Math.Abs(landing+RienTiming.ThroughReach)<.01f,"低帧率穿身落点不足 "+id+" "+rate);
                        float miss=0;
                        while(miss<duration){
                            landing=RienTiming.Position(id,path,x,miss);
                            float next=RienTiming.RenderStep(id,miss,1f/rate,null,duration,false);
                            Require(next>miss,"落空后未推进 "+id);
                            miss=next;
                        }
                        Require(Math.Abs(landing+RienTiming.ThroughReach)<.01f,"落空后穿身落点不足 "+id+" "+rate);
                    }
                    Require(Math.Abs(heldSeconds-.2f)<.0001f&&Math.Abs(stops-rate*.2f)<=1,"不同帧率的停顿不一致 "+id+" "+rate);
                }
                if(RienTiming.SpaceCut(id)){
                    Require(At(travel.PauseAt-.001f)==origin&&pauseX>184&&At(travel.Resume+2)>pauseX,"瞬移落点或滑行错误 "+id);
                    Require(RienTiming.Pose(id,(int)travel.PauseAt)==RienTiming.Pose(id,last),"落地姿势 "+id);
                    Require(RienTiming.WindupEnd(id,0)==travel.PauseAt,"镰刀握柄预闪 "+id);
                    var peak=travel.When(last);
                    float held=At(peak);
                    Require(RienTiming.CutAngle==34.8f&&peak>travel.Resume&&held*origin<0,"空间斩方向或时机 "+id);
                    Require(Math.Abs((travel.End-travel.Resume)/fps-1.2f)<.0001f,"空间斩总时间 "+id);
                    float previous=0;
                    for(int i=0;i<=192;i++){
                        float age=i*.25f,amount=RienTiming.Separation(age);
                        float cursor=travel.Resume+age;
                        if(cursor>=peak)Require(Math.Abs(At(cursor)-held)<.001f,"合拢期间滑步 "+id);
                        if(age>0&&age<12)Require(amount>previous&&amount<1,"展开曲线 "+id);
                        if(age>=12&&age<=24)Require(amount==1,"未完整停留 0.3 秒 "+id);
                        if(age>24&&age<48)Require(amount>0&&amount<previous&&amount==RienTiming.Remaining(age),"复原曲线 "+id);
                        var top=RienTiming.CutShift(1,1,amount);
                        var bottom=RienTiming.CutShift(1,-1,amount);
                        var mirror=RienTiming.CutShift(-1,1,amount);
                        Require(top.slide==.46f*amount&&top.gap==.065f*amount&&bottom==(-top.slide,-top.gap)
                            &&mirror==(-top.slide,top.gap),"断空两侧偏移或反向出刀错误 "+id);
                        float ink=RienTiming.InkTime(travel.Frame(cursor),last);
                        Require(ink<path.Length&&(RienTiming.Remaining(age)>0)==(age<48),"墨水时序 "+id);
                        previous=amount;
                    }
                    Require(RienTiming.Separation(0)==0&&previous==0,"裂口未复位 "+id);
                    Console.WriteLine($"断空 {id}，第 {travel.PauseAt} 帧瞬移，身后停顿 0.2 秒，前滑 {held-pauseX}，0.3 秒展开、0.3 秒停留、0.6 秒复原。");
                }else Require(Math.Abs(travel.End-duration-8)<.0001f,"普通穿身意外延长 "+id);
            }
            if(id is 14 or 24 or 32 or 34 or 36 or 37)Console.WriteLine($"动作 {id} 最大帧间位移 {max:F1}");
        }
        static void CheckInkAndScythe(){
            const string ink=RienMoves.InkMix.File;
            const string official=RienMoves.InkMix.OfficialFile;
            var mix=new RienMoves.InkMix();
            float Play(int id,float now,string file=ink,float speed=1){
                mix.Begin(id);
                return mix.Gain(file,0,speed,now);
            }
            Require(Play(9,0)==.70f&&Play(42,.092f)==0,"锥换手重复墨声");
            Require(Play(9,.89f)==.225f&&Play(15,1.073f,official)==0,"刺剑换手过响");
            Require(Play(9,1.68f)==.15f&&Play(22,1.975f,official)==0,"锤子落位后重复墨声");
            Require(Play(9,4)==.70f&&Play(32,4.1f)==0&&mix.Gain(ink,.81f,1,4.8f)==1,"双刺第二次出刃被误删");
            Require(Play(9,5,"另一音效")==1&&Play(3,5.1f)==1,"不同换手音误删");
            Require(Play(9,5.5f)==.15f&&Play(41,5.6f,ink,1.2f)==1,"变速音误删");
            mix.Begin(9);
            Require(Play(6,6)==1,"无声换手吞起手");
            Play(9,7);mix.Begin(17);
            Require(Play(33,7.2f)==1,"跨段吞音");
            mix=new RienMoves.InkMix();
            Require(Play(15,7.3f)==1&&Play(15,7.4f)==1,"非换手起手被削弱");
            mix=new RienMoves.InkMix();
            Require(Play(9,0)==.70f&&Play(7,.183f,official)==0&&Play(23,.833f,official)==.62f&&
                Play(9,1.35f)==.15f,"连鞭与换手未按实际播放的墨声计数");
            Require(Play(7,1.53f,official)==0&&mix.Gain(official,1f/60,1,1.55f)==1,"非零秒墨声被误删");
            Require(Play(23,2,official)==.46f&&Math.Abs(Play(9,3.46f)-.425f)<.0001f&&
                Play(7,3.643f,official)==0&&Play(23,5.5f,official)==1,"连续墨声没有随间隔恢复");
            foreach(int id in new[]{17,19}){
                Require(RienTiming.Advance(id,0,.5f,null,true)==20&&RienTiming.Advance(id,0,.5f,null)==25,"回环盘镰速度");
            }
            Require(RienTiming.Advance(43,0,.3f,null,true)==12&&RienTiming.Advance(43,0,.475f,null,true)==19,"下劈打点前移");
            Require(Math.Abs(RienTiming.Advance(43,18,.2f,null,true)-31)<.001f&&
                Math.Abs(RienTiming.Advance(43,19,.175f,null,true)-31)<.001f&&
                RienTiming.Advance(43,19,.175f,null)==26,"补刀收势跨帧");
            foreach(int side in new[]{-1,1}){
                float v=side*41;
                Require(RienTiming.EntryOffset(v,0,5)==v&&RienTiming.EntryOffset(v,2.5f,5)==v/2&&
                    RienTiming.EntryOffset(v,5,5)==0&&RienTiming.EntryOffset(v,0,0)==0,"举镰落位");
            }
        }
        public static string Run(int[] owners,int[] menu){
            CheckInkAndScythe();
            foreach(var name in new[]{"神谕代行者","代行者","苦行者","传令员"})Require(Rules.IndexProfession(name),"食指职业 "+name);
            Require(!Rules.IndexProfession(null)&&!Rules.IndexProfession("其他代行者"),"食指职业误判");
            Require(Rules.HeartLayers(181,200)==(0,0)&&Rules.HeartLayers(180,200)==(1,0)
                &&Rules.HeartLayers(160,200)==(2,1)&&Rules.HeartLayers(101,200)==(4,2),"心的生命档位");
            Require(Rules.HeartLayers(100,200)==(5,2)&&Rules.HeartLayers(40,200)==(5,4)
                &&Rules.HeartLayers(1,200)==(5,4)&&Rules.HeartLayers(91,101)==(0,0)
                &&Rules.HeartLayers(90,101)==(1,0)&&Rules.HeartLayers(1,int.MaxValue)==(5,4),"心的上限与非整数档位");
            Require(Rules.StaffBonus(1)==25&&Rules.StaffBonus(10)==250&&Rules.StaffBonus(30)==250,"双蛇杖进攻");
            foreach(int id in new[]{886130,886131,886132})
                Require(Rules.Bonus(id,0,false,false,true)-Rules.Bonus(id,0,false,false,false)==30,"成瘾大招增伤 "+id);
            Require(Rules.ExtraSinking(false,true,true)==2&&Rules.ExtraSinking(true,true,true)==0&&
                Rules.ExtraSinking(false,false,true)==0&&Rules.ExtraSinking(false,true,false)==0,"成瘾额外沉沦仅限伙伴大招");
            Require(Rules.IndexBonus(true,0,0)==100&&Rules.IndexBonus(true,1,3)==135
                &&Rules.IndexBonus(true,9,80)==700&&Rules.IndexBonus(false,9,-20)==300
                &&Rules.IndexBonus(false,8,1)==0,"指令对象、加护和理智差");
            var seen=new HashSet<int>();
            var tracks=new HashSet<int>();
            int draws=0;
            var moves=new RienMoves();
            for(int w=0;w<9;w++){
                int expected=w switch {4 or 5=>33,1 or 3 or 7 or 8=>54,_=>75};
                Require(Rules.CheckValue(w,75,33,54)==expected&&Rules.CheckValue(w,25,33,54)==25,"武器检定类型 "+w);
                Require(Rules.CheckName(w).EndsWith(expected==33?" · 力量＋斗殴":expected==54?" · 敏捷＋斗殴":" · 斗殴"),"武器骰显示 "+w);
                Require(Rules.AnyWeapon((w+.5)/9)==w&&Rules.AnyWeapon(1)==8,"闪避反击抽取 "+w);
                Require(Rules.CounterWeapon(511^(1<<w),.88)==w,"技艺优先补缺 "+w);
                Require(Rules.Draw(886130,0,.01,8)==Rules.Scythe,"末段镰刀");
                int count=w==8?4:3;
                var row=new List<int>();
                for(int i=0;i<count;i++){
                    int id=moves.Pick(w,i,count);
                    Require(owners[Source(id)]==w&&seen.Add(id),"武器错配或动作重复 "+id);
                    // 旧工程菜单仍按 17、19 排列。普通招式首次中途镰刀播放 19（官方第二段）。
                    int slot=tracks.Count+(w==8?(i==1?1:i==2?-1:0):0);
                    Require(menu[slot]==RienMoves.AudioId(id)&&tracks.Add(RienMoves.AudioId(id)),"编辑器音轨编号不一致 "+id);
                    row.Add(id);
                }
                Require(moves.Pick(w,0,1)==row[count-1]&&RienMoves.Opening(w,1)==row[count-1],"单段反击收尾 "+w);
                for(int n=2;n<=9;n++){
                    int prev=-1;
                    for(int i=0;i<n;i++){
                        int hint=i==0?-1:moves.Following(prev,w,i,n,true,n==9);
                        if(i>0){
                            Require(moves.Following(prev,w,i,n,false,n==9)==9,"换手未预读 "+w);
                            Require(hint==moves.Following(prev,w,i,n,true,n==9),"预读推进轮换 "+w);
                        }
                        int id=moves.Pick(w,i,n);
                        if(i>0)Require(hint==id,"预读与出招不同 "+id);
                        Require(row.Contains(id)&&id!=prev,"抽到旧版或连发重复动作 "+id);
                        if(i==0)Require(id==row[0]&&RienMoves.Opening(w,n)==id,"起手错配");
                        Require((id==row[count-1])==(i==n-1),"末段错配");
                        Require(RienTiming.SpaceCut(id)==(w==8&&i==n-1),"断空资格");
                        prev=id;draws++;
                    }
                }
            }
            Require(seen.Count==28&&tracks.Count==28,"分镜数");
            Require(RienMoves.AudioId(19)==886245&&RienMoves.AudioId(43)==886245&&Source(43)==18,"盘镰补刀");
            Require(RienMoves.AudioId(37)==886238,"断空声音");
            foreach(int w in new[]{0,2,6,8}){
                for(int n=2;n<=9;n++){
                    var mixed=new RienMoves();
                    for(int i=0;i<n;i++){
                        int weapon=i==n-1?8:(w+i)%9;
                        int id=mixed.Pick(weapon,i,n);
                        Require(owners[Source(id)]==weapon&&seen.Contains(id),"异武器串招");
                        Require((i==n-1)==(id==37),"大招固定断空");
                        draws++;
                    }
                }
            }
            Require(RienMoves.OfficialKey(37,true,true)=="1348-S10-1"&&RienMoves.OfficialKey(37,false,false)=="1347-S3-3","镰刀收势");
            Require(RienMoves.OfficialKey(19,true,false)=="1348-S3-2"&&RienMoves.OfficialKey(19,true,true)=="1348-S3-3","中途镰刀");
            Require(RienTiming.LinkFrames(13,155)==8&&RienTiming.LinkFrames(43,0)==0,"同武器衔接");
            Require(RienTiming.Speed(9)==30f&&RienTiming.Speed(9,true)==60f,"换手速度");
            Require(RienTiming.SettleAlpha(0)==1&&RienTiming.SettleAlpha(.5f)==1&&
                RienTiming.SettleAlpha(.75f)==.5f&&RienTiming.SettleAlpha(1)==0,"突刺留姿及收墨");
            foreach(int id in new[]{3,7,15,17,19,20,23,27,29,31,32,33,39})
                Require(RienTiming.Beats(id).Length>1,"遗漏多击 "+id);
            Require(RienTiming.SourceTime(20,RienTiming.Beats(20)[1])==43&&RienTiming.Beats(29)[1]==35&&RienTiming.Beats(31)[1]==19,"末击时序");
            Require(string.Join(",",RienTiming.Beats(3))=="12,18,33","连刺节奏");
            foreach(var pair in new[]{(12,17),(18,19),(33,24)})
                Require(RienTiming.SourceTime(3,pair.Item1)==pair.Item2,"连刺闪光未对齐");
            Require(RienTiming.Slash(31)==7&&RienTiming.Slash(43)==12,"越靶斜刃与下劈");
            for(int f=0;f<63;f++)Require(RienTiming.Pose(29,f)==(f<3?0:f<13?5:f<31?20:31),"盘链回抽出现反向过渡");
            for(int f=24;f<32;f++)Require(RienTiming.Pose(19,f)==24,"盘镰末尾闪回");
            for(int f=5;f<31;f++)Require(RienTiming.Pose(43,f)==5,"下劈未低位收住");
            for(int f=0;f<35;f++)Require(RienTiming.Pose(17,f)<28,"回扫收尾反复举镰");
            foreach(int side in new[]{-1,1}){
                Require(RienMoves.Entry(side,true,false)==-side,"原侧出招未换位");
                Require(RienMoves.Entry(side,true,true)==side,"穿身后重复翻面");
                Require(RienMoves.Entry(side,false,false)==side,"转火未按站位");
                foreach(int axis in new[]{-1,1}){
                    int face=axis*(RienMoves.BodyFlip(side,axis>0)?-1:1);
                    Require(face==-side,"原生朝向");
                    Require((RienMoves.Flip(axis,side)?-axis:axis)==side,"分镜朝向");
                }
            }
            Require(RienMoves.StartFrame(11)==36&&RienMoves.StartFrame(12)==124,"冲步起点");
            Require(RienMoves.LoopFrames==109&&RienMoves.LoopFrames<RienMoves.StartFrame(12),"共用墨焰循环与冲步分离");
            return $"出招检查通过，{draws} 次段位选择，覆盖 {seen.Count} 个独立动作，含重复中段和大招收尾。";
        }
    }
}
