using System;
using System.Collections.Generic;
using System.IO;
using HarmonyLib;
using MOD;
using Newtonsoft.Json;

namespace RienPartner
{
    // Reload 查的是 UniqueKey 派生的编号，冷启动时文件列表只有表号。保持引擎原有的查找优先级。
    [HarmonyPatch(typeof(ItemResFactory),nameof(ItemResFactory.Find),new[]{typeof(int)})]
    internal static class RienItemLookup {
        static readonly Dictionary<int,(int Table,string Key)> Index=ReadKeys();

        static Dictionary<int,(int,string)> ReadKeys(){
            var result=new Dictionary<int,(int,string)>();
            try{
                using var stream=typeof(RienItemLookup).Assembly.GetManifestResourceStream("Rien.ItemKeys.json");
                using var reader=new StreamReader(stream);
                var keys=JsonConvert.DeserializeObject<Dictionary<int,string>>(reader.ReadToEnd());
#if DEP_CURRENT
                // 正式版沿用旧插件的物品索引，屋顶专属装备同时支持表号和 UniqueKey 派生编号。
                keys[Rien.RoofSuit]="rien_886364";
                keys[Rien.RoofTerminal]="rien_886365";
#endif
                foreach(var pair in keys){
                    int id=GameHelper.UniqueKeyToInt(pair.Value);
                    if(id!=0&&id!=pair.Key)result.Add(id,(pair.Key,pair.Value));
#if DEP_CURRENT
                    result.Add(pair.Key,(pair.Key,pair.Value));
#endif
                }
            }catch(Exception e){
                result.Clear();
                Plugin.Warn("里恩物品索引加载失败 "+e.Message);
            }
            return result;
        }

#if DEP_CURRENT
        // Find(int) 收到的是存档的派生 ID，但工厂缓存用 UniqueKey 原文索引，磁盘文件按表号索引。
        // 先取正式版缓存，冷启动时让原版按表号加载。校验三者一致后直接返回同一配置。
        private static ItemData Resolve(ItemResFactory factory, int id)
        {
            if (!Index.TryGetValue(id, out var entry) || factory?.Data == null) return null;
            int table = entry.Table;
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
        // 只补当次物品工厂的缓存，不创建、移动、重发或重置存档中的物品。
        static void Prefix(ItemResFactory __instance,int __0){
            if(!Index.TryGetValue(__0,out var expected)||__instance.UGC==null||__instance.LoadFileDatas==null)return;
            foreach(var cached in __instance.UGC)
                if(cached?.UniqueKey==expected.Key)return;
            string name=expected.Table.ToString(System.Globalization.CultureInfo.InvariantCulture);
            foreach(var file in __instance.LoadFileDatas){
                if(file?.LoadType!=EResLoadType.UGC||file.FileName!=name)continue;
                try{
                    var template=GameHelper.ESLoad<ItemData>(file.LoadKey,file.FilePath);
                    if(template?.ItemId!=expected.Table||template.UniqueKey!=expected.Key||template.GetUniqueId()!=__0)continue;
                    __instance.AddItem(template,file.LoadType,file.FilePath);
                    return;
                }catch(Exception e){
                    Plugin.Warn("里恩物品表 "+name+" 未能载入 "+e.Message);
                }
            }
        }
#endif
    }
}
