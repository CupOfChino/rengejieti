using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using Game;
using Game.SkillData;
using HarmonyLib;
using UnityEngine;
using UnityEngine.UI;

namespace ValennaBattle
{
    internal static class ValennaHunt
    {
        private static readonly ConditionalWeakTable<BattleFightContent, Dictionary<bool, Hunt>> Hunts = new();

        private sealed class Hunt
        {
            internal BattleRole Owner;
            internal BattleRole Prey;
            internal bool IsBoss;
            internal BuffData BossMark;
            internal int RenewInRound;
            // 一个阵营只抽一个猎物。伤害的小数余量按出手人保存。
            internal readonly Dictionary<BattleRole, int> Hunters = new();
            internal BattleRole ConsumedPrey;
            internal int ConsumedRound = -1;

            internal bool Includes(BattleRole actor) => actor != null && Hunters.ContainsKey(actor);
        }

        private static Hunt ForSide(bool ally)
        {
            BattleFightContent fight = BattleHelper.FightContent;
            return BattleHelper.IsInBattle && fight != null && Hunts.TryGetValue(fight, out var sides) &&
                sides.TryGetValue(ally, out var hunt) ? hunt : null;
        }

        internal static bool IsMarkedBy(BattleRole owner, BattleRole target)
        {
            Hunt hunt = owner == null ? null : ForSide(owner.IsAlly);
            return hunt != null && hunt.Includes(owner) && hunt.Prey == target && FindMark(hunt) != null;
        }

        internal static bool IsExecution(BattleActiveBehaviorData action) =>
            action?.BattleSkillData?.Id == StrikeProfiles.ExecutionId;

#if DEP_CURRENT
        // 即使不生成对抗骰，正式版命中前仍有独立的强制闪避分支。
        [HarmonyPatch(typeof(BattleActiveBehaviorData), "ResolveForcedDodgesBeforeAttackEffect")]
        private static class ExecutionCannotBeDodged
        {
            private static bool Prefix(BattleActiveBehaviorData __instance,
                ref Task<List<BeforeAttackEffectOnTargetContext>> __result)
            {
                if (!IsExecution(__instance)) return true;
                __result = Task.FromResult(new List<BeforeAttackEffectOnTargetContext>());
                return false;
            }
        }
#endif

        // 原版在此把目标换为拦截者或抓取者。处置始终锁定仍在场的猎物。
#if DEP_CURRENT
        // RunCore 直接等待 ResolveFinalTargets 返回实际行动，绕过了公开的 UpdateFinalTargets。
        [HarmonyPatch(typeof(BattleActiveBehaviorData), "ResolveFinalTargets")]
#else
        [HarmonyPatch(typeof(BattleActiveBehaviorData), nameof(BattleActiveBehaviorData.UpdateFinalTargets))]
#endif
        private static class ExecutionFinalTarget
        {
#if DEP_CURRENT
            private static bool Prefix(BattleActiveBehaviorData __instance, ref Task<BattleActiveBehaviorData> __result)
#else
            private static bool Prefix(BattleActiveBehaviorData __instance)
#endif
            {
                if (!IsExecution(__instance)) return true;
                // 先读已确认的行动，清标后不再从新猎物推断本次目标。
                var prey = __instance.Targets?.Find(role => CanResolve(__instance, role));
#if DEP_CURRENT
                __instance.TargetsKey.Clear();
                if (prey != null) __instance.TargetsKey.Add(prey.Key);
                __result = Task.FromResult(__instance);
#else
                __instance.Targets.Clear();
                if (prey != null) __instance.Targets.Add(prey);
#endif
                return false;
            }
        }

        internal static bool CanExecute(BattleRole owner, BattleRole target) =>
            IsMarkedBy(owner, target) && target.CheckCanBeSelectedAsTarget(owner);

        // 选牌和手动点选仍要求活标。只有本轮已指向同一猎物的处置能在清标后继续。
        internal static bool CanResolve(BattleActiveBehaviorData action, BattleRole target)
        {
            if (!IsExecution(action) || !LucioBattle.IsPresent(target)) return false;
            BattleRole actor = action.Self;
            if (actor == null || actor.IsAlly == target.IsAlly) return false;
            if (CanExecute(actor, target)) return true;
            Hunt hunt = ForSide(actor.IsAlly);
            return hunt != null && hunt.Includes(actor) && hunt.ConsumedPrey == target &&
                hunt.ConsumedRound == BattleHelper.FightContent.Round && action.Targets.Contains(target) &&
                target.CheckCanBeSelectedAsTarget(actor);
        }

