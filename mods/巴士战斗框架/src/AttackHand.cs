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
#if DEP_CURRENT
            if (role == null || CoreHelper.IsInNetworkWorld || CurrentGame.FightContent?.IsSpecialBattleActive == true)
                return null;
#endif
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

#if DEP_CURRENT
        // 原生先创建不可用行，等帧后才决定是否折叠。只标记该批次，不改技能、遮罩或 Tab 开关。
        private static readonly ConditionalWeakTable<SkillInfoElementData, object> Collapsible = new();
        internal static bool MayCollapse(SkillInfoElementData row) => row != null && Collapsible.TryGetValue(row, out _);
#endif
        [HarmonyPatch(typeof(UIBattlePanel), "_SetSkillSelectButtonElement")]
        private static class BindAttackMenu
        {
#if DEP_CURRENT
            // 原版一次打开菜单会按可用性分批创建按钮。只记录每名调查员首次打开的各批，
            // 对比入参和所有前置过滤后的 ID，不额外求值 ShowCheck，也不改变原版锁定或隐藏状态。
            private sealed class FirstMenu { internal int Version; }
            private static readonly ConditionalWeakTable<BattleRole, FirstMenu> FirstMenus = new();

            private static string Rows(List<SkillInfoElementData> rows)
            {
                var ids = new List<string>();
                foreach (var row in rows) ids.Add(row?.Skill?.Id.ToString() ?? "?");
                return string.Join(",", ids);
            }

            [HarmonyPriority(Priority.First)]
            private static void Prefix(List<SkillInfoElementData> __0, EBattleActionType __1, bool __2,
                int __3, bool __4, bool __5, bool ____showUnselectableSkills, out string __state)
            {
                __state = null;
                if (__0 == null || __1 != EBattleActionType.Attack || CoreHelper.IsInNetworkWorld ||
                    CurrentGame.FightContent?.IsSpecialBattleActive == true) return;
                var actor = BattleHelper.BattleHeroInfo;
                try
                {
                    if (actor?.Data is RoleData data && actor.IsAlly && !actor.IsSummonRole &&
                        data is not PartnerRoleData && data.RoleType != ERoleType.Partner)
                    {
                        if (!FirstMenus.TryGetValue(actor, out var first))
                        {
                            first = new FirstMenu { Version = __3 };
                            FirstMenus.Add(actor, first);
                        }
                        if (first.Version == __3)
                        {
                            var weapons = new List<string>();
                            foreach (var item in data.Weapons) weapons.Add(item?.Id.ToString() ?? "-");
                            var skills = new List<string>();
                            foreach (var skill in data.BattleSkills)
                                if (skill?.Config?.ActionType == EBattleActionType.Attack) skills.Add(skill.Id.ToString());
                            __state = $"[攻击菜单] 武器[{string.Join(",", weapons)}] 已装攻击[{string.Join(",", skills)}] " +
                                $"批次锁定={__2} 有可用项={__4} 保持可见={__5} 展开={____showUnselectableSkills} 原版[{Rows(__0)}]";
                        }
                    }
                }
                catch (Exception ex) { BusPlugin.LogError("读取攻击菜单诊断失败 " + ex.Message); }
                ShowCards(__0, actor);
                foreach (var row in __0)
                {
                    if (row == null) continue;
                    Collapsible.Remove(row);
                    if (__2 && __4 && !__5 && !____showUnselectableSkills) Collapsible.Add(row, row);
                }
            }

            private static void Postfix(List<SkillInfoElementData> __0, string __state)
            {
                if (__state == null) return;
                try { UnityEngine.Debug.Log(__state + $" 过滤后[{Rows(__0)}]"); }
                catch (Exception ex) { BusPlugin.LogError("记录攻击菜单诊断失败 " + ex.Message); }
            }
#else
            private static void Prefix(List<SkillInfoElementData> __0, EBattleActionType __1)
            {
                if (__0 != null && __1 == EBattleActionType.Attack) ShowCards(__0, BattleHelper.BattleHeroInfo);
            }
#endif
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
#if DEP_CURRENT
            new[] { typeof(EBattleSkillTrigger), typeof(ParamTransmitionData), typeof(DiceResultData) })]
#else
            new[] { typeof(EBattleSkillTrigger), typeof(ParamTransmitionData) })]
#endif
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
#if !DEP_CURRENT
                bool needsWeapon = card.Skill == null || !InSlot(actor, card, false);
