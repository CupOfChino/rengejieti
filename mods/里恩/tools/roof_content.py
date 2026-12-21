"""蜘蛛巢屋顶专用表。伙伴与屋顶共享段落，专用状态按独立编号引用。"""
from rien_markup import pair,lines,at,quote,label,detail,staff_dodge,draw,preference
from rien_traits import heart,weapon_list,order_list,turn_end
from rien_lore import lore
from rien_skills import skill_name,skill_text,titles

blood=pair('无法撤退。有其他非召唤友方存活时，生命值不低于1点。',
           'Cannot flee. HP cannot fall below 1 while another non-summoned ally is alive.')
crown_share=lines(
    pair('良秀单独入场时获得6层（不计召唤物）。','If Ryōshū enters alone, she gains 6 stacks. Summons do not count.'),
    pair('组队时，其他调查员和伙伴共用<color=#EBC556>12－入场调查员人数</color>层（含良秀，不计伙伴和召唤物）。',
         'In a party, the other investigators and companions share <color=#EBC556>12 − the number of investigators</color> stacks. Count Ryōshū, excluding companions and summons.'))
child=skill_name(13)
counter=skill_name(14)
roof_buffs={
    886310:quote(lines(blood,at('对抗时','成功区间+10。','Success range +10.')),(
        '为掌控天杀星刀-阿赖耶识而制作的，良秀独一无二的刀鞘。于不灭的烈火之中所锻造的，阿赖耶的E.G.O。',
        'Ryōshū’s one-of-a-kind sheath, made to master the Star of Heavenly Slaughter — Ālayavijñāna. Alaya’s E.G.O, forged in undying flames.')),
    886311:quote(lines(blood,
        pair('攻击伤害+25%。','Attack damage +25%.'),
        at('回合开始时','里恩每有1层@886317，自身获得1层@97264006和1层@97264012，本回合攻击伤害额外+5%（至多+25%）。',
           'For every 1 @886317 on Rien, gain 1 @97264006 and 1 @97264012 and deal +5% additional attack damage this turn (up to +25%).'),
        at('对抗时','成功区间+20。','Success range +20.')),(
        '只残余模糊自我的，悖论的E.G.O。\n即便看上去只是为了对方，也并非绝对的利他性。\n若要把他人的人生所具有的意义置于自己的人生之上，需要的是绝对的利己心。\n“希望妈妈不要就这样忘记我，但我更不想就这样失去妈妈。”\n“所以请先忘掉我，更珍惜你自己吧。”',
        'A paradoxical E.G.O, with only a hazy trace of self left.\nEven what seems to be done solely for another is never entirely selfless.\nTo place the meaning of another’s life above one’s own takes absolute selfishness.\n“I don’t want you to forget me, Mom. But I want to lose you even less.”\n“So forget me for now, and treasure yourself a little more.”')),
    886312:quote(lines(
        pair('<color=#8CD6EB>最大生命值+15</color>，0层时仍保留至战斗结束。','<color=#8CD6EB>Max HP +15</color>. Persists until combat ends, even at 0 stacks.'),
        crown_share,
        at('受到致命伤害时','若有剩余层数，消耗1层，保留1点生命值，本回合内<color=#8CD6EB>免疫后续伤害</color>。',
           'Spend 1 stack if available to survive with 1 HP and <color=#8CD6EB>prevent further damage</color> this turn.'),
        pair('消耗层数仅在第1阶段视为完成击杀指令。','Spending a stack counts as a kill for Prescripts only in Phase 1.'),
        at('下回合开始时','本次获救的持有者<color=#A8E96D>恢复全部生命值</color>。','Saved holders <color=#A8E96D>recover all HP</color>.'),
        at('战斗结束时','若胜利，持有者<color=#A8E96D>恢复50点理智值</color>（含0层）。随后移除本效果。',
           'On victory, holders <color=#A8E96D>recover 50 SAN</color>, even at 0 stacks. Then remove this effect.')),(
        '虽不完整、但仍具统治王国之力的碎片\n巴士有12个人，倒下了有替补，咱们当然也可以:)',
        'An incomplete fragment that still holds the power to rule a kingdom.\nThere are 12 people on the bus. If they get substitutes when they fall, so do we :)')),
    886313:lines(pair('造成的伤害+100%。生命值不低于1点，不会因伤害陷入混乱。',
                     'Damage +100%. HP cannot fall below 1. Damage cannot Stagger you.'),
        at('回合开始时','首回合必定获得，此后仅在有其他非召唤友方存活时获得。',
           'Always gained on the first turn. On later turns, requires another living non-summoned ally.'),
        at('对抗时','成功区间+10，失败区间-10。','Success range +10, failure range -10.'),
        at('对抗失败','仍可攻击，目标仍可闪避。','Still attack. The target can evade.'),
        at('命中时','恢复相当于目标实际损失生命值10%的生命值（每次攻击行动至多100点）。',
           'Recover 10% of the HP the target actually lost (up to 100 HP per attack action).'),turn_end),
    886314:quote(lines(pair('至多200层。','Up to 200 stacks.'),
        at('回合开始时','每10层获得1层@97264013，每20层获得1层@97264017，每40层获得1层@97264022。',
           'Gain 1 @97264013 per 10 stacks, 1 @97264017 per 20 stacks and 1 @97264022 per 40 stacks.')),(
        'O Fortúna velut luna statu variabilis\n（哦，命运，像月亮般变化无常）','O Fortúna velut luna statu variabilis\n(O Fortune, fickle as the moon)')),
    886315:quote(pair('本回合内击杀@886153。消耗@886312的层数不算击杀。',
                       'Kill the @886153 this turn. Spending a stack of @886312 does not count as a kill.'),(
        '“每当指令无法执行时，终端发出的哔哔声便会不断加快。”\n“在那急迫的声音之中，我的心率似乎也在不断上升。”',
        '“Whenever I can’t carry out a Prescript, the terminal beeps faster and faster.”\n“Amid that frantic beeping, I can feel my heart racing too.”')),
    886316:quote(lines(pair('造成的伤害-15%。','Damage -15%.'),
        at('回合开始时','获得5层@97264013。','Gain 5 @97264013.')),lore('状态.里恩的假面')),
    886317:quote(lines(pair('至多5层。造成的伤害-25%（不随层数叠加）。','Up to 5 stacks. Damage -25% regardless of stacks.'),
        at('回合开始时','获得5层@97264011和5层@97264013，每层随机获得1层@104或@103。',
           'Gain 5 @97264011 and 5 @97264013. For each stack, randomly gain 1 stack of @104 or @103.'),
        at('受到攻击时','受到施加@104或@103的技能伤害+10%，同时施加两者时改为+15%。',
           'Take +10% damage from skills that inflict @104 or @103, or +15% if they inflict both.')),lore('状态.灼烧着的伤口')),
    886318:quote(lines(pair('速度+25。每次施加的@97264016层数+1。','Speed +25. Inflict 1 more @97264016 with each application.'),
        pair('Furioso系列技能造成的伤害+30%。','Furioso skills deal +30% damage.'),
        at('回合开始时',f'若@886319未满，使用{child[0]}。',f'If @886319 is not full, use {child[1]}.'),
        at('暴击命中时','本段伤害+25%。','This hit deals +25% damage.'),turn_end),lore('状态.指令成瘾')),
    886319:quote(lines(pair('至多9层，前2回合至多8层。','Up to 9 stacks, limited to 8 for the first 2 turns.'),
        pair('第1阶段每种武器首次抽到时获得1层。','In Phase 1, gain 1 stack on the first draw of each weapon.'),
        pair(f'第2阶段每种攻击技能首次发动时获得1层，包括{child[0]}和{counter[0]}。',
             f'In Phase 2, gain 1 stack the first time each attack skill activates, including {child[1]} and {counter[1]}.'),
        at('回合开始时','达到9层时使用Furioso系列技能。','At 9 stacks, use a Furioso skill.'),
        at('攻击后','使用Furioso系列技能后清空层数并重置记录。','After a Furioso attack, clear all stacks and reset the record.')),lore('状态.代行【赫尔墨斯】')),
    886356:lines(pair('至多10层。每层使造成的伤害-10%。','Up to 10 stacks. Deal 10% less damage per stack.'),turn_end),
    886357:heart(True)
}
for j,task in enumerate((
    pair('本回合内命中@886153。','Hit the @886153 this turn.'),
    pair('本回合内命中@886153，或累计命中4次。','Hit the @886153 or land 4 hits this turn.'),
    pair('本回合内使用Furioso-Replica。','Use Furioso-Replica this turn.'),
    pair('本回合内击杀任一敌人，或使敌人消耗1层@886312。','Kill an enemy or make one spend 1 stack of @886312 this turn.'))):
    cap=(j+1)*3
    roof_buffs[886350+j]=quote(lines(task,
        pair(f'本指令可使@886154累积至{cap}层。',f'This order can raise @886154 to {cap} stacks.') if j<3 else None),
        lore('状态.指令'))

