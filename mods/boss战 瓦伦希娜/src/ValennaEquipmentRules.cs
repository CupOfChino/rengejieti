using CustomBattleBg.Status;
using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using BattleSkillEvent;
using Game;
using Game.SkillData;
using GamePlayEvent;
using HarmonyLib;
using MOD;

namespace ValennaBattle
{
    internal static partial class ValennaKit
    {
        internal const int ReloadId = 885151;
        internal const int PrescienceSkillId = 885152;
        internal const int DamageUpId = BattleStatus.DamageUpId;

        private sealed class EquipmentRound
        {
            internal int Round = -1;
            internal bool PrescienceReloaded;
            internal int BreathTriggers;
            internal int SanTriggers;
            internal int DamageUpGained;
            internal bool ImperfectEyeBurstUsed;
        }

        private static readonly ConditionalWeakTable<BattleFightContent, Dictionary<BattleRole, EquipmentRound>> EquipmentFights =
            new ConditionalWeakTable<BattleFightContent, Dictionary<BattleRole, EquipmentRound>>();

        private static EquipmentRound EquipmentState(BattleRole role)
        {
            BattleFightContent fight = BattleHelper.FightContent;
            if (fight == null) return null;

            Dictionary<BattleRole, EquipmentRound> roles = EquipmentFights.GetOrCreateValue(fight);
            if (!roles.TryGetValue(role, out EquipmentRound state))
                roles.Add(role, state = new EquipmentRound());
            if (state.Round != fight.Round)
            {
                state.Round = fight.Round;
                state.PrescienceReloaded = false;
                state.BreathTriggers = 0;
                state.DamageUpGained = 0;
                state.ImperfectEyeBurstUsed = false;
            }
            return state;
        }

        internal static async Task<bool> SpendShot(BattleRole role, int count)
        {
            BuffData ammo = role.GetBuff(StrikeProfiles.AccelBulletId);
            if (count <= 0 || ammo == null || ammo.DisableBuff || ammo.CurLayer < count) return false;

            await ammo.ChangeLayer(role, -count);
            var shot = new DiceResultData
            {
#if DEP_CURRENT
                Key = role.Key, CheckType = EDiceValueType.Skill, CheckId = (int)EExploreSkill.LongRange,
#else
                Role = role, CheckType = EDiceValueType.Skill, CheckId = (int)EExploreSkill.LongRange,
#endif
                OriginSkill = EExploreSkill.LongRange,
                CheckValue = BattleHelper.GetDiceCheckValue(role, EExploreSkill.LongRange)
            };
            await BattleHelper.UpdateDiceResultData(new List<DiceResultData> { shot });
            int before = Layers(role, StrikeProfiles.BreathId);
            if (shot.IsSuccess)
                await BattleStatus.Grant(role, role, StrikeProfiles.BreathId, count, true, null);
            ValennaPlugin.Instance.Report($"加速弹：消耗{count}发，射击暗骰{shot.ResultValue}/{shot.CheckValue}（{shot.Result}），呼吸法{before}→{Layers(role, StrikeProfiles.BreathId)}");
            return shot.IsSuccess;
        }

        private static bool Wields(BattleRole source, Predicate<MOD_Dynamic_Item> matches)
        {
            var weapon = source.CurrentBehaviourData?.BattleSkillData?.CurrentWeapon;
            return weapon != null ? matches(weapon) : source.Data.Weapons?.Exists(matches) == true;
        }

        internal static async Task ApplyShotHit(BattleRole source, BattleRole target)
        {
            if (!Wields(source, IsGunblade) || !StrikeSequence.CanHit(target)) return;
            await BattleStatus.Grant(source, target, StrikeProfiles.BurnId, 1, true, null);
            await target.AddBuff(source, StrikeProfiles.TremorId);
        }

        private static int Layers(BattleRole target, int id)
        {
            BuffData data = target.GetBuff(id);
            return data == null || data.DisableBuff ? 0 : Math.Max(0, data.CurLayer);
        }

        internal static int BoostBlade(BattleRole source, BattleRole target, int damage)
        {
            return Wields(source, IsCutlass) ? BoostCutlass(target, damage) : damage;
        }

        private static int BoostCutlass(BattleRole target, int damage)
        {
            if (damage <= 0) return damage;
            int layers = (int)Math.Min(20L, (long)Layers(target, StrikeProfiles.BurnId) +
                Tremor.CountLayers(target));
            int percent = layers * (target.HaveArmor() && target.GetArmorValue() > 0 ? 10 : 5);
            return (int)Math.Min(int.MaxValue, (damage * (100L + percent) + 50) / 100);
        }

        internal static void RewardBurst(BattleRole source)
        {
            if (!StrikeSequence.CanHit(source) || !Wields(source, IsGunblade)) return;
            EquipmentRound state = EquipmentState(source);
            if (state == null || state.DamageUpGained >= 3) return;
            if (ValennaNextRoundBuffs.Queue(source, source, DamageUpId)) state.DamageUpGained++;

        }

        internal static Task BurstAfterImperfectEyeHit(BattleRole source, BattleRole target)
        {
            if (!BattleHelper.IsInBattle || BattleHelper.GameOptionIsBreak ||
                !ValennaEyeEquipment.UsesImperfectEye(source) || !StrikeSequence.CanHit(target) ||
                source.IsAlly == target.IsAlly || Tremor.CountLayers(target) == 0)
                return Task.CompletedTask;

            EquipmentRound state = EquipmentState(source);
            if (state == null || state.ImperfectEyeBurstUsed) return Task.CompletedTask;
            state.ImperfectEyeBurstUsed = true;
            return Tremor.BurstBatch(source, target, 1);
        }

