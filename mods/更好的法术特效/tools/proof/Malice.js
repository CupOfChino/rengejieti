// 邪眼术。上下两片不同走向的裂面，只有它们之间的黑色空间透出瞳光。
function Malice(P,layer){
 const {g,f,b,phase,body,S,E,W,R,pos,shade,beam,line,glow,refract,brush,poly}=P;
 const {sin,cos,PI,pow,max,min}=Math;
 const ink='#030107',blood='#9e0822',ruby='#f70f31',bright='#ff6c77',scar='#fff3e9';
 const brow=[842,344],cut=E((f-8)/52),blink=1-S((b-4)/11);
 const rise=S((f-49)/19),aim=S((f-77)/24);
 const split=rise*blink,dim=W(f,0,169,19,53);
 const left=532+219*E((b-6)/14),right=left+(561*cut-442*E((b-5)/16))*blink;
 const y0=193-9*aim,reach=pos((f-102)/6);
 const curve=(n,fn)=>Array.from({length:n+1},(_,i)=>fn(i/n));
 const origin=[767+17*aim+12*(1-aim)*sin(.128*f),y0+6];
 const nick=W(b,-1,19,1,18),pulse=b===0?[1,.74,.87][phase]:nick;
 if(layer<0){
  shade(.74*dim+.17*pulse,'#090412');
  glow(784,214,492,267,'#020006',.93*dim,0,false);
  glow(816,355,131,208,blood,.62*pulse,-.35);
  if(b>=0&&b<28){
   // 残影的偏移量随高度反向，两侧交替撕裂，避开干净的中心轮廓。
   const age=b+phase*.32;
   for(const side of [-1,1]){
    const a=(1-S(age/26))*(side===1?.83:.75),swirl=E(age/27);
    for(const layerColor of [ruby,ink]){
     const shadow=body(true,layerColor);
     g.save();g.globalAlpha=a;
     for(let j=0;j<24;j++){
      const u=j/24,r=sin(u*5.9+age*.41+side*.2);
      const delta=(layerColor===ink?4:10)+9*R(76+j)+19*r+27*swirl;
      const dx=side*delta+6*cos(age*1.73+u*11);
      g.drawImage(shadow,0,15*j,360,15,752+dx,301+u*256+side*7*sin(9*u+age),256,11.4);
     }
     g.restore();
    }
   }
  }
  return;
 }
 if(f>8&&b<18){
  const shine=W(f,8,126,10,12);
  const ridge=(q,side)=>{
   const m=pow(max(0,sin(q*PI)),1.28),X=left+(right-left)*q;
   const torn=2.4*sin(q*53)+2.2*cos(q*31)+6*(R(41+Math.round(q*54))-.45);
   const span=(side<0?58+16*cos(q*4.5):42+13*sin(q*4.7))*(1-.66*aim);
   const bow=split*span*m*(.92+.06*sin(q*14+f*.07)+.07*(q>.71?-1:1));
   return [X,y0+(.46-q)*54+.35*m*torn+side*(.83*m+bow)+m*split*torn*.59-24*q*q*(1-q)];
  };
  const upper=curve(54,q=>ridge(q,-1)),lower=curve(54,q=>ridge(q,1));
  for(const [j,edge] of [upper,lower].entries()){
   const s=j?1:-1;
   const rim=edge.map(([x,y],k)=>[x+6*cos(k),y+s*(9+17*R(k+12))*split]);
   const fold=edge.concat(rim.reverse());
   refract(fold,s*11*split,13*split*s,.94*shine);
   poly(fold,blood,.17*shine*split);
   brush(edge,16,ink,.93*shine,45+j,.62);
   if(split>.02)for(let t=0;t<5;t++){
    const k=j*61+t*17,a=11+t*7;
    const root=edge[a],size=split*(9+34*R(k+2)),dx=R(k+3)*32-21;
    const fold=[root,edge[a+2],[root[0]+dx+19,root[1]+s*size*.45],[root[0]+dx,root[1]+s*size]];
    poly(fold,ink,split*.86);
    line(fold.slice(1),1.09,blood,.72*split,true);
   }
   beam(edge,j?1.21:1.85,blood,.96*shine,12);
   for(let k=0;k<4;k++){
    const base=6+k*11,part=edge.slice(base,base+5+(k%3));
    brush(part,1.21+R(87+k),ruby,.86*shine,33+k,.52);
   }
  }
  const gap=upper.concat(lower.slice().reverse());
  poly(gap,'#000002',shine);
  if(split>.005){
   const [x,y]=origin;
   const close=E((b-3)/8),width=(24-20*aim)*(1-.89*close),h=(47-32*aim)*split;
   g.save();g.beginPath();for(const q of gap)g.lineTo(...q);g.closePath();g.clip();
   glow(x,y,179-110*aim,68,blood,.79*split);
   glow(x+3,y,32-23*aim,53-25*aim,ruby,.44*split);
   // 裂隙深处的光向瞳孔收窄，只留几条受拉的红丝。
   for(let i=0;i<11;i++){
    const s=i%2?-1:1,start=i*91+368;
    const v=(R(start)-.51)*68*(1-.78*aim);
    const p=curve(12,t=>[x+s*(width+3+t*(38+129*R(start+5))),y+v*(1+.39*t)-s*t*14+6*t*sin(5*t+f*.11+i)]);
    brush(p,i===2?2.7:1.12,blood,split*.82,i,.81);
   }
   const rim=side=>curve(16,t=>[x+side*width*(1-(2*t-1)**2)*(.93-.23*t)+3*t-3,y+h*(2*t-1)*1.31]);
   const cutline=rim(1).concat(rim(-1).reverse());
   poly(cutline,ruby,split);
   poly([[x+1,y-h],[x+width*.34,y-h*.05],[x-2,y+h],[x-width*.34,y-h*.14]],ink,split*(1-aim));
   glow(x-3,y-4,width*2+6,h*1.6,ruby,split*.59);
   line([[x-3,y-h*.84],[x-width*.67,y-h*.32],[x-width*.83,y+1]],1.7,bright,.93*split,true);
   g.restore();
   const aq=W(f,75,118,28,11);
   glow(x,y,18-10*aim,39-13*aim,ruby,aq);
   beam([[x-2,y-h*.98],[x+1,y+h*.75]],1.3,bright,aq,8);
   if(b<0)glow(x,y,47,2.3,bright,.84*aq);
  }
  const head=upper[upper.length-1];
  if(cut<1)glow(...head,47,4,ruby,shine*.86,-.08);
 }
 if(f>=102&&b<15){
  const trail=S((b-2)/13),power=b===0?[1,.77,.94][phase]:W(f,102,123,3,10);
  const path=(t,n)=>[origin[0]+t*(brow[0]-origin[0])+n,origin[1]+t*(brow[1]-origin[1])-.41*n];
  const tip=path(reach,0),root=path(trail,0);
  const half=1.8+1.54*power;
  const knife=[root,path(.56*(reach-trail)+trail,half),tip,path(.56*(reach-trail)+trail,-half)];
  poly(knife,ruby,power);
  beam([root,tip],1.46,bright,power,12);
  beam([path(trail*.3+reach*.7,0),tip],.94,scar,power,3);
  glow(...tip,7,28,ruby,power,-.37);
 }
 if(b>=0){
  const a=1-S((b-2)/13),j=b===0?[.78,1.26,1][phase]:1+E(b/13)*.35;
  const axis=[[842-72*j,344+11*j],[842,344],[842+47*j,344-7*j]];
  glow(...brow,72,23,ruby,pulse*.97,-.2);
  brush(axis,4.4,ruby,a,79,.71);beam(axis,1.32,scar,a,8);
  for(const s of [-1,1]){
   const pts=curve(28,t=>{
    const theta=-1.88+(3.51*t+.24*E(b/18))+.07*phase;
    const r=95+34*E(b/14)+11*sin(theta*4+phase);
    return [876+s*r*cos(theta),431+1.04*r*sin(theta)];
   });
   brush(pts,12,ink,nick,14+s,.88);brush(pts.slice(4,-6),3.6,ruby,nick,58+s,.92);
   const ghost=pts.map(([x,y],i)=>[x+9*s*cos(i*.39),y+8*sin(i*.46)]);
   beam(ghost.slice(8,22),1.07,ruby,nick*.75,8);
  }
  const after=W(b,6,81,15,14),x=843+18*S((b-9)/24),y=343-46*E((b-7)/35)+1.5*sin(f*.18);
  glow(x,y,12,11,ruby,after*(.73+.23*sin(f*.15)));
  poly([[x-2.5,y],[x,y-4],[x+2.5,y],[x,y+4]],ruby,after,true);
 }
}
