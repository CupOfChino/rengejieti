// 与已核对的单机转换器共同编译。只生成本版战斗目标的调用层，不加载或发布原版游戏库。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Mono.Cecil;
using Mono.Cecil.Cil;

internal static partial class InspectTransforms
{
    public static class WorkshopBuild
    {
        public static void Main(string[] args)
        {
            if(args.Length!=7) throw new ArgumentException("模组、宿主、原库、参考、转换记录、输出、单机核对表");
            string output=RulesOutput(args[5]);
            Directory.CreateDirectory(output);
            new Reader(new LocalInputs(args)).Workshop(args,output);
        }
    }

    sealed partial class Reader
    {
        // 未订阅的模块不会参与同一伤害方法的变换。只组合该方法用到的模块。
        static int Bit(string id)=>id switch {
            "BusCombat"=>1,"AttackTargetVisualizer"=>2,"RienPartner"=>4,
            "ValennaBattle"=>8,"TableCompanions"=>16,_=>throw new InvalidDataException(id)};
        public void Workshop(string[] args,string output)
        {
            using var resolver=new Resolver(args[2],args[3]);
            string source=Path.Combine(args[2],RuntimeName);
            using var module=ModuleDefinition.ReadModule(source,new ReaderParameters{AssemblyResolver=resolver});
            var callbacks=File.ReadAllLines(Path.Combine(args[6],"applied.tsv")).ToDictionary(r=>int.Parse(r.Split('\t')[6]));
            var groups=Checks.GroupBy(c=>Target(c).MetadataToken).ToDictionary(g=>g.Key,g=>g.ToArray());
            var sites=new Sites(module);
            var hooks=new BuildCallSites.CallSites(module);
            using var pack=ModuleDefinition.CreateModule("BusCombat.Rules",ModuleKind.Dll);
            var bridge=new Transfer(pack);
            var table=new List<string>();
            var applied=new List<string>();
            var verified=new HashSet<string>();
            foreach(int token in callbacks.Keys.Union(groups.Keys).OrderBy(i=>i))
            {
                var m=(MethodDefinition)module.LookupToken(token);
                if(callbacks.TryGetValue(token,out var row) && m.FullName!=row.Split('\t')[7])
                    throw new InvalidDataException(row);
                if(!groups.TryGetValue(token,out var all))all=Array.Empty<Check>();
                int mask=all.Aggregate(0,(bits,c)=>bits|Bit(c.Module));
                table.Add(string.Join("\t",token,m.DeclaringType.FullName.Replace('/','+'),m.Name,mask));
                for(int set=0;set<=mask;set++)
                {
                    if((set&mask)!=set || ((mask&1)!=0 && (set&1)==0)) continue;
                    if(set==0 && !callbacks.ContainsKey(token)) continue;
                    // Cecil 从同一只读输入重新取得原始方法体，各组合之间不继承修改。
                    m.Body=null;
                    if(set!=0)
                    {
                        var used=all.Where(c=>(Bit(c.Module)&set)!=0).ToArray();
                        ApplyGroup(used,Target(used[0]),m,sites,applied);
                    }
                    if(callbacks.ContainsKey(token))hooks.Attach(token,m);
                    string name="Rule"+token+"_"+set;
                    bridge.Method(m,name);
                    verified.Add(name);
                }
            }
            var expected=File.ReadAllLines(Path.Combine(args[6],"transformed.tsv"));
            if(!applied.ToHashSet().SetEquals(expected))throw new InvalidDataException("战斗转换与单机清单不一致");
            bridge.Finish();
            string path=Path.Combine(output,"rules.bytes");
            pack.Write(path);
            using var check=ModuleDefinition.ReadModule(path);
            var rules=check.GetType("BusCombat.Gameplay.Rules");
            if(!verified.SetEquals(rules.Methods.Select(m=>m.Name)))throw new InvalidDataException("方法清单缺失");
            foreach(var m in rules.Methods)ValidateBody(m);
            Report(Path.Combine(output,"bind.tsv"),table);
            Report(Path.Combine(output,"transforms.tsv"),sites.Rows);
            Report(Path.Combine(output,"transformed.tsv"),expected);
            Report(Path.Combine(output,"applied.tsv"),callbacks.Values);
            Console.WriteLine($"工坊目标 {table.Count}，含独立订阅组合 {verified.Count}，转换 {expected.Length}，桥接 {sites.Rows.Count}");
        }
    }

