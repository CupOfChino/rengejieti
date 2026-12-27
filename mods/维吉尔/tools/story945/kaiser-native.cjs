'use strict'
// 从本机分层原件导出编辑器与实战共用的透明序列。只读外部目录，输出必须为新目录。
const fs=require('node:fs'),path=require('node:path'),assert=require('node:assert/strict')
const z=require('node:zlib'),os=require('node:os'),vm=require('node:vm')
const mod=path.resolve(__dirname,'../..'),vg='resource/vfx/vergilius',boards='分镜工程/蟑螂皇帝/技能'
const read=p=>fs.readFileSync(p,'utf8').replace(/^\uFEFF/,'').trim()
const json=p=>JSON.parse(read(p))
const unit=148/474*640/865*200
// 每层先按皇帝常态身高还原，再绕击中处或发力处放大。坐标相对披风下缘，向上为正。
const wide=1.25,normal=4/3
const profile={
 'Fx_Punch':['punch','拳风',normal,327,91],
 'Fx_slash (2)':['sweep','抡鞭',wide,198,90],
 'Fx_slash (1)':['return','回卷',wide,198,90],
 'Fx_slash':['lash','笞刑挥臂',wide,185,88],
 'Fx_slash (3)':['cross','回抽',wide,205,96],
 'Fx_slash (4)':['saw','截除横扫',wide,192,91],
 'Fx_slash (5)':['pull','反向拔回',wide,192,91],
 'Fx_Ground_Atk_S2':['slam','砸地',wide,367,0],
 'Fx_Ground_Atk':['storm','连续震地',wide,370,0],
 'Fx_Ground_Atk (1)':['stomp','地面鞭击',normal,396,0],
 'Fx_Ground_Atk_S7':['cut','截除地击',wide,362,0],
 'Fx_Ground_Atk_Mul':['multi','连续拔刺',normal,348,88],
 'Fx_Mouse':['fang','咬合',wide,350,46],
 'Fx_S3_Roach_Lost':['scatter','虫翅飞散',normal,336,58],
 'Fx_S4_Ready':['ready','笞刑蓄势',normal,-298,65],
 'Fx_Roach':['wave1','行军起浪',normal,286,65],
 'Fx_Roach (1)':['wave2','行军次浪',normal,286,65],
 'Fx_Roach (2)':['wave3','行军末浪',normal,286,65]
}
function officialLayers(id,b,all){
  if(id<1||id>8)return
  const track=all[id-1]
  assert.deepEqual(b.hits,track.hits,'主击已改变，先重新核对原件')
  const base=b.layers.filter(l=>l.asset==='vg-shadow'||l.asset==='vg-ke-nest')
  assert(base.some(l=>l.asset==='vg-ke-nest')&&base.some(l=>l.asset==='vg-shadow'))
  b.layers=base.concat(track.layers)
}
module.exports={officialLayers,profile}
function chunk(tag,buf){
  const b=Buffer.alloc(buf.length+12)
  b.writeUInt32BE(buf.length);b.write(tag,4);buf.copy(b,8)
  b.writeUInt32BE(z.crc32(b.subarray(4,-4)),b.length-4)
  return b
}
// 按预乘颜色的跨度和频数递归分组。每帧一张独立调色表，索引 0 留给全透明。
function png(w,h,rgba){
  const hdr=Buffer.alloc(13)
  hdr.writeUInt32BE(w);hdr.writeUInt32BE(h,4);hdr[8]=8;hdr[9]=3
  const cells=new Map(),ids=new Uint32Array(w*h)
  for(let j=0;j<h;j++)for(let i=0;i<w;i++){
    const k=j*(4*w+1)+1+i*4,a=rgba[k+3]
    if(!a)continue
    const r=rgba[k]*a/255,g=rgba[k+1]*a/255,b=rgba[k+2]*a/255
    const key=1+((r>>2)<<18|(g>>2)<<12|(b>>2)<<6|(a>>2))
    ids[j*w+i]=key
    let s=cells.get(key)
    if(!s)cells.set(key,s=[0,0,0,0,0,0])
    s[0]+=r;s[1]+=g;s[2]+=b;s[3]+=a;s[4]++
  }
  function group(items){
    const lo=[256,256,256,256],hi=[0,0,0,0]
    let weight=0
    for(const c of items){
      weight+=c[4]
      for(let i=0;i<4;i++){
        const v=c[i]/c[4]
        lo[i]=Math.min(lo[i],v);hi[i]=Math.max(hi[i],v)
      }
    }
    const span=hi.map((v,i)=>v-lo[i]),axis=span.indexOf(Math.max(...span))
    return {items,axis,score:span[axis]*Math.sqrt(weight),mid:(hi[axis]+lo[axis])*.5}
  }
  const groups=[group([...cells.values()])]
  while(groups.length<255){
    let pick=0
    for(let i=1;i<groups.length;i++)if(groups[i].score>groups[pick].score)pick=i
    const {items,axis,score,mid}=groups[pick]
    if(score===0)break
    const l=[],r=[]
    for(const c of items)(c[axis]/c[4]<mid?l:r).push(c)
    groups[pick]=group(l);groups.push(group(r))
  }
  const palette=Buffer.alloc(3*(groups.length+1)),alpha=Buffer.alloc(groups.length+1)
  groups.forEach(({items},index)=>{
    const sums=[0,0,0,0,0]
    for(const c of items){
      c[5]=index+1
      for(let i=0;i<5;i++)sums[i]+=c[i]
    }
    for(let i=0;i<3;i++)palette[3*(index+1)+i]=Math.min(255,Math.round(sums[i]*255/sums[3]))
    alpha[index+1]=Math.round(sums[3]/sums[4])
  })
  const rows=Buffer.alloc((w+1)*h)
  for(let i=0;i<ids.length;i++)if(ids[i])rows[i+1+Math.floor(i/w)]=cells.get(ids[i])[5]
  return Buffer.concat([Buffer.from('89504e470d0a1a0a','hex'),chunk('IHDR',hdr),
    chunk('PLTE',palette),chunk('tRNS',alpha),chunk('IDAT',z.deflateSync(rows,{level:7})),chunk('IEND',Buffer.alloc(0))])
}

