# 时机与双语放在同一行。段数由实际伤害段生成，消耗和命中分开处理。
function Set-AttackText([int]$Id, [string]$Check, [string]$English, [string]$Whole, [string[]]$Hits,
                        [int]$Capacity = 0) {
    $n = $Hits.Count
    $zh = "$Check｜${n}段"
    $en = "$English | $n hits"
    if ($Capacity) { $zh += "｜攻击容量$Capacity"; $en += " | Attack Weight $Capacity" }
    $lines = @("$zh~$en", $Whole)
    $roman = 'I','II','III','IV','V'
    for ($i=0; $i -lt $n; $i++) {
        $die,$body = $Hits[$i] -split '\r?\n',2
        if (!$die.Contains('~')) { $die = "$die~$die" }
        $stage = "[[stage:$($roman[$i])]] "
        $lines += $stage + $die.Replace('~',"~$stage")
        $lines += $body
    }
    $rules["BattleSkill/$Id"] = $lines -join "`n"
}

$burn = '命中时~施加1层{燃烧}。~Inflict 1 {燃烧}.'
$tremor = '命中时~施加1层{震颤}。~Inflict 1 {震颤}.'
$two = '命中时~施加2层{震颤}。~Inflict 2 {震颤}.'
$convert = '命中时~将目标的{震颤}转为{震颤·灼热}。~Convert the target''s {震颤} to {震颤·灼热}.'
$burst = '命中时~{引爆震颤}1次。~Trigger {震颤引爆} once.'
$double = '命中时~{引爆震颤}2次。~Trigger {震颤引爆} twice.'
$critical = '暴击命中时~额外{引爆震颤}2次。~Trigger {震颤引爆} 2 more times.'
$round = '有弹时消耗1发{加速弹}。~Spend 1 {加速弹} if available.'
$fire = '消耗加速弹并命中时~施加1层{燃烧}。~Inflict 1 {燃烧}.'
# StrikeResolution.ResolveHit 每段重读当前层数，和卢西奥在使用时确定的 $flat 分开。
$poise = '攻击前~自身{呼吸法}达到6层时，每段伤害骰点数+1。~With 6 or more {呼吸法}, add 1 to the damage roll of each hit.'
$build = '攻击前~目标当前的{燃烧}与{震颤}每合计6层，每段伤害骰点数+1（至多+2）。~Add 1 to the damage roll of each hit per 6 combined stacks of {燃烧} and {震颤} currently on the target (up to +2).'
$gain = '使用时~理智值不低于2点且未陷入精神衰弱或精神枯竭时，消耗2点理智值，获得1层{末段望}。~If you have at least 2 Sanity and are neither Weakened nor Exhausted, spend 2 Sanity to gain 1 {末段望}.'
$spend = '消耗1层{末段望}时，本段伤害骰点数+2。~Spend 1 {末段望} if available to add 2 to the damage roll for this hit.'
$lose = '对抗失败~仍会命中该目标，造成的伤害-90%，对其至多触发1次{震颤引爆}。~Still hit that target for -90% attack damage and trigger {震颤引爆} at most once against them.'
$flat = '使用时~目标的{燃烧}与{震颤}每合计6层，每段伤害骰点数+1（至多+2）。~Add 1 to the damage roll of each hit per 6 combined {燃烧} and {震颤} on the target (up to +2).'

