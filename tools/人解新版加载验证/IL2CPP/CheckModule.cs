// 这是按模组拆分的依赖检查，不包含原模组的游戏事件处理代码。
using BusCombat.Runtime;
using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

public sealed class CheckModule : IBusModule
{
    public void Start(BusContext game)
    {
        using var reader=new StreamReader(GetType().Assembly.GetManifestResourceStream("targets.tsv"));
        int count=0;
        for(string row=reader.ReadLine();row!=null;row=reader.ReadLine())
        {
            string[] t=row.Split('\t');
            string expected=Regex.Replace(t[7],@"\x60\d+(?=<)","").Replace('/','.');
            var candidates=game.Methods(t[0],t[1],t[2],t[3]);
            if(candidates.Count(m=>m.Signature==expected && m.Token==uint.Parse(t[6]) &&
               m.ParameterCount==uint.Parse(t[4]) && m.IsStatic==bool.Parse(t[5]))!=1)
                throw new MissingMethodException(expected);
            count++;
        }
        if(count==0 || !game.Holds("Success","Success") || game.Holds("Fail","GreatFail"))
            throw new InvalidOperationException("未核实完整的游戏接口");
    }
    public void Dispose() {}
}
