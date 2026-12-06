using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using Game;
using Game.SkillData;
using GamePlayEvent;
using HarmonyLib;
using MOD;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.Events;

namespace ValennaBattle
{
    internal static class LucioGuard
    {
        internal const int CounterSkill = 885305;
        internal const int SkillId = 885306;
        internal const int SupportBuff = 885335;
        internal const int ProtectionBuff = 885336;
        private const int StartingSupport = 2;
        private const int SupportCost = 1;

        private sealed class Stance
        {
            internal int Round = -1;
            internal int Slots, Spent;
            internal bool SupportGranted;

            internal bool TrySpend()
            {
                if (Spent >= Slots) return false;
                Spent++;
                return true;
            }
        }

        private sealed class GuardBattle
        {
            internal readonly ConditionalWeakTable<BattleRole, Stance> Stances = new();
            internal readonly Dictionary<BattleRole, GuardVisual> Visuals = new();
            internal readonly Dictionary<BattleRole, int> GuardRecoveries = new();
            internal Task LastPreparation = Task.CompletedTask;
        }

        private sealed class Reaction
        {
            internal readonly BattleRole Defender;
            internal readonly bool Counter;
            internal GuardVisual Visual;
            internal bool Resolved;
            internal bool Held;
            internal bool Calculated;
            internal int Reduction;

            internal Reaction(BattleRole defender, bool counter) { Defender = defender; Counter = counter; }
        }

        private sealed class RollBatch
        {
            internal readonly BattleActiveBehaviorData Action;
            internal readonly BattleFightContent Fight;
            internal readonly GuardBattle State;
            internal readonly Dictionary<BattleRole, DiceResultData> Attacks = new();
            internal readonly Dictionary<BattleRole, Reaction> Reactions = new();
            internal readonly Dictionary<BattleRole, Task> Preparation = new();
            internal readonly HashSet<BattleRole> Countered;
            internal readonly bool AreaAttack;
            internal bool CounterOnly;
            internal readonly List<Task> Pending = new();
            internal UnityAction Completion;
            internal List<DiceResultData> NativeDefences, Defences;

            internal RollBatch(BattleActiveBehaviorData action, RollBatch rolls = null, bool multipleTargets = false)
            {
                AreaAttack = rolls?.AreaAttack == true || multipleTargets || action.IsAOEAction || action.Targets?.Count > 1;
                Countered = rolls?.Countered ?? new HashSet<BattleRole>();
                Action = action;
                Fight = BattleHelper.FightContent;
                if (Fight != null) State = Battles.GetValue(Fight, _ => new GuardBattle());
            }

            internal bool IsCurrent => Fighting(Fight) && Battles.TryGetValue(Fight, out var current) &&
                ReferenceEquals(current, State);
        }

        private static readonly AsyncLocal<RollBatch> Rolling = new();
        private static readonly AsyncLocal<RollBatch> Impact = new();
        private static readonly ConditionalWeakTable<BattleActiveBehaviorData, RollBatch> DelayedImpacts = new();
        private static readonly AsyncLocal<(DiceResultData Roll, BattleRole Attacker)> GuardRoll = new();
        private static readonly List<EDamageType> OrdinaryDamage = new() { EDamageType.Ordinary };
        private static readonly ConditionalWeakTable<BattleFightContent, GuardBattle> Battles = new();
        private static readonly Type SlotApi = AccessTools.TypeByName("DuoActionSlot.ExtraActionSlotApi");
        private static readonly Func<BattleRole, int> GetSlotCount = BindSlotApi<Func<BattleRole, int>>("GetSlotCount");
        private static readonly Func<BattleRole, int, BattleActiveBehaviorData> GetSlotData =
            BindSlotApi<Func<BattleRole, int, BattleActiveBehaviorData>>("GetSlotData");

        internal static BattleRole OpponentOf(DiceResultData dice) =>
            ReferenceEquals(GuardRoll.Value.Roll, dice) ? GuardRoll.Value.Attacker : null;

        private static bool Fighting(BattleFightContent fight) =>
            StrikeSequence.CanContinueBattle(fight) && !BattleHelper.GameOptionIsBreak;

        private static T BindSlotApi<T>(string name) where T : Delegate
        {
            MethodInfo method = SlotApi == null ? null : AccessTools.Method(SlotApi, name);
            return method == null ? null : Delegate.CreateDelegate(typeof(T), method, false) as T;
        }

        private static int CountCounterSlots(BattleRole role)
        {
            var slots = new HashSet<BattleActiveBehaviorData>();
            if (IsCounterSlot(role.CurrentBehaviourData)) slots.Add(role.CurrentBehaviourData);
            if (GetSlotCount != null && GetSlotData != null)
            {
                int count = GetSlotCount(role);
                for (int index = 0; index < count; index++)
                {
                    var slot = GetSlotData(role, index);
                    if (IsCounterSlot(slot)) slots.Add(slot);
                }
            }
            return slots.Count;
        }

        private static bool IsCounterSlot(BattleActiveBehaviorData action) =>
            action?.BattleSkillData?.Id == CounterSkill && !action.ActionFinish;

        private static Stance RoundStance(BattleFightContent fight, BattleRole role)
        {
            var stance = Battles.GetValue(fight, _ => new GuardBattle()).Stances.GetValue(role, _ => new Stance());
            if (stance.Round != fight.Round)
            {
                stance.Round = fight.Round;
                stance.Spent = 0;
                stance.SupportGranted = false;
                stance.Slots = CountCounterSlots(role);
            }
            return stance;
        }

        private static bool CanAct(BattleFightContent fight, BattleRole role) =>
            Fighting(fight) && LucioBattle.IsPresent(role) && !role.IsUnableAct &&
            !role.IsGrabbed && !role.HaveRoleTag(ERoleTag.BeCharmed) && fight.CheckInCurWaveRoles(role);

