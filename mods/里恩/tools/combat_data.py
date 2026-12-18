"""在 build_partner.ps1 的独立构建目录生成 ES3 表，保留伙伴基础模型和纹理。"""
from pathlib import Path
import sys,json,re,shutil,base64,hashlib
root=Path(__file__).resolve().parents[1]
assets=root/'resource/战斗'
project=Path(sys.argv[1]).resolve()
if not project.is_relative_to((root/'temp').resolve()): raise ValueError('仅在本模组临时构建目录运行')
config=Path('Assets/Resources/Config')
dest=project/config
ref=root.parent/'boss战 瓦伦希娜/Project_Depersonal'/config
names={}
def read(p):
    return json.loads(re.sub(r'(?m)^(\s*)(\d+):',r'\1"\2":',p.read_text('utf-8-sig')))
def save(p,v):
    p.parent.mkdir(exist_ok=True,parents=True)
    content=json.dumps(v,indent=2,ensure_ascii=False)+'\n'
    # 游戏 ES3 也将中文弯双引号当作字符串分隔符。内嵌本地化表由 Newtonsoft 读取，保留 Wiki 原文。
    if p.suffix=='.txt':content=content.translate(str.maketrans('“”','「」'))
    p.write_text(re.sub(r'(?m)^(\s*)"(\d+)":',r'\1\2:',content),encoding='utf-8')
def table(t,id):return read(ref/f'Game/{t}/{id}.txt')
def make(t,id,v):
    save(dest/f'Game/{t}/{id}.txt',v)
def text(v,key='',en=''):
    if key:names[key]=[v,en or v]
    return dict(TarKey='rien.partner.'+key if key else '',SheetKey='',InputText=v,Characteristic=None)
def obj(d):return d['Data']['value']
def local(id,f,v,en=''):return text(v,str(id)+'.'+f,en)
def art(d,k,idx,icon,folder):
    d[k]='UI/Textures/Icon/'+folder+'/'+icon
    d[k+'Reference']={'ReferenceType':idx,'Key':icon}
def links(s):return list(dict.fromkeys(int(k) for k in re.findall(r'\[\[buff:(\d+)\]\]',s)))
from rien_markup import timing,status_colors,staff_dodge
# 这些状态在特质页点击下划线查看。技能、装备仍使用原生的说明链接。
popup_ids={*range(886163,886170),*range(886171,886180)}
def annotate(s):
    for title,key in labels:
        color='DCA56A' if 886171<=key<=886179 else status_colors.get(title,'79DFFF')
        s=s.replace('['+title+']',f'[[buff:{key}]]<color=#{color}>{title}</color>')
    for tag,color in timing.items():
        s=s.replace('['+tag+']',f'<color=#{color}>[{tag}]</color>')
    return s
def detail(d,id,f,s):
    d[f]=local(id,f,annotate(s))
    d['BuffsLink']=[k for k in links(d[f]['InputText']) if not (f=='Localization_Des' and k in popup_ids)]
