// 屋顶第二股蓄力。沿脚点追踪每缕风的轨迹，按深度分给人物前后两张画布。
// 构建期逐帧画出不断改变曲率的弧线。成品只保留非空区域，运行期不需要 Node。
const zlib=require('node:zlib');
const fps=60,start=6,end=7.8,scale=.7,width=1344,height=630;
const tau=2*Math.PI,clamp=x=>Math.max(0,Math.min(x,1));
function ease(a,b,v){const f=clamp((v-a)/(b-a));return f*f*(3-2*f)}
function anchor(keys,t){
 const i=keys.findIndex(k=>k[0]>t),a=keys[i-1],b=keys[i],k=ease(a[0],b[0],t);
 return a.map((v,j)=>(v+(b[j]-v)*k)*scale)
}

// 线宽沿行进方向连续变化。用像素到线段的距离保留亚像素细线和柔光边。
function stroke(mask,a,b){
 const dx=b.x-a.x,dy=b.y-a.y,d2=dx*dx+dy*dy;
 if(d2<.0001||Math.max(a.alpha,b.alpha)<.005)return;
 const r=Math.max(a.r,b.r),reach=r+Math.min(10,3+r*1.8);
 const left=Math.max(1,Math.floor(Math.min(a.x,b.x)-reach)),right=Math.min(width-2,Math.ceil(Math.max(a.x,b.x)+reach));
 const top=Math.max(1,Math.floor(Math.min(a.y,b.y)-reach)),bottom=Math.min(height-2,Math.ceil(Math.max(a.y,b.y)+reach));
 for(let y=top;y<=bottom;y++)for(let x=left;x<=right;x++){
  const u=clamp(((x-a.x)*dx+(y-a.y)*dy)/d2);
  const rx=x-a.x-u*dx,ry=y-a.y-u*dy,rad=a.r+(b.r-a.r)*u;
  const d=Math.sqrt(rx*rx+ry*ry),outside=Math.max(0,d-rad);
  if(outside>10)continue;
  const coverage=clamp(rad+.65-d)*Math.min(1,2*rad);
  const bloom=Math.min(.32,rad*.16)*Math.exp(-outside*outside/(3+2*rad));
  const alpha=Math.round(255*clamp(coverage+bloom)*(a.alpha+(b.alpha-a.alpha)*u));
  const index=y*width+x;
  if(alpha>mask[index])mask[index]=alpha
 }
}
function trace(masks,lo,hi,point){
 if(hi<=lo)return;
 const count=Math.ceil((hi-lo)*228);
 let a=point(lo);
 for(let j=1;j<=count;j++){
  const b=point(lo+(hi-lo)*j/count);
  if((a.z<0)!==(b.z<0)){
   // 线段穿过角色所在的平面时在交点断开，避免整缕风突然跳到另一侧。
   const f=a.z/(a.z-b.z);
   const mid={x:a.x+(b.x-a.x)*f,y:a.y+(b.y-a.y)*f,z:0,r:a.r+(b.r-a.r)*f,alpha:a.alpha+(b.alpha-a.alpha)*f};
   stroke(masks[a.z<0?0:1],a,mid);stroke(masks[b.z<0?0:1],mid,b)
  }else stroke(masks[a.z<0?0:1],a,b);
  a=b
 }
}
function draw(masks,keys,t){
 const [,cx,foot,h]=anchor(keys,t),s=t-6.045;
 const project=(x,z,up,r,a)=>{
  const k=1/(1-z/6.4);
  return {x:width*.5+cx+h*k*x,y:foot+h*k*(z*.172-up),z,r:r*k*scale,alpha:clamp(a)}
 };
 // 第一圈贴地，往后半圈抬起。第二圈从腿前掠过，左边风压变宽，随后沿切线向右甩开。
 const head=s<.40?s*2.52:s<.86?1.008+(s-.40)*1.61:1.7486+(s-.86)*.96;
 const light=ease(.015,.155,s)*(1-ease(1.395,1.765,s));
 if(light<=0)return;
 const burst=ease(.19,.95,s);
 for(let j=0;j<10;j++){
  const phase=[0,.01,-.014,.031,-.027,.018,-.037,.008,.042,-.002][j];
  const offset=[0,-.057,.063,-.096,.097,-.027,.033,-.133,.143,.01][j];
  const size=[1,.38,.19,.11,.09,.21,.17,.058,.056,.3][j];
  const leading=head-Math.abs(phase)*1.6;
  const tail=Math.max(.008,leading-1.04+.12*j/10);
  trace(masks,tail,leading,p=>{
   const a=(Math.min(1.75,p)+phase)*tau,age=leading-p;
   const fly=Math.max(0,p-1.75),travel=ease(1.11,1.73,p);
   const wind=ease(.70,1.51,s);
   const radius=.105+.245*ease(0,.75,p)+(.67+wind*.32)*travel+age*(.105+.094*burst)+offset*1.25*ease(.21,1.29,p);
   const lift=.042+.071*ease(.21,.72,p)+.036*ease(.97,1.4,p)+.175*ease(1.38,1.85,p)
       +wind*ease(.92,1.31,p)*.245+offset*.23+age*.023;
   const x=radius*Math.cos(a)+fly*(5.4+offset*7);
   const z=radius*Math.sin(a)+fly*(2.5+phase*6);
   const up=lift+fly*(.73+offset*2.2)+.006*Math.sin(p*14+j+s*4);
   const tip=ease(0,.145,age),wake=1-ease(.54,1.04,age);
   const wave=Math.exp(-(((p-(1.28+.34*ease(.56,1.32,s)))/.146)**2));
   const body=(1.4+burst*(2.5+12*wave))*size;
   const weight=(.4+tip*.6)*(.12+.88*wake);
   const r=Math.max(.18,.33*(1-j/16)+body*weight*(.32+.68*ease(.46,1.33,p))*(1+.072*Math.sin(p*48+j*5-s*6)));
   const alpha=light*wake*ease(0,.052,age)*ease(0,.09,p)*Math.min(1,.32+size*2.9)*(.91+.09*ease(-.14,.14,z));
   return project(x,z,up,r,alpha)
  })
 }
 // 窄一些的内圈从身后追上主弧，由右侧绕过手肘，在腰前掠过后重新没入身后。
 if(s>.55){
  const lead=(s-.55)*1.48,energy=ease(.55,.79,s)*(1-ease(1.18,1.54,s));
  for(let j=0;j<3;j++)trace(masks,Math.max(0,lead-.64),lead,p=>{
   const age=lead-p,a=(p+.53)*tau;
   const r=.21+.27*p+.20*age+j*.023;
   const lift=.118+p*.365+.125*ease(.72,1.38,s)+.012*j;
   const a0=energy*ease(0,.12,p)*ease(0,.14,age)*(1-ease(.29,.64,age));
   return project(r*Math.cos(a),r*Math.sin(a),lift,(j?.68:2.6)*a0+.19,a0*(j?.52:.92))
  })
 }
 // 主弧脱离时脚边再起一股纤细回流，前一圈的尾巴自然散开。
 if(s>.68){
  for(let j=0;j<3;j++){
   const p0=(s-.68)*1.61-j*.04;
   trace(masks,Math.max(0,p0-.83),p0,p=>{
    const age=p0-p,a=(p+.38)*tau,r=.091+.29*p+.103*age+j*.023;
    const alpha=ease(0,.17,p)*ease(0,.09,age)*(1-ease(.28,.83,age))*light;
    return project(r*Math.cos(a)+.057,r*Math.sin(a),.044+.062*p+j*.007,(j?.87:2.7)*alpha+.24,alpha*(j?.55:.95))
   })
  }
 }
}

