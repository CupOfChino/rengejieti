#Requires -Version 7.2
# 另开 pwsh 进程。默认仅检查，-Build 只构建，-InstallAndTest 才更新已订阅的七项并启动。
param(
    [string]$Game='E:/SteamLibrary/steamapps/common/Depersonalization',
    [string]$Workshop='E:/SteamLibrary/steamapps/workshop/content/1477070',
    [string]$Overlay,[string]$LegacyCore,[string]$Before,[string]$Candidate,
    [switch]$Watch,[switch]$Build,[switch]$InstallAndTest,
    [ValidateRange(60,1800)][int]$TimeoutSeconds=480,
    [ValidateRange(5,300)][int]$HoldSeconds=10
)
$ErrorActionPreference='Stop'
$env:DOTNET_PROCESSOR_COUNT='1'
[Diagnostics.Process]::GetCurrentProcess().PriorityClass='BelowNormal'
. "$PSScriptRoot/Hotfix.Runtime.ps1"
. "$PSScriptRoot/Hotfix.Local.ps1"
$framework=(Get-Item $PSScriptRoot).Parent.Parent.FullName
$repo=(Get-Item $framework).Parent.Parent.FullName
$Game=(Get-Item -LiteralPath $Game).FullName
$Workshop=(Get-Item -LiteralPath $Workshop).FullName
$hotfix="$env:USERPROFILE/AppData/LocalLow/MeowNature/Depersonalization-Release/HotfixUpdate"
$cache=[IO.Directory]::CreateDirectory("$framework/temp/热更监测").FullName
if($Candidate -and $Build){throw '请在复用候选和重新构建中选择一种'}
if($Candidate){$Candidate=(Get-Item -LiteralPath $Candidate).FullName}
if(!$LegacyCore){$LegacyCore="$Workshop/2925170762/BepInEx/core"}
if(!$env:DEP_UNITY_API){$env:DEP_UNITY_API="$repo/tools-external/Depersonalization/UnityApi"}

function Save-Report($path,$value){
    $buffer="$path.new"
    [IO.File]::WriteAllText($buffer,($value | ConvertTo-Json -Depth 9))
    [IO.File]::Move($buffer,$path,$true)
}
function Read-Reference($installed,$current) {
    if($Before){
        foreach($file in $installed.Files.Keys){
            if((Get-FileHash -LiteralPath "$Before/pc/$file").Hash -ne $installed.Files[$file]){throw "旧目录与订阅版本不匹配 $file"}
        }
        $state=Get-Content -Raw -LiteralPath "$Before/hotfix_state.json"|ConvertFrom-Json
        $reference=@{Engine=$installed.Engine; Files=$installed.Files; State=$state; Targets=@(Read-BusTargets "$Before/pc" $Workshop)}
        Save-Reference 'previous' $reference $installed $reference.Targets
        return $reference
    }
    foreach($path in "$cache/verified.json","$cache/observed.json","$cache/previous.json"){
        if(!(Test-Path -LiteralPath $path)){continue}
        $snapshot=Get-Content -LiteralPath $path -Raw | ConvertFrom-Json -AsHashtable
        if($snapshot.Binding -eq $installed.Rules['bind.tsv'] -and $snapshot.Transforms -eq $installed.Rules['transformed.tsv'] -and
          (Compare-HotfixState $installed $snapshot).Kind -eq 'NoResourceBaseline'){return $snapshot}
    }
    if((Compare-HotfixState $installed $current).Kind -eq 'NoResourceBaseline'){
        return @{Engine=$current.Engine; Files=$current.Files; State=$null; Targets=@(Read-BusTargets $current.CodeRoot $Workshop)}
    }
    return $installed
}
function Save-Reference($leaf,$current,$catalog,$targets){
    Save-Report "$cache/$leaf.json" @{
        Engine=$current.Engine; Files=$current.Files; State=$current.State; Targets=$targets
        Binding=$catalog.Rules['bind.tsv']; Transforms=$catalog.Rules['transformed.tsv']
    }
}
function Assert-Stable($initial){
    $now=Read-HotfixState $Game $hotfix
    if((Compare-HotfixState $initial $now).Kind -ne 'Same'){throw '检测到构建或验收期间官方更新发生变化，需重新检查'}
}

