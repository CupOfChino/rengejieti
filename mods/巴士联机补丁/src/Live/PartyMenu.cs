using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using Game;
using MOD;
using ProjectX.Modding;

namespace BusCoop
{
    public sealed partial class Entry
    {
        bool menuHooks;
        sealed class Option
        {
            internal Room Room;
            internal int Round, Token, Slot, Id;
            internal Guid Session;
            internal bool Marked;
            internal string Role;
        }
        readonly ConditionalWeakTable<SkillInfoElementData, Option> rows = new();
        readonly ConditionalWeakTable<BattleSkillSelectElement, Option> buttons = new();
        UIBattlePanel waitingPanel;
        string waitingRole;
        Option queued;
        void UpdateMenu(Room room, BattleFightContent fight)
        {
            try
            {
                if (queued != null && queued.Room == room)
                {
                    var value = queued;
                    if (value.Round != fight.Round || value.Session != room.Peer.Current.Session || Sync.Submit(fight.Key, PartyCards.Hand,
                        value.Round, value.Token, value.Slot, value.Id)) queued = null;
                }
                if (waitingPanel == null || waitingRole == null || !fight.Allies.Exists(a => a?.Key == waitingRole)) return;
                if (PartyCards.Find(room.Peer.Current.Personal(PartyCards.Hand), fight.Round,
                    PartyCards.Token(waitingRole)) < 0) return;
                var panel = waitingPanel;
                waitingPanel = null;
                waitingRole = null;
                // 仅补建握手前已经打开的攻击列表。已经点进目标选择时不能抢回焦点。
                if (panel.Trans_SkillSelect != null && panel.Trans_SkillSelect.gameObject.activeInHierarchy &&
                    (panel.Trans_TargetSelectButtons == null || !panel.Trans_TargetSelectButtons.gameObject.activeInHierarchy))
                    _ = Refresh(panel);
            }
            catch (Exception e) { Warn("等待中的手牌未刷新 " + e.GetType().Name); }
        }
        async Task Refresh(UIBattlePanel panel)
        {
            try { await panel.UpdateSkillSelectShow(); }
            catch (Exception e) { Warn("打开中的手牌未刷新 " + e.GetType().Name); }
        }
        void RegisterMenu()
        {
            try
            {
                menuHooks = ModHooks.Register("UIBattlePanel", "_SetSkillSelectButtonElement", prefix: FilterCards,
                    postfix: null, owner: HooksOwner, parameterTypeNames: new[] {
                        "System.Collections.Generic.List`1<SkillInfoElementData>", "EBattleActionType", "System.Boolean",
                        "System.Int32", "System.Boolean", "System.Boolean" }) &&
                    ModHooks.Register("BattleSkillSelectElement", "SetSkillElement", prefix: null, postfix: CardButton,
                        owner: HooksOwner, parameterTypeNames: new[] { "EBattleActionType", "SkillInfoElementData",
                            "UnityEngine.Events.UnityAction`1<BattleSkillSelectElement>", "UnityEngine.UI.ScrollRect" }) &&
                    ModHooks.Register("UIBattlePanel", "_OnClickBattleSkillSelectElement", prefix: CardChosen, postfix: null,
                        owner: HooksOwner, parameterTypeNames: new[] { "BattleSkillSelectElement" }) &&
                    ModHooks.Register("UIBattlePanel", "_OnClickUseLastSkillButtonCore", prefix: RepeatChosen, postfix: null,
                        owner: HooksOwner, parameterTypeNames: Array.Empty<string>());
                if (!menuHooks) Warn("手牌菜单入口缺失，保留原菜单");
            }
            catch (Exception e) { Warn("手牌菜单未接入 " + e.GetType().Name); }
        }
        bool FilterCards(object self, object[] args, ref object result)
        {
            waitingPanel = null;
            waitingRole = null;
            if (!menuHooks || !running || !CoreHelper.IsInNetworkWorld || args?[0] is not List<SkillInfoElementData> list ||
                list.Count == 0 || args[1] is not EBattleActionType.Attack) return true;
            try
            {
                string key = list.FirstOrDefault(r => !string.IsNullOrEmpty(r?.RoleKey))?.RoleKey;
                if (string.IsNullOrEmpty(key) || list.Any(x => x != null && x.RoleKey != key)) return true;
                waitingPanel = self as UIBattlePanel;
                waitingRole = key;
                foreach (var room in Sync.Rooms.Values)
                {
                    if (!room.Active || room.Fight is not BattleFightContent f || !Ordinary(f) || room.Round != f.Round) continue;
                    var a = f.Allies.Find(x => x?.Key == key);
                    if (a == null || !f.CanPlayerControlBattleRole(a, room.LocalRole)) continue;
                    int token = PartyCards.Token(key);
                    var view = room.Peer.Current;
                    var hand = view.Personal(PartyCards.Hand);
                    int at = PartyCards.Find(hand, f.Round, token);
                    if (at < 0) continue;
                    var type = (Fighter)hand[at + 1];
                    int marks = hand[at + 2];
                    var targets = view.Shared(PartyCards.Targets);
                    int hunt = targets.Length == 3 && targets[0] == f.Round ? targets[2] : 0;
                    // 游戏按可用性分批传入。只复制本批原有来源，保留其锁定与条件，不把技能写回角色。
                    var output = list.Where(row => !PartyCards.Managed(type, row?.Skill?.Id ?? 0)).ToList();
                    for (int slot = 0; slot <= PartyCards.LastSlot; slot++)
                    {
                        int id = hand[at + 3 + slot];
                        if (!PartyCards.Managed(type, id)) continue;
                        var source = list.Find(x => x?.Skill?.Id == id);
                        if (source == null) continue;
                        var legal = source.Targets;
                        if (id == PartyCards.Execute)
                        {
                            if (hunt == 0) continue;
                            legal = legal?.Where(x => x != null && PartyCards.Token(x.Key) == hunt).ToList();
                            if (legal == null || legal.Count != 1) continue;
                        }
                        var row = new SkillInfoElementData { RoleKey = key, SkillSourceKey = source.SkillSourceKey,
                            Targets = legal, ConditionTable = source.ConditionTable };
                        rows.Add(row, new Option { Room = room, Role = key, Token = token, Round = f.Round, Slot = slot, Session = view.Session,
                            Id = id, Marked = (marks & (1 << slot)) != 0 });
                        output.Add(row);
                    }
                    waitingPanel = null;
                    waitingRole = null;
                    list.Clear();
                    list.AddRange(output);
                    break;
                }
            }
            catch (Exception e) { Warn("手牌显示失败 " + e.GetType().Name); }
            return true;
        }

