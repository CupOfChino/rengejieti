using System;
using System.Reflection;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using BusCombat.Gameplay;
using Cysharp.Threading.Tasks;
using UnityEngine;

// 由官方 OnModsLoaded 事件启动。实际业务只在 Unity 主线程执行。
public static class BusGameHost
{
    static bool stopped;
    public static void Start()
    {
        GameEvents.Install();
        PlayerLoopHelper.AddAction(PlayerLoopTiming.Update,new WaitForStart());
    }
    public static void Stop()
    {
        if(stopped)return;
        stopped=true;
        GameEvents.Stop();
    }
    sealed class WaitForStart:IPlayerLoopItem
    {
        readonly float begin=Time.realtimeSinceStartup;
        public bool MoveNext()
        {
            if(stopped)return false;
            string status=GameEvents.Status();
            if(status=="pending" && Time.realtimeSinceStartup-begin<180)return true;
            if(status=="ready")Debug.Log("[BusWorkshop] 已启动 "+GameEvents.GameplayStatus());
            else Debug.LogError("[BusWorkshop] 无法开通本版战斗回调 "+status);
            return false;
        }
    }
}

namespace BusCombat.Gameplay
{
    internal static class LocalPlugins
    {
        static readonly Dictionary<string,string> roots=new();
        static bool active;
        static int count;
        internal static string AssetPath(string id)=>Path.Combine(roots[id],"Bus",id+".assets");
        static void Verify(string path,string hash)
        {
            using var input=File.OpenRead(path);
            using var sha=SHA256.Create();
            if(BitConverter.ToString(sha.ComputeHash(input)).Replace("-","")!=hash)
                throw new InvalidDataException("文件不匹配，请检查游戏和工坊更新 "+path);
        }
        static string GameCode()
        {
            string root=Path.Combine(Application.persistentDataPath,"HotfixUpdate");
            string file=Path.Combine(root,"hotfix_state.json");
            if(File.Exists(file))
            {
                var state=File.ReadAllText(file);
                string Value(string key)=>System.Text.RegularExpressions.Regex.Match(state,
                    "\""+key+"\"\\s*:\\s*\"?([a-z0-9.]+)").Groups[1].Value;
                if(Value("platform")!="pc"||Value("launcherContract")!="2"||Value("branch")!="release"||
                    Value("appVersion")!=Application.version||!int.TryParse(Value("codeAssetBuildId"),out int code)||code<0)
                    throw new InvalidDataException("无法核对热更状态");
                if(code>0)return Path.Combine(root,"code","pc");
            }
            return Path.Combine(Application.streamingAssetsPath,"HotfixBaseline","pc");
        }
        static Dictionary<string,string> Enabled()
        {
            var items=new Dictionary<string,string>(StringComparer.Ordinal);
            foreach(var entry in ProjectX.Modding.RuntimeModLoader.LoadedMods)
            {
                string assembly=entry.Assembly.GetName().Name;
                string id=assembly=="BusCombat.Loader" ? "BusCombat" :
                    assembly.StartsWith("BusEnable.",StringComparison.Ordinal)?assembly.Substring(10):null;
                if(id==null || entry.Instance?.GetType().FullName!="BusNativeEntry")continue;
                string root=Path.GetFullPath(Path.Combine(Path.GetDirectoryName(entry.SourcePath),".."));
                if(items.ContainsKey(id))throw new InvalidDataException("重复的巴士条目 "+id);
                items.Add(id,root);
            }
            return items;
        }
        public static void Start()
        {
            if(!PlayerLoopHelper.IsMainThread||CoreHelper.IsInNetworkWorld)throw new InvalidOperationException("仅支持单机");
            string game=Path.GetDirectoryName(Application.dataPath);
            var enabled=Enabled();
            string workshop=Path.GetDirectoryName(enabled["BusCombat"]);
            string bus=Path.Combine(enabled["BusCombat"],"Bus");
#if BUS_CLASH_TRIAL
            // 仅供本机试战宿主。正式宿主只识别游戏实际启用的条目。
            if(enabled.ContainsKey("Vergil945")||!Array.Exists(Catalog.Modules,x=>x.StartsWith("Vergil945|ttrpg.vergil945|",StringComparison.Ordinal)))
                throw new InvalidDataException("拼点试战需要独立的维吉尔开发清单，不能重复装载");
            enabled.Add("Vergil945",Path.Combine(bus,"ClashTrial"));
#endif
            InterludeWork.Setup(workshop);
            string code=GameCode();
            Verify(Path.Combine(game,"GameAssembly.dll"),Catalog.Engine);
            foreach(var row in Catalog.Files)
            {
                var a=row.Split('|');
                Verify(Path.Combine(a[0]=="game"?code:bus,a[1]),a[2]);
            }

            var loaded=new Dictionary<string,Assembly>();
            var entries=new List<KeyValuePair<string,Type>>();
            int flags=0;
            try
            {
                foreach(var row in Catalog.Modules)
                {
                    var a=row.Split('|');string id=a[0];
                    if(!enabled.TryGetValue(id,out var root))continue;
                    if(id=="ValennaBattle" && (!loaded.ContainsKey("XinEditor")||!loaded.ContainsKey("CustomBattleBg")))
                    {
                        Debug.LogWarning("[BusWorkshop] 瓦伦希娜需要同时启用自定义心和自定义播放战斗背景和BGM");continue;
                    }

                    if(root==null)throw new DirectoryNotFoundException(id);
                    string folder=Path.Combine(root,"Bus");
                    string path=Path.Combine(folder,id+".dll.bytes");
                    string sites=Path.Combine(folder,id+".tsv");
                    Verify(path,a[3]);
                    if(a[4]!="-")Verify(sites,a[4]);
                    var assets=new FileInfo(Path.Combine(folder,id+".assets"));
                    if(assets.Length!=long.Parse(a[5]))throw new InvalidDataException(id+" 素材包与版本不符");
                    roots.Add(id,root);
                    var assembly=Assembly.Load(File.ReadAllBytes(path));
                    var type=assembly.GetType(a[2],true);
                    if(assembly.GetName().Name!=id || !typeof(BepInEx.BaseUnityPlugin).IsAssignableFrom(type))
                        throw new TypeLoadException(id);
                    if(a[4]!="-")HookRegistry.Bind(assembly,File.ReadAllLines(sites));
                    loaded.Add(id,assembly);
                    flags|=int.Parse(a[6]);
                    entries.Add(new KeyValuePair<string,Type>(id,type));
                    Debug.Log("[BusWorkshop] "+id+" 来自 "+root);
                }
                var rules=Assembly.Load(File.ReadAllBytes(Path.Combine(bus,"rules.bytes")));
                HookRegistry.Bind(rules,File.ReadAllLines(Path.Combine(bus,"applied.tsv")),typeof(CoreHelper).Assembly);
                LocalTransforms.Prepare(bus,loaded,rules);
                BattleRules.Prepare(rules,bus,flags);
                LegacyHost.AllowConfigWrites=!game.Replace('\\','/').Contains("/本地Mod测试/temp/可直接删除/");
                foreach(var e in entries)
                {
                    LegacyHost.Start(e.Value,Path.Combine(roots[e.Key],"Bus",e.Key+".dll"));
                    count++;
                }
                LocalTransforms.Enable();
                if(HookRegistry.Unavailable!=0)throw new InvalidOperationException("存在缺失回调");
                BattleRules.Activate();
                active=true;
            }
            catch{Shutdown();throw;}
        }
        static int frames;
        public static void Tick(bool late)
        {
            if(!active)return;
            if(!late && !CoreHelper.IsInNetworkWorld)InterludeTiming.Sample();
            if(!late && ++frames%30==0 && !HookRegistry.ConfigNotified && !CoreHelper.IsInNetworkWorld &&
                PrefabSingleton<UILoginPanel>.HasInstance && PrefabSingleton<UILoginPanel>.Instance.IsOpen &&
                Singleton<ResManager>.HasInstance && Singleton<ResManager>.Instance.Data?.GlobalFactory?.Data?.RoleAttrs?.Count>0)
                HookRegistry.NotifyConfigReady();
            LegacyHost.Tick(late);
        }
        public static string Report()=>"modules="+count+" hooks="+HookRegistry.Count+" invocations="+HookRegistry.Calls+
            " errors="+HookRegistry.Errors+" pending="+HookRegistry.Unavailable+" transforms="+LocalTransforms.Calls;
        public static void Shutdown()
        {
            active=false;
            InterludeTiming.Close();
            Debug.Log("[BusWorkshop] 停止 "+Report());
            BattleRules.Close();
            try{LegacyHost.Stop();}
            finally{LocalTransforms.Close();HarmonyLib.Harmony.ClearRegistrations();HookRegistry.Close();count=0;roots.Clear();}
        }
    }
}
