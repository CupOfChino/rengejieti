using CustomBattleBg.Status;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using BattleSkillEvent;
using Game;
using Game.SkillData;
using HarmonyLib;
using MOD;
using UnityEngine;

namespace ValennaBattle
{
    // 原版会将范围攻击按各目标的判定结果分组回调。收齐结果后，同一次出手只播放一次。
    internal sealed class LucioAttack : IBurstContact
    {
        BattleRole IBurstContact.Actor => Actor;
        Task IBurstContact.CreditKill(Task damage, BattleRole target) => CreditKill(damage, target);

        private static readonly ConditionalWeakTable<BattleActiveBehaviorData, LucioAttack> Actions =
            new ConditionalWeakTable<BattleActiveBehaviorData, LucioAttack>();
        private readonly Dictionary<BattleRole, EDiceResult> _results = new Dictionary<BattleRole, EDiceResult>();
        private readonly Dictionary<BattleRole, LostClashHit> _lostClashes = new();
        private readonly HashSet<BattleRole> _marked = new HashSet<BattleRole>();
        private readonly Dictionary<BattleRole, (int Duel, int Flat)> _targets = new();
        private readonly HashSet<BattleRole> _kills = new();
        private readonly BattleFightContent _fight = BattleHelper.FightContent;
        internal readonly int ManualAtUse;
        internal readonly BattleSkillData Skill;
        internal readonly BattleRole Actor;
        internal readonly bool AreaAttack;
        private BattleRole _huntPrimary;
        private bool _halfCounter, _played;
        private readonly HashSet<BattleRole> _attempted = new();
        private bool _roundHalfUp = true;

        private LucioAttack(BattleRole actor, BattleSkillData skill, IEnumerable<BattleRole> targets, bool areaAttack = false)
        {
            Actor = actor;
            Skill = skill;
            AreaAttack = areaAttack;
            ManualAtUse = Math.Min(5, LucioBattle.Layers(actor, LucioKit.ManualBuff));
            foreach (BattleRole target in targets)
                if (LucioBattle.IsPresent(target)) TargetAtUse(target);
        }

        private (int Duel, int Flat) TargetAtUse(BattleRole target)
        {
            if (_targets.TryGetValue(target, out var snapshot)) return snapshot;
            int flat = Skill.Id is 885302 or 885303
                ? (int)Math.Min(2, (Tremor.CountLayers(target) + (long)LucioBattle.Layers(target, StrikeProfiles.BurnId)) / 6)
                : 0;
            return _targets[target] = (LucioBattle.Layers(target, LucioKit.DuelStatus(Actor)), flat);
        }

        private static LucioAttack Start(BattleActiveBehaviorData action) =>
            new LucioAttack(action.Self, action.BattleSkillData, action.Targets,
                action.IsAOEAction || action.TargetSelectType == ETargetSelect.Enemy_All)
            { _huntPrimary = action.BattleSkillData.Id == LucioActions.Deer ? LucioActions.TakePrimary(action) : null };

        internal sealed class Segment : DamageAdditionalData, IBurstHit
        {
            internal LucioAttack Attack;
            public Tremor.BurstFeedback Feedback { get; set; }
            internal int Index;
            internal bool Landed;
            internal LostClashHit LostClash;
            private bool _effectsStarted;
            internal bool BurstsOnDamage => IsBurstContact(Attack.Skill.Id, Index);
            internal bool FirstMark(BattleRole target) => Attack._marked.Add(target);

