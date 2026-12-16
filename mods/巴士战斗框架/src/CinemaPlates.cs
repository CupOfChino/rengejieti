using System;
using System.Linq;
using UnityEngine;

namespace BusCombat
{
    public sealed partial class BusCinema
    {
        // 光斑按需生成，纹章可分帧预热。每段锁链只绘制一次，使用重复 UV。
        static Texture2D Bake(int width,int height,Func<float,float,Color> sample){
            var t=new Texture2D(width,height,TextureFormat.RGBA32,false);
            var pixels=new Color32[width*height];
            for(int j=0;j<height;j++)for(int i=0;i<width;i++)
                pixels[j*width+i]=sample((2*i+1f)/width-1,(2*j+1f)/height-1);
            t.SetPixels32(pixels);t.Apply(false,true);return t;
        }
        Texture2D Spot{
            get{
                if(!textures.TryGetValue(":glow",out var t))
                    textures[":glow"]=t=Bake(96,96,(x,y)=>{
                        float a=Mathf.Max(0,1-x*x-y*y);return new Color(1,1,1,a*a*a);
                    });
                return t;
            }
        }
        static Texture2D Plate(string key,bool readable=false){
            using var stream=typeof(BusCinema).Assembly.GetManifestResourceStream("BusCombat.cinema_"+key+".png");
            using var file=new System.IO.MemoryStream();
            stream.CopyTo(file);
            var t=new Texture2D(2,2,TextureFormat.RGBA32,false);
            if(!t.LoadImage(file.ToArray(),!readable)){
                Destroy(t);throw new System.IO.InvalidDataException("纹章无法解码 "+key);
            }
            t.wrapMode=TextureWrapMode.Clamp;
            return t;
        }
        static Texture2D MakeChain(){
            // 原材质按亮度叠加。将黑底的亮度用于透明度，颜色留给具体纹章。
            var t=Plate("chain",true);var pixels=t.GetPixels32();
            for(int i=0;i<pixels.Length;i++)pixels[i]=new Color32(255,255,255,pixels[i].r);
            t.SetPixels32(pixels);t.wrapMode=TextureWrapMode.Repeat;t.Apply(false,true);return t;
        }
        public void Glow(float x,float y,float width,float height,Color tint){
            GUI.color=tint;GUI.DrawTexture(new Rect(x-width/2,y-height/2,width,height),Spot);
        }
        // 从同一份帧描述绘制标题和两段纹章，避免游戏和浏览器的曲线各走各的。
        sealed class PlateData {
            public string[] names=null;
            public float[][][] title=null,clock=null,blade=null;
        }
        // 反序列化只读内嵌数据，不接触 Unity 对象。所有纹理仍由主线程创建。
        static readonly Lazy<System.Threading.Tasks.Task<PlateData>> motion=new(()=>
            System.Threading.Tasks.Task.Run(()=>{
                using var stream=typeof(BusCinema).Assembly.GetManifestResourceStream("BusCombat.cinema_motion.json");
                using var reader=new System.IO.StreamReader(stream);
                return Newtonsoft.Json.JsonConvert.DeserializeObject<PlateData>(reader.ReadToEnd());
            }));
        static PlateData Frames=>motion.Value.GetAwaiter().GetResult();
        public enum Emblem { Proelium, BrokenClock, Blades }
        static float[][][] Layers(Emblem type)=>type switch {
            Emblem.Proelium=>Frames.title,
            Emblem.BrokenClock=>Frames.clock,
            Emblem.Blades=>Frames.blade,
            _=>throw new ArgumentOutOfRangeException(nameof(type))
        };
        public static float EmblemDuration(Emblem type)=>Layers(type).Length/30f;
        static int[] titleLayers;
        static int[] ImageIds(float[][][] frames)=>frames.SelectMany(row=>row)
            .Select(item=>(int)item[0]).Where(id=>id>0).Distinct().ToArray();

