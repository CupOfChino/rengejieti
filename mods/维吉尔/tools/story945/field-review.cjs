// 复用 Test-Field.ps1 导出的精灵记录。人形和甲壳为静态位置标尺。
'use strict'
const fs=require('node:fs'),path=require('node:path'),{spawn}=require('node:child_process')
const {once}=require('node:events')
const {createCanvas,loadImage}=require('../../temp/node_modules/@napi-rs/canvas')
const folder=path.join(__dirname,'../../resource/vfx/vergilius/field')
const input=fs.readFileSync(process.argv[2]),target=process.argv[3]
if(!target||fs.existsSync(target))throw Error('请指定新的预览路径')
const W=1280,H=800,unit=H/5.6,canvas=createCanvas(W,H),g=canvas.getContext('2d')
let offset=0
const int=()=>{const n=input.readInt32LE(offset);offset+=4;return n}
const num=()=>{const n=input.readFloatLE(offset);offset+=4;return n}
function text(s,x,y,sz,color,align='left'){
 g.fillStyle=color;g.font='bold '+sz+'px "Microsoft YaHei", sans-serif';g.textAlign=align;g.fillText(s,x,y)
}
function ellipse(x,y,w,h,c){g.fillStyle=c;g.beginPath();g.ellipse(x,y,w,h,0,0,Math.PI*2);g.fill()}
function marker(x,y,right){
 g.save();g.translate(x,y);ellipse(0,0,64,8,'#08060ad0')
 const shape=new Path2D(right?'M-6 -141 L-21 -110 L-43 -121 L-35 -80 L-63 -8 L-35 -17 L-25 -5 L11 -15 L53 -4 L35 -65 L43 -112 L19 -110 L14 -137 Z':'M-16 -103 L-23 -91 L-31 -39 L-22 -41 L-25 -14 L-15 -19 L-13 0 L-2 0 L-3 -35 L6 -36 L11 -2 L23 0 L20 -25 L28 -21 L18 -67 L24 -61 L21 -87 L11 -100 Z')
 g.fillStyle=right?'#201615':'#171319';g.fill(shape);g.strokeStyle=right?'#a06c43':'#b6a998';g.lineWidth=1.6;g.stroke(shape)
 if(!right){
  ellipse(-2,-114,14,17,'#c3afa2');ellipse(-2,-113,13,16,'#231c22')
  g.fillStyle='#76534a';g.fillRect(-2,-91,3,47);g.fillRect(-16,-51,30,3)
  g.strokeStyle='#796969';g.beginPath();g.moveTo(-17,-95);g.lineTo(3,-70);g.lineTo(13,-93);g.stroke()
 }else{
  for(let i=0;i<5;i++){g.strokeStyle=['#805544','#714637','#69473a','#53392e','#523728'][i]
   g.beginPath();g.moveTo(-32+i,-94+i*14);g.lineTo(2,-62+i*12);g.lineTo(38-i,-99+i*15);g.stroke()}
  ellipse(1,-99,11,17,'#956340');ellipse(1,-99,9,15,'#241c1b')
 }
 g.restore()
}
const {Path2D}=require('../../temp/node_modules/@napi-rs/canvas')
async function main(){
 const bg=await loadImage(path.join(folder,'dustpit.png')),fx=await loadImage(path.join(folder,'field.png'))
 const still=target.endsWith('.png')
 const child=still?null:spawn(process.env.FFMPEG||'ffmpeg',['-loglevel','error','-threads','1','-f','rawvideo','-pixel_format','rgba','-s',W+'x'+H,'-framerate','24','-i','pipe:0','-an','-c:v','libx264','-crf','16','-preset','veryfast','-threads','1','-pix_fmt','yuv420p','-movflags','+faststart','-n',target],{windowsHide:true,stdio:['pipe','ignore','inherit']})
 const done=child&&once(child,'close')
 if(child)child.stdin.on('error',e=>{if(e.code!=='EPIPE')throw e})
 const back=createCanvas(W,H),gc=back.getContext('2d'),w=H*Math.max(1.6/.72+.7,(5/3)*(1/.72+.28))
 gc.drawImage(bg,(W-w)/2,(H-.6*w)/2,w,.6*w)
 const ax=640-1.75*unit,ex=640+1.68*unit,base=400+.62*unit
 while(offset<input.length){
  const f=int(),armor=int(),shield=int(),bugs=int(),count=int(),sprites=[]
  for(let i=0;i<count;i++)sprites.push([int(),int(),int(),int(),num(),int(),num(),num(),num(),num(),num()])
  if(still&&f!==+(process.argv[4]||32))continue
  g.drawImage(back,0,0)
  const draw=([sx,sy,sw,sh,p,order,x,y,s,r,alpha])=>{
   const size=unit*s
   g.save();g.translate(640+x*unit,400-y*unit);g.rotate(-r*Math.PI/180);g.globalAlpha=alpha
   g.drawImage(fx,sx,sy,sw,sh,-p*size,-.5*size*sh/sw,size,size*sh/sw);g.restore()
  }
  sprites.sort((a,b)=>a[5]-b[5])
  sprites.filter(a=>a[5]<0).forEach(draw);marker(ax,base,false);marker(ex,base,true);sprites.filter(a=>a[5]>=0).forEach(draw)
  text('9-45   /   生死局',42,55,19,'#edbe82')
  text('战场常驻效果',42,95,30,'#f4e6d5')
  text('离线预演   ·   示意站位',W-42,60,16,'#cabdb1','right')
  for(const [x,label,sub,col] of [[ax,'血幕   '+shield,bugs?'攻击害虫   '+bugs:'友方','#ff9287'],[ex,'防御害虫   '+armor,'皇帝','#f9ba72']]){
   g.fillStyle='#09080bdc';g.fillRect(x-103,base+29,206,73)
   text(label,x,base+58,20,col,'center');text(sub,x,base+86,16,'#c3b8b0','center')
  }
  const scenes=['开场','接敌','虫甲削减','破甲与破盾','恢复']
  for(let i=0;i<5;i++){
   let x=50+i*237
   g.fillStyle=i===Math.floor(f/48)?'#e3ad70':'#463738';g.fillRect(x,744,225,3)
   text(scenes[i],x,729,18,i===Math.floor(f/48)?'#f7d6a2':'#afa09b')
  }
  if(still){fs.writeFileSync(target,canvas.toBuffer('image/png'),{flag:'wx'});return}
  if(!child.stdin.write(canvas.data()))await once(child.stdin,'drain')
 }
 if(!child)throw Error('未找到预览帧')
 child.stdin.end();if((await done)[0]!==0)throw Error('视频输出失败')
}
main().catch(e=>{console.error(e);process.exitCode=1})
