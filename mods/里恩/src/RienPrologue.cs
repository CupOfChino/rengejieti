using System;
using System.IO;
using System.Threading.Tasks;
using Game;
using GamePlayEvent.TimeLine;
using HarmonyLib;
using MOD;
using Newtonsoft.Json;
using UnityEngine;

namespace RienPartner
{
    internal static partial class Rien
    {
        // S950B 是接待前的文字团剧情。S950I1 从进入战场开始，重开只重播后者。
        sealed class PrologueLine {
            public int id { get; set; }
            public string speaker { get; set; }
            public string text { get; set; }
        }
        static PrologueLine[] ReadPrologue(){
            using var stream=typeof(Plugin).Assembly.GetManifestResourceStream("Rien.Roof.S950B.json");
            using var reader=new StreamReader(stream);
            var rows=JsonConvert.DeserializeObject<PrologueLine[]>(reader.ReadToEnd());
            if(rows?.Length!=52)throw new InvalidDataException("S950B 战前对白不完整");
            return rows;
        }
        // 连续同人发言和连续旁白默认会合并成同一气泡。标识随原版历史存档，回滚重建时同样逐句显示。
        const string StoryPrefix="rien.prologue.S950B.";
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
            // 原生 GetNotRichText 会吞掉整句 <时钟语>，只在显示时替换括号。
            var content=RoofText(line.text.Replace('<','＜').Replace('>','＞'));
            content.TarKey=StoryPrefix+line.id;
            if(line.speaker=="旁白")
                return new TextContentNarratorPlotViewData{IsNarrator=true,KeyData=content};
            string portrait=line.speaker switch {
                "里恩"=>"father","良秀"=>"daughter","但丁"=>"manager",
                _=>throw new InvalidDataException("未知战前角色 "+line.speaker)
            };
            bool right=portrait=="father";
            var voice=VoiceKey(line);
            return new RoleDialogData{
                KeyData=content,RoleNameKeyData=RoofText(line.speaker),IsNpc=right,
                OverrideSpeaker=voice,
#if DEP_CURRENT
                VoiceContext=voice==null?default:new VoicePlaybackContext(RoofModule,line.speaker,voice),
#endif
                RoleDir=right?NpcEachDialogOption.EachData.EDir.Right:NpcEachDialogOption.EachData.EDir.Left,
                HeadSprite=new TextureResourceReference{ReferenceType=ETextureReferenceType.HeadIcon,Key="rien_prologue_"+portrait}
            };
        }

        // 原生对话按图片原尺寸布局。但丁原图 140px，显示时与两张 Wiki 头像同为 70px。
        [HarmonyPatch(typeof(UIAvgDialogElement),nameof(UIAvgDialogElement.Fresh))]
        static class PrologueHead {
#if DEP_CURRENT
            // “无发音人”可能清空了上下文。仅给本段当前台词指定原声，时钟语保持无声。
            static void Prefix(string __0,LocalizationKeyData __2,ref string __5,ref VoicePlaybackContext __6){
                var session=reading;
                if(session?.Line==null||!session.Active||session.Line.speaker!=__2?.InputText)return;
                __6=session.Key==null?default:new VoicePlaybackContext(RoofModule,session.Line.speaker,session.Key);
                __5=session.Key==null?null:__0;
            }
#endif
            static void Postfix(UIAvgDialogElement __instance,Sprite __1,LocalizationKeyData __2){
                if(__2?.InputText!="但丁"||__1==null||reading==null)return;
                __instance.Image_HeadIconLeft.rectTransform.sizeDelta=new Vector2(70,70);
            }
        }

        // S950B 按句号匹配。原声库并非台词顺序，旁白和时钟语的编号必须留空。
        static string VoiceKey(PrologueLine line)=>line.speaker is "里恩" or "良秀"?"S903V-"+(2051+line.id):null;
        sealed class Reading : IDisposable {
            public ModuleRecordData Record;
            public LocalStoryVoice Bank;
            public AudioClip Current;
            public string Key;
            public PrologueLine Line;
            public bool Active=>InLobby(Record)&&!BattleHelper.GameOptionIsBreak&&AvgPresenterHelper.IsAvgMode;
#if DEP_CURRENT
            public bool Matches(VoicePlaybackContext voice)=>Key!=null&&voice.ModuleKey==RoofModule&&voice.Speaker==Key&&Active;
#endif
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
            public void Dispose(){FinishLine();Bank?.Dispose();}
        }
        static Reading reading;

