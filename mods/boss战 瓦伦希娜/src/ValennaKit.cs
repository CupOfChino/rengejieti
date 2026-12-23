using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using Game;
using GamePlayEvent;
using HarmonyLib;
using MOD;

namespace ValennaBattle
{
    internal static partial class ValennaKit
    {
        private const string LegacyStats = "valenna_legacy_bases";
        private const string PartnerStatBonus = "valenna_partner_stat_bonus";
        private const string PartnerStrengthBonus = "valenna_partner_strength_bonus";
        private const int PreviousPartnerBaseStrength = 60;
        private static readonly int[] InitialTraits =
        {
            StrikeProfiles.TraitId, StrikeProfiles.PrescienceTraitId, StrikeProfiles.DisgraceTraitId,
            StrikeProfiles.VeteranTraitId, StrikeProfiles.DrinkerTraitId, StrikeProfiles.GoldenTicketTraitId,
            StrikeProfiles.HuntTraitId, StrikeProfiles.HeartTraitId, StrikeProfiles.AcceleratedFutureTraitId
        };
        private static readonly int[] InitialWeapons = { StrikeProfiles.GunbladeId, StrikeProfiles.CutlassId };
        private static readonly int[] PurgerKit =
        {
            ValennaBossEncounter.Gunblade, ValennaBossEncounter.Cutlass, ValennaBossEncounter.Cigars,
            ValennaBossEncounter.Vodka, ValennaBossEncounter.Hat
        };
        private static readonly HashSet<RoleData> Upgrading = new HashSet<RoleData>();
        private static readonly ConditionalWeakTable<ModuleRecordData, HashSet<RoleData>> ModuleStarts =
            new ConditionalWeakTable<ModuleRecordData, HashSet<RoleData>>();

        private static bool Has(BattleRole role, int trait) => role?.Data != null &&
            (role.GetTraitData(trait)?.Config != null || trait == ValennaBossEncounter.VictoryTraitId &&
                role.Data.Traits?.Exists(t => t?.Id == trait) == true);

        // 配了 UniqueKey 的物品在存档中的实例 Id 与表里的 ItemId 不同。
        internal static bool IsItem(MOD_Dynamic_Item item, int id) => item?.Config?.ItemId == id || item?.Id == id;
#if DEP_CURRENT
        // 大厅伙伴档不持有剧本背包。没有记录时三个装备属性会各自返回临时的空列表。
        internal static bool HasInventory(RoleData data)
        {
            if (string.IsNullOrEmpty(data?.Key)) return false;
            var inventory = CoreHelper.RoleItems;
            return inventory != null && inventory.TryGetValue(data.Key, out var items) &&
                   items?.BagItems != null && items.Weapons != null && items.Equips != null;
        }

        internal static bool EmptySlot(MOD_Dynamic_Item item) => item == null || item.Id == 0;
#endif

        private static MOD_Dynamic_Item FindItem(BattleRole role, int id) =>
            role.GetCurrentAllItem().Find(item => IsItem(item, id));

        internal static bool IsInitialTrait(int id) => InitialTraits.Contains(id);

        internal static async Task<MOD_Dynamic_Item> KeepOneEquipment(BattleRole role, int id)
        {
            RoleData data = role.Data;
            var matches = data.Weapons.Concat(data.Equips).Concat(data.BagItems)
                .Where(item => IsItem(item, id)).Distinct().ToArray();
            if (matches.Length == 0) return null;
            // 已穿戴的放在最前，保留它的运行状态及此次装备的来源。
            foreach (MOD_Dynamic_Item duplicate in matches.Skip(1))
                await data.RemoveItem(true, duplicate);
            return matches[0];
        }

        internal static bool HasStartingAmmo(BattleRole role) =>
            Has(role, StrikeProfiles.DisgraceTraitId) ||
            role?.Data?.Weapons?.Exists(IsGunblade) == true;

        internal static bool IsGunblade(MOD_Dynamic_Item item) =>
            IsItem(item, StrikeProfiles.GunbladeId) || IsItem(item, ValennaBossEncounter.Gunblade);

        internal static bool IsCutlass(MOD_Dynamic_Item item) =>
            IsItem(item, StrikeProfiles.CutlassId) || IsItem(item, ValennaBossEncounter.Cutlass);

        internal static bool IsCigar(MOD_Dynamic_Item item) =>
            IsItem(item, StrikeProfiles.CigarId) || IsItem(item, ValennaBossEncounter.Cigars);

