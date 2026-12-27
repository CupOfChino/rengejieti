#if DEP_CURRENT
using System;
using System.Reflection;
using BepInEx.Bootstrap;
using Game;
using HarmonyLib;
using MOD;
using UnityEngine;
using UnityEngine.UI;

namespace BusCombat
{
    public static partial class BusApi
    {
        /// <summary>给自绘的紧凑特质卡绑定警告。重绑时传新编号，回收时传 0 和同一组标题。</summary>
        public static void BindTraitCard(RectTransform card, int traitId, params Text[] titles)
        {
            if (card == null) return;
            BusSkillFrame.SetTraitWarning(card, traitId, BusWarningStyle.CompactTraitRow);
            if (titles == null) return;
            bool show = TraitLevel(traitId) > 0;
            foreach (var title in titles)
            {
                if (show) BusTraitTitle.Fit(title, card, compact: true);
                else BusTraitTitle.Restore(title);
            }
        }
    }

    // Better Trait Page 在 AllocateTraitElement 前缀中接管列表。Open 返回时卡片已经绑定，
    // 后续搜索、排序只改变父级和显隐。挂在卡片根节点，三个外观共用同一份警告。
    internal static class BetterTraitPage
    {
        const string TitleButton = "BusTraitReadMore";
        static bool reported;

        static void Report(Exception error)
        {
            if (reported) return;
            reported = true;
            BusPlugin.LogError("更好的特质页面适配 " + error);
        }

        static Transform Root(UICharacterTraitInfoPanel page)
        {
            if (page == null || !page.IsOpen || page.Anim_Content == null) return null;
            var root = page.Anim_Content.transform.Find("DepLegacyTraitRoot");
            return root != null && root.gameObject.activeSelf ? root : null;
        }

        // 仅按实际组件取公开字段。未订阅时不解析第三方程序集，不按显示名猜特质。
        sealed class Cards
        {
            readonly FieldInfo card, trait, rect, normal, selected, sleepy;
            internal Cards(Type handler)
            {
                card = handler.GetField("Card") ?? throw new MissingFieldException(handler.Name, "Card");
                Type type = card.FieldType;
                trait = type.GetField("Trait") ?? throw new MissingFieldException(type.Name, "Trait");
                rect = type.GetField("Rect");
                normal = type.GetField("UnselectedText");
                selected = type.GetField("SelectedText");
                sleepy = type.GetField("SleepyCrazyText");
            }

            internal void Bind(MonoBehaviour handler)
            {
                object view = card.GetValue(handler);
                if (view == null) return;
                var root = rect?.GetValue(view) as RectTransform ?? handler.transform.parent as RectTransform;
                // 闲置卡会清空 Trait，却保留上个 TraitId，不能直接使用旧编号。
                var data = trait.GetValue(view) as MOD_Dynamic_Trait;
                int id = data?.Config?.Id ?? data?.Id ?? 0;
                if (root == null || (BusApi.TraitLevel(id) == 0 && root.Find(BusSkillFrame.OverlayName) == null)) return;
                BusApi.BindTraitCard(root, id, normal?.GetValue(view) as Text,
                    selected?.GetValue(view) as Text, sleepy?.GetValue(view) as Text);
            }
        }

        [HarmonyPatch(typeof(UICharacterTraitInfoPanel), nameof(UICharacterTraitInfoPanel.Open))]
        static class BindList
        {
            static void Postfix(UICharacterTraitInfoPanel __instance)
            {
                try
                {
                    var root = Root(__instance);
                    if (root == null) return;
                    Cards fields = null;
                    Type handler = null;
                    foreach (var component in root.GetComponentsInChildren<MonoBehaviour>(true))
                    {
                        if (component == null) continue;
                        Type type = component.GetType();
                        if (handler == null && type.FullName == "LegacyTraitCardHandler")
                        {
                            handler = type;
                            fields = new Cards(type);
                        }
                        if (type != handler) continue;
                        try { fields.Bind(component); }
                        catch (Exception error) { Report(error); }
                    }
                }
                catch (Exception error) { Report(error); }
            }
        }

