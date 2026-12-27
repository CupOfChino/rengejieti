// 只向空目录输出。正式表按需手动复核并替换，不覆盖作者的分镜和独立模型。
'use strict'
const fs=require('node:fs'), path=require('node:path'), assert=require('node:assert/strict')
const {root,read,soundId}=require('./materials.cjs')
const emperor=require('./emperor.cjs')
if(!process.argv[2])throw Error('请指定新建的输出目录')
const out=path.resolve(process.argv[2])
fs.mkdirSync(out)
function save(name,obj){
 const file=path.join(out,name)
 fs.mkdirSync(path.dirname(file),{recursive:true})
 fs.writeFileSync(file,JSON.stringify(obj,null,2)+'\n',{flag:'wx'})
}
const page=fs.readFileSync(path.join(root,'设计/血之洗礼/技能审阅.html'),'utf8').split('<script>')[1]
const review=require('node:vm').runInNewContext(page.slice(0,page.indexOf('let current='))+
 page.slice(page.indexOf('function draft()'),page.indexOf("$('export').onclick"))+';draft()',{}, {timeout:1000})
const source='参考/常态助战/',old=read(source+'词库.json'),texts={}
const redirect=s=>s.replace(/885431/g,'97264030').replace(/885432/g,'97264029').replace(/8854(\d\d)/g,'8874$1')
 .replace(/valenna\./g,'vg945.').replace(/vergilius_/g,'vg945_')
function from(type,id){
 return JSON.parse(redirect(JSON.stringify(read(source+'表/'+type+'/'+id+'.txt'))))
}
function entry(row,field,zh,en){
 assert(zh&&en,field)
 row[field]={TarKey:'',SheetKey:'',InputText:zh,Characteristic:null,english:en}
}
const rows=new Map()
function put(type,id,data){
 const row=data.Data.value
 if(row.Id)row.Id=id
 for(const [field,value] of Object.entries(row)){
  if(value&&value.InputText){
   const key='vg945.'+type+'.'+id+'.'+field
   const sourceKey=value.TarKey.replace('vg945.','valenna.').replace('8874','8854')
   const en=value.english||old[sourceKey]?.en
   assert(en,key)
   texts[key]=[value.InputText,redirect(en)]
   delete value.english
   value.TarKey=key
  }
 }
 if(row.BuffsLink)row.BuffsLink=[...new Set(Object.values(row).flatMap(v=>
  Array.from((v?.InputText||'').matchAll(/\[\[buff:(\d+)\]\]/g),m=>Number(m[1]))))]
 assert(!/8854\d\d|885140|valenna\.|vergilius_/.test(JSON.stringify(row)),type+id)
 rows.set(type+'/'+id,row)
 save('Project_Depersonal/Assets/Resources/Config/Game/'+type+'/'+id+'.txt',data)
}
function describe(row,p,n='Name',d='Description'){
 entry(row,n,p.zh,p.en)
 entry(row,d,p.description,p.descriptionEn)
}
const [ego,form,blind,shin,heart]=review.statuses
for(const [id,p,cn,en] of [[887431,form,'血之洗礼','Baptism of Blood'],[887432,blind,'盲血','Blinding Blood'],[887433,heart,'心——猩红视线','Shin — The Red Gaze']]){
 const data=from('Buff',885433),b=data.Data.value
 describe(b,{...p,zh:cn,en},'Name','Des')
 if(id===887431)b.IconPathReference.Key='vg945_baptism'
 if(id===887432){b.BuffEffectType=2;b.MaxLayer=5;b.IconPathReference.Key='vg945_blind'}
 if(id===887433)b.IconPathReference.Key='vg945_heart'
 put('Buff',id,data)
}
for(const [id,zh,en,cap,key,desc,descEn] of [
 [887434,'防御害虫【蜚蠊】','Defensive Pests [Cockroaches]',50,'vg945_shell',
  '至多50层。每层抵消1层敌方施加的负面状态，特殊标记、威力降低和自身施加的状态除外。\n耗尽后，下回合不再获得本状态，改为获得10层防御等级降低。',
  'Up to 50 stacks. Each stack blocks 1 stack of a negative effect from enemies. Special marks, Power Down and self-inflicted effects are unaffected.\nWhen depleted, gain 10 Defense Level Down instead of this effect next turn.'],
 [887435,'皇帝的披风','The Emperor’s Cloak',2000,'bus97264_protection',
  '每层抵消1点伤害（至多2000层）。\n<color=#55D8EF>[回合开始时]</color> 将护盾重置为防御害虫【蜚蠊】层数×40。',
  'Each stack absorbs 1 damage (up to 2000 stacks).\n<color=#55D8EF>[Turn Start]</color> Reset the shield to 40 points per stack of Defensive Pests [Cockroaches].']
]){
 const data=from('Buff',885433),b=data.Data.value
 entry(b,'Name',zh,en);entry(b,'Des',emperor.annotate(desc,0,id),emperor.annotate(descEn,1,id))
 b.BuffEffectType=1;b.MaxLayer=cap;b.IconPathReference.Key=key
 put('Buff',id,data)
}
const sword=from('Item',885410)
const blade=sword.Data.value,spec=review.weapons[0]
describe(blade,{...spec,description:spec.description+'\n神话武器，不可卸下。',
 descriptionEn:spec.descriptionEn+'\nMythical weapon. Cannot be unequipped.'},'ItemName','ItemEffectDes')