        // 用文字团本身的朗读时长、自动播放和加速跳过，不再额外接管点击或按键。
#if DEP_CURRENT
        // #88 在查询录音前会检查合成语音开关。直接交给原生播放通道，仍由文字团负责翻页与中断。
        [HarmonyPatch(typeof(AudioManager),nameof(AudioManager.PlayVoiceSource),new[]{typeof(VoicePlaybackContext),
            typeof(string),typeof(bool),typeof(System.Threading.CancellationToken),typeof(Func<bool>),typeof(Action<uint>),typeof(string)})]
        static class StoryClip {
            static bool Prefix(AudioManager __instance,VoicePlaybackContext __0,bool __2,
                System.Threading.CancellationToken __3,Func<bool> __4,Action<uint> __5,ref Task<float> __result){
                if(!__2||__0.ModuleKey!=RoofModule||__0.Speaker?.StartsWith("S903V-",StringComparison.Ordinal)!=true)return true;
                var session=reading;
                __result=Task.FromResult(0f);
                if(__3.IsCancellationRequested||session?.Matches(__0)!=true||__4?.Invoke()==true)return false;
#else
        [HarmonyPatch(typeof(VoiceManager),nameof(VoiceManager.GetAudioClip),new[]{typeof(string),typeof(string),typeof(bool)})]
        static class StoryClip {
            static bool Prefix(string __0,bool __2,ref Task<AudioClip> __result){
                var session=reading;
                if(!__2||session?.Key==null||session.Key!=__0)return true;
                __result=Task.FromResult<AudioClip>(null);
#endif
                if(session.Bank==null||session.Current!=null||!session.Active||
                    Singleton<GamePlayStateManager>.Instance.IsPlotSpeedUp)return false;
                try{
                    var data=session.Bank.Read(session.Key,out int hz);
                    if(data==null)return false;
                    var clip=session.Current=AudioClip.Create(session.Key,data.Length,1,hz,false);
                    if(!clip.SetData(data,0))return false;
#if DEP_CURRENT
                    if(__3.IsCancellationRequested||reading!=session||!session.Matches(__0)||__4?.Invoke()==true)return false;
                    __instance.PlayVoice(clip,false,0f);
                    __5?.Invoke(__instance.CurrentPlayVoiceId);
                    __result=Task.FromResult(clip.length);
                    if(session.Line?.id==0)Plugin.RoofLog("战前原声开始 "+session.Key);
#else
                    __result=Task.FromResult(clip);
#endif
                }catch(Exception e){Plugin.Warn("战前语音 "+session.Key+" "+e.Message);}
                return false;
            }
        }
#if DEP_CURRENT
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
                Plugin.RoofLog($"战前原生剧情，按钮组 {UIHelper.IsShowPlot}，允许快进 {Allowed.Invoke(manager,null)}");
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
#endif
        static async Task<bool> PlayPrologue(ModuleRecordData record){
            var session=reading=new Reading{Record=record};
#if DEP_CURRENT
            var playback=new ProloguePlayback();
#endif
            try{
                var rows=ReadPrologue();
                try{session.Bank=LocalStoryVoice.Open(Application.dataPath);}
                catch(Exception e){Plugin.Warn("未加载本机战前语音 "+e.Message);}
                Plugin.RoofLog($"开始接待，战前对白 {rows.Length} 条，本机配音 {session.Bank!=null}");
#if DEP_CURRENT
                try{await playback.Enter(session);}
                catch(Exception e){Plugin.Warn("战前原生快进初始化失败，保留逐句阅读 "+e);}
#endif
                foreach(var line in rows){
#if DEP_CURRENT
                    await playback.PaceDialogue();
#endif
                    if(!session.Active||reading!=session)return false;
                    session.Line=line;
                    session.Key=VoiceKey(line);
                    await MonoSingleton<AvgPresenter>.Instance.AddAndShowData(ProloguePlot(line));
                    session.FinishLine();
                }
                Plugin.RoofLog("战前剧情结束");
                if(reading!=session||!session.Active)return false;
            }catch(Exception e){
                Plugin.Warn("战前剧情未能完成 "+e);
                if(session.Active)await PrefabSingleton<UIMsgConfirmPanel>.Instance.ShowExplain("战前剧情加载失败，已返回准备。","确定");
                return false;
            }finally{
                if(reading==session)reading=null;
#if DEP_CURRENT
                try{session.Dispose();}
                finally{
                    try{await playback.Leave();}
                    catch(Exception e){Plugin.Warn("战前原生快进收尾失败 "+e);}
                }
#else
                session.Dispose();
#endif
            }
            // 移除原生剧情标记也可能异步等候。场景已退出或新一轮已接手时不再开战。
            return reading==null&&session.Active;
        }
    }
}
