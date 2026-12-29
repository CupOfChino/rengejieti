using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using Game;
using Game.SkillData;
using MOD;
using ProjectX.Modding;
using Modifier = DamageChangePercentData.DamageChangePercentElement;

namespace BusCoop
{
    public sealed partial class Entry
    {
        const int Drunk = 885150;
        bool suppliesReady;
        bool SuppliesActive => suppliesReady && running && (cast & Cast.Thumb) != 0 && CoreHelper.IsInNetworkWorld;

        void RegisterSupplies()
        {
            suppliesReady = false;
            try
            {
                const string role = "Game.BattleRole", item = "MOD_Dynamic_Item", flag = "System.Boolean";
                bool Bind(string type, string method, ModPrefixHandler before, ModPostfixHandler after, params string[] types) =>
                    ModHooks.Register(type, method, prefix: before, postfix: after, parameterTypeNames: types, owner: HooksOwner);
                suppliesReady = Bind("UIItemManagementPanel", "_GetCanUseItemsInBattle", null, SupplyList) &&
                    Bind("CoreHelper", "GetDiceChangeDetailList", null, DrunkRoll, role, "EDiceValueType",
                        "System.Int32", "DiceVariableData", "MOD.CheckDetailAdditionalData") &&
                    (!server || (Bind("MOD.Item_RoleAttrOption", "Run", Drink, null, item, role, role, item) &&
                    Bind("DamageChangePercentData", "GetDamageChangeElements", null, SupplyPenalty, "System.String") &&
                    Bind("BattleActiveBehaviorData", "DiceShowAndTriggerEffectProcess", StartOffhand, EndOffhand, flag, flag) &&
                    Bind("BattleActiveBehaviorData", "IsOffhandTargetLocked", AdjustOffhand, null, flag)));
                if (!suppliesReady) Warn("师徒补给或副手入口不完整，保留原版结算");
            }
            catch (Exception e) { Warn("师徒补给入口未绑定 " + e.GetType().Name); }
        }

        bool SupplyRole(BattleRole role, bool explore = false)
        {
            if (!SuppliesActive || role?.Data == null || string.IsNullOrEmpty(role.Key)) return false;
            if (string.IsNullOrEmpty(role.BattleRecordKey))
                return explore && CoreHelper.IsInModule &&
                    ((CoreHelper.RoleInfos?.TryGetValue(role.Key, out var player) == true && player == role) ||
                     (CoreHelper.NpcRoleInfos?.TryGetValue(role.Key, out var npc) == true && npc == role));
            return Sync.Rooms.TryGetValue(role.BattleRecordKey, out var room) && room.Online &&
                (server ? room.Host?.Ready == true : room.Active) && room.Fight is BattleFightContent fight &&
                Ordinary(fight) && role.CurFightContent == fight && fight.Allies?.Contains(role) == true;
        }
        static bool SupplyIs(MOD_Dynamic_Item item, int id) => item != null && (item.Id == id || item.Config?.ItemId == id);
        static bool Vodka(MOD_Dynamic_Item item) => SupplyIs(item, 885115) || SupplyIs(item, 885215);
        // 885314 教本沿用伏特加的动态治疗选项，只有酒另带精神恢复和醉酒。
        static bool FullHealItem(MOD_Dynamic_Item item) => Vodka(item) || SupplyIs(item, 885314);
        static bool SameSupply(MOD_Dynamic_Item a, MOD_Dynamic_Item b) => ReferenceEquals(a, b) ||
            (a != null && !string.IsNullOrEmpty(a.SourceKey) && a.SourceKey == b?.SourceKey);

