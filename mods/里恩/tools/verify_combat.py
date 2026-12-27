from pathlib import Path
import json,math,re
root=Path(__file__).resolve().parents[1]
bus=root.parent/'巴士战斗框架'
cfg=Path('Project_Depersonal/Assets/Resources/Config/Game')
def read(file):
 return json.loads(re.sub(r'(?m)^(\s*)(-?\d+):',r'\1"\2":',file.read_text(encoding='utf-8-sig')))
def table(folder,key,mod=root):
 return read(mod/cfg/folder/f'{key}.txt')['Data']['value']
def count(folder,expected):
 assert {int(p.stem) for p in (root/cfg/folder).glob('886*.txt')}==set(expected),folder
for folder,keys in [('Item',range(886111,886120)),('Buff',[i for i in range(886151,886170) if i not in (886155,886159,886160,886161,886162)]+list(range(886171,886180))),('Trait',range(886141,886150)),('BattleSkill',range(886121,886134)),('MythicalItem',[886111])]:
 extra={'Item':[886361,886362,886364,886365],'MythicalItem':[886361],'Buff':[886180,*range(886310,886320),*range(886350,886354),886356,886357],'Trait':[*range(886340,886350),886354,886355,886363],'BattleSkill':[886134,*range(886321,886334)]}
 count(folder,[*keys,*extra.get(folder,[])])
profile=read(root/'resource/伙伴.json')
assert profile['text']['profession'][0]=='神谕代行者'
assert table('PartnerData',886101)['CustomTags']==['神谕代行者','手指','食指','蜘蛛巢']
assert table('PartnerData',886101)['CharacterSkillList']['Ids']==list(range(886121,886134))
registered=set()
for mod in [bus,root]:
 icons=read(mod/cfg.parent/'InternalConfigure.txt')['ResourceReferenceConfigure']['value']['ResourceMap']['1007']
 assert len({i['Key'] for i in icons})==len(icons)
 for p in (mod/cfg/'Buff').glob('*.txt'):
    b=read(p)['Data']['value']
    assert b['Id']==int(p.stem) and b['Id'] not in registered
    registered.add(b['Id'])
    assert b['IconPathReference']['Key'] in {i['Key']for i in icons},p
assert set(range(97264001,97264029))<=registered
sinking=table('Buff',97264016,bus)['Des']
locales=read(bus/'resource/status/localization.json')[sinking['TarKey']]
assert locales['zh']==sinking['InputText']
for lang in ('zh','en'):
 lines=locales[lang].splitlines()
 assert not any(re.match(r'^\s*[·•-]',line) for line in lines),lang
 assert len(lines)==5 and '1/4' in lines[1] and '1/3' in lines[2],lang
texts='\n'.join(json.dumps(read(f),ensure_ascii=False) for mod in [root,bus] for f in (mod/cfg).rglob('*.txt'))
assert not set(map(int,re.findall(r'\[\[buff:(\d+)\]\]',texts)))-registered-{101,103,104,128}
from verify_text import verify as verify_text
verify_text()
for i,roman in enumerate(['I','II','III','IV']):
 b=table('Buff',886166+i)
 assert b['Name']['InputText']=='指令【终端】'+roman
 desc=b['Des']['InputText']
 assert desc.count('期限为下一条指令到来之前。')==1
 assert desc.index('期限为下一条指令到来之前。')<desc.index('<color=#B48559><i>')
 assert (root/'resource/战斗/BuffIcon'/f'rien_buff_{886166+i}.png').read_bytes()==(root/'resource/战斗/BuffIcon/rien_buff_886166.png').read_bytes()
assert '<color=#BFA4EB>[回合结束时]' not in texts
assert len({(root/'resource/战斗/BuffIcon'/f'rien_buff_{i}.png').read_bytes() for i in range(886163,886166)})==3
assert (bus/'Project_Depersonal/Assets/Resources/Texture/BuffIcon/bus97264_strong.png').read_bytes()==(root/'resource/战斗/BuffIcon/rien_buff_886159.png').read_bytes()
# 括号、图标与颜色应同时落入 ES3 表。共享状态的风味由框架负责，本脚本仍核对其原文。
flavors=read(root/'resource/战斗/原文.json')
for k,quotes in flavors.items():
 for quote in quotes:
    assert json.dumps(quote.translate(str.maketrans('“”','「」')),ensure_ascii=False)[1:-1] in texts,k
