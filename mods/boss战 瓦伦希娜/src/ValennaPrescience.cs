using CustomBattleBg.Status;
using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using Game;
using GamePlayEvent;
using Game.SkillData;
using HarmonyLib;
using MOD;
using UnityEngine;

namespace ValennaBattle
{
    internal static partial class ValennaPrescience
    {
        private static readonly Dictionary<BattleActiveBehaviorData, IncomingAttack> Attacks =
            new Dictionary<BattleActiveBehaviorData, IncomingAttack>();
        private static readonly ConditionalWeakTable<DiceResultData, Defence> DodgeRolls =
            new ConditionalWeakTable<DiceResultData, Defence>();
        private static readonly AsyncLocal<IncomingAttack> ActiveAttack = new AsyncLocal<IncomingAttack>();

        internal static bool IsClashFollowThrough(BattleActiveBehaviorData action, BattleRole target, EDiceResult result)
        {
            if (result is not (EDiceResult.Fail or EDiceResult.GreatFail) || !StrikeSequence.CanHit(target) ||
                target.IsRemoved || !target.CheckCanBeSelectedAsTarget(action.Self) ||
                !Attacks.TryGetValue(action, out var watch) || !watch.LostClashes.Contains(target)) return false;
            return action.BattleSkillData?.Id switch
            {
                885126 or 885128 => ValennaPlugin.HasPalermo(action.Self),
                LucioActions.Deer => LucioShows.IsFighter(action.Self),
                _ => false
            };
        }

        private sealed class FollowThrough
        {
            internal BattleActiveBehaviorData Action;
            internal EDiceResult Result;
            internal readonly List<BattleRole> Targets = new();
        }

        private static readonly AsyncLocal<FollowThrough> PendingFollowThrough = new();

        internal static (BattleRole Target, EDiceResult Result) GetClashFollowThrough(BattleActiveBehaviorData action) =>
            PendingFollowThrough.Value is FollowThrough hit && hit.Action == action
                ? (hit.Targets[0], hit.Result) : (null, EDiceResult.None);

        [HarmonyPatch(typeof(BattleActiveBehaviorData), nameof(BattleActiveBehaviorData.ActionEffectProcess))]
        private static class FollowThroughMiss
        {
            private static void Prefix(BattleActiveBehaviorData __instance, EDiceResult __0, List<BattleRole> __1,
                out FollowThrough __state)
            {
                __state = PendingFollowThrough.Value;
                PendingFollowThrough.Value = null;
                if (__instance.BattleSkillData?.Id is not (885126 or 885128 or LucioActions.Deer) || __1 == null) return;
                FollowThrough hit = null;
                foreach (BattleRole role in __1)
                    if (IsClashFollowThrough(__instance, role, __0))
                        (hit ??= new FollowThrough { Action = __instance, Result = __0 }).Targets.Add(role);
                PendingFollowThrough.Value = hit;
            }

            private static void Finalizer(FollowThrough __state) => PendingFollowThrough.Value = __state;
        }

#if DEP_CURRENT
        // 掷骰成功仍可能被预知眼改为闪避。只把本招的 MISS 移到第一段接触帧。
        private sealed class AttackRoll
        {
            internal BattleActiveBehaviorData Action;
            internal List<BattleRole> Targets;
            internal readonly HashSet<BattleRole> Dodged = new();
            internal BattleRole MissTarget(EDiceResult result) => Targets.Find(t =>
                LucioBattle.IsPresent(t) && t.IsAlly != Action.Self.IsAlly &&
                (result.GetLevel() < EDiceResult.Success.GetLevel() || Dodged.Contains(t)));
        }
        private static readonly AsyncLocal<AttackRoll> Resolving = new();

        // 解鹿和解象保留败北追击，处置保留必中。
        private static bool CanMiss(BattleActiveBehaviorData action) =>
            action.BattleSkillData?.Id is 885121 or 885124 or StrikeProfiles.RabbitId or 885127 &&
            ValennaPlugin.HasPalermo(action.Self);

        internal static BattleRole MissTarget(BattleActiveBehaviorData action, EDiceResult result) =>
            Resolving.Value is AttackRoll roll && roll.Action == action && CanMiss(action)
                ? roll.MissTarget(result) : null;

        internal static void ShowStrikeMiss(BattleRole target)
        {
            var model = target.Model;
            if (model == null) return;
            var current = Resolving.Value;
            Resolving.Value = null;
            try
            {
                model.PlayModelAnim("Dodge");
                model.Hud?.ShowMissTip(model.transform);
            }
            finally { Resolving.Value = current; }
        }

        [HarmonyPatch(typeof(BattleActiveBehaviorData), "ResolveForcedDodgesBeforeAttackEffect")]
        private static class ForcedMiss
        {
            private static void Postfix(BattleActiveBehaviorData __instance,
                ref Task<List<BeforeAttackEffectOnTargetContext>> __result)
            {
                if (Resolving.Value is AttackRoll roll && roll.Action == __instance)
                    __result = Observe(__result, roll);
            }

            private static async Task<List<BeforeAttackEffectOnTargetContext>> Observe(
                Task<List<BeforeAttackEffectOnTargetContext>> prior, AttackRoll roll)
            {
                var contexts = await prior;
                if (contexts != null)
                    foreach (var c in contexts)
                    {
                        if (c?.IsForcedDodge != true) continue;
                        if (c.OriginalTarget != null) roll.Dodged.Add(c.OriginalTarget);
                        if (c.ResolvedTarget != null) roll.Dodged.Add(c.ResolvedTarget);
                    }
                return contexts;
            }
        }

        [HarmonyPatch(typeof(BattleActiveBehaviorData), nameof(BattleActiveBehaviorData.ActionEffectProcess))]
        private static class ContactResult
        {
            private static void Prefix(BattleActiveBehaviorData __instance, EDiceResult __0, List<BattleRole> __1,
                bool __5, out AttackRoll __state)
            {
                __state = Resolving.Value;
                Resolving.Value = null;
                if (__5 || __0 == EDiceResult.None || __1 == null || __1.Count == 0) return;
                int id = __instance.BattleSkillData?.Id ?? 0;
                if (!(VergiliusRules.IsMove(id) && ValennaBossBattle.IsGuide(__instance.Self)) &&
                    !(LucioShows.IsAttackSkill(id) && LucioShows.IsFighter(__instance.Self)) && !CanMiss(__instance)) return;
                var roll = new AttackRoll { Action = __instance, Targets = new List<BattleRole>(__1) };
                if (SpecialEffects.Value?.Action == __instance)
                    roll.Dodged.UnionWith(SpecialEffects.Value.Evaded);
                Resolving.Value = roll;
            }

            private static void Postfix(BattleActiveBehaviorData __instance, EDiceResult __0, bool __runOriginal, ref Task __result)
            {
                var roll = Resolving.Value;
                if (!__runOriginal || roll?.Action != __instance) return;
                Resolving.Value = null;
                __result = ApplyResult(__result, roll, __0);
            }
            private static async Task ApplyResult(Task prior, AttackRoll roll, EDiceResult result)
            {
                await prior;
                if (BattleHelper.GameOptionIsBreak || !BattleHelper.IsInBattle) return;
                // 部分原生失败路径跳过 DiceFail 事件。与事件内出招共用同一 Played 标记。
                if (CanMiss(roll.Action))
                {
                    if (roll.MissTarget(result) is BattleRole target)
                        await ValennaPlugin.PlayMiss(roll.Action, target, result);
                }
                else if (VergiliusRules.IsMove(roll.Action.BattleSkillData?.Id ?? 0))
                    await VergiliusAttack.Resolve(roll.Action, result, roll.Targets, roll.Dodged);
                else
                    await LucioAttack.Resolve(roll.Action, result, roll.Targets, roll.Dodged);
            }
            private static void Finalizer(AttackRoll __state) => Resolving.Value = __state;
        }
#endif

        [HarmonyPatch(typeof(HUDElement), nameof(HUDElement.ShowMissTip))]
        private static class SkipFalseMiss
        {
            private static bool Prefix(HUDElement __instance) =>
#if DEP_CURRENT
                Resolving.Value?.Targets.Exists(role => role?.Model?.Hud == __instance) != true &&
#endif
                PendingFollowThrough.Value?.Targets.Exists(role => role.Model?.Hud == __instance) != true;
        }

