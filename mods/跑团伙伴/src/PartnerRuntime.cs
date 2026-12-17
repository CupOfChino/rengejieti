using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using BepInEx;
using Game;
using Game.SkillData;
using GamePlayEvent;
using HarmonyLib;
using MOD;

namespace TableCompanions
{
#if DEP_CURRENT
    [BepInDependency("ttrpg.bus-combat", "0.3.2")]
#endif
    [BepInPlugin("ttrpg.table-companions", "跑团伙伴", "0.7.2")]
    public sealed class PartnerRuntime : BaseUnityPlugin
    {
        internal static PartnerRuntime Instance;

        private void Awake()
        {
            Instance = this;
            var harmony = new Harmony("ttrpg.table-companions");
            var patches = AccessTools.GetTypesFromAssembly(typeof(PartnerRuntime).Assembly)
                .Where(type => type.IsDefined(typeof(HarmonyPatch), false)).ToArray();
            int installed = 0;
            foreach (var patch in patches)
            {
                try
                {
                    harmony.CreateClassProcessor(patch).Patch();
                    installed++;
                }
                catch (Exception error)
                {
                    Logger.LogError($"跑团伙伴挂钩 {patch.Name} 安装失败：{error}");
                }
            }
            Logger.LogInfo($"跑团伙伴已载入，已安装 {installed}/{patches.Length} 组挂钩");
        }

        internal void Report(Exception error) => Logger.LogError(error);

        private void LateUpdate()
        {
            CocoPrayer.Tick();
            try { CompanionSpellVfx.Tick(); }
            catch (Exception error)
            {
                Report(error);
                CompanionSpellVfx.Clear();
            }
        }

        private void OnDestroy() => CompanionSpellVfx.Dispose();
    }

    internal static class CardRules
    {
        internal const int Dorothy = 884101, Coco = 884102, Lily = 884103, Xiaotang = 884104;
        internal const int Ring = 884111, Staff = 884112, Bible = 884116;
        internal const int Shield = 884132, Blessing = 884135, Light = 884136, LightFocus = 884137;
        internal const int LightCooldown = 884138, WallFocus = 884139, Wall = 884140, WallCooldown = 884141;
        internal const int ShieldCapacity = 8, WallCapacity = 30;

        internal sealed class State
        {
            public State() { }
            internal int Charge;
            internal int RingBattle;
            internal int RingModule;
            internal bool BibleSpent;
            internal GameWorld World;
        }

        internal sealed class Pool
        {
            internal int Remaining;
            internal Pool(int amount) => Remaining = amount;
        }

        internal static readonly ConditionalWeakTable<RoleData, State> Roles = new ConditionalWeakTable<RoleData, State>();
        internal static readonly ConditionalWeakTable<BuffData, Pool> Shields = new ConditionalWeakTable<BuffData, Pool>();

        internal static int PartnerId(BattleRole role) => role?.Data?.ConfigId ?? 0;
        internal static bool IsRosterPartner(int id) => id >= Dorothy && id <= DoctorAndYeliu.Yeliu;
        internal static bool Familiar(BattleRole role, int trait) => role?.GetTraitData(trait)?.CurrentState == ETraitState.Wake;
        internal static bool Equipped(RoleData data, int id) =>
            data != null && ((data.Equips?.Any(item => item?.Id == id) ?? false) || (data.Weapons?.Any(item => item?.Id == id) ?? false));

        internal static Task Change(BattleRole role, ERoleExtraAttribute attribute, int amount) =>
            role.Data.ChangeAttr(true, new ChangeAttrData(attribute, amount.ToString()));

        internal static async Task Give(BattleRole role, int id)
        {
#if DEP_CURRENT
            if (role?.Data != null && !role.IsDeath)
                await role.AddBuff(role, id);
#else
            var buff = Singleton<ResManager>.Instance.BuffFactory.GetData(id);
            if (buff != null && role != null && !role.IsDeath)
                await role.AddBuff(role, buff);
#endif
        }

