#Requires -Version 7.2
# 直接编译 StrikeAudio.cs，只替换 Unity 解码、时钟和播放端。使用正式音轨，不读取存档。
param([string]$Package=(Split-Path -Parent $PSScriptRoot))
$ErrorActionPreference='Stop'
$mod=Split-Path -Parent $PSScriptRoot
& "$PSScriptRoot/prepare_voice.ps1" -Check
$warning=Get-Content "$mod/src/ValennaActionWarning.cs" -Raw
if($warning -notmatch 'Traits.Add\(885412, 3\)' -or $warning -notmatch 'Traits.Add\(885413, 1\)' -or
    $warning -match 'Traits.Add\(88541[145678],' -or $warning -match 'for\s*\(int id=885411'){throw '友方被动等级不符'}
foreach($badge in @(@('ally',1),@('ally3',3))){
    $path=Join-Path $Package "resource/vfx/vergilius/$($badge[0]).png"
    $wiki=Get-ChildItem "$mod/../../巴士本地wiki" -Directory -Filter '主线战斗9-42*_files'|Select-Object -First 1
    if((Get-FileHash -LiteralPath $path).Hash -ne (Get-FileHash -LiteralPath "$($wiki.FullName)/60px-友方危险等级$($badge[1]).png").Hash){throw "友方图标不符 $path"}
}
$mock=@'
namespace Newtonsoft.Json {
    class JsonIgnoreAttribute : Attribute {}
    static class JsonConvert {
        public static T DeserializeObject<T>(string json) => System.Text.Json.JsonSerializer.Deserialize<T>(json,
            new System.Text.Json.JsonSerializerOptions{IncludeFields=true});
    }
}
namespace MOD { }
namespace Game {
    class BattleFightContent {}
    class BattleRole {}
    static class BattleHelper { public static BattleFightContent FightContent=new(); }
}
namespace UnityEngine {
    static class Time { public static float realtimeSinceStartup=>0; }
    static class AudioSettings { public static double dspTime=>0; }
    class Object { public static void Destroy(object item){} }
    class AudioClip {
        public string name="";
        public int samples=10,channels=1,frequency=28000;
        public float length=1;
        public static AudioClip Create(string n,int a,int b,int c,bool d)=>new();
        public bool SetData(float[] a,int b)=>true;
        public bool GetData(float[] a,int b)=>true;
    }
    class WaitForEndOfFrame {
        public System.Runtime.CompilerServices.TaskAwaiter GetAwaiter()=>Networking.UnityWebRequest.Frame.GetAwaiter();
    }
}
namespace UnityEngine.Networking {
    enum AudioType { OGGVORBIS }
    class UnityWebRequest:IDisposable {
        public static int Count;
        public static Task Frame=Task.CompletedTask;
        public enum Result { Success }
        public Result result=>Result.Success;
        public string error=>"";
        public DownloadHandlerAudioClip downloadHandler=new();
        public string Filename="";
        public bool isDone=>!Filename.EndsWith("Thumbfather_1_1-1.ogg")||Frame.IsCompleted;
        public UnityWebRequest SendWebRequest(){Count++;return this;}
        public void Abort(){}
        public void Dispose(){}
    }
    class DownloadHandlerAudioClip {
        public bool compressed=true;
        public static AudioClip GetContent(UnityWebRequest r)=>new AudioClip{name=r.Filename};
    }
    static class UnityWebRequestMultimedia {
        public static UnityWebRequest GetAudioClip(string url,AudioType type)=>new UnityWebRequest{Filename=new Uri(url).LocalPath};
    }
}
namespace ValennaBattle {
    class ValennaPlugin {
        public static ValennaPlugin Instance=new();
        public ValennaPlugin Info=>this;
        public string Location="";
        public void Warn(string msg)=>throw new Exception(msg);
        public void Report(string msg){}
    }
    static class StrikeSequence { public static bool CanContinueBattle(BattleFightContent f)=>true; }
    static class ValennaText { public static bool IsEnglish=>true; }
    static class StrikeVoiceCaption {
        public static IDisposable Show(BattleRole actor,string text,float time){VoiceCheck.Captions.Add(text);return null;}
    }
    static class VoiceTempo {
        public static float[] Change(float[] a,int b,int c,float d,CancellationToken t)=>throw new Exception("出现运行时调速");
    }
    static class PrefabSingleton<T> where T:new() { public static bool HasInstance=>true; public static T Instance=new(); }
    class AudioManager {
        public uint PlaySound(AudioClip c,float v,bool loop){VoiceCheck.Fx++;return 1;}
        public void StopSound(uint h){}
    }
    static class ValennaEventAudio {
        public static bool IsLucioRecording(string s)=>s.StartsWith("卢西奥/");
        public static uint PlaySkillVoice(AudioManager a, AudioClip c,float v,string f,bool l,int id,bool text){
            VoiceCheck.Voices.Add(Path.GetFileName(f));return 1;
        }
    }
    public static class VoiceCheck {
        public static List<string> Voices=new(), Captions=new();
        public static int Fx;
        static void Require(bool ok,string msg){if(!ok)throw new Exception(msg);}
        public static string Run(string package){
            ValennaPlugin.Instance.Location=Path.Combine(package,"Bus","ValennaBattle.dll");
            var gate=new TaskCompletionSource<bool>();
            UnityWebRequest.Frame=gate.Task;
            using(var audio=new StrikeAudio()){
                Task all=audio.Load(885128,()=>true,null);
                Require(!all.IsCompleted,"延迟音效模拟无效");
                audio.Advance(0);
                Require(Voices.SequenceEqual(new[]{"6技能.ogg"}) && Captions.Count==1,"解象首句被后续音效阻塞");
                gate.SetResult(true);
                all.GetAwaiter().GetResult();
                audio.Advance(1.74f);
                Require(Voices.Count==1,"后续语音提前");
                audio.Advance(1.75f);audio.Advance(2.6f);audio.Advance(4f);
                Require(Voices.Count==3 && Fx==9,"解象三句和九道音效应各播一次");
            }
            StrikeAudio.ClearBank();
            foreach(int id in new[]{885126,885128,885129,885304})StrikeAudio.PrepareSkill(id);
            int before=UnityWebRequest.Count;
            var picks=new HashSet<string>();
            for(int i=0;i<36;i++)foreach(int id in new[]{885126,885128,885129,885304}){
                Voices.Clear();Captions.Clear();
                using var audio=new StrikeAudio();
                audio.Load(id,()=>true,null).GetAwaiter().GetResult();
                audio.Advance(0);
                if(id==885128 || id==885129) Require(Voices.Count==1 && Captions.Count==1,"首帧缺语音或字幕 "+id);
                int first=Voices.Count;
                audio.Advance(9);audio.Advance(9);
                if(id==885126){
                    Require(first==1 ? Voices.Count==1 && Voices[0]=="解鹿-完整语音.ogg" : Voices.Count==3,"解鹿随机互斥失败");
                    picks.Add(Voices[0]);
                }
                if(id==885129){Require(Voices.Count==1,"处置重播");picks.Add(Voices[0]);}
            }
            Require(picks.Count==4 && UnityWebRequest.Count==before,"随机候选漏预热或重复解码");
            StrikeAudio.ClearBank();
            return "慢音效下首句在第 0 帧提交，144 次轮播无额外解码，两套随机分支及友方警告通过。";
        }
    }
}
'@
Add-Type -TypeDefinition ((Get-Content "$mod/src/StrikeAudio.cs" -Raw)+[Environment]::NewLine+$mock)
[ValennaBattle.VoiceCheck]::Run((Resolve-Path -LiteralPath $Package).Path)
