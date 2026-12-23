// Spine 4.0 行走工程的加权网格采样。坐标系沿用 Spine，Y 向上，atlas 为预乘 alpha。
'use strict';
const fs=require('node:fs'),path=require('node:path'),{PNG}=require('pngjs');
const rad=Math.PI/180, unit=.207;
function atlas(folder,key='thumb_disciple'){
 const regions={},lines=fs.readFileSync(path.join(folder,key+'.atlas'),'utf8').split(/\r?\n/);
 const page=PNG.sync.read(fs.readFileSync(path.join(folder,lines.shift().trim())));
 let r;
 for(let line of lines){
  if(!line.trim())continue;
  const [a,b]=line.trim().split(':');
  if(!b)r=regions[a]={};
  else if(a==='bounds')[r.x,r.y,r.w,r.h]=b.split(',').map(Number);
  else if(a==='rotate')r.rot=b.trim()==='90';
 }
 return {page,regions};
}
function load(folder){
 const data=JSON.parse(fs.readFileSync(path.join(folder,'thumb_disciple.json'),'utf8'));
 return {data,...atlas(folder)};
}
const axis=(x=0,y=0,a=0,sx=1,sy=1)=>{const c=Math.cos(a*rad),s=Math.sin(a*rad);return{x,y,a,xx:c*sx,xy:-s*sy,yx:s*sx,yy:c*sy}};
const point=(b,x,y)=>[b.x+b.xx*x+b.xy*y,b.y+b.yx*x+b.yy*y];
function world(data,keys){
 const b={},list=[];
 for(const o of data.bones){
  const p=b[o.parent]||axis(),k=keys[o.name]||{},[x,y]=point(p,(o.x||0)+(k.x||0),(o.y||0)+(k.y||0));
  const a=(o.rotation||0)+(k.r||0)+(o.transform==='onlyTranslation'||o.transform==='noRotationOrReflection'?0:p.a);
  list.push(b[o.name]=axis(x,y,a,k.sx??o.scaleX,k.sy??o.scaleY));
 }
 return {b,list};
}
function geometry(data,keys,visible=()=>true){
 const {b,list}=world(data,keys),layers=[];
 const order=data.drawOrder||keys._order;
 for(const slot of (order?order.map(i=>data.slots[i]):data.slots)){
  const name=slot.attachment;
  if(!name||!visible(name))continue;
  const a=data.skins[0].attachments[slot.name][name],pts=[];
  if(a.type==='mesh'){
   let i=0,v=a.vertices;
   for(let j=0;j<a.uvs.length;j+=2){
    let n=v[i++],x=0,y=0;
    for(let h=0;h<n;h++){
     const [X,Y]=point(list[v[i]],v[i+1],v[i+2]);
     x+=X*v[i+3];y+=Y*v[i+3];i+=4;
    }
    pts.push([x,y,a.uvs[j],a.uvs[j+1]]);
   }
   layers.push({name,pts,tri:a.triangles});
  }else{
   let sub=axis(a.x||0,a.y||0,a.rotation||0,a.scaleX,a.scaleY);
   for(let [u,v] of [[0,0],[1,0],[1,1],[0,1]]){
    const [x,y]=point(sub,(u-.5)*a.width,(.5-v)*a.height);
    pts.push([...point(b[slot.bone],x,y),u,v]);
   }
   layers.push({name,pts,tri:[0,1,2,0,2,3]});
  }
 }
 return layers;
}
// 仅处理本工程导出的等间隔、线性采样关键帧，不解释原始工程的曲线或约束。
function sample(data,clip,t){
 const pose={};
 for(let [name,tracks] of Object.entries(data.animations[clip].bones)){
  const k=pose[name]={};
  for(let [kind,frames] of Object.entries(tracks)){
   let i=0;while(i<frames.length-1&&(frames[i+1].time||0)<=t+1e-7)i++;
   const l=frames[i],r=frames[i+1]||l,start=l.time||0,f=r===l?0:Math.max(0,(t-start)/(r.time-start));
   for(const q of kind==='rotate'?['angle']:['x','y']){
    const def=kind==='scale'?1:0;
    k[q==='angle'?'r':kind==='scale'?'s'+q:q]=(1-f)*(l[q]??def)+f*(r[q]??def);
   }
  }
 }
 const changes=data.animations[clip].drawOrder||data.animations[clip].draworder||[];
 for(const e of changes){
  // 3.8 回读把 1/6 秒写作 0.1667，按最近的 30 fps 采样帧切换层级。
  if((e.time||0)>t+5.1e-5)break;
  const ids=data.slots.map((s,i)=>i), order=new Array(ids.length).fill(-1);
  for(const x of e.offsets||[]){
   const i=data.slots.findIndex(s=>s.name===x.slot);
   order[i+x.offset]=i;
  }
  const rest=ids.filter(i=>!order.includes(i));
  pose._order=order.map(i=>i<0?rest.shift():i);
 }
 return pose;
}
function render(rig,keys,{width=358,height=452,cx=113,ground=447,scale=unit,visible}={}){
 const {page,regions}=rig;
 const dst=Buffer.alloc(width*height*4);
 for(const layer of geometry(rig.data,keys,visible)){
  const {x:rx,y:ry,w,h,rot}=regions[layer.name],image=regions[layer.name].image;
  const src=image?image.data:page.data,sw=image?image.width:page.width;
  const pts=layer.pts.map(([x,y,u,v])=>[cx+x*scale,ground-y*scale,rx+(rot?v*h:u*w)-.5,ry+(rot?(1-u)*w:v*h)-.5]);
  for(let i=0;i<layer.tri.length;i+=3){
   const [x,y,u,v]=pts[layer.tri[i]],[ax,ay,au,av]=pts[layer.tri[i+1]],[bx,by,bu,bv]=pts[layer.tri[i+2]];
   const x1=ax-x,x2=bx-x,y1=ay-y,y2=by-y,det=x1*y2-x2*y1;
   if(Math.abs(det)<1e-8)continue;
   const l=Math.max(0,Math.floor(Math.min(x,ax,bx))),r=Math.min(width,Math.ceil(Math.max(x,ax,bx)));
   const top=Math.max(0,Math.floor(Math.min(y,ay,by))),bottom=Math.min(height,Math.ceil(Math.max(y,ay,by)));
   for(let j=top;j<bottom;j++)for(let k=l;k<r;k++){
    const X=k+.5-x,Y=j+.5-y,P=(X*y2-Y*x2)/det,Q=(Y*x1-X*y1)/det;
    if(P< -1e-9||Q< -1e-9||P+Q>1+1e-9)continue;
    // 双线性采样包含右侧和下侧各 1px，独立贴图到边缘时不可读到下一行或数组外。
    const U=Math.max(rx,Math.min(rx+(rot?h:w)-1.00001,u+P*(au-u)+Q*(bu-u)));
    const V=Math.max(ry,Math.min(ry+(rot?w:h)-1.00001,v+P*(av-v)+Q*(bv-v)));
    const ix=Math.floor(U),iy=Math.floor(V),du=U-ix,dv=V-iy,idx=(iy*sw+ix)*4,off=(j*width+k)*4;
    const m=(1-du)*(1-dv),n=du*(1-dv),o=(1-du)*dv,p=du*dv,idx2=idx+sw*4;
    const A=m*src[idx+3]+n*src[idx+7]+o*src[idx2+3]+p*src[idx2+7];
    if(A<.5)continue;
    const keep=1-A/255;
    for(let z=0;z<3;z++)dst[off+z]=Math.min(255,Math.round(m*src[idx+z]+n*src[idx+4+z]+o*src[idx2+z]+p*src[idx2+4+z]+keep*dst[off+z]));
    dst[off+3]=Math.round(A+keep*dst[off+3]);
   }
  }
 }
 for(let i=0;i<dst.length;i+=4)if(dst[i+3]>0&&dst[i+3]<255)for(let z=0;z<3;z++)dst[i+z]=Math.min(255,Math.round(dst[i+z]*255/dst[i+3]));
 return {data:dst,width,height};
}
module.exports={load,world,geometry,point,unit,render,sample,atlas};
