using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Game;
using HarmonyLib;
using MOD;
using UnityEngine;
using UnityEngine.UI;

namespace AttackTargetVisualizer
{
    internal sealed class SecretRuleIcons : MonoBehaviour
    {
        // 旧版 Unity Text 无行内图片。用透明字槽的实际字形四边形定位状态图标。
        private const string Slot = "<color=#16FE0201>M</color>\u2060";
        private static readonly Color32 SlotColor = new Color32(22, 254, 2, 1);
        private static readonly Regex ColoredToken = new Regex(
            @"<color=#[0-9A-F]{6}>(?:【[^】<]+】|\[[^\]<]+\])</color>", RegexOptions.Compiled);
        private static readonly Dictionary<int, Task<Sprite>> Icons = new Dictionary<int, Task<Sprite>>();

        private readonly List<Image> _images = new List<Image>();
        private readonly List<Sprite> _sprites = new List<Sprite>();
        private readonly TextGenerator _generator = new TextGenerator();
        private Text _label;
        private bool _originalRichText;
        private string _source;
        private string _rendered;
        private int _revision;
        private bool _needsLayout;
        private TextGenerationSettings _settings;

        internal static readonly Type[] Patches =
        {
            typeof(LocalizedText), typeof(Tooltip), typeof(OffsetTooltip), typeof(Equipment),
            typeof(ItemTerm), typeof(KeepSpacing)
        };

        private static bool IsRule(string text)
        {
            if (string.IsNullOrEmpty(text) || !text.Contains("<color=#")) return false;
            foreach (Match match in ColoredToken.Matches(text))
                if (SecretRuleText.IsStyledToken(match.Value)) return true;
            return false;
        }

        private static void Style(Text label)
        {
            if (label == null) return;
            var view = label.GetComponent<SecretRuleIcons>();
            string text = view != null && label.text == view._rendered ? view._source : label.text;
            if (!IsRule(text))
            {
                if (view != null) view.enabled = false;
                return;
            }
            if (view == null)
            {
                view = label.gameObject.AddComponent<SecretRuleIcons>();
                view._label = label;
                view._originalRichText = label.supportRichText;
            }
            view.enabled = true;
            label.supportRichText = true;
        }

        private void LateUpdate()
        {
            if (_label == null || !_label.isActiveAndEnabled) return;
            if (_label.text != _source && _label.text != _rendered)
            {
                _source = _label.text;
                _rendered = null;
                _sprites.Clear();
                HideFrom(0);
                int revision = ++_revision;
                if (!IsRule(_source))
                {
                    enabled = false;
                    return;
                }
                if (_label.font != null && _label.font.HasCharacter('M'))
                    _ = InsertIcons(_source, revision);
            }

            _label.supportRichText = true;
            TextGenerationSettings settings = _label.GetGenerationSettings(_label.rectTransform.rect.size);
            if (!_needsLayout && _settings.Equals(settings)) return;
            _settings = settings;
            _needsLayout = false;
            LayoutIcons();
        }

        private async Task InsertIcons(string text, int revision)
        {
            try
            {
                foreach (Match match in ColoredToken.Matches(text))
                {
                    if (!SecretRuleText.TryBuffId(match.Value, out int id)) continue;
                    if (!Icons.TryGetValue(id, out var load) || (load.IsCompletedSuccessfully && load.Result == null))
                        Icons[id] = load = LoadIcon(id);
                    await load;
                }
                if (this == null || !isActiveAndEnabled || revision != _revision || _label.text != text) return;

                string decorated = ColoredToken.Replace(text, match =>
                {
                    if (!SecretRuleText.TryBuffId(match.Value, out int id) || Icons[id].Result == null)
                        return match.Value;
                    _sprites.Add(Icons[id].Result);
                    return Slot + match.Value;
                });
                _rendered = decorated;
                _needsLayout = true;
            }
            catch (Exception error) { AttackTargetPlugin.LogError("状态说明图标加载失败：" + error.Message); }
        }

        private static async Task<Sprite> LoadIcon(int id)
        {
            if (!Singleton<ResManager>.HasInstance) return null;
            var reference = Singleton<ResManager>.Instance.BuffFactory.Find(id)?.IconPathReference;
            if (reference == null) return null;
            Sprite sprite = null;
            await reference.GetResLoad((Sprite icon) => sprite = icon);
            return sprite;
        }

        private void LayoutIcons()
        {
            int index = 0;
            float pixels = _label.pixelsPerUnit;
            if (_sprites.Count > 0 && pixels > 0f && _generator.Populate(_rendered, _settings))
            {
                var verts = _generator.verts;
                Color32 tinted = (Color)SlotColor * _label.color;
                for (int i = 0; i + 3 < verts.Count && index < _sprites.Count; i += 4)
                {
                    UIVertex a = verts[i], c = verts[i + 2];
                    if (a.color.a > 1 || !(SameColor(a.color, SlotColor) || SameColor(a.color, tinted))) continue;
                    Vector2 min = Vector2.Min(a.position, c.position) / pixels;
                    Vector2 max = Vector2.Max(a.position, c.position) / pixels;
                    if (max.x - min.x < 1f || max.y - min.y < 1f) continue;
                    Image image = GetImage(index);
                    image.sprite = _sprites[index++];
                    RectTransform rect = image.rectTransform;
                    rect.anchorMin = rect.anchorMax = _label.rectTransform.pivot;
                    rect.anchoredPosition = (min + max) * 0.5f;
                    float edge = Mathf.Min(max.x - min.x, _label.fontSize * 0.9f);
                    rect.sizeDelta = new Vector2(edge, edge);
                    image.enabled = true;
                }
            }
            // 若当前字体或框体不能生成完整字槽，保留有色正文，等下次布局更新。
            bool allIconsFit = index == _sprites.Count && _rendered != null;
            string display = allIconsFit ? _rendered : _source;
            if (_label.text != display) _label.text = display;
            if (!allIconsFit) index = 0;
            HideFrom(index);
        }

