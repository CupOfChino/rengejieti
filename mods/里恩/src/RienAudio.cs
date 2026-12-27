using UnityEngine.Networking;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using BattleSkillEvent;
using Game;
using Game.SkillData;
using GamePlayEvent;
using HarmonyLib;
using MOD;
using Newtonsoft.Json;
using UnityEngine;
using BusCombat;
using B = BusCombat.BattleStatus;
using Rng = UnityEngine.Random;

namespace RienPartner
{
    internal static partial class Rien
    {
        internal static class Sound
        {
            sealed class Lines { public Cue[] lines=null; }
            sealed class Sheet { public Cue[] cues=null; }
            internal sealed class Cue {
                public string id=null,file=null,text=null,subtitle=null;
                public float at=0,volume=100,speed=1;
                public int group=0;
                public bool voice=false;
                internal bool Voice=>voice||file.StartsWith("01 ")||file.StartsWith("02 ")||file.StartsWith("03 ")||!string.IsNullOrWhiteSpace(subtitle);
            }
            static readonly Dictionary<string,Cue> LinesById=new();
            static readonly Dictionary<(string,float),Task<AudioClip>> Clips=new();
            static readonly Queue<(BattleRole actor,Cue cue,int version,Task<AudioClip> clip)> Pending=new();
            static readonly List<Channel> Skills=new();
            static readonly List<(AudioManager manager,uint id)> Handles=new();
            static readonly FieldInfo Active=typeof(AudioManager).GetField("_usingSoundList",BindingFlags.Instance|BindingFlags.NonPublic);
            static readonly System.Random Pick=new();
            static string root;
            internal static string ResourceRoot => root;
            const string ClearId="rien_order_clear";
            static Task<AudioClip> clearClip;
            static BattleFightContent battle;
            static CancellationTokenSource lifetime;
            static uint speaking;
            static IDisposable caption;

            internal static void Configure(string dll)
            {
                try {
                    var dir=Path.GetDirectoryName(string.IsNullOrEmpty(dll)?typeof(Plugin).Assembly.Location:dll);
                    root=Path.GetFullPath(Path.Combine(dir,"..","resource"));
                    var marker=Path.Combine(dir,"RienPartner.Local.rienpath");
                    if(File.Exists(marker)){
                        string dev=File.ReadAllText(marker).Trim();
                        if(Path.IsPathRooted(dev)&&!dev.StartsWith(@"\\")&&File.Exists(Path.Combine(dev,"voice-subtitles.json")))root=dev;
                    }
                    LinesById.Clear();
                    foreach(var line in JsonConvert.DeserializeObject<Lines>(File.ReadAllText(Path.Combine(root,"voice-subtitles.json"))).lines)
                        if(line.id!=null&&line.file!=null&&(line.id==ClearId||line.file.StartsWith("01 ")||line.file.StartsWith("02 ")))LinesById[line.id]=line;
                }catch(Exception ex){Plugin.Warn("里恩音源配置读取失败 "+ex.Message);}
            }

            // 下达和完成各播放一次，独立于解放与就绪语音。战斗结束也不截断尾音。
            internal static async void OrderText(bool clear)
            {
                try{
                    if(!LinesById.TryGetValue(ClearId,out var cue))return;
                    if(clearClip==null||clearClip.IsCompleted&&clearClip.Result==null)
                        clearClip=Decode(cue.file,1,CancellationToken.None);
                    // 接收新指令与完成指令使用同一段传呼机音色。
                    var pending=clearClip;
                    var clip=await pending;
                    if(clip!=null&&pending==clearClip&&PrefabSingleton<AudioManager>.HasInstance)
                        PrefabSingleton<AudioManager>.Instance.PlaySound(clip,1f,false);
                }catch(Exception ex){Plugin.Warn("里恩指令完成音效 "+ex.Message);}
            }
            internal static async void Shutdown()
            {
                Stop();
                var pending=clearClip;
                clearClip=null;
                if(pending!=null&&await pending is AudioClip clip)UnityEngine.Object.Destroy(clip);
            }

