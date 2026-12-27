// 在模组根目录运行。按声音表与独立 OGG 核验三个成片，可传入换声输出目录。
'use strict'
const fs=require('node:fs'),path=require('node:path'),assert=require('node:assert/strict'),{spawnSync}=require('node:child_process')
const {readAudioCues}=require('../../../../tools/vfx-editor/audio.mjs')
const {readCameraKeys}=require('../../../../tools/vfx-editor/scene.mjs')
const {materials}=require('../materials.cjs')
const root=path.resolve(__dirname,'../..'),video=process.argv[2]?path.resolve(process.argv[2]):path.join(root,'video')
const {cuts,cues,baptismCue}=require('./soundtrack.cjs')
const baptism=require('../../分镜工程/维吉里乌斯变身/绽放EGO-血之洗礼.vfx.json')
const ff=(...args)=>{
 const r=spawnSync(process.env.FFMPEG||'ffmpeg',['-nostdin','-v','error','-xerror','-threads','1','-filter_threads','1',...args],
  {windowsHide:true,maxBuffer:5*1024*1024})
 if(r.status!==0)throw r.error||Error(r.stderr.toString())
 return r.stdout
}
function samples(file){
 const data=ff('-i',file,'-vn','-ac','1','-ar','44100','-f','s16le','pipe:1')
 return new Int16Array(data.buffer,data.byteOffset,data.length/2)
}
function film(name){
 const {title,frames}=cuts[name]
 const file=path.join(video,title+'.mp4')
 const sum=ff('-i',file,'-an','-threads','1','-fps_mode','passthrough','-f','framemd5','pipe:1').toString()
 const rows=sum.split('\n').filter(x=>x.startsWith('0,'))
 assert(sum.includes('#tb 0: 1/30')&&rows.length===frames,title+' 帧数异常')
 rows.forEach((line,i)=>assert.equal(+line.split(',')[2],i))
 const mix=samples(file),len=frames*1470,expected=new Float32Array(len)
 assert(mix.length>=len-1024&&mix.length<=len+1024,title+' 声音长度异常')
 const bank=new Map(),windows=[]
 for(const {source,volume,at,trim=0} of cues(name)){
  if(!bank.has(source))bank.set(source,samples(source))
  const pcm=bank.get(source),first=Math.round(trim*44100),start=Math.round(at*44100)
  const end=Math.min(len,start+pcm.length-first)
  assert(end>start,source+' 空音段')
  windows.push([start,end])
  for(let j=start;j<end;j++)expected[j]+=pcm[j-start+first]*volume/100
 }
 // 在独立重建的波形上逐段检查同步。无声区扣除编码过渡，再单独验证底噪。
 let lowest=1,noise=0
 for(const [from,to] of windows){
  let xy=0,xx=0,yy=0
  for(let j=from;j<Math.min(to,mix.length);j++){
   const x=expected[j],y=mix[j]
   xy+=x*y;xx+=x*x;yy+=y*y
  }
  const corr=xy/Math.sqrt(xx*yy)
  assert(corr>.94,title+' '+(from/44100).toFixed(3)+' 秒声轨不符 '+corr)
  lowest=Math.min(lowest,corr)
 }
 if(name!=='feast'){
  assert.equal(windows.length,name==='duet'?2:1)
  for(let i=0;i<mix.length;i++){
   if(!windows.some(([start,end])=>i>=start-2048&&i<end+2048))noise=Math.max(noise,Math.abs(mix[i]))
  }
  assert(noise<=2,title+' 台词外混入其他声音')
 }
 console.log(title,frames+' 帧，'+windows.length+' 条，最低波形相关系数 '+lowest.toFixed(3),name==='feast'?'':'台词外峰值 '+noise)
}
async function check(){
 const b=baptism,c=b.stage.camera
 assert(c.enabled&&c.keys.length===16)
 assert.deepEqual(readCameraKeys(c.keys),c.keys)
 assert(c.keys[0].zoom>2&&c.keys.at(-1).zoom>2&&c.keys.some(k=>k.zoom<.8))
 assert.deepEqual(readAudioCues(b.audioCues),b.audioCues)
 assert.deepEqual(b.audioCues,[baptismCue()])
 assert.equal(b.audioCues[0].subtitle,'用这双眼铭记，但不被其所困……我将赌上性命。')
 const {assets,media}=await materials(root)
 for(const l of b.layers){
  const asset=assets.find(v=>v.id===l.asset)
  assert(asset,l.name)
  for(const url of asset.frames)assert(fs.existsSync(media.get(url.slice(7))),url)
 }
 const beads=b.layers.findIndex(l=>l.asset==='vg-baptism-beads')
 assert(beads>=0&&beads<b.layers.findIndex(l=>l.asset==='vg-baptism-wrap'))
 assert.equal(Math.round((b.layers[beads].start+b.layers[beads].duration)*30),147)
 for(const part of Object.keys(cuts))film(part)
}
check().catch(e=>{console.error(e);process.exitCode=1})