            internal async Task OnContact(Task previous, BattleRole target)
            {
                await previous;
                if (_effectsStarted) return;
                _effectsStarted = true;
                await Attack.ApplyContact(target, Index, Feedback);
            }
        }

#if !DEP_CURRENT
        [HarmonyPatch(typeof(BattleActiveBehaviorData), nameof(BattleActiveBehaviorData.ActionEffectProcess))]
#endif
        private static class CollectHits
        {
#if !DEP_CURRENT
            private static void Prefix(BattleActiveBehaviorData __instance, EDiceResult __0, List<BattleRole> __1) =>
                Collect(__instance, __0, __1);
#endif
            internal static void Collect(BattleActiveBehaviorData __instance, EDiceResult __0, List<BattleRole> __1)
            {
                var skill = __instance.BattleSkillData;
                if (skill == null || !LucioShows.IsAttackSkill(skill.Id) || !LucioShows.IsFighter(__instance.Self) ||
                    __1 == null) return;
                bool success = __0.GetLevel() >= EDiceResult.Success.GetLevel();
                if (__0 == EDiceResult.None) return;
                var attack = Actions.GetValue(__instance, Start);
                if (attack._played) return;
                foreach (BattleRole target in __1)
                    if (LucioBattle.IsPresent(target) && target.IsAlly != attack.Actor.IsAlly &&
                        target.CheckCanBeSelectedAsTarget(attack.Actor))
                    {
                        attack._attempted.Add(target);
                        attack.TargetAtUse(target);
                        if (!success && (skill.Id != LucioActions.Deer ||
                            !ValennaPrescience.IsClashFollowThrough(__instance, target, __0))) continue;
                        attack._results[target] = __0;
                        if (!success && !attack._lostClashes.ContainsKey(target))
                            attack._lostClashes.Add(target, new LostClashHit());
                    }
            }
        }

#if DEP_CURRENT
        [HarmonyPatch(typeof(BattleActiveBehaviorData), "TriggerHandOptionEffect")]
#else
        [HarmonyPatch(typeof(BattleActiveBehaviorData), nameof(BattleActiveBehaviorData.TriggeOptionEffect),
            new[] { typeof(EBattleSkillTrigger), typeof(ParamTransmitionData) })]
#endif
        private static class FinishAction
        {
            internal static Task Resolve(Task prior, BattleActiveBehaviorData action, LucioAttack attack)
            {
                if (attack._played) return prior;
                attack._played = true;
                var victims = (attack._attempted.Count == 0 ? attack._targets.Keys.AsEnumerable() : attack._attempted)
                    .Where(t => t.IsAlly != attack.Actor.IsAlly && LucioBattle.IsPresent(t)).ToArray();
                return Play(prior, action, attack, victims);
            }
            private static void Postfix(BattleActiveBehaviorData __instance, EBattleSkillTrigger __0, ref Task __result)
            {
                if (__0 == EBattleSkillTrigger.ActionStart)
                {
                    Actions.Remove(__instance);
                    if (LucioShows.IsAttackSkill(__instance.BattleSkillData?.Id ?? 0) && LucioShows.IsFighter(__instance.Self))
                        Actions.Add(__instance, Start(__instance));
                }
                if (__0 != EBattleSkillTrigger.ActionEnd || !Actions.TryGetValue(__instance, out var attack)) return;
                Actions.Remove(__instance);
                __result = Resolve(__result, __instance, attack);
            }

            private static async Task Play(Task original, BattleActiveBehaviorData action, LucioAttack attack, BattleRole[] victims)
            {
                await original;
                await LucioGuard.PlaySavedImpact(action, () => LucioShows.Play(attack, victims));
                if (attack.Skill.Id != LucioActions.Deer || !StrikeSequence.CanContinueBattle(attack._fight) ||
                    BattleHelper.GameOptionIsBreak) return;
                if (attack.AreaAttack && attack._huntPrimary != null)
                {
                    var primary = attack._huntPrimary;
                    int duel = LucioKit.DuelStatus(attack.Actor);
                    if (primary.Data != null && primary.GetBuff(duel) != null)
                        await primary.RemoveBuff(duel);
                    ValennaNextRoundBuffs.Queue(attack.Actor, attack.Actor, LucioKit.AttackLevelBuff, applications: 6);
                    ValennaNextRoundBuffs.Queue(attack.Actor, attack.Actor, LucioKit.HasteBuff, applications: 2);
                }
                await LucioBattle.GrantManual(attack.Actor);
            }
        }

        internal static Task Resolve(BattleActiveBehaviorData action, EDiceResult result, List<BattleRole> targets,
            HashSet<BattleRole> dodged)
        {
            Task prior = Task.CompletedTask;
            CollectHits.Collect(action, result, targets);
            if (!Actions.TryGetValue(action, out var attack)) return prior;
            foreach (var victim in dodged)
            {
                attack._results.Remove(victim);
                attack._lostClashes.Remove(victim);
            }
            if (attack._attempted.Count == 0 ||
                (attack.AreaAttack && attack._targets.Keys.Any(t => LucioBattle.IsPresent(t) && !attack._attempted.Contains(t))))
                return prior;
            return FinishAction.Resolve(prior, action, attack);
        }

        internal static LucioAttack Counter(BattleRole actor, BattleRole target, bool weakened, EDiceResult result)
        {
            var skill = actor.Data.BattleSkills?.Find(entry => entry?.Id == LucioGuard.CounterSkill)
#if DEP_CURRENT
                ?? new BattleSkillData { RoleKey = actor.Key, Id = LucioGuard.CounterSkill };
            if (skill.Config == null) skill.Reload(actor.Key);
#else
                ?? new BattleSkillData { Role = actor, Id = LucioGuard.CounterSkill };
            if (skill.Config == null) skill.Reload(actor);
#endif
            var attack = new LucioAttack(actor, skill, new[] { target }) { _halfCounter = weakened };
            if (result.GetLevel() >= EDiceResult.Success.GetLevel()) attack._results[target] = result;
            return attack;
        }

