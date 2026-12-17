using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Cysharp.Threading.Tasks;
using UnityEngine;

namespace BusCombat.Gameplay
{
    // 只接本机单机模组构建公开的委托。所有订阅均可撤销，原版程序集没有这些字段。
    public static class HookRegistry
    {
        const int Instance=-1, Result=-2, State=-3, RunOriginal=-4, Method=-5, ExceptionArg=-6, Field=-7;
        sealed class Frame
        {
            public bool Run=true;
            public readonly Dictionary<Type,object> Saved=new();
        }
        sealed class Hook
        {
            internal string Owner,Kind;
            internal string[] Before,After;
            internal int Priority;
            internal bool SkipIfCancelled,ErrorLogged;
            internal MethodInfo Call;
            internal MethodBase Target;
            internal ParameterInfo[] Params;
            internal int[] Map;
            internal FieldInfo[] Fields;
        }
        // 各模组与游戏的元数据编号会重复，登记和调用都必须按程序集分区。
        sealed class Bound
        {
            public FieldInfo First,Last;
            public HashSet<int> Known=new();
            public Dictionary<int,List<Hook>> Hooks=new();
            public bool Enter(int id,object instance,object[] args)
            {
                if(!PlayerLoopHelper.IsMainThread || !Hooks.TryGetValue(id,out var list) || list.Count==0 ||
                   CoreHelper.IsInNetworkWorld)return true;
                var frame=new Frame();
                args[args.Length-1]=frame;
                Run(list,"Prefix",instance,args,frame);
                return frame.Run;
            }
            public bool Leave(int id,object instance,object[] args)
            {
                if(args[args.Length-1] is Frame frame && Hooks.TryGetValue(id,out var list))
                {
                    Run(list,"Postfix",instance,args,frame);
                    Run(list,"Finalizer",instance,args,frame);
                }
                return true;
            }
        }
        static readonly Dictionary<Module,Bound> bindings=new();
        public static int Count {get;private set;}
        public static int Calls {get;private set;}
        public static int Errors {get;private set;}
        public static int Unavailable {get;private set;}
        public static void Bind(Assembly assembly,string[] targets)
        {
            var type=assembly.GetType("BusCombat.Gameplay.CallSites",true);
            var first=type.GetField("Before");
            var last=type.GetField("After");
            if(first==null || last==null || first.GetValue(null)!=null || last.GetValue(null)!=null)
                throw new InvalidOperationException("巴士回调接口不存在或已使用");
            var item=new Bound{First=first,Last=last};
            var name=assembly.GetName().Name+".dll";
            foreach(var line in targets)
            {
                var cols=line.Split('\t');
                if(cols.Length!=8 || cols[0]!=name ||
                   !int.TryParse(cols[6],out var token) || !item.Known.Add(token))
                    throw new InvalidOperationException("业务回调清单错误");
            }
            bindings.Add(type.Module,item);
            first.SetValue(null,new Func<int,object,object[],bool>(item.Enter));
            last.SetValue(null,new Func<int,object,object[],bool>(item.Leave));
        }
        public static void Close()
        {
            foreach(var bound in bindings.Values){bound.First.SetValue(null,null);bound.Last.SetValue(null,null);}
            bindings.Clear();Count=0;
        }
        static string[] Order(MethodInfo method,string name)
        {
            var ids=new List<string>();
            foreach(MemberInfo member in new MemberInfo[]{method,method.DeclaringType})
            foreach(var attribute in member.GetCustomAttributes(false))
            {
                var type=attribute.GetType();
                if(type.Name=="Harmony"+name && type.GetField(name.ToLowerInvariant())?.GetValue(attribute) is string[] values)
                    ids.AddRange(values);
            }
            return ids.ToArray();
        }
        public static void Register(string owner,MethodBase original,MethodInfo callback,string kind,int priority)
        {
            if(kind=="Transpiler" && LocalTransforms.Register(original,callback)){Count++;return;}
            if(original==null || !bindings.TryGetValue(original.Module,out var binding) ||
                !binding.Known.Contains(original.MetadataToken) || kind=="Transpiler" ||
                (kind!="Prefix" && kind!="Postfix" && kind!="Finalizer"))
            {
                Unavailable++;
                throw new NotSupportedException("当前构建未接入 "+kind+" "+original?.DeclaringType+"."+original?.Name);
            }
            if(!callback.IsStatic)throw new NotSupportedException("需静态回调");
            var args=original.GetParameters();
            var p=callback.GetParameters();
            var h=new Hook { Owner=owner,Call=callback,Target=original,Kind=kind,Priority=priority,
                Before=Order(callback,"Before"),After=Order(callback,"After"),Params=p,
                SkipIfCancelled=callback.ReturnType==typeof(bool) || p.Any(x=>x.ParameterType.IsByRef),
                Map=new int[p.Length],Fields=new FieldInfo[p.Length] };
            for(int i=0;i<p.Length;i++)
            {
                string n=p[i].Name;
                int k=n switch {
                    "__instance"=>Instance,"__result"=>Result,"__state"=>State,
                    "__runOriginal"=>RunOriginal,"__originalMethod"=>Method,"__exception"=>ExceptionArg,
                    _ when n.StartsWith("___",StringComparison.Ordinal)=>Field,
                    _ when n.StartsWith("__",StringComparison.Ordinal) && int.TryParse(n.Substring(2),out int j)=>j,
                    _=>Array.FindIndex(args,x=>x.Name==n) is int index && index>=0 ? index : int.MaxValue
                };
                if(k>=args.Length)throw new NotSupportedException("找不到参数 "+n+" "+original);
                if(k==Field)
                {
                    for(var t=original.DeclaringType;t!=null && h.Fields[i]==null;t=t.BaseType)
                        h.Fields[i]=t.GetField(n.Substring(3),BindingFlags.Static|BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic);
                    if(h.Fields[i]==null)throw new MissingFieldException(n);
                }
                h.Map[i]=k;
            }
            var hooks=binding.Hooks;
            if(!hooks.TryGetValue(original.MetadataToken,out var list)) hooks[original.MetadataToken]=list=new();
            if(list.Any(v=>v.Call==callback && v.Kind==kind && v.Owner==owner))return;
            int at=list.FindIndex(v=>h.Before.Contains(v.Owner) || v.After.Contains(owner) ||
                (v.Priority<h.Priority && !h.After.Contains(v.Owner) && !v.Before.Contains(owner)));
            list.Insert(at<0 ? list.Count : at,h);Count++;
        }
        public static void Unregister(string owner)
        {
            foreach(var item in bindings.Values)
                foreach(var group in item.Hooks.Values) Count-=group.RemoveAll(h=>h.Owner==owner);
        }
        static void Run(List<Hook> group,string kind,object instance,object[] args,Frame frame)
        {
            for(int ordinal=0;ordinal<group.Count;ordinal++)
            {
                Hook h=group[ordinal];
                if(h.Kind!=kind || (kind=="Prefix" && !frame.Run && h.SkipIfCancelled)) continue;
                try
                {
                    object[] values=new object[h.Map.Length];
                    for(int i=0;i<values.Length;i++)
                    {
                        int k=h.Map[i];
                        values[i]=k switch {
                            Instance=>instance, Result=>args[args.Length-2], RunOriginal=>frame.Run,
                            State=>frame.Saved.TryGetValue(h.Call.DeclaringType,out var state)?state:null,
                            Field=>h.Fields[i].GetValue(instance), Method=>h.Target, ExceptionArg=>null,
                            _=>args[k]
                        };
                    }
                    var result=h.Call.Invoke(null,values);
                    Calls++;
                    for(int i=0;i<values.Length;i++)
                    {
                        if(!h.Params[i].ParameterType.IsByRef)continue;
                        int k=h.Map[i];
                        if(k==Result)args[args.Length-2]=values[i];
                        else if(k==State)frame.Saved[h.Call.DeclaringType]=values[i];
                        else if(k==Field)h.Fields[i].SetValue(instance,values[i]);
                        else if(k>=0)args[k]=values[i];
                    }
                    if(kind=="Prefix" && result is bool ok && !ok)frame.Run=false;
                }
                catch(Exception ex)
                {
                    Errors++;
                    if(!h.ErrorLogged){h.ErrorLogged=true;Debug.LogError("[Bus] "+h.Owner+" "+h.Call+" "+ex);}
                }
            }
        }
    }
}
