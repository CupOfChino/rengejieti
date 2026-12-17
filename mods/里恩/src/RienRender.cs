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
using UnityEngine.Rendering;
using BusCombat;
using B = BusCombat.BattleStatus;
using Rng = UnityEngine.Random;

namespace RienPartner
{
    internal static partial class Rien
    {
        internal static void Tick()=>Aura.Tick();
        static partial class Aura {
            sealed class ClipInfo{
                public string filename {get;set;}
                // 普通分镜有两套独立的人物轨。准备段的墨焰由 ReadyFlame 提供。
                public string[] mask {get;set;}
                public string[] open {get;set;}
                public int[][] maskOffset {get;set;}
                public int[][] openOffset {get;set;}
                public int[] Offset(bool unmasked,int frame)=>(unmasked?openOffset:maskOffset)[frame];
                public string[] Poses(bool unmasked)=>unmasked?open:mask;
                public int hit {get;set;}
                public int count {get;set;}
                public float zoom {get;set;}=1f;
                public int inkFrames {get;set;}
                public bool wide {get;set;}
                public bool left {get;set;}
                public float x {get;set;}
                public float y {get;set;}
                public int[][] track {get;set;}
            }
            static ClipInfo[] clips;
            static Stream Open(string file)=>typeof(Rien).Assembly.GetManifestResourceStream("Rien.Show."+file)
                ??throw new FileNotFoundException(file);
            static ClipInfo Meta(int index){
                if(clips==null){
                    using var r=new StreamReader(Open("sequence.json"));
                    clips=JsonConvert.DeserializeObject<ClipInfo[]>(r.ReadToEnd());
                }
                return clips[RienMoves.Source(index)];
            }
            internal static bool Crosses(int index){
                var clip=Meta(index);
                return RienTiming.Crossing.Crosses(index,clip.track,clip.x);
            }
            // 12 使用导入的人物层，工程没有精灵轨。冲步脚点按第 124..132 帧的位移对齐。
            static readonly int[] ReplicaStep={0,-2,-7,-15,-26,-39,-55,-69,-82};
            static void Drop(UnityEngine.Object o){if(o!=null)UnityEngine.Object.Destroy(o);}
            // 分镜脱离角色层级绘制，使用目标对外的排序值。原生阵位和目标本体不用改，前排仍可遮住后排。
            static (int layer,int order) Depth(SpriteRenderer target){
                var depth=(target.sortingLayerID,target.sortingOrder);
                for(var node=target.transform;node!=null;node=node.parent){
                    if(!node.TryGetComponent(out SortingGroup group)||!group.enabled)continue;
                    depth=(group.sortingLayerID,group.sortingOrder);
                    if(group.sortAtRoot)break;
                }
                return depth;
            }
            static void Sort(SpriteRenderer r,(int layer,int order) depth,int offset){
                if(r==null)return;
                int n=Mathf.Clamp(depth.order+offset,short.MinValue,short.MaxValue);
                if(r.sortingLayerID!=depth.layer)r.sortingLayerID=depth.layer;
                if(r.sortingOrder!=n)r.sortingOrder=n;
            }
            static SpriteRenderer Layer(SpriteRenderer root,string name,int order){
                var go=new GameObject("Rien."+name);
                go.layer=root.gameObject.layer;
                var r=go.AddComponent<SpriteRenderer>();
                Sort(r,Depth(root),order);
                return r;
            }
            static Sprite SpriteOf(Texture2D t,Vector2 pivot,float ppu=100f)=>
                Sprite.Create(t,new Rect(0,0,t.width,t.height),pivot,ppu,0,SpriteMeshType.FullRect);
            static Sprite StageLayer(Texture2D tex,int row,Vector2 pivot,float ppu)=>
                Sprite.Create(tex,new Rect(0,row*288,480,288),pivot,ppu,0,SpriteMeshType.FullRect);
            static Texture2D ShowTexture()=>new Texture2D(2,2,TextureFormat.RGBA32,false){
                filterMode=FilterMode.Bilinear,wrapMode=TextureWrapMode.Clamp
            };
            static Vector3 Foot(SpriteRenderer r)=>new Vector3(r.bounds.center.x,r.bounds.min.y,r.bounds.center.z);
            static SpriteRenderer Body(BattleRole role)=>role?.Model==null?null:role.Model.SpriteRender;
            internal static Task Unmask(BattleRole x)=>Show(x,null,10,0,0,null);
            // 人物用原速 4/3，刀光用瓦伦希娜的 5/3。以命中帧对齐，最远相差两帧，
            // 让前摇和收势仍能跟住跨身位移。非攻击分镜没有命中点，保持原同步。
            internal static int EffectFrame(int frame,int hit,int count){
                if(hit<0)return frame;
                int gap=frame-hit;
                int delta=Math.Min(Math.Min(Math.Abs(gap)/4,2),Math.Min(frame,count-1-frame));
                return frame+Math.Sign(gap)*delta;
            }
            const float AttackFps=40f;
            static void ReleaseFilm(Film reader,Texture2D tex,SpriteRenderer movie,SpriteRenderer rear){
                reader?.Dispose();
                if(rear!=null)Drop(rear.sprite);
                if(movie!=null){movie.gameObject.SetActive(false);Drop(movie.sprite);Drop(movie.gameObject);}
                Drop(tex);
            }
            // 原分镜末尾只剩前后两层墨。沿用同一条帧流，留在落点淡出，不占用下一段动作。
            static async Task FinishInk(View view,BattleRole x,ClipInfo clip,Film reader,int frame,
                Texture2D tex,SpriteRenderer movie,SpriteRenderer rear){
                try{
                    float start=Time.time;
                    while(movie!=null&&rear!=null&&BattleHelper.IsInBattle&&!BattleHelper.GameOptionIsBreak&&
                          Views.TryGetValue(x,out var active)&&active==view){
                        float elapsed=(Time.time-start)*AttackFps;
                        int tail=(int)(elapsed+.0001f);
                        if(tail>=clip.inkFrames)break;
                        int next=clip.count+tail;
                        if(next>frame){reader.Draw(tex,next);frame=next;}
                        movie.color=rear.color=new Color(1,1,1,Mathf.SmoothStep(1,0,elapsed/clip.inkFrames));
                        await Task.Yield();
                    }
                }catch(Exception e){Plugin.Warn("收墨 "+clip.filename+" 中断 "+e.Message);}
                finally{
                    // Unity 的 Destroy 在帧末生效，到时先停止显示。
                    ReleaseFilm(reader,tex,movie,rear);
                }
            }
            internal static async Task Show(BattleRole x,BattleRole y,int index,int rings,int side,Func<Task> contact,
                CombatMotion.Actor motion=null,int following=-1,bool chain=false,bool missed=false){
                using var track=Sound.Track(x,RienMoves.AudioId(index),false,RienMoves.StartFrame(index)/30f);
                // 盘镰与补刀共享一次随机组选取。前半只反馈，补刀才结算本段。
                if(index==19){
                    await PlayPart(x,y,19,rings,side,contact==null?null:RecoilOnly,motion,following,chain,track);
                    if(!Alive(x)||!Alive(y)||BattleHelper.GameOptionIsBreak||!BattleHelper.IsInBattle||
                        motion!=null&&!motion.IsCurrent)return;
                    index=43;
                    chain=true;
                }
                await PlayPart(x,y,index,rings,side,contact,motion,following,chain,track,missed);
            }
            static async Task PlayPart(BattleRole x,BattleRole y,int index,int rings,int side,Func<Task> contact,
                CombatMotion.Actor motion,int following,bool chain,Sound.Channel track,bool missed=false){
                var actor=Body(x);var target=Body(y);
                if(actor==null||actor.sprite==null||actor.bounds.size.y<.01f||y!=null&&target==null){
                    if(contact!=null)await contact();
                    return;
                }
                bool launch=index is 11 or 12;
                bool handoff=index==9;
                var anchor=target==null||launch?actor:target;
                var fx=Get(x);
                var stage=fx.Stage;
                var rotation=stage?.Rotation??ScreenRotation();
                var right=rotation*Vector3.right;
                var up=rotation*Vector3.up;
                int currentSide=stage!=null&&target!=null?stage.Side(y,target,right):PositionSide(actor,target,right);
                int hitSide=side;
                bool hide=stage?.Hidden??actor.forceRenderingOff;
                var height=stage?.Height??actor.bounds.size.y;
                float unit=height/184f;
                var rootOffset=stage?.Offset??(x.Model.transform.position-Foot(actor));
                var clip=Meta(index);
                int duration=RienTiming.Frames(index,clip.count);
                var crossing=contact!=null&&target!=null?RienTiming.Crossing.Find(index,clip.track,clip.x):null;
                float end=crossing?.End??duration;
                bool space=crossing!=null&&RienTiming.SpaceCut(index);
                var beats=RienTiming.Beats(index);
                int beat=0,first=beats.Length==0?-1:beats[0];
                var reaction=target!=null&&contact!=null&&first>=0?new Response(y,index,duration,height,right,up):null;
                float reach=RienTiming.Push(index);
                // 只取一次镜头原点。被击退的目标不能把整张分镜、攻击者一起拖走。
                var origin=stage?.LastFoot??Foot(actor);
                var aim=target==null?origin:stage?.Ground(y,target)??Foot(target);
                var point=handoff||launch?origin:aim;
                // 长柄先从中距离起手。靶心随后沿刃方向退到原片的完整刃距。
                var destination=point;
                point-=right*(side*reach*unit);
                if(handoff){
                    var next=Meta(following);
                    float distance=Mathf.Abs(StartX(following,next))-RienTiming.Push(following);
                    if(RienTiming.Placement(following)>0)distance+=40;
                    destination=aim+right*(side*distance*unit);
                }
                // 突刺的底片后景装刃光和靶闪，前景装墨，盖过运行时的锋线与尖光（7、8）。
                bool pierce=RienTiming.Pierce(index);
                var movie=Layer(anchor,"clip",pierce?9:3);
                // 分镜本身在镜头平面上，阵位的旋转和缩放只作用于原生模型。
                movie.transform.rotation=rotation;
                var tex=ShowTexture();
                SpriteRenderer rear=null,person=null,cut=null,spark=null;
                Texture2D bodyTex=null;
                Film reader=null;
                string previousPose=null;
                var ring=new SpriteRenderer[rings];
                ReadyFlame prep=index==12?new ReadyFlame():null;
                bool played=false,leavingInk=false,holding=false;
                StrikeLight light=null;
                ContactFlash flash=null;
                RienRift rift=null;
                Task impact=null;
                try{
                    if(RienTiming.Slash(index)>=0){
                        cut=Layer(anchor,"diagonal",4);cut.sprite=CutArt();cut.enabled=false;
                    }
                    bool flip=launch?side<0:handoff||side==0?currentSide>0:RienMoves.Flip(RienMoves.Side(StartX(index,clip),1),side);
                    if(StrikeLight.Supports(index))light=new StrikeLight(anchor,index);
                    if(space)rift=RienRift.Create();
                    else if(crossing!=null)flash=new ContactFlash(anchor,RienTiming.Pierce(index));
                    if(launch)fx.Launching=true;
                    movie.flipX=flip;
                    for(int j=0;j<rings;j++){
                        ring[j]=Layer(actor,"shin",5);ring[j].sprite=Art(2);
                    }
                    bool open=Unmasked(x);
                    // 10 是一条完整的戴面具到摘面具过渡轨。进入演出时状态已经变成伤口。
                    var poses=clip.Poses(index!=10&&open);
                    bool split=!launch;
                    var pivot=new Vector2((launch?ReadyFlame.FootX(index==11):clip.x)/800f,1-clip.y/480f);
                    float ppu=288f/(480f*unit);
                    const int resolution=4;
                    var frameOrigin=clip.wide?new Vector2(336,160):new Vector2(pivot.x*480,(1-pivot.y)*288);
                    // 与编辑器的 body 锚点一致。目标胸口不动，人物和望继续沿用脚点与原比例。
                    float zoom=clip.zoom*(beats.Length==1&&RienTiming.SingleThrust(index,0)?1.16f:1);
                    var fxPivot=pivot+Vector2.up*(93f/480f*(1f-1f/zoom));
                    float fxPpu=ppu/zoom;
                    if(split){
                        if(poses==null||poses.Length!=clip.count)throw new InvalidDataException("人物轨 "+index);
                        // 两层特效和人物使用同一翻转，人物脚点单独按世界坐标定位。
                        rear=Layer(anchor,pierce?"thrust-light":"ink-back",pierce?1:-1);
                        person=Layer(anchor,"pose",0);
                        // 所有分镜的人物沿用原生待机材质和染色。前后两层特效仍用各自材质。
                        person.sharedMaterial=actor.sharedMaterial;
                        person.color=actor.color;
                        rear.transform.SetParent(movie.transform,false);
                        person.transform.SetParent(movie.transform,false);
                        rear.flipX=person.flipX=flip;
                        bodyTex=ShowTexture();
                    }
                    // 横扫的靶闪独立于墨迹和刃弧。与其余两层共用同一帧纹理。
                    bool sweep=RienTiming.Sweep(index);
                    if(sweep){
                        spark=Layer(anchor,"sweep-hit",4);
                        spark.flipX=flip;
                        spark.transform.rotation=rotation;
                        spark.transform.position=aim;
                    }
                    reader=new Film(Open(clip.filename),split,sweep);
                    if(reader.Packed)tex.Reinitialize(480,576);
                    int frame=-1,effectFrame=-1;
                    int start=RienMoves.StartFrame(index);
                    int placement=RienTiming.Placement(index);
                    if(chain){
                        float startDistance=Mathf.Abs(StartX(index,clip))-reach;
                        float lastDistance=side*Vector3.Dot(origin-aim,right)/unit;
                        placement=RienTiming.LinkFrames(index,Mathf.Abs(lastDistance-startDistance));
                    }
                    float cursor=start-placement;
                    bool synced=RienTiming.Fast(index)||RienTiming.Travel(index)||clip.wide||beats.Length>1||RienTiming.Slash(index)>=0;
                    float previousSample=-1;
                    while((cursor<end||beat<beats.Length)&&actor!=null&&movie!=null&&(anchor!=null||space&&played)&&(motion==null||motion.IsCurrent)&&Alive(x)&&BattleHelper.IsInBattle&&!BattleHelper.GameOptionIsBreak){
                        // cursor 是整段时间，local 控制人物、打点和声音。
                        bool placing=cursor<0;
                        float local=placing?0:crossing?.Frame(cursor)??cursor;
                        if(placement>0)movie.enabled=rear.enabled=!placing;
                        if(sweep)spark.enabled=!placing;
                        int next=Math.Min(duration-1,(int)local);
                        // 不论渲染帧率，所有打点至少显示一帧。接触帧后不在下一帧突跳追赶。
                        if(beat<beats.Length&&next>beats[beat]){
                            next=beats[beat];
                            if(!space){
                                local=next+.3f;
                                cursor=crossing?.When(local)??local;
                            }
                        }
                        float sample=beat<beats.Length&&next==beats[beat]?next:local;
                        float flashAge=crossing==null?-1:cursor-crossing.PauseAt;
                        float cutAge=flashAge-RienTiming.StopFrames;
                        float sourceTime=RienTiming.SourceTime(index,sample);
                        float lightTime=crossing?.EffectTime(cursor,sample)??sample;
                        float original=space?RienTiming.InkTime(sourceTime,first):
                            lightTime==sample?sourceTime:RienTiming.SourceTime(index,lightTime);
                        original=Mathf.Min(clip.count-1+(space?clip.inkFrames:0),original);
                        int effect=synced?(int)original:EffectFrame(next,first,clip.count);
                        if(!placing)track?.Step(RienTiming.AudioTime(index,cursor,Mathf.Min(clip.count-1,synced?sourceTime:effect)));
                        if(effect!=effectFrame||reader.Packed&&synced&&original!=previousSample){
                            reader.Draw(tex,effect,synced?original-effect:0);
                            previousSample=original;
                            effectFrame=effect;
                            if(movie.sprite==null){
                                // PNG 上半为后景，Unity 的纹理坐标由下向上。
                                int row=sweep?1:0;
                                movie.sprite=StageLayer(tex,row,fxPivot,fxPpu);
                                if(split)rear.sprite=StageLayer(tex,row+1,fxPivot,fxPpu);
                                if(sweep)spark.sprite=StageLayer(tex,0,fxPivot,fxPpu);
                            }
                        }
                        // 收刀后减慢墨尾，和刀光一起退尽。连刺收腕时收走上一刺残留的亮线。
                        if(space||index==3){
                            float alpha=space?RienTiming.Remaining(cutAge):
                                1-.95f*RienTiming.Ease((local-18)/4)*(1-RienTiming.Ease((local-29)/4));
                            movie.color=rear.color=new Color(1,1,1,alpha);
                            movie.enabled=rear.enabled=alpha>0;
                        }
                        int poseFrame=RienTiming.Pose(index,next);
                        int poseClip=RienTiming.PoseClip(index,next);
                        var body=poseClip==index?clip:Meta(poseClip);
                        if(next!=frame){
                            frame=next;
                            // 前半留在上一击收脚处。第六帧收臂换侧，落点与下一招第 0 帧完全重合。
                            if(handoff&&frame>=6){
                                point=destination;
                                movie.flipX=person.flipX=rear.flipX=flip=side>0;
                            }
                            bool unmasked=index!=10&&open;
                            string name=split?body.Poses(unmasked)[poseFrame]:null;
                            if(split&&name!=previousPose){
                                using var source=Open("poses."+name);
                                using var block=new BinaryReader(source);
                                // 人物轨保留约 442 像素身高。裁掉透明边缘，贴图尺寸会随姿势变化。
                                Drop(person.sprite);
                                if(!ImageConversion.LoadImage(bodyTex,block.ReadBytes(checked((int)source.Length)),false))
                                    throw new InvalidDataException(name);
                                person.sprite=SpriteOf(bodyTex,new Vector2(.5f,.5f),ppu*resolution);
                                previousPose=name;
                            }
                            actor.forceRenderingOff=true;
                            stage?.Release();
                        }
                        // 人物纹理只在换姿时换。平移、原生模型、眼部与望按实际渲染时间共同插值。
                        int[] path=body.track[poseFrame];
                        float horizontal=flip?-unit:unit;
                        float sourceX=path.Length>=2?path[0]-pivot.x*800f:0;
                        float drawX=RienTiming.Travel(index)||clip.wide?
                            RienTiming.Position(index,clip.track,clip.x,local):sourceX;
                        if(!space&&crossing!=null&&cursor>=crossing.PauseAt&&cursor<crossing.Resume)drawX=0;
                        if(index==12)drawX+=ReplicaStep[frame-start];
                        var feet=point+right*(drawX*horizontal);
                        if(placing){
                            // 换手在刃距外收脚。只放起手姿势，沿固定地线滑入，最后两帧站稳再出刃。
                            float offset=Vector3.Dot(origin-feet,right)/unit;
                            if(!chain&&Mathf.Abs(offset)>90)offset=side*40;
                            feet+=right*(unit*offset*(1-RienTiming.Ease((placement+cursor)/(placement-2))));
                        }
                        // 人物以原切图的脚底贴地。刺剑上挑由自身姿势完成，整张图不绕脚旋转。
                        Vector3 At(int k)=>feet+rotation*new Vector3((path[k]-path[0])*horizontal,(clip.y-path[k+1])*unit,0);
                        fx.Eye=path.Length>=2?At(0):feet+up*height*.86f;
                        fx.MovingFeet=feet;
                        if(stage!=null)stage.LastFoot=feet;
                        int facing=side;
                        if(target!=null){
                            int actual=launch?side:handoff?(frame<6?currentSide:side):
                                RienMoves.Side(Vector3.Dot(feet-point,right),side);
                            facing=placing?side:RienTiming.AttackSide(index,side,actual,frame);
                            Face(fx,actor,facing,right);
                            if(beat<beats.Length&&frame==beats[beat])hitSide=facing;
                        }
                        motion?.Move(feet+rootOffset);
                        var mark=reach>0?aim:point;
                        var advance=right*(-side*unit*(crossing?.EffectAdvance(cursor)??0));
                        float arc=RienTiming.ArcOffset(index,local,drawX,clip.track,clip.x);
                        movie.transform.position=mark+advance+right*(arc*horizontal);
                        if(index==14&&frame<6)
                            movie.transform.position+=right*((drawX-(clip.track[frame][0]-clip.x))*horizontal);
                        if(person!=null){
                            person.flipX=flip;
                            person.transform.rotation=rotation;
                            if(anchor!=null){
                                var depth=Depth(anchor);
                                Sort(person,depth,0);Sort(movie,depth,pierce?9:3);
                                Sort(rear,depth,pierce?1:-1);Sort(spark,depth,4);Sort(cut,depth,4);
                            }
                            var trim=body.Offset(index!=10&&open,poseFrame);
                            float dx=(trim[0]+bodyTex.width*.5f)/resolution-frameOrigin.x;
                            float dy=frameOrigin.y-(trim[1]+bodyTex.height*.5f)/resolution;
                            person.transform.position=(clip.wide?fx.Eye:feet-right*(sourceX*horizontal))
                                +(right*(flip?-dx:dx)+up*dy)/ppu;
                        }
                        if(cut!=null)PaintCut(cut,index,local,facing,mark+up*(height*.52f),rotation,height);
                        var chest=aim+up*(height*.52f);
                        flash?.Paint(flashAge,side,chest,rotation,height);
                        light?.PaintCharge(local,fx.Eye,rotation,horizontal,unit);
                        light?.Paint(lightTime,side,chest+advance,rotation,height,flashAge);
                        if(rift!=null)rift.Paint(BattleHelper.BattleCam??Camera.main,chest,feet+up*(height*.52f),rotation,height,side,cutAge,flashAge);
                        if(launch){
                            float alpha=1f-Mathf.SmoothStep(0,1,(frame-start)/5f);
                            if(alpha>0)fx.Ready?.Show(actor,origin,height,index==11,flip,opacity:alpha);
                            else fx.Ready?.Hide();
                            prep?.Show(movie,origin,height,false,flip,frame);
                        }
                        fx.Moving=true;
                        for(int j=0;j<rings;j++){
                            ring[j].enabled=path.Length>=5;
                            if(!ring[j].enabled)continue;
                            float angle=flip?180+path[4]:-path[4];
                            var q=rotation*Quaternion.Euler(0,0,angle);
                            ring[j].transform.position=At(2)+q*Vector3.right*(j-(rings-1)*.5f)*unit*6;
                            ring[j].transform.rotation=rotation*Quaternion.Euler(0,0,angle-18);
                            ring[j].transform.localScale=Vector3.one*height*.245f;
                        }
                        if(beat<beats.Length&&frame==beats[beat]){
                            beat++;
                            if(reaction!=null&&Enemy(x,y))reaction.Touch(hitSide);
                            // 一把武器只提示一次。连刺、盘镰前导不重复提示，落空也不触发受击反馈。
                            if(beat==beats.Length&&missed&&Enemy(x,y)&&y.Model!=null)
                                y.Model.Hud?.ShowMissTip(y.Model.transform);
                            if(beat==beats.Length&&contact!=null){
                                played=true;
                                impact=contact();
                            }
                        }
                        reaction?.Step(local,reach/184f);
                        await Task.Yield();
                        float dt=Time.deltaTime;
                        if(!(space&&played||crossing!=null&&cursor>=crossing.PauseAt&&cursor<crossing.Resume))dt=Mathf.Clamp(dt,0,.05f);
                        float advanced=RienTiming.Advance(index,cursor,dt,crossing);
                        cursor=RienTiming.Through(index)&&cursor<end-1&&advanced>=end?end-1:advanced;
                    }
                    if(clip.inkFrames>0&&cursor>=end&&movie!=null&&rear!=null&&person!=null){
                        if(stage!=null&&stage==fx.Stage&&first>=0&&Alive(x)&&!BattleHelper.GameOptionIsBreak){
                            stage.Keep(person,bodyTex);person=null;bodyTex=null;holding=true;
                        }else{
                            person.enabled=false;Drop(person.gameObject);
                        }
                        if(!space){
                            movie.transform.SetParent(null,true);
                            movie.name="Rien.ink-tail";
                            _=FinishInk(fx,x,clip,reader,effectFrame,tex,movie,rear);
                            leavingInk=true; // 纹理、两层精灵与读取器一起交给 FinishInk 释放。
                        }
                    }
                }catch(Exception e){Plugin.Warn("演出 "+index+" 中断 "+e.Message);}
                finally{
                    reaction?.Restore();
                    light?.Dispose();
                    flash?.Dispose();
                    if(rift!=null)rift.Dispose();
                    if(spark!=null){spark.gameObject.SetActive(false);Drop(spark.sprite);Drop(spark.gameObject);}
                    if(cut!=null){cut.gameObject.SetActive(false);Drop(cut.gameObject);}
                    prep?.Dispose();
                    if(launch){fx.Ready?.Hide();fx.Launching=false;}
                    fx.Moving=holding;
                    if(!holding&&actor!=null)actor.forceRenderingOff=hide;
                    foreach(var v in ring)if(v!=null)Drop(v.gameObject);
                    if(person!=null)Drop(person.sprite);
                    Drop(bodyTex);
                    if(!leavingInk)ReleaseFilm(reader,tex,movie,rear);
                }
                if(impact!=null)await impact;
                else if(!played&&contact!=null&&(motion==null||motion.IsCurrent)&&Alive(x)&&BattleHelper.IsInBattle&&!BattleHelper.GameOptionIsBreak)await contact();
            }
        }
    }
}