        private static bool CanReact(BattleFightContent fight, BattleRole role)
        {
            if (!LucioShows.IsPartner(role) || !CanAct(fight, role)) return false;
            var stance = RoundStance(fight, role);
            return stance.Spent < stance.Slots;
        }

        internal static bool HasCounterPriority(BattleRole defender, BattleRole attacker) =>
            attacker != null && LucioShows.IsPartner(defender) && defender.IsAlly != attacker.IsAlly &&
            ((ValennaPrescience.IsCounterableAttack(attacker) && CanReact(BattleHelper.FightContent, defender)) ||
             (CurrentImpact(attacker)?.Reactions.TryGetValue(defender, out var reaction) == true && reaction.Counter));

        private static BattleRole FindGuard(RollBatch batch, BattleRole victim)
        {
            BattleFightContent fight = batch.Fight;
            if (batch.CounterOnly || batch.AreaAttack || batch.Action.IsAOEAction ||
                !Fighting(fight) || !LucioBattle.IsPresent(victim) || !victim.IsAlly ||
                !fight.CheckInCurWaveRoles(victim)) return null;
            BattleRole selected = null;
            int most = 0;
            foreach (BattleRole role in fight.Allies)
            {
                if (role == victim || !CanAct(fight, role)) continue;
                int layers = SupportLayers(role);
                if (layers < SupportCost || layers < most || (layers == most &&
                    (role.Data.Speed < selected.Data.Speed || (role.Data.Speed == selected.Data.Speed &&
                    role.PositionInBattle >= selected.PositionInBattle))))
                    continue;
                selected = role;
                most = layers;
            }
            return selected;
        }

        internal static int SupportLayers(BattleRole role) =>
            Math.Min(StartingSupport, LucioBattle.Layers(role, SupportBuff));

        [HarmonyPatch(typeof(BattleHelper), nameof(BattleHelper.StrickBackProcess))]
        private static class NativeCounter
        {
            private static bool Prefix(BattleRole __0, BattleRole __1, ref Task __result)
            {
                var rolls = Rolling.Value;
                if (rolls != null && rolls.Action.Self == __1 && rolls.Countered.Contains(__0))
                {
                    __result = Task.CompletedTask;
                    return false;
                }
                if (!CanReact(BattleHelper.FightContent, __0) || !LucioBattle.IsPresent(__1) ||
                    __0.IsAlly == __1.IsAlly || !RoundStance(BattleHelper.FightContent, __0).TrySpend()) return true;
                if (rolls?.Action.Self == __1) rolls.Countered.Add(__0);
                __result = LucioShows.PlayCounter(__0, __1, weakened: false);
                return false;
            }
        }

        [HarmonyPatch(typeof(BattleRole), nameof(BattleRole.TriggerBuffs), new[] { typeof(EBuffTriggerType), typeof(object[]) })]
        private static class BattleCharges
        {
            private static void Postfix(BattleRole __instance, EBuffTriggerType __0, ref Task __result)
            {
                if (__0 == EBuffTriggerType.RoundStart && LucioShows.IsPartner(__instance) &&
                    BattleHelper.FightContent is BattleFightContent fight && fight.CurrentPhase == EFightPhase.ResultStage)
                    __result = Grant(__result, fight, __instance);
            }

            private static async Task Grant(Task original, BattleFightContent fight, BattleRole role)
            {
                await original;
                if (!Fighting(fight) || !LucioBattle.IsPresent(role)) return;
                Stance stance = RoundStance(fight, role);
                if (stance.SupportGranted) return;
                stance.SupportGranted = true;
                stance.Slots = Math.Max(stance.Spent, CountCounterSlots(role));
                if (stance.Slots > 0) await GrantLayers(role, SupportBuff, StartingSupport);
            }
        }

        [HarmonyPatch(typeof(BattleFightContent), nameof(BattleFightContent.UninstallOnRestart))]
        private static class Restart
        {
            private static void Prefix(BattleFightContent __instance)
            {
                if (!Battles.TryGetValue(__instance, out var state)) return;
                Battles.Remove(__instance);
                foreach (GuardVisual visual in new List<GuardVisual>(state.Visuals.Values)) visual.Dispose();
            }
        }

        private static async Task GrantLayers(BattleRole role, int id, int layers)
        {
            if (layers <= 0) return;
            BuffData current = role.GetBuff(id);
            if (current != null)
            {
                await current.ChangeLayer(role, layers);
                return;
            }
            BuffData fresh = Singleton<ResManager>.Instance.BuffFactory.GetData(id);
            if (fresh?.Config == null) return;
            fresh.CurLayer = layers;
            await role.AddBuff(role, fresh);
        }

        // 与自定义领域的守护一样，使用原生普通受伤百分比表和 SourceKey 撤销。
        [HarmonyPatch(typeof(BuffData), nameof(BuffData.TriggerBuff))]
        private static class ProtectionLayers
        {
            private static void Postfix(BuffData __instance, BattleRole __0, EBuffTriggerType __1, ref Task __result)
            {
                if (__instance.Id == ProtectionBuff && (__1 is EBuffTriggerType.Stable or EBuffTriggerType.LayerChanged))
                    __result = Sync(__result, __instance, __0);
            }

            private static async Task Sync(Task original, BuffData buff, BattleRole role)
            {
                await original;
                var modifiers = role?.Data?.BeDamageChangePercentData;
                if (modifiers == null) return;
                modifiers.Remove(buff.SourceKey);
                if (!buff.DisableBuff && buff.CurLayer > 0)
                    modifiers.Add(buff.SourceKey, false, -Math.Min(10, buff.CurLayer) / 10f, 0, 0, OrdinaryDamage);
            }
        }

        [HarmonyPatch(typeof(BuffData), nameof(BuffData.RemoveBuff))]
        private static class ClearProtection
        {
            private static void Prefix(BuffData __instance, BattleRole __0)
            {
                if (__instance.Id == ProtectionBuff) __0?.Data?.BeDamageChangePercentData?.Remove(__instance.SourceKey);
            }
        }

