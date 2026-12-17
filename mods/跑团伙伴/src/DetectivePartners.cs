using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using BattleSkillEvent;
using Game;
using GamePlayEvent;
using HarmonyLib;
using MOD;

namespace TableCompanions
{
    internal static class DetectivePair
    {
        internal const int Emma = 884105, Florist = 884106;
        internal const int Dart = 884177, Smoke = 884178, Spray = 884179;
        internal const int Watch = 884181, Eye = 884184, Canister = 884185, Atomizer = 884186;

        internal sealed class EyeState
        {
            public EyeState() { }
            internal bool Overheated;
            internal int Tempo;
            internal BattleActiveBehaviorData LastAttack;
        }

        internal static readonly ConditionalWeakTable<MOD_Dynamic_Item, EyeState> EyeStates =
            new ConditionalWeakTable<MOD_Dynamic_Item, EyeState>();

        internal static MOD_Dynamic_Item Device(BattleRole role, int id) =>
            role?.GetItems(id)?.OrderByDescending(item => item.ChargeCount).FirstOrDefault();

        internal static MOD_Dynamic_Item ActiveEye(BattleRole role) =>
            CardRules.PartnerId(role) == Emma ? Device(role, Eye) : null;

        internal static bool IsOverheated(BattleRole role)
        {
            var eye = ActiveEye(role);
            return eye != null && (eye.ChargeCount == 0 || EyeStates.GetOrCreateValue(eye).Overheated);
        }

        internal static BattleRole Lover(BattleRole role)
        {
            if (role?.Data == null || !BattleHelper.IsInBattle && !BattleHelper.IsInModuleExplore) return null;
            int id = CardRules.PartnerId(role);
            int trait = id == Emma ? 884194 : id == Florist ? 884199 : 0;
            if (trait == 0 || !CardRules.Familiar(role, trait)) return null;
            int other = id == Emma ? Florist : Emma;
            if (BattleHelper.IsInBattle) return CardRules.FindTeammate(role, other);
            return BattleHelper.GetAllTeamRoleList(containsHero: true)
                .FirstOrDefault(candidate => CardRules.PartnerId(candidate) == other && !candidate.IsDeath);
        }

        internal static async Task RefillDevices(BattleRole role)
        {
            int id = CardRules.PartnerId(role);
            if (id == Emma)
            {
                await Fill(role, Watch, 3);
                var eye = Device(role, Eye);
                if (eye != null) EyeStates.Remove(eye);
                if (eye != null) eye.ChargeCount = 6;
            }
            if (id == Florist)
            {
                await Fill(role, Canister, 2);
                await Fill(role, Atomizer, 1);
            }
        }

        private static async Task Fill(BattleRole role, int id, int charge)
        {
            var item = Device(role, id);
            if (item != null && item.ChargeCount != charge) await item.SetCharge(role, charge, false);
        }

        internal static async Task SpendEye(BattleRole role, MOD_Dynamic_Item eye)
        {
            if (eye.ChargeCount <= 0) return;
            var state = EyeStates.GetOrCreateValue(eye);
            int next = eye.ChargeCount - 1;
            bool failed = next == 0;
            state.Overheated = failed;
            state.Tempo = failed ? 0 : Math.Min(18, state.Tempo + 1);
            eye.ChargeCount = next;
            if (failed)
            {
                state.LastAttack = null;
                _ = PlayEye(role, true);
                await CardRules.Change(role, ERoleExtraAttribute.CurrentSan, -BattleHelper.RandomRange(1, 3));
            }
        }

        internal static async Task PlayEye(BattleRole role, bool overheat)
        {
            try
            {
                if (role.Model != null)
                    await role.Model.PlayFx(overheat ? "table_emma_overheat" : "table_emma_eye",
                        "idle", .72f, ERolePointType.Head);
            }
            catch (Exception error) { PartnerRuntime.Instance.Report(error); }
        }
    }

    [HarmonyPatch(typeof(BattleActiveBehaviorData), nameof(BattleActiveBehaviorData.TriggeOptionEffect))]
    internal static class DetectiveDevices
    {
        private static void Postfix(BattleActiveBehaviorData __instance, EBattleSkillTrigger trigger, ref Task __result)
        {
            if (!BattleHelper.IsInBattle) return;
            int id = __instance.MagicData?.Id ?? 0;
            if (id < DetectivePair.Dart || id > DetectivePair.Spray) return;
            if (trigger == EBattleSkillTrigger.ActionStart) __result = Consume(__result, __instance.Self, id);
            if (trigger == EBattleSkillTrigger.DiceSuccess && id != DetectivePair.Smoke)
                __result = AffectTarget(__result, __instance, id);
        }

