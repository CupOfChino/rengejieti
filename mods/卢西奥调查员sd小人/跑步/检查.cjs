'use strict';
// node 检查.cjs 源工程 [Spine 回读 JSON]。按实际时点检查双腿的图层、网格、轮廓、接地、循环。
const path=require('node:path'),assert=require('node:assert/strict'),reader=require('./读取.cjs');
const {timings,rate}=require('./步态.cjs');
const {world,point}=require('../行走/骨架读取.cjs');
const dir=path.resolve(process.argv[2]||path.join(__dirname,'源工程'));
const ref=reader(dir),model=reader(dir,process.argv[3]);
const unique=new Set(),first=model.geo(0);let max=0,count=0;
const motion=[];
for(let i=0;i<=rate*4;i++){
 const f=i/4,parts=model.geo(f),original=ref.geo(f);
 const names=parts.map(x=>x.name);
 assert.deepEqual(names,original.map(x=>x.name));
 const legs=names.filter(name=>/^(far|near)_/.test(name)).join(':');
 const near=['fold','reach','plant','push','extend','retract','tuck','lift'];
 const pose=timings.findLastIndex(start=>start<=f%rate);
 assert.equal(legs,'far_'+near[(pose+4)%8]+':near_'+near[pose],'左右腿或换脚时刻异常 '+f);
 assert(names.indexOf('mane')<names.indexOf('back')&&names.indexOf('back')<names.indexOf('far_'+near[(pose+4)%8]),'背剑遮挡异常 '+f);
 if(unique.has(legs)===false)assert(timings.includes(f),'换脚时刻有误 '+f);
 unique.add(legs);
 for(const [j,g] of parts.entries()){
  const h=original[j];
  assert.equal(h.pts.length,g.pts.length);
  for(const [k,pt] of g.pts.entries()){
   const q=h.pts[k];max=Math.max(max,Math.hypot(pt[0]-q[0],pt[1]-q[1]));
   if(f===rate){const p=first[j].pts[k];assert(Math.hypot(pt[0]-p[0],pt[1]-p[1])<.01,'循环有跳变 '+g.name)}
  }
  for(let k=0;k<g.tri.length;k+=3){
   const [p,q,r]=g.tri.slice(k,k+3).map(l=>g.pts[l]);
   const det=d=>(q[d]-p[d])*(r[d+1]-p[d+1])-(q[d+1]-p[d+1])*(r[d]-p[d]);
   assert(det(0)*det(2)<0,'网格翻折 '+g.name+' '+f);count++;
  }
 }
 if(Number.isInteger(f)){
  if(f<rate){
   const {b}=world(model.data,model.pose(f));
   motion.push([b.core.y,b.bend.y,point(b.long_lock,37,11)[1]]);
  }
  const c=model.draw(f),{width:w,height:h}=c,d=c.getContext('2d').getImageData(0,0,w,h).data;
  let low=0;
  for(let k=3;k<d.length;k+=4)if(d[k]>128){
   const x=(k>>2)%w,y=Math.floor((k>>2)/w);
   assert(x>1&&x<w-2&&y>1&&y<h-2,'画面边缘 '+f);
   low=y;
  }
  assert(low<=420,'穿地 '+f);
  if(f%12>=8||f%12===0){
   assert(Math.abs(419-low)<=1,'未落地 '+f);
   const side=f>=8&&f<=12?'near_':'far_';
   const foot=model.draw(f,1,name=>name.startsWith(side)).getContext('2d').getImageData(0,418,w,3).data;
   assert(foot.some((v,i)=>i%4===3&&v>128),'承重脚不对 '+f);
  }else assert(low<418,'腾空不完整 '+f);
 }
}
assert.equal(unique.size,8);assert(max<.16,'回读差距 '+max);
// 每脚从触地前一帧开始量，跨过循环边界。Spine 中 y 越小，位置越低。
for(const contact of [8,20]){
 const step=Array.from({length:12},(_,j)=>motion[(contact-1+j)%rate]);
 const lowAt=[0,1,2].map(k=>step.findIndex(p=>p[k]===Math.min(...step.map(q=>q[k]))));
 const [body,middle,tip]=lowAt;
 assert(body<middle&&middle<tip&&tip-body<=5,'辫身没有依次跟随踏步 '+contact);
 const height=step.map(p=>p[2]);
 assert(Math.max(...height)-Math.min(...height)>20,'这一步发梢缺少起伏 '+contact);
 console.log('第 '+contact+' 格落脚，辫身与发尖分别晚 '+(middle-body)+'、'+(tip-body)+' 格回落。');
}
console.log('24 格，8 姿势，循环与落地通过。'+count+' 个三角形采样，最大偏移 '+max.toFixed(4)+' px。');
