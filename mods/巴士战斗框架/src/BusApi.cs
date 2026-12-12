using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using BepInEx;
using Game;
using HarmonyLib;
using UnityEngine.UI;

namespace BusCombat
{
    [BepInPlugin(Id, "巴士战斗框架", Version)]
    public sealed class BusPlugin : BaseUnityPlugin
    {
        public const string Id = "ttrpg.bus-combat";
        public const string Version = "0.1.0";
        internal static string Root;
        private static BusPlugin _instance;
        internal static void LogError(string message) => _instance?.Logger.LogError(message);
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

    // 配置在注册时复制。允许同一个数字分别用于技能和特质。
    public sealed class BusProfile
    {
        public readonly Dictionary<int, int> Skills = new();
        public readonly Dictionary<int, int> Traits = new();
        public readonly Dictionary<int, Deck> Hands = new();
        public readonly HashSet<int> MeterActors = new();
    }

    public sealed class Deck
    {
        public Func<BattleRole, bool> Eligible;
        public Func<int, int, IReadOnlyList<int>, int> Pick;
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
            deck.Cards.AddRange(Cards);
            return deck;
        }
    }

    public static class BusApi
    {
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
                foreach (var id in Profile.Skills.Keys) Skills.Remove(id);
                foreach (var id in Profile.Traits.Keys) Traits.Remove(id);
                foreach (var id in Profile.MeterActors) Meters.Remove(id);
            }
        }

        private static readonly Dictionary<string, Registration> All = new(StringComparer.OrdinalIgnoreCase);
        private static readonly Dictionary<int, Deck> Decks = new();
        private static readonly Dictionary<int, int> Skills = new(), Traits = new();
        private static readonly HashSet<int> Meters = new();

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
            void Copy(Dictionary<int,int> values, Dictionary<int,int> existing, Dictionary<int,int> target, string kind)
            {
                foreach (var item in values)
                {
                    Check(item.Key, existing.ContainsKey(item.Key), kind);
                    if (item.Value != 0 && item.Value != 2 && item.Value != 3)
                        throw new ArgumentException("警告等级须为 0、2 或 3。");
                    target.Add(item.Key, item.Value);
                }
            }
            Copy(config.Skills, Skills, profile.Skills, "技能");
            Copy(config.Traits, Traits, profile.Traits, "特质");
            foreach (var pair in config.Hands)
            {
                Check(pair.Key, Decks.ContainsKey(pair.Key), "牌组角色");
                profile.Hands.Add(pair.Key, pair.Value?.Copy() ?? throw new ArgumentException("牌组为空"));
            }
            foreach (var id in config.MeterActors)
            {
                Check(id, Meters.Contains(id), "混乱条角色");
                profile.MeterActors.Add(id);
            }
            var handle = new Registration(owner, profile);
            All.Add(owner, handle);
            foreach (var pair in profile.Hands) Decks.Add(pair.Key, pair.Value);
            foreach (var pair in profile.Skills) Skills.Add(pair.Key, pair.Value);
            foreach (var pair in profile.Traits) Traits.Add(pair.Key, pair.Value);
            Meters.UnionWith(profile.MeterActors);
            return handle;
        }

        public static int SkillLevel(int id) => Skills.TryGetValue(id, out int level) ? level : 0;
        public static int TraitLevel(int id) => Traits.TryGetValue(id, out int level) ? level : 0;
        internal static bool AttackSkill(int id) => Skills.ContainsKey(id);
        internal static bool ShowMeter(BattleRole actor) => actor?.Data != null && Meters.Contains(actor.Data.ConfigId);
        internal static Deck For(BattleRole actor)
        {
            if (actor?.Data == null || !Decks.TryGetValue(actor.Data.ConfigId, out var deck)) return null;
            try { return deck.Eligible?.Invoke(actor) == false ? null : deck; }
            catch (Exception ex) { BusPlugin.LogError(ex.Message); return null; }
        }
        public static string Buff(int id, string label)
        {
            if (id <= 0) throw new ArgumentOutOfRangeException(nameof(id));
            return "[[buff:" + id + "]]" + label;
        }
        public static void Decorate(Text text) => BusInlineRules.Attach(text);
    }
}
