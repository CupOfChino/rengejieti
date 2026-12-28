'use strict'
// 以肩为轴，整片披风共用每一步的摆角。网格固定肩缝和持刀手，衔接两种姿势的后摆宽度。
// 输入是原画坐标，输出仍在原画坐标系内；液滴的挂点也用同一个函数。
const {createCanvas}=require('@napi-rs/canvas')
const {pose:atRest}=require('../idle.cjs')
const tau=2*Math.PI
const clamp=x=>Math.max(0,Math.min(1,x))
const smooth=x=>{x=clamp(x);return x*x*(3-2*x)}
function warp(state,layer,x,y){
 const {phase,wind,run,angle}=state
 // 压步后布面稍晚下沉，腾空后再扬起。布边之间不单独错开波峰。
 const beat=2*phase-(run?1.55:1.28)
 const pulse=-Math.cos(beat)+.075*Math.sin(phase-.6)
 const front=layer==='front'
 const cx=run?(front?416:316):222,cy=run?(front?154:143):172
 let weight,turn,lift=0,trail=0
 if(run){
   weight=front?smooth((y-157)/68):smooth((310-x)/89)
   // 起跑换上身时，抵消躯干过渡角度，避免拖尾扎进地面。
   const entry=angle*(1-.55*smooth((wind-.62)/.38))
   if(!front){
     // 跑姿原画比站姿多出一截后摆。换姿前后用同一段风力逐帧展开它。
     const closed=(1-wind)*smooth((306-x)/264)
     trail=-159*closed
     lift=-147*closed*smooth((413-y)/188)
   }
   turn=front?wind*(.042+.028*pulse):.155+wind*.058*pulse-entry
 }else{
   const hand=smooth((x-218)/61)*smooth((365-y)/64)
   weight=smooth((y-178)/84)*(1-hand)
   // 俯身换姿时上身已经在抬起后摆。布身稍缓一步跟过去，给近腿一侧留出离地高度。
   const crouch=state.key.startsWith('run')?1:0
   turn=.132+.054*pulse-.245*crouch
   const gust=crouch*wind*smooth((249-x)/188)
   trail=137*gust
   lift=smooth((y-219)/208)*(16+2*pulse+crouch*57*(1-wind)*smooth((x-64)/161))
   lift+=83*gust*smooth((419-y)/136)
 }
 const a=turn*weight,c=Math.cos(a),s=Math.sin(a)
 const px=cx+(x-cx)*c-(y-cy)*s-trail*weight
 const py=cy+(x-cx)*s+(y-cy)*c-lift*weight
 if(run||wind>=1)return [px,py]
 const [rx,ry]=atRest(x,y,0)
 return [rx+(px-rx)*wind,ry+(py-ry)*wind]
}
// 按顶点变形后反算三角形的原图坐标。颜色按透明度插值，避免分片边界露出白线。
const left=-84,top=-12,width=640,height=492,grid=7
function skin(source,state,layer){
 const {data,w,h}=source
 const tile=createCanvas(width,height),g=tile.getContext('2d'),pix=g.createImageData(width,height)
 const target=new Uint32Array(pix.data.buffer)
 const minX=layer==='front'?352:0,maxX=layer==='front'?465:state.run?389:308
 const minY=state.run?56:168,maxY=Math.min(h,layer==='front'?328:h)
 const cols=Math.ceil((maxX-minX)/grid)+1,rows=Math.ceil((maxY-minY)/grid)+1
 const pts=[]
 for(let j=0;j<rows;j++)for(let i=0;i<cols;i++){
   const x=minX+i*grid,y=minY+j*grid,[px,py]=warp(state,layer,x,y)
   pts.push([x,y,px-left,py-top])
 }
 function tri(a,b,c){
   const ax=a[2],ay=a[3],bx=b[2]-ax,by=b[3]-ay,cx=c[2]-ax,cy=c[3]-ay,det=bx*cy-by*cx
   if(det<=0)throw Error('披风网格发生翻折 '+[state.phase,layer,a[0],a[1],det])
   const x0=Math.max(0,Math.floor(Math.min(ax,b[2],c[2]))),x1=Math.min(width,Math.ceil(Math.max(ax,b[2],c[2])))
   const y0=Math.max(0,Math.floor(Math.min(ay,b[3],c[3]))),y1=Math.min(height,Math.ceil(Math.max(ay,b[3],c[3])))
   const step=b[0]-a[0]
   for(let j=y0;j<y1;j++)for(let i=x0;i<x1;i++){
     const x=i-ax,y=j-ay,u=(x*cy-y*cx)/det,v=(y*bx-x*by)/det
     if(u<-.00001||v<-.00001||u+v>1.00001)continue
     const sx=a[0]+u*step,sy=a[1]+v*step,ix=Math.floor(sx),iy=Math.floor(sy)
     if(ix<0||ix>=w-1||iy<0||iy>=h-1)continue
     const n=iy*w+ix,p=data[n],q=data[n+1],r=data[n+w],s=data[n+w+1]
     if(!(p|q|r|s))continue
     if(p===q&&p===r&&p===s){target[j*width+i]=p;continue}
     const rx=sx-ix,ry=sy-iy,A=(p>>>24)*(1-rx)*(1-ry),B=(q>>>24)*rx*(1-ry),C=(r>>>24)*(1-rx)*ry,D=(s>>>24)*rx*ry
     const alpha=A+B+C+D
     if(alpha<1)continue
     let val=Math.round(alpha)<<24
     for(let k=0;k<24;k+=8)val|=Math.round(((p>>k&255)*A+(q>>k&255)*B+(r>>k&255)*C+(s>>k&255)*D)/alpha)<<k
     target[j*width+i]=val
   }
 }
 for(let y=0;y<rows-1;y++)for(let x=0;x<cols-1;x++){
   const i=y*cols+x
   tri(pts[i],pts[i+1],pts[i+cols]);tri(pts[i+cols+1],pts[i+cols],pts[i+1])
 }
 g.putImageData(pix,0,0)
 return tile
}
module.exports={warp,skin,left,top,clamp,smooth,tau}