#endif
                if (card.Skill == null)
                {
#if DEP_CURRENT
                    var skill = new BattleSkillData { Id = card.Id, RoleKey = actor.Key,
#else
                    var skill = new BattleSkillData { Id = card.Id, Role = actor, Config = source.Skill.Config,
#endif
                        IsMonsterSkill = source.Skill.IsMonsterSkill, SourceKey = source.Skill.SourceKey };
#if DEP_CURRENT
                    if (source.Skill.Tags != null) skill.Tags.AddRange(source.Skill.Tags);
#endif
                    if (source.Skill.SourceKeyRecord != null) skill.SourceKeyRecord.AddRange(source.Skill.SourceKeyRecord);
                    if (source.Skill.CoverList != null) skill.CoverList.AddRange(source.Skill.CoverList);
                    card.Skill = skill;
                }
#if DEP_CURRENT
                // 正式版武器缓存按来源键共享，选中时 EquipSkill 会等待原生 ReloadWeapon。
                var row = new SkillInfoElementData { RoleKey = actor.Key, SkillSourceKey = card.Skill.SourceKey,
                    Targets = source.Targets, ConditionTable = source.ConditionTable };
                MenuCards.Add(row, card.Skill);
                shown.Add(row);
#else
                if (needsWeapon) card.Skill.ReloadWeapon(actor);
                shown.Add(new SkillInfoElementData { Skill = card.Skill, Targets = source.Targets, ConditionTable = source.ConditionTable });
#endif
            }
            if (shown.Count == 0) return false;
            options.RemoveAll(e => e?.Skill != null && available.Contains(e.Skill.Id));
            options.AddRange(shown);
            return true;
        }

#if DEP_CURRENT
        // 正式版两个菜单 getter 都通过角色和技能来源键找回原型，同名牌会折叠为同一对象。
        // 保留游戏用来校验和取武器的原键。弱表只绑定当前菜单行及按钮，不改永久技能列表。
        private static readonly ConditionalWeakTable<SkillInfoElementData, BattleSkillData> MenuCards = new();
        private static readonly ConditionalWeakTable<BattleSkillSelectElement, BattleSkillData> ButtonCards = new();
        private static readonly AsyncLocal<BattleSkillData> SelectingCard = new();

        private static bool IsSource(BattleSkillData skill, BattleSkillData card) =>
            skill != null && card != null && skill.Id == card.Id &&
            skill.SourceKey == card.SourceKey && skill.RoleKey == card.RoleKey;

        [HarmonyPatch(typeof(SkillInfoElementData), nameof(SkillInfoElementData.Skill), MethodType.Getter)]
        private static class ResolveMenuCard
        {
            private static void Postfix(SkillInfoElementData __instance, ref BattleSkillData __result)
            {
                if (MenuCards.TryGetValue(__instance, out var card) && IsSource(__result, card)) __result = card;
            }
        }

        [HarmonyPatch(typeof(BattleSkillSelectElement), nameof(BattleSkillSelectElement.SetSkillElement))]
        private static class BindCardButton
        {
            private static void Prefix(BattleSkillSelectElement __instance, SkillInfoElementData __1)
            {
                // SetSkillElement 先 Reset 再绑定，且第一次 await 后会用引用核对按钮。
                // 因此在绑定前清掉复用按钮的旧值，不能等到 Postfix 才登记。
                ButtonCards.Remove(__instance);
                if (__1 != null && MenuCards.TryGetValue(__1, out var card)) ButtonCards.Add(__instance, card);
            }
        }

        [HarmonyPatch(typeof(BattleSkillSelectElement), nameof(BattleSkillSelectElement.SkillData), MethodType.Getter)]
        private static class ResolveCardButton
        {
            private static void Postfix(BattleSkillSelectElement __instance, ref BattleSkillData __result)
            {
                if (ButtonCards.TryGetValue(__instance, out var card) && IsSource(__result, card)) __result = card;
            }
        }

        [HarmonyPatch(typeof(GameRoleCommand), nameof(GameRoleCommand.PrepareBattleSkill))]
        private static class SelectCard
        {
            private static void Prefix(BattleRole role, EBattleActionType actionType, BattleSkillData skill,
                bool manualSelection, out BattleSkillData __state)
            {
                __state = SelectingCard.Value;
                SelectingCard.Value = manualSelection && actionType == EBattleActionType.Attack &&
                    skill != null && Get(role)?.SlotOf(skill) >= 0 ? skill : null;
            }

            // 原生异步命令已捕获本次选牌，立即还原外层调用的上下文，避免串到下一次点击。
            private static void Finalizer(BattleSkillData __state) => SelectingCard.Value = __state;
        }

        [HarmonyPatch(typeof(BattleActiveBehaviorData), "EquipSkill",
            new[] { typeof(string), typeof(BattleSkillData), typeof(Func<bool>) })]
        private static class EquipCard
        {
            private static void Prefix(BattleActiveBehaviorData __instance, string __0, ref BattleSkillData __1)
            {
                var card = SelectingCard.Value;
                if (__1 == null && card != null && card.SourceKey == __0 && card.RoleKey == __instance.Key &&
                    !CoreHelper.IsInNetworkWorld && Get(__instance.Self)?.SlotOf(card) >= 0)
                    __1 = card; // 由原生 TemporarySkillData 完成挂载、撤销、选目标与结算
            }
        }
#endif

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
#if DEP_CURRENT
            private static void Prefix(BattleSkillSelectElement __instance, ref bool __0)
            {
                if (!Blocked(__instance)) return;
                __instance.KeepVisibleWhenUnavailable = true;
                __0 = true;
            }
#else
            private static void Prefix(BattleSkillSelectElement __instance, ref bool __0) =>
                __0 |= Blocked(__instance);
#endif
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
