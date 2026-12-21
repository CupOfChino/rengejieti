#Requires -Version 7.2
param([string]$Game='E:\SteamLibrary\steamapps\common\Depersonalization',
 [string]$Code="$env:USERPROFILE\AppData\LocalLow\MeowNature\Depersonalization-Release\HotfixUpdate\code\pc",
 [string]$Output=(Join-Path $PSScriptRoot 'temp\build'),[switch]$CodeOnly,[switch]$Preview)
$ErrorActionPreference='Stop'
$repo=[IO.Path]::GetFullPath("$PSScriptRoot\..\..")
$sdk="$repo\tools-external\dotnet"
$api="$repo\tools-external\Depersonalization\UnityApi"
$aot="$Game\Depersonalization-Release_Data\StreamingAssets\HotfixBaseline\pc\aot_meta"
$compiler="$sdk\sdk\8.0.425\Roslyn\bincore\csc.dll"
$libs=@(
 foreach($n in 'mscorlib','netstandard','System','System.Core','UnityEngine.CoreModule','UnityEngine.ImageConversionModule','UnityEngine.UIModule','UnityEngine.UnityWebRequestWWWModule','UnityEngine.AssetBundleModule'){"$api\$n.dll"}
 foreach($n in 'MemoryPack.Core','Project.Plugins','UnityEngine.UI','UniTask','Unity.Netcode.Runtime','Sirenix.Serialization'){"$aot\$n.dll.bytes"}
 foreach($n in 'Project.Scripts.Runtime','Project.Data.Runtime'){"$Code\$n.dll.bytes"}
)
$Output=[IO.Path]::GetFullPath($ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($Output))
$viewer=Join-Path (Split-Path -Parent $Output) '双形态试演.html'
if($Preview -and (Test-Path -LiteralPath $viewer)){throw "预览已存在 $viewer"}
if(Test-Path -LiteralPath $Output){throw "请指定空的新输出目录 $Output"}
$null=New-Item -ItemType Directory -Path $Output -Force
[void][IO.Directory]::CreateDirectory("$PSScriptRoot\temp")
$prev=$env:TEMP,$env:TMP,$env:DOTNET_PROCESSOR_COUNT,$env:NODE_PATH
try{
 $env:TEMP=$env:TMP="$PSScriptRoot\temp"
 $env:DOTNET_PROCESSOR_COUNT=1
 $opt=@('-nologo','-target:library','-langversion:latest','-deterministic+','-optimize+','-parallel-','-nostdlib+')
 $opt+=$libs|ForEach-Object {"-r:$_"}
 & "$sdk\dotnet.exe" $compiler @opt "-out:$Output\RienInvestigator.dll" "$PSScriptRoot\RienInvestigator.cs" "$PSScriptRoot\Reception.cs"
 if($LASTEXITCODE){throw '模型代码编译失败'}
 Copy-Item -LiteralPath "$PSScriptRoot\mod.json" -Destination $Output
 if(!$CodeOnly){
  if(!$env:NODE_PATH){ $env:NODE_PATH="$env:USERPROFILE\.cache\codex-runtimes\codex-primary-runtime\dependencies\node\node_modules" }
  & node "$PSScriptRoot\frames.cjs" $Output
  if($LASTEXITCODE){throw '动作导出失败'}
  if($Preview){
   $page=[IO.File]::ReadAllText("$PSScriptRoot\试演模板.html")
   $base=[Uri]::EscapeDataString((Split-Path -Leaf $Output))
   $clips=[IO.File]::ReadAllText("$Output\animation.txt")
   [IO.File]::WriteAllText($viewer,$page.Replace('__BASE__',$base).Replace('__CLIPS__',$clips))
  }
 }
}finally{ $env:TEMP,$env:TMP,$env:DOTNET_PROCESSOR_COUNT,$env:NODE_PATH=$prev }
