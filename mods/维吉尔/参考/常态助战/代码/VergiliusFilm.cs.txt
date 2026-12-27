#if DEP_CURRENT
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Game;
using Newtonsoft.Json.Linq;
using UnityEngine;
using BusCombat;
using Object=UnityEngine.Object;
using Actor=ValennaBattle.StrikeSequence.Actor;

namespace ValennaBattle
{
    // 时间、脚点、受击位移、特效帧和武器挂点全部读编辑器工程。角色高度与编辑器的 148px 对应。
    internal static class VergiliusFilm
    {
        private static readonly Dictionary<string,Sprite> Bank=new();
        private static readonly Dictionary<string,Sprite> Icons=new();
        private static string Resource => Path.Combine(Path.GetDirectoryName(Path.GetDirectoryName(
            ValennaPlugin.Instance.Info.Location)),"resource","vfx");
        private static string Root => Path.Combine(Resource,"vergilius");
        private static JObject _materials;
        private static BattleRole _guide;
        private static SpriteRenderer _heart;
        private static int _reaction;
        private static bool _playing;
        private static int _generation;
        private static int _warmFrame=-1;
        private static readonly Dictionary<int,(CombatClip Clip,JObject Board)> Scenes=new();
        private static (CombatClip Clip,JObject Board) Scene(int id)
        {
            if(Scenes.TryGetValue(id,out var scene))return scene;
            var json=File.ReadAllText(Path.Combine(Resource,id+".vfx.json"));
            return Scenes[id]=(CombatClip.Read(json),JObject.Parse(json));
        }
        private static JObject Materials => _materials??=JObject.Parse(File.ReadAllText(Path.Combine(Root,"materials.json")));
        private static Sprite Read(string path,Vector2? foot=null)
        {
            var texture=new Texture2D(2,2,TextureFormat.RGBA32,false){wrapMode=TextureWrapMode.Clamp,filterMode=FilterMode.Bilinear};
            if(!ImageConversion.LoadImage(texture,File.ReadAllBytes(path),true))
            { Object.Destroy(texture); throw new InvalidDataException(path); }
            var pivot=foot.HasValue?new Vector2(foot.Value.x/texture.width,1-foot.Value.y/texture.height):new Vector2(.5f,.5f);
            var s=Sprite.Create(texture,new Rect(0,0,texture.width,texture.height),pivot,1,0,SpriteMeshType.FullRect);
            s.name=Path.GetFileNameWithoutExtension(path);
            return s;
        }
        internal static Sprite Icon(string key)
        {
            if(!Icons.TryGetValue(key,out var sprite) && File.Exists(Path.Combine(Root,key+".png")))
                Icons[key]=sprite=Read(Path.Combine(Root,key+".png"));
            return sprite;
        }
        // 过场与实战共用原帧。贴图生命周期只由 Bank 管理，远景另建居中轴点。
        internal static Texture2D StageFrame(string name) => Get(name).texture;

