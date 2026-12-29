using System;
using System.Collections.Generic;
using System.IO;
using Game;
using UnityEngine;
using UnityEngine.Rendering;
using Object=UnityEngine.Object;

namespace BetterSpellVfx
{
    public sealed partial class Entry
    {
        const float BodyHeight=220f;
        GameObject stage;
        Camera view;
        int sceneLayer,sortLayer,low,high;
        float unit,depth;
        Shader spriteShader;
        byte[] fullFrame,smallFrame;
        // 帧包仅存透明效果。每层独立的纹理每次只上传当前帧，跳过空景和重复帧。
        sealed class Player : IDisposable
        {
            internal readonly FramePack Pack;
            internal readonly Material[] Paint;
            readonly Texture2D[] textures;
            internal readonly bool[] Loaded;
            int last=-1;
            internal Player(string dir,int id,Shader shader){
                Pack=new FramePack(Path.Combine(dir,"resource",id+".bfx"),id);
                textures=new Texture2D[Pack.Depth];Paint=new Material[Pack.Depth];Loaded=new bool[Pack.Depth];
                try{
                    for(int i=0;i<Pack.Depth;i++){
                        var tex=textures[i]=new Texture2D(Pack.Width,Pack.Height,TextureFormat.RGBA32,false);
                        tex.wrapMode=TextureWrapMode.Clamp;tex.filterMode=FilterMode.Bilinear;
                        Paint[i]=new Material(shader){mainTexture=tex};
                    }
                }catch{Dispose();throw;}
            }
            internal void Read(int f,byte[] data){
                if(f==last)return;
                for(int i=0;i<Paint.Length;i++){
                    Loaded[i]=Pack.Decode(f,i,data);
                    if(Loaded[i]){
                        textures[i].LoadRawTextureData(data);
                        textures[i].Apply(false,false);
                    }
                }
                last=f;
            }
            public void Dispose(){
                Pack.Dispose();
                foreach(var p in Paint)if(p!=null)Object.Destroy(p);
                foreach(var t in textures)if(t!=null)Object.Destroy(t);
            }
        }