profile=read(root/'resource/伙伴.json')
names.update(profile['text'])
flavors=read(assets/'原文.json')
buffs=[
('遮盖伤口的假面','BurningWoundRien_Mask',1,1,'不可驱散。受到的所有伤害-25%。\n[回合开始时] 获得2层[攻击等级提升]和2层[防御等级降低]。'),
('灼烧着的伤口','BurningWoundRien',1,1,'不可驱散。受到的所有伤害-40%。以自身为目标的行动获得1颗惩罚骰。\n[获得时] 所有人类敌人进行一次理智检定，失败则陷入<color=#D196C7>恐慌</color>。\n[回合开始时] 获得6层[攻击等级提升]和6层[防御等级降低]。\n[回合开始时] 获得1层[流血]和1层[燃烧]。这两种状态每次各造成1点伤害，且不会致死。'),
('食指的指令对象','IndexPrescriptTargetToPersonality',1,1,'攻击属于食指的敌人时，伤害骰-1d2。受到来自食指敌人的伤害+10%。\n[对抗时] 若对方属于食指，自身判定成功区间-10。\n[回合结束时] 移除。'),
('指令加护','BlessingOfIndexPrescriptAlly',9,1,'[回合开始时] 每3层获得1层[攻击等级提升]。\n[战斗结束时] 清空所有层数。'),
('业','KarmaOfIndexAlly',100,2,'[回合开始时] 每10层获得1层[防御等级降低]，每20层获得1层[易损]。\n[战斗结束时] 移除。'),
('代行【赫尔墨斯】','StackRienSpecialSkill',9,1,'每种武器首次抽到时获得1层。至多9层，可跨战斗保留。\n[回合开始时] 达到9层时解锁<color=#F9CA75>Furioso</color>。\n[攻击后] 若使用<color=#F9CA75>Furioso</color>，清空所有层数并重置武器记录。'),
('指令成瘾','BlackNightmare',0,1,'速度+50，自身速度不会低于200。\n本回合内，每次施加的[沉沦]层数+1。\n<color=#F9CA75>Furioso</color>造成的伤害+30%，该技能每次施加[沉沦]时再额外施加2层。\n[攻击后] 若使用<color=#F9CA75>Furioso</color>，移除本效果。'),
('心-里恩','Sin_Default',1,1,'速度+50。通过技能获得的[呼吸法]层数+1。\n[回合开始时] 每损失生命值上限的10%，获得1层[攻击强化]（至多5层）。每损失生命值上限的20%，获得1层[强壮]（至多4层）。\n[攻击前] 自身理智值每高于目标2点，造成的伤害+1%（至多+30%）。无理智值的目标按0点计算。\n[战斗结束时] 移除。'),
('强壮','Enhancement',0,1,'每层斗殴、力量和对抗成功区间+5，伤害加值 DB+1。回合计数时移除。'),
('沉沦','Sinking',0,2,'[受到攻击时] 按受击前的层数结算，数值向上取整。\n· 1～10层时，理智损失为层数的1/4，消耗1层。\n· 超过10层时，理智损失为层数的1/3，消耗3层。\n[无理智系统时] 改为受到等量伤害。\n[战斗结束时] 移除。'),
('易损','Vulnerable',0,2,'每层受到的伤害+10%。[回合结束时] 移除。'),
('望','Blandishment_Shin',3,1,'本次Furioso对抗每层获得1颗奖励骰，武器伤害骰+1。'),
('解放I','UnlockBuff_1',1,1,'[回合开始时] 恢复1点理智值，获得1层[攻击等级提升]和1层[防御等级提升]。\n[战斗结束时] 移除。'),
('解放II','UnlockBuff_2',1,1,'[回合开始时] 恢复2点理智值，获得2层[攻击等级提升]和2层[防御等级提升]。\n[战斗结束时] 移除。'),
('解放III','UnlockBuff_3',1,1,'[回合开始时] 恢复3点理智值，获得3层[攻击等级提升]和3层[防御等级提升]。\n[战斗结束时] 移除。'),
('指令【终端】I','IndexPrescript_Base_2nd',1,1,'使用带有[指令的印记]的技能。\n[指令完成时] 获得[解放I]。'),
('指令【终端】II','IndexPrescript_Base_2nd',1,1,'使用带有[指令的印记]的技能命中[食指的指令对象]。\n[指令完成时] 获得[解放II]。'),
('指令【终端】III','IndexPrescript_Base_2nd',1,1,'使用任一<color=#F9CA75>Furioso</color>技能。\n[指令完成时] 获得[解放III]。\n[指令未完成时] 不获得[业]。'),
('指令【终端】IV','IndexPrescript_Base_2nd',1,1,'清剿所有敌人。\n[指令完成时] 恢复1d4点理智值。'),
]
shared={886155:97264019,886159:97264015,886160:97264016,886161:97264017,886162:97264018}
labels=[(a[0],shared.get(886151+i,886151+i))for i,a in enumerate(buffs)]+[(s,97264000+i)for i,s in enumerate(['','','','','攻击强化','守护','攻击等级提升','迅捷','束缚','威力降低','呼吸法','攻击等级降低','防御等级提升','防御等级降低','威力提升']) if s]+[('燃烧',104),('流血',103)]
def flavor_text(lines,sep='\n'):
    return '<color=#B48559><i>'+sep.join(lines)+'</i></color>' if lines else ''
def flavor_suffix(title):
    quote=flavors.get('状态.'+title,[])
    return '\n'+flavor_text(quote) if quote else ''
for i,(title,key,cap,kind,desc) in enumerate(buffs,886151):
    if i in shared:continue
    keyName='里恩的假面' if i==886151 else '指令' if i in range(886166,886170) else title
    if i in range(886166,886170):desc+='\n期限为下一条指令到来之前。'
    desc+=flavor_suffix(keyName)
    record=table('Buff',885331)
    d=obj(record)
    d.update(Id=i,MaxLayer=cap,BuffEffectType=kind,Name=local(i,'Name',title),Des=local(i,'Des',annotate(desc)),IsDeathClear=i not in (886151,886152,886156),Events=[],Arrts=[])
    art(d,'IconPath',1007,'rien_buff_'+str(i),'Buff')
    make('Buff',i,record)
