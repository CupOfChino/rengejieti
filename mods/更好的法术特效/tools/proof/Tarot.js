// 状态与抽牌共用的纹章。半径 r 为牌面可用半高，投影可选。
function TarotEmblem(P,card,x,y,r,alpha=1,project=null,clock=P.f||0,moment=0){
 if(card>=1055&&card<=1058)card-=1055;
 if(card<0||card>3||r<=0||alpha<=.002)return;
 const {beam,poly}=P,{PI,cos,sin,max}=Math,tick=clock,tau=2*PI;
 const z=r/65,key=['#ffbf45','#8ae2ff','#be9dfa','#f54445'][card],gold='#d6a55a';
 const seq=(n,fn)=>Array.from({length:n+1},(_,j)=>fn(j/n));
 const star=(cx,cy,r,n,inner,rot)=>seq(n*2,t=>{
  const a=rot+t*tau,q=Math.round(t*2*n)%2?inner:r;return [cx+q*cos(a),cy+q*sin(a)];
 });
 const path=project||(pts=>pts.map(([u,v])=>[x+u*z,y+v*z]));
 const mark=(pts,width,c=key,k=1)=>beam(path(pts),project?width*z:max(.65,width*z),c,alpha*k,(width+6)*z);
 const fill=(pts,c=key,k=1)=>poly(path(pts),c,alpha*k,true);
 const light=card===0?'#fff4c1':card===1?'#effaff':card===2?'#f6efff':'#ffccac';
 const circle=(r,n=42,x=0,y=0)=>seq(n,q=>[x+r*cos(q*tau),y+r*sin(q*tau)]);
   if(card===0){
    for(let k=0;k<16;k++){
     const theta=k*PI/8+.1+.075*sin(.08*tick);
     const p=(r,s=0)=>[r*cos(theta)-s*sin(theta),r*sin(theta)+s*cos(theta)];
     fill([p(27,-2.9),p((k%2?39:52)+4*moment),p(27,2.9),p(31)],k%2?gold:light,.92);
    }
    mark(circle(23),2.8,light);mark(circle(18),1.15);fill(circle(9),key,.9);
    fill(star(0,0,14,4,4,0),light);
   }else if(card===1){
    for(let i=0;i<8;i++){
     const ang=i*PI/4,q=i%2?36:i%4?65:50;
     const p=(r,d=0)=>[r*cos(ang)-d*sin(ang),r*sin(ang)+d*cos(ang)];
     fill([p(6),p(13,-6),p(q),p(15,5)],i%2?key:light,.94);
     fill([p(6),p(q),p(14,5)],key,.63);
    }
    mark(star(0,0,19,8,11,0),1.03,light);
    for(const s of [-1,1])mark([[s*26,-36],[s*37,-17],[s*37,17],[s*26,36]],.88,key,.83);
   }else if(card===2){
    // 月牙由偏心的两道弧构成，交点恰好相切于两枚细钩。
    const tilt=-.54+.034*sin(.056*tick),co=cos(tilt),si=sin(tilt);
    const point=(u,v)=>[u*co-v*si,u*si+v*co-4];
    const arc=(radius,dy,lo=0,hi=1)=>{
     const angle=Math.asin((407/36-dy)/radius);
     return seq(56,q=>{
      const th=PI-angle+(PI+2*angle)*(lo+q*(hi-lo));
      return point(radius*cos(th),dy+radius*sin(th));
     });
    };
    const outer=arc(42,0),inner=arc(41,18);
    mark(outer,2.45,key);mark(inner,1.71,light,.97);
    mark(arc(42,0,.04,.57),1.22,light);
    mark(arc(41,18,.53,.955),.77,key);
    const t=.36+.17*sin(tick*.054);
    fill(arc(42,0,.07,t).concat(arc(41,18,t,.07)),key,.15);
    mark(arc(47,-3,.24,.73),.76,key,.59);
    const ray=point(2,-1);
    fill(star(...ray,13+moment*3,4,2.28,.09),light);
    for(const [u,v,w] of [[21,-11,3],[-19,-9,3.6],[32,20,5],[-17,23,2.65],[14,50,2.7]])
     fill(star(u,v,w,4,w*.28,.17),light,.8+.18*sin(.083*tick+u));
    for(let j=0;j<2;j++){
     const w=29-j*12;
     mark(seq(24,q=>[(2*q-1)*w,32+7*j+sin(q*PI)*5.5+2*cos(q*4.9+tick*.06)]),1.06-j*.27,light,.86-j*.19);
    }
   }else{
    // 错开的两段暗金尖塔以双脊与拱窗透出底色，猩红只照亮断面。
    const bronze='#e2aa63',scarlet='#ff5554',wire='#ffc080';
    const shift=1.8*moment;
    const roof=pts=>pts.map(([u,v])=>[u-6-shift-.12*(v+22),v-6-shift]);
    const foot=pts=>pts.map(([u,v])=>[u+5+shift+.06*(v-28),v+5+shift]);
    const etch=(pts,w=1.4,c=bronze,k=1)=>mark(roof(pts),w,c,k);
    const base=(pts,w=1.4,c=bronze,k=1)=>mark(foot(pts),w,c,k);
    etch([[-21,13],[-20,-22],[-26,-26],[-16,-29],[0,-56],[17,-29],[25,-26],[19,-22],[19,-16]],2);
    etch([[-25,-26],[0,-21],[24,-26]],1.04,wire);
    etch([[-14,-28],[-5,-27],[0,-56],[6,-27],[17,-28]],1.05,scarlet);
    etch([[0,-22],[0,-2]],1.3);etch([[-14,4],[-14,-10],[-10,-15],[-7,-10],[-7,0]],1.35);
    etch([[-21,13],[-10,0],[-4,2],[9,-12],[19,-16]],1.9,scarlet);
    base([[-20,20],[-21,38],[-29,48],[1,52],[31,48],[23,38],[21,-10]],2.14);
    base([[-21,38],[1,41],[22,38]],1.1,wire);
    base([[0,11],[1,52]],1.18);base([[9,34],[9,13],[13,8],[17,12],[17,33]],1.1,scarlet);
    base([[-20,20],[-12,14],[-4,14],[9,-1],[21,-10]],1.84,scarlet);
    const split=[[42,-46],[7,-4],[19,-7],[-26,36],[-2,3],[-14,8]];
    fill(split,scarlet,.86);mark(split.slice(0,4),1.51,light);
    fill(star(1,2,7+moment*4,4,1.46,.28),light);
    for(const side of [-1,1]){
     const y=-side*9;
     mark([[side*34,y],[side*42,y-8],[side*40,y+2]],1.15,scarlet);
     fill([[side*30,y+5],[side*38,y+12],[side*31,y+11]],wire,.87);
    }
   }
}
// 三张虚牌共用一套透视投影。翻面经过法向与视线垂直的一瞬，正反面交换可见性。
function Tarot(P,layer){
 const {g,b,phase,card,R,S,E,W,pos,line,beam,poly,glow,spark,shade,brush}=P;
 const {PI,sin,cos,abs,min,max,pow}=Math;
 // 132 帧保留洗牌、切牌和每一个透视翻面动作，F080 必过刃，F088 揭示。
 const frame=P.f;
 const t=frame<72?frame*160/72:frame<=88?160+(frame-72)*1.5:184+(frame-90)*70/41;
 const tail=t-184,tick=t+phase*.32,tau=2*PI;
 const gold='#d6a55a',hair='#fff0bb',black='#080812';
 const key=['#ffbf45','#8ae2ff','#be9dfa','#f54445'][card];
 const spread=E((t-9)/62),draw=S((t-124)/32),flip=S((t-160)/24),collect=S((tail-21)/40);
 const show=W(t,1,252,31,20),moment=b===0?[1,.67,.89][phase]:W(tail,-3,19,3,16);
 const x=436+131*spread+53*draw-228*collect;
 const y=364-65*spread-36*draw+69*collect-24*sin(PI*collect)+3.5*sin(tick*.071);
 const scale=.14+.75*spread+.38*draw-1.03*collect;
 const seq=(n,fn)=>Array.from({length:n+1},(_,j)=>fn(j/n));
 const star=(cx,cy,r,n,inner,rot)=>seq(n*2,t=>{
  const a=rot+t*tau,q=Math.round(t*2*n)%2?inner:r;return [cx+q*cos(a),cy+q*sin(a)];
 });
 const box=(w,h,d)=>[[-w+d,-h],[w-d,-h],[w,-h+d],[w,h-d],[w-d,h],[-w+d,h],[-w,h-d],[-w,-h+d],[-w+d,-h]];
 if(layer<0){
  shade(.48*show+.27*moment,'#090614');
  glow(x,y,406,345,'#05050c',.76*show,0,false);
  glow(x,542,213,24,gold,.21*show);
  glow(370,401,116,125,gold,.22*show);
  glow(x,y,280,233,key,moment*.54);
  return;
 }
 // 每张牌绕自身竖轴旋转。透视分母由四角真实深度决定。
 function deal(cx,cy,z,roll,yaw,opacity,index,front){
  if(opacity<.003)return;
  const co=cos(yaw),sn=sin(yaw),rx=cos(roll),ry=sin(roll);
  const map=([u,v])=>{
   const project=z*520/(520+sn*u*z);
   const ax=u*abs(co),h=v+sin(.051*t+index)*.024*u;
   return [cx+project*(rx*ax-ry*h),cy+project*(ry*ax+rx*h)];
  };
  const path=pts=>pts.map(map),edge=(p,w,c,a=1)=>line(path(p),w*z,c,opacity*a,true);
  const face=(p,c,a=1,light=true)=>poly(path(p),c,a*opacity,light);
  const rim=box(71,112,7),cage=box(65,106,5);
  if(abs(co)<.014){
   beam(path([[0,-119],[0,119]]),2.71,hair,opacity,20);
   glow(cx,cy,29,188,hair,.78*opacity);
   return;
  }
  face(rim,black,.9,false);
  const grad=g.createLinearGradient(cx-46*z,cy-92*z,cx+33*z,cy+91*z);
  grad.addColorStop(0,'#94765361');grad.addColorStop(.42,'#32202f34');grad.addColorStop(1,'#85614740');
  face(cage,grad,.76);
  edge(rim,1.67,gold);edge(cage,.71,hair,.75);
  g.save();g.setLineDash([3.8*z,4.6*z]);g.lineDashOffset=.55*t;edge(box(60,99,7),.62,gold,.76);g.restore();
  for(let i of [-1,1])for(let j of [-1,1]){
   edge([[i*39,j*103],[i*60,j*103],[i*62,j*99],[i*62,j*78]],1,hair,.83);
   face(star(i*55,j*92,5,4,1.95,0),gold,.93);
   edge([[i*60,j*64],[i*55,j*50],[i*57,j*33]],.72,gold,.52);
  }
  for(let j of [-1,1]){
   edge([[-31,j*95],[0,j*89],[31,j*95]],.89,gold,.72);
   face(star(0,94*j,5.1,4,2.2,0),gold,.86);
   edge([[0,j*83],[0,j*74]],1.4,hair,.67);
  }
  if(!front){
   for(let k=0;k<2;k++){
    const v=k?1:-1;
    edge([[-49,0],[0,78*v],[49,0],[0,32*v],[-49,0]],1,gold,.62);
    edge([[-40,0],[0,63*v],[40,0]],.65,gold);
    const orbit=seq(17,q=>[37*cos(PI*q),v*18*sin(PI*q)]);
    edge(orbit,.8,hair,.41);
   }
   face(star(0,0,17,4,3.4,0),gold,.84);
   glow(cx,cy,54*z*abs(co),72*z,gold,opacity*.18,roll);
  }else{
   const reveal=S((t-173)/11),a=opacity*reveal;
   glow(cx,cy,72*z*abs(co),81*z,key,(.31+.49*moment)*a);
   TarotEmblem(P,card,cx,cy,z*65,a,path,tick,moment);
   const q=map([0,0]);glow(...q,103*z,6*z,key,moment*.72);
  }
  // 翻到反光角时扫过的窄条，受透视边界裁切。
  const shine=front?W(t,172,202,10,12):W(t,35+index*12,98+index*9,28,21);
  if(shine>0){
   const u=front?-124+248*S((t-172)/33):-137+285*S((t-32-index*12)/64);
   g.save();g.beginPath();for(const p of path(rim))g.lineTo(...p);g.closePath();g.clip();
   face([[u-58,118],[u+22,-118],[u+61,-118],[u-19,118]],hair,.09*shine);
   edge([[u-23,118],[u+57,-118]],2,hair,.46*shine);g.restore();
  }
 }

 // 三张框滑洗，后排从两侧交叉换位，主牌沿另一条纵深轨道抽出。
 const wash=S((t-72)/26),dealBack=S((t-96)/26),offset=1-2*wash+2*dealBack;
 const fade=1-S((t-127)/26),opening=E(t/39);
 const pile=[];
 for(const side of [-1,1]){
  const shuffle=sin(PI*wash)+sin(PI*dealBack);
  const dx=side*(122*spread*offset+51*draw),dy=19*spread+39*side*(sin(PI*wash)-sin(PI*dealBack));
  const a=W(t,13+side*5,160,22,28)*fade;
  const Z=.12+.72*spread-.11*draw+.13*shuffle*side;
  const cx=x+dx,cy=y+dy+58*draw;
  pile.push([cx,cy,Z,side*(.37*spread*offset+.08*shuffle),-.38*side*offset,a*.85,side,false]);
  if(a>.01&&shuffle>.01){
   const streak=seq(17,u=>[cx-u*side*125,cy+51+u*side*24-19*sin(PI*u)]);
   beam(streak,.87,gold,a*shuffle*.93,4);
  }
 }
 if(t<161){
  const hx=x+51*sin(PI*wash)-43*sin(PI*dealBack);
  const hy=y-67*sin(PI*wash)+42*sin(PI*dealBack);
  pile.push([hx,hy,scale-.2*sin(PI*dealBack),-.13*sin(PI*wash)+.2*sin(PI*dealBack),.21*(1-opening),opening,0,false]);
 }
 for(const p of pile.sort((a,b)=>a[2]-b[2]))deal(...p);
 if(t>=161)deal(x,y,scale,-.044*sin(flip*PI)+.16*sin(collect*PI),PI*flip,1-S((t-246)/8),0,flip>.5);
 if(t>148&&t<186){
  const light=W(t,155,185,17,12);
  for(let i of [-1,1]){
   const p=seq(25,q=>[x+i*171*cos((q-.34)*2.72+PI*flip),y+52*sin((q-.34)*2.72+PI*flip)]);
   brush(p,1.61,gold,light*.8,i,.25);
   beam(p.slice(14,22),.87,hair,light,5);
  }
  const flash=W(t,169,176,3,4);
  glow(x,y,69,177,hair,flash*.59);
  beam([[x-117*flash,y],[x+117*flash,y]],1.28,hair,flash,13);
 }
 if(b>=0){
  // 金尘先沿牌心散成透视薄环，再落回我方肩侧。
  const v=tail+phase*.92;
  for(let i=0;i<54;i++){
   const theta=tau*(i+R(i+71)*.93)/54;
   const depth=sin(theta);
   const t1=pos(v/(26+18*R(810+i))),a=1-S((t1-.18)/.82);
   if(a<.01||depth<0&&abs(cos(theta))<.45)continue;
   const r=54+61*R(66+i)+(83+74*R(i))*E((v+4)/29),c=cos(theta);
   const X=x+c*r,Y=y+depth*r*.73+22*t1*t1;
   const length=(5+18*R(i+433))*(1-t1);
   const q=1.46*a;
   poly([[X-c*length,Y-depth*length],[X+q*depth,Y-c*q],[X+c*q,Y+depth*q],[X-q*depth,Y+c*q]],i%3?gold:hair,a,true);
   if(i%8===0)spark(X,Y,(4+10*moment)*a,hair,a,theta);
  }
  const q=E((v+3)/18);
  const jet=seq(39,u=>[x+(2*u-1)*221*q,y+(u-.5)*.8]);
  brush(jet,3.29,hair,moment,44,.41);
  if(collect>0&&collect<1){
   for(let i of [-1,1]){
    const trace=seq(25,q=>{
     const u=collect*q;
     return [620-228*u+i*91*(1-u),263+69*u-24*sin(PI*u)+i*(143-119*u)];
    });
    beam(trace,1.23,gold,sin(PI*collect)*.75,6);
   }
  }
 }
}
