using System.Collections.Generic;
using Game;
using HarmonyLib;
using UnityEngine;
using UnityEngine.UI;

namespace BusCombat
{
#if DEP_CURRENT
    public sealed partial class BusProfile
    {
        // 非警示技能的菜单边框和所有行动框可根据本场角色筛选。警示徽标始终按等级显示。
        public System.Func<BattleRole, int, bool> SkillFrameVisible;
        // 只提供显示规则，登记技能不参与框架的攻击类型判定。
        public bool SkillFramesOnly;
    }
#endif

    public static partial class BusApi
    {
        internal static bool ShowSkillFrame(BattleRole actor, int skillId)
        {
#if DEP_CURRENT
            foreach (var registration in All.Values)
            {
                var profile = registration.Profile;
                if (profile.SkillFrameVisible == null || !profile.Skills.ContainsKey(skillId)) continue;
                try { return profile.SkillFrameVisible(actor, skillId); }
                catch (System.Exception ex) { BusPlugin.LogError("技能边框筛选失败：" + ex); return false; }
            }
#endif
            return true;
        }
    }

    internal sealed class BusSkillFrame : MaskableGraphic
    {
        private const string OverlayName = "BusSkillFrame";
        private static readonly Color32 Yellow = new Color32(255, 213, 54, 255);
        private static readonly Color32 Orange = new Color32(255, 151, 58, 255);
        private static readonly Color32 Red = new Color32(249, 49, 64, 255);
        private Color _accent;
        private bool _warning;
        private bool _selected;
        private bool _masked;
        private BusWarningStyle _warningStyle;

        internal static bool TryColor(int skillId, out Color32 accent)
        {
            if (BusApi.TrySkillColor(skillId, out accent)) return true;
            accent = BusApi.SkillLevel(skillId) switch
            {
                1 => Yellow, 2 => Orange, 3 => Red, _ => default
            };
            return accent.a != 0;
        }

        private static void SetMenuFrame(BattleSkillSelectElement element)
        {
            if (element.ImageSwitch_Bg == null) return;
            int skillId = element.SkillData?.Id ?? 0;
            int level = BusWarningArt.Level(skillId);
            if (!TryColor(skillId, out Color32 accent) ||
                (level == 0 && !BusApi.ShowSkillFrame(BattleHelper.BattleHeroInfo, skillId)))
            {
                Hide(element.ImageSwitch_Bg.transform);
                return;
            }
#if DEP_CURRENT
            bool selected = element.Image_Arrow != null && element.Image_Arrow.gameObject.activeSelf;
#else
            bool selected = element.Image_ChooseFrame != null && element.Image_ChooseFrame.gameObject.activeSelf;
#endif
            Show(element.ImageSwitch_Bg.transform, accent, level, selected, element.Masked);
        }

        private static void Show(Transform parent, Color accent, int level, bool selected, bool masked,
            BusWarningStyle warningStyle = BusWarningStyle.Skill, Sprite badge = null)
        {
            Transform existing = parent.Find(OverlayName);
            BusSkillFrame overlay;
            if (existing == null)
            {
                var item = new GameObject(OverlayName, typeof(RectTransform), typeof(CanvasRenderer),
                    typeof(LayoutElement), typeof(BusSkillFrame));
                var rect = (RectTransform)item.transform;
                rect.SetParent(parent, false);
                rect.SetAsFirstSibling();
                rect.anchorMin = Vector2.zero;
                rect.anchorMax = Vector2.one;
                rect.offsetMin = rect.offsetMax = Vector2.zero;
                item.GetComponent<LayoutElement>().ignoreLayout = true;
                overlay = item.GetComponent<BusSkillFrame>();
                overlay.raycastTarget = false;
            }
            else overlay = existing.GetComponent<BusSkillFrame>();

            overlay._accent = accent;
            overlay._warning = level > 0;
            overlay._selected = selected;
            overlay._masked = masked;
            overlay._warningStyle = warningStyle;
            overlay.gameObject.SetActive(true);
            var art = overlay.GetComponent<BusMenuWarning>();
            if (level > 0)
            {
                overlay.rectTransform.SetAsLastSibling();
                if (art == null) art = overlay.gameObject.AddComponent<BusMenuWarning>();
                art.Bind(level, masked, warningStyle, badge);
            }
            else
            {
                if (art != null) art.Hide();
                overlay.rectTransform.SetAsFirstSibling();
            }
            overlay.SetVerticesDirty();
        }

