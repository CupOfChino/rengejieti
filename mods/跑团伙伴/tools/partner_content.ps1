function New-PartnerAttribute([string]$Group,[int]$Type,[string]$Value){
    $record=Copy-Tree $attribute
    $record[$Group].Type=$Type
    $record[$Group].Value=$Value
    $record
}

function New-PartnerDice([string]$Group,[int]$Type,[int]$Value){
    $record=Copy-Tree $attribute
    $record.ExDiceData[$Group].Type=$Type
    $record.ExDiceData[$Group].Value=$Value
    $record
}

function Write-PartnerItem([int]$Id,[string]$Name,[string]$Key,[string]$Effect,[string]$Flavor,
    [object[]]$Attributes,[bool]$Clothes=$false,[bool]$Letter=$false,[string]$Warning='',[int]$Charge=0){
    $item=if($Letter){Read-Data (Join-Path $GameTables 'Item/10694.txt')}
          elseif($Clothes){Read-Data (Join-Path $GameTables 'Item/10631.txt')}
          else{Copy-Tree $magicGear}
    $d=$item.value
    $d.ItemId=$Id
    $d.UniqueKey=$null
    $d.ItemName=Text-Data $Name
    $d.ItemEffectDes=Text-Data $Effect
    $d.ItemDes=Text-Data $Flavor
    $d.IconPath=$null
    $d.IconPathReference=Asset-Ref 1004 $Key
    $d.EditorSheetKey=$null
    $d.IsCantDisboard=!$Letter
    $d.IsBindCharacter=$true
    $d.MythicalId=0
    if($Charge -gt 0){$d.ChargingCount=$Charge}
    foreach($key in 'GetItemOpts','EndingOpts','Terms','BuffsLink','ItemStaticAffixList','ItemDynamicAffixList','ItemAttrValue'){$d[$key]=@()}
    if($Letter){
        $d.ConfigData=$null
        $d.EquipmentConfigData=$null
    }else{
        $e=$d.EquipmentConfigData
        $e.InfoDatas=@()
        $e.Arrts=@($Attributes)
        $e.Skills=@()
        $e.EnableOverrideDesc=$true
        $e.OverrideDesc=Text-Data $(if($Warning){$Effect+$gap+(Format-Warning $Warning)}else{$Effect})
    }
    Write-Table 'Item' "$Id" $item
}

function Write-PartnerTrait([int]$Id,[string]$Name,[string]$Effect,[string]$Flavor,
    [object[]]$Attributes=@(),[string]$Warning='',[int]$Type=4){
    $functionText=if($Warning){$Effect+$gap+(Format-Warning $Warning)}else{$Effect}
    $inherent=@()
    if($Attributes.Count){
        $inherent=@(@{__type='MOD.TraitEvent.ChangeRoleValueDataOption,Assembly-CSharp';TargetType=1;Datas=$Attributes})
    }
    $d=[ordered]@{
        __type='MOD.TraitData,Assembly-CSharp';Id=$Id;IsCanCreateGet=$false;IsCloseInherit=$true;
        Type=$Type;CanRepeate=$false;TriggerLimit=0;Localization_Name=(Text-Data $Name);
        Localization_Des=(Text-Data (Format-Flavor $Flavor -NativeSize));BuffsLink=@();Terms=@();
        CreateEvent=@{Localization_Functin=(Text-Data $functionText);Inherent=$inherent};EditorSheetKey=$null
    }
    Write-Table 'Trait' "$Id" ([ordered]@{__type='BaseSheetData,Assembly-CSharp';value=$d})
}

