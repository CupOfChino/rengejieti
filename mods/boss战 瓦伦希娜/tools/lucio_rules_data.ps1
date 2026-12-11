function Lucio-Attr([string]$Field, [int]$Type, [string]$Amount) {
    $attr = (Read-Table 'Item/885111').Data.value.EquipmentConfigData.Arrts[0]
    foreach ($key in 'RoleAttr','RoleSkill','RoleExAttr') {
        $attr[$key].Type = 0
        $attr[$key].Value = $null
    }
    $attr[$Field].Type = $Type
    $attr[$Field].Value = $Amount
    $attr
}

$traitSpecs = @(
    @{ Id = 885321; Name = '拇指子辈'; En = 'The Thumb Apprentice';
        Text = '[进入剧本时] 获得并穿戴巴勒莫剑、切斩刀、胸章——拇指和红领带，并获得1本教本。作为伙伴时，另获得1枚骰子。';
        RuleEn = '[On Entering a Scenario] Gain and equip the Palermo Sword, Slashing Blade, Thumb Badge, and Red Tie. Gain 1 Textbook. As a companion, also receive 1 Die.';
        Links = @() },
    @{ Id = 885322; Name = '决斗'; En = 'Duel';
        Text = "[对抗结束后] 对参与对抗的敌人施加1层决斗高潮，最多5层。`n[命中时] 对目标施加1层决斗高潮。每次使用技能，对同一目标限1次。";
        RuleEn = "[On Clash] After the clash resolves, inflict 1 Duel Climax stack on the enemy, up to 5.`n[On Hit] Inflict 1 Duel Climax stack, once per target per skill use.";
        Links = @(885331) },
    @{ Id = 885323; Name = '巴勒莫剑术'; En = 'Palermo Swordsmanship'; Text = (@(
        '目标每有1层决斗高潮，对其造成的伤害+2%，受到其伤害-5%，对其判定的成功区间+2。'
        '达到2层时，对其造成的伤害+1。'
        '达到3层时，对其行动获得1颗奖励骰。'
        '达到4层时，对其造成的伤害再+1。'
        '达到5层时，攻击命中后对其施加3层肌腱切断。'
    ) -join "`n"); RuleEn = (@(
        'For each Duel Climax stack on the enemy, deal 2% more damage to it, take 5% less damage from it, and gain +2 to the success range of checks against it.'
        'At 2 stacks, deal 1 additional damage to it.'
        'At 3 stacks, gain 1 bonus die on actions against it.'
        'At 4 stacks, deal 1 more damage to it.'
        'At 5 stacks, inflict 3 Severed Tendon stacks on hit.'
    ) -join "`n"); Links = @(885331,885332) },
    @{ Id = 885324; Name = '狩猎标记'; En = "Hunter's Mark";
        Text = "[装备时] 若场上有5层决斗高潮的敌人，解鹿自动以其为主目标并变为范围攻击。`n[攻击后] 若解鹿变为范围攻击，移除主目标的所有决斗高潮，下回合自身获得6层攻击等级提升和2层迅捷。";
        RuleEn = "[While Equipped] If an enemy has 5 Duel Climax stacks, Sezionatura di Cervo locks onto it as the primary target and becomes an area attack.`n[After Attack] If it became an area attack, remove all Duel Climax from the primary target. Next turn, gain 6 Offense Level Up and 2 Haste.";
        Links = @(885331,885333,885337) },
    @{ Id = 885325; Name = '为某人而生的教本'; En = 'A Manual Written for Someone'; Text = (@(
        '意志-10。'
        '[攻击后] 友方瓦伦希娜攻击后，立即对同一目标使用1次「巴勒莫之剑」，每回合限1次。'
        '「解鹿」攻击结束后获得1层逐渐完备的教材，每击杀一个目标再获得1层。'
    ) -join "`n"); RuleEn = (@(
        'Willpower -10.'
        '[After Attack] After allied Valencina attacks, immediately use Sword of Palermo once against the same target, once per turn.'
        'Sezionatura di Cervo grants 1 Evolving Manual stack after attacking and 1 more for each target it kills.'
    ) -join "`n"); Links = @(885331,885334) }
)
foreach ($spec in $traitSpecs) {
    $record = Read-Table 'Trait/885141'
    $trait = $record.Data.value
    $trait.Id = $spec.Id
    $trait.Type = 4
    $key = "Trait.$($spec.Id)"
    $trait.Localization_Name = Lucio-Text "$key.Name" $spec.Name $spec.En
    $trait.Localization_Des = Lucio-Text "$key.Description" $spec.Text $spec.RuleEn $true
    $trait.BuffsLink = $spec.Links
    $trait.Terms = @()
    if ($spec.Id -eq 885325) {
        $trait.CreateEvent.Inherent[0].Datas = @((Lucio-Attr 'RoleAttr' 4 '-10'))
    } else { $trait.CreateEvent = $null }
    Stage-Table "Trait/$($trait.Id)" $record
}
$partner.Specialist.Ids = @($traitSpecs.Id)

