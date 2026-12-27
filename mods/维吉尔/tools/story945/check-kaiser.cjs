// 在模组根目录运行。可选参数为 kaiser.cjs 输出的暂存目录，不启动游戏。
'use strict'
const fs=require('node:fs'),path=require('node:path'),assert=require('node:assert/strict')
const {materials}=require('../materials.cjs')
const {actorFrame,scenePlacements}=require('../../../../tools/vfx-editor/scene.mjs')
const base=path.resolve(__dirname,'../..'),root=process.argv[2]?path.resolve(process.argv[2]):base
const boards=path.join(root,'分镜工程/蟑螂皇帝/技能')
const entries=fs.readdirSync(boards).filter(n=>n.endsWith('.vfx.json')).sort()
const native=require('./kaiser-native.json')
const expected=[2,3,1,2,3,4,2,2,4,0]
async function check(){
 const {assets,media}=await materials(root)
 const arts=JSON.parse(fs.readFileSync(path.join(root,'resource/vfx/vergilius/materials.json'),'utf8')).effects
 // 白芒只在合成末刺时使用，分镜不直接引用。
 const used=new Set(['ke-burst'])
 const model=assets.find(a=>a.id==='vergilius-editor-model')
 const sizes=new Map()
 assert.equal(entries.length,expected.length)
 let total=0,hits=0,margin=Infinity
 for(const [i,file]of entries.entries()){
  const b=JSON.parse(fs.readFileSync(path.join(boards,file),'utf8'))
  const n=Math.round(b.duration*30)
  assert.equal(b.model,model.id)
  assert(!b.stage.camera?.enabled&&b.steps.every(s=>!s.x&&!s.y&&!s.reach&&s.face===1),file)
  assert.equal(b.hits.length,expected[i],file)
  for(const l of b.layers)if(l.asset.startsWith('vg-ke-'))used.add(l.asset.slice(3))
  const fx=b.layers.filter(l=>l.asset.startsWith('vg-ke-native-'))
  if(i<8){
   assert.deepEqual(b.hits,native.tracks[i].hits,file+' 原件对齐的主击已改变')
   assert.deepEqual(fx.map(l=>l.asset),native.tracks[i].layers.map(l=>l.asset),file+' 原件触发顺序与数量')
   assert(b.layers.every(l=>fx.includes(l)||l.asset==='vg-ke-nest'||l.asset==='vg-shadow'),file+' 旧武器层残留')
   for(const l of fx){
    const def=native.effects[l.asset.slice(3)]
    assert(def&&l.start>=0&&l.start<=8&&l.duration>=.1&&l.start+l.duration<=b.duration+.00001,l.name)
    assert(l.size>=8&&l.size<=650&&Math.abs(l.x)<=400&&Math.abs(l.y)<=300,l.name)
    assert([l.scaleX,l.scaleY].every(s=>s>=.25&&s<=2.5),l.name)
   }
  }else assert.equal(fx.length,0,file+' 禁止覆盖四刺或盾')
  if(i===8)assert(b.layers.some(l=>l.asset==='vg-ke-last'),file+' 缺少自制末刺')
  if(i===9){
   assert.equal(b.audioCues.length,0,file+' 防御不播放攻击音效')
   assert(b.layers.every(l=>l.asset==='vg-ke-nest'||l.asset==='vg-shadow'),file+' 防御只保留常态披风和投影')
  }
  const layers=b.layers.filter(l=>l.asset==='vg-shadow'&&l.side==='left')
  assert(layers.length&&layers.every(l=>l.anchor==='feet'&&!l.x&&!l.y&&!l.travelX&&!l.travelY))
  const assetFor=id=>id===model.id?model:null
  for(let f=0;f<n;f++){
   const t=(f+.001)/30
   const {positions,layouts}=scenePlacements(b,t,t,{assetFor,layoutActor:(m,a,feet,at,clock)=>{
    if(m)return {id:actorFrame(m,a,at,clock),points:{}}
   }})
   const {x,y}=positions.left.feet,id=layouts.left.id
   assert.deepEqual([x,y],[222,333],file+' 第 '+f+' 帧脚点改变')
   const img=media.get(id.slice(7))
   assert(img&&/^ke-(?!move)/.test(path.basename(img)),file+' 意外切换到 '+img)
   if(i===8&&f===262)assert.equal(path.basename(img),'ke-5-2.png')
   if(i===9)assert.equal(path.basename(img),f>=9&&f<64?'ke-gud.png':'ke-idle.png',file+' 第 '+f+' 帧姿势错误')
   if(!sizes.has(id)){
    const data=fs.readFileSync(img)
    sizes.set(id,[data.readUInt32BE(16),data.readUInt32BE(20)])
   }
   const [w,h]=sizes.get(id),s=model.pixelScale,p=model.feet[id]
   const edge=Math.min(x-p.x*s,y-p.y*s,800-x-(w-p.x)*s,480-y-(h-p.y)*s)
   assert(edge>=0,file+' 第 '+f+' 帧肢端出界 '+edge)
   margin=Math.min(margin,edge)
  }
  total+=n;hits+=b.hits.length
 }
 assert.deepEqual(Object.keys(arts).filter(k=>k.startsWith('ke-')).sort(),[...used].sort(),'皇帝素材表多出闲置序列或缺少必需序列')
 const dir=path.join(root,'resource/vfx/vergilius/fx')
 const expectedFiles=[...used].flatMap(k=>Array.from({length:arts[k][1]},(_,i)=>k+'-'+i+'.png'))
 assert.deepEqual(fs.readdirSync(dir).filter(n=>n.startsWith('ke-')&&n.endsWith('.png')).sort(),expectedFiles.sort(),'皇帝序列文件与清单不符')
 console.log(entries.length+' 招共 '+total+' 帧，皇帝脚点固定，'+sizes.size+' 个姿势，最小画面余量 '+margin.toFixed(1)+' px，'+hits+' 次主命中')
}
check().catch(e=>{console.error(e);process.exitCode=1})
