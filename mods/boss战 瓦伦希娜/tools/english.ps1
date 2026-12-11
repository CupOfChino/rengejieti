# 外层键为生成表的相对路径（不含扩展名）。内层键支持点分路径（数组下标用数字段）。
$ValennaEnglish = @{}
function Add-ValennaEnglish([string]$Path, [string]$NameField, [string]$Name, [string]$DescriptionField, [string]$Description) {
    $ValennaEnglish[$Path] = @{ $NameField = $Name; $DescriptionField = $Description }
}

$poiseBonus = '[On Use] At 6 or more Poise, each hit deals +1 damage (max +1).'
$stackBonus = '[On Use] Each hit deals +1 damage per 6 combined stacks of Burn and Tremor on the target (max +2).'
$spendRound = 'Spend 1 Acceleration Round if available.'
$hitTremor = '[On Hit] Inflict 1 Tremor.'
$hitBurnTremor = '[On Hit] Inflict 1 Burn and 1 Tremor.'
$spentRoundBurn = '[On Hit After Spending Ammo] Inflict 1 Burn.'
$scorch = '[On Hit] Convert Tremor to Tremor - Scorch.'
$burst = '[On Hit] Trigger Tremor Burst once.'
$clashLossEn = '[On Clash Loss] This skill still hits the target, deals 90% less attack damage, and can trigger Tremor Burst only once against that target.'
$gainFocusEn = '[On Use] With at least 2 SP and while free of Frail and Unhinged, spend 2 SP and gain 1 Mang.'
$huntExecutionEn = '[Disposal Only] The target takes 50% more critical damage and suffers twice the effect of Tremor Bursts from Disposal.'
$skillText = @{
    885121 = @('Colpi di Taglio', (
        'Brawl check | 2 hits', $poiseBonus,
        '【I】 1d4', '[On Hit] Inflict 1 Burn.',
        '【II】 1d4', '[On Hit] Immediately resolve the target''s Burn once using the standard rules (1d3 Fire damage per stack).',
        '[On Critical Hit] Inflict 1 Tremor.' -join "`n"))
    885124 = @('Colpo di Punta', (
        'Combined Brawl and Shoot check | 2 hits', $poiseBonus,
        '【I】 1d3', $spendRound, $hitTremor, $spentRoundBurn,
        '【II】 1d4', $spendRound, $hitTremor, $spentRoundBurn -join "`n"))
    885125 = @('Sezionatura di Coniglio', (
        'Brawl check | 2 hits', $poiseBonus,
        '【I】 1d3', '[On Hit] Inflict 2 Tremor.',
        '【II】 1d4', $scorch, $burst -join "`n"))
    885126 = @('Sezionatura di Cervo', (
        'Combined Brawl and Dexterity check | 3 hits', $poiseBonus, $stackBonus, '[On Use] Gain 4 Poise.', $gainFocusEn, $clashLossEn,
        '【I】 1d6', $hitBurnTremor,
        '【II】 1d6', '[On Hit] Inflict 2 Tremor.',
        '【III】 1d6', 'If Mang is spent, this hit gains +2 base damage.', $scorch, '[On Hit] Trigger Tremor Burst twice.' -join "`n"))
    885127 = @('I''ll Gladly Blast a Hole Through You', (
        'Combined Brawl and Shoot check | 3 hits', $poiseBonus,
        '[On Use] At 6 or more combined stacks of Burn and Tremor on the target, each hit deals +1 damage.',
        '[On Use] Gain 2 Poise.',
        '【I】 1d4', $spendRound, $hitTremor, $spentRoundBurn,
        '【II】 1d4', $spendRound, $hitTremor, $spentRoundBurn,
        '【III】 1d6', $burst -join "`n"))
    885128 = @('Sezionatura di Elefante', (
        'Combined Brawl and Dexterity check | 4 hits', $poiseBonus, $stackBonus, '[On Use] Gain 3 Poise.', $clashLossEn,
        '【I】 1d4', $spendRound, '[On Hit] Inflict 1 Burn.', '[On Hit] Inflict 2 Tremor.', $spentRoundBurn,
        '【II】 1d4', $spendRound, '[On Hit] Inflict 1 Burn.', '[On Hit] Inflict 2 Tremor.', $spentRoundBurn,
        '【III】 1d6', $spendRound, $spentRoundBurn, $scorch,
        '【IV】 1d6', '[On Hit] Trigger Tremor Burst twice.', '[On Critical Hit] Trigger 2 additional bursts.' -join "`n"))
    885129 = @('Disposal', (
        'Brawl check, minimum result: Success | 5 hits', $poiseBonus,
        'Automatically locks onto the Game Target. This skill always hits and cannot be cancelled. It skips all clashes and dodges, including Precognition. Allies cannot intercept it.',
        'Each hit deals 1 base damage. Below 10 Eye of Precognition stacks, roll no additional damage die.',
        'At 10 Eye of Precognition stacks, roll 1d2. At 20, roll 1d4. At 30, roll 1d6.',
        $stackBonus, '[On Use] Deal +10% damage for each combined stack of Tremor or Burn on the target, up to +100%. Double this bonus if the target has armor.',
        '[On Use] Double the damage of the hit if the target is at half HP or lower.',
        '[On Use] Gain 3 Poise.',
        $gainFocusEn,
        '[After Attack] Refill Acceleration Rounds to 10.',
        '[After Attack] Remove the target''s Game Target mark.',
        '[On Kill] Mark another enemy next round.',
        '【I】 1 + Eye of Precognition damage die', $hitBurnTremor,
        '【II】 1 + Eye of Precognition damage die', $hitBurnTremor,
        '【III】 1 + Eye of Precognition damage die', $hitBurnTremor,
        '【IV】 1 + Eye of Precognition damage die', $hitBurnTremor, $scorch,
        '【V】 1 + Eye of Precognition damage die', 'Spend up to 5 Acceleration Rounds.',
        'If Mang is spent, this hit gains +2 base damage.',
        $hitBurnTremor,
        '[On Hit] Trigger Tremor Burst 3 times.', '[On Critical Hit] Trigger 2 additional bursts.' -join "`n"))
    885151 = @('Reload and Change Background', '[On Use] Refill Acceleration Rounds and switch the battle background and music.')
    885152 = @('Precognition', (
        'When dodging with Precognition, each stack of Eye of Precognition adds 1 more to this check''s success range, stacking with the eye''s own bonus.',
        'You can dodge normally undodgeable attacks, including thrown items, spells, and counterattacks after an enemy dodges your attack. On a success, you avoid the effect on yourself.',
        'These special dodges do not trigger [Sezionatura di Coniglio]. Dodging every hit of a normal attack still lets you counter with [Sezionatura di Coniglio].',
        '[On Use] Refill Acceleration Rounds, once per action round.',
        '[On Dodge] Gain 1 Poise, up to twice per action round.',
        '[On Dodge] Restore 1 SP, up to twice per battle.' -join "`n"))
}
foreach ($entry in $skillText.GetEnumerator()) {
    Add-ValennaEnglish "BattleSkill/$($entry.Key)" 'Name' $entry.Value[0] 'Description' $entry.Value[1]
}
Add-ValennaEnglish 'BattleSkill/885122' 'Name' 'Returning Flame' 'Description' 'Follow a close-range rising slash with a backswing. Hits twice for 1 base damage each.'
Add-ValennaEnglish 'BattleSkill/885123' 'Name' 'Crossflash Pursuit' 'Description' 'Follow two crossing slashes with a flash of the gunblade. Hits 3 times for 1 base damage each.'
Add-ValennaEnglish 'BattleSkill/885130' 'Name' 'Precognition' 'Description' 'Prepare Precognition. After dodging every hit of one enemy attack, counter with Sezionatura di Coniglio.'