function Lucio-Image([string]$Path, [string]$Kind, [string]$Type, [string]$Key) {
    $relative = "$texture/$Kind/$Key.png"
    Stage-Copy $relative $Path
    Register-Image $Type $relative
}

$buffSpecs = @(
    @{ Id = 885331; Name = '决斗高潮'; En = 'Duel Climax'; Key = 'lucio_duel_icon'; File = '15px-决斗高潮.png'; Max = 5; Effect = 1;
        Text = '上限5层。达到3层时，速度-10。卢西奥与带有决斗高潮的敌人交战时，按其层数获得巴勒莫剑术的加成。';
        RuleEn = 'Maximum 5 stacks. At 3 or more stacks, Speed -10. Lucio gains Palermo Swordsmanship bonuses based on the stacks of Duel Climax on the enemy he engages.' },
    @{ Id = 885338; Name = '决斗高潮'; En = 'Duel Climax'; Key = 'lucio_duel_icon'; Max = 5; Effect = 2;
        Text = '负面状态，上限5层。达到3层时，速度-10。卢西奥与带有决斗高潮的敌人交战时，按其层数获得巴勒莫剑术的加成。';
        RuleEn = 'Negative status. Maximum 5 stacks. At 3 or more stacks, Speed -10. Lucio gains Palermo Swordsmanship bonuses based on the stacks of Duel Climax on the enemy he engages.' },
    @{ Id = 885339; Name = '威力降低'; En = 'Power Down'; Key = 'lucio_power_down_icon'; File = 'PowerDown.png'; Max = 0; Effect = 2;
        Text = "每层使造成的伤害-1、对抗判定成功区间-5。`n[回合结束时] 移除全部层数。";
        RuleEn = "Each stack reduces damage dealt by 1 and the success range of clash checks by 5.`n[Turn End] Remove all stacks." },
    @{ Id = 885332; Name = '肌腱切断'; En = 'Severed Tendon'; Key = 'lucio_tendon_icon'; File = 'SeveredTendon.png'; Max = 3; Effect = 2;
        Text = ('上限3层。造成的伤害-1，判定成功区间-5，斗殴-10。每层使速度、闪避和运动各-5。', '[回合结束时] 减少1层。' -join "`n");
        RuleEn = "Maximum 3 stacks. Damage dealt -1, check success range -5, and Brawl -10. Each stack reduces Speed, Dodge, and Sport by 5.`n[Turn End] Lose 1 stack." },
    @{ Id = 885333; Name = '攻击等级提升'; En = 'Offense Level Up'; Key = 'lucio_attack_level_icon'; File = '15px-攻击等级提升.png'; Max = 0; Effect = 1;
        Text = ('每层使普通攻击伤害+1%，每有3层使斗殴判定成功区间+1。', '[回合结束时] 清空。' -join "`n");
        RuleEn = "Each stack increases basic attack damage by 1%. Every 3 stacks grant +1 to the Brawl check success range.`n[Turn End] Remove all stacks." },
    @{ Id = 885334; Name = '逐渐完备的教材'; En = 'Evolving Manual'; Key = 'lucio_manual_icon'; File = 'EvolvingManual.png'; Max = 5; Effect = 1;
        Text = "上限5层。每层使速度+5、所有判定成功区间+2、造成的伤害+5%、受到的伤害-5%。`n达到3层时，技能施加震颤时额外施加1层。`n达到5层时，技能施加燃烧时额外施加1层。";
        RuleEn = "Maximum 5 stacks. Each stack grants +5 Speed, +2 to all check success ranges, +5% damage dealt, and -5% damage taken.`nAt 3 or more stacks, skills that inflict Tremor inflict 1 extra stack.`nAt 5 stacks, skills that inflict Burn inflict 1 extra stack." }
)
foreach ($spec in $buffSpecs) {
    $record = Read-Table 'Buff/885138'
    $buff = $record.Data.value
    $buff.Id = $spec.Id
    $key = "Buff.$($spec.Id)"
    $buff.Name = Lucio-Text "$key.Name" $spec.Name $spec.En
    $buff.Des = Lucio-Text "$key.Description" $spec.Text $spec.RuleEn $true
    $buff.IconPath = "UI/Textures/Icon/Buff/$($spec.Key)"
    $buff.IconPathReference = Ref 1007 $spec.Key
    $buff.BuffEffectType = $spec.Effect
    $buff.InitLayer = 1
    $buff.MaxLayer = $spec.Max
    $buff.Arrts = @()
    $buff.Events = @()
    if ($spec.File) {
        $icon = if ($spec.File -like '15px-*') { Join-Path $chapterAssets.FullName $spec.File }
            else { Join-Path $source "状态图标/$($spec.File)" }
        Lucio-Image $icon 'BuffIcon' '1007' $spec.Key
    }
    Stage-Table "Buff/$($buff.Id)" $record
}

