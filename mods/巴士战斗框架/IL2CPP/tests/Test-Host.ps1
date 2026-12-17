#Requires -Version 7.2
param([Parameter(Mandatory)][string]$Overlay)
$ErrorActionPreference='Stop'
$env:DOTNET_PROCESSOR_COUNT=1
$dir=(Get-Item $PSScriptRoot).Parent.FullName
$repo=(Get-Item $dir).Parent.Parent.Parent.FullName
$sdk="$repo/tools-external/dotnet"
$work="$repo/mods/巴士战斗框架/temp/可直接删除/入口检查-$([guid]::NewGuid().ToString('N').Substring(0,8))"
[void][IO.Directory]::CreateDirectory($work)
Copy-Item -LiteralPath "$Overlay/BepInEx/plugins/Bus/BusCombat.Contracts.dll" -Destination $work
$refs=@(Get-ChildItem "$sdk/packs/Microsoft.NETCore.App.Ref/8.0.31/ref/net8.0" -Filter '*.dll' |ForEach-Object {"-r:$($_.FullName)"})
$refs+="-r:$work/BusCombat.Contracts.dll"
function Build-Case([string]$target,[string]$name,[string[]]$inputs){
    $opts=@('-nologo','-nostdlib+','-parallel-',"-target:$target","-out:$work/$name.dll")+$refs+$inputs
    [IO.File]::WriteAllLines("$work/$name.rsp",[string[]]($opts|ForEach-Object {'"'+$_+'"'}))
    & "$sdk/dotnet.exe" "$sdk/sdk/8.0.425/Roslyn/bincore/csc.dll" "@$work/$name.rsp"
    if($LASTEXITCODE){throw "编译失败 $name"}
}
@'
using System;
using System.IO;
using BusCombat.Runtime;
public sealed class Example : IBusModule
{
    string Name=>GetType().Assembly.GetName().Name.Split('.')[1];
    void Trace(string op)=>File.AppendAllText(Environment.GetEnvironmentVariable("BUS_TEST_TRACE"),op+Name+Environment.NewLine);
    public void Start(BusContext game){ Trace("+"); if(Name=="Broken") throw new InvalidOperationException(); }
    public void Dispose()=>Trace("-");
}
'@|Set-Content -LiteralPath "$work/Example.cs" -Encoding utf8
foreach($name in 'Broken','Base','Child','Damaged'){Build-Case 'library' "BusModule.$name" @("$work/Example.cs")}
Build-Case 'exe' 'HostChecks' @("$dir/ModuleHost.cs","$PSScriptRoot/HostChecks.cs")
[IO.File]::WriteAllText("$work/HostChecks.runtimeconfig.json",'{"runtimeOptions":{"tfm":"net8.0","framework":{"name":"Microsoft.NETCore.App","version":"8.0.31"}}}')
& "$sdk/dotnet.exe" "$work/HostChecks.dll" $work
if($LASTEXITCODE){throw "入口验证失败 $work"}
Write-Host $work
