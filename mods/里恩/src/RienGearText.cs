using System;
using System.Collections.Generic;
using BusCombat;
using HarmonyLib;
using UnityEngine;
using UnityEngine.UI;

namespace RienPartner
{
    // 原版装备详情由对象池分段构建，直接写 Text.text，未经过 SetLocalization。
    internal static class RienGearText
    {
        static bool HasMarkup(string value) =>
            !string.IsNullOrEmpty(value) && value.IndexOf("[[buff:",StringComparison.Ordinal)>=0;

        static void Decorate(Text label)
        {
            if(label==null || !HasMarkup(label.text))return;
            BusApi.Decorate(label);
        }

        static void DecorateRows(List<Transform> rows)
        {
            if(rows==null)return;
            foreach(var row in rows)if(row!=null)Decorate(row.GetComponent<Text>());
        }

        [HarmonyPatch(typeof(UIDetailedTipPanel),nameof(UIDetailedTipPanel.SetItemDescription))]
        static class Equipment
        {
            [HarmonyPriority(Priority.First)]
            static void Postfix(MOD_Dynamic_Item __0,List<Transform> ____itemDescElements)
            {
                int id=__0?.Config?.ItemId??0;
                if(id>=Rien.Staff && id<=886119||id is Rien.LostOracle or Rien.OracleHand or Rien.RoofTerminal)DecorateRows(____itemDescElements);
            }
        }

        // 七参数 Open 和物品 Open 先激活对应的父面板，再重算高度。此时也能补上首次挂在隐藏面板上的文字。
        [HarmonyPatch(typeof(UIDetailedTipPanel),"_UpdateScrollItemScroll")]
        static class BeforeMeasure
        {
            static void Prefix(List<Transform> ____itemDescElements)=>DecorateRows(____itemDescElements);
        }

        [HarmonyPatch(typeof(UIItemDescWithIconElement),nameof(UIItemDescWithIconElement.SetElement))]
        static class IconRow
        {
            static void Postfix(UIItemDescWithIconElement __instance)
            {
                Decorate(__instance.Text_Name);
                Decorate(__instance.Text_AddDesc);
            }
        }

        [HarmonyPatch(typeof(UIDetailTermDesElement),nameof(UIDetailTermDesElement.Fresh))]
        static class LinkedStatus
        {
            [HarmonyPriority(Priority.First)]
            static void Postfix(UIDetailTermDesElement __instance)=>Decorate(__instance.Text_Des);
        }

        // 原版会在部分标签的字符间插空格。占位符和图标槽被拆开后将无法恢复。
#if DEP_CURRENT
        [HarmonyPatch(typeof(TextAddSpace),"AddSpace", new[] { typeof(Text) })]
#else
        [HarmonyPatch(typeof(TextAddSpace),"TryAddSpacesToText")]
#endif
        static class KeepSlots
        {
            static bool Prefix(Text __0)
            {
                if(__0==null)return true;
                string s=__0.text;
                if(!HasMarkup(s) && (string.IsNullOrEmpty(s) ||
                    (s.IndexOf("#49EC8E01",StringComparison.Ordinal)<0 &&
                     s.IndexOf("#FE03FD01",StringComparison.Ordinal)<0)))return true;
                return __0.GetComponentInParent<UIDetailedTipPanel>()==null;
            }
        }
    }
}
