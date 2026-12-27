'use strict'
// 一行一个技能。每个对照点对应原版的一段。瓦采用命中特效分镜秒，卢采用接触帧。
// 第四项调整原版作为参照的事件序号（从零开始），允许把复合段对到最后一击。
const skills=[
 [885121,'切割攻击',[.828823472,1.008823467],{},'看横斩到上挑之间的间隔。原版第二段从上一刀的动作接起，现版把两次命中放在一条分镜里。'],
 [885124,'尖端打击',[1.022512025,2.045845386],{},'看第一轮连刺的换姿和长光。原版有交替的出剑姿势，现版的多道刺光集中在第一轮，回身再穿刺。'],
 [885125,'解兔',[.830928919,1.604262287],{},'先看立剑起环，再看低扫和末刺。现版的起环是铺垫，第一处对照点落在低扫。'],
 [885126,'解鹿',[.693333292,1.1133333,1.543333301+2/30],{2:4},'看第三段收刀。原版连续换姿，现版将最后一击对到大刃峰值，起环时的火星不另算一次命中。'],
 [885127,'子弹贯穿',[.834865515,1.004865514,1.574865509],{},'对照首刺和两次枪刃。现版最后的挑斩和冲刺属于收势，单看整招更清楚。'],
 [885128,'解象',[.646140292,.87614029,1.13614029,2.256140297+1/30],{3:4},'看连刺转枪刃和末段大扫。最后一处对照点取现版末斩的峰值，留意脚下余焰。'],
 [885129,'处置',[1.890540149,2.323873508,2.657206849,3.690540257,4.443873638+7/30],{4:1},'原版五段各有 3、4、5、1、3 个伤害事件。末段选第 2 个事件对现版开火后第 7 帧的爆发，建议再从头看一次收势。'],
 [885301,'巴勒莫之剑',[8,33],{},'看第一刀过后再次举剑的节奏。右侧保留了现版靶子的受击后退。'],
 [885302,'纵斩',[2,31,64],{},'原版名为「挑斩」。第二段的 ×8 是一条带连击数的伤害事件，注意剑光如何延续到第三段。'],
 [885303,'猎人',[16,38,62],{},'原版第二段有三次伤害事件，现版同位置是一处接触点。留意中段换姿和回身的间隔。'],
 [885304,'解鹿',[26,49,60,119],{1:1,3:2},'看末段换边。原版末段有三次伤害事件，对照点选第三次，与现版末击姿势最接近。'],
 [885305,'以剑锋测量',[9,21],{},'看前后两次剑锋的方向。现版两次接触相隔 12 个分镜帧，约 0.32 秒。']
].map(([id,name,points,indices,note],i)=>{
  const role=+(i>=7),prefix=(role?'L1306-M':'V1314-M')+(role?i:i+7)+'-'
  return {id,name,role,prefix,note,indices,points:points.map(t=>role?t/37.5:t*.6)}
})

const isHit=n=>/^Damage[12]$/.test(n)
function cues(m){
  return m.events.filter(e=>e.kind==='fx'&&!e.muted&&e.preview).map(e=>({
    id:e.preview,name:e.name,t:e.t,duration:e.duration,group:e.name.startsWith('BGBurn')?'bg':isHit(e.name)?'hit':'blade'
  }))
}
// 画面和游戏共享触发点与倍率。瓦伦希娜的攻击层绕身中放大，命中层绕靶心放大。
// 从末斩的转刀起势接回自制，保留金红主刃背后的半透明圆弧。
const elephantCut=1.856140292*.6
const sizes={
  Trail1_1_B:1.53, Trail1_2_B:1.48, Trail2_1_P:1.38, Move1:1.22,
  Piercing1:1.26, Piercing2_add:1.35, SKL3_Last_Move:1.23, Damage1:1.18, Damage2:1.18
}
function trial(skill,db){
  const list=[],audio=[]
  const hits=skill.points.map((t,i)=>({kind:'hit',t,f:i+1}))
  for(let i=0;i<hits.length;i++){
    const m=db.moves[skill.prefix+(i+1)],t=hits[i].t
    const ref=m.events.filter(e=>e.kind==='hit'&&!e.muted)[skill.indices[i]??0].t
    const shift=t-ref,lo=i?(hits[i-1].t+t)*.5:0,hi=i+1<hits.length?(hits[i+1].t+t)*.5:Infinity
    const layers=cues(m).map(e=>({...e,t:e.t+shift})).filter(e=>
      (!i||e.t>=lo-.000001)&&e.t<hi-.000001&&e.t+e.duration>0)
    if(skill.role)list.push(...layers)
    else if(skill.id!==885128||i<3){
      // 每种受击层仅把最近的一闪对准这一段伤害。连闪仍按原间距播放。
      for(const e of layers){
        const scale=sizes[e.name]||1
        const pivot=e.group==='blade'?1.18:0
        if(e.group==='hit'){
          const nearest=layers.filter(x=>x.id===e.id).reduce((a,b)=>Math.abs(a.t-t)<=Math.abs(b.t-t)+1e-7?a:b)
          // 处置第 4 段的对照点是背后插剑，穿身伤害在之前 0.48 秒。
          const contact=skill.id===885129&&i===3?2.8905406*.6:t
          e.shift=contact-nearest.t
        }
        e.scale=scale
        e.pivot=pivot
      }
      for(const e of layers){
        e.t+=e.shift||0
        delete e.shift
        if(skill.id===885128)e.duration=Math.min(e.duration,elephantCut-e.t)
        if(e.duration>0)list.push(e)
      }
    }
    for(const e of m.events){
      const at=e.t+shift
      if(!e.muted&&(e.kind==='sfx'||e.kind==='voice')&&at>=lo&&at<hi)audio.push({...e,t:at})
    }
  }
  return {events:[...hits,...audio],list,hits}
}
if(typeof module!=='undefined')module.exports={skills,trial}