        internal static async Task UpgradePartner(BattleRole role, bool equipStartingGear = false)
        {
            if (!ValennaPlugin.IsValennaPartner(role) || !StrikeSequence.CanHit(role) ||
                !Upgrading.Add(role.Data)) return;

            try
            {
                var data = role.Data;
#if DEP_CURRENT
                // 自建卡已用初始特质结算属性。旧伙伴的改名、基础数值迁移不能再套一次。
                if (ValennaPlugin.IsValennaInvestigator(data))
                {
                    if (equipStartingGear && HasInventory(data))
                    {
                        foreach (int id in InitialWeapons) await EquipInvestigatorItem(role, id, true);
                        await EquipInvestigatorItem(role, StrikeProfiles.HatId, false);
                    }
                    ValennaHeart.RefreshSpeed(data, role.GetTraitData(StrikeProfiles.HeartTraitId));
                    return;
                }
#endif
                bool changed = await RepairExistingTraits(data);
#if DEP_CURRENT
                bool inventory = HasInventory(data);
#else
                const bool inventory = true;
#endif
                bool missingGear = inventory && (InitialWeapons.Any(id => FindItem(role, id)?.IsLockedOnNpc != true) ||
                                   FindItem(role, StrikeProfiles.HatId) == null);
                if (!Has(role, StrikeProfiles.HuntTraitId))
                {
                    // 旧伙伴的基础面板已经计入这些数值，先还原特质加减值。
                    var offsets = new List<ChangeAttrData>
                    {
                        new ChangeAttrData(EHeroAttribute.CON, "10", true),
                        new ChangeAttrData(EHeroAttribute.POW, "-10", true),
                        new ChangeAttrData(EExploreSkill.Combat, "5", true),
                        new ChangeAttrData(EExploreSkill.LongRange, "5", true),
                        new ChangeAttrData(EExploreSkill.SleightOfHand, "10", true),
                        new ChangeAttrData(EExploreSkill.Stealth, "10", true),
                        new ChangeAttrData(EExploreSkill.Listen, "-5", true),
                        new ChangeAttrData(EExploreSkill.Scout, "-5", true)
                    };
                    await data.ChangeAttr(false, offsets, LegacyStats, playAnim: false, showChangeTip: false);
                    await data.ChangeAttr(true, offsets, LegacyStats, playAnim: false, showChangeTip: false);

                    var palermo = role.GetTraitData(StrikeProfiles.TraitId);
                    if (palermo?.Config != null)
                    {
                        var stealth = new ChangeAttrData(EExploreSkill.Stealth, "-10", true);
                        await data.ChangeAttr(false, stealth, palermo.SourceKey, playAnim: false, showChangeTip: false);
                        await data.ChangeAttr(true, stealth, palermo.SourceKey, playAnim: false, showChangeTip: false);
                    }
                }

                foreach (int trait in InitialTraits)
                {
                    if (trait != StrikeProfiles.HuntTraitId && trait != StrikeProfiles.HeartTraitId && !Has(role, trait))
                    {
                        await role.AddTrait(trait, showChangeInfo: false, isInitTrait: true);
                        changed = true;
                    }
                }
                if (RepairOrphanedDrinkers(data))
                {
#if DEP_CURRENT
                    await data.UpdateValueOnAttrChanged(EHeroAttribute.CON, showChangeTip: false, isDynamic: false);
#else
                    await data.UpdateValueOnAttrChanged(EHeroAttribute.CON, showChangeTip: false);
#endif
#if DEP_CURRENT
                    await data.UpdateValueOnAttrChanged(EHeroAttribute.STR, showChangeTip: false, isDynamic: false);
#else
                    await data.UpdateValueOnAttrChanged(EHeroAttribute.STR, showChangeTip: false);
#endif
                }
                await RefreshPartnerProfile(data);
                await ApplyPartnerStatBonus(data);
                if (inventory)
                {
                    bool equip = equipStartingGear || missingGear;
                    foreach (int weapon in InitialWeapons) await GiveStartingWeapon(role, weapon, equip);
                    await GiveStartingHat(role, equip);
                    RepairOrphanedHats(data);
                    if (missingGear || changed) await Restock(role);
                }
                if (!Has(role, StrikeProfiles.HuntTraitId))
                {
                    await role.AddTrait(StrikeProfiles.HuntTraitId, showChangeInfo: false, isInitTrait: true);
                    changed = true;
                }
                // 旧存档随特质更新补齐「心」，沿用常规库存。
                if (!Has(role, StrikeProfiles.HeartTraitId))
                {
                    await role.AddTrait(StrikeProfiles.HeartTraitId, showChangeInfo: false, isInitTrait: true);
                    changed = true;
                }
                ValennaHeart.RefreshSpeed(data, role.GetTraitData(StrikeProfiles.HeartTraitId));
                if (inventory && (changed || missingGear || equipStartingGear))
                {
                    int traits = data.Traits.Count(trait => trait != null && IsInitialTrait(trait.Id));
                    int armed = InitialWeapons.Count(id => data.Weapons.Exists(weapon => IsItem(weapon, id)));
                    bool wearingHat = data.Equips.Exists(item => IsItem(item, StrikeProfiles.HatId));
                    ValennaPlugin.Instance.Report($"瓦伦希娜伙伴资料：特质 {traits}/{InitialTraits.Length}，已装备初始武器 {armed}/{InitialWeapons.Length}，帽子已装备 {wearingHat}");
                }
            }
            finally { Upgrading.Remove(role.Data); }
        }

