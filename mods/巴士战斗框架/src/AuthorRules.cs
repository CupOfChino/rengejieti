using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Game;
using Game.SkillData;
using GamePlayEvent;
using HarmonyLib;
using MOD;

namespace BusCombat
{
    [Flags]
    public enum SkillTag { None = 0, Support = 1, Ultimate = 2, NoSupport = 4 }

    public sealed class TraitPage
    {
        public readonly HashSet<int> Terms = new();
        public readonly HashSet<int> ClickOnly = new();
    }

    public sealed partial class BusProfile
    {
        public readonly Dictionary<int, SkillTag> SkillTags = new();
        public readonly Dictionary<int, Func<SupportContext, Task>> SupportSkills = new();
        public readonly Dictionary<int, int> SupportBindings = new();
        public readonly Dictionary<int, TraitPage> TraitPages = new();
        public readonly Dictionary<string, string[]> ProfessionTags = new(StringComparer.Ordinal);
        internal readonly HashSet<(int partner, int item)> FixedPartnerMythicals = new();
        internal readonly List<(int trait, EBuffTriggerType trigger, Delegate key, Func<BattleRole, object[], Task> run)> Rules = new();

        // 只限制大厅伙伴页的编辑。物品编号取神话配置的 Index，不取实物 ItemId。
        public void LockPartnerMythicalItem(int partnerId, int mythicalId)
        {
            if (partnerId <= 0) throw new ArgumentOutOfRangeException(nameof(partnerId));
            if (mythicalId <= 0) throw new ArgumentOutOfRangeException(nameof(mythicalId));
            FixedPartnerMythicals.Add((partnerId, mythicalId));
        }

        public void OnTrait(int id, EBuffTriggerType trigger, Func<BattleRole, object[], Task> handler)
        {
            if (id <= 0 || handler == null) throw new ArgumentException("需要特质编号和回调");
            Rules.Add((id, trigger, handler, handler));
        }

        public void OnBuffGained(int trait, int buff, Func<BattleRole, Task> handler, bool onBattleStart = false)
        {
            if (trait <= 0 || buff <= 0 || handler == null) throw new ArgumentException("需要状态编号和回调");
            Task Apply(BattleRole role) => role.GetBuff(buff) is { DisableBuff:false } ? handler(role) : Task.CompletedTask;
            // 两个入口属于同一个获得规则。开战回调引发的同状态获得不能再进入一次。
            Rules.Add((trait, EBuffTriggerType.BuffChanged, handler, (role, args) =>
                args.Length >= 2 && args[0] is int id && id == buff && args[1] is true ? Apply(role) : Task.CompletedTask));
            if (onBattleStart) Rules.Add((trait, EBuffTriggerType.BattleStart, handler, (role, _) => Apply(role)));
        }
    }

    public static partial class BusApi
    {
        internal static IEnumerable<BusProfile> Profiles => All.Values.Select(item => item.Profile);

        // 和牌组共用一个注册句柄。先复制及检查全部项目，失败时不发布任何一项。
        private static void CopyRules(BusProfile config, BusProfile profile)
        {
            foreach (var p in config.SkillTags)
            {
                if (p.Key <= 0 || (p.Value & ~(SkillTag.Support | SkillTag.Ultimate | SkillTag.NoSupport)) != 0)
                    throw new ArgumentException("技能编号或标签无效");
                profile.SkillTags.Add(p.Key, p.Value);
            }
            foreach (var p in config.SupportSkills)
            {
                if (p.Key <= 0 || p.Value == null || Profiles.Any(x => x.SupportSkills.ContainsKey(p.Key)))
                    throw new ArgumentException("援护技能配置无效或重复 " + p.Key);
                profile.SupportSkills.Add(p.Key, p.Value);
                profile.SkillTags.TryGetValue(p.Key, out var tags);
                profile.SkillTags[p.Key] = tags | SkillTag.Support;
            }
            foreach (var p in config.SupportBindings)
            {
                if (p.Key <= 0 || !profile.SupportSkills.ContainsKey(p.Value) ||
                    Profiles.Any(x => x.SupportBindings.ContainsKey(p.Key)))
                    throw new ArgumentException("角色援护绑定重复或未登记技能 " + p.Key);
                profile.SupportBindings.Add(p.Key, p.Value);
            }
            foreach (var p in config.TraitPages)
            {
                if (p.Key <= 0 || p.Value == null || Reader(p.Key) != null ||
                    p.Value.Terms.Any(id => id <= 0) || p.Value.ClickOnly.Any(id => id <= 0))
                    throw new ArgumentException("特质阅读页配置无效或重复 " + p.Key);
                var page = new TraitPage();
                page.Terms.UnionWith(p.Value.Terms);
                page.ClickOnly.UnionWith(p.Value.ClickOnly);
                profile.TraitPages.Add(p.Key, page);
            }
            foreach (var p in config.ProfessionTags)
            {
                if (string.IsNullOrWhiteSpace(p.Key) || p.Value == null || p.Value.Length == 0 || p.Value.Any(string.IsNullOrWhiteSpace))
                    throw new ArgumentException("职业和标签不能为空");
                profile.ProfessionTags.Add(p.Key.Trim(), p.Value.Select(s => s.Trim()).Distinct().ToArray());
            }
            profile.FixedPartnerMythicals.UnionWith(config.FixedPartnerMythicals);
            profile.Rules.AddRange(config.Rules);
        }

