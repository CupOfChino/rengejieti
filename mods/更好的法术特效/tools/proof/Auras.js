// 状态动画的共同周期为 120 帧。偏移量以角色胸腹中心为原点。
const Grades=[
 ['防御与护身','#a5ddd5',[[202,'血肉防护'],[131,'无形屏障'],[132,'拉莱耶之雾'],[125,'掩体'],[872,'幻梦境庇护'],[873,'稳固'],[1059,'石阵守护'],[1060,'石阵守护·友方']]],
 ['诅咒与减益','#ec9eb3',[[115,'邪眼术'],[128,'恐惧'],[656,'虚弱'],[113,'魅惑'],[133,'盲目'],[120,'赤印术'],[637,'失神与劫难'],[871,'苦痛'],[1030,'魂缚诅咒'],[1053,'惑心低语·负面']]],
 ['增益与锐化','#dfc695',[[112,'隐匿'],[163,'速度提升'],[337,'维瑞之印'],[134,'刀具附魔'],[692,'祝祐'],[627,'鼓舞'],[1050,'幸运'],[1054,'灵体预警'],[1052,'惑心低语·交涉']]],
 ['专属标记','#bbbeea',[[882,'吟唱状态'],[886,'灵魂出窍术'],[1055,'太阳正位'],[1056,'星辰正位'],[1057,'月亮逆位'],[1058,'高塔逆位']]]
];
const Auras=Grades.flatMap(([category,color,rows],grade)=>rows.map(([status,name])=>({
 id:2000+status,status,name,subtitle:category,grade,color,total:120,hit:44,holds:[],marks:[0,15,30,45,60,75,90,105],
 summ:status===1059?'每六层多一枚符石。切换层数，查看符石如何逐枚收起。':category+'　·　状态 '+status+'　·　两秒无缝循环'
})));
Sheet.push(...Auras);
function Aura(P,key,layers){
 const {g,f,line,beam,poly,glow,spark,brush,S,R,pos}=P,{PI,cos,sin,pow,abs}=Math;
 const tau=PI*2,t=f/120,a=t*tau,p=.5+.5*cos(a),v=.52+.34*p;
 const red='#fd4759',wine='#bf152e',ice='#b2f6ff',pale='#fbefdc',gold='#f7bd65',violet='#aa6efa',indigo='#6e39bb',blue='#659deb',dark='#0c0818',mint='#80dad4';
 g.save();g.translate(640,436);
 const seq=(n,fn)=>Array.from({length:n+1},(_,i)=>fn(i/n));
 const wave=(x,y,rx,ry,start,end,lean=0)=>seq(26,u=>{let q=start+(end-start)*u;return [x+rx*cos(q),y+ry*sin(q)+lean*cos(q)]});
 const haze=(x,y,r,k,c,w)=>glow(x,y,r,k,c,w);
 const flare=(path,c,w=1.55,b=1)=>{line(path,w+2.7,dark,b*.7);beam(path,w,c,b,10)};

 const rune=(x,y,r,c,q,b=1)=>{
   const pt=(u,v)=>[x+r*(u*cos(q)-v*sin(q)),y+r*(u*sin(q)+v*cos(q))];
   flare([pt(0,-1),pt(-.45,0),pt(0,1),pt(.45,0),pt(0,-1)],c,1.25,b);
   beam([pt(-.69,-.27),pt(.73,.27)],1.24,c,b,4);
 };
 const mist=(c,k=1,n=5)=>{
   for(let i=0;i<n;i++){
    const u=(t+i/n)%1,m=sin(PI*u),y=89+9*sin(a+i*2);
    glow(233*(u-.5),y,60,14+12*m,c,k*.36*m,.09*sin(i+a));
    const pts=seq(24,q=>[(u-.5)*189+111*(q-.5),y+5*sin(5*q+2*i+a)-13*q*q]);
    brush(pts,9+6*sin(a+3*i),c,.21*m*k,i,.06);
    brush(pts,1.3,ice,.44*k*m,i,.21);
   }
 };
 const heart=pow(Math.max(0,cos(a*2)),12)+.48*pow(Math.max(0,cos(a*2-1.4)),18);
 switch(key){
  case 202:
   for(let j of [-1,1]){
    let path=seq(26,u=>[j*(44+8*heart+11*sin(u*PI)+6*sin(u*9)),55-110*u]);
    flare(path,wine,1.55,.6+.4*heart);
    for(let i=0;i<5;i++){
     let [x,y]=path[3+4*i];
     const branch=[[x,y],[x-j*6,y-8],[x-j*8,y-6],[x-j*18,y-14]];
     brush(branch,2.6,red,.47+.5*heart,i);if(i%2)beam(branch.slice(1),.7,ice,.34+.5*heart,5);
    }
    haze(48*j,0,22,62,red,.18+.25*heart);
   }break;
  case 131:
   for(let j of [-1,1]){
     const arc=wave(0,1,103,134,j<0?2.46:-.89,j<0?4.04:.68);
     beam(arc,1.25,mint,.52+.24*p,7);
     let i=9+Math.round(7*cos(a)*j);brush(arc.slice(i,i+9),3.6,ice,.95,j,.09);spark(...arc[i+5],6,ice,v);
   }break;
  case 132:mist('#72c9b8',1,7);for(let i=0;i<4;i++){let q=(t+.25*i)%1;glow((2*(i%2)-1)*(57+16*sin(a+i)),80-q*68,12,28,mint,.31*sin(PI*q),.5)}break;
  case 125:
    for(let i=0;i<3;i++)flare([[49+8*i,72-9*i],[82+8*i,38-9*i],[82+8*i,7-9*i]],'#9eb4ca',1.8,.47+.35*cos(a+i));break;
  case 872:
   for(let j of [-1,1]){
    const q=wave(0,107,110,18,a+j*PI,a+j*PI+2.5);
    brush(q,3,mint,.65,j,.08);beam(q,.84,ice,.81,6);spark(...q[20],6.6,ice,v,.5);
   }
   haze(0,107,115,22,mint,v*.32);break;
  case 873:
   for(let j of [-1,1]){
    const x=j*62;flare([[x,58+3*p],[x,111],[x+j*8,101]],gold,1.65,v);beam([[x-12,86],[x+12,86]],1.28,pale,.88,6);
    glow(x,107,31,10,gold,.58);
   }break;
  case 1059:{
   const n=Math.max(1,Math.min(6,Math.ceil(layers/6)));
   for(let j=0;j<n;j++){
    const idx=[0,5,1,4,2,3][j],h=idx*PI/5,x=-108*cos(h),y=77+sin(h)*44+2*sin(a+idx),r=(idx-2.5)*.1;
    g.save();g.translate(x,y);g.rotate(r);
    const stone=[[-8,0],[-7,-33],[-2,-38],[7,-34],[9,-4],[3,1],[-8,0]];
    poly(stone,'#101626',.88);line(stone,1.1,'#697ea4',.84);
    beam([[-7,-33],[-2,-38],[7,-34],[7,-18]],1,blue,.56,5);
    rune(0,-19,9,'#87c0ff',0,.54+.31*cos(a-idx));g.restore();
   }break;
  }
  case 1060:mist('#799bd1',.65);for(const j of [-1,1]){rune(81*j,79+j*4*sin(a),11,ice,.32*j,v);glow(j*81,86,23,19,blue,.46)}break;
  case 115:{
   const y=-146,h=1+8*S((1+sin(a))/.14),x=5*sin(a);
   const gap=[[-26,y],[0,y-h],[26,y],[0,y+h],[-26,y]];
   poly(gap,dark,.9);line(gap,1.6,wine,.89);
   beam([[x,y-h],[x+.5,y+h]],2.4,red,.97,12);spark(x,y,h*.74,'#ff8c94',v);break;
  }
  case 128:
   for(let i=0;i<3;i++){
    const pts=seq(8,q=>[82*(q-.5)+2.7*sin(a*13+42*q+i),-145-8*i+(q===.125||q===.375||q===.625||q===.875?-5:3)+4*sin(a*11+i+47*q)]);
    flare(pts,i===1?'#d798ff':indigo,i===1?2.55:1.7,i===1?.96:.67);
   }haze(0,-149,66,24,indigo,.36);break;
  case 656:
   for(const j of [-1,1])for(let i=0;i<2;i++){
    const u=(t+.5*i+.1*j+1)%1,b=sin(PI*u),x=j*(84+4*sin(a+i*PI)),y=-34+138*u;
    haze(x,y-13,17,42,indigo,.55*b);
    flare([[x,y-42],[x,y-27]],violet,1.9,b);flare([[x,y-21],[x,y]],'#d198ff',2.5,b);
    flare([[x-10,y-12],[x,y+2],[x+10,y-12]],violet,2.5,b);
   }break;
  case 113:
   for(let i=0;i<2;i++){
    const q=wave(56,-119,26-i*9,10-i*3,(i?-a:a),(i?-a:a)+5,-10);
    beam(q,1.6,'#f5a6d9',.87,8);spark(...q[0],6,pale,v);
   }break;
  case 133:{
   const y=-94+1.6*sin(a),q=seq(30,u=>[3+64*u,y+u*u*8+2*sin(a+u*5)]);
   brush(q,12,'#0d0c11',.87,1,.48);brush(q,1.3,'#a7a9c2',.72,27,.29);
   break;
  }
  case 120:{
   const x=-72,y=-45+3*sin(a);
   for(const r of [[[-12,-5],[5,-22],[-3,12]],[[12,-17],[16,1],[-10,20]],[[2,-1],[-12,6],[17,4]]]){
    const q=r.map(([u,h])=>[x+u,y+h]);brush(q,5,wine,v,4,.61);beam(q,1,red,v,6);
   }haze(x,y,32,26,wine,.38);break;
  }
  case 637:
   for(let i=0;i<3;i++){let u=(t+i/3)%1;const q=wave(-10,-148,27*u+6,12+7*u,u*5,u*5+4.5,-9);
    brush(q,6,dark,sin(PI*u),2,.41);beam(q,1,red,sin(PI*u)*.85,5)}
   glow(-10,-148,18,17,'#160009',.99,0,false);break;
  case 871:{
   const q=[[4,-48],[14,-34],[6,-31],[18,-25],[11,-18],[24,-6]];
   haze(12,-27,37,32,wine,.51+.42*heart);
   for(let path of [q,[q[2],[-7,-33],[-14,-22]],[q[3],[30,-38],[38,-34]]]){
    flare(path,red,2.5+.87*heart,.91);beam(path,1.1,'#ffbec0',.33+.62*heart,7);
   }break;
  }
  case 1030:
   for(const j of [-1,1]){
    const u=4+3*p;flare([[12-j*33,-43-u],[12,-19],[12+j*27,6+u]],violet,1.9,v);
   }rune(12,-19,8,'#e5c9ff',0);break;
  case 1053:
   for(const j of [-1,1]){
    const path=wave(25,-53,42,16,j*a,j*a+3.1,-6);
    brush(path,4,dark,.94,1,.3);beam(path,1.21,'#f95b97',.85,7);
    poly([path[22],path[25],[path[24][0]-j*7,path[24][1]-10]],'#d8256c',v);
   }break;
  case 112:
   mist('#88bebf',1.27,6);
   // 贴着衣摆走的散影与屏障闭合的球面弧区分开。
   for(let i=0;i<5;i++){
    const u=(t+i/5)%1,j=i%2?1:-1,weight=sin(PI*u);
    const q=seq(24,k=>{
      const y=120-140*u-37*k;
      return [j*(42+20*k+18*sin(.026*y+i)+29*pow(1-u,1.5)),y+5*sin(k*5+4*i+a)];
    });
    brush(q,6.5,mint,.3*weight,i,.3);beam(q,1.6,ice,.89*weight,11);
    glow(...q[10],14,38,mint,.23*weight,.36*j);
   }break;
  case 163:
   for(let i=0;i<3;i++){
    const x=-45-9*sin(a*2+i),y=19+19*i+4*cos(a*2+i);
    const q=seq(21,u=>[x-(129-19*i)*u,y+(17+3*i)*u-7*sin(PI*u)]);
    brush(q,4.1,'#42cdce',.75,1,.09);beam(q,1.7,ice,.81,8);
    const k=Math.round(6+6*sin(a*2+i));brush(q.slice(k,k+9),2.6,pale,.92,i,.12);
   }break;
  case 337:{
   const x=75,y=-71+4*sin(a);
   const mark=seq(5,u=>[x+20*sin(2*tau*u),y-20*cos(2*tau*u)]);
   beam(mark,1.38,ice,.8,7);rune(x,y,9,blue,.3,v);spark(...mark[Math.floor(t*5)],7,pale,v);break;
  }
  case 134:{
   const angle=seq(24,q=>[60+81*q,-20-83*q-7*sin(PI*q)]);
   beam(angle,1.55,blue,.84,12);const i=Math.round(9+9*sin(a));brush(angle.slice(i,i+7),3.3,ice,.97,41,.13);
   spark(...angle[i+3],8,ice,.9,.4);break;
  }
  case 692:
   for(let i=0;i<2;i++){let q=wave(1,-142,39-i*9,8-i*2,a+i*PI,a+i*PI+3.9,-6);beam(q,1.55,gold,.94,7);spark(...q[25],6,pale,.8)}
   glow(0,-138,43,18,gold,v*.48);break;
  case 627:
   for(let i=0;i<7;i++){
    const u=(t+i/7)%1,c=sin(u*PI),j=i%2?1:-1;
    const path=seq(21,q=>[j*(39+(i%3)*21+11*sin(5*u+q+2*i)),106-143*u-52*q]);
    haze(...path[12],16,48,gold,c*.52);
    brush(path,3.2,gold,c*.91,11,.04);beam(path,1.2,pale,c*.83,6);spark(...path[21],9,gold,c);
   }break;
  case 1050:
   for(let i=0;i<3;i++){
    const u=a+tau*i/3;const x=-65+cos(u)*19,y=-97+sin(u)*20;
    spark(x,y,7+p*5,gold,.85,u*.5);haze(x,y,14,13,'#ffd070',.4);
   }break;
  case 1054:{
   const x=76+10*sin(a),y=-104+6*cos(a);
   for(let i=0;i<2;i++){
    const u=(t+.5*i)%1;
    beam([[x+5,y-23*u],[x+5+44*u,y],[x+5,y+23*u]],1.35,ice,.83*sin(PI*u),6);
   }spark(x,y,12,mint,.98);break;
  }
  case 1052:
   for(let j=0;j<3;j++){
    const u=(t+j/3)%1,k=sin(PI*u),x=41+88*u,y=-67-17*sin(PI*u)+10*cos(a+j*2*PI/3);
    const q=seq(21,h=>[x-28*h,y+9*sin(h*5+u*4)+10*h]);
    brush(q,4,'#b271dc',k*.8,j,.11);beam(q,1.45,'#ffc7fa',k*.88,9);
    rune(x,y,10,'#f8bffa',.3,k);haze(x,y,22,22,'#e498ea',.45*k);
   }break;
  case 882:
   for(let j=0;j<3;j++){
    const q=seq(46,h=>[h*142-71,72+7*j+9*sin(a+6*h+j*.36)]);
    beam(q,1.15,'#d7ba62',.83,6);
   }
   rune(0,78+4*cos(a),18,pale,.34,.91);break;
  case 886:
   for(let j=0;j<2;j++){
    const q=seq(36,u=>[-70-37*sin(u*PI)+j*9,-121+u*190+j*7+6*sin(a)]);
    beam(q,1.45,ice,v*.71,8);glow(-88,-37,34,108,blue,v*.34);
    const i=8+Math.round(7*sin(a+j));brush(q.slice(i,i+15),3.5,ice,.8,j,.24);
   }break;
  default:{
   if(key<1055||key>1058)throw Error('未绘制状态 '+key);
   g.translate(-82,-65+3.5*sin(a));g.rotate(-.11+.05*sin(a));
   const q=[[-18,-33],[18,-33],[22,-29],[22,29],[18,33],[-18,33],[-22,29],[-22,-29],[-18,-33]];
   const col=['#f6bf5c','#91eaff','#cab7fb','#fe6968'][key-1055];
   poly(q,'#100d1c',.91);beam(q,1.22,'#d6aa69',.85,6);glow(0,0,23,31,col,.18+.09*p);
   for(const j of [-1,1]){line([[-17,j*24],[-4,j*27],[0,j*24],[4,j*27],[17,j*24]],.88,gold,.86);spark(0,j*27,3.6,pale,v)}
   TarotEmblem(P,key,0,0,20,.98,null,4*sin(a));break;
  }
 }
 g.restore();
}