def resist(percent):
    return lines(pair(f'受到的伤害及@97264001、@97264020、@97264016的影响-{percent}%。<color=#79DFFF>法术伤害</color>额外减半。',
                      f'Reduce damage taken and the effects of @97264001, @97264020 and @97264016 by {percent}%. Halve incoming <color=#79DFFF>magic damage</color> again.'),
        pair('基础属性和全部技能值不会因外界效果降低。闪避、速度、生命值和对抗区间仍可降低。',
             'Base attributes and skill values cannot be reduced by outside effects. Evade, Speed, HP and clash ranges can still be reduced.'),
        pair('每回合累计损失的生命值首次达到20点时，获得@97264028。治疗不抵消累计损失。',
             'The first time each turn you lose a total of 20 HP or more, gain @97264028. Healing does not reduce this total.'))

def aim(second):
    return lines(
        pair('随机指定良秀以外的1名敌人为@886153并优先攻击。无其他目标时指定良秀。',
             'Designate 1 random enemy other than Ryōshū as the @886153 and prioritize them. Choose Ryōshū if no one else is available.'),
        pair('目标失效时优先改为生命值最低的其他敌人。','If the target becomes unavailable, prioritize another enemy with the lowest HP.'),
        pair('重新指定时，跳过仅剩1点生命值的其他敌人。','Skip other enemies at 1 HP when reassigning the target.') if second else None,
        at('对抗失败','仍可攻击指令对象，本段伤害-90%，目标仍可闪避。',
           'Still attack the designated target. This hit deals -90% damage and can be evaded.'))