Set-AttackText 885121 斗殴检定 'Brawl check' $poise @(
    "1d4`n$burn"
    "1d4`n命中时~立即触发目标的{燃烧}1次，每层造成1d3点火焰伤害。~Trigger the target’s {燃烧} once, dealing 1d3 fire damage per stack.`n暴击命中时~施加1层{震颤}。~Inflict 1 {震颤}."
)
$shot = "$round`n$tremor`n$fire"
Set-AttackText 885124 斗殴＋射击联合检定 'Brawl + Shooting check' $poise @("1d3`n$shot", "1d4`n$shot")
Set-AttackText 885125 斗殴检定 'Brawl check' $poise @("1d3`n$two", "1d4`n$convert`n$burst")
$power = "$poise`n$build"
Set-AttackText 885126 斗殴＋敏捷联合检定 'Brawl + Agility check' @"
使用时~获得4层{呼吸法}。~Gain 4 {呼吸法}.
$gain
$lose
$power
"@ @("1d6`n$burn`n$tremor", "1d6`n$two", "1d6`n$spend`n$convert`n$double")
$gun = "1d4`n$round`n$tremor`n$fire"
Set-AttackText 885127 斗殴＋射击联合检定 'Brawl + Shooting check' @"
使用时~获得2层{呼吸法}。~Gain 2 {呼吸法}.
$poise
攻击前~目标当前的{燃烧}与{震颤}合计达到6层时，每段伤害骰点数+1。~If the target currently has 6 or more combined {燃烧} and {震颤}, add 1 to each hit’s damage roll.
"@ @($gun, $gun, "1d6`n$burst")
$elephant = "1d4`n$round`n$burn`n$two`n$fire"
Set-AttackText 885128 斗殴＋敏捷联合检定 'Brawl + Agility check' @"
使用时~获得3层{呼吸法}。~Gain 3 {呼吸法}.
$lose
$power
"@ @($elephant, $elephant, "1d6`n$round`n$fire`n$convert", "1d6`n$double`n$critical")
$execution = '1＋预知眼伤害骰~1 + Eye of Precognition die'
$hit = "$execution`n$burn`n$tremor"
Set-AttackText 885129 斗殴检定 'Brawl check' @"
自动锁定{狩猎目标}，检定结果不低于成功。~Automatically target the {狩猎目标}. The check always succeeds or better.
必中，无法取消、对抗、闪避或代挡。~Cannot miss or be canceled, clashed with, dodged or intercepted.
{预知眼}达到10、20、30层时，每段额外掷1颗伤害骰，骰面分别为1d2、1d4、1d6。~At 10, 20 or 30 stacks of {预知眼}, roll 1 additional damage die per hit (1d2, 1d4 or 1d6 respectively).
使用时~目标的{燃烧}与{震颤}每合计1层，本技能造成的伤害+10%（至多+100%）。若目标有{护甲}，此加成翻倍。~Deal +10% damage per combined stack of {燃烧} and {震颤} on the target (up to +100%). Double this bonus if the target has {护甲}.
使用时~获得3层{呼吸法}。~Gain 3 {呼吸法}.
$gain
$power
攻击前~若目标当前生命值不高于上限的50%，该段基础伤害翻倍。~Double the base damage of each hit if the target is at or below 50% of maximum HP when it lands.
攻击后~将{加速弹}补至10发，移除目标的狩猎标记。~Refill {加速弹}s to 10 and remove the hunting mark.
击杀时~下回合标记另一名敌人。~Mark another enemy next turn.
"@ @($hit, $hit, $hit, "$hit`n$convert", @"
$execution
消耗至多5发{加速弹}。~Spend up to 5 {加速弹}s.
$spend
$burn
$tremor
命中时~{引爆震颤}3次。~Trigger {震颤引爆} 3 times.
$critical
"@)
# 旧存档保留的三项技能，仍与当前可用的预知分开。
$rules['BattleSkill/885122'] = @'
近身斩击｜2段~Close-range slash | 2 hits
[[stage:I]]　挑斩。~[[stage:I]]　Rising slash.
[[stage:II]]　回斩。~[[stage:II]]　Backswing.
'@
$rules['BattleSkill/885123'] = @'
交叉双斩与枪刃追击｜3段~Cross slash and gunblade finisher | 3 hits
[[stage:I]]　斜斩。~[[stage:I]]　Diagonal slash.
[[stage:II]]　交叉斩击。~[[stage:II]]　Cross slash.
[[stage:III]]　枪刃追击。~[[stage:III]]　Gunblade follow-up.
'@
$rules['BattleSkill/885130'] = '闪避成功时~若闪避了本次攻击的所有段，以「解兔」反击。~After dodging all hits of an attack, counter with Sezionatura di Coniglio.'
$rules['BattleSkill/885151'] = '使用时~补满{加速弹}，切换战斗背景和音乐。~Refill {加速弹}s and change the battle background and music.'
$rules['BattleSkill/885152'] = @'
闪避检定~Dodge check
可闪避投掷物、法术和自身攻击被闪避后受到的回击。这些特殊闪避不触发反击。~Can dodge thrown items, spells and counters triggered when an enemy dodges your attack. These special dodges do not trigger a counter.
检定时~每层{预知眼}使本次闪避成功区间额外+1。~Each stack of {预知眼} further increases the Dodge success range by 1.
使用时~补满{加速弹}（每行动轮至多1次）。~Refill {加速弹}s (once per action round).
闪避成功时~获得1层{呼吸法}（每行动轮至多2次）。~Gain 1 {呼吸法} (up to twice per action round).
闪避成功时~恢复1点理智值（每场战斗至多2次）。~Restore 1 Sanity (up to twice per battle).
闪避成功时~若闪避了普通攻击的所有段，以「解兔」反击。~After dodging all hits of a normal attack, counter with Sezionatura di Coniglio.
'@

# 卢西奥的纵斩、猎人及解鹿使用出招时各目标的层数。
Set-AttackText 885301 斗殴检定 'Brawl check' '对抗时~目标的{震颤}达到3层时，成功区间+5。~If the target has 3 or more {震颤}, gain +5 to the success range.' @(
    "1d2`n$tremor", "1d2`n$tremor"
)
Set-AttackText 885302 斗殴检定 'Brawl check' $flat @("1d2`n$two", "1d3`n$burn", "1d4`n$burst")
Set-AttackText 885303 斗殴检定 'Brawl check' @"
检定时~目标的{决斗高潮}达到2层时，成功区间+5。~If the target has 2 or more {决斗高潮}, gain +5 to the success range.
$flat
"@ @("1d3`n$two", "1d3`n$two`n$convert", @'
1d4
命中时~下回合获得2层{迅捷}。~Gain 2 {迅捷} next turn.
命中时~{引爆震颤}1次。若自身拥有{逐渐完备的教材}，额外引爆1次。~Trigger {震颤引爆} once, plus once more if you have {逐渐完备的教材}.
'@)
$deer = @'
1d3
命中时~施加2层{震颤}。若使用时目标的{决斗高潮}达到2层，额外施加1层。~Inflict 2 {震颤}, plus 1 more if the target had 2 or more {决斗高潮} on use.
命中时~施加2层{燃烧}。若使用时目标的{决斗高潮}达到3层，额外施加1层。~Inflict 2 {燃烧}, plus 1 more if the target had 3 or more {决斗高潮} on use.
'@
Set-AttackText 885304 斗殴检定 'Brawl check' @"
使用前~若有敌人的{决斗高潮}达到5层，以其为主目标，改为范围攻击。~If an enemy has 5 {决斗高潮}, make them the primary target and attack all enemies.
检定时~目标每有2层{决斗高潮}，成功区间+5。~Gain +5 to the success range per 2 {决斗高潮} on the target.
使用时~自身每有1层{逐渐完备的教材}，本技能造成的伤害+20%。~Deal +20% damage per stack of {逐渐完备的教材} on self.
$lose
攻击后~若为范围攻击，移除主目标的全部{决斗高潮}，下回合获得6层{攻击等级提升}和2层{迅捷}。~After an area attack, remove all {决斗高潮} from the primary target and gain 6 {攻击等级提升} and 2 {迅捷} next turn.
攻击后~获得1层{逐渐完备的教材}。~Gain 1 {逐渐完备的教材}.
击杀时~每击杀1名敌人，获得1层{逐渐完备的教材}。~Gain 1 {逐渐完备的教材} per enemy killed.
"@ @($deer, $deer, "1d4`n$convert`n$double", "1d4`n$double")
Set-AttackText 885305 斗殴反击 'Brawl counter' @'
装备时~本轮行动开始前获得2层{援护防御}，援护时使用「我将守护」。~Before actions begin this round, gain 2 {援护防御}. Intercept with I Will Protect.
对抗时~消耗1个未使用的本技能行动槽，以斗殴代替闪避。~Spend 1 unused slot of this skill to clash with Brawl instead of Dodge.
对抗胜利~避开本次攻击，随后以本技能反击。~Evade the attack, then counter with this skill.
对抗失败~获得2层{守护}，敌方攻击后以本技能反击，反击伤害-50%。~Gain 2 {守护}. Counter with this skill after the attack for -50% damage.
反击时~以斗殴对抗目标的闪避。~Clash with Brawl against the target’s Dodge.
'@ @('1d2', "1d2`n$tremor")
$rules['BattleSkill/885306'] = @'
{援护防御}专用｜斗殴对抗~{援护防御} only | Brawl clash
使用时~获得3层{守护}，在敌人出手前与其进行1次斗殴对抗。~Gain 3 {守护} and clash with the attacker using Brawl before they strike.
对抗胜利~使本次攻击落空。~The attack misses.
对抗胜利~恢复1点理智值（每场战斗至多2次）。~Restore 1 Sanity (up to twice per battle).
对抗失败~代替友方承受本次攻击。~Take the attack in place of your ally.
[[stage:I]] 1d4（防御骰）~[[stage:I]] 1d4 (defense die)
对抗失败~掷1次防御骰，本次攻击每段的伤害骰点数均减少该点数。~Roll the defense die once. Reduce each hit’s damage roll by that amount.
'@

