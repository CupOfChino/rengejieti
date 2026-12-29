using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using Game;
using Game.SkillData;
using GamePlayEvent;
using MOD;

namespace BusCoop
{
    // 用原版同步的 880901 作为载体。只替换该 BuffData 实例的缓存，不改资源表、网络编号或角色编号。
    internal static class Hearts
    {
        internal const int Id = 880901, Skill = 880904;
        static readonly FieldInfo Cache = typeof(BuffData).GetField("_config", BindingFlags.Instance | BindingFlags.NonPublic);
        static readonly MethodInfo Clone = typeof(object).GetMethod("MemberwiseClone", BindingFlags.NonPublic | BindingFlags.Instance);
        internal static bool Supported => Cache?.FieldType == typeof(BuffTableData) && !Cache.IsInitOnly && Clone != null;
        internal static bool Healthy(BattleRole a) => a?.Data != null && !a.IsDeath && !a.IsRemoved && !a.IsEscape &&
            a.Data.SanState != ESanState.Weak && a.Data.SanState != ESanState.Collapse;

        internal static ChangeAttrData Attribute(ERoleExtraAttribute attr, int amount) => new ChangeAttrData
        {
            IsTrackSource = true, RoleExAttr = new RoleParamVariableData<ERoleExtraAttribute>
                { Type = attr, Value = amount.ToString(CultureInfo.InvariantCulture) }
        };

        internal static int[] Available(int[] data, bool domain)
        {
            if (domain || data.Length == 0) return data;
            var a = (int[])data.Clone();
            foreach (int k in new[] { 15, 19 }) if (Profiles.Preset(a[k])) a[k] = a[k + 1] = 0;
            return a;
        }

        internal static void Bind(BuffData buff, int[] a, Combat owner, string role)
        {
            var original = buff.Config;
            if (!Supported || original?.Id != Id || a.Length is not (Profiles.HeartValues or Profiles.VisualHeart) || original.Events == null)
                throw new InvalidOperationException("心模板不可用");
            var cfg = (BuffTableData)Clone.Invoke(original, null);
            cfg.Des = Description(a);
            cfg.Arrts = new List<ChangeAttrData> { Attribute(ERoleExtraAttribute.Speed, a[0]) };
            if (a[1] > 0) cfg.Arrts.Add(Attribute(ERoleExtraAttribute.AddDamage, a[1]));
            if (a[3] > 0) cfg.Arrts.Add(Attribute(ERoleExtraAttribute.Dodge, a[3]));
            if (a[4] > 0) cfg.Arrts.Add(new ChangeAttrData { IsTrackSource = true,
                RoleAttr = new RoleParamVariableData<EHeroAttribute> { Type = EHeroAttribute.POW,
                    Value = a[4].ToString(CultureInfo.InvariantCulture) } });
            var skills = new[] { EExploreSkill.Occultism, EExploreSkill.Combat, EExploreSkill.LongRange, EExploreSkill.Motion };
            for (int i = 0; i < skills.Length; i++)
                if (a[5 + i] > 0) cfg.Arrts.Add(new ChangeAttrData { IsTrackSource = true,
                    RoleSkill = new RoleParamVariableData<EExploreSkill> { Type = skills[i],
                        Value = a[5 + i].ToString(CultureInfo.InvariantCulture) } });
            cfg.Events = new List<BuffEventData>();
            if (a[2] > 0)
            {
                var armor = new ImmunDamageData { IsOpen = true, ReductionList = new List<DamageReductionData>() };
                foreach (var t in new[] { EDamageType.Ordinary, EDamageType.Explosion, EDamageType.Magic })
                    armor.ReductionList.Add(new DamageReductionData { Type = t, ReduceValue = a[2] });
                Add(cfg, EBuffTriggerType.Stable, new Buff_ImmuneDamageOption { Data = armor });
            }
            for (int i = 9; i <= 12; i++)
            {
                if (a[i] == 0) continue;
                // 369 CalculateDamagePercentChanges 中负数为减伤，正数为易伤。
                Add(cfg, EBuffTriggerType.Stable, new Buff_ChangeAddOrReducePercentOption
                {
                    TargetType = BaseBuffOption.EBuffOptionTargetType.BuffTarget,
                    ChangeType = i >= 11 ? Buff_ChangeAddOrReducePercentOption.EHitType.CauseDamage :
                        Buff_ChangeAddOrReducePercentOption.EHitType.BeDamaged,
                    IsRemove = false, ChangeByValue = false, Percent = (i >= 11 ? a[i] : -a[i]) / 100f,
                    DamageTypes = new List<EDamageType> { i % 2 == 1 ? EDamageType.Ordinary : EDamageType.Magic }
                });
            }

            for (int k = 13; k <= 17; k += 4)
            {
                if (a[k + 2] == 0 || a[k + 3] == 0) continue;
                Add(cfg, Triggers[a[k + 1]], new Extra(owner, role, k, a));
            }
            // 维持费、衰弱/衰竭、死亡及战斗结束均复用此版本原表。移除默认的稳定减免，避免重复叠加。
            cfg.Events.AddRange(original.Events.Where(e => e != null && e.EBuffTrigger != EBuffTriggerType.Stable));
            Cache.SetValue(buff, cfg);
        }

