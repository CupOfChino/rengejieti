#Requires -Version 7.2
# 在独立 pwsh 进程运行。内存编译实际接管代码和模拟宿主，只读取本机游戏的元数据和表。
param(
    [string]$Game = 'E:\SteamLibrary\steamapps\common\Depersonalization',
    [string]$Code,
    [string]$Tools = [IO.Path]::GetFullPath("$PSScriptRoot\..\..\..\..\tools-external")
)
$ErrorActionPreference = 'Stop'
$mod = [IO.Path]::GetFullPath("$PSScriptRoot\..\..")
$streaming = "$Game\Depersonalization-Release_Data\StreamingAssets"
if (!$Code) {
    $Code = "$streaming\HotfixBaseline\pc"
    $hotfix = "$env:USERPROFILE\AppData\LocalLow\MeowNature\Depersonalization-Release\HotfixUpdate"
    if (Test-Path -LiteralPath "$hotfix\hotfix_state.json" -PathType Leaf) {
        $state = Get-Content -LiteralPath "$hotfix\hotfix_state.json" -Encoding utf8 -Raw | ConvertFrom-Json
        if ($state.launcherContract -ne 2 -or $state.platform -cne 'pc' -or $state.branch -cne 'release' -or
            $state.codeAssetBuildId -notmatch '^\d+$') { throw '热更状态无法识别' }
        if ([long]$state.codeAssetBuildId -gt 0) { $Code = "$hotfix\code\pc" }
    }
}

function Test-SpellSignatures([string[]]$Keys) {
    $cecil = Get-ChildItem -LiteralPath "$Tools\ilspycmd" -Filter Mono.Cecil.dll -Recurse -File | Select-Object -First 1
    if (!$cecil) { throw '缺少 tools-external/ilspycmd 中的 Mono.Cecil.dll' }
    Add-Type -LiteralPath $cecil.FullName
    $module = [Mono.Cecil.ModuleDefinition]::ReadModule("$Code\Project.Scripts.Runtime.dll.bytes")
    try {
        $method = $module.GetType('ProjectX.Modding.__ModHookKeys').Methods |
            Where-Object Name -eq 'GetGzipBase64Payload'
        $payload = ($method.Body.Instructions | Where-Object { $_.OpCode.Name -eq 'ldstr' }).Operand -join ''
        $bytes = [IO.MemoryStream]::new([Convert]::FromBase64String($payload))
        $gzip = [IO.Compression.GZipStream]::new($bytes, [IO.Compression.CompressionMode]::Decompress)
        $reader = [IO.StreamReader]::new($gzip)
        try { $index = $reader.ReadToEnd() -split '\r?\n' } finally { $reader.Dispose() }
        foreach ($key in $Keys) {
            if ($index -cnotcontains $key) { throw "游戏入口不存在 $key" }
        }
    } finally { $module.Dispose() }
}

function Read-SpellTable([string]$Path) {
    # 安装目录里的两份说明使用了带反斜线的弯引号。只在内存中去除非法 JSON 转义。
    $raw = Get-Content -LiteralPath $Path -Raw -Encoding utf8
    ($raw.Replace('\“','“').Replace('\”','”') | ConvertFrom-Json -AsHashtable).Data.value
}

function Test-SpellRelease($Node, [int]$Id) {
    if ($Node -is [array]) {
        foreach ($child in $Node) { Test-SpellRelease $child $Id }
        return
    }
    if ($Node -isnot [Collections.IDictionary]) { return }
    if ($Node.EffectShows) {
        $slots = @($Node.EffectShows | Where-Object { $_.__type -like 'MOD.PlayHitData,*' })
        foreach ($row in $Node.EffectShows) {
            if ($row.__type -notlike 'MOD.PlayRoleEffectData,*') { continue }
            $key = $row.FxPathReference.Key
            if (!$key) { $key = $row.FxPath.Split('/')[-1] }
            if ($Id -eq 25 -and $key -eq 'FX_Role_Obliviate') { continue }
            $phase = 0
            $seconds = $peak = [single]0
            $spell = [BetterSpellVfx.Entry]::Release($key, [ref]$phase, [ref]$seconds, [ref]$peak)
            if ($spell -ne $Id) { throw "法术 $Id 后续节点未覆盖 $key" }
            $stats.Clips++
            [void]$separate.Add($Id)
            if ($slots.Count -gt 0 -and $Id -ne 12) {
                if ([math]::Abs($slots[0].DelayTime - $peak) -gt .001) { throw "法术 $Id 伤害与主峰错位" }
                $stats.Hits++
            }
        }
    }
    foreach ($k in $Node.Keys) { Test-SpellRelease $Node[$k] $Id }
}

$old = $env:TEMP, $env:TMP, $env:DOTNET_PROCESSOR_COUNT
try {
    $env:TEMP = $env:TMP = [IO.Directory]::CreateDirectory("$mod\temp").FullName
    $env:DOTNET_PROCESSOR_COUNT = '1'
    Add-Type -LiteralPath @("$mod\src\Entry.cs", "$mod\src\HookTiming.cs", "$mod\src\StatusTracker.cs",
        "$PSScriptRoot\HookHost.cs")
    $probe = [BetterSpellVfx.Entry]::new()
    $checks = $probe.Probe()
    $keys = [ProjectX.Modding.ModHooks]::Keys.ToArray()
    if (!$probe.Unload()) { throw '入口未正确卸载' }
    Test-SpellSignatures $keys
    $stats = @{ Spells = 0; Clips = 0; Hits = 0 }
    $separate = [Collections.Generic.HashSet[int]]::new()
    foreach ($file in Get-ChildItem -LiteralPath "$streaming\Game\Magic" -File -Filter '*.txt') {
        $config = Read-SpellTable $file.FullName
        $id = $config.Id
        if (![BetterSpellVfx.Entry]::Known($id)) { throw "漏掉原版法术 $id" }
        $duration = $peak = [single]0
        $phase = [BetterSpellVfx.Entry]::Opening($id, [ref]$duration, [ref]$peak)
        $expected = if ($config.EffectShow.EffectShows.Count) { $config.EffectShow.Duration } else { 1.5 }
        if ([math]::Abs($duration - $expected) -gt .001) { throw "法术 $id 起手时长 $duration 与原表 $expected 不符" }
        $stats.Spells++
        Test-SpellRelease $config.CustomDamage $id
        Test-SpellRelease $config.MagicEffectList $id
        if (($phase -eq 1) -ne $separate.Contains($id)) { throw "法术 $id 的分段状态与原表不符" }
    }
    Test-SpellRelease (Read-SpellTable "$streaming\Game\Buff\120.txt") 12
    if ($stats.Spells -ne 32 -or $stats.Clips -ne 24 -or $stats.Hits -ne 7) { throw '原版法术数量或分支已变化，请重新核对' }
    "通过 $checks 项模拟断言、$($keys.Count) 个生效程序集入口、$($stats.Spells) 项法术时长、$($stats.Clips) 处后续节点、$($stats.Hits) 处伤害主峰"
} finally {
    $env:TEMP, $env:TMP, $env:DOTNET_PROCESSOR_COUNT = $old
}
