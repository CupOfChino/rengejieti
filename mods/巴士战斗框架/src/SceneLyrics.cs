using System;
using UnityEngine;

namespace BusCombat
{
    // 画高 900，x 从中线算起，y 自顶向下。独立于 Unity 的时间采样也可供预览、跳转和测试使用。
    public sealed class LyricTrack
    {
        public sealed class Cue
        {
            public float start,end,until,x,y,angle,size,step;
            public string text;
        }
        public struct Glyph
        {
            public int Id;
            public float X,Y,Angle,Size,Alpha;
        }
        public int tile,columns,em;
        public float offset,lead,duration;
        public string chars;
        public Cue[] cues;
        public int FirstCue;

        public int Capacity(){
            int max=0;
            for(int i=0;i<cues.Length;i++){
                int n=0;
                for(int j=0;j<=i;j++)if(cues[j].until>cues[i].start-lead)n+=cues[j].text.Length;
                max=Math.Max(max,n);
            }
            return max;
        }
        static double Ease(double f){
            f=Math.Min(1,Math.Max(0,f));return f*f*(3-2*f);
        }
        // 按绝对时间直接定位。暂停不会抖动，循环和跳过过场后无需队列或补发。
        public int Sample(double seconds,Glyph[] buffer){
            double t=seconds+offset;
            int count=0;
            for(int i=FirstCue;i<cues.Length;i++){
                var line=cues[i];
                double age=t-line.start+lead;
                if(age<0)break;
                if(t>=line.until)continue;
                double rad=line.angle*Math.PI/180,co=Math.Cos(rad),si=Math.Sin(rad);
                double dim=line.until>line.end?Ease((t-line.end+.15)/.65):0;
                for(int j=0;j<line.text.Length;j++){
                    double a=age-j*line.step;
                    if(a<=0)break;
                    double f=Ease(a/.115),leave=Ease((t-line.until+.67-.21*j/line.text.Length)/.46);
                    if(leave>=1)continue;
                    double seed=i*9.61+j*3.82,p=seed+t*3.5,dx=(j-(line.text.Length-1)*.5)*line.size*1.185;
                    double lift=line.size*(.12*(1-f)-.018*Math.Sin(p)-.013*Math.Sin(2.18*p)+leave*.10);
                    buffer[count++]=new Glyph{
                        Id=chars.IndexOf(line.text[j]),
                        X=(float)(line.x+dx*co+.012*line.size*Math.Cos(p*1.34)),
                        Y=(float)(line.y+dx*si+lift),
                        Angle=(float)(line.angle*.65+2.2*Math.Sin(seed)+1.8*Math.Sin(p*.76)),
                        Size=(float)(line.size*(1+.06*(1-f))),
                        Alpha=(float)(f*(1-leave)*(1-.48*dim))
                    };
                }
            }
            return count;
        }
    }

    // 场景内的字形池，只读现有 BGM，不调整音乐、镜头或背景。销毁时释放本次创建的图集和精灵。
    public sealed class SceneLyrics : MonoBehaviour, IDisposable
    {
        LyricTrack track;
        LyricTrack.Glyph[] buffer;
        Func<AudioSource> music;
        Func<bool> current;
        string node;
        float unit;
        Texture2D atlas;
        Sprite[] glyphs;
        SpriteRenderer[] pool;
        int visible;
        bool closed;
        public IDisposable Accompaniment {get;set;}

        public static SceneLyrics Play(LyricTrack data,byte[] png,string sceneNode,float worldHeight,
                                       Func<AudioSource> source,Func<bool> alive){
            var go=new GameObject("Bus scene lyrics");
            var player=go.AddComponent<SceneLyrics>();
            try{
                player.track=data;player.node=sceneNode;player.unit=worldHeight/900f;
                player.music=source;player.current=alive;
                player.Prepare(png);
                return player;
            }catch{player.Dispose();throw;}
        }
        void Prepare(byte[] png){
            atlas=new Texture2D(2,2,TextureFormat.RGBA32,false);
            if(!ImageConversion.LoadImage(atlas,png,true)||track.tile<=0||track.columns<=0||track.em<=0||
               atlas.width!=track.tile*track.columns||
               atlas.height<track.tile*((track.chars.Length+track.columns-1)/track.columns))
                throw new ArgumentException("歌词字形图集与分镜不一致");
            atlas.filterMode=FilterMode.Bilinear;atlas.wrapMode=TextureWrapMode.Clamp;
            glyphs=new Sprite[track.chars.Length];
            pool=new SpriteRenderer[track.Capacity()];buffer=new LyricTrack.Glyph[pool.Length];
            for(int i=0;i<pool.Length;i++){
                var go=new GameObject("Lyric "+i);
                go.transform.SetParent(transform,false);
                var sr=go.AddComponent<SpriteRenderer>();sr.enabled=false;pool[i]=sr;
            }
        }
        Sprite Letter(int id){
            if(glyphs[id]!=null)return glyphs[id];
            int w=track.tile,x=id%track.columns*w,y=atlas.height-(1+id/track.columns)*w;
            return glyphs[id]=Sprite.Create(atlas,new Rect(x,y,w,w),new Vector2(.5f,.5f),
                                            track.em,0,SpriteMeshType.FullRect);
        }
        void LateUpdate(){
            if(closed)return;
            try{
                if(!current()){Dispose();return;}
                var source=music();
                var bg=SceneMotion.Find(node);
                var clip=source==null?null:source.clip;
                int n=bg==null||!bg.enabled||clip==null||clip.frequency<=0?0:
                    track.Sample((double)source.timeSamples/clip.frequency,buffer);
                for(int j=n;j<visible;j++)pool[j].enabled=false;
                visible=n;
                if(n==0)return;
                transform.position=bg.transform.position;
                int order=SceneMotion.OverlayOrder(bg);
                for(int j=0;j<n;j++){
                    var g=buffer[j];var sr=pool[j];var tr=sr.transform;
                    sr.gameObject.layer=bg.gameObject.layer;
                    sr.sortingLayerID=bg.sortingLayerID;sr.sortingOrder=order;
                    sr.sprite=Letter(g.Id);
                    sr.color=new Color(1,1,1,g.Alpha);
                    tr.localPosition=new Vector3(g.X*unit,(450-g.Y)*unit,0);
                    tr.localScale=Vector3.one*(g.Size*unit);
                    tr.localRotation=Quaternion.Euler(0,0,-g.Angle);
                    sr.enabled=true;
                }
            }catch(Exception ex){Debug.LogWarning("歌词播放停止 "+ex);Dispose();}
        }
        public void Dispose(){
            if(closed)return;
            closed=true;ReleaseMusic();gameObject.SetActive(false);Destroy(gameObject);
        }
        void ReleaseMusic(){
            var music=Accompaniment;Accompaniment=null;
            music?.Dispose();
        }
        void OnDestroy(){
            closed=true;ReleaseMusic();
            if(glyphs!=null)foreach(var g in glyphs)if(g!=null)Destroy(g);
            if(atlas!=null)Destroy(atlas);
        }
    }
}
