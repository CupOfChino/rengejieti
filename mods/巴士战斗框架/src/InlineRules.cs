using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Game;
using Game.SkillData;
using HarmonyLib;
using MOD;
using UnityEngine;
using UnityEngine.UI;

namespace BusCombat
{
    internal static class BusRuleVisuals
    {
        [HarmonyPatch(typeof(GameHelper), nameof(GameHelper.SetLocalization),
            new[] { typeof(Text), typeof(LocalizationKeyData), typeof(object[]) })]
        private static class LocalizedRule
        {
            [HarmonyPriority(Priority.Last)]
            private static void Postfix(Text __0) => BusApi.Decorate(__0);
        }

        [HarmonyPatch(typeof(UIDetailedTipPanel), nameof(UIDetailedTipPanel.Open),
            new[] { typeof(LocalizationKeyData), typeof(Vector3), typeof(Vector3), typeof(LocalizationKeyData), typeof(ETipAlignmentType) })]
        private static class OffsetTooltip

        {
            private static void Postfix(UIDetailedTipPanel __instance) => BusApi.Decorate(__instance.Text_NameContent);
        }
        [HarmonyPatch(typeof(UIDetailedTipPanel), nameof(UIDetailedTipPanel.Open),
            new[] { typeof(LocalizationKeyData), typeof(Vector3), typeof(LocalizationKeyData), typeof(ETipAlignmentType) })]
        private static class Tooltip

        {
            private static void Postfix(UIDetailedTipPanel __instance) => BusApi.Decorate(__instance.Text_NameContent);
        }
        [HarmonyPatch(typeof(UISpecialityInfoElement), nameof(UISpecialityInfoElement.SetElement),
            new[] { typeof(MOD_Dynamic_Trait), typeof(bool), typeof(ScrollRect) })]
        private static class TraitScope
        {

            private static void Postfix(UISpecialityInfoElement __instance, MOD_Dynamic_Trait __0)
            {
                BusSkillFrame.SetTraitWarning(__instance.transform, __0?.Id ?? 0,
                    BusWarningStyle.TraitDetail, __instance.Text_Name);
                BusApi.Decorate(__instance.Text_Desc);
            }
        }

        [HarmonyPatch(typeof(UICharacterTraitInfoElement), nameof(UICharacterTraitInfoElement.FreshData))]
        private static class TraitRowWarning
        {
            private static void Postfix(UICharacterTraitInfoElement __instance, MOD_Dynamic_Trait __0) =>
                SetTraitRowWarning(__instance, __0?.Config?.Id ?? 0);
        }

        [HarmonyPatch(typeof(UICharacterTraitInfoElement), nameof(UICharacterTraitInfoElement.Reset))]
        private static class ClearTraitRowWarning
        {
            private static void Postfix(UICharacterTraitInfoElement __instance) => SetTraitRowWarning(__instance, 0);
        }

        private static void SetTraitRowWarning(UICharacterTraitInfoElement row, int traitId)
        {
            BusSkillFrame.SetTraitWarning(row.ImageSwitch_UnSelect?.RectTrans, traitId, BusWarningStyle.TraitRow);
            BusSkillFrame.SetTraitWarning(row.ImageSwitch_Select?.RectTrans, traitId, BusWarningStyle.TraitRow);
        }
    }
    internal sealed class BusInlineRules : MonoBehaviour, ILayoutElement
    {
        // Unity 的旧版 Text 没有 sprite 标签。透明 ASCII 字槽只在对应图标已加载后插入。
        private const string Slot = "<color=#49EC8E01>M</color>\u2060";
        private static readonly Color32 SlotColor = new Color32(73, 236, 142, 1);
        // 老版作者插件会把特定六位色的中文词再次当成图标。只在本组件渲染时明确写出不透明度。
        // 已有八位色承载的可点击词条编码必须原样保留。
        private static readonly Regex Rgb = new Regex(@"<color=#([0-9A-Fa-f]{6})>", RegexOptions.Compiled);
        private static string Owned(string source) => Rgb.Replace(source, "<color=#${1}FF>");
        private static string Plain(string source) => StyledWord.Replace(Owned(source), "");
        private static readonly Regex StyledWord = new Regex(
            @"\[\[(?:buff:(?<id>[0-9]{1,10})|stage:(?<stage>I|II|III|IV|V|IX))\]\]", RegexOptions.Compiled);
        internal static void Attach(Text label)
        {
            if (label == null) return;
            var text = label.text;
            if (string.IsNullOrEmpty(text) || text.IndexOf("[[", StringComparison.Ordinal) < 0 ||
                !StyledWord.IsMatch(text)) return;
            var rules = label.GetComponent<BusInlineRules>() ?? label.gameObject.AddComponent<BusInlineRules>();
            rules.Set(label, true, false);
            rules.LateUpdate();
        }

