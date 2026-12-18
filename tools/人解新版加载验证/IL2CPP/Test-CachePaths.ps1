#Requires -Version 7.2
# 只读检查共享缓存是否引用临时验收副本。退出游戏后运行，不启动游戏或更改缓存。
param(
    [string]$CacheDir = "$env:USERPROFILE\AppData\LocalLow\MeowNature\Depersonalization-Release\CacheData",
    [string]$Game = 'E:\SteamLibrary\steamapps\common\Depersonalization'
)
$ErrorActionPreference = 'Stop'
if (!(Test-Path -LiteralPath $CacheDir -PathType Container)) {throw "未找到缓存目录 $CacheDir"}
$prefix = [IO.Path]::GetFullPath((Join-Path $Game '本地Mod测试\temp\可直接删除')).TrimEnd('\') + '\'
$pattern = [regex]::new([regex]::Escape($prefix) + '(?:[^\\/:*?"<>|\x00-\x1F]+\\)+Depersonalization-Release_Data\\StreamingAssets', 'IgnoreCase')
$names = @('ModuleCacheData.MPT','ResCfgCacheData.MPT','ResLibCacheData.MPT','VoiceRootCache_v2.MPT')
$localization = Join-Path $CacheDir 'LocalizationSource'
if (Test-Path -LiteralPath $localization -PathType Container) {
    $names += @(Get-ChildItem -LiteralPath $localization -File -Filter '*.MPT' | ForEach-Object {
        Join-Path 'LocalizationSource' $_.Name
    })
}
foreach ($name in $names) {
    $path = Join-Path $CacheDir $name
    if (!(Test-Path -LiteralPath $path -PathType Leaf)) {
        [pscustomobject]@{File=$name; Status='待生成'; Hits=0; Root=''}
        continue
    }
    $text = [Text.Encoding]::UTF8.GetString([IO.File]::ReadAllBytes($path)).Replace('/','\')
    $roots = @{}
    foreach ($match in $pattern.Matches($text)) { $roots[$match.Value]++ }
    if (!$roots.Count) {
        [pscustomobject]@{File=$name; Status='无临时路径'; Hits=0; Root=''}
    }
    foreach ($root in $roots.Keys) {
        $status = if ([IO.Directory]::Exists($root)) {'仍引用临时副本'} else {'临时路径已失效'}
        [pscustomobject]@{File=$name; Status=$status; Hits=$roots[$root]; Root=$root}
    }
}

