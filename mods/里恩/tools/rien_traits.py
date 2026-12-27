"""伙伴的状态、武器、特质与通关奖励。屋顶同名状态有独立编号。"""
from rien_markup import at,lines,pair,quote,icon,label,status,draw,preference,staff_dodge
from rien_lore import lore,weapons

def heart(boss=False):
    pct=15 if boss else 10
    return lines(pair('速度+50。通过技能获得的@97264010层数+1。','Speed +50. Gain 1 more @97264010 from skills.'),
        at('回合开始时',f'每损失生命值上限的{pct}%，获得1层@97264004（至多5层）。每损失生命值上限的20%，获得1层@97264015（至多4层）。',
           f'Gain 1 @97264004 per {pct}% of max HP lost (up to 5) and 1 @97264015 per 20% lost (up to 4).'),
        at('攻击前','自身理智值每高于目标2点，造成的伤害+1%（至多+30%）。',
           'Deal +1% damage for every 2 SAN you have over the target (up to +30%).'),
        battle_end)

battle_end=at('战斗结束时','移除。','Remove this effect.')
turn_end=at('回合结束时','移除。','Remove this effect.')
def blessing(n):
    return at('回合开始时',f'恢复{n}点理智值，获得{n}层@97264006和{n}层@97264012。',
              f'Recover {n} SAN and gain {n} @97264006 and {n} @97264012.')

buffs={
    886151:(1,lines(pair('不可驱散。受到的所有伤害-25%。','Cannot be dispelled. Take 25% less damage.'),
        at('回合开始时','获得2层@97264006和2层@97264013。','Gain 2 @97264006 and 2 @97264013.')),'里恩的假面'),
    886152:(1,lines(pair('不可驱散。受到的所有伤害-40%。以自身为目标的行动获得1颗惩罚骰。',
                         'Cannot be dispelled. Take 40% less damage. Actions targeting you gain 1 penalty die.'),
        pair('@103和@104每次各造成1点伤害，无法致死。','Each @103 or @104 trigger deals 1 nonlethal damage.'),
        at('获得时','所有人类敌人进行理智检定，失败时陷入<color=#D196C7>恐慌</color>。',
           'All human enemies make a SAN check. On failure, they <color=#D196C7>Panic</color>.'),
        at('回合开始时','获得6层@97264006和6层@97264013，并获得1层@103和1层@104。',
           'Gain 6 @97264006, 6 @97264013, 1 @103 and 1 @104.')),'灼烧着的伤口'),
    886153:(1,lines(pair('攻击食指成员时，每段伤害减少1d2点。受到来自食指成员的伤害+10%。',
                        'Each hit against a member of the Index deals 1d2 less damage. Take +10% damage from the Index.'),
        at('对抗时','与食指成员对抗时，自身检定成功区间-10。','Success range -10 against the Index.'),turn_end),None),
    886154:(9,lines(pair('至多9层。','Up to 9 stacks.'),at('回合开始时','每3层获得1层@97264006。','Gain 1 @97264006 per 3 stacks.'),battle_end),None),
    886156:(9,lines(pair('至多9层，可跨战斗保留。每种武器首次抽到时获得1层。','Up to 9 stacks. Carries over between battles. Gain 1 stack the first time each weapon is drawn.'),
        at('回合开始时','达到9层时解锁Furioso系列技能。','At 9 stacks, unlock a Furioso skill.'),
        at('攻击后','使用Furioso系列技能后，清空层数并重置武器记录。','After a Furioso attack, clear all stacks and reset weapon draws.')),'代行【赫尔墨斯】'),
    886157:(0,lines(pair('速度+50，自身速度不低于200。每次施加的@97264016层数+1。',
                        'Speed +50, to a minimum of 200. Inflict 1 more @97264016 with each application.'),
        pair('Furioso系列技能造成的伤害+30%，每次施加@97264016时额外施加2层。',
             'Furioso skills deal +30% damage and inflict 2 additional @97264016 per application.'),
        at('攻击后','使用Furioso系列技能后移除。','Remove after a Furioso attack.')),'指令成瘾'),
    886158:(1,heart(),None)
}
for j in range(3):
    buffs[886163+j]=(1,lines(blessing(j+1),battle_end),None)
