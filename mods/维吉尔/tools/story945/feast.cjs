// 瓦伦希娜被抬起到合颚前一直留在抓取点。巨颚及其前沿独立遮挡人物。
'use strict'
module.exports=async function feast(a,cut){
 const {g,asset,sprite,draw,box,veil,poly,stroke,glow,camera,scene,shade,streaks,sparks,impact,king,cl,lin,s,ease,mix,rand,key,TAU,sin,cos}=a
 const {bites,red,grip,open,echoes}=cut
 for(const n of [2,3,4,5,6,7,8,9,10,11,12,13,14,15,16,17,18,20,26])await asset('ke-3-'+n,'k','ke-3-'+n)
 await sprite('held',436.5,'392:270:766:250',[0,60,54,52,117,60,169,65,175,43,188,29,191,14,213,6,232,10,247,29,243,54,235,78,244,97,285,95,286,103,249,108,244,131,231,144,246,145,219,165,223,194,213,216,192,222,187,236,174,212,40,255,174,198,164,178,118,198,108,156,76,133,123,125,150,140,163,109,143,92,144,80,45,72,0,84])
 function thread(x,y,tx,ty,t){
  const pts=[]
  for(let j=0;j<=32;j++){
   let p=j/32
   pts.push(mix(x,tx,p),mix(y,ty,p)+sin(Math.PI*p)*(4*cos(8*p+t*.08)+12))
  }
  for(const [w,c] of [[11,'#10080e'],[6,'#3d2024'],[2,'#795054']])stroke(c,w,pts)
  for(let j=4;j<32;j+=3){
   const x=pts[j*2],y=pts[j*2+1],o=j%2?1:-1
   poly('#321c25',[x+9,y,x-3,y,x-10,y-12*o])
  }
 }
 function wet(t,x,y,k){
  if(t<0||t>32)return
  for(let i=0;i<42;i++){
   const a=rand(123+i)*TAU,p=lin(t,0,18+15*rand(i)),d=(45+260*rand(i+6))*k*ease(p),u=cos(a),v=sin(a)
   const xx=x+u*d,yy=y+v*d*.84+130*p*p,r=k*(3+6*rand(i+3))*(1-p)
   poly(i%3?'#830415':'#33000c',[xx,yy,xx+v*r,yy-u*r,xx-u*r*12,yy-v*r*12,xx-v*r,yy+u*r],1-p)
  }
 }
 return function shot(t){
  if(t>=red){
   const q=[...echoes,red].reduce((sum,f)=>sum+(t>=f?Math.exp(-(t-f)/5):0),0)
   box('#890e1b');glow(421,214,534,439,'#dc1824',.22+.22*q)
   shade(.34);veil('#24010a',s(t,451,479));return
  }
  const j=bites.findLastIndex(f=>t>=f-2),hit=bites[j]??-99,age=t-hit
  const next=bites[j+1]??red,remain=next-t
  const shake=age>=-2&&age<16?(16-age)*1.28:0
  const force=1-s(t,110,198)
  let z=.955+.45*force,cx=395+43*force,cy=229
  if(t<open){
   z=1.77+1.6*s(t,35,91)-2*s(t,96,open)
   cx=135+73*s(t,32,102)+226*s(t,94,open)
   cy=209-43*s(t,0,90)+56*s(t,96,open)
  }else if(t<216){
   z+=.41*s(t,198,216);cx+=102*s(t,198,216)
  }else{
   const hold=1-s(age,j===0?13:9,j===0?19:14)
   z=1.32+.62*hold+.28*s(t,270,366)+.32*s(remain,7,0)
   cx=613+38*(1-hold);cy=243+44*hold
  }
  const tilt=-.045*s(t,50,98)*(1-s(t,98,147))+(j>=0?.07*sin(age*.69)*cl(1-age/15):0)
  camera(cx,cy,z,tilt,shake,t)
  scene(t,.64);box('#140319',-500,-400,1800,1300,.38)
  const x=123,y=346,k=.414
  const victimX=653+9*sin(t*.075)+13*s(t,135,192)
  const victimY=211+44*(1-ease(lin(t,grip,grip+19)))+5*sin(.087*t)
  let pose=key(t,[[0,'idle'],[42,2],[90,3],[94,4],[98,5],[111,6],[open,7],[140,8],[154,9],[168,10]])
  const closed=j>=0&&age<(j===0?16:j===1?14:11)
  if(j>=0)pose=closed?(age<1?11:age<4?12:j===4?26:17):
   j===0?key(age,[[16,13],[19,14],[24,15],[28,16]]):j===1?18:20
  const stretch=ease(lin(t,grip-5,grip+2))
  if(stretch>0&&!closed){
   const stop=mix(x+270,victimX-42,stretch)
   thread(x+19,y-111,stop,victimY,t)
   if(t>=grip){
    const sway=.07*sin(t*.13)+.22*(1-s(t,grip,grip+17))
    draw('held',victimX,victimY,.717,190/392,73/270,sway)
    sparks(t-grip,victimX,victimY,.56,'#fad1a3',14)
    wet(t-grip,victimX,victimY,.62)
   }
  }
  king(pose,x,y,k,t)
  if(j>=0){
   wet(age,642,290,1.35)
   sparks(age,632,282,1.45,'#ffe5b6',62)
  }
  g.restore()
  shade();veil('#05020a',.84*(1-s(t,0,14))+.53*s(t,38,68)*(1-s(t,68,94)))
  if(t>=85&&t<125)streaks(t,512,219,51,.8*sin((t-85)*Math.PI/40),'#2b141c')
  if(t>=94&&t<103){
   glow(268+28*(t-94),217,321,11,'#ffd59b',.92,-.077)
   glow(268+28*(t-94),217,174,44,'#ffdda6',.53)
  }
  veil('#950619',.22*s(t,211,228)+.21*s(t,253,335)+.22*s(t,338,370))
  if(j<0)return
  if(age<0||j===4){
   const power=j===4?.41:.98
   for(let i=0;i<23;i++){
    const a=rand(i+87)*TAU,u=cos(a),v=sin(a)
    poly('#ad0818',[465,230,460+u*820-v*60,230+v*820+u*60,460+u*820+v*96,230+v*820-u*96],power)
   }
   veil('#930c16',j===4?.47:.33);return
  }
  const strikeX=420-70*sin(1.69*j)
  impact(age*1.67,strikeX,257,3.2,'#ffbe83',31)
  if(age<=11){
   streaks(age,strikeX,257,24,(1-age/12)*1.65,'#fff4d4')
   glow(strikeX,258,567,246,'#fff4d8',.83*(1-age/11)**3)
   veil('#fff1ca',age<2?.34:0)
  }
 }
}
