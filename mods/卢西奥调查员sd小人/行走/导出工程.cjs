'use strict';
// node 导出工程.cjs [新目录]，不指定目录时仅校验。
const fs=require('node:fs'),path=require('node:path'),assert=require('node:assert/strict');
const {createCanvas,ImageData}=require('@napi-rs/canvas');
const K=require('./骨架读取.cjs'),W=require('./步态.cjs'),{limbs}=require('./分件.cjs');
const rig=W.build(),d=rig.data,px=K.unit;
const at=(name,i)=>K.sample(d,name,i/W.fps);
function join(a,i,b,j){
 const first=K.geometry(d,at(a,i)),next=K.geometry(d,at(b,j));
 let max=0;
 for(const [n,g] of first.entries()){
  assert.equal(g.name,next[n].name);
  for(const [k,[x,y]] of g.pts.entries()){
   const [X,Y]=next[n].pts[k];max=Math.max(max,Math.hypot(X-x,Y-y)*px);
  }
 }
 assert(max<.02,a+' → '+b+' 偏差 '+max);
 console.log(a+' '+i+' → '+b+' '+j+'  '+max.toFixed(4)+' px');
}
join('idle',0,'idle',W.clips.idle);join('idle',0,'walk_start',0);
join('walk_start',W.start,'walk',0);join('walk',W.cycle,'walk',0);
for(const n of ['walk_stop','walk_stop_alt']){
 join('walk',n==='walk_stop'?0:W.cycle/2,n,0);join(n,W.stop,'idle',0);
}
const area=(g,j)=>{
 const [a,b,c]=g.tri.slice(j,j+3).map(i=>g.pts[i]);
 return (b[0]-a[0])*(c[1]-a[1])-(b[1]-a[1])*(c[0]-a[0]);
};
const ref=Object.fromEntries(K.geometry(d,{}).map(g=>[g.name,g]));
let count=0,slip=0,grip=0,neck=0;
const local=(p,b)=>[(p.x-b.x)*b.xx+(p.y-b.y)*b.yx,(p.x-b.x)*b.xy+(p.y-b.y)*b.yy];
const init=K.world(d,at('walk',0)).b;
// 先碰到再带回。手掌贴着发束移动时，手套在辫子前，刀鞘仍在手套前。
function checkGather(name,i,k,order){
 const {touch,pull,loosen,tuck,dx,dy}=W.gather;
 if(i<touch||i>tuck)return;
 const b=K.world(d,k).b;
 assert(order.indexOf('hair')<order.indexOf('near_glove')&&order.indexOf('near_glove')<order.indexOf('wep2'),name+' '+i+' 拢辫遮挡顺序');
 if(i<=loosen){
  const x=(b.near_hand.x-b.hair_5.x)*px,y=(b.hair_5.y-b.near_hand.y)*px;
  assert(Math.hypot(x-dx,y-dy)<.02,name+' '+i+' 手掌离开辫子');
 }
 const layer=slot=>K.render(rig,k,{width:128,height:92,cx:20,ground:266,visible:n=>n===slot}).data;
 const glove=layer('near_glove'),braid=layer('hair');
 assert(glove.some((v,j)=>j%4===3&&v>128&&braid[j]>128),name+' '+i+' 手套未碰到辫子');
 if(i===touch){
  const after=K.world(d,at(name,pull)).b;
  assert(after.hair_9.x>b.near_hand.x,name+' 辫尾提前摆到手前');
 }
 if(i===tuck){
  const before=K.world(d,at(name,pull)).b;
  for(const n of ['near_hand','hair_5','hair_9'])assert(b[n].x<before[n].x,name+' '+n+' 未向前收回');
 }
}
for(const [name,len] of Object.entries(W.clips)){
 for(let i=0;i<=len*2;i++){
  const k=at(name,i/2);
  const layers=K.geometry(d,k),order=layers.map(g=>g.name);
  const hairIndex=order.indexOf('hair');
  assert(hairIndex>=0&&['wep','wep2'].every(s=>hairIndex<order.indexOf(s)),name+' '+i/2+' 长辫应在两把武器后方');
  for(const g of layers){
   for(let j=0;j<g.tri.length;j+=3){
    assert(area(ref[g.name],j)*area(g,j)>0,name+' '+i/2+' 网格翻折 '+g.name+' '+j);count++;
   }
  }
  if(name.startsWith('walk_stop')&&i%2===0)checkGather(name,i/2,k,order);
  if(name!=='walk'||i%2)continue;
  const b=K.world(d,k).b;
  const base=d.bones.find(o=>o.name==='body_3'),[nx,ny]=local(b.body_3,b.body_2);
  neck=Math.max(neck,Math.hypot(nx-base.x,ny-base.y)*px);
  // 稳定行走时，辫子从刀鞘背面垂下。检查相交的实色像素和鞘下露出的发梢。
  const layer=slot=>K.render(rig,k,{width:464,height:504,cx:156,ground:482,visible:n=>n===slot}).data;
  const hair=layer('hair'),blade=layer('wep2');
  let cross=-1,tip=-1;
  for(let j=3;j<hair.length;j+=4){
   if(hair[j]<128)continue;
   tip=Math.floor(j/(464*4));
   if(blade[j]>=200)cross=tip;
  }
  assert(cross>=0&&tip>cross,'长辫未从鞘后垂下 '+i/2);
  for(const [n,L] of limbs.entries()){
   const hand=L.id+'_hand',boot=L.id+'_shoe',p=local(b[hand],b.body_6),q=local(init[hand],init.body_6);
   grip=Math.max(grip,Math.hypot(p[0]-q[0],p[1]-q[1])*px);
   let t=(i/2/len+.5*n)%1;
   if(t>.56)continue;
   const anchor=W.footAt(L,n,i/2/len,name).roll>0?-L.toe:L.heel;
   const [x,y]=K.point(b[boot],anchor/px,(L.ankle[1]-L.sole)/px);
   slip=Math.max(slip,Math.hypot(113+x*px-anchor-L.center-(t-.25)*W.distance,447-y*px-L.sole));
  }
 }
}
assert(slip<.04 && grip<.02 && neck<.02,'落脚 '+slip+' 扶刀 '+grip+' 颈部 '+neck);
console.log('行走中颈部相对领口偏移 '+neck.toFixed(4)+' px，长辫位于武器后方并露出鞘下发梢');
console.log('两种收步的手掌接触、拢辫方向和刀鞘层级通过');
console.log(count+' 次三角形检查通过，支点误差 '+slip.toFixed(4)+' px，手与刀的相对偏移 '+grip.toFixed(4)+' px');
if(!process.argv[2])process.exit(0);
const dir=path.resolve(process.argv[2]);fs.mkdirSync(dir);fs.mkdirSync(path.join(dir,'images'));
for(const slot of d.slots){
 const name=slot.attachment,a=d.skins[0].attachments[slot.name][name];
 const {x,y,w,h,rot,image}=rig.regions[name],page=image||rig.page,rgba=new Uint8ClampedArray(w*h*4);
 for(let j=0;j<h;j++)for(let i=0;i<w;i++){
  const src=((y+(rot?w-i-1:j))*page.width+x+(rot?j:i))*4,dst=(j*w+i)*4;
  const alpha=rgba[dst+3]=page.data[src+3];
  if(alpha)for(let c=0;c<3;c++)rgba[dst+c]=page.data[src+c]*255/alpha;
 }
 const base=createCanvas(w,h);base.getContext('2d').putImageData(new ImageData(rgba,w,h),0,0);
 a.width=Math.round(a.width);a.height=Math.round(a.height);
 const sprite=createCanvas(a.width,a.height),ctx=sprite.getContext('2d');
 ctx.imageSmoothingEnabled=true;ctx.imageSmoothingQuality='high';ctx.drawImage(base,0,0,a.width,a.height);
 fs.writeFileSync(path.join(dir,'images',name+'.png'),sprite.toBuffer('image/png'));
}
fs.writeFileSync(path.join(dir,'Lucio.json'),JSON.stringify(d));
