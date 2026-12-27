'use strict'
const assert=require('node:assert/strict'),fs=require('node:fs'),path=require('node:path'),vm=require('node:vm')
const mod=path.resolve(__dirname,'..'),stage=path.resolve(process.argv[2])
const read=p=>fs.readFileSync(p,'utf8').replace(/^\uFEFF/,'')
const config=path.join(stage,'Project_Depersonal/Assets/Resources/Config/Game')
const get=(key,id)=>JSON.parse(read(path.join(config,key,id+'.txt'))).Data.value
const game=id=>get('BattleSkill',id)
const src=path.join(mod,'设计/血之洗礼')
const page=read(path.join(src,'技能审阅.html')).split('<script>')[1]
const doc=read(path.join(src,'三人伤害对照.html')).split('<script>')[1]
const {calc,skills}=vm.runInNewContext(page.split('let current=')[0]+page.slice(page.indexOf('function heatLedger('),page.indexOf('function simulate('))+';({calc,skills})')
const guide=vm.runInNewContext(doc.split('const $=id')[0]+';guide')
let n=0
for(const line of read(process.argv[3]).trim().split(/\r?\n/)){
 const [id,self,blood,burn,count,heart,mang,sword,mode,...expected]=line.split(',').map((s,i)=>i===8?s:Number(s))
 const value=calc(skills[id-887406],self,blood,mode,!!mang,burn,0,count,!!heart,!!sword,1000)
 assert.deepEqual([value.own,value.enemy,value.fire,value.heat,value.held,value.increase,value.clash,Math.min(15,value.held*value.enemy)],expected,line)
 if(id>=887408&&(mode==='hit'||mode==='armor')){
  const q=guide(id===887409,{own:self,blood,burn,people:count,heart:!!heart,mang:!!mang,sword:!!sword,armor:mode==='armor'})
  assert.deepEqual([q.b,q.fire,q.heat,q.blind,q.up/10],[value.enemy,value.fire,value.heat,value.held,value.increase],line)
 }
 n++
}
console.log(n+' 组实装规则与审阅页相符，三技能同时核对伤害对照页')
const data=JSON.parse(read(path.join(stage,'resource/skills/words.json')))
for(const key of ['vg945.Career.886532.Des','vg945.Encounter.886533.Des']){
 assert.match(data[key][0],/维吉里乌斯.*特质与技能/)
 assert.match(data[key][1],/Vergilius.*traits and skills/)
}
assert.match(get('Trait',887415).Localization_Des.InputText,/全体友方.*600层/)
assert.match(get('Trait',887422).Localization_Des.InputText,/自身.*60层.*其他友方.*10层/)
assert.equal(get('Trait',887418).Localization_Name.InputText,game(887419).Name.InputText)
for(const [id,stacks] of [[887404,1],[887405,2],[887408,2],[887409,3]]){
 assert(game(id).Description.InputText.includes('本技能获得'+stacks+'层[[buff:97264018]]'),id+' 望层数')
}
const colors=new Map()
for(const [key,pair] of Object.entries(data))for(const text of pair){
 assert.doesNotMatch(text,/[\u2063\u2064]|攻击容量\d+（至多|蓝色箭头|跨段累计|精神值|震颤爆发/,key)
 for(const [,id,code] of text.matchAll(/\[\[buff:(\d+)\]\](?:<color=#([0-9a-fA-F]{6})>)?/g)){
  const rgb=code?.toUpperCase()
  assert(rgb,key+' 未标色 '+id)
  if(colors.has(id))assert.equal(rgb,colors.get(id),key+' 状态颜色 '+id)
  colors.set(id,rgb)
 }
}
for(const [id,rgb] of Object.entries({97264001:'FFA15E',97264010:'EBC556',97264016:'68ADFF',97264020:'92D76B',97264026:'8CD6EB',97264030:'8CD6EB'}))
 assert.equal(colors.get(id),rgb,'状态色板 '+id)
const old=JSON.parse(read(path.join(mod,'参考/常态助战/表/Charator/885400.txt'))).Data.value
const g=get('Charator',887400),p=get('PartnerData',887420)
for(const [c,hp] of [[g,330],[p,20]]){
 assert.equal(c.Constitution,old.Constitution)
 assert.equal(330-old.HP_Extra+c.HP_Extra,hp)
 assert.equal(c.RoleModeName,'vg945_guide')
 assert.deepEqual(c.ItemWeaponBindList.Ids,c===p?[]:[887410])
 assert.deepEqual(c.CharacterSkillList.Ids,[887401,887402,887403,887404,887405,887406,887407,887408,887409,...(c===p?[887419]:[])])
 for(const id of c.Specialist.Ids)assert.equal(get('Trait',id).Id,id)
}
assert(!p.DefaultUnLock&&p.CanControlInBattle&&!g.CanControlInBattle)
assert(p.Specialist.Ids.includes(887421)&&!p.Specialist.Ids.some(i=>[887411,887412,887415].includes(i)))
assert(g.Specialist.Ids.includes(887411)&&g.Specialist.Ids.includes(887412)&&!g.Specialist.Ids.includes(887421))
assert.deepEqual(p.MythicalItemList,[{Grade:1,Index:887410}])
const sword=get('Item',887410),myth=get('MythicalItem',887410)
assert(sword.IsCantDisboard&&sword.EquipmentConfigData.DoubleWeapon)
assert.deepEqual(sword.ItemAttrValue,[3,6])
assert.equal(sword.MythicalId,887410)
assert.deepEqual(sword.EquipmentConfigData.OverrideDesc,sword.ItemEffectDes)
assert.equal(sword.TagList.filter(t=>t==='Bus.NoMythicalSettlement').length,1)
assert.equal(myth.Index,sword.MythicalId)
assert.equal(myth.ItemId,sword.ItemId)
assert.deepEqual(myth.TriggerEven.Opts[0].ItemList,[sword.ItemId])
assert.equal(myth.DefaultUnLock,false)
assert.equal(myth.Localization_Name.InputText,sword.ItemName.InputText)
assert(!myth.Localization_Effct.InputText.includes('[['))
assert.deepEqual(p.EndingKeys,[])
assert.equal(p.ModuleKey,'')
for(const [id,zh,en] of [[887412,/蜚蠊皇帝.*免疫.*混乱.*震颤/,/Cockroach Emperor.*Immune/],[887421,/全体友方恢复2点理智值/,/2 Sanity/]]){
 const v=get('Trait',id).Localization_Des
 assert.match(v.InputText,zh)
 assert.equal(v.InputText,data[v.TarKey][0])
 assert.match(data[v.TarKey][1],en)
}
assert.equal(game(887419).ActionType,2)
assert.equal(game(887419).TargetSelectDatas[0].TargetType,1)
assert.equal(game(887419).NeedDice,false)
assert.equal(game(887419).ShowCheck[0].SelfTraitFilter.TraitFilter[0].TraitId,887421)
assert.equal(game(887409).ShowPriority,game(887408).ShowPriority)
const mats=JSON.parse(read(path.join(mod,'resource/vfx/vergilius/materials.json')))
const file=(rel)=>assert(fs.existsSync(path.join(mod,'resource',rel)),rel)
const table=read(path.join(mod,'Project_Depersonal/Assets/Resources/Config/InternalConfigure.txt'))
const contains=(v,k)=>assert.equal(v.includes(k),true,k)
const map=JSON.parse(table.replace(/^(\s*)(\d+):/gm,'$1"$2":')).ResourceReferenceConfigure.value.ResourceMap
const iconKeys=new Set()
function checkTexture(type,key){
 const entries=map[type].filter(o=>o.Key===key)
 assert.equal(entries.length,1,key)
 const asset=entries[0]
 const file=path.join(mod,'Project_Depersonal/Assets',asset.Path+asset.Ext)
 assert.equal(fs.readFileSync(file).readUInt32BE(0),0x89504e47,file)
}
for(const [icon,w,h] of [[myth.IconReference,128,194],[myth.ProjectionIconReference,166,54]]){
 checkTexture(1005,icon.Key)
 assert.equal(icon.ReferenceType,1005)
 const bytes=fs.readFileSync(path.join(mod,'Project_Depersonal/Assets/Resources/Texture/MythologicalObj',icon.Key+'.png'))
 assert.deepEqual([bytes.readUInt32BE(16),bytes.readUInt32BE(20),bytes[25]],[w,h,6])
}
assert.deepEqual(mats.effects['baptism-drip'].slice(1),[82,21])
for(let i=0;i<82;i++)file('vfx/vergilius/fx/baptism-drip-'+i+'.png')
for(const [id,k] of [[887431,'vg945_baptism'],[887432,'vg945_blind'],[887433,'vg945_heart']]){
 assert.equal(get('Buff',id).IconPathReference.Key,k)
 checkTexture(1007,k)
}
const ids=s=>[...new Set([...s.matchAll(/\[\[buff:(\d+)\]\]/g)].map(m=>+m[1]))]
for(const id of [887401,887402,887403,887404,887405,887406,887407,887408,887409,887419]){
 const skill=game(id),pair=data[skill.Description.TarKey]
 assert.deepEqual(skill.BuffsLink,ids(skill.Description.InputText),id+' 技能关联')
 for(const text of pair)assert.deepEqual(ids(text).sort(),[...skill.BuffsLink].sort(),id+' 状态引用')
 assert(!pair[0].includes('随后使其燃烧减少'),id+' 燃烧减层图标')
}
for(const id of [887413,887414,887415,887417,887418,887422]){
 const trait=get('Trait',id)
 for(const text of data[trait.Localization_Des.TarKey])
  assert.deepEqual(ids(text).sort(),[...trait.BuffsLink].sort(),id+' 特质关联')
}
const idle=fs.readFileSync(path.join(mod,'resource/vfx/vergilius/idle/ego-mantle.png'))
assert.deepEqual([idle.readUInt32BE(16),idle.readUInt32BE(20),idle[25]],[1960,1836,6])
assert.deepEqual(mats.poses['ego-idle'],[248,455])
assert(mats.poses['ego-brace'])
file('vfx/vergilius/poses/ego-brace.png')
checkTexture(1018,'vg945_guard')
for(const id of [...p.CharacterSkillList.Ids,-1,-2]){
 const pack=JSON.parse(read(path.join(stage,'resource/skills',id+'.json'))),b=pack.board
 assert.equal(b.hits.length,id===-1?1:id===-2||id===887419?0:id===887409?5:id===887405?4:3)
 let prev=-1
 for(const t of b.steps){assert(t.at>prev&&t.at<=b.duration+1e-5);prev=t.at}
 assert(b.layers.length<=96)
 for(const l of b.layers){
  const key=l.asset.slice(3),spec=mats.effects[key]
  assert(spec&&l.start+l.duration<=b.duration+.00001,key+' '+id)
  for(let i=0;i<spec[1];i++)file('vfx/vergilius/fx/'+key+'-'+i+'.png')
 }
 for(const part of [b.actors.left,...b.actors.left.cues]){
  const key=part.action.replace(/^vg_/,'')
  assert(mats.poses[key],key)
  file('vfx/vergilius/poses/'+key+'.png')
 }
 for(const cue of pack.cues)file('sound/'+cue.file)
 if(id<0)continue
 const skill=game(id)
 assert(!skill.NeedDamage)
 const icon=skill.BattleSkillIconReference.Key
 checkTexture(1006,icon)
 assert(!iconKeys.has(icon),icon)
 iconKeys.add(icon)
 assert.equal(skill.CustomSkillElementIconReference.Key,icon)
 contains(skill.CustomSkillElementIconPath,icon)
 contains(skill.BattleSkillIcon,icon)
 if(id!==887419){
  assert.equal(skill.MaxSelectCount,[1,1,2,3,4,3,4,5,4][id-887401])
  assert.equal(skill.ShowCheck[0].SelfTraitFilter.TraitFilter[0].TraitId,887413)
  assert.equal(skill.CustomDamage.DB_Bonus,1)
  if(id>=887406)assert.equal((skill.Description.InputText.match(/\[\[stage:/g)||[]).length,b.hits.length)
 }
}
for(const [key,[cn,en]] of Object.entries(data)){
 assert(cn&&en&&!/8854\d\d|885140|尚未绽放/.test(cn+en),key)
 const links=s=>Array.from(new Set(s.match(/\[\[buff:\d+\]\]/g)||[])).sort()
 assert.deepEqual(links(cn),links(en),key)
}
console.log('助战、伙伴、10 个技能选项、12 份演出、全套素材及双语词条通过')
