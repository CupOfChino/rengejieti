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
                // 预览版的旧伙伴已保存意志 50。补回原始基数，再让教本按原生特质扣 10。
                if (data.Traits.All(item => item?.Id != ManualTrait) && data.Attribute?.AttrDict != null &&
                    data.Attribute.AttrDict.TryGetValue(EHeroAttribute.POW, out var will) && will._baseValue == 50)
                {
                    will.Assign(60);
                    await data.UpdateValueOnAttrChanged(EHeroAttribute.POW, showChangeTip: false);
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

        internal static async Task EnterModule(BattleRole role)
        {
            await RefreshTraits(role);
            if (!Has(role, DiscipleTrait) || role.IsDeath) return;
            var gate = GearGates.GetValue(role.Data, _ => new SemaphoreSlim(1));
            await gate.WaitAsync();
            try
            {
                await EquipWeapon(role, SwordId, 0);
                await EquipWeapon(role, CutlassId, 1);
                await EquipAccessory(role, BadgeId);
                await EquipAccessory(role, TieId);
                await LucioBooks.EnterModule(role);
                if (LucioShows.IsPartner(role)) await PartnerAttackHand.GiveDie(role);
            }
            finally { gate.Release(); }
        }

        private static async Task<MOD_Dynamic_Item> FindOrGive(BattleRole role, int id)
        {
            var item = role.GetCurrentAllItem().Find(candidate => ValennaKit.IsItem(candidate, id));
            if (item != null) return item;
            await role.Data.AddItem(id, showAddItemTip: false, triggerAutoEquip: false);
            return role.Data.BagItems.Find(candidate => ValennaKit.IsItem(candidate, id));
        }

        private static async Task EquipWeapon(BattleRole role, int id, int preferredSlot)
        {
            var item = await FindOrGive(role, id);
            if (item == null || role.Data.Weapons.Contains(item)) return;
            List<MOD_Dynamic_Item> weapons = role.Data.Weapons;
            // 两把专属武器都要有位置。若两把已经换手，只替换其中的非套装武器。
            int slot = weapons.FindIndex(weapon => weapon == null);
            if (slot < 0) slot = weapons.Count < 2 ? weapons.Count : preferredSlot;
            if (slot < weapons.Count && IsKitWeapon(weapons[slot]))
                slot = weapons.FindIndex(weapon => !IsKitWeapon(weapon));
            if (slot >= 0 && slot < 2)
                await item.EquipWeapon(role, slot, false);
        }

        private static bool IsKitWeapon(MOD_Dynamic_Item item) =>
            ValennaKit.IsItem(item, SwordId) || ValennaKit.IsItem(item, CutlassId);

        private static async Task EquipAccessory(BattleRole role, int id)
        {
            var item = await FindOrGive(role, id);
            if (item == null || role.Data.Equips.Contains(item)) return;
            var ordinary = role.Data.Equips.Where(gear => gear?.Config?.Equip != null && gear.EquipType == EEquipType.None).ToList();
            if (ordinary.Count >= 4)
            {
                var other = ordinary.FirstOrDefault(gear => !gear.Config.IsCantDisboard &&
                    !ValennaKit.IsItem(gear, BadgeId) && !ValennaKit.IsItem(gear, TieId));
                if (other == null) return;
                await other.UnEquipItem(role);
            }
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
                if (data?.GetConfig() is not PartnerData config) return;
                data.ConfigData = config;
                if (data.Role == null) data.Role = new BattleRole { Data = data };
                await RefreshTraits(data.Role, inLibrary: true);
            }
        }
    }
}
