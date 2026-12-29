using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Game;
using MOD;
using UnityEngine;

namespace BusCoop
{
    public sealed partial class Entry
    {
        // 新领用直接用武器表。已持有旧形态时沿用原物品和 SourceKey。
        static readonly int[] IndexKit = { 886119, 886112, 886113, 886114, 886115, 886116, 886117, 886118 };
        static readonly int[] IndexTemplates = IndexKit.Concat(new[] { 886111, 886361, 886362 }).ToArray();
        static readonly int[] MasterKit = { 885111, 885113, 885116, 885112, 885316 };
        static readonly int[] PupilKit = { 885310, 885311, 885312, 885313, 885315, 885314, 885316 };
        static readonly int[] PurgerKit = { 885211, 885213, 885214, 885215, 885216 };
        static readonly int[] FamilyKit = { 885114, 885115 };
        static readonly int[] ThumbKits = MasterKit.Concat(PupilKit).Concat(PurgerKit).Concat(FamilyKit)
            .Concat(new[] { 885157 }).Distinct().ToArray();
        readonly Dictionary<int, ItemData> kitTemplates = new();
        readonly Dictionary<BattleRole, KitDelivery> deliveries = new();
        ModuleInfoRecord kitRecord;
        float nextKitScan, nextKitLoad;

        void StopKits()
        {
            kitRecord = null;
            deliveries.Clear();
            kitTemplates.Clear();
            nextKitScan = nextKitLoad = 0;
        }

        // 工坊存档和网络快照可能只带 UniqueKey 派生的实例 Id。双方先按数字文件名装入原版工厂。
        void LoadKitTemplates(IEnumerable<int> ids)
        {
            var factory = Singleton<ResManager>.Instance.Data?.ItemFactory;
            if (factory == null) return;
            foreach (int id in ids)
            {
                if (kitTemplates.ContainsKey(id)) continue;
                try
                {
                    var item = KitTemplate(factory, id);
                    if (item != null) kitTemplates[id] = item;
                    else Warn("暂未取得行装模板 " + id + "，等待重试");
                }
                catch (Exception ex) { Warn("读取行装模板 " + id + " 失败 " + ex.GetType().Name); }
            }
        }

        static bool Partner(BattleRole actor) =>
            actor.Data is PartnerRoleData || actor.Data?.ConfigData is PartnerData;
        static bool Staff(int id) => id is 886111 or 886119 or 886361 or 886362;
        static int StaffWeapon(int id) => id is 886361 or 886362 ? 886362 : 886119;
        // Config 是不入档的实例缓存。旧杖从饰品切到武器后，两个端都要恢复武器配置。
        // 只补本机已识别的行装，背包和栏位仍由房主通过原生操作同步。
        void RestoreKitConfigs()
        {
            if (CoreHelper.RoleItems == null) return;
            foreach (var a in KitRoster().Distinct())
            {
                if (string.IsNullOrEmpty(a?.Data?.Key) || !CoreHelper.RoleItems.TryGetValue(a.Data.Key, out var items) ||
                    items?.BagItems == null || items.Equips == null || items.Weapons == null) continue;
                void Restore(MOD_Dynamic_Item x, bool weapon)
                {
                    if (x == null || x.Id == 0) return;
                    int id = kitNumbers.TryGetValue(x.Id, out int number) ? number : x.Id;
                    if (!kitTemplates.TryGetValue(id, out var template)) return;
                    if (weapon && (id is 886111 or 886361) && Combat.Identify(a, cast) == Fighter.Rien &&
                        kitTemplates.TryGetValue(StaffWeapon(id), out var hand))
                    {
                        if (x.Config?.ItemId != hand.ItemId)
                        {
                            x.Config = hand;
                            x.DamageDice = new DiceValueData();
                        }
                    }
                    else if (x.Config == null) x.Config = template;
                }
                foreach (var item in items.Weapons) Restore(item, true);
                foreach (var item in items.Equips) Restore(item, false);
                foreach (var item in items.BagItems) Restore(item, false);
            }
        }

