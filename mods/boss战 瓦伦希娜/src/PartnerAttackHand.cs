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

namespace ValennaBattle
{
    internal sealed class PartnerAttackHand
    {
        internal const int DieId = 885316;
        private static readonly int[][] Valencina = { new[] { 885121, 885124 }, new[] { 885127, 885126 }, new[] { 885128 } };
        private static readonly int[][] Lucio = { new[] { LucioActions.Palermo }, new[] { 885302, 885303 }, new[] { LucioActions.Deer } };
        private static readonly int[] Counts = { 4, 3, 2 };
        private static readonly Random Shuffle = new();
        private static readonly ConditionalWeakTable<BattleFightContent, Dictionary<BattleRole, PartnerAttackHand>> Battles = new();

        private sealed class Card
        {
            internal int Tier, Original;
            internal bool Spent, Execution;
            internal int Id => Execution ? StrikeProfiles.ExecutionId : Original;
            private BattleSkillData _normalSkill, _executionSkill;
            internal BattleSkillData Skill
            {
                get => Execution ? _executionSkill : _normalSkill;
                set { if (Execution) _executionSkill = value; else _normalSkill = value; }
            }
            internal bool Matches(BattleSkillData skill) =>
                skill != null && (skill == _normalSkill || skill == _executionSkill);
        }

        private readonly int[][] _tiers;
        private readonly Queue<Card> _draw = new();
        private readonly Card[] _hand = new Card[3];
        private readonly int[] _nextExtra = new int[3];
        private int _round = -1;
        private bool _playedExecution;

        private PartnerAttackHand(int[][] tiers) { _tiers = tiers; }

        private void AddPool()
        {
            var pool = new List<Card>(9);
            for (int tier = 0; tier < _tiers.Length; tier++)
            {
                int[] ids = _tiers[tier];
                for (int j = 0; j < Counts[tier]; j++)
                    pool.Add(new Card { Original = ids[(_nextExtra[tier] + j) % ids.Length], Tier = tier + 1 });
                _nextExtra[tier] = (_nextExtra[tier] + Counts[tier]) % ids.Length;
            }
            for (int i = pool.Count - 1; i > 0; i--)
            {
                int j = Shuffle.Next(i + 1);
                (pool[i], pool[j]) = (pool[j], pool[i]);
            }
            foreach (var card in pool) _draw.Enqueue(card);
        }

        private void StartRound(int round)
        {
            if (_round == round) return;
            _round = round;
            _playedExecution = false;
            for (int i = 0; i < _hand.Length; i++)
            {
                if (_hand[i] != null && !_hand[i].Spent) continue;
                if (_draw.Count == 0) AddPool();
                _hand[i] = _draw.Dequeue();
                StrikeAudio.PrepareSkill(_hand[i].Id);
                if (_draw.Count == 2) AddPool();
            }
        }

        internal static bool WearingDie(BattleRole role) =>
            role?.Data?.Equips?.Exists(item => ValennaKit.IsItem(item, DieId)) == true;

        private static readonly ConditionalWeakTable<ModuleRecordData, SemaphoreSlim> IssueGates = new();

        internal static async Task GiveDie(BattleRole role)
        {
            var record = BattleHelper.Record;
            if (record == null || role.IsDeath) return;
            var gate = IssueGates.GetValue(record, _ => new SemaphoreSlim(1));
            await gate.WaitAsync();
            try
            {
#if DEP_CURRENT
                var flags = new ValennaRuntime.Flags(record);
#else
                record.MapSaveRecord ??= new MapRecordData();
                var flags = record.MapSaveRecord.ParamDict ??= new Dictionary<string, string>();
#endif
                string key = $"valenna.partnerDie/{role.Data.ConfigId}/{role.Data.RoleLibraryKey}";
                if (flags.ContainsKey(key)) return;
                bool HasDie() => role.GetCurrentAllItem().Exists(item => ValennaKit.IsItem(item, DieId));
                if (!HasDie()) await role.Data.AddItem(DieId, showAddItemTip: false, triggerAutoEquip: false);
                if (HasDie()) flags[key] = "1";
            }
            finally { gate.Release(); }
        }