Add-ValennaEnglish 'PartnerData/885101' 'CharacterName' 'Valencina' 'CharacterDes' '<color=#FF4040>Underboss</color> · The Fingers · The Thumb · House of Spiders · War Hero · <color=#FF4040>Seven Great Families</color> · Smoke War'
$ValennaEnglish['PartnerData/885101']['AI.CommonActions.0.Name'] = 'Colpi di Taglio'
$ValennaEnglish['PartnerData/885101']['CustomTags'] = @('The Fingers', 'The Thumb', 'House of Spiders', 'War Hero', 'Smoke War')
$ValennaEnglish['Charator/885220'] = @{
    CharacterName = 'Lucio'; CharacterDes = 'House of Spiders · The Thumb Apprentice'
    CustomTags = @('The Fingers', 'The Thumb', 'House of Spiders')
}
$ValennaEnglish['Charator/885201'] = @{
    CharacterName = $ValennaEnglish['PartnerData/885101']['CharacterName']
    CharacterDes = $ValennaEnglish['PartnerData/885101']['CharacterDes']
    CustomTags = $ValennaEnglish['PartnerData/885101']['CustomTags']
}

$ValennaEnglish['Charator/885227'] = $ValennaEnglish['Charator/885201']

$traitText = @{
    885141 = @('La Spada di Palermo', "Stealth -10.`nUse the seven Palermo sword techniques in the attack menu.`nWith Time to Hunt, automatically designate a Game Target at the start of battle.")
    885142 = @('Precognition', ("Automatically equip the exclusive Eye of Precognition when entering a scenario or battle.",
        'While the Eye of Precognition is active, [Precognition] replaces Dodge. When dodging with Precognition, each stack of Eye of Precognition adds 1 more to the check''s success range.',
        'After dodging every hit of a normal attack, counter with Sezionatura di Coniglio.' -join "`n"))
    885143 = @('Time to Hunt', (
        '[Battle Start] Randomly mark one enemy as the Game Target.',
        'Valencina is immune to Game Target.',
        'Deal +20% damage to the Game Target.',
        'The Game Target has exactly 10 Speed.', $huntExecutionEn,
        'Disposal locks onto the Game Target and clears the mark after attacking. If it kills the Game Target, mark another enemy next round.',
        'At the end of every third action round, if no mark remains, designate a new Game Target next round.',
        '[On Killing the Game Target] Other human enemies make a Willpower check. On failure, they gain Fear.' -join "`n"))
    885144 = @('The Shame of Famiglia Bognatelli', (
        '[On Entering a Scenario] Gain 1,000 funds. As a companion, also receive 1 Die.',
        'On entering or clearing a scenario, replenish your supply to 3 Fine Cigars and 1 bottle of High-Proof Vodka, and refill Acceleration Rounds.',
        '[Battle Start] Refill Acceleration Rounds to 10.' -join "`n"))
    885145 = @('War Hero - Valencina', "Willpower +10.`nMaximum SP +15.")
    885146 = @('Chronic Drunkard', "Brawl -5, Ranged Attack -5, Strength -5.`nConstitution -10, Craft -10.")
    885147 = @('Golden Ticket from a Dream', 'Observation +5, Perception +5.')
    885156 = @('Accelerating Future', ('[On Clash] Gain 1 stack of Accelerating Future.',
        '[On Clash Loss] Lose all stacks.',
        'You can gain stacks while the Eye of Precognition is not overheated. A successful standalone dodge also grants 1 stack.',
        "Each stack increases the success range of all checks by $([ValennaBattle.StrikeProfiles]::ForesightRangePerStack), with a further +$([ValennaBattle.StrikeProfiles]::ForesightClashRangePerStack) per stack on clash checks." -join "`n"))
    885202 = @('Boss Battle - Finish It Quickly', ("Willpower +100. Maximum Willpower +100.`nAttacks cannot be cancelled. Dodge checks gain 1 bonus die. Immune to Stun, Charm, Fear, and Fracture.`nTake 80% less damage from negative statuses and 50% less damage from spells.`n[When Valencina Enters] Gain 2 action slots. The enemy with the fewest slots gains 1 slot for the rest of the battle. If your side now has fewer total slots, gain 1 additional slot.`n[When Lucio Falls] Compare both sides again. If your side has fewer slots, replace the additional bonus with half his last slot count, rounded up. Otherwise, remove the additional bonus.`n[Turn Start] Eye of Precognition recovers 10 charge while it is not overheated.`n[When Hit] Eye of Precognition loses 5 charge.`n[Assisted Dodge] Spend 1 charge against three or more enemies still in battle, 3 against two, or 5 against one."))
    885221 = @('A Hard-Fought Battle', "[Battle Start] Lose 20% of maximum HP.`n[Turn Start] On each of the first 3 turns, gain 3 Power Down.`nUntil Valencina enters, deal 50% less damage and HP cannot fall below 50%.`nAt the start of the turn after first reaching the HP floor, Valencina joins. Non-summoned investigators and companions gain Blood Shield based on party size.")
    885222 = @('Faltering Stance', "[After Clash] Inflict 1 Duel Climax.`n[On Hit] Inflict 1 Duel Climax, once per target per skill. This is a negative status with a maximum of 5 stacks.`n[Turn Start] If an enemy has 5 Duel Climax, use the area Sezionatura di Cervo pattern. On the following turn, skip every pattern containing Sezionatura di Cervo.")
    885223 = @('Desperate Struggle', "[When Valencina Enters] Gain 2 Protection. Set your action slots to 3.`n[At Each Subsequent Turn Start] Gain 1 Support Defense.")
    885224 = @('Finish It Quickly (Lucio)', "Maximum HP +100. Willpower and maximum Willpower +100.`nAttacks cannot be cancelled. Immune to Stun, Charm, Fear, and Fracture.`nTake 80% less damage from negative statuses and 50% less damage from spells.`n[Battle Start] Gain 1 action slot, plus 1 per non-summoned enemy. The first enemy in action order gains 1 action slot for the rest of the battle.")
    885225 = @('Shin (心) - Valencina', 'When hit, or when Lucio falls, gain Shin (心) - Valencina.')
    885226 = @('Lucio, You Useless Wretch', 'At the start of the turn after Lucio falls, activate Time to Hunt.')
    885228 = @('Boss Battle - Finish It Quickly', ("Willpower +100. Maximum Willpower +100.`nAttacks cannot be cancelled. Dodge checks gain 1 bonus die. Immune to Stun, Charm, Fear, and Fracture.`nGain 1 action slot, plus 1 per enemy present at battle start. The slot count is fixed for the battle.`n[Battle Start] The first enemy in action order gains 1 action slot for this battle.`n[Turn Start] Eye of Precognition recovers 10 charge while it is not overheated.`n[When Hit] Eye of Precognition loses 5 charge.`n[Assisted Dodge] Spend 1 charge against three or more enemies still in battle, 3 against two, or 5 against one."))
    885203 = @('Famiglia Purger', "Earn this trait by winning the Reception in the Thumb Hall.`n[On Entering a Scenario] Receive the Famiglia Purger set in your inventory.")
    885155 = @('Shin (心) - Valencina', (
        "Speed +$([ValennaBattle.StrikeProfiles]::HeartSpeed).",
        '[While Awakened] When a combat skill inflicts Tremor, inflict 1 extra stack.',
        '[While Awakened] When a combat skill grants Poise, gain 1 extra stack.',
        '[While Awakened] Before attacking, gain +5% attack damage against the target for every 10 points your Speed exceeds theirs, up to +50%.' -join "`n"))
}
foreach ($entry in $traitText.GetEnumerator()) {
    Add-ValennaEnglish "Trait/$($entry.Key)" 'Localization_Name' $entry.Value[0] 'Localization_Des' $entry.Value[1]
}

