using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using BusCombat;
using Game;
using Newtonsoft.Json;
using UnityEngine;
using static BusCombat.BusCinema;

namespace RienPartner
{
    internal static partial class Rien
    {
        static BattleReel playing;
        static IDisposable border;
        static SceneLyrics roofLyrics;
        static Dictionary<string,CinemaTrack> tracks;
        static void ReleaseCinema(bool releaseMedia=true){
            try{
                var old=playing;playing=null;
                Cancel(old);border?.Dispose();border=null;
                if(roofLyrics!=null)roofLyrics.Dispose();
                roofLyrics=null;
            }finally{if(releaseMedia)RoofMedia.End();}
        }
        static byte[] CinemaImage(string id){
            string name=id=="grip"?id:"skill_"+id;
            using var stream=typeof(Plugin).Assembly.GetManifestResourceStream("Rien.Cinema."+name+".png");
            if(stream==null)return null;
            using var data=new MemoryStream();
            stream.CopyTo(data);return data.ToArray();
        }
        static CinemaTrack CameraTrack(bool opening){
            if(tracks==null){
                using var stream=typeof(Plugin).Assembly.GetManifestResourceStream("Rien.Cinema.track");
                using var reader=new StreamReader(stream);
                string json=reader.ReadToEnd();
                tracks=JsonConvert.DeserializeObject<Dictionary<string,CinemaTrack>>(json.Substring(json.IndexOf('{')));
            }
            return tracks[opening?"opening":"mask"];
        }
        // 全屏纹章可逐项换音，空路径保持静音。
        static void EmblemSounds(BattleReel reel,string audio){
            var file=Path.Combine(Sound.ResourceRoot,"屋顶","开场音效.js");
            if(!File.Exists(file))return;
            try{
                string raw=File.ReadAllText(file);
                var rows=Newtonsoft.Json.Linq.JArray.Parse(raw.Substring(raw.IndexOf('[')).TrimEnd('\n','\r',' ',';'));
                foreach(var row in rows){
                    if(row is not Newtonsoft.Json.Linq.JArray a||a.Count!=4)continue;
                    var name=((string)a[2]??"").Trim().Replace('\\','/');
                    if(!name.EndsWith(".ogg",StringComparison.OrdinalIgnoreCase)||name.StartsWith("/")||
                       name.Contains(":")||name.Split('/').Contains(".."))continue;
                    var path=Path.Combine(audio,name);
                    if(File.Exists(path))reel.Cue((float)a[1],path,Mathf.Clamp01((float)a[3]));
                }
            }catch(Exception e){Plugin.Warn("开场音效配置无法读取 "+e.Message);}
        }
        // 同一组源时间供屋顶、假面调查员和原地换姿共用。短版只换算一次播放时间。
        static readonly (float time,string num)[] MaskSounds={
            (23.16f,"2"),(23.76f,"3"),(25.70f,"4"),(29.98f,"5")
        };
        static void Dubbing(BattleReel reel,bool opening,bool boss,CinemaTrack track){
            if(string.IsNullOrEmpty(Sound.ResourceRoot))return;
            string audio=Path.Combine(Sound.ResourceRoot,"sound");
            void Fx(float t,string group,string num,float volume=.83f){
                if(!boss)t=track.ShortElapsed(t);
                if(t>=0&&t<reel.Duration)
                    reel.Cue(t,Path.Combine(audio,"04 战斗音效","演出 "+group,"indexfather_"+group+"_"+num+".ogg"),volume);
            }
            void Voice(float t,string dir,string id,float seek=0){
                var path=Path.Combine(audio,"03 剧情与反应",dir);
                if(!Directory.Exists(path))return;
                var file=Directory.EnumerateFiles(path,id+" *.ogg").FirstOrDefault();
                if(file!=null)reel.Cue(t,file,1,seek);
            }
            if(opening){
                EmblemSounds(reel,audio);
                reel.AllowAudioTail=true;
                Fx(4.62f,"showsq","0");
                Voice(4.92f,"其他","9SV-BAT17-01",.001f);
                // 原长音轨 22.4–28.6 秒为留白。在留白内转到最后一句，保持原音高。
                Voice(29.53f,"其他","9SV-BAT17-01",28.47f);
                float[] hit={9.72f,14.31f,19.62f,25.57f,25.95f,28.30f,0,36.17f,37.64f};
                for(int i=0;i<hit.Length;i++)if(hit[i]>0)Fx(hit[i],"showsq",(i+1).ToString());
                // 41.73 秒的 sq_3 是摘面具开关的连按声，开场没有这个动作。
            }else{
                if(boss){
                    Fx(19.35f,"sq2","1");
                    float[] at={.72f,5.03f,10.34f,0,22.37f,29.97f};
                    for(int i=0;i<at.Length;i++)if(at[i]>0)Voice(at[i],"摘面具","9SV-BAT17-26-"+(i+1));
                }
                foreach(var cue in MaskSounds)Fx(cue.time,"sq2",cue.num);
            }
        }
        static partial class Aura
        {
            // 短版只取原画和脚点。左脸素材朝左，原生待机已翻成朝右，落地的面具也要随人物镜像。
            internal static async Task<bool> PartnerUnmask(BattleRole actor,State state){
                var fight=BattleHelper.FightContent;
                var body=Body(actor);
                if(fight==null||body==null||body.sprite==null||body.bounds.size.y<.01f)return false;
                var view=Get(actor);
                var feet=Foot(body);
                float unit=body.bounds.size.y/469f;
                bool hidden=body.forceRenderingOff,moving=view.Moving,started=false;
                var oldFeet=view.MovingFeet;var oldEye=view.Eye;
                SpriteRenderer pose=null;
                Texture2D texture=null;
                try{
                    var track=CameraTrack(false);
                    pose=Layer(body,"partner-mask",0);
                    pose.sharedMaterial=body.sharedMaterial;
                    texture=ShowTexture();
                    var mist=new SpriteRenderer[6];
                    var drops=new SpriteRenderer[9];
                    var flash=MaskLight(body,pose);
                    for(int i=0;i<mist.Length;i++)mist[i]=MaskLight(body,pose);
                    for(int i=0;i<drops.Length;i++)drops[i]=MaskLight(body,pose);
                    using var audio=Sound.MaskTrack(actor,track);
                    string last=null;
                    float start=Time.unscaledTime;
                    while(body!=null&&pose!=null&&Body(actor)==body&&Alive(actor)&&BattleHelper.IsInBattle&&
                        BattleHelper.FightContent==fight&&!BattleHelper.GameOptionIsBreak&&StateFor(actor)==state){
                        float elapsed=Time.unscaledTime-start;
                        if(elapsed>=track.ShortLength||elapsed>.25f&&Input.GetKeyDown(KeyCode.Space))break;
                        float t=track.ShortTime(elapsed);
                        var frame=track.Sample(t,1);
                        if(frame.Pose!=last){
                            var data=CinemaImage(frame.Pose);
                            Drop(pose.sprite);
                            if(data==null||!texture.LoadImage(data,false))throw new InvalidDataException(frame.Pose);
                            // 面具落地后画布加宽、加高，最后一姿的脚点也有偏移，不能靠图框居中。
                            pose.sprite=SpriteOf(texture,new Vector2(frame.Anchor/texture.width,1-450f/texture.height),1/unit);
                            last=frame.Pose;
                        }
                        var rotation=ScreenRotation();
                        pose.transform.SetPositionAndRotation(feet,rotation);
                        pose.flipX=PositionSide(body,null,rotation*Vector3.right)<0;
                        pose.color=body.color;
                        view.MovingFeet=feet;view.Eye=feet+rotation*Vector3.up*(unit*380);
                        view.Moving=body.forceRenderingOff=started=true;
                        MaskEffects(t,unit,pose.flipX,flash,mist,drops);
                        audio?.Step(elapsed);
                        await Task.Yield();
                    }
                    return true;
                }catch(Exception ex){Plugin.Warn("伙伴摘面具中断 "+ex);return started;}
                finally{
                    view.Moving=moving;view.MovingFeet=oldFeet;view.Eye=oldEye;
                    if(body!=null)body.forceRenderingOff=hidden;
                    if(pose!=null){pose.gameObject.SetActive(false);Drop(pose.sprite);Drop(pose.gameObject);}
                    Drop(texture);
                }
            }
            static SpriteRenderer MaskLight(SpriteRenderer body,SpriteRenderer pose){
                var light=Layer(body,"mask-light",1);
                light.transform.SetParent(pose.transform,false);
                light.sprite=RoofLights.Mist;
                return light;
            }
            static void MaskEffects(float t,float unit,bool flip,SpriteRenderer flash,SpriteRenderer[] mist,SpriteRenderer[] drops){
                // flipX 只翻人物贴图，烟、面具落地闪光和血丝的局部坐标另行翻转。
                float sign=flip?-1:1;
                void Place(SpriteRenderer r,float x,float y,float w,float h,Color color){
                    r.transform.localPosition=new Vector3(sign*x,y,0)*unit;
                    r.transform.localScale=new Vector3(w*unit,h*unit,1);
                    r.color=color;
                }
                for(int i=0;i<mist.Length;i++){
                    float p=Mathf.Repeat((float)i/mist.Length+t*.57f,1),w=9+37*p;
                    Place(mist[i],11+13*p+Mathf.Sin(5*p+i*.2f)*5,384+121*p,w,w*1.48f,
                        new Color(.93f,.94f,.93f,.32f*(1-p)));
                }
                flash.enabled=t>=24&&t<24.25f;
                if(flash.enabled)Place(flash,104,2,170,8,new Color(1,1,1,1-Ease(24,24.25f,t)));
                float age=(t-29.98f)/.86f;
                for(int i=0;i<drops.Length;i++){
                    var r=drops[i];r.enabled=age>=0&&age<1;
                    if(!r.enabled)continue;
                    float u=age*(93+37*Mathf.Sin(i*52));
                    Place(r,11+u,367-u*Mathf.Sin(i*8.5f)*.42f-age*age*53,18*(1-age),5,new Color(.73f,.01f,.014f,1-age));
                    r.transform.localRotation=Quaternion.Euler(0,0,-sign*(Mathf.Sin(i*8.5f)*24+45*age));
                }
            }
        }
        static async Task<bool> PlayCinema(BattleRole actor,bool opening){
            var fight=BattleHelper.FightContent;
            var state=StateFor(actor);
            if(fight==null||state==null||playing!=null)return false;
            bool boss=IsRoofBoss(actor);
            if(boss&&!RoofMedia.CanPlay(fight))return false;
            var reel=new BattleReel();
            try{
                var track=CameraTrack(opening);
                var lead=state.Mistaken?.Data?.Name??"调查员";
                var team=fight.Allies.Where(Alive).Take(3).ToArray();
#if DEP_CURRENT
                if(boss)Plugin.RoofLog($"镜头已接入屋顶图层 {RoofLayers.Count(k=>SceneMotion.Find(k)!=null)}/{RoofLayers.Length}，雾层 {Enumerable.Range(1,6).Count(i=>SceneMotion.Find("rien_roof_fog"+i)!=null)}/6");
#endif
                if(opening)reel.Opening=TakeOpening();
                reel.Load=CinemaImage;
                reel.Duration=boss?track.duration:track.ShortLength;
                reel.Current=()=>BattleHelper.FightContent==fight&&!BattleHelper.GameOptionIsBreak&&StateFor(actor)==state;
                int warm=0;
                reel.Paint=(canvas,elapsed)=>{
                    float t=boss?elapsed:track.ShortTime(elapsed);
                    // 镜头内只预读即将用到的姿势，每帧至多解码一张，跳过的短版镜头不预读。
                    while(warm<track.poses.Length&&Convert.ToSingle(track.poses[warm][0])<t)warm++;
                    if(warm<track.poses.Length&&Convert.ToSingle(track.poses[warm][0])<=t+1.2f)
                        canvas.Texture((string)track.poses[warm++][1]);
                    PaintShot(canvas,track,t,opening,boss,lead,team);
                };
                Dubbing(reel,opening,boss,track);
                Sound.QuietForCinema();
                playing=reel;
                return await BusCinema.Play(reel);
            }catch(Exception ex){Plugin.Warn("里恩演出中断 "+ex);return false;}
            finally{reel.Opening?.Dispose();if(playing==reel)playing=null;}
        }

