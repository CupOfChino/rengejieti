using System;
using System.Collections;
using System.IO;
using UnityEngine;
using UnityEngine.Networking;

namespace BusCombat
{
    // 两轨共用曲内时间。原生 BGM 始终保留原曲，终局可以从任何轮次直接切入原唱。
    public sealed class BattleArrangement : IDisposable
    {
        readonly BattleScore score;
        readonly Func<AudioSource> get;
        AudioSource main,backing,tail,previous;
        AudioClip original,instrumental;
        UnityWebRequest request;
        bool closed,wasPaused,mixing,pendingSwap,inPlace;
        double start,span;
        float volume;
        public bool Instrumental {get;private set;}

        public BattleArrangement(BattleScore score,Func<AudioSource> source){
            this.score=score;get=source;
        }

        // 在开场预载本机伴奏。无伴奏的角色保持原有单轨循环。
        public IEnumerator Prepare(string path){
            if(closed||request!=null||instrumental!=null||!File.Exists(path))yield break;
            using var load=UnityWebRequestMultimedia.GetAudioClip(new Uri(path).AbsoluteUri,AudioType.OGGVORBIS);
            load.timeout=25;
            ((DownloadHandlerAudioClip)load.downloadHandler).compressed=true;
            request=load;
            try{
                yield return load.SendWebRequest();
                if(closed)yield break;
                if(load.result==UnityWebRequest.Result.Success)
                    instrumental=DownloadHandlerAudioClip.GetContent(load);
                if(instrumental==null)Debug.LogWarning("战斗伴奏未载入，沿用原曲回环 "+load.error);
            }finally{request=null;}
        }

        static double TimeOf(AudioSource s)=>(double)s.timeSamples/s.clip.frequency;
        AudioSource Current=>Instrumental?backing:main;
        AudioSource Channel(){
            var layer=main.gameObject.AddComponent<AudioSource>();
            layer.playOnAwake=layer.loop=false;
            layer.outputAudioMixerGroup=main.outputAudioMixerGroup;
            layer.ignoreListenerPause=main.ignoreListenerPause;
            return layer;
        }
        void Begin(double dest,double fade,bool sameTrack=false,bool aligned=false){
            if(!Instrumental)volume=main.volume;
            previous=Current;
            if(sameTrack){
                // 只留下跳点前的短尾音。主音源始终持有原唱，随时可被终局接管。
                if(tail==null)tail=Channel();
                tail.clip=previous.clip;tail.pitch=main.pitch;tail.volume=volume;
                BattleScore.Seek(tail,TimeOf(previous));tail.Play();previous=tail;
            }else{
                if(backing==null){backing=Channel();backing.clip=instrumental;}
                backing.pitch=main.pitch;
                Instrumental=!Instrumental;
            }
            var next=Current;
            next.volume=0;
            BattleScore.Seek(next,dest);
            if(!next.isPlaying)next.Play();
            mixing=true;start=dest;span=fade;inPlace=aligned;
            Blend();
        }

        // 按新轨的样本位置淡入，暂停或掉帧时也不靠实际帧数推算。
        void Blend(){
            double k=span>0?(TimeOf(Current)-start)/span:1;
            if(k<1){
                k=Math.Max(k,0);
                // 同一拍上的两份间奏几乎相同，线性交叠避免音量凸起。
                Current.volume=volume*(float)(inPlace?k:Math.Sin(k*Math.PI*.5));
                previous.volume=volume*(float)(inPlace?1-k:Math.Cos(k*Math.PI*.5));
                return;
            }
            Current.volume=volume;
            if(previous!=main){previous.volume=0;previous.Stop();}
            if(Instrumental){
                main.volume=0;
                BattleScore.Seek(main,TimeOf(backing));
            }
            previous=null;mixing=false;
        }

        void Advance(double now,bool phaseTwo){
            if(phaseTwo&&score.LongCycle&&instrumental!=null&&
               instrumental.length>=score.backingEnd+score.backingTail){
                if(pendingSwap&&now>=score.swapAt){
                    pendingSwap=false;
                    Begin(now,score.swapFade,aligned:true);
                }else if(now>=score.LoopEnd(Instrumental)){
                    pendingSwap=true;
                    Begin(score.LoopStart(Instrumental)+(now-score.LoopEnd(Instrumental)),
                        Instrumental?score.backingTail:score.vocalTail,sameTrack:true);
                }
                return;
            }
            double dest=score.BattleTime(now,phaseTwo);
            if(dest>=now)return;
            double fade=score.Overlap(Instrumental);
            if(instrumental==null||instrumental.length<(phaseTwo?score.second:score.first)+fade||fade<=0)
                BattleScore.Seek(Current,dest);
            else Begin(dest,fade);
        }

        // 仅返回实际带人声的音源，伴奏时让场景收起所有歌词。
        public AudioSource Follow(bool phaseTwo){
            if(closed)return null;
            var src=get();
            if(src==null||src.clip==null||src.clip.frequency<=0){
                if(main!=null)Detach();
                return null;
            }
            if(main!=src||original!=src.clip){
                Detach();main=src;original=src.clip;volume=src.volume;
            }
            if(!main.isPlaying){
                if(backing!=null&&backing.isPlaying)backing.Pause();
                if(tail!=null&&tail.isPlaying)tail.Pause();
                wasPaused=true;
                return Instrumental?null:main;
            }
            if(wasPaused){
                if(backing!=null)backing.UnPause();
                if(tail!=null)tail.UnPause();
                wasPaused=false;
            }
            if(backing!=null)backing.pitch=main.pitch;
            if(tail!=null&&mixing)tail.pitch=main.pitch;
            if(mixing)Blend();
            if(!mixing)Advance(TimeOf(Current),phaseTwo);
            return Instrumental?null:main;
        }
        void Detach(){
            if(backing!=null){backing.Stop();UnityEngine.Object.Destroy(backing);}
            if(tail!=null){tail.Stop();UnityEngine.Object.Destroy(tail);}
            if(main!=null&&main.clip==original&&(mixing||Instrumental))main.volume=volume;
            main=backing=tail=previous=null;original=null;wasPaused=mixing=Instrumental=pendingSwap=false;
        }
        public void Dispose(){
            if(closed)return;
            closed=true;
            request?.Abort();
            Detach();
            if(instrumental!=null)UnityEngine.Object.Destroy(instrumental);
            instrumental=null;
        }
    }
}