        private static BuffData FindMark(Hunt hunt)
        {
            BattleRole prey = hunt.Prey;
            if (!StrikeSequence.CanHit(prey) || prey.IsRemoved) return null;
            return hunt.IsBoss ? hunt.BossMark : prey.GetBuff(StrikeProfiles.HuntingPreyId);
        }

        internal static BuffData BossMarkForHud(BattleRole role)
        {
            Hunt hunt = role == null ? null : ForSide(!role.IsAlly);
            return hunt?.IsBoss == true && hunt.Prey == role ? FindMark(hunt) : null;
        }

        private static bool IsHuntImmune(BattleRole role) =>
            ValennaPlugin.IsValennaPartner(role) || ValennaBossEncounter.IsValencinaId(role?.Data?.ConfigId);

        [HarmonyPatch(typeof(BuffHelper), nameof(BuffHelper.HaveImmunizationBuff))]
        private static class HuntImmunity
        {
#if DEP_CURRENT
            private static bool Prefix(RoleData __0, int __1, ref bool __result)
#else
            private static bool Prefix(BattleRole __0, int __1, ref bool __result)
#endif
            {
#if DEP_CURRENT
                // 震颤爆发的眩晕和原版混乱都不能夺走向导的行动。
                if (VergiliusRules.Immune(__0?.ConfigId ?? 0, __1))
                {
                    __result = true;
                    return false;
                }
#endif
                if ((__1 != StrikeProfiles.HuntingPreyId && __1 != StrikeProfiles.BossHuntingPreyId) ||
#if DEP_CURRENT
                    !IsHuntImmune(__0?.Role)) return true;
#else
                    !IsHuntImmune(__0)) return true;
#endif
                __result = true;
                return false;
            }
        }

        internal static BattleRole TargetFor(BattleRole owner)
        {
            BattleRole target = owner == null ? null : ForSide(owner.IsAlly)?.Prey;
            return CanExecute(owner, target) ? target : null;
        }

        internal static async Task BattleStart(BattleRole owner)
        {
            if (!StrikeSequence.CanHit(owner) || !ValennaPlugin.HasPalermo(owner) ||
                owner.GetTraitData(StrikeProfiles.HuntTraitId)?.Config == null ||
                !BattleHelper.IsInBattle || BattleHelper.FightContent == null) return;

            var fight = BattleHelper.FightContent;
            bool isBoss = ValennaBossEncounter.IsBoss(owner);
            if (isBoss && !ValennaBossBattle.CanBossMarkPrey(fight, owner)) return;
            var sides = Hunts.GetOrCreateValue(fight);
            if (sides.TryGetValue(owner.IsAlly, out var team))
            {
                if (team.IsBoss == isBoss && !team.Includes(owner)) team.Hunters.Add(owner, 0);
                return;
            }
            var hunt = new Hunt { Owner = owner, IsBoss = isBoss };
            hunt.Hunters.Add(owner, 0);
            sides.Add(owner.IsAlly, hunt);
            await Assign(hunt);
        }

        internal static void EndBattle(BattleFightContent fight)
        {
#if DEP_CURRENT
            ValennaBattleScene.ReleaseReception(fight);
#endif
            PartnerAttackHand.Clear(fight);
            Hunts.Remove(fight);
            BattleDialogue.Clear(fight);
        }

        internal static async Task Avenge(BattleRole owner, BattleRole killer)
        {
            var hunt = ForSide(owner.IsAlly);
            if (hunt == null || !hunt.Includes(owner) || !LucioBattle.IsPresent(owner)) return;
            hunt.Owner = owner;
            hunt.RenewInRound = 0;
            if (hunt.Prey != null) await ClearMark(hunt);
            if (ReferenceEquals(ForSide(owner.IsAlly), hunt)) await Assign(hunt, killer);
        }

        [HarmonyPatch(typeof(BattleFightContent), nameof(BattleFightContent.UnInstall))]
        private static class BattleUninstall
        {
            private static void Prefix(BattleFightContent __instance) => EndBattle(__instance);
        }

        internal static async Task BeforeRound(BattleRole owner)
        {
            Hunt hunt = owner == null ? null : ForSide(owner.IsAlly);
            if (hunt == null || !hunt.Includes(owner) || !LucioBattle.IsPresent(owner) ||
                hunt.RenewInRound <= 0 || hunt.RenewInRound > BattleHelper.FightContent.Round) return;
            // 先认领再等待，先登记的师傅退场后其他人也能接手。
            hunt.RenewInRound = 0;
            hunt.Owner = owner;
            if (FindMark(hunt) == null) await Assign(hunt);
        }

