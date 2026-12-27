using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using BattleSkillEvent;
using Game;
using Game.SkillData;
using GamePlayEvent;
using HarmonyLib;
using MOD;
using Newtonsoft.Json;
using UnityEngine;
using BusCombat;
using B = BusCombat.BattleStatus;
using Rng = UnityEngine.Random;

namespace RienPartner
{
    internal static partial class Rien
    {
        static partial class Aura {
            sealed class View {
                public Stage Stage;
                public SpriteRenderer Star,Face,Glow;
                public ShinGlow Shin;
                public SpriteRenderer HeartTarget;
                public bool UseLegacyHeart;
                public ReadyFlame Ready;
                public RoofLights Lights;
                public SpriteRenderer FacingBody;
                public bool OriginalFlip,AppliedFlip,Launching;
                public Sprite FacePose;
                public float FaceHeight,FaceSince;
                public readonly Readout Received=new(),Completed=new();
                public Vector3 MovingFeet;
                public float Next;
                public int Seed;
                public bool Moving,Initialized;
                public Vector3 Eye,Prev;
                public readonly List<Petal> Petals=new();
                public void Dispose(){
                    Stage?.Close();Stage=null;
                    RestoreFacing(this);
                    Ready?.Dispose();Ready=null;
                    ReleaseHeart(this);
                    Lights?.Dispose();Lights=null;
                    Received.Dispose();Completed.Dispose();
                    if(Star!=null)Drop(Star.gameObject);
                    if(Face!=null)Drop(Face.gameObject);
                    foreach(var p in Petals)if(p.S!=null)Drop(p.S.gameObject);
                }
            }
            sealed class Petal{
                public SpriteRenderer S;
                public Vector3 From;
                public float Start,Size,Phase;
            }
            static readonly Dictionary<BattleRole,View> Views=new();
            static readonly Sprite[] Arts=new Sprite[15];
            static Quaternion ScreenRotation(){
                var camera=BattleHelper.BattleCam;
                if(camera==null)camera=Camera.main;
                return camera!=null?camera.transform.rotation:Quaternion.identity;
            }
            // 原生待机图经 partner_frames 翻成朝右，分镜 11、12 和共用墨焰的原图朝左。
            // 用相机的右轴量方向，并把阵位父节点的翻转算入原生精灵的 flipX。
            static int PositionSide(SpriteRenderer body,SpriteRenderer target,Vector3 right){
                bool positive=Vector3.Dot(body.transform.TransformVector(Vector3.right),right)>0f;
                int fallback=positive==body.flipX?1:-1;
                return target==null?fallback:RienMoves.Side(Vector3.Dot(Foot(body)-Foot(target),right),fallback);
            }
            static void RestoreFacing(View v){
                if(v.FacingBody!=null&&v.FacingBody.flipX==v.AppliedFlip)v.FacingBody.flipX=v.OriginalFlip;
                v.FacingBody=null;
            }
            static void Face(View v,SpriteRenderer body,int side,Vector3 right){
                if(v.FacingBody!=body){
                    RestoreFacing(v);v.FacingBody=body;v.OriginalFlip=body.flipX;
                }
                bool positive=Vector3.Dot(body.transform.TransformVector(Vector3.right),right)>0f;
                body.flipX=v.AppliedFlip=RienMoves.BodyFlip(side,positive);
            }
            internal static int FaceTarget(BattleRole x,BattleRole y){
                var body=Body(x);var target=Body(y);
                if(body==null||target==null)return -1;
                var view=Get(x);
                // 武器分镜的人物层相对当前靶位排序，心光换靶时一起调整前后层。
                view.HeartTarget=view.Stage==null?null:target;
                var right=(view.Stage?.Rotation??ScreenRotation())*Vector3.right;
                int side=view.Stage?.Side(y,target,right)??PositionSide(body,target,right);
                Face(view,body,side,right);
                return side;
            }
            static View Get(BattleRole role){
                if(!Views.TryGetValue(role,out var v))Views.Add(role,v=new View());
                return v;
            }
            public static void Track(BattleRole x)=>Get(x);
            public static void HideCharge(BattleRole x){
                if(Views.TryGetValue(x,out var v))v.Ready?.Hide();
            }
            public static void Remove(BattleRole role){
                if(Views.TryGetValue(role,out var v)){v.Dispose();Views.Remove(role);}
            }
            public static void ClearAll(){
                Film.ClearCache();
                RoofLights.ReleaseArt();
                foreach(var v in Views.Values)v.Dispose();
                Views.Clear();
                for(int i=0;i<Flames.Length;i++)if(Flames[i]!=null){Drop(Flames[i].texture);Drop(Flames[i]);Flames[i]=null;}
                for(int i=0;i<Arts.Length;i++)if(Arts[i]!=null){Drop(Arts[i].texture);Drop(Arts[i]);Arts[i]=null;}
            }
            internal static int UnlockTier(BattleRole x)=>
                Layers(x,Unlock+2)>0?3:Layers(x,Unlock+1)>0?2:Layers(x,Unlock)>0?1:0;
            internal static Sprite Art(int id){
                if(Arts[id]!=null)return Arts[id];
                if(id==0)return Arts[id]=Seal.Target();
                var tex=new Texture2D(100,100,TextureFormat.RGBA32,false);
                tex.wrapMode=TextureWrapMode.Clamp;
                if(id>=4){
                    using var data=Open("unlock"+(id-3)+".png");using var buffer=new MemoryStream();
                    data.CopyTo(buffer);
                    ImageConversion.LoadImage(tex,buffer.ToArray(),true);
                    return Arts[id]=SpriteOf(tex,new Vector2(.5f,.5f),tex.width);
                }
                if(id==3){
                    using var data=Open("addiction.png");using var buffer=new MemoryStream();data.CopyTo(buffer);
                    ImageConversion.LoadImage(tex,buffer.ToArray(),true);
                    // 直接使用参考图的脸部三角网，沿额发、耳前和下颌收边，头发仍用原生待机帧。
                    var face=Sprite.Create(tex,new Rect(146,tex.height-164,36,40),new Vector2(.5f,.5f),40,0,SpriteMeshType.FullRect);
                    Vector2 P(float x,float y)=>new(x-146,164-y);
                    Vector2[] v={P(164,144),P(147,145),P(147,137),P(148,132),P(151,128),
                        P(156,126),P(163,125),P(168,129),P(174,136),P(178,137),P(180,143),
                        P(178,151),P(173,158),P(166,162),P(158,163),P(152,159),P(149,155),P(147,151)};
                    var triangles=new ushort[(v.Length-1)*3];
                    for(int k=1;k<v.Length;k++){
                        triangles[3*k-2]=(ushort)k;
                        triangles[3*k-1]=(ushort)(k==v.Length-1?1:k+1);
                    }
                    face.OverrideGeometry(v,triangles);
                    return Arts[id]=face;
                }
                var pixels=new Color32[10000];
                for(int j=0;j<10000;j++){
                    float x=(j%100-49.5f)/50,y=(j/100-49.5f)/50;
                    Color c;
                    if(id==1){
                        float r=(x+.08f*y*y)*2.5f/(1+.42f*y);
                        c=Color.Lerp(new Color(.03f,.34f,1),new Color(.75f,1,1),.48f+.5f*y);
                        c.a=Mathf.Clamp01((.91f-y*y-r*r)*8);
                    }else{
                        float r=Mathf.Abs(Mathf.Sqrt(x*x*15+y*y*1.3f)-1);
                        c=Color.Lerp(new Color(1,.96f,.61f),new Color(1,.64f,.03f),Mathf.Clamp01(r*6));
                        c.a=Mathf.Clamp01((.22f-r)*19)+.14f*Mathf.Clamp01(1-r*2);
                    }
                    pixels[j]=c;
                }
                tex.SetPixels32(pixels);tex.Apply(false,true);
                return Arts[id]=SpriteOf(tex,new Vector2(.5f,.5f));
            }
            static void Emit(View v,SpriteRenderer body,Vector3 point,float h,int tier){
                var p=v.Petals.Find(e=>Time.time-e.Start>1.38f);
                if(p==null){
                    if(v.Petals.Count>=42)return;
                    p=new Petal{S=Layer(body,"petal",7)};v.Petals.Add(p);
                }
                p.S.enabled=true;
                p.Start=Time.time;p.Phase=++v.Seed*2.39996f;p.Size=h*(.034f+.012f*Mathf.Cos(p.Phase))*(1.84f+.16f*tier);
                // 复用同一拖尾池，每隔几片点亮相应解放图案。已经离身的花瓣自然落完。
                bool gleam=v.Seed%(7-tier)==0;
                p.S.sprite=Art(gleam?3+tier:1);
                if(gleam)p.Size=h*(.076f+.017f*tier);
                p.From=point+new Vector3(.29f*Mathf.Sin(p.Phase),.13f*Mathf.Cos(2*p.Phase),0)*h;
            }
            // 从本次成瘾待机的第一帧起计时，呼吸换帧和 Furioso 墨焰不重置停留时间。
            static float FaceAlpha(float elapsed){
                const float fade=.25f,hold=1.5f,rest=.5f;
                float t=Mathf.Repeat(elapsed,fade*2+hold+rest);
                if(t<fade)return Mathf.SmoothStep(0f,1f,t/fade);
                if(t<fade+hold)return 1f;
                return Mathf.SmoothStep(1f,0f,(t-fade-hold)/fade);
            }
            static void RenderCharge(BattleRole x,View v,SpriteRenderer body,Vector3 foot,float h){
                var state=Mine(x)?StateFor(x):null;
                // 终局跳过常规行动。对手和蓄力时段由对决指定，不读上轮动作、技能快照或动画名。
                if(state?.Roof is {FinalRound:>=0}){
                    var duel=Board;
                    if(duel!=null&&duel.Boss==x&&duel.Charging&&Alive(duel.Lead)&&
                        body.enabled&&body.gameObject.activeInHierarchy&&!BusCinema.Playing){
                        bool faceLeft=FaceTarget(x,duel.Lead)<0;
                        (v.Ready??=new ReadyFlame()).Show(body,foot,h,faceLeft);
                    }else v.Ready?.Hide();
                    return;
                }
                bool idle=state!=null&&!v.Moving&&body.enabled&&IsIdle(x.Model?.SpriteAnim?.CurrentPlayAnimKey);
                int actionId=x.CurrentBehaviourData?.IsRunning==true?x.CurrentBehaviourData.BattleSkillData?.Id??-1:0;
                var selected=actionId is >=First and <Replica?x.CurrentBehaviourData.Targets?.Find(t=>Enemy(x,t)):null;
                var focus=state?.CounterFocus??selected??state?.Target;
                if(idle&&!state.Running&&Alive(focus)&&(actionId==0||state.CounterFocus!=null||Skill(actionId)))
                    FaceTarget(x,focus);
                if(idle&&state.Ready&&!state.Running&&(actionId==0||actionId is >=Replica and <=Last)){
                    bool flip=PositionSide(body,Body(focus),ScreenRotation()*Vector3.right)<0;
                    (v.Ready??=new ReadyFlame()).Show(body,foot,h,flip);
                }else if(v.Ready!=null&&!v.Launching){
                    if(state?.Ready==true)v.Ready.Hide();
                    else {v.Ready.Dispose();v.Ready=null;}
                }
            }
            static void Render(BattleRole x,View v){
                var body=Body(x);
                if(!Alive(x)){Remove(x);return;}
                // 首轮进场和切姿势时渲染器可能晚到一帧，保留已经派发的指令。
                if(body==null||body.sprite==null){v.Ready?.Hide();v.Lights?.Hide();HideHeart(v);return;}
                var foot=Foot(body);float h=body.bounds.size.y;
                if(h<=.01f){v.Ready?.Hide();v.Lights?.Hide();HideHeart(v);return;}
                bool blade=x.IsAlly&&HasBlade(x), crown=x.IsAlly&&HoldsCrown(x);
                if((blade||crown)&&body.isVisible&&body.enabled&&!BusCinema.Playing)
                    (v.Lights??=new RoofLights()).Render(body,foot,h,blade,crown);
                else v.Lights?.Hide();
                var eye=v.Moving?v.Eye:foot+Vector3.up*h*.85f;
                var origin=v.Moving?v.MovingFeet:foot;
                v.Received.Render(origin,h,false);
                v.Completed.Render(origin,h,true);
                if(Layers(x,Mark)!=0){
                    if(v.Star==null){v.Star=Layer(body,"target",8);v.Star.sprite=Art(0);}
                    v.Star.enabled=true;v.Star.transform.position=foot+Vector3.up*h*.59f;
                    v.Star.transform.localScale=Vector3.one*h*(.535f+.035f*Mathf.Sin(5*Time.time))*(2f/3f);
                    v.Star.transform.rotation=Quaternion.Euler(0,0,8*Mathf.Sin(Time.time*2));
                }else if(v.Star!=null)v.Star.enabled=false;
                RenderCharge(x,v,body,foot,h);
                if(!Mine(x)){ReleaseHeart(v);return;}
                HeartEffect(v,body,origin,h,Layers(x,Heart)>0,x.Model.Trans_Base);
                if(IsAddicted(x)&&!v.Moving&&IsIdle(x.Model?.SpriteAnim?.CurrentPlayAnimKey)){
                    if(v.Face==null||!v.Face.enabled)v.FaceSince=Time.time;
                    if(v.Face==null){v.Face=Layer(body,"addiction",4);v.Face.sprite=Art(3);}
                    // partner_frames 的左脸原图在导出时已水平翻转。按同一张图的脚点和呼吸帧定位。
                    if(v.FacePose!=body.sprite){
                        v.FacePose=body.sprite;
                        string key=body.sprite.name;
                        int.TryParse(key.Substring(key.LastIndexOf('_')+1),out int n);
                        float dip=(1-Mathf.Cos(n*Mathf.PI/12f))*457f*.013f;
                        v.FaceHeight=(457+3-88-dip)/469f;
                    }
                    v.Face.enabled=true;
                    v.Face.transform.rotation=ScreenRotation();
                    v.Face.flipX=PositionSide(body,null,v.Face.transform.right)<0;
                    v.Face.sortingOrder=body.sortingOrder+4;
                    v.Face.transform.position=foot+Vector3.up*(h*v.FaceHeight);
                    v.Face.transform.localScale=Vector3.one*(h*94f/469f);
                    v.Face.color=new Color(1,1,1,FaceAlpha(Time.time-v.FaceSince));
                }else if(v.Face!=null)v.Face.enabled=false;
                int tier=UnlockTier(x);
                if(tier>0){
                    float step=.29f-.045f*tier;
                    int n=v.Initialized?Mathf.Min(6+3*tier,Mathf.FloorToInt(Vector3.Distance(v.Prev,eye)/(h*step))):0;
                    for(int i=0;i<n;i++)Emit(v,body,Vector3.Lerp(v.Prev,eye,(i+.5f)/n),h,tier);
                    if(v.Next<=Time.time){Emit(v,body,eye,h,tier);v.Next=Time.time+(.247f-.054f*tier);}
                }
                v.Prev=eye;v.Initialized=tier>0;
                foreach(var p in v.Petals){
                    float t=Time.time-p.Start;
                    if(t>1.38f){p.S.enabled=false;continue;}
                    float a=p.Phase+t*4;
                    p.S.transform.position=p.From+h*new Vector3(.14f*Mathf.Sin(a)+.15f*t,.08f*t-.48f*t*t,0);
                    bool sparkle=p.S.sprite!=Arts[1];
                    p.S.transform.localScale=sparkle?Vector3.one*p.Size:new Vector3(.65f+.51f*Mathf.Sin(a),1,1)*p.Size;
                    p.S.transform.rotation=Quaternion.Euler(0,0,(sparkle?12f:95f)*Mathf.Cos(a));
                    p.S.color=new Color(1,1,1,Mathf.Clamp01((1.38f-t)*2)*.93f);
                }
            }
            public static void Tick(){
                if(Views.Count==0)return;
                if(!BattleHelper.IsInBattle){ClearAll();return;}
                foreach(var pair in Views.ToArray())Render(pair.Key,pair.Value);
            }
        }
    }
}
