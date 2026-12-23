#Requires -Version 7.2
param([string]$Game,[string]$Code,[string]$Package)
$ErrorActionPreference='Stop'
$repo=[IO.Path]::GetFullPath("$PSScriptRoot/../../..")
$env:TMP=$env:TEMP=[IO.Directory]::CreateDirectory("$PSScriptRoot/../temp").FullName
$manifest=Get-Content -LiteralPath "$Package/mod.json" -Raw|ConvertFrom-Json
if ($manifest.id -cne 'cupofchino.BusCoop' -or $manifest.entryAssembly -cne 'BusCoop.dll' -or
    $manifest.clientOnly -ne $false -or !$manifest.enabled -or @(Get-ChildItem -LiteralPath $Package -Force).Count -ne 2) {
    throw '联机补丁内容或入口声明错误'
}
Add-Type -TypeDefinition @'
using System;
using System.IO;
using System.Reflection;
using System.Runtime.Loader;
using System.Collections.Generic;
public class CoopTestProxy : DispatchProxy {
    public static List<string> Calls = new List<string>();
    protected override object Invoke(MethodInfo m, object[] args) {
        Calls.Add(m.Name);
        return m.ReturnType == typeof(void) ? null : Activator.CreateInstance(m.ReturnType);
    }
    public static Assembly Load(string file) {
        using(var f=File.OpenRead(file))return AssemblyLoadContext.Default.LoadFromStream(f);
    }
    public static void Setup(string[] dirs) {
        AssemblyLoadContext.Default.Resolving+=(ctx,name)=>{
            if(name.Name.StartsWith("System.") || name.Name.EndsWith(".resources"))return null;
            foreach(string root in dirs) {
                string p=Path.Combine(root,name.Name+".dll");
                if(File.Exists(p+".bytes"))return Load(p+".bytes");
                if(File.Exists(p))return Load(p);
            }
            return null;
        };
    }
}
'@
[CoopTestProxy]::Setup(@($Code,"$repo/tools-external/Depersonalization/Managed",
    "$repo/tools-external/Depersonalization/UnityApi","$Game/Depersonalization-Release_Data/StreamingAssets/HotfixBaseline/pc/aot_meta"))
$data=[CoopTestProxy]::Load("$Code/Project.Data.Runtime.dll.bytes")
$runtime=[CoopTestProxy]::Load("$Code/Project.Scripts.Runtime.dll.bytes")
$asm=[CoopTestProxy]::Load("$Package/BusCoop.dll")
if ($asm.GetReferencedAssemblies().Name -match 'BusCombat|BepInEx|Harmony|RienPartner|ValennaBattle') {throw '发现单机运行库依赖'}
$loader=$runtime.GetType('ProjectX.Modding.RuntimeModLoader',$true)
$resolve=$loader.GetMethod('ResolveEntryTypes',[Reflection.BindingFlags]'NonPublic,Public,Static')
$types=$resolve.Invoke($null,@($asm,$manifest.entryType,$manifest.name,"$Package/BusCoop.dll"))
if($types.Length -ne 1 -or $types[0].FullName -cne $manifest.entryType){throw '官方加载器未能解析唯一入口'}
$entry=[Activator]::CreateInstance($types[0])
function New-CoopProxy([string]$id){
 [Reflection.DispatchProxy]::Create($data.GetType("ProjectX.Modding.$id",$true),[CoopTestProxy])
}
$ctxType=$data.GetType('ProjectX.Modding.ModContext',$true)
$ctor=$ctxType.GetConstructors() |Where-Object {$_.GetParameters().Count -eq 10}
$ctx=$ctor.Invoke(@($manifest.id,$manifest.name,$manifest.version,(New-CoopProxy IModLogger),$null,
    (New-CoopProxy IModHost),$null,(New-CoopProxy IModNetworkChannel),$null,$null))
$entry.OnLoad($ctx)
$entry.OnLoad($ctx)
$entry.OnUnload()
$entry.OnUnload()
foreach($name in 'RegisterHandler','AddUpdateListener','RemoveUpdateListener','AddLateUpdateListener','RemoveLateUpdateListener','UnregisterHandler'){
 if(@([CoopTestProxy]::Calls|Where-Object {$_ -ceq $name}).Count -ne 1){throw "入口生命周期错误 $name"}
}
'官方 ResolveEntryTypes、ModContext、重复加载卸载与收发通道登记检查通过'

$hooks=$data.GetType('ProjectX.Modding.ModHooks',$true)
$hooks::TryIndexAssembly($runtime)
$args0=[string[]]@('MOD.EBattleSkillTrigger','BattleSkillEvent.ParamTransmitionData','DiceResultData')
[int]$id=-1;[string]$reason=''
$ok=$hooks::TryResolveHookId('BattleActiveBehaviorData','TriggeOptionEffect',$args0,[ref]$id,[ref]$reason)
if(!$ok){throw "无法解析行动入口 $reason"}
$flags=[Reflection.BindingFlags]'NonPublic,Instance'
$post=$types[0].GetMethod("ActionFinished",$flags).CreateDelegate($data.GetType("ProjectX.Modding.ModPostfixHandler"),$entry)
try{
 if(!$hooks::Register('BattleActiveBehaviorData','TriggeOptionEffect',$null,$post,$args0,'BusCoop.OfflineTest',$null,0)){throw '行动入口绑定失败'}
 '官方行动入口注册通过'
}finally{$hooks::UnregisterOwner('BusCoop.OfflineTest')}

