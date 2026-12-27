using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using BattleSkillEvent;
using Game;
using Game.SkillData;
using GamePlayEvent;
using HarmonyLib;
using MOD;
using UnityEngine.Events;

namespace BusCombat
{
    public sealed class SupportContext
    {
        public BattleActiveBehaviorData Action { get; }
        public BattleRole Attacker => Action.Self;
        public BattleRole Ally { get; }
        public BattleRole Guard { get; }
        public int SkillId { get; }
        public bool Blocked { get; private set; }
        public void Block() => Blocked = true;
        internal SupportContext(BattleActiveBehaviorData action, BattleRole ally, BattleRole guard, int skill)
        {
            Action = action; Ally = ally; Guard = guard; SkillId = skill;
        }

        // 使用卢西奥的同级成功守方胜规则。失败仍由援护者接下这一击。
        public async Task Defend()
        {
            var pair = await SkillRules.RollOpposed(Attacker, Guard, dodge:false);
            if (SkillRules.Holds(pair.defence, pair.attack)) Block();
        }

        // 已有原生技艺的作者可以直接执行绑定技能。独立行动不改写原有行动槽。
        public async Task UseSkill(bool counter)
        {
            var skill = Guard.Data.BattleSkills?.Find(s => s?.Id == SkillId);
            if (skill?.Config == null) throw new InvalidOperationException("援护者未持有绑定技能 " + SkillId);
            var target = counter ? Attacker : Guard;
            var action = new BattleActiveBehaviorData {
#if DEP_CURRENT
                Key = Guard.Key, ActionType = skill.Config.ActionType, TemporarySkillData = skill, BattleSkillDataSourceKey = skill.SourceKey,
                TargetSelectType = counter ? ETargetSelect.Enemy_Single : ETargetSelect.Self,
                TargetsKey = new List<string> { target.Key }
#else
                Self = Guard, ActionType = skill.Config.ActionType, BattleSkillData = skill,
                TargetSelectType = counter ? ETargetSelect.Enemy_Single : ETargetSelect.Self,
                Targets = new List<BattleRole> { target }
#endif
            };
            SupportDefense.TagAction(action, SkillTag.Support);
            await action.Run();
        }
    }

    public static class SupportDefense
    {
        private sealed class Binding { internal int Id; internal BusProfile Profile; internal BattleFightContent Fight; }
        private sealed class Window
        {
            internal SkillTag Tags;
            internal SupportContext Hit;
            internal BattleRole Legacy;
        }
        private static readonly ConditionalWeakTable<BattleRole, Binding> Bound = new();
        private static readonly ConditionalWeakTable<BattleActiveBehaviorData, Window> Actions = new();
        private static readonly AsyncLocal<BattleActiveBehaviorData> Replaying = new();
        private static readonly AsyncLocal<bool> Responding = new();

        public static SkillTag Tags(BattleActiveBehaviorData action)
        {
            if (action == null) return SkillTag.None;
            var result = SkillTags(action.BattleSkillData?.Id ?? 0);
            if (Actions.TryGetValue(action, out var window)) result |= window.Tags;
            return result;
        }
        internal static SkillTag SkillTags(int id)
        {
            // 兼容未登记标签的旧角色，无需角色插件引用框架。
            var result = BusReplay.ReplayScope.Limited(id) ? SkillTag.Ultimate : SkillTag.None;
            foreach (var profile in BusApi.Profiles)
                if (profile.SkillTags.TryGetValue(id, out var tags)) result |= tags;
            return result;
        }
        public static void TagAction(BattleActiveBehaviorData action, SkillTag tags) =>
            Actions.GetOrCreateValue(action).Tags |= tags;

        // 动态绑定仅覆盖本场这个实例。传零解除覆盖，恢复职业模板绑定。
        public static void Bind(BattleRole role, int skillId)
        {
            if (role == null) throw new ArgumentNullException(nameof(role));
            if (skillId == 0) { Bound.Remove(role); return; }
            var profile = BusApi.Profiles.FirstOrDefault(p => p.SupportSkills.ContainsKey(skillId));
            if (profile == null || !BattleHelper.IsInBattle || BattleHelper.FightContent == null)
                throw new InvalidOperationException("请在战斗中绑定已登记的援护技能 " + skillId);
            var entry = Bound.GetOrCreateValue(role);
            entry.Id = skillId; entry.Profile = profile; entry.Fight = BattleHelper.FightContent;
        }
        private static bool Skill(BattleRole role, out int id, out Func<SupportContext,Task> run)
        {
            if (Bound.TryGetValue(role, out var entry) && entry.Fight == BattleHelper.FightContent &&
                BusApi.Profiles.Contains(entry.Profile))
            {
                id = entry.Id;
                return entry.Profile.SupportSkills.TryGetValue(id, out run);
            }
            foreach (var p in BusApi.Profiles)
                if (p.SupportBindings.TryGetValue(role.Data.ConfigId, out id)) return p.SupportSkills.TryGetValue(id, out run);
            id = 0; run = null; return false;
        }