    // 把游戏类型始终引用回原程序集。实例参数显式放在首位，值类型状态机使用 ref。
    sealed class Transfer
    {
        readonly ModuleDefinition dest;
        readonly TypeDefinition rules;
        readonly Dictionary<TypeDefinition,TypeDefinition> hosts=new();
        readonly Dictionary<FieldDefinition,FieldDefinition> fields=new();
        readonly Dictionary<MethodDefinition,MethodDefinition> stubs=new();
        const string Ns="BusCombat.Gameplay";
        TypeDefinition TypeFor(string name)
        {
            var t=new TypeDefinition(Ns,name,TypeAttributes.Public|TypeAttributes.Abstract|TypeAttributes.Sealed,dest.TypeSystem.Object);
            dest.Types.Add(t);return t;
        }
        internal Transfer(ModuleDefinition module){dest=module;rules=TypeFor("Rules");}
        static bool Site(TypeReference t)=>t.Namespace==Ns && (t.Name=="TransformSites"||t.Name=="CallSites");
        void Ensure(TypeDefinition t)
        {
            if(hosts.TryGetValue(t,out var live)){
                foreach(var stub in t.Methods)
                    if(!stubs.ContainsKey(stub))stubs.Add(stub,Declare(stub,stub.Name,live));
                return;
            }
            var host=TypeFor(t.Name);hosts.Add(t,host);
            foreach(var f in t.Fields)
            {
                var field=new FieldDefinition(f.Name,f.Attributes,dest.ImportReference(f.FieldType));
                host.Fields.Add(field);fields.Add(f,field);
            }
            foreach(var m in t.Methods)stubs.Add(m,Declare(m,m.Name,host));
        }
        internal void Finish()
        {
            foreach(var kv in stubs)CopyBody(kv.Key,kv.Value);
        }
        internal void Method(MethodDefinition m,string name)=>CopyBody(m,Declare(m,name,rules));
        MethodDefinition Declare(MethodDefinition m,string name,TypeDefinition host)
        {
            if(m.HasGenericParameters||m.DeclaringType.HasGenericParameters||m.IsConstructor)throw new InvalidDataException(m.FullName);
            var copy=new MethodDefinition(name,MethodAttributes.Static|MethodAttributes.Public,dest.ImportReference(m.ReturnType));
            host.Methods.Add(copy);
            if(!m.IsStatic)
            {
                var self=dest.ImportReference(m.DeclaringType);
                copy.Parameters.Add(new ParameterDefinition(self.IsValueType?new ByReferenceType(self):self));
            }
            foreach(var p in m.Parameters)copy.Parameters.Add(new ParameterDefinition(dest.ImportReference(p.ParameterType)));
            return copy;
        }
        object Import(object operand)
        {
            if(operand is MethodDefinition m && Site(m.DeclaringType)){Ensure(m.DeclaringType);return stubs[m];}
            if(operand is FieldDefinition f && Site(f.DeclaringType)){Ensure(f.DeclaringType);return fields[f];}
            return operand switch {
                TypeReference t=>dest.ImportReference(t),
                MethodReference method=>dest.ImportReference(method),
                FieldReference field=>dest.ImportReference(field),
                CallSite=>throw new InvalidDataException("不支持间接调用"),_=>operand};
        }
        void CopyBody(MethodDefinition m,MethodDefinition copy)
        {
            var input=m.Body;var body=copy.Body;
            body.InitLocals=input.InitLocals;
            foreach(var v in input.Variables)body.Variables.Add(new VariableDefinition(dest.ImportReference(v.VariableType)));
            var map=new Dictionary<Instruction,Instruction>();
            foreach(var op in input.Instructions)
            {
                var ins=Instruction.Create(OpCodes.Nop);
                ins.OpCode=op.OpCode;
                map.Add(op,ins);
                body.Instructions.Add(ins);
            }
            Instruction At(Instruction value)=>value==null?null:map[value];
            foreach(var op in input.Instructions)
                map[op].Operand=op.Operand switch {
                    ParameterDefinition p=>copy.Parameters[p.Index+(m.IsStatic?0:1)],
                    VariableDefinition v=>body.Variables[v.Index],
                    Instruction ins=>At(ins),Instruction[] list=>list.Select(At).ToArray(),_=>Import(op.Operand)};
            foreach(var h in input.ExceptionHandlers)
                body.ExceptionHandlers.Add(new ExceptionHandler(h.HandlerType){
                    CatchType=h.CatchType==null?null:dest.ImportReference(h.CatchType),
                    TryStart=At(h.TryStart),TryEnd=At(h.TryEnd),HandlerStart=At(h.HandlerStart),
                    HandlerEnd=At(h.HandlerEnd),FilterStart=At(h.FilterStart)});
        }
    }
}