        private static int ChargeId(BattleRole role) => ValennaEyeEquipment.UsesImperfectEye(role)
            ? StrikeProfiles.ImperfectEyeChargeId : StrikeProfiles.EyeChargeId;

        private static int OverheatId(BattleRole role) => ValennaEyeEquipment.UsesImperfectEye(role)
            ? StrikeProfiles.ImperfectEyeOverheatId : StrikeProfiles.EyeOverheatId;

        internal static bool IsOverheated(BattleRole role) =>
            role?.Data?.BuffList != null && role.GetBuff(OverheatId(role)) is BuffData status &&
            !status.DisableBuff;

        private static int EyeCharge(BattleRole role)
        {
            if (!ValennaEyeEquipment.HasEquippedEye(role) || role.Data.BuffList == null || IsOverheated(role)) return 0;
            BuffData eye = role.GetBuff(ChargeId(role));
            return eye == null || eye.DisableBuff || eye.CurLayer <= 0 ? 0 : Math.Min(eye.CurLayer, StrikeProfiles.MaxEyeCharge);
        }

        private static int CheckBonus(BattleRole role, bool withPrescience = false)
        {
            int bonus = AcceleratedFuture.RangeBonus(role);
            int layers = EyeCharge(role);
            if (layers == 0) return bonus;
            return bonus + (withPrescience && ValennaEyeEquipment.IsWorn(role) &&
                ValennaEyeEquipment.HasPrescience(role) ? 2 * layers : layers);
        }

        internal static async Task InstallEye(BattleRole role)
        {
            if (!ValennaEyeEquipment.HasEquippedEye(role) || role.Data.BuffList == null || role.IsDeath) return;
            int chargeId = ChargeId(role);
            if (role.GetBuff(chargeId) == null && role.GetBuff(OverheatId(role)) == null)
                await role.AddBuff(role, chargeId, showChangeTip: false);
        }

        internal static async Task RestoreEye(BattleRole role)
        {
            if (!ValennaEyeEquipment.HasEquippedEye(role) || role.Data.BuffList == null) return;
            int chargeId = ChargeId(role);
            int overheatId = OverheatId(role);
            BuffData overheat = role.GetBuff(overheatId);
            if (overheat != null)
            {
                bool firstOverheatRound = overheat.CurLayer == 0;
                await overheat.ChangeLayer(role, StrikeProfiles.OverheatRecovery);
                if (firstOverheatRound && overheat.CurLayer == StrikeProfiles.OverheatRecovery &&
                    ValennaEyeEquipment.IsWorn(role))
                    ValennaEventAudio.PlayOverheat(role);
                if (overheat.CurLayer >= StrikeProfiles.MaxEyeCharge)
                {
                    if (role.GetBuff(chargeId) == null)
                        await role.AddBuff(role, chargeId, showChangeTip: false);
                    if (role.GetBuff(chargeId) != null)
                        await role.RemoveBuff(overheatId, showChangeTip: false);
                }
                return;
            }

            BuffData eye = role.GetBuff(chargeId);
            if (eye != null)
                await eye.ChangeLayer(role, StrikeProfiles.ChargeRecovery);
        }

        private static bool CanDefend(BattleRole role) => CanTrackDodge(role) && ValennaEyeEquipment.IsWorn(role);

        private static bool CanTrackDodge(BattleRole role) => StrikeSequence.CanHit(role) && !role.IsUnableAct &&
            (ValennaEyeEquipment.HasEquippedEye(role) || ValennaEyeEquipment.HasPrescience(role));

        private static async Task SpendEye(BattleRole role, BuffData eye, bool receivedHit = false)
        {
            int cost = ValennaBossBattle.EyeCost(role, receivedHit);
            if (cost == 0) return;
            await eye.ChangeLayer(role, -Math.Min(cost, eye.CurLayer));
            int overheatId = OverheatId(role);
            if (eye.CurLayer <= 0 && role.GetBuff(overheatId) == null)
                await role.AddBuff(role, overheatId, showChangeTip: false);
        }

        private static int AssistedDodgeReward(int charge, bool dedicatedEye) =>
            dedicatedEye || charge >= StrikeProfiles.DoubleDodgeRewardCharge ? 2 : 1;

        private static bool IsDodge(DiceResultData dice) => dice != null && !dice.IsNoRoll &&
            dice.CheckType == EDiceValueType.ExtraAttr && dice.CheckId == (int)ERoleExtraAttribute.Dodge;

        private static bool IsOrdinaryOpposedRoll(DiceResultData dice)
        {
            var rolls = StatusDice.Current;
            if (dice.IsSkillCompareDice || rolls == null || rolls.Count < 2) return false;
            var attack = rolls[0];
            var action = ActiveAttack.Value?.Action;
            if (action?.Self != attack?.Role || action == null) action = attack?.Role?.CurrentBehaviourData;
            if (attack == null || attack.IsNoRoll || action?.IsRunning != true ||
                !ReferenceEquals(action.RollDice, attack) || ValennaHunt.IsExecution(action) || !IsHostileAction(action)) return false;
            bool attacking = ReferenceEquals(dice, attack);
            return rolls.Exists(defence => defence?.Role != null && !defence.IsSkillCompareDice &&
                (IsDodge(defence) || LucioGuard.IsMeasuredDefence(defence)) && defence.Role.IsAlly != attack.Role.IsAlly && action.Targets.Contains(defence.Role) &&
                (attacking || ReferenceEquals(dice, defence)));
        }

        // 明示对抗既有同批掷出的双方骰，也有援护拿先前的攻击骰作比较的情形。
        private static bool HasClashOpponent(BattleRole role, List<DiceResultData> rolls) =>
            rolls?.Exists(die => die?.Role != null && die.Role != role && !die.IsNoRoll &&
                die.CheckType != EDiceValueType.None) == true ||
            rolls?.Exists(die => die?.Role == role && LucioGuard.OpponentOf(die) != null) == true;

        private static bool IsAttackContact(DamageAdditionalData data) =>
            data?.SourceType is not (EDamageSourceType.Buff or EDamageSourceType.DamageAttrInteraction);

        private static bool AttackThreatens(int attackLevel, int requiredLevel, int successLevel, bool automatic) =>
            automatic || attackLevel >= Math.Max(successLevel, requiredLevel);

        private static bool CanCounterAction(BattleActiveBehaviorData action) =>
            !IsThrowAction(action) && action.MagicData == null && action.BattleSkillData?.Id != StrikeProfiles.ExecutionId;

        private sealed class Defence
        {
            internal int Bonus;
            internal bool Evaded;
            internal bool Incomplete;
            internal bool HasScriptedDamage;
            internal int Contacts;
            internal DiceResultData PendingRoll;
            internal bool RollOverheated;
            internal bool RollEyeReady;
            internal bool RollWasOpposed;
            internal int RollRangeBonus;
            internal int RollDedicatedCharge;
            internal int RollReward;
            internal bool VoiceEligible;
            internal EDiceResult VoiceAttackRoll;
            internal EDiceResult VoiceDodgeRoll;
            internal MarkLifetime Mark;

            // 同一行动可先掷多段再逐段落地。仅保存该次闪避所用的骰面与标记，共享计数仍留在本体。
            internal Defence Snapshot() => (Defence)MemberwiseClone();

            internal void RestoreRoll(Defence roll)
            {
                PendingRoll = roll.PendingRoll;
                RollEyeReady = roll.RollEyeReady;
                RollWasOpposed = roll.RollWasOpposed;
                VoiceEligible = roll.VoiceEligible;
                VoiceAttackRoll = roll.VoiceAttackRoll;
                VoiceDodgeRoll = roll.VoiceDodgeRoll;
                Mark = roll.Mark;
            }

            internal bool FullyEvaded => Evaded && !Incomplete;

            internal void BreakChain()
            {
                Incomplete = true;
                Bonus = 0;
            }

