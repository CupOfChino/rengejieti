using System.Collections.Generic;
using System.Text.RegularExpressions;
using MOD;

namespace AttackTargetVisualizer
{
    internal static class SecretRuleText
    {
        private static readonly (string Chinese, string English, string Color, int Buff)[] Keywords =
        {
            ("剑痕", "Blade Mark", "85CCFF", ZangHua.MarkBuffId),
            ("荆棘", "Thorns", "F4A07F", JingJi.ThornBuffId),
            ("目标锁定", "Target Lock", "F4A07F", JingJi.TargetLockBuffId),
            ("束缚", "Bind", "8DD9E7", JingJi.ShufuBuffId),
            ("百合未谢", "The Lily Unwithered", "AEE9D0", SecretIds.UndyingBuff),
            ("伤害免疫", "Damage Immunity", "AEE9D0", SecretIds.DamageImmuneBuff),
            ("百合花芳香", "Lily Aroma", "AEE9D0", SecretIds.LilyAromaBuff),
            ("花香", "Floral Scent", "D5A8FF", SecretIds.FlowerScentBuff),
            ("流血", "Bleed", "FF818C", ZangHua.BleedBuffId),
            ("中毒", "Poison", "9CDA71", 102),
            ("燃烧", "Burn", "FF9F62", 104),
            ("骨折", "Fracture", "DCB5A1", 105),
            ("昏迷", "Coma", "A3B8ED", 101),
            ("混乱", "Confusion", "CE93EC", 108),
            ("恐惧", "Fear", "F1AECD", 128),
            ("弱点暴露", "Exposed Weakness", "FFCB81", SecretIds.VanillaWeakPointBuff),
            ("先发", "First Strike", "F4A07F", 0),
            ("三段刺击", "Triple Thrust", "F4A07F", 0),
            ("持握·荆棘", "Grip: Thorns", "F4A07F", 0),
            ("充能斩", "Charged Slash", "C7ADFF", 0),
            ("持握·葬花", "Grip: Burial Flower", "C7ADFF", 0),
            ("法术庇护", "Spell Ward", "AEE9D0", 0),
            ("粉尘爆炸", "Dust Explosion", "AEE9D0", 0),
            ("戒中法术", "Ring Spells", "AEE9D0", 0),
            ("花环守护", "Wreath's Protection", "AEE9D0", 0),
            ("战斗开始时", "Battle Start", "55C7D8", 0),
            ("回合开始时", "Turn Start", "55C7D8", 0),
            ("回合结束时", "Turn End", "55C7D8", 0),
            ("行动轮开始时", "Action Round Start", "55C7D8", 0),
            ("下个行动轮开始时", "Next Action Round Start", "55C7D8", 0),
            ("攻击前", "Before Attacking", "55C7D8", 0),
            ("施法后", "After Casting", "55C7D8", 0),
            ("命中时", "On Hit", "9DD860", 0),
            ("击杀时", "On Kill", "9DD860", 0),
        };

        private static readonly Regex Token = new Regex(@"【(?<word>[^】]+)】|\[(?<word>[^\]]+)\]", RegexOptions.Compiled);
        private static readonly Dictionary<string, string> Colors = new Dictionary<string, string>();
        private static readonly Dictionary<string, string> ChineseNames = new Dictionary<string, string>();
        private static readonly Dictionary<string, int> BuffIds = new Dictionary<string, int>();
        private static readonly HashSet<string> StyledTokens = new HashSet<string>();

        static SecretRuleText()
        {
            foreach (var keyword in Keywords)
            {
                Colors.Add(keyword.Chinese, keyword.Color);
                Colors.Add(keyword.English, keyword.Color);
                ChineseNames.Add(keyword.English, keyword.Chinese);
                string chinese = Style("【" + keyword.Chinese + "】", keyword.Color);
                string english = Style("[" + keyword.English + "]", keyword.Color);
                StyledTokens.Add(chinese);
                StyledTokens.Add(english);
                if (keyword.Buff <= 0) continue;
                BuffIds.Add(chinese, keyword.Buff);
                BuffIds.Add(english, keyword.Buff);
            }
        }

        internal static bool TryBuffId(string markup, out int id) => BuffIds.TryGetValue(markup, out id);
        internal static bool IsStyledToken(string markup) => StyledTokens.Contains(markup);

        private static string Style(string text, string color) => "<color=#" + color + ">" + text + "</color>";

        private static string Format(string text) => Token.Replace(text, match =>
            Colors.TryGetValue(match.Groups["word"].Value, out string color) ? Style(match.Value, color) : match.Value);

        private static void Set(LocalizationKeyData field, string text)
        {
            if (field != null && field.InputText != text) field.InputText = text;
        }

