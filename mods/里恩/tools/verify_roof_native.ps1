# 用 PowerShell 7 在独立进程检查已编译插件与本机游戏的接口，不加载场景。
param([switch]$CheckCallbacks,[string]$Managed='E:/SteamLibrary/steamapps/common/Depersonalization/Depersonalization-Release_Data/Managed')
$ErrorActionPreference='Stop'
$mod=Split-Path -Parent $PSScriptRoot
$b=Join-Path (Split-Path -Parent $mod) '巴士战斗框架'
$ws='E:/SteamLibrary/steamapps/workshop/content/1477070'
$managed=[IO.Path]::GetFullPath($Managed)
foreach($name in 'UnityEngine.CoreModule','UnityEngine','UnityEngine.AudioModule','UnityEngine.UI','UnityEngine.UIModule','Assembly-CSharp-firstpass','Assembly-CSharp'){
[void][Reflection.Assembly]::LoadFrom("$managed/$name.dll")
}
[void][Reflection.Assembly]::LoadFrom("$ws/2925170762/BepInEx/core/0Harmony.dll")
[void][Reflection.Assembly]::LoadFrom("$ws/2925170762/BepInEx/core/BepInEx.dll")
$bus=[Reflection.Assembly]::LoadFrom([IO.Path]::GetFullPath("$b/plugins/BusCombat.dll"))
$lib=[Reflection.Assembly]::LoadFrom([IO.Path]::GetFullPath("$mod/plugins/RienPartner.dll"))
$slotPlugin=Join-Path (Split-Path -Parent $mod) '多行动槽/plugins/DuoActionSlot.dll'
# 游戏随附的 Harmony 需要 .NET Framework 才能在脱离 Unity 的进程中初始化 AccessTools。
if($CheckCallbacks){
 [Console]::OutputEncoding=[Text.UTF8Encoding]::new($false)
 [void][Reflection.Assembly]::LoadFrom([IO.Path]::GetFullPath($slotPlugin))
 $all=[Reflection.BindingFlags]'Public,NonPublic,Instance,Static'
 $payment=$lib.GetType('RienPartner.Rien+RoofPayment',$true)
 $target=$lib.GetType('RienPartner.Rien',$true).GetField('HurtTarget',$all).GetValue($null)
 $f=$payment.GetMethod('Prefix',$all)
 $fin=$payment.GetMethod('Finalizer',$all)
 $victim=[Runtime.Serialization.FormatterServices]::GetUninitializedObject($f.GetParameters()[0].ParameterType)
 $outer=[object[]]@($victim,[uint32]1,$null,$null)
 $f.Invoke($null,$outer)
 if(![object]::ReferenceEquals($target.Value,$victim)){throw '伤害目标未记录'}
 $inner=[object[]]@($victim,[uint32]0,$null,$null)
 $f.Invoke($null,$inner)
 if($null -ne $target.Value){throw '零伤害附带混乱'}
 $fin.Invoke($null,[object[]]@($inner[3]))
 if(![object]::ReferenceEquals($target.Value,$victim)){throw '嵌套伤害状态未恢复'}
 $fin.Invoke($null,[object[]]@($outer[3]))
 if($null -ne $target.Value){throw '保护窗口未关闭'}
 '受伤范围检查通过，零伤害、嵌套和退出均正确'
 $main=$lib.GetType('RienPartner.Rien',$true)
 foreach($key in 'SlotCount','SlotData','EditRoofSlot','BaseSlots'){
  $api=$main.GetField($key,$all).GetValue($null)
  if($null -eq $api){throw "Slot binding $key"}
  "$key -> $($api.Method.Name)"
 }
 # 仅在这个独立的 CLR 验证进程内布置原生队列，不启动 Unity 或访问用户存档。
 function New-RoofTestObject([type]$type){[Runtime.Serialization.FormatterServices]::GetUninitializedObject($type)}
 function New-RoofTestUnit {
  $unit=New-RoofTestObject ([Game.BattleRole])
  $unit.Data=New-RoofTestObject ([RoleData])
  $unit.Data.Hp=[VariableData[int]]::new()
  $unit.Data.Hp.Assign(12,0,12)
  $unit.Data.RoleTags=[Activator]::CreateInstance([RoleData].GetField("RoleTags").FieldType)
  return $unit
 }
 $world=New-RoofTestObject ([GameWorld])
 $fight=New-RoofTestObject ([Game.BattleFightContent])
 $fight.Room=New-RoofTestObject ($fight.GetType().GetField('Room').FieldType)
 $fight.Allies=[Collections.Generic.List[Game.BattleRole]]::new()
 $world.FightContent=$fight
 if([Singleton[GameWorld]]::HasInstance){throw "测试进程已有 GameWorld"}
 [Singleton[GameWorld]]::Instance=$world
 try{
  $one=New-RoofTestUnit
  $one.IsHero=$true
  $other=New-RoofTestUnit
  $spider=New-RoofTestUnit
  $spider.IsSummonRole=$true
  $enemy=New-RoofTestUnit
  $fight.Allies.Add($one)
  $fight.Allies.Add($spider)
  $company=$main.GetMethod("HasCompany",$all)
  if($company.Invoke($null,@($one))){throw '召唤物维持了锁血'}
  $pool=@($main.GetMethod("Opposite",$all).Invoke($null,@($enemy))|Where-Object {$_ -ne $one})
  if($pool.Count -ne 1 -or $pool[0] -ne $spider){throw '召唤物未进入指令队列'}
  $fight.Allies.Add($other)
  if(!$company.Invoke($null,@($one))){throw '漏掉非召唤队友'}
  $other.Data.Hp.Add(-12)
  if($company.Invoke($null,@($one))){throw '倒地后仍然续刃'}
  '原生阵容验证通过，蜘蛛是唯一非良秀目标，无法维持血缘锁血或续刃'
  $invest=$main.GetMethod("Investigator",$all)
  $guest=New-RoofTestObject ([Game.BattleNpcRole])
  $guest.Data=New-RoofTestObject ([NpcRoleData])
  $guest.IsHeroNpc=$true
  $fight.Allies.Add($guest)
  if(!$invest.Invoke($null,@($one)) -or !$invest.Invoke($null,@($guest)) -or $invest.Invoke($null,@($spider))){throw 'Malkuth 调查员识别'}
  $guest.IsPartner=$true
  if($invest.Invoke($null,@($guest))){throw '伙伴混入调查员'}
  $guest.IsPartner=$false
  $guest.IsSummonRole=$true
  if($invest.Invoke($null,@($guest))){throw '召唤混入调查员'}
  $guest.IsSummonRole=$false
  $fight.SequenceList=[Collections.Generic.List[Game.BattleRole]]::new()
  $finish=$main.GetMethod("EndAllActions",$all)
  $fight.CurActionRole=$enemy
  foreach($who in @($enemy,$one,$other,$guest)){$fight.SequenceList.Add($who)}
  $finish.Invoke($null,@($fight,$one))
  if($fight.SequenceList.Count -ne 4){throw '非队首误清'}
  $finish.Invoke($null,@($fight,$enemy))
  if($fight.SequenceList.Count -ne 1 -or $fight.SequenceList[0] -ne $enemy){throw '多槽队列未保留队首'}
  $fight.SequenceList.RemoveAt(0)
  $finish.Invoke($null,@($fight,$enemy))
  if($fight.SequenceList.Count -ne 0){throw '空队列'}
  '跟队调查员、伙伴、召唤物区分通过，强技保留当前角色且跳过剩余队列'
  # .NET Framework 不支持 Unity mscorlib 中 SlotManager 的 Queue 类型。
  # 只在离线进程内将两个读取委托指向插件原有的 SlotState，模拟已排好的五槽。
  $slotAssembly=$main.GetField('BaseSlots',$all).GetValue($null).Method.DeclaringType.Assembly
  $stateType=$slotAssembly.GetType('DuoActionSlot.SlotState',$true)
  $entryType=$slotAssembly.GetType('DuoActionSlot.SlotEntry',$true)
  $slotState=[Activator]::CreateInstance($stateType,$true)
  $list=$stateType.GetField('Slots',$all).GetValue($slotState)
  $testUnit=New-RoofTestUnit
  for($i=0;$i -lt 5;$i++){
    $slot=New-RoofTestObject ([BattleActiveBehaviorData])
    $slot.BattleSkillData=New-RoofTestObject ([Game.SkillData.BattleSkillData])
    $slot.BattleSkillData.Id=if($i -eq 1){886121}else{886133}
    $slot.ActionFinish=$i -eq 4
    $entry=[Activator]::CreateInstance($entryType,$true)
    $entryType.GetField('Data',$all).SetValue($entry,$slot)
    $list.Add($entry)
  }
  $dataField=$main.GetField('SlotData',$all)
  $countField=$main.GetField('SlotCount',$all)
  $existingData=$dataField.GetValue($null)
  $existingCount=$countField.GetValue($null)
  $slotRead=[Func[Game.BattleRole,int,BattleActiveBehaviorData]]{param($r,$n) $stateType.GetMethod('GetData',$all).Invoke($slotState,@($n))}
  $slotSize=[Func[Game.BattleRole,int]]{param($r) $stateType.GetProperty('SlotCount',$all).GetValue($slotState,$null)}
  try{
    $dataField.SetValue($null,$slotRead)
    $countField.SetValue($null,$slotSize)
    $testUnit.CurrentBehaviourData=$slotRead.Invoke($testUnit,0)
    $count=$main.GetMethod('CountCounters',$all)
    if($count.Invoke($null,@($testUnit)) -ne 3){throw '反击槽引用重复或计入非反击槽'}
    $capture=$main.GetMethod('CaptureCounters',$all)
    $snapshot=New-RoofTestObject ($capture.GetParameters()[1].ParameterType)
    $capture.Invoke($null,@($testUnit,$snapshot))
    $testUnit.CurrentBehaviourData.ActionFinish=$true
    $capture.Invoke($null,@($testUnit,$snapshot))
    if($count.Invoke($null,@($testUnit)) -ne 2 -or $snapshot.CounterSlots -ne 3){throw '已执行反击改变本轮锁定槽数'}
    '五槽混排及首槽去重通过，三个有效反击槽在执行后保留本轮计数'
  }finally{
    $dataField.SetValue($null,$existingData)
    $countField.SetValue($null,$existingCount)
  }
  $world.GameInstance=New-RoofTestObject ([WorldInstance])
  $world.GameInstance.CreateInfo=New-RoofTestObject ([GameWorldCreateInfo])
  $record=New-RoofTestObject ([ModuleRecordData])
  $world.GameInstance.CreateInfo.RecordData=$record
  $enemy.Data.ConfigId=886301
  $one.Data.ConfigId=886101
  $cancel=$lib.GetType('RienPartner.Rien+KeepRoofAction',$true).GetMethod('Postfix',$all)
  $force=$lib.GetType('RienPartner.Rien+KeepForcedRoofAction',$true).GetMethod('Postfix',$all)
  $opt=New-RoofTestObject ([BattleSkillEvent.ClearCurrentActionOption])
  $opt.IsForce=$true
  $skill=New-RoofTestObject ([Game.SkillData.BattleSkillData])
  foreach($module in @('RIENBOSS','OTHER')){
    $record.ModuleKey=$module
    foreach($actor in @($enemy,$one)){
      $skill.Role=$actor
      $values=[object[]]@($skill,$true)
      $cancel.Invoke($null,$values)
      $blocked=$actor -eq $enemy -and $module -eq 'RIENBOSS'
      if($values[1] -eq $blocked){throw '可取消判定越界'}
    }
    $targets=[Collections.Generic.List[Game.BattleRole]]::new()
    $targets.Add($enemy)
    $targets.Add($one)
    $values=[object[]]@($opt,$null,$targets)
    $force.Invoke($null,$values)
    if(!$values[2].Contains($one) -or ($values[2].Contains($enemy) -eq ($module -eq 'RIENBOSS')) -or $targets.Count -ne 2){throw '诱敌混合目标错误'}
  }
  # 对决只借原生选招列表。选卡、选中里恩均不能替代最后一次下令。
  $record.ModuleKey='RIENBOSS'
  $duelType=$lib.GetType('RienPartner.Rien+DuelBoard',$true)
  $endType=$lib.GetType('RienPartner.Rien+FinaleState',$true)
  $end=[Activator]::CreateInstance($endType,$true)
  $end.Lead=$one
  $one.Data.BattleSkills=[Collections.Generic.List[Game.SkillData.BattleSkillData]]::new()
  $one.Data.BattleSkills.Add($skill)
  $one.CurrentBehaviourData=New-RoofTestObject ([BattleActiveBehaviorData])
  $a=$one.CurrentBehaviourData
  $a.Self=$one
  $a.ActionType=[EBattleActionType]::Attack
  $a.Targets=[Collections.Generic.List[Game.BattleRole]]::new()
  $duel=$duelType.GetConstructors($all)[0].Invoke([object[]]@($fight,$end,$enemy))
  $end.Board=$duel
  $table=$main.GetField('Finales',$all).GetValue($null)
  $table.Add($fight,$end)
  try{
    $menu=$lib.GetType('RienPartner.Rien+DuelMenu',$true).GetMethod('Cards',$all)
    $cards=$menu.Invoke($null,@($one.Data))
    if($cards.Count -ne 1 -or $cards[0].Config.Name.InputText -ne '森罗炎象' -or $cards[0].Config.NeedDice -or
       $cards[0].Config.MaxSelectCount -ne 1 -or $cards[0].Config.TargetSelectDatas[0].TargetType.ToString() -ne 'Enemy_Single'){throw '终局攻击菜单错误'}
    $cards[0].UpdateValidTargetSelectData($one)
    if(!$cards[0].CurValidTargetSelectData -or $cards[0].Config.ActionType -ne [EBattleActionType]::Attack){throw '终局卡目标不生效'}
    $a.BattleSkillData=$cards[0]
    if($duel.Confirmed()){throw '选中技能就触发'}
    $a.Targets.Add($enemy)
    if($duel.Confirmed()){throw '选中里恩就触发'}
    $one.IsActionDecision=$true
    if(!$duel.Confirmed()){throw '确认下令未触发'}
    $a.Targets[0]=$guest
    if($duel.Confirmed()){throw '错误目标触发终局'}
    $a.Targets[0]=$enemy
    $a.BattleSkillData=$skill
    if($duel.Confirmed()){throw '其他技能触发终局'}
    $slots=$lib.GetType('RienPartner.Rien+DuelSlots',$true).GetMethod('Postfix',$all)
    foreach($actor in @($one,$enemy,$guest)){
       $argsD=[object[]]@($actor,5)
       $slots.Invoke($null,$argsD)
       if($argsD[1] -ne $(if($actor -eq $guest){5}else{1})){throw '终局未收束为双方单槽'}
    }
    $drop=$main.GetMethod("DropRemaining",$all)
    foreach($actor in @($one,$enemy,$guest)){$fight.SequenceList.Add($actor)}
    $drop.Invoke($null,[object[]]@($fight.SequenceList,$enemy))
    if($fight.SequenceList.Count -ne 2 -or $fight.SequenceList[0] -ne $one -or $fight.SequenceList[1] -ne $guest){throw '锁血取消了其他人的行动'}
    $fight.SequenceList[0]=$enemy
    $drop.Invoke($null,[object[]]@($fight.SequenceList,$enemy))
    if($fight.SequenceList[0] -ne $enemy){throw '锁血移除了当前执行者'}
    $fight.SequenceList.Clear()
    $one.Data.LifeState=[ELifeState]::Death
    $lib.GetType('RienPartner.Rien+RoofEnding',$true).GetMethod('Prefix',$all).Invoke($null,@($fight))
    if($fight.CurrentResult -ne [Game.EFightResult]::EnemeyWin){throw '良秀位死亡未判负'}
  }finally{
    [void]$table.Remove($fight)
    $one.Data.LifeState=[ELifeState]0
    $one.IsActionDecision=$false
    $fight.CurrentResult=[Game.EFightResult]::None
  }
  if($menu.Invoke($null,@($one.Data))[0] -ne $skill -or $one.Data.BattleSkills.Count -ne 1){throw '临时卡污染原有技能'}
  '终局验证通过，双方单槽、菜单隔离、选中目标后下令、锁血取消排队、良秀死亡判负'
  $motion=$main.GetMethod('RoofMotion',$all)
  $drifts=$bus.GetType('BusCombat.SceneMotion',$true).GetField('definitions',$all).GetValue($null)
  $motion.Invoke($null,@($true))
  try{
    foreach($node in 'rien_roof_floor','rien_roof_rise','rien_roof_fall'){
      $drift=$drifts[$node]
      if(!$drift -or $drift.HoldHorizontalDuringCinema -or !$drift.Distance -or !$drift.Frequency){throw "剧情横移配置错误 $node"}
    }
    if($drifts['rien_roof_rise'].VerticalWrap -le 0 -or $drifts['rien_roof_fall'].VerticalWrap -ge 0){throw '升降方向错误'}
  }finally{$motion.Invoke($null,@($false))}
  '屋顶剧情横移和双向升降配置通过'
  $cast=New-RoofTestObject ([BattleActiveBehaviorData])
  $cast.MagicData=New-RoofTestObject ($cast.GetType().GetField('MagicData').FieldType)
  foreach($module in 'RIENBOSS','OTHER'){
    $record.ModuleKey=$module
    foreach($magic in 6,8,9){
      $cast.MagicData.Id=$magic
      foreach($type in [BattleSkillEvent.BuffChangeOption],[BattleSkillEvent.DirectDamageOption]){
        $values=[object[]]@((New-RoofTestObject $type),$cast,$targets)
        $force.Invoke($null,$values)
        $block=$module -eq 'RIENBOSS' -and $magic -in 6,8
        if(!$values[2].Contains($one) -or $values[2].Contains($enemy) -eq $block -or $targets.Count -ne 2){throw "法术目标过滤异常 $module $magic $type"}
      }
    }
  }
  '法术免疫验证通过，含恐惧注入、虚弱、邪眼二次群伤和其他角色'
  [void][Reflection.Assembly]::LoadFrom("$managed/Newtonsoft.Json.dll")
  $rows=$main.GetMethod('ReadPrologue',$all).Invoke($null,@())
  $create=$main.GetMethod('ProloguePlot',$all)
  if($rows.Length -ne 52){throw '战前对白条数错误'}
  foreach($line in $rows){
    $element=$create.Invoke($null,@($line))
    if($element.KeyData.TarKey -ne "rien.prologue.S950B.$($line.id)"){throw '历史分段编号缺失'}
  $plain=$element.KeyData.InputText
    if(!$plain -or $plain -match '<.*?>' -or $plain.Replace('＜','<').Replace('＞','>') -cne $line.text){throw "对白正文错误 $($line.id)"}
    if($line.speaker -eq '旁白'){
      if(!$element.IsNarrator){throw '战前旁白误作对话'}
    }else{
      $pic=@{'里恩'='father';'良秀'='daughter';'但丁'='manager'}[$line.speaker]
      if($element.RoleNameKeyData.InputText -ne $line.speaker -or $element.HeadSprite.Key -ne "rien_prologue_$pic" -or
        [int]$element.HeadSprite.ReferenceType -ne 1001 -or (($element.RoleDir.ToString() -eq 'Right') -ne ($line.speaker -eq '里恩'))){throw "头像或朝向错误 $($line.id)"}
    }
  }
  '战前对白验证通过，原生 47 条角色对话和 5 条旁白，含两句时钟语'
  [void][Reflection.Assembly]::LoadFrom("$managed/UnityEngine.dll")
  $all=[Reflection.BindingFlags]'Public,NonPublic,Instance,Static'
  $duelMenu=$lib.GetType('RienPartner.Rien+DuelMenu',$true)
  $sources=@($duelMenu.GetMethod('TargetMethods',$all).Invoke($null,@())|ForEach-Object {$_})
  if($sources.Count -ne 2){throw '原生攻击选单读取入口变动'}
  foreach($target in $sources){
    $body=[HarmonyLib.PatchProcessor]::GetOriginalInstructions($target)
    $arguments=[object[]]::new(1)
    $arguments[0]=$body
    $changed=@($duelMenu.GetMethod('Transpiler',$all).Invoke($null,$arguments)|ForEach-Object {$_})
    $calls=@($changed|Where-Object {$_.operand -is [Reflection.MethodInfo] -and $_.operand.Name -eq 'Cards'})
    if(!$calls.Count -or ($changed|Where-Object {$_.operand -is [Reflection.FieldInfo] -and $_.operand.Name -eq 'BattleSkills'})){throw "原生菜单仍读取角色卡组 $target"}
    "终局接口 $($target.DeclaringType.Name) 临时选单入口 $($calls.Count)"
  }
  $method=$lib.GetType('RienPartner.Rien+RoofSkillMoves',$true)
  $target=$method.GetMethod('TargetMethod',$all).Invoke($null,@())
  $body=[HarmonyLib.PatchProcessor]::GetOriginalInstructions($target)
  $before=$body.Count
  $changed=$method.GetMethod('Transpiler',$all).Invoke($null,[object[]]@($body,$target))
  if($changed.Count -ne ($before+3)){throw '没有注入展示卡'}
  $call=@($changed | Where-Object {$_.operand -is [Reflection.MethodInfo] -and $_.operand.Name -eq 'Fill'})
  if($call.Count -ne 1){throw '展示卡设置方法数错误'}
  "新版技能页 $before -> $($changed.Count)"
  $native=$lib.GetType('RienPartner.LocalStoryVoice',$true)
  $bank=$native.GetMethod('Open',$all).Invoke($null,@([IO.Path]::GetDirectoryName($managed)))
  if(!$bank){'未安装配套语音，仅核对对白键'}else{try{
   $dur=0;$cnt=0
   foreach($row in $rows){
     $key=$main.GetMethod('VoiceKey',$all).Invoke($null,@($row))
     if(($row.speaker -in @('里恩','良秀')) -ne [bool]$key){throw '音轨角色错误'}
     if($key -and $key -ne ('S903V-'+(2051+$row.id))){throw '音轨错位'}
     $argsV=[object[]]@(('S903V-'+(2051+$row.id)),[int]0)
     $samples=$native.GetMethod('Read',$all).Invoke($bank,$argsV)
     if($row.speaker -in @('里恩','良秀')){
       if($samples.Length -lt 2400 -or $argsV[1] -ne 48000){throw "音轨异常 $($row.id) $($argsV[1]) $($samples.Length)"}
       $dur+=$samples.Length;$cnt++
     }elseif($samples){throw '旁白错位'}
   }
   if($cnt -ne 45){throw '战前语音缺失'}
   "$cnt 条语音，合计 $([Math]::Round($dur/48000,2)) 秒"
  }finally{$bank.Dispose()}}
  # 走实际 StrickBackProcess 前缀，检查伙伴装备、通关装备、屋顶默认装备和非闪避入口。
  $dodgeHook=$lib.GetType('RienPartner.Rien+DodgeCounter',$true).GetMethod('Prefix',$all)
  $window=$main.GetField('Rolling',$all).GetValue($null)
  $action=New-RoofTestObject ([BattleActiveBehaviorData])
  $defender=New-RoofTestUnit
  $roll=New-RoofTestObject ([DiceResultData])
  $roll.Role=$defender
  $roll.OriginExtraAttr='Dodge'
  $rolls=[Collections.Generic.List[DiceResultData]]::new()
  $rolls.Add($roll)
  $action.GetType().GetField('_targetDices',$all).SetValue($action,$rolls)
  $window.Value=$action
  $record.ModuleKey='RIENBOSS'
  # 直接进入插件使用的原生 OnHit 和 SetDamage 前缀，检查门槛、暴击及锁血顺序。
  $guardState=$main.GetMethod('StateFor',$all).Invoke($null,@($enemy,$true))
  # 在这个 CLR 进程内模拟槽数提供者。开战给 A 后让 B 超速，确认不换人。
  $prepare=$main.GetMethod('PrepareRoofSlots',$all)
  $sr=$main.GetField('BaseSlots',$all)
  $oldReader=$sr.GetValue($null)
  $members=$fight.Allies
  $savedWaves=$fight.CurWaveEnemies
  try{
    $fight.CurWaveEnemies=[Collections.Generic.List[Game.BattleNpcRole]]::new()
    $head=New-RoofTestObject ([Game.BattleNpcRole])
    $head.Data=$enemy.Data
    $fight.CurWaveEnemies.Add($head)
    $holder=$main.GetMethod('StateFor',$all).Invoke($null,@($head,$true))
    $holder.Mistaken=$one
    $holder.Roof=[Activator]::CreateInstance($holder.GetType().GetField('Roof',$all).FieldType,$true)
    $battle=$holder.Roof
    $battle.Round=1
    $battle.PhaseRound=1
    $fast=New-RoofTestUnit
    $few=New-RoofTestUnit
    $friend=New-RoofTestUnit
    $fight.Allies=[Collections.Generic.List[Game.BattleRole]]::new()
    $speed=190
    foreach($u in $one,$fast,$few,$friend,$spider){
      $u.IsHero=$u -ne $friend
      $u.Data.ExtraSpeed=[VariableData[int]]::new()
      $u.Data.ExtraSpeed.Assign($speed,0,250)
      $speed-=25
      $fight.Allies.Add($u)
    }
    $provider=$main.GetMethod('ExtraRoofSlots',$all)
    $testReader=[Func[Game.BattleRole,int]]{param($role) if($role -eq $spider -or $role -eq $friend){throw '非调查员进入槽数统计'}; return 1+$provider.Invoke($null,@($role))}
    $sr.SetValue($null,$testReader)
    $prepare.Invoke($null,@($holder))
    if($battle.Extra -ne $fast -or $battle.SecondExtra){throw '首槽目标错误'}
    $few.Data.ExtraSpeed.Add(80)
    $battle.PhaseRound=2
    $prepare.Invoke($null,@($holder))
    if($battle.Extra -ne $fast){throw '普通回合加槽漂移'}
    $battle.Open=$true
    $battle.PhaseRound=1
    $prepare.Invoke($null,@($holder))
    if($battle.Extra -ne $fast -or $battle.SecondExtra -ne $few -or $battle.SecondSlots -ne 5){throw "转阶段应为5槽，实得 $($battle.SecondSlots)"}
    $null=$fight.Allies.Remove($fast)
    $battle.PhaseRound=2
    $prepare.Invoke($null,@($holder))
    foreach($special in $true,$false){
      $battle.Special=$special
      $expected=if($special){1}else{5}
      if(1+$provider.Invoke($null,@($head)) -ne $expected -or 1+$provider.Invoke($null,@($few)) -ne 2){throw '强技或减员改变普通槽数'}
    }
    '转阶段实测通过，开战固定发一槽、第二次固定发一槽、忽略伙伴及召唤物、减员和强技后还原 5 槽'
  }finally{
    $sr.SetValue($null,$oldReader)
    $fight.CurWaveEnemies=$savedWaves
    $fight.Allies=$members
  }
  $guardState.Round=1
  $guardState.CountersSet=$true
  $guardState.CounterSlots=2
  $direct=$lib.GetType('RienPartner.Rien+Direct',$true).GetMethod('Prefix',$all)
  $contact=$lib.GetType('RienPartner.Rien+Contact',$true)
  foreach($sample in @(@(18,9),@(19,8),@(20,8),@(30,12),@(0,0))){
    $values=[object[]]@($enemy,[uint32]$sample[0],$null)
    $direct.Invoke($null,$values)
    if($values[1] -ne $sample[1]){throw "父辈之后再判反击减伤 $sample → $($values[1])"}
  }
  $hit=New-RoofTestObject ($direct.GetParameters()[2].ParameterType)
  $hit.AddData=New-RoofTestObject ($hit.GetType().GetField('AddData').FieldType)
  $values=[object[]]@($enemy,$null,30,$null,$hit.AddData,$null)
  $contact.GetMethod('Prefix',$all).Invoke($null,$values)
  try{
    if($values[2] -ne 15){throw '尚未结算护甲就已扣反击减伤'}
    foreach($sample in @(@(9,9),@(10,8),@(12,10))){
      $argsHit=[object[]]@($enemy,[uint32]$sample[0],$hit)
      $direct.Invoke($null,$argsHit)
      if($argsHit[1] -ne $sample[1] -or $hit.Damage -ne $sample[1]){throw "最终受击与伤害记录不一致 $sample"}
    }
  }finally{$contact.GetMethod('Finalizer',$all).Invoke($null,@($values[5]))}
  $hit.DamageData=New-RoofTestObject ($hit.GetType().GetField('DamageData').FieldType)
  foreach($sample in @(@('Magic',36,9),@('Magic',40,8),@('Magic',39,8),@('Ordinary',40,16),@('Explosion',40,16))){
    $hit.DamageData.DamageType=$sample[0]
    $values=[object[]]@($enemy,[uint32]$sample[1],$hit)
    $direct.Invoke($null,$values)
    if($values[1] -ne $sample[2] -or $hit.Damage -ne $sample[2]){throw "法术和不足减伤次序错误 $sample → $($values[1])"}
  }
  # 模拟真实装备栏。西装仅加一次，和反击共用父辈、法术减半后的同一个数值。
  $priorGear=$enemy.Data.Equips
  try{
    $enemy.Data.Equips=[Collections.Generic.List[MOD_Dynamic_Item]]::new()
    foreach($id in 886116,886365,886364){
      $item=New-RoofTestObject ([MOD_Dynamic_Item])
      $item.Config=New-RoofTestObject ([MOD.ItemData])
      $item.Config.ItemId=$id
      $enemy.Data.Equips.Add($item)
    }
    $bonus=$lib.GetType('RienPartner.Rien+ExtraDice',$true).GetMethod('Postfix',$all)
    $details=[Collections.Generic.List[MOD.CheckDetailData]]::new()
    $bonus.Invoke($null,@($enemy,$details))
    if(@($details|Where-Object {$_.Id -eq 886116 -and $_.ChangeValue -eq 1}).Count -ne 1){throw '万能工具奖励骰异常'}
    foreach($sample in @(@('Magic',36,8),@('Magic',40,6),@('Ordinary',18,8),@('Ordinary',20,6),@('Ordinary',22,7))){
      $hit.DamageData.DamageType=$sample[0]
      $values=[object[]]@($enemy,[uint32]$sample[1],$hit)
      $direct.Invoke($null,$values)
      if($values[1] -ne $sample[2] -or $hit.Damage -ne $sample[2]){throw "屋顶西装与两槽反击 $sample"}
    }
    $guardState.End=1
    $values=[object[]]@($enemy,[uint32]20,$null)
    $direct.Invoke($null,$values)
    if($values[1] -ne 8){throw '回合结束后西装应继续生效，反击槽减伤应消失'}
  }finally{$enemy.Data.Equips=$priorGear}
  $guardState.End=1
  $hit.DamageData.DamageType='Magic'
  $enemy.Data.BuffList=[Collections.Generic.List[BuffData]]::new()
  $outgoing=$main.GetMethod('PersonalBonus',$all)
  $segment=[Activator]::CreateInstance($outgoing.GetParameters()[0].ParameterType,[object[]]@($enemy,$one,$hit.DamageData,$hit.AddData))
  if($outgoing.Invoke($null,@($segment)).Item2 -ne -150){throw '一阶段假面减伤不为 15%'}
  $wound=New-RoofTestObject ([BuffData])
  $wound.Id=886317
  $wound.CurLayer=4
  $enemy.Data.BuffList.Add($wound)
  foreach($layers in 1,4,5){
    $wound.CurLayer=$layers
    if($outgoing.Invoke($null,@($segment)).Item2 -ne -250){throw "二阶段伤口 $layers 层时减伤不为 25%"}
  }
  '假面减伤 15%、伤口减伤 25% 且不随层数增加通过'
  $values=[object[]]@($enemy,[uint32]80,$hit)
  $direct.Invoke($null,$values)
  if($values[1] -ne 10){throw "第二阶段法术减半异常 $($values[1])"}
  $guardState.Roof=[Activator]::CreateInstance($guardState.GetType().GetField('Roof',$all).FieldType,$true)
  $guardState.Roof.Open=$true
  $enemy.Data.Hp.Add(-1)
  $values=[object[]]@($enemy,[uint32]500,$hit)
  $direct.Invoke($null,$values)
  if($values[1] -ne 1){throw "11 体力受到溢出伤害未锁在 10"}
  $enemy.Data.Hp.Add(-1)
  $values=[object[]]@($enemy,[uint32]500,$hit)
  $direct.Invoke($null,$values)
  if($values[1] -ne 0){throw '已锁血仍受到伤害'}
  $argsStop=[object[]]@($enemy,$one,$null)
  if($dodgeHook.Invoke($null,$argsStop) -or !$argsStop[2].IsCompleted){throw '锁血后仍可反击'}
  if($main.GetMethod('CanRespond',$all).Invoke($null,@($enemy,$one))){throw '锁血后仍可使用不足'}
  if($guardState.Roof.FinalRound -ne $fight.Round){throw '未记住停止行动的回合'}
  $enemy.Data.Hp.Add(2)
  $guardState.Roof=$null
  '终局实测通过，溢出伤害锁 10、后续伤害归零、闪避与不足停止反击'
  $enemy.Data.BuffList.Clear()
  '法术减半验证通过，普通伤害、爆炸、两阶段、反击门槛和取整'
  $values=[object[]]@($enemy,[uint32]20,$null)
  $direct.Invoke($null,$values)
  if($values[1] -ne 10){throw '回合结束后反击减伤未清除'}
  '最终减伤顺序通过，直接伤害、OnHit、两槽、9 与 10 边界、回合末清除'
  foreach($id in @(886111,886119,886361,886362,886301,886112)){
    $owner=if($id -eq 886301){$enemy}else{New-RoofTestUnit}
    $action.Self=$owner
    if($id -ne 886301){
      $item=New-RoofTestObject ([MOD_Dynamic_Item])
      $item.Config=New-RoofTestObject ([MOD.ItemData])
      $item.Config.ItemId=$id
      $field=if($id -in 886119,886362){'Weapons'}else{'Equips'}
      $owner.Data.$field=[Collections.Generic.List[MOD_Dynamic_Item]]::new()
      $owner.Data.$field.Add($item)
    }
    $argsTest=[object[]]@($defender,$owner,$null)
    $allow=$dodgeHook.Invoke($null,$argsTest)
    if($allow -ne ($id -eq 886112) -or (!$allow -and !$argsTest[2].IsCompleted)){throw "双蛇杖闪避反击 $id"}
    $roll.OriginExtraAttr='None'
    if(!$dodgeHook.Invoke($null,$argsTest)){throw '错拦独立反击'}
    $roll.OriginExtraAttr='Dodge'
  }
  $window.Value=$null
  if(!$dodgeHook.Invoke($null,@($defender,$enemy,$null))){throw '错拦窗口之外的反击'}
  '双蛇杖普通闪避回击验证通过，覆盖两版四个形态、屋顶 Boss 和无关装备'
  $hud=New-RoofTestObject ([HUDElement])
  $foreign=New-RoofTestObject ([HUDElement])
  $number=$main.GetField('GuardNumber',$all).GetValue($null)
  $textHook=$lib.GetType('RienPartner.Rien+GuardDamageText',$true).GetMethod('Prefix',$all)
  $number.Value=[ValueTuple[HUDElement,int]]::new($hud,45)
  foreach($test in @(@($foreign,$true,3),@($hud,$false,3),@($hud,$true,45),@($hud,$true,3))){
    $argsTest=[object[]]@($test[0],3,$test[1])
    $textHook.Invoke($null,$argsTest)
    if($argsTest[1] -ne $test[2]){throw '锁血飘字重复或串到其他角色'}
  }
  '受击飘字覆盖一次，其他角色和治疗数字保持原值'
  $one.Data.BattleSkills=[Collections.Generic.List[Game.SkillData.BattleSkillData]]::new()
  foreach($id in @(2,886121,886133,886134,886321,886333,886334)){
    $card=New-RoofTestObject ([Game.SkillData.BattleSkillData])
    $card.Id=$id
    $one.Data.BattleSkills.Add($card)
  }
  $lib.GetType('RienPartner.Rien+RetireRoomCards',$true).GetMethod('Prefix',$all).Invoke($null,@($one.Data))
  if(($one.Data.BattleSkills.Id -join ',') -ne '2,886121,886133,886334'){throw '旧卡回收影响其他卡'}
  '普通及强制取消隔离、混合目标原列表、旧存档技能清理通过'
  # 仅用隔离的原生对象复现物品 Reload 后的持有人切换。两个模板不得共享可变的装备配置。
  $store=New-RoofTestObject ([ResManager])
  $store.Data=New-RoofTestObject ([ResourceConfigurationData])
  $store.ItemFactory=New-RoofTestObject ([ItemResFactory])
  $store.ItemFactory.UGC=[Collections.Generic.List[MOD.ItemData]]::new()
  $previous=if([Singleton[ResManager]]::HasInstance){[Singleton[ResManager]]::Instance}
  [Singleton[ResManager]]::Instance=$store
  try{
    $forms=@{}
    foreach($table in 886111,886119,886361,886362){
      $text=[IO.File]::ReadAllText("$mod/Project_Depersonal/Assets/Resources/Config/Game/Item/$table.txt")
      $source=($text|ConvertFrom-Json).Data.value
      $cfg=New-RoofTestObject ([MOD.ItemData])
      $cfg.ItemId=$table
      $cfg.UniqueKey=$source.UniqueKey
      $cfg.ItemType=[int]$source.ItemType
      $cfg.IsCantDisboard=$source.IsCantDisboard
      if($cfg.ItemType -eq 'Weapon'){
        $cfg.EquipmentConfigData=New-RoofTestObject ([MOD.WeaponConfigData])
        $cfg.Weapon.DoubleWeapon=$source.EquipmentConfigData.DoubleWeapon
      }else{
        $cfg.EquipmentConfigData=New-RoofTestObject ([MOD.EquipConfigData])
        $cfg.Equip.EquipType=[int]$source.EquipmentConfigData.EquipType
      }
      $forms[$table]=$cfg
      $store.ItemFactory.UGC.Add($cfg)
    }
    $rien=New-RoofTestUnit
    $rien.Data=New-RoofTestObject ([PartnerRoleData])
    $rien.Data.ConfigId=886101
    $hero=New-RoofTestUnit
    $restore=$lib.GetType('RienPartner.Rien+StaffReload',$true).GetMethod('Postfix',$all)
    foreach($table in 886111,886361){
      $staff=New-RoofTestObject ([MOD_Dynamic_Item])
      $staff.Config=$forms[$table]
      $staff.Id=$staff.Config.GetUniqueId()
      $staff.SourceKey='keep'
      $staff.Charge=6
      foreach($owner in $rien,$hero,$rien){
        $restore.Invoke($null,@($staff,$owner))
        if($staff.Config.ItemId -ne $table -or $staff.Id -ne $forms[$table].GetUniqueId() -or
           $staff.Config.GetUniqueId() -ne $staff.Id -or $staff.SourceKey -ne 'keep' -or $staff.Charge -ne 6 -or
           ![object]::ReferenceEquals($staff.SourceRole,$owner)){throw "杖的实例或持有人变化 $table"}
        if($owner -eq $rien){
          if(!$staff.Config.Weapon.DoubleWeapon -or !$staff.Config.IsCantDisboard){throw "伙伴武器形态错误 $table"}
        }elseif($staff.Config.Equip.EquipType -ne 'None' -or $staff.Config.IsCantDisboard){throw "调查员普通格形态错误 $table"}
      }
    }
    '读档后两版杖的六次持有人切换、物品编号及使用次数验证通过'
  }finally{[Singleton[ResManager]]::Instance=$previous}
 }finally{[Singleton[GameWorld]]::Instance=$null}
 return
}
$a=$lib.GetType('RienPartner.Rien+RoofLimits',$true).GetMethod("Prefix",[Reflection.BindingFlags]'NonPublic,Static')
$hero=[Runtime.CompilerServices.RuntimeHelpers]::GetUninitializedObject($a.GetParameters()[1].ParameterType)
$hero.CharacterId=886301
$attr=[BaseAttribute]::new()
$fields=@{STR=80;POW=300;CON=2165;DEX=40;INT=60}
foreach($item in $fields.GetEnumerator()){
  $attr.AttrDict[[EHeroAttribute]$item.Key]=[DiceVariableData]::new([int]$item.Value)
}
if($a.Invoke($null,@($attr,$hero))){throw '未覆盖'}
foreach($item in $fields.GetEnumerator()){
 $k=[EHeroAttribute]$item.Key
 $v=$attr.AttrDict[$k];$v.Add("external",-25)
 if($v.Value -ne $item.Value){throw $item.Key}
 $v.Remove("external")
}
$hero.CharacterId=886101
if(!$a.Invoke($null,@($attr,$hero))){throw '影响了伙伴'}
"原生变量 体质 $($attr.GetValue([EHeroAttribute]::CON)) 意志 $($attr.GetValue([EHeroAttribute]::POW)) 敏捷 $($attr.GetValue([EHeroAttribute]::DEX))"
$method=$lib.GetType("RienPartner.Rien").GetMethod('GuardAttributes',[Reflection.BindingFlags]'NonPublic,Static')
$role=[Runtime.CompilerServices.RuntimeHelpers]::GetUninitializedObject([RoleData])
foreach($i in -5,-25,-100,5){
 foreach($extra in "Speed","Dodge","CurrentHp"){
 $d=[MOD.ChangeAttrData]::new()
 $d.RoleAttr.Type=[EHeroAttribute]::STR
 $d.RoleAttr.Value="$i"
 $d.RoleSkill.Type=[Enum]::Parse($d.RoleSkill.Type.GetType(),'Combat')
 $d.RoleSkill.Value="$i"
 $d.RoleExAttr.Type=[Enum]::Parse($d.RoleExAttr.Type.GetType(),$extra)
 $d.RoleExAttr.Value="-25"
 $vals=[object[]]@($role,$d)
 $method.Invoke($null,$vals)
 $z=$vals[1]
 if(($z.RoleAttr.Type -eq 0) -ne ($i -lt 0) -or ($z.RoleSkill.Type -eq 0) -ne ($i -lt 0) -or $z.RoleExAttr.Value -ne "-25" -or $d.RoleAttr.Type -eq 0){throw "混合效果 $i"}
}
}
"混合属性增减检查通过，额外属性保留速度、闪避和体力变化"
# 若本机装有小红神（幼年），读本地状态表的实际条目。测试数据与运行时代码相互独立。
foreach($id in 20261111,20261115){
 $p="$ws/3834157609/Project_Depersonal/Assets/Resources/Config/Game/Buff/$id.txt"
 if(!(Test-Path -LiteralPath $p)){continue}
 $buff=([IO.File]::ReadAllText($p)|ConvertFrom-Json -AsHashtable).Data.value
 $seen=@{}
 foreach($event in $buff.Events){
  foreach($op in $event.Funcs){
   if($op.__type -ne 'MOD.Buff_RoleAttrOption,Assembly-CSharp'){continue}
   foreach($param in $op.Datas){
    if(!$param.RoleAttr.Type -or [int]$param.RoleAttr.Value -ge 0){continue}
    $d=[MOD.ChangeAttrData]::new()
    $d.RoleAttr.Type=[EHeroAttribute][int]$param.RoleAttr.Type
    $d.RoleAttr.Value=$param.RoleAttr.Value
    $d.IsTrackSource=$param.IsTrackSource
    $argsIn=[object[]]@($role,$d)
    $method.Invoke($null,$argsIn)
    if($argsIn[1].RoleAttr.Type -ne 0 -or $argsIn[1].IsTrackSource -ne $d.IsTrackSource -or $d.RoleAttr.Type -eq 0){throw "$id $($d.RoleAttr.Type)"}
    $seen[$d.RoleAttr.Type]=$true
   }
  }
 }
 if($seen.Count -ne $fields.Count){throw "$id 覆盖属性与样例不一致"}
 "读取本机 $($buff.Name.InputText) 的 $($seen.Count) 项削减，逐项拦截通过"
}
$skills=@([Enum]::GetValues([MOD.ChangeAttrData]::new().RoleSkill.Type.GetType())|Where-Object {$_ -ne 0})
foreach($skill in $skills){
 foreach($i in -25,25){
  $d=[MOD.ChangeAttrData]::new()
  $d.RoleSkill.Type=$skill
  $d.RoleSkill.Value="$i"
  $d.RoleAttr.Type=[EHeroAttribute]::INT
  $d.RoleAttr.Value="$(-$i)"
  $argsIn=[object[]]@($role,$d)
  $method.Invoke($null,$argsIn)
  $z=$argsIn[1]
  if($i -lt 0){
   if($z.RoleSkill.Type -ne 0 -or $z.RoleAttr.Type -ne [EHeroAttribute]::INT -or $z.RoleAttr.Value -ne '25'){throw "$skill 削减"}
  }elseif($z.RoleSkill.Type -ne $skill -or $z.RoleSkill.Value -ne '25' -or $z.RoleAttr.Type -ne 0){throw "$skill 增益"}
 }
}
"$($skills.Count) 项原生技能与智力一增一减，两种方向均通过"
$hp=[VariableData[int]]::new()
$base=[int][Math]::Ceiling($attr.GetValue([EHeroAttribute]::CON)*0.2)
$hp.Assign($base,0,$base)
$hp.AddMax("staff",5)
if($hp.Value -eq 433){$hp.Add(5)}
if($hp.Value -ne 438 -or $hp.MaxValue -ne 438){throw "生命值错误 $($hp.Value) / $($hp.MaxValue)"}
"原生生命 $($hp.Value) / $($hp.MaxValue)"
$all=[Reflection.BindingFlags]'Public,NonPublic,Instance,Static'
$hooks=@("RoofLimits","RoofCap","RoofSkillFloor","RoofSources","RoofChanges","GuardDamageText","DodgeCounter","Direct","RoofPayment","RoofHit","BladeStun","BladeAttack","RoofTarget","PreviewRedirect","UndoRedirect",
 "Arrival","PrologueHead","StoryClip","StoryDialogRow","StoryNarratorRow","FightEntry","RoofShopCamera","ReturnToRoof","NoteRetry","ExplainRetry",
    "HideRoofPartner","RoofRoster","RetireRoomCards","KeepRoofAction","KeepForcedRoofAction","FinishFurioso","DuelRound","DuelControl","DuelTarget","DuelButtons","DuelLuck","DuelPosition","DuelNoLuck","RoofEnding","FuriosoPage","RoofSkillTab","RoofSkillText",
 "PlayerProjections","PrivateStaff","StaffSelection","ReunionCustomDice","ReunionRecovery","RoofComa","RoofComaEffect","RoofDisarm")
