using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using BepInEx;
using Game;
using HarmonyLib;
using UnityEngine.UI;
using UnityEngine;
using Game.SkillData;

namespace BusCombat
{
    [BepInPlugin(Id, "巴士战斗框架", Version)]
    public sealed class BusPlugin : BaseUnityPlugin
    {
        public const string Id = "ttrpg.bus-combat";
        public const string Version = "0.3.2";
        internal static string Root;
        private static BusPlugin _instance;
        internal static void LogError(string message) => _instance?.Logger.LogError(message);
        private void Update()=>BattleInspection.Update();
        private void LateUpdate()=>BattleInspection.LateUpdate();
        private void OnDisable()=>BattleInspection.Reset();
        private void OnDestroy()=>NextRoundBuffs.DisconnectHudMark();
        private void Start()
        {
            try { NextRoundBuffs.ConnectHudMark(); }
            catch (Exception ex) { LogError("战斗标记显示接口未接入 " + ex); }
#if DEP_CURRENT
            try { BusActionWarning.Connect(); }
            catch (Exception ex) { LogError("多槽警示接口未接入 " + ex); }
#endif
            try { LucioCompatibility.Connect(); }
            catch (Exception ex) { LogError("卢西奥可选兼容接口未接入 " + ex); }
        }
        private void Awake()
        {
            _instance = this;
            Root = Directory.GetParent(Path.GetDirectoryName(Info.Location)).FullName;
            var patcher = new Harmony(Id);
            try
            {
                patcher.PatchAll(typeof(BusPlugin).Assembly);
                if (Singleton<LocalizationHandler>.HasInstance &&
                    Singleton<LocalizationHandler>.Instance.Data?.LocalizationMaps?.Count > 0)
                    StatusText.Register(Singleton<LocalizationHandler>.Instance);
                Logger.LogInfo($"巴士战斗框架已加载，共 {patcher.GetPatchedMethods().Count()} 个挂载点");
            }
            catch (Exception error)
            {
                patcher.UnpatchSelf();
                Logger.LogError(error);
                throw;
            }
        }
    }

    #if DEP_CURRENT
    // 只旁听原版 Task。接口检查也必须看得到这些声明，否则工坊构建会缺少对应目标。
    [HarmonyPatch(typeof(UIInterludePanel), "Open")]
    internal static class InterludeOpen
    {
        private static void Prefix(out long __state)
        {
#if BUS_GAMEPLAY
            __state = Gameplay.InterludeWork.Begin("Open");
#else
            __state = 0;
#endif
        }
        private static void Postfix(long __state, System.Threading.Tasks.Task __result)
        {
#if BUS_GAMEPLAY
            Gameplay.InterludeWork.Observe("Open", __state, __result);
#endif
        }
    }

    [HarmonyPatch(typeof(InterludeControl), "Init")]
    internal static class InterludeInit
    {
        private static void Prefix(out long __state)
        {
#if BUS_GAMEPLAY
            __state = Gameplay.InterludeWork.Begin("Init");
#else
            __state = 0;
#endif
        }
        private static void Postfix(long __state, System.Threading.Tasks.Task __result)
        {
#if BUS_GAMEPLAY
            Gameplay.InterludeWork.Observe("Init", __state, __result);
#endif
        }
    }

    [HarmonyPatch(typeof(InterludeControl), "LoadAllInterludeData")]
    internal static class InterludeLoadAllInterludeData
    {
        private static bool Prefix(out long __state, ref System.Threading.Tasks.Task __result)
        {
#if BUS_GAMEPLAY
            __state = Gameplay.InterludeWork.Begin("LoadAllInterludeData");
            if (!Gameplay.InterludeWork.CanLoadNow(ref __result))
            {
                __state = 0; // 预读收束后再次进入，原版实际读表只测一次。
                return false;
            }
#else
            __state = 0;
#endif
            return true;
        }
        private static void Postfix(long __state, System.Threading.Tasks.Task __result)
        {
#if BUS_GAMEPLAY
            Gameplay.InterludeWork.Observe("LoadAllInterludeData", __state, __result);
#endif
        }
    }