gear=[
('神谕终端-双蛇杖',885313,'神话装备。不可缴械或出售。\n[装备时] 斗殴+10，最大生命值+5。\n[攻击前] 自身[呼吸法]与目标[沉沦]每合计1层，造成的伤害+2.5%（至多+25%）。\n[受到攻击时] 自身[呼吸法]与攻击者[沉沦]每合计1层，受到的伤害-5%（至多-50%）。\n[被闪避时] 不触发普通闪避反击。预知的「解兔」仍可发动。\n其他角色仅可装备在「其他」栏。\n[里恩专属] 视为双手武器，自动装备，不可卸下。装备后激活同名特质。伤害骰由每段抽取的武器决定。'),
('遮盖伤口的假面',885313,'[里恩专属] 自动装备，不可卸下。\n[装备时] 获得[遮盖伤口的假面]。\n战斗中生命值不高于上限的60%时，本回合内不再损失生命值。\n[下回合开始时] 假面转为[灼烧着的伤口]。\n[战斗结束时] 若生命值高于上限的60%，恢复假面。'),
('指令终端',885313,'[装备时] 斗殴+5。\n[回合开始时] 恢复1点生命值（屋顶战的敌方里恩除外）。\n[击杀时] 若目标为[食指的指令对象]，下回合获得2层[威力提升]。'),
('特制西装',885313,'[装备时] 最大生命值+4，<color=#AAC4D2>护甲</color>+1。'),
('指令的庇护',885313,'[装备时] <color=#AAC4D2>护甲</color>+1。\n[受到攻击时] 若攻击者为[食指的指令对象]，受到的伤害-25%。'),
('万能工具',885313,'[装备时] 所有检定获得1颗奖励骰。'),
('骰子',885316,'[里恩专属] 装备后可使用全部9招普通技能。卸下后恢复随机抽取。'),
('指令终端——限制',885314,'[装备时] 自身造成的伤害-90%。\n[使用时] 消耗1层充能，恢复全部生命值。战斗中也可使用。')]
# 同一件装备根据自身状态显示名称、图标和说明，两种形态共用状态链接。
local(886112,'WoundDes',annotate('[里恩专属] 自动装备，不可卸下。\n[装备时] 获得[灼烧着的伤口]。\n[战斗结束时] 若生命值高于上限的60%，恢复为[遮盖伤口的假面]。'))
staff_lore=flavor_text(flavors['神谕终端【双蛇杖】'][-1:])
for i,(title,sample,desc) in enumerate(gear+[gear[0]],886111):
    alt=i==886119
    record=table('Item',885310 if alt else sample);d=obj(record)
    d.update(ItemId=i,UniqueKey='rien_'+str(i),ItemName=local(i,'Name',title),ItemDes=text(''),Price=0,MythicalId=886111 if i in (886111,886119) else 0,IsCantDisboard=alt,IsBindCharacter=False)
    if d['MythicalId']:
        d['ItemAttrValue']=[3,6]
        d['ItemDes']=local(i,'ItemDes',staff_lore)
    art(d,'IconPath',1004,'rien_'+str(111 if alt else i-886000),'Item')
    detail(d,i,'ItemEffectDes',desc)
    e=d['EquipmentConfigData'];e.update(OverrideDesc=d['ItemEffectDes'],InfoDatas=[],Arrts=[],ConfirmEquipDesc=text(''))
    if alt:
        e.update(DoubleWeapon=True,Skills=[])
        # 保留原生武器读取所需的 Damage 对象，清空样板的 1D8。逐段伤害在 RienActions.Hit 决定。
        e['Damage'].update(Value='',DB_Bonus=0)
    if i==886111:e['EquipType']=0
    if i in (886112,886114):e['EquipType']=1 if i==886112 else 2
    if i==886112:d['IsCantDisboard']=True
    if i in (886111,886119,886114):
        e['InfoDatas']=obj(table('Item',885312))['EquipmentConfigData']['InfoDatas']
        for event in e['InfoDatas']:event['BaseOptions'][0]['AddValue']='4' if i==886114 else '5'
    if i in (886111,886119,886113):
        bonus=obj(table('Item',885310))['EquipmentConfigData']['Arrts'][0]
        bonus['RoleSkill']['Value']='5' if i==886113 else '10'
        e['Arrts'].append(bonus)
    if i in (886114,886115):e['Arrts'].append(obj(table('Item',885313))['EquipmentConfigData']['Arrts'][0])
    if i==886118:
        e['ConfirmEquipDesc']=text('装备后，自身造成的伤害降低90%。确认装备？')
        d['ConfigData'][0]['OverrideDesc']=text('消耗1层充能，恢复全部生命值。')
        record=json.loads(json.dumps(record).replace('valenna_vodka_full_heal','rien.limit.fullheal'))
    make('Item',i,record)
