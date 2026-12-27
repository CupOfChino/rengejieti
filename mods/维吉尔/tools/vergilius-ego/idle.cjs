// 用绽放原帧制作战斗待机。运行时躯干和下摆共用一张图集。导出到新目录以便对照。
'use strict'
const {createCanvas,loadImage}=require('@napi-rs/canvas')
const fs=require('node:fs'),path=require('node:path'),assert=require('node:assert/strict')
const root=path.resolve(__dirname,'../..'),art=path.join(root,'resource/vfx/vergilius')
const out=path.resolve(process.argv[2]||'.')
const clamp=v=>Math.max(0,Math.min(1,v)),smooth=v=>(v=clamp(v),v*v*(3-2*v))
const total=82,tau=2*Math.PI,side=352,edge=192,pitch=196
function tile(i){return i<70?[2+(i%10)*pitch,2+Math.floor(i/10)*pitch]:[2+(i-70)%6*pitch,2+(7+Math.floor((i-70)/6))*pitch]}
const core=[1178,1374,527,459]
const tips=[[17,434],[71,421],[98,389],[149,390],[178,397],[214,401],[244,449],[289,402]]
const drops=[[0,2],[4,6],[2,13],[1,21],[7,27],[5,35],[3,41],[0,52],[2,55],[1,61],[4,68],[7,75],[5,77],[3,85],[0,90],[2,95]]

// 肩甲固定。沿披风纵向分八节，风从肩部向下传，外片比贴腿的内侧更松。
// 各节只旋转，弯折时收紧投影长度，末端有一次较轻的回摆。
function pose(x,y,frame){
 const u=clamp((y-184)/254), loose=smooth((302-x)/270)
 if(!u||x>=298)return [x,y]
 const falloff=smooth((298-x)/53), travel=(211-x)/220
 const dx=(x-211)/8,dy=(y-162)/8,t=tau*(frame+57)/total
 let px=211,py=162
 for(let j=0;j<8;j++){
  const f=(j+.5)/8,d=u*f
  const a=t*2-2.95*d-.94*travel+1.96
  const wind=.102*Math.sin(a)+.048*Math.sin(t-1.2*d+.58*travel+.34)+.027*Math.sin(3*t-4.9*d+1.8*travel)
  const b=wind*d*(.68+.53*loose)*falloff*smooth(u*3)
  const c=Math.cos(b),s=Math.sin(b)
  px+=dx*c-dy*s;py+=dy*c+dx*s
 }
 return [px,py]
}
function split(img){
 const c=createCanvas(527,459),g=c.getContext('2d')
 g.drawImage(img,0,0)
 const raw=g.getImageData(0,0,527,459),p=raw.data
 const cloth=new Uint32Array(527*459),base=new Uint32Array(p.buffer,p.byteOffset,cloth.length)
 // 披风掠过后腿。按原帧被遮住的裤腿走向延续暗面，保留裸露的裤脚和鞋尖。
 g.clearRect(0,0,527,459)
 g.fillStyle='#030203';g.beginPath()
 g.moveTo(153,302);g.lineTo(191,314);g.lineTo(132,434);g.lineTo(137,444);g.lineTo(69,444)
 g.lineTo(84,407);g.lineTo(103,368);g.closePath();g.fill()
 g.fillStyle='#201f1d';g.beginPath()
 g.moveTo(260,301);g.lineTo(292,325);g.lineTo(298,420);g.lineTo(287,417);g.lineTo(263,352);g.closePath();g.fill()
 const legs=g.getImageData(0,0,527,459).data,under=new Uint32Array(legs.buffer,legs.byteOffset,cloth.length)
 for(let y=178;y<459;y++)for(let x=0;x<298;x++){
  const a=y*527+x,i=4*a
  if((x>280&&y<352)||p[i]<p[i+1]*1.8+11||p[i+3]===0)continue
  cloth[a]=base[a]
  if((y>=186&&x<278)||y>=352)base[a]=under[a]
 }
 // 透过布缝露出的裤腿也必须是一整块，不能留下原来血滴形状的空洞。
 for(let i=0;i<base.length;i++)if(!base[i]&&under[i])base[i]=under[i]
 g.putImageData(raw,0,0)
 return {cloth,body:c}
}

