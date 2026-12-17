#Requires -Version 7.2
# 加到隔离探针清单。只使用游戏公开 UI 状态，不能随模组发布。
param([Parameter(Mandatory)][string]$Overlay,[Parameter(Mandatory)][string]$BattleApi,
      [Parameter(Mandatory)][string]$Work,[string]$Game='E:/SteamLibrary/steamapps/common/Depersonalization')
$ErrorActionPreference='Stop'
$env:DOTNET_PROCESSOR_COUNT=1
$repo=(Get-Item $PSScriptRoot).Parent.Parent.Parent.FullName
$sdk="$repo/tools-external/dotnet"
$workDir="$Work/StartupCheck"
& "$repo/mods/巴士战斗框架/IL2CPP/Build-GameEvents.ps1" -Game $Game -Work $workDir -Name 'BusBattle.StartupCheck' -Contracts $BattleApi -Source @("$PSScriptRoot/StartupCheck.cs")
if(!(Test-Path -LiteralPath "$Overlay/BepInEx/run-probe.once")){throw '必须为一次性测试包'}
$dest="$Overlay/BepInEx/BusModules"
[void][IO.Directory]::CreateDirectory($dest)
if((Test-Path -LiteralPath "$dest/modules.tsv") -and (Select-String -LiteralPath "$dest/modules.tsv" -Pattern '^StartupCheck\s' -Quiet)){throw '已有菜单检查'}
$path="$dest/BusModule.StartupCheck.dll"
if(Test-Path -LiteralPath $path){throw '菜单检查 DLL 已存在'}
$stub="$workDir/Startup.cs"
[IO.File]::WriteAllText($stub,'public sealed class Startup : BusCombat.Runtime.IBusModule { public void Start(BusCombat.Runtime.BusContext context){} public void Dispose(){} }')
& "$sdk/dotnet.exe" "$sdk/sdk/8.0.425/Roslyn/bincore/csc.dll" -nologo -nostdlib+ -target:library -deterministic+ -parallel- "-out:$path" "-r:$sdk/packs/NETStandard.Library.Ref/2.1.0/ref/netstandard2.1/netstandard.dll" "-r:$Overlay/BepInEx/plugins/Bus/BusCombat.Contracts.dll" "-resource:$workDir/BusBattle.StartupCheck.dll,BusBattle.StartupCheck.dll" $stub
if($LASTEXITCODE){throw '菜单检查编译失败'}
[IO.File]::AppendAllText("$dest/modules.tsv",([string]::Join([char]9,@('StartupCheck',(Get-FileHash -LiteralPath $path).Hash,''))+[Environment]::NewLine))
