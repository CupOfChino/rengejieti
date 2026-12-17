#Requires -Version 7.2
# 仅为隔离探针生成每个业务模组的接口检查模块。不要发布这些 DLL。
param([Parameter(Mandatory)][string]$Overlay,[Parameter(Mandatory)][string]$Check,[Parameter(Mandatory)][string]$OutputDir,
    [string]$BattleApi,[string]$Game='E:/SteamLibrary/steamapps/common/Depersonalization')
$ErrorActionPreference='Stop'
$repo=(Get-Item $PSScriptRoot).Parent.Parent.Parent.FullName
$sdk="$repo/tools-external/dotnet"
$dotnet="$sdk/dotnet.exe"
$compiler="$sdk/sdk/8.0.425/Roslyn/bincore/csc.dll"
$env:DOTNET_PROCESSOR_COUNT=1
$mods=[ordered]@{
 'boss战 瓦伦希娜'='ValennaBattle'
 '里恩'='RienPartner'
 '可视化攻击目标'='AttackTargetVisualizer'
 '多行动槽'='DuoActionSlot'
 '自定义心'='XinEditor'
 '自定义播放战斗背景和BGM'='CustomBattleBg'
 '跑团伙伴'='TableCompanions'
}
$refs=Import-Csv -LiteralPath "$Check/refs.csv"
$targets=[Collections.Generic.Dictionary[string,string]]::new([StringComparer]::Ordinal)
foreach($row in Get-Content -LiteralPath "$Check/targets.tsv"){
    $t=$row.Split([char]9)
    if($t[0] -ne 'BusCombat.dll'){$targets.Add($t[7],$row)}
}
if(Test-Path -LiteralPath $OutputDir){throw '检查模块输出目录必须为新目录'}
[void][IO.Directory]::CreateDirectory($OutputDir)
$libs=@("$sdk/packs/NETStandard.Library.Ref/2.1.0/ref/netstandard2.1/netstandard.dll")
$libs+="$Overlay/BepInEx/plugins/Bus/BusCombat.Contracts.dll"
$lines=@()
foreach($mod in $mods.Keys){
    $id=$mods[$mod]
    $list=@($refs|Where-Object {$_.Mod -eq $mod -and $targets.ContainsKey($_.Signature)}|ForEach-Object {$targets[$_.Signature]}|Sort-Object -Unique -CaseSensitive)
    if(!$list.Count){throw "没有可验证的目标 $mod"}
    $tsv="$OutputDir/$id.tsv"
    [IO.File]::WriteAllLines($tsv,[string[]]$list)
    $dll="$OutputDir/BusModule.$id.dll"
    $argsList=@('-nologo','-nostdlib+','-target:library','-langversion:latest','-deterministic+','-parallel-','-optimize+',"-out:$dll","-resource:$tsv,targets.tsv")
    $argsList+=@($libs|ForEach-Object {"-r:$_"})
    $argsList+="$PSScriptRoot/CheckModule.cs"
    $rsp="$OutputDir/$id.rsp"
    [io.file]::WriteAllLines($rsp,[string[]]($argsList|ForEach-Object {'"'+$_+'"'}))
    & $dotnet $compiler "@$rsp"
    if($LASTEXITCODE){throw "编译失败 $mod"}
    $deps=if($id -eq 'ValennaBattle'){'XinEditor,CustomBattleBg'}else{''}
    $lines+=(@($id,(Get-FileHash -LiteralPath $dll).Hash,$deps) -join [char]9)
    "$id $($list.Count) 项"
}
if($BattleApi){
    $work="$OutputDir/event"
    & "$repo/mods/巴士战斗框架/IL2CPP/Build-GameEvents.ps1" -Game $Game -Work $work -Name 'BusBattle.EventChecks' -Contracts $BattleApi -Source @(
        "$PSScriptRoot/EventChecks.cs","$repo/mods/里恩/src/Rules.cs","$repo/mods/里恩/src/RoofRules.cs"
    )
    $dll="$OutputDir/BusModule.EventChecks.dll"
    & $dotnet $compiler '-nologo' '-nostdlib+' '-target:library' '-deterministic+' '-parallel-' "-out:$dll" "-r:$($libs[0])" "-r:$($libs[1])" `
        "-resource:$work/BusBattle.EventChecks.dll,BusBattle.EventChecks.dll" "-resource:$OutputDir/RienPartner.tsv,targets.tsv" "$PSScriptRoot/CheckModule.cs"
    if($LASTEXITCODE){throw '战斗检测模块编译失败'}
    $lines+=(@('EventChecks',(Get-FileHash -LiteralPath $dll).Hash,'RienPartner') -join [char]9)
}
[IO.File]::WriteAllLines("$OutputDir/modules.tsv",[string[]]$lines)
