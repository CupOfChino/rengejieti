// 生成碎镜的共边多边形、贴图和飞散轨迹。输入坐标与 CinemaBoard 一致，运行时只读普通图层。
const {deflateSync,crc32}=require('node:zlib');
const clamp=n=>Math.min(1,Math.max(0,n)),round=v=>+v.toFixed(4);
function png(size,rgba){
 const u=n=>{const b=Buffer.alloc(4);b.writeUInt32BE(n);return b};
 const chunk=(name,bytes)=>{const d=Buffer.concat([Buffer.from(name),bytes]);return Buffer.concat([u(bytes.length),d,u(crc32(d))])};
 return Buffer.concat([Buffer.from('89504e470d0a1a0a','hex'),
  chunk('IHDR',Buffer.concat([u(size),u(size),Buffer.from([8,6,0,0,0])])),
  chunk('IDAT',deflateSync(rgba)),chunk('IEND',Buffer.alloc(0))])
}
module.exports=function mirror({time,x,y,radius,seed=341,art='mirror'}){
 const rng=()=>((seed=Math.imul(1664525,seed)+1013904223>>>0)/4294967296);
 const sides=15,size=1536,pitch=192,tile=188,stride=size*4+1;
 const buf=Buffer.alloc(stride*size),layers=[];
 const angles=Array.from({length:sides},(_,i)=>Math.PI*2*(i+.35*rng())/sides);
 const rings=[0,.22,.56,1].map((r,n)=>angles.map((a,k)=>{
  const p=a+.17*(rng()-.5),d=radius*r*(.77+.44*rng());
  return [Math.cos(p)*d,Math.sin(p)*d*.93]
 }));
 function surface(poly,id){
  const xs=poly.map(p=>p[0]),ys=poly.map(p=>p[1]);
  const l=Math.min(...xs)-2,t=Math.min(...ys)-2,w=Math.max(...xs)-l+2,h=Math.max(...ys)-t+2;
  const u=2+pitch*(id%8),v=2+pitch*Math.floor(id/8),tint=rng(),slope=rng()-.56;
  for(let j=0;j<tile;j++)for(let i=0;i<tile;i++){
   const a=(i+.5)/tile,b=(j+.5)/tile,px=l+a*w,py=t+b*h;
   let edge=Infinity;
   for(let m=0;m<poly.length;m++){
    const [ax,ay]=poly[m],[bx,by]=poly[(m+1)%poly.length];
    const d=((bx-ax)*(py-ay)-(by-ay)*(px-ax))/Math.hypot(bx-ax,by-ay);
    edge=Math.min(edge,d)
   }
   if(edge<0)continue;
   const spec=a*.48+b*.77+slope+tint*.32;
   const sheen=clamp(1-Math.abs(spec-.8)*8)+.53*clamp(1-Math.abs(spec-.97)*34);
   const rim=clamp(1.3-edge*.72),line=clamp(1-Math.abs(edge-3)*.87)*.48;
   const gloss=clamp(rim+line+.45*sheen+.15*(1-a));
   const at=(v+j)*stride+(u+i)*4+1;
   buf[at]=Math.round(79+75*tint+gloss*(176-75*tint));
   buf[at+1]=Math.round(133+112*gloss+10*tint);
   buf[at+2]=Math.round(170+85*gloss);
   buf[at+3]=Math.round(255*clamp(.09+.13*tint+rim+.35*line+.48*sheen)*clamp(edge*2))
  }
  return {cx:l+w/2,cy:t+h/2,w,h,sheet:{fps:1,width:tile,height:tile,loop:true,frames:[[0,0,tile,tile,u,v]]}}
 }
 // 先按共边拼回镜面，再分别赋予透视翻转、旋转、重力与前后景速度。
 for(let n=0;n<3;n++)for(let i=0;i<sides;i++){
  const j=(i+1)%sides;
  const poly=[rings[n][i],rings[n+1][i],rings[n+1][j]];
  if(n)poly.push(rings[n][j]);
  const id=n*sides+i,{cx,cy,w,h,sheet}=surface(poly,id);
  const a=Math.atan2(cy,cx)+(rng()-.5)*.55,depth=rng()*1.22-.47;
  const speed=radius*(.79+rng()*1.35),spin=(rng()-.5)*510,tilt=(1.3+2*rng())*Math.PI;
  const lag=.015*n+.034*rng(),life=.66+.82*rng(),begin=time-.35+.073*n+.08*rng();
  const keys=[[begin,x+cx,y+cy,w,h,0,0],[begin+.058,x+cx,y+cy,w,h,0,.81],[time-.023,x+cx,y+cy,w,h,0,.98]];
  for(let k=0;k<=39;k++){
   const p=k/39,dt=life*p,blast=dt+.235*(1-Math.exp(-dt*10)),z=1/(1-depth*clamp(dt*.92));
   const dx=(cx+Math.cos(a)*speed*blast)*z,dy=(cy+Math.sin(a)*speed*blast+radius*(.78*dt*dt-.23*dt))*z;
   const tumble=Math.abs(Math.cos(p*tilt)),alpha=clamp((1-p)*2.4)*(.7+.3*(1-tumble));
   keys.push([time+lag+dt,x+dx,y+dy,w*z*(.022+.978*tumble),h*z,spin*dt,alpha])
  }
  layers.push({art,sheet,linear:true,keys:keys.map(k=>k.map(round))})
 }
 // 小棱片脱离大块边缘并反光。
 for(let i=0;i<52;i++){
  const a=rng()*Math.PI*2,len=radius*(.67+rng()*1.4),at=time+.095*rng(),life=.43+rng()*.97;
  const keys=[],r=8+33*rng(),spin=(rng()-.5)*740;
  for(let j=0;j<=22;j++){
   const f=j/22,d=len*(.05+Math.pow(f,.78)),turn=Math.abs(Math.cos(10*f+a));
   keys.push([at+life*f,x+d*Math.cos(a),y+d*Math.sin(a)+f*f*196,r*(.06+turn),r*.47,spin*f,clamp((1-f)*2)*(.32+.68*turn)].map(round))
  }
  layers.push({art,sheet:layers[i%sides].sheet,linear:true,keys})
 }
 return {layers,png:png(size,buf)}
}
