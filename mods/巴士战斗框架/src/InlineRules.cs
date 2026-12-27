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
#if DEP_CURRENT
        // #88 的预览和选目标都先写 EffectDesc，再把 Description 当作棕色斜体附注。
        // 巴士技能把整套带颜色和图标的规则放在 Description。只在没有前文时还原原始本地化键。
        [HarmonyPatch(typeof(UIBattlePanel), "_ShowSelectSkillInfo")]
        private static class SkillDescription
        {
            private const string Opening = "\n<i><color=#876034>";
            private const string Closing = "</color></i>";

            private static void Prefix(UIBattlePanel __instance, ref LocalizationKeyData __1, BattleSkillData __3)
            {
                string preview = __1?.InputText;
                if (__3 == null || preview == null || !preview.StartsWith(Opening, StringComparison.Ordinal) ||
                    !preview.EndsWith(Closing, StringComparison.Ordinal)) return;
                var rules = __3.NormalDescKey;
                if (rules == null || string.IsNullOrEmpty(rules.InputText) ||
                    !string.IsNullOrEmpty(__3.EffectDesc?.InputText)) return;
                bool inline = preview.Contains("[[buff:") || preview.Contains("[[stage:");
                bool styled = preview.IndexOf("<color=#", Opening.Length, StringComparison.Ordinal) >= 0 &&
                    (BusRuleWrapping.IsMarked(preview) || rules.TarKey?.StartsWith("valenna.", StringComparison.Ordinal) == true ||
                     rules.TarKey?.StartsWith("rien.", StringComparison.Ordinal) == true);
                if (!inline && !styled) return;

                // 只替换面板这次收到的临时参数。保留原表、当前语言和描述参数。
                __1 = rules;
                Text label = __instance.Text_SelectSkillInfo;
                if (label == null) return;
                // 从带 [[buff:]] 的技能切到其他规则时，先释放旧图标排版，避免帧末还原旧富文本开关。
                var previous = inline ? null : label.GetComponent<BusInlineRules>();
                if (previous != null && previous.enabled) previous.Set(label, false, false);
                label.supportRichText = true;
            }
        }
#endif
        [HarmonyPatch(typeof(GameHelper), nameof(GameHelper.SetLocalization),
            new[] { typeof(Text), typeof(LocalizationKeyData), typeof(object[]) })]
        private static class LocalizedRule
        {
            [HarmonyPriority(Priority.Last)]
            private static void Postfix(Text __0) => BusApi.Decorate(__0);
        }

        [HarmonyPatch(typeof(UIDetailedTipPanel), nameof(UIDetailedTipPanel.Open),
#if DEP_CURRENT
            new[] { typeof(LocalizationKeyData), typeof(Vector3), typeof(Vector3), typeof(LocalizationKeyData), typeof(ETipAlignmentType), typeof(bool), typeof(bool), typeof(System.Func<bool>) })]
#else
            new[] { typeof(LocalizationKeyData), typeof(Vector3), typeof(Vector3), typeof(LocalizationKeyData), typeof(ETipAlignmentType) })]
#endif
        private static class OffsetTooltip
        {
#if DEP_CURRENT
            [HarmonyPriority(Priority.Last)]
            private static void Postfix(UIDetailedTipPanel __instance, LocalizationKeyData __0,
                Task __result, List<Transform> ____itemDescElements) =>
                ObserveTip(__instance, __0, __result, ____itemDescElements);
#else
            private static void Postfix(UIDetailedTipPanel __instance) => BusApi.Decorate(__instance.Text_NameContent);
#endif
        }
        [HarmonyPatch(typeof(UIDetailedTipPanel), nameof(UIDetailedTipPanel.Open),
#if DEP_CURRENT
            new[] { typeof(LocalizationKeyData), typeof(Vector3), typeof(LocalizationKeyData), typeof(ETipAlignmentType), typeof(GameObject) })]
#else
            new[] { typeof(LocalizationKeyData), typeof(Vector3), typeof(LocalizationKeyData), typeof(ETipAlignmentType) })]
