#Requires -Version 7.2
# 只把已经验证过的八个游戏侧模组打包到巴士 temp 或独立验证副本，不改游戏和工坊。
param([Parameter(Mandatory)][string]$Overlay,[Parameter(Mandatory)][string]$Assemblies,
    [Parameter(Mandatory)][string]$Pc,[Parameter(Mandatory)][string]$Output,
    [string]$Game='E:/SteamLibrary/steamapps/common/Depersonalization')
$ErrorActionPreference='Stop'
$repo=(Get-Item -LiteralPath $PSScriptRoot).Parent.Parent.Parent.FullName
$loc=[IO.Path]::GetFullPath($ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($Output))
$allowed=@("$repo\mods\巴士战斗框架\temp\",((Get-Item -LiteralPath $Game).FullName+"\本地Mod测试\temp\可直接删除\"))
if(!(($allowed|Where-Object {$loc.StartsWith($_,[StringComparison]::OrdinalIgnoreCase)})) -or
   [IO.Path]::GetFileName($loc) -cne 'BusLocal'){throw "拒绝写入 $loc"}
for($d=[IO.DirectoryInfo]::new($loc);$d;$d=$d.Parent){
    if($d.LinkTarget -or ($d.Exists -and $d.Attributes -band [IO.FileAttributes]::ReparsePoint)){throw '不允许通过链接写入'}
}
$patched=Join-Path (Split-Path -Parent $pc) 'patched-mods'
$inputs=Get-Content -LiteralPath (Join-Path (Split-Path -Parent $pc) 'gameplay-inputs.txt')
$expected=foreach($name in 'BusCombat','DuoActionSlot','AttackTargetVisualizer','XinEditor','TableCompanions','CustomBattleBg','ValennaBattle','RienPartner'){
    $name+" "+(Get-FileHash -LiteralPath "$Assemblies/$name.dll").Hash+" "+(Get-FileHash -LiteralPath "$Assemblies/$name.assets").Hash
}
if(Compare-Object $inputs $expected -CaseSensitive){throw '玩法代码或素材来自另一轮构建，请重新生成战斗回调'}
foreach($source in $pc,$patched){
    if((Get-Item -LiteralPath "$source/skipped.tsv").Length){throw '回调清单不完整'}
}
$sourceCode=& "$repo/mods/巴士战斗框架/IL2CPP/Resolve-GameCode.ps1" -Game $Game
$hashes=@(Get-Content -LiteralPath "$pc/runtime.txt")
if($hashes.Count -ne 5 -or !(Test-Path -LiteralPath "$pc/transformed.tsv")){throw '不完整的本地战斗构建'}
foreach($line in $hashes){
    $fields=$line.Split(' ')
    if($fields.Count -ne 3 -or $fields[0] -notmatch '^[A-Za-z0-9.-]+\.dll\.bytes$' -or
       (Get-FileHash -LiteralPath "$sourceCode/$($fields[0])").Hash -ne $fields[1] -or
       (Get-FileHash -LiteralPath "$pc/$($fields[0])").Hash -ne $fields[2]){throw '实际游戏代码已变更或副本损坏'}
}
if(Test-Path -LiteralPath $loc){throw "输出已存在 $loc"}
[void][IO.Directory]::CreateDirectory($loc)
Copy-Item -LiteralPath $pc -Destination $loc -Recurse
Get-ChildItem -LiteralPath $assemblies -Filter '*.assets'|ForEach-Object {Copy-Item -LiteralPath $_.FullName -Destination $loc}

[void][Reflection.Assembly]::LoadFrom("$Overlay/BepInEx/core/Mono.Cecil.dll")
$map=[ordered]@{BusCombat='巴士战斗框架';DuoActionSlot='多行动槽';AttackTargetVisualizer='可视化攻击目标';XinEditor='自定义心';TableCompanions='跑团伙伴';CustomBattleBg='自定义播放战斗背景和BGM';ValennaBattle='boss战 瓦伦希娜';RienPartner='里恩'}
$rows=foreach($id in $map.Keys){
 if(!(Test-Path -LiteralPath "$loc/$id.assets")){throw "缺少 $id 的资源包"}
 $f=Join-Path $assemblies "$id.dll"
 if(Test-Path -LiteralPath "$patched/$id.dll"){$f="$patched/$id.dll";Copy-Item -LiteralPath "$patched/$id.tsv" -Destination $loc}
 $m=[Mono.Cecil.ModuleDefinition]::ReadModule($f)
 $type=($m.Types|Where-Object {$_.BaseType -and $_.BaseType.Name -eq 'BaseUnityPlugin'}).FullName
 $m.Dispose()
 if(!$type){throw $id}
 $dest=Join-Path $loc "$id.dll.bytes"
 [IO.File]::Copy($f,$dest,$false)
 $hash=(Get-FileHash -LiteralPath $dest).Hash
 @($id,$hash,$type,(Join-Path $repo "mods/$($map[$id])/plugins/$id.dll")) -join [char]9
}
[IO.File]::WriteAllLines("$loc/gameplay.tsv",[string[]]$rows)

if($loc.StartsWith($allowed[1],[StringComparison]::OrdinalIgnoreCase) -and
   $loc.EndsWith('\BepInEx\BusLocal',[StringComparison]::OrdinalIgnoreCase)){
    $trial=[IO.Directory]::GetParent($loc).Parent.FullName
    $null=& "$PSScriptRoot/Sync-LocalBaseline.ps1" -Trial $trial -Game $Game -Apply
}
Write-Output $loc
