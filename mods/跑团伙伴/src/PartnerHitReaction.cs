using System;
using System.Threading.Tasks;
using Game;
using HarmonyLib;
using UnityEngine;

namespace TableCompanions
{
#if DEP_CURRENT
    [HarmonyPatch(typeof(RoleModel), "PlayHitLocal")]
#else
    [HarmonyPatch(typeof(RoleModel), nameof(RoleModel.PlayHit))]
#endif
    internal static class PartnerHitReaction
    {
        private const string Hit = "gethit";

        private static void Postfix(RoleModel __instance)
        {
            if (BattleHelper.IsInBattle && CardRules.IsRosterPartner(CardRules.PartnerId(__instance.Role)))
                _ = Play(__instance);
        }

        private static async Task Play(RoleModel model)
        {
            try
            {
                var role = model.Role;
                var sprite = model.SpriteAnim;
                if (role.IsDeath || sprite == null || !sprite.isActiveAndEnabled ||
                    !sprite.CheckExitAnim(Hit)) return;

                string previous = sprite.CurrentPlayAnimKey;
                if (previous == Hit || previous == "death" || previous == "coma") return;
                string resume = sprite.CurrentAnimation?.IsLoop == true ? previous : "battle_idle";
                var fight = BattleHelper.FightContent;
                float duration = sprite.Play(Hit, 1f);
                if (duration > 0f) await new WaitForSeconds(duration);

                // Later animations, including a fall or the end of battle, take precedence.
                if (model != null && sprite != null && sprite.isActiveAndEnabled &&
                    model.Role == role && role.Model == model && !role.IsDeath &&
                    BattleHelper.IsInBattle && ReferenceEquals(fight, BattleHelper.FightContent) &&
                    sprite.CurrentPlayAnimKey == Hit)
                    model.PlaySpriteAnim(resume, 1f);
            }
            catch (Exception error)
            {
                PartnerRuntime.Instance.Report(error);
            }
        }
    }
}
