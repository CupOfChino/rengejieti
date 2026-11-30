using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using Game;
using GamePlayEvent;
using GamePlayEvent.Drop;
using GamePlayEvent.NPC;
using HarmonyLib;
using MOD;
using UnityEngine;

namespace ValennaBattle
{
    internal static class ValennaBossEncounter
    {
        internal const string ModuleKey = "VALENNABOSS";
        internal const int BossId = 885201;
        internal const int VictoryTraitId = 885203;
        internal const int Gunblade = 885211;
        internal const int Cutlass = 885213;
        internal const int Cigars = 885214;
        internal const int Vodka = 885215;
        internal const int Hat = 885216;
        internal const string ContinueReception = "valenna.reception.continue";
        private const string PreparationKey = "valenna.reception.preparation";
        private const string VictoryKey = "valenna.reception.victory";
        private const string ArenaKey = "VALENNAARENA";
        private const string WeaponShop = "哈里森军火店";
        private const string MedicineShop = "医院药店";

        private sealed class Reception
        {
            internal bool Busy;
        }

        private static readonly ConditionalWeakTable<ModuleRecordData, Reception> Receptions =
            new ConditionalWeakTable<ModuleRecordData, Reception>();

        internal static bool IsBoss(BattleRole role) =>
            BattleHelper.Record?.ModuleKey == ModuleKey && role?.Data?.ConfigId == BossId && !role.IsAlly;

        private static LocalizationKeyData Text(string zh, string en) =>
            new LocalizationKeyData { InputText = ValennaText.IsEnglish ? en : zh };

        private static Task Explain(string zh, string en) =>
            PrefabSingleton<UIMsgConfirmPanel>.Instance.ShowExplain(ValennaText.IsEnglish ? en : zh, "确定");

        private static bool IsBanned(RoleLibraryData data) =>
            data is PartnerLibraryData && data.BaseData?.ConfigId == ValennaPlugin.PartnerId;

        [HarmonyPatch(typeof(UIRoleSelectPanel), nameof(UIRoleSelectPanel.FreshCards))]
        private static class HidePartner
        {
            private static void Prefix(UIRoleSelectPanel __instance)
            {
                if (BattleHelper.CurModule?.Key == ModuleKey)
                    __instance.SelectedRoleDatas.RemoveAll(IsBanned);
            }

        }

        [HarmonyPatch(typeof(HallWorld), nameof(HallWorld.ALLRole), MethodType.Getter)]
        private static class RecruitmentRoster
        {
            private static void Postfix(List<RoleLibraryData> __result)
            {
                if (PrefabSingleton<UIRoleSelectPanel>.HasInstance && PrefabSingleton<UIRoleSelectPanel>.Instance.IsOpen &&
                    BattleHelper.CurModule?.Key == ModuleKey)
                    __result.RemoveAll(IsBanned);
            }
        }

        [HarmonyPatch(typeof(HallWorld), nameof(HallWorld.RoleFinishModuleCheck), new[] { typeof(RoleLibraryData) })]
        private static class AllowReceptionReplay
        {
            private static void Postfix(RoleLibraryData __0, ref bool __result)
            {
                if (__result && BattleHelper.CurModule?.Key == ModuleKey &&
                    __0?.BaseData?.GetTraitData(VictoryTraitId) != null)
                    __result = false;
            }
        }

        [HarmonyPatch(typeof(MOD_Entity_BaseRoom), nameof(MOD_Entity_BaseRoom.TriggerEnterRoomEvent))]
        private static class OpenReception
        {
            private static void Postfix(MOD_Entity_BaseRoom __instance, ref Task __result)
            {
                var record = BattleHelper.Record;
                if (record?.ModuleKey == ModuleKey && __instance.Config?.RoomKey == ArenaKey)
                    __result = PrepareReception(__result, record);
            }

            private static async Task PrepareReception(Task original, ModuleRecordData record)
            {
                await original;
                if (!ReferenceEquals(BattleHelper.Record, record)) return;
                Reception state = Receptions.GetOrCreateValue(record);
                if (state.Busy) return;
                state.Busy = true;
                try
                {
                    var flags = record.MapSaveRecord.ParamDict;
                    if (flags.ContainsKey(VictoryKey))
                    {
                        await EndReception();
                        return;
                    }
                    if (!flags.ContainsKey(PreparationKey))
                    {
                        await BattleHelper.SceneHeroData.ChangeAttr(true, new List<ChangeAttrData>
                        {
                            new ChangeAttrData(ERoleExtraAttribute.Parts, "500"),
                            new ChangeAttrData(ERoleExtraAttribute.Gold, "5000")
                        });
                        flags.Add(PreparationKey, "1");
                        await Singleton<SaveManager>.Instance.AutoSave(true);
                    }
                    await ShowOptions();
                }
                finally { state.Busy = false; }
            }
        }

        private static Task ShowOptions() => MonoSingleton<AvgPresenter>.Instance.FreshRoomOptionDatas(BattleHelper.MapHero);

