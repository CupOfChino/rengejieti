// Test-Field.ps1 只在内存编译此文件。用轻量绘图替身核对帧、排序、跟随和卸载。
namespace UnityEngine {
    class Object {
        public bool destroyed;
        public static void Destroy(Object o){o.destroyed=true;}
    }
    struct Vector2 { public float x,y;public Vector2(float h,float v){x=h;y=v;} }
    struct Vector3 {
        public float x,y,z;
        public Vector3(float h,float v,float d){x=h;y=v;z=d;}
        public static Vector3 one=>new(1,1,1);
        public static Vector3 zero=>new(0,0,0);
        public static Vector3 up=>new(0,1,0);
        public static Vector3 operator*(Vector3 v,float n)=>new(v.x*n,v.y*n,v.z*n);
        public static Vector3 operator+(Vector3 a,Vector3 b)=>new(a.x+b.x,a.y+b.y,a.z+b.z);
        public static Vector3 operator-(Vector3 a,Vector3 b)=>a+b*(-1);
        public float magnitude=>(float)Math.Sqrt(Dot(this,this));
        public static float Dot(Vector3 a,Vector3 b)=>a.x*b.x+a.y*b.y+a.z*b.z;
    }
    struct Quaternion{
        public float z;
        public static Quaternion identity=>new();
        public static Quaternion Euler(float x,float y,float z)=>new(){z=z};
    }
    struct Rect{
        public float x,y,width,height;
        public Rect(float a,float b,float w,float h){x=a;y=b;width=w;height=h;}
    }
    struct Color{public float alpha;public Color(float r,float g,float b,float a){alpha=a;}}
    static class Mathf{
        public const float Deg2Rad=.017453293f;
        public static float Max(float a,float b)=>Math.Max(a,b);
        public static float Tan(float a)=>(float)Math.Tan(a);
        public static float Clamp(float a,float l,float h)=>Math.Max(l,Math.Min(a,h));
        public static float Clamp01(float a)=>Clamp(a,0,1);
    }
    enum FilterMode{Bilinear} enum TextureFormat{RGBA32} enum TextureWrapMode{Clamp}
    class Texture2D:Object{
        public int width,height;public FilterMode filterMode;public TextureWrapMode wrapMode;
        public Texture2D(int a,int b,TextureFormat f,bool mip){}
    }
    class ImageConversion{
        public static bool LoadImage(Texture2D t,byte[] bytes,bool discard){
            if(bytes.Length<24||bytes[0]!=137)return false;
            t.width=bytes[18]*256+bytes[19];t.height=bytes[22]*256+bytes[23];return true;
        }
    }
    class Sprite:Object{
        public Rect rect;public Vector2 pivot;public float unit;
        public static Sprite Create(Texture2D tex,Rect r,Vector2 p,float pixels,uint pad,SpriteMeshType mode){
            if(r.x<0||r.y<0||r.x+r.width>tex.width||r.y+r.height>tex.height)throw new Exception("图集越界");
            return new(){rect=r,pivot=p,unit=pixels};
        }
    }
    enum SpriteMeshType{FullRect}
    class Transform{
        public GameObject gameObject;
        public Vector3 position,localPosition,forward=new(0,0,1),localScale=Vector3.one;
        public Quaternion rotation,localRotation;
        public Transform parent;
        public Vector3 TransformVector(Vector3 p)=>p*localScale.x;
        public void SetParent(Transform p,bool world)=>parent=p;
    }
    class GameObject:Object{
        public int layer;public bool activeInHierarchy=true;public string name;public Transform transform;
        public GameObject(string id){name=id;transform=new(){gameObject=this};}
        public void SetActive(bool active)=>activeInHierarchy=active;
        public T AddComponent<T>()where T:SpriteRenderer,new(){
            var r=new T{gameObject=this};SpriteRenderer.all.Add(r);return r;
        }
    }
    class SpriteRenderer{
        public static List<SpriteRenderer> all=new();
        public GameObject gameObject; public Transform transform=>gameObject.transform;
        public int sortingLayerID,sortingOrder;public string sortingLayerName;
        public Sprite sprite;public bool enabled=true;public Color color;
        public bool Visible=>enabled&&!gameObject.destroyed&&transform.parent?.gameObject.destroyed!=true;
    }
    class Camera{
        public bool isActiveAndEnabled=true,orthographic=true;
        public float aspect=1.6f,orthographicSize=2.8f,nearClipPlane=.1f,farClipPlane=200,fieldOfView=60;
        public Transform transform=new(){position=new Vector3(0,0,-8)};
    }
    static class Time{public static float time;}
    static class Debug{public static void LogWarning(string s)=>throw new Exception(s);}
}
namespace MOD { static class CurrentGame{public static Camera BattleCam=new();} }
namespace Game {
    class Model{public SpriteRenderer SpriteRender=new(){gameObject=new GameObject("model")};public Transform transform=>SpriteRender.transform;}
    class BattleRole{
        public int ConfigId,shield,bugs;public bool dead;
        public BattleRole Data=>this;public Model Model=new();public BattleFightContent CurFightContent;
    }
    class BattleFightContent{public bool live=true,trial;public List<BattleRole> CurWaveEnemies=new();}
}
namespace BusCombat{
    static class BattleStatus{public const int BloodBarrierId=97264030;public static int Layers(BattleRole x,int id)=>id==BloodBarrierId?x.shield:x.bugs;}
}
namespace Vergil945{
    using System.Linq;
    class Plugin{public static string Resources;}
    class Rules{public const int Emperor=887450;}
    class EmperorRules{public const int Swarm=887436;}
    static partial class Battle{
        public class Armor{public int Pests;public bool Closed;public Armor Shell=>this;}
        public static Dictionary<BattleFightContent,Dictionary<BattleRole,Armor>> States=new();
        public static bool Alive(BattleRole x)=>x!=null&&!x.dead;
        public static bool Live(BattleFightContent f)=>f?.live==true;
        public static bool IsEmperor(BattleRole x)=>x.ConfigId==Rules.Emperor&&!x.CurFightContent.trial;
        public static bool Trial(BattleFightContent f)=>f.trial;
        public static bool Coins(BattleFightContent f)=>true;
    }
    public static class FieldCases{
        static int checks;
        static void Check(bool ok,string label){checks++;if(!ok)throw new Exception(label);}
        static IEnumerable<SpriteRenderer> Seen()=>SpriteRenderer.all.Where(r=>r.Visible);
        static int Flies(string group)=>Seen().Count(s=>s.sprite.rect.width==96&&s.sprite.rect.x>=576&&
            s.transform.parent.gameObject.name.Contains(group));
        static void Write(BinaryWriter output,int frame,int pests,int shield,int bugs){
            var items=Seen().Where(s=>s.transform.parent!=null).ToList();
            output.Write(frame);output.Write(pests);output.Write(shield);output.Write(bugs);output.Write(items.Count);
            foreach(var s in items){
                var t=s.transform;var p=t.parent;float u=p.localScale.x;
                var v=p.position+t.localPosition*u;
                var r=s.sprite.rect;
                output.Write((int)r.x);output.Write((int)(1152-r.y-r.height));output.Write((int)r.width);output.Write((int)r.height);
                output.Write(s.sprite.pivot.x);output.Write(s.sortingOrder);
                output.Write(v.x);output.Write(v.y);output.Write(u*t.localScale.x);
                output.Write(t.localRotation.z);output.Write(s.color.alpha);
            }
        }
        public static void Run(string resources,string trace){
            Plugin.Resources=resources;
            var f=new BattleFightContent();
            var ally=new BattleRole{CurFightContent=f,shield=600};
            var boss=new BattleRole{CurFightContent=f,ConfigId=Rules.Emperor};
            f.CurWaveEnemies.Add(boss);
            var armor=new Battle.Armor{Pests=50};
            Battle.States[f]=new(){{boss,armor}};
            var anchor=new Vector3(-1.75f,-.62f,0);
            ally.Model.transform.position=anchor;boss.Model.transform.position=new Vector3(1.68f,-.62f,0);
            using var output=string.IsNullOrEmpty(trace)?null:new BinaryWriter(File.Create(trace));
            f.trial=true;Battle.Field.Emperor(boss);Battle.Field.Shield(f,ally);Battle.Field.Tick();
            Check(Seen().Any()&&!Seen().Any(r=>r.sortingLayerName=="BG"),"试战血幕与正式背景隔离");
            Battle.Field.Clear(f);f.trial=false;
            Battle.Field.Emperor(boss);Battle.Field.Shield(f,ally);
            int maxRenderers=0;
            for(int frame=0;frame<240;frame++){
                Time.time=frame/24f;
                if(frame==47){armor.Closed=true;armor.Pests=0;}
                if(frame==48){armor.Closed=false;armor.Pests=25;ally.bugs=6;}
                if(frame==96){armor.Pests=10;ally.shield=100;}
                if(frame==144){armor.Pests=0;ally.shield=0;}
                if(frame==192){armor.Pests=50;ally.shield=600;ally.bugs=0;Battle.Field.Shield(f,ally);}
                Battle.Field.Tick();
                if(frame==47)Check(Flies("防御")==18,"自然收甲不误播破甲");
                if(frame%48==24){
                    Check(Flies("防御")==M.Count(armor.Pests,true),"虫甲密度");
                    Check(Flies("攻击")==M.Count(ally.bugs,false),"攻击害虫不串位");
                    Check(Seen().Count(s=>s.sprite.rect.width==256)==(ally.shield>0?1:0),"破盾、续盾");
                }
                if(frame==145)Check(Flies("防御")>0,"破甲散飞过渡");
                Check(Seen().Count(r=>r.sortingOrder==-17)==1,"全景唯一");
                Check(Seen().Count(r=>r.sortingOrder==-16)>=32,"地面虫群独立");
                Check(Seen().All(r=>r.sprite!=null&&r.color.alpha>=0&&r.color.alpha<=1&&float.IsFinite(r.transform.localPosition.x)),"渲染数据");
                maxRenderers=Math.Max(maxRenderers,Seen().Count());
                if(output!=null)Write(output,frame,armor.Pests,ally.shield,ally.bugs);
            }
            Check(DustPitScene.Floor(out var pos,out _,out var width)&&width>=5.6f*1.6f/.72f,"镜头覆盖");
            ally.Model.SpriteRender.enabled=false;ally.Model.transform.position=new Vector3(1,2,0);
            CurrentGame.BattleCam.orthographicSize=3.8f;
            Battle.Field.Tick();
            Check(Seen().First(s=>s.sprite.rect.width==256).transform.parent.position.x==1,"临时换姿仍跟随");
            Check(DustPitScene.Floor(out var p,out _,out float w)&&w==width&&p.x==pos.x,"推拉不挪地面");
            ally.Model=new Model();Battle.Field.Tick();
            Check(Seen().Count(s=>s.sprite.rect.width==256)==1,"换模型只留一层血幕");
            ally.dead=true;Battle.Field.Tick();Check(!Seen().Any(s=>s.sprite.rect.width==256),"离场清盾");
            var late=new BattleRole{CurFightContent=f,bugs=31,shield=10};
            Battle.Field.Infested(late);Battle.Field.Tick();Time.time+=.45f;Battle.Field.Tick();
            Check(Flies("攻击")==4&&!Seen().Any(s=>s.sprite.rect.width==256),"中途入场只显示害虫，其他来源的盾不显示血幕");
            late.bugs=0;Battle.Field.Tick();Time.time+=.45f;Battle.Field.Tick();
            Check(Flies("攻击")==0,"未领盾者清除攻击害虫");
            Battle.Field.Clear(new BattleFightContent());Check(Seen().Any(),"其他战斗不误清");
            f.live=false;Battle.Field.Tick();Check(!Seen().Any(),"退场清空");
            f.live=true;Battle.Field.Emperor(boss);Battle.Field.Tick();Battle.Field.Clear(f);
            Check(!Seen().Any(),"重开清空");
            Console.WriteLine($"常驻效果 {checks} 项通过，模拟 240 帧，双人场景同时绘制峰值 {maxRenderers} 个精灵");
        }
    }
}
