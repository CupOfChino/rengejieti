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
        private sealed class SpecialDodgeRoll
        {
            internal DiceResultData Dice;
            internal bool Assisted;
            internal bool Evaded => Dice.Result.GetLevel() >= EDiceResult.Success.GetLevel();
        }

        private sealed class SpecialDodgeEffects
        {
            internal BattleActiveBehaviorData Action;
            internal readonly HashSet<BattleRole> Evaded = new HashSet<BattleRole>();
        }

        private static readonly AsyncLocal<SpecialDodgeEffects> SpecialEffects = new AsyncLocal<SpecialDodgeEffects>();
        private static readonly AsyncLocal<BattleActiveBehaviorData> NativeEffect = new();
        private static readonly AsyncLocal<ScriptedHit> ScriptedDamage = new();

        internal static bool SpecialDodgeRequestsNoHit(BattleRole attacker, BattleRole target) =>
            SpecialEffects.Value is SpecialDodgeEffects effects && effects.Action.Self == attacker && effects.Evaded.Contains(target);

        internal static bool IsCounterableAttack(BattleRole attacker)
        {
            if (ScriptedDamage.Value is { } scripted && scripted.Action.Self == attacker)
                return scripted.Counter != null;
            var action = ActiveAttack.Value?.Action;
            return action != null && action.Self == attacker && !ValennaHunt.IsExecution(action) && IsHostileAction(action);
        }

        private sealed class ScriptedHit
        {
            internal readonly BattleActiveBehaviorData Action;
            internal readonly BattleFightContent Fight = BattleHelper.FightContent;
            internal readonly LucioGuard.ScriptedCounter Counter;
            private readonly int _segmentCount;
            private readonly Dictionary<BattleRole, Task<Queue<SpecialDodgeRoll>>> _rolls = new();

            internal ScriptedHit(BattleActiveBehaviorData action, DirectDamageOption option)
            {
                Action = action;
                if (!ValennaHunt.IsExecution(action) && IsHostileAction(action)) Counter = new LucioGuard.ScriptedCounter(action);
                int count = option.DamageCount;
                if (option.UseBuffLayerCount)
                    count = action.Self.GetBuff(option.DamageCountBuffId)?.CurLayer ?? 1;
                else if (option.UseActiveCrazyTraitCount)
                    count = action.Self.Data?.Traits?.FindAll(trait => trait?.Config?.Type == ETraitType.Crazy &&
                        trait.CurrentState == ETraitState.Wake).Count ?? 1;
                _segmentCount = Math.Max(1, count);
            }

            internal bool HasRolls(BattleRole target) => _rolls.ContainsKey(target);

            internal async Task<SpecialDodgeRoll> TakeRoll(BattleRole target)
            {
                if (!_rolls.TryGetValue(target, out Task<Queue<SpecialDodgeRoll>> pending))
                    _rolls.Add(target, pending = RollDamageBatch(target));
                var rolls = await pending;
                return rolls.Count == 0 ? null : rolls.Dequeue();
            }

            private async Task<Queue<SpecialDodgeRoll>> RollDamageBatch(BattleRole target)
            {
                // 同一段伤害可能并发调用回调。先让调用方登记批次，再开始扣层掷骰。
                await Task.Yield();
                var rolls = new Queue<SpecialDodgeRoll>();
                if (Fight != BattleHelper.FightContent || !CanSpecialDodge(target, Action.Self)) return rolls;

                var display = new List<DiceResultData>();
                for (int i = 0; i < _segmentCount; i++)
                {
                    SpecialDodgeRoll roll = await PrepareSpecialDodge(target, Action.Self, spendCharge: true, declared: true);
                    rolls.Enqueue(roll);
                    if (roll != null) display.Add(roll.Dice);
                }
                await ShowSpecialDodgeDice(display);
                return rolls;
            }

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
            private static void Prefix(DirectDamageOption __instance, BattleActiveBehaviorData __0,
                out (bool Entered, ScriptedHit Previous) __state)
            {
                __state = (true, ScriptedDamage.Value);
                ScriptedDamage.Value = BattleHelper.IsInBattle && __0?.Self != null &&
                    !ReferenceEquals(__0, NativeEffect.Value) && !ValennaHunt.IsExecution(__0)
                    ? new ScriptedHit(__0, __instance) : null;
            }

            private static void Postfix(ref Task __result)
            {
                if (ScriptedDamage.Value?.Counter is { } counter) __result = counter.CloseAfter(__result);
            }

            private static void Finalizer((bool Entered, ScriptedHit Previous) __state)
            {
                if (__state.Entered) ScriptedDamage.Value = __state.Previous;
            }
        }

        private static bool IsThrowAction(BattleActiveBehaviorData action) => action.ActionType == EBattleActionType.Throw;

        internal static bool IsHostileAction(BattleActiveBehaviorData action)
        {
            if (action.MagicData?.Config is { } magic)
                return magic.Type is not (EMagicType.Defence or EMagicType.Gain) &&
                    (magic.Type == EMagicType.Attack || magic.NeedDamage ||
                        action.TargetSelectType is ETargetSelect.Enemy_Single or ETargetSelect.Enemy_All or ETargetSelect.Enemy_Random);
            return IsThrowAction(action) || action.IsAttackAction || action.BattleSkillData?.Config?.NeedDamage == true;
        }

