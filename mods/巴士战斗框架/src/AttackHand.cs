using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using MOD;
using BattleSkillEvent;
using Game;
using Game.SkillData;
using HarmonyLib;

namespace BusCombat
{
    // 每个角色实例拥有独立队列。洗牌策略返回牌堆中尚未抽出的索引。
    public sealed class HandState
    {
        private readonly Deck _deck;
        private readonly Random _random;
        private readonly List<int> _pool = new();
        private int? _round;
        internal sealed class Card
        {
            internal readonly int Id;
            internal BattleSkillData Skill;
            internal bool Spent;
            internal Card(int id) => Id = id;
            internal bool Matches(BattleSkillData value) => value != null && ReferenceEquals(value, Skill);
        }
        internal readonly Card[] Slots;
        public int Count => Slots.Length;
        /// 同名技能可占不同手牌位，按实例识别本回合标记。
        public int SlotOf(BattleSkillData skill) => Array.FindIndex(Slots, card => card?.Matches(skill) == true);
        public int SkillId(int slot) => Slots[slot]?.Id ?? 0;
        public bool IsSpent(int slot) => Slots[slot]?.Spent == true;
        public bool Spend(int slot)
        {
            if (slot < 0 || slot >= Count || Slots[slot] == null || Slots[slot].Spent) return false;
            Slots[slot].Spent = true;
            return true;
        }

        public HandState(Deck deck, int? seed = null)
        {
            _deck = deck.Copy();
            _random = new Random(seed ?? Guid.NewGuid().GetHashCode());
            Slots = new Card[deck.HandSize];
        }

        public void BeginRound(int round)
        {
            if (_round == round) return;
            _round = round;
            for (int i = 0; i < Count; i++)
            {
                if (Slots[i] != null && !Slots[i].Spent) continue;
                if (_pool.Count == 0) _pool.AddRange(_deck.Cards);
                int index = -1;
                if (_deck.Pick != null)
                {
                    try { index = _deck.Pick(round, i, _pool.AsReadOnly()); }
                    catch (Exception ex) { BusPlugin.LogError(ex.Message); }
                }
                if (index < 0 || index >= _pool.Count) index = _random.Next(_pool.Count);
                int id = _pool[index];
                if (_deck.Variants.TryGetValue(id, out int[] variants))
                    id = variants[_random.Next(variants.Length)];
                Slots[i] = new Card(id);
                _pool.RemoveAt(index);
            }
        }
    }

    public static class AttackHand
    {
        private static readonly ConditionalWeakTable<BattleFightContent, Dictionary<BattleRole, Entry>> Battles = new();
        private sealed class Entry { internal Deck Deck; internal HandState Hand; }
        public static HandState Get(BattleRole role)
        {
            var deck = BusApi.For(role);
            var fight = BattleHelper.FightContent;
            if (deck == null || role.IsAlly != true || !BattleHelper.IsInBattle || fight == null ||
                fight.IsRestartBattleBreak || fight.IsGiveUpBattleBreak) return null;
            var hands = Battles.GetOrCreateValue(fight);
            if (!hands.TryGetValue(role, out var entry) || entry.Deck != deck)
                hands[role] = entry = new Entry { Deck = deck, Hand = new HandState(deck) };
            entry.Hand.BeginRound(fight.Round);
            return entry.Hand;
        }

        [HarmonyPatch(typeof(UIBattlePanel), "_SetSkillSelectButtonElement")]
        private static class BindAttackMenu
        {
            private static void Prefix(List<SkillInfoElementData> __0, EBattleActionType __1)
            {
                if (__0 != null && __1 == EBattleActionType.Attack) ShowCards(__0, BattleHelper.BattleHeroInfo);
            }
        }

        [HarmonyPatch(typeof(BattleRole), nameof(BattleRole.TriggerBuffs), new[] { typeof(EBuffTriggerType), typeof(object[]) })]
        private static class Deal
        {
            private static void Postfix(BattleRole __instance, EBuffTriggerType __0)
            {
                if (__0 == EBuffTriggerType.BeforeRoundStart) Get(__instance);
            }
        }

        [HarmonyPatch(typeof(BattleFightContent), nameof(BattleFightContent.UninstallOnRestart))]
        private static class Restart
        {
            private static void Prefix(BattleFightContent __instance) => Battles.Remove(__instance);
        }
        [HarmonyPatch(typeof(BattleFightContent), nameof(BattleFightContent.UnInstall))]
        private static class End
        {
            private static void Prefix(BattleFightContent __instance) => Battles.Remove(__instance);
        }

