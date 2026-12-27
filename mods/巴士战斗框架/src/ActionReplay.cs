#if DEP_CURRENT
using System;
using System.Linq;
using System.Threading.Tasks;
using BattleSkillEvent;
using BusReplay;
using Game;
using Game.SkillData;
using HarmonyLib;
using MOD;

namespace BusCombat
{
    public static partial class AttackHand
    {
        /// 仅原版「按上次记录追加」调用链内、本角色同一技能生效。手动重复仍为正常出牌。
        public static bool IsAutomaticRepeat(BattleActiveBehaviorData action) =>
            action != null && ReplayScope.Matches(action.Self, action.BattleSkillData);

        static BattleSkillData CopySkill(BattleRole actor, BattleSkillData source)
        {
            var copy = new BattleSkillData { Id = source.Id, RoleKey = actor.Key,
                IsMonsterSkill = source.IsMonsterSkill, SourceKey = source.SourceKey };
            if (source.Tags != null) copy.Tags.AddRange(source.Tags);
            if (source.SourceKeyRecord != null) copy.SourceKeyRecord.AddRange(source.SourceKeyRecord);
            if (source.CoverList != null) copy.CoverList.AddRange(source.CoverList);
            return copy;
        }

        static bool TryRepeatCard(BattleRole actor, ref BattleSkillData skill, bool bind)
        {
            int id = skill.Id;
            var deck = BusApi.For(actor);
            if (deck != null && (deck.Cards.Contains(id) ||
                deck.Variants.Values.Any(ids => Array.IndexOf(ids, id) >= 0)))
            {
                var hand = Get(actor);
                if (hand == null) return false;
                foreach (var card in hand.Slots)
                {
                    if (card == null || card.Id != id || card.Spent || InSlot(actor, card, true)) continue;
                    if (bind)
                    {
                        if (!IsSource(skill, card.Skill)) card.Skill = CopySkill(actor, skill);
                        skill = card.Skill;
                    }
                    return true;
                }
                return false;
            }
            foreach (var profile in BusApi.Profiles)
                if (profile.RepeatCard?.Invoke(actor, id, bind) is bool allowed) return allowed;
            return true;
        }

        static bool RejectRepeat(ref Task result)
        {
            result = Task.CompletedTask;
            _ = PrefabSingleton<UIMsgHintPanel>.Instance.ShowPopup("行动不可用提示", needClick: false);
            return false;
        }

        static bool BeginRepeat(BattleRole actor, bool manual, ref Task result, out ReplayScope state)
        {
            state = null;
            if (CoreHelper.IsInNetworkWorld || actor?.IsAlly != true ||
                actor.CurFightContent is not { IsSpecialBattleActive: false } ||
                actor.LastSkillRecord?.BattleSkillData is not BattleSkillData skill) return true;
            if ((SupportDefense.SkillTags(skill.Id) & SkillTag.Ultimate) != 0)
            {
                if (manual) return RejectRepeat(ref result);
                result = Task.CompletedTask;
                return false;
            }
            if (actor.LastSkillRecord.ActionType != EBattleActionType.Attack) return true;
            if (manual && !TryRepeatCard(actor, ref skill, false)) return RejectRepeat(ref result);
            state = new ReplayScope(actor, skill, manual);
            return true;
        }

        // 只拦截原版以持有者自己为目标的记录重放。不要改写共享表、LastSkillRecord 或指定技能追击。
        [HarmonyPatch(typeof(Buff_TriggerBattleActionEffect), "OnAction",
            new[] { typeof(BuffData), typeof(BattleRole), typeof(object[]), typeof(bool), typeof(bool) })]
        static class BuffRepeat
        {
            static bool Prefix(Buff_TriggerBattleActionEffect __instance, BattleRole __1,
                ref Task __result, out ReplayScope __state)
            {
                __state = null;
                return !__instance.UseLastRecord || __instance.IsAfferentTarget || (int)__instance.TargetType != 0 ||
                    BeginRepeat(__1, false, ref __result, out __state);
            }
            static void Finalizer(ReplayScope __state, Task __result) => __state?.Leave(__result);
        }

        [HarmonyPatch(typeof(TriggerBattleActionEffect), "RunCore")]
        static class SkillRepeat
        {
            static bool Prefix(TriggerBattleActionEffect __instance, BattleActiveBehaviorData __0,
                ref Task __result, out ReplayScope __state)
            {
                __state = null;
                return !__instance.UseLastSkillRecord || (int)__instance.TargetType != 0 ||
                    BeginRepeat(__0?.Self, false, ref __result, out __state);
            }
            static void Finalizer(ReplayScope __state, Task __result) => __state?.Leave(__result);
        }

        [HarmonyPatch(typeof(UIBattlePanel), "_OnClickUseLastSkillButtonCore")]
        static class ManualRepeat
        {
            static bool Prefix(ref Task __result, out ReplayScope __state) =>
                BeginRepeat(BattleHelper.BattleHeroInfo, true, ref __result, out __state);
            static void Finalizer(ReplayScope __state, Task __result) => __state?.Leave(__result);
        }
    }
}
#endif
