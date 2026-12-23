using System;
using Game;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace BusCoop
{
    // 只给操作者显示自己的草稿。与原生确认键一起隐藏，不接管原生按钮监听器。
    internal sealed class SlotOverlay
    {
        readonly Action undo, finish;
        GameObject root;
        Button source, back, skip;
        Text progress;
        internal SlotOverlay(Action pop, Action end) { undo = pop; finish = end; }

        static RectTransform Rect(string name, Transform parent, float x, float y, float width, float height)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = parent.gameObject.layer;
            var r = (RectTransform)go.transform;
            r.SetParent(parent, false);
            r.anchorMin = r.anchorMax = new Vector2(.5f, 0);
            r.pivot = new Vector2(.5f, 0);
            r.sizeDelta = new Vector2(width, height);
            r.anchoredPosition = new Vector2(x, y);
            return r;
        }
        static Text Label(RectTransform r, Text sample, string caption)
        {
            var label = r.gameObject.AddComponent<Text>();
            label.font = sample.font;
            label.text = caption;
            label.alignment = TextAnchor.MiddleCenter;
            label.fontSize = 21;
            label.resizeTextForBestFit = true;
            label.resizeTextMinSize = 11;
            label.resizeTextMaxSize = 21;
            label.raycastTarget = false;
            label.supportRichText = false;
            label.color = new Color(1, .91f, .70f);
            return label;
        }
        static Button Control(Transform parent, Text sample, string title, float x, Action click)
        {
            var r = Rect("SlotControl", parent, x, 4, 186, 34);
            var bg = r.gameObject.AddComponent<Image>();
            bg.color = new Color(.37f, .24f, .12f, .98f);
            var b = r.gameObject.AddComponent<Button>();
            b.targetGraphic = bg;
            b.onClick.AddListener(() => click());
            Label(Rect("Label", r, 0, 0, 174, 34), sample, title);
            return b;
        }
        internal void Draw(UIBattlePanel panel, SlotView row, bool busy, string message)
        {
            if (panel.Button_NextPhase == null || !panel.Button_NextPhase.gameObject.activeInHierarchy ||
                panel.Text_NextPhase == null || panel.IsUsingItem ||
                panel.ShowType is not (UIBattlePanel.EShowType.TargetSelect or UIBattlePanel.EShowType.ActionShow
                    or UIBattlePanel.EShowType.ActionSelect)) { Hide(); return; }
            if (root == null || source != panel.Button_NextPhase)
            {
                Close();
                source = panel.Button_NextPhase;
                var parent = source.transform as RectTransform;
                var rect = Rect("BusCoopSlots", parent, 0, 8, 388, 100);
                rect.anchorMin = rect.anchorMax = new Vector2(.5f, 1);
                root = rect.gameObject;
                var bg = root.AddComponent<Image>();
                bg.color = new Color(.055f, .043f, .035f, .96f);
                bg.raycastTarget = false;
                progress = Label(Rect("SlotSummary", rect, 0, 40, 374, 58), panel.Text_NextPhase, "");
                back = Control(rect, panel.Text_NextPhase, "撤回上一槽", -95, undo);
                skip = Control(rect, panel.Text_NextPhase, "本槽结束选择", 95, finish);
            }
            root.SetActive(true);
            back.interactable = !busy && row.Used > 0;
            skip.interactable = !busy && row.Another && source.interactable && panel.ShowType == UIBattlePanel.EShowType.TargetSelect;
            string title = "行动 " + (row.Used + 1) + "/" + row.Total + (busy ? "  等待房主确认" : "  " + message);
            var data = CoreHelper.BattleHeroInfo?.Data;
            string summary = "";
            for (int i = 0; i < row.Used; i++)
            {
                int id = row.Id(i);
                string name = id > 0 ? data?.BattleSkills?.Find(s => s?.Id == id)?.Name :
                    data?.MagicSkills?.Find(s => s?.Id == -id)?.Name;
                summary += (i == 0 ? "" : "    ") + (i + 1) + " · " + (name ?? "已暂存");
            }
            progress.text = title + (summary.Length == 0 ? "" : "\n" + summary);
        }
        internal void Hide() { if (root != null) root.SetActive(false); }
        internal void Close()
        {
            if (root != null) { root.SetActive(false); Object.Destroy(root); }
            root = null;
        }
    }
}