        private static void Hide(Transform parent)
        {
            Transform existing = parent?.Find(OverlayName);
            if (existing != null) existing.gameObject.SetActive(false);
        }

        internal static void SetTraitWarning(Transform background, int traitId, BusWarningStyle style, Text heading = null)
        {
            if (background == null) return;
            int level = TraitLevel(traitId);
            var badge = level > 0 ? BusApi.TraitBadge(traitId) : default;
            if (heading != null) BusWarningArt.SetTraitHeadingBadge(heading, level, badge.icon);
            if (level == 0) Hide(background);
            else Show(background, badge.icon != null ? (Color)badge.color : level == 1 ? Yellow : level == 2 ? Orange : Red,
                level, selected: false, masked: false, warningStyle: style, badge: badge.icon);
        }

        private static int TraitLevel(int traitId) => BusApi.TraitLevel(traitId);

        [HarmonyPatch(typeof(BattleSkillSelectElement), nameof(BattleSkillSelectElement.SetSkillElement))]
        private static class BindMenu
        {
#if DEP_CURRENT
            private sealed class Preview
            {
                internal CanvasGroup Group;
                internal float Alpha;
                internal bool Raycasts;
            }
            private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<BattleSkillSelectElement, Preview>
                Binding = new();

            private static void Postfix(BattleSkillSelectElement __instance, SkillInfoElementData __1,
                ref System.Threading.Tasks.Task<bool> __result)
            {
                Preview preview = null;
                if (!__result.IsCompleted && AttackHand.MayCollapse(__1))
                {
                    Restore(__instance);
                    var group = __instance.GetComponent<CanvasGroup>() ?? __instance.gameObject.AddComponent<CanvasGroup>();
                    preview = new Preview { Group = group, Alpha = group.alpha, Raycasts = group.blocksRaycasts };
                    Binding.Add(__instance, preview);
                    group.alpha = 0f;
                    group.blocksRaycasts = false;
                }
                __result = Finish(__result, __instance, preview);
            }
            internal static void Restore(BattleSkillSelectElement element)
            {
                if (!Binding.TryGetValue(element, out var pending)) return;
                Binding.Remove(element);
                if (pending.Group == null) return;
                pending.Group.alpha = pending.Alpha;
                pending.Group.blocksRaycasts = pending.Raycasts;
            }

            private static async System.Threading.Tasks.Task<bool> Finish(
                System.Threading.Tasks.Task<bool> binding, BattleSkillSelectElement element, Preview preview)
            {
                bool ready = false;
                try
                {
                    ready = await binding;
                    if (ready && element != null) SetMenuFrame(element);
                    return ready;
                }
                finally
                {
                    // 正常路径等原生 SetMasked 决定显隐。加载失败或回收时不可留下透明按钮。
                    if (!ready && preview != null && Binding.TryGetValue(element, out var current) && current == preview)
                        Restore(element);
                }
            }
#else
            // 原生异步方法先同步完成 Reset 和 SkillData 绑定，再等待添加按钮监听。
            private static void Postfix(BattleSkillSelectElement __instance) => SetMenuFrame(__instance);
#endif
        }

        [HarmonyPatch(typeof(BattleSkillSelectElement), nameof(BattleSkillSelectElement.SetSelectState))]
        private static class RefreshSelection
        {
            private static void Postfix(BattleSkillSelectElement __instance) => SetMenuFrame(__instance);
        }

        [HarmonyPatch(typeof(BattleSkillSelectElement), nameof(BattleSkillSelectElement.SetMasked))]
        private static class RefreshMask
        {
            private static void Postfix(BattleSkillSelectElement __instance)
            {
#if DEP_CURRENT
                BindMenu.Restore(__instance);
#endif
                SetMenuFrame(__instance);
            }
        }

        [HarmonyPatch(typeof(BattleSkillSelectElement), nameof(BattleSkillSelectElement.Reset))]
        private static class ResetMenu
        {
            private static void Prefix(BattleSkillSelectElement __instance)
            {
#if DEP_CURRENT
                BindMenu.Restore(__instance);
#endif
                Hide(__instance.ImageSwitch_Bg?.transform);
            }
        }