$viewHooks=@('Choose','Order','Switch','Phase','Retry')
foreach($key in $hooks+$viewHooks){
 $k=if($key -in $viewHooks){$bus.GetType("BusCombat.BattleInspection+$key",$true)}else{$lib.GetType("RienPartner.Rien+$key",$true)}
 $c=($k.GetCustomAttributesData()|Where-Object {$_.AttributeType.Name -eq 'HarmonyPatch'}).ConstructorArguments
 $getter=$key -in 'RoofRoster','KeepRoofAction','DuelControl'
    $targetName=if($getter){'get_'+$c[1].Value}else{$c[1].Value}
    $methods=@($c[0].Value.GetMethods($all)|Where-Object Name -eq $targetName)
    # 旁白类用 new 隐藏了父类同名方法。与 Harmony 的 DeclaredMethod 选择一致。
    if($key -eq 'StoryNarratorRow'){$methods=@($methods|Where-Object {$_.DeclaringType -eq $c[0].Value})}
 if(!$getter -and $c.Count -gt 2){$sig=($c[2].Value|ForEach-Object {$_.Value.FullName}) -join '|';$methods=@($methods|Where-Object {($_.GetParameters().ParameterType.FullName -join '|') -eq $sig})}
 if($methods.Count -ne 1){throw "$key 挂钩目标不唯一 $($methods.Count)"}
 $params=$methods[0].GetParameters()
 foreach($patch in $k.GetMethods($all)|Where-Object {$_.Name -in "Prefix","Postfix","Finalizer"}){
  foreach($p in $patch.GetParameters()){
   if($p.Name -notmatch '^__(\d+)$'){continue}
   $param=$params[[int]$Matches[1]]
   $type=if($p.ParameterType.IsByRef){$p.ParameterType.GetElementType()}else{$p.ParameterType}
   if($type -ne $param.ParameterType){throw "$key 参数不符 $($p.Name) $type $($param.ParameterType)"}
  }
 }
}
"$($hooks.Count+$viewHooks.Count) 处屋顶、奖励与战斗镜头接口核对通过"
$obj=[Runtime.CompilerServices.RuntimeHelpers]::GetUninitializedObject([MOD.ItemData])
$gamePath=Join-Path $mod 'Project_Depersonal/Assets/Resources/Config/Game'
$data=([IO.File]::ReadAllText("$gamePath/Item/886361.txt")|ConvertFrom-Json -AsHashtable).Data.value
$projection=([IO.File]::ReadAllText("$gamePath/MythicalItem/886361.txt")|ConvertFrom-Json -AsHashtable).Data.value
$obj.ItemId=$data.ItemId
$obj.UniqueKey=$data.UniqueKey
$factory=[Runtime.CompilerServices.RuntimeHelpers]::GetUninitializedObject([ItemResFactory])
$factory.UGC=[Collections.Generic.List[MOD.ItemData]]::new()
$factory.UGC.Add($obj)
$itemId=[int]$projection.TriggerEven.Opts[0].ItemList[0]
if($itemId -ne $obj.GetUniqueId() -or $projection.ItemId -ne $itemId){throw '投影和原生装备编号不一致'}
if(![object]::ReferenceEquals($obj,$factory.Find($itemId))){throw '原生物品表未命中遗落的神谕'}
"神话投影 $($projection.Index) → 原生编号 $itemId → 实物 $($obj.ItemId)"
# 单测仅预热遗落的神谕会掩盖直接续读时的文件名问题。核对整包派生 Id 与发布过的稳定键。
[void][Reflection.Assembly]::LoadFrom("$managed/Newtonsoft.Json.dll")
[void][Reflection.Assembly]::LoadFrom("$managed/UnityEngine.dll")
$lookup=$lib.GetType('RienPartner.RienItemLookup',$true)
$hook=$lookup.GetCustomAttributesData()|Where-Object {$_.AttributeType.Name -eq 'HarmonyPatch'}
$signature=$hook.ConstructorArguments
if($signature[0].Value -ne [ItemResFactory] -or $signature[1].Value -ne 'Find' -or $signature[2].Value[0].Value -ne [int]){throw '读档补表目标不正确'}
$keys=$lookup.GetField('Index',$all).GetValue($null)
$known=@(886111..886119)+@(886361,886362,886364,886365)
$count=0
foreach($file in Get-ChildItem -LiteralPath "$gamePath/Item" -File -Filter '*.txt'){
    $item=([IO.File]::ReadAllText($file.FullName) -replace '(?m)^(\s*)(\d+)(?=\s*:)', '$1"$2"'|ConvertFrom-Json -AsHashtable -Depth 128).Data.value
    if($known -contains $item.ItemId -and $item.UniqueKey -cne "rien_$($item.ItemId)"){throw "既有物品键变更 $($file.Name)"}
    if(!$item.UniqueKey){continue}
    $entry=[Runtime.CompilerServices.RuntimeHelpers]::GetUninitializedObject([MOD.ItemData])
    $entry.ItemId=$item.ItemId
    $entry.UniqueKey=$item.UniqueKey
    $saved=$entry.GetUniqueId()
    if($saved -eq $entry.ItemId){continue}
    $record=$keys[$saved]
    if($record.Item1 -ne [int]$file.BaseName -or $record.Item2 -cne $entry.UniqueKey){throw "缺少存档编号 $saved 对应表 $($file.Name)"}
    $count++
}
if($count -ne $keys.Count -or $count -lt $known.Count -or $keys.ContainsKey(1682905277)){throw '里恩物品索引漏表或混入不完善的预知眼'}
"冷启动物品索引通过 $count 张，双蛇杖和遗落的神谕均含两种形态"
$traitPath=Join-Path $mod 'Project_Depersonal/Assets/Resources/Config/Game/Trait/886363.txt'
$traitData=([IO.File]::ReadAllText($traitPath)|ConvertFrom-Json -AsHashtable).Data.value
$nativeOption=$traitData.CreateEvent.Inherent[0]
$optType=[RoleData].Assembly.GetType($nativeOption.__type.Split(',')[0],$true)
if([Enum]::GetName($optType.GetField('TargetType').FieldType,[int]$nativeOption.TargetType) -ne 'Self'){throw '奖励骰目标错误'}
foreach($name in $nativeOption.Datas[0].ExDiceData.Keys){
 $part=[MOD.ChangeAttrData]::new().ExDiceData.$name
 if($null -eq $part -or $null -eq $part.GetType().GetField('ChangeAll')){throw "原生奖励骰字段不存在 $name"}
}
$health=[VariableData[int]]::new()
$health.Assign(20,0,20)
$health.AddMax('rien.roof.malkuth.hp',15)
if($health.Value -lt 35){$health.Add(35-$health.Value)}
if($health.Value -ne 35 -or $health.MaxValue -ne 35){throw 'Malkuth 上限'}
$health.RemoveMax('rien.roof.malkuth.hp')
if($health.MaxValue -ne 20 -or $health.Value -gt 20){throw 'Malkuth 撤销'}
'原生特质奖励骰字段、Malkuth 加 15 及撤销通过'
if(Test-Path -LiteralPath $slotPlugin){
 & "$env:WINDIR/System32/WindowsPowerShell/v1.0/powershell.exe" -NoProfile -NonInteractive -File $PSCommandPath -CheckCallbacks -Managed $managed
 if($LASTEXITCODE -ne 0){throw '伤害窗口或多槽接口验证未通过'}
}
