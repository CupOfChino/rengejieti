'use strict'
// points 一律来自本机实战表。原表编号候选与按姿势试挂分开保存，绝不反写技能。
const guideRows=[
 ['烧灼穿刺',7,[[8,1],[8,2],[8,3]],[1797,1855,1805,1815,1830],
 '实录与现版都是两次挥刃后突刺。按姿势试挂借用 S2，同号 S1 的中段则有连续留刃。'],
 ['灼热切割',8,null,[1867,1950,1876,1886,1901],
 '看前两道圆弧如何交接，以及第三击的长光是否对准短刀。'],
 ['追随流向',9,null,[1953,2083,1963,1991,2025],
 '留意穿身后踢击的朝向。两侧人物和目标共用现版的移动与击退。'],
 ['我将开拓道路',10,null,[2088,2186,2096,2106,2121,2169],
 '原件分四段。现版只结算三击，第 77 帧回身收尾。第四个对照点只对动作。'],
 ['闭嘴',11,null,[2189,2360,2195,2225,2251,2286],
 '看第四击踢中后的停顿。现版第 94 帧命中，第 107 帧目标才开始飞出。'],
 ['内出血',7,[[9,1],[7,1],[9,3]],[2437,2549,2450,2474,2515],
 '按实录的穿身、血枪、月牙匹配。末击用 S3 第 3 段的离刃血波，同号 S1 的收尾没有这一层。'],
 ['望血斩',9,[[10,1,3],[10,2,0,170],[10,3]],[2560,2763,2597,2693,2714],
 '按姿势取 S4 的聚血与爆散。试挂把血球炸开的第 170 帧对到第二击，原件第 139 帧的连击事件仍可单看。'],
 ['溺死于血中',10,[[7,1],[7,2],[7,3]],[2803,2898,2819,2830,2869],
 '看中段刀留在目标身上的连刺。按姿势取 S1，按同号查询则会看到 S4 的聚血特效。'],
 ['为死去的血魔举办的葬礼',11,[[11,4],[11,1],[11,2],[11,3],[11,5]],[3012,3222,3033,3051,3065,3154,3192],
 '实录从铺血起斩到血雨再到终斩。试挂顺序为原表的 4、1、2、3、5 段。原表第 3 段的 ×8 是一次连击标记。']
]
const hitsOf=m=>m.events.filter(e=>e.kind==='hit'&&!e.muted)
const shortName=n=>n.replace(/^FX_PC_Vergilius_(?:EGO_)?/,'')
const skills=guideRows.map(([name,slot,pose,film,note],i)=>{
  const id=887401+i,role=+(i>=5),p=catalog.projects[id]
  const points=p.hits.slice()
  if(id===887404)points.push(77/30)
  const direct=points.map((_,k)=>[slot,k+1])
  return {name,id,role,note,slot,points,direct,pose:pose||direct,film}
})
function moveKey(s,[slot,n]){return 'A400012'+(s.role?'E':'')+'-M'+slot+'-'+n}
function guidePlan(s,how){
  let parts=how==='book'?s.direct:s.pose
  return parts.map((spec,i)=>{
    const key=moveKey(s,spec),m=DB.moves[key],idx=spec[2]||0,hit=hitsOf(m)[idx]
    const ref=spec[3]!==undefined?spec[3]/60:hit.t
    return {key,m,idx,ref,match:s.points[i]}
  })
}
function cues(m){
  return m.events.filter(e=>e.kind==='fx'&&!e.muted&&e.preview).map(e=>({
    id:e.preview,t:e.t,duration:e.duration,name:shortName(e.name),
    group:/Blood|SKL|SwordWave/.test(e.name)?'blood':/Spark|Piercing|Kick/.test(e.name)?'strike':'blade'
  }))
}
function tryOn(s,plan){
  const list=[],events=[],hits=s.points.map((t,i)=>({kind:i===3&&s.id===887404?'return':'hit',t}))
  for(const [i,{m,ref,match}] of plan.entries()){
    const shift=match-ref
    // 保留相邻动作之间的起手。遇到大幅提前的蓄力，允许从上一击结束时开始。
    const lo=i?s.points[i-1]+.001:-Infinity
    const hi=i+1<plan.length?(s.points[i+1]+match)/2:Infinity
    for(const e of cues(m)){
      const t=shift+e.t
      if(t>=lo&&t<hi&&t+e.duration>0)list.push({...e,t,part:i})
    }
    for(const e of m.events){
      const t=e.t+shift
      if(!e.muted&&e.path&&['sfx','voice'].includes(e.kind)&&t>=Math.max(0,lo)&&t<hi)events.push({...e,t})
    }
  }
  return {list,hits,events,end:catalog.projects[s.id].duration}
}
