using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using BattleSkillEvent;
using Game;
using Game.SkillData;
using GamePlayEvent;
using HarmonyLib;
using MOD;
using UnityEngine;
using UnityEngine.Events;

namespace ValennaBattle
{
    internal static partial class ValennaPrescience
    {
        private sealed class SpecialDodgeEffects
        {
            internal BattleActiveBehaviorData Action;
            internal readonly HashSet<BattleRole> Evaded = new HashSet<BattleRole>();
        }

        private static readonly AsyncLocal<SpecialDodgeEffects> SpecialEffects = new AsyncLocal<SpecialDodgeEffects>();
        private static readonly AsyncLocal<BattleActiveBehaviorData> NativeEffect = new();
        private static readonly AsyncLocal<ScriptedHit> ScriptedDamage = new();

        private sealed class ScriptedHit
        {
            internal readonly BattleActiveBehaviorData Action;
            internal readonly BattleFightContent Fight = BattleHelper.FightContent;

            internal ScriptedHit(BattleActiveBehaviorData action) => Action = action;

            internal bool Matches(BattleRole attacker, DamageSourceRecord source) =>
                Fight == BattleHelper.FightContent && Action.Self == attacker && source?.Source == attacker &&
                ((source.BattleSkill != null && ReferenceEquals(source.BattleSkill, Action.BattleSkillData)) ||
                 (source.MagicSkill != null && ReferenceEquals(source.MagicSkill, Action.MagicData)));

            internal void BreakChain(BattleRole target)
            {
                if (Attacks.TryGetValue(Action, out IncomingAttack watch) &&
                    watch.Defenders.TryGetValue(target, out Defence state))
                    state.BreakChain();
            }
        }

        // 原生判定仍覆盖 ActionEffectProcess 内的效果，只有绕过该入口的伤害事件需要补掷。
        [HarmonyPatch(typeof(BattleActiveBehaviorData), nameof(BattleActiveBehaviorData.ActionEffectProcess))]
        private static class TrackNativeEffect
        {
            [HarmonyPriority(Priority.Last)]
            private static void Prefix(BattleActiveBehaviorData __instance,
                out (bool Entered, BattleActiveBehaviorData Previous) __state)
            {
                __state = (true, NativeEffect.Value);
                NativeEffect.Value = __instance;
            }

            private static void Finalizer((bool Entered, BattleActiveBehaviorData Previous) __state)
            {
                if (__state.Entered) NativeEffect.Value = __state.Previous;
            }
        }

        [HarmonyPatch(typeof(DirectDamageOption), nameof(DirectDamageOption.Run))]
        private static class TrackScriptedDamage
        {
            private static void Prefix(BattleActiveBehaviorData __0, out (bool Entered, ScriptedHit Previous) __state)
            {
                __state = (true, ScriptedDamage.Value);
                ScriptedDamage.Value = BattleHelper.IsInBattle && __0?.Self != null &&
                    !ReferenceEquals(__0, NativeEffect.Value) && __0.BattleSkillData?.Id != StrikeProfiles.ExecutionId
                    ? new ScriptedHit(__0) : null;
            }

            private static void Finalizer((bool Entered, ScriptedHit Previous) __state)
            {
                if (__state.Entered) ScriptedDamage.Value = __state.Previous;
            }
        }

        private static bool IsThrowAction(BattleActiveBehaviorData action) => action.ActionType == EBattleActionType.Throw;

        private static bool IsHostileAction(BattleActiveBehaviorData action)
        {
            if (action.MagicData?.Config is { } magic)
                return magic.Type is not (EMagicType.Defence or EMagicType.Gain) &&
                    (magic.Type == EMagicType.Attack || magic.NeedDamage ||
                        action.TargetSelectType is ETargetSelect.Enemy_Single or ETargetSelect.Enemy_All or ETargetSelect.Enemy_Random);
            return IsThrowAction(action) || action.IsAttackAction || action.BattleSkillData?.Config?.NeedDamage == true;
        }