        internal static void BeginAttack(BattleRole owner)
        {
            Hunt hunt = owner == null ? null : ForSide(owner.IsAlly);
            if (hunt != null && hunt.Includes(owner)) hunt.Hunters[owner] = 0;
        }

        internal static int BoostDamage(BattleRole owner, BattleRole target, int damage)
        {
            Hunt hunt = owner == null ? null : ForSide(owner.IsAlly);
            if (damage <= 0 || hunt == null || !hunt.Includes(owner) ||
                hunt.Prey != target || FindMark(hunt) == null) return damage;

            long scaled = 20L * damage + hunt.Hunters[owner];
            hunt.Hunters[owner] = (int)(scaled % 100);
            return (int)Math.Min(int.MaxValue, damage + scaled / 100);
        }

        internal static async Task PreyDefeated(BattleRole owner, BattleRole victim, bool execution)
        {
            Hunt hunt = owner == null ? null : ForSide(owner.IsAlly);
            if (hunt == null || !hunt.Includes(owner) || hunt.Prey != victim || !victim.IsDeath) return;

            if (!hunt.IsBoss || execution) await ClearMark(hunt);
            if (execution) hunt.RenewInRound = BattleHelper.FightContent.Round + 1;
            await TerrifyEnemies(owner);
        }

        internal static async Task FinishExecution(BattleRole owner, BattleRole target)
        {
            Hunt hunt = owner == null ? null : ForSide(owner.IsAlly);
            if (hunt == null || !hunt.Includes(owner) || hunt.Prey != target) return;
            if (target.IsDeath)
            {
                await PreyDefeated(owner, target, execution: true);
                return;
            }
            var fight = BattleHelper.FightContent;
            if (fight != null)
            {
                hunt.ConsumedPrey = target;
                hunt.ConsumedRound = fight.Round;
                // 只由第一发清标，等三个完整行动轮再补标。
                hunt.RenewInRound = fight.Round + 4;
                ValennaPlugin.Instance.Report(
                    $"处置命中未击杀：狩猎印记已清除，补标推迟到第 {hunt.RenewInRound} 行动轮。");
            }
            await ClearMark(hunt);
        }

        private static async Task ClearMark(Hunt hunt)
        {
            BattleRole prey = hunt.Prey;
            hunt.Prey = null;
            if (hunt.IsBoss)
            {
                hunt.BossMark = null;
                ValennaNextRoundBuffs.RefreshHud(prey);
            }
            else await prey.RemoveBuff(StrikeProfiles.HuntingPreyId, showChangeTip: false);
        }

        private static async Task TerrifyEnemies(BattleRole owner)
        {
            const int fearId = 128;
            BattleFightContent fight = BattleHelper.FightContent;
            if (fight == null || fight.IsFightOver) return;

            var enemies = new List<BattleRole>();
            if (owner.IsAlly) enemies.AddRange(fight.CurWaveEnemies);
            else enemies.AddRange(fight.Allies);
            var checks = new List<DiceResultData>();
            foreach (BattleRole enemy in enemies)
            {
                if (!StrikeSequence.CanHit(enemy) || !enemy.Data.IsHuman) continue;
                checks.Add(new DiceResultData
                {
#if DEP_CURRENT
                    Key = enemy.Key, CheckType = EDiceValueType.Attr, CheckId = (int)EHeroAttribute.POW,
#else
                    Role = enemy, CheckType = EDiceValueType.Attr, CheckId = (int)EHeroAttribute.POW,
#endif
                    OriginAttr = EHeroAttribute.POW, CheckValue = enemy.Data.GetAttributeValue(EHeroAttribute.POW)
                });
            }
            if (checks.Count == 0) return;

            await BattleHelper.UpdateDiceResultData(checks);
            foreach (DiceResultData check in checks)
                if (check.Result != EDiceResult.None && check.Result.GetLevel() < EDiceResult.Success.GetLevel())
                    await check.Role.AddBuff(owner, fearId);
        }