        [HarmonyPatch(typeof(BattleActiveBehaviorData), nameof(BattleActiveBehaviorData.DiceShowAndTriggerEffectProcess))]
        private static class TrackDiceBatch
        {
            private static void Prefix(BattleActiveBehaviorData __instance, List<DiceResultData> ____targetDices, out RollBatch __state)
            {
                __state = Rolling.Value;
                var batch = new RollBatch(__instance) { NativeDefences = ____targetDices };
                batch.Defences = DefencesForAttack(batch, ____targetDices);
                Rolling.Value = batch;
            }

            private static void Finalizer(RollBatch __state) => Rolling.Value = __state;
        }

        private static List<DiceResultData> DefencesForAttack(RollBatch batch, List<DiceResultData> native)
        {
            var action = batch.Action;
            if (native == null || !batch.IsCurrent || !ValennaPrescience.IsHostileAction(action)) return native;
            List<DiceResultData> result = null;
            int skipped = 0;
            for (int index = 0; index < native.Count; index++)
            {
                var die = native[index];
                if (die?.CheckType != EDiceValueType.ExtraAttr || die.IsNoRoll || die.CheckId != (int)ERoleExtraAttribute.Dodge ||
                    die.Role == null || die.Role.IsAlly == action.Self.IsAlly || !action.Targets.Contains(die.Role) ||
                    !CanReact(batch.Fight, die.Role)) continue;
                result ??= new List<DiceResultData>(native);
                // 范围攻击仍要逐个目标结算。空骰只占据该目标的位置，不参与原生闪避判定。
                result[index] = new ReplacedDodge { Role = die.Role, IsNoRoll = true, Result = EDiceResult.Fail,
                    CheckNameKey = EExploreSkill.Combat.GetLocalizationKeyData() };
                skipped++;
            }
            if (skipped > 0 && skipped == native.Count && action.RollDice != null &&
                action.RollDice.CheckType != EDiceValueType.None && action.Targets.Count == skipped &&
                action.Targets.TrueForAll(target => native.Exists(die => die.Role == target)))
                result.Clear(); // 所有目标都持有反击时，走原生单方攻击路径。
            return result ?? native;
        }

        private sealed class ReplacedDodge : DiceResultData { }

        [HarmonyPatch(typeof(HUDElement), nameof(HUDElement.ShowBattleDice))]
        private static class HideReplacedDodge
        {
            private static bool Prefix(DiceResultData __0, DiceResultData __2, ref bool __3)
            {
                if (__2 is ReplacedDodge) __3 = false; // 攻击方仍显示自己的真实骰。
                return __0 is not ReplacedDodge;
            }
        }

        [HarmonyPatch(typeof(UIBattlePanel), nameof(UIBattlePanel.PlayCompareDiceAnim))]
        private static class HideReplacedComparison
        {
            private static bool Prefix(DiceResultData __1, ref Task __result)
            {
                if (__1 is not ReplacedDodge) return true;
                __result = Task.CompletedTask;
                return false;
            }
        }

        // 主手连击可能复用同一组原生闪避骰。仅替换当次投骰读取的列表，让下一击能恢复原骰。
        [HarmonyPatch]
        private static class CounterBeforeDodge
        {
            private static MethodBase TargetMethod()
            {
                var entry = AccessTools.Method(typeof(BattleActiveBehaviorData), nameof(BattleActiveBehaviorData.DiceShowAndTriggerEffectProcess));
                return AccessTools.Method(entry.GetCustomAttribute<AsyncStateMachineAttribute>().StateMachineType,
                    nameof(IAsyncStateMachine.MoveNext));
            }

            private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> code)
            {
                var field = AccessTools.Field(typeof(BattleActiveBehaviorData), "_targetDices");
                var choose = AccessTools.Method(typeof(CounterBeforeDodge), nameof(ForBatch));
                foreach (var instruction in code)
                {
                    yield return instruction;
                    if (instruction.LoadsField(field)) yield return new CodeInstruction(OpCodes.Call, choose);
                }
            }

            private static List<DiceResultData> ForBatch(List<DiceResultData> native) =>
                Rolling.Value is RollBatch batch && ReferenceEquals(batch.NativeDefences, native) ? batch.Defences : native;
        }

        [HarmonyPatch(typeof(BattleHelper), nameof(BattleHelper.UpdateDiceResultData))]
        private static class ReadOpposition
        {
            private static void Postfix(List<DiceResultData> __0, ref Task __result)
            {
                RollBatch batch = Rolling.Value;
                if (batch == null || __0 == null || __0.Count == 0 || !ReferenceEquals(__0[0], batch.Action.RollDice) ||
                    !batch.IsCurrent) return;
                __result = ReadAfterRoll(__result, batch, __0);
            }

            private static async Task ReadAfterRoll(Task original, RollBatch batch, List<DiceResultData> rolls)
            {
                BattleFightContent fight = BattleHelper.FightContent;
                await original;
                if (!batch.IsCurrent) return;
                DiceResultData attack = rolls[0];
                if (attack?.Role != batch.Action.Self) return;
                if (rolls.Count == 1 && batch.Defences?.Count == 0 && batch.NativeDefences?.Count > 0 && Rolled(attack))
                    foreach (var die in batch.NativeDefences)
                        if (CanReact(fight, die.Role)) batch.Attacks[die.Role] = Snapshot(attack);

                for (int index = 1; index < rolls.Count; index++)
                {
                    DiceResultData defence = rolls[index];
                    BattleRole victim = defence?.Role;
                    if (victim == null || victim.IsAlly == attack.Role.IsAlly || !batch.Action.Targets.Contains(victim)) continue;
                    batch.Attacks.Remove(victim);
                    bool lost = Rolled(defence) && attack.GetLevel() > defence.GetLevel() &&
                        (attack.IsSkillCompareDice || defence.IsSkillCompareDice || defence.OriginExtraAttr == ERoleExtraAttribute.Dodge);
                    if (Rolled(attack) && (CanReact(fight, victim) || (lost && FindGuard(batch, victim) != null)))
                        batch.Attacks.Add(victim, Snapshot(attack));
                }
            }
        }

