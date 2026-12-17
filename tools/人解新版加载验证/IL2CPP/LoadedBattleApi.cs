using System;
using System.IO;
using BusCombat.Runtime;

internal static class LoadedBattleApi
{
    internal static void Compare(BusContext game,string directory)
    {
        string path=Path.Combine(directory,"targets.tsv");
        if (!File.Exists(path)) return;
        using var output=new StreamWriter(new FileStream(Path.Combine(directory,"observed.tsv"),FileMode.CreateNew,FileAccess.Write));
        output.WriteLine("Expected\tStatus\tStatic\tToken\tObserved");
        foreach (string row in File.ReadLines(path))
        {
            var t=row.Split('\t');
            if (t.Length!=8) throw new InvalidDataException("签名文件格式错误");
            if (t[0]=="BusCombat.dll") { output.WriteLine(t[7]+"\tmod-only\t\t\t"); continue; }
            bool any=false;
            foreach(var method in game.Methods(t[0],t[1],t[2],t[3]))
            {
                if(method.ParameterCount!=uint.Parse(t[4])) continue;
                output.WriteLine($"{t[7]}\tcandidate\t{method.IsStatic}\t{method.Token}\t{method.Signature}");
                any=true;
            }
            if (!any) output.WriteLine(t[7]+"\tno-method\t\t\t");
        }
    }
}