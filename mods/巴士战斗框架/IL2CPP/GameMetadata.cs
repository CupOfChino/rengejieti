// 在游戏已装入对应程序集后读取公开方法声明。只保留签名字符串，不跨局缓存类或方法地址。
using System;
using System.IO;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Il2CppInterop.Runtime;

namespace BusCombat.Runtime;
internal static class GameMetadata
{
    static unsafe Dictionary<string,IntPtr> ReadImages()
    {
        var images=new Dictionary<string,IntPtr>(StringComparer.Ordinal);
        uint size=0;
        var list=IL2CPP.il2cpp_domain_get_assemblies(IL2CPP.il2cpp_domain_get(),ref size);
        for (uint i=0;i<size;i++)
        {
            var image=IL2CPP.il2cpp_assembly_get_image(list[i]);
            if (image==IntPtr.Zero) continue;
            var name=IL2CPP.il2cpp_image_get_name_(image);
            if (string.IsNullOrEmpty(name)) continue;
            if (!name.EndsWith(".dll",StringComparison.Ordinal)) name+=".dll";
            images[name]=image;
        }
        return images;
    }

    static string TypeName(IntPtr type)
    {
        var name=IL2CPP.il2cpp_type_get_name(type);
        if (name==IntPtr.Zero) throw new InvalidDataException("空类型名");
        try { return Marshal.PtrToStringUTF8(name); }
        finally { IL2CPP.il2cpp_free(name); }
    }

    internal static IReadOnlyList<BusMethod> Find(string assembly,string ns,string type,string name)
    {
        if(IL2CPP.il2cpp_thread_current()==IntPtr.Zero)
            throw new InvalidOperationException("请在模块初始化时查询游戏接口");
        if(!ReadImages().TryGetValue(assembly,out var image)) return Array.Empty<BusMethod>();
        var cls=IL2CPP.il2cpp_class_from_name(image,ns,type);
        if(cls==IntPtr.Zero) return Array.Empty<BusMethod>();
        string owner=string.IsNullOrEmpty(ns) ? type : ns+"."+type;
        var results=new List<BusMethod>();
        var cursor=IntPtr.Zero;
        while(true)
        {
            var m=IL2CPP.il2cpp_class_get_methods(cls,ref cursor);
            if(m==IntPtr.Zero) break;
            if(IL2CPP.il2cpp_method_get_name_(m)!=name) continue;
            var n=IL2CPP.il2cpp_method_get_param_count(m);
            var args=new string[n];
            for(uint i=0;i<n;i++) args[i]=TypeName(IL2CPP.il2cpp_method_get_param(m,i));
            string sig=TypeName(IL2CPP.il2cpp_method_get_return_type(m))+" "+owner+"::"+name+"("+string.Join(",",args)+")";
            uint flags=0;
            bool isStatic=(IL2CPP.il2cpp_method_get_flags(m,ref flags)&0x10)!=0;
            results.Add(new BusMethod(sig,n,isStatic,IL2CPP.il2cpp_method_get_token(m)));
        }
        return results.AsReadOnly();
    }
}