    [HarmonyPatch(typeof(UIInterludePanel), "FreshLibRole")]
    internal static class InterludeFreshLibRole
    {
        private static void Prefix(out long __state)
        {
#if BUS_GAMEPLAY
            __state = Gameplay.InterludeWork.Begin("FreshLibRole");
#else
            __state = 0;
#endif
        }
        private static void Postfix(long __state, System.Threading.Tasks.Task __result)
        {
#if BUS_GAMEPLAY
            Gameplay.InterludeWork.Observe("FreshLibRole", __state, __result);
#endif
        }
    }

    [HarmonyPatch(typeof(UIInterludePanel), "UpdateVacationInfo")]
    internal static class InterludeUpdateVacationInfo
    {
        private static void Prefix(out long __state)
        {
#if BUS_GAMEPLAY
            __state = Gameplay.InterludeWork.Begin("UpdateVacationInfo");
#else
            __state = 0;
#endif
        }
        private static void Postfix(long __state, System.Threading.Tasks.Task __result)
        {
#if BUS_GAMEPLAY
            Gameplay.InterludeWork.Observe("UpdateVacationInfo", __state, __result);
#endif
        }
    }

    // 两场接待的多段命中会重复走同一条原生表现路径。只处理这两个房间，保留报错和警告。
    internal static class ReceptionPresentation
    {
        private static bool InReception => BattleHelper.Record?.ModuleInfo?.ModuleKey is "VALENNABOSS" or "RIENBOSS";

        [HarmonyPatch(typeof(GameplayPresentationSync), nameof(GameplayPresentationSync.PlayRolePathFx))]
        private static class EmptyEquipmentImpact
        {
            private static void Prefix(ref string __1)
            {
                // 空装备特效在正式版会被补成目录前缀，不要逐段申请不存在的资源。
                if (__1 == "Effect/" && InReception) __1 = string.Empty;
            }
        }

        [HarmonyPatch(typeof(GameHelper), nameof(GameHelper.MyDebug))]
        private static class CombatNumbers
        {
            private static bool Prefix(string __0, int __1)
            {
                if (__1 != 5 || __0 == null || !InReception) return true;
                if (!(__0.Contains("伤害") || __0.Contains("骰") ||
                      __0.StartsWith("最终检定值", StringComparison.Ordinal) ||
                      (__0.StartsWith("-----", StringComparison.Ordinal) && __0.Contains("后血量")))) return true;
                // 保留原文与颜色，只省略常规结算日志的异步调用栈。
                Debug.LogFormat(LogType.Log, LogOption.NoStacktrace, null, "<color=#FF0000>{0}</color>", __0);
                return false;
            }
        }
    }
    #endif

    // 配置在注册时复制。允许同一个数字分别用于技能和特质。
    public sealed partial class BusProfile
    {
        public readonly Dictionary<int, int> Skills = new();
        public readonly Dictionary<int, Color32> SkillColors = new();
        public readonly Dictionary<int, int> Traits = new();
        // 图标由提供方持有，注册期间保持有效。警告等级仍决定是否显示警戒带。
        public readonly Dictionary<int, (Color32 color, Sprite icon)> TraitBadges = new();
        public readonly Dictionary<int, Deck> Hands = new();
        internal readonly Dictionary<int, Func<BattleRole, bool>> HandBindings = new();
        /// 让符合条件的其他友方实例复用本配置中的牌组。已有编号牌组优先。
        public void BindHand(int deckRoleId, Func<BattleRole, bool> matches)
        {
            if (deckRoleId <= 0) throw new ArgumentOutOfRangeException(nameof(deckRoleId));
            HandBindings.Add(deckRoleId, matches ?? throw new ArgumentNullException(nameof(matches)));
        }
        public readonly HashSet<int> MeterActors = new();
        // 参数依次为承受者、状态 ID、当前结算量。只改本次效果，不改变层数及消耗。
        public Func<BattleRole,int,int,int> StatusImpact;
        /// 独立牌组手动重复。参数为角色、技能编号、是否绑定选牌。未接管返回 null。
        public Func<BattleRole,int,bool,bool?> RepeatCard;
        internal static int Impact(BattleRole target,int id,int value){
            foreach(var p in BusApi.Profiles){
                if(p.StatusImpact==null)continue;
                try{value=Math.Max(0,p.StatusImpact(target,id,value));}
                catch(Exception ex){BusPlugin.LogError("状态结算 "+ex);}
            }
            return value;
        }
    }