# 向导技能的威力按每个目标单独确定。望只在本招内生效。
foreach ($id in 885401..885405) {
    $weight = [Math]::Max(1,$id-885401)
    $limit = [Math]::Max(2,$weight)
    $mang = [Math]::Max(0,$weight-2)
    $whole = @()
    if ($mang) {
        $whole += "使用前~未陷入精神衰弱或精神枯竭时，消耗${mang}点理智值，获得${mang}层{望}。~If neither Weakened nor Exhausted, spend $mang Sanity to gain $mang {望}."
        $whole += "本技能获得${mang}层{望}时，每段伤害骰点数+$mang，造成的伤害+$($mang*15)%，对抗成功区间+$($mang*5)。~With $mang {望} from this skill, gain +$mang to each hit’s damage roll, +$($mang*15)% damage and +$($mang*5) to the clash success range."
    }
    $whole += "对抗时~目标的{燃烧}与{流血}每合计1层，成功区间+10（至多+$($limit*10)）。~Gain +10 to the clash success range per combined stack of {燃烧} and {流血} on the target (up to +$($limit*10))."
    $whole += "使用时~目标的{燃烧}与{流血}每合计1层，每段伤害骰点数+1（至多+$limit）。~Add 1 to each hit’s damage roll per combined stack of {燃烧} and {流血} on the target (up to +$limit)."
    if ($mang) { $whole += '攻击后~移除本技能获得的{望}。~Remove the {望} gained from this skill.' }
    $second = if ($id -in 885403,885404) { '命中时~施加1层{易损}。~Inflict 1 {易损}.' } else { $burn }
    if ($id -eq 885404) { $second += "`n命中时~下回合获得3层{攻击等级提升}。~Gain 3 {攻击等级提升} next turn." }
    if ($id -eq 885405) { $second += "`n命中时~下回合对目标施加3层{防御等级降低}。~Inflict 3 {防御等级降低} on the target next turn." }
    $heat = "1d6`n命中时~目标每有1层{燃烧}，追加1点火焰伤害，随后使其{燃烧}减少1层。~Deal 1 extra fire damage per stack of {燃烧} on the target, then reduce their {燃烧} by 1."
    $hits = @("1d6`n$burn", "1d6`n$second", $heat)
    if ($id -eq 885405) { $hits += $heat }
    Set-AttackText $id 斗殴检定 'Brawl check' ($whole -join "`n") $hits $(if ($weight -gt 1) { $weight } else { 0 })
}
