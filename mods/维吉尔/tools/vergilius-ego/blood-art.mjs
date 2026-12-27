// 独立的透明特效序列。残像读取人物原帧和脚点，不改写人物图。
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
  lances:['血海 · 黑棘与赤枪',24,572,386],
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
  shower:['血雨 · 错落坠枪',25,572,386],
  tide:['葬礼 · 血池震荡',22,568,294],
  cleave:['终斩 · 逆卷浪锋',21,464,350],
  rush:['穿身 · 猩红掠影',10,540,162],
  veil:['蓄势 · 压暗背景',28,240,144],
  siphon:['牵血 · 引流入刃',24,302,244],
  scatter:['血球 · 碎片冲出',14,570,346]
 };
 for(const pose of ['lunge','raise','high','sink','back']){
  defs['trace-'+pose]=['血影 · '+pose,7,320,220];
 }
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
  const a=out(p/.062)*end(p,.65),r=112*(.88+.12*out(p/.078));
  const pt=(v,t)=>[22-r*v*cos(t),r*v*sin(t)];
  glow(-54,0,118,146,'#e60011',a*.79);
  glow(3,0,137,131,'#0b0005',a*.92);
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
  const enter=out(p/.18),exit=smooth((p-.47)/.55),A=end(p,.69);
  for(let i=0;i<2;i++){
   const t=out((p-i*.06)/.27),tail=smooth((p-.28-i*.08)/.59);
   const curve=s=>{
    const a=mix(-.08+i*.42,2.89+i*.34,mix(tail,t,s)),r=1-.13*i;
    return [181*r*cos(a)+i*11,-42+106*r*sin(a)+(42-19*i)*cos(a)-i*4+1.7*sin(a*9+i)];
   };
   for(const [w,c,k]of [[25,'#ff0026',.14],[11,'#ff001e',.23],[5,'#ff1026',.94],[2.9,'#ff5258',.92]])
    ribbon(curve,(s,j)=>w*sin(pi*s)**.68*(.34+.9*s)*(enter-exit)*(i?.9:1.37)*(.91+.12*rng(j)+.12*cos(s*17)),c,A*k,68);
  }
 }
 function slash(p,type){
  if(type==='moon')return arcScar(p);
  const low=type==='loop',final=type==='cleave',A=end(p,.51);
  const head=out(p/(final?.23:.28)),tail=smooth((p-.39)/.68),amount=clamp((head-tail)*3);
  // 低位绕脚、上挑和大回旋分别走扁椭圆、掠顶弧和由下至上的反扫。
  const at=(s,k=1,extra=0)=>{
   let u=mix(tail,head,s),a=low?-1.6+5.6*u:final?2.05-3.32*u:3.41+2.94*u;
   a+=extra;
   return low?[127*k*cos(a),12+51*k*sin(a)+.13*127*cos(a)]:
    final?[169*k*cos(a)-16,117*k*sin(a)+6-.13*176*cos(a)]:
          [146*k*cos(a),79*k*sin(a)+17-.19*146*cos(a)];
  };
  const wide=(low?14:final?39:23)*amount*(1-.88*smooth((p-.33)/.55));
  const width=(s,i)=>wide*Math.pow(sin(s*pi),.7)*(.46+1.02*s)*(.92+.13*rng(i+33)+.07*sin(s*21+p*7));
  for(let j=1;j<=7;j++){
   const [x,y]=at(j/8);
   glow(x*.95,y*.95,low?62:82,low?41:58,'#ff0819',A*.59*head*amount*(1-tail),-.22)
  }
  for(const [v,b,c,a]of [[.92,1.25,'#580009',.86],[1,1.14,'#bd000b',1],[1.025,1,'#f7000e',1],[1.087,.52,'#ff1016',1],[1.15,.065,'#ff4a39',.96]])
   ribbon(t=>at(t,v),(s,i)=>width(s,i)*b,c,a*A,94);
  for(let j=0;j<(low?21:49);j++){
   const radius=.73+rng(j)*.48,cut=rng(j+145)*.74,d=rng(j+183)*.22;
   ribbon(s=>at(mix(d,1-cut,s),radius+.052*sin(s*5+j+p*4),.08*sin(j)),
     (s,i)=>amount*sin(pi*s)*(.24+2.25*rng(j+31))*(.53+.74*rng(i+18*j)),radius<.86?'#1c0008':j%2?'#ff1720':'#ec0009',A*(low?.51:.78),37)
  }
  // 血滴沿刃锋切线飞出，停刀后仍独立下落。
  for(let i=0;i<54;i++){
   const u=rng(i+32),s=clamp((p-.21*u)*1.47),k=.88+rng(i)*.36;
   const [x,y]=at(u,k),[xx,yy]=at(u+.01,k),a=Math.atan2(yy-y,xx-x)+.63*sin(i);
   const d=(21+57*rng(i+91))*s;
   drop(x+cos(a)*d,y+sin(a)*d+s*s*39,a,1+5*rng(i+11),6+14*rng(i),i%5?'#ff0312':'#6d0009',sin(pi*s)*A);
  }
 }
 // 血球是会收缩的不规则血块，暗部随流动的团块翻滚。
 function sphere(p,r,seed){
  if(r<.5)return;
  const phase=p*4+seed,edge=a=>r*(1+.064*cos(3*a+phase)+.067*sin(5*a-phase)+.034*sin(9*a+p*4)+.021*cos(25*a));
  glow(0,0,r*1.92,r*1.83,'#fe0014',.72);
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
 // 换位当帧先见亮红前锋，人物到位后留下的墨线原地退去。
 function rush(p){
  const h=out(p/.22),a=end(p,.37),x=-214+449*h;
  const l=-249+323*smooth((p-.35)/.69);
  glow(x-66,0,167,72,'#ff0019',.89*a);
  glow((x+l)/2,0,(x-l)*.76,46,'#f30011',.82*a);
  for(let i=0;i<67;i++){
   const y=(rng(i+3)-.5)*96,u=mix(l,x,.49*rng(i+91)),v=x-rng(i+26)*106;
   const w=(1-Math.abs(y)/59)*(i%4?4:10),k=end(p,.05+.55*rng(i+72));
   line(u,y*.9,v,y*.74,w,i%3?'#250006':'#c60013',k*.88,.71);
   line(u+34,y,v+18,y*.67,w*.72,i%3?'#fe0014':'#ff4243',k*end(p,.15),.79);
  }
  for(let i=0;i<18;i++){
   const y=71*sin(i*13),x0=x-85-306*rng(i+27);
   drop(x0,y*p,0,1+3*rng(i),24+49*rng(i+16),'#ff0b20',a);
  }
 }
 // 血先离开地面，再向球心卷入，主体凝实后让出交叉血线的位置。
 function siphon(p){
  const alpha=smooth(p/.18)*end(p,.66);
  for(let i=0;i<17;i++){
   const u=(p*1.52+rng(i))%1,side=i%2?1:-1;
   const at=s=>{
    const k=clamp(u-(1-s)*(.19+.22*rng(i+5)));
    return [side*(1-k)*(25+90*rng(i+11)+26*sin(k*5+i)),88-161*smooth(k)];
   };
   const [x,y]=at(1),[px,py]=at(.91),a=alpha*sin(pi*u);
   glow(x,y,16,22,'#ff0012',a*.73);
   ribbon(at,s=>(.5+4*rng(i+10))*s,'#ce0010',a);
   drop(x,y,Math.atan2(y-py,x-px),2+6*rng(i),13,'#ff0819',a);
  }
 }
 function scatter(p){
  for(let i=0;i<64;i++){
   const t=clamp((p-.17*rng(i))/.81),k=1-(1-t)**3,b=i*2.399+.14*sin(i);
   const r=(.57+rng(i+1)*.86)*k,x=261*r*cos(b),y=151*r*sin(b)+32*t*t;
   const a=end(t,.28+rng(i+72)*.32),w=(i%4?3:14)*(.58+rng(i+34))*sin(pi*t)**.58;
   const angle=Math.atan2(y,x);
   glow(x,y,w*2.4,w*1.8,'#fa0011',a*.66,angle);
   const color=i%4===0?'#ff0012':i%3?'#ba000b':'#5d0006';
   // 快碎片先飞出，粗血块破成短促的碎边，避免留下等长的环形轮廓。
   const length=(15+69*rng(i+14))*sin(pi*t)**.72;
   drop(x,y,angle,w,length,color,a);
   if(i%4===0)for(let j=0;j<6;j++){
    const shift=.76*w*sin(i*17+j*7);
    drop(x-shift*sin(angle),y+shift*cos(angle),angle+.23*sin(i+j),w*.43,
      length*(.47+rng(i+j)),j%4?color:'#c6000c',a);
   }
  }
 }
 // 同一根血刺从画外沿轴线坠入地面。触地后锁住枪尖和倾角，血海只激起根部的墨刺。
 // 各列为落点 x、落点 y、露出的长度、枪尾横偏、着地帧、半宽。前排由分镜镜像。
 const stakes=[
  [-213,112,228,-28,17,4.7],[-169,96,148,-35,20,3.4],[-105,126,198,14,16,4.1],
  [-39,103,242,12,19,5.1],[47,121,177,-38,17,3.6],[125,108,237,32,20,4.8],
  [174,137,154,17,18,3.3],[222,94,211,8,16,4.6]
 ];
 function rain(frame,sea){
  for(const [i,[x,y,h,dx,impact,w]] of stakes.entries()){
   const k=clamp((frame-impact+15)/15),distance=(1-k*k)*(y+180);
   const age=frame-impact,hit=age>=0,flash=hit?clamp(1-age/3):0;
   const pulse=clamp((sea-.17-.11*rng(i))/.25);
   const light=sin(pulse*pi),alpha=smooth(k*4)*end(sea,.58+.16*rng(i+35));
   if(alpha<=0)continue;
   // 尖端触地的同一帧收掉速度拖尾。地表裂口和短促的飞溅交代入土的深度。
   if(hit){
    glow(x,y,34,8,'#180008',alpha);
    line(x-22,y,x+24,y,3.2,'#410006',alpha);
    glow(x,y,38,17,'#ff0018',alpha*(.22+.78*flash+.5*light));
    line(x-17,y,x+17,y,1.2,'#ff1021',alpha*(.61+.39*flash));
    const u=clamp(age/4);
    if(u<1)for(let j=0;j<11;j++){
     const spread=(rng(i*31+j)-.5)*92,peak=8+25*rng(i*11+j+90);
     const bx=x+spread*u,by=y-peak*4*u*(1-u);
     drop(bx,by,Math.atan2(peak*(8*u-4),spread),1.3+1.4*rng(j),8,'#f50016',alpha*(1-u));
    }
    if(pulse>0)for(let j=0;j<5;j++){
     const offset=(rng(i*13+j)-.5)*54;
     line(x,y,x+(dx+offset)*out(pulse),y-h*(.63+.46*rng(j+51))*out(pulse),
       .6+1.62*rng(i+j),'#0a0008',alpha*end(sea,.39),.19);
    }
   }
   const tipX=x+distance*dx/h,tipY=y-distance,tailX=tipX+dx,tailY=tipY-h;
   const width=w*(hit?.8+.55*flash+.28*light:1);
   glow(tipX+dx*.42,tipY-h*.42,12,h*.44,'#ff0011',alpha*(hit?.26+.49*light:.62),Math.atan2(dx,h));
   line(tailX,tailY,tipX,tipY,width*1.42,'#330006',alpha,.58);
   line(tailX,tailY,tipX,tipY,width,hit?'#c00012':'#f00013',alpha,.58);
   line(tailX,tailY,tipX,tipY,width*.48,'#ff1126',alpha,.68);
   if(hit)line(x,y,x+.23*dx,y-h*.23,width*.83,'#ff1121',alpha,.23);
  }
 }
 function paint(id,p){
  const A=end(p),B=smooth(p/.12)*A;
  if(id==='rush')return rush(p);
  if(id==='siphon')return siphon(p);
  if(id==='scatter')return scatter(p);
  if(id==='veil'){
   const v=g.createRadialGradient(0,4,8,0,4,135);
   v.addColorStop(0,'#16050aa8');v.addColorStop(.8,'#080408f3');v.addColorStop(1,'#050105');
   g.globalAlpha=smooth(p/.23)*end(p,.75);g.fillStyle=v;g.fillRect(-120,-72,240,144);
   return;
  }
  if(id==='haze')return aftercut(p);
  if(['moon','slash','loop','cleave'].includes(id))return slash(p,id);
  if(id==='wake'||id==='thrust'){
   const run=id==='wake',h=run?36:16,w=run?236:268;
   const x=w*(1.97*out(p/(run?.19:.27))-1),l=-w+2*w*smooth((p-(run?.66:.42))/(run?.54:.67));
   glow((x+l)/2,0,(x-l)*.61,h*(run?1:2.9),run?'#10000a':'#ff0011',B*(run?.68:.88));
   for(let i=0;i<(run?42:40);i++){
    const y=(rng(i)*2-1)*h,r=2+6*rng(i+65),e=mix(l,x,.65+rng(i+86)*.35);
    line(mix(l,x,rng(i+32)*.34),y,e,y*.76,r*(run?.42:.24),run||i%4?'#100006':'#ed0018',B*(.31+.52*rng(i+60)));
   }
   if(!run){
    line(l,0,x,0,16,'#270005',B,.62);
    line(l,4,x,0,1.9,'#ff172b',B,.8);
    line(l,-8,x,0,1.4,'#ff3a35',B,.74);
    for(let i=0;i<7;i++){
     let y=(i-3)*4;
     line(l,y,x,y*.11,1.3,i===2?'#ff1530':'#aa000c',B,.73)
    }
    for(let i=0;i<10;i++){
     const u=mix(l,x,(.1*i+p*.22)%1);
     const delta=13*sin(i*19+p*5);
     glow(u,delta,17,17,'#ff0b19',B);drop(u,delta,0,2+2*rng(i),8,'#ff1923',B)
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
   glow(0,0,114,57,'#ff0014',hot);glow(0,0,45,21,'#ff441d',hot);
   for(let j=0;j<5;j++){
    const y=(j-2)*7,r=(1-.13*j)*out(p/.22);
    line(-126*r,y+12,124*r,y-4,1+2*rng(j),j===2?'#ffe190':'#ff3618',A*(j===2?1:.58));
   }
   line(-67,2,66,-4,2,'#fff0aa',hot);
   line(-13,32,10,-26,2.3,'#ffb697',hot);
   for(let j=0;j<21;j++){
    const a=tau*rng(j+62),x=120*cos(a)*p,y=68*sin(a)*p;
    line(x,y,x+18*cos(a),y+6*sin(a),.7+rng(j)*.8,'#ff5251',A)
   }
   return;
  }
  if(id==='bloom'||id==='burst'){
   const big=id==='burst',r=big?105:97,h=out(p/(big?.23:.16)),late=smooth((p-.45)/.59);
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
   glow(0,0,132,128,'#ff000e',.93*end(p,.48));
   for(let i=0;i<24;i++){
    const a=i*2.4,d=(.68+.64*rng(i))*h*r,from=(.11+.93*late)*d;
    const shape=s=>{const R=mix(from,d,s),F=a+.028*sin(11*s+p*3+i)+.16*(.63-s)*cos(i);return[R*cos(F),R*sin(F)]};
    ribbon(shape,(s,j)=>sin(pi*s)**.68*13*(.71+.9*rng(i+5))*(1-.61*s)*(.83+.25*rng(i+j)),
      i%4===0?'#a3000b':'#fa000c',A,24);
    ribbon(shape,s=>sin(pi*s)*3.4,'#ff1028',A*.81,25);
    const l=(.34+1.4*p)*d;
    drop(l*cos(a),l*sin(a)+28*p*p,a,3+5*rng(i),25*rng(i+14),i%3?'#ff0316':'#4b0007',A);
   }
   glow(0,0,75,69,'#fa0010',end(p,.08));return
  }
  if(id==='pearl'||id==='rise'){
   const up=id==='rise',v=up?smooth((p-.54)/.21):0;
   // 在同一中心拉长血团并露出枪尖，坠落时不再单独从画外起笔。
   const fall=clamp((p-.72)/.28)**2;
   const y=up?68-109*out(p/.45)+131*fall:0;
   g.save();g.translate(0,y);g.rotate(up?0:.065*sin(p*8));g.scale(1-v*.81,1+v*.97);
   const shrink=up?1:1-.45*smooth((p-.49)/.15)+.25*smooth((p-.74)/.2);
   const r=(up?40:56)*out(p/(up?.21:.32))*shrink*(1-v*.31)*(up?end(p,.7):end(p,.965));
   sphere(p,r,5);g.restore();
   if(up){
    const tip=y+v*129;
    spear(0,-119,0,tip,13,v*end(p,.89));
    line(0,-110,0,tip,5.6,'#ff0011',v*end(p,.91),.65);
    glow(0,y,24,103,'#ff0012',v*end(p,.84)*.67);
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
   const sea=id==='tide',r=(sea?231:127)*out(p/(sea?.123:.12)),alpha=end(p,sea?.75:.76);
   g.save();g.scale(1,sea?.45:.158);
   glow(0,0,r*1.22,r*1.22,'#ce0017',alpha*.78);
   const edge=(a,i)=>r*(1-.025*i+.067*sin(9*a+p*4+i*.15)+.035*sin(21*a-p*8)+.024*cos(73*a+p*11));
   for(let i=0;i<4;i++){
    const pts=Array.from({length:159},(_,j)=>{let a=tau*j/159,v=edge(a,i);return[v*cos(a),v*sin(a)]});
    poly(pts,sea?['#190005','#470007','#500004','#550004'][i]:['#b4000b','#ff0013','#f4000c','#e80009'][i],alpha);
   }
   for(let i=0;i<(sea?136:65);i++){
    const a=i*2.4,v=.96*Math.sqrt(rng(i)),span=.12+.83*rng(i+33);
    ribbon(s=>{const z=a+(s-.5)*span+p*.7,k=edge(z,1)*v*(.98+.04*cos(14*s+i+8*p));return[k*cos(z),k*sin(z)]},
     (s,j)=>sin(pi*s)*(sea?15:11)*(.25+rng(i+j)),i%4===0?'#ff0018':'#1e0007',alpha*(sea?.18:.085)*(1+rng(i+5)),26)
   }
   g.restore();
   if(sea)for(let j=0;j<47;j++){
    const a=j*2.4,u=(p+rng(j))%1;
    glow(r*.84*cos(a),r*.32*sin(a)-u*44,49,24,'#da0018',.25*alpha*sin(pi*u));
   }
   return
  }
 }
 function trace(key,p,{img,table}){
  const [x,y]=table.poses['ego-'+key],scale=148/table.poses.idle[1];
  const w=img.width*scale;
  // 同一帧脚点对齐后分行消散，剪影停在起步处，拖出的细丝只延伸在身侧。
  for(let y0=0;y0<img.height;y0+=6){
   const r=rng(y0),cut=out((p-.55*r)/.65);
   g.globalAlpha=(1-cut)*(.75+.25*r);
   g.drawImage(img,0,y0,img.width,6,-x*scale+cut*38,85+(y0-y)*scale,w,6*scale+.25);
  }
  g.globalCompositeOperation='source-atop';
  g.globalAlpha=.6;g.fillStyle='#b11830';g.fillRect(-160,-110,320,220);
  g.globalCompositeOperation='source-over';
 }
 const render=(id,i,source)=>{
  const [,n,w,h]=defs[id],c=document.createElement('canvas');c.width=w;c.height=h;g=c.getContext('2d');
  const p=(i+.45)/n;
  g.translate(w/2,h/2);
  if(id==='shower')rain(i,0);
  else if(id==='lances')rain(defs.shower[1]-1,p);
  else if(id.startsWith('trace-'))trace(id.slice(6),p,source);
  else paint(id,p);
  if(id==='veil')return c.toDataURL('image/png').split(',')[1];
  // 柔化画布边缘，避免挥刀时带出一圈矩形红光。
  g.resetTransform();g.globalAlpha=1;g.globalCompositeOperation='destination-in';
  for(const [u,v,k]of [[w,0,.11],[0,h,id==='shower'||id==='lances'?.03:.13]]){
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
 // 变身只取「望血斩」的中心血团，独立控制半径，省去外圈飞入的小血块。
 function drawClot(ctx,p,radius){
  const previous=g;
  ctx.save();
  try{g=ctx;sphere(p,radius,5)}
  finally{ctx.restore();g=previous}
 }
 return {render,defs,drawClot};
}
