using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using Game;
using HarmonyLib;
using MOD;
using UnityEngine;

namespace ValennaBattle
{
    internal static class ValennaAppearance
    {
        private const string ModelKey = "valenna_test_model";
        private const string PortraitKey = "valenna_portrait";
        private const string LucioPortraitKey = "lucio_partner_portrait";
        private const float PosePixelsPerUnit = 550f;

        private static readonly Dictionary<string, ValennaPose> Poses = ValennaPoses.All
            .Concat(ValennaPoses.IdleCycle.Skip(1)).ToDictionary(pose => pose.Key);

        // 调查员包已横翻本地待机和闪避。独立映射挂点，避免 ApplyAllyFacing 又将整个人翻回去。
        private const string InvestigatorPrefix = "va_inv_886511_";
        private static readonly Dictionary<string, ValennaPose> MirroredPoses = InvestigatorPoses();

        private static Dictionary<string, ValennaPose> InvestigatorPoses()
        {
            var map = new Dictionary<string, ValennaPose>();
            for (int i = 0; i < ValennaPoses.IdleCycle.Length; ++i)
                map[InvestigatorPrefix + "rest_" + i] = ValennaPoses.IdleCycle[i];
            map[InvestigatorPrefix + "evade"] = Poses["valenna_pose_dodge"];
            return map;
        }

        internal static Vector3? LightPoint(SpriteRenderer body, bool eye) =>
            PosePoint(body, eye ? (pose => pose.Eye) : (pose => pose.Sheath));

        internal static float ScreenFacing(SpriteRenderer body, Vector3 cameraRight, bool nativeSprite = false) =>
            ScreenFacing(Vector3.Dot(body.transform.TransformVector(Vector3.right), cameraRight), body.flipX,
                nativeSprite || body.sprite != null && body.sprite.name.StartsWith(InvestigatorPrefix, System.StringComparison.Ordinal));

        private static float ScreenFacing(float modelRight, bool flipX, bool nativeSprite)
        {
            // 原版模型朝右，瓦伦希娜切图朝左。阵位旋转和精灵镜像都能改变屏幕朝向。
            float spriteFacing = nativeSprite ? 1f : -1f;
            return spriteFacing * (modelRight < 0f ? -1f : 1f) * (flipX ? -1f : 1f);
        }

        internal static Vector3? GunPoint(SpriteRenderer body) => PosePoint(body, pose => pose.Gun);

        internal static Vector3? DeerWeaponPoint(SpriteRenderer body) =>
            PosePoint(body, pose => pose.Key is "valenna_pose_cross_out1" or "valenna_pose_cross_out2"
                ? new ValennaPoint(441, 239) : (ValennaPoint?)null);

        // 先用平剑切图的剑尖算好落点，再连续移动到该位置。
        internal static Vector3 ExecutionBladeTip(SpriteRenderer body)
        {
            ValennaPose pose = ValennaPoses.ExecutionAim;
            ValennaPoint tip = ValennaPoses.ExecutionBladeTip;
            return WorldPoint(body, new Vector2(tip.X - pose.FootX, pose.FootY - tip.Y) / PosePixelsPerUnit);
        }

        private static Vector3? PosePoint(SpriteRenderer body, System.Func<ValennaPose, ValennaPoint?> select)
        {
            Sprite sprite = body.sprite;
            if (sprite == null) return null;
            bool mirrored = MirroredPoses.TryGetValue(sprite.name, out ValennaPose pose);
            if (!mirrored && !Poses.TryGetValue(sprite.name, out pose)) return null;
            ValennaPoint? point = select(pose);
            if (!point.HasValue) return null;
            float x = mirrored ? sprite.rect.width - point.Value.X : point.Value.X;
            Vector2 position = new Vector2(x, sprite.rect.height - point.Value.Y) - sprite.pivot;
            return WorldPoint(body, position / sprite.pixelsPerUnit);
        }

        private static Vector3 WorldPoint(SpriteRenderer body, Vector2 position)
        {
            if (body.flipX) position.x = -position.x;
            if (body.flipY) position.y = -position.y;
            return body.transform.TransformPoint(position);
        }

#if DEP_CURRENT
        // 正式版 GetRes 直接走 LoadExternalResourceAsync，在它返回前已经共享并缓存精灵。
        // 在下载或本地 RTE 解码完成时校准一次，避免缓存里保留已销毁的原生 64 PPU 帧。
        [HarmonyPatch(typeof(ResourceLibraryData), nameof(ResourceLibraryData._LoadResByRTE),
            new[] { typeof(ResourceData), typeof(int) })]
        private static class LocalSpriteImport
        {
            private static void Postfix(ResourceData __0, int __1, ref Task<object> __result) =>
                ImportPose(__0, __1, ref __result);
        }