        private const string OldPartnerName = "瓦伦娜";
        private const string PartnerName = "瓦伦希娜";
        private static readonly string OldPartnerNameKey = new LocalizationKeyData
        {
            InputText = OldPartnerName
        }.TargetKey;

        private static readonly string PreviousNameKey = new LocalizationKeyData { InputText = PartnerName }.TargetKey;
        private static readonly LocalizationKeyData PartnerDisplayName =
            ValennaText.Key("PartnerData.885101.CharacterName", PartnerName);

        private static bool IsPartnerNameOwner(RoleData data) => ValennaHeart.IsPreset(data) ||
#if DEP_CURRENT
            data is PartnerRoleData partner && partner.ConfigId == ValennaPlugin.PartnerId;
#else
            data is PartnerRoleData partner && partner.PartnerId == ValennaPlugin.PartnerId;
#endif

        private static bool IsOldPartnerName(string value) =>
            value == OldPartnerName || value == OldPartnerNameKey || value == PartnerName || value == PreviousNameKey;

#if DEP_CURRENT
        // 仅回收列表里的重复卡片。伙伴库对象、解锁记录与已保存的成长全部保留。
        [HarmonyPatch(typeof(UIPartnerPanel), nameof(UIPartnerPanel.Fresh))]
        private static class LibraryCards
        {
            private static void Postfix(UIPartnerPanel __instance)
            {
                var cards = __instance.Elements;
                if (cards == null) return;
                var current = cards.Where(c => c?.Data?.BaseData?.ConfigId == ValennaPlugin.PartnerId)
                    .OrderByDescending(c => c.Data is PartnerLibraryData { Unlock: true })
                    .ThenByDescending(c => c.Text_RoleName?.text != OldPartnerName)
                    .ThenByDescending(c => c.Data.BaseData.Traits?.Count ?? 0).FirstOrDefault();
                if (current == null) return;
                for (int i = cards.Count - 1; i >= 0; --i)
                {
                    var card = cards[i];
                    if (card == current || card?.Data?.BaseData == null) continue;
                    var data = card.Data.BaseData;
                    bool legacy = card.Data is PartnerLibraryData &&
                        (card.Text_RoleName?.text == OldPartnerName || data.Name == OldPartnerName) &&
                        (data.ConfigData == null || data.Traits?.Exists(t => t?.Id == StrikeProfiles.TraitId) == true);
                    if (data.ConfigId != ValennaPlugin.PartnerId && !legacy) continue;
                    cards.RemoveAt(i);
                    card.Clear();
                    __instance.Pool_Role.Recycle(card.transform);
                }
                if (current.Text_RoleName?.text == OldPartnerName)
                    current.Text_RoleName.text = PartnerDisplayName.GetValue();
            }
        }
#endif

        // 伙伴库与入队后的角色卡都会读取这两个结果。旧 RoleData 会保留建档时的本地化键。
        [HarmonyPatch(typeof(RoleData), nameof(RoleData.Name), MethodType.Getter)]
        private static class PartnerNameDisplay
        {
            private static void Postfix(RoleData __instance, ref string __result)
            {
                if (IsPartnerNameOwner(__instance) && IsOldPartnerName(__result))
                    __result = PartnerDisplayName.GetValue();
            }
        }

