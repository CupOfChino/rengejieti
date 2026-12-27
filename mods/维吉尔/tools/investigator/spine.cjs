'use strict'
// 以屏幕关节解为准，导出时转为 Spine 3.8 的局部坐标。关节与裤管缩放分开，避免拉长小腿时连鞋一起拉长。
const fs=require('node:fs'),path=require('node:path')
const {parts}=require('./parts.cjs')
const {pose,bones,anims,rad}=require('./motion.cjs')
const legs=['far','near'].flatMap(s=>['shoe','lower','upper','fold'].map(n=>s+'_'+n))
const drawOrder=['knife','arm','hem','waist',...legs,'upper']
const parents={com:'root',waist:'com',upper:'com',arm:'upper',knife:'com',hem:'upper'}
for(let s of ['far','near']){
 parents[s+'_upper']='com'
 parents[s+'_lower']=s+'_upper'
 parents[s+'_fold']=s+'_upper'
 parents[s+'_shoe']=s+'_lower'
}
function local(name,i){
 const p=pose(name,i),w=Object.fromEntries(bones(p).map(b=>[b.id,b]))
 w.root={x:0,y:0,a:0}
 w.com={x:p.hip[0],y:p.hip[1],a:0}
 const values={}
 for(const [id,parent] of Object.entries(parents)){
  const v=w[id],par=w[parent]
  if(!v)continue
  const c=Math.cos(par.a*rad),s=Math.sin(par.a*rad),x=v.x-par.x,y=v.y-par.y
  values[id]={x:x*c+y*s,y:x*s-y*c,a:par.a-v.a,tex:v.tex,sx:v.sx,sy:v.sy}
 }
 return values
}
async function exportRig(dir){
 const images=path.join(dir,'images')
 fs.mkdirSync(dir);fs.mkdirSync(images)
 const textures=await parts()
 for(const [key,t] of Object.entries(textures))fs.writeFileSync(path.join(images,key+'.png'),t.im.toBuffer('image/png'))
 const attachments={},setup=local('stand',0)
 const rig={skeleton:{spine:'3.8.75',fps:30,images:'./images/',audio:'./'},bones:[{name:'root'}],slots:[],skins:[{name:'default',attachments}],animations:{}}
 const mesh=id=>id.endsWith('_lower')||id.endsWith('_upper')
 const slotBone=id=>mesh(id)?id+'_art':id
 for(const [id,parent] of Object.entries(parents)){
   const v=setup[id]||local('run',0)[id]
   rig.bones.push({name:id,parent,x:v.x,y:v.y,rotation:v.a})
   if(mesh(id))rig.bones.push({name:slotBone(id),parent:id,scaleX:v.sx,scaleY:v.sy})
 }
 for(const name of drawOrder){
   attachments[name]={}
   rig.slots.push({name,bone:slotBone(name),attachment:setup[name]?.tex})
 }
 for(const [name,[n,fps,loop]] of Object.entries(anims)){
   const a=rig.animations[name]={bones:{},slots:{}},prev={}
   // 非循环动作也保留最后一个曝光格。
   for(let i=0;i<=n;i++){
     const time=i/fps,data=local(name,i===n?(loop?0:n-1):i)
     for(const id of drawOrder){
       const key=data[id]?.tex||null
       if(key!==prev[id]){
         const slot=a.slots[id]??={attachment:[]}
         slot.attachment.push({time,name:key});prev[id]=key
       }
       if(!key)continue
       const t=textures[key]
       attachments[id][key]={x:t.w/2-t.x,y:t.y-t.h/2,width:t.w,height:t.h}
     }
     for(const [id,v] of Object.entries(data)){
       const b=rig.bones.find(b=>b.name===id),bone=a.bones[id]??={translate:[],rotate:[]}
       bone.translate.push({time,x:v.x-b.x,y:v.y-b.y})
       bone.rotate.push({time,angle:v.a-b.rotation})
       if(mesh(id)){
         const text=rig.bones.find(b=>b.name===slotBone(id)),size=a.bones[slotBone(id)]??={scale:[]}
         size.scale.push({time,x:v.sx/text.scaleX,y:v.sy/text.scaleY})
       }
     }
   }
 }
 fs.writeFileSync(path.join(dir,'Vergilius.json'),JSON.stringify(rig,(_,v)=>typeof v==='number'?+v.toFixed(6):v))
 console.log('Spine',rig.skeleton.spine,rig.bones.length,'骨骼',rig.slots.length,'插槽',Object.keys(rig.animations).length,'动作')
}
exportRig(path.resolve(process.argv[2])).catch(e=>{console.error(e);process.exitCode=1})
