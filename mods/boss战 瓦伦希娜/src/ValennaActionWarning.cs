#if DEP_CURRENT
using BusCombat;
using UnityEngine;

namespace ValennaBattle
{
    // 瓦伦希娜与卢西奥只登记配色和警示等级，菜单、特质、原生与额外行动槽由框架统一刷新。
    internal static class ValennaActionWarning
    {
        internal static void Configure(BusProfile profile)
        {
            profile.SkillFramesOnly = true;
            profile.SkillFrameVisible = (actor, id) => VergiliusRules.IsMove(id) ? ValennaBossBattle.IsGuide(actor) :
                LucioShows.IsSkill(id) || ValennaPlugin.HasPalermo(actor);

            void Skills(SkillSin sin, int level, params int[] ids)
            {
                foreach (int id in ids)
                {
                    profile.Skills.Add(id, level);
                    profile.SkillSins.Add(id, sin);
                }
            }

            // 9-42 的同名「解鹿」分属傲慢（师傅）和暴怒（徒弟）。预知为忧郁，保留三级警告。
            Skills(SkillSin.Pride, 0, 885121);
            Skills(SkillSin.Pride, 2, 885126);
            Skills(SkillSin.Gloom, 0, 885306);
            Skills(SkillSin.Gloom, 2, 885305);
            Skills(SkillSin.Gloom, 3, ValennaKit.PrescienceSkillId);
            Skills(SkillSin.Sloth, 0, 885124, 885127);
            Skills(SkillSin.Sloth, 2, 885303);
            Skills(SkillSin.Lust, 0, StrikeProfiles.RabbitId, 885301, 885302);
            Skills(SkillSin.Lust, 2, 885128);
            Skills(SkillSin.Wrath, 0, 885401, 885402, 885403);
            Skills(SkillSin.Wrath, 2, 885404);
            Skills(SkillSin.Wrath, 3, StrikeProfiles.ExecutionId, 885304, 885405);

            // 9-42 被动栏仅「向导」和「猩红视线」有友方危险等级，心是独立被动。
            var friendly = new Color32(104, 225, 142, 255);
            profile.Traits.Add(885412, 3);
            profile.TraitBadges.Add(885412, (friendly, VergiliusFilm.Icon("ally3")));
            profile.Traits.Add(885413, 1);
            profile.TraitBadges.Add(885413, (friendly, VergiliusFilm.Icon("ally")));

            profile.Traits.Add(StrikeProfiles.PrescienceTraitId, 2);
            profile.Traits.Add(LucioKit.DuelTrait, 2);
            foreach (int id in new[] { StrikeProfiles.AcceleratedFutureTraitId, StrikeProfiles.HuntTraitId,
                LucioKit.SwordsmanshipTrait, LucioKit.HuntTrait, 885222, 885223 })
                profile.Traits.Add(id, 3);
        }
    }
}
#else
using System;
using System.Reflection;
using Game;
using Game.SkillData;
using HarmonyLib;
using UnityEngine;

namespace ValennaBattle
{
    internal static class ValennaActionWarning
    {
        private static readonly Type ExtraSlotView = AccessTools.TypeByName("DuoActionSlot.SlotHudView");
        private static readonly Type ExtraSlotApi = AccessTools.TypeByName("DuoActionSlot.ExtraActionSlotApi");
        private static readonly Func<BattleRole, int, BattleActiveBehaviorData> GetSlotData =
            BindOptional<Func<BattleRole, int, BattleActiveBehaviorData>>("GetSlotData");
        private static readonly Func<BattleRole, int, RectTransform> GetSlotAnchor =
            BindOptional<Func<BattleRole, int, RectTransform>>("GetSlotAnchor");

        private static int WarningLevel(BattleSkillData skill) =>
            skill?.IsItemSkill == false ? ValennaWarningArt.Level(skill.Id) : 0;

        private static void SetNative(HUDElement hud, int level)
        {
            if (hud.Anim_SkillShow != null && hud.Anim_SkillShow.transform is RectTransform frame)
                ValennaWarningArt.SetSlot(frame, level);
        }

        [HarmonyPatch(typeof(HUDElement), nameof(HUDElement.ShowSkillIcon))]
        private static class BindNativeIcon
        {
            private static void Postfix(HUDElement __instance, LocalizationKeyData __1, bool __runOriginal)
            {
                var skill = __instance.Model?.Role?.CurrentBehaviourData?.BattleSkillData;
                // 行动种类的通用图标和多行动槽接管时都要清掉原生牌面上的徽标。
                SetNative(__instance, __runOriginal && __1 != null && ReferenceEquals(__1, skill?.NameKey)
                    ? WarningLevel(skill) : 0);
            }
        }

        [HarmonyPatch(typeof(HUDElement), nameof(HUDElement.CloseSkillIcon))]
        private static class CloseNativeIcon
        {
            private static void Prefix(HUDElement __instance) => SetNative(__instance, 0);
        }

        private static T BindOptional<T>(string name) where T : Delegate
        {
            if (ExtraSlotApi == null) return null;
            MethodInfo method = AccessTools.Method(ExtraSlotApi, name,
                new[] { typeof(BattleRole), typeof(int) });
            return method == null ? null : Delegate.CreateDelegate(typeof(T), method, false) as T;
        }

        private static MethodInfo FindExtraSlotMethod(string name) =>
            ExtraSlotView == null || GetSlotData == null || GetSlotAnchor == null
                ? null : AccessTools.Method(ExtraSlotView, name);

        private static void RefreshExtraSlot(BattleRole role, int index)
        {
            RectTransform frame = GetSlotAnchor(role, index);
            if (frame == null) return;
            var skill = GetSlotData(role, index)?.BattleSkillData;
            ValennaWarningArt.SetSlot(frame, WarningLevel(skill));
            ValennaSkillFrame.SetActionFrame(frame.Find("Image_SkillIcon"), role, skill);
        }

        [HarmonyPatch]
        private static class BindExtraIcon
        {
            private static bool Prepare() => TargetMethod() != null;
            private static MethodBase TargetMethod() => FindExtraSlotMethod("SetSlotIcon");

            private static void Postfix(int __0, HUDElement ____hud)
            {
                BattleRole role = ____hud?.Model?.Role;
                if (role != null) RefreshExtraSlot(role, __0);
            }
        }

        [HarmonyPatch]
        private static class SyncExtraSlots
        {
            private static bool Prepare() => TargetMethod() != null;
            private static MethodBase TargetMethod() => FindExtraSlotMethod("SyncSlotsVisible");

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
#endif
