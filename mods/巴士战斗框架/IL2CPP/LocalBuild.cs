using System;
using System.IO;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Reflection;
using BepInEx;
using BepInEx.Logging;
using HarmonyLib;
using ProjectX.BootAOT;

namespace BusCombat.Runtime;

// 可选单机开发构建。仅在独立测试副本，启动器第一次取代码时选择版本完全吻合的本机构建。
// 提交游戏更新、配置和资源时始终走原版路径。没有给其他进程或用户目录写入的操作。
internal static class LocalBuild
{
    static Harmony harmony;
    static ManualLogSource log;
    static string path;
    static bool selected;
    internal static void Enable(ManualLogSource logger)
    {
        log=logger;
        var dir=Path.TrimEndingDirectorySeparator(Path.GetFullPath(Paths.GameRootPath));
        if(!dir.Contains(Path.Combine("本地Mod测试","temp","可直接删除")+Path.DirectorySeparatorChar,
            StringComparison.OrdinalIgnoreCase) && !dir.EndsWith(Path.DirectorySeparatorChar+
            Path.Combine("Depersonalization","本地Mod测试","巴士单机本地版"),StringComparison.OrdinalIgnoreCase)) return;
        path=Path.Combine(Paths.BepInExRootPath,"BusLocal","pc");
        if(!File.Exists(Path.Combine(path,"runtime.txt")))return;
        if(HotfixBootState.BootCompleted)throw new InvalidOperationException("游戏已经启动，不能切换单机构建");
        harmony=new Harmony(BusRuntime.Id+".local");
        var method=typeof(HotfixBootState).GetMethod(nameof(HotfixBootState.GetHotfixCodeDir));
        harmony.Patch(method,postfix:new HarmonyMethod(typeof(LocalBuild),nameof(SelectBuild)));
        log.LogInfo("独立单机构建等待版本核对");
    }
    static string Hash(string file)
    {
        using var stream=File.OpenRead(file);
        using var sha=SHA256.Create();
        return Convert.ToHexString(sha.ComputeHash(stream));
    }
    static void SelectBuild(ref string __result)
    {
        if(selected || HotfixBootState.BootCompleted || string.IsNullOrEmpty(__result))return;
        try
        {
            var expected=new HashSet<string>(StringComparer.Ordinal){"Project.Scripts.Runtime.dll.bytes","Project.Data.Runtime.dll.bytes",
                 "Assembly-CSharp.dll.bytes","Project.ES3.Generated.dll.bytes","RTSLTypeModel.dll.bytes"};
            foreach(string row in File.ReadAllLines(Path.Combine(path,"runtime.txt")))
            {
                var parts=row.Split(' ');
                if(parts.Length!=3 || !expected.Remove(parts[0]) ||
                   Hash(Path.Combine(__result,parts[0]))!=parts[1] ||
                   Hash(Path.Combine(path,parts[0]))!=parts[2])throw new InvalidDataException("单机副本版本与当前热更不符");
            }
            if(expected.Count!=0)throw new InvalidDataException("单机构建不全");
            selected=true;
            __result=path;
            log.LogInfo("本机五个程序集均匹配，使用巴士单机测试构建");
        }
        catch(Exception e){log.LogError(e);}
    }
    internal static void EndSelection()
    {
        var owner=harmony;
        harmony=null;
        owner?.UnpatchSelf();
    }
}
