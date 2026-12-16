using System;
using System.Collections.Generic;
using UnityEngine;

namespace BusCombat
{
    // 以画面中央为横坐标零点。每个关键帧依次是秒、中心 x/y、宽高、旋转角、透明度。
    // 图层按数据顺序绘制，首尾时间以外不占用渲染。@ 开头的图片由调用方在现场绘制。
    public sealed class CinemaBoard
    {
        // 稀疏逐帧图集，适合环绕人物的前后两层。每帧按六个整数一组存放有画面的区域。
        // 顺序为画布左上角 x/y，区域宽高，图集左上角 u/v。所有单位都是像素。
        public sealed class Sheet
        {
            public int fps,width,height;
            public bool loop;
            public int[][] frames;
            public int[] At(float elapsed){
                int i=Mathf.FloorToInt(elapsed*fps+.0001f);
                if(loop&&i>=0&&frames.Length>0)i%=frames.Length;
                return i>=0&&i<frames.Length?frames[i]:null;
            }
            internal void Draw(Texture texture,Rect bounds,float elapsed,float alpha,bool silhouette){
                var frame=At(elapsed);
                if(frame==null||frame.Length==0)return;
                float sx=bounds.width/width,sy=bounds.height/height;
                float du=1f/texture.width,dv=1f/texture.height;
                GUI.color=silhouette?new Color(0,0,0,alpha):new Color(1,1,1,alpha);
                for(int i=0;i<frame.Length;i+=6){
                    int w=frame[i+2],h=frame[i+3];
                    var screen=new Rect(bounds.x+frame[i]*sx,bounds.y+frame[i+1]*sy,w*sx,h*sy);
                    var uv=new Rect(frame[i+4]*du,1-(frame[i+5]+h)*dv,w*du,h*dv);
                    GUI.DrawTextureWithTexCoords(screen,texture,uv);
                }
            }
        }

        public sealed class Layer
        {
            public string art;
            public Sheet sheet;
            public float[][] keys;
            public bool linear;
            public bool cover;
            // 仅对纹理和序列帧着黑，保留原透明边缘，不影响其他层对同一素材的使用。
            public bool silhouette;
            public bool Sample(float t,float width,out Rect rect,out float angle,out float alpha){
                rect=default;angle=alpha=0;
                if(t<keys[0][0]||t>keys[keys.Length-1][0])return false;
                int i=0;
                while(i+1<keys.Length&&keys[i+1][0]<=t)i++;
                float[] a=keys[i],b=keys[Math.Min(i+1,keys.Length-1)];
                float f=Mathf.InverseLerp(a[0],b[0],t);
                if(!linear)f=f*f*(3-2*f);
                float At(int n)=>a[n]+(b[n]-a[n])*f;
                alpha=At(6);
                if(alpha<=.001f)return false;
                float w=At(3),h=At(4);
                if(cover&&w<width){h*=width/w;w=width;}
                angle=At(5);
                rect=new Rect(width*.5f+At(1)-w*.5f,At(2)-h*.5f,w,h);
                return true;
            }
        }
        public Layer[] layers;
        // 固定在屏幕上的歌词等元素跨镜头延续，时间始终从整段演出开头算起。
        public Layer[] overlay;
        public float duration;
        // 插入镜头的 at 是放映时间。只映射绘制时钟，事件仍按放映时间触发。
        public sealed class Insert { public float at; public CinemaBoard shot; }
        public Insert[] inserts;
        public CinemaBoard Locate(float elapsed,out float local){
            local=elapsed;
            if(inserts!=null)foreach(var cut in inserts){
                if(elapsed<cut.at)break;
                if(elapsed<cut.at+cut.shot.duration){
                    local=elapsed-cut.at;
                    return cut.shot;
                }
                local-=cut.shot.duration;
            }
            return this;
        }
        public void Paint(BusCinema c,float t,Action<string,Rect,float> live){
            var board=Locate(t,out var local);
            PaintLayers(c,board.layers,local,live);
            if(overlay!=null)PaintLayers(c,overlay,t,live);
        }
        static void PaintLayers(BusCinema c,Layer[] sequence,float t,Action<string,Rect,float> live){
            float width=c.Width;
            foreach(var layer in sequence){
                if(!layer.Sample(t,width,out var rect,out float angle,out float a))continue;
                var m=GUI.matrix;
                try{
                    if(angle!=0)GUI.matrix=BusCinema.RotateLocal(m,angle,rect.center);
                    var id=layer.art;
                    if(id[0]=='@')live?.Invoke(id,rect,a);
                    else if(id[0]=='#'){
                        if(!ColorUtility.TryParseHtmlString(id,out var color))continue;
                        color.a*=a;c.Fill(rect,color);
                    }else if(layer.sheet!=null)layer.sheet.Draw(c.Texture(id),rect,t-layer.keys[0][0],a,layer.silhouette);
                    else c.Draw(c.Texture(id),rect,a,layer.silhouette);
                }finally{GUI.matrix=m;}
            }
        }
    }

    // 单次事件在 Update 中触发。跳过、取消、GUI 重绘均不会补发动作。
    public sealed class CinemaEvents
    {
        readonly List<(float time,Action play)> entries=new();
        internal event Action<float> Advanced;
        int next;
        public void At(float seconds,Action play){
            if(play==null||seconds<0||entries.Count!=0&&seconds<entries[entries.Count-1].time)
                throw new ArgumentException("按时间顺序添加镜头事件");
            entries.Add((seconds,play));
        }
        public void Advance(float elapsed){
            while(next<entries.Count&&elapsed>=entries[next].time)entries[next++].play();
            Advanced?.Invoke(elapsed);
        }
    }
}
