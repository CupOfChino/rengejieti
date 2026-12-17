function New-WeaponCheck([int]$Id){
    [ordered]@{
        __type='BattleSkillEvent.FilterCheck,Assembly-CSharp';FilterType=2;CompareType=4;CompareValue=1
        SelfItemFilter=@{ItemFilter=@(@{FilterType=0;ItemId=$Id;Not=$false},@{FilterType=5;InState=3;Not=$false})}
    }
}

function Write-CardWeapon([int]$Id,[int]$Template,[string]$Name,[string]$Icon,[string]$Power,
    [string]$Description,[string]$Flavor,[bool]$Pistol=$false){
    $record=Read-Data (Join-Path $GameTables "Item/$Template.txt")
    $item=$record.value
    $item.ItemId=$Id
    $item.UniqueKey=$null
    $item.ItemName=Text-Data $Name
    $item.ItemDes=Text-Data $Flavor
    $item.ItemEffectDes=Text-Data $Description
    $item.IconPath=$null
    $item.IconPathReference=Asset-Ref 1004 $Icon
    $item.IsBindCharacter=$true
    $item.MythicalId=0
    $item.EditorSheetKey=$null
    foreach($key in 'GetItemOpts','EndingOpts','Terms','BuffsLink','ItemStaticAffixList','ItemDynamicAffixList','ItemAttrValue'){$item[$key]=@()}
    $weapon=$item.EquipmentConfigData
    $weapon.InfoDatas=@()
    $weapon.Skills=@()
    $weapon.Arrts=@()
    $weapon.AttackCount=if($Pistol){2}else{1}
    $weapon.ContinuousAttackCount=1
    $weapon.DoubleWeapon=$Pistol
    $weapon.Damage.Value=$Power
    $weapon.Damage.DB_Bonus=0
    $weapon.Damage.AddAttrs=@()
    if(!$Pistol){
        $weapon.NeedReloadEffect=$false
        $weapon.Damage.UseCommonEffect=$false
        $weapon.Damage.EffectShow=New-FrameEffect 'table_yeliu_whip' $false .85
        $weapon.Damage.EffectShow.EffectShows+=@(@{__type='MOD.PlayHitData,Assembly-CSharp';DelayTime=.24})
    }
    Write-Table 'Item' "$Id" $record
}