$eyeName = 'Eye of Precognition'
$imperfectEyeName = 'Imperfect Eye of Precognition'
$momentaryName = 'Momentary Foresight'
$eyeClashRule = '[On Clash] Gain 1 bonus die.'
$futureRangeRule = "Each stack increases the success range of all checks by $([ValennaBattle.StrikeProfiles]::ForesightRangePerStack), with a further +$([ValennaBattle.StrikeProfiles]::ForesightClashRangePerStack) per stack on clash checks."
$eyeLore = 'This eye does not see the future through magic. It works more like a computer, analyzing everything in its field of view to predict what will happen next.'
$eyeDodgeRule = '[Turn Start] If the Eye of Precognition is not overheated, replace your Dodge with [Precognition].'
$eyeRangeRule = 'Each stack of charge increases the success range of all checks by 1.'
$eyeAssist = '[Assisted Dodge] Spend 5 charge to gain 2 bonus dice.'
$imperfectAssist = '[Assisted Dodge] Spend 5 charge to gain 1 bonus die. Gain 1 additional bonus die if you had at least 10 charge before spending it.'
$supplyEquipText = @{
    885114 = '[While Equipped] Restore 1 SP per exploration round.'
    885115 = "Valencina has had too much to drink.`n[While Equipped] Deal 90% less damage."
}
$supplyUseText = @{
    885114 = ('Holds up to 3 cigars.', '[On Use] Spend 1 charge to restore 4 SP. Can be used in battle.' -join "`n")
    885115 = ('Carries 1 bottle.',
        '[Drink] Restore all HP and 1D4 SP, then become Drunk. Can be used in battle.',
        'Drunk lasts 8 rounds, counting both combat and exploration. Action checks gain 1 penalty die.' -join "`n")
}
$itemText = @{
    885111 = @('Palermo - Gunblade', 'Valencina carries this gunblade slung across her back. Famiglia Bognatelli custom Acceleration Rounds fire the instant she strikes at close range.', (
        '[While Equipped] Dodge +5, Sport +5.',
        '[Battle Start] Refill Acceleration Rounds to 10.',
        '[On Hit] If this hit spent an Acceleration Round and passed the Shoot check, inflict 1 Burn and 1 Tremor.',
        '[On Burst] Gain 1 Damage Up at the start of the next round. Queue up to 3 stacks per action round.',
        '[Turn End] Clear all Damage Up stacks.' -join "`n"), '1D6')
    885112 = @($eyeName, $eyeLore, ((@($eyeDodgeRule,
        "$eyeRangeRule This stacks with the extra bonus from [Precognition].", $eyeClashRule) + @(
        "[Turn Start] Recover $([ValennaBattle.StrikeProfiles]::ChargeRecovery) charge in combat and exploration, up to 30.",
        '[When Hit] Lose 5 charge.',
        $eyeAssist,
        'Within one attack, a successful dodge carries the bonus dice to the next hit. After a failed dodge, assistance can activate again on the next hit.',
        '[On Dodge] Restore 1 SP.',
        'At zero charge, enter Eye of Precognition - Overheat. Dodge checks receive 1 penalty die.',
        'While overheated, build 10 stacks at the start of each turn. Recover at 30 stacks.')) -join "`n"))
    885113 = @('Palermo - Cutlass', 'Valencina wears the other Palermo blade at her hip. She uses this one-handed sword for Colpi di Taglio.', (
        '[While Equipped] Brawl +5, Strength +5.',
        '[On Attack] Count the target''s combined Burn and Tremor stacks.',
        'Deal +5% damage per stack, up to +100%.',
        'If the target still has armor, deal +10% damage per stack instead, up to +200%.' -join "`n"), '2D4')
    885114 = @('Fine Cigars', 'A chain smoker''s favorite. “Where does that chain smoker get the money for custom rounds and expensive cigars?”',
        ($supplyEquipText[885114] + "`n" + $supplyUseText[885114]))
    885115 = @('High-Proof Vodka', 'A drunkard''s favorite. Valencina always keeps a bottle for herself.',
        ($supplyEquipText[885115] + "`n" + $supplyUseText[885115]))
    885116 = @('Commander''s Hat', 'A deep-red, wide-brimmed hat with gold trim on the crown and brim. Standard issue for the family''s second-rank commanders.', '[While Equipped] Diplomacy +5, Armor +1, maximum HP +4.')
}
$imperfectId = [ValennaBattle.StrikeProfiles]::ImperfectEyeItemId
$imperfectEyeRules = @(
    '[While Equipped] Use normal Dodge.'
    $eyeRangeRule
    ($itemText[885112][2] -split "`n" | Select-Object -Skip 2 | Where-Object { $_ -ne $eyeClashRule } | ForEach-Object {
        if ($_ -eq $eyeAssist) { $imperfectAssist }
        else { $_.Replace($eyeName, $imperfectEyeName) }
    })
    '[On Clash] If the Imperfect Eye of Precognition is not overheated, gain 1 stack of Momentary Foresight. On loss, clear all stacks.'
    "Momentary Foresight: $futureRangeRule"
    '[On Hit] Trigger Tremor Burst on the target, once per turn.'
) -join "`n"
$itemText[$imperfectId] = @($imperfectEyeName, $eyeLore, $imperfectEyeRules)
foreach ($originalId in 885111, 885113, 885114, 885115, 885116) {
    $copy = @($itemText[$originalId].Clone())
    $copy[2] = "Famiglia Purger set.`n" + $copy[2]
    $copy[2] += switch ($originalId) {
        885111 { "`n[On Hit] On a successful Shoot check with ammo available, spend 1 Acceleration Round to deal 1D6 shot damage and trigger Tremor Burst once.`nUsing this weapon in the off hand incurs no off-hand penalty die." }
        885113 { "`n[On Hit] Inflict 2 Tremor.`n[Counter after Dodge] Convert the target's Tremor to Tremor - Scorch and trigger Tremor Burst once.`nUsing this weapon in the off hand incurs no off-hand penalty die." }
        885116 { "`n[While Equipped] Constitution +10." }
        default { '' }
    }
    $itemText[$originalId + 100] = $copy
}
foreach ($entry in $itemText.GetEnumerator()) {
    $id = [int]$entry.Key
    $translation = $entry.Value
    $fields = @{ ItemName = $translation[0]; ItemDes = $translation[1]; ItemEffectDes = $translation[2] }
    switch ($id) {
        { $_ -in 885111, 885113, 885211, 885213 } { $fields['EquipmentConfigData.OverrideDesc'] = "Weapon damage: $($translation[3]).`n$($translation[2])" }
        { $_ -in 885112, 885116, 885216, $imperfectId } { $fields['EquipmentConfigData.OverrideDesc'] = $translation[2] }
        { $_ -in 885114, 885115, 885214, 885215 } {
            $baseId = if ($id -in 885214, 885215) { $id - 100 } else { $id }
            $prefix = if ($baseId -ne $id) { "Famiglia Purger set.`n" } else { '' }
            $fields['ConfigData.0.OverrideDesc'] = $supplyUseText[$baseId]
            $fields['EquipmentConfigData.OverrideDesc'] = $prefix + $supplyEquipText[$baseId]
        }
    }
    if ($id -in 885115, 885215) {
        $fields['EquipmentConfigData.ConfirmEquipDesc'] = 'Equipping vodka reduces the damage you deal by 90%. This is for watching skill animations. Remember to unequip it before an important fight. Equip it anyway?'
    }
    $ValennaEnglish["Item/$id"] = $fields
}
$ValennaEnglish['MythicalItem/885112'] = @{
    Localization_Name = $eyeName
    Localization_Des = 'The relic known as Odin''s Eye is one fragment of an artifact split into three pieces.'
    Localization_Effct = "$eyeRangeRule`nRestore 1 SP after a successful dodge.`n$eyeClashRule"
}
$ValennaEnglish["MythicalItem/$imperfectId"] = @{
    Localization_Name = $imperfectEyeName
    Localization_Des = $ValennaEnglish['MythicalItem/885112'].Localization_Des
    Localization_Effct = $imperfectEyeRules
}
$buffText = @{
    885131 = @('Poise', (
        '[On Hit] Each hit rolls for a critical independently. Each stack adds 5% critical chance, up to 100%.',
        '[On Critical] Deal 1.2 times damage for this hit and spend 1 stack.',
        'With more than 10 Poise when you roll for the critical, deal 1.4 times damage and spend 1 additional stack.',
        '[Turn End] Lose 1 stack.' -join "`n"))
    885132 = @('Tremor', (
        '[On Burst] Increase the Stagger meter by half of the Tremor stacks, rounded up, then consume 1 Tremor.',
        'With at least 5 Tremor stacks before the burst, consume an additional third of those stacks, rounded down, up to 3 extra stacks.',
        'This increases the Stagger gain by 25%, rounded up.',
        'Each increase is capped at one third of the target''s Willpower, rounded down. If Willpower is positive, the cap is at least 1.',
        'The Stagger meter fills at the target''s Willpower. At full, the target falls into a Coma for 1 action round. Afterward, the meter resets to zero.',
        'The meter cannot build while the target is in a Coma.',
        '[Turn End] Lose 1 stack.' -join "`n"))
    885133 = @('Burn', 'This status follows the standard Burn rules.')
    885134 = @('Tremor - Scorch', (
        'Converted from Tremor. Retains existing stacks and absorbs new Tremor stacks.',
        '[On Burst] Resolve a normal Tremor Burst, then deal explosion damage.',
        'Explosion damage equals half of the combined Burn and Tremor stacks before the burst.',
        'With at least 5 Tremor stacks before the burst, increase this explosion damage by 25%. Round down the result.',
        'Also consume 1 Burn stack.',
        '[Turn End] Lose 1 stack.' -join "`n"))
    885135 = @($eyeName, ((@('Maximum charge is 30.', $eyeRangeRule, $eyeClashRule, $eyeDodgeRule) + @(
        "[Turn Start] Recover $([ValennaBattle.StrikeProfiles]::ChargeRecovery) charge in combat and exploration.",
        '[When Hit] Lose 5 charge.',
        $eyeAssist,
        'At zero charge, enter Eye of Precognition - Overheat.',
        'For the boss charge costs, see Boss Battle - Finish It Quickly.')) -join "`n"))
    885136 = @('Eye of Precognition - Overheat', (
        '[While Overheated] Dodge checks receive 1 penalty die.',
        '[Turn Start] Build 10 stacks in combat and exploration.',
        'At 30 stacks, return to Eye of Precognition.' -join "`n"))
    885137 = @('Acceleration Round', (
        'Store up to 10 rounds.',
        '[On Spending] Roll one hidden Shoot check per hit.',
        'The round is spent even if the check fails.',
        '[On Successful Check] This hit deals +10% damage.',
        'Gain 1 Poise per round spent.' -join "`n"))
    885138 = @('Accelerating Future', (
        'Maximum 5 stacks. Each stack grants Brawl +1 and Sport +1.',
        $futureRangeRule,
        'At 5 stacks, gain 1 bonus die on checks for actions other than spells.',
        '[On Clash Loss] Lose all stacks.',
        '[On Attack] The next attack you initiate deals +5% damage per stack. Clear all stacks afterward.',
        'Sezionatura di Coniglio neither consumes the stacks nor gains their damage bonus.' -join "`n"))
    885139 = @('Game Target', (
        'Take +20% damage from whoever marked you.',
        'Your Speed is fixed at 10.', $huntExecutionEn,
        'Disposal can only select the Game Target.' -join "`n"))
    885140 = @('Shin (心) - Valencina', ($traitText[885155][1].Replace('[While Awakened] ', '')))
    885148 = @('Tremor Burst', 'Trigger the target''s Tremor Burst and resolve each burst separately. If the status has become Tremor - Scorch, also resolve its explosion.')
    885150 = @('Drunk', "Lasts 8 rounds, counting both combat and exploration.`n[On Check] Action checks gain 1 penalty die.")
    885204 = @('Blood Shield', "Armor +1.`n[When Valencina Enters] Gain 300 stacks solo. In the Full Reception, gain 250 each in a duo or 200 each in a trio.`nWhen facing Valencina directly, gain 200 each in a duo or 150 each in a trio.`nWhile stacks remain, take 50% less damage and lose 1 stack per point of damage absorbed in place of HP.`n[Turn Start] Restore 5 stacks.`n[On Hit] Apply 1 Bind next round.")
    885205 = @('Bind', "Speed -10 per stack. Cannot reduce Speed below 10.`n[Turn End] Clear all stacks.")
    885206 = @('The Reception Continues', "[On Gain] Start the battle with 80% of your current HP.`nTake 75% less damage from debuffs.`nWhen a skill inflicts Tremor, inflict 1 additional stack of Tremor.")
    885229 = @('Emergency K Corp. Ampule', "[Battle Start] Non-summoned investigators and companions share 3 ampule stacks.`n[At 0 HP] Spend 1 shared stack to avoid falling, restore all HP, and refill Blood Shield to its starting stack count.")
    885207 = @('Emergency K Corp. Ampule', "[Battle Start] Non-summoned investigators and companions share 6 ampule stacks.`n[At 0 HP] Spend 1 shared stack to avoid falling, and restore all HP. Once Valencina enters, also refill Blood Shield to its entry stack count.")
    ([ValennaBattle.StrikeProfiles]::BossHuntingPreyId) = @('Game Target', "Take +20% damage from whoever marked you.`nYour Speed is fixed at 10.`n$huntExecutionEn`nIgnores status immunity. Cannot be cleansed, reflected, or transferred.`nDisposal can only select the Game Target and clears the mark on hit.")
    885153 = @('Damage Up', "Deal +10% normal damage per stack.`n[Turn End] Clear all stacks.")
    885154 = @('Mang', 'Spend this status on the last hit of Sezionatura di Cervo or Disposal to add +2 base damage.')
}
$buffText[[ValennaBattle.StrikeProfiles]::MomentaryForesightId] = @($momentaryName,
    (($buffText[885138][1] -split "`n" | Select-Object -SkipLast 1) -join "`n"))
