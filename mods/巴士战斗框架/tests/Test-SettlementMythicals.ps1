#Requires -Version 7.2
# 单独 pwsh 运行。用正式筛选函数和模拟快照检查展示、原清单与原版首次解锁计数。
$ErrorActionPreference='Stop'
$root=(Get-Item $PSScriptRoot).Parent.FullName
$src=[IO.File]::ReadAllText("$root/src/SettlementMythicals.cs")
$start=$src.IndexOf('internal static List<int> Visible(', [StringComparison]::Ordinal)
$end=$src.IndexOf('static MethodBase TargetMethod()', [StringComparison]::Ordinal)
if ($start -lt 0 -or $end -le $start) {throw '结算筛选函数入口已变化'}
$fixture=@'
using System;
using System.Collections.Generic;
using System.Linq;
namespace UnityEngine {
    static class Debug { public static int Warnings; public static void LogWarning(string s) => Warnings++; }
}
enum EItemAttr { Mythical }
class ItemData {
    public int MythicalId;
    public List<EItemAttr> ItemAttrValue = new List<EItemAttr> { EItemAttr.Mythical };
}
class MOD_Dynamic_Item {
    public int Id;
    public bool Projected, IsLockedOnNpc;
    public ItemData Config;
    public bool IsMythicalProjection() => Projected;
}
class Singleton<T> where T : new() { public static T Instance = new T(); }
class HallWorld {
    public bool Fail;
    public bool CheckMythicalItem(int myth) {
        if (Fail && myth == 10) throw new InvalidOperationException();
        return myth == 10;
    }
}
public static class SettlementChecks {
    // VISIBLE
    static MOD_Dynamic_Item Item(int id, bool projection = false, bool locked = false) =>
        new MOD_Dynamic_Item { Id=id, Projected=projection, IsLockedOnNpc=locked,
            Config=new ItemData { MythicalId=id/10 } };

    static int passed;
    static void Check(string name, int[] ids, MOD_Dynamic_Item[] team, params int[] expected) {
        var original = ids.ToList();
        var items = team?.ToList();
        int CountNew(IEnumerable<int> list) => list.Count(id => id/10 != 10);
        for (int i=0; i<2; ++i) {
            var visible = Visible(original, items, out int hidden);
            if (!visible.SequenceEqual(expected) || !original.SequenceEqual(ids) ||
                hidden + CountNew(visible) != CountNew(ids))
                throw new Exception(name + " 显示 " + string.Join(",", visible) + " 隐藏计数 " + hidden);
        }
        passed++;
    }
    public static void Run() {
        var carried = Item(101,true);
        var real = Item(101);
        var single = new[]{101};
        Check("只带入剑谱，整栏为空",single,new[]{carried});
        Check("同一编号有实物",single,new[]{carried,real},101);
        Check("同一编号实物在前",single,new[]{real,carried},101);
        Check("已解锁但本局有实物",single,new[]{real},101);
        Check("同神话的另一件实物",single,new[]{carried,Item(102)},102);
        Check("已按实物去重",new[]{102},new[]{Item(102),carried},102);
        Check("本局首次获取",new[]{201},new[]{Item(201)},201);
        Check("投影夹在奖励中，未知项保留",new[]{201,101,301},new[]{Item(201),carried},201,301);
        Check("NPC 锁定物品不算所得",single,new[]{carried,Item(101,false,true)});
        Check("未解锁投影仍保留原积分",new[]{201,301},new[]{Item(201,true),Item(301)},301);
        Check("缺失快照",single,null,101);
        Check("空清单",Array.Empty<int>(),new[]{carried});
        Check("空项及缺配置",single,new MOD_Dynamic_Item[]{null,new MOD_Dynamic_Item()},101);
        var common=Item(101,true);
        common.Config.ItemAttrValue.Clear();
        Check("普通物品不参与",single,new[]{common},101);
        if (UnityEngine.Debug.Warnings != 0) throw new Exception("正常场景发生异常");
        Singleton<HallWorld>.Instance.Fail=true;
        Check("中途失败恢复原清单及积分",new[]{201,101},new[]{Item(201,true),carried},201,101);
        if (UnityEngine.Debug.Warnings != 2) throw new Exception("未触发预期的异常处理");
        Console.WriteLine("PASS 结算神话物品 " + passed + " 组，每组重复渲染两次");
    }
}
'@
Add-Type -TypeDefinition $fixture.Replace('// VISIBLE',$src.Substring($start,$end-$start))
[SettlementChecks]::Run()