        private static PartnerAttackHand Get(BattleRole role)
        {
            var fight = BattleHelper.FightContent;
            if (role?.IsAlly != true || !StrikeSequence.CanContinueBattle(fight) || WearingDie(role)) return null;
            bool valencina = ValennaPlugin.IsValennaPartner(role);
            if (!valencina && !LucioShows.IsPartner(role)) return null;
            var hands = Battles.GetOrCreateValue(fight);
            if (!hands.TryGetValue(role, out var hand))
                hands.Add(role, hand = new PartnerAttackHand(valencina ? Valencina : Lucio));
            hand.StartRound(fight.Round);
            if (valencina) hand.UpdateExecution(role, ValennaHunt.TargetFor(role) != null);
            return hand;
        }

#if DEP_CURRENT
        // 同名卡在正式版共用一个角色技能来源键。直接将卡绑定至界面项和行动槽，
        // 避免往持久技能表写副本，也能区分同一轮的两张同名牌。
        private static readonly ConditionalWeakTable<SkillInfoElementData, Card> Options = new();
        private static readonly ConditionalWeakTable<BattleSkillSelectElement, Card> Buttons = new();
        private static readonly ConditionalWeakTable<BattleActiveBehaviorData, Card> Reservations = new();

        internal static bool? RepeatCard(BattleRole actor, int id, bool bind)
        {
            var hand = Get(actor);
            // ShowCards 接管整个攻击菜单，反击专用的解兔也不能从重复按钮选出。
            if (hand == null) return null;
            var card = Array.Find(hand._hand, c => c.Id == id && !c.Spent && !InSlot(actor, c, true));
            if (card == null) return false;
            if (bind && actor.CurrentBehaviourData is {} slot)
            {
                Reservations.Remove(slot);
                Reservations.Add(slot, card);
            }
            return true;
        }

        [HarmonyPatch(typeof(BattleSkillSelectElement), nameof(BattleSkillSelectElement.SetSkillElement))]
        private static class BindOption
        {
            private static void Prefix(BattleSkillSelectElement __instance, SkillInfoElementData __1)
            {
                Buttons.Remove(__instance);
                if (__1 != null && Options.TryGetValue(__1, out Card card)) Buttons.Add(__instance, card);
            }
        }

        private static bool Reserved(BattleActiveBehaviorData slot, Card card) =>
            slot != null && slot.ActionType == EBattleActionType.Attack && !slot.ActionFinish &&
            Reservations.TryGetValue(slot, out Card selected) && selected == card &&
            slot.BattleSkillData?.Id == card.Id;

        private static bool InSlot(BattleRole actor, Card card, bool exceptEditing)
        {
            if (actor == null) return false;
            int count = LucioGuard.GetSlotCount?.Invoke(actor) ?? 1;
            for (int i = 0; i < count; i++)
            {
                var slot = LucioGuard.GetSlotData?.Invoke(actor, i);
                if ((!exceptEditing || slot != actor.CurrentBehaviourData) && Reserved(slot, card)) return true;
            }
            return !exceptEditing && Reserved(actor.CurrentBehaviourData, card);
        }
#else
        // 每张手牌有独立技能实例。撤选、改选和返回上个槽后以槽中的真实实例为准。
        private static bool InSlot(BattleRole actor, Card card, bool exceptEditing)
        {
            if (actor == null) return false;
            int count = LucioGuard.GetSlotCount?.Invoke(actor) ?? 1;
            for (int i = 0; i < count; i++)
            {
                var slot = LucioGuard.GetSlotData?.Invoke(actor, i);
                if (slot != null && (!exceptEditing || slot != actor.CurrentBehaviourData) &&
                    slot.ActionType == EBattleActionType.Attack && card.Matches(slot.BattleSkillData) && !slot.ActionFinish) return true;
            }
            return !exceptEditing && actor.CurrentBehaviourData?.ActionType == EBattleActionType.Attack &&
                card.Matches(actor.CurrentBehaviourData.BattleSkillData) && !actor.CurrentBehaviourData.ActionFinish;
        }
#endif

