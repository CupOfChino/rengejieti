#Requires -Version 7.2
# 独立 pwsh 运行。模拟游戏对象，实际编译公共状态源码。可传候选目录复查打包表。
param([string]$Items,[string]$CecilPath)
$ErrorActionPreference='Stop'
$root=(Get-Item -LiteralPath "$PSScriptRoot/..").FullName
$env:TMP=$env:TEMP=[IO.Directory]::CreateDirectory("$root/temp/可直接删除/公共状态测试").FullName
$files=@("$PSScriptRoot/BattleSupportCases.cs","$root/src/Ampules.cs","$root/src/BattleSupport.cs","$root/src/SupportHooks.cs")
Add-Type -LiteralPath $files -CompilerOptions '/define:DEP_CURRENT'
$count=[BusCombat.BattleSupport]::Run().GetAwaiter().GetResult()
Write-Output "PASS $count 项公共结算检查"
$src=Get-Content -Raw -LiteralPath "$root/src/BattleStatus.cs"
$loc=Get-Content -Raw -LiteralPath "$root/resource/status/localization.json"|ConvertFrom-Json -AsHashtable
$folders=@($root)
if($Items){$folders+="$Items/3854908953"}
foreach($folder in $folders){
    $assets="$folder/Project_Depersonal/Assets/Resources"
    $raw=Get-Content -Raw -LiteralPath "$assets/Config/InternalConfigure.txt"
    $map=($raw -replace '(?m)^(\s*)(\d+):','$1"$2":'|ConvertFrom-Json -AsHashtable).ResourceReferenceConfigure.value.ResourceMap['1007']
    $names='HeatDeviceId','BloodBarrierId','BloodShieldId','AmpuleId'
    $max=9999,600,300,9999
    foreach($i in 0..3){
        $id=97264029+$i
        $b=(Get-Content -Raw -LiteralPath "$assets/Config/Game/Buff/$id.txt"|ConvertFrom-Json).Data.value
        if($src -notmatch "$($names[$i])\s*=\s*$id\b" -or $b.Id -ne $id -or $b.MaxLayer -ne $max[$i] -or
            $b.Arrts.Count -or $b.Events.Count -or !$b.IsShowUI){throw "状态表 $id"}
        $key=$b.IconPathReference.Key
        $match=@($map|Where-Object Key -ceq $key)
        if($match.Count -ne 1 -or $key -notlike 'bus97264_*'){throw "图标索引 $key"}
        $png=[IO.File]::ReadAllBytes("$assets/../$($match[0].Path)$($match[0].Ext)")
        if([BitConverter]::ToString($png,0,8) -ne '89-50-4E-47-0D-0A-1A-0A'){throw "PNG $id"}
        foreach($field in 'Name','Des'){
            $k="bus97264.Buff.$id.$field"
            if($b.$field.TarKey -cne $k -or $b.$field.InputText -cne $loc[$k].zh -or !$loc[$k].en){throw "双语 $k"}
            foreach($lang in 'zh','en'){
                foreach($link in [regex]::Matches($loc[$k][$lang],'\[\[buff:(\d+)\]\]')){
                    if(!(Test-Path -LiteralPath "$assets/Config/Game/Buff/$($link.Groups[1].Value).txt")){throw "失效链接 $link"}
                }
            }
        }
    }
    Write-Output "PASS 公共状态编号、数据表、双语与图标 $folder"
}
if($Items -and $CecilPath){
    [void][Reflection.Assembly]::LoadFrom((Get-Item -LiteralPath $CecilPath).FullName)
    $bus="$Items/3854908953/Bus"
    $bind=Get-Content -LiteralPath "$bus/bind.tsv"
    foreach($key in 'Game.BattleRole SetDamage','Game.BattleRole SetLiftState','Game.BattleRole OnHit',
        'Game.BattleRole TriggerBuffs','BuffData get_Description','Game.BattleFightContent UninstallOnRestart','Game.BattleFightContent UnInstall'){
        $owner,$method=$key.Split(' ')
        if(@($bind|Where-Object {$a=$_.Split([char]9);$a[1] -ceq $owner -and $a[2] -ceq $method}).Count -ne 1){
            throw "入口缺失或重复 $key"
        }
    }
    $site=@(Get-Content -LiteralPath "$bus/transforms.tsv"|Where-Object {$_ -match '\sBusCombat\.DeferredDamageNumbers\+HealthNumberWait\sReadLimit$'})
    if($site.Count -ne 1){throw '锁血顺序桥接异常'}
    $name='Invoke'+($site[0] -split '\s')[0]
    $token=(($bind -match 'RoleData\+<_ChangeAttr>')[0] -split '\s')[0]
    $pack=[Mono.Cecil.ModuleDefinition]::ReadModule("$bus/rules.bytes")
    $dll=[Mono.Cecil.ModuleDefinition]::ReadModule("$bus/BusCombat.dll.bytes")
    try{
        if(@($dll.AssemblyReferences|Where-Object Name -match 'Valenna|Vergilius|CustomBattleBg|AttackTargetVisualizer').Count){
            throw '框架反向引用了业务模组'
        }
        $api=$dll.GetType('BusCombat.BattleSupport')
        foreach($method in 'ConfigureAmpules','ConfigureShield','ResetBarrier','SpendBarrier','PayBloodCost','ImportValennaSave'){
            if(@($api.Methods|Where-Object {$_.Name -ceq $method -and $_.IsStatic -and $_.IsPublic}).Count -ne 1){throw "丢失公开接口 $method"}
        }
        $rules=@($pack.GetType('BusCombat.Gameplay.Rules').Methods|Where-Object Name -Like "Rule$($token)_*")
        if(!$rules.Count){throw '未生成生命值规则'}
        foreach($rule in $rules){
            $sites=@($rule.Body.Instructions|Where-Object {$_.OpCode.Name -eq 'call' -and $_.Operand.Name -eq $name})
            if($sites.Count -ne 1 -or $sites[0].Next.OpCode.Name -notlike 'brfalse*' -or
                $sites[0].Operand.ReturnType.Name -ne 'AttributeBottomLimitData'){throw "锁血判断位置异常 $($rule.Name)"}
        }
        Write-Output "PASS 独立框架、公开接口和 $($rules.Count) 种生命下限组合"
    }finally{$dll.Dispose();$pack.Dispose()}
}
