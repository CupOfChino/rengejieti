using System;
using System.Collections.Generic;
using System.IO;
using HarmonyLib;
using MOD;
using Newtonsoft.Json;

namespace ValennaBattle
{
    // 原版冷启动只登记数字文件名。按存档中的派生 Id 查找时，原版的文件名回退找不到这些表。
    [HarmonyPatch(typeof(ItemResFactory), nameof(ItemResFactory.Find), new[] { typeof(int) })]
    internal static class ValennaItemLookup
    {
        private static readonly Dictionary<int, (string File, string Key)> Index = LoadIndex();

        private static Dictionary<int, (string File, string Key)> LoadIndex()
        {
            var index = new Dictionary<int, (string, string)>();
            try
            {
                using var stream = typeof(ValennaItemLookup).Assembly.GetManifestResourceStream("ValennaBattle.ItemKeys.json");
                using var reader = new StreamReader(stream);
                foreach (var entry in JsonConvert.DeserializeObject<Dictionary<string, string>>(reader.ReadToEnd()))
                {
                    int savedId = GameHelper.UniqueKeyToInt(entry.Value);
                    if (savedId != 0) index.Add(savedId, (entry.Key, entry.Value));
#if DEP_CURRENT
                    if (int.TryParse(entry.Key, out int table) && table != savedId)
                        index.Add(table, (entry.Key, entry.Value));
#endif
                }
            }
            catch (Exception error)
            {
                index.Clear();
                ValennaPlugin.Instance?.Report(error);
            }
            return index;
        }

#if DEP_CURRENT
        // Find(int) 收到的是存档的派生 ID，但工厂缓存用 UniqueKey 原文索引，磁盘文件按表号索引。
        // 先取正式版缓存，冷启动时让原版按表号加载。校验三者一致后直接返回同一配置。
        private static ItemData Resolve(ItemResFactory factory, int id)
        {
            if (!Index.TryGetValue(id, out var entry) || factory?.Data == null) return null;
            if (!int.TryParse(entry.File, out int table)) return null;
            var config = factory.GetCache(entry.Key);
            if (config == null && table != id) config = factory.Find(table);
            return config != null && config.ItemId == table && config.UniqueKey == entry.Key &&
                   (table == id || config.GetUniqueId() == id) ? config : null;
        }

        private static bool Prefix(ItemResFactory __instance, int __0, ref ItemData __result)
        {
            var item = Resolve(__instance, __0);
            if (item == null) return true;
            __result = item;
            return false;
        }

        [HarmonyPatch(typeof(ItemResFactory), nameof(ItemResFactory.FindAsync), new[] { typeof(int) })]
        private static class AsyncLookup
        {
            private static bool Prefix(ItemResFactory __instance, int __0,
                ref System.Threading.Tasks.Task<ItemData> __result)
            {
                var item = Resolve(__instance, __0);
                if (item == null) return true;
                __result = System.Threading.Tasks.Task.FromResult(item);
                return false;
            }
        }

        // 4.0.1 结算的神话物品图标改走 TryFindQuiet；派生 Id 与表号都要走同一份物品索引。
        [HarmonyPatch(typeof(ItemResFactory), nameof(ItemResFactory.TryFindQuiet), new[] { typeof(int) })]
        private static class QuietLookup
        {
            private static bool Prefix(ItemResFactory __instance, int __0, ref ItemData __result)
            {
                var item = Resolve(__instance, __0);
                if (item == null) return true;
                __result = item;
                return false;
            }
        }
#else
        // 仅补当前工厂中缺失的配置。原版继续查找，保留加载优先级和所有物品实例状态。
        private static void Prefix(ItemResFactory __instance, int __0)
        {
            if (!Index.TryGetValue(__0, out var entry) || __instance.UGC == null || __instance.LoadFileDatas == null)
                return;
            foreach (var cached in __instance.UGC)
                if (cached?.UniqueKey == entry.Key) return;

            foreach (var file in __instance.LoadFileDatas)
            {
                if (file?.LoadType != EResLoadType.UGC || file.FileName != entry.File) continue;
                var config = GameHelper.ESLoad<ItemData>(file.LoadKey, file.FilePath);
                if (config?.UniqueKey != entry.Key || config.ItemId.ToString() != entry.File || config.GetUniqueId() != __0)
                    continue;
                __instance.AddItem(config, file.LoadType, file.FilePath);
                return;
            }
        }
#endif
    }
}
