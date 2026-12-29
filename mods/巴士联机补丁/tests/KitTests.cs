using System;
using System.Linq;
using Game;
using MOD;
using BusCoop;
using ProjectX.Modding;
using UnityEngine;

public static partial class Scenarios
{
    static void KitScenarios()
    {
        RuntimeModLoader.LoadedMods.Clear();
        foreach (var name in new[] { "BusCombat", "RienPartner", "ValennaBattle", "RienInvestigator",
            "ValennaInvestigator", "LucioInvestigator" })
            RuntimeModLoader.LoadedMods.Add(new Loaded { Id = "cupofchino." + name });
        MultiplayerNetworkManager.Instance = new();
        CoreHelper.BattleRecords.Clear();
        CoreHelper.Fights.Clear();
        CoreHelper.World = new object();
        CoreHelper.ModuleInfo = new();
        CoreHelper.IsInNetworkWorld = CoreHelper.IsInModule = CoreHelper.IsNetSyncState = true;
        CoreHelper.CanTriggerWorldEffects = CoreHelper.IsServerOrSingle = true;
        CoreHelper.WorldInstance.IsInitOver = false;
        var factory = Singleton<ResManager>.Instance.ItemFactory = new ItemResFactory { Missing = 885314 };
        var entry = new Entry();
        var ctx = new ModContext { IsServer = false, LocalClientId = 3 };
        entry.OnLoad(ctx);
        int savedBlade = GameHelper.UniqueKeyToInt("valenna_stage_blade");
        var cold = factory.Find(savedBlade);
        Test(factory.Find(GameHelper.UniqueKeyToInt("valenna_imperfect_precognition_eye"))?.ItemId == 885157,
            "残缺预知眼冷读档能恢复装备配置");
        object quiet = null, asynchronous = null;
        Test(cold?.ItemId == 885111 && !ModHooks.Before["TryFindQuiet"](factory, new object[] { savedBlade }, ref quiet) &&
            ReferenceEquals(quiet, cold) && !ModHooks.Before["FindAsync"](factory, new object[] { savedBlade }, ref asynchronous) &&
            asynchronous is System.Threading.Tasks.Task<ItemData> task && ReferenceEquals(task.GetAwaiter().GetResult(), cold),
            "首次更新前，存档派生 Id 的三条读取入口复用经核对的工坊模板");
        CoreHelper.IsInNetworkWorld = false;
        Test(factory.Find(savedBlade) == null && factory.Find(101).ItemId == 101, "联机物品索引不接管单机或其他物品");
        CoreHelper.IsInNetworkWorld = true;
        void Tick(int n = 1)
        {
            for (int i = 0; i < n; i++) { Time.realtimeSinceStartup += .5f; ctx.Tick(); }
        }
        HeroRoleData Hero(string id, string model, int career, params int[] traits)
        {
            var a = new HeroRoleData
            {
                Key = id, RoleLibraryKey = "card-" + id, Custom_ProfessionId = career,
                Custom_RoleModelName = model, Traits = traits.Select(t => new Trait { Id = t, IsInitGet = true }).ToList()
            };
            CoreHelper.RoleInfos[id] = a;
            return a;
        }
        var rien = Hero("alice", "rien_investigator_v1", 886502, 886141, 886149);
        var master = Hero("ben", "valenna_investigator_v1", 886512, 885141, 885156, 885144, 885203);
        var lucio = Hero("coco", "lucio_investigator_v1", 886522, 885321, 885325);
        var purger = Hero("hero", "", 0, 885203);
        var plain = Hero("plain", "rien_investigator_v1", 886502);
        CoreHelper.NpcRoleInfos["p"] = new PartnerRoleData { Key = "p", Traits = new() { new() { Id = 885203 } } };
        CoreHelper.NpcRoleInfos["enemy"] = new PartnerRoleData { Key = "enemy", ConfigId = 885101 };
        plain.BackupTeamMate.Add("p");
        Tick();
        Test(factory.UGC.Exists(x => x.ItemId == 886119) && CoreHelper.RoleItems.Count == 0,
            "访客只读取工坊物品模板");
        CoreHelper.WorldInstance.IsInitOver = true;
        Tick(2);
        Test(CoreHelper.RoleItems.Count == 0, "客户端不能给角色写入行装");
        ctx.IsServer = true;
        ctx.LocalClientId = 0;
        CoreHelper.IsInNetworkHall = true;
        Tick();
        CoreHelper.IsInNetworkHall = false;
        CoreHelper.WorldInstance.IsInitOver = false;
        Tick();
        Test(CoreHelper.RoleItems.Count == 0, "联机大厅与世界初始化期间不发放");
        CoreHelper.WorldInstance.IsInitOver = true;
        RoleData.AddItemRecord(rien.Key);
        var bag = CoreHelper.RoleItems[rien.Key];
        var first = bag.Weapons[0] = factory.GetData(factory.Find(101));
        var second = bag.Weapons[1] = factory.GetData(factory.Find(101));
        var bound = factory.GetData(factory.Find(102));
        bound.IsLockedOnNpc = true;
        bag.Equips.Add(bound);
        lucio.BattleRecordKey = "fight";
        purger.RejectItem = 885214;
        Tick(8);
        Test(bag.Weapons[0].Config?.ItemId == 886119 && bag.Weapons[1].Id == 0 && bag.BagItems.Contains(first) &&
            bag.BagItems.Contains(second), "双蛇杖使用双手武器表，两把旧武器完整入包");
        Test(bag.Equips.Contains(bound) && bag.BagItems.Exists(x => x.Config.ItemId == 886112) &&
            bag.BagItems.Single(x => x.Config.ItemId == 886118).Charge == 1, "保留锁定栏位和假面，限制终端有充能");
        var teacher = CoreHelper.RoleItems[master.Key];
        Test(teacher.Weapons.Select(x => x.Config.ItemId).SequenceEqual(new[] { 885111, 885113 }) &&
            teacher.Equips.Select(x => x.Config.ItemId).SequenceEqual(new[] { 885116, 885112 }),
            "房主给远端瓦伦希娜穿双武器、帽子和预知眼");
        Test(teacher.BagItems.Count == 8 && teacher.BagItems.Single(x => x.Config.ItemId == 885114).Charge == 3 &&
            teacher.BagItems.Single(x => x.Config.ItemId == 885115).Charge == 1 && master.Net(ERoleExtraAttribute.Gold) == 1000,
            "两种特质同时生效，强化套装、补给、骰子和资金分别入账");
        Test(master.GetBuff(885137)?.CurLayer == 10 && purger.GetBuff(885137) == null,
            "探索期只有伯纳特利家族之耻补弹，单持家族肃清者不发弹");
        Test(!CoreHelper.RoleItems.ContainsKey(lucio.Key) && !CoreHelper.RoleItems.ContainsKey(plain.Key) &&
            !CoreHelper.RoleItems.ContainsKey("enemy"), "跳过战斗中角色、单模型和场景 NPC");
        Test(CoreHelper.RoleItems[purger.Key].BagItems.Count == 4 && CoreHelper.RoleItems["p"].BagItems.Count == 5,
            "原版调查员和后备伙伴按持有人领家族套装，写入失败不记账");
        purger.RejectItem = 0;
        lucio.BattleRecordKey = null;
        Tick(8);
        var pupil = CoreHelper.RoleItems[lucio.Key];
        Test(pupil.Weapons.Select(x => x.Config.ItemId).SequenceEqual(new[] { 885310, 885311 }) &&
            pupil.Equips.Count == 3 && pupil.BagItems.Count == 1 && CoreHelper.RoleItems[purger.Key].BagItems.Count == 5,
            "战斗结束后穿戴卢西奥五件套，家族仅补失败的一件");
        factory.Missing = 0;
        // 模板每 4 秒预热，发放失败每 3 秒重试，另留出轮询队伍的时间。
        Tick(20);
        Test(pupil.BagItems.Count == 2 && pupil.BagItems.Single(x => x.Config.ItemId == 885314).Charge == 1,
            "晚到的模板只补发一次");
        teacher.BagItems.Clear();
        teacher.Weapons[1].UnEquipWeapon(master, false).GetAwaiter().GetResult();
        master.GetBuff(885137).CurLayer = 3;
        CoreHelper.World = new object();
        Tick(14);
        Test(teacher.BagItems.Count == 1 && teacher.Weapons[1].Id == 0 && master.Net(ERoleExtraAttribute.Gold) == 1000 &&
            master.GetBuff(885137).CurLayer == 3, "同剧本重连不复制物品，不重新穿戴、补弹或重复加钱");
        var copy = Hero("clone", "", 0, 885203, 885144);
        copy.RoleLibraryKey = master.RoleLibraryKey;
        copy.Buffs[885137] = new BuffData(885137) { CurLayer = 2 };
        Tick(4);
        var copiedItems = CoreHelper.RoleItems[copy.Key];
        Test(copiedItems.BagItems.Count == 7 && copy.Net(ERoleExtraAttribute.Gold) == 1000 &&
            copy.GetBuff(885137).CurLayer == 10 && master.GetBuff(885137).CurLayer == 3,
            "两人使用同一角色库键，晚进者独立领套装和资金，只补本人缺少的弹药");
        void Remap(HeroRoleData hero, string newKey, bool savedMap)
        {
            string old = hero.Key;
            CoreHelper.RoleInfos.Remove(old);
            CoreHelper.RoleInfos[newKey] = hero;
            CoreHelper.RoleItems[newKey] = CoreHelper.RoleItems[old];
            CoreHelper.RoleItems.Remove(old);
            hero.Key = newKey;
            if (savedMap) MultiplayerNetworkManager.Instance.RoomPlayerData[newKey] = old;
        }
        copiedItems.BagItems.Clear();
        copy.GetBuff(885137).CurLayer = 1;
        CoreHelper.RoleItems[purger.Key].BagItems.Clear();
        Remap(master, "new-ben", true);
        Remap(copy, "new-clone", true);
        Remap(purger, "new-hero", false);
        CoreHelper.World = new object();
        Tick(20);
        Test(copiedItems.BagItems.Count == 0 && copy.GetBuff(885137).CurLayer == 1 &&
            copy.Net(ERoleExtraAttribute.Gold) == 1000 && teacher.BagItems.Count == 1 &&
            master.Net(ERoleExtraAttribute.Gold) == 1000 && CoreHelper.RoleItems[purger.Key].BagItems.Count == 0,
            "存档重映射时同库键按存档席位复用领用记录，普通卡仍可单靠库键防重");
        var rescue = Hero("rescue", "rien_investigator_v1", 886502, 886141, 886149);
        RoleData.AddItemRecord(rescue.Key);
        var previous = CoreHelper.RoleItems[rescue.Key].Weapons[0] = factory.GetData(factory.Find(101));
        rescue.RejectEquip = 886119;
        Tick(4);
        Test(CoreHelper.RoleItems[rescue.Key].Weapons[0] == previous &&
            CoreHelper.RoleItems[rescue.Key].BagItems.Count(x => x.Config.ItemId == 886119) == 1,
            "原生换装失败回穿旧武器，专属武器保留在背包");
        rescue.RejectEquip = 0;
        Tick(10);
        Test(CoreHelper.RoleItems[rescue.Key].Weapons[0].Config?.ItemId == 886119 &&
            CoreHelper.RoleItems[rescue.Key].BagItems.All(x => x.Config.ItemId != 886119),
            "换装临时失败后再次尝试同一件物品");

        PartnerRoleData Ally(string key, int config, bool reserve)
        {
            var ally = new PartnerRoleData { Key = key, ConfigId = config, RoleLibraryKey = master.RoleLibraryKey };
            CoreHelper.NpcRoleInfos[key] = ally;
            (reserve ? plain.BackupTeamMate : plain.TeamMate).Add(key);
            RoleData.AddItemRecord(key);
            return ally;
        }
        var pRien = Ally("partner-index", 886101, false);
        var pMaster = Ally("partner-master", 885101, true);
        var pPupil = Ally("partner-pupil", 885300, false);
        var pBag = CoreHelper.RoleItems[pRien.Key];
        var oldStaff = factory.GetData(factory.Find(886361));
        var oldTemplate = oldStaff.Config;
        pBag.Equips.Add(oldStaff);
        var oldRien = Hero("original-index", "rien_investigator_v1", 886502, 886141, 886149);
        RoleData.AddItemRecord(oldRien.Key);
        var oldBag = CoreHelper.RoleItems[oldRien.Key];
        var staff = factory.GetData(factory.Find(886111));
        staff.Config = null;
        oldBag.BagItems.Add(staff);
        Tick(14);
        Test(pBag.Weapons[0] == oldStaff && oldStaff.Config.ItemId == 886362 && oldTemplate.Weapon == null &&
            !pBag.Equips.Contains(oldStaff) && pBag.BagItems.Count == 6 && oldBag.Weapons[0] == staff &&
            staff.Config.ItemId == 886119 && oldBag.BagItems.Count == 6, "旧双蛇杖和强化杖保留原实例，不重复生成或改写公共模板");
        Test(CoreHelper.RoleItems[pMaster.Key].Weapons[0].Config?.ItemId == 885111 &&
            CoreHelper.RoleItems[pPupil.Key].Weapons[0].Config?.ItemId == 885310,
            "按实际继承关系识别三名伙伴，后备及同库键伙伴分开登记");
        oldStaff.Config = null;
        staff.Config = null;
        Tick(10);
        Test(oldStaff.Config?.ItemId == 886362 && staff.Config?.ItemId == 886119, "网络重建实例配置时双方恢复已装备旧杖的武器形态");

        var interrupted = Hero("during-story", "valenna_investigator_v1", 886512, 885141, 885156);
        interrupted.InterruptAfterItem = 885111;
        Tick(5);
        var waiting = CoreHelper.RoleItems[interrupted.Key];
        Test(waiting.BagItems.Count == 1 && waiting.Weapons.All(x => x.Id == 0), "入包瞬间开战只登记领取，不在战斗中换装");
        interrupted.BattleRecordKey = null;
        interrupted.InterruptAfterItem = 0;
        waiting.BagItems.Clear();
        var chargeHero = Hero("charge-hero", "", 0, 885203);
        RoleData.AddItemRecord(chargeHero.Key);
        var supplies = CoreHelper.RoleItems[chargeHero.Key];
        var cigars = factory.GetData(factory.Find(885214));
        cigars.Charge = 0;
        supplies.BagItems.Add(cigars);
        chargeHero.RejectCharge = 885214;
        Tick(12);
        Test(!waiting.BagItems.Concat(waiting.Weapons).Any(x => x.Config?.ItemId == 885111) &&
            waiting.Weapons.Any(x => x.Config?.ItemId == 885113), "战斗中已转交的物品不补发，继续领取剩余行装");
        Test(cigars.Charge == 0 && supplies.BagItems.Count == 5, "原生充能静默失败时不多发一件");
        chargeHero.RejectCharge = 0;
        Tick(12);
        Test(cigars.Charge == 3 && supplies.BagItems.Count == 5 &&
            supplies.BagItems.Single(x => x.Config.ItemId == 885215).Charge == 1, "按强化消耗品原生上限重试充能并回读");
        cigars.Charge = 1;
        Test(!CoreHelper.ModuleInfo.Flags.Any(x => x.Key.Contains("card-") || x.Value.Contains("card-") ||
            x.Value == "alice" || x.Value == "ben"), "新账本不写入原始角色库键及席位");
        var inherited = Hero("legacy", "", 0, 885203, 885144);
        string prior = "buscoop.kit/hero/" + inherited.RoleLibraryKey + "/";
        CoreHelper.ModuleInfo.Flags[prior + "first"] = inherited.Key;
        foreach (int id in new[] { 885211, 885213, 885214, 885215, 885216, 885114, 885115, 0, 885137 })
            CoreHelper.ModuleInfo.Flags[prior + id] = "1";
        CoreHelper.World = new object();
        Tick(32);
        Test(CoreHelper.RoleItems[inherited.Key].BagItems.Count == 0 && inherited.Net(ERoleExtraAttribute.Gold) == 0 &&
            inherited.GetBuff(885137) == null && cigars.Charge == 1, "读取旧账不补发，已登记的消耗品不在读档时回满");
        var delayed = Hero("delay", "", 0, 885203, 885144);
        delayed.DelayItem = new();
        Tick(4);
        var original = CoreHelper.RoleItems[delayed.Key];
        entry.OnUnload();
        CoreHelper.ModuleInfo = new();
        CoreHelper.RoleItems.Clear();
        delayed.DelayItem.SetResult(true);
        Test(original.BagItems.Count == 1 && CoreHelper.ModuleInfo.Flags.Count == 0 && delayed.Net(ERoleExtraAttribute.Gold) == 0,
            "离开世界后旧操作返回不再继续发放或登记新存档");
        CoreHelper.RoleInfos.Clear();
        CoreHelper.NpcRoleInfos.Clear();
        CoreHelper.IsInModule = CoreHelper.IsNetSyncState = CoreHelper.IsServerOrSingle = false;
        RuntimeModLoader.LoadedMods.Clear();
    }
}