        [HarmonyPatch(typeof(ResourceLibraryData), "DownloadExternalResource",
            new[] { typeof(ResourceData), typeof(int), typeof(string) })]
#else
        [HarmonyPatch(typeof(ResourceLibraryData), nameof(ResourceLibraryData._LoadResByExtra))]
#endif
        private static class SpriteImport
        {
            private static void Postfix(ResourceData __0, int __1, ref Task<object> __result) =>
                ImportPose(__0, __1, ref __result);
        }

        private static void ImportPose(ResourceData data, int contentType, ref Task<object> load)
        {
            if (contentType != (int)ETextureReferenceType.RoleModelAnim || string.IsNullOrEmpty(data?.Key) || load == null)
                return;
            Vector2 foot;
            if (Poses.TryGetValue(data.Key, out ValennaPose pose))
                foot = new Vector2(pose.FootX, pose.FootY);
            else if (data.Key.StartsWith("vergilius_",System.StringComparison.Ordinal))
            {
                foot = data.Key switch {
                    "vergilius_guard" => new Vector2(121,472),
                    "vergilius_hit" => new Vector2(224,457),
                    "vergilius_thrust" => new Vector2(156,439),
                    "vergilius_run" => new Vector2(137,432),
                    _ => new Vector2(94,474)
                };
            }
            else if (!LucioShows.TryGetPoseFoot(data.Key, out foot))
                return;
            load = ApplyLayout(load, data.Key, foot);
        }

        private static async Task<object> ApplyLayout(Task<object> load, string key, Vector2 foot)
        {
            object result = await load;
            if (!(result is Sprite sprite) || sprite == null) return result;

            Rect rect = sprite.rect;
            var pivot = new Vector2(foot.x / rect.width, 1f - foot.y / rect.height);
            Sprite laidOut = Sprite.Create(sprite.texture, rect, pivot, PosePixelsPerUnit, 0, SpriteMeshType.FullRect);
            if (laidOut == null) return result;
            laidOut.name = key;
            laidOut.texture.filterMode = FilterMode.Bilinear;
            Object.Destroy(sprite);
            return laidOut;
        }

#if DEP_CURRENT
        [HarmonyPatch(typeof(PlaySpriteAnimation), nameof(PlaySpriteAnimation.Play),
            new[] { typeof(string), typeof(float),
                typeof(bool?), typeof(bool) })]
#else
        [HarmonyPatch(typeof(PlaySpriteAnimation), nameof(PlaySpriteAnimation.Play),
            new[] { typeof(string), typeof(float) })]
#endif
        private static class KeepPoseInterval
        {
            private static void Prefix(PlaySpriteAnimation __instance, string __0, out float __state)
            {
                __state = 0f;
                if (__instance.CurrentPlayAnimKey == __0) return;
                SpriteAnimationData clip = __instance.AnimationList?.Find(entry => entry?.Key == __0);
                if (clip == null || clip.IsUseOldMode || clip.SpriteDatas == null || clip.SpriteDatas.Count == 0) return;
                Sprite first = clip.SpriteDatas[0]?.Sprite;
                if (first != null && (Poses.ContainsKey(first.name) ||
                    first.name.StartsWith(LucioShows.PosePrefix, System.StringComparison.Ordinal)))
                    __state = clip.IntervalTime;
            }

            private static void Postfix(PlaySpriteAnimation __instance, float __state, ref float __result)
            {
                if (__state <= 0f || __result == 0f) return;
                SpriteAnimationData clip = __instance.CurrentAnimation;
                if (clip == null || clip.IntervalTime <= 0f) return;

                // 原生 Play 会把新格式序列的帧间隔重置为 0.1 秒。
                float ratio = __state / clip.IntervalTime;
                clip.IntervalTime = __state;
                __instance.CurDuration *= ratio;
                __result *= ratio;
            }
        }

        [HarmonyPatch(typeof(RTERoleModelConfig), nameof(RTERoleModelConfig.LoadRoleModel))]
        private static class FaceDirection
        {
            private static void Postfix(RoleModelData __0, GameObject __1)
            {
                if (__0.ModelName != ModelKey && __0.ModelName != LucioShows.ModelKey) return;
                SpriteRenderer body = __1.GetComponent<RoleModel>()?.SpriteRender;
                if (body != null) body.flipX = true;
            }
        }

