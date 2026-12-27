using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.UI;
using Object=UnityEngine.Object;

namespace Vergil945
{
    // 一次只读一条本机 OGG。组号相同的语音只选一条，不加载录屏配乐。
    internal sealed class Track : IDisposable
    {
        sealed class Event {
            internal float At;
            internal AudioSource Source;
            internal string Subtitle;
        }
        readonly List<Event> cues=new();
        GameObject root;
        int cursor;
        static Font font;
        internal async Task Load(JArray entries,Func<bool> valid){
            if(entries==null||entries.Count==0)return;
            root=new GameObject("Vergil945 Audio");
            var groups=entries.Where(x=>(int?)x["group"]>0).GroupBy(x=>(int)x["group"])
                .Select(g=>g.ElementAt(UnityEngine.Random.Range(0,g.Count())));
            foreach(var c in entries.Where(x=>!((int?)x["group"]>0)).Concat(groups).OrderBy(x=>(float)x["at"])){
                string file=(string)c["file"];
                if(string.IsNullOrEmpty(file)||Path.IsPathRooted(file)||file.Contains(".."))continue;
                try{
                    string full=Path.Combine(Plugin.Resources,"sound",file);
                    using var req=UnityWebRequestMultimedia.GetAudioClip(new Uri(full).AbsoluteUri,AudioType.OGGVORBIS);
                    var op=req.SendWebRequest();
                    while(!op.isDone){
                        if(!valid()){req.Abort();return;}
                        await new WaitForEndOfFrame();
                    }
                    if(req.result!=UnityWebRequest.Result.Success)throw new IOException(req.error);
                    var source=root.AddComponent<AudioSource>();
                    source.clip=DownloadHandlerAudioClip.GetContent(req);
                    source.playOnAwake=false;source.spatialBlend=0;
                    source.volume=Mathf.Clamp01(((float?)c["volume"]??100)/100);
                    source.pitch=(float?)c["speed"]??1;
                    cues.Add(new Event{At=(float)c["at"],Source=source,Subtitle=(string)c["subtitle"]});
                }catch(Exception ex){Debug.LogWarning("维吉尔音轨 "+file+" "+ex.Message);}
            }
        }
        internal void Advance(float t,float skipTo=0){
            while(cursor<cues.Count&&t+.00001f>=cues[cursor].At){
                var e=cues[cursor++];
                if(e.Source==null||e.Source.clip==null)continue;
                if(skipTo>e.At){
                    float seek=(skipTo-e.At)*e.Source.pitch;
                    if(seek>=e.Source.clip.length)continue;
                    e.Source.time=seek;
                }
                e.Source.Play();
                if(string.IsNullOrWhiteSpace(e.Subtitle))continue;
                try{
                    if(font==null)font=Font.CreateDynamicFontFromOSFont(new[]{"Microsoft YaHei","SimHei","Arial"},25);
                    if(font==null)continue;
                    var panel=new GameObject("维吉尔台词",typeof(RectTransform),typeof(Canvas),typeof(CanvasScaler));
                    panel.transform.SetParent(root.transform,false);
                    var canvas=panel.GetComponent<Canvas>();
                    canvas.renderMode=RenderMode.ScreenSpaceOverlay;canvas.sortingOrder=31000;
                    var scale=panel.GetComponent<CanvasScaler>();
                    scale.uiScaleMode=CanvasScaler.ScaleMode.ScaleWithScreenSize;
                    scale.referenceResolution=new Vector2(1600,900);
                    var text=new GameObject("台词",typeof(RectTransform),typeof(Text),typeof(Outline)).GetComponent<Text>();
                    text.transform.SetParent(panel.transform,false);
                    text.font=font;text.fontSize=25;text.fontStyle=FontStyle.Bold;text.color=Color.white;
                    text.alignment=TextAnchor.MiddleCenter;text.raycastTarget=false;text.text=e.Subtitle;
                    text.rectTransform.anchorMin=new Vector2(.08f,.06f);text.rectTransform.anchorMax=new Vector2(.92f,.18f);
                    text.rectTransform.offsetMin=text.rectTransform.offsetMax=Vector2.zero;
                    Object.Destroy(panel,e.Source.clip.length);
                }catch(Exception ex){Debug.LogWarning("维吉尔台词 "+ex.Message);}
            }
        }
        internal async Task FinishTail(Func<bool> valid){
            try{while(valid()&&cues.Any(x=>x.Source!=null&&x.Source.isPlaying))await new WaitForEndOfFrame();}
            finally{Dispose();}
        }
        public void Dispose(){
            foreach(var cue in cues)if(cue.Source!=null&&cue.Source.clip!=null)Object.Destroy(cue.Source.clip);
            if(root!=null)Object.Destroy(root);
        }
    }
}