        [HarmonyPatch(typeof(DamageData), nameof(DamageData.Play),
            new[] { typeof(BattleRole), typeof(List<BattleRole>), typeof(EventModifier), typeof(bool), typeof(bool) })]
        private static class PreserveDodgeCallback
        {
            private static void Prefix(BattleRole __0, List<BattleRole> __1, ref EventModifier __2)
            {
                if (__0 == null || __2 == null || __1 == null) return;
                SpecialDodgeEffects effects = SpecialEffects.Value;
                if (effects?.Action.Self != __0 || !__1.Exists(effects.Evaded.Contains)) effects = null;

                ScriptedHit scripted = ScriptedDamage.Value;
                if (scripted?.Action.Self != __0) scripted = null;
                if (scripted != null && Attacks.TryGetValue(scripted.Action, out IncomingAttack watch))
                {
                    foreach (BattleRole target in __1)
                        if (CanTrackDodge(target) && target.IsAlly != __0.IsAlly)
                            watch.For(target).HasScriptedDamage = true;
                }
                if (effects == null && scripted == null) return;

                EventModifier callback = __2;
                __2 = async () =>
                {
                    SpecialDodgeEffects previous = SpecialEffects.Value;
                    ScriptedHit previousScripted = ScriptedDamage.Value;
                    SpecialEffects.Value = effects;
                    ScriptedDamage.Value = scripted;
                    try { await callback(); }
                    finally
                    {
                        ScriptedDamage.Value = previousScripted;
                        SpecialEffects.Value = previous;
                    }
                };
            }
        }

        private static bool CanSpecialDodge(BattleRole defender, BattleRole attacker) =>
            BattleHelper.IsInBattle && !BattleHelper.GameOptionIsBreak &&
            attacker != null && CanDefend(defender) && defender.IsAlly != attacker.IsAlly &&
            !IsOverheated(defender) && defender.GetBuff(StrikeProfiles.EyeChargeId) is BuffData eye &&
            !eye.DisableBuff && eye.CurLayer >= ValennaBossBattle.EyeCost(defender);

        // 直接追加伤害时，原版传入 ignorePursueCheck。目标骰列表仍保留上一击的骰子。
        private static bool HasNativeDodge(BattleRole target, List<DiceResultData> targetDices, bool directFollowUp) =>
            !directFollowUp && targetDices?.Exists(dice => dice?.Role == target && IsDodge(dice)) == true;

        private static async Task<bool> RollSpecialDodge(BattleRole defender, BattleRole attacker)
        {
            if (!CanSpecialDodge(defender, attacker)) return false;

            var dice = new DiceResultData
            {
                Role = defender,
                CheckType = EDiceValueType.ExtraAttr,
                CheckId = (int)ERoleExtraAttribute.Dodge,
                OriginExtraAttr = ERoleExtraAttribute.Dodge
            };
            var state = new Defence { RollEyeReady = true, RollRangeBonus = CheckBonus(defender, withPrescience: true), PendingRoll = dice };
            var detail = new CheckDetailAdditionalData();
            dice.CheckValue = Mathf.Clamp(BattleHelper.GetFinalCheckValue(defender, dice.CheckType, dice.CheckId, detail),
                dice.MinCheckValue, dice.MaxCheckValue);
            if (dice.CheckValue <= 0) return false;

            BuffData eye = defender.GetBuff(StrikeProfiles.EyeChargeId);
            int before = eye.CurLayer;
            state.RollReward = AssistedDodgeReward(before);
            await SpendEye(defender, eye);
            ValennaPlugin.Instance.Report($"预知眼 {before}→{Math.Max(eye.CurLayer, 0)} 层，特殊闪避 +{state.RollReward} 奖励骰");

            PrescienceDisplay display = PrescienceDisplay.Show(defender, attacker, minimumPoseTime: 0.5f);
            state.Mark = display == null ? default : new MarkLifetime(display);
            DodgeRolls.Add(dice, state);
            BattleFightContent fight = BattleHelper.FightContent;
            bool evaded;
            try
            {
                await BattleHelper.UpdateDiceResultData(new List<DiceResultData> { dice });
                evaded = dice.Result.GetLevel() >= EDiceResult.Success.GetLevel();
                if (evaded && display != null) display.Confirm();
            }
            finally
            {
                state.ClearRoll();
                state.Mark.Fade();
            }

            if (!BattleHelper.IsInBattle || BattleHelper.GameOptionIsBreak ||
                !ReferenceEquals(fight, BattleHelper.FightContent)) return false;
            ValennaEventAudio.PlayDodge(defender, evaded);
            if (evaded)
            {
                await AcceleratedFuture.Grant(defender, state.RollEyeReady);
                await ValennaKit.RewardDodge(defender);
            }
            return evaded;
        }

        [HarmonyPatch(typeof(BattleActiveBehaviorData), nameof(BattleActiveBehaviorData.ActionEffectProcess))]
        private static class SpecialDodgeAction
        {
            [ThreadStatic]
            private static BattleActiveBehaviorData _resume;

