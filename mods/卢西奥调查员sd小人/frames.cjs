'use strict';
// 120 个时值为 1 秒，24 fps 和 30 fps 共用整数时间表，不把两种节奏强制转为同一帧率。

const path=require('path'),fs=require('fs'),w=require('./行走/步态.cjs');
const {createCanvas,loadImage}=require('@napi-rs/canvas');
const {transition,lower}=require('./跑步/起收步.cjs');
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
 const frame=transition(),runner=reader(path.join(__dirname,'跑步/源工程'));
 const add=(id,k,i,lead=0)=>save(id,frame(k,i,1,lead),244,484);
 const run=Array.from({length:rate},(_,f)=>[save('run_'+f,runner.draw(f),244,420),120/rate]);
 // 伙伴待机的脚底原点见原画和 lucio-shows 的 poses.idle。
 const breath=[];
 for(let i=0;i<24;i++){
   const file=i?'待机/'+String(i).padStart(2,'0')+'.png':'idle.png';
   const img=await loadImage(path.join(__dirname,'原画',file));
   breath.push([save('rest_'+i,img,113,447),15]);
 }
 const seq=(k,n)=>Array.from({length:n},(_,i)=>[add(k+'_'+i,k,i),120/w.fps]);
 const walk=seq('walk',w.cycle),start=seq('walk_start',w.start),end=seq('walk_stop',w.stop);
 const crouch=lower.map((t,i)=>[add('lower_'+i,'lean',t),5]);
 const rise=lower.map((t,i)=>[add('raise_'+i,'lean',t,1),5]).reverse();
 for(const key of ['idle','battle_idle','sp_idle'])clip(key,true,breath);
 for(const key of ['walk','move'])clip(key,true,walk);
 clip('walk_start',false,start);
 clip('walk_end',false,end);
 clip('run',true,run);
 // 与预览共用压身和收辫。起跑时隔帧取放辫姿势，衔接第 20 格。停下用近脚承重。
 clip('run_start',false,[...start.filter((_,i)=>i%2===0).map(([id])=>[id,5]),...crouch,...run.slice(20)]);
 clip('run_end',false,[run[8],run[9],...rise,...seq('walk_stop_alt',w.stop).map(([id])=>[id,5])]);
 const assets={};
 for(const [k,file,x,y] of [
   ['draw','skill1_2',210,327],['thrust','skill1_4',550,374],['guard','gud',333,506],
   ['evade','miss',393,488],['impact','dmg',224,488],['fallen','dead',123,379]
 ])assets[k]=save(k,await loadImage(path.join(__dirname,'原画/战斗',file+'.png')),x,y);
 const {draw,thrust,guard,evade,impact,fallen}=assets,rest=breath[0][0];
 for(const k of ['attack','brawl'])clip(k,false,[[thrust,36],[rest,4]]);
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
