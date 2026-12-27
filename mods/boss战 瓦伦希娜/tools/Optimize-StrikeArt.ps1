#requires -Version 7.2
# 正式版只从 plugins/ValennaBattle.dll 取素材。重建旧素材容器后先预检，加 -Apply 去重。
# 不改 Project_Depersonal。联机补丁 AttackShows.Paint 直接读取包内 00–05 帧，必须保留。
param(
    [switch]$Apply,
    # 可指定其他同时含 Mono.Cecil 和 AsmResolver 6 的 BepInEx/core 目录。
    [string]$Core = "$PSScriptRoot/../../巴士战斗框架/temp/巴士正式版入口-0.2.0/BepInEx/core"
)
$ErrorActionPreference = 'Stop'
$mod = Split-Path -Parent $PSScriptRoot
$plugin = Join-Path $mod 'plugins/ValennaBattle.dll'
$effects = Join-Path $mod 'Project_Depersonal/Assets/Resources/Texture/Effect'
$originalHash = (Get-FileHash -LiteralPath $plugin).Hash
$work = Join-Path $mod ('temp/保留-瓦伦贴图去重前-' + $originalHash.Substring(0,12))
$backup = Join-Path $work 'ValennaBattle.dll'
$candidate = Join-Path $work ('candidate-' + [guid]::NewGuid().ToString('N') + '.dll')
$Core = (Get-Item -LiteralPath $Core).FullName
[void][Reflection.Assembly]::LoadFrom("$Core/Mono.Cecil.dll")

function Get-EmbeddedHash($Resource) {
    if ($Resource.ResourceType -ne 'Embedded') { throw "外链资源无法校验 $($Resource.Name)" }
    $stream = $Resource.GetResourceStream()
    try { [Convert]::ToHexString([Security.Cryptography.SHA256]::HashData($stream)) }
    finally { $stream.Dispose() }
}

# 同 StrikeArt.ReadArt，大小写不敏感。同名文件一律不做替换。
$files = @{}
foreach ($path in [IO.Directory]::EnumerateFiles($effects, 'valenna_*.png', 'AllDirectories')) {
    $leaf = [IO.Path]::GetFileName($path)
    $files[$leaf] = if (!$files.ContainsKey($leaf)) { $path }
}
$keep = foreach ($seq in 'shot_frame','twin_thrust_frame','pierce_frame','execution_slash','attack_slash','impact_frame','lucio_blade') {
    foreach ($i in 0..5) { 'ValennaBattle.Art.valenna_{0}_{1:D2}.png' -f $seq,$i }
}
$hashes = @{}
$loose = @{}
$bytes = 0
$source = [Mono.Cecil.AssemblyDefinition]::ReadAssembly($plugin)
try {
    if ($source.Name.Name -cne 'ValennaBattle' -or $source.Name.HasPublicKey) { throw '素材容器名称或签名不符' }
    foreach ($entry in $source.MainModule.Resources) {
        $name = $entry.Name
        $hashes.Add($name, (Get-EmbeddedHash $entry))
        if ($name -cin $keep -or $name -cnotmatch '^ValennaBattle\.Art\.(valenna_[a-zA-Z0-9_]+\.png)$') { continue }
        $path = $files[$Matches[1]]
        if (!$path -or [IO.Path]::GetFileName($path) -cne $Matches[1]) { continue }
        if ((Get-FileHash -LiteralPath $path).Hash -cne $hashes[$name]) { continue }
        $loose.Add($name, $path)
        # BinaryWriter 对这些短 ASCII 名称使用 1 字节长度头和 4 字节图像尺寸。
        $bytes += (Get-Item -LiteralPath $path).Length + 5 + $name.Length
    }
    foreach ($name in $keep) {
        if ($name -cnotin $source.MainModule.Resources.Name) { throw "缺少联机序列 $name" }
    }
    Write-Output "素材 $($hashes.Count) 项，可复用 $($loose.Count) 项，正式素材包可减 $bytes 字节"
    if (!$Apply -or !$loose.Count) { return }
    [void][IO.Directory]::CreateDirectory($work)
    if (![IO.File]::Exists($backup)) { [IO.File]::Copy($plugin, $backup) }
    if ((Get-FileHash -LiteralPath $backup).Hash -cne $originalHash) { throw "还原点校验失败 $backup" }
} finally { $source.Dispose() }

try {
    # 旧版 Assembly-CSharp 已退役。写入时保留元数据编号，读回时使用生产打包同款 Cecil。
    foreach ($lib in 'AsmResolver','AsmResolver.PE.File','AsmResolver.PE','AsmResolver.DotNet') {
        [void][Reflection.Assembly]::LoadFrom("$Core/$lib.dll")
    }
    $module = [AsmResolver.DotNet.ModuleDefinition]::FromBytes([IO.File]::ReadAllBytes($backup))
    for ($i = $module.Resources.Count - 1; $i -ge 0; $i--) {
        if ($loose.ContainsKey($module.Resources[$i].Name.ToString())) { $module.Resources.RemoveAt($i) }
    }
    $builder = [AsmResolver.DotNet.Builder.ManagedPEImageBuilder]::new([AsmResolver.DotNet.Builder.MetadataBuilderFlags]::PreserveAll)
    $module.Write($candidate, $builder)
    $result = [Mono.Cecil.AssemblyDefinition]::ReadAssembly($candidate)
    try {
        if ($result.Name.Name -cne 'ValennaBattle') { throw '新容器名称错误' }
        $actual = @{}
        foreach ($entry in $result.MainModule.Resources) { $actual.Add($entry.Name, (Get-EmbeddedHash $entry)) }
        foreach ($pair in $loose.GetEnumerator()) { $actual.Add($pair.Key, (Get-FileHash -LiteralPath $pair.Value).Hash) }
        if ($actual.Count -ne $hashes.Count) { throw '去重前后资源数量不同' }
        foreach ($key in $hashes.Keys) {
            if ($actual[$key] -cne $hashes[$key]) { throw "去重前后内容不符 $key" }
        }
    } finally { $result.Dispose() }
    $expected = (Get-FileHash -LiteralPath $candidate).Hash
    if ((Get-FileHash -LiteralPath $plugin).Hash -cne $originalHash) { throw '素材容器已被其他进程更新' }
    [IO.File]::Replace($candidate, $plugin, [NullString]::Value)
    if ((Get-FileHash -LiteralPath $plugin).Hash -cne $expected) {
        [IO.File]::Copy($backup, $plugin, $true)
        throw '写入后校验失败，已恢复旧容器'
    }
    Write-Output "全部素材校验通过，原容器保留在 $backup"
} finally {
    if ([IO.File]::Exists($candidate)) { [IO.File]::Delete($candidate) }
}
