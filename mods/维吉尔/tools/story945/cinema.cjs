// 生死局的独立剧情时间轴。录像只供取姿势，两段声音均按声音表独立合成。
// node tools/story945/cinema.cjs temp/剧情预览 [feast|duet]。SAMPLE=0,30,… 仅预览指定帧。
'use strict'
const fs=require('node:fs'),path=require('node:path'),assert=require('node:assert/strict')
const {spawn,spawnSync}=require('node:child_process'),{once}=require('node:events')
const {createCanvas,loadImage}=require('@napi-rs/canvas')
const {subtitle}=require('./captions.cjs')
const {soundtrack}=require('./soundtrack.cjs')
const root=path.resolve(__dirname,'../..'),material=process.env.LCART||'E:/lim/_save/素材库'
const ff=process.env.FFMPEG||'ffmpeg',fps=30
const timeline=require('../../分镜工程/蟑螂皇帝/剧情/时序.json')
const vg=path.join(root,'resource/vfx/vergilius'),feet=require('../../resource/vfx/vergilius/materials.json').poses
const locations={
 k:path.join(vg,'poses'),fx:path.join(vg,'fx'),old:path.join(root,'resource/battle-scene/reception'),
 r:'09_Rodion/特效/EGO技能特效/SkillViewEGO_2090121',h:'07_Heathcliff/特效/EGO技能特效/SkillViewEGO_2070121',
 v:'_NPC与敌人/SD/400012_Vergilius_EgoAppearance',boss:'_NPC与敌人/SD/1339_Gregor_EmperorAppearance',
 map:'_地图背景/BattleMapPreset_Cp9_CollapsedCorridor',ui:'_图标与UI/Sprite/Unit/PassiveBanner_EGO'
}
const W=800,H=480,TAU=Math.PI*2,{sin,cos}=Math
const cl=t=>Math.max(0,Math.min(1,t)),lin=(v,a,b)=>cl((v-a)/(b-a)),s=(v,a=0,b=1)=>{let t=lin(v,a,b);return t*t*(3-2*t)}
const ease=v=>1-(1-cl(v))**3,mix=(a,b,t)=>a+(b-a)*t
function rand(i){const n=sin(i*15.857+113.63)*13928.216;return n-Math.floor(n)}
const key=(t,marks)=>marks.findLast(([f])=>t>=f)?.[1]
function canvas(width,height){const c=createCanvas(width,height);return [c,c.getContext('2d')]}
const [cv,g]=canvas(960,576)
const images=new Map()
async function asset(name,folder,file){
 const src=path.resolve(material,locations[folder],file+'.png')
 assert(fs.existsSync(src),src)
 const im=await loadImage(src)
 images.set(name,im)
}
async function sprite(name,second,box,outline){
 // 仅取本地录像里专用的无帽被抓、跪地和倒地姿势。按轮廓裁开，与镜头背景分层。
 const input=path.join(root,'video',timeline[name==='held'?'feast':'duet'].source)
 const r=spawnSync(ff,['-nostdin','-loglevel','error','-threads','1','-filter_threads','1','-ss',String(second),'-i',input,
  '-vf','crop='+box,'-frames:v','1','-c:v','png','-threads','1','-f','image2pipe','pipe:1'],{windowsHide:true})
 if(r.status!==0)throw r.error||Error(r.stderr.toString())
 const im=await loadImage(r.stdout),[c,x]=canvas(im.width,im.height)
 x.beginPath();for(let n=0;n<outline.length;n+=2)x.lineTo(outline[n],outline[n+1])
 x.closePath();x.clip();x.drawImage(im,0,0);images.set(name,c)
}
const img=name=>{assert(images.has(name),String(name));return images.get(name)}
function draw(name,x,y,scale=1,ox=.5,oy=.5,rot=0,alpha=1,flip=1){
 if(alpha<=0)return
 const im=img(name)
 g.save();g.globalAlpha*=cl(alpha);g.translate(x,y);if(rot)g.rotate(rot);g.scale(scale*flip,scale)
 g.drawImage(im,-ox*im.width,-oy*im.height);g.restore()
}
function box(c,x=0,y=0,w=W,h=H,a=1){
 if(a<=0)return
 g.save();g.globalAlpha*=cl(a);g.fillStyle=c;g.fillRect(x,y,w,h);g.restore()
}
function veil(c,a){box(c,0,0,W,H,a)}
function poly(c,pts,a=1){
 if(a<=0)return
 g.save();g.globalAlpha*=cl(a);g.fillStyle=c;g.beginPath()
 for(let j=0;j<pts.length;j+=2)g.lineTo(pts[j],pts[j+1])
 g.closePath();g.fill();g.restore()
}
function stroke(c,width,pts,alpha=1){
 if(alpha<=0)return
 g.save();g.globalAlpha*=cl(alpha);g.strokeStyle=c;g.lineWidth=width;g.lineJoin='round'
 g.beginPath();for(let j=0;j<pts.length;j+=2)g.lineTo(pts[j],pts[j+1])
 g.stroke();g.restore()
}
function glow(x,y,w,h,c,alpha=1,angle=0){
 if(alpha<=0||w<=0||h<=0)return
 g.save();g.translate(x,y);g.rotate(angle);g.scale(w,h);g.globalAlpha*=cl(alpha)
 const v=g.createRadialGradient(0,0,0,0,0,1)
 v.addColorStop(0,c);v.addColorStop(.45,c+'7c');v.addColorStop(1,c+'00')
 g.fillStyle=v;g.fillRect(-1,-1,2,2);g.restore()
}
function camera(x,y,z=1,a=0,shake=0,f=0){
 g.save();g.translate(400+shake*(2*rand(f)-1),240+shake*(rand(f+71)-.5))
 g.rotate(a);g.scale(z,z);g.translate(-x,-y)
}
function scene(t,mood=0){
 box('#090610',-1500,-1000,3500,2500)
 draw('hall',400,253,.614,.5,.5,0,.85)
 box('#0d0517',-500,-500,1800,1400,.26)
 glow(400,235,640,230,'#852028',.21+mood*.18)
 for(let i=0;i<7;i++)glow(155*i-88+53*sin(i+t*.009),276+12*cos(t*.02+i),210,39+22*rand(i),'#cab1ae',.07)
 for(let j=0;j<45;j++){
  let x=rand(j+29)*1160-130+34*sin(j+t*.022),y=339-(t*(.22+rand(j+18)*.3)+rand(j+2)*319)%327
  box(j%4?'#f8c2ae':'#fe6440',x,y,1+j%2,1+.55*(j%3),.26+.18*sin(j+t*.067))
 }
}
function shade(strength=1){
 const v=g.createRadialGradient(405,237,105,405,237,492)
 v.addColorStop(0,'#03000900');v.addColorStop(.62,'#06000e34');v.addColorStop(1,'#030006e0')
 box(v,0,0,W,H,strength)
}
function streaks(t,x,y,amount,power,ink,tilt=0){
 for(let j=0;j<amount;j++){
  const a=TAU*rand(j+923),r=145+((rand(j)*3100-t*23)%390+390)%390
  const u=cos(a),v=sin(a)*.71,l=(50+270*rand(j+44))*power,w=(.35+1.1*rand(2*j))*power
  poly(ink,[x+r*u,y+r*v,x+(r+l)*u+w*v+tilt,y+(r+l)*v-w*u,x+(r+l)*u-w*v+tilt,y+(r+l)*v+w*u],.25+.68*rand(j))
 }
}
function sparks(t,x,y,size=1,col='#ffe6ad',n=38){
 if(t<0||t>29)return
 for(let j=0;j<n;j++){
  const age=t-rand(j+8)*3,life=8+18*rand(j+3)
  if(age<0||age>=life)continue
  const a=rand(j+2)*TAU,v=(6+22*rand(j+7))*size,p=age/life
  const r=(age-age*p*.37)*v+rand(j)*22,u=cos(a),w=sin(a),cx=x+u*r,cy=y+w*r*.81+age*age*.36
  const len=(1-p)*v*(.7+rand(j+73)*1.75),th=(.7+rand(j+12)*2.8)*size
  poly(col,[cx+u*th,cy+w*th,cx-w*th,cy+u*th,cx-u*len,cy-w*len,cx+w*th,cy-u*th],1-p*p)
  if(j%3===0)glow(cx,cy,th*4,th*3,col,.46*(1-p))
 }
}
function impact(t,x,y,k=1,c='#ffb34c',count=22){
 if(t<0||t>26)return
 const p=t/10
 if(p<=1){
  const radius=(43+75*ease(p))*k
  glow(x,y,radius*1.8,radius*1.4,c,.85*(1-p))
  for(let i=0;i<count;i++){
   const a=i*TAU/count+.22*rand(i+4),len=radius*(.35+rand(i+11)**2*1.63),w=(.034+.33*rand(i)**2)*(1-p)
   const cx=r=>x+cos(a+r)*radius,cy=r=>y+sin(a+r)*radius
   poly(i%3===0?c:'#fff9e1',[x+cos(a)*radius*.12,y+sin(a)*radius*.12,mix(x,cx(w),.48),mix(y,cy(w),.48),x+cos(a)*len,y+sin(a)*len,mix(x,cx(-w),.31),mix(y,cy(-w),.31)],(1-p)**1.55)
  }
  glow(x,y,140*k,27*k,'#fff8da',1-p)
  glow(x,y,85*k,85*k,'#fffffc',1-p)
 }
 sparks(t,x,y,k,'#fff1c7',count+9)
}
function king(n,x,y,scale,t,alpha=1,flip=1){
 const name=n==='idle'?'ke-idle':'ke-3-'+n,im=img(name),[px,py]=feet[name]
 glow(x,y-1,355*scale,35*scale,'#040107',alpha)
 draw('n'+Math.floor((t%60+60)%60/2),x,y-3,1050*scale/img('n0').width,.5,.5,0,alpha,flip)
 draw(name,x,y,scale,px/im.width,py/im.height,0,alpha,flip)
}
const api={g,asset,sprite,img,draw,box,veil,poly,stroke,glow,camera,scene,shade,streaks,sparks,impact,king,subtitle,cl,lin,s,ease,mix,rand,key,TAU,sin,cos,canvas}
async function play(name,dir){
 const cut=timeline[name],input=path.join(root,'video',cut.source)
 assert(fs.existsSync(input)&&timeline.fps===fps)
 await asset('hall','map','battle_collapsed_corridor')
 await asset('ke-idle','k','ke-idle')
 for(let i=0;i<30;i++)await asset('n'+i,'fx','ke-nest-'+i)
 const render=await require('./'+name+'.cjs')(api,cut)
 function paint(f){
  assert(Number.isInteger(f)&&f>=0&&f<cut.frames,'帧越界 '+f)
  g.save();g.setTransform(1.2,0,0,1.2,0,0);g.imageSmoothingEnabled=true
  box('#050207');render(f);g.restore()
 }
 if(process.env.SAMPLE){
  const list=process.env.SAMPLE.split(',').map(Number)
  const cols=Math.min(list.length,4),tw=+(process.env.THUMB||280),th=tw*.6
  const [contact,q]=canvas(cols*tw,Math.ceil(list.length/cols)*th)
  list.forEach((f,i)=>{paint(f);const x=i%cols*tw,y=Math.floor(i/cols)*th
   q.drawImage(cv,x,y,tw,th);q.font='13px Consolas';q.fillStyle='#ffd473';q.fillText(String(f),x+6,y+15)})
  fs.writeFileSync(path.join(dir,name+'.jpg'),contact.toBuffer('image/jpeg',94),{flag:'wx'})
 }else{
  const film=path.join(dir,cut.title+'.mp4')
  assert(!fs.existsSync(film),film)
  const args=['-n','-nostdin','-loglevel','error','-threads','1','-filter_threads','1','-f','rawvideo','-pix_fmt','rgba','-s','960x576','-r','30','-i','pipe:0',
   ...soundtrack(name),
   '-c:v','libx264','-threads','1','-preset','veryfast','-crf','16','-pix_fmt','yuv420p','-c:a','aac','-b:a','160k','-ar','44100','-movflags','+faststart',film]
  const proc=spawn(ff,args,{windowsHide:true,stdio:['pipe','ignore','inherit']}),closed=once(proc,'close')
  try{
   for(let f=0;f<cut.frames;f++){
    paint(f)
    if(!proc.stdin.write(Buffer.from(g.getImageData(0,0,960,576).data)))await once(proc.stdin,'drain')
    if(f%240===239)console.log(cut.title,f+1,'/',cut.frames)
   }
  }finally{proc.stdin.end()}
  assert.equal((await closed)[0],0)
 }
 console.log(name,cut.frames,'帧',images.size,'个素材')
 images.clear()
}
async function main(){
 const dest=process.argv[2],which=process.argv[3]
 assert(dest&&(!which||['feast','duet'].includes(which)),'请指定暂存目录，可选 feast 或 duet')
 fs.mkdirSync(dest,{recursive:true})
 for(const name of which?[which]:['feast','duet'])await play(name,dest)
}
main().catch(e=>{console.error(e);process.exitCode=1})
