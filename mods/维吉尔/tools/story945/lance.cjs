// 投枪与战后停顿。用维导 skill5 的抬手、送枪动作，枪尖、金环共用同一个握点。
'use strict'
module.exports=async function lance(a,cut){
 const {g,asset,sprite,img,draw,box,veil,poly,stroke,glow,camera,scene,shade,streaks,sparks,impact,king,cl,lin,s,ease,mix,rand,key,TAU,sin,cos,canvas}=a
 const {charge,gold,aim,launch,cross,spear,burst,fallApart,emerge,tilt,fall,victory}=cut
 for(let n=1;n<=6;n++)await asset('v'+n,'v','skill5_'+n)
 await asset('crown','old','reception-victory')
 await sprite('down',394.2,'280:260:412:260',[19,232,80,194,110,151,123,140,133,99,149,93,127,80,125,54,138,29,160,16,188,14,206,32,212,64,198,80,185,91,194,132,197,181,192,210,231,219,242,233,206,240,98,232,118,194,41,238])
 await sprite('tilt',394.60,'306:266:385:254',[47,261,121,210,146,170,139,122,150,113,113,93,109,56,132,25,169,21,192,53,188,85,179,99,202,106,228,158,235,207,227,223,247,223,283,245,237,256,130,247,146,220,69,261])
 await sprite('flat',394.82,'390:154:310:386',[0,103,44,89,45,71,55,56,96,42,113,48,124,53,146,48,172,64,221,65,284,83,314,76,342,86,352,113,333,116,309,107,239,117,157,100,102,152,80,146,96,131,37,116,0,119])
 function halo(x,y,angle,k,t){
  g.save();g.translate(x,y);g.rotate(angle);g.scale(k,k)
  glow(0,0,55,55,'#ffbc36',.83)
  for(let j=-1;j<=1;j++){
   g.beginPath();g.ellipse(j*8,0,6.1+sin(.09*t+j),25+2*cos(j),0,0,TAU)
   g.strokeStyle='#ffbd2c';g.lineWidth=5;g.stroke()
   g.strokeStyle='#fffdd0';g.lineWidth=2.2;g.stroke()
  }
  g.restore()
 }
 function forming(t){
  const phase=s(t,charge,gold),rotate=s(t,aim-3,aim+2),rear=s(t,gold+10,aim+13)
  const pull=s(t,aim+10,launch),n=key(t,[[charge,1],[charge+4,2],[aim,3],[launch-2,4],[launch,5],[launch+4,6]])
  const x=412+50*phase-37*rear+126*s(t,launch-1,launch+6),y=252+64*phase-65*rear
  const k=.534+.21*phase-.09*rear+.16*pull
  const px=x+(n===2?-156:n===1?-112:-10)*k,py=y+(n===2?-86:n===1?-36:38)*k
  const angle=mix(-2.014,-2.85,rotate)+.036*sin((t-charge)*.048)
  box('#070002');glow(393,225,634,392,'#6f0307',.48*(1-s(t,536,554)))
  glow(355,207,254,254,'#9e0013',.69*(1-s(t,539,555)))
  const line=80+271*ease((t-charge)/37),shine=s(t,charge,gold-10)*(1-s(t,gold-9,gold))
  if(t<launch+3){
   g.save();g.translate(px+345*lin(t,launch-1,launch+2),py);g.rotate(angle)
   glow(3,0,427,12+81*shine,'#e4000e',shine)
   const w=2.3+5*sin(shine*1.53)
   poly('#9c0008',[-line*.78,0,1,-w,line*.8,-1.7,line,0,line*.81,2,1,w])
   poly('#ff0d18',[-line*.74,0,5,-w*.35,line,0,4,w*.54])
   for(let i=0;i<37;i++){
    const u=(rand(i+5)*2-1)*line,v=(rand(i+18)-.5)*231*(1-s(t,charge+2,gold-5))
    const off=13*sin(.11*t+i),l=32+45*rand(i+85)
    poly(i%3?'#f40613':'#8e0313',[u-l,v+off,u,v-4,u+l*.4,v,u+4,v+4],cl(shine*1.7))
   }
   if(t>=gold){
    const start=ease((t-gold+1)/7),pos=195+16*sin((t-gold)*.08)
    halo(pos,0,0,start*(.95+.14*cos(.13*t)),t)
    glow(pos,0,112,79,'#ffe879',cl(1-(t-gold)/7))
   }
   g.restore()
  }
  draw('v'+n,x,y,k)
  if(t<gold)for(let j=0;j<26;j++){
   const r=rand(j+83),p=(t*.026+rand(j))%1,x0=px+(r-.5)*(1-p)*642,y0=py+(rand(j+67)-.5)*224
   glow(x0,y0,2+r*4,6+r*27,'#f30015',shine,r-.62)
  }
  if(t>=gold-10&&t<gold){
   const p=lin(t,gold-10,gold),x0=-235+1480*p
   for(let i=0;i<15;i++){
    let xf=x0+(rand(i)-.5)*480
    poly(i%2?'#d00007':'#930005',[xf-240,-60,xf+60,540,xf+260,600],sin(p*3.14)*.63)
   }
  }
  if(t>=launch-2)glow(500,237,761,80,'#ff0006',s(t,launch-2,launch+3),.1)
 }
 function cutThrough(t){
  const p=s(t,cross,spear-3),turn=-.55+.66*ease((t-cross)/13),z=1+.18*sin(t*.21)
  box('#040003')
  if(t<cross){
   const u=lin(t,launch+2,cross)
   glow(70+980*u,240,615,342,'#f60006',1,.14)
   veil('#fb0005',1-u)
  }else{
   g.save();g.translate(328+48*p,226);g.rotate(turn);g.scale(z,z)
   glow(0,0,366,341,'#a50004',.86)
   for(let j=0;j<2;j++){
    g.rotate(Math.PI/2)
    const w=(13-7*p)*(j?1:.76)
    glow(0,0,531,39,'#f0000c',1)
    poly('#f90913',[-696,0,0,-w,682,0,0,w]);glow(0,0,128,18,'#ff6a52',.73)
   }
   g.restore()
   if(t>=spear-5)streaks(t,430,242,64,s(t,spear-5,spear),'#fc0212')
  }
 }
 function hit(t){
  const p=t-spear,q=t-burst
  const hold=s(t,spear+2,burst-8),fade=1-s(t,burst-6,burst)
  const u=p<10?cl(1-p/10):0
  box('#190005');glow(400,235,588,458,'#bc0006',.64*fade)
  camera(414+22*hold,243,1.44-.35*hold+.92*s(t,burst-11,burst-2),0,14*u,t)
  king('idle',422,365,.414,t,1,-1)
  glow(423,229,82,126,'#c70010',.58)
  sparks(p,423,225,1.56,'#ffffe0',88)
  g.restore()
  if(q<0){
   const h=221-19*s(t,burst-11,burst)
   glow(404,h,865,39,'#fc0000',fade)
   box('#fa0711',0,h-6,800,12,fade)
   box('#ff726e',0,h-1.2,800,2.4,fade)
   if(p<3)veil('#ff0605',u*.63)
  }else{
   veil('#ffdfd2',cl(1-q/4))
   if(q<4)return
   const retreat=s(q,5,25)
   veil('#360007',1)
   camera(419-17*retreat,231+15*retreat,2.63-1.63*retreat,-.055*(1-retreat),11*(1-retreat),t)
   king('idle',422+136*retreat,365-13*retreat,.414,t,1,-1)
   g.restore()
   glow(462,237,406,328,'#ed0009',.43)
   sparks(q-4,424,233,1.34,'#ff3327',72)
   for(let k=0;k<68;k++){
    const a=TAU*rand(k+12),d=(q-4)*(6+32*rand(k)),x=400+cos(a)*d,y=216+sin(a)*d*.68
    poly(k%2?'#ed0009':'#330109',[x,y,x-35*cos(a)+12*sin(a),y-35*sin(a),x-218*cos(a),y-218*sin(a)],cl(1-q/26))
   }
   glow(411,207,462,219,'#fe0011',.81*(1-retreat))
  }
 }
 // 受击后先停住，外壳自冠冕向下分散。每片保留原画纹理和独立角速度。
 const shell=img('ke-idle'),parts=[]
 for(let j=0;j<13;j++)for(let i=0;i<12;i++){
  const ox=i*56,oy=j*50,seed=19*j+i
  const [chip,c]=canvas(82,78)
  c.beginPath();c.moveTo(0,19);c.lineTo(31,0);c.lineTo(82,16);c.lineTo(59,58);c.lineTo(25,78);c.lineTo(3,65);c.closePath();c.clip()
  c.drawImage(shell,14-ox,14-oy)
  parts.push({chip,seed,x:329-ox+14,y:oy-633,delay:Math.floor(6*j+rand(seed)*29)})
 }
 function disintegrate(t,x,y,k){
  const p=t-fallApart
  if(p<0){king('idle',x,y,k,t,1,-1);return}
  g.save();g.translate(x,y);g.scale(k,k)
  for(const {chip,x:dx,y:dy,seed,delay} of parts){
   const age=Math.max(0,p-delay),d=age*(2+rand(seed)*3)
   const u=(rand(seed+82)-.5)*d*2.3,v=age*(.073*age-4.7*rand(seed+83))
   g.save();g.translate(dx-41+u,Math.min(9,dy+39+v));g.rotate((rand(seed+57)-.5)*.11*age)
   g.scale(-1,1);g.globalAlpha=1-s(age,0,51)
   g.drawImage(chip,-41,-39);g.restore()
  }
  g.restore()
  for(let i=0;i<127;i++){
   const age=p-(rand(i+4)*111),life=33+58*rand(i+22)
   if(age<0||age>=life)continue
   const u=age/life,r=rand(i+8),x1=x+(r-.5)*(137+288*u)+28*sin(i+age*.09)
   const y1=y-53-rand(i+16)*156-118*u+178*u*u
   const w=(1-u)*(3+11*rand(i+51)),h=w*sin(t*.39+i)
   const c=i%7?'#0b050c':'#692f27'
   poly(c,[x1-w,y1,x1-w*.49,y1-h,x1+3,y1-w*.44,x1+w,y1+h*.3,x1+.5*w,y1+h],.91)
   stroke('#a45a42',.7,[x1-w,y1,x1-w*.49,y1-h,x1+3,y1-w*.44],.72*(1-u))
  }
 }
 function ending(t){
  const transition=s(t,cut.return+55,fallApart+7),land=s(t,tilt-2,fall+5)
  const x=558-152*transition,y=352
  const z=1+.7*s(t,fallApart-24,fallApart+8)-.62*s(t,fallApart+20,emerge-4)+.16*s(t,emerge,tilt)-.32*s(t,fall+2,victory)
  const depth=1-s(t,emerge,emerge+42)
  camera(400+26*transition,240+32*transition+29*land,z,0,t>=fall?8*(1-s(t,fall,fall+6)):0,t)
  scene(t)
  glow(x,y,152,21,'#0a0307',.97)
  if(t>fallApart+38){
   const pool=s(t,fallApart+48,emerge+17)
   glow(x+3,y-2,107*pool,11,'#61000d',.93)
   glow(x-52*land,y-1,118*land,9,'#23010b')
   if(t<fall)draw(t<tilt?'down':'tilt',x,y,.67,.55,.91,0,s(t,emerge-58,emerge-9))
   else draw('flat',x-26,y+5,.71,.57,.89)
  }
  disintegrate(t,x,y,.394)
  if(t<emerge+27)for(let n=0;n<13;n++){
   const u=rand(n+41),lift=s(t,fallApart+5*n,emerge)
   glow(x+252*(u-.5)+78*lift*sin(n),y-23-125*lift*rand(n+33),56+24*u,34+36*lift,'#170e1a',.51*lift*depth*(1-s(t,emerge-40,emerge+19)))
  }
  if(t<emerge)glow(x,y-116,151,168,'#ae0016',.23*(1-s(t,cut.return,fallApart)))
  g.restore()
  veil('#9c0009',.84*(1-s(t,cut.return,cut.return+38)))
  veil('#05010a',.61*s(t,fallApart-26,fallApart-4)*(1-s(t,fallApart+9,fallApart+42)))
  if(t>=victory){
   const pop=ease((t-victory+1)/6),hold=1-s(t,victory+23,victory+41)
   veil('#05000a',.57*pop)
   glow(400,233,317,80,'#ffab16',.42*hold)
   draw('crown',400,244,.365+.26*(1-pop)+.028*s(t,victory+8,victory+36),.5,.5,-.045,pop*hold)
   sparks(t-victory,400,240,.86,'#ffd369',36)
   veil('#020105',1-hold)
  }
 }
 return t=>{
  if(t<launch+3)forming(t)
  else if(t<spear)cutThrough(t)
  else if(t<cut.return)hit(t)
  else ending(t)
 }
}