            internal void ClearRoll()
            {
                if (PendingRoll != null && DodgeRolls.TryGetValue(PendingRoll, out Defence owner) &&
                    ReferenceEquals(owner, this)) DodgeRolls.Remove(PendingRoll);
                PendingRoll = null;
            }
        }

        private readonly struct MarkLifetime
        {
            internal readonly PrescienceDisplay Display;
            private readonly int _revision;

            internal MarkLifetime(PrescienceDisplay display)
            {
                Display = display;
                _revision = display.Revision;
            }

            internal void Fade()
            {
                if (Display != null) Display.StartFade(_revision);
            }
        }

        private sealed class IncomingAttack
        {
            internal readonly AcceleratedFuture.AttackUse Future;
            internal readonly BattleActiveBehaviorData Action;
            internal readonly IncomingAttack Previous;
            internal readonly BattleFightContent Fight = BattleHelper.FightContent;
            internal bool AttackExecuted;
            internal Task Resolution = Task.CompletedTask;
            internal readonly Dictionary<BattleRole, Defence> Defenders =
                new Dictionary<BattleRole, Defence>();
            internal readonly Dictionary<DiceResultData, Defence> Deferred = new();
            internal readonly Dictionary<BattleRole, Queue<SpecialDodgeRoll>> BatchedDodges = new();
            internal readonly HashSet<BattleRole> LostClashes = new();
            private readonly Dictionary<BattleRole, int> _heartDamage = new();

            internal int HeartDamage(BattleRole target)
            {
                if (!_heartDamage.TryGetValue(target, out int bonus))
                    _heartDamage.Add(target, bonus = ValennaHeart.SpeedDamagePerMille(Action.Self, target));
                return bonus;
            }
            internal readonly Dictionary<DiceResultData, EBattleDefenceType> OriginalDefence =
                new Dictionary<DiceResultData, EBattleDefenceType>();

            internal IncomingAttack(BattleActiveBehaviorData action, AcceleratedFuture.AttackUse future)
            {
                Action = action;
                Future = future;
                Previous = ActiveAttack.Value;
                if (action.Targets != null)
                    foreach (BattleRole target in action.Targets)
                        if (target?.Data != null) HeartDamage(target);
            }

            internal Defence For(BattleRole role)
            {
                if (!Defenders.TryGetValue(role, out Defence state))
                    Defenders.Add(role, state = new Defence());
                return state;
            }

            internal void RestoreDefence(DiceResultData dice)
            {
                if (!OriginalDefence.TryGetValue(dice, out EBattleDefenceType previous)) return;
                BattleDefenceData defence = dice.Role?.CurrentDefenceData;
                if (defence != null && ReferenceEquals(defence.RollDice, dice) &&
                    defence.DefenceType == EBattleDefenceType.DodgeOnly)
                    defence.DefenceType = previous;
            }
        }

#if DEP_CURRENT
        [HarmonyPatch(typeof(BattleActiveBehaviorData), nameof(BattleActiveBehaviorData.Run),
            new[] { typeof(System.Action<BattleActiveBehaviorData>) })]
#else
        [HarmonyPatch(typeof(BattleActiveBehaviorData), nameof(BattleActiveBehaviorData.Run))]
#endif
        private static class AttackWindow
        {
            private static void Prefix(BattleActiveBehaviorData __instance, out IncomingAttack __state)
            {
                __state = null;
                if (!BattleHelper.IsInBattle || Attacks.ContainsKey(__instance)) return;

                ValennaHunt.BeginAttack(__instance.Self);
                AcceleratedFuture.AttackUse future = AcceleratedFuture.BeginAttack(__instance);
                if (future == null && !IsHostileAction(__instance)) return;

                __state = new IncomingAttack(__instance, future);
                Attacks.Add(__instance, __state);
                ActiveAttack.Value = __state;
            }

            private static void Postfix(BattleActiveBehaviorData __instance, IncomingAttack __state, ref Task __result)
            {
                if (__state == null) return;
                ActiveAttack.Value = __state.Previous;
                __result = Finish(__result, __instance, __state);
            }

            private static async Task Finish(Task original, BattleActiveBehaviorData action, IncomingAttack watch)
            {
                try
                {
                    await original;
                    // 原版的部分分组用回调计数推进，不会等待此处追加的效果任务。
                    await watch.Resolution;
                }
                finally
                {
                    Attacks.Remove(action);
                    foreach (DiceResultData dice in watch.OriginalDefence.Keys)
                        watch.RestoreDefence(dice);
                    foreach (Defence defence in watch.Defenders.Values)
                    {
                        defence.ClearRoll();
                        defence.Mark.Fade();
                    }
                }

                if (!action.IsCompleted || BattleHelper.GameOptionIsBreak ||
                    !BattleHelper.IsInBattle || !ReferenceEquals(watch.Fight, BattleHelper.FightContent)) return;
                try
                {
                    if (watch.AttackExecuted && watch.Future != null)
                        await AcceleratedFuture.Clear(action.Self);

                    if (!CanCounterAction(action)) return;

                    foreach (var entry in watch.Defenders)
                    {
                        BattleRole defender = entry.Key;
                        Defence result = entry.Value;
                        BattleRole attacker = action.Self;
                        if (!result.FullyEvaded || !CanDefend(defender) ||
                            !ValennaEyeEquipment.HasPrescience(defender) ||
                            !StrikeSequence.CanHit(attacker) || !BattleHelper.IsInBattle)
                            continue;

                        BattleSkillData skill = defender.Data.BattleSkills?.Find(item =>
                            item?.Id == StrikeProfiles.RabbitId && item.Config != null);
                        if (skill == null)
                        {
#if DEP_CURRENT
                            var definition = await Singleton<ResManager>.Instance.Data.CharacterBattleSkillData.GetConfigByAsync(
                                StrikeProfiles.RabbitId);
#else
                            var definition = Singleton<ResManager>.Instance.CharacterBattleSkillData.Find(
                                item => item.Id == StrikeProfiles.RabbitId);
#endif
                            if (definition == null) continue;
                            skill = new BattleSkillData();
                            skill.Install(definition);
                        }

                        ValennaPlugin.Instance.Report("预知完整闪避，反击解兔");
#if DEP_CURRENT
                        await VergiliusAttack.CounterGaze(defender,attacker);
#endif
                        ValennaHunt.BeginAttack(defender);
                        await StrikeSequence.Play(defender, attacker, skill, StrikeSequence.Clips[StrikeProfiles.RabbitId]);
                        await LucioBattle.AfterValennaAttack(defender, attacker);
                    }
                }
                catch (Exception error)
                {
                    ValennaPlugin.Instance.Report(error);
                }
            }
        }

        [HarmonyPatch(typeof(BattleActiveBehaviorData), "_UpdateRollDiceTmpDiceCount")]
        private static class ApplyDodgeDice
        {
            private static void Postfix(BattleActiveBehaviorData __instance, List<DiceResultData> __0,
                bool __2, ref Task __result)
            {
                if (__2 && __0 != null && !ValennaHunt.IsExecution(__instance) && Attacks.TryGetValue(__instance, out IncomingAttack watch))
                    __result = AddDice(__result, __instance, watch, __0);
            }