        private const string BladeMark =
            "每层使受到的伤害+2%、闪避与运动各-5。每2层护甲-1。\n" +
            "受到一套完整的近战攻击后，受到（层数+1）÷3点固定法术伤害，向下取整，可被法术减免。\n" +
            "【回合结束时】 层数向下减半，失去的层数转为等量【流血】。\n上限10层，不可驱散。";
        private const string BladeMarkEn =
            "Per stack: damage taken +2%, Dodge and Athletics -5. Armor -1 per 2 stacks.\n" +
            "After a full melee attack, take (stacks + 1) ÷ 3 flat spell damage, rounded down and subject to spell damage reduction.\n" +
            "[Turn End] Halve stacks, rounding down, and gain [Bleed] equal to the stacks lost.\nMax 10 stacks. Cannot be dispelled.";

        private const string Aroma =
            "【行动轮开始时】 不足5层时，每满2层失去1点生命。达到5层时，移除此效果，" +
            "失去「层数×1%最大生命值＋层数」点生命。\n" +
            "受到火焰伤害时触发【粉尘爆炸】，移除此效果，同阵营每人受到2×层数点爆炸伤害。";
        private const string AromaEn =
            "[Action Round Start] Below 5 stacks, lose 1 HP per 2 stacks. At 5 or more, clear all stacks and lose HP equal to the number of stacks plus 1% of Max HP per stack.\n" +
            "Taking fire damage triggers [Dust Explosion] and clears the stacks. Each unit on the same side takes 2 explosion damage per stack.";

        private const string Scent =
            "解除负面状态时获得，取被解除状态的层数（至少1层，至多5层，无上限的状态按5层算）。\n" +
            "每层使意志检定成功区间+5。生命减少时消耗1层，战斗或探索回合结束时层数向下减半。\n" +
            "每次因上述效果减少层数，回复生命与精神各1点。进出副本时清空。";
        private const string ScentEn =
            "When a debuff is removed, gain its stack count (at least 1, at most 5, or 5 for uncapped effects).\n" +
            "Willpower check success range +5 per stack. Lose 1 stack when HP decreases, and halve stacks at the end of a battle or exploration turn, rounding down.\n" +
            "Recover 1 HP and 1 Sanity each time either effect reduces stacks. Clear upon entering or leaving a module.";

        private static readonly (int Id, string Chinese, string English, string Text, string TextEn)[] BuffTexts =
        {
            (ZangHua.MarkBuffId, "剑痕", "Blade Mark", BladeMark, BladeMarkEn),
            (SecretIds.LilyAromaBuff, "百合花芳香", "Lily Aroma", "一朵百合的香气。\n" + Aroma, "The fragrance of a lily.\n" + AromaEn),
            (SecretIds.FlowerScentBuff, "花香", "Floral Scent", "沾在身上的花香。\n" + Scent, "The scent of flowers lingers.\n" + ScentEn),
            (JingJi.ShufuBuffId, "束缚", "Bind",
                "每层速度-10，不会令速度低于10。\n【回合结束时】 清除全部层数。",
                "Speed -10 per stack, to a minimum of 10.\n[Turn End] Clear all stacks."),
            (JingJi.ThornBuffId, "荆棘", "Thorns",
                "缠上伤口的尖刺无声收紧，越是挣扎，扎得越深。\n【行动轮开始时】 移除此效果，并对自身施加等量【束缚】。",
                "The thorns around the wound tighten with every struggle.\n[Action Round Start] Clear all stacks and gain the same number of [Bind] stacks."),
            (JingJi.TargetLockBuffId, "目标锁定", "Target Lock",
                "已经被荆棘盯上了。\n【回合开始时】 施加者对你发动一次武器攻击。\n回合结束、目标死亡或战斗结束时解除。",
                "Thorns has you in its sights.\n[Turn Start] The unit that applied this mark makes one weapon attack against you.\nRemoved at turn end, on the target's death, or at battle end."),
        };

