using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using Game;
using Game.SkillData;
using HarmonyLib;
using MOD;

namespace ValennaBattle
{
    internal static class LucioBooks
    {
        internal const int TextbookId = 885314;
        internal const int ManualId = 885315;

        private static readonly ConditionalWeakTable<ModuleRecordData, SemaphoreSlim> IssueGates = new();

        private static MOD_Dynamic_Item EquippedManual(BattleRole role) =>
            role?.Data?.Equips?.Find(item => ValennaKit.IsItem(item, ManualId));

        internal static bool HasManual(BattleRole role) => EquippedManual(role) != null;

        internal static async Task RestoreManual(BattleRole role, bool equipNewBook)
        {
            if (!LucioShows.IsPartner(role) || role.IsDeath ||
                Singleton<ResManager>.Instance.MythicalFactory.Find(ManualId) == null) return;
            RoleData data = role.Data;
            data.RoleMythicalItemDatas ??= new List<MythicalGradeData>();
            var slot = data.RoleMythicalItemDatas.Find(entry => entry?.Grade == EMythicalItemPriceGrade.First);
            bool migrated = false;
            if (slot == null)
            {
                slot = new MythicalGradeData { Grade = EMythicalItemPriceGrade.First };
                data.RoleMythicalItemDatas.Add(slot);
            }
            if (slot.MythicalId <= 0)
            {
                slot.MythicalId = ManualId;
                migrated = true;
            }
            if (slot.MythicalId != ManualId || data.Equips == null || data.BagItems == null) return;
#if DEP_CURRENT
            if (!ValennaKit.HasInventory(data)) return;
#endif
            var manual = await ValennaKit.KeepOneEquipment(role, ManualId);
            if (manual == null)
            {
                await data.AddItem(ManualId, showAddItemTip: false, triggerAutoEquip: false);
                manual = data.BagItems.Find(item => ValennaKit.IsItem(item, ManualId));
                migrated = true;
            }
            if (manual == null) return;
            manual.IsLockedOnNpc = false;
            // 只给旧伙伴补装。平常读档尊重玩家自行换下的书。
            if (migrated && equipNewBook && data.Equips.TrueForAll(item => item?.EquipType != EEquipType.Book))
                await manual.EquipItem(role, false);
        }

        internal static async Task EnterModule(BattleRole role, bool entering = true)
        {
            if (!LucioShows.IsPartner(role)) return;
#if DEP_CURRENT
            if (BattleHelper.Record?.ModuleInfo == null) return;
            var flags = new ValennaRuntime.Flags(BattleHelper.Record);
            string key = "valenna.lucio.manual/" + role.Data.RoleLibraryKey;
            if (flags.ContainsKey(key))
            {
                await IssueTextbook(role, entering);
                return;
            }
            await RestoreManual(role, equipNewBook: true);
#endif
            var manual = role.Data.BagItems.Find(item => ValennaKit.IsItem(item, ManualId));
            if (manual != null && role.Data.Equips.TrueForAll(item => item?.EquipType != EEquipType.Book))
                await manual.EquipItem(role, false);
#if DEP_CURRENT
            if (HasManual(role) || manual != null) flags[key] = "1";
#endif
            await IssueTextbook(role, entering);
        }

        internal static async Task IssueTextbook(BattleRole role, bool entering)
        {
            var record = BattleHelper.Record;
            if (record == null || !LucioShows.IsPartner(role) || role.IsDeath || !LucioKit.Has(role, LucioKit.DiscipleTrait)) return;
#if DEP_CURRENT
            if (!ValennaKit.HasInventory(role.Data)) return;
#endif
            var gate = IssueGates.GetValue(record, _ => new SemaphoreSlim(1));
            await gate.WaitAsync();
            try
            {
#if DEP_CURRENT
                var issued = new ValennaRuntime.Flags(record);
#else
                record.MapSaveRecord ??= new MapRecordData();
                var issued = record.MapSaveRecord.ParamDict ??= new Dictionary<string, string>();
#endif
                string key = "valenna.lucio.textbook.885314/" + role.Data.RoleLibraryKey;
                if (issued.ContainsKey(key)) return;
                var textbook = await ValennaKit.KeepOneEquipment(role, TextbookId);
                if (textbook == null)
                {
                    await role.Data.AddItem(TextbookId, triggerAutoEquip: false);
                    textbook = role.Data.BagItems.Find(item => ValennaKit.IsItem(item, TextbookId));
                    if (textbook == null)
                    {
                        ValennaPlugin.Instance.Warn("卢西奥：教本未写入伙伴背包（885314）");
                        return;
                    }
                }
                else if (entering && textbook.GetCharge(role.Data) != 1)
                    await textbook.SetCharge(role, 1);
                issued[key] = "1";
            }
            finally { gate.Release(); }
        }

        internal static Task RecoverOnClashWin(BattleRole winner) =>
            EquippedManual(winner) == null ? Task.CompletedTask :
                winner.Data.ChangeAttr(true, new ChangeAttrData(ERoleExtraAttribute.CurrentSan, "1"));

#if DEP_CURRENT
        [HarmonyPatch(typeof(BattleHelper), nameof(BattleHelper.GetDiceChangeDetailList),
            new[] { typeof(Game.BattleRole), typeof(EDiceValueType), typeof(int), typeof(DiceVariableData), typeof(MOD.CheckDetailAdditionalData) })]
#else
        [HarmonyPatch(typeof(BattleHelper), nameof(BattleHelper.GetDiceChangeDetailList))]
#endif
        private static class OpposedDice
        {
            private static void Postfix(BattleRole __0, EDiceValueType __1, int __2,
                CheckDetailAdditionalData __4, List<CheckDetailData> __result)
            {
                if (__4?.IsSkillCompareCheck != true || __result == null || EquippedManual(__0) is not { } book ||
                    __0.Data.CheckDisableRewardDice(__1, __2)) return;
                __result.Add(new CheckDetailData
                {
                    SourceType = ESourceType.Equip, Id = ManualId, EquipData = book, ChangeValue = 1
                });
            }
        }

        [HarmonyPatch(typeof(BattleRole), nameof(BattleRole.TriggerBuffs))]
        private static class OpposedResult
        {
            private static void Postfix(BattleRole __instance, EBuffTriggerType __0, object[] __1, ref Task __result)
            {
                if (__0 == EBuffTriggerType.AfterDiceCheck && __1?.Length >= 3 &&
                    __1[1] is true && __1[2] is EDiceResult.Success && EquippedManual(__instance) != null)
                    __result = RecoverAfter(__result, __instance);
            }

            private static async Task RecoverAfter(Task original, BattleRole role)
            {
                await original;
                await RecoverOnClashWin(role);
            }
        }

        internal static int OrdinaryClashDice(BattleRole role) => EquippedManual(role) == null ? 0 : 1;
    }
}
