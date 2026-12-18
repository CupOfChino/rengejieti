using System;
using System.IO;
using System.Reflection;
using System.Security.Cryptography;
using ProjectX.Modding;
using UnityEngine;

// 4.0.1 官方入口。仅框架装载宿主，其余条目由各自的 mod.json 登记。
// 先等整批 OnLoad 结束，再读 LoadedMods，避免依赖工坊顺序或程序集的 Location。
public sealed class BusNativeEntry : IProjectXMod
{
#if BUS_FRAMEWORK
    Action stop;
    bool started;
    public void OnLoad()
    {
        RuntimeModLoader.OnModsLoaded+=StartBatch;
    }
    void StartBatch()
    {
        RuntimeModLoader.OnModsLoaded-=StartBatch;
        if(started)return;
        started=true;
        try
        {
            string file=null;
            foreach(var mod in RuntimeModLoader.LoadedMods)
                if(ReferenceEquals(mod.Instance,this)){file=mod.SourcePath;break;}
            if(string.IsNullOrEmpty(file))throw new InvalidOperationException("未找到本次加载的巴士框架路径");
            var bytes=File.ReadAllBytes(Path.Combine(Path.GetDirectoryName(file),"BusCombat.GameEvents.dll.bytes"));
            using(var sha=SHA256.Create())
                if(BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-","")!=BuildIdentity.Expected)
                    throw new InvalidDataException("巴士宿主版本不符，请更新工坊");
            var host=Assembly.Load(bytes).GetType("BusGameHost",true);
            stop=(Action)Delegate.CreateDelegate(typeof(Action),host.GetMethod("Stop"));
            Debug.Log("[BusWorkshop] 官方加载器已就绪，启动巴士框架");
            host.GetMethod("Start").Invoke(null,null);
        }
        catch(Exception e){Debug.LogError("[BusWorkshop] 入口启动失败 "+e);}
    }
    public void OnUnload()
    {
        RuntimeModLoader.OnModsLoaded-=StartBatch;
        stop?.Invoke();
        stop=null;
    }
#else
    public void OnLoad() { }
    public void OnUnload() { }
#endif
}
