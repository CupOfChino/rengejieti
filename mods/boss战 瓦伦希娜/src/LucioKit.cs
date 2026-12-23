using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using Game;
using GamePlayEvent;
using HarmonyLib;
using MOD;

namespace ValennaBattle
{
    internal static class LucioKit
    {
        internal const int SwordId = 885310;
        internal const int CutlassId = 885311;
        internal const int BadgeId = 885312;
        internal const int TieId = 885313;
#if DEP_CURRENT
        private static readonly int[] InvestigatorGear = { SwordId, CutlassId, BadgeId, TieId, LucioBooks.ManualId };
#endif
        internal const int DiscipleTrait = 885321;
        internal const int DuelTrait = 885322;
        internal const int SwordsmanshipTrait = 885323;
        internal const int HuntTrait = 885324;
        internal const int ManualTrait = 885325;
        internal const int DuelBuff = 885331;
        internal const int BossDuelBuff = 885338;
        internal const int PowerDownBuff = CustomBattleBg.Status.BattleStatus.PowerDownId;
        internal static int DuelStatus(BattleRole source) =>
            ValennaBossEncounter.IsLucio(source) ? BossDuelBuff : DuelBuff;
        internal const int TendonBuff = 885332;
        internal const int AttackLevelBuff = CustomBattleBg.Status.BattleStatus.AttackLevelId;
        internal const int ManualBuff = 885334;
        internal const int HasteBuff = CustomBattleBg.Status.BattleStatus.HasteId;

        private static readonly ConditionalWeakTable<RoleData, SemaphoreSlim> TraitGates =
            new ConditionalWeakTable<RoleData, SemaphoreSlim>();
        private static readonly ConditionalWeakTable<RoleData, SemaphoreSlim> GearGates =
            new ConditionalWeakTable<RoleData, SemaphoreSlim>();

        internal static bool Has(BattleRole role, int trait) =>
            role?.Data?.Traits != null && role.GetTraitData(trait == DuelTrait && ValennaBossEncounter.IsLucio(role) ? 885222 : trait)?.Config != null;

        internal static bool Equipped(BattleRole role, int itemId) =>
            role?.Data?.Weapons?.Exists(item => ValennaKit.IsItem(item, itemId)) == true;

        internal static async Task RefreshTraits(BattleRole role, bool inLibrary = false)
        {
            if (!LucioShows.IsPartner(role)) return;
            RoleData data = role.Data;
            var gate = TraitGates.GetValue(data, _ => new SemaphoreSlim(1));
            await gate.WaitAsync();
            try
            {
#if DEP_CURRENT
                // 自建卡只补永久特质。旧伙伴的意志迁移、神话栏修复都不能套到玩家底卡上。
                if (ValennaPlugin.IsLucioInvestigator(data))
                {
                    for (int id = DiscipleTrait; id <= ManualTrait; id++)
                    {
                        if (!data.Traits.Exists(t => t?.Id == id))
                            await TraitHelper.AddTrait(data, id, false, false, false, true, true);
                        var trait = data.Traits.Find(t => t?.Id == id);
                        if (trait != null) trait.IsInitGet = true;
                    }
                    return;
                }
#endif
                // 预览版的旧伙伴已保存意志 50。补回原始基数，再让教本按原生特质扣 10。
                if (data.Traits.All(item => item?.Id != ManualTrait) && data.Attribute?.AttrDict != null &&
                    data.Attribute.AttrDict.TryGetValue(EHeroAttribute.POW, out var will) && will._baseValue == 50)
                {
                    will.Assign(60);
#if DEP_CURRENT
                    await data.UpdateValueOnAttrChanged(EHeroAttribute.POW, showChangeTip: false, isDynamic: false);
#else
                    await data.UpdateValueOnAttrChanged(EHeroAttribute.POW, showChangeTip: false);
#endif
                }
                for (int id = DiscipleTrait; id <= ManualTrait; id++)
                {
                    if (data.Traits.Exists(trait => trait?.Id == id)) continue;
                    await TraitHelper.AddTrait(data, id, false, false, false, false);
                }
                await LucioBooks.RestoreManual(role, equipNewBook: !inLibrary);
            }
            finally { gate.Release(); }
        }

