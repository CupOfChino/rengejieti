'use strict'
// 从用户提供的高清分层生成 Unity 运行包。只带瓦伦希娜用到的帧，不打包网页、预览音轨和人物。
const fs=require('node:fs'),path=require('node:path'),z=require('node:zlib'),assert=require('node:assert/strict')
const {skills,trial}=require('./招式映射.js')
const base=process.argv[3]||'E:/lim'
const read=f=>fs.readFileSync(f,'utf8').replace(/^\uFEFF/,'').trim()
const db=JSON.parse(read(path.join(base,'五人战斗特效/Four/catalog.js')).slice(9).replace(/;$/,''))
const out=process.argv[2]
if(!out)throw Error('请传入新的输出文件名，复核后再替换 resource/vfx/valenna/slashes.bytes')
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
// 原件每像素 = 正常 RGBA + 叠加 RGB，先在预乘空间缩采，最后转到单层直通 alpha。
function frame(f,q){
  if(!f)return null
  const [x,y,w,h,b64]=f,raw=z.gunzipSync(Buffer.from(b64,'base64'))
  assert.equal(raw.readUInt32LE(4),raw.length)
  const d=q>100?2:1,W=Math.ceil(w/d),H=Math.ceil(h/d)
  const rgba=new Uint16Array(W*H*4)
  let p=8
  for(let k=raw.readUInt32LE();k>0;k--){
    const start=raw.readUInt32LE(p),end=start+raw.readUInt32LE(p+4)
    assert(end<=w*h);p+=8
    for(let i=start;i<end;i++,p+=7){
      const off=(Math.floor(i/w/d)*W+Math.floor((i%w)/d))*4
      const a=raw[p+3]
      for(let c=0;c<3;c++)rgba[off+c]+=Math.min(255,Math.round(raw[p+c]*a/255)+raw[p+4+c])
      rgba[off+3]+=a
    }
  }
  assert.equal(p,raw.length)
  let left=W,right=-1,top=H,bottom=-1
  for(let i=0;i<W*H;i++){
    const j=i*4,opacity=Math.max(rgba[j],rgba[j+1],rgba[j+2],rgba[j+3])
    if(opacity<d*d*3)continue
    const X=i%W,Y=Math.floor(i/W)
    left=Math.min(left,X);right=Math.max(right,X);top=Math.min(top,Y);bottom=Math.max(bottom,Y)
  }
  if(right<0)return null
  const tw=right-left+3,th=bottom-top+3,stride=tw*4+1,rows=Buffer.alloc(stride*th)
  for(let i=top;i<=bottom;i++)for(let j=left;j<=right;j++){
    const off=(i*W+j)*4,k=(i-top+1)*stride+1+4*(j-left+1)
    const a=Math.max(rgba[off],rgba[off+1],rgba[off+2],rgba[off+3])
    if(a<d*d*3)continue
    for(let c=0;c<3;c++)rows[k+c]=Math.min(255,Math.round(rgba[off+c]*255/a))
    rows[k+3]=Math.round(a/(d*d))
  }
  return {x:(x+(left-1+tw/2)*d)/q,y:-(y+(top-1+th/2)*d)/q,w:tw*d/q,h:th*d/q,
    data:png(tw,th,rows),pixels:tw*th}
}
const layers=new Map(),moves=new Map(),blocks=[]
const i32=n=>{const b=Buffer.alloc(4);b.writeInt32LE(n);return b}
const floats=(...values)=>{const b=Buffer.alloc(values.length*4);values.forEach((n,i)=>{assert(Number.isFinite(n));b.writeFloatLE(n,i*4)});return b}
for(const s of skills.filter(s=>!s.role)){
  const list=trial(s,db).list
  moves.set(s.id,list)
  for(const e of list){
    if(!layers.has(e.id))layers.set(e.id,{id:layers.size,n:0})
    const layer=layers.get(e.id)
    const first=e.group==='hit'||e.duration<=1/30+1e-6?0:1
    layer.n=Math.max(layer.n,Math.ceil(e.duration*30-1e-5)-first)
  }
}
const table=[Buffer.from('VSL1'),i32(layers.size)]
let bytes=0,total=0,pixels=0
for(const [key,{n}] of layers){
  const src=read(path.join(base,'师徒特效高清/图层',key+'.js'))
  const a=JSON.parse(src.slice(src.indexOf('(')+1,src.lastIndexOf(')')))
  assert.equal(key,a.id);assert(n>0)
  const frames=a.frames.slice(0,n)
  const before=bytes
  table.push(i32(frames.length))
  for(const f of frames){
    const b=frame(f,a.q)
    table.push(floats(b?.x||0,b?.y||0,b?.w||0,b?.h||0),i32(bytes),i32(b?.data.length||0))
    if(!b)continue
    blocks.push(b.data);bytes+=b.data.length;total++;pixels+=b.pixels
  }
  console.log(a.name,frames.length,bytes-before)
}
table.push(i32(moves.size))
for(const [id,list] of moves){
  table.push(i32(id),i32(list.length))
  for(const e of list)table.push(i32(layers.get(e.id).id),i32(['bg','blade','hit'].indexOf(e.group)),floats(e.t,e.duration,e.scale,e.pivot))
}
const data=Buffer.concat([...table,...blocks])
fs.writeFileSync(out,data,{flag:'wx'})
console.log({total,pixels,bytes:data.length})

