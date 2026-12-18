using System;
using System.IO;
using System.Collections.Generic;
using System.Reflection;
using Cysharp.Threading.Tasks;
using Game;
using UnityEngine;

namespace BusCombat.Gameplay
{
    // 离线改写只产生可关闭的分支。所有业务入口和登记均核对完成后，才允许单机主线程走分支。
    internal static class LocalTransforms
    {
        static FieldInfo invoke, enabled;
        static readonly Dictionary<int,MethodInfo> methods=new();
        static readonly HashSet<string> expected=new(), registered=new();
        static readonly HashSet<int> failed=new();
        static bool active;
        static int calls;
        internal static int Calls=>calls;
        static string Key(string mod,string type,int token)=>mod+"\t"+type.Replace('/','+')+"\t"+token;
        static bool Allowed()=>active && PlayerLoopHelper.IsMainThread && !CoreHelper.IsInNetworkWorld;
        internal static void Prepare(string pc,Dictionary<string,Assembly> loaded,Assembly rules=null)
        {
            var site=(rules??typeof(CoreHelper).Assembly).GetType("BusCombat.Gameplay.TransformSites",false);
            if(site==null)
            {
                if(File.Exists(Path.Combine(pc,"transforms.tsv")))throw new InvalidDataException("单机构建缺少转换入口");
                return;
            }
            var call=site.GetField("Invoke");
            var ready=site.GetField("Enabled");
            if(call==null || ready==null || call.GetValue(null)!=null || ready.GetValue(null)!=null)
                throw new InvalidOperationException("单机转换入口已占用或不完整");
            foreach(var row in File.ReadAllLines(Path.Combine(pc,"transforms.tsv")))
            {
                var c=row.Split('\t');
                if(rules!=null && c.Length==4 && !loaded.ContainsKey(c[1]))continue;
                if(c.Length!=4 || !int.TryParse(c[0],out int id) || id<1 || !loaded.TryGetValue(c[1],out var assembly))
                    throw new InvalidDataException("转换入口格式不正确 "+row);
                var method=assembly.GetType(c[2].Replace('/','+'),true).GetMethod(c[3],
                    BindingFlags.Static|BindingFlags.NonPublic|BindingFlags.Public|BindingFlags.DeclaredOnly);
                if(method==null || method.ContainsGenericParameters) throw new MissingMethodException(row);
                methods.Add(id,method);
            }
            foreach(var row in File.ReadAllLines(Path.Combine(pc,"transformed.tsv")))
            {
                var c=row.Split('\t');
                if(rules!=null && c.Length==3 && !loaded.ContainsKey(c[0]))continue;
                if(c.Length!=3 || !loaded.ContainsKey(c[0]) || !int.TryParse(c[2],out var token) ||
                    !expected.Add(Key(c[0],c[1],token))) throw new InvalidDataException("转换核对表错误 "+row);
            }
            if(methods.Count==0 || expected.Count==0)throw new InvalidDataException("缺少转换回调");
            invoke=call;
            enabled=ready;
            invoke.SetValue(null,new Func<int,object[],object>(Dispatch));
            enabled.SetValue(null,new Func<bool>(Allowed));
        }
        internal static bool Register(MethodBase target,MethodInfo callback)
        {
            if(target==null || enabled==null || target.Module!=typeof(CoreHelper).Module || !callback.IsStatic)return false;
            var t=callback.DeclaringType;
            string key=Key(t.Assembly.GetName().Name,t.FullName,target.MetadataToken);
            if(!expected.Contains(key))return false;
            registered.Add(key);
            return true;
        }
        internal static void Enable()
        {
            if(enabled==null)return;
            if(!registered.SetEquals(expected))
            {
                foreach(var key in expected)
                    if(!registered.Contains(key))Debug.LogError("[BusLocal] 缺少转换登记 "+key);
                throw new InvalidDataException("未完整登记转换 "+registered.Count+"/"+expected.Count);
            }
            active=true;
            Debug.Log("[BusLocal] 已核对 "+registered.Count+" 项战斗转换，绑定 "+methods.Count+" 个方法");
        }
        static object Dispatch(int id,object[] args)
        {
            var method=methods[id];
            try {calls++;return method.Invoke(null,args);}
            catch(Exception e)
            {
                if(failed.Add(id)) Debug.LogError("[BusLocal] 转换执行失败 "+method+" "+e);
                throw;
            }
        }
        internal static void Close()
        {
            active=false;
            enabled?.SetValue(null,null);
            invoke?.SetValue(null,null);
            invoke=enabled=null;
            methods.Clear();expected.Clear();registered.Clear();failed.Clear();calls=0;
        }
    }
}
