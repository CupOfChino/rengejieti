using System;
using System.IO;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using System.Collections.Generic;
using BepInEx;
using BepInEx.Unity.IL2CPP;
using Il2CppInterop.Runtime;
using Il2CppInterop.Runtime.InteropTypes.Arrays;

namespace BusCombat.Runtime
{
    // 只依赖 IL2CPP 运行库和本项目的契约。没有玩家存档、工坊扫描或退出游戏逻辑。
    [BepInPlugin(Id,"巴士底层 · 正式版入口",Version)]
    public sealed class BusRuntime : BasePlugin
    {
        public const string Id="ttrpg.bus-combat.runtime";
        public const string Version="0.2.0";
        static BusRuntime current;
        readonly ManualResetEventSlim stop=new(false);
        readonly TaskCompletionSource<BusContext> ready=new(TaskCreationOptions.RunContinuationsAsynchronously);
        Thread worker;
        ModuleHost modules;
        GameBridge bridge;
        public static Task<BusContext> Ready => Instance.ready.Task;
        public static string[] ActiveModules => Instance.modules.Active;
        static BusRuntime Instance => Volatile.Read(ref current) ?? throw new InvalidOperationException("巴士入口未启动");

        public override void Load()
        {
            LocalBuild.Enable(Log);
            bridge=new GameBridge(stop);
            modules=new ModuleHost(s=>Log.LogInfo(s),s=>Log.LogError(s),bridge.Attach);
            worker=new Thread(Run){ Name="BusCombat.Runtime", IsBackground=true };
            if(Interlocked.CompareExchange(ref current,this,null)!=null)
                throw new InvalidOperationException("巴士入口已经加载");
            try { worker.Start(); }
            catch { Interlocked.CompareExchange(ref current,null,this); throw; }
        }

        void Run()
        {
            IntPtr thread=IntPtr.Zero;
            try
            {
                thread=IL2CPP.il2cpp_thread_attach(IL2CPP.il2cpp_domain_get());
                if(thread==IntPtr.Zero) throw new InvalidOperationException("无法连接游戏运行时");
                var elapsed=Stopwatch.StartNew();
                // 只访问预先存在的 AOT 标志。热更程序集刚登记时类表可能还未初始化。
                var state=Il2CppSystem.Type.GetType("ProjectX.BootAOT.HotfixBootState, Project.Boot.AOT",true);
                var completed=state.GetProperty("BootCompleted") ??
                    throw new MissingMemberException("HotfixBootState.BootCompleted");
                while(!stop.Wait(500))
                {
                    if(elapsed.Elapsed.TotalSeconds>120) throw new TimeoutException("等待战斗程序集超时");
                    if(!completed.GetValue(null).Unbox<bool>()) continue;
                    Log.LogInfo("游戏已报告 BootCompleted");
                    LocalBuild.EndSelection();
                    var game=ReadGame();
                    if(stop.IsSet) break;
                    bridge.Start();
                    Log.LogInfo("巴士游戏主线程已就绪");
                    modules.Start(Path.Combine(Paths.BepInExRootPath,"BusModules"),game);
                    bridge.CheckReady();
                    if(stop.IsSet) break;
                    Log.LogInfo("巴士底层就绪，已加载业务模块 "+modules.Active.Length);
                    ready.TrySetResult(game);
                    return;
                }
                Release();
                ready.TrySetCanceled();
            }
            catch(Exception e)
            {
                Release();
                Log.LogError(e);
                ready.TrySetException(e);
            }
            finally
            {
                if(thread!=IntPtr.Zero) IL2CPP.il2cpp_thread_detach(thread);
            }
        }

        static BusContext ReadGame()
        {
            var helper=Il2CppSystem.Type.GetType("CoreHelper, Project.Scripts.Runtime",true);
            var dice=Il2CppSystem.Type.GetType("EDiceResult, Project.Scripts.Runtime",true);
            var level=helper.GetMethod("GetLevel");
            if(level==null || !level.IsStatic || level.ReturnType.FullName!="System.Int32" ||
               level.GetParameters().Length!=1 || level.GetParameters()[0].ParameterType.FullName!="EDiceResult")
                throw new InvalidOperationException("骰级接口已变化");
            var values=new Dictionary<string,int>(StringComparer.Ordinal);
            foreach(string name in new[]{"None","GreatSuccess","Success","GreatFail","Fail","DiffSuc","ExtremeSuccess"})
            {
                var args=new Il2CppReferenceArray<Il2CppSystem.Object>(1);
                args[0]=Il2CppSystem.Enum.Parse(dice,name);
                values.Add(name,level.Invoke(null,args).Unbox<int>());
            }
            return new BusContext(values,GameMetadata.Find);
        }

        void Release()
        {
            try { bridge.Dispose(); } catch(Exception ex) { Log.LogError(ex); }
            modules.Dispose();
        }

        public override bool Unload()
        {
            stop.Set();
            if(worker!=null && worker.IsAlive && !worker.Join(2000)) return false;
            if(Interlocked.CompareExchange(ref current,null,this)==this) Release();
            return true;
        }
    }
}