            private static async Task AddDice(Task original, BattleActiveBehaviorData action,
                IncomingAttack watch, List<DiceResultData> diceList)
            {
                await original;
                if (BattleHelper.GameOptionIsBreak) return;

                foreach (DiceResultData dice in diceList)
                {
                    BattleRole defender = dice?.Role;
                    if (!IsDodge(dice) || dice.CheckValue <= 0 || dice.FixedResult != EDiceResult.None ||
                        !CanTrackDodge(defender) || defender.IsAlly == action.Self.IsAlly ||
                        !action.Targets.Contains(defender)) continue;

                    BattleDefenceData defence = defender.CurrentDefenceData;
                    if (defence == null || !ReferenceEquals(defence.RollDice, dice)) continue;

                    Defence state = watch.For(defender);
                    if (state.PendingRoll == dice) continue;
                    state.ClearRoll();
                    state.PendingRoll = dice;
                    state.RollWasOpposed = false;
                    state.RollOverheated = IsOverheated(defender);
                    bool valennaEye = ValennaEyeEquipment.IsWorn(defender);
                    state.RollEyeReady = ValennaEyeEquipment.HasEquippedEye(defender) && !state.RollOverheated;
                    state.RollRangeBonus = CheckBonus(defender, withPrescience: true);
                    state.RollDedicatedCharge = valennaEye ? EyeCharge(defender) : 0;
                    state.RollReward = 0;
                    state.VoiceEligible = defence.DefenceType != EBattleDefenceType.None &&
                        valennaEye &&
                        !state.RollOverheated;
                    state.VoiceAttackRoll = EDiceResult.None;
                    state.VoiceDodgeRoll = EDiceResult.None;
                    if (!ValennaEyeEquipment.HasEquippedEye(defender)) continue;

                    if (state.Bonus == 0 && !state.RollOverheated)
                    {
                        BuffData eye = defender.GetBuff(ChargeId(defender));
                        if (eye != null && !eye.DisableBuff && eye.CurLayer >= ValennaBossBattle.EyeCost(defender))
                        {
                            int before = eye.CurLayer;
                            await SpendEye(defender, eye);
                            state.Bonus = AssistedDodgeReward(before, dedicatedEye: valennaEye);
                            ValennaPlugin.Instance.Report($"预知眼 {before}→{Math.Max(eye.CurLayer, 0)} 层，闪避 +{state.Bonus} 奖励骰");
                        }
                    }

                    // 过热不取消完整闪避后的解兔。普通闪避也只保留防御，整招结束再统一判定反击。
                    bool overheatedCounter = state.RollOverheated && CanCounterAction(action) &&
                        defence.DefenceType != EBattleDefenceType.None;
                    if ((state.Bonus > 0 || overheatedCounter) && valennaEye && ValennaEyeEquipment.HasPrescience(defender))
                    {
                        if (!watch.OriginalDefence.ContainsKey(dice))
                            watch.OriginalDefence.Add(dice, defence.DefenceType);
                        defence.DefenceType = EBattleDefenceType.DodgeOnly;
                    }
                    state.RollReward = state.Bonus;
                    DodgeRolls.Remove(dice);
                    DodgeRolls.Add(dice, state);
                    if (!state.RollOverheated && (valennaEye || state.RollEyeReady))
                    {
                        PrescienceDisplay display = PrescienceDisplay.Show(defender, action.Self, eyeOnly: !valennaEye);
                        state.Mark = display == null ? default : new MarkLifetime(display);
                    }
                }
            }
        }

#if DEP_CURRENT
        [HarmonyPatch(typeof(BattleHelper), nameof(BattleHelper.UpdateDiceResultData),
            new[] { typeof(System.Collections.Generic.List<DiceResultData>), typeof(System.Func<DiceResultData, bool>), typeof(bool), typeof(bool), typeof(bool) })]
#else
        [HarmonyPatch(typeof(BattleHelper), nameof(BattleHelper.UpdateDiceResultData))]
#endif
        private static class ReadOpposedDice
        {
            private static void Postfix(List<DiceResultData> __0, ref Task __result)
            {
                if (!BattleHelper.IsInBattle || __0 == null || __0.Count < 2 ||
                    __0[0]?.Role == null || __0[0].IsNoRoll) return;
                DiceResultData attack = __0[0];
                BattleActiveBehaviorData action = ActiveAttack.Value?.Action;
                if (action?.Self != attack.Role) action = attack.Role.CurrentBehaviourData;
                if (action?.IsRunning != true || !ReferenceEquals(action.RollDice, attack)) return;

                Attacks.TryGetValue(action, out IncomingAttack watch);
                __result = Capture(__result, __0, attack, action, watch);
            }

            private static bool WasRolled(DiceResultData dice) =>
                dice?.Role != null && !dice.IsNoRoll && dice.CheckType != EDiceValueType.None &&
                dice.FixedResult == EDiceResult.None;

            private static async Task Capture(Task original, List<DiceResultData> diceList,
                DiceResultData attack, BattleActiveBehaviorData action, IncomingAttack watch)
            {
                BattleFightContent fight = BattleHelper.FightContent;
                await original;
                if (!BattleHelper.IsInBattle || BattleHelper.GameOptionIsBreak ||
                    !ReferenceEquals(fight, BattleHelper.FightContent)) return;

                bool attackerReady = AcceleratedFuture.EyeReady(attack.Role);
                bool attackerRolled = WasRolled(attack);
                int attackLevel = attack.Result.GetLevel();
                int successLevel = EDiceResult.Success.GetLevel();
                int wins = 0;
                bool lost = false;
                for (int index = 1; index < diceList.Count; index++)
                {
                    DiceResultData defence = diceList[index];
                    BattleRole target = defence?.Role;
                    Defence state = null;
                    if (target != null && watch != null && watch.Defenders.TryGetValue(target, out Defence current) &&
                        ReferenceEquals(current.PendingRoll, defence))
                    {
                        state = current;
                        state.VoiceAttackRoll = attack.Result;
                        state.VoiceDodgeRoll = defence.Result;
                    }

                    // 只认来自本战斗行动的双方骰，排除暗骰、单人检定和追加伤害的单独补闪。
                    if (!attackerRolled || !WasRolled(defence) ||
                        attack.Result == EDiceResult.None || defence.Result == EDiceResult.None ||
                        target.IsAlly == attack.Role.IsAlly || !action.Targets.Contains(target) ||
                        !(defence.IsSkillCompareDice || attack.IsSkillCompareDice ||
                          ((IsDodge(defence) || LucioGuard.IsMeasuredDefence(defence)) && IsHostileAction(action)))) continue;
                    if (state != null) state.RollWasOpposed = true;
                    if (!IsDodge(defence)) BattleDialogue.GuideClash(attack.Role, target);
                    await LucioBattle.AfterClash(action, attack.Role, target);

                    int defenceLevel = defence.Result.GetLevel();
                    // 原版非比较型攻闪没有对抗结束事件，由这一对有效攻闪骰补发胜者收益。
                    if (!attack.IsSkillCompareDice && !defence.IsSkillCompareDice)
                    {
                        if (attackLevel > defenceLevel && attackLevel >= successLevel)
                            await LucioBooks.RecoverOnClashWin(attack.Role);
                        else if (defenceLevel >= attackLevel && defenceLevel >= successLevel)
                            await LucioBooks.RecoverOnClashWin(target);
                    }
                    if (attackLevel > defenceLevel)
                    {
                        wins++;
                        watch?.LostClashes.Remove(target);
                    }
                    else
                    {
                        lost = true;
                        watch?.LostClashes.Add(target);
                    }
                    if (defenceLevel >= attackLevel && (defenceLevel >= successLevel || !IsDodge(defence)))
                        await AcceleratedFuture.Grant(target, state?.RollEyeReady ?? AcceleratedFuture.EyeReady(target), opposed: true);
                    else
                        await AcceleratedFuture.Clear(target);
                }

                // 同一颗攻击骰对上多个目标时，有一场输就清层。
                if (lost)
                {
                    watch?.Future?.LoseOpposition();
                    await AcceleratedFuture.Clear(attack.Role);
                }
                else
                    for (int win = 0; win < wins; win++)
                        await AcceleratedFuture.Grant(attack.Role, attackerReady, opposed: true);
            }
        }

        private readonly struct ResolvedDefence
        {
            internal readonly BattleRole Role;
            internal readonly MarkLifetime Mark;
            private readonly Defence _state;
            private readonly int _contacts;
            private readonly bool _evaded;
            internal readonly bool StartedWithEyeReady;
            private readonly bool _voiceSuccess;
            private readonly bool _voiceFailure;

            internal ResolvedDefence(BattleRole role, Defence state, bool evaded, bool voiceSuccess, bool voiceFailure)
            {
                Role = role;
                Mark = state.Mark;
                _state = state;
                _contacts = state.Contacts;
                _evaded = evaded;
                StartedWithEyeReady = state.RollEyeReady && !state.RollWasOpposed;
                _voiceSuccess = voiceSuccess;
                _voiceFailure = voiceFailure;
            }

            internal bool EvadedWithoutContact => _evaded && _state.Contacts == _contacts;

            internal void PlayVoice()
            {
                bool contacted = _state.Contacts > _contacts;
                if (contacted ? _voiceFailure : _voiceSuccess)
                    ValennaEventAudio.PlayDodge(Role, !contacted);
            }
        }

