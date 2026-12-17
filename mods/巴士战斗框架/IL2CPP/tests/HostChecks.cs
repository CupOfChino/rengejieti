using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using BusCombat.Runtime;

internal static class HostChecks
{
    static void Require(bool value, string what)
    {
        if(!value) throw new Exception(what);
    }
    static void Main(string[] args)
    {
        var dir=args[0];
        var game=new BusContext(new Dictionary<string,int>{{"Success",2}},(a,b,c,d)=>Array.Empty<BusMethod>());
        var errors=new List<string>();
        var messages=new List<string>();
        var log=Path.Combine(dir,"actions.txt");
        Environment.SetEnvironmentVariable("BUS_TEST_TRACE",log);
        ModuleHost Host()=>new ModuleHost(messages.Add,errors.Add);
        using(var empty=Host())
        {
            empty.Start(dir,game);
            Require(!empty.Active.Any(),"空清单不应加载外部库");
            try { empty.Start(dir,game); throw new Exception("重复启动"); }
            catch(InvalidOperationException) {}
        }
        string Row(string key,string requires="",bool bad=false)
        {
            var hash=bad ? new string('0',64) :
                Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(Path.Combine(dir,"BusModule."+key+".dll"))));
            return key+"\t"+hash+"\t"+requires;
        }
        var file=Path.Combine(dir,"modules.tsv");
        foreach(var invalid in new[]{new[]{Row("Base"),Row("Base")},new[]{Row("../Outside","",true)}})
        {
            File.WriteAllLines(file,invalid);
            using var host=Host();
            try { host.Start(dir,game); throw new Exception("应拒绝无效清单"); }
            catch(InvalidDataException) {}
            Require(!host.Active.Any()&&!File.Exists(log),"清单预检失败时不应执行代码");
        }
        File.WriteAllLines(file,new[]{
            Row("Child","Base"),Row("Damaged","",true),Row("Missing","Absent",true),Row("CycleA","CycleB",true),
            Row("CycleB","CycleA",true),Row("Broken"),Row("NeedsBroken","Broken",true),Row("Base")
        });
        var run=Host();
        run.Start(dir,game);
        Require(run.Active.SequenceEqual(new[]{"Base","Child"}),"无关模块受影响");
        Require(errors.Count==6,"失败或依赖诊断数量不符");
        run.Dispose();
        run.Dispose();
        Require(!run.Active.Any(),"未注销模块");
        Require(string.Join(",",File.ReadAllLines(log))=="+Broken,-Broken,+Base,+Child,-Child,-Base","加载和释放顺序错误");
        Console.WriteLine("PASS 独立启动、拒绝重复、校验内容、路径限制、缺失和循环依赖、异常隔离、反向卸载、重复释放");
    }
}
