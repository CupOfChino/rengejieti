#requires -Version 7.2
# 只读取启动器状态、PlayerSettings 和程序集元数据，不加载游戏程序集。
param(
    [Parameter(Mandatory)][string]$Game,
    [string]$HotfixRoot
)
$ErrorActionPreference = 'Stop'
$data = Join-Path $Game 'Depersonalization-Release_Data'
$code = Join-Path $data 'StreamingAssets/HotfixBaseline/pc'
if (-not $HotfixRoot) {
    $local = [Environment]::GetFolderPath('LocalApplicationData')
    $HotfixRoot = Join-Path (Split-Path -Parent $local) 'LocalLow/MeowNature/Depersonalization-Release/HotfixUpdate'
}
$stateFile = Join-Path $HotfixRoot 'hotfix_state.json'
if (Test-Path -LiteralPath $stateFile -PathType Leaf) {
    # 两条编号独立递增，4.0.1 已出现资源 111 和代码 125。按已提交状态选整套代码。
    $state = Get-Content -LiteralPath $stateFile -Raw -Encoding utf8 | ConvertFrom-Json
    if ($state.launcherContract -ne 2 -or $state.platform -cne 'pc' -or $state.branch -cne 'release' -or
        $state.appVersion -notmatch '^\d+\.\d+\.\d+$' -or $state.buildId -notmatch '^\d+$' -or
        $state.codeAssetBuildId -notmatch '^\d+$' -or [long]$state.buildId -gt [int]::MaxValue -or
        [long]$state.codeAssetBuildId -gt [int]::MaxValue) {
        throw "无法确认正式版 PC 热更状态，请检查 $stateFile"
    }
    # Unity 的 bundleVersion 在 globalgamemanagers 前部，按长度前缀和零填充识别。
    # StreamingAssets/VersionId.txt 不是 Application.version。
    $settings = Join-Path $data 'globalgamemanagers'
    $stream = [IO.File]::OpenRead((Get-Item -LiteralPath $settings).FullName)
    try {
        $reader = [IO.BinaryReader]::new($stream)
        $header = [Text.Encoding]::Latin1.GetString($reader.ReadBytes(65536))
    } finally { $stream.Dispose() }
    $ver = [string]$state.appVersion
    $token = [Text.Encoding]::Latin1.GetString([BitConverter]::GetBytes([int]$ver.Length)) + $ver + [char]0
    if (-not $header.Contains($token, [StringComparison]::Ordinal)) {
        throw "热更 appVersion=$ver 与当前安装的 PlayerSettings 不符，拒绝混用。请核对游戏目录和 $stateFile"
    }
    if ([long]$state.codeAssetBuildId -gt 0) {
        $code = Join-Path $HotfixRoot 'code/pc'
    }
}

# 只允许完整的一组。状态已提交而缺文件时不能静默改用安装基线。
foreach ($name in 'Assembly-CSharp','Project.Data.Runtime','Project.ES3.Generated','Project.Scripts.Runtime','RTSLTypeModel') {
    $file = Join-Path $code "$name.dll.bytes"
    if (-not (Test-Path -LiteralPath $file -PathType Leaf)) { throw "游戏代码缺失，无法验证 $file" }
    $assembly = [Reflection.AssemblyName]::GetAssemblyName((Get-Item -LiteralPath $file).FullName)
    if ($assembly.Name -cne $name) { throw "程序集名称与文件不符 $file" }
}
(Get-Item -LiteralPath $code).FullName
