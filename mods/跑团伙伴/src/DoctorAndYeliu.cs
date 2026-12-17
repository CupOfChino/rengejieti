using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using Game;
using GamePlayEvent;
using HarmonyLib;
using MOD;

namespace TableCompanions
{
    internal static class DoctorAndYeliu
    {
        internal const int Doctor = 884107, Yeliu = 884108;
        internal const int MedicalCharm = 884202, Pistol = 884203, Ampoule = 884204, Phial = 884207;
        internal const int Serum = 884211, Aim = 884212, Assess = 884213, Sweep = 884214;
        internal const int Analgesia = 884221, Aimed = 884222, Assessed = 884223;

        internal sealed class Assessment
        {
            public Assessment() { }
            internal BattleRole Doctor;
        }

        private static readonly ConditionalWeakTable<BattleFightContent, Assessment> AssessmentByFight =
            new ConditionalWeakTable<BattleFightContent, Assessment>();

        internal static void Refill(BattleRole role)
        {
            switch (CardRules.PartnerId(role))
            {
                case Doctor:
                    Refill(role, MedicalCharm, 1);
                    Refill(role, Ampoule, 2);
                    break;
                case Yeliu:
                    Refill(role, Phial, 1);
                    break;
            }
        }

        private static void Refill(BattleRole role, int id, int count)
        {
            var item = DetectivePair.Device(role, id);
            if (item != null) item.ChargeCount = count;
        }

        internal static void PlanSupport(BattleRole source)
        {
            var fight = BattleHelper.FightContent;
            if (source != null && fight != null) AssessmentByFight.GetOrCreateValue(fight).Doctor = source;
        }

        internal static bool UseSupport(BattleRole role)
        {
            var fight = BattleHelper.FightContent;
            if (role == null || fight == null || !AssessmentByFight.TryGetValue(fight, out var state)) return false;
            var doctor = state.Doctor;
            if (doctor == null || doctor.IsDeath || doctor == role || doctor.IsAlly != role.IsAlly) return false;
            state.Doctor = null;
            return true;
        }
    }

#if DEP_CURRENT
    [HarmonyPatch(typeof(BattleHelper), nameof(BattleHelper.GetDiceChangeDetailList),
        typeof(RoleData), typeof(EDiceValueType), typeof(int), typeof(DiceVariableData),
        typeof(CheckDetailAdditionalData), typeof(BattleRole))]
#else
    [HarmonyPatch(typeof(BattleHelper), nameof(BattleHelper.GetDiceChangeDetailList))]
#endif
    internal static class NewPartnerDice
    {
        [ThreadStatic]
        private static bool _readingSocialPenalty;

        internal static int SocialPenalty(BattleRole role)
        {
            if (_readingSocialPenalty || !CardRules.Familiar(role, 884239) ||
                role.Data.CheckDisablePunishDice(EDiceValueType.Skill, (int)EExploreSkill.Persuade)) return 0;
            _readingSocialPenalty = true;
            try
            {
                var skill = role.Data.RoleSkills.FirstOrDefault(value => value.SkillType == EExploreSkill.Persuade);
                if (skill == null) return 0;
                var context = new CheckDetailAdditionalData { IsSkillCheck = true };
                var details = BattleHelper.GetDiceChangeDetailList(role, EDiceValueType.Skill, (int)EExploreSkill.Persuade,
                    skill.SkillValue, context);
                return details?.Where(dice => !dice.IsReduceDice && dice.ChangeValue < 0)
                    .Sum(dice => -dice.ChangeValue) ?? 0;
            }
            finally { _readingSocialPenalty = false; }
        }

#if DEP_CURRENT
        private static void Postfix(RoleData roleData, EDiceValueType valueType, int checkId,
            CheckDetailAdditionalData addData, BattleRole runtimeRole, List<CheckDetailData> __result)
        {
            BattleRole role = runtimeRole ?? roleData?.Role;
#else
        private static void Postfix(BattleRole role, EDiceValueType valueType, int checkId,
            CheckDetailAdditionalData addData, List<CheckDetailData> __result)
        {
#endif
            if (role?.Data == null || __result == null) return;
            if (role.Data.LifeState == ELifeState.SevereWound && role.GetBuff(DoctorAndYeliu.Analgesia) != null)
            {
                var fracture = role.GetBuff(GameConstants.FRACTURE_BUFF_ID);
                if (fracture != null)
                    __result.RemoveAll(dice => dice.BuffData == fracture ||
                        dice.SourceType == ESourceType.Buff && dice.Id == GameConstants.FRACTURE_BUFF_ID);
            }
            if (valueType == EDiceValueType.Attr && checkId == (int)EHeroAttribute.STR && addData?.IsSkillCompareCheck == true)
                Add(role, 884231, -1, __result);
            if (valueType == EDiceValueType.ExtraAttr && checkId == (int)ERoleExtraAttribute.CurrentSan)
                Add(role, 884232, 1, __result);
            if (valueType == EDiceValueType.Skill && checkId == 603 &&
                (addData?.BattleSkillData?.Id == 15 || role.CurrentBehaviourData?.BattleSkillData?.Id == 15))
                Add(role, 884234, 1, __result);
            if (valueType == EDiceValueType.Attr && checkId == (int)EHeroAttribute.POW)
                Add(role, 884240, -1, __result);
            if (!_readingSocialPenalty && valueType == EDiceValueType.Skill &&
                checkId == (int)EExploreSkill.Persuade && CardRules.Familiar(role, 884239))
                __result.RemoveAll(dice => !dice.IsReduceDice && dice.ChangeValue < 0);
        }

        private static void Add(BattleRole role, int traitId, int count, List<CheckDetailData> details)
        {
            if (!CardRules.Familiar(role, traitId)) return;
            details.Add(new CheckDetailData
            {
                Id = traitId, SourceType = ESourceType.Trait,
                TraitData = role.GetTraitData(traitId), ChangeValue = count
            });
        }
    }

