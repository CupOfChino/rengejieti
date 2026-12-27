using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using Game;
using GamePlayEvent;
using GamePlayEvent.NPC;
using HarmonyLib;
using MOD;
using UnityEngine;
using R=Vergil945.Rules;

namespace Vergil945
{
    internal static partial class Battle
    {
        const string ReceptionRoom="VG945DUSTPIT",EmperorScene="VG945EMPEROR";
        const string VictoryFlag="vergil945.guided.victory";
        sealed class ReceptionState { internal bool Busy; }
        static readonly ConditionalWeakTable<ModuleRecordData,ReceptionState> Receptions=new();

        static bool SameRecord(ModuleRecordData record)=>record!=null&&!CoreHelper.IsInNetworkWorld&&
            ReferenceEquals(record,CoreHelper.Record)&&record.ModuleInfo?.ModuleKey==R.StoryKey;
        static bool AtReception(ModuleRecordData record)=>SameRecord(record)&&
            !CurrentGame.IsInBattle&&CoreHelper.MapHero?.Room?.RoomEntity?.Config?.RoomKey==ReceptionRoom;
        static bool VictorySaved(ModuleRecordData record)=>record.ModuleInfo.TryGetPlayerRoleContentStorage(VictoryFlag,out string value)&&value==R.GuidedWin;
        static bool English=>Singleton<LocalizationHandler>.HasInstance&&
            (Singleton<LocalizationHandler>.Instance.CurrentLanguage=="English"||
             string.Equals(Singleton<LocalizationHandler>.Instance.CurrentLanguageCode,"en",StringComparison.OrdinalIgnoreCase));
        static LocalizationKeyData Label(string zh,string en)=>new LocalizationKeyData{InputText=English?en:zh};
        static void AddReception(OperationViewData menu){
            var record=CoreHelper.Record;
            if(!AtReception(record))return;
            menu.Options.Add(new OperationViewData.OptionViewData{
                OptionNameKey=new TextParamPlotViewData{KeyData=VictorySaved(record)?
                    Label("完成接待","Finish Reception"):Label("开始接待","Begin Reception")},
                Callback=()=>Receive(record)
            });
        }

        [HarmonyPatch(typeof(MOD_Entity_BaseRoom),nameof(MOD_Entity_BaseRoom.TriggerEnterRoomEvent))]
        static class ReceptionLobby {
            static void Postfix(MOD_Entity_BaseRoom __instance,ref Task __result){
                if(__instance.Config?.RoomKey==ReceptionRoom&&CoreHelper.Record?.ModuleInfo?.ModuleKey==R.StoryKey)
                    __result=Refresh(__result,CoreHelper.Record);
            }
            static async Task Refresh(Task prior,ModuleRecordData record){
                await prior;
                if(AtReception(record)&&!Receptions.GetOrCreateValue(record).Busy)
                    await MonoSingleton<AvgPresenter>.Instance.FreshRoomOptionDatas(CoreHelper.MapHero);
            }
        }

        static async Task Receive(ModuleRecordData record){
            if(!AtReception(record))return;
            var state=Receptions.GetOrCreateValue(record);
            if(state.Busy)return;
            state.Busy=true;
            // 战斗完成回调和房间重新显示之间，FightContent 仍可能未释放。
            bool Ready()=>SameRecord(record)&&!CoreHelper.GameOptionIsBreak;
            bool InLobby()=>Ready()&&AtReception(record);
            try{
                // 结算前自动存档的读档入口。绝不重复进战或再播连携。
                if(!VictorySaved(record)){
                    var factory=Singleton<ResManager>.Instance.Data?.CharaFactory;
                    if(Index==null||Count==null||Slot==null||SlotAnchor==null||
                        factory?.GetConfig(R.Guide)==null||factory.GetConfig(R.Emperor)==null){
                        await PrefabSingleton<UIMsgConfirmPanel>.Instance.ShowExplain(
                            English?"Check the reception data and enable Extra Action Slots.":"请检查接待角色表并启用最新版多行动槽。",English?"OK":"确定");
                        return;
                    }
                    PrefabSingleton<UIAvgPanel>.Instance.ClearOptionBtns();
                    if(!await ReceptionFilm.Play("feast",InLobby)||!InLobby())return;
                    var encounter=new EnterFightOption{
                        CustomBattleCotent=true,MonsterCfgIds=new List<int>{R.Emperor},
                        BattleTriggerKeys=new List<BattleTriggerKeyData>(),CanEscape=false,BattleSceneKey=EmperorScene
                    };
                    var result=await encounter.EnterAndCaptureCompletion(CoreHelper.MapHero);
                    if(!Ready()||result?.Result!=EFightResult.HeroWin||result.TechnicalFailure)return;
                    record.ModuleInfo.SetPlayerRoleContentStorage(VictoryFlag,R.GuidedWin);
                    await MonoSingleton<SaveManager>.Instance.AutoSave();
                    if(!Ready()||!await ReceptionFilm.Play("duet",Ready))return;
                }
                if(Ready())await new ModuleClearOption{
                    EndingKey=R.GuidedWin,ClearMode=EModuleClearMode.Normal,
                    Localization_Name=Label("那一天，突然.....","One Day, Suddenly....."),
                    Localization_Des=Label("蜚蠊皇帝倒下了。","The Cockroach Emperor has fallen.")
                }.Run(CoreHelper.MapHero);
            }finally{
                state.Busy=false;
                if(InLobby())await MonoSingleton<AvgPresenter>.Instance.FreshRoomOptionDatas(CoreHelper.MapHero);
            }
        }
    }
}