    public sealed class Deck
    {
        public Func<BattleRole, bool> Eligible;
        public Func<int, int, IReadOnlyList<int>, int> Pick;
        // 在抽走基础牌后决定同档变体。只接受该组显式登记过的 ID。
        public readonly Dictionary<int,int[]> Variants = new();
        public readonly int HandSize;
        public readonly List<int> Cards = new();
        public Deck(int handSize = 3) { HandSize = handSize; }
        public Deck Add(int skillId, int copies = 1)
        {
            if (skillId <= 0 || copies <= 0 || copies > 256 - Cards.Count)
                throw new ArgumentOutOfRangeException(nameof(copies), "牌的编号和份数须为正，单组最多 256 张。");
            for (int i = 0; i < copies; i++) Cards.Add(skillId);
            return this;
        }
        internal Deck Copy()
        {
            if (HandSize < 1 || HandSize > Cards.Count || Cards.Count > 256 || Cards.Any(i => i <= 0))
                throw new ArgumentException("请检查手牌数、牌堆张数和技能编号。");
            var deck = new Deck(HandSize) { Pick = Pick, Eligible = Eligible };
            foreach (var pair in Variants)
            {
                if (!Cards.Contains(pair.Key) || pair.Value == null || pair.Value.Length == 0 || pair.Value.Any(i => i <= 0))
                    throw new ArgumentException("变体必须对应有效的基础牌。");
                deck.Variants.Add(pair.Key, (int[])pair.Value.Clone());
            }
            deck.Cards.AddRange(Cards);
            return deck;
        }
    }

    public static partial class BusApi
    {
        static partial void CopyClash(BusProfile config, BusProfile profile);
        private sealed class Registration : IDisposable
        {
            internal readonly string Owner;
            internal readonly BusProfile Profile;
            internal Registration(string owner, BusProfile profile) { Owner = owner; Profile = profile; }
            public void Dispose()
            {
                if (!All.TryGetValue(Owner, out var current) || current != this) return;
                All.Remove(Owner);
                foreach (var id in Profile.Hands.Keys) Decks.Remove(id);
                foreach (var id in Profile.SkillColors.Keys) SkillOwners.Remove(id);
                foreach (var id in Profile.Traits.Keys) Traits.Remove(id);
                foreach (var id in Profile.MeterActors) Meters.Remove(id);
            }
        }

        private static readonly Dictionary<string, Registration> All = new(StringComparer.OrdinalIgnoreCase);
        private static readonly Dictionary<int, Deck> Decks = new();
        // 每个登记的技能都有一套完整显示配置，只有显式填写 Skills 的编号参与攻击判定。
        private static readonly Dictionary<int, BusProfile> SkillOwners = new();
        private static readonly Dictionary<int, int> Traits = new();
        private static readonly HashSet<int> Meters = new();

        // 原生行动格和多行动槽走同一个回调。清空或复用图标时 skill 可为空。
        public static event Action<Image, BattleRole, BattleSkillData> ActionIconChanged;
        internal static void RefreshIcon(Image icon, BattleRole role, BattleSkillData skill)
        {
            if (icon == null || ActionIconChanged == null) return;
            try { ActionIconChanged(icon, role, skill); }
            catch (Exception error) { BusPlugin.LogError(error.ToString()); }
        }

