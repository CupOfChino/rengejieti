'use strict'
// 在新目录生成预览，页面从设计目录按相对路径读取模组原帧，无需 HTTP 服务。
const {createCanvas,loadImage}=require('@napi-rs/canvas')
const path=require('node:path'),fs=require('node:fs')
const {spawn}=require('node:child_process'),{once}=require('node:events')
const dir=path.resolve(__dirname,'../../../resource/vfx/vergilius/ego-move')
const dest=path.resolve(__dirname,'../../../设计/血之洗礼/走跑')
const manifest=require(path.join(dir,'index.json'))
const out=path.resolve(process.argv[2]),images=new Map()
const ratio=.62,W=940,H=384
function surface(){
 const c=createCanvas(W,H),g=c.getContext('2d')
 for(const [x,title,caption] of [[0,'行走','WALK'],[W/2,'奔跑','RUN']]){
  const bg=g.createRadialGradient(x+235,170,25,x+235,170,333)
  bg.addColorStop(0,'#f7efe3');bg.addColorStop(1,'#dacabe')
  g.fillStyle=bg;g.fillRect(x,0,W/2,H)
  g.fillStyle='#88292d';g.fillRect(x+24,24,3,17)
  g.fillStyle='#422824';g.font='bold 18px "Microsoft YaHei"';g.fillText(title,x+37,40)
  g.fillStyle='#8a665c';g.font='12px Arial';g.fillText(caption,x+84,39)
 }
 g.fillStyle='#b9a598';g.fillRect(W/2,20,1,H-40)
 return c
}
const base=surface()
function compose(time){
 const c=createCanvas(W,H),g=c.getContext('2d')
 g.drawImage(base,0,0)
 for(const [key,l,x] of [['walk',0,231],['run',W/2,802]]){
  const seq=manifest.clips[key],i=Math.floor(time*seq.fps+1e-6)%seq.frames.length
  const {file,x:u,y:v}=seq.frames[i],im=images.get(file),floor=344
  g.save();g.beginPath();g.rect(l,0,W/2,H);g.clip()
  g.fillStyle='#ae9688';g.fillRect(l+18,floor,W/2-36,1)
  const gap=seq.speed*ratio*seq.frames.length/seq.fps/(key==='walk'?2:4)
  for(let p=l+18+gap-time*ratio*seq.speed%gap;p<l+W/2-18;p+=gap)g.fillRect(Math.floor(p),floor+1,1,5)
  g.save();g.translate(x,floor);g.scale(75,6)
  const shade=g.createRadialGradient(0,0,0,0,0,1)
  shade.addColorStop(0,'#40272070');shade.addColorStop(1,'#40272000')
  g.fillStyle=shade;g.fillRect(-1,-1,2,2);g.restore()
  g.imageSmoothingQuality='high';g.drawImage(im,x-u*ratio,floor-v*ratio,im.width*ratio,im.height*ratio)
  g.restore()
 }
 return c
}
async function encode(args,indices){
 const proc=spawn(process.env.FFMPEG||'ffmpeg',['-loglevel','error','-threads','1','-filter_threads','1','-filter_complex_threads','1',
  '-f','rawvideo','-pix_fmt','rgba','-s',W+'x'+H,'-r','30','-i','pipe:0',...args],{windowsHide:true,stdio:['pipe','ignore','inherit']})
 const done=once(proc,'close')
 for(const i of indices)if(!proc.stdin.write(compose(i/30).data()))await once(proc.stdin,'drain')
 proc.stdin.end()
 if((await done)[0])throw Error('FFmpeg 编码失败')
}
async function preview(){
 fs.mkdirSync(out)
 const source=fs.readFileSync(path.join(__dirname,'viewer.html'),'utf8')
 const url=path.relative(dest,dir).replaceAll('\\','/')+'/'
 fs.writeFileSync(path.join(out,'绽放试演.html'),source.replace('/*MODEL*/null',JSON.stringify({url,...manifest})))
 if(process.argv.includes('--page-only'))return
 for(const k of ['walk','run'])for(const {file} of manifest.clips[k].frames)images.set(file,await loadImage(path.join(dir,file)))
 fs.writeFileSync(path.join(out,'sample.png'),compose(.24).toBuffer('image/png'))
 const pal=path.join(out,'palette.png')
 await encode(['-vf','palettegen=stats_mode=full:reserve_transparent=0','-frames:v','1','-update','1',pal],Array.from({length:18},(_,i)=>i*2))
 await encode(['-i',pal,'-lavfi','paletteuse=dither=bayer:bayer_scale=4:diff_mode=rectangle','-loop','0',path.join(out,'维导绽放走跑.gif')],Array.from({length:180},(_,i)=>i))
}
preview().catch(err=>{console.error(err);process.exitCode=1})