        private static async Task Assign(Hunt hunt, BattleRole preferred = null)
        {
            BattleFightContent fight = BattleHelper.FightContent;
            BattleRole owner = hunt.Owner;
            if (fight == null || fight.IsFightOver || !StrikeSequence.CanHit(owner) ||
                (hunt.IsBoss && !ValennaBossBattle.CanBossMarkPrey(fight, owner))) return;

            var candidates = new List<BattleRole>();
            if (owner.IsAlly) candidates.AddRange(fight.CurWaveEnemies);
            else candidates.AddRange(fight.Allies);
            candidates.RemoveAll(role => (hunt.IsBoss && ValennaBossBattle.IsGuide(role)) || role.IsAlly == owner.IsAlly || !LucioBattle.IsPresent(role) ||
                IsHuntImmune(role) || !role.CheckCanBeSelectedAsTarget(owner) ||
#if DEP_CURRENT
                (!hunt.IsBoss && role.Data.HaveImmunizationBuff(StrikeProfiles.HuntingPreyId)));
#else
                (!hunt.IsBoss && role.HaveImmunizationBuff(StrikeProfiles.HuntingPreyId)));
#endif
            if (owner.Data.ConfigId == ValennaBossEncounter.BossId && candidates.Exists(ValennaBossBattle.IsInvestigator))
                candidates.RemoveAll(r => !ValennaBossBattle.IsInvestigator(r));
            if (candidates.Count == 0) return;

            BattleRole target = preferred != null && candidates.Contains(preferred)
                ? preferred : candidates[UnityEngine.Random.Range(0, candidates.Count)];
            BattleRole previous = hunt.Prey;
            hunt.Prey = target;
            hunt.ConsumedPrey = null;
            hunt.ConsumedRound = -1;
            hunt.Hunters[owner] = 0;
            if (hunt.IsBoss)
            {
                // 目标归战斗管理。状态栏直接读取标记，免疫或状态变更事件都接触不到它。
#if DEP_CURRENT
                hunt.BossMark = await Singleton<ResManager>.Instance.BuffFactory.GetData(StrikeProfiles.BossHuntingPreyId);
#else
                hunt.BossMark = Singleton<ResManager>.Instance.BuffFactory.GetData(StrikeProfiles.BossHuntingPreyId);
#endif
                if (previous != null && previous != target) ValennaNextRoundBuffs.RefreshHud(previous);
                ValennaNextRoundBuffs.RefreshHud(target);
            }
            else await target.AddBuff(owner, StrikeProfiles.HuntingPreyId);