        internal static void ApplyAllyFacing(BattleRole role, bool isAlly)
        {
            if (!isAlly || role?.Data == null) return;
            SpriteRenderer body = role.Model?.SpriteRender;
            if (body == null) return;
            if (ValennaBossBattle.IsGuide(role)) { body.flipX=false; return; }
            if (UsesValennaModel(role.Data, body) || LucioShows.IsPartner(role) &&
                (body.sprite?.name.StartsWith(LucioShows.PosePrefix, System.StringComparison.Ordinal) == true ||
                    role.Data.Custom_RoleModelName == LucioShows.ModelKey))
                body.flipX = true;
        }

        private static bool UsesValennaModel(RoleData data, SpriteRenderer body) =>
            data != null && (data.Custom_RoleModelName == ModelKey ||
                (body.sprite != null && Poses.ContainsKey(body.sprite.name)));

#if DEP_CURRENT
        // 原生同步和回放均在本机播放 Hit，发起 PlayHit 的入口可能被跳过。
        [HarmonyPatch(typeof(RoleModel), "PlayHitLocal")]
#else
        [HarmonyPatch(typeof(RoleModel), nameof(RoleModel.PlayHit))]
#endif
        private static class HitReaction
        {
            private const string HitPose = "gethit";
#if DEP_CURRENT
            private static bool Prefix(RoleModel __instance, ref Task __result)
            {
                if(!ValennaBossBattle.IsGuide(__instance.Role))return true;
                __result=Task.CompletedTask;
                VergiliusFilm.Guard(__instance.Role);
                return false;
            }
#endif

            private static void Postfix(RoleModel __instance)
            {
                BattleFightContent fight = BattleHelper.FightContent;
                if (!StrikeSequence.CanContinueBattle(fight) || !StrikeSequence.HasSprite(__instance)) return;
                BattleRole role = __instance.Role;
                SpriteRenderer body = __instance.SpriteRender;
                if (role == null || role.Model != __instance || role.IsDeath || !UsesValennaModel(role.Data, body))
                    return;
                _ = Play(__instance, role, body, fight);
            }

            private static async Task Play(RoleModel model, BattleRole role, SpriteRenderer body, BattleFightContent fight)
            {
                try
                {
                    PlaySpriteAnimation anim = model.SpriteAnim;
                    if (anim == null || !anim.isActiveAndEnabled || !anim.CheckExitAnim(HitPose) ||
                        anim.CurrentPlayAnimKey == HitPose || anim.CurrentPlayAnimKey == "death" ||
                        anim.CurrentPlayAnimKey == "coma") return;

                    body.flipX = StrikeSequence.StandingFlipX(model, body);
                    float duration = model.PlaySpriteAnim(HitPose, 1f);
                    if (duration <= 0f) return;
                    await new WaitForSeconds(duration);
                    if (StrikeSequence.CanContinueBattle(fight) && model != null && role.Model == model &&
                        !role.IsDeath && anim != null && anim.CurrentPlayAnimKey == HitPose)
                        model.PlayIdle(isFight: true);
                }
                catch (System.Exception error)
                {
                    ValennaPlugin.Instance.Warn($"瓦伦希娜受击演出失败。{error.Message}");
                }
            }
        }

#if DEP_CURRENT
        [HarmonyPatch(typeof(MOD_Entity_BattleRoom), nameof(MOD_Entity_BattleRoom.SetRole),
            new[] { typeof(RoleModel), typeof(bool), typeof(int), typeof(int), typeof(bool) })]
#else
        [HarmonyPatch(typeof(MOD_Entity_BattleRoom), nameof(MOD_Entity_BattleRoom.SetRole),
            new[] { typeof(BattleRole), typeof(bool), typeof(int), typeof(int) })]
#endif
        private static class PlaceAlly
        {
#if DEP_CURRENT
            private static void Postfix(RoleModel __0, bool __1, ref Task __result)
#else
            private static void Postfix(BattleRole __0, bool __1, ref Task __result)
#endif
            {
                if (__1 && __0 != null)
#if DEP_CURRENT
                    __result = FaceAfterPlacement(__result, __0.Role);
#else
                    __result = FaceAfterPlacement(__result, __0);
#endif
            }

