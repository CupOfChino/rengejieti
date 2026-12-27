// 扩宽火星与远端血线，保留上轮的每单位像素数。
const fs=require('node:fs'),root='E:/lim/维导特效高清',dir=root+'/终采'
const {bundles,jobs}=JSON.parse(fs.readFileSync(root+'/修边/plan.json','utf8'))
const plan=[]
for(const j of jobs){
  const [left,top,right,bottom]=JSON.parse(fs.readFileSync(root+'/修边/图层/'+j.id+'.json','utf8')).edge
  if(!left&&!right)continue
  const q=j.height/j.viewHeight,extra=left?1728:1024
  plan.push({...j,width:j.width+extra,centerX:j.centerX+(left?-1:1)*extra/2/q})
}
fs.mkdirSync(dir,{recursive:true})
fs.writeFileSync(dir+'/plan.json',JSON.stringify({jobs:plan,bundles},null,2),{flag:'wx'})
console.log(plan.map(j=>j.id).join(', '))
