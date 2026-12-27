'use strict'
const $=id=>document.getElementById(id),FOUR='file:///E:/lim/五人战斗特效/Four/'
const clamp=(x,a,b)=>Math.max(a,Math.min(x,b)),fmt=x=>x.toFixed(3),video=$('clip')
let queuedSeek=0
video.addEventListener('seeked',()=>{video.style.opacity='1'})
video.addEventListener('error',()=>{video.style.opacity='1'})
function loadStatus(message){
  const el=$('status')
  el.hidden=!message;el.textContent=message
}
function showMovie(t){
  cancelAnimationFrame(queuedSeek)
  const {m}=state
  const target=clamp(m.first/30+t+.35/30,m.first/30,(m.last+.35)/30)
  if(!playing||t>=m.end-.00001||pos<0){
    video.pause()
    if(Math.abs(video.currentTime-target)>.0004)queuedSeek=requestAnimationFrame(()=>{video.style.opacity='.24';video.currentTime=target})
    return
  }
  if(video.muted!==($('sound').value!=='left'))video.muted=$('sound').value!=='left'
  if(video.playbackRate!==rate())video.playbackRate=rate()
  if(video.paused){
    if(Math.abs(video.currentTime-target)>.0004)video.currentTime=target
    video.play().catch(e=>{if(e.name!=='AbortError'&&playing){pause();fail(e)}})
  }
}
function mediaReady(){
  if(video.readyState>=1)return Promise.resolve()
  if(video.error)return Promise.reject(Error('无法读取视频，请切换到原版分段。'))
  return new Promise((ok,no)=>{
    video.onloadedmetadata=()=>ok()
    video.onerror=()=>no(Error('无法读取本地实录，请切换到原版分段。'))
  })
}
function fail(e){console.error(e);$('error').hidden=false;$('error').textContent='加载未完成。'+e.message}
function button(label,fn,on){
  const b=document.createElement('button'); b.textContent=label; b.onclick=fn
  if(on!==undefined)b.setAttribute('aria-pressed',String(on))
  return b
}
function menu(id,list,sel,go){$(id).replaceChildren(...list.map((label,i)=>button(label,()=>go(i),sel===i)))}
function picture(src){
  return new Promise((ok,no)=>{const im=new Image();im.onload=()=>ok(im);im.onerror=()=>no(Error('缺图 '+src.slice(0,95)));im.src=src})
}
async function original(m){
    const media=new Map(),ids=[...new Set(Object.values(m.layers).flat().map(x=>x.sprite).filter(Boolean))]
    await Promise.all(ids.map(async id=>media.set(id,await picture(FOUR+'poses/'+DB.sprites[id].file))))
    return media
}
let lastProject
async function modScene(skill,request){
  if(lastProject?.id===skill.id)return lastProject
  lastProject=null
  const p=catalog.projects[skill.id],all=new Map([...catalog.assets,...(p.imported||[])].map(a=>[a.id,a]))
  const assetFor=id=>all.get(id), imgs=new Map(),keys=new Set()
  // 保留当前招式用到的贴图，只读取本招人物和特效。
  const arts=[p.model,p.rightModel,...p.layers.map(l=>l.asset)].filter(Boolean)
  if(skill.id===887459)arts.push('vg-ke-burst')
  for(const id of new Set(arts)){
    const a=assetFor(id)
    if(!a)throw Error('缺少现版贴图 '+id)
    const selected=a.kind==='model'?[a.frames,...Object.values(p.actors).flatMap(actor=>[actor,...(actor.cues||[]),...(p.steps||[])].map(c=>a.clips?.[c.action]?.frames))]:a
    for(const s of JSON.stringify(selected).match(/\/media\/[a-f0-9]+|@[a-f0-9]{20}/g)||[])keys.add(s)
  }
  const list=[...keys]
  for(let i=0;i<list.length;i+=6){
    if(request!==epoch)return
    await Promise.all(list.slice(i,i+6).map(async key=>{
    const src=textures[key]
    if(!src)throw Error('缺少图片 '+key)
    imgs.set(key,await picture(src))
    }))
  }
  const settings=painter(assetFor,key=>imgs.get(key)),scale=1
  const len=p.duration
  if(request===epoch)return lastProject={id:skill.id,settings,p,scale,len,plain:{...p,layers:p.layers.filter(l=>l.asset==='vg-shadow'||l.asset==='vg-ke-nest')}}
}
const left=$('original').getContext('2d'), right=$('current').getContext('2d')
function paintOriginal(s,t){if(s.defense)return;if(s.film)showMovie(t);else nativeFx.paint(left,s,t)}
function paintCurrent({mod},t){
  const {p}=mod,ctx=right
  const sec=t/mod.scale
  ctx.save()
  ctx.fillStyle=p.stage.background;ctx.fillRect(0,0,ctx.canvas.width,ctx.canvas.height)
  ctx.setTransform(ctx.canvas.width/800,0,0,ctx.canvas.height/480,0,0)
  const zoom=+$('zoom').value
  ctx.translate(400,245)
  ctx.scale($('mirror').checked?-zoom:zoom,zoom)
  ctx.translate(-400,-245)
  Scene.drawScene(ctx,p,sec,sec,mod.settings)
  ctx.restore()
}
function setRail(n,t,end){
  const o=$('seek'+n)
  o.max=end;o.value=t;o.style.setProperty('--fill',(100*t/end)+'%')
  $(n===1?'origTime':'nowTime').textContent=fmt(t)+' / '+fmt(end)+' s'
}
function mark(n,t,end,title,selected,join=false,fn){
  const i=document.createElement('i')
  i.style.left=100*t/end+'%';if(join)i.className='join'
  $('dots'+n).append(i)
  const b=button(title,fn||(()=>seek(n===1?t:t-offset)))
  if(selected)b.classList.add('chosen')
  if(join)b.classList.add('join')
  $('marks'+n).append(b)
}
let state,offset=0,pos=0,begin=0,end=0,playing=false,epoch=0,baseTime,basePos,raf
const rate=()=>Number($('rate').value)
function redraw(){
  if(!state)return
  const a=clamp(pos,0,state.m.end),b=clamp(pos+offset,0,state.mod.len)
  paintOriginal(state,a);if(!state.clash)paintCurrent(state,b)
  setRail(1,a,state.m.end);setRail(2,b,state.mod.len)
}
let audio=[],clipStart=0,clipEnd=0,solo=false
function stopAudio(){
  for(const x of audio){x.el.pause();x.el.removeAttribute('src');x.el.load()}
  audio=[]
}

