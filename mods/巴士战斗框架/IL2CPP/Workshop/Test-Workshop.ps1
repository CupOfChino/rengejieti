#requires -Version 7.2
# 只读检查上传根目录或已安装的条目，允许游戏在运行时重建 manifest.MPT。
param([Parameter(Mandatory)][string]$Items,[switch]$Staging,[switch]$PublishedOnly,[switch]$WithVergil945,[string]$CecilPath)
$ErrorActionPreference='Stop'
if($WithVergil945 -and (!$Staging -or $PublishedOnly)){throw '维吉尔仅限本地开发候选'}
$index=[ordered]@{
    '3854908953'='BusCombat'
    '3813306323'='DuoActionSlot'
    '3801731500'='AttackTargetVisualizer'
    '3801085814'='XinEditor'
    '3810876729'='CustomBattleBg'
    '3845388588'='ValennaBattle'
    '3856165907'='RienPartner'
}
if($WithVergil945){$index['ttrpg.vergil945']='Vergil945'}
elseif($Staging -and !$PublishedOnly){$index['0']='TableCompanions'}
if(($PublishedOnly -or $WithVergil945) -and $Staging){
    $actual=@(Get-ChildItem -LiteralPath $Items -Force|ForEach-Object Name)
    if(Compare-Object @($index.Keys) $actual){throw '候选目录与选定的模块集合不一致'}
}
function Confirm-WorkshopFile([string]$path){
    if(!(Test-Path -LiteralPath $path -PathType Leaf)){throw "文件缺失 $path"}
}
foreach($item in $index.Keys){
    $folder=Join-Path $Items $item
    $id=$index[$item]
    $entry=if($id -eq 'BusCombat'){'BusCombat.Loader'}else{"BusEnable.$id"}
    $meta=Get-Content -LiteralPath "$folder/mod.json" -Encoding UTF8 -Raw|ConvertFrom-Json
    $modId=if($id -eq 'Vergil945'){$item}else{"cupofchino.$id"}
    if($meta.id -cne $modId -or $meta.entryType -cne 'BusNativeEntry' -or $meta.enabled -ne $true -or $meta.entryAssembly -cne "Bus/$entry.dll"){throw "官方清单异常 $item"}
    $dlls=@(Get-ChildItem -LiteralPath "$folder" -File -Recurse -Filter '*.dll')
    if($dlls.Count -ne 1 -or $dlls[0].Name -cne "$entry.dll" -or [Reflection.AssemblyName]::GetAssemblyName($dlls[0].FullName).Name -cne $entry){throw "入口异常 $item"}
    if($id -eq 'Vergil945'){
        if(Test-Path -LiteralPath "$folder/Uploader"){throw '维吉尔开发模组不得带 Uploader'}
        Confirm-WorkshopFile "$folder/Bus/ShinNative.bytes"
        if((Get-FileHash -LiteralPath "$folder/Bus/ShinNative.bytes").Hash -ne
           (Get-FileHash -LiteralPath "$Items/3801085814/Bus/ShinNative.bytes").Hash){throw '维吉尔与自定义心的双层心光数据不一致'}
    }elseif((Get-Content -LiteralPath "$folder/Uploader" -Encoding utf8 -Raw |ConvertFrom-Json -AsHashtable).Uploader.value.FileId -ne [long]$item){throw "条目 ID 不匹配 $item"}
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
if($Staging){
    $xin="$Items/3801085814"
    & "$PSScriptRoot/../../../自定义心/tools/test_preview.ps1" -Items $Items -CecilPath $CecilPath
    $shin="$xin/Bus/ShinNative.bytes"
    Confirm-WorkshopFile $shin
    if((Get-FileHash -LiteralPath $shin).Hash -ne '108388C70DDEB7C30C4485D2ED69E6A1AB832615BB24F905DA5A31C1AC6552D8'){throw '自定义心双层数据与验证过的采集不符'}
    $resources="$xin/Project_Depersonal/Assets/Resources"
    $fx=(Get-Content -LiteralPath "$resources/Config/Game/ExtraAnim/xin_glow.txt" -Raw -Encoding UTF8|ConvertFrom-Json).Data.value
    $anim=$fx.AnimationList[0]
    $map=Get-Content -LiteralPath "$resources/Config/InternalConfigure.txt" -Raw -Encoding UTF8
    if($fx.EffectName -ne 'xin_glow' -or $anim.AnimName -ne 'idle' -or !$anim.IsLoop -or $anim.ExtraAnims.Count -ne 1 -or
        $anim.ExtraAnims[0].AnimSprite.Key -ne 'xin_mount' -or $map -notmatch '"xin_mount"' -or $map -match 'xin_(glow|shine)_\d'){
        throw '心光状态挂点或资源登记异常'
    }
    Confirm-WorkshopFile "$resources/Texture/ExtraAnim/xin_mount.png"
    if(Get-ChildItem -LiteralPath $xin -Recurse -File | Where-Object Name -Match '^xin_(glow|shine)_\d+\.png$'){throw '自定义心仍夹带旧序列帧'}
}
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
