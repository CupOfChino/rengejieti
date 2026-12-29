#Requires -Version 7.2
param([string]$Game,[string]$Code,[string]$Package,[string]$WorkshopRoot)
$ErrorActionPreference='Stop'
$repo=[IO.Path]::GetFullPath("$PSScriptRoot/../../..")
$env:TMP=$env:TEMP=[IO.Directory]::CreateDirectory("$PSScriptRoot/../temp").FullName
$manifest=Get-Content -LiteralPath "$Package/mod.json" -Raw|ConvertFrom-Json
if ($manifest.id -cne 'cupofchino.BusCoop' -or $manifest.entryAssembly -cne 'BusCoop.dll' -or
    $manifest.clientOnly -ne $false -or !$manifest.enabled -or @(Get-ChildItem -LiteralPath $Package -Force).Count -ne 2) {
    throw '联机补丁内容或入口声明错误'
}
Add-Type -TypeDefinition @'
using System;
using System.IO;
using System.Reflection;
using System.Runtime.Loader;
using System.Collections.Generic;
public class CoopTestProxy : DispatchProxy {
    public static List<string> Calls = new List<string>();
    protected override object Invoke(MethodInfo m, object[] args) {
        Calls.Add(m.Name);
        return m.ReturnType == typeof(void) ? null : Activator.CreateInstance(m.ReturnType);
    }
    public static Assembly Load(string file) {
        using(var f=File.OpenRead(file))return AssemblyLoadContext.Default.LoadFromStream(f);
    }
    public static void Setup(string[] dirs) {
        AssemblyLoadContext.Default.Resolving+=(ctx,name)=>{
            if(name.Name.StartsWith("System.") || name.Name.EndsWith(".resources"))return null;
            foreach(string root in dirs) {
                string p=Path.Combine(root,name.Name+".dll");
                if(File.Exists(p+".bytes"))return Load(p+".bytes");
                if(File.Exists(p))return Load(p);
            }
            return null;
        };
    }
}
'@
[CoopTestProxy]::Setup(@($Code,"$repo/tools-external/Depersonalization/Managed",
    "$repo/tools-external/Depersonalization/UnityApi","$Game/Depersonalization-Release_Data/StreamingAssets/HotfixBaseline/pc/aot_meta"))
$data=[CoopTestProxy]::Load("$Code/Project.Data.Runtime.dll.bytes")
$runtime=[CoopTestProxy]::Load("$Code/Project.Scripts.Runtime.dll.bytes")
$asm=[CoopTestProxy]::Load("$Package/BusCoop.dll")
if ($asm.GetReferencedAssemblies().Name -match 'BusCombat|BepInEx|Harmony|RienPartner|ValennaBattle|XinEditor') {throw '发现单机运行库依赖'}
foreach($name in 'ShinSequence','ShinPlayer','ShinAttachment'){
 [void]$asm.GetType("XinEditor.$name",$true)
}
$loader=$runtime.GetType('ProjectX.Modding.RuntimeModLoader',$true)
$resolve=$loader.GetMethod('ResolveEntryTypes',[Reflection.BindingFlags]'NonPublic,Public,Static')
$types=$resolve.Invoke($null,@($asm,$manifest.entryType,$manifest.name,"$Package/BusCoop.dll"))
if($types.Length -ne 1 -or $types[0].FullName -cne $manifest.entryType){throw '官方加载器未能解析唯一入口'}
$entry=[Activator]::CreateInstance($types[0])
function New-CoopProxy([string]$id){
 [Reflection.DispatchProxy]::Create($data.GetType("ProjectX.Modding.$id",$true),[CoopTestProxy])
}
$ctxType=$data.GetType('ProjectX.Modding.ModContext',$true)
$ctor=$ctxType.GetConstructors() |Where-Object {$_.GetParameters().Count -eq 10}
$ctx=$ctor.Invoke(@($manifest.id,$manifest.name,$manifest.version,(New-CoopProxy IModLogger),$null,
    (New-CoopProxy IModHost),$null,(New-CoopProxy IModNetworkChannel),$null,$null))
