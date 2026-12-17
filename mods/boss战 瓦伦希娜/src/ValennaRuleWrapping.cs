#if DEP_CURRENT
using System;
using BusCombat;

namespace ValennaBattle
{
    internal static class ValennaRuleWrapping
    {
        private static readonly BusRuleWrapping Wrapping = new BusRuleWrapping(ValennaInlineRules.Slot);
        internal static bool IsMarked(string text) => BusRuleWrapping.IsMarked(text);
        internal static string Unmark(string text) => BusRuleWrapping.Unmark(text);
        internal static string MarkEnglish(string text) => Wrapping.MarkEnglish(text);
        internal static string Wrap(string text, Func<string, int> lines) => Wrapping.Wrap(text, lines);
    }
}
#else
using System;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;

namespace ValennaBattle
{
    internal static class ValennaRuleWrapping
    {
        private const char Open = '\u2063', Close = '\u2064';
        private const string Slot = "<color=#FE02FD01>M</color>\u2060";
        private const string Closing = "，。；：、！？）》】」％%,.;:!?)]";
        private const string Opening = "（《【「(";
        private static readonly Regex Tokens = new Regex(
            @"\u2063(?<quantity>[^\u2064]*)\u2064|(?:" + Slot + @")?<(?<tag>color|size|b|i)(?:=[^>]*)?>.*?</\k<tag>>|" +
            @"[+-]?[0-9]+(?:[dD.][0-9]+)?[%％]?|[A-Za-z]+(?:['’-][A-Za-z]+)*|[ \t]+|施加|判定|检定|成功区间|.",
            RegexOptions.Compiled);
        private static readonly Regex NumberUnit = new Regex(
            @"^[+＋−-]?[0-9]+(?:[dD.][0-9]+)?(?:[-~～][0-9]+)?(?:点|层|发|颗|次|段|倍|面|小时|回合|[%％])",
            RegexOptions.Compiled);
        private static readonly Regex EnglishQuantity = new Regex(
            @"(?<![\w#])[+-]?[0-9]+(?:[dD.][0-9]+)?(?:%|[ \t]+(?:(?:" + Slot +
            @")?<color=#[A-Fa-f0-9]+>[A-Za-z][^<>\r\n]*</color>|(?:stacks?|hits?|turns?|rounds?|points?|dice|damage|HP|SP|Sanity|Speed)\b))",
            RegexOptions.Compiled | RegexOptions.IgnoreCase);

        internal static bool IsMarked(string text) => text != null && text.IndexOf(Open) >= 0;
        internal static string Unmark(string text) => text.Replace(Open.ToString(), "").Replace(Close.ToString(), "");
        internal static string MarkEnglish(string text) => IsMarked(text) ? text :
            EnglishQuantity.Replace(text, match => Open + match.Value + Close);

        internal static string Wrap(string text, Func<string, int> lines)
        {
            if (!IsMarked(text)) return text;
            if (lines == null) return Unmark(text);
            string[] paragraphs = text.Split(new[] { '\n' });
            for (int i = 0; i < paragraphs.Length; i++)
                if (IsMarked(paragraphs[i])) paragraphs[i] = WrapParagraph(paragraphs[i], lines);
            return string.Join("\n", paragraphs);
        }

        // 测量完整的候选行。只量到数字时，UGUI 仍可能在补上后半句以后退回到前面的空格。
        private static string WrapParagraph(string paragraph, Func<string, int> lines)
        {
            string plain = Unmark(paragraph);
            if (lines(plain) <= 1) return plain;

            var words = new List<string>();
            string opening = "";
            foreach (Match match in Tokens.Matches(paragraph))
            {
                string word = match.Groups["quantity"].Success ? match.Groups["quantity"].Value : Unmark(match.Value);
                if (word.Length == 0) continue;
                if (word.Length == 1 && Opening.IndexOf(word[0]) >= 0) { opening += word; continue; }
                if (word.Length == 1 && Closing.IndexOf(word[0]) >= 0 && words.Count > 0)
                {
                    words[words.Count - 1] += word;
                    continue;
                }
                if (match.Groups["quantity"].Success)
                {
                    // 「2层」可以留在行尾；下行的图标与「决斗高潮」仍是一个词。
                    Match count = NumberUnit.Match(word);
                    if (count.Success && count.Length < word.Length && word[count.Length] == '<')
                    {
                        words.Add(opening + count.Value);
                        opening = "";
                        word = word.Substring(count.Length);
                    }
                }
                words.Add(opening + word);
                opening = "";
            }
            if (opening.Length > 0) words.Add(opening);

            string content = string.Concat(words);
            var offsets = new int[words.Count + 1];
            for (int i = 0; i < words.Count; i++) offsets[i + 1] = offsets[i] + words[i].Length;
            var result = new StringBuilder(content.Length);
            for (int start = 0; start < words.Count;)
            {
                while (start < words.Count && string.IsNullOrWhiteSpace(words[start])) start++;
                if (start == words.Count) break;
                // 二分找当前行能容纳的最后一个完整词。行窄于单个词时由 UGUI 排该词。
                int low = start + 1, high = words.Count;
                while (low < high)
                {
                    int end = low + (high - low + 1) / 2;
                    string probe = content.Substring(offsets[start], offsets[end] - offsets[start]).TrimEnd(' ', '\t');
                    if (lines(probe) <= 1) low = end;
                    else high = end - 1;
                }
                if (result.Length > 0) result.Append('\n');
                result.Append(content.Substring(offsets[start], offsets[low] - offsets[start]).TrimEnd(' ', '\t'));
                start = low;
            }
            return result.ToString();
        }
    }
}
#endif
