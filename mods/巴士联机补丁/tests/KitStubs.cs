using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Game;
using MOD;
using ProjectX.Modding;

namespace BusCoop
{
    public sealed partial class Entry
    {
        internal static string StubKitKey(int id) => kitKeys.TryGetValue(id, out string key) ? key : "test_" + id;
    }
}
public static class GameHelper
{
    public static int UniqueKeyToInt(string key)
    {
        int result = 17;
        foreach (char c in key) result = unchecked(result * 31 + c);
        return result;
    }
}

// 只替代原版网络世界、物品工厂和物品操作。发给谁、发什么、能否穿戴及去重均由正式代码判断。
public sealed class ModuleInfoRecord
{
    public readonly Dictionary<string, string> Flags = new();
    public bool TryGetPlayerRoleContentStorage(string key, out string value) => Flags.TryGetValue(key, out value);
    public void SetPlayerRoleContentStorage(string key, string value) => Flags[key] = value;
}
public sealed class KitWorld
{
    public bool IsInitOver;
}
public partial class MultiplayerNetworkManager
{
    public MultiplayerNetworkManager ServerDynamicDatas => this;
    public readonly Dictionary<string, string> RoomPlayerData = new();
}
public static partial class CoreHelper
{
    public static Dictionary<string, string> BuildRoomLiveToSavedPlayerIdMap(Dictionary<string, string> room) =>
        room == null ? new() : new(room);
    public static bool IsNetSyncState, IsServerOrSingle, IsInModule, IsInNetworkHall, CanTriggerWorldEffects;
    public static KitWorld WorldInstance = new();
    public static ModuleInfoRecord ModuleInfo;
    public static Dictionary<string, BattleRole> RoleInfos = new(), NpcRoleInfos = new();
    public static Dictionary<string, RoleItemRecord> RoleItems = new();
}
public sealed class RoleItemRecord
{
    public List<MOD_Dynamic_Item> BagItems = new(), Equips = new(), Weapons = new() { new(), new() };
}
public static class RoleData
{
    public static void AddItemRecord(string key) => CoreHelper.RoleItems.TryAdd(key, new());
}
namespace Game
{
    public partial class BattleRole
    {
        public List<string> TeamMate = new(), BackupTeamMate = new();
        public TaskCompletionSource<bool> DelayItem;
        public int RejectItem, RejectEquip, RejectCharge, InterruptAfterItem;
        public Task AddBuff(BattleRole source, int id, bool showChangeTip) => AddBuff(source, id);
        public async Task AddItem(MOD_Dynamic_Item item, bool showAddItemTip, bool triggerAutoEquip, bool showStoryPropNotice)
        {
            if (showAddItemTip || triggerAutoEquip || showStoryPropNotice) throw new InvalidOperationException();
            var target = CoreHelper.RoleItems[Key];
            if (DelayItem != null) await DelayItem.Task;
            if (RejectItem != item.Config.ItemId) target.BagItems.Add(item);
            if (InterruptAfterItem == item.Config.ItemId) BattleRecordKey = "story";
        }
    }
}
namespace MOD
{
    public enum EEquipType { None, Book, Cloth }
    public sealed class ItemData
    {
        public int ItemId;
        public string UniqueKey;
        public int ChargingCount;
        public bool IsCantDisboard;
        public object Weapon;
        public int GetUniqueId() => UniqueKey == null ? ItemId + 1000000 : GameHelper.UniqueKeyToInt(UniqueKey);
    }
}
public partial class ResManager
{
    public ItemResFactory ItemFactory = new();
}
public sealed class ItemResFactory
{
    public readonly List<ItemData> UGC = new();
    public int Missing;
    public ItemData Find(int id)
    {
        object value = null;
        if (ModHooks.Before.TryGetValue("Find", out var lookup) && !lookup(this, new object[] { id }, ref value))
            return (ItemData)value;
        if (id == Missing) return null;
        if (id < 0 || id > 999999) return null;
        var t = new ItemData
        {
            ItemId = id,
            UniqueKey = BusCoop.Entry.StubKitKey(id),
            ChargingCount = id switch { 885114 or 885214 => 3, 885115 or 885215 or 886118 or 885314 => 1, _ => 0 },
            Weapon = id is 886119 or 886362 or 885111 or 885113 or 885310 or 885311 or 885211 or 885213 or 101 ? new object() : null,
            IsCantDisboard = id is 886119 or 886362 or 886112 or 885112
        };
        UGC.Add(t);
        return t;
    }
    public MOD_Dynamic_Item GetData(ItemData item) => new()
    {
        Id = item.GetUniqueId(), Config = item, Charge = item.ChargingCount, SourceKey = Guid.NewGuid().ToString("N")
    };
}
public class DiceValueData { }
public class MOD_Dynamic_Item
{
    public DiceValueData DamageDice;
    public int Id, Charge;
    public string SourceKey;
    public bool CanUse = true;
    public bool CheckCanUseInBattle() => CanUse;
    public ItemData Config;
    public bool IsLockedOnNpc;
    public bool IsNeedBoth => Config?.ItemId is 886119 or 886362;
    public EEquipType EquipType => Config?.ItemId switch
    {
        886112 or 885315 or 102 => EEquipType.Book,
        885112 => EEquipType.Cloth,
        _ => EEquipType.None
    };
    public int GetCharge(BattleRole _) => Charge;
    public Task SetCharge(BattleRole actor, int value, bool replace)
    {
        if (actor.RejectCharge != Config?.ItemId) Charge = value;
        return Task.CompletedTask;
    }
    public Task EquipWeapon(BattleRole a, int index, bool ask)
    {
        var items = CoreHelper.RoleItems[a.Key];
        if (a.RejectEquip == Config.ItemId) throw new InvalidOperationException();
        if (ask || items.Weapons[index].Id != 0 || !items.BagItems.Remove(this)) throw new InvalidOperationException();
        items.Weapons[index] = this;
        return Task.CompletedTask;
    }
    public Task UnEquipWeapon(BattleRole a, bool clear)
    {
        var items = CoreHelper.RoleItems[a.Key];
        items.Weapons[items.Weapons.IndexOf(this)] = new MOD_Dynamic_Item();
        items.BagItems.Add(this);
        return Task.CompletedTask;
    }
    public Task EquipItem(BattleRole a, bool ask)
    {
        var items = CoreHelper.RoleItems[a.Key];
        if (a.RejectEquip == Config.ItemId) throw new InvalidOperationException();
        if (ask || !items.BagItems.Remove(this)) throw new InvalidOperationException();
        items.Equips.Add(this);
        return Task.CompletedTask;
    }
    public Task UnEquipItem(BattleRole a, bool clear)
    {
        var items = CoreHelper.RoleItems[a.Key];
        if (IsLockedOnNpc || !items.Equips.Remove(this)) throw new InvalidOperationException();
        items.BagItems.Add(this);
        return Task.CompletedTask;
    }
}