// 在离线工具内对布片小网格采样。每个帧格四周留两像素，防止相邻帧串色。
function skin(ctx,source,frame){
 const n=44,w=n+1,d=side/n,res=384
 const nodes=[]
 for(let row=0;row<w;row++)for(let col=0;col<w;col++){
  const x=-32+col*d,y=144+row*d,[tx,ty]=pose(x,y,frame)
  nodes.push([x,y,(tx+32)*res/side,(ty-144)*res/side])
 }
 const img=ctx.createImageData(res,res),dst=new Uint32Array(img.data.buffer,img.data.byteOffset,res*res)
 function tri(a,b,c){
  const ax=a[2],ay=a[3],bx=b[2]-ax,by=b[3]-ay,cx=c[2]-ax,cy=c[3]-ay
  const det=bx*cy-cx*by
  assert(det>0,'披风网格翻折')
  const x0=Math.max(0,Math.floor(Math.min(ax,b[2],c[2]))),x1=Math.min(res,Math.ceil(Math.max(ax,b[2],c[2])))
  const y0=Math.max(0,Math.floor(Math.min(ay,b[3],c[3]))),y1=Math.min(res,Math.ceil(Math.max(ay,b[3],c[3])))
  for(let j=y0;j<y1;j++)for(let i=x0;i<x1;i++){
   const x=i+.5-ax,y=j+.5-ay,u=(x*cy-y*cx)/det,v=(y*bx-x*by)/det
   if(u<-.00001||v<-.00001||u+v>1.00001)continue
   const sx=Math.floor(a[0]+u*(b[0]-a[0])+v*(c[0]-a[0])),sy=Math.floor(a[1]+u*(b[1]-a[1])+v*(c[1]-a[1]))
   if(sx>=0&&sy<459)dst[j*res+i]=source[sy*527+sx]
  }
 }
 for(let r=0;r<n;r++)for(let b=0;b<n;b++){
  const a=r*w+b
  tri(nodes[a],nodes[a+1],nodes[a+w]);tri(nodes[a+w+1],nodes[a+w],nodes[a+1])
 }
 ctx.putImageData(img,0,0)
}
function blood(g,frame){
 g.save();g.scale(384/side,384/side);g.translate(32,-144)
 function dot(color,x,y,rx,ry){
  g.fillStyle=color;g.beginPath();g.ellipse(x,y,rx,ry,0,0,tau);g.fill()
 }
 for(const [k,start] of drops){
  const age=(frame*116/total-start+116)%116,hold=4+k%4
  if(age>34)continue
  const fall=Math.max(0,age-hold),t=frame-fall*total/116
  const [sx,sy]=pose(...tips[k],t),prev=pose(...tips[k],t-total/116)
  // 以脱离时的水平速度为初速。落地点取实际触地位置，涟漪不会跟着布边跑。
  const vx=(sx-prev[0])*.68,air=Math.sqrt(Math.max(0,455-sy-8)/.61)
  const x=sx+vx*Math.min(air,fall),y=sy+8*smooth(age/hold)+.61*fall*fall
  const hit=age-hold-air
  if(hit<0&&y<455){
   const head=fall<1?sy-5:y-11,bottom=Math.min(456,y+4)
   g.fillStyle='#b40011';g.beginPath();g.moveTo(x,head)
   g.bezierCurveTo(x+3,head+6,x+8,bottom,x,bottom)
   g.bezierCurveTo(x-8,bottom,x-3,head+6,x,head);g.fill()
   dot('#f5232e',x-.9,y,2.25,3.1)
  }else if(hit>=0&&hit<13){
   const radius=1-(1-clamp(hit/12))**3
   g.globalAlpha=1-smooth(hit/13);dot('#94000e',x,458,4+10*radius,3)
   g.strokeStyle='#d50c19';g.lineWidth=1.85;g.beginPath()
   g.ellipse(x,458,3+19*radius,1+3.4*radius,0,0,tau);g.stroke()
   g.globalAlpha=1
  }
 }
 g.restore()
}
async function build(){
 const orig=await loadImage(art+'/poses/ego-idle.png')
 assert.equal(orig.width,527);assert.equal(orig.height,459)
 const {cloth,body}=split(orig)
 const sheet=createCanvas(1960,1836),s=sheet.getContext('2d')
 const c=createCanvas(384,384),g=c.getContext('2d')
 s.drawImage(body,core[0],core[1]);s.imageSmoothingQuality='high'
 const xs=[]
 for(let i=0;i<total;i++){
  skin(g,cloth,i);blood(g,i)
  const [x,y]=tile(i)
  assert(x+edge<=core[0]||y+edge<=core[1])
  s.drawImage(c,x,y,edge,edge)
  xs.push(pose(...tips[0],i)[0])
  for(const tip of tips){
   const a=pose(...tip,i),b=pose(...tip,i+1)
   assert(Math.hypot(a[0]-b[0],a[1]-b[1])<6,'摆动跳帧')
  }
 }
 assert(Math.max(...xs)-Math.min(...xs)>18&&Math.max(...xs)-Math.min(...xs)<50)
 console.log('外沿摆幅',Math.min(...xs).toFixed(1),Math.max(...xs).toFixed(1),'首尾',xs[0],xs[81])
 fs.mkdirSync(out)
 fs.writeFileSync(path.join(out,'ego-mantle.png'),sheet.toBuffer('image/png'),{flag:'wx'})
}
if(require.main===module)build().catch(e=>{console.error(e);process.exitCode=1})
module.exports={pose,tile,core,tips}
