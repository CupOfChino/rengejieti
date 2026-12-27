"""伙伴与屋顶共用逐段效果。按角色生成整招规则，不解析另一张卡的中文。"""
from rien_markup import pair,at,lines

daughter='女儿，还记得吗？这一招应该只有你能接下了'
counter_name='不足之处填补1次'
titles=[
    ('施加重量下压，破坏身体','Bear Down and Break the Body'),
    ('立起刃端，刺入至核心','Raise the Point and Pierce the Core'),
    ('横置刀刃，如绝息般斩切','Turn the Blade and Sever Breath'),
    ('挥舞下压，令其倒伏于地','Swing Down and Fell Them'),
    ('瞄准一点，使其内部震荡','Strike One Point and Rattle Them Within'),
    ('压低刃轨，剥离残留','Lower the Blade and Strip What Remains'),
    ('粉碎声音，踏平思维','Crush the Voice, Trample Thought'),
    ('刺入静寂的心，贯穿记忆','Pierce the Silent Heart, Impale Memory'),
    ('以淬炼锋利的秘技，斩落其形','With a Honed Secret Art, Cut Down Their Form'),
    *[(s,s) for s in ('Furioso-Replica','Furioso[Crescendo]','Furioso [Lacrimosa-Crescendo]')],
    ('不足之处填补3次','Make Up for What Is Lacking 3 Times'),
    (daughter,'Daughter, Do You Remember? Only You Could Withstand This Move'),
    (counter_name,'Make Up for What Is Lacking 1 Time'),
]

def skill_name(index):
    return tuple(f'<color=#FFDE2D>「{s}」</color>' if k==0 else f'<color=#FFDE2D>“{s}”</color>'
                 for k,s in enumerate(titles[index]))

def stage(n,*effects):
    body=lines(*effects)
    return tuple('[[stage:'+n+']]'+gap+s for gap,s in zip(('　',' '),body))

sink=at('命中时','施加1层@97264016。','Inflict 1 @97264016.')
extra=at('暴击命中时','额外施加1层@97264016。','Inflict 1 additional @97264016.')
poise=at('命中时','获得1层@97264010。','Gain 1 @97264010.')
segments=[
    [(at('命中时','下回合获得1层@97264006。','Gain 1 @97264006 next turn.'),),
     (sink,at('命中时','使目标的混乱值前移3点。','Advance the target’s Stagger meter by 3.'))],
    [(sink,extra),
     (sink,at('命中时','下回合施加2层@97264011。','Inflict 2 @97264011 next turn.')),
     (sink,at('暴击命中时','获得1层@97264010。','Gain 1 @97264010.'))],
    [(poise,at('暴击命中时','额外获得1层@97264010。','Gain 1 additional @97264010.')),
     (at('命中时','下回合获得1层@97264014。','Gain 1 @97264014 next turn.'),
      at('命中时','下回合施加1层@97264009。','Inflict 1 @97264009 next turn.')),
     (sink,extra),(sink,extra)]
]