for j,task in enumerate([
    pair('使用带有「指令的印记」的技能。','Use a skill bearing the Prescript Mark.'),
    pair('使用带有「指令的印记」的技能命中@886153。','Hit the @886153 with a skill bearing the Prescript Mark.'),
    pair('使用任一Furioso系列技能。','Use any Furioso skill.'),
    pair('消灭所有敌人。','Defeat all enemies.')]):
    reward=at('指令完成时',f'获得@{886163+j}。',f'Gain @{886163+j}.') if j<3 else at('指令完成时','额外恢复1d4点理智值。','Recover an additional 1d4 SAN.')
    buffs[886166+j]=(1,lines(task,reward,at('指令未完成时','不获得@97264019。','Do not gain @97264019.') if j==2 else None,
        pair('期限为下一条指令到来之前。','Expires when the next Prescript arrives.')),'指令')

weapon_data=[
    ('手斧','Hatchet',0,4,0,at('命中时','获得2层@97264010。','Gain 2 @97264010.')),
    ('锥','Awl',2,4,0,at('命中时','施加2层@97264016。','Inflict 2 @97264016.')),
    ('手半剑','Bastard Sword',0,6,5,at('命中时','下回合获得3层@97264006。','Gain 3 @97264006 next turn.')),
    ('刺剑','Rapier',2,6,5,at('命中时','下回合施加3层@97264013。','Inflict 3 @97264013 next turn.')),
    ('锤子','Hammer',1,4,0,at('命中时','使目标的混乱值前移5点。','Advance the target’s Stagger meter by 5.')),
    ('大剑','Greatsword',1,8,10,at('命中时','下回合施加1层@97264017。','Inflict 1 @97264017 next turn.')),
    ('长枪','Lance',0,8,10,at('命中时','移除目标2点<color=#AAC4D2>护甲</color>。','Remove 2 <color=#AAC4D2>Armor</color> from the target.')),
    ('鞭子','Whip',2,8,10,at('命中时','下回合施加1层@97264009。','Inflict 1 @97264009 next turn.')),
    ('镰刀','Scythe',2,10,20,at('命中时','即使没有@97264010也必定暴击。','Always deal a critical hit, even without @97264010.'))
]
for i,((title,en,_),(weapon,name,stat,faces,bonus,effect)) in enumerate(zip(weapons,weapon_data),886171):
    status(i,title,en,'DCA56A')
    zh_check,en_check=[('斗殴检定','Brawl check'),('力量＋斗殴联合检定','Strength + Brawl check'),('敏捷＋斗殴联合检定','Agility + Brawl check')][stat]
    buffs[i]=(1,lines(pair(f'{weapon}｜{zh_check}｜1d{faces}',f'{name} | {en_check} | 1d{faces}'),
        at('检定时','攻击检定至少成功，目标仍可闪避。','The attack check is at least a success. The target can still evade.') if i==886179 else None,
        at('攻击前',f'本段伤害+{bonus}%。',f'This hit deals +{bonus}% damage.') if bonus else None,effect),title)

weapon_list=lines(*(pair(f'@{i}',f'@{i}') for i in range(886171,886180)))
def order_list(first):
    return lines(*(pair(('未解放' if not j else f'@{886162+j}')+f' → @{first+j}',
                        ('Locked' if not j else f'@{886162+j}')+f' → @{first+j}') for j in range(4)))

