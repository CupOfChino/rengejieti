'use strict'
// 角色朝右，地面原点在两脚之间。与调查员共用两段腿骨和换脚时序。
const {pose,bones,ground,rad}=require('../../investigator/motion.cjs')
const {warp,tau,smooth,clamp}=require('./cloth.cjs')
const mix=(a,b,t)=>a+(b-a)*t
const clips={
 walk:{count:36,fps:30,loop:true,speed:166.5},
 run:{count:24,fps:24,loop:true,speed:472}
}
for(const key of ['walk','run'])for(const end of ['start','end'])
 clips[key+'_'+end]={...clips[key],count:key==='walk'?11:9,loop:false}
function state(key,i){
 const {count,loop}=clips[key],dash=key.startsWith('run'),n=dash?24:36
 const time=loop?i:clamp(i/(count-1))*(count-1)
 const t=loop?1:smooth(key.endsWith('start')?time/(count-1):1-time/(count-1))
 const f=loop?((i%n)+n)%n:0,phase=tau*(loop?f:time-(key.endsWith('start')?count-1:0))/n
 const p=pose(dash?'run':'walk',f),run=dash&&t>=.56
 let lean=dash?p.lean*1.25:p.lean*.77
 let lift=0
 if(!loop){
   // 变身后的原地站距比常态大。脚先抬起再向中间收拢，切换上身时保持头和腰的行进方向。
   const base={near:[[25,-209],[68,-119],[100,ground(0),0]],far:[[-30,-209],[-70,-115],[-116,ground(0),0]]}
   lift=Math.sin(t*Math.PI)
   for(const side of ['near','far']){
     p[side]=p[side].map((q,i)=>q.map((v,j)=>mix(base[side][i][j],v,t)))
     p[side][1][0]+=(side==='near'?13:17)*lift
     // 后脚离地时前脚掌仍踩在地面上。
     p[side][2][1]=ground(p[side][2][2])-(side==='near'?0:Math.max(0,ground(p[side][2][2])-p[side][2][1])+13*lift)
     p[side][2][1]=Math.min(p[side][2][1],ground(p[side][2][2]))
   }
   p.hip[1]=mix(-212,p.hip[1],t)
   p.sprint=run
   lean=lean*t+(dash?(t-(run?1:0))*31:0)
 }
 const y=p.hip[1]*.976
 const x=-28*(1-t),wind=t
 const angle=lean*rad,cos=Math.cos(angle),sin=Math.sin(angle)
 const origin=run?[345,234]:[220,246]
 const put=([u,v])=>[x+(u-origin[0])*cos-(v-origin[1])*sin,y+(u-origin[0])*sin+(v-origin[1])*cos]
 const legs=bones(p).filter(b=>b.id==='waist'||b.id.startsWith('near_')||b.id.startsWith('far_'))
 for(const b of legs)b.x+=x
 return {key,i,x,y,run,phase,wind,lean,angle,origin,put,legs}
}
function tip(parts,state,index){
 const part=state.run?parts.run:parts.idle
 const [x,y,layer]=part.tips[index]
 return state.put(warp(state,layer,x,y))
}
// 一轮内不同血穗错开放出水滴，节奏不左右镜像。离开后只保留部分惯性和重力。
// 地面涟漪按推荐移动速度反向位移。程序内使用同一套轴心镜像，朝左也能落在身后。
const drops={
 walk:[[0,1],[4,4],[2,11],[1,16],[6,20],[3,25],[0,29],[5,34]],
 run:[[2,0],[6,3],[3,6],[0,9],[4,14],[7,17],[5,20],[2,22]]
}
function bead(g,x,y,rx,ry,color,angle=0){
 g.fillStyle=color;g.beginPath();g.ellipse(x,y,rx,ry,angle,0,tau);g.fill()
}
function blood(g,parts,s,mount=s){
 const key=s.key,clip=clips[key],run=s.run
 if(!clip.loop){
   if(s.wind<=.14)return
   g.save();g.globalAlpha=smooth((s.wind-.14)/.86)
   const start=key.endsWith('_start')
   const t=start?s.i-clip.count+1:s.i
   blood(g,parts,state(run?'run':'walk',t),s)
   g.restore();return
 }
 const {count,fps,speed}=clip,spd=speed/fps
 for(const [k,start] of drops[key]){
   const age=(s.i-start+count*2)%count
   const wait=run?2:3,fall=age-wait
   if(age>wait+(run?15:19))continue
   if(fall<=0){
     const [x,y]=tip(parts,mount,k),t=(age+1)/(wait+1)
     g.fillStyle='#b10b15';g.beginPath();g.moveTo(x-3.7*t,y-4);g.lineTo(x+3.8*t,y-4)
     g.lineTo(x+2*t,y+8*t);g.lineTo(x-2*t,y+8*t);g.fill()
     bead(g,x,y+8*t,4.8*t,5.8*t,'#c61117');bead(g,x-.8,y+8*t,2*t,3*t,'#f32d36')
     continue
   }
   const release=state(key,start+wait),prev=state(key,start+wait-1)
   const [a,b]=tip(parts,release,k),[u,v]=tip(parts,prev,k)
   const vx=(a-u)*.38-spd*(run?.53:.56),vy=Math.max(1,(b-v)*.32+1.8)
   const accel=1330/(fps*fps),time=(Math.sqrt(vy*vy+4*accel*Math.max(0,-b-8))-vy)/(2*accel)
   if(fall<time){
      const y=b+8+vy*fall+accel*fall*fall,x=a+vx*fall,angle=Math.atan2(-vx,vy+2*accel*fall)
      g.save();g.translate(x,y);g.rotate(angle)
      const tail=Math.min(17,7+fall*1.35)
      g.beginPath();g.moveTo(0,-tail);g.bezierCurveTo(-1,-6,-9,2,-1,4);g.bezierCurveTo(7,5,4,-4,0,-tail)
      g.fillStyle='#ab0711';g.fill();bead(g,.5,-1,2.35,3.8,'#ee222d')
      if(fall>=3)bead(g,1,-tail-4,1.65,2.6,'#c60c17')
      g.restore()
   }else{
      const hit=fall-time,t=hit/(run?4.5:7)
      if(t>=1)continue
      const x=a+vx*time-spd*hit,r=4+(1-(1-t)**3)*15
      g.save();g.globalAlpha*=1-smooth(t)
      bead(g,x,.6,r*.64,2.4,'#950312')
      g.beginPath();g.ellipse(x,0,r,2+2*t,0,0,tau);g.strokeStyle='#cd101e';g.lineWidth=1.8;g.stroke()
      for(let j of [-1,1])bead(g,x+j*r*.72,-(j===1?7:11)*Math.sin(t*Math.PI),2-t,2.7-t,'#b50711',j*.5)
      g.restore()
   }
 }
}
module.exports={clips,state,tip,blood}