        // 客户端只换这一实例的说明，保留游戏同步来的实际数值，不在客户端挂事件。
        internal static void Explain(BuffData buff, int[] a)
        {
            if (!Supported || buff?.Config?.Id != Id || a.Length is not (Profiles.HeartValues or Profiles.VisualHeart)) return;
            var cfg = (BuffTableData)Clone.Invoke(buff.Config, null);
            cfg.Des = Description(a);
            Cache.SetValue(buff, cfg);
        }

        static LocalizationBuffKeyData Description(int[] a)
        {
            bool en = false;
            try
            {
                var code = Singleton<LocalizationHandler>.HasInstance ? Singleton<LocalizationHandler>.Instance.CurrentLanguageCode : "";
                en = !string.IsNullOrEmpty(code) && !code.StartsWith("zh", StringComparison.OrdinalIgnoreCase);
            }
            catch { }
            var labels = (en ? "Speed|Damage|Damage taken|Dodge|POW|Occultism|Brawl|Shooting|Athletics|Physical damage taken|Magic damage taken|Physical damage dealt|Magic damage dealt" :
                "速度|伤害|受到的伤害|闪避|意志|神秘学|斗殴|射击|运动|受到的物理伤害|受到的魔法伤害|造成的物理伤害|造成的魔法伤害").Split('|');
            var parts = new List<string>();
            for (int i = 0; i <= 12; i++)
                if (a[i] != 0) parts.Add(labels[i] + (i is 2 or 9 or 10 ? "-" : "+") + a[i] + (i >= 9 ? "%" : ""));
            string text = string.Join(en ? ", " : "，", parts);
            var triggers = (en ? "Round start|Round end|On hit|Action start|Action end" :
                "回合开始时|回合结束时|命中时|行动开始时|行动结束时").Split('|');
            var targets = (en ? "Self|All allies|Other allies|One enemy|All enemies" : "自身|全体友方|其他友方|单个敌人|全体敌人").Split('|');
            for (int k = 13; k <= 17; k += 4)
            {
                int type = a[k + 2], count = a[k + 3];
                if (type == 0 || count == 0) continue;
                text += "\n[" + triggers[a[k + 1]] + "] " + targets[a[k]] + " ";
                if (Profiles.Preset(type))
                {
                    int attr = (Contributions.Cause(type) ? 11 : 9) + (Contributions.Magic(type) ? 1 : 0);
                    text += labels[attr] + (Contributions.Sign(type) > 0 ? "+" : "-") + count * 10 + "%";
                }
                else text += (en ? "Status #" : "状态 #") + (type - 100000) + " ×" + count;
            }
            text += en ? "\nCosts 1 SAN each round. Weakness, collapse or battle end removes Shin and restores 5 SAN." :
                "\n每回合开始时消耗1点精神值维持。陷入衰弱、衰竭或战斗结束时解除，恢复5点精神值。";
            return new LocalizationBuffKeyData { InputText = text, TarKey = "", SheetKey = "" };
        }

        static void Add(BuffTableData config, EBuffTriggerType trigger, BaseBuffOption option)
        {
            var e = new BuffEventData { EBuffTrigger = trigger };
            e.Funcs.Add(option);
            config.Events.Add(e);
        }
        static readonly EBuffTriggerType[] Triggers = { EBuffTriggerType.BeforeRoundStart, EBuffTriggerType.RoundEnd,
            EBuffTriggerType.Damage, EBuffTriggerType.ActionStart, EBuffTriggerType.ActionEnd };

        sealed class Extra : BaseBuffOption
        {
            readonly Combat session;
            readonly string actor;
            readonly int k;
            readonly int[] values;
            internal Extra(Combat combat, string role, int index, int[] data)
            {
                session = combat;
                actor = role;
                k = index;
                values = data;
            }
            public override async Task OnAction(BuffData buff, BattleRole target, object[] paramArgs)
            {
                if (!session.CanRun || target?.Key != actor || !Healthy(target) || target.GetBuff(Id) != buff) return;
                try
                {
                    var select = values[k] switch
                    {
                        1 => EBuffOptionTargetType.AllAlly,
                        2 => EBuffOptionTargetType.AllAllyExceptSelfAndBackUp,
                        3 => values[k + 1] == 2 ? EBuffOptionTargetType.BeHitRole : EBuffOptionTargetType.RandomNotDeadEnemy,
                        4 => EBuffOptionTargetType.AllEnemy,
                        _ => EBuffOptionTargetType.BuffTarget
                    };
                    var targets = GetTargets(buff, target, select, new BuffTargetAdditionalData());
                    if (targets == null) return;
                    foreach (var dst in targets.Distinct().ToArray())
                    {
                        if (!session.CanRun || target.GetBuff(Id) != buff) break;
                        if (!session.InBattle(dst)) continue;
                        await session.HeartEffect(target, dst, k, values[k + 2], values[k + 3]);
                    }
                }
                catch (Exception e) { session.Warning("心附加效果", e); }
            }
        }
    }
}