// 把每一帧的非空条带装入同一张图集。四边多取一个邻像素，双线性采样不沾到别帧。
const lane=94;
function collect(pieces,frame,pixels){
 for(let sx=0;sx<width;sx+=lane){
  const endX=Math.min(width,sx+lane);
  let top=height,bottom=0,left=width,right=0;
  function flush(){
   if(top>bottom)return;
   const w=right-left+1,h=bottom-top+1,part=Buffer.alloc((w+2)*(h+2));
   for(let y=-1;y<=h;y++){
    const off=(top+y)*width+left;
    part.set(pixels.subarray(off-1,off+w+1),(y+1)*(w+2))
   }
   pieces.push({frame,x:left,y:top,w,h,part});
   top=height;bottom=0;left=width;right=0
  }
  for(let y=0;y<height;y++){
   if(top<=bottom&&y>bottom+11)flush();
   for(let x=sx,i=y*width+sx;x<endX;x++,i++)if(pixels[i]>2){
    if(top>y)top=y;bottom=y;if(left>x)left=x;if(right<x)right=x
   }
  }
  flush()
 }
}
function png(w,h,alpha){
 const u32=n=>{let b=Buffer.alloc(4);b.writeUInt32BE(n);return b};
 function chunk(name,data){
  const payload=Buffer.concat([Buffer.from(name),data]);
  return Buffer.concat([u32(data.length),payload,u32(zlib.crc32(payload))])
 }
 const row=w*4+1,raw=Buffer.alloc(row*h,255);
 for(let y=0;y<h;y++){
  raw[y*row]=0;
  for(let i=0;i<w;i++)raw[y*row+4*i+4]=alpha[y*w+i]
 }
 const info=Buffer.concat([u32(w),u32(h),Buffer.from([8,6,0,0,0])]);
 return Buffer.concat([Buffer.from('89504e470d0a1a0a','hex'),chunk('IHDR',info),chunk('IDAT',zlib.deflateSync(raw,{level:6})),chunk('IEND',Buffer.alloc(0))])
}
function pack(pieces){
 const w=2048,block=8,lengths=Array(w/block).fill(0);
 pieces.sort((a,b)=>b.h-a.h);
 for(const p of pieces){
  const span=Math.ceil((p.w+2)/block);
  let laneStart=0,top=Infinity;
  for(let i=0;i<=lengths.length-span;i++){
   let y=0;
   for(let j=i;j<i+span&&y<top;j++)y=Math.max(y,lengths[j]);
   if(y<top){laneStart=i;top=y}
  }
  p.u=laneStart*block+1;p.v=top+1;
  lengths.fill(top+p.h+2,laneStart,laneStart+span);p.frame.push(p.x,p.y,p.w,p.h,p.u,p.v)
 }
 const h=Math.max(...lengths);
 if(h>4096)throw Error('环绕图集超出单页，请检查裁剪范围 '+h);
 const alpha=Buffer.alloc(w*h);
 for(const p of pieces)for(let y=-1;y<=p.h;y++){
  const i=(y+1)*(p.w+2);p.part.copy(alpha,(p.v+y)*w+p.u-1,i,i+p.w+2)
 }
 return png(w,h,alpha)
}
module.exports=function spiral(keys){
 const pieces=[],masks=[new Uint8Array(width*height),new Uint8Array(width*height)];
 const tracks=masks.map(()=>({art:'spiral',keys:[start,end].map(t=>[t,0,450,width/scale,height/scale,0,1]),sheet:{fps,width,height,frames:[]}}));
 for(let n=0;n<Math.round((end-start)*fps);n++){
  for(const m of masks)m.fill(0);
  draw(masks,keys,start+n/fps);
  masks.forEach((m,i)=>{const frame=[];tracks[i].sheet.frames.push(frame);collect(pieces,frame,m)})
 }
 return {back:tracks[0],front:tracks[1],png:pack(pieces)}
}