        bool MayGiveKits() => running && server && context?.Network.IsServer == true &&
            context.Network.IsConnected && ReferenceEquals(world, CoreHelper.World) && CoreHelper.IsInNetworkWorld &&
            CoreHelper.IsNetSyncState && CoreHelper.IsServerOrSingle && CoreHelper.IsInModule &&
            !CoreHelper.IsInNetworkHall && CoreHelper.WorldInstance?.IsInitOver == true && CoreHelper.CanTriggerWorldEffects;

        static IEnumerable<BattleRole> KitRoster()
        {
            // GetAllTeamRoleList 只取本机视角。沿每位玩家的正式队伍和后备队伍找伙伴，排除场景 NPC。
            var heroes = CoreHelper.RoleInfos;
            if (heroes == null) yield break;
            foreach (BattleRole actor in heroes.Values.ToArray())
            {
                if (actor?.Data is not HeroRoleData hero || Partner(actor)) continue;
                yield return actor;
                foreach (var list in new[] { hero.TeamMate, hero.BackupTeamMate })
                    if (list != null && CoreHelper.NpcRoleInfos != null)
                        foreach (string key in list.ToArray())
                            if (!string.IsNullOrEmpty(key) && CoreHelper.NpcRoleInfos.TryGetValue(key, out var partner))
                                yield return partner;
            }
        }

        void TickKits()
        {
            if (cast == Cast.None || !Singleton<ResManager>.HasInstance) return;
            float now = Time.realtimeSinceStartup;
            if (now >= nextKitLoad)
            {
                nextKitLoad = now + 4;
                if ((cast & Cast.Index) != 0) LoadKitTemplates(IndexTemplates);
                if ((cast & Cast.Thumb) != 0) LoadKitTemplates(ThumbKits);
                RestoreKitConfigs();
            }
            if (now < nextKitScan || !MayGiveKits()) return;
            var record = CoreHelper.ModuleInfo;
            if (record == null || CoreHelper.RoleItems == null) return;
            if (!ReferenceEquals(kitRecord, record))
            {
                deliveries.Clear();
                kitRecord = record;
            }
            nextKitScan = now + 1;
            foreach (var a in KitRoster().Distinct().ToArray())
            {
                if (a?.Data?.Traits == null || a.IsSummonRole || a.IsDeath || string.IsNullOrEmpty(a.Data.Key) ||
                    !string.IsNullOrEmpty(a.BattleRecordKey)) continue;
                if (deliveries.TryGetValue(a, out var prev) && (prev.Busy || now < prev.RetryAt)) continue;
                var type = Combat.Identify(a, cast);
                bool Has(int id) => (cast & Cast.Thumb) != 0 && a.Data.Traits.Exists(t => t?.Id == id);
                bool purger = Has(885203), family = Has(885144);
                if (type == Fighter.None && !purger && !family) continue;
                if (prev != null && prev.Done && prev.Kind == type && prev.Family == family && prev.Purger == purger) continue;
                var key = a.Data.Key;
                if (!CoreHelper.RoleItems.ContainsKey(key)) RoleData.AddItemRecord(key);
                if (!CoreHelper.RoleItems.TryGetValue(key, out var items) || items?.BagItems == null ||
                    items.Weapons == null || items.Equips == null) continue;
                var task = new KitDelivery(this, a, items, type, purger, family);
                deliveries[a] = task;
                // 原版写背包和穿戴都有异步事件。每次只启动一个角色，绝不让战斗回调等待。
                _ = task.Run();
                nextKitScan = now + .25f;
                break;
            }
        }

        sealed class KitDelivery
        {
            readonly Entry entry;
            readonly BattleRole actor;
            readonly RoleItemRecord items;
            readonly ModuleInfoRecord module;
            readonly string key, ledger, legacy;
            readonly int[] gear;
            internal readonly Fighter Kind;
            internal readonly bool Purger, Family;
            internal bool Busy, Done;
            internal float RetryAt;
            int added;

