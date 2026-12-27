#if DEP_CURRENT
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Game;
using HarmonyLib;
using MOD;
using UnityEngine;

namespace BusCombat
{
    using static BattleStatus;

    public static partial class BattleSupport
    {
        // 沿用 ActiveShield 的单段选择。屏障被打穿时，本段溢出直接扣血，不再穿过鲜血护盾。
        private static BuffData ShieldFor(BattleRole role)
        {
            var shield = Active(role,BloodBarrierId) is {CurLayer:>0} barrier ? barrier : Active(role,BloodShieldId);
            // 旧 Prefix 可能已经把最后一层扣到 0，不能再按剩余层数判定所有权。
            if (shield == null || Raw(role,885431) != null || Raw(role,885204) != null) return null;
            return shield;
        }

        [HarmonyPatch(typeof(BattleRole), nameof(BattleRole.SetDamage),
            new[] {typeof(uint),typeof(bool),typeof(bool),typeof(RoleHitData),typeof(BattleSettlementContext)})]
        private static class Absorb
        {
            [HarmonyPriority(Priority.Last - 10)]
            internal static void Prefix(BattleRole __instance, ref uint __0, bool __1, bool __2,
                bool __runOriginal, out IDisposable __state)
            {
                __state = null;
                if (!__runOriginal || __0 == 0 || !Live(BattleHelper.FightContent)) return;
                var buff = ShieldFor(__instance);
                int shown = (int)Math.Min(__0, (uint)int.MaxValue);
                int cost = Spend(__instance,buff,shown);
                if (cost == 0) return;
                __0 -= (uint)cost;
                var model = __instance.Model;
                if (model == null) return;
                if (__0 == 0 && __1) model.PlayHit();
                if (!__2 || model.Hud == null) return;
                if (__0 == 0) model.Hud.ShowHudNum(shown,model.transform,isHit:true);
                else __state = DeferredDamageNumbers.ReplaceNext(__instance,shown,(int)__0);
            }

            private static void Finalizer(IDisposable __state) => __state?.Dispose();
        }

        [HarmonyPatch(typeof(BattleRole), nameof(BattleRole.OnHit))]
        private static class Bind
        {
            internal static void Prefix(BattleRole __instance, BattleRole __0, DamageAdditionalData __3, bool __runOriginal)
            {
                if (!__runOriginal || __3 == null || __0 == null || __instance.IsAlly == __0.IsAlly ||
                    Find(__0)?.Shield is not {BindOnHit:>0} rules || Active(__0,BloodShieldId) == null || Raw(__0,885204) != null) return;
                if (__3.IsWeaponDamage || (__0.CurrentBehaviourData?.IsAttackAction == true && __0.CurrentBehaviourData.IsRunning))
                    NextRoundBuffs.Queue(__0,__instance,rules.BindStatusId,rules.BindOnHit);
            }
        }

        [HarmonyPatch(typeof(BattleRole), nameof(BattleRole.SetLiftState))]
        private static class Rescue
        {
            [HarmonyPriority(Priority.First + 10)]
            private static bool Prefix(BattleRole __instance, ELifeState __0, bool __runOriginal, ref Task __result) =>
                !__runOriginal || !TryRescue(__instance,__0,ref __result);
        }

        [HarmonyPatch(typeof(BattleRole), nameof(BattleRole.TriggerBuffs), new[]{typeof(EBuffTriggerType),typeof(object[])})]
        private static class Tick
        {
            internal static void Postfix(BattleRole __instance, EBuffTriggerType __0, ref Task __result)
            {
                var fight = BattleHelper.FightContent;
                if (fight == null || __instance?.Data == null) return;
                if (__0 == EBuffTriggerType.BattleEnd)
                {
                    if (Find(__instance) != null || HasSupport(__instance))
                        __result = EndRole(__result,__instance,Find(__instance));
                }
                else if ((__0 == EBuffTriggerType.RoundEnd && Active(__instance,HeatDeviceId) != null) ||
                         (__0 == EBuffTriggerType.RoundStart && Find(__instance)?.Shield?.RoundRecovery > 0))
                    __result = Advance(__result, fight, __instance, __0, fight.Round);
            }
        }

