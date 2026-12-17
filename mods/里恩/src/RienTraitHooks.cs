using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using BusCombat;
using Game;
using HarmonyLib;
using MOD;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace RienPartner
{
    // 原生 OnTraitClick 也会在悬停和键盘选中时调用。只给选择按钮的真实点击增加固定阅读。
    internal static class RienTraitHooks
    {
        static bool Own(MOD_Dynamic_Trait data) =>
            data?.Config?.Id is (>= 886141 and <= 886146) or 886149 or (>= 886340 and <= 886349) or 886354 or 886355;

        // 伙伴预览可以直接使用馆藏数据。原版 Open 复制列表之前清理，避免留下空选项和导航焦点。
        [HarmonyPatch(typeof(UICharacterTraitInfoPanel), nameof(UICharacterTraitInfoPanel.Open))]
        static class BeforeOpen
        {
#if DEP_CURRENT
            static void Prefix(RoleData __0) => Rien.RetireLegacyTraits(__0);
#else
            static void Prefix(BattleRole __0) => Rien.RetireLegacyTraits(__0?.Data);
#endif
        }

#if DEP_CURRENT
        // 正式版详情页用另一套行组件。悬停、键盘选中也会刷新右栏，只在按钮点击后固定阅读。
        [HarmonyPatch(typeof(UICharacterBaseTraitElement), "OnButtonClick")]
        static class PageClick
        {
            static void Postfix(UICharacterBaseTraitElement __instance)
            {
                var trait = __instance.Trait;
                if (!Own(trait)) return;
                var owner = __instance.GetComponentInParent<UICharacterTraitInfoPanel>();
                if (owner != null && owner.IsOpen) RienTraitReader.Open(owner, trait);
            }
        }
#endif

        [HarmonyPatch(typeof(UICharacterTraitInfoElement), nameof(UICharacterTraitInfoElement.FreshData))]
        static class Bind
        {
            [HarmonyPriority(Priority.Last)]
            static void Postfix(UICharacterTraitInfoElement __instance, MOD_Dynamic_Trait __0)
            {
                var row = __instance;
                if (!Own(__0)) return;
                if (BusApi.TraitLevel(__0.Config.Id) > 0)
                {
                    RienTraitTitle.Fit(row.Text_UnSelectedName, row.ImageSwitch_UnSelect.RectTrans);
                    RienTraitTitle.Fit(row.Text_SelectedSingleName, row.ImageSwitch_Select.RectTrans);
                    RienTraitTitle.Fit(row.Text_SelectedOptionName, row.ImageSwitch_Select.RectTrans);
                }
                // FreshData 自身会清空上一行的监听。对象池回收后还须核对当前绑定。
                row.Button_Select.onClick.AddListener(() =>
                {
                    if (row == null || !ReferenceEquals(row.Trait, __0) || !Own(__0)) return;
                    var owner = row.GetComponentInParent<UICharacterTraitInfoPanel>();
                    if (owner != null && owner.IsOpen) RienTraitReader.Open(owner, __0);
                });
            }
        }

        [HarmonyPatch(typeof(UICharacterTraitInfoElement), nameof(UICharacterTraitInfoElement.Reset))]
        static class Recycle
        {
            static void Prefix(UICharacterTraitInfoElement __instance)
            {
                RienTraitTitle.Restore(__instance.Text_UnSelectedName);
                RienTraitTitle.Restore(__instance.Text_SelectedSingleName);
                RienTraitTitle.Restore(__instance.Text_SelectedOptionName);
            }
        }

        [HarmonyPatch(typeof(UISpecialityInfoElement), nameof(UISpecialityInfoElement.Reset))]
        static class ResetCard
        {
            static void Prefix(UISpecialityInfoElement __instance) => RienTraitTitle.Restore(__instance.Text_Name);
        }

        [HarmonyPatch(typeof(UISpecialityInfoElement), nameof(UISpecialityInfoElement.SetElement),
            new[] {typeof(MOD_Dynamic_Trait), typeof(bool), typeof(ScrollRect)})]
        static class Hover
        {
            [HarmonyPriority(Priority.Last)]
            static void Postfix(UISpecialityInfoElement __instance, MOD_Dynamic_Trait __0)
            {
                if (!Own(__0)) return;
                var card = __instance;
                if (BusApi.TraitLevel(__0.Config.Id) > 0) RienTraitTitle.Fit(card.Text_Name, null);
                // 副栏用 UITraitDesElement.Fresh 直接赋原文，绕开了 SetLocalization 的内联图标处理。
                foreach (var entry in card.DesElements)
                    if (entry != null) BusApi.Decorate(entry.Text_Des);

                var panel = card.GetComponentInParent<UICharacterTraitInfoPanel>();
                if (panel == null || card.Text_Desc == null) return;
                string source = __0.Config.Localization_Des?.GetValue() ?? "";
                card.Text_Desc.text = "<color=#EBCB91>点击特质固定，滚动查看详情</color>\n" + source.TrimStart();
                BusApi.Decorate(card.Text_Desc);
                // 预览放不下的长副栏由固定页独立滚动。原生 SetElement 每次重新决定其可见性。
                if (card.Trans_OtherDes != null && card.DesElements.Count > 4)
                    card.Trans_OtherDes.gameObject.SetActive(false);
            }
        }

        [HarmonyPatch(typeof(UICharacterTraitInfoPanel), nameof(UICharacterTraitInfoPanel.OnKeyDownEscape))]
        static class Back
        {
            static bool Prefix(UICharacterTraitInfoPanel __instance) => !RienTraitReader.Back(__instance);
        }

        [HarmonyPatch(typeof(UICharacterTraitInfoPanel), nameof(UICharacterTraitInfoPanel.Close))]
        static class Close
        {
            static void Prefix(UICharacterTraitInfoPanel __instance) => RienTraitReader.Close(__instance);
        }
    }

    // 用原始字号测量标题，只在危险标识占用的宽度内缩小长标题。复用行恢复原始排版。
    [DefaultExecutionOrder(250)]
    internal sealed class RienTraitTitle : MonoBehaviour
    {
        Text label;
        RectTransform row;
        int size;
        bool bestFit;
        float lastWidth;
        string lastText;

        internal static void Fit(Text text, RectTransform background)
        {
            if (text == null) return;
            var fit = text.GetComponent<RienTraitTitle>() ?? text.gameObject.AddComponent<RienTraitTitle>();
            if (fit.label == null)
            {
                fit.size = text.fontSize;
                fit.bestFit = text.resizeTextForBestFit;
                fit.label = text;
            }
            fit.row = background;
            fit.lastText = null;
            fit.enabled = true;
            fit.LateUpdate();
        }

        internal static void Restore(Text text)
        {
            if (text == null) return;
            var fit = text.GetComponent<RienTraitTitle>();
            if (fit == null || fit.label == null) return;
            text.fontSize = fit.size;
            text.resizeTextForBestFit = fit.bestFit;
            fit.label = null;
            fit.enabled = false;
        }

        void LateUpdate()
        {
            if (label == null || label.font == null || string.IsNullOrEmpty(label.text)) return;
            float available = label.rectTransform.rect.width;
            if (row != null)
                available = Mathf.Min(available, row.rect.width - 2 * (8 + 2 * Mathf.Clamp(row.rect.height * .32f, 8, 15)));
            else
                available -= 2 * (6 + Mathf.Clamp(size * .8f, 10, 18));
            if (available <= 0 || (label.text == lastText && Mathf.Approximately(available, lastWidth))) return;
            lastWidth = available;
            lastText = label.text;
            label.resizeTextForBestFit = false;
            var settings = label.GetGenerationSettings(Vector2.zero);
            settings.fontSize = size;
            float width = label.cachedTextGeneratorForLayout.GetPreferredWidth(lastText, settings) / label.pixelsPerUnit;
            label.fontSize = Mathf.Clamp(Mathf.FloorToInt(size * available / Mathf.Max(1, width)), 6, size);
        }
    }
}
