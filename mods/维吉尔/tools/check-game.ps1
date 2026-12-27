#Requires -Version 7.2
# 只读正式版候选引用并编译本模组。不安装，不写框架或发布目录。
[CmdletBinding()]
param([Parameter(Mandatory)][string]$Candidate,
      [Parameter(Mandatory)][string]$Managed,
      [Parameter(Mandatory)][string]$Output,
      [string]$Game='E:/SteamLibrary/steamapps/common/Depersonalization')
$ErrorActionPreference='Stop'
$mod=(Get-Item -LiteralPath "$PSScriptRoot/..").FullName
$repo=(Get-Item -LiteralPath "$mod/../..").FullName
$hot=& "$repo/mods/巴士战斗框架/IL2CPP/Resolve-GameCode.ps1" -Game $Game
$sdk="$repo/tools-external/dotnet"
$api="$repo/tools-external/Depersonalization/UnityApi"
$refs=@{}
foreach($file in Get-ChildItem -LiteralPath $Managed -File -Filter '*.dll'){
 if($file.BaseName -notmatch '^(BepInEx|0Harmony|Harmony|MonoMod|Mono.Cecil|BusCombat|Il2CppInterop)'){$refs[$file.BaseName]=$file.FullName}
}
foreach($file in Get-ChildItem -LiteralPath $api -File -Filter '*.dll'){
 if($file.BaseName -match '^(mscorlib|netstandard|System(\..*)?)$'){$refs[$file.BaseName]=$file.FullName}
}
foreach($name in 'Project.Scripts.Runtime','Project.Data.Runtime','Project.ES3.Generated','Assembly-CSharp','RTSLTypeModel'){
 $refs[$name]="$hot/$name.dll.bytes"
}
foreach($name in 'BusCombat','BusCombat.GameEvents'){
 $refs[$name]="$Candidate/pack/items/3854908953/Bus/$name.dll.bytes"
}
$dir=(New-Item -ItemType Directory -Path $Output).FullName
$argsList=@('-nologo','-nostdlib+','-target:library','-langversion:latest','-parallel-','-optimize+','-define:DEP_CURRENT;BUS_GAMEPLAY',"-out:$dir/Vergil945.dll")
foreach($ref in $refs.Values){$argsList+="-r:$((Resolve-Path -LiteralPath $ref).ProviderPath)"}
$argsList+="$repo/tools/CurrentGame.cs"
$argsList+=(Get-ChildItem -LiteralPath "$mod/src" -File -Filter '*.cs').FullName
$argsList+='-define:BUS_GUIDE_SHIN'
$argsList+=@(& "$repo/tools/shared/GuideShin.ps1" | ForEach-Object FullName)
$argsList|ForEach-Object {'"'+$_+'"'}|Set-Content -LiteralPath "$dir/game.rsp" -Encoding utf8NoBOM
& "$sdk/dotnet.exe" "$sdk/sdk/8.0.425/Roslyn/bincore/csc.dll" "@$dir/game.rsp"
if($LASTEXITCODE){throw '维吉尔业务代码编译未通过'}
Write-Host "编译通过 $dir/Vergil945.dll"
