// 私货特质的英文本地化（2026-09-22 从「自定义心」的 XinText.cs 拆过来）。
//
// 中文/繁体不动：数据文件里本来就是中文。
// 其它语言：启动后把私货这 4 个特质 + 7 个状态的文案覆盖成英文（只碰我们自己的编号）。
//
// 注意：这一份和「自定义心」里的 XinText.cs 是**两份独立代码**，各管各的编号，互不影响。

using System;
using System.Collections.Generic;
using MOD;

namespace AttackTargetVisualizer
{
    internal static class SecretText
    {
        // ---------------- 语言判断 ----------------

        private static string _loggedLanguage;

        internal static bool IsEnglish
        {
            get
            {
                try
                {
                    if (!Singleton<LocalizationHandler>.HasInstance)
                    {
                        return false;
                    }
                    LocalizationHandler handler = Singleton<LocalizationHandler>.Instance;
                    if (handler == null)
                    {
                        return false;
                    }

                    string lang = handler.CurrentLanguage != null ? handler.CurrentLanguage : "";
                    string code = handler.CurrentLanguageCode != null ? handler.CurrentLanguageCode : "";

                    // 语言代码最可靠：zh / zhTW 是中文，其它一律按英文走（我们只做了英文这一份）
                    // 注意：不能用 IsChineseLanguage——语言表还没加载好时它一律返回"是中文"
                    bool chinese;
                    if (!string.IsNullOrEmpty(code))
                    {
                        chinese = code.StartsWith("zh", StringComparison.OrdinalIgnoreCase);
                    }
                    else
                    {
                        chinese = lang.StartsWith("Chinese") || lang.StartsWith("SimpleChinese") ||
                                  lang.StartsWith("TraditionalChinese") || lang.Contains("中文");
                    }

                    string note = lang + " / " + code + (chinese ? " -> 中文" : " -> English");
                    if (_loggedLanguage != note)
                    {
                        _loggedLanguage = note;
                        AttackTargetPlugin.LogInfo("当前语言判定：" + note);
                    }
                    return !chinese;
                }
                catch (Exception)
                {
                    return false;
                }
            }
        }

        // ---------------- 私货文案 ----------------

        internal const string LilyTraitName = "Lily Flower";
        internal const string LilyTraitDes =
            "A beautiful lily - lacking in resistance, yet overwhelmingly alluring.";
        internal const string LilyEffect =
            "Willpower -30, Constitution -20, Strength -10, Dodge -15.\n" +
            "Melee damage dealt -2.\n" +
            "Enemy charm actions target you first.\n" +
            "Enemies gain 1 bonus die when attempting to charm you.\n" +
            "<color=#79CAD7>[Opposed Roll]</color> Gain 1 penalty die when opposing charm.\n" +
            "<color=#AEE9D0>[Dazed]</color> While charmed, Willpower -25 and damage dealt -50%.\n" +
            "<color=#79CAD7>[On Check]</color> While charmed, gain 1 penalty die on Willpower checks and opposed Willpower rolls.\n" +
            "<color=#55D8EF>[Module Start]</color> Automatically equip the Lily Flower set.";

        internal const string WhiteHairTraitName = "White-Haired Girl";
        internal const string WhiteHairTraitDes = "A frail white-haired girl.";
        internal const string WhiteHairEffect =
            "At battle start, charm all sane human enemies and give enemies without Sanity 2 stacks of Exposed Weakness.\n" +
            "Meow for Mercy: Pass a Willpower check to apply the same effects to all enemies.\n" +
            "Strength -40, Constitution -40, Athletics -20, physical damage dealt -25%.\n" +
            "Persuade and Psychology checks gain 1 bonus die.";

        internal const string LoneShadowTraitName = "Lone Shadow";
        internal const string LoneShadowDes =
            "A legendary investigator who always walks alone; because of her white hair, the world calls her: the Lone Shadow.";
        internal const string LoneShadowEffect =
            "Dexterity +20, melee damage +1, and each loss of Sanity is reduced by 1.\n" +
            "Gain Stealth after a hard or better successful dodge.\n" +
            "With no other living ally: Dodge +20, Speed +20, physical damage +50%. Half with one ally.";

        internal const string MemoryTraitName = "Sword Art — Lacrimosa";
        internal const string MemoryTraitDes = "Memories carved into the bone are never forgotten.";
        internal const string MemoryEffect =
            "Melee damage +3.\n" +
            "Melee hits apply 1 stack of Bleed.\n" +
            "Melee damage you take is reduced by 1.\n" +
            "Take 50% less damage from enemy dodge counterattacks.\n" +
            "Your first dodge each round gains 1 bonus die.\n" +
            "Your off-hand melee weapon suffers no penalty die.\n" +
            "Two-handed melee weapons take up only one weapon slot for you.";

        internal const string WhiteHairWeakName = "Frail";
        internal const string WhiteHairWeakDes = "Strength -10.";

        internal const string UndyingName = "The Lily Unwithered";
        internal const string UndyingDes = "Where the petals fell, new buds have risen.";

        internal const string LoneBonusName = "Lone Shadow: Solitude";
        internal const string LoneBonusDes =
            "With no other teammate able to act: Dodge +20, Speed +20, Physical damage +50%.";

        internal const string DamageImmuneName = "Damage Immunity";
        internal const string DamageImmuneDes = "Immune to damage from enemies for 1 round.";

        private const string LilyBuffName = "<color=#AEE9D0>Lily Flower</color>";
        private const string LilyBuffDes =
            "Willpower -30, Constitution -20, Strength -10, Dodge -15.\n" +
            "Melee damage dealt -2.\n" +
            "Enemy charm actions target you first and gain 1 bonus die. Your opposed rolls against charm gain 1 penalty die.\n" +
            "<color=#AEE9D0>[Dazed]</color> While charmed: another -25 Willpower, damage dealt -50%, " +
            "and 1 penalty die on Willpower checks and opposed rolls.\n" +
            "Automatically equip the <color=#AEE9D0>Lily Flower set</color> on entering a module.";

