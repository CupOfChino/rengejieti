// 使用原始单层预制体，保留原路径、原粒子系统和步长。采集器参数强制为 E 盘。
const fs=require('node:fs'),path=require('node:path'),base='E:/lim/五人战斗特效',dest='E:/lim/师徒特效高清'
const text=f=>fs.readFileSync(path.join(base,f),'utf8').replace(/^\uFEFF/,'')
const read=f=>JSON.parse(text(f))
const moves=Object.entries(JSON.parse(text('Four/catalog.js').slice(9).trim().replace(/;$/,'' )).moves).filter(([k])=>/^(V1314|L1306)-M/.test(k))
const groups=new Map()
for(const [,m] of moves)for(const e of m.events)if(e.kind==='fx'&&!e.muted&&e.preview)
  groups.set(e.preview,Math.max(groups.get(e.preview)||0,e.duration))
if(moves.length!==35||groups.size!==23)throw Error('原版目录已变化，需要复核')
const source=read('plans/layer0b.json'),jobs=[]
if(source.bundles.some(b=>!fs.existsSync(b)))throw Error('请检查原始资源所在位置')
for(const [id,sec] of groups){
  const r=read('native/'+id+'/result.json')
  if(r.root.startsWith('BGBurn_'))continue
  const {batch,stats}=read('preview/'+id+'/verified.json')
  const plan=read('plans/'+batch+'.json')
  if(JSON.stringify(plan.bundles)!==JSON.stringify(source.bundles))throw Error('不同包 '+id)
  const j=plan.jobs.find(j=>j.id===id)
  const frames=Math.min(r.frames,Math.ceil(sec*30-1e-5)+1)
  const boxes=stats.slice(0,frames).map(b=>b[0]).filter(b=>b[2]>b[0]&&b[3]>b[1])
  const [x0,y0,x1,y1]=[0,1,2,3].map(i=>(i<2?Math.min:Math.max)(...boxes.map(b=>b[i])))
  const q=r.viewHeight/r.height
  const side=s=>Math.ceil(((s+10)*q*150+40)/8)*8
  const width=side(x1-x0),height=side(y1-y0)
  const centerX=Math.round((r.centerX+(x0+x1-r.width)*.5*q)*150)/150
  const centerY=Math.round((r.centerY-(y0+y1-r.height)*.5*q)*150)/150
  jobs.push({...j,width,height,centerX,centerY,viewHeight:height/150,frames,fps:30,steps:2,autoFit:false})
}
fs.mkdirSync(dest)
fs.writeFileSync(path.join(dest,'plan.json'),JSON.stringify({bundles:source.bundles,jobs},null,2),{flag:'wx'})
console.log(jobs.map(j=>[j.expectedName,j.width,j.height,j.frames].join(' ')).join('\n'))
