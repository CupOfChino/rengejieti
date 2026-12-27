'use strict'
// 仅生成常态调查员的额外行走、起停、闪避、倒地帧。角色表和技能原图直接按路径引用。
const fs=require('node:fs'),path=require('node:path'),assert=require('node:assert/strict')
const {createCanvas,loadImage}=require('@napi-rs/canvas')
const {fx,art}=require('./parts.cjs')
const {anims,pose,bones,ground}=require('./motion.cjs')
const {renderer,x,y}=require('./render.cjs')
const anchors=require(path.join(fx,'materials.json')).poses
function file(id,dir){
 if(id.startsWith('rest_')){
  const i=Number(id.slice(5));return path.join(art,i?'vg945_idle-'+String(i).padStart(2,'0')+'.png':'vg945_idle.png')
 }
 if(['guard','thrust','hit'].includes(id))return path.join(art,'vg945_'+id+'.png')
 if(['pull','brace','set'].includes(id))return path.join(fx,'poses',id+'.png')
 return path.join(dir,'frames',id+'.png')
}
function bounds(c){
 const {width:w,height:h}=c,a=c.getContext('2d').getImageData(0,0,w,h).data
 let l=w,t=h,r=0,b=0
 for(let j=0;j<h;j++)for(let i=0;i<w;i++){
   if(a[(j*w+i)*4+3]<9)continue
   l=Math.min(l,i);t=Math.min(t,j);r=Math.max(r,i);b=Math.max(b,j)
 }
 return {l,t,r,b}
}
async function build(out){
 fs.mkdirSync(out);fs.mkdirSync(path.join(out,'frames'))
 const {draw}=await renderer(),table=new Map(),clips=[],cycles={}
 function add(id,px,py,n){
   assert(!table.has(id));table.set(id,[px,py]);return [id,n]
 }
 function clip(key,loop,frames){
   const row=frames.map(([id,n])=>{
     assert(Number.isInteger(n)&&n>0);return [id,...table.get(id),n].join(',')
   })
   clips.push([key,Number(loop),...row].join('|'))
 }
 const rest=Array.from({length:24},(_,i)=>add('rest_'+i,...anchors.idle,15))
 const still=add('thrust',...anchors.thrust,26),impact=add('hit',227,457,24)
 const ready=add('pull',...anchors.pull,8),shield=add('guard',128,473,36)
 const set=add('set',...anchors.set,14),brace=add('brace',...anchors.brace,20)
 const back=['rest_0',4]
 for(const [name,[count,fps,loop]] of Object.entries(anims)){
   const rounded=i=>JSON.stringify(bones(pose(name,i)),(_,v)=>typeof v==='number'?+v.toFixed(6):v)
   if(loop)assert.equal(rounded(count),rounded(0),name+' 闭环')
   const seq=[]
   for(let i=0;i<count;i++){
     const key=name+'_'+i,c=draw(name,i),box=bounds(c)
     assert(box.l>0&&box.r<c.width-1&&box.t>0&&box.b<c.height-1,key+' 触边 '+JSON.stringify(box))
     assert(box.b<=y+2,key+' 穿地 '+(box.b-y))
     const p=pose(name,i)
     if(name==='walk'||name==='run'){
       const foot=[p.near[2],p.far[2]]
       for(const [u,v,a] of foot)assert(v<=ground(a)+.01,key+' 鞋底穿地')
       if(name==='walk'||i%12<=5)assert(Math.abs(box.b-y)<=2,key+' 承重脚悬空')
     }
     // 空中姿势也必须保留地面原点，避免引擎把脚点压回贴图内。
     const left=Math.min(box.l,x)-1,top=box.t-1
     const w=Math.max(x,box.r)+2-left,h=Math.max(y,box.b)+2-top
     const tile=createCanvas(w,h);tile.getContext('2d').drawImage(c,-left,-top)
     fs.writeFileSync(file(key,out),tile.toBuffer('image/png'))
     seq.push(add(key,x-left,y-top,120/fps))
   }
   cycles[name]=seq
 }
 for(const k of ['idle','battle_idle','sp_idle'])clip(k,true,rest)
 for(const k of ['walk','move'])clip(k,true,cycles.walk)
 for(const k of ['walk_start','walk_end','run','run_start','run_end','dodge'])clip(k,k==='run',cycles[k])
 for(const k of ['attack','brawl'])clip(k,false,[ready,still,back])
 for(const k of ['gethit','hit','hurt'])clip(k,false,[impact,back])
 clip('guard',false,[shield,back])
 clip('cast',false,[set,brace,back])
 for(const k of ['death','coma'])clip(k,false,[['hit',12],...cycles.down,['down_5',44]])
 for(const [id,[u,v]] of table){
   const im=await loadImage(file(id,out))
   assert(u>=0&&v>=0&&u<=im.width&&v<=im.height,id+' 脚点越界')
 }
 assert.equal(clips.length,20)
 fs.writeFileSync(path.join(out,'animation.bytes'),clips.join('\n')+'\n')
 console.log('动作组',clips.length,'引用与新增合计',table.size,'新增帧',fs.readdirSync(path.join(out,'frames')).length)
}
if(require.main===module)build(path.resolve(process.argv[2])).catch(e=>{console.error(e);process.exitCode=1})
module.exports={file,bounds}
