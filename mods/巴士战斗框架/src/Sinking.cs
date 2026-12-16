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
    /// 在受击前记录原层数。额外伤害走 SetDamage，不会递归触发 OnHit。
    public static class Sinking
    {
        public static int Loss(int count) => count <= 0 ? 0 : 1 + (count - 1) / (count > 10 ? 3 : 4);
        public static bool HasSanity(BattleRole role) => role?.Data != null &&
            role.Data.RoleType is ERoleType.Human or ERoleType.Investigator or ERoleType.Partner;

        public static int Consumption(int count) => count <= 0 ? 0 : count > 10 ? 3 : 1;
    }

    public static class Rupture
    {
        public static int Loss(int count) => Sinking.Loss(count);
        public static int Consumption(int count) => Sinking.Consumption(count);
    }

    // 同一次 OnHit 只拍一次快照。后加的层数不能在本击生效，移除后重加也不能误扣。
    [HarmonyPatch(typeof(BattleRole), nameof(BattleRole.OnHit))]
    internal static class HitStatuses
    {
        private readonly struct BeforeHit
        {
            private readonly BuffData _buff;
            internal readonly int Count;
            internal BeforeHit(BattleRole target, int id)
            {
                Count = BattleStatus.Layers(target, id);
                _buff = Count > 0 ? target.GetBuff(id) : null;
            }
            internal async Task Consume(BattleRole target)
            {
                if (_buff == null || !ReferenceEquals(_buff, target.GetBuff(_buff.Id))) return;
                int n = Sinking.Consumption(Count);
                if (_buff.CurLayer <= n) await target.RemoveBuff(_buff.Id, showChangeTip: false);
                else await _buff.ChangeLayer(target, -n);
            }
        }

        private static void Prefix(BattleRole __instance, BattleRole __0, out (BeforeHit san, BeforeHit hp) __state)
        {
            __state = BattleHelper.IsInBattle && __0 != null && __0.IsAlly != __instance.IsAlly
                ? (new BeforeHit(__instance, BattleStatus.SinkingId), new BeforeHit(__instance, BattleStatus.RuptureId))
                : default;
        }
        private static void Postfix(BattleRole __instance, (BeforeHit san, BeforeHit hp) __state, ref Task __result)
        {
            if (__state.san.Count > 0 || __state.hp.Count > 0)
                __result = Apply(__result, __instance, __state.san, __state.hp);
        }
        private static async Task Apply(Task hit, BattleRole target, BeforeHit san, BeforeHit hp)
        {
            await hit;
            if (san.Count > 0 && BattleStatus.CanHit(target))
            {
                await san.Consume(target);
                int cost = BusProfile.Impact(target, BattleStatus.SinkingId, Sinking.Loss(san.Count));
                TremorBurstDisplay.ShowSinking(target, cost);
                if (Sinking.HasSanity(target))
                    await target.Data.ChangeAttr(true, new ChangeAttrData(ERoleExtraAttribute.CurrentSan, (-cost).ToString()));
                else await target.SetDamage((uint)cost);
            }
            if (hp.Count > 0 && BattleStatus.CanHit(target))
            {
                await hp.Consume(target);
                int cost = BusProfile.Impact(target, BattleStatus.RuptureId, Rupture.Loss(hp.Count));
                TremorBurstDisplay.ShowRupture(target, cost);
                // 跳过普通伤害计算和护甲。关闭白色飘字，由破裂专用图标显示扣血。
                await target.Data.ChangeAttr(true, new ChangeAttrData(ERoleExtraAttribute.CurrentHp, (-cost).ToString()),
                    showChangeTip:false);
            }
        }
    }
}
