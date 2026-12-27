// 只从模组内已经整理的模板、分镜和数值表生成。行动顺序由剧本另行指定。
const assert=require('node:assert/strict'),fs=require('node:fs'),path=require('node:path')
// 只给未标记的双语文案添加状态图标。长词优先，避免“拼点威力降低”再次匹配“威力降低”。
const buffs=[
 [103,'E76160','流血','Bleed'],[104,'F35D50','燃烧','Burn'],
 [887434,'DBC08B','防御害虫【蜚蠊】','Defensive Pests [Cockroaches]'],
 [887435,'DBC08B','皇帝的披风','The Emperor’s Cloak'],
 [887436,'F49250','攻击害虫【蜚蠊】','Offensive Pests [Cockroaches]'],
 [887437,'FFE563','麻痹','Paralysis'],[97264001,'FFA15E','震颤','Tremor'],
 [97264002,'F35D50','震颤·灼热','Tremor - Scorch'],
 [97264008,'8CD6EB','束缚','Bind'],[97264009,'EE827B','威力降低','Power Down'],
 [97264010,'EBC556','呼吸法','Poise'],[97264011,'EE827B','攻击等级降低','Attack Level Down'],
 [97264013,'EE827B','防御等级降低','Defense Level Down'],[97264016,'68ADFF','沉沦','Sinking'],
 [97264017,'EE827B','易损','Fragile'],[97264020,'92D76B','破裂','Rupture'],
 [97264022,'EE827B','拼点威力降低','Clash Power Down'],[97264026,'8CD6EB','充能','Charge'],
 [97264030,'8CD6EB','鲜血屏障','Blood Barrier'],[97264031,'8CD6EB','鲜血护盾','Blood Shield']
]
const dictionaries=[0,1].map(lang=>{
 const terms=new Map(buffs.map(([id,rgb,...names])=>[names[lang],{id,rgb}]))
 const words=[...terms.keys()].sort((a,b)=>b.length-a.length).map(w=>w.replace(/[[\]]/g,'\\$&')).join('|')
 return {terms,pattern:new RegExp(lang?'(?<![A-Za-z])(?:'+words+')(?![A-Za-z])':words,'g')}
})
function annotate(text,lang,self){
 const {terms,pattern}=dictionaries[lang]
 return text.replace(pattern,word=>{
  const {id,rgb}=terms.get(word)
  return id===self?word:'[[buff:'+id+']]<color=#'+rgb+'>'+word+'</color>'
 })
}
const times={
 start:['55D8EF','回合开始时','Turn Start'],end:['55D8EF','回合结束时','Turn End'],
 battle:['55D8EF','战斗开始时','Battle Start'],exit:['BFA4EB','战斗结束时','Battle End'],
 use:['55D8EF','使用时','On Use'],clash:['79CAD7','拼点时','On Clash'],
 win:['A8E96D','拼点胜利','Clash Win'],lose:['EE827B','拼点失败','Clash Loss'],
 hit:['A8E96D','命中时','On Hit'],before:['FFA15E','攻击前','Before Attack'],
 lock:['EE827B','不可改变拼点目标','Clash target locked']
}
const line=(when,cn,en)=>[cn,en].map((s,i)=>{
 if(!when)return s
 const [rgb,...labels]=times[when]
 return '<color=#'+rgb+'>['+labels[i]+']</color>'+(s?' '+s:'')
})
const block=rows=>[0,1].map(lang=>rows.map(row=>row[lang]).join('\n'))
module.exports=function({root,read,entry,put,add,setIcon}){
 const cfg='Project_Depersonal/Assets/Resources/Config/Game/'
 const rules=fs.readFileSync(path.join(root,'src/EmperorRules.cs'),'utf8')
 const moves=Array.from(rules.matchAll(/new Move\((\d+),"([^"]+)",(\d+),(\d+),(\d+),(\d+),(\d+),Kind\.(\w+),(\d+)\)/g),
  ([,id,name,level,cap,power,face,count,coin,bonus])=>({id:+id,name,level:+level,cap:+cap,power:+power,face:+face,count:+count,coin,bonus:+bonus}))
 assert.equal(moves.length,10)
 const monster=read(cfg+'Charator/887480.txt'),role=monster.Data.value
 role.CharacterId=887450
 entry(role,'CharacterName','蜚蠊皇帝','The Cockroach Emperor')
 entry(role,'CharacterDes','皇帝的臣民结成披风。施加负面状态，削减防御害虫【蜚蠊】，为维吉里乌斯接下危险的招式。','His subjects form a cloak. Apply negative effects to deplete Defensive Pests [Cockroaches] and intercept attacks aimed at Vergilius.')
 role.CharacterIconReference.Key='vg945_emperor'
 role.HP_Extra=3041-18
 role.CharacterSkillList.Ids=moves.map(m=>m.id)
 role.AI.CommonActions=[]
 const traits=[
  ['皇帝理智系统：杀了我','Emperor Sanity · Kill Me',[
   line(null,'硬币正面率固定为50%。','Heads chance is fixed at 50%.'),
   line('battle','将理智值设为60。进入第二阶段时再次重置为60。','Set Sanity to 60. Reset it to 60 on entering phase 2.'),
   line('start','理智值不高于50点时，获得8层拼点威力降低和3层威力降低。理智值不高于25点时，改为10层和5层。','At 50 Sanity or less, gain 8 Clash Power Down and 3 Power Down. At 25 or less, gain 10 and 5 instead.'),
   line('win','若对手为调查员，失去5点理智值，本技能对其造成的伤害-40%。','Against an investigator, lose 5 Sanity and deal 40% less damage to them with this skill.'),
   line('lose','根据交锋次数失去理智值（至少3点）。','Lose at least 3 Sanity. Longer clashes cost more Sanity.'),
   line('end','若理智值为0，下回合结束时恢复至60点。','At 0 Sanity, restore Sanity to 60 at the end of the next turn.')
  ]],
  ['皇帝的臣民','Subjects of the Emperor',[
   line('start','获得50层防御害虫【蜚蠊】。本阶段每经过1回合，获得的层数减少3层（至多减少20层）。','Gain 50 Defensive Pests [Cockroaches], reduced by 3 per turn elapsed in this phase (up to 20 fewer).'),
   line(null,'若上回合耗尽，改为获得10层防御等级降低。','If depleted last turn, gain 10 Defense Level Down instead.')
  ]],
  ['皇帝的披风','Cloak of the Emperor',[
   line('start','将皇帝的披风重置为防御害虫【蜚蠊】层数的40倍。','Reset The Emperor’s Cloak to 40 stacks per stack of Defensive Pests [Cockroaches].')
  ]],
  ['皇帝的军势','Armies of the Emperor',[
   line('win','对拼点目标施加3层攻击害虫【蜚蠊】。','Inflict 3 Offensive Pests [Cockroaches] on the clash target.'),
   line('hit','每段额外施加1层攻击害虫【蜚蠊】。','Inflict 1 additional stack of Offensive Pests [Cockroaches] per hit.')
  ]],
  ['皇帝之血','Blood of the Emperor',[
   line(null,'燃烧、流血、震颤、破裂与沉沦造成的生命值损失、理智值损失及混乱值增量减半。','Halve HP loss, Sanity loss and Stagger buildup from Burn, Bleed, Tremor, Rupture and Sinking.'),
   line('start','每损失生命值上限的25%，获得2层威力降低。','Gain 2 Power Down for every 25% of Max HP missing.')
  ]],
  ['皇帝的震怒','Wrath of the Emperor',[
   line(null,'生命值降至上限的50%或陷入混乱时，进入第二阶段（每场战斗限1次）。','Enter phase 2 the first time HP drops to 50% or below or you become Staggered.'),
   line(null,'解除混乱，移除负面状态，将理智值恢复至60点，防御害虫【蜚蠊】重置为50层。','Recover from Stagger, remove negative effects, restore Sanity to 60 and reset Defensive Pests [Cockroaches] to 50 stacks.'),
   line(null,'此后，「皇帝的军势」施加的层数翻倍。','Armies of the Emperor now inflicts twice as many stacks.')
  ]],
  ['适应一切','Adapt to Anything',[
   line(null,'无视隐匿，免疫法术伤害与法术效果。','Ignore concealment and gain immunity to spell damage and spell effects.'),
   line(null,'免疫<color=#D196C7>昏迷</color>、<color=#D196C7>骨折</color>、<color=#D196C7>魅惑</color>与<color=#D196C7>恐惧</color>。','Immune to <color=#D196C7>Unconsciousness</color>, <color=#D196C7>Fracture</color>, <color=#D196C7>Charm</color> and <color=#D196C7>Fear</color>.')
  ]]
 ]
 role.Specialist.Ids=traits.map((_,i)=>887461+i)
 put('Charator',887450,monster)
 traits.forEach(([cn,en,rows],i)=>{
  const data=read(cfg+'Trait/887418.txt'),r=data.Data.value
  entry(r,'Localization_Name',cn,en);entry(r,'Localization_Des',...block(rows).map((s,k)=>annotate(s,k)))
  assert(!r.CreateEvent.Inherent.length&&!r.CreateEvent.Triggers.length)
  put('Trait',887461+i,data)
 })
 for(const [id,cn,en,max,icon,rows] of [
  [887436,'攻击害虫【蜚蠊】','Offensive Pests [Cockroaches]',50,'vg945_swarm',[
   line(null,'每层使生命值上限降低1%（至多50层）。','Reduce Max HP by 1% per stack (up to 50 stacks).'),
   line('start','受到层数×12点固定伤害，优先消耗护盾。','Take 12 fixed damage per stack. Shields absorb this damage first.'),
   line('exit','移除全部层数。','Remove all stacks.')
  ]],
  [887437,'麻痹','Paralysis',99,'vg945_paralysis',[
   line(null,'每层使接下来1枚硬币的威力变为0（至多99层）。','Each stack sets the Coin Power of one upcoming coin to 0 (up to 99 stacks).'),
   line('end','移除全部层数。','Remove all stacks.')
  ]]
 ]){
  const data=read(cfg+'Buff/887432.txt'),r=data.Data.value
  entry(r,'Name',cn,en);entry(r,'Des',...block(rows))
  r.MaxLayer=max;r.IconPathReference.Key=icon
  put('Buff',id,data)
 }
 const dir='分镜工程/蟑螂皇帝/技能/'
 const files=fs.readdirSync(path.join(root,dir)).filter(f=>f.endsWith('.vfx.json')).sort()
 const names=['Fist of the Emperor','Whip and Fist of the Emperor','Devour','Scourge','Cockroach March','Skitter','Sever','Banquet','…Son, aim for the heart.','Shield of the Emperor']
 const hit=(cn,en)=>line('hit',cn,en)
 const intact=(cn,en)=>hit('若本枚硬币未被摧毁，'+cn,'If this coin is intact, '+en)
 const rnd=n=>hit('施加'+n+'层随机异常（燃烧、流血、震颤、破裂或沉沦中的一种）。','Inflict '+n+' stacks of one random effect (Burn, Bleed, Tremor, Rupture or Sinking).')
 // 外层按技能编号，内层按原段号。单段可以有多条独立的命中效果。
 const effects=[
  [[rnd(3)],[rnd(3)]],
  [[rnd(4)],[rnd(4)],[intact('获得5层呼吸法。','gain 5 Poise.')]],
  [[
   hit('目标的攻击害虫【蜚蠊】层数减半，吸收其余负面状态。','Halve the target’s Offensive Pests [Cockroaches] stacks and absorb their other negative effects.'),
   hit('若自身没有防御害虫【蜚蠊】，下回合获得2层威力降低。','If you have no Defensive Pests [Cockroaches], gain 2 Power Down next turn.'),
   intact('额外吸收目标可被夺取的增益。','also steal the target’s transferable buffs.')
  ]],
  [[rnd(4)],[line('before','消耗全部充能，每消耗1层，本段伤害+20%。','Spend all Charge. This hit deals +20% damage per stack spent.')]],
  [2,2,3].map(n=>[hit('另施加'+n+'层攻击害虫【蜚蠊】。','Inflict '+n+' additional stacks of Offensive Pests [Cockroaches].')]),
  [
   ...[2,2].map(n=>[hit('施加'+n+'层震颤。','Inflict '+n+' Tremor.')]),
   [hit('施加3层震颤，有50%概率将其转为震颤·灼热。','Inflict 3 Tremor with a 50% chance to convert it to Tremor - Scorch.')],
   [hit('引爆震颤1次。','Trigger Tremor Burst once.')]
  ],
  ['攻击','防御'].map((s,i)=>[rnd(4),intact('额外施加5层'+s+'等级降低。','also inflict 5 '+(i?'Defense':'Attack')+' Level Down.')]),
  [[intact('移除目标的鲜血屏障与鲜血护盾，施加3层麻痹。','remove the target’s Blood Barrier and Blood Shield and inflict 3 Paralysis.')],
   [intact('恢复自身生命值上限25%的生命值。','recover 25% of your Max HP.')]],
  Array.from({length:4},()=>[rnd(4),intact('额外造成相当于目标生命值上限25%的真实伤害。','deal extra true damage equal to 25% of the target’s Max HP.')]),
  [[line('use','本回合，本技能指向的目标对皇帝造成的攻击技能伤害减半。','This turn, the target of this skill deals half damage to the Emperor with attack skills.')]]
 ]
 moves.forEach(({id,name,level,cap,power,face,count,coin,bonus},i)=>{
  const data=read(cfg+'BattleSkill/887481.txt'),r=data.Data.value
  assert.equal(id,887451+i)
  assert.equal(effects[i].length,count)
  const kind={Normal:['普通','Normal'],Red:['不可摧毁','Unbreakable'],Sever:['截除','Severing']}[coin]
  const lines=[['威力'+power+'＋'+face+'×'+count+'｜'+kind[0]+'硬币｜攻击容量'+cap,
   'Power '+power+' +'+face+' × '+count+' | '+kind[1]+' '+(count===1?'Coin':'Coins')+' | Attack Weight '+cap]]
  if(i===8)lines.unshift(line('lock','',''))
  if(bonus)lines.push(line('clash','对方技能每有1枚不可摧毁硬币，本技能基础威力+'+bonus+'。','Gain +'+bonus+' Base Power per opposing Unbreakable Coin.'))
  if([0,1,3,6,7].includes(i))lines.push(line('use','目标每有1种负面状态，本技能对其造成的伤害+20%（至多+100%）。','Deal +20% damage per distinct negative effect on the target (up to +100%).'))
  if(![2,8,9].includes(i))lines.push(line('use','目标每有2层攻击害虫【蜚蠊】，本技能对其造成的伤害+10%。','Deal +10% damage per 2 stacks of Offensive Pests [Cockroaches] on the target.'))
  if(i===3)lines.push(line('use','获得10层充能。','Gain 10 Charge.'),line('clash','消耗5层充能。','Spend 5 Charge.'))
  if(i===8)lines.push(line('use','获得9层呼吸法。','Gain 9 Poise.'),line('win','额外获得5层呼吸法。','Gain 5 additional Poise.'))
  if(i===9)lines.push(line('win','下回合对目标施加3层束缚。','Inflict 3 Bind on the target next turn.'),line('lose','目标恢复15点理智值。','The target recovers 15 Sanity.'))
  else if(coin!=='Normal')lines.push(i===8?
    line('lose','本技能造成的伤害-80%，无法暴击或造成混乱。下回合获得5层易损。','Deal 80% less damage. This skill cannot critically hit or Stagger. Gain 5 Fragile next turn.'):
    line('lose','本技能造成的伤害-80%，无法造成混乱。','Deal 80% less damage. This skill cannot Stagger.'))
  effects[i].forEach((rows,j)=>{
   const badge='[[stage:'+['I','II','III','IV'][j]+']]　'
   lines.push(rows[0].map(s=>badge+s),...rows.slice(1))
  })
  entry(r,'Name',name,names[i]);entry(r,'Description',...block(lines).map((s,k)=>annotate(s,k)))
  r.TargetSelectDatas[0].TargetType=cap>1?3:2
  r.MaxSelectCount=cap;r.CustomDamage.Value=String(power)
  setIcon(r,'vg945_ke_'+(i+1));put('BattleSkill',id,data)
  const f=dir+files[i]
  assert(files[i].startsWith(String(i+1).padStart(2,'0')+'-'))
  assert.equal(read(f).hits.length,i===9?0:count)
  add(id,f)
 })
}
module.exports.annotate=annotate
