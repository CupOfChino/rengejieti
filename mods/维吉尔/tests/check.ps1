#Requires -Version 7.2
param([Parameter(Mandatory)][string]$Stage,[Parameter(Mandatory)][string]$Work)
$ErrorActionPreference='Stop'
$mod=(Resolve-Path -LiteralPath "$PSScriptRoot/..").ProviderPath
$sdk="$mod/../../tools-external/dotnet"
$dir=(New-Item -ItemType Directory -Path $Work).FullName
$refs=Get-ChildItem -LiteralPath "$sdk/packs/Microsoft.NETCore.App.Ref/8.0.31/ref/net8.0" -Filter '*.dll'|ForEach-Object {"-r:$($_.FullName)"}
& "$sdk/dotnet.exe" "$sdk/sdk/8.0.425/Roslyn/bincore/csc.dll" -parallel- -nologo -nostdlib+ -target:exe "-out:$dir/Test.dll" $refs "$mod/src/Rules.cs" "$PSScriptRoot/RulesTest.cs"
if($LASTEXITCODE){throw '规则测试编译失败'}
'{"runtimeOptions":{"tfm":"net8.0","framework":{"name":"Microsoft.NETCore.App","version":"8.0.31"}}}'|Set-Content -LiteralPath "$dir/Test.runtimeconfig.json" -Encoding utf8NoBOM
& "$sdk/dotnet.exe" "$dir/Test.dll" "$dir/rows.csv"
if($LASTEXITCODE){throw '规则测试失败'}
node "$PSScriptRoot/check.cjs" $Stage "$dir/rows.csv"
if($LASTEXITCODE){throw '数值与配置检查失败'}
