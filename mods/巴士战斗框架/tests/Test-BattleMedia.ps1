# PowerShell 7。内存运行三个正式源文件，用可控的协程和音源检查请求顺序，不读游戏或写出 DLL。
$ErrorActionPreference = 'Stop'
$framework = (Get-Item -LiteralPath $PSScriptRoot).Parent
$background = Join-Path $framework.Parent.FullName '自定义播放战斗背景和BGM/src'
$files = @(
    (Join-Path $framework.FullName 'src/BattleMedia.cs')
    "$background/DomainBattle.cs"
    "$background/BattleBgm.cs"
)
$source = foreach ($file in $files) {
    $code = [IO.File]::ReadAllText($file)
    $code.Substring($code.IndexOf('namespace ', [StringComparison]::Ordinal))
}
$fixtures = @'
#define DEP_CURRENT
#pragma warning disable 0649
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Runtime.CompilerServices;
using BusCombat;
using CustomBattleBg;
using Game;
using HarmonyLib;
using UnityEngine;

namespace HarmonyLib {
    class HarmonyPatch : Attribute { public HarmonyPatch(params object[] args) {} }
    static class AccessTools { public static MethodInfo Method(Type type,string name) => type.GetMethod(name); }
}
namespace BusCombat { static class BusPlugin { public static void LogError(string msg) => throw new Exception(msg); } }
namespace DG.Tweening {
    class Tween {}
    static class TweenExtensions { public static void Kill(Tween t,bool complete) {} }
}
namespace Game {
    public class BattleFightContent {
        internal BattleRoom Room = new();
        internal List<BattleRole> Allies = new();
        public void UnInstall() {}
        public void UninstallOnRestart() {}
    }
    class BattleRoom { public BattleRoom RoomEntity => this; public Camera Cam = new(); }
    class GameWorld {}
    static class BattleHelper { public static BattleFightContent FightContent = new(); }
    enum EBuffTriggerType { BattleStart, BattleEnd, BeforeRoundStart }
    enum ETraitState { Wake }
    enum ERoleExtraAttribute { Speed }
    class MOD_Dynamic_Trait { public ETraitState CurrentState => ETraitState.Wake; }
    class RoleData {
        public string Name = "测试", RoleLibraryKey = "A";
        public int GetRoleExtraAttrValue(ERoleExtraAttribute attr) => 1;
        public MOD_Dynamic_Trait GetTraitData(int id) => new();
    }
    class BattleRole { public RoleData Data = new(); public bool IsAlly => true; }
    class BattleActiveBehaviorData { public BattleRole Self; public BattleActiveBehaviorData BattleSkillData, MagicData; public int Id; }
    enum EAudioReferenceType { None, Bgm }
    class AudioResourceReference { public EAudioReferenceType ReferenceType; public string Key; }
    class AudioClipData { public AudioResourceReference AudioReference; public float Volume; }
    class PrefabSingleton<T> where T:new() { public static bool HasInstance => true; public static T Instance = new(); }
    class AudioManager {
        public AudioSource BgmSource = new();
        public AudioResourceReference CurrentBgm = new() { Key="原曲", ReferenceType=EAudioReferenceType.Bgm };
        public object[] MixerGroups;
        public int Restored;
        public void SetBgm(AudioClipData data) { CurrentBgm=data.AudioReference; Restored++; BgmSource.clip=null; }
    }
}
namespace UnityEngine {
    class Camera {}
    class AudioClip { public bool Destroyed; }
    class AudioSource {
        public AudioClip clip;
        public object outputAudioMixerGroup;
        public bool loop, isPlaying;
        public float volume;
        public int Plays, Stops;
        public void Play() { Plays++; isPlaying=true; }
        public void Stop() { Stops++; isPlaying=false; }
    }
    static class Time { public static float realtimeSinceStartup; }
    static class Object {
        public static void DontDestroyOnLoad(object obj) {}
        public static void Destroy(AudioClip clip, float delay=0) { clip.Destroyed=true; }
    }
    class GameObject { public GameObject(string n) {} public T AddComponent<T>() where T:new() => new(); }
    class Coroutine { public IEnumerator Routine; public bool Stopped; }
    class MonoBehaviour {
        public static Queue<Coroutine> Pending = new();
        public Coroutine StartCoroutine(IEnumerator routine) {
            var c=new Coroutine { Routine=routine };
            if (routine.MoveNext()) Pending.Enqueue(c);
            return c;
        }
        public void StopCoroutine(Coroutine c) { c.Stopped=true; }
        public static void Finish() {
            var c=Pending.Dequeue();
            if (c.Stopped) return;
            var sub=(IEnumerator)c.Routine.Current;
            while (sub.MoveNext()) {}
            if (c.Routine.MoveNext()) throw new Exception("音频加载未完成");
        }
    }
}
namespace CustomBattleBg {
    static class MediaLoader {
        public static AudioClip Last;
        public static IEnumerator LoadAudioClip(string path,Action<AudioClip> done) { done(Last=new()); yield break; }
    }
    class DomainProfile {
        public string ExternalOwner="", ExternalId="test", DisplayName="领域", BgFile, BgmFile;
        public bool HalfScreen, BgmLoop;
        public bool HasBackground => BgFile!=null;
        public bool HasBgm => BgmFile!=null;
        public bool HasAnything => HasBackground || HasBgm;
        public bool HasAnyContent => true;
        public int MountType=2, MountId;
    }
    class DomainStore {
        public DomainProfile Player = new();
        public static string SafeRoleName(RoleData role) => role.Name;
        public DomainProfile Find(RoleData role) => Player;
        public string ResolveBackgroundPath(DomainProfile p) => p.BgFile;
        public string ResolveBgmPath(DomainProfile p) => p.BgmFile;
    }
    static class DomainConstants { public const int TraitId=1; public const string VideoMuteKey="mute", CustomBgmKeyPrefix="test"; }
    static class CustomBattleBgPlugin {
        public static DomainStore Store = new();
        public static DomainStore EnsureStore() => Store;
        public static void LogInfo(string msg) {}
        public static List<string> Errors = new();
        public static void LogError(string msg) => Errors.Add(msg);
    }
    static class DomainSkill { public static void OnBattleStart(BattleRole r) {} public static void OnBattleEnd(BattleRole r) {} }
    static class DomainApi { public static bool TryTriggerActionBinding(BattleActiveBehaviorData data) => false; }
    static class DomainEffects {
        public static int Opens, Presentations, Rounds;
        public static DomainProfile Current;
        public static void ApplyOnOpen(BattleRole r, DomainProfile p, string reason, bool show) {
            Current=p; Opens++; if (show) Presentations++;
        }
        public static void OnRoundStart(BattleRole r,string reason) { Rounds++; }
        public static void RemoveCurrent(string reason) { Current=null; }
    }
    static class BattleBgLayer {
        public static int Shows;
        public static bool Visible;
        public static bool Show(Camera c,string path,bool video,bool half) { Shows++; return Visible=true; }
        public static void Hide() { Visible=false; }
    }
}
'@
$checks = @'
public static class MediaChecks {
    static int count;
    static void Check(bool ok,string title) { if (!ok) throw new Exception(title); count++; }
    public static int Run(string path) {
        const string owner="ttrpg.valenna-battle", other="ttrpg.rien.partner";
        var fight=BattleHelper.FightContent;
        var actor=new BattleRole();
        fight.Allies.Add(actor);
        var player=CustomBattleBgPlugin.Store.Player;
        player.BgFile=player.BgmFile=path;
        var scene=new DomainProfile { ExternalOwner=owner, BgFile=path, BgmFile=path };
        var rival=new DomainProfile { ExternalOwner=other, BgFile=path, BgmFile=path };
        var audio=PrefabSingleton<AudioManager>.Instance;
        var speaker=audio.BgmSource;
        int notices=0;
        BattleMedia.ProtectionStarted += f => notices++;
        Check(BattleMedia.Allows(null,null) && BattleMedia.Allows(fight,null),"未保护");
        var a=BattleMedia.Protect(fight," "+owner+" ");
        var b=BattleMedia.Protect(fight,owner);
        Check(a!=null && b!=null && notices==1,"嵌套只通知一次");
        Check(BattleMedia.Protect(fight,other)==null && !BattleMedia.Allows(fight,null),"不能抢占");
        Check(BattleMedia.Allows(new BattleFightContent(),null) && BattleMedia.Allows(fight,owner),"战斗和持有者隔离");
        a.Dispose(); a.Dispose();
        Check(!BattleMedia.Allows(fight,""),"重复释放不提前解锁");
        Check(DomainBattle.PlayBgmOnly(scene,"入场"),"首个开战触发前可播音乐");
        DomainBattle.OnBattleTrigger(actor,EBuffTriggerType.BattleStart);
        DomainBattle.OnBattleTrigger(actor,EBuffTriggerType.BeforeRoundStart);
        Check(DomainEffects.Current==player && DomainEffects.Opens==1 && DomainEffects.Rounds==1,"开战、回合效果仍触发");
        Check(DomainEffects.Presentations==0 && BattleBgLayer.Shows==0 && MonoBehaviour.Pending.Count==1,"跳过玩家领域表现");
        MonoBehaviour.Finish();
        Check(speaker.Plays==1 && DomainBattle.PlayBackgroundOnly(scene,"换景"),"持有者分别换歌、换景");
        var video=new DomainProfile { ExternalOwner=other, BgFile=path };
        var applyBgm=typeof(DomainBattle).GetMethod("ApplyBgm",BindingFlags.NonPublic|BindingFlags.Static);
        applyBgm.Invoke(null,new object[]{video,"无配乐视频",true});
        Check(speaker.isPlaying && speaker.Stops==1 && audio.CurrentBgm.Key!=DomainConstants.VideoMuteKey,
              "被拦截的视频不能静音演出");
        Check(!DomainBattle.PlayVisual(rival,"套装") && !DomainBattle.PlayBackgroundOnly(rival,"背景")
              && !DomainBattle.PlayBgmOnly(rival,"音乐"),"其他播放请求均拦截");
        Check(DomainBattle.ExpandExternal(rival,actor,"强制",true) && DomainEffects.Opens==2
              && DomainEffects.Current==rival && DomainEffects.Presentations==0,"强制展开只结算领域");
        Check(!DomainBattle.StopPlayback("停止",other) && DomainEffects.Current==rival,"其他停止请求无副作用");
        DomainBattle.StopPlayback("注销",other,unregister:true);
        Check(DomainEffects.Current==null && BattleBgLayer.Visible && audio.Restored==0 && speaker.isPlaying,"注销仅撤销自己领域");
        DomainBattle.OnActionStart(new BattleActiveBehaviorData { Self=actor, MagicData=new() });
        Check(DomainEffects.Current==player && DomainEffects.Opens==3 && BattleBgLayer.Shows==1,"挂载行动照常结算");
        Check(DomainBattle.PlayVisual(scene,"整套"),"持有者切换整套");
        MonoBehaviour.Finish();
        Check(speaker.Plays==2 && BattleBgLayer.Shows==2,"演出媒体已应用");
        Check(DomainBattle.StopPlayback("主动停止",owner) && DomainEffects.Current==player
              && audio.Restored==1 && !BattleBgLayer.Visible,"演出方停止不撤销玩家领域");
        b.Dispose();
        Check(BattleMedia.Allows(fight,null) && MonoBehaviour.Pending.Count==0,"释放后不补播");
        DomainBattle.ExpandFor(actor,"再请求");
        Check(BattleBgLayer.Shows==3 && DomainEffects.Opens==3 && MonoBehaviour.Pending.Count==1,"主动再请求只补媒体");
        using (BattleMedia.Protect(fight,other)) {
            Check(!BattleBgLayer.Visible,"里恩接管前撤下旧领域层");
            Check(DomainBattle.PlayBgmOnly(rival,"新音乐"),"允许里恩自己的请求");
        }
        MonoBehaviour.Finish();
        Check(MediaLoader.Last.Destroyed && speaker.Plays==2,"保护开始前的迟到请求在解锁后仍作废");
        MonoBehaviour.Finish();
        Check(speaker.Plays==3 && !MediaLoader.Last.Destroyed,"旧回调不影响后续请求");
        var stale=BattleMedia.Protect(fight,owner);
        speaker.Stop();
        Time.realtimeSinceStartup+=1;
        BattleBgm.Instance.GetType().GetMethod("Update",BindingFlags.NonPublic|BindingFlags.Instance).Invoke(BattleBgm.Instance,null);
        Check(audio.Restored==1,"不允许旧单次音乐结束后恢复原曲");
        var patch=typeof(BattleMedia).GetNestedType("EndFight",BindingFlags.NonPublic);
        var flags=BindingFlags.NonPublic|BindingFlags.Static;
        var prefix=patch.GetMethod("Prefix",flags);
        var methods=(IEnumerable<MethodBase>)patch.GetMethod("TargetMethods",flags).Invoke(null,null);
        var names=new HashSet<string>();
        foreach (var method in methods) names.Add(method.Name);
        Check(names.SetEquals(new[]{"UnInstall","UninstallOnRestart"}),"退战和重开两条清理路径");
        DomainBattle.OnRestartBattle();
        prefix.Invoke(null,new object[]{fight});
        Check(BattleMedia.Allows(fight,null),"重开解除");
        var next=BattleMedia.Protect(fight,other);
        stale.Dispose();
        Check(next!=null && !BattleMedia.Allows(fight,null),"旧战斗句柄不会解开复用对象的新保护");
        next.Dispose();
        DomainBattle.OnBattleTrigger(actor,EBuffTriggerType.BattleStart);
        MonoBehaviour.Finish();
        Check(DomainEffects.Presentations==1 && speaker.Plays==4 && BattleBgLayer.Visible,"普通战斗正常展开和播放");
        DomainBattle.OnExitBattle();
        Check(audio.Restored==2 && audio.CurrentBgm.Key=="原曲" && !BattleBgLayer.Visible && DomainEffects.Current==null,
              "重开沿用旧音源时退战恢复真实原曲");
        using (BattleMedia.Protect(fight,other)) {
            DomainBattle.PlayBgmOnly(rival,"等待加载");
            applyBgm.Invoke(null,new object[]{video,"持有方视频",true});
            MonoBehaviour.Finish();
            Check(!speaker.isPlaying && MediaLoader.Last.Destroyed && audio.CurrentBgm.Key==DomainConstants.VideoMuteKey,
                  "持有方视频接管不会被旧音频打断");
        }
        DomainBattle.OnRestartBattle();
        audio.CurrentBgm.Key="新战斗原曲";
        DomainBattle.OnBattleTrigger(actor,EBuffTriggerType.BattleStart);
        MonoBehaviour.Finish();
        DomainBattle.OnExitBattle();
        Check(audio.CurrentBgm.Key=="新战斗原曲","重开后读取新的游戏原曲");
        BattleHelper.FightContent=null;
        Check(DomainBattle.PlayBgmOnly(scene,"非战斗") && !DomainBattle.PlayVisual(scene,"非战斗"),
              "战斗外仍可独立切歌");
        MonoBehaviour.Finish();
        Check(speaker.isPlaying && DomainBattle.StopPlayback("非战斗停止",other),"非战斗播放和停止");
        var errors=CustomBattleBgPlugin.Errors;
        Check(errors.Count==1 && errors[0].Contains("当前不在战斗中"),"仅有预期的战斗外换景提示 " + string.Join(" / ",errors));
        return count;
    }
}
'@
$runtime = [IO.File]::ReadAllText("$background/DomainApiRuntime.cs")
if ($runtime -notmatch 'StopPlayback\("外部领域注销", requester, unregister: true\)' -or
    $runtime -notmatch 'StopPlayback\(SafeReason\(reason, "外部 API 停止播放"\), Clean\(requester\)\)') {
    throw '请核对注销与停止播放入口的请求方传递'
}
Add-Type -TypeDefinition (($fixtures + [Environment]::NewLine) + ($source -join [Environment]::NewLine) + [Environment]::NewLine + $checks)
"战斗演出保护通过 $([MediaChecks]::Run($PSCommandPath)) 项内存检查，停止和注销入口检查通过。"