        internal static async Task MagicDamage(BattleRole source, BattleRole target, int points)
        {
            if (target?.Data == null || target.IsDeath || points <= 0) return;
            var damage = new DamageData { DamageType = EDamageType.Magic, Value = points.ToString() };
            var extra = new DamageAdditionalData { SourceType = EDamageSourceType.Other };
#if DEP_CURRENT
            int final = await BattleHelper.CalculationDamage(damage, source, target, extra);
#else
            int final = BattleHelper.CalculationDamage(damage, source, target, extra);
#endif
            if (final > 0)
                await target.SetDamage((uint)final, true, true, new RoleHitData(damage, extra, final, 0, false)
                { Attacker = source, Target = target });
        }

        internal static async Task EndChannel(BattleRole caster, int focus)
        {
            if (focus == 0 || !BattleHelper.IsInBattle) return;
            int affected = focus == LightFocus ? Light : Wall;
            if (caster.GetBuff(focus) != null) await caster.RemoveBuff(focus);
            if (focus == LightFocus)
            {
                foreach (var target in BattleHelper.FightContent.CurWaveEnemies.ToArray())
                    if (target.GetBuff(affected) != null) await target.RemoveBuff(affected);
            }
            else
            {
                foreach (var target in BattleHelper.FightContent.Allies.ToArray())
                    if (target.GetBuff(affected) != null) await target.RemoveBuff(affected);
            }
            await Give(caster, focus == LightFocus ? LightCooldown : WallCooldown);
        }

        internal static int Focus(BattleRole role) =>
            role.GetBuff(LightFocus) != null ? LightFocus : role.GetBuff(WallFocus) != null ? WallFocus : 0;

        internal static BattleRole FindTeammate(BattleRole role, int partnerId)
        {
            if (role == null || !BattleHelper.IsInBattle || BattleHelper.FightContent == null) return null;
            return BattleHelper.FightContent.Allies.Cast<BattleRole>().Concat(BattleHelper.FightContent.CurWaveEnemies)
                .FirstOrDefault(candidate => candidate != null && candidate != role && !candidate.IsDeath &&
                    candidate.IsAlly == role.IsAlly && PartnerId(candidate) == partnerId);
        }
    }

    [HarmonyPatch(typeof(HallWorld), nameof(HallWorld.FreshLibPartner))]
    internal static class ExistingPartners
    {
        private static void Postfix(HallWorld __instance, ref Task __result) => __result = Refresh(__result, __instance);

        private static async Task Refresh(Task original, HallWorld hall)
        {
            await original;
            foreach (var entry in hall.HallData.PartnerData.LibraryPartners)
            {
                var data = entry.BaseData as PartnerRoleData;
#if DEP_CURRENT
                if (data == null || !CardRules.IsRosterPartner(data.ConfigId)) continue;
#else
                if (data == null || !CardRules.IsRosterPartner(data.PartnerId)) continue;
#endif
                try { await FillMissing(data); }
                catch (Exception error) { PartnerRuntime.Instance.Report(error); }
            }
        }

