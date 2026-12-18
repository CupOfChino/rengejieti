#requires -Version 7.2
param([Parameter(Mandatory)][string]$Game,[Parameter(Mandatory)][string]$Overlay,
    [Parameter(Mandatory)][string]$Gameplay,[Parameter(Mandatory)][string]$Bridge,
    [Parameter(Mandatory)][string]$Pc,[Parameter(Mandatory)][string]$Work)
$ErrorActionPreference='Stop'
$env:DOTNET_PROCESSOR_COUNT='1'
$bus=(Get-Item $PSScriptRoot).Parent.FullName
$repo=(Get-Item $bus).Parent.Parent.Parent.FullName
$t="$repo/tools/人解新版加载验证/IL2CPP"
$sdk="$repo/tools-external/dotnet"
$Work=$ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($Work)
if(!(($Work+'\').StartsWith("$repo\mods\巴士战斗框架\temp\",[StringComparison]::OrdinalIgnoreCase)) -or (Test-Path $Work)){throw '需要框架 temp 下的新目录'}
for($dir=[IO.DirectoryInfo]::new($Work);$dir;$dir=$dir.Parent){if($dir.LinkTarget){throw '目标不能是链接'}}
[void][IO.Directory]::CreateDirectory($Work)
$code=& "$bus/Resolve-GameCode.ps1" -Game $Game
$managed=& "$bus/Resolve-GameReferences.ps1" -Game $Game
Copy-Item -LiteralPath "$Overlay/BepInEx/core/Mono.Cecil.dll" -Destination $Work
$opts=@('-nologo','-nostdlib+','-langversion:latest','-optimize+','-parallel-','-target:exe','-define:CECIL_TRANSFORMS',
    '-main:InspectTransforms.WorkshopBuild',"-out:$Work/RuleBuilder.dll","-r:$Work/Mono.Cecil.dll")
$opts+=@(Get-ChildItem -LiteralPath "$sdk/packs/Microsoft.NETCore.App.Ref/8.0.31/ref/net8.0" -Filter '*.dll'|ForEach-Object {"-r:$($_.FullName)"})
$opts+=@("$t/Inspect-Transforms.cs","$t/Export-Transforms.cs","$bus/Gameplay/Build-CallSites.cs","$PSScriptRoot/Build-Rules.cs")
[IO.File]::WriteAllLines("$Work/rules.rsp",[string[]]($opts|ForEach-Object {'"'+$_+'"'}))
& "$sdk/dotnet.exe" "$sdk/sdk/8.0.425/Roslyn/bincore/csc.dll" "@$Work/rules.rsp" |Out-Host
if($LASTEXITCODE){throw '工坊转换器编译失败'}
[IO.File]::WriteAllText("$Work/RuleBuilder.runtimeconfig.json",'{"runtimeOptions":{"tfm":"net8.0","framework":{"name":"Microsoft.NETCore.App","version":"8.0.31"}}}')
& "$sdk/dotnet.exe" "$Work/RuleBuilder.dll" $Gameplay $Bridge $code $managed "$t/Transforms-78.txt" "$Work/output" $Pc |Out-Host
if($LASTEXITCODE){throw '工坊战斗回调生成失败'}
Write-Output "$Work/output"