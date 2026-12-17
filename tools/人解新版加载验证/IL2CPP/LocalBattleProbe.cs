// 仅编入隔离测试副本。不要用于日常游戏，会在检测完成或超时后请求 Unity 退出。
using System;
using System.Diagnostics;
using System.IO;
using BepInEx;
using BepInEx.Unity.IL2CPP;
using Il2CppInterop.Runtime;
using UnityEngine;

[BepInDependency(BusCombat.Runtime.BusRuntime.Id,BusCombat.Runtime.BusRuntime.Version)]
[BepInPlugin("local.depersonalization.bootstrapcheck","Local Battle API Check","0.5.0")]
public sealed class LocalBattleProbe : BasePlugin
{
    public override void Load()
    {
        var marker=Path.Combine(Paths.BepInExRootPath,"run-probe.once");
        if (!File.Exists(marker) || !Path.GetFullPath(Paths.GameRootPath).Contains(
            Path.Combine("本地Mod测试","temp","可直接删除")+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase)) return;
        File.Move(marker,marker+".started");
        Write("plugin-loaded");
        new System.Threading.Thread(Poll) { IsBackground=true, Name="LocalBattleProbe" }.Start();
    }

    static readonly Stopwatch Watch=Stopwatch.StartNew();
    static void Write(string value) =>
        File.AppendAllText(Path.Combine(Paths.BepInExRootPath,"probe.txt"),Watch.ElapsedMilliseconds+"ms "+value+Environment.NewLine);

    // 不注册 Unity 组件或日志回调。只在测试副本短时观察公开的程序集列表。
    static void Poll()
    {
        var thread=IL2CPP.il2cpp_thread_attach(IL2CPP.il2cpp_domain_get());
        if (thread==IntPtr.Zero) { Write("thread-unavailable"); return; }
        try
        {
            bool found=false;
            // 入口允许 120 秒等待程序集，之后还要等待主线程。慢机不能由观察端提前请求退出。
            while (Watch.ElapsedMilliseconds<160000)
            {
                System.Threading.Thread.Sleep(500);
                if (Check()) { found=true; break; }
            }
            Write(found ? "battle-metadata-ready" : "battle-metadata-timeout");
            Application.Quit();
        }
        catch (Exception e) { Write("probe-error="+e.GetType().FullName+" "+e.Message); Application.Quit(); }
        finally { IL2CPP.il2cpp_thread_detach(thread); }
    }

    // 只读方法签名、骰级和隔离战斗测试结果。场景里没有玩家角色。
    static bool Check()
    {
        var ready=BusCombat.Runtime.BusRuntime.Ready;
        if(!ready.IsCompleted) return false;
        var game=ready.GetAwaiter().GetResult();
        var active=BusCombat.Runtime.BusRuntime.ActiveModules;
        Write("bus-ready modules="+active.Length+" "+string.Join(",",active));
        foreach(var target in new[]{("","CoreHelper","CalculationDamage",9),("Game","BattleFightContent","ServerEnterPhase",1),
            ("","BattleActiveBehaviorData","ConfirmNPCFinalTargets",0)})
        {
            var found=System.Linq.Enumerable.Any(game.Methods("Project.Scripts.Runtime.dll",target.Item1,target.Item2,target.Item3),
                m=>m.ParameterCount==target.Item4);
            if(!found) throw new MissingMethodException(target.Item2,target.Item3);
            Write(target.Item2+"."+target.Item3+"/"+target.Item4+" available=True");
        }
        LoadedBattleApi.Compare(game,Paths.BepInExRootPath);
        Write(DiceCheck.Run(game));
        if(File.Exists(Path.Combine(Paths.BepInExRootPath,"BusModules","BusModule.EventChecks.dll")))
        {
            if(Array.IndexOf(active,"EventChecks")<0) throw new InvalidOperationException("战斗回调模块未启动");
            var test=Il2CppSystem.Type.GetType("BusBattle.EventChecks.Entry, BusBattle.EventChecks",true);
            var read=test.GetMethod("Result");
            var result=read.Invoke(null,null).ToString();
            Write("battle-events "+result);
            if(!result.StartsWith("hp=",StringComparison.Ordinal)) throw new InvalidOperationException("战斗或生命值验证未通过");
        }
        if (File.Exists(Path.Combine(Paths.BepInExRootPath,"BusLocal","gameplay.tsv")))
        {
            var router=Il2CppSystem.Type.GetType("BusCombat.Gameplay.GameEvents, BusCombat.GameEvents",true);
            var stats=router.GetMethod("GameplayStatus").Invoke(null,null).ToString();
            Write("gameplay "+stats);
            if (!stats.StartsWith("modules=8 ",StringComparison.Ordinal) || stats.Contains(" hooks=0 ") || !stats.Contains(" errors=0 "))
                throw new InvalidOperationException("游戏侧入口未全部就绪 "+stats);
        }
        if(File.Exists(Path.Combine(Paths.BepInExRootPath,"BusModules","BusModule.StartupCheck.dll")))
        {
            if(Array.IndexOf(active,"StartupCheck")<0) throw new InvalidOperationException("菜单检查未加载");
            var entry=Il2CppSystem.Type.GetType("BusBattle.StartupCheck.Entry, BusBattle.StartupCheck",true);
            var poll=entry.GetMethod("Status");
            var timer=Stopwatch.StartNew();
            string last=null;
            while(true)
            {
                string value=poll.Invoke(null,null).ToString();
                if(last!=value) Write("startup "+value);
                last=value;
                if(value.StartsWith("ready ",StringComparison.Ordinal)) break;
                if(value.StartsWith("error ",StringComparison.Ordinal) || timer.Elapsed.TotalSeconds>360 ||
                    File.Exists(Path.Combine(Paths.BepInExRootPath,"end-check.once")))
                    throw new InvalidOperationException("未确认菜单可操作");
                System.Threading.Thread.Sleep(500);
            }
        }
        return true;
    }
}
