param([switch]$Unmount, [string]$Workshop='E:/SteamLibrary/steamapps/workshop/content/1477070')
# 复用工作区 install_test.ps1 列出的空数据宿主。只放里恩自己的工程与 DLL。
$ErrorActionPreference='Stop'
$root=Split-Path -Parent $PSScriptRoot
$target=(Resolve-Path -LiteralPath (Join-Path $Workshop '3031614456')).Path
$manifest=Join-Path $root 'temp/里恩伙伴-本机挂载清单.json'
if (Get-Process -Name 'Depersonalization-Release' -ErrorAction SilentlyContinue) { throw '请在游戏退出时同步' }
if (!(Test-Path -LiteralPath "$target/plugins/CharacterModelSwitch.dll")) { throw '未找到预期的测试宿主' }
if ((Get-Item -LiteralPath $target).Attributes -band [IO.FileAttributes]::ReparsePoint){throw '宿主路径异常'}
function Resolve-RienTarget([string]$Key) {
    if ($Key -notin @('plugins/RienPartner.dll','plugins/RienPartner.Local.txt','plugins/RienPartner.Local.rienpath') -and !$Key.StartsWith('Project_Depersonal/')) {throw "非里恩项目路径 $Key"}
    $path=[IO.Path]::GetFullPath((Join-Path $target $Key))
    if (!$path.StartsWith($target+'\',[StringComparison]::OrdinalIgnoreCase) -or $Key.Contains('..')) {throw $Key}
    for ($dir=$path;$dir -ne $target;$dir=[IO.Path]::GetDirectoryName($dir)) {
        if ((Test-Path -LiteralPath $dir) -and ((Get-Item -Force -LiteralPath $dir).Attributes -band [IO.FileAttributes]::ReparsePoint)) { throw "检测到链接 $dir" }
    }
    $path
}
$old=[ordered]@{}
if (Test-Path -LiteralPath $manifest) {
    $old=Get-Content -LiteralPath $manifest -Encoding UTF8 -Raw | ConvertFrom-Json -AsHashtable
} elseif (Test-Path -LiteralPath "$target/Project_Depersonal") {throw '宿主已有其他数据工程，未写入'}
$next=[ordered]@{}
if (!$Unmount) {
    if (!(Test-Path -LiteralPath "$root/Project_Depersonal/Assets/Resources/Config/Game/PartnerData/886101.txt")) {throw '需先构建里恩伙伴'}
    $files=@(Get-ChildItem -LiteralPath "$root/Project_Depersonal" -File -Recurse)+(Get-Item -LiteralPath "$root/plugins/RienPartner.dll")
    foreach ($file in $files) {
        $key=[IO.Path]::GetRelativePath($root,$file.FullName).Replace('\','/')
        $next[$key]=(Get-FileHash -LiteralPath $file.FullName).Hash
    }
}
# 仅测试宿主使用外部音轨。项目源文件与正式发布目录里不写入本机绝对路径。
$marker='plugins/RienPartner.Local.rienpath'
$work=Join-Path $root ('temp/可直接删除/里恩构建与挂载-'+(Get-Date -Format yyyyMMdd))
$local=Join-Path $work ('音源-'+[guid]::NewGuid()+'.txt')
if (!$Unmount) {
    [void][IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($local))
    [IO.File]::WriteAllText($local,(Join-Path $root 'resource'),[Text.UTF8Encoding]::new($false))
    $next[$marker]=(Get-FileHash -LiteralPath $local).Hash
}
$changed=@(foreach ($key in (@($old.Keys)+@($next.Keys) | Sort-Object -Unique)) {
    $dest=Resolve-RienTarget $key
    $exists=[IO.File]::Exists($dest)
    $hash=if ($exists) {(Get-FileHash -LiteralPath $dest).Hash}
    if ($exists -and (!$old.Contains($key) -or $hash -ne $old[$key])){throw "检测到宿主另有改动，跳过同步 $key"}
    if ($hash -ne $next[$key]) { [pscustomobject]@{key=$key;dest=$dest;exists=$exists} }
})
$backup=Join-Path $work ('挂载备份-'+[guid]::NewGuid())
[void][IO.Directory]::CreateDirectory($backup)
if (Test-Path -LiteralPath $manifest) { [IO.File]::Copy($manifest,"$backup/previous.json") }
foreach ($f in $changed) {
    if ($f.exists) {
        $bak=Join-Path $backup $f.key
        [void][IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($bak))
        [IO.File]::Copy($f.dest,$bak)
        if ((Get-FileHash -LiteralPath $bak).Hash -ne $old[$f.key]) {throw $bak}
    }
}
$written=[Collections.Generic.List[object]]::new()
try {
    foreach ($f in $changed) {
        $written.Add($f)
        if (!$next.Contains($f.key)) {Remove-Item -LiteralPath $f.dest; continue}
        [void][IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($f.dest))
        $source=if ($f.key -eq $marker) {$local} else {Join-Path $root $f.key}
        [IO.File]::Copy($source,$f.dest,$f.exists)
    }
    foreach ($key in $next.Keys) {
        if ((Get-FileHash -LiteralPath (Resolve-RienTarget $key)).Hash -ne $next[$key]) {throw $key}
    }
    [IO.File]::WriteAllText($manifest,($next|ConvertTo-Json -Depth 4),[Text.UTF8Encoding]::new($false))
} catch {
    foreach ($f in $written) {
        if ($f.exists) {[IO.File]::Copy((Join-Path $backup $f.key),$f.dest,$true)}
        elseif ([IO.File]::Exists($f.dest) -and (Get-FileHash -LiteralPath $f.dest).Hash -eq $next[$f.key]) {Remove-Item -LiteralPath $f.dest}
    }
    if ([IO.File]::Exists("$backup/previous.json")) {[IO.File]::Copy("$backup/previous.json",$manifest,$true)}
    throw
}
Write-Output "测试宿主 3031614456，校验 $($next.Count) 文件，变更 $($changed.Count) 文件。备份目录 $backup"
