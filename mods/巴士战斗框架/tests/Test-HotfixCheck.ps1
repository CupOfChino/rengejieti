#Requires -Version 7.2
# 隔离数据测试。既不读写订阅目录，也不启动游戏。
$ErrorActionPreference='Stop'
. "$PSScriptRoot/../IL2CPP/Workshop/Hotfix.Runtime.ps1"
. "$PSScriptRoot/../IL2CPP/Workshop/Hotfix.Local.ps1"
function Assert-Case($ok,$label){if(!$ok){throw $label}}
function Assert-Blocked([scriptblock]$call,$label){
    try{& $call|Out-Null}catch{return}
    throw "应阻断 $label"
}
$base=@{Engine='engine';Files=@{Lib='lib'};State=@{buildId=10;codeAssetBuildId=20}}
Assert-Case ((Compare-HotfixState $base $base).Kind -eq 'Same') '相同版本'
foreach($kind in 'Engine','Code','CodeId','Resources','NoResourceBaseline'){
    $next=$base.Clone()
    $next.State=$base.State.Clone()
    switch($kind){
        Engine {$next.Engine='changed'}
        Code {$next.Files=@{Lib='lib'; Extra='added'}}
        CodeId {$next.State.codeAssetBuildId++}
        Resources {$next.State.buildId++}
        NoResourceBaseline {$next.State=$null}
    }
    Assert-Case ((Compare-HotfixState $next $base).Kind -eq $kind) $kind
}
$target=@{Token='123';Signature='void A::B()';Flags='7';Patches='A/B'}
$prior=@{New='123';Current=$target.Signature;Flags='7';Patches='A/B'}
Test-BusCoverage @($prior) @($target)
foreach($key in 'New','Current','Flags','Patches'){
    $bad=$prior.Clone()
    $bad[$key]=''
    Assert-Blocked {Test-BusCoverage @($bad) @($target)} $key
}
$root=[IO.Path]::GetFullPath("$PSScriptRoot/test-workshop")
$catalog=@{Modules=@{};Active=293}
$lines=@('[HotfixRuntimeEntry] 热更层初始化完成 (CodeLogicVersion=v1, BuildId=#10, CodeAssetBuildId=#20)','[BootGuard] 大厅就绪')
foreach($id in 1..7){
    $catalog.Modules["$id"]=@("Mod$id","$id")
    $lines+="[BusWorkshop] Mod$id 来自 $root/$id"
}
$status='modules=7 hooks=675 invocations=0 errors=0 pending=0 transforms=0'
$lines+='[BusWorkshop] 单机战斗方法已接入 293'
$lines+="[BusWorkshop] 已启动 $status"
function Confirm-Log($lines){Test-MenuLog ($lines -join [Environment]::NewLine) $base.State $catalog $root -Closed}
Assert-Blocked {Confirm-Log $lines} '仅到 BootGuard'
$lines+='[存档加载] 大厅模组与角色准备完成'
$lines+='总加载时间: 19000ms'
$empty=& {}
Assert-Case (!(Test-MenuReady $empty)) '空管道须等待首条日志'
Assert-Case (!(Test-MenuReady '')) '空日志不能开始验收'
Assert-Case (!(Test-MenuReady ($lines -join [Environment]::NewLine))) '缺标题采样继续等待'
$lines+='[BusInterlude] 标题 采样 1 帧'
Assert-Case (Test-MenuReady ($lines -join [Environment]::NewLine)) '标题已采样可以开始验收'
Assert-Blocked {Confirm-Log $lines} '没有退出记录'
$lines+='[BusWorkshop] 停止 modules=7 hooks=680 invocations=123 errors=0 pending=0 transforms=0'
Assert-Case ((Confirm-Log $lines).LoadMs -eq 19000) '完整菜单'
$zero=@{buildId=0;codeAssetBuildId=0}
$installed=($lines -join [Environment]::NewLine).Replace('BuildId=#10, CodeAssetBuildId=#20','BuildId=#0, CodeAssetBuildId=#0')
$actual=Test-MenuLog $installed $zero $catalog $root -Closed
Assert-Case ($actual.Closed -and $actual.Resources -eq 0 -and $actual.Code -eq 0) '4.0.2 安装基线双零编号'
Assert-Blocked {Test-MenuLog $installed $base.State $catalog $root -Closed} '不能将安装基线当成旧热更'
Assert-Blocked {Confirm-Log ($lines -replace 'hooks=680','hooks=600')} '回调减少'
Assert-Blocked {Confirm-Log ($lines -replace 'invocations=123','invocations=0')} '零回调'
Assert-Blocked {Confirm-Log ($lines -replace '293','292')} '组合接入数量不足'
foreach($key in 'CodeAssetBuildId=#20','Mod4 来自','errors=0','pending=0','modules=7','hooks=675','总加载时间','标题 采样'){
    Assert-Blocked {Confirm-Log ($lines -replace $key,'BAD')} $key
}
Assert-Blocked {Confirm-Log ($lines+'[BusWorkshop] 无法开通本版战斗回调')} '框架失败'
$fixture=[IO.Path]::GetFullPath("$PSScriptRoot/../temp/心光检查-$([guid]::NewGuid().ToString('N'))")
$xin=@{Modules=@{'3801085814'=@('XinEditor','3801085814')}}
$from="$fixture/from/3801085814/Bus"
$to="$fixture/to/3801085814/Bus"
try{
    foreach($folder in $from,$to){
        [void][IO.Directory]::CreateDirectory($folder)
        [IO.File]::WriteAllText("$folder/ShinNative.bytes",'same')
    }
    $check={Get-LocalChanges "$fixture/from" "$fixture/to" $xin}
    Assert-Case (@(& $check).Count -eq 0) '相同心光无需安装'
    [IO.File]::WriteAllText("$to/ShinNative.bytes",'different')
    Assert-Blocked $check '替换已有心光'
    Remove-Item -LiteralPath "$to/ShinNative.bytes"
    Assert-Blocked $check '心光文件缺失'
    [IO.File]::WriteAllText("$to/ShinNative.bytes",'same')
    foreach($folder in $from,$to){[IO.File]::WriteAllText("$folder/Other.bytes",'same')}
    Assert-Blocked $check '任意外置素材'
}finally{
    foreach($folder in $from,$to){
        foreach($file in 'ShinNative.bytes','Other.bytes'){
            if(Test-Path -LiteralPath "$folder/$file"){Remove-Item -LiteralPath "$folder/$file"}
        }
        foreach($dir in $folder,(Split-Path $folder),(Split-Path (Split-Path $folder))){
            if(Test-Path -LiteralPath $dir){[IO.Directory]::Delete($dir)}
        }
    }
    if(Test-Path -LiteralPath $fixture){[IO.Directory]::Delete($fixture)}
}
Write-Output 'PASS 热更分类、回调覆盖、心光只读核验、版本与主菜单验收'