def regular(n,boss=False):
    special=n==13
    tier,kind=(2,0) if special else divmod(n,3)
    pct=(10,15,25)[tier]
    color=('92D76B','5785FF','83DCFF')[kind]
    zh,en=(('打击','Blunt'),('突刺','Pierce'),('斩击','Slash'))[kind]
    if special:
        rules=[pair('<color=#FFDE2D>锁定良秀｜4段</color>','<color=#FFDE2D>Locks onto Ryōshū | 4 hits</color>'),
               pair('仅良秀可与本技能对抗。锁定期间，良秀无法拦截其他攻击。良秀不在场时改选其他目标。',
                    'Only Ryōshū can clash with this skill. She cannot intercept other attacks while targeted. If absent, another target is chosen.'),
               at('对抗失败','获得1层@886317。','Gain 1 @886317.'),
               at('使用时','随机选择打击、突刺或斩击作为偏好。本次攻击无法被闪避。',
                  'Randomly favor Blunt, Pierce or Slash. This attack cannot be evaded.')]
    else:
        rules=[pair(f'<color=#{color}>{zh}偏好｜{tier+2}段</color>',f'<color=#{color}>{en} preference | {tier+2} hits</color>')]
        if not boss:
            rules.append(at('指令的印记',('对抗成功区间+10。','每段伤害骰点数+1。','本技能造成的伤害+20%。')[tier],
                            ('Clash success range +10.','Add 1 to each hit’s damage roll.','This skill deals +20% damage.')[tier]))
    if tier==2 and not special:
        rules.append(at('对抗时','自身@97264010与目标@97264016每合计1层，成功区间+2（至多+20）。',
                        'For every 1 stack of @97264010 on self or @97264016 on target, clash success range +2 (up to +20).'))
    rules.append(at('使用时','获得2层@97264010。','Gain 2 @97264010.'))
    if tier==2:
        rules.append(at('使用时','自身@97264010与目标@97264016合计不低于6层时，每段伤害骰点数+1。',
                        'With at least 6 combined @97264010 on self and @97264016 on target, add 1 to each hit’s damage roll.'))
        # 「女儿」只进行开场斗殴对抗，逐段目标骰为 IsNoRoll，不触发首胜奖励。
        if not special:
            rules.append(at('对抗胜利','首次胜利时施加2层@97264016。',
                            'Inflict 2 @97264016 on the first clash win.'))
    rules.append(at('攻击前',f'抽到偏好武器时，本段伤害+{pct}%，否则本段伤害-{pct}%。',
                    f'This hit deals +{pct}% damage with a preferred weapon, otherwise -{pct}%.'))
    if special:
        # 四段共有的额外效果独立于武器和基础段，逐段说明只列本段的额外收益。
        rules.extend([at('命中时','每段额外施加1层@97264016。','Each hit inflicts 1 additional @97264016.'),
                      at('命中时','每段额外获得1层@97264010。','Each hit grants 1 additional @97264010.')])
    for roman,effects in zip(('I','II','III','IV'),segments[tier]):
        rules.append(stage(roman,*effects))
    return lines(*rules)