// 手侧出鞘闪光。白芯、尖端与柔光在同一张小图内合成，避免用长刀痕穿过身体。
module.exports.glint=function glint(){
 const w=384,alpha=Buffer.alloc(w*w);
 function ray(d,t){
  const fall=1-t;
  return fall**.63*Math.exp(-d/(.003+.034*fall**9))+
   .41*fall*Math.exp(-d/(.024+.105*fall**6))
 }
 for(let i=0;i<w*w;i++){
  const x=Math.abs((i%w+.5)*2/w-1),y=Math.abs((Math.floor(i/w)+.5)*2/w-1);
  const d=Math.hypot(x,y);
  const core=1.4*Math.exp(-d*d/.009)+.31*Math.exp(-d*d/.098);
  alpha[i]=Math.round(255*clamp(core+ray(x,y)+ray(y,x)))
 }
 return png(w,w,alpha)
}

// 从踝下卷起的阵风。风眼向侧上方移动，风头脱离人物后沿切线飞散，不闭合也不循环。
// 两路风相隔半拍，靠近身体时按深度断开，给正面留出轮廓。
module.exports.gust=function gust(){
 const pieces=[],masks=[new Uint8Array(width*height),new Uint8Array(width*height)];
 const tracks=masks.map(()=>({width:464,height:324,fps,frames:[]}));
 for(let n=0;n<84;n++){
  const t=n/83;
  for(const m of masks)m.fill(0);
  for(let j=0;j<9;j++){
   const side=j>=5?1:0,k=side?j-5:j;
   const delay=side*.16+k*.008,tip=(t-delay)*(side?1.44:1.24);
   if(tip<=0)continue;
   const reach=side?.33:.45;
   trace(masks,Math.max(0,tip-reach),Math.min(1,tip),p=>{
    const age=tip-p,fly=ease(.59,1,p),sway=Math.sin(tau*(p*1.7-t*.32)+side);
    const a=tau*(.02+.48*side+1.02*p+.13*Math.sin(4.6*p)+.16*t+.009*k);
    const r=28+55*ease(.025,.51,p)+14*sway+k*3.3+age*12;
    const z=Math.sin(a),bend=side?1:-1;
    const x=232+r*Math.cos(a)*(1-.52*fly)+bend*(117*fly+20*Math.sin(4*p))+5*Math.sin(p*24+t*5+k);
    const y=268+z*r*.18-202*Math.pow(p,1.24)-27*fly+
     9*Math.cos(p*14+t*3+side*3)+k*3.6+5*Math.sin(28*p+t*11+k*.5)*p;
    const taper=ease(0,.067,age)*(1-ease(reach*.26,reach,age));
    const force=taper*ease(0,.10,p)*(1-ease(.78,1,p))*(1-ease(.79,1,t));
    const size=(side?1.52:2.31)*[1,.42,.21,.15,.11][k]*(1+.38*sway);
    return {x,y,z,r:.26+size*force,alpha:clamp(force*(k?.63:1)*(z<0?.78:1))}
   })
  }
  masks.forEach((m,k)=>{const tile=[];tracks[k].frames.push(tile);collect(pieces,tile,m)})
 }
 return {back:tracks[0],front:tracks[1],png:pack(pieces)}
}

