// 只调用无战斗副作用的公开骰级换算方法。Harmony 只验证测试程序集内的防守判断。
using System;
using System.Runtime.CompilerServices;
using HarmonyLib;
using BusCombat.Runtime;

internal enum EDiceResult { None, GreatSuccess, Success, GreatFail, Fail, DiffSuc, ExtremeSuccess }

internal static class DiceCheck
{
    static readonly int[] Levels=new int[7];
    internal static int GetLevel(this EDiceResult d) => Levels[(int)d];

    static int calls;
    [MethodImpl(MethodImplOptions.NoInlining)]
    static bool CheckRien(EDiceResult defence, EDiceResult attack) => RienSample.Check(defence,attack);
    static void Count() => calls++;

    internal static string Run(BusContext game)
    {
        var values=Enum.GetValues<EDiceResult>();
        foreach(var d in values) Levels[(int)d]=game.GetLevel(d.ToString());
        var observed=string.Join(",",Levels);
        if(observed!="0,5,2,0,1,3,4") throw new InvalidOperationException("骰级与本地基线不一致 "+observed);
        var patcher=new Harmony("local.depersonalization.bootstrapcheck.dice");
        var target=AccessTools.Method(typeof(DiceCheck),nameof(CheckRien));
        var post=AccessTools.Method(typeof(DiceCheck),nameof(Count));
        calls=0;
        int cases=0;
        try
        {
            patcher.Patch(target,postfix:new HarmonyMethod(post));
            foreach(var defence in values)
            foreach(var attack in values)
            {
                bool expected=defence.GetLevel()>=2 && defence.GetLevel()>=attack.GetLevel();
                if (CheckRien(defence,attack)!=expected || BusSample.Holds(defence,attack)!=expected ||
                    game.Holds(defence.ToString(),attack.ToString())!=expected)
                    throw new InvalidOperationException("对抗结果不符 "+defence+"/"+attack);
                cases++;
            }
        }
        finally { patcher.Unpatch(target,post); }
        CheckRien(EDiceResult.Success,EDiceResult.Success);
        if (calls!=cases) throw new InvalidOperationException("插件内部回调次数不符 "+calls);
        return $"game-levels={observed} pairs={cases} local-postfix={calls} unpatched=True";
    }
}