            [HarmonyPriority(Priority.First)]
            private static bool Prefix(BattleActiveBehaviorData __instance, EDiceResult __0, List<BattleRole> __1,
                bool __2, bool __3, UnityAction __4, bool __5, ParamTransmitionData __6, bool __7,
                List<DiceResultData> ____targetDices, ref Task __result)
            {
                if (ReferenceEquals(_resume, __instance))
                {
                    _resume = null;
                    return true;
                }

                if (__0.GetLevel() < EDiceResult.Success.GetLevel() || __1 == null ||
                    !Attacks.TryGetValue(__instance, out IncomingAttack watch) || !IsHostileAction(__instance) ||
                    __instance.BattleSkillData?.Id == StrikeProfiles.ExecutionId) return true;

                var candidates = new List<BattleRole>();
                // 只有分段事件有伤害的技能，也会走一次空的原生成功回调。
                bool emptySuccess = __0 == EDiceResult.Success && !IsThrowAction(__instance) &&
                    __instance.BattleSkillData?.Config is { NeedDamage: false, NeedDice: false } &&
                    !__instance.HaveTriggerEffect(EBattleSkillTrigger.DiceSuccess);
                foreach (BattleRole target in __1)
                {
                    if (candidates.Contains(target) || !CanSpecialDodge(target, __instance.Self) ||
                        (__instance.TargetSelectType == ETargetSelect.Enemy_Single &&
                            !target.CheckCanBeSelectedAsTarget(__instance.Self)) ||
                        (__instance.MagicData != null && target.HaveRoleTag(ERoleTag.MagicImmu)) ||
                        HasNativeDodge(target, ____targetDices, __7)) continue;
                    if (emptySuccess && watch.Defenders.TryGetValue(target, out Defence state) &&
                        state.HasScriptedDamage) continue;
                    candidates.Add(target);
                }

                if (candidates.Count == 0 && SpecialEffects.Value?.Action != __instance) return true;
                __result = ResolveAction(watch, __0, __1, candidates, __2, __3, __4, __5, __6, __7);
                return false;
            }

            private static async Task ResolveAction(IncomingAttack watch, EDiceResult result, List<BattleRole> targets,
                List<BattleRole> candidates, bool offhand, bool aoe, UnityAction callback, bool pursue,
                ParamTransmitionData data, bool ignorePursue)
            {
                BattleActiveBehaviorData action = watch.Action;
                var effects = new SpecialDodgeEffects { Action = action };
                bool canCounter = action.IsAttackAction && CanCounterAction(action);
                foreach (BattleRole defender in candidates)
                {
                    Defence state = watch.For(defender);
                    bool evaded = await RollSpecialDodge(defender, action.Self);
                    if (evaded) effects.Evaded.Add(defender);
                    if (canCounter && evaded) state.Evaded = true;
                    else state.BreakChain();
                    if (ignorePursue)
                        ValennaPlugin.Instance.Report($"预知追加一击闪避，技能 {action.BattleSkillData?.Id ?? action.MagicData?.Id ?? 0}：" +
                            (evaded ? "成功" : "失败"));
                }

                Task resolution;
                SpecialDodgeEffects previous = SpecialEffects.Value;
                SpecialEffects.Value = effects.Evaded.Count > 0 ? effects : null;
                _resume = action;
                // 保留原版结算列表，发射扣弹、投掷消耗和施法者效果仍走原入口。
                try { resolution = action.ActionEffectProcess(result, targets, offhand, aoe, callback, pursue, data, ignorePursue); }
                finally
                {
                    _resume = null;
                    SpecialEffects.Value = previous;
                }
                await resolution;
            }
        }

        [HarmonyPatch(typeof(BattleHelper), nameof(BattleHelper.FreshDamageResult))]
        private static class PreserveSpecialDodgeDamageTargets
        {
            private static void Prefix(BattleRole __0, ref List<BattleRole> __1, DamageAdditionalData __3,
                out List<BattleRole> __state)
            {
                __state = null;
                SpecialDodgeEffects effects = SpecialEffects.Value;
                if (effects == null || effects.Action.Self != __0 || __3?.SourceType != EDamageSourceType.BattleSkill ||
                    __1?.Exists(effects.Evaded.Contains) != true) return;

                __state = __1.FindAll(effects.Evaded.Contains);
                __1 = __1.FindAll(role => !effects.Evaded.Contains(role));
            }

            private static void Postfix(List<DamageResultData> __4, List<BattleRole> __state, ref Task __result)
            {
                if (__state != null) __result = PreserveAfterCoverCheck(__result, __4, __state);
            }

            private static async Task PreserveAfterCoverCheck(Task original, List<DamageResultData> damage,
                List<BattleRole> evaded)
            {
                await original;
                foreach (BattleRole role in evaded)
                    damage.Add(new DamageResultData { Target = role, DamageValue = 0 });
            }
        }