// 一圈有两道错开的风头。尾部向下、向轴心卷，前端逐渐外甩，始终保留开口。
// 循环只改变方位，升高、扩张以及增加新一层风的时机由 charge.cjs 控制。
module.exports.current=function current(){
 const pieces=[],masks=[new Uint8Array(width*height),new Uint8Array(width*height)];
 const tracks=masks.map(()=>({width:392,height:176,loop:true,fps,frames:[]}));
 for(let n=0;n<fps;n++){
  for(const m of masks)m.fill(0);
  const f=n/fps;
  for(let j=0;j<10;j++){
   const [offset,len,delta,band,thickness]=[
    [0,.74,0,0,1],[.007,.62,5,3,.33],[-.028,.71,9,-5,.14],[-.063,.52,-12,7,.12],
    [.46,.46,-21,21,.49],[.452,.51,-14,16,.16],[.497,.36,-25,24,.1],[.055,.3,13,-9,.08],
    [.098,.8,15,-11,.105],[-.032,.47,-28,15,.13]
   ][j];
   trace(masks,0,1,p=>{
    const a=tau*(f+offset-p*len),z=Math.sin(a),c=Math.cos(a);
    const radius=167+delta-55*p+5*Math.sin(2*a+3*p),depth=1+.055*z;
    const x=196+depth*radius*c,y=81+radius*.148*z+(p-.49)*66+band+7*Math.sin(a+p*6);
    const taper=ease(0,.14,p)*(1-ease(.24,1,p)),k=thickness*taper;
    return {x,y,z,r:.2+k*(2.45+.75*z),alpha:clamp((.32+2*thickness)*ease(0,.062,p)*(1-ease(.52,1,p))*(.84+.16*z))}
   })
  }
  masks.forEach((m,k)=>{const tile=[];tracks[k].frames.push(tile);collect(pieces,tile,m)})
 }
 return {back:tracks[0],front:tracks[1],png:pack(pieces)}
}