            internal KitDelivery(Entry e, BattleRole a, RoleItemRecord inventory, Fighter type, bool purger, bool family)
            {
                entry = e;
                actor = a;
                items = inventory;
                module = e.kitRecord;
                key = a.Data.Key;
                (ledger, legacy) = LedgerFor(a, module, key);
                Kind = type;
                Purger = purger;
                Family = family;
                gear = type switch { Fighter.Rien => IndexKit, Fighter.Valenna => MasterKit,
                    Fighter.Lucio => PupilKit, _ => Array.Empty<int>() };
            }

            // 0.6.0 旧账只读。新账使用摘要，避免把角色库键和原始席位写入同步的剧本内容。
            static string TagFor(string text) => Wire.Hash(Encoding.UTF8.GetBytes(text));
            static (string current, string legacy) LedgerFor(BattleRole actor, ModuleInfoRecord module, string key)
            {
                string card = actor.Data.RoleLibraryKey;
                if (Partner(actor))
                    return ("buscoop.kit2/n/" + TagFor(key) + "/",
                        "buscoop.kit/partner/" + (string.IsNullOrEmpty(card) ? key : card) + "/");
                // 原生读档可以更换玩家键，用房间的存档映射识别原席位，不能拿临时客户端编号记账。
                var room = MultiplayerNetworkManager.Instance.ServerDynamicDatas?.RoomPlayerData;
                var saved = room == null ? null : CoreHelper.BuildRoomLiveToSavedPlayerIdMap(room);
                string seat = saved != null && saved.TryGetValue(key, out var original) && !string.IsNullOrEmpty(original) ? original : key;
                string seatTag = TagFor(seat);
                const string prefix = "buscoop.kit/hero/";
                if (string.IsNullOrEmpty(card)) return ("buscoop.kit2/s/" + seatTag + "/", prefix + seat + "/");
                string root = "buscoop.kit2/h/" + TagFor(card) + "/", prior = prefix + card + "/";
                // 第一位持有人沿用按卡记账的旧位置。相同底卡晚加入时单独分账，离队后重进仍查原账。
                if (!module.TryGetPlayerRoleContentStorage(root + "first", out string first))
                {
                    first = module.TryGetPlayerRoleContentStorage(prior + "first", out string old) &&
                        !string.IsNullOrEmpty(old) ? TagFor(old) : seatTag;
                    module.SetPlayerRoleContentStorage(root + "first", first);
                }
                if (first == seatTag) return (root, prior);
                string copy = root + "copy/" + seatTag + "/", oldCopy = prior + "copy/" + seat + "/";
                if (module.TryGetPlayerRoleContentStorage(copy + "issued", out _) ||
                    module.TryGetPlayerRoleContentStorage(oldCopy + "issued", out _)) return (copy, oldCopy);
                if (!CoreHelper.RoleInfos.Values.Any(other => !ReferenceEquals(other, actor) &&
                    other?.Data?.RoleLibraryKey == card)) return (root, prior);
                module.SetPlayerRoleContentStorage(copy + "issued", "1");
                return (copy, oldCopy);
            }

