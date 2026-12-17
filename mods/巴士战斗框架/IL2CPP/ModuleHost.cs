using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.Loader;
using System.Security.Cryptography;
using System.Text.RegularExpressions;

namespace BusCombat.Runtime
{
    // 只装入本地明确登记的托管模块。无清单就是独立模式，不扫描工坊或其他插件。
    internal sealed class ModuleHost : IDisposable
    {
        readonly List<IBusModule> started=new();
        readonly HashSet<string> active=new(StringComparer.Ordinal);
        readonly Action<string> log;
        readonly Action<string> error;
        bool used;
        readonly Action<string,Assembly> attachBattle;
        internal ModuleHost(Action<string> log,Action<string> error,Action<string,Assembly> attachBattle=null)
        {
            this.log=log;
            this.error=error;
            this.attachBattle=attachBattle;
        }
        string[] published=Array.Empty<string>();
        internal string[] Active => (string[])System.Threading.Volatile.Read(ref published).Clone();

        static bool Valid(string id) => Regex.IsMatch(id,@"\A[A-Za-z][A-Za-z0-9_]{0,63}\z");

        internal void Start(string folder, BusContext game)
        {
            if(used) throw new InvalidOperationException("本次巴士入口已初始化");
            used=true;
            string index=Path.Combine(folder,"modules.tsv");
            if(!File.Exists(index)) return;
            if ((File.GetAttributes(folder)&FileAttributes.ReparsePoint)!=0 ||
                (File.GetAttributes(index)&FileAttributes.ReparsePoint)!=0)
                throw new InvalidDataException("模块目录或清单不能是重定向链接");
            var pending=new Dictionary<string,(string hash,string[] deps)>(StringComparer.OrdinalIgnoreCase);
            foreach(string row in File.ReadLines(index))
            {
                if(string.IsNullOrWhiteSpace(row)||row.StartsWith("#",StringComparison.Ordinal)) continue;
                var fields=row.Split('\t');
                if(fields.Length!=3||!Valid(fields[0])||!Regex.IsMatch(fields[1],@"\A[0-9A-Fa-f]{64}\z"))
                    throw new InvalidDataException("模块清单格式有误");
                var deps=fields[2].Split(',',StringSplitOptions.RemoveEmptyEntries);
                if(deps.Any(d=>!Valid(d))||!pending.TryAdd(fields[0],(fields[1],deps)))
                    throw new InvalidDataException("重复或无效的模块声明 "+fields[0]);
            }
            while(pending.Count!=0)
            {
                var ready=pending.Where(e=>e.Value.deps.All(active.Contains)).ToArray();
                if(ready.Length==0) break;
                foreach(var item in ready)
                {
                    pending.Remove(item.Key);
                    IBusModule module=null;
                    try
                    {
                        string name="BusModule."+item.Key;
                        string path=Path.Combine(folder,name+".dll");
                        if((File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0)
                            throw new InvalidDataException("模块路径不能是重定向链接");
                        byte[] bytes=File.ReadAllBytes(path);
                        if(!string.Equals(Convert.ToHexString(SHA256.HashData(bytes)),item.Value.hash,StringComparison.OrdinalIgnoreCase))
                            throw new InvalidDataException("内容与本地清单不一致");
                        using var stream=new MemoryStream(bytes,false);
                        var asm=AssemblyLoadContext.Default.LoadFromStream(stream);
                        if(asm.GetName().Name!=name) throw new InvalidDataException("程序集名不符合清单");
                        var entry=asm.GetExportedTypes().Single(t=>!t.IsAbstract && typeof(IBusModule).IsAssignableFrom(t));
                        module=(IBusModule)Activator.CreateInstance(entry);
                        module.Start(game);
                        attachBattle?.Invoke(item.Key,asm);
                        started.Add(module);
                        active.Add(item.Key);
                        log("模块就绪 "+item.Key);
                    }
                    catch(Exception ex)
                    {
                        if(module!=null) Stop(module);
                        error(item.Key+" 初始化失败 "+ex);
                    }
                }
            }
            System.Threading.Volatile.Write(ref published,active.OrderBy(s=>s,StringComparer.Ordinal).ToArray());
            foreach(var item in pending)
                error(item.Key+" 缺少依赖或存在循环 "+string.Join(",",item.Value.deps.Where(d=>!active.Contains(d))));
        }
        void Stop(IBusModule module)
        {
            try { module.Dispose(); }
            catch(Exception e) { error("模块释放失败 "+e); }
        }
        public void Dispose()
        {
            for(int i=started.Count-1;i>=0;i--) Stop(started[i]);
            started.Clear();
            active.Clear();
            System.Threading.Volatile.Write(ref published,Array.Empty<string>());
        }
    }
}
