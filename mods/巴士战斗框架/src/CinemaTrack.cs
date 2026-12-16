using System;
using UnityEngine;

namespace BusCombat
{
    // camera 按秒、投影身高、相对脚点的横向焦点、从头顶起算的纵向焦点、屏幕焦点 x/y 排列。
    // poses 的三列为秒、帧名、原画脚点 x。换帧时不得按新图宽度重新居中。
    public sealed class CinemaTrack
    {
        public float duration;
        public float[][] camera;
        // 可选精简版。左列为播放时间，右列为源时间，最后一个节点之后恢复原速。
        public float[][] shortCut;
        public float shortDuration;
        public float ShortLength=>shortDuration>0?shortDuration:duration-CutOffset;
        public float CutOffset {
            get{
                if(shortCut==null||shortCut.Length==0)return 0;
                var last=shortCut[shortCut.Length-1];return last[1]-last[0];
            }
        }
        // 正向把播放秒数换算为原片时间，反向把源动作上的声音和事件放到短片里。
        public float ShortTime(float elapsed)=>MapTime(elapsed,0);
        public float ShortElapsed(float source)=>MapTime(source,1);
        float MapTime(float time,int input){
            int output=1-input;
            if(shortCut!=null&&shortCut.Length>0&&time<shortCut[0][input])
                return time-shortCut[0][input]+shortCut[0][output];
            if(shortCut!=null)for(int i=1;i<shortCut.Length;i++){
                var a=shortCut[i-1];var b=shortCut[i];
                if(time<=b[input])return Mathf.Lerp(a[output],b[output],Mathf.InverseLerp(a[input],b[input],time));
            }
            return input==0?time+CutOffset:time-CutOffset;
        }
        public object[][] poses,dialogue;
        public struct Framing {
            public float X,Top,Scale;
            public string Pose;
            public float Anchor;
            public float Foot(float height)=>Top+height*Scale;
        }
        public Framing Sample(float t,float width,float sourceHeight=450){
            int k=0,p=0;
            while(k+1<camera.Length&&camera[k+1][0]<=t)k++;
            while(p+1<poses.Length&&Convert.ToSingle(poses[p+1][0])<=t)p++;
            var a=camera[k];var b=camera[Math.Min(k+1,camera.Length-1)];
            float f=BusCinema.Ease(a[0],b[0],t);
            float At(int i)=>Mathf.Lerp(a[i],b[i],f);
            float scale=At(1)/sourceHeight;
            return new Framing{Scale=scale,X=At(4)*width-At(2)*scale,Top=At(5)*900-At(3)*scale,
                Pose=(string)poses[p][1],Anchor=Convert.ToSingle(poses[p][2])};
        }
        public void Caption(BusCinema c,float t,string lead){
            if(dialogue==null)return;
            foreach(var d in dialogue){
                float start=Convert.ToSingle(d[0]),end=Convert.ToSingle(d[1]);
                if(t<start||t>=end)continue;
                var name=(string)d[2];
                c.Dialogue(name=="$lead"?lead:name,(string)d[3],
                    BusCinema.Ease(start,start+.09f,t)*(1-BusCinema.Ease(end-.12f,end,t)));
                break;
            }
        }
    }
}
