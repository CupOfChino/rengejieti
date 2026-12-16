using System;
using UnityEngine;

namespace BusCombat
{
    // sections 每行是放映起点、曲内起点。gain 按放映时间调整增益，和对白及镜头共用时钟。
    public sealed class CinemaMusicMix
    {
        public double[][] sections,gain;
        public double overlap;
        public int Section(double t){
            int i=0;
            while(i+1<sections.Length&&sections[i+1][0]<=t)i++;
            return i;
        }
        public double Position(int i,double t)=>sections[i][1]+t-sections[i][0];
        public double GainAt(double t){
            if(gain==null||gain.Length==0)return 1;
            for(int i=1;i<gain.Length;i++){
                var a=gain[i-1];var b=gain[i];
                if(t>b[0])continue;
                double k=Math.Max(0,(t-a[0])/(b[0]-a[0]));
                return a[1]+(b[1]-a[1])*k*k*(3-2*k);
            }
            return gain[gain.Length-1][1];
        }
        public double Weight(int i,double t){
            double since=t-sections[i][0];
            if(since<0)return 0;
            if(i>0&&since<overlap)return Math.Sin(since/overlap*Math.PI*.5);
            if(i+1>=sections.Length||t<sections[i+1][0])return 1;
            double exit=t-sections[i+1][0];
            return exit>=overlap?0:Math.Cos(exit/overlap*Math.PI*.5);
        }
    }

    // 曲内秒数。可选的长伴奏允许战斗经过尾段，尾段的人声留给终局。
    public sealed class BattleScore
    {
        public double first,repeat,second,returnTo,climax;
        public double toBacking,toVocal;
        public double backingEnd,backingReturn,swapAt,swapFade,vocalTail,backingTail;
        public double Overlap(bool fromBacking)=>fromBacking?toVocal:toBacking;
        public bool LongCycle=>backingEnd>second&&swapAt>Math.Max(returnTo,backingReturn)&&swapAt<second&&swapFade>0;
        public double LoopEnd(bool backing)=>backing?backingEnd:second;
        public double LoopStart(bool backing)=>backing?backingReturn:returnTo;
        public CinemaMusicMix mix;
        public double BattleTime(double now,bool phaseTwo){
            double boundary=phaseTwo?second:first;
            double start=phaseTwo?returnTo:repeat;
            if(now<boundary||boundary<=start)return now;
            return start+(now-boundary)%(boundary-start);
        }
        public double EndingTime(double elapsed)=>climax+elapsed;
        internal static void Seek(AudioSource source,double time){
            var clip=source.clip;
            source.timeSamples=Math.Max(0,Math.Min(clip.samples-1,(int)Math.Round(time*clip.frequency)));
        }
        public void Follow(AudioSource source,bool phaseTwo){
            if(source==null||source.clip==null||!source.isPlaying)return;
            double now=(double)source.timeSamples/source.clip.frequency;
            double dest=BattleTime(now,phaseTwo);
            if(dest<now)Seek(source,dest);
        }
        // 没有指定混音时只定位一次。配置混音后只在新的乐段起点定位，保留原声源的音量与路由。
        public IDisposable BindEnding(CinemaEvents events,Func<AudioSource> get){
            var take=new Ending(get,events,mix);
            events.At(0,()=>take.Play(EndingTime(0)));
            return take;
        }
        sealed class Ending : IDisposable
        {
            readonly Func<AudioSource> get;
            readonly CinemaEvents events;
            readonly CinemaMusicMix mix;
            AudioSource source,other;
            AudioClip clip;
            bool loop,active;
            int current;
            float volume;
            public Ending(Func<AudioSource> getSource,CinemaEvents clock,CinemaMusicMix plan){
                get=getSource;events=clock;mix=plan;
            }
            public void Play(double time){
                try{
                    source=get();
                    if(source==null||source.clip==null||source.clip.length<=time)return;
                    clip=source.clip;loop=source.loop;volume=source.volume;active=true;
                    source.loop=false;
                    Seek(source,time);
                    if(!source.isPlaying)source.Play();
                    if(mix?.sections?.Length>0)events.Advanced+=Update;
                }catch(Exception ex){Dispose();Debug.LogWarning("终局乐段未能切入 "+ex);}
            }
            bool Owns()=>active&&source!=null&&source.clip==clip&&get()==source;
            AudioSource Channel(int index)=>(index&1)==0?source:other;
            void Update(float t){
                try{
                    if(!Owns()){Dispose();return;}
                    int i=mix.Section(t);
                    if(i!=current){
                        if(other==null){
                            other=source.gameObject.AddComponent<AudioSource>();
                            other.playOnAwake=false;other.volume=0;
                            other.outputAudioMixerGroup=source.outputAudioMixerGroup;
                            other.ignoreListenerPause=source.ignoreListenerPause;
                            other.pitch=source.pitch;other.clip=clip;
                        }
                        var next=Channel(i);
                        next.volume=0;
                        Seek(next,mix.Position(i,t));
                        if(!next.isPlaying)next.Play();
                        current=i;
                    }
                    float level=volume*(float)mix.GainAt(t);
                    Channel(i).volume=level*(float)mix.Weight(i,t);
                    if(other!=null){
                        var previous=Channel(i+1);
                        previous.volume=i==0?0:level*(float)mix.Weight(i-1,t);
                        if(previous==other&&previous.volume==0&&other.isPlaying)other.Stop();
                    }
                }catch(Exception ex){Dispose();Debug.LogWarning("终局混音中止 "+ex);}
            }
            public void Dispose(){
                events.Advanced-=Update;
                if(other!=null){other.Stop();UnityEngine.Object.Destroy(other);other=null;}
                if(Owns()){
                    if(mix?.sections?.Length>0){source.Stop();source.volume=volume;}
                    source.loop=loop;
                }
                active=false;
            }
        }
    }
}
