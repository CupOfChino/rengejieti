// 9-45 的本地分镜。只写传入的新目录。脚下为 (0,0)，向上为正，帧率固定 30。
'use strict'
const fs=require('node:fs'),path=require('node:path'),assert=require('node:assert/strict')
const {createHash}=require('node:crypto'),{spawnSync}=require('node:child_process')
const {createCanvas,loadImage}=require('@napi-rs/canvas')
const mod=path.resolve(__dirname,'../..'),vg='resource/vfx/vergilius'
const target=process.argv[2]
if(!target||fs.existsSync(target))throw Error('请指定尚不存在的暂存目录')
const out=path.resolve(target)
const materials=JSON.parse(fs.readFileSync(path.join(mod,vg,'materials.json'),'utf8'))
const sec=f=>+(f/30).toFixed(6)
const write=(file,data)=>{const p=path.join(out,file);fs.mkdirSync(path.dirname(p),{recursive:true});fs.writeFileSync(p,data,{flag:'wx'})}
const json=(file,data)=>write(file,JSON.stringify(data,null,1)+'\n')
const mix=(x,y,p)=>x+(y-x)*p,clamp=t=>Math.max(0,Math.min(1,t))
const smooth=t=>clamp(t)**2*(3-2*clamp(t)),ease=t=>1-(1-clamp(t))**3
const sin=Math.sin,cos=Math.cos,tau=2*Math.PI
const r=x=>{const v=sin(x*15.712+1.212)*4211.815;return v-Math.floor(v)}
function polygon(g,c,pts){
 g.fillStyle=c;g.beginPath()
 for(let i=0;i<pts.length;i+=2)i?g.lineTo(pts[i],pts[i+1]):g.moveTo(pts[i],pts[i+1])
 g.closePath();g.fill()
}
function oval(g,c,x,y,w,h=w,a=0){
 g.fillStyle=c;g.beginPath();g.ellipse(x,y,Math.abs(w),Math.abs(h),a,0,tau);g.fill()
}
function light(g,x,y,w,h,col){
 g.save();g.translate(x,y);g.scale(w,h)
 const m=g.createRadialGradient(0,0,0,0,0,1)
 for(const [i,c] of col.entries())m.addColorStop(i/(col.length-1),c)
 g.fillStyle=m;g.fillRect(-1,-1,2,2);g.restore()
}
function line(g,col,size,pts){
 g.strokeStyle=col;g.lineWidth=size;g.beginPath();g.moveTo(...pts[0])
 for(const a of pts.slice(1))g.lineTo(...a)
 g.stroke()
}
function seq(key,label,w,h,count,fps,draw){
 assert(count>0&&count<=96&&/^[a-z][a-z0-9-]{0,32}$/.test(key))
 const cv=createCanvas(w,h),g=cv.getContext('2d')
 for(let i=0;i<count;i++){
  g.clearRect(0,0,w,h);g.save();draw(g,i/(count-1||1),i,w,h);g.restore()
  write(vg+'/fx/'+key+'-'+i+'.png',cv.toBuffer('image/png'))
 }
 materials.effects[key]=[label,count,fps]
}
function audio(src,frame,length,key,volume=84,fadeIn=.022,fadeOut=.095){
 const file='resource/sound/'+key+'.ogg'
 fs.mkdirSync(path.join(out,path.dirname(file)),{recursive:true})
 const args=['-hide_banner','-nostdin','-loglevel','error','-threads','1','-ss',String(frame/30),'-i',path.join(mod,'video',src),'-t',String(length/30),'-vn',
 '-af','afade=t=in:d='+fadeIn+',afade=t=out:st='+Math.max(0,length/30-fadeOut)+':d='+fadeOut,'-ac','2','-ar','44100','-c:a','libvorbis','-q:a','5','-n',path.join(out,file)]
 const proc=spawnSync(process.env.FFMPEG||'ffmpeg',args,{windowsHide:true})
 if(proc.status)throw Error(proc.stderr.toString())
 if(proc.error)throw proc.error
 const sound=createHash('sha256').update('瓦伦希娜 / '+key.replaceAll('/',' / ')+'.ogg').digest('hex').slice(0,20)
 return {sound,at:0,volume,speed:1,group:0}
}
function scene(name,n,action,x,opponent){
 const actor=(key,offsetX)=>({action:key,offsetX,rise:17,flip:false,at:0,cues:[]})
 const board={version:1,name,model:'vergilius-editor-model',rightModel:opponent?'lucio-editor-target':null,
  stage:{grid:false,background:'#39373b',camera:{enabled:false,keys:[]}},duration:sec(n),steps:[],targetSteps:[],hits:[],layers:[],audioCues:[],
  actors:{left:actor(action,x-(opponent?244:400)),right:actor('idle',opponent?opponent-556:0)}}
 function fx(key,label,f,len,x,y,size,o={}){
  const [,count,fps]=materials.effects[key]||[]
  assert(count&&len>=3&&len<=240&&f>=0&&f<=240&&f+len<=n&&size<=650&&size>=8&&Math.abs(x)<=400&&Math.abs(y)<=300,[key,f,len,x,y,size,n].join(' '))
  const rate=count===1?1:+(count*30/fps/len).toFixed(6)
  assert(rate>=.25&&rate<=4,key+' '+rate)
  const side=o.side||'left'
  board.layers.push({asset:'vg-'+key,name:label,side,anchor:'feet',x,y,size,
    start:sec(f),duration:sec(len),motion:o.motion||'still',behind:!!o.back,opacity:o.alpha??1,angle:o.a||0,
    flipX:!!o.m,flipY:!!o.inv,scaleX:o.sx||1,scaleY:o.sy||1,playbackRate:rate,
    travelX:o.dx||0,travelY:o.dy||0,turn:o.turn||0,motionTime:o.dx||o.dy||o.turn?sec(o.move||Math.min(len,90)):0})
 }
 function save(file){
  assert(board.layers.length<=96&&Object.values(board.actors).every(c=>c.cues.length<=32))
  for(const items of [board.steps,board.targetSteps,board.actors.left.cues,board.actors.right.cues]) {
   assert(items.every((k,i)=>k.at>=0&&k.at<=board.duration&&(!i||items[i-1].at<k.at)))
  }
  json('分镜工程/'+file+'.vfx.json',board)
  console.log(file,n+' 帧',board.layers.length+' 层',board.hits.length+' 次命中')
 }
 return {board,fx,save}
}
function finish(){json(vg+'/materials.json',materials)}
module.exports={fs,path,mod,vg,out,write,json,materials,createCanvas,loadImage,sec,mix,clamp,smooth,ease,sin,cos,tau,r,polygon,oval,light,line,seq,audio,scene,finish}