        [HarmonyPatch(typeof(BattleRole), nameof(BattleRole.TriggerBuffs))]
        private static class FilterSpecialDodgeContactBuffs
        {
            private static bool Prefix(BattleRole __instance, EBuffTriggerType __0, object[] __1, ref Task __result)
            {
                SpecialDodgeEffects effects = SpecialEffects.Value;
                if (__0 != EBuffTriggerType.BattleBehaviorDamage || effects?.Action.Self != __instance ||
                    __1 == null || __1.Length == 0 || __1[0] is not BattleRole defender ||
                    !effects.Evaded.Contains(defender)) return true;

                __result = Task.CompletedTask;
                return false;
            }
        }

        [HarmonyPatch(typeof(BattleSkillBaseOption), nameof(BattleSkillBaseOption.GetTargets))]
        private static class FilterSpecialDodgeOptionTargets
        {
            private static void Postfix(BattleActiveBehaviorData __0, ref List<BattleRole> __result)
            {
                SpecialDodgeEffects effects = SpecialEffects.Value;
                if (effects != null && ReferenceEquals(effects.Action, __0) &&
                    __result?.Exists(effects.Evaded.Contains) == true)
                    __result = __result.FindAll(role => !effects.Evaded.Contains(role));
            }
        }

        [HarmonyPatch(typeof(ItemInfoData), nameof(ItemInfoData.Trigger))]
        private static class FilterSpecialDodgeThrowTargets
        {
            private static void Prefix(ItemInfoData __instance, BattleRole __2, ref List<BattleRole> __3)
            {
                SpecialDodgeEffects effects = SpecialEffects.Value;
                if (effects != null && effects.Action.Self == __2 &&
                    ReferenceEquals(effects.Action.BattleSkillData?.EffectItemInfo, __instance) &&
                    __3?.Exists(effects.Evaded.Contains) == true)
                    __3 = __3.FindAll(role => !effects.Evaded.Contains(role));
            }
        }

        [HarmonyPatch(typeof(BattleRole), nameof(BattleRole.OnHit))]
        private static class SpecialDodgeOnHit
        {
            [ThreadStatic]
            private static BattleRole _resume;

            [HarmonyPriority(Priority.First)]
            private static bool Prefix(BattleRole __instance, BattleRole __0, int __1, DamageData __2,
                DamageAdditionalData __3, DamageSourceRecord __4, BattleSkillEffectLogData __5, UnityAction __6,
                ref Task __result)
            {
                if (ReferenceEquals(_resume, __instance))
                {
                    _resume = null;
                    return true;
                }
                SpecialDodgeEffects effects = SpecialEffects.Value;
                if (effects != null && effects.Action.Self == __0 && __3?.SourceType == EDamageSourceType.BattleSkill &&
                    effects.Evaded.Contains(__instance))
                {
                    __6?.Invoke();
                    __result = Task.CompletedTask;
                    return false;
                }
                ScriptedHit scripted = ScriptedDamage.Value;
                if (__3?.SourceType != EDamageSourceType.BattleSkill || scripted?.Matches(__0, __4) != true)
                    scripted = null;
                if (scripted == null && __3?.SourceType != EDamageSourceType.StrickBack) return true;
                if (!CanSpecialDodge(__instance, __0))
                {
                    scripted?.BreakChain(__instance);
                    return true;
                }
                __result = ResolveContact(__instance, __0, __1, __2, __3, __4, __5, __6, scripted);
                return false;
            }

            private static async Task ResolveContact(BattleRole defender, BattleRole attacker, int damage,
                DamageData damageData, DamageAdditionalData additional, DamageSourceRecord source,
                BattleSkillEffectLogData log, UnityAction callback, ScriptedHit scripted)
            {
                BattleFightContent fight = BattleHelper.FightContent;
                ScriptedHit previous = ScriptedDamage.Value;
                ScriptedDamage.Value = null;
                try
                {
                    bool evaded = await RollSpecialDodge(defender, attacker);
                    if (scripted != null)
                        ValennaPlugin.Instance.Report($"预知分段伤害闪避，技能 {source.BattleSkill?.Id ?? source.MagicSkill?.Id ?? 0}：" +
                            (evaded ? "成功" : "失败"));
                    if (evaded || BattleHelper.GameOptionIsBreak || !BattleHelper.IsInBattle ||
                        !ReferenceEquals(fight, BattleHelper.FightContent))
                    {
                        callback?.Invoke();
                        return;
                    }

                    scripted?.BreakChain(defender);
                    Task resolution;
                    _resume = defender;
                    try { resolution = defender.OnHit(attacker, damage, damageData, additional, source, log, callback); }
                    finally { _resume = null; }
                    await resolution;
                }
                finally { ScriptedDamage.Value = previous; }
            }
        }
    }
}