        [HarmonyPatch(typeof(RoleData), nameof(RoleData.NameKeyData), MethodType.Getter)]
        private static class PartnerNameKeyDisplay
        {
            private static void Postfix(RoleData __instance, ref LocalizationKeyData __result)
            {
                if (IsPartnerNameOwner(__instance) && __result != null &&
                    (IsOldPartnerName(__result.InputText) || IsOldPartnerName(__result.TargetKey)))
                    __result = PartnerDisplayName;
            }
        }

        private static async Task RefreshPartnerProfile(RoleData data)
        {
            if (data.ConfigData == null || data.Attribute?.AttrDict == null || data.Hp == null ||
                !data.Attribute.AttrDict.TryGetValue(EHeroAttribute.CON, out DiceVariableData con)) return;
            int previousOffset = con._sources?.Where(source => source.Key == LegacyStats)
                .Sum(source => source.Value) ?? 0;
            int template = data.ConfigData.Constitution;
            // 最老的伙伴从最终面板建档，后来通过同源修正还原基础。保留其余来源和成长。
            if (con._baseValue != 60 && !(previousOffset == 10 && con._baseValue == 50)) return;
            int nextBase = template - previousOffset;
            if (con._baseValue >= nextBase) return;
            con.Assign(nextBase);
#if DEP_CURRENT
            await data.UpdateValueOnAttrChanged(EHeroAttribute.CON, showChangeTip: false, isDynamic: false);
#else
            await data.UpdateValueOnAttrChanged(EHeroAttribute.CON, showChangeTip: false);
#endif
        }

        private static async Task ApplyPartnerStatBonus(RoleData data)
        {
            var attributes = data.Attribute?.AttrDict;
            if (attributes == null) return;

            if (attributes.TryGetValue(EHeroAttribute.STR, out var strength) && MigratePartnerStrength(strength))
            {
                await data.ChangeAttr(true,
                    new ChangeAttrData(EHeroAttribute.STR, StrikeProfiles.PartnerStrengthIncrease.ToString(), true),
                    PartnerStrengthBonus, playAnim: false, showChangeTip: false);
            }
            if (attributes.TryGetValue(EHeroAttribute.POW, out var will) &&
                !will._sources.Exists(entry => entry.Key == PartnerStatBonus))
                await data.ChangeAttr(true,
                    new ChangeAttrData(EHeroAttribute.POW, StrikeProfiles.PartnerWillpowerIncrease.ToString(), true),
                    PartnerStatBonus, playAnim: false, showChangeTip: false);
        }

        private static bool MigratePartnerStrength(DiceVariableData strength)
        {
            if (strength._sources.Exists(entry => entry.Key == PartnerStrengthBonus)) return false;

            // 最旧的存档从 55 起算，额外 +5 来自旧迁移。后续旧模板把这 5 点写进了基础力量。
            bool hadLegacyOffset = HasTrackedValue(strength, LegacyStats, 5);
            bool hadPreviousBonus = HasTrackedValue(strength, PartnerStatBonus, StrikeProfiles.PartnerStrengthIncrease);
            if (!hadLegacyOffset && (hadPreviousBonus || strength._baseValue == PreviousPartnerBaseStrength))
                strength.Assign(Math.Max(strength._minValue,
                    strength._baseValue + StrikeProfiles.PartnerBaseStrength - PreviousPartnerBaseStrength));

            strength.Remove(LegacyStats);
            strength.Remove(PartnerStatBonus);
            return true;
        }

        private static HashSet<string> ActiveSourceKeys(RoleData data) =>
            data.Weapons.Concat(data.Equips).Select(item => item?.SourceKey)
                .Concat(data.Traits.Select(trait => trait?.SourceKey))
                .Concat(data.BuffList.Select(buff => buff?.SourceKey))
                .ToHashSet();

        private static bool HasTrackedValue(VariableData<int> stat, string key, int amount) =>
            stat._sources.Exists(entry => entry.Key == key && entry.Value == amount);

        private static void RepairOrphanedHats(RoleData data)
        {
            var active = ActiveSourceKeys(data);
            var persuade = data.GetVariableData(skill: EExploreSkill.Persuade);
            // 老伙伴留下过不同实例的穿戴记录。只有三项属性都与帽子吻合、且已无来源时才撤销。
            var stale = data.Hp._maxSources.Where(entry => entry.Value == 4 && !active.Contains(entry.Key) &&
                HasTrackedValue(data.Armor, entry.Key, 1) && HasTrackedValue(persuade, entry.Key, 5))
                .Select(entry => entry.Key).Distinct().ToArray();
            foreach (string key in stale)
            {
                data.Hp.RemoveMax(key);
                data.Armor.Remove(key);
                persuade.Remove(key);
            }
        }