        // 只接管被延后展示的独立攻闪对。原版群攻和立即播放的单段维持原流程。
#if DEP_CURRENT
        [HarmonyPatch(typeof(UIBattlePanel), nameof(UIBattlePanel.CreateDiceElement),
            new[] { typeof(List<BattleDiceData>), typeof(bool),
                typeof(DiceResultData) })]
#else
        [HarmonyPatch(typeof(UIBattlePanel), nameof(UIBattlePanel.CreateDiceElement),
            new[] { typeof(List<BattleDiceData>), typeof(bool) })]
#endif
        private static class SaveDeferredDodge
        {
            private static void Postfix(List<BattleDiceData> __0, bool __runOriginal, Task __result)
            {
                if (__runOriginal || __result == null || __result.IsCompleted || __0?.Count != 1) return;
                BattleDiceData pair = __0[0];
                BattleRole actor = pair.SelfData?.Role, target = pair.TargetData?.Role;
                if (actor == null || target == null) return;
                var action = ActiveAttack.Value?.Action;
                if (action?.Self != actor) action = actor.CurrentBehaviourData;
                if (action?.RollDice == null || !Attacks.TryGetValue(action, out var watch) ||
                    !watch.Defenders.TryGetValue(target, out var state) ||
                    !ReferenceEquals(state.PendingRoll, pair.TargetData)) return;
                watch.Deferred[action.RollDice] = state.Snapshot();
                state.ClearRoll();
                if (pair.BattleDiceResult.GetLevel() >= EDiceResult.Success.GetLevel()) state.Bonus = 0;
            }
        }

        [HarmonyPatch(typeof(BattleActiveBehaviorData), nameof(BattleActiveBehaviorData.ActionEffectProcess))]
        private static class RecordSegment
        {
            private static void Prefix(BattleActiveBehaviorData __instance, EDiceResult __0,
                List<BattleRole> __1, EDiceResult ____selfDiceTargetResult, out List<ResolvedDefence> __state)
            {
                __state = null;
                if (__0 == EDiceResult.None || __1 == null || __1.Count == 0 || BattleHelper.GameOptionIsBreak ||
                    !Attacks.TryGetValue(__instance, out IncomingAttack watch)) return;

                watch.AttackExecuted |= __instance.BattleSkillData?.Id != StrikeProfiles.ExecutionId ||
                    __1.Exists(role => ValennaHunt.CanExecute(__instance.Self, role));

                foreach (BattleRole defender in __1)
                {
                    if (defender?.Data != null) watch.HeartDamage(defender);
                    if (!CanTrackDodge(defender) || defender.IsAlly == __instance.Self.IsAlly) continue;
                    Defence state = watch.For(defender);
                    if (__instance.RollDice != null &&
                        watch.Deferred.TryGetValue(__instance.RollDice, out var saved) && saved.PendingRoll?.Role == defender)
                    {
                        state.RestoreRoll(saved);
                        watch.Deferred.Remove(__instance.RollDice);
                    }
                    SpecialDodgeEffects auxiliary = SpecialEffects.Value;
                    if (auxiliary?.Action == __instance && auxiliary.Evaded.Contains(defender))
                    {
                        state.ClearRoll();
                        continue;
                    }
                    DiceResultData dodge = state.PendingRoll;
                    DiceResultData attack = __instance.RollDice;
                    int success = EDiceResult.Success.GetLevel();
                    bool automaticAttack = attack == null || attack.CheckType == EDiceValueType.None || attack.IsNoRoll;
                    EDiceResult attackResult = state.VoiceAttackRoll != EDiceResult.None
                        ? state.VoiceAttackRoll : attack?.Result ?? EDiceResult.None;
                    int attackLevel = attackResult.GetLevel();
                    bool threatens = AttackThreatens(attackLevel, ____selfDiceTargetResult.GetLevel(), success, automaticAttack);

                    // 一致检定会共用攻击结果，每名防守者仍按自己的防御骰判断。
                    bool dodged = threatens && __0.GetLevel() < success && dodge != null &&
                        dodge.Result.GetLevel() >= success && (automaticAttack || dodge.Result.GetLevel() >= attackLevel);
                    if (dodged)
                    {
                        state.Evaded = true;
                        if (ValennaBossBattle.IsGuide(__instance.Self) && ValennaBossEncounter.IsBoss(defender))
                            VergiliusAttack.Evaded(__instance);
                        if (state.Mark.Display != null) state.Mark.Display.Confirm();
                    }
                    else if (threatens)
                        state.BreakChain();
                    int dodgeLevel = state.VoiceDodgeRoll.GetLevel();
                    bool attempted = state.VoiceEligible && dodge != null && state.VoiceDodgeRoll != EDiceResult.None &&
                        attackLevel >= Math.Max(success, ____selfDiceTargetResult.GetLevel());
                    bool voiceSuccess = attempted && __0.GetLevel() < success && dodgeLevel >= attackLevel;
                    bool voiceFailure = attempted && __0.GetLevel() >= success;
                    state.ClearRoll();
                    state.VoiceEligible = false;
                    if (dodged || state.Mark.Display != null || voiceSuccess || voiceFailure)
                    {
                        if (__state == null) __state = new List<ResolvedDefence>();
                        __state.Add(new ResolvedDefence(defender, state, dodged, voiceSuccess, voiceFailure));
                    }
                }
            }

            private static void Postfix(BattleActiveBehaviorData __instance, List<ResolvedDefence> __state,
                ref Task __result)
            {
                if (__state == null || !Attacks.TryGetValue(__instance, out IncomingAttack watch)) return;
                __result = watch.Resolution = Resolve(__result, watch.Resolution, __state, watch.Fight);
            }

            private static async Task Resolve(Task original, Task prior, List<ResolvedDefence> defences,
                BattleFightContent fight)
            {
                try { await original; }
                finally { foreach (ResolvedDefence defence in defences) defence.Mark.Fade(); }

                if (!BattleHelper.GameOptionIsBreak && BattleHelper.IsInBattle &&
                    ReferenceEquals(fight, BattleHelper.FightContent))
                {
                    foreach (ResolvedDefence defence in defences)
                        defence.PlayVoice();
                }

                await prior;
                if (!BattleHelper.IsInBattle || BattleHelper.GameOptionIsBreak ||
                    !ReferenceEquals(fight, BattleHelper.FightContent)) return;
                foreach (ResolvedDefence defence in defences)
                {
                    if (defence.EvadedWithoutContact)
                    {
                        await AcceleratedFuture.Grant(defence.Role, defence.StartedWithEyeReady);
                        await ValennaKit.RewardDodge(defence.Role);
                    }
                }
            }
        }

        [HarmonyPatch(typeof(BattleDefenceData), nameof(BattleDefenceData.Run))]
        private static class HoldDuringDodge
        {
            private static void Postfix(BattleDefenceData __instance, ref Task __result)
            {
                BattleRole role = __instance.Self;
                if (!BattleHelper.IsInBattle || !CanTrackDodge(role) || __instance.DefenceType == EBattleDefenceType.None ||
                    !IsDodge(__instance.RollDice)) return;

                bool valennaEye = ValennaEyeEquipment.IsWorn(role);
                if (IsOverheated(role) || (!valennaEye && !ValennaEyeEquipment.UsesImperfectEye(role))) return;

                PrescienceDisplay display = PrescienceDisplay.Show(role, BattleHelper.FightContent?.CurActionRole,
                    eyeOnly: !valennaEye);
                if (display != null)
                    __result = FadeAfterDodge(__result, new MarkLifetime(display));
            }

            private static async Task FadeAfterDodge(Task original, MarkLifetime mark)
            {
                try { await original; }
                finally { mark.Fade(); }
            }
        }

        private sealed class HitContext
        {
            internal BattleRole Target;
            internal BattleRole Attacker;
            internal HitContext Previous;
            internal DamageAdditionalData AddData;
            internal int SkillId;
            internal bool HitPrey;
            internal bool Executing;
            internal bool TookDamage;
        }

