#Requires -Version 7.2
# 仅限本机。保持正式模组清单与其他订阅不动，试战挂载在框架目录内。
param([Parameter(Mandatory)][string]$Candidate,[switch]$Apply)
$ErrorActionPreference='Stop'
$env:DOTNET_PROCESSOR_COUNT='1'
[Diagnostics.Process]::GetCurrentProcess().PriorityClass='BelowNormal'
$bus=(Get-Item "$PSScriptRoot/..").FullName
$job=(Get-Item -LiteralPath $Candidate).FullName
if((Split-Path $job -Parent) -ine "$bus\temp" -or (Split-Path $job -Leaf) -notmatch '^维吉尔开发候选-([a-f0-9]{10})$'){throw '请指定框架生成的维吉尔开发候选'}
$key=$Matches[1]
$game='E:\SteamLibrary\steamapps\common\Depersonalization'
$wk='E:\SteamLibrary\steamapps\workshop\content\1477070'
$root="$wk\3854908953"
$items="$job\pack\items"
$vg="$items\ttrpg.vergil945"
$stage="$bus\temp\实战拼点\装配-$([guid]::NewGuid().ToString('N').Substring(0,8))"
$backup="$bus\temp\拼点试战还原-$key"
$il="$bus\IL2CPP"
$sdk=(Get-Item "$bus/../../tools-external/dotnet").FullName
if(Test-Path -LiteralPath "$root/Bus/ClashTrial"){throw '已有试战，请先还原'}
if($Apply -and (Test-Path -LiteralPath $backup)){throw "请保留原有还原包，勿覆盖 $backup"}
if(Get-Process -Name 'Depersonalization*' -ErrorAction SilentlyContinue){throw '请先退出游戏'}
if((Get-Content "$root/mod.json" -Raw|ConvertFrom-Json).id -cne 'cupofchino.BusCombat'){throw '框架安装位置不匹配'}
Add-Type -Path "$job/rules/Mono.Cecil.dll"
. "$il/Workshop/Hotfix.Runtime.ps1"
$catalog=Read-BusCatalog $items -WithVergil945
$current=Read-HotfixState $game "$env:USERPROFILE/AppData/LocalLow/MeowNature/Depersonalization-Release/HotfixUpdate"
Test-BusCatalog $items $catalog $current -WithVergil945
foreach($id in $catalog.Modules.Keys){
    if($id -in '3854908953','ttrpg.vergil945'){continue}
    $name,$number,$entry,$hash,$sites,$size,$bit=$catalog.Modules[$id]
    $leaf="$wk/$id/Bus/$name"
    if((Get-FileHash -LiteralPath "$leaf.dll.bytes").Hash -ne $hash -or
       (Get-Item -LiteralPath "$leaf.assets").Length -ne [long]$size -or
       ($sites -ne '-' -and (Get-FileHash -LiteralPath "$leaf.tsv").Hash -ne $sites)){throw "本机订阅与候选版本不符 $name"}
}
[void][IO.Directory]::CreateDirectory($stage)
$hostFile="$stage\BusCombat.GameEvents.dll"
$lines=Get-Content -LiteralPath "$job/pack/host/BusCombat.GameEvents.rsp"
if(@($lines -match '^"-out:').Count -ne 1){throw '宿主编译参数有误'}
$lines=$lines -replace '^"-out:.*$',('"-out:'+$hostFile+'"')
$lines+='"-define:BUS_CLASH_TRIAL"'
[IO.File]::WriteAllLines("$stage/host.rsp",[string[]]$lines)
& "$sdk/dotnet.exe" "$sdk/sdk/8.0.425/Roslyn/bincore/csc.dll" "@$stage/host.rsp"
if($LASTEXITCODE){throw '试战宿主构建失败'}
& "$il/Workshop/Build-Bootstrap.ps1" -Game $game -HostFile $hostFile -Work "$stage/loader"
$bootstrap="$stage\loader\BusCombat.Loader.dll"
if(!(Select-String -LiteralPath "$stage/loader/Identity.cs" -SimpleMatch (Get-FileHash $hostFile).Hash)){throw '入口校验错误'}
# 保留 ES3 的 __type 以及未加引号的资源类型编号。
$cfg='Project_Depersonal\Assets\Resources\Config\InternalConfigure.txt'
function Read-TrialConfig($path){
    $text=[IO.File]::ReadAllText($path) -replace '(?m)^(\s*)(\d+):','$1"$2":'
    return ,([System.Text.Json.Nodes.JsonNode]::Parse($text))
}
$oldCfgHash=(Get-FileHash -LiteralPath "$root\$cfg").Hash
$merge=Read-TrialConfig "$root\$cfg"
$map=$merge['ResourceReferenceConfigure']['value']['ResourceMap']
$extra=(Read-TrialConfig "$vg\$cfg")['ResourceReferenceConfigure']['value']['ResourceMap']
foreach($kind in $extra.GetEnumerator()){
    if(!$map.ContainsKey($kind.Key)){$map.Add($kind.Key,[System.Text.Json.Nodes.JsonArray]::new())}
    $bucket=$map[$kind.Key]
    foreach($record in $kind.Value){
        $name=$record['Key'].ToString()
        foreach($prior in $bucket){if($prior['Key'].ToString() -eq $name){throw "重复资源 $name"}}
        $bucket.Add([System.Text.Json.Nodes.JsonNode]::Parse($record.ToJsonString()))
    }
}
$opt=[System.Text.Json.JsonSerializerOptions]::new()
$opt.WriteIndented=$true
$content=$merge.ToJsonString($opt) -replace '(?m)^(\s*)"(\d+)":','$1$2:'
[IO.File]::WriteAllText("$stage/InternalConfigure.txt",$content)
if((Read-TrialConfig "$stage/InternalConfigure.txt").ToJsonString() -cne $merge.ToJsonString()){throw '资源表回读失败'}