function Invoke-Check {
    $current=Read-HotfixState $Game $hotfix
    $code=$current.CodeRoot
    $installed=Read-BusCatalog $Workshop
    $reference=Read-Reference $installed $current
    $change=Compare-HotfixState $reference $current
    $state=$current.State
    Write-Host "$($state.appVersion) 资源 $($state.buildId) 代码 $($state.codeAssetBuildId)  $($change.Kind) $($change.Changed -join ', ')"
    $diff=@()
    if($reference.Targets){
        $diff=@(Compare-BusTargets $reference.Targets $code)
        $diff | Export-Csv -LiteralPath "$work/methods.tsv" -Delimiter ([char]9)
        Write-Host "回调 $($diff.Count)  $(($diff|Group-Object Status|ForEach-Object {"$($_.Name)=$($_.Count)"}) -join ' ')"
    }else{Write-Warning '没有与旧订阅一致的接口快照。可离线构建，安装前需要补充 -Before 旧基线'}
    Save-Report "$work/check.json" @{Change=$change; Current=$current; Previous=$reference.State; Targets=$diff.Count}
    $blocked=@($diff|Where-Object {!$_.New})
    if($blocked.Count){throw "有 $($blocked.Count) 个签名缺失或歧义，需人工处理，详见 $work/methods.tsv"}
    $matched=(Compare-HotfixState $installed $current).Kind -eq 'NoResourceBaseline'
    if($matched){
        Test-BusCatalog $Workshop $installed $current
        if(!$reference.State){Save-Reference 'observed' $current $installed $reference.Targets}
    }
    if(!$Build -and !$Candidate -and !$InstallAndTest){
        if(!$matched){Write-Host '当前订阅不匹配，需复核转换与重建'}
        elseif($change.Kind -in 'Resources','CodeId'){Write-Host '官方程序集与订阅匹配，建议复验菜单和相关内容'}
        else{Write-Host '引擎及官方程序集与本机运行件匹配'}
        return
    }
    $items=$Candidate
    if($Build -or (!$items -and !$matched)){
        Assert-GameClosed
        Write-Host '串行执行原有八项检查和七项构建'
        $result=& pwsh -NoProfile -File "$PSScriptRoot/Build-Workshop.ps1" -Overlay $Overlay -Game $Game -LegacyCore $LegacyCore -PublishedOnly 2>&1 |
            Tee-Object -FilePath "$work/build.log" | Select-Object -Last 1
        if($LASTEXITCODE){throw "工坊离线检查未通过，查看 $work/build.log"}
        $items=(Get-Item -LiteralPath $result).FullName
    }
    if(!$items){$items=$Workshop}
    $staging=$items -ne $Workshop
    Write-Host "运行件来源 $items"
    & "$PSScriptRoot/Test-Workshop.ps1" -Items $items -Staging:$staging -PublishedOnly
    $catalog=Read-BusCatalog $items
    Test-BusCatalog $items $catalog $current
    $targets=@(Read-BusTargets $code $items)
    Test-BusCoverage $diff $targets
    Assert-Stable $current
    Save-Report "$work/candidate.json" @{Items=$items; Targets=$targets.Count; Catalog=$catalog}
    if(!$InstallAndTest){return}
    if(!$diff.Count){throw '未建立旧接口基线，已保留候选，未安装'}
    Assert-GameClosed
    & "$PSScriptRoot/Test-Workshop.ps1" -Items $Workshop -PublishedOnly | Out-Null
    if(!$matched){Save-Reference 'previous' $reference $installed $reference.Targets}
    $changes=@(Get-LocalChanges $items $Workshop $catalog)
    Write-Host "仅更新 $($changes.Count) 个 Bus 运行文件"
    try{
        Copy-LocalChanges $work $items $Workshop $changes
        Test-BusCatalog $Workshop (Read-BusCatalog $Workshop) $current
        Assert-Stable $current
        $result=Invoke-MenuTest $work $Game $state $catalog $Workshop $TimeoutSeconds $HoldSeconds
        Assert-Stable $current
        if(@(Get-LocalChanges $items $Workshop $catalog).Count){throw '实机期间订阅内容已改变'}
        Test-BusCatalog $Workshop (Read-BusCatalog $Workshop) $current
        Save-Report "$work/menu.json" $result
        Save-Reference 'verified' $current $catalog $targets
        Write-Host '主菜单检查通过，保留运行件。未进入存档或上传。'
        $result
    } catch {
        Write-Warning "未通过，检查差异备份 $work/backup"
        if($changes.Count){
            for($i=0;$i -lt 10 -and (Get-Process -Name Depersonalization-Release -ErrorAction SilentlyContinue);$i++){Start-Sleep -Seconds 1}
            if(Get-Process -Name Depersonalization-Release -ErrorAction SilentlyContinue){
                Write-Warning "游戏仍在运行，未还原文件。请正常退出后核对 $work/changes.json"
            }else{Restore-LocalChanges $work $Workshop $changes}
        }
        throw
    }
}

# 只允许一个检查进程。-Watch 低频查看本地更新，等本次更改稳定并退出游戏后处理一次。
$lock=[IO.File]::Open("$cache/run.lock",'OpenOrCreate','ReadWrite','None')
try{
    $work=[IO.Directory]::CreateDirectory("$cache/$([DateTime]::Now.ToString('yyyyMMdd-HHmmss'))-$PID").FullName
    Write-Host "检查目录 $work"
    $env:TEMP=$env:TMP=$work
    if(!$Overlay){$Overlay="$cache/references"}
    $cecil="$Overlay/BepInEx/core/Mono.Cecil.dll"
    if(!(Test-Path -LiteralPath $cecil) -and !$PSBoundParameters.ContainsKey('Overlay')){
        [void][IO.Directory]::CreateDirectory((Split-Path $cecil))
        Copy-Item -LiteralPath "$repo/tools-external/AssetStudioCLI/AssetStudioModCLI_net472_win32_64/Mono.Cecil.dll" -Destination $cecil
    }
    $reader=[Reflection.Assembly]::LoadFrom((Get-Item -LiteralPath $cecil).FullName)
    Write-Host "构建引用 Mono.Cecil $($reader.GetName().Version)"
    if($Watch){
        $first=Read-HotfixState $Game $hotfix
        $baseCatalog=Read-BusCatalog $Workshop
        if((Compare-HotfixState $baseCatalog $first).Kind -eq 'NoResourceBaseline'){
            Save-Reference 'observed' $first $baseCatalog @(Read-BusTargets $first.CodeRoot $Workshop)
            Write-Host '等待下一次本地热更和游戏退出，Ctrl+C 可结束'
            $last=$first.Stamp
            while($true){
                Start-Sleep -Seconds 12
                try{$next=Get-HotfixStamp $Game $hotfix}catch{continue}
                if($next -ne $first.Stamp -and $next -eq $last -and !(Get-Process -Name Depersonalization-Release -ErrorAction SilentlyContinue)){
                    $updated=Read-HotfixState $Game $hotfix
                    if((Compare-HotfixState $first $updated).Kind -ne 'Same'){break}
                    $first=$updated
                }
                $last=$next
            }
        }
    }
    Invoke-Check
}finally{$lock.Dispose()}
