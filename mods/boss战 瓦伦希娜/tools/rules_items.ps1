# 同一条规则同时供物品说明、装备栏及消耗品使用页使用。神话投影另外写窄栏摘要。
$gunblade = @'
装备时~闪避+5，运动+5。~Dodge +5, Athletics +5.
战斗开始时~将{加速弹}补至10发。~Refill {加速弹}s to 10.
消耗加速弹并命中时~若射击检定成功，施加1层{燃烧}和1层{震颤}。~On a successful Shooting check, inflict 1 {燃烧} and 1 {震颤}.
引爆时~下回合获得1层{攻击强化}（每行动轮至多积累3层）。~Gain 1 {攻击强化} next turn (up to 3 stacks per action round).
回合结束时~移除全部{攻击强化}。~Remove all {攻击强化}.
'@
$blade = @'
装备时~斗殴+5，力量+5。~Brawl +5, Strength +5.
攻击前~目标的{燃烧}与{震颤}每合计1层，造成的伤害+5%（至多+100%）。若目标有{护甲}，每层改为+10%（至多+200%）。~Deal +5% damage per combined stack of {燃烧} and {震颤} on the target (up to +100%). Against targets with {护甲}, gain +10% per stack instead (up to +200%).
'@
$offHand = '副手使用时免除副手惩罚骰。~Ignore the off-hand penalty die when wielded in the off hand.'
$equipment = @{
    111 = $gunblade
    211 = @"
$offHand
$gunblade
命中时~若射击检定成功且有弹，消耗1发{加速弹}，追加1d6点射击伤害并{引爆震颤}1次。~On a successful Shooting check with ammo remaining, spend 1 {加速弹} to deal 1d6 additional shooting damage and trigger {震颤引爆} once.
"@
    113 = $blade
    213 = @"
$offHand
$blade
命中时~施加2层{震颤}。~Inflict 2 {震颤}.
反击时~若本次反击源于成功闪避，将目标的{震颤}转为{震颤·灼热}，再{引爆震颤}1次。~When countering after a successful dodge, convert the target’s {震颤} to {震颤·灼热}, then trigger {震颤引爆} once.
"@
    114 = '装备时~每个探索回合恢复1点理智值。~Restore 1 Sanity per exploration turn.'
    115 = '装备时~造成的伤害-90%。~Deal 90% less damage.'
    116 = '装备时~交涉+5，{护甲}+1，生命值上限+4。~Persuasion +5, {护甲} +1, maximum HP +4.'
    216 = '装备时~交涉+5，{护甲}+1，生命值上限+4，体质+10。~Persuasion +5, {护甲} +1, maximum HP +4, Constitution +10.'
    310 = @'
装备时~斗殴+5，{护甲}+1。~Brawl +5, {护甲} +1.
命中时~施加1层{震颤}（每回合至多2次）。~Inflict 1 {震颤} (up to twice per turn).
引爆时~下回合获得2层{攻击等级提升}（每回合至多3次）。~Gain 2 {攻击等级提升} next turn (up to 3 times per turn).
'@
    311 = @'
装备时~力量+5。~Strength +5.
攻击前~目标每有1层{震颤}，对其造成的伤害+2%（至多+20%）。~Deal +2% damage per stack of {震颤} on the target (up to +20%).
引爆时~下回合获得2层{攻击等级提升}（每回合至多3次）。~Gain 2 {攻击等级提升} next turn (up to 3 times per turn).
'@
    312 = '装备时~生命值上限+4，交涉+5。~Maximum HP +4, Persuasion +5.'
    313 = '装备时~{护甲}+1，交涉+5。~{护甲} +1, Persuasion +5.'
    314 = '装备时~造成的伤害-90%。~Deal 90% less damage.'
    315 = @'
装备时~每2点斗殴使受到的所有伤害-1%（至多-50%）。减伤先于{护甲}生效，也适用于法术和持续伤害。~Every 2 Brawl reduce all incoming damage by 1% (up to 50%). Applies before {护甲}, including against spells and damage over time.
对抗时~获得1颗奖励骰。~Gain 1 bonus die.
对抗胜利~恢复1点理智值。~Restore 1 Sanity.
'@
    316 = '装备时~伙伴瓦伦希娜或卢西奥可使用全部攻击技能。卸下后恢复抽取攻击技能。~Companion Valencina or Lucio can use their full set of attacks. Unequip to draw attacks again.'
    410 = @'
单手武器，占用2个武器槽。伤害1d8。~One-handed weapon. Occupies both weapon slots. Deals 1d8 damage.
装备时~斗殴+10。~Brawl +10.
攻击前~目标闪避成功区间-10。目标的{燃烧}与{流血}每合计1层，闪避成功区间额外-2（至多额外-10）。~Reduce the target’s Dodge success range by 10, plus 2 per combined stack of {燃烧} and {流血} (up to 10 more).
命中时~施加1层{高温装置}。每回合首次命中时，额外施加1层并触发目标的{燃烧}1次。~Inflict 1 {高温装置}. On the first hit each turn, inflict 1 more and trigger the target’s {燃烧} once.
'@
}
$equipment[214] = $equipment[114]
$equipment[215] = $equipment[115]
$carry = '同一次攻击中，闪避成功后保留辅助闪避的奖励骰，失败后可在下一段重新发动。~Keep the bonus dice for subsequent hits of the same attack after a successful dodge. After failure, assisted dodge can activate again on the next hit.'
$eyeHeal = '闪避成功时~恢复1点理智值。~Restore 1 Sanity.'
$overheat = '过热时闪避检定获得1颗惩罚骰。每回合开始时积累10层充能，达到30层时恢复。~While overheated, gain 1 penalty die on Dodge checks. Regain 10 charge at turn start and recover at 30.'
$equipment[112] = @"
$eyeBase
充能耗尽时转为{预知眼·过热}。~At 0 charge, change to {预知眼·过热}.
$overheat
回合开始时~若{预知眼}未过热，以「预知」替换闪避，战斗与探索中均恢复10层充能。~If {预知眼} is not overheated, replace Dodge with Precognition and recover 10 charge in both battle and exploration.
检定时~使用「预知」闪避时，每层充能使成功区间额外+1。~When dodging with Precognition, each charge adds another +1 to the success range.
$eyeCheck
$eyeHit
$eyeDodge
$carry
$eyeHeal
"@
$equipment[157] = @"
$eyeBase
充能耗尽时转为{不完善的预知眼·过热}。~At 0 charge, change to {不完善的预知眼·过热}.
$overheat
装备时~保留普通闪避。~Keep normal Dodge.
$eyeRound
对抗时~若{不完善的预知眼}未过热，获得1层{瞬间的预知}。~If {不完善的预知眼} is not overheated, gain 1 {瞬间的预知}.
对抗失败~移除全部{瞬间的预知}。~Remove all {瞬间的预知}.
$eyeHit
$weakDodge
$carry
$eyeHeal
命中时~{引爆震颤}1次（每回合至多1次）。~Trigger {震颤引爆} once (once per turn).
"@
$rules['Use/885114'] = @'
满装3支，战斗中可用。~Holds 3 cigars. Usable in battle.
使用时~消耗1点充能，恢复4点理智值。~Spend 1 charge to restore 4 Sanity.
'@
$rules['Use/885115'] = @'
携带1瓶，战斗中可用。~Holds 1 bottle. Usable in battle.
使用时~恢复全部生命值和1d4点理智值，陷入{醉酒}，持续8回合（战斗与探索均计入）。~Restore all HP and 1d4 Sanity. Become {醉酒} for 8 turns, counting both battle and exploration.
醉酒期间，行动检定获得1颗惩罚骰。~While drunk, gain 1 penalty die on action checks.
'@
$rules['Use/885214'] = $rules['Use/885114']
$rules['Use/885215'] = $rules['Use/885115']
$rules['Use/885314'] = '使用时~消耗1点充能，恢复全部生命值（战斗中可用）。~Spend 1 charge to restore all HP (usable in battle).'
$dice = @{111='1d6'; 211='1d6'; 113='2d4'; 213='2d4'; 310='1d8'; 311='1d8'}
foreach ($code in $equipment.Keys) {
    $id = 885000 + $code
    $prefix = if ($code -ge 211 -and $code -le 216) { "<color=#55D8EF>[家族肃清者套装]</color>~<color=#55D8EF>[Famiglia Purger Set]</color>`n" } else { '' }
    $attack = if ($dice[$code]) { "武器伤害$($dice[$code])。~Weapon damage $($dice[$code]).`n" } else { '' }
    $body = $equipment[$code]
    $rules["Equip/$id"] = "$prefix$attack$body"
    $rules["Item/$id"] = "$prefix$body"
    if ($rules["Use/$id"]) { $rules["Item/$id"] += "`n" + $rules["Use/$id"] }
}
$rules['MythicalItem/885112'] = @'
每层充能使检定成功区间+1。~+1 success range per charge.
未过热时，以预知替换闪避。~Precognition while cool.
对抗时获得1颗奖励骰。~1 bonus die in clashes.
闪避成功时恢复1点理智值。~Restore 1 Sanity on dodge.
'@
$rules['MythicalItem/885157'] = @'
每层充能使检定成功区间+1。~+1 success range per charge.
未过热时对抗可获得瞬间的预知。~Gain Momentary Foresight in clashes while cool.
闪避成功时恢复1点理智值。~Restore 1 Sanity on dodge.
命中时引爆震颤（每回合至多1次）。~Burst Tremor on hit once per turn.
'@
$rules['MythicalItem/885315'] = @'
每2点斗殴减伤1%（至多50%）。~1% less damage per 2 Brawl (up to 50%).
对抗时获得1颗奖励骰。~1 bonus die in clashes.
对抗胜利时恢复1点理智值。~Restore 1 Sanity on a clash win.
'@
