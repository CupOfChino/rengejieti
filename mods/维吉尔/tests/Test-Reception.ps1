#Requires -Version 7.2
# 直接运行接待业务代码。替身只记录游戏调用，不加载 Unity 或写存档。
$ErrorActionPreference='Stop'
$code=Get-Content -LiteralPath "$PSScriptRoot/../src/Reception.cs" -Raw
$code+=@'

namespace Game {}
namespace GamePlayEvent.NPC {}
namespace MOD {}
namespace UnityEngine {}
namespace HarmonyLib { class HarmonyPatch:Attribute { public HarmonyPatch(Type t,string s){} } }
namespace Vergil945 {
    class Rules {
        public const string StoryKey="VERGIL945", GuidedWin="VG945_GUIDED_WIN";
        public const int Guide=887400, Emperor=887450;
    }
    class CoreHelper {
        public static bool IsInNetworkWorld,GameOptionIsBreak;
        public static ModuleRecordData Record;
        public static Hero MapHero=new();
    }
    class Hero {
        public Hero Room=>this;
        public Hero RoomEntity=>this;
        public Hero Config=>this;
        public string RoomKey="VG945DUSTPIT";
    }
    class CurrentGame { public static bool IsInBattle; }
    class MOD_Entity_BaseRoom:Hero { public void TriggerEnterRoomEvent(){} }
    class ModuleRecordData {
        public ModuleRecordData ModuleInfo=>this;
        public string ModuleKey=Rules.StoryKey;
        readonly Dictionary<string,string> data=new();
        public bool TryGetPlayerRoleContentStorage(string k,out string v)=>data.TryGetValue(k,out v);
        public void SetPlayerRoleContentStorage(string k,string v){data[k]=v;Battle.Log+="flag ";}
    }
    class Singleton<T> where T:new() { public static bool HasInstance=>true; public static T Instance=new(); }
    class MonoSingleton<T>:Singleton<T> where T:new() {}
    class PrefabSingleton<T>:Singleton<T> where T:new() {}
    class LocalizationHandler { public string CurrentLanguage="Chinese",CurrentLanguageCode="zh"; }
    class LocalizationKeyData { public string InputText; }
    class TextParamPlotViewData { public LocalizationKeyData KeyData; }
    class OperationViewData {
        public List<OptionViewData> Options=new();
        public class OptionViewData { public TextParamPlotViewData OptionNameKey; public Func<Task> Callback; }
    }
    class ResManager {
        public ResManager Data=>this;
        public ResManager CharaFactory=>this;
        public object GetConfig(int id)=>id==Rules.Guide||id==Rules.Emperor?this:null;
    }
    class AvgPresenter { public Task FreshRoomOptionDatas(Hero h)=>Task.CompletedTask; }
    class UIAvgPanel { public void ClearOptionBtns(){} }
    class UIMsgConfirmPanel { public Task ShowExplain(string s,string ok){Battle.Log+="warn ";return Task.CompletedTask;} }
    class SaveManager { public Task AutoSave(){Battle.Log+="save ";return Task.CompletedTask;} }
    class ReceptionFilm {
        public static TaskCompletionSource<bool> Gate;
        public static Task<bool> Play(string name,Func<bool> live){
            if(!live())throw new Exception("无效场景仍播放");
            Battle.Log+=name+" ";
            return Gate?.Task??Task.FromResult(true);
        }
    }
    enum EFightResult { HeroWin, Lose }
    enum EModuleClearMode { Normal }
    class BattleTriggerKeyData {}
    class EnterFightOption {
        public bool CustomBattleCotent,CanEscape;
        public List<int> MonsterCfgIds;
        public List<BattleTriggerKeyData> BattleTriggerKeys;
        public string BattleSceneKey;
        public static Action OnReturn;
        public static EnterFightOption Completion;
        public EFightResult Result;
        public bool TechnicalFailure;
        public Task<EnterFightOption> EnterAndCaptureCompletion(Hero h){
            if(!CustomBattleCotent||MonsterCfgIds.Count!=1||MonsterCfgIds[0]!=887450||CanEscape||
               BattleSceneKey!="VG945EMPEROR")throw new Exception("场景、敌人或逃跑设置错误");
            Battle.Log+="fight "; OnReturn?.Invoke(); return Task.FromResult(Completion);
        }
    }
    class ModuleClearOption {
        public string EndingKey;
        public EModuleClearMode ClearMode;
        public LocalizationKeyData Localization_Name,Localization_Des;
        public Task Run(Hero h){Battle.Log+=EndingKey;return Task.CompletedTask;}
    }
    internal static partial class Battle {
        static object Index=new(),Count=new(),Slot=new(),SlotAnchor=new();
        internal static string Log;
        internal static void Check(){
            OperationViewData Menu(){var menu=new OperationViewData();AddReception(menu);return menu;}
            void Expect(string s){if(Log!=s)throw new Exception(Log+" 应为 "+s);Log="";}
            void Run()=>Menu().Options[0].Callback().GetAwaiter().GetResult();
            CoreHelper.Record=new();Log="";
            CoreHelper.IsInNetworkWorld=true;
            if(Menu().Options.Count!=0)throw new Exception("联机出现接待");
            CoreHelper.IsInNetworkWorld=false;CoreHelper.Record.ModuleKey="VG945TRIAL";
            if(Menu().Options.Count!=0)throw new Exception("试战出现接待");
            CoreHelper.Record=new();
            if(Menu().Options[0].OptionNameKey.KeyData.InputText!="开始接待")throw new Exception("开始按钮");
            SlotAnchor=null;Run();Expect("warn ");SlotAnchor=new();
            EnterFightOption.Completion=new(){Result=EFightResult.Lose};Run();Expect("feast fight ");
            EnterFightOption.Completion=new(){TechnicalFailure=true};Run();Expect("feast fight ");
            EnterFightOption.Completion=null;Run();Expect("feast fight ");
            EnterFightOption.Completion=new(){Result=EFightResult.HeroWin};
            EnterFightOption.OnReturn=()=>CoreHelper.Record=new();Run();Expect("feast fight ");
            EnterFightOption.OnReturn=()=>CoreHelper.GameOptionIsBreak=true;Run();Expect("feast fight ");
            CoreHelper.GameOptionIsBreak=false;
            EnterFightOption.OnReturn=()=>CurrentGame.IsInBattle=true;
            ReceptionFilm.Gate=new();
            var first=Menu().Options[0].Callback();Run();Expect("feast ");
            var gate=ReceptionFilm.Gate;ReceptionFilm.Gate=null;gate.SetResult(true);first.GetAwaiter().GetResult();
            Expect("fight flag save duet VG945_GUIDED_WIN");
            CurrentGame.IsInBattle=false;
            if(Menu().Options[0].OptionNameKey.KeyData.InputText!="完成接待")throw new Exception("战后按钮");
            Run();Expect("VG945_GUIDED_WIN");
        }
    }
    public static class ReceptionCases { public static void Run()=>Battle.Check(); }
}
'@
Add-Type -TypeDefinition $code -CompilerOptions '/warn:0'
[Vergil945.ReceptionCases]::Run()
Write-Output '接待流程通过。覆盖入口隔离、缺依赖、战败、异常、中断、重复点击、胜利顺序和战后续结算。'