// 叠加色与常规色在预乘空间合并，按原坐标计算有效边界。空帧也占时间。
function decode(f){
  if(!f)return null
  const [x,y,w,h,src]=f,raw=z.gunzipSync(Buffer.from(src,'base64'))
  assert.equal(raw.readUInt32LE(4),raw.length)
  const pixels=Buffer.alloc(w*h*4)
  let x0=w,x1=-1,y0=h,y1=-1,p=8
  for(let k=raw.readUInt32LE();k>0;k--){
    const start=raw.readUInt32LE(p),end=start+raw.readUInt32LE(p+4)
    assert(end<=w*h);p+=8
    for(let i=start;i<end;i++,p+=7){
      const a=raw[p+3],r=Math.min(255,Math.round(raw[p]*a/255)+raw[p+4]),
       g=Math.min(255,Math.round(raw[p+1]*a/255)+raw[p+5]),
       b=Math.min(255,Math.round(raw[p+2]*a/255)+raw[p+6])
      const alpha=Math.max(a,r,g,b)
      if(alpha<3)continue
      const X=i%w,Y=Math.floor(i/w)
      x0=Math.min(x0,X);y0=Math.min(y0,Y);x1=Math.max(x1,X);y1=Math.max(y1,Y)
      pixels[i*4]=r;pixels[i*4+1]=g;pixels[i*4+2]=b;pixels[i*4+3]=alpha
    }
  }
  assert.equal(p,raw.length)
  return x1<x0?null:{pixels,w,x,y,x0:x+x0,y0:y+y0,x1:x+x1+1,y1:y+y1+1}
}
// 对稀疏像素做面积缩采。保持单套序列的坐标和像素密度恒定，避免光效跳动。
function raster(f,box){
  const {x,y,w,h,W,H}=box,rgba=Buffer.alloc((4*W+1)*H)
  if(!f)return blank()
  const sx=W/w,sy=H/h
  const plane=new Float32Array(W*H*4)
  for(let j=f.y0;j<f.y1;j++){
    const v=(j-y)*sy,V=Math.floor(v),b=Math.min(1,(V+1-v)/sy)
    for(let i=f.x0;i<f.x1;i++){
      const offset=((j-f.y)*f.w+i-f.x)*4
      if(!f.pixels[offset+3])continue
      const u=(i-x)*sx,U=Math.floor(u),a=Math.min(1,(U+1-u)/sx)
      const k=(V*W+U)*4
      for(let c=0;c<4;c++){
        const color=f.pixels[offset+c]*sx*sy
        plane[k+c]+=color*a*b
        if(a<1)plane[k+4+c]+=color*(1-a)*b
        if(b<1)plane[k+4*W+c]+=color*a*(1-b)
        if(a<1&&b<1)plane[k+4*W+4+c]+=color*(1-a)*(1-b)
      }
    }
  }
  let visible=false
  for(let j=0;j<H;j++)for(let i=0;i<W;i++){
    const t=(j*W+i)*4,o=t+j+1,alpha=plane[t+3]
    if(alpha<2)continue
    visible=true
    for(let c=0;c<3;c++)rgba[o+c]=Math.min(255,Math.round(255*plane[t+c]/alpha))
    rgba[o+3]=Math.min(255,Math.round(alpha))
  }
  return visible?png(W,H,rgba):blank()
}
function blank(){
  const hdr=Buffer.alloc(13)
  hdr.writeUInt32BE(1);hdr.writeUInt32BE(1,4);hdr[8]=8;hdr[9]=6
  return Buffer.concat([Buffer.from('89504e470d0a1a0a','hex'),chunk('IHDR',hdr),chunk('IDAT',z.deflateSync(Buffer.alloc(5))),chunk('IEND',Buffer.alloc(0))])
}
function boxFor(frames){
  const visible=frames.filter(Boolean)
  const x=Math.min(...visible.map(f=>f.x0))-3,y=Math.min(...visible.map(f=>f.y0))-3
  const w=Math.max(...visible.map(f=>f.x1))-x+3,h=Math.max(...visible.map(f=>f.y1))-y+3
  const ratio=Math.min(1,920/Math.max(w,h),Math.sqrt(422000/w/h))
  return {x,y,w,h,W:Math.round(w*ratio),H:Math.round(h*ratio)}
}
// 原片有移动和运镜，这里是脚点固定、身前 338 px 的靶场。偏移只改挂点。
// 蓄势光在收起的虫臂上，咬合与飞散一起移动，震地亮点留在受击方脚边。
const offset={ready:[221,0],punch:[30,12],lash:[-50,-18],storm:[-60,0],
  stomp:[-78,0],slam:[-34,0],cut:[-35,0],fang:[-38,8],scatter:[-38,8]}
