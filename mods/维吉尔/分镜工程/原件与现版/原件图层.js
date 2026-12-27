'use strict'
// 与 Four 原表同一 ID。每层在需要的招式里解压，禁止整库一次性展开。
const nativeFx=(()=>{
  const source='file:///E:/lim/维导特效高清/图层/'
  // 保留修边版 SKL4_4 的第十帧。仅常态火星需要更宽的取景。
  const wide=new Set(['m9cfd9e39d5'])
  const refined=new Set(["m11b87f552d","m205f47ed47","m37d77ad1ea","m3df05f3ed1","m9cfd9e39d5","mae6d2a8769","mc0f0111dde","mc2392d0068","me040ce0071","mea886a23d1","mf7964fc9d0"])
  const waiting=new Map(),cache=new Map(),pixels=new Map()
  let bytes=0
  window.officialLayer=obj=>waiting.get(obj.id)?.(obj)
  function fetchLayer(id){
    if(cache.has(id))return cache.get(id)
    const task=new Promise((ok,no)=>{
      const js=document.createElement('script')
      waiting.set(id,ok)
      const folder=wide.has(id)?'终采/':refined.has(id)?'修边/':''
      js.src=source.replace('/图层/','/'+folder+'图层/')+id+'.js'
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
  async function load(m,request){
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
  const unit=148/474*200
  function drawEffects(ctx,fx,t,origin,dir,back){
    const selected=$('fxpick').value
    for(const e of fx.list){
      if((e.name==='Effect_Bloods'||e.name==='Effect_Bloods_Big')!==back)continue
      if(!$('show-'+e.group).checked||selected&&selected!==e.id)continue
      const dt=t-e.t
      if(dt<-.000001||dt>=e.duration-1e-6)continue
      const i=e.duration<=1/30+.000001?0:Math.floor(dt*30+.0001)-1
      if(i<0)continue
      const a=fx.arts.get(e.id),f=layerFrame(a,i)
      if(!f)continue
      const scale=unit*Number($('size').value)/a.q
      ctx.save()
      ctx.translate(origin.x,origin.y)
      ctx.scale(scale*dir*($('flipFx').checked?-1:1),scale)
      if(f.base)ctx.drawImage(f.base,f.x,f.y)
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
  function paint(ctx,s,t){
    const {m,fx,media,mod,tryout}=s,{p,settings}=mod
    ctx.save()
    ctx.setTransform(ctx.canvas.width/800,0,0,ctx.canvas.height/480,0,0)
    ctx.fillStyle=p.stage.background;ctx.fillRect(0,0,800,480)
    const zoom=Number($('zoom').value)
    ctx.translate(400,245)
    ctx.scale($('mirror').checked?-zoom:zoom,zoom)
    ctx.translate(-400,-245)
    if(tryout){
      const {positions,layouts}=Scene.scenePlacements(p,t,t,settings)
      const feet=positions.left.feet,dir=layouts.left?.flip||1
      if($('show-body').checked){
        for(const l of p.layers)if(l.asset==='vg-shadow'){
          const origin=positions[l.side]
          const ground=Scene.scenePlacements(p,0,0,settings).positions[l.side].feet.y
          Anim.drawLayer(ctx,l,t,settings.assetFor(l.asset),settings.imageFor,{...origin,feet:{...origin.feet,y:ground}})
        }
      }
      drawEffects(ctx,fx,t,feet,dir,true)
      if($('show-body').checked){
        for(const side of ['right','left'].sort((a,b)=>positions[a].feet.y-positions[b].feet.y)){
          const layout=layouts[side]
          if(layout)settings.drawActor(ctx,settings.assetFor(side==='left'?p.model:p.rightModel),p.actors[side],positions[side].feet,t,t,layout)
        }
      }
      drawEffects(ctx,fx,t,feet,dir,false)
    }else{
      const feet={x:310,y:351}
      drawEffects(ctx,fx,t,feet,1,true)
      if($('show-body').checked){
        ctx.save();ctx.translate(feet.x,feet.y);ctx.scale(unit,unit);body(ctx,m,media,t);ctx.restore()
      }
      drawEffects(ctx,fx,t,feet,1,false)
    }
    ctx.restore()
  }
  function setup(s){
    $('layerTools').hidden=!s.fx
    if(!s.fx)return
    const select=$('fxpick'),list=s.fx.list
    const opts=[new Option('全部图层','')]
    for(const [id,a] of s.fx.arts){
      const label=list.find(e=>e.id===id).name
      opts.push(new Option(label+(list.some(e=>e.id!==id&&e.name===label)?' · '+id.slice(-4):''),id))
    }
    select.replaceChildren(...opts)
    $('layerCount').textContent=s.fx.arts.size+' 层 · '+list.length+' 次触发'
    select.onchange=()=>{
      const e=list.find(e=>e.id===select.value)
      if(e){
        $('show-'+e.group).checked=true
        seek(clamp(e.t+Math.min(.085,e.duration*.7),0,s.m.end))
      }else redraw()
    }
    for(const input of $('layerTools').querySelectorAll('input, #size'))input.onchange=()=>redraw()
    $('fxreset').onclick=()=>{
      select.value='';$('size').value='1'
      for(const input of $('layerTools').querySelectorAll('input'))input.checked=input.id!=='flipFx'
      redraw()
    }
  }
  return {paint,setup,load}
})()