        private static async Task FillMissing(PartnerRoleData data)
        {
#if DEP_CURRENT
            data.ReloadConfigData();
            if (data.ConfigData == null) return;
            // 与 PartnerLibraryData.Init 相同，补齐幕间缓存，不注册战斗监听或发送角色。
            if (data.Role == null)
            {
                var role = new BattleRole();
                await role.Install(data, addListener: false, sendToServer: false);
                data.SetCacheRole(role);
            }
#else
            data.ConfigData = data.GetConfig();
            if (data.ConfigData == null) return;
            if (data.Role == null) data.Role = new BattleRole { Data = data };
#endif
            foreach (var value in data.ConfigData.SkillSets)
            {
                if (data.RoleSkills.Any(skill => skill.SkillType == value.Id)) continue;
                var skill = new RoleSkill { SkillType = value.Id };
                skill.SkillValue.Assign(value.Value, 1, 90);
                int next = data.RoleSkills.FindIndex(current => (int)current.SkillType > (int)value.Id);
                if (next < 0) data.RoleSkills.Add(skill);
                else data.RoleSkills.Insert(next, skill);
            }
#if DEP_CURRENT
            await data.InstallConfigTraitInHall();
#else
            await data.InstallConfigTrait();
#endif
#if !DEP_CURRENT
            foreach (int id in data.ConfigData.ItemEquipmentBindList.Ids)
            {
                if (CardRules.Equipped(data, id)) continue;
                var item = data.BagItems.FirstOrDefault(candidate => candidate?.Id == id) ??
                    Singleton<ResManager>.Instance.ItemFactory.GetData(id);
                if (item == null) continue;
                item.IsLockedOnNpc = true;
                await item.EquipItem(data.Role, false);
            }
            if (data.PartnerId == CardRules.Coco && !data.BagItems.Any(item => item?.Id == 884117))
                await data.AddItem(884117, null, false, false, false, false);
            await RestoreFocusSpells(data);
#endif
#if DEP_CURRENT
            if (data.ConfigId == CardRules.Dorothy && !data.MagicSkills.Any(skill => skill.Config?.Id == 884128))
#else
            if (data.PartnerId == CardRules.Dorothy && !data.MagicSkills.Any(skill => skill.Config?.Id == 884128))
#endif
                await data.Role.AddMagicSkill(884128, "TableCompanions_Soothe");
        }

#if DEP_CURRENT
        // 正式版的装备数据归剧本所有。只在其实际背包可用后补配置绑定的装备和法术。
        internal static async Task RestoreGear(BattleRole role, PartnerData config, bool entering)
        {
            var data = role?.Data;
            if (config == null || string.IsNullOrEmpty(data?.Key) || role.IsDeath) return;
            var inventory = CoreHelper.RoleItems;
            if (inventory == null || !inventory.TryGetValue(data.Key, out var items) ||
                items?.BagItems == null || items.Weapons == null || items.Equips == null) return;

            async Task EquipMissing(int id, bool weapon)
            {
                if (CardRules.Equipped(data, id)) return;
                var item = items.BagItems.Find(candidate => candidate?.Id == id);
                if (item == null)
                {
                    await data.AddItem(id, showAddItemTip: false, triggerAutoEquip: false);
                    item = items.BagItems.Find(candidate => candidate?.Id == id);
                }
                if (item?.Config == null) return;
                item.IsLockedOnNpc = true;
                if (weapon)
                {
                    var weapons = items.Weapons;
                    if (weapons.Any(w => w?.IsNeedBoth == true) ||
                        item.IsNeedBoth && weapons.Any(w => w != null && w.Id != 0)) return;
                    int slot = weapons.FindIndex(w => w == null || w.Id == 0);
                    if (slot < 0) slot = weapons.Count;
                    if (slot < 2) await item.EquipWeapon(role, slot, false);
                }
                else
                {
                    var slot = item.EquipType;
                    if (slot != EEquipType.None && items.Equips.Any(e => e != null && e.Id != 0 && e.EquipType == slot)) return;
                    if (slot == EEquipType.None && items.Equips.Count(e => e?.Config?.Equip != null && e.EquipType == slot) >= 4) return;
                    await item.EquipItem(role, false);
                }
            }

            if (config.ItemEquipmentBindList?.Ids != null)
                foreach (int id in config.ItemEquipmentBindList.Ids) await EquipMissing(id, false);
            if (config.ItemWeaponBindList?.Ids != null)
                foreach (int id in config.ItemWeaponBindList.Ids) await EquipMissing(id, true);
            if (entering && data.ConfigId == CardRules.Coco && !items.BagItems.Any(item => item?.Id == 884117))
                await data.AddItem(884117, null, false, false, false, false);
            await RestoreFocusSpells(data);
        }

        [HarmonyPatch(typeof(GameNetRoleTrigger), nameof(GameNetRoleTrigger.EnterModule))]
        private static class EnterModuleGear
        {
            private static void Postfix(BattleRole __0, ref Task __result)
            {
                if (CardRules.IsRosterPartner(CardRules.PartnerId(__0))) __result = After(__result, __0);
            }

            private static async Task After(Task prior, BattleRole role)
            {
                await prior;
                var config = Singleton<ResManager>.Instance.PartnerFactory.Find(CardRules.PartnerId(role));
                try { await RestoreGear(role, config, entering: true); }
                catch (Exception error) { PartnerRuntime.Instance.Report(error); }
            }
        }
#endif

