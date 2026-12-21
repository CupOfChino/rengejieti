#Requires -Version 7.2
# 单独 pwsh 运行。用正式去重与筛选函数、可视化装备表和模拟快照检查结算。
param([string]$Visualizer)
$ErrorActionPreference='Stop'
$root=(Get-Item $PSScriptRoot).Parent.FullName
if(!$Visualizer){$Visualizer="$root/../可视化攻击目标"}
$src=[IO.File]::ReadAllText("$root/src/SettlementMythicals.cs")
$tagStart=$src.IndexOf('internal const string NoSettlement', [StringComparison]::Ordinal)
$tagEnd=$src.IndexOf('static MethodBase TargetMethod()', [StringComparison]::Ordinal)
$start=$src.IndexOf('internal static List<int> Visible(', [StringComparison]::Ordinal)
$end=$src.LastIndexOf('static MethodBase TargetMethod()', [StringComparison]::Ordinal)
if ($tagStart -lt 0 -or $tagEnd -le $tagStart -or $start -lt $tagEnd -or $end -le $start) {throw '结算筛选函数入口已变化'}
$fixture=@'
using System;
using System.Collections.Generic;
using System.Linq;
using MOD;
namespace UnityEngine {
    static class Debug { public static int Warnings; public static void LogWarning(string s) => Warnings++; }
}
enum EItemAttr { Mythical }
namespace MOD {
class ItemData {
    public int MythicalId;
    public List<string> TagList;
    public List<EItemAttr> ItemAttrValue = new List<EItemAttr> { EItemAttr.Mythical };
}
}
static class SettlementItemTags {
    // TAGS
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
    static readonly List<MOD_Dynamic_Item> tagged = new List<MOD_Dynamic_Item>();
    static void Collected(string name, MOD_Dynamic_Item[] team, params int[] expected) {
        var seen = new HashSet<int>();
        var clear = team.Where(i=>!i.IsLockedOnNpc && i.Config.ItemAttrValue.Contains(EItemAttr.Mythical)
            && SettlementItemTags.TryCollect(seen,i.Config)).Select(i=>i.Id).ToList();
        var shown = Visible(clear,team.ToList(),out int hidden);
        if (!clear.SequenceEqual(expected) || !shown.SequenceEqual(expected) || hidden!=0 ||
            seen.Count!=expected.Length) throw new Exception(name + " 结算、积分或解锁清单异常");
        passed++;
    }
    public static void FromTable(int id, int myth, string[] tags) {
        var gift=Item(id);
        gift.Config.MythicalId=myth;
        gift.Config.TagList=tags.ToList();
        tagged.Add(gift);
        if(!SettlementItemTags.Excluded(gift.Config)) throw new Exception(id+" 缺少结算标签");
        var real=Item(myth==26 ? 10680 : 12000);
        real.Config.MythicalId=myth;
        real.Config.TagList=new List<string>{"其他标签","Bus.NoMythicalSettlementExtra"};
        Collected(id+" 单件",new[]{gift});
        Collected(id+" 先得赠品",new[]{gift,real},real.Id);
        Collected(id+" 后得赠品",new[]{real,gift},real.Id);
        Collected(id+" 原版去重",new[]{gift,real,real,gift},real.Id);
        Collected(id+" 与其他战利品",new[]{Item(301),gift,real,Item(401)},301,real.Id,401);
        var projection=Item(real.Id,true);
        projection.Config.MythicalId=myth;
        var old=new List<int>{projection.Id};
        if(Visible(old,new List<MOD_Dynamic_Item>{projection,gift},out var count).Count!=0 || count!=1)
            throw new Exception(id+" 赠品不应顶替同神话投影");
        if (Visible(new List<int>{id},new List<MOD_Dynamic_Item>{gift},out count).Count!=0 || count!=0)
            throw new Exception(id+" 历史展示不应给赠品补分");
        if(!gift.Config.TagList.SequenceEqual(tags) || gift.Id!=id || gift.Config.MythicalId!=myth)
            throw new Exception(id+" 装备引用被修改");
        passed+=3;
    }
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
        Collected("六件装备同时带入",tagged.ToArray());
        var official=Item(10680);
        official.Config.MythicalId=26;
        var zero=Item(12000);
        zero.Config.MythicalId=0;
        Collected("六件和同编号普通掉落",tagged.Concat(new[]{official,zero}).ToArray(),10680,12000);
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
        Console.WriteLine("PASS 结算神话物品 " + passed + " 组，含六件装备、同编号实物及投影计分");
    }
}
'@
Add-Type -TypeDefinition $fixture.Replace('// TAGS',$src.Substring($tagStart,$tagEnd-$tagStart)).Replace('// VISIBLE',$src.Substring($start,$end-$start))
foreach($id in 880001..880006){
    $path="$Visualizer/Project_Depersonal/Assets/Resources/Config/Game/Item/$id.txt"
    $item=(Get-Content -LiteralPath $path -Encoding UTF8 -Raw | ConvertFrom-Json).Data.value
    $myth=if($id -in 880001,880006){26}else{0}
    if($item.ItemId -ne $id -or $item.MythicalId -ne $myth -or 3 -notin $item.ItemAttrValue -or
       @($item.TagList|Where-Object {$_ -ceq 'Bus.NoMythicalSettlement'}).Count -ne 1){throw "装备标记或原属性错误 $id"}
    [SettlementChecks]::FromTable($id,$myth,[string[]]$item.TagList)
}
[SettlementChecks]::Run()
