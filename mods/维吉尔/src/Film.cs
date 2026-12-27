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
using Game.SkillData;
using MOD;
using R=Vergil945.Rules;
namespace Vergil945
{
    // 运行时只读本模组 resource。编辑器工程经 tools/skills.cjs 合并音轨后使用独立编号。
    internal static class Film
    {
        static readonly Dictionary<string,Sprite> Bank=new();
        static string Root=>Path.Combine(Plugin.Resources,"vfx","vergilius");
        static JObject _materials;
        static JObject Scene(int id)=>JObject.Parse(File.ReadAllText(Path.Combine(Plugin.Resources,"skills",id+".json")));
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
        // 皇帝的原件序列只复用相邻画面。按本次出招持有，避免在整场战斗缓存数百帧。
        sealed class EmperorFrames : IDisposable
        {
            Dictionary<string,Sprite> previous=new(), current=new();
            public Sprite Acquire(string name)
            {
                if(current.TryGetValue(name,out var s))return s;
                if(previous.TryGetValue(name,out s))previous.Remove(name);
                else
                {
                    if(name.Contains("..")||name.Contains("\\"))throw new InvalidDataException(name);
                    s=Read(Path.Combine(Root,name+".png"));
                }
                current.Add(name,s);
                return s;
            }

            static void Drop(Dictionary<string,Sprite> frames)
            {
                foreach(var s in frames.Values)
                    if(s!=null){Object.Destroy(s.texture);Object.Destroy(s);}
                frames.Clear();
            }

            public void Advance()
            {
                Drop(previous);
                var empty=previous;
                previous=current;
                current=empty;
            }

            public void Dispose(){Drop(previous);Drop(current);}
        }

        internal sealed class Actor
        {
            internal readonly BattleRole Role;
            internal readonly RoleModel Model;
            internal readonly Vector3 OriginalWorld;
            private readonly Transform _parent;
            private readonly Vector3 _originalLocal;
            private readonly int _slot;
            private readonly RoleData _data;

            internal Actor(BattleRole role)
            {
                Role = role;
                _data = role.Data;
                Model = role.Model;
                Transform root = Model.transform;
                _parent = root.parent;
                _originalLocal = root.localPosition;
                _slot = role.PositionInBattle;
                OriginalWorld = root.position;
            }

            internal bool IsCurrent => Model != null && Role.Model == Model && ReferenceEquals(Role.Data, _data) &&
                Model.transform.parent == _parent && Role.PositionInBattle == _slot;
            internal Vector3 World => Model.transform.position;
            internal Vector3 Center => Model.Trans_Center != null ? Model.CenterPos : Model.SpriteRender.bounds.center;

            internal void Move(Vector3 position)
            {
                if (IsCurrent) Model.transform.position = position;
            }