        internal static async Task RewardDodge(BattleRole role)
        {
            EquipmentRound state = EquipmentState(role);
            if (state == null) return;

            int san = ValennaEyeEquipment.HasEquippedEye(role) ? 1 : 0;
            if (ValennaEyeEquipment.HasPrescience(role) && !ValennaEyeEquipment.UsesImperfectEye(role))
            {
                if (state.SanTriggers < 2)
                {
                    state.SanTriggers++;
                    san++;
                }
                if (state.BreathTriggers < 2)
                {
                    state.BreathTriggers++;
                    // 这是预知技能的直接奖励，加速弹和装备效果不经此处。
                    await BattleStatus.Grant(role, role, StrikeProfiles.BreathId,
                        ValennaHeart.SkillLayers(role, 1), true, null);
                }
            }
            if (san > 0)
                await role.Data.ChangeAttr(true, new ChangeAttrData(ERoleExtraAttribute.CurrentSan, san.ToString()));
        }

        [HarmonyPatch(typeof(BattleHelper), nameof(BattleHelper.CalculationDamage))]
        private static class NativeBladeDamage
        {
#if DEP_CURRENT
            private static void Postfix(BattleRole __1, BattleRole __2, DamageAdditionalData __3, ref Task<int> __result)
#else
            private static void Postfix(BattleRole __1, BattleRole __2, DamageAdditionalData __3, ref int __result)
#endif
            {
                if (!BattleHelper.IsInBattle || __1 == null || __2 == null || __3 is StrikeResolution.SegmentHit ||
                    __3?.IsWeaponDamage != true || !IsCutlass(__3.Weapon) ||
                    StrikeSequence.Clips.ContainsKey(__1.CurrentBehaviourData?.BattleSkillData?.Id ?? 0)) return;
#if DEP_CURRENT
                __result = ApplyCutlass(__result, __2);
            }

            private static async Task<int> ApplyCutlass(Task<int> result, BattleRole target)
            {
                int value = await result;
                return BoostCutlass(target, value);
#else
                __result = BoostCutlass(__2, __result);
#endif
            }
        }

        [HarmonyPatch(typeof(BattleRole), nameof(BattleRole.TriggerBuffs), new[] { typeof(EBuffTriggerType), typeof(object[]) })]
        private static class EquipTechniques
        {
            private static void Postfix(BattleRole __instance, EBuffTriggerType __0, ref Task __result)
            {
                if (__0 == EBuffTriggerType.BattleStart)
                    __result = Register(__result, __instance);
            }

            private static async Task Register(Task original, BattleRole role)
            {
                await original;
                if (!StrikeSequence.CanHit(role)) return;
                if (ValennaPlugin.IsValennaPartner(role)) await AddTechnique(role, ReloadId);
                if (ValennaEyeEquipment.HasPrescience(role)) await AddTechnique(role, PrescienceSkillId);
            }

            private static async Task AddTechnique(BattleRole role, int id)
            {
                var skill = role.Data.BattleSkills.Find(item => item?.Id == id);
#if DEP_CURRENT
                if (skill == null) await role.Data.AddBattleSkill(id, false, new System.Collections.Generic.List<string> { "valenna_techniques" });
                else if (skill.Config == null) skill.Reload(role.Key);
#else
                if (skill == null) await role.AddBattleSkill(id, false, "valenna_techniques");
                else if (skill.Config == null) skill.Reload(role);
#endif
            }

        }

        [HarmonyPatch(typeof(BattleFightContent), nameof(BattleFightContent.UninstallOnRestart))]
        private static class ResetRoundState
        {
            private static void Prefix(BattleFightContent __instance) => EquipmentFights.Remove(__instance);
        }

#if DEP_CURRENT
        [HarmonyPatch(typeof(BattleActiveBehaviorData), "TriggerHandOptionEffect")]
#else
        [HarmonyPatch(typeof(BattleActiveBehaviorData), nameof(BattleActiveBehaviorData.TriggeOptionEffect),
            new[] { typeof(EBattleSkillTrigger), typeof(ParamTransmitionData) })]
#endif
        private static class ReloadSkill
        {
            private static void Postfix(BattleActiveBehaviorData __instance, EBattleSkillTrigger __0, ref Task __result)
            {
                if (__0 != EBattleSkillTrigger.DiceSuccess || !BattleHelper.IsInBattle ||
                    BattleHelper.GameOptionIsBreak) return;

                int id = __instance.BattleSkillData?.Id ?? 0;
                if (id == ReloadId || id == PrescienceSkillId)
                    __result = Reload(__result, __instance.Self, id);
            }

            private static async Task Reload(Task original, BattleRole role, int id)
            {
                BattleFightContent fight = BattleHelper.FightContent;
                await original;
                if (fight == null || !ReferenceEquals(fight, BattleHelper.FightContent) || BattleHelper.GameOptionIsBreak)
                    return;
                if (id == ReloadId)
                {
                    if (!ValennaPlugin.IsValennaPartner(role)) return;
                }
                else
                {
                    if (!ValennaEyeEquipment.HasPrescience(role)) return;
                    EquipmentRound state = EquipmentState(role);
                    if (state == null || state.PrescienceReloaded) return;
                    state.PrescienceReloaded = true;
                }
                await ValennaBattleStatus.StartAmmo(role);
                if (id == ReloadId && ReferenceEquals(fight, BattleHelper.FightContent) &&
                    !fight.IsFightOver && !BattleHelper.GameOptionIsBreak)
                    ValennaBattleScene.Play();
            }
        }
    }
}