        public static bool CanCover(BattleActiveBehaviorData action) =>
            action?.Self != null && !Responding.Value && action.MagicData == null &&
            action.ActionType != EBattleActionType.Magic && action.BattleSkillData?.Config?.ActionType != EBattleActionType.Magic &&
            (action.IsAttackAction || action.BattleSkillData?.Config?.NeedDamage == true) &&
            !action.IsAOEAction && action.Targets?.Count == 1 &&
            (Tags(action) & (SkillTag.Support | SkillTag.Ultimate | SkillTag.NoSupport)) == 0;

        private static bool Ready(BattleFightContent fight, BattleRole guard, BattleRole target, BattleRole attacker) =>
            guard != target && BattleStatus.CanHit(guard) && guard.IsAlly == target.IsAlly &&
            !guard.IsUnableAct && !guard.IsGrabbed && !guard.HaveRoleTag(ERoleTag.BeCharmed) &&
            fight.CheckInCurWaveRoles(guard) && guard.CheckCanBeSelectedAsTarget(attacker);

        private static BattleRole Find(BattleFightContent fight, BattleRole target, BattleRole attacker)
        {
            BattleRole best = null;
            int highest = 0;
            foreach (var role in target.IsAlly ? (IEnumerable<BattleRole>)fight.Allies : fight.CurWaveEnemies)
            {
                int layers = BattleStatus.Layers(role, BattleStatus.SupportDefenseId);
                if (layers <= 0 || layers < highest || !Ready(fight, role, target, attacker) || !Skill(role, out _, out _)) continue;
                if (layers == highest && (role.Data.Speed < best.Data.Speed ||
                    (role.Data.Speed == best.Data.Speed && role.PositionInBattle >= best.PositionInBattle))) continue;
                best = role;
                highest = layers;
            }
            return best;
        }

        // 自定义逐段对抗在投下一对骰之前调用。只清理援护归属，不动行动和预知记录。
        public static Task BeginSegment(BattleActiveBehaviorData action)
        {
            if (!Actions.TryGetValue(action, out var slot)) return Task.CompletedTask;
            slot.Hit = null;
            if (slot.Legacy == null) return Task.CompletedTask;
            slot.Legacy = null;
            return LucioCompatibility.FinishSegment(action);
        }
        public static BattleRole Target(BattleActiveBehaviorData action, BattleRole original)
        {
            if (action != null && Actions.TryGetValue(action, out var slot))
            {
                if (slot.Hit?.Ally == original) return slot.Hit.Guard;
                if (slot.Legacy != null) return slot.Legacy;
            }
            return original;
        }
        internal static void RecordLegacy(BattleActiveBehaviorData action, BattleRole guard)
        {
            if (guard != null && action != null) Actions.GetOrCreateValue(action).Legacy = guard;
        }

        [HarmonyPatch(typeof(BattleActiveBehaviorData), nameof(BattleActiveBehaviorData.ActionEffectProcess))]
        private static class Intercept
        {
            // 先完成预知等补充闪避。它们接管后会以最终结果重新进入。
            [HarmonyPriority(Priority.First - 1)]
            static bool Prefix(BattleActiveBehaviorData __instance, EDiceResult __0, List<BattleRole> __1,
#if DEP_CURRENT
                bool __2, bool __3, UnityAction __4, bool __5, ParamTransmitionData __6, bool __7, bool __9, bool __runOriginal, ref Task __result)
#else
                bool __2, bool __3, UnityAction __4, bool __5, ParamTransmitionData __6, bool __7, bool __runOriginal, ref Task __result)
#endif
            {
                var action = __instance;
                if (!__runOriginal || Replaying.Value == action || __3 || __1?.Count != 1 || !BattleHelper.IsInBattle ||
                    BattleHelper.GameOptionIsBreak || __0.GetLevel() < EDiceResult.Success.GetLevel() || !CanCover(action)) return true;
                var fight = BattleHelper.FightContent;
                var victim = __1[0];
                if (fight == null || fight.IsFightOver || !BattleStatus.CanHit(victim) || action.Targets[0] != victim ||
                    victim.IsAlly == action.Self.IsAlly || !fight.CheckInCurWaveRoles(victim)) return true;
                Actions.TryGetValue(action, out var slot);
                if (slot?.Legacy != null) return true;
                var context = slot?.Hit;
                if (context != null && context.Ally != victim) return true;
                Func<SupportContext, Task> run = null;
                if (context == null)
                {
                    var guard = Find(fight, victim, action.Self);
                    if (guard == null || !Skill(guard, out int id, out run)) return true;
                    context = new SupportContext(action, victim, guard, id);
                    Actions.GetOrCreateValue(action).Hit = context;
                }
#if DEP_CURRENT
                __result = Route(fight, context, run, __0, __2, __4, __5, __6, __7, __9);
#else
                __result = Route(fight, context, run, __0, __2, __4, __5, __6, __7);
#endif
                return false;
            }
        }

