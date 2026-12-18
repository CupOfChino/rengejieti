using System.Linq;
using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using BepInEx;
using Game;
using HarmonyLib;
using MOD;
using Newtonsoft.Json;
using UnityEngine;

namespace RienPartner
{
    [BepInDependency("ttrpg.bus-combat", "0.3.0")]
    [BepInPlugin("ttrpg.rien.partner", "里恩 · 伙伴", "0.5.9")]
    public sealed class Plugin : BaseUnityPlugin
    {
        internal const int Partner = 886101;
        internal const string Model = "rien_partner_model";
        internal const float PixelsPerUnit = 550f;
        private static Plugin instance;
        private static readonly System.Reflection.Assembly Assembly = typeof(Plugin).Assembly;
        private static readonly HashSet<string> Names = new HashSet<string>(Assembly.GetManifestResourceNames());

        private void Awake()
        {
            instance = this;
            Rien.Sound.Configure(Info.Location);
            Rien.Register();
            new Harmony("ttrpg.rien.partner").PatchAll(Assembly);
            if (Singleton<LocalizationHandler>.HasInstance &&
                Singleton<LocalizationHandler>.Instance.Data?.LocalizationMaps?.Count > 0)
                Register(Singleton<LocalizationHandler>.Instance);
            Logger.LogInfo("里恩伙伴 886101 已加载，高清帧数 " + Names.Count(k=>k.StartsWith("Rien.HD.")));
        }

#if DEP_CURRENT
        private void LateUpdate() { Rien.WarmOpening(); Rien.Tick(); Rien.Sound.Tick(); Rien.RefreshAim(); }
#else
        private void LateUpdate() { Rien.Listen(); Rien.WarmOpening(); Rien.Tick(); Rien.Sound.Tick(); Rien.RefreshAim(); }
#endif
        private void OnDestroy() => Rien.Stop();
        internal static void RoofLog(string text) => instance?.Logger.LogInfo("[屋顶] "+text);
        internal static void RecordSegment(string text) => instance?.Logger.LogInfo("[武器段] "+text);
        internal static void Warn(string text) => instance?.Logger.LogWarning(text);

        // 只处理里恩本人的资源。低分辨率帧按原版 64 PPU 随数据包提供。
#if DEP_CURRENT
        // 正式版在共享任务完成时缓存 Sprite。两条解码路径都必须在入缓存前换掉低清帧。
        [HarmonyPatch(typeof(ResourceLibraryData),nameof(ResourceLibraryData._LoadResByRTE),
            new[]{typeof(ResourceData),typeof(int)})]
        private static class LocalArt
        {
            private static void Postfix(ResourceData __0,int __1,ref Task<object> __result) =>
                Art.Replace(__0,__1,ref __result);
        }
        [HarmonyPatch(typeof(ResourceLibraryData),"DownloadExternalResource",
            new[]{typeof(ResourceData),typeof(int),typeof(string)})]
#else
        [HarmonyPatch(typeof(ResourceLibraryData), nameof(ResourceLibraryData._LoadResByExtra))]
#endif
        private static class Art
        {
            private static void Postfix(ResourceData __0,int __1,ref Task<object> __result) =>
                Replace(__0,__1,ref __result);
            internal static void Replace(ResourceData __0, int __1, ref Task<object> __result)
            {
                if (__1 != (int)ETextureReferenceType.RoleModelAnim || __0 == null ||
                    __0.Key == null || !__0.Key.StartsWith("rien_p_", StringComparison.Ordinal)) return;
                var asset = "Rien.HD." + __0.Key + ".png";
                if (Names.Contains(asset) && __result != null) __result = Upgrade(__result, asset, __0.Key);
            }

            private static async Task<object> Upgrade(Task<object> source, string resource, string key)
            {
                var result = await source;
                if (!(result is Sprite original) || original == null) return result;
                Texture2D texture = null;
                try
                {
                    using var stream = Assembly.GetManifestResourceStream(resource);
                    using var data = new MemoryStream();
                    stream.CopyTo(data);
                    texture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                    if (!ImageConversion.LoadImage(texture, data.ToArray(), true))
                        throw new InvalidDataException(resource);
                    texture.name = key;
                    texture.filterMode = FilterMode.Bilinear;
                    texture.wrapMode = TextureWrapMode.Clamp;
                    var sprite = Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height),
                        new Vector2(0.5f, 0f), PixelsPerUnit, 0, SpriteMeshType.FullRect);
                    if (sprite == null) throw new InvalidDataException(key);
                    sprite.name = key;
                    UnityEngine.Object.Destroy(original);
                    return sprite;
                }
                catch (Exception e)
                {
                    if (texture != null) UnityEngine.Object.Destroy(texture);
                    instance.Logger.LogWarning("已回退到原生帧 " + key + " " + e.Message);
                    return result;
                }
            }
        }

        // 保留原生职业规则，单独设置伙伴卡上显示的称谓。
        [HarmonyPatch(typeof(RoleData), nameof(RoleData.ProfessionName), MethodType.Getter)]
        private static class Profession
        {
            private static void Postfix(RoleData __instance, ref LocalizationKeyData __result)
            {
                if (__instance.ConfigId != Partner ||
                    !(__instance is PartnerRoleData || __instance.ConfigData is PartnerData)) return;
                __result = new LocalizationKeyData { TarKey = "rien.partner.profession", InputText = "神谕代行者" };
            }
        }

        [HarmonyPatch(typeof(LocalizationHandler), nameof(LocalizationHandler.FreshLanguageType))]
        private static class Language
        {
            private static void Prefix(LocalizationHandler __instance) => Register(__instance);
        }

        private static void Register(LocalizationHandler handler)
        {
            var data = handler?.Data;
            if (data?.LocalizationMaps == null || data.LocalizationMaps.ContainsKey("rien.partner.profession")) return;
            using var stream = Assembly.GetManifestResourceStream("Rien.Text.json");
            using var reader = new StreamReader(stream);
            var entries = JsonConvert.DeserializeObject<Dictionary<string, string[]>>(reader.ReadToEnd());
#if DEP_CURRENT
            // 正式版复用旧插件的素材包。修订文本随屋顶资源发布，避免旧翻译遮住表内的新机制。
            if (!string.IsNullOrEmpty(Rien.Sound.ResourceRoot)) {
                var patch = Path.Combine(Rien.Sound.ResourceRoot,"屋顶","战斗文本.json");
                try {
                    if (File.Exists(patch))
                        foreach (var p in JsonConvert.DeserializeObject<Dictionary<string,string[]>>(File.ReadAllText(patch)))
                            if (p.Value?.Length == 2) entries[p.Key] = p.Value;
                } catch (Exception ex) { Warn("屋顶战斗文本读取失败 " + ex.Message); }
            }
#endif
            var sheet = new List<LocalizationSheet>();
            foreach (var pair in entries)
                sheet.Add(new LocalizationSheet {
                    Key = "rien.partner." + pair.Key, Chinese = pair.Value[0], English = pair.Value[1]
                });
            data.MergerSheet("RienPartner", EModFolderMode.Other, sheet);
        }
    }
}
