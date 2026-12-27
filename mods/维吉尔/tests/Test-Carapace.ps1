#Requires -Version 7.2
# 单进程离线测试，直接载入业务的虫甲计算和选人函数。
$ErrorActionPreference='Stop'
$base=Split-Path $PSScriptRoot
$shell=Get-Content -Raw -LiteralPath "$base/src/EmperorShell.cs"
$code=Get-Content -Raw -LiteralPath "$base/src/AreaTargets.cs"
$start=$code.IndexOf('internal static List<T> SelectArea')
$end=$code.IndexOf('[HarmonyPatch(typeof(UIBattlePanel)', $start)
if($start -lt 0 -or $end -le $start){throw '选人函数未找到'}
$cases=@'
namespace Vergil945 {
    public static class CarapaceCases {
        // SELECT
        static void Check(bool ok,string msg){if(!ok)throw new Exception(msg);}
        public static void Run(){
            var c=new EmperorShell();
            c.Begin(1);
            int Add(int id,int n,bool own=false,bool negative=true)=>c.Filter(id,n,negative,own);
            Check(c.Pests==50&&c.Cloak==2000,"首回合");
            Check(Add(886153,1)==1&&Add(97264009,3)==3&&Add(97264022,8,true)==8&&
                Add(97264013,10,true)==10&&Add(97264015,1,false,false)==1&&c.Pests==50,"指令、减威、自身机制和非负面");
            Check(Add(97264022,8)==0&&Add(97264008,4)==0&&Add(97264029,2)==0&&
                Add(103,5)==0&&Add(104,5)==0&&Add(97264023,4)==0&&Add(987654,20)==0&&c.Pests==2,"未知负面与常见负面");
            Check(c.Pay(300)==0&&c.Cloak==1700,"回合内减虫不减盾");
            Check(Add(887432,5)==3&&c.Pests==0&&c.Cloak==1700,"两层抵五层");
            c.Begin(1);
            Check(c.Pests==0&&c.Cloak==1700&&Add(887432,3)==3,"同回合重复入口不重发，穿透余量不再扣");
            Check(c.Pay(1800)==100&&c.Cloak==0,"护盾溢出");
            c.End();c.Begin(2);
            Check(c.Exposed&&c.Pests==0&&c.Cloak==0&&Add(104,5)==5,"破甲窗口");
            c.End();c.Begin(3);
            Check(!c.Exposed&&c.Pests==44&&c.Cloak==1760,"恢复虫甲");
            c.End();c.Begin(4);
            Check(c.Pests==41&&c.Cloak==1640,"正常到期不触发破甲");
            c.Begin(9);
            Check(c.Pests==30&&c.Cloak==1200&&Add(97264020,30)==0,"自然衰减上限与刚好耗尽");
            c.Begin(10);
            Check(c.Exposed&&c.Pests==0,"刚好耗尽也触发");
            var p=new[]{6,2,4,4};
            var pool=new[]{0,0,1,2,3,1};
            Check(SelectArea(pool,0,3,i=>p[i],n=>0).SequenceEqual(new[]{0,1,2}),"去重与慢速优先");
            Check(SelectArea(pool,0,3,i=>p[i],n=>n-1).SequenceEqual(new[]{0,1,3}),"同速抽选");
            Check(SelectArea(new[]{0},0,4,i=>p[i],n=>0).SequenceEqual(new[]{0}),"容量不足不重复攻击");
            Console.WriteLine("虫甲、指令与减威豁免、破甲窗口、披风和主副目标选取通过");
        }
    }
}
'@
$source="using System.Collections.Generic;`nusing System.Linq;`n"+$shell+"`n"+$cases.Replace('// SELECT',$code.Substring($start,$end-$start))
Add-Type -TypeDefinition $source
[Vergil945.CarapaceCases]::Run()
$words=Get-Content -Raw -LiteralPath "$base/resource/skills/words.json" | ConvertFrom-Json -AsHashtable
foreach($id in 887434,887435){
    $data=(Get-Content -Raw -LiteralPath "$base/Project_Depersonal/Assets/Resources/Config/Game/Buff/$id.txt"|ConvertFrom-Json).Data.value
    $cap=if($id -eq 887434){50}else{2000}
    if($data.Id -ne $id -or $data.MaxLayer -ne $cap -or $data.BuffEffectType -ne 1){throw "状态表异常 $id"}
    foreach($prop in 'Name','Des'){
        $text=$words[$data.$prop.TarKey]
        if($text[0] -ne $data.$prop.InputText -or !$text[1]){throw "状态翻译不一致 $id"}
    }
}