traits=[
    ('食指父辈/仿造的一生','Index Father / An Imitation of Life',('',''),'食指父辈'),
    ('指令之意','Will of the Prescript',lines(
        at('回合开始时','按解放阶段获得指令，随机指定1名敌人为@886153。','Receive a Prescript based on your Unlock stage. Designate 1 random enemy as the @886153.'),
        order_list(886166),
        pair('随机为2招技能附加「指令的印记」。已解锁的Furioso系列技能优先获得其中1枚。',
             'Mark 2 random skills. If a Furioso skill is ready, it takes 1 of the marks.'),
        pair('指令对象阵亡时重新指定。','Designate a new target if the current one dies.'),
        at('攻击前','每层@886154使对指令对象造成的伤害+2.5%（至多+20%），达到9层时改为对所有目标伤害+30%。',
           'Deal +2.5% damage to the designated target per @886154 (up to +20%). At 9 stacks, deal +30% to all targets instead.')),'指令之意'),
    ('指令执行','Execute the Prescript',lines(
        at('回合结束时','结算本回合的指令。','Resolve this turn’s Prescript.'),
        at('指令完成时','恢复2点理智值，获得3层@886154。','Recover 2 SAN and gain 3 @886154.'),
        at('指令未完成时','获得8层@97264019。持有9层@886154或本回合持有@886168时免除。',
           'Gain 8 @97264019 unless you have 9 @886154 or this turn’s order is @886168.')),'指令执行'),
    ('神谕终端【双蛇杖】','Oracle Terminal [Caduceus]',lines(
        pair('速度+25。','Speed +25.'),draw,preference(97264019),
        pair('每种武器首次抽到时获得1层@886156。','Gain 1 @886156 the first time each weapon is drawn.'),
        at('回合开始时','@886156达到9层时解锁Furioso系列技能。','At 9 @886156, unlock a Furioso skill.'),
        staff_dodge,
        at('闪避成功时','触发普通反击时，从9种武器中等概率抽取1种，向攻击者发动1段攻击。',
           'For a standard counter, draw 1 of 9 weapons with equal probability and deal 1 hit to the attacker.'),
        at('攻击后','使用Furioso系列技能后清空@886156并重置抽取记录，本场首次使用后获得@886158。',
           'After a Furioso attack, clear @886156 and reset weapon draws. Gain @886158 after the first such attack this battle.'),
        weapon_list),'神谕终端【双蛇杖】'),
    ('神谕代行者/解放','Proxy of the Oracle / Unlock',lines(
        at('回合开始时','按解放阶段恢复1／2／3点理智值，并获得相同层数的@97264006和@97264012。',
           'Recover 1/2/3 SAN based on your Unlock stage and gain that many stacks of @97264006 and @97264012.'),
        at('回合结束时','@886154达到3／6／9层时，分别获得@886163、@886164或@886165。',
           'At 3/6/9 @886154, gain @886163, @886164 or @886165 respectively.')),'解放'),
    ('指令成瘾','Prescript Addiction',lines(
        pair('持有@886152时生效。','Active while you have @886152.'),
        pair('本场战斗中，Furioso-Replica转为Furioso[Crescendo]。生命值不高于上限的40%时，转为Furioso [Lacrimosa-Crescendo]。',
             'For the rest of battle, Furioso-Replica becomes Furioso[Crescendo]. At 40% max HP or less, it becomes Furioso [Lacrimosa-Crescendo].'),
        at('回合开始时','若Furioso系列技能尚未就绪，计数+1。计数达到3时，将@886156补至9层。',
           'If no Furioso skill is ready, increase the counter by 1. At 3, fill @886156 to 9 stacks.'),
        pair('Furioso系列技能就绪时，计数归0。若未持有@886157，获得该状态1层和5层@97264019。',
             'When a Furioso skill is ready, reset the counter to 0. If you lack @886157, gain 1 stack of it and 5 @97264019.')),None),
    ('神谕终端-双蛇杖','Oracle Terminal - Caduceus',at('里恩专属','已装备神谕终端-双蛇杖。','Oracle Terminal - Caduceus equipped.'),None),
    ('','',('',''),None), # 886148 留给旧存档反序列化。
    ('心——里恩','Heart——Rien',lines(
        at('获得时','获得@886152时，同时获得@886158。','On gaining @886152, also gain @886158.'),
        at('战斗开始时','若已持有@886152，获得@886158。','If you already have @886152, gain @886158.'),
        at('攻击后','本场战斗首次使用Furioso系列技能后，获得@886158。','Gain @886158 after your first Furioso attack this battle.'),
        at('战斗结束时','移除@886158。','Remove @886158.')),None)
]

reunion=quote(lines(
    pair('所有检定获得1颗奖励骰。','Gain 1 bonus die on all checks.'),
    at('受到致命伤害时','保留1点生命值，本回合内免疫后续伤害（每场战斗至多1次）。',
       'Survive with 1 HP and prevent further damage this turn (1 use per battle).'),
    at('战斗结束时','若本场触发过保命，移除自身的重伤。','If you survived a lethal hit this way, remove Severe Wound.')),
    ('“再”并不是“再见”的“再”；“再”更不是“再见”的“再”','The “again” in “we meet again” isn’t the “again” in “until we meet again.” It never was.'))
