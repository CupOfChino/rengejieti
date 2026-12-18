#requires -Version 7.2
# 在仓库根目录单独的 pwsh 进程运行。只生成候选内容，不安装、不上传。
param([Parameter(Mandatory)][string]$Overlay,
      [string]$Game='E:/SteamLibrary/steamapps/common/Depersonalization',[switch]$ReuseBuild,[switch]$PublishedOnly,
      [string]$LegacyCore='E:/SteamLibrary/steamapps/workshop/content/1477070/2925170762/BepInEx/core')
$ErrorActionPreference='Stop'
$env:DOTNET_PROCESSOR_COUNT='1'
[Diagnostics.Process]::GetCurrentProcess().PriorityClass='BelowNormal'
$framework=(Get-Item $PSScriptRoot).Parent.Parent.FullName
$repo=(Get-Item $framework).Parent.Parent.FullName
$t="$repo/tools/人解新版加载验证/IL2CPP"
$job="$framework/temp/工坊候选-$([guid]::NewGuid().ToString('N').Substring(0,10))"
if(!(Test-Path "$Overlay/BepInEx/core/Mono.Cecil.dll")){throw '需要提供带 Mono.Cecil 的构建引用目录'}
if(!(Test-Path -LiteralPath "$LegacyCore/Mono.Cecil.dll")){throw '请用 -LegacyCore 指向旧接口检查用的 BepInEx 5 core 目录'}
$LegacyCore=(Get-Item -LiteralPath $LegacyCore).FullName
[void][IO.Directory]::CreateDirectory($job)
$arg=@('-NoProfile','-File',"$repo/tools/Test-CurrentSuite.ps1",'-Game',$Game,'-Core',$LegacyCore)
if($ReuseBuild){$arg+='-ReuseBuild'}
& pwsh @arg |Out-Host
if($LASTEXITCODE){throw '接口检查未通过'}
& pwsh -NoProfile -File "$t/Export-ProbeTargets.ps1" -Game $Game -CecilPath "$LegacyCore/Mono.Cecil.dll" -OutputDir "$job/check" |Out-Host
if($LASTEXITCODE){throw '工坊目标检查未通过'}
$bridge="$job/api/BusCombat.GameEvents.dll"
& "$framework/IL2CPP/Build-GameEvents.ps1" -Game $Game -Work "$job/api"
& "$t/Build-GameplaySources.ps1" -Game $Game -Overlay $Overlay -Work "$job/game" -Bridge $bridge -EmbedAssets
$pc=& "$t/New-LocalBattleBuild.ps1" -Overlay $Overlay -Game $Game -Gameplay "$job/game" -Bridge $bridge -Check "$job/check"
[IO.File]::WriteAllText("$job/pc.txt",$pc)
$rules=& "$PSScriptRoot/Build-Rules.ps1" -Game $Game -Overlay $Overlay -Gameplay "$job/game" -Bridge $bridge -Pc $pc -Work "$job/rules"
& "$PSScriptRoot/New-Workshop.ps1" -Game $Game -Gameplay "$job/game" -Pc $pc -Rules $rules -Work "$job/pack" -PublishedOnly:$PublishedOnly |Out-Host
& "$PSScriptRoot/Test-Workshop.ps1" -Items "$job/pack/items" -Staging -PublishedOnly:$PublishedOnly |Out-Host
Write-Output "$job/pack/items"
