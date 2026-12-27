using System;
using System.Collections.Generic;
using UnityEngine;

namespace BusCombat
{
    public enum SkillSin { Normal, Wrath, Lust, Sloth, Gluttony, Gloom, Pride, Envy }

    public sealed partial class BusProfile
    {
        // 只登记罪孽或颜色不会将防御技加入 Skills 攻击名单。
        public readonly Dictionary<int, SkillSin> SkillSins = new();
    }

    public static partial class BusApi
    {
        // 按 SkillSin 顺序。预设取本地 Wiki 技能名条，亮色仅用于识别已有的拼点预览配色。
        private static readonly (Color32 preset, Color32 bright)[] SinPalette =
        {
            (Rgb(0xA16A3B), Rgb(0xB38455)), // 常规
            (Rgb(0xA0392B), Rgb(0xF32932)), // 暴怒
            (Rgb(0xBB521F), Rgb(0xFF7919)), // 色欲
            (Rgb(0xC9A424), Rgb(0xFFC520)), // 怠惰
            (Rgb(0x849A30), Rgb(0x8ACF24)), // 暴食
            (Rgb(0x40A1B5), Rgb(0x20BEDC)), // 忧郁
            (Rgb(0x305E87), Rgb(0x3975FA)), // 傲慢
            (Rgb(0x6E4D7E), Rgb(0xAD4FDA))  // 嫉妒
        };

        private static Color32 Rgb(int rgb) =>
            new Color32((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, 255);

        public static Color32 SinColor(SkillSin sin)
        {
            if ((uint)sin >= SinPalette.Length) throw new ArgumentOutOfRangeException(nameof(sin));
            return SinPalette[(int)sin].preset;
        }

        private static SkillSin InferSin(Color32 color)
        {
            if (color.r == color.g && color.g == color.b) return SkillSin.Normal;
            int Distance(Color32 sample)
            {
                int r = sample.r - color.r, g = sample.g - color.g, b = sample.b - color.b;
                return r * r + g * g + b * b;
            }
            int best = int.MaxValue;
            SkillSin result = SkillSin.Normal;
            for (int i = 0; i < SinPalette.Length; i++)
            {
                var swatch = SinPalette[i];
                int distance = Math.Min(Distance(swatch.preset), Distance(swatch.bright));
                if (distance >= best) continue;
                best = distance;
                result = (SkillSin)i;
            }
            return result;
        }

        // 只补齐框架持有的快照。警告等级和硬币都不参与选色。
        private static void CopySkillStyle(BusProfile source, BusProfile target, int id)
        {
            bool custom = source.SkillColors.TryGetValue(id, out var color);
            if (!source.SkillSins.TryGetValue(id, out var sin))
                sin = custom ? InferSin(color) : SkillSin.Normal;
            Color32 preset = SinColor(sin);
            target.SkillSins.Add(id, sin);
            target.SkillColors.Add(id, custom ? color : preset);
        }

        /// <summary>读取已登记或由手填色推定的罪孽。未登记返回 false。</summary>
        public static bool TrySkillSin(int id, out SkillSin sin)
        {
            sin = default;
            return SkillOwners.TryGetValue(id, out var profile) && profile.SkillSins.TryGetValue(id, out sin);
        }

        /// <summary>技能列表、行动槽和自绘 UI 共用的边框色。未登记返回 false。</summary>
        public static bool TrySkillColor(int id, out Color32 color)
        {
            color = default;
            return SkillOwners.TryGetValue(id, out var profile) && profile.SkillColors.TryGetValue(id, out color);
        }
    }
}
