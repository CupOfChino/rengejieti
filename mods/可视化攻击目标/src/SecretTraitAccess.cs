#if DEP_CURRENT
using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using HarmonyLib;

namespace AttackTargetVisualizer
{
    // 白名单只决定能否持有，不授予特质，也不改变疯狂特质的随机池。
    internal static class SecretTraitAccess
    {
        private static readonly int[] Ids = {
            SecretIds.LilyTrait, SecretIds.WhiteHairTrait, SecretIds.LoneShadowTrait, SecretIds.MemoryTrait
        };
        private static HashSet<Guid> allowed;

        internal static void Load(string root)
        {
            allowed = null;
            var keys = new HashSet<Guid>();
            try
            {
                var path = Path.Combine(root, "AttackTargetVisualizer", "TraitAllowlist.cfg");
                foreach (var line in File.ReadAllLines(path))
                {
                    string value = line.Trim();
                    if (value.Length == 0 || value.StartsWith("#", StringComparison.Ordinal)) continue;
                    if (!Guid.TryParseExact(value, "N", out var key) || key == Guid.Empty)
                        throw new FormatException("每行应为一个 32 位角色库编号");
                    keys.Add(key);
                }
            }
            catch (FileNotFoundException) { } // 未配置的玩家默认没有获准角色。
            catch (DirectoryNotFoundException) { }
            catch (Exception e)
            {
                AttackTargetPlugin.LogError("茉莉特质白名单无法读取，暂停清理并禁止新增：" + e.Message);
                return;
            }
            allowed = keys;
        }

        private static bool Listed(string key) =>
            allowed != null && Guid.TryParseExact(key, "N", out var id) && allowed.Contains(id);

        internal static bool Permitted(RoleData role)
        {
            if (!(role is HeroRoleData) || role is PartnerRoleData || allowed == null || allowed.Count == 0)
                return false;
            if (!string.IsNullOrEmpty(role.RoleLibraryKey)) return Listed(role.RoleLibraryKey);
            // 大厅原卡的 RoleLibraryKey 可以为空，只按同一个对象找外层编号，绝不按名称兜底。
            if (!Singleton<HallWorld>.HasInstance) return false;
            var cards = Singleton<HallWorld>.Instance.HallData?.HallLibrary?.LibraryRoles;
            if (cards != null)
                foreach (var card in cards)
                    if (card != null && ReferenceEquals(card.BaseData, role)) return Listed(card.Key);
            return false;
        }

        private static int Strip(RoleData role)
        {
            if (role == null) return 0;
            int removed = role.Traits?.RemoveAll(t => t != null && SecretTraits.IsOurSecretTrait(t.Id)) ?? 0;
            role.TraitSwitch?.Switchs?.RemoveAll(s => s != null && SecretTraits.IsOurSecretTrait(s.Id));
            return removed;
        }

        private static void StripGrowth(RoleGrowthData growth)
        {
            if (growth == null) return;
            growth.AcquiredTraits?.RemoveAll(SecretTraits.IsOurSecretTrait);
            foreach (int id in Ids)
            {
                growth.AcquiredTraitStates?.Remove(id);
                growth.TraitGrowth?.Remove(id);
            }
        }

        // 在大厅刷新角色库、生成可用角色之前处理原卡，不对战斗中的对象直接拆除效果。
        private static bool Exempt(RoleLibraryData card)
        {
            // 伙伴不是调查员，不能借用同名或同号调查员的许可。调查员在创建中可能尚无编号。
            if (card is PartnerLibraryData || card?.BaseData is PartnerRoleData) return false;
            return string.IsNullOrEmpty(card?.Key) || Listed(card.Key);
        }

        internal static int Clean(IEnumerable<RoleLibraryData> cards)
        {
            if (allowed == null || cards == null) return 0;
            int removed = 0;
            foreach (var card in cards)
            {
                if (card?.BaseData == null || Exempt(card)) continue;
                removed += Strip(card.BaseData);
                foreach (int id in Ids)
                {
                    card.TraitStates?.Remove(id);
                    card.TraitProgress?.Remove(id);
                }
                StripGrowth(card.InterludeGrowth);
                if (card.Experiences != null)
                    foreach (var exp in card.Experiences) StripGrowth(exp?.Data?.Growth);
            }
            return removed;
        }

        internal static void CheckLibrary(HallWorld hall)
        {
            var data = hall?.HallData;
            int count = Clean(data?.HallLibrary?.LibraryRoles) + Clean(data?.PartnerData?.LibraryPartners);
            if (count > 0) AttackTargetPlugin.LogInfo("已清理白名单外的茉莉专属特质 " + count + " 条");
        }

        [HarmonyPatch(typeof(HallWorld), nameof(HallWorld.FreshLibRole), new Type[] { })]
        internal static class RefreshLibrary
        {
            private static void Prefix(HallWorld __instance) => CheckLibrary(__instance);
        }

        [HarmonyPatch(typeof(RoleGrowthHelper), nameof(RoleGrowthHelper.BuildRole), new[] { typeof(RoleLibraryData) })]
        internal static class RebuildRole
        {
            // 原版会把成长中取得的特质直接写入副本，绕过 AddTrait。
            private static void Postfix(RoleLibraryData __0, HeroRoleData __result)
            {
                if (allowed != null && __result != null && !Exempt(__0)) Strip(__result);
            }
        }

        private static bool CanAdd(RoleData role, int id, ref Task result)
        {
            if (!SecretTraits.IsOurSecretTrait(id) || Permitted(role)) return true;
            result = Task.CompletedTask;
            return false;
        }

        [HarmonyPatch(typeof(TraitHelper), nameof(TraitHelper.AddTrait),
            new[] { typeof(RoleData), typeof(int), typeof(bool), typeof(bool), typeof(bool), typeof(bool),
                    typeof(bool), typeof(bool), typeof(bool) })]
        internal static class Add
        {
            private static bool Prefix(RoleData __0, int __1, ref Task __result) =>
                CanAdd(__0, __1, ref __result);
        }

        [HarmonyPatch(typeof(TraitHelper), nameof(TraitHelper.ClientAddAndCreateTrait))]
        internal static class Create
        {
            private static bool Prefix(RoleData __1, int __2, ref Task __result) =>
                CanAdd(__1, __2, ref __result);
        }
    }
}
#endif
