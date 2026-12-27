#Requires -Version 7.2
# 仅供独立测试副本。所有游戏文件都是构建输入，不向游戏、存档或热更路径写入。
param([Parameter(Mandatory)][string]$Overlay,[Parameter(Mandatory)][string]$Check,
    [Parameter(Mandatory)][string]$Gameplay,
    [string]$Bridge,
    [switch]$WithVergil945,
    [string]$TransformList="$PSScriptRoot/Transforms-78.txt",
    [string]$Game='E:/SteamLibrary/steamapps/common/Depersonalization')
$ErrorActionPreference='Stop'
$env:DOTNET_PROCESSOR_COUNT='1'
$repo=(Get-Item -LiteralPath $PSScriptRoot).Parent.Parent.Parent.FullName
$bus="$repo/mods/巴士战斗框架/IL2CPP"
$code=& "$bus/Resolve-GameCode.ps1" -Game $Game
$gameRuntime="$code/Project.Scripts.Runtime.dll.bytes"
$managed=& "$bus/Resolve-GameReferences.ps1" -Game $Game
$inputs=Get-Content -LiteralPath "$Check/targets.tsv"
if(!($inputs|Where-Object {$_ -like 'Project.Scripts.Runtime.dll*'})){throw '无已核对目标'}
$work="$repo/mods/巴士战斗框架/temp/可直接删除/单机试编-$([Guid]::NewGuid().ToString('N').Substring(0,10))"
[void][IO.Directory]::CreateDirectory($work)
$sdk="$repo/tools-external/dotnet"
$cecil="$Overlay/BepInEx/core/Mono.Cecil.dll"
if($Bridge){
    $converted=& "$PSScriptRoot/Build-Transforms.ps1" -Mods $Gameplay -Bridge $Bridge -Code $code -Managed $managed -Log $TransformList -Cecil $cecil -Work "$work/transformed"
    foreach($file in Get-ChildItem -LiteralPath $code -Filter '*.dll.bytes'){
        if($file.Name -ne 'Project.Scripts.Runtime.dll.bytes'){[IO.File]::Copy($file.FullName,"$converted/$($file.Name)",$false)}
    }
    $gameRuntime="$converted/Project.Scripts.Runtime.dll.bytes"
}
$refs=Get-ChildItem -LiteralPath "$sdk/packs/Microsoft.NETCore.App.Ref/8.0.31/ref/net8.0" -Filter '*.dll'|ForEach-Object {"-r:$($_.FullName)"}
Copy-Item -LiteralPath $cecil -Destination $work
$opt=@('-nologo','-langversion:latest','-optimize+','-parallel-','-target:exe','-nostdlib+',"-out:$work/Build-CallSites.dll","-r:$cecil")+$refs+@("$bus/Gameplay/Build-CallSites.cs")
[IO.File]::WriteAllLines("$work/compiler.rsp",[string[]]($opt|ForEach-Object{'"'+$_+'"'}))
& "$sdk/dotnet.exe" "$sdk/sdk/8.0.425/Roslyn/bincore/csc.dll" "@$work/compiler.rsp" |Out-Host
if($LASTEXITCODE){throw '回调构建器编译失败'}
[IO.File]::WriteAllText("$work/Build-CallSites.runtimeconfig.json",'{"runtimeOptions":{"tfm":"net8.0","framework":{"name":"Microsoft.NETCore.App","version":"8.0.31"},"configProperties":{"System.GC.Server":false}}}')
& "$sdk/dotnet.exe" "$work/Build-CallSites.dll" $gameRuntime "$Check/targets.tsv" "$work/pc" $managed $Gameplay |Out-Host
if($LASTEXITCODE){throw '生成独立游戏侧构建失败'}
if($Bridge){
    foreach($leaf in 'transforms.tsv','transformed.tsv'){
        [IO.File]::Copy("$converted/$leaf","$work/pc/$leaf",$false)
    }
}
if((Get-Item -LiteralPath "$work/pc/skipped.tsv").Length -ne 0){throw "有未支持目标，检查 $work/pc/skipped.tsv"}
if((Get-Item -LiteralPath "$work/patched-mods/skipped.tsv").Length -ne 0){throw "模组联动不完整，检查 $work/patched-mods/skipped.tsv"}
$hashes=foreach($file in Get-ChildItem -LiteralPath $code -Filter '*.dll.bytes'){
    $dst="$work/pc/$($file.Name)"
    if($file.Name -ne 'Project.Scripts.Runtime.dll.bytes'){[IO.File]::Copy($file.FullName,$dst,$false)}
    $file.Name+" "+(Get-FileHash -LiteralPath $file.FullName).Hash+" "+(Get-FileHash -LiteralPath $dst).Hash
}
[IO.File]::WriteAllLines("$work/pc/runtime.txt",[string[]]$hashes)
# 三个未改写的模组在打包时仍从 Gameplay 读取，记录全部输入，避免连续两轮构建混用目录。
$names=@('BusCombat','DuoActionSlot','AttackTargetVisualizer','XinEditor','TableCompanions','CustomBattleBg','ValennaBattle','RienPartner')
if($WithVergil945){$names+='Vergil945'}
$inputs=foreach($name in $names){
    $name+" "+(Get-FileHash -LiteralPath "$Gameplay/$name.dll").Hash+" "+(Get-FileHash -LiteralPath "$Gameplay/$name.assets").Hash
}
[IO.File]::WriteAllLines("$work/gameplay-inputs.txt",[string[]]$inputs)
Write-Output "$work/pc"