            internal void Restore()
            {
                if (IsCurrent) Model.transform.localPosition = _originalLocal;
            }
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
        static bool HasSprite(RoleModel model)=>model!=null&&model.SpriteRender!=null&&model.SpriteRender.gameObject.activeInHierarchy;
        // 图集与原姿势共用脚点 (248,455)。图集的子精灵按需创建，多个维导共用。
        static class Rest {
            static readonly Sprite[] Frames=new Sprite[R.RestCount];
            static Sprite torso;
            static Sprite Part(int x,int y,int w,int h,Vector2 pivot){
                var tex=Get("idle/ego-mantle").texture;
                return Sprite.Create(tex,new Rect(x,tex.height-y-h,w,h),pivot,1,0,SpriteMeshType.FullRect);
            }
            internal static Sprite Torso=>torso??=Part(1178,1374,527,459,new Vector2(248f/527,4f/459));
            internal static Sprite Cape(int i){
                if(Frames[i]!=null)return Frames[i];
                var (x,y)=R.RestTile(i);
                // 布片源区域为 (-32,144) 起的 352 方格，血珠和涟漪按同一坐标烘焙。
                return Frames[i]=Part(x,y,R.Tile,R.Tile,new Vector2(280f/352,41f/352));
            }
            internal static void Clear(){
                if(torso!=null)Object.Destroy(torso);
                torso=null;
                for(int i=0;i<Frames.Length;i++){
                    if(Frames[i]!=null)Object.Destroy(Frames[i]);
                    Frames[i]=null;
                }
            }
        }
        sealed class Stance {
            internal readonly GuideShin Heart=new GuideShin();
            internal SpriteRenderer RestBody,Mantle;
            internal float RestStart;
            internal bool Playing;
            internal float GuardUntil;
            internal SpriteRenderer Body;
            internal void Release(){
                Heart.Dispose();
                if(Mantle!=null)Object.Destroy(Mantle.gameObject);
                if(RestBody!=null){Object.Destroy(RestBody.gameObject);if(Body!=null)Body.enabled=true;}
            }
        }
        static readonly Dictionary<BattleRole,Stance> Cast=new();
        internal static void Bind(BattleRole role){if(!Cast.ContainsKey(role))Cast.Add(role,new Stance());}
        internal static bool Guard(BattleRole role){
            if(!Battle.Alive(role)||!HasSprite(role.Model)||!Cast.TryGetValue(role,out var s)||s.Playing)return false;
            s.GuardUntil=Time.time+.38f;
            return true;
        }
        internal static void Unbind(BattleRole role){
            if(Cast.TryGetValue(role,out var s)){s.Release();Cast.Remove(role);}
            if(Cast.Count==0)Clear();
        }
        internal static void Clear(){
            foreach(var s in Cast.Values)s.Release();
            Cast.Clear();
            Rest.Clear();
            foreach(var sp in Bank.Values)if(sp!=null){Object.Destroy(sp.texture);Object.Destroy(sp);}
            Bank.Clear();_materials=null;
        }
        internal static void Tick(){
            if(Cast.Count==0)return;
            if(!CurrentGame.IsInBattle){Clear();return;}
            foreach(var p in Cast){
                var role=p.Key;
                var s=p.Value;
                if(!HasSprite(role.Model)){s.Heart.Dispose();continue;}
                if(s.Playing){s.Heart.Hide();continue;}
                var body=role.Model.SpriteRender;
                if(s.Body!=body){s.Release();s.Body=body;s.RestBody=null;s.Mantle=null;}
                bool alive=Battle.Alive(role);
                bool lit=alive&&BattleStatus.Layers(role,R.Heart)>0;
                if(!lit)s.Heart.Dispose();
                bool guarding=alive&&s.GuardUntil>Time.time;
                if(!Battle.Bloomed(role)||!alive){
                    if(s.Mantle!=null)s.Mantle.enabled=false;
                    if(s.RestBody!=null&&s.RestBody.enabled){body.enabled=true;s.RestBody.enabled=false;}
                    if(lit)s.Heart.Tick(role.Model,body,Plugin.AssemblyPath);
                    if(s.GuardUntil>0){
                        bool held=role.Model.SpriteAnim?.CurrentPlayAnimKey=="guard";
                        if(guarding){
                            if(!held)role.Model.PlaySpriteAnim("guard",1f);
                        }else{
                            s.GuardUntil=0;
                            if(alive&&held)role.Model.PlayIdle(isFight:true);
                        }
                    }
                    continue;
                }
                if(s.RestBody==null){
                    s.RestBody=Renderer(body,"血之洗礼",body.transform);
                    s.Mantle=Renderer(body,"披风摆动与滴血",body.transform);
                    s.RestStart=Time.time;
                }
                float elapsed=Time.time-s.RestStart;
                float breath=guarding?1:R.Breath(elapsed);
                s.RestBody.enabled=true;body.enabled=false;
                s.RestBody.sprite=guarding?Get("poses/ego-brace"):Rest.Torso;
                s.RestBody.flipX=body.flipX;s.RestBody.sortingOrder=body.sortingOrder;
                s.RestBody.transform.localPosition=Vector3.zero;
                s.RestBody.transform.localScale=new Vector3(1,breath,1)*(.86f/474f);
                // 绽放及格挡用替身排序。披风位于 +1，前层金光位于 +2。
                if(lit)s.Heart.Tick(role.Model,s.RestBody,Plugin.AssemblyPath);
                s.Mantle.enabled=!guarding;
                if(guarding)continue;
                s.Mantle.sprite=Rest.Cape(R.RestFrame(elapsed));
                s.Mantle.flipX=body.flipX;
                s.Mantle.sortingOrder=body.sortingOrder+1;
                s.Mantle.transform.localScale=s.RestBody.transform.localScale*(352f/R.Tile);
            }
        }
        sealed class Lens:IDisposable{
            readonly Camera camera;
            readonly float size,fov;
            readonly Vector3 home,focus;
            readonly JArray keys;
            internal Lens(Camera c,Vector3 center,JArray track){
                camera=c;keys=track;size=c.orthographicSize;fov=c.fieldOfView;home=c.transform.position;
                focus=center-Vector3.Project(center-home,c.transform.forward);
            }
            internal void Frame(float t,float duration){
                if(camera==null||keys==null||keys.Count==0)return;
                int i=0;
                while(i+1<keys.Count&&(float)keys[i+1]["at"]<=t)i++;
                var a=keys[i];var b=keys[Math.Min(i+1,keys.Count-1)];
                float f=Smooth((t-(float)a["at"])/Mathf.Max(.001f,(float)b["at"]-(float)a["at"]));
                float w=Smooth(t/.16f)*Smooth((duration-t)/.26f);
                float zoom=Mathf.Lerp(1,Mathf.Lerp((float)a["zoom"],(float)b["zoom"],f),w);
                camera.transform.position=Vector3.Lerp(home,focus,w);
                if(camera.orthographic)camera.orthographicSize=size/zoom;
                else camera.fieldOfView=2*Mathf.Rad2Deg*Mathf.Atan(Mathf.Tan(.5f*Mathf.Deg2Rad*fov)/zoom);
            }
            public void Dispose(){
                if(camera==null)return;
                camera.transform.position=home;
                if(camera.orthographic)camera.orthographicSize=size;else camera.fieldOfView=fov;
            }
        }
        private static float Smooth(float t)=>CombatClip.Ease(Mathf.Clamp01(t));
        internal static async Task Play(BattleRole owner,BattleRole[] targets,int id,int shin,Func<bool> valid,
            Func<BattleRole,bool> connected,Func<int,Task> hit,int skip=0)
        {
            var audio=new Track();
            var fight=CurrentGame.FightContent;
            Lens lens=null;
            bool solo=id==R.Transform||id==R.Thorn,thorns=id==R.Thorn,wasEnabled=true;
            Cast.TryGetValue(owner,out var stance);
            GameObject holder=null;
            Actor source=null;
            SpriteRenderer body=null;
            Actor[] group=Array.Empty<Actor>();
            Rings rings=null;
            int contact=skip;
            var emperor=EmperorRules.Get(id);
            var frames=id>=EmperorRules.Fist&&id<=EmperorRules.Banquet?new EmperorFrames():null;
            int total=emperor==null?R.Segments(id):emperor.Hits?emperor.Count:0;
            bool completed=false,applying=false;
            try
            {
                var camera=CurrentGame.BattleCam;
                if(camera==null)camera=Camera.main;
                var visible=targets.Where(t=>HasSprite(t.Model)).ToArray();
                if(camera!=null && HasSprite(owner.Model) && (solo||visible.Length>0))
                {
                    var pack=Scene(id);
                    var board=pack["board"];
                    var clip=CombatClip.Read(board.ToString());
                    if(clip.hits.Length!=total)throw new InvalidDataException("分镜命中数不符 "+id);
                    var poses=board["actors"]["left"];
                    var cues=(JArray)poses["cues"];
                    var reactions=new CombatClip{steps=board["targetSteps"].ToObject<Step[]>()};
                    // 碎掉的普通币从左侧移除。保留分镜原时轴和段号，直接从下一次起手进入。
                    float begin=skip==0?0f:id switch {
                        887401=>skip==1?.30f:.70f,
                        887402=>skip==1?.26f:.76f,
                        887403=>skip==1?.50f:1.63f,
                        887404=>skip==1?.36f:.70f,
                        887405=>skip==1?.46f:skip==2?1.36f:2.33f,
                        _=>(clip.hits[skip-1]+clip.hits[skip])*.5f
                    };
                    var sounds=(JArray)pack["cues"];
                    await audio.Load(begin==0||emperor!=null?sounds:new JArray(sounds.Where(c=>(float)c["at"]>=begin)),valid);
                    if(!valid())return;
                    source=new Actor(owner);
                    body=source.Model.SpriteRender;
                    group=visible.Select(t=>new Actor(t)).ToArray();
                    var moving=group.Where(a=>connected(a.Role)).OrderBy(a=>a.Role.PositionInBattle).ToArray();
                    var view=camera.transform;
                    var center=solo?source.OriginalWorld:group.Aggregate(Vector3.zero,(sum,x)=>sum+x.OriginalWorld)/group.Length;
                    var cluster=moving.Length==0?center:moving.Aggregate(Vector3.zero,(sum,x)=>sum+x.OriginalWorld)/moving.Length;
                    var start=source.OriginalWorld;
                    var up=view.up;
                    bool mirror=Vector3.Dot(center-start,view.right)<0;
                    var forward=mirror?-view.right:view.right;
                    float px=Mathf.Clamp(body.transform.TransformVector(Vector3.up*.86f).magnitude,.4f,2.2f)/148f;
                    float bodyScale=px*148f/474f;
                    if(emperor!=null)px=Mathf.Max(px*.5f,Mathf.Abs(Vector3.Dot(center-start,forward))/338f);
                    if(id==R.Transform)lens=new Lens(camera,start+up*(76*px),(JArray)board["stage"]["camera"]["keys"]);
                    var zero=solo?start-up*17f*px:center-forward*(96f*px)-up*((float)board["actors"]["right"]["rise"]*px);
                    if(emperor!=null)zero=start+(forward*178f-up*36f)*px;
                    holder=new GameObject("Vergilius-"+id){layer=body.gameObject.layer};
                    var bodyLayer=Renderer(body,"向导",holder.transform);
                    var pool=new List<SpriteRenderer>();
                    if(shin>0)rings=new Rings(holder.transform,body,shin);
                    string action=(string)poses["action"];
                    int cue=0;
                    wasEnabled=body.enabled;
                    if(!thorns){
                        if(stance!=null){
                            stance.GuardUntil=0;
                            stance.Playing=true;
                            if(stance.RestBody!=null)stance.RestBody.enabled=false;
                            if(stance.Mantle!=null)stance.Mantle.enabled=false;
                            stance.Heart.Hide();
                        }
                        body.enabled=false;
                    }
                    float landing=solo?0:(float)board["targetSteps"].Last["at"];
                    for(float t=begin; valid() && source.IsCurrent;)
                    {
                        audio.Advance(t,emperor==null?0:begin);lens?.Frame(t,clip.duration);
                        while(cue<cues.Count && (float)cues[cue]["at"]<=t+.00001f)
                            action=(string)cues[cue++]["action"];
                        var step=clip.Sample(t);
                        if(emperor!=null&&!string.IsNullOrEmpty(step.action))action=step.action;
                        string key=action.StartsWith("vg_")?action.Substring(3):action;
                        if(Materials["poses"][key]==null)key="idle";
                        var reaction=reactions.Sample(t);
                        var pos=Vector3.LerpUnclamped(start,center,step.reach)+px*(forward*step.x+up*step.y);
                        if(!thorns)source.Move(pos);
                        bool back=step.face<0;
                        float pp=bodyScale;
                        if(!thorns)body.enabled=false;
                        if(!thorns)Set(bodyLayer,Get("poses/"+key),pos,view.rotation,0,pp,pp,mirror!=back,false,body.sortingOrder,1);
                        rings?.Draw(key,pos,back?-forward:forward,up,px,t);
                        // 各次命中逐步收紧间距。团内成员共用完整击飞曲线，落地才分开归位。
                        float gather=0;
                        foreach(float at in clip.hits) if(at>=begin)gather+=Smooth((t-at)/.145f)/Math.Max(1,total-1);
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
                            if(begin>0&&l.start<begin&&!(emperor!=null&&l.asset is "vg-ke-nest" or "vg-shadow"))continue;
                            float dt=t-l.start;
                            if(thorns&&l.asset!="vg-ego-spine")continue;
                            if(dt<-.00001f || dt>l.duration || !l.asset.StartsWith("vg-"))continue;
                            string fx=l.asset.Substring(3);
                            var def=Materials["effects"][fx];
                            if(def==null)continue;
                            int index=Mathf.Clamp((int)(dt*(float)def[2]*l.playbackRate),0,(int)def[1]-1);
                            string image="fx/"+fx+"-"+index;
                            var sprite=frames!=null&&fx.StartsWith("ke-native-",StringComparison.Ordinal)
                                ?frames.Acquire(image):Get(image);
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
                        frames?.Advance();
                        while(contact<total && t+.00001f>=clip.hits[contact] && valid())
                        {
                            if(contact==skip)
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
                Debug.LogWarning("维吉尔分镜 "+id+" 加载失败，继续结算剩余命中 "+error);
            }
            finally
            {
                lens?.Dispose();
                if(!thorns&&stance!=null)stance.Playing=false;
                if(!thorns&&body!=null)body.enabled=wasEnabled;
                foreach(var x in group)x.Restore();
                if(!thorns&&source!=null && source.IsCurrent)
                {
                    source.Restore();
                    if(!owner.IsDeath)owner.Model.PlayIdle(isFight:true);
                }
                if(holder!=null)Object.Destroy(holder);
                frames?.Dispose();
                rings?.Dispose();
                if(completed)_=audio.FinishTail(()=>Battle.Live(fight));
                else audio.Dispose();
            }
            while(contact<total && valid())await hit(contact++);
        }
    }
}