record=table('MythicalItem',885315);d=obj(record)
# 投影小格和右侧卡片共用上栏。下栏只支持原生富文本，状态图标和详细说明保留在装备页。

myth_effect=('斗殴+10，最大生命值+5。\n'
             '自身<color=#EBC556FF>呼吸法</color>与对方<color=#68ADFFFF>沉沦</color>每合计1层，\n'
             '增伤2.5%，至多25%。\n'
             '减伤5%，至多50%。\n'
             '被闪避时不触发普通反击。\n'
             '里恩不可卸下，他人装「其他」栏。')
d.update(Index=886111,ItemId=886111,DefaultUnLock=False,Localization_Name=text(gear[0][0]),
         Localization_Des=local(886111,'MythDes',staff_lore),
         Localization_Effct=local(886111,'MythEffect',myth_effect))
for fld in ['Icon','ProjectionIcon']:art(d,fld,1005,'rien_staff','MythologicalObj')
make('MythicalItem',886111,json.loads(json.dumps(record).replace('885315','886111')))
weapons=[
 '手斧｜斗殴检定｜1d4\n[命中时] 获得2层[呼吸法]。',
 '锥｜敏捷＋斗殴联合检定｜1d4\n[命中时] 施加2层[沉沦]。',
 '手半剑｜斗殴检定｜1d6\n[攻击前] 伤害+5%。\n[命中时] 下回合获得3层[攻击等级提升]。',
 '刺剑｜敏捷＋斗殴联合检定｜1d6\n[攻击前] 伤害+5%。\n[命中时] 下回合对目标施加3层[防御等级降低]。',
 '锤子｜力量＋斗殴联合检定｜1d4\n[命中时] 使目标的混乱值前移5点。',
 '大剑｜力量＋斗殴联合检定｜1d8\n[攻击前] 伤害+10%。\n[命中时] 下回合对目标施加1层[易损]。',
 '长枪｜斗殴检定｜1d8\n[攻击前] 伤害+10%。\n[命中时] 移除目标2点<color=#AAC4D2>护甲</color>。',
 '鞭子｜敏捷＋斗殴联合检定｜1d8\n[攻击前] 伤害+10%。\n[命中时] 下回合对目标施加1层[威力降低]。',
 '镰刀｜敏捷＋斗殴联合检定｜1d10\n[攻击前] 伤害+20%。攻击骰照常投掷，至少成功，目标仍可闪避。\n[命中时] 必定暴击，即使没有[呼吸法]也能触发。']
weapon_titles=['用手斧将肋骨砍下时…', '用锥将肺贯穿时…', '用手半剑将肩膀击碎时…', '应该用刺剑在身体上开超过十个洞时…', '应该用锤子将后脑敲碎时…', '应该用大剑将躯干劈开时…', '应该用长枪刺穿一个20英寸的洞时…', '应该用鞭子抽落上万块肉时…', '应该用镰刀…像某人一般沿着空间斩裂时…']
for id,(title,desc) in enumerate(zip(weapon_titles,weapons),886171):
    record=table('Buff',885331);d=obj(record)
    d.update(Id=id,MaxLayer=1,Name=local(id,'Name',title),Des=local(id,'Des',annotate(desc)+flavor_suffix(title)),Events=[],Arrts=[])
    art(d,'IconPath',1007,'rien_buff_'+str(id),'Buff')
    labels.append((title,id))
    make('Buff',id,record)
