param(
 [Parameter(Mandatory)][string]$Mod,
 [string]$Game='E:/SteamLibrary/steamapps/common/Depersonalization',
 [string]$Core='E:/SteamLibrary/steamapps/workshop/content/1477070/2925170762/BepInEx/core',
 [string]$UnityApi=$env:DEP_UNITY_API,
 [switch]$SummaryOnly,
 [string]$HotfixRoot
)
# 只做 API 编译检查。新版本的加载器与运行时验证独立进行，绝不把此处 DLL 装进游戏。
$ErrorActionPreference='Stop'
[Console]::OutputEncoding=$OutputEncoding=[Text.UTF8Encoding]::new($false)
$repo=Split-Path -Parent $PSScriptRoot
$mods=Join-Path $repo 'mods'
$names=@{'巴士战斗框架'='BusCombat';'多行动槽'='DuoActionSlot';'里恩'='RienPartner';'boss战 瓦伦希娜'='ValennaBattle'
 '自定义心'='XinEditor';'可视化攻击目标'='AttackTargetVisualizer';'跑团伙伴'='TableCompanions';'自定义播放战斗背景和BGM'='CustomBattleBg'}
$names['可视化攻击目标/experiments/斩击粒子']='LimbusSlashFx'
if(!$names[$Mod]){throw "未找到模组 $Mod"}
$dir=Join-Path $mods $Mod
$resolveCode="$mods/巴士战斗框架/IL2CPP/Resolve-GameCode.ps1"
$hot=& $resolveCode -Game $Game -HotfixRoot $HotfixRoot
$editor=& "$mods/巴士战斗框架/IL2CPP/Resolve-GameReferences.ps1" -Game $Game -UnityApi $UnityApi
$sdk="$repo/tools-external/dotnet"
if(!$UnityApi -and (Test-Path -LiteralPath "$editor/netstandard.dll")){$UnityApi=$editor}
if(!$UnityApi){
 # 只从同库 Mono 版 Unity 的 Managed 中找标准 API，不加载这些项目的脚本。
 $paths=Join-Path (Split-Path -Parent $Game) '*/*_Data/Managed/netstandard.dll'
 $candidate=Get-ChildItem -Path $paths -File -ErrorAction SilentlyContinue | Where-Object {
   $_.Length -lt 120000 -and [Reflection.AssemblyName]::GetAssemblyName($_.FullName).Version -eq [Version]'2.1.0.0' -and
   (Test-Path -LiteralPath "$($_.DirectoryName)/UnityEngine.CoreModule.dll")
 } | Select-Object -First 1
 if($candidate){$UnityApi=$candidate.DirectoryName}
}
if(!$UnityApi -or !(Test-Path -LiteralPath "$UnityApi/netstandard.dll")){
 throw '本机 AOT 备份不含标准库，请用 -UnityApi 指向 Unity 的完整 Managed 参考目录'
}
$job="$dir/temp/可直接删除/正式版接口检查"
$assembly=$names[$Mod]+'.dll'
$stage=Join-Path $job ([guid]::NewGuid().ToString('N'))
[void][IO.Directory]::CreateDirectory($stage)
$refs=@{}
foreach($base in $editor,$Core){
 foreach($f in Get-ChildItem -LiteralPath $base -Filter '*.dll' -File){
  if($f.Name -ne '0Harmony20.dll'){$refs[$f.Name]=$f.FullName}
 }
}
# IL2CPP 的编译备份裁剪了标准库。可指定完整 Unity API 引用目录，仅用于 csc 解析类型。
foreach($f in Get-ChildItem -LiteralPath $UnityApi -File -Filter '*.dll'){
 if($f.Name -match '^(mscorlib|netstandard|System(\..*)?|UnityEngine(\..*)?)\.dll$'){$refs[$f.Name]=$f.FullName}
}
$gameAssemblies=@{}
foreach($n in 'Project.Scripts.Runtime','Project.Data.Runtime','Project.ES3.Generated','Assembly-CSharp','RTSLTypeModel'){
 $refs["$n.dll"]="$hot/$n.dll.bytes"
 $gameAssemblies[$n]=(Get-FileHash -LiteralPath $refs["$n.dll"]).Hash
}
# 框架没有模组依赖，其余模组统一以前置为最早的编译依赖。
$dependencies=@()
if($Mod -notin '巴士战斗框架','可视化攻击目标/experiments/斩击粒子'){$dependencies+='巴士战斗框架'}
if($Mod -eq 'boss战 瓦伦希娜'){$dependencies+='自定义播放战斗背景和BGM'}
$dependencyHashes=@{}
foreach($dep in $dependencies){
 $file=$names[$dep]+'.dll'
 $newDep="$mods/$dep/temp/可直接删除/正式版接口检查/$file"
 if(!(Test-Path -LiteralPath $newDep)){throw "须先检查 $dep 以生成同版本的 $file"}
 $proof=Get-Content -LiteralPath "$(Split-Path -Parent $newDep)/编译依据.json" -Raw -Encoding utf8 | ConvertFrom-Json -AsHashtable
 foreach($n in $gameAssemblies.Keys){
  if(!$proof.GameAssemblies -or $proof.GameAssemblies[$n] -ne $gameAssemblies[$n]){throw "$dep 未按当前游戏程序集 $n 编译，请先检查该前置"}
 }
 $refs[$file]=$newDep
 $dependencyHashes[$dep]=(Get-FileHash -LiteralPath $newDep).Hash
 if($proof.Binary -ne $dependencyHashes[$dep]){throw "$dep 的编译产物已变更，请先检查该前置"}
}
$opts=@('-nologo','-nostdlib+','-langversion:latest','-target:library','-define:DEP_CURRENT','-optimize+','-deterministic+','-unsafe+','-parallel-',"-out:$stage/$assembly")
if($Mod -eq '自定义播放战斗背景和BGM'){$opts+='-define:CUSTOM_BATTLE_BG'}
$opts+=@($refs.Values|Sort-Object|ForEach-Object {"-r:$_"})
$sources=@(Get-ChildItem "$dir/src" -Filter '*.cs' -File|Sort-Object Name)
if($Mod -in '自定义心','自定义播放战斗背景和BGM'){
 $sources+=@(Get-Item -LiteralPath "$PSScriptRoot/shared/BuffPreview.cs","$PSScriptRoot/shared/BuffPreviewInfo.cs")
}
foreach($f in $sources){
 $text=[IO.File]::ReadAllText($f.FullName)
 $text=$text -creplace '\bBattleHelper\.(FightContent|IsInBattle|BattleCam)\b','CurrentGame.$1' -creplace '\bBattleHelper\b','CoreHelper'
 $text=$text -creplace '\b(UICharacter(?:SpecailSkill|MythicalItem|Trait)Info)Panel\b','$1Page' -creplace '\bEnterPhase\b','ServerEnterPhase'
 $text=$text -creplace '(Singleton<ResManager>\.Instance\??)\.(\w+Factory|GameAchievementList)\b','$1.Data.$2'
 [IO.File]::WriteAllText("$stage/$($f.Name)",$text,[Text.UTF8Encoding]::new($false))
 $opts+="$stage/$($f.Name)"
}
$opts+="$PSScriptRoot/CurrentGame.cs"
[IO.File]::WriteAllLines("$stage/compile.rsp",[string[]]($opts|ForEach-Object {'"'+$_+'"'}),[Text.UTF8Encoding]::new($false))
$limit=[Threading.Mutex]::new($false,'Local\Depersonalization_Current_API_Check')
$owned=$false
try{
 try{$owned=$limit.WaitOne(600000)}catch [Threading.AbandonedMutexException]{$owned=$true}
 if(!$owned){throw '其他模组仍在编译'}
 $env:DOTNET_PROCESSOR_COUNT='1'
 [Diagnostics.Process]::GetCurrentProcess().PriorityClass='BelowNormal'
 $output=@(& "$sdk/dotnet.exe" "$sdk/sdk/8.0.425/Roslyn/bincore/csc.dll" "@$stage/compile.rsp" 2>&1|ForEach-Object {$_.ToString().Replace($stage+'\','').Replace($stage+'/','') -replace '^.*[\\/][a-f0-9]{32}[\\/]',''})
 $code=$LASTEXITCODE
 [IO.File]::WriteAllLines("$job/检查.log",[string[]]$output,[Text.UTF8Encoding]::new($false))
 if(!$SummaryOnly){$output}
 if(!$code){
  [IO.File]::Copy("$stage/$assembly","$job/$assembly",$true)
  $record=[ordered]@{Mod=$Mod;Game=$gameAssemblies['Project.Scripts.Runtime'];GameAssemblies=$gameAssemblies
   Binary=(Get-FileHash -LiteralPath "$job/$assembly").Hash;Source=@{}}
  foreach($inputFile in @($sources.FullName)+@("$PSScriptRoot/CurrentGame.cs",$PSCommandPath,$resolveCode,"$mods/巴士战斗框架/IL2CPP/Resolve-GameReferences.ps1")){
   $record.Source[[IO.Path]::GetRelativePath($repo,$inputFile)]=(Get-FileHash -LiteralPath $inputFile).Hash
  }
  $record.Dependencies=$dependencyHashes
  [IO.File]::WriteAllText("$job/编译依据.json",($record|ConvertTo-Json -Depth 4),[Text.UTF8Encoding]::new($false))
 }
 "$Mod 编译退出码 $code，错误 $(@($output|Where-Object {$_ -match 'error CS'}).Count) 项，日志 $job/检查.log"
}finally{
 if($owned){$limit.ReleaseMutex()}
 $limit.Dispose()
}
exit $code
