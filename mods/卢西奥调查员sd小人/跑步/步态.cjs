'use strict';
// 位置按原图标点，向右、向下为正，角度顺时针。输出换成 Spine 3.8 的 Y 向上。
const {pieces,poses}=require('./造型.cjs'),fs=require('node:fs'),path=require('node:path');
const ground=337,origin=210,rate=24,round=x=>Math.round(x*1e5)/1e5;
const clamp=t=>Math.max(0,Math.min(1,t)),smooth=t=>clamp(t)**2*(3-2*clamp(t));
const lift=[0,-2.7,-4.8,-5.7,-5.3,-4.1,-2.2,.8,4.3,6.5,5.2,2.8];
const drive=[-2,-2.8,-3.4,-3.6,-3.1,-2.3,-1.1,1,2.5,3,1.7,-.3];
const timings=[0,6,8,10,12,18,20,22];
const names=['蹬伸','回收','换脚','发力'];
const variants=['fold','reach','plant','push','extend','retract','tuck','lift'];
function beat(f){return timings.findLastIndex(i=>i<=f%24)}
const weight=(key,f)=>({[key]:clamp(f),core:1-clamp(f)});
const phase=(t,d=0)=>Math.sin((t-d)*Math.PI/6);
// 发绳、辫身和两绺发梢。各点依次记录绑定位置、自然下垂量、起伏倍率和相对延迟帧。
const braid=[
 ['hair',132,44,0,1,0],['braid',171,64,0,1.08,.4],['tips',210,72,2,1.37,.95],
 ['bend',249,62,7,1.7,1.5],['crest',293,44,17,2.1,2.1],['wisp',333,40,25,2.5,2.65],
 ['locks',373,46,28,2.95,3.2],['end',420,48,32,3.35,3.8]
];
// 与落脚共用重心轨道。相邻三帧平滑承重瞬间的冲击，再对半帧之间的位置插值。
const filtered=lift.map((y,f)=>.25*(lift[(f+11)%12]+2*y+lift[(f+1)%12]));
function follow(f){
 const n=Math.floor(f),t=f-n;
 return filtered[(n+12)%12]*(1-t)+filtered[(n+13)%12]*t;
}
function ripple(key,i){
 // 发绳钉在头上。后面各节先算延迟后的世界高度，再减去已经继承的躯干位移。
 const drop=braid.map(([name,x,y,sag,gain,lag])=>{
   if(!lag)return 0;
   const breeze=1.8*lag*Math.sin((i-3.3*lag-3)*Math.PI/12);
   return sag+gain*follow(i-lag)-lift[i%12]+breeze;
 });
 let parent=0;
 for(let j=0;j<braid.length-1;j++){
   const [name,x,y]=braid[j],[,nx,ny]=braid[j+1],dx=nx-x,dy=ny-y;
   // 保留每节长度，用目标高度解世界角，再转成父骨骼下的相对角度。
   const s=(dy+drop[j+1]-drop[j])/Math.hypot(dx,dy);
   const angle=(Math.asin(Math.max(-.97,Math.min(.97,s)))-Math.atan2(dy,dx))*180/Math.PI;
   key(name,i,0,0,angle-parent);parent=angle;
 }
 // 发尖随波峰展开，短绺稍早回落。保留两侧原画的收尖和分叉。
 key('long_lock',i,0,0,6+.87*follow(i-4.35)+2*Math.sin((i-7)*Math.PI/12));
 key('short_lock',i,0,0,5+1.1*follow(i-3.55)+2.5*Math.sin((i-5)*Math.PI/12));
}
function build(parts){
 const bones=[{name:'root'}],centers={root:[origin,ground]},slots=[],attachments={};
 function bone(name,x,y,parent='core'){
  const [u,v]=centers[parent];centers[name]=[x,y];
  bones.push({name,parent,x:x-u,y:v-y});
 }
 bone('core',202,177,'root');
 bone('grip',177,155);bone('tassel',103,167,'grip');bone('back',182,163);
 for(const [j,[name,x,y]] of braid.slice(0,-1).entries())bone(name,x,y,j?braid[j-1][0]:'core');
 bone('long_lock',387,35,'locks');bone('short_lock',379,52,'locks');
 for(const k of poses)bone(k,202,178);
 const index=Object.fromEntries(bones.map((b,i)=>[b.name,i]));
 // 先按顺时针写外沿，再插内点；同一变换在透明边缘也连续，避免纹理图集出裂缝。
 function mesh(key,weights,dx=26,dy=24){
  const {w,h,l,t}=parts[key],nx=Math.ceil(w/dx),ny=Math.ceil(h/dy),points=[],ids=[],vertices=[],uvs=[],triangles=[],edges=[];
  function add(x,y){ids[y*(nx+1)+x]=points.length;points.push([x/nx,y/ny])}
  for(let x=0;x<nx;x++)add(x,0);
  for(let y=0;y<ny;y++)add(nx,y);
  for(let x=nx;x>0;x--)add(x,ny);
  for(let y=ny;y>0;y--)add(0,y);
  let hull=points.length;
  for(let y=1;y<ny;y++)for(let x=1;x<nx;x++)add(x,y);
  if(key==='mane'){
   const grid=require('./辫梢.cjs')(parts[key]);
   points.splice(0,points.length,...grid.points);triangles.push(...grid.triangles);hull=grid.hull;
  }
  for(let i=0;i<hull;i++)edges.push(i*2,((i+1)%hull)*2);
  for(const [u,v,x=u*w+l,y=v*h+t,tip] of points){
   uvs.push(round(u),round(v));
   const list=Object.entries(weights(x,y,tip)).filter(([,v])=>v>1e-5);
   vertices.push(list.length);
   for(const [id,a] of list){
    const [cx,cy]=centers[id];vertices.push(index[id],round(x-cx),round(cy-y),round(a));
   }
  }
  if(key!=='mane')for(let y=0;y<ny;y++)for(let x=0;x<nx;x++){
    const p=y*(nx+1)+x,q=p+nx+1;
    triangles.push(ids[p],ids[p+1],ids[q+1],ids[q+1],ids[q],ids[p]);
  }
  return {type:'mesh',uvs,triangles,vertices,hull,edges,width:w,height:h};
 }
 function slot(name,attachment=name){
  slots.push({name,bone:'core',attachment});attachments[name]={};
 }
 function panel(name,weights,dx,dy){slot(name);attachments[name][name]=mesh(name,weights,dx,dy)}
 panel('mane',(x,y,tip)=>{
   const weights={};let parent='core',remain=1;
   for(let j=0;j<braid.length-1;j++){
     const [name,p]=braid[j];
     const a=j?smooth((x-p+33)/66):smooth((x-p-2)/25);
     weights[parent]=remain*(1-a);remain*=a;parent=name;
   }
   const a=tip?smooth((x-(tip==='short_lock'?374:385))/24):0;
   weights[parent]=remain*(1-a);if(tip)weights[tip]=remain*a;return weights;
 },9,12);
 panel('back',()=>({back:1}),160,90);
 panel('waist',()=>({core:1}),130,90);
 for(const side of ['far','near']){
  slot(side,side+'_'+variants[side==='far'?4:0]);
  for(const k of poses){
   const name=side+'_'+k;
   // 承重时，踝下完全跟随脚骨。弯膝消化髋和落点的相对位移。
   const stop={plant:277,push:277,extend:276,fold:222,retract:254,reach:260,tuck:226,lift:215}[k];
   attachments[side][name]=mesh(name,(x,y)=>weight(k,clamp((y-175)/(stop-175))),36,18);
  }
 }
 // 两手、护手、腰刀在同一组权重中，肩肘和袖口向手腕逐渐过渡。
 panel('upper',(x,y)=>weight('grip',Math.max(smooth((y-122)/25),smooth((x-180)/48)*smooth((y-101)/34))),21,12);
 panel('tassel',()=>({tassel:1}),32,60);
 const run={bones:{},slots:{}};
 for(const side of ['far','near']){
  const at=f=>side+'_'+variants[(beat(f)+(side==='far'?4:0))%8];
  run.slots[side]={attachment:[...timings,24].map(i=>({time:round(i/rate),name:at(i)}))};
 }
 function key(n,i,x=0,y=0,r=0){
   const track=run.bones[n]??={translate:[],rotate:[]},time=round(i/rate);
   track.translate.push({time,x:round(x),y:round(-y)});
   track.rotate.push({time,angle:round(-r)});
 }
 for(let i=0;i<=rate;i++){
   const f=i%12,step=(i%24)/12,w=Math.sin(step*Math.PI);
   const dy=lift[f],dx=drive[f];
   key('core',i,dx,dy);
   // 以头绳为固定点逐段延后摆动。两把剑错开峰值，流苏绕刀柄系点甩向后方。
   key('grip',i,0,0,1.1*phase(f,1.3)+.48*w);
   key('back',i,0,0,1.75*phase(f,2.8)+.55*w);
   key('tassel',i,0,0,-42+10*phase(f,3.2)+3*w);
   ripple(key,i);
   // 每种腿形有独立权重。换图前一刻仍按旧鞋形算接地，切换后即按新鞋形算。
   const a=clamp(f/6),b=clamp((f-6)/2);
   key('extend',i,-21*a**3,-10*a**3);
   key('fold',i,-6*a,20*a**3);
   key('retract',i,-25*b,-12*b);
   key('reach',i,5*b,11*b);
   key('plant',i,(clamp((f-8)/2)*2-1)*37-dx,-dy);
   key('tuck',i,-12*clamp((f-8)/2),-9*clamp((f-8)/2));
   // 第 12 格同时是下一步的第 0 格，保留上一只脚离地瞬间的最后坐标。
   const end=f===0?12:f;
   key('push',i,(clamp((end-10)/2)*2-1)*37-dx,-dy);
   key('lift',i,7*clamp((f-10)/2),10*clamp((f-10)/2));
 }
 for(const track of Object.values(run.bones)){
   if(!track.rotate.some(k=>k.angle))delete track.rotate;
   if(!track.translate.some(k=>k.x||k.y))delete track.translate;
 }
 return {skeleton:{spine:'3.8.75',fps:rate,images:'./images/',audio:'./',x:-224,y:-16,width:510,height:412},bones,slots,skins:[{name:'default',attachments}],animations:{run}};
}
async function exportRun(dir){
 fs.mkdirSync(dir);const out=path.join(dir,'images');fs.mkdirSync(out);
 const d=build(await pieces(out));
 fs.writeFileSync(path.join(dir,'LucioRun.json'),JSON.stringify(d));
}
if(require.main===module)exportRun(path.resolve(process.argv[2])).catch(e=>{console.error(e);process.exitCode=1});
module.exports={exportRun,beat,timings,names,rate,origin,ground};