traits=[
 ('食指父辈/仿造的一生',''),
 ('指令之意','[回合开始时] 根据解放阶段获得对应指令，并随机为2招技能附加[指令的印记]。\n未解放 → [指令【终端】I]\n[解放I] → [指令【终端】II]\n[解放II] → [指令【终端】III]\n[解放III] → [指令【终端】IV]\n随机指定1名敌人为[食指的指令对象]。普通攻击按所选目标出手。指令对象阵亡后重新指定。\n[攻击前] 每层[指令加护]使自身对[食指的指令对象]造成的伤害+2.5%（至多+20%）。达到9层时，改为对所有目标造成的伤害+30%。'),
 ('指令执行','[回合结束时] 每回合结算1次。\n[指令完成时] 恢复2点理智值，获得3层[指令加护]。\n[指令未完成时] 获得8层[业]。若已有9层[指令加护]或当前指令为[指令【终端】III]，则不获得[业]。'),
 ('神谕终端【双蛇杖】','速度+25。出招时一次掷完各段对抗骰。每段按抽到的武器与目标的闪避独立对抗，命中后投伤害骰。\n'+staff_dodge+'\n每种武器首次抽到时获得1层[代行【赫尔墨斯】]，未命中也计入。\n[反击时] 闪避成功触发反击时，从9种武器中等权抽取1种，向攻击者发动1段攻击。\n[回合开始时] 若[代行【赫尔墨斯】]达到9层，解锁<color=#F9CA75>Furioso</color>。\n[Furioso攻击后] 清空[代行【赫尔墨斯】]层数并重置武器记录。本场战斗首次使用后，获得[心-里恩]。\n'+'\n'.join('['+name+']' for name in weapon_titles)),
 ('神谕代行者/解放','[回合结束时] 根据[指令加护]层数获得解放。\n3层 → [解放I]\n6层 → [解放II]\n9层 → [解放III]\n[回合开始时] 根据解放阶段，恢复1／2／3点理智值，并获得对应层数的[攻击等级提升]和[防御等级提升]。'),
 ('指令成瘾','获得[灼烧着的伤口]后启用。\n[回合开始时] 每3回合获得1层[指令成瘾]，并将[代行【赫尔墨斯】]设为9层。每获得1层[指令成瘾]，获得5层[业]。\n本场战斗中，<color=#F9CA75>Furioso[Crescendo]</color>永久替换<color=#F9CA75>Furioso-Replica</color>。\n生命值不高于上限的40%时，本场战斗永久改为<color=#F9CA75>Furioso [Lacrimosa-Crescendo]</color>。'),
 ('神谕终端-双蛇杖','[里恩专属] 已装备神谕终端-双蛇杖。'),
 ('',''), # 886148 仅供旧存档反序列化，里恩初始化时移除。
 ('心——里恩','[获得时] 获得[灼烧着的伤口]时，获得[心-里恩]。\n[战斗开始时] 若已拥有[灼烧着的伤口]，获得[心-里恩]。\n[攻击后] 本场战斗首次使用任一<color=#F9CA75>Furioso</color>并结束攻击后，获得[心-里恩]。\n[战斗结束时] 移除[心-里恩]。')]
for id,(title,rules) in enumerate(traits,886141):
    record=table('Trait',885321);d=obj(record)
    flavor=flavors.get({886141:'食指父辈',886145:'解放'}.get(id,title),[])
    d.update(Id=id,Localization_Name=local(id,'title',title),CreateEvent=None,WakeEvent=None)
    detail(d,id,'Localization_Des','\n'.join(filter(None,[rules,flavor_text(flavor,'\n\n')])))
    make('Trait',id,record)
titles=['施加重量下压，破坏身体','立起刃端，刺入至核心','横置刀刃，如绝息般斩切','挥舞下压，令其倒伏于地','瞄准一点，使其内部震荡','压低刃轨，剥离残留','粉碎声音，踏平思维','刺入静寂的心，贯穿记忆','以淬炼锋利的秘技，斩落其形','Furioso-Replica','Furioso[Crescendo]','Furioso [Lacrimosa-Crescendo]']
segments=[
 ['[命中时] 下回合获得1层[攻击等级提升]。','[命中时] 施加1层[沉沦]。\n[命中时] 使目标的混乱值前移3点。'],
 ['[命中时] 施加1层[沉沦]。\n[暴击命中时] 额外施加1层[沉沦]。',
  '[命中时] 施加1层[沉沦]。\n[命中时] 下回合对目标施加2层[攻击等级降低]。',
  '[命中时] 施加1层[沉沦]。\n[暴击命中时] 获得1层[呼吸法]。'],
 ['[命中时] 获得1层[呼吸法]。\n[暴击命中时] 额外获得1层[呼吸法]。',
  '[命中时] 下回合获得1层[威力提升]。\n[命中时] 下回合对目标施加1层[威力降低]。']+
 ['[命中时] 施加1层[沉沦]。\n[暴击命中时] 额外施加1层[沉沦]。']*2]