        private static Sprite Get(string name)
        {
            if(Bank.TryGetValue(name,out var s))return s;
            if(name.Contains("..") || name.Contains("\\") || name.StartsWith("/"))throw new InvalidDataException(name);
            Vector2? pivot=null;
            if(name.StartsWith("poses/"))
            {
                var foot=Materials["poses"][name.Substring(6)];
                pivot=new Vector2((float)foot[0],(float)foot[1]);
            }
            return Bank[name]=Read(Path.Combine(Root,name+".png"),pivot);
        }
        internal static void Clear()
        {
            GuideInspector.Clear();
            if(_heart!=null)Object.Destroy(_heart.gameObject);
            _heart=null; _guide=null; _materials=null; _reaction++;
            foreach(var s in Bank.Values)if(s!=null){Object.Destroy(s.texture);Object.Destroy(s);}
            Bank.Clear();
            Scenes.Clear();
            _generation++;
        }
        internal static void Bind(BattleRole guide)
        {
            if(_guide!=null && _guide!=guide)Clear();
            _guide=guide;
            if(guide.Model?.SpriteRender!=null)guide.Model.SpriteRender.flipX=false;
        }
        internal static void Update()
        {
            if(_guide==null)return;
            if(!BattleHelper.IsInBattle || _guide.IsDeath){Clear();return;}
            // 增援登记和模型就绪可能跨帧。保留战斗角色，待模型就绪后再绑定点击区。
            var body=_guide.Model?.SpriteRender;
            if(body==null){GuideInspector.Clear();return;}
            GuideInspector.Track(_guide,body,_playing);
            if(!_playing)body.flipX=false;
            if(BattleStatus.Layers(_guide,VergiliusRules.Heart)<=0)
            {if(_heart!=null)_heart.enabled=false;return;}
            try
            {
                if(_heart==null)_heart=Renderer(body,"VergiliusHeart",body.transform);
                _heart.enabled=true;
                int frame=1+(int)(Time.time*18)%20;
                _heart.sprite=Get("glow/xin_glow_"+frame.ToString("D2"));
                _heart.sortingOrder=body.sortingOrder-2;
                _heart.transform.localPosition=Vector3.up*.47f;
                _heart.transform.localScale=Vector3.one*1.42f/Mathf.Max(_heart.sprite.rect.width,_heart.sprite.rect.height);
                _heart.color=new Color(1,1,1,.86f);
            }
            catch(Exception ex){ValennaPlugin.Instance.Warn("向导心图层 "+ex.Message);Clear();}
        }
        private static int _guardFrame=-1;
        internal static void Guard(BattleRole role)
        {
            if(role?.Model==null || role.IsDeath || _playing || _guardFrame==Time.frameCount)return;
            _guardFrame=Time.frameCount;
            _=Reaction(role,role.Model,++_reaction);
        }
        private static async Task Reaction(BattleRole role,RoleModel model,int tick)
        {
            try
            {
                const string key="guard";
                model.PlaySpriteAnim(key,1f);
                await new WaitForEndOfFrame();
                if(tick!=_reaction || role.Model!=model || model==null || role.IsDeath || _playing)return;
                if(model.SpriteAnim?.CurrentPlayAnimKey!=key)model.PlaySpriteAnim(key,1f);
                await new WaitForSeconds(.38f);
                if(tick==_reaction && role.Model==model && model!=null && !role.IsDeath && model.SpriteAnim?.CurrentPlayAnimKey==key)
                    model.PlayIdle(isFight:true);
            }
            catch(Exception ex){ValennaPlugin.Instance.Warn("向导受击 "+ex.Message);}
        }
        private static SpriteRenderer Renderer(SpriteRenderer body,string name,Transform parent)
        {
            var go=new GameObject(name){layer=body.gameObject.layer};
            go.transform.SetParent(parent,false);
            var r=go.AddComponent<SpriteRenderer>();
            r.sortingLayerID=body.sortingLayerID;
            return r;
        }
        private static void Set(SpriteRenderer r,Sprite sprite,Vector3 at,Quaternion view,float angle,
            float scaleX,float scaleY,bool flipX,bool flipY,int order,float opacity)
        {
            r.enabled=true;r.sprite=sprite;
            r.transform.position=at;
            r.transform.rotation=view*Quaternion.Euler(0,0,angle);
            r.transform.localScale=new Vector3(scaleX,scaleY,1);
            r.flipX=flipX;r.flipY=flipY;r.color=new Color(1,1,1,opacity);r.sortingOrder=order;
        }