        static void DrawRoof(BusCinema c,Rect rect,float alpha){
            // 镜头借用房间的实时位置。裁掉地板下方的楼景，避免在淡出时看见下面的接片。
            foreach(string key in RoofLayers){
                var layer=SceneMotion.Find(key);
                if(layer==null)continue;
                var tr=layer.transform;
                var pos=tr.localPosition;
                var sprite=layer.sprite;
                float w=sprite.rect.width*tr.localScale.x/sprite.pixelsPerUnit;
                float h=sprite.rect.height*tr.localScale.y/sprite.pixelsPerUnit;
                float x=rect.center.x+(pos.x-w/2)*rect.width/12;
                float y=rect.center.y-(pos.y+h/2)*rect.height/7.2f;
                float height=h*rect.height/7.2f;
                float bottom=key=="rien_roof"||key=="rien_roof_floor"?rect.yMax:rect.y+rect.height*(522f/1200);
                float top=Mathf.Max(y,rect.y),end=Mathf.Min(y+height,bottom);
                if(end<=top)continue;
                c.DrawSlice(sprite.texture,new Rect(x,top,w*rect.width/12,end-top),
                    new Rect(0,1-(end-y)/height,1,(end-top)/height),layer.color.a*alpha);
            }
        }
        static void RoofBackdrop(BusCinema c,float t,CinemaTrack.Framing frame){
            // 从正在运行的场景节点取材。近景只改变绘制取景框，房间原有 SpriteRenderer 全程保留。
            float zoom=Mathf.Clamp01((frame.Scale-.298f)/3.6f);
            float floor=Mathf.Clamp01((440-frame.Top)/Mathf.Max(1,frame.Scale)/450);
            float width=Math.Max(1500,c.Width)*(1.2f+.73f*zoom);
            float cy=450-zoom*(floor-.35f)*375;
            DrawRoof(c,new Rect(c.Center-width/2,cy-width*.3f,width,width*.6f),1);
            for(int i=1;i<=6;i++){
                var layer=SceneMotion.Find("rien_roof_fog"+i);
                if(layer==null)continue;
                var img=layer.sprite.texture;
                float w=width*(1.1f+.018f*i*zoom);
                float x=c.Center+layer.transform.localPosition.x*w/12;
                float y=cy-layer.transform.localPosition.y*w/13.2f;
                float h=w*img.height/img.width;
                c.Draw(img,new Rect(x-w/2,y-h/2,w,h),layer.color.a);
            }
            c.Shade(.12f);
            for(int i=0;i<56;i++){
                float d=1+i%5*.26f;
                float x=Mathf.Repeat(i*78.92f-t*17*d,c.Width+80)-40;
                float y=Mathf.Repeat(i*117.17f+t*34*d,960)-30;
                c.Stroke(x,y,d*4,d*1.9f,i*13+t*86,new Color(.035f,.022f,.03f,.66f));
            }
        }
        static void PaintShot(BusCinema c,CinemaTrack track,float t,bool opening,bool boss,string lead,BattleRole[] allies){
            if(opening&&t<3.6f){c.PlateAt(Emblem.Proelium,t);return;}
            // 静止镜头期间逐张预热，避免亮环出现的那一帧才解码贴图。
            if(opening&&t>=8&&t<34)c.PreparePlates((int)(t-8)+1);
            var frame=track.Sample(t,c.Width);
            float scale=frame.Scale,foot=frame.Foot(450);
            float fade=opening?Ease(45.15f,46.24f,t):Ease(32.76f,33.68f,t);
            if(!boss){
                float end=track.ShortTime(track.ShortLength);
                fade=Ease(end-.22f,end,t);
            }
            // 对峙后淡回原生战场。纹章透出实际站位，玩家版从始至终不引用屋顶。
            if(fade<.5f){
                if(boss){
                    // 整张屋顶还在异步回填时，露出当前战场，不能先用全黑遮掉场景。
                    if(SceneMotion.Find("rien_roof")!=null)c.Shade(1);
                    RoofBackdrop(c,t,frame);
                    if(opening&&t>=41.7f){
                        for(int i=0;i<allies.Length;i++){
                            var model=allies[i].Model;
                            if(model==null||model.SpriteRender==null)continue;
                            var actor=model.SpriteRender;
                            float x=frame.X-(i==0?4.10f:i==1?3.28f:5.44f)*scale*450;
                            c.Sprite(actor.sprite,x,foot+(i==0?123:i==1?-172:0)*scale,scale*450,actor.flipX);
                        }
                    }
                }else c.Shade(.86f);
                var tex=c.Texture(frame.Pose);
                float x0=frame.X-frame.Anchor*scale,y0=frame.Top;
                c.Glow(frame.X,foot,scale*230,scale*27,new Color(0,0,0,.86f));
                // 纹理用原像素大小。把平移和缩放合在同一矩阵里，避免 IMGUI 分别对两边取整。
                var screen=GUI.matrix;
                try{
                    GUI.matrix=screen*Matrix4x4.TRS(new Vector3(x0,y0,0),Quaternion.identity,new Vector3(scale,scale,1));
                    c.Draw(tex,new Rect(0,0,tex.width,tex.height));
                }finally{GUI.matrix=screen;}
                if(!opening||t>=25.87f&&t<36.86f){
                    float sx=frame.X+11*scale,sy=frame.Top+66*scale;
                    for(int i=0;i<15;i++){
                        float p=Mathf.Repeat(i/15f+t*.57f,1);
                        float w=(9+37*p)*scale;
                        c.Glow(sx+scale*(13*p+Mathf.Sin(5*p+i*.2f)*5),sy-scale*121*p,w,w*1.48f,
                            new Color(.93f,.94f,.93f,.26f*(1-p)));
                    }
                }
                if(!opening){
                    float hit=1-Ease(24,24.25f,t);
                    if(t>=24)c.Glow(frame.X+104*scale,foot-2*scale,scale*170,scale*8,new Color(1,1,1,hit));
                    if(t>=29.98f&&t<30.84f){
                        float p=(t-29.98f)/.86f;
                        for(int i=0;i<19;i++){
                            float u=p*(93+37*Mathf.Sin(i*52));
                            c.Stroke(frame.X+(11+u)*scale,frame.Top+(83+u*Mathf.Sin(i*8.5f)*.42f+p*p*53)*scale,
                                12*scale*(1-p),2*scale,Mathf.Sin(i*8.5f)*24+45*p,new Color(.73f,.01f,.014f,1-p));
                        }
                    }
                }
                c.Fill(new Rect(0,0,c.Width,43),Color.black);
                c.Fill(new Rect(0,857,c.Width,43),Color.black);
                float start=opening?6.4f:1.19f;
                c.Shade(1-Ease(start,start+(opening?1.25f:.6f),t));
                if(boss){
                    if(opening&&t>3.9f&&t<10.5f)c.Text("蜘蛛巢   /   屋顶",176,91,25,
                        new Color(1,.84f,.6f,Ease(3.9f,4.5f,t)*(1-Ease(9.8f,10.5f,t))));
                    track.Caption(c,t,lead);
                }
                if(fade>0)c.Shade(Ease(0,.5f,fade));
            }
            if(fade>=.5f)c.Shade(1-Ease(.5f,1,fade));
            if(opening){
                if(t<49.5f)c.PlateAt(Emblem.BrokenClock,t-47);
                else c.PlateAt(Emblem.Blades,t-49.5f);
            }
        }
    }
}
