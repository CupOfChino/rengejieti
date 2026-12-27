"""随 verify_partner 运行。断言关卡、战场和镜头引用的实际产物。"""
import json,re

def verify(root,cfg,read,table):
    base=root/cfg.parent
    levels=base/'GameModules'
    data=read(levels/'RIENBOSS/ModuleForm.txt')
    module=data['Module']['value']
    lobby=read(levels/'RIENBOSS/Room/RIENROOF.txt')['Room']['value']
    scene=read(levels/'ZHANDOUCHANGJING/Room/RIENASHES.txt')
    battle=scene['Room']['value']
    assert module['ModuleKey']==lobby['ModuleKey']=='RIENBOSS'
    start=module['Stages'][0]['Rooms'][0]
    assert start['IsBornRoom'] and start['DataKey']==lobby['RoomKey']=='RIENROOF'
    assert battle['ModuleKey']=='战斗场景' and battle['__type'].startswith('BattleRoomConfig,')
    assert lobby['Battlefield']['DefaultBattleScene']==lobby['DefaultBattleScene']==battle['RoomKey']=='RIENASHES'
    assert not lobby['OverrideBattleScenes'] and not lobby['Battlefield']['OverrideBattleScenes']
    assert not any(x in str(scene)+str(lobby) for x in ('教堂','VALENNA','海岸溶洞'))
    resources=read(base/'InternalConfigure.txt')['ResourceReferenceConfigure']['value']['ResourceMap']
    def asset(ref):
        entries=[e for e in resources[str(ref['ReferenceType'])] if e['Key']==ref['Key']]
        assert len(entries)==1,ref
        e=entries[0]
        path=base.parents[1]/(e['Path']+e['Ext'])
        assert path.is_file(),path
        return path
    intro=module['IntroduceConfig']
    prelude=root/'resource/屋顶/Call_New_Index.ogg'
    ref=lobby['Auido']['DefaultAudio']['AudioReference']
    assert ref==intro['Audio']['AudioReference'] and ref['Key']=='rien_roof_call_new_index'
    assert asset(ref).read_bytes()==prelude.read_bytes()
    scene_folder=root/'resource/屋顶/战前'
    for who in ('father','daughter','manager'):
        icon=asset(dict(ReferenceType=1001,Key='rien_prologue_'+who))
        assert icon.read_bytes()==(scene_folder/(who+'.png')).read_bytes()
    lines=json.loads((scene_folder/'S950B.json').read_text(encoding='utf-8'))
    assert [l['id'] for l in lines]==list(range(52)) and all(l['text'].strip() for l in lines)
    assert [sum(l['speaker']==actor for l in lines) for actor in ('里恩','良秀','但丁','旁白')]==[33,12,2,5]
    assert intro['Localization_Name']['InputText']==lobby['Localization_RoomName']['InputText']=='蜘蛛巢 屋顶'
    assert intro['Localization_Des']['InputText']=='良秀紧紧抓着蜘蛛丝，从奈落中爬出，缓步走来。挡在她面前的，正是被称为「食指父辈」的人......'
    shop,=module['Shop']
    assert shop['ShopKey']=='医院药店' and len(shop['ShopItemData'])==10
    assert asset(shop['RoleImgReference'])==asset(intro['ModuleCoverReference'])
    for row in shop['ShopItemData']:assert row['Price']>0 and row['Count']>0
    for i in [886111,886361]:
        myth=table('MythicalItem',i)
        assert not myth['DefaultUnLock'] and myth['Index']==i
        assert myth['ItemId']!=0 and myth['TriggerEven']['Opts'][0]['ItemList']==[myth['ItemId']]
    assert table('MythicalItem',886361)['Localization_Name']['InputText']=='遗落的神谕'
    for i,original in ((886361,886111),(886362,886119)):
        item=table('Item',i)
        assert item['MythicalId']==886361 and item['ItemId']==i and item['ItemName']['InputText']=='遗落的神谕'
        assert item['ItemType']==(3 if i==886361 else 2)
        assert item['IsCantDisboard']==(i==886362)
        assert (item['EquipmentConfigData']['EquipType']==0 if i==886361 else item['EquipmentConfigData']['DoubleWeapon'])
        for k in ['Arrts','InfoDatas']:
            assert item['EquipmentConfigData'][k]==table('Item',original)['EquipmentConfigData'][k]
        assert '每回合各至多3层' in item['ItemEffectDes']['InputText']
    reunion=table('Trait',886363)
    assert not reunion['CanRepeate'] and reunion['Localization_Name']['InputText']=='SaiKai（再会）'
    assert '「再」并不是「再见」的「再」；「再」更不是「再见」的「再」' in reunion['Localization_Des']['InputText']
    native,=reunion['CreateEvent']['Inherent']
    assert native['TargetType']==1 and not native['IsRemove'] and native['Datas'][0]['IsTrackSource']
    dice=native['Datas'][0]['ExDiceData']
    assert set(dice)=={'ExploreSkill','HeroAttribute','ExtraAttribute'}
    assert all(x['ChangeAll'] and not x['IsTemp'] and x['Value']==1 for x in dice.values())
    wake,sleep=reunion['WakeEvent'],reunion['SleepyEvent']
    assert not wake['Inherent'] and not sleep['Triggers']
    assert '战斗和探索' in wake['Localization_Functin']['InputText'] and '最大理智值+20' in sleep['Localization_Functin']['InputText']
    trigger,=wake['Triggers']
    assert trigger['TimeTriggerType']==2 and trigger['NotTriggerCountAdd']
    gate,=trigger['Options']
    assert gate['Checks'][0]['IsInBattle'] is False and not gate['FailOpts']
    restore,=gate['SuccessOpts']
    assert restore['TargetType']==1 and not restore['IsRemove']
    assert [(p['RoleExAttr']['Type'],p['RoleExAttr']['Value'],p['IsTrackSource']) for p in restore['Datas']]==[(101,'1',False),(102,'1',False)]
    bonus,=sleep['Inherent']
    assert 'ChangeMaxRoleValueDataOption' in bonus['__type'] and bonus['ExtraAttr']==102 and bonus['AddValue']=='20'
    assert not bonus['ChangeByRatio'] and not bonus['IsRemove']
    crown=table('Buff',886312)['Des']['InputText']
    assert '生命值上限+15' in crown and '\n巴士有12个人，倒下了有替补，咱们当然也可以:)' in crown
    assert all('非召唤' in table('Buff',i)['Des']['InputText'] for i in (886310,886311,886313))
    print('剧本核对通过，药店 10 项、通关投影、原杖隔离、再会奖励骰和单人规则。')
    layers=scene['Art']['value']['children']
    music=next((p for p in (root/'resource/屋顶/SAIKAI.ogg',root/'resource/屋顶/SAIKAI.mp3') if p.is_file()),None)
    bgm=battle['Auido']['DefaultAudio']['AudioReference']
    if music:
        import hashlib
        def digest(path):
            with path.open('rb') as fp:
                return hashlib.file_digest(fp,'sha256').digest()
        assert bgm['Key']=='rien_roof_saikai' and digest(asset(bgm))==digest(music)
    else:
        assert not bgm['Key']
    names=['','_fall','_fall_next','_rise','_rise_next','_pole','_wall','_floor']
    assert [i['name'] for i in layers]==['rien_roof'+s for s in names]+['rien_roof_fog'+str(i) for i in range(1,7)]
    for index,node in enumerate(layers):
        tr,editor,sprite=node['components']
        assert tr['parent']['_ES3Ref']==scene['Art']['value']['transformID']
        conf=editor['Config']
        assert conf['SpriteTexture']['Key']==node['name'].removesuffix('_next')
        assert conf['SortOrder']==sprite['sortingOrder']==index-18
        assert sprite['sortingLayerName']=='BG' and sprite['enabled']
        assert conf['IsCustomPivot'] and conf['SpritePivot']=={'x':.5,'y':.5}
        image=asset(conf['SpriteTexture'])
        if index==0:
            assert image==asset(lobby['ResTrigger']['DefaultRoomCover'])==asset(module['IntroduceConfig']['ModuleCoverReference'])
        if node['name'].endswith('_next'):
            prev=layers[index-1]['components'][0]
            dy=tr['localPosition']['y']-prev['localPosition']['y']
            span=conf['StartSpriteSize']['y']*tr['localScale']['y']
            assert abs(dy-(span if 'fall' in node['name'] else -span))<1e-6
            assert span>=522*.006 and tr['localPosition']['x']==prev['localPosition']['x']
        if node['name']=='rien_roof_floor':
            assert image.read_bytes()==(root/'resource/屋顶/floor_ashes.png').read_bytes()
            assert tr['localPosition']['y']==-1.566 and tr['localScale']['x']==12*64/2000
            assert conf['StartSpriteSize']==dict(x=2000/64,y=678/64)
    nodes=scene['Design']['value']['children'][2]
    for name,side in [('Hero',-1),('Enemy',1)]:
        groups=nodes['components'][1][name+'PosDatas']
        tree=next(i for i in nodes['children'] if i['name']==name)
        for i,group in enumerate(groups):
            assert len(group['PosNodes'])==group['Type']==i+1
            for p,obj in zip(group['PosNodes'],tree['children'][i]['children']):
                assert p['_ES3Ref']==obj['transformID'] and side*p['localPosition']['x']>0
    partner,boss=table('PartnerData',886101),table('Charator',886301)
    assert partner['CustomTags']==boss['CustomTags']==['神谕代行者','手指','食指','蜘蛛巢']
    assert boss['CharacterTags']==[10] and 10 not in partner['CharacterTags']
    tips=''.join(tip['InputText'] for tip in boss['BattleTips'])
    assert all(word in tips for word in ('单体攻击','亮框行动槽','拆火','阻止里恩完成指令','速度高于里恩','未被指定为指令对象'))
    assert '从左往右' not in tips
    assert '同槽速度快者优先' in table('Trait',886347)['Localization_Des']['InputText']
    roof=root/'resource/屋顶'
    assert (roof/'对抗.png').is_file()
    for name,w,h in [('森罗炎象卡',432,632),('森罗炎象行动',168,168)]:
        header=(roof/(name+'.png')).read_bytes()[:26]
        assert header[:8]==b'\x89PNG\r\n\x1a\n' and header[25]==6, name
        assert (int.from_bytes(header[16:20],'big'),int.from_bytes(header[20:24],'big'))==(w,h), name
    patch=json.loads((roof/'战斗文本.json').read_text(encoding='utf-8'))
    revised=boss['BattleTips']+[table('Buff',886312)['Des']]+[table('Trait',i)['Localization_Des'] for i in (886345,886346,886347)]
    for i in (886144,886343,886355):
        trait=table('Trait',i)
        desc=trait['Localization_Des']
        revised.append(desc)
        penalty='<color=#55D8EF>[使用时]</color> 若为攻击技能，目标的闪避检定成功区间-10，目标每有1层[[buff:97264016]]<color=#68ADFF>沉沦</color>，额外-2（至多额外-10）。'
        assert desc['InputText'].count(penalty)==1 and trait['BuffsLink'].count(97264016)==1,i
    revised += [reunion[state]['Localization_Functin'] for state in ('WakeEvent','SleepyEvent')]
    terminal=table('Item',886113)
    boss_terminal=table('Item',886365)
    suit=table('Item',886364)
    revised.extend([boss_terminal['ItemEffectDes'],terminal['ItemEffectDes'],suit['ItemEffectDes']])
    for item in revised:
        key=item['TarKey'].removeprefix('rien.partner.')
        assert patch[key][0].translate(str.maketrans('“”','「」'))==item['InputText'],key
    for k in ('RoleModeName','SkillSets','Intelligence'):
        assert partner[k]==boss[k],k
    assert not boss['CanControlInBattle'] and boss['HP_Extra']==0 and boss['Constitution']*.2+5==438
    assert boss['Armor']==0 and boss['BaseWeapon']==886111 and boss['ItemWeaponBindList']['Ids']==[886111]
    assert boss['ItemEquipmentBindList']==dict(Type=7,Ids=[886116,886365,886364])
    assert not boss['ItemEquipmentList']['Ids'] and not partner['ItemEquipmentBindList']['Ids']
    tool=table('Item',886116)
    for item in (tool,terminal,boss_terminal):
        eq=item['EquipmentConfigData']
        assert eq['EquipType']==0 and not eq['InfoDatas'] and eq['OverrideDesc']==item['ItemEffectDes']
    assert not tool['EquipmentConfigData']['Arrts'] and '1颗奖励骰' in tool['ItemEffectDes']['InputText']
    attr,=terminal['EquipmentConfigData']['Arrts']
    assert attr['RoleSkill']['Type']==101 and attr['RoleSkill']['Value']=='5'
    assert all(attr[k]['Type']==0 for k in ('RoleAttr','RoleExAttr','RoleSystemAttr'))
    assert boss_terminal['UniqueKey']=='rien_886365' and boss_terminal['ItemId']==886365
    assert boss_terminal['IsCantDisboard'] and boss_terminal['ItemName']==terminal['ItemName']
    assert boss_terminal['EquipmentConfigData']['Arrts']==terminal['EquipmentConfigData']['Arrts']
    for t in (terminal,boss_terminal):
        body=t['ItemEffectDes']['InputText']
        assert all(w in body for w in ('斗殴+5','下回合获得2层','[[buff:97264014]]','[[buff:886153]]'))
        assert ('恢复1点生命值' in body)==(t is terminal)
        assert '屋顶战' not in body and '护甲' not in body and '最大生命值' not in body and '生命值上限' not in body
    original=table('Item',886114)
    assert suit['UniqueKey']=='rien_886364' and suit['ItemId']==886364 and suit['IsCantDisboard']
    assert all(suit[k]==original[k] for k in ('ItemName','IconPathReference','ItemType'))
    coat=suit['EquipmentConfigData']
    assert coat['EquipType']==2 and not coat['InfoDatas'] and not coat['Arrts']
    assert original['EquipmentConfigData']['InfoDatas'] and original['EquipmentConfigData']['Arrts']
    assert coat['OverrideDesc']==suit['ItemEffectDes']
    assert all(word in suit['ItemEffectDes']['InputText'] for word in ('-5%','不低于10点','-20%','反击槽'))
    assert (boss['Strength'],boss['Dexterity'],boss['WillPower'],boss['Dodge_Extra'])==(80,40,300,0)
    assert boss['Specialist']['Ids']==list(range(886340,886348))
    assert boss['CharacterSkillList']['Ids']==list(range(886121,886135))
    assert all(tag in boss['CharacterDes']['InputText'] for tag in boss['CustomTags'])
    assert table('Trait',886346)['CreateEvent']['Inherent'][0]['Data']['BuffList']==[101,105,113,115,128]
    for n in [886134,*range(886321,886334)]:
        card=table('BattleSkill',n)
        assert card['IsCover'] and card['HideInSkillSelectList'] and card['CannotBeCancelled']
    daughter=table('BattleSkill',886134)
    for ref in ('BattleSkillIconReference','CustomSkillElementIconReference'):
        assert daughter[ref]['Key']=='rien_skill_134'
        assert asset(daughter[ref]).read_bytes()==(root/'resource/战斗/SkillIcon/rien_skill_134.png').read_bytes()
    desc=daughter['Description']['InputText']
    assert '<color=#FFDE2D>锁定良秀｜4段</color>' in desc and desc.count('[[stage:')==4
    assert '[[buff:886317]]' in desc and '[[buff:97264016]]' in desc
    for n in (886111,886119,886361,886362):
        assert '普通闪避反击' in table('Item',n)['ItemEffectDes']['InputText']
    for n in (886111,886361):
        assert '被闪避时不触发普通反击' in table('MythicalItem',n)['Localization_Effct']['InputText']
    for n in (886343,886355):
        text=table('Trait',n)['Localization_Des']['InputText']
        assert '<color=#55D8EF>[回合开始时]</color>' in text and '被闪避时' not in text and '解兔' not in text
        assert '<color=#A8E96D>[攻击后]</color>' in text and '使用Furioso系列技能后' in text
        assert ('每段伤害减少1d2点' in text)==(n==886343)
        assert '[[buff:886319]]<color=#79DFFF>' in text and '[[buff:97264017]]<color=#EE827B>' in text
        for i in range(886171,886180):
            line=next(l for l in text.splitlines() if f'[[buff:{i}]]' in l)
            assert line.startswith(f'[[buff:{i}]]<color=#DCA56A>') and line.count('[[buff:')==1
    assert '伤害-50%' not in table('Trait',886345)['Localization_Des']['InputText']
    quick=table('Trait',886346)['Localization_Des']['InputText']
    assert all(word in quick for word in ('免疫[[buff:101]]<color=#D196C7>昏迷','无法被缴械','可攻击隐匿目标'))
    assert all(word in quick for word in ('行动槽最少的队员再获得1槽','调查员或伙伴','均不计召唤物','保留开场加槽','此后固定','邪眼术','恐惧注入术'))
    assert '造成的伤害-15%' in table('Buff',886316)['Des']['InputText']
    assert '造成的伤害-25%' in table('Buff',886317)['Des']['InputText']
    for n,pct in ((886342,50),(886354,75)):
        trait=table('Trait',n)
        text=trait['Localization_Des']['InputText']
        assert f'-{pct}%' in text and '法术伤害</color>额外减半' in text
        assert '累计损失的生命值首次达到20点时，获得[[buff:97264028]]<color=#8CD6EB>坚守</color>' in text
        assert trait['BuffsLink'].count(97264028)==1
    assert 97264028 not in table('Trait',886141)['BuffsLink']
    for n in (886343,886355):assert '改在4回合后补满' in table('Trait',n)['Localization_Des']['InputText']
    assert '本回合内命中[[buff:886153]]' in table('Buff',886350)['Des']['InputText']
    assert '[[buff:886314]]<color=#CBB1DD>' in table('Trait',886355)['Localization_Des']['InputText']
    assert table('BattleSkill',886333)['Name']['InputText']=='不足之处填补1次'
    assert table('BattleSkill',886133)['Name']['InputText']=='不足之处填补3次'
    counter=table('BattleSkill',886333)['Description']['InputText']
    for flag in ('2段','-95%','[[stage:I]]','必定抽取尚未抽到的武器','[[stage:II]]','从全部9种','-5%','-10%','[回合开始时]</color> 每个反击槽使自身获得1层','[[buff:97264005]]'):assert flag in counter
    assert '3段' not in counter and '3段' in table('BattleSkill',886133)['Description']['InputText']
    assert '-80%' in table('BattleSkill',886133)['Description']['InputText'] and '-80%' not in counter
    assert '仅在第1阶段视为完成击杀指令' in table('Buff',886312)['Des']['InputText'] and '不算击杀' in table('Buff',886315)['Des']['InputText']
    assert '生命值上限的15%' in table('Buff',886357)['Des']['InputText'] and '生命值上限的10%' in table('Buff',886158)['Des']['InputText']
    for n in (886343,886354):assert '[[buff:886357]]' in table('Trait',n)['Localization_Des']['InputText']
    for n in range(886330,886333):assert '每失败1次，本回合获得3层[[buff:886356]]' in table('BattleSkill',n)['Description']['InputText']
    for n in (886133,886333):
        desc=table('BattleSkill',n)['Description']['InputText']
        assert desc.count('每个反击槽')==2 and '每槽-10%' in desc
        assert '其他伤害计算完成后' not in desc and '最终受到的伤害-5%' in desc and '不低于10点' in desc
        assert '1层[[buff:97264005]]' in desc and '（可叠加）' in desc
    for key in [886342,886354]:
        assert '基础属性与技能值不会被外界降低。' in table('Trait',key)['Localization_Des']['InputText'],key
    for key in [886310,886311,886312,886314,886315,886316,886317,886318,886319,*range(886350,886354)]:
        status=table('Buff',key)
        assert '<i>' in status['Des']['InputText'] and asset(status['IconPathReference']).exists(),key
    for key in range(886321,886334):
        s=table('BattleSkill',key)['Description']['InputText']
        assert '指令的印记' not in s and '未触发的本技能' not in s and ('暴击命中时]' not in s or key<886330)
        if key in range(886330,886333):assert f'闪避类对抗成功区间-{20+(key-886330)*10}' in s
    assert [i['Id'] for i in boss['AI']['CommonActions']]==list(range(886121,886130))
    assert '取消自身剩余行动及反击' in table('Trait',886354)['Localization_Des']['InputText']
    mark=table('Buff',886180)
    assert not mark['Events'] and not mark['Arrts']
    assert mark['Des']['InputText'].startswith('<color=#FF5353>良秀位死亡时，接待失败。</color>\n\n<color=#B48559><i>良秀使用了调查员的人格卡进行了投影......\n')
    assert '瓦尔普吉斯之夜发生时变为10年。说不定范围还会扩大到比这更大的区间。</i></color>' in mark['Des']['InputText']
    crown=table('Buff',886312)['Des']['InputText']
    for desc in (crown,table('Trait',886345)['Localization_Des']['InputText']):
        assert re.search('(?:良秀单独入场时|单独入场时，良秀)获得6层',re.sub(r'<[^>]*>', '', desc))
        assert '不计召唤物' in desc and '12－入场调查员人数' in desc
    assert all(w in crown for w in ('12－入场调查员人数</color>','含良秀，不计伙伴和召唤物','生命值上限+15</color>','免疫后续伤害</color>','恢复全部生命值</color>','咱们当然也可以:)'))
    assert all(w in crown for w in ('0层时仍保留至战斗结束','若有剩余层数','[战斗结束时]','若胜利，持有者','恢复50点理智值','含0层'))
    assert crown.count('\n')>=6 and '被闪避时' not in table('Trait',886144)['Localization_Des']['InputText']
    assert asset(mark['IconPathReference']).read_bytes()==(root/'resource/屋顶/ryoshu.png').read_bytes()
    shots=json.loads((root/'resource/屋顶/镜头.js').read_text('utf-8-sig').split('=',1)[1])
    for key,t in shots.items():
        for name in ['camera','poses','dialogue']:
            seq=[p[0] for p in t[name]]
            assert seq==sorted(set(seq)) and seq[-1]<t['duration']
        for _,pose,x in t['poses']:
            assert x>0
            path='持柄与衔接/skill1_6_#9222.png' if pose=='grip' else f'面具演出/skill_{pose}.png'
            assert (root/'resource/sd/左脸'/path).is_file(),path
    cam={f[0]:f[1:] for f in shots['mask']['camera']}
    assert cam[24]==cam[25.65] and cam[25.775][1:3]==[6,71]
    cut=shots['mask']['shortCut']
    release=next(row[0] for row in shots['mask']['poses'] if row[1]=='2_#5079')
    assert cut[0]==[0,release-1] and all(a[0]<b[0] and a[1]<b[1] for a,b in zip(cut,cut[1:]))
    assert cut[-1][0]==shots['mask']['shortDuration']==4.1 and 30.18<cut[-1][1]<30.8
    assert shots['mask']['duration']==33.7
    print(f'屋顶核对通过，原生战场 {len(layers)} 层，双方 1 至 3 人站位，良秀位、开场与摘面具时序。')