        private static readonly AsyncLocal<HitContext> ActiveHit = new AsyncLocal<HitContext>();

        [HarmonyPatch(typeof(BattleRole), nameof(BattleRole.OnHit))]
        private static class DrainOnAttack
        {
            private static void Prefix(BattleRole __instance, BattleRole __0, int __1,
                DamageAdditionalData __3, DamageSourceRecord __4, out HitContext __state)
            {
                __state = null;
                if (__0 == null || __0 == __instance) return;

                bool hitPrey = ValennaHunt.IsMarkedBy(__0, __instance);
                int skillId = __4?.BattleSkill?.Id ?? 0;
                bool executing = hitPrey && skillId == StrikeProfiles.ExecutionId;
                if (!hitPrey && !Poise.HasRoll && skillId == 0 &&
                    (!(ValennaEyeEquipment.HasEquippedEye(__instance) || ValennaEyeEquipment.UsesImperfectEye(__0)) ||
                     !IsAttackContact(__3))) return;

                __state = new HitContext
                {
                    Target = __instance, Attacker = __0, Previous = ActiveHit.Value,
                    HitPrey = hitPrey, Executing = executing, AddData = __3, SkillId = skillId
                };
                ActiveHit.Value = __state;
            }

            private static void Postfix(BattleRole __instance, HitContext __state, ref Task __result)
            {
                if (__state == null) return;
                ActiveHit.Value = __state.Previous;
                __result = FinishHit(__result, __instance, __state);
            }
        }

        private static async Task FinishHit(Task original, BattleRole role, HitContext hit)
        {
            await original;
            if (hit.HitPrey && role.IsDeath)
                await ValennaHunt.PreyDefeated(hit.Attacker, role, hit.Executing);
            if (IsAttackContact(hit.AddData) && (hit.TookDamage || !ValennaBossEncounter.IsBoss(role)))
                await DrainAfterHit(Task.CompletedTask, role);
            if (IsAttackContact(hit.AddData) && ClashHit(hit.AddData) == null)
                await ValennaKit.BurstAfterImperfectEyeHit(hit.Attacker, role);
        }

        private static LostClashHit ClashHit(DamageAdditionalData data) => data switch
        {
            StrikeResolution.SegmentHit strike => strike.LostClash,
            LucioAttack.Segment lucio => lucio.LostClash,
            _ => null
        };

        private static int IncreaseDamage(int damage, int perMille) =>
            (int)Math.Min(int.MaxValue, (damage * (1000L + perMille) + 500) / 1000);

        private static async Task DrainAfterHit(Task original, BattleRole role)
        {
            await original;
            if (role.IsDeath || !ValennaEyeEquipment.HasEquippedEye(role) || IsOverheated(role)) return;

            BuffData eye = role.GetBuff(ChargeId(role));
            if (eye == null || eye.DisableBuff || eye.CurLayer <= 0) return;
            int before = eye.CurLayer;
            await SpendEye(role, eye, receivedHit: true);
            ValennaPlugin.Instance.Report($"预知眼受击 {before}→{Math.Max(0, eye.CurLayer)} 层");
        }

#if DEP_CURRENT
        [HarmonyPatch(typeof(BattleRole), nameof(BattleRole.SetDamage),
            new[] { typeof(uint), typeof(bool), typeof(bool), typeof(RoleHitData),
                typeof(Game.BattleSettlementContext) })]
#else
        [HarmonyPatch(typeof(BattleRole), nameof(BattleRole.SetDamage),
            new[] { typeof(uint), typeof(bool), typeof(bool), typeof(RoleHitData) })]
#endif
        private static class CheckContact
        {
            [HarmonyPriority(Priority.High)]
            private static void Prefix(BattleRole __instance, ref uint __0, RoleHitData __3)
            {
                BattleRole attacker = __3?.Attacker;
                if (attacker == null || attacker == __instance) return;

                // 被敌方回击属于自己的行动，不计入敌方另一场主动攻击的完整闪避。
                if (IsAttackContact(__3.AddData) && __3.AddData?.SourceType != EDamageSourceType.StrickBack)
                    foreach (var active in Attacks)
                        if (active.Key.Self == attacker &&
                            active.Value.Defenders.TryGetValue(__instance, out Defence state))
                        {
                            state.Contacts++;
                            state.BreakChain();
                        }

                if (__0 == 0) return;
                int damage = (int)Math.Min((uint)int.MaxValue, __0);
                HitContext hit = ActiveHit.Value;
                bool matchingHit = hit != null && hit.Target == __instance && hit.Attacker == attacker &&
                    ReferenceEquals(hit.AddData, __3.AddData);
                int sourceSkill = matchingHit && hit.SkillId != 0 ? hit.SkillId : __3.SkillID;
                if (__3.AddData?.SourceType == EDamageSourceType.BattleSkill)
                {
                    // 原版部分战斗效果异步执行，当前行动槽可能已切换。沿实际施招任务找到本招的层数快照。
                    IncomingAttack watch = ActiveAttack.Value;
                    if (watch?.Action.Self != attacker ||
                        !Attacks.TryGetValue(watch.Action, out IncomingAttack tracked) || !ReferenceEquals(watch, tracked))
                    {
                        BattleActiveBehaviorData action = attacker.CurrentBehaviourData;
                        watch = action?.IsRunning == true &&
                            (sourceSkill == 0 || action.BattleSkillData?.Id == sourceSkill) &&
                            Attacks.TryGetValue(action, out IncomingAttack current) ? current : null;
                    }
                    if (watch != null && (sourceSkill == 0 || watch.Action.BattleSkillData?.Id == sourceSkill))
                    {
                        damage = IncreaseDamage(damage, watch.HeartDamage(__instance));
                        if (sourceSkill != StrikeProfiles.RabbitId && watch.AttackExecuted && watch.Future != null)
                            damage = watch.Future.Boost(damage);
                    }
                    else if (IsAttackContact(__3.AddData))
                        damage = IncreaseDamage(damage, ValennaHeart.SpeedDamagePerMille(attacker, __instance));
                }
                damage = ValennaHunt.BoostDamage(attacker, __instance, damage);

                __0 = (uint)damage;
                __3.Damage = damage;
            }

        }

#if DEP_CURRENT
        [HarmonyPatch(typeof(BattleRole), nameof(BattleRole.SetDamage),
            new[] { typeof(uint), typeof(bool), typeof(bool), typeof(RoleHitData),
                typeof(Game.BattleSettlementContext) })]
#else
        [HarmonyPatch(typeof(BattleRole), nameof(BattleRole.SetDamage),
            new[] { typeof(uint), typeof(bool), typeof(bool), typeof(RoleHitData) })]
#endif
        private static class AfterCritical
        {
            [HarmonyPriority(Priority.Low)]
            private static void Prefix(BattleRole __instance, ref uint __0, RoleHitData __3)
            {
                var attacker = __3?.Attacker;
                if (__0 == 0 || attacker == null || attacker == __instance) return;
                int damage = (int)Math.Min((uint)int.MaxValue, __0);
                HitContext hit = ActiveHit.Value;
                bool matchingHit = hit != null && hit.Target == __instance && hit.Attacker == attacker &&
                    ReferenceEquals(hit.AddData, __3.AddData);
                if (__3.AddData is StrikeResolution.SegmentHit strike)
                    damage = IncreaseDamage(damage, strike.AttackBonusPerMille);
                if (matchingHit && hit.Executing && (__3.AddData?.IsCritical == true ||
                    __3.AddData?.DiceResult == EDiceResult.GreatSuccess))
                    damage = IncreaseDamage(damage, 500);
                if (ClashHit(__3.AddData) is LostClashHit lostClash) damage = lostClash.Reduce(damage);
                __0 = (uint)damage;
                __3.Damage = damage;
                if (matchingHit && damage > 0) hit.TookDamage = true;
            }