function baseLayer(e,s,box,rate,count,duration){
  const [key,name,mag,px,py]=s
  // 起点后的第一个 30 fps 采样，和 Four.viewer 的 sampleStart 保持一致。
  const start=Number((e.t+1/30).toFixed(6))
  const length=Math.min(e.duration-1/30,count/30,duration-start)
  assert(length>=.09999&&start>=0&&start<=8,key)
  const {x,y,w,h,W,H}=box
  const [dx,dy]=offset[key]||[0,0]
  const cx=(x+w/2)*rate*mag+px*(1-mag)+dx,cy=-(y+h/2)*rate*mag+py*(1-mag)+dy
  const size=Math.min(650,Math.round(Math.max(w,h)*rate*mag))
  const side=cx>400?'center':'left'
  const layer={asset:'vg-ke-native-'+key,name:'原件 · '+name,side,anchor:'feet',
    x:Math.round(cx-(side==='center'?178:0)),y:Math.round(cy+(side==='center'?36:0)),size,
    start,duration:Number(length.toFixed(6)),motion:'still',behind:false,opacity:1,angle:0,
    flipX:false,flipY:false,scaleX:w*rate*mag/size*Math.max(W,H)/W,
    scaleY:h*rate*mag/size*Math.max(W,H)/H,playbackRate:1,travelX:0,travelY:0,turn:0,motionTime:0}
  assert(Math.abs(layer.x)<=400&&Math.abs(layer.y)<=300&&size>=8&&Math.min(layer.scaleX,layer.scaleY)>=.25&&Math.max(layer.scaleX,layer.scaleY)<=2.5,JSON.stringify(layer))
  return layer
}
function run(out,base){
  assert(out&&!fs.existsSync(out),'传入尚不存在的暂存目录')
  try{os.setPriority(0,os.constants.priority.PRIORITY_LOW)}catch{}
  const project=path.join(mod,'分镜工程/蟑螂皇帝/原件与现版')
  const db=JSON.parse(read(path.join(base,'五人战斗特效/Four/catalog.js')).slice(9).replace(/;$/,''))
  const projects={}
  for(let id=887451;id<=887459;id++)projects[id]=json(path.join(mod,'resource/skills',id+'.json')).board
  const tracks=vm.runInNewContext(read(path.join(project,'动作映射.js'))+
   '\n;moves.slice(0,8).map(s=>({hits:s.points,list:trial(s).list}))',{DB:db,catalog:{projects}})
  const items=new Map(),effects={}
  for(const {list} of tracks)for(const e of list){
    assert(profile[e.name],e.name)
    const n=Math.ceil(e.duration*30-1e-5)-1
    if(!items.has(e.id)||items.get(e.id).n<n)items.set(e.id,{n,name:e.name})
  }
  assert.equal(items.size,18)
  const write=(file,data)=>{
    const p=path.join(out,file)
    fs.mkdirSync(path.dirname(p),{recursive:true})
    fs.writeFileSync(p,data,{flag:'wx'})
  }
  const dump=(file,value)=>write(file,JSON.stringify(value,null,1)+'\n')
  for(const [id,item] of items){
    const dir=path.join(base,'皇帝特效高清')
    const folder=fs.existsSync(path.join(dir,'修边/图层',id+'.js'))?'修边/图层':'图层'
    const txt=read(path.join(dir,folder,id+'.js'))
    const a=JSON.parse(txt.slice(txt.indexOf('(')+1,txt.lastIndexOf(')')))
    assert.equal(a.id,id)
    const spec=profile[item.name],key='ke-native-'+spec[0]
    const frames=a.frames.slice(0,item.n).map(decode)
    while(frames.length&&!frames.at(-1))frames.pop()
    assert(frames.length>=3&&frames.length<=96)
    const box=boxFor(frames)
    Object.assign(item,{box,rate:unit/a.q,count:frames.length})
    effects[key]=['蜚蠊皇帝 · 原件 · '+spec[1],frames.length,30]
    let bytes=0
    for(const [i,f] of frames.entries()){
      const data=raster(f,box)
      write(vg+'/fx/'+key+'-'+i+'.png',data)
      bytes+=data.length
    }
    console.log(key,box.W,box.H,frames.length,bytes)
  }
  const mapped=tracks.map(({hits,list},i)=>({hits,layers:list.map(e=>{
    const a=items.get(e.id)
    return baseLayer(e,profile[e.name],a.box,a.rate,a.count,projects[887451+i].duration)
  })}))
  const manifest=json(path.join(mod,vg,'materials.json'))
  Object.assign(manifest.effects,effects)
  dump(vg+'/materials.json',manifest)
  dump('tools/story945/kaiser-native.json',{effects,tracks:mapped})
  const names=fs.readdirSync(path.join(mod,boards)).filter(n=>n.endsWith('.vfx.json')).sort()
  for(let i=0;i<8;i++){
    const file=boards+'/'+names[i],b=json(path.join(mod,file))
    officialLayers(i+1,b,mapped)
    dump(file,b)
  }
}
if(require.main===module)run(process.argv[2],process.argv[3]||'E:/lim')
