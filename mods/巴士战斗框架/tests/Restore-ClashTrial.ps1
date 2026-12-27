#Requires -Version 7.2
param([switch]$CheckOnly)
$ErrorActionPreference='Stop'
$root='E:\SteamLibrary\steamapps\workshop\content\1477070\3854908953'
$plan=Get-Content -LiteralPath "$PSScriptRoot/plan.json" -Raw | ConvertFrom-Json
if($plan.Root -ine $root -or !$plan.Files.Count){throw '还原清单与本机框架不匹配'}
if(Get-Process -Name 'Depersonalization*' -ErrorAction SilentlyContinue){throw '请先退出游戏'}
function Read-TrialHash([string]$path){
    if(![IO.File]::Exists($path)){return '-'}
    $s=[IO.File]::OpenRead($path)
    try{return [Convert]::ToHexString([Security.Cryptography.SHA256]::HashData($s))}finally{$s.Dispose()}
}
function Assert-TrialPath([string]$base,[string]$relative){
    $path=[IO.Path]::GetFullPath([IO.Path]::Combine($base,$relative))
    if(!$path.StartsWith($base+'\',[StringComparison]::OrdinalIgnoreCase) -or
       $relative -notmatch '^(Bus|Project_Depersonal)\\' -or $relative.Contains('..')){throw "越界 $relative"}
    for($p=$path;$p.Length -ge $base.Length;$p=[IO.Path]::GetDirectoryName($p)){
        if(([IO.File]::Exists($p) -or [IO.Directory]::Exists($p)) -and ([IO.File]::GetAttributes($p) -band [IO.FileAttributes]::ReparsePoint)){throw "路径含链接 $p"}
    }
    return $path
}
if($plan.UploaderHash){
    $meta=Get-Item -LiteralPath "$root/Uploader"
    if(($meta.Attributes -band [IO.FileAttributes]::ReparsePoint) -or
       (Read-TrialHash $meta.FullName) -ne $plan.UploaderHash -or
       $meta.LastWriteTimeUtc.Ticks.ToString() -notin $plan.BeforeTicks,$plan.TrialTicks){
        throw '订阅索引已更新，已停止以免覆盖新版本'
    }
}
$todo=foreach($item in $plan.Files){
    $relative=$item.Relative
    $installed=Assert-TrialPath $root $relative
    $src=Assert-TrialPath "$PSScriptRoot\原件" $relative
    if($item.Old -ne '-' -and (Read-TrialHash $src) -ne $item.Old){throw "原件校验未通过 $relative"}
    $hash=Read-TrialHash $installed
    if($hash -eq $item.Old){continue}
    if($hash -ne $item.New){throw "文件可能已更新，已停止以免覆盖 $relative"}
    $item
}
if($CheckOnly){Write-Host "还原核对通过，待还原 $(@($todo).Count) 项";return}
$stash="$PSScriptRoot\已撤下-$(Get-Date -Format yyyyMMddHHmmss)"
foreach($item in $todo){
    $relative=$item.Relative
    $installed=Assert-TrialPath $root $relative
    if((Read-TrialHash $installed) -ne $item.New){throw "文件已变化 $relative"}
    if($item.Old -eq '-'){
        $to=Assert-TrialPath $stash $relative
        [void][IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($to))
        Move-Item -LiteralPath $installed -Destination $to
    }else{
        Copy-Item -LiteralPath "$PSScriptRoot/原件/$relative" -Destination $installed -Force
    }
    if((Read-TrialHash $installed) -ne $item.Old){throw "未能还原 $relative"}
}
foreach($relative in $plan.CreatedDirs | Sort-Object Length -Descending){
    $dir=Assert-TrialPath $root $relative
    if([IO.Directory]::Exists($dir) -and ![IO.Directory]::GetFileSystemEntries($dir).Length){
        Remove-Item -LiteralPath $dir
    }
}
if($plan.UploaderHash){
    $meta.Refresh()
    if($meta.LastWriteTimeUtc.Ticks.ToString() -eq $plan.TrialTicks -and (Read-TrialHash $meta.FullName) -eq $plan.UploaderHash){
        [IO.File]::SetLastWriteTimeUtc($meta.FullName,[DateTime]::new([long]$plan.BeforeTicks,[DateTimeKind]::Utc))
    }
}
Write-Host '拼点试战已撤下，巴士战斗框架已还原。'