            static bool Begin()
            {
                var f=BattleHelper.FightContent;
                if(f==null||!BattleHelper.IsInBattle)return false;
                if(!ReferenceEquals(battle,f)){Stop();battle=f;lifetime=new CancellationTokenSource();}
                return true;
            }
            internal static void Say(BattleRole actor,int id,int version=-1)
            {
                if(playing!=null)return;
                if(id<=0||!Begin()||!LinesById.TryGetValue("9SV-BAT17-"+id.ToString("00"),out var cue))return;
                Pending.Enqueue((actor,cue,version,Load(cue.file,1)));
            }

            internal static float CountSample(float sample)
            {
                float v=sample*1.5f;
                // 高峰处平滑限幅，避免响亮的辅音削顶。
                float peak=Math.Abs(v);
                return peak<=.9f?v:Math.Sign(v)*(1f-.01f/(peak-.8f));
            }
            static Task<AudioClip> Load(string file,float speed)
            {
                if(!Clips.TryGetValue((file,speed),out var task))
                    Clips[(file,speed)]=task=Decode(file,speed,lifetime.Token);
                return task;
            }
            static async Task<AudioClip> Decode(string file,float speed,CancellationToken token)
            {
                AudioClip clip=null;
                try{
                    if(speed!=1){
                        var source=await Load(file,1);
                        if(token.IsCancellationRequested||source==null)return null;
                        int channels=source.channels,hz=source.frequency,count=checked(source.samples*channels);
                        if(count<=0||count>4000000)throw new IOException("变速音频过长");
                        float[] pcm=new float[count];
                        if(!source.GetData(pcm,0))throw new IOException("无法读取采样");
                        float[] output=await Task.Run(()=>RienTempo.Change(pcm,channels,hz,speed,token),token);
                        token.ThrowIfCancellationRequested();
                        clip=AudioClip.Create(file,output.Length/channels,channels,hz,false);
                        if(!clip.SetData(output,0))throw new IOException("无法写入采样");
                        return clip;
                    }
                    if(string.IsNullOrEmpty(file)||Path.IsPathRooted(file)||file.Contains("..")||file.Contains(":")||
                       !file.EndsWith(".ogg",StringComparison.OrdinalIgnoreCase))throw new IOException("音频路径无效");
                    string path=Path.Combine(root,"sound",file);
                    if(!File.Exists(path))throw new FileNotFoundException(file);
                    using var request=UnityWebRequestMultimedia.GetAudioClip(new Uri(path).AbsoluteUri,AudioType.OGGVORBIS);
                    ((DownloadHandlerAudioClip)request.downloadHandler).compressed=false;
                    float end=Time.realtimeSinceStartup+8;
                    var op=request.SendWebRequest();
                    while(!op.isDone){
                        await Task.Yield();
                        if(token.IsCancellationRequested||Time.realtimeSinceStartup>end){request.Abort();return null;}
                    }
                    token.ThrowIfCancellationRequested();
                    if(request.result!=UnityWebRequest.Result.Success)throw new IOException(request.error);
                    clip=DownloadHandlerAudioClip.GetContent(request);
                    // 只在解码计数语音时增益一次。AudioSource 的音量上限为 1。
                    if(clip!=null&&file.StartsWith("01 自动播报/代行报数/",StringComparison.Ordinal)){
                        var samples=new float[checked(clip.samples*clip.channels)];
                        if(clip.GetData(samples,0)){
                            for(int i=0;i<samples.Length;i++)samples[i]=CountSample(samples[i]);
                            if(!clip.SetData(samples,0))Plugin.Warn("里恩报数增益写入失败 "+file);
                        }else Plugin.Warn("里恩报数采样读取失败 "+file);
                    }
                    return clip;
                }catch(OperationCanceledException){return null;}
                catch(Exception ex){
                    if(clip!=null)UnityEngine.Object.Destroy(clip);
                    Plugin.Warn("里恩音频解码失败 "+file+" "+ex.Message);return null;
                }
            }

