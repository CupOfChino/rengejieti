'use strict'
// 读取游戏将要播放的时间表与成品透明帧，预览不另算动作。
const fs=require('node:fs'),path=require('node:path'),{spawn}=require('node:child_process')
const {once}=require('node:events')
const {createCanvas,loadImage}=require('@napi-rs/canvas'),{file}=require('./build.cjs')
const out=path.resolve(process.argv[2]),source=path.resolve(process.argv[3]||path.join(__dirname,'../../resource/vfx/vergilius/investigator'))
const ff=process.env.FFMPEG||'ffmpeg'
// 在 temp 烘焙后可以整套搬到指定的预览目录。页面相对路径以最终文件位置为准。
const pageDir=path.resolve(process.argv[4]||out)
const pathOf=id=>file(id,source)
const keys={},frames={}
for(const line of fs.readFileSync(path.join(source,'animation.bytes'),'utf8').trim().split(/\r?\n/)){
 const [name,loop,...seq]=line.split('|')
 keys[name]=seq.map(chunk=>{
   const [id,x,y,t]=chunk.split(',')
   frames[id]={x:+x,y:+y,url:path.relative(pageDir,pathOf(id)).replaceAll('\\','/')}
   return [id,+t]
 })
}
const W=804,H=464,step=120
const images={}
function at(k,t){
 let seq=keys[k],duration=seq.reduce((s,row)=>s+row[1],0)
 t=t*step%duration
 for(let [id,dt] of seq){if(t<dt)return id;t-=dt}
 return seq[0][0]
}
function surface(){
 const c=createCanvas(W,H),g=c.getContext('2d')
 const gradient=g.createLinearGradient(0,0,0,H)
 gradient.addColorStop(0,'#f5efe6');gradient.addColorStop(1,'#ded1c3')
 g.fillStyle=gradient;g.fillRect(0,0,W,H)
 g.fillStyle='#beafa1';g.fillRect(402,24,1,416)
 for(const [left,cn,en] of [[0,'行走','WALK'],[402,'奔跑','RUN']]){
   g.fillStyle='#923339';g.fillRect(left+24,26,3,18)
   g.fillStyle='#422e2b';g.font='bold 17px "Microsoft YaHei"';g.fillText(cn,left+36,42)
   g.fillStyle='#896d63';g.font='12px Arial';g.fillText(en,left+83,41)
 }
 return c
}
const base=surface()
function compose(t){
 const c=createCanvas(W,H),g=c.getContext('2d')
 g.drawImage(base,0,0)
 for(const [left,k,pivot,speed] of [[0,'walk',174,166.5],[402,'run',198,472]]){
   const x=left+pivot,y=422,id=at(k,t),{x:u,y:v}=frames[id],img=images[id],scale=.75
   g.save();g.beginPath();g.rect(left+18,50,366,399);g.clip()
   g.fillStyle='#ab9685';g.fillRect(left+18,y,366,1)
   g.fillStyle='#baa799'
   let spacing=speed*scale*(k==='walk'?1.2:1)/4
   for(let d=x-speed*scale*t%spacing-spacing*6;d<left+400;d+=spacing)g.fillRect(Math.round(d),y+1,1,5)
   const grad=g.createRadialGradient(0,0,0,0,0,1)
   grad.addColorStop(0,'#41292765');grad.addColorStop(1,'#41292700')
   g.save();g.translate(x,y);g.scale(91,7);g.fillStyle=grad;g.fillRect(-1,-1,2,2);g.restore()
   g.imageSmoothingQuality='high';g.drawImage(img,x-u*scale,y-v*scale,img.width*scale,img.height*scale)
   g.restore()
 }
 return c
}
async function encode(args,indices){
 const proc=spawn(ff,['-loglevel','error','-threads','1','-filter_threads','1','-filter_complex_threads','1','-f','rawvideo','-pix_fmt','rgba','-s',W+'x'+H,'-r','30','-i','pipe:0',...args],{windowsHide:true,stdio:['pipe','ignore','inherit']})
 const done=once(proc,'close')
 for(const index of indices){
   const buf=compose(index/30).data()
   if(!proc.stdin.write(buf))await once(proc.stdin,'drain')
 }
 proc.stdin.end()
 if((await done)[0])throw Error('动图编码失败')
}
async function main(){
 fs.mkdirSync(out)
 const template=fs.readFileSync(path.join(__dirname,'viewer.html'),'utf8')
 fs.writeFileSync(path.join(out,'维导试演.html'),template.replace('/*DATA*/null',JSON.stringify({keys,frames})))
 if(process.argv.includes('--page-only'))return
 for(const key of ['walk','run'])for(const [id] of keys[key])images[id]=await loadImage(pathOf(id))
 const palette=path.join(out,'palette.png')
 fs.writeFileSync(path.join(out,'抽帧.png'),compose(.22).toBuffer('image/png'))
 await encode(['-vf','palettegen=stats_mode=full:reserve_transparent=0','-frames:v','1','-update','1',palette],Array.from({length:20},(_,i)=>i*2))
 await encode(['-i',palette,'-lavfi','paletteuse=dither=bayer:bayer_scale=4:diff_mode=rectangle','-loop','0',path.join(out,'维吉里乌斯走跑.gif')],Array.from({length:180},(_,i)=>i))
}
main().catch(e=>{console.error(e);process.exitCode=1})
