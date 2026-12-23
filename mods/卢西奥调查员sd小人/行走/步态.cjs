'use strict';
// 屏幕坐标相对于原站姿。左为前进方向，关节角在写出时转回 Spine 局部坐标。
const {prepare,limbs,pos}=require('./分件.cjs');
const K=require('./骨架读取.cjs'),u=K.unit,R=Math.PI/180;
const fps=30,cycle=34,distance=203,start=21,stop=24;
const clips={idle:90,walk_start:start,walk:cycle,walk_stop:stop,walk_stop_alt:stop};
const mix=(x,y,s)=>x+(y-x)*s,unit=v=>Math.min(1,Math.max(0,v));
const ease=t=>(t=unit(t),t*t*(3-2*t));
const cos=t=>Math.cos(2*Math.PI*t),sin=t=>Math.sin(2*Math.PI*t),mod=v=>v-Math.floor(v);
const angle=(x,y)=>Math.atan2(-y,x)/R;
const norm=a=>a-360*Math.floor((a+180)/360);
function cubic(t,stops){
 if(t<=stops[0][0])return stops[0][1];
 for(let i=1;i<stops.length;i++){
  const [l,x,m=0]=stops[i-1],[r,y,n=0]=stops[i],d=r-l;
  if(t<=r){const f=(t-l)/d;return mix(x,y,ease(f))+d*f*(1-f)*((1-f)*m-f*n)}
 }
 return stops.at(-1)[1];
}
function spin([x,y],a){return [x*Math.cos(a*R)+y*Math.sin(a*R),-x*Math.sin(a*R)+y*Math.cos(a*R)]}
function off([x,y],[dx,dy]){return [x+dx,y+dy]}
const screen=b=>[113+b.x*u,447-b.y*u];
function step(L,p){
 const x=L.center+(p<.5625?(p-.25)*distance:cubic(p,[[.5625,.3125*distance,distance],[1,-.25*distance,distance]]));
 const roll=cubic(p,[[0,-8],[.078,0],[.42,0],[.56,12,125],[.65,21],[.76,12,-148],[.917,-6,-76],[.965,-10],[1,-8]]);
 const air=cubic(p,[[0,0],[.56,0],[.68,8],[.83,5,-36],[.93,2,-38],[1,0]]);
 return {x,roll,air};
}
function footAt(L,i,t,kind){
 const rest=L.ankle[0];
 if(kind==='idle')return {x:rest,roll:0,air:0};
 if(kind==='walk')return step(L,mod(t+i*.5));
 if(kind==='walk_start'){
  const h=unit((t-.24)/.76),m=step(L,i?.5:0);
  return {x:mix(rest,m.x,i?h**((1-.24)*start*distance/(cycle*(m.x-rest))):ease(h)-.1*sin(h*.5)**2),
   roll:i?m.roll*ease((h-.72)/.28):cubic(h,[[0,0],[.31,12],[.86,-10],[1,-8]]),
   air:i?0:9*sin(h*.5)**2};
 }
 const lead=(kind==='walk_stop')===(i===0),s=step(L,lead?0:.5);
 const h=unit(t/.62);
 return {x:lead?cubic(h,[[0,s.x,distance*stop*.62/cycle],[1,rest]]):mix(s.x,rest,ease(h)),
  roll:lead?s.roll*(1-ease(h/.25)):cubic(h,[[0,s.roll],[.24,21],[.83,-5],[1,0]]),air:lead?0:10*sin(h*.5)**2};
}
function ankle(L,foot){
 const h=L.sole-L.ankle[1],x=foot.roll>0?-L.toe:L.heel;
 const [dx,dy]=spin([x,h],foot.roll);
 return [foot.x+x-dx,L.sole-foot.air-dy];
}
// 固定承重脚的鞋底。经脚跟落地、全掌承重、脚尖离地三个支点阶段反求膝盖。
function plant(L,k,foot,weight){
 const [ax,ay]=ankle(L,foot),[hx,hy]=off(L.hip,[k.com.x*u,-k.com.y*u]);
 const dx=ax-hx,dy=ay-hy,n=L.id,d=Math.hypot(dx,dy);
 const a=L.knee[0]-L.hip[0],b=L.knee[1]-L.hip[1],c=L.ankle[0]-L.knee[0],e=L.ankle[1]-L.knee[1];
 const upper=Math.hypot(a,b),lower=Math.hypot(c,e);
 const along=(d*d+upper*upper-lower*lower)/(2*d);
 const h=upper*upper-along*along;
 const bend=mix((a*dy-b*dx)/(-d),Math.sqrt((h+Math.hypot(h,55))/2),weight);
 const kx=(along*dx-bend*dy)/d,ky=(along*dy+bend*dx)/d;
 const thigh=norm(angle(kx,ky)-angle(a,b)),shin=norm(angle(dx-kx,dy-ky)-angle(c,e));
 const [ux,uy]=spin([kx,ky],-thigh),[vx,vy]=spin([dx-kx,dy-ky],-shin);
 k[n+'_thigh']={r:thigh};
 k[n+'_shin']={r:shin-thigh,x:(ux-a)/u,y:(b-uy)/u};
 k[n+'_shoe']={r:foot.roll-shin,x:(vx-c)/u,y:(e-vy)/u};
}
// 马尾前三节跟随发根，第四节在原骨架中只继承位移。用每节相对站姿的
// 世界角度控制轮廓，避免上游的小幅起伏在长辫末梢累积成大幅甩动。
// 收步只改拢辫的手和长辫。先让手靠近，握住两帧后从接触点带动两端。
const gather={reach:4,touch:10,pull:12,loosen:15,tuck:20,dx:4,dy:-5};
function gatherWeight(frame,j){
 // 第四节先转，带动手掌下的第五节。再从掌心依次传到发梢。
 const lag=Math.max(0,j-3);
 const begin=gather.pull+(j<3?.5:lag*.42);
 const finish=j===3?gather.tuck-1:Math.min(stop,gather.tuck+lag*1.2);
 return 1-ease((frame-begin)/(finish-begin));
}
function ponytail(d,turn,p,env,head,breath,frame){
 // 辫根贴肩，中段从肘后近乎竖直地经过刀鞘背面，末段向腿后轻摆再垂下。
 const sweep=[-8,-11,23,64,84,117,108,52,-20];
 const inward=[0,0,.115,.2,.21,.21,.21,.2,.15];
 let previous=head;
 for(let j=0;j<sweep.length;j++){
  const phase=p-.019*j;
  const q=frame==null?env(.03+.019*j,.035+.021*j):gatherWeight(frame,j);
  const wave=(1.2+.23*j)*sin(phase-.23)+(1.15+.13*j)*sin(2*phase-.39);
  const swing=.35+.75*ease(j/7);
  const angle=q*(sweep[j]+wave*swing)+(.35+.09*j)*breath;
  const name='hair_'+(j+1);
  const joint=turn(name,angle-(j===3?0:previous));
  if(inward[j])joint.x=-d.bones.find(b=>b.name===name).x*inward[j]*q;
  if(j===8){joint.sx=1-.14*q;joint.sy=1-.26*q}
  previous=angle;
 }
}
function pose(d,kind,t){
 const idle=kind==='idle',walk=kind==='walk',start=kind==='walk_start',alt=kind==='walk_stop_alt',end=!walk&&!idle&&!start;
 const p=walk?t:start?(t-1)*.5:end?(alt?.5:0)+t*.5:0;
 const env=(entry,finish)=>idle?0:walk?1:start?ease((t-entry)/(1-entry)):1-ease((t-finish)/(1-finish));
 const arc=walk||idle?0:sin(t*.5)**2,weight=env(.19,.21),hair=env(.25,.35),k={};
 const put=(n,x=0,y=0,r=0)=>k[n]={x:x/u,y:-y/u,r};
 const turn=(n,r)=>k[n]={r};
 const lift=cos(2*(p-.076)),sway=sin(p-.09),breath=idle?1-cos(t):0;
 const dy=(3.5+3.1*lift)*weight+arc*(start?1.9:1.2);
 put('com',-.7*weight*sway,dy);
 // 从腰部带动胸肩。颈部留在原图的领口位置，只给面部很轻的点头。
 const lean=weight*(5.25+.37*cos(2*p-.18))+.62*arc,twist=.55*sway*weight;
 turn('body_1',lean*.44);turn('body_2',lean*.56+twist);
 const head=weight*(1.9+.24*cos(2*p-.24))+.12*breath;
 put('body_3',-.46*breath,0,head);
 turn('body_4',lean+twist);
 put('body_7',-.8*lean,-.32*lean,lean*.52+weight*(.94*sin(p-.13)+.46*sin(2*p-.09)));
 const blade=weight*(1.32*sin(p-.086)+.92*sin(2*p-.19))-.6*arc;
 turn('body_6',blade);
 const frame=end?t*stop:null;
 ponytail(d,turn,p,env,head,breath,frame);
 turn('weapon_acc_1',hair*(4+3.5*sin(p-.15)+3.9*sin(2*p-.26))+(end?-4:2)*arc+1.3*breath);
 for(let i=2;i<=6;i++)turn('weapon_acc_'+i,hair*(1.4*sin(p-.05*i)+1.9*sin(2*p-.12-.055*i))+.13*breath);
 const support=start?ease((t-.19)/.58):end?1-ease((t-.40)/.36):weight;
 for(let i=0;i<2;i++)plant(limbs[i],k,footAt(limbs[i],i,t,kind),support);
 put('toe',-12*support);
 // 出手时近手先扶鞘，远手再搭刀柄。收步时先松握柄，最后收肘。
 const hands=[];
 for(const L of limbs){
  const near=L.id==='near',collect=near&&end,s=idle?0:walk?1:start?unit((t-(near?.02:.155))/.61):
   1-unit((t-(near?.55:.46))/(near?.45:.455));
  const q=ease(s),wave=sin(.5*s)**2;
  const arm=near?'arm1':'arm2',name=L.id;
  const reach=collect?ease((frame-gather.reach)/(gather.touch-gather.reach)):0;
  const release=collect?ease((frame-gather.pull)/(stop-gather.pull)):0;
  const armAngle=near?(q*(10+1.45*weight*sway)+8*wave):q*(-11-1.6*weight*sway)-8*wave;
  turn(arm,mix(armAngle,21*(1-release),reach));
  const b=K.world(d,k).b,a=b[arm];
  const hold=reach*(1-release);
  const elbow=off(screen(a),spin(near?[4+5*hold,65-5*hold]:[-23,60],a.a));
  const target=off(screen(b.body_6),spin(near?[-3,-4]:[-60,-32],blade));
  const from=off(screen(b.com),near?[22,-3]:[-17,-7]);
  let grip=[mix(from[0],target[0],q)+(near?31:-29)*wave,mix(from[1],target[1],q)+(near?18:-27)*wave];
  let tilt=-(near?28:24)-wave*(near?51:-34)+blade*q;
  if(collect){
   // 手掌扣住第五节。越过鞘口后从武器背面带回，快到腰后才松手。
   const [x,y]=screen(b.hair_5),tuck=ease((frame-gather.loosen)/(stop-gather.loosen));
   grip=[mix(target[0],mix(x+gather.dx,from[0],tuck),reach),
         mix(target[1],mix(y+gather.dy,from[1],tuck),reach)-9*4*reach*(1-reach)];
   tilt=mix(-28+blade,mix(-9,-28,release),reach);
  }
  const wrist=off(grip,spin(near?[12-4*hold,-12+hold]:[-14,-10],tilt));
  const dx=wrist[0]-elbow[0],dy=wrist[1]-elbow[1];
  const [ex,ey]=pos(elbow),[gx,gy]=pos(grip),bind=d.bones.find(b=>b.name===name+'_wrist');
  const axis=angle(dx,dy);
  k[name+'_wrist']={x:ex-bind.x,y:ey-bind.y,r:axis,sx:Math.max(.24,Math.hypot(dx,dy)/30)};
  k[name+'_hand']={x:gx,y:gy,r:tilt};
  if(collect?frame<gather.touch-2:s>=(near?.35:.45))hands.push(name+'_glove');
  else if(!near&&s>.12)hands.push('behind');
 }
 k.hands=hands;
 return k;
}
const round=n=>Math.round(n*1e5)/1e5;
function build(){
 const rig=prepare(),d=rig.data;
 for(const [name,len] of Object.entries(clips)){
  const all=Array.from({length:len+1},(_,i)=>pose(d,name,i/len)),bones={},drawOrder=[];
  for(const bone of d.bones){
   const tr={},keys=all.map(o=>o[bone.name]||{});
   if(keys.some(k=>Math.abs(k.r||0)>1e-6))tr.rotate=keys.map((k,i)=>({time:round(i/fps),angle:round(k.r||0)}));
   if(keys.some(k=>Math.abs(k.x||0)+Math.abs(k.y||0)>1e-6))tr.translate=keys.map((k,i)=>({time:round(i/fps),x:round(k.x||0),y:round(k.y||0)}));
   if(keys.some(k=>k.sx!=null||k.sy!=null))tr.scale=keys.map((k,i)=>({time:round(i/fps),x:round(k.sx??1),y:round(k.sy??1)}));
   if(Object.keys(tr).length)bones[bone.name]=tr;
  }
  for(let i=0;i<=len;i++){
   if(i&&String(all[i-1].hands)===String(all[i].hands))continue;
   const offsets=[];
   // 远手从白袖后绕出时仍在躯干后面，越过剑柄后才换到最前层。
   const hands=all[i].hands,back=hands.includes('behind')?['far_glove']:[];
   const front=hands.filter(h=>h.endsWith('_glove'));
   const names=d.slots.map(s=>s.name),order=names.filter(n=>!back.includes(n)&&!front.includes(n));
   order.splice(order.indexOf('body'),0,...back);order.push(...front);
   for(const [j,n] of names.entries())if(back.includes(n)||front.includes(n))offsets.push({slot:n,offset:order.indexOf(n)-j});
   drawOrder.push({time:round(i/fps),offsets});
  }
  d.animations[name]={bones,drawOrder};
 }
 // 让编辑器在设置模式也显示背手站姿。手臂关节以该站姿为原点。
 for(const b of d.bones.filter(b=>/_(hand|wrist)$/.test(b.name))){
  const rest=d.animations.idle.bones[b.name],{x,y}=rest.translate[0],r=rest.rotate[0].angle;
  b.x+=x;b.y+=y;b.rotation=r;
  for(const a of Object.values(d.animations)){
   const tr=a.bones[b.name];
   for(const k of tr.rotate)k.angle=round(k.angle-r);
   for(const k of tr.translate){k.x=round(k.x-x);k.y=round(k.y-y)}
  }
 }
 return rig;
}
module.exports={build,fps,cycle,distance,start,stop,clips,footAt,ankle,plant,gather};
