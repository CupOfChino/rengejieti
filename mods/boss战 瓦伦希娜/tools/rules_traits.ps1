# 特质只写玩家可见的效果。风味原文随后由 flavor.ps1 追加。
$rules['Trait/885141'] = @'
隐匿-10。~Stealth -10.
使用7种巴勒莫剑术。~Use the seven techniques of Palermo swordsmanship.
战斗开始时~若拥有「狩猎时刻」，自动指定{狩猎目标}。~With Time to Hunt, automatically mark a {狩猎目标}.
'@
$rules['Trait/885142'] = @'
进入剧本或战斗时，自动装备专属神话物品{预知眼}。~Automatically equip the exclusive mythical item {预知眼} upon entering a scenario or battle.
未过热时，以「预知」替换闪避。~While the eye is not overheated, Precognition replaces Dodge.
检定时~使用「预知」闪避时，每层{预知眼}使成功区间额外+1。~When dodging with Precognition, each stack of {预知眼} adds another +1 to the success range.
闪避成功时~若闪避了普通攻击的所有段，以「解兔」反击。~After dodging all hits of a normal attack, counter with Sezionatura di Coniglio.
'@
$rules['Trait/885143'] = @'
免疫{狩猎目标}。「处置」只能攻击标记的猎物。~Immune to {狩猎目标}. Disposal can only strike marked prey.
战斗开始时~随机标记1名敌人为{狩猎目标}。~Mark a random enemy as the {狩猎目标}.
攻击后~「处置」移除猎物的标记。若击杀猎物，下回合标记另一名敌人。~Disposal removes the mark. If it kills the prey, mark another enemy next turn.
击杀时~击杀猎物后，其余人类敌人进行意志检定，失败者陷入{恐惧}。~When you kill the prey, all other human enemies make a Willpower check or suffer {恐惧}.
回合结束时~每过3个行动轮，若场上没有猎物，下回合重新标记。~Every 3 action rounds, if no prey remains marked, mark a new target next turn.
'@
$rules['Trait/885144'] = @'
进入剧本时~获得1000资金。作为伙伴时，额外获得1枚骰子。~Gain 1,000 Funds and, as a companion, 1 Die.
进入剧本和通关时，将上等雪茄补至3支、高浓度伏特加补至1瓶，并补满{加速弹}。~On entering or completing a scenario, restock to 3 Fine Cigars and 1 High-Proof Vodka and refill {加速弹}s.
战斗开始时~将{加速弹}补至10发。~Refill {加速弹}s to 10.
'@
$rules['Trait/885145'] = '意志+10，理智值上限+15。~Willpower +10, maximum Sanity +15.'
$rules['Trait/885146'] = '斗殴-5，远程攻击-5，力量-5，体质-10，能工巧匠-10。~Brawl -5, Ranged Attack -5, Strength -5, Constitution -10, Craft -10.'
$rules['Trait/885147'] = '侦察+5，感知+5。~Observation +5, Perception +5.'
$speed = '攻击前~自身速度每比目标高10点，对其造成的攻击伤害+2.5%（至多+25%）。~For every 10 Speed above the target''s, deal +2.5% attack damage (up to +25%).'
$rules['Trait/885155'] = @"
速度+50。~Speed +50.
苏醒期间，战斗技能施加{震颤}或使自身获得{呼吸法}时，对应层数额外+1。~While awakened, combat skills inflict 1 more {震颤} or grant 1 more {呼吸法} whenever they apply that effect.
$($speed.Replace('攻击前~','攻击前~苏醒期间，').Replace('~For every','~While awakened, for every'))
"@
$rules['Trait/885156'] = @'
{预知眼}未过热时，可积累{加速的未来}（至多5层）。~While {预知眼} is not overheated, build up {加速的未来} (up to 5 stacks).
对抗时~获得1层{加速的未来}。~Gain 1 {加速的未来}.
对抗失败~移除全部{加速的未来}。~Remove all {加速的未来}.
闪避成功时~若本次闪避未参与对抗，获得1层{加速的未来}。~If this dodge was outside a clash, gain 1 {加速的未来}.
'@
$immunity = '攻击无法被取消。免疫{昏迷}、{魅惑}、{恐惧}和骨折。~Attacks cannot be canceled. Immune to {昏迷}, {魅惑}, {恐惧} and Fracture.'
$resist = '受到的负面状态伤害-80%，受到的法术伤害-50%。~Take 80% less damage from negative statuses and 50% less damage from spells.'
$dodge = '闪避检定获得1颗奖励骰。~Gain 1 bonus die on Dodge checks.'
$refresh = '回合开始时~若{预知眼}未过热，恢复10层充能。~If {预知眼} is not overheated, recover 10 charge.'
$assist = '检定时~在场敌人为1名、2名、3名及以上时，辅助闪避分别消耗5层、3层、1层充能。~Assisted Dodge costs 5, 3 or 1 charge against 1, 2 or at least 3 enemies respectively.'
$steadfast = '同一回合内累计损失的生命值达到20点时，获得{坚守}（每回合1次）。~Gain {坚守} after losing a total of 20 HP in a turn (once per turn).'
$rules['Trait/885202'] = @"
生命值上限为320点，意志和意志上限各+100。~Maximum HP is 320. Willpower and its maximum both increase by 100.
$immunity
$dodge
$resist
$steadfast
登场时，自身行动槽+2，敌方行动槽最少的角色本场战斗行动槽+1。若我方行动槽较少，自身再获得1个行动槽（维吉里乌斯助战时至多2个）。~On entry, gain 2 action slots. The enemy with the fewest slots gains 1 for this battle. If your side has fewer slots, gain 1 extra slot (up to 2 if Vergilius joins the fight).
卢西奥阵亡后，按双方行动槽总数之差调整自身的额外行动槽。~When Lucio dies, your extra action slots adjust to the difference in total slots between the two sides.
$refresh
受到攻击时~敌方队员为1名、2名、3名及以上时，{预知眼}分别失去3层、2层、1层充能（不含向导与召唤物）。~{预知眼} loses 3, 2 or 1 charge against 1, 2 or at least 3 opponents respectively (excluding the Guide and summons).
$($assist.Replace('层充能。','层充能（不含向导）。').Replace('respectively.','respectively (excluding the Guide).'))
"@
$rules['Trait/885203'] = @'
赢得拇指大厅的接待后获得。~Obtained by winning the reception at the Thumb Hall.
进入剧本时~获得1套「家族肃清者」装备，放入背包。~Receive the Famiglia Purger equipment set in your inventory.
'@
$rules['Trait/885221'] = @'
瓦伦希娜登场前，造成的伤害-50%，生命值不低于上限的50%。~Until Valencina arrives, deal 50% less damage and retain at least 50% of maximum HP.
战斗开始时~失去相当于生命值上限20%的生命值。~Lose 20% of maximum HP.
回合开始时~前3回合各获得3层{威力降低}。~Gain 3 {威力降低} on each of the first 3 turns.
回合结束时~首次降至生命值下限后，瓦伦希娜与维吉里乌斯于下回合开始时登场。~After HP first reaches its floor, Valencina and Vergilius enter at the start of the next turn.
'@
$duel = @'
对抗时~无论胜负，对抗结束后对敌人施加1层{决斗高潮}。~Win or lose, inflict 1 {决斗高潮} on the opponent after the clash.
命中时~施加1层{决斗高潮}（每次使用技能对同一目标至多1次）。~Inflict 1 {决斗高潮} (once per target per skill use).
'@
$rules['Trait/885222'] = @"
回合开始时~若有敌人的{首领决斗}达到5层，本回合使用范围「解鹿」，下回合不使用「解鹿」。~If an enemy has 5 {首领决斗}, use Sezionatura di Cervo as an area attack this turn and skip it next turn.
$($duel.Replace('{决斗高潮}','{首领决斗}'))
"@
$rules['Trait/885223'] = @'
瓦伦希娜登场时，获得2层{守护}，行动槽变为3个，优先与维吉里乌斯的单体攻击对抗。~When Valencina enters, gain 2 {守护} and set action slots to 3. Prioritize clashing with Vergilius’s single-target attacks.
回合开始时~瓦伦希娜登场后，每回合获得1层{援护防御}。~After Valencina arrives, gain 1 {援护防御} each turn.
'@
$rules['Trait/885224'] = @"
生命值上限为160点，意志和意志上限各+100。~Maximum HP is 160. Willpower and its maximum both increase by 100.
$immunity
$resist
单次损失超过20点生命值时，本回合后续受到的伤害-75%。~After losing more than 20 HP in a single hit, take 75% less damage for the rest of the turn.
战斗开始时~自身行动槽+1，每有1名敌人再获得1个行动槽（不含召唤物）。敌方最先行动的角色本场战斗行动槽+1。~Gain 1 action slot and another per enemy (excluding summons). The first enemy to act gains 1 action slot for this battle.
"@
$rules['Trait/885225'] = @'
受到攻击时~获得{心——瓦伦希娜}。~Gain {心——瓦伦希娜}.
卢西奥阵亡时，获得{心——瓦伦希娜}。~When Lucio dies, gain {心——瓦伦希娜}.
'@
$rules['Trait/885226'] = '回合开始时~若卢西奥于上回合阵亡，激活「狩猎时刻」。~If Lucio died last turn, activate Time to Hunt.'
$rules['Trait/885228'] = @"
意志和意志上限各+100。~Willpower and its maximum both increase by 100.
$immunity
$dodge
$steadfast
战斗开始时~自身行动槽+1，每有1名敌人再获得1个行动槽。敌方最先行动的角色本场战斗行动槽+1。~Gain 1 action slot and another per enemy. The first enemy to act gains 1 action slot for this battle.
$refresh
受到攻击时~{预知眼}失去5层充能。~{预知眼} loses 5 charge.
$assist
"@