        private static readonly (int Id, string Chinese, string English)[] ItemTexts =
        {
            (880001, "【攻击前】 可用【充能斩】追加1段攻击。\n【命中时】 每段造成伤害时施加1层【剑痕】。目标每有1层【剑痕】，此击伤害+2%。\n装备时，斗殴+10、力量+5、速度-5。见【持握·葬花】。",
                "[Before Attacking] [Charged Slash] may add 1 attack segment.\n[On Hit] Each damaging segment applies 1 [Blade Mark]. This hit deals +2% damage per [Blade Mark] already on the target.\nWhile equipped: Brawl +10, Strength +5, Speed -5. See [Grip: Burial Flower]."),
            (880002, "进入副本自动获得并装备，装备后无法卸下。\n最大生命值+10，探索每回合回复1点精神值。\n战斗中获得【百合未谢】与【法术庇护】。",
                "Automatically obtained and equipped upon entering a module. Cannot be removed.\nMax HP +10. Recover 1 Sanity per exploration turn.\nIn battle, gain [The Lily Unwithered] and [Spell Ward]."),
            (880003, "进入副本自动获得并装备，装备后无法卸下。\n最大生命值+4。\n【回合开始时】 随机吸取1名敌人2点生命，并施加2～3层【百合花芳香】。",
                "Automatically obtained and equipped upon entering a module. Cannot be removed.\nMax HP +4.\n[Turn Start] Drain 2 HP from one random enemy and apply 2–3 stacks of [Lily Aroma]."),
            (880004, "进入副本自动获得并装备，装备后无法卸下。\n魔法值上限+8。\n【回合开始时】 回复2点魔法值。\n【施法后】 对全体敌人追加等同于本次耗魔的法术伤害。见【戒中法术】。",
                "Automatically obtained and equipped upon entering a module. Cannot be removed.\nMax MP +8.\n[Turn Start] Recover 2 MP.\n[After Casting] Deal additional spell damage equal to the MP spent to all enemies. See [Ring Spells]."),
            (880005, "进入副本自动获得并装备，装备后无法卸下。\n体质+10、意志+10。\n【花环守护】压制指定负面状态的效果，每轮开始解除1项并获得【花香】。",
                "Automatically obtained and equipped upon entering a module. Cannot be removed.\nConstitution +10, Willpower +10.\n[Wreath's Protection] suppresses certain debuffs. At round start, remove one and gain [Floral Scent]."),
            (880006, "【命中时】 斗殴命中后触发【三段刺击】，以隐藏敏捷检定决定是否施加【荆棘】。\n装备时，敏捷+5、斗殴+5、速度+20。见【持握·荆棘】。",
                "[On Hit] A successful Brawl attack triggers [Triple Thrust]. A hidden Dexterity check determines whether it applies [Thorns].\nWhile equipped: Dexterity +5, Brawl +5, Speed +20. See [Grip: Thorns]."),
        };