        private static bool RepairOrphanedDrinkers(RoleData data)
        {
            var active = ActiveSourceKeys(data);
            var con = data.GetVariableData(EHeroAttribute.CON);
            var affected = new[] {
                (Stat: data.GetVariableData(EHeroAttribute.STR), Value: -5),
                (Stat: data.GetVariableData(skill: EExploreSkill.Combat), Value: -5),
                (Stat: data.GetVariableData(skill: EExploreSkill.LongRange), Value: -5),
                (Stat: data.GetVariableData(skill: EExploreSkill.SleightOfHand), Value: -10)
            };
            var stale = con._sources.Where(entry => entry.Value == -10 && !active.Contains(entry.Key) &&
                affected.All(stat => HasTrackedValue(stat.Stat, entry.Key, stat.Value)))
                .Select(entry => entry.Key).Distinct().ToArray();
            foreach (string key in stale)
            {
                con.Remove(key);
                foreach (var stat in affected) stat.Stat.Remove(key);
            }
            return stale.Length > 0;
        }

        private static async Task<bool> RepairExistingTraits(RoleData data)
        {
            bool changed = false;
            foreach (int id in InitialTraits)
            {
                int first = data.Traits.FindIndex(trait => trait?.Id == id);
                if (first < 0) continue;
                MOD_Dynamic_Trait keeper = data.Traits[first];
#if DEP_CURRENT
                if (keeper.Config == null) await keeper.Reload(data.Key);
#else
                if (keeper.Config == null) await keeper.Reload(data);
#endif
                for (int index = data.Traits.Count - 1; index > first; index--)
                {
                    MOD_Dynamic_Trait duplicate = data.Traits[index];
                    if (duplicate?.Id != id) continue;
                    if (!ReferenceEquals(duplicate, keeper))
                    {
                        // 同源副本共用一条属性记录，独立来源则用游戏原有撤销流程。
#if DEP_CURRENT
                        if (duplicate.SourceKey != keeper.SourceKey && !string.IsNullOrEmpty(duplicate.SourceKey))
                        {
                            duplicate.TargetRoleKey = data.Key;
                            if (BattleHelper.IsInHall) duplicate.HallRoleData = data;
                            await duplicate.OnRemoveTrait(isUninstallRole: false);
                        }
#else
                        if (duplicate.SourceKey == keeper.SourceKey || string.IsNullOrEmpty(duplicate.SourceKey))
                            duplicate.ClearAllListener();
                        else
                        {
                            duplicate.Role = data;
                            duplicate.Config = keeper.Config;
                            await duplicate.OnRemoveTrait();
                        }
#endif
                    }
                    data.Traits.RemoveAt(index);
                    if (id != StrikeProfiles.HeartTraitId) changed = true;
                }
            }
            return changed;
        }

#if DEP_CURRENT
        // 满槽时从武器首位、饰品末位找可替换的实例，不顶掉已穿上的同套装备。
        private static int ReplacementSlot(List<MOD_Dynamic_Item> slots, bool weapon, int[] keep)
        {
            bool Replaceable(MOD_Dynamic_Item item) =>
                (weapon || !item.IsLockedOnNpc) && keep?.Any(id => IsItem(item, id)) != true;
            return weapon ? slots.FindIndex(Replaceable) : slots.FindLastIndex(Replaceable);
        }

