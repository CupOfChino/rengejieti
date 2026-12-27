using System;
using System.IO;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Video;
using Object=UnityEngine.Object;

namespace Vergil945
{
    internal static class ReceptionFilm
    {
        static Screening active;

        internal static async Task<bool> Play(string clip,Func<bool> live){
            if(live==null||!live())return false;
            Clear();
            var show=active=new Screening();
            try{
                if(clip!="feast"&&clip!="duet")throw new ArgumentException("未知接待短片");
                string path=Path.Combine(Plugin.Resources,"vfx","vergilius","reception",clip+".mp4");
                if(!File.Exists(path))throw new FileNotFoundException(path);
                show.Open(path);
                while(active==show&&live()){
                    if(show.Step())return true;
                    await Task.Yield();
                }
                return false;
            }catch(Exception e){
                Debug.LogWarning("[VG945] 跳过接待短片 "+clip+" "+e.Message);
                return active==show&&live();
            }finally{
                if(active==show)Clear();
            }
        }

        internal static void Clear(){
            var show=active;
            active=null;
            show?.Close();
        }

        sealed class Screening
        {
            GameObject root;
            RawImage image;
            VideoPlayer video;
            RenderTexture surface;
            string error;
            bool finished;
            float deadline,skipAt=float.PositiveInfinity;
            void Failed(VideoPlayer source,string message)=>error=message??"解码失败";
            void Ended(VideoPlayer source)=>finished=true;

            internal void Open(string path){
                root=new GameObject("VG945 Reception",typeof(RectTransform),typeof(Canvas),typeof(GraphicRaycaster));
                var canvas=root.GetComponent<Canvas>();
                canvas.renderMode=RenderMode.ScreenSpaceOverlay;
                canvas.sortingOrder=32000;
                var back=new GameObject("幕布",typeof(RectTransform),typeof(Image)).GetComponent<Image>();
                back.transform.SetParent(root.transform,false);
                back.rectTransform.anchorMin=Vector2.zero;back.rectTransform.anchorMax=Vector2.one;
                back.rectTransform.offsetMin=back.rectTransform.offsetMax=Vector2.zero;
                back.color=Color.black;back.raycastTarget=true;
                image=new GameObject("画面",typeof(RectTransform),typeof(RawImage)).GetComponent<RawImage>();
                image.transform.SetParent(root.transform,false);
                image.enabled=false;image.raycastTarget=false;

                var voice=root.AddComponent<AudioSource>();
                voice.playOnAwake=false;voice.spatialBlend=0;
                var manager=PrefabSingleton<AudioManager>.HasInstance?PrefabSingleton<AudioManager>.Instance:null;
                if(manager!=null){
                    voice.volume=Mathf.Clamp01(manager.SoundVolume);
                    if(manager.MixerGroups!=null&&manager.MixerGroups.Length>1)
                        voice.outputAudioMixerGroup=manager.MixerGroups[1];
                }
                video=root.AddComponent<VideoPlayer>();
                video.playOnAwake=false;video.isLooping=false;video.skipOnDrop=true;
                video.source=VideoSource.Url;video.url=new Uri(Path.GetFullPath(path)).AbsoluteUri;
                video.renderMode=VideoRenderMode.RenderTexture;
                video.audioOutputMode=VideoAudioOutputMode.AudioSource;
                video.controlledAudioTrackCount=1;video.EnableAudioTrack(0,true);
                video.SetTargetAudioSource(0,voice);
                video.errorReceived+=Failed;video.loopPointReached+=Ended;
                deadline=Time.realtimeSinceStartup+10f;
                video.Prepare();
            }

            internal bool Step(){
                if(error!=null)throw new IOException(error);
                if(finished)return true;
                float now=Time.realtimeSinceStartup;
                if(video==null||now>=deadline)throw new IOException("视频准备或播放超时");
                if(surface==null){
                    if(!video.isPrepared)return false;
                    if(video.width==0||video.height==0)throw new IOException("无有效画面");
                    float scale=Mathf.Min(1f,1920f/Mathf.Max(video.width,video.height));
                    surface=new RenderTexture((int)(video.width*scale),(int)(video.height*scale),0,RenderTextureFormat.ARGB32);
                    if(!surface.Create())throw new IOException("无法创建视频纹理");
                    image.texture=video.targetTexture=surface;
                    deadline=now+10f;
                    video.Play();
                }
                // 成片已含字幕。缩放整个画面并保留黑边，窗口大小改变时仍显示完整底部。
                float fit=Mathf.Min((float)Screen.width/surface.width,(float)Screen.height/surface.height);
                image.rectTransform.sizeDelta=new Vector2(surface.width*fit,surface.height*fit);
                if(!image.enabled&&video.frame>=0){
                    image.enabled=true;skipAt=now+.4f;
                    deadline=now+(video.length>0&&video.length<300?(float)video.length+10f:90f);
                }
                return now>=skipAt&&Input.GetKeyDown(KeyCode.Space);
            }

            internal void Close(){
                try{
                    if(video!=null){
                        video.errorReceived-=Failed;video.loopPointReached-=Ended;
                        video.Stop();video.targetTexture=null;
                    }
                }catch(Exception e){
                    Debug.LogWarning("[VG945] 停止短片 "+e.Message);
                }finally{
                    if(root!=null){root.SetActive(false);Object.Destroy(root);}
                    if(surface!=null){surface.Release();Object.Destroy(surface);}
                }
            }
        }
    }
}