#if DEP_CURRENT
        [HarmonyPatch(typeof(DamageData), nameof(DamageData.Play),
            new[] { typeof(BattleRole), typeof(List<BattleRole>), typeof(EventModifier), typeof(bool), typeof(bool),
                typeof(Game.SkillData.BattleSkillData), typeof(IReadOnlyList<BattleRole>), typeof(EventModifier), typeof(EventModifier), typeof(EventModifier), typeof(IReadOnlyList<BattleRole>) })]
#else
        [HarmonyPatch(typeof(DamageData), nameof(DamageData.Play),
            new[] { typeof(BattleRole), typeof(List<BattleRole>), typeof(EventModifier), typeof(bool), typeof(bool) })]
#endif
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

                EventModifier callback = scripted?.Counter?.Wrap(__1, __2) ?? __2;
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
            !LucioGuard.HasCounterPriority(defender, attacker) &&
            !IsOverheated(defender) && defender.GetBuff(StrikeProfiles.EyeChargeId) is BuffData eye &&
            !eye.DisableBuff && eye.CurLayer >= ValennaBossBattle.EyeCost(defender);

        // 直接追加伤害时，原版传入 ignorePursueCheck。目标骰列表仍保留上一击的骰子。
        private static bool HasNativeDodge(BattleRole target, List<DiceResultData> targetDices, bool directFollowUp) =>
            !directFollowUp && targetDices?.Exists(dice => dice?.Role == target && IsDodge(dice)) == true;

        private static async Task<SpecialDodgeRoll> PrepareSpecialDodge(BattleRole defender, BattleRole attacker,
            bool spendCharge, bool declared = false)
        {
            if (LucioGuard.HasCounterPriority(defender, attacker)) return null;
            bool assisted = CanSpecialDodge(defender, attacker);
            // 同一批已经开始的闪避照常掷完。耗尽后按普通闪避及过热惩罚结算。
            if (!assisted && (!declared || !BattleHelper.IsInBattle || BattleHelper.GameOptionIsBreak ||
                !CanDefend(defender))) return null;

            var dice = new DiceResultData
            {
#if DEP_CURRENT
                Key = defender.Key,
#else
                Role = defender,
#endif
                CheckType = EDiceValueType.ExtraAttr,
                CheckId = (int)ERoleExtraAttribute.Dodge,
                OriginExtraAttr = ERoleExtraAttribute.Dodge,
                CheckNameKey = ERoleExtraAttribute.Dodge.GetLocalizationKeyData()
            };
            var state = new Defence
            {
                RollEyeReady = assisted,
                RollOverheated = IsOverheated(defender),
                RollRangeBonus = CheckBonus(defender, withPrescience: assisted),
                RollDedicatedCharge = EyeCharge(defender),
                PendingRoll = dice
            };
            var detail = new CheckDetailAdditionalData();
            dice.CheckValue = Mathf.Clamp(BattleHelper.GetFinalCheckValue(defender, dice.CheckType, dice.CheckId, detail),
                dice.MinCheckValue, dice.MaxCheckValue);
            if (dice.CheckValue <= 0) return null;

            if (assisted)
            {
                BuffData eye = defender.GetBuff(StrikeProfiles.EyeChargeId);
                int before = eye.CurLayer;
                state.RollReward = AssistedDodgeReward(before, dedicatedEye: true);
                if (spendCharge)
                {
                    await SpendEye(defender, eye);
                    ValennaPlugin.Instance.Report($"预知眼 {before}→{Math.Max(eye.CurLayer, 0)} 层，特殊闪避 +{state.RollReward} 奖励骰");
                }
            }

            DodgeRolls.Add(dice, state);
            try { await BattleHelper.UpdateDiceResultData(new List<DiceResultData> { dice }); }
            finally { state.ClearRoll(); }
            return new SpecialDodgeRoll { Dice = dice, Assisted = assisted };
        }

        private static async Task ShowSpecialDodgeDice(List<DiceResultData> dice)
        {
            if (dice.Count == 0 || !BattleHelper.IsInBattle || BattleHelper.GameOptionIsBreak ||
                !PrefabSingleton<UIBattlePanel>.HasInstance) return;
            var panel = PrefabSingleton<UIBattlePanel>.Instance;
            if (dice.Count == 1)
            {
                await panel.PlayDiceAnim(dice[0]);
                return;
            }

#if DEP_CURRENT
            var batch = dice.ConvertAll(roll => new BattleDiceData(isEnemyDice: true, targetData: roll));
#else
            var batch = dice.ConvertAll(roll => new BattleDiceData(isEnemy: true, target: roll));
#endif
            await panel.CreateDiceElement(batch);
            foreach (DiceResultData roll in dice) panel.RemoveDiceElement(null, roll.Role);
        }

        private static async Task<bool> FinishSpecialDodge(BattleRole defender, BattleRole attacker, SpecialDodgeRoll roll)
        {
            if (roll == null || !BattleHelper.IsInBattle || BattleHelper.GameOptionIsBreak) return false;
            if (roll.Assisted)
            {
                PrescienceDisplay display = PrescienceDisplay.Show(defender, attacker, minimumPoseTime: 0.5f);
                var mark = display == null ? default : new MarkLifetime(display);
                if (roll.Evaded) display?.Confirm();
                mark.Fade();
                ValennaEventAudio.PlayDodge(defender, roll.Evaded);
            }
            if (!roll.Evaded) return false;
            await AcceleratedFuture.Grant(defender, startedWithEyeReady: roll.Assisted);
            await ValennaKit.RewardDodge(defender);
            return true;
        }

        private static async Task<SpecialDodgeRoll> RollSingleDodge(BattleRole defender, BattleRole attacker)
        {
            SpecialDodgeRoll roll = await PrepareSpecialDodge(defender, attacker, spendCharge: true);
            if (roll != null) await ShowSpecialDodgeDice(new List<DiceResultData> { roll.Dice });
            return roll;
        }

        [HarmonyPatch(typeof(UIBattlePanel), nameof(UIBattlePanel.CreateDiceElement))]
        private static class ShowDodgeWithAttackBatch
        {
            [ThreadStatic] private static bool _resume;

            private static bool Prefix(UIBattlePanel __instance, List<BattleDiceData> __0, bool __1, ref Task __result)
            {
                IncomingAttack watch = ActiveAttack.Value;
                if (_resume || __1 || watch == null || watch.Fight != BattleHelper.FightContent ||
                    __0?.Exists(entry => CanSupplement(watch.Action, entry)) != true ||
                    ValennaHunt.IsExecution(watch.Action)) return true;

                __result = PrepareBatch(__instance, __0, watch);
                return false;
            }

            private static bool CanSupplement(BattleActiveBehaviorData action, BattleDiceData entry) =>
                entry?.SelfData?.Role == action.Self && entry.TargetData is { IsNoRoll: true } target &&
                CanSpecialDodge(target.Role, action.Self);

            private static async Task PrepareBatch(UIBattlePanel panel, List<BattleDiceData> entries, IncomingAttack watch)
            {
                watch.BatchedDodges.Clear();
                foreach (BattleDiceData entry in entries.FindAll(item => CanSupplement(watch.Action, item)))
                {
                    BattleRole defender = entry.TargetData.Role;
                    bool attackHit = entry.BattleDiceResult.GetLevel() >= EDiceResult.Success.GetLevel();
                    SpecialDodgeRoll roll = await PrepareSpecialDodge(defender, watch.Action.Self,
                        spendCharge: attackHit, declared: true);
                    if (roll == null) continue;
                    entry.TargetData = roll.Dice;
                    if (!attackHit) continue;
                    if (!watch.BatchedDodges.TryGetValue(defender, out Queue<SpecialDodgeRoll> queue))
                        watch.BatchedDodges.Add(defender, queue = new Queue<SpecialDodgeRoll>());
                    queue.Enqueue(roll);
                }

                Task display;
                _resume = true;
                try { display = panel.CreateDiceElement(entries); }
                finally { _resume = false; }
                await display;
            }
        }

        [HarmonyPatch(typeof(BattleActiveBehaviorData), nameof(BattleActiveBehaviorData.ActionEffectProcess))]
        private static class SpecialDodgeAction
        {
            [ThreadStatic]
            private static BattleActiveBehaviorData _resume;

            [HarmonyPriority(Priority.First)]
#if DEP_CURRENT
            private static bool Prefix(BattleActiveBehaviorData __instance, EDiceResult __0, List<BattleRole> __1,
                bool __2, bool __3, UnityAction __4, bool __5, ParamTransmitionData __6, bool __7,
                List<BattleAttackTargetRoute> __8, bool __9, List<DiceResultData> ____targetDices, ref Task __result)
#else
            private static bool Prefix(BattleActiveBehaviorData __instance, EDiceResult __0, List<BattleRole> __1,
                bool __2, bool __3, UnityAction __4, bool __5, ParamTransmitionData __6, bool __7,
                List<DiceResultData> ____targetDices, ref Task __result)
#endif
            {
                if (ReferenceEquals(_resume, __instance))
                {
                    _resume = null;
                    return true;
                }

                if (__0.GetLevel() < EDiceResult.Success.GetLevel() || __1 == null ||
                    !Attacks.TryGetValue(__instance, out IncomingAttack watch) || !IsHostileAction(__instance) ||
                    ValennaHunt.IsExecution(__instance)) return true;

                var candidates = new List<BattleRole>();
                // 只有分段事件有伤害的技能，也会走一次空的原生成功回调。
                bool emptySuccess = __0 == EDiceResult.Success && !IsThrowAction(__instance) &&
                    __instance.BattleSkillData?.Config is { NeedDamage: false, NeedDice: false } &&
                    !__instance.HaveTriggerEffect(EBattleSkillTrigger.DiceSuccess);
                foreach (BattleRole target in __1)
                {
                    bool prepared = !__7 && target != null && watch.BatchedDodges.TryGetValue(target, out var queue) && queue.Count > 0;
                    if (candidates.Contains(target) || (!prepared && !CanSpecialDodge(target, __instance.Self)) ||
                        (__instance.TargetSelectType == ETargetSelect.Enemy_Single &&
                            !target.CheckCanBeSelectedAsTarget(__instance.Self)) ||
                        (__instance.MagicData != null && target.HaveRoleTag(ERoleTag.MagicImmu)) ||
                        HasNativeDodge(target, ____targetDices, __7)) continue;
                    if (emptySuccess && watch.Defenders.TryGetValue(target, out Defence state) &&
                        state.HasScriptedDamage) continue;
                    candidates.Add(target);
                }

                if (candidates.Count == 0 && SpecialEffects.Value?.Action != __instance) return true;
#if DEP_CURRENT
                __result = ResolveAction(watch, __0, __1, candidates, __2, __3, __4, __5, __6, __7, __8, __9);
#else
                __result = ResolveAction(watch, __0, __1, candidates, __2, __3, __4, __5, __6, __7);
#endif
                return false;
            }

            private static async Task ResolveAction(IncomingAttack watch, EDiceResult result, List<BattleRole> targets,
                List<BattleRole> candidates, bool offhand, bool aoe, UnityAction callback, bool pursue,
#if DEP_CURRENT
                ParamTransmitionData data, bool ignorePursue, List<BattleAttackTargetRoute> routes, bool noRoll)
#else
                ParamTransmitionData data, bool ignorePursue)