def oracle(second):
    turn=4 if second else 5
    karma=886314 if second else 97264019
    penalty=2 if second else 1
    return lines(
        pair('每段伤害骰点数-1d2。','Subtract 1d2 from each hit’s damage roll.') if not second else None,
        draw,preference(karma),
        pair('每种攻击技能首次发动时获得1层@886319。','Gain 1 @886319 the first time each attack skill activates.') if second else
        pair('每种武器首次抽到时获得1层@886319。','Gain 1 @886319 the first time each weapon is drawn.'),
        at('回合开始时',f'本阶段第{turn}回合将@886319补至9层，按补足的层数每层获得5层@{karma}。每次使用Furioso系列技能后，改在4回合后补满。',
           f'On turn {turn} of this phase, fill @886319 to 9 stacks. Gain 5 @{karma} per missing stack. Using a Furioso skill resets the next refill to 4 turns later.'),
        pair('达到9层时，本回合仅使用Furioso系列技能，速度+250且不低于200。',
             'At 9 stacks, use only a Furioso skill this turn. Speed +250, to a minimum of 200.'),
        staff_dodge,
        at('对抗时','成功区间+20，困难成功区间+10。','Success range +20, hard success range +10.') if second else None,
        at('攻击后','使用Furioso系列技能后，清空@886319并结束本回合。','After a Furioso attack, clear @886319 and end the turn.'),
        None if second else pair('本场首次使用后获得@886357。','Gain @886357 after the first such attack this battle.'),
        pair(f'下回合获得{penalty}层@97264017和{penalty+1}层@97264009。',f'Gain {penalty} @97264017 and {penalty+1} @97264009 next turn.'),
        weapon_list)

