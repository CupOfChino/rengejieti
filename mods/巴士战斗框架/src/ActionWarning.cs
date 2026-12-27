using System;
using System.Reflection;
using System.Threading.Tasks;
using Game;
using Game.SkillData;
using HarmonyLib;
using UnityEngine;

namespace BusCombat
{
    internal static class BusActionWarning
    {
        private static Type FindType(string name)
        {
            foreach (var assembly in AppDomain.CurrentDomain.GetAssemblies())
                if (!assembly.IsDynamic && assembly.GetType(name, false) is Type found) return found;
            return null;
        }
#if DEP_CURRENT
        // 选目标时官方的 LocalSelectingHint 只有行动类型。确认前仅换本地画面，不提交行动。
        [HarmonyPatch(typeof(UIBattlePanel), nameof(UIBattlePanel.ShowTargetSelectMenu))]
        private static class TargetIcon
        {
            private static int revision;

            private static void Postfix(UIBattlePanel __instance, BattleSkillData __7, bool ____selectItem,
                Task __result, bool __runOriginal)
            {
                int token = ++revision;
                if (!__runOriginal || ____selectItem || __7 == null || __result == null ||
                    CoreHelper.IsInNetworkWorld || CurrentGame.FightContent?.IsSpecialBattleActive == true) return;
                var actor = BattleHelper.BattleHeroInfo;
                var action = actor?.CurrentBehaviourData;
                var skill = action?.BattleSkillData;
                if (skill == null || (!ReferenceEquals(skill, __7) &&
                    (skill.Id != __7.Id || string.IsNullOrEmpty(skill.SourceKey) || skill.SourceKey != __7.SourceKey ||
                     skill.RoleKey != __7.RoleKey))) return;
                _ = Preview(__result, __instance, actor, action, skill, token);
            }

            private static async Task Preview(Task menu, UIBattlePanel panel, BattleRole actor,
                BattleActiveBehaviorData action, BattleSkillData skill, int token)
            {
                bool Current() => token == revision && panel != null && panel.IsOpen &&
                    panel.ShowType == UIBattlePanel.EShowType.TargetSelect && !CoreHelper.IsInNetworkWorld &&
                    BattleHelper.IsInBattle && BattleHelper.BattleHeroInfo == actor &&
                    ReferenceEquals(actor.CurrentBehaviourData, action) && ReferenceEquals(action.BattleSkillData, skill);
                try
                {
                    await menu;
                    if (!Current() || skill.Config?.UseCustomIcon != true) return;
                    var hud = actor.Model?.Hud;
                    if (hud == null) return;
                    int index = -1;
                    RectTransform frame = null;
                    if (GetSlotCount != null && GetSlotData != null && GetSlotAnchor != null)
                    {
                        int count = GetSlotCount(actor);
                        for (int i = 0; i < count; i++)
                            if (ReferenceEquals(GetSlotData(actor, i), action))
                            {
                                frame = GetSlotAnchor(actor, i);
                                if (frame != null) index = i;
                                break;
                            }
                    }
                    bool StillSelecting() => Current() && hud != null && actor.Model?.Hud == hud &&
                        (index < 0 ? hud.IsSkillIconMarkerMode(EBattleHudSkillIconMarkerMode.LocalSelectingHint) :
                         frame != null && ReferenceEquals(GetSlotData(actor, index), action) && GetSlotAnchor(actor, index) == frame);
                    if (!StillSelecting()) return;
                    var icon = index < 0 ? hud.Image_SkillIcon : frame.Find("Image_SkillIcon")?.GetComponent<UnityEngine.UI.Image>();
                    if (icon == null) return;
                    var previous = icon.sprite;
                    Sprite actual = null;
                    await skill.GetIcon(sprite => actual = sprite);
                    if (actual == null || !StillSelecting() || icon == null || icon.sprite != previous) return;
                    icon.sprite = actual;
                    if (index >= 0) DrawSlot(frame, actor, action);
                    else
                    {
                        if (hud.Anim_SkillShow != null && hud.Anim_SkillShow.transform is RectTransform native)
                            BusWarningArt.SetSlot(native, WarningLevel(skill));
                        BusSkillFrame.SetActionFrame(icon.transform, actor, skill);
                    }
                }
                catch (OperationCanceledException) { }
                catch (Exception ex)
                {
                    if (!menu.IsFaulted) Debug.LogWarning("[BusCombat] 技能图标预览失败 " + ex.Message);
                }
            }
        }