$entry.OnLoad($ctx)
$entry.OnLoad($ctx)
$entry.OnUnload()
$entry.OnUnload()
foreach($name in 'RegisterHandler','AddUpdateListener','RemoveUpdateListener','AddLateUpdateListener','RemoveLateUpdateListener','UnregisterHandler'){
 $expected=if($name -in 'RegisterHandler','UnregisterHandler','AddLateUpdateListener','RemoveLateUpdateListener'){2}else{1}
 if(@([CoopTestProxy]::Calls|Where-Object {$_ -ceq $name}).Count -ne $expected){throw "入口生命周期错误 $name"}
}
'官方 ResolveEntryTypes、ModContext、重复加载卸载与收发通道登记检查通过'

$hooks=$data.GetType('ProjectX.Modding.ModHooks',$true)
$hooks::TryIndexAssembly($runtime)
$fightType=$runtime.GetType('Game.BattleFightContent',$false) ?? $data.GetType('Game.BattleFightContent',$true)
foreach($rpc in 'ServerCancelActionSelectionTransaction','ServerSetPlayerActionReady'){
 $arity=if($rpc -eq 'ServerSetPlayerActionReady'){6}else{3}
 if(!($fightType.GetMethods([Reflection.BindingFlags]'Public,NonPublic,Static') | Where-Object {$_.Name -eq $rpc -and $_.GetParameters().Length -eq $arity})){throw "静态撤回入口已变更 $rpc"}
}
$partner=$runtime.GetType('PartnerRoleData',$false) ?? $data.GetType('PartnerRoleData',$true)
if($partner.BaseType.Name -ne 'HeroRoleData'){throw "角色数据继承关系变化，复核伙伴行装分支"}
$args0=[string[]]@('MOD.EBattleSkillTrigger','BattleSkillEvent.ParamTransmitionData','DiceResultData')
[int]$id=-1;[string]$reason=''
$ok=$hooks::TryResolveHookId('BattleActiveBehaviorData','TriggeOptionEffect',$args0,[ref]$id,[ref]$reason)
if(!$ok){throw "无法解析行动入口 $reason"}
$flags=[Reflection.BindingFlags]'NonPublic,Instance'
try {
 $types[0].GetMethod('BindKitLookup',$flags).Invoke($entry,@())
 $mapped=$types[0].GetField('kitNumbers',$flags).GetValue($entry)
 $known=$types[0].GetField('kitKeys',[Reflection.BindingFlags]'NonPublic,Static').GetValue($null)
 if($mapped.Count -ne $known.Count -or !$mapped.ContainsValue(885157)){throw '物品派生编号映射缺失'}
 foreach($lookup in 'Find','FindAsync','TryFindQuiet'){
  if(!$hooks::TryResolveHookId('ItemResFactory',$lookup,[string[]]@('System.Int32'),[ref]$id,[ref]$reason) -or
     !$hooks::HasHook($id)){throw "物品工厂未绑定 $lookup $reason"}
 }
 "官方物品编号 $($mapped.Count) 项，冷读档三条查表入口与伙伴继承关系通过"
}finally{$types[0].GetMethod('RemoveKitLookup',$flags).Invoke($entry,@())}
$post=$types[0].GetMethod("ActionFinished",$flags).CreateDelegate($data.GetType("ProjectX.Modding.ModPostfixHandler"),$entry)
try{
 if(!$hooks::Register('BattleActiveBehaviorData','TriggeOptionEffect',$null,$post,$args0,'BusCoop.OfflineTest',$null,0)){throw '行动入口绑定失败'}
 '官方行动入口注册通过'
}finally{$hooks::UnregisterOwner('BusCoop.OfflineTest')}

