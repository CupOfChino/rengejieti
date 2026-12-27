'use strict'
// 正向朝右，屏幕坐标，地面 y=0。用同一套关节坐标生成 Spine 工程和游戏帧。
const rad=Math.PI/180, tau=2*Math.PI
const ease=x=>x*x*(3-2*x), lerp=(a,b,t)=>a+(b-a)*t
const tween=(a,b,t)=>a.map((v,i)=>lerp(v,b[i],t))
function series(keys,t){
 const i=keys.findIndex(k=>k[0]>t)
 if(i<=0)return keys[i?keys.length-1:0].slice(1)
 let a=keys[i-1],b=keys[i]
 return tween(a,b,(t-a[0])/(b[0]-a[0])).slice(1)
}
function rot(x,y,a){return [x*Math.cos(a*rad)-y*Math.sin(a*rad),y*Math.cos(a*rad)+x*Math.sin(a*rad)]}
function ground(a){return -(Math.cos(a*rad)*27.5+(a<0?-19.5:42)*Math.sin(a*rad))}
function ankle(x,a,lift=0){return [x,ground(a)-lift,a]}
function solve([x,y],[u,v],upper,lower){
 const dx=u-x,dy=v-y,d=Math.hypot(dx,dy)
 const m=Math.min(upper+lower,d),p=(m*m+upper*upper-lower*lower)/(2*m)
 const h=Math.sqrt(Math.max(0,upper*upper-p*p))
 return [x+dx*p/m+h*dy/d,y+dy*p/m-h*dx/d]
}
function stand(){
 return {hip:[0,-221],lean:0,arm:0,knife:0,hem:0,sprint:false,spread:0,
  near:[[-20,-221],[-34,-118],ankle(-44,0)],far:[[21,-215],[21,-118],ankle(23,0)]}
}
function walk(i){
 const t=i/36,a=t*tau
 const y=-218+4.1*Math.cos(2*a-.74)
 const b={hip:[0,y],lean:1.9+.7*Math.sin(a-.6),arm:-1.8-7.7*Math.cos(a-.14),
   knife:-3.2*Math.cos(a-.56),hem:0,sprint:false,spread:1}
 for(let j=0;j<2;j++){
   const f=(i+j*18)%36,s=j?1:-1
   // 前20格脚掌承重。过脚尖时踝部绕鞋尖走，回摆留足脚跟离地高度。
   const a=series([[0,-10],[3,0],[15,0],[18,12],[20,23],[23,33],[26,24],[30,5],[33,-11],[36,-10]],f)[0]
   const x=f<=20?55-5.55*f+(f>15?42-rot(42,27.5,a)[0]:0):
     series([[20,-42],[22,-42],[25,-26],[28,0],[31,33],[34,57],[36,55]],f)[0]
   const lift=f<=20?0:series([[20,0],[23,6],[26,11],[30,14],[33,8],[36,0]],f)[0]
   const foot=ankle(x+s*4,a,lift),hip=[s*13+4*Math.cos(tau*f/36),y+1]
   const softness=series([[0,.35],[4,4],[10,1.6],[17,.35],[20,2.4],[25,11],[29,10],[33,3],[36,.35]],f)[0]
   const reach=Math.hypot(foot[0]-hip[0],foot[1]-hip[1])+softness
   b[j?'far':'near']=[hip,solve(hip,foot,.518*reach,.482*reach),foot]
 }
 return b
}
// 每 12 格换一次支撑脚。舒展处停留，把交错换脚压在触地附近。
// 每行对应落脚、压身、送地、后蹬、腾空、提膝和下一次落脚前的收势。
const height=[[0,-184],[1,-174],[2,-176],[3,-185],[4,-194],[6,-198],[8,-201],[9,-200],[10,-198],[11,-193],[12,-184]]
// 格号、膝 x/y、踝 x/y、鞋面角度。接地处以鞋底重新计算踝高。
const strides=[
 [0,60,-102,36,0,0],[1,45,-90,4,0,5],[2,21,-80,-45,0,23],
 [3,-27,-92,-98,0,50],[4,-64,-111,-139,0,68],
 [5,-72,-119,-148,0,71],[7,-76,-123,-153,-52,75],[8,-72,-120,-153,-56,78],
 [9,-68,-113,-153,-64,80],[10,-56,-104,-145,-85,81],[11,-45,-94,-139,-108,84],
 [12,-29,-84,-123,-119,88],[13,-11,-76,-102,-121,91],[14,13,-82,-84,-114,90],
 [15,45,-109,-59,-108,82],[16,69,-148,-28,-110,67],
 [17,79,-166,-8,-106,55],[19,82,-174,-5,-108,52],[20,83,-173,-4,-107,52],
 [21,82,-166,-3,-101,48],[22,82,-149,9,-81,38],[23,76,-126,34,-48,14],[24,60,-102,36,0,0]]
