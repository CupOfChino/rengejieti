// 9-45 战中录像第 4058 帧起。只给变身运镜，四招维持原有定镜。
'use strict'
const {seq,scene,write,sec,mix,clamp,smooth,ease,sin,cos,r,tau,polygon,oval,light,materials}=require('./stage.cjs')
const {baptismCue}=require('./soundtrack.cjs')
// 生成新一版时只替换本段自有序列。
for(const k of Object.keys(materials.effects))if(k.startsWith('baptism-'))delete materials.effects[k]
// 在地平线上生出有透视的水面，回收时从远处露出地面，近处残洼稍后抽空。
seq('baptism-floor','血洗 · 退潮',560,176,57,15,(g,p,i,w,h)=>{
 const t=i/15,lift=smooth((p-.44)/.53),rise=.83+.17*ease(p*8)
 const water=g.createLinearGradient(0,0,0,h)
 ;['#5b040e','#bf000c','#ef0010','#c6000e','#6f020c'].forEach((c,k)=>water.addColorStop(k/4,c))
 g.save();g.translate(280,85);g.scale((.05+.95*rise)*(1-.93*lift),(.15+.85*rise)*(1-.94*lift))
 g.translate(-280,-85)
 const edge=[]
 for(let k=0;k<276;k++){
  const a=k*tau/276,s=1+.046*sin(9*a+t)+.03*cos(17*a-t)+r(k)*.042
  edge.push(280+296*cos(a)*s,88+72*sin(a)*s)
 }
 polygon(g,water,edge)
 for(let k=0;k<240;k++){
  const y=23+145*r(k*23+46),x=280+(r(k+5)-.5)*590+sin(k+t*2)*6
  const rr=(.1+r(k*11+12))*(12+35*y/h)
  const a=.4+sin(t*3+k*2)*.24
  oval(g,k%3?'rgba(94,1,18,'+a*.49+')':'rgba(255,20,25,'+a+')',x,y,rr,(.3+r(k*7+71)*3)*(y/h+.3),.025*sin(k+4*t))
 }
 for(let k=0;k<7;k++){
  const a=((p*3.5+k/7)%1),rad=277*a
  g.lineWidth=1+1.3*r(k)
  for(let j=0;j<7;j++){
   g.beginPath();g.strokeStyle='rgba(255,64,55,'+((1-a)*.82)+')'
   g.ellipse(280,85,rad,rad*.235,0,.91*j-.14,.91*j+.06+.45*r(k+j));g.stroke()
  }
 }
 g.globalCompositeOperation='destination-in'
 let m=g.createLinearGradient(0,0,0,176)
 for(const [y,c] of [[0,0],[.14,1],[.75,1],[1,0]])m.addColorStop(y,'rgba(0,0,0,'+c+')')
 g.fillStyle=m;g.fillRect(-10,-12,w+22,h+24)
 m=g.createLinearGradient(0,0,w,0)
 for(const [x,a] of [[0,0],[.14,1],[.86,1],[1,0]])m.addColorStop(x,'rgba(0,0,0,'+a*(1-smooth((p-.89)/.11))+')')
 g.fillStyle=m;g.fillRect(-10,-12,w+22,h+24);g.restore()
})
seq('baptism-dusk','血洗 · 暗场',256,154,36,6,(g,p,i,w,h)=>{
 g.globalAlpha=(.58+.39*smooth(p*2.9))*(1-.32*smooth((p-.71)/.25))
 g.fillStyle='#0c050b';g.fillRect(0,0,w,h)
 light(g,128,98,146,85,['#670012','#2c050f','#16000900'])
 for(let k=0;k<30;k++)light(g,260*r(k*5+8),98+7*sin(i/6+k),5+10*r(k*9),36+23*r(k),['#d5101319','#c9000900'])
})
seq('baptism-lighten','血洗 · 散去暗场',256,154,20,12,(g,p,i,w,h)=>{
 g.globalAlpha=.66*(1-smooth(p));g.fillStyle='#0c050b';g.fillRect(0,0,w,h)
 light(g,128,98,146,85,['#670012','#2c050f','#16000900'])
})
// 直接在躯干中心凝成一颗血球。和「望血斩」共用血块的轮廓、流动暗斑与高光。
const {drawClot}=require('../vergilius-ego/blood-art.mjs').bloodArt()
seq('baptism-wrap','血洗 · 凝血裹身',576,576,91,30,(g,p,i)=>{
 if(!i)return
 const f=p*90,bloom=smooth(f/33),charge=smooth((f-72)/13),burst=smooth((f-84)/7)
 const radius=bloom*(102+3*sin(.32*f)-6*charge+27*burst)
 g.translate(288,288);g.scale(1.8,1.8)
 g.rotate(.08*sin(p*8)-.22*p)
 drawClot(g,p*1.77,radius)
 // 近景下最外圈红光会超出裁片，保留实体，柔化光晕边缘。
 const mask=g.createRadialGradient(0,0,120,0,0,159)
 mask.addColorStop(0,'#fff');mask.addColorStop(1,'#fff0')
 g.globalCompositeOperation='destination-in';g.fillStyle=mask;g.fillRect(-235,-235,470,470)
})
// 血海退潮时小血珠浮起，向已成形的血团汇集。
seq('baptism-beads','血洗 · 血珠回聚',640,384,76,30,(g,p,i)=>{
 g.translate(320,192)
 function bead(x,y,a,b,l,alpha){
  if(alpha<=0)return
  g.save();g.translate(x,y);g.rotate(a);g.globalAlpha=alpha
  light(g,0,0,b*4.7+l*.9,b*4.4,['#ff0811ae','#ee000969','#c2000b00'])
  if(l>0){
   const glow=g.createLinearGradient(0,0,l,0)
   glow.addColorStop(0,'#ff111b');glow.addColorStop(.58,'#f2000ce6');glow.addColorStop(1,'#d0001300')
   polygon(g,glow,[-b,-b*.43,b,-b,l,b*.08,b,b])
  }
  oval(g,'#b40011',0,0,b*1.37,b,-.12)
  oval(g,'#f70713',.2*b,-b*.11,b*1.13,b*.84,-.15)
  oval(g,'#ff675b',-b*.27,-b*.46,b*.56,b*.2,-.5)
  g.restore()
 }
 // 先悬起再分批回聚。水珠的亮头朝向球心，短光留在后面，到球面时一起没入。
 function gather(x,y,b,t,start,travel,seed){
  if(t<=0||t>=start+travel)return
  const k=clamp((t-start)/travel),pull=.18*k+.82*k*k
  const d=Math.hypot(x,y),angle=Math.atan2(y,x)+.095*sin(k*Math.PI)*sin(seed*8.9)
  const distance=mix(d,24,pull)
  const speed=(d-24)*(.18+1.64*k)/travel
  const tail=(.88+1.28*r(seed+65))*Math.min(19,speed)*smooth(k*3.5)
  const alpha=smooth(t/7)*(.85+.14*cos(t*.19+seed))*(1-smooth((pull-.84)/.16))
  bead(distance*cos(angle),distance*sin(angle),angle,b*(1+.14*k),tail,alpha)
 }
 for(let j=0;j<52;j++){
  const near=j%4===1,h=near?1.4:1,a=2.4*j+.52*r(j+7)
  const wave=j%4,arrive=29+wave*11+9*r(131+j),travel=11+6*r(j+98)
  const wait=10+14*r(19+j),t=i-arrive+travel+wait,hover=Math.min(t,wait)
  const d=(near?126+85*r(j+98):103+109*r(j+7))+(near?8:4)*sin(hover*.076+j)
  const x=d*cos(a)*1.24+6*cos(hover*.072+j),y=d*sin(a)*.79+10-22*ease(hover/wait)
  gather(x,y,(1.1+2.17*r(j+9)**2)*h,t,wait,travel,j)
 }
 for(let j=0;j<19;j++){
  const t=i-11*r(15+j),side=j%2?1:-1,wait=21+20*r(17+j)
  const x=side*(168+73*r(j+22)+10*sin(Math.min(t,wait)*.06+j))
  const y=51+24*r(j+1)-(32+26*r(j+39))*ease(t/wait)
  gather(x,y,1+4*r(j+107)**2,t,wait,15+4*r(j+23),j+63)
 }
})
// 血球从胸腹继续胀开，最厚处只盖住换姿。中心破口先露出披风，余血沿弧线飞散。
seq('baptism-open','血洗 · 破幕',512,320,23,30,(g,p,i)=>{
 g.translate(256,174)
 const split=smooth((i-6)/7),throwOut=ease((i-5)/14)
 const radius=40+12*smooth(i/4)+66*ease((i-4)/5)
 const alpha=(1-smooth((i-6)/10))*smooth(i/4)
 function edge(a,k){return 1+.055*sin(a*7+k)+.031*cos(a*17-k*2)+.05*sin(5*a-2*k)}
 function drop(x,y,w,h,a,k,c){
  const pts=[]
  for(let j=0;j<25;j++){
   const d=j*tau/25,amp=.84+.21*sin(3*d+k)+.13*cos(5*d-k)+.19*r(j+k*17)
   const u=cos(d)*w*amp,v=sin(d)*h*amp*(1-.45*cos(d))
   pts.push(x+u*cos(a)-v*sin(a),y+u*sin(a)+v*cos(a))
  }
  polygon(g,c,pts)
 }
 if(alpha>0){
  g.save()
  const outline=[]
  for(let j=0;j<236;j++){
   const a=tau*j/236,d=radius*(edge(a,p)+.052*r(j))
   outline.push(d*cos(a),d*sin(a)*.92)
  }
  g.globalAlpha=alpha
  polygon(g,'#65000d',outline)
  g.save();g.clip();g.rotate(-.22-.13*p)
  drawClot(g,1.77+.23*p,radius)
  // 随半径一起扩大的暗纹延续血球表面，避免盖在角色前的一整片纯红。
  for(let j=0;j<195;j++){
   const a=j*2.4-.17*p,d=radius*Math.sqrt(r(78+j)),w=radius*(.01+.14*r(j+39)**2)
   g.globalAlpha=alpha*(.16+.46*r(j))
   drop(d*cos(a),d*sin(a),w*1.35,w,a+1.2,j,j%4?'#58000d':'#df0014')
  }
  g.restore()
  if(i>6){
   g.globalCompositeOperation='destination-out'
   g.globalAlpha=1
   const hole=[]
   for(let j=0;j<176;j++){
    const a=tau*j/176,d=186*split*(edge(a,p+2)+.23*r(j+9))
    hole.push(d*cos(a)*1.06,d*sin(a)-14*split)
   }
   polygon(g,'#000',hole)
  }
  g.globalCompositeOperation='destination-in'
  g.globalAlpha=1-smooth((i-9)/4)
  g.fillStyle='#000';g.fillRect(-256,-174,512,320)
  g.restore()
 }
 // 抛出的厚片在边缘断成小滴，速度随离心距离衰减，向下坠落。
 for(let j=0;j<92;j++){
  const t=clamp((i-3-2*r(j+48))/16),a=j*2.4+.14*t,d=43+(28+122*r(j+9))*ease(t)
  const x=d*cos(a),y=d*sin(a)*.77+40*t*t,w=(1.1+11*r(j+7)**3)*(1-t)
  g.globalAlpha=.93*smooth(t*4.4)*(1-smooth((t-.26)/.74))
  drop(x,y,w*(1.1+1.8*r(j+51)),w,a+.55+1.24*t,j,j%4?'#a40013':'#54000d')
 }
 g.globalAlpha=.63*smooth(i/5)*(1-smooth((i-6)/15))
 light(g,0,0,139+63*throwOut,110,['#b6001775','#8f001159','#6f000a00'])
})
// 以 ego-idle 的原图下摆尖端取样。每滴先沿布边拉长，脱离后向下加速，落地留一圈小涟漪。
seq('baptism-drip','血洗 · 披风滴血',330,132,82,21,(g,p,i)=>{
 const s=148/474,t=p*116
 g.translate(165,93);g.scale(3,3)
 const tips=[[17,434],[71,421],[98,389],[149,390],[178,397],[214,401],[244,449],[289,402]]
 const drops=[[0,2],[4,6],[2,13],[1,21],[7,27],[5,35],[3,41],[0,52],[2,55],[1,61],[4,68],[7,75],[5,77],[3,85],[0,90],[2,95]]
 for(const [k,start] of drops){
  const age=t-start
  if(age<0)continue
  const [tx,ty]=tips[k],x=(tx-248)*s+31,h=(455-ty)*s
  const hold=4+k%4,fall=Math.max(0,age-hold),stretch=clamp(age/hold)
  const y=-h+stretch*3+.19*fall*fall
  if(y<0){
   const bottom=Math.min(-.2,y+1.5),top=fall>1?Math.max(-h,y-3.7):-h-1.5
   g.fillStyle='#b40011';g.beginPath();g.moveTo(x,top)
   g.bezierCurveTo(x+.97,top+2,x+2.65,bottom,x,bottom)
   g.bezierCurveTo(x-2.65,bottom,x-.97,top+2,x,top);g.fill()
   oval(g,'#f5232e',x-.31,y,.72,1.1)
  }
  const splash=age-hold-Math.sqrt(Math.max(0,h-3)/.19)
  if(splash>=0&&splash<13){
   g.save();g.globalAlpha=1-smooth(splash/13)
   oval(g,'#94000e',x,.9,1.2+3*ease(splash/7),1)
   g.lineWidth=.62;g.strokeStyle='#d50c19';g.beginPath()
   g.ellipse(x,.9,1+6*ease(splash/12),.32+1.05*ease(splash/12),0,0,tau);g.stroke()
   g.restore()
  }
 }
})
const n=273
const {board:b,fx,save}=scene('维吉里乌斯 · 绽放 E.G.O · 血之洗礼',n,'vg_high',400)
// 只排维导这句独立语音。声音表按原片波形对齐，背景音乐由战斗播放。
b.audioCues=[baptismCue(write)]
// 躯干入球后收脚，避免血团起伏时露出弓步的鞋尖。
const pose=[[46,'break'],[48,'trail'],[50,'reverse'],[86,'idle'],[148,'ego-flick-b'],[150,'ego-flick'],[156,'ego-idle']]
b.actors.left.cues=pose.map(([f,key])=>({at:sec(f),action:key==='idle'?key:'vg_'+key}))
b.steps=[[0,0],[46,0],[49,-7],[61,0],[130,0],[146,0],[148,6],[155,0],[n,0]].map(([f,x])=>({at:sec(f),x,y:0,face:1,reach:0}))
fx('baptism-dusk','血海暗场',0,206,0,129,640,{sx:2,sy:2,side:'center',back:true})
fx('baptism-lighten','返光',206,67,0,129,640,{sx:1.27,sy:1.27,side:'center',back:true})
fx('baptism-floor','满地血海 · 抽空',0,113,0,1,630,{sx:2,sy:1.65,back:true})
fx('shadow','脚下投影',0,205,0,0,153,{back:true})
fx('shadow','脚下投影 · 定身',205,68,0,0,153,{back:true})
fx('ego-haze','横切血线',45,18,0,88,462,{a:-21,turn:20,alpha:.8})
fx('baptism-beads','蓄力 · 血珠浮起与回聚',71,76,0,76,640,{sx:1.85,sy:1.85})
fx('baptism-wrap','凝血裹身',56,91,0,76,320)
fx('baptism-open','破幕 · 换装',142,23,0,129,640,{sx:2,sy:2,side:'center'})
fx('baptism-drip','披风下摆 · 滴血',156,117,-31,9,110)
// 原片先举刀近景，横切时急拉远，血团破开后再推近并停在冠冕和披风上。
const zoom=[[0,2.06,266],[30,2.23,269],[43,2.36,271],[48,2.82,274],
 [51,2.22,272],[55,.93,258],[59,.72,251],[97,.72,251],
 [135,.84,257],[150,.94,259],[170,1.04,262],[190,1.25,267],
 [213,1.85,277],[234,2.24,282],[254,2.36,285],[273,2.39,286]]
b.stage.camera={enabled:true,keys:zoom.map(([f,z,y])=>({
 at:sec(f),zoom:z,x:400*(1-z),y:240-z*y
}))}
save('维吉里乌斯变身/绽放EGO-血之洗礼')
require('./stage.cjs').finish()
