using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using MOD;
using ProjectX.Modding;

namespace BusCoop
{
    public sealed partial class Entry
    {
        const string KitLookupOwner = "cupofchino.BusCoop.kits";
        // 文件是数字表号，工厂以 UniqueKey 原文缓存，物品存档则只带派生 Id。
        // 只索引两个角色包的已知物品。冷读档可以发生在首次 Update 之前。
        static readonly Dictionary<int, string> kitKeys = new()
        {
            [886111] = "rien_886111", [886112] = "rien_886112", [886113] = "rien_886113",
            [886114] = "rien_886114", [886115] = "rien_886115", [886116] = "rien_886116",
            [886117] = "rien_886117", [886118] = "rien_886118", [886119] = "rien_886119",
            [886361] = "rien_886361", [886362] = "rien_886362",
            [885111] = "valenna_stage_blade", [885112] = "valenna_precognition_eye",
            [885157] = "valenna_imperfect_precognition_eye",
            [885113] = "valenna_cutlass", [885114] = "valenna_cigars", [885115] = "valenna_vodka",
            [885116] = "valenna_captain_hat", [885211] = "valenna_stage_blade_reception",
            [885213] = "valenna_cutlass_reception", [885214] = "valenna_cigars_reception",
            [885215] = "valenna_vodka_reception", [885216] = "valenna_captain_hat_reception",
            [885310] = "lucio_sword", [885311] = "lucio_cutlass", [885312] = "lucio_badge",
            [885313] = "lucio_tie", [885314] = "lucio_textbook", [885315] = "lucio_palermo_manual",
            [885316] = "partner_die"
        };
        readonly Dictionary<int,int> kitNumbers = new();
        void BindKitLookup()
        {
            try
            {
                foreach (var pair in kitKeys)
                {
                    int saved = GameHelper.UniqueKeyToInt(pair.Value);
                    if (saved != 0 && !kitKeys.ContainsKey(saved)) kitNumbers.Add(saved, pair.Key);
                }
                foreach (string method in new[] { "Find", "TryFindQuiet", "FindAsync" })
                    if (!ModHooks.Register("ItemResFactory", method,
                        prefix: method == "FindAsync" ? KitAsyncLookup : KitLookup, postfix: null,
                        parameterTypeNames: new[] { "System.Int32" }, owner: KitLookupOwner))
                        Warn("联机行装未绑定物品读取 " + method);
            }
            catch (Exception ex) { Warn("联机行装物品索引不可用 " + ex.GetType().Name); }
        }
        void RemoveKitLookup()
        {
            try { ModHooks.UnregisterOwner(KitLookupOwner); }
            catch (Exception ex) { Warn("取消行装物品索引失败 " + ex.GetType().Name); }
            kitNumbers.Clear();
        }
        bool KitAsyncLookup(object self, object[] args, ref object result)
        {
            if (KitLookup(self, args, ref result)) return true;
            result = Task.FromResult((ItemData)result);
            return false;
        }
        bool KitLookup(object self, object[] args, ref object result)
        {
            if (self is not ItemResFactory factory || args?.Length != 1 || args[0] is not int saved ||
                !kitNumbers.TryGetValue(saved, out int id)) return true;
            try
            {
                if (context == null || !CoreHelper.IsInNetworkWorld) return true;
                var active = running ? cast : PartyCards.Enabled(Loaded);
                if ((active & (id >= 886000 ? Cast.Index : Cast.Thumb)) == 0) return true;
                // 转回表号后不会再次命中派生 Id 分支。始终从调用方工厂取值，避免跨剧本借用旧模板。
                var item = KitTemplate(factory, id);
                if (item == null || item.GetUniqueId() != saved) return true;
                result = item;
                return false;
            }
            catch (Exception ex) { Warn("联机行装读取失败 " + id + " " + ex.GetType().Name); return true; }
        }
        static ItemData KitTemplate(ItemResFactory factory, int id)
        {
            string key = kitKeys[id];
            var item = factory.UGC?.Find(t => t?.ItemId == id && t.UniqueKey == key) ?? factory.Find(id);
            return item?.ItemId == id && item.UniqueKey == key &&
                item.GetUniqueId() == GameHelper.UniqueKeyToInt(key) ? item : null;
        }
        int KitNumber(MOD_Dynamic_Item item)
        {
            if (item == null || item.Id == 0) return 0;
            if (kitNumbers.TryGetValue(item.Id, out int id)) return id;
            return kitKeys.ContainsKey(item.Id) ? item.Id : item.Config?.ItemId ?? item.Id;
        }
    }
}
