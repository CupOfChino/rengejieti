using System;
using System.IO;
using System.Collections.Generic;
using System.Threading.Tasks;
using Newtonsoft.Json;
using BusCombat;
using Game;
using UnityEngine;

namespace RienPartner
{
    internal static partial class Rien
    {
        static partial class Aura
        {
            static RienOfficial official;
            static RienOfficial Book {
                get {
                    if(official!=null)return official;
                    using var source=new StreamReader(Open("official-index.part"));
                    var data=JsonConvert.DeserializeObject<RienOfficial>(source.ReadToEnd());
                    if(data?.version!=1||data.moves.Count!=56||data.parts<=0)
                        throw new InvalidDataException("里恩官方图层清单");
                    data.SizeEffects();
                    return official=data;
                }
            }
            static RienOfficial.Move ActionOf(int id,bool open,bool finale)=>
                Book.moves[RienMoves.OfficialKey(id,open,finale)];
            internal static bool Crosses(int id,bool open,bool finale,bool last){
                try{
                    var m=ActionOf(id,open,finale);
                    return m.X(m.End(finale,id,last)-.001f,open)>.5f;
                }catch(Exception ex){Plugin.Warn("武器落点 "+ex.Message);return false;}
            }
            // 只在本次行动持有最近六块。后台预读字节流，按帧解码贴图始终留在主线程。
            sealed class OfficialParts : IDisposable
            {
                readonly Dictionary<int,BinaryReader> cache=new();
                readonly Queue<int> order=new();
                ReadAhead warm;
                int pending=-1;
                static string Filename(int n)=>"official-"+n+".part";
                internal void Prepare(int block){
                    if(block==pending||cache.ContainsKey(block))return;
                    warm?.Dispose();warm=new ReadAhead(Filename(block));pending=block;
                }
                internal byte[] Read(int[] info){
                    int id=info[0];
                    if(id<0||id>=Book.parts||info[2]<=0||info[2]>2097152)throw new InvalidDataException("图层块范围");
                    if(!cache.TryGetValue(id,out var reader)){
                        if(order.Count>=6){int old=order.Dequeue();cache[old].Dispose();cache.Remove(old);}
                        string name=Filename(id);
                        reader=new BinaryReader(warm?.Take(name)??Open(name));
                        if(pending==id){warm.Dispose();warm=null;pending=-1;}
                        cache.Add(id,reader);order.Enqueue(id);
                    }
                    reader.BaseStream.Position=info[1];
                    var png=reader.ReadBytes(info[2]);
                    if(png.Length!=info[2])throw new EndOfStreamException(Filename(id));
                    return png;
                }
                public void Dispose(){
                    warm?.Dispose();
                    foreach(var item in cache.Values)item.Dispose();
                    cache.Clear();order.Clear();
                }
            }
            sealed class OfficialLayer : IDisposable
            {
                readonly OfficialParts parts;
                SpriteRenderer layer;
                Texture2D texture;
                int[] previous;
                readonly Color tint;
                internal OfficialLayer(SpriteRenderer root,OfficialParts source,int order,SpriteRenderer actor=null){
                    parts=source;
                    layer=Layer(root,"official",order);layer.enabled=false;
                    if(actor!=null){layer.sharedMaterial=actor.sharedMaterial;layer.color=actor.color;}
                    tint=layer.color;
                }
                internal void Hide(){if(layer!=null)layer.enabled=false;}
                void Draw(int[] info,Vector3 center,Quaternion view,bool flip,float ppu){
                    if(previous!=info){
                        if(texture==null)texture=ShowTexture();
                        var old=layer.sprite;
                        if(!ImageConversion.LoadImage(texture,parts.Read(info),false)||texture.width!=info[5]||texture.height!=info[6])
                            throw new InvalidDataException("官方图层 "+info[0]+"/"+info[1]);
                        layer.sprite=SpriteOf(texture,new Vector2(.5f,.5f),ppu);
                        Drop(old);previous=info;
                    }
                    layer.transform.position=center;layer.transform.rotation=view;
                    layer.flipX=flip;layer.enabled=true;
                }
                internal void Pose(RienOfficial.Art art,Vector3 foot,Quaternion view,int side,float unit,float alpha=1){
                    if(art==null){Hide();return;}
                    int[] a=Book.sheets[art.id][0];
                    float ppu=2*art.ppu/unit;
                    var delta=new Vector3(side*(a[5]*.5f-art.px),a[6]*.5f-art.py,0)/ppu;
                    layer.color=new Color(tint.r,tint.g,tint.b,tint.a*alpha);
                    Draw(a,foot+view*delta,view,side<0,ppu);
                }
                // 两次录制的粒子初始角分别从 32.56 和 -80.91 度开始，在同一刀线上叠加。
                static readonly float[] MaskAngles={32.56f,33.52f,34.10f,34.55f,34.75f,34.84f,34.88f,34.86f,34.79f};
                static readonly float[] OpenAngles={-80.91f,-82.01f,-82.31f,-82.94f,-83.15f,-83.17f,-83.22f,-83.32f,-83.45f};
                internal void Effect(RienOfficial.Effect fx,int frame,Vector3 anchor,Quaternion view,int side,float unit,bool open,bool soft){
                    var sheet=Book.sheets[fx.id];
                    if(frame<0||frame>=sheet.Length||sheet[frame].Length==0){Hide();return;}
                    var a=sheet[frame];
                    if(fx.core){
                        float angle=(open?OpenAngles:MaskAngles)[Math.Min(frame,8)];
                        view*=Quaternion.Euler(0,0,side*(RienTiming.CutAngle-angle));
                    }
                    float ppu=150f/(unit*fx.scale);
                    var delta=new Vector3(-side*(a[3]+a[5]*.5f),-a[4]-a[6]*.5f,0)/ppu;
                    layer.color=new Color(1,1,1,soft?.38f:1f);
                    Draw(a,anchor+view*delta,view,side>0,ppu);
                    if(frame+1<sheet.Length&&sheet[frame+1].Length>0&&sheet[frame+1][0]!=a[0])
                        parts.Prepare(sheet[frame+1][0]);
                }
                internal void Keep(Stage stage){
                    if(previous==null||!layer.enabled)return;
                    stage.Keep(layer,texture);layer=null;texture=null;previous=null;
                }
                public void Dispose(){
                    if(layer!=null){layer.gameObject.SetActive(false);Drop(layer.sprite);Drop(layer.gameObject);}
                    Drop(texture);layer=null;texture=null;previous=null;
                }
            }

