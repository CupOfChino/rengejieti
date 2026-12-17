#Requires -Version 7.2
# 只读预检。既不启动游戏，也不生成 observed.tsv 或 probe.txt。
param([Parameter(Mandatory)][string]$Trial,
      [string]$Game='E:\SteamLibrary\steamapps\common\Depersonalization',
      [string]$CacheDir="$env:USERPROFILE\AppData\LocalLow\MeowNature\Depersonalization-Release\CacheData")
$ErrorActionPreference='Stop'
$repo=(Get-Item -LiteralPath $PSScriptRoot).Parent.Parent.Parent.FullName
$runtime=& "$repo/mods/巴士战斗框架/IL2CPP/Resolve-GameCode.ps1" -Game $Game
$root=Join-Path (Get-Item -LiteralPath $Trial).FullName 'BepInEx'
$local="$root/BusLocal"
function Assert-FileHash([string]$File,[string]$Expected){
    if($Expected -notmatch '^[A-F0-9]{64}$' -or (Get-FileHash -LiteralPath $File).Hash -ne $Expected){
        throw "文件已变化 $File"
    }
}
foreach($name in 'GameAssembly.dll','UnityPlayer.dll','baselib.dll','Depersonalization-Release.exe'){
    Assert-FileHash "$Trial/$name" (Get-FileHash -LiteralPath "$Game/$name").Hash
}
$code=Get-Content -LiteralPath "$local/pc/runtime.txt"
if($code.Count -ne 5 -or (Get-Item -LiteralPath "$local/pc/skipped.tsv").Length){throw '本地战斗接口清单不完整'}
$seen=@{}
foreach($line in $code){
    $name,$official,$trialHash=$line.Split(' ')
    if($name -notmatch '^[\w.-]+\.dll\.bytes$' -or $seen.ContainsKey($name)){throw "游戏库清单异常 $name"}
    $seen[$name]=$true
    Assert-FileHash "$runtime/$name" $official
    Assert-FileHash "$local/pc/$name" $trialHash
}
$expected='BusCombat','DuoActionSlot','AttackTargetVisualizer','XinEditor','TableCompanions','CustomBattleBg','ValennaBattle','RienPartner'
$rows=Import-Csv -LiteralPath "$local/gameplay.tsv" -Delimiter ([char]9) -Header Name,Hash,Type,Source
if(Compare-Object $expected $rows.Name -CaseSensitive){throw '八个玩法模块不匹配'}
foreach($row in $rows){
    Assert-FileHash "$local/$($row.Name).dll.bytes" $row.Hash
    if(!(Test-Path -LiteralPath "$local/$($row.Name).assets" -PathType Leaf)){throw "缺少资源包 $($row.Name)"}
}
$checks=Import-Csv -LiteralPath "$root/BusModules/modules.tsv" -Delimiter ([char]9) -Header Name,Hash,Dependencies
if($checks.Name -notcontains 'EventChecks'){throw '缺少隔离战斗检查模块'}
foreach($row in $checks){
    if($row.Name -notmatch '^\w+$'){throw '检查模块名不合法'}
    Assert-FileHash "$root/BusModules/BusModule.$($row.Name).dll" $row.Hash
}
$paths=& "$PSScriptRoot/Test-CachePaths.ps1" -CacheDir $CacheDir -Game $Game
if($paths | Where-Object Hits -gt 0){throw '共享缓存引用临时副本。请保留该目录，先处理大厅缓存。'}
Write-Host "原版程序、5 个热更库、8 个玩法模块、$($checks.Count) 个检查模块和缓存路径核对通过。实机验收另看 probe.txt。"