#endif
            {
                BattleActiveBehaviorData action = watch.Action;
                var effects = new SpecialDodgeEffects { Action = action };
                bool canCounter = action.IsAttackAction && CanCounterAction(action);
                foreach (BattleRole defender in candidates)
                {
                    Defence state = watch.For(defender);
                    SpecialDodgeRoll roll = !ignorePursue && watch.BatchedDodges.TryGetValue(defender, out var queue) &&
                        queue.Count > 0 ? queue.Dequeue() : await RollSingleDodge(defender, action.Self);
                    bool evaded = ReferenceEquals(watch.Fight, BattleHelper.FightContent) &&
                        await FinishSpecialDodge(defender, action.Self, roll);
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
#if DEP_CURRENT
                try { resolution = action.ActionEffectProcess(result, targets, offhand, aoe, callback, pursue, data, ignorePursue, routes, noRoll); }
#else
                try { resolution = action.ActionEffectProcess(result, targets, offhand, aoe, callback, pursue, data, ignorePursue); }
#endif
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
#if DEP_CURRENT
            private static bool Prefix(BattleRole __instance, BattleRole __0, int __1, DamageData __2,
                DamageAdditionalData __3, DamageSourceRecord __4, BattleSkillEffectLogData __5, UnityAction __6,
                BattleSettlementContext __7, int __8, bool __9, ref Task __result)
#else
            private static bool Prefix(BattleRole __instance, BattleRole __0, int __1, DamageData __2,
                DamageAdditionalData __3, DamageSourceRecord __4, BattleSkillEffectLogData __5, UnityAction __6,
                ref Task __result)
#endif
            {
                if (ReferenceEquals(_resume, __instance))
                {
                    _resume = null;
                    return true;
                }
                if (__4?.BattleSkill?.Id == StrikeProfiles.ExecutionId) return true;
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
                if (scripted?.HasRolls(__instance) != true && !CanSpecialDodge(__instance, __0))
                {
                    scripted?.BreakChain(__instance);
                    return true;
                }
#if DEP_CURRENT
                __result = ResolveContact(__instance, __0, __1, __2, __3, __4, __5, __6, scripted, __7, __8, __9);
#else
                __result = ResolveContact(__instance, __0, __1, __2, __3, __4, __5, __6, scripted);
#endif
                return false;
            }

            private static async Task ResolveContact(BattleRole defender, BattleRole attacker, int damage,
                DamageData damageData, DamageAdditionalData additional, DamageSourceRecord source,
#if DEP_CURRENT
                BattleSkillEffectLogData log, UnityAction callback, ScriptedHit scripted,
                BattleSettlementContext context, int skillId, bool monsterSkill)
#else
                BattleSkillEffectLogData log, UnityAction callback, ScriptedHit scripted)
#endif
            {
                BattleFightContent fight = BattleHelper.FightContent;
                ScriptedHit previous = ScriptedDamage.Value;
                ScriptedDamage.Value = null;
                try
                {
                    SpecialDodgeRoll roll = scripted != null ? await scripted.TakeRoll(defender) :
                        await RollSingleDodge(defender, attacker);
                    bool evaded = ReferenceEquals(fight, BattleHelper.FightContent) &&
                        await FinishSpecialDodge(defender, attacker, roll);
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
#if DEP_CURRENT
                    try { resolution = defender.OnHit(attacker, damage, damageData, additional, source, log, callback, context, skillId, monsterSkill); }
#else
                    try { resolution = defender.OnHit(attacker, damage, damageData, additional, source, log, callback); }
#endif
                    finally { _resume = null; }
                    await resolution;
                }
                finally { ScriptedDamage.Value = previous; }
            }
        }
    }
}
