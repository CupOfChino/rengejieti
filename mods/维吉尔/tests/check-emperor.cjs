// 检查实际开发表、双语与分镜资源。参数可指向 skills.cjs 新生成的空白候选目录。
const fs=require('node:fs'),path=require('node:path'),assert=require('node:assert/strict')
const root=path.resolve(__dirname,'..'),stage=process.argv[2]?path.resolve(process.argv[2]):root
const res='Project_Depersonal/Assets/Resources',cfg=res+'/Config/Game'
const raw=(base,f)=>fs.readFileSync(path.join(base,f),'utf8')
const json=(base,f)=>JSON.parse(raw(base,f))
const words=json(stage,'resource/skills/words.json'),index=raw(root,res+'/Config/InternalConfigure.txt')
function label(field){
 const lang=words[field.TarKey]
 assert(lang&&lang[0]===field.InputText&&lang[1]&&lang[1]!==lang[0],field.TarKey)
 return lang[0]
}
function table(kind,id){
 const f=cfg+'/'+kind+'/'+id+'.txt',r=json(stage,f).Data.value
 assert.equal(kind==='Charator'?r.CharacterId:r.Id,id,f)
 return r
}
function resource(name){assert(fs.statSync(path.join(root,name)).size>0,name)}
function icon(key,dir){
 assert.equal(index.split('"Key": "'+key+'"').length,2,key)
 const p='Texture/'+dir+'/'+key
 assert(index.includes('"Resources/'+p+'"'),key)
 resource(res+'/'+p+'.png')
}
const enemy=table('Charator',887450)
assert.equal(label(enemy.CharacterName),'蜚蠊皇帝')
label(enemy.CharacterDes)
assert.equal(enemy.HP_Extra+18,3041)
assert.deepEqual(enemy.CharacterSkillList.Ids,Array.from({length:10},(_,i)=>887451+i))
assert.deepEqual(enemy.Specialist.Ids,Array.from({length:7},(_,i)=>887461+i))
assert.deepEqual(enemy.AI.CommonActions,[])
assert.deepEqual(enemy.AI.Strategys,[])
icon(enemy.CharacterIconReference.Key,'HeadIcon')
const traitBuffs=[
 [97264022,97264009],[887434,97264013],[887435,887434],
 [887436],[104,103,97264001,97264020,97264016,97264009],[887434],[]
]
const linked=text=>[...new Set([...text.matchAll(/\[\[buff:(\d+)\]\]/g)].map(m=>+m[1]))]
for(const id of enemy.Specialist.Ids){
 const trait=table('Trait',id)
 label(trait.Localization_Name);label(trait.Localization_Des)
 assert.deepEqual(trait.BuffsLink,traitBuffs[id-887461],id+' 特质关联')
 for(const text of words[trait.Localization_Des.TarKey])
  assert.deepEqual(linked(text).sort(),[...trait.BuffsLink].sort(),id+' 特质说明')
}
for(const [id,keys] of [[887434,[97264009,97264013]],[887435,[887434]]]){
 const field=table('Buff',id).Des
 label(field)
 for(const text of words[field.TarKey])assert.deepEqual(linked(text),keys,id+' 状态内嵌引用')
}
for(const id of [887434,887436,887437]) {
 const buff=table('Buff',id)
 assert.equal(buff.IconPathReference.ReferenceType,1007)
 icon(buff.IconPathReference.Key,'BuffIcon')
 for(const field of Object.values(buff))if(field?.TarKey?.startsWith('vg945.'))label(field)
}
const vfx='resource/vfx/vergilius',m=json(root,vfx+'/materials.json')
const fx=new Set(),poses=new Set(),names=new Set()
let hits=0
for(const id of enemy.CharacterSkillList.Ids){
 const skill=table('BattleSkill',id),name=label(skill.Name),desc=label(skill.Description)
 const marked=words[skill.Description.TarKey].map(s=>[...s.matchAll(/\[\[buff:(\d+)\]\]<color=#[\da-f]+>([^<]+)<\/color>/gi)])
 assert(marked[0].length>0,name)
 assert.deepEqual(skill.BuffsLink,linked(desc),name+' 的原生关联与说明标记必须同步')
 assert.deepEqual(marked[0].map(m=>m[1]).sort(),marked[1].map(m=>m[1]).sort(),name)
 for(const [,key,term] of marked[0]){
  if(key==='887436')assert.equal(term,'攻击害虫【蜚蠊】')
  if(term==='流血')assert.equal(key,'103')
 }
 const {board:b,cues}=json(stage,'resource/skills/'+id+'.json')
 const num=id-887450,cap=[4,6,7,9].includes(num)?7:1
 assert(b.name.includes(name),name+' 分镜不符')
 names.add(name)
 assert.equal(skill.MaxSelectCount,cap,name)
 assert.equal(skill.TargetSelectDatas[0].TargetType,cap===7?3:2)
 assert.equal(skill.BattleSkillIconReference.Key,'vg945_ke_'+num)
 icon(skill.BattleSkillIconReference.Key,'SkillIcon')
 assert.equal(b.hits.length,[2,3,1,2,3,4,2,2,4,0][num-1],name)
 for(const text of words[skill.Description.TarKey]){
   assert.deepEqual([...text.matchAll(/^\[\[stage:([IV]+)\]\]　/gm)].map(m=>m[1]),
    ['I','II','III','IV'].slice(0,Math.max(1,b.hits.length)),name)
   assert.doesNotMatch(text,/[ⅠⅡⅢⅣ]|最多|最高|精神值|蓝色箭头/)
   assert.match(text,/<color=#[\dA-F]{6}>\[(使用时|拼点时|On Use|On Clash)\]<\/color>/)
 }
 hits+=b.hits.length
 if(num===9){
   assert.equal((desc.match(/施加4层随机异常/g)||[]).length,4)
   assert(!/破盾|鲜血屏障|秒杀/.test(desc))
   for(const [i,text] of words[skill.Description.TarKey].entries()){
     assert.equal(text.split('\n')[0],'<color=#EE827B>['+['不可改变拼点目标','Clash target locked'][i]+']</color>')
     assert.doesNotMatch(text,/葬礼|维吉|Funeral|Vergil/i)
   }
 }
 if(num===1)assert.equal((desc.match(/施加3层随机异常/g)||[]).length,2)
 if(num===10)assert(desc.includes('本技能指向的目标')&&skill.TargetSelectDatas[0].TargetType===2)
 assert.equal(cues.length,num===10?0:1,name+' 防御只摆姿势，攻击用独立整招音轨')
 for(const c of cues){
   assert(c.file.startsWith('蜚蠊皇帝/'+String(num).padStart(2,'0')+'-'),c.file)
   resource('resource/sound/'+c.file)
 }
 for(const arr of [b.hits,b.steps.map(s=>s.at),b.targetSteps.map(s=>s.at)])
   assert(arr.every((t,i)=>t>=0&&(!i||t>arr[i-1])&&t<=b.duration+.00001),name+' 时轴')
 assert(b.layers.length<=96)
 for(const l of b.layers){
   assert(l.start>=0&&l.duration>0&&l.start+l.duration<=b.duration+.00001,name+' '+l.asset)
   assert(l.asset.startsWith('vg-')&&m.effects[l.asset.slice(3)],l.asset)
   fx.add(l.asset.slice(3))
 }
 for(const c of [b.actors.left,...b.actors.left.cues,...b.steps]){
   if(!c.action)continue
   const key=c.action.replace(/^vg_/,'')
   assert(m.poses[key],key)
   poses.add(key)
 }
}
for(const p of poses)resource(vfx+'/poses/'+p+'.png')
for(const key of fx)for(let i=0;i<m.effects[key][1];i++)resource(vfx+'/fx/'+key+'-'+i+'.png')
assert.equal(names.size,10);assert.equal(hits,23)
console.log('皇帝角色、7 被动、3 个状态图标、10 招、23 个命中点、'+poses.size+' 个姿势、'+fx.size+' 套特效、双语文本和 9 条攻击音轨通过，行动表为空。')