        public static IDisposable Register(string owner, BusProfile config)
        {
            if (string.IsNullOrWhiteSpace(owner) || owner != owner.Trim() || All.ContainsKey(owner))
                throw new ArgumentException("作者插件 GUID 为空、含首尾空格或已注册。", nameof(owner));
            if (config == null) throw new ArgumentNullException(nameof(config));
            var profile = new BusProfile();
            void Check(int id, bool duplicate, string category)
            {
                if (id <= 0 || duplicate) throw new ArgumentException($"{owner} 的{category}编号 {id} 非法或已被注册。");
            }
            int CheckedLevel(int level)
            {
                if (level < 0 || level > 3) throw new ArgumentException("警告等级须为 0、1、2 或 3。");
                return level;
            }
            var skillIds = new HashSet<int>(config.Skills.Keys);
            skillIds.UnionWith(config.SkillSins.Keys);
            skillIds.UnionWith(config.SkillColors.Keys);
            foreach (var id in skillIds)
            {
                Check(id, SkillOwners.ContainsKey(id), "技能");
                if (config.Skills.TryGetValue(id, out int level)) profile.Skills.Add(id, CheckedLevel(level));
                CopySkillStyle(config, profile, id);
            }
            foreach (var pair in config.Traits)
            {
                Check(pair.Key, Traits.ContainsKey(pair.Key), "特质");
                profile.Traits.Add(pair.Key, CheckedLevel(pair.Value));
            }
            foreach (var pair in config.TraitBadges)
            {
                if (!profile.Traits.TryGetValue(pair.Key, out int level) || level == 0)
                    throw new ArgumentException("请先登记对应的特质警告");
                profile.TraitBadges.Add(pair.Key, pair.Value);
            }
            foreach (var pair in config.Hands)
            {
                Check(pair.Key, Decks.ContainsKey(pair.Key), "牌组角色");
                profile.Hands.Add(pair.Key, pair.Value?.Copy() ?? throw new ArgumentException("牌组为空"));
            }
            foreach (var pair in config.HandBindings)
            {
                if (!profile.Hands.ContainsKey(pair.Key))
                    throw new ArgumentException($"{owner} 的实例绑定需要本配置的牌组 {pair.Key}");
                profile.BindHand(pair.Key, pair.Value);
            }
            foreach (var id in config.MeterActors)
            {
                Check(id, Meters.Contains(id), "混乱条角色");
                profile.MeterActors.Add(id);
            }
            profile.DamageBonus = config.DamageBonus;
            profile.BeforeReduction = config.BeforeReduction;
            profile.StatusImpact = config.StatusImpact;
            profile.RepeatCard = config.RepeatCard;
#if DEP_CURRENT
            CopyClash(config, profile);
            profile.SkillFrameVisible = config.SkillFrameVisible;
            profile.SkillFramesOnly = config.SkillFramesOnly;
#endif
            CopyRules(config, profile);
            var handle = new Registration(owner, profile);
            All.Add(owner, handle);
            foreach (var pair in profile.Hands) Decks.Add(pair.Key, pair.Value);
            foreach (var id in profile.SkillColors.Keys) SkillOwners.Add(id, profile);
            foreach (var pair in profile.Traits) Traits.Add(pair.Key, pair.Value);
            Meters.UnionWith(profile.MeterActors);
            return handle;
        }

        public static int SkillLevel(int id) => SkillOwners.TryGetValue(id, out var profile) &&
            profile.Skills.TryGetValue(id, out int level) ? level : 0;
        public static int TraitLevel(int id) => Traits.TryGetValue(id, out int level) ? level : 0;
        internal static (Color32 color, Sprite icon) TraitBadge(int id)
        {
            foreach (var registration in All.Values)
                if (registration.Profile.TraitBadges.TryGetValue(id, out var art)) return art;
            return default;
        }
        internal static bool AttackSkill(int id)
        {
            if (!SkillOwners.TryGetValue(id, out var profile) || !profile.Skills.ContainsKey(id)) return false;
#if DEP_CURRENT
            if (profile.SkillFramesOnly) return false;
#endif
            return true;
        }
        internal static bool ShowMeter(BattleRole actor) => actor?.Data != null && Meters.Contains(actor.Data.ConfigId);
        internal static Deck For(BattleRole actor)
        {
            if (actor?.Data == null) return null;
            try
            {
                if (!Decks.TryGetValue(actor.Data.ConfigId, out var deck))
                {
                    // 只复用注册时复制的牌组，避免每次打开菜单时重新发牌。
                    foreach (var entry in All.Values)
                    foreach (var binding in entry.Profile.HandBindings)
                    {
                        if (!binding.Value(actor)) continue;
                        if (deck != null)
                        {
                            BusPlugin.LogError("多套手牌同时匹配同一角色，保留原攻击菜单");
                            return null;
                        }
                        deck = entry.Profile.Hands[binding.Key];
                    }
                }
                return deck?.Eligible?.Invoke(actor) == false ? null : deck;
            }
            catch (Exception ex) { BusPlugin.LogError("手牌条件 " + ex); return null; }
        }
        public static string Buff(int id, string label)
        {
            if (id <= 0) throw new ArgumentOutOfRangeException(nameof(id));
            return "[[buff:" + id + "]]" + label;
        }
        public static void Decorate(Text text) => BusInlineRules.Attach(text);
    }
}