        [HarmonyPatch(typeof(UIBattlePanel), "_ClearBattleSkillSelectElement")]
        private static class RecycleMenu
        {
            private static void Prefix(List<BattleSkillSelectElement> ____skillSelectElement)
            {
                if (____skillSelectElement == null) return;
                foreach (BattleSkillSelectElement element in ____skillSelectElement)
                    if (element != null) Hide(element.ImageSwitch_Bg?.transform);
            }
        }

        internal static void SetActionFrame(Transform parent, BattleRole actor, Game.SkillData.BattleSkillData skill)
        {
            if (parent == null) return;
            BusApi.RefreshIcon(parent.GetComponent<Image>(), actor, skill);
            if (skill?.IsItemSkill != false || !TryColor(skill.Id, out Color32 color) ||
                !BusApi.ShowSkillFrame(actor, skill.Id))
            {
                Hide(parent);
                return;
            }
            var frame = parent.Find(OverlayName)?.GetComponent<BusSkillFrame>();
            if (frame != null && frame.gameObject.activeSelf && frame._accent == (Color)color) return;
            Show(parent, color, level: 0, selected: false, masked: false);
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            Rect box = GetPixelAdjustedRect();
            if (box.width < 10f || box.height < 5f) return;
            float maxWidth = _warningStyle == BusWarningStyle.Skill ? 3f : 2f;
            float width = Mathf.Clamp(box.height * 0.054f, 1.5f, maxWidth);
            float chamfer = _warning ? Mathf.Min(box.height * 0.22f, 8f) : 1.5f;
            Color border = _masked ? Color.Lerp(_accent, Color.gray, 0.69f) :
                _selected ? Color.Lerp(_accent, Color.white, 0.32f) : _accent;
            border.a = _masked ? 0.64f : 0.94f;
            Stroke(mesh, box, chamfer, width, border);
            Rect inset = Rect.MinMaxRect(box.xMin + width, box.yMin + width, box.xMax - width, box.yMax - width);
            border.a *= 0.26f;
            Stroke(mesh, inset, Mathf.Max(0f, chamfer - width * 0.5f), 1f, border);
        }

        private static void Stroke(VertexHelper mesh, Rect outer, float chamfer, float line, Color color)
        {
            Rect inner = Rect.MinMaxRect(outer.xMin + line, outer.yMin + line, outer.xMax - line, outer.yMax - line);
            if (inner.width <= 0f || inner.height <= 0f) return;
            float innerChamfer = Mathf.Max(0f, chamfer - line * 0.65f);
            for (int i = 0; i < 8; i++)
            {
                int next = (i + 1) % 8;
                Quad(mesh, Corner(outer, chamfer, i), Corner(outer, chamfer, next),
                    Corner(inner, innerChamfer, next), Corner(inner, innerChamfer, i), color);
            }
        }

        private static Vector2 Corner(Rect rect, float cut, int index) => index switch
        {
            0 => new Vector2(rect.xMin + cut, rect.yMax),
            1 => new Vector2(rect.xMax - cut, rect.yMax),
            2 => new Vector2(rect.xMax, rect.yMax - cut),
            3 => new Vector2(rect.xMax, rect.yMin + cut),
            4 => new Vector2(rect.xMax - cut, rect.yMin),
            5 => new Vector2(rect.xMin + cut, rect.yMin),
            6 => new Vector2(rect.xMin, rect.yMin + cut),
            _ => new Vector2(rect.xMin, rect.yMax - cut)
        };

        private static void Quad(VertexHelper mesh, Vector2 topLeft, Vector2 topRight,
            Vector2 bottomRight, Vector2 bottomLeft, Color color)
        {
            int first = mesh.currentVertCount;
            mesh.AddVert(topLeft, color, Vector2.zero);
            mesh.AddVert(topRight, color, Vector2.zero);
            mesh.AddVert(bottomRight, color, Vector2.zero);
            mesh.AddVert(bottomLeft, color, Vector2.zero);
            mesh.AddTriangle(first, first + 1, first + 2);
            mesh.AddTriangle(first, first + 2, first + 3);
        }
    }
}