        private static async Task RestoreFocusSpells(RoleData data)
        {
            var focus = data.Equips.Concat(data.Weapons).FirstOrDefault(item => item?.Id == CardRules.Ring || item?.Id == CardRules.Staff);
            if (focus != null)
            {
                int[] spells = focus.Id == CardRules.Ring ? new[] {884123, 884124, 884125} : new[] {884126, 884127};
                foreach (int id in spells)
                    if (!data.MagicSkills.Any(skill => skill.Config?.Id == id)) await data.Role.AddMagicSkill(id, focus.SourceKey);
            }
        }
    }

    [HarmonyPatch(typeof(GameWorld), nameof(GameWorld.Install))]
    internal static class RestoreTraitsInModule
    {
        private static void Postfix(ref Task __result) => __result = Restore(__result);

        private static async Task Restore(Task original)
        {
            await original;
            try
            {
                foreach (var role in BattleHelper.GetAllTeamRoleList(containsHero: true).Distinct())
                {
                    int id = CardRules.PartnerId(role);
                    if (!CardRules.IsRosterPartner(id)) continue;
                    var config = Singleton<ResManager>.Instance.PartnerFactory.Find(id);
#if DEP_CURRENT
                    try { await ExistingPartners.RestoreGear(role, config, entering: false); }
                    catch (Exception error) { PartnerRuntime.Instance.Report(error); }
#endif
                    if (config?.Specialist?.Ids == null) continue;
                    foreach (int trait in config.Specialist.Ids)
                        if (role.GetTraitData(trait) == null) await role.AddTrait(trait, showChangeInfo: false);
                }
            }
            catch (Exception error) { PartnerRuntime.Instance.Report(error); }
        }
    }

#if DEP_CURRENT
    [HarmonyPatch(typeof(GameHelper), nameof(GameHelper.StartGame), typeof(string), typeof(bool), typeof(Action<GameWorldCreateInfo>))]
#else
    [HarmonyPatch(typeof(GameHelper), nameof(GameHelper.StartGame), typeof(string))]
#endif
    internal static class DorothyEntersModule
    {
        private static void Postfix(ref Task __result) => __result = Recover(__result);

        private static async Task Recover(Task original)
        {
            await original;
            try
            {
                foreach (var role in BattleHelper.GetAllTeamRoleList(containsHero: true).Distinct())
                {
                    await DetectivePair.RefillDevices(role);
                    DoctorAndYeliu.Refill(role);
                    if (!CardRules.Familiar(role, 884154) || role.IsDeath) continue;
                    int recovery = BattleHelper.RandomRange(1, 7) + BattleHelper.RandomRange(1, 7);
                    if (recovery > 0) await CardRules.Change(role, ERoleExtraAttribute.CurrentSan, recovery);
                }
            }
            catch (Exception error) { PartnerRuntime.Instance.Report(error); }
        }
    }

    [HarmonyPatch(typeof(RoleData), nameof(RoleData.ProfessionName), MethodType.Getter)]
    internal static class PartnerProfessionName
    {
        private static readonly Dictionary<int, LocalizationKeyData> Names = new Dictionary<int, LocalizationKeyData>
        {
            [CardRules.Dorothy] = new LocalizationKeyData { InputText = "贵族小姐" },
            [CardRules.Coco] = new LocalizationKeyData { InputText = "小神官" },
            [CardRules.Lily] = new LocalizationKeyData { InputText = "庄园侍女" },
            [CardRules.Xiaotang] = new LocalizationKeyData { InputText = "庄园女红" },
            [DetectivePair.Emma] = new LocalizationKeyData { InputText = "侦探" },
            [DetectivePair.Florist] = new LocalizationKeyData { InputText = "花店老板" },
            [DoctorAndYeliu.Doctor] = new LocalizationKeyData { InputText = "战地外科医生 / 诊所医生" },
            [DoctorAndYeliu.Yeliu] = new LocalizationKeyData { InputText = "服装店店主" },
        };