        private static Type ExtraSlotView, ExtraSlotApi;
        internal static Func<BattleRole, int> GetSlotCount { get; private set; }
        internal static Func<BattleRole, int, BattleActiveBehaviorData> GetSlotData { get; private set; }
        private static Func<BattleRole, int, RectTransform> GetSlotAnchor;

        // 多槽可选。正式版在框架 Start 再查找，避免 Awake 先于多槽插件而永久失去绑定。
        internal static void Connect()
        {
#if BUS_GAMEPLAY
            Gameplay.LocalBattle.DrawSlot = DrawSlot;
#endif
            ExtraSlotApi = FindType("DuoActionSlot.ExtraActionSlotApi");
            if (ExtraSlotApi == null) return;
            GetSlotCount = BindOptional<Func<BattleRole, int>>("GetSlotCount");
            GetSlotData = BindOptional<Func<BattleRole, int, BattleActiveBehaviorData>>("GetSlotData");
            GetSlotAnchor = BindOptional<Func<BattleRole, int, RectTransform>>("GetSlotAnchor");
#if !BUS_GAMEPLAY
            ExtraSlotView = FindType("DuoActionSlot.SlotHudView");
            if (ExtraSlotView == null || GetSlotData == null || GetSlotAnchor == null) return;

            var harmony = new Harmony(BusPlugin.Id);
            BindExtra(harmony, "SetSlotIcon", typeof(BindExtraIcon));
            BindExtra(harmony, "SyncSlotsVisible", typeof(SyncExtraSlots));
#endif
        }

        private static void BindExtra(Harmony harmony, string name, Type patch)
        {
            var target = FindExtraSlotMethod(name);
            if (target == null) return;
            var callback = AccessTools.Method(patch, "Postfix");
            var installed = Harmony.GetPatchInfo(target);
            if (installed != null)
                foreach (var postfix in installed.Postfixes)
                    if (postfix.owner == BusPlugin.Id && postfix.PatchMethod == callback) return;
            harmony.Patch(target, postfix: new HarmonyMethod(callback));
        }
#else
        private static readonly Type ExtraSlotView = FindType("DuoActionSlot.SlotHudView");
        private static readonly Type ExtraSlotApi = FindType("DuoActionSlot.ExtraActionSlotApi");
        internal static readonly Func<BattleRole, int> GetSlotCount = BindOptional<Func<BattleRole, int>>("GetSlotCount");
        internal static readonly Func<BattleRole, int, BattleActiveBehaviorData> GetSlotData =
            BindOptional<Func<BattleRole, int, BattleActiveBehaviorData>>("GetSlotData");
        private static readonly Func<BattleRole, int, RectTransform> GetSlotAnchor =
            BindOptional<Func<BattleRole, int, RectTransform>>("GetSlotAnchor");
#endif

        private static int WarningLevel(BattleSkillData skill) =>
            skill?.IsItemSkill == false ? BusWarningArt.Level(skill.Id) : 0;

