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
                }
            }
            catch (Exception error)
            {
                index.Clear();
                ValennaPlugin.Instance?.Report(error);
            }
            return index;
        }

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
    }
}