        private static bool Rolled(DiceResultData dice) => dice?.Role != null && !dice.IsNoRoll &&
            dice.CheckValue > 0 && dice.CheckType != EDiceValueType.None &&
            dice.FixedResult == EDiceResult.None && dice.Result != EDiceResult.None;

        private static DiceResultData Snapshot(DiceResultData dice) => new()
        {
            Role = dice.Role, CheckNameKey = dice.CheckNameKey, Result = dice.Result,
            ResultValue = dice.ResultValue, DiceType = dice.DiceType
        };

        internal static async Task PlaySavedImpact(BattleActiveBehaviorData action, Func<Task> play)
        {
            if (!DelayedImpacts.TryGetValue(action, out RollBatch saved))
            {
                await play();
                return;
            }
            DelayedImpacts.Remove(action);
            if (!saved.IsCurrent) return;
            RollBatch previous = Impact.Value;
            Impact.Value = saved;
            try { await play(); }
            finally
            {
                try { await FinishImpact(saved); }
                finally { Impact.Value = previous; }
            }
        }

        [HarmonyPatch(typeof(BattleActiveBehaviorData), nameof(BattleActiveBehaviorData.ClearOnActionEnd))]
        private static class ClearSavedImpact
        {
            private static void Postfix(BattleActiveBehaviorData __instance) => DelayedImpacts.Remove(__instance);
        }

        [HarmonyPatch(typeof(UIBattlePanel), nameof(UIBattlePanel.CreateDiceElement), new[] { typeof(List<BattleDiceData>), typeof(bool) })]
        private static class ReadOneSidedAttack
        {
            private static void Prefix(List<BattleDiceData> __0)
            {
                RollBatch batch = Rolling.Value;
                BattleFightContent fight = BattleHelper.FightContent;
                if (batch?.IsCurrent != true || __0 == null) return;
                foreach (BattleDiceData entry in __0)
                {
                    BattleRole victim = entry?.TargetData?.Role;
                    if (entry?.SelfData?.Role != batch.Action.Self || victim == null ||
                        victim.IsAlly == batch.Action.Self.IsAlly || !CanReact(fight, victim) || !Rolled(entry.SelfData)) continue;
                    batch.Attacks[victim] = Snapshot(entry.SelfData);
                }
            }
        }

        [HarmonyPatch(typeof(BattleActiveBehaviorData), nameof(BattleActiveBehaviorData.ActionEffectProcess))]
        private static class TrackImpact
        {
            [HarmonyPriority(Priority.Last)]
            private static void Prefix(BattleActiveBehaviorData __instance, EDiceResult __0, List<BattleRole> __1,
                ref UnityAction __4, bool __7, out (bool Entered, RollBatch Previous, RollBatch Current) __state)
            {
                __state = (true, Impact.Value, null);
                Impact.Value = null;
                RollBatch batch = Rolling.Value;
                if (__1 == null || __instance.Self == null || !Fighting(BattleHelper.FightContent) ||
                    !ValennaPrescience.IsHostileAction(__instance)) return;
                if (batch?.Action != __instance || !batch.IsCurrent || __7) batch = null;

                var impact = new RollBatch(__instance, batch, __1.Count > 1);
                bool connects = __0.GetLevel() >= EDiceResult.Success.GetLevel();
                BattleFightContent fight = BattleHelper.FightContent;
                foreach (BattleRole victim in __1)
                {
                    if (victim == null || victim.IsAlly == __instance.Self.IsAlly) continue;
                    if (batch != null && batch.Attacks.TryGetValue(victim, out DiceResultData roll))
                    {
                        batch.Attacks.Remove(victim);
                        if (connects || (batch.Defences != batch.NativeDefences &&
                            batch.NativeDefences.Exists(die => die?.Role == victim && !batch.Defences.Contains(die))))
                            impact.Attacks[victim] = roll;
                    }
                    else if (connects && CanReact(fight, victim))
                    {
                        // 无原骰的单方攻击以原版已经判定的命中等级为门槛，仅自身反击可介入。
                        impact.Attacks[victim] = new DiceResultData { Role = __instance.Self, Result = __0 };
                    }
                }
                if (impact.Attacks.Count == 0) return;
                Impact.Value = __state.Current = impact;
                if (__4 != null)
                {
                    UnityAction completion = __4;
                    __4 = () => impact.Completion = completion;
                }
                if (connects && LucioShows.IsAttackSkill(__instance.BattleSkillData?.Id ?? 0) &&
                    __instance.BattleSkillData.Config?.NeedDamage != true)
                {
                    RollBatch saved = DelayedImpacts.GetValue(__instance, action => new RollBatch(action, impact));
                    foreach (var item in impact.Attacks) saved.Attacks[item.Key] = item.Value;
                }
            }

            private static void Postfix((bool Entered, RollBatch Previous, RollBatch Current) __state,
                EDiceResult __0, ref Task __result)
            {
                if (__state.Current != null)
                    __result = Cleanup(__result, __state.Current, __0.GetLevel() < EDiceResult.Success.GetLevel());
            }

            private static async Task Cleanup(Task original, RollBatch impact, bool attackMissed)
            {
                try
                {
                    await original;
                    // 攻击方判定失败时没有伤害回调，被替换的闪避仍须结算这次斗殴。
                    if (attackMissed)
                        foreach (var victim in impact.Attacks.Keys)
                            await PrepareHit(impact.Action.Self, victim);
                }
                finally { await FinishImpact(impact); }
            }

            private static void Finalizer((bool Entered, RollBatch Previous, RollBatch Current) __state)
            {
                if (__state.Entered) Impact.Value = __state.Previous;
            }
        }