        private static readonly Dictionary<int, Task<Sprite>> Icons = new Dictionary<int, Task<Sprite>>();

        private readonly List<Image> _images = new List<Image>();
        private readonly List<Sprite> _run = new List<Sprite>();
        private readonly TextGenerator _generator = new TextGenerator();
        private Text _label;
        private TextAnchor _alignment;
        private VerticalWrapMode _wrap;
        private bool _richText;
        private string _source;
        private string _withIcons;
        private string _rendered;
        private string _naturalText;
        private TextGenerationSettings _settings;
        private Vector2 _size;
        private float _pixels;
        private int _revision;
        private bool _needsLayout;
        // 自适应悬浮框按原文请求宽度，按排版后的正文请求高度。
        // 否则上帧插入的换行会缩窄父框，反过来再改写下一帧的正文。
        public float preferredWidth => _naturalText != null && _label != null && _label.text == _rendered
            ? _label.cachedTextGeneratorForLayout.GetPreferredWidth(_naturalText,
                _label.GetGenerationSettings(Vector2.zero)) / _label.pixelsPerUnit : -1f;
        public int layoutPriority => 0;
        public float minWidth => -1f;
        public float minHeight => -1f;
        public float preferredHeight => -1f;
        public float flexibleWidth => -1f;
        public float flexibleHeight => -1f;
        public void CalculateLayoutInputHorizontal() { }
        public void CalculateLayoutInputVertical() { }


        private static bool TryBuff(Match match, out int id) =>
            int.TryParse(match.Groups["id"].Value, out id) && id > 0;


        internal void Set(Text label, bool styled, bool quantities)
        {
            if (_label == null)
            {
                _label = label;
                _alignment = label.alignment;
                _wrap = label.verticalOverflow;
                _richText = label.supportRichText;
            }

            _label.alignment = styled ? TextAnchor.UpperLeft : _alignment;
            _label.verticalOverflow = styled ? VerticalWrapMode.Overflow : _wrap;
            _label.supportRichText = styled || _richText;
            enabled = styled || quantities;
        }

        private void LateUpdate()
        {
            if (_label == null || !_label.isActiveAndEnabled) return;

            string text = _label.text;
            if (text != _source && text != _rendered)
            {
                // 同一个 Text 会被原版菜单池复用。原文换掉时清理上次的图标。
                if (string.IsNullOrEmpty(text) || !StyledWord.IsMatch(text))
                {
                    Set(_label, false, false);
                    return;
                }
                _source = text;
                _withIcons = _rendered = Plain(text);
                _label.text = _rendered;
                _needsLayout = true;
                _run.Clear();
                HideFrom(0);
                if (!string.IsNullOrEmpty(text) && StyledWord.IsMatch(text) &&
                    _label.font != null && _label.font.HasCharacter('M'))
                    _ = SetIcons(text, ++_revision);
                else ++_revision;
            }

            _size = _label.rectTransform.rect.size;
            _pixels = _label.pixelsPerUnit;
            TextGenerationSettings settings = _label.GetGenerationSettings(_size);
            if (_needsLayout || !_settings.Equals(settings) || text != _rendered)
            {
                _needsLayout = false;
                _settings = settings;
                RenderRules();
                LayoutIcons();
            }
        }

        private void RenderRules()
        {
            if (_withIcons == null) return;
            string display = StatusText.IsEnglish ? BusRuleWrapping.MarkEnglish(_withIcons) : _withIcons;
            _naturalText = null;
            if (BusRuleWrapping.IsMarked(display))
            {
                _naturalText = BusRuleWrapping.Unmark(display);
                var settings = _settings;
                if (settings.font == null || _size.x <= 0 || settings.horizontalOverflow != HorizontalWrapMode.Wrap)
                    display = _naturalText;
                else
                {
                    // 按宽度预留整组数字。上帧排出的高度不参与本次断行选择。
                    if (settings.resizeTextForBestFit)
                    {
                        settings.fontSize = settings.resizeTextMaxSize;
                        settings.resizeTextForBestFit = false;
                    }
                    settings.verticalOverflow = VerticalWrapMode.Overflow;
                    display = BusRuleWrapping.Wrap(display, probe =>
                        _generator.Populate(probe, settings) ? _generator.lineCount : 0);
                }
            }
            _rendered = display;
            if (_label.text == display) return;
            _label.text = display;
            LayoutRebuilder.MarkLayoutForRebuild(_label.rectTransform);
        }

