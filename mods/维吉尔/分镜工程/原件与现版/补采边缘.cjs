const fs=require('node:fs'),root='E:/lim/维导特效高清',read=p=>JSON.parse(fs.readFileSync(root+'/'+p,'utf8'))
const {jobs,bundles}=read('plan.json'),dir=root+'/修边'
// 重新取完整羽化、风尾和长刺，保持摄像机原点在同一坐标系。缩减像素密度以限制单帧开销。
const retry=[]
for(const j of jobs){
  const edge=read('图层/'+j.id+'.json').edge
  if(!edge.some(Boolean))continue
  const q=j.height/j.viewHeight
  const [l,t,r,b]=edge.map((n,i)=>n>0?(j.id==='mae6d2a8769'?13:i===1?9:6.5):.8)
  const w=j.width/q+l+r,h=j.height/q+t+b
  const unit=Math.floor(Math.min(q,1810/Math.max(w,h),Math.sqrt(1970000/w/h)))
  const width=8*Math.ceil(w*unit/8),height=8*Math.ceil(h*unit/8)
  retry.push({...j,width,height,centerX:j.centerX+(r-l)/2,centerY:j.centerY+(t-b)/2,viewHeight:height/unit})
}
fs.mkdirSync(dir,{recursive:true})
fs.writeFileSync(dir+'/plan.json',JSON.stringify({jobs:retry,bundles},null,2),{flag:'wx'})
console.log(retry.length)