        void SupplyList(object self, object[] args, ref object result)
        {
            if (self is not UIItemManagementPanel ui || result is not List<MOD_Dynamic_Item> list) return;
            var actor = ui.CurSelectRole;
            if (!SupplyRole(actor) || actor.Data.Equips == null ||
                !Sync.Rooms.TryGetValue(actor.BattleRecordKey, out var room) || !room.Active ||
                !actor.CurFightContent.CanPlayerControlBattleRole(actor, room.LocalRole)) return;
            foreach (var item in actor.Data.Equips)
                if ((FullHealItem(item) || SupplyIs(item, 885114) || SupplyIs(item, 885214)) &&
                    item.GetCharge(actor.Data) > 0 && item.CheckCanUseInBattle() && !list.Exists(x => SameSupply(item, x)))
                    list.Add(item);
        }
        bool Drink(object self, object[] args, ref object result)
        {
            if (!server || self is not Item_RoleAttrOption { SourceKey: "valenna_vodka_full_heal" } ||
                args?[2] is not BattleRole target || !SupplyRole(target, true)) return true;
            var item = args[0] as MOD_Dynamic_Item;
            var sourceItem = args[3] as MOD_Dynamic_Item;
            if (!FullHealItem(item) && !FullHealItem(sourceItem)) return true;
            const ERoleExtraAttribute hp = ERoleExtraAttribute.CurrentHp;
            int missing = target.Data.GetRoleExtraAttrMaxValue(hp) - target.Data.GetRoleExtraAttrValue(hp);
            result = Task.CompletedTask;
            if (missing > 0)
            {
                var change = Hearts.Attribute(hp, missing);
                change.IsTrackSource = false;
                result = new Item_RoleAttrOption { Datas = { change } }.Run(item, args[1] as BattleRole, target, sourceItem);
            }
            return false;
        }
        void DrunkRoll(object self, object[] args, ref object result)
        {
            if (result is not List<CheckDetailData> details || args?[0] is not BattleRole actor ||
                args[1] is not EDiceValueType type || args[2] is not int id || !SupplyRole(actor, true) ||
                actor.GetBuff(Drunk) is not BuffData drunk || drunk.DisableBuff ||
                actor.Data.CheckDisablePunishDice(type, id) || details.Exists(x => x?.BuffData == drunk)) return;
            details.Add(new CheckDetailData { SourceType = ESourceType.Buff, Id = Drunk, BuffData = drunk, ChangeValue = -1 });
        }

        // 原版分别读取来源与目标的倍率列表。只复制来源本次返回的列表，不向角色写入跨帧的临时减伤。
        void SupplyPenalty(object self, object[] args, ref object result)
        {
            if (!server || !SuppliesActive || self is not DamageChangePercentData outgoing ||
                result is not List<Modifier> current || args?[0] is not string key) return;
            foreach (var room in Sync.Rooms.Values)
            {
                if (room.Fight is not BattleFightContent fight) continue;
                var source = Find(fight, key);
                if (source?.Data?.CauseDamageChangePercentData != outgoing || !SupplyRole(source)) continue;
                var items = source.Data.Equips;
                if (items == null) return;
                int count = (items.Exists(Vodka) ? 1 : 0) + (items.Exists(x => SupplyIs(x, 885314)) ? 1 : 0);
                if (count > 0) result = new List<Modifier>(current)
                {
                    new Modifier { Percent = -.90000004f * count, ChangeByValue = false,
                        DamageTypes = new List<EDamageType> { EDamageType.Ordinary, EDamageType.Explosion, EDamageType.Magic } }
                };
                return;
            }
        }

        // 4.0.2 在副手流程内给 TmpPunishDice 加一，紧接着查询锁定目标。只撤销该次新增的一颗。
        sealed class HandCheck
        {
            internal BattleRole Actor;
            internal DiceResultData Roll;
            internal int Before, Round;
            internal MOD_Dynamic_Item Weapon;
        }
        readonly ConditionalWeakTable<BattleActiveBehaviorData, HandCheck> offhandChecks = new();
        bool StartOffhand(object self, object[] args, ref object result)
        {
            if (!server || args?[0] is not true || self is not BattleActiveBehaviorData action ||
                action.RollDice is not DiceResultData die || !SupplyRole(action.Self)) return true;
            var weapon = action.BattleSkillData?.OffHandWeapon;
            if ((!SupplyIs(weapon, 885211) && !SupplyIs(weapon, 885213)) ||
                action.Self.Data.Weapons?.Exists(w => SameSupply(weapon, w)) != true) return true;
            offhandChecks.Remove(action);
            offhandChecks.Add(action, new HandCheck { Actor = action.Self, Roll = die, Before = die.TmpPunishDice,
                Weapon = weapon, Round = action.Self.CurFightContent.Round });
            return true;
        }
        bool AdjustOffhand(object self, object[] args, ref object result)
        {
            if (args?[0] is not true || self is not BattleActiveBehaviorData action ||
                !offhandChecks.TryGetValue(action, out var check) || action.RollDice != check.Roll ||
                (int)check.Roll.CheckType == 0 || check.Roll.TmpPunishDice != check.Before + 1) return true;
            offhandChecks.Remove(action);
            if (action.Self == check.Actor && SupplyRole(check.Actor) && check.Actor.CurFightContent.Round == check.Round &&
                SameSupply(check.Weapon, action.BattleSkillData?.OffHandWeapon) &&
                check.Actor.Data.Weapons?.Exists(w => SameSupply(check.Weapon, w)) == true)
                check.Roll.TmpPunishDice = check.Before;
            return true;
        }
        void EndOffhand(object self, object[] args, ref object result)
        {
            if (args?[0] is true && self is BattleActiveBehaviorData action && result is Task task &&
                offhandChecks.TryGetValue(action, out var check)) result = Finish();
            async Task Finish()
            {
                try { await task; }
                finally { if (offhandChecks.TryGetValue(action, out var current) && check == current) offhandChecks.Remove(action); }
            }
        }
    }
}
