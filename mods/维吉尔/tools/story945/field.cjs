// 仅绘制常驻效果的独立透明图集，不读取或重画战场底图。
// 在维吉尔目录运行 node tools/story945/field.cjs <新图集路径>
'use strict'
const fs=require('node:fs'),path=require('node:path')
const {createCanvas}=require('../../temp/node_modules/@napi-rs/canvas')
const {sin,cos,PI,exp,hypot,atan2,pow}=Math, tau=PI*2
const target=process.argv[2]
if(!target||fs.existsSync(target))throw Error('请指定未使用的输出文件')
const canvas=createCanvas(1536,1152),g=canvas.getContext('2d')
const sat=v=>Math.max(0,Math.min(1,v))
const soft=v=>{v=sat(v);return v*v*(3-2*v)}
// 薄膜只在边缘聚色。两股血流沿球面错向移动，不把整圈做成均匀的霓虹灯。
function veil(n){
 const im=g.createImageData(256,256),d=im.data,t=n*tau/24
 for(let y=0;y<256;y++)for(let x=0;x<256;x++){
  const dx=(x-127.5)/111,dy=(y-127.5)/111,r=hypot(dx,dy)
  if(r>1.135||r<.60)continue
  const a=atan2(dy,dx),eddy=sin(5*a+t+.45*sin(2*a-t)),fine=sin(12*a-2*t+.8*eddy)
  const w=.989+.007*eddy+.003*fine+.0018*cos(31*a+t)-r
  const tide=.5+.5*cos(2*a-1.32+.39*sin(t+.5)+.31*eddy)
  const head=.5+.5*cos(a-.7-t+.28*fine)
  const rim=.028+.132*tide+.02*head+.014*fine
  const fil=exp(-pow((w-.007)/.008,2)),edge=soft((w+.004)/.012)
  const thread=exp(-pow((w-.73*rim-.008*eddy)/.008,2))*head*tide
  const pool=edge*soft(1-w/(rim+.006))*(.68+.29*tide)
  const haze=(.16+.15*tide)*exp(-Math.abs(w)*17)*soft((1.127-r)*14)*soft((r-.60)*9)
  const gleam=.5+.5*cos(3*a-2*t+eddy*.53)
  const alpha=sat(pool+haze+.36*fil+.12*thread)
  const i=(y*256+x)*4
  d[i]=104+78*tide+23*gleam+18*fil+32*thread
  d[i+1]=1+4*tide+9*fil+17*thread
  d[i+2]=11+8*tide+6*fil+12*thread
  d[i+3]=Math.round(255*alpha)
 }
 g.putImageData(im,n%6*256,Math.floor(n/6)*256)
}
const oval=(x,y,w,h,c)=>{g.fillStyle=c;g.beginPath();g.ellipse(x,y,w,h,0,0,tau);g.fill()}
function stroke(c,w,...v){
 g.strokeStyle=c;g.lineWidth=w;g.beginPath();g.moveTo(v[0],v[1])
 for(let i=2;i<v.length;i+=2)g.lineTo(v[i],v[i+1])
 g.stroke()
}
function bug(n,fly){
 g.save();g.translate((fly?6+n:n)*96+48,1072);g.lineJoin=g.lineCap='round'
 const t=tau*n/6
 if(!fly)oval(-3,4,31,12,'#03020782')
 const ink='#120b0c'
 for(const s of [-1,1]){
  for(let k=0;k<3;k++){
   const x=9-10*k,w=sin(t+PI*k)*s
   const foot=x+12-13*k+w*7,y=s*(21+2*k+3*cos(t+PI*k))
   stroke(ink,2.5,x,s*5,x+5*w,s*(11+k),foot,y,foot-5,y+s*2)
  stroke('#a26848',1.3,x,s*5,x+5*w,s*(11+k),foot,y)
  }
  stroke(ink,1.5,14,s*2,27,s*(7+2*cos(t)),42,s*(8+4*sin(t)))
 }
 oval(-4,0,23,10.8,ink);oval(14,0,6,6.5,ink)
 for(let j=0;j<6;j++)oval(-17+4*j,0,7,6.5+j*.52,j%2?'#5f3626':'#392017')
 for(const s of [-1,1]){
  g.save();g.scale(1,s);g.translate(6,-2)
  if(fly){g.rotate(.43+.84*(1+cos(t)));g.scale(1.08,.68+.33*sin(t))}
  g.beginPath();g.moveTo(2,0);g.bezierCurveTo(-1,-15,-23,-11,-34,-1)
  g.quadraticCurveTo(-25,4,2,0);g.closePath()
  g.fillStyle=fly?'#de9a68de':'#653a29';g.fill();g.lineWidth=1.7;g.strokeStyle=ink;g.stroke()
  stroke(fly?'#ffd29ddb':'#c48756',1.7,0,-4,-12,-7,-23,-5,-32,-1)
  stroke('#341d17c0',1,-4,-3,-20,-3,-28,0)
  g.restore()
 }
 oval(10,0,7.6,8.3,'#1c1112');oval(11,-2,5.5,4.7,'#67412d')
 stroke('#d3945c',1.6,9,-7,14,-5,15,-2)
 if(fly)oval(18,-2,1.6,1.3,'#ffd598')
 g.restore()
}
function trail(){
 g.save();g.translate(1152,1072)
 const glow=g.createLinearGradient(6,0,158,0)
 for(const [at,col] of [[0,'#9f473100'],[.28,'#d777457c'],[.64,'#ffa776c3'],[1,'#ffeabbff']])glow.addColorStop(at,col)
 for(let k=0;k<3;k++){
  g.globalAlpha=[.18,.65,1][k];g.fillStyle=glow
  const w=[23,11,5.6][k]
  g.beginPath();g.moveTo(5,-11);g.quadraticCurveTo(81,6-w,157,-w*.7)
  g.lineTo(157,w*.7);g.quadraticCurveTo(93,10+w,5,-11);g.fill()
 }
 g.restore()
 for(const [x,r] of [[1376,28],[1440,25]]){
  const glow=g.createRadialGradient(x,1072,0,x,1072,r)
  const colors=x===1376?['#fffacc','#ffa86c','#ee4e1800']:['#ff7d65','#ff0b18','#ac000000']
  glow.addColorStop(0,colors[0]);glow.addColorStop(.21,colors[1]);glow.addColorStop(1,colors[2])
  oval(x,1072,r,r,glow)
 }
}
for(let i=0;i<24;i++)veil(i)
for(let i=0;i<6;i++){bug(i,false);bug(i,true)}
trail()
fs.mkdirSync(path.dirname(target),{recursive:true})
fs.writeFileSync(target,canvas.toBuffer('image/png'),{flag:'wx'})