#endif
        private static class Tooltip
        {
#if DEP_CURRENT
            [HarmonyPriority(Priority.Last)]
            private static void Postfix(UIDetailedTipPanel __instance, LocalizationKeyData __0, Task __result) =>
                ObserveTip(__instance, __0, __result, null);
#else
            private static void Postfix(UIDetailedTipPanel __instance) => BusApi.Decorate(__instance.Text_NameContent);
#endif
        }
#if DEP_CURRENT
        // #88 的 HUD 在异步 Open 末尾直接写入正文，背包另用动态行。旧请求不能覆盖新提示。
        private static int tipVersion;
        private static async void ObserveTip(UIDetailedTipPanel panel, LocalizationKeyData description,
            Task binding, List<Transform> rows)
        {
            int version=++tipVersion;
            if(binding==null)return;
            try { await binding; } catch { return; }
            if(version!=tipVersion || panel==null || !panel.IsOpen)return;
            try
            {
                bool buff=description is LocalizationBuffKeyData;
                if(rows==null)BusInlineRules.StyleTip(panel.Text_NameContent,buff);
                else foreach(var row in rows)
                    if(row!=null && row.gameObject.activeInHierarchy)BusInlineRules.StyleTip(row.GetComponent<Text>(),buff);
            }
            catch(Exception error){BusPlugin.LogError("状态说明排版失败 "+error);}
        }