    [HarmonyPatch(typeof(BattleActiveBehaviorData), nameof(BattleActiveBehaviorData.TriggeOptionEffect))]
    internal static class DoctorActions
    {
        private static void Postfix(BattleActiveBehaviorData __instance, EBattleSkillTrigger trigger, ref Task __result)
        {
            if (!BattleHelper.IsInBattle || CardRules.PartnerId(__instance.Self) != DoctorAndYeliu.Doctor) return;
            int action = __instance.MagicData?.Id ?? 0;
            if (trigger == EBattleSkillTrigger.ActionStart && action == DoctorAndYeliu.Serum)
                __result = UseMedicine(__result, __instance.Self);
            if (trigger == EBattleSkillTrigger.ActionStart && action == DoctorAndYeliu.Assess)
                __result = MarkAssessment(__result, __instance.Self);
            if (trigger == EBattleSkillTrigger.DiceSuccess && action == DoctorAndYeliu.Assess)
                __result = MarkSupport(__result, __instance.Self);
            if (trigger == EBattleSkillTrigger.DiceFail && __instance.BattleSkillData?.Id == 15 &&
                CardRules.Familiar(__instance.Self, 884234))
                __result = TreatOnFailure(__result, __instance);
        }

        private static async Task UseMedicine(Task original, BattleRole doctor)
        {
            await original;
            var dose = DetectivePair.Device(doctor, DoctorAndYeliu.Ampoule);
            if (dose?.ChargeCount > 0) await dose.SetCharge(doctor, dose.ChargeCount - 1, false);
        }

        private static async Task MarkAssessment(Task original, BattleRole doctor)
        {
            await original;
            await CardRules.Give(doctor, DoctorAndYeliu.Assessed);
        }

        private static async Task MarkSupport(Task original, BattleRole doctor)
        {
            await original;
            DoctorAndYeliu.PlanSupport(doctor);
        }

        private static async Task TreatOnFailure(Task original, BattleActiveBehaviorData action)
        {
            await original;
            if (action.RollDice?.Result != EDiceResult.Fail) return;
            foreach (var target in action.Targets.Where(role => role != null && !role.IsDeath && role.IsAlly == action.Self.IsAlly).Distinct().ToArray())
                await target.RecoverSelf(1);
        }
    }

    [HarmonyPatch(typeof(BattleActiveBehaviorData), "_UpdateRollDiceTmpDiceCount")]
    internal static class NewPartnerBattleRolls
    {
        private static void Postfix(BattleActiveBehaviorData __instance, ref Task __result)
        {
            if (!BattleHelper.IsInBattle || __instance.RollDice == null || __instance.RollDice.CheckType == EDiceValueType.None) return;
            __result = Apply(__result, __instance);
        }

        private static async Task Apply(Task original, BattleActiveBehaviorData action)
        {
            await original;
            var role = action.Self;
            var dice = action.RollDice;
            if (role == null || dice == null || dice.FixedResult != EDiceResult.None) return;
            if (DoctorAndYeliu.UseSupport(role)) dice.TmpRewardDice++;
            if (action.MagicData?.Id == DoctorAndYeliu.Sweep && action.Targets.Count(target => target != null && !target.IsDeath) >= 2)
                dice.TmpPunishDice++;
            if (dice.CheckId != 102 || dice.CheckType != EDiceValueType.Skill || !action.IsRangeWeaponAttack) return;
            if (role.GetBuff(DoctorAndYeliu.Aimed) != null)
            {
                dice.TmpRewardDice += 2;
                await role.RemoveBuff(DoctorAndYeliu.Aimed);
            }
            if (action.CurDiceCheckWeapon?.Id == DoctorAndYeliu.Pistol && action.DiceCheckedCount > 0)
                dice.TmpPunishDice++;
        }
    }

    [HarmonyPatch(typeof(BattleRole), nameof(BattleRole.TriggerBuffs))]
    internal static class MedicalCharm
    {
        private static void Postfix(BattleRole __instance, EBuffTriggerType trigger, ref Task __result)
        {
            if (trigger == EBuffTriggerType.BeforeDeath && BattleHelper.IsInBattle &&
                CardRules.PartnerId(__instance) == DoctorAndYeliu.Doctor) __result = Guard(__result, __instance);
        }

        private static async Task Guard(Task original, BattleRole role)
        {
            await original;
            var charm = DetectivePair.Device(role, DoctorAndYeliu.MedicalCharm);
            var fight = BattleHelper.FightContent;
            if (charm == null || charm.ChargeCount < 1 || !CardRules.Equipped(role.Data, charm.Id) || fight == null ||
                fight.ImmuDeathTable.TryGetValue(role, out int remaining) && remaining > 0) return;
            charm.ChargeCount--;
            fight.AddImmuDeathData(role, 1);
        }
    }
}
