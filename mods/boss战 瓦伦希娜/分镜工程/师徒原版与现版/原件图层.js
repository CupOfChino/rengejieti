'use strict'
// 与 Four 原表同一 ID。每层在需要的招式里解压，禁止整库一次性展开。
const nativeFx=(()=>{
  const source='file:///E:/lim/师徒特效高清/图层/'
  const waiting=new Map(),cache=new Map(),pixels=new Map()
  let bytes=0
  window.officialLayer=obj=>waiting.get(obj.id)?.(obj)
  function fetchLayer(id){
    if(cache.has(id))return cache.get(id)
    const task=new Promise((ok,no)=>{
      const js=document.createElement('script')
      waiting.set(id,ok)
      js.src=source+id+'.js'
      js.onerror=()=>{waiting.delete(id);js.remove();no(Error('原件图层不可读 '+id))}
      js.onload=()=>{waiting.delete(id);js.remove();no(Error('图层编号不符 '+id))}
      document.head.append(js)
    })
    cache.set(id,task)
    task.catch(()=>cache.delete(id))
    return task
  }
  async function unpack(a,i){
    const f=a.frames[i]
    if(!f||typeof f[4]!=='string')return
    const raw=Uint8Array.fromBase64?Uint8Array.fromBase64(f[4]):Uint8Array.from(atob(f[4]),c=>c.charCodeAt(0))
    const data=await new Response(new Blob([raw]).stream().pipeThrough(new DecompressionStream('gzip'))).arrayBuffer()
    const view=new DataView(data)
    if(view.getUint32(4,true)!==data.byteLength)throw Error('图层长度有误 '+a.id)
    f[4]=view
  }
  // 用运行包的实际 PNG 帧、挂点和时码进行对照。网页不再用原始加色画面代替运行包。
  let bank
  function runtimeBank(){
    if(bank)return bank
    if(typeof nativeBytes==='undefined')throw Error('请运行准备预览.cjs 生成瓦伦实战缓存')
    const bytes=Uint8Array.fromBase64?Uint8Array.fromBase64(nativeBytes):Uint8Array.from(atob(nativeBytes),c=>c.charCodeAt(0))
    const view=new DataView(bytes.buffer)
    let at=0
    function int(){at+=4;return view.getInt32(at-4,true)}
    function real(){at+=4;return view.getFloat32(at-4,true)}
    if(int()!==0x314c5356)throw Error('运行包版本不匹配')
    const layers=Array.from({length:int()},()=>Array.from({length:int()},()=>({
      x:real(),y:real(),w:real(),h:real(),start:int(),size:int()
    })))
    const moves=new Map()
    for(let n=int();n>0;n--){
      const id=int()
      moves.set(id,Array.from({length:int()},()=>({
        layer:int(),group:['bg','blade','hit'][int()],t:real(),duration:real(),scale:real(),pivot:real()
      })))
    }
    return bank={layers,moves,data:bytes.subarray(at)}
  }
  async function loadRuntime(m,request){
    const {layers,moves,data}=runtimeBank()
    const events=moves.get(m.runtime),arts=new Map(),list=[]
    if(events?.length!==m.list.length)throw Error('运行包与动作表不一致，请重建实战缓存')
    for(const [i,e] of events.entries()){
      const {id,name}=m.list[i]
      if(e.group!==m.list[i].group||Math.abs(e.t-m.list[i].t)>.00001)throw Error('分层触发点不一致 '+name)
      list.push({id,name,...e})
      if(arts.has(id))continue
      const frames=[]
      for(const f of layers[e.layer]){
        if(request!==epoch)return
        if(!f.size){frames.push(null);continue}
        const base=new Image()
        const url=URL.createObjectURL(new Blob([data.subarray(f.start,f.start+f.size)],{type:'image/png'}))
        try{
          await new Promise((ok,no)=>{
            base.onload=ok
            base.onerror=()=>no(Error('运行包帧损坏 '+name))
            base.src=url
          })
        }finally{URL.revokeObjectURL(url)}
        frames.push({base,x:f.x-f.w/2,y:-f.y-f.h/2,w:f.w,h:f.h})
      }
      arts.set(id,{name,q:1,frames,packed:true})
    }
    return {list,arts}
  }
  async function load(m,request){
    if(m.runtime){cache.clear();return loadRuntime(m,request)}
    const list=m.list||cues(m),needed=new Map(),arts=new Map()
    for(const e of list)needed.set(e.id,Math.max(needed.get(e.id)||0,Math.ceil(e.duration*30-1e-5)))
    for(const id of cache.keys())if(!needed.has(id))cache.delete(id)
    for(const [id,n] of needed){
      if(request!==epoch)return
      const a=await fetchLayer(id)
      arts.set(id,a)
      for(let i=0;i<Math.min(n,a.frames.length);i+=4){
        if(request!==epoch)return
        await Promise.all(a.frames.slice(i,i+4).map((_,j)=>unpack(a,i+j)))
      }
    }
    return {list,arts}
  }
  function layerFrame(a,i){
    const key=a.id+'/'+i,f=a.frames[i]
    if(!f)return null
    if(pixels.has(key))return pixels.get(key)
    const [x,y,w,h,view]=f,src=new Uint8Array(view.buffer),count=view.getUint32(0,true)
    const rgb=new ImageData(w,h),base=rgb.data
    let extra=null,plus=null,baseVisible=false,p=8
    for(let j=0;j<count;j++){
      let u=view.getUint32(p,true)*4,end=u+view.getUint32(p+4,true)*4
      p+=8
      if(end>base.length)throw Error('图层越界 '+key)
      for(;u<end;u+=4,p+=7){
        if(src[p+3]){
          baseVisible=true
          base[u]=src[p];base[u+1]=src[p+1];base[u+2]=src[p+2];base[u+3]=src[p+3]
        }
        if(src[p+4]|src[p+5]|src[p+6]){
          if(!extra){extra=new ImageData(w,h);plus=extra.data}
          plus[u]=src[p+4];plus[u+1]=src[p+5];plus[u+2]=src[p+6];plus[u+3]=255
        }
      }
    }
    if(p!==src.length)throw Error('图层数据不完整 '+key)
    function make(data){
      const canvas=document.createElement('canvas')
      canvas.width=w;canvas.height=h
      canvas.getContext('2d').putImageData(data,0,0)
      return canvas
    }
    const tex={x,y,base:baseVisible?make(rgb):null,glow:extra?make(extra):null,size:w*h*4*(+baseVisible+!!extra)}
    pixels.set(key,tex);bytes+=tex.size
    while(pixels.size>1&&(bytes>64*1024*1024||pixels.size>24)){
      const [k,old]=pixels.entries().next().value
      if(old.base)old.base.width=1
      if(old.glow)old.glow.width=1
      bytes-=old.size;pixels.delete(k)
    }
    return tex
  }
  function paint(ctx,fx,t,group,origin,dir,ppu){
    if(!$('show-'+group).checked)return
    const selected=$('fxpick').value
    for(const e of fx.list){
      if(e.group!==group||(selected&&e.id!==selected))continue
      const dt=t-e.t
      if(dt< -1e-6||dt>=e.duration-1e-7)continue
      // 第一张采样在 1/30 s。只活一帧的触发直接用首样，不延长片段。
      const i=e.scale&&group==='hit'?Math.floor(dt*30+.0001):e.duration<=1/30+1e-6?0:Math.floor(dt*30+1e-5)-1
      if(i<0)continue
      const a=fx.arts.get(e.id),f=a.packed?a.frames[i]:layerFrame(a,i)
      if(!f)continue
      ctx.save()
      const factor=e.scale||1
      ctx.translate(origin.x,origin.y+(e.pivot||0)*(factor-1)*ppu)
      const scale=ppu/a.q*factor
      ctx.scale(scale*dir,scale)
      if(a.packed)ctx.drawImage(f.base,f.x,f.y,f.w,f.h)
      else if(f.base)ctx.drawImage(f.base,f.x,f.y)
      if(f.glow){ctx.globalCompositeOperation='lighter';ctx.drawImage(f.glow,f.x,f.y)}
      ctx.restore()
    }
  }
  function body(ctx,m,media,t){
    const time=clamp(t,0,m.end-.000001)
    for(const [name,layer] of Object.entries(m.layers)){
      const id=layer.find(b=>b.t<=time+1e-7&&time+1e-7<b.end)?.sprite
      const im=media.get(id),z=DB.sprites[id]
      if(!z||!im)continue
      const tr=m.transforms[name]
      ctx.save()
      ctx.translate(tr.anchor[0],-tr.anchor[1])
      ctx.scale((tr.flipX?-1:1)*tr.scale[0]/z.ppu,(tr.flipY?-1:1)*tr.scale[1]/z.ppu)
      ctx.drawImage(im,-z.pivot[0],z.pivot[1]-z.height)
      ctx.restore()
    }
  }
  function markFeet(ctx,x,y){
    ctx.fillStyle='#221a20a0'
    ctx.beginPath();ctx.ellipse(x,y,31,5,0,0,2*Math.PI);ctx.fill()
  }
  function paintRaw(ctx,s,t){
    const {skill,fx,media,m}=s,unit=skill.role?66:78
    const origin={x:skill.role?320:328,y:369}
    const target={x:origin.x+(skill.role?160:skill.id===885121?193:147),y:369-(skill.role?76:92)}
    paint(ctx,fx,t,'bg',origin,1,unit)
    if($('show-body').checked){
      markFeet(ctx,target.x,369)
      ctx.save();ctx.translate(origin.x,origin.y);ctx.scale(unit,unit);body(ctx,m,media,t);ctx.restore()
    }
    paint(ctx,fx,t,'blade',origin,1,unit)
    paint(ctx,fx,t,'hit',target,1,unit)
  }
  function paintTrial(ctx,s,t){
    const {mod,fx}=s,{settings,p,scale}=mod,sec=t/scale
    if(s.skill.id===885128&&t>=elephantCut){
      // 只接末刀已有的图层。保持分镜的前后关系和镜像，外风在主刃成形后扩散。
      const layers=p.layers.filter(l=>{
        if(l.name==='靶点投影')return $('show-body').checked
        if(l.start+1e-6<elephantCut/.6)return false
        if($('fxpick').value&&$('fxpick').value!=='finish')return false
        return $(/^命中|^两道金色/.test(l.name)?'show-hit':'show-blade').checked
      }).map(l=>{
        if(l.asset!=='import-elephant-last-red-wind')return l
        const u=clamp((sec-l.start-.11)/.50,0,1)
        return {...l,size:l.size*(1+.4*u*u*(3-2*u))}
      })
      Scene.drawScene(ctx,{...p,layers},sec,sec,$('show-body').checked?settings:{...settings,drawActor(){}})
      return
    }
    const {positions,layouts,motion}=Scene.scenePlacements(p,sec,sec,settings)
    const side=layouts.left||!layouts.right?'left':'right'
    const origin=positions[side].feet,dir=-(layouts[side]?.flip??-1)
    const shadow=p.layers.find(l=>l.name==='靶点投影'&&l.side===side&&l.start<=sec&&sec<l.start+l.duration)
    const target=p.lucio?positions.right.body:{x:origin.x+(shadow?.x??147*dir),y:origin.y-92}
    const unit=p.lucio?66:78
    paint(ctx,fx,t,'bg',origin,dir,unit)
    if($('show-body').checked){
      if(motion){
        markFeet(ctx,positions.left.feet.x,positions.left.feet.y)
        markFeet(ctx,positions.right.feet.x,positions.right.feet.y)
        Luc.drawLucioEchoes(ctx,p,sec,motion,(frame,feet,tint)=>{
          const model=settings.assetFor(p.model),actor=p.actors.left
          const u=frame/Luc.lucioFramesPerSecond(p.lucio)
          settings.drawActor(ctx,model,actor,feet,u,u,settings.layoutActor(model,actor,feet,u,u,motion.facingAt(frame)>0),tint)
        })
      }else if(shadow){
        Anim.drawLayer(ctx,shadow,sec,settings.assetFor(shadow.asset),settings.imageFor,positions[side])
      }
      for(const who of ['right','left'].sort((a,b)=>positions[a].feet.y-positions[b].feet.y)){
        if(!layouts[who])continue
        const model=settings.assetFor(who==='left'?p.model:p.rightModel)
        settings.drawActor(ctx,model,p.actors[who],positions[who].feet,sec,sec,layouts[who])
      }
    }
    paint(ctx,fx,t,'blade',origin,dir,unit)
    paint(ctx,fx,t,'hit',target,dir,unit)
  }
  function display(ctx,s,t){
    ctx.save()
    ctx.setTransform(ctx.canvas.width/800,0,0,ctx.canvas.height/480,0,0)
    ctx.fillStyle='#383237';ctx.fillRect(0,0,800,480)
    if(s.tryout){
      const zoom=+$('zoom').value
      ctx.translate(400,245);ctx.scale($('mirror').checked?-zoom:zoom,zoom);ctx.translate(-400,-245)
      paintTrial(ctx,s,t)
    }else paintRaw(ctx,s,t)
    ctx.restore()
  }
  function setup(s){
    $('layerTools').hidden=!s.fx
    $('align').hidden=s.tryout
    $('sound').options[1].text=s.tryout?'听原件参考音':'听原版'
    if(!s.fx)return
    const select=$('fxpick')
    const items=[new Option('全部图层','')]
    for(const [id,a] of s.fx.arts)items.push(new Option(a.name,id))
    if(s.tryout&&s.skill.id===885128)items.push(new Option('解象 · 自制末斩','finish'))
    select.replaceChildren(...items)
    $('layerCount').textContent=s.fx.arts.size+' 层 · '+s.fx.list.length+' 次触发'
    select.onchange=()=>{
      if(select.value==='finish'){seek(1.471);return}
      const e=s.fx.list.find(a=>a.id===select.value)
      if(e){
        $('show-'+e.group).checked=true
        seek(clamp(e.t+Math.min(.067,e.duration*.55),0,s.m.end))
      }else redraw()
    }
    for(const input of $('layerTools').querySelectorAll('input'))input.onchange=()=>redraw()
    $('fxreset').onclick=()=>{
      select.value=''
      for(const input of $('layerTools').querySelectorAll('input'))input.checked=true
      redraw()
    }
  }
  return {load,trial:skill=>({...trial(skill,DB),runtime:skill.role?0:skill.id}),display,setup,body}
})()