$burst = '[引爆时] 下回合获得2层攻击等级提升，每回合最多触发3次。'
$burstEn = '[On Burst] Gain 2 Offense Level Up stacks next turn, up to 3 times per turn.'
$gearSpecs = @(
    @{ Id = 885310; Template = 885111; Name = '巴勒莫剑'; En = 'Palermo Sword'; Key = 'lucio_sword_icon';
        Stats = @((Lucio-Attr 'RoleSkill' 101 '5'),(Lucio-Attr 'RoleExAttr' 112 '1')); Links = @(885132,885333);
        Text = ('[装备时] 斗殴+5，护甲+1。', '[命中时] 对目标施加1层震颤，每回合限2次。', $burst -join "`n");
        RuleEn = "[While Equipped] Brawl +5, Armor +1.`n[On Hit] Inflict 1 Tremor stack, up to twice per turn.`n$burstEn" },
    @{ Id = 885311; Template = 885113; Name = '切斩刀'; En = 'Slashing Blade'; Key = 'lucio_cutlass_icon';
        Stats = @((Lucio-Attr 'RoleAttr' 1 '5')); Links = @(885132,885333);
        Text = ('[装备时] 力量+5。','[攻击时] 目标每有1层震颤，对其造成的伤害+2%，上限20%。', $burst -join "`n");
        RuleEn = "[While Equipped] Strength +5.`n[On Attack] Deal 2% more damage per Tremor stack on the enemy, up to 20%.`n$burstEn" },
    @{ Id = 885312; Template = 885116; Name = '胸章——拇指'; En = 'Thumb Badge'; Key = 'lucio_badge_icon';
        Stats = @((Lucio-Attr 'RoleSkill' 403 '5')); Links = @(); Text = '[装备时] 最大生命值+4，交涉+5。';
        RuleEn = '[While Equipped] Maximum HP +4, Persuasion +5.' },
    @{ Id = 885313; Template = 885116; Name = '红领带'; En = 'Red Tie'; Key = 'lucio_tie_icon';
        Stats = @((Lucio-Attr 'RoleExAttr' 112 '1'),(Lucio-Attr 'RoleSkill' 403 '5')); Links = @(); Text = '[装备时] 护甲+1，交涉+5。';
        RuleEn = '[While Equipped] Armor +1, Persuasion +5.' },
    @{ Id = 885316; Template = 885116; Name = '骰子'; En = 'Die'; Key = 'partner_die_icon';
        Stats = @(); Links = @(); Text = '[装备时] 伙伴瓦伦希娜或卢西奥使用完整的攻击技能组。卸下后恢复抽取攻击技能。';
        RuleEn = '[While Equipped] Valencina or Lucio can choose from their full attack skill list. Unequip to resume drawing attack skills.' }
)
foreach ($spec in $gearSpecs) {
    $record = Read-Table "Item/$($spec.Template)"
    $item = $record.Data.value
    $item.ItemId = $spec.Id
    $item.UniqueKey = $spec.Key -replace '_icon$',''
    $key = "Item.$($spec.Id)"
    $item.ItemName = Lucio-Text "$key.Name" $spec.Name $spec.En
    $item.ItemDes = Text-Data ''
    $item.ItemEffectDes = Lucio-Text "$key.Effects" $spec.Text $spec.RuleEn $true
    $item.IconPath = "UI/Textures/Icon/Item/$($spec.Key)"
    $item.IconPathReference = Ref 1004 $spec.Key
    $item.BuffsLink = $spec.Links
    $item.Terms = @()
    $gear = $item.EquipmentConfigData
    $gear.Arrts = $spec.Stats
    if ($spec.Id -le 885311) {
        $gear.Damage.Value = '1D8'
        $gear.Damage.DB_Bonus = 0
        $gear.Damage.AddAttrs = @()
    }
    if ($spec.Id -ne 885312) { $gear.InfoDatas = @() }
    $line = if ($spec.Id -le 885311) { "武器面板伤害1D8。`n" + $spec.Text } else { $spec.Text }
    $lineEn = if ($spec.Id -le 885311) { "Weapon Damage: 1D8.`n" + $spec.RuleEn } else { $spec.RuleEn }
    $gear.OverrideDesc = Lucio-Text "$key.Equipment" $line $lineEn $true
    Lucio-Image (Join-Path $source "装备图标/$($spec.Key).png") 'ItemIcon' '1004' $spec.Key
    Stage-Table "Item/$($item.ItemId)" $record
}
