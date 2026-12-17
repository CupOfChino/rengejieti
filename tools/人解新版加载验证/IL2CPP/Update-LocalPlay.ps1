#Requires -Version 7.2
# 已有日常单机副本的增量更新。只允许替换本地玩法目录与巴士插件，不接触 Steam 入口。
param([Parameter(Mandatory)][string]$Verified,
    [string]$Game='E:\SteamLibrary\steamapps\common\Depersonalization')
$ErrorActionPreference='Stop'
$Game=(Get-Item -LiteralPath $Game).FullName
$Verified=(Get-Item -LiteralPath $Verified).FullName
$play=Join-Path $Game '本地Mod测试\巴士单机本地版'
if(!$Game.EndsWith('\steamapps\common\Depersonalization',[StringComparison]::OrdinalIgnoreCase) -or
    !$Verified.StartsWith("$Game\本地Mod测试\temp\可直接删除\",[StringComparison]::OrdinalIgnoreCase)){
    throw '需要原安装目录及其独立验证副本'
}
function Assert-Idle {
    if(Get-Process -Name Depersonalization* -ErrorAction SilentlyContinue){throw '请先退出游戏'}
}
function Assert-Real([string]$path){
    $file=Get-Item -LiteralPath $path -Force
    while($file){
        if($file.Attributes -band [IO.FileAttributes]::ReparsePoint){throw "拒绝链接 $file"}
        $file=if($file.PSIsContainer){$file.Parent}else{$file.Directory}
    }
}
function Assert-Pair([string]$left,[string]$right){
    if((Get-FileHash -LiteralPath $left).Hash -ne (Get-FileHash -LiteralPath $right).Hash){throw "文件不一致 $left"}
}
Assert-Idle
$src=Join-Path $Verified 'BepInEx'
$dst=Join-Path $play 'BepInEx'
$parts='plugins\Bus','BusLocal'
foreach($part in $parts){Assert-Real "$src/$part";Assert-Real "$dst/$part"}
Assert-Real "$play/启动巴士单机版.exe"
foreach($file in 'Depersonalization-Release.exe','GameAssembly.dll','UnityPlayer.dll','baselib.dll'){
    Assert-Pair "$Game/$file" "$Verified/$file"
    Assert-Pair "$Game/$file" "$play/$file"
}
foreach($file in 'winhttp.dll','doorstop_config.ini'){Assert-Pair "$Verified/$file" "$play/$file"}
foreach($path in 'plugins/LocalBattleProbe.dll','BusModules','run-probe.once'){
    if(Test-Path -LiteralPath "$dst/$path"){throw "日常版混入测试组件 $path"}
}
& "$PSScriptRoot/Compare-ProbeTargets.ps1" -Directory $src -RequireBattleEvents | Out-Host
if(!(Select-String -LiteralPath "$src/probe.txt" -Pattern 'gameplay modules=8 hooks=\d+ invocations=[1-9]\d* errors=0 pending=0 transforms=[1-9]\d*' -Quiet) -or
   !(Select-String -LiteralPath "$Verified/LocalTest.log" -SimpleMatch '[BusTrial] 接待首波空阵容' -Quiet)){throw '请先完成首波与单机加载验证'}
$folder=Join-Path (Split-Path -Parent $play) ('单机版回退-'+(Get-Date -Format 'yyyyMMdd-HHmmss'))
if(Test-Path -LiteralPath $folder){throw '同名备份已存在'}
foreach($part in $parts){
    $from=Join-Path $src $part
    $stage=Join-Path $folder "新包/$part"
    foreach($file in (Get-ChildItem -LiteralPath $from -Force -Recurse)){
        if($file.Attributes -band [IO.FileAttributes]::ReparsePoint){throw "拒绝链接 $file"}
        if($file.PSIsContainer){continue}
        $rel=[IO.Path]::GetRelativePath($from,$file.FullName)
        if(($part -eq 'plugins\Bus' -and $rel -notin 'BusCombat.Contracts.dll','BusCombat.Runtime.dll') -or
           ($part -eq 'BusLocal' -and $rel -notmatch '^(pc\\)?[\w.-]+\.(dll\.bytes|assets|tsv|txt)$')){
            throw "不属于日常包 $rel"
        }
        $target=Join-Path $stage $rel
        [void][IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($target))
        [IO.File]::Copy($file.FullName,$target,$false)
        Assert-Pair $file.FullName $target
    }
}
foreach($file in 'BusCombat.Contracts.dll','BusCombat.Runtime.dll'){Assert-Real "$folder/新包/plugins/Bus/$file"}
Assert-Idle
$done=@()
try{
    foreach($part in $parts){
        $path=Join-Path $dst $part
        $bak=Join-Path $folder "原件/$part"
        [void][IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($bak))
        Move-Item -LiteralPath $path -Destination $bak
        $done+=$part
        Move-Item -LiteralPath "$folder/新包/$part" -Destination $path
    }
    $result=Start-Process -FilePath "$play/启动巴士单机版.exe" -ArgumentList '--check' -WorkingDirectory $play -WindowStyle Hidden -Wait -PassThru
    if($result.ExitCode -ne 0){throw '单机启动器检查失败'}
}catch{
    foreach($part in $done){
        $path=Join-Path $dst $part
        if(Test-Path -LiteralPath $path){Move-Item -LiteralPath $path -Destination "$folder/新包/$part"}
        Move-Item -LiteralPath "$folder/原件/$part" -Destination $path
    }
    throw
}
"单机版已更新并通过启动器检查，上一版保留在 $folder/原件"
