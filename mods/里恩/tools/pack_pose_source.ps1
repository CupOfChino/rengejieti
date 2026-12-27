# 仅在无法重建旧 Mono 工程时整理正式构建取材用的本地 DLL。
# 在模组目录运行 pwsh -NoProfile -File tools/pack_pose_source.ps1 -OutputDirectory temp/新目录
# 只写候选和检查报告，不安装插件。旧版代码仍会引用旧武器姿势，候选不能直接提供给旧版客户端运行。
param(
    [Parameter(Mandatory)][string]$OutputDirectory,
    [string]$Source,
    [string]$CecilPath
)
$ErrorActionPreference='Stop'
$root=Split-Path -Parent $PSScriptRoot
if(!$Source){$Source=Join-Path $root 'plugins/RienPartner.dll'}
$original=(Resolve-Path -LiteralPath $Source).Path
$temp=[IO.Path]::GetFullPath((Join-Path $root 'temp'))
$output=[IO.Path]::GetFullPath($OutputDirectory,$root)
if(!$output.StartsWith($temp+[IO.Path]::DirectorySeparatorChar,[StringComparison]::OrdinalIgnoreCase) -or
    (Test-Path -LiteralPath $output)){throw '请使用本模组 temp 内全新的候选目录'}
for($dir=[IO.DirectoryInfo]::new($output).Parent;$dir -and $dir.FullName -ine $root;$dir=$dir.Parent){
    if($dir.Exists -and ($dir.Attributes -band [IO.FileAttributes]::ReparsePoint)){throw "输出路径含链接 $dir"}
}
if(!$CecilPath){
    $repo=Split-Path -Parent (Split-Path -Parent $root)
    $cecilRoot=Join-Path $repo 'tools-external/ilspycmd/.store/ilspycmd'
    $CecilPath=(Get-ChildItem -LiteralPath $cecilRoot -File -Recurse -Filter Mono.Cecil.dll |
        Sort-Object FullName -Descending | Select-Object -First 1).FullName
}
if(!$CecilPath){throw '未找到本地 Mono.Cecil.dll，请指定 -CecilPath'}
[void][Reflection.Assembly]::LoadFrom((Resolve-Path -LiteralPath $CecilPath).Path)

function Assert-RienUnsigned([string]$File){
    $stream=[IO.File]::OpenRead($File)
    try {
        $pe=[Reflection.PortableExecutable.PEReader]::new($stream)
        try {
            $h=$pe.PEHeaders
            if(!$h.CorHeader -or ($h.CorHeader.Flags -band [Reflection.PortableExecutable.CorFlags]::StrongNameSigned) -or
                $h.CorHeader.StrongNameSignatureDirectory.Size -or $h.PEHeader.CertificateTableDirectory.Size){
                throw "只接受未签名的本地取材程序集 $File"
            }
        } finally {$pe.Dispose()}
    } finally {$stream.Dispose()}
}
function Get-RienCodeSummary($definition){
    if($definition.Name.Name -cne 'RienPartner' -or $definition.Name.HasPublicKey -or $definition.Modules.Count -ne 1){
        throw '不是预期的单模块未签名里恩程序集'
    }
    $module=$definition.MainModule
    $buffer=[Text.StringBuilder]::new()
    $methods=0
    foreach($type in $module.GetTypes()){
        [void]$buffer.AppendLine($type.FullName)
        foreach($method in $type.Methods){
            $methods++
            [void]$buffer.AppendLine($method.FullName)
            if(!$method.HasBody){continue}
            $body=$method.Body
            foreach($local in $body.Variables){[void]$buffer.AppendLine($local.VariableType.FullName)}
            foreach($instr in $body.Instructions){[void]$buffer.AppendLine($instr.ToString())}
            foreach($eh in $body.ExceptionHandlers){
                [void]$buffer.AppendLine("$($eh.HandlerType) $($eh.CatchType) $($eh.TryStart.Offset) $($eh.TryEnd.Offset) $($eh.FilterStart.Offset) $($eh.HandlerStart.Offset) $($eh.HandlerEnd.Offset)")
            }
        }
    }
    $data=[Text.Encoding]::UTF8.GetBytes($buffer.ToString())
    return [ordered]@{
        identity=$definition.Name.FullName
        references=@($module.AssemblyReferences | ForEach-Object FullName | Sort-Object)
        methods=$methods
        ilHash=[Convert]::ToHexString([Security.Cryptography.SHA256]::HashData($data))
    }
}
function Get-RienAssetDigest($asset){
    if($asset.ResourceType -ne 'Embedded'){throw "外部资源 $($asset.Name)"}
    $stream=$asset.GetResourceStream()
    try {
        return [Convert]::ToHexString([Security.Cryptography.SHA256]::HashData($stream))
    } finally {$stream.Dispose()}
}