        // 一次判定同时刷新行动徽标、边框和外部的图标回调，避免重复挂同一个 HUD。
        private static void SetNative(HUDElement hud, LocalizationKeyData name, bool visible, bool frameVisible)
        {
            var actor = hud.Model?.Role;
            var skill = visible && name != null ? actor?.CurrentBehaviourData?.BattleSkillData : null;
            if (skill != null && !ReferenceEquals(name, skill.NameKey) &&
                (string.IsNullOrEmpty(name.TarKey) || name.TarKey != skill.NameKey?.TarKey) &&
                (string.IsNullOrEmpty(name.InputText) || name.InputText != skill.NameKey?.InputText)) skill = null;
            if (hud.Anim_SkillShow != null && hud.Anim_SkillShow.transform is RectTransform frame)
                BusWarningArt.SetSlot(frame, WarningLevel(skill));
            BusSkillFrame.SetActionFrame(hud.Image_SkillIcon?.transform, actor, frameVisible ? skill : null);
        }

#if DEP_CURRENT
        [HarmonyPatch(typeof(HUDElement), nameof(HUDElement.TryShowSkillIcon))]
#else
        [HarmonyPatch(typeof(HUDElement), nameof(HUDElement.ShowSkillIcon))]
#endif
        private static class BindNativeIcon
        {
#if DEP_CURRENT
            // 新版面板有直接调用 TryShowSkillIcon 的路径。多槽接管、原生拒绝或隐藏时清空原生图标。
            private static void Postfix(HUDElement __instance, LocalizationKeyData __1, bool activeShow,
                bool __result, bool __runOriginal) =>
                SetNative(__instance, __1, __runOriginal && __result && activeShow, true);
#else
            private static void Postfix(HUDElement __instance, LocalizationKeyData __1, bool __3, bool __runOriginal) =>
                SetNative(__instance, __1, __runOriginal, __3);
#endif
        }

        [HarmonyPatch(typeof(HUDElement), nameof(HUDElement.CloseSkillIcon))]
        private static class CloseNativeIcon
        {
            private static void Prefix(HUDElement __instance) => SetNative(__instance, null, false, false);
        }

        private static T BindOptional<T>(string name) where T : Delegate
        {
            if (ExtraSlotApi == null) return null;
            MethodInfo method = AccessTools.Method(ExtraSlotApi, name,
                name == "GetSlotCount" ? new[] { typeof(BattleRole) } : new[] { typeof(BattleRole), typeof(int) });
            return method == null ? null : Delegate.CreateDelegate(typeof(T), method, false) as T;
        }

        private static MethodInfo FindExtraSlotMethod(string name) =>
            ExtraSlotView == null || GetSlotData == null || GetSlotAnchor == null
                ? null : AccessTools.Method(ExtraSlotView, name);

        private static void RefreshExtraSlot(BattleRole role, int index)
        {
            RectTransform frame = GetSlotAnchor(role, index);
            if (frame == null) return;
            DrawSlot(frame, role, GetSlotData(role, index));
        }

        private static void DrawSlot(RectTransform frame, BattleRole role, BattleActiveBehaviorData action)
        {
            if (frame == null) return;
            var skill = action?.BattleSkillData;
#if DEP_CURRENT && !BUS_GAMEPLAY
            if (action?.ActionFinish == true) skill = null;
#endif
            BusWarningArt.SetSlot(frame, WarningLevel(skill));
            BusSkillFrame.SetActionFrame(frame.Find("Image_SkillIcon"), role, skill);
        }

#if !DEP_CURRENT
        [HarmonyPatch]
#endif
        private static class BindExtraIcon
        {
#if !DEP_CURRENT
            private static bool Prepare() => TargetMethod() != null;
            private static MethodBase TargetMethod() => FindExtraSlotMethod("SetSlotIcon");
#endif

            private static void Postfix(int __0, HUDElement ____hud)
            {
                BattleRole role = ____hud?.Model?.Role;
                if (role != null) RefreshExtraSlot(role, __0);
            }
        }

#if !DEP_CURRENT
        [HarmonyPatch]
#endif
        private static class SyncExtraSlots
        {
#if !DEP_CURRENT
            private static bool Prepare() => TargetMethod() != null;
            private static MethodBase TargetMethod() => FindExtraSlotMethod("SyncSlotsVisible");
#endif

            private static void Postfix(HUDElement ____hud, int ____slotCount)
            {
                BattleRole role = ____hud?.Model?.Role;
                if (role == null) return;
                // 技能数据先于异步图标更新，按各格数据刷新才能及时移除被替换的徽标。
                for (int index = 0; index < ____slotCount; index++)
                    RefreshExtraSlot(role, index);
            }
        }
    }
}