            if (ReferenceEquals(ForSide(owner.IsAlly), hunt) && hunt.Prey == target && FindMark(hunt) is BuffData status)
            {
                HuntDisplay.Attach(target, hunt, status);
                ValennaPlugin.Instance.Report($"狩猎目标：{target.Data.Name}，第 {fight.Round} 行动轮");
            }
        }

        [HarmonyPatch(typeof(BattleFightContent), nameof(BattleFightContent.EnterPhase))]
        private static class RoundEnd
        {
            private static void Prefix(BattleFightContent __instance, EFightPhase __0, out bool __state)
            {
                __state = __0 == EFightPhase.ResultStage && __instance.CurrentPhase != __0 &&
                    !__instance.IsFightOver && __instance.Round % 3 == 0;
            }

            private static void Postfix(BattleFightContent __instance, bool __state, ref Task __result)
            {
                if (__state) __result = PrepareNextRound(__result, __instance);
            }

            private static async Task PrepareNextRound(Task original, BattleFightContent fight)
            {
                await original;
                if (!fight.IsFightOver && Hunts.TryGetValue(fight, out var sides))
                    foreach (Hunt hunt in sides.Values)
                        if (FindMark(hunt) == null && hunt.RenewInRound <= fight.Round)
                            hunt.RenewInRound = fight.Round + 1;
            }
        }

        internal static bool HasActiveMark(BattleRole role)
        {
            if (role == null) return false;
            Hunt hunt = ForSide(!role.IsAlly);
            return hunt?.Prey == role && FindMark(hunt) != null;
        }

        [HarmonyPatch(typeof(UIBattlePanel), nameof(UIBattlePanel.ShowTargetSelectMenu))]
        private static class ExecutionTargets
        {
            private static void Prefix(ref List<BattleRole> __4, BattleSkillData __7, bool ____selectItem)
            {
                if (____selectItem || __7?.Id != StrikeProfiles.ExecutionId) return;
                BattleRole actor = BattleHelper.BattleHeroInfo;
                if (!ReferenceEquals(actor?.CurrentBehaviourData?.BattleSkillData, __7)) return;

                // 给本次目标菜单单独传入候选列表，避免改动技能或按钮保存的候选。
                BattleRole target = TargetFor(actor);
                __4 = target != null && __4?.Contains(target) == true
                    ? new List<BattleRole> { target }
                    : new List<BattleRole>();
            }
        }

        [HarmonyPatch(typeof(UIBattlePanel), nameof(UIBattlePanel.AddTarget))]
        private static class ExecutionTargetClick
        {
            private static bool Prefix(BattleRole __0, bool ____selectItem)
            {
                if (____selectItem) return true;
                BattleRole actor = BattleHelper.BattleHeroInfo;
                return actor?.CurrentBehaviourData?.BattleSkillData?.Id != StrikeProfiles.ExecutionId ||
                    CanExecute(actor, __0);
            }
        }

        [HarmonyPatch(typeof(BattleSkillSelectElement), nameof(BattleSkillSelectElement.SetMasked))]
        private static class ExecutionButton
        {
            private static void Prefix(BattleSkillSelectElement __instance, ref bool __0)
            {
                if (__instance.SkillData?.Id == StrikeProfiles.ExecutionId)
                    __0 |= TargetFor(BattleHelper.BattleHeroInfo) == null;
            }

        }

        [HarmonyPatch(typeof(UIBattlePanel), "_OnClickBattleSkillSelectElement")]
        private static class ExecutionClick
        {
            private static bool Prefix(BattleSkillSelectElement __0, ref Task __result)
            {
                if (__0?.SkillData?.Id != StrikeProfiles.ExecutionId ||
                    TargetFor(BattleHelper.BattleHeroInfo) != null) return true;

                __0.SetMasked(true);
                __result = Task.CompletedTask;
                return false;
            }
        }

        private sealed class HuntDisplay : MonoBehaviour
        {
            private BattleRole _role;
            private Hunt _hunt;
            private BuffData _status;
            private SpriteRenderer _body;
            private SpriteRenderer _swords;
            private SpriteRenderer _glow;
            private float _time;

            internal static void Attach(BattleRole role, Hunt hunt, BuffData status)
            {
                SpriteRenderer body = role.Model?.SpriteRender;
                if (body == null || StrikeArt.HuntSwords == null || StrikeArt.HuntGlow == null) return;

                var mark = new GameObject("ValennaHuntingPrey").AddComponent<HuntDisplay>();
                mark.transform.SetParent(body.transform, false);
                mark._role = role;
                mark._hunt = hunt;
                mark._status = status;
                mark._body = body;
                mark._swords = mark.AddLayer(StrikeArt.HuntSwords, 2);
                mark._glow = mark.AddLayer(StrikeArt.HuntGlow, 1);
                mark.LateUpdate();
            }

            private SpriteRenderer AddLayer(Sprite sprite, int order)
            {
                var layer = new GameObject(sprite.name).AddComponent<SpriteRenderer>();
                layer.transform.SetParent(transform, false);
                layer.sprite = sprite;
                layer.sortingLayerID = _body.sortingLayerID;
                layer.sortingOrder = _body.sortingOrder + order;
                return layer;
            }

            private void LateUpdate()
            {
                BuffData mark = FindMark(_hunt);
                BuffData assigned = _hunt.IsBoss ? _hunt.BossMark : mark;
                if (_body == null || !ReferenceEquals(ForSide(_hunt.Owner.IsAlly), _hunt) || _hunt.Prey != _role ||
                    !ReferenceEquals(assigned, _status))
                {
                    Destroy(gameObject);
                    return;
                }

                _swords.enabled = _glow.enabled = mark != null;
                if (mark == null) return;

                _time += Time.deltaTime;
                float settle = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(_time / 0.34f));
                float pulse = 0.5f + 0.5f * Mathf.Sin(_time * 5.8f);
                float height = Mathf.Clamp(_body.bounds.size.y, 0.45f, 2.45f);
                Vector3 center = _body.bounds.center;
                transform.position = center + Vector3.up * height * 0.04f;
                float displaySize = height * 1.5f * Mathf.Lerp(0.88f, 0.53f, settle);
                float modelScale = Mathf.Max(Mathf.Abs(_body.transform.lossyScale.x), 0.001f);
                transform.localScale = Vector3.one * (displaySize / modelScale);
                _swords.color = new Color(1f, 1f, 1f, Mathf.Lerp(1f, 0.85f, settle));
                _glow.color = new Color(1f, 1f, 1f, Mathf.Lerp(1f, 0.31f + pulse * 0.25f, settle));
            }
        }
    }
}