hit_check='出招时一次掷完各段对抗骰，仅展示首次对抗。\n每段以抽到的武器与目标的闪避独立对抗，胜利才投伤害骰。\n失败仍计入抽取次数，继续下一段。\n所选目标阵亡后结束本次攻击。'
for ix,title in enumerate(titles):
    id=886121+ix;t=ix//3;k=ix%3
    record=table('BattleSkill',885301);d=obj(record)
    d.update(Id=id,Name=local(id,'Name',title),ShowPriority=30-ix)
    d['ShowCheck'][0]['SelfTraitFilter']['TraitFilter'][0]['TraitId']=886141
    for fld in ['BattleSkillIcon','CustomSkillElementIconPath']:
        icon='rien_skill_'+str(id-886000)
        d[fld]='UI/Textures/Icon/Skill/'+icon
        d['CustomSkillElementIconReference' if fld.endswith('Path') else fld+'Reference']['Key']=icon
    if t<3:
        cat=['打击','突刺','斩击'][k];pct=[10,15,25][t]
        mark=['对抗成功区间+10','武器伤害骰+1','造成的伤害+20%'][t]
        color=['#92D76B','#5785FF','#83DCFF'][t]
        desc=[f'<color={color}>{cat}偏好｜{t+2}段</color>　同类武器的抽取权重+15%。',hit_check,f'[指令的印记] {mark}。']
        if t==2:
            desc+=['[对抗时] 自身[呼吸法]与目标[沉沦]每合计1层，对抗成功区间+2（至多+20）。',
                   '[对抗胜利] 本次技能首次对抗胜利时，施加2层[沉沦]。']
        desc+=['[使用时] 获得2层[呼吸法]。','[使用时] 每层[业]使抽到偏好武器的概率降低1%（至多降低50%）。']
        if t==2:desc+=['[使用时] 自身[呼吸法]与目标[沉沦]合计不少于6层时，武器伤害骰+1。']
        desc+=[f'[攻击前] 武器符合偏好时，伤害+{pct}%。',f'[攻击前] 武器不符合偏好时，伤害-{pct}%。']
        desc+=['[[stage:'+['I','II','III','IV'][j]+']]　'+line for j,line in enumerate(segments[t])]
    else:
        rank=k+1
        desc=['<color=#F9CA75>广域乱射｜9段｜全体敌人</color>',
              '首段锁定[食指的指令对象]，其余各段从范围内随机选择1名敌人。',
              '出招时确定各段目标并掷完对抗骰，每名敌人只展示首次对抗。\n若某段目标已阵亡，轮到该段时另选存活敌人并暗骰对抗。',
              '每回合限装备1次。',
              '每段以抽到的武器与目标的闪避独立对抗，命中后投伤害骰。',
              '失败仍计入抽取次数，继续下一段。',
              '前8段从9种武器中等权抽取，可以重复。',
              '[指令的印记] 造成的伤害+10%。',
              '[战斗开始时] 本回合无法获得[代行【赫尔墨斯】]。',
              '[命中时] 随机触发以下一种效果。',
              '对目标施加1层[沉沦]。',
              '自身获得1层[呼吸法]。',
              f'[使用前] 理智值不为0且未陷入精神衰竭时，消耗{rank*3}点理智值，生成{rank}层[望]。',
              f'生成[望]后，对抗时获得{rank}颗奖励骰。',
              f'生成[望]后，武器伤害骰+{rank}。',
              f'[对抗时] 对抗成功区间+{rank*10}。',
              f'每20层[业]使该加成减少{rank}点。',
              f'[使用时] 获得{rank*3}层[呼吸法]。',
              f'[使用时] 自身[呼吸法]与目标[沉沦]每合计6层，武器伤害骰+1（至多+{[2,2,3][k]}）。',
              *[f'[攻击后] 下回合对范围内所有敌人施加3层[{status}]。' for status in ('燃烧','流血','束缚','易损')],
              '[[stage:IX]]　固定抽取镰刀。',
              '[对抗失败] 仍然命中，本段造成的伤害-80%。',
              '[命中时] 额外施加3层[沉沦]。',
              f'[暴击命中时] 伤害+{[90,120,180][k]}%。']
        # Enemy_All 的 MaxSelectCount 是选取全体的轮数。
        d['TargetSelectDatas'][0]['TargetType']=3
        d['MaxSelectCount']=1
    detail(d,id,'Description','\n'.join(desc))
    make('BattleSkill',id,record)
