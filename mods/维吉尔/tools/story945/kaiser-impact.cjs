// 「瞄准心脏」四刺和末刺合成需要的针锋、气环、碎金与白芒。
// 同一条气浪从厚到薄断开。所有扰动按时间推进，避免逐帧重抽随机数。
'use strict'
const {mix,clamp,smooth,ease,sin,cos,tau,r,polygon,oval,light}=require('./stage.cjs')
const pi=Math.PI, white='#fffde5',peach='#ffc696'
const flutter=(v,t)=>.51*sin(5.6*v+2.1*t)+.28*sin(13.9*v-3*t)+.17*cos(28*v+4*t)+.11*sin(61*v-t)
const fade=(p,start)=>1-smooth((p-start)/(1-start))
// 用连续带状笔触描出不等宽的边。每个点给出中心、方向法线和半宽。
function band(g,color,steps,sample){
 const left=[],right=[]
 for(let i=0;i<=steps;i++){
  const [x,y,nx,ny,b]=sample(i/steps)
  left.push(x-nx*b,y-ny*b)
  right.push([x+nx*b,y+ny*b])
 }
 polygon(g,color,left.concat(right.reverse().flat()))
}
function streak(g,c,x,y,angle,length,width){
 g.save();g.translate(x,y);g.rotate(angle)
 g.beginPath();g.moveTo(-length*.68,0)
 g.quadraticCurveTo(length*.15,-width*1.7,length*.32,0)
 g.quadraticCurveTo(length*.11,width*1.7,-length*.68,0)
 g.fillStyle=c;g.fill();g.restore()
}
// 同一帧叠几十条细笔触后整体淡出，避免白芯因反复叠色滞留。
function dissolve(g,a){
 g.save();g.globalCompositeOperation='destination-in';g.globalAlpha=clamp(a)
 g.fillStyle='#fff';g.fillRect(0,0,g.canvas.width,g.canvas.height);g.restore()
}
function gradient(g,x1,x2,colors){
 const m=g.createLinearGradient(x1,0,x2,0)
 colors.forEach((c,i)=>m.addColorStop(i/(colors.length-1),c))
 return m
}
// 针锋的雾边和亮芯走同一路径。
function stream(g,p,needle){
 const reach=ease(p*(needle?4.5:4)),q=fade(p,needle?.29:.55),h=needle?58:87
 const nose=needle?257+188*reach:138+322*reach
 g.globalAlpha=q
 const back=needle?44:34
 light(g,(nose+back)*.5,h,(nose-back)*.55,needle?47:82,['#ffda9c99','#ff94584b','#ff9e5418','#ff9e5400'])
 light(g,nose*.82,h,needle?80:121,needle?36:74,['#fffbe0bb','#ffc47845','#fe823311','#fe823300'])
 for(let j=0;j<(needle?17:26);j++){
  const dir=j%2?-1:1
  const offset=dir*(needle?36:48)*(.08+.87*r(j+49))
  const x1=back+(nose-back)*(.34*r(j*3+7)+.09*p)
  const x2=nose-(needle?27:49)*r(j+11)
  const thickness=(needle?1.5:2.8)+(needle?3.1:7)*r(8+j)
  const bend=sin(j*8)*5
  const color=j%4===0?'#3c211cbe':j%3?'#ffbc8978':'#fff4c7d5'
  const plume=(s,bias)=>{
   const v=s*(1-s),taper=needle?1-s:.94-.3*s
   const z=flutter(s*2+j,p*3)
   const y=h+offset*taper+v*4*bend+z*(needle?1.8:3.4)*taper
   const b=(thickness+bias)*Math.pow(v*4,.63)*(.89+.35*z)
   return [mix(x1,x2,s),y,0,1,b]
  }
  band(g,gradient(g,x1,x2,['#ffa75900','#ffab6644','#ffd7ab55','#ffc58700']),24,s=>plume(s,6))
  band(g,gradient(g,x1,x2,['#ffe0b300',color,color,'#ffcb9400']),24,s=>plume(s,0))
 }
 // 暖色横向拖影和周围被甩散的小飞沫。
 for(let k=0;k<3;k++){
  const y=h+(k-1)*(needle?15:23),x=back+19*k
  const col=gradient(g,x,nose,['#fff5c200','#ffcf8c99','#fff5c6ef','#fffdd900'])
  band(g,col,44,s=>[mix(x,nose,s),mix(y,needle?h:y-6,s)+sin(s*7+p*9+k)*2,0,1,
    Math.pow(sin(pi*s),.46)*(needle?2.7:5.3)])
 }
 for(let k=0;k<28;k++){
  const j=(p+r(k+46))%1,d=(k%2?1:-1)*(needle?39:55)
  const x=mix(nose*.31,nose-9,j),y=h+d*(.7+r(k*3)*.49)*(needle?1-j:.91)
  g.globalAlpha=q*sin(pi*j)*.85
  streak(g,k%4?peach:white,x,y,-.003*d,6+34*r(k+3),.8+2*r(k+32))
 }
 // 收力时露出虫肢。穿刺的锋线两侧保留深色部分。
 if(needle){
  g.globalAlpha=q
  const edge=gradient(g,45,nose,['#29131100','#241617a0','#28111080','#23161700'])
  band(g,edge,33,s=>[mix(45,nose,s),h+2*sin(s*7),0,1,9*sin(pi*s)])
 }
 dissolve(g,(needle?.87:.96)*smooth(p/.17)*(1-smooth((p-.47)/.51)))
}
module.exports=function impacts(paint){
 paint('point','贯穿 · 针锋',457,116,12,30,(g,p)=>stream(g,p,true))
 // 虫臂从左朝右刺出。两道波面共用同一尖端，离尖端越远，半径和卷起的气流越大。
 // 灰底第 1224、1417 帧可见前小后大的透视，不能用两道同尺寸的拳风。
 paint('cone','虫臂 · 锥形破空',548,316,18,30,(g,p,i)=>{
  const tip=520,cy=158,spread=.372,travel=ease(p*1.8)
  const onset=ease((i+1)/4),opening=.64+.36*ease(p*3.2)
  // 细长的两翼从针尖逆向展开，中心透出虫肢。
  for(const side of [-1,1])for(let j=0;j<6;j++){
   const width=j===0?9:3.6*(.64+.46*r(j+5)),d=j===0?329:199+r(7+j)*125
   const slope=(j===0?.277:.135+.18*r(j+35))*opening
   g.globalAlpha=onset*fade(p,.37)*(j===0?.98:.66)
   band(g,gradient(g,tip-d,tip,['#ffc88400','#ffbd80bc','#fff4c0ed','#fffbde']),36,t=>{
    const x=tip-d*(1-t),v=flutter(2*t+j,3*p)
    const y=cy+side*(tip-x)*slope+v*4*(1-t)
    return [x,y,0,1,width*(1+.5*v)*sin(pi*t)**.66]
   })
  }
  for(let j=0;j<2;j++){
   const d=(j?278:166)+(j?70:54)*travel
   const radius=d*spread*opening,cx=tip-d,ry=radius,rx=.27*radius
   const opacity=ease((i+1-j)/3)*fade(p,j?.49:.41)
   if(!opacity)continue
   function rim(a){
    const z=flutter(a*1.35+j*11,p*3)
    return [cx+rx*cos(a)+z*rx*.2,cy+ry*sin(a)*(1+.045*z),z]
   }
   // 弧背在臂上断开，亮边沿着锥面向后撕散。
   for(const face of [1,-1]){
    const start=face>0?-1.57:1.57
    const edge=t=>{
     const a=start+pi*t,[x,y,z]=rim(a),k=sin(t*pi)
     const gap=face>0?.68+.32*smooth(Math.abs(y-cy)/27):smooth((Math.abs(y-cy)-9)/26)
     const torn=clamp(1-smooth((p-.38)/.58)*(.57+.51*cos(4*a+p)))
     return [x,y,z,gap*k**.44*torn]
    }
    for(let s=1;s<40;s++){
     const [x,y,z,b]=edge(s/40)
     g.globalAlpha=b*opacity*(face>0?.38:.21)
     light(g,x-4,y,rx*.88,11+3*z,['#fff5bb','#ffb46587','#ff957000'])
    }
    for(const [color,w] of [['#ffad68a9',.25],['#fff4ba',.12]]){
     g.globalAlpha=opacity*(face>0?.95:.53)
     band(g,color,77,t=>{
      const [x,y,z,b]=edge(t)
      return [x+z*4,y,1,0,(w*rx+1.2)*b*(1+.47*z)]
     })
    }
    for(let k=0;k<26;k++){
     const u=(r(k+22)+p)%1,[x,y,z,b]=edge(r(k+3))
     g.globalAlpha=b*opacity*sin(pi*u)*.86
     streak(g,k%3?peach:white,x-22*u,y+(y-cy)*.12*u,-(y-cy)/d,9+r(k+16)*19,1.6+z)
    }
   }
  }
 })
 // 轻击的黄橙火星与重击的白光分层。亮芯迅速退去，飞散物沿惯性再走几帧。
 paint('flare','命中 · 火星',244,234,13,30,(g,p)=>{
  const fadeOut=fade(p,.13),x=122,y=117
  g.globalAlpha=fadeOut
  light(g,x,y,82,73,['#ffde7f99','#ff77184a','#f44b0818','#e41b0000'])
  for(let k=0;k<98;k++){
   const a=r(77+k)*tau,u=clamp(p*(.95+.55*r(k+33)))
   const d=(18+67*r(k))*(.31+.69*ease(u*1.56)),v=1-smooth(u)
   const X=x+d*cos(a),Y=y+.87*d*sin(a)+22*u*u
   const w=1.15+2.55*r(k+26),l=9+31*r(k+20)
   g.globalAlpha=v
   streak(g,k%3?'#ba3104':'#452013',X,Y,a,l*v+8,w+1.1)
   streak(g,k%3?'#ffcf11':'#fff67b',X,Y,a,l*v,w)
  }
  g.globalAlpha=fadeOut
  light(g,x,y,45,40,['#fffda0db','#ffc71c62','#ffdc4700'])
  for(let j=0;j<9;j++)streak(g,white,x+11*cos(j*2.4),y+15*sin(j*2.4),j*2.4,23*fadeOut,1.35)
 })
 paint('burst','重击 · 碎光',364,260,16,30,(g,p)=>{
  const t=ease(p*1.27),q=fade(p,.09),x=182,y=130
  g.globalAlpha=q
  light(g,x,y,175,117,['#fffdeabb','#ffcf9473','#ffa45829','#ff9f4207','#ff9f4200'])
  for(let k=0;k<39;k++){
   const a=r(k*7+6)*tau,d=(13+91*r(k+1))*t
   const X=x+cos(a)*d,Y=y+sin(a)*.78*d
   const len=(18+71*r(k+65))*q
   g.globalAlpha=q*(.49+.51*r(k+29))
   streak(g,k%3?'#ffca8a':white,X,Y,a,len,1+5*r(k+39))
   if(k%3===0){
    const w=(1.8+5*r(k+66))*q
    polygon(g,k%2?'#fffceb':'#ffdcad',[X,Y,X+10*cos(a)-w*sin(a),Y+10*sin(a)+w*cos(a),
     X+len*cos(a),Y+.82*len*sin(a),X+10*cos(a)+w*sin(a),Y+10*sin(a)-w*cos(a)])
   }
  }
  g.globalAlpha=fade(p,.02)**2
  light(g,x,y,148,38,['#ffffff','#fffce394','#ffefb741','#ffefb700'])
  light(g,x,y,67,64,['#ffffff','#fffef0a5','#fff5c300'])
  for(let k=0;k<26;k++){
   const a=tau*r(k+31)
   oval(g,'#fffef2',x+24*cos(a),y+17*sin(a),13*r(k)+3,3+7*r(k+11),a+.23)
  }
  dissolve(g,1-smooth((p-.18)/.68))
 })
}