$rules['Trait/885321'] = '进入剧本时~获得并装备巴勒莫剑、切斩刀、胸章——拇指和红领带，另获得1本教本。作为伙伴时，额外获得1枚骰子。~Equip the Palermo Sword, Slashing Blade, Thumb Badge and Red Tie, and receive 1 Textbook. As a companion, also receive 1 Die.'
$rules['Trait/885322'] = $duel
$rules['Trait/885323'] = @'
目标每有1层{决斗高潮}，对其造成的伤害+2%，受到其伤害-5%，对其检定成功区间+2。~Per stack of {决斗高潮} on the target, deal 2% more damage to them, take 5% less damage from them and gain +2 to the success range against them.
达到2层时，对其造成的伤害+1点。~At 2 stacks, deal +1 damage to them.
达到3层时，对其行动获得1颗奖励骰。~At 3 stacks, gain 1 bonus die on actions against them.
达到4层时，对其造成的伤害再+1点。~At 4 stacks, deal another +1 damage to them.
命中时~若目标的{决斗高潮}达到5层，施加3层{肌腱切断}。~If the target has 5 {决斗高潮}, inflict 3 {肌腱切断}.
'@
$rules['Trait/885324'] = @'
使用前~若有敌人的{决斗高潮}达到5层，「解鹿」以其为主目标，改为范围攻击。~If an enemy has 5 {决斗高潮}, Sezionatura di Cervo targets them first and attacks all enemies.
攻击后~若「解鹿」为范围攻击，移除主目标的全部{决斗高潮}，下回合获得6层{攻击等级提升}和2层{迅捷}。~After an area attack with Sezionatura di Cervo, remove all {决斗高潮} from the primary target and gain 6 {攻击等级提升} and 2 {迅捷} next turn.
'@
$rules['Trait/885325'] = @'
意志-10。~Willpower -10.
攻击后~友方瓦伦希娜攻击后，立即对同一目标使用「巴勒莫之剑」（每回合至多1次）。~After an allied Valencina attacks, immediately use Sword of Palermo on the same target (once per turn).
攻击后~「解鹿」结束时获得1层{逐渐完备的教材}，每击杀1名敌人额外获得1层。~After Sezionatura di Cervo, gain 1 {逐渐完备的教材} plus 1 more per enemy killed.
'@
$rules['Trait/885411'] = '自身阵亡或调查员全部阵亡时，战斗失败。~The battle is lost if you die or all investigators die.'
$rules['Trait/885412'] = '响应指挥，改变自身技能的目标。~Change skill targets in response to orders.'
$rules['Trait/885413'] = @'
斗殴检定获得1颗奖励骰，困难成功和大成功区间各+10。~Gain 1 bonus die on Brawl checks and +10 to both Hard Success and Critical Success ranges.
敌方对自身使用技能或反击时，在首次判定前对其施加1层{虚弱}（每次行动至多1次）。~Before the first check of an enemy skill or counterattack targeting this unit, inflict 1 {虚弱} on the enemy (once per action).
闪避成功时~以「灼热切割」反击，反击伤害-50%。~Counter with Scorching Slash for -50% damage.
回合结束时~对生命值不低于上限50%的敌人，下回合施加3层{束缚}。~Inflict 3 {束缚} next turn on each enemy at or above 50% of maximum HP.
'@
$rules['Trait/885414'] = @'
使用时~消耗相当于生命值上限3%的{鲜血屏障}。不足时以生命值补足差额（生命值不低于1点）。~Spend {鲜血屏障} equal to 3% of maximum HP. Pay any shortfall in HP, retaining at least 1 HP.
命中时~恢复相当于目标实际损失生命值10%的生命值。~Recover 10% of the HP the target lost.
'@
$rules['Trait/885415'] = @'
回合开始时~将自身的{鲜血屏障}重置为600层，其他友方重置为100层（含召唤物）。仅1名调查员入场时，其他友方改为150层。~Reset your {鲜血屏障} to 600 stacks and all other allies’ to 100, including summons. If only 1 investigator entered, reset other allies to 150 instead.
'@
$rules['Trait/885416'] = '可以使用「猩红视线」。~Can use The Red Gaze.'
$rules['Trait/885417'] = '拇指父辈获得{心——瓦伦希娜}时，立即获得{心——猩红视线}。~When the Thumb Nursefather gains {心——瓦伦希娜}, immediately gain {心——猩红视线}.'
$rules['Trait/885418'] = '尚未绽放。~Yet to bloom.'

