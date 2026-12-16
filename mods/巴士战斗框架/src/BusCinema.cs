using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.UI;

namespace BusCombat
{
    public sealed class BattleReel {
        public float Duration;
        public bool WaitForAudio;
        // 可选。传入时该纹章从零秒开始，调用方在放弃播放时负责 Dispose。
        public BusCinema.EmblemWarmup Opening;
        // 自然结束后先交还操作，允许余音继续。跳过、取消及下一场演出都会截断。
        public bool AllowAudioTail;
        public Func<bool> Current;
        public Action<BusCinema,float> Paint;
        public Func<string,byte[]> Load;
        public readonly CinemaEvents Events=new();
        public readonly List<(float time,string file,float volume,float seek)> Sounds=new();
        public void Cue(float time,string path,float volume=1,float seek=0)=>Sounds.Add((time,path,volume,seek));
    }

    // 统一使用画高 900 的逻辑画布。剧情期间只截获指针，不改游戏相机、时间倍率或界面开关。
    public sealed partial class BusCinema : MonoBehaviour
    {
        static BusCinema running,tail;
        public static bool Playing=>running!=null;
        public static void Cancel(BattleReel reel){
            if(running!=null&&running.reel==reel)running.Finish(false);
            if(tail!=null&&tail.reel==reel)tail.CloseAudio();
        }
        public static Task<bool> Play(BattleReel reel){
            if(Playing||reel?.Paint==null||reel.Duration<=0)return Task.FromResult(false);
            BattleInspection.Reset();
            if(tail!=null)tail.CloseAudio();
            var go=new GameObject("Bus Cinema",typeof(RectTransform),typeof(Canvas),typeof(GraphicRaycaster),typeof(Image));
            var p=go.AddComponent<BusCinema>();
            p.reel=reel;running=p;
            p.skipAt=Time.realtimeSinceStartup+.25f;
            try{
                var canvas=go.GetComponent<Canvas>();canvas.renderMode=RenderMode.ScreenSpaceOverlay;
                canvas.sortingOrder=32760;go.GetComponent<Image>().color=Color.clear;
                p.speaker=go.AddComponent<AudioSource>();p.speaker.playOnAwake=false;p.speaker.spatialBlend=0;
                reel.Sounds.Sort((a,b)=>a.time.CompareTo(b.time));
                p.StartCoroutine(p.Preload());
            }catch(Exception ex){BusPlugin.LogError(ex.ToString());p.Finish(false);}
            return p.result.Task;
        }
        BattleReel reel;
        readonly TaskCompletionSource<bool> result=new();
        readonly Dictionary<string,Texture2D> textures=new();
        readonly Dictionary<string,AudioClip> clips=new();
        AudioSource speaker,dialogue;
        bool Audible=>(speaker!=null&&speaker.isPlaying)||(dialogue!=null&&dialogue.isPlaying);
        int next;
        float time,openingEnd,skipAt;
        bool painted;
        bool CanSkip=>time>.25f||(reel.Opening!=null||openingEnd>0)&&Time.realtimeSinceStartup>=skipAt;
        // 只对开场纹章使用显示过的时间。关卡初始化的长帧不能冲过入场，后续对白照常跟随音频。
        internal static float OpeningTime(float current,float delta,float end,bool displayed){
            if(current>=end)return current+delta;
            if(!displayed)return current;
            float next=current+Math.Min(delta,1f/15);
            // PlateAt 的 30 帧采样带有微小容差，停在 3.599997 秒会被当作第 109 帧。
            return end-next<=.00001f?end:next;
        }
        bool done;
        Font title,body;
        GUIStyle label;
        IEnumerator Preload(){
            foreach(var cue in reel.Sounds){
                if(done)yield break;
                string path=cue.file;
                if(string.IsNullOrEmpty(path)||clips.ContainsKey(path)||!File.Exists(path))continue;
                using var request=UnityWebRequestMultimedia.GetAudioClip(new Uri(path).AbsoluteUri,AudioType.OGGVORBIS);
                request.timeout=5;
                yield return request.SendWebRequest();
                if(done)yield break;
                if(request.result==UnityWebRequest.Result.Success)clips[path]=DownloadHandlerAudioClip.GetContent(request);
                else BusPlugin.LogError("无法读取演出音频 "+Path.GetFileName(path));
            }
        }
        void Update(){
            try{
                if(done){
                    time+=Time.unscaledDeltaTime;
                    if(!Audible||time>=reel.Duration+15f||reel.Current!=null&&!reel.Current())CloseAudio();
                    return;
                }
                if(reel.Current!=null&&!reel.Current()){Finish(false);return;}
                if(CanSkip&&Input.GetKeyDown(KeyCode.Space)){Finish(true);return;}
                if(reel.Opening!=null){
                    if(!reel.Opening.Step())return;
                    openingEnd=reel.Opening.Attach(this);
                    reel.Opening=null;
                }
                time=OpeningTime(time,Time.unscaledDeltaTime,openingEnd,painted);
                painted=false;
                if(time>=reel.Duration){
                    if(!reel.WaitForAudio||!Audible||time>=reel.Duration+15f)
                        Finish(true,reel.AllowAudioTail&&!reel.WaitForAudio);
                    return;
                }
                reel.Events.Advance(time);
                if(done)return;
                while(next<reel.Sounds.Count&&reel.Sounds[next].time<=time){
                    var cue=reel.Sounds[next++];
                    if(cue.file==null||!clips.TryGetValue(cue.file,out var clip)||clip==null)continue;
                    if(cue.seek>0){
                        // 长对白跳到下一段时，保留同一镜头正在播放的单次音效。
                        if(dialogue==null){
                            dialogue=gameObject.AddComponent<AudioSource>();
                            dialogue.playOnAwake=false;dialogue.spatialBlend=0;
                        }
                        dialogue.Stop();dialogue.clip=clip;dialogue.time=cue.seek;
                        dialogue.volume=cue.volume;dialogue.Play();
                    }else speaker.PlayOneShot(clip,cue.volume);
                }
            }catch(Exception e){BusPlugin.LogError(e.ToString());if(done)CloseAudio();else Finish(false);}
        }
        void Finish(bool ok,bool naturalTail=false){
            if(done)return;
            done=true;
            if(running==this)running=null;
            reel.Opening?.Dispose();reel.Opening=null;
            foreach(var t in textures.Values)if(t!=null)Destroy(t);
            textures.Clear();
            if(title!=null)Destroy(title);
            if(body!=null)Destroy(body);
            if(naturalTail&&Audible){
                tail=this;
                GetComponent<GraphicRaycaster>().enabled=false;
                GetComponent<Image>().raycastTarget=false;
                GetComponent<Canvas>().enabled=false;
            }else CloseAudio();
            result.TrySetResult(ok);
        }
        void ReleaseAudio(){
            if(tail==this)tail=null;
            if(speaker!=null)speaker.Stop();
            if(dialogue!=null)dialogue.Stop();
            foreach(var a in clips.Values)if(a!=null)Destroy(a);
            clips.Clear();
        }
        void CloseAudio(){
            ReleaseAudio();
            if(this!=null){gameObject.SetActive(false);Destroy(gameObject);}
        }
        void OnDestroy(){if(!done)Finish(false);else if(clips.Count!=0)ReleaseAudio();}
        public float Width=>900f*Screen.width/Mathf.Max(1,Screen.height);
        public float Center=>Width*.5f;
        static readonly Color Gold=new(1,.73f,.36f), Red=new(1,.095f,.105f);
        static Color Ink(Color c,float alpha){c.a*=Mathf.Clamp01(alpha);return c;}
        public static float Ease(float start,float end,float n)=>Mathf.SmoothStep(0,1,Mathf.InverseLerp(start,end,n));
        void OnGUI(){
            if(done)return;
            var matrix=GUI.matrix;var color=GUI.color;var depth=GUI.depth;
            try{
                GUI.depth=-30000;
                GUI.matrix=Matrix4x4.Scale(Vector3.one*(Screen.height/900f));
                var skip=new Rect(Width-150,16,135,44);
                var ev=Event.current;
                if(ev.type==EventType.MouseDown&&skip.Contains(ev.mousePosition)&&CanSkip){
                    ev.Use();Finish(true);return;
                }
                if(ev.type!=EventType.Repaint)return;
                if(reel.Opening!=null)Shade(1);
                else{
                    reel.Paint(this,Mathf.Min(time,reel.Duration));
                    painted=true;
                }
                if(CanSkip){
                    Fill(skip,new Color(.015f,.01f,.01f,.65f));
                    Text("跳过    SPACE",skip.center.x,skip.center.y,18,Ink(Color.white,.86f));
                }
            }catch(Exception e){BusPlugin.LogError(e.ToString());Finish(false);}
            finally{GUI.matrix=matrix;GUI.color=color;GUI.depth=depth;}
        }
        public Texture2D Texture(string id){
            if(textures.TryGetValue(id,out var t))return t;
            byte[] bytes=reel.Load?.Invoke(id);
            if(bytes==null)throw new FileNotFoundException("演出缺少图层 "+id);
            t=new Texture2D(2,2,TextureFormat.RGBA32,false);
            textures[id]=t;
            if(!t.LoadImage(bytes,true))throw new InvalidDataException(id);
            t.wrapMode=TextureWrapMode.Clamp;
            return t;
        }
        public void Fill(Rect rect,Color c){
            if(c.a<=0)return;
            GUI.color=c;GUI.DrawTexture(rect,Texture2D.whiteTexture);
        }
        public void Shade(float a)=>Fill(new Rect(0,0,Width,900),Ink(Color.black,a));
        public void Draw(Texture tex,Rect rect,float alpha=1)=>Draw(tex,rect,alpha,false);
        public void DrawSlice(Texture tex,Rect rect,Rect uv,float alpha){
            if(tex==null||alpha<=0||rect.width<=0||rect.height<=0)return;
            GUI.color=Ink(Color.white,alpha);
            GUI.DrawTextureWithTexCoords(rect,tex,uv);
        }
        internal void Draw(Texture tex,Rect rect,float alpha,bool silhouette){
            if(tex==null||alpha<=0)return;
            GUI.color=Ink(silhouette?Color.black:Color.white,alpha);GUI.DrawTexture(rect,tex);
        }
        public void Sprite(Sprite s,float x,float y,float height,bool flip)=>Sprite(s,x,y,height,flip,1);
        public void Sprite(Sprite s,float x,float y,float height,bool flip,float alpha){
            if(s==null)return;
            Rect uv=s.textureRect;
            float w=height*uv.width/uv.height;
            uv.x/=s.texture.width;uv.y/=s.texture.height;uv.width/=s.texture.width;uv.height/=s.texture.height;
            if(flip){uv.x+=uv.width;uv.width=-uv.width;}
            GUI.color=Ink(Color.white,alpha);GUI.DrawTextureWithTexCoords(new Rect(x-w/2,y-height,w,height),s.texture,uv);
        }
        public void Text(string text,float x,float y,int size,Color c,bool serif=false,float span=0){
            if(c.a<=0||size<1||string.IsNullOrEmpty(text))return;
            if(label==null){
                title=Font.CreateDynamicFontFromOSFont(new[]{"Arial","Microsoft YaHei"},72);
                body=Font.CreateDynamicFontFromOSFont(new[]{"Microsoft YaHei","SimHei","Arial"},32);
                label=new GUIStyle(GUI.skin.label){alignment=TextAnchor.MiddleCenter,clipping=TextClipping.Overflow,
                    padding=new RectOffset(),richText=false};
            }
            label.font=serif?title:body;label.fontSize=size;label.fontStyle=serif?FontStyle.Bold:FontStyle.Normal;
            label.wordWrap=span>0;label.normal.textColor=c;GUI.color=Color.white;
            if(span<=0)span=Width;
            GUI.Label(new Rect(x-span/2,y-size*1.65f,span,size*3.3f),text,label);
        }
        public void Dialogue(string name,string line,float alpha=1){
            if(string.IsNullOrEmpty(line))return;
            float w=Math.Min(Width*.87f,1240);
            Fill(new Rect(Center-w/2,716,w,141),new Color(.023f,.019f,.022f,.91f*alpha));
            Fill(new Rect(Center-w/2,716,w,2),Ink(Gold,.6f*alpha));
            Fill(new Rect(Center-w/2,716,5,141),Ink(Gold,alpha));
            Text(name,Center-w/2+128,753,24,Ink(Gold,alpha),false,245);
            Text(line,Center,805,28,Ink(new Color(.95f,.92f,.83f),alpha),false,w-58);
        }
    }
}
