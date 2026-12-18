#requires -Version 7.2
# 只读检查上传根目录或已安装的条目，允许游戏在运行时重建 manifest.MPT。
param([Parameter(Mandatory)][string]$Items,[switch]$Staging,[switch]$PublishedOnly)
$ErrorActionPreference='Stop'
$index=[ordered]@{
    '3854908953'='BusCombat'
    '3813306323'='DuoActionSlot'
    '3801731500'='AttackTargetVisualizer'
    '3801085814'='XinEditor'
    '3810876729'='CustomBattleBg'
    '3845388588'='ValennaBattle'
    '3856165907'='RienPartner'
}
if($Staging -and !$PublishedOnly){$index['0']='TableCompanions'}
if($PublishedOnly -and $Staging){
    $actual=@(Get-ChildItem -LiteralPath $Items -Force|ForEach-Object Name)
    if(Compare-Object @($index.Keys) $actual){throw '发布目录与七个现有条目不一致'}
}
function Confirm-WorkshopFile([string]$path){
    if(!(Test-Path -LiteralPath $path -PathType Leaf)){throw "文件缺失 $path"}
}
foreach($item in $index.Keys){
    $folder=Join-Path $Items $item
    $id=$index[$item]
    $entry=if($id -eq 'BusCombat'){'BusCombat.Loader'}else{"BusEnable.$id"}
    $meta=Get-Content -LiteralPath "$folder/mod.json" -Encoding UTF8 -Raw|ConvertFrom-Json
    if($meta.id -cne "cupofchino.$id" -or $meta.entryType -cne 'BusNativeEntry' -or $meta.enabled -ne $true -or $meta.entryAssembly -cne "Bus/$entry.dll"){throw "官方清单异常 $item"}
    $dlls=@(Get-ChildItem -LiteralPath "$folder" -File -Recurse -Filter '*.dll')
    if($dlls.Count -ne 1 -or $dlls[0].Name -cne "$entry.dll" -or [Reflection.AssemblyName]::GetAssemblyName($dlls[0].FullName).Name -cne $entry){throw "入口异常 $item"}
    if((Get-Content -LiteralPath "$folder/Uploader" -Encoding utf8 -Raw |ConvertFrom-Json -AsHashtable).Uploader.value.FileId -ne [long]$item){throw "条目 ID 不匹配 $item"}
    if(!(Test-Path -LiteralPath "$folder/Project_Depersonal/Assets/Resources/Config/Game")){throw "未找到 $item 数据工程"}
    foreach($leaf in "$id.assets","$id.dll.bytes"){Confirm-WorkshopFile "$folder/Bus/$leaf"}
    if([Reflection.AssemblyName]::GetAssemblyName((Get-Item -LiteralPath "$folder/Bus/$id.dll.bytes").FullName).Name -cne $id){throw "$id 程序集与条目不符"}
    $root=(Get-Item -LiteralPath $folder).FullName
    $files=[IO.Directory]::GetFiles($root,'*','AllDirectories')
    foreach($file in $files){
        $key=$file.Substring($root.Length+1)
        if($key -match '(^|[\\/])(plugins|DepMods|temp|BepInEx|\.git)([\\/]|$)|\.rienpath$|\.bak$|\.rsp$|\.bank$|^工坊简介.*\.txt$|^(GameAssembly|winhttp)\.dll$|(^|[\\/])(BusQA|BootQA|Project\.Scripts\.Runtime|Project\.Data\.Runtime)\.' -or ($Staging -and $key -match 'manifest\.MPT$')){throw "不应打入工坊 $file"}
    }
    Write-Output "$item $id $($files.Length)"
}
$framework="$Items/3854908953/Bus"
foreach($leaf in 'applied.tsv','bind.tsv','transforms.tsv','transformed.tsv','rules.bytes','BusCombat.GameEvents.dll.bytes'){Confirm-WorkshopFile "$framework/$leaf"}
$bind=Get-Content -LiteralPath "$framework/bind.tsv"
if(@($bind|Where-Object {$_.Split([char]9)[1] -eq 'RoleData' -and $_.Split([char]9)[2] -eq 'AddItem'}).Count -ne 2){throw '里恩转交所需的两个 AddItem 重载未同时接入'}
foreach($key in '3810876729/resource/status/tremor.ogg','3856165907/resource/屋顶/战斗文本.json','3856165907/resource/屋顶/战前/S950B.json','3845388588/resource/battle-scene/prologue/S942B.json'){
    Confirm-WorkshopFile "$Items/$key"
}
foreach($id in 885401..885405){
    Confirm-WorkshopFile "$Items/3845388588/resource/vfx/$id.vfx.json"
    Confirm-WorkshopFile "$Items/3845388588/resource/skill-audio/$id.json"
}
if(@(Get-ChildItem "$Items/3845388588/resource/battle-scene/prologue" -File -Filter '*.ogg').Count -ne 92){throw '战前录音不全'}
& "$PSScriptRoot/Sync-StoryResources.ps1" -Item "$Items/3845388588" -CheckOnly
Write-Output "工坊结构通过，共 $($index.Count) 项，$($bind.Count) 个单机方法。仍需独立验证游戏日志。"