def furioso(rank,boss):
    cost=3*rank
    cap=3 if rank==3 else 2
    crit=(90,120,180)[rank-1]
    karma=886314 if boss and rank>1 else 97264019
    penalty=10+10*rank
    return lines(
        pair('<color=#F9CA75>广域乱射｜9段｜全体敌人</color>','<color=#F9CA75>Mass Attack | 9 hits | All enemies</color>'),
        pair('首段锁定@886153，其余各段随机攻击1名敌人。目标阵亡时重新选取。',
             'The first hit aims at the @886153. Each subsequent hit targets 1 random enemy. Reselect if the target dies.'),
        pair('前8段各从9种武器中等概率抽取1种，允许重复。','Each of the first 8 hits draws 1 of 9 weapons with equal probability. Repeats are possible.'),
        None if boss else pair('每回合至多装备1次。','Equip up to 1 copy per turn.'),
        None if boss else at('指令的印记','本技能造成的伤害+10%。','This skill deals +10% damage.'),
        at('回合开始时','与全体目标各进行1次斗殴对抗。','Make 1 Brawl clash against each target.') if boss else None,
        at('使用前',f'理智值大于0且未陷入精神衰弱或精神枯竭时，消耗{cost}点理智值，获得{rank}层@97264018（对抗时获得{rank}颗奖励骰，每段伤害骰点数+{rank}）。',
           f'If SAN is above 0 and you are neither Weakened nor Exhausted, spend {cost} SAN to gain {rank} @97264018 (gain {rank} bonus {"die" if rank==1 else "dice"} in clashes and add {rank} to each hit’s damage roll).'),
        at('对抗时',f'成功区间+{rank*10}，每20层@{karma}使加成减少{rank}点（至多减少{rank*5}点）。',
           f'Success range +{rank*10}. Every 20 @{karma} reduces this bonus by {rank} (up to {rank*5}).'),
        at('对抗时',f'目标的闪避类对抗成功区间-{penalty}。',f'Target’s Evade clash success range -{penalty}.') if boss else None,
        at('使用时',f'获得{cost}层@97264010，本回合无法获得@{886319 if boss else 886156}。',
           f'Gain {cost} @97264010. Cannot gain @{886319 if boss else 886156} this turn.'),
        at('使用时',f'自身@97264010与首个目标的@97264016每合计6层，每段伤害骰点数+1（至多+{cap}）。',
           f'For every 6 combined @97264010 on self and @97264016 on the first target, add 1 to each hit’s damage roll (up to +{cap}).'),
        at('对抗失败','回合开始的斗殴对抗每失败1次，本回合获得3层@886356。','For every 1 Brawl clash lost at turn start, gain 3 @886356 this turn.') if boss else None,
        at('命中时','随机施加1层@97264016或获得1层@97264010。','Randomly inflict 1 @97264016 or gain 1 @97264010.'),
        at('攻击后','下回合对全体敌人施加@104、@103、@97264008和@97264017各3层。',
           'Next turn, inflict 3 each of @104, @103, @97264008 and @97264017 on all enemies.'),
        stage('IX',pair('固定抽取镰刀。','Always draw the Scythe.'),
              at('对抗失败','仍然命中，本段伤害-80%。','Still hit, dealing -80% damage on this hit.'),
              at('命中时','额外施加3层@97264016。','Inflict 3 additional @97264016.'),
              None if boss else at('暴击命中时',f'本段伤害+{crit}%。',f'Damage +{crit}% on this hit.')))

def counter(boss):
    hits,penalty=(2,95) if boss else (3,80)
    return lines(
        pair(f'<color=#E8B450>斗殴反击｜{hits}段</color>',f'<color=#E8B450>Brawl Counter | {hits} hits</color>'),
        at('装备时','每个反击槽使最终受到的伤害-5%，单次伤害不低于10点时改为每槽-10%（可叠加）。',
           'Final damage taken -5% per equipped slot, or -10% per slot against hits of 10 damage or more (stackable).'),
        at('回合开始时','每个反击槽使自身获得1层@97264005。','Gain 1 @97264005 per equipped counter slot.'),
        at('受到攻击时','每槽可反击1次。无法对抗的必中攻击不消耗反击次数。',
           'Each slot grants 1 counter. Unclashable guaranteed hits do not consume a counter.'),
        at('对抗时','以斗殴代替闪避。','Use Brawl instead of Evade.'),
        at('对抗胜利','免受本次攻击。','Negate the incoming attack.'),
        at('对抗失败',f'受击后仍可反击，本技能造成的伤害-{penalty}%。',f'Counter after taking the hit. This skill deals -{penalty}% damage.'),
        None if boss else at('反击时','从反击开始时尚未抽到的武器中随机抽取，允许重复。已抽齐时从全部9种武器中抽取。',
            'Draw from the weapons missing at the start of the counter. Repeats are possible. If none are missing, draw from all 9.'),
        None if boss else at('回合结束时','每个未触发的反击槽获得3层@886156和10层@97264019。',
            'Gain 3 @886156 and 10 @97264019 per unused counter slot.'),
        stage('I',at('反击时','必定抽取尚未抽到的武器，已抽齐时随机抽取。','Draw a missing weapon, or a random weapon if none are missing.')) if boss else None,
        stage('II',at('反击时','从全部9种武器中随机抽取，可与首段重复。','Draw from all 9 weapons. This can repeat the first draw.')) if boss else None)

def skill_text(n,boss=False):
    if n==12:return counter(boss)
    if 9<=n<=11:return furioso(n-8,boss)
    return regular(n,boss)