function prepareAudio(){
  stopAudio()
  const side=$('sound').value
  if(state.defense||(state.clash&&side==='right')||(state.film&&side==='left')||side==='off'||(solo&&side==='left'))return
  let cues=side==='left'?state.m.events.filter(e=>!e.muted&&e.path&&(e.kind==='sfx'||e.kind==='voice')).map(e=>[e.t,FOUR+e.path,1,1]):catalog.audio[state.skill.id]
  for(const [at,src,volume,speed] of cues){
    const t=at-(side!=='left'?offset:0)
    if(t>clipEnd||t<pos-6)continue
    const el=new Audio(src)
    el.preload='auto';el.volume=Math.min(1,volume*.65);el.preservesPitch=false
    el.playbackRate=clamp(speed*rate(),.25,4)
    audio.push({t,el,speed,fired:false})
  }
}
function soundTick(){
  for(const c of audio){
    if(c.fired||c.t>pos+.002)continue
    c.fired=true
    const skip=Math.max(0,(pos-c.t)*c.speed)
    if(skip>=c.el.duration)continue
    if(skip>.026)c.el.currentTime=skip
    c.el.play().catch(e=>{if(e.name!=='AbortError'&&e.name!=='NotSupportedError')console.warn(e)})
  }
}
function pause(){
  playing=false;cancelAnimationFrame(raf);stopAudio();video.pause()
  $('play').textContent='▶ 播放'
}
function seek(t){
  if(!state||document.body.classList.contains('busy'))return
  pause();solo=false
  pos=clamp(t,Math.min(begin,-offset),Math.max(end,state.mod.len-offset));redraw()
}
function tick(now){
  if(!playing)return
  // 实录播放期间由视频驱动右侧。解码或跳帧时不重复 seek，避免原声漂移。
  if(state.film&&!solo&&!video.paused&&pos<state.m.end){
    const t=video.currentTime-(state.m.first+.35)/30
    if(video.seeking||video.readyState<2){raf=requestAnimationFrame(tick);return}
    pos=Math.min(clipEnd,Math.max(pos,t))
    baseTime=now;basePos=pos
  }else pos=Math.min(clipEnd,basePos+Math.max(0,now-baseTime)*rate()/1000)
  soundTick()
  if(solo){
    paintCurrent(state,clamp(pos+offset,0,state.mod.len))
    setRail(2,clamp(pos+offset,0,state.mod.len),state.mod.len)
  }else redraw()
  if(pos>=clipEnd-.000001){
    if($('loop').checked){pos=clipStart;start(false,solo);return}
    playing=false;video.pause();$('play').textContent='▶ 播放'
    return
  }
  raf=requestAnimationFrame(tick)
}
function start(reset=false,onlyCurrent=false){
  if(!state||document.body.classList.contains('busy'))return
  pause();solo=onlyCurrent&&!state.clash
  clipStart=solo?-offset:state.film?Math.min(0,-offset):begin
  clipEnd=solo?state.mod.len-offset:end
  if(!solo&&!state.film&&$('align').value==='hit'&&!reset&&(pos<0||pos>state.m.end+.00001)){
    clipStart=Math.min(0,-offset);clipEnd=Math.max(end,state.mod.len-offset)
  }
  if(reset||pos>=clipEnd-1e-5)pos=clipStart
  playing=true
  $('play').textContent='Ⅱ 暂停'
  prepareAudio();baseTime=performance.now();basePos=pos;tick(baseTime)
}
function toggle(){playing?pause():start(false,solo)}
function focusAt(){
  pause();solo=false
  if(!state||document.body.classList.contains('busy'))return
  $('align').value='hit';align()
}


