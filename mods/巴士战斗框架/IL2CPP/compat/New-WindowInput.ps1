#Requires -Version 7.2
# 只输出到巴士项目的临时目录。不要覆盖安装目录、下载缓存或工坊。
param([Parameter(Mandatory)][string]$Overlay,
    [string]$Game='E:/SteamLibrary/steamapps/common/Depersonalization')
$ErrorActionPreference='Stop'
$env:DOTNET_PROCESSOR_COUNT='1'
$base=(Get-Item -LiteralPath $PSScriptRoot).Parent.Parent.FullName
$repo=(Get-Item -LiteralPath $base).Parent.Parent.FullName
$work="$base/temp/可直接删除/输入测试-$([guid]::NewGuid().ToString('N').Substring(0,8))"
[void][IO.Directory]::CreateDirectory($work)
$sdk="$repo/tools-external/dotnet"
$src="$Game/Depersonalization-Release_Data/StreamingAssets/HotfixBaseline/pc/Project.Scripts.Runtime.dll.bytes"
$refs="$Game/Depersonalization-Release_BackUpThisFolder_ButDontShipItWithYourGame/Managed"
Copy-Item -LiteralPath "$Overlay/BepInEx/core/Mono.Cecil.dll" -Destination $work
$opts=@('-nologo','-target:exe','-nostdlib+','-langversion:latest','-optimize+','-parallel-',"-out:$work/WindowInput.dll","-r:$work/Mono.Cecil.dll")
$opts+=@(Get-ChildItem -LiteralPath "$sdk/packs/Microsoft.NETCore.App.Ref/8.0.31/ref/net8.0" -File -Filter '*.dll'|ForEach-Object {"-r:$($_.FullName)"})
& "$sdk/dotnet.exe" "$sdk/sdk/8.0.425/Roslyn/bincore/csc.dll" @opts "$PSScriptRoot/WindowInput.cs" | Out-Host
if($LASTEXITCODE){throw '输入试验工具编译失败'}
[IO.File]::WriteAllText("$work/WindowInput.runtimeconfig.json",'{"runtimeOptions":{"tfm":"net8.0","framework":{"name":"Microsoft.NETCore.App","version":"8.0.31"}}}')
& "$sdk/dotnet.exe" "$work/WindowInput.dll" $src $refs "$work/Project.Scripts.Runtime.dll.bytes" | Out-Host
if($LASTEXITCODE){throw "输入适配失败 $work"}
Write-Output $work
