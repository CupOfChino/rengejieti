# 仅完整接待临时友军。复用已通过验证的单手近战模板，移除卢西奥的特质、装备与绑定技能。
function Read-GuideTemplate([string]$key) {
    $raw=Get-Content -LiteralPath "$project/Assets/Resources/Config/Game/$key.txt" -Raw -Encoding utf8
    ($raw -replace '(?m)^(\s*)(\d+)(?=\s*:)', '$1"$2"' | ConvertFrom-Json -AsHashtable).Data.value
}
function Add-GuideText($path,$row,$en,$type='BaseSheetData') {
    Add-Table $path $type $row
    $ValennaEnglish[$path]=$en
}
$guide=Read-GuideTemplate 'Charator/885220'
$guide.CharacterId=885400
$guide.CharacterName=Text-Data '维吉里乌斯'
$guide.CharacterDes=Text-Data '收尾人 · 特色 · 边狱公司'
$guide.CustomTags=@('收尾人','特色','边狱公司')
$guide.CharacterIconReference.Key='vergilius_portrait'
$guide.RoleModeName=$guide.ModelPathReference.Key='vergilius_guide'
$guide.Strength=85
$guide.Intelligence=75
$guide.WillPower=90
$guide.Luck=50
$guide.Dexterity=85
$guide.Dodge_Extra=-22
$guide.Speed_Extra=15
# 4.0.1 实机 100 体质只折算出 18 点血，改用 90 体质与固定额外值。
$guide.Constitution=90
$guide.HP_Extra=312
$guide.Armor=0
$guide.CanControlInBattle=$false
$guide.ItemEquipmentBindList=Ids 7 @()
$guide.ItemBagBindList=Ids 7 @()
$guide.ItemWeaponBindList=Ids 7 @(885410)
$guide.BaseWeapon=885410
$guide.Specialist=Ids 2 @(885411..885418)
$guide.CharacterSkillList=Ids 8 @(885401..885405)
$statValues=@(80,60,80,55,85,85,55,75,60,40,40,45)
$statKeys=@(101,102,201,203,301,302,403,405,501,502,601,603)
$guide.SkillSets=@(for($i=0;$i -lt 12;$i++){[ordered]@{Id=$statKeys[$i];Value=$statValues[$i]}})
$zhMoves=@('灼热穿刺','灼热切割','追随流向','我将开拓道路','闭嘴')
$enMoves=@('Scorching Piercing','Scorching Slash','Follow the Flow','I Shall Pave the Way','Shut Up')
$guideText=@{CharacterName='Vergilius';CharacterDes='Fixer · The Color · Limbus Company'}
for($i=0;$i -lt 5;$i++){
    $guide.AI.CommonActions[$i].Name=$zhMoves[$i]
    $guide.AI.CommonActions[$i].Id=885401+$i
    $guideText["AI.CommonActions.$i.Name"]=$enMoves[$i]
}
Add-GuideText 'Charator/885400' $guide $guideText 'MOD.CharacterData'
$weapon=Read-GuideTemplate 'Item/885310'
$weapon.ItemId=885410
$weapon.UniqueKey='vergilius_superheated_gladius'
$weapon.ItemName=Text-Data '超高温罗马短剑'
$weapon.IconPathReference.Key='vergilius_dagger_icon'
$weapon.IconPath='UI/Textures/Icon/Item/vergilius_dagger_icon'
$weapon.BuffsLink=@(885432,104)
$wc=$weapon.EquipmentConfigData
$brawlBonus=$wc.Arrts[0]
$brawlBonus.RoleSkill.Type=101
$brawlBonus.RoleSkill.Value='10'
$wc.Arrts=@($brawlBonus)
$wc.Skills=@()
$wc.DoubleWeapon=$true
$wc.WeaponTypes=@(2)
$wc.Damage.Value='1D8'
$weapon.ItemEffectDes=Text-Data "单手武器，占用两个武器槽。伤害1D8。`n[装备时] 斗殴+10。`n[攻击时] 目标闪避成功区间-10。目标的燃烧和流血层数之和每有1层，闪避成功区间额外-2（最多-10）。`n[攻击命中时] 对目标施加1层高温装置。`n[攻击命中时] 触发目标的燃烧，并额外施加1层高温装置，每回合限1次。"
$wc.OverrideDesc=$weapon.ItemEffectDes
$weaponEn="One-handed. Occupies both weapon slots. Damage 1D8.`n[While Equipped] Brawl +10.`n[On Attack] Reduce the target’s Dodge success range by 10, plus 2 per stack of Burn and Bleed (up to 10 extra).`n[On Hit] Inflict 1 High Temperature Device.`n[On Hit] Trigger Burn and inflict 1 additional High Temperature Device, once per turn."
Add-GuideText 'Item/885410' $weapon @{ItemName='Superheated Gladius';ItemEffectDes=$weaponEn;'EquipmentConfigData.OverrideDesc'=$weaponEn} 'MOD.ItemData'
foreach($passive in @(
    @(885411,'偏离命运','自身阵亡，或调查员全部阵亡时，战斗失败。','Straying from Fate','Lose the battle if Vergilius dies or all investigators die.'),
    @(885412,'向导','响应指挥，改变自身技能的目标。','Guide','Redirects his skills in response to orders.'),
    @(885413,'猩红视线',"斗殴检定获得1颗奖励骰，困难成功和大成功区间各+10。`n[闪避成功后反击] 使用「灼热切割」反击，造成的伤害-50%。`n[回合结束时] 对当前生命值不低于最大生命值50%的敌方单位，下回合施加3层束缚。`n[被指定为攻击目标时] 敌方发动攻击时，立即对其施加1层虚弱。",'The Red Gaze',"Gain 1 bonus die on Brawl checks. Increase the Hard and Critical Success thresholds by 10 each.`n[Counter after Dodge] Counter with Scorching Slash for 50% less damage.`n[Turn End] Inflict 3 Bind next turn on enemies at or above 50% HP.`n[When Targeted] When an enemy starts an attack against this unit, inflict 1 Weak on them."),
    @(885414,'血泪',"[使用时] 消耗相当于最大生命值3%的鲜血屏障。不足时扣除差额的生命值，最低保留1点。`n[命中时] 恢复造成的生命值伤害的10%。",'Blood Tears',"[On Use] Spend Blood Barrier equal to 3% of max HP. Pay the remainder in HP, down to 1 HP.`n[On Hit] Recover 10% of HP damage dealt."),
    @(885415,'血幕','[回合开始时] 将自身的鲜血屏障设为600层，其他友方（包括召唤物）设为100层。仅有一名调查员入场时，其他友方改为150层。','Blood Curtain','[Turn Start] Set Blood Barrier to 600 on self and 100 on all other allies, including summons. Set it to 150 on those allies if one investigator entered.'),
    @(885416,'■■■■的朋友之眼','可以使用「猩红视线」。','Eyes of a Friend of ■■■■','Can use The Red Gaze.'),
    @(885417,'心——猩红视线','拇指父辈获得心——瓦伦希娜时，立即获得心——猩红视线。','Shin — The Red Gaze','Immediately gain Shin — The Red Gaze when the Thumb Father gains Shin — Valencina.'),
    @(885418,'绽放E.G.O::血之洗礼','尚未绽放。','Effloresced E.G.O::Baptism of Blood','Not yet manifested.')
)){
    $id=$passive[0]
    $row=Read-GuideTemplate 'Trait/885224'
    $row.Id=$id
    $row.Localization_Name=Text-Data $passive[1]
    $row.Localization_Des=Text-Data $passive[2]
    $row.CreateEvent=Trait-Effects @()
    if($id -eq 885413){
        # 原生奖励骰只登记斗殴 101。两档成功区间由 GetDiceBorderAddValue 单独处理。
        $brawlDie=[ordered]@{ IsTrackSource=$true; ExDiceData=[ordered]@{
            ExploreSkill=[ordered]@{ Type=101;ChangeAll=$false;IsTemp=$false;Value=1 }
        }}
        $row.CreateEvent=Trait-Effects @($brawlDie)
    }
    $row.BuffsLink=switch($id){885413{97264008;97264023}885414{885431}885415{885431}885417{885433}}
    $row.BuffsLink=@($row.BuffsLink|Where-Object {$_})
    Add-GuideText "Trait/$id" $row @{Localization_Name=$passive[3];Localization_Des=$passive[4]}
}
foreach($effect in @(
    @(885431,'鲜血屏障','[受击时] 优先消耗等量层数代替损失生命值。不会自然恢复。','Blood Barrier','[When Hit] Spend stacks before losing HP. Does not regenerate.',600),
    @(885432,'高温装置','[回合结束时] 每层失去最大生命值0.5%的生命值，随后解除此效果。','High Temperature Device','[Turn End] Lose 0.5% max HP per stack, then remove all stacks.',9999),
    @(885433,'心——猩红视线','速度+50，造成的伤害+50%。','Shin — The Red Gaze','Speed +50. Deal 50% more damage.',1)
)){
    $row=Read-GuideTemplate 'Buff/885204'
    $id=$row.Id=$effect[0]
    $row.Name=Text-Data $effect[1]
    $row.Des=Text-Data $effect[2]
    $row.Arrts=@()
    $row.MaxLayer=$effect[5]
    $row.InitLayer=1
    $row.OverrideInitLayer=$false
    if($id -eq 885432){$row.BuffEffectType=2;$row.IconPathReference.Key='vergilius_heat'}
    if($id -eq 885433){$row.IconPathReference=(Read-GuideTemplate 'Buff/885140').IconPathReference}
    Add-GuideText "Buff/$id" $row @{Name=$effect[3];Des=$effect[4]}
}
for($i=0;$i -lt 5;$i++){
    $skill=Read-GuideTemplate 'BattleSkill/885301'
    $skill.Id=885401+$i
    $skill.Name=Text-Data $zhMoves[$i]
    # ShowCheck 为空会使调查员也能使用向导招式。
    $skill.ShowCheck[0].SelfTraitFilter.TraitFilter[0].TraitId=885412
    $skill.CustomDamage.Value='1D6'
    $skill.CustomDamage.DB_Bonus=[ValennaBattle.StrikeProfiles]::AttackDbMultiplier
    $capacity=[Math]::Max(1,$i)
    $skill.MaxSelectCount=$capacity
    if($capacity -gt 1){$skill.TargetSelectDatas[0].TargetType=3}
    $icon='vergilius_move_'+($i+1)
    $skill.BattleSkillIconReference.Key=$skill.CustomSkillElementIconReference.Key=$icon
    $skill.BattleSkillIcon=$skill.CustomSkillElementIconPath="UI/Textures/Icon/Skill/$icon"
    $shin=[Math]::Max(0,$i-2)
    $limit=2+$shin
    $hits=if($i -eq 4){4}else{3}
    $zh=@("斗殴检定｜${hits}段")
    $en=@("Brawl Check | $hits hits")
    if($capacity -gt 1){
        $zh[0]+="｜攻击容量$capacity"
        $en[0]+=" | Attack Weight $capacity"
    }
    if($shin){
        $zh+="[使用前] 若理智未处于枯竭或精神衰弱，消耗${shin}点理智，获得${shin}层「望」。`n「望」 伤害骰子威力+$shin，造成的伤害+$($shin*15)%，对抗成功区间+$($shin*5)，攻击后解除。"
        $en+="[Before Use] Unless depleted or mentally weakened, spend $shin SAN for $shin Mang.`nMang grants +$shin damage die power, +$($shin*15)% damage and +$($shin*5) opposed success range until the attack ends."
    }
    $zh+="[对抗时] 目标的燃烧和流血层数之和每有1层，对抗成功区间+10（至多+$($limit*10)）。"
    $zh+="[使用时] 目标的燃烧和流血层数之和每有1层，伤害骰子威力+1（至多+$limit）。"
    $en+="[On Clash] +10 success range per combined stack of Burn and Bleed on the target (max +$($limit*10))."
    $en+="[On Use] +1 damage die power per combined stack of Burn and Bleed on the target (max +$limit)."
    $zh+=@('【I】 1d6','[命中时] 施加1层燃烧。','【II】 1d6')
    $en+=@('【I】 1d6','[On Hit] Inflict 1 Burn.','【II】 1d6')
    $zh+=@('[命中时] 施加1层燃烧。','[命中时] 施加1层燃烧。','[命中时] 施加1层易损。','[命中时] 施加1层易损。下回合开始时自身获得3层攻击等级提升。','[命中时] 施加1层燃烧。下回合对目标施加3层防御等级降低。')[$i]
    $en+=@('[On Hit] Inflict 1 Burn.','[On Hit] Inflict 1 Burn.','[On Hit] Inflict 1 Vulnerable.','[On Hit] Inflict 1 Vulnerable. Gain 3 Attack Level Up next turn.','[On Hit] Inflict 1 Burn. Inflict 3 Defense Level Down next turn.').GetValue($i)
    for($j=2;$j -lt $hits;$j++){
        $stage=@('【III】 1d6','【IV】 1d6')[$j-2]
        $zh+=$stage
        $en+=$stage
        $zh+='[命中时] 追加等同于目标燃烧层数的火焰伤害，随后燃烧层数-1。'
        $en+='[On Hit] Deal extra fire damage equal to Burn stacks, then reduce Burn by 1.'
    }
    $skill.Description=Text-Data ($zh -join "`n")
    $skill.BuffsLink=@(104,103,885432)
    if($i -in 2,3){$skill.BuffsLink+=97264017}
    if($i -eq 3){$skill.BuffsLink+=97264006}
    if($i -eq 4){$skill.BuffsLink+=97264013}
    Add-GuideText "BattleSkill/$($skill.Id)" $skill @{Name=$enMoves[$i];Description=($en -join "`n")}
}
$model=Read-GuideTemplate 'RoleModel/lucio_partner_model'
$model.ModelName='vergilius_guide'
$model.Speaker='维吉里乌斯'
$model.HeadIcons[0].IconResference.Key='vergilius_portrait'
function New-GuideAnimation([string]$action,[string[]]$frames,[bool]$loop=$false){
    $list=@(foreach($frame in $frames){[ordered]@{Sprite=$null;AnimSprite=[ordered]@{ReferenceType=1018;Key="vergilius_$frame"};ShowCount=1;ActiveChild=$false;ChildSprites=@()}})
    [ordered]@{Key=$action;IsLoop=$loop;IsUseOldMode=$false;IntervalTime=0.125;Sprites=$null;SpriteDatas=$list}
}
$breathing=@('idle')+@(1..23 |ForEach-Object {'idle-{0:D2}' -f $_})
$model.AnimationList=@(
    foreach($key in 'idle','battle_idle'){New-GuideAnimation $key $breathing $true}
    foreach($key in 'move','walk','dodge'){New-GuideAnimation $key @('run') $true}
    New-GuideAnimation 'attack' @('thrust')
    New-GuideAnimation 'guard' @('guard','guard')
    foreach($key in 'gethit','hurt','death','coma'){New-GuideAnimation $key @('hit','hit') }
)
$model.PointPosDatas[0].AnimKeys=@($model.AnimationList.Key |Where-Object {$_ -ne 'death'})
$model.PointPosDatas[1].AnimKeys=@('death')
Add-Table 'RoleModel/vergilius_guide' 'RoleModelData' $model