        internal bool Connected(BattleRole target) => _results.ContainsKey(target);

        internal int CounterDamage(int points)
        {
            if (!_halfCounter || points <= 0) return points;
            int half = points / 2;
            if ((points & 1) == 0) return half;
            // 两段各 1 点时依次造成 1、0 点，总伤害正好减半。
            if (_roundHalfUp) half++;
            _roundHalfUp = !_roundHalfUp;
            return half;
        }

        internal async Task Hit(BattleRole target, int index, Tremor.BurstFeedback feedback)
        {
            if (!LucioBattle.IsPresent(Actor) || !LucioBattle.IsPresent(target) ||
                !_results.TryGetValue(target, out EDiceResult result)) return;
            await LucioGuard.PrepareHit(Actor, target);
            if (!LucioBattle.IsPresent(Actor) || !LucioBattle.IsPresent(target) || BattleHelper.GameOptionIsBreak) return;
            DamageData damage = Skill.Config.CustomDamage.Clone();
            damage.Value = (LucioShows.RollDie(Skill.Id, index) + TargetAtUse(target).Flat).ToString();
            damage.DB_Bonus = StrikeProfiles.AttackDbMultiplier;
            var weapon = Skill.CurrentWeapon ?? Actor.Data.Weapons?.Find(item =>
                item?.Config?.Weapon?.AttackType == EAttackType.Melee);
            _lostClashes.TryGetValue(target, out var lostClash);
            var additional = new Segment
            {
                Attack = this, Index = index, Feedback = feedback, DiceResult = result, Weapon = weapon,
                IsWeaponDamage = weapon != null, LostClash = lostClash,
                EnableChangeDamageValue = true, SourceType = EDamageSourceType.BattleSkill
            };
            var source = new DamageSourceRecord
            {
                Source = Actor, BattleSkill = Skill, SourceType = DamageSourceRecord.EDamageSourceType.BattleSkill
            };
            var log = new BattleSkillEffectLogData
            {
                LogType = EBattleLogType.BattleSkill, EffectType = EBattleLogEffectType.Damage
            };
#if DEP_CURRENT
            int points = await BattleHelper.CalculationDamage(damage, Actor, target, additional);
#else
            int points = BattleHelper.CalculationDamage(damage, Actor, target, additional);
#endif
            await target.OnHit(Actor, Mathf.Max(0, points), damage, additional, source, log);
        }

        private static (int Tremor, int Burn, bool Scorch, int Bursts, int Haste) ContactEffects(
            int skill, int index, int duel, bool hasManual)
        {
            var stage = (skill, index);
            int tremor = stage switch {
                (885301, 0 or 1) or (885305, 1) => 1,
                (885302, 0) or (885303, 0 or 1) => 2,
                (885304, 0 or 1) => duel >= 2 ? 3 : 2, _ => 0
            };
            int burn = stage switch {
                (885302, 1) => 1, (885304, 0 or 1) => duel >= 3 ? 3 : 2, _ => 0
            };
            int bursts = stage switch {
                (885302, 2) => 1, (885303, 2) => hasManual ? 2 : 1,
                (885304, 2 or 3) => 2, _ => 0
            };
            return (tremor, burn, stage is (885303, 1) or (885304, 2), bursts, stage == (885303, 2) ? 2 : 0);
        }

        internal static bool IsBurstContact(int skill, int index) =>
            (skill, index) is (885302 or 885303, 2) or (LucioActions.Deer, 2 or 3);

        private async Task ApplyContact(BattleRole target, int index, Tremor.BurstFeedback feedback)
        {
            int duel = TargetAtUse(target).Duel;
            if (!StrikeSequence.CanContinueBattle(_fight) || BattleHelper.GameOptionIsBreak || !LucioBattle.IsPresent(Actor)) return;
            var effects = ContactEffects(Skill.Id, index, duel, LucioBattle.Layers(Actor, LucioKit.ManualBuff) > 0);
            if (effects.Haste > 0)
                ValennaNextRoundBuffs.Queue(Actor, Actor, LucioKit.HasteBuff, applications: effects.Haste);
            if (LucioBattle.IsPresent(target))
            {
                if (effects.Tremor > 0)
                {
#if DEP_CURRENT
                    await CustomBattleBg.Status.BattleStatus.Grant(Actor, target, StrikeProfiles.TremorId,
                        ValennaHeart.SkillLayers(Actor, effects.Tremor, isTremor: true), true, null);
#else
                    BuffData buff = Singleton<ResManager>.Instance.BuffFactory.GetData(StrikeProfiles.TremorId);
                    if (buff?.Config != null)
                    {
                        buff.CurLayer = ValennaHeart.SkillLayers(Actor, effects.Tremor, isTremor: true);
                        await target.AddBuff(Actor, buff);
                    }
#endif
                }
                if (effects.Burn > 0)
                    await BattleStatus.Grant(Actor, target, StrikeProfiles.BurnId,
                        LucioBattle.SkillStatusLayers(Actor, StrikeProfiles.BurnId, effects.Burn), true, null);
                if (effects.Scorch && Tremor.CountLayers(target) > 0)
                    await Tremor.ConvertOnContact(Actor, target, Skill.Id == LucioActions.Deer);
                int bursts = effects.Bursts;
                if (bursts > 0 && _lostClashes.TryGetValue(target, out var lostClash))
                    bursts = lostClash.LimitBursts(target);
                if (bursts > 0)
                    await Tremor.BurstBatch(Actor, target, bursts, this, feedback);
            }
        }

