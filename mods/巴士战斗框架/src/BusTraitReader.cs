using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using Game;
using HarmonyLib;
using MOD;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace BusCombat
{
    // 固定页不依附原生 Trans_TraitInfoElement。鼠标离开列表时游戏仍可照常关闭悬浮预览。
    internal sealed class BusTraitReader : MonoBehaviour
    {
        static readonly Color Ink = new Color32(14, 13, 14, 255);
        static readonly Color Panel = new Color32(29, 23, 22, 255);
        static readonly Color Gold = new Color32(222, 185, 107, 255);
        static readonly Color Edge = new Color32(124, 94, 47, 255);
        static BusTraitReader current;
        UICharacterTraitInfoPanel owner;
        Font font;
        Page main, side;
        Text sideTitle;
        Button back;
        int detail;
        readonly List<(int id, string text, float offset)> history = new();
        Terms terms;

        internal static void Open(UICharacterTraitInfoPanel panel, MOD_Dynamic_Trait trait)
        {
            if (current != null) current.Dismiss();
            var obj = new GameObject("BusTraitReader", typeof(RectTransform), typeof(Canvas),
                typeof(CanvasScaler), typeof(GraphicRaycaster));
            current = obj.AddComponent<BusTraitReader>();
            try
            {
                current.Build(panel, trait);
                panel.CloseTriatInfo();
            }
            catch (Exception ex)
            {
                current.Dismiss();
                BusPlugin.LogError("特质固定页 " + ex);
            }
        }

        internal static bool Back(UICharacterTraitInfoPanel panel)
        {
            if (current == null || current.owner != panel) return false;
            if (current.history.Count > 0) current.Return();
            else current.Dismiss();
            return true;
        }

        internal static void Close(UICharacterTraitInfoPanel panel)
        {
            if (current != null && current.owner == panel) current.Dismiss();
        }

        void Dismiss()
        {
            if (current == this) current = null;
            gameObject.SetActive(false);
            Destroy(gameObject);
        }

        void Build(UICharacterTraitInfoPanel panel, MOD_Dynamic_Trait trait)
        {
            owner = panel;
            font = panel.Text_Desc.font;
            var canvas = GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 32760;
            var scaler = GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1024, 560);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;

            var shade = Box(transform, "Backdrop", 0, 0, 0, 0, new Color32(0, 0, 0, 159));
            shade.anchorMax = Vector2.one;
            shade.anchorMin = Vector2.zero;
            var outside = shade.gameObject.AddComponent<Button>();
            outside.transition = Selectable.Transition.None;
            outside.onClick.AddListener(Dismiss);

            var window = Box(transform, "Frame", 0, 0, 948, 496, Gold);
            window.pivot = window.anchorMin = window.anchorMax = new Vector2(.5f, .5f);
            window.anchoredPosition = Vector2.zero;
            Box(window, "Page", 2, 2, 944, 492, Ink);
            Box(window, "Heading", 7, 7, 934, 48, Panel);
            Box(window, "Rule", 548, 7, 1, 482, Edge);

            var badge = panel.Text_Name.transform.Find("BusTraitDanger")?.GetComponent<Image>();
            bool warn = badge != null && badge.enabled && badge.sprite != null;
            if (warn)
            {
                var icon = Box(window, "Danger", 23, 18, 26, 26, Color.white).GetComponent<Image>();
                icon.sprite = badge.sprite;
                icon.preserveAspect = true;
                icon.raycastTarget = false;
            }
            Label(window, "Trait", warn ? 65 : 24, 10, warn ? 460 : 500, 42, 23, trait.Name, TextAnchor.MiddleLeft);
            sideTitle = Label(window, "Focus", 568, 10, 196, 42, 20, "", TextAnchor.MiddleLeft);
            back = Control(window, StatusText.IsEnglish ? "Back" : "返回", 770, 15, 68, Return);
            Control(window, StatusText.IsEnglish ? "Close" : "关闭", 854, 15, 72, Dismiss);
            var settings = BusApi.Reader(trait.Config.Id);
            terms = new Terms(settings, trait.Config.BuffsLink);
            main = new Page(this, window, 23, 507);
            side = new Page(this, window, 568, 355);

            var blocks = new List<string>();
            // 右栏沿用数据表中的通用状态。仅点击展开的词条只在选中时单独展开。
            if (trait.Config.BuffsLink != null)
            {
                var seen = new HashSet<int>();
                foreach (int id in trait.Config.BuffsLink)
                {
                    if (!seen.Add(id) || settings.ClickOnly.Contains(id)) continue;
                    string block = Explain(id);
                    if (block != null) blocks.Add(block);
                }
            }
            var card = panel.Trans_TraitInfoElement?.GetComponent<UISpecialityInfoElement>();
            if (card?.Data?.Config?.Id == trait.Config.Id && card.TitleElements.Count > 0 &&
                card.DesElements.Count > 0 && card.TitleElements.Count > (trait.Config.BuffsLink?.Count ?? 0))
                blocks.Add("<color=#EBCB91>" + card.TitleElements[0].Text_Title.text +
                    "</color>\n" + card.DesElements[0].Text_Des.text);

            string related = blocks.Count == 0 ? (StatusText.IsEnglish ? "Click an underlined term to read its details." : "<color=#A5B3C1>点击正文中带下划线的词条查看详情。</color>")
                : string.Join("\n\n", blocks);
            main.Set(trait.Config.Localization_Des?.GetValue() ?? "");
            ShowSide(0, related, 0);
        }

        static string Explain(int id)
        {
            var entry = Singleton<ResManager>.Instance.BuffFactory.Find(id);
            if (entry == null) return null;
            return "[[buff:" + id + "]]<color=#EBCB91>" + entry.Name.GetValue() + "</color>\n" + entry.Des.GetValue();
        }

        // 不改变左栏阅读进度。右栏记录滚动位置，循环链接回到已有层级，不再叠加重复页面。
        void ShowSide(int id, string content, float offset)
        {
            detail = id;
            sideTitle.text = StatusText.IsEnglish ? (id == 0 ? "Related" : "Details") : (id == 0 ? "关联说明" : "词条详情");
            back.gameObject.SetActive(id != 0);
            side.Set(content, id, offset);
        }

        void Return()
        {
            if (history.Count == 0) return;
            var last = history[history.Count - 1];
            history.RemoveAt(history.Count - 1);
            ShowSide(last.id, last.text, last.offset);
        }

        void Inspect(int id)
        {
            if (id == detail) return;
            var content = Explain(id);
            if (content == null) return;
            int existing = history.FindIndex(s => s.id == id);
            if (existing >= 0)
            {
                history.RemoveRange(existing + 1, history.Count - existing - 1);
                Return();
                return;
            }
            history.Add((detail, side.Source, side.Offset));
            ShowSide(id, content, 0);
        }

        void LateUpdate()
        {
            if (owner == null || !owner.IsOpen || !owner.isActiveAndEnabled ||
                owner.Anim_Content == null || !owner.Anim_Content.gameObject.activeInHierarchy)
            {
                Dismiss();
                return;
            }
            main.Refresh();
            side.Refresh();
        }

        static RectTransform Slot(Transform parent, string name, float x, float y, float width, float height)
        {
            var rect = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.up;
            rect.sizeDelta = new Vector2(width, height);
            rect.anchoredPosition = new Vector2(x, -y);
            return rect;
        }

        static RectTransform Box(Transform parent, string name, float x, float y, float w, float h, Color color)
        {
            var rect = Slot(parent, name, x, y, w, h);
            rect.gameObject.AddComponent<Image>().color = color;
            return rect;
        }

        Text Label(Transform parent, string name, float x, float y, float w, float h, int size, string text, TextAnchor anchor)
        {
            Text label = Slot(parent, name, x, y, w, h).gameObject.AddComponent<Text>();
            label.font = font;
            label.fontSize = size;
            label.alignment = anchor;
            label.color = Color.white;
            label.supportRichText = true;
            label.raycastTarget = false;
            label.text = text;
            return label;
        }

        Button Control(Transform parent, string text, float x, float y, float width, UnityEngine.Events.UnityAction action)
        {
            var rect = Box(parent, text, x, y, width, 32, new Color32(71, 53, 32, 255));
            var button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = rect.GetComponent<Image>();
            button.onClick.AddListener(action);
            Label(rect, "Label", 0, 0, width, 32, 16, text, TextAnchor.MiddleCenter).color = Gold;
            return button;
        }

        // 部分公共状态的描述只有本地化后的纯文本。按当前表名补齐这些引用，
        // 跳过已有图标、格式标签和风味文本。单字「望」「业」只接受显式标记，避免误判。
        sealed class Terms
        {
            readonly Dictionary<string, int> names = new();
            readonly Regex words;

            internal Terms(TraitPage settings, IEnumerable<int> linked)
            {
                void Add(int id)
                {
                    var name = Singleton<ResManager>.Instance.BuffFactory.Find(id)?.Name?.GetValue();
                    if (!string.IsNullOrWhiteSpace(name) && name.Length > 1 && !name.Contains("<")) names[name] = id;
                }
                foreach (int id in new[] { 103, 104, 128 }) Add(id);
                for (int id = BattleStatus.TremorId; id <= BattleStatus.LastId; id++) Add(id);
                if (linked != null) foreach (int id in linked) Add(id);
                foreach (int id in settings.Terms) Add(id);
                foreach (int id in settings.ClickOnly) Add(id);
                if (names.Count == 0) return;
                var keys = new List<string>(names.Keys);
                keys.Sort((a, b) => b.Length.CompareTo(a.Length));
                string pattern = string.Join("|", keys.ConvertAll(Regex.Escape));
                words = new Regex(@"<i>[\s\S]*?</i>|\[\[buff:\d+\]\]<color=#[0-9a-fA-F]{6,8}>[^<]*</color>|" +
                    @"(?<icon>\[\[buff:\d+\]\])?(?<color><color=#[0-9a-fA-F]{6}>)?(?<word>" + pattern +
                    @")(?(color)</color>)|<[^>]+>");
            }

            internal string AddLinks(string text, int current) => words == null ? text : words.Replace(text, m =>
            {
                if (!m.Groups["word"].Success) return m.Value;
                string word = m.Groups["word"].Value;
                int id = names[word];
                if (id == current) return m.Value;
                string icon = m.Groups["icon"].Success ? m.Groups["icon"].Value : "[[buff:" + id + "]]";
                string color = m.Groups["color"].Success ? m.Groups["color"].Value : "<color=#EBCB91>";
                return icon + color + word + "</color>";
            });
        }

        sealed class Page
        {
            const float Top = 68, Height = 365, Overlap = 30;
            readonly Text body, page;
            readonly BusTraitLinks links;
            readonly Terms terms;
            internal string Source { get; private set; }
            internal float Offset => body.rectTransform.anchoredPosition.y;
            readonly ScrollRect scroll;
            readonly RectTransform thumb;
            readonly Button previous, next;
            string last;
            int position, count;

            internal Page(BusTraitReader host, Transform parent, float x, float width)
            {
                // 裁切区是独立的 ScrollRect，文本中的点击由子元素处理，拖动仍交给父滚动区。
                var clip = Box(parent, "Scroll", x, Top, width, Height, Ink);
                clip.gameObject.AddComponent<RectMask2D>();
                body = host.Label(clip, "Rules", 0, 0, width - 13, Height, 18, "", TextAnchor.UpperLeft);
                body.verticalOverflow = VerticalWrapMode.Overflow;
                body.horizontalOverflow = HorizontalWrapMode.Wrap;
                body.lineSpacing = 1.18f;
                body.raycastTarget = true;
                terms = host.terms;
                links = body.gameObject.AddComponent<BusTraitLinks>();
                links.Select = host.Inspect;
                scroll = clip.gameObject.AddComponent<ScrollRect>();
                scroll.content = body.rectTransform;
                scroll.viewport = clip;
                scroll.vertical = true;
                scroll.horizontal = false;
                scroll.movementType = ScrollRect.MovementType.Clamped;
                scroll.scrollSensitivity = 36;
                thumb = Box(parent, "Thumb", x + width - 4, Top, 3, Height, Edge);
                thumb.GetComponent<Image>().raycastTarget = false;
                Box(parent, "Rule", x, 441, width, 1, Edge);
                previous = host.Control(parent, "上一页", x, 452, 79, () => Move(-1));
                next = host.Control(parent, "下一页", x + width - 79, 452, 79, () => Move(1));
                page = host.Label(parent, "Position", x + 80, 452, width - 160, 32, 15, "", TextAnchor.MiddleCenter);
                page.color = Gold;
            }

            internal void Set(string text, int current = 0, float offset = 0)
            {
                scroll.StopMovement();
                Source = (text ?? "").Trim();
                body.rectTransform.anchoredPosition = new Vector2(0, offset);
                body.text = links.Bind(terms.AddLinks(Source, current), current);
                body.SetVerticesDirty();
                BusApi.Decorate(body);
                last = null;
                count = 0;
                Refresh();
            }

            void Move(int step)
            {
                scroll.StopMovement();
                Refresh();
                if (count < 2) return;
                // 将余量均摊到各次翻页，避免末页只挪一行，后退时也回到原来的落点。
                float extra = body.rectTransform.rect.height - Height;
                float stride = extra / (count - 1);
                float top = body.rectTransform.anchoredPosition.y;
                int target = step > 0 ? Mathf.FloorToInt((top + 1) / stride) + 1
                                      : Mathf.CeilToInt((top - 1) / stride) - 1;
                scroll.verticalNormalizedPosition = 1 - Mathf.Clamp01((float)target / (count - 1));
                Refresh();
            }

            internal void Refresh()
            {
                var rect = body.rectTransform;
                if (last != body.text)
                {
                    last = body.text;
                    rect.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, Mathf.Max(Height, body.preferredHeight + 5));
                    rect.anchoredPosition = new Vector2(0, Mathf.Clamp(rect.anchoredPosition.y, 0, rect.rect.height - Height));
                }
                float extra = rect.rect.height - Height;
                float top = Mathf.Clamp(rect.anchoredPosition.y, 0, extra);
                int total = extra <= 1 ? 1 : 1 + Mathf.CeilToInt(extra / (Height - Overlap));
                int here = total == 1 ? 1 : 1 + Mathf.RoundToInt(top / extra * (total - 1));
                if (total != count || here != position)
                {
                    count = total;
                    position = here;
                    page.text = total > 1 ? $"{here} / {total}" : "1 / 1";
                    previous.gameObject.SetActive(total > 1);
                    next.gameObject.SetActive(total > 1);
                    thumb.gameObject.SetActive(total > 1);
                }
                if (total > 1)
                {
                    previous.interactable = top > 1;
                    next.interactable = top < extra - 1;
                    float height = Mathf.Max(16, Height * Height / rect.rect.height);
                    thumb.sizeDelta = new Vector2(3, height);
                    thumb.anchoredPosition = new Vector2(thumb.anchoredPosition.x, -Top - top * (Height - height) / extra);
                }
            }
        }
    }
}
