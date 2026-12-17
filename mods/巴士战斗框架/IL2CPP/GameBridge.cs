using System;
using System.IO;
using System.Reflection;
using System.Threading;
using System.Diagnostics;
using Il2CppInterop.Runtime.InteropTypes.Arrays;

namespace BusCombat.Runtime;

// 唯一的跨运行时入口。只从巴士自身或通过清单校验的同名模块读取固定嵌入资源。
internal sealed partial class GameBridge : IDisposable
{
    Il2CppSystem.Type entry;
    readonly ManualResetEventSlim stop;
    bool poisoned;
    internal GameBridge(ManualResetEventSlim stop) => this.stop=stop;

    static Il2CppSystem.Type ReadType(Assembly owner,string name,string typeName,bool required)
    {
        using var input=owner.GetManifestResourceStream(name+".dll");
        if(input==null)
        {
            if(!required) return null;
            throw new InvalidDataException("缺少嵌入的 "+name);
        }
        var bytes=new byte[checked((int)input.Length)];
        int offset=0;
        while(offset<bytes.Length)
        {
            int n=input.Read(bytes,offset,bytes.Length-offset);
            if(n==0) throw new EndOfStreamException(name);
            offset+=n;
        }
        var gameAssembly=Il2CppSystem.Reflection.Assembly.Load(new Il2CppStructArray<byte>(bytes));
        return gameAssembly.GetType(typeName,true);
    }

    internal void Start()
    {
        entry=ReadType(typeof(GameBridge).Assembly,"BusCombat.GameEvents","BusCombat.Gameplay.GameEvents",true);
        try { PrepareLocalAudio(); }
        catch(Exception e) { BepInEx.Logging.Logger.CreateLogSource("巴士朗读").LogWarning(e.GetBaseException().Message); }
        Activate(null);
    }
    partial void PrepareLocalAudio();
    // 只在主线程安装前传入音频。游戏侧不执行非托管调用，不接收指针或文件路径。
    void ProvideAudio(string id,int hz,float[] pcm)
    {
        var args=new Il2CppReferenceArray<Il2CppSystem.Object>(3);
        args[0]=(Il2CppSystem.String)id;
        args[1]=(Il2CppSystem.String)hz.ToString(System.Globalization.CultureInfo.InvariantCulture);
        args[2]=new Il2CppStructArray<float>(pcm).Cast<Il2CppSystem.Object>();
        entry.GetMethod("RegisterAudio").Invoke(null,args);
    }
    internal void Attach(string id,Assembly verified)
    {
        string name="BusBattle."+id;
        var module=ReadType(verified,name,name+".Entry",false);
        if(module!=null) Activate(module);
    }
    void Activate(Il2CppSystem.Type module)
    {
        if(poisoned || stop.IsSet) throw new OperationCanceledException();
        var poll=entry.GetMethod("Status");
        if(module==null) entry.GetMethod("Install").Invoke(null,null);
        else
        {
            var args=new Il2CppReferenceArray<Il2CppSystem.Object>(1);
            args[0]=module;
            entry.GetMethod("Attach").Invoke(null,args);
        }
        var timeout=Stopwatch.StartNew();
        while(!stop.Wait(20))
        {
            string state=poll.Invoke(null,null).ToString();
            if(state=="ready") return;
            if(state!="pending") throw new InvalidOperationException(state);
            if(timeout.Elapsed.TotalSeconds>30)
            {
                poisoned=true;
                throw new TimeoutException("等待游戏主线程启用战斗模块超时");
            }
        }
        throw new OperationCanceledException();
    }
    internal void CheckReady()
    {
        if(poisoned) throw new InvalidOperationException("游戏主线程未完成注册，撤销本轮加载");
    }

    public void Dispose()
    {
        var current=Interlocked.Exchange(ref entry,null);
        if(current!=null) current.GetMethod("Stop").Invoke(null,null);
    }
}