        [HarmonyPatch(typeof(BattleActiveBehaviorData), nameof(BattleActiveBehaviorData.TriggeOptionEffect),
            new[] { typeof(EBattleSkillTrigger), typeof(ParamTransmitionData) })]
        private static class PlayCard
        {
            private static void Prefix(BattleActiveBehaviorData __instance, EBattleSkillTrigger __0)
            {
                if (__0 != EBattleSkillTrigger.ActionStart || __instance.ActionType != EBattleActionType.Attack ||
                    __instance.BattleSkillData == null) return;
                var hand = Get(__instance.Self);
                if (hand != null) hand.Spend(Array.FindIndex(hand.Slots, c => c.Matches(__instance.BattleSkillData)));
            }
        }
        private static bool InSlot(BattleRole actor, HandState.Card card, bool exceptEditing)
        {
            if (actor == null) return false;
            int count = BusActionWarning.GetSlotCount?.Invoke(actor) ?? 1;
            for (int i = 0; i < count; i++)
            {
                var slot = BusActionWarning.GetSlotData?.Invoke(actor, i);
                if (slot != null && (!exceptEditing || slot != actor.CurrentBehaviourData) &&
                    slot.ActionType == EBattleActionType.Attack && card.Matches(slot.BattleSkillData) && !slot.ActionFinish) return true;
            }
            return !exceptEditing && actor.CurrentBehaviourData?.ActionType == EBattleActionType.Attack &&
                card.Matches(actor.CurrentBehaviourData.BattleSkillData) && !actor.CurrentBehaviourData.ActionFinish;
        }

        internal static bool ShowCards(List<SkillInfoElementData> options, BattleRole actor)
        {
            var hand = Get(actor);
            if (hand == null) return false;
            var deck = BusApi.For(actor);
            // 缺少牌源时保留完整原菜单，避免玩家只抽到不可用的技能。
            if (deck == null || deck.Cards.Exists(id => !options.Exists(e => e?.Skill?.Id == id))) return false;
            var available = new HashSet<int>(deck.Cards);
            foreach (var variants in deck.Variants.Values) available.UnionWith(variants);
            foreach (var id in available) if (!options.Exists(entry => entry?.Skill?.Id == id)) return false;
            var shown = new List<SkillInfoElementData>(hand.Count);
            foreach (var card in hand.Slots)
            {
                var source = options.Find(entry => entry?.Skill?.Id == card.Id);
                if (source == null) continue;
                bool needsWeapon = card.Skill == null || !InSlot(actor, card, false);
                if (card.Skill == null)
                {
                    var skill = new BattleSkillData { Id = card.Id, Role = actor, Config = source.Skill.Config,
                        IsMonsterSkill = source.Skill.IsMonsterSkill, SourceKey = source.Skill.SourceKey };
                    if (source.Skill.SourceKeyRecord != null) skill.SourceKeyRecord.AddRange(source.Skill.SourceKeyRecord);
                    if (source.Skill.CoverList != null) skill.CoverList.AddRange(source.Skill.CoverList);
                    card.Skill = skill;
                }
                if (needsWeapon) card.Skill.ReloadWeapon(actor);
                shown.Add(new SkillInfoElementData { Skill = card.Skill, Targets = source.Targets, ConditionTable = source.ConditionTable });
            }
            if (shown.Count == 0) return false;
            options.RemoveAll(e => e?.Skill != null && available.Contains(e.Skill.Id));
            options.AddRange(shown);
            return true;
        }

        private static bool Blocked(BattleSkillSelectElement button)
        {
            if (button?.ActionType != EBattleActionType.Attack || button.SkillData == null) return false;
            var actor = button.SkillData.Role;
            var hand = Get(actor);
            if (hand == null) return false;
            var card = Array.Find(hand.Slots, candidate => candidate.Skill == button.SkillData);
            return card != null && (card.Spent || InSlot(actor, card, true));
        }

        [HarmonyPatch(typeof(BattleSkillSelectElement), nameof(BattleSkillSelectElement.SetMasked))]
        private static class MarkReserved
        {
            private static void Prefix(BattleSkillSelectElement __instance, ref bool __0) =>
                __0 |= Blocked(__instance);
        }

        [HarmonyPatch(typeof(UIBattlePanel), "_OnClickBattleSkillSelectElement")]
        private static class CheckCard
        {
            private static bool Prefix(BattleSkillSelectElement __0, ref Task __result)
            {
                if (!Blocked(__0)) return true;
                __0.SetMasked(true);
                __result = Task.CompletedTask;
                return false;
            }
        }
    }
}