            bool Current() => entry.deliveries.TryGetValue(actor, out var job) && ReferenceEquals(job, this) &&
                entry.running && entry.server && entry.context?.Network.IsServer == true && CoreHelper.IsInNetworkWorld &&
                ReferenceEquals(entry.world, CoreHelper.World) && ReferenceEquals(CoreHelper.ModuleInfo, module) && actor.Data?.Key == key &&
                CoreHelper.RoleItems != null && CoreHelper.RoleItems.TryGetValue(key, out var now) && ReferenceEquals(now, items);
            bool Safe()
            {
                if (!Current() || !entry.MayGiveKits() || actor.IsDeath || !string.IsNullOrEmpty(actor.BattleRecordKey) ||
                    CoreHelper.RoleInfos == null) return false;
                if (!Partner(actor))
                    return CoreHelper.RoleInfos.Values.Any(a => ReferenceEquals(a, actor));
                return CoreHelper.NpcRoleInfos != null && CoreHelper.NpcRoleInfos.TryGetValue(key, out var npc) &&
                    ReferenceEquals(npc, actor) && CoreHelper.RoleInfos.Values.Any(a => a?.Data is HeroRoleData hero &&
                        (hero.TeamMate?.Contains(key) == true || hero.BackupTeamMate?.Contains(key) == true));
            }
            string State(int id) => module.TryGetPlayerRoleContentStorage(ledger + id, out string value) ? value :
                module.TryGetPlayerRoleContentStorage(legacy + id, out _) ? "1" : null;
            bool Received(int id) => State(id) == "1";
            void Mark(int id) => module.SetPlayerRoleContentStorage(ledger + id, "1");
            static bool Empty(MOD_Dynamic_Item item) => item == null || item.Id == 0;
            bool Match(MOD_Dynamic_Item item, int id) => !Empty(item) &&
                (id == 886119 ? Staff(entry.KitNumber(item)) : entry.KitNumber(item) == id);
            static bool Same(MOD_Dynamic_Item x, MOD_Dynamic_Item y) => ReferenceEquals(x, y) ||
                (!Empty(x) && !Empty(y) && !string.IsNullOrEmpty(x.SourceKey) && x.SourceKey == y.SourceKey);
            static bool Wear(int id) => id is 886119 or 886112 or 885111 or 885113 or 885116 or 885112 or
                885310 or 885311 or 885312 or 885313 or 885315;

            internal async Task Run()
            {
                Busy = true;
                try
                {
                    bool complete = true;
                    var all = gear.AsEnumerable();
                    if (Purger) all = all.Concat(PurgerKit);
                    if (Family) all = all.Concat(FamilyKit);
                    foreach (int id in all)
                    {
                        if (!Safe()) return;
                        if (Received(id)) continue;
                        try { if (!await Give(id)) complete = false; }
                        catch (Exception ex)
                        {
                            complete = false;
                            entry.Warn("联机行装 " + id + " 未完成 " + ex.GetType().Name);
                        }
                    }
                    if (!Safe()) return;
                    if (Family && !Received(0))
                    {
                        var gold = Hearts.Attribute(ERoleExtraAttribute.Gold, 1000);
                        gold.IsTrackSource = false;
                        await actor.Data.ChangeAttr(true, gold, "", false, false);
                        if (!Current()) return;
                        Mark(0);
                    }
                    // 进入剧本时的家族补给独立于战斗开始补弹。读档和物品重试都保留已消耗的弹量。
                    const int ammo = 885137;
                    if (Family && !Received(ammo))
                    {
                        if (!Safe()) return;
                        var magazine = actor.GetBuff(ammo);
                        if (magazine == null) await actor.AddBuff(actor, ammo, showChangeTip: false);
                        else if (magazine.CurLayer < 10)
                            await magazine.ChangeLayer(actor, 10 - magazine.CurLayer, false, false);
                        if (!Current()) return;
                        if (actor.GetBuff(ammo)?.CurLayer == 10) Mark(ammo);
                        else complete = false;
                    }
                    Done = complete;
                    if (added > 0) entry.Log("房主已发放联机行装 " + Kind + "，新增 " + added + " 件");
                }
                catch (Exception ex) { entry.Warn("联机行装待重试 " + ex.GetType().Name); }
                finally { RetryAt = Time.realtimeSinceStartup + 3; Busy = false; }
            }

            // "1" 表示已结束；"p/…" 表示已入包、待确认充能或穿戴；"r/…" 表示最后一次换装重试。
            // 仅追踪这件物品。已转交、已消耗时不追发，也不接管后来取得的同类物品。
            static string InstanceTag(MOD_Dynamic_Item item) =>
                TagFor(string.IsNullOrEmpty(item.SourceKey) ? item.Id.ToString() : item.SourceKey);

