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
using GamePlayEvent;
using HarmonyLib;
using MOD;
using static ValennaBattle.LucioKit;

namespace ValennaBattle
{
    internal static class LucioBattle
    {
        private sealed class RoundUse
        {
            internal int Round = -1;
            internal int SwordHits;
            internal int BurstRewards;
            internal bool Followed, Preparing;
        }

        private static readonly ConditionalWeakTable<BattleFightContent, ConditionalWeakTable<BattleRole, RoundUse>> Rounds =
            new ConditionalWeakTable<BattleFightContent, ConditionalWeakTable<BattleRole, RoundUse>>();
        private static readonly ConditionalWeakTable<BattleActiveBehaviorData, HashSet<BattleRole>> Clashes =
            new ConditionalWeakTable<BattleActiveBehaviorData, HashSet<BattleRole>>();
        private static readonly ConditionalWeakTable<object, HashSet<BattleRole>> HitMarks =
            new ConditionalWeakTable<object, HashSet<BattleRole>>();

        private static int AttackSkillId(BattleRole source, DamageAdditionalData extra) =>
            extra is LucioAttack.Segment segment ? segment.Attack.Skill.Id :
            source.CurrentBehaviourData?.BattleSkillData?.Id ?? 0;

        private static RoundUse UseInRound(BattleRole role)
        {
            BattleFightContent fight = BattleHelper.FightContent;
            var roles = Rounds.GetOrCreateValue(fight);
            if (!roles.TryGetValue(role, out RoundUse use) || use.Round != fight.Round)
            {
                // 准备协攻的异步任务只持有原轮次的记录。
                roles.Remove(role);
                use = new RoundUse { Round = fight.Round };
                roles.Add(role, use);
            }
            return use;
        }

        internal static bool IsPresent(BattleRole role) => StrikeSequence.CanHit(role) && !role.IsRemoved;

        internal static int Layers(BattleRole role, int id)
        {
            BuffData status = role?.Data?.BuffList == null ? null : role.GetBuff(id);
            return status == null || status.DisableBuff ? 0 : Math.Max(0, status.CurLayer);
        }

        private static int DuelLayers(BattleRole owner, BattleRole other) =>
            other != null && owner != null && owner.IsAlly != other.IsAlly && Has(owner, SwordsmanshipTrait)
                ? Math.Min(5, Layers(other, DuelStatus(owner))) : 0;

        internal static int CheckBonus(BattleRole owner, EDiceValueType type, int id, BattleRole opponent = null)
        {
            if (type == EDiceValueType.None) return 0;
            int bonus = 2 * Math.Min(5, Layers(owner, ManualBuff)) + 2 * DuelLayers(owner, opponent);
            if (Layers(owner, TendonBuff) > 0) bonus -= 5;
            return bonus;
        }

        internal static int RewardDice(BattleRole owner, BattleRole opponent) =>
            DuelLayers(owner, opponent) >= 3 ? 1 : 0;

        [HarmonyPatch(typeof(RoleData), nameof(RoleData.Speed), MethodType.Getter)]
        private static class BattleSpeed
        {
            [HarmonyPriority(Priority.Last)]
            private static void Postfix(RoleData __instance, ref int __result)
            {
                BattleRole role = __instance.Role;
                if (ValennaHunt.HasActiveMark(role)) { __result = 10; return; }
                if (ValennaBossBattle.IsGuide(role) && Layers(role,VergiliusRules.Heart)>0) __result+=50;
                int duel = Math.Max(Layers(role, DuelBuff), Layers(role, BossDuelBuff));
                __result += 5 * Layers(role, ManualBuff)
                    - 5 * Layers(role, TendonBuff) - (duel >= 3 ? 10 : 0);
            }
        }

        [HarmonyPatch(typeof(RoleData), nameof(RoleData.Dodge), MethodType.Getter)]
        private static class TendonDodge
        {
            private static void Postfix(RoleData __instance, ref int __result) =>
                __result = Math.Max(0, __result - 5 * Layers(__instance.Role, TendonBuff));
        }

        internal static int SkillStatusLayers(BattleRole source, int id, int count)
        {
            if (count <= 0 || count == int.MaxValue) return count;
            int manual = Layers(source, ManualBuff);
            return count + (id == StrikeProfiles.TremorId && manual >= 3 ||
                id == StrikeProfiles.BurnId && manual >= 5 ? 1 : 0);
        }

