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
from rien_markup import detail as set_detail,quote,label,at
from rien_traits import buffs,traits,reunion
from rien_equipment import gear,item_lore,terminal,wound,myth_effect,lost_myth,lost,suit
from rien_lore import lore
from rien_skills import titles,skill_text

def detail(d,i,field,body):
    set_detail(d,i,field,body,f'{i}.{field}',text)

profile=read(root/'resource/伙伴.json')
names.update(profile['text'])
shared={886155,886159,886160,886161,886162}
for i,(cap,desc,story) in buffs.items():
    if story:desc=quote(desc,lore('状态.'+story))
    record=table('Buff',885331)
    d=obj(record)
    d.update(Id=i,MaxLayer=cap,BuffEffectType=1,Name=local(i,'Name',*label(i)),Des=local(i,'Des',*desc),
             IsDeathClear=i not in (886151,886152,886156),Events=[],Arrts=[])
    art(d,'IconPath',1007,'rien_buff_'+str(i),'Buff')
    make('Buff',i,record)

local(886112,'WoundDes',*wound)
staff_lore=quote(('',''),lore('神谕终端【双蛇杖】',1))
for i,(title,en,sample,desc) in enumerate(gear+[gear[0]],886111):
    alt=i==886119
    record=table('Item',885310 if alt else sample);d=obj(record)
    d.update(ItemId=i,UniqueKey='rien_'+str(i),ItemName=local(i,'Name',title,en),ItemDes=text(''),ItemAttrValue=[6],Price=0,MythicalId=886111 if i in (886111,886119) else 0,IsCantDisboard=alt,IsBindCharacter=False)
    if d['MythicalId']:
        d['ItemAttrValue']=[3,6]
        d['ItemDes']=local(i,'ItemDes',*staff_lore)
    elif i in item_lore:
        d['ItemDes']=local(i,'ItemDes',*quote(('',''),item_lore[i]))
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
        e['ConfirmEquipDesc']=local(i,'confirm','装备后，造成的伤害-90%。确认装备？','Deal 90% less damage while equipped. Equip?')
        d['ConfigData'][0]['OverrideDesc']=local(i,'use','消耗1层充能，恢复全部生命值。','Spend 1 charge to restore all HP.')
        record=json.loads(json.dumps(record).replace('valenna_vodka_full_heal','rien.limit.fullheal'))
    make('Item',i,record)
record=table('MythicalItem',885315);d=obj(record)
# 投影小格和右侧卡片共用上栏。下栏只支持原生富文本，状态图标和详细说明保留在装备页。

d.update(Index=886111,ItemId=886111,DefaultUnLock=False,Localization_Name=local(886111,'Name',*gear[0][:2]),
         Localization_Des=local(886111,'MythDes',*staff_lore),
         Localization_Effct=local(886111,'MythEffect',*myth_effect))
for fld in ['Icon','ProjectionIcon']:art(d,fld,1005,'rien_staff','MythologicalObj')
make('MythicalItem',886111,json.loads(json.dumps(record).replace('885315','886111')))
for id,(title,en,rules,story) in enumerate(traits,886141):
    record=table('Trait',885321);d=obj(record)
    d.update(Id=id,Localization_Name=local(id,'title',title,en),CreateEvent=None,WakeEvent=None)
    detail(d,id,'Localization_Des',quote(rules,lore(story)) if story else rules)
    make('Trait',id,record)
for ix,title in enumerate(titles[:12]):
    id=886121+ix
    record=table('BattleSkill',885301);d=obj(record)
    d.update(Id=id,Name=local(id,'Name',*title),ShowPriority=30-ix)
    d['ShowCheck'][0]['SelfTraitFilter']['TraitFilter'][0]['TraitId']=886141
    for fld in ['BattleSkillIcon','CustomSkillElementIconPath']:
        icon='rien_skill_'+str(id-886000)
        d[fld]='UI/Textures/Icon/Skill/'+icon
        d['CustomSkillElementIconReference' if fld.endswith('Path') else fld+'Reference']['Key']=icon
    if ix>=9:
        # Enemy_All 的 MaxSelectCount 是选取全体的轮数。
        d['TargetSelectDatas'][0]['TargetType']=3
        d['MaxSelectCount']=1
    detail(d,id,'Description',skill_text(ix))
    make('BattleSkill',id,record)
# 与卢西奥「以剑锋测量」一样，技艺槽指向自己，受击时才发起对抗。
id=886133
record=table('BattleSkill',885305);d=obj(record)
d.update(Id=id,Name=local(id,'Name',*titles[12]))
d['ShowCheck'][0]['SelfTraitFilter']['TraitFilter'][0]['TraitId']=886141
for field in ('BattleSkillIcon','CustomSkillElementIcon'):
    d[field+('Path' if field.startswith('Custom') else '')]='UI/Textures/Icon/Skill/rien_skill_133'
    d[field+'Reference']['Key']='rien_skill_133'
detail(d,id,'Description',skill_text(12))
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
detail(item,886364,'ItemEffectDes',suit)
item['EquipmentConfigData'].update(InfoDatas=[],Arrts=[],OverrideDesc=item['ItemEffectDes'])
make('Item',886364,record)
# 独立终端继承原版斗殴和图标。回血只判 886113，击杀增益两版共用。
record=read(dest/'Game/Item/886113.txt')
item=obj(record)
item.update(ItemId=886365,UniqueKey='rien_886365',IsCantDisboard=True)
detail(item,886365,'ItemEffectDes',terminal(True))
item['EquipmentConfigData']['OverrideDesc']=item['ItemEffectDes']
make('Item',886365,record)
# 通关版使用独立物品和投影，切到里恩手中时保留同一个存档编号。
for source,i in ((886111,886361),(886119,886362)):
    record=read(dest/f'Game/Item/{source}.txt')
    item=obj(record)
    item.update(ItemId=i,UniqueKey=f'rien_{i}',MythicalId=886361,ItemName=local(i,'Name','遗落的神谕','The Forsaken Prescript'))
    detail(item,i,'ItemEffectDes',lost)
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
         Localization_Effct=local(886361,'MythEffect',*lost_myth))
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
    Localization_Des=local(886363,'desc',*reunion),
    CreateEvent=dict(Localization_Functin=text(''),Inherent=[effect],Triggers=[]),
    WakeEvent=dict(Localization_Functin=local(886363,'wake',*at('回合开始时','战斗和探索中，恢复1点理智值和1点生命值。','Recover 1 SAN and 1 HP in combat and exploration.')),Inherent=[],Triggers=[explore]),
    SleepyEvent=dict(Localization_Functin=local(886363,'sleep','最大理智值+20。','Max SAN +20.'),Inherent=[sleep],Triggers=[]))
make('Trait',886363,record)
local(886335,'Name','森罗炎象','Forest for the Flames')
local(886335,'Description','锁定里恩｜无需检定\n下令战斗后与里恩展开最终对决。','Locks onto Rien | No check\nStart combat to face Rien in the final duel.')
import roof_room
roof_room.build(dest,mapping,v,read,save,text,root)
save(p,d)
save(project.parent/'text.json',names)
# 正式版旧素材包的词库可能更早。完整覆盖战斗键，保留伙伴档案和剧情标题的原来源。
save(project.parent/'战斗文本.json',{k:v for k,v in names.items()
    if k not in profile['text'] and k not in ('roof.title','roof.intro','roof.room','roof.desc')})