function run(i){
 const f=i%12, y=series(height,f)[0],w=f*tau/12
 let b={hip:[0,y],sprint:true,spread:1,lean:1.65*Math.cos(w-.75),
    arm:0,knife:-7*Math.cos(w-1.15)-1.8,hem:-6+7*Math.cos(w-1.9)}
 for(let j=0;j<2;j++){
  const s=j?1:-1,k=(i+j*12)%24,[x,h,u,v,a]=series(strides,k)
  const foot=[u+s*4,v===0?ground(a):Math.min(v,ground(a)),a]
  const hip=[s*10,y+2],knee=[x+s*6,h]
  b[j?'far':'near']=[hip,knee,foot]
 }
 return b
}
function between(a,b,t){
 let p={sprint:a.sprint!==b.sprint?(t<.55?a:b).sprint:a.sprint,hip:tween(a.hip,b.hip,t)}
 for(const k of ['arm','knife','hem','spread'])p[k]=lerp(a[k],b[k],t)
 // 立姿到俯身之间换上身图，切换点两张图的头和刀保持同一条运动轨迹。
 p.lean=lerp(a.lean+(a.sprint?34:0),b.lean+(b.sprint?34:0),t)-(p.sprint?34:0)
 for(const side of ['far','near']){
   p[side]=a[side].map((q,i)=>tween(q,b[side][i],t))
   const foot=p[side][2];foot[1]=Math.min(ground(foot[2]),foot[1])
 }
 return p
}
function pose(name,i){
 if(name==='walk')return walk(i)
 if(name==='run')return run(i)
 if(name==='walk_start'||name==='walk_end'){
  let t=ease(name==='walk_start'?i/10:1-i/10),p=between(stand(),walk(0),t)
  let foot=p.near[2]
  foot[1]-=11*Math.sin(t*Math.PI)
  p.near[1][0]+=20*Math.sin(t*Math.PI)
  return p
 }
 if(name==='run_start'||name==='run_end'){
  const t=ease(name==='run_start'?i/8:1-i/8)
  let p=between(stand(),run(0),t)
  const lift=Math.sin(t*Math.PI)
  const foot=p.far[2]
  foot[0]-=39*lift;foot[1]-=6*lift
  p.far[1][0]+=11*lift
  p.near[1][0]+=21*lift
  return p
 }
 if(name==='dodge'){
   const t=series([[0,0],[1,.43],[2,.9],[3,1],[4,.86],[5,.46],[6,0]],i)[0]
   const p=stand()
   p.hip=[-39*t,-221+30*t];p.lean=-15*t;p.arm=-26*t;p.knife=-8*t
   p.near=[[-20-39*t,-221+30*t],[-34-3*t,-118+6*t],ankle(-44-42*t,0,9*Math.sin(t*Math.PI))]
   p.far=[[21-39*t,-215+30*t],[21+27*t,-118+4*t],ankle(23,-8*t)]
   return p
 }
 if(name==='down'){
   const p=stand(),t=ease(i/5)
   p.hip=[-16,-145+26*t];p.down=true;p.spread=1;p.lean=18+26*t
   p.near=[[-24+18*t,-141+23*t],[8,-24],[-92,ground(72),72]]
   p.far=[[0,-136+26*t],[91,-133+19*t],ankle(72,0)]
   return p
 }
 return stand()
}
function bones(p){
 const stack=[],[x,y]=p.hip
 function add(id,tex,x,y,a=0,sx=1,sy=1){stack.push({id,tex,x,y,a,sx,sy})}
 function mount(u,v){let [a,b]=rot(u,v,p.lean);return [x+a,y+b]}
 // 刀和远手始终在腿后，袖口随肩转动，刀身比手腕晚一些回正。
 const shoulder=mount(33,-106)
 const [u,v]=rot(15,135,p.arm+p.lean)
 const wrist=p.down?mount(46,43):p.sprint?mount(6,16):[shoulder[0]+u+1,shoulder[1]+v]
 let angle=p.sprint?6+p.knife:p.arm+p.knife+p.lean*.65
 // 落地压身时，刀尖绕手腕向前送，避免穿入地面。
 const endY=rot(123,148,angle)[1]
 if(endY+wrist[1]>-5)angle=Math.asin(Math.max(0,(-wrist[1]-5)/192.5))/rad-50.25
 add('knife','knife',...wrist,angle)
 if(!p.sprint&&!p.down)add('arm','arm',...shoulder,p.arm+p.lean)
 if(p.sprint)add('hem','hem',...mount(-43,-105),p.lean+p.hem)
 add('waist','waist',x+(p.down?15:0),y,p.sprint?12:0)
 for(const side of ['far','near']){
   const [hip,knee,foot]=p[side]
   const dir=(a,b)=>Math.atan2(a[0]-b[0],b[1]-a[1])/rad
   const len=(a,b)=>Math.hypot(a[0]-b[0],a[1]-b[1])
   const a=dir(hip,knee),b=dir(knee,foot)
   add(side+'_shoe',side==='near'&&p.spread<.34?'shoe_front':'shoe',foot[0],foot[1],foot[2])
   add(side+'_lower',side+'_lower',...knee,b,1,len(knee,foot)/96)
   add(side+'_upper',side+'_upper',...hip,a,p.sprint?1.05:1,len(hip,knee)/108)
   add(side+'_fold',side+'_fold',...knee,(a+b)/2)
 }
 add('upper',p.down?'kneel':p.sprint?'sprint':'coat',x,y,p.lean)
 return stack
}
const anims={walk:[36,30,true],walk_start:[11,30,false],walk_end:[11,30,false],run:[24,24,true],run_start:[9,24,false],run_end:[9,24,false],dodge:[7,30,false],down:[6,24,false]}
module.exports={bones,pose,anims,rad,ground}