roof_traits={
    886340:('指令之意','Will of the Prescript',lines(
        at('回合开始时','按解放阶段获得指令。','Receive a Prescript based on the current Unlock stage.'),order_list(886350),aim(False),
        at('攻击前','每层@886154使对指令对象的伤害+2.5%（至多+20%），达到9层时改为对全体伤害+30%。',
           'Deal +2.5% damage to the designated target per @886154 (up to +20%). At 9 stacks, deal +30% to all targets instead.')),'指令之意'),
    886341:('指令执行','Execute the Prescript',lines(
        at('回合结束时','结算本回合的指令。','Resolve this turn’s Prescript.'),
        at('指令完成时','恢复5点理智值，获得3层@886154。','Recover 5 SAN and gain 3 @886154.'),
        at('指令未完成时','获得8层@97264019，若已持有9层@886154则免除。尚未解放时获得1层@886154。\n@886153下回合获得1层@97264021。',
           'Gain 8 @97264019 unless already at 9 @886154. If still locked, gain 1 @886154.\nThe @886153 gains 1 @97264021 next turn.')),'指令执行'),
    886342:('食指父辈 里恩','Rien, Father of the Index',lines(resist(50),
        at('战斗开始时','获得@886316。','Gain @886316.'),
        pair('生命值首次降至上限的55%时，锁定在241点。下回合进入第2阶段，移除外来状态并清空@886319。',
             'At 55% max HP, lock HP at 241. Enter Phase 2 next turn, removing external effects and clearing @886319.'),
        pair('将全部@97264019转为@886314，额外获得10层。','Convert all @97264019 to @886314 and gain 10 more stacks.')),'食指父辈'),
    886343:('神谕终端【双蛇杖】','Oracle Terminal [Caduceus]',oracle(False),'神谕终端【双蛇杖】'),
    886344:('解放','Unlock',lines(
        at('回合结束时','第1阶段达到条件时直接解放至对应阶段。','In Phase 1, reach the highest Unlock stage available.'),
        pair('@886163　@886154达到3层、生命值不高于95%或第1回合结束。','@886163　Reach 3 @886154, fall to 95% HP or finish turn 1.'),
        pair('@886164　@886154达到6层、生命值不高于85%或第4回合结束。','@886164　Reach 6 @886154, fall to 85% HP or finish turn 4.'),
        pair('@886165　@886154达到9层或生命值不高于75%。','@886165　Reach 9 @886154 or fall to 75% HP.'),
        pair('因生命值或回合数解放时补足加护，下回合按补足的层数每层获得10层@97264019。',
             'Unlocking through HP or turn count fills missing Blessing stacks. Gain 10 @97264019 per stack filled next turn.')),'解放'),
    886345:('镜世界的投射','Mirror World Projection',lines(
        pair('首位编入队伍的调查员视为良秀。召唤物可被指定为指令对象。',
             'The first investigator in the party takes Ryōshū’s place. Summons can be designated as Prescript targets.'),
        at('战斗开始时','良秀获得@886310。单独入场时，良秀获得6层@886312（不计召唤物）。',
           'Ryōshū gains @886310. If alone, she also gains 6 @886312. Summons do not count.'),
        pair('组队时，其余调查员和伙伴共用@886312，初始层数为12－入场调查员人数。',
            'In a party, the other investigators and companions share @886312, starting with 12 − the number of investigators.'),
        at('第2阶段开始时','良秀的血缘转为@886311。','Ryōshū’s Blood Ties become @886311.'),
        at('回合开始时','首回合或有其他非召唤友方存活时，良秀获得@886313。','Ryōshū gains @886313 on the first turn or while another non-summoned ally is alive.')),None),
    886346:('速战速决——里恩','Swift Resolution — Rien',lines(
        pair('免疫@101、骨折、魅惑、@128、邪眼术和恐惧注入术。无法被缴械，可攻击隐匿目标。行动无法被取消。',
             'Immune to @101, Fracture, Charm, @128, Evil Eye and Instill Fear. Cannot be disarmed. Can target hidden enemies. Actions cannot be canceled.'),
        pair('行动槽+2。双方计算与分配行动槽时均不计召唤物，额外行动槽优先分给良秀以外的调查员或伙伴。',
             'Gain 2 action slots. Summons do not count toward slot totals or allocation. Extra slots favor investigators and companions other than Ryōshū.'),
        at('战斗开始时','对方速度最快的队员获得1槽。第1阶段对方总槽数超过自身基础槽数时，自身槽数改为对方总数+1。',
           'The fastest opposing member gains 1 slot. In Phase 1, if the opposing side has more slots than Rien’s base total, he gains enough to exceed their total by 1.'),
        at('第2阶段开始时','保留开场加槽，行动槽最少的队员再获得1槽。自身槽数至少与对方总数持平，此后固定。',
           'Keep the opening slot. The opposing member with the fewest slots gains 1 more. Rien’s slot count rises to match their total if needed, then stays fixed.'),
        pair(f'普通回合从第4槽起装备{counter[0]}。持有@886318时优先保留4个攻击槽。使用Furioso系列技能时仅保留1槽。',
             f'Normally equip {counter[1]} from slot 4 onward. Reserve up to 4 attack slots with @886318. Use only 1 slot on Furioso turns.')),None),
    886347:('对抗','Interception',lines(
        pair('速度高于里恩且未被指定为@886153时，每次攻击可使里恩的1个普通攻击改以自身为目标。',
             'If faster than Rien and not the @886153, each attack can redirect 1 of his regular attacks to you.'),
        pair('单体攻击可指定行动槽，群攻无法指定。同槽速度快者优先，同速时先选者优先。',
             'Only single-target attacks can select a slot. Faster interceptors take priority. Ties favor the first to choose.'),
        pair(f'被{child[0]}锁定时，良秀无法拦截其他攻击。',f'While targeted by {child[1]}, Ryōshū cannot intercept other attacks.')),None),
    886348:('指令之意','Will of the Prescript',lines(
        at('回合开始时','每层@886154获得1层@97264005，每20层@886314少获得1层。每2回合获得@886318。',
           'For each @886154, gain 1 @97264005. Gain 1 fewer per 20 @886314. Gain @886318 every 2 turns.'),aim(True),
        at('攻击前','每层加护使对指令对象的伤害+5%（至多+40%），达到9层时改为对全体伤害+50%。',
           'Deal +5% damage to the designated target per Blessing (up to +40%). At 9 stacks, deal +50% to all targets instead.')),'指令之意'),
    886349:('指令执行','Execute the Prescript',lines(
        at('回合结束时','结算@886315。','Resolve @886315.'),
        at('指令完成时','恢复7点理智值，获得1层@886154。','Recover 7 SAN and gain 1 @886154.'),
        at('指令未完成时','获得10层@886314，失去1层@886154。本回合使用过Furioso系列技能时，改为获得15层并失去3层。\n@886153下回合获得2层@97264021。',
           'Gain 10 @886314 and lose 1 @886154. If a Furioso skill was used this turn, gain 15 and lose 3 instead.\nThe @886153 gains 2 @97264021 next turn.')),'指令执行'),
    886354:('父辈 里恩[仿造品]','Father Rien [Replica]',lines(resist(75),
        pair('强力技能转为Furioso[Crescendo]，生命值不高于上限的25%时转为Furioso [Lacrimosa-Crescendo]。',
             'Use Furioso[Crescendo] as the special skill. At 25% max HP or less, it becomes Furioso [Lacrimosa-Crescendo].'),
        at('第2阶段开始时','获得@886315与@886357，假面转为@886317。将全部@97264019转为@886314，额外获得10层。',
           'Gain @886315 and @886357. The mask becomes @886317. Convert all @97264019 to @886314 and gain 10 more stacks.'),
        at('回合开始时','解放恢复理智值后，理智值不低于15点。','After Unlock restores SAN, retain at least 15 SAN.'),
        at('生命值降至10点时','锁定生命值，取消自身剩余行动及反击。下回合与良秀单独对决。',
           'Lock HP and cancel all remaining actions and counters. Duel Ryōshū alone next turn.')),'食指父辈'),
    886355:('神谕终端【双蛇杖】－完全解放','Oracle Terminal [Caduceus] - Fully Unlocked',oracle(True),'神谕终端【双蛇杖】')
}

