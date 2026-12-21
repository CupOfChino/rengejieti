#Requires -Version 7.2
# 单独用 pwsh 运行。载入接口检查 DLL 和当前游戏类型，只使用临时配置和内存里的模拟角色。
param(
    [string]$Game='E:/SteamLibrary/steamapps/common/Depersonalization',
    [string]$Core='E:/SteamLibrary/steamapps/workshop/content/1477070/2925170762/BepInEx/core'
)
$ErrorActionPreference='Stop'
$mod=Split-Path $PSScriptRoot -Parent
$mods=Split-Path $mod -Parent
$repo=Split-Path $mods -Parent
$check='temp/可直接删除/正式版接口检查'
$folder="$mod/$check"
$code=& "$mods/巴士战斗框架/IL2CPP/Resolve-GameCode.ps1" -Game $Game
$proof=Get-Content "$folder/编译依据.json" -Raw|ConvertFrom-Json -AsHashtable
$dll="$folder/AttackTargetVisualizer.dll"
if($proof.Binary -ne (Get-FileHash $dll).Hash -or $proof.Game -ne (Get-FileHash "$code/Project.Scripts.Runtime.dll.bytes").Hash){throw '请先按当前游戏版本试编可视化攻击目标'}
foreach($source in Get-ChildItem -LiteralPath "$mod/src" -Filter '*.cs'){
    $rel=[IO.Path]::GetRelativePath($repo,$source.FullName)
    if($proof.Source[$rel] -ne (Get-FileHash -LiteralPath $source.FullName).Hash){throw "请重新试编 $rel"}
}
$env:TEMP=$env:TMP="$mod/temp"
Add-Type -TypeDefinition @'
using System;
using System.IO;
using System.Reflection;
using System.Runtime.Loader;
using System.Runtime.CompilerServices;
public static class AccessTestLoader {
    public static Assembly Load(string path) {
        using (var file=File.OpenRead(path)) return AssemblyLoadContext.Default.LoadFromStream(file);
    }
    public static void Setup(params string[] roots) {
        AssemblyLoadContext.Default.Resolving+=(ctx,n)=>{
            if (n.Name.StartsWith("System.") || n.Name.EndsWith(".resources")) return null;
            foreach (var root in roots) {
                string path=Path.Combine(root,n.Name+".dll");
                if(File.Exists(path+".bytes"))return Load(path+".bytes");
                if(File.Exists(path))return Load(path);
            }
            return null;
        };
    }
    public static object Blank(Type t)=>RuntimeHelpers.GetUninitializedObject(t);
}
'@
[AccessTestLoader]::Setup($code,"$Game/Depersonalization-Release_Data/StreamingAssets/HotfixBaseline/pc/aot_meta",
    "$repo/tools-external/Depersonalization/Managed","$repo/tools-external/Depersonalization/UnityApi",$Core,"$mods/巴士战斗框架/$check")
$runtime=[AccessTestLoader]::Load("$code/Project.Scripts.Runtime.dll.bytes")
$plugin=[AccessTestLoader]::Load($dll)
$gate=$plugin.GetType('AttackTargetVisualizer.SecretTraitAccess',$true)
$flags=[Reflection.BindingFlags]'Public,NonPublic,Static'
function New-Data([string]$name){[AccessTestLoader]::Blank($runtime.GetType($name,$true))}
function New-Field($obj,[string]$field){$obj.$field=[Activator]::CreateInstance($obj.GetType().GetField($field).FieldType)}
function Assert-Access($check,[string]$message){if(!$check){throw $message}}
function Invoke-Access([string]$name,[object[]]$values){
    for($i=0;$i -lt $values.Length;$i++){$values[$i]=$values[$i].PSObject.BaseObject}
    $gate.GetMethod($name,$flags).Invoke($null,$values)
}
function New-TestCard([string]$key,[int[]]$ids,[bool]$partner=$false){
    $card=New-Data $(if($partner){'PartnerLibraryData'}else{'RoleLibraryData'})
    $card.BaseData=New-Data $(if($partner){'PartnerRoleData'}else{'HeroRoleData'})
    $card.Key=$key
    $card.BaseData.Custom_Name='茉莉'
    New-Field $card.BaseData Traits
    foreach($id in $ids){
        $trait=New-Data MOD_Dynamic_Trait
        $trait.Id=$id
        $trait.IsInitGet=$id%2 -eq 1
        $trait.CurrentState=if($trait.IsInitGet){1}else{2}
        $card.BaseData.Traits.Add($trait)
    }
    return $card
}
function New-TestHall {
    $hall=New-Data HallWorld
    $data=New-Data GameHallData
    $data.HallLibrary=New-Data HallLibraryData
    $data.PartnerData=New-Data HallPartnerData
    New-Field $data.HallLibrary LibraryRoles
    New-Field $data.PartnerData LibraryPartners
    $hall.GetType().GetProperty('HallData').SetValue($hall,$data)
    $hall.GetType().BaseType.GetField('_instance',$flags).SetValue($null,$hall)
    return $hall
}