        internal static int SkillCheckBonus(DiceResultData dice, List<DiceResultData> rolls)
        {
            var action = dice.Role?.CurrentBehaviourData;
            if (action?.IsRunning != true || !ReferenceEquals(action.RollDice, dice) ||
                dice.CheckId != (int)EExploreSkill.Combat || !LucioShows.IsFighter(dice.Role)) return 0;
            BattleRole target = action.Targets.Find(role => IsPresent(role) && role.IsAlly != dice.Role.IsAlly);
            if (target == null) return 0;
            int duel = Layers(target, DuelStatus(dice.Role));
            return action.BattleSkillData?.Id switch {
                885301 when rolls.Exists(other => other?.Role == target && !other.IsNoRoll &&
                    other.CheckType != EDiceValueType.None && other.CheckValue > 0 && other.FixedResult == EDiceResult.None &&
                    (dice.IsSkillCompareDice || other.IsSkillCompareDice || other.OriginExtraAttr == ERoleExtraAttribute.Dodge))
                    && Tremor.CountLayers(target) >= 3 => 5,
                885303 when duel >= 2 => 5,
                885304 => 5 * (Math.Min(5, duel) / 2),
                _ => 0
            };
        }

        internal static BattleRole CheckOpponent(DiceResultData dice, List<DiceResultData> rolls)
        {
            BattleRole role = dice.Role;
            if (!Has(role, SwordsmanshipTrait) || !BattleHelper.IsInBattle) return null;
            BattleRole guardOpponent = LucioGuard.OpponentOf(dice);
            if (guardOpponent != null) return guardOpponent;
            // 防守骰面向发起本次行动的人，攻击方的共用骰以该行动的主目标为准。
            if (rolls?.Count > 1 && rolls[0]?.Role != role && rolls[0]?.Role is BattleRole attacker &&
                attacker.IsAlly != role.IsAlly && attacker.CurrentBehaviourData?.IsRunning == true &&
                attacker.CurrentBehaviourData.Targets.Contains(role))
                return attacker;
            var action = role?.CurrentBehaviourData;
            return action?.IsRunning == true ? action.Targets.Find(other => IsPresent(other) && other.IsAlly != role.IsAlly) : null;
        }

        internal static async Task AfterClash(BattleActiveBehaviorData action, BattleRole attacker, BattleRole defender)
        {
            bool attackTrait = Has(attacker, DuelTrait);
            bool defendTrait = Has(defender, DuelTrait);
            if ((!attackTrait && !defendTrait) || !Clashes.GetOrCreateValue(action).Add(defender)) return;
            if (attackTrait) await MarkDuelOpponent(attacker, defender);
            if (defendTrait) await MarkDuelOpponent(defender, attacker);
        }

        internal static Task AfterGuardClash(BattleRole guard, BattleRole attacker) =>
            Has(guard, DuelTrait) ? MarkDuelOpponent(guard, attacker) : Task.CompletedTask;

        private static async Task MarkDuelOpponent(BattleRole owner, BattleRole opponent)
        {
            int id = DuelStatus(owner);
            if (IsPresent(opponent) && Layers(opponent, id) < 5)
                await opponent.AddBuff(owner, id);
        }

        internal static void TremorBurst(BattleRole source)
        {
            if (!Fighting() || !IsPresent(source) || (!Equipped(source, SwordId) && !Equipped(source, CutlassId))) return;
            RoundUse use = UseInRound(source);
            if (use.BurstRewards < 3 && ValennaNextRoundBuffs.Queue(source, source, AttackLevelBuff, applications: 2))
                use.BurstRewards++;
        }

        private static bool Fighting() => BattleHelper.IsInBattle && !BattleHelper.GameOptionIsBreak &&
            StrikeSequence.CanContinueBattle(BattleHelper.FightContent);

        private static bool WithWeapon(BattleRole source, MOD_Dynamic_Item weapon, int id, int skillId)
        {
            return ValennaKit.IsItem(weapon, id) || (skillId is >= 885301 and <= 885305 && Equipped(source, id));
        }

        private static bool IsAttack(DamageAdditionalData data) =>
            (data?.SourceType is EDamageSourceType.BattleSkill or EDamageSourceType.Pursuit or EDamageSourceType.StrickBack) &&
            data.MagicId == 0;