assert not re.search('[“”]',texts)
# 特质面板按状态编号定位正文与详情。只有武器、指令及解放不列在右栏。
popup_ids={*range(886163,886170),*range(886171,886180)}
all_ids=set()
link=re.compile(r'\[\[buff:(\d+)\]\]<color=#[0-9A-Fa-f]{6}>([^<]+)</color>')
for i in range(886141,886150):
 trait=table('Trait',i)
 body=trait['Localization_Des']['InputText']
 pairs=link.findall(body)
 ids=list(dict.fromkeys(int(key) for key,_ in pairs))
 assert len(pairs)==body.count('[[buff:'),i
 assert trait['BuffsLink']==[k for k in ids if k not in popup_ids],(i,ids,trait['BuffsLink'])
 for key,name in pairs:
    n=int(key)
    if n in registered:
        canonical=table('Buff',n,bus if n>=97264000 else root)['Name']['InputText']
        assert canonical==name,(i,n,name,canonical)
    else:assert (n,name) in {(103,'流血'),(104,'燃烧')},(i,key,name)
 all_ids.update(ids)
assert popup_ids<=all_ids,popup_ids-all_ids
assert table('Trait',886141)['Localization_Name']['InputText']=='食指父辈/仿造的一生'
active_traits=table('PartnerData',886101)['Specialist']['Ids']
assert active_traits==[*range(886141,886147),886149]
for i in active_traits:
 trait=table('Trait',i)
 for field in ('Localization_Name','Localization_Des'):
    assert trait[field]['InputText'].strip() and not trait[field]['InputText'].startswith('rien.partner.'),(i,field)
for i in (886147,886148):
 trait=table('Trait',i)
 assert not any(trait.get(k) for k in ('CreateEvent','WakeEvent','SleepyEvent','BuffsLink')),i
legacy=table('Trait',886148)
assert not legacy['Localization_Name']['InputText'] and not legacy['Localization_Des']['InputText']
assert not legacy['BuffsLink'] and not legacy['CreateEvent'] and not legacy['WakeEvent']
heart=table('Trait',886149)
assert heart['Localization_Name']['InputText']=='心——里恩'
assert heart['BuffsLink']==[886152,886158] and heart['CreateEvent'] is None and heart['WakeEvent'] is None
assert all(word in heart['Localization_Des']['InputText'] for word in ('[获得时]','[战斗开始时]','灼烧着的伤口','[攻击后]','首次','Furioso','[战斗结束时]'))
assert {'食指','神谕代行者'}<=set(table('PartnerData',886101)['CustomTags'])
assert all(w in table('Buff',886153)['Des']['InputText'] for w in ('每段伤害减少1d2点','受到来自食指成员的伤害+10%。','[对抗时]','与食指成员对抗时','自身检定成功区间-10'))
heart_buff=table('Buff',886158)
assert heart_buff['MaxLayer']==1
heart_desc=re.sub(r'\[\[buff:\d+\]\]|<[^>]+>', '', heart_buff['Des']['InputText'])
assert all(w in heart_desc for w in ('10%，获得1层攻击强化（至多5层）','20%，获得1层强壮（至多4层）','每高于目标2点','至多+30%'))

# 单独校验里恩状态、特质和投影中的风味，避免一处保留原文掩盖其他位置漏色或漏段。
def check_quote(body,quotes,sep='\n'):
 plain=sep.join(quotes).translate(str.maketrans('“”','「」'))
 assert '<color=#B48559><i>'+plain+'</i></color>' in body,plain
for i in range(886141,886147):
 t=table('Trait',i)
 key={886141:'食指父辈',886145:'解放'}.get(i,t['Localization_Name']['InputText'])
 if key in flavors:check_quote(t['Localization_Des']['InputText'],flavors[key],'\n\n')
for i in sorted(k for k in registered if 886151<=k<=886179):
 b=table('Buff',i)
 key='里恩的假面' if i==886151 else '指令' if 886166<=i<=886169 else b['Name']['InputText']
 if '状态.'+key in flavors:check_quote(b['Des']['InputText'],flavors['状态.'+key])