blade.IsCantDisboard=true
blade.MythicalId=887410
blade.ItemAttrValue=[...new Set([3,...blade.ItemAttrValue])]
blade.TagList=[...new Set([...blade.TagList,'Bus.NoMythicalSettlement'])]
// 武器详情和普通物品详情使用同一词条，保留高温装置的溢出规则。
blade.EquipmentConfigData.OverrideDesc=blade.ItemEffectDes
put('Item',887410,sword)
const icon='vg945_gladius_card',projection='vg945_gladius_projection'
const relic={
 Icon:'UI/Textures/Icon/MythologicalObj/'+icon,IconReference:{ReferenceType:1005,Key:icon},
 ProjectionIcon:'UI/Textures/Icon/MythologicalObj/'+projection,ProjectionIconReference:{ReferenceType:1005,Key:projection},
 Index:887410,ItemId:887410,
 TriggerEven:{TriggerTiming:0,UIChange:506,Opts:[{__type:'MOD.MythicalItemEven.AddExtraOption,Assembly-CSharp',
 ItemList:[887410],_baseKey:'887410'}]},DefaultUnLock:false
}
entry(relic,'Localization_Name',spec.zh,spec.en)
entry(relic,'Localization_Des',...texts['vg945.Item.887410.ItemDes'])
entry(relic,'Localization_Effct',
 '斗殴+10，目标闪避成功区间-10至-20。\n命中施加1层高温装置。\n每回合首次命中额外施加1层，触发燃烧1次。\n每溢出2层燃烧，施加1层高温装置。\n不可卸下。',
 'Brawl +10. Target Dodge range −10 to −20.\nOn hit, inflict 1 High Temperature Device. The first hit each turn inflicts 1 extra stack and triggers Burn.\nEvery 2 excess Burn inflict 1 High Temperature Device. Cannot be unequipped.')
