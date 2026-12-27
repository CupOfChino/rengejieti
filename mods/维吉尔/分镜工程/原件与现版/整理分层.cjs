// 输入为 Unity 逐层浮点帧。按原脚点裁切，分别保存常规颜色和加色。
const fs=require('node:fs'),path=require('node:path'),z=require('node:zlib'),os=require('node:os')
const assert=require('node:assert/strict')
try{os.setPriority(0,os.constants.priority.PRIORITY_LOW)}catch{}
const root='E:/lim/维导特效高清',src='E:/lim/五人战斗特效'
const read=p=>JSON.parse(fs.readFileSync(p,'utf8').replace(/^\uFEFF/,''))
const stage=process.argv.includes('--wide')?'/终采':process.argv.includes('--refine')?'/修边':''
const plans=read(root+stage+'/plan.json').jobs
const backgrounds=stage?[]:['m8f78fdab51']
const out=root+stage+'/图层'
const round=x=>Math.min(255,Math.max(0,(x*255+.5)|0))
const pick=(f,a)=>a>0?Math.min(255,Math.round(f*255/a)):0
function encode(r,box,src,edge,info){
  const [x,y,X,Y]=box,w=X-x,h=Y-y
  if(!w||!h)return null
  const q=r.height/r.viewHeight,ox=Math.round(r.width/2-r.centerX*q),oy=Math.round(r.height/2+r.centerY*q)
  const f=new Float32Array(src.buffer,src.byteOffset,w*h*4)
  const buf=Buffer.allocUnsafe(w*h*15+8)
  let count=0,at=8,n=0,run=-1,minX=w,minY=h,maxX=-1,maxY=-1
  function seal(){
    if(run<0)return
    buf.writeUInt32LE((at-run-8)/7,run+4)
    run=-1
  }
  for(let row=0;row<h;row++){
    let i=(h-row-1)*w*4
    for(let col=0;col<w;col++,i+=4){
      const a=round(f[i+3]),red=round(f[i]),g=round(f[i+1]),b=round(f[i+2])
      if(!(a|red|g|b)){seal();continue}
      if(col<minX)minX=col;if(row<minY)minY=row
      if(col>maxX)maxX=col;if(row>maxY)maxY=row
      if(x+col===0||x+col===r.width-1||Y-row===r.height||Y-row===1){
        const m=Math.max(a,red,g,b)
        if(x+col===0)edge[0]=Math.max(edge[0],m)
        if(Y-row===r.height)edge[1]=Math.max(edge[1],m)
        if(x+col===r.width-1)edge[2]=Math.max(edge[2],m)
        if(Y-row===1)edge[3]=Math.max(edge[3],m)
      }
      if(run<0){run=at;buf.writeUInt32LE(row*w+col,at);at+=8;count++}
      const addR=Math.max(0,red-a),addG=Math.max(0,g-a),addB=Math.max(0,b-a)
      buf[at++]=pick(red,a);buf[at++]=pick(g,a);buf[at++]=pick(b,a);buf[at++]=a
      buf[at++]=addR;buf[at++]=addG;buf[at++]=addB
      if(addR|addG|addB)info.plus++
      n++
    }
    seal()
  }
  if(!n)return null
  assert(at<=buf.length)
  const W=maxX-minX+1,H=maxY-minY+1
  let p=8
  for(let j=0;j<count;j++){
    const k=buf.readUInt32LE(p),len=buf.readUInt32LE(p+4)
    const offset=((k/w|0)-minY)*W+(k%w)-minX
    assert(offset>=0&&offset+len<=W*H)
    buf.writeUInt32LE(offset,p);p+=8+len*7
  }
  assert.equal(p,at);buf.writeUInt32LE(count);buf.writeUInt32LE(at,4)
  const packed=z.gzipSync(buf.subarray(0,at),{level:3})
  info.pixels+=n;info.bytes+=packed.length;info.area=Math.max(info.area,W*H)
  return [x+minX-ox,r.height-Y+minY-oy,W,H,packed.toString('base64')]
}
async function processOne(id){
  const bg=backgrounds.includes(id)
  const high=[root+stage+'/native/'].find(d=>fs.existsSync(d+id+'/result.json'))
  if(!bg&&!high){
    if(process.argv.includes('--ready'))return
    throw Error('等待原件 '+id)
  }
  const dir=(bg?src+'/native/':high)+id+'/'
  const r=read(dir+'result.json')
  assert.equal(r.id,id);assert(r.visibleFrames>0&&!r.pinkPixels&&!r.badValues&&!r.error)
  assert.equal(r.fps,30);if(!bg)assert(Math.abs(r.height/r.viewHeight-plans.find(j=>j.id===id).height/plans.find(j=>j.id===id).viewHeight)<.01)
  const data=fs.createReadStream(dir+'rgba32f.gz').pipe(z.createGunzip({chunkSize:256*1024}))
  const it=data[Symbol.asyncIterator]();let chunk=Buffer.alloc(0)
  async function take(n){
    const dest=Buffer.allocUnsafeSlow(n)
    for(let p=0;p<n;){
      if(!chunk.length){const t=await it.next();if(t.done)throw Error('提前结束 '+id);chunk=t.value}
      const len=Math.min(n-p,chunk.length)
      chunk.copy(dest,p,0,len);p+=len;chunk=chunk.subarray(len)
    }
    return dest
  }
  const edge=[0,0,0,0],info={pixels:0,plus:0,bytes:0,area:0},frames=[]
  for(let i=0;i<r.frames;i++){
    const header=await take(16),box=[0,4,8,12].map(j=>header.readInt32LE(j))
    const [x,y,X,Y]=box
    assert(x>=0&&X<=r.width&&x<=X&&y>=0&&Y<=r.height&&y<=Y)
    const pixels=await take((X-x)*(Y-y)*16)
    frames.push(encode(r,box,pixels,edge,info))
  }
  assert(!chunk.length&&(await it.next()).done)
  assert.equal(r.visibleFrames,frames.filter(Boolean).length)
  const obj={id,name:r.root,q:r.height/r.viewHeight,frames}
  const meta={id,name:r.root,frames:r.frames,visible:r.visibleFrames,edge,...info}
  const dst=out+'/'+id+'.js'
  fs.writeFileSync(dst,'officialLayer('+JSON.stringify(obj)+')',{flag:'wx'})
  fs.writeFileSync(out+'/'+id+'.json',JSON.stringify(meta),{flag:'wx'})
  console.log(id,r.root,edge.join(','),r.frames,info.bytes)
}
async function main(){
 fs.mkdirSync(out,{recursive:true})
 for(const id of [...plans.map(j=>j.id),...backgrounds]){
  if(fs.existsSync(out+'/'+id+'.json'))continue
  await processOne(id)
 }
}
main().catch(e=>{console.error(e);process.exitCode=1})