            private static void Postfix(BattleRole __instance, uint __0, RoleHitData __3,
                ref Task __result)
            {
                BattleRole attacker = __3?.Attacker;
                if (attacker == null || attacker == __instance || !IsAttackContact(__3.AddData)) return;
                if (__0 == 0 && ValennaBossEncounter.IsBoss(__instance)) return;
                for (HitContext hit = ActiveHit.Value; hit != null; hit = hit.Previous)
                    if (hit.Target == __instance && hit.Attacker == attacker) return;
                if (ValennaEyeEquipment.HasEquippedEye(__instance)) __result = DrainAfterHit(__result, __instance);
                if (__0 > 0 && ValennaEyeEquipment.UsesImperfectEye(attacker))
                    __result = BurstAfterDirectHit(__result, attacker, __instance);
            }

            private static async Task BurstAfterDirectHit(Task original, BattleRole attacker, BattleRole target)
            {
                await original;
                await ValennaKit.BurstAfterImperfectEyeHit(attacker, target);
            }

        }

        [HarmonyPatch(typeof(BuffData), nameof(BuffData.TriggerRoundStartEffectOnRoundChangeInMap))]
        private static class ExploreRecovery
        {
            private static void Postfix(BuffData __instance, ref Task __result)
            {
                if ((BattleHelper.IsInExplore && !BattleHelper.IsInBattle) &&
                    __instance.Id is StrikeProfiles.EyeChargeId or StrikeProfiles.EyeOverheatId or
                        StrikeProfiles.ImperfectEyeChargeId or StrikeProfiles.ImperfectEyeOverheatId)
                    __result = Recover(__result, __instance);
            }

            private static async Task Recover(Task original, BuffData status)
            {
                await original;
                BattleRole role = status.TargetRole;
                if (ValennaEyeEquipment.HasEquippedEye(role) && !role.IsDeath &&
                    (status.Id == ChargeId(role) || status.Id == OverheatId(role)) && ReferenceEquals(role.GetBuff(status.Id), status))
                    await RestoreEye(role);
            }
        }

        [ThreadStatic] private static EBattleActionType? _previewAction;

        [HarmonyPatch(typeof(UIBattlePanel), "_ShowSelectSkillInfo")]
        private static class SkillPreviewScope
        {
            private static void Prefix(EBattleActionType __2, out EBattleActionType? __state)
            {
                __state = _previewAction;
                _previewAction = __2;
            }

            private static void Finalizer(EBattleActionType? __state) => _previewAction = __state;
        }

        [HarmonyPatch(typeof(BattleHelper), nameof(BattleHelper.GetFinalCheckValue),
            new[] { typeof(BattleRole), typeof(VariableData<int>), typeof(int), typeof(List<CheckDetailData>), typeof(bool) })]
        private static class SkillPreviewRange
        {
            private static void Postfix(BattleRole __0, bool __4, ref int __result)
            {
                if (_previewAction.HasValue) __result = StatusDice.Expand(__result, CheckBonus(__0, withPrescience: __4));
            }
        }

#if DEP_CURRENT
        [HarmonyPatch(typeof(BattleHelper), nameof(BattleHelper.GetDiceChangeDetailList),
            new[] { typeof(Game.BattleRole), typeof(EDiceValueType), typeof(int), typeof(DiceVariableData), typeof(MOD.CheckDetailAdditionalData) })]
#else
        [HarmonyPatch(typeof(BattleHelper), nameof(BattleHelper.GetDiceChangeDetailList))]
#endif
        private static class SkillPreviewDice
        {
            private static void Postfix(BattleRole __0, EDiceValueType __1, int __2,
                CheckDetailAdditionalData __4, List<CheckDetailData> __result)
            {
                if (__0?.Data == null || __result == null) return;
                // 明示对抗的战斗骰和探索骰都从此处计算；普通攻击对闪避在实际投骰时识别。
                if (__4?.IsSkillCompareCheck == true && (StatusDice.Current == null || HasClashOpponent(__0, StatusDice.Current)) &&
                    ValennaEyeEquipment.IsWorn(__0) &&
                    !__0.Data.CheckDisableRewardDice(__1, __2))
                    __result.Add(BuffDetail(__0, IsOverheated(__0) ? OverheatId(__0) : ChargeId(__0), 1));
                if (!_previewAction.HasValue) return;
                bool magic = _previewAction == EBattleActionType.Magic || __4?.MagicSkillData != null;
                int reward = AcceleratedFuture.RewardDice(__0, magic);
                if (reward > 0 && !__0.Data.CheckDisableRewardDice(__1, __2))
                    __result.Add(BuffDetail(__0, AcceleratedFuture.StatusId(__0), reward));
                if (__1 == EDiceValueType.ExtraAttr && __2 == (int)ERoleExtraAttribute.Dodge &&
                    ValennaEyeEquipment.HasEquippedEye(__0) && IsOverheated(__0) && !__0.Data.CheckDisablePunishDice(__1, __2))
                    __result.Add(BuffDetail(__0, OverheatId(__0), -1));
            }

            private static CheckDetailData BuffDetail(BattleRole role, int id, int count) => new CheckDetailData
            {
                SourceType = ESourceType.Buff,
                BuffData = role.GetBuff(id),
                Id = id,
                ChangeValue = count
            };
        }

        internal static bool IsOpposed(DiceResultData dice, List<DiceResultData> rolls) =>
            dice.IsSkillCompareDice ? HasClashOpponent(dice.Role, rolls) : IsOrdinaryOpposedRoll(dice);

        internal static int BattleBonus(DiceResultData dice, List<DiceResultData> rolls, bool clash)
        {
            int bonus = DodgeRolls.TryGetValue(dice, out Defence defence)
                ? defence.RollRangeBonus : CheckBonus(dice.Role, withPrescience: IsDodge(dice) && BattleHelper.IsInBattle);
            bonus += LucioBattle.CheckBonus(dice.Role, dice.CheckType, dice.CheckId, LucioBattle.CheckOpponent(dice, rolls));
            bonus += LucioBattle.SkillCheckBonus(dice, rolls);
#if DEP_CURRENT
            bonus += VergiliusAttack.Dice(dice, rolls, clash, IsDodge(dice));
#endif
            if (clash) bonus += AcceleratedFuture.RangeBonus(dice.Role, clashOnly: true);
            return bonus;
        }

        internal static int ExploreBonus(BattleRole role, CheckDiceData dice) =>
            CheckBonus(role) + LucioBattle.CheckBonus(role, dice.RollType, dice.RollId) +
            (dice.CheckDetailAddData?.IsSkillCompareCheck == true ? AcceleratedFuture.RangeBonus(role, clashOnly: true) : 0);

        [HarmonyPatch(typeof(RoleData), nameof(RoleData.GetDiceBorderAddValue))]
        private static class EyeSuccessGrades
        {
            private static void Postfix(RoleData __instance, EDiceResult __0, ERoleExtraAttribute __3, ref int __result)
            {
                int layersPerPoint = __0 switch
                {
                    EDiceResult.DiffSuc => 3,
                    EDiceResult.GreatSuccess => 5,
                    _ => 0
                };
                if (layersPerPoint == 0 || !ValennaEyeEquipment.IsWorn(__instance.Role)) return;

                int charge = __3 == ERoleExtraAttribute.Dodge && StatusDice.Current != null
                    ? DodgeCharge(__instance) : EyeCharge(__instance.Role);
                __result += charge / layersPerPoint;
            }

            private static int DodgeCharge(RoleData role)
            {
                foreach (DiceResultData dice in StatusDice.Current)
                    if (ReferenceEquals(dice?.Role?.Data, role) && DodgeRolls.TryGetValue(dice, out Defence state))
                        return state.RollDedicatedCharge;
                return EyeCharge(role.Role);
            }
        }

        [HarmonyPatch(typeof(DiceResultData), nameof(DiceResultData.GetExDice))]
        private static class BattleExtraDice
        {
#if DEP_CURRENT
            private static void Postfix(DiceResultData __instance, ref Task<int> __result) =>
                __result = FinishExtraDice(__instance, __result);

            private static async Task<int> FinishExtraDice(DiceResultData dice, Task<int> original)
            {
                int value = await original;
                ApplyExtraDice(dice, ref value);
                return value;
            }