        private static async Task FinishImpact(RollBatch impact)
        {
            try
            {
                if (impact.Pending.Count > 0) await Task.WhenAll(impact.Pending);
                if (!impact.IsCurrent) return;
                var returns = new List<Task>();
                foreach (Reaction reaction in impact.Reactions.Values)
                    if (reaction.Visual != null) returns.Add(reaction.Visual.Return());
                await Task.WhenAll(returns);
                foreach (Reaction reaction in impact.Reactions.Values)
                    if (reaction.Counter && reaction.Resolved && CanAct(impact.Fight, reaction.Defender) &&
                        LucioBattle.IsPresent(impact.Action.Self) && impact.Countered.Add(reaction.Defender))
                        await LucioShows.PlayCounter(reaction.Defender, impact.Action.Self, weakened: !reaction.Held);
            }
            finally
            {
                try
                {
                    foreach (Reaction reaction in impact.Reactions.Values) reaction.Visual?.Dispose();
                }
                finally
                {
                    impact.Attacks.Clear();
                    impact.Reactions.Clear();
                    impact.Preparation.Clear();
                    impact.Pending.Clear();
                    UnityAction completion = impact.Completion;
                    impact.Completion = null;
                    completion?.Invoke();
                }
            }
        }

        private static RollBatch CurrentImpact(BattleRole attacker) =>
            Impact.Value is RollBatch impact && impact.Action.Self == attacker && impact.IsCurrent ? impact : null;

        // 有些技能在独立的伤害事件里结算。一次事件的各段共用一次反击，
        // 含不等待演出的事件也要等最后一个已登记的回调收尾。
        internal sealed class ScriptedCounter
        {
            private readonly RollBatch _impact;
            private int _pending;
            private bool _closed;

            internal ScriptedCounter(BattleActiveBehaviorData action) => _impact = new RollBatch(action) { CounterOnly = true };

            internal EventModifier Wrap(List<BattleRole> targets, EventModifier callback)
            {
                BattleRole attacker = _impact.Action.Self;
                bool needed = false;
                foreach (var target in targets)
                {
                    if (target == null || target.IsAlly == attacker.IsAlly) continue;
                    if (!_impact.Attacks.ContainsKey(target))
                    {
                        if (!CanReact(_impact.Fight, target)) continue;
                        var die = _impact.Action.RollDice;
                        _impact.Attacks.Add(target, Rolled(die) ? Snapshot(die) :
                            new DiceResultData { Role = attacker, Result = EDiceResult.Success });
                    }
                    needed = true;
                }
                if (!needed) return callback;
                _pending++;
                return async () =>
                {
                    var previous = Impact.Value;
                    Impact.Value = _impact;
                    try
                    {
                        foreach (var target in targets) await PrepareHit(attacker, target);
                        await callback();
                    }
                    finally
                    {
                        Impact.Value = previous;
                        if (--_pending == 0 && _closed) await FinishImpact(_impact);
                    }
                };
            }

            internal async Task CloseAfter(Task original)
            {
                try { await original; }
                finally
                {
                    _closed = true;
                    if (_pending == 0 && _impact.Attacks.Count != 0) await FinishImpact(_impact);
                }
            }
        }

        internal static Task PrepareHit(BattleRole attacker, BattleRole victim)
        {
            RollBatch impact = CurrentImpact(attacker);
            if (victim == null || impact == null || !impact.Attacks.TryGetValue(victim, out DiceResultData attack) ||
                !LucioBattle.IsPresent(victim) || ValennaPrescience.SpecialDodgeRequestsNoHit(attacker, victim))
                return Task.CompletedTask;
            if (impact.Preparation.TryGetValue(victim, out Task existing)) return existing;

            Task preparation = PrepareAfter(impact.State.LastPreparation, impact, victim, attack);
            impact.Preparation.Add(victim, preparation);
            return impact.State.LastPreparation = preparation;
        }

        private static async Task PrepareAfter(Task previous, RollBatch impact, BattleRole victim, DiceResultData attack)
        {
            // 同一角色可以连续帮两名队友。先登记任务，再让下一名队友接续架刀。
            await Task.Yield();
            try { await previous; }
            catch (Exception) { /* 前一项错误由发起方结算。 */ }
            if (!impact.IsCurrent || !LucioBattle.IsPresent(victim)) return;

            RollBatch prior = Impact.Value;
            Impact.Value = null;
            try { await PrepareReaction(impact, victim, attack); }
            finally { Impact.Value = prior; }
        }

        private static async Task PrepareReaction(RollBatch impact, BattleRole victim, DiceResultData attack)
        {
            BattleFightContent fight = impact.Fight;
            BattleRole attacker = attack.Role;
            bool counter = !impact.Countered.Contains(victim) && CanReact(fight, victim) && RoundStance(fight, victim).TrySpend();
            BattleRole defender = counter ? victim : FindGuard(impact, victim);
            if (defender == null) return;

            var reaction = new Reaction(defender, counter);
            if (!counter)
            {
                BuffData charge = defender.GetBuff(SupportBuff);
                if (charge == null || charge.DisableBuff || charge.CurLayer < SupportCost) return;
                await charge.ChangeLayer(defender, -SupportCost);
                if (!impact.IsCurrent) return;
                await GrantLayers(defender, ProtectionBuff, 3);
                reaction.Reduction = LucioShows.RollDie(SkillId, 0);
                if (!impact.IsCurrent || !CanAct(fight, defender)) return;
                reaction.Visual = GuardVisual.TakePosition(impact, defender, victim, attacker);
                impact.Reactions.Add(victim, reaction);
                await reaction.Visual.Approach();
            }
            else impact.Reactions.Add(victim, reaction);
            if (!impact.IsCurrent || !CanAct(fight, defender)) return;

            DiceResultData roll = await RollCombat(defender, attacker);
            if (!impact.IsCurrent) return;
            reaction.Resolved = true;
            reaction.Held = HoldsAttack(roll.Result, attack.Result);
            if (reaction.Visual != null) await reaction.Visual.ShowDice(roll, attack, reaction.Held);
            else await ShowCounterDice(defender, roll, attack, reaction.Held, fight);
            roll.ClearDiceCount();
            roll.ClearDiceResultList();
            if (!impact.IsCurrent) return;
            if (roll.Result != EDiceResult.None)
            {
                await LucioBattle.AfterGuardClash(defender, attacker);
                await LucioBooks.RecoverOnClashWin(reaction.Held ? defender : attacker);
                if (!counter && reaction.Held && impact.IsCurrent && LucioBattle.IsPresent(defender))
                {
                    impact.State.GuardRecoveries.TryGetValue(defender, out int used);
                    if (used < 2)
                    {
                        impact.State.GuardRecoveries[defender] = used + 1;
                        await defender.Data.ChangeAttr(true, new ChangeAttrData(ERoleExtraAttribute.CurrentSan, "1"));
                    }
                }
            }

            if (!reaction.Held && counter) await GrantLayers(defender, ProtectionBuff, 2);
        }

