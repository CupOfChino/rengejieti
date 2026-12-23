'use strict';
// node 生成试走.cjs <新目录> [Spine 回读 JSON]。内嵌帧使试走页可离线单独打开。
const fs=require('node:fs'),path=require('node:path'),assert=require('node:assert/strict');
const {spawn}=require('node:child_process'),{once}=require('node:events');
const {createCanvas,ImageData}=require('@napi-rs/canvas');
const K=require('./骨架读取.cjs'),W=require('./步态.cjs'),{limbs}=require('./分件.cjs');
const dest=path.resolve(process.argv[2]),rig=W.build(),src=rig.data;
const d=rig.data=JSON.parse(fs.readFileSync(process.argv[3]||path.join(__dirname,'源工程/Lucio.json'),'utf8'));
assert.deepEqual(d.slots.map(s=>s.name),src.slots.map(s=>s.name));
const bank=[],frames=[],ids={};
const z=1.5,w=464*z,h=504*z,canvas=createCanvas(672,768);
let err=0;
function verify(name,i){
 const pose=K.sample(d,name,i/W.fps);
 const exact=K.geometry(src,K.sample(src,name,i/W.fps));
 const actual=K.geometry(d,pose);assert.equal(actual.length,exact.length);
 for(const [j,g] of actual.entries()){
  assert.equal(g.name,exact[j].name,name+' '+i+' 层级');
  for(const [k,[x,y]] of g.pts.entries()){
   const [a,b]=exact[j].pts[k];
   err=Math.max(err,Math.hypot(x-a,y-b)*K.unit);
  }
 }
 assert(err<.2,name+' '+i+' 回读轮廓偏差 '+err);
 return pose;
}
function savePose(name,i,k){
 const png=K.render(rig,k,{width:w,height:h,cx:156*z,ground:482*z,scale:K.unit*z});
 for(let x=0;x<w;x++)assert(!png.data[x*4+3]&&!png.data[((h-1)*w+x)*4+3],'上下裁切');
 for(let y=0;y<h;y++)assert(!png.data[y*w*4+3]&&!png.data[(y*w+w-1)*4+3],'左右裁切');
 const c=createCanvas(w,h);c.getContext('2d').putImageData(new ImageData(new Uint8ClampedArray(png.data),w,h),0,0);
 ids[name][i]=bank.length;bank.push(c);
 frames.push('data:image/webp;base64,'+c.encodeSync('webp',96).toString('base64'));
}
const frame=(name,i,x)=>({name,i,x:Math.round(1000*x)/1000,pic:ids[name][i]});
function sequence(alt){
 const home=limbs[1],lead=limbs[alt],end=alt?'walk_stop_alt':'walk_stop',arr=[];
 const departure=t=>W.footAt(home,1,t,'walk_start').x-home.ankle[0];
 for(let i=15;i>0;i--)arr.push(frame('idle',i,0));
 for(let i=0;i<W.start;i++)arr.push(frame('walk_start',i,departure(i/W.start)));
 const n=W.cycle*(alt?2.5:3);
 for(let i=0;i<n;i++)arr.push(frame('walk',i%W.cycle,departure(1)+W.distance*i/W.cycle));
 const base=departure(1)+n*W.distance/W.cycle-W.footAt(lead,alt,0,end).x;
 for(let i=0;i<W.stop;i++)arr.push(frame(end,i,base+W.footAt(lead,alt,i/W.stop,end).x));
 for(let i=0;i<15;i++)arr.push(frame('idle',i,base+lead.ankle[0]));
 return arr;
}
function paint(f,spacing){
 const g=canvas.getContext('2d'),bg=g.createRadialGradient(308,275,10,336,328,600);
 bg.addColorStop(0,'#f1e7d9');bg.addColorStop(.71,'#d8c7bf');bg.addColorStop(1,'#bfa8a6');
 g.fillStyle=bg;g.fillRect(0,0,672,768);
 g.save();g.translate(242,703);g.scale(1.43,1.43);
 g.fillStyle='#58343814';g.fillRect(-200,2,500,56);
 g.fillStyle='#5e34374c';g.fillRect(-200,2,500,1);
 for(let i=-4;i<=4;i++)g.fillRect(i*spacing+f.x%spacing,2,1.1,5);
 g.save();g.translate(-4,1);g.scale(1,.085);
 const shadow=g.createRadialGradient(0,0,1,0,0,111);
 shadow.addColorStop(0,'#31162666');shadow.addColorStop(1,'#31162600');
 g.fillStyle=shadow;g.fillRect(-114,-114,228,228);g.restore();
 g.imageSmoothingQuality='high';g.drawImage(bank[f.pic],-156,-482,464,504);g.restore();
}
async function encode(seq){
 const call=(args)=>spawn(process.env.FFMPEG||'ffmpeg',['-hide_banner','-loglevel','error','-nostdin','-n','-threads','1','-filter_threads','1','-filter_complex_threads','1',...args],{windowsHide:true,stdio:['pipe','ignore','inherit']});
 const file=path.join(dest,'卢西奥行走');
 const video=call(['-f','rawvideo','-pix_fmt','rgba','-s','672x768','-r',String(W.fps),'-i','pipe:0','-an','-c:v','libx264','-pix_fmt','yuv420p','-preset','veryfast','-crf','14','-threads','1','-movflags','+faststart',file+'.mp4']);
 const done=once(video,'exit');
 const g=canvas.getContext('2d');
 for(const f of seq){
  paint(f,seq.at(-1).x/7);
  if(!video.stdin.write(Buffer.from(g.getImageData(0,0,672,768).data.buffer)))await once(video.stdin,'drain');
 }
 video.stdin.end();assert.equal((await done)[0],0,'MP4 编码');
 const gif=call(['-i',file+'.mp4','-filter_complex','scale=392:448:flags=lanczos,split[a][b];[a]palettegen=stats_mode=diff:reserve_transparent=0[p];[b][p]paletteuse=dither=bayer:bayer_scale=4:diff_mode=rectangle','-threads','1','-loop','0',file+'.gif']);
 gif.stdin.end();assert.equal((await once(gif,'exit'))[0],0,'GIF 编码');
 // 一边看重心，一边看手腕和辫子。直接复用回读画面，每一格以半速呈现。
 const slow=createCanvas(856,506),detail=slow.getContext('2d');
 const half=call(['-f','rawvideo','-pix_fmt','rgba','-s','856x506','-r',String(W.fps/2),'-i','pipe:0','-an',
  '-filter_complex','split[a][b];[a]palettegen=stats_mode=diff:reserve_transparent=0[p];[b][p]paletteuse=dither=bayer:bayer_scale=4:diff_mode=rectangle',
  '-threads','1','-loop','0',path.join(dest,'收步拢辫慢放.gif')]);
 const finished=once(half,'exit'),first=seq.findIndex(f=>f.name==='walk_stop');
 for(const f of seq.slice(first-10)){
  paint(f,seq.at(-1).x/7);
  detail.imageSmoothingQuality='high';detail.drawImage(canvas,0,0,443,506);
  detail.save();detail.beginPath();detail.rect(443,0,413,506);detail.clip();
  const bg=detail.createRadialGradient(659,228,16,659,228,449);
  bg.addColorStop(0,'#f1e7d9');bg.addColorStop(1,'#c6b1a9');detail.fillStyle=bg;detail.fillRect(443,0,413,506);
  detail.translate(594,599);detail.scale(1.86,1.86);
  detail.drawImage(bank[f.pic],-156,-482,464,504);detail.restore();
  detail.fillStyle='#927569';detail.fillRect(442,0,2,506);
  detail.fillStyle='#70373a';detail.font='bold 17px Georgia';detail.fillText('0.5×',372,40);
  if(!half.stdin.write(Buffer.from(detail.getImageData(0,0,856,506).data.buffer)))await once(half.stdin,'drain');
 }
 half.stdin.end();assert.equal((await finished)[0],0,'收步特写编码');
 console.log('演示时长 '+seq.length/W.fps+' 秒');
}
async function main(){
 fs.mkdirSync(dest);
 for(const [name,n] of Object.entries(W.clips)){
  ids[name]=[];
  for(let i=0;i<=n;i++){
   const k=verify(name,i);
   if(i<n&&(name!=='idle'||i<=15))savePose(name,i,k);
  }
 }
 console.log('回读最大误差 '+err.toFixed(3)+' px，独立画面 '+bank.length);
 const loop=Array.from({length:W.cycle},(_,i)=>frame('walk',i,W.distance*i/W.cycle)),show=[0,1].map(sequence);
 const html=fs.readFileSync(path.join(__dirname,'试走模板.html'),'utf8').replace('__DATA__',()=>JSON.stringify({src:frames,loop,show}));
 fs.writeFileSync(path.join(dest,'卢西奥试走.html'),html);
 const strip=createCanvas(1344,768),ctx=strip.getContext('2d');
 const keys=[['idle',0],['walk_start',9],['walk',0],['walk',8],['walk',17],['walk',25],['walk_stop',10],['walk_stop',19]];
 for(const [j,[name,i]] of keys.entries()){
  paint(frame(name,i,0),101.5);
  const x=j%4*336,y=Math.floor(j/4)*384;
  ctx.drawImage(canvas,x,y,336,384);
  ctx.fillStyle='#633e38';ctx.font='12px Consolas,monospace';ctx.fillText(name+'   '+String(i).padStart(2,'0'),x+16,y+371);
 }
 fs.writeFileSync(path.join(dest,'步态分解.png'),strip.toBuffer('image/png'));
 await encode(show[0]);
}
main().catch(e=>{console.error(e);process.exitCode=1});