            // 同一靶位上的反馈续到下一段。模型被其他动作接管后不再覆盖它的位置。
            sealed class ImpactMotion
            {
                readonly BattleRole target;
                readonly CombatMotion.Actor motion;
                Vector3 lastLocal;
                public Vector3 Offset {get;private set;}
                internal ImpactMotion(BattleRole role){
                    target=role;motion=new CombatMotion.Actor(role);lastLocal=role.Model.transform.localPosition;
                }
                internal bool Owns(BattleRole role)=>role==target&&target?.Model!=null&&motion.IsCurrent&&
                    target.Model.transform.localPosition==lastLocal;
                internal void Move(Vector3 delta){
                    if(!Owns(target)||!Alive(target))return;
                    motion.Move(motion.OriginalWorld+delta);Offset=delta;
                    lastLocal=target.Model.transform.localPosition;
                }
                internal void Restore(){if(Owns(target)&&Offset.sqrMagnitude>0)motion.Restore();}
            }

            static bool PlayingWeapon(BattleRole x,SpriteRenderer body,CombatMotion.Actor motion,Stage stage)=>
                body!=null&&stage!=null&&Get(x).Stage==stage&&(motion==null||motion.IsCurrent)&&
                Alive(x)&&BattleHelper.IsInBattle&&!BattleHelper.GameOptionIsBreak;
            static void PositionWeapon(View fx,Stage stage,CombatMotion.Actor motion,SpriteRenderer actor,
                Vector3 feet,Vector3 right,int facing){
                fx.Moving=true;fx.MovingFeet=stage.LastFoot=feet;
                fx.Eye=feet+stage.Rotation*Vector3.up*stage.Height*.86f;
                actor.forceRenderingOff=true;Face(fx,actor,facing,right);
                motion?.Move(feet+stage.Offset);
            }
            // 换手只在原位收放。第六帧直接画下一段的首姿，人物不随烟移动。
            internal static async Task Handoff(BattleRole x,BattleRole y,int next,int side,bool open,CombatMotion.Actor motion){
                var actor=Body(x);var target=Body(y);var fx=Get(x);var stage=fx.Stage;
                if(actor==null||target==null||stage==null)return;
                SpriteRenderer front=null,back=null;Texture2D texture=null;Film film=null;
                OfficialLayer[] incoming=null;
                try{
                    var m=ActionOf(next,open,stage.Finale);var clip=Meta(9);
                    stage.Ink.Begin(9);
                    using var audio=Sound.Track(x,886210,false);
                    var view=stage.Rotation;var right=view*Vector3.right;
                    float unit=stage.Height/184f,rate=RienTiming.Speed(9,stage.Finale);
                    int oldSide=stage.Side(y,target,right);
                    var origin=stage.LastFoot;
                    var dest=stage.Ground(y,target)-right*(side*81*unit*m.X(m.land,open));
                    var carry=stage.ResponseFor(y);
                    var last=carry?.Offset??Vector3.zero;
                    front=Layer(target,"handoff",3);back=Layer(target,"ink",-1);
                    back.transform.SetParent(front.transform,false);
                    front.transform.rotation=view;front.transform.localScale=new Vector3(.58f,1,1);
                    texture=ShowTexture();
                    film=new Film(clip.filename,clip.count,new Vector2(clip.x/800f,1-clip.y/480f),
                        .6f/unit,front,back,warm:stage.Next);
                    stage.Next=null;
                    incoming=new OfficialLayer[3];
                    var first=m.Pose(0,0);
                    if(first!=null)stage.Blocks.Prepare(Book.sheets[first.id][0][0]);
                    int prepared=0;
                    int frame=-1;
                    for(float t=0;t<clip.count&&target!=null&&PlayingWeapon(x,actor,motion,stage);t+=Mathf.Min(.05f,Time.deltaTime)*rate){
                        int f=(int)t;
                        bool before=t<RienTiming.SwitchFrame;
                        if(f!=frame){film.Draw(texture,f);frame=f;}
                        audio?.Step(t/rate,stage.Ink);
                        int direction=before?oldSide:side;
                        var here=before?origin:dest;
                        front.transform.position=here;front.flipX=back.flipX=direction>0;
                        front.color=back.color=new Color(1,1,1,RienTiming.SwitchInk(t));
                        // 烟幕合拢时分帧上传下一招的首姿与挂件。只在切点换边，不拖着人横穿屏幕。
                        while(prepared<3&&(!before||t>=2+prepared)){
                            int lane=prepared++;
                            var layer=incoming[lane]=new OfficialLayer(target,stage.Blocks,lane,lane==0?actor:null);
                            layer.Pose(m.Pose(lane,0),dest,view,side,unit*81);
                            layer.Hide();
                        }
                        float opacity=RienTiming.SwitchAlpha(t);
                        if(before)stage.Fade(opacity);
                        else{
                            stage.Release();
                            for(int j=0;j<3;j++)incoming[j].Pose(m.Pose(j,0),here,view,side,unit*81,opacity);
                        }
                        carry?.Move(last*(1-.55f*RienTiming.Ease(t/clip.count)));
                        PositionWeapon(fx,stage,motion,actor,here,right,direction);
                        await Task.Yield();
                    }
                    if(stage==fx.Stage&&prepared==3){stage.Incoming=incoming;incoming=null;}
                }catch(Exception e){Plugin.Warn("里恩换手 "+e.Message);}
                finally{
                    if(incoming!=null)foreach(var layer in incoming)layer?.Dispose();
                    ReleaseFilm(film,texture,front,back);
                }
            }