$owner='cupofchino.BusCoop.media'
try{
 $types[0].GetField('cast',$flags).SetValue($entry,[Enum]::ToObject($asm.GetType('BusCoop.Cast'),[byte]31))
 $types[0].GetMethod('RegisterMenu',$flags).Invoke($entry,@())
 if(!$types[0].GetField('menuHooks',$flags).GetValue($entry)){throw '未能登记手牌菜单及按钮回调'}
 foreach($flag in 'multi','server'){$types[0].GetField($flag,$flags).SetValue($entry,$true)}
 $types[0].GetMethod('RegisterSlots',$flags).Invoke($entry,@())
 if(!$types[0].GetField('slotHooks',$flags).GetValue($entry)){throw '多槽客户端或房主入口未能完整登记'}
 '官方多槽选招、取消、准备、执行、角色事件入口与原生委托通过'
 foreach($flag in 'heart','domain'){$types[0].GetField($flag,$flags).SetValue($entry,$true)}
 $types[0].GetMethod('RegisterCombat',$flags).Invoke($entry,@())
 if(!$types[0].GetField('combatHooks',$flags).GetValue($entry)){throw '未能完整登记房主战斗回调'}
 '心、领域、行动、回合、状态增减层、手牌、攻击判定及强制闪避过滤回调均已登记'
}finally{$hooks::UnregisterOwner($owner)}

# 从实际编译的候选读取技能清单。骰面取自对应角色工程，防止联机适配跟丢单机的基础段数。
$statics=[Reflection.BindingFlags]'NonPublic,Static'
$casters=$asm.GetType('BusCoop.Cast',$true)
$cards=$asm.GetType('BusCoop.PartyCards',$true)
$ids=[int[]]@($cards.GetMethod('Skills',$statics).Invoke($null,@([Enum]::ToObject($casters,[byte]31))))
if ($ids.Length -ne 23 -or ($ids|Sort-Object -Unique).Count -ne 23) {throw '角色技能数量不符'}
$valenna=Join-Path $PSScriptRoot '../../boss战 瓦伦希娜'
$source=Get-Content -LiteralPath "$valenna/src/StrikeResolution.cs" -Raw
$group=[regex]::Match($source,'(?s)int\[\]\[\] Dice\s*=\s*\{(.*?)\};')
$sets=[regex]::Matches($group.Groups[1].Value,'new\[\]\s*\{([0-9, ]+)\}')
$master=@(885121,885124,885125,885126,885127,885128,885129)
if ($sets.Count -ne $master.Count) {throw '复核瓦伦希娜的基础伤害骰配置'}
$lucio=(Get-Content -LiteralPath "$valenna/resource/lucio-shows.json" -Raw|ConvertFrom-Json).shows
$dice=$asm.GetType('BusCoop.Combat',$true).GetMethod('Faces',$statics)
foreach($n in $ids){
 if ($n -ge 886121) {continue}
 $actual=$dice.Invoke($null,@([int]$n)) -join ','
 if ($n -lt 885300){
    $at=[array]::IndexOf($master,[int]$n)
    $expected=$sets[$at].Groups[1].Value.Replace(' ','')
 }else{
    $expected=($lucio|Where-Object id -eq $n).dice -join ','
 }
 if ($actual -cne $expected) {throw "技能 $n 的分段骰面不一致"}
}
'候选 23 项角色技能清单、师徒 11 项基础骰面与源码对照通过'

$bf=$runtime.GetType('BuffData',$true)
$table=$runtime.GetType('MOD.BuffTableData',$true)
$stat=[System.Runtime.CompilerServices.RuntimeHelpers]::GetUninitializedObject($bf)
$cfg=[System.Runtime.CompilerServices.RuntimeHelpers]::GetUninitializedObject($table)
$cfg.Id=880901
$cfg.Events=[Activator]::CreateInstance($table.GetField('Events').FieldType)
$field=$bf.GetField('_config',$flags)
$field.SetValue($stat,$cfg)
$stat.Id=880901
$ht=$asm.GetType("BusCoop.Hearts",$true)
$hbind=$ht.GetMethod('Bind',[Reflection.BindingFlags]'Static,NonPublic')
$probe=[int[]]@(32,3,2,25,0,0,0,0,0,40,0,0,0,1,2,2,3,3,3,11,1)
$hbind.Invoke($null,@($stat,$probe,$null,'p'))
$new=$field.GetValue($stat)
if ($cfg.Events.Count -ne 0 -or $new.Arrts.Count -ne 3 -or $new.Events.Count -ne 4 -or
    $new.Arrts[0].RoleExAttr.Value -ne '32' -or !$new.Arrts[0].IsTrackSource -or
    $new.Events[0].Funcs[0].Data.ReductionList.Count -ne 3 -or
    $new.Events[1].Funcs[0].Percent -ne [float](-0.4) -or $new.Events[2].EBuffTrigger.ToString() -ne 'Damage'){
    throw '官方心状态实例构造失败'
}
'官方 BuffData 私有副本与两条附加事件构造通过'

$damageType=$runtime.GetType('CoreHelper+DamagePercentChanges',$true)
$methods=[Reflection.BindingFlags]'Public,NonPublic,Instance'
foreach($factor in @(-0.4,0.4)){
 $state=$damageType.GetConstructors($methods)[0].Invoke(@([long]100,[float]100))
 $damageType.GetMethod('AddPercent',$methods).Invoke($state,@([float]$factor))
 $score=$damageType.GetMethod('Apply',$methods).Invoke($state,[object[]](,$null))
 if($score -ne 100+100*$factor){throw "官方伤害倍率不符 $score"}
 "官方伤害 100，倍率修正 $factor，结果 $score"
}
