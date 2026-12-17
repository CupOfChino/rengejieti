// 仅生成启动探针需要的 AOT 接口。原版文件只读，不用于正式插件打包。
using System;
using System.Linq;
using System.IO;
using System.Collections.Generic;
using AsmResolver.DotNet.Serialized;
using AsmResolver.DotNet.Signatures;
using System.Runtime.Loader;
using AsmResolver.DotNet;
using Il2CppInterop.Generator;
using Il2CppInterop.Generator.Runners;

static class GenerateInterop
{
    // Unity 自带的引用可能仅版本/公钥标记不同。只从本次基线按唯一短名解析，避免混入主机的系统库。
    sealed class LocalResolver : IAssemblyResolver
    {
        readonly Dictionary<string,AssemblyDefinition> map=new(StringComparer.OrdinalIgnoreCase);
        public AssemblyDefinition Resolve(AssemblyDescriptor key) => map.GetValueOrDefault(key.Name);
        public void AddToCache(AssemblyDescriptor key,AssemblyDefinition asm) => map.Add(key.Name,asm);
        public bool RemoveFromCache(AssemblyDescriptor key) => map.Remove(key.Name);
        public bool HasCached(AssemblyDescriptor key) => map.ContainsKey(key.Name);
        public void ClearCache() => map.Clear();
    }
    static int Main(string[] args)
    {
        if (args.Length!=3 || !Directory.Exists(args[2]) || Directory.GetFileSystemEntries(args[2]).Length!=0)
            throw new ArgumentException("需要 core、AOT 参考集与空输出目录");
        var core = Path.GetFullPath(args[0]);
        AssemblyLoadContext.Default.Resolving += (ctx, name) => {
            string path = Path.Combine(core, name.Name + ".dll");
            if (!File.Exists(path)) path=Path.GetFullPath(Path.Combine(core,"../../dotnet",name.Name+".dll"));
            return File.Exists(path) ? ctx.LoadFromAssemblyPath(path) : null;
        };
        return Run(args[1],args[2]);
    }
    static int Run(string managed,string output)
    {
        var selected = new HashSet<string>(StringComparer.OrdinalIgnoreCase) {
            "Mono.Security","mscorlib","System","System.Configuration","System.Core","System.Numerics",
            "System.Xml","UnityEngine.CoreModule","UnityEngine.InputLegacyModule","UnityEngine.SharedInternalsModule",
            "Project.Boot.AOT","System.Net.Http","Unity.ResourceManager","Unity.Addressables","HybridCLR.Runtime",
            "UnityEngine.JSONSerializeModule","UnityEngine.AssetBundleModule","UnityEngine.UnityWebRequestModule",
            "UnityEngine.UnityWebRequestAssetBundleModule"
        };
        var files = Directory.EnumerateFiles(managed,"*.dll").Where(x => 
            selected.Contains(Path.GetFileNameWithoutExtension(x))).ToList();
        if(files.Count!=selected.Count) throw new InvalidDataException("缺少 AOT 参考程序集");
        var context = new RuntimeContext(new DotNetRuntimeInfo(".NETFramework",new Version(4,7,2)),new LocalResolver());
        var reader = new ModuleReaderParameters(context);
        var src = files.OrderBy(x=>x).Select(x=>ModuleDefinition.FromFile(x,reader).Assembly).ToList();
        foreach(var ass in src) context.AssemblyResolver.AddToCache(ass,ass);
        if (src.Any(a=>a==null) || src.GroupBy(a=>a.Name.ToString()).Any(g=>g.Count()!=1))
            throw new InvalidDataException("参考程序集为空或重名");
        Console.WriteLine($"输入 {src.Count} 个程序集");
        foreach(var ass in src)
        foreach(var dep in ass.ManifestModule.AssemblyReferences)
        {
            var local=context.AssemblyResolver.Resolve(dep);
            if(local==null) throw new InvalidDataException("缺失依赖 "+dep.Name);
            dep.Version=local.Version;
            dep.PublicKeyOrToken=local.GetPublicKeyToken();
        }
        // 只归一化探针参考集。be.793 不能直接处理下列两种 modreq。
        static TypeSignature Normalize(TypeSignature sig) =>
            sig is CustomModifierTypeSignature m && (m.ModifierType.FullName=="System.Runtime.InteropServices.InAttribute" ||
                         m.ModifierType.FullName=="System.Runtime.CompilerServices.IsVolatile")
            ? m.BaseType : sig;
        foreach(var ass in src)
        foreach(var type in ass.ManifestModule.GetAllTypes())
        foreach(var method in type.Methods)
        {
            var sig=method.Signature;
            sig.ReturnType=Normalize(sig.ReturnType);
            for(int i=0;i<sig.ParameterTypes.Count;i++) sig.ParameterTypes[i]=Normalize(sig.ParameterTypes[i]);
        }
        foreach(var ass in src)
        foreach(var type in ass.ManifestModule.GetAllTypes())
        foreach(var field in type.Fields) field.Signature.FieldType=Normalize(field.Signature.FieldType);
        foreach(var ass in src)
        foreach(var type in ass.ManifestModule.GetAllTypes())
        foreach(var prop in type.Properties) prop.Signature.ReturnType=Normalize(prop.Signature.ReturnType);
        var options=new GeneratorOptions { Source=src, OutputDir=output, Parallel=false, NoXrefCache=true };
        using var gen=Il2CppInteropGenerator.Create(options).AddInteropAssemblyGenerator();
        try { gen.Run(); }
        catch (Exception ex) { Console.Error.WriteLine(ex); return 1; }
        Console.WriteLine($"已写入 {Directory.GetFiles(output,"*.dll").Length} 个互操作程序集");
        return 0;
    }
}