        [HarmonyPatch(typeof(AvgPresenter), nameof(AvgPresenter.GetTargetTypeOperationViewData))]
        private static class RoomOptions
        {
            private static void Postfix(MOD_Entity_Hero __0, EOperationType __1, OperationViewData __result)
            {
                var record = BattleHelper.Record;
                if (__1 != EOperationType.Node || record?.ModuleKey != ModuleKey ||
                    __0?.Room?.RoomEntity?.Config?.RoomKey != ArenaKey || BattleHelper.IsInBattle) return;
                var flags = record.MapSaveRecord.ParamDict;
                if (!flags.ContainsKey(PreparationKey) || flags.ContainsKey(VictoryKey)) return;

                var state = Receptions.GetOrCreateValue(record);
                __result.Options.Add(Option("开始接待", "Begin the Reception", () => BeginBattle(record, state)));
                __result.Options.Add(Option("和黑市商人交易", "Trade with the Black Market Merchant",
                    () => OpenShop(record, state, WeaponShop)));
                __result.Options.Add(Option("购置药品", "Buy Medicine", () => OpenShop(record, state, MedicineShop)));
            }
        }

        private static OperationViewData.OptionViewData Option(string zh, string en,
            OperationViewData.OptionViewData.OptionCallbackDelegata action) =>
            new OperationViewData.OptionViewData
            {
                OptionNameKey = new TextParamPlotViewData { KeyData = Text(zh, en) },
                Callback = action
            };

        private static async Task OpenShop(ModuleRecordData record, Reception state, string shop)
        {
            if (state.Busy || !ReferenceEquals(BattleHelper.Record, record)) return;
            state.Busy = true;
            var panel = PrefabSingleton<UIShopPanel>.Instance;
            try
            {
                await new EnterShopOption { OpenKey = shop }.Run(BattleHelper.MapHero);
                while (panel.IsOpen && ReferenceEquals(BattleHelper.Record, record))
                    await new WaitForEndOfFrame();
            }
            catch (Exception error)
            {
                ValennaPlugin.Instance.Report(error);
                if (panel.IsOpen) await panel.Close();
                PrefabSingleton<UISwitchPanel>.Instance.Close();
                await Explain("商店加载失败。", "The shop failed to open.");
            }
            finally
            {
                state.Busy = false;
                if (ReferenceEquals(BattleHelper.Record, record)) PrefabSingleton<UISwitchPanel>.Instance.Close();
            }
            if (ReferenceEquals(BattleHelper.Record, record)) await ShowOptions();
        }

        [HarmonyPatch(typeof(UIShopPanel), nameof(UIShopPanel.SetOpenCameraFollow))]
        private static class ShopWithoutMapCamera
        {
            private static bool Prefix(UIShopPanel __instance) =>
                BattleHelper.Record?.ModuleKey != ModuleKey ||
                __instance.NowShopData?.ShopKey is not (WeaponShop or MedicineShop) ||
                (BattleHelper.MapHero != null && BattleHelper.MapVirtualCam != null);
        }

        private static async Task BeginBattle(ModuleRecordData record, Reception state)
        {
            if (state.Busy || !ReferenceEquals(BattleHelper.Record, record)) return;
            if (!ValennaBossBattle.HasSlots || Singleton<ResManager>.Instance.CharaFactory.Find(BossId) == null)
            {
                await Explain("接待配置未加载。请启用瓦伦希娜和最新版多行动槽。",
                    "Enable Valencina and the latest Extra Action Slots to start the Reception.");
                return;
            }
            state.Busy = true;
            try
            {
                PrefabSingleton<UIAvgPanel>.Instance.ClearOptionBtns();
                await new EnterFightOption
                {
                    CustomBattleCotent = true,
                    MonsterCfgIds = new List<int> { BossId },
                    BattleTriggerKeys = new List<BattleTriggerKeyData> { new BattleTriggerKeyData { Key = ContinueReception } },
                    BattleSceneKey = "教堂"
                }.Run(BattleHelper.MapHero);
                if (!ReferenceEquals(BattleHelper.Record, record)) return;
                if (!BattleHelper.GameOptionIsBreak && Singleton<GameWorld>.Instance.FightResult == EFightResult.HeroWin)
                {
                    record.MapSaveRecord.ParamDict[VictoryKey] = "1";
                    await EndReception();
                }
                else await ShowOptions();
            }
            finally { state.Busy = false; }
        }

        private static async Task EndReception()
        {
            if (BattleHelper.SceneHeroInfo.GetTraitData(VictoryTraitId) == null)
                await new AddTraitOption { Id = VictoryTraitId }.Run(BattleHelper.MapHero);
            await Singleton<SaveManager>.Instance.AutoSave(true);
            await new ModuleClearOption
            {
                Localization_Name = Text("家族肃清者", "Famiglia Purger"),
                Localization_Des = Text("接待结束。", "The Reception is over.")
            }.Run(BattleHelper.MapHero);
        }
    }
}
