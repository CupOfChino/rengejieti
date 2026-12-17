#Requires -Version 7.2
# 输入为已解压并完成互操作生成的 BepInEx 6 暂存目录。游戏侧事件库嵌入运行时，不单独部署。
param([Parameter(Mandatory)][string]$Overlay,[Parameter(Mandatory)][string]$Work,[string]$Output,
      [string]$Game='E:/SteamLibrary/steamapps/common/Depersonalization')
$ErrorActionPreference='Stop'
$src=$PSScriptRoot
$repo=(Get-Item $src).Parent.Parent.Parent.FullName
$dotnet="$repo/tools-external/dotnet/dotnet.exe"
$compiler="$repo/tools-external/dotnet/sdk/8.0.425/Roslyn/bincore/csc.dll"
$root="$Overlay/BepInEx"
$dst=if($Output){$Output}else{"$root/plugins/Bus"}
[void][io.directory]::CreateDirectory($Work)
[void][io.directory]::CreateDirectory($dst)
$libs=@(Get-ChildItem "$Overlay/dotnet" -Filter '*.dll' -File|ForEach-Object {
    try{[void][Reflection.AssemblyName]::GetAssemblyName($_.FullName);$_.FullName}catch [BadImageFormatException]{}
})
function Build-BusAssembly([string]$name,[string[]]$sources,[string[]]$refs){
    $out="$dst/$name.dll"
    if(Test-Path -LiteralPath $out){throw "请使用空的构建目录，已有 $out"}
    $options=@('-nologo','-nostdlib+','-target:library','-langversion:latest','-parallel-','-optimize+','-deterministic+',"-out:$out")
    if($name -eq 'BusCombat.Runtime'){
        $options+='-unsafe+'
        $options+="-resource:$Work/BusCombat.GameEvents.dll,BusCombat.GameEvents.dll"
        # 可选的本机朗读适配。只编译读取代码，既不打包音频，也不要求安装其他模组。
        $voice="$repo/mods/里恩/src/LocalStoryVoice.cs"
        if(Test-Path -LiteralPath $voice){$options+=@('-define:BUS_HOST_VOICE',$voice)}
    }
    if($name -eq 'BusCombat.Contracts'){
        $options+="-r:$repo/tools-external/dotnet/packs/NETStandard.Library.Ref/2.1.0/ref/netstandard2.1/netstandard.dll"
    }else{
        $options+=@(($libs+$refs)|ForEach-Object {"-r:$_"})
    }
    $options+=@($sources|ForEach-Object {"$src/$_.cs"})
    $rsp="$Work/$name.rsp"
    [io.file]::WriteAllLines($rsp,[string[]]($options|ForEach-Object {'"'+$_+'"'}))
    & $dotnet $compiler "@$rsp" | Out-Host
    if($LASTEXITCODE){throw "$name 编译失败"}
}
& "$src/Build-GameEvents.ps1" -Game $Game -Work $Work
Build-BusAssembly 'BusCombat.Contracts' @('BusContracts') @()
Build-BusAssembly 'BusCombat.Runtime' @('BusRuntime','ModuleHost','GameMetadata','GameBridge','LocalBuild') @(
    "$root/core/0Harmony.dll","$root/interop/Project.Boot.AOT.dll",
    "$dst/BusCombat.Contracts.dll","$root/core/BepInEx.Core.dll","$root/core/BepInEx.Unity.IL2CPP.dll",
    "$root/core/Il2CppInterop.Runtime.dll","$root/interop/Il2Cppmscorlib.dll","$root/interop/UnityEngine.CoreModule.dll"
)