        // 玩家背包允许有自己的同名道具。优先用已装备实例，空槽不足时先卸到背包，穿戴失败则回穿。
        internal static async Task EquipInvestigatorItem(BattleRole role, int id, bool weapon, int[] keep = null)
        {
            var data = role.Data;
            bool Match(MOD_Dynamic_Item item) => IsItem(item, id);
            List<MOD_Dynamic_Item> Slots() => weapon ? data.Weapons : data.Equips;
            var item = Slots().Find(Match);
            if (item != null)
            {
                await RefreshEquippedBonuses(data, item);
                return;
            }
            item = data.BagItems.Find(Match);
            if (item == null)
            {
                var factory = Singleton<ResManager>.Instance.ItemFactory;
                var template = factory.UGC?.Find(i => i?.ItemId == id) ?? factory.Find(id);
                if (template == null) return;
                var instance = factory.GetData(template);
                if (instance == null) return;
                await data.AddItem(instance, showAddItemTip: false, triggerAutoEquip: false);
                item = data.BagItems.Find(Match);
                if (item == null) return;
            }
            int slot = 0;
            MOD_Dynamic_Item old = null;
            if (weapon)
            {
                slot = data.Weapons.FindIndex(i => i?.IsNeedBoth == true);
                if (slot < 0) slot = data.Weapons.FindIndex(EmptySlot);
                if (slot < 0) slot = data.Weapons.Count;
                if (slot >= 2) slot = ReplacementSlot(data.Weapons, true, keep ?? InitialWeapons);
                if (slot < 0 || slot >= 2) return;
                old = data.Weapons.ElementAtOrDefault(slot);
            }
            else if (item.EquipType != EEquipType.None)
                old = data.Equips.Find(i => !EmptySlot(i) && i.EquipType == item.EquipType);
            else
            {
                var accessories = data.Equips.Where(i => i?.Config?.Equip != null && i.EquipType == EEquipType.None).ToList();
                if (accessories.Count >= 4)
                {
                    int index = ReplacementSlot(accessories, false, keep);
                    if (index < 0) return;
                    old = accessories[index];
                }
            }
            try
            {
                if (!EmptySlot(old))
                {
                    if (weapon) await old.UnEquipWeapon(role, true);
                    else await old.UnEquipItem(role, true);
                }
                if (!EmptySlot(old) && Slots().Contains(old)) return;
                if (weapon) await item.EquipWeapon(role, slot, false);
                else await item.EquipItem(role, false);
            }
            finally
            {
                if (!Slots().Exists(Match) && !EmptySlot(old) && data.BagItems.Contains(old))
                {
                    if (weapon) await old.EquipWeapon(role, slot, false);
                    else await old.EquipItem(role, false);
                }
            }
        }
#endif

        private static async Task GiveStartingWeapon(BattleRole role, int id, bool equip)
        {
            RoleData data = role.Data;
            MOD_Dynamic_Item item = await KeepOneEquipment(role, id);
            if (item == null)
            {
                await data.AddItem(id, showAddItemTip: false, triggerAutoEquip: false);
                item = data.BagItems.Find(candidate => IsItem(candidate, id));
            }
            if (item == null) return;
            item.IsLockedOnNpc = true;
            if (data.Weapons.Contains(item))
            {
                await RefreshEquippedBonuses(data, item);
                return;
            }
            if (!equip || data.Weapons.Any(weapon => weapon?.IsNeedBoth == true)) return;
#if DEP_CURRENT
            int slot = data.Weapons.FindIndex(EmptySlot);
#else
            int slot = data.Weapons.FindIndex(weapon => weapon == null);
#endif
            if (slot < 0) slot = data.Weapons.Count;
            if (slot >= 2) return;
            await item.EquipWeapon(role, slot, false);
        }

        private static async Task GiveStartingHat(BattleRole role, bool equip)
        {
            RoleData data = role.Data;
            int id = StrikeProfiles.HatId;
            MOD_Dynamic_Item item = await KeepOneEquipment(role, id);
            if (item == null)
            {
                await data.AddItem(id, showAddItemTip: false, triggerAutoEquip: false);
                item = FindItem(role, id);
            }
            if (item == null) return;
            item.IsLockedOnNpc = true;
            if (data.Equips.Contains(item))
                await RefreshEquippedBonuses(data, item);
            else if (equip &&
                data.Equips.Count(gear => gear?.Config?.Equip != null && gear.EquipType == EEquipType.None) < 4)
                await item.EquipItem(role, false);
        }

