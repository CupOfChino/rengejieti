'use strict';
// node 生成试跑.cjs <模型包目录> [动图和分解图输出目录]，HTML 放在模型包的同级。
const path=require('node:path'),fs=require('node:fs'),{createCanvas,loadImage}=require('@napi-rs/canvas');
const {spawn}=require('node:child_process'),{once}=require('node:events');
const {timings,names,rate}=require('./步态.cjs');
const dir=path.resolve(process.argv[2]),out=path.resolve(process.argv[3]||path.dirname(dir));
const clips={};
for(const line of fs.readFileSync(path.join(dir,'animation.bytes'),'utf8').trim().split(/\r?\n/)){
 const [id,loop,...frames]=line.split('|');
 clips[id]=frames.map(s=>{const [name,x,y,n]=s.split(',');return [name,+x,+y,+n]});
}
const labels=timings.map((f,i)=>[f,names[i%4]+(i<4?' Ⅰ':' Ⅱ')]);
const html=fs.readFileSync(path.join(__dirname,'试跑模板.html'),'utf8')
 .replace('__BASE__',JSON.stringify(encodeURIComponent(path.basename(dir))))
 .replace('__CLIPS__',JSON.stringify(clips)).replace('__BEATS__',JSON.stringify(labels));
function card(img,x,y,scroll){
 const c=createCanvas(496,444),g=c.getContext('2d'),bg=g.createRadialGradient(237,173,10,240,209,353);
 bg.addColorStop(0,'#f0e5d6');bg.addColorStop(1,'#c7b5ac');g.fillStyle=bg;g.fillRect(0,0,496,444);
 g.fillStyle='#57383714';g.fillRect(0,416,496,28);g.fillStyle='#643e4059';g.fillRect(0,416,496,1);
 for(let t=scroll%96;t<496;t+=96)g.fillRect(t,417,1,6);
 g.save();g.translate(264,416);g.scale(1,.078);
 const shadow=g.createRadialGradient(0,0,2,0,0,150);shadow.addColorStop(0,'#4320266f');shadow.addColorStop(1,'#43202600');
 g.fillStyle=shadow;g.fillRect(-150,-150,300,300);g.restore();
 g.translate(260,416);g.scale(-1,1);g.drawImage(img,-x,-y);
 return c;
}
async function encode(frames,ext){
 const args=['-hide_banner','-loglevel','error','-nostdin','-n','-threads','1','-filter_threads','1','-filter_complex_threads','1','-f','rawvideo','-pix_fmt','rgba','-s','496x444','-r',String(rate),'-i','pipe:0','-an'];
 if(ext==='gif')args.push('-filter_complex','split[a][b];[a]palettegen=max_colors=256:reserve_transparent=0:stats_mode=diff[p];[b][p]paletteuse=dither=bayer:bayer_scale=4:diff_mode=rectangle','-loop','0');
 else args.push('-c:v','libx264','-pix_fmt','yuv420p','-preset','veryfast','-crf','14','-movflags','+faststart');
 const child=spawn(process.env.FFMPEG||'ffmpeg',[...args,'-threads','1',path.join(out,'瓦伦希娜试跑.'+ext)],{windowsHide:true,stdio:['pipe','ignore','inherit']});
 const done=once(child,'exit');
 for(let i=0;i<(ext==='gif'?1:5);i++)for(const f of frames){
   if(!child.stdin.write(f))await once(child.stdin,'drain');
 }
 child.stdin.end();if((await done)[0]!==0)throw Error('编码失败 '+ext);
}
async function main(){
 const sheet=createCanvas(1440,736),g=sheet.getContext('2d'),frames=[];
 for(const [f,[id,x,y,t]] of clips.run.entries()){
  if(t!==120/rate)throw Error('时值 '+id);
  const c=card(await loadImage(path.join(dir,'frames',id+'.png')),x,y,f*40);
  frames.push(Buffer.from(c.getContext('2d').getImageData(0,0,496,444).data.buffer));
  if(!timings.includes(f))continue;
  const j=timings.indexOf(f),u=j%4*360,v=Math.floor(j/4)*368,hold=(timings[j+1]??rate)-f;
  g.fillStyle='#36272b';g.fillRect(u,v,360,368);g.drawImage(c,u+1,v,358,320);
  g.fillStyle='#e3be88';g.font='italic 17px Georgia';g.fillText(String(f).padStart(2,'0'),u+18,v+350);
  g.fillStyle='#fff0d7';g.font='bold 17px "Microsoft YaHei"';g.fillText(labels[j][1],u+60,v+350);
  g.fillStyle='#d9c8b9';g.font='15px "Microsoft YaHei"';g.fillText(hold+' 格',u+305,v+350);
 }
 fs.writeFileSync(path.join(path.dirname(dir),'瓦伦希娜试跑.html'),html,{flag:'wx'});
 fs.writeFileSync(path.join(out,'八张跑姿.png'),sheet.toBuffer('image/png'),{flag:'wx'});
 await encode(frames,'gif');await encode(frames,'mp4');
}
main().catch(e=>{console.error(e);process.exitCode=1});
