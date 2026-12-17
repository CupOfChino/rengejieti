#Requires -Version 7.2
# 独立构建巴士正式版入口。只写本地暂存目录，不安装到游戏或工坊。用 pwsh -File 启动。
param(
    [Parameter(Mandatory)][string]$Zip,
    [string]$Game='E:/SteamLibrary/steamapps/common/Depersonalization'
)
$ErrorActionPreference='Stop'
[Console]::OutputEncoding=$OutputEncoding=[Text.UTF8Encoding]::new($false)
[Diagnostics.Process]::GetCurrentProcess().PriorityClass='BelowNormal'
$env:DOTNET_PROCESSOR_COUNT='1'
if((Get-FileHash -LiteralPath $Zip).Hash -ne '5B63D7D0E92A2448CCD13B738FF95FF1CC1026C6D718555D4DF8E6C824953AC4'){
    throw '请使用已核对的 BepInEx 6.0.0 be.793 IL2CPP win-x64 原始压缩包'
}
$repo=(Get-Item $PSScriptRoot).Parent.Parent.Parent.FullName
$test="$repo/tools/人解新版加载验证/IL2CPP"
$sdk="$repo/tools-external/dotnet"
$dotnet="$sdk/dotnet.exe"
$compiler="$sdk/sdk/8.0.425/Roslyn/bincore/csc.dll"
$managed="$Game/Depersonalization-Release_BackUpThisFolder_ButDontShipItWithYourGame/Managed"
$lab="$repo/mods/巴士战斗框架/temp/可直接删除/巴士运行时-$([guid]::NewGuid().ToString('N').Substring(0,8))"
$job="$lab/build"
$client="$lab/overlay"
$core="$client/BepInEx/core"
$inter="$client/BepInEx/interop"
[void][io.directory]::CreateDirectory($job)
[IO.Compression.ZipFile]::ExtractToDirectory([IO.Path]::GetFullPath($Zip),$client)
[void][io.directory]::CreateDirectory($inter)
$opts=@('-nologo','-langversion:latest','-target:exe','-optimize+','-unsafe+','-nostdlib+','-parallel-',"-out:$job/GenerateInterop.dll")
$optLibs=@(Get-ChildItem -LiteralPath "$sdk/packs/Microsoft.NETCore.App.Ref/8.0.31/ref/net8.0" -Filter '*.dll' -File|ForEach-Object FullName)
$optLibs+=@("$core/AsmResolver.DotNet.dll","$core/AsmResolver.dll","$core/AsmResolver.PE.dll","$core/AsmResolver.PE.File.dll","$core/Il2CppInterop.Generator.dll","$core/Il2CppInterop.Common.dll","$client/dotnet/Microsoft.Extensions.Logging.Abstractions.dll")
$opts+=@($optLibs|ForEach-Object {"-r:$_"}); $opts+="$test/GenerateInterop.cs"
[io.file]::WriteAllLines("$job/generate.rsp",[string[]]($opts|ForEach-Object {'"'+$_+'"'}),[Text.UTF8Encoding]::new($false))
& $dotnet $compiler "@$job/generate.rsp" | Out-Host
if($LASTEXITCODE){throw '生成器编译失败'}
[io.file]::WriteAllText("$job/GenerateInterop.runtimeconfig.json",'{"runtimeOptions":{"tfm":"net8.0","framework":{"name":"Microsoft.NETCore.App","version":"8.0.31"},"configProperties":{"System.GC.Server":false,"System.GC.HeapHardLimit":2700000000}}}')
& $dotnet "$job/GenerateInterop.dll" $core $managed $inter | Out-Host
if($LASTEXITCODE -or @(Get-ChildItem $inter -Filter '*.dll').Count -ne 19 -or
    !(Test-Path -LiteralPath "$inter/Project.Boot.AOT.dll")){throw '基础接口生成失败'}
& "$PSScriptRoot/Build-Runtime.ps1" -Overlay $client -Work $job -Game $Game
$root="$client/BepInEx"
[void][IO.Directory]::CreateDirectory("$root/config")
if(Test-Path -LiteralPath "$root/config/BepInEx.cfg"){throw '配置已存在'}
[IO.File]::WriteAllText("$root/config/BepInEx.cfg",@'
[IL2CPP]
UpdateInteropAssemblies = false
UnityBaseLibrariesSource =
PreloadIL2CPPInteropAssemblies = false
ScanMethodRefs = false

[Logging.Console]
Enabled = false

[Logging.Disk]
Enabled = true
AppendLog = false

[Logging]
UnityLogListening = false
'@)
Write-Host "独立入口已生成 $lab"
Write-Output $lab
