using System;
using System.IO;
using System.Text.Json;
using System.Collections.Generic;
namespace RienPartner
{
    public static class OfficialChecks
    {
        static void Require(bool ok,string name){if(!ok)throw new InvalidDataException(name);}
        public static string Run(string path){
            var doc=JsonSerializer.Deserialize<RienOfficial>(File.ReadAllText(path));
            var found=new HashSet<string>();
            int cases=0,frames=0;
            doc.SizeEffects();
            foreach(var m in doc.moves.Values){
                foreach(var e in m.layers){
                    bool large=e.core||Array.Exists(doc.sheets[e.id],f=>f.Length>0&&Math.Max(f[5],f[6])>=1500);
                    Require(e.scale==(large?1.25f:4f/3),"特效比例 "+e.id);
                }
                if(m.rift<=0)continue;
                float end=(m.end-m.rift)*RienTiming.AttackRate;
                float Split(float f)=>RienTiming.Separation(RienTiming.CutClock(f,end));
                Require(m.Pose(0,m.rift-.2f)?.id==m.Pose(0,m.rift-.01f)?.id,"举镰覆盖蓄光");
                Require(Split(0)==0&&Split(1)==0&&Split(2)>0&&Split(13)==1&&Split(25)==1&&Split(end)<1e-5f,"落刃与错位");
            }
            Require(RienTiming.SwitchAlpha(0)==1&&RienTiming.SwitchAlpha(10)==1,"换手两端不透明");
            for(int i=0;i<110;i++){
                float t=i*.1f,alpha=RienTiming.SwitchAlpha(t),delta=RienTiming.SwitchAlpha(t+.1f)-alpha;
                Require(alpha>=.179f&&alpha<=1&&Math.Abs(delta)<.04f&&(t<6?delta<=0:delta>=0),"换手连续 "+t);
            }
            foreach(bool open in new[]{false,true}){
                for(int w=0;w<9;w++){
                    foreach(int count in new[]{1,2,3,4,9}){
                        var dice=new RienMoves();
                        int prev=-1;
                        for(int i=0;i<count;i++){
                            int weapon=count==9&&i==8?8:w;
                            bool finale=count==9,last=i==count-1;
                            int index=dice.Pick(weapon,i,count);
                            var key=RienMoves.OfficialKey(index,open,finale);
                            found.Add(key);var m=doc.moves[key];
                            Require(key.Contains("-S10-")== (finale&&last),key);
                            Verify(doc,m,key,open,m.Start(finale,index,prev),m.End(finale,index,last),ref frames);
                            cases++;prev=index;
                        }
                    }
                }
                var tail=doc.moves[RienMoves.OfficialKey(37,open,true)];
                foreach(int prev in new[]{-1,17,19,27}){
                    float from=tail.Start(true,37,prev);
                    Require(Math.Abs(from-(prev<0?0:prev==19?tail.rift-.60f:40f/60))<1e-5,"连镰裁头");
                    Verify(doc,tail,"S10",open,from,tail.end,ref frames);
                }
                var lift=doc.moves[RienMoves.OfficialKey(15,open,false)];
                Require(lift.Recoil(lift.first+.05f,0,false).y>1.3f,"刺剑挑空");
                var stab=doc.moves[RienMoves.OfficialKey(3,open,false)];
                Require(stab.Recoil(stab.beats[3].t+.08f,0,false).x>1.5f,"刺剑连退");
            }
            Require(found.SetEquals(doc.moves.Keys),"未覆盖全部武器段");
            return $"官方 {found.Count} 段，{cases} 次出招，{frames} 个采样点";
        }
        static void Verify(RienOfficial doc,RienOfficial.Move m,string key,bool open,float from,float to,ref int frames){
            int count=0;
            foreach(var b in m.beats)if(b.t>=from-.00001f&&b.t<to-.000001f)count++;
            Require(count>0&&to<=m.end&&to>from,key+" 接续打点");
            if(m.rift>0&&to>m.rift){
                Require(m.X(m.rift-1f/60,open)<0&&m.X(m.rift,open)>0,key+" 穿身");
                Require(m.Pose(0,m.rift-1f/60)?.id!=m.Pose(0,m.rift)?.id,key+" 落刃");
                Require(Math.Abs(m.X(m.rift+.18f,open)-m.X(m.rift,open))<.0001f,key+" 停身");
            }
            // 在真实接续点前的最后一个单精度时刻取样，覆盖固定帧率恰好跳过的尾帧。
            foreach(var e in m.layers){
                float last=MathF.BitDecrement(Math.Min(e.end-.000001f,to));
                if(last>=from)Require(e.Frame(last)<doc.sheets[e.id].Length,key+" 接续前图层 "+e.id+" "+last);
            }
            foreach(int fps in new[]{20,30,60,120}){
                for(int n=0;;n++){
                    float t=from+n/(float)fps;
                    if(t>=to-.000001f)break;
                    var body=m.Pose(0,t);
                    Require(body!=null&&doc.sheets.ContainsKey(body.id),key+" 人物 "+t);
                    Require(!float.IsNaN(m.X(t,open)),key+" 站位");
                    foreach(var e in m.layers){
                        int f=e.Frame(t);
                        Require(f<doc.sheets[e.id].Length,key+" 图层 "+e.id+" "+t);
                    }
                    frames++;
                }
            }
        }
    }
}