        // 一张共用网格承接前后景。横向按施法者、受击者、祭品等节点矫正位置。
        sealed class Surface : IDisposable
        {
            readonly Mesh mesh=new Mesh();
            readonly MeshRenderer[] renderers;
            readonly Vector3[] points=new Vector3[4*40];
            readonly Vector2[] uv=new Vector2[4*40];
            readonly Color32[] colors=new Color32[4*40];
            readonly int[] triangles=new int[6*40];
            readonly GameObject parent;
            int count;
            internal Surface(GameObject root,Player clip){
                parent=new GameObject("法术 "+clip.Pack.Id){layer=root.layer};
                parent.transform.SetParent(root.transform,false);
                renderers=new MeshRenderer[clip.Paint.Length];
                for(int i=0;i<renderers.Length;i++){
                    var child=new GameObject(i==0&&renderers.Length==2?"后景":"前景"){layer=root.layer};
                    child.transform.SetParent(parent.transform,false);
                    child.AddComponent<MeshFilter>().sharedMesh=mesh;
                    var r=renderers[i]=child.AddComponent<MeshRenderer>();
                    r.sharedMaterial=clip.Paint[i];r.enabled=false;
                    r.shadowCastingMode=ShadowCastingMode.Off;r.receiveShadows=false;
                }
                mesh.MarkDynamic();
                for(int j=0;j<40;j++){
                    int a=j*4,k=j*6;
                    triangles[k]=a;triangles[k+1]=a+1;triangles[k+2]=a+2;
                    triangles[k+3]=a;triangles[k+4]=a+2;triangles[k+5]=a+3;
                }
            }
            internal void Slice(float u,float v,Vector2 left,Vector2 right,float top,float bottom,float alpha){
                if(count>=40||v-u<.001f)return;
                int i=4*count++;
                points[i]=new Vector3(left.x,left.y+top,0);
                points[i+1]=new Vector3(right.x,right.y+top,0);
                points[i+2]=new Vector3(right.x,right.y-bottom,0);
                points[i+3]=new Vector3(left.x,left.y-bottom,0);
                // 导出行序从上向下，Unity 中原始字节首行对应 v=0。
                uv[i]=new Vector2(u,0);uv[i+1]=new Vector2(v,0);
                uv[i+2]=new Vector2(v,1);uv[i+3]=new Vector2(u,1);
                colors[i]=colors[i+1]=colors[i+2]=colors[i+3]=new Color32(255,255,255,(byte)(255*Mathf.Clamp01(alpha)));
            }
            internal void Flush(Player clip,int layer,int lo,int hi){
                if(count>0){
                    mesh.Clear(false);mesh.SetVertices(points,0,4*count);mesh.SetUVs(0,uv,0,4*count);
                    mesh.SetColors(colors,0,4*count);mesh.SetTriangles(triangles,0,6*count,0,true);
                }
                for(int i=0;i<renderers.Length;i++){
                    var r=renderers[i];r.sortingLayerID=layer;
                    r.sortingOrder=Mathf.Clamp(i==0&&renderers.Length>1?lo-3:hi+(renderers.Length==2?5:2),-32768,32767);
                    r.enabled=count!=0&&clip.Loaded[i];
                }
                count=0;
            }
            public void Dispose(){
                if(parent!=null){parent.SetActive(false);Object.Destroy(parent);}
                Object.Destroy(mesh);
            }
        }
        // 不改写角色颜色或变换。副本随原精灵换帧，角色切走时隐藏。
        sealed class Echo : IDisposable
        {
            SpriteRenderer shadow;
            internal void Render(Entry host,RoleModel role,Color tint,float dx,float dy,float squeeze)
            {
                var body=Present(role)?role.SpriteRender:null;
                if(body==null||!body.enabled||body.forceRenderingOff||body.sprite==null||tint.a<.008f){
                    if(shadow!=null)shadow.enabled=false;
                    return;
                }
                if(shadow==null){
                    var go=new GameObject("法术余影"){layer=host.sceneLayer};
                    go.transform.SetParent(host.stage.transform,false);
                    shadow=go.AddComponent<SpriteRenderer>();
                }
                var t=shadow.transform;
                float d=Mathf.Max(.00001f,Mathf.Abs(host.stage.transform.lossyScale.x));
                var extent=body.transform.lossyScale/d;
                extent.x*=1-squeeze;extent.y*=1-squeeze*.4f;
                t.localScale=extent;
                t.SetPositionAndRotation(body.transform.position+host.stage.transform.rotation*new Vector3(dx,dy,0)*d,body.transform.rotation);
                shadow.flipX=body.flipX;shadow.flipY=body.flipY;
                shadow.sprite=body.sprite;
                shadow.sortingLayerID=host.sortLayer;
                shadow.sortingOrder=Mathf.Min(32767,host.high+1);
                shadow.color=tint;shadow.enabled=true;
            }
            public void Dispose(){
                if(shadow!=null){shadow.enabled=false;Object.Destroy(shadow.gameObject);}
            }
        }
        void Echoes(Cue q,int frame)
        {
            int id=q.Id;
            if(id is not (1 or 6 or 7 or 14 or 16 or 17 or 19 or 33))return;
            q.Shadows??=new Echo[q.Actors.Length+2];
            void Trace(int k,RoleModel role,Color c,float x=0,float y=0,float pinch=0){
                (q.Shadows[k]??=new Echo()).Render(this,role,c,x,y,pinch);
            }
            float Span(int lo,int start,int end,int hi)=>
                Mathf.Clamp01((frame-lo)/(float)(start-lo))*Mathf.Clamp01((hi-frame)/(float)(hi-end));
            int b=frame-q.Peak;
            if(id==19)Trace(0,q.Offering,new Color(.035f,.014f,.04f,Span(77,102,285,353)));
            if(id==16)Trace(0,q.Caster,new Color(.01f,.02f,.03f,b>=0&&b<4?1:0));
            for(int i=0;i<q.Actors.Length;i++){
                var m=q.Actors[i];
                int k=i+1;
                if(id==1){
                    float s=Span(100,156,187,263);
                    Trace(k,m,new Color(.19f,.13f,.06f,s*.84f),0,-.017f*s,.065f*s);
                }else if(id==6){
                    float s=Span(107,108,112,135);
                    Trace(k,m,new Color(.97f,.06f,.15f,.68f*s),s*(b%2==0?.043f:-.048f),.01f*s);
                }else if(id==17){
                    float s=Span(49,56,59,71);
                    Trace(k,m,new Color(.63f,.46f,1,.59f*s),0,.082f*s);
                }else if(id==7||id==33){
                    float s=id==7?Span(36,46,55,72):Span(127,141,156,185);
                    Trace(k,m,new Color(.36f,.61f,.68f,.61f*s),-.025f*s,.005f*s);
                }else{
                    float s=id==14?Span(140,174,197,205):id==19?Span(143,175,179,185):0;
                    bool reverse=b>=0&&b<(id==14?3:4);
                    Trace(k,m,reverse?new Color(2,2,2,.95f-.16f*b):new Color(.12f,.08f,.16f,s*.44f));
                }
            }
        }
        sealed class Cue : IDisposable
        {
            internal int Id,StartFrame,EndFrame,Peak,Last=-1;
            internal float Start,Wait,Sign;
            internal RoleModel Caster,Offering;
            internal RoleModel[] Actors;
            internal Echo[] Shadows;
            internal Vector2[] Points;
            internal Vector2 Origin,Loss;
            internal Player Film;
            internal Surface Panel;
            public void Dispose(){if(Shadows!=null)foreach(var fx in Shadows)fx?.Dispose();Panel?.Dispose();Film?.Dispose();}
        }
        readonly List<Cue> active=new();
        sealed class Halo : IDisposable
        {
            internal Player Film;
            internal Surface Panel;
            internal int Seen;
            public void Dispose(){Panel?.Dispose();Film?.Dispose();}
        }
        readonly Dictionary<int,Halo> halos=new();
        readonly List<int> expired=new();
        int cycle;
        Player Open(int id){
            if(spriteShader==null||!spriteShader.isSupported){
                spriteShader=Shader.Find("Sprites/Default");
                if(spriteShader==null||!spriteShader.isSupported)spriteShader=Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default");
                if(spriteShader==null||!spriteShader.isSupported)throw new InvalidOperationException("无可用精灵着色器");
            }
            var clip=new Player(context.Paths.ModDirectory,id,spriteShader);
            if(clip.Pack.Depth==2)fullFrame??=new byte[clip.Pack.Size];
            else smallFrame??=new byte[clip.Pack.Size];
            return clip;
        }
        static bool Present(RoleModel m)=>m!=null&&m.gameObject.activeInHierarchy&&
            (m.Trans_Center!=null||m.SpriteRender!=null||m.Trans_Base!=null);
        static Vector3 Position(RoleModel m)
        {
            if(m.Trans_Center!=null)return m.Trans_Center.position;
            if(m.SpriteRender!=null)return m.SpriteRender.bounds.center;
            return m.Trans_Base.position;
        }
        float Height(RoleModel m)
        {
            var body=m.SpriteRender;
            float h=0;
            if(m.Trans_Base!=null&&m.Trans_Head!=null)
                h=Mathf.Abs(view.WorldToScreenPoint(m.Trans_Head.position).y-view.WorldToScreenPoint(m.Trans_Base.position).y);
            if(h<8&&body!=null){
                var bounds=body.bounds;
                h=Mathf.Abs(view.WorldToScreenPoint(bounds.center+view.transform.up*bounds.size.y).y-
                    view.WorldToScreenPoint(bounds.center).y);
            }
            return Mathf.Clamp(h,view.pixelHeight*.13f,view.pixelHeight*.35f);
        }
        void Include(RoleModel m,bool initial=false)
        {
            var body=m.SpriteRender;
            int layer=body!=null?body.sortingLayerID:0,order=body!=null?body.sortingOrder:0;
            for(var node=m.transform;node!=null;node=node.parent){
                if(!node.TryGetComponent(out SortingGroup group)||!group.enabled)continue;
                layer=group.sortingLayerID;order=group.sortingOrder;
                if(group.sortAtRoot)break;
            }
            if(initial){sortLayer=layer;low=high=order;}
            else if(layer==sortLayer){low=Math.Min(low,order);high=Math.Max(high,order);}
        }
        void Prepare(RoleModel m,Camera cam)
        {
            int layer=m.SpriteRender!=null?m.SpriteRender.gameObject.layer:m.gameObject.layer;
            if(stage==null||view!=cam||sceneLayer!=layer){
                ClearStage();view=cam;sceneLayer=layer;
                stage=new GameObject("BetterSpellVfx"){layer=layer};
            }
            Include(m,active.Count==0);
            if(active.Count==0){
                unit=Height(m);depth=view.WorldToScreenPoint(Position(m)).z;
            }
        }
        Vector2 Project(RoleModel m){
            Vector3 q=view.WorldToScreenPoint(Position(m));
            return new Vector2((q.x-view.pixelWidth*.5f)/unit,(q.y-view.pixelHeight*.5f)/unit);
        }
        // 头像旁的牌面依据本次施加结果选择，不能根据当前角色的幸运值再次掷骰。
        int SelectFilm(int id,int phase,List<BattleRole> targets,BattleRole caster)
        {
            if(phase==4)return 120;
            if(id==30&&phase==3)return 130;
            if(id!=32||phase==1)return id;
            int choice=FindCast(caster,32)?.Tarot??0;
            if(choice>=1055&&choice<=1058)return choice==1055?32:3200+choice-1055;
            if(targets!=null)foreach(var r in targets)for(int i=1055;i<=1058;i++)
                if(Held(r,i)!=null)return i==1055?32:3200+i-1055;
            return 0;
        }
        static int Cut(int id) => id switch {
            1 or 14 or 15 or 19=>108,
            16 or 23 or 25=>90,
            8=>15,10=>19,22=>34,26=>32,29=>19,
            _=>0
        };
        bool Show(int id,BattleRole caster,List<BattleRole> targets,int phase,float duration,float peak)
        {
            if(caster==null||active.Count>=12)return false;
            var fight=caster.CurFightContent;
            var cam=fight?.Room?.RoomEntity?.Cam??CoreHelper.MapCam;
            var m=caster.Model;
            if(!Present(m)&&fight==null)m=CoreHelper.ControlledRoleEntity?.Model;
            if(cam==null||!cam.isActiveAndEnabled||!Present(m)||cam.pixelHeight<2||
                cam.WorldToScreenPoint(Position(m)).z<=cam.nearClipPlane)return false;
            int key=SelectFilm(id,phase,targets,caster);
            if(key==0)return false;
            int cut=Cut(id);
            // 检定前没有牌面或低语正负结果，留到原生分支实际触发后再起画。
            if(phase==1&&cut==0)return File.Exists(Path.Combine(context.Paths.ModDirectory,"resource",key+".bfx"));
            var roles=new List<RoleModel>();
            void Add(BattleRole r){
                var a=r==caster?m:r?.Model;
                if(Present(a)&&!roles.Contains(a))roles.Add(a);
            }
            if(targets!=null)foreach(var r in targets)Add(r);
            RoleModel sacrifice=m;
            // 咒逐的原生效果选中我方，帷幕需要从友方阵前扫到敌方末位。
            if(id==23&&fight!=null){
                roles.Clear();
                void Enemy(BattleRole r){if(r!=null&&!r.IsDeath&&!r.IsRemoved&&!r.IsEscape)Add(r);}
                if(caster.IsAlly){foreach(var r in fight.CurWaveEnemies)Enemy(r);}
                else{foreach(var r in fight.Allies)Enemy(r);}
                if(roles.Count==0)roles.Add(m);
            }
            if(fight!=null){
                bool offered=false;
                void Member(BattleRole r){
                    if(r==null||r.IsDeath||r.IsRemoved||r.IsEscape||!Present(r.Model))return;
                    if(id==19&&!offered){sacrifice=r.Model;offered=true;}
                    if(id is 5 or 7 or 24 or 33)Add(r);
                }
                if(id is 5 or 7 or 19 or 24 or 33){
                    if(caster.IsAlly){foreach(var r in fight.Allies)Member(r);}
                    else{foreach(var r in fight.CurWaveEnemies)Member(r);}
                }
            }
            if(roles.Count==0){
                if(phase>=2&&fight!=null)return false;
                roles.Add(m);
            }
            Prepare(m,cam);
            foreach(var a in roles)Include(a);
            var q=new Cue{Id=key,Caster=m,Actors=roles.ToArray(),Points=new Vector2[roles.Count],Offering=sacrifice,
                Origin=Project(m),Loss=Project(sacrifice),Sign=caster.IsAlly?1:-1,Start=Time.time};
            for(int i=0;i<q.Actors.Length;i++)q.Points[i]=Project(q.Actors[i]);
            try{
                q.Film=Open(key);
                var pack=q.Film.Pack;
                q.Peak=pack.Peak;
                q.StartFrame=phase>=2?cut:0;
                q.EndFrame=phase==1?cut:pack.Frames;
                if(phase==1)q.Wait=Math.Max(0,duration-cut/60f);
                else if(phase==0||phase==4){
                    // 单招前摇跟随原版节点，短招不为填满规则等待而拉长。
                    q.Wait=Math.Max(0,peak-pack.Peak/60f);
                }else if(id is not (30 or 32))q.Wait=Math.Max(0,peak-(pack.Peak-cut)/60f);
                q.Film.Read(q.StartFrame,fullFrame);
                q.Panel=new Surface(stage,q.Film);
                // 原版结束吟唱时可能提前进入命中段，禁止续播旧的前奏。
                if(phase==2||phase==3)for(int i=active.Count-1;i>=0;i--){
                    var old=active[i];
                    if(old.Id==id&&old.EndFrame==cut&&(old.Caster==m||id is 15 or 25)){
                        active.RemoveAt(i);old.Dispose();break;
                    }
                }
                active.Add(q);
                return true;
            }catch{q.Dispose();throw;}
        }