        // 由关卡持有。主线程每次 Step 至多解码一张，交接到播放实例后由该实例统一释放。
        public sealed class EmblemWarmup : IDisposable {
            readonly Emblem type;
            readonly System.Collections.Generic.Dictionary<string,Texture2D> loaded=new();
            int[] ids;
            int lastFrame=-1;
            bool closed;
            public int Count=>loaded.Count;
            public bool Ready=>ids!=null&&Count==ids.Length&&!closed;
            public EmblemWarmup(Emblem type){
                this.type=type;
                _=motion.Value;
            }
            public bool Step(){
                if(closed)throw new ObjectDisposedException(nameof(EmblemWarmup));
                if(Ready)return true;
                if(!motion.Value.IsCompleted||lastFrame==Time.frameCount)return false;
                lastFrame=Time.frameCount;
                ids??=ImageIds(Layers(type));
                if(!Ready){
                    var name=Frames.names[ids[Count]];
                    loaded.Add(name,name=="chain"?MakeChain():Plate(name));
                }
                return Ready;
            }
            internal float Attach(BusCinema film){
                if(!Ready)throw new InvalidOperationException("开场纹章尚未完成加载");
                foreach(var entry in loaded)film.textures.Add(entry.Key,entry.Value);
                loaded.Clear();closed=true;
                return EmblemDuration(type);
            }
            public void Dispose(){
                if(closed)return;
                closed=true;
                foreach(var texture in loaded.Values)if(texture!=null)UnityEngine.Object.Destroy(texture);
                loaded.Clear();
            }
        }
        public void PreparePlates(int index){
            var names=Frames.names;
            if(index<=0||index>=names.Length)return;
            var key=names[index];
            if(textures.ContainsKey(key))return;
            textures[key]=key=="chain"?MakeChain():Plate(key);
        }
        public void PlateAt(Emblem type,float elapsed){
            if(elapsed<0)return;
            var frames=Layers(type);
            int n=Mathf.FloorToInt(elapsed*30+.0001f);
            if(n>=frames.Length)return;
            // 开场黑场每次只读一张，七条板撞入和标题收紧时不集中解码。
            if(type==Emblem.Proelium&&n<18){
                titleLayers??=ImageIds(frames);
                foreach(int id in titleLayers){
                    if(textures.ContainsKey(Frames.names[id]))continue;
                    PreparePlates(id);break;
                }
            }
            foreach(var item in frames[n]){
                int id=(int)item[0];PreparePlates(id);
                var tex=id==0?Texture2D.whiteTexture:textures[Frames.names[id]];
                PaintLayer(tex,item,Width,Color.white,elapsed,0);
            }
        }
        // 旋转与绘制都在 900 高的逻辑画布内完成，最后才由原矩阵缩放到窗口。
        // RotateAroundPivot 在此处会把逻辑锚点当屏幕像素，角链与雾带越靠边偏移越大。
        internal static Matrix4x4 RotateLocal(Matrix4x4 canvas,float angle,Vector2 pivot){
            var p=new Vector3(pivot.x,pivot.y,0);
            return canvas*Matrix4x4.TRS(p,Quaternion.AngleAxis(angle,Vector3.forward),Vector3.one)
                *Matrix4x4.Translate(-p);
        }
        static void PaintLayer(Texture tex,float[] p,float width,Color tint,float elapsed,float held){
            const float k=900f/480;
            int anchor=(int)p[10],uv=(int)p[11];
            float x=p[1]*k+(anchor==1?0:anchor==2?width-1440:(width-1440)*.5f);
            float y=p[2]*k,w=p[3]*(anchor==3?width/768:k),h=p[4]*k;
            // UV 原点为左下。分区 1 是错码，2 是 IRA，3 是可横向平铺的链节。
            // 只偏移角链自身的 UV，锚点仍由分镜控制。上沿往左、下沿往右，中央断链属于纹章。
            float period=h*10;
            float scroll=Mathf.Repeat(elapsed*.10f,1)*(p[2]<240?1:-1);
            if(uv==3&&held>0){
                float dim=.5f-.5f*Mathf.Cos(held*Mathf.PI*.4f);
                tint.a*=1-.78f*dim*Mathf.Sqrt(dim);
            }
            Rect crop=uv switch {
                1=>new Rect(0,.25f,.5f,.25f),
                2=>new Rect(.625f,.5f,.25f,.25f),
                3=>new Rect(scroll,.4375f,w/period,.125f),
                _=>new Rect(0,0,1,1)
            };
            var m=GUI.matrix;
            if(p[5]!=0)GUI.matrix=RotateLocal(m,p[5],new Vector2(x,y));
            GUI.color=tint*new Color(p[7],p[8],p[9],p[6]);
            GUI.DrawTextureWithTexCoords(new Rect(x-w/2,y-h/2,w,h),tex,crop);
            GUI.matrix=m;
        }
        // 对局结束或重开由调用者释放。独立于演出音源和分镜贴图。
        public static IDisposable KeepCorners(Color c,Func<bool> current)=>KeepCorners(c,current,false);
        public static IDisposable KeepCorners(Color c,Func<bool> current,bool flowing){
            var edge=new GameObject("Bus Border").AddComponent<Border>();
            edge.texture=MakeChain();edge.current=current;edge.tint=c;edge.born=Time.time;
            if(flowing){
                edge.fog=Plate("edge");
                edge.fog.wrapModeU=TextureWrapMode.Repeat;
            }
            return edge;
        }
        public sealed class Border : MonoBehaviour,IDisposable {
            internal Texture2D texture,fog;
            internal float born;
            internal Func<bool> current;
            internal Color tint;
            void Update(){if(current==null||!current())Dispose();}
            void Flow(float x,float y,float angle,float length,float t,bool side){
                var matrix=GUI.matrix;
                GUI.matrix=RotateLocal(matrix,angle,new Vector2(x,y));
                void Band(float depth,float repeat,float offset,Color color){
                    GUI.color=color;
                    GUI.DrawTextureWithTexCoords(new Rect(x,y,length,depth),fog,
                        new Rect(Mathf.Repeat(offset,1),0,length/repeat,1));
                }
                Band(62+5*Mathf.Sin(1.56f*t),620,.071f*t,new Color(.84f,.72f,.56f,side?.34f:.23f));
                if(side)Band(37+5*Mathf.Sin(2.27f*t),476,-.112f*t+.41f,new Color(.96f,.83f,.64f,.36f));
                else Band(40+6*Mathf.Sin(1.87f*t),620,-.074f*t,new Color(1,.026f,.012f,.72f));
                GUI.matrix=matrix;
            }
            void OnGUI(){
                if(Playing||Event.current.type!=EventType.Repaint||texture==null)return;
                var c=GUI.color;var m=GUI.matrix;
                try{GUI.matrix=Matrix4x4.Scale(Vector3.one*(Screen.height/900f));
                    float width=900f*Screen.width/Mathf.Max(1,Screen.height);
                    if(fog!=null){
                        float time=Time.time;
                        Flow(0,900,-90,900,time,true);Flow(width,0,90,900,time+9.7f,true);
                        Flow(0,0,0,width,time+2.1f,false);Flow(width,900,180,width,time+5.4f,false);
                    }
                    var frames=Frames.blade;
                    float held=Time.time-born;
                    foreach(var p in frames[frames.Length-1])
                        if((int)p[11]==3)PaintLayer(texture,p,width,tint,frames.Length/30f+held,held);}
                finally{GUI.matrix=m;GUI.color=c;}
            }
            public void Dispose(){if(this!=null){gameObject.SetActive(false);Destroy(gameObject);}}
            void OnDestroy(){if(texture!=null)Destroy(texture);if(fog!=null)Destroy(fog);}
        }
        public void Stroke(float x,float y,float len,float thick,float angle,Color c){
            var m=GUI.matrix;GUI.matrix=RotateLocal(m,angle,new Vector2(x,y));
            Fill(new Rect(x-len/2,y-thick/2,len,thick),c);GUI.matrix=m;
        }

    }
}
