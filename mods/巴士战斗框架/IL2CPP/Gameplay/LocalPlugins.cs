using System;
using System.IO;
using System.Reflection;
using System.Security.Cryptography;
using System.Collections.Generic;
using UnityEngine;

namespace BusCombat.Gameplay
{
    // 只供从仓库生成的单机验证包，永不扫描工坊 DLL。
    internal static class LocalPlugins
    {
        static bool active;
        static int count;
        static string Hash(byte[] bytes)
        {
            using(var sha=SHA256.Create())
                return BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-","");
        }
        public static void Start()
        {
            var data=Application.dataPath.Replace('\\','/');
            if(!data.Contains("/本地Mod测试/temp/可直接删除/") &&
               !data.EndsWith("/Depersonalization/本地Mod测试/巴士单机本地版/Depersonalization-Release_Data",StringComparison.OrdinalIgnoreCase))return;
            var root=Path.Combine(Path.GetDirectoryName(Application.dataPath),"BepInEx","BusLocal");
            var index=Path.Combine(root,"gameplay.tsv");
            if(!File.Exists(index))return;
            var site=typeof(CoreHelper).Assembly.GetType("BusCombat.Gameplay.CallSites",false);
            if(site==null)throw new InvalidOperationException("当前进程没有单机战斗回调，未启动玩法模块");
            try
            {
                HookRegistry.Bind(typeof(CoreHelper).Assembly,File.ReadAllLines(Path.Combine(root,"pc","applied.tsv")));
                var entries=new List<KeyValuePair<Type,string>>();
                var loaded=new Dictionary<string,Assembly>();
                foreach(var row in File.ReadAllLines(index))
                {
                    var parts=row.Split('\t');
                    if(parts.Length!=4 || parts[0].Length==0 ||
                        !System.Text.RegularExpressions.Regex.IsMatch(parts[0],"^[A-Za-z][A-Za-z0-9_]+$"))
                        throw new InvalidDataException("本地玩法清单格式错误");
                    var bytes=File.ReadAllBytes(Path.Combine(root,parts[0]+".dll.bytes"));
                    if(Hash(bytes)!=parts[1])throw new InvalidDataException("玩法文件损坏 "+parts[0]);
                    var assembly=Assembly.Load(bytes);
                    var type=assembly.GetType(parts[2],true);
                    var sites=Path.Combine(root,parts[0]+".tsv");
                    if(File.Exists(sites)) HookRegistry.Bind(assembly,File.ReadAllLines(sites));
                    if(assembly.GetName().Name!=parts[0] || !typeof(BepInEx.BaseUnityPlugin).IsAssignableFrom(type))
                        throw new TypeLoadException(parts[0]);
                    entries.Add(new KeyValuePair<Type,string>(type,parts[3]));
                    loaded.Add(parts[0],assembly);
                    Debug.Log("[BusLocal] 已装入 "+parts[0]);
                }
                LocalTransforms.Prepare(Path.Combine(root,"pc"),loaded);
                // 只在日常单机版持久化模组自身的设置，隔离测试始终使用内存配置。
                LegacyHost.AllowConfigWrites=data.EndsWith("/Depersonalization/本地Mod测试/巴士单机本地版/Depersonalization-Release_Data",StringComparison.OrdinalIgnoreCase);
                foreach(var item in entries)
                {
                    try
                    {
                        int start=HookRegistry.Count;
                        LegacyHost.Start(item.Key,item.Value);
                        count++;
                        Debug.Log("[BusLocal] 已启动 "+item.Key.FullName+" 新增回调 "+(HookRegistry.Count-start));
                    }
                    catch(Exception error)
                    {
                        Debug.LogError("[BusLocal] 无法启动 "+item.Key.FullName+" "+error);
                        if(count==0)throw;
                    }
                }
                LocalTransforms.Enable();
                active=true;
                Debug.Log("[BusLocal] 模组="+count+" 回调="+HookRegistry.Count+" 未接入="+HookRegistry.Unavailable);
            }
            catch{Shutdown();throw;}
        }
        public static void Tick(bool late)
        {
            if(active)LegacyHost.Tick(late);
        }
        public static string Report()=> "modules="+count+" hooks="+HookRegistry.Count+" invocations="+HookRegistry.Calls+
            " errors="+HookRegistry.Errors+" pending="+HookRegistry.Unavailable+" transforms="+LocalTransforms.Calls;
        public static void Shutdown()
        {
            active=false;
            try { LegacyHost.Stop(); }
            finally { LocalTransforms.Close(); HarmonyLib.Harmony.ClearRegistrations(); HookRegistry.Close(); count=0; }
        }
    }
}