        private static async Task Route(BattleFightContent fight, SupportContext hit, Func<SupportContext,Task> run,
#if DEP_CURRENT
            EDiceResult result, bool offhand, UnityAction callback, bool pursue, ParamTransmitionData data, bool ignore, bool noRoll)
#else
            EDiceResult result, bool offhand, UnityAction callback, bool pursue, ParamTransmitionData data, bool ignore)
#endif
        {
            bool Current() => BattleHelper.IsInBattle && BattleHelper.FightContent == fight && !fight.IsFightOver &&
                !BattleHelper.GameOptionIsBreak;
            if (run != null)
            {
                var before = Responding.Value;
                Responding.Value = true;
                try
                {
                    var buff = hit.Guard.GetBuff(BattleStatus.SupportDefenseId);
                    if (buff.CurLayer == 1) await hit.Guard.RemoveBuff(buff.Id, showChangeTip:false);
                    else await buff.ChangeLayer(hit.Guard, -1);
                    if (Current() && BattleStatus.CanHit(hit.Guard))
                    {
                        try { await run(hit); }
                        catch (Exception error) { BusPlugin.LogError($"援护技能 {hit.SkillId} {error}"); }
                    }
                }
                finally { Responding.Value = before; }
            }
            if (!Current() || !BattleStatus.CanHit(hit.Guard) || !BattleStatus.CanHit(hit.Attacker))
            { callback?.Invoke(); return; }
            var action = hit.Action;
#if DEP_CURRENT
            var original = action.TargetsKey;
            var redirect = new List<string> { hit.Guard.Key };
#else
            var original = action.Targets;
#endif
            var replacement = new List<BattleRole> { hit.Guard };
            var previous = Replaying.Value;
            try
            {
                Replaying.Value = action;
#if DEP_CURRENT
                action.TargetsKey = redirect;
#else
                action.Targets = replacement;
#endif
                if (data?.ParamData is List<BattleRole> list && list.Contains(hit.Ally))
                    data = new ParamTransmitionData { SourceType = data.SourceType,
                        ParamData = list.ConvertAll(role => role == hit.Ally ? hit.Guard : role) };
                await action.ActionEffectProcess(hit.Blocked ? EDiceResult.Fail : result,
#if DEP_CURRENT
                    replacement, offhand, false, callback, pursue, data, ignore, targetRoutes: null, isNoRoll: noRoll);
#else
                    replacement, offhand, false, callback, pursue, data, ignore);
#endif
            }
            finally
            {
#if DEP_CURRENT
                if (action.TargetsKey == redirect) action.TargetsKey = original;
#else
                if (action.Targets == replacement) action.Targets = original;
#endif
                Replaying.Value = previous;
            }
        }

        [HarmonyPatch(typeof(BattleSkillBaseOption), nameof(BattleSkillBaseOption.GetTargets))]
        private static class DelayedOptions
        {
            static void Postfix(BattleActiveBehaviorData __0, ETargetType __1, ref List<BattleRole> __result)
            {
                if (__0 == null || __result == null || __1 is not (ETargetType.SelectTarget or ETargetType.CurDiceTarget) ||
                    !Actions.TryGetValue(__0, out var slot) || slot.Hit == null) return;
                var hit = slot.Hit;
                if (hit.Blocked) __result = __result.FindAll(t => t != hit.Ally && t != hit.Guard);
                else if (__result.Contains(hit.Ally)) __result = __result.ConvertAll(t => t == hit.Ally ? hit.Guard : t);
            }
        }
        [HarmonyPatch(typeof(BattleActiveBehaviorData), nameof(BattleActiveBehaviorData.ClearOnActionEnd))]
        private static class ClearAction
        {
            static void Postfix(BattleActiveBehaviorData __instance) => Actions.Remove(__instance);
        }
        [HarmonyPatch(typeof(BattleRole), nameof(BattleRole.TriggerBuffs), new[]{typeof(EBuffTriggerType), typeof(object[])})]
        private static class ClearBinding
        {
            static void Postfix(BattleRole __instance, EBuffTriggerType __0)
            {
                if (__0 == EBuffTriggerType.BattleEnd) Bound.Remove(__instance);
            }
        }
    }
}
