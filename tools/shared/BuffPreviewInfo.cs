using System;
using System.Collections.Generic;
using Game;
using MOD;

namespace DepersonalModUI
{
    internal readonly struct BuffPreviewInfo
    {
        internal readonly string Summary;
        internal readonly string Description;

        internal BuffPreviewInfo(string summary, string description)
        {
            Summary = summary;
            Description = description;
        }

        internal static BuffPreviewInfo Classified(EBuffEffectType type, string description,
            Func<string, string, string> text, string lifecycle)
        {
            string summary = Classification(type, text);
            if (!string.IsNullOrEmpty(lifecycle))
            {
                summary += "\n" + lifecycle;
            }
            return new BuffPreviewInfo(summary, description);
        }

        internal static BuffPreviewInfo FromStatus(BuffTableData config, Func<string, string, string> text,
            string sourceRemoval)
        {
            string summary = Classification(config != null ? config.BuffEffectType : EBuffEffectType.None, text);
            if (config != null && config.Duration > 0)
            {
                summary += "  ·  " + text("持续 " + config.Duration + " 回合",
                    "Duration: " + config.Duration + (config.Duration == 1 ? " round" : " rounds"));
            }

            List<string> lifecycle = new List<string>();
            if (config != null)
            {
                CollectRemoval(config, text, lifecycle);
                if (config.IsDeathClear)
                {
                    AddUnique(lifecycle, text("倒下时解除", "Removed on defeat"));
                }
                AddUnique(lifecycle, sourceRemoval);
            }

            if (lifecycle.Count > 0)
            {
                summary += "\n" + string.Join("\n", lifecycle);
            }
            string description = ReadGameText(config?.Des, text("暂无效果说明", "No effect description available"));
            return new BuffPreviewInfo(summary, description);
        }

        private static string Classification(EBuffEffectType type, Func<string, string, string> text)
        {
            switch (type)
            {
                case EBuffEffectType.Positive:
                    return "<color=#ADD59D>" + text("增益（Buff）", "Buff") + "</color>";
                case EBuffEffectType.Negative:
                    return "<color=#FFAC99>" + text("减益（Debuff）", "Debuff") + "</color>";
                case EBuffEffectType.Neutral:
                    return text("中性状态", "Neutral status");
                default:
                    return text("未标明类型", "Unclassified status");
            }
        }

        internal static string ReadGameText(LocalizationKeyData value, string fallback)
        {
            if (value != null)
            {
                try
                {
                    string localized = value.GetValue();
                    if (!string.IsNullOrWhiteSpace(localized) && localized != value.TargetKey)
                    {
                        return localized.Trim();
                    }
                }
                catch (Exception)
                {
                    // 本地化读取失败时仍可使用作者填写的原文。
                }

                if (!string.IsNullOrWhiteSpace(value.InputText))
                {
                    return value.InputText.Trim();
                }
            }
            return fallback;
        }

        private static void CollectRemoval(BuffTableData config, Func<string, string, string> text,
            List<string> lifecycle)
        {
            if (config.Events == null)
            {
                return;
            }

            foreach (BuffEventData buffEvent in config.Events)
            {
                if (buffEvent == null || buffEvent.Funcs == null)
                {
                    continue;
                }

                bool conditional = (buffEvent.Checks != null && buffEvent.Checks.Count > 0) ||
                    (buffEvent.EBuffTrigger == EBuffTriggerType.AfterDiceCheck &&
                        buffEvent.DiceCheckElements != null && buffEvent.DiceCheckElements.Count > 0);
                string trigger = TriggerLabel(buffEvent.EBuffTrigger, text);
                string when = conditional
                    ? trigger + text("若满足条件则", " if conditions are met")
                    : trigger;
                foreach (BaseBuffOption option in buffEvent.Funcs)
                {
                    Buff_BuffChangeOption remove = option as Buff_BuffChangeOption;
                    if (remove != null && remove.ChangeType == EAddChangeMode.Remove &&
                        remove.TargetType == BaseBuffOption.EBuffOptionTargetType.BuffTarget &&
                        (remove.IsSelf || remove.BuffId == config.Id))
                    {
                        AddUnique(lifecycle, text(when + "解除", "Removed " + when));
                        continue;
                    }

                    Buff_BuffLayerOption layer = option as Buff_BuffLayerOption;
                    int change;
                    if (layer != null && !layer.ChangeToSpecLayer &&
                        (layer.IsSelf || (layer.BuffId == config.Id &&
                            layer.TargetType == BaseBuffOption.EBuffOptionTargetType.BuffTarget)) &&
                        layer.LayerCount != null && int.TryParse(layer.LayerCount.Value, out change) && change < 0)
                    {
                        long lost = -(long)change;
                        string firstRound = layer.IgnoreLayerChangeOnFirstRound
                            ? text("（首回合除外）", " (except on the first round)") : "";
                        AddUnique(lifecycle, text(when + "减少 " + lost + " 层" + firstRound + "，降至 0 层解除",
                            "Loses " + lost + (lost == 1 ? " stack " : " stacks ") + when + firstRound +
                            ". Removed at 0 stacks."));
                    }
                }
            }
        }

        private static string TriggerLabel(EBuffTriggerType trigger, Func<string, string, string> text)
        {
            switch (trigger)
            {
                case EBuffTriggerType.RoundStart: return text("回合开始时", "at round start");
                case EBuffTriggerType.BeforeRoundStart: return text("回合开始前", "before round start");
                case EBuffTriggerType.RoundEnd: return text("回合结束时", "at round end");
                case EBuffTriggerType.BattleEnd: return text("战斗结束时", "at battle end");
                case EBuffTriggerType.ActionStart: return text("行动开始时", "at action start");
                case EBuffTriggerType.ActionEnd: return text("行动结束时", "at action end");
                case EBuffTriggerType.Damage: return text("攻击命中时", "on a successful hit");
                case EBuffTriggerType.BeHit: return text("受击时", "when hit");
                case EBuffTriggerType.Death: return text("倒下时", "on defeat");
                case EBuffTriggerType.AfterDiceCheck: return text("检定结束后", "after a check");
                case EBuffTriggerType.SanStateChange: return text("精神状态变化时", "when mental state changes");
                default: return text("触发对应状态事件时", "when its status event triggers");
            }
        }

        private static void AddUnique(List<string> lines, string line)
        {
            if (!string.IsNullOrEmpty(line) && !lines.Contains(line))
            {
                lines.Add(line);
            }
        }
    }
}
