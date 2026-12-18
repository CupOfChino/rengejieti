#Requires -Version 7.2
# 用真实 HookRegistry 跑两个独立模块的 Task 接力。只在独立 pwsh 进程内验证。
$ErrorActionPreference='Stop'
$registry=[IO.File]::ReadAllText((Join-Path $PSScriptRoot '../IL2CPP/Gameplay/HookRegistry.cs'))
$fixture=@'
namespace Cysharp.Threading.Tasks { public static class PlayerLoopHelper { public static bool IsMainThread=>true; } }
namespace UnityEngine { public static class Debug { public static void LogError(object e)=>throw new Exception(e.ToString()); } }
namespace BusCombat.Gameplay {
    using System.Threading.Tasks;
    static class LocalTransforms {public static bool Register(MethodBase m,MethodInfo h)=>false;}
    static class CoreHelper {public static bool IsInNetworkWorld=>false;}
    public static class CallSites {
        public static Func<int,object,object[],bool> Before=null,After=null;
    }
    public static class Exercise {
        public enum Trigger { ActionStart=2 }
        static bool cancel;
        static List<string> log=new();
        public static Task<int> Action(Trigger arg)=>throw new NotImplementedException();
        static class First {
            public static bool Prefix(Trigger __0,out int __state,ref Task<int> __result){
                if(__0!=Trigger.ActionStart)throw new Exception("枚举");
                __state=41; log.Add("A");
                if(cancel)__result=Task.FromResult(7);
                return !cancel;
            }
            public static void Postfix(int __state,ref Task<int> __result) {
                if(__state!=41)throw new Exception("状态 A");
                __result=Then(__result,1);
            }
            public static void Finalizer(int __state){log.Add("a"+__state);}
        }
        static class Second {
            public static void Prefix(Trigger __0){log.Add("B");}
            public static void Postfix(bool __runOriginal,ref Task<int> __result,out string __state){
                if(__runOriginal==cancel)throw new Exception("取消标志");
                __state="42"; __result=Then(__result,2);
            }
            public static void Finalizer(string __state){log.Add("b"+__state);}
        }
        static async Task<int> Then(Task<int> task,int add)=>10*await task+add;
        public static void Run(){
            var m=typeof(Exercise).GetMethod("Action"); int token=m.MetadataToken;
            var asm=m.Module.Assembly;
            HookRegistry.Bind(asm,new[]{asm.GetName().Name+".dll\t\tDummy\tAction\t1\tTrue\t"+token+"\ttest"});
            try {
                foreach(var type in new[]{typeof(First),typeof(Second)})
                    foreach(string name in new[]{"Prefix","Postfix","Finalizer"})
                        HookRegistry.Register(type.Name,m,type.GetMethod(name),name,400);
                foreach(string mode in new[]{"deferred","cancel","failure","cancelled-task"}){
                    log.Clear();cancel=mode=="cancel";
                    var task=new TaskCompletionSource<int>();
                    object[] args={Trigger.ActionStart,null,null};
                    if(CallSites.Before(token,null,args)==cancel)throw new Exception("前缀");
                    if(!cancel)args[1]=task.Task;
                    CallSites.After(token,null,args);
                    var result=(Task<int>)args[1];
                    if(string.Join(",",log)!="A,B,a41,b42" || result.IsCompleted!=cancel)throw new Exception("清理顺序 "+mode);
                    if(mode=="failure")task.SetException(new InvalidOperationException("expected"));
                    else if(mode=="cancelled-task")task.SetCanceled();
                    else task.SetResult(3);
                    try {
                        int value=result.GetAwaiter().GetResult();
                        if(value!=(cancel?712:312) || mode=="failure" || mode=="cancelled-task")throw new Exception("结果");
                    }catch(InvalidOperationException e) when(mode=="failure" && e.Message=="expected"){}
                    catch(OperationCanceledException) when(mode=="cancelled-task"){}
                    Console.WriteLine("PASS "+mode);
                }
                if(HookRegistry.Errors!=0 || HookRegistry.Calls!=24)throw new Exception("回调计数");
            }finally{ HookRegistry.Close(); }
        }
    }
}
'@
Add-Type -TypeDefinition ($registry+[Environment]::NewLine+$fixture)
[BusCombat.Gameplay.Exercise]::Run()
