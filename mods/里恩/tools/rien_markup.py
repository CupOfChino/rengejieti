"""双语行共用时机、状态名和图标。按《巴士风技能描述》在生成时展开。"""
import json,re
from pathlib import Path

root=Path(__file__).resolve().parents[1]
timing={}
def tags(color,**items):
    for name,en in items.items():
        timing[name]=(color,en)

tags('55D8EF',战斗开始时='Combat Start',回合开始时='Turn Start',回合结束时='Turn End',
     使用前='Before Use',使用时='On Use',装备时='On Equip',获得时='On Gain',下回合开始时='Next Turn Start',
     使用攻击技能时='On Attack Skill Use',第2阶段开始时='Phase 2 Start',下令战斗时='On Combat Order')
tags('79CAD7',对抗时='On Clash',检定时='On Check')
tags('FFA15E',攻击前='Before Attack',反击时='On Counter')
tags('A8E96D',对抗胜利='On Clash Win',命中时='On Hit',闪避成功时='On Evade',击杀时='On Kill',
     攻击后='After Attack',指令完成时='Prescript Fulfilled')
tags('B3F26E',暴击命中时='On Critical Hit')
tags('EE827B',对抗失败='On Clash Lose',受到攻击时='When Attacked',受到致命伤害时='On Lethal Damage',
     被闪避时='When Evaded',指令未完成时='Prescript Failed',生命值降至10点时='At 10 HP')
tags('BFA4EB',战斗结束时='Combat End')
tags('79DFFF',指令的印记='Prescript Mark')
tags('EBC556',里恩专属='Rien Only')

# 同名状态在屋顶使用不同编号，按编号着色，避免靠中文替换英文或误改风味。
statuses={}
def status(i,zh,en,color='79DFFF'):
    statuses[i]=(zh,en,color)

public=json.loads((root.parent/'巴士战斗框架/resource/status/localization.json').read_text('utf-8-sig'))
for color,keys in {
    'FFA15E':(1,3),'F35D50':(2,),'EABA6D':(4,6,14,15,21),'8CD6EB':(5,7,8,12,24,26,27,28),
    'EE827B':(9,11,13,17,22,23,25),'EBC556':(10,),'68ADFF':(16,),'F9CA75':(18,),
    'CBB1DD':(19,),'92D76B':(20,)
}.items():
    for k in keys:
        i=97264000+k
        name=public[f'bus97264.Buff.{i}.Name']
        status(i,name['zh'],name['en'],color)
status(103,'流血','Bleed','E76160')
status(104,'燃烧','Burn','F35D50')
status(101,'昏迷','Coma','D196C7')
status(128,'恐惧','Fear','D196C7')
status(886151,'遮盖伤口的假面','Mask Concealing the Wound','AAC4D2')
status(886152,'灼烧着的伤口','Burning Wound','E76160')
status(886153,'食指的指令对象','Target of the Index’s Prescript','62B9FF')
status(886154,'指令加护','Prescript’s Blessing')
status(886156,'代行【赫尔墨斯】','Proxy [Hermes]')
status(886157,'指令成瘾','Prescript Addiction','E76160')
status(886158,'心——里恩','Heart——Rien','F9CA75')
for j,n in enumerate(('I','II','III','IV')):
    if j<3:status(886163+j,'解放'+n,'Unlock '+n)
    for start in (886166,886350):status(start+j,'指令【终端】'+n,'Prescript [Terminal] '+n)
status(886310,'血缘【けつえん】','Blood Ties','EE827B')
status(886311,'连血缘【れんけつえん】','Interwoven Blood Ties','F35D50')
status(886312,'Malkuth的统治-不完全显现','Malkuth’s Dominion - Incomplete Manifestation','EBC556')
status(886313,'Gebura之刃','Blade of Gebura','E76160')
status(886314,'业【福尔图娜】','Karma [Fortuna]','CBB1DD')
status(886315,'指令【终端】-警告','Prescript [Terminal] - Warning','EE827B')
status(886316,'里恩的假面','Rien’s Mask','AAC4D2')
for new,base in ((886317,886152),(886318,886157),(886319,886156),(886357,886158)):
    status(new,*statuses[base])
status(886356,'伤害弱化','Damage Down','EE827B')

def label(i):
    return statuses[i][:2]

def icon(i,lang):
    row=statuses[i]
    return f'[[buff:{i}]]<color=#{row[2]}>{row[lang]}</color>'

def pair(zh,en):
    def render(s,k):
        return re.sub(r'@(\d+)',lambda m:icon(int(m[1]),k),s)
    return render(zh,0),render(en,1)

def at(tag,zh,en):
    color,english=timing[tag]
    return tuple(f'<color=#{color}>[{title}]</color> {s}' for title,s in zip((tag,english),pair(zh,en)))

def lines(*parts):
    return tuple('\n'.join(p[k] for p in parts if p and p[k]) for k in (0,1))

def quote(body,lore):
    if not lore:return body
    return tuple((s+'\n\n' if s else '')+f'<color=#B48559><i>{q}</i></color>' for s,q in zip(body,lore))

def links(s):
    return list(dict.fromkeys(map(int,re.findall(r'\[\[buff:(\d+)\]\]',s))))

# 伙伴特质的长清单使用 RienTraitLinks 下划线弹窗，避免固定右栏一次展开九种武器。
popup_ids={*range(886163,886170),*range(886171,886180)}
def detail(d,i,field,body,key,text):
    if links(body[0])!=links(body[1]):raise ValueError(f'{i} 双语链接或顺序不一致')
    d[field]=text(body[0],key,body[1])
    d['BuffsLink']=[n for n in links(body[0]) if not (886141<=i<=886149 and n in popup_ids)]

staff_dodge=at('使用攻击技能时','目标的闪避检定成功区间-10，目标每有1层@97264016，额外-2（至多额外-10）。',
               'Target’s Evade success range -10. For every 1 @97264016 on the target, reduce it by 2 more (up to 10 more).')
draw=pair('每段独立抽取武器并与目标的闪避对抗，未命中也计入抽取。',
          'Each hit draws a weapon and clashes with Evade independently. Misses still count as draws.')
def preference(karma):
    return pair(f'偏好武器的抽取权重+15%。每层@{karma}使抽到偏好武器的概率降低1%（至多降低50%）。',
                f'Preferred weapons have +15% draw weight. Each @{karma} reduces the chance of drawing one by 1% (up to 50%).')