$buffText[[ValennaBattle.StrikeProfiles]::ImperfectEyeChargeId] = @($imperfectEyeName,
    (($buffText[885135][1] -split "`n" | Where-Object { $_ -ne $eyeDodgeRule -and $_ -ne $eyeClashRule -and $_ -notlike 'For the boss*' } |
        ForEach-Object { if ($_ -eq $eyeAssist) { $imperfectAssist } else { $_.Replace($eyeName, $imperfectEyeName) } }) -join "`n"))
$buffText[[ValennaBattle.StrikeProfiles]::ImperfectEyeOverheatId] = @("$imperfectEyeName - Overheat",
    $buffText[885136][1].Replace($eyeName, $imperfectEyeName))
foreach ($entry in $buffText.GetEnumerator()) {
    Add-ValennaEnglish "Buff/$($entry.Key)" 'Name' $entry.Value[0] 'Des' $entry.Value[1]
}

function Format-ValennaEnglishRule([string]$Text) {
    $colors = @{
        'Eye of Precognition' = '8CD6EB'; 'Tremor - Scorch' = 'F35D50'; 'Tremor Burst' = 'FFA15E'
        'Imperfect Eye of Precognition' = '8CD6EB'; 'Imperfect Eye of Precognition - Overheat' = 'E77167'
        'Momentary Foresight' = '77D1DC'
        'Accelerating Future' = '77D1DC'; 'Game Target' = 'E76160'; 'Time to Hunt' = 'E76160'
        'Damage Up' = 'EABA6D'; 'Poise' = 'EBC556'; 'Acceleration Round' = '79CAD7'; 'Acceleration Rounds' = '79CAD7'
        'Burn' = 'F35D50'; 'Tremor' = 'FFA15E'; 'Drunk' = 'CBB1DD'; 'Coma' = 'D196C7'; 'Fear' = 'D196C7'
        'Stun' = 'D196C7'; 'Charm' = 'D196C7'
        'Blood Shield' = 'E76160'; 'Bind' = '8CD6EB'; 'The Reception Continues' = 'E76160'; 'Ampule' = '77D1DC'
        'Famiglia Purger' = 'EABA6D'
        'Duel Climax' = 'E76160'; 'Power Down' = 'EE827B'; 'Severed Tendon' = 'EE827B'; 'Offense Level Up' = 'EABA6D'
        'Evolving Manual' = 'EBC556'; "Hunter's Mark" = 'E76160'
        'Support Defense' = '8CD6EB'; 'Protection' = '8CD6EB'; 'Haste' = '8CD6EB'
        'armor' = 'AAC4D2'; 'Disposal' = 'EE827B'; 'Sezionatura di Coniglio' = 'FFA15E'; 'Mang' = 'F9CA75'
        'Precognition' = '8CD6EB'
    }
    $triggers = @{
        'Next Turn Start' = '55D8EF'; 'When Valencina Enters' = '55D8EF'; 'After Clash' = 'A8E96D'
        'At Each Subsequent Turn Start' = '55D8EF'; 'When Lucio Falls' = 'EE827B'
        'On Use' = '55D8EF'; 'While Equipped' = '55D8EF'; 'On Hit' = 'A8E96D'; 'On Critical Hit' = 'B3F26E'
        'On Hit After Spending Ammo' = 'A8E96D'
        'Counter after Dodge' = 'A8E96D'; 'On Gain' = '55D8EF'
        'On Dodge' = 'A8E96D'; 'After Attack' = 'A8E96D'; 'On Kill' = 'A8E96D'; 'On Killing the Game Target' = 'A8E96D'
        'Battle Start' = '55D8EF'; 'On Entering a Scenario' = '55D8EF'; 'While Awakened' = '55D8EF'
        'Turn Start' = '55D8EF'; 'Turn End' = '55D8EF'; 'Battle End' = '55D8EF'
        'On Spending' = '55D8EF'; 'Drink' = '55D8EF'
        'Assisted Dodge' = '55D8EF'; 'On Check' = '55D8EF'; 'On Successful Check' = 'A8E96D'
        'On Critical' = 'B3F26E'; 'On Attack' = '55D8EF'; 'On Burst' = 'FFA15E'; 'When Hit' = 'EE827B'; 'At 0 HP' = 'EE827B'
        'While Overheated' = 'E77167'; 'Disposal Only' = 'EE827B'
        'On Clash' = '55D8EF'; 'Before Use' = '55D8EF'; 'On Clash Win' = 'A8E96D'; 'On Clash Loss' = 'EE827B'
    }
    $keywords = (($colors.Keys + @('Eye of Precognition - Overheat')) | Sort-Object Length -Descending |
        ForEach-Object { [regex]::Escape($_) }) -join '|'
    [regex]::Replace($Text, "(?im)^\[(?<trigger>[^\]\r\n]+)\]|^(?<stage>【[IV]+】)|\b(?<word>$keywords)\b", {
        param($match)
        $trigger = $match.Groups['trigger'].Value
        if ($trigger) {
            if (!$triggers.ContainsKey($trigger)) { throw "缺少触发标签色 $trigger" }
            return "<color=#$($triggers[$trigger])>$($match.Value)</color>"
        }
        if ($match.Groups['stage'].Success) { return "<b><color=#EBCB91>$($match.Value)</color></b>" }
        if ($match.Value -eq 'Eye of Precognition - Overheat') {
            return '<color=#8CD6EB>Eye of Precognition</color><color=#E77167> - Overheat</color>'
        }
        return "<color=#$($colors[$match.Value])>$($match.Value)</color>"
    })
}

