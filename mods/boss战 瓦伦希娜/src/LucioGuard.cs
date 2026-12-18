using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using BattleSkillEvent;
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
        internal const int ProtectionBuff = CustomBattleBg.Status.BattleStatus.ProtectionId;
        private const int StartingSupport = 2;
        private const int MaximumSupport = 3;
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
            internal readonly Dictionary<BattleRole, Reaction> Paired = new();
            internal readonly Dictionary<BattleRole, EDiceResult> Unopposed = new();
            internal readonly List<Reaction> CountersAfterAction = new();
            internal bool Routed;
            internal readonly HashSet<BattleRole> Countered;
            internal readonly bool AreaAttack;
            internal bool CounterOnly;
            internal readonly List<Task> Pending = new();
            internal UnityAction Completion;
            internal List<DiceResultData> NativeDefences, Defences;

            internal RollBatch(BattleActiveBehaviorData action, RollBatch rolls = null, bool multipleTargets = false)
            {
                AreaAttack = rolls?.AreaAttack == true || multipleTargets || action.IsAOEAction ||
                    action.TargetSelectType == ETargetSelect.Enemy_All || action.Targets?.Count > 1;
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
        private static readonly AsyncLocal<RollBatch> RoutedImpact = new();
        private static readonly AsyncLocal<BattleActiveBehaviorData> RunningAction = new();
        private static readonly ConditionalWeakTable<BattleActiveBehaviorData, RollBatch> ActionReactions = new();
        private static readonly ConditionalWeakTable<BattleActiveBehaviorData, RollBatch> DelayedImpacts = new();
        private static readonly AsyncLocal<(DiceResultData First, DiceResultData Second, BattleRole Opponent)> GuardRoll = new();
        private static readonly ConditionalWeakTable<BattleFightContent, GuardBattle> Battles = new();
        private static readonly Type SlotApi = AccessTools.TypeByName("DuoActionSlot.ExtraActionSlotApi");
        internal static readonly Func<BattleRole, int> GetSlotCount = BindSlotApi<Func<BattleRole, int>>("GetSlotCount");
        internal static readonly Func<BattleRole, int, BattleActiveBehaviorData> GetSlotData =
            BindSlotApi<Func<BattleRole, int, BattleActiveBehaviorData>>("GetSlotData");

        internal static BattleRole OpponentOf(DiceResultData dice) =>
            ReferenceEquals(GuardRoll.Value.First, dice) ? GuardRoll.Value.Opponent :
            ReferenceEquals(GuardRoll.Value.Second, dice) ? GuardRoll.Value.First?.Role : null;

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
            if (!LucioShows.IsFighter(role) || !CanAct(fight, role)) return false;
            var stance = RoundStance(fight, role);
            return stance.Spent < stance.Slots;
        }

        internal static bool HasCounterPriority(BattleRole defender, BattleRole attacker) =>
            attacker != null && defender != null && defender.IsAlly != attacker.IsAlly &&
            ((RoutedImpact.Value is RollBatch routed && routed.Action.Self == attacker && routed.Reactions.ContainsKey(defender)) ||
             (LucioShows.IsFighter(defender) && ((ValennaPrescience.IsCounterableAttack(attacker) &&
                CanReact(BattleHelper.FightContent, defender)) ||
                (CurrentImpact(attacker)?.Reactions.TryGetValue(defender, out var reaction) == true && reaction.Counter))));

        private static BattleRole FindGuard(RollBatch batch, BattleRole victim)
        {
            BattleFightContent fight = batch.Fight;
            if (ValennaHunt.IsExecution(batch.Action) || batch.CounterOnly || batch.AreaAttack || batch.Action.IsAOEAction ||
                !Fighting(fight) || !LucioBattle.IsPresent(victim) ||
                !fight.CheckInCurWaveRoles(victim)) return null;
            BattleRole selected = null;
            int most = 0;
            foreach (BattleRole role in victim.IsAlly ? (IEnumerable<BattleRole>)fight.Allies : fight.CurWaveEnemies)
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
            Math.Min(MaximumSupport, LucioBattle.Layers(role, SupportBuff));

        [HarmonyPatch(typeof(BattleHelper), nameof(BattleHelper.StrickBackProcess))]
        private static class NativeCounter
        {
            private static bool Prefix(BattleRole __0, BattleRole __1, ref Task __result)
            {
                var rolls = Rolling.Value;
                var action = rolls?.Action ?? RunningAction.Value;
                if ((ValennaHunt.IsExecution(action) && action.Self == __1) ||
                    (rolls != null && rolls.Action.Self == __1 && (rolls.Countered.Contains(__0) || rolls.Paired.ContainsKey(__0))))
                {
                    __result = Task.CompletedTask;
                    return false;
                }
#if DEP_CURRENT
                if (ValennaBossBattle.IsGuide(__0) && __1 != null && rolls?.Action.Self == __1 &&
                    rolls.Defences?.Exists(d => d?.Role == __0 && !d.IsNoRoll &&
                        (d.OriginExtraAttr == ERoleExtraAttribute.Dodge ||
                         d.CheckType == EDiceValueType.ExtraAttr && d.CheckId == (int)ERoleExtraAttribute.Dodge) &&
                        d.Result.GetLevel() >= EDiceResult.Success.GetLevel()) == true)
                {
                    __result = Task.CompletedTask;
                    if (!rolls.IsCurrent || !CanAct(rolls.Fight, __0) || !LucioBattle.IsPresent(__1) ||
                        __0.IsAlly == __1.IsAlly || !rolls.Countered.Add(__0)) return false;
                    if (__1.EnableExtraCheck && BattleHelper.GetExtraVaule(ERoleExtraAttribute.Dodge, __0.Data) <
                        BattleHelper.GetSkillVaule(EExploreSkill.Combat, __1.Data)) return false;
                    __result = VergiliusAttack.DodgeCounter(__0, __1);
                    return false;
                }
#endif
                // 原版已判定闪避可以反击。只借用测量的回击段，保留原版触发次数和黑手套限制。
                // 按槽进行的斗殴已在上方排除。不要在此消耗槽、发放援护或重做守方对抗。
                if (__1 != null && rolls?.Action.Self == __1 && LucioShows.IsFighter(__0) &&
                    rolls.Defences?.Exists(die => die != null && die.Role == __0 && !die.IsNoRoll &&
                        die.OriginExtraAttr == ERoleExtraAttribute.Dodge &&
                        die.Result.GetLevel() >= EDiceResult.Success.GetLevel()) == true)
                {
                    __result = Task.CompletedTask;
                    if (!rolls.IsCurrent || !CanAct(rolls.Fight, __0) || !LucioBattle.IsPresent(__1) ||
                        __0.IsAlly == __1.IsAlly) return false;
                    if (__1.EnableExtraCheck && BattleHelper.GetExtraVaule(ERoleExtraAttribute.Dodge, __0.Data) <
                        BattleHelper.GetSkillVaule(EExploreSkill.Combat, __1.Data)) return false;

                    ValennaPlugin.Instance.Report("卢西奥普通闪避反击，以剑锋测量");
                    __result = LucioShows.PlayCounter(__0, __1, weakened: false);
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
                if (__0 == EBuffTriggerType.RoundStart && LucioShows.IsFighter(__instance) &&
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

        internal static async Task GrantLayers(BattleRole role, int id, int layers)
        {
            if (layers <= 0) return;
            BuffData current = role.GetBuff(id);
            if (current != null)
            {
                await current.ChangeLayer(role, layers);
                return;
            }
#if DEP_CURRENT
            await CustomBattleBg.Status.BattleStatus.Grant(role, role, id, layers, true, null);
#else
            BuffData fresh = Singleton<ResManager>.Instance.BuffFactory.GetData(id);
            if (fresh?.Config == null) return;
            fresh.CurLayer = layers;
            await role.AddBuff(role, fresh);
#endif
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
            if (ValennaHunt.IsExecution(action)) return native?.Count > 0 ? new List<DiceResultData>() : native;
            if (native == null || !batch.IsCurrent || !ValennaPrescience.IsHostileAction(action)) return native;
            List<DiceResultData> result = null;
            for (int index = 0; index < native.Count; index++)
            {
                var die = native[index];
                if (die?.Role == null || die.Role.IsAlly == action.Self.IsAlly || !action.Targets.Contains(die.Role) ||
                    !(die.IsNoRoll || die.CheckType == EDiceValueType.ExtraAttr && die.CheckId == (int)ERoleExtraAttribute.Dodge) ||
                    !CanReact(batch.Fight, die.Role)) continue;
                result ??= new List<DiceResultData>(native);
                result[index] = CreateCombat(die.Role);
                result[index].IsSkillCompareDice = die.IsSkillCompareDice;
                result[index].TmpRewardDice = die.TmpRewardDice;
                result[index].TmpPunishDice = die.TmpPunishDice;
            }
            if (native.Count == 0 && action.RollDice != null && action.RollDice.CheckType != EDiceValueType.None &&
                action.Targets.Exists(role => role != null && role.IsAlly != action.Self.IsAlly && CanReact(batch.Fight, role)))
            {
                result = new List<DiceResultData>();
                foreach (var target in action.Targets)
                {
                    if (target != null && target.IsAlly != action.Self.IsAlly && CanReact(batch.Fight, target))
                    {
                        var combat = CreateCombat(target);
                        combat.IsSkillCompareDice = action.RollDice.IsSkillCompareDice;
                        result.Add(combat);
                    }
#if DEP_CURRENT
                    else result.Add(new UnopposedTarget { Key = target.Key, IsNoRoll = true, Result = EDiceResult.Fail });
#else
                    else result.Add(new UnopposedTarget { Role = target, IsNoRoll = true, Result = EDiceResult.Fail });
#endif
                }
            }
            return result ?? native;
        }

        private sealed class CombatDefence : DiceResultData { }
        private sealed class UnopposedTarget : DiceResultData { }
        internal static bool IsMeasuredDefence(DiceResultData die) => die is CombatDefence && GuardRoll.Value.First == null;
        private static readonly AccessTools.FieldRef<BattleActiveBehaviorData, EDiceResult> SelfThreshold =
            AccessTools.FieldRefAccess<BattleActiveBehaviorData, EDiceResult>("_selfDiceTargetResult");
        private static readonly Func<BattleActiveBehaviorData, EDiceResult, EDiceResult, EDiceResult> SingleResult =
            AccessTools.MethodDelegate<Func<BattleActiveBehaviorData, EDiceResult, EDiceResult, EDiceResult>>(
                AccessTools.Method(typeof(BattleActiveBehaviorData), "_GetCheckResult", new[] { typeof(EDiceResult), typeof(EDiceResult) }));

        // 主手连击可能复用同一组原生闪避骰。仅替换当次投骰读取的列表，让下一击能恢复原骰。
        [HarmonyPatch]
        private static class CounterBeforeDodge
        {
            private static IEnumerable<MethodBase> TargetMethods()
            {
                // 需要检定的行动在投骰后结算，跳过检定的行动直接在 Run 内结算。
                foreach (string name in new[] { nameof(BattleActiveBehaviorData.DiceShowAndTriggerEffectProcess),
#if DEP_CURRENT
                    "RunAfterTargetResolution" })
#else
                    nameof(BattleActiveBehaviorData.Run) })
#endif
                {
                    var entry = AccessTools.Method(typeof(BattleActiveBehaviorData), name);
                    yield return AccessTools.Method(entry.GetCustomAttribute<AsyncStateMachineAttribute>().StateMachineType,
                        nameof(IAsyncStateMachine.MoveNext));
                }
            }

            private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> code)
            {
                var field = AccessTools.Field(typeof(BattleActiveBehaviorData), "_targetDices");
                var choose = AccessTools.Method(typeof(CounterBeforeDodge), nameof(ForBatch));
                var effect = AccessTools.Method(typeof(BattleActiveBehaviorData), nameof(BattleActiveBehaviorData.ActionEffectProcess));
                var resolve = AccessTools.Method(typeof(LucioGuard), nameof(ResolveRolledAttack));
                int calls = 0;
                foreach (var instruction in code)
                {
                    if (instruction.Calls(effect))
                    {
                        instruction.opcode = OpCodes.Call;
                        instruction.operand = resolve;
                        calls++;
                    }
                    yield return instruction;
                    if (instruction.LoadsField(field)) yield return new CodeInstruction(OpCodes.Call, choose);
                }
                if (calls == 0) throw new MissingMethodException("未找到原版掷骰后的攻击入口");
            }

            private static List<DiceResultData> ForBatch(List<DiceResultData> native) =>
                Rolling.Value is RollBatch batch && ReferenceEquals(batch.NativeDefences, native) ? batch.Defences : native;
        }

#if DEP_CURRENT
        [HarmonyPatch(typeof(BattleHelper), nameof(BattleHelper.UpdateDiceResultData),
            new[] { typeof(System.Collections.Generic.List<DiceResultData>), typeof(System.Func<DiceResultData, bool>), typeof(bool), typeof(bool), typeof(bool) })]
#else
        [HarmonyPatch(typeof(BattleHelper), nameof(BattleHelper.UpdateDiceResultData))]
#endif
        private static class ReadOpposition
        {
            // 少数敌人的原始表只有守方骰。测量介入时给攻击方补一颗同批斗殴骰。
            private static void Prefix(ref List<DiceResultData> __0, out bool __state)
            {
                __state = false;
                var batch = Rolling.Value;
                if (batch?.IsCurrent != true || __0 == null || __0.Count == 0 || GuardRoll.Value.First != null ||
                    batch.Defences?.Contains(__0[0]) != true || !__0.Exists(die => die is CombatDefence)) return;
                __0 = new List<DiceResultData>(__0);
                __0.Insert(0, CreateCombat(batch.Action.Self));
                __state = true;
            }

            private static void Postfix(List<DiceResultData> __0, bool __state, ref Task __result)
            {
                RollBatch batch = Rolling.Value;
                if (batch == null || ValennaHunt.IsExecution(batch.Action) || __0 == null || __0.Count == 0 || GuardRoll.Value.First != null || !batch.IsCurrent) return;
                if (__state || ReferenceEquals(__0[0], batch.Action.RollDice))
                    __result = ReadAfterRoll(__result, batch, __0);
                else if (batch.Defences?.Contains(__0[0]) == true)
                    __result = ReadDefenceOnly(__result, batch, __0);
            }

            private static async Task ReadDefenceOnly(Task original, RollBatch batch, List<DiceResultData> dice)
            {
                await original;
                foreach (var defence in dice)
                    if (batch.IsCurrent && defence?.Role != null && defence.OriginExtraAttr == ERoleExtraAttribute.Dodge &&
                        !defence.IsNoRoll && defence.Result != EDiceResult.None && defence.GetLevel() < EDiceResult.Success.GetLevel() &&
                        FindGuard(batch, defence.Role) != null)
#if DEP_CURRENT
                        batch.Attacks[defence.Role] = new DiceResultData { Key = batch.Action.Self.Key, Result = EDiceResult.Success };
#else
                        batch.Attacks[defence.Role] = new DiceResultData { Role = batch.Action.Self, Result = EDiceResult.Success };
#endif
            }

            private static async Task ReadAfterRoll(Task original, RollBatch batch, List<DiceResultData> rolls)
            {
                BattleFightContent fight = BattleHelper.FightContent;
                await original;
                if (!batch.IsCurrent) return;
                DiceResultData attack = rolls[0];
                if (attack?.Role != batch.Action.Self) return;
                for (int index = 1; index < rolls.Count; index++)
                {
                    DiceResultData defence = rolls[index];
                    BattleRole victim = defence?.Role;
                    if (victim == null || victim.IsAlly == attack.Role.IsAlly || !batch.Action.Targets.Contains(victim)) continue;
                    if (defence is UnopposedTarget)
                    {
                        batch.Unopposed[victim] = SingleResult(batch.Action, attack.Result, SelfThreshold(batch.Action));
                        continue;
                    }
                    if (defence is CombatDefence && defence.Result != EDiceResult.None && attack.Result != EDiceResult.None &&
                        !batch.Paired.ContainsKey(victim) && RoundStance(fight, victim).TrySpend())
                    {
                        batch.Paired[victim] = new Reaction(victim, true) {
                            Resolved = true, Held = HoldsAttack(defence.Result, attack.Result)
                        };
                        batch.Attacks[victim] = Snapshot(attack);
                    }
                    else if (!defence.IsNoRoll && defence.Result != EDiceResult.None && attack.Result != EDiceResult.None &&
                        attack.GetLevel() > defence.GetLevel() &&
                        (attack.IsSkillCompareDice || defence.IsSkillCompareDice || defence.OriginExtraAttr == ERoleExtraAttribute.Dodge) &&
                        FindGuard(batch, victim) != null)
                        batch.Attacks[victim] = Snapshot(attack);
                }
            }
        }

        private static bool Rolled(DiceResultData dice) => dice?.Role != null && !dice.IsNoRoll &&
            dice.CheckValue > 0 && dice.CheckType != EDiceValueType.None &&
            dice.FixedResult == EDiceResult.None && dice.Result != EDiceResult.None;

        private static DiceResultData Snapshot(DiceResultData dice) => new()
        {
#if DEP_CURRENT
            Key = dice.Role.Key, CheckNameKey = dice.CheckNameKey, Result = dice.Result,
#else
            Role = dice.Role, CheckNameKey = dice.CheckNameKey, Result = dice.Result,
#endif
            ResultValue = dice.ResultValue, DiceType = dice.DiceType
        };

        private static bool CanCoverStaggeredHit(BattleActiveBehaviorData action, EDiceResult result,
            List<BattleRole> targets)
        {
            if (targets?.Count != 1 || action.Targets?.Count > 1 || action.IsAOEAction ||
                ValennaHunt.IsExecution(action) || result.GetLevel() < EDiceResult.Success.GetLevel()) return false;
            var victim = targets[0];
            return LucioBattle.IsPresent(victim) && victim.IsAlly != action.Self.IsAlly &&
                (victim.Data.AbnormalState == EAbnormalState.Coma || LucioBattle.Layers(victim, StrikeProfiles.StunnedId) > 0);
        }

        // 在原生成功/落空分支、选取受击目标和发出招事件之前完成援护。
        private static async Task ResolveRolledAttack(BattleActiveBehaviorData action, EDiceResult result,
            List<BattleRole> targets, bool offhand, bool aoe, UnityAction callback, bool pursue,
#if DEP_CURRENT
            ParamTransmitionData data, bool ignorePursue, List<BattleAttackTargetRoute> routes, bool isNoRoll)
#else
            ParamTransmitionData data, bool ignorePursue)
#endif
        {
            RollBatch rolls = Rolling.Value;
            if (rolls?.Action != action) rolls = null;
            if (ValennaHunt.IsExecution(action) || targets == null || targets.Count == 0 ||
                !(rolls?.IsCurrent ?? Fighting(BattleHelper.FightContent)) || !ValennaPrescience.IsHostileAction(action))
            {
#if DEP_CURRENT
                await action.ActionEffectProcess(result, targets, offhand, aoe, callback, pursue, data, ignorePursue, routes, isNoRoll);
#else
                await action.ActionEffectProcess(result, targets, offhand, aoe, callback, pursue, data, ignorePursue);
#endif
                return;
            }

            var impact = new RollBatch(action, rolls, targets.Count > 1) { Routed = true };
            var groups = new Dictionary<EDiceResult, List<BattleRole>>();
            BattleRole protectedAlly = null;
            BattleRole guard = null;
            ActionReactions.TryGetValue(action, out RollBatch lifetime);
            var staggered = CanCoverStaggeredHit(action, result, targets) ? targets[0] : null;
            if ((staggered == null || FindGuard(impact, staggered) == null) &&
                !targets.Exists(victim => victim != null && (rolls?.Attacks.ContainsKey(victim) == true ||
                    rolls?.Unopposed.ContainsKey(victim) == true || lifetime?.Reactions.ContainsKey(victim) == true)))
            {
#if DEP_CURRENT
                await action.ActionEffectProcess(result, targets, offhand, aoe, callback, pursue, data, ignorePursue, routes, isNoRoll);
#else
                await action.ActionEffectProcess(result, targets, offhand, aoe, callback, pursue, data, ignorePursue);
#endif
                return;
            }
            foreach (var victim in targets)
            {
                var actual = victim;
                var outcome = victim != null && rolls?.Unopposed.TryGetValue(victim, out var single) == true ? single : result;
                if (victim != null && victim.IsAlly != action.Self.IsAlly)
                {
                    DiceResultData attack = null;
                    rolls?.Attacks.TryGetValue(victim, out attack);
                    Reaction reaction = null;
                    if (rolls?.Paired.TryGetValue(victim, out reaction) == true && attack != null)
                    {
                        outcome = AttackOutcome(attack.Result, reaction.Held);
                        if (!reaction.Held) await GrantLayers(victim, ProtectionBuff, 2);
                    }
                    else if (!impact.AreaAttack && lifetime != null && lifetime.Reactions.TryGetValue(victim, out var prior) && !prior.Counter)
                        reaction = prior;
                    else if (!impact.AreaAttack && (attack != null || victim == staggered) &&
                        outcome.GetLevel() >= EDiceResult.Success.GetLevel())
                    {
                        try
                        {
                            await PrepareReaction(impact, victim, attack, supportOnly: true);
                            impact.Reactions.TryGetValue(victim, out reaction);
                        }
                        finally
                        {
                            if (impact.Reactions.TryGetValue(victim, out var prepared) && reaction?.Resolved != true)
                                prepared.Visual?.Dispose();
                            impact.Reactions.Remove(victim);
                        }
                    }
                    if (reaction?.Resolved == true)
                    {
                        lifetime ??= ActionReactions.GetValue(action, key => new RollBatch(key));
                        lifetime.Reactions[victim] = reaction;
                        if (reaction.Counter && !lifetime.CountersAfterAction.Contains(reaction)) lifetime.CountersAfterAction.Add(reaction);
                        if (!reaction.Counter)
                        {
                            protectedAlly = victim;
                            guard = actual = reaction.Defender;
                            if (reaction.Held) outcome = EDiceResult.Fail;
                        }
                        impact.Reactions[actual] = reaction;
                    }
                }
                if (!groups.TryGetValue(outcome, out var list)) groups[outcome] = list = new List<BattleRole>();
                list.Add(actual);
            }

            var previous = RoutedImpact.Value;
            var originalTargets = action.Targets;
            bool completed = true;
            try
            {
                RoutedImpact.Value = impact;
                if (guard != null)
                {
#if DEP_CURRENT
                    ValennaRuntime.ReplaceTargets(action, originalTargets.ConvertAll(role => role == protectedAlly ? guard : role));
#else
                    action.Targets = originalTargets.ConvertAll(role => role == protectedAlly ? guard : role);
#endif
                    if (data?.SourceType == ParamTransmitionData.EDataSourceType.Target && data.ParamData is List<BattleRole> list)
                        data = new ParamTransmitionData { SourceType = data.SourceType, ParamData = list.ConvertAll(role => role == protectedAlly ? guard : role) };
                }
                foreach (var group in groups)
                {
                    bool done = false;
#if DEP_CURRENT
                    var groupRoutes = routes?.FindAll(route => route != null &&
                        group.Value.Contains(route.ResolvedTarget == protectedAlly ? guard : route.ResolvedTarget));
                    if (guard != null && groupRoutes != null)
                        groupRoutes = groupRoutes.ConvertAll(route => route.ResolvedTarget != protectedAlly ? route :
                            new BattleAttackTargetRoute { OriginalTarget = route.OriginalTarget,
                                ResolvedTarget = guard, RouteIndex = route.RouteIndex });
                    await action.ActionEffectProcess(group.Key, group.Value, offhand, aoe, () => done = true,
                        pursue, data, ignorePursue, groupRoutes, isNoRoll);
#else
                    await action.ActionEffectProcess(group.Key, group.Value, offhand, aoe, () => done = true, pursue, data, ignorePursue);
#endif
                    completed &= done;
                }
                if (impact.Pending.Count > 0) await Task.WhenAll(impact.Pending);
            }
            finally
            {
#if DEP_CURRENT
                if (guard != null) ValennaRuntime.ReplaceTargets(action, originalTargets);
#else
                if (guard != null) action.Targets = originalTargets;
#endif
                RoutedImpact.Value = previous;
            }
            if (completed) callback?.Invoke();
        }

        private static EDiceResult AttackOutcome(EDiceResult attack, bool held) =>
            attack.GetLevel() < EDiceResult.Success.GetLevel() ? attack : held ? EDiceResult.Fail : attack;

#if DEP_CURRENT
        [HarmonyPatch(typeof(BattleActiveBehaviorData), nameof(BattleActiveBehaviorData.Run),
            new[] { typeof(System.Action<BattleActiveBehaviorData>) })]
#else
        [HarmonyPatch(typeof(BattleActiveBehaviorData), nameof(BattleActiveBehaviorData.Run))]
#endif
        private static class FinishGuardedAction
        {
            private static void Prefix(BattleActiveBehaviorData __instance, out BattleActiveBehaviorData __state)
            {
                __state = RunningAction.Value;
                RunningAction.Value = __instance;
            }

            private static void Postfix(BattleActiveBehaviorData __instance, ref Task __result) =>
                __result = Finish(__result, __instance);

            private static void Finalizer(BattleActiveBehaviorData __state) => RunningAction.Value = __state;

            private static async Task Finish(Task original, BattleActiveBehaviorData action)
            {
                try { await original; }
                finally
                {
                    if (ActionReactions.TryGetValue(action, out var lifetime))
                    {
                        ActionReactions.Remove(action);
                        await FinishImpact(lifetime);
                    }
                }
            }
        }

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

#if DEP_CURRENT
        [HarmonyPatch(typeof(UIBattlePanel), nameof(UIBattlePanel.CreateDiceElement), new[] { typeof(List<BattleDiceData>), typeof(bool),
                typeof(DiceResultData) })]
#else
        [HarmonyPatch(typeof(UIBattlePanel), nameof(UIBattlePanel.CreateDiceElement), new[] { typeof(List<BattleDiceData>), typeof(bool) })]
#endif
        private static class ReadOneSidedAttack
        {
            private static void Prefix(List<BattleDiceData> __0)
            {
                RollBatch batch = Rolling.Value;
                if (ValennaHunt.IsExecution(batch?.Action) || batch?.IsCurrent != true || __0 == null) return;
                foreach (BattleDiceData entry in __0)
                {
                    BattleRole victim = entry?.TargetData?.Role;
                    if (entry?.SelfData?.Role != batch.Action.Self || victim == null ||
                        victim.IsAlly == batch.Action.Self.IsAlly || !Rolled(entry.SelfData)) continue;
                    if (batch.Paired.ContainsKey(victim)) continue;
                    // 原版单方攻击可能由预知补一次实际闪避；补骰失败后同样可援护。
                    bool extraDodgeLost = entry.TargetData.OriginExtraAttr == ERoleExtraAttribute.Dodge &&
                        Rolled(entry.TargetData) && entry.TargetData.GetLevel() < EDiceResult.Success.GetLevel() &&
                        batch.NativeDefences?.Exists(die => die?.Role == victim && !die.IsNoRoll) != true;
                    if (extraDodgeLost && FindGuard(batch, victim) != null)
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
                if (ValennaHunt.IsExecution(__instance)) return;
                RollBatch batch = Rolling.Value;
                if (RoutedImpact.Value is RollBatch routed && routed.Action == __instance)
                {
                    Impact.Value = routed;
                    return;
                }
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
#if DEP_CURRENT
                        impact.Attacks[victim] = new DiceResultData { Key = __instance.Self.Key, Result = __0 };
#else
                        impact.Attacks[victim] = new DiceResultData { Role = __instance.Self, Result = __0 };
#endif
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
                IEnumerable<Reaction> counters = impact.CountersAfterAction.Count == 0
                    ? (IEnumerable<Reaction>)impact.Reactions.Values : impact.CountersAfterAction;
                foreach (Reaction reaction in counters)
                    if (reaction.Counter && reaction.Resolved && CanAct(impact.Fight, reaction.Defender) &&
                        LucioBattle.IsPresent(impact.Action.Self) &&
                        (impact.CountersAfterAction.Count != 0 || impact.Countered.Add(reaction.Defender)))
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
                    impact.CountersAfterAction.Clear();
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
                    if (ActionReactions.TryGetValue(_impact.Action, out var decided) &&
                        (decided.Reactions.ContainsKey(target) || Covering(attacker, target) != null)) continue;
                    if (!_impact.Attacks.ContainsKey(target))
                    {
                        if (!CanReact(_impact.Fight, target)) continue;
                        var die = _impact.Action.RollDice;
                        _impact.Attacks.Add(target, Rolled(die) ? Snapshot(die) :
#if DEP_CURRENT
                            new DiceResultData { Key = attacker.Key, Result = EDiceResult.Success });
#else
                            new DiceResultData { Role = attacker, Result = EDiceResult.Success });
#endif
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
            if (impact?.Routed == true) return Task.CompletedTask;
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

        private static async Task PrepareReaction(RollBatch impact, BattleRole victim, DiceResultData attack, bool supportOnly = false)
        {
            BattleFightContent fight = impact.Fight;
            BattleRole attacker = impact.Action.Self;
            bool counter = !supportOnly && !impact.Countered.Contains(victim) && CanReact(fight, victim) && RoundStance(fight, victim).TrySpend();
            BattleRole defender = counter ? victim : supportOnly ? FindGuard(impact, victim) : null;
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
                BattleDialogue.GuideClash(attacker, defender);
                reaction.Visual = GuardVisual.TakePosition(impact, defender, victim, attacker);
                impact.Reactions.Add(victim, reaction);
                await reaction.Visual.Approach();
            }
            else impact.Reactions.Add(victim, reaction);
            if (!impact.IsCurrent || !CanAct(fight, defender)) return;

            DiceResultData roll = CreateCombat(defender);
            if (counter) await RollTogether(roll, attacker);
            else
            {
                attack = CreateCombat(attacker);
                await RollTogether(attack, defender, roll);
            }
            if (!impact.IsCurrent) return;
            reaction.Resolved = true;
            reaction.Held = HoldsAttack(roll.Result, attack.Result);
            if (reaction.Visual != null) await reaction.Visual.ShowDice(roll, attack, reaction.Held);
            else await ShowCounterDice(defender, roll, attack, reaction.Held, fight);
            roll.ClearDiceCount();
            roll.ClearDiceResultList();
            if (!counter)
            {
                attack.ClearDiceCount();
                attack.ClearDiceResultList();
            }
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

        private static DiceResultData CreateCombat(BattleRole role)
        {
            const EExploreSkill skill = EExploreSkill.Combat;
            return new CombatDefence {
#if DEP_CURRENT
                Key = role.Key, CheckType = EDiceValueType.Skill, CheckId = (int)skill, OriginSkill = skill,
#else
                Role = role, CheckType = EDiceValueType.Skill, CheckId = (int)skill, OriginSkill = skill,
#endif
                CheckNameKey = skill.GetLocalizationKeyData(), IsSkillCompareDice = true,
                CheckValue = BattleHelper.GetDiceCheckValue(role, skill, isCompareDice: true)
            };
        }

        private static async Task RollTogether(DiceResultData first, BattleRole opponent, DiceResultData second = null)
        {
            var previous = GuardRoll.Value;
            GuardRoll.Value = (first, second, opponent);
            var dice = new List<DiceResultData> { first };
            if (second != null) dice.Add(second);
            try { await BattleHelper.UpdateDiceResultData(dice); }
            finally { GuardRoll.Value = previous; }
        }

        internal static async Task<EDiceResult> RollCounterAttack(BattleRole actor, BattleRole target)
        {
            var attack = CreateCombat(actor);
            var dodge = new DiceResultData {
#if DEP_CURRENT
                Key = target.Key, CheckType = EDiceValueType.ExtraAttr, CheckId = (int)ERoleExtraAttribute.Dodge,
#else
                Role = target, CheckType = EDiceValueType.ExtraAttr, CheckId = (int)ERoleExtraAttribute.Dodge,
#endif
                OriginExtraAttr = ERoleExtraAttribute.Dodge, IsSkillCompareDice = true,
                CheckNameKey = ERoleExtraAttribute.Dodge.GetLocalizationKeyData(),
                CheckValue = BattleHelper.GetDiceCheckValue(target, extraType: ERoleExtraAttribute.Dodge, isCompareDice: true)
            };
            await RollTogether(attack, target, dodge);
            var result = AttackOutcome(attack.Result, HoldsAttack(dodge.Result, attack.Result));
            if (actor.Model is { } model && model != null && model.Hud != null)
                await PrefabSingleton<UIBattlePanel>.Instance.PlayCompareDiceAnim(attack, dodge, selfCompare: true);
            else if (BattleHelper.IsInBattle)
            {
                if (result.GetLevel() >= EDiceResult.Success.GetLevel()) await LucioBooks.RecoverOnClashWin(actor);
                else if (HoldsAttack(dodge.Result, attack.Result)) await LucioBooks.RecoverOnClashWin(target);
            }
            if (BattleHelper.IsInBattle && LucioBattle.IsPresent(actor) && LucioBattle.IsPresent(target))
                await LucioBattle.AfterGuardClash(actor, target);
            return result;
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
#if DEP_CURRENT
                Singleton<LocalizationHandler>.Instance.GetGlobalValue("对抗结果提示"), result.GetLocalizationKeyData().GetValue());
#else
                Singleton<LocalizationHandler>.Instance.GetGlobalValue("对抗结果提示"), result.GetLocalization().GetValue());
#endif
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
                if (!_resume && __2 != null && __4 != null && __1?.Count == 1 && __1[0] != null &&
                    CurrentImpact(__0) is RollBatch routed && routed.Routed &&
                    routed.Reactions.TryGetValue(__1[0], out var guard) && !guard.Counter)
                {
#if DEP_CURRENT
                    __result = CalculateRedirected(__0, __1[0], __2, __3, __4);
#else
                    __4.Clear();
                    __4.Add(new DamageResultData { Target = __1[0], DamageValue = BattleHelper.CalculationDamage(__2, __0, __1[0], __3) });
                    __result = Task.CompletedTask;
#endif
                    return false;
                }
                if (_resume || __1 == null || __2 == null || __4 == null ||
                    CurrentImpact(__0) is not RollBatch impact ||
                    !__1.Exists(role => role != null && impact.Attacks.ContainsKey(role))) return true;

                __result = Calculate(__0, __1, __2, __3, __4, impact);
                return false;
            }

#if DEP_CURRENT
            private static async Task CalculateRedirected(BattleRole attacker, BattleRole target, DamageData damage,
                DamageAdditionalData additional, List<DamageResultData> results)
            {
                results.Clear();
                int points = await BattleHelper.CalculationDamage(damage, attacker, target, additional);
                results.Add(new DamageResultData { Target = target, DamageValue = points });
            }
#endif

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
#if DEP_CURRENT
                        int points = await BattleHelper.CalculationDamage(damage, attacker, target, additional);
#else
                        int points = BattleHelper.CalculationDamage(damage, attacker, target, additional);
#endif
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

        // 技能事件可能延迟到 ActionEnd 才读取目标。全招沿用第一次援护的结果。
        [HarmonyPatch(typeof(BattleSkillBaseOption), nameof(BattleSkillBaseOption.GetTargets))]
        private static class GuardedOptionTargets
        {
            private static void Postfix(BattleActiveBehaviorData __0, ref List<BattleRole> __result)
            {
                if (__result == null || !ActionReactions.TryGetValue(__0, out var lifetime)) return;
                foreach (var pair in lifetime.Reactions)
                {
                    var guard = pair.Value;
                    if (guard.Held)
                    {
                        if (__result.Contains(pair.Key) || __result.Contains(guard.Defender))
                            __result = __result.FindAll(role => role != pair.Key && role != guard.Defender);
                    }
                    else if (!guard.Counter && __result.Contains(pair.Key))
                        __result = __result.ConvertAll(role => role == pair.Key ? guard.Defender : role);
                }
            }
        }

        private static Reaction Covering(BattleRole attacker, BattleRole target)
        {
            var action = RunningAction.Value;
            if (action == null || action.Self != attacker || !ActionReactions.TryGetValue(action, out var lifetime)) return null;
            foreach (var reaction in lifetime.Reactions.Values)
                if (!reaction.Counter && reaction.Resolved && reaction.Defender == target) return reaction;
            return null;
        }

        internal static int RawSupportReduction(BattleRole attacker, BattleRole target, DamageAdditionalData extra) =>
            extra?.SourceType == EDamageSourceType.BattleSkill ? Covering(attacker, target)?.Reduction ?? 0 : 0;

        internal static bool ReducesDamageDie => DamageDice.ReducesDamageDie;

        internal static int AfterManual(int damage) =>
            DamageDice.AfterBook > 0 ? Math.Max(0, damage - DamageDice.AfterBook) : damage;

        [HarmonyPatch(typeof(BattleHelper), nameof(BattleHelper.CalculationDamage))]
        private static class DamageDice
        {
#if DEP_CURRENT
            // 伤害计算现在可能跨帧等待。让每条异步执行链各自持有本次援护的减骰。
            private static readonly AsyncLocal<int> Reduction = new(), BookReduction = new();
            private static int _reduce { get => Reduction.Value; set => Reduction.Value = value; }
            internal static int AfterBook { get => BookReduction.Value; set => BookReduction.Value = value; }
#else
            [ThreadStatic] private static int _reduce;
            [ThreadStatic] internal static int AfterBook;
#endif
            internal static bool ReducesDamageDie => _reduce > 0 || AfterBook > 0;

            private static bool Prefix(BattleRole __1, ref BattleRole __2, DamageAdditionalData __3,
#if DEP_CURRENT
                ref Task<int> __result, out (int dice, int afterBook) __state)
#else
                ref int __result, out (int dice, int afterBook) __state)
#endif
            {
                __state = (_reduce, AfterBook);
                _reduce = 0;
                AfterBook = 0;
                if (__2 == null || __3?.SourceType != EDamageSourceType.BattleSkill) return true;
                Reaction reaction = null;
                CurrentImpact(__1)?.Reactions.TryGetValue(__2, out reaction);
                reaction ??= Covering(__1, __2);
                if (reaction?.Resolved != true) return true;

                if (reaction.Held || (!reaction.Counter && !LucioBattle.IsPresent(reaction.Defender)))
                {
#if DEP_CURRENT
                    __result = Task.FromResult(0);
#else
                    __result = 0;
#endif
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

#if DEP_CURRENT
            [HarmonyPatch]
            private static class RollAdjustment
            {
                private static MethodBase TargetMethod() => ValennaRuntime.DamageStep();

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
            }
#else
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
#endif

            private static int Subtract(int points) => _reduce > 0 ? Math.Max(0, points - _reduce) : points;
        }

#if DEP_CURRENT
        [HarmonyPatch(typeof(DamageData), nameof(DamageData.Play),
            new[] { typeof(BattleRole), typeof(List<BattleRole>), typeof(EventModifier), typeof(bool), typeof(bool),
                typeof(Game.SkillData.BattleSkillData), typeof(IReadOnlyList<BattleRole>), typeof(EventModifier), typeof(EventModifier), typeof(EventModifier), typeof(IReadOnlyList<BattleRole>) })]
#else
        [HarmonyPatch(typeof(DamageData), nameof(DamageData.Play),
            new[] { typeof(BattleRole), typeof(List<BattleRole>), typeof(EventModifier), typeof(bool), typeof(bool) })]
#endif
        private static class PreserveImpactCallback
        {
            private static void Prefix(BattleRole __0, List<BattleRole> __1, ref EventModifier __2)
            {
                if (Impact.Value is not RollBatch impact || impact.Action.Self != __0 || __2 == null ||
                    __1?.Exists(role => role != null && (impact.Attacks.ContainsKey(role) || impact.Reactions.ContainsKey(role))) != true)
                    return;
                EventModifier original = __2;
                __2 = async () =>
                {
                    RollBatch previous = Impact.Value;
                    var previousAction = RunningAction.Value;
                    Impact.Value = impact;
                    if (impact.Routed) RunningAction.Value = impact.Action;
                    try
                    {
                        if (!impact.IsCurrent) return;
                        foreach (BattleRole target in __1) await PrepareHit(__0, target);
                        if (!impact.IsCurrent) return;
                        await original();
                        if (impact.Pending.Count > 0) await Task.WhenAll(impact.Pending);
                    }
                    finally
                    {
                        Impact.Value = previous;
                        RunningAction.Value = previousAction;
                    }
                };
            }
        }

        [HarmonyPatch(typeof(BattleRole), nameof(BattleRole.OnHit))]
        private static class TakeHit
        {
            [HarmonyPriority(Priority.High)]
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
                if (__4?.BattleSkill?.Id == StrikeProfiles.ExecutionId || __2 == null ||
                    __3?.SourceType != EDamageSourceType.BattleSkill || __4?.Source != __0 ||
                    Impact.Value is not RollBatch impact || impact.Action.Self != __0 ||
                    !impact.Attacks.ContainsKey(__instance)) return true;
                if (impact.IsCurrent && impact.Reactions.TryGetValue(__instance, out Reaction reaction) &&
                    reaction.Resolved && reaction.Counter && !reaction.Held)
                    return true;
#if DEP_CURRENT
                __result = ResolveHit(impact, __instance, __0, __1, __2, __3, __4, __5, __6, __7, __8, __9);
#else
                __result = ResolveHit(impact, __instance, __0, __1, __2, __3, __4, __5, __6);
#endif
                impact.Pending.Add(__result);
                return false;
            }

            private static void Postfix(BattleRole __instance, BattleRole __0, Task __result)
            {
                if (Impact.Value is RollBatch impact && impact.Routed && impact.Action.Self == __0 &&
                    impact.Reactions.ContainsKey(__instance) && __result != null && !__result.IsCompleted)
                    impact.Pending.Add(__result);
            }
        }

        private static async Task ResolveHit(RollBatch impact, BattleRole victim, BattleRole attacker, int damage,
            DamageData damageData, DamageAdditionalData additional, DamageSourceRecord source,
#if DEP_CURRENT
            BattleSkillEffectLogData log, UnityAction callback,
                BattleSettlementContext context, int skillId, bool monsterSkill)
#else
            BattleSkillEffectLogData log, UnityAction callback)
#endif
        {
            await PrepareHit(attacker, victim);
            impact.Reactions.TryGetValue(victim, out Reaction reaction);
            RollBatch previous = Impact.Value;
            Impact.Value = null;
            try
            {
                if (!impact.IsCurrent) callback?.Invoke();
                else if (reaction?.Held == true) callback?.Invoke();
#if DEP_CURRENT
                else await victim.OnHit(attacker, damage, damageData, additional, source, log, callback, context, skillId, monsterSkill);
#else
                else await victim.OnHit(attacker, damage, damageData, additional, source, log, callback);
#endif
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
                if (!LucioShows.IsFighter(_actor.Role)) return;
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
                // 无可用援护姿势时仍展示两颗骰。
                var hud = defence.Role?.Model?.Hud;
                ShowDefenderResult(hud, defence, attack, held);
                var enemyHud = attack.Role?.Model?.Hud;
                ShowDefenderResult(enemyHud, attack, defence, !held);
                try
                {
                    if (!CanPlay())
                    {
                        if (hud != null || enemyHud != null) await new WaitForSeconds(0.65f);
                        return;
                    }
                    float end = (float)_show["movement"][2][0] / FrameRate;
                    while (CanPlay() && _elapsed < end)
                    {
                        PlayCues();
                        await AdvanceFrame(end);
                    }
                }
                finally
                {
                    if (hud != null) hud.ClearDiceShow();
                    if (enemyHud != null) enemyHud.ClearDiceShow();
                }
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