            private static void ApplyExtraDice(DiceResultData __instance, ref int __result)
#else
            private static void Postfix(DiceResultData __instance, ref int __result)
#endif
            {
                BattleRole role = __instance.Role;
                if (role?.Data == null || __instance.IsNoRoll) return;
                bool prepared = DodgeRolls.TryGetValue(__instance, out Defence state);
                BattleActiveBehaviorData action = ActiveAttack.Value?.Action;
                if (action?.Self != role) action = role.CurrentBehaviourData;
                bool magic = !prepared && action?.IsRunning == true &&
                    (action.MagicData != null || action.ActionType == EBattleActionType.Magic);
                int reward = AcceleratedFuture.RewardDice(role, magic) +
                    LucioBattle.RewardDice(role, LucioBattle.CheckOpponent(__instance, StatusDice.Current));
                if (IsOrdinaryOpposedRoll(__instance))
                    reward += LucioBooks.OrdinaryClashDice(role) + (ValennaEyeEquipment.IsWorn(role) ? 1 : 0);
                int penalty = 0;
                if (IsDodge(__instance) && ValennaEyeEquipment.HasEquippedEye(role))
                {
                    if (prepared) reward += state.RollReward;
                    if (prepared ? state.RollOverheated : IsOverheated(role)) penalty = 1;
                }
                if (reward > 0 && role.Data.CheckDisableRewardDice(__instance.CheckType, __instance.CheckId)) reward = 0;
                if (penalty > 0 && role.Data.CheckDisablePunishDice(__instance.CheckType, __instance.CheckId)) penalty = 0;
                // GetExDice 每次从原生来源重算，追加到本次净值，不在 Tmp 字段反复叠加。
                __instance.ExtraCount = __result = __result + reward - penalty;
            }
        }

        [HarmonyPatch(typeof(CheckDiceData), "_GetExDiceCount")]
        private static class ExploreOverheat
        {
            private static void Postfix(CheckDiceData __instance)
            {
                BattleRole role = __instance.Source;
                if (BattleHelper.IsInBattle || __instance.UsShopConfig ||
                    __instance.RollType != EDiceValueType.ExtraAttr ||
                    __instance.RollId != (int)ERoleExtraAttribute.Dodge ||
                    !ValennaEyeEquipment.HasEquippedEye(role) || !IsOverheated(role) ||
                    role.Data.CheckDisablePunishDice(__instance.RollType, __instance.RollId)) return;
                __instance.ExtraCount--;
            }
        }
    }

    // 图标跟着模型实时挂点，持续到本次攻击的骰子和伤害都处理结束。
    internal sealed class PrescienceDisplay : MonoBehaviour
    {
        private const string DodgeAnimation = "valenna_prescience_dodge";
        private BattleRole _role;
        private BattleFightContent _fight;
        private RoleModel _model;
        private SpriteRenderer _body;
        private StrikeEffects _effects;
        private bool _eyeOnly;
        private bool _dodge;
        private float _earliestIdle;
        private float _remaining = 1f;
        internal bool IsHeld { get; private set; }
        internal int Revision { get; private set; }

        private static readonly Color Echo = new Color(0.97f, 0.52f, 0.49f);

        internal static PrescienceDisplay Show(BattleRole role, BattleRole attacker, float minimumPoseTime = 0f,
            bool eyeOnly = false)
        {
            if (role == null || ValennaPrescience.IsOverheated(role)) return null;
            RoleModel model = role.Model;
            BattleFightContent fight = BattleHelper.FightContent;
            if (!StrikeSequence.CanContinueBattle(fight) || !StrikeSequence.HasSprite(model)) return null;
            Camera camera = BattleHelper.BattleCam;
            if (camera == null) camera = Camera.main;
            if (camera == null) return null;

            SpriteRenderer body = model.SpriteRender;
            PrescienceDisplay display = body.GetComponent<PrescienceDisplay>();
            if (display != null && display._effects != null &&
                ReferenceEquals(display._fight, fight) && display._model == model &&
                ReferenceEquals(display._role, role))
            {
                display.Refresh(minimumPoseTime, eyeOnly);
                return display;
            }

            display = body.gameObject.AddComponent<PrescienceDisplay>();
            display._role = role;
            display._fight = fight;
            display._model = model;
            display._body = body;
            Vector3 cameraRight = camera.transform.right;
            Vector3 right = cameraRight * ValennaAppearance.ScreenFacing(body, cameraRight, nativeSprite: eyeOnly);
            if (!eyeOnly && attacker?.Model != null)
            {
                float side = Vector3.Dot(attacker.Model.transform.position - model.transform.position, cameraRight);
                if (Mathf.Abs(side) > 0.001f) right = cameraRight * Mathf.Sign(side);
            }
            float height = Mathf.Clamp(body.bounds.size.y, 0.45f, 2.2f);
            display._effects = new StrikeEffects(display._fight.Room?.RoomEntity?.SceneTipRoot,
                body, right, camera.transform, height, useRibbon: false);
            display._effects.Foretell(body, nativeSprite: eyeOnly);
            display.Refresh(minimumPoseTime, eyeOnly);
            return display;
        }

        private void LateUpdate()
        {
            if (!StrikeSequence.CanContinueBattle(_fight) ||
                !StrikeSequence.CanHit(_role) || _role.Model != _model || _body == null ||
                ValennaPrescience.IsOverheated(_role))
            {
                Close();
                return;
            }

            float step = Mathf.Min(Time.deltaTime, 0.05f);
            if (!IsHeld)
            {
                if (_dodge && Time.unscaledTime >= _earliestIdle) ReturnToIdle();
                _remaining -= Time.unscaledDeltaTime;
                if (_remaining <= 0f)
                {
                    Close();
                    return;
                }
            }

            _effects.SetForetellOpacity(Mathf.SmoothStep(0f, 1f, _remaining));
            _effects.Advance(step);
            if (IsHeld && !_eyeOnly) _effects.SamplePose(_body, Echo);
        }

        internal void Confirm() => _effects?.ConfirmDodge(_body, followModel: _eyeOnly);

        private void Refresh(float minimumPoseTime, bool eyeOnly)
        {
            Revision++;
            IsHeld = true;
            _eyeOnly = eyeOnly;
            _remaining = 1f;
            _effects.SetForetellOpacity(1f);
            _earliestIdle = Time.unscaledTime + minimumPoseTime;
            if (eyeOnly)
            {
                if (_dodge) ReturnToIdle();
                return;
            }
            _effects.SamplePose(_body, Echo, leaveEcho: false);
#if DEP_CURRENT
            _dodge = _model.SpriteAnim?.CheckExitAnim(DodgeAnimation) == true;
#else
            _dodge = _model.CheckSpriteAnimExist(DodgeAnimation);
#endif
            if (_dodge) _model.PlaySpriteAnim(DodgeAnimation, 1f);
        }

        internal void StartFade(int revision)
        {
            if (revision != Revision || !IsHeld || _effects == null) return;
            IsHeld = false;
            if (Time.unscaledTime >= _earliestIdle) ReturnToIdle();
        }

        private void ReturnToIdle()
        {
            if (_dodge && StrikeSequence.CanContinueBattle(_fight) &&
                _model != null && _model.SpriteAnim?.CurrentPlayAnimKey == DodgeAnimation &&
                _role.Model == _model && StrikeSequence.CanHit(_role))
                _model.PlayIdle(isFight: true);
            _dodge = false;
        }

        internal void Close()
        {
            if (_effects == null) return;
            enabled = false;
            ReturnToIdle();
            _effects.Dispose();
            _effects = null;
            Destroy(this);
        }

        internal static void StopForRestart(BattleFightContent fight)
        {
            fight.AllAllies?.ForEach(CloseForRole);
            fight.AllEnemies?.ForEach(CloseForRole);
            fight.TmpEnemies?.ForEach(CloseForRole);
        }

        private static void CloseForRole(BattleRole role)
        {
            RoleModel model = role?.Model;
            if (model == null || model.SpriteRender == null) return;
            var display = model.SpriteRender.GetComponent<PrescienceDisplay>();
            if (display != null) display.Close();
        }

        private void OnDestroy()
        {
            ReturnToIdle();
            _effects?.Dispose();
        }
    }
}