        // 两侧半环独立排序。望挂在当前脚或剑的原始像素点，翻身时同步镜像。
        private sealed class Rings
        {
            private readonly List<LineRenderer> _lines=new();
            private readonly Material _material;
            private readonly int _count;
            internal Rings(Transform parent,SpriteRenderer body,int count)
            {
                _count=count;
                _material=new Material(Shader.Find("Sprites/Default"));
                for(int i=0;i<count*4;i++)
                {
                    var go=new GameObject("望"){layer=body.gameObject.layer};
                    go.transform.SetParent(parent,false);
                    var line=go.AddComponent<LineRenderer>();
                    line.sharedMaterial=_material;
                    line.positionCount=21;line.useWorldSpace=true;
                    line.sortingLayerID=body.sortingLayerID;
                    line.sortingOrder=body.sortingOrder+(i%2==0?-1:1)*(i%4<2?2:3);
                    line.startColor=line.endColor=i%4<2?new Color(1,.55f,.02f,.78f):new Color(1,.96f,.43f,1);
                    _lines.Add(line);
                }
            }
            internal void Draw(string pose,Vector3 pos,Vector3 forward,Vector3 up,float px,float time)
            {
                var mounts=Materials["mounts"][pose];
                var mount=mounts?["foot"]??mounts?["blade"];
                for(int i=0;i<_lines.Count;i++)
                {
                    var line=_lines[i];
                    line.enabled=mount!=null;
                    if(mount==null)continue;
                    var anchor=Materials["poses"][pose];
                    float p=px*148f/474f;
                    var mid=pos+forward*(((float)mount[0]-(float)anchor[0])*p)+up*(((float)anchor[1]-(float)mount[1])*p);
                    float a=-(float)mount[2]*Mathf.Deg2Rad;
                    var axis=forward*Mathf.Cos(a)+up*Mathf.Sin(a);
                    var normal=up*Mathf.Cos(a)-forward*Mathf.Sin(a);
                    int index=i/4;
                    float radius=(mounts["foot"]!=null?19:16.5f)-index*1.4f+Mathf.Sin(6.28f*time)*.7f;
                    line.startWidth=line.endWidth=px*(i%4<2?3:1.15f);
                    for(int j=0;j<=20;j++)
                    {
                        float b=(j/20f+(i%2==0?.5f:-.5f))*Mathf.PI;
                        line.SetPosition(j,mid+axis*(px*((index-(_count-1)*.5f)*6+5.2f*Mathf.Cos(b)))+
                            normal*(px*radius*Mathf.Sin(b)));
                    }
                }
            }
            internal void Dispose()=>Object.Destroy(_material);
        }
        private static async Task Prepare(CombatClip clip,Func<bool> valid)
        {
            int generation=_generation;
            foreach(var asset in clip.layers.Select(l=>l.asset).Distinct())
            {
                if(!asset.StartsWith("vg-"))continue;
                var key=asset.Substring(3);
                var spec=Materials["effects"][key];
                if(spec==null)continue;
                for(int i=0;i<(int)spec[1];i++)
                {
                    string name="fx/"+key+"-"+i;
                    if(Bank.ContainsKey(name))continue;
                    while(_warmFrame==Time.frameCount && valid() && generation==_generation)
                        await new WaitForEndOfFrame();
                    if(generation!=_generation || !valid())return;
                    if(Bank.ContainsKey(name))continue;
                    _warmFrame=Time.frameCount;
                    Get(name);
                }
            }
        }
        internal static async Task Prime(BattleFightContent fight)
        {
            int generation=_generation;
            bool Current()=>generation==_generation && ReferenceEquals(BattleHelper.FightContent,fight) &&
                !fight.IsFightOver && !fight.IsRestartBattleBreak && !fight.IsGiveUpBattleBreak;
            try
            {
                foreach(int id in new[]{885401,885402})
                {
                    await new WaitForEndOfFrame();
                    if(!Current())return;
                    var scene=Scene(id);
                    var actor=scene.Board["actors"]["left"];
                    foreach(var action in new[]{(string)actor["action"]}.Concat(actor["cues"].Select(c=>(string)c["action"])).Distinct())
                    {
                        if(string.IsNullOrEmpty(action))continue;
                        var key=action.StartsWith("vg_") ? action.Substring(3) : action;
                        if(Bank.ContainsKey("poses/"+key) || Materials["poses"][key]==null)continue;
                        await new WaitForEndOfFrame();
                        if(!Current())return;
                        Get("poses/"+key);
                    }
                    await Prepare(scene.Clip,Current);
                }
            }
            catch(Exception ex){ValennaPlugin.Instance.Warn("第一阶段向导预载 "+ex.Message);}
        }
        internal static async Task Warm(BattleRole guide,int id)
        {
            try
            {
                StrikeAudio.PrepareSkill(id);
                await Prepare(Scene(id).Clip,()=>guide==_guide && BattleHelper.IsInBattle);
            }
            catch(Exception ex){ValennaPlugin.Instance.Warn("向导分镜预载 "+ex.Message);}
        }
        private static float Smooth(float t)=>CombatClip.Ease(Mathf.Clamp01(t));
        internal static async Task Play(BattleRole owner,BattleRole[] targets,int id,int shin,Func<bool> valid,
            Func<BattleRole,bool> connected,Func<int,Task> hit)
        {
            var audio=new StrikeAudio();
            GameObject holder=null;
            Actor source=null;
            SpriteRenderer body=null;
            Actor[] group=Array.Empty<Actor>();
            Rings rings=null;
            int contact=0;
            int total=VergiliusRules.Segments(id);
            bool completed=false,applying=false;
            try
            {
                var camera=BattleHelper.BattleCam;
                if(camera==null)camera=Camera.main;
                var visible=targets.Where(t=>StrikeSequence.HasSprite(t.Model)).ToArray();
                if(camera!=null && StrikeSequence.HasSprite(owner.Model) && visible.Length>0)
                {
                    var (clip,board)=Scene(id);
                    if(clip.hits.Length!=total)throw new InvalidDataException("向导分镜命中数不符");
                    var poses=board["actors"]["left"];
                    var cues=(JArray)poses["cues"];
                    var reactions=new CombatClip{steps=board["targetSteps"].ToObject<Step[]>()};
                    _=audio.Load(id,valid,owner);
                    ValennaPlugin.Instance.Report($"维吉里乌斯演出 {id}，目标 {targets.Length}，命中 {targets.Count(connected)}");
                    if(!valid())return;
                    source=new Actor(owner);
                    body=source.Model.SpriteRender;
                    group=visible.Select(t=>new Actor(t)).ToArray();
                    var moving=group.Where(a=>connected(a.Role)).OrderBy(a=>a.Role.PositionInBattle).ToArray();
                    var view=camera.transform;
                    var center=group.Aggregate(Vector3.zero,(sum,x)=>sum+x.OriginalWorld)/group.Length;
                    var cluster=moving.Length==0?center:moving.Aggregate(Vector3.zero,(sum,x)=>sum+x.OriginalWorld)/moving.Length;
                    var start=source.OriginalWorld;
                    var up=view.up;
                    bool mirror=Vector3.Dot(center-start,view.right)<0;
                    var forward=mirror?-view.right:view.right;
                    float px=Mathf.Clamp(body.transform.TransformVector(Vector3.up*.86f).magnitude,.4f,2.2f)/148f;
                    var zero=center-forward*(96f*px)-up*((float)board["actors"]["right"]["rise"]*px);
                    holder=new GameObject("Vergilius-"+id){layer=body.gameObject.layer};
                    var bodyLayer=Renderer(body,"向导",holder.transform);
                    var pool=new List<SpriteRenderer>();
                    if(shin>0)rings=new Rings(holder.transform,body,shin);
                    string action=(string)poses["action"];
                    int cue=0;
                    _playing=true;
                    body.enabled=false;
                    float landing=(float)board["targetSteps"].Last["at"];
                    for(float t=0; valid() && source.IsCurrent;)
                    {
                        audio.Advance(t);
                        while(cue<cues.Count && (float)cues[cue]["at"]<=t+.00001f)
                            action=(string)cues[cue++]["action"];
                        string key=action.StartsWith("vg_")?action.Substring(3):action;
                        if(Materials["poses"][key]==null)key="idle";
                        var step=clip.Sample(t);
                        var reaction=reactions.Sample(t);
                        var pos=Vector3.LerpUnclamped(start,center,step.reach)+px*(forward*step.x+up*step.y);
                        source.Move(pos);
                        bool back=step.face<0;
                        float pp=px*148f/474f;
                        body.enabled=false;
                        Set(bodyLayer,Get("poses/"+key),pos,view.rotation,0,pp,pp,mirror!=back,false,body.sortingOrder,1);
                        rings?.Draw(key,pos,back?-forward:forward,up,px,t);
                        // 各次命中逐步收紧间距。团内成员共用完整击飞曲线，落地才分开归位。
                        float gather=0;
                        foreach(float at in clip.hits) gather+=Smooth((t-at)/.145f)/Math.Max(1,total-1);
                        gather=Mathf.Min(1,gather);
                        float restore=Smooth((t-landing-.035f)/Mathf.Max(.12f,clip.duration-landing-.06f));
                        var drift=(forward*reaction.x+up*reaction.y)*px;
                        for(int k=0;k<moving.Length;k++)
                        {
                            var victim=moving[k];
                            var compact=cluster+px*(k-(moving.Length-1)*.5f)*(forward*27+up*8);
                            var pushed=Vector3.Lerp(victim.OriginalWorld,compact,gather)+drift;
                            victim.Move(Vector3.Lerp(pushed,victim.OriginalWorld,restore));
                        }
                        int used=0;
                        foreach(var l in clip.layers)
                        {
                            float dt=t-l.start;
                            if(dt<-.00001f || dt>l.duration || !l.asset.StartsWith("vg-"))continue;
                            string fx=l.asset.Substring(3);
                            var def=Materials["effects"][fx];
                            if(def==null)continue;
                            int index=Mathf.Clamp((int)(dt*(float)def[2]*l.playbackRate),0,(int)def[1]-1);
                            var sprite=Get("fx/"+fx+"-"+index);
                            var pivot=l.side=="left"?pos:l.side=="right"?center+drift*(1-restore):zero;
                            if(fx=="shadow")pivot-=up*(step.y*px);
                            float f=l.motionTime>0?Smooth(dt/l.motionTime):0;
                            pivot+=px*(forward*(l.x+l.travelX*f)+up*(l.y+l.travelY*f));
                            float scale=l.size*px/Mathf.Max(sprite.rect.width,sprite.rect.height);
                            if(used==pool.Count)pool.Add(Renderer(body,fx,holder.transform));
                            Set(pool[used++],sprite,pivot,view.rotation,(mirror?-1:1)*(l.angle+l.turn*f),
                                scale*l.scaleX,scale*l.scaleY,mirror!=l.flipX,l.flipY,
                                body.sortingOrder+(l.behind?-110:5)+used,l.opacity);
                        }
                        for(int n=used;n<pool.Count;n++) pool[n].enabled=false;
                        while(contact<total && t+.00001f>=clip.hits[contact] && valid())
                        {
                            if(contact==0)
                                foreach(var victim in group)
                                    if(!connected(victim.Role) && victim.IsCurrent)
                                    {
                                        victim.Model.PlayModelAnim("Dodge");
                                        victim.Model.Hud?.ShowMissTip(victim.Model.transform);
                                    }
                            applying=true;
                            await hit(contact++);
                            applying=false;
                        }
                        if(t>=clip.duration)break;
                        await new WaitForEndOfFrame();
                        t=Mathf.Min(clip.duration,t+Mathf.Min(.065f,Time.deltaTime));
                    }
                    completed=true;
                }
            }
            catch(Exception error) when(!applying)
            {
                ValennaPlugin.Instance.Warn("向导分镜回退到命中结算 "+error);
            }
            finally
            {
                _playing=false;
                if(body!=null)body.enabled=true;
                foreach(var x in group)x.Restore();
                if(source!=null && source.IsCurrent)
                {
                    source.Restore();
                    if(!owner.IsDeath)owner.Model.PlayIdle(isFight:true);
                }
                if(holder!=null)Object.Destroy(holder);
                rings?.Dispose();
                if(completed)_=audio.FinishTail(()=>StrikeSequence.CanContinueBattle(BattleHelper.FightContent));
                else audio.Dispose();
            }
            while(contact<total && valid())await hit(contact++);
        }
    }
}
#endif