        private static async Task Consume(Task original, BattleRole role, int id)
        {
            await original;
            int device = id == DetectivePair.Dart ? DetectivePair.Watch :
                id == DetectivePair.Smoke ? DetectivePair.Canister : DetectivePair.Atomizer;
            var item = DetectivePair.Device(role, device);
            if (item?.ChargeCount > 0) await item.SetCharge(role, item.ChargeCount - 1, false);
        }

        private static async Task AffectTarget(Task original, BattleActiveBehaviorData action, int id)
        {
            await original;
            foreach (var target in action.Targets.Where(role => role != null && !role.IsDeath).Distinct().ToArray())
            {
                if (!target.Data.IsHuman && target.Data.RoleType != ERoleType.Monster) continue;
                if (id == DetectivePair.Spray)
                {
                    await CardRules.Give(target, 884144);
                    await CardRules.Give(target, 884145);
                    continue;
                }
                if (target.Data.GetRoleExtraAttrValue(ERoleExtraAttribute.Armor) > 2) continue;
                int constitution = target.Data.GetAttributeValue(EHeroAttribute.CON);
                int rounds = Math.Max(0, Math.Min(3, (int)Math.Ceiling((100 - constitution) / 25.0)));
                if (rounds == 0) continue;
                await CardRules.Give(target, 884143);
                var sleep = target.GetBuff(884143);
                if (sleep != null && sleep.CurLayer > rounds)
                    await sleep.ChangeLayer(target, rounds - sleep.CurLayer, false, false);
            }
        }
    }

    [HarmonyPatch(typeof(BattleActiveBehaviorData), "_UpdateRollDiceTmpDiceCount")]
    internal static class PremonitionDice
    {
        private static readonly ConditionalWeakTable<DiceResultData, object> Counted =
            new ConditionalWeakTable<DiceResultData, object>();

        private static void Postfix(BattleActiveBehaviorData __instance, List<DiceResultData> targetDices,
            bool isAttackAction, ref Task __result)
        {
            if (!BattleHelper.IsInBattle) return;
            if (__instance.MagicData?.Id == DetectivePair.Dart && __instance.RollDice?.CheckId == 102)
                __instance.RollDice.TmpRewardDice++;
            if (isAttackAction && targetDices != null && targetDices.Count > 0)
                __result = EnhanceDodge(__result, __instance, targetDices);
        }

        private static async Task EnhanceDodge(Task original, BattleActiveBehaviorData action, List<DiceResultData> targetDices)
        {
            await original;
            foreach (var dice in targetDices)
            {
                var role = dice.Role;
                if (dice.OriginExtraAttr != ERoleExtraAttribute.Dodge || role == null || role.IsDeath ||
                    action.Self == null || role.IsAlly == action.Self.IsAlly || Counted.TryGetValue(dice, out _)) continue;
                var eye = DetectivePair.ActiveEye(role);
                if (eye == null || DetectivePair.IsOverheated(role)) continue;
                Counted.Add(dice, new object());
                dice.TmpRewardDice += 2;
                var state = DetectivePair.EyeStates.GetOrCreateValue(eye);
                if (state.LastAttack != action)
                {
                    state.LastAttack = action;
                    if (eye.ChargeCount > 1) _ = DetectivePair.PlayEye(role, false);
                    await DetectivePair.SpendEye(role, eye);
                }
            }
        }
    }

    [HarmonyPatch(typeof(RoleData), nameof(RoleData.GetAttributeValue))]
    internal static class EyeTempo
    {
        private static void Postfix(RoleData __instance, EHeroAttribute type, ref int __result)
        {
            if (type != EHeroAttribute.DEX || __instance.ConfigId != DetectivePair.Emma || __result >= 90) return;
            if (!CardRules.Familiar(__instance.Role, 884192)) return;
            var eye = DetectivePair.ActiveEye(__instance.Role);
            if (eye != null && !DetectivePair.IsOverheated(__instance.Role))
                __result = Math.Min(90, __result + 5 * DetectivePair.EyeStates.GetOrCreateValue(eye).Tempo);
        }
    }