        // 里恩有独立的词条跳转和阅读历史。复用已启用插件的判断和入口，不复制编号表。
        static Action<UICharacterTraitInfoPanel, MOD_Dynamic_Trait> Reader(MOD_Dynamic_Trait trait)
        {
            if (BusApi.Reader(trait.Config.Id) != null) return BusTraitReader.Open;
            if (!Chainloader.PluginInfos.TryGetValue("ttrpg.rien.partner", out var plugin)) return null;
            var assembly = plugin.Instance.GetType().Assembly;
            const BindingFlags flags = BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public;
            var own = assembly.GetType("RienPartner.RienTraitHooks")?.GetMethod("Own", flags);
            if (!(own?.Invoke(null, new object[] { trait }) is true)) return null;
            var open = assembly.GetType("RienPartner.RienTraitReader")?.GetMethod("Open", flags);
            return open == null ? null : (Action<UICharacterTraitInfoPanel, MOD_Dynamic_Trait>)
                open.CreateDelegate(typeof(Action<UICharacterTraitInfoPanel, MOD_Dynamic_Trait>));
        }

        internal static void ResetDetail(UISpecialityInfoElement row)
        {
            if (row.Text_Name == null) return;
            var button = row.Text_Name.transform.Find(TitleButton);
            if (button != null) button.gameObject.SetActive(false);
            BusSkillFrame.SetTraitWarning(row.transform, 0, BusWarningStyle.TraitDetail, row.Text_Name);
        }

        // 悬停时三栏版禁用详情卡射线，左键固定后才允许点标题。右键和记忆点按钮留给原模组。
        internal static void BindDetail(UISpecialityInfoElement row, MOD_Dynamic_Trait trait)
        {
            if (trait?.Config == null || row.Text_Name == null) return;
            try
            {
                var page = row.GetComponentInParent<UICharacterTraitInfoPanel>();
                if (Root(page) == null || page.Text_Name != row.Text_Name || Reader(trait) == null) return;
                var title = row.Text_Name.rectTransform;
                Transform button = title.Find(TitleButton);
                if (button == null)
                {
                    var obj = new GameObject(TitleButton, typeof(RectTransform), typeof(CanvasRenderer),
                        typeof(Image), typeof(LayoutElement), typeof(Button));
                    var area = (RectTransform)obj.transform;
                    area.SetParent(title, false);
                    area.anchorMin = Vector2.zero;
                    area.anchorMax = Vector2.one;
                    area.offsetMin = area.offsetMax = Vector2.zero;
                    obj.GetComponent<LayoutElement>().ignoreLayout = true;
                    obj.GetComponent<Image>().color = Color.clear;
                    var click = obj.GetComponent<Button>();
                    click.navigation = new Navigation { mode = Navigation.Mode.None };
                    click.transition = Selectable.Transition.None;
                    click.onClick.AddListener(() => Read(page, row));
                }
                else button.gameObject.SetActive(true);
                if (row.Text_Desc == null) return;
                // 只换我们插入的第一行原文，异步返回时不要重新写入已经排好的图标占位符。
                string old = row.Text_Desc.text;
                const string zh = "<color=#EBCB91>点击特质固定，滚动查看详情</color>\n";
                const string en = "<color=#EBCB91>Click to pin and scroll</color>\n";
                string source = trait.Config.Localization_Des?.GetValue()?.TrimStart() ?? "";
                if (old == zh + source || old == en + source)
                {
                    string hint = StatusText.IsEnglish ? "Pin, then click the title for details" : "点击固定，再点标题查看完整词条";
                    row.Text_Desc.text = "<color=#EBCB91>" + hint + "</color>\n" + source;
                    BusApi.Decorate(row.Text_Desc);
                }
            }
            catch (Exception error) { Report(error); }
        }

        static void Read(UICharacterTraitInfoPanel page, UISpecialityInfoElement row)
        {
            try
            {
                if (Root(page) == null || row == null || row.Data?.Config == null) return;
                Reader(row.Data)?.Invoke(page, row.Data);
            }
            catch (Exception error) { Report(error); }
        }
    }
}
#endif
