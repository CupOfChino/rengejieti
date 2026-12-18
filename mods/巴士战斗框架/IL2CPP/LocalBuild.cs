using System;
using System.IO;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text.Json;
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
        if(CodeVersion()==0)
        {
            // 4.0.1 的安装基线由加载器直接读取。校验已部署的副本，不重定向更新器目录。
            const string data="Depersonalization-Release_Data";
            string original=dir.Substring(0,dir.IndexOf(Path.DirectorySeparatorChar+"本地Mod测试"+Path.DirectorySeparatorChar,
                StringComparison.OrdinalIgnoreCase));
            string relative=Path.Combine(data,"StreamingAssets","HotfixBaseline","pc");
            Verify(Path.Combine(original,relative),Path.Combine(dir,relative));
            log.LogInfo("安装基线与单机副本五库均匹配，使用已部署的巴士单机构建");
            return;
        }
        harmony=new Harmony(BusRuntime.Id+".local");
        harmony.Patch(typeof(HotfixBootState).GetMethod(nameof(HotfixBootState.GetHotfixCodeDir)),
            postfix:new HarmonyMethod(typeof(LocalBuild),nameof(SelectBuild)));
        log.LogInfo("独立单机构建等待版本核对");
    }
    static string Hash(string file)
    {
        using var stream=File.OpenRead(file);
        using var sha=SHA256.Create();
        return Convert.ToHexString(sha.ComputeHash(stream));
    }
    static int CodeVersion()
    {
        string state=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "..","LocalLow","MeowNature","Depersonalization-Release","HotfixUpdate","hotfix_state.json");
        if(!File.Exists(state))return 0;
        using var input=File.OpenRead(state);
        using var json=JsonDocument.Parse(input);
        var root=json.RootElement;
        int code=root.GetProperty("codeAssetBuildId").GetInt32();
        if(root.GetProperty("launcherContract").GetInt32()!=2 || root.GetProperty("platform").GetString()!="pc" ||
            root.GetProperty("branch").GetString()!="release" || code<0 || root.GetProperty("buildId").GetInt32()<0)
            throw new InvalidDataException("无法确认热更状态");
        return code;
    }
    static void Verify(string source,string baseline=null)
    {
        var expected=new HashSet<string>(StringComparer.Ordinal){"Project.Scripts.Runtime.dll.bytes","Project.Data.Runtime.dll.bytes",
             "Assembly-CSharp.dll.bytes","Project.ES3.Generated.dll.bytes","RTSLTypeModel.dll.bytes"};
        foreach(string row in File.ReadAllLines(Path.Combine(path,"runtime.txt")))
        {
            var parts=row.Split(' ');
            if(parts.Length!=3 || !expected.Remove(parts[0]) ||
               Hash(Path.Combine(source,parts[0]))!=parts[1] ||
               (baseline!=null && Hash(Path.Combine(baseline,parts[0]))!=parts[2]) ||
               Hash(Path.Combine(path,parts[0]))!=parts[2])throw new InvalidDataException("单机副本版本与当前热更不符");
        }
        if(expected.Count!=0)throw new InvalidDataException("单机构建不全");
    }
    static void SelectBuild(ref string __result)
    {
        if(selected || HotfixBootState.BootCompleted || string.IsNullOrEmpty(__result))return;
        try
        {
            Verify(__result);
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