put('MythicalItem',887410,{Data:{__type:'MOD.MythicalItemData,Assembly-CSharp',value:relic}})
const start='<color=#55D8EF>[回合开始时]</color> ',turn='<color=#55D8EF>[Turn Start]</color> '
for(const id of [11,12,13,14,15,16,17,18,21,22]){
 const data=from('Trait',885400+(id===21?12:id===22?15:id)),r=data.Data.value
 const des=(zh,en)=>entry(r,'Localization_Des',zh,en)
 if(id===12)des('仅攻击蜚蠊皇帝。免疫混乱与[[buff:97264003]]<color=#FFA15E>震颤引爆</color>引发的混乱。',
 'Only attacks the Cockroach Emperor. Immune to Confusion and Stagger from [[buff:97264003]]<color=#FFA15E>Tremor Burst</color>.')
 if(id===13)des([
  '斗殴检定获得1颗奖励骰，困难成功和大成功区间各+10。',
  '<color=#EE827B>[受到攻击时]</color> 敌方对自身使用技能或反击时，在首次检定前对其施加1层[[buff:97264023]]<color=#EE827B>虚弱</color>（每次行动至多1次）。',
  '<color=#A8E96D>[闪避成功时]</color> 以「灼热切割」反击。绽放后改用血刃反击1次（1d6＋DB），命中时固定施加1层[[buff:103]]<color=#E76160>流血</color>。两种反击造成的伤害均-50%。',
  '<color=#55D8EF>[回合结束时]</color> 对生命值不低于上限50%的敌人，下回合施加3层[[buff:97264008]]<color=#8CD6EB>束缚</color>。'
 ].join('\n'),[
  'Gain 1 bonus die on Brawl checks and +10 to both Hard Success and Critical Success ranges.',
  '<color=#EE827B>[When Attacked]</color> Before the first check of an enemy skill or counter targeting you, inflict 1 [[buff:97264023]]<color=#EE827B>Feeble</color> on the attacker (once per action).',
  '<color=#A8E96D>[On Evade]</color> Counter with Scorching Slash. After manifesting E.G.O, counter with one blood blade strike (1d6 + DB) that inflicts exactly 1 [[buff:103]]<color=#E76160>Bleed</color> on hit. Both counters deal 50% less damage.',
  '<color=#55D8EF>[Turn End]</color> Inflict 3 [[buff:97264008]]<color=#8CD6EB>Bind</color> next turn on each enemy at or above 50% Max HP.'
 ].join('\n'))
 if(id===14){
  const original=old['valenna.Trait.885414.Localization_Des']
  const recolor=s=>redirect(s).replaceAll('[[buff:97264030]]<color=#E76160>','[[buff:97264030]]<color=#8CD6EB>')
  des(recolor(original.zh),recolor(original.en))
 }
 if(id===15)des(start+'将全体友方的[[buff:97264030]]<color=#8CD6EB>鲜血屏障</color>重置为600层（含召唤物）。',
 turn+'Reset [[buff:97264030]]<color=#8CD6EB>Blood Barrier</color> to 600 stacks on all allies, including summons.')
 if(id===17)des(shin.description,shin.descriptionEn)
 if(id===18){
  entry(r,'Localization_Name','绽放E.G.O－血之洗礼','Manifest E.G.O — Baptism of Blood')
  des(ego.description,ego.descriptionEn)
 }
 if(id===21)des(start+'全体友方恢复2点理智值。',turn+'All allies recover 2 Sanity.')
 if(id===22)des(start+'将自身的[[buff:97264030]]<color=#8CD6EB>鲜血屏障</color>重置为60层，其他友方重置为10层（含召唤物）。',
 turn+'Reset [[buff:97264030]]<color=#8CD6EB>Blood Barrier</color> to 60 stacks on self and 10 on all other allies, including summons.')
 put('Trait',887400+id,data)
}
function setIcon(skill,key){
 skill.BattleSkillIconReference.Key=skill.CustomSkillElementIconReference.Key=key
 skill.BattleSkillIcon=skill.CustomSkillElementIconPath='UI/Textures/Icon/Skill/'+key
}
const attacks=[]
for(let i=1;i<=9;i++){
 const data=from('BattleSkill',885400+Math.min(i,5)),r=data.Data.value
 r.ShowCheck[0].SelfTraitFilter.TraitFilter[0].TraitId=887413
 r.CanShowInUnselectSkillList=false
 if(i<=5){
  const original=old['valenna.BattleSkill.'+(885400+i)+'.Description']
  const cn=redirect(original.zh).replaceAll('随后使其燃烧减少1层','随后使其[[buff:104]]<color=#F35D50>燃烧</color>减少1层')
  const en=redirect(original.en)
  const mang=i===4?1:i===5?2:0
  if(mang)entry(r,'Description',
   cn.replace('本技能获得[[buff:97264018]]','本技能获得'+mang+'层[[buff:97264018]]'),
   en.replace('With this [[buff:97264018]]<color=#F9CA75>Mang</color>,','With '+mang+' [[buff:97264018]]<color=#F9CA75>Mang</color> from this skill,'))
  else entry(r,'Description',cn,en)
 }else{
  const p=review.skills[i-6]
  assert.equal(p.id,887400+i)
  describe(r,p)
  r.ShowPriority=10+p.tier
  r.MaxSelectCount=[3,4,5,4][i-6]
  setIcon(r,'vg945_move_'+i)
 }
 attacks.push(887400+i)
 put('BattleSkill',887400+i,data)
}
const change=from('BattleSkill',885405),action=change.Data.value
Object.assign(action,{ActionType:2,SkillType:2,MaxSelectCount:1,NeedDice:false,NeedDamage:false,CustomDamage:null,
 EffectList:[{Trigger:5,EffectChecks:[],EffectOption:[],AnyCheckReach:false}],CanShowInUnselectSkillList:true})
