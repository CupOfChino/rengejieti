#Requires -Version 7.2
param(
 [string]$Game='E:\SteamLibrary\steamapps\common\Depersonalization',
 [string]$Code,
 [string]$Output=(Join-Path $PSScriptRoot "本地包\BusCoop-0.7.0")
)
$ErrorActionPreference='Stop'
if(!$Code){$Code=& "$PSScriptRoot/../巴士战斗框架/IL2CPP/Resolve-GameCode.ps1" -Game $Game}
$repo=[IO.Path]::GetFullPath("$PSScriptRoot\..\..")
$sdk="$repo\tools-external\dotnet"
$api="$repo\tools-external\Depersonalization\UnityApi"
$aot="$Game\Depersonalization-Release_Data\StreamingAssets\HotfixBaseline\pc\aot_meta"
$compiler="$sdk\sdk\8.0.425\Roslyn\bincore\csc.dll"
$libs=@(
 foreach($n in 'mscorlib','netstandard','System','System.Core','UnityEngine.CoreModule','UnityEngine.AudioModule','UnityEngine.UIModule','UnityEngine.TextRenderingModule','UnityEngine.AnimationModule',
 'UnityEngine.UnityWebRequestModule','UnityEngine.UnityWebRequestTextureModule','UnityEngine.UnityWebRequestAudioModule',
 'UnityEngine.ImageConversionModule','UnityEngine.VideoModule','UnityEngine.AssetBundleModule'){"$api\$n.dll"}
 foreach($n in 'MemoryPack.Core','UnityEngine.UI','Project.Plugins','UniTask','Unity.Netcode.Runtime','Sirenix.Serialization','Newtonsoft.Json'){"$aot\$n.dll.bytes"}
 foreach($n in 'Project.Scripts.Runtime','Project.Data.Runtime'){"$Code\$n.dll.bytes"}
)
$Output=$ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($Output)
if(Test-Path -LiteralPath $Output){throw "请指定尚不存在的独立输出目录 $Output"}
foreach($file in $libs+@($compiler,"$sdk\dotnet.exe")){if(!(Test-Path -LiteralPath $file)){throw "缺少 $file"}}
$prev=$env:TEMP,$env:TMP,$env:DOTNET_PROCESSOR_COUNT
try{
 $env:TEMP=$env:TMP=[IO.Directory]::CreateDirectory("$PSScriptRoot\temp").FullName
 $env:DOTNET_PROCESSOR_COUNT='1'
 $sources=(Get-ChildItem -LiteralPath "$PSScriptRoot\src" -Filter '*.cs' -Recurse -File|Sort-Object FullName).FullName
 # 仅复用纯网格和样式。不要装载单机插件入口或装备补丁。
 $sources+=@("$repo\mods\可视化攻击目标\src\ArrowSpec.cs","$repo\mods\可视化攻击目标\src\ArrowGraphic.cs")
 # 里恩的纯武器规则无插件依赖。与单机共用一次实现。
 $sources+="$repo\mods\里恩\src\Rules.cs"
 # 复用动作、分镜与演出时间表，不装载单机战斗入口。
 $sources+=@("$repo\mods\里恩\src\RienMoves.cs","$repo\mods\里恩\src\RienFilm.cs","$repo\mods\boss战 瓦伦希娜\src\StrikeProfiles.cs")
 $sources+="$repo\mods\里恩\src\RienTiming.cs"
 $sources+="$repo\mods\巴士战斗框架\src\ReplayScope.cs"
 # 只复用心光的读帧、材质与挂载。素材随自定义心提供，不加载其单机入口。
 foreach($n in 'ShinSequence','ShinPlayer','ShinAttachment'){$sources+="$repo\mods\自定义心\src\$n.cs"}
 $opt=@('-nologo','-target:library','-langversion:latest','-define:BUS_COOP','-deterministic+','-optimize+','-parallel-','-nostdlib+','-warnaserror+')
 $opt+=$libs|ForEach-Object {"-r:$_"}
 [void][IO.Directory]::CreateDirectory($Output)
 & "$sdk\dotnet.exe" $compiler @opt "-out:$Output\BusCoop.dll" @sources
 if($LASTEXITCODE){throw '巴士联机补丁编译失败'}
 Copy-Item -LiteralPath "$PSScriptRoot\mod.json" -Destination $Output
 "联机补丁独立输出到 $Output"
}finally{$env:TEMP,$env:TMP,$env:DOTNET_PROCESSOR_COUNT=$prev}
