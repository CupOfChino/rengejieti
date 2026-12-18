#if DEP_CURRENT
using Game;
using HarmonyLib;
using MOD;
using GradeElement = UICharacterMythicalItemInfoGradeElement;

namespace BusCombat
{
    internal static class PartnerMythicalLock
    {
        // InitGradeElements 把本页的 OnClickedElement 绑定给格子，复用时重新取当前页和当前投影。
        private static bool AllowEdit(GradeElement element, EMythicalItemPriceGrade? grade = null)
        {
            if (element.OnClicked?.Target is not UICharacterMythicalItemInfoPage page ||
                page.ShowType != EUICharacterMythicalItemInfoPanelEnterType.Edit ||
                page.CurLibraryData is not PartnerLibraryData || page.CurRole is not { } role) return true;

            grade ??= element.ProjectionData?.Grade;
            if (!grade.HasValue) return true;
            int item = role.RoleMythicalItemDatas?.Find(slot => slot?.Grade == grade)?.MythicalId ?? 0;
            if (item <= 0 || !BusApi.IsPartnerMythicalItemLocked(role.ConfigId, item)) return true;

            _ = PrefabSingleton<UIMsgHintPanel>.Instance.ShowPopup(new LocalizationKeyData {
                InputText = StatusText.IsEnglish ? "This companion's mythical item cannot be edited." : "此伙伴不可编辑此神话物品"
            }, needClick: false);
            return false;
        }

        // 在原生点击标记、箭头换图和存档写入之前拦截。悬停与只读详情仍走原生流程。
        [HarmonyPatch(typeof(GradeElement), nameof(GradeElement.OnButtonClick))]
        private static class OpenList
        {
            private static bool Prefix(GradeElement __instance) => AllowEdit(__instance);
        }

        [HarmonyPatch(typeof(GradeElement), nameof(GradeElement.OnClickLeftArrow))]
        private static class Previous
        {
            private static bool Prefix(GradeElement __instance) => AllowEdit(__instance);
        }

        [HarmonyPatch(typeof(GradeElement), nameof(GradeElement.OnClickRightArrow))]
        private static class Next
        {
            private static bool Prefix(GradeElement __instance) => AllowEdit(__instance);
        }

        // 下拉列表直接改 MythicalGradeData，不经过 RoleData.SetMythicalItem。
        [HarmonyPatch(typeof(GradeElement), nameof(GradeElement.OnElementClick))]
        private static class SelectItem
        {
            private static bool Prefix(GradeElement __instance, EMythicalItemPriceGrade __1) =>
                AllowEdit(__instance, __1);
        }
    }
}
#endif