function showTrialLabel(){
  if(!state?.tryout)return
  const mix=state.skill.id===887459&&$('mix').checked
  $('sideName').textContent=mix?'混搭':'试装'
  $('num').textContent=mix?'原版特效 · 四刺受击光':'现版动作 · 原版特效'
}
$('mix').onchange=()=>{showTrialLabel();redraw()}
const groups=[moves,clashes,[shield]]
let pending
function linkedPart(i){
  if(!state||document.body.classList.contains('busy'))return
  if(state.raw&&!state.clash)return choose(state.skill,i)
  pause();solo=false;state.part=state.index=i;align()
}
function align(reset=true){
  const {skill,part,index,m,mod,hits,raw,film,clash,defense}=state
  const markAt=hits[index].t
  const synced=!raw||clash||$('align').value==='hit'
  offset=raw&&!clash&&synced?skill.points[part]-markAt:0
  begin=0;end=synced?m.end:Math.max(m.end,mod.len)
  for(const key of ['marks1','marks2','dots1','dots2'])$(key).replaceChildren()
  if(!defense){
    hits.forEach((e,i)=>{
      const multi=e.info?.multiHit>1?' ×'+e.info.multiHit:''
      const label=clash?'特效 '+fmt(e.t):film?'帧 '+e.f:raw?fmt(e.t)+multi:'对照 '+fmt(e.t)
      mark(1,e.t,m.end,label,i===index,false,()=>{
        pause();solo=false
        state.index=i
        if(!raw||clash)state.part=i
        align(false);seek(e.t)
      })
    })
    if(raw)for(const e of m.events.filter(e=>e.kind==='join'&&!e.muted))
      mark(1,e.t,m.end,'接续 '+fmt(e.t),false,true)
  }
  if(!clash)skill.points.forEach((t,i)=>{
    const label=defense?['抬臂','收势'][i]:'一二三四'[i]
    mark(2,t,mod.len,label+' · '+fmt(t),i===part,false,()=>{
      if(raw&&i!==part)return choose(skill,i)
      if(!raw){state.index=state.part=i;align(false)}
      seek(t-offset)
    })
  })
  const key=clash?skill.key:skill.plan?.[part]?.key
  $('source').href=defense?'file:///E:/lim/五人战斗特效/index.html#s=133910':FOUR+'index.html#'+key
  $('source').textContent=defense?'查看防御原表 ↗':'查看原版轨道 ↗'
  $('timing').textContent=defense?'133910 · 默认防御 · 无伤害、无技能音效':
    clash?key+' · '+hits.length+' 次特效 · 无伤害标记':
    film?'原片第 '+skill.first+'–'+(skill.until-1)+' 帧 · 30 fps':
    raw?key+' · 原件 '+m.fps+' fps · '+hits.length+' 个伤害标记 · '+(synced?'按第 '+(index+1)+' 处对齐':'双方从头同播'):
    (133901+moves.indexOf(skill))+' · S'+(moves.indexOf(skill)+1)+' · '+skill.plan.length+' 段 · '+skill.plan.reduce((n,x)=>n+hitsOf(x.m).length,0)+' 个原版伤害标记'
  $('parts').querySelectorAll('button').forEach((b,i)=>b.setAttribute('aria-pressed',String(i===part)))
  const hash='#'+[skill.id,part+1,$('mode').value,index+1].join('/')
  if(location.hash!==hash)history.replaceState(null,'',hash)
  // 行军第二、三波从地面起虫，停在展开后的预览帧。下方的按钮仍定位到精确触发点。
  const still=film||defense?0:skill.id===887455&&part>0 ? .34 : .085
  if(reset)pos=synced?Math.min(m.end,markAt+still):0
  redraw()
}
async function choose(skill,part=0,hitIndex){
  const request=++epoch
  pending={skill,part}
  pause();solo=false;cancelAnimationFrame(queuedSeek);video.style.opacity='1'
  const clash=skill.role===1,defense=skill===shield,attack=skill.role===0
  const film=attack&&$('mode').value==='film',raw=clash||attack&&$('mode').value==='raw'
  const tryout=attack&&!film&&!raw
  document.body.classList.add('busy');loadStatus('正在读取「'+skill.label+'」…')
  $('error').hidden=true;$('error').textContent=''
  delete $('pair').dataset.key
  try{
    part=clamp(part,0,skill.points.length-1)
    menu('roles',['九招攻击','拼点与胜出','皇帝的盾'],skill.role,i=>choose(groups[i][0]))
    const peers=groups[skill.role]
    $('skills').hidden=defense
    menu('skills',peers.map((s,i)=>attack?'0'+(i+1)+' '+s.label:s.label),peers.indexOf(skill),i=>choose(peers[i]))
    $('pair').classList.toggle('single',defense)
    $('pair').classList.toggle('clash',clash)
    $('mode').hidden=$('solo').hidden=!attack
    $('mixBox').hidden=!tryout||skill.id!==887459
    $('align').hidden=!attack||!raw
    $('parts').hidden=!attack
    menu('parts',attack?skill.points.map((_,i)=>'第 '+(i+1)+' 段'):[],part,linkedPart)
    $('title').textContent=skill.name
    $('nowID').textContent=skill.id
    $('clip').hidden=!film
    $('original').hidden=film
    $('flipFx').checked=false
    $('sound').disabled=defense
    $('sound').options[2].disabled=clash
    if(defense||clash&&$('sound').value==='right')$('sound').value='off'
    const item=skill.plan?.[part]
    const m=clash?skill.m:defense?{hits:skill.points.map(t=>({t})),events:[],end:catalog.projects[skill.id].duration}:
      film?movie(skill):raw?item.m:trial(skill)
    const hits=clash?cues(m):raw?hitsOf(m):m.hits
    const index=attack&&raw?clamp(hitIndex??item.index,0,hits.length-1):part
    $('labelRight').textContent=skill.id<887459?'本地新版':'原样保留'
    $('sideName').textContent=film?'实录':raw?'原件':'试装'
    $('num').textContent=film?'原版战斗':clash?'独立轨道':raw?'独立分段':'现版动作 · 原版特效'
    $('origID').textContent=raw?m.key:film?'30 fps':''
    $('tag').textContent=defense?'现版防守':clash?'原版拼点':film?'原片对照':raw?'分段对照':skill.id===887459?'保留自制四刺':'原件放大 25%～33%'
    $('note').textContent=skill.note
    const [media,mod,fx]=await Promise.all([
      film?mediaReady():raw?original(m):null,
      clash?{p:{stage:catalog.projects[887451].stage},len:m.end}:modScene(skill,request),
      raw||tryout?nativeFx.load(m,request):null
    ])
    if(request!==epoch)return
    state={skill,part,index,m,mod,media,fx,tryout,film,raw,defense,clash,hits}
    showTrialLabel()
    nativeFx.setup(state)
    align()
    $('pair').dataset.key=skill.id+'-'+part
  }catch(e){
    if(request===epoch)fail(e)
  }finally{
    if(request===epoch){pending=null;document.body.classList.remove('busy');loadStatus('')}
  }
}
$('mode').onchange=()=>{const s=pending||state;if(s)choose(s.skill,s.part)}
video.onclick=toggle
$('play').onclick=toggle
$('original').onclick=toggle;$('current').onclick=toggle
$('restart').onclick=()=>start(true)
$('solo').onclick=()=>start(true,true)
$('anchor').onclick=focusAt
const step=()=>state?.raw?1/60:1/30
$('back').onclick=()=>seek(pos-step());$('next').onclick=()=>seek(pos+step())
$('mirror').onchange=$('zoom').onchange=()=>{if(state)redraw()}
$('align').onchange=()=>{pause();solo=false;if(state)align()}

$('seek1').oninput=e=>seek(+e.target.value)
$('seek2').oninput=e=>seek(+e.target.value-offset)
$('rate').onchange=$('sound').onchange=()=>{if(playing)start(false,solo);else stopAudio()}
document.addEventListener('keydown',e=>{
  if(document.body.classList.contains('busy')||e.ctrlKey||e.altKey||e.metaKey||e.target.tagName==='SELECT'||!state)return
  if(e.code==='Space'){e.preventDefault();toggle()}
  if(['ArrowRight','ArrowLeft'].includes(e.code)){e.preventDefault();seek(pos+(e.code==='ArrowRight'?1:-1)*step())}
})
document.addEventListener('visibilitychange',()=>{if(document.hidden)pause()})

function openLink(){
  const [id,p,mode,i]=location.hash.slice(1).split('/')
  const skill=groups.flat().find(s=>String(s.id)===id)||moves[0]
  $('mode').value=['raw','film'].includes(mode)?mode:'try'
  choose(skill,Number(p)>0?Math.floor(+p)-1:0,Number(i)>0?Math.floor(+i)-1:undefined)
}
window.addEventListener('hashchange',openLink)
openLink()
