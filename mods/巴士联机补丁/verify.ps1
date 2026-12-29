#Requires -Version 7.2
# 在单独的 pwsh 进程运行。只编译本目录，不启动游戏、不访问玩家存档。
param(
 [string]$Game='E:\SteamLibrary\steamapps\common\Depersonalization',
 [string]$Code,
 [string]$WorkshopRoot,
 [string]$Package=(Join-Path $PSScriptRoot '本地包\BusCoop-0.7.0')
)
$ErrorActionPreference='Stop'
if(!$Code){$Code=& "$PSScriptRoot/../巴士战斗框架/IL2CPP/Resolve-GameCode.ps1" -Game $Game}
$Package=$ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($Package)
$temp=(Join-Path $PSScriptRoot ('temp/可直接删除/验证-'+[guid]::NewGuid().ToString('N')))
$old=$env:TEMP,$env:TMP,$env:DOTNET_PROCESSOR_COUNT
try{
 $env:TEMP=$env:TMP=[IO.Directory]::CreateDirectory($temp).FullName
 $env:DOTNET_PROCESSOR_COUNT='1'
 if(!(Test-Path -LiteralPath $Package)){
   & "$PSScriptRoot/build.ps1" -Game $Game -Code $Code -Output $Package
 }else{
   $rebuild=Join-Path $temp ("对照-"+[guid]::NewGuid().ToString('N'))
   & "$PSScriptRoot/build.ps1" -Game $Game -Code $Code -Output $rebuild
   foreach($file in 'BusCoop.dll','mod.json'){
     if((Get-FileHash -LiteralPath "$Package/$file").Hash -ne (Get-FileHash -LiteralPath "$rebuild/$file").Hash){
       throw "候选和当前源码不一致 $file，请换用新输出目录"
     }
   }
 }
 $extra=@{}
 if($WorkshopRoot){$extra.WorkshopRoot=$WorkshopRoot}
 & pwsh -NoProfile -File "$PSScriptRoot/tests/CheckLoader.ps1" -Game $Game -Code $Code -Package $Package @extra
 if($LASTEXITCODE){throw '官方加载入口验证失败'}
 & pwsh -NoProfile -File "$PSScriptRoot/tests/Playback/Verify.ps1"
 if($LASTEXITCODE){throw '播放控制验证失败'}
 # 测试进程用同一组源码和内存通信替身运行游戏循环，避免加载 Unity 客户端。
 $paths=(Get-ChildItem -LiteralPath "$PSScriptRoot/src","$PSScriptRoot/tests" -Filter '*.cs' -File).FullName
 foreach($unit in 'Presentation','BattleHooks','Combat','Hearts','Contributions','Party','PartyMenu','Strikes','Slots','SlotHooks','SlotInput','Kits','KitLookup','Traits','StatusRules'){
   $paths += Join-Path $PSScriptRoot "src/Live/$unit.cs"
 }
 $paths+=Join-Path $PSScriptRoot "../里恩/src/Rules.cs"
 $paths+=Join-Path $PSScriptRoot "../巴士战斗框架/src/ReplayScope.cs"
 $paths+=Join-Path $PSScriptRoot "src/Live/ReplayHooks.cs"
 $paths+=Join-Path $PSScriptRoot "src/Live/Reactions.cs"
 $paths+=Join-Path $PSScriptRoot "src/Live/Supplies.cs"
 Add-Type -Path $paths
 $count=[Scenarios]::Run("$PSScriptRoot/tests/fixtures")
 "联机框架离线断言通过 $count 项，未进行真实多人连接。"
}finally{$env:TEMP,$env:TMP,$env:DOTNET_PROCESSOR_COUNT=$old}
