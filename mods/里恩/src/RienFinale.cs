using System;
using System.IO;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using BusCombat;
using Game;
using HarmonyLib;
using MOD;
using Newtonsoft.Json;
using UnityEngine;

namespace RienPartner
{
    internal static partial class Rien
    {
        sealed class FinaleState
        {
            public BattleRole Lead;
            public DuelBoard Board;
            public string Name;
            public Sprite Still;
            public bool Flip;
            public TaskCompletionSource<bool> Gate;
        }
        static readonly ConditionalWeakTable<BattleFightContent,FinaleState> Finales=new();

        static void RememberFinale(BattleFightContent fight,BattleRole lead){
            if(Finales.TryGetValue(fight,out _))return;
            var sr=lead?.Model==null?null:lead.Model.SpriteRender;
            Finales.Add(fight,new FinaleState{Lead=lead,Name=lead?.Data?.Name??"调查员",
                Still=sr==null?null:sr.sprite,Flip=sr!=null&&sr.flipX});
        }

        // 等原生胜负判定与技能收势结束，交还同一个 Task 给调用者。重复检查共用同一次放映。
        [HarmonyPatch(typeof(BattleFightContent),"CheckFightOver",new[]{typeof(bool),typeof(bool)})]
        static class RoofEnding
        {
            static void Prefix(BattleFightContent __instance){
                if(!__instance.IsFightOver&&Finales.TryGetValue(__instance,out var state)&&state.Lead?.IsDeath==true)
#if DEP_CURRENT
                    BattleFightContent.ServerSetBattleCurrentResult(__instance.Key,EFightResult.EnemeyWin);
#else
                    __instance.CurrentResult=EFightResult.EnemeyWin;
#endif
            }
            static void Postfix(BattleFightContent __instance,ref Task __result){
                if(Finales.TryGetValue(__instance,out var state))
                    __result=WaitForEnding(__result,__instance,state);
            }
            static async Task WaitForEnding(Task original,BattleFightContent fight,FinaleState state){
                await original;
                if(!fight.IsFightOver||fight.CurrentResult!=EFightResult.HeroWin||!Current(fight,state)||!RoofMedia.CanPlay(fight))return;
                if(state.Gate!=null){await state.Gate.Task;return;}
                state.Gate=new TaskCompletionSource<bool>();
                try{
                    while(playing!=null&&Current(fight,state))await Task.Yield();
                    if(Current(fight,state))await Finale(fight,state);
                }catch(Exception e){Plugin.Warn("屋顶终局已中止 "+e);}
                finally{state.Gate.TrySetResult(true);}
            }
        }
        static bool Current(BattleFightContent fight,FinaleState state)=>
#if DEP_CURRENT
            BattleHelper.FightContent==fight&&BattleHelper.Record?.ModuleInfo?.ModuleKey==RoofModule&&
#else
            BattleHelper.FightContent==fight&&BattleHelper.Record?.ModuleKey==RoofModule&&
#endif
            !BattleHelper.GameOptionIsBreak&&Finales.TryGetValue(fight,out var s)&&s==state;

