'use strict'
const $=id=>document.getElementById(id),FOUR='file:///E:/lim/五人战斗特效/Four/'
const clamp=(x,a,b)=>Math.max(a,Math.min(x,b)),fmt=x=>x.toFixed(3),video=$('clip')
const transform={id:887419,name:'绽放 E.G.O',role:2,points:[4.733333,4.933333,5.2],note:'变身单列为无伤害演出。当前原件表没有可独立配对的变身轨。'}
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
async function original(m,v){
  if(!v){
    const media=new Map(),ids=[...new Set(Object.values(m.layers).flat().map(x=>x.sprite).filter(Boolean))]
    await Promise.all(ids.map(async id=>media.set(id,await picture(FOUR+'poses/'+DB.sprites[id].file))))
    return media
  }
}
let lastProject
async function modScene(skill,request){
  if(lastProject?.id===skill.id)return lastProject
  lastProject=null
  const p=catalog.projects[skill.id],all=new Map([...catalog.assets,...(p.imported||[])].map(a=>[a.id,a]))
  const assetFor=id=>all.get(id), imgs=new Map(),keys=new Set()
  // 保留当前招式用到的贴图，只读取本招人物和特效。
  const arts=[p.model,p.rightModel,...p.layers.map(l=>l.asset)].filter(Boolean)
  for(const id of new Set(arts)){
    const a=assetFor(id)
    if(!a)throw Error('缺少现版贴图 '+id)
    const selected=a.kind==='model'?[a.frames,...Object.values(p.actors).flatMap(actor=>[actor,...(actor.cues||[])].map(c=>a.clips?.[c.action]?.frames))]:a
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
  if(request===epoch)return lastProject={id:skill.id,settings,p,scale,len}
}
const left=$('original').getContext('2d'), right=$('current').getContext('2d')
function paintOriginal(s,t){if(s.transform)return;if(s.film)showMovie(t);else nativeFx.paint(left,s,t)}
function paintCurrent({mod},t){
  const sec=t/mod.scale
  right.save()
  right.fillStyle=mod.p.stage.background;right.fillRect(0,0,right.canvas.width,right.canvas.height)
  right.setTransform(right.canvas.width/800,0,0,right.canvas.height/480,0,0)
  const zoom=+$('zoom').value
  right.translate(400,245)
  right.scale($('mirror').checked?-zoom:zoom,zoom)
  right.translate(-400,-245)
  Scene.drawScene(right,mod.p,sec,sec,mod.settings)
  right.restore()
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
  paintOriginal(state,a);paintCurrent(state,b)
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
  if((state.film&&side==='left')||side==='off'||(solo&&side==='left'))return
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
  pause();solo=onlyCurrent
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

const names=['常态','血之洗礼','变身']
const moveLabel=key=>key.replace(/^A400012E?-M(\d+)-(\d+)$/,(_,n,k)=>'S'+(n-6)+' · '+k)
function align(reset=true){
  const {skill,part,index,mod,m,film,transform:single,tryout,hits,plan,raw}=state
  const sync=$('align').value==='hit'||single||tryout
  const target=hits[index].t
  offset=sync&&!tryout&&!single?skill.points[part]-target:0
  begin=0
  end=sync&&raw?m.end:Math.max(mod.len-offset,m.end)
  for(const key of ['marks1','marks2','dots1','dots2'])$(key).replaceChildren()
  if(!single){
    hits.forEach((e,i)=>{
      const multi=e.info?.multiHit>1?' ×'+e.info.multiHit:''
      const label=film?'帧 '+e.f:tryout?moveLabel(plan[i].key).replace(' · ','-')+' · '+fmt(e.t):fmt(e.t)+multi
      mark(1,e.t,m.end,label,index===i,false,()=>{
        pause()
        state.index=i
        if(!raw)state.part=i
        align(false)
        seek(e.t)
      })
    })
    if(raw)for(const e of m.events.filter(e=>e.kind==='fx'&&!e.muted&&/BloodExplo/.test(e.name))){
      mark(1,e.t,m.end,'血爆 '+fmt(e.t),false,false,()=>seek(e.t+.064))
    }
    if(raw)for(const e of m.events.filter(e=>e.kind==='join'&&!e.muted))
      mark(1,e.t,m.end,'接续 '+fmt(e.t),false,true)
  }
  skill.points.forEach((t,i)=>{
    const label=single?['变身前','换装','绽放'][i]:skill.id===887404&&i===3?'收势':'一二三四五'[i]
    mark(2,t,mod.len,label+' · '+fmt(t),i===part,false,()=>{
      if(raw&&i!==part){choose(skill,i);return}
      if(!raw){state.index=i;state.part=i;align(false)}
      seek(t-offset)
    })
  })
  const key=raw?m.key:plan[part]?.key
  $('source').href=FOUR+'index.html'+(key?'#'+key:'')
  $('timing').textContent=single?'全长 '+fmt(mod.len)+' 秒 · 无伤害':
    film?'原片第 '+m.first+'–'+m.last+' 帧 · 30 fps':
    raw?m.key+'　'+m.fps+' fps · '+hits.length+' 个伤害事件　原表候选　'+m.skills.map(a=>a.name+' '+a.grade).join(' / '):
    '试挂顺序　'+plan.map(({key})=>moveLabel(key).replace(' · ','-')).join(' → ')
  $('parts').querySelectorAll('button').forEach((b,i)=>b.setAttribute('aria-pressed',String(i===part)))
  const hash='#'+[skill.id,part+1,$('mode').value,$('match').value,raw?key:'',index+1].join('/')
  if(location.hash!==hash)history.replaceState(null,'',hash)
  if(reset)pos=sync?Math.min(m.end,target+(film||single?0:.064)):0
  redraw()
}
async function choose(skill,part=0,altKey='',hitIndex){
  const request=++epoch
  pause();solo=false;cancelAnimationFrame(queuedSeek)
  const single=skill===transform,film=!single&&$('mode').value==='film',
    raw=!single&&$('mode').value==='raw',tryout=!single&&!raw&&!film,how=$('match').value
  document.body.classList.add('busy');loadStatus('正在读取「'+skill.name+'」…')
  $('error').hidden=true;$('error').textContent=''
  delete $('pair').dataset.key
  try{
    part=clamp(part,0,skill.points.length-1)
    menu('roles',names,skill.role,i=>choose(i===2?transform:skills[i?5:0]))
    const peers=skills.filter(s=>s.role===skill.role)
    $('skills').hidden=single
    menu('skills',peers.map(s=>s.name),peers.indexOf(skill),i=>choose(peers[i]))
    $('pair').classList.toggle('single',single)
    $('mode').hidden=$('solo').hidden=single
    $('match').hidden=single||film
    $('align').hidden=single||tryout
    $('parts').hidden=single||film
    $('alt').hidden=!raw
    $('title').textContent=skill.name
    $('nowID').textContent=skill.id
    $('clip').hidden=!film
    $('flipFx').checked=false
    $('original').hidden=film
    $('labelRight').textContent='现版'
    $('sound').options[1].disabled=single
    if(single&&$('sound').value==='left')$('sound').value='right'
    const plan=single?[]:guidePlan(skill,how),item=plan[part],f=skill.film
    menu('parts',plan.map((_,i)=>skill.id===887404&&i===3?'收势':'第 '+(i+1)+' 段'),part,i=>{if(raw)choose(skill,i);else if(state&&request===epoch&&!document.body.classList.contains('busy')){pause();solo=false;state.index=state.part=i;align()}})
    const m=single?{hits:skill.points.map(t=>({t})),events:[],end:catalog.projects[skill.id].duration}:
      film?{events:[],first:f[0],last:f[1],end:(f[1]-f[0]+1)/30,hits:f.slice(2).map(frame=>({t:(frame-f[0])/30,f:frame}))}:
      tryout?tryOn(skill,plan):DB.moves[altKey]||item.m
    if(request!==epoch)return
    const hits=raw?hitsOf(m):m.hits
    const index=raw?clamp(hitIndex??(m===item.m?item.idx:0),0,hits.length-1):part
    if(raw){
      const prefix='A400012'+(skill.role?'E':'')+'-M'
      const keys=Object.keys(DB.moves).filter(k=>k.startsWith(prefix)&&/^([7-9]|1[01])-\d+$/.test(k.slice(prefix.length)))
        .sort((a,b)=>a.localeCompare(b,'en',{numeric:true}))
      $('alt').replaceChildren(...keys.map(key=>new Option(moveLabel(key)+'　'+(DB.moves[key].skills[0]?.name||'原件')+' '+(DB.moves[key].skills[0]?.grade||''),key)))
      $('alt').value=m.key
    }
    $('sideName').textContent=film?'实录':raw?'原件':'试装'
    $('num').textContent=film?'原版战斗':raw?'独立分段':'现版动作 · 原版特效'
    $('origID').textContent=raw?m.key:film?'30 fps':''
    $('tag').textContent=single?'现版独立演出':film?'原片对照':raw&&m!==item.m?'手动选段':how==='pose'?'按姿势试配':'原表候选'
    $('note').textContent=raw&&m!==item.m?'左侧为手动选择的原件，右侧沿用当前招式。选中任一伤害点可重新对齐。':skill.note
    const [media,mod,fx]=await Promise.all([film?mediaReady():raw?original(m,null):null,modScene(skill,request),raw||tryout?nativeFx.load(m,request):null])
    if(request!==epoch)return
    state={skill,part,plan,index,m,mod,media,fx,tryout,film,raw,transform:single,hits}
    nativeFx.setup(state)
    align()
    $('pair').dataset.key=skill.id+'-'+part
  }catch(e){
    if(request===epoch)fail(e)
  }finally{if(request===epoch){document.body.classList.remove('busy');loadStatus('')}}
}
$('alt').onchange=()=>choose(state.skill,state.part,$('alt').value)
$('mode').onchange=$('match').onchange=()=>{if(state)choose(state.skill,state.part)}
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
  const [id,p,mode,how,alt,i]=location.hash.slice(1).split('/')
  const s=[...skills,transform].find(s=>s.id===+id)||skills[4]
  $('mode').value=['raw','film'].includes(mode)?mode:'try'
  $('match').value=how==='book'?how:'pose'
  const key=alt&&alt.startsWith('A400012'+(s.role?'E':'')+'-M')?alt:''
  choose(s,Number(p)>0?Math.floor(+p)-1:s===skills[4]?3:0,key,Number(i)>0?Math.floor(+i)-1:undefined)
}
window.addEventListener('hashchange',openLink)
openLink()
