'use strict'
// 验证 3.8 回读后每一曝光格的插槽、骨骼原点、旋转和尺寸，与游戏烘焙使用的关节解一致。
const assert=require('node:assert/strict'),path=require('node:path'),fs=require('node:fs')
const {pose,bones,anims,rad}=require('../tools/investigator/motion.cjs')
const rig=JSON.parse(fs.readFileSync(path.resolve(process.argv[2]),'utf8'))
assert.equal(rig.skeleton.spine,'3.8.75')
const key=(frames,time)=>frames?.filter(f=>(f.time||0)<=time+.0001).at(-1)
let count=0,max=0,angle=0,size=0
for(const [name,[n,fps,loop]] of Object.entries(anims)){
 const track=rig.animations[name]
 assert(track,name)
 for(let i=0;i<=n;i++){
   const t=i/fps,world={}
   for(const b of rig.bones){
     const p=world[b.parent]||{x:0,y:0,a:0},k=track.bones[b.name],r=key(k?.rotate,t),d=key(k?.translate,t),z=key(k?.scale,t)
     const u=(b.x||0)+(d?.x||0),v=(b.y||0)+(d?.y||0),c=Math.cos(p.a*rad),s=Math.sin(p.a*rad)
     world[b.name]={x:p.x+u*c-v*s,y:p.y+u*s+v*c,a:p.a+(b.rotation||0)+(r?.angle||0),sx:(b.scaleX||1)*(z?.x??1),sy:(b.scaleY||1)*(z?.y??1)}
   }
   const expected=bones(pose(name,i<n?i:loop?0:n-1)),actual=[]
   for(const slot of rig.slots){
     const value=key(track.slots?.[slot.name]?.attachment,t)
     const tex=value?value.name:slot.attachment
     if(!tex)continue
     const w=world[slot.bone],b=expected[actual.length]
     assert.equal(tex,b.tex,name+' '+i+' '+slot.name)
     assert.equal(b.id,slot.name)
     max=Math.max(max,Math.hypot(w.x-b.x,w.y+b.y))
     angle=Math.max(angle,Math.abs(((w.a+b.a+540)%360)-180))
     size=Math.max(size,Math.abs(w.sx-b.sx),Math.abs(w.sy-b.sy))
     actual.push(tex)
   }
   assert.equal(actual.length,expected.length);count++
 }
}
console.log('回读',count,'格，最大原点误差',max,'像素，角度',angle,'度，比例',size)
assert(max<.15&&angle<.06&&size<.002)
