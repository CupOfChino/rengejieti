#Requires -Version 7.2
# 默认只读，返回本次安装应部署的五个文件。-Apply 只允许准备游戏目录下的独立测试副本。
param([Parameter(Mandatory)][string]$Trial,
      [string]$Game='E:\SteamLibrary\steamapps\common\Depersonalization',
      [switch]$Apply)
$ErrorActionPreference='Stop'
$Game=(Get-Item -LiteralPath $Game).FullName
$Trial=(Get-Item -LiteralPath $Trial).FullName
$repo=(Get-Item -LiteralPath $PSScriptRoot).Parent.Parent.Parent.FullName
$runtime=& "$repo/mods/巴士战斗框架/IL2CPP/Resolve-GameCode.ps1" -Game $Game
$relative='Depersonalization-Release_Data\StreamingAssets\HotfixBaseline\pc'
$baseline=Join-Path $Game $relative
$target=Join-Path $Trial $relative
$local=Join-Path $Trial 'BepInEx\BusLocal\pc'
function Assert-LocalCodePath([string]$file){
    $item=Get-Item -LiteralPath $file -Force
    while($item){
        if($item.Attributes -band [IO.FileAttributes]::ReparsePoint){throw "拒绝链接 $item"}
        $item=if($item.PSIsContainer){$item.Parent}else{$item.Directory}
    }
}
if($Apply){
    if(!$Trial.StartsWith("$Game\本地Mod测试\temp\可直接删除\",[StringComparison]::OrdinalIgnoreCase) -or
       (Get-Process -Name 'Depersonalization*' -ErrorAction SilentlyContinue)){throw '请退出游戏，仅可准备独立验证副本'}
    foreach($file in 'GameAssembly.dll','UnityPlayer.dll','Depersonalization-Release.exe','Depersonalization-Release_Data\globalgamemanagers'){
        if((Get-FileHash -LiteralPath "$Trial/$file").Hash -ne (Get-FileHash -LiteralPath "$Game/$file").Hash){
            throw "副本与原版不匹配 $file"
        }
    }
}
Assert-LocalCodePath "$local/runtime.txt"
$rows=@(Get-Content -LiteralPath "$local/runtime.txt" -Encoding utf8)
$names=@('Assembly-CSharp','Project.Data.Runtime','Project.ES3.Generated','Project.Scripts.Runtime','RTSLTypeModel')|
    ForEach-Object {"$_.dll.bytes"}
if($rows.Count -ne 5 -or (Get-Item -LiteralPath "$local/skipped.tsv").Length){throw '本地战斗接口清单不完整'}
$plan=foreach($row in $rows){
    $cols=$row.Split(' ')
    $name,$official,$modified=$cols
    if($cols.Count -ne 3 -or $name -cnotin $names -or $official -cnotmatch '^[0-9A-F]{64}$' -or
       $modified -cnotmatch '^[0-9A-F]{64}$'){throw "不合法的五库清单 $row"}
    $names=@($names|Where-Object {$_ -cne $name})
    $installed=Join-Path $baseline $name
    $file=Join-Path $target $name
    $package=Join-Path $local $name
    Assert-LocalCodePath $file
    Assert-LocalCodePath $package
    $raw=(Get-FileHash -LiteralPath $installed).Hash
    $current=(Get-FileHash -LiteralPath $file).Hash
    $code=if($runtime -eq $baseline){$raw}else{(Get-FileHash -LiteralPath "$runtime/$name").Hash}
    if($code -cne $official -or (Get-FileHash -LiteralPath $package).Hash -cne $modified){throw "游戏代码或单机包已改变 $name"}
    # code=0 时副本直接加载基线。下载版走运行时选择，基线必须与 Steam 原件相同。
    $expected=if($runtime -eq $baseline){$modified}else{$raw}
    if($current -cne $expected -and (!$Apply -or $current -cne $raw)){throw "副本基线与本次构建不匹配 $name"}
    [pscustomobject]@{Name=$name;File=$file;Package=$package;Current=$current;Expected=$expected;Original=$raw}
}
$changes=@($plan|Where-Object {$_.Current -cne $_.Expected})
if($Apply -and $changes.Count){
    $backup=Join-Path "$Game\本地Mod测试\temp\可直接删除" ("基线回退-"+[Guid]::NewGuid().ToString('N'))
    [void][IO.Directory]::CreateDirectory($backup)
    foreach($entry in $changes){
        [IO.File]::Copy($entry.Package,"$backup/$($entry.Name).new",$false)
        if((Get-FileHash -LiteralPath "$backup/$($entry.Name).new").Hash -cne $entry.Expected){throw '暂存校验失败'}
    }
    $done=@()
    try{
        foreach($entry in $changes){
            if((Get-FileHash -LiteralPath $entry.File).Hash -cne $entry.Current){throw '准备期间副本发生变化'}
            # 以新文件替换目录项。即使旧文件是同盘硬链接，也不写入旧文件内容。
            [IO.File]::Move($entry.File,"$backup/$($entry.Name)")
            $done+=$entry
            [IO.File]::Move("$backup/$($entry.Name).new",$entry.File)
            if((Get-FileHash -LiteralPath $entry.File).Hash -cne $entry.Expected){throw '副本基线写入校验失败'}
        }
    }catch{
        foreach($entry in $done){
            if(Test-Path -LiteralPath $entry.File){[IO.File]::Move($entry.File,"$backup/$($entry.Name).new")}
            [IO.File]::Move("$backup/$($entry.Name)",$entry.File)
        }
        throw
    }
    Write-Host "已准备本次验证副本，原始基线备份在 $backup"
}
$plan