# 与卢西奥「以剑锋测量」一样，技艺槽指向自己，受击时才发起对抗。
id=886133
record=table('BattleSkill',885305);d=obj(record)
d.update(Id=id,Name=local(id,'Name','不足之处填补3次'))
d['ShowCheck'][0]['SelfTraitFilter']['TraitFilter'][0]['TraitId']=886141
for field in ('BattleSkillIcon','CustomSkillElementIcon'):
    d[field+('Path' if field.startswith('Custom') else '')]='UI/Textures/Icon/Skill/rien_skill_133'
    d[field+'Reference']['Key']='rien_skill_133'
detail(d,id,'Description','\n'.join([
    '<color=#E8B450>斗殴反击｜3段</color>',
    '[装备时] 其他伤害计算完成后，每个装备本技能的行动槽使最终伤害-5%。\n若此时伤害<color=#F9CA75>≥10</color>，改为每槽-10%。各槽减伤可叠加。',
    '[下令战斗时] 每个装备本技能的行动槽获得1层[守护]。',
    '[受到攻击时] 每个已装备的行动槽可反击1次。',
    '无法与「处置」对抗，不消耗反击次数。',
    '[对抗时] 以斗殴代替闪避，与攻击者对抗。',
    '[对抗胜利] 免受本次攻击。',
    '[对抗失败] 受击后仍可反击，反击伤害-80%。',
    '[反击时] 向攻击者发动3段攻击。',
    '每段从本次反击开始时尚未抽取的武器中随机抽取，允许重复。',
    '若已抽齐，从全部9种武器中随机抽取。',
    hit_check,
    '[回合结束时] 每个未触发的本技能行动槽获得3层[代行【赫尔墨斯】]。',
    '[回合结束时] 每个未触发的本技能行动槽获得10层[业]。']))
make('BattleSkill',id,record)
partner=dest/'Game/PartnerData/886101.txt'
d=read(partner);v=obj(d)
# 886147、886148 只留表供旧档加载，Prepare 会移除它们。
v['Specialist']['Ids']=[*range(886141,886147),886149]
v['CharacterSkillList']['Ids']=list(range(886121,886134))
v['MythicalItemList']=[dict(Grade=1,Index=886111)]
save(partner,d)
p=dest/'InternalConfigure.txt'
d=read(p);mapping=d['ResourceReferenceConfigure']['value']['ResourceMap']
for kind,folder in [(1004,'ItemIcon'),(1005,'MythologicalObj'),(1006,'SkillIcon'),(1007,'BuffIcon')]:
    dst=dest.parent/'Texture'/folder
    dst.mkdir(exist_ok=True,parents=True)
    group=mapping[str(kind)]=[]
    for png in sorted((assets/folder).glob('*.png')):
        if png.stem in {f"rien_buff_{key}" for key in shared}:continue
        shutil.copyfile(png,dst/png.name)
        group.append(dict(Key=png.stem,Path='Resources/Texture/'+folder+'/'+png.stem,Ext='.png'))
    if not group:raise RuntimeError(folder)
# 屋顶专用西装沿用外观和衣物栏，清空伙伴西装的体力、护甲效果。
record=read(dest/'Game/Item/886114.txt')
item=obj(record)
item.update(ItemId=886364,UniqueKey='rien_886364',IsCantDisboard=True)
detail(item,886364,'ItemEffectDes','[战斗开始时] 本场战斗中，其他伤害计算完成后，受到的伤害-5%。\n若此时伤害<color=#F9CA75>≥10</color>，改为-20%。与反击槽的减伤相加。')
item['EquipmentConfigData'].update(InfoDatas=[],Arrts=[],OverrideDesc=item['ItemEffectDes'])
make('Item',886364,record)
# 通关版使用独立物品和投影，切到里恩手中时保留同一个存档编号。
for source,i in ((886111,886361),(886119,886362)):
    record=read(dest/f'Game/Item/{source}.txt')
    item=obj(record)
    item.update(ItemId=i,UniqueKey=f'rien_{i}',MythicalId=886361,ItemName=local(i,'Name','遗落的神谕','The Forsaken Prescript'))
    body=gear[0][2].split('[里恩专属]')[0]+(
        '[里恩专属] 仅里恩可以将其作为双手武器装备。\n'
        '[战斗开始时] 对所有敌人施加5层[沉沦]，所有友方获得5层[呼吸法]。\n'
        '[攻击命中时] 对目标施加1层[沉沦]，自身获得1层[呼吸法]。两项每回合各至多3层，不计开场效果。')
    detail(item,i,'ItemEffectDes',body)
    item['EquipmentConfigData']['OverrideDesc']=item['ItemEffectDes']
    make('Item',i,record)