        private static async Task Advance(Task prior, BattleFightContent fight, BattleRole role, EBuffTriggerType phase, int round)
        {
            await prior;
            if (!Live(fight) || fight.Round != round || !CanHit(role)) return;
            if (phase == EBuffTriggerType.RoundEnd && Active(role,HeatDeviceId) is BuffData heat)
            {
                var member = Battles.GetOrCreateValue(fight).For(role);
                if (member.Ended || member.LastHeat == round) return;
                member.LastHeat = round;
                await HeatEnd(fight,role,heat);
            }
            else if (phase == EBuffTriggerType.RoundStart && Find(role) is Member m &&
                     m.LastRecovery != round && Active(role,BloodShieldId) is BuffData shield)
            {
                m.LastRecovery = round;
                int count = Math.Min(300 - shield.CurLayer, m.Shield.RoundRecovery);
                if (count > 0) await shield.ChangeLayer(role,count);
                Refresh(role);
            }
        }

        [HarmonyPatch(typeof(BuffData), nameof(BuffData.RemoveBuff))]
        private static class ClearArmor
        {
            private static void Prefix(BuffData __instance, BattleRole __0)
            {
                if (__instance.Id == BloodShieldId && ReferenceEquals(__instance,Raw(__0,BloodShieldId)))
                    __0.Data.Armor?.Remove(ArmorKey);
            }
        }

        [HarmonyPatch(typeof(BuffData), nameof(BuffData.Description), MethodType.Getter)]
        private static class Details
        {
            private static void Postfix(BuffData __instance, ref LocalizationKeyData __result)
            {
                if (__instance.Id is not (AmpuleId or BloodShieldId)) return;
                var m = Find(__instance.TargetRole);
                if (m == null) return;
                var text = Describe(__instance.Id,m,StatusText.IsEnglish);
                if (text != null) __result = new LocalizationKeyData { InputText=text };
            }
        }

        private static string Describe(int id, Member member, bool en)
        {
            var lines = new List<string>();
            if (id == BloodShieldId && member.Shield is BloodShieldRules s)
            {
                lines.Add(en ? $"Start with {s.InitialLayers} stacks (max 300). Each stack absorbs 1 damage." :
                    $"初始{s.InitialLayers}层，至多300层。每层抵消1点伤害。");
                if (s.Armor > 0) lines.Add(en ? $"<color=#AAC4D2>Armor</color> +{s.Armor} while active." :
                    $"持有期间，<color=#AAC4D2>护甲</color>+{s.Armor}。");
                if (s.RoundRecovery > 0) lines.Add(en ? $"<color=#55D8EF>[Turn Start]</color> Restore {s.RoundRecovery} stacks." :
                    $"<color=#55D8EF>[回合开始时]</color> 恢复{s.RoundRecovery}层。");
                if (s.BindOnHit > 0) lines.Add(en ?
                    $"<color=#A8E96D>[On Hit]</color> Inflict {s.BindOnHit} [[buff:{s.BindStatusId}]]<color=#8CD6EB>Bind</color> on the target next turn." :
                    $"<color=#A8E96D>[命中时]</color> 下回合对目标施加{s.BindOnHit}层[[buff:{s.BindStatusId}]]<color=#8CD6EB>束缚</color>。");
            }
            else if (id == AmpuleId && member.Pool?.Rules is AmpuleRules r)
            {
                lines.Add(en ? $"Start with {r.InitialLayers} {(r.Shared ? "shared" : "personal")} {(r.InitialLayers == 1 ? "dose" : "doses")}." :
                    $"初始{r.InitialLayers}层，{(r.Shared ? "持有者共享" : "各自消耗")}。");
                if (r.MaxHpBonus > 0) lines.Add(en ? $"Max HP +{r.MaxHpBonus} until battle ends, even at 0 doses." :
                    $"生命值上限+{r.MaxHpBonus}，耗尽后仍保留至战斗结束。");
                if (r.Rescue)
                {
                    var spend = r.RequireOtherAlly
                        ? (en ? "If you have another living ally, spend" : "若另有友方存活，消耗")
                        : (en ? "Spend" : "消耗");
                    lines.Add(en ? $"<color=#EE827B>[On Lethal Damage]</color> {spend} 1 dose to survive and restore all HP." :
                        $"<color=#EE827B>[受到致命伤害时]</color> {spend}1层，免于阵亡并恢复全部生命值。");
                    if (r.ClearStagger) lines.Add(en ? "Remove Stagger." : "解除混乱。");
                    if (r.RestoreShield && member.Shield != null) lines.Add(en ?
                        $"Restore [[buff:{BloodShieldId}]]<color=#8CD6EB>Blood Shield</color> to its initial stack count." :
                        $"将[[buff:{BloodShieldId}]]<color=#8CD6EB>鲜血护盾</color>恢复至初始层数。");
                    if (r.BeforeOneHpLock) lines.Add(en ? "Triggers before the 1 HP floor." : "优先于保留1点生命的效果触发。");
                }
            }
            return lines.Count == 0 ? null : string.Join("\n",lines);
        }

