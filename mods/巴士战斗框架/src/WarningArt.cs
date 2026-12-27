using UnityEngine;
using UnityEngine.UI;

namespace BusCombat
{
    public static partial class BusApi
    {
        /// <summary>技能详情标题的警示图标。复用或清空时传入 0。</summary>
        public static void SetSkillHeadingBadge(Text heading, int skillId)
        {
            if (heading != null) BusWarningArt.SetTraitHeadingBadge(heading, SkillLevel(skillId));
        }

        /// <summary>技能描述中使用的段数图。由框架持有，调用者无需释放。</summary>
        public static Sprite GetStageIcon(string numeral) => BusWarningArt.GetSprite("stage_" + numeral);
    }

    internal enum BusWarningStyle { Skill, TraitRow, TraitDetail, CompactTraitRow }

    internal static class BusWarningArt
    {
        private const string SlotBadge = "BusSlotDanger";

        internal static Sprite GetSprite(string key) => BurstArt.Get(key);

        internal static int Level(int skillId) => BusApi.SkillLevel(skillId);

        internal static Sprite Badge(int level) => GetSprite("danger_" + level);

        internal static void SetTraitHeadingBadge(Text heading, int level, Sprite badge = null)
        {
            const string name = "BusTraitDanger";
            RectTransform rect = heading.rectTransform;
            var icon = rect.Find(name)?.GetComponent<Image>();
            if (level == 0)
            {
                if (icon != null) icon.enabled = false;
                return;
            }

            var right = new Vector2(1f, 0.5f);
            if (icon == null) icon = AddBadge(rect, name, right, right);
            icon.sprite = badge != null ? badge : Badge(level);
            float edge = Mathf.Clamp(heading.fontSize * 0.8f, 10f, 18f);
            icon.rectTransform.sizeDelta = new Vector2(edge, edge);
            icon.rectTransform.anchoredPosition = new Vector2(-4f, 0f);
            icon.enabled = icon.sprite != null;
        }

        internal static void SetSlot(RectTransform parent, int level)
        {
            if (parent == null) return;
            bool visible = level > 0;
            var badge = parent.Find(SlotBadge) as RectTransform;
            if (badge == null && !visible) return;
            if (badge == null)
            {
                badge = AddBadge(parent, SlotBadge, new Vector2(0.5f, 1f), new Vector2(0.5f, 0f)).rectTransform;
                badge.anchoredPosition = Vector2.zero;
            }
            if (visible)
            {
                float edge = Mathf.Clamp(parent.rect.height * 0.57f, 16f, 34f);
                Image image = badge.GetComponent<Image>();
                Sprite sprite = Badge(level);
                if (sprite == null || sprite.rect.width <= 0f)
                {
                    badge.gameObject.SetActive(false);
                    return;
                }
                if (image.sprite != sprite) image.sprite = sprite;
                Rect art = sprite.rect;
                var size = new Vector2(edge, edge * art.height / art.width);
                if (badge.sizeDelta != size) badge.sizeDelta = size;
            }
            if (badge.gameObject.activeSelf != visible) badge.gameObject.SetActive(visible);
        }