def install(dest,boss,read,save,text,register,sources):
    def load(kind,i):
        return read(dest/f'Game/{kind}/{i}.txt')
    def put(kind,i,obj):
        save(dest/f'Game/{kind}/{i}.txt',obj)
    def local(i,field,content):
        return text(content[0],f'roof.{i}.{field}',content[1])
    templates={886316:886151,886317:886152,886318:886157,886319:886156,886357:886158,
               **{886350+j:886166+j for j in range(4)}}
    for i,body in roof_buffs.items():
        obj=load('Buff',templates.get(i,886153))
        d=obj['Data']['value']
        cap={886312:12,886314:200,886317:5,886319:9,886356:10}.get(i,1)
        d.update(Id=i,MaxLayer=cap,Name=local(i,'name',label(i)),Des=local(i,'desc',body),
                 BuffEffectType=2 if i in (886314,886317,886356) else 1,IsDeathClear=True,Events=[],Arrts=[])
        if 886310<=i<=886315 or i==886356:
            key='rien_roof_'+str(i)
            register(sources/'状态'/(label(i)[0]+'.png'),'BuffIcon',key,1007)
            d.update(IconPathReference=dict(ReferenceType=1007,Key=key),IconPath='UI/Textures/Icon/Buff/'+key)
        put('Buff',i,obj)
    for i,(title,en,body,story) in roof_traits.items():
        obj=load('Trait',886141)
        d=obj['Data']['value']
        if story:body=quote(body,lore(story,1 if i in (886348,886349,886354,886355) else 0))
        d.update(Id=i,Localization_Name=local(i,'title',(title,en)),CreateEvent=None,WakeEvent=None)
        detail(d,i,'Localization_Des',body,f'roof.{i}.desc',text)
        if i==886346:
            immunity=dict(__type='MOD.TraitEvent.Trait_ImmuneBuffOption,Assembly-CSharp',
                          Data=dict(IsOpen=True,BuffType=0,BuffEffectType=0,BuffList=[101,105,113,115,128]))
            d['CreateEvent']=dict(Localization_Functin=dict(TarKey='',SheetKey='',InputText='',Characteristic=None),
                                  Inherent=[immunity],Triggers=[])
        put('Trait',i,obj)
    # CoverList 仅隐藏屋顶卡。原技能编号沿用于分镜、配音和伙伴手牌。
    for base in range(886121,886135):
        obj=load('BattleSkill',886127 if base==886134 else base)
        d=obj['Data']['value']
        i=base+200 if base!=886134 else base
        d.update(Id=i,ShowCheck=[],IsCover=True,HideInSkillSelectList=True,CannotBeCancelled=True)
        if base==886133:d['Name']=local(i,'name',titles[14])
        if base==886134:
            d['Name']=local(i,'name',titles[13])
            icon='rien_skill_134'
            for field,ref in [('BattleSkillIcon','BattleSkillIconReference'),('CustomSkillElementIconPath','CustomSkillElementIconReference')]:
                d[field]='UI/Textures/Icon/Skill/'+icon
                d[ref]['Key']=icon
        detail(d,i,'Description',skill_text(base-886121,True),f'roof.{i}.description',text)
        put('BattleSkill',i,obj)
    boss.update(CharacterName=local(886301,'name',('食指父辈-里恩','Rien, Father of the Index')),CharacterTags=[10],
                BattleTips=[local(886301,'pull',('拆火｜单攻点选亮框行动槽 → 自己接招，阻止里恩完成指令。',
                                                'Intercept | Target a lit slot with a single-target attack to take the hit and thwart Rien’s Prescript.')),
                            local(886301,'auto',('点里恩 → 从左往右拆火。须快过里恩，同槽快者优先。',
                                                'Target Rien to intercept from left to right. You must outpace him. The faster interceptor wins.'))],
                CharacterDes=local(886301,'tags',(' · '.join(boss['CustomTags'])+' · 食指父辈','Proxy · Finger · Index · House of Spiders · Index Father')),
                Strength=80,Dexterity=40,WillPower=300,Constitution=2165,HP_Extra=0,Dodge_Extra=0,Speed_Extra=0)
    boss['Specialist']=dict(Type=2,Ids=list(range(886340,886348)))
    boss['CharacterSkillList']=dict(Type=8,Ids=list(range(886121,886135)))
