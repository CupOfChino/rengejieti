'use strict';
// node 检查.cjs 源工程 [Spine 回读 JSON]。按实际时点检查双腿的图层、网格、轮廓、接地、循环。
const path=require('node:path'),assert=require('node:assert/strict'),reader=require('./读取.cjs');
const {timings,rate}=require('./步态.cjs');
const dir=path.resolve(process.argv[2]||path.join(__dirname,'源工程'));
const ref=reader(dir),model=reader(dir,process.argv[3]);
const unique=new Set(),first=model.geo(0);let max=0,count=0;
for(let i=0;i<=rate*4;i++){
 const f=i/4,parts=model.geo(f),original=ref.geo(f);
 const names=parts.map(x=>x.name);
 assert.deepEqual(names,original.map(x=>x.name));
 const legs=names.filter(name=>/^(far|near)_/.test(name)).join(':');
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
  const c=model.draw(f),{width:w,height:h}=c,d=c.getContext('2d').getImageData(0,0,w,h).data;
  let low=0;
  for(let k=3;k<d.length;k+=4)if(d[k]>128){
   const x=(k>>2)%w,y=Math.floor((k>>2)/w);
   assert(x>1&&x<w-2&&y>1&&y<h-2,'画面边缘 '+f);
   low=y;
  }
  assert(low<=416,'穿地 '+f);
  if(f%12>=8||f%12===0)assert(Math.abs(415-low)<=1,'未落地 '+f);
  else assert(low<415,'腾空不完整 '+f);
 }
}
assert.equal(unique.size,8);assert(max<.16,'回读差距 '+max);
console.log('24 格，8 姿势，循环与落地通过。'+count+' 个三角形采样，最大偏移 '+max.toFixed(4)+' px。');
