// 真理之拳。以拳向和法向两个局部坐标做空气折射，七帧落拳。
function Pressure(P,layer){
 const {f,b,phase,S,E,W,R,pos,poly,brush,glow,refract,shade,line,beam}=P;
 const {sin,cos,max,min,pow,abs,PI,SQRT1_2:H}=Math;
 const night='#020409',fluid='#789fb4',ice='#c0eff6',white='#f6ffff';
 const back=layer<0,impact=b===0;
 const fall=pos((f-154)/7),drive=fall*fall*(.58+.42*fall);
 const windup=S((f-138)/16);
 const d=275+11*sin((f-54)*.052)+64*windup;
 const range=d*(1-drive)-34*E(b/6);
 const cx=880-H*range,cy=431-H*range;
 const width=.53+.50*E((f-34)/85)+.17*drive;
 const uv=(u,v)=>[cx+width*H*(u-v),cy+width*H*(u+v)];
 const pts=(n,fn)=>Array.from({length:n+1},(_,i)=>fn(i/n));
 function ribbon(p,w,col,a,add=true,skew=0){
  if(a<.003||p.length<3)return;
  const left=[],right=[];
  for(let j=0;j<p.length;j++){
   const q=p[max(0,j-1)],z=p[min(p.length-1,j+1)],dx=z[0]-q[0],dy=z[1]-q[1],t=j/(p.length-1);
   const r=.5*w*pow(max(0,sin(PI*t)),.65)*(1+skew*(2*t-1))/max(.01,Math.hypot(dx,dy));
   left.push([p[j][0]-dy*r,p[j][1]+dx*r]);right.push([p[j][0]+dy*r,p[j][1]-dx*r]);
  }
  poly(left.concat(right.reverse()),col,a,add);
 }
 function arc(front,depth,dx,dy,w,a){
  const face=front.concat(depth.slice().reverse());
  refract(face,dx,dy,a*.96);poly(face,fluid,a*.17,true);
  ribbon(depth,8,night,a*.82,false);
  ribbon(front,w*5.8,fluid,a*.19,true,-.38);
  ribbon(front,w*1.95,ice,a*.48,true,-.33);
  ribbon(front,w,white,a,true,-.56);
  beam(front.slice(3,Math.ceil(front.length*.62)),1.2,ice,a*.83,7);
 }
 // 结印的两笔在掌前交错，光痕只在原处消失。远处的透镜独立起涡。
 const seal=W(f,4,70,21,26),knot=S((f-24)/23),x=413,y=379;
 const focus=W(f,14,157,59,11);
 if(back){
  if(impact){
   shade(1,['#000001','#010304','#031820','#01090e'][phase]);
   return;
  }
  shade(.13*seal+.42*focus+.32*W(f,143,191,17,23));
  glow(x,y,87,103,'#8fbecc',.36*seal,-.48);
  glow(cx,cy,298,241,night,.79*focus,0,false);
  glow(884,543,227,42,night,.9*W(f,103,198,35,32),0,false);
  const press=W(f,108,164,39,6);
  for(let j=0;j<2;j++){
   const a=j===0?-1:1;
   const p=pts(23,t=>[879+a*(4+t*(154+70*j)),544+(.8+j*8)*t+8*sin(PI*t)+6*windup]);
   ribbon(p,7.5,night,press,false);ribbon(p,1.5,ice,.48*press);
  }
  return;
 }
 if(seal>.001){
  const tilt=.14+.49*knot;
  for(let j of [-1,1]){
   const r=(1-knot*.72)*j;
   const loc=(u,v)=>[x+u*cos(tilt)-v*sin(tilt)+r*9,y+u*sin(tilt)+v*cos(tilt)+r*7];
   const path=[loc(j*(-48-13*knot),-5*j),loc(j*8,-j*9),loc(29*j,j*12),loc(j*7,10*j)];
   const s=seal*(.8+.2*j);
   ribbon(path,6,fluid,s);beam(path,1.48,ice,s,10);
   ribbon(pts(8,t=>loc(11*j*(1-t),j*(61*t-9))),1.88,white,s);
  }
  const a=W(f,24,58,9,21);
  glow(x,y,11+14*a,12+45*a,ice,seal*.76,.49);
  ribbon([[x-43,y+27],[x,y],[x+39,y-24]],2.8,white,a);
 }
 // 反相瞬间。拳向压扁，冲击线沿两肩与受力方向分裂，四拍的墨白比例不同。
 if(impact){
  const a=[1,1,.84,.62][phase],k=[.85,1.21,1.08,.76][phase],z=[.93,1.04,.98,.74][phase];
  const tone=phase===2?'#dbfdff':white,dark=phase===2?'#021115':'#000003';
  const rip=[[-384,-73],[-183,-56],[-144,-84],[-132,-69],[-77,-94],[-35,-66],[-12,-79],[10,-28],[34,-47],[18,-23],[53,6],[12,13],[-12,39],[-48,73],[-87,49],[-260,26],[-127,9]];
  poly(rip.map(([u,v])=>uv(u*z+phase*3,v*z)),tone,a);
  for(let j=0;j<16;j++){
   const v=R(j*12+342)*201-103,u=60+321*R(22+j);
   const r=pts(6,t=>uv(-u*z*(1-t)+34*t,v*(1-.76*t)+15*sin(PI*t)*Math.sign(v)));
   brush(r,(j%3?6:19)*(.4+.96*R(36*j+9)),j%4?tone:dark,a,36+j,1);
  }
  for(let j=0;j<12;j++){
   const u=85+157*R(44+j),v=(j%2?1:-1)*(29+190*R(6*j));
   const p=pts(9,t=>uv((-14+u*t)*k,v*t*k*(1.18-.24*t)));
   brush(p,j%3?3:13,tone,a,37+j,.96);
   if(phase===1||phase===2)ribbon(pts(11,t=>uv((u+43)*t*k,(v+11)*t*k)),1.7,ice,.85);
  }
  const boundary=pts(37,t=>uv(38-105*(2*t-1)**2,138*(2*t-1)*k));
  ribbon(boundary.slice(3,31),8,night,.85,false,-.5);ribbon(boundary.slice(10,29),4,white,a);
  for(let j=0;j<13;j++){
   const yj=121*(R(470+j)-.52),tail=R(j+34)*258+85;
   brush(pts(7,t=>uv(-tail*(1-t),yj*(1-.2*t)+8*sin(t*PI))),2+21*R(481+j),dark,.93,114+j,.92);
  }
  glow(880,432,132*z,52*z,tone,.87*a,.79);
  return;
 }
 const pull=W(f,17,147,32,44);
 if(pull>.002){
  for(let j=0;j<9;j++){
   const t=((f-17)/67+R(311+j))%1,angle=R(47+j)*PI*2+.67*t;
   const posAt=(s,dep)=>{
    const u=min(1,t+.14*s),a=angle+.94*s+.5*u;
    const r=36+182*(1-u)**2+(dep+64*abs(s))*sin((1-s)*PI);
    return uv(r*cos(a),r*.86*sin(a));
   };
   const p=pts(19,s=>posAt(s,0));
   const opacity=sin(PI*t)*pull;
   if(j%3===0)arc(p,pts(19,s=>posAt(s,19)),14*cos(angle),15*sin(angle),2.49,opacity*.82);
   else ribbon(p,j===4?2.4:1.04,ice,opacity*.81);
  }
  const gap=E((f-24)/79),q=uv(-7,0);
  glow(...q,113-56*gap,117-64*gap,'#9bd6e2',.28*pull,-.8);
  glow(...q,52,54,night,.79*pull,0,false);
 }

 // 背光面透出窗棂。四个拳峰按掌骨长短先后顶进迎风面，腕端没有封口。
 const shape=W(f,42,168,74,7);
 if(shape>.003){
  const tighten=S((f-64)/60),load=E((f-114)/39);
  const gain=shape*(1-.77*E(b/6)),open=(1-tighten)*46;
  const pt=(u,v)=>uv(u,v*(1+.17*(1-tighten)));
  const plane=(arr,ink,a,add=false)=>poly(arr.map(([u,v])=>pt(u,v)),ink,a*gain,add);
  const bevel=(arr,w,tone,a)=>ribbon(arr.map(([u,v])=>pt(u,v)),w,tone,gain*a);
  const cut=(u,v,z,y,w,c,a)=>bevel([[u,v],[(u+z)*.5,(v+y)*.5],[z,y]],w,c,a);
  const bodyHull=[[-316,-42],[-150,-60],[-78,-94],[-23,-91],[3,-70],[14,-32],[8,26],[-28,73],[-96,82],[-188,54],[-301,40]];
  refract(bodyHull.map(p=>pt(...p)),-19*load,-12*load,.97*gain);
  plane(bodyHull,'#01121f',.61);
  plane([[-311,-43],[-149,-61],[-77,-94],[-50,-77],[-142,-38]],'#82b5c8',.24,true);
  plane([[-297,33],[-146,-1],[-64,20],[-34,68],[-115,71],[-189,46]],'#03080f',.69);
  plane([[-192,41],[-133,31],[-81,69],[-110,78]],'#78aabc',.24,true);
  for(const [j,[v0,v1,lead,reach]] of [[-89,-45,0,128],[-46,-1,17,156],[-3,37,11,126],[36,69,-10,89]].entries()){
   const h=v1-v0,u=lead-(.49+.28*j)*open,hold=gain*(.4+.6*tighten);
   const route=[[u-41,v0],[u-12,v0+3],[u,v0+14],[u,v1-10],[u-10,v1],[u-44,v1-6],[u-56,v1-21]];
   const facet=route.map(([x,y])=>pt(x,y));
   refract(facet,6+5*j,12-5*j,.91*hold);
   plane([[u-reach,v0+9],[u-60,v0-3],[u-12,v0+3],[u-31,v0+15],[u-reach,v0+19]],'#72a9bb',.21+.22*load,true);
   plane([[u-reach,v0+20],[u-31,v0+15],[u-9,v1],[u-62,v1-6]],'#0c1d2c',.57);
   plane(route,'#52869c',.24,true);
   plane([route[0],route[1],route[2],[u-9,v0+19],[u-31,v0+15]],'#d6f6ff',(.35+.18*(j%2))*tighten,true);
   plane([route[3],route[4],route[5],[u-32,v0+15],[u-9,v0+19]],'#020c17',.84);
   plane([route[2],route[3],route[4],[u-9,v0+19]],'#9ed8e3',.43+drive*.12,true);
   const edge=route.slice(0,5).map(p=>pt(...p));
   ribbon(edge,14,fluid,.28*hold);ribbon(edge,4.7-j*.65,white,.98*hold);
   cut(u-42,v0-1,u-97,v0+5,2.5,ice,.82);
   cut(u-58,v1-7,u-12,v1,1.8,ice,.66);
   cut(u-26,v0+16,u-8,v0+19,1.61,white,.82);
   if(j<3)glow(...pt(u-3,v0+11),24,17,ice,.38*hold,.78);
  }
  // 横扣的拇指，内收的拳眼。两级折面保留一段透过掌根的暗窗。
  const thumb=[[-137,46],[-97,25],[-53,21],[-37,30],[-46,48],[-75,65],[-109,72]];
  plane(thumb,'#061623',.91);
  plane([thumb[0],thumb[1],thumb[2],thumb[3],[-85,43]],fluid,.52,true);
  plane([thumb[5],thumb[6],[-85,43],thumb[3],thumb[4]],'#7eb2c9',.21,true);
  bevel(thumb.slice(0,5),2.4,white,.78);bevel(thumb.slice(3),3.7,ice,.79);
  // 高压外壳沿折面折射，亮边分段收窄，杜绝连续的圆弧伞沿。
  const front=[[-103,-112],[-17,-108],[18,-83],[21,-52],[38,-31],[36,4],[26,41],[-6,83],[-65,99],[-156,81]];
  const rim=front.map(p=>pt(...p)),depth=front.map(([u,v],j)=>pt(u-(j===0||j===9?0:13+5*load),v));
  refract(rim.concat(depth.slice().reverse()),17,14,.82*gain);
  for(let j=0;j<front.length-1;j++){
   const power=[.24,.58,.82,.39,1,.67,.82,.37,.17][j];
   poly([rim[j],rim[j+1],depth[j+1],depth[j]],ice,power*.42*gain,true);
   line([rim[j],rim[j+1]],1.2+power*2.32,white,power*gain,true);
   if(j===1||j===4||j===6)beam([rim[j],rim[j+1]],1.46,white,gain,9);
  }
  glow(...pt(33,-17),17,74,ice,.56*gain,-.78);
  // 直线族取同一法向坐标，起止点仅沿受力轴滑移。以两片窄三角锥面束住速度线。
  const span=318+drive*230;
  for(const sign of [-1,1]){
   const v=sign*(91+14*windup);
   plane([[-span,sign*57],[-48,v],[-148,v-6*sign]],fluid,.37,true);
   cut(-span,sign*57,-43,v,3.28,ice,.78);
   cut(-span,v,-26,v,2.57,white,.83);
  }
  for(let j=0;j<42;j++){
   const k=j*97+61,t=(R(k)+f*.015+drive*.51)%1;
   const v=(j%2?1:-1)*(28+93*R(k+3)),u=-42-(1-t)*span;
   const l=64+R(k+7)*164+drive*246;
   const power=sin(PI*t)*(.29+.41*load+.30*drive);
   cut(u-l,v,u,v,j%6===1?3.4:.65+R(k+5)*1.16,j%3===1?ice:white,power);
   if(j%9===1)cut(u-l*.73,v,u,v,9,fluid,.24*power);
  }
 }
 if(b<4)return;
 // 三个破风面向后接力。曲率、缺口和撕开的方向各不相同。
 for(let j=0;j<3;j++){
  const age=b-4-4*j;if(age<0||age>32)continue;
  const t=age/32,travel=E(.81*t),sweep=E(t*1.75),a=W(age,-1,32,3,19)*(1-.11*j);
  const x=863+travel*(528-101*j),y=432+[1,-19,23][j]*sweep;
  const height=(.27+.73*sweep)*(1-.55*S((t-.49)*2));
  const sweepPoint=(v,dep=0)=>{
   const bend=(1-v*v)*(68+19*j)-(v+.21)**2*(43+8*j);
   const nx=x+bend*height-42*v*height+dep;
   const ny=y+height*(v*(173-13*j)+12*v*v+17*v*v*v)+.16*dep*v;
   return [nx,ny];
  };
  const gusts=[
   [[-1.13,-.44,4],[-.4,.48,12],[.53,.97,5]],
   [[-.89,-.69,3],[-.60,.08,8],[.11,.84,6]],
   [[-1.11,-.21,7],[-.15,.29,4],[.43,.78,3]]
  ][j];
  const wide=pts(43,q=>sweepPoint(-.97+1.87*q,-11-7*sin(q*8+age*.13)));
  const thin=pts(43,q=>sweepPoint(-.97+1.87*q,-53+7*sin(q*8+age*.13)));
  const hollow=wide.concat(thin.reverse());
  refract(hollow,27,-4,.7*a);
  poly(hollow,fluid,.14*a,true);
  ribbon(wide,27,fluid,.37*a);
  ribbon(wide.slice(2,35),2.9,ice,.75*a);
  for(const [k,[a0,z,strength]] of gusts.entries()){
   const blade=(q,u)=>{
    const v=a0+(z-a0)*q+.025*(1-q)*sin(.29*age+k);
    const gap=(u+q**6*(5+(k===2?46:7)*sweep)+2*(1-q)**4)*(1-.4*t);
    return sweepPoint(v,-gap);
   };
   const front=pts(22,q=>blade(q,0)),rear=pts(22,q=>blade(q,34*sin(PI*q)));
   arc(front,rear,32*(1-t),-6,strength*(1-.55*t),a);
   const tip=front[16];
   glow(...tip,15+strength,49,ice,a*.47,.37);
   for(let h=0;h<4;h++){
    const seed=33*j+19*k+h;
    const top=.07+.79*R(811+seed),lead=67+178*R(932+seed);
    const path=pts(13,q=>{
     const [px,py]=blade(top,-4+9*h);
     return [px-q*lead*(1-.3*t),py+(q*(11+19*j)+16*sin(PI*q))*(k-.86)+sin(q*5+seed)*3];
    });
    ribbon(path,h===0?19:2.4,h===0?fluid:ice,a*(h===0?.37:.76),true,-.77);
   }
  }
  const wake=pts(24,q=>[x+23-q*253,y+12+49*q*q+18*sin(PI*q+.64*j)]);
  ribbon(wake,52,fluid,a*.13);
 }
 const dust=W(b,3,54,8,19);
 const floor=pts(27,t=>[845+346*t*E((b-3)/26),545+19*t*t+R(773+Math.floor(26*t))*2]);
 brush(floor,12,night,dust,71,.88);
 ribbon(floor.map(([x,y])=>[x,y-3]),1.8,ice,dust*.81);
 for(let j=0;j<24;j++){
  const t=pos((b-3-6*R(j+51))/39),r=E(t),a=sin(PI*t)*(1-t)*.87;
  if(a<.001)continue;
  const x=853+(138+254*R(j+77))*r,y=546-(13+82*R(54+j))*sin(PI*t)+8*j%7;
  glow(x,y,24+63*t,8+41*t,'#a5b4ba',.23*a,.5);
  brush([[x-18+11*t,y+3],[x-5,y+1],[x,y]],2.13,ice,a*.74,71+j,.91);
 }
}