"""装备页使用完整链接，神话投影只放短摘要。"""
from rien_markup import at,lines,pair

staff_locks=pair('神话装备。不可缴械或出售。其他角色仅可装备在「其他」栏。',
                 'Mythical equipment. Cannot be disarmed or sold. Other characters can only equip it in the Other slot.')
staff_stats=at('装备时','斗殴+10，生命值上限+5。','Brawl +10, max HP +5.')
staff_effects=lines(
    at('攻击前','自身@97264010与目标@97264016每合计1层，造成的伤害+2.5%（至多+25%）。',
       'For every 1 stack of @97264010 on self or @97264016 on target, deal +2.5% damage (up to +25%).'),
    at('被闪避时','不触发普通闪避反击。','Does not trigger a standard evade counter.'),
    at('受到攻击时','友方持有者的@97264010与攻击者的@97264016每合计1层，受到的伤害-5%（至多-50%）。',
       'Allied wearers take -5% damage for every 1 stack of @97264010 on self or @97264016 on the attacker (up to -50%).'))
staff=lines(at('里恩专属','自动装备为双手武器，不可卸下。激活神谕终端【双蛇杖】，每段按抽取的武器决定伤害骰。',
               'Automatically wielded in both hands. Cannot be unequipped. Activates Oracle Terminal [Caduceus]. Each draw determines that hit’s damage die.'),
            staff_locks,staff_stats,staff_effects)
lost=lines(at('里恩专属','可作为双手武器装备。','Can be wielded in both hands.'),
    staff_locks,staff_stats,
    at('战斗开始时','向全体敌人施加5层@97264016，全体友方获得5层@97264010。',
       'Inflict 5 @97264016 on all enemies. All allies gain 5 @97264010.'),
    staff_effects,
    at('命中时','施加1层@97264016，自身获得1层@97264010（每回合各至多3层）。',
       'Inflict 1 @97264016 and gain 1 @97264010 (up to 3 of each per turn).'))
mask_lock=at('里恩专属','自动装备，不可卸下。','Automatically equipped. Cannot be unequipped.')
mask_end=at('战斗结束时','生命值高于上限的60%时，恢复为@886151。','Above 60% max HP, revert to @886151.')
wound=lines(mask_lock,at('装备时','获得@886152。','Gain @886152.'),mask_end)
mask=lines(mask_lock,at('装备时','获得@886151。','Gain @886151.'),
           pair('战斗中生命值降至上限的60%时，本回合内不再损失生命值。','At 60% max HP or less in combat, prevent further HP loss this turn.'),
           at('回合开始时','若上回合触发假面的保护，假面转为@886152。','If the mask protected you last turn, it becomes @886152.'),mask_end)

def terminal(boss):
    return lines(at('装备时','斗殴+5。','Brawl +5.'),
        None if boss else at('回合开始时','恢复1点生命值。','Recover 1 HP.'),
        at('击杀时','若目标为@886153，下回合获得2层@97264014。','If the victim was the @886153, gain 2 @97264014 next turn.'))

suit=at('战斗开始时','本场战斗受到的伤害-5%，单次伤害不低于10点时改为-20%（与反击槽减伤叠加）。',
        'Take 5% less damage this battle, or 20% less against hits of 10 damage or more. Stacks with counter slots.')
gear=[
    ('神谕终端-双蛇杖','Oracle Terminal - Caduceus',885313,staff),
    ('遮盖伤口的假面','Mask Concealing the Wound',885313,mask),
    ('指令终端','Prescript Terminal',885313,terminal(False)),
    ('特制西装','Tailored Suit',885313,at('装备时','生命值上限+4，<color=#AAC4D2>护甲</color>+1。','Max HP +4, <color=#AAC4D2>Armor</color> +1.')),
    ('指令的庇护','Shelter of the Prescript',885313,lines(
        at('装备时','<color=#AAC4D2>护甲</color>+1。','<color=#AAC4D2>Armor</color> +1.'),
        at('受到攻击时','若攻击者为@886153，受到的伤害-25%。','Take 25% less damage from the @886153.'))),
    ('万能工具','All-Purpose Tool',885313,at('装备时','所有检定获得1颗奖励骰。','Gain 1 bonus die on all checks.')),
    ('骰子','Dice',885316,at('里恩专属','装备时可使用全部9招普通技能，卸下后恢复随机抽取。',
                        'Access all 9 regular skills while equipped. Unequip to resume random draws.')),
    ('指令终端——限制','Prescript Terminal — Restriction',885314,lines(
        at('装备时','造成的伤害-90%。','Deal 90% less damage.'),
        at('使用时','消耗1层充能，恢复全部生命值（战斗中可用）。','Spend 1 charge to restore all HP. Usable in combat.')))
]
item_lore={
    886112:('「即便是看到也会感到疼痛，因而将其遮起。」','"It hurts even to look at, so it is kept covered."'),
    886113:('「致——，没数完自然数e之前不要回家。」','"To —, do not return home until you have finished counting Euler’s number e."'),
    886114:('剪裁考究的黑色西装，内衬织入了高密度防割纤维。样式莫名眼熟。','A finely tailored black suit lined with high-density cut-resistant fiber. Its cut looks strangely familiar.'),
    886115:('只要遵守指令，厄运便会绕道而行。','So long as the Prescript is obeyed, misfortune will pass you by.'),
    886116:('从撬锁针到修钟表的小钳子，一应俱全。他曾经很擅长用这些替家里修东西。','Everything from lockpicks to tiny watchmaker’s pliers. He used to be quite good at fixing things around the house with these.'),
    886117:('决定你的命运。','Decide your fate.'),
    886118:('「致——，举刃对笑，如落叶之香气般对瀑布哭泣。」','"To —, raise your blade with a smile, and weep at the waterfall like the scent of fallen leaves."'),
}
myth_stats=pair('斗殴+10，生命值上限+5。\n自身<color=#EBC556>呼吸法</color>与对方<color=#68ADFF>沉沦</color>每合计1层，\n增伤2.5%，至多25%。\n减伤5%，至多50%。',
                'Brawl +10, max HP +5.\nPer 1 Poise on self or Sinking on foe,\ndeal +2.5% damage (up to +25%)\nand take -5% (up to -50%).')
evade=pair('被闪避时不触发普通反击。','No standard evade counter.')
myth_effect=lines(myth_stats,evade,pair('里恩不可卸下，他人装「其他」栏。','Fixed on Rien. Others use Other.'))
lost_myth=lines(myth_stats,pair('开战全敌沉沦、全友呼吸法各5层。\n命中各加1层，每回合各至多3层。',
    'Start with 5 each of Sinking on foes\nand Poise on allies. On hit, add 1\nof each (up to 3 each per turn).'),evade,
    pair('装备在「其他」栏，里恩可双手持用。','Other slot. Rien may wield it.'))