        void CardButton(object self, object[] args, ref object result)
        {
            if (self is not BattleSkillSelectElement b) return;
            buttons.Remove(b);
            if (!menuHooks || args?[1] is not SkillInfoElementData row || !rows.TryGetValue(row, out var card)) return;
            buttons.Add(b, card);
            if (card.Marked && result is Task<bool> task) result = Label(task, b, card);
        }
        async Task<bool> Label(Task<bool> original, BattleSkillSelectElement b, Option card)
        {
            bool ok = await original;
            try
            {
                if (ok && running && menuHooks && b != null && buttons.TryGetValue(b, out var current) && current == card &&
                    card.Room.Active && card.Round == card.Room.Round && b.Text_SkillName != null)
                    b.Text_SkillName.text = "◆ " + b.Text_SkillName.text;
            }
            catch (Exception e) { Warn("指令印记未显示 " + e.GetType().Name); }
            return ok;
        }
        bool CardChosen(object self, object[] args, ref object result)
        {
            waitingPanel = null;
            waitingRole = null;
            if (!menuHooks || !running || !CoreHelper.IsInNetworkWorld || args?[0] is not BattleSkillSelectElement b ||
                !buttons.TryGetValue(b, out var card)) return true;
            try
            {
                if (b.Masked || !card.Room.Active || card.Room.Fight is not BattleFightContent f || f.Round != card.Round ||
                    card.Room.Round != card.Round || card.Room.Peer.Current.Session != card.Session ||
                    b.RoleKey != card.Role || b.SkillData?.Id != card.Id ||
                    !Sync.Rooms.TryGetValue(f.Key, out var room) || room != card.Room) return true;
                SelectOption(card, f);
            }
            catch (Exception e) { Warn("牌位未同步 " + e.GetType().Name); }
            return true;
        }
        void SelectOption(Option card, BattleFightContent fight)
        {
            var room = card.Room;
            if (multi) RememberSlot(card);
            var data = new[] { card.Round, card.Token, card.Slot, card.Id };
            if (server && matches.TryGetValue(room, out var match)) match.Prefer(room.LocalRole, data);
            else queued = Sync.Submit(fight.Key, PartyCards.Hand, data) ? null : card;
        }
    }
}
