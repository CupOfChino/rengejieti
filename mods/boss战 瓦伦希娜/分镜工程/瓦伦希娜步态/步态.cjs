// 坐标以 475 像素高的小人标注，输出回原骨架比例。面朝左，正 X 向后，显示用的 Y 向下。
'use strict';
const {world,point,unit}=require('./骨架读取.cjs');
const fps=30,cycle=34,distance=202,start=16,stop=19;
const tau=2*Math.PI,rad=tau/360,cos=t=>Math.cos(t*tau),sin=t=>Math.sin(t*tau);
const mix=(a,b,x)=>a+(b-a)*x,clamp=x=>Math.max(0,Math.min(1,x));
const ease=x=>(x=clamp(x),x*x*(3-2*x));
const phase=x=>x-Math.floor(x);
const deg=(x,y)=>Math.atan2(-y,x)/rad;
const delta=a=>a-360*Math.floor((a+180)/360);
const screen=(b,x=0,y=0)=>{const q=point(b,x,y);return[q[0]*unit,-q[1]*unit]};
function boot(rig){
 // 原图近脚是正面鞋，鞋面与裤腿共用贴图。只细分鞋面外沿，脚尖转向时保留裤口宽度。
 const a=rig.skins[0].attachments.leg_l.leg_l;
 const toe=rig.bones.length;rig.bones.push({name:'toe',parent:'leg_l_3'});
 const uv=[],v=[],rows=[],ids=[];
 for(let i=0;i<a.vertices.length;){const j=i;i+=a.vertices[i]*4+1;rows.push(a.vertices.slice(j,i))}
 function insert(f,w){
  const l=rows[4],r=rows[5],u=mix(a.uvs[8],a.uvs[10],f),y=mix(a.uvs[9],a.uvs[11],f);
  uv.push(u,y);
  const x=mix(l[2],r[2],f),z=mix(l[3],r[3],f);
  if(w===1)v.push(1,toe,x,z,1);
  else v.push(2,l[1],x,z,1-w,toe,x,z,w);
 }
 for(let i=0;i<rows.length;i++){
  ids.push(uv.length/2);
  if(i===4){insert(0,1);insert(.43,1);insert(.65,.12);continue}
  uv.push(a.uvs[i*2],a.uvs[i*2+1]);v.push(...rows[i]);
 }
 const tr=[];
 for(let i=0;i<a.triangles.length;i+=3){
  const tri=a.triangles.slice(i,i+3);
  if(tri.includes(4)&&tri.includes(5))tr.push(4,5,2,5,6,2,6,7,2);
  else tr.push(...tri.map(k=>ids[k]));
 }
 const edges=[];
 for(let i=0;i<a.edges.length;i+=2){
  const l=a.edges[i]/2,r=a.edges[i+1]/2;
  if(Math.min(l,r)===4&&Math.max(l,r)===5)edges.push(8,10,10,12,12,14);
  else edges.push(2*ids[l],2*ids[r]);
 }
 Object.assign(a,{uvs:uv,triangles:tr,vertices:v,hull:a.hull+2,edges});
}
function poly(t,knots){
 let i=0;
 while(i+2<knots.length&&knots[i+1][0]<t)i++;
 const [x,a,m]=knots[i],[y,b,n]=knots[i+1],u=clamp((t-x)/(y-x));
 return mix(a,b,ease(u))+(y-x)*u*(1-u)*((1-u)*m-u*n);
}
function prepare(src){
 const rig=JSON.parse(JSON.stringify(src));
 // 原来的两个约束使剑柄追着手走。前臂改为真正的肘关节，剑留在腰带上。
 delete rig.transform;delete rig.skeleton.hash;delete rig.skeleton.audio;
 rig.skeleton.images='./images/';rig.skeleton.fps=fps;
 const arm=rig.bones.find(b=>b.name==='arm_l1');
 Object.assign(arm,{parent:'arm_l2',x:224.09,y:0});
 const slots=rig.slots,idx=slots.findIndex(s=>s.name==='arm_l');
 // 手套应覆盖腰带和剑鞘，迈出的近腿应覆盖远侧衣襟。
 const front=slots.splice(idx,1)[0];slots.splice(slots.findIndex(s=>s.name==='head'),0,front);
 const coat=slots.splice(slots.findIndex(s=>s.name==='clothes_r'),1)[0];
 slots.splice(slots.findIndex(s=>s.name==='leg_l'),0,coat);
 boot(rig);
 rig.animations={};
 return rig;
}
// 每只脚各有自己的落地高度和支点。脚掌承重中水平速度恒定；后跟离地绕脚尖，接地绕脚跟。
const legs=[
 {thigh:'leg_l_1',shin:'leg_l_2',foot:'leg_l_3',rest:29,baseline:5.6,center:-9,toe:32,heel:21,upper:112.47,lower:92.17},
 {thigh:'leg_r_1',shin:'leg_r_3',foot:'leg_r_2',rest:-34,baseline:-.6,center:-36,toe:26,heel:26,upper:114.59,lower:79.51}
];
function step(q,L){
 let x=q<=.56?distance*(q-.25):poly(q,[[.56,.31*distance,distance],[1,-.25*distance,distance]]);
 const turn=poly(q,[[0,-9,0],[.08,0,0],[.392,0,0],[.56,22,182],[.64,31,0],[.745,21,-176],[.91,-7,-76],[.967,-11,0],[1,-9,0]]);
 const air=poly(q,[[0,0,0],[.56,0,0],[.685,13,0],[.83,6,-53],[.947,3,-44],[1,0,0]]);
 return {x:L.center+x,turn,air};
}
function sole(L,f){
 const a=rad*f.turn,arm=a>0?L.toe:-L.heel;
 return [f.x+arm*(Math.cos(a)-1),L.baseline-arm*Math.sin(a)-f.air];
}
function footAt(L,i,t,kind){
 if(kind==='walk')return step(phase(t+.5*i),L);
 if(kind==='idle')return {x:L.rest,turn:0,air:0};
 if(kind==='walk_start'){
  const u=clamp((t-.16)/.84),v=ease(u),swing=i===1,end=step(swing?0:.5,L);
  return {x:swing?mix(L.rest,end.x,v)-5*Math.sin(Math.PI*u)**2:mix(L.rest,end.x,u**6.35),
   turn:swing?poly(u,[[0,0,0],[.31,8.4,0],[.88,-11,0],[1,-9,0]]):end.turn*ease((u-.7)/.30),
   air:swing?9*Math.sin(Math.PI*u)**2:0};
 }
 const ahead=(kind==='walk_stop')===(i===0);
 const u=clamp(t/.87),s=step(ahead?0:.5,L);
 return {x:ahead?poly(t,[[0,s.x,distance*stop/cycle],[1,L.rest,0]]):mix(s.x,L.rest,ease(u)),turn:ahead?s.turn*(1-ease(u/.25)):
  poly(u,[[0,s.turn,0],[.23,23,0],[.83,-5,0],[1,0,0]]),air:ahead?0:11*Math.sin(Math.PI*u)**2};
}
function plant(data,keys,L,f){
 const {b}=world(data,keys),p=b.com,base=data.bones.find(b=>b.name===L.foot);
 const [cx,cy]=sole(L,f),a=f.turn*rad,dx=base.x*unit-30.12057-L.rest,dy=-L.baseline;
 const tx=cx+dx*Math.cos(a)+dy*Math.sin(a),ty=cy-dx*Math.sin(a)+dy*Math.cos(a);
 keys[L.foot]={x:tx/unit-p.x-base.x,y:-ty/unit-p.y-base.y,r:f.turn};
 const bones=world(data,keys).b;
 const [hx,hy]=screen(bones[L.thigh]),[ax,ay]=screen(bones[L.shin]),vx=ax-hx,vy=ay-hy;
 const dist=Math.hypot(vx,vy),along=(dist*dist+L.upper**2-L.lower**2)/(2*dist);
 const h2=L.upper**2-along**2, bend=Math.sqrt(.5*(h2+Math.hypot(h2,96)));
 const kx=hx+(along*vx-bend*vy)/dist,ky=hy+(along*vy+bend*vx)/dist;
 keys[L.thigh]={r:delta(deg(kx-hx,ky-hy)-bones[L.thigh].a)};
 keys[L.shin]={r:delta(deg(kx-ax,ky-ay)-bones[L.shin].a)};
}
function pose(data,kind,t){
 if(kind==='idle')return {};
 const entry=kind==='walk_start',walking=kind==='walk',ending=!entry&&!walking;
 const q=walking?t:entry?.5+(t-1)*.39:(kind==='walk_stop'?0:.5)+.37*t;
 const startBlend=entry?ease(t/.94):1,brake=ending?1-ease(t/.91):1;
 const stepMix=startBlend*brake;
 const hand=entry?ease((t-.015)/.69):ending?1-ease((t-.29)/.71):1;
 const follow=entry?ease((t-.13)/.87):ending?1-ease((t-.37)/.63):1;
 const wave=cos(q-.032),lift=cos(2*(q-.115)),arc=Math.sin(Math.PI*t)**2;
 const k={};
 function shift(key,x,y,r=0){k[key]={x:x/unit,y:-y/unit,r}}
 function turn(key,r){k[key]={r}}
 const rise=stepMix*(2.75+3.25*lift)+(entry?3.6:ending?2.2:0)*arc;
 // 胸口随落脚轻转时，腰部同相补偿颈根的水平位移。头肩只留一整轮左右换重心的缓摆。
 const chest=sin(2*q-.12);
 shift('com',stepMix*(1.7*sin(q-.04)+.44*chest)+(entry?-1.7:ending?-1:0)*arc,rise);
 turn('body_1',1.18*sin(q-.015)*stepMix);
 turn('body_2',(.58-.98*sin(q-.05)+.48*chest)*stepMix);
 // head 的平移仍沿斜着的胸骨坐标轴。把竖直缓冲投回局部坐标，避免每步伸缩脖子。
 const torso=world(data,k).b.body_2;
 const bob=stepMix*(-.49*lift+.32*sin(2*(q-.115)));
 shift('head',-bob*torso.yx,bob*torso.yy);
 turn('body_acc',.7*wave*stepMix);
 turn('arm_r',stepMix*(-1.4+1.6*cos(q-.09)));
 turn('arm_l2',hand*(-40.7+20.4*wave));
 turn('arm_l1',hand*(13.5+23*cos(q-.061)));
 turn('arm_l3',hand*(.8+18.3*cos(q-.092)));
 shift('toe',-15*stepMix,0);
 for(let j=0;j<2;j++){
  const L=legs[j];plant(data,k,L,footAt(L,j,t,kind));
  const blend=entry?ease(t/.30):ending?1-ease((t-.69)/.31):1;
  k[L.thigh].r*=blend;k[L.shin].r*=blend;
 }
 // 左右衣片和里衬分别跟随前膝、后跨。沿骨链传递延迟，不让扣眼脱离衣襟。
 const hem=(entry?ease((t-.085)/.91):ending?1-ease((t-.24)/.76):1);
 // 首步从双脚落地开始，远膝先顶开前襟，金边下端跟随得稍慢。接入循环前消去偏移。
 const press=entry?ease((t-.12)/.39)*(1-ease((t-.51)/.49)):0;
 const trail=entry?ease((t-.16)/.39)*(1-ease((t-.55)/.45)):0;
 const pass=walking?ease((t-.13)/.13)*(1-ease((t-.445)/.055)):0;
 turn('body_8',-1.9*hem-1.3*stepMix*sin(q)-7.1*press-1.5*pass);
 turn('body_9',hem*(-4.7+6.9*cos(q-.025))-6.1*press-1.1*pass);
 turn('body_10',hem*(2.15+3.1*cos(q-.083)+1.5*sin(2*q))+9.1*trail+2.1*pass);
 turn('body_11',hem*(2.5+1.65*cos(q-.16)+1.1*sin(2*q-.13))+4.1*trail+.5*pass);
 turn('body_7',hem*(1.8-2.6*cos(q-.01)));
 for(const i of [12,15]){
  const f=i===12?1:.81;
  turn('body_'+i,hem*f*(3.2-6.1*cos(q-.037)));
  turn('body_'+(i+1),hem*f*(2.85-2.1*cos(q-.103)+1.25*sin(2*q-.12)));
  turn('body_'+(i+2),hem*f*(2.5-1.55*cos(q-.17)+1.75*sin(2*q-.23)));
 }
 // 后发的五个控制点分开拖动，耳侧的短发保留原始轮廓。
 const drift=follow*(12+6.5*sin(q-.20)+2.7*sin(2*q-.13));
 const lag=(entry?-2:ending?7:0)*arc;
 for(const [idx,w,delay] of [[3,.14,0],[4,.42,.04],[5,1,.10],[6,.72,.12],[7,.64,.15]]){
  const side=drift*w+follow*w*5.2*sin(q-delay)-lag*w,up=follow*w*(2+3.35*sin(2*q-delay))+lag*w*.44;
  shift('head'+idx,-up,-side,follow*w*(3.1+1.8*sin(q-delay)));
 }
 // 两把武器绕腰带缓摆，保持硬直。补偿刀鞘原点与挂点的偏心。
 for(const [name,delay,f,px,py] of [['weapon1',.085,1,58,-34],['weapon2',.12,.77,69,-22]]){
  const a=f*(stepMix*(1.54*sin(q-delay)+1.03*cos(2*q-delay))+(ending?1.2:entry?-.7:0)*arc);
  shift(name,-py*(1-Math.cos(rad*a))-px*Math.sin(rad*a),px*(1-Math.cos(rad*a))-py*Math.sin(rad*a),a);
 }
 return k;
}
const round=n=>Math.round(n*1e5)/1e5;
function build(src){
 const d=prepare(src);
 for(const [name,frames] of Object.entries({idle:fps,walk_start:start,walk:cycle,walk_stop:stop,walk_stop_alt:stop})){
  const frameset=Array.from({length:frames+1},(_,i)=>pose(d,name,i/frames));
  const bones={};
  for(const b of d.bones){
   const x=frameset.map(p=>p[b.name]||{});
   const tracks={};const r=x.some(e=>Math.abs(e.r||0)>1e-6);
   if(r||name==='idle'&&b.name==='root')tracks.rotate=x.map((e,i)=>({time:round(i/fps),value:round(e.r||0)}));
   if(x.some(e=>Math.abs(e.x||0)+Math.abs(e.y||0)>1e-6))tracks.translate=x.map((e,i)=>({time:round(i/fps),x:round(e.x||0),y:round(e.y||0)}));
   if(Object.keys(tracks).length)bones[b.name]=tracks;
  }
  d.animations[name]={bones};
 }
 return d;
}
module.exports={build,pose,prepare,legs,step,sole,footAt,plant,cycle,start,stop,fps,distance};
