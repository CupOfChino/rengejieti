// 仅用于已核过的 4.0.1 Windows 单机版。DepModLoader 在热更装载后运行。
// 保留原始 MethodInfo、签名和调用约定，仅将本版战斗方法关联到对应的托管解释体。
// 对照 il2cpp_plus 6000.0.x-main/libil2cpp/il2cpp-class-internals.h 的 MethodInfo。
// 既不修改磁盘游戏文件，也不写原生指令。未知引擎版本不尝试猜测布局。
using System;
using System.Collections.Generic;
using System.Reflection;
using System.IO;
using UnityEngine;

namespace BusCombat.Gameplay
{
    internal static class BattleRules
    {
        // 此布局只对 Catalog 核对过的 GameAssembly 有效。启动前先用框架自己的方法验证。
        [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Explicit)]
        struct InterpretedMethod
        {
            [System.Runtime.InteropServices.FieldOffset(72)] public int Token;
            [System.Runtime.InteropServices.FieldOffset(82)] public byte Parameters;
            [System.Runtime.InteropServices.FieldOffset(88)] public IntPtr Body;
        }
        static readonly MethodInfo prepare=Type.GetType("HybridCLR.RuntimeApi, HybridCLR.Runtime",true)
            .GetMethod("PreJitMethod",new[]{typeof(MethodInfo)});
        sealed class Change
        {
            internal MethodInfo Source,Rule;
            internal IntPtr Before,After;
        }
        static readonly List<Change> plan=new();
        static int applied;
        static unsafe InterpretedMethod* Warm(MethodInfo method)
        {
            if(method.IsAbstract || method.IsGenericMethod || method.DeclaringType.IsGenericType ||
                prepare==null || !((bool)prepare.Invoke(null,new object[]{method})))
                throw new InvalidOperationException("无法预热 "+method);
            var info=(InterpretedMethod*)method.MethodHandle.Value;
            if(info==null || info->Token!=method.MetadataToken || info->Parameters!=method.GetParameters().Length ||
                info->Body==IntPtr.Zero)throw new InvalidDataException("解释方法布局不符 "+method);
            return info;
        }
        static int One(int input)=>1+input;
        static int Two(int input)=>2+input;
        static unsafe void SelfTest()
        {
            var a=typeof(BattleRules).GetMethod(nameof(One),BindingFlags.Static|BindingFlags.NonPublic);
            var b=typeof(BattleRules).GetMethod(nameof(Two),BindingFlags.Static|BindingFlags.NonPublic);
            var first=Warm(a);
            var saved=first->Body;
            int Read()=>(int)a.Invoke(null,new object[]{42});
            if(Read()!=43)throw new InvalidOperationException("框架自检异常");
            try
            {
                first->Body=Warm(b)->Body;
                if(Read()!=44)throw new InvalidOperationException("解释体自检失败");
            }
            finally{first->Body=saved;}
            if(Read()!=43)throw new InvalidOperationException("解释体复位失败");
        }
        static void CheckSignature(MethodInfo original,MethodInfo rule)
        {
            var p=original.GetParameters();
            var q=rule.GetParameters();
            int self=original.IsStatic?0:1;
            if(!rule.IsStatic || rule.ReturnType!=original.ReturnType || q.Length!=p.Length+self)
                throw new InvalidDataException("方法签名不匹配 "+rule.Name);
            if(self!=0)
            {
                var t=original.DeclaringType;
                if(q[0].ParameterType!=(t.IsValueType?t.MakeByRefType():t))
                    throw new InvalidDataException("实例类型不匹配 "+rule.Name);
            }
            for(int i=0;i<p.Length;i++)
                if(p[i].ParameterType!=q[i+self].ParameterType)
                    throw new InvalidDataException("参数不匹配 "+rule.Name);
        }
        internal static unsafe void Prepare(Assembly rules,string dir,int selection)
        {
            if(IntPtr.Size!=8 || Application.unityVersion!="6000.0.64f1" || CoreHelper.IsInNetworkWorld ||
                typeof(CoreHelper).Assembly.GetName().Name!="Project.Scripts.Runtime" ||
                rules.GetName().Name!="BusCombat.Rules" || plan.Count!=0)
                throw new InvalidOperationException("当前环境不适配此单机战斗版本");
            SelfTest();
            var host=rules.GetType("BusCombat.Gameplay.Rules",true);
            var seen=new HashSet<int>();
            const BindingFlags flags=BindingFlags.Instance|BindingFlags.Static|BindingFlags.DeclaredOnly|
                BindingFlags.Public|BindingFlags.NonPublic;
            foreach(string line in File.ReadAllLines(Path.Combine(dir,"bind.tsv")))
            {
                var f=line.Split('\t');
                int token=int.Parse(f[0]);
                if(!seen.Add(token))throw new InvalidDataException("重复回调");
                int set=selection&int.Parse(f[3]);
                var rule=host.GetMethod("Rule"+token+"_"+set);
                if(rule==null && set==0)continue;
                if(rule==null)throw new MissingMethodException(line);
                var owner=typeof(CoreHelper).Assembly.GetType(f[1],true);
                MethodInfo original=null;
                foreach(var candidate in owner.GetMethods(flags))
                    if(candidate.MetadataToken==token && candidate.Name==f[2]){original=candidate;break;}
                if(original==null)throw new MissingMethodException(line);
                CheckSignature(original,rule);
                var before=Warm(original)->Body;
                var after=Warm(rule)->Body;
                plan.Add(new Change{Source=original,Rule=rule,Before=before,After=after});
            }
            if(plan.Count==0)throw new InvalidDataException("空回调表");
        }
        internal static unsafe void Activate()
        {
            if(applied!=0 || CoreHelper.IsInNetworkWorld) throw new InvalidOperationException();
            foreach(var c in plan)
            {
                var current=(InterpretedMethod*)c.Source.MethodHandle.Value;
                if(current->Body!=c.Before || ((InterpretedMethod*)c.Rule.MethodHandle.Value)->Body!=c.After)
                    throw new InvalidOperationException("方法已被改动 "+c.Source);
                current->Body=c.After;
                applied++;
            }
            Debug.Log("[BusWorkshop] 单机战斗方法已接入 "+applied);
        }
        internal static unsafe void Close()
        {
            while(applied>0)
            {
                var c=plan[--applied];
                var method=(InterpretedMethod*)c.Source.MethodHandle.Value;
                if(method->Body==c.After)method->Body=c.Before;
            }
            plan.Clear();
        }
    }
}