$tasks=[Collections.Generic.List[object]]::new()
$dirs=[Collections.Generic.HashSet[string]]::new([StringComparer]::OrdinalIgnoreCase)
function Read-TrialHash([string]$path){
    if(![IO.File]::Exists($path)){return '-'}
    $s=[IO.File]::OpenRead($path)
    try{return [Convert]::ToHexString([Security.Cryptography.SHA256]::HashData($s))}finally{$s.Dispose()}
}
function Add-TrialFile([string]$source,[string]$relative,[switch]$Existing){
    $path=[IO.Path]::GetFullPath("$root\$relative")
    if(!$path.StartsWith($root+'\',[StringComparison]::OrdinalIgnoreCase) -or $relative.Contains('..')){throw "目标越界 $relative"}
    for($p=$path;$p.Length -ge $root.Length;$p=[IO.Path]::GetDirectoryName($p)){
        if([IO.File]::Exists($p) -or [IO.Directory]::Exists($p)){
            if([IO.File]::GetAttributes($p) -band [IO.FileAttributes]::ReparsePoint){throw "路径含链接 $p"}
        }elseif($p -ne $path){[void]$dirs.Add([IO.Path]::GetRelativePath($root,$p))}
    }
    $new=Read-TrialHash $source
    $old=Read-TrialHash $path
    if($new -eq '-'){throw "缺少来源 $source"}
    if(!$Existing -and $old -ne '-'){throw "已有同名文件 $path"}
    if($relative -eq $cfg -and $old -ne $oldCfgHash){throw '资源表已变动'}
    if($new -ne $old){$tasks.Add([pscustomobject]@{Source=$source;Relative=$relative;Old=$old;New=$new})}
}
foreach($path in [IO.Directory]::EnumerateFiles($vg,'*','AllDirectories')){
    $rel=[IO.Path]::GetRelativePath($vg,$path)
    if($rel -in $cfg,'mod.json','Bus\BusEnable.Vergil945.dll'){continue}
    if($rel.StartsWith('Project_Depersonal\')){Add-TrialFile $path $rel}
    elseif($rel -match '^(Bus|resource)\\'){Add-TrialFile $path "Bus\ClashTrial\$rel"}
    else{throw "未知试战文件 $rel"}
}
Add-TrialFile "$stage/InternalConfigure.txt" $cfg -Existing
foreach($path in [IO.Directory]::GetFiles("$items\3854908953\Bus")){
    $leaf=[IO.Path]::GetFileName($path)
    if($leaf -in 'BusCombat.GameEvents.dll.bytes','BusCombat.Loader.dll'){continue}
    Add-TrialFile $path "Bus\$leaf" -Existing
}
Add-TrialFile $hostFile 'Bus\BusCombat.GameEvents.dll.bytes' -Existing
Add-TrialFile $bootstrap 'Bus\BusCombat.Loader.dll' -Existing
if(!$tasks.Count -or @($tasks.Relative|Sort-Object -Unique).Count -ne $tasks.Count){throw '安装计划有冲突'}
Write-Host "试战部署计划通过 $($tasks.Count) 项，替换 $(@($tasks | Where-Object Old -ne '-').Count) 项"
if(!$Apply){return}
[void][IO.Directory]::CreateDirectory($backup)
foreach($task in $tasks){
    if($task.Old -eq '-'){continue}
    $save="$backup\原件\$($task.Relative)"
    [void][IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($save))
    Copy-Item -LiteralPath "$root\$($task.Relative)" -Destination $save
    if((Read-TrialHash $save) -ne $task.Old){throw "原件备份错误 $save"}
}
$plan=[ordered]@{Root=$root;Files=@($tasks|Select-Object Relative,Old,New);CreatedDirs=@($dirs)}
$meta=Get-Item -LiteralPath "$root/Uploader"
if($meta.Attributes -band [IO.FileAttributes]::ReparsePoint){throw 'Uploader 为链接'}
Copy-Item -LiteralPath $meta.FullName -Destination "$backup/原件/Uploader"
$plan.UploaderHash=(Get-FileHash -LiteralPath "$backup/原件/Uploader").Hash
$plan.BeforeTicks=$meta.LastWriteTimeUtc.Ticks.ToString()
$plan.TrialTicks=[DateTime]::UtcNow.Ticks.ToString()
if((Get-FileHash -LiteralPath $meta.FullName).Hash -ne $plan.UploaderHash){throw '索引文件备份失败'}
$plan|ConvertTo-Json -Depth 5|Set-Content -LiteralPath "$backup/plan.json" -Encoding utf8NoBOM
Copy-Item -LiteralPath "$PSScriptRoot/Restore-ClashTrial.ps1" -Destination "$backup/Restore.ps1"
@('@echo off','pwsh.exe -NoProfile -File "%~dp0Restore.ps1"','pause')|Set-Content -LiteralPath "$backup/还原拼点试战.cmd" -Encoding ascii
& "$backup/Restore.ps1" -CheckOnly
try{
    foreach($task in $tasks){
        $dest="$root\$($task.Relative)"
        if((Read-TrialHash $dest) -ne $task.Old){throw "安装期间文件已改动 $dest"}
        [void][IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($dest))
        Copy-Item -LiteralPath $task.Source -Destination $dest -Force
        if((Read-TrialHash $dest) -ne $task.New){throw "复制校验失败 $dest"}
    }
    $meta.Refresh()
    if($meta.LastWriteTimeUtc.Ticks -ne [long]$plan.BeforeTicks -or
       (Get-FileHash -LiteralPath $meta.FullName).Hash -ne $plan.UploaderHash){throw '框架在安装期间已更新'}
    # 游戏用 Uploader 写入时间做索引键。只改本机时间戳，不改上传信息。
    [IO.File]::SetLastWriteTimeUtc($meta.FullName,[DateTime]::new([long]$plan.TrialTicks,[DateTimeKind]::Utc))
    & "$backup/Restore.ps1" -CheckOnly
    $local=Read-BusCatalog $wk -WithVergil945
    if($local.Active -ne $catalog.Active -or $local.Modules.Count -ne 8){throw '试战回调组合不匹配'}
    Write-Host "试战挂载成功。还原目录 $backup"
}catch{
    & "$backup/Restore.ps1"
    throw
}
