using System.Collections.Generic;
using System.Threading.Tasks;
using BusCoop;
using Game;
using Game.SkillData;
using MOD;
using ProjectX.Modding;
using UnityEngine;
using Modifier = DamageChangePercentData.DamageChangePercentElement;

public class UIItemManagementPanel { public BattleRole CurSelectRole; }
public class DamageChangePercentData
{
    public class DamageChangePercentElement
    {
        public float Percent;
        public bool ChangeByValue;
        public List<EDamageType> DamageTypes;
    }
}
namespace Game
{
    public partial class BattleRole
    {
        public DamageChangePercentData CauseDamageChangePercentData = new();
        public bool ImmunePenalty;
        public bool CheckDisablePunishDice(EDiceValueType type, int id) => ImmunePenalty;
    }
}
namespace Game.SkillData
{
    public partial class BattleSkillData { public MOD_Dynamic_Item OffHandWeapon; }
}
namespace MOD
{
    public enum ESourceType { Buff }
    public class CheckDetailData
    {
        public ESourceType SourceType;
        public int Id, ChangeValue;
        public BuffData BuffData;
    }
    public class Item_RoleAttrOption
    {
        public string SourceKey;
        public List<ChangeAttrData> Datas = new();
        public Task Run(MOD_Dynamic_Item item, BattleRole source, BattleRole target, MOD_Dynamic_Item from) =>
            target.ChangeAttr(true, Datas[0], SourceKey, false, false);
    }
}

public static partial class Scenarios
{
    static void SupplyTests()
    {
        const string key = "supply-room";
        var ctx = new ModContext();
        var entry = new Entry();
        CoreHelper.IsInNetworkWorld = true;
        CoreHelper.BattleRecords.Clear();
        CoreHelper.Fights.Clear();
        RuntimeModLoader.LoadedMods.Clear();
        foreach (string name in new[] { "BusCombat", "ValennaBattle" })
            RuntimeModLoader.LoadedMods.Add(new Loaded { Id = "cupofchino." + name });
        MultiplayerNetworkManager.Instance = new MultiplayerNetworkManager();
        var fight = new BattleFightContent { Key = key, EnterRoomFinish = true };
        var actor = new HeroRoleData { Key = "alice", BattleRecordKey = key, Speed = 3 };
        fight.Allies.Add(actor);
        CoreHelper.BattleRecords.Add(key, new GameBattleRecord { RecordKey = key, Players = new() { actor.Key } });
        CoreHelper.Fights.Add(key, fight);
        TestItem Item(int id) => new() { Config = new ItemData { ItemId = id }, Charge = 1 };
        var vodka = Item(885215);
        var textbook = Item(885314);
        var cigar = Item(885114);
        var empty = Item(885214);
        empty.Charge = 0;
        var disabled = Item(885115);
        disabled.CanUse = false;
        actor.Equips.AddRange(new[] { vodka, cigar, empty, disabled, Item(10) });
        object After(string name, object self, object result, params object[] args)
        {
            ModHooks.After[name](self, args, ref result);
            return result;
        }
        var original = new List<Modifier> { new() { Percent = .1f } };
        List<Modifier> Outgoing() => (List<Modifier>)After("GetDamageChangeElements",
            actor.CauseDamageChangePercentData, original, actor.Key);
        bool Use(MOD_Dynamic_Item item)
        {
            object result = null;
            var opt = new Item_RoleAttrOption { SourceKey = "valenna_vodka_full_heal" };
            bool pass = ModHooks.Before["VodkaRun"](opt, new object[] { item, actor, actor, null }, ref result);
            return !pass && result is Task { IsCompletedSuccessfully: true };
        }
        int Hand(TestItem item, bool offhand)
        {
            var action = new BattleActiveBehaviorData { Self = actor, BattleSkillData = new BattleSkillData { OffHandWeapon = item } };
            action.RollDice.CheckType = EDiceValueType.Skill;
            action.RollDice.TmpPunishDice = 2;
            object ignored = null;
            var args = new object[] { offhand, false };
            ModHooks.Before["DiceShowAndTriggerEffectProcess"](action, args, ref ignored);
            void Check() => ModHooks.Before["IsOffhandTargetLocked"](action, new object[] { offhand }, ref ignored);
            Check(); // 原版 CanStartAttack 也会询问锁定目标。
            action.RollDice.TmpPunishDice++;
            Check();
            Check();
            After("DiceShowAndTriggerEffectProcess", action, Task.CompletedTask, args);
            return action.RollDice.TmpPunishDice;
        }
        try
        {
            entry.OnLoad(ctx);
            for (int i = 0; i < 7; i++) { Time.realtimeSinceStartup += .3f; ctx.Tick(); }
            Test(Sync.Local(key) != null, "补给测试握手");
            var panel = new UIItemManagementPanel { CurSelectRole = actor };
            var menu = new List<MOD_Dynamic_Item> { cigar };
            After("_GetCanUseItemsInBattle", panel, menu);
            Test(menu.Count == 2 && menu[1] == vodka, "装备补给去重，跳过空充能、禁用和普通物品");
            var penalty = Outgoing();
            Test(penalty.Count == 2 && penalty[1].Percent == -.90000004f && penalty[1].DamageTypes.Count == 3 &&
                original.Count == 1, "两种伏特加仅产生一份降伤，原伤害列表不变");
            actor.Equips.Add(textbook);
            Test(Outgoing()[1].Percent == -.90000004f * 2 && After("GetDamageChangeElements",
                new DamageChangePercentData(), original, actor.Key) == original, "教材单独计入，不影响受伤倍率");
            Test(!Use(cigar) && Use(vodka) && actor.Net(ERoleExtraAttribute.CurrentHp) == 7, "伏特加按缺失生命治疗");
            actor.Speed = 9;
            Test(Use(textbook) && actor.Net(ERoleExtraAttribute.CurrentHp) == 8, "教本同用动态治疗选项");
            actor.Speed = 10;
            Test(Use(vodka) && actor.Net(ERoleExtraAttribute.CurrentHp) == 8, "满生命不重复治疗");
            actor.Buffs[885150] = new BuffData(885150);
            var rolls = new List<CheckDetailData>();
            void Roll() => After("GetDiceChangeDetailList", null, rolls, actor, EDiceValueType.Skill, 1);
            Roll(); Roll();
            Test(rolls.Count == 1 && rolls[0].ChangeValue == -1, "醉酒只加一次惩罚骰");
            rolls.Clear();
            actor.ImmunePenalty = true;
            Roll();
            Test(rolls.Count == 0, "惩罚骰免疫优先");
            var gun = Item(885211);
            var blade = Item(885213);
            actor.Weapons.AddRange(new[] { gun, blade });
            Test(Hand(gun, true) == 2 && Hand(blade, true) == 2 && Hand(blade, false) == 3 &&
                Hand(Item(885211), true) == 3, "只免实际装备的副手新增一颗，不抵消其他惩罚");
            CoreHelper.IsInNetworkWorld = false;
            Test(!Use(vodka) && Outgoing() == original && Hand(gun, true) == 3, "退回单机后立即停用补给及武器干预");
        }
        finally
        {
            entry.OnUnload();
            CoreHelper.IsInNetworkWorld = true;
        }
    }
}