        internal static DamageBonus Bonuses(DamageAdditionalData extra, BattleRole source, BattleRole target, DamageData data)
        {
            bool exclusive = false;
            int duel = DuelLayers(source, target);
            int defendingDuel = DuelLayers(target, source);
            int flat = (duel >= 2 ? 1 : 0) + (duel >= 4 ? 1 : 0) - (Layers(source, TendonBuff) > 0 ? 1 : 0);
            int outgoing = 2 * duel + 5 * Math.Min(5, Layers(source, ManualBuff));
#if DEP_CURRENT
            outgoing += VergiliusAttack.Bonus(source,extra);
#endif
            if (extra is LucioAttack.Segment deer && deer.Attack.Skill.Id == LucioActions.Deer)
                outgoing += 20 * deer.Attack.ManualAtUse;
            int incoming = 5 * defendingDuel + 5 * Math.Min(5, Layers(target, ManualBuff));
            if (IsAttack(extra) && source != null && target.IsAlly != source.IsAlly)
            {
                int skillId = AttackSkillId(source, extra);
                if (WithWeapon(source, extra.Weapon, CutlassId, skillId))
                    outgoing += 2 * Math.Min(10, Tremor.CountLayers(target));
                exclusive = skillId is >= 885301 and <= 885305;
            }
            return new DamageBonus { Flat = flat, Outgoing = outgoing, Incoming = incoming,
                Half = ValennaBossBattle.FightingAlone(BattleHelper.FightContent, source), ExcludeAttackLevel = exclusive };
        }

        internal static int CounterDamage(int damage, DamageAdditionalData extra) =>
            extra is LucioAttack.Segment segment ? segment.Attack.CounterDamage(damage) : damage;

        internal static async Task GrantManual(BattleRole source)
        {
            if (Fighting() && IsPresent(source) && Layers(source, ManualBuff) < 5)
                await source.AddBuff(source, ManualBuff);
        }

        internal static async Task AfterValennaAttack(BattleRole valenna, BattleRole target)
        {
            if (!Fighting() || !(ValennaPlugin.IsValennaPartner(valenna) || ValennaBossEncounter.IsBoss(valenna)) || !IsPresent(target) ||
                target.IsAlly == valenna.IsAlly) return;
            var fight = BattleHelper.FightContent;
            int round = fight.Round;
            bool Current() => Fighting() && ReferenceEquals(BattleHelper.FightContent, fight) && fight.Round == round && IsPresent(target);
            foreach (BattleRole role in (valenna.IsAlly ? (IEnumerable<BattleRole>)fight.Allies : fight.CurWaveEnemies).ToArray())
            {
                if (!Current()) break;
                if (!LucioShows.IsFighter(role) || !Has(role, ManualTrait) || !IsPresent(role) ||
                    role.IsAlly != valenna.IsAlly || role.IsUnableAct) continue;
                RoundUse use = UseInRound(role);
                if (use.Followed || use.Preparing) continue;
                use.Preparing = true;
                try
                {
                    await LucioActions.FollowUp(role, target, () =>
                    {
                        if (!Current() || !ReferenceEquals(UseInRound(role), use) || use.Followed ||
                            !IsPresent(role) || role.IsUnableAct) return false;
                        use.Followed = true;
                        ValennaEventAudio.Announce("followUp", valenna, role);
                        return true;
                    });
                }
                catch (Exception error) { ValennaPlugin.Instance.Report(error); }
                finally { use.Preparing = false; }
            }
        }

        [HarmonyPatch(typeof(BattleRole), nameof(BattleRole.OnHit))]
        private static class HitRules
        {
            private static void Postfix(BattleRole __instance, BattleRole __0, DamageAdditionalData __3, bool __runOriginal, ref Task __result)
            {
                if (!__runOriginal || !Fighting() || __0 == null || __0.IsAlly == __instance.IsAlly || !IsAttack(__3)) return;
                bool mark = false;
                if (Has(__0, DuelTrait))
                {
                    var action = __0.CurrentBehaviourData;
                    object key = __3.SourceType == EDamageSourceType.BattleSkill && action?.IsRunning == true ? (object)action : __3;
                    mark = __3 is LucioAttack.Segment segment ? segment.FirstMark(__instance) :
                        HitMarks.GetOrCreateValue(key).Add(__instance);
                }
                if (mark || Has(__0, SwordsmanshipTrait) || Equipped(__0, SwordId))
                    __result = Resolve(__result, __instance, __0, __3, mark);
                if (__3 is LucioAttack.Segment hit && !hit.Landed)
                {
                    hit.Landed = true;
                    __result = hit.OnContact(__result, __instance);
                }
            }

