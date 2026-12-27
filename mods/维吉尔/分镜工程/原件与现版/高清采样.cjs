'use strict'
// 使用已有 FiveFx 空工程的 FxCapture.Run。采样器要求 -fxPlan 与 -fxOut 位于 E 盘。
const fs=require('node:fs'),path=require('node:path')
const root='E:/lim/五人战斗特效',out='E:/lim/维导特效高清'
const read=f=>fs.readFileSync(path.join(root,f),'utf8').replace(/^\uFEFF/,'')
const json=f=>JSON.parse(read(f)),db=JSON.parse(read('Four/catalog.js').slice(9).trim().replace(/;$/,''))
const inputs=new Map()
for(const [key,m] of Object.entries(db.moves)){
  if(!/^A400012E?-M/.test(key))continue
  for(const e of m.events)if(e.kind==='fx'&&e.preview&&!e.muted)
    inputs.set(e.preview,Math.max(e.duration,inputs.get(e.preview)||0))
}
const {bundles}=json('plans/layer0b.json')
if(inputs.size!==20||bundles.some(p=>!fs.existsSync(p)))throw Error('复核分层资源')
const jobs=[]
for(const [id,time] of inputs){
  const r=json('native/'+id+'/result.json'), {stats,batch}=json('preview/'+id+'/verified.json')
  const plan=json('plans/'+batch+'.json'), j=plan.jobs.find(j=>j.id===id)
  // 血池轨取含动画驱动的原始采样，不能将其当静态预制体单独启动。
  if(j.events){if(id!=='m8f78fdab51')throw Error(id);continue}
  const bundle=bundles.indexOf(plan.bundles[j.bundle])
  if(bundle<0||!j.indices||j.asset!==r.asset)throw Error(id)
  const frames=Math.min(r.frames,Math.ceil(time*30-.00001)+1)
  const b=stats.slice(0,frames).map(x=>x[0]).filter(([x,y,X,Y])=>X>x&&Y>y)
  const [x,y,X,Y]=[0,1,2,3].map(i=>(i<2?Math.min:Math.max)(...b.map(a=>a[i])))
  const unit=r.viewHeight/r.height
  const w=(X-x+18)*unit,h=(Y-y+18)*unit
  const q=Math.min(126,Math.floor(1520/Math.max(w,h)), Math.floor(Math.sqrt(1520000/w/h)))
  const width=8*Math.ceil(w*q/8),height=8*Math.ceil(h*q/8)
  const centerX=Math.round((r.centerX+(x+X-r.width)*.5*unit)*q)/q
  const centerY=Math.round((r.centerY-(y+Y-r.height)*.5*unit)*q)/q
  jobs.push({...j,bundle,width,height,centerX,centerY,viewHeight:height/q,frames,
    fps:30,steps:2,autoFit:false,focusTarget:false})
  console.log(j.expectedName,width,height,q,frames)
}
fs.mkdirSync(out,{recursive:true})
fs.writeFileSync(out+'/plan.json',JSON.stringify({jobs,bundles},null,2),{flag:'wx'})