#endif
        [HarmonyPatch(typeof(UISpecialityInfoElement), nameof(UISpecialityInfoElement.SetElement),
            new[] { typeof(MOD_Dynamic_Trait), typeof(bool), typeof(ScrollRect) })]
        private static class TraitScope
        {

#if DEP_CURRENT
            private static void Postfix(UISpecialityInfoElement __instance, MOD_Dynamic_Trait __0, ref Task __result) =>
                __result = AfterBinding(__result, __instance, __0);

            private static async Task AfterBinding(Task binding, UISpecialityInfoElement row, MOD_Dynamic_Trait trait)
            {
                await binding;
                if (row != null && ReferenceEquals(row.Data, trait))
                {
                    Apply(row, trait);
                    BetterTraitPage.BindDetail(row, trait);
                }
            }

            private static void Apply(UISpecialityInfoElement __instance, MOD_Dynamic_Trait __0)
#else
            private static void Postfix(UISpecialityInfoElement __instance, MOD_Dynamic_Trait __0)
#endif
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

#if DEP_CURRENT
        // 正式版经历项重写了 Awake，仅绑定 Button_Select 和 HBox 中的名称。
        // 基础特质仍使用 Trans_UnSelected 下的底图。
        [HarmonyPatch(typeof(UICharacterBaseTraitElement), nameof(UICharacterBaseTraitElement.FreshData))]
        private static class PageTraitRowWarning
        {
            private static void Postfix(UICharacterBaseTraitElement __instance, MOD_Dynamic_Trait __0) =>
                SetPageTraitWarning(__instance, __0?.Config?.Id ?? 0);
        }

        [HarmonyPatch(typeof(UICharacterBaseTraitElement), nameof(UICharacterBaseTraitElement.Reset))]
        private static class ClearPageTraitRowWarning
        {
            private static void Postfix(UICharacterBaseTraitElement __instance) => SetPageTraitWarning(__instance, 0);
        }

        private static void SetPageTraitWarning(UICharacterBaseTraitElement row, int traitId)
        {
            bool experience = row is UIExperienceTraitElement;
            var background = experience
                ? (row.Button_Select != null ? row.Button_Select.transform : row.transform) as RectTransform
                : row.ImageSwitch_UnSelect?.RectTrans;
            BusSkillFrame.SetTraitWarning(background, traitId, BusWarningStyle.TraitRow);
            // 对象池也可能直接重绑普通特质，须解除上一行给两侧警示留出的宽度。
            if (background != null && BusApi.TraitLevel(traitId) > 0)
                BusTraitTitle.Fit(row.Text_UnSelectedName, background, experience);
            else
                BusTraitTitle.Restore(row.Text_UnSelectedName);
        }
#endif
    }
    internal sealed class BusInlineRules : MonoBehaviour, ILayoutElement
    {
        // Unity 的旧版 Text 没有 sprite 标签。透明 ASCII 字槽只在对应图标已加载后插入。
        private const string Slot = "<color=#49EC8E01>M</color>\u2060";
        private static readonly BusRuleWrapping Wrapping = new BusRuleWrapping(Slot);
        private static readonly Color32 SlotColor = new Color32(73, 236, 142, 1);
        // 老版作者插件会把特定六位色的中文词再次当成图标。只在本组件渲染时明确写出不透明度。
        // 已有八位色承载的可点击词条编码必须原样保留。
        private static readonly Regex Rgb = new Regex(@"<color=#([0-9A-Fa-f]{6})>", RegexOptions.Compiled);
        private static string Owned(string source) => Rgb.Replace(source, "<color=#${1}FF>");
        private static string Plain(string source) => StyledWord.Replace(Owned(source), "");
        private static readonly Regex StyledWord = new Regex(
            @"\[\[(?:buff:(?<id>[0-9]{1,10})|stage:(?<stage>I|II|III|IV|V|IX))\]\]", RegexOptions.Compiled);

        // 来源显示 v1.6.4 可用 F3 追加 ID。标题也可能被原版断行，只接受完整的尾注和固定样式的 ID 行。
        private static readonly Regex SourceLine = new Regex(
            @"(?:\r?\n){1,2}<b></b><color=#[0-9a-fA-F]{6}(?:[0-9a-fA-F]{2})?><i>[^<>]+</i></color>" +
            @"(?:\r?\n<color=#9A9486><i>ID: [^<>\r\n]+</i></color>)?\z",
            RegexOptions.Compiled);

        private readonly struct RuleText
        {
            internal readonly string Body, Footer, Full;

            internal RuleText(string text)
            {
                Full = Body = text;
                Footer = "";
                if (string.IsNullOrEmpty(text) || !text.EndsWith("</i></color>", StringComparison.Ordinal)) return;
                var match = SourceLine.Match(text);
                if (!match.Success) return;
                Body = text.Substring(0, match.Index);
                Footer = match.Value;
            }

            internal RuleText(string body, string footer)
            {
                Body = body;
                Footer = footer;
                Full = body + footer;
            }
        }

        // UITextSymbolWrap 在布局完成后会为标点再插入换行。以框架排出的正文为基准，
        // 宽度改变时允许原版移动这些软换行，但不允许删原有段落、换字、换标签或换图标。
        private static bool MatchesLayout(string body, string layout)
        {
            if (body == layout) return true;
            if (string.IsNullOrEmpty(layout) || body == null || body.Length <= layout.Length) return false;
            int i = 0;
            foreach (char c in body)
            {
                if (i < layout.Length && c == layout[i]) i++;
                else if (c != '\n') return false;
            }
            return i == layout.Length;
        }

        private bool ReadCurrent(string text, out RuleText current)
        {
            current = text == _rendered.Full ? _rendered : new RuleText(text);
            return _source != null && (current.Body == _source || current.Body == _rendered.Body ||
                MatchesLayout(current.Body, _layoutBody));
        }
#if DEP_CURRENT
        internal static void StyleTip(Text label,bool buff)
        {
            if(label==null||string.IsNullOrEmpty(label.text))return;
            var text=label.text;
            // 专属排版先使用数量分组标记断行。未被专属排版接管的原生文本也不能留下这两个控制符。
            if(BusRuleWrapping.IsMarked(text) && !StyledWord.IsMatch(text))
                label.text=text=BusRuleWrapping.Unmark(text);
            if(buff && (text.Contains("<color=") || text.Contains("<i>") || text.Contains("<b>")))
            {
                // 先撤掉上一条状态的行内图标，否则它会在帧末还原旧富文本开关。
                var old=label.GetComponent<BusInlineRules>();
                if(old!=null && old.enabled && !old.ReadCurrent(text, out _) && !StyledWord.IsMatch(text))
                    old.Set(label,false,false);
                label.supportRichText=true;
            }
            Attach(label);
        }
#endif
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
        private string _layoutBody;
        private RuleText _rendered;
        private string _naturalText;
        private TextGenerationSettings _settings;
        private Vector2 _size;
        private float _pixels;
        private int _revision;
        private bool _needsLayout;
        // 自适应悬浮框按原文请求宽度，按排版后的正文请求高度。
        // 否则上帧插入的换行会缩窄父框，反过来再改写下一帧的正文。
        public float preferredWidth => _naturalText != null && _label != null && _label.text == _rendered.Full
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

            if (!ReadCurrent(_label.text, out var current))
            {
                // 同一个 Text 会被原版菜单池复用。原文换掉时清理上次的图标。
                if (string.IsNullOrEmpty(current.Body) || !StyledWord.IsMatch(current.Body))
                {
                    Set(_label, false, false);
                    return;
                }
                _source = current.Body;
                _layoutBody = _withIcons = Plain(_source);
                _rendered = new RuleText(_withIcons, current.Footer);
                _label.text = _rendered.Full;
                _needsLayout = true;
                _run.Clear();
                HideFrom(0);
                ++_revision;
                if (_label.font != null && _label.font.HasCharacter('M'))
                    _ = SetIcons(_source, _revision);
            }

            _size = _label.rectTransform.rect.size;
            _pixels = _label.pixelsPerUnit;
            TextGenerationSettings settings = _label.GetGenerationSettings(_size);
            if (_needsLayout || !_settings.Equals(settings) || current.Full != _rendered.Full)
            {
                _needsLayout = false;
                _settings = settings;
                RenderRules(current.Footer, current.Body);
                LayoutIcons();
            }
        }

        private void RenderRules(string footer, string currentBody = null)
        {
            if (_withIcons == null) return;
            string display = StatusText.IsEnglish ? Wrapping.MarkEnglish(_withIcons) : _withIcons;
            _naturalText = null;
            if (BusRuleWrapping.IsMarked(display))
            {
                string natural = BusRuleWrapping.Unmark(display);
                _naturalText = natural + footer;
                var settings = _settings;
                if (settings.font == null || _size.x <= 0 || settings.horizontalOverflow != HorizontalWrapMode.Wrap)
                    display = natural;
                else
                {
                    // 按宽度预留整组数字。上帧排出的高度不参与本次断行选择。
                    if (settings.resizeTextForBestFit)
                    {
                        settings.fontSize = settings.resizeTextMaxSize;
                        settings.resizeTextForBestFit = false;
                    }
                    settings.verticalOverflow = VerticalWrapMode.Overflow;
                    display = Wrapping.Wrap(display, probe =>
                        _generator.Populate(probe, settings) ? _generator.lineCount : 0);
                }
            }
            // 沿用原版的实际字形坐标，避免每帧互相覆盖。异步载图后字槽发生变化，必须改用新正文。
            _layoutBody = display;
            _rendered = new RuleText(MatchesLayout(currentBody, display) ? currentBody : display, footer);
            if (_label.text == _rendered.Full) return;
            _label.text = _rendered.Full;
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
                    // 加载期间会重入同一条状态说明，先登记任务，让所有标签共用它。
                    if (!Icons.TryGetValue(id, out Task<Sprite> load))
                    {
                        var ready = new TaskCompletionSource<Sprite>();
                        Icons.Add(id, load = ready.Task);
                        Sprite icon = null;
                        try { icon = await LoadIcon(id); }
                        catch (Exception error) { BusPlugin.LogError(error.Message); }
                        if (icon == null) Icons.Remove(id);
                        ready.TrySetResult(icon);
                    }
                    await load;
                    if (this == null || revision != _revision) return;
                }
                if (this == null || _label == null || revision != _revision ||
                    !isActiveAndEnabled || !ReadCurrent(_label.text, out _)) return;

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
                RenderRules(_rendered.Footer);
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
            if (_label != null && ReadCurrent(_label.text, out var current) && current.Body != _source)
                _label.text = _source + current.Footer;
            _source = _withIcons = _layoutBody = _naturalText = null;
            _rendered = default;
            _run.Clear();
            HideFrom(0);
        }

        private void OnRectTransformDimensionsChange() => _needsLayout = true;

        private void OnEnable() => _needsLayout = true;
    }
}