action.ShowCheck[0].SelfTraitFilter.TraitFilter[0].TraitId=887421
action.TargetSelectDatas[0].TargetType=1
setIcon(action,'vg945_manifest')
entry(action,'Name','绽放E.G.O－血之洗礼','Manifest E.G.O — Baptism of Blood')
entry(action,'Description','<color=#55D8EF>[使用时]</color> 获得[[buff:887431]]<color=#FF8783>血之洗礼</color>，替换攻击手牌。每场战斗限1次。',
 '<color=#55D8EF>[On Use]</color> Gain [[buff:887431]]<color=#FF8783>Baptism of Blood</color> and replace your attack hand. Once per battle.')
put('BattleSkill',887419,change)
for(const partner of [false,true]){
 const data=from('Charator',885400),c=data.Data.value
 c.CharacterSkillList.Ids=[...attacks]
 if(partner){
  data.Data.__type='PartnerData,Assembly-CSharp'
  Object.assign(c,{HeadCoverIcon:{...c.CharacterIconReference},PartnerId:887420,CharacterId:0,CharacterType:5,DefaultUnLock:false,
   HP_Extra:2,CanControlInBattle:true,MythicalItemList:[{Grade:1,Index:887410}],MagicUnlockList:[],EndingKeys:[],ExItems:[],ModuleKey:''})
  for(const field of ['__type','PresetData','IsTempDiscarded','IsMobile'])delete c[field]
  // 原生神话栏发放后再穿戴，同一伙伴不从初始武器栏重复领取。
  c.ItemWeaponBindList.Ids=[]
  c.AI.CommonActions=[]
  c.Specialist.Ids=[887421,887413,887414,887422,887416,887417,887418]
  c.CharacterSkillList.Ids.push(887419)
 }else c.HP_Extra=312
 put(partner?'PartnerData':'Charator',partner?887420:887400,data)
}
const sounds=new Map(fs.readdirSync(path.join(root,'resource/sound'),{recursive:true}).filter(n=>n.endsWith('.ogg')).map(n=>{
 const name=n.replaceAll('\\','/');return [soundId(name),name]
}))
const book={}
function add(id,f){
 const board=read(f)
 const cues=id>=887401&&id<=887405?read('resource/skill-audio/'+(id-2000)+'.json').cues:
 board.audioCues.map(({sound,...cue})=>({...cue,file:sounds.get(sound)}))
 for(const cue of cues)assert(cue.file&&fs.existsSync(path.join(root,'resource/sound',cue.file)),JSON.stringify(cue))
 save('resource/skills/'+id+'.json',{board,cues})
 book[id]=f
}
for(let i=1;i<=5;i++)add(887400+i,'resource/vfx/'+(885400+i)+'.vfx.json')
const dir='分镜工程/维吉里乌斯二阶段/'
fs.readdirSync(path.join(root,dir)).filter(n=>n.endsWith('.vfx.json')).sort().forEach((n,i)=>add(887406+i,dir+n))
add(887419,'分镜工程/维吉里乌斯变身/绽放EGO-血之洗礼.vfx.json')
add(-1,'分镜工程/反击/血刃反击.vfx.json')
add(-2,'分镜工程/状态/01-盲血.vfx.json')
emperor({root,read,entry,put,add,setIcon})
// 建卡选项由 Identity.cs 动态注册。沿用同一词库，中文回退与建卡面板保持一致。
const identity=fs.readFileSync(path.join(root,'src/Identity.cs'),'utf8')
const creation=new Map([...identity.matchAll(/TarKey\s*=\s*"([^"]+)"\s*,\s*InputText\s*=\s*"([^"]+)"/g)].map(([,key,cn])=>[key,cn]))
for(const [key,en] of [
 ['vg945.Career.886532.Des','At character creation, all investigative skills have a point allocation limit of 90. Choose the Vergilius model and The Red Gaze encounter to gain his combat traits and skills.'],
 ['vg945.Encounter.886533.Des','An encounter exclusive to Vergilius. Choose the Vergilius model and the Fixer career to gain his traits and skills. The '+texts['vg945.Item.887410.ItemName'][1]+' is automatically equipped when you enter a scenario.']
]){
 const cn=creation.get(key)
 assert(cn,key)
 texts[key]=[cn,en]
}
save('resource/skills/words.json',texts)
assert.equal(Object.keys(book).length,22)
console.log(rows.size+' 张表，'+Object.keys(texts).length+' 条双语文本，22 份分镜和音轨')
