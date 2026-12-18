#Requires -Version 7.2
# 从已实测的本机副本生成单机游玩目录，禁止带入自动退出、点击或测试模块。
param([Parameter(Mandatory)][string]$Verified,[string]$Game='E:/SteamLibrary/steamapps/common/Depersonalization')
$ErrorActionPreference='Stop'
[Diagnostics.Process]::GetCurrentProcess().PriorityClass='BelowNormal'
$env:DOTNET_PROCESSOR_COUNT=1
$Game=(Get-Item -LiteralPath $Game).FullName
$Verified=(Get-Item -LiteralPath $Verified).FullName
$homeDir=Join-Path $Game '本地Mod测试'
$play=Join-Path $homeDir '巴士单机本地版'
if(!$Verified.StartsWith("$homeDir\temp\可直接删除\",[StringComparison]::OrdinalIgnoreCase) -or
   (Test-Path -LiteralPath $play) -or (Get-Process -Name 'Depersonalization*' -ErrorAction SilentlyContinue)){throw '需要已退出的独立测试副本及空的目标位置'}
function Assert-RealPath([string]$path){
    $item=Get-Item -LiteralPath $path -Force
    if($item.Attributes -band [IO.FileAttributes]::ReparsePoint){throw "路径不可为链接 $path"}
}
foreach($dir in $Game,$homeDir,$Verified,"$Verified/BepInEx","$Verified/BepInEx/BusLocal"){
    Assert-RealPath $dir
}
$src="$Verified/BepInEx"
$proof=[IO.File]::ReadAllText("$src/probe.txt")
if($proof -notmatch 'gameplay modules=8 hooks=\d+ invocations=[1-9]\d* errors=0 pending=0 transforms=[1-9]\d*' -or
   $proof -notmatch 'startup ready ' -or $proof -notmatch 'battle-metadata-ready' -or $proof.Contains('probe-error')){
    throw '未取得完整启动记录'
}
& "$PSScriptRoot/Compare-ProbeTargets.ps1" -Directory $src -RequireBattleEvents | Out-Host
$plan=& "$PSScriptRoot/Sync-LocalBaseline.ps1" -Trial $Verified -Game $Game
$baseline="$Game\Depersonalization-Release_Data\StreamingAssets\HotfixBaseline\pc"
foreach($name in 'Depersonalization-Release.exe','baselib.dll','UnityPlayer.dll','GameAssembly.dll'){
    if((Get-FileHash -LiteralPath "$Game/$name").Hash -ne (Get-FileHash -LiteralPath "$Verified/$name").Hash){throw "原版已改变 $name"}
}
[void][IO.Directory]::CreateDirectory($play)
foreach($name in 'Depersonalization-Release.exe','baselib.dll','UnityPlayer.dll','GameAssembly.dll','UnityCrashHandler64.exe','DontLoadModsList.txt'){
    if(Test-Path -LiteralPath "$Game/$name"){[IO.File]::Copy("$Game/$name","$play/$name",$false)}
}
foreach($name in 'winhttp.dll','doorstop_config.ini','.doorstop_version','changelog.txt'){
    [IO.File]::Copy("$Verified/$name","$play/$name",$false)
}
# 大型只读画面资源共用同盘文件，代码、配置、索引和模组均独立复制。
foreach($part in 'Depersonalization-Release_Data','D3D12','dotnet','BepInEx/core','BepInEx/interop','BepInEx/BusLocal','BepInEx/plugins/Bus'){
    $native=$part -in 'Depersonalization-Release_Data','D3D12'
    $from=if($native){$Game}else{$Verified}
    $root=Join-Path $from $part
    Assert-RealPath $root
    foreach($dir in @($root)+[IO.Directory]::GetDirectories($root,'*',[IO.SearchOption]::AllDirectories)){
        if([IO.File]::GetAttributes($dir) -band [IO.FileAttributes]::ReparsePoint){throw "拒绝目录链接 $dir"}
        $dst=Join-Path $play ([IO.Path]::GetRelativePath($from,$dir))
        [void][IO.Directory]::CreateDirectory($dst)
        foreach($file in [IO.Directory]::EnumerateFiles($dir)){
            $info=[IO.FileInfo]::new($file)
            if($info.Attributes -band [IO.FileAttributes]::ReparsePoint){throw "拒绝文件链接 $file"}
            $target=Join-Path $dst $info.Name
            if($native -and $info.DirectoryName -eq $baseline -and $info.Name -cin $plan.Name){
                [IO.File]::Copy("$Verified/Depersonalization-Release_Data/StreamingAssets/HotfixBaseline/pc/$($info.Name)",$target,$false)
            }elseif($native -and $info.Length -gt 1MB -and $info.Extension -in '.resS','.assets','.resource','.bundle'){
                [void](New-Item -ItemType HardLink -Path $target -Target $file)
            }else{
                [IO.File]::Copy($file,$target,$false)
            }
        }
    }
}
[void][IO.Directory]::CreateDirectory("$play/BepInEx/config")
[void][IO.Directory]::CreateDirectory("$play/BepInEx/patchers")
[IO.File]::Copy("$src/config/BepInEx.cfg","$play/BepInEx/config/BepInEx.cfg",$false)
$null=& "$PSScriptRoot/Sync-LocalBaseline.ps1" -Trial $play -Game $Game
$launcher=Join-Path $play '启动巴士单机版.exe'
$source=Join-Path $PSScriptRoot 'Start-Local.cs'
& "$env:SystemRoot\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /codepage:65001 /target:winexe /optimize+ /reference:System.Windows.Forms.dll "/out:$launcher" $source
if($LASTEXITCODE){throw '本地启动器构建失败'}
$check=Start-Process -FilePath $launcher -WorkingDirectory $play -ArgumentList '--check' -WindowStyle Hidden -Wait -PassThru
if($check.ExitCode -ne 0){throw '本地启动器检查失败'}
Write-Output $launcher