function Write-PartnerStatus([int]$Id,[string]$Name,[string]$Description,[int]$Rounds,[object[]]$Attributes=@(),
    [bool]$UntilBattleEnd=$false){
    $statusRecord=Copy-Tree $cd
    $d=$statusRecord.value
    $d.Id=$Id
    $d.Name=Text-Data $Name
    $d.Des=Text-Data $Description
    $d.IconPathReference=Asset-Ref 1007 'table_partner_crest'
    $d.LayerCount.Value="$Rounds"
    $d.MaxLayer=$Rounds
    $d.Arrts=@($Attributes)
    if($UntilBattleEnd){$d.Events=@($d.Events|Where-Object EBuffTrigger -eq 12)}
    foreach($event in $d.Events){
        foreach($option in $event.Funcs){
            if($option.RecordKey){$option.RecordKey="TableCompanions_Fresh_$Id"}
            if($option.BuffId -eq 884131){$option.BuffId=$Id}
        }
        foreach($check in $event.Checks){if($check.Key){$check.Key="TableCompanions_Fresh_$Id"}}
    }
    if($Id -in 884137,884139,884143,884144){
        $d.Events[0].Funcs+=@(foreach($type in 1,2,3,4,5){
            @{__type='MOD.Buff_ActiveBattleAcion,Assembly-CSharp';type=$type;Open=$false}
        })
    }
    Write-Table 'Buff' "$Id" $statusRecord
}
function Reset-PartnerStatus([int]$Id,[int]$Target){
    (Buff-Option $Id 2 $Target)
    (Buff-Option $Id 1 $Target)
}
function Change-PartnerValue([int]$Type,[string]$Value,[int]$Target){
    @{__type='BattleSkillEvent.ChangeValueOption,Assembly-CSharp';ExtraAttribute=$Type;TargetType=$Target;Value=$Value}
}
function Show-PartnerEffect([string]$Key,[int]$Target){
    $effect=New-FrameEffect $Key $false .92
    $effect.EffectShows[0].Duration=.78
    $accent=(New-FrameEffect ($Key+'_accent') $false .55).EffectShows[0]
    $accent.DelayTime=switch($Key){'table_holy_wall'{.08};'table_fog'{.20};'table_holy_light'{.10};default{.18}}
    if($Key -eq 'table_holy_wall'){$accent.PointType=3}
    if($Key -in 'table_holy_wall','table_holy_light'){
        $effect.EffectShows[0].PlayCenterPoint=$true
    }
    $effect.EffectShows+=@($accent)
    $effect=Add-PartnerShowLayers $effect $Key $false
    @{__type='BattleSkillEvent.PlayEffectShowOption,Assembly-CSharp';TargetType=$Target;
      UseCommonEffect=$false;EffectShow=$effect;IsUnBlock=$true}
}
function New-PartnerSpell([int]$Id,[string]$Key,[string]$Name,[string]$Description,[string]$Warning,
    [string]$Flavor,[int]$Target,[int]$Rounds,[string]$Mp,[string]$San,[int]$DiceSkill,
    [int]$Cooldown,[object[]]$Events,[int]$Device=0,[string]$ChargeFx='',
    [int]$DiceAttribute=0,[object[]]$ExtraChecks=@(),$Damage=$null){
    $record=Copy-Tree $magicBase
    $d=$record.value
    $d.Id=$Id
    $d.Name=Text-Data $Name
    $d.MagicDesc=Text-Data (Format-Flavor $Flavor)
    $d.EffectDesc=Text-Data $(if($Warning){$Description+$gap+(Format-Warning $Warning)}else{$Description})
    $d.SpritePath=$null
    $d.SpritePathReference=Asset-Ref 1008 ($Key+'_card')
    $d.BindingCharacter=$false
    $d.BindingHero=$false
    $d.BindingCharacterId=0
    $d.EditorSheetKey=$null
    $d.UseLimit=1
    $d.Type=if($null -ne $Damage){1}else{3}
    $d.CostRound=$Rounds
    $d.Costs=@()
    if($Mp){$d.Costs+=@(@{DataType=2;Attribute=0;ExtraAttr=103;Skill=0;ItemFilter=$null;Count=$Mp;CostType=1})}
    if($San){$d.Costs+=@(@{DataType=2;Attribute=0;ExtraAttr=102;Skill=0;ItemFilter=$null;Count=$San;CostType=1})}
    $d.TargetSelectDatas[0].TargetType=$Target
    $d.ShowCheckList=@()
    if($Cooldown){$d.ShowCheckList=@(@{__type='BattleSkillEvent.BuffCheck,Assembly-CSharp';Id=$Cooldown;IsExit=$false;IsTarget=$false})}
    $d.CheckList=@()
    if($Id -eq 884213){$d.CheckList=@($d.ShowCheckList[0])}
    $d.NeedDamage=$null -ne $Damage
    $d.CustomDamage=$Damage
    $d.DamageValueType=if($null -ne $Damage){1}else{0}
    $d.NeedDice=$DiceSkill -ne 0 -or $DiceAttribute -ne 0
    if($d.NeedDice){
        $d.DiceType=1
        $d.DiceCheckType=2
        $d.ResultCheckType=2
        $d.DiceConfig=Copy-Tree $normalDice
        $d.DiceConfig.SelfDiceData.CheckType=if($DiceAttribute){2}else{1}
        $d.DiceConfig.SelfDiceData.Attr=$DiceAttribute
        $d.DiceConfig.SelfDiceData.Skill=$DiceSkill
    }
    $d.MagicEffectList=$Events
    $chargeEffect=if($Id -in 884126,884127){'table_dispel_charge'}else{'table_fireball_charge'}
    if($Device){
        $d.CheckList=@(@{__type='BattleSkillEvent.ItemChargingCheck,Assembly-CSharp';ItemId=$Device;
            EquipOnly=$false;CheckMasterWeapon=$false;CheckOffhandWeapon=$false;CompareType=4;CompareValue=1})
        $d.ShowCheckList=@((Copy-Tree $d.CheckList[0]))
        $chargeEffect=$Key+'_charge'
    }
    if($ChargeFx){$chargeEffect=$ChargeFx}
    if($ExtraChecks.Count){
        $d.CheckList+=@($ExtraChecks)
        $d.ShowCheckList+=@($ExtraChecks)
    }
    $d.EffectShow=New-FrameEffect $chargeEffect $true .5
    if($Device -in 884181,884186 -or $Id -eq 884212){$d.EffectShow.EffectShows[1].SpriteAnimName='shoot'}
    if($Id -eq 884214){$d.EffectShow.EffectShows[1].SpriteAnimName='attack'}
    Write-Table 'Magic' "$Id" $record
}