        private void UpdateExecution(BattleRole actor, bool legal)
        {
            Card lowest = null;
            foreach (Card card in _hand)
            {
                if (card.Spent) continue;
                if (card.Execution)
                {
                    if (legal) return;
                    card.Execution = false;
                }
                if (legal && !_playedExecution && (lowest == null || card.Tier < lowest.Tier ||
                    (card.Tier == lowest.Tier && InSlot(actor, lowest, false) && !InSlot(actor, card, false))))
                    lowest = card;
            }
            if (lowest != null)
            {
                lowest.Execution = true;
                StrikeAudio.PrepareSkill(lowest.Id);
            }
        }

        private bool HasUnspent(int skillId) =>
            Array.Exists(_hand, card => !card.Spent && card.Id == skillId);

        internal static bool HasDeer(BattleFightContent fight, BattleRole role)
        {
            if (ValennaBossEncounter.IsLucio(role))
                return ValennaBossBattle.HasPreparedSkill(fight, role, LucioActions.Deer);
            if (role?.IsAlly != true || !LucioShows.IsPartner(role)) return false;
            if (WearingDie(role))
                return role.Data.BattleSkills?.Exists(skill => skill?.Id == LucioActions.Deer && skill.Config != null) == true;
            return Get(role)?.HasUnspent(LucioActions.Deer) == true;
        }

        internal static bool ExecutionReady(BattleRole role)
        {
            if (ValennaBossEncounter.IsBoss(role))
                return ValennaBossBattle.HasPreparedSkill(BattleHelper.FightContent, role, StrikeProfiles.ExecutionId) &&
                    ValennaHunt.TargetFor(role) != null;
            if (!ValennaPlugin.IsValennaPartner(role) || !role.IsAlly || ValennaHunt.TargetFor(role) == null) return false;
            if (WearingDie(role))
            {
                var action = role.CurrentBehaviourData;
                return !(action?.IsRunning == true && ValennaHunt.IsExecution(action));
            }
            return Get(role)?.HasUnspent(StrikeProfiles.ExecutionId) == true;
        }

        internal static bool ShowCards(List<SkillInfoElementData> options, BattleRole actor)
        {
            var hand = Get(actor);
            if (hand == null) return false;
            if (ValennaPlugin.IsValennaPartner(actor)) ExecutionReadyEffect.Attach(actor);
            var shown = new List<SkillInfoElementData>(3);
            foreach (var card in hand._hand)
            {
                var source = options.Find(entry => entry?.Skill?.Id == card.Id);
                if (source == null) continue;
#if DEP_CURRENT
                var option = new SkillInfoElementData
                {
                    RoleKey = actor.Key, SkillSourceKey = source.Skill.SourceKey,
                    Targets = source.Targets, ConditionTable = source.ConditionTable
                };
                Options.Add(option, card);
                shown.Add(option);
#else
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
#endif
            }
            options.Clear();
            options.AddRange(shown);
            return true;
        }