            async Task<bool> Give(int id)
            {
                if (!entry.kitTemplates.TryGetValue(id, out var template)) return false;
                string state = State(id);
                bool IsItem(MOD_Dynamic_Item x) => Match(x, id) &&
                    (state == null || (state.Length > 2 && InstanceTag(x) == state.Substring(2)));
                MOD_Dynamic_Item Find()
                {
                    var all = items.Weapons.Concat(items.Equips).Concat(items.BagItems);
                    if (id == 886119)
                    {
                        var better = all.FirstOrDefault(x => IsItem(x) && entry.KitNumber(x) is 886361 or 886362);
                        if (better != null) return better;
                    }
                    return all.FirstOrDefault(IsItem);
                }
                int charge = template.ChargingCount;
                bool wear = Wear(id);
                void Register(MOD_Dynamic_Item found)
                {
                    // 新物品通常已由 Install 充满。若此刻开战，不能在战后把本场消耗再次补回。
                    if (!wear && (charge <= 0 || found.GetCharge(actor.Data) >= charge)) { Mark(id); state = "1"; return; }
                    state = "p/" + InstanceTag(found);
                    module.SetPlayerRoleContentStorage(ledger + id, state);
                }
                var item = Find();
                if (state == null)
                {
                    if (item != null) Register(item);
                    else
                    {
                        var instance = Singleton<ResManager>.Instance.Data.ItemFactory.GetData(template);
                        if (instance == null) return false;
                        try
                        {
                            await actor.Data.AddItem(instance, showAddItemTip: false, triggerAutoEquip: false, showStoryPropNotice: false);
                        }
                        finally
                        {
                            // 原生事件可能在实际入包之后切入战斗，甚至抛错。登记不能受空闲条件影响。
                            if (Current() && (item = Find()) != null)
                            {
                                Register(item);
                                added++;
                            }
                        }
                        if (!Current()) return false;
                        if (item == null)
                        {
                            entry.Warn("联机行装未进入本人背包 " + id + "，等待重试");
                            return false;
                        }
                    }
                }
                else if (item == null)
                {
                    Mark(id);
                    return true;
                }
                if (state == "1") return true;
                if (!Safe()) return false;
                if (item.Config == null && entry.kitTemplates.TryGetValue(entry.KitNumber(item), out var config))
                    item.Config = config;
                if (charge > 0 && item.GetCharge(actor.Data) < charge)
                {
                    await item.SetCharge(actor, charge, false);
                    if (!Current()) return false;
                    item = Find();
                    if (item != null && item.GetCharge(actor.Data) < charge) return false;
                }
                if (wear && item != null)
                {
                    if (!Safe()) return false;
                    bool weapon = id is 886119 or 885111 or 885113 or 885310 or 885311;
                    bool finished = false;
                    try { finished = await Equip(item, weapon, id); }
                    catch (Exception ex) { entry.Warn("联机换装未完成 " + id + " " + ex.GetType().Name); }
                    if (!Current()) return false;
                    if (!(weapon ? items.Weapons : items.Equips).Exists(IsItem))
                    {
                        if (!Safe()) return false;
                        if (!finished && !state.StartsWith("r/", StringComparison.Ordinal))
                        {
                            module.SetPlayerRoleContentStorage(ledger + id, "r/" + InstanceTag(item));
                            return false;
                        }
                        entry.Warn("联机专属装备保留在背包，请检查栏位 " + id);
                    }
                }
                Mark(id);
                return true;
            }

