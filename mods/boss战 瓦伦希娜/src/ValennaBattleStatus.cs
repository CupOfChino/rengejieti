using System;
using System.Threading.Tasks;
using Game;
using HarmonyLib;
using MOD;
using UnityEngine;

namespace ValennaBattle
{
    internal static class ValennaBattleStatus
    {
        internal static async Task StartAmmo(BattleRole role)
        {
            BuffData ammo = role.GetBuff(StrikeProfiles.AccelBulletId);
            if (ammo == null)
                await role.AddBuff(role, StrikeProfiles.AccelBulletId, showChangeTip: false);
            else if (ammo.CurLayer < StrikeProfiles.MaxAccelBullets)
                await ammo.ChangeLayer(role, StrikeProfiles.MaxAccelBullets - ammo.CurLayer);
        }

#if DEP_CURRENT
        [HarmonyPatch(typeof(BuffData), nameof(BuffData.ChangeLayer),
            new[] { typeof(Game.BattleRole), typeof(int), typeof(bool), typeof(bool), typeof(Game.BattleSettlementContext), typeof(System.Action<BuffData, int>) })]
#else
        [HarmonyPatch(typeof(BuffData), nameof(BuffData.ChangeLayer))]
#endif
        private static class KeepEmptyMagazine
        {
            private static bool Prefix(BuffData __instance, BattleRole __0, int __1, ref Task __result)
            {
                if (__instance.Id != StrikeProfiles.AccelBulletId || !BattleHelper.IsInBattle ||
                    __0 == null || __1 >= 0 || (long)__instance.CurLayer + __1 > 0) return true;

                __instance.CurLayer = 0;
                if (PrefabSingleton<UIBattlePanel>.HasInstance)
                    PrefabSingleton<UIBattlePanel>.Instance.UpdateRoleBuffShow(__0);
                __result = Task.CompletedTask;
                return false;
            }
        }
    }
}
