'use strict';
// 位置按原图标点，向右、向下为正，角度顺时针。输出换成 Spine 3.8 的 Y 向上。
const {pieces,poses}=require('./造型.cjs'),fs=require('node:fs'),path=require('node:path');
const ground=397,origin=220,rate=24,round=x=>Math.round(x*1e5)/1e5;
const clamp=t=>Math.max(0,Math.min(1,t)),smooth=t=>clamp(t)**2*(3-2*clamp(t));
const lift=[0,-2.7,-4.8,-5.7,-5.3,-4.1,-2.2,.8,4.3,6.5,5.2,2.8];
const drive=[-2,-2.8,-3.4,-3.6,-3.1,-2.3,-1.1,1,2.5,3,1.7,-.3];
const timings=[0,6,8,10,12,18,20,22];
const names=['蹬伸','回收','换脚','发力'];
const variants=['fold','reach','plant','push','extend','retract','tuck','lift'];
function beat(f){return timings.findLastIndex(i=>i<=f%24)}
const weight=(key,f)=>({[key]:clamp(f),core:1-clamp(f)});
const phase=(t,d=0)=>Math.sin((t-d)*Math.PI/6);
function build(parts){
 const bones=[{name:'root'}],centers={root:[origin,ground]},slots=[],attachments={};
 function bone(name,x,y,parent='core'){
  const [u,v]=centers[parent];centers[name]=[x,y];
  bones.push({name,parent,x:x-u,y:v-y});
 }
 bone('core',209,216,'root');
 bone('grip',202,206);bone('hair',165,102);bone('tips',254,107,'hair');bone('wisp',320,133,'tips');
 bone('coat',211,211);bone('edge',309,246,'coat');
 bone('tail',207,222);
 for(const k of poses)bone(k,207,222);
 const index=Object.fromEntries(bones.map((b,i)=>[b.name,i]));
 // 先按顺时针写外沿，再插内点；同一变换在透明边缘也连续，避免纹理图集出裂缝。
 function mesh(key,weights,dx=26,dy=24){
  const {w,h,l,t}=parts[key],nx=Math.ceil(w/dx),ny=Math.ceil(h/dy),points=[],ids=[],vertices=[],uvs=[],triangles=[],edges=[];
  function add(x,y){ids[y*(nx+1)+x]=points.length;points.push([x/nx,y/ny])}
  for(let x=0;x<nx;x++)add(x,0);
  for(let y=0;y<ny;y++)add(nx,y);
  for(let x=nx;x>0;x--)add(x,ny);
  for(let y=ny;y>0;y--)add(0,y);
  const hull=points.length;
  for(let i=0;i<hull;i++)edges.push(i*2,((i+1)%hull)*2);
  for(let y=1;y<ny;y++)for(let x=1;x<nx;x++)add(x,y);
  for(const [u,v] of points){
   uvs.push(round(u),round(v));
   const x=u*w+l,y=v*h+t;
   const list=Object.entries(weights(x,y)).filter(([,v])=>v>1e-5);
   vertices.push(list.length);
   for(const [id,a] of list){
    const [cx,cy]=centers[id];vertices.push(index[id],round(x-cx),round(cy-y),round(a));
   }
  }
  for(let y=0;y<ny;y++)for(let x=0;x<nx;x++){
    const p=y*(nx+1)+x,q=p+nx+1;
    triangles.push(ids[p],ids[p+1],ids[q+1],ids[q+1],ids[q],ids[p]);
  }
  return {type:'mesh',uvs,triangles,vertices,hull,edges,width:w,height:h};
 }
 function slot(name,attachment=name){
  slots.push({name,bone:'core',attachment});attachments[name]={};
 }
 function panel(name,weights,dx,dy){slot(name);attachments[name][name]=mesh(name,weights,dx,dy)}
 panel('scabbards',()=>({grip:1}),200,130);
 panel('lining',(x,y)=>weight('tail',smooth(Math.hypot(x-207,y-222)/148)),21,19);
 panel('waist',()=>({core:1}),130,90);
 for(const side of ['far','near']){
  slot(side,side+'_'+variants[side==='far'?4:0]);
  for(const k of poses){
   const name=side+'_'+k;
   // 承重时，踝下完全跟随脚骨。弯膝消化髋和落点的相对位移。
   const stop={plant:335,push:335,extend:334,fold:269,retract:310,reach:311,tuck:277,lift:264}[k];
   attachments[side][name]=mesh(name,(x,y)=>weight(k,clamp((y-219)/(stop-219))),36,18);
  }
 }
 panel('mane',(x,y)=>{
   const h=smooth((x-174)/64),b=smooth((x-235)/88);
   const end=smooth((x-312)/58)*smooth((y-107)/23);
   return {core:1-h,hair:h*(1-b),tips:h*b*(1-end),wisp:h*b*end};
 },15,16);
 panel('upper',(x,y)=>weight('grip',smooth((x-192)/83)*smooth((y-133)/32)),17,14);
 panel('coat',(x,y)=>{
   const a=smooth((x-219)/60),b=smooth((x-290)/100);
   return {core:1-a,coat:a*(1-b),edge:a*b};
 },23,25);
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
   // 手和柄、鞘共用 grip，别让护手与手指分离。发梢、金边各比根部慢约两格。
   key('grip',i,0,0,.96*phase(f,1.3)+.52*w);
   // 根部留在帽檐下，发梢与飞散的短束延后响应。里衬按离腰部的距离渐变，转弯时保留宽度。
   key('hair',i,1.8+.65*phase(f,-1),0,-5.4+2.3*phase(f,2.6)+.58*w);
   key('tips',i,6+2*phase(f,2.2),.85*phase(f,4),-1.65+3.1*phase(f,4.6)+1*w);
   key('wisp',i,0,0,5.5*phase(f,6.15)+1.35*w);
   key('coat',i,0,0,-5.85+3.05*phase(f,1.25)+1*w);
   key('edge',i,0,0,-5.2+4.2*phase(f,3.3)+1.2*w);
   key('tail',i,0,-11+6*phase(f,1.7),-27+7*phase(f,2.8)+2*w);
   // 每种腿形有独立权重。换图前一刻仍按旧鞋形算接地，切换后即按新鞋形算。
   const a=clamp(f/6),b=clamp((f-6)/2);
   key('extend',i,-22*a**3,-1-11*a**3);
   key('fold',i,-6*a,20*a**3);
   key('retract',i,-25*b,-12*b);
   key('reach',i,5*b,11*b);
   key('plant',i,(clamp((f-8)/2)*2-1)*40-dx,1-dy);
   key('tuck',i,-12*clamp((f-8)/2),-9*clamp((f-8)/2));
   // 第 12 格同时是下一步的第 0 格，保留上一只脚离地瞬间的最后坐标。
   const end=f===0?12:f;
   key('push',i,(clamp((end-10)/2)*2-1)*40-dx,1-dy);
   key('lift',i,7*clamp((f-10)/2),10*clamp((f-10)/2));
 }
 for(const track of Object.values(run.bones)){
   if(!track.rotate.some(k=>k.angle))delete track.rotate;
   if(!track.translate.some(k=>k.x||k.y))delete track.translate;
 }
 return {skeleton:{spine:'3.8.75',fps:rate,images:'./images/',audio:'./',x:-248,y:-26,width:500,height:456},bones,slots,skins:[{name:'default',attachments}],animations:{run}};
}
async function exportRun(dir){
 fs.mkdirSync(dir);const out=path.join(dir,'images');fs.mkdirSync(out);
 const d=build(await pieces(out));
 fs.writeFileSync(path.join(dir,'ValencinaRun.json'),JSON.stringify(d));
}
if(require.main===module)exportRun(path.resolve(process.argv[2])).catch(e=>{console.error(e);process.exitCode=1});
module.exports={exportRun,beat,timings,names,rate,origin,ground};
