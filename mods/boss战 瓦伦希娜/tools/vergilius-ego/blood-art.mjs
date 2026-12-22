// 独立的透明特效序列。按画布坐标求解光带、血滴运动和着地时差，不处理人物图。
export function bloodArt(){
 const tau=2*Math.PI, pi=Math.PI, cos=Math.cos, sin=Math.sin, clamp=t=>Math.max(0,Math.min(1,t));
 const smooth=t=>clamp(t)**2*(3-2*clamp(t)), out=t=>1-(1-clamp(t))**3;
 const mix=(a,b,t)=>a+(b-a)*t;
 const rng=i=>{const x=sin((i+1.61)*147.23)*31211.37;return x-Math.floor(x)};
 const end=(p,at=.56)=>smooth((1-p)/(1-at));
 const defs={
  haze:['刃底 · 两重流光',16,420,235],
  spray:['离身 · 血雾团块',15,344,198],
  pinhole:['伤口 · 灼亮细痕',10,287,129],
  lances:['血海 · 黑棘与赤枪',24,564,368],
  wake:['血痕 · 掠阵残线',16,498,150],
  thrust:['凝刃 · 贯穿',14,546,128],
  slash:['猩红 · 斜向反挑',17,396,288],
  loop:['回身 · 脚边弧光',17,412,222],
  moon:['血镰 · 空心残月',19,324,322],
  bloom:['贯入 · 红黑破口',14,277,262],
  mist:['迸溅 · 血珠与薄雾',18,328,230],
  stars:['蟑螂皇帝 · 攻击害虫（预留）',24,380,182],
  pearl:['凝血 · 悬浮血球',24,218,218],
  burst:['破裂 · 向外翻开的血花',16,341,326],
  spine:['血棘 · 破地钉刺',24,235,318],
  pool:['水面 · 沸腾血涡',22,298,78],
  rise:['悬血 · 拉成尖锥',26,166,278],
  shower:['血雨 · 错落坠枪',25,572,331],
  tide:['葬礼 · 血池震荡',22,568,294],
  cleave:['终斩 · 逆卷浪锋',21,464,350]
 };
 let g;
 function poly(pts,c,a=1){
  if(a<.002||pts.length<3)return;
  g.globalAlpha=clamp(a);g.fillStyle=c;g.beginPath();g.moveTo(...pts[0]);for(let i=1;i<pts.length;i++)g.lineTo(...pts[i]);g.closePath();g.fill();
 }
 function line(x,y,u,v,r,c,a=1,k=.48){
  const l=Math.hypot(u-x,v-y)||1,nx=(v-y)*r/l,ny=(x-u)*r/l,b=mix(x,u,k),d=mix(y,v,k);
  poly([[x,y],[b+nx,d+ny],[u,v],[b-nx,d-ny]],c,a);
 }
 function glow(x,y,rx,ry,col,a=.7,rot=0){
  if(a<.003||rx<=0||ry<=0)return;
  g.save();g.translate(x,y);g.rotate(rot);g.scale(rx,ry);
  const grad=g.createRadialGradient(0,0,0,0,0,1);grad.addColorStop(0,col);grad.addColorStop(.43,col+'6f');grad.addColorStop(1,col+'00');
  g.globalAlpha=clamp(a);g.fillStyle=grad;g.fillRect(-1,-1,2,2);g.restore()
 }
 function ribbon(point,weight,color,a=1,n=68){
  const l=[],r=[];
  for(let j=0;j<=n;j++){
   const s=j/n,[x,y]=point(s),[b,c]=point(s+.002),v=weight(s,j)/Math.max(.0001,Math.hypot(b-x,c-y));
   l.push([x+(y-c)*v,y+(b-x)*v]);r.push([x-(y-c)*v,y-(b-x)*v])
  }
  poly(l.concat(r.reverse()),color,a)
 }
 // 倾斜的血滴，收尖的一端顺着飞行方向的反向拉长。
 function drop(x,y,a,r,length,col,alpha){
  if(alpha<.006||r<.02)return;
  g.save();g.globalAlpha=clamp(alpha);g.translate(x,y);g.rotate(a);g.fillStyle=col;
  g.beginPath();g.moveTo(-length,0);g.quadraticCurveTo(r*.5,-r*1.8,r,0);
  g.quadraticCurveTo(r*.5,r*1.8,-length,0);g.fill();g.restore()
 }
 function arcScar(p){
  // 先向外推开月轮，停留时刃口保持朝左，退场只收墨。不可让整轮跟着旋转。
  const a=out(p/.13)*end(p,.69),r=112*(.68+.32*out(p/.20));
  const pt=(v,t)=>[22-r*v*cos(t),r*v*sin(t)];
  glow(-54,0,107,137,'#e60011',a*.78);
  for(const [w,width,c] of [[1,30,'#160007'],[1,25,'#300008'],[1.09,13,'#790005'],[1.15,8,'#ff0016'],[1.195,2,'#ff2331']]){
   ribbon(s=>pt(w+.14*sin(pi*s)**2,(s-.5)*4.52),
     (s,i)=>width*Math.pow(sin(pi*s),.95)*(.972+.04*cos(i*2+p*13)),c,a,110)
  }
  for(let i=0;i<86;i++){
   const v=.76+.45*rng(i+34),k=.4+3.86*rng(370+i);
   ribbon(s=>pt(v+.077*sin(s*4+i+p*5),mix(-2.18,-2.18+k,s)+rng(i)*.27),
    s=>sin(pi*s)*(.28+2.8*rng(i+76)),v>1.16?'#ff001b':i%5===0?'#680008':'#120008',a*(.36+.6*rng(i)),36)
  }
  for(let j=0;j<40;j++){
   const u=(p*1.2+rng(j))%1,[x,y]=pt(.99+rng(j+12)*.43,(rng(j+88)-.5)*4.17);
   drop(x+117*u,y,0,1+3*rng(j),8+18*rng(j+4),j%4?'#1a0008':'#ff061b',sin(pi*u)*a);
  }
 }
 function aftercut(p){
  const enter=out(p/.27),exit=smooth((p-.40)/.60),A=end(p,.76);
  for(let i=0;i<3;i++){
   const t=out((p-i*.055)/.34),tail=smooth((p-.31-i*.035)/.65);
   const curve=s=>{
    const a=mix(-.21,2.92,mix(tail,t,s)),r=1-.078*i;
    return [182*r*cos(a),-55+94*r*sin(a)+44*cos(a)+i*14];
   };
   for(const [w,c,k]of [[12,'#ff0036',.18],[4.6,'#ff0826',.69],[1.9,'#ff566c',.86]])
    ribbon(curve,s=>w*(.3+.7*sin(pi*s))*(.33+.67*s)*(enter-exit),c,A*k,68);
  }
 }
 function slash(p,type){
  if(type==='moon')return arcScar(p);
  const low=type==='loop',final=type==='cleave',A=end(p,.66);
  const head=out(p/.34),tail=smooth((p-.38)/.64),amount=clamp((head-tail)*5);
  // 低位绕脚、上挑和大回旋分别走扁椭圆、掠顶弧和由下至上的反扫。
  const at=(s,k=1,extra=0)=>{
   let u=mix(tail,head,s),a=low?-1.6+5.6*u:final?2.05-3.32*u:3.41+2.94*u;
   a+=extra;
   return low?[127*k*cos(a),12+51*k*sin(a)+.13*127*cos(a)]:
    final?[176*k*cos(a)-16,118*k*sin(a)+9-.13*176*cos(a)]:
          [146*k*cos(a),79*k*sin(a)+17-.19*146*cos(a)];
  };
  const wide=(low?11:final?37:21)*amount;
  const width=(s,i)=>wide*Math.pow(sin(s*pi),.7)*(.46+1.02*s)*(.92+.13*rng(i+33)+.07*sin(s*21+p*7));
  for(let j=1;j<=7;j++){
   const [x,y]=at(j/8);
   glow(x*.95,y*.95,low?56:71,low?33:52,'#fa0026',A*.40*head*amount,-.22)
  }
  for(const [v,b,c,a]of [[.95,1.38,'#57000d',.87],[1,1.14,'#a7000b',1],[1.025,1,'#df000d',1],[1.087,.48,'#f90014',1],[1.15,.065,'#ff2926',.94]])
   ribbon(t=>at(t,v),(s,i)=>width(s,i)*b,c,a*A,94);
  for(let j=0;j<(low?21:49);j++){
   const radius=.79+rng(j)*.41,cut=rng(j+145)*.74,d=rng(j+183)*.22;
   ribbon(s=>at(mix(d,1-cut,s),radius+.086*sin(s*5+j+p*4),.08*sin(j)),
     (s,i)=>amount*sin(pi*s)*(.24+2.2*rng(j+31))*(.53+.74*rng(i+18*j)),radius<.875||j%8===0?'#1c0008':j%2?'#ff0014':'#d50009',A*(low?.5:.68),37)
  }
  // 血滴沿刃锋切线飞出，停刀后仍独立下落。
  for(let i=0;i<54;i++){
   const u=rng(i+32),s=clamp((p-.21*u)*1.47),k=.88+rng(i)*.36;
   const [x,y]=at(u,k),[xx,yy]=at(u+.01,k),a=Math.atan2(yy-y,xx-x)+.44*sin(i);
   const d=(29+75*rng(i+91))*s;
   drop(x+cos(a)*d,y+sin(a)*d+s*s*39,a,1+4*rng(i+11),6+14*rng(i),i%5?'#fd001a':'#6d0009',sin(pi*s)*A);
  }
 }
 // 血球是会收缩的不规则血块，暗部随流动的团块翻滚。
 function sphere(p,r,seed){
  if(r<.5)return;
  const phase=p*4+seed,edge=a=>r*(1+.064*cos(3*a+phase)+.067*sin(5*a-phase)+.034*sin(9*a+p*4)+.021*cos(25*a));
  glow(0,0,r*1.34,r*1.31,'#fe0014',.68);
  const c=g.createRadialGradient(-.12*r,-.18*r,0,0,0,r*1.14);
  ['#dc000a','#f50015','#ef0013','#eb0012','#ba000c'].forEach((v,i)=>c.addColorStop(i/4,v));
  poly(Array.from({length:133},(_,i)=>{const a=tau*i/133;return [edge(a)*cos(a),edge(a)*sin(a)]}),c);
  // 不同尺度的暗斑随血块内部流动，避开同心圆和规则花瓣。
  for(let i=0;i<48;i++){
   const a=i*2.399+phase*.32,k=r*.77*Math.sqrt(rng(i+seed));
   const x=k*cos(a)+.05*r*sin(p*9+i),y=k*sin(a)*.92,rad=r*(.07+.23*rng(i+14));
   glow(x,y,rad*1.26,rad,i%4===0?'#ff3c35':'#4b0006',.22+.39*rng(8+i),a+.72)
  }
  for(let j=0;j<18;j++){
   const a=j*2.399+phase*.2,k=r*.7*rng(j+66);
   ribbon(s=>[k*cos(a)+r*.2*sin(6*s+phase+j),k*sin(a)+r*(s-.5)*.39],
     s=>r*(.02+.055*rng(j+91))*sin(pi*s),j%3?'#84000b':'#ff2732',.34,18)
  }
 }
 function spear(x,y,u,v,s,A){
  const a=Math.atan2(v-y,u-x);
  glow((x+u)*.5,(y+v)*.5,Math.hypot(u-x,v-y)*.53,s*3.6,'#ff001a',A*.59,a);
  line(x,y,u,v,s*1.18,'#42000d',A,.34);line(x+1,y-2,u,v,s*.77,'#ec0013',A,.41);
  line(x+2,y-2,u,v,s*.15,'#ff6943',A,.34)
 }
 function paint(id,p){
  const A=end(p),B=smooth(p/.12)*A;
  if(id==='haze')return aftercut(p);
  if(['moon','slash','loop','cleave'].includes(id))return slash(p,id);
  if(id==='wake'||id==='thrust'){
   const run=id==='wake',h=run?36:16,w=run?236:268;
   const x=w*(1.95*out(p/.42)-1),l=-w+2*w*smooth((p-.35)/.74);
   glow((x+l)/2,0,(x-l)*.61,h,'#ed0011',B*(run?.26:.64));
   for(let i=0;i<(run?42:40);i++){
    const y=(rng(i)*2-1)*h,r=2+6*rng(i+65),e=mix(l,x,.65+rng(i+86)*.35);
    line(mix(l,x,rng(i+32)*.46),y,e,y*.67,r*(run?.21:.24),i%4?'#100006':'#ed0018',B*(.31+.52*rng(i+60)));
   }
   if(!run){
    line(l,0,x,0,14,'#3c0007',B,.62);
    for(let i=0;i<7;i++){
     let y=(i-3)*4;
     line(l,y,x,y*.11,1.3,i===2?'#ff1530':'#aa000c',B,.73)
    }
    for(let i=0;i<10;i++){
     const u=mix(l,x,(.1*i+p*.22)%1);
     const delta=13*sin(i*19+p*5);
     glow(u,delta,14,14,'#ff0b19',B);line(u-5,delta-3,u+6,delta+3,2.5,'#ff1923',B)
    }
   }
   return;
  }
  if(id==='stars'){
   for(let i=0;i<32;i++){
    const t=(p+rng(i))%1,w=sin(t*pi)**2*smooth(p/.11)*end(p,.86),a=t*2.37+i*1.2;
    const x=174*cos(a),y=45*sin(a)+(rng(i+66)-.5)*76;
    const r=(1.4+5*rng(i+40))*w;
    line(x+sin(a)*(29+113*rng(i)),y-cos(a)*24,x,y,.94,'#ff9e51',.9*w);
    glow(x,y,18,18,'#ff6d24',w*.86);glow(x,y,r*1.5,r*1.5,'#ffce80',w);
    line(x-r*1.8,y,x+r*1.8,y,r*.30,'#fff2cc',w);
    line(x,y-r*2.0,x,y+r*2.0,r*.29,'#fff4de',w)
   }
   return;
  }
  if(id==='mist'){
   for(let i=0;i<51;i++){
    const a=rng(i)*tau,d=out(p)*(.16+.84*rng(i+90)),x=cos(a)*d*140,y=sin(a)*d*95+34*p*p;
    if(i%4===0)glow(x,y,17+d*25,15+d*21,'#b70016',B*.54);
    else line(x,y,x+cos(a)*14,y+sin(a)*14+5*p,1+3*rng(i+51),i%3?'#ab0013':'#ff1118',B)
   }
   return
  }
  if(id==='spray'){
   for(let i=0;i<17;i++){
    const u=clamp((p-.17*rng(i))/.79),a=sin(pi*u),r=(8+22*rng(i+23))*(.35+.8*u);
    const x=218*(rng(i+33)-.5)-82*u,y=(rng(i+80)-.5)*115+41*u*u;
    glow(x,y,r*1.6,r*1.35,'#ab000b',a*.74);
    for(let k=0;k<8;k++){
     const t=k*2.47+i,dd=r*.52*sin(i+4*k);
     glow(x+dd*cos(t),y+dd*sin(t),r*.79,r*.75,k%3?'#ab000d':'#540008',a*.66)
    }
   }
   return;
  }
  if(id==='pinhole'){
   const hot=end(p,.12);
   glow(0,0,81,33,'#f40016',B);glow(0,0,42,16,'#ff5617',hot);
   for(let j=0;j<5;j++){
    const y=(j-2)*7,r=(1-.13*j)*out(p/.22);
    line(-126*r,y+12,124*r,y-4,1+2*rng(j),j===2?'#ffe190':'#ff3618',A*(j===2?1:.58));
   }
   line(-67,2,66,-4,2,'#fff0aa',hot);
   for(let j=0;j<21;j++){
    const a=tau*rng(j+62),x=120*cos(a)*p,y=68*sin(a)*p;
    line(x,y,x+18*cos(a),y+6*sin(a),.7+rng(j)*.8,'#ff9953',A)
   }
   return;
  }
  if(id==='bloom'||id==='burst'){
   const big=id==='burst',r=big?105:97,h=out(p/(big?.30:.21)),late=smooth((p-.32)/.72);
   if(big){
    // 爆开先出现浑厚的血团，中心随后掏空。把最外层飞溅留给独立的血滴。
    glow(0,0,145,134,'#ef0014',A*.87);
    for(let i=0;i<81;i++){
     const angle=i*2.399,dist=h*(24+81*rng(i+125))+15*late;
     const rad=(5+23*rng(i+48))*end(p,.41+rng(i)*.28);
     const x=dist*cos(angle),y=dist*sin(angle);
     glow(x,y,rad*1.61,rad*1.42,i%4?'#d3000b':'#290005',A);
     for(let j=0;j<6;j++){
      const a=2.4*j+i*12+p;
      drop(x+cos(a)*rad*.4,y+sin(a)*rad*.4,a,rad*(.28+.4*rng(i*7+j)),rad*.81,
       j%3?(i%3?'#bf0009':'#ec0018'):'#490009',.84*A);
     }
    }
    for(let i=0;i<45;i++){
     const a=tau*rng(i+72),d=(.4+.6*rng(i+20))*124*h;
     const xx=d*cos(a),yy=d*sin(a);
     line(xx*.45,yy*.45,xx*1.27,yy*1.27,1+6*rng(i+99),i%3?'#80000c':'#f20014',A*.83);
     drop(xx*1.13,yy*1.13,a,2+3.5*rng(i+118),18*rng(i),'#fe0012',A)
    }
    return;
   }
   for(let i=0;i<31;i++){
    const a=i*2.4,d=(.68+.64*rng(i))*h*r,from=(.11+.93*late)*d;
    const shape=s=>{const R=mix(from,d,s),F=a+.028*sin(11*s+p*3+i)+.16*(.63-s)*cos(i);return[R*cos(F),R*sin(F)]};
    ribbon(shape,(s,j)=>sin(pi*s)**.68*9*(.71+.9*rng(i+5))*(1-.61*s)*(.83+.25*rng(i+j)),
      i%3===0?'#6f000b':'#e0000c',A,24);
    ribbon(shape,s=>sin(pi*s)*3.4,'#ff1028',A*.81,25);
    const l=(.34+1.4*p)*d;
    drop(l*cos(a),l*sin(a)+28*p*p,a,3+5*rng(i),25*rng(i+14),i%3?'#ff0316':'#4b0007',A);
   }
   glow(0,0,75,69,'#fa0010',end(p,.08));return
  }
  if(id==='pearl'||id==='rise'){
   const up=id==='rise',v=up?smooth((p-.68)/.18):0;
   const y=up?68-114*out(p/.52):0;
   g.save();g.translate(0,y);g.rotate(up?-.12:.065*sin(p*8));g.scale(1-v*.81,1+v*.72);
   const shrink=up?1:1-.45*smooth((p-.49)/.15)+.25*smooth((p-.74)/.2);
   const r=(up?40:56)*out(p/.32)*shrink*(1-v*.54)*(up?end(p,.84):end(p,.965));
   sphere(p,r,5);g.restore();
   if(up){
    const jy=114*smooth((p-.86)/.14);
    spear(0,y-61+jy,14*v,y+jy-18+v*167,13,v*end(p,.96));
   }else{
    for(const [i,[x,z,rr]]of [[-68,-66,21],[69,-41,14],[-78,6,7],[42,61,9],[-8,14,5]].entries()){
     const h=smooth((p-.37-.03*i)/.25),a=p*2+i;
     g.save();g.translate(x*(1-h)+8*sin(a),z*(1-h)+6*cos(a));sphere(p,rr*(1-h)*out(p/.27),i+12);g.restore();
    }
    for(let i=0;i<14;i++){
     const a=i*2.399+p,d=115-61*smooth((p-.12)/.31);
     line(d*cos(a),d*sin(a),.81*d*cos(a),.81*d*sin(a),1.9,'#ff0e2a',B*end(p,.31));
    }
   }
   return
  }
  if(id==='spine'){
   for(const [j,[x,w,y]]of [[-61,6,-85],[26,9,-136],[66,4,-108],[-28,3,-50],[36,4,-52]].entries()){
    const k=out((p-.08*rng(j))/.14),alpha=end(p,.9);
    const h=137-(137-y)*k,u=x*.22;
    line(u,138,x,h,w*1.3,'#1c0009',alpha,.23);
    line(u,138,x,h,w,'#be0013',alpha,.28);
    line(u+1,132,x+2,h+4,w*.32,'#ff001e',alpha,.31);
    for(let k=0;k<8;k++){
     const r=6*cos(k+j*6);
     line(u+r,113+r*2,x+r*.9,h+35*rng(k),.66,'#300009',alpha)
    }
   }
   glow(0,120,97,16,'#b20011',A);
   for(let j=0;j<19;j++){
    const u=(p+rng(j))%1;
    drop(113*(rng(j+39)-.5),115-238*u,-1.4,.9+rng(j)*2,u*13,'#ed0012',sin(pi*u)*A);
   }
   return
  }
  if(id==='pool'||id==='tide'){
   const sea=id==='tide',r=(sea?231:127)*out(p/(sea?.18:.12)),alpha=end(p,sea?.77:.81);
   g.save();g.scale(1,sea?.45:.158);
   glow(0,0,r*1.22,r*1.22,'#ce0017',alpha*.78);
   const edge=(a,i)=>r*(1-.025*i+.067*sin(9*a+p*4+i*.15)+.035*sin(21*a-p*8)+.024*cos(73*a+p*11));
   for(let i=0;i<4;i++){
    const pts=Array.from({length:159},(_,j)=>{let a=tau*j/159,v=edge(a,i);return[v*cos(a),v*sin(a)]});
    poly(pts,sea?['#250007','#62000b','#570004','#6c0002'][i]:['#880009','#ef0013','#be000c','#ae0009'][i],alpha);
   }
   for(let i=0;i<(sea?136:65);i++){
    const a=i*2.4,v=.96*Math.sqrt(rng(i)),span=.12+.83*rng(i+33);
    ribbon(s=>{const z=a+(s-.5)*span+p*.7,k=edge(z,1)*v*(.98+.04*cos(14*s+i+8*p));return[k*cos(z),k*sin(z)]},
     (s,j)=>sin(pi*s)*(sea?15:11)*(.25+rng(i+j)),i%4===0?'#ff0018':'#1e0007',alpha*(.16+.23*rng(i+5)),26)
   }
   g.restore();
   if(sea)for(let j=0;j<47;j++){
    const a=j*2.4,u=(p+rng(j))%1;
    glow(r*.84*cos(a),r*.32*sin(a)-u*44,49,24,'#da0018',.25*alpha*sin(pi*u));
   }
   return
  }
  if(id==='lances'){
   for(let i=0;i<12;i++){
    const x=-235+i*42+27*sin(i*14),y=(rng(i+60)-.2)*108,u=clamp((p-rng(i)*.29)/.23);
    const k=out(u),a=sin(pi*u),delta=105*rng(i)-52,h=108+115*rng(i+112);
    const alpha=end(p,.42+.25*rng(i+35))*k;
    for(let j=0;j<7;j++){
     const offset=(rng(i*13+j)-.5)*42;
     line(x,y,x+delta+offset,y-k*h*(.6+.54*rng(j+51)),.4+1.17*rng(i+j),'#0a0008',alpha*.79*end(u,.48),.21)
    }
    line(x,y,x+delta,y-k*h,1.5+3.2*rng(i+31),'#f00015',alpha,.12);
    line(x+1,y,x+delta*.83,y-k*h*.84,2,'#fb0719',alpha,.27);
    glow(x,y,57,44,'#ff0011',a*.66);
    for(let j=0;j<8;j++){
     const w=clamp((p-.08*rng(i)-.04*rng(j))/.54);
     const dx=sin(i*3+j)*68*w,dy=sin(pi*w)*(82*rng(j+i*7)+25);
     drop(x+dx,y-dy,Math.atan2(-cos(pi*w)*64,dx),2.5,10,'#c8000a',sin(w*pi)*alpha);
    }
   }
   return;
  }
  if(id==='shower'){
   for(let i=0;i<19;i++){
    const k=clamp((p-.29*rng(i))/.67),x=rng(24+i)*532-266;
    const y=-169+337*k*k,r=114+173*rng(i);
    const f=smooth(k*3)*end(k,.83);
    line(x*1.24,y-r,x,y,(i%3===0?7:3),'#ae0010',f,.33);
    line(x*1.24,y-r,x,y,(i%3===0?3:1),'#ff0721',f,.59);
   }
  }
 }
 const render=(id,i)=>{

  const [,n,w,h]=defs[id],c=document.createElement('canvas');c.width=w;c.height=h;g=c.getContext('2d');
  g.translate(w/2,h/2);paint(id,(i+.45)/n);
  // 柔化画布边缘，避免挥刀时带出一圈矩形红光。
  g.resetTransform();g.globalAlpha=1;g.globalCompositeOperation='destination-in';
  for(const [u,v,k]of [[w,0,.11],[0,h,id==='shower'?.03:.13]]){
   const m=g.createLinearGradient(0,0,u,v);
   for(const [pos,a]of [[0,0],[.24,.1],[.48,.48],[.84,.95],[1,1]]){
    m.addColorStop(k*pos,'rgba(0,0,0,'+a+')');m.addColorStop(1-k*pos,'rgba(0,0,0,'+a+')')
   }
   g.fillStyle=m;g.fillRect(0,0,w,h)
  }
  // 血雾、刃光与碎滴越过素材矩形之前，再在椭圆边缘柔和衰减。
  if(['burst','slash','loop','cleave','bloom','spray','tide','moon'].includes(id)){
   g.save();g.translate(w/2,h/2);g.scale(w/2,h/2);
   const mask=g.createRadialGradient(0,0,.70,0,0,1.012);
   mask.addColorStop(0,'#fff');mask.addColorStop(.48,'#fffffff7');mask.addColorStop(.84,'#ffffff3f');mask.addColorStop(1,'#ffffff00');
   g.fillStyle=mask;g.fillRect(-1,-1,2,2);g.restore();
  }
  return c.toDataURL('image/png').split(',')[1];
 };
 return {render,defs};
}