$keep=[Collections.Generic.Dictionary[string,string]]::new([StringComparer]::Ordinal)
foreach($file in & "$PSScriptRoot/get_transition_poses.ps1"){
    $keep.Add("Rien.Show.poses.$($file.Name)",(Get-FileHash -LiteralPath $file.FullName).Hash)
}
Assert-RienUnsigned $original
$sourceHash=(Get-FileHash -LiteralPath $original).Hash
$hashes=[Collections.Generic.Dictionary[string,string]]::new([StringComparer]::Ordinal)
$candidate=Join-Path $output 'RienPartner.dll'
$removed=0
$old=[Mono.Cecil.AssemblyDefinition]::ReadAssembly($original)
try {
    $before=Get-RienCodeSummary $old
    $assets=$old.MainModule.Resources
    for($i=$assets.Count-1;$i -ge 0;$i--){
        $name=$assets[$i].Name
        if($name.StartsWith('Rien.Show.poses.',[StringComparison]::Ordinal) -and !$keep.ContainsKey($name)){
            $assets.RemoveAt($i)
            $removed++
            continue
        }
        $hashes.Add($name,(Get-RienAssetDigest $assets[$i]))
    }
    foreach($name in $keep.Keys){
        if(!$hashes.ContainsKey($name) -or $keep[$name] -cne $hashes[$name]){throw "取材 DLL 缺少或错配换面切图 $name"}
    }
    [void][IO.Directory]::CreateDirectory($output)
    if($removed){$old.Write($candidate)}else{[IO.File]::Copy($original,$candidate)}
} finally {$old.Dispose()}
$old=$null
$assets=$null
[GC]::Collect()
Assert-RienUnsigned $candidate
$new=[Mono.Cecil.AssemblyDefinition]::ReadAssembly($candidate)
try {
    $after=Get-RienCodeSummary $new
    if((ConvertTo-Json $before -Compress) -cne (ConvertTo-Json $after -Compress)){throw '候选代码或引用改变'}
    $actual=$new.MainModule.Resources
    if($actual.Count -ne $hashes.Count){throw '候选资源数量异常'}
    foreach($entry in $actual){
        if(!$hashes.ContainsKey($entry.Name) -or $hashes[$entry.Name] -cne (Get-RienAssetDigest $entry)){
            throw "候选资源名或内容异常 $($entry.Name)"
        }
        [void]$hashes.Remove($entry.Name)
    }
    $verified=$actual.Count
} finally {$new.Dispose()}
if($hashes.Count -or (Get-FileHash -LiteralPath $original).Hash -cne $sourceHash){throw '仍有未核验项目或原 DLL 已改变'}
$report=[ordered]@{
    original=$sourceHash
    candidate=(Get-FileHash -LiteralPath $candidate).Hash
    sourceBytes=(Get-Item -LiteralPath $original).Length
    bytes=(Get-Item -LiteralPath $candidate).Length
    removed=$removed
    poses=$keep.Count
    otherAssets=$verified-$keep.Count
    code=$after
}
[IO.File]::WriteAllText((Join-Path $output 'pose-audit.json'),(ConvertTo-Json $report -Depth 5),[Text.UTF8Encoding]::new($false))
Write-Output "候选 $candidate，移出 $removed 张旧姿势，保留 $($keep.Count) 张换面切图、$($report.otherAssets) 项其他资源，已比对 $($after.methods) 个方法及 $($after.references.Count) 个程序集引用。"