function Add-ValennaTableLocalization([System.Collections.IDictionary]$Tables) {
    $lexicon = [ordered]@{
        'valenna.damageUp.total' = [ordered]@{ zh = '当前普通伤害加成：+{0}%。'; en = 'Current normal damage bonus: +{0}%.' }
        'valenna.buff.nextRound' = [ordered]@{ zh = '下回合开始时生效。'; en = 'Activates at the start of the next round.' }
        'valenna.profession' = [ordered]@{ zh = '蜘蛛巢 拇指父辈'; en = 'House of Spiders · The Thumb Nursefather' }
        'valenna.lucio.profession' = [ordered]@{ zh = '蜘蛛巢 拇指子辈'; en = 'House of Spiders · The Thumb Apprentice' }
        'valenna.fixedHeart' = [ordered]@{ zh = '瓦伦希娜已固定装备专属「心」。'; en = 'Valencina has her exclusive Shin permanently equipped.' }
    }
    $module = $Tables['Assets/Resources/Config/GameModules/VALENNABOSS/ModuleForm.txt'].Module.value.IntroduceConfig
    $room = $Tables['Assets/Resources/Config/GameModules/VALENNABOSS/Room/VALENNAARENA.txt'].Room.value
    foreach ($entry in @(
        @{ Text = $module.Localization_Name; English = 'Thumb Hall · Valencina' }
        @{ Text = $module.Localization_Des; English = 'Enter the Thumb Hall and choose the full reception, starting with Lucio, or face Valencina directly.' }
        @{ Text = $room.Localization_RoomName; English = 'Thumb Hall' }
        @{ Text = $room.ResTrigger.DefaultNormalDesc; English = 'The Thumb Hall is ready for the Reception.' }
    )) {
        $lexicon[$entry.Text.TarKey] = [ordered]@{ zh = $entry.Text.InputText; en = $entry.English }
    }
    foreach ($tablePath in ($ValennaEnglish.Keys | Sort-Object)) {
        $fullPath = "Assets/Resources/Config/Game/$tablePath.txt"
        if (!$Tables.Contains($fullPath)) {
            if ($tablePath -in 'BattleSkill/885122', 'BattleSkill/885123', 'BattleSkill/885130') { continue }
            throw "找不到要翻译的表 $tablePath"
        }
        $row = $Tables[$fullPath].Data.value
        $fieldTranslations = $ValennaEnglish[$tablePath]
        foreach ($fieldPath in ($fieldTranslations.Keys | Sort-Object)) {
            $segments = $fieldPath.Split('.')
            $parent = $row
            foreach ($segment in ($segments | Select-Object -SkipLast 1)) {
                if ($parent -is [System.Collections.IDictionary]) { $parent = $parent[$segment] }
                elseif ($parent -is [array]) { $parent = $parent[[int]$segment] }
                else { throw "找不到要翻译的字段 $tablePath/$fieldPath" }
            }
            $fieldName = $segments[-1]
            $source = $parent[$fieldName]
            $key = 'valenna.' + $tablePath.Replace('/', '.') + '.' + $fieldPath
            $english = $fieldTranslations[$fieldPath]
            if ($source -is [array]) {
                if ($english -isnot [array] -or $source.Count -ne $english.Count) {
                    throw "双语词条数量不一致 $key"
                }
                for ($i = 0; $i -lt $source.Count; $i++) {
                    $lexicon["$key.$i"] = [ordered]@{ zh = $source[$i]; en = $english[$i] }
                }
                continue
            }
            if ($source -is [System.Collections.IDictionary] -and $source.Contains('InputText')) {
                # 神话物品与装备可能引用同一个 TextData。先复制，避免改掉另一个表的词条键。
                $field = [ordered]@{}
                foreach ($pair in $source.GetEnumerator()) { $field[$pair.Key] = $pair.Value }
                $field.TarKey = $key
                $parent[$fieldName] = $field
                $source = $field.InputText
                if ($fieldName -in 'Description', 'EffectDesc', 'Des', 'ItemEffectDes', 'OverrideDesc', 'Localization_Effct' -or
                    ($tablePath.StartsWith('Trait/') -and $fieldName -eq 'Localization_Des')) {
                    $english = Format-ValennaEnglishRule $english
                }
            }
            $lexicon[$key] = [ordered]@{ zh = $source; en = $english }
        }
    }
    foreach ($entry in $lexicon.GetEnumerator()) {
        foreach ($language in 'zh', 'en') {
            if ($entry.Value[$language] -isnot [string] -or [string]::IsNullOrWhiteSpace($entry.Value[$language])) {
                throw "本地化词条为空 $($entry.Key) ($language)"
            }
        }
    }
    $existingPath = Join-Path (Split-Path -Parent $PSScriptRoot) 'resource/localization.json'
    if (Test-Path -LiteralPath $existingPath -PathType Leaf) {
        $existing = Get-Content -LiteralPath $existingPath -Raw -Encoding UTF8 | ConvertFrom-Json -AsHashtable
        foreach ($entry in $existing.GetEnumerator()) {
            if ($entry.Key.StartsWith('valenna.lucio.') -and !$lexicon.Contains($entry.Key)) {
                $lexicon[$entry.Key] = $entry.Value
            }
        }
    }
    return $lexicon
}
