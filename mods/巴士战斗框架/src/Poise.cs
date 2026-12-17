using System;
using System.Collections.Generic;
using System.Linq;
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
using UnityEngine;
namespace BusCombat
{
    public static class Poise
    {
        private sealed class Roll
        {
            internal BattleRole Target, Source;
            internal DamageAdditionalData Data;
            internal BuffData Breath;
            internal bool Enhanced, Applied;
        }
        private static readonly AsyncLocal<Roll> Pending = new();
        public static bool HasRoll => Pending.Value != null;
        internal static int Boost(int damage, bool enhanced) =>
            (int)Math.Min(int.MaxValue, ((enhanced ? 14L : 12L) * damage + 5) / 10);

        internal static BuffData TryCritical(BattleRole source, DamageAdditionalData damageData,
            DamageSourceRecord record, int damage)
        {
            if (!BattleHelper.IsInBattle || damage <= 0 || damageData == null || damageData.IsCritical) return null;

            BattleActiveBehaviorData action = source.CurrentBehaviourData;
            bool attack = damageData.IsWeaponDamage || (damageData.SourceType == EDamageSourceType.BattleSkill &&
                action?.IsRunning == true && action.IsAttackAction);
            // 多组呼吸法能各自掷骰，同一段只结算并消耗首个触发的状态。
            foreach (var set in StatusSet.All)
            {
                BuffData breath = source.GetBuff(set.Breath);
                if (breath == null || breath.DisableBuff || breath.CurLayer <= 0) continue;
                if (!attack && (record?.BattleSkill == null || !(set == StatusSet.Standard
                    ? BusApi.AttackSkill(record.BattleSkill.Id) : set.AttackSkill(record.BattleSkill.Id)))) continue;
                if (UnityEngine.Random.Range(0, 100) < Math.Min(breath.CurLayer, 20) * 5) return breath;
            }
            return null;
        }


        [HarmonyPatch(typeof(BattleRole), nameof(BattleRole.OnHit))]
        private static class RollOnce
        {
            [HarmonyPriority(Priority.First)]
            private static void Prefix(BattleRole __instance, BattleRole __0, int __1, DamageAdditionalData __3,
                DamageSourceRecord __4, out Roll __state)
            {
                __state = Pending.Value;
                Pending.Value = null;
                if (__0 == null || __0 == __instance) return;
                BuffData breath = TryCritical(__0, __3, __4, __1);
                if (breath != null)
                    Pending.Value = new Roll { Target = __instance, Source = __0, Data = __3, Breath = breath, Enhanced = breath.CurLayer > 10 };
            }

            [HarmonyPriority(Priority.First)]
            private static void Postfix(Roll __state, ref Task __result)
            {
                Roll hit = Pending.Value;
                Pending.Value = __state;
                if (hit != null) __result = Consume(__result, hit);
            }

            private static void Finalizer(Roll __state) => Pending.Value = __state;

            private static async Task Consume(Task original, Roll hit)
            {
                await original;
                if (hit.Applied && ReferenceEquals(hit.Source.GetBuff(hit.Breath.Id), hit.Breath))
                    await hit.Breath.ChangeLayer(hit.Source, hit.Enhanced ? -2 : -1);
            }
        }

        [HarmonyPatch(typeof(BattleRole), nameof(BattleRole.SetDamage),
#if DEP_CURRENT
            new[] { typeof(uint), typeof(bool), typeof(bool), typeof(RoleHitData), typeof(BattleSettlementContext) })]
#else
            new[] { typeof(uint), typeof(bool), typeof(bool), typeof(RoleHitData) })]
#endif
        private static class Apply
        {
            private static void Prefix(BattleRole __instance, ref uint __0, RoleHitData __3, out CriticalDamageNumbers.Scope __state)
            {
                __state = CriticalDamageNumbers.Current;
                CriticalDamageNumbers.Current = null;
                var hit = Pending.Value;
                if (__0 == 0 || hit == null || hit.Data.IsCritical || hit.Applied || hit.Target != __instance ||
                    hit.Source != __3?.Attacker || !ReferenceEquals(hit.Data, __3.AddData)) return;
                int damage = Boost((int)Math.Min(int.MaxValue, __0), hit.Enhanced);
                hit.Applied = true;
                hit.Data.IsCritical = true;
                CriticalDamageNumbers.Current = new CriticalDamageNumbers.Scope(__instance.Model?.Hud);
                __0 = (uint)damage;
                __3.Damage = damage;
            }
            private static void Finalizer(CriticalDamageNumbers.Scope __state) => CriticalDamageNumbers.Current = __state;
        }
    }
}