$owner='cupofchino.BusCoop.media'
try{
 $types[0].GetField('cast',$flags).SetValue($entry,[Enum]::ToObject($asm.GetType('BusCoop.Cast'),[byte]31))
 $types[0].GetMethod('RegisterMenu',$flags).Invoke($entry,@())
 if(!$types[0].GetField('menuHooks',$flags).GetValue($entry)){throw '未能登记手牌菜单及按钮回调'}
 foreach($flag in 'multi','server'){$types[0].GetField($flag,$flags).SetValue($entry,$true)}
 $types[0].GetMethod('RegisterSupplies',$flags).Invoke($entry,@())
 if(!$types[0].GetField('suppliesReady',$flags).GetValue($entry)){throw '补给、醉酒与副手检定入口未能完整登记'}
 '官方补给使用、伏特加治疗、醉酒、装备伤害倍率与副手检定入口通过'
 $types[0].GetMethod('RegisterSlots',$flags).Invoke($entry,@())
 if(!$types[0].GetField('slotHooks',$flags).GetValue($entry)){throw '多槽客户端或房主入口未能完整登记'}
 '官方多槽选招、取消、准备、执行、角色事件入口与原生委托通过'
 foreach($flag in 'heart','domain'){$types[0].GetField($flag,$flags).SetValue($entry,$true)}
 $types[0].GetMethod('RegisterCombat',$flags).Invoke($entry,@())
 if(!$types[0].GetField('combatHooks',$flags).GetValue($entry)){throw '未能完整登记房主战斗回调'}
 $phaseArgs=[string[]]@('Game.BattleRole','EBuffTriggerType','System.Object[]')
 if(!$hooks::TryResolveHookId('GameNetRoleTriggerDispatcher','TriggerBuffFlow',$phaseArgs,[ref]$id,[ref]$reason) -or
    !$hooks::HasHook($id)){throw "未挂接角色效果队列外层 $reason"}
 if($hooks::TryResolveHookId('Game.BattleRole','TriggerBuffs',[string[]]$phaseArgs[1..2],[ref]$id,[ref]$reason) -and
    $hooks::HasHook($id)){throw '仍在角色队列内部等待战斗阶段任务'}
 if($types[0].GetField('inRoleEffect',$flags).GetValue($entry).Invoke()){throw '空闲环境误判为角色效果嵌套'}
 '官方回合入口位于角色效果队列外层，嵌套判断委托可用'
 '心、领域、行动、回合、状态增减层、手牌、攻击判定及强制闪避过滤回调均已登记'
}finally{$hooks::UnregisterOwner($owner)}

# 从实际编译的候选读取技能清单。骰面取自对应角色工程，防止联机适配跟丢单机的基础段数。
$statics=[Reflection.BindingFlags]'NonPublic,Static'
$casters=$asm.GetType('BusCoop.Cast',$true)
$cards=$asm.GetType('BusCoop.PartyCards',$true)
$ids=[int[]]@($cards.GetMethod('Skills',$statics).Invoke($null,@([Enum]::ToObject($casters,[byte]31))))
if ($ids.Length -ne 23 -or ($ids|Sort-Object -Unique).Count -ne 23) {throw '角色技能数量不符'}
if ($WorkshopRoot) {
  # 用候选 DLL 的实际资源索引读本机订阅，不建立 Unity 对象。
  $packType=$asm.GetType('BusCoop.StrikePack',$true)
  $instance=[Reflection.BindingFlags]'NonPublic,Instance'
  $ctor=$packType.GetConstructors($instance)[0]
  foreach($name in 'RienPartner','ValennaBattle'){
    $index=$name -eq 'RienPartner'
    $dir=Join-Path $WorkshopRoot $(if($index){'3856165907'}else{'3845388588'})
    $modInfo=Get-Content -LiteralPath "$dir/mod.json" -Raw|ConvertFrom-Json
    if ($modInfo.id -ne "cupofchino.$name") {throw "订阅身份不匹配 $name"}
    $folder=Split-Path (Join-Path $dir $modInfo.entryAssembly)
    $pack=$ctor.Invoke([object[]]@("$folder","$name"))
    $shots=$packType.GetField('Shots',$instance).GetValue($pack)
    $poses=$packType.GetField('Poses',$instance).GetValue($pack)
    if (!$shots.Count -or (!$index -and !$poses.Count)) {throw "角色分镜或姿势索引缺失 $name"}
    $frames=0
    foreach($animation in $poses.Values){ foreach($pose in $animation){
      if(!(Test-Path -LiteralPath $pose.Item1 -PathType Leaf)){throw "未找到人物姿势 $($pose.Item1)"}
      $frames++
    }}
    if($index){
      # 里恩的攻击牌随机抽取武器，实际音轨由武器分镜查找。
      $moves=$asm.GetType('RienPartner.RienMoves',$true)
      $audios=@(foreach($row in $moves.GetField('Pool',$statics).GetValue($null)){
        foreach($clip in $row){
          $source=$moves.GetMethod('Source',$statics).Invoke($null,@([int]$clip))
          if ($source -ge $shots.Count -or $null -eq $shots[$source]){throw "里恩分镜越界 $clip"}
          $moves.GetMethod('AudioId',$statics).Invoke($null,@([int]$clip))
        }
      })
    }else{$audios=@($ids|Where-Object {$_ -lt 886121})}
    $missing=@(foreach($audioId in $audios){
      if(!$packType.GetMethod('Sound',$instance).Invoke($pack,@([int]$audioId,0))){$audioId}
    })
    if ($missing.Count){throw "未匹配到 $name 本机音效 $missing"}
    if($index){"已用候选读取里恩本机订阅，分镜表 $($shots.Count) 项，武器分镜与音轨 $($audios.Count) 项"}
    else{"已用候选读取师徒本机订阅，外部姿势帧 $frames，技能音轨 $($audios.Count) 项"}
  }
}
$valenna=Join-Path $PSScriptRoot '../../boss战 瓦伦希娜'
$source=Get-Content -LiteralPath "$valenna/src/StrikeResolution.cs" -Raw
$group=[regex]::Match($source,'(?s)int\[\]\[\] Dice\s*=\s*\{(.*?)\};')
$sets=[regex]::Matches($group.Groups[1].Value,'new\[\]\s*\{([0-9, ]+)\}')
$master=@(885121,885124,885125,885126,885127,885128,885129)
if ($sets.Count -ne $master.Count) {throw '复核瓦伦希娜的基础伤害骰配置'}
$lucio=(Get-Content -LiteralPath "$valenna/resource/lucio-shows.json" -Raw|ConvertFrom-Json).shows
$dice=$asm.GetType('BusCoop.Combat',$true).GetMethod('Faces',$statics)
foreach($n in $ids){
 if ($n -ge 886121) {continue}
 $actual=$dice.Invoke($null,@([int]$n)) -join ','
 if ($n -lt 885300){
    $at=[array]::IndexOf($master,[int]$n)
    $expected=$sets[$at].Groups[1].Value.Replace(' ','')
 }else{
    $expected=($lucio|Where-Object id -eq $n).dice -join ','
 }
 if ($actual -cne $expected) {throw "技能 $n 的分段骰面不一致"}
}
'候选 23 项角色技能清单、师徒 11 项基础骰面与源码对照通过'

