// 参考片按 30 fps 计帧，区间左闭右开。避开拼点、转场声和片尾归位。
// 直接运行时只向新目录导出 OGG。脚本作为模块导入时不访问视频和 FFmpeg。
import {createHash} from 'node:crypto';
import fs from 'node:fs';
import path from 'node:path';
import {fileURLToPath} from 'node:url';
import {spawnSync} from 'node:child_process';

export const reels=[
 {from:2437,to:2550,hits:[2450,2474,2515],cuts:[[2437,'01 穿身反刺'],[2470,'02 血枪贯穿'],[2506,'03 暗月离刃']]},
 {from:2560,to:2764,hits:[2597,2693,2714],cuts:[[2560,'04 迎面折斩'],[2591,'05 反手穿刺'],[2610,'06 聚血'],[2653,'07 交叉血线'],[2690,'08 血球引爆'],[2707,'09 血棘穿身']]},
 {from:2803,to:2899,hits:[2819,2830,2869],cuts:[[2803,'10 贯入'],[2824,'11 留刃连刺'],[2856,'12 卷血斩出']]},
 {from:3012,to:3223,hits:[3033,3051,3065,3154,3192],cuts:[[3012,'13 铺血起斩'],[3046,'14 旋身'],[3061,'15 反挑'],[3083,'16 悬血'],[3110,'17 化锥落雨'],[3148,'18 血海劈落'],[3172,'19 血海折返'],[3189,'20 终斩']]}
];
export const folder='维吉里乌斯/血之洗礼';
export const filename=name=>folder+'/'+name+'.ogg';
export function audioCues(reel){
 return reel.cuts.map(([frame,name],i)=>{
  const display='瓦伦希娜 / '+filename(name).split('/').join(' / ');
  const sound=createHash('sha256').update(display).digest('hex').slice(0,20);
  return {sound,at:+((frame-reel.from-(i?1:0))/30).toFixed(6),volume:85,speed:1,group:0};
 });
}
function extract(out){
 if(!out||fs.existsSync(out))throw Error('指定一个尚不存在的输出目录');
 const src=fileURLToPath(new URL('../../video/维导参考视频.mp4',import.meta.url));
 const ff=process.env.FFMPEG||'ffmpeg',hz=44100,per=hz/30;
 function run(args,input){
  const r=spawnSync(ff,['-nostdin','-hide_banner','-loglevel','error','-threads','1',...args],
    {windowsHide:true,maxBuffer:18*1024*1024,input});
  if(r.status!==0)throw r.error||Error(r.stderr.toString());
  return r.stdout;
 }
 const pcm=['-ar',String(hz),'-ac','2','-f','f32le'];
 const raw=run(['-ss','80','-i',src,'-vn',...pcm,'-']);
 const data=new Float32Array(raw.buffer,raw.byteOffset,raw.byteLength/4);
 if(data.length<2*(reels.at(-1).to-2400)*per)throw Error('参考音轨长度不足');
 fs.mkdirSync(out,{recursive:true});
 const fade=u=>.5-.5*Math.cos(Math.PI*Math.min(1,Math.max(0,u)));
 for(const reel of reels){
  for(const [i,[f,name]]of reel.cuts.entries()){
   // 非首段预留一帧。相邻两段用互补余弦衔接，整招没有加速和相位错位。
   const next=reel.cuts[i+1]?.[0];
   const begin=(f-2400-(i?1:0))*per,stop=((next??reel.to)-2400)*per;
   const clip=new Float32Array((stop-begin)*2);
   for(let j=begin;j<stop;j++){
    const gain=fade((j-begin)/(i?per:375))*fade((stop-j)/(next?per:2400));
    for(let c=0;c<2;c++)clip[2*(j-begin)+c]=gain*data[2*j+c];
   }
   run([...pcm,'-i','-','-c:a','libvorbis','-q:a','5','-n',path.join(out,name+'.ogg')],Buffer.from(clip.buffer));
  }
 }
 console.log('已按原片时间轴导出',reels.flatMap(r=>r.cuts).length,'段音效');
}
if(process.argv[1]&&path.resolve(process.argv[1])===fileURLToPath(import.meta.url))extract(process.argv[2]);