        public static bool IsPartnerMythicalItemLocked(int partnerId, int mythicalId)
        {
            foreach (var p in Profiles)
                if (p.FixedPartnerMythicals.Contains((partnerId, mythicalId))) return true;
            return false;
        }

        internal static TraitPage Reader(int trait)
        {
            foreach (var p in Profiles) if (p.TraitPages.TryGetValue(trait, out var page)) return page;
            return null;
        }
        public static bool HasTrait(BattleRole role, int id) => role?.Data?.Traits?.Exists(t => t?.Id == id) == true;

        public static bool HasTag(RoleData data, string tag)
        {
            if (data == null || string.IsNullOrWhiteSpace(tag)) return false;
            var tags = data.ConfigData?.CustomTags;
            if (tags?.Contains(tag) == true) return true;
            var name = data.ProfessionName;
            foreach (var p in Profiles)
            {
                if (!p.ProfessionTags.TryGetValue(tag, out var names)) continue;
                if (tags?.Exists(t => names.Contains(t)) == true || names.Contains(name?.InputText?.Trim()) ||
                    (!string.IsNullOrEmpty(name?.TarKey) && names.Contains(name.GetValueByChinese()?.Trim()))) return true;
            }
            return false;
        }

        [HarmonyPatch(typeof(RoleCustomTagCheck), nameof(RoleCustomTagCheck.IsReach))]
        private static class ProfessionCheck
        {
            [HarmonyPriority(Priority.First)]
            static bool Prefix(RoleCustomTagCheck __instance, MOD_Entity_BaseUnit __0, ref bool __result)
            {
                string tag = __instance.CheckTag;
                if (string.IsNullOrEmpty(tag) || !Profiles.Any(p => p.ProfessionTags.ContainsKey(tag))) return true;
                var target = __instance.Target.GetTargetRole(__0);
                var data = target == null ? null : target.GetRoleData();
                __result = data != null && HasTag(data, tag) == __instance.IsExit;
                return false;
            }
        }

        [HarmonyPatch(typeof(BattleRole), nameof(BattleRole.TriggerBuffs), new[] { typeof(EBuffTriggerType), typeof(object[]) })]
        private static class TraitEvents
        {
            // 同一条规则给本角色上状态时可能再次触发 BuffChanged。只阻止当前调用链自身重入。
            private sealed class Call
            {
                internal BattleRole Role;
                internal Delegate Handler;
                internal Call Parent;
            }
            private static readonly AsyncLocal<Call> Active = new();
            static bool Running(BattleRole role, Delegate handler)
            {
                for (var it = Active.Value; it != null; it = it.Parent)
                    if (it.Role == role && it.Handler == handler) return true;
                return false;
            }
            static void Postfix(BattleRole __instance, EBuffTriggerType __0, object[] __1, ref Task __result)
            {
                if (__instance?.Data == null || (!BattleHelper.IsInBattle && __0 != EBuffTriggerType.BattleEnd)) return;
                if (!All.Values.Any(item => item.Profile.Rules.Exists(r => r.trigger == __0))) return;
                foreach (var item in All.Values.ToArray())
                foreach (var rule in item.Profile.Rules)
                {
                    if (rule.trigger != __0 || !HasTrait(__instance, rule.trait)) continue;
                    if (Running(__instance, rule.key)) continue;
                    __result = After(__result, item, __instance, rule.trait, rule.key, rule.run, __1 ?? Array.Empty<object>());
                }
            }
            static async Task After(Task prior, Registration item, BattleRole role, int id, Delegate key, Func<BattleRole,object[],Task> run, object[] args)
            {
                await prior;
                if (!All.TryGetValue(item.Owner, out var current) || current != item || !HasTrait(role, id)) return;
                var previous = Active.Value;
                Active.Value = new Call { Role = role, Handler = key, Parent = previous };
                try { await run(role, args); }
                catch (Exception error) { BusPlugin.LogError($"{item.Owner} 特质 {id} {error}"); }
                finally { Active.Value = previous; }
            }
        }
    }
}