        private static async Task<DiceResultData> RollCombat(BattleRole defender, BattleRole attacker)
        {
            const EExploreSkill combat = EExploreSkill.Combat;
            var roll = new DiceResultData
            {
                Role = defender, CheckType = EDiceValueType.Skill, CheckId = (int)combat, OriginSkill = combat,
                CheckNameKey = combat.GetLocalizationKeyData(), IsSkillCompareDice = true,
                CheckValue = BattleHelper.GetDiceCheckValue(defender, combat, isCompareDice: true)
            };
            var previous = GuardRoll.Value;
            GuardRoll.Value = (roll, attacker);
            try { await BattleHelper.UpdateDiceResultData(new List<DiceResultData> { roll }); }
            finally { GuardRoll.Value = previous; }
            return roll;
        }

        private static bool HoldsAttack(EDiceResult defence, EDiceResult attack) =>
            defence.GetLevel() >= Math.Max(EDiceResult.Success.GetLevel(), attack.GetLevel());

        private static void ShowDefenderResult(HUDElement hud, DiceResultData defence, DiceResultData attack, bool held)
        {
            if (hud == null || defence.CheckNameKey == null || attack.CheckNameKey == null) return;
            hud.ShowSkillCompareDice(defence, attack);
            // 原生 HUD 同级一律显示首骰失败。援护同级且成功时由守方胜，与承伤共用 held。
            var result = held ? EDiceResult.Success : EDiceResult.Fail;
            hud.Text_CheckAgainstResult.text = string.Format(
                Singleton<LocalizationHandler>.Instance.GetGlobalValue("对抗结果提示"), result.GetLocalization().GetValue());
            hud.Image_CommonBg.GetComponent<UIImageSwitch>()?.SetImage(held ? 0 : 1);
        }

        private static async Task ShowCounterDice(BattleRole defender, DiceResultData roll, DiceResultData attack,
            bool held, BattleFightContent fight)
        {
            var hud = defender.Model?.Hud;
            if (hud == null || attack.CheckNameKey == null || !Fighting(fight)) return;
            ShowDefenderResult(hud, roll, attack, held);
            await new WaitForSeconds(0.65f);
            if (hud != null) hud.ClearDiceShow();
        }

        [HarmonyPatch(typeof(BattleHelper), nameof(BattleHelper.FreshDamageResult))]
        private static class PreferLucioProtection
        {
            [ThreadStatic] private static bool _resume;

            [HarmonyPriority(Priority.Last)]
            private static bool Prefix(BattleRole __0, List<BattleRole> __1, DamageData __2, DamageAdditionalData __3,
                List<DamageResultData> __4, ref Task __result)
            {
                if (_resume || __1 == null || __2 == null || __4 == null ||
                    CurrentImpact(__0) is not RollBatch impact ||
                    !__1.Exists(role => role != null && impact.Attacks.ContainsKey(role))) return true;

                __result = Calculate(__0, __1, __2, __3, __4, impact);
                return false;
            }

            private static async Task Calculate(BattleRole attacker, List<BattleRole> targets, DamageData damage,
                DamageAdditionalData additional, List<DamageResultData> results, RollBatch impact)
            {
                results.Clear();
                var one = new List<DamageResultData>();
                foreach (BattleRole target in targets)
                {
                    await PrepareHit(attacker, target);
                    if (!impact.IsCurrent) return;
                    if (target != null && impact.Reactions.TryGetValue(target, out Reaction reaction) &&
                        reaction.Resolved && (reaction.Held || !reaction.Counter))
                    {
                        int points = BattleHelper.CalculationDamage(damage, attacker, target, additional);
                        results.Add(new DamageResultData { Target = target, DamageValue = points });
                        continue;
                    }

                    Task original;
                    _resume = true;
                    try { original = BattleHelper.FreshDamageResult(attacker, new List<BattleRole> { target }, damage, additional, one); }
                    finally { _resume = false; }
                    await original;
                    results.AddRange(one);
                }
            }
        }

        internal static int AfterManual(int damage) =>
            DamageDice.AfterBook > 0 ? Math.Max(0, damage - DamageDice.AfterBook) : damage;

        [HarmonyPatch(typeof(BattleHelper), nameof(BattleHelper.CalculationDamage))]
        private static class DamageDice
        {
            [ThreadStatic] private static int _reduce;
            [ThreadStatic] internal static int AfterBook;

            private static bool Prefix(BattleRole __1, ref BattleRole __2, DamageAdditionalData __3,
                ref int __result, out (int dice, int afterBook) __state)
            {
                __state = (_reduce, AfterBook);
                _reduce = 0;
                AfterBook = 0;
                if (__2 == null || __3?.SourceType != EDamageSourceType.BattleSkill ||
                    CurrentImpact(__1) is not RollBatch impact || !impact.Reactions.TryGetValue(__2, out Reaction reaction) ||
                    !reaction.Resolved) return true;

                reaction.Calculated = true;
                if (reaction.Held || (!reaction.Counter && !LucioBattle.IsPresent(reaction.Defender)))
                {
                    __result = 0;
                    return false;
                }
                if (!reaction.Counter)
                {
                    __2 = reaction.Defender;
                    if (LucioBooks.HasManual(__2)) AfterBook = reaction.Reduction;
                    else _reduce = reaction.Reduction;
                }
                return true;
            }

