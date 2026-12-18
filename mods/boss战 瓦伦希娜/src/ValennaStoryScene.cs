#if DEP_CURRENT
using System;
using System.IO;
using System.Threading.Tasks;
using Game;
using MOD;
using UnityEngine;
using UnityEngine.UI;
using Object=UnityEngine.Object;

namespace ValennaBattle
{
    internal static partial class ValennaPrologue
    {
        internal const string HallMusic="valenna_thumbs_down", MemoryMusic="valenna_and_day_passes";
        static bool Skipping=>Singleton<GamePlayStateManager>.Instance.IsPlotSpeedUp;
        static bool Ours(AudioManager player)=>player.CurrentBgm?.Key is HallMusic or MemoryMusic;

        // 用游戏自己的背景音乐通道，保留玩家音量、静音和自动切场设置。
        internal static void Hall()
        {
            if(!PrefabSingleton<AudioManager>.HasInstance)return;
            var player=PrefabSingleton<AudioManager>.Instance;
            if(player.CurrentBgm?.Key!=HallMusic) Play(player,HallMusic);
        }
        static void Play(AudioManager player,string key)
        {
            player.SetBgmFadeIn(new AudioClipData{
                AudioReference=new AudioResourceReference{Key=key,ReferenceType=(EAudioReferenceType)1},
                Volume=.34f,FadeTime=.45f
            },.45f);
        }

        // 原生选本页会丢掉剧本配置的 Volume，单独限制本模组两个曲目的播放增益。
        internal static void Mix()
        {
            if(!PrefabSingleton<AudioManager>.HasInstance)return;
            var player=PrefabSingleton<AudioManager>.Instance;
            if(!Ours(player)||player.BgmSource==null||!player.BgmSource.isPlaying)return;
            var line=reading;
            bool speaking=line?.Current!=null&&line.Played&&player.GetCurrentVoiceHandle()?.Clip==line.Current;
            float target=line==null?.34f:speaking?.105f:.215f;
            var source=player.BgmSource;
            if(line==null&&source.volume<=target)return;
            if(line?.Transition==true)return;
            if(source.volume<target && line?.Settled!=true)return;
            source.volume=Mathf.MoveTowards(source.volume,target,Time.unscaledDeltaTime*(speaking?5f:.48f));
            if(line!=null&&source.volume>=target)line.Settled=true;
        }

        // 以 Wiki 的插图位置为界。使用原生文字团场景层，不接管文字、按钮或历史。
        sealed class StoryScene : IDisposable
        {
            RawImage art,veil;
            Texture2D picture;
            bool memory;
            static RawImage Layer(Transform parent,string name)
            {
                var go=new GameObject(name,typeof(RectTransform),typeof(CanvasRenderer),typeof(RawImage));
                var image=go.GetComponent<RawImage>();
                var tr=image.rectTransform;
                tr.SetParent(parent,false);
                tr.anchorMin=Vector2.zero;tr.anchorMax=Vector2.one;
                tr.offsetMin=tr.offsetMax=Vector2.zero;
                image.raycastTarget=false;
                return image;
            }
            void Picture(string name)
            {
                var next=new Texture2D(2,2,TextureFormat.RGBA32,false);
                if(!ImageConversion.LoadImage(next,File.ReadAllBytes(Path.Combine(Folder,name+".png")),true))
                {
                    Object.Destroy(next);
                    throw new InvalidDataException(name);
                }
                if(art==null)
                {
                    var group=PrefabSingleton<UIAvgPanel>.Instance.SceneBgGroup.transform;
                    art=Layer(group,"Valenna.Story");
                    art.gameObject.AddComponent<AspectRatioFitter>().aspectMode=AspectRatioFitter.AspectMode.EnvelopeParent;
                }
                art.GetComponent<AspectRatioFitter>().aspectRatio=(float)next.width/next.height;
                art.texture=next;
                art.color=new Color(.86f,.83f,.80f,1);
                if(picture!=null)Object.Destroy(picture);
                picture=next;
            }
            async Task Fade(Reading session,bool into,float duration,Color tint)
            {
                float start=Time.realtimeSinceStartup;
                while(veil!=null&&session.Active&&session==reading&&!Skipping)
                {
                    float progress=Mathf.Clamp01((Time.realtimeSinceStartup-start)/duration);
                    tint.a=Mathf.SmoothStep(0,1,into?progress:1-progress);
                    veil.color=tint;
                    if(progress>=1)break;
                    await new WaitForEndOfFrame();
                }
            }
            public async Task Change(int id,Reading session)
            {
                if(id!=0&&id!=57&&id!=67&&id!=72&&id!=73)return;
                bool boundary=id==57||id==73;
                bool flashback=id>=57&&id<73;
                string name=id==57?"S921_1":id==67?"S921_2":id==72?"S921_3":"Story_thumb";
                if(id==0){Picture(name);return;}
                var player=PrefabSingleton<AudioManager>.Instance;
                if(!Skipping)
                {
                    if(veil==null)veil=Layer(art.transform.parent,"Valenna.Fade");
                    var tint=boundary?(flashback?new Color(.96f,.87f,.71f,0):new Color(.06f,.028f,.022f,0)):new Color(.12f,.07f,.05f,0);
                    session.Transition=boundary;
                    if(boundary&&Ours(player))player.SetBgmFadeOut(.38f);
                    await Fade(session,true,boundary?.46f:.16f,tint);
                    if(!session.Active||session!=reading)return;
                    Picture(name);
                    if(boundary)
                    {
                        Play(player,flashback?MemoryMusic:HallMusic);
                        session.Settled=false;
                        memory=flashback;
                    }
                    await Fade(session,false,boundary?.56f:.24f,tint);
                    if(veil!=null)veil.color=Color.clear;
                    session.Transition=false;
                }
                else if(!flashback&&memory)
                {
                    Picture(name);
                    Hall();
                    memory=false;
                }
            }
            public void Dispose()
            {
                if(veil!=null)Object.Destroy(veil.gameObject);
                if(art!=null)Object.Destroy(art.gameObject);
                if(picture!=null)Object.Destroy(picture);
                if(reading?.Active==true&&PrefabSingleton<AudioManager>.HasInstance)
                {
                    var player=PrefabSingleton<AudioManager>.Instance;
                    if(memory||reading.Transition)Hall();
                    else if(Ours(player)&&player.BgmSource!=null)player.BgmSource.volume=.34f;
                }
            }
        }
    }
}
#endif