record=read(dest/'Game/MythicalItem/886111.txt')
m=obj(record)
# HallWorld._GetItemsList 按 ItemData.GetUniqueId() 找实物，投影 Index 仍用表号。
# 与 GameHelper.UniqueKeyToInt 一致。原生校验再以游戏程序集查询一次。
oracle_key=read(dest/'Game/Item/886361.txt')['Data']['value']['UniqueKey']
digest=hashlib.md5(base64.b64encode(oracle_key.encode('utf-8'))).digest()
oracle_item=int.from_bytes(digest[:4],'little',signed=True) or 886361
m.update(Index=886361,ItemId=oracle_item,DefaultUnLock=False,
         Localization_Name=local(886361,'MythName','遗落的神谕','The Forsaken Prescript'),
         Localization_Effct=local(886361,'MythEffect',
          '斗殴+10，最大体力+5。\n呼吸法与沉沦每层增伤2.5%、\n减伤5%，上限25%与50%。\n开战全敌沉沦、全友呼吸法各5层。\n命中各加1层，每回合各限3层。\n被闪避时不触发普通反击。\n装备在其他栏，里恩可作双手武器。'))
m['TriggerEven']['Opts'][0].update(ItemList=[oracle_item],_baseKey='886361')
make('MythicalItem',886361,record)
# 通用奖励骰随特质获取和移除，不随睡醒切换。探索参照原生特质 11010，战斗由 BeforeRoundStart 处理。
record=table('Trait',885203)
dice={key:dict(Type=0,ChangeAll=True,IsTemp=False,Value=1) for key in ('HeroAttribute','ExploreSkill','ExtraAttribute')}
effect={'__type':'MOD.TraitEvent.ChangeRoleValueDataOption,Assembly-CSharp','TargetType':1,'IsRemove':False,
        'Datas':[dict(IsTrackSource=True,ExDiceData=dice)]}
restore=dict(__type=effect['__type'],TargetType=1,IsRemove=False,
             Datas=[dict(IsTrackSource=False,RoleExAttr=dict(Type=attr,Value='1')) for attr in (101,102)])
explore=dict(TriggerType=0,RoleTriggerType=0,TimeTriggerType=2,NotTriggerCountAdd=True,Options=[
    dict(__type='MOD.TraitEvent.CheckOption,Assembly-CSharp',AnyReach=False,FailOpts=[],SuccessOpts=[restore],
         Checks=[dict(__type='MOD.TraitEvent.CurrentStateCheck,Assembly-CSharp',IsInBattle=False)])])
sleep=dict(__type='MOD.TraitEvent.ChangeMaxRoleValueDataOption,Assembly-CSharp',Attribute=0,Skill=0,
           ExtraAttr=102,ChangeByRatio=False,AddValue='20',IsRemove=False)
obj(record).update(Id=886363,CanRepeate=False,IsCanCreateGet=False,
    Localization_Name=local(886363,'title','SaiKai（再会）','SaiKai (Reunion)'),
    Localization_Des=local(886363,'desc',annotate('所有判定获得1颗奖励骰。\n[受到致命伤害时] 保留1点体力，本回合内免疫所有伤害。战斗结束时移除自身的重伤状态。每场战斗限1次。\n<color=#B48559><i>“再”并不是“再见”的“再”；“再”更不是“再见”的“再”</i></color>')),
    CreateEvent=dict(Localization_Functin=text(''),Inherent=[effect],Triggers=[]),
    WakeEvent=dict(Localization_Functin=local(886363,'wake','战斗和探索中，每回合恢复1点精神值和1点体力。',
        'Recover 1 SAN and 1 HP each round in combat and exploration.'),Inherent=[],Triggers=[explore]),
    SleepyEvent=dict(Localization_Functin=local(886363,'sleep','最大精神值+20。','Max SAN +20.'),Inherent=[sleep],Triggers=[]))
make('Trait',886363,record)
import roof_room
roof_room.build(dest,mapping,v,read,save,text,root)
save(p,d)
save(project.parent/'text.json',names)
# 正式版从旧版资源包读取其余本地化。修改以下条目时一并更新 resource/屋顶/战斗文本.json。
delta=['roof.'+str(i)+'.desc' for i in (886312,886343,886345,886346,886347,886355)]
delta+=['886144.Localization_Des']
delta+=['roof.886301.pull','roof.886301.auto','886363.wake','886363.sleep','886113.ItemEffectDes','886364.ItemEffectDes']
save(project.parent/'战斗文本.json',{k:names[k] for k in delta})