function Write-ExtraPartnerTables {
    foreach($effect in 'table_barrier','table_fog','table_bless','table_holy_light','table_holy_wall','table_soothe'){
        Write-FrameAnimation $effect 12 .065 1.15
        Write-FrameAnimation ($effect+'_accent') 10 .055 1.05
    }
    Write-PartnerItem 884113 '庄园礼服' 'table_dorothy_dress' '交涉、心理学各 +5，已计入伙伴初始面板。' '她总是穿着自己喜欢的黑白礼服。' @() $true
    Write-PartnerItem 884114 '微微发光的护符' 'table_dorothy_amulet' '意志 +5。' '“小姐，请直面你真实的内心。”' @((New-PartnerAttribute 'RoleAttr' 4 '5'))
    Write-PartnerItem 884115 '教会特制神官制服' 'table_coco_robe' '护甲 +1。' '“虽然现在对我来说稍微有点大就是了。”' @((New-PartnerAttribute 'RoleExAttr' 112 '1')) $true
    Write-PartnerItem 884116 '烫金的《圣经》' 'table_coco_bible' '神秘学 +10，受到的法术伤害 −1。' '当外来的魔力逼近，它会自己挣脱并翻开书页。' @((New-PartnerAttribute 'RoleSkill' 502 '10')) $false $false '每场战斗首次受到敌对法术伤害时，无效化该伤害并向来源反击 2D4 法术伤害。'
    Write-PartnerItem 884117 '主教签字文书' 'table_coco_letter' '教会通行凭证，供可可外出历练使用。' '见此签章，请为持信的见习神官提供帮助。' @() $false $true

    Write-PartnerTrait 884151 '少女' '交涉、心理学检定成功区间 +10。' '她认真地听，然后问一个恰好戳中最柔软处的问题。'
    Write-PartnerTrait 884152 '贵族的教育' '医学、能工巧匠、博学、神秘学各 +10，已计入初始面板。' '庄园的书架随时为她敞开。'
    Write-PartnerTrait 884153 '初遇神秘学' '神秘学检定成功区间 +10。佩戴魔力戒指且魔法值大于 0 时，护甲 +2。' '戒指戴上指尖时，她感觉像是黑暗中有人握住了她的手。' @() '遭到敌人攻击时失去 1 点魔法值。'
    Write-PartnerTrait 884154 '探索欲' '进入新副本恢复 2D6 理智。非对抗智力检定获得 1 颗奖励骰。' '她总想看看门的另一侧。'
    Write-PartnerTrait 884155 '管家的教导' '斗殴 +5，已计入初始面板。进行力量对抗时使用智力。' '“小姐，有时候智慧比蛮力更有用。”'
    Write-PartnerTrait 884156 '温柔之人' '战斗中可用「安抚」帮助一名同伴。副本中的安抚对话遵循场景剧情。' '她从不急着让受惊的人回答。' @() '亲手击杀人类时进行意志检定，失败失去 1D2 理智。'
    Write-PartnerTrait 884157 '虔诚的信徒' '意志或理智检定失败引起的理智损失 −1。教会成员的关系和补给由副本剧情处理。' '幼时的耳濡目染，让她成为一名虔诚而坚定的信徒。'
    Write-PartnerTrait 884158 '教会的重点栽培对象' '神秘学检定获得 1 颗奖励骰。' '教会的卷宗随时向她敞开大门。' @((New-PartnerDice 'ExploreSkill' 502 1))
    Write-PartnerTrait 884159 '小书虫' '医学、能工巧匠各 +10，已计入初始面板。查阅文献时的奖励骰由副本检定处理。' '她常常忘了时间，只记住卷宗里的故事。'
    Write-PartnerTrait 884160 '主的关怀' '以可可为目标的敌方攻击获得 1 颗惩罚骰。' '主会将视线投向每一名虔诚的信徒。'
    Write-PartnerTrait 884161 '心性的试炼' '完成副本时永久意志 +2，至多 +10。神秘学、交涉和心理学额外成长一次，成长减半。' '雏鸟总要学会飞行。'

    Write-PartnerStatus 884132 '魔法屏障' '吸收 8 点伤害，最长持续 3 轮。' 3
    Write-PartnerStatus 884133 '屏障术冷却' '倒数结束后可再次施放屏障术。' 4
    Write-PartnerStatus 884134 '浓雾' '隐匿、闪避各获 1 颗奖励骰，射击获 1 颗惩罚骰。' 4 @(
        (New-PartnerDice 'ExploreSkill' 203 1);(New-PartnerDice 'ExtraAttribute' 118 1);(New-PartnerDice 'ExploreSkill' 102 -1))
    Write-PartnerStatus 884135 '祝福' '检定成功区间 +5，每轮回复 1 生命，攻击后额外造成 2 法术伤害。' 3
    Write-PartnerStatus 884136 '圣光照射' '被照射时斗殴和射击各获 1 颗惩罚骰。' 2 @(
        (New-PartnerDice 'ExploreSkill' 101 -1);(New-PartnerDice 'ExploreSkill' 102 -1))
    Write-PartnerStatus 884137 '引导圣光' '维持圣光照射。受到攻击时须进行意志检定。' 2
    Write-PartnerStatus 884138 '圣光冷却' '倒数结束后可再次施放圣光。' 3
    Write-PartnerStatus 884139 '引导圣壁' '维持耐久 30 的队伍屏障。受到攻击时须进行意志检定。' 3
    Write-PartnerStatus 884140 '圣壁庇护' '全队共享圣壁，屏障受到的伤害减半。' 3
    Write-PartnerStatus 884141 '圣壁冷却' '倒数结束后可再次施放圣壁。' 2

    $barrier=@((Show-PartnerEffect 'table_barrier' 1);(Reset-PartnerStatus 884132 1);(Buff-Option 884133 1 0))
    New-PartnerSpell 884123 'table_barrier' '屏障术' '消耗 4 魔法值和 1D2 理智，进行神秘学检定。成功为一名友方提供 8 点屏障，持续 3 轮。冷却 4 轮。' '检定失败时屏障碎裂，消耗照付。' '碎玻璃迟迟没有落地。' 7 1 '4' '1D2' 502 884133 @((Event-Block 5 $barrier))
    $fog=@((Show-PartnerEffect 'table_fog' 0);(Reset-PartnerStatus 884134 2);(Reset-PartnerStatus 884134 3))
    New-PartnerSpell 884124 'table_fog' '造雾术' '消耗 6 魔法值和 1D3 理智，进行神秘学检定。成功后浓雾覆盖战场 4 轮，所有单位隐匿、闪避各获 1 颗奖励骰，射击获 1 颗惩罚骰。' '' '雾中的脚步声似乎近在咫尺。' 1 1 '6' '1D3' 502 0 @((Event-Block 5 $fog))
    $bless=@((Show-PartnerEffect 'table_bless' 1);(Reset-PartnerStatus 884135 1))
    New-PartnerSpell 884125 'table_bless' '祝福术' '消耗 8 魔法值和 1D4 理智，进行神秘学检定。成功祝福一名友方 3 轮，检定成功区间 +5，每轮回复 1 生命，攻击后追加 2 法术伤害。重复施放刷新时间。' '失败时消耗照付，并额外失去 1D4 理智。' '有些遗产不是财富，而是命运。' 7 1 '8' '1D4' 502 0 @((Event-Block 5 $bless);(Event-Block 7 @((Change-PartnerValue 102 '-1D4' 0))))
    $light=@((Show-PartnerEffect 'table_holy_light' 3);(Reset-PartnerStatus 884136 3);(Reset-PartnerStatus 884137 0))
    New-PartnerSpell 884126 'table_holy_light' '圣光' '消耗 1D4 魔法值和 1D4 理智。持续引导 2 轮，敌方斗殴和射击各获 1 颗惩罚骰。引导结束后冷却 3 轮。' '维持期间不能主动行动，受到攻击需要以意志维持。' '她高举权杖，让光照出黑暗中的轮廓。' 3 1 '1D4' '1D4' 0 884138 @((Event-Block 5 $light))
    $wall=@((Show-PartnerEffect 'table_holy_wall' 2);(Reset-PartnerStatus 884140 2);(Reset-PartnerStatus 884139 0))
    New-PartnerSpell 884127 'table_holy_wall' '圣壁' '消耗 1D8 魔法值和 1D6 理智，吟唱 1 轮。友方共享 30 耐久的屏障，屏障承伤减半，持续引导 3 轮。引导结束后冷却 2 轮。' '维持期间不能主动行动，受到攻击需要以意志维持。' '“握紧权杖，虔诚祈祷。”' 5 2 '1D8' '1D6' 0 884141 @((Event-Block 5 $wall))
    $soothe=@((Show-PartnerEffect 'table_soothe' 1);(Change-PartnerValue 102 '1D4' 1))
    New-PartnerSpell 884128 'table_soothe' '安抚' '对一名友方进行心理学检定。成功恢复 1D4 理智。困难成功解除恐惧，大成功进一步解除疯狂。' '' '她蹲下来，把声音放得很轻。' 7 1 '' '' 405 0 @(
        (Event-Block 5 $soothe)
        (Event-Block 13 ($soothe+@((Buff-Option 128 2 1))))
        (Event-Block 6 ($soothe+@((Buff-Option 128 2 1),(Buff-Option 148 2 1))))
    )
}
