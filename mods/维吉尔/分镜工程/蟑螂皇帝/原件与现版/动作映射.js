'use strict'
// 灰底片段首帧包含、末帧排除。顺序沿用 tools/story945/kaiser.cjs，秒数和主击取开发版技能表。
const clips=[
 [0,141,'两拳','留意两次出拳的拳风宽度、拳尖亮点和靶子的后退。'],
 [141,313,'鞭与拳','第二段落地后还有反卷。原件分段保留第 0 帧的连续地击与随后的一次鞭击。'],
 [313,449,'捕食','咬合与散落的虫群同时触发。可在图层下拉框中单独看齿光和飞虫。'],
 [449,588,'笞刑','起手挂蓄力，随后甩鞭。第二段从地面冲击起算。'],
 [796,982,'蜚蠊行军','三波虫群分别对应三段攻击。第一波在主命中前约 0.37 秒出现。'],
 [588,796,'窸窣','横扫、震地和回抽分四段对照。原表第三段有较长的空尾。'],
 [982,1153,'截除','第二段原表有四处伤害标记。按第 56 帧反拔对齐现版第二击，分段里可改选其余三处。'],
 [1519,1715,'晚宴','第二段有再咬、碎咬和甩出三处伤害标记。现版主击取再咬，后两处保留在同段。'],
 [1153,1519,'瞄准心脏','四次贯穿。第三段开头标为 ×8，末刺对应现版第 262 帧。']
]
const hitsOf=m=>m.events.filter(e=>e.kind==='hit'&&!e.muted)
const cues=m=>m.events.filter(e=>e.kind==='fx'&&e.preview&&!e.muted).map(e=>({
  id:e.preview,t:e.t,name:e.name,duration:e.duration,
  group:/Ground/.test(e.name)?'ground':/Mouse|Roach/.test(e.name)?'swarm':'blade'
}))
const moves=clips.map(([first,until,label,note],i)=>{
  const id=887451+i,points=catalog.projects[id].hits.slice()
  const plan=points.map((match,p)=>{
    const key='G1339-M'+(7+i)+'-'+(p+1),m=DB.moves[key],index=i===6&&p===1?2:0
    const evidence=m?.skills.find(s=>s.id===133901+i&&s.grade==='A')
    if(!evidence||!hitsOf(m)[index])throw Error('请核实原件 '+key)
    return {key,m,index,ref:hitsOf(m)[index].t,match,name:evidence.name}
  })
  return {id,label,role:0,points,name:plan[0].name,plan,first,until,note}
})
const shield={id:887460,label:'皇帝的盾',name:'皇帝的盾',role:2,points:[9/30,64/30],
  note:'原表 133910 使用默认防御，没有独立演出轨。现版第 9 帧抬臂，第 64 帧收势，只保留披风、脚下虫群和投影。'}
const clashes=['P-1','P-2','P-3','W-1'].map((slot,i)=>{
  const key='G1339-'+slot,m=DB.moves[key],label=i===3?'拼点胜出':'拼点 '+(i+1)
  return {id:slot,label,role:1,name:label,key,m,points:cues(m).map(e=>e.t),
    note:i===3?'原件有两次横扫和一次地击，随后进入可接续时刻。没有伤害标记。':'单独查看这条拼点轨的出手和原声。三条轨道可分别选择，无伤害标记。'}
})
function trial(s){
  const list=[],events=[]
  // 只平移触发时间，保留同段的后续特效和声音。结束时由整招时长截断。
  for(const [part,{m,match,ref}] of s.plan.entries()){
    const shift=match-ref
    for(const e of cues(m))list.push({...e,t:e.t+shift,part})
    for(const e of m.events)if(!e.muted&&e.path&&['sfx','voice'].includes(e.kind))
      events.push({...e,t:e.t+shift})
  }
  list.sort((a,b)=>a.t-b.t)
  events.sort((a,b)=>a.t-b.t)
  return {list,events,hits:s.points.map(t=>({t})),end:catalog.projects[s.id].duration}
}
function movie(s){
  return {first:s.first,last:s.until-1,events:[],end:(s.until-s.first)/30,
    hits:s.points.map(t=>({t:Math.round(30*t)/30,f:s.first+Math.round(30*t)}))}
}