            private static async Task Resolve(Task original, BattleRole target, BattleRole source,
                DamageAdditionalData extra, bool mark)
            {
                await original;
                if (!Fighting() || !IsPresent(source) || !IsPresent(target)) return;
                int skillId = AttackSkillId(source, extra);
                if (mark) await MarkDuelOpponent(source, target);
                if (WithWeapon(source, extra.Weapon, SwordId, skillId))
                {
                    RoundUse use = UseInRound(source);
                    if (use.SwordHits < 2)
                    {
                        use.SwordHits++;
                        await target.AddBuff(source, StrikeProfiles.TremorId);
                    }
                }
                if (DuelLayers(source, target) == 5)
                    for (int i = 0; i < 3 && IsPresent(target) && Layers(target, TendonBuff) < 3; i++)
                        await target.AddBuff(source, TendonBuff);
            }
        }

#if DEP_CURRENT
        [HarmonyPatch(typeof(BattleActiveBehaviorData), nameof(BattleActiveBehaviorData.TriggeOptionEffect),
            new[] { typeof(EBattleSkillTrigger), typeof(ParamTransmitionData),
                typeof(DiceResultData) })]
#else
        [HarmonyPatch(typeof(BattleActiveBehaviorData), nameof(BattleActiveBehaviorData.TriggeOptionEffect),
            new[] { typeof(EBattleSkillTrigger), typeof(ParamTransmitionData) })]
#endif
        private static class AttackEvents
        {
            private static void Postfix(BattleActiveBehaviorData __instance, EBattleSkillTrigger __0, ref Task __result)
            {
                if (!Fighting()) return;
                if (__0 == EBattleSkillTrigger.ActionEnd && __instance.IsAttackAction &&
                    (ValennaPlugin.IsValennaPartner(__instance.Self) || ValennaBossEncounter.IsBoss(__instance.Self)))
                    __result = FollowValenna(__result, __instance);
            }

            private static async Task FollowValenna(Task original, BattleActiveBehaviorData action)
            {
                await original;
                if (!Fighting()) return;
                BattleRole target = action.Targets.Find(role => IsPresent(role) && role.IsAlly != action.Self.IsAlly);
                await AfterValennaAttack(action.Self, target);
            }
        }

        [HarmonyPatch(typeof(BattleRole), nameof(BattleRole.TriggerBuffs), new[] { typeof(EBuffTriggerType), typeof(object[]) })]
        private static class StatusCleanup
        {
            private static void Postfix(BattleRole __instance, EBuffTriggerType __0, ref Task __result)
            {
                if (__0 == EBuffTriggerType.RoundEnd && __instance.Data?.BuffList?.Exists(
                    buff => buff?.Id == TendonBuff) == true)
                    __result = RoundEnd(__result, __instance);
                else if (__0 == EBuffTriggerType.BattleEnd && __instance.Data?.BuffList?.Exists(
                    buff => buff?.Id is DuelBuff or TendonBuff or ManualBuff or BossDuelBuff) == true)
                    __result = BattleEnd(__result, __instance);
            }

            private static async Task RoundEnd(Task original, BattleRole role)
            {
                await original;
                var tendon = role.GetBuff(TendonBuff);
                if (tendon?.CurLayer > 0) await tendon.ChangeLayer(role, -1);
            }

            private static async Task BattleEnd(Task original, BattleRole role)
            {
                await original;
                if (role.GetBuff(BossDuelBuff) != null) await role.RemoveBuff(BossDuelBuff, showChangeTip: false);
                foreach (int id in new[] { DuelBuff, TendonBuff, ManualBuff })
                    if (role.GetBuff(id) != null) await role.RemoveBuff(id, showChangeTip: false);
            }
        }

        [HarmonyPatch(typeof(BattleActiveBehaviorData), nameof(BattleActiveBehaviorData.ClearOnActionEnd))]
        private static class ClearClash
        {
            private static void Postfix(BattleActiveBehaviorData __instance)
            {
                Clashes.Remove(__instance);
                HitMarks.Remove(__instance);
            }
        }

        [HarmonyPatch(typeof(BattleFightContent), nameof(BattleFightContent.UninstallOnRestart))]
        private static class Restart
        {
            private static void Prefix(BattleFightContent __instance) => Rounds.Remove(__instance);
        }
    }
}