        internal static async Task EnterModule(BattleRole role, bool entering = true)
        {
#if DEP_CURRENT
            if (!ValennaKit.HasInventory(role?.Data)) return;
            bool investigator = ValennaPlugin.IsLucioInvestigator(role.Data);
            if (ValennaPlugin.UsesLucioModel(role.Data) && (!investigator || CoreHelper.IsInNetworkWorld)) return;
#endif
            await RefreshTraits(role);
            if (!Has(role, DiscipleTrait) || role.IsDeath) return;
            var gate = GearGates.GetValue(role.Data, _ => new SemaphoreSlim(1));
            await gate.WaitAsync();
            try
            {
#if DEP_CURRENT
                if (investigator)
                {
                    // 满槽时保护刚穿上的另一把刀和另一件饰品。书只进当前副本装备栏。
                    foreach (int id in InvestigatorGear)
                        await ValennaKit.EquipInvestigatorItem(role, id, id == SwordId || id == CutlassId, InvestigatorGear);
                    await LucioBooks.IssueTextbook(role, entering);
                    await PartnerAttackHand.GiveDie(role);
                    return;
                }
#endif
                await EquipWeapon(role, SwordId, 0, entering);
                await EquipWeapon(role, CutlassId, 1, entering);
                await EquipAccessory(role, BadgeId, entering);
                await EquipAccessory(role, TieId, entering);
#if DEP_CURRENT
                await LucioBooks.EnterModule(role, entering);
#else
                if (entering) await LucioBooks.EnterModule(role);
                else await LucioBooks.IssueTextbook(role, entering: false);
#endif
                if (LucioShows.IsPartner(role)) await PartnerAttackHand.GiveDie(role);
            }
            finally { gate.Release(); }
        }

        private static async Task<MOD_Dynamic_Item> FindOrGive(BattleRole role, int id, bool entering)
        {
            var item = role.GetCurrentAllItem().Find(candidate => ValennaKit.IsItem(candidate, id));
            // 读档不替玩家重新穿上主动卸下的物品。
            if (item != null) return !entering && role.Data.BagItems.Contains(item) ? null : item;
            await role.Data.AddItem(id, showAddItemTip: false, triggerAutoEquip: false);
            return role.Data.BagItems.Find(candidate => ValennaKit.IsItem(candidate, id));
        }

        private static async Task EquipWeapon(BattleRole role, int id, int preferredSlot, bool entering)
        {
            var item = await FindOrGive(role, id, entering);
            if (item == null) return;
            List<MOD_Dynamic_Item> weapons = role.Data.Weapons;
            if (weapons.Contains(item))
            {
#if DEP_CURRENT
                await ValennaKit.RefreshEquippedBonuses(role.Data, item);
#endif
                return;
            }
#if DEP_CURRENT
            // 新版空手可能是 Id 为零的占位物。只补空位，不替换玩家自己的武器。
            if (weapons.Any(weapon => weapon?.IsNeedBoth == true)) return;
            int slot = weapons.FindIndex(ValennaKit.EmptySlot);
            if (slot < 0) slot = weapons.Count;
#else
            // 两把专属武器都要有位置。若两把已经换手，只替换其中的非套装武器。
            int slot = weapons.FindIndex(weapon => weapon == null);
            if (slot < 0) slot = weapons.Count < 2 ? weapons.Count : preferredSlot;
            if (slot < weapons.Count && IsKitWeapon(weapons[slot]))
                slot = weapons.FindIndex(weapon => !IsKitWeapon(weapon));
#endif
            if (slot >= 0 && slot < 2)
                await item.EquipWeapon(role, slot, false);
        }

        private static bool IsKitWeapon(MOD_Dynamic_Item item) =>
            ValennaKit.IsItem(item, SwordId) || ValennaKit.IsItem(item, CutlassId);

        private static async Task EquipAccessory(BattleRole role, int id, bool entering)
        {
            var item = await FindOrGive(role, id, entering);
            if (item == null) return;
            if (role.Data.Equips.Contains(item))
            {
#if DEP_CURRENT
                await ValennaKit.RefreshEquippedBonuses(role.Data, item);
#endif
                return;
            }
            var ordinary = role.Data.Equips.Where(gear => gear?.Config?.Equip != null && gear.EquipType == EEquipType.None).ToList();
#if DEP_CURRENT
            if (ordinary.Count >= 4) return;
#else
            if (ordinary.Count >= 4)
            {
                var other = ordinary.FirstOrDefault(gear => !gear.Config.IsCantDisboard &&
                    !ValennaKit.IsItem(gear, BadgeId) && !ValennaKit.IsItem(gear, TieId));
                if (other == null) return;
                await other.UnEquipItem(role);
            }
#endif
            await item.EquipItem(role, false);
        }

        [HarmonyPatch(typeof(HallWorld), nameof(HallWorld.FreshLibPartner))]
        private static class LibraryMigration
        {
            private static void Postfix(HallWorld __instance, ref Task __result) =>
                __result = RefreshAfter(__result, __instance);

            private static async Task RefreshAfter(Task original, HallWorld hall)
            {
                await original;
                var data = hall.HallData.PartnerData.LibraryPartners
                    .Find(entry => entry?.BaseData?.ConfigId == LucioShows.PartnerId)?.BaseData;
#if DEP_CURRENT
                if (data == null) return;
                data.ReloadConfigData();
                if (data.ConfigData is not PartnerData) return;
                ValennaRuntime.BindLibraryRole(data);
#else
                if (data?.GetConfig() is not PartnerData config) return;
                data.ConfigData = config;
                if (data.Role == null) data.Role = new BattleRole { Data = data };
#endif
                await RefreshTraits(data.Role, inLibrary: true);
            }
        }
    }
}