function Write-DoctorAndYeliu {
    $doctor=@{
        Id=884107; Key='table_jedaiti'; Name='洁黛蒂'; Str=35; Con=45; Dex=60; Int=78; Pow=65; Luck=60; Career=6
        Skill=@(25,38,30,40,50,50,50,53,70,30,50,75)
        Bio='战争结束后开设诊所的前战地外科医生。她总把医疗箱放在伸手就能拿到的地方。'
        Note='紧急镇痛药剂每局初始 2 次，药效不能叠加。'; Flavor='她救过很多人，但没能救所有人。'
    }
    $yeliu=@{
        Id=884108; Key='table_yeliu'; Name='夜柳'; Str=45; Con=50; Dex=60; Int=60; Pow=50; Luck=50; Career=8
        Skill=@(60,45,45,40,55,60,60,60,40,30,30,30)
        Bio='经营服装店的女人，与红灯区的帮派有旧。她认得不少面孔，唯独无法忘掉那一张假面。'
        Note='横扫两名及以上敌人时，斗殴检定得到 1 颗惩罚骰。'; Flavor='“有些人不是你能惹得起的。”'
    }
    Write-PartnerItem 884201 '医疗箱' 'table_jedaiti_kit' '装有外科器械、纱布和药瓶。洁黛蒂可使用急救。' '她习惯把下一卷纱布放在伸手就能拿到的位置。' @() $false $true
    Write-PartnerItem 884202 '护身符' 'table_jedaiti_charm' '每局一次，抵御原本会致死的战斗伤害。' '“我把一个士兵从鬼门关救回来了，他把护身符送给了我。”' @() $false $false '触发后，本局失去护佑。' 1
    Write-CardWeapon 884203 1003 '军官制式大口径手枪' 'table_jedaiti_pistol' '1D10+1' '射击检定。洁黛蒂需双手持握，单轮最多射击两次。' '枪柄上的磨痕比她诊所的牌匾还旧。' $true
    Write-PartnerItem 884204 '紧急镇痛药剂' 'table_jedaiti_ampoule' '每局补满 2 次，战斗中用同名行动为一名友方镇痛 3 轮。' '“要是战场上有这种药就好了。”' @() $false $false '药效覆盖由重伤产生的骨折惩罚骰。重复施用刷新持续时间。' 2
    Write-PartnerItem 884205 '迷魂香水' 'table_yeliu_perfume' '交涉、心理学各 +5。' '淡淡的香气比店里的布料先一步让人记住。' @(
        (New-PartnerAttribute 'RoleSkill' 403 '5');(New-PartnerAttribute 'RoleSkill' 405 '5'))
    Write-CardWeapon 884206 5014 '特制皮鞭' 'table_yeliu_whip_icon' '1D6+1' '斗殴检定，单体攻击或使用横扫。' '她轻轻抖腕，鞭梢在石地上打了一个弯。'
    Write-PartnerItem 884207 '安魂曲MKII' 'table_yeliu_phial' '进本补满 1 次，由支持这件道具的探索场景处理使用条件与后果。' '她给药瓶颈口绕了两道细绳。' @() $false $false '代价、适用对象和戒断由副本事件处理。' 1
    Write-PartnerItem 884208 '假面碎片' 'table_yeliu_mask' '随身剧情物品。与瑞恩的遭遇及后续反应由副本记录。' '她只记得面具碎落的样子。' @() $false $true

    Write-PartnerTrait 884231 '娇弱' '交涉检定获得 1 颗奖励骰。力量对抗检定获得 1 颗惩罚骰。' '她习惯在开口以前先看清对方的神情。' @((New-PartnerDice 'ExploreSkill' 403 1))
    Write-PartnerTrait 884232 '大战的心理磨练' '理智检定获得 1 颗奖励骰。副本的理智检定失败事件可以结算额外 1D2 理智损失。' '炮声停止之后，她才听见自己的心跳。'
    Write-PartnerTrait 884233 '老兵的射击技巧' '射击 +10，已计入初始技能。可在战斗中瞄准，下一次射击获得 2 颗奖励骰。' '“女士，您最好学会一点防身技巧。”'
    Write-PartnerTrait 884234 '医生' '对友方急救时，医术检定获得 1 颗奖励骰。普通失败仍恢复 1 生命。队友死亡后的意志判定交由副本事件。' '她救过很多人，但没能救所有人。'
    Write-PartnerTrait 884235 '深渊点灯人' '《死者顿足》的调查经历。' '有时候一句正确的话，比一把手术刀更有力量。'
    Write-PartnerTrait 884236 '战术医疗协调员' '每战一次，可以评估战场。智力检定成功后，下一位主动检定的队友获得 1 颗奖励骰。' '她会先看退路，再给受伤的人留一个位置。'
    Write-PartnerTrait 884237 '恶鬼' '涉及道德困境的理智损失由副本事件处理。遭遇神话生物的理智损失正常结算。' '每个行当都有一套让自己心安的说辞。'
    Write-PartnerTrait 884238 '红灯区的女王' '与帮派接触时，由副本给予交涉奖励骰和关系修正。' '她还听得懂那些外人听不明白的暗号。'
    Write-PartnerTrait 884239 '社交的面具' '交涉获得 1 颗奖励骰。交涉判定中的惩罚骰折成每颗 −10 成功区间。' '她听着对方把话说完，笑容分毫未动。' @((New-PartnerDice 'ExploreSkill' 403 1))
    Write-PartnerTrait 884240 '那一日的记忆' '意志检定获得 1 颗惩罚骰。' '每次听到硬物落地，她都以为那片瓷面又碎了一次。'

    Write-PartnerStatus 884221 '镇痛' '<color=#A8E9DE>镇痛</color>期间取消重伤带来的<color=#DCB5A1>骨折</color>惩罚骰。' 3
    Write-PartnerStatus 884222 '瞄准' '下一次射击检定获得 2 颗奖励骰。' 1 @() $true
    Write-PartnerStatus 884223 '已评估战场' '本场战斗已经使用过评估战场。' 1 @() $true
    foreach($key in 'table_jedaiti_serum','table_jedaiti_focus','table_jedaiti_assess','table_yeliu_whip'){
        Write-FrameAnimation ($key+'_charge') 8 .0625 .85
        $size=if($key -eq 'table_yeliu_whip'){1.72}else{1.26}
        Write-FrameAnimation $key 16 .05 $size
        Write-FrameAnimation ($key+'_accent') 16 .05 $size
    }
    $serum=@((Show-DetectiveAction 'table_jedaiti_serum' 1);(Reset-PartnerStatus 884221 1))
    New-PartnerSpell 884211 'table_jedaiti_serum' '紧急镇痛药剂' '消耗 1 次充能，为一名队友镇痛 3 轮。药效内抵消重伤造成的骨折惩罚骰。' '重复施用刷新持续时间。每次进入副本补满 2 次。' '“要是战场上有这种药就好了。”' 7 1 '' '' 0 0 @((Event-Block 5 $serum)) 884204
    $focus=@((Show-DetectiveAction 'table_jedaiti_focus' 0);(Reset-PartnerStatus 884222 0))
    New-PartnerSpell 884212 'table_jedaiti_focus' '瞄准' '花一个行动回合瞄准。下一次射击检定获得 2 颗奖励骰。' '仅在持握军官制式大口径手枪时可用。' '她呼了一口气，等手腕彻底稳下来。' 1 1 '' '' 0 884222 @((Event-Block 5 $focus)) -ChargeFx 'table_jedaiti_focus_charge' -ExtraChecks @((New-WeaponCheck 884203))
    $assess=@((Show-DetectiveAction 'table_jedaiti_assess' 0))
    New-PartnerSpell 884213 'table_jedaiti_assess' '评估战场' '智力检定成功后，下一名主动检定的队友获得 1 颗奖励骰。' '本场战斗只可评估一次。' '枪声一响，她先记住的是出口。' 1 1 '' '' 0 884223 @((Event-Block 5 $assess)) -ChargeFx 'table_jedaiti_assess_charge' -DiceAttribute 3
    $sweep=@((Show-DetectiveAction 'table_yeliu_whip' 3 $true))
    $template=Read-Data (Join-Path $GameTables 'Item/5014.txt')
    $damage=Copy-Tree $template.value.EquipmentConfigData.Damage
    $damage.Value='1D6+1'
    $damage.AddAttrs=@()
    $damage.DB_Bonus=0
    $damage.UseCommonEffect=$false
    $damage.EffectShow=$null
    New-PartnerSpell 884214 'table_yeliu_whip' '横扫' '用特制皮鞭横扫敌方。斗殴检定成功时，每名命中目标承受 1D6+1 普通伤害。' '攻击两名及以上目标时，斗殴获得 1 颗惩罚骰。' '鞭影掠过，像一根折弯又猛然绷直的柳枝。' 3 1 '' '' 101 0 @((Event-Block 5 $sweep)) -ChargeFx 'table_yeliu_whip_charge' -ExtraChecks @((New-WeaponCheck 884206)) -Damage $damage

    $record=New-PartnerRecord $doctor
    $record.value.Bullets=8
    $record.value.ItemWeaponBindList.Ids=@(884203)
    $record.value.ItemEquipmentBindList.Ids=@(884202)
    $record.value.ItemBagBindList.Ids=@(884201,884204)
    $record.value.CharacterSkillList.Ids=@(15)
    $record.value.Specialist.Ids=@(884231,884232,884233,884234,884235,884236)
    $record.value.Magiclist.Ids=@(884211,884212,884213)
    Write-PartnerProfile $record
    Write-PartnerModel $doctor

    $record=New-PartnerRecord $yeliu
    $record.value.ItemWeaponBindList.Ids=@(884206)
    $record.value.ItemEquipmentBindList.Ids=@(884205)
    $record.value.ItemBagBindList.Ids=@(884207,884208)
    $record.value.Specialist.Ids=@(884237,884238,884239,884240)
    $record.value.Magiclist.Ids=@(884214)
    Write-PartnerProfile $record
    Write-PartnerModel $yeliu
}
