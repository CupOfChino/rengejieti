#Requires -Version 7.2
# 引用游戏自己的公开类型。只编译巴士和已指定的模块源码，不复制任何游戏 DLL。
param(
    [Parameter(Mandatory)][string]$Game,
    [Parameter(Mandatory)][string]$Work,
    [string]$Name='BusCombat.GameEvents',
    [string[]]$Source,
    [string]$Contracts,
    [string]$WorkshopCatalog
)
$ErrorActionPreference='Stop'
$repo=(Get-Item $PSScriptRoot).Parent.Parent.Parent.FullName
$sdk="$repo/tools-external/dotnet"
$managed=& "$PSScriptRoot/Resolve-GameReferences.ps1" -Game $Game
$hot=& "$PSScriptRoot/Resolve-GameCode.ps1" -Game $Game
[void][IO.Directory]::CreateDirectory($Work)
if($Name -eq 'BusCombat.GameEvents'){
    $Source=@("$PSScriptRoot/GameEvents.cs","$PSScriptRoot/BattleContacts.cs","$PSScriptRoot/../src/BattleInspection.cs")
    $Source+=@('HookRegistry','LegacyHost','LegacyInstructions','LegacyReflection','LegacyPatches','LocalPlugins' | ForEach-Object {"$PSScriptRoot/Gameplay/$_.cs"})
    $Source+="$PSScriptRoot/Gameplay/GameplayResources.cs"
    $Source+="$PSScriptRoot/Gameplay/InterludeWork.cs"
    $Source+="$PSScriptRoot/Gameplay/LocalTransforms.cs"
    if($WorkshopCatalog){
        $Source=@($Source|Where-Object {$_ -notlike '*/LocalPlugins.cs'})
        $Source+=@("$PSScriptRoot/Workshop/WorkshopPlugins.cs","$PSScriptRoot/Workshop/BattleRules.cs",
                   "$PSScriptRoot/Workshop/StoryBank.cs",$WorkshopCatalog)
    }
}elseif($Name -cnotmatch '^BusBattle\.[A-Za-z][A-Za-z0-9_]{0,63}$' -or !$Source -or !$Contracts){
    throw '战斗模块需指定 BusBattle.Id、源码和游戏侧契约 DLL'
}
$out="$Work/$Name.dll"
if(Test-Path -LiteralPath $out){throw "已有 $out，请使用空的构建目录"}
$opts=@('-nologo','-nostdlib+','-target:library','-langversion:latest','-parallel-','-optimize+','-deterministic+','-define:BUS_GAME_EVENTS',"-out:$out")
if($WorkshopCatalog){$opts+=@('-define:BUS_WORKSHOP','-unsafe+')}
foreach($ref in 'netstandard','mscorlib','System','System.Core'){
    $opts+="-r:$sdk/packs/NETStandard.Library.Ref/2.1.0/ref/netstandard2.1/$ref.dll"
}
foreach($ref in 'UniTask','Project.Plugins','Sirenix.Serialization','UnityEngine.CoreModule','UnityEngine.UI','UnityEngine.InputLegacyModule','UnityEngine.UIModule','Unity.Cinemachine'){
    $opts+="-r:$managed/$ref.dll"
}
$opts+=@("-r:$hot/Project.Data.Runtime.dll.bytes","-r:$hot/Project.Scripts.Runtime.dll.bytes")
if($Name -eq 'BusBattle.StartupCheck'){$opts+="-r:$managed/UnityEngine.AudioModule.dll"}
if($Contracts){$opts+="-r:$Contracts"}
$opts+=$Source
$rsp="$Work/$Name.rsp"
[IO.File]::WriteAllLines($rsp,[string[]]($opts|ForEach-Object {'"'+$_+'"'}))
& "$sdk/dotnet.exe" "$sdk/sdk/8.0.425/Roslyn/bincore/csc.dll" "@$rsp" | Out-Host
if($LASTEXITCODE){throw "$Name 编译失败"}