        private static void Postfix(RoleData __instance, ref LocalizationKeyData __result)
        {
#if DEP_CURRENT
            if (__instance is PartnerRoleData partner && Names.TryGetValue(partner.ConfigId, out var name))
#else
            if (__instance is PartnerRoleData partner && Names.TryGetValue(partner.PartnerId, out var name))
#endif
                __result = name;
        }
    }

    [HarmonyPatch(typeof(BattleHelper), nameof(BattleHelper.GetDiceCheckValue))]
    internal static class PartnerCheckRanges
    {
        private static void Prefix(BattleRole target, bool isCompareDice, ref EHeroAttribute attrType)
        {
            if (attrType == EHeroAttribute.STR && isCompareDice && CardRules.Familiar(target, 884155))
                attrType = EHeroAttribute.INT;
        }
        private static void Postfix(BattleRole target, EExploreSkill skillType, EHeroAttribute attrType,
            ERoleExtraAttribute extraType, ref int __result)
        {
            if (target == null || __result <= 0) return;
            int bonus = 0;
            if (skillType == EExploreSkill.Occultism && CardRules.Familiar(target, 884153)) bonus += 10;
            if ((skillType == EExploreSkill.Persuade || skillType == EExploreSkill.Psychology) && CardRules.Familiar(target, 884151))
                bonus += 10;
            if (target.GetBuff(CardRules.Blessing) != null) bonus += 5;
            if (BattleHelper.IsInBattle && skillType == EExploreSkill.Combat && CardRules.Familiar(target, 884165) &&
                CardRules.FindTeammate(target, CardRules.Dorothy) != null && CardRules.FindTeammate(target, CardRules.Xiaotang) != null)
                bonus += 10;
            if (BattleHelper.IsInBattle && attrType == EHeroAttribute.POW && CardRules.Familiar(target, 884169) &&
                CardRules.FindTeammate(target, CardRules.Lily) == null)
                bonus -= 5;
            if (CardRules.Familiar(target, 884195)) bonus += __result >= 50 ? 5 : -5;
            if (DetectivePair.Lover(target) != null) bonus += 5;
            if (target.GetBuff(884145) != null) bonus -= 5;
            if (DetectivePair.IsOverheated(target) && (skillType == EExploreSkill.Combat ||
                (int)skillType == 102 || (int)skillType == 201 || extraType == ERoleExtraAttribute.Dodge)) bonus -= 10;
            if (skillType == EExploreSkill.Persuade) bonus -= 10 * NewPartnerDice.SocialPenalty(target);
            if (bonus != 0) __result += bonus;
        }
    }

    [HarmonyPatch(typeof(BattleHelper), nameof(BattleHelper.GetExDiceCount),
        typeof(BattleRole), typeof(EDiceValueType), typeof(int), typeof(CheckDetailAdditionalData))]
    internal static class PartnerExtraDice
    {
        private static void Postfix(BattleRole role, EDiceValueType valueType, int checkId, CheckDetailAdditionalData addData, ref int __result)
        {
            if (valueType == EDiceValueType.Attr && checkId == (int)EHeroAttribute.INT &&
                !(addData?.IsSkillCompareCheck ?? false) && CardRules.Familiar(role, 884154))
                __result++;
            if (BattleHelper.IsInBattle && valueType == EDiceValueType.Attr && checkId == (int)EHeroAttribute.POW)
            {
                if (CardRules.Familiar(role, 884165) && (CardRules.FindTeammate(role, CardRules.Dorothy) != null ||
                    CardRules.FindTeammate(role, CardRules.Xiaotang) != null)) __result++;
                if (CardRules.Familiar(role, 884169) && CardRules.FindTeammate(role, CardRules.Lily) != null) __result++;
            }
            var action = role?.CurrentBehaviourData;
            if (!BattleHelper.IsInBattle || action == null || !action.IsAttackAction) return;
            if (action.Targets.Any(target => target != null && target.IsAlly != role.IsAlly && CardRules.Familiar(target, 884160)))
                __result--;
        }
    }

