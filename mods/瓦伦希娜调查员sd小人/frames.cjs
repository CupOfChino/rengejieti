'use strict';
// 120 个时值为 1 秒，24 fps 和 30 fps 共用整数时间表，不把两种节奏强制转为同一帧率。

const path=require('path'),fs=require('fs'),w=require('./行走/步态.cjs');
const {createCanvas,ImageData,loadImage}=require('@napi-rs/canvas');
const {load,sample,render,unit}=require('./行走/骨架读取.cjs');
function walker(){
 const rig=load(path.join(__dirname,'原画/thumb_father'));
 const d=rig.data=JSON.parse(fs.readFileSync(path.join(__dirname,'行走/源工程/Valencina.json'),'utf8'));
 for(const a of Object.values(d.animations))for(const item of Object.values(a.bones))for(const k of item.rotate||[])k.value=k.angle||0;
 return function frame(key,f){
  const keys=key==='lean'?lean(d,f):sample(d,key,f/w.fps);
  const {data,width,height}=render(rig,keys);
  const c=createCanvas(width,height);c.getContext('2d').putImageData(new ImageData(new Uint8ClampedArray(data),width,height),0,0);
  return c;
 };
}

// 起跑先屈膝、肩膀向前送。保持头部角度，脚底继续使用步行的两段式腿部求解。
function lean(d,t){
 const k={com:{x:-17*t/unit,y:-24*t/unit},body_1:{r:6*t},body_2:{r:21*t},
  body_7:{r:-5*t},arm_l2:{r:8*t},arm_l1:{r:18*t},arm_r:{r:7*t},
  body_8:{r:-16*t},body_9:{r:-5*t},body_10:{r:9*t},body_11:{r:6*t},
  weapon1:{r:-7*t},weapon2:{r:-7*t},
  head5:{y:-24*t/unit},head6:{y:-13*t/unit},head7:{y:-15*t/unit}};
 for(const [i,L] of w.legs.entries()){
  w.plant(d,k,L,{x:L.rest,turn:i?0:9*t,air:0});
  k[L.thigh].r*=Math.min(1,2*t);k[L.shin].r*=Math.min(1,2*t);
 }
 return k;
}
const {rate}=require('./跑步/步态.cjs'),reader=require('./跑步/读取.cjs');
async function main(){
 const out=path.resolve(process.argv[2]),dir=path.join(out,'frames');
 fs.mkdirSync(dir);
 const clips=[],names=new Set();
 // 帧一起反射到游戏的正方向，锚点用左上角起算，头像不反射。
 function save(id,img,x,y){
  const c=createCanvas(img.width,img.height),g=c.getContext('2d');
  g.translate(img.width,0);g.scale(-1,1);g.drawImage(img,0,0);
  if(names.has(id)||x<0||y<0||x>img.width||y>img.height)throw Error('帧或支点重复、越界 '+id);
  names.add(id);fs.writeFileSync(path.join(dir,id+'.png'),c.toBuffer('image/png'));
  return [id,img.width-x,y].join(',');
 }
 function clip(name,loop,frames){
   const seq=frames.map(([id,n])=>{
     if(!id||!Number.isInteger(n)||n<1)throw Error('时值错误 '+name);
     return id+','+n;
   });
   clips.push([name,loop?1:0,...seq].join('|'));
 }
 const frame=walker(),runner=reader(path.join(__dirname,'跑步/源工程'));
 const add=(id,k,i)=>save(id,frame(k,i),224,500);
 const run=Array.from({length:rate},(_,f)=>[save('run_'+f,runner.draw(f),248,416),120/rate]);
 // 与伙伴 IdleCycle 相同的呼吸和脚底支点。原图及其余 23 帧均保存在模型包的原画目录。
 const breath=[];
 for(let i=0;i<24;i++){
   const file=i?'待机/valenna_pose_idle_breath_'+String(i).padStart(2,'0')+'.png':'idle_#596.png';
   const img=await loadImage(path.join(__dirname,'原画',file));
   breath.push([save('rest_'+i,img,199,473),15]);
 }
 const walkSeq=(k,n,start=0)=>Array.from({length:n},(_,f)=>[add(k+'_'+f,k,(f+start)%n),120/w.fps]);
 const walk=walkSeq('walk',w.cycle,w.cycle/2);
 const lower=[.12,.42,.76,1].map((u,i)=>[add('lean_'+i,'lean',u),4]);
 for(const key of ['idle','battle_idle','sp_idle'])clip(key,true,breath);
 for(const key of ['walk','move'])clip(key,true,walk);
 clip('walk_start',false,walkSeq('walk_start',w.start));
 clip('walk_end',false,walkSeq('walk_stop_alt',w.stop));
 clip('run',true,run);
 clip('run_start',false,[...lower,...run.slice(20)]);
 clip('run_end',false,[run[8],run[9],...lower.slice().reverse().map(([id])=>[id,7]),[breath[0][0],4]]);
 const assets={};
 for(const [k,file,x,y] of [
   ['draw','skill1_2',201,475],['rise','skill1_4',285,660],['guard','gud_#346',240,568],
   ['evade','miss',210,477],['impact','dmg_#100',206,471],['fallen','dead_#168',166,409]
 ])assets[k]=save(k,await loadImage(path.join(__dirname,'原画',file+'.png')),x,y);
 const {draw,rise,guard,evade,impact,fallen}=assets,rest=breath[0][0];
 for(const k of ['attack','brawl'])clip(k,false,[[rise,36],[rest,4]]);
 for(const k of ['gethit','hit','hurt'])clip(k,false,[[impact,24],[rest,4]]);
 clip('guard',false,[[guard,36],[rest,4]]);
 clip('dodge',false,[[evade,24],[rest,4]]);
 clip('cast',false,[[draw,24],[guard,16],[rest,4]]);
 for(const k of ['death','coma'])clip(k,false,[[fallen,48]]);
 fs.copyFileSync(path.join(__dirname,'原画/portrait.png'),path.join(dir,'portrait.png'));
 fs.writeFileSync(path.join(out,'animation.bytes'),clips.join('\n')+'\n','utf8');
 console.log('动作组',clips.length,'帧图',names.size);
}
main().catch(e=>{console.error(e);process.exitCode=1});
