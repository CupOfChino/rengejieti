#Requires -Version 7.2
param([Parameter(Mandatory)][string]$Directory,[switch]$RequireBattleEvents)
$ErrorActionPreference='Stop'
$expected=Import-Csv -LiteralPath "$Directory/targets.tsv" -Header module,ns,type,name,argc,static,token,sig -Delimiter ([char]9)
$seen=Import-Csv -LiteralPath "$Directory/observed.tsv" -Delimiter ([char]9)
$refs=Import-Csv -LiteralPath "$Directory/refs.csv"
$check=Get-Content -LiteralPath "$Directory/probe.txt" -Raw
if($check -match 'probe-error|timeout|thread-unavailable|game-start-error' -or
   $check -notmatch '(?m)^\d+ms plugin-loaded\r?$' -or
   $check -notmatch 'game-levels=0,5,2,0,1,3,4 pairs=49 local-postfix=49 unpatched=True' -or
   $check -notmatch '(?m)^\d+ms battle-metadata-ready\r?$'){throw '缺少完整的启动、骰级或回调验收结果'}
if($RequireBattleEvents){
    $expectedEvent='(?m)^\d+ms battle-events hp=438,241,241,10,10,9 table=(isolated|loaded) cameraMath=True OnAttack=6 observed=2 hitDelegate=1 main=True control=14 routed=8 hits=2 damage=1 rounds=1 order-I=True rebind=True disposed=1\r?$'
    if([regex]::Matches($check,$expectedEvent).Count -ne 1){throw '战斗事件或锁血检查未通过'}
    if($check -notmatch '(?m)^\d+ms bus-ready modules=(\d+) ([A-Za-z0-9_,]+)\r?$'){throw '缺少接口检查清单'}
    $count=[int]$Matches[1]
    $loaded=$Matches[2].Split(',')
    $wanted=@('AttackTargetVisualizer','CustomBattleBg','DuoActionSlot','EventChecks','RienPartner','TableCompanions','ValennaBattle','XinEditor')
    if($count -eq 9){$wanted+='StartupCheck'}
    if($count -ne $wanted.Count -or $count -ne $loaded.Count -or (Compare-Object $wanted $loaded -CaseSensitive)){throw '检查模块不全'}
    Write-Host '主线程、角色攻击、战斗事件隔离、里恩指令 I、两道生命下限、镜头计算和撤销通过'
}
if(@($seen|Group-Object Expected -CaseSensitive).Count -ne $expected.Count){throw '实测目标与基线数量不一致'}
$results=[Collections.Generic.Dictionary[string,string]]::new([StringComparer]::Ordinal)
foreach($e in $expected){
    # Cecil 给闭合泛型保留元数、嵌套类型用 /，此版 Player 输出为 <...> 和 .。
    $signature=$e.sig -creplace '\x60\d+(?=<)','' -creplace '/','.'
    $rows=@($seen|Where-Object Expected -ceq $e.sig)
    if($e.module -eq 'BusCombat.dll' -and $rows.Count -eq 1 -and $rows[0].Status -eq 'mod-only'){
        $results.Add($e.sig,'Framework')
        continue
    }
    $ok=@($rows|Where-Object {$_.Status -ceq 'candidate' -and $_.Static -ceq $e.static -and $_.Observed -ceq $signature})
    $verdict=if($ok.Count -ne 1){'Mismatch'}elseif($ok[0].Token -cne $e.token){'TokenChanged'}else{'Matched'}
    $results.Add($e.sig,$verdict)
}
foreach($group in ($refs|Group-Object Mod)){
    $checks=@($group.Group|ForEach-Object {$results[$_.Signature]})
    [PSCustomObject]@{Mod=$group.Name;Matched=@($checks|Where-Object {$_ -eq 'Matched'}).Count
        Framework=@($checks|Where-Object {$_ -eq 'Framework'}).Count;Total=$checks.Count}
}
$bad=@($results.Keys|Where-Object { $results[$_] -notin 'Matched','Framework' })
if($bad.Count){foreach($key in $bad){Write-Warning "$($results[$key]) $key"};throw "有 $($bad.Count) 个声明需复核"}
if(!$refs.Count -or !$results.Count -or ($refs|Where-Object {!$results.ContainsKey($_.Signature)})){throw '报告不完整'}
Write-Host "确认匹配 $(@($results.Values|Where-Object {$_ -eq 'Matched'}).Count) 个不同的游戏或 Unity 方法，未执行补丁。"