            private static void Finalizer((int dice, int afterBook) __state) => (_reduce, AfterBook) = __state;

            private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> code)
            {
                MethodInfo subtract = AccessTools.Method(typeof(DamageDice), nameof(Subtract));
                bool afterRoll = false, replaced = false;
                foreach (CodeInstruction instruction in code)
                {
                    yield return instruction;
                    if (replaced || instruction.opcode != OpCodes.Call || instruction.operand is not MethodInfo method) continue;
                    if (method.DeclaringType == typeof(BattleHelper) && method.Name == nameof(BattleHelper.GetDiceResult))
                        afterRoll = true;
                    else if (afterRoll && method.DeclaringType == typeof(Mathf) && method.Name == nameof(Mathf.Abs))
                    {
                        yield return new CodeInstruction(OpCodes.Call, subtract);
                        replaced = true;
                    }
                }
                if (!replaced) ValennaPlugin.Instance.Warn("卢西奥：未找到防御削减原始伤害骰的入口");
            }

            private static int Subtract(int points) => _reduce > 0 ? Math.Max(0, points - _reduce) : points;
        }

        [HarmonyPatch(typeof(DamageData), nameof(DamageData.Play),
            new[] { typeof(BattleRole), typeof(List<BattleRole>), typeof(EventModifier), typeof(bool), typeof(bool) })]
        private static class PreserveImpactCallback
        {
            private static void Prefix(BattleRole __0, List<BattleRole> __1, ref EventModifier __2)
            {
                if (Impact.Value is not RollBatch impact || impact.Action.Self != __0 || __2 == null ||
                    __1?.Exists(role => role != null && impact.Attacks.ContainsKey(role)) != true)
                    return;
                EventModifier original = __2;
                __2 = async () =>
                {
                    RollBatch previous = Impact.Value;
                    Impact.Value = impact;
                    try
                    {
                        if (!impact.IsCurrent) return;
                        foreach (BattleRole target in __1) await PrepareHit(__0, target);
                        if (!impact.IsCurrent) return;
                        await original();
                        if (impact.Pending.Count > 0) await Task.WhenAll(impact.Pending);
                    }
                    finally { Impact.Value = previous; }
                };
            }
        }

        [HarmonyPatch(typeof(BattleRole), nameof(BattleRole.OnHit))]
        private static class TakeHit
        {
            [HarmonyPriority(Priority.High)]
            private static bool Prefix(BattleRole __instance, BattleRole __0, int __1, DamageData __2,
                DamageAdditionalData __3, DamageSourceRecord __4, BattleSkillEffectLogData __5, UnityAction __6,
                ref Task __result)
            {
                if (__2 == null || __3?.SourceType != EDamageSourceType.BattleSkill || __4?.Source != __0 ||
                    Impact.Value is not RollBatch impact || impact.Action.Self != __0 ||
                    !impact.Attacks.ContainsKey(__instance)) return true;
                if (impact.IsCurrent && impact.Reactions.TryGetValue(__instance, out Reaction reaction) &&
                    reaction.Resolved && reaction.Counter && !reaction.Held)
                    return true;
                __result = ResolveHit(impact, __instance, __0, __1, __2, __3, __4, __5, __6);
                impact.Pending.Add(__result);
                return false;
            }
        }

        private static async Task ResolveHit(RollBatch impact, BattleRole victim, BattleRole attacker, int damage,
            DamageData damageData, DamageAdditionalData additional, DamageSourceRecord source,
            BattleSkillEffectLogData log, UnityAction callback)
        {
            await PrepareHit(attacker, victim);
            impact.Reactions.TryGetValue(victim, out Reaction reaction);
            bool calculated = reaction?.Calculated == true;
            if (reaction != null) reaction.Calculated = false;
            RollBatch previous = Impact.Value;
            Impact.Value = null;
            try
            {
                if (!impact.IsCurrent) callback?.Invoke();
                else if (reaction?.Resolved != true || (reaction.Counter && !reaction.Held))
                    await victim.OnHit(attacker, damage, damageData, additional, source, log, callback);
                else if (reaction.Held || !LucioBattle.IsPresent(reaction.Defender)) callback?.Invoke();
                else
                {
                    int transferred = calculated ? damage : LucioManualDefence.BeforeRawGuard(
                        damage, reaction.Defender, damageData, additional, reaction.Reduction);
                    await reaction.Defender.OnHit(attacker, transferred, damageData, additional, source, log, callback);
                    reaction.Visual?.Hold();
                }
            }
            finally { Impact.Value = previous; }
        }

        private sealed class GuardVisual : IDisposable
        {
            private const float FrameRate = LucioShows.PlaybackFramesPerSecond;
            private readonly BattleFightContent _fight;
            private readonly RollBatch _impact;
            private readonly StrikeAudio _audio = new();
            private readonly StrikeSequence.Actor _actor;
            private readonly SpriteRenderer _body;
            private readonly bool _originalFlip;
            private readonly StrikeEffects _effects;
            private readonly JToken _show;
            private readonly JArray _cues;
            private readonly Vector3 _front;
            private readonly Vector3 _direction;
            private float _elapsed;
            private int _nextCue;
            private bool _started;
            private bool _disposed;

            internal static GuardVisual TakePosition(RollBatch impact, BattleRole guard, BattleRole victim, BattleRole attacker)
            {
                impact.State.Visuals.TryGetValue(guard, out GuardVisual prior);
                var visual = new GuardVisual(impact, guard, victim, attacker, prior);
                if (visual._actor != null)
                {
                    if (prior != null) prior.Stop(restorePosition: !ReferenceEquals(prior._actor, visual._actor));
                    impact.State.Visuals[guard] = visual;
                }
                return visual;
            }

            private GuardVisual(RollBatch impact, BattleRole guard, BattleRole victim, BattleRole attacker, GuardVisual prior)
            {
                _impact = impact;
                _fight = impact.Fight;
                _show = LucioShows.Show(SkillId);
                Camera camera = BattleHelper.BattleCam;
                if (camera == null) camera = Camera.main;
                if (_show == null || camera == null || !StrikeSequence.HasSprite(guard.Model) ||
                    victim.Model == null || attacker.Model == null)
                    return;
                _cues = (JArray)_show["effects"];
                bool inheritPosition = prior?._actor?.IsCurrent == true;
                _actor = inheritPosition ? prior._actor : new StrikeSequence.Actor(guard);
                _body = guard.Model.SpriteRender;
                _originalFlip = inheritPosition ? prior._originalFlip : _body.flipX;
                _started = inheritPosition && prior._started;
                Vector3 victimFeet = victim.Model.transform.position;
                Vector3 towardAttacker = attacker.Model.transform.position - victimFeet;
                Vector3 right = camera.transform.right;
                _direction = Vector3.Dot(towardAttacker, right) < 0f ? -right : right;
                float height = Mathf.Clamp(_body.transform.TransformVector(Vector3.up * 0.81f).magnitude, 0.4f, 2.2f);
                _front = Vector3.MoveTowards(victimFeet, attacker.Model.transform.position,
                    Mathf.Min(height * 0.6f, towardAttacker.magnitude * 0.5f));
                _effects = new StrikeEffects(_fight.Room?.RoomEntity?.SceneTipRoot, _body, _direction,
                    camera.transform, height, false, null);
            }

            private bool CanPlay() => !_disposed && _impact.IsCurrent && _actor?.IsCurrent == true &&
                LucioBattle.IsPresent(_actor.Role) && _body != null;

            private void Pose(string pose, Vector3 direction)
            {
                _body.flipX = Vector3.Dot(_body.transform.TransformVector(Vector3.right), direction) > 0f;
                if (!LucioShows.IsPartner(_actor.Role)) return;
                if (_actor.Model.PlaySpriteAnim(LucioShows.PosePrefix + pose, 1f) <= 0f) return;
                var sprites = _actor.Model.SpriteAnim?.CurrentAnimation?.SpriteDatas;
                Sprite sprite = sprites?.Count > 0 ? sprites[0].Sprite : null;
                if (sprite != null) _body.sprite = sprite;
            }

            internal async Task Approach()
            {
                if (!CanPlay()) return;
                await _audio.Load(SkillId, CanPlay, _actor.Role);
                if (!CanPlay()) return;
                _started = true;
                PlayCues();
                Vector3 from = _actor.World;
                Pose((string)_show["poses"][0][1], _front - from);
                float arriveAt = (float)_show["movement"][1][0] / FrameRate;
                await Move(from, _front, arriveAt);
                if (!CanPlay()) return;
                Hold();
                PlayCues();
            }

            internal void Hold()
            {
                if (CanPlay()) Pose((string)_show["poses"][1][1], _direction);
            }

            internal async Task ShowDice(DiceResultData defence, DiceResultData attack, bool held)
            {
                if (!CanPlay()) return;
                // 只复播原攻击骰的画面，避免原版对抗界面再发一次攻击方检定结束事件。
                var hud = _actor.Model.Hud;
                ShowDefenderResult(hud, defence, attack, held);
                try
                {
                    float end = (float)_show["movement"][2][0] / FrameRate;
                    while (CanPlay() && _elapsed < end)
                    {
                        PlayCues();
                        await AdvanceFrame(end);
                    }
                }
                finally { if (hud != null) hud.ClearDiceShow(); }
            }

            internal async Task Return()
            {
                if (!_started || !CanPlay()) return;
                Vector3 from = _actor.World;
                Pose((string)_show["poses"][2][1], _actor.OriginalWorld - from);
                await Move(from, _actor.OriginalWorld, (float)_show["length"] / FrameRate);
                if (CanPlay()) PlayCues();
            }

            private async Task Move(Vector3 from, Vector3 to, float end)
            {
                float start = _elapsed;
                while (CanPlay() && _elapsed < end)
                {
                    float eased = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(start, end, _elapsed));
                    _actor.Move(Vector3.LerpUnclamped(from, to, eased));
                    PlayCues();
                    await AdvanceFrame(end);
                }
                if (CanPlay()) _actor.Move(to);
            }

            private void PlayCues()
            {
                _audio.Advance(_elapsed);
                while (_nextCue < _cues.Count && (float)_cues[_nextCue][0] / FrameRate <= _elapsed)
                    _effects.DrawLucioEffect(_cues[_nextCue++], _actor.World, _front);
            }

            private async Task AdvanceFrame(float end)
            {
                await new WaitForEndOfFrame();
                if (!CanPlay()) return;
                float delta = Mathf.Min(Time.deltaTime, end - _elapsed);
                _elapsed = Mathf.Min(end, _elapsed + delta);
                _effects.Advance(delta * LucioShows.PlaybackSpeed);
            }

            public void Dispose() => Stop(restorePosition: true);

            private void Stop(bool restorePosition)
            {
                if (_disposed) return;
                _disposed = true;
                if (_actor != null && _impact.State.Visuals.TryGetValue(_actor.Role, out GuardVisual current) && current == this)
                    _impact.State.Visuals.Remove(_actor.Role);
                try { _effects?.Dispose(); }
                finally
                {
                    if (restorePosition && _started && _actor.IsCurrent)
                    {
                        _actor.Restore();
                        if (_body != null) _body.flipX = _originalFlip;
                        if (LucioBattle.IsPresent(_actor.Role) && !LucioReactions.IsReaction(_actor.Model.SpriteAnim?.CurrentPlayAnimKey))
                            _actor.Model.PlayIdle(isFight: true);
                    }
                    if (_started && Fighting(_fight)) _ = _audio.FinishTail(() => Fighting(_fight));
                    else _audio.Dispose();
                }
            }
        }
    }
}
