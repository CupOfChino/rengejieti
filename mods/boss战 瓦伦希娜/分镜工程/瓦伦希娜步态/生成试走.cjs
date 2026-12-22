// node 生成试走.cjs <空输出目录> [Spine 3.8 回读 JSON]，默认读取源工程的同名 JSON。
'use strict';
const fs=require('node:fs'),path=require('node:path'),{spawn}=require('node:child_process'),{once}=require('node:events');
const {createCanvas,ImageData}=require('@napi-rs/canvas');
const {load,render,sample,geometry,unit}=require('./骨架读取.cjs');
const w=require('./步态.cjs'),dest=path.resolve(process.argv[2]);
const rig=load(path.resolve(__dirname,'../../valencina_ref/spine_import/thumb_father'));
const ref=w.build(rig.data);
const raw=JSON.parse(fs.readFileSync(process.argv[3]||path.join(__dirname,'源工程/Valencina.json'),'utf8'));
for(const a of Object.values(raw.animations))for(const item of Object.values(a.bones))if(item.rotate)for(const key of item.rotate)key.value=key.angle||0;
rig.data=raw;
const ffmpeg=process.env.FFMPEG||'ffmpeg';
const colors=['#e9dfd3','#c5b6b0','#ad9998'];
function compose(ctx,img,dx,top,s,scroll){
 const wd=ctx.canvas.width,ht=ctx.canvas.height;
 const grad=ctx.createRadialGradient(wd*.5,ht*.38,12,wd*.5,ht*.42,.76*ht);
 grad.addColorStop(0,colors[0]);grad.addColorStop(.77,colors[1]);grad.addColorStop(1,colors[2]);
 ctx.fillStyle=grad;ctx.fillRect(0,0,wd,ht);
 ctx.save();ctx.translate(dx,top);ctx.scale(s,s);
 ctx.fillStyle='#47292914';ctx.fillRect(-600,4.5,1200,145);
 ctx.fillStyle='#704e495c';ctx.fillRect(-600,4.5,1200,1);
 for(let i=-5;i<5;i++)ctx.fillRect(86*i+scroll%86,5,1.1,6);
 ctx.save();ctx.translate(-12,3);ctx.scale(1,.085);
 const shade=ctx.createRadialGradient(0,0,1,0,0,111);shade.addColorStop(0,'#3316286e');shade.addColorStop(1,'#33162800');
 ctx.fillStyle=shade;ctx.fillRect(-116,-116,232,232);ctx.restore();
 ctx.imageSmoothingQuality='high';ctx.drawImage(img,-224,-495,460,516);ctx.restore();
}
function convert(type,output){
 const args=['-hide_banner','-loglevel','error','-nostdin','-n','-threads','1','-filter_threads','1','-filter_complex_threads','1','-f','rawvideo','-pix_fmt','rgba','-s','672x768','-r','30','-i','pipe:0','-an'];
 if(type==='mp4')args.push('-c:v','libx264','-pix_fmt','yuv420p','-preset','veryfast','-crf','15','-threads','1','-movflags','+faststart');
 else args.push('-filter_complex','fps=15,scale=420:480:flags=lanczos,split[s][c];[s]palettegen=max_colors=256:stats_mode=diff:reserve_transparent=0[p];[c][p]paletteuse=dither=bayer:bayer_scale=3:diff_mode=rectangle','-loop','0','-threads','1');
 args.push(output);
 return spawn(ffmpeg,args,{windowsHide:true,stdio:['pipe','ignore','inherit']});
}
async function main(){
 fs.mkdirSync(dest);
 let max=0;
 const bank=[],src=[],index={};
 for(let [name,len] of Object.entries({idle:1,walk_start:w.start,walk:w.cycle,walk_stop:w.stop,walk_stop_alt:w.stop})){
  index[name]=[];
  for(let i=0;i<len;i++){
   const pose=sample(raw,name,i/30),m=geometry(raw,pose),orig=geometry(ref,sample(ref,name,i/30));
   for(let j=0;j<m.length;j++)for(let k=0;k<m[j].pts.length;k++){
    const [x,y]=m[j].pts[k],[a,b]=orig[j].pts[k];
    max=Math.max(max,Math.hypot(x-a,y-b)*unit);
   }
   const z=1.5,W=460*z,H=516*z;
   const png=render(rig,pose,{width:W,height:H,cx:224*z,ground:495*z,scale:unit*z});
   const card=createCanvas(W,H);
   card.getContext('2d').putImageData(new ImageData(new Uint8ClampedArray(png.data),W,H),0,0);
   index[name].push(bank.length);bank.push(card);
   src.push('data:image/webp;base64,'+card.encodeSync('webp',96).toString('base64'));
  }
 }
 if(!(max<.32))throw Error('Spine 网格偏差 '+max);
 console.log('Spine 回读网格最大偏差',max.toFixed(3),'px，独立帧数',bank.length);
 const round=x=>Math.round(1000*x)/1000;
 const fr=(name,i,x)=>({name,i,x:round(x),pic:index[name][i]});
 const loop=Array.from({length:w.cycle},(_,i)=>fr('walk',i,w.distance*i/w.cycle));
 const show=[0,1].map(alt=>{
  const arr=Array.from({length:15},()=>fr('idle',0,0));
  const home=w.legs[0],stance=w.legs[alt],end=alt?'walk_stop_alt':'walk_stop';
  const delta=w.footAt(home,0,1,'walk_start').x-home.rest;
  for(let i=0;i<w.start;i++)arr.push(fr('walk_start',i,w.footAt(home,0,i/w.start,'walk_start').x-home.rest));
  const n=w.cycle*(alt?3:2.5);
  for(let i=0;i<n;i++)arr.push(fr('walk',(i+w.cycle/2)%w.cycle,delta+w.distance*i/w.cycle));
  const base=delta+n*w.distance/w.cycle-w.footAt(stance,alt,0,end).x;
  for(let i=0;i<w.stop;i++)arr.push(fr(end,i,base+w.footAt(stance,alt,i/w.stop,end).x));
  for(let i=0;i<15;i++)arr.push(fr('idle',0,base+stance.rest));
  return arr;
 });
 const html=fs.readFileSync(path.join(__dirname,'试走模板.html'),'utf8').replace('__DATA__',()=>JSON.stringify({src,loop,show}));
 fs.writeFileSync(path.join(dest,'瓦伦希娜试走.html'),html);
 const screen=createCanvas(672,768),g=screen.getContext('2d');
 const strip=createCanvas(1280,718),sg=strip.getContext('2d');
 const angles=[['idle',0],['walk_start',8],['walk',17],['walk',25],['walk',0],['walk',6],['walk',11],['walk_stop',11]];
 for(let i=0;i<angles.length;i++){
  const [n,t]=angles[i];compose(g,bank[index[n][t]],360,698,1.38,0);
  sg.drawImage(screen,320*(i%4),359*Math.floor(i/4),320,359);
 }
 fs.writeFileSync(path.join(dest,'步态分解.png'),strip.toBuffer('image/png'));
 for(const type of ['mp4','gif']){
  const child=convert(type,path.join(dest,'瓦伦希娜行走.'+type)),done=once(child,'exit');
  for(const f of show[0]){
   compose(g,bank[f.pic],359,702,1.36,f.x);
   if(!child.stdin.write(Buffer.from(g.getImageData(0,0,672,768).data.buffer)))await once(child.stdin,'drain');
  }
  child.stdin.end();
  if((await done)[0]!==0)throw Error(type+' 编码失败');
  console.log(type,show[0].length/30,'秒');
 }
}
main().catch(e=>{console.error(e);process.exitCode=1});