            async Task<bool> Equip(MOD_Dynamic_Item item, bool weapon, int id)
            {
                int form = entry.KitNumber(item);
                bool convert = id == 886119 && (form is 886111 or 886361);
                var slots = weapon ? items.Weapons : items.Equips;
                if (slots.Exists(x => Same(x, item))) return true;
                bool fromAccessory = convert && items.Equips.Exists(x => Same(x, item));
                if (item.IsLockedOnNpc || (!fromAccessory && !items.BagItems.Exists(x => Same(x, item)))) return true;
                var config = item.Config;
                if (convert && !entry.kitTemplates.TryGetValue(StaffWeapon(form), out config)) return false;
                if (config == null) return false;
                bool Protected(MOD_Dynamic_Item x) => !Empty(x) && (x.IsLockedOnNpc || x.Config == null ||
                    x.Config.IsCantDisboard || gear.Any(n => Match(x, n)));
                int slot = 0;
                var old = new List<(MOD_Dynamic_Item item, int slot)>();
                if (weapon)
                {
                    if (config.Weapon == null) return true;
                    if (convert || item.IsNeedBoth)
                    {
                        for (int i = 0; i < slots.Count; i++)
                            if (!Empty(slots[i]) && !old.Any(x => Same(x.item, slots[i]))) old.Add((slots[i], i));
                    }
                    else
                    {
                        slot = slots.FindIndex(x => x?.IsNeedBoth == true);
                        if (slot < 0) slot = slots.FindIndex(Empty);
                        if (slot < 0) slot = slots.Count < 2 ? slots.Count : slots.FindIndex(x => !Protected(x));
                        if (slot < 0 || slot >= 2) return true;
                        if (slot < slots.Count && !Empty(slots[slot])) old.Add((slots[slot], slot));
                    }
                }
                else if (item.EquipType != EEquipType.None)
                {
                    var prior = slots.Find(x => !Empty(x) && x.EquipType == item.EquipType);
                    if (prior != null) old.Add((prior, 0));
                }
                else
                {
                    var accessories = slots.Where(x => !Empty(x) && x.EquipType == EEquipType.None).ToList();
                    if (accessories.Count >= 4)
                    {
                        var prior = accessories.FindLast(x => !Protected(x));
                        if (prior == null) return true;
                        old.Add((prior, 0));
                    }
                }
                if (old.Any(x => Protected(x.item))) return true;
                var original = item.Config;
                try
                {
                    if (fromAccessory)
                    {
                        if (original == null || original.IsCantDisboard) return true;
                        await item.UnEquipItem(actor, true);
                        if (!Safe() || items.Equips.Exists(x => Same(item, x))) return false;
                    }
                    foreach (var pair in old)
                    {
                        if (!Safe()) return false;
                        var previous = slots.Find(x => Same(x, pair.item));
                        if (previous == null || Protected(previous)) return false;
                        if (weapon) await previous.UnEquipWeapon(actor, true);
                        else await previous.UnEquipItem(actor, true);
                        if (slots.Exists(x => Same(x, pair.item))) return false;
                    }
                    if (!Safe()) return false;
                    var bagItem = items.BagItems.Find(x => Same(item, x));
                    if (bagItem == null) return false;
                    if (convert)
                    {
                        bagItem.Config = config;
                        bagItem.DamageDice = new DiceValueData();
                    }
                    if (weapon) await bagItem.EquipWeapon(actor, slot, false);
                    else await bagItem.EquipItem(actor, false);
                    return slots.Exists(x => Same(x, item));
                }
                finally
                {
                    if (Current() && !slots.Exists(x => Same(x, item)))
                    {
                        var bagItem = items.BagItems.Find(x => Same(x, item));
                        if (convert && bagItem != null) bagItem.Config = original;
                        foreach (var prior in old)
                        {
                            var restore = items.BagItems.Find(x => Same(x, prior.item));
                            if (!Safe() || restore == null || slots.Exists(x => Same(x, restore))) continue;
                            if (weapon && Empty(slots.ElementAtOrDefault(prior.slot)))
                                await restore.EquipWeapon(actor, prior.slot, false);
                            else if (!weapon) await restore.EquipItem(actor, false);
                        }
                        if (fromAccessory && Safe() && bagItem != null && !items.Equips.Exists(x => Same(x, item)))
                            await bagItem.EquipItem(actor, false);
                    }
                }
            }
        }
    }
}