        internal static Image AddBadge(RectTransform parent, string name, Vector2 anchor, Vector2 pivot)
        {
            var child = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(LayoutElement));
            var image = child.GetComponent<Image>();
            child.GetComponent<LayoutElement>().ignoreLayout = true;
            image.rectTransform.SetParent(parent, false);
            image.rectTransform.anchorMin = image.rectTransform.anchorMax = anchor;
            image.rectTransform.pivot = pivot;
            image.preserveAspect = true;
            image.raycastTarget = false;
            return image;
        }
    }

    internal sealed class BusMenuWarning : MonoBehaviour
    {
        private Image _left, _right;
        private RawImage _strip;
        private CanvasRenderer _border;
        private RectTransform _rect;
        private float _tileWidth;
        private BusWarningStyle _style;

        internal void Bind(int level, bool masked, BusWarningStyle style, Sprite badge)
        {
            _style = style;
            if (_strip == null)
            {
                _rect = (RectTransform)transform;
                _border = GetComponent<CanvasRenderer>();
                _left = BusWarningArt.AddBadge(_rect, "DangerLeft", new Vector2(0f, 0.5f), new Vector2(0f, 0.5f));
                _right = BusWarningArt.AddBadge(_rect, "DangerRight", new Vector2(1f, 0.5f), new Vector2(1f, 0.5f));
                var bar = new GameObject("WarningStrip", typeof(RectTransform), typeof(CanvasRenderer), typeof(RawImage), typeof(LayoutElement));
                bar.GetComponent<LayoutElement>().ignoreLayout = true;
                _strip = bar.GetComponent<RawImage>();
                _strip.raycastTarget = false;
                _strip.rectTransform.SetParent(_rect, false);
                _strip.rectTransform.anchorMin = Vector2.up;
                _strip.rectTransform.anchorMax = Vector2.one;
                _strip.rectTransform.pivot = new Vector2(0.5f, 1f);
            }
            _left.sprite = _right.sprite = badge != null ? badge : BusWarningArt.Badge(level);
            Texture texture = BusWarningArt.GetSprite(level <= 2 ? "warning_2" : "warning_3")?.texture;
            if (texture != null) texture.wrapMode = TextureWrapMode.Repeat;
            _strip.texture = texture;
            Color tint = new Color(1f, 1f, 1f, masked ? 0.57f : 1f);
            _left.color = _right.color = _strip.color = tint;
            _left.enabled = _right.enabled = _left.sprite != null && style != BusWarningStyle.TraitDetail;
            _strip.enabled = enabled = level > 1 && texture != null;
            Fit();
        }

        internal void Hide()
        {
            if (_strip != null) _left.enabled = _right.enabled = _strip.enabled = false;
            enabled = false;
        }

        private void OnRectTransformDimensionsChange() { if (_strip?.texture != null && enabled) Fit(); }

        private void Fit()
        {
            bool skill = _style == BusWarningStyle.Skill;
            bool compact = _style == BusWarningStyle.CompactTraitRow;
            float edge = compact ? 12f : skill ? Mathf.Clamp(_rect.rect.height * 0.55f, 12f, 30f) :
                2f * Mathf.Clamp(_rect.rect.height * 0.32f, 8f, 15f);
            _left.rectTransform.sizeDelta = _right.rectTransform.sizeDelta = new Vector2(edge, edge);
            // 三栏卡为 101 × 29。两角上方分别留给记忆点、开关或锁，右侧还要避开选中箭头。
            float inset = compact ? 8f : skill ? 3f : 5f;
            float y = compact ? -2f : 0f;
            _left.rectTransform.anchoredPosition = new Vector2(inset, y);
            _right.rectTransform.anchoredPosition = new Vector2(-inset, y);
            float height = compact ? 3f : skill ? Mathf.Clamp(_rect.rect.height * 0.21f, 5f, 12f) :
                Mathf.Clamp(_rect.rect.height * 0.15f, 3f, 7f);
            _strip.rectTransform.sizeDelta = new Vector2(compact ? -44f : -8f, height);
            _strip.rectTransform.anchoredPosition = Vector2.zero;
            _tileWidth = _strip.texture != null ? height * _strip.texture.width / _strip.texture.height : 0f;
            Scroll();
        }

        private void Update()
        {
            Scroll();
            if (_style != BusWarningStyle.TraitRow && _style != BusWarningStyle.CompactTraitRow) return;
            float pulse = 0.8f + 0.2f * Mathf.Cos(Time.unscaledTime * 5f);
            _border.SetAlpha(pulse);
            _strip.canvasRenderer.SetAlpha(pulse);
        }

        private void Scroll()
        {
            if (_tileWidth <= 0f) return;
            float width = Mathf.Max(0f, _strip.rectTransform.rect.width);
            _strip.uvRect = new Rect(Mathf.Repeat(-Time.unscaledTime * 36f / _tileWidth, 1f), 0f, width / _tileWidth, 1f);
        }
    }
}