$dir=Join-Path $mod ("temp/特质测试-"+[Guid]::NewGuid().ToString('N'))
$config="$dir/AttackTargetVisualizer/TraitAllowlist.cfg"
$mine=[Guid]::NewGuid().ToString('N')
$other=[Guid]::NewGuid().ToString('N')
$privateIds=880021,880022,880023,880030
try {
    [void][IO.Directory]::CreateDirectory((Split-Path $config))
    [IO.File]::WriteAllText($config,"# allow`n$mine`n$mine`n")
    Invoke-Access Load @($dir)
    $hall=New-TestHall
    $lib=$hall.HallData.HallLibrary.LibraryRoles
    $party=$hall.HallData.PartnerData.LibraryPartners
    $yes=New-TestCard $mine.ToUpperInvariant() $privateIds
    $no=New-TestCard $other ($privateIds+@(880021,66,880020))
    $partner=New-TestCard $mine ($privateIds+@(66)) $true
    $lib.Add($yes);$lib.Add($no);$party.Add($partner)
    Assert-Access (Invoke-Access Permitted @($yes.BaseData)) '空内层编号未能找到外层卡'
    Assert-Access (!(Invoke-Access Permitted @($no.BaseData))) '按姓名错误放行'
    Assert-Access (!(Invoke-Access Permitted @($partner.BaseData))) '伙伴被放行'
    $copy=New-TestCard $other $privateIds
    $copy.BaseData.RoleLibraryKey=$mine
    Assert-Access (Invoke-Access Permitted @($copy.BaseData)) '副本按编号放行失败'
    $copy.BaseData.RoleLibraryKey=$other
    $view=$plugin.GetType('AttackTargetVisualizer.HideDefaultSecretTraits').GetMethod('VisibleTraits',$flags)
    Assert-Access ($view.Invoke($null,@($no.BaseData)).Count -eq 2 -and $no.BaseData.Traits.Count -eq 7) '显示过滤有误或改写了原卡'
    Assert-Access ($view.Invoke($null,@($yes.BaseData)).Count -eq 4) '名单内被隐藏'
    $no.InterludeGrowth=New-Data RoleGrowthData
    New-Field $no.InterludeGrowth AcquiredTraits
    New-Field $no TraitStates
    $no.BaseData.TraitSwitch=New-Data TraitSwitchRecord
    New-Field $no.BaseData.TraitSwitch Switchs
    foreach($id in 880030,66){
        $no.TraitStates[$id]=1
        $no.InterludeGrowth.AcquiredTraits.Add($id)
        $switch=New-Data 'TraitSwitchRecord+SwitchRecordData'
        $switch.Id=$id
        $no.BaseData.TraitSwitch.Switchs.Add($switch)
    }
    $refresh=$gate.GetNestedType('RefreshLibrary','NonPublic').GetMethod('Prefix',$flags)
    $refresh.Invoke($null,@($hall))
    $refresh.Invoke($null,@($hall))
    Assert-Access ($yes.BaseData.Traits.Count -eq 4 -and ($no.BaseData.Traits.Id -join ',') -eq '66,880020') '白名单或去重清理失败'
    Assert-Access ($partner.BaseData.Traits.Count -eq 1 -and $partner.BaseData.Traits[0].Id -eq 66) '伙伴清理有误'
    Assert-Access ($no.TraitStates.Count -eq 1 -and $no.TraitStates.ContainsKey(66) -and
        ($no.InterludeGrowth.AcquiredTraits -join ',') -eq '66' -and ($no.BaseData.TraitSwitch.Switchs.Id -join ',') -eq '66') '残留成长或切换记录'
    $post=$gate.GetNestedType('RebuildRole','NonPublic').GetMethod('Postfix',$flags)
    $post.Invoke($null,@($no,$copy.BaseData))
    Assert-Access ($copy.BaseData.Traits.Count -eq 0) '重建副本仍保留特质'
    foreach($patch in 'Add','Create'){
        $pre=$gate.GetNestedType($patch,'NonPublic').GetMethod('Prefix',$flags)
        foreach($id in $privateIds+@(66)){
            foreach($role in $yes.BaseData,$no.BaseData,$partner.BaseData){
                $shouldPass=($id -eq 66 -or $role -eq $yes.BaseData)
                $params=[object[]]@($role,$id,$null)
                $pass=$pre.Invoke($null,$params)
                Assert-Access ($pass -eq $shouldPass -and ($pass -or $params[2].IsCompletedSuccessfully)) "入口 $patch/$id"
            }
        }
    }
    [IO.File]::WriteAllText($config,"$mine`ninvalid")
    Invoke-Access Load @($dir)
    $refresh.Invoke($null,@($hall))
    Assert-Access ($yes.BaseData.Traits.Count -eq 4 -and !(Invoke-Access Permitted @($yes.BaseData))) '损坏白名单应暂停清理且禁止新增'
    [IO.File]::Delete($config)
    Invoke-Access Load @($dir)
    $refresh.Invoke($null,@($hall))
    Assert-Access ($yes.BaseData.Traits.Count -eq 0) '未配置白名单应默认禁止'
    '通过。真实游戏类型与接口检查 DLL，白名单、同名隔离、伙伴、重复清理、成长、隐藏及两个新增入口。'
} finally {
    if([IO.File]::Exists($config)){[IO.File]::Delete($config)}
    if([IO.Directory]::Exists((Split-Path $config))){[IO.Directory]::Delete((Split-Path $config))}
    if([IO.Directory]::Exists($dir)){[IO.Directory]::Delete($dir)}
}
