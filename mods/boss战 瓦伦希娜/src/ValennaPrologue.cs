#if DEP_CURRENT
using System;
using System.IO;
using System.Threading.Tasks;
using Game;
using GamePlayEvent.TimeLine;
using HarmonyLib;
using MOD;
using Newtonsoft.Json;
using UnityEngine;

namespace ValennaBattle
{
    internal static partial class ValennaPrologue
    {
        static string Folder=>Path.Combine(ValennaBattleScene.Assets,"prologue");
        static LocalizationKeyData StoryText(string s)=>new LocalizationKeyData{InputText=s};
        static bool InLobby(ModuleRecordData record)=>record!=null&&record==BattleHelper.Record&&
            ValennaRuntime.ModuleKey(record)==ValennaBossEncounter.ModuleKey&&!BattleHelper.IsInBattle;
        sealed class PrologueLine {
            public int id { get; set; }
            public string speaker { get; set; }
            public string portrait { get; set; }
            public string voice { get; set; }
            public string text { get; set; }
        }
        static PrologueLine[] ReadPrologue(){
            var rows=JsonConvert.DeserializeObject<PrologueLine[]>(File.ReadAllText(Path.Combine(Folder,"S942B.json")));
            if(rows?.Length!=92)throw new InvalidDataException("S942B 战前对白不完整");
            for(int i=0;i<rows.Length;i++)
                if(rows[i]?.id!=i||string.IsNullOrEmpty(rows[i].text)||string.IsNullOrEmpty(rows[i].portrait))
                    throw new InvalidDataException("S942B 错行 "+i);
            return rows;
        }
        // 连续同人发言和连续旁白默认会合并成同一气泡。标识随原版历史存档，回滚重建时同样逐句显示。
        const string StoryPrefix="valenna.prologue.S942B.";
        static bool IsStoryLine(LocalizationKeyData data)=>data?.TarKey?.StartsWith(StoryPrefix,StringComparison.Ordinal)==true;
        [HarmonyPatch(typeof(RoleDialogData),nameof(RoleDialogData.CheckDialogMerge))]
        static class StoryDialogRow {
            static void Postfix(RoleDialogData __instance,ref bool __result){
                if(__result&&IsStoryLine(__instance.KeyData))__result=false;
            }
        }
        [HarmonyPatch(typeof(TextContentNarratorPlotViewData),nameof(TextContentNarratorPlotViewData.CheckNarratorMerge))]
        static class StoryNarratorRow {
            static void Postfix(TextContentNarratorPlotViewData __instance,ref bool __result){
                if(__result&&IsStoryLine(__instance.KeyData))__result=false;
            }
        }

        static BasePlotViewData ProloguePlot(PrologueLine line){
            var content=StoryText(line.text);
            content.TarKey=StoryPrefix+line.id;
            bool right=line.portrait is "valencina" or "lucio";
            string voice=line.voice;
            return new RoleDialogData{
                KeyData=content,RoleNameKeyData=StoryText(line.speaker),IsNpc=right,
                OverrideSpeaker=voice,
                VoiceContext=voice==null?default:new VoicePlaybackContext(ValennaBossEncounter.ModuleKey,line.speaker,voice),
                RoleDir=right?NpcEachDialogOption.EachData.EDir.Right:NpcEachDialogOption.EachData.EDir.Left,
                HeadSprite=new TextureResourceReference{ReferenceType=ETextureReferenceType.HeadIcon,Key="valenna_story_"+line.portrait}
            };
        }

        [HarmonyPatch(typeof(UIAvgDialogElement),nameof(UIAvgDialogElement.Fresh))]
        static class PrologueHead {
            static void Prefix(string __0,LocalizationKeyData __2,ref string __5,ref VoicePlaybackContext __6){
                var session=reading;
                if(session?.Line==null||!session.Active||session.Line.speaker!=__2?.InputText)return;
                __6=session.Key==null?default:new VoicePlaybackContext(ValennaBossEncounter.ModuleKey,session.Line.speaker,session.Key);
                __5=session.Key==null?null:__0;
            }
        }

        // 逐句匹配 Wiki 明示的录音号，有两处跳号。仅保留当前一句，快进不读声音。
        sealed class Reading : IDisposable {
            public ModuleRecordData Record;
            public AudioClip Current;
            public bool Played,Transition,Settled;
            public string Key;
            public PrologueLine Line;
            public bool Active=>InLobby(Record)&&!BattleHelper.GameOptionIsBreak&&AvgPresenterHelper.IsAvgMode;
            public bool Matches(VoicePlaybackContext voice)=>Key!=null&&voice.ModuleKey==ValennaBossEncounter.ModuleKey&&voice.Speaker==Key&&Active;
            public void FinishLine(){
                Line=null;
                Key=null;
                if(Current==null)return;
                if(PrefabSingleton<AudioManager>.HasInstance){
                    var player=PrefabSingleton<AudioManager>.Instance;
                    if(player.GetCurrentVoiceHandle()?.Clip==Current)player.StopVoice();
                }
                UnityEngine.Object.Destroy(Current);
                Current=null;
            }
            public void Dispose(){FinishLine();}
        }
        static Reading reading;