staff,held=(table('Item',i) for i in (886111,886119))
for item in (staff,held):
 assert all(w in item['ItemEffectDes']['InputText'] for w in ('造成的伤害+2.5%（至多+25%）','受到的伤害-5%（至多-50%）'))
 check_quote(item['ItemDes']['InputText'],flavors['神谕终端【双蛇杖】'][-1:])
for key,rate in ((886151,25),(886152,40)):
 desc=table('Buff',key)['Des']['InputText']
 assert f'受到的所有伤害-{rate}%' in desc and '护甲' not in desc and '-50%' not in desc
other,hand=(d['EquipmentConfigData'] for d in (staff,held))
assert staff['ItemType']==3 and other['EquipType']==0 and not staff['IsCantDisboard']
assert held['ItemType']==2 and held['IsCantDisboard'] and hand['DoubleWeapon'] and not hand['Skills']
assert hand['Damage']['Value']=='' and hand['Damage']['DB_Bonus']==0
assert staff['MythicalId']==held['MythicalId']==886111
assert all(other[k]==hand[k] for k in ('Arrts','InfoDatas'))
assert all('「其他」栏' in d['ItemEffectDes']['InputText'] for d in (staff,held))
mask=table('Item',886112)
assert mask['IsCantDisboard'] and mask['EquipmentConfigData']['EquipType']==1
assert table('Item',886114)['EquipmentConfigData']['EquipType']==2
myth=table('MythicalItem',886111)
check_quote(myth['Localization_Des']['InputText'],['由通过电波传达指令的都市之神赫尔墨斯所赐的最强的武器，同时也是诅咒。'])
effect=myth['Localization_Effct']['InputText']
assert '[[buff:' not in effect and all(k in effect for k in ('斗殴+10','生命值上限+5','呼吸法','沉沦','增伤2.5%，至多25%。','减伤5%，至多50%。','不可卸下'))
assert len(effect.splitlines())<=6 and all(len(re.sub(r'<[^>]+>','',line))<=17 for line in effect.splitlines())
print(f'通过 9 项特质、{len(all_ids)} 种状态链接、心的获得提示、假面锁定、头身槽、原文配色和神话投影检查。')
oracle=table('Trait',886144)['Localization_Des']['InputText']
assert all(w in oracle for w in ('闪避成功','等概率抽取1种','向攻击者发动1段攻击','每段独立抽取武器','抽取权重+15%','未命中也计入'))
assert all(w in table('Buff',886179)['Des']['InputText'] for w in ('[检定时]','至少成功','目标仍可闪避','必定暴击'))
wound=re.sub('<[^>]+>|\\[\\[buff:\\d+\\]\\]','',table('Buff',886152)['Des']['InputText'])
assert '获得6层攻击等级提升和6层防御等级降低' in wound and '所有伤害-40%' in wound
assert '自身速度不低于200' in table('Buff',886157)['Des']['InputText']
icons=set()
for n in range(12):
 s=table('BattleSkill',886121+n)
 icons.add(s['BattleSkillIconReference']['Key'])
 desc=s['Description']['InputText']
 assert not any(w in desc for w in ('独立对抗','投伤害骰','继续下一段','抽取权重','暗骰')),n
 assert s['NeedDice'] and not any(s[k] for k in ('NeedDamage','UseWeaponAttackEffectType','UseWeaponDiceConfig','UseCustomAttackEffectType','IgnoreSelfDice','IgnoreTargetDice')),n
 assert s['DiceType']==s['DiceCheckType']==1 and s['ActionType']==1,n
 attack,dodge=(s['DiceConfig'][side+'DiceData'] for side in ('Self','Target'))
 assert (attack['CheckType'],attack['Skill'],attack['TargetType'],attack['TargetResult'])==(1,101,0,2),n
 assert (dodge['CheckType'],dodge['ExtraAttr'],dodge['TargetType'],dodge['TargetResult'])==(3,118,1,4),n
 # 同一段的不同条件与效果单列，分行后不能重画硬币。
 plain=re.sub('<[^>]*>','',desc)
 assert all(row.count('。')<=1 and row.count('时]')<=1 for row in plain[plain.index('[[stage:'):].splitlines()),n
 if n<9:
    assert '仍然命中' not in plain
    pct=(10,15,25)[n//3]
    assert plain.count('[攻击前]')==1 and plain.count('[使用时]')==(2 if n>=6 else 1)
    assert f'本段伤害+{pct}%，否则本段伤害-{pct}%' in plain
    assert plain.count('[[stage:')==n//3+2
    second=plain.split('[[stage:II]]')[1].split('[[stage:')[0]
    assert second.count('[命中时]')==2,n
 if n>=9:
    assert '首段锁定' in plain and '首段必定命中' not in plain and '其余各段' in plain
    assert plain.count('[攻击后]')==1 and plain.count('[使用时]')==2
    assert '燃烧、流血、束缚和易损各3层' in re.sub(r'\[\[buff:\d+\]\]','',plain)
    assert s['MaxSelectCount']==1 and s['TargetSelectDatas'][0]['TargetType']==3
    assert not re.search(r'(?m)^\s*[-－]',plain) and '全体敌人' in plain
    assert '每回合至多装备1次' in plain
    assert '[对抗失败] 仍然命中，本段伤害-80%' in plain.split('[[stage:IX]]')[1]
    assert '大成功' not in plain and '困难成功' not in plain
counter=table('BattleSkill',886133)
assert counter['ActionType']==2 and counter['TargetSelectDatas'][0]['TargetType']==1 and not counter['NeedDice']
assert counter['ShowCheck'][0]['SelfTraitFilter']['TraitFilter'][0]['TraitId']==886141
assert all(w in counter['Description']['InputText'] for w in ('反击','允许重复','-80%','-5%','-10%','[回合开始时]</color> 每个反击槽使自身获得1层','[[buff:97264005]]','10层','3层','无法对抗的必中攻击','不消耗反击次数','以斗殴代替闪避'))
icons.add(counter['BattleSkillIconReference']['Key'])
assert len(icons)==13
# 1347 戴面具，1348 摘面具。特别防止共用动作目录中的背身上抡被旧工程覆盖。
pose_dir=root/'Assets/Resources/Texture/RoleModel/里恩武器动作预览'
forms=read(root/'tools/pose-forms.json')
for name,row in forms.items():
 assert row['mask']!=row['open'] and row['base'] in ('mask','open'),name
 assert all((root/'resource/sd'/row[k]).is_file() for k in ('mask','open')),name
 if not any(k in row for k in ('pad','chain','opacity')):
    assert (pose_dir/name).read_bytes()==(root/'resource/sd'/row[row['base']]).read_bytes(),name
hammer=(root/'resource/sd/共用动作/05 锤子/skill3_14,15_#7676.png').read_bytes()
for prefix in ('b2','b9'):
 files=list(pose_dir.glob('rien_'+prefix+'_mask_over_*.png'))
 assert files and all(p.read_bytes()==hammer for p in files),prefix
directory=root/'resource/战斗/演出'
sequence=read(directory/'sequence.json')
assert len(sequence)==40
import pack_film
official,parts=pack_film.official_files(directory)
motions=official['moves']
sheets=official['sheets']
for key,m in motions.items():
 assert 0<=m['first']<=m['land']<=m['join']<=m['end'],key
 assert m['layers'] and m['travel'] and any(x['lane']==0 for x in m['art']),key
 assert m['beats'] and m['beats'][0]['t']==m['first'],key
 assert all(0<=x['t']<m['end'] and x['weight']>0 for x in m['beats']),key
 assert m['beats']==sorted(m['beats'],key=lambda x:x['t']),key
 expected_cut=key.endswith(('-S3-3','-S10-1'))
 assert bool(m['rift'])==expected_cut,key
 for events,flag in ((m['beats'],'cut'),(m['layers'],'core')):
    assert [x['t'] for x in events if x[flag]]==([m['rift']] if expected_cut else []),key
 for a in m['art']:
    assert a['lane'] in (0,1,2) and a['ppu']>0 and 0<=a['t']<a['end'],(key,a)
    assert len(sheets[a['id']])==1 and sheets[a['id']][0],(key,a)
 for layer in m['layers']:
    assert layer['t']<min(layer['end'],m['end']),(key,layer)
    duration=min(pack_film.play_until(key,m),layer['end'])-layer['t']
    # 接招之后才开始的层在这条路径上不需要取帧。
    assert max(0,math.ceil(30*duration-1e-5)-1)<=len(sheets[layer['id']]),(key,layer)
official_tracks=read(directory/'999.bin')
expected_extra={f'{form}-{kind}-{n}' for form in (1347,1348) for kind,count in [('P',9),('D',4)]
                for n in range(1,count+1)}
assert official_tracks.keys()==motions.keys()|expected_extra,'官方音轨段号不符'
sound_files=set()
for key,cues in official_tracks.items():
 assert cues and cues==sorted(cues,key=lambda x:x['at']),key
 for cue in cues:
    assert cue['at']>=0 and 0<cue['volume']<=100,(key,cue)
    if key in motions:assert cue['at']<motions[key]['end'],(key,cue)
    sound_files.add(cue['file'])
for file in sound_files:
 with (root/'resource/sound'/file).open('rb') as ogg:assert ogg.read(4)==b'OggS',file
print(f"官方武器 {len(motions)} 段，{len(sheets)} 个图层，{len(parts)-1} 块，{len(official_tracks)} 段音轨。")
for name,spec,count_frames in pack_film.films(directory):
 pack_film.verify(directory/name,spec,count_frames)
for slot,dimensions in {8:(768,256),9:(768,256),10:(2304,768),11:(768,288),13:(224,512),14:(224,512)}.items():
 with (directory/f'light-{slot}.png').open('rb') as f:
    assert f.read(8)==b'\x89PNG\r\n\x1a\n'
    f.seek(16)
    assert tuple(int.from_bytes(f.read(4),'big') for _ in range(2))==dimensions,slot
frames=0
poses={'mask':set(),'open':set()}
wide=set()
# sequence 仍为原工程的动作与姿势索引，正式演出仅从中读取 9 至 12 号共用分镜。
for i,a in enumerate(sequence):
 assert a['filename']==str(i)+'.bin' and len(a['track'])==a['count']
 if i not in (9,10,11,12):assert 0<=a['hit']<a['count']
 split=i not in (11,12)
 if split:
    assert bool(a.get('wide'))==(i in {7,8,17,18,19,21,23,27,29,37,38,39}),i
    if i==10:assert 'open' not in a and len(set(a['mask']))==8
    for form in (['mask'] if i==10 else poses):
        assert len(a[form])==a['count'],(i,form)
        poses[form].update(a[form])
        if a.get('wide'):wide.update(a[form])
 else:
    assert 'open' not in a and 'mask' not in a,i
 attack=a['hit']>=0
 assert a.get('zoom',1)==(2 if a['key'].startswith(('awl','hammer')) else 1.5 if attack else 1),i
 if attack:
    assert all(len(t)>=2 for t in a['track']) and a['track'][0][0]!=a['x'],i
 assert a.get('inkFrames',0)==(8 if attack else 0),i
 frames+=a['count']+a.get('inkFrames',0)
assert not poses['mask'].intersection(poses['open']), '面具形态共用了人物'
files=poses['mask']|poses['open']
assert files=={p.name for p in (directory/'poses').glob('*.png')}
import hashlib
for file in files:
 b=(directory/'poses'/file).read_bytes()
 assert file==hashlib.sha256(b).hexdigest()[:20]+'.png'
 assert 0 < int.from_bytes(b[16:20],'big') <= 672*4 and 0 < int.from_bytes(b[20:24],'big') <= 336*4
for a in sequence:
 for form in poses:
    if form not in a: continue
    offsets=a[form+'Offset']
    assert len(offsets)==len(a[form])
    w,h=(672,336) if a.get('wide') else (480,288)
    for file,(x,y) in zip(a[form],offsets):
        with (directory/'poses'/file).open('rb') as f:
            f.seek(16)
            assert 0<=x<=w*4-int.from_bytes(f.read(4),'big')
            assert 0<=y<=h*4-int.from_bytes(f.read(4),'big')
audio=read(root/'resource/voice-subtitles.json')['lines']
voices={c['id']:c for c in audio if c['file'].startswith('01 ')}
for i in [3,4,5,*range(10,19),22,23,31,32,35]:
 c=voices[f'9SV-BAT17-{i:02d}']
 assert c['text'].strip() and c['seconds']>0,c
clear=[q for q in audio if q['id']=='rien_order_clear']
assert len(clear)==1 and clear[0]['seconds']==1.46 and not clear[0]['text']
for cue in audio:
 file=root/'resource/sound'/cue['file']
 with file.open('rb') as ogg:assert ogg.read(4)==b'OggS',file
profile=read(root/'tools/rien-editor.json')
jobs=read(root/'resource/weapon-actions.json')
acts={**jobs['specialActions'],**{k:v for w in jobs['weapons'].values() for k,v in w['actions'].items()}}
for name,a in list(acts.items()):
 if name in jobs['specialActions']:continue
 for variant,move in a.get('variants',{}).items():acts[name+'.'+variant]=move
assert {s['key'] for s in sequence if s['hit']>=0}==set(acts)-set(jobs['specialActions'])
event_hit={'backcut':'blade','hammer.masked_clash_crossing':'overhead','overhead_reap.masked_clash_crossing':'sweep'}
for i,a in enumerate(sequence):
 key=str(886201+i)
 # 原片库保留旧工程。当前配音菜单只列实际可抽到的动作和共用分镜。
 assert (root/acts[a['key']]['project']).is_file(),key
 if a['hit']<0:assert profile['previews'][key]==acts[a['key']]['project'],key
 if a['hit']>=0:
    src=acts[a['key']]
    hit=src['contacts'][0] if src['contacts'] else next(e for e in src['events'] if e['id']==event_hit[a['key']])
    assert a['hit']==hit['frame'] and a['count']==src['frames'][1]-src['frames'][0],key
groups=profile['skillGroups']
weapons=['手斧','锥','手半剑','刺剑','锤子','大剑','长枪','鞭子','镰刀']
assert list(groups)==weapons+['共用动作','整招台词与起手音']
assert groups['共用动作']==list(map(str,range(886210,886214)))
assert groups['整招台词与起手音']==list(map(str,range(886121,886134)))
tracks={key for group in groups.values() for key in group}
assert len(tracks)==45
assert tracks==profile['skills'].keys()==profile['previews'].keys()
assert len({profile['previews'][k] for w in weapons for k in groups[w]})==28
assert groups['镰刀'][-2:]==['886245','886238']
for w in weapons:
 phases=['起手','中途一','中途二','收尾'] if w=='镰刀' else ['起手','中途','收尾']
 assert len(groups[w])==len(phases)
 for key,phase in zip(groups[w],phases):
    label=profile['skills'][key]
    assert label.startswith(w+' · '+phase+' · ') and '面具' not in label,key
    project=json.loads((root/profile['previews'][key]).read_text(encoding='utf-8-sig'))
    film=project['imported'][0]
    assert project['name']==label and project['layers'][0]['asset']==film['id'],key
    assert 0<len(film['frames'])==len(film['times'])<=96 and min(film['times'])>0,key
    assert abs(sum(film['times'])-project['duration'])<1e-5,key
    assert project['hits'] and max(project['hits'])<project['duration'],key
    if key=='886245':assert len(project['hits'])==4 and project['hits'][-1]>32/30
    if key=='886238':assert '空间斩' in label and project['duration']>=1.8
for key in sorted(tracks):
 assert (root/profile['previews'][key]).is_file(),key
 sheet=read(root/'resource/skill-audio'/f'{key}.json')
 assert isinstance(sheet['cues'],list),key
 for cue in sheet['cues']:
    assert (root/'resource/sound'/cue['file']).is_file(),(key,cue['file'])
print(f"音频 {len(audio)} 个，自动播报 17 个触发编号，编辑器 {len(profile['skills'])} 条音轨入口。")
print('数据核对通过，28 项公共状态，24 项原有里恩状态和 16 项屋顶专属状态，13 个独立技能图标，4 条期限，全部已收录风味。旧工程索引含 28 个武器动作，%d 条分镜，%d 帧，%d 张独立人物。'%(len(sequence),frames,len(files)))
from verify_roof import verify
verify(root,cfg,read,table)
