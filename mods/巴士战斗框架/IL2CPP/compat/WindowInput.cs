// 针对本地单机 build 27439983 的输入兼容试验。只生成独立输出，不写入游戏。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using Mono.Cecil;
using Mono.Cecil.Cil;
using static Mono.Cecil.Cil.OpCodes;

internal static class WindowInput
{
    sealed class LocalReferences : DefaultAssemblyResolver
    {
        public void Register(string source)
        {
            RegisterAssembly(AssemblyDefinition.ReadAssembly(source,new ReaderParameters{AssemblyResolver=this}));
        }
    }
    const string Baseline="6590A4F06DE4755749B2161DD2A1502238ED435EA1C2E8D3FB4C14EF4F9EE36A";
    static void Require(bool ok,string context)
    {
        if(!ok) throw new InvalidDataException(context);
    }
    public static void Main(string[] args)
    {
        if(args.Length!=3) throw new ArgumentException("需要原版引用、程序集引用目录和输出文件");
        var bytes=File.ReadAllBytes(args[0]);
        Require(Convert.ToHexString(SHA256.HashData(bytes))==Baseline,"版本不同，请先用纯游戏复测输入");
        using var resolver=new LocalReferences();
        resolver.Register(Path.Combine(Path.GetDirectoryName(args[0]),"Project.Data.Runtime.dll.bytes"));
        resolver.AddSearchDirectory(args[1]);
        using var module=ModuleDefinition.ReadModule(new MemoryStream(bytes,false),new ReaderParameters{AssemblyResolver=resolver});
        Require(!module.Assembly.Name.HasPublicKey && module.Name=="Project.Scripts.Runtime.dll","非预期程序集");
        var guard=module.GetType("KeyboardMoveWindowGuard");
        MethodDefinition Method(string name)=>guard.Methods.Single(m=>m.Name==name);
        var references=module.GetMemberReferences().OfType<MethodReference>().ToArray();
        MethodReference Ref(string signature)=>references.First(r=>r.FullName==signature);
        var ctor=Method(".ctor");
        var own=Method("HasLocalOwnership");
        var update=Method("Update");
        static bool Calls(Instruction i,string name)=>i.OpCode==Call &&
            i.Operand is MethodReference m && m.DeclaringType.Name=="KeyboardMoveWindowGuard" && m.Name==name;
        // 原始进程 ID 只由窗口归属判断使用。保留集合初始化和构造链。
        var getId=ctor.Body.Instructions.Single(i=>Calls(i,"GetCurrentProcessId"));
        Require(getId.Previous.OpCode==Ldarg_0 && getId.Next.OpCode==Stfld &&
            ((FieldReference)getId.Next.Operand).Name=="processId","进程标识初始化已变化");
        var p=ctor.Body.GetILProcessor();
        p.Remove(getId.Previous);
        p.Remove(getId.Next);
        p.Remove(getId);

        // 只有应用在前台、未暂停、光标位于游戏视口时才接受移动。
        var rectCtor=Ref("System.Void UnityEngine.Rect::.ctor(System.Single,System.Single,System.Single,System.Single)");
        var rect=new VariableDefinition(rectCtor.DeclaringType);
        own.Body=new MethodBody(own){InitLocals=true};
        own.Body.Variables.Add(rect);
        var il=own.Body.GetILProcessor();
        var no=Instruction.Create(Ldc_I4_0);
        il.Emit(Ldarg_0);
        il.Emit(Ldfld,guard.Fields.Single(f=>f.Name=="paused"));
        il.Emit(Brtrue,no);
        il.Emit(Call,Ref("System.Boolean UnityEngine.Application::get_isFocused()"));
        il.Emit(Brfalse,no);
        il.Emit(Ldloca,rect);
        il.Emit(Ldc_R4,0f);
        il.Emit(Ldc_R4,0f);
        il.Emit(Call,Ref("System.Int32 UnityEngine.Screen::get_width()"));
        il.Emit(Conv_R4);
        il.Emit(Call,Ref("System.Int32 UnityEngine.Screen::get_height()"));
        il.Emit(Conv_R4);
        il.Emit(Call,rectCtor);
        il.Emit(Ldloca,rect);
        il.Emit(Call,Ref("UnityEngine.Vector3 Input::get_mousePosition()"));
        il.Emit(Call,Ref("System.Boolean UnityEngine.Rect::Contains(UnityEngine.Vector3)"));
        il.Emit(Ret);
        il.Append(no);
        il.Emit(Ret);

        // 只使用游戏已映射的 KeyCode。保留原版 Rewired、组合键与 KeyState.Observe。
        var code=update.Body.Instructions;
        var vk=code.Single(i=>Calls(i,"GetVirtualKey"));
        var held=code.Single(i=>Calls(i,"GetAsyncKeyState"));
        var value=held;
        while(value!=null && value.OpCode!=Newobj) value=value.Next;
        Require(value!=null && ((MethodReference)value.Operand).DeclaringType.FullName=="System.Nullable`1<System.Boolean>" &&
            vk.Previous.Operand is VariableDefinition key && key.VariableType.FullName=="UnityEngine.KeyCode","移动键采样已变化");
        p=update.Body.GetILProcessor();
        var next=vk.Next;
        vk.Operand=Ref("System.Boolean Input::GetKey(UnityEngine.KeyCode)");
        while(next!=value)
        {
            var keep=next.Next;
            p.Remove(next);
            next=keep;
        }
        var methods=new HashSet<string>{ctor.FullName,own.FullName,update.FullName};
        var path=args[2];
        using(var stream=new FileStream(path,FileMode.CreateNew,FileAccess.Write)) module.Write(stream);
        using var result=ModuleDefinition.ReadModule(path);
        var active=result.GetType("KeyboardMoveWindowGuard").Methods.Where(m=>methods.Contains(m.FullName)).ToArray();
        Require(active.Length==3 && !active.SelectMany(m=>m.Body.Instructions).Any(i=>i.Operand is MethodReference r &&
            r.DeclaringType.Name==guard.Name && (r.Name=="GetVirtualKey" || Method(r.Name).IsPInvokeImpl)),"仍存在未适配的输入调用");
        var after=result.GetTypes().SelectMany(t=>t.Methods).ToDictionary(m=>m.MetadataToken.ToUInt32());
        using var original=ModuleDefinition.ReadModule(new MemoryStream(bytes,false));
        int count=0;
        foreach(var m in original.GetTypes().SelectMany(t=>t.Methods))
        {
            Require(after.TryGetValue(m.MetadataToken.ToUInt32(),out var n) && n.FullName==m.FullName,"方法编号发生变化 "+m.FullName);
            if(!methods.Contains(m.FullName) && m.HasBody)
                Require(n.Body.Instructions.Count==m.Body.Instructions.Count,"非目标方法指令数变化 "+m.FullName);
            count++;
        }
        Require(count==after.Count,"方法数量发生变化");
        Console.WriteLine($"输入适配完成，变更 3 处，方法序号核对 {count} 项");
    }
}
