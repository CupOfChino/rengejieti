#requires -Version 7.2
param([Parameter(Mandatory)][string]$Game,[string]$HostFile,[Parameter(Mandatory)][string]$Work,[string]$Marker)
$ErrorActionPreference='Stop'
$il=(Get-Item $PSScriptRoot).Parent.FullName
$repo=(Get-Item $il).Parent.Parent.Parent.FullName
$sdk="$repo/tools-external/dotnet"
$r=& "$il/Resolve-GameReferences.ps1" -Game $Game
$Work=$ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($Work)
if(!$Work.StartsWith("$repo\mods\巴士战斗框架\temp\",[StringComparison]::OrdinalIgnoreCase) -or (Test-Path $Work)){throw '需要新临时目录'}
[void][IO.Directory]::CreateDirectory($Work)
$hot=& "$il/Resolve-GameCode.ps1" -Game $Game
$ref=@('mscorlib','netstandard','System','System.Core','UnityEngine.CoreModule'|ForEach-Object {"-r:$r/$_.dll"})
$ref+="-r:$hot/Project.Scripts.Runtime.dll.bytes"
if($Marker){
    if($Marker -cnotmatch '^[A-Za-z][A-Za-z0-9]*$' -or $HostFile){throw '子模组入口身份异常'}
    $name="BusEnable.$Marker"
}else{
    $name="BusCombat.Loader"
    $sha=(Get-FileHash -LiteralPath $HostFile).Hash
    [IO.File]::WriteAllText("$Work/Identity.cs",'internal static class BuildIdentity{internal const string Expected="'+$sha+'";}')
    $ref+=@('-define:BUS_FRAMEWORK',"$Work/Identity.cs")
}
& "$sdk/dotnet.exe" "$sdk/sdk/8.0.425/Roslyn/bincore/csc.dll" -nologo -target:library -deterministic+ -optimize+ -parallel- -nostdlib+ @ref "-out:$Work/$name.dll" "$PSScriptRoot/Bootstrap.cs"
if($LASTEXITCODE){throw "官方工坊入口编译失败 $name"}
