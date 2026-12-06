using System;
using System.Threading.Tasks;
using Game;
using HarmonyLib;
using UnityEngine;

namespace ValennaBattle
{
    [HarmonyPatch(typeof(RoleModel), nameof(RoleModel.PlayModelAnim))]
    internal static class LucioReactions
    {
        internal static bool IsReaction(string key) =>
            key == "gethit" || key == "hurt" || key == "dodge" || key == "death" || key == "coma";

        private static void Postfix(RoleModel __instance, string __0)
        {
            // 原生受击和普通闪避经模型动画层发出，伙伴的切图由精灵动画层播放。
            string key;
            switch (__0)
            {
                case "Hit": key = "gethit"; break;
                case "Dodge": key = "dodge"; break;
                default: return;
            }

            BattleFightContent fight = BattleHelper.FightContent;
            if (!StrikeSequence.CanContinueBattle(fight) || !StrikeSequence.HasSprite(__instance)) return;
            BattleRole role = __instance.Role;
            if (!LucioShows.IsPartner(role) || !LucioBattle.IsPresent(role) || role.Model != __instance) return;
            _ = Play(__instance, role, fight, key);
        }

        private static async Task Play(RoleModel model, BattleRole role, BattleFightContent fight, string key)
        {
            try
            {
                PlaySpriteAnimation anim = model.SpriteAnim;
                if (anim == null || !anim.isActiveAndEnabled || !anim.CheckExitAnim(key) ||
                    anim.CurrentPlayAnimKey == key || anim.CurrentPlayAnimKey == "death" ||
                    anim.CurrentPlayAnimKey == "coma") return;

                float duration = model.PlaySpriteAnim(key, 1f);
                if (duration <= 0f) return;
                await new WaitForSeconds(duration);
                if (StrikeSequence.CanContinueBattle(fight) && model != null && role.Model == model &&
                    LucioBattle.IsPresent(role) && anim != null && anim.CurrentPlayAnimKey == key)
                    model.PlayIdle(isFight: true);
            }
            catch (Exception error)
            {
                ValennaPlugin.Instance.Warn($"卢西奥战斗反应演出失败。{error.Message}");
            }
        }
    }
}
