#Requires -Version 7.2
# 只写本模组的临时目录和本地包，不接入共享构建或部署到游戏。
param(
    [string]$Game = 'E:\SteamLibrary\steamapps\common\Depersonalization',
    [string]$Code,
    [string]$Tools = [IO.Path]::GetFullPath("$PSScriptRoot\..\..\tools-external")
)
$ErrorActionPreference = 'Stop'
$data = Join-Path $Game 'Depersonalization-Release_Data'
$base = Join-Path $data 'StreamingAssets\HotfixBaseline\pc'
$aot = Join-Path $base 'aot_meta'
if (!$Code) {
    $Code = $base
    $hotfix = "$env:USERPROFILE\AppData\LocalLow\MeowNature\Depersonalization-Release\HotfixUpdate"
    $state = Join-Path $hotfix 'hotfix_state.json'
    if (Test-Path -LiteralPath $state -PathType Leaf) {
        $s = Get-Content -LiteralPath $state -Raw -Encoding utf8 | ConvertFrom-Json
        if ($s.launcherContract -ne 2 -or $s.platform -cne 'pc' -or $s.branch -cne 'release' -or
            $s.codeAssetBuildId -notmatch '^\d+$' -or $s.appVersion -notmatch '^\d+\.\d+\.\d+$') {
            throw "无法识别 PC 正式版热更状态 $state"
        }
        # 先匹配已安装版本，防止游戏升级后误用残留的旧热更。
        $reader = [IO.BinaryReader]::new([IO.File]::OpenRead("$data\globalgamemanagers"))
        try { $header = [Text.Encoding]::Latin1.GetString($reader.ReadBytes(65536)) } finally { $reader.Dispose() }
        $token = [Text.Encoding]::Latin1.GetString([BitConverter]::GetBytes([int]$s.appVersion.Length)) + $s.appVersion + [char]0
        if (!$header.Contains($token, [StringComparison]::Ordinal)) { throw "安装版本与热更 $($s.appVersion) 不符" }
        if ([long]$s.codeAssetBuildId -gt 0) { $Code = Join-Path $hotfix 'code\pc' }
        Write-Host "游戏 $($s.appVersion)　资源 $($s.buildId)　代码 $($s.codeAssetBuildId)"
    }
}
$sdk = Join-Path $Tools 'dotnet'
$api = Join-Path $Tools 'Depersonalization\UnityApi'
$compiler = Join-Path $sdk 'sdk\8.0.425\Roslyn\bincore\csc.dll'
$libs = @(
    foreach ($n in 'mscorlib','netstandard','System','System.Core','UnityEngine.CoreModule','UnityEngine.UIModule',
        'UnityEngine.ImageConversionModule','UnityEngine.TextRenderingModule','UnityEngine.ParticleSystemModule',
        'UnityEngine.AnimationModule','UnityEngine.AssetBundleModule','UnityEngine.JSONSerializeModule',
        'UnityEngine.IMGUIModule','UnityEngine.AudioModule','UnityEngine.InputLegacyModule') { "$api\$n.dll" }
    foreach ($n in 'UnityEngine.UI','Project.Plugins','MemoryPack.Core','UniTask','Newtonsoft.Json','Unity.Netcode.Runtime',
        'Sirenix.Serialization','Unity.Collections','DOTween','spine-csharp','spine-unity') { "$aot\$n.dll.bytes" }
    foreach ($n in 'Project.Data.Runtime','Project.Scripts.Runtime') { "$Code\$n.dll.bytes" }
)
foreach ($f in $libs + @("$sdk\dotnet.exe", $compiler)) {
    if (!(Test-Path -LiteralPath $f -PathType Leaf)) { throw "缺少编译依赖 $f" }
}
$sources = @(Get-ChildItem -LiteralPath "$PSScriptRoot\src" -Recurse -File -Filter '*.cs' | Sort-Object FullName)
if (!$sources.Count) { throw 'src 内没有 C# 源文件' }
$package = Join-Path $PSScriptRoot '本地包\更好的法术特效'
$work = Join-Path $PSScriptRoot 'temp\build'
$stage = Join-Path $work 'candidate'
$backup = Join-Path $work 'previous'
foreach ($path in 'temp','temp\build','本地包','本地包\更好的法术特效','resource') {
    $item = Get-Item -LiteralPath "$PSScriptRoot\$path" -Force -ErrorAction SilentlyContinue
    if ($item -and $item.LinkType) { throw "不写入或复制链接目录 $path" }
}
if ((Test-Path -LiteralPath $stage) -or (Test-Path -LiteralPath $backup)) { throw "请先检查上次构建保留的 $work" }
if (Test-Path -LiteralPath $package) {
    $old = Get-Content -LiteralPath "$package\mod.json" -Raw -Encoding utf8 | ConvertFrom-Json
    $extra = Get-ChildItem -LiteralPath $package -Force | Where-Object Name -NotIn @('mod.json','BetterSpellVfx.dll','resource')
    if ($old.id -cne 'cupofchino.BetterSpellVfx' -or $extra) { throw "保留已有目录，请检查 $package" }
}
$prev = $env:TEMP,$env:TMP,$env:DOTNET_PROCESSOR_COUNT
[void][IO.Directory]::CreateDirectory($stage)
try {
    $env:TEMP = $env:TMP = $work
    $env:DOTNET_PROCESSOR_COUNT = '1'
    $opt = @('-nologo','-target:library','-langversion:latest','-deterministic+','-optimize+','-parallel-','-nostdlib+')
    $opt += $libs | ForEach-Object { "-r:$_" }
    & "$sdk\dotnet.exe" $compiler @opt "-out:$stage\BetterSpellVfx.dll" $sources.FullName
    if ($LASTEXITCODE) { throw '更好的法术特效编译失败' }
    Copy-Item -LiteralPath "$PSScriptRoot\mod.json" -Destination $stage
    if (Test-Path -LiteralPath "$PSScriptRoot\resource" -PathType Container) {
        if (Get-ChildItem -LiteralPath "$PSScriptRoot\resource" -Force -Recurse | Where-Object LinkType) {
            throw '资源目录中含链接，请检查后重试'
        }
        Copy-Item -LiteralPath "$PSScriptRoot\resource" -Destination $stage -Recurse -Force
    }
    & "$PSScriptRoot\verify.ps1" -Package $stage -Tools $Tools
    [void][IO.Directory]::CreateDirectory("$PSScriptRoot\本地包")
    # 新包验证完毕才切换。若目录改名失败，立即恢复上一个包。
    if (Test-Path -LiteralPath $package) { Move-Item -LiteralPath $package -Destination $backup }
    try { Move-Item -LiteralPath $stage -Destination $package }
    catch {
        if (Test-Path -LiteralPath $backup) { Move-Item -LiteralPath $backup -Destination $package }
        throw
    }
    if (Test-Path -LiteralPath $backup) { Remove-Item -LiteralPath $backup -Recurse -Force }
    Write-Host "独立包 $package"
} finally {
    $env:TEMP,$env:TMP,$env:DOTNET_PROCESSOR_COUNT = $prev
    if (Test-Path -LiteralPath $stage) { Remove-Item -LiteralPath $stage -Recurse -Force }
    if (!(Get-ChildItem -LiteralPath $work -Force)) { Remove-Item -LiteralPath $work }
}
