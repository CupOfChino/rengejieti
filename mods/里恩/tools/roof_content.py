"""蜘蛛巢屋顶专用表。伙伴和原装备表只作为模板，不改写伙伴。"""
import re
from rien_markup import timing,status_colors,staff_dodge

def install(dest,boss,read,save,text,register,sources):
    lore=read(sources.parent/'战斗/原文.json')
    def load(kind,i):
        return read(dest/f'Game/{kind}/{i}.txt')
    def put(kind,i,obj):
        save(dest/f'Game/{kind}/{i}.txt',obj)
    def local(i,field,s):
        return text(s,f'roof.{i}.{field}')
    def quote(s,flavor):
        return s+('\n<color=#B48559><i>'+flavor+'</i></color>' if flavor else '')
    def flavor(name):
        return '\n'.join(lore.get('状态.'+name,[]))
    names={}
    # 只解析显式标注的词，避免把「业」误插进风味、已着色文字或另一条长词中。
    ids={'指令对象':886153,'指令加护':886154,'心-里恩':886357,'指令成瘾':886318,'代行':886319,
         '解放I':886163,'解放II':886164,'解放III':886165,'灼烧着的伤口':886317,
         '震颤':97264001,'破裂':97264020,'业【福尔图娜】':886314,'业':97264019,'守护':97264005,'易损':97264017,
         '拼点威力提升':97264021,'拼点威力降低':97264022,'防御等级降低':97264013,
         '威力降低':97264009,'呼吸法':97264010,'沉沦':97264016,'燃烧':104,'流血':103,'伤害弱化':886356}
    def link(i,title=None):
        title=title or names.get(i) or load('Buff',i)['Data']['value']['Name']['InputText']
        color='DCA56A' if 886171<=i<=886179 else status_colors.get(title,'79DFFF')
        return f'[[buff:{i}]]<color=#{color}>{title}</color>'
    def paint(body):
        def token(m):
            key=m[1]
            if key in timing:return f'<color=#{timing[key]}>[{key}]</color>'
            if key in ids:return link(ids[key],{'指令对象':'食指的指令对象','代行':'代行【赫尔墨斯】'}.get(key,key))
            return m[0]
        return re.sub(r'(?<!\])(?<!>)(?<!\[)\[([^\[\]\n]+)\](?!\])',token,body)
    def buff(i,title,body,cap=1,source=886153,story='',kind=1):
        obj=load('Buff',source)
        d=obj['Data']['value']
        names[i]=title
        d.update(Id=i,MaxLayer=cap,Name=local(i,'name',title),Des=local(i,'desc',quote(paint(body),story)),
                 BuffEffectType=kind,IsDeathClear=True,Events=[],Arrts=[])
        if 886310<=i<=886315 or i==886356:
            key='rien_roof_'+str(i)
            register(sources/'状态'/(title+'.png'),'BuffIcon',key,1007)
            d.update(IconPathReference=dict(ReferenceType=1007,Key=key),IconPath='UI/Textures/Icon/Buff/'+key)
        put('Buff',i,obj)
    common='有其他非召唤友方存活时，体力不会降至1点以下。\n无法撤退。'
    buff(886310,'血缘【けつえん】',common+'\n[对抗时] 成功区间+10。',
         story='为掌控天杀星刀-阿赖耶识而制作的，良秀独一无二的刀鞘。于不灭的烈火之中所锻造的，阿赖耶的E.G.O。')
    buff(886311,'连血缘【れんけつえん】',common+'\n[对抗时] 成功区间+20。\n[命中时] 伤害+25%。\n[回合开始时] 里恩每带有1层[灼烧着的伤口]，自身攻击等级和防御等级各+1，命中伤害再+5%（至多+25%）。',
         story='只残余模糊自我的，悖论的E.G.O。\n即便看上去只是为了对方，也并非绝对的利他性。\n若要把他人的人生所具有的意义置于自己的人生之上，需要的是绝对的利己心。\n“希望妈妈不要就这样忘记我，但我更不想就这样失去妈妈。”\n“所以请先忘掉我，更珍惜你自己吧。”')
    buff(886312,'Malkuth的统治-不完全显现',
         '良秀单独入场时获得<color=#EBC556>6层</color>，召唤物不影响单人判定。\n'
         '组队时，其他调查员和伙伴共用<color=#EBC556>12－入场调查员人数</color>层（含良秀，不计伙伴和召唤物）。\n'
         '[持有时] <color=#8CD6EB>最大体力+15</color>，0层时仍保留至战斗结束。\n'
         '[受到致命伤害时] 若有剩余层数，<color=#EE827B>消耗1层</color>，保留1点体力。\n'
         '本回合内<color=#8CD6EB>免疫后续伤害</color>。本次消耗仅在第一阶段视为击杀。\n'
         '[下回合开始时] <color=#A8E96D>恢复全部体力</color>。\n'
         '[战斗结束时] 若胜利，持有者<color=#A8E96D>恢复50点精神值</color>（含0层）。随后移除此效果。',
         12,story='虽不完整、但仍具统治王国之力的碎片\n巴士有12个人，倒下了有替补，咱们当然也可以:)')
    buff(886313,'Gebura之刃','所有攻击行动在对抗失败后仍可攻击，仍可被闪避。造成伤害+100%。\n[对抗时] 成功区间+10，失败区间-10。\n本回合不会因伤害陷入混乱，体力最低为1点。\n[命中时] 恢复所造成伤害的10%体力，每个攻击行动至多恢复100点。\n[回合结束时] 解除。首回合必定获得。后续回合仅在有其他非召唤友方存活时获得。')
    buff(886314,'业【福尔图娜】','[回合开始时] 每10层获得1层[防御等级降低]。\n每20层获得1层[易损]，每40层获得1层[拼点威力降低]。\n最大值为200。',200,story='O Fortúna velut luna statu variabilis\n（哦，命运，像月亮般变化无常）',kind=2)
    buff(886315,'指令【终端】-警告','优先击杀[指令对象]。\n[第2阶段开始时] 获得该效果。必须击杀指令对象。消耗 Malkuth 保命不算击杀。',story='“每当指令无法执行时，终端发出的哔哔声便会不断加快。”\n“在那急迫的声音之中，我的心率似乎也在不断上升。”')
    buff(886316,'里恩的假面','造成伤害-15%。\n[回合开始时] 防御等级-5。',1,886151,flavor('里恩的假面'))
    buff(886317,'灼烧着的伤口','造成伤害-25%（不随层数叠加）。\n[回合开始时] 攻击等级和防御等级各-5。每层随机获得1层[燃烧]或[流血]。\n受到施加燃烧或流血的技能伤害+10%，同时施加两者时改为+15%。最大值为5。',5,886152,flavor('灼烧着的伤口'),2)
    buff(886318,'指令成瘾','速度+25。\n本回合内，每次施加的[沉沦]层数+1。\n[暴击命中时] 造成的伤害+25%。\n第2阶段每2回合获得。[代行]未满时使用<color=#FFDE2D>「女儿」</color>。',1,886157,flavor('指令成瘾'))
    buff(886319,'代行【赫尔墨斯】','第一阶段每种武器各计1次。\n第二阶段每种攻击技能各计1次，含<color=#FFDE2D>「女儿」</color>和实际发动的「不足」。\n[Furioso攻击后] 重置计数。\n[回合开始时] 9层时使用强力技能。',9,886156,'“遵从神之旨意。”')
    # 保留原图、事件和风味，只替换 Boss 的攻击强化门槛。
    heart=load('Buff',886158)
    h=heart['Data']['value']
    h.update(Id=886357,Name=local(886357,'name','心-里恩'),
             Des=local(886357,'desc',h['Des']['InputText'].replace('生命值上限的10%','生命值上限的15%')))
    put('Buff',886357,heart)
    buff(886356,'伤害弱化','本回合每层造成的伤害-10%（最多-100%）。',10,kind=2)
    orders=['攻击并命中[指令对象]。命中其他目标不计入。\n期限为首个回合结束之前。','攻击并命中[指令对象]，或在本回合内攻击并命中不低于4次。\n期限为第四回合结束之前。','使用运用九种武器的强力技能。','清除一切障碍。期限为下一条指令到来之前。\n击杀任一敌人，或消耗一次 Malkuth 保命。']
    for j,body in enumerate(orders):
        body+='\n[回合开始时] '+['未解放','[解放I]','[解放II]','[解放III]'][j]+'时获得。'
        if j<3:body+=f'\n本指令最多可累积{3*(j+1)}层[指令加护]。'
        buff(886350+j,'指令【终端】'+['I','II','III','IV'][j],body,1,886166+j,flavor('指令'))
    def trait(i,title,body,story='',phase=0):
        obj=load('Trait',886141)
        d=obj['Data']['value']
        s=quote(paint(body),lore[story][phase] if story else '')
        d.update(Id=i,Localization_Name=local(i,'title',title),Localization_Des=local(i,'desc',s),
                 BuffsLink=list(dict.fromkeys(map(int,re.findall(r'\[\[buff:(\d+)\]\]',s)))),CreateEvent=None,WakeEvent=None)
        if i==886346:
            immunity=dict(__type='MOD.TraitEvent.Trait_ImmuneBuffOption,Assembly-CSharp',
                          Data=dict(IsOpen=True,BuffType=0,BuffEffectType=0,BuffList=[101,105,113,115,128]))
            d['CreateEvent']=dict(Localization_Functin=dict(TarKey='',SheetKey='',InputText='',Characteristic=None),
                                  Inherent=[immunity],Triggers=[])
        put('Trait',i,obj)
    shield='受到的<color=#79DFFF>法术伤害</color>额外减半。\n本场战斗中，力量、敏捷、智力、意志、体质等基础属性和全部技能值不会因外界因素降低。闪避、速度、体力和对抗区间仍可被削减。'
    aim='[回合开始时] 随机标记良秀以外的1名敌人为'+link(886153)+'。只剩良秀时改为指定良秀。\n优先攻击指令对象。目标失效时优先转向体力最低的其他敌人。\n[对抗失败时] 对指令对象仍能发起攻击，伤害-90%，可被闪避。'
    normal='[回合开始时] 按解放阶段获得一条指令。\n'+'\n'.join(
        name+'　'+link(886350+j) for j,name in enumerate(['未解放','[解放I]','[解放II]','[解放III]']))+'\n'
    trait(886340,'指令之意',normal+aim+'\n每层'+link(886154)+'使对指令对象的伤害+2.5%（至多+20%）。9层时改为对全体+30%。','指令之意')
    trait(886341,'指令执行','每回合仅结算本回合的1条指令。\n[指令完成时] 恢复5点理智值，获得3层[指令加护]。\n[指令未完成时] 获得8层[业]，指令对象下回合获得1层[拼点威力提升]。\n尚未解放时额外获得1层[指令加护]。已有9层时免除[业]。','指令执行')
    trait(886342,'食指父辈 里恩','受到的全部伤害及[震颤]、[破裂]、[沉沦]的影响-50%。\n'+shield+'\n[战斗开始时] 获得'+link(886316)+'。体力不高于55%时锁定于241点，下回合开始时改变模式，清除外来状态，重置[代行]。所有[业]转为[业【福尔图娜】]，再获得10层。','食指父辈')
    weapon='每段随机决定武器，触发对应效果。\n'+'\n'.join(link(j) for j in range(886171,886180))
    special='\n[回合开始时] [代行]达到9层时仅使用<color=#F9CA75>Furioso</color>。速度+250，且不低于200。\n[Furioso攻击后] 重置代行计数，结束所有人的回合。'
    trait(886343,'神谕终端[双蛇杖]','[第一阶段时] 每段武器伤害-1d2。\n'+staff_dodge+'\n每种武器首次使用获得1层[代行]。\n[回合开始时] 第5回合首次保底补满，此后从每次实际发动Furioso起重新计4回合，每补1层获得5层[业]。'+special+'\n首次发动后获得[心-里恩]。下回合获得1层[易损]与2层[威力降低]。\n'+weapon,'神谕终端【双蛇杖】')
    trait(886344,'解放','[回合结束时] 根据[指令加护]层数或剩余体力解放。\n3层或体力不高于95%时获得[解放I]。\n6层或体力不高于85%时获得[解放II]。\n9层或体力不高于75%时获得[解放III]。\n第1、4回合结束时至少达到I、II阶段。\n因体力或回合数强制解放时补足加护，每补1层，下回合获得10层[业]。','解放')
    trait(886345,'镜世界的投射','将第一位编入队伍的调查员认作良秀，不包括伙伴和召唤物。\n良秀持有'+link(886310)+'，二阶段转为'+link(886311)+'。\n[回合开始时] 首回合或有非召唤队友时获得'+link(886313)+'。\n良秀单独入场时获得6层'+link(886312)+'，召唤物不影响单人判定。组队时由其余调查员和伙伴共用，初始层数为12－入场调查员人数。召唤物可被指定为指令对象，无法维持血缘或刃。')
    trait(886346,'速战速决——里恩','免疫昏迷（眩晕）、骨折、魅惑、恐惧、邪眼术和恐惧注入术。无法被缴械，可攻击隐匿目标。行动无法被诱敌等效果取消。前2回合[代行]最多8层。\n行动槽+2。\n[战斗开始时] 最先行动的队员获得1槽。第一阶段自身槽数少于对方总数时，改为对方总数+1。\n[第2阶段开始时] 保留首次加槽，再给行动槽最少的队员1槽。两次均优先选择良秀以外的调查员或伙伴，各发放一次。\n加槽和统计总槽数均不计召唤物。自身槽数不足时补至持平，此后固定。Furioso回合临时变为1槽。\n普通回合从第4槽起装备「不足」。[指令成瘾]时保留前4个攻击槽。')
    trait(886347,'对抗','速度高于里恩且不是[指令对象]时，每个攻击行动可引走1个普通攻击槽。\n单体攻击可点亮起的行动槽指定拆火。同槽速度快者优先，同速先选者优先。\n点里恩则从左往右分配剩余槽，良秀优先，其余按速度降序。\n被<color=#FFDE2D>「女儿」</color>锁定时，良秀无法拦截其他攻击。群攻不能指定槽。')
    trait(886348,'指令之意',aim+'\n改向时排除体力为1的候选人。每层[指令加护]获得1层[守护]（至多9层），每20层'+link(886314)+'少获得1层。每层加护对指令对象伤害+5%（至多+40%），9层时改为对全体+50%。每2回合获得'+link(886318)+'。','指令之意',1)
    trait(886349,'指令执行','每回合仅结算本回合的1条指令。\n[指令完成时] 恢复7点理智值，获得1层[指令加护]。\n[指令未完成时] 获得10层[业【福尔图娜】]并失去1层[指令加护]。使用强力技能的回合改为获得15层并失去3层。\n指令未完成时，指令对象下回合获得2层[拼点威力提升]。','指令执行',1)
    trait(886354,'父辈 里恩[仿造品]','受到的全部伤害及[震颤]、[破裂]、[沉沦]的影响-75%。\n'+shield+'\n解放恢复理智后至少保留15点。\n[第2阶段开始时] 获得'+link(886315)+'与[心-里恩]。假面变为[灼烧着的伤口]。\n将全部[业]转为[业【福尔图娜】]，再获得10层。\n强力技能改为 <color=#F9CA75>Crescendo</color>，体力不高于25%时改为 <color=#F9CA75>Lacrimosa-Crescendo</color>。\n[体力降至10点时] 锁定体力，取消自身剩余行动及反击。\n[下回合开始时] 与良秀位单独对决。','食指父辈',1)
    trait(886355,'神谕终端[双蛇杖]-完全解放','[对抗时] 成功区间+20，困难成功区间+10。\n'+staff_dodge+'\n每种攻击技能首次使用获得1层[代行]，包括<color=#FFDE2D>「女儿」</color>和实际发动的反击。\n[回合开始时] 第2阶段第4回合首次保底补满，此后从每次实际发动Furioso起重新计4回合，每补1层获得5层[业【福尔图娜】]。'+special+'\n下回合获得2层[易损]与3层[威力降低]。\n'+weapon,'神谕终端【双蛇杖】',1)
    # CoverList 改用屋顶说明，技能自身编号保留，分镜、配音和伙伴手牌不受影响。
    for base in range(886121,886135):
        obj=load('BattleSkill',886127 if base==886134 else base)
        d=obj['Data']['value']
        i=base+200 if base!=886134 else base
        # 人类模板会装入所有非覆盖卡。女儿也由屋顶 AI 按编号直接取表，不加入人类公共技能池。
        d.update(Id=i,ShowCheck=[],IsCover=True,HideInSkillSelectList=True,CannotBeCancelled=True)
        lines=[l for l in d['Description']['InputText'].splitlines() if '指令的印记' not in l]
        if base in range(886130,886133):
            loss=20+(base-886130)*10
            lines=[l for l in lines if not ('暴击命中时' in l and '伤害+' in l)]
            lines[1:1]=['[回合开始时] 与所有选中目标各进行1次斗殴对抗。',f'[对抗时] 敌人的闪避类对抗成功区间-{loss}。','[对抗失败时] 每失败1次，本回合获得3层[伤害弱化]。']
        if base==886133:
            d['Name']=local(i,'name','不足之处填补1次')
            lines=[l.replace('3段','2段').replace('反击伤害-80%','反击伤害-95%') for l in lines if not any(ex in l for ex in ['未触发','允许重复','若已抽齐'])]
            pos=next(j for j,l in enumerate(lines) if '[反击时]' in l)
            lines.insert(pos+1,'首段必定抽取尚未获得[代行]的武器，抽齐后随机抽取。第二段从全部9种武器中随机抽取，可与首段重复。未触发不增加计数。')
        if base==886134:
            d['Name']=local(i,'name','女儿，还记得吗？这一招应该只有你能接下了')
            # 9-50 的 134810 是怠惰黄，不能继承模板的蓝色三技能图标。
            icon='rien_skill_134'
            for field,ref in [('BattleSkillIcon','BattleSkillIconReference'),('CustomSkillElementIconPath','CustomSkillElementIconReference')]:
                d[field]='UI/Textures/Icon/Skill/'+icon
                d[ref]['Key']=icon
            stages=lines[next(j for j,l in enumerate(lines) if '[[stage:I]]' in l):]
            lines=['<color=#FFDE2D>锁定良秀｜4段</color>','仅良秀能与本技能对抗。被锁定时，良秀无法拦截其他攻击。良秀不在场时改为其他目标。',
                   '[对抗失败时] 获得1层[灼烧着的伤口]。仍然发动攻击，无法被闪避。',
                   '[使用时] 获得2层[呼吸法]。随机选取一种三技能的武器偏好。','[每段命中时] 施加1层[沉沦]，自身获得1层[呼吸法]。',*stages]
        desc=paint('\n'.join(lines))
        d.update(Description=local(i,'description',desc),BuffsLink=list(dict.fromkeys(map(int,re.findall(r'\[\[buff:(\d+)\]\]',desc)))))
        put('BattleSkill',i,obj)
    # 原生上限 ceil(CON × 0.2)，双蛇杖另加 5。敏捷同时给速度和一半闪避。
    # 原生 ERoleTag.IgnoreCannotSelectLimit，保留战斗规则层的禁选和伙伴原标签。
    boss.update(CharacterName=local(886301,'name','食指父辈-里恩'),CharacterTags=[10],
                BattleTips=[text('拆火｜单攻点选亮框行动槽 → 自己接招，阻止里恩完成指令。','roof.886301.pull',
                                  'Intercept | Outpace Rien and target a lit slot with a single-target attack to take the hit and thwart his Prescript.'),
                            text('点里恩 → 从左往右拆火。须快过里恩，同槽快者优先。','roof.886301.auto',
                                 'Target Rien for automatic interception from left to right. The faster interceptor wins a contested slot.')],
                CharacterDes=local(886301,'tags',' · '.join(boss['CustomTags'])+' · 食指父辈'),Strength=80,Dexterity=40,WillPower=300,
                Constitution=2165,HP_Extra=0,Dodge_Extra=0,Speed_Extra=0)
    boss['Specialist']=dict(Type=2,Ids=list(range(886340,886348)))
    boss['CharacterSkillList']=dict(Type=8,Ids=list(range(886121,886135)))
