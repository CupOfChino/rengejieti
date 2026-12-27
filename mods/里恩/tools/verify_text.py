"""快速检查里恩双语、图标、段落和链接。可传 combat_data.py 生成的临时 Project_Depersonal。"""
import json,re,sys
from collections import Counter
from pathlib import Path
from rien_markup import root,statuses,timing,links,popup_ids
from rien_traits import buffs,weapon_data
from rien_skills import skill_text
from roof_content import roof_buffs

def read(path):
    return json.loads(re.sub(r'(?m)^(\s*)(-?\d+):',r'\1"\2":',path.read_text('utf-8-sig')))

def verify(project=None):
    cfg=(project or root/'Project_Depersonal')/'Assets/Resources/Config/Game'
    data=read((project.parent if project else root/'resource/屋顶')/'战斗文本.json')
    table=lambda kind,i:read(cfg/kind/f'{i}.txt')['Data']['value']
    def plain(s):return re.sub(r'<[^>]+>|\[\[.+?\]\]','',s)
    def numbers(s):return Counter(re.findall(r'\d+(?:\.\d+)?%?',plain(s)))
    def tokens(s):return re.findall(r'\[\[(buff:\d+|stage:[IVX]+)\]\]',s)
    def fields(v):
        if isinstance(v,list):
            for row in v:yield from fields(row)
        if isinstance(v,dict):
            if str(v.get('TarKey')).startswith('rien.partner.'):yield v
            for row in v.values():yield from fields(row)
    used=set()
    ids=set()
    def checked(v):
        k=v['TarKey'].removeprefix('rien.partner.')
        used.add(k)
        assert data[k][0].translate(str.maketrans('“”','「」'))==v['InputText'],k
    for kind,field in [('Item','ItemEffectDes'),('BattleSkill','Description'),('Trait','Localization_Des'),('Buff','Des'),('MythicalItem','Localization_Effct')]:
        for f in sorted((cfg/kind).glob('886*.txt')):
            i=int(f.stem)
            row=table(kind,i)
            for entry in fields(row):checked(entry)
            s=row[field]['InputText']
            if kind in ('Item','Trait','BattleSkill'):
                expected=[n for n in links(s) if not (886141<=i<=886149 and n in popup_ids)]
                assert row['BuffsLink']==expected,(kind,i,expected)
                ids.update(expected)
            if kind=='MythicalItem':
                assert '[[' not in s and max(map(len,plain(s).splitlines()))<=18,i
            if kind=='BattleSkill':
                offset=i-(886321 if i>=886321 else 886121)
                assert tuple(data[row[field]['TarKey'].removeprefix('rien.partner.')])==skill_text(offset,i>=886321 or i==886134),i
                count=4 if offset==13 else 2+offset//3 if offset<9 else 0
                stages=['IX'] if 9<=offset<12 else ['I','II'] if i==886333 else ['I','II','III','IV'][:count]
                assert re.findall(r'\[\[stage:(\w+)\]\]',s)==stages,i
                assert all(p.startswith('　') for p in re.split(r'\[\[stage:\w+\]\]',s)[1:]),i
                if offset<9 or offset==13:
                    assert '本段伤害+' in s and '本段伤害-' in s,i
                    assert ('每段伤害骰点数+1' in s)==(offset>=6 or 886124<=i<=886126),i
                if i==886134:
                    shared,*hits=re.split(r'\[\[stage:\w+\]\]',s)
                    for status in (97264016,97264010):
                        assert shared.count('每段额外'+('施加' if status==97264016 else '获得')+f'1层[[buff:{status}]]')==1
                    assert '获得1层[[buff:97264010]]' in hits[0] and '[暴击命中时]' in hits[0]
                    assert '下回合获得1层' in hits[1] and '下回合施加1层' in hits[1]
                    assert all('施加1层[[buff:97264016]]' in hit and '[暴击命中时]' in hit for hit in hits[2:])
                if 9<=offset<=11:
                    assert '未陷入精神衰弱或精神枯竭时' in s
                    assert f'每段伤害骰点数+{offset-8}）' in s and '每段伤害骰点数+1（至多+' in s,i
                    assert ('本段伤害+' in s)==(i<886300) and '本段伤害-80%' in s,i
                assert ('指令的印记' in s)==(886121<=i<=886132),i
                assert ('[[buff:103]]' in s or '[[buff:104]]' in s)==(9<=offset<12),i
    for tip in table('Charator',886301)['BattleTips']:checked(tip)
    for key in ('CharacterName','CharacterDes'):checked(table('Charator',886301)[key])
    assert set(data)-used=={'886335.Name','886335.Description','886112.WoundDes'},set(data)-used
    for i in (*buffs,*roof_buffs):
        row=table('Buff',i)
        assert tuple(data[row['Name']['TarKey'].removeprefix('rien.partner.')])==statuses[i][:2],i
    for i,(_,_,_,faces,power,_) in enumerate(weapon_data,886171):
        body=table('Buff',i)['Des']['InputText']
        assert f'1d{faces}' in body and (not power or f'本段伤害+{power}%' in body),i
    colors={k:v[0] for k,v in timing.items()}
    flavors='<color=#B48559><i>'
    for key,(zh,en) in data.items():
        if key.startswith('886148.'):
            assert zh==en==''
            continue
        assert zh.strip() and en.strip() and not re.search('[\u4e00-\u9fff]',en),key
        assert tokens(zh)==tokens(en),(key,tokens(zh),tokens(en))
        left,right=zh.split(flavors)[0],en.split(flavors)[0]
        assert numbers(left)==numbers(right),(key,numbers(left),numbers(right))
        assert zh.count(flavors)==en.count(flavors)<=1,key
        assert '心-里恩' not in zh,key
        assert not re.search(r'伤害骰[+-]|伤害骰子威力|武器伤害骰|额外掷\d+颗伤害骰|伤害骰数[+]',left),key
        if '每段伤害骰点数' in left:assert 'each hit’s damage roll' in right,key
        for n,s in enumerate((zh,en)):
            if flavors in s:
                assert s.endswith('</i></color>') and (s.startswith(flavors) or '\n\n'+flavors in s),key
            assert s.count('<color=')==s.count('</color>') and s.count('<i>')==s.count('</i>'),key
            assert not re.search(r'@\d|\u2063|\u2064|【[IVX]+】|[0-9]D[0-9]',plain(s)),key
            assert s.count('[[buff:')==len(re.findall(r'\[\[buff:\d+\]\]<color=#[A-F0-9]{6}>',s)),key
            for i in links(s):
                row=statuses[i]
                marker=f'[[buff:{i}]]<color=#{row[2]}>{row[n]}</color>'
                assert s.count(marker)==s.count(f'[[buff:{i}]]'),(key,i)
        for tag,color in colors.items():
            marker=f'<color=#{color}>[{tag}]</color>'
            assert zh.count('['+tag+']')==zh.count(marker)==en.count(f'<color=#{color}>[{timing[tag][1]}]</color>'),(key,tag)
        assert not re.search(r'最大生命值|精神衰竭|锁定在241点|从左往右|\[(?:下令战斗时|使用攻击技能时|下回合开始时)\]|最多|最高|体力|精神值|暗骰|仅展示|其他伤害计算完成后|处置|解兔|屋顶战的敌方|\\u206[34]|\[对抗失败时\]|^[·•-] ',left,re.M),key
        assert not re.search(r'(?m)^(?:\[\[stage:[IVX]+\]\]　)?\[(?!\[)',left),key
    for key in ('roof.886342.desc','roof.886354.desc'):
        body=plain(data[key][0])
        assert '基础属性与技能值不会被外界降低。' in body and '治疗不抵消' not in body
    assert '55%时，锁定生命值。' in data['roof.886342.desc'][0]
    assert '生命值最低且高于1点' in data['roof.886348.desc'][0]
    assert '[[buff:97264001]]<color=#FFA15E>震颤' in data['roof.886342.desc'][0]
    assert '[[buff:97264010]]<color=#EBC556>呼吸法' in data['886121.Description'][0]
    addiction=plain(data['886146.Localization_Des'][0])
    assert all(s in addiction for s in ('尚未就绪，计数+1','计数达到3时','补至9层','就绪时，计数归0','若未持有指令成瘾','5层业'))
    boss_zh,boss_en=map(plain,data['roof.886318.desc'])
    assert 'Furioso系列技能造成的伤害+30%。' in boss_zh and '沉沦层数+1' in boss_zh and '额外施加2层' not in boss_zh
    assert 'Furioso skills deal +30% damage.' in boss_en and '2 additional' not in boss_en
    assert '额外施加2层' in data['886157.Des'][0] and '2 additional' in data['886157.Des'][1]
    print(f'里恩文案通过，{len(data)} 个双语键，{len(ids)} 个 BuffsLink 编号。')
    print('BuffsLink',','.join(map(str,sorted(ids))))

if __name__=='__main__':verify(Path(sys.argv[1]).resolve() if len(sys.argv)>1 else None)