        private static bool IsHat(MOD_Dynamic_Item item) =>
            IsItem(item, StrikeProfiles.HatId) || IsItem(item, ValennaBossEncounter.Hat);

#if !DEP_CURRENT
        private static async Task RefreshEquippedBonuses(RoleData data, MOD_Dynamic_Item item)
        {
            var config = item?.Config?.EquipmentConfigData;
            if (config == null || data.Role == null || string.IsNullOrEmpty(item.SourceKey)) return;

            // 原版读档只恢复当前装备和已有来源。缺少的装备属性沿用原版穿戴来源补发。
            foreach (var bonus in config.Arrts)
            {
                var value = data.GetVariableData(bonus.RoleAttr.Type, bonus.RoleSkill.Type, bonus.RoleExAttr.Type);
                if (value != null && !value._sources.Exists(entry => entry.Key == item.SourceKey))
                    await data.ChangeAttr(true, bonus, item.SourceKey, playAnim: false, showChangeTip: false);
            }
            if (!IsHat(item) || data.Hp._maxSources.Exists(entry => entry.Key == item.SourceKey)) return;
            var equip = config.InfoDatas.Find(trigger => trigger.TriggerType == EUseTriggerType.Equipe);
            var maxHp = equip?.BaseOptions.OfType<Item_AddAttrMaxValueOption>().FirstOrDefault(option =>
                !option.IsRemove && option.ExtraAttr == ERoleExtraAttribute.CurrentHp);
#else
        internal static async Task RefreshEquippedBonuses(RoleData data, MOD_Dynamic_Item item)
        {
            var config = item?.Config?.EquipmentConfigData;
            if (config == null || data?.Role == null || string.IsNullOrEmpty(item.SourceKey)) return;

            // #88 的 OnConfigReady 把有效单项转入列表并清空原字段。按来源核对后，每条配置只补一次。
            bool Missing(EHeroAttribute attr = EHeroAttribute.None, EExploreSkill skill = EExploreSkill.None,
                ERoleExtraAttribute extra = ERoleExtraAttribute.None)
            {
                if (attr == EHeroAttribute.None && skill == EExploreSkill.None && extra == ERoleExtraAttribute.None)
                    return false;
                var value = data.GetVariableData(attr, skill, extra);
                return value != null && value._sources?.Exists(entry => entry?.Key == item.SourceKey) != true;
            }
            if (config.Arrts != null)
            {
                foreach (var bonus in config.Arrts)
                {
                    if (bonus == null) continue;
                    bool missing = Missing(bonus.RoleAttr?.Type ?? EHeroAttribute.None,
                        bonus.RoleSkill?.Type ?? EExploreSkill.None, bonus.RoleExAttr?.Type ?? ERoleExtraAttribute.None);
                    missing |= bonus.RoleAttrs?.Exists(a => a != null && Missing(attr: a.Type)) == true ||
                               bonus.RoleSkills?.Exists(s => s != null && Missing(skill: s.Type)) == true ||
                               bonus.RoleExAttrs?.Exists(e => e != null && Missing(extra: e.Type)) == true;
                    if (missing)
                        await data.ChangeAttr(true, bonus, item.SourceKey, playAnim: false, showChangeTip: false);
                }
            }
            if (!IsHat(item) || data.Hp == null ||
                data.Hp._maxSources?.Exists(entry => entry?.Key == item.SourceKey) == true) return;
            var equip = config.InfoDatas?.Find(trigger => trigger?.TriggerType == EUseTriggerType.Equipe);
            var maxHp = equip?.BaseOptions?.OfType<Item_AddAttrMaxValueOption>().FirstOrDefault(option =>
                !option.IsRemove && option.ExtraAttr == ERoleExtraAttribute.CurrentHp);
#endif
            if (maxHp != null) await maxHp.Run(item, data.Role, data.Role);
        }

        [HarmonyPatch(typeof(RoleData), nameof(RoleData.FreshData))]
        private static class RestoreOldEquippedBonuses
        {
            private static void Postfix(RoleData __instance, bool __0, ref Task __result)
            {
                if (__0) __result = AfterReload(__result, __instance);
            }

            private static async Task AfterReload(Task original, RoleData data)
            {
                await original;
#if DEP_CURRENT
                if (!HasInventory(data)) return;
#endif
                foreach (var item in data.Weapons.Where(item => IsGunblade(item) || IsCutlass(item)).ToArray())
                    await RefreshEquippedBonuses(data, item);
                foreach (var item in data.Equips.Where(IsHat).ToArray())
                    await RefreshEquippedBonuses(data, item);
            }
        }

        [HarmonyPatch(typeof(HallWorld), nameof(HallWorld.FreshLibPartner))]
        private static class RestoreLibraryPartner
        {
            private static void Postfix(HallWorld __instance, ref Task __result) =>
                __result = RestoreAfterRefresh(__result, __instance);

            private static async Task RestoreAfterRefresh(Task original, HallWorld hall)
            {
                await original;
                var data = hall.HallData.PartnerData.LibraryPartners
                    .Find(entry => entry?.BaseData?.ConfigId == ValennaPlugin.PartnerId)?.BaseData;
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
                try { await UpgradePartner(data.Role, equipStartingGear: true); }
                catch (Exception error) { ValennaPlugin.Instance.Report(error); }
            }
        }

#if DEP_CURRENT
        // 背包晚于角色建好时，留给进世界/首次开战补发。每件写入成功才记账。
        private static readonly ConditionalWeakTable<RoleData, System.Threading.SemaphoreSlim> KitGates = new();
        internal static async Task EnsurePurgerKit(BattleRole role, Task prior = null)
        {
            if (prior != null) await prior;
            if (!Has(role, ValennaBossEncounter.VictoryTraitId) || role.IsDeath || !HasInventory(role.Data)) return;
            var record = BattleHelper.Record;
            if (record?.ModuleInfo == null) return;
            var gate = KitGates.GetValue(role.Data, _ => new System.Threading.SemaphoreSlim(1));
            await gate.WaitAsync();
            try
            {
                var flags = new ValennaRuntime.Flags(record);
                string owner = string.IsNullOrEmpty(role.Data.RoleLibraryKey) ? role.Data.Key : role.Data.RoleLibraryKey;
                foreach (int id in PurgerKit)
                {
                    if (record != BattleHelper.Record || !HasInventory(role.Data)) return;
                    string key = $"valenna.purger/{owner}/{id}";
                    if (flags.ContainsKey(key)) continue;
                    if (FindItem(role, id) == null)
                        await role.Data.AddItem(id, triggerAutoEquip: false);
                    if (FindItem(role, id) != null) flags[key] = "1";
                    else ValennaPlugin.Instance.Warn($"家族肃清者套装未写入背包 {id}");
                }
            }
            catch (Exception e) { ValennaPlugin.Instance.Report(e); }
            finally { gate.Release(); }
        }
#endif

        internal static async Task EnterModule(BattleRole role)
        {
#if DEP_CURRENT
            if (!HasInventory(role?.Data)) return;
#endif
            await UpgradePartner(role, equipStartingGear: true);
            bool isPurger = Has(role, ValennaBossEncounter.VictoryTraitId);
            bool hasFamilySupplies = Has(role, StrikeProfiles.DisgraceTraitId);
            if ((!isPurger && !hasFamilySupplies) || role.IsDeath) return;

            ModuleRecordData record = BattleHelper.Record;
            bool firstEntry = record != null && ModuleStarts.GetOrCreateValue(record).Add(role.Data);
            // 原生事件和调查员建卡包的入本兜底会先后到达同一份记录。
            if (record != null && !firstEntry && ValennaPlugin.IsValennaInvestigator(role.Data)) return;
#if DEP_CURRENT
            if (isPurger) await EnsurePurgerKit(role);
#else
            if (firstEntry && isPurger)
            {
                foreach (int item in PurgerKit)
                    await role.Data.AddItem(item, triggerAutoEquip: false);
                ValennaPlugin.Instance.Report($"家族肃清者套装发放到 {role.Data.Name} 的背包");
            }
#endif
            if (!hasFamilySupplies) return;
            if (ValennaPlugin.IsValennaPartner(role)) await PartnerAttackHand.GiveDie(role);
            if (firstEntry)
                await role.Data.ChangeAttr(true, new ChangeAttrData(ERoleExtraAttribute.Gold, "1000"),
                    playAnim: false, showChangeTip: false);
            await Restock(role);
            await ValennaBattleStatus.StartAmmo(role);
        }

        internal static async Task FinishModule(BattleRole role)
        {
            if (!Has(role, StrikeProfiles.DisgraceTraitId) || role.IsDeath) return;
            await Restock(role);
            await ValennaBattleStatus.StartAmmo(role);
        }

        private static async Task Restock(BattleRole role)
        {
            await Fill(role, StrikeProfiles.CigarId, 3);
            await Fill(role, StrikeProfiles.VodkaId, 1);
        }

        private static async Task Fill(BattleRole role, int id, int count)
        {
            MOD_Dynamic_Item item = FindItem(role, id);
            if (item == null)
            {
                await role.Data.AddItem(id, showAddItemTip: false);
                item = FindItem(role, id);
            }
            if (item != null && item.GetCharge(role.Data) < count) await item.SetCharge(role, count);
        }
    }
}