        private static readonly (int Id, string NameEn, string Chinese, string English)[] TermTexts =
        {
            (880001, "Blade Mark", BladeMark, BladeMarkEn),
            (880002, "First Strike",
                "【战斗开始时】 副手持荆棘（含双手）才获得资格。失去条件则本场失效，中途换上也不补发。\n" +
                "每个行动轮先随机给1名敌人施加【目标锁定】，回合开始时对其打1次。此击无需检定、无法闪避（按普通成功）。\n" +
                "只结算武器基础伤害及护甲、减伤和易伤等。命中仍以隐藏敏捷检定决定是否施加【荆棘】。\n" +
                "标记在回合结束、目标死亡或战斗结束时解除。",
                "[Battle Start] Requires Thorns in the off hand, including a two-handed grip. Losing the grip ends eligibility for this battle.\n" +
                "Each action round, apply [Target Lock] to one random enemy and attack them once at turn start. The attack counts as a regular success and cannot be dodged.\n" +
                "Only base weapon damage and modifiers such as armor, reduction, and vulnerability apply. A hidden Dexterity check can still apply [Thorns].\n" +
                "The mark is removed at turn end, on the target's death, or at battle end."),
            (880003, "Grip: Burial Flower",
                "主手时，此武器伤害+1，可用二连斩与横扫。副手时，护甲+2，受到的魔法伤害-1。\n" +
                "另一手空着时视为双手，两侧效果同时生效，此武器施加的负面状态+1层。",
                "Main hand: Weapon damage +1 and access to Double Slash and Sweep. Off hand: Armor +2 and magic damage taken -1.\n" +
                "With the other hand empty, both effects apply and this weapon applies 1 additional debuff stack."),
            (880004, "Grip: Thorns",
                "主手时，此武器伤害+2。副手时，可获得【先发】资格。另一手空着时视为双手，两侧效果同时生效。\n" +
                "速度每高于目标100点，武器伤害+5%。双手每50点一档。",
                "Main hand: Weapon damage +2. Off hand: Eligible for [First Strike]. With the other hand empty, both effects apply.\n" +
                "Weapon damage +5% per 100 Speed above the target, or per 50 Speed with a two-handed grip."),
            (880005, "Thorns",
                "【命中时】 掷1次隐藏敏捷检定。主动攻击成功施加3层，【先发】成功施加1层，大成功额外施加1层。\n" +
                "【下个行动轮开始时】 所有层数转为等量【束缚】。每层速度-10，不会令速度低于10，回合结束时清除。",
                "[On Hit] Roll a hidden Dexterity check. Success applies 3 stacks on an active attack or 1 stack on [First Strike]. A critical success adds 1 stack.\n" +
                "[Next Action Round Start] Convert all stacks to an equal number of [Bind] stacks. Speed -10 per stack, to a minimum of 10. Clears at turn end."),
            (880006, "Target Lock",
                "【先发】的标记。回合开始对目标打1次，回合结束、目标死亡或战斗结束时解除。",
                "The mark applied by [First Strike]. Attack the target once at turn start. The mark clears at turn end, on the target's death, or at battle end."),
            (880007, "Charged Slash",
                "【攻击前】 进行敏捷检定。普通成功消耗2点充能，困难或大成功消耗1点，付得起才追加1段攻击。\n" +
                "始终保留1点充能，用于维持装备。\n【击杀时】 回复1点充能。\n" +
                "【回合开始时】 充能低于5且精神值大于1时，消耗1点精神值回复1点充能。",
                "[Before Attacking] Make a Dexterity check. Regular success costs 2 charge, and hard or critical success costs 1. Add 1 attack segment only when the cost can be paid.\n" +
                "1 charge is reserved to keep the weapon equipped.\n[On Kill] Recover 1 charge.\n" +
                "[Turn Start] If charge is below 5 and Sanity is above 1, spend 1 Sanity to recover 1 charge."),
            (880008, "Triple Thrust",
                "斗殴命中后结算一次总伤害。总伤害尽量均分为3个整数，同时跳出。\n普通、困难、大成功的伤害倍率依次为×0.5、×0.75、×1。",
                "A Brawl hit applies one total damage value displayed as three numbers split as evenly as possible.\nRegular, hard, and critical success deal ×0.5, ×0.75, and ×1 damage respectively."),
            (880009, "The Lily Unwithered",
                "每个副本限1次。战斗中免除一次死亡，生命值变为50%，并获得1回合【伤害免疫】。",
                "Once per module, prevent death in combat, set HP to 50%, and gain [Damage Immunity] for 1 turn."),
            (880010, "Spell Ward", "战斗中免疫1次法术伤害。触发后至少间隔2回合才可再次免疫。",
                "Nullifies one instance of spell damage in combat. Can trigger again after at least 2 turns."),
            (880011, "Lily Aroma", Aroma, AromaEn),
            (880012, "Ring Spells", "装备时习得枯萎术、赤印术、真理之拳与祝福术。",
                "While equipped, grants Withering, Crimson Seal, Fist of Truth, and Blessing."),
            (880013, "Wreath's Protection",
                "【骨折】、【流血】、【中毒】、【燃烧】仍可附加，效果被压制。\n" +
                "【回合开始时】 从【昏迷】、【中毒】、【流血】、【燃烧】、【骨折】、【混乱】、【恐惧】、【弱点暴露】中随机解除1项，按其层数获得【花香】。",
                "[Fracture], [Bleed], [Poison], and [Burn] can still be applied, but their effects are suppressed.\n" +
                "[Turn Start] Remove one random [Coma], [Poison], [Bleed], [Burn], [Fracture], [Confusion], [Fear], or [Exposed Weakness] status and gain [Floral Scent] based on its stacks."),
            (880014, "Floral Scent", Scent, ScentEn),
        };

        internal static void Apply(ResManager res, bool english)
        {
            foreach (var entry in BuffTexts)
            {
#if DEP_CURRENT
                BuffTableData buff = res.Data.BuffFactory?.Find(entry.Id);
#else
                BuffTableData buff = res.BuffFactory?.Find(entry.Id);
#endif
                if (buff == null) continue;
                string name = english ? entry.English : entry.Chinese;
                Set(buff.Name, Style(name, Colors[name]));
                Set(buff.Des, Format(english ? entry.TextEn : entry.Text));
            }
            foreach (var entry in ItemTexts)
            {
#if DEP_CURRENT
                ItemData item = res.Data.ItemFactory?.Find(entry.Id);
#else
                ItemData item = res.ItemFactory?.Find(entry.Id);
#endif
                if (item == null) continue;
                string description = Format(english ? entry.English : entry.Chinese);
                Set(item.ItemEffectDes, description);
                Set(item.EquipmentConfigData?.OverrideDesc, description);
            }
            foreach (var entry in TermTexts)
            {
#if DEP_CURRENT
                TermData term = res.Data.TermFactory?.Find(entry.Id);
#else
                TermData term = res.TermResFactory?.Find(entry.Id);
#endif
                if (term == null) continue;
                // 从现有名称保留主题色，语言切换时恢复原中文。
                string name = english ? entry.NameEn : ChineseNames[entry.NameEn];
                Set(term.Name, Style(name, Colors[name]));
                Set(term.Des, Format(english ? entry.English : entry.Chinese));
            }
        }

    }
}
