'use strict';
// node 生成试跑.cjs <新目录> [工程目录] [Spine 回读 JSON]
const fs=require('node:fs'),path=require('node:path'),assert=require('node:assert/strict');
const {spawn}=require('node:child_process'),{once}=require('node:events');
const {createCanvas}=require('@napi-rs/canvas');
const {timings,rate,beat,names}=require('./步态.cjs'),reader=require('./读取.cjs');
const W=require('../行走/步态.cjs'),{limbs}=require('../行走/分件.cjs');
const {lower,transition}=require('./起收步.cjs');
const dest=path.resolve(process.argv[2]),project=path.resolve(process.argv[3]||path.join(__dirname,'源工程'));
const runner=reader(project,process.argv[4]),draw=transition();
const bank=[],src=[],cache=new Map(),z=1.5;
const beats=Array.from({length:rate},(_,i)=>names[beat(i)%4]);
function frame(name,i,x,alt=0){
 const key=[name,i,alt].join('/');
 if(!cache.has(key)){
   let c;
   if(name==='run'){
     c=createCanvas(560*z,516*z);
     c.getContext('2d').drawImage(runner.draw(i,z),0,64*z);
   }else if(name==='lower'||name==='raise'){
     c=draw('lean',lower[i],z,alt);
   }else c=draw(name,i,z);
   cache.set(key,bank.length);bank.push(c);
   src.push('data:image/webp;base64,'+c.encodeSync('webp',96).toString('base64'));
 }
 return {name,i,x:Math.round(x*100)/100,pic:cache.get(key)};
}
// 两步一圈。按前掌接地与蹬离时的落点推动预览标尺，游戏中的位移另由角色控制。
const step=488,spacing=step/4,travel=[0,40,80,120,160,200,240,280,320,357,400,437];
function distance(i){return Math.floor(i/12)*step+travel[i%12]}
function sequence(alt){
 const out=[],lead=alt?0:1,stop=lead?'walk_stop_alt':'walk_stop';
 const rest=limbs[1].ankle[0],depart=t=>W.footAt(limbs[1],1,t,'walk_start').x-rest;
 for(let i=10;i>0;i--)out.push(frame('idle',i,0));
 for(let i=0;i<W.start;i+=2)out.push(frame('walk_start',i,depart(i/W.start)));
 const start=depart(1);
 for(let i=0;i<lower.length;i++)out.push(frame('lower',i,start));
 // 先用远脚蹬地。收步时近、远脚分别从第 8 与第 20 格承重姿势衔接。
 const origin=start+17-distance(20),last=24*3+(lead?9:21);
 for(let f=20;f<=last;f++)out.push(frame('run',f%rate,origin+distance(f)));
 const x=out.at(-1).x+16;
 for(let i=lower.length-1;i>=0;i--)out.push(frame('raise',i,x,lead));
 const shift=t=>W.footAt(limbs[lead],lead,t,stop).x;
 for(let i=0;i<W.stop;i+=1)out.push(frame(stop,i,x+shift(i/W.stop)-shift(0)));
 for(let i=0;i<12;i++)out.push(frame('idle',i,x+shift(1)-shift(0)));
 return out;
}
const movie=createCanvas(780,720),loopView=createCanvas(780,600);
function paint(c,f){
 const {width:w,height:h}=c,g=c.getContext('2d'),zoom=h===600?1.32:1.28;
 const bg=g.createRadialGradient(w*.47,h*.43,12,w/2,h*.48,w*.82);
 bg.addColorStop(0,'#f3e9d9');bg.addColorStop(.7,'#dacac0');bg.addColorStop(1,'#c5b0ab');
 g.fillStyle=bg;g.fillRect(0,0,w,h);
 g.save();g.translate(w/2-41*zoom,h-62);g.scale(zoom,zoom);
 g.fillStyle='#58343814';g.fillRect(-340,2,740,60);
 g.fillStyle='#5e34374c';g.fillRect(-340,2,740,1);
 for(let i=-4;i<=4;i++)g.fillRect(i*spacing+f.x%spacing,2,1.2,5);
 g.save();g.translate(f.name==='run'?23:-4,1);g.scale(f.name==='run'?1.38:1,.092);
 const shadow=g.createRadialGradient(0,0,1,0,0,115);
 shadow.addColorStop(0,'#31162666');shadow.addColorStop(1,'#31162600');
 g.fillStyle=shadow;g.fillRect(-115,-115,230,230);g.restore();
 g.imageSmoothingQuality='high';g.drawImage(bank[f.pic],-244,-484,560,516);g.restore();
}
async function encode(c,seq,gif){
 const {width,height}=c,ext=gif?'.gif':'.mp4',out=path.join(dest,'卢西奥试跑'+ext);
 const extra=gif?['-filter_complex','scale=546:420:flags=lanczos,split[a][b];[a]palettegen=reserve_transparent=0[p];[b][p]paletteuse=dither=bayer:bayer_scale=4:diff_mode=rectangle','-loop','0']:
   ['-c:v','libx264','-pix_fmt','yuv420p','-preset','veryfast','-crf','14','-movflags','+faststart'];
 const ff=spawn(process.env.FFMPEG||'ffmpeg',['-hide_banner','-loglevel','error','-nostdin','-n','-threads','1','-filter_threads','1','-filter_complex_threads','1',
  '-f','rawvideo','-pix_fmt','rgba','-s',width+'x'+height,'-r',String(rate),'-i','pipe:0','-an',...extra,'-threads','1',out],
  {windowsHide:true,stdio:['pipe','ignore','inherit']});
 const done=once(ff,'exit'),g=c.getContext('2d');
 for(const f of seq){
  paint(c,f);
  if(!ff.stdin.write(Buffer.from(g.getImageData(0,0,width,height).data.buffer)))await once(ff.stdin,'drain');
 }
 ff.stdin.end();assert.equal((await done)[0],0,'编码失败 '+ext);
 console.log(ext+'  '+seq.length+' 帧');
}
async function main(){
 fs.mkdirSync(dest);
 const loop=Array.from({length:rate},(_,i)=>frame('run',i,distance(i)));
 const show=[sequence(0),sequence(1)];
 const html=fs.readFileSync(path.join(__dirname,'试跑模板.html'),'utf8').replace('__DATA__',()=>JSON.stringify({src,loop,show,beats,spacing}));
 fs.writeFileSync(path.join(dest,'卢西奥试跑.html'),html);
 const strip=createCanvas(1664,640),ctx=strip.getContext('2d');
 for(const [j,i] of timings.entries()){
  paint(loopView,loop[i]);
  const x=j%4*416,y=Math.floor(j/4)*320;
  ctx.drawImage(loopView,x,y,416,320);
  ctx.fillStyle='#64383e';ctx.font='14px Consolas,monospace';
  ctx.fillText('run   '+String(i).padStart(2,'0')+'   /   '+(i/rate).toFixed(2)+' s',x+15,y+309);
 }
 fs.writeFileSync(path.join(dest,'八张跑姿.png'),strip.toBuffer('image/png'));
 console.log('预览画面 '+bank.length+' 张，起收步演示 '+show.map(a=>a.length).join(' / ')+' 格');
 await encode(loopView,loop,true);
 await encode(movie,show[0],false);
}
main().catch(e=>{console.error(e);process.exitCode=1});