        // 用文字团本身的朗读时长、自动播放和加速跳过，不再额外接管点击或按键。
        // #88 在查询录音前会检查合成语音开关。直接交给原生播放通道，仍由文字团负责翻页与中断。
        [HarmonyPatch(typeof(AudioManager),nameof(AudioManager.PlayVoiceSource),new[]{typeof(VoicePlaybackContext),
            typeof(string),typeof(bool),typeof(System.Threading.CancellationToken),typeof(Func<bool>),typeof(Action<uint>),typeof(string)})]
        static class StoryClip {
            static bool Prefix(AudioManager __instance,VoicePlaybackContext __0,bool __2,
                System.Threading.CancellationToken __3,Func<bool> __4,Action<uint> __5,ref Task<float> __result){
                if(!__2||__0.ModuleKey!=ValennaBossEncounter.ModuleKey||__0.Speaker?.StartsWith("S903V-",StringComparison.Ordinal)!=true)return true;
                var session=reading;
                __result=Task.FromResult(0f);
                if(__3.IsCancellationRequested||session?.Matches(__0)!=true||__4?.Invoke()==true)return false;
                if(session.Current==null||session.Played||!session.Active||
                    Singleton<GamePlayStateManager>.Instance.IsPlotSpeedUp)return false;
                try{
                    var clip=session.Current;
                    if(__3.IsCancellationRequested||reading!=session||!session.Matches(__0)||__4?.Invoke()==true)return false;
                    session.Played=true;
                    __instance.PlayVoice(clip,false,0f);
                    __5?.Invoke(__instance.CurrentPlayVoiceId);
                    __result=Task.FromResult(clip.length);
                    if(session.Line?.id==0)ValennaPlugin.Instance.Report("战前原声开始 "+session.Key);
                }catch(Exception e){ValennaPlugin.Instance.Warn("战前语音 "+session.Key+" "+e.Message);}
                return false;
            }
        }
        // 接待按钮直接发送文字，未经过原生剧情节点。正式版同时用世界剧情状态控制按钮组、
        // 用单机剧情节点控制能否快进。世界 key 只负责配对退出，单机节点的事件 ID 必须为 null。
        sealed class ProloguePlayback {
            static readonly System.Reflection.MethodInfo Begin=AccessTools.Method(typeof(GamePlayStateManager),"BeginPlotSkipNode"),
                Clear=AccessTools.Method(typeof(GamePlayStateManager),"ClearPlotSkip"),
                Pace=AccessTools.Method(typeof(GamePlayStateManager),"PaceSkippedDialogueAsync"),
                Sequence=AccessTools.PropertyGetter(typeof(GamePlayStateManager),"PlotSkipSequence"),
                EventId=AccessTools.PropertyGetter(typeof(GamePlayStateManager),"PlotSkipEventId"),
                PlayerAuto=AccessTools.PropertyGetter(typeof(GamePlayStateManager),"PlayerPlotAutoPlay"),
                ToggleAuto=AccessTools.Method(typeof(GamePlayStateManager),"TogglePlayerPlotAutoPlay",Type.EmptyTypes),
                Allowed=AccessTools.PropertyGetter(typeof(GamePlayStateManager),"CanSkipCurrentPlot");
            BaseWorldInstance world;
            GamePlayStateManager manager;
            string key;
            int? sequence;
            bool? autoPlay;
            bool Current=>world==CoreHelper.World&&!CoreHelper.IsInNetworkWorld&&
                Singleton<GamePlayStateManager>.HasInstance&&manager==Singleton<GamePlayStateManager>.Instance;
            bool OwnsNode=>sequence.HasValue&&Current&&sequence.Value==(int)Sequence.Invoke(manager,null);