        private static bool Blocked(BattleSkillSelectElement button)
        {
            if (button?.ActionType != EBattleActionType.Attack || button.SkillData == null) return false;
            var actor = button.SkillData.Role;
            var hand = Get(actor);
            if (hand == null) return false;
#if DEP_CURRENT
            if (!Buttons.TryGetValue(button, out var card) || !Array.Exists(hand._hand, candidate => candidate == card))
                return true;
#else
            var card = Array.Find(hand._hand, candidate => candidate.Skill == button.SkillData);
#endif
            return card == null || card.Spent || InSlot(actor, card, true);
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
#if DEP_CURRENT
            private static bool Prefix(BattleSkillSelectElement __0, ref Task __result,
                out (BattleActiveBehaviorData Slot, Card Card) __state)
            {
                __state = default;
                if (Blocked(__0))
                {
                    __0.SetMasked(true);
                    __result = Task.CompletedTask;
                    return false;
                }
                if (!__0.Masked && Buttons.TryGetValue(__0, out Card card))
                    __state = (__0.SkillData?.Role?.CurrentBehaviourData, card);
                return true;
            }

            private static void Postfix((BattleActiveBehaviorData Slot, Card Card) __state, ref Task __result)
            {
                if (__state.Slot != null) __result = CommitSelection(__result, __state.Slot, __state.Card);
            }

            private static async Task CommitSelection(Task original, BattleActiveBehaviorData slot, Card card)
            {
                await original;
                if (slot.ActionType != EBattleActionType.Attack || slot.BattleSkillData?.Id != card.Id) return;
                Reservations.Remove(slot);
                Reservations.Add(slot, card);
            }
#else
            private static bool Prefix(BattleSkillSelectElement __0, ref Task __result)
            {
                if (!Blocked(__0)) return true;
                __0.SetMasked(true);
                __result = Task.CompletedTask;
                return false;
            }
#endif
        }

#if DEP_CURRENT
        private void Spend(BattleActiveBehaviorData action)
        {
            BattleSkillData skill = action.BattleSkillData;
            if (!Reservations.TryGetValue(action, out Card card) || card.Id != skill.Id)
                card = Array.Find(_hand, c => c.Id == skill.Id && !c.Spent && !InSlot(action.Self, c, true));
#else
        private void Spend(BattleSkillData skill)
        {
            var card = Array.Find(_hand, c => c.Matches(skill));
#endif
            if (card == null || card.Spent || (skill.Id == StrikeProfiles.ExecutionId && !card.Execution)) return;
            card.Spent = true;
            if (skill.Id == StrikeProfiles.ExecutionId) _playedExecution = true;
        }

#if DEP_CURRENT
        [HarmonyPatch(typeof(BattleActiveBehaviorData), nameof(BattleActiveBehaviorData.TriggeOptionEffect),
            new[] { typeof(EBattleSkillTrigger), typeof(ParamTransmitionData),
                typeof(DiceResultData) })]
#else
        [HarmonyPatch(typeof(BattleActiveBehaviorData), nameof(BattleActiveBehaviorData.TriggeOptionEffect),
            new[] { typeof(EBattleSkillTrigger), typeof(ParamTransmitionData) })]
#endif
        private static class PlayCard
        {
            private static void Prefix(BattleActiveBehaviorData __instance, EBattleSkillTrigger __0)
            {
                if (__0 != EBattleSkillTrigger.ActionStart || __instance.ActionType != EBattleActionType.Attack ||
                    __instance.BattleSkillData == null || BattleHelper.FightContent is not BattleFightContent fight ||
                    !Battles.TryGetValue(fight, out var hands) || !hands.TryGetValue(__instance.Self, out var hand)) return;
#if DEP_CURRENT
                if (!BusCombat.AttackHand.IsAutomaticRepeat(__instance) && !WearingDie(__instance.Self))
                    hand.Spend(__instance);
#else
                if (!WearingDie(__instance.Self)) hand.Spend(__instance.BattleSkillData);
#endif
            }
        }

        [HarmonyPatch(typeof(BattleRole), nameof(BattleRole.TriggerBuffs), new[] { typeof(EBuffTriggerType), typeof(object[]) })]
        private static class Deal
        {
            private static void Postfix(BattleRole __instance, EBuffTriggerType __0)
            {
                if (__0 != EBuffTriggerType.BeforeRoundStart) return;
                Get(__instance);
                if ((__instance.IsAlly && ValennaPlugin.IsValennaPartner(__instance)) || ValennaBossEncounter.IsBoss(__instance))
                    ExecutionReadyEffect.Attach(__instance);
            }
        }

        internal static void Clear(BattleFightContent fight) => Battles.Remove(fight);
    }
}