    [HarmonyPatch(typeof(BattleRole), nameof(BattleRole.TriggerBuffs))]
    internal static class DetectiveTurns
    {
        private static void Postfix(BattleRole __instance, EBuffTriggerType trigger, object[] args, ref Task __result)
        {
            int id = CardRules.PartnerId(__instance);
            if (id != DetectivePair.Emma && id != DetectivePair.Florist) return;
            if (trigger == EBuffTriggerType.RoundStart || trigger == EBuffTriggerType.BeHit ||
                trigger == EBuffTriggerType.BattleEnd || trigger == EBuffTriggerType.Death || trigger == EBuffTriggerType.FinishModule)
                __result = Resolve(__result, __instance, trigger, args);
        }

        private static async Task Resolve(Task original, BattleRole role, EBuffTriggerType trigger, object[] args)
        {
            await original;
            if (trigger == EBuffTriggerType.FinishModule && !role.IsDeath && CardRules.Familiar(role, 884197))
            {
                foreach (var teammate in BattleHelper.GetAllTeamRoleList(containsHero: true).Distinct())
                    if (!teammate.IsDeath) await CardRules.Change(teammate, ERoleExtraAttribute.CurrentSan, BattleHelper.RandomRange(1, 5));
                return;
            }
            if (trigger == EBuffTriggerType.Death)
            {
                var survivor = DetectivePair.Lover(role);
                if (survivor != null)
                    await CardRules.Change(survivor, ERoleExtraAttribute.CurrentSan,
                        -BattleHelper.RandomRange(1, 7) - BattleHelper.RandomRange(1, 7));
                return;
            }
            var eye = DetectivePair.ActiveEye(role);
            if (eye == null || role.IsDeath) return;
            var state = DetectivePair.EyeStates.GetOrCreateValue(eye);
            if (trigger == EBuffTriggerType.BattleEnd)
            {
                state.LastAttack = null;
                return;
            }
            if (!BattleHelper.IsInBattle) return;
            if (trigger == EBuffTriggerType.BeHit && args?.FirstOrDefault() is RoleHitData hit &&
                hit.Attacker != null && hit.Attacker.IsAlly != role.IsAlly)
            {
                state.LastAttack = null;
                await DetectivePair.SpendEye(role, eye);
            }
            if (trigger == EBuffTriggerType.RoundStart)
            {
                state.LastAttack = null;
                if (eye.ChargeCount >= 6) return;
                bool overheat = DetectivePair.IsOverheated(role);
                int charge = Math.Min(6, eye.ChargeCount + (overheat ? 2 : 1));
                state.Overheated = overheat && charge < 6;
                eye.ChargeCount = charge;
            }
        }
    }

    [HarmonyPatch(typeof(RoleData), nameof(RoleData.ChangeAttr), typeof(bool), typeof(List<ChangeAttrData>),
#if DEP_CURRENT
        typeof(string), typeof(bool), typeof(bool), typeof(BattleRole), typeof(bool),
        typeof(BattleSettlementContext), typeof(Action<ChangeInfoData>))]
#else
        typeof(string), typeof(bool), typeof(bool), typeof(BattleRole))]
#endif
    internal static class LoversSan
    {
        private static void Prefix(RoleData __instance, List<ChangeAttrData> attrDatas, out int __state)
        {
            __state = -1;
            if (attrDatas == null || !attrDatas.Any(change => change?.RoleExAttr?.Type == ERoleExtraAttribute.CurrentSan)) return;
            if (DetectivePair.Lover(__instance.Role) != null) __state = __instance.GetRoleExtraAttrValue(ERoleExtraAttribute.CurrentSan);
        }

        private static void Postfix(RoleData __instance, int __state, ref Task __result)
        {
            if (__state >= 0) __result = Restore(__result, __instance, __state);
        }

        private static async Task Restore(Task original, RoleData data, int before)
        {
            await original;
            if (data.Role != null && !data.Role.IsDeath && data.GetRoleExtraAttrValue(ERoleExtraAttribute.CurrentSan) < before)
                await CardRules.Change(data.Role, ERoleExtraAttribute.CurrentSan, 1);
        }
    }
}