        internal async Task CreditKill(Task damage, BattleRole target)
        {
            await damage;
            if (Skill.Id == LucioActions.Deer && target.IsDeath && StrikeSequence.CanContinueBattle(_fight) && _kills.Add(target))
                await LucioBattle.GrantManual(Actor);
        }

        // 纵斩、猎人末刀及解鹿后两刀从本段扣血进入引爆。血障等绕过扣血的分支沿用命中收尾。
        [HarmonyPatch]
        private static class BurstDamageNumber
        {
            private static MethodBase TargetMethod()
            {
#if DEP_CURRENT
                var entry = AccessTools.Method(typeof(BattleRole), "SetDamageCore");
#else
                var entry = AccessTools.Method(typeof(BattleRole), nameof(BattleRole.SetDamage));
#endif
                return AccessTools.Method(entry.GetCustomAttribute<AsyncStateMachineAttribute>().StateMachineType,
                    nameof(IAsyncStateMachine.MoveNext));
            }

            private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions, MethodBase original)
            {
                var code = instructions.ToList();
#if DEP_CURRENT
                var change = AccessTools.Method(typeof(GameNetRoleTrigger), nameof(GameNetRoleTrigger.Attr), new[] {
                    typeof(BattleRole), typeof(bool), typeof(ChangeAttrData), typeof(string), typeof(bool),
                    typeof(bool), typeof(BattleRole), typeof(bool)
                });
#else
                var change = AccessTools.Method(typeof(RoleData), nameof(RoleData.ChangeAttr), new[] {
                    typeof(bool), typeof(ChangeAttrData), typeof(string), typeof(bool), typeof(bool), typeof(BattleRole)
                });
#endif
                var role = AccessTools.Field(original.DeclaringType, "<>4__this");
                var hit = AccessTools.Field(original.DeclaringType, "hitData");
                if (role?.FieldType != typeof(BattleRole) || hit?.FieldType != typeof(RoleHitData) ||
                    change == null || code.Count(instruction => instruction.Calls(change)) != 1)
                {
                    ValennaPlugin.Instance.Warn("扣血流程已变更，卢西奥的当刀引爆改在命中收尾结算。");
                    return code;
                }
                code.InsertRange(code.FindIndex(instruction => instruction.Calls(change)) + 1, new[] {
                    new CodeInstruction(OpCodes.Ldarg_0), new CodeInstruction(OpCodes.Ldfld, role),
                    new CodeInstruction(OpCodes.Ldarg_0), new CodeInstruction(OpCodes.Ldfld, hit),
                    new CodeInstruction(OpCodes.Call, AccessTools.Method(typeof(BurstDamageNumber), nameof(AfterNumber)))
                });
                return code;
            }

            private static Task AfterNumber(Task health, BattleRole target, RoleHitData hit) =>
                hit?.AddData is Segment segment && segment.BurstsOnDamage && hit.Attacker == segment.Attack.Actor &&
                target.IsAlly != hit.Attacker.IsAlly ? segment.OnContact(health, target) : health;
        }

        // 直接击杀跟随实际伤害段。灼热击杀由对应的引爆报告，同一目标只记一次。
        [HarmonyPatch(typeof(BattleRole), nameof(BattleRole.SetDamage))]
        private static class DeerKill
        {
            private static void Prefix(BattleRole __instance, uint __0, RoleHitData __3, out LucioAttack __state)
            {
                __state = __0 > 0 && !__instance.IsDeath && __3?.AddData is Segment hit &&
                    hit.Attack.Skill.Id == LucioActions.Deer && __3.Attacker == hit.Attack.Actor &&
                    __instance.IsAlly != hit.Attack.Actor.IsAlly ? hit.Attack : null;
            }

            private static void Postfix(BattleRole __instance, LucioAttack __state, ref Task __result)
            {
                if (__state != null) __result = __state.CreditKill(__result, __instance);
            }
        }
    }
}