        // 预览角色身高约 220 像素。目标走位重新投影，镜头深度不影响施法与命中的相对位置。
        void PositionFilm(Cue q)
        {
            if(Present(q.Caster))q.Origin=Project(q.Caster);
            if(Present(q.Offering))q.Loss=Project(q.Offering);
            for(int i=0;i<q.Points.Length;i++)if(Present(q.Actors[i]))q.Points[i]=Project(q.Actors[i]);
            int id=q.Id;
            Vector2 a=q.Origin,b=q.Points[0],left=b,right=b;
            float sign=q.Sign,h=1/BodyHeight;
            bool aimed=id is 1 or 6 or 8 or 10 or 11 or 12 or 14 or 16 or 17 or 19 or 22 or 23 or 30 or 34 or 120 or 130;
            foreach(var p in q.Points){
                if(p.x<left.x)left=p;
                if(p.x>right.x)right=p;
            }
            Vector2 center=(left+right)*.5f;
            if(aimed&&Mathf.Abs(center.x-a.x)>.32f)sign=Mathf.Sign(center.x-a.x);
            Vector2 Axis(float x)=>Vector2.right*(sign*x*h);
            void Part(float l,float r,Vector2 u,Vector2 v){
                q.Panel.Slice(l/1280,r/1280,u,v,436*h,284*h,1);
            }
            void Single(Vector2 where,float x){
                Part(0,1280,where-Axis(x),where+Axis(1280-x));
            }
            void Bridge(float x1,float x2,Vector2 from,Vector2 to){
                if((to.x-from.x)*sign<.6f){Single(to,x2);return;}
                float band=Mathf.Min(124,Mathf.Abs(to.x-from.x)/h*.35f);
                Part(0,x1+band,from-Axis(x1),from+Axis(band));
                Part(x1+band,x2-band,from+Axis(band),to-Axis(band));
                Part(x2-band,1280,to-Axis(band),to+Axis(1280-x2));
            }
            if(id is 15 or 25)Single(q.StartFrame==0&&q.EndFrame==Cut(id)?(a+Axis(339)):a,605);
            else if(id is 5 or 7 or 24 or 33){
                if(right.x-left.x<1.35f)Single(center,325);
                else Bridge(205,445,sign>0?left:right,sign>0?right:left);
            }
            else if(id==23){
                var far=sign>0?right:left;
                if((far.x-a.x)*sign>.85f)Bridge(325,1080,a,far);else Single(a,325);
            }
            else if(id is 8 or 12 or 19 or 22 or 120){
                // 前段连到首个受击点。中间目标重用完整冲击区域，尾段保持向后贯穿。
                int n=q.Points.Length;
                Vector2 first=sign>0?left:right,last=sign>0?right:left;
                var origin=id==19?q.Loss:a;
                float sx=id==19?445:325;
                if((first.x-origin.x)*sign<.8f)origin=first-Axis(850-sx);
                Part(0,sx,origin-Axis(sx),origin);
                Part(sx,735,origin,first-Axis(115));
                if(n>1&&right.x-left.x>.73f){
                    Vector2 tail=first-Axis(115);
                    for(int i=0;i<n-1;i++){
                        var edge=Vector2.Lerp(first,last,(i+.5f)/(n-1));
                        Part(735,965,tail,edge);tail=edge;
                    }
                    Part(965,1280,tail,last+Axis(200));
                }else Part(735,1280,first-Axis(115),first+Axis(430));
            }
            else if(id==30)Bridge(325,560,a,b);
            else if(aimed){
                for(int i=0;i<q.Points.Length;i++){
                    var target=q.Points[i];
                    if(i==0)Bridge(325,880,a,target);
                    else Part(668,1150,target-Axis(212),target+Axis(270));
                }
            }
            else if(id is 28 or 29 or 31 or 32 or 3201 or 3202 or 3203)Single(b,325);
            else Single(a,325);
        }
        readonly Dictionary<BattleRole,int> pile=new();
        readonly Dictionary<BattleRole,Vector2> pinned=new();
        readonly Dictionary<BattleRole,float> sizes=new();
        readonly HashSet<int> failedStatus=new();
        void PaintStatus(float now)
        {
            pile.Clear();pinned.Clear();sizes.Clear();cycle++;
            bool selected=active.Count!=0;
            foreach(var aura in statuses){
                var r=aura.Role;
                if(r==null)continue;
                if(pile.TryGetValue(r,out int n)){pile[r]=n+1;continue;}
                var m=r.Model;var cam=r.CurFightContent?.Room?.RoomEntity?.Cam;
                if(cam==null)cam=CoreHelper.MapCam;
                if(!Present(m)||cam==null||!cam.isActiveAndEnabled||cam.pixelHeight<2||
                   cam.WorldToScreenPoint(Position(m)).z<=cam.nearClipPlane||
                   (m.SpriteRender!=null&&m.SpriteRender.forceRenderingOff))continue;
                if(!selected){Prepare(m,cam);selected=true;}
                if(view!=cam)continue;
                Include(m);
                pile[r]=1;
                float height=Height(m);
                var at=Project(m);
                if(m.Trans_Base!=null)
                    at.y=(cam.WorldToScreenPoint(m.Trans_Base.position).y-view.pixelHeight*.5f+height*.48f)/unit;
                pinned[r]=at;sizes[r]=height/unit;
            }
            foreach(var aura in statuses){
                var r=aura.Role;
                if(r==null||!pinned.TryGetValue(r,out var center))continue;
                int id=2000+aura.Id;
                if(aura.Id==1059){
                    int stones=Mathf.Clamp((aura.Layers+5)/6,1,6);
                    if(stones<6)id=4100+stones;
                }
                if(failedStatus.Contains(id))continue;
                try{
                    if(!halos.TryGetValue(id,out var halo)){
                        halo=new Halo{Film=Open(id)};
                        halos[id]=halo;
                        halo.Panel=new Surface(stage,halo.Film);
                    }
                    if(halo.Seen!=cycle){
                        halo.Film.Read((int)(now*30)%60,smallFrame);
                        halo.Seen=cycle;
                    }
                    // 同种状态只解码一次，多人共享。避免大量状态同时出现时把脸和动作盖住。
                    float size=208f/BodyHeight*sizes[r],side=r.IsAlly?size:-size;
                    float gain=active.Count>0?.48f:r.CurFightContent==null?.78f:1f;
                    gain*=Mathf.Min(1,(now-aura.Start)*6)/Mathf.Sqrt(1+.36f*(pile[r]-1));
                    float pulse=Mathf.Clamp01(1-(now-aura.Changed)*3);
                    gain=Mathf.Min(1,gain+.13f*pulse);
                    halo.Panel.Slice(0,1,center-Vector2.right*side,center+Vector2.right*side,size,size,gain);
                }catch(Exception ex){
                    failedStatus.Add(id);
                    Warn("状态 "+aura.Id+" 保留原版 "+ex.Message);
                }
            }
            expired.Clear();
            foreach(var pair in halos){
                var halo=pair.Value;
                if(halo.Seen==cycle&&!failedStatus.Contains(pair.Key))halo.Panel.Flush(halo.Film,sortLayer,low,high);
                else {halo.Dispose();expired.Add(pair.Key);}
            }
            foreach(int k in expired)halos.Remove(k);
        }
        void Tick()
        {
            if(active.Count==0&&statuses.Count==0&&halos.Count==0)return;
            float now=Time.time;
            PaintStatus(now);
            if(stage==null||view==null||!view.isActiveAndEnabled){ClearStage();return;}
            var mid=new Vector3(view.pixelWidth*.5f,view.pixelHeight*.5f,depth);
            var anchor=view.ScreenToWorldPoint(mid);
            stage.transform.SetPositionAndRotation(anchor,view.transform.rotation);
            stage.transform.localScale=Vector3.one*Vector3.Distance(anchor,view.ScreenToWorldPoint(mid+Vector3.up*unit));
            for(int i=active.Count-1;i>=0;i--){
                var cue=active[i];
                float time=now-cue.Start-cue.Wait;
                if(time<0)continue;
                int f=cue.StartFrame+(int)(time*60f);
                // 慢机跳帧时保证越过命中的第一帧仍能看到主峰。
                if(cue.Last<cue.Peak&&f>cue.Peak&&cue.Peak<cue.EndFrame&&f<cue.Peak+12)f=cue.Peak;
                if(f<cue.EndFrame){
                    try{
                        cue.Film.Read(f,fullFrame);
                        PositionFilm(cue);
                        Echoes(cue,f);
                        cue.Panel.Flush(cue.Film,sortLayer,low,high);
                        cue.Last=f;
                        continue;
                    }catch(Exception ex){Warn("演出 "+cue.Id+" 读取中断 "+ex.Message);}
                }
                cue.Dispose();active.RemoveAt(i);
            }
        }
        void ClearStage()
        {
            foreach(var cue in active)cue.Dispose();
            foreach(var halo in halos.Values)halo.Dispose();
            active.Clear();halos.Clear();pile.Clear();pinned.Clear();sizes.Clear();failedStatus.Clear();
            if(stage!=null){stage.SetActive(false);Object.Destroy(stage);}
            stage=null;view=null;
        }
        void DisposeStage(){ClearStage();spriteShader=null;fullFrame=smallFrame=null;}
    }
}