        private const string LoneShadowBuffName = "<color=#B7B5EF>Lone Shadow</color>";
        private const string LoneShadowBuffDes =
            "Dexterity +20, melee damage +1, and each loss of Sanity is reduced by 1.\n" +
            "Gain <color=#AAB3DE>Stealth</color> after a hard or better successful dodge.\n" +
            "<color=#B7B5EF>[Solitude]</color> In battle with no other living ally: Dodge +20, Speed +20, physical damage +50%. " +
            "Half with one living ally, zero with two or more.";

        private const string MemoryBuffName = "<color=#E8C48C>Blade Waltz</color>";
        private const string MemoryBuffDes =
            "Melee damage dealt +3, melee damage taken -1. Melee hits apply 1 stack of <color=#FF818C>[Bleed]</color>.\n" +
            "Take 50% less damage from enemy dodge counterattacks. Your first dodge each round gains 1 bonus die.\n" +
            "<color=#E8C48C>[Dual Wield]</color> Off-hand melee attacks take no penalty die. Two-handed melee weapons use one weapon slot.";

        // ---------------- 覆盖我们自己的数据文案 ----------------

        /// <summary>把私货的数据文案换成英文（只在私货编号上动手）。</summary>
        internal static void ApplyDataOverlay()
        {
            bool english = IsEnglish;
            try
            {
                if (!Singleton<ResManager>.HasInstance)
                {
                    return;
                }
                ResManager res = Singleton<ResManager>.Instance;

                SecretRuleText.Apply(res, english);
                if (!english) return;

                ApplyTraitText(res, SecretIds.LilyTrait, LilyTraitName, LilyTraitDes, LilyEffect, "Lose the Lily Flower status");
                ApplyTraitText(res, SecretIds.WhiteHairTrait, WhiteHairTraitName, WhiteHairTraitDes, WhiteHairEffect, "Lose the opening and group charm effects");
                ApplyTraitText(res, SecretIds.LoneShadowTrait, LoneShadowTraitName, LoneShadowDes, LoneShadowEffect, "Lose the Lone Shadow status");
                ApplyTraitText(res, SecretIds.MemoryTrait, MemoryTraitName, MemoryTraitDes, MemoryEffect, "Lose Blade Waltz");

                ApplyBuffText(res, SecretIds.LilyBuff, LilyBuffName, LilyBuffDes);
                ApplyBuffText(res, SecretIds.LoneShadowBuff, LoneShadowBuffName, LoneShadowBuffDes);
                ApplyBuffText(res, SecretIds.UndyingBuff, UndyingName, UndyingDes);
                ApplyBuffText(res, SecretIds.LoneBonusBuff, LoneBonusName, LoneBonusDes);
                ApplyBuffText(res, SecretIds.DamageImmuneBuff, DamageImmuneName, DamageImmuneDes);
                ApplyBuffText(res, SecretIds.MemoryBuff, MemoryBuffName, MemoryBuffDes);
                ApplyBuffText(res, SecretIds.WhiteHairWeakBuff, WhiteHairWeakName, WhiteHairWeakDes);
            }
            catch (Exception e)
            {
                AttackTargetPlugin.LogError("私货英文文案覆盖失败：" + e.Message);
            }
        }

        private static void ApplyTraitText(ResManager res, int id, string name, string des, string wake, string sleepy)
        {
#if DEP_CURRENT
            TraitData trait = FindById(res.Data.TraitFactory, id, o => o.Id);
#else
            TraitData trait = FindById(res.TraitFactory, id, o => o.Id);
#endif
            if (trait == null)
            {
                return;
            }
            SetText(trait.Localization_Name, name);
            SetText(trait.Localization_Des, des);
            if (trait.WakeEvent != null)
            {
                SetText(trait.WakeEvent.Localization_Functin, wake);
            }
            if (trait.SleepyEvent != null)
            {
                SetText(trait.SleepyEvent.Localization_Functin, sleepy);
            }
        }

        private static void ApplyBuffText(ResManager res, int id, string name, string des)
        {
#if DEP_CURRENT
            BuffTableData buff = FindById(res.Data.BuffFactory, id, o => o.Id);
#else
            BuffTableData buff = FindById(res.BuffFactory, id, o => o.Id);
#endif
            if (buff == null)
            {
                return;
            }
            SetText(buff.Name, name);
            SetText(buff.Des, des);
        }

        private static void SetText(LocalizationKeyData text, string value)
        {
            if (text == null || string.IsNullOrEmpty(value))
            {
                return;
            }
            text.InputText = value;
        }

        /// <summary>按编号在工厂里找一条数据：先按 key 查缓存，查不到再遍历一遍。</summary>
        private static T FindById<T>(BaseFactory<T> factory, int id, Func<T, int> getId) where T : BaseSheetData, new()
        {
            if (factory == null)
            {
                return null;
            }
            try
            {
                T byKey = factory.GetCache(id.ToString());
                if (byKey != null)
                {
                    return byKey;
                }
            }
            catch (Exception)
            {
            }
            try
            {
#if DEP_CURRENT
                T loaded = factory.GetConfig(id);
                return loaded != null && getId(loaded) == id ? loaded : null;
#else
                List<T> all = factory.All;
                for (int i = 0; i < all.Count; i++)
                {
                    if (all[i] != null && getId(all[i]) == id)
                    {
                        return all[i];
                    }
                }
#endif
            }
            catch (Exception)
            {
            }
            return null;
        }
    }
}
