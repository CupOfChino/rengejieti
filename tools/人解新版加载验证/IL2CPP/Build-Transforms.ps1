#Requires -Version 7.2
# 仅构建本地单机测试输入，不安装、不覆盖已有输入。工作目录须是巴士模组 temp 的新子目录。
param(
    [Parameter(Mandatory)][string]$Mods,
    [Parameter(Mandatory)][string]$Bridge,
    [Parameter(Mandatory)][string]$Code,
    [Parameter(Mandatory)][string]$Managed,
    [Parameter(Mandatory)][string]$Log,
    [Parameter(Mandatory)][string]$Cecil,
    [Parameter(Mandatory)][string]$Work
)
$ErrorActionPreference = 'Stop'
$repo = (Get-Item -LiteralPath $PSScriptRoot).Parent.Parent.Parent.FullName
$sdk = "$repo/tools-external/dotnet"
$root = Join-Path $repo 'mods/巴士战斗框架/temp'
$Work = [IO.Path]::TrimEndingDirectorySeparator($ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($Work))
$rel = [IO.Path]::GetRelativePath($root,$Work)
if ([IO.Path]::IsPathRooted($rel) -or $rel -match ':|(^|[\\/])\.{1,2}([\\/]|$)|[. ]([\\/]|$)' -or [IO.Path]::Exists($Work)) {
    throw "只允许使用巴士模组 temp 下的新工作目录 $Work"
}
for ($dir = [IO.DirectoryInfo]::new($Work); $dir; $dir = $dir.Parent) {
    if ($dir.LinkTarget -or ($dir.Exists -and ($dir.Attributes -band [IO.FileAttributes]::ReparsePoint))) {
        throw "不允许输出到重定向路径 $dir"
    }
}
if ([Reflection.AssemblyName]::GetAssemblyName((Get-Item -LiteralPath $Cecil).FullName).Name -cne 'Mono.Cecil') {
    throw '需要提供本机 Mono.Cecil.dll'
}
[void][IO.Directory]::CreateDirectory($Work)
[IO.File]::Copy((Get-Item -LiteralPath $Cecil).FullName, "$Work/Mono.Cecil.dll", $false)
$refs = Get-ChildItem -LiteralPath "$sdk/packs/Microsoft.NETCore.App.Ref/8.0.31/ref/net8.0" -Filter '*.dll' -File |
    ForEach-Object { "-r:$($_.FullName)" }
$opts = @('-nologo','-nostdlib+','-langversion:latest','-optimize+','-parallel-','-target:exe',
    '-define:CECIL_TRANSFORMS',"-out:$Work/Export-Transforms.dll","-r:$Work/Mono.Cecil.dll") +
    $refs + @("$PSScriptRoot/Inspect-Transforms.cs","$PSScriptRoot/Export-Transforms.cs")
[IO.File]::WriteAllLines("$Work/compiler.rsp",[string[]]($opts | ForEach-Object {'"'+$_+'"'}))
[IO.File]::WriteAllText("$Work/Export-Transforms.runtimeconfig.json",
    '{"runtimeOptions":{"tfm":"net8.0","framework":{"name":"Microsoft.NETCore.App","version":"8.0.31"},"configProperties":{"System.GC.Server":false}}}')
$old = $env:DOTNET_PROCESSOR_COUNT
try {
    $env:DOTNET_PROCESSOR_COUNT = '1'
    & "$sdk/dotnet.exe" "$sdk/sdk/8.0.425/Roslyn/bincore/csc.dll" "@$Work/compiler.rsp" | Out-Host
    if ($LASTEXITCODE) { throw '转换器编译失败' }
    & "$sdk/dotnet.exe" "$Work/Export-Transforms.dll" $Mods $Bridge $Code $Managed $Log "$Work/pc" | Out-Host
    if ($LASTEXITCODE) { throw '单机转换未通过，请勿使用本次输出' }
} finally { $env:DOTNET_PROCESSOR_COUNT = $old }
Write-Output "$Work/pc"