            internal static async Task ShowWeapon(BattleRole x,BattleRole y,int index,int rings,int side,
                Func<Task> contact,CombatMotion.Actor motion,int following,int previous,bool first,bool last,bool open){
                var actor=Body(x);var target=Body(y);var fx=Get(x);var stage=fx.Stage;
                if(actor==null||actor.sprite==null||target==null||stage==null){
                    if(contact!=null)await contact();
                    return;
                }
                var layers=new List<OfficialLayer>();
                var extras=new List<SpriteRenderer>();
                RienRift rift=null;
                StrikeLight slash=null;
                Task impact=null;
                bool played=false,missed=contact==null;
                try{
                    var key=RienMoves.OfficialKey(index,open,stage.Finale);
                    var m=Book.moves[key];
                    float from=m.Start(stage.Finale,index,previous),to=m.End(stage.Finale,index,last);
                    float landing=!first&&from==0?m.land:0;
                    var view=stage.Rotation;var right=view*Vector3.right;var up=view*Vector3.up;
                    var aim=stage.Ground(y,target);
                    float h=stage.Height,unit=h*81/184;
                    var response=stage.ResponseFor(y,!missed||m.upper);
                    var carry=response?.Offset??Vector3.zero;
                    float settle=Mathf.Clamp(m.first-from,.055f,.155f);
                    stage.Ink.Begin(index);
                    using var sound=Sound.Official(x,key,from,to);
                    var ready=stage.TakeIncoming();
                    if(ready!=null)layers.AddRange(ready);
                    else for(int j=0;j<3;j++)layers.Add(new OfficialLayer(target,stage.Blocks,j,j==0?actor:null));
                    foreach(var e in m.layers)
                        layers.Add(new OfficialLayer(target,stage.Blocks,e.dash?-1:e.core?8:3));
                    for(int j=0;j<rings;j++){
                        var ring=Layer(actor,"shin",6);extras.Add(ring);ring.sprite=Art(2);
                        ring.transform.localScale=Vector3.one*h*.245f;
                    }
                    if(m.rift>0&&m.rift<to){
                        slash=new StrikeLight(target,37);
                        if(!missed)rift=RienRift.Create(target);
                    }
                    int beat=0,limit=m.beats.Length;
                    while(beat<limit&&m.beats[beat].t<from-.00001f)beat++;
                    while(limit>beat&&m.beats[limit-1].t>=to-.000001f)limit--;
                    if(limit==beat)throw new InvalidDataException("缺少命中点 "+key);
                    int missBeat=m.upper?beat:limit-1;
                    stage.Release();
                    if(following>=0)stage.Prepare(following);
                    float s=from;
                    while((s<to||beat<limit)&&PlayingWeapon(x,actor,motion,stage)&&(target!=null||played)){
                        // 低帧率也逐个经过打点，不把多次反馈结算成多次伤害。
                        bool touch=beat<limit&&s>=m.beats[beat].t-.000001f;
                        if(touch)s=m.beats[beat].t;
                        float distance=m.X(Math.Max(s,landing),open);
                        var feet=aim-right*(side*unit*distance);
                        PositionWeapon(fx,stage,motion,actor,feet,right,distance>.2f?-side:side);
                        var recoil=m.Recoil(s,from,missed);
                        var delta=carry*(1-RienTiming.Ease((s-from)/settle))+
                            (up*recoil.y-right*(side*recoil.x))*unit;
                        response?.Move(delta);
                        var chest=aim+delta+up*(h*.52f);
                        sound?.Step(s,stage.Ink);
                        for(int j=0;j<3;j++)layers[j].Pose(m.Pose(j,s),feet,view,side,unit);
                        for(int j=0;j<m.layers.Length;j++){
                            var e=m.layers[j];
                            var layer=layers[j+3];
                            if(layer==null||s<e.t)continue;
                            // 透明帧和穿身前的暂隐仍复用同一贴图。独立特效播完就释放，人物三轨留给接招。
                            if(s>=e.end){
                                layer.Dispose();layers[j+3]=null;
                                continue;
                            }
                            // 闪避仍挥出武器，但不在闪开的敌人身上播放命中闪光。
                            bool hidden=(missed&&e.hit&&!e.core)||(e.dash&&m.rift>0&&s+1e-7f<m.rift);
                            int f=hidden?-1:e.Frame(s);
                            layer.Effect(e,f,e.hit?chest:feet,view,side,unit,open,e.ready&&e.t<landing);
                        }
                        for(int j=0;j<extras.Count;j++){
                            var tr=extras[j].transform;
                            tr.position=feet+up*(h*.54f)-right*(h*side*(.21f+.038f*(j-(rings-1)*.5f)));
                            tr.rotation=view*Quaternion.Euler(0,0,side*18f);
                        }
                        if(slash!=null){
                            float age=(s-m.rift)*RienTiming.AttackRate;
                            float available=(to-m.rift)*RienTiming.AttackRate;
                            slash.RaisedScythe(age,feet,view,side,unit);
                            slash.PaintSpace(age,side,chest,view,h*1.25f,available);
                            rift?.Paint(BattleHelper.BattleCam??Camera.main,chest,feet+up*(h*.52f),view,h,side,
                                RienTiming.CutClock(age,available),age);
                        }
                        if(touch){
                            if(missed&&beat==missBeat&&Enemy(x,y)&&y.Model!=null)y.Model.Hud?.ShowMissTip(y.Model.transform);
                            if(++beat==limit&&!missed){played=true;impact=contact();}
                        }
                        await Task.Yield();
                        s+=Mathf.Min(.05f,Time.deltaTime);
                    }
                    if(stage==fx.Stage&&Alive(x)&&!BattleHelper.GameOptionIsBreak)layers[0].Keep(stage);
                }catch(Exception ex){Plugin.Warn("里恩官方演出 "+index+" 中断 "+ex.Message);}
                finally{
                    slash?.Dispose();rift?.Dispose();
                    foreach(var item in extras)if(item!=null)Drop(item.gameObject);
                    foreach(var layer in layers)layer?.Dispose();
                }
                if(impact!=null)await impact;
                else if(!played&&!missed&&PlayingWeapon(x,actor,motion,stage)&&Enemy(x,y))await contact();
            }
        }
    }
}
