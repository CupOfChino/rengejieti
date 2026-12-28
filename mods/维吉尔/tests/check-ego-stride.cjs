'use strict'
// 离线复核成品时序、脚底锚点、透明边界、起止姿势与披风分层。
const assert=require('node:assert/strict'),fs=require('node:fs'),path=require('node:path')
const {createCanvas,loadImage}=require('@napi-rs/canvas')
const {clips,state,tip,blood}=require('../tools/vergilius-ego/stride/stride.cjs')
const {layers}=require('../tools/vergilius-ego/stride/layers.cjs')
const {anchor,draw}=require('../tools/vergilius-ego/stride/draw.cjs')
const base=path.join(__dirname,'../resource/vfx/vergilius')
const dir=path.resolve(process.argv[2]||path.join(base,'ego-move'))
const meta=require(path.join(dir,'index.json'))
const lines=fs.readFileSync(path.join(dir,'animation.bytes'),'utf8').trim().split(/\r?\n/)
const png=f=>fs.readFileSync(path.join(dir,f.file))
function same(a,b){
 assert(a.x===b.x&&a.y===b.y&&png(a).equals(png(b)),a.file+' 无法衔接 '+b.file)
}
// 从成品透明帧采样两段红布的平均高度。只看一根血穗的摆幅，发现不了中段和尾端反着动。
function mantle(raw,w,h,f,run){
 const sections=run?[[140,220],[240,345]]:[[70,145],[165,234]]
 let extent=0
 const heights=sections.map(([l,r])=>{
  let sum=0,n=0
  for(let y=0;y<f.y-18&&y<h;y++)for(let x=Math.max(0,f.x-r+1);x<f.x-l;x++){
   const i=4*(y*w+x)
   if(raw[i+3]<150||raw[i]<88||raw[i]<raw[i+1]*1.65)continue
   sum+=y-f.y;n++
  }
  return sum/n
 })
 for(let x=0;x<f.x&&!extent;x++)for(let y=0;y<f.y-70;y++){
  const i=4*(y*w+x)
  if(raw[i+3]>=150&&raw[i]>=88&&raw[i]>=raw[i+1]*1.65){extent=f.x-x;break}
 }
 return {heights,extent}
}
function together(points){
 const centered=j=>{
  const ys=points.map(p=>p.heights[j])
  const avg=ys.reduce((s,y)=>s+y,0)/ys.length
  return ys.map(y=>y-avg)
 }
 const a=centered(0),b=centered(1)
 return a.reduce((sum,v,i)=>sum+v*b[i],0)/(Math.hypot(...a)*Math.hypot(...b))
}
async function check(){
 const rig=await layers(),seen=new Set()
 assert.equal(meta.facing,'right')
 const rest=meta.idle
 const atlas=await loadImage(path.resolve(process.argv[2]?path.join(base,'ego-move'):dir,rest.file))
 assert.equal(rest.mantle.rects.length,82)
 for(const [x,y,w,h] of [rest.torso.rect,...rest.mantle.rects])assert(x>=0&&y>=0&&x+w<=atlas.width&&y+h<=atlas.height)
 assert.equal(lines.length,6)
 for(const [name,{fps,count,loop,speed}] of Object.entries(clips)){
  const line=lines.find(s=>s.startsWith(name+'|')).split('|')
  const seq=meta.clips[name],frames=seq.frames
  assert.equal(+line[1],+loop)
  assert.deepEqual([seq.fps,seq.loop,seq.speed,frames.length,line.length],[fps,loop,speed,count,count+2])
  const c=createCanvas(950,520),g=c.getContext('2d')
  g.translate(...anchor)
  const tips=[],cloth=[]
  let splashes=0,dripping=0
  for(const [i,f] of frames.entries()){
   assert(!seen.has(f.file));seen.add(f.file)
   const [id,x,y,dt]=line[i+2].split(',')
   assert.deepEqual([f.file,f.x,f.y,120/fps],['frames/'+id+'.png',+x,+y,+dt])
   const img=await loadImage(png(f)),w=img.width,h=img.height
   assert(f.x>0&&f.y>0&&f.x<w&&f.y<h,f.file)
   const tile=createCanvas(w,h),ctx=tile.getContext('2d');ctx.drawImage(img,0,0)
   const raw=ctx.getImageData(0,0,w,h).data
   for(let j=0;j<h;j++)assert(!(raw[(j*w)*4+3]|raw[(j*w+w-1)*4+3]),f.file)
   for(let j=0;j<w;j++)assert(!(raw[j*4+3]|raw[((h-1)*w+j)*4+3]),f.file)
   const s=state(name,i)
   cloth.push(mantle(raw,w,h,f,s.run))
   if(loop){
    tips.push(tip(rig,s,name==='walk'?0:3)[1])
    g.clearRect(-anchor[0],-anchor[1],c.width,c.height);blood(g,rig,s)
    if(g.getImageData(0,anchor[1],c.width,1).data.some((v,k)=>k%4===3&&v>40))splashes++
    if(g.getImageData(0,anchor[1]-205,c.width,186).data.some((v,k)=>k%4===3&&v>60))dripping++
   }
  }
  if(loop){
   const span=Math.max(...tips)-Math.min(...tips)
   assert(together(cloth)>.94,name+' 披风中段和尾端未一起起落')
   assert(span>30&&splashes>2&&dripping>count*.45,name+' 披风或滴血无变化')
   assert(draw(rig,name,0).data().equals(draw(rig,name,count).data()),name+' 循环接缝错误')
   same(frames[0],meta.clips[name+'_start'].frames.at(-1))
   same(frames[0],meta.clips[name+'_end'].frames[0])
   same(meta.clips[name+'_start'].frames[0],meta.clips[name+'_end'].frames.at(-1))
   console.log(name,count,'帧 / 披风上下摆幅',Math.round(span),'像素 / 落地水花',splashes,'帧 / 空中血滴',dripping,'帧')
  }else if(name.startsWith('run_')){
   for(let i=1;i<count;i++)assert(Math.abs(cloth[i].extent-cloth[i-1].extent)<50,name+' 换姿时后摆突然伸缩 '+i)
  }
 }
 same(meta.clips.walk_start.frames[0],meta.clips.run_start.frames[0])
 assert.equal(seen.size,100)
 assert.equal(fs.readdirSync(path.join(dir,'frames')).length,seen.size)
 console.log('6 段时序、100 帧边界、起停衔接、绽放待机图集核对通过')
}
check().catch(err=>{console.error(err);process.exitCode=1})
