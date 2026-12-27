using System;
using System.Collections.Generic;

namespace RienPartner
{
    // 工程采样以秒为单位，命中反馈与骰段结算分开。这里没有 Unity 对象，便于离线逐帧复测。
    internal sealed class RienOfficial
    {
        public int version {get;set;}
        public int parts {get;set;}
        public Dictionary<string,Move> moves {get;set;}
        // 每帧为块编号、字节偏移、长度、裁剪左上角和尺寸。空数组代表透明帧。
        public Dictionary<string,int[][]> sheets {get;set;}
        // 按整段图层的最大边定一次比例，避免随着每帧裁剪区变化而呼吸。
        internal void SizeEffects(){
            foreach(var m in moves.Values)foreach(var e in m.layers){
                e.scale=4f/3;
                foreach(var f in sheets[e.id]){
                    if(e.core||f.Length>0&&Math.Max(f[5],f[6])>=1500){e.scale=1.25f;break;}
                }
            }
        }
        internal sealed class Art {
            public string id {get;set;}
            public int lane {get;set;}
            public float t {get;set;}
            public float end {get;set;}
            public float px {get;set;}
            public float py {get;set;}
            public float ppu {get;set;}
        }
        internal sealed class Effect {
            public string id {get;set;}
            public float t {get;set;}
            public float end {get;set;}
            public bool dash {get;set;}
            public bool hit {get;set;}
            public bool ready {get;set;}
            public bool core {get;set;}
            internal float scale=1;
            internal int Frame(float s)=>s<t||s>=end-.000001f?-1:(int)Math.Floor((s-t)*30+.00001f)-1;
        }
        internal sealed class Beat {
            public float t {get;set;}
            public float until {get;set;}
            public float weight {get;set;}
            public bool multi {get;set;}
            public bool cut {get;set;}
        }
        internal sealed class Travel {
            public float t {get;set;}
            public bool abs {get;set;}
            public float dist {get;set;}
            public int ease {get;set;}
            public float dur {get;set;}
        }
        static float Clamp(float v)=>Math.Max(0,Math.Min(1,v));
        static float Ease(float v)=>RienTiming.Ease(v);
        static float Curve(float v,int shape){
            float u=Clamp(v),r=1-u;
            return shape switch {1=>u,6=>1-r*r,11=>u*u*u*u,12=>1-r*r*r*r,_=>Ease(u)};
        }
        internal sealed class Move {
            public float end {get;set;}
            public float join {get;set;}
            public float rift {get;set;}
            public float first {get;set;}
            public float land {get;set;}
            public bool upper {get;set;}
            public bool thrust {get;set;}
            public Art[] art {get;set;}
            public Effect[] layers {get;set;}
            public Beat[] beats {get;set;}
            public Travel[] travel {get;set;}

            internal Art Pose(int lane,float s){
                foreach(var a in art)
                    if(a.lane==lane&&a.t<=s+2e-7f&&s+2e-7f<a.end)return a;
                return null;
            }
            // 只有同一目标上连续的镰刀共用前半段。第九槽单独取 S10。
            internal float Start(bool finale,int index,int previous){
                if(!finale||index!=37)return 0;
                return previous switch {17 or 27=>40f/60,19=>rift-.60f,_=>0};
            }
            internal float End(bool finale,int index,bool last)=>last?end:finale&&index==19?.932f:join;
            internal float X(float s,bool open){
                if(rift>0&&s+1e-7f>=rift)
                    return ((open?255:365)-42+42*Ease((s-rift-.2f)/.1f))/81f;
                float from=-4.12f,to=from,start=0,duration=0;
                int shape=1;
                float At(float time)=>from+(to-from)*Curve((time-start)/Math.Max(.00001f,duration),shape);
                foreach(var p in travel){
                    if(p.t>s+1e-7f||rift>0&&p.t>rift-.05f)break;
                    from=At(p.t);start=p.t;duration=p.dur;shape=p.ease;
                    to=p.abs?-p.dist:from+p.dist;
                    if(start==0&&p.abs&&duration<=.07f)from=to;
                }
                float x=At(s);
                if(upper)x+=(-1.06f-x)*Ease((s-first+.13f)/.13f);
                if(x< -5.1f)x=-5.1f-1.48f*(1-(float)Math.Exp((x+5.1f)/2.6f));
                if(x>3.55f)x=3.55f+1.34f*(1-(float)Math.Exp((3.55f-x)/2.45f));
                return rift>0?Math.Min(-1.4f,x):x;
            }
            // 与固定镜头试演共用同一比例。空中闪避仅托起，不给击退和命中震动。
            internal (float x,float y) Recoil(float s,float from,bool missed){
                float x=0,y=0,air=0;
                foreach(var b in beats){
                    if(b.t<from-.00001f)continue;
                    float t=s-b.t;
                    if(upper)air=Math.Max(air,(.63f+.08f*Ease(t/.125f))*Ease((t+.05f)/.05f)*(1-Ease((s-b.until-.075f)/.125f)));
                    if(missed||t<0)continue;
                    float hold=b.multi?.095f:b.cut?.30f:.15f,back=thrust?.36f:b.cut?.56f:.33f;
                    float fade=1-Ease((s-b.until-hold)/back);
                    if(fade<=0)continue;
                    float r=1-Clamp(t/(b.multi?.085f:.135f));
                    x+=b.weight*(1-r*r*r+.045f*(float)(Math.Sin(53*t)*Math.Exp(-10*t)))*fade;
                    y+=(upper?.035f:Math.Min(.18f,b.weight*.142f))*(float)Math.Sin(Clamp(t/.14f)*Math.PI)*fade;
                }
                return (x,y+184f/81*air);
            }
        }
    }
}