# 同名状态分开引用。装备、状态共用预知眼的触发规则，不混用两个版本的充能消耗。
$eyeRound = '回合开始时~战斗与探索中均恢复10层充能。~Recover 10 charge in both battle and exploration.'
$eyeHit = '受到攻击时~失去5层充能。~Lose 5 charge.'
$eyeCheck = '对抗时~获得1颗奖励骰。~Gain 1 bonus die.'
$eyeDodge = '检定时~辅助闪避消耗5层充能，获得2颗奖励骰。~Assisted Dodge spends 5 charge to grant 2 bonus dice.'
$weakDodge = '检定时~辅助闪避消耗5层充能，获得1颗奖励骰。消耗前充能不低于10层时，改为获得2颗。~Assisted Dodge spends 5 charge to grant 1 bonus die, or 2 if you had at least 10 charge before spending.'
$eyeBase = '每层充能使所有检定的成功区间+1（至多30层）。~Each charge adds +1 to the success range of all checks (up to 30 charge).'
$rules['Buff/885135'] = @"
$eyeBase
充能耗尽时转为{预知眼·过热}。~At 0 charge, change to {预知眼·过热}.
回合开始时~以「预知」替换闪避，战斗与探索中均恢复10层充能。~Replace Dodge with Precognition and recover 10 charge in both battle and exploration.
$eyeCheck
$eyeHit
$eyeDodge
"@
$rules['Buff/885159'] = @"
$eyeBase
充能耗尽时转为{不完善的预知眼·过热}。~At 0 charge, change to {不完善的预知眼·过热}.
$eyeRound
$eyeHit
$weakDodge
"@
$rules['Buff/885136'] = @'
充能至多30层。闪避检定获得1颗惩罚骰。~Gain 1 penalty die on Dodge checks. Charge is capped at 30.
回合开始时~战斗与探索中均积累10层充能，达到30层时转回{预知眼}。~Build 10 charge in both battle and exploration. At 30, revert to {预知眼}.
'@
$rules['Buff/885160'] = $rules['Buff/885136'].Replace('{预知眼}','{不完善的预知眼}')
$rules['Buff/885137'] = @'
至多储存10发。每消耗1发，获得1层{呼吸法}。~Store up to 10 rounds. Gain 1 {呼吸法} per round spent.
消耗时~每段进行1次射击检定，成功时本段伤害+10%。失败仍消耗弹药。~Make 1 Shooting check per hit. On success, deal +10% damage on that hit. Failure still consumes ammo.
'@
$rules['Buff/885158'] = @'
每层使斗殴和运动各+1，所有检定成功区间+2，对抗时额外+3（至多5层）。~Per stack, gain +1 Brawl and Athletics, +2 to all success ranges and an additional +3 in clashes (up to 5 stacks).
达到5层时，非法术行动检定获得1颗奖励骰。~At 5 stacks, gain 1 bonus die on non-spell action checks.
对抗失败~移除全部层数。~Remove all stacks.
攻击前~每层使下次主动攻击伤害+5%，攻击后移除全部层数。~Each stack adds 5% damage to the next active attack. Remove all stacks afterwards.
'@
$rules['Buff/885138'] = $rules['Buff/885158'] + "`n「解兔」不获得此伤害加成，也不消耗层数。~Sezionatura di Coniglio neither gains this damage bonus nor consumes stacks."
$prey = @'
速度固定为10，受到标记者的伤害+20%。~Speed is fixed at 10. Take 20% more damage from the hunter.
受到「处置」的暴击伤害+50%，受到其{震颤引爆}的影响+100%。~Take 50% more critical damage and double the {震颤引爆} effect from Disposal.
'@
$rules['Buff/885139'] = $prey
$rules['Buff/885208'] = @"
无视状态免疫，无法净化、反弹或转移。~Ignores status immunity. Cannot be cleansed, reflected or transferred.
$prey
受到攻击时~被「处置」命中后移除标记。~Remove the mark when hit by Disposal.
"@
$rules['Buff/885140'] = @"
速度+50。~Speed +50.
战斗技能施加{震颤}或使自身获得{呼吸法}时，对应层数额外+1。~Combat skills inflict 1 more {震颤} or grant 1 more {呼吸法} whenever they apply that effect.
$speed
"@
$rules['Buff/885150'] = '行动检定获得1颗惩罚骰，持续8回合（战斗与探索均计入）。~Gain 1 penalty die on action checks for 8 turns, counting both battle and exploration.'
$rules['Buff/885154'] = '「解鹿」或「处置」的最后一段消耗1层，本段伤害骰点数+2（至多1层）。~The final hit of Sezionatura di Cervo or Disposal spends 1 stack to add 2 to its damage roll (up to 1 stack).'
$rules['Buff/885204'] = @'
{护甲}+1。每层可代替1点生命值承受伤害（至多300层）。~Gain 1 {护甲}. Each stack absorbs 1 damage in place of HP (up to 300 stacks).
战斗开始时~队员为1名、2名、3名及以上时，每人分别获得300层、200层、150层（不含召唤物）。~Each party member gains 300, 200 or 150 stacks in parties of 1, 2 or at least 3 respectively (excluding summons).
回合开始时~恢复5层。~Recover 5 stacks.
命中时~下回合对目标施加1层{束缚}。~Inflict 1 {束缚} on the target next turn.
'@
$rules['Buff/885206'] = @'
受到的负面状态伤害-75%。战斗技能施加{震颤}时额外施加1层。~Take 75% less damage from negative statuses. Inflict 1 additional {震颤} with combat skills that apply it.
获得时~以当前生命值的80%开始战斗。~Start battle with 80% of current HP.
'@
$rules['Buff/885207'] = @'
调查员与随队伙伴共用6层安瓿（不含召唤物）。~Investigators and companions share 6 ampules (excluding summons).
生命值上限+10，不随层数叠加。安瓿耗尽后保留此加成，直至战斗结束。~Max HP +10 regardless of stack count. This bonus lasts until battle ends, even after all ampules are spent.
受到致命伤害时~消耗1层安瓿，免于阵亡并恢复全部生命值。~Spend 1 ampule to survive and restore all HP.
'@
$rules['Buff/885229'] = @'
调查员与随队伙伴共用3层安瓿（不含召唤物）。~Investigators and companions share 3 ampules (excluding summons).
生命值上限+10，不随层数叠加。安瓿耗尽后保留此加成，直至战斗结束。~Max HP +10 regardless of stack count. This bonus lasts until battle ends, even after all ampules are spent.
受到致命伤害时~消耗1层安瓿，免于阵亡并恢复全部生命值，将{鲜血护盾}恢复至开战时的层数。~Spend 1 ampule to survive, fully restore HP and reset {鲜血护盾} to its starting value.
'@
$rules['Buff/885331'] = '每层强化卢西奥的「巴勒莫剑术」（至多5层）。达到3层时，速度-10。~Each stack strengthens Lucio''s Palermo Swordsmanship (up to 5 stacks). At 3 or more stacks, Speed -10.'
$rules['Buff/885338'] = '负面状态。每层强化卢西奥的「巴勒莫剑术」（至多5层）。达到3层时，速度-10。~Debuff. Each stack strengthens Lucio''s Palermo Swordsmanship (up to 5 stacks). At 3 or more stacks, Speed -10.'
$rules['Buff/885332'] = @'
造成的伤害-1点，检定成功区间-5，斗殴-10。每层使速度、闪避和运动各-5（至多3层）。~Deal 1 less damage. Success range -5, Brawl -10. Each stack reduces Speed, Dodge and Athletics by 5 (up to 3 stacks).
回合结束时~减少1层。~Lose 1 stack.
'@
$rules['Buff/885334'] = @'
每层使速度+5，所有检定成功区间+2，造成的伤害+5%，受到的伤害-5%（至多5层）。~Each stack grants +5 Speed, +2 to all success ranges, +5% damage dealt and -5% damage taken (up to 5 stacks).
达到3层时，技能施加{震颤}时额外施加1层。~At 3 or more stacks, skills that inflict {震颤} inflict 1 more.
达到5层时，技能施加{燃烧}时额外施加1层。~At 5 stacks, skills that inflict {燃烧} inflict 1 more.
'@
$rules['Buff/885335'] = @'
每层使受到的所有伤害-1点（至多3层）。~Take 1 less damage from all sources per stack (up to 3 stacks).
友方因对抗失败或混乱即将受到单体攻击时，消耗1层，使用「我将守护」替其迎击。~When an ally faces a single-target attack after losing a clash or while staggered, spend 1 stack to intercept with I Will Protect.
回合结束时~移除全部层数。~Remove all stacks.
'@
$rules['Buff/885431'] = '每层可代替1点生命值承受伤害，不会自然恢复（至多600层）。~Each stack absorbs 1 damage in place of HP. Does not regenerate naturally (up to 600 stacks).'
$rules['Buff/885432'] = '回合结束时~每层失去相当于生命值上限0.5%的生命值，随后移除全部层数。~Lose 0.5% of maximum HP per stack, then remove all stacks.'
$rules['Buff/885433'] = '速度+50，造成的伤害+50%。~Speed +50. Deal 50% more damage.'