        private async Task SetIcons(string text, int revision)
        {
            try
            {
                MatchCollection matches = StyledWord.Matches(text);
                foreach (Match match in matches)
                {
                    if (!TryBuff(match, out int id)) continue;
                    if (!Icons.TryGetValue(id, out Task<Sprite> load))
                        Icons.Add(id, load = LoadIcon(id));
                    try { if (await load == null) Icons.Remove(id); }
                    catch (Exception error) { Icons.Remove(id); BusPlugin.LogError(error.Message); }
                }
                if (this == null || _label == null || revision != _revision ||
                    !isActiveAndEnabled || (_label.text != _source && _label.text != _rendered)) return;

                _run.Clear();
                _withIcons = StyledWord.Replace(Owned(text), match =>
                {
                    if (match.Groups["stage"].Success)
                    {
                        var coin = BusWarningArt.GetSprite("stage_" + match.Groups["stage"].Value);
                        if (coin == null) return "【" + match.Groups["stage"].Value + "】";
                        _run.Add(coin);
                        int size = Mathf.Max(1, Mathf.RoundToInt(_label.fontSize * 1.35f));
                        return "<size=" + size + ">" + Slot + "</size>";
                    }
                    if (!TryBuff(match, out int id)) return "";
                    Sprite sprite = Icons.TryGetValue(id, out var task) && task.Status == TaskStatus.RanToCompletion ? task.Result : null;
                    if (sprite == null) return "";
                    _run.Add(sprite);
                    return Slot;
                });
                _needsLayout = true;
            }
            catch (Exception error) { BusPlugin.LogError(error.ToString()); }
        }

        private static async Task<Sprite> LoadIcon(int id)
        {
            if (!Singleton<ResManager>.HasInstance) return null;
            var reference = Singleton<ResManager>.Instance.BuffFactory.Find(id)?.IconPathReference;
            if (reference == null) return null;
            Sprite loaded = null;
            await reference.GetResLoad((Sprite icon) => loaded = icon);
            return loaded;
        }

        private void LayoutIcons()
        {
            int index = 0;
            Vector2 pivot = _label.rectTransform.pivot;
            if (_run.Count > 0 && _size.x > 1 && _size.y > 1 && _pixels > 0.001f &&
                _generator.Populate(_label.text, _label.GetGenerationSettings(_size)))
            {
                IList<UIVertex> verts = _generator.verts;
                Color32 multiplied = (Color)SlotColor * _label.color;
                for (int i = 0; i + 3 < verts.Count && index < _run.Count; i += 4)
                {
                    UIVertex a = verts[i], c = verts[i + 2];
                    if (a.color.a > 1 || !(Similar(a.color, SlotColor) || Similar(a.color, multiplied))) continue;
                    Vector2 min = Vector2.Min(a.position, c.position) / _pixels;
                    Vector2 max = Vector2.Max(a.position, c.position) / _pixels;
                    if (max.x - min.x < 1f || max.y - min.y < 1f) continue;
                    Image image = GetImage(index);
                    bool stage = _run[index].name.StartsWith("stage_", StringComparison.Ordinal);
                    float edge = Mathf.Min(max.x - min.x, _label.fontSize * (stage ? 1.25f : 0.9f));
                    // 同一份正文会在滚动视口和普通悬浮框间切换。字形坐标相对于当前正文轴心。
                    image.rectTransform.anchorMin = image.rectTransform.anchorMax = pivot;
                    image.rectTransform.anchoredPosition = (min + max) * 0.5f;
                    image.rectTransform.sizeDelta = new Vector2(edge, edge);
                    image.sprite = _run[index++];
                    image.enabled = true;
                }
            }
            if (index != _run.Count && _size.x > 1 && _size.y > 1)
            {
                // 某些字体或旧渲染器不产生透明字槽的顶点。还原正文，避免空位。
                _run.Clear();
                _withIcons = Plain(_source);
                RenderRules();
                index = 0;
            }
            HideFrom(index);
        }

        private static bool Similar(Color32 a, Color32 b) =>
            Mathf.Abs(a.r - b.r) < 3 && Mathf.Abs(a.g - b.g) < 3 && Mathf.Abs(a.b - b.b) < 3;

        private Image GetImage(int index)
        {
            if (index < _images.Count) return _images[index];
            var child = new GameObject("BusInlineBuff", typeof(RectTransform), typeof(Image));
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
            if (_label != null && _source != null && _label.text == _rendered && _rendered != _source)
                _label.text = _source;
            _source = _withIcons = _rendered = _naturalText = null;
            _run.Clear();
            HideFrom(0);
        }

        private void OnRectTransformDimensionsChange() => _needsLayout = true;

        private void OnEnable() => _needsLayout = true;
    }
}
