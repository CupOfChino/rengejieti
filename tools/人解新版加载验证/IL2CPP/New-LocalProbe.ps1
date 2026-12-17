#Requires -Version 7.2
# 只构建验证用的 BepInEx 目录，不安装到游戏或工坊。用 pwsh -File 启动。
param(
    [Parameter(Mandatory,ParameterSetName='New')][string]$Zip,
    [Parameter(Mandatory,ParameterSetName='Reuse')][string]$RuntimeDirectory,
    [string]$Game='E:/SteamLibrary/steamapps/common/Depersonalization',
    [string]$CecilPath
)
$ErrorActionPreference='Stop'
[Console]::OutputEncoding=$OutputEncoding=[Text.UTF8Encoding]::new($false)
[Diagnostics.Process]::GetCurrentProcess().PriorityClass='BelowNormal'
$env:DOTNET_PROCESSOR_COUNT='1'
$test=$PSScriptRoot
$repo=(Get-Item $test).Parent.Parent.Parent.FullName
$sdk="$repo/tools-external/dotnet"
$dotnet="$sdk/dotnet.exe"
$compiler="$sdk/sdk/8.0.425/Roslyn/bincore/csc.dll"
if($RuntimeDirectory){
    $lab=(Get-Item -LiteralPath $RuntimeDirectory).FullName
    $parent=(Get-Item -LiteralPath "$repo/mods/巴士战斗框架/temp/可直接删除").FullName
    if([IO.Path]::GetDirectoryName($lab) -ne $parent -or
       [IO.Path]::GetFileName($lab) -notmatch '^巴士运行时-[a-f0-9]{8}$' -or
       !(Test-Path -LiteralPath "$lab/build/BusCombat.GameEvents.dll") -or
       (Test-Path -LiteralPath "$lab/check")){throw '请使用新建且未装探针的巴士临时运行时'}
}else{
    $lab=& "$repo/mods/巴士战斗框架/IL2CPP/New-BusRuntime.ps1" -Zip $Zip -Game $Game | Select-Object -Last 1
}
$job="$lab/build"
$client="$lab/overlay"
$inter="$client/BepInEx/interop"
if(!$CecilPath){$CecilPath="$client/BepInEx/core/Mono.Cecil.dll"}
& "$test/Export-ProbeTargets.ps1" -OutputDir "$lab/check" -Game $Game -CecilPath $CecilPath
Copy-Item -LiteralPath "$lab/check/targets.tsv" -Destination "$client/BepInEx/targets.tsv"
# 提取当前源码中的三个无副作用表达式。若改为多语句实现，停止并手动检查。
function Read-RuleExpression([string]$Path,[string]$Name){
    $text=[IO.File]::ReadAllText($Path)
    $found=[regex]::Matches($text,"static bool $Name\(EDiceResult [^)]+\)\s*=>[^;{}]+;")
    if($found.Count -ne 1){throw "需重新核对 $Path / $Name"}
    $found[0].Value
}
$bus=Read-RuleExpression "$repo/mods/巴士战斗框架/src/SkillRules.cs" 'Holds'
$pass=Read-RuleExpression "$repo/mods/里恩/src/RienActions.cs" 'Pass'
$holds=Read-RuleExpression "$repo/mods/里恩/src/RienCounter.cs" 'Holds'
$rulesFile="$job/Rules.cs"
[IO.File]::WriteAllText($rulesFile,@"
using System;
internal static class BusSample { internal $bus }
internal static class RienSample {
    $pass
    $holds
    internal static bool Check(EDiceResult defence,EDiceResult attack) => Holds(defence,attack);
}
"@)
$dst="$client/BepInEx/plugins";[void][IO.Directory]::CreateDirectory($dst)
$libs=@(Get-ChildItem "$client/dotnet" -File -Filter '*.dll'|ForEach-Object {try{[void][Reflection.AssemblyName]::GetAssemblyName($_.FullName);$_.FullName}catch{}})
$libs+=@('0Harmony.dll','BepInEx.Core.dll','BepInEx.Unity.IL2CPP.dll','Il2CppInterop.Runtime.dll'|ForEach-Object {"$client/BepInEx/core/$_"})
$libs+=@("$dst/Bus/BusCombat.Contracts.dll","$dst/Bus/BusCombat.Runtime.dll","$inter/UnityEngine.CoreModule.dll","$inter/Il2Cppmscorlib.dll")
$opts=@('-nologo','-target:library','-unsafe+','-optimize+','-langversion:latest','-parallel-','-nostdlib+',"-out:$dst/LocalBattleProbe.dll")
$opts+=@($libs|ForEach-Object {"-r:$_"}); $opts+=@("$test/LocalBattleProbe.cs","$test/LoadedBattleApi.cs","$test/DiceCheck.cs",$rulesFile)
$rsp=Join-Path $lab ("probe-"+[Guid]::NewGuid().ToString('N')+".rsp")
[io.file]::WriteAllLines($rsp,[string[]]($opts|ForEach-Object {'"'+$_+'"'}),[Text.UTF8Encoding]::new($false))
& $dotnet $compiler "@$rsp"
if($LASTEXITCODE){throw '编译未通过'};"测试插件字节数 $((Get-Item "$dst/LocalBattleProbe.dll").Length)"
$root="$client/BepInEx"
[io.file]::WriteAllText("$root/run-probe.once","Isolated test only.")
Write-Host "验证包 $lab"
Write-Output $lab