        private static readonly int[] SupportIds = { HeatDeviceId, BloodBarrierId, BloodShieldId, AmpuleId };
        private static bool HasSupport(BattleRole role) =>
            role?.Data != null && (HasMax(role,HpKey) || SupportIds.Any(id => Raw(role,id) != null));

        private static async Task EndRole(Task prior, BattleRole role, Member m)
        {
            try { await prior; }
            finally { await RemoveSupport(role,m); }
        }

        private static async Task RemoveSupport(BattleRole role, Member m)
        {
            if (role?.Data == null || m?.Ended == true) return;
            if (m != null) m.Ended = true;
            if (HasMax(role,HpKey)) role.Data.Hp.RemoveMax(HpKey);
            if (m?.Pool != null && HasMax(role,LegacyHpKey)) role.Data.Hp.RemoveMax(LegacyHpKey);
            role.Data.Armor?.Remove(ArmorKey);
            foreach (var id in SupportIds)
                if (Raw(role,id) != null) await role.RemoveBuff(id,showChangeTip:false);
        }

        [HarmonyPatch(typeof(BattleFightContent), nameof(BattleFightContent.UninstallOnRestart))]
        private static class Restart
        {
            private static void Prefix(BattleFightContent __instance, out Task __state) => __state = Clear(__instance);
            private static void Postfix(Task __state, ref Task<bool> __result) => __result = Finish(__state,__result);
        }

        [HarmonyPatch(typeof(BattleFightContent), nameof(BattleFightContent.UnInstall))]
        private static class Leave
        {
            private static void Prefix(BattleFightContent __instance, out Task __state) => __state = Clear(__instance);
            private static void Postfix(Task __state, ref Task<bool> __result) => __result = Finish(__state,__result);
        }

        private static async Task<bool> Finish(Task cleanup, Task<bool> prior)
        {
            try { return await prior; }
            finally { if (cleanup != null) await cleanup; }
        }

        internal static async Task Clear(BattleFightContent fight)
        {
            var battle = Current(fight);
            if (battle != null) { battle.Closed = true; Battles.Remove(fight); }
            var members = battle?.Roles ?? new Dictionary<BattleRole,Member>();
            var roles = new HashSet<BattleRole>(members.Keys);
            if (fight.Allies != null) roles.UnionWith(fight.Allies);
            if (fight.CurWaveEnemies != null) roles.UnionWith(fight.CurWaveEnemies);
            foreach (var role in roles)
            {
                if (role == null) continue;
                members.TryGetValue(role,out var m);
                if (m != null || HasSupport(role)) await RemoveSupport(role,m);
            }
        }
    }
}
#endif