$bf=$runtime.GetType('BuffData',$true)
$table=$runtime.GetType('MOD.BuffTableData',$true)
$stat=[System.Runtime.CompilerServices.RuntimeHelpers]::GetUninitializedObject($bf)
$cfg=[System.Runtime.CompilerServices.RuntimeHelpers]::GetUninitializedObject($table)
$cfg.Id=880901
$cfg.Events=[Activator]::CreateInstance($table.GetField('Events').FieldType)
$field=$bf.GetField('_config',$flags)
$field.SetValue($stat,$cfg)
$stat.Id=880901
$ht=$asm.GetType("BusCoop.Hearts",$true)
$hbind=$ht.GetMethod('Bind',[Reflection.BindingFlags]'Static,NonPublic')
$probe=[int[]]@(32,3,2,25,0,0,0,0,0,40,0,0,0,1,2,2,3,3,3,11,1)
$hbind.Invoke($null,@($stat,$probe,$null,'p'))
$new=$field.GetValue($stat)
if ($cfg.Events.Count -ne 0 -or $new.Arrts.Count -ne 3 -or $new.Events.Count -ne 4 -or
    $new.Arrts[0].RoleExAttr.Value -ne '32' -or !$new.Arrts[0].IsTrackSource -or
    $new.Events[0].Funcs[0].Data.ReductionList.Count -ne 3 -or
    $new.Events[1].Funcs[0].Percent -ne [float](-0.4) -or $new.Events[2].EBuffTrigger.ToString() -ne 'Damage'){
    throw '官方心状态实例构造失败'
}
'官方 BuffData 私有副本与两条附加事件构造通过'

$damageType=$runtime.GetType('CoreHelper+DamagePercentChanges',$true)
$methods=[Reflection.BindingFlags]'Public,NonPublic,Instance'
foreach($factor in @(-0.4,0.4)){
 $state=$damageType.GetConstructors($methods)[0].Invoke(@([long]100,[float]100))
 $damageType.GetMethod('AddPercent',$methods).Invoke($state,@([float]$factor))
 $score=$damageType.GetMethod('Apply',$methods).Invoke($state,[object[]](,$null))
 if($score -ne 100+100*$factor){throw "官方伤害倍率不符 $score"}
 "官方伤害 100，倍率修正 $factor，结果 $score"
}
