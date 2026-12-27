'use strict'
const $=id=>document.getElementById(id), FOUR='file:///E:/lim/五人战斗特效/Four/'
const clamp=(x,a,b)=>Math.max(a,Math.min(x,b)),fmt=x=>x.toFixed(3)
const names=['瓦伦希娜','卢西奥']
// 本地游戏实录 30 fps，区间两端均包含。点位是人工核对的动作帧，不作为原包事件。
const filmed=[
  [719,768,735,743],[775,861,794,840],[867,932,895,912],
  [941,1039,957,982,1017],[1047,1188,1066,1099,1140],[1194,1348,1209,1219,1233,1296],
  [1377,1593,1416,1444,1468,1497,1549],
  [0,68,8,33],[71,177,73,102,135],[182,265,198,220,244],[283,449,309,332,343,402],[453,501,462,474]
]
const video=$('clip'), useFilm=()=>$('mode').value==='film'
const filmNotes=[
'看两刀的亮边怎样交替。原片的上挑贴着人物外轮廓扫过去，尤其可以留意帽檐。',
'看长刺收回后肩膀和剑尖的间距。第二个点是穿身，实录会移动镜头，右侧为固定站位。',
'开场的金环是立剑，第一处取低扫，第二处取末刺。可以慢放看披风和余风谁先离开。',
'看末刀亮刃从身下展开的方向，比较两边人物上半身露出了多少。',
'首刺、连闪和末段穿身按画面近似对照。现版的第二次枪刃后另有一段冲刺收势。',
'看前一刀的余风怎样让出最后一刀的位置，再留意靶子脚下的短焰。',
'先比较开火时枪口、靶点和人物的间距。左侧是原片的穿身与镜头，右侧以换边表示回身。',
'比较脚边起光、第一次抬刀和第二次平剑。右侧保留现版靶子和受击后退。',
'看平剑伸出时的上、下两道弧，第三个点是现版第 64 帧的末击。',
'注意穿身之后，金环留在原地多久，人物又往前走了多远。',
'看冲过目标后的转向和折返。第四个点对到现版第 119 帧的交弧。',
'看一上一下两次出手，第二刀补到靶点后留有粉色余弧。'
]
function movie(skill){
  const [first,last,...points]=filmed[skills.indexOf(skill)]
  return {first,last,end:(last-first+1)/30,events:points.map(f=>({f,t:(f-first)/30,kind:'hit'}))}
}
// 同一帧内的拖动和重新对齐只派发最后一次定位，避免视频解码器排队。
let queuedSeek=0
function showMovie(t){
  cancelAnimationFrame(queuedSeek)
  const {m}=state
  const target=clamp(m.first/30+t+.35/30,m.first/30,(m.last+.35)/30)
  if(!playing||t>=m.end-.00001||pos<0){
    video.pause()
    if(Math.abs(video.currentTime-target)>.0004)queuedSeek=requestAnimationFrame(()=>{video.currentTime=target})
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
function goPart(i){
  if(i===state.part)focusAt()
  else{ $('align').value='hit'; choose(state.skill,i) }
}
function setMode(){
  const film=useFilm()
  video.hidden=!film
  $('original').hidden=film
  $('sideName').textContent=film?'原片':'原版'
}
function modeChanged(){
  setMode()
  if($('mode').value==='hd'||$('mode').value==='try')$('align').value='hit'
  const {skill,part}=state||{skill:skills[1],part:0}
  choose(skill,part)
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
const requests=new Map()
function framesReady(id,frames){requests.get(id)?.(frames)}
function frames(id){
  return new Promise((ok,no)=>{
    const sc=document.createElement('script'),src=FOUR+'data/'+id+'.js'
    sc.src=src;requests.set(id,ok)
    sc.onload=()=>{sc.remove();requests.delete(id);no(Error('缺少轨道 '+id))}
    sc.onerror=()=>{sc.remove();requests.delete(id);no(Error('无法打开 '+src))}
    document.head.append(sc)
  })
}
async function original(m,v){
  if(!v){
    const media=new Map(),ids=[...new Set(Object.values(m.layers).flat().map(x=>x.sprite).filter(Boolean))]
    await Promise.all(ids.map(async id=>media.set(id,await picture(FOUR+'poses/'+DB.sprites[id].file))))
    return media
  }
  if(state?.v?.id===v.id)return state.media
  const media=new Map(), ids=[...new Set(Object.values(m.layers).flat().map(x=>x.sprite).filter(Boolean))]
  const urls=await frames(v.id)
  if(urls.length!==v.n)throw Error('采样数量有变 '+m.key)
  await Promise.all(ids.map(async id=>media.set(id,await picture(FOUR+'poses/'+DB.sprites[id].file))))
  for(let i=0;i<urls.length;i+=12)await Promise.all(urls.slice(i,i+12).map(async(s,j)=>media.set('f'+(i+j),await picture(s))))
  return media
}
let lastProject
async function modScene(skill,request){
  if(lastProject?.id===skill.id)return lastProject
  lastProject=null
  const p=catalog.projects[skill.id],all=new Map([...catalog.assets,...(p.imported||[])].map(a=>[a.id,a]))
  const assetFor=id=>all.get(id), imgs=new Map(),keys=new Set()
  // 保留当前招式用到的贴图，只读取本招人物和特效。
  const arts=[p.model,p.rightModel,...p.layers.map(l=>l.asset),...(p.lucio?Luc.lucioEffectIds:[])].filter(Boolean)
  for(const id of new Set(arts)){
    const a=assetFor(id)
    if(!a)throw Error('缺少现版贴图 '+id)
    const selected=a.kind==='model'?[a.frames,...Object.values(p.actors).flatMap(actor=>[actor,...actor.cues].map(c=>a.clips?.[c.action]?.frames))]:a
    for(const s of JSON.stringify(selected).match(/\/media\/[a-f0-9]+|@[a-f0-9]{20}/g)||[])keys.add(s)
  }
  const list=[...keys]
  for(let i=0;i<list.length;i+=16){
    if(request!==epoch)return
    await Promise.all(list.slice(i,i+16).map(async key=>{
    const src=textures[key]
    if(!src)throw Error('缺少图片 '+key)
    imgs.set(key,await picture(src))
    }))
  }
  const settings=painter(assetFor,key=>imgs.get(key)),scale=p.lucio?1:.6
  const len=Scene.sceneDuration(p,assetFor)*scale
  return lastProject={id:skill.id,settings,p,scale,len}
}
const left=$('original').getContext('2d'), right=$('current').getContext('2d')
function paintOriginal(state,t){
  if(state.film){showMovie(t);return}
  if(state.fx){nativeFx.display(left,state,t);return}
  const {m,v,media,skill}=state, ctx=left
  const time=clamp(t,0,m.end-.000001)
  const frame=Math.floor((t-v.sampleStart)*v.fps+1e-6)
  ctx.save()
  ctx.setTransform(ctx.canvas.width/800,0,0,ctx.canvas.height/480,0,0)
  ctx.fillStyle='#383237';ctx.fillRect(0,0,800,480)
  const s=skill.role?88:78
  ctx.translate(skill.role?326:335,369)
  ctx.scale(s,s)
  nativeFx.body(ctx,m,media,time)
  const fx=media.get('f'+frame)
  if(fx){
    const q=v.pixelsPerUnit
    ctx.drawImage(fx,(v.bounds[0]-v.origin[0])/q,(v.bounds[1]-v.origin[1])/q,fx.width/q,fx.height/q)
  }
  ctx.restore()
}
function paintCurrent({mod},t){
  const sec=t/mod.scale
  right.save()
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
let state,offset=0,pos=0,begin=0,end=0,playing=false,epoch=0,mutedSide='',baseTime,basePos,raf
const rate=()=>Number($('rate').value)
function redraw(){
  if(!state)return
  const a=clamp(pos,0,state.m.end),b=clamp(pos+offset,0,state.mod.len)
  paintOriginal(state,a);paintCurrent(state,b)
  setRail(1,a,state.m.end);setRail(2,b,state.mod.len)
}
function align(reset=true){
  const {skill,m,v,hits,part,index,mod,film}=state
  const anchor=hits[index].t, match=skill.points[part],sync=$('align').value==='hit'
  offset=sync?match-anchor:0
  begin=0;end=sync&&!film?m.end:Math.max(mod.len-offset,m.end)
  for(const id of ['marks1','marks2','dots1','dots2'])$(id).replaceChildren()
  for(const [j,h] of hits.entries()){
    const multi=h.info?.multiHit??1
    if(state.tryout){mark(1,h.t,m.end,(canAudition(skill,true)&&j===hits.length-1?'引爆 ':skill.id===885129&&j===3?'插剑 ':'对照 ')+fmt(h.t),index===j,false,()=>goPart(j));continue}
    if(film){mark(1,h.t,m.end,'F'+h.f,sync&&j===part,false,()=>goPart(j));continue}
    mark(1,h.t,m.end,'命中 '+fmt(h.t)+(multi>1?' ×'+multi:''),sync&&index===j)
  }
  const join=m.events.find(e=>e.kind==='join'&&!e.muted)
  if(join)mark(1,join.t,m.end,'接续 '+fmt(join.t),false,true)
  skill.points.forEach((t,i)=>{
    let label=['一','二','三','四','五'][i]+' · '+fmt(t)
    if(skill.id===885129&&i===3)label='插剑 '+fmt(t)
    if(skill.id===885129&&i===4)label='爆发 '+fmt(t)
    mark(2,t,mod.len,label,sync&&part===i,false,()=>{ if(!sync)seek(t-offset);else if(i===part)seek(t-offset);else goPart(i) })
  })
  $('tag').textContent=sync?'动作对照':'同时起手'
  $('timing').textContent=film?(sync?'实录 F'+hits[index].f+'  ↔  现版 '+fmt(match)+' s　·　两侧按自身速度播放，点帧号重新对齐':'两侧从起手同播，短的一侧停在末帧'):(sync?'原版 '+fmt(anchor)+' s  ↔  现版 '+fmt(match)+' s　·　按原版单段播放，超出另一侧时长停在首尾帧':'两侧从零开始，播至较长一侧结束')+
     (v?.edge?'　·　原始采样有触边':'')
  if(state.tryout){
    $('tag').textContent=state.skill.role?'同动作试装':'同动作对照'
    $('timing').textContent=canAudition(skill,true)?'可选「模组 + 模拟引爆」 · 第 '+skill.points.length+' 击 '+fmt(skill.points.at(-1))+' s · 实战仅成功引爆时播放':'两侧动作同步 · 左侧音轨为原件参考音'
  }
  if(reset)pos=sync?Math.min(m.end,anchor+(film?0:1/30)):0
  redraw()
}
let audio=[],clipStart=0,clipEnd=0,solo=false
function stopAudio(){
  for(const x of audio){x.el.pause();x.el.removeAttribute('src');x.el.load()}
  audio=[]
}
function canAudition(skill,tryout){return tryout&&skill.id>=885125&&skill.id<=885129}
function prepareAudio(){
  stopAudio()
  const side=$('sound').value
  if((state.film&&side==='left')||side==='off'||(solo&&side==='left'))return
  let cues=side==='left'?state.m.events.filter(e=>!e.muted&&e.path&&(e.kind==='sfx'||e.kind==='voice')).map(e=>[e.t,FOUR+e.path,1,1]):catalog.audio[state.skill.id]
  if(side==='burst'&&canAudition(state.skill,state.tryout)){
    cues=[...cues,[state.skill.points.at(-1),'../../resource/sound/震颤引爆.ogg',1.5,1]]
  }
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
  if(!state)return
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
  if(!state)return
  $('align').value='hit';align()
}
async function choose(skill,part=0,lane=0){
  pause();solo=false
  cancelAnimationFrame(queuedSeek)
  const request=++epoch
  document.body.classList.add('busy')
  $('error').hidden=true
  try{
    if(typeof DB==='undefined')throw Error('请检查 E 盘的 五人战斗特效/Four 目录。')
    if(typeof catalog==='undefined'||typeof textures==='undefined'||typeof painter==='undefined')throw Error('分镜缓存未就绪，请用 Node 运行同目录下的准备预览.cjs。')
    const mode=$('mode').value,film=useFilm(),tryout=mode==='try',hd=mode==='hd'||tryout
    const key=skill.prefix+(part+1),m=film?movie(skill):tryout?nativeFx.trial(skill):DB.moves[key],v=film||hd?null:m.previews[lane]
    const allowBurst=canAudition(skill,tryout)
    $('sound').querySelector('[value=burst]').hidden=!allowBurst
    if(!allowBurst&&$('sound').value==='burst')$('sound').value='right'
    const hits=m.events.filter(e=>e.kind==='hit'&&!e.muted)
    const index=film||tryout?part:(skill.indices[part]??0)
    const choices=skills.filter(s=>s.role===skill.role)
    menu('roles',names,skill.role,i=>choose(skills.find(s=>s.id===(i?885301:885124))))
    menu('skills',choices.map(s=>s.name),choices.indexOf(skill),i=>choose(choices[i]))
    menu('parts',skill.points.map((_,i)=>'第 '+(i+1)+' 段'),part,i=>choose(skill,i))
    $('lane').hidden=film||hd||m.previews.length<2;$('lane').value=lane
    $('title').textContent=skill.name
    if(state?.skill.role!==skill.role){$('mirror').checked=false;$('zoom').value=1}
    $('source').href=FOUR+'index.html#'+key
    $('labelRight').textContent=skill.role?'现版':'自制'
    $('sideName').textContent=tryout?(skill.role?'试装':'新版'):film?'原片':hd?'高清原件':'原版'
    $('num').textContent=tryout?'现版动作':film?'游戏实录':'第 '+(part+1)+' 段'
    $('origID').textContent=tryout?(skill.role?'原版特效':skill.id===885128?'原件 + 自制末斩':'原件放大'):film?'F'+m.first+' – '+m.last:key;$('nowID').textContent=skill.id
    $('note').textContent=film?filmNotes[skills.indexOf(skill)]:skill.note
    const [media,mod,fx]=await Promise.all([film?mediaReady():tryout?null:original(m,v),modScene(skill,request),hd?nativeFx.load(m,request):null])
    if(request!==epoch)return
    if(tryout){
      m.end=mod.len
      $('align').value='hit'
      $('note').textContent=!skill.role?(skill.id===885129?'第 4 击在 1.734 秒穿身，2.214 秒回身插剑。第 5 击在开火后第 7 帧引爆。':skill.id===885128?'前三击使用放大原件，末斩沿用自制版。看 1.47 秒的金红主刃和 1.68 秒向外飞散的红风。':'左侧按实战比例放大原件，右侧保留自制分镜。可切到「原版分层」查看原始比例。'):'两边共用现版分镜。左侧按动作对照点挂原版特效，右侧保留现有效果。可把两边一起放大查看。'
    }
    state={skill,part,index,m,v,hits,media,mod,film,tryout,fx}
    nativeFx.setup(state)
    align()
    history.replaceState(null,'','#'+key+(hd?'/'+mode:film?'/film':lane?'/2':''))
    document.title=names[skill.role]+' · '+skill.name+' 第 '+(part+1)+' 段｜师徒对照'
    $('pair').dataset.key=key
  }catch(e){if(request===epoch)fail(e)}
  finally{if(request===epoch)document.body.classList.remove('busy')}
}
$('mode').onchange=modeChanged;video.onclick=toggle
$('play').onclick=toggle
$('original').onclick=toggle;$('current').onclick=toggle
$('restart').onclick=()=>start(true)
$('solo').onclick=()=>start(true,true)
$('anchor').onclick=focusAt
const step=()=>state?.film?1/30:1/60
$('back').onclick=()=>seek(pos-step());$('next').onclick=()=>seek(pos+step())
$('mirror').onchange=$('zoom').onchange=()=>{if(state)redraw()}
$('align').onchange=()=>{pause();solo=false;if(state)align()}
$('lane').onchange=()=>choose(state.skill,state.part,+$('lane').value)
$('seek1').oninput=e=>seek(+e.target.value)
$('seek2').oninput=e=>seek(+e.target.value-offset)
$('rate').onchange=$('sound').onchange=()=>{if(playing)start(false,solo);else stopAudio()}
document.addEventListener('keydown',e=>{
  if(e.ctrlKey||e.altKey||e.metaKey||e.target.tagName==='SELECT'||!state)return
  if(e.code==='Space'){e.preventDefault();toggle()}
  if(['ArrowRight','ArrowLeft'].includes(e.code)){e.preventDefault();seek(pos+(e.code==='ArrowRight'?1:-1)*step())}
})
document.addEventListener('visibilitychange',()=>{if(document.hidden)pause()})
function openLink(){
  const [key,track]=location.hash.slice(1).split('/')
  const s=skills.find(s=>key.startsWith(s.prefix))||skills[1]
  const n=Number(key.slice(s.prefix.length))-1
  $('mode').value=!key?'try':['film','try','hd'].includes(track)?track:'timeline'
  setMode()
  return choose(s,Number.isInteger(n)&&n>=0&&n<s.points.length?n:0,key==='V1314-M8-2'&&track==='2'?1:0)
}
window.addEventListener('hashchange',openLink)
openLink()
