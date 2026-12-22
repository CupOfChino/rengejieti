// node 导出工程.cjs <新工程目录>。将 Spine 4.0 图集的分件还原成 3.8 编辑器所需的独立素材。
'use strict';
const fs=require('node:fs'),path=require('node:path');
const {createCanvas,ImageData}=require('@napi-rs/canvas');
const {load,geometry,render,sample,unit,world}=require('./骨架读取.cjs'),walk=require('./步态.cjs');
const src=path.resolve(__dirname,'../../valencina_ref/spine_import/thumb_father');
const rig=load(src);
const d=rig.data=walk.build(rig.data);
function check(c,why){if(!c)throw new Error(why)}
function compare(a,t,b,u){
 const ga=geometry(d,sample(d,a,t/30)),gb=geometry(d,sample(d,b,u/30));
 let max=0;
 ga.forEach((g,i)=>g.pts.forEach(([x,y],j)=>max=Math.max(max,Math.hypot(gb[i].pts[j][0]-x,gb[i].pts[j][1]-y)*unit)));
 check(max<.012,a+' → '+b+' 衔接偏移 '+max);
 console.log(a+' → '+b+'  接缝 '+max.toFixed(4)+' px');
}
compare('idle',0,'walk_start',0);compare('walk_start',walk.start,'walk',walk.cycle/2);
compare('walk',0,'walk',walk.cycle);
for(let clip of ['walk_stop','walk_stop_alt']){
 compare('walk',clip==='walk_stop'?0:walk.cycle/2,clip,0);
 compare(clip,walk.stop,'idle',0);
}
// 在实际纹理的不透明轮廓上检查，不能只比骨骼中心或包含透明边的网格外框。
function clearance(keys){
 const width=158,height=164;
 const layer=slot=>render(rig,keys,{width,height,cx:150,ground:198,visible:n=>n===slot}).data;
 const leg=layer('leg_r'),coat=layer('clothes_r');
 function left(img,y){
  let x=0;while(x<width&&img[4*(y*width+x)+3]<100)x++;return x;
 }
 let gap=width;
 for(let y=0;y<height;y++){
  const l=left(leg,y);if(l===width)continue;
  gap=Math.min(gap,l-left(coat,y));
 }
 return gap;
}
let count=0,worst=0;
for(let [clip,frames] of Object.entries({walk:walk.cycle,walk_start:walk.start,walk_stop:walk.stop,walk_stop_alt:walk.stop})){
 let minGap=Infinity;
 const headX=[],neckX=[];
 for(let i=0;i<=frames*3;i++){
  const keys=sample(d,clip,i/90),bones=world(d,keys).b;
  minGap=Math.min(minGap,clearance(keys));
  check(minGap>=2,clip+' 第 '+(i/3).toFixed(2)+' 帧远腿离前襟外缘仅 '+minGap+' px');
  check(Math.abs(bones.head.a-93.25)<1e-6,'头部角度变化');
  headX.push(bones.head.x*unit);
  neckX.push((bones.head.x-bones.arm_l2.x)*unit);
  for(const layer of geometry(d,keys)){
   for(let j=0;j<layer.tri.length;j+=3){
    const [p,q,r]=layer.tri.slice(j,j+3).map(k=>layer.pts[k]);
    let det=k=>(q[k]-p[k])*(r[k+1]-p[k+1])-(r[k]-p[k])*(q[k+1]-p[k+1]);
    check(det(0)*det(2)<0,'网格翻折 '+clip+' '+i+' '+layer.name);
    count++;
   }
   for(const [x,y] of layer.pts)check(224+x*unit>=1&&224+x*unit<=459&&495-y*unit>=1&&495-y*unit<=515,'画面越界 '+clip+' '+i+' '+layer.name);
  }
  if(clip==='walk'){
   for(let j=0;j<2;j++){
    const q=(i/(3*frames)+j*.5)%1;
    if(q<.09||q>.39)continue;
    let L=walk.legs[j],bone=d.bones.find(o=>o.name===L.foot);
    const ref=(bone.x-145.51)*unit-L.rest+L.center+walk.distance*(q-.25);
    worst=Math.max(worst,Math.abs(bones[L.foot].x*unit-ref));
   }
  }
 }
 const span=xs=>Math.max(...xs)-Math.min(...xs);
 check(span(headX)<2 && span(neckX)<1,clip+' 头部或相对肩膀的前后摆幅过大');
 console.log(clip+' 头部水平行程 '+span(headX).toFixed(2)+' px，相对肩膀 '+span(neckX).toFixed(2)+' px，远腿与前襟外缘最小间距 '+minGap+' px');
}
check(worst<.08,'支撑脚滑动 '+worst);
console.log(count+' 个三角形采样无翻折，头部角度不变，平踩时水平最大偏移 '+worst.toFixed(4)+' px');
if(!process.argv[2])process.exit(0);
const dest=path.resolve(process.argv[2]);
fs.mkdirSync(dest);fs.mkdirSync(path.join(dest,'images'));
for(const slot of d.slots){
 const name=slot.attachment,a=d.skins[0].attachments[slot.name][name];
 const {x,y,w,h,rot}=rig.regions[name],page=rig.page,rgba=new Uint8ClampedArray(w*h*4);
 for(let j=0;j<h;j++)for(let i=0;i<w;i++){
  const p=((y+(rot?w-i-1:j))*page.width+x+(rot?j:i))*4,q=(j*w+i)*4;
  const alpha=rgba[q+3]=page.data[p+3];
  if(alpha)for(let c=0;c<3;c++)rgba[q+c]=page.data[p+c]*255/alpha;
 }
 const base=createCanvas(w,h);base.getContext('2d').putImageData(new ImageData(rgba,w,h),0,0);
 const sprite=createCanvas(a.width,a.height),ctx=sprite.getContext('2d');
 ctx.imageSmoothingEnabled=true;ctx.imageSmoothingQuality='high';ctx.drawImage(base,0,0,a.width,a.height);
 fs.writeFileSync(path.join(dest,'images',name+'.png'),sprite.toBuffer('image/png'));
}
d.skeleton.spine='3.8.75';
d.skeleton.audio='./';
for(const a of Object.values(d.animations))for(const tr of Object.values(a.bones))
 if(tr.rotate)tr.rotate=tr.rotate.map(({time,value})=>({time,angle:value}));
fs.writeFileSync(path.join(dest,'Valencina.json'),JSON.stringify(d));