        sealed class EndingTrack
        {
            public CinemaBoard board=null;
            public BattleScore music=null;
            public float attack=0,impact=0;
            public float[] projection=null;
            public object[][] dialogue=null,places=null;
        }
        // 约 2 MB 的分镜和配乐表只解析一次。此任务不创建任何 Unity 对象。
        static Task<EndingTrack> endingData;
        static Task<EndingTrack> LoadEnding()=>endingData??=Task.Run(()=>{
            using var stream=typeof(Plugin).Assembly.GetManifestResourceStream("Rien.Cinema.finale");
            using var reader=new StreamReader(stream);
            var json=reader.ReadToEnd();
            return JsonConvert.DeserializeObject<EndingTrack>(json.Substring(json.IndexOf('{')));
        });
        static byte[] EndingImage(string id){
            using var stream=typeof(Plugin).Assembly.GetManifestResourceStream("Rien.Cinema.end."+id+".png");
            if(stream==null)return null;
            using var buffer=new MemoryStream();
            stream.CopyTo(buffer);return buffer.ToArray();
        }
        static async Task Finale(BattleFightContent fight,FinaleState state){
            // 放映可能早于歌词层的下一次 LateUpdate。先撤伴奏并恢复原生音量，再进入人声高潮。
            if(roofLyrics!=null)roofLyrics.Dispose();
            roofLyrics=null;
            var data=await LoadEnding();
            if(!Current(fight,state)||!RoofMedia.CanPlay(fight))return;
            var reel=new BattleReel{Duration=data.board.duration,WaitForAudio=true,
                Current=()=>Current(fight,state)&&RoofMedia.CanPlay(fight),Load=EndingImage};
            using var take=data.music.BindEnding(reel.Events,RoofMusic);
            var captions=new CinemaTrack{dialogue=data.dialogue};
            var actor=state.Lead;
            Sprite pose=state.Still;
            bool flip=state.Flip;
            void Capture(){
                var sr=actor?.Model==null?null:actor.Model.SpriteRender;
                if(sr!=null&&sr.sprite!=null){pose=sr.sprite;flip=sr.flipX;}
            }
            // 只换画面。碎镜到回忆结束的动作交给分镜，保留变身前最后一帧给回场。
            string root=Sound.ResourceRoot;
            if(!string.IsNullOrEmpty(root)){
                for(int i=0;i<data.dialogue.Length;i++){
                    // 现实中的调查员沿用本人名字，不套用原来良秀的声线。
                    if((string)data.dialogue[i][2]=="$lead")continue;
                    string path=Path.Combine(root,"sound","03 剧情与反应","屋顶回忆","S903V-"+(2104+i)+".ogg");
                    if(File.Exists(path))reel.Cue(Convert.ToSingle(data.dialogue[i][0]),path);
                }
            }
            // 对峙期间逐帧预热末击，避免复色的一帧同时解码大幅的墨迹、火墙和刃光。
            string[] preload={"verse","current","rien","vapor","gust","fire","thread","ash","shade","mirror",
                "reverie","turn","look","pivot","brace","shift","poise","draw","dash","swing","follow","gale","halo","splinters","spiral","mist","beam",
                "glint","rush","ink","stain","bow","blade","flake","recoil","arc","filament",
                "arcwire","arcchips","remnant"};
            int nextArt=0;
            reel.Paint=(c,t)=>{
                if(nextArt<preload.Length&&t>=.24f+nextArt*.14f)c.Texture(preload[nextArt++]);
                c.Shade(1);
                if(t<data.projection[0]&&Alive(actor))Capture();
                data.board.Paint(c,t,(name,rect,alpha)=>{
                    if(name=="@roof"){
                        DrawRoof(c,rect,alpha);
                    }else if(name=="@hero"){
                        if(t>=data.projection[0]&&t<data.projection[1])return;
                        if(pose!=null){
                            try{c.Sprite(pose,rect.center.x,rect.yMax,rect.height,flip,alpha);return;}
                            catch(UnityException){pose=null;}
                        }
                        c.Draw(c.Texture("standin"),rect,alpha);
                    }
                });
                foreach(var loc in data.places){
                    float lo=Convert.ToSingle(loc[0]),hi=Convert.ToSingle(loc[1]);
                    if(t>=lo&&t<hi)c.Text((string)loc[2],209,65,23,
                        new Color(.99f,.82f,.54f,BusCinema.Ease(lo,lo+.5f,t)*(1-BusCinema.Ease(hi-.5f,hi,t))));
                }
                captions.Caption(c,t,state.Name);
            };
            Sound.QuietForCinema();
            playing=reel;
            try{await BusCinema.Play(reel);}
            finally{if(playing==reel)playing=null;}
        }
    }
}