        private static bool SameColor(Color32 a, Color32 b) =>
            Mathf.Abs(a.r - b.r) < 3 && Mathf.Abs(a.g - b.g) < 3 && Mathf.Abs(a.b - b.b) < 3;

        private Image GetImage(int index)
        {
            if (index < _images.Count) return _images[index];
            var child = new GameObject("SecretRuleIcon", typeof(RectTransform), typeof(Image));
            child.transform.SetParent(transform, false);
            Image image = child.GetComponent<Image>();
            image.preserveAspect = true;
            image.raycastTarget = false;
            _images.Add(image);
            return image;
        }

        private void HideFrom(int index)
        {
            for (int i = index; i < _images.Count; i++) _images[i].enabled = false;
        }

        private void OnDisable()
        {
            ++_revision;
            if (_label != null)
            {
                if (_rendered != null && _label.text == _rendered) _label.text = _source;
                _label.supportRichText = _originalRichText;
            }
            _source = _rendered = null;
            _sprites.Clear();
            HideFrom(0);
        }

        private void OnRectTransformDimensionsChange() => _needsLayout = true;

        [HarmonyPatch(typeof(GameHelper), nameof(GameHelper.SetLocalization),
            new[] { typeof(Text), typeof(LocalizationKeyData), typeof(object[]) })]
        private static class LocalizedText
        {
            private static void Postfix(Text __0) => Style(__0);
        }

#if DEP_CURRENT
        private static async Task StyleAfterOpen(Task original, UIDetailedTipPanel panel)
        {
            await original;
            if (panel != null && panel.IsOpen) Style(panel.Text_NameContent);
        }
#endif

        [HarmonyPatch(typeof(UIDetailedTipPanel), nameof(UIDetailedTipPanel.Open),
#if DEP_CURRENT
            new[] { typeof(LocalizationKeyData), typeof(Vector3), typeof(LocalizationKeyData), typeof(ETipAlignmentType), typeof(GameObject) })]
#else
            new[] { typeof(LocalizationKeyData), typeof(Vector3), typeof(LocalizationKeyData), typeof(ETipAlignmentType) })]
#endif
        private static class Tooltip
        {
#if DEP_CURRENT
            private static void Postfix(UIDetailedTipPanel __instance, ref Task __result) =>
                __result = StyleAfterOpen(__result, __instance);
#else
            private static void Postfix(UIDetailedTipPanel __instance) => Style(__instance.Text_NameContent);
#endif
        }

        [HarmonyPatch(typeof(UIDetailedTipPanel), nameof(UIDetailedTipPanel.Open),
#if DEP_CURRENT
            new[] { typeof(LocalizationKeyData), typeof(Vector3), typeof(Vector3), typeof(LocalizationKeyData), typeof(ETipAlignmentType), typeof(bool), typeof(bool), typeof(Func<bool>) })]
#else
            new[] { typeof(LocalizationKeyData), typeof(Vector3), typeof(Vector3), typeof(LocalizationKeyData), typeof(ETipAlignmentType) })]
#endif
        private static class OffsetTooltip
        {
#if DEP_CURRENT
            private static void Postfix(UIDetailedTipPanel __instance, ref Task __result) =>
                __result = StyleAfterOpen(__result, __instance);
#else
            private static void Postfix(UIDetailedTipPanel __instance) => Style(__instance.Text_NameContent);
#endif
        }

        [HarmonyPatch(typeof(UIDetailedTipPanel), nameof(UIDetailedTipPanel.SetItemDescription))]
        private static class Equipment
        {
#if DEP_CURRENT
            private static void Postfix(List<Transform> ____itemDescElements, ref Task __result) =>
                __result = AfterItem(__result, ____itemDescElements);

            private static async Task AfterItem(Task original, List<Transform> elements)
            {
                await original;
                ApplyStyles(elements);
            }

            private static void ApplyStyles(List<Transform> ____itemDescElements)
#else
            private static void Postfix(List<Transform> ____itemDescElements)
#endif
            {
                if (____itemDescElements == null) return;
                foreach (Transform element in ____itemDescElements)
                    if (element != null) Style(element.GetComponent<Text>());
            }
        }

        [HarmonyPatch(typeof(UIDetailTermDesElement), nameof(UIDetailTermDesElement.Fresh))]
        private static class ItemTerm
        {
            private static void Postfix(UIDetailTermDesElement __instance) => Style(__instance.Text_Des);
        }

#if DEP_CURRENT
        [HarmonyPatch(typeof(TextAddSpace), "AddSpace")]
#else
        [HarmonyPatch(typeof(TextAddSpace), "TryAddSpacesToText")]
#endif
        private static class KeepSpacing
        {
            private static bool Prefix(Text __0) => __0 == null || !IsRule(__0.text);
        }
    }
}