            private static async Task FaceAfterPlacement(Task original, BattleRole role)
            {
                await original;
                ApplyAllyFacing(role, true);
            }
        }

        [HarmonyPatch(typeof(RoleData), nameof(RoleData.ReloadConfigData))]
        private static class ReloadPortrait
        {
            private static void Postfix(RoleData __instance)
            {
                bool lucio = IsLucioPartnerCard(__instance);
                string portrait = __instance.ConfigId == ValennaPlugin.PartnerId ? PortraitKey : lucio ? LucioPortraitKey : null;
                string previous = __instance.Custom_IconReference?.Key;
                bool defaultPortrait = previous == "icon_head_hailinna_default" || (lucio && previous == "lucio_portrait");
                if (portrait != null && defaultPortrait &&
                    __instance.ConfigData is PartnerData partner && partner.HeadCoverIcon?.Key == portrait)
                    __instance.Custom_IconReference = partner.HeadCoverIcon.Clone();
            }
        }

        private static bool IsLucioPartnerCard(RoleData data) =>
            data.ConfigId == LucioShows.PartnerId && (data is PartnerRoleData || data.ConfigData is PartnerData);

        private static class LucioTeammatePortrait
        {
            private sealed class PortraitScale
            {
                internal float OriginalX;
            }

            private static readonly ConditionalWeakTable<RectTransform, PortraitScale> Scales =
                new ConditionalWeakTable<RectTransform, PortraitScale>();

            [HarmonyPatch(typeof(UITeammateInfoElement), nameof(UITeammateInfoElement.SetElement))]
            private static class SetElement
            {
                private static void Postfix(UITeammateInfoElement __instance) => FaceRight(__instance);
            }

            [HarmonyPatch(typeof(UITeammateInfoElement), nameof(UITeammateInfoElement.Reset))]
            private static class Reset
            {
                private static void Postfix(UITeammateInfoElement __instance)
                {
                    if (__instance.Image_RoleIcon != null) RestoreScale(__instance.Image_RoleIcon.rectTransform);
                }
            }

            private static void FaceRight(UITeammateInfoElement element)
            {
                var image = element.Image_RoleIcon;
                if (image == null) return;
                RectTransform icon = image.rectTransform;
                if (!LucioShows.IsPartner(element.Role))
                {
                    RestoreScale(icon);
                    return;
                }

                // 队友栏预制体可以从上级节点继承镜像。只补偿头像图片。
                Canvas canvas = image.canvas;
                Vector3 right = canvas == null ? Vector3.right : canvas.rootCanvas.transform.right;
                if (Vector3.Dot(icon.TransformVector(Vector3.right), right) >= 0f) return;
                Vector3 scale = icon.localScale;
                if (!Scales.TryGetValue(icon, out _))
                    Scales.Add(icon, new PortraitScale { OriginalX = scale.x });
                scale.x = -scale.x;
                icon.localScale = scale;
            }

            private static void RestoreScale(RectTransform icon)
            {
                if (!Scales.TryGetValue(icon, out PortraitScale original)) return;
                Vector3 scale = icon.localScale;
                scale.x = original.OriginalX;
                icon.localScale = scale;
                Scales.Remove(icon);
            }
        }

        [HarmonyPatch(typeof(RoleData), nameof(RoleData.ProfessionName), MethodType.Getter)]
        private static class PartnerProfessionName
        {
            private static void Postfix(RoleData __instance, ref LocalizationKeyData __result)
            {
#if DEP_CURRENT
                if (__instance.ConfigId == VergiliusRules.Guide)
                {
                    __result = new LocalizationKeyData { InputText=ValennaText.IsEnglish ? "Fixer" : "收尾人" };
                    return;
                }
#endif
                if (IsLucioPartnerCard(__instance))
                {
                    __result = ValennaText.Key("lucio.profession", "蜘蛛巢 拇指子辈");
                    return;
                }
                // 旧副本存档可能用通用角色数据保存伙伴，专用模型键仍可识别。
                if (ValennaHeart.IsPreset(__instance) || ValennaBossEncounter.IsValencinaId(__instance.ConfigId) ||
                    __instance.Custom_RoleModelName == ModelKey ||
                    __instance.Custom_ModelReference?.Key == ModelKey ||
                    __instance.ConfigData?.ModelPathReference?.Key == ModelKey)
                    __result = ValennaText.Key("profession", "蜘蛛巢 拇指父辈");
            }
        }
    }
}
