// 每段为 96 帧。主冲击在 56，定格的两帧只推进碎光、脉搏与锋面。
function Omen(P,layer){
 const {f,phase=0,id,S,E,W,pos,R,line,beam,glow,poly,spark}=P;
 const {PI,cos,sin,min,max,pow,hypot,atan2,abs}=Math;
 const b=f-56,tau=PI*2,front=layer>0,t=b>0?b-1:b,sub=b===0?phase:0;
 const clock=f+sub*.36,beat=[1,.69,.9][sub]*W(t,-4,12,4,11);
 const ink='#0b0918',silver='#f1ffff',blue='#71c8ff',cream='#fff3ca',gold='#ffc667';
 const palm=[410,377],body=[325,416];
 const lerp=(x,y,u)=>x+(y-x)*u;
 const at=(p,q,u)=>[lerp(p[0],q[0],u),lerp(p[1],q[1],u)];
 const add=(p,x,y)=>[p[0]+x,p[1]+y];
 const ray=(p,a,r,w=0)=>add(p,r*cos(a)-w*sin(a),r*sin(a)+w*cos(a));
 function cubic(p,q,r,s,u){
  const v=at(q,r,u);
  return at(at(at(p,q,u),v,u),at(v,at(r,s,u),u),u);
 }
 const curve=(p,q,r,s)=>u=>cubic(p,q,r,s,u);
 const sample=(path,a=0,z=1,n=26)=>Array.from({length:n+1},(_,j)=>path(lerp(a,z,j/n)));
 // 按轨迹局部法线收尖。bias>0 将笔腹偏向前缘，适合高速挥锋。
 function silk(path,a,z,w,color,alpha,bias=0,n=29){
  if(alpha<.003||z-a<.0005)return;
  const pts=sample(path,a,z,n),left=[],right=[];
  for(let i=0;i<=n;i++){
   const p=pts[max(0,i-1)],q=pts[min(n,i+1)],dx=q[0]-p[0],dy=q[1]-p[1],u=i/n;
   const k=w*pow(max(0,sin(PI*u)),.79)*(1+bias*(2*u-1))/(hypot(dx,dy)||1);
   left.push(add(pts[i],-dy*k,dx*k));right.push(add(pts[i],dy*k,-dx*k));
  }
  poly(left.concat(right.reverse()),color,alpha,true);
 }
 function gleam(p,ang,r,c,a,ratio=.32){
  if(a<.003||r<.5)return;
  const z=(x,y)=>ray(p,ang,x,y),w=min(3.6,.38+r*.04);
  glow(...p,r*1.05,w*4,c,a*.7,ang);
  poly([z(-r,0),z(0,-w),z(r,0),z(0,w)],c,a,true);
  poly([z(-w,0),z(0,-ratio*r),z(w,0),z(0,ratio*r)],silver,a,true);
  glow(...p,w*4,w*4,silver,a*.73);
 }
 function trail(path,a,z,c,k,w=1){
  if(z-a<.001||k<.003)return;
  silk(path,a,z,w*2.3,c,.25*k,.53);
  silk(path,a,z,w,c,k,.68);
  beam(sample(path,lerp(a,z,.72),z,8),w*.8,silver,k*.68,w*5.5);
 }

 if(id===2){
  // 皮下渗出的小血丝，从心口分流到肩、腕和衣褶。外缘先合拢，再被魔力浸蓝。
  const blood='#d12e45',rose='#ff7372',cold='#77cbff';
  const weave=W(f,2,87,22,19),stain=S((t-1)/11);
  const throb=W(t,-7,11,7,10)*[1,.81,.93][sub],pulse=1+.075*throb-.087*S(t/23);
  const warp=p=>[325+(p[0]-325)*pulse,416+(p[1]-416)*pulse];
  const shape=[
   [[313,386],[285,368],[271,376],[255,398],[249,423],[253,444],[234,467],[218,495],[270,507],[309,492]],
   [[338,381],[362,366],[386,370],[407,372],[392,393],[357,396],[355,423],[378,451],[389,488],[343,496]]
  ];
  const seam=(row,u)=>{
   const h=pos(u)*(row.length-1),idx=min(row.length-2,Math.floor(h));
   const p=row[idx],q=row[idx+1],a=row[max(0,idx-1)],c=row[min(row.length-1,idx+2)];
   return warp(cubic(p,add(p,(q[0]-a[0])/6,(q[1]-a[1])/6),
    add(q,(p[0]-c[0])/6,(p[1]-c[1])/6),q,h-idx));
  };
  if(!front){
   glow(...body,115,140,blood,(.34+.59*throb)*(1-stain)*weave);
   glow(...body,142,169,cold,.68*stain*weave);
   return;
  }
  for(let side=0;side<2;side++){
   const row=shape[side],dir=side*2-1;
   const end=S((f-15-side*3)/37),path=u=>seam(row,u);
   const a=weave*(.9-.42*stain);
   if(end>.01){
    poly([body,...sample(path,0,end,58)],blood,.17*a*(1-stain),true);
    poly([body,...sample(path,0,end,58)],cold,.14*a*stain,true);
    silk(path,0,end,4+throb*2,blood,.35*a*(1-stain));
    beam(sample(path,0,end,54),1.47,blood,a*(1-stain),7);
    if(stain>0)beam(sample(path,0,end,54),1.64,cold,a*stain,8);
    gleam(path(end),-.28,14,S(t/4)>.5?cold:rose,a*(1-S((f-49)/6)));
   }
   for(let j=0;j<6;j++){
    const seed=290+side*53+j*17,head=S((f-3-4*j-side*2)/24);
    const hit=seam(row,(j+.6)/6),origin=warp([327+dir*(j+1),414+3*j]);
    const path=u=>{
     const p=cubic(origin,add(origin,dir*27,(j-2)*9),add(hit,-dir*22,8-j*3),hit,u);
     const tremor=sin(PI*u)*(2.4*sin(seed+u*16)+.79*sin(clock*.68+u*25));
     return add(p,dir*tremor,tremor*.78);
    };
    const rise=S((t+1-j*.82)/6);
    silk(path,0,head,2.21+throb,blood,weave*(1-rise)*.88);
    silk(path,0,head,.78+throb*.66,rose,weave*(1-rise),.32);
    silk(path,0,rise,1.26+throb,cold,weave*(1-.52*stain));
    if(rise>0&&rise<1)gleam(path(rise),-.1,11,blue,weave);
    for(let branch=0;branch<2;branch++){
     const s=.38+.31*branch,p=path(s),q=seam(row,pos((j+.7)/6+(branch?-1:1)*.085));
     const fork=curve(p,add(p,dir*6,(j-2)*2),at(p,q,.65),q);
     silk(fork,0,pos((head-s)/(1-s)),.91,stain>.6?cold:rose,weave*.81);
    }
   }
  }
  glow(...body,34+18*throb,38+22*throb,blood,weave*(1-stain)*(.47+.53*beat));
  gleam(body,-.23,37*throb,'#ff9f92',beat,.42);
  return;
 }

 if(id===3){
  // 试锋。下端先起，尖锋沿白金刃脊切出弧线，跟随的光屑则逆向滑回。
  const edge=curve([353,487],[435,432],[540,318],[575,204]);
  const sheath=curve([389,427],[432,393],[474,354],[520,305]);
  const ready=W(f,2,55,20,12),snap=E((f-41)/15),end=E(max(0,t)/24);
  if(!front){
   glow(434,378,139,79,ink,.52*ready,-.8,false);
   glow(475,359,199,53,gold,.35*beat,-.87);
   return;
  }
  const center=S((f-6)/31);
  trail(sheath,.43*(1-center),.43+.57*center,cream,ready,1.55);
  gleam(sheath(.43+.57*center),-.81,42*ready,gold,ready);
  if(snap<=0)return;
  const start=max(0,.39*snap-.23)+end*.46,opacity=W(t,-15,27,6,22);
  const base=curve([358,490],[478,411],[561,302],[575,204]);
  poly(sample(edge,start,snap).concat(sample(base,snap,start)),gold,.34*opacity,true);
  silk(edge,start,snap,8.9,gold,.41*opacity,.57);
  silk(edge,start,snap,3.55,cream,opacity,.59);
  beam(sample(edge,start,snap),1.26,silver,opacity,12);
  silk(base,start,snap,1.06,cream,opacity,.63);
  for(let i=0;i<3;i++){
   const slash=u=>add(edge(u),-(i+1)*(1-u)*15,-(i+1)*4*sin(u*PI));
   silk(slash,pos(start+.04*i),pos(snap-.08*i),1.56-i*.36,cream,opacity*(.75-.13*i),.74);
  }
  const tip=edge(snap);
  gleam(tip,-.21,36*opacity+76*beat,cream,opacity,.32);
  gleam(tip,-1.2,47*beat,gold,beat,.23);
  for(let i=0;i<13;i++){
   const k=110+i*37,u=pos((t+4+sub*.28-i*.48)/(19+R(k)*15));
   if(u<=0||u>=1)continue;
   const path=q=>add(edge(1-u*.74-q*.064),(-9+R(k+1)*29)*u,35*u*u);
   const a=sin(PI*u);
   silk(path,0,1,1.18,cream,a);
   if(i%3===0)gleam(path(0),.12,10*a,cream,a);
  }
  return;
 }

 if(id===9){
  // 五笔各自转角、收尖，最后一笔才把五个角锁到同一点。
  const pivot=[483,366],a=W(f,3,76,15,18),seal=S((f-34)/22);
  if(!front){
   glow(...pivot,115,112,'#173099',a*(.65+.25*beat));
   glow(818,400,87,122,blue,W(t,8,34,9,16)*.24);
   return;
  }
  const angle=i=>-PI*.56+i*tau/5;
  const tip=i=>ray(pivot,angle(i),[91,75,87,76,82][(i+5)%5]);
  for(let i=0;i<5;i++){
   const start=3+i*6,h=S((f-start)/(26-i*.5));
   if(!h)continue;
   const p=tip(i),q=tip((i+2)%5),elbow=at(p,q,.54);
   const hinge=ray(elbow,angle(i)-.78,(1-seal)*(22+6*i));
   const track=u=>u<.54?at(p,hinge,u/.54):at(hinge,q,(u-.54)/.46);
   const begin=S((t-1)/17);
   if(begin<h){
    silk(track,begin,h,4.1,blue,.39*a,.36);
    beam(sample(track,begin,h),1.41,silver,a,7);
    silk(u=>add(track(u),sin(PI*u)*5,-3*sin(PI*u)),begin,h,.88,blue,.77*a);
    gleam(track(h),angle(i),9+17*(1-h)+beat*12,blue,a);
   }
   const spur=curve(p,at(p,pivot,.29),ray(pivot,angle(i)+.22,32),ray(pivot,angle(i)+.3,15));
   silk(spur,0,seal,1.4,blue,a);
  }
  gleam(pivot,-.09,75*beat,silver,beat);
  if(t<0)return;
  const wave=pos((t+.55*sub)/16),x=489+326*wave;
  const flare=W(t,11,32,5,14),pulse=W(t,-1,23,4,7);
  const rim=u=>[x+cos(tau*u)*(46-34*wave),392+sin(tau*u)*(51+57*wave)];
  for(const s of [0,.5]){
   silk(rim,s,s+.5,3.13,blue,pulse*.54);
   silk(rim,s,s+.5,1.38,silver,pulse);
  }
  for(const j of [-1,1]){
   const corner=[815,401],path=curve(corner,[800,397+j*13],[836,398+64*j],[806,401+122*j]);
   trail(path,0,E((t-12)/6),blue,flare,2.49);
   silk(u=>add(path(u),-12*sin(PI*u),0),0,1,1.08,silver,flare*.71);
  }
  gleam([815,401],-.16,64*flare,blue,flare);
  return;
 }

 if(id===13){
  // 刀脊贴着掌侧。蓝辉越过刻度时，相邻刻痕依次折光。
  const a=W(f,1,86,17,19),h=pow(pos((f-13)/43),2.1),recede=S((t-3)/18);
  const blade=curve([387,402],[445,347],[501,288],[536,225]);
  const point=blade(1),p=blade(h),tint='#5974ff';
  if(!front){
   glow(...p,77,37,tint,.42*a,-.95);
   glow(...point,91,96,blue,beat*.39);
   return;
  }
  const handle=curve([365,395],[401,369],[415,413],[430,387]);
  const awake=W(f,1,42,18,18);
  silk(handle,0,E(f/24),2.26,blue,awake);
  gleam(blade(0),-.74,31*awake,silver,awake);
  if(h>0){
   const tail=max(recede,h-.5);
   silk(blade,recede,h,1.12,blue,a*.61);
   const strip=u=>add(blade(u),5*sin(u*PI),3*sin(u*PI));
   trail(strip,tail,h,tint,a,2.19);
   trail(blade,max(recede,h-.28),h,silver,a,1.53);
   gleam(p,-1.03,25*a+21*beat,silver,a,.31);
  }
  const radius=37+23*E((t+8)/14),shine=W(t,-9,24,9,21);
  if(shine>.002){
   const ring=q=>ray(point,tau*q+clock*.017,radius);
   for(let j=0;j<4;j++){
    silk(ring,j/4+.013,j/4+.21,1.03,blue,shine);
    for(let i=0;i<7;i++){
     const u=j/4+i/28,rot=tau*u+clock*.017;
     const len=i===0?9:i%2===0?5:3;
     const q=ray(point,rot,radius+3);
     line([q,ray(q,rot,len)],i===0?1.52:.83,i===0?silver:blue,shine,true);
     if(i===0)line([q,ray(q,rot+.59,7)],.89,blue,shine,true);
    }
   }
   gleam(point,-.12,64*beat+12*shine,blue,shine,.83);
   gleam(point,.64,19*beat,silver,beat,.6);
  }
  return;
 }

 if(id===18){
  // 灰绿旋流的两面分别绕过掌前，向中心加速卷紧，再将晶尘收回掌心。
  const jade='#8bb598',dust='#d8e3b3',amber='#ff9955';
  const focus=[453,354],coil=E(f/32),trap=S((f-37)/19);
  const gather=W(f,0,62,17,6),twirl=.088*clock+.037*max(0,clock-32)**1.58;
  if(!front){
   glow(...focus,115,107,'#18372b',gather*.91,0,false);
   glow(...focus,83,38,jade,gather*.54+beat*.44,-.23);
   return;
  }
  for(let j=0;j<4;j++){
   const spin=j*1.75+twirl,a=W(f,j*4,60,12,6);
   const path=u=>{
    const phi=spin+u*(2.67+j*.28);
    const dist=(12+coil*(41+j*12)+13*(1-u))*(1-.92*trap)*(1-.31*u);
    return add(focus,cos(phi)*dist+6*sin(phi)*coil,
     (.5-u)*97*(1-trap)+.34*sin(phi)*dist-12*(1-trap)*cos(phi));
   };
   silk(path,0,1,4.83-.55*j,jade,a*.28,.34);
   silk(path,0,.97,1.39,dust,a*.81,.66);
   silk(u=>add(path(u),0,5*sin(PI*u)),.09,.82,.84,jade,a);
   for(let n=0;n<7;n++){
    const u=(R(j*75+n)+clock*.017)%1;
    const q=add(path(u),R(44*n+j)*5,6*sin(j+n*9+clock*.09));
    const d=sin(PI*u)*a;
    line([q,add(q,2,1)],1.62,jade,d,true);
   }
  }
  glow(...focus,34,34,'#8aff9e',beat*.79);
  gleam(focus,-.2,57*beat,dust,beat,.53);
  if(t<0)return;
  for(let j=0;j<19;j++){
   const seed=53*j+1080,angle=R(seed)*tau,hot=j%4===0;
   const u=pos((t+2+.52*sub)/(25+R(seed+1)*12)),returning=S((u-.31)/.69),out=E(u/.45);
   const radius=19+49*R(seed+6);
   const p=ray(at(focus,palm,returning),angle+.53*u,radius*out*(1-returning),20*u*(1-u));
   const a=1-S((u-.63)/.37),k=2.25+R(seed+2)*3.3,axis=angle+2*u;
   poly([ray(p,axis,k),ray(p,axis,-1,k*.39),ray(p,axis,-k),ray(p,axis,1,-k*.28)],
    hot?amber:dust,a,true);
   if(hot) {
    glow(...p,12,9,amber,.47*a);
    line([p,ray(p,angle,-7*(1-u))],1.07,amber,a,true);
   }else if(returning>.05){
    const path=curve(p,at(p,palm,.42),add(palm,4,-4),palm);
    silk(path,0,returning,.7,jade,.44*a);
   }
  }
  const take=W(t,11,36,14,11);
  gleam(palm,-.34,22*take,dust,take);
  return;
 }

 if(id===29){
  // 无底座的球面由两道相反曲率的反射形成。折光由同一根线
  // 在球内外的不同曲率模拟，透明导出不需要读取舞台像素。
  const violet='#b18ae6',rim='#f7d793',a=W(f,1,79,29,18);
  const forming=E(f/36),sink=S((t-4)/21);
  const center=[423+8*forming,356-14*forming+2*sin(clock*.08)];
  const rad=59*forming*(1-.81*sink);
  const surface=(u,r=1)=>ray(center,tau*u,r*rad);
  if(!front){
   glow(...center,145,139,ink,a*.71,0,false);
   glow(...center,123,111,violet,a*(.25+.22*beat));
   return;
  }
  if(a>.003&&rad>.3){
   poly(sample(u=>surface(u),0,1,64),ink,.51*a);
   const ref=clock*.003;
   for(let i=0;i<2;i++){
    const s=i*.5+.27-ref;
    const band=u=>surface(u,.89-.19*sin((u-s)*tau));
    const inner=u=>surface(u,.95-.046*sin((u-s)*tau));
    poly(sample(band,s,s+.5).concat(sample(inner,s+.5,s)),i?rim:violet,.13*a,true);
    silk(band,s,s+.49,1.77,i?rim:violet,.63*a);
    silk(inner,s+.01,s+.27,1.13,silver,.84*a);
    beam(sample(u=>surface(u),s,s+.5*forming,38),1.17,rim,a,5);
   }
   gleam(surface(.81-ref),.23,19,rim,a);
   for(let j=0;j<2;j++){
    const dir=j?1:-1,ang=j?-1.09:-2.49;
    const linePath=u=>{
     const s=(1-u)*4.5;
     const bend=dir*(s<1?sin(PI*s)*.12:.33*(s-1)**1.48);
     return ray(center,ang,s*rad,bend*rad);
    };
    const head=S((f-11-j*4)/(45-j*4)),tail=pos(head-.65+.65*E(t/15));
    const c=j?rim:violet;
    trail(linePath,tail,head,c,a,1.49);
    if(head>0)gleam(linePath(head),ang,14,c,a*(1-sink));
   }
   for(let k=0;k<8;k++){
    const s=k/8+clock*.0018;
    line([surface(s,1.06),surface(s,1.11)],1.12,rim,a,true);
   }
  }
  gleam(center,-.1,84*beat,rim,beat,.76);
  gleam(center,.64,33*beat,silver,beat,.61);
  if(t>=0){
   const path=curve(center,[431,381],[386,397],body);
   const p=S((t-2)/30),drip=1-S((t-20)/16);
   trail(path,pos(p-.54),p,gold,drip,1.69);
   gleam(path(p),-.08,20*drip,cream,drip);
   glow(...body,38,34,rim,.51*W(t,21,38,9,7));
  }
  return;
 }

 if(id===31){
  // 从背面掠到前肩的灵光，只行半周。警戒波在触及前方时沿棱角折回。
  const mint='#8fe6e1',head=S((f-3)/31),a=W(f,1,45,9,13);
  const orbit=u=>[332-99*cos(PI*u),365-43*sin(PI*u)+7*u];
  if(a>.002){
   const stop=front?head:min(.52,head),start=max(front ? .52 : 0,head-.46);
   trail(orbit,start,stop,mint,a,1.8);
   if(front===(head>.52))gleam(orbit(head),-.18,24*a,silver,a,.68);
  }
  if(!front||f<28)return;
  const u=pos((f-28)/28),scan=u*u*(1.59-.59*u),leave=E(t/22);
  const tip=[431+387*scan,372+6*scan],rear=[415+152*scan+216*leave,373+6*scan];
  const pulse=W(f,28,81,11,22);
  const edge=(q,side)=>{
   const mid=[lerp(rear[0],tip[0],.36),375+side*(13+101*scan)*(1-.69*leave)];
   const p=q<.37?at(rear,mid,q/.37):at(mid,tip,(q-.37)/.63);
   return add(p,0,side*2*sin(q*PI));
  };
  for(const side of [-1,1]){
   const path=q=>edge(q,side);
   const echo=q=>add(path(q),-39*sin(q*PI)*scan,-side*13*sin(q*PI));
   const k=pos((t-2)/17);
   silk(path,k,1,1.47,mint,pulse,.32);
   silk(echo,k,1,.82,mint,pulse*.73);
   poly(sample(path,k,1).concat(sample(echo,1,k)),mint,.126*pulse,true);
   if(k<1)beam(sample(path,max(.68,k),1,11),1.16,silver,pulse,6);
   const returning=q=>add(tip,-(11+48*leave)*q,side*(8+32*leave)*q);
   silk(returning,0,1,1.72,silver,beat);
  }
  gleam(tip,-.07,14*pulse+58*beat,mint,pulse,.61);
  gleam(tip,.55,22*beat,silver,beat,.42);
 }
}