            // 整招用游戏时间，动作由渲染帧游标推进。仅随机组抽一条，不改变战斗随机数序列。
            internal sealed class Channel : IDisposable
            {
                readonly BattleRole actor;
                readonly Queue<(Cue cue,Task<AudioClip> clip)> waiting=new();
                readonly float start=Time.time;
                internal Channel(BattleRole x,Cue[] cues){
                    actor=x;
                    foreach(var c in cues.Where(c=>c!=null&&c.file!=null&&c.at>=0&&c.at<=60&&c.volume>0&&c.volume<=100&&
                        c.speed>=.5f&&c.speed<=2&&c.group>=0&&c.group<=32)
                        .GroupBy(c=>c.group).SelectMany(g=>g.Key==0?(IEnumerable<Cue>)g:new[]{g.ElementAt(Pick.Next(g.Count()))})
                        .OrderBy(c=>c.at))waiting.Enqueue((c,Load(c.file,c.speed)));
                }
                internal void Step(float time,RienMoves.InkMix ink=null){
                    while(waiting.Count>0&&waiting.Peek().cue.at<=time){
                        var item=waiting.Dequeue();
                        // 在分镜触发时判定，不让异步解码的完成先后改变换手次序。
                        var c=item.cue;
                        float gain=ink==null||c.Voice?1:ink.Gain(c.file,c.at,c.speed,Time.unscaledTime);
                        if(gain>0)_=PlayCue(c,item.clip,lifetime.Token,gain);
                    }
                }
                internal void Tick()=>Step(Time.time-start);
                async Task PlayCue(Cue cue,Task<AudioClip> task,CancellationToken token,float gain){
                    try{
                        var clip=await task;
                        if(token.IsCancellationRequested||clip==null||!Alive(actor))return;
                        if(cue.Voice&&(Pending.Count>0||speaking!=0))return;
                        Play(actor,clip,cue.volume/100f*gain,cue.Voice,cue.subtitle);
                    }catch(Exception ex){Plugin.Warn("里恩技能音效 "+ex.Message);}
                }
                public void Dispose(){waiting.Clear();Skills.Remove(this);}
            }
            static Cue[] ReadCues(int id){
                var file=Path.Combine(root,"skill-audio",id+".json");
                return File.Exists(file)?JsonConvert.DeserializeObject<Sheet>(File.ReadAllText(file))?.cues:null;
            }
            // 第一段确认可以出招时先说台词，随后抽取新武器的报数沿用正常队列。
            // 手动整招配音优先。若已有台词在播，跳过本次，不在后续段补播。
            internal static void Attack(BattleRole actor,int id){
                try{
                    if(root==null||playing!=null||!IsRoofBoss(actor)||!Begin()||speaking!=0||Pending.Count!=0)return;
                    var pool=Announcements.Attack(id,Unmasked(actor));
                    if(pool.Length==0||ReadCues(id)?.Any(c=>c?.file!=null&&c.Voice)==true)return;
                    if(LinesById.TryGetValue("9SV-BAT17-"+pool[Pick.Next(pool.Length)],out var cue))
                        Pending.Enqueue((actor,cue,-1,Load(cue.file,1)));
                }catch(Exception ex){Plugin.Warn("里恩技能语音 "+id+" "+ex.Message);}
            }
            internal static Channel MaskTrack(BattleRole actor,CinemaTrack track){
                if(root==null||!Begin())return null;
                QuietForCinema();
                return new Channel(actor,MaskSounds.Select(c=>new Cue{
                    at=track.ShortElapsed(c.time),volume=83,
                    file="04 战斗音效/演出 sq2/indexfather_sq2_"+c.num+".ogg"
                }).ToArray());
            }
            static Dictionary<string,Cue[]> officialTracks;
            // Step 传入官方原轴的秒数，截取连镰时只筛事件，不能再把 at 减去 from。
            internal static Channel Official(BattleRole actor,string key,float from,float to){
                try{
                    if(root==null||!Begin()||from>=to)return null;
                    if(officialTracks==null){
                        using var stream=typeof(Rien).Assembly.GetManifestResourceStream("Rien.Show.999.bin")
                            ??throw new FileNotFoundException("Rien.Show.999.bin");
                        using var reader=new StreamReader(stream);
                        officialTracks=JsonConvert.DeserializeObject<Dictionary<string,Cue[]>>(reader.ReadToEnd());
                    }
                    if(!officialTracks.TryGetValue(key,out var cues))throw new InvalidDataException(key);
                    return new Channel(actor,cues.Where(c=>c.at>=from-.00001f&&c.at<to-.000001f).ToArray());
                }catch(Exception ex){Plugin.Warn("里恩官方音轨 "+key+" "+ex.Message);return null;}
            }
            internal static Channel Track(BattleRole actor,int id,bool skill,float startAt=0){
                try{
                    if(root==null||!Begin())return null;
                    var cues=ReadCues(id);
                    if(cues==null||cues.Length==0||cues.Length>64)return null;
                    if(startAt>0)cues=cues.Where(c=>c!=null&&c.at>=startAt-.0001f).ToArray();
                    var channel=new Channel(actor,cues);
                    // 动作音轨的零秒由分镜落位后首次 Step 触发。
                    if(skill){Skills.Add(channel);channel.Step(0);}
                    return channel;
                }catch(Exception ex){Plugin.Warn("里恩音轨 "+id+" "+ex.Message);return null;}
            }
            static void Play(BattleRole actor,AudioClip clip,float volume,bool voice,string text)
            {
                if(voice&&playing!=null)return;
                if(!PrefabSingleton<AudioManager>.HasInstance)return;
                var manager=PrefabSingleton<AudioManager>.Instance;
                uint handle=manager.PlaySound(clip,volume,false,isVoice:voice);
                if(handle==0)return;
                Handles.Add((manager,handle));
                if(!voice)return;
                speaking=handle;
                caption=RienCaption.Show(actor,text,clip.length);
            }
            static bool Playing(AudioManager manager,uint id)=>
                manager!=null&&(Active?.GetValue(manager) as List<AudioManager.AudioHandle>)?.Exists(s=>s.HandleId==id)==true;
            internal static void Tick()
            {
                if(lifetime==null)return;
                if(!BattleHelper.IsInBattle||!ReferenceEquals(battle,BattleHelper.FightContent)){Stop();return;}
                try {
                    for(int i=Handles.Count-1;i>=0;i--){
                        var h=Handles[i];
                        if(Playing(h.manager,h.id))continue;
                        Handles.RemoveAt(i);
                        if(h.id==speaking){speaking=0;caption?.Dispose();caption=null;}
                    }
                    while(speaking==0&&Pending.Count!=0&&PrefabSingleton<AudioManager>.HasInstance){
                        var entry=Pending.Peek();
                        if(!entry.clip.IsCompleted)break;
                        Pending.Dequeue();
                        if(!Alive(entry.actor)||entry.clip.Result==null)continue;
                        if(entry.version>=0){
                            var s=StateFor(entry.actor);
                            if(s==null||!s.Ready||s.Version!=entry.version||s.Running)continue;
                        }
                        Play(entry.actor,entry.clip.Result,1,true,entry.cue.text);
                    }
                    for(int i=Skills.Count-1;i>=0;i--)Skills[i].Tick();
                }catch(Exception ex){Plugin.Warn("里恩播报 "+ex.Message);Stop();}
            }

            internal static void QuietForCinema(){
                Pending.Clear();
                if(speaking!=0)foreach(var h in Handles)
                    if(h.id==speaking&&Playing(h.manager,h.id))h.manager.StopSound(h.id);
                caption?.Dispose();caption=null;speaking=0;
            }
            internal static void Stop()
            {
                if(lifetime==null)return;
                lifetime.Cancel();
                lifetime.Dispose();
                lifetime=null;
                Pending.Clear();Skills.Clear();
                caption?.Dispose();caption=null;
                RienCaption.ClearBattle(battle);
                foreach(var h in Handles)if(Playing(h.manager,h.id))h.manager.StopSound(h.id);
                Handles.Clear();speaking=0;
                foreach(var t in Clips.Values)if(t.Status==TaskStatus.RanToCompletion&&t.Result!=null)UnityEngine.Object.Destroy(t.Result);
                Clips.Clear();battle=null;
            }
        }
    }
}