    [HarmonyPatch(typeof(BuffHelper), nameof(BuffHelper.AddBuff), typeof(BattleRole), typeof(BattleRole),
#if DEP_CURRENT
        typeof(int), typeof(bool), typeof(object[]), typeof(DyncBuffAttrData))]
#else
        typeof(BuffData), typeof(bool), typeof(object[]))]
#endif
    internal static class SootheXiaotang
    {
#if DEP_CURRENT
        private static void Postfix(BattleRole unit, int buffId, ref Task __result)
        {
            if (buffId == 128 && BattleHelper.IsInBattle && CardRules.Familiar(unit, 884168))
#else
        private static void Postfix(BattleRole unit, BuffData buffData, ref Task __result)
        {
            if (buffData?.Id == 128 && BattleHelper.IsInBattle && CardRules.Familiar(unit, 884168))
#endif
                __result = Soothe(__result, unit);
        }

        private static async Task Soothe(Task original, BattleRole xiaotang)
        {
            await original;
            if (xiaotang.GetBuff(128) == null) return;
            var helper = CardRules.FindTeammate(xiaotang, CardRules.Lily) ?? CardRules.FindTeammate(xiaotang, CardRules.Dorothy);
            if (helper == null) return;
            int range = Math.Max(
                BattleHelper.GetDiceCheckValue(helper, EExploreSkill.Psychology),
                BattleHelper.GetDiceCheckValue(helper, EExploreSkill.Persuade));
            if (BattleHelper.RandomRange(1, 101) <= range) await xiaotang.RemoveBuff(128);
        }
    }

    [HarmonyPatch(typeof(RoleData), nameof(RoleData.GetRoleExtraAttrValue))]
    internal static class RingArmor
    {
        private static void Postfix(RoleData __instance, ERoleExtraAttribute type, ref int __result)
        {
            if (type == ERoleExtraAttribute.Armor && CardRules.Equipped(__instance, CardRules.Ring) &&
                CardRules.Familiar(__instance.Role, 884153) && __instance.GetRoleExtraAttrValue(ERoleExtraAttribute.CurrentMp) > 0)
                __result += 2;
        }
    }

    [HarmonyPatch(typeof(MagicSkillData), "_UseCost")]
    internal static class StaffMana
    {
        private static void Prefix(MagicCostData data, BattleRole role, out int __state)
        {
            __state = BattleHelper.IsInBattle && data?.ExtraAttr == ERoleExtraAttribute.CurrentMp &&
                CardRules.Equipped(role?.Data, CardRules.Staff) ? role.Data.GetRoleExtraAttrValue(ERoleExtraAttribute.CurrentMp) : -1;
        }

        private static void Postfix(BattleRole role, int __state, ref Task __result)
        {
            if (__state >= 0) __result = Count(__result, role, __state);
        }

        private static async Task Count(Task original, BattleRole role, int before)
        {
            await original;
            CardRules.Roles.GetOrCreateValue(role.Data).Charge += Math.Max(0, before - role.Data.GetRoleExtraAttrValue(ERoleExtraAttribute.CurrentMp));
        }
    }

    [HarmonyPatch(typeof(BattleActiveBehaviorData), nameof(BattleActiveBehaviorData.TriggeOptionEffect))]
    internal static class DispelDamageStatuses
    {
        private static void Postfix(BattleActiveBehaviorData __instance, EBattleSkillTrigger trigger, ref Task __result)
        {
            if (trigger == EBattleSkillTrigger.DiceSuccess && __instance.MagicData?.Config?.Id == 884122 && BattleHelper.IsInBattle)
                __result = Cleanse(__result, __instance.Self);
        }

        private static async Task Cleanse(Task original, BattleRole caster)
        {
            await original;
            if (caster == null || !BattleHelper.IsInBattle) return;
            foreach (var role in BattleHelper.FightContent.Allies.Cast<BattleRole>().Concat(BattleHelper.FightContent.CurWaveEnemies).ToArray())
            {
                if (role == null || role.IsDeath || role.IsAlly != caster.IsAlly) continue;
                var statuses = role.Data.BuffList.Where(buff => buff != null && buff.Id != 103 && buff.Id != 104 &&
                    buff.Config != null && (int)buff.Config.BuffEffectType == 2 &&
                    buff.Config.Events.Any(effect => effect.Funcs.Any(action => action is Buff_DamageOption))).ToArray();
                foreach (var status in statuses) await role.RemoveBuff(status.Id);
            }
        }
    }

    [HarmonyPatch(typeof(BattleRole), nameof(BattleRole.TriggerBuffs))]
    internal static class PartnerRounds
    {
        private static void Prefix(BattleRole __instance, EBuffTriggerType trigger, out int __state)
        {
            __state = trigger == EBuffTriggerType.RoundEnd && BattleHelper.IsInBattle ? CardRules.Focus(__instance) : 0;
        }

        private static void Postfix(BattleRole __instance, EBuffTriggerType trigger, object[] args, int __state, ref Task __result)
        {
            if (__instance?.Data == null || !BattleHelper.IsInBattle) return;
            if (trigger == EBuffTriggerType.BattleStart || trigger == EBuffTriggerType.BattleEnd ||
                trigger == EBuffTriggerType.RoundStart || trigger == EBuffTriggerType.ActionEnd ||
                trigger == EBuffTriggerType.Damage || __state != 0)
                __result = Apply(__result, __instance, trigger, args, __state);
        }

        private static async Task Apply(Task original, BattleRole role, EBuffTriggerType trigger, object[] args, int focus)
        {
            await original;
            int id = CardRules.PartnerId(role);
            if ((id == CardRules.Dorothy || id == CardRules.Coco) &&
                (trigger == EBuffTriggerType.BattleStart || trigger == EBuffTriggerType.BattleEnd))
            {
                var state = CardRules.Roles.GetOrCreateValue(role.Data);
                state.Charge = 0;
                state.RingBattle = 0;
                state.BibleSpent = false;
            }
            if (!role.IsDeath && trigger == EBuffTriggerType.RoundStart)
            {
                if (role.GetBuff(CardRules.Blessing) != null) await role.RecoverSelf(1);
                if (CardRules.Equipped(role.Data, CardRules.Ring)) await RecoverRing(role);
            }
            if (focus != 0 && CardRules.Focus(role) == 0) await CardRules.EndChannel(role, focus);
            if (trigger == EBuffTriggerType.ActionEnd && role.CurrentBehaviourData?.IsAttackAction == true &&
                CardRules.Equipped(role.Data, CardRules.Staff))
                CardRules.Roles.GetOrCreateValue(role.Data).Charge = 0;
            if (trigger != EBuffTriggerType.Damage || args == null || args.Length == 0 ||
                !(args[0] is RoleHitData hit) || hit.Attacker != role || hit.Target == null || hit.Target == role ||
                hit.AddData?.SourceType == EDamageSourceType.Other) return;
            if (hit.AddData?.Weapon?.Id == CardRules.Staff && role.CurrentBehaviourData?.IsAttackAction == true)
            {
                var state = CardRules.Roles.GetOrCreateValue(role.Data);
                int extra = state.Charge;
                state.Charge = 0;
                await CardRules.MagicDamage(role, hit.Target, extra);
            }
            if (role.GetBuff(CardRules.Blessing) != null) await CardRules.MagicDamage(role, hit.Target, 2);
        }

        private static async Task RecoverRing(BattleRole role)
        {
            var state = CardRules.Roles.GetOrCreateValue(role.Data);
            var world = Singleton<GameWorld>.Instance;
            if (state.World != world)
            {
                state.World = world;
                state.RingModule = 0;
            }
            if (state.RingBattle >= 2 || state.RingModule >= 5 || role.Data.GetRoleExtraAttrValue(ERoleExtraAttribute.CurrentSan) >= 65) return;
            state.RingBattle++;
            state.RingModule++;
            await CardRules.Change(role, ERoleExtraAttribute.CurrentSan, 1);
        }
    }

    [HarmonyPatch(typeof(BattleRole), nameof(BattleRole.SetDamage))]
    internal static class PartnerProtection
    {
        private struct Impact
        {
            internal BattleRole Attacker, Caster;
            internal bool Counter, DrainMp, BrokeShield, BrokeWall, HumanKillCheck;
            internal int Focus;
        }

        private static void Prefix(BattleRole __instance, RoleHitData hitData, ref uint damage, out Impact __state)
        {
            __state = default;
            if (damage == 0 || !BattleHelper.IsInBattle || __instance?.Data == null) return;
            BattleRole attacker = hitData?.Attacker;
            bool hostile = attacker != null && attacker != __instance && attacker.IsAlly != __instance.IsAlly;
            __state.Attacker = attacker;
            __state.HumanKillCheck = hostile && !__instance.IsDeath && __instance.Data.IsHuman &&
                CardRules.Familiar(attacker, 884156);
            __state.DrainMp = hostile && CardRules.Equipped(__instance.Data, CardRules.Ring) &&
                CardRules.Familiar(__instance, 884153) && __instance.Data.GetRoleExtraAttrValue(ERoleExtraAttribute.CurrentMp) > 0;
            __state.Focus = hostile ? CardRules.Focus(__instance) : 0;
            if (hitData?.DamageData?.DamageType == EDamageType.Magic && CardRules.Equipped(__instance.Data, CardRules.Bible))
            {
                var state = CardRules.Roles.GetOrCreateValue(__instance.Data);
                if (hostile && !state.BibleSpent)
                {
                    state.BibleSpent = true;
                    damage = 0;
                    __state.Counter = true;
                    return;
                }
                damage--;
            }
            var personal = __instance.GetBuff(CardRules.Shield);
            if (personal != null)
            {
                var pool = CardRules.Shields.GetValue(personal, _ => new CardRules.Pool(CardRules.ShieldCapacity));
                int blocked = Math.Min(pool.Remaining, (int)damage);
                pool.Remaining -= blocked;
                damage -= (uint)blocked;
                __state.BrokeShield = pool.Remaining == 0;
            }
            if (!hostile || damage == 0 || __instance.GetBuff(CardRules.Wall) == null) return;
            var caster = BattleHelper.FightContent.Allies.FirstOrDefault(ally => !ally.IsDeath && ally.GetBuff(CardRules.WallFocus) != null);
            var wall = caster?.GetBuff(CardRules.WallFocus);
            if (wall == null) return;
            var shared = CardRules.Shields.GetValue(wall, _ => new CardRules.Pool(CardRules.WallCapacity));
            int absorbed = Math.Min(shared.Remaining * 2, (int)damage);
            shared.Remaining -= absorbed / 2;
            damage -= (uint)absorbed;
            __state.BrokeWall = shared.Remaining == 0;
            __state.Caster = caster;
        }

        private static void Postfix(BattleRole __instance, Impact __state, ref Task __result)
        {
            if (__state.DrainMp || __state.Counter || __state.BrokeShield || __state.BrokeWall || __state.Focus != 0 || __state.HumanKillCheck)
                __result = Settle(__result, __instance, __state);
        }

        private static async Task Settle(Task original, BattleRole role, Impact impact)
        {
            await original;
            if (impact.DrainMp) await CardRules.Change(role, ERoleExtraAttribute.CurrentMp, -1);
            if (impact.Counter) await CardRules.MagicDamage(role, impact.Attacker, BattleHelper.RandomRange(1, 5) + BattleHelper.RandomRange(1, 5));
            if (impact.BrokeShield) await role.RemoveBuff(CardRules.Shield);
            if (impact.BrokeWall) await CardRules.EndChannel(impact.Caster, CardRules.WallFocus);
            if (impact.HumanKillCheck && role.IsDeath &&
                BattleHelper.RandomRange(1, 101) > BattleHelper.GetDiceCheckValue(impact.Attacker, attrType: EHeroAttribute.POW))
                await CardRules.Change(impact.Attacker, ERoleExtraAttribute.CurrentSan, -BattleHelper.RandomRange(1, 3));
            if (impact.Focus != 0 && CardRules.Focus(role) == impact.Focus &&
                (role.IsDeath || BattleHelper.RandomRange(1, 101) > role.Data.GetAttributeValue(EHeroAttribute.POW)))
                await CardRules.EndChannel(role, impact.Focus);
        }
    }
}