            public async Task Enter(Reading session){
                if(!session.Active||CoreHelper.IsInNetworkWorld||CoreHelper.World==null)return;
                world=CoreHelper.World;
                manager=Singleton<GamePlayStateManager>.Instance;
                if(Begin==null||Clear==null||Pace==null||Sequence==null||EventId==null||Allowed==null)
                    throw new MissingMethodException("GamePlayStateManager 剧情快进接口");
                // 不覆盖外部事件或已在播放的原生剧情。
                if(world.PlotState==BaseWorldInstance.EPlotState.Play||EventId.Invoke(manager,null)!=null)return;
                var allow=Enum.Parse(Begin.GetParameters()[1].ParameterType,"Allow");
                // 只记录玩家自己的选项。强制自动、临时暂停和联机托管都不能反写为偏好。
                if(PlayerAuto?.ReturnType==typeof(bool)&&ToggleAuto?.ReturnType==typeof(bool))
                    autoPlay=(bool)PlayerAuto.Invoke(manager,null);
                var plotKey=StoryPrefix+Guid.NewGuid().ToString("N");
                await world.AddPlotKey(plotKey);
                key=plotKey;
                if(!Current||reading!=session||!session.Active||EventId.Invoke(manager,null)!=null)return;
                sequence=(int)Begin.Invoke(manager,new object[]{null,allow,false,0});
                if(PrefabSingleton<UISetAndTimeCtrlPanel>.HasInstance)
                    PrefabSingleton<UISetAndTimeCtrlPanel>.Instance.CheckPlotBtnDisplay();
                ValennaPlugin.Instance.Report($"战前原生剧情，按钮组 {UIHelper.IsShowPlot}，允许快进 {Allowed.Invoke(manager,null)}");
            }

            // 和原生 SkipRemainingDialogs 一样，快进时按每帧的文字预算让出主线程，仍逐句写历史。
            public Task PaceDialogue()=>manager!=null&&manager.IsPlotSpeedUp&&OwnsNode
                ?(Task)Pace.Invoke(manager,null):Task.CompletedTask;

            void RestoreControls(){
                if(!OwnsNode)return;
                try{
                    if(PrefabSingleton<UISetAndTimeCtrlPanel>.HasInstance)
                        PrefabSingleton<UISetAndTimeCtrlPanel>.Instance.CheckPlotBtnDisplay();
                }finally{
                    // 面板关闭时原版通常已清节点，不二次清除，也不清后继事件的节点。
                    if(OwnsNode)Clear.Invoke(manager,new object[]{null});
                    if(autoPlay.HasValue&&Current&&(bool)PlayerAuto.Invoke(manager,null)!=autoPlay.Value)
                        ToggleAuto.Invoke(manager,null);
                }
            }

            public async Task Leave(){
                if(key==null)return;
                try{
                    if(OwnsNode&&manager.IsPlotSpeedUp&&PrefabSingleton<UISetAndTimeCtrlPanel>.HasInstance)
                        PrefabSingleton<UISetAndTimeCtrlPanel>.Instance.ResetSkip();
                }finally{
                    try{await world.RemovePlotKey(key);}
                    finally{RestoreControls();}
                }
            }
        }
        internal static async Task<bool> PlayPrologue(ModuleRecordData record){
            var session=reading=new Reading{Record=record};
            var playback=new ProloguePlayback();
            try{
                var rows=ReadPrologue();
                ValennaPlugin.Instance.Report($"开始接待，S942B 战前对白 {rows.Length} 条");
                using var scene=new StoryScene();
                try{await playback.Enter(session);}
                catch(Exception e){ValennaPlugin.Instance.Warn("战前原生快进初始化失败，保留逐句阅读 "+e);}
                foreach(var line in rows){
                    await playback.PaceDialogue();
                    if(!session.Active||reading!=session)return false;
                    session.Line=line;
                    session.Key=line.voice;
                    session.Played=false;
                    await scene.Change(line.id,session);
                    if(!session.Active||reading!=session)return false;
                    if(!Skipping){
                        session.Current=await StrikeAudio.ReadClip(Path.Combine(Folder,line.voice+".ogg"),
                            Time.realtimeSinceStartup+5f,()=>session.Active&&reading==session&&!Skipping);
                        if(!session.Active||reading!=session)return false;
                    }
                    await MonoSingleton<AvgPresenter>.Instance.AddAndShowData(ProloguePlot(line));
                    session.FinishLine();
                }
                ValennaPlugin.Instance.Report("战前剧情结束");
                if(reading!=session||!session.Active)return false;
            }catch(Exception e){
                ValennaPlugin.Instance.Warn("战前剧情未能完成 "+e);
                if(session.Active)await PrefabSingleton<UIMsgConfirmPanel>.Instance.ShowExplain("战前剧情加载失败，已返回准备。","确定");
                return false;
            }finally{
                if(reading==session)reading=null;
                try{session.Dispose();}
                finally{
                    try{await playback.Leave();}
                    catch(Exception e){ValennaPlugin.Instance.Warn("战前原生快进收尾失败 "+e);}
                }
            }
            // 移除原生剧情标记也可能异步等候。场景已退出或新一轮已接手时不再开战。
            return reading==null&&session.Active;
        }
    }
}
#endif
