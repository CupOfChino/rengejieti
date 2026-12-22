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
        internal const int LucioBossId = 885220;
        internal static bool IsLucio(BattleRole role) => role?.Data?.ConfigId == LucioBossId && !role.IsAlly && ValennaRuntime.ModuleKey(BattleHelper.Record) == ModuleKey;

        internal const int BossId = 885201;
        internal const int ClassicBossId = 885227;
        internal static bool IsValencinaId(int? id) => id is BossId or ClassicBossId;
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
        internal const string HallSceneKey = "VALENNAHALL";
        private const string WeaponShop = "哈里森军火店";
        private const string MedicineShop = "医院药店";

        private enum Route { Full, Classic }

        private sealed class Reception
        {
            internal bool Busy;
            internal bool ChoosingRoute;
            internal bool FinalePlayed;
        }

        private static readonly ConditionalWeakTable<ModuleRecordData, Reception> Receptions =
            new ConditionalWeakTable<ModuleRecordData, Reception>();

        internal static void MarkFinalePlayed(ModuleRecordData record)
        {
            if (record != null) Receptions.GetOrCreateValue(record).FinalePlayed = true;
        }

        internal static bool IsBoss(BattleRole role) =>
            ValennaRuntime.ModuleKey(BattleHelper.Record) == ModuleKey && IsValencinaId(role?.Data?.ConfigId) && !role.IsAlly;

        private static LocalizationKeyData Text(string zh, string en) =>
            new LocalizationKeyData { InputText = ValennaText.IsEnglish ? en : zh };

        private static Task Explain(string zh, string en) =>
            PrefabSingleton<UIMsgConfirmPanel>.Instance.ShowExplain(ValennaText.IsEnglish ? en : zh, "确定");

        private static bool IsBanned(RoleLibraryData data) =>
            data is PartnerLibraryData && data.BaseData?.ConfigId is ValennaPlugin.PartnerId or LucioShows.PartnerId;

        [HarmonyPatch(typeof(UIRoleSelectPanel), nameof(UIRoleSelectPanel.FreshCards))]
        private static class HidePartner
        {
            private static void Prefix(UIRoleSelectPanel __instance)
            {
                if (ValennaRuntime.CurrentModuleKey == ModuleKey)
                    __instance.SelectedRoleDatas.RemoveAll(IsBanned);
            }

        }

        [HarmonyPatch(typeof(HallWorld), nameof(HallWorld.ALLRole), MethodType.Getter)]
        private static class RecruitmentRoster
        {
            private static void Postfix(List<RoleLibraryData> __result)
            {
                if (PrefabSingleton<UIRoleSelectPanel>.HasInstance && PrefabSingleton<UIRoleSelectPanel>.Instance.IsOpen &&
                    ValennaRuntime.CurrentModuleKey == ModuleKey)
                    __result.RemoveAll(IsBanned);
            }
        }

        [HarmonyPatch(typeof(HallWorld), nameof(HallWorld.RoleFinishModuleCheck), new[] { typeof(RoleLibraryData) })]
        private static class AllowReceptionReplay
        {
            private static void Postfix(RoleLibraryData __0, ref bool __result)
            {
                if (__result && ValennaRuntime.CurrentModuleKey == ModuleKey &&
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
                if (ValennaRuntime.ModuleKey(record) == ModuleKey && __instance.Config?.RoomKey == ArenaKey)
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
#if DEP_CURRENT
                    ValennaPrologue.Hall();
                    var flags = new ValennaRuntime.Flags(record);
#else
                    var flags = record.MapSaveRecord.ParamDict;
#endif
                    if (flags.TryGetValue(VictoryKey, out string victory))
                    {
                        await EndReception(RouteFromVictory(victory));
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
#if DEP_CURRENT
                        await MonoSingleton<SaveManager>.Instance.AutoSave();
#else
                        await Singleton<SaveManager>.Instance.AutoSave(true);
#endif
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
                if (__1 != EOperationType.Node || ValennaRuntime.ModuleKey(record) != ModuleKey ||
                    __0?.Room?.RoomEntity?.Config?.RoomKey != ArenaKey || BattleHelper.IsInBattle) return;
#if DEP_CURRENT
                var flags = new ValennaRuntime.Flags(record);
#else
                var flags = record.MapSaveRecord.ParamDict;
#endif
                if (!flags.ContainsKey(PreparationKey) || flags.ContainsKey(VictoryKey)) return;

                var state = Receptions.GetOrCreateValue(record);
                if (state.ChoosingRoute)
                {
                    __result.Options.Add(Option("完整接待", "Full Reception", () => BeginBattle(record, state, Route.Full)));
                    __result.Options.Add(Option("直接接待瓦伦希娜", "Face Valencina Directly", () => BeginBattle(record, state, Route.Classic)));
                    __result.Options.Add(Option("返回准备", "Back to Preparations", () => SetRouteMenu(record, state, false)));
                    return;
                }

                __result.Options.Add(Option("开始接待", "Begin the Reception", () => SetRouteMenu(record, state, true)));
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

        private static async Task SetRouteMenu(ModuleRecordData record, Reception state, bool choosing)
        {
            if (state.Busy || !ReferenceEquals(BattleHelper.Record, record)) return;
            state.Busy = true;
            try
            {
                state.ChoosingRoute = choosing;
                await ShowOptions();
            }
            finally { state.Busy = false; }
        }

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
                ValennaRuntime.ModuleKey(BattleHelper.Record) != ModuleKey ||
#if DEP_CURRENT
                __instance.ShopKey is not (WeaponShop or MedicineShop) ||
#else
                __instance.NowShopData?.ShopKey is not (WeaponShop or MedicineShop) ||
#endif
                (BattleHelper.MapHero != null && BattleHelper.MapVirtualCam != null);
        }

        // 旧存档用「1」登记胜利，结局沿用当时已显示的「家族肃清者」。
        private static Route RouteFromVictory(string value) => value == "full" ? Route.Full : Route.Classic;

        private static LocalizationKeyData RoutePrompt(Route route) => route == Route.Full
            ? Text("和维吉尔一起，迎战拇指父辈、子辈", "Face the Thumb Nursefather and Apprentice alongside Vergilius.")
            : Text("直接迎战瓦伦希娜。她以80%生命入场，心与狩猎时刻已启用。全队开场获得鲜血护盾，并共享3层安瓿。开始接待？",
                "Face Valencina alone. She starts at 80% HP with Shin and Time to Hunt active. Your party starts with Blood Shield and shares 3 Ampules. Begin the reception?");

        private static EnterFightOption CreateFight(Route route) => new EnterFightOption
        {
            CustomBattleCotent = true,
            MonsterCfgIds = new List<int> { route == Route.Full ? LucioBossId : ClassicBossId },
            BattleTriggerKeys = route == Route.Classic
                ? new List<BattleTriggerKeyData> { new BattleTriggerKeyData { Key = ContinueReception } }
                : new List<BattleTriggerKeyData>(),
            BattleSceneKey = HallSceneKey
        };

        private static async Task BeginBattle(ModuleRecordData record, Reception state, Route route)
        {
            if (state.Busy || !ReferenceEquals(BattleHelper.Record, record)) return;
            state.Busy = true;
            try
            {
                bool confirmed = false;
                await PrefabSingleton<UIMsgConfirmPanel>.Instance.ShowOpt(RoutePrompt(route),
                    Text("开始接待", "Begin Reception"), Text("返回选择", "Back"), () => confirmed = true, null);
                if (!ReferenceEquals(BattleHelper.Record, record)) return;
                if (!confirmed)
                {
                    await ShowOptions();
                    return;
                }
                var fight = CreateFight(route);
                var factory = Singleton<ResManager>.Instance.CharaFactory;
                if (!ValennaBossBattle.HasSlots || factory.Find(fight.MonsterCfgIds[0]) == null ||
                    (route == Route.Full && factory.Find(BossId) == null))
                {
                    await Explain("接待配置未加载。请启用瓦伦希娜和最新版多行动槽。",
                        "Enable Valencina and the latest Extra Action Slots to start the Reception.");
                    if (ReferenceEquals(BattleHelper.Record, record)) await ShowOptions();
                    return;
                }
                PrefabSingleton<UIAvgPanel>.Instance.ClearOptionBtns();
#if DEP_CURRENT
                if (route == Route.Full)
                {
                    ReceptionCinema.Prime(record);
                    if (factory.Find(VergiliusRules.Guide)==null || !await ValennaPrologue.PlayPrologue(record))
                    {
                        if (ReferenceEquals(BattleHelper.Record,record) && !BattleHelper.GameOptionIsBreak)
                        {
                            if(factory.Find(VergiliusRules.Guide)==null)
                                await Explain("维吉里乌斯角色表未加载，请检查接待工程。","Vergilius is missing from the Reception data.");
                            await ShowOptions();
                        }
                        return;
                    }
                    ReceptionCinema.Prepare(record);
                }
                using var media = ValennaBattleScene.OpenReception();
                var completion = await fight.EnterAndCaptureCompletion(BattleHelper.MapHero);
                if (!ReferenceEquals(BattleHelper.Record, record)) return;
#if DEP_CURRENT
                bool finalePlayed = state.FinalePlayed;
                state.FinalePlayed = false;
#endif
                if (!BattleHelper.GameOptionIsBreak && completion?.Result == EFightResult.HeroWin && !completion.TechnicalFailure)
                {
                    record.ModuleInfo.SetPlayerRoleContentStorage(VictoryKey, route == Route.Full ? "full" : "classic");
#else
                await fight.Run(BattleHelper.MapHero);
                if (!ReferenceEquals(BattleHelper.Record, record)) return;
                if (!BattleHelper.GameOptionIsBreak && Singleton<GameWorld>.Instance.FightResult == EFightResult.HeroWin)
                {
                    record.MapSaveRecord.ParamDict[VictoryKey] = route == Route.Full ? "full" : "classic";
#endif
#if DEP_CURRENT
                    // 只在首次真实胜利播放。带胜利标记读档由 PrepareReception 直接走原结算。
                    if (route == Route.Full && !finalePlayed)
                    {
                        await ReceptionCinema.Show("finale", () => ReferenceEquals(BattleHelper.Record, record));
                        if (!ReferenceEquals(BattleHelper.Record, record)) return;
                    }
#endif
                    await EndReception(route);
                }
                else await ShowOptions();
            }
            finally
            {
#if DEP_CURRENT
                if (route == Route.Full) ReceptionCinema.Stop();
#endif
                state.Busy = false;
            }
        }

        private static ModuleClearOption Ending(Route route) => new ModuleClearOption
        {
            Localization_Name = route == Route.Full
                ? Text("完整接待——家族肃清者", "Full Reception — Famiglia Purger")
                : Text("家族肃清者", "Famiglia Purger"),
            Localization_Des = Text("接待结束。", "The Reception is over.")
        };

        private static async Task EndReception(Route route)
        {
            if (BattleHelper.SceneHeroInfo.GetTraitData(VictoryTraitId) == null)
                await new AddTraitOption { Id = VictoryTraitId }.Run(BattleHelper.MapHero);
#if DEP_CURRENT
            await MonoSingleton<SaveManager>.Instance.AutoSave();
#else
            await Singleton<SaveManager>.Instance.AutoSave(true);
#endif
            await Ending(route).Run(BattleHelper.MapHero);
        }
    }
}
