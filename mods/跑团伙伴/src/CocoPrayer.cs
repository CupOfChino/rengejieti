using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Game;
using Game.SkillData;
using HarmonyLib;
using UnityEngine;

namespace TableCompanions
{
    internal static class CocoPrayer
    {
        internal const string Pose = "prayer";
        private const string Wave = "table_coco_prayer_wave";

        private sealed class Prayer
        {
            internal BattleRole Role;
            internal RoleModel Model;
            internal int SpellId;
            internal BattleFightContent Fight;
            internal GameObject Effect;
            internal SpriteRenderer WaveRenderer;
            internal bool? FlipX;
        }

        private static readonly Dictionary<BattleRole, Prayer> Active = new Dictionary<BattleRole, Prayer>();

        internal static bool UsesPrayer(BattleRole role, MagicSkillData spell) =>
            BattleHelper.IsInBattle && CardRules.PartnerId(role) == CardRules.Coco &&
            (spell?.Id == 884122 || spell?.Id == 884127) && spell.Config?.CostRound > 1;

        internal static bool TryBegin(BattleRole role, MagicSkillData spell)
        {
            var model = role.Model;
            if (model == null || model.SpriteRender == null || model.SpriteAnim == null ||
                !model.SpriteAnim.CheckExitAnim(Pose)) return false;

            if (Active.TryGetValue(role, out var previous) && previous.Model == model &&
                previous.SpellId == spell.Id && ReferenceEquals(previous.Fight, BattleHelper.FightContent)) return true;

            End(role);
            var prayer = new Prayer { Role = role, Model = model, SpellId = spell.Id, Fight = BattleHelper.FightContent };
            Active.Add(role, prayer);
            try
            {
                prayer.Effect = MODHelper.CreatFrameEffect(Wave, "idle");
                if (prayer.Effect != null)
                    prayer.Effect.transform.SetParent(model.SpriteRender.transform, false);
                model.PlaySpriteAnim(Pose, 1f);
                return true;
            }
            catch (Exception error)
            {
                End(role);
                PartnerRuntime.Instance.Report(error);
                return false;
            }
        }

        internal static async Task SetStaffDown() => await new WaitForSeconds(.28f);

        private static bool IsPreparing(Prayer prayer)
        {
            var role = prayer.Role;
            if (!BattleHelper.IsInBattle || !ReferenceEquals(prayer.Fight, BattleHelper.FightContent) ||
                role.IsDeath || role.IsUnableAct || prayer.Model == null || role.Model != prayer.Model) return false;
            var action = role.CurrentBehaviourData;
            var spell = action?.MagicData;
            return spell?.Id == prayer.SpellId && spell.Config != null && spell.TotalRound < spell.Config.CostRound &&
                (action.IsRunning || spell.TotalRound > 0 && action.Targets.Any(target => target != null && !target.IsDeath));
        }

        internal static bool KeepPose(PlaySpriteAnimation sprite)
        {
            foreach (var prayer in Active.Values)
                if (prayer.Model != null && prayer.Model.SpriteAnim == sprite && IsPreparing(prayer)) return true;
            return false;
        }

        internal static void Tick()
        {
            if (Active.Count == 0) return;
            foreach (var prayer in Active.Values.ToArray())
            {
                if (!IsPreparing(prayer))
                {
                    End(prayer.Role);
                    continue;
                }
                if (prayer.Effect == null) continue;
                bool showingPose = prayer.Model.SpriteAnim?.CurrentPlayAnimKey == Pose;
                if (prayer.Effect.activeSelf != showingPose) prayer.Effect.SetActive(showingPose);
                if (showingPose) AlignWave(prayer);
            }
        }

        private static void AlignWave(Prayer prayer)
        {
            var body = prayer.Model.SpriteRender;
            if (body == null || body.sprite == null || prayer.FlipX == body.flipX) return;
            if (prayer.WaveRenderer == null) prayer.WaveRenderer = prayer.Effect.GetComponent<SpriteRenderer>();
            var wave = prayer.WaveRenderer?.sprite;
            if (wave == null) return;

            // 两个帧组共用像素坐标。用游戏实际读出的轴心和 PPU 对齐，兼容模型转身。
            float facing = body.flipX ? -1f : 1f;
            float scale = wave.pixelsPerUnit / body.sprite.pixelsPerUnit;
            Vector2 offset = (wave.pivot - body.sprite.pivot) / body.sprite.pixelsPerUnit;
            var effect = prayer.Effect.transform;
            effect.localScale = new Vector3(facing * scale, scale, 1f);
            effect.localPosition = new Vector3(facing * offset.x, offset.y, 0f);
            prayer.FlipX = body.flipX;
        }

        internal static void End(BattleRole role)
        {
            if (role == null || !Active.TryGetValue(role, out var prayer)) return;
            Active.Remove(role);
            if (prayer.Effect != null) UnityEngine.Object.Destroy(prayer.Effect);
            if (prayer.Model != null && !role.IsDeath && prayer.Model.SpriteAnim?.CurrentPlayAnimKey == Pose)
                prayer.Model.PlayIdle(BattleHelper.IsInBattle);
        }
    }

    [HarmonyPatch(typeof(MagicSkillData), nameof(MagicSkillData.PlayMagicAnimAndAudio))]
    internal static class PrayerBeforeRelease
    {
        private static bool Prefix(MagicSkillData __instance, BattleRole self, ref Task __result)
        {
            if (CocoPrayer.UsesPrayer(self, __instance) && __instance.TotalRound + 1 < __instance.Config.CostRound &&
                CocoPrayer.TryBegin(self, __instance))
            {
                __result = CocoPrayer.SetStaffDown();
                return false;
            }
            CocoPrayer.End(self);
            return true;
        }
    }

#if DEP_CURRENT
    [HarmonyPatch(typeof(PlaySpriteAnimation), nameof(PlaySpriteAnimation.Play), typeof(string), typeof(float), typeof(bool?), typeof(bool))]
#else
    [HarmonyPatch(typeof(PlaySpriteAnimation), nameof(PlaySpriteAnimation.Play), typeof(string), typeof(float))]
#endif
    internal static class PrayerIdle
    {
        private static void Prefix(PlaySpriteAnimation __instance, ref string name)
        {
            if ((name == "idle" || name == "battle_idle" || name == "sp_idle") && CocoPrayer.KeepPose(__instance))
                name = CocoPrayer.Pose;
        }
    }
}
