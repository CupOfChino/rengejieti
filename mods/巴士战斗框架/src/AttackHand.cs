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
#if DEP_CURRENT
        // 仅在这一幕保存经真实选牌确认的关联。两个同名牌可以占用不同的行动槽。
        private readonly Dictionary<int,Card> selected = new();
        internal void BindSlot(int slot,BattleSkillData skill)
        {
            if(slot<0)return;
            int index=SlotOf(skill);
            if(index<0) selected.Remove(slot);
            else selected[slot]=Slots[index];
        }
        internal int ResolveSlot(int slot,BattleSkillData actual)
        {
            int exact=SlotOf(actual);
            if(exact>=0 || actual==null || slot<0 || !selected.TryGetValue(slot,out var card))return exact;
            var original=card.Skill;
            if(original==null || string.IsNullOrEmpty(original.SourceKey) || original.Id!=actual.Id ||
                original.SourceKey!=actual.SourceKey || original.RoleKey!=actual.RoleKey)return -1;
            return Array.IndexOf(Slots,card);
        }
#endif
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
#if DEP_CURRENT
            selected.Clear();
#endif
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

    public static partial class AttackHand
    {
        // BattleRole 实现了按内容比较的 IEquatable。两名同配置角色也必须按实例分开记牌。
        private static readonly ConditionalWeakTable<BattleFightContent, ConditionalWeakTable<BattleRole, Entry>> Battles = new();
        private sealed class Entry { internal Deck Deck; internal HandState Hand; }
        public static HandState Get(BattleRole role)
        {
#if DEP_CURRENT
            if (role == null || CoreHelper.IsInNetworkWorld || CurrentGame.FightContent?.IsSpecialBattleActive == true)
                return null;
#endif
            var fight = BattleHelper.FightContent;
            if (role?.IsAlly != true || !BattleHelper.IsInBattle || fight == null ||
                fight.IsRestartBattleBreak || fight.IsGiveUpBattleBreak) return null;
            var deck = BusApi.For(role);
            if (deck == null) return null;
            var hands = Battles.GetOrCreateValue(fight);
            var entry = hands.GetOrCreateValue(role);
            if (entry.Deck != deck)
            {
                entry.Hand = new HandState(deck);
                entry.Deck = deck;
            }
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

#if DEP_CURRENT
        // 125 的三参入口转到五参。保留原入口，五参覆盖未经过外层的执行路径。
        [HarmonyPatch(typeof(BattleActiveBehaviorData), "TriggerHandOptionEffect")]
#else
        [HarmonyPatch(typeof(BattleActiveBehaviorData), nameof(BattleActiveBehaviorData.TriggeOptionEffect),
            new[] { typeof(EBattleSkillTrigger), typeof(ParamTransmitionData) })]
#endif
        private static class PlayCard
        {
            internal static void Prefix(BattleActiveBehaviorData __instance, EBattleSkillTrigger __0)
            {
                if (__0 != EBattleSkillTrigger.ActionStart || __instance.ActionType != EBattleActionType.Attack ||
                    __instance.BattleSkillData == null) return;
                var hand = Get(__instance.Self);
                if (hand == null) return;
#if DEP_CURRENT
                if (IsAutomaticRepeat(__instance)) return;
                var skill=__instance.BattleSkillData;
                int slot=ActionSlot(__instance);
                int index=hand.ResolveSlot(slot,skill);
                if (index>=0 && hand.IsSpent(index))return;
                bool spent=hand.Spend(index);
                if (reports++<24)
                    UnityEngine.Debug.Log($"[BusHand] ActionStart 技能 {skill.Id} 行动槽 {slot} 手牌 {index} 原引用 {hand.SlotOf(skill)>=0} 本次消耗 {spent}");
#else
                hand.Spend(hand.SlotOf(__instance.BattleSkillData));
#endif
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
                    slot.ActionType == EBattleActionType.Attack && !slot.ActionFinish &&
                    Matches(actor,card,slot,i)) return true;
            }
            return !exceptEditing && actor.CurrentBehaviourData?.ActionType == EBattleActionType.Attack &&
                !actor.CurrentBehaviourData.ActionFinish && Matches(actor,card,actor.CurrentBehaviourData,-1);
        }
        static bool Matches(BattleRole actor,HandState.Card card,BattleActiveBehaviorData action,int slot)
        {
            var skill=action.BattleSkillData;
            if (card.Matches(skill)) return true;
#if DEP_CURRENT
            var hand=Get(actor);
            if(hand!=null && skill!=null)
            {
                int index=hand.ResolveSlot(slot>=0?slot:ActionSlot(action),skill);
                return index>=0 && ReferenceEquals(card,hand.Slots[index]);
            }
#endif
            return false;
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
                    card.Skill = CopySkill(actor, source.Skill);
#else
                    var skill = new BattleSkillData { Id = card.Id, Role = actor, Config = source.Skill.Config,
                        IsMonsterSkill = source.Skill.IsMonsterSkill, SourceKey = source.Skill.SourceKey };
                    if (source.Skill.SourceKeyRecord != null) skill.SourceKeyRecord.AddRange(source.Skill.SourceKeyRecord);
                    if (source.Skill.CoverList != null) skill.CoverList.AddRange(source.Skill.CoverList);
                    card.Skill = skill;
#endif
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
        static int reports;
        // 诊断只包围同步分发栈。异步 Task 返回后即退栈，不跨帧保留角色或行动。
        static int moduleDepth, startDepth, moduleCalls, moduleInner, startCalls, startInner;
        [HarmonyPatch(typeof(GameNetRoleTrigger),nameof(GameNetRoleTrigger.EnterModule))]
        static class ModuleEntry
        {
            static void Prefix()
            {
                moduleDepth++;
                if (++moduleCalls<=8) UnityEngine.Debug.Log($"[BusFlow] EnterModule 外层 {moduleCalls}");
            }
            static void Finalizer() => moduleDepth=Math.Max(0,moduleDepth-1);
        }
        [HarmonyPatch(typeof(GameNetRoleTriggerDispatcher),"TriggerEnterModuleFlow")]
        static class ModuleDispatch
        {
            static void Prefix()
            {
                if (++moduleInner<=8) UnityEngine.Debug.Log($"[BusFlow] TriggerEnterModuleFlow 内层 {moduleInner}，外层在栈 {moduleDepth>0}");
            }
        }
        [HarmonyPatch(typeof(BattleActiveBehaviorData),nameof(BattleActiveBehaviorData.TriggeOptionEffect),
            new[] {typeof(EBattleSkillTrigger),typeof(ParamTransmitionData),typeof(DiceResultData)})]
        static class ActionEntry
        {
            static void Prefix(BattleActiveBehaviorData __instance,EBattleSkillTrigger __0)
            {
                if (__0!=EBattleSkillTrigger.ActionStart)return;
                startDepth++;
                if (++startCalls<=16)UnityEngine.Debug.Log($"[BusFlow] TriggeOptionEffect 外层 {startCalls}，枚举 {(int)__0}");
                PlayCard.Prefix(__instance,__0);
            }
            static void Finalizer(EBattleSkillTrigger __0)
            {
                if (__0==EBattleSkillTrigger.ActionStart)startDepth=Math.Max(0,startDepth-1);
            }
        }
        [HarmonyPatch(typeof(BattleActiveBehaviorData),"TriggerHandOptionEffect")]
        static class ActionDispatch
        {
            static void Prefix(EBattleSkillTrigger __0)
            {
                if (__0==EBattleSkillTrigger.ActionStart && ++startInner<=16)
                    UnityEngine.Debug.Log($"[BusFlow] TriggerHandOptionEffect 内层 {startInner}，枚举 {(int)__0}，外层在栈 {startDepth>0}");
            }
        }
        static int ActionSlot(BattleActiveBehaviorData action)
        {
            var actor=action?.Self;
            if (actor==null)return -1;
            int count=BusActionWarning.GetSlotCount?.Invoke(actor)??1;
            for(int i=0;i<count;i++)
                if(ReferenceEquals(BusActionWarning.GetSlotData?.Invoke(actor,i),action))return i;
            return count==1 && ReferenceEquals(actor.CurrentBehaviourData,action)?0:-1;
        }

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
            private static bool Prefix(BattleRole role, EBattleActionType actionType, BattleSkillData skill,
                bool manualSelection, out BattleSkillData __state, ref Task __result)
            {
                __state = SelectingCard.Value;
                if (manualSelection && actionType == EBattleActionType.Attack &&
                    BusReplay.ReplayScope.Matches(role, skill, true) && !TryRepeatCard(role, ref skill, true))
                    return RejectRepeat(ref __result);
                SelectingCard.Value = manualSelection && actionType == EBattleActionType.Attack &&
                    skill != null && Get(role)?.SlotOf(skill) >= 0 ? skill : null;
                return true;
            }

            // 原生异步命令已捕获本次选牌，立即还原外层调用的上下文，避免串到下一次点击。
            private static void Finalizer(BattleSkillData __state) => SelectingCard.Value = __state;
        }

        [HarmonyPatch(typeof(BattleActiveBehaviorData), "EquipSkill",
            new[] { typeof(string), typeof(BattleSkillData), typeof(Func<bool>) })]
        private static class EquipCard
        {
            private static void Prefix(BattleActiveBehaviorData __instance, string __0, ref BattleSkillData __1,
                out BattleSkillData __state)
            {
                __state=null;
                if (CoreHelper.IsInNetworkWorld)return;
                var card = SelectingCard.Value;
                if (card != null && (__1 == null || IsSource(__1,card)) && card.SourceKey == __0 && card.RoleKey == __instance.Key &&
                    Get(__instance.Self)?.SlotOf(card) >= 0)
                    __1 = card; // 由原生 TemporarySkillData 完成挂载、撤销、选目标与结算
                if (__1==null || __1.SourceKey!=__0)return;
                // 应用选牌快照时原版先卸下旧技能，须在该步骤之前取出已经确认的牌。
                var hand=Get(__instance.Self);
                if(hand==null)return;
                int index=hand.ResolveSlot(ActionSlot(__instance),__1);
                if(index>=0)__state=hand.Slots[index].Skill;
            }
            private static void Postfix(BattleActiveBehaviorData __instance,BattleSkillData __1,Task __result,BattleSkillData __state)
            {
                if (__state==null || __result==null || CoreHelper.IsInNetworkWorld)return;
                var hand=Get(__instance.Self);
                if(hand==null || hand.SlotOf(__state)<0)return;
                _=Remember(__result,__instance,hand,__1,__state);
            }
            static async Task Remember(Task equip,BattleActiveBehaviorData action,HandState hand,BattleSkillData applied,BattleSkillData card)
            {
                try { await equip; }
                catch { return; } // 保持原任务的失败和取消语义
                if (!CoreHelper.IsInNetworkWorld && ReferenceEquals(action.TemporarySkillData,applied) &&
                    ReferenceEquals(Get(action.Self),hand))hand.BindSlot(ActionSlot(action),card);
            }
        }
        [HarmonyPatch(typeof(BattleActiveBehaviorData),nameof(BattleActiveBehaviorData.UnEquipSkill))]
        private static class CancelCard
        {
            private static void Prefix(BattleActiveBehaviorData __instance)
            {
                if (!CoreHelper.IsInNetworkWorld && __instance.Self is BattleRole role &&
                    BattleHelper.FightContent is BattleFightContent fight &&
                    Battles.TryGetValue(fight,out var hands) && hands.TryGetValue(role,out var entry))
                    entry.Hand.BindSlot(ActionSlot(__instance),